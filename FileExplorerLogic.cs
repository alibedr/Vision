using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Vision
{
    /// <summary>
    /// Kart kabuğuna gönderilen bir komutun cevabı. Kabuk (VxWorks benzeri) her fonksiyon çağrısından sonra
    /// "value = N = 0x..." satırıyla dönüş değerini basar; bu satır metin çıktısından AYRI tutulur.
    /// </summary>
    public sealed class ShellResponse
    {
        // "value = 0 = 0x0", "value = -1 = 0xffffffff" ... Satır başında olmayabilir: bazı komutlar hata mesajını satır sonu
        // koymadan basar ve kabuk dönüş değerini aynı satıra yazar (ör. "Can't open \"/x\".value = -1 = 0xffffffff").
        private static readonly Regex ValueLine =
            new Regex(@"(?:^|[^\w])value\s*=\s*(-?\d+)\s*=\s*(0x[0-9a-fA-F]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Dönüş değerini okur. Ondalık kısım int'e sığmazsa (ör. işaretsiz "4294967295" ya da 64 bit "-1 = 0xffffffffffffffff")
        /// onaltılık kısmın alt 32 biti kullanılır.
        /// </summary>
        private static int? ReturnValue(string dec, string hex)
        {
            int rc;
            if (int.TryParse(dec, out rc)) return rc;
            ulong h;
            string digits = hex.Substring(2);
            if (digits.Length > 16) digits = digits.Substring(digits.Length - 16);
            if (ulong.TryParse(digits, System.Globalization.NumberStyles.HexNumber, null, out h)) return unchecked((int)(uint)(h & 0xffffffffUL));
            return null;
        }

        // Yalnız istemden oluşan satırlar: "->", "-> ", "[vxWorks]# ", "SHELL> "
        private static readonly Regex PromptOnly =
            new Regex(@"^\s*(?:->|\[?[\w\-\.]{1,24}\]?\s?[>#])\s*$", RegexOptions.Compiled);

        // Satırın başındaki istem (ör. "-> ls \"/ata0a\"" ekosunda)
        private static readonly Regex LeadingPrompt = new Regex(@"^\s*->\s*", RegexOptions.Compiled);

        // VxWorks: sembol tablosunda olmayan fonksiyon çağrılınca "undefined symbol: xdelete" basılır ve
        // fonksiyon HİÇ çalıştırılmaz (kartta bir şey değişmez).
        private static readonly Regex UndefinedSymbolLine =
            new Regex(@"undefined\s+symbol\s*:?\s*([A-Za-z_]\w*)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public string Command { get; private set; }
        /// <summary>Karttan gelen ham metin (tanılama paneli için).</summary>
        public string Raw { get; private set; }
        /// <summary>Eko ve dönüş satırı çıkarılmış metin çıktısı (satırlar).</summary>
        public List<string> OutputLines { get; private set; }
        /// <summary>Kabuğun dönüş değeri; cevapta bulunamadıysa null.</summary>
        public int? ReturnCode { get; private set; }
        /// <summary>Dönüş değerinin onaltılık yazımı ("0x81000000"); adres döndüren komutlar (malloc) için.</summary>
        public string ReturnHex { get; private set; }
        public bool TimedOut { get; internal set; }
        /// <summary>Gönderilemedi / bağlı değil gibi durumlarda kullanıcıya gösterilecek Türkçe mesaj.</summary>
        public string Failure { get; private set; }
        /// <summary>
        /// Komutun ekosundan ÖNCE yakalanan metin: başka bir komutun (ör. terminalin) gecikmiş cevabıdır,
        /// bu komuta ait değildir. Oturum bunu terminale geri verir.
        /// </summary>
        public string Preamble { get; private set; }

        /// <summary>Komut kartın imajında (sembol tablosunda) yoksa o komutun adı; varsa null.</summary>
        public string UndefinedSymbol { get; private set; }

        public bool IsSuccess { get { return Failure == null && !TimedOut && UndefinedSymbol == null && ReturnCode == 0; } }

        public static bool HasReturnValue(string raw)
        {
            foreach (string line in raw.Split('\n'))
                if (ValueLine.IsMatch(line)) return true;
            return false;
        }

        // Kabuk hataları: bu durumlarda "value = …" satırı BASILMAZ, ardından doğrudan istem gelir
        private static readonly Regex ShellError =
            new Regex(@"undefined\s+symbol|syntax\s+error", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex EndsWithPrompt = new Regex(@"\n\s*->\s*$", RegexOptions.Compiled);

        /// <summary>Kabuk, komutu hiç çalıştırmadan hata verdi (eksik komut / sözdizimi).</summary>
        public static bool HasShellError(string raw)
        {
            return ShellError.IsMatch(raw);
        }

        /// <summary>Çıktı kabuk istemiyle ("-> ") bitiyor: kabuk yeni komut bekliyor.</summary>
        public static bool EndsAtPrompt(string raw)
        {
            return EndsWithPrompt.IsMatch(raw);
        }

        public static ShellResponse Failed(string command, string message, string raw)
        {
            return new ShellResponse { Command = command, Raw = raw ?? "", OutputLines = new List<string>(), Failure = message };
        }

        /// <param name="stripPrompts">false: istem gibi görünen satırları atma (dosya içeriği görüntülerken).</param>
        public static ShellResponse Parse(string command, string raw, bool stripPrompts = true)
        {
            var r = new ShellResponse { Command = command, Raw = raw ?? "", OutputLines = new List<string>(), Preamble = "" };
            Match us = UndefinedSymbolLine.Match(r.Raw);
            if (us.Success) r.UndefinedSymbol = us.Groups[1].Value;
            List<string> lines = r.Raw.Split('\n').Select(l => l.TrimEnd('\r')).ToList();

            // Dönüş değeri: SON "value = N" satırı. Ondan sonrası (istem) çıktıya dahil değildir.
            int valueIdx = -1;
            string beforeValue = "";   // aynı satırda dönüş değerinden önce basılan çıktı (ör. hata mesajı)
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                Match m = ValueLine.Match(lines[i]);
                if (m.Success)
                {
                    r.ReturnCode = ReturnValue(m.Groups[1].Value, m.Groups[2].Value);
                    r.ReturnHex = m.Groups[2].Value;
                    valueIdx = i;
                    int at = lines[i].IndexOf("value", m.Index, StringComparison.OrdinalIgnoreCase);
                    beforeValue = at > 0 ? lines[i].Substring(0, at).TrimEnd() : "";
                    break;
                }
            }
            int end = valueIdx >= 0 ? valueIdx : lines.Count;

            // Komutun ekosu nerede? (ilk eşleşen satır). Öncesi başka bir komuta aittir.
            string cmdTrim = command.Trim();
            int echoIdx = -1;
            for (int i = 0; i < end; i++)
            {
                if (LeadingPrompt.Replace(lines[i], "").Trim() == cmdTrim) { echoIdx = i; break; }
            }
            if (echoIdx > 0)
            {
                var pre = lines.Take(echoIdx).ToList();
                // Ekodan hemen önceki istem ("-> ") komutun kendi satırıdır; terminale iade edilecek kısma dahil değil
                string last = pre[pre.Count - 1];
                Match pm = LeadingPrompt.Match(lines[echoIdx]);
                r.Preamble = string.Join("\n", pre) + "\n";
                if (!pm.Success && PromptOnly.IsMatch(last)) r.Preamble = string.Join("\n", pre);
            }

            for (int i = echoIdx + 1; i < end; i++)
            {
                string line = lines[i];
                if (echoIdx < 0 && r.OutputLines.Count == 0 && line.Trim().Length == 0) continue;
                if (stripPrompts && PromptOnly.IsMatch(line)) continue;
                r.OutputLines.Add(line);
            }
            if (beforeValue.Trim().Length > 0 && !PromptOnly.IsMatch(beforeValue) && valueIdx > echoIdx) r.OutputLines.Add(beforeValue);
            // Sondaki boş satırları at
            while (r.OutputLines.Count > 0 && r.OutputLines[r.OutputLines.Count - 1].Trim().Length == 0)
                r.OutputLines.RemoveAt(r.OutputLines.Count - 1);
            return r;
        }
    }

    public enum FsKind { Device, Folder, File, Unknown }

    public sealed class FsEntry
    {
        public string Name { get; set; }
        public string FullPath { get; set; }
        /// <summary>Unknown: düz "ls" çıktısı türü belirtmiyorsa. Açılmaya çalışılınca Folder ya da File'a döner.</summary>
        public FsKind Kind { get; set; }
        /// <summary>Boyut (bayt); yalnız "ll" çıktısında bilinir.</summary>
        public long? Size { get; set; }
        /// <summary>
        /// Kart öğenin bilgisini okuyamadı ("ll" satırı "?---------" ile başlıyor; ör. bozuk dosya kaydı ya da öğe o sırada
        /// siliniyor). Türü, boyutu ve tarihi bilinmez (G66.1).
        /// </summary>
        public bool Unreadable { get; set; }
        /// <summary>Değiştirilme zamanı, kartın yazdığı gibi (ör. "Jun 12 14:30"); yalnız "ll" çıktısında.</summary>
        public string Modified { get; set; }
        /// <summary>
        /// Yalnız cihazlar için: içine girilmeye çalışıldı ve kart listelemeyi reddetti (dönüş değeri 0 değil).
        /// Cihaz listede kalır, türünde "girilemiyor" yazar.
        /// </summary>
        public bool NotEnterable { get; set; }
        /// <summary>NotEnterable ise kartın döndürdüğü değer (biliniyorsa).</summary>
        public int? NotEnterableCode { get; set; }
        /// <summary>Yalnız cihazlar için: birimin toplam / boş alanı (dosFsShow ile, arka planda öğrenilir — G34).</summary>
        public DeviceSpace Space { get; set; }

        public string SizeText
        {
            get
            {
                if (Kind == FsKind.Device) return Space != null ? Space.Text : "";
                if (!Size.HasValue || Kind == FsKind.Folder) return "";
                long b = Size.Value;
                if (b < 1024) return b + " B";
                if (b < 1024 * 1024) return (b / 1024.0).ToString("0.#") + " KB";
                return (b / (1024.0 * 1024.0)).ToString("0.##") + " MB";
            }
        }

        public string KindText
        {
            get
            {
                switch (Kind)
                {
                    case FsKind.Device:
                        return NotEnterable
                            ? "Cihaz · girilemiyor" + (NotEnterableCode.HasValue ? " (" + NotEnterableCode.Value + ")" : "")
                            : "Cihaz";
                    case FsKind.Folder: return "Klasör";
                    case FsKind.File: return "Dosya";
                    default: return Unreadable ? "Bilgisi okunamıyor" : "Klasör / dosya";
                }
            }
        }
    }

    /// <summary>Birimin kapasitesi: toplam = sektör sayısı × sektör boyutu, kullanılan = toplam − boş (Windows'taki gibi).</summary>
    public sealed class DeviceSpace
    {
        public long Total;
        /// <summary>Boş alan (bayt); kart yazmadıysa -1.</summary>
        public long Free = -1;

        public bool HasFree { get { return Free >= 0; } }
        public long Used { get { return HasFree ? Math.Max(0, Total - Free) : -1; } }
        public double UsedRatio { get { return HasFree && Total > 0 ? Math.Min(1.0, Math.Max(0.0, (double)Used / Total)) : -1; } }

        /// <summary>Boyut sütunu: "226 MB boş / 250 MB".</summary>
        public string Text
        {
            get { return HasFree ? FormatBytes(Free) + " boş / " + FormatBytes(Total) : FormatBytes(Total); }
        }

        /// <summary>Durum satırı: "250 MB · 24 MB kullanılan (%10) · 226 MB boş".</summary>
        public string Detail
        {
            get
            {
                if (!HasFree) return FormatBytes(Total) + " toplam";
                return FormatBytes(Total) + " toplam  ·  " + FormatBytes(Used) + " kullanılan (%" + Math.Round(UsedRatio * 100) + ")  ·  " +
                       FormatBytes(Free) + " boş";
            }
        }

        public static string FormatBytes(long b)
        {
            if (b < 1024) return b + " B";
            if (b < 1024L * 1024) return (b / 1024.0).ToString("0.#") + " KB";
            if (b < 1024L * 1024 * 1024) return (b / (1024.0 * 1024.0)).ToString("0.#") + " MB";
            return (b / (1024.0 * 1024.0 * 1024.0)).ToString("0.##") + " GB";
        }
    }

    /// <summary>
    /// dosFsShow çıktısından birimin kapasitesi (G34). Örnek (VxWorks 6.4):
    /// <code>
    ///  - total number of sectors:            512,000
    ///  - bytes per sector:                   512
    ///  - free space on volume:              237,449,216 bytes
    /// </code>
    /// Sayılardaki binlik ayırıcılar (virgül / nokta) yok sayılır. Toplam bulunamazsa null.
    /// </summary>
    public static class DosFsShowParser
    {
        private static readonly Regex Sectors = new Regex(@"total\s+number\s+of\s+sectors\s*:\s*([\d,\.]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex BytesPerSector = new Regex(@"bytes\s+per\s+sector\s*:\s*([\d,\.]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex FreeSpace = new Regex(@"free\s+space\s+on\s+volume\s*:\s*([\d,\.]+)\s*bytes", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static DeviceSpace Parse(IEnumerable<string> lines)
        {
            if (lines == null) return null;
            string text = string.Join("\n", lines);
            long sectors = Number(Sectors, text), bps = Number(BytesPerSector, text), free = Number(FreeSpace, text);
            if (sectors <= 0 || bps <= 0) return null;
            var s = new DeviceSpace { Total = sectors * bps, Free = free };
            if (s.Free > s.Total) s.Free = s.Total;
            return s;
        }

        private static long Number(Regex re, string text)
        {
            Match m = re.Match(text);
            if (!m.Success) return -1;
            string digits = m.Groups[1].Value.Replace(",", "").Replace(".", "");
            long v;
            return long.TryParse(digits, out v) ? v : -1;
        }
    }

    public static class FsPath
    {
        public static string Join(string dir, string name)
        {
            if (string.IsNullOrEmpty(dir)) return name;
            return dir.EndsWith("/") || dir.EndsWith(":") ? dir + name : dir + "/" + name;
        }

        /// <summary>Kabuk için çift tırnaklı dize: ls "/ata0a/dir"</summary>
        public static string Quote(string path)
        {
            return "\"" + path.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        /// <summary>Kart dosya adı için geçersiz karakterler (kabuk tırnağı ve yol ayırıcıları dahil).</summary>
        public static bool IsValidName(string name, out string reason)
        {
            reason = null;
            if (string.IsNullOrWhiteSpace(name)) { reason = "Ad boş olamaz."; return false; }
            if (name.Trim() == "." || name.Trim() == "..") { reason = "\".\" ve \"..\" ad olarak kullanılamaz."; return false; }
            foreach (char c in name)
            {
                if ("/\\\":*?<>|".IndexOf(c) >= 0 || c < 32) { reason = "Ad şu karakterleri içeremez:  / \\ \" : * ? < > |"; return false; }
            }
            if (name != name.Trim()) { reason = "Ad boşlukla başlayamaz ya da bitemez."; return false; }
            return true;
        }

        public static string LastSegment(string path)
        {
            string p = path.TrimEnd('/');
            int i = Math.Max(p.LastIndexOf('/'), p.LastIndexOf(':'));
            return i >= 0 && i < p.Length - 1 ? p.Substring(i + 1) : p;
        }
    }

    /// <summary>
    /// "devs" çıktısını ayrıştırır ve yalnız NAME sütununu (ls ile açılacak cihaz yolu) döndürür.
    /// Desteklenen biçimler:
    ///   drv refs name          drv name
    ///     0 [ 2] /null           0 /null
    ///     8 [ 1] /ata0a          8 /ata0a
    ///     9    3 /ram0
    /// Başlık satırında "name" sütununun yeri bulunur; refs köşeli parantezli ya da düz sayı olabilir.
    /// </summary>
    public static class DevsParser
    {
        private static readonly Regex Header = new Regex(@"^\s*drv\b.*\bname\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        // drv  refs  name  (refs: "[ 2]", "[2]" ya da "2")
        private static readonly Regex ThreeColumns = new Regex(@"^\s*(\d+)\s+(?:\[\s*\d+\s*\]|\d+)\s+(\S.*?)\s*$", RegexOptions.Compiled);
        // drv  name
        private static readonly Regex TwoColumns = new Regex(@"^\s*(\d+)\s+(\S.*?)\s*$", RegexOptions.Compiled);

        public static List<string> Parse(IEnumerable<string> lines)
        {
            var result = new List<string>();
            bool? hasRefs = null;      // başlıktan öğrenilir; başlık yoksa satırın biçiminden anlaşılır
            int nameColumn = -1;

            foreach (string raw in lines)
            {
                string line = raw.TrimEnd();
                if (line.Trim().Length == 0) continue;

                if (Header.IsMatch(line))
                {
                    hasRefs = Regex.IsMatch(line, @"\brefs\b", RegexOptions.IgnoreCase);
                    nameColumn = line.IndexOf("name", StringComparison.OrdinalIgnoreCase);
                    continue;
                }

                string name = null;
                Match m3 = ThreeColumns.Match(line);
                if (hasRefs != false && m3.Success)
                {
                    name = m3.Groups[2].Value;
                }
                else if (hasRefs == true && nameColumn > 0 && line.Length > nameColumn && line[nameColumn - 1] == ' ')
                {
                    name = line.Substring(nameColumn).Trim();        // sütun hizasından oku (son çare)
                }
                else
                {
                    Match m2 = TwoColumns.Match(line);
                    if (m2.Success) name = m2.Groups[2].Value;
                    else if (line.Trim().IndexOf(' ') < 0) name = line.Trim();
                }

                if (!string.IsNullOrEmpty(name) && !result.Contains(name)) result.Add(name);
            }
            return result;
        }
    }

    /// <summary>
    /// "ls" çıktısını ayrıştırır. Desteklenen biçimler: satır başına bir ad, sütunlu liste (2+ boşluk),
    /// tam yol önekli satırlar, "/" ile biten klasörler, "&lt;DIR&gt;" işaretli satırlar ve uzun biçim (drwx... ad).
    /// Tür belirtilmeyen adlar uzantılıysa Dosya, değilse Unknown olur (açılınca kesinleşir).
    /// </summary>
    public static class LsParser
    {
        // ll: "drwxrwxrwx  1 0       0        2048 Jun 12 14:30 BOOT" (gid sütunu olmayabilir)
        // İlk karakter türdür: d klasör, - dosya, l bağlantı …; "?" kart öğenin bilgisini okuyamadı (G66.1)
        private static readonly Regex LongFormatDetailed = new Regex(
            @"^\s*([dlbcps?\-])[rwxsStT\-]{9}\S*\s+(\d+)\s+(\d+)\s+(?:(\d+)\s+)?(\d+)\s+([A-Za-z]{3})\s+(\d{1,2})\s+(\d{1,2}:\d{2}|\d{4})\s+(.+?)\s*$",
            RegexOptions.Compiled);
        // ll başlığı: "Listing Directory /ata0a:"
        private static readonly Regex ListingHeader = new Regex(@"^\s*Listing\s+Director", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex LongFormat =
            new Regex(@"^\s*([dlbcps?\-])[rwxsStT\-]{9}\S*\s+.*?\s(?:\d{1,2}:\d{2}|\d{4})\s+(.+?)\s*$", RegexOptions.Compiled);
        // "ll" satırı gibi başlayan ama okunamayan satır (ör. adı boş): sütunlara bölünmez, yoksa parçaları dosya görünür (G66.1)
        private static readonly Regex ModeColumn = new Regex(@"^\s*\S[rwxsStT\-]{9}\S*\s+\d+\s", RegexOptions.Compiled);
        private static readonly Regex DirMarker = new Regex(@"<DIR>\s+(.+?)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Columns = new Regex(@"\s{2,}|\t", RegexOptions.Compiled);
        private static readonly Regex Extension = new Regex(@"[^.]\.[A-Za-z0-9_]{1,5}$", RegexOptions.Compiled);

        /// <summary>Çıktı gerçekten bir "ll" listesi mi (başlık ya da yetki sütunlu satır var)? Başka komutun gecikmiş cevabı değil.</summary>
        public static bool LooksLikeLongListing(IEnumerable<string> lines)
        {
            return lines.Any(l => ListingHeader.IsMatch(l) || ModeColumn.IsMatch(l));
        }

        public static List<FsEntry> Parse(IEnumerable<string> lines, string dirPath)
        {
            var result = new List<FsEntry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string raw in lines)
            {
                string line = raw.TrimEnd();
                if (line.Trim().Length == 0 || ListingHeader.IsMatch(line)) continue;

                Match ld = LongFormatDetailed.Match(line);
                if (ld.Success)
                {
                    FsEntry e = Add(result, seen, dirPath, ld.Groups[9].Value, KindOf(ld.Groups[1].Value));
                    if (e != null && ld.Groups[1].Value == "?") e.Unreadable = true;
                    else if (e != null)
                    {
                        long size;
                        if (long.TryParse(ld.Groups[5].Value, out size)) e.Size = size;
                        e.Modified = ld.Groups[6].Value + " " + ld.Groups[7].Value + " " + ld.Groups[8].Value;
                    }
                    continue;
                }

                Match lm = LongFormat.Match(line);
                if (lm.Success)
                {
                    FsEntry e = Add(result, seen, dirPath, lm.Groups[2].Value, KindOf(lm.Groups[1].Value));
                    if (e != null && lm.Groups[1].Value == "?") e.Unreadable = true;
                    continue;
                }
                if (ModeColumn.IsMatch(line)) continue;
                Match dm = DirMarker.Match(line);
                if (dm.Success)
                {
                    Add(result, seen, dirPath, dm.Groups[1].Value, FsKind.Folder);
                    continue;
                }
                foreach (string token in Columns.Split(line.Trim()))
                    Add(result, seen, dirPath, token, null);
            }
            return result;
        }

        /// <summary>"ll" satırının tür karakteri → tür; "?" (kart okuyamadı) bilinmiyor.</summary>
        private static FsKind KindOf(string type)
        {
            return type == "d" ? FsKind.Folder : type == "?" ? FsKind.Unknown : FsKind.File;
        }

        private static FsEntry Add(List<FsEntry> list, HashSet<string> seen, string dirPath, string token, FsKind? kind)
        {
            string name = token.Trim();
            if (name.Length == 0) return null;

            // Tam yol önekini kaldır: "/ata0a/vxWorks" → "vxWorks"
            string prefix = dirPath.EndsWith("/") || dirPath.EndsWith(":") ? dirPath : dirPath + "/";
            if (name.StartsWith(prefix, StringComparison.Ordinal) && name.Length > prefix.Length)
                name = name.Substring(prefix.Length);

            if (name.EndsWith("/"))
            {
                name = name.TrimEnd('/');
                kind = FsKind.Folder;
            }
            if (name.Length == 0 || name == "." || name == ".." || !seen.Add(name)) return null;

            FsKind k = kind ?? (Extension.IsMatch(name) ? FsKind.File : FsKind.Unknown);
            var entry = new FsEntry { Name = name, FullPath = FsPath.Join(dirPath, name), Kind = k };
            list.Add(entry);
            return entry;
        }
    }

    /// <summary>Dosya gezgininde bir konum: kök (cihaz listesi) ya da bir cihaz altındaki yol.</summary>
    public sealed class FsLocation
    {
        public static readonly FsLocation Root = new FsLocation(null, null);

        public FsLocation(string device, string path)
        {
            Device = device;
            Path = path;
        }

        public string Device { get; private set; }
        public string Path { get; private set; }
        public bool IsRoot { get { return Path == null; } }

        public bool Same(FsLocation other)
        {
            return other != null && Device == other.Device && Path == other.Path;
        }
    }

    public sealed class Breadcrumb
    {
        public string Label { get; set; }
        public FsLocation Location { get; set; }
    }

    /// <summary>Dosya Gezgini işleminin sonucu (kullanıcıya gösterilecek Türkçe mesajla).</summary>
    public sealed class OpResult
    {
        public bool Ok { get; set; }
        public string Message { get; set; }
        /// <summary>Komut kartın imajında yoksa adı (uyarı olarak gösterilir).</summary>
        public string MissingCommand { get; set; }
        public ShellResponse Response { get; set; }
        /// <summary>Hata değil bilgi (ör. "bu bir dosya"): bilgi şeridinde gösterilir.</summary>
        public bool IsNotice { get; set; }
        /// <summary>Hata değil uyarı (ör. içine girilemeyen cihaz): uyarı rengiyle gösterilir.</summary>
        public bool IsWarning { get; set; }

        /// <summary>Olay günlüğü için tam ayrıntı (ekrandaki ileti kısaltılmışsa, ör. ilk 5 dosyadan sonrası "…"); yoksa null.</summary>
        public string Detail { get; set; }

        public static OpResult Success(string message) { return new OpResult { Ok = true, Message = message }; }
        public static OpResult Fail(string message) { return new OpResult { Ok = false, Message = message }; }
    }

    /// <summary>Klasör yüklemesinde kopyalanamayan dosyalar: ekran için kısa (ilk 5 + "…"), olay günlüğü için tam liste.</summary>
    public sealed class FolderCopyFailure
    {
        public string Short;
        public string Full;
    }

    /// <summary>
    /// Bir kartın dosya sistemi için gezinme ve işlem modeli (arayüzden bağımsız, test edilebilir).
    /// Komutları verilen yürütücüyle (kartın MEVCUT oturumu üzerinden) çalıştırır; ayrı bağlantı açmaz.
    /// Listeleme "ll" ile yapılır (tür / boyut / tarih); kartın imajında "ll" yoksa "ls"e dönülür.
    /// Her komut için: komut kartta yoksa ("undefined symbol") uyarı, dönüş değeri 0 değilse hata;
    /// hata durumunda görüntülenen içerik DEĞİŞTİRİLMEZ.
    /// </summary>
    /// <summary>
    /// Dosya gezgininin komutları çalıştırdığı kart oturumu (G42): art arda aktarım komutları için hızlı yol, aktarım
    /// sürerken kullanıcı komutlarının bekletilmesi ve yarım kalan aktarımın kartta bıraktıklarının temizlenmesi.
    /// </summary>
    public interface ITransferHost
    {
        Task<ShellResponse> ExecuteAsync(string command, int idleTimeoutSec, bool chained);
        IDisposable BeginTransfer();
        void AddCleanup(string key, string command, int order, bool sameBootOnly, uint? bootTick);
        void RemoveCleanup(string key);
        /// <summary>Kartın olay günlüğüne kullanıcıya yönelik bir kayıt ekler (G49).</summary>
        void LogEvent(string category, string message);
    }

    public sealed class FileBrowser
    {
        /// <summary>Kısa komutlar için sessizlik zaman aşımı (sn).</summary>
        public const int ShortTimeoutSec = 4;
        /// <summary>copy / xcopy / xdelete gibi uzun sürebilen komutlar için (sn).</summary>
        public const int LongTimeoutSec = 300;

        private readonly Func<string, int, Task<ShellResponse>> _exec;
        private readonly Stack<FsLocation> _back = new Stack<FsLocation>();
        private bool _loaded;
        private string _listCommand = "ll";

        public FileBrowser(Func<string, int, Task<ShellResponse>> exec)
        {
            _exec = exec;
            Current = FsLocation.Root;
            Entries = new List<FsEntry>();
        }

        /// <summary>Kartın oturumu üzerinden: aktarım sırasında kullanıcı komutları bekletilir, yarım kalanlar temizlenir (G42).</summary>
        public FileBrowser(ITransferHost host)
            : this((c, t) => host.ExecuteAsync(c, t, false))
        {
            _host = host;
        }

        private readonly ITransferHost _host;
        /// <summary>Aktarım başında kartın tickGet değeri (yarım kalan kaynakları yeniden bağlanınca güvenle temizlemek için).</summary>
        private uint? _bootTick;

        private IDisposable BeginTransferScope()
        {
            _bootTick = null;
            return _host != null ? _host.BeginTransfer() : null;
        }

        public FsLocation Current { get; private set; }
        public List<FsEntry> Entries { get; private set; }
        public bool Loaded { get { return _loaded; } }
        public bool Busy { get; private set; }
        /// <summary>Son işlemin hata mesajı (Türkçe); başarılıysa null.</summary>
        public string Error { get; private set; }
        /// <summary>Son işlem komut eksikliğinden başarısız olduysa true (uyarı rengiyle gösterilir).</summary>
        public bool ErrorIsWarning { get; private set; }
        /// <summary>Bilgi mesajı (ör. "klasör oluşturuldu"); yoksa null.</summary>
        public string Notice { get; private set; }
        /// <summary>Şu an çalışan komut / işlem (yükleniyor durumu için).</summary>
        public string PendingCommand { get; private set; }
        public ShellResponse LastResponse { get; private set; }
        public bool CanGoBack { get { return _back.Count > 0; } }
        /// <summary>Listeleme komutu: "ll" (varsayılan) ya da kartta ll yoksa "ls".</summary>
        public string ListCommand { get { return _listCommand; } }
        /// <summary>
        /// İçine girilmeye çalışılıp girilemeyen cihazlar (cihaz → kartın dönüş değeri). Cihazlar listesinde
        /// "girilemiyor" olarak işaretlenir. Kart değişince / Cihazlar'da Yenile ile temizlenir.
        /// Cihazlar önceden denetlenmez (G27): "devs" ile hepsi hemen listelenir, denetim yalnız içine girerken yapılır.
        /// </summary>
        private readonly Dictionary<string, int?> _notEnterable = new Dictionary<string, int?>(StringComparer.Ordinal);

        /// <summary>İçinde bulunulan klasör (kökteyken null).</summary>
        public string CurrentDirectory { get { return Current.IsRoot ? null : Current.Path; } }

        public event Action Changed;

        public List<Breadcrumb> Breadcrumbs
        {
            get
            {
                var list = new List<Breadcrumb> { new Breadcrumb { Label = "Cihazlar", Location = FsLocation.Root } };
                if (Current.IsRoot) return list;
                string dev = Current.Device;
                list.Add(new Breadcrumb { Label = dev, Location = new FsLocation(dev, dev) });
                string rest = Current.Path.Length > dev.Length ? Current.Path.Substring(dev.Length).Trim('/') : "";
                string acc = dev;
                foreach (string seg in rest.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    acc = FsPath.Join(acc, seg);
                    list.Add(new Breadcrumb { Label = seg, Location = new FsLocation(dev, acc) });
                }
                return list;
            }
        }

        // ---------- Gezinme ----------

        public Task<bool> LoadDevicesAsync()
        {
            if (!Busy) { _notEnterable.Clear(); ClearSpace(); ResetDeviceProbe(); }   // kart yeniden seçildi / bağlandı: işaretler, boyutlar ve cihaz denetimi sıfırlanır
            return NavigateAsync(FsLocation.Root, true, null);
        }

        public Task<bool> OpenAsync(FsEntry entry)
        {
            if (entry.Kind == FsKind.File)
            {
                Error = null;
                Notice = "\"" + entry.Name + "\" bir dosya. İçeriğine bakmak için \"Görüntüle\"yi kullanın.";
                Raise();
                return Task.FromResult(false);
            }
            string device = entry.Kind == FsKind.Device ? entry.FullPath : Current.Device;
            return NavigateAsync(new FsLocation(device, entry.FullPath), true, entry);
        }

        public async Task<bool> BackAsync()
        {
            if (_back.Count == 0 || Busy) return false;
            FsLocation target = _back.Pop();
            bool ok = await NavigateAsync(target, false, null);
            if (!ok) _back.Push(target);       // başarısızsa geri yığını bozulmasın
            return ok;
        }

        public Task<bool> RefreshAsync()
        {
            if (Current.IsRoot && !Busy) { _notEnterable.Clear(); ClearSpace(); ResetDeviceProbe(); }   // Cihazlar'da Yenile: işaretler, boyutlar ve cihaz denetimi yeniden
            return NavigateAsync(Current, false, null);
        }

        public Task<bool> GoToAsync(FsLocation target)
        {
            if (target.Same(Current)) return RefreshAsync();
            return NavigateAsync(target, true, null);
        }

        private async Task<bool> NavigateAsync(FsLocation target, bool pushHistory, FsEntry fromEntry)
        {
            if (Busy) return false;
            BeginWork(target.IsRoot ? "devs" : _listCommand + " " + FsPath.Quote(target.Path));
            try
            {
                List<FsEntry> entries;
                OpResult r = await ListAsync(target, fromEntry);
                if (!r.Ok)
                {
                    if (r.IsNotice) Notice = r.Message;
                    else SetError(r);
                    return false;
                }
                if (r.Message != null) Notice = r.Message;
                entries = _lastListing;

                if (pushHistory && _loaded && !Current.Same(target)) _back.Push(Current);
                Current = target;
                Entries = entries;
                _loaded = true;
                return true;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("dosya gezgini " + PendingCommand, ex);
                Error = ErrorText.Describe(ex);
                return false;
            }
            finally
            {
                EndWork();
            }
        }

        private List<FsEntry> _lastListing;

        /// <summary>Konumu listeler (_lastListing'e yazar). Başarısızsa Ok=false ve mesaj.</summary>
        private async Task<OpResult> ListAsync(FsLocation target, FsEntry fromEntry)
        {
            _lastListing = null;
            if (target.IsRoot)
            {
                ShellResponse resp = await Exec("devs", ShortTimeoutSec);
                OpResult common = CheckCommon(resp, "devs");
                if (common != null) return common;
                // devs'in dönüş değeri durum kodu değildir (cihaz sayısını döndürür); kontrol edilmez.
                // Cihazlar önceden denetlenmez: hepsi gösterilir, girilip girilemeyeceği içine girilirken anlaşılır (G27).
                List<string> devices = DevsParser.Parse(resp.OutputLines);
                LastResponse = resp;
                // Arka plandaki denetimde erişilemediği anlaşılan cihazlar gösterilmez (G62.5; F5 yeniden denetler)
                _lastListing = devices.Where(d => !_hiddenDevices.Contains(d)).Select(d => DeviceEntry(d)).ToList();
                if (devices.Count == 0)
                    return new OpResult { Ok = true, Message = "Kart \"devs\" komutuna cihaz döndürmedi." };
                return new OpResult { Ok = true };
            }

            string cmd = _listCommand + " " + FsPath.Quote(target.Path);
            PendingCommand = cmd;
            ShellResponse lr = await Exec(cmd, ShortTimeoutSec);
            if (lr.UndefinedSymbol != null && _listCommand == "ll")
            {
                // Kartın imajında ll yok: ls ile dene ve bunu hatırla
                _listCommand = "ls";
                cmd = "ls " + FsPath.Quote(target.Path);
                PendingCommand = cmd;
                lr = await Exec(cmd, ShortTimeoutSec);
            }
            bool openingDevice = fromEntry != null && fromEntry.Kind == FsKind.Device;
            OpResult check = openingDevice
                ? CheckReturn(lr, "\"" + target.Path + "\" cihazının içine girilemiyor",
                              "Bu cihaz bir dosya sistemi değil (ör. /null, /tyCo/0) ya da şu an erişilemiyor.")
                : CheckReturn(lr, "\"" + target.Path + "\" açılamadı", "Erişim yok, yol geçersiz ya da bu bir klasör değil.");
            if (check != null)
            {
                if (openingDevice && check.MissingCommand == null && lr.Failure == null && lr.ReturnCode.HasValue)
                {
                    // Cihaz listede kalır ama "girilemiyor" olarak işaretlenir
                    _notEnterable[fromEntry.FullPath] = lr.ReturnCode;
                    fromEntry.NotEnterable = true;
                    fromEntry.NotEnterableCode = lr.ReturnCode;
                    check.IsWarning = true;
                }
                if (fromEntry != null && fromEntry.Kind == FsKind.Unknown && lr.UndefinedSymbol == null && lr.Failure == null)
                    fromEntry.Kind = FsKind.File;
                return check;
            }

            List<FsEntry> entries = LsParser.Parse(lr.OutputLines, target.Path);

            // Bazı kabuklar dosya için listelemede yalnız dosyanın kendisini gösterir: bu bir klasör değildir
            if (fromEntry != null && fromEntry.Kind != FsKind.Device && entries.Count == 1 &&
                entries[0].Name == fromEntry.Name && entries[0].Kind != FsKind.Folder &&
                lr.OutputLines.Any(l => l.Trim() == fromEntry.Name || l.Trim() == fromEntry.FullPath || l.TrimEnd().EndsWith(" " + fromEntry.Name)))
            {
                fromEntry.Kind = FsKind.File;
                return new OpResult { Ok = false, IsNotice = true, Message = "\"" + fromEntry.Name + "\" bir dosya. İçeriğine bakmak için \"Görüntüle\"yi kullanın." };
            }
            if (fromEntry != null && fromEntry.Kind == FsKind.Unknown) fromEntry.Kind = FsKind.Folder;
            if (openingDevice && fromEntry.NotEnterable)
            {
                // Daha önce girilemeyen cihaz artık açılabiliyor: işaret kaldırılır
                _notEnterable.Remove(fromEntry.FullPath);
                fromEntry.NotEnterable = false;
                fromEntry.NotEnterableCode = null;
            }
            _lastListing = entries;
            return new OpResult { Ok = true };
        }

        // ---------- Cihaz boyutları (G34) ----------

        private const int SpaceTimeoutSec = 20;   // dosFsShow boş alanı hesaplamak için FAT'i tarayabilir
        private readonly Dictionary<string, DeviceSpace> _space = new Dictionary<string, DeviceSpace>(StringComparer.Ordinal);
        private readonly HashSet<string> _spaceTried = new HashSet<string>(StringComparer.Ordinal);
        private bool _spaceRunning;

        /// <summary>Boyutu sorgulanan cihazlar: yalnız /ata… ve /bd… (diskler).</summary>
        public static bool WantsSpace(string device)
        {
            return device != null && (device.StartsWith("/ata", StringComparison.OrdinalIgnoreCase) ||
                                      device.StartsWith("/bd", StringComparison.OrdinalIgnoreCase));
        }

        private void ClearSpace()
        {
            _space.Clear();
            _spaceTried.Clear();
        }

        /// <summary>Yolun bulunduğu cihazın kapasitesi (biliniyorsa), ör. "/ata0a/logs" → /ata0a.</summary>
        public DeviceSpace SpaceForPath(string path, out string device)
        {
            device = null;
            if (string.IsNullOrEmpty(path)) return null;
            DeviceSpace best = null;
            foreach (KeyValuePair<string, DeviceSpace> kv in _space)
            {
                if (path.StartsWith(kv.Key, StringComparison.Ordinal) &&
                    (path.Length == kv.Key.Length || path[kv.Key.Length] == '/') &&
                    (device == null || kv.Key.Length > device.Length))
                {
                    device = kv.Key;
                    best = kv.Value;
                }
            }
            return best;
        }

        /// <summary>
        /// Arka planda bir cihazın boyutunu öğrenir (dosFsShow). Liste hemen gösterilir; boyutlar geldikçe "Boyut"
        /// sütununa yazılır. Yalnız Cihazlar görünürken ve başka işlem yokken, her çağrıda en fazla bir cihaz; her cihaz
        /// bir kez denenir (Yenile / kart değişince yeniden). Kullanıcının komutları kartın komut sırasında bunu bekler,
        /// reddedilmez. "Son cevap" panelini değiştirmez. Bir şey yapıldıysa true.
        /// </summary>
        public async Task<bool> QueryNextSpaceAsync()
        {
            if (_spaceRunning || Busy || !Loaded || !Current.IsRoot) return false;
            string dev = Entries.Where(e => e.Kind == FsKind.Device && WantsSpace(e.FullPath) && !_spaceTried.Contains(e.FullPath))
                                .Select(e => e.FullPath).FirstOrDefault();
            if (dev == null) return false;
            _spaceTried.Add(dev);
            _spaceRunning = true;
            try
            {
                ShellResponse r = await _exec("dosFsShow " + FsPath.Quote(dev), SpaceTimeoutSec);
                if (r != null && r.Failure == null)
                {
                    DeviceSpace sp = DosFsShowParser.Parse(r.OutputLines);
                    if (sp != null)
                    {
                        _space[dev] = sp;
                        foreach (FsEntry e in Entries) if (e.Kind == FsKind.Device && e.FullPath == dev) e.Space = sp;
                        if (_lastListing != null)
                            foreach (FsEntry e in _lastListing) if (e.Kind == FsKind.Device && e.FullPath == dev) e.Space = sp;
                        Raise();
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("dosFsShow " + dev, ex);
            }
            finally
            {
                _spaceRunning = false;
            }
            return true;
        }

        /// <summary>
        /// Diske yazan / diskten silen bir işlemden sonra ilgili disklerin boş alanını yeniden okur (dosFsShow): doluluk
        /// çubukları ve adres çubuğundaki boş alan güncel kalır (G42.4). Yalnız /ata… ve /bd…; "Son cevap" panelini
        /// değiştirmez; okunamazsa eski değer kalır.
        /// </summary>
        private async Task RefreshSpaceAsync(params string[] paths)
        {
            var devices = paths.Where(p => !string.IsNullOrEmpty(p)).Select(DeviceOf).Where(WantsSpace)
                               .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (string dev in devices)
            {
                try
                {
                    ShellResponse r = await _exec("dosFsShow " + FsPath.Quote(dev), SpaceTimeoutSec);
                    if (r == null || r.Failure != null) continue;
                    DeviceSpace sp = DosFsShowParser.Parse(r.OutputLines);
                    if (sp == null) continue;
                    _space[dev] = sp;
                    foreach (FsEntry e in Entries) if (e.Kind == FsKind.Device && e.FullPath == dev) e.Space = sp;
                    if (_lastListing != null)
                        foreach (FsEntry e in _lastListing) if (e.Kind == FsKind.Device && e.FullPath == dev) e.Space = sp;
                }
                catch (Exception ex) { ErrorText.LogTechnical("dosFsShow " + dev, ex); }
            }
            if (devices.Count > 0) Raise();
        }

        // ---------- Cihazları arka planda denetleme (G62.5) ----------

        private readonly HashSet<string> _hiddenDevices = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _probedDevices = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Denetim sıfırlandıkça artar (süren eski denetim sonuçlarını bırakır).</summary>
        public int ProbeGeneration { get; private set; }

        /// <summary>Erişilemediği için listeden kaldırılan cihazlar.</summary>
        public List<string> HiddenDevices { get { return _hiddenDevices.OrderBy(d => d, StringComparer.Ordinal).ToList(); } }

        /// <summary>Cihazlar listesinde henüz denetlenmemiş cihazlar (cihazlar listesinde değilse boş).</summary>
        public List<string> DevicesToProbe()
        {
            if (!_loaded || !Current.IsRoot) return new List<string>();
            return Entries.Where(e => e.Kind == FsKind.Device && !_probedDevices.Contains(e.FullPath)).Select(e => e.FullPath).ToList();
        }

        /// <summary>Yenile / kart yeniden yüklendi: gizlenen cihazlar yeniden gösterilir ve yeniden denetlenir.</summary>
        public void ResetDeviceProbe()
        {
            _hiddenDevices.Clear();
            _probedDevices.Clear();
            ProbeGeneration++;
            ProbeRunning = false;
            ProbeProblem = null;
            _probeResults.Clear();
        }

        private readonly List<string> _probeResults = new List<string>();

        /// <summary>Son denetimde her cihaz için kartın cevabı (ör. "/ata0a: 0", "/x: -1 → gizlendi"); ipucunda gösterilir.</summary>
        public List<string> ProbeResults { get { return new List<string>(_probeResults); } }

        /// <summary>
        /// Cihazlar listesindeki cihazları denetler (G62.5). Karar, cihaza çift tıklayınca verilen kararın aynısıdır
        /// (<see cref="ListAsync"/>: listeleme komutu, yoksa ls; <see cref="CheckReturn"/>): dönüş değeri 0 ise erişilebilir,
        /// okunan bir dönüş değeri 0 dışındaysa erişilemez (gizlenir ve "girilemiyor" diye hatırlanır); cevap gelmediyse ya
        /// da dönüş değeri okunamadıysa listede kalır. <paramref name="exec"/> komutu ikinci (görünmeyen) bağlantıda
        /// çalıştırır; cevap gelmezse null döndürür. Liste bu sırada yenilenirse yarıda bırakılır (false).
        /// </summary>
        public async Task<bool> ProbeDevicesAsync(Func<string, Task<ShellResponse>> exec)
        {
            int gen = ProbeGeneration;
            List<string> todo = DevicesToProbe();
            foreach (string d in todo.Where(IsKnownNonFileSystem).ToList())
            {
                _probeResults.Add(d + ": adından dosya sistemi değil → gizlendi");
                ReportDeviceProbe(gen, d, false);
                todo.Remove(d);
            }
            if (todo.Count == 0) return true;
            SetProbeState(gen, true, null);
            var silent = new List<string>();
            string problem = null;
            try
            {
                foreach (string dev in todo)
                {
                    if (gen != ProbeGeneration) return false;
                    string cmd = _listCommand + " " + FsPath.Quote(dev);
                    ShellResponse lr = await exec(cmd);
                    if (lr != null && lr.UndefinedSymbol != null && _listCommand == "ll")
                    {
                        _listCommand = "ls";
                        cmd = "ls " + FsPath.Quote(dev);
                        lr = await exec(cmd);
                    }
                    if (gen != ProbeGeneration) return false;
                    if (lr == null)
                    {
                        silent.Add(dev);
                        _probeResults.Add(dev + ": cevap gelmedi → listede kaldı");
                        if (silent.Count >= MaxSilentProbes) { problem = "erişim denetimi durdu (" + silent.Count + " cihaz cevap vermedi)"; break; }
                        continue;
                    }
                    if (lr.UndefinedSymbol != null) { problem = "erişim denetlenemedi (kartta " + lr.UndefinedSymbol + " komutu yok)"; break; }
                    OpResult check = CheckReturn(lr, "\"" + dev + "\"", "");
                    if (check == null)
                    {
                        _probeResults.Add(dev + ": 0");
                        ReportDeviceProbe(gen, dev, true);
                    }
                    else if (check.MissingCommand == null && lr.Failure == null && lr.ReturnCode.HasValue)
                    {
                        _probeResults.Add(dev + ": " + lr.ReturnCode.Value + " → gizlendi");
                        _notEnterable[dev] = lr.ReturnCode;
                        ReportDeviceProbe(gen, dev, false);
                    }
                    else
                    {
                        _probeResults.Add(dev + ": dönüş değeri okunamadı → listede kaldı");
                        ReportDeviceProbe(gen, dev, true);
                    }
                }
                if (problem == null && silent.Count > 0) problem = silent.Count + " cihaz cevap vermedi";
                return true;
            }
            finally
            {
                SetProbeState(gen, false, problem);
            }
        }

        private const int MaxSilentProbes = 3;

        /// <summary>Arka plan denetimi sürüyor (durum satırında gösterilir).</summary>
        public bool ProbeRunning { get; private set; }
        /// <summary>Denetim yapılamadıysa ya da bazı cihazlar cevap vermediyse kısa açıklama (yoksa null).</summary>
        public string ProbeProblem { get; private set; }

        /// <summary>Arayüz denetimi başlatınca / bitirince bildirir (eski kuşağın bildirimi yok sayılır).</summary>
        public void SetProbeState(int generation, bool running, string problem)
        {
            if (generation != ProbeGeneration) return;
            if (ProbeRunning == running && ProbeProblem == problem) return;
            ProbeRunning = running;
            ProbeProblem = problem;
            Raise();
        }

        /// <summary>Durum satırı için: gizlenen cihazlar, süren denetim ve sorun (cihazlar listesinde değilse boş).</summary>
        public string ProbeSummary()
        {
            if (!_loaded || !Current.IsRoot) return "";
            var parts = new List<string>();
            if (_hiddenDevices.Count > 0) parts.Add(_hiddenDevices.Count + " erişilemeyen cihaz gizlendi");
            if (ProbeRunning) parts.Add("erişim denetleniyor…");
            else if (ProbeProblem != null) parts.Add(ProbeProblem);
            return string.Join("  ·  ", parts);
        }

        /// <summary>
        /// Arka plan denetiminin sonucu: erişilemeyen cihaz listeden kaldırılır (cihazlar listesindeyse hemen) ve bu kart
        /// için hatırlanır. Erişilebilen ya da sonucu belirsiz olan cihaz listede kalır.
        /// </summary>
        public void ReportDeviceProbe(int generation, string device, bool accessible)
        {
            if (generation != ProbeGeneration || string.IsNullOrEmpty(device)) return;
            _probedDevices.Add(device);
            if (accessible || !_hiddenDevices.Add(device)) return;
            if (_loaded && Current.IsRoot && Entries.Any(e => e.FullPath == device))
            {
                Entries = Entries.Where(e => e.FullPath != device).ToList();
                Raise();
            }
        }

        /// <summary>Adından dosya sistemi olmadığı belli cihazlar (denetlenmeden gizlenir): /null, /tyCo/…, /pty…, /vio, /tgtsvr.</summary>
        public static bool IsKnownNonFileSystem(string device)
        {
            if (string.IsNullOrEmpty(device)) return false;
            string d = device.ToLowerInvariant();
            return d == "/null" || d.StartsWith("/tyco") || d.StartsWith("/pty") || d.StartsWith("/vio") || d.StartsWith("/tgtsvr");
        }

        private FsEntry DeviceEntry(string device)
        {
            int? code;
            bool bad = _notEnterable.TryGetValue(device, out code);
            DeviceSpace space;
            _space.TryGetValue(device, out space);
            return new FsEntry { Name = device, FullPath = device, Kind = FsKind.Device, NotEnterable = bad, NotEnterableCode = bad ? code : null, Space = space };
        }

        // ---------- Dosya / klasör işlemleri ----------

        public Task<OpResult> CreateFolderAsync(string name)
        {
            string reason;
            if (Current.IsRoot) return Task.FromResult(Reject("Klasör oluşturmak için önce bir cihaz açın."));
            if (!FsPath.IsValidName(name, out reason)) return Task.FromResult(Reject(reason));
            if (Entries.Any(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
                return Task.FromResult(Reject("\"" + name + "\" adında bir öğe zaten var."));
            string path = FsPath.Join(Current.Path, name);
            return RunAsync("mkdir " + FsPath.Quote(path), ShortTimeoutSec,
                "\"" + name + "\" klasörü oluşturulamadı", "\"" + name + "\" klasörü oluşturuldu.");
        }

        // ---------- Korunan öğeler ----------

        /// <summary>Kartın açılışı / çalışması için gerekli öğe: bu adlı dosya ya da klasör ve içindekiler silinemez, taşınamaz, yeniden adlandırılamaz.</summary>
        public const string ProtectedName = "EFI";

        public static string ProtectedMessage(string name)
        {
            return "\"" + name + "\" korumalıdır: \"" + ProtectedName + "\" kartın çalışması (açılışı) için gereklidir; " +
                   "silinemez, taşınamaz ve yeniden adlandırılamaz.";
        }

        /// <summary>Ad tam olarak EFI mi (büyük / küçük harf duyarsız; klasörlerin sonundaki / yok sayılır)?</summary>
        public static bool IsProtectedName(string name)
        {
            if (name == null) return false;
            return string.Equals(name.Trim().TrimEnd('/'), ProtectedName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Yol EFI'nin kendisi ya da içinde bir öğe mi (yolun herhangi bir parçası EFI)?</summary>
        public static bool IsProtectedPath(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return false;
            foreach (string part in fullPath.Split('/'))
                if (IsProtectedName(part)) return true;
            return false;
        }

        /// <summary>Korumalı öğe için uyarıyı şeritte gösterir (karta komut gönderilmez).</summary>
        public OpResult RejectProtected(FsEntry e)
        {
            return Reject(ProtectedMessage(e == null ? ProtectedName : e.Name));
        }

        public static bool IsProtected(FsEntry e)
        {
            return e != null && e.Kind != FsKind.Device && (IsProtectedName(e.Name) || IsProtectedPath(e.FullPath));
        }

        // Klasörlerin içi EFI için taranmaz (1.11): kartta tek EFI vardır ve cihazın kökündedir (ör. /ata0a/EFI). Onu
        // içerebilecek tek klasör cihazın kendisidir; cihazlar zaten silinemez / taşınamaz / yeniden adlandırılamaz.
        // EFI'nin kendisi ve içindekiler yoldan tanınır (IsProtected), karta komut gönderilmez. Eskiden xdelete / mv
        // öncesi her alt klasör için ayrı "ll" gönderiliyordu; içindekilerle silme bu yüzden çok yavaştı.

        /// <param name="recursive">Klasör içindekilerle birlikte silinsin (xdelete). false: yalnız boş klasör (rmdir).</param>
        public async Task<OpResult> DeleteAsync(FsEntry entry, bool recursive)
        {
            if (entry.Kind == FsKind.Device) return Reject("Cihazlar silinemez.");
            // EFI korumalı: kendisi ve içindekiler silinemez (yoldan tanınır, karta komut gönderilmez)
            if (IsProtected(entry)) return Reject(ProtectedMessage(entry.Name));
            string cmd;
            int timeout = ShortTimeoutSec;
            if (entry.Kind == FsKind.File) cmd = "rm " + FsPath.Quote(entry.FullPath);
            else if (recursive) { cmd = "xdelete " + FsPath.Quote(entry.FullPath); timeout = LongTimeoutSec; }
            else cmd = "rmdir " + FsPath.Quote(entry.FullPath);

            string failHint = entry.Kind == FsKind.File ? null
                : recursive ? null : "Klasör boş değilse \"İçindekilerle birlikte sil\"i kullanın.";
            OpResult result = await RunAsync(cmd, timeout, "\"" + entry.Name + "\" silinemedi", "\"" + entry.Name + "\" silindi.", failHint, entry);
            if (result.Ok || result.Response != null) await RefreshSpaceAsync(entry.FullPath);
            return result;
        }

        /// <summary>
        /// Birden çok öğeyi siler (G47, çoklu seçim). Her öğe için tek silmedeki kurallar geçerli (EFI korumalı öğe
        /// atlanır; klasörler recursive ise xdelete, değilse rmdir). Liste ve boş alan bir kez, en sonda
        /// yenilenir. Bağlantı koparsa kalanlar denenmez. Sonuç şeritte: kaç öğe silindi, hangileri silinemedi (neden).
        /// </summary>
        public async Task<OpResult> DeleteManyAsync(IList<FsEntry> entries, bool recursive)
        {
            if (Busy) return Reject("Başka bir işlem sürüyor.");
            var targets = entries.Where(e => e.Kind != FsKind.Device).ToList();
            int ok = 0;
            var failed = new List<string>();       // şerit için kısa
            var failedFull = new List<string>();   // olay günlüğü için kartın cevabıyla tam
            bool notEmptyHint = false;
            bool lost = false;
            BeginWork(targets.Count + " öğe siliniyor");
            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    FsEntry e = targets[i];
                    PendingCommand = "Siliniyor (" + (i + 1) + "/" + targets.Count + ")  ·  " + e.FullPath;
                    Raise();
                    if (IsProtected(e)) { failed.Add(e.Name + " (korumalı)"); failedFull.Add(e.Name + " (korumalı)"); continue; }
                    string cmd;
                    int timeout = ShortTimeoutSec;
                    if (e.Kind == FsKind.File) cmd = "rm " + FsPath.Quote(e.FullPath);
                    else if (recursive) { cmd = "xdelete " + FsPath.Quote(e.FullPath); timeout = LongTimeoutSec; }
                    else cmd = "rmdir " + FsPath.Quote(e.FullPath);
                    ShellResponse resp = await Exec(cmd, timeout);
                    OpResult bad = CheckReturn(resp, e.Name, null);
                    if (bad == null) { ok++; continue; }
                    if (resp.Failure != null || bad.MissingCommand != null) { SetError(bad); lost = true; break; }
                    string state = "";
                    if (!resp.ReturnCode.HasValue)
                    {
                        // Cevap okunamadı: silinmiş olabilir, karttan bakılır (G66.6)
                        bool? there = await StillOnCardAsync(e, cmd, resp);
                        if (there == false) { ok++; continue; }
                        state = there == true ? "; hâlâ kartta" : "; silinip silinmediği denetlenemedi";
                    }
                    // Neden tahmin edilmez (eskiden hep "boş değil" yazıyordu): kartın gerçek cevabı gösterilir (G66.2)
                    failed.Add(e.Name + " (" + FailureReason(resp, 60) + state + ")");
                    failedFull.Add(e.Name + " (" + FailureReason(resp, MaxAnswerLength) + state + ")");
                    if (e.Kind == FsKind.Folder && !recursive) notEmptyHint = true;
                }
                if (!lost)
                {
                    await RefreshListingQuietly();
                    await RefreshSpaceAsync(targets.Select(t => t.FullPath).FirstOrDefault());
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("çoklu silme", ex);
                failed.Add(ErrorText.Describe(ex));
                failedFull.Add(ErrorText.Describe(ex));
            }
            finally
            {
                EndWork();
            }
            string hint = notEmptyHint ? "  Klasör boş değilse \"İçindekilerle birlikte sil\"i kullanın." : "";
            string head = ok + " öğe silindi" + (failed.Count > 0 ? "; " + failed.Count + " silinemedi: " : "");
            string msg = head + string.Join(", ", failed.Take(6)) + (failed.Count > 6 ? " …" : "") + "." + hint;
            string full = head + string.Join(", ", failedFull) + "." + hint;
            if (Error == null)
            {
                if (failed.Count > 0) ShowWarning(msg); else Notice = msg;
            }
            Raise();
            LogEvent(CardEventLog.Files, "Çoklu silme: " + full + (lost && Error != null ? "  Bağlantı koptu: " + Error : ""));
            return new OpResult { Ok = failed.Count == 0 && !lost, Message = msg, Detail = full };
        }

        public async Task<OpResult> RenameAsync(FsEntry entry, string newName)
        {
            string reason;
            if (entry.Kind == FsKind.Device) return Reject("Cihazlar yeniden adlandırılamaz.");
            if (IsProtected(entry)) return Reject(ProtectedMessage(entry.Name));
            if (!FsPath.IsValidName(newName, out reason)) return Reject(reason);
            if (newName == entry.Name) return Reject("Yeni ad eskisiyle aynı.");
            if (Entries.Any(e => e != entry && string.Equals(e.Name, newName, StringComparison.OrdinalIgnoreCase)))
                return Reject("\"" + newName + "\" adında bir öğe zaten var.");
            string dst = FsPath.Join(ParentOf(entry), newName);
            return await RunAsync("mv " + FsPath.Quote(entry.FullPath) + ", " + FsPath.Quote(dst), ShortTimeoutSec,
                "\"" + entry.Name + "\" yeniden adlandırılamadı", "\"" + entry.Name + "\" → \"" + newName + "\"");
        }

        /// <summary>Öğeyi kart içinde başka bir klasöre taşır (mv) ya da kopyalar (dosya: copy, klasör: xcopy).</summary>
        public async Task<OpResult> TransferAsync(FsEntry entry, string destDir, bool copy, TransferProgress tp = null)
        {
            if (Busy) { if (tp != null) tp.Finished = true; return Reject("Başka bir işlem sürüyor."); }
            _tp = tp;
            using (BeginTransferScope())
            {
                try { return await TransferCoreAsync(entry, destDir, copy); }
                finally { if (tp != null) tp.Finished = true; _tp = null; }
            }
        }

        private async Task<OpResult> TransferCoreAsync(FsEntry entry, string destDir, bool copy)
        {
            if (entry.Kind == FsKind.Device) return Reject("Cihazlar taşınamaz / kopyalanamaz.");
            if (string.IsNullOrWhiteSpace(destDir)) return Reject("Hedef klasör belirtilmedi.");
            destDir = destDir.TrimEnd('/');
            if (destDir == ParentOf(entry).TrimEnd('/'))
                return Reject("Öğe zaten bu klasörde.");
            if (destDir == entry.FullPath || destDir.StartsWith(entry.FullPath + "/"))
                return Reject("Bir klasör kendi içine taşınamaz / kopyalanamaz.");
            if (!copy)
            {
                // EFI taşınırsa (yerinden çıkarsa) kart açılamaz: kendisi ve içindekiler taşınamaz
                if (IsProtected(entry)) return Reject(ProtectedMessage(entry.Name));
            }

            string dst = FsPath.Join(destDir, entry.Name);
            string verb = copy ? "kopyalandı" : "taşındı";
            string cmd;
            if (!copy) cmd = "mv " + FsPath.Quote(entry.FullPath) + ", " + FsPath.Quote(dst);
            else if (entry.Kind == FsKind.File) cmd = "copy " + FsPath.Quote(entry.FullPath) + ", " + FsPath.Quote(dst);
            else cmd = "xcopy " + FsPath.Quote(entry.FullPath) + ", " + FsPath.Quote(dst);

            // Veri gerçekten kopyalanıyor mu? Kopyalamada her zaman; taşımada yalnız diskler arasında (aynı diskte mv bir
            // yeniden adlandırmadır, anında biter). Bekleme süresi verinin boyutuna göre (G42).
            bool crossDevice = !string.Equals(DeviceOf(entry.FullPath), DeviceOf(destDir), StringComparison.OrdinalIgnoreCase);
            bool movesData = copy || crossDevice;
            int timeout = ShortTimeoutSec;
            long bytes = 0;
            int files = 1;
            if (movesData)
            {
                if (entry.Kind == FsKind.File) bytes = entry.Size ?? 0;
                else
                {
                    var tree = new FolderTree();
                    OpResult scan = await CollectTreeAsync(entry, tree);
                    if (scan.Ok)
                    {
                        foreach (KeyValuePair<string, FsEntry> f in tree.Files) bytes += f.Value.Size ?? 0;
                        files = tree.Files.Count;
                    }
                    else bytes = -1;   // boyut öğrenilemedi
                }
                timeout = bytes >= 0 ? CopyTimeoutSec(bytes) : CopyTimeoutSec(4L * 1024 * 1024 * 1024);
                if (entry.Kind == FsKind.File && bytes >= PartThresholdBytes)
                {
                    int rejects = _rejectCount;
                    OpResult large = await CardCopyLargeAsync(entry, dst, !copy, destDir, verb);
                    LogResult(large, rejects, CardEventLog.Transfer, "\"" + entry.FullPath + "\" (" + DeviceSpace.FormatBytes(bytes) + ") → " +
                                                                     destDir + " " + verb + " (kart içinde, büyük dosya).");
                    await RefreshSpaceAsync(destDir, copy ? null : entry.FullPath);
                    return large;
                }
            }
            if (_tp != null && bytes > 0)
            {
                _tp.Begin(bytes, files);
                _tp.BeginItem(entry.Name + "  ·  " + DeviceSpace.FormatBytes(bytes) + (files > 1 ? "  ·  " + files + " dosya" : ""));
                _tp.StartCard(copy ? "Kartta kopyalanıyor" : "Kartta diskler arası taşınıyor", bytes);
            }
            OpResult result = await RunAsync(cmd, timeout,
                "\"" + entry.Name + "\" " + (copy ? "kopyalanamadı" : "taşınamadı"),
                "\"" + entry.Name + "\" → " + destDir + " " + verb + ".");
            if (_tp != null && bytes > 0 && result.Ok) _tp.EndCard();
            if (movesData) await RefreshSpaceAsync(destDir, copy ? null : entry.FullPath);
            return result;
        }

        /// <summary>
        /// Büyük dosyayı kart içinde kopyalar / taşır (G42): kaynak ve hedef açılıp 8 MB'lık read / write bloklarıyla
        /// aktarılır; ilerleme penceresi bayt bayt ilerler, iptal en geç bir blok sonra etki eder. Taşımada kaynak ancak
        /// hedef eksiksiz kapatıldıktan sonra silinir. Hata / iptalde yarım hedef silinir, kaynak korunur.
        /// </summary>
        private async Task<OpResult> CardCopyLargeAsync(FsEntry entry, string dst, bool move, string destDir, string verb)
        {
            if (Busy) return Reject("Başka bir işlem sürüyor.");
            long size = entry.Size ?? 0;
            BeginWork((move ? "Kartta taşınıyor" : "Kartta kopyalanıyor") + SizeNote(size) + "  ·  " + entry.FullPath + " → " + dst);
            string fail = null;
            bool dstCreated = false;
            try
            {
                if (_tp != null)
                {
                    _tp.Begin(size, 1);
                    _tp.BeginItem(entry.Name + "  ·  " + DeviceSpace.FormatBytes(size));
                    _tp.Note("Kartta dosyalar açılıyor");
                }
                string openIn = "open " + FsPath.Quote(entry.FullPath) + ", 0, 0";
                ShellResponse r = await Exec(openIn, ShortTimeoutSec);
                string why = FdProblem(r, openIn);
                if (why != null) fail = "kaynak açılamadı (" + why + ")";
                else
                {
                    int inFd = r.ReturnCode.Value;
                    await TrackFdAsync(inFd);
                    string openOut = "open " + FsPath.Quote(dst) + ", 0x601, 0644";
                    r = await Exec(openOut, ShortTimeoutSec, true);
                    why = FdProblem(r, openOut);
                    if (why != null) fail = "hedef açılamadı (" + why + ")";
                    else
                    {
                        int outFd = r.ReturnCode.Value;
                        await TrackFdAsync(outFd);
                        TrackPartial(dst);
                        dstCreated = true;
                        string buf = await CardAllocAsync(w => fail = w);
                        if (buf != null)
                        {
                            if (_tp != null) _tp.StartCard(move ? "Kartta taşınıyor (önce kopyalanır)" : "Kartta kopyalanıyor", size);
                            fail = await CardCopyBytesAsync(inFd, outFd, buf, size, 0, 0);
                            if (Error == null) await CardFreeAsync(buf);
                        }
                        if (Error == null)
                        {
                            ShellResponse closed = await CardCloseAsync(outFd, ShortTimeoutSec);
                            if (fail == null && (closed.Failure != null || closed.ReturnCode != 0))
                                fail = "hedef kapatılamadı (" + (closed.Failure ?? ("dönüş değeri " + closed.ReturnCode)) + ")";
                        }
                    }
                    if (Error == null) await CardCloseAsync(inFd, ShortTimeoutSec);
                }

                if (fail == null && move)
                {
                    string rm = "rm " + FsPath.Quote(entry.FullPath);
                    ShellResponse rr = await Exec(rm, ShortTimeoutSec);
                    OpResult bad = CheckReturn(rr, "\"" + entry.Name + "\" hedefe kopyalandı ama kaynaktan silinemedi", null);
                    if (bad != null) { SetError(bad); return bad; }
                }
                if (fail == null)
                {
                    UntrackPartial(dst);
                    if (_tp != null) _tp.EndCard();
                    await RefreshListingQuietly();
                    Notice = "\"" + entry.Name + "\" → " + destDir + " " + verb + ".";
                    return new OpResult { Ok = true, Message = Notice };
                }

                if (dstCreated && Error == null)
                {
                    ShellResponse rmr = await Exec("rm " + FsPath.Quote(dst), ShortTimeoutSec);
                    if (rmr.Failure == null) UntrackPartial(dst);
                }
                var f = OpResult.Fail("\"" + entry.Name + "\" " + (move ? "taşınamadı" : "kopyalanamadı") + ": " + fail +
                                      (dstCreated ? " (hedefte yarım kalan dosya silindi" + (move ? ", kaynak yerinde" : "") + ")" : ""));
                if (Cancelled && Error == null) { Notice = f.Message; await RefreshListingQuietly(); }
                else SetError(f);
                return f;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("kart içi büyük kopya", ex);
                var x = OpResult.Fail("\"" + entry.Name + "\" " + (move ? "taşınamadı" : "kopyalanamadı") + ": " + ErrorText.Describe(ex));
                SetError(x);
                return x;
            }
            finally
            {
                EndWork();
            }
        }

        /// <summary>
        /// Metin dosyasının içeriğini okur: tek argümanlı "copy" dosyayı kabuğun çıktısına basar.
        /// Dönüş: Ok ise Message = içerik.
        /// </summary>
        /// <summary>
        /// Dosya açılamadı (görüntüle / birlikte aç / bilgisayara al): neden bulunabilsin diye ayrıntı hatalar.log'a yazılır —
        /// dosyanın adı, yolu, boyutu, türü, komut, dönüş değeri ve kartın cevabının ilk satırları (YAPILACAKLAR: açılmayan .txt).
        /// </summary>
        public static void LogOpenFailure(string step, FsEntry entry, string cmd, ShellResponse resp, string message)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("  dosya: ").Append(entry != null ? entry.FullPath : "?")
              .Append("  ·  ad uzunluğu: ").Append(entry != null && entry.Name != null ? entry.Name.Length : 0)
              .Append("  ·  ASCII dışı karakter: ").Append(entry != null && entry.Name != null && entry.Name.Any(c => c > 126) ? "var" : "yok")
              .Append("  ·  boyut: ").Append(entry != null && entry.Size.HasValue ? entry.Size.Value + " bayt" : "bilinmiyor")
              .Append("  ·  tür: ").Append(entry != null ? entry.Kind.ToString() : "?").AppendLine();
            sb.Append("  komut: ").Append(cmd ?? "").AppendLine();
            sb.Append("  sonuç: ").Append(message ?? "").AppendLine();
            if (resp != null)
            {
                sb.Append("  dönüş: ").Append(resp.ReturnCode.HasValue ? resp.ReturnCode.Value + " (" + resp.ReturnHex + ")" : "yok")
                  .Append(resp.TimedOut ? "  ·  ZAMAN AŞIMI" : "")
                  .Append(resp.Failure != null ? "  ·  " + resp.Failure : "").AppendLine();
                string raw = resp.Raw ?? "";
                string[] lines = raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                sb.Append("  kartın cevabı (ilk satırlar):").AppendLine();
                foreach (string l in lines.Take(12)) sb.Append("    | ").Append(l.Length > 200 ? l.Substring(0, 200) + "…" : l).AppendLine();
                if (lines.Length > 12) sb.Append("    | … (").Append(lines.Length - 12).Append(" satır daha)").AppendLine();
            }
            ErrorText.LogDetail("DOSYA AÇILAMADI (" + step + ")", sb.ToString().TrimEnd());
        }

        public async Task<OpResult> ReadTextAsync(FsEntry entry)
        {
            if (entry.Kind != FsKind.File && entry.Kind != FsKind.Unknown) return Reject("Yalnız dosyalar görüntülenebilir.");
            if (Busy) return Reject("Başka bir işlem sürüyor.");
            string cmd = "copy " + FsPath.Quote(entry.FullPath);
            BeginWork(cmd);
            try
            {
                ShellResponse resp = await Exec(cmd, LongTimeoutSec);
                OpResult bad = CheckReturn(resp, "\"" + entry.Name + "\" okunamadı", null);
                if (bad != null) { LogOpenFailure("görüntüle", entry, cmd, resp, bad.Message); SetError(bad); return bad; }
                // Dosya içeriği: istem gibi görünen satırlar da korunur
                ShellResponse raw = ShellResponse.Parse(cmd, resp.Raw, false);
                return new OpResult { Ok = true, Message = string.Join("\n", raw.OutputLines), Response = resp };
            }
            finally
            {
                EndWork();
            }
        }

        /// <summary>
        /// Bilgisayardan karta yükleme: dosyalar önce kartın erişebildiği FTP sunucusuna gönderilir,
        /// sonra kartta FTP konumundan içinde bulunulan klasöre kopyalanır. Dosya: tek "copy". Klasör: xcopy
        /// KULLANILMAZ (FTP üzerinden özyinelemeli xcopy kartın kabuğunu / telnet oturumunu düşürüyordu); klasör
        /// yapısı bilgisayarda bilindiği için kartta her alt klasör "mkdir" ile açılır, her dosya ayrı "copy" ile kopyalanır.
        /// </summary>
        /// <param name="destDir">Hedef klasör; null ise içinde bulunulan klasör.</param>
        /// <param name="tracker">Kartın FTP'de bıraktığı kopyalar: her öğe FTP'ye gönderilmeye başlarken eklenir
        /// ("FTP kopyalarını sil" düğmesi hemen etkinleşir), yalnız gerçekten silinince çıkarılır.</param>
        public async Task<OpResult> UploadAsync(IList<string> localPaths, IFileUploader uploader, TransferSettings settings, IProgress<string> progress, string destDir = null, FtpCopyTracker tracker = null, TransferProgress tp = null)
        {
            _tp = tp ?? new TransferProgress(TransferDirection.ToCard);
            using (BeginTransferScope())
            {
                try
                {
                    int rejects = _rejectCount;
                    OpResult r = await UploadCoreAsync(localPaths, uploader, settings, progress, destDir, tracker);
                    string names = string.Join(", ", localPaths.Select(p => System.IO.Path.GetFileName(p.TrimEnd('\\', '/'))).Take(6)) +
                                   (localPaths.Count > 6 ? " …" : "");
                    long total = _tp != null ? _tp.Read().Total : 0;
                    if (!r.Ok && Cancelled) LogEvent(CardEventLog.Transfer, "Yükleme kullanıcı tarafından iptal edildi: " + names);
                    else LogResult(r, rejects, CardEventLog.Transfer,
                                   r.Message + "  ·  " + names + (total > 0 ? " (" + DeviceSpace.FormatBytes(total) + ")" : ""));
                    return r;
                }
                finally { _tp.Finished = true; _tp = null; }
            }
        }

        /// <summary>Süren yüklemenin ilerlemesi (yükleme yokken null).</summary>
        private TransferProgress _tp;

        private async Task<OpResult> UploadCoreAsync(IList<string> localPaths, IFileUploader uploader, TransferSettings settings, IProgress<string> progress, string destDir, FtpCopyTracker tracker)
        {
            if (Current.IsRoot && destDir == null) return Reject("Yüklemek için önce kartta bir klasör açın.");
            if (Busy) return Reject("Başka bir işlem sürüyor.");
            if (settings == null || !settings.IsConfigured) return Reject("Kartın FTP bilgisi yok: FTP sunucusu / kullanıcı / parola karttan (version) alınamadı.");
            destDir = destDir ?? Current.Path;
            int ok = 0;
            var failures = new List<string>();
            // Ekrandaki kısa iletinin olay günlüğüne yazılacak tam hali (klasördeki kopyalanamayan dosyaların hepsi)
            var fullOf = new Dictionary<string, string>();
            var verify = new List<KeyValuePair<string, long>>();   // tek copy ile yüklenen dosyalar: boyut doğrulaması
            BeginWork("yükleme");
            try
            {
                string modeNote = null;
                // Yüklenecek toplam boyut (klasör planları burada bir kez çıkarılır, aşağıda yeniden kullanılır)
                var plans = new FolderPlan[localPaths.Count];
                var itemBytes = new long[localPaths.Count];
                int fileCount = 0;
                long needBytes = 0;
                for (int i = 0; i < localPaths.Count; i++)
                {
                    try
                    {
                        string local = localPaths[i].TrimEnd('\\', '/');
                        if (System.IO.Directory.Exists(local)) { plans[i] = FolderPlan.Build(local); itemBytes[i] = plans[i].TotalBytes; fileCount += plans[i].Files.Count; }
                        else if (System.IO.File.Exists(local)) { itemBytes[i] = new System.IO.FileInfo(local).Length; fileCount++; }
                        needBytes += itemBytes[i];
                    }
                    catch (Exception ex) { ErrorText.LogTechnical("yükleme boyutu", ex); }
                }
                _tp.Begin(needBytes, fileCount);
                OpResult noSpace = await CheckFreeSpaceAsync(destDir, needBytes, localPaths);
                if (noSpace != null) { SetError(noSpace); return noSpace; }
                // Dosyalar FTP'nin kendisine değil, içindeki Vision çalışma klasörüne gönderilir (yarım kalan kopyalar
                // sunucudaki diğer dosyalarla karışmasın); klasör yoksa oluşturulur
                PendingCommand = "FTP'de " + TransferSettings.WorkFolderName + " klasörü hazırlanıyor";
                Raise();
                try { await uploader.EnsureWorkFolderAsync(); }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical("FTP çalışma klasörü", ex);
                    var r = OpResult.Fail("FTP'de \"" + TransferSettings.WorkFolderName + "\" klasörü oluşturulamadı: " + FtpErrorText(ex));
                    SetError(r);
                    return r;
                }
                for (int i = 0; i < localPaths.Count; i++)
                {
                    if (_tp.CancelRequested)
                    {
                        failures.Add("yükleme iptal edildi (" + (localPaths.Count - i) + " öğe gönderilmedi)");
                        break;
                    }
                    string local = localPaths[i].TrimEnd('\\', '/');
                    string name = System.IO.Path.GetFileName(local);
                    bool isDir = System.IO.Directory.Exists(local);
                    string step = "(" + (i + 1) + "/" + localPaths.Count + ") " + name;
                    _tp.BeginItem(step);
                    try
                    {

                    // Yerel öğe gerçekten var mı ve adı kartın kabuğunda yazılabilir mi? (FTP'ye hiç gönderilmeden denetlenir)
                    string nameProblem = UploadNameProblem(local, name, isDir);
                    FolderPlan plan = null;
                    if (nameProblem == null && isDir)
                    {
                        plan = plans[i] ?? FolderPlan.Build(local);
                        nameProblem = plan.Problem;
                    }
                    long fileBytes = 0;
                    if (nameProblem == null && !isDir)
                    {
                        try { fileBytes = new System.IO.FileInfo(local).Length; } catch { }
                    }
                    if (nameProblem == null && IsFatDisk(destDir) && (isDir ? plan.LargestFile : fileBytes) >= FatMaxFileBytes)
                        nameProblem = "4 GB ve üstü dosyalar kartın diskine (FAT) yazılamaz";
                    if (nameProblem != null) { failures.Add(name + ": " + nameProblem); continue; }
                    bool inParts = !isDir && fileBytes >= PartThresholdBytes;
                    // FTP'de bu yüklemeye özel geçici ad (1.10.1): aynı dosya / klasör aynı anda birden çok karta yüklenirken
                    // kopyalar birbirinin üzerine yazılmaz, biten kartın silmesi diğerlerininkine dokunmaz. Kartta asıl ad kullanılır.
                    string ftpName = FtpTempName(name);
                    if (tracker != null && !inParts) tracker.Add(ftpName, isDir);
                    var ftpFailed = new List<KeyValuePair<string, Exception>>();

                    // 1) FTP sunucusuna gönder (büyük dosya aşağıda parça parça gönderilir)
                    PendingCommand = "FTP'ye gönderiliyor " + step;
                    Raise();
                    if (progress != null) progress.Report(PendingCommand);
                    try
                    {
                        if (!inParts) _tp.StartFtp("FTP'ye gönderiliyor", isDir ? plan.SmallBytes : fileBytes);
                        // Klasördeki büyük dosyalar burada gönderilmez: kartta kopyalanırken parça parça gider (G42)
                        // Gönderilemeyen dosya atlanır, klasörün kalanı gider; sonda listelenir
                        if (isDir) await uploader.UploadDirectoryAsync(local, ftpName, _tp.FtpBytes, _tp.Token, f => LocalSize(f) < PartThresholdBytes, ftpFailed);
                        else if (!inParts) await uploader.UploadFileAsync(local, ftpName, _tp.FtpBytes, _tp.Token);
                        else await uploader.EnsureWorkFolderAsync();
                        _tp.EndFtp();
                    }
                    catch (OperationCanceledException)
                    {
                        failures.Add("yükleme iptal edildi (" + name + " FTP'ye gönderilirken)");
                        if (tracker != null && !inParts)
                        {
                            try { await uploader.DeleteAsync(ftpName, isDir); tracker.Remove(ftpName); }
                            catch (Exception ex) { ErrorText.LogTechnical("FTP silme " + ftpName, ex); }
                        }
                        break;
                    }
                    catch (Exception ex)
                    {
                        ErrorText.LogTechnical("FTP yükleme " + name, ex);
                        failures.Add(name + ": FTP'ye gönderilemedi (" + FtpErrorText(ex) + ")");
                        continue;
                    }
                    var ftp = uploader as FtpUploader;
                    if (ftp != null && ftp.ModeNote != null) modeNote = ftp.ModeNote;

                    // 2) Kartta FTP konumundan hedef klasöre kopyala
                    string src = FsPath.Join(settings.CardPathPrefix, ftpName);
                    string dst = FsPath.Join(destDir, name);
                    if (isDir)
                    {
                        FolderCopyFailure dirFailure = await CopyFolderFromFtpAsync(plan, src, dst, step, progress, uploader, settings, tracker, ftpFailed);
                        if (dirFailure != null)
                        {
                            string shortText = name + ": " + dirFailure.Short;
                            failures.Add(shortText);
                            fullOf[shortText] = name + ": " + dirFailure.Full;
                            if (Error != null || _tp.CancelRequested) break;      // eksik komut / bağlantı koptu / iptal: sonraki öğeler denenmez
                            continue;
                        }
                        ok++;
                        if (settings.DeleteAfterCopy)
                        {
                            try { await uploader.DeleteAsync(ftpName, true); if (tracker != null) tracker.Remove(ftpName); }
                            catch (Exception ex) { ErrorText.LogTechnical("FTP silme " + ftpName, ex); }
                        }
                        continue;
                    }
                    if (inParts)
                    {
                        // Büyük dosya: tek "copy" kartın FTP sürücüsünü zorlayıp telnet'i düşürüyordu (2,5 GB'ta görüldü).
                        // Dosya parça parça gönderilip kartta birleştirilir.
                        string partFailure = await UploadInPartsAsync(uploader, settings, local, FtpPartBase(name), fileBytes, dst, step, progress, tracker);
                        if (partFailure != null)
                        {
                            failures.Add(name + ": " + partFailure);
                            if (Error != null || _tp.CancelRequested) break;
                            continue;
                        }
                        ok++;
                        continue;
                    }
                    string cmd = "copy " + FsPath.Quote(src) + ", " + FsPath.Quote(dst);
                    PendingCommand = "Kartta kopyalanıyor " + step + SizeNote(fileBytes) + "  ·  " + cmd;
                    Raise();
                    if (progress != null) progress.Report(PendingCommand);
                    _tp.StartCard("Kartta kopyalanıyor (FTP → " + dst + ")", fileBytes);
                    ShellResponse resp = await ExecCopyAsync(cmd, CopyTimeoutSec(fileBytes));
                    _tp.EndCard();
                    OpResult bad = CheckReturn(resp, name + ": FTP'ye gönderildi ama kartta kopyalanamadı (kaynak " + src + ")",
                        "Kart bu yolu göremiyor olabilir: FTP ayarlarında \"Bağlantıyı sına\" kartın FTP klasörünü görüp görmediğini denetler.");
                    if (bad != null) { failures.Add(bad.Message); if (bad.MissingCommand != null) { SetError(bad); break; } continue; }
                    ok++;
                    verify.Add(new KeyValuePair<string, long>(name, fileBytes));

                    // 3) İsteğe bağlı: FTP'deki geçici kopyayı sil
                    if (settings.DeleteAfterCopy)
                    {
                        try { await uploader.DeleteAsync(ftpName, isDir); if (tracker != null) tracker.Remove(ftpName); }
                        catch (Exception ex) { ErrorText.LogTechnical("FTP silme " + ftpName, ex); }
                    }
                    }
                    finally
                    {
                        _tp.CompleteItem(itemBytes[i]);
                    }
                }

                await RefreshListingQuietly();
                // Doğrulama (G42.11): hedef klasör listelendiyse tek copy ile giden dosyaların kartta boyutu tutuyor mu?
                if (destDir == Current.Path)
                {
                    foreach (KeyValuePair<string, long> v in verify)
                    {
                        FsEntry e = Entries.FirstOrDefault(x => x.Kind == FsKind.File && string.Equals(x.Name, v.Key, StringComparison.OrdinalIgnoreCase));
                        if (e == null || !e.Size.HasValue || e.Size.Value == v.Value) continue;
                        ok--;
                        failures.Add(v.Key + ": doğrulama başarısız — kartta " + DeviceSpace.FormatBytes(e.Size.Value) + ", bilgisayarda " +
                                     DeviceSpace.FormatBytes(v.Value) + "; yeniden yükleyin");
                    }
                }
                if (Error == null) await RefreshSpaceAsync(destDir);
                if (failures.Count == 0)
                {
                    Notice = ok + " öğe karta yüklendi → " + destDir + (modeNote != null ? "  ·  " + modeNote : "");
                    return OpResult.Success(Notice);
                }
                string detail = null;
                if (Error == null)
                {
                    Error = (ok > 0 ? ok + " öğe yüklendi; " : "") + failures.Count + " öğe yüklenemedi: " + string.Join(" · ", failures);
                    ErrorIsWarning = false;
                    string full = (ok > 0 ? ok + " öğe yüklendi; " : "") + failures.Count + " öğe yüklenemedi: " +
                                  string.Join(" · ", failures.Select(f => { string x; return fullOf.TryGetValue(f, out x) ? x : f; }));
                    if (full != Error) detail = full;
                }
                else if (failures.Count > 0)
                {
                    detail = Error + "  ·  " + string.Join(" · ", failures.Select(f => { string x; return fullOf.TryGetValue(f, out x) ? x : f; }));
                }
                return new OpResult { Ok = false, Message = Error, Detail = detail };
            }
            finally
            {
                EndWork();
            }
        }

        /// <summary>
        /// Kart dosyasının bilgisayarda bir KOPYASINI oluşturur ("Birlikte aç" için; kart dosyası değişmez).
        /// FTP ayarlıysa: kartta copy ile FTP konumuna geçici adla kopyalanır, FTP'den indirilir, geçici kopya silinir
        /// (ikili dosyalar da bozulmadan gelir). FTP ayarlı değilse ve textFallback true ise içerik telnet üzerinden
        /// metin olarak okunup UTF-8 yazılır. Dönüş: Ok ise Message = kullanılan yöntem ("FTP" / "metin").
        /// </summary>
        public async Task<OpResult> FetchCopyAsync(FsEntry entry, string localPath, IFileUploader ftp, TransferSettings settings, bool textFallback,
                                                   TransferProgress tp = null)
        {
            TransferProgress previous = _tp;
            _tp = tp;
            using (BeginTransferScope())
            {
                try
                {
                    int rejects = _rejectCount;
                    OpResult r = await FetchCopyCoreAsync(entry, localPath, ftp, settings, textFallback);
                    LogResult(r, rejects, CardEventLog.Transfer,
                              "\"" + entry.FullPath + "\"" + (entry.Size.HasValue ? " (" + DeviceSpace.FormatBytes(entry.Size.Value) + ")" : "") +
                              " karttan bilgisayara alındı → " + localPath);
                    return r;
                }
                finally { _tp = previous; }
            }
        }

        private async Task<OpResult> FetchCopyCoreAsync(FsEntry entry, string localPath, IFileUploader ftp, TransferSettings settings, bool textFallback)
        {
            if (entry.Kind != FsKind.File && entry.Kind != FsKind.Unknown) return Reject("Yalnız dosyalar açılabilir.");
            if (Busy) return Reject("Başka bir işlem sürüyor.");
            bool useFtp = ftp != null && settings != null && settings.IsConfigured;
            if (!useFtp && !textFallback) return Reject("Bu dosyayı açmak için önce \"FTP ayarları\"nı girin.");

            if (!useFtp)
            {
                OpResult text = await ReadTextAsync(entry);
                if (!text.Ok) return text;
                try { System.IO.File.WriteAllText(localPath, (text.Message ?? "").Replace("\n", "\r\n"), new System.Text.UTF8Encoding(false)); }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical("salt okunur kopya yazma", ex);
                    var w = OpResult.Fail("\"" + entry.Name + "\" bilgisayara yazılamadı: " + ErrorText.Describe(ex));
                    SetError(w); Raise();
                    return w;
                }
                return new OpResult { Ok = true, Message = "metin", Response = text.Response };
            }

            string temp = FtpTempName(entry.Name);
            string cmd = "copy " + FsPath.Quote(entry.FullPath) + ", " + FsPath.Quote(FsPath.Join(settings.CardPathPrefix, temp));
            long entryBytes = entry.Size ?? 0;
            BeginWork("Kartta FTP konumuna kopyalanıyor" + SizeNote(entryBytes) + "  ·  " + cmd);
            bool onFtp = false;
            try
            {
                // Geçici kopya da FTP'deki Vision klasörüne alınır: kart oraya yazabilsin diye klasör önce oluşturulur
                try { await ftp.EnsureWorkFolderAsync(); }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical("FTP çalışma klasörü", ex);
                    var r = OpResult.Fail("FTP'de \"" + TransferSettings.WorkFolderName + "\" klasörü oluşturulamadı: " + FtpErrorText(ex));
                    SetError(r);
                    return r;
                }
                if (entryBytes >= PartThresholdBytes)
                {
                    // Büyük dosya: tek "copy" kartın FTP sürücüsünü zorlar (yüklemede 2,5 GB'ta telnet koptu); parça parça
                    string partFailure = await FetchInPartsAsync(entry, localPath, ftp, settings, temp);
                    if (partFailure == null) return new OpResult { Ok = true, Message = "FTP" };
                    var pf = OpResult.Fail("\"" + entry.Name + "\" bilgisayara alınamadı: " + partFailure);
                    if (Cancelled) { Notice = pf.Message; return pf; }
                    SetError(pf);
                    return pf;
                }
                if (_tp != null) _tp.StartCard("Kartta FTP'ye kopyalanıyor", entryBytes);
                ShellResponse resp = await Exec(cmd, CopyTimeoutSec(entryBytes));
                OpResult bad = CheckReturn(resp, "\"" + entry.Name + "\" FTP konumuna kopyalanamadı", null);
                if (bad != null) { LogOpenFailure("FTP'ye kopyala", entry, cmd, resp, bad.Message); SetError(bad); return bad; }
                onFtp = true;
                if (_tp != null) _tp.EndCard();

                PendingCommand = "FTP'den indiriliyor  ·  " + entry.Name;
                Raise();
                if (_tp != null) _tp.StartFtp("FTP'den bilgisayara indiriliyor", entryBytes);
                try
                {
                    await ftp.DownloadFileAsync(temp, localPath, _tp != null ? (Action<long>)_tp.FtpBytes : null, CancelToken);
                    if (_tp != null) _tp.EndFtp();
                }
                catch (OperationCanceledException)
                {
                    try { if (System.IO.File.Exists(localPath)) System.IO.File.Delete(localPath); } catch { }
                    return OpResult.Fail("\"" + entry.Name + "\" indirmesi iptal edildi.");
                }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical("FTP indirme " + temp, ex);
                    var r = OpResult.Fail("\"" + entry.Name + "\" FTP'den indirilemedi (" + FtpErrorText(ex) + ").");
                    SetError(r);
                    return r;
                }
                // Doğrulama (G42.11): bilgisayara gelen dosya karttaki boyutta mı?
                if (entry.Size.HasValue && LocalSize(localPath) != entry.Size.Value)
                {
                    long got = LocalSize(localPath);
                    try { System.IO.File.Delete(localPath); } catch { }
                    var sz = OpResult.Fail("\"" + entry.Name + "\" doğrulama başarısız: kartta " + DeviceSpace.FormatBytes(entry.Size.Value) +
                                           ", bilgisayara gelen " + DeviceSpace.FormatBytes(got) + ". Dosya silindi; yeniden deneyin.");
                    LogOpenFailure("boyut doğrulama", entry, cmd, resp, sz.Message);
                    SetError(sz);
                    return sz;
                }
                return new OpResult { Ok = true, Message = "FTP", Response = resp };
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("dosya gezgini " + cmd, ex);
                var r = OpResult.Fail("\"" + entry.Name + "\" açılamadı: " + ErrorText.Describe(ex));
                SetError(r);
                return r;
            }
            finally
            {
                // Geçici kopya bizim: ayardan bağımsız her zaman silinir
                if (onFtp)
                {
                    try { await ftp.DeleteAsync(temp, false); }
                    catch (Exception ex) { ErrorText.LogTechnical("FTP geçici silme " + temp, ex); }
                }
                EndWork();
            }
        }

        /// <summary>Kart klasörünün içeriği (bilgisayara indirmek için): yollar klasöre göre, "\\" ile.</summary>
        public sealed class FolderTree
        {
            public readonly List<string> Folders = new List<string>();
            public readonly List<KeyValuePair<string, FsEntry>> Files = new List<KeyValuePair<string, FsEntry>>();
        }

        /// <summary>
        /// Klasörü alt klasörleriyle birlikte tarar (her klasör listeleme komutuyla açılır) — G31. Karttan bilgisayara
        /// klasör sürüklenince / kaydedilince hangi dosyaların indirileceği buradan çıkar. Açılamayan klasör hata sayılır
        /// (eksik kopya oluşmasın). Çok büyük ağaçlar reddedilir.
        /// </summary>
        public async Task<OpResult> CollectTreeAsync(FsEntry folder, FolderTree tree)
        {
            const int MaxFolders = 300, MaxFiles = 3000;
            if (Busy) return Reject("Başka bir işlem sürüyor.");
            var queue = new Queue<KeyValuePair<string, string>>();   // kart yolu, bilgisayardaki göreli yol
            queue.Enqueue(new KeyValuePair<string, string>(folder.FullPath, ""));
            int visited = 0;
            BeginWork("Klasör taranıyor  ·  " + folder.FullPath);
            try
            {
                while (queue.Count > 0)
                {
                    if (++visited > MaxFolders)
                    {
                        var big = OpResult.Fail("\"" + folder.Name + "\" çok büyük (" + MaxFolders + " klasörden fazla); alt klasörleri ayrı ayrı alın.");
                        SetError(big);
                        return big;
                    }
                    KeyValuePair<string, string> item = queue.Dequeue();
                    string cmd = _listCommand + " " + FsPath.Quote(item.Key);
                    PendingCommand = "Klasör taranıyor  ·  " + cmd;
                    Raise();
                    ShellResponse r = await Exec(cmd, ShortTimeoutSec);
                    OpResult bad = CheckReturn(r, "\"" + item.Key + "\" listelenemedi", null);
                    if (bad != null) { SetError(bad); return bad; }
                    foreach (FsEntry child in LsParser.Parse(r.OutputLines, item.Key))
                    {
                        string rel = item.Value.Length == 0 ? ReadOnlyCopies.SafeSegment(child.Name)
                                                            : item.Value + "\\" + ReadOnlyCopies.SafeSegment(child.Name);
                        if (child.Kind == FsKind.Folder)
                        {
                            tree.Folders.Add(rel);
                            queue.Enqueue(new KeyValuePair<string, string>(child.FullPath, rel));
                        }
                        else
                        {
                            tree.Files.Add(new KeyValuePair<string, FsEntry>(rel, child));
                            if (tree.Files.Count > MaxFiles)
                            {
                                var many = OpResult.Fail("\"" + folder.Name + "\" çok fazla dosya içeriyor (" + MaxFiles + "+); alt klasörleri ayrı ayrı alın.");
                                SetError(many);
                                return many;
                            }
                        }
                    }
                }
                return new OpResult { Ok = true };
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("klasör tarama " + folder.FullPath, ex);
                var r = OpResult.Fail("\"" + folder.Name + "\" taranamadı: " + ErrorText.Describe(ex));
                SetError(r);
                return r;
            }
            finally
            {
                EndWork();
            }
        }

        /// <summary>Arayüzün bilgi şeridinde göstermek istediği iletiyi ayarlar.</summary>
        public void ShowNotice(string message)
        {
            Notice = message;
            Error = null;
            ErrorIsWarning = false;
            Raise();
        }

        /// <summary>Arayüzden gelen hatayı/uyarıyı şeritte gösterir.</summary>
        public void ShowWarning(string message)
        {
            Error = message;
            ErrorIsWarning = true;
            Notice = null;
            Raise();
        }

        /// <summary>FTP hatasının Türkçe açıklaması: kısa neden + (varsa) sunucunun cevabı ve adres.</summary>
        private static string FtpErrorText(Exception ex)
        {
            var fo = ex as FtpOperationException;
            Exception inner = fo != null && fo.InnerException != null ? fo.InnerException : ex;
            var we = inner as System.Net.WebException;
            var resp = we != null ? we.Response as System.Net.FtpWebResponse : null;
            string text;
            if (resp != null && resp.StatusCode != System.Net.FtpStatusCode.Undefined)
            {
                switch (resp.StatusCode)
                {
                    case System.Net.FtpStatusCode.NotLoggedIn: text = "kullanıcı adı ya da parola hatalı"; break;
                    case System.Net.FtpStatusCode.ActionNotTakenFileUnavailable:
                        text = "FTP klasörüne yazılamadı: kullanıcının bu klasörde yazma izni yok ya da klasör yok"; break;
                    default: text = FtpDiagnostics.Describe(inner); break;
                }
            }
            else if (we != null && we.Status == System.Net.WebExceptionStatus.ConnectFailure) text = "FTP sunucusuna bağlanılamadı";
            else if (we != null && we.Status == System.Net.WebExceptionStatus.NameResolutionFailure) text = "FTP sunucusu adresi bulunamadı";
            else if (fo != null && fo.InnerException == null) text = fo.Message;
            else if (inner is System.IO.IOException) text = "yerel dosya okunamadı";
            else text = FtpDiagnostics.Describe(inner);
            if (fo != null)
            {
                if (!string.IsNullOrEmpty(fo.ServerMessage) && text.IndexOf(fo.ServerMessage, StringComparison.Ordinal) < 0) text += " — sunucu: " + fo.ServerMessage;
                if (!string.IsNullOrEmpty(fo.Url)) text += " · " + fo.Url;
            }
            return text;
        }

        /// <summary>
        /// Bilgisayardaki bir klasörün kartta yeniden kurulacak yapısı: alt klasörler (üstten alta) ve dosyalar,
        /// klasöre göre "/" ile ayrılmış göreli yollarla. Adı kartın kabuğunda yazılamayan öğe varsa Problem dolu olur.
        /// </summary>
        public sealed class FolderPlan
        {
            public readonly List<string> Dirs = new List<string>();
            public readonly List<string> Files = new List<string>();
            /// <summary>Files ile aynı sırada dosya boyutları (bayt).</summary>
            public readonly List<long> Sizes = new List<long>();
            public string Problem;

            /// <summary>Planın çıkarıldığı yerel klasör.</summary>
            public string Root;

            public long TotalBytes { get { long t = 0; foreach (long s in Sizes) t += s; return t; } }
            /// <summary>Tek copy ile gidecek (parçalı aktarım eşiğinin altındaki) dosyaların toplamı.</summary>
            public long SmallBytes { get { long t = 0; foreach (long s in Sizes) if (s < PartThresholdBytes) t += s; return t; } }

            public string LocalPathOf(string rel) { return System.IO.Path.Combine(Root, rel.Replace('/', '\\')); }
            public long LargestFile { get { long m = 0; foreach (long s in Sizes) m = Math.Max(m, s); return m; } }

            public static FolderPlan Build(string localDir)
            {
                var plan = new FolderPlan { Root = localDir };
                var bad = new List<string>();
                Walk(localDir, "", plan, bad);
                if (bad.Count > 0)
                    plan.Problem = "klasörün içinde adı kartın kabuğunda yazılamayan öğeler var (Türkçe / özel karakter ya da çift tırnak): " +
                                   string.Join(", ", bad.Take(5)) + (bad.Count > 5 ? " … (+" + (bad.Count - 5) + ")" : "") +
                                   ". Bu öğeleri İngilizce karakterlerle yeniden adlandırın";
                return plan;
            }

            private static void Walk(string dir, string rel, FolderPlan plan, List<string> bad)
            {
                foreach (string d in System.IO.Directory.GetDirectories(dir))
                {
                    string n = System.IO.Path.GetFileName(d);
                    string r = rel.Length == 0 ? n : rel + "/" + n;
                    if (!ShellSafeName(n)) { bad.Add(r); continue; }
                    plan.Dirs.Add(r);
                    Walk(d, r, plan, bad);
                }
                foreach (string f in System.IO.Directory.GetFiles(dir))
                {
                    string n = System.IO.Path.GetFileName(f);
                    string r = rel.Length == 0 ? n : rel + "/" + n;
                    if (!ShellSafeName(n)) { bad.Add(r); continue; }
                    plan.Files.Add(r);
                    long size = 0;
                    try { size = new System.IO.FileInfo(f).Length; } catch { }
                    plan.Sizes.Add(size);
                }
            }

            private static bool ShellSafeName(string n)
            {
                return !string.IsNullOrEmpty(n) && n.IndexOf('"') < 0 && !n.Any(c => c > 126 || c < 32);
            }
        }

        /// <summary>
        /// FTP'ye gönderilmiş klasörü kartta, xcopy kullanmadan kurar: hedef klasör ve alt klasörler "mkdir",
        /// her dosya ayrı "copy". Klasör zaten varsa mkdir hatası yok sayılır (dosyalar yine kopyalanır).
        /// Bir dosya kopyalanamazsa diğerleri denenmeye devam eder; bağlantı koparsa ya da komut kartta yoksa durur.
        /// Dönüş: sorun yoksa null, varsa açıklama.
        /// </summary>
        private async Task<FolderCopyFailure> CopyFolderFromFtpAsync(FolderPlan plan, string srcRoot, string dstRoot, string step, IProgress<string> progress,
                                                          IFileUploader uploader, TransferSettings settings, FtpCopyTracker tracker,
                                                          IList<KeyValuePair<string, Exception>> ftpFailed = null)
        {
            var failed = new List<string>();
            // FTP'ye gönderilemeyen dosyalar (klasörün kalanı gitti): kartta kopyalanmaz, listede nedeniyle görünür
            var ftpReason = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (ftpFailed != null)
                foreach (KeyValuePair<string, Exception> f in ftpFailed) ftpReason[f.Key] = FtpErrorText(f.Value);

            var dirs = new List<string> { "" };
            dirs.AddRange(plan.Dirs);
            foreach (string rel in dirs)
            {
                string dst = rel.Length == 0 ? dstRoot : FsPath.Join(dstRoot, rel);
                string cmd = "mkdir " + FsPath.Quote(dst);
                PendingCommand = "Kartta klasör açılıyor " + step + "  ·  " + cmd;
                Raise();
                if (progress != null) progress.Report(PendingCommand);
                ShellResponse r = await Exec(cmd, ShortTimeoutSec);
                OpResult common = CheckCommon(r, cmd);
                if (common != null && (r.Failure != null || common.MissingCommand != null))
                {
                    SetError(common);
                    return FolderFailure("kartta " + dst + " klasörü açılamadı (" + common.Message + ")", failed, plan.Files.Count, 0, null);
                }
                // Dönüş değeri 0 değilse klasör büyük olasılıkla zaten var: devam edilir, dosya kopyası sonucu belirler
            }

            var copied = new List<KeyValuePair<string, long>>();      // tek copy ile kopyalanan: sonda boyutu denetlenir
            // Kartın cevabı okunamayan kopyalar (neden): kopyalanmış olabilir, sonda karttaki boyutuna bakılır (G66.5)
            var unclear = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int k = 0; k < plan.Files.Count; k++)
            {
                if (_tp != null && _tp.CancelRequested)
                    return FolderFailure("yükleme iptal edildi", failed, plan.Files.Count, k, null);
                string rel = plan.Files[k];
                string reason;
                if (ftpReason.TryGetValue(plan.LocalPathOf(rel), out reason))
                {
                    failed.Add(rel + " (FTP'ye gönderilemedi: " + reason + ")");
                    continue;
                }
                string src = FsPath.Join(srcRoot, rel);
                string dst = FsPath.Join(dstRoot, rel);
                string cmd = "copy " + FsPath.Quote(src) + ", " + FsPath.Quote(dst);
                long size = k < plan.Sizes.Count ? plan.Sizes[k] : 0;
                if (size >= PartThresholdBytes)
                {
                    // Büyük dosya FTP'ye klasörle gönderilmedi: parça parça aktarılır (G42); boyutu kendi içinde doğrulanır
                    string partBase = FtpPartBase(System.IO.Path.GetFileName(plan.LocalPathOf(rel)));
                    string partFailure = await UploadInPartsAsync(uploader, settings, plan.LocalPathOf(rel), partBase, size, dst,
                        step + "  ·  dosya " + (k + 1) + "/" + plan.Files.Count + " " + rel, progress, tracker);
                    if (partFailure == null) continue;
                    if (Error != null || Cancelled)
                        return FolderFailure(rel + ": " + partFailure, failed, plan.Files.Count, k, null);
                    failed.Add(rel + " (" + partFailure + ")");
                    continue;
                }
                PendingCommand = "Kartta kopyalanıyor " + step + "  ·  dosya " + (k + 1) + "/" + plan.Files.Count + SizeNote(size) + "  ·  " + cmd;
                Raise();
                if (progress != null) progress.Report(PendingCommand);
                if (_tp != null) _tp.StartCard("Kartta kopyalanıyor  ·  dosya " + (k + 1) + "/" + plan.Files.Count + "  ·  " + rel, size);
                ShellResponse resp = await ExecCopyAsync(cmd, CopyTimeoutSec(size));
                if (_tp != null) _tp.EndCard();
                OpResult bad = CheckReturn(resp, rel, null);
                if (bad == null) { copied.Add(new KeyValuePair<string, long>(rel, size)); continue; }
                if (resp.Failure != null || bad.MissingCommand != null)
                {
                    SetError(bad);
                    return FolderFailure("kartta kopyalama durdu (" + bad.Message + ")", failed, plan.Files.Count, k, null);
                }
                if (!resp.ReturnCode.HasValue)
                {
                    unclear[rel] = FailureReason(resp, 60);
                    copied.Add(new KeyValuePair<string, long>(rel, size));
                    continue;
                }
                failed.Add(rel + " (" + FailureReason(resp, 60) + ")");
            }

            // Boyut doğrulaması (G42.11'in klasör içi karşılığı): her hedef klasör bir kez listelenir, kopyalanan dosyaların
            // kartta boyutu bilgisayardakiyle aynı mı? "ll" yoksa ("ls" boyut vermez) denetlenemez.
            await VerifyFolderSizesAsync(dstRoot, copied, unclear, failed, step, progress);
            // Kartta denetlenemeyenler (liste alınamadı, iptal …): neden yazılarak listelenir
            foreach (KeyValuePair<string, string> u in unclear) failed.Add(u.Key + " (" + u.Value + ")");

            if (failed.Count == 0) return null;
            return FolderFailure(null, failed, plan.Files.Count, plan.Files.Count, srcRoot);
        }

        /// <summary>
        /// FTP'den karta "copy". Kart hata vermeden cevabın dönüş değeri okunamadıysa (ör. araya kart logu karıştı) aynı
        /// kopya bir kez daha gönderilir: copy üzerine yazar, ikinci cevap sonucu kesinleştirir (G66.5). Ham cevap log'a yazılır.
        /// </summary>
        private async Task<ShellResponse> ExecCopyAsync(string cmd, int timeoutSec)
        {
            ShellResponse resp = await Exec(cmd, timeoutSec);
            if (resp.ReturnCode.HasValue || resp.Failure != null || resp.TimedOut || resp.UndefinedSymbol != null) return resp;
            ErrorText.LogDetail("kopya cevabında dönüş değeri okunamadı, yeniden deneniyor: " + cmd, resp.Raw);
            if (_tp != null && _tp.CancelRequested) return resp;
            resp = await Exec(cmd, timeoutSec);
            if (!resp.ReturnCode.HasValue) ErrorText.LogDetail("ikinci denemede de okunamadı: " + cmd, resp.Raw);
            return resp;
        }

        /// <summary>
        /// Kopyalanan dosyaların karttaki boyutunu bilgisayardakiyle karşılaştırır; tutmayanı / bulunmayanı listeye ekler.
        /// Cevabı okunamayan kopya (<paramref name="unclear"/>) denetlenince oradan çıkar; boyutu tutsa da başarılı sayılmaz
        /// (aynı boyutta eski bir dosya olabilir), durumu yazılır.
        /// </summary>
        private async Task VerifyFolderSizesAsync(string dstRoot, List<KeyValuePair<string, long>> copied, Dictionary<string, string> unclear, List<string> failed, string step, IProgress<string> progress)
        {
            if (copied.Count == 0 || _listCommand != "ll") return;
            Func<string, string> dirOf = rel => { int i = rel.LastIndexOf('/'); return i < 0 ? dstRoot : FsPath.Join(dstRoot, rel.Substring(0, i)); };
            foreach (var group in copied.GroupBy(c => dirOf(c.Key), StringComparer.OrdinalIgnoreCase))
            {
                if (_tp != null && _tp.CancelRequested) return;
                string dir = group.Key;
                string cmd = _listCommand + " " + FsPath.Quote(dir);
                PendingCommand = "Boyutlar denetleniyor " + step + "  ·  " + cmd;
                Raise();
                if (progress != null) progress.Report(PendingCommand);
                ShellResponse r = await Exec(cmd, ShortTimeoutSec);
                if (r.Failure != null) return;                      // bağlantı koptu: denetlenemedi (kopyalar başarılıydı)
                if (!r.IsSuccess) continue;
                var sizes = new Dictionary<string, long?>(StringComparer.OrdinalIgnoreCase);
                foreach (FsEntry e in LsParser.Parse(r.OutputLines, dir))
                    if (e.Kind != FsKind.Folder) sizes[e.Name] = e.Size;
                foreach (KeyValuePair<string, long> c in group)
                {
                    string name = FsPath.LastSegment(c.Key);
                    long? onCard;
                    bool found = sizes.TryGetValue(name, out onCard);
                    string reason;
                    if (unclear.TryGetValue(c.Key, out reason) && (!found || onCard.HasValue))
                    {
                        unclear.Remove(c.Key);
                        failed.Add(c.Key + " (" + reason + "; " +
                                   (!found ? "kartta yok"
                                    : onCard.Value == c.Value ? "dosya kartta ve boyutu doğru, yüklenmiş olabilir"
                                    : "kartta eksik: " + DeviceSpace.FormatBytes(onCard.Value) + ", bilgisayarda " + DeviceSpace.FormatBytes(c.Value)) + ")");
                    }
                    else if (reason != null) continue;               // boyutu okunamadı: neden sonda yazılır
                    else if (!found)
                        failed.Add(c.Key + " (doğrulama: kopyalandı ama kartta bulunamadı)");
                    else if (onCard.HasValue && onCard.Value != c.Value)
                        failed.Add(c.Key + " (doğrulama: kartta " + DeviceSpace.FormatBytes(onCard.Value) + ", bilgisayarda " +
                                   DeviceSpace.FormatBytes(c.Value) + ")");
                }
            }
        }

        /// <summary>Kısa (ekran: ilk 5 dosya + "…") ve tam (olay günlüğü: hepsi) açıklama.</summary>
        private static FolderCopyFailure FolderFailure(string stopReason, List<string> failed, int total, int processed, string srcRoot)
        {
            const int shown = 5;
            string head = stopReason != null
                ? stopReason + "; " + (processed - failed.Count) + "/" + total + " dosya kopyalanmıştı" + (failed.Count > 0 ? "; kopyalanamayan " + failed.Count + ": " : "")
                : failed.Count + "/" + total + " dosya karta yüklenemedi: ";
            string tail = stopReason == null && srcRoot != null ? " (kaynak " + srcRoot + ")" : "";
            string shortList = string.Join(", ", failed.Take(shown)) + (failed.Count > shown ? " … (+" + (failed.Count - shown) + ")" : "");
            string fullList = string.Join(", ", failed);
            return new FolderCopyFailure
            {
                Short = head + (failed.Count > 0 || stopReason == null ? shortList : "") + tail,
                Full = head + (failed.Count > 0 || stopReason == null ? fullList : "") + tail,
            };
        }

        // ---------- Büyük dosya yükleme (G39) ----------

        /// <summary>FAT32'de bir dosya en fazla 4 GB - 1 bayt olabilir.</summary>
        public const long FatMaxFileBytes = 4L * 1024 * 1024 * 1024;

        /// <summary>Kartta kopyalama için varsayılan en düşük hız (yavaş disk / ağ payıyla): 1 MB/s.</summary>
        private const double AssumedCardCopyBytesPerSec = 1024 * 1024;

        /// <summary>
        /// Kartta "copy" için bekleme süresi. copy iş bitene kadar hiçbir şey yazmaz; büyük dosyada sabit süre dolunca
        /// kart kopyalamaya devam ederken Vision vazgeçiyordu. Süre dosya boyutuyla artar (en az LongTimeoutSec).
        /// </summary>
        public static int CopyTimeoutSec(long bytes)
        {
            double sec = LongTimeoutSec + Math.Max(0, bytes) / AssumedCardCopyBytesPerSec;
            return (int)Math.Min(24 * 3600, sec);
        }

        /// <summary>Bu boyuttan büyük dosyalar parça parça, kartta 8 MB'lık bloklarla aktarılır (ilerleme ve anında iptal için).</summary>
        public const long PartThresholdBytes = 64L * 1024 * 1024;
        /// <summary>
        /// Parça boyutu: kartın FTP sürücüsünün tek seferde açtığı (ve RAM'e aldığı) en büyük dosya. Eşikle aynı: kartın
        /// RAM'i hangi dosyada olursa olsun en fazla bir parça + ara bellek kadar kullanılır.
        /// </summary>
        public const long PartBytes = 64L * 1024 * 1024;
        /// <summary>Kartta bir read / write komutunun taşıdığı blok (kartta malloc ile ayrılan ara bellek).</summary>
        public const int ChunkBytes = 8 * 1024 * 1024;

        /// <summary>İptal edildi mi (süren aktarımın ilerleme nesnesi)?</summary>
        private bool Cancelled { get { return _tp != null && _tp.CancelRequested; } }

        private System.Threading.CancellationToken CancelToken
        {
            get { return _tp != null ? _tp.Token : System.Threading.CancellationToken.None; }
        }

        /// <summary>
        /// Kartta açık iki dosya arasında <paramref name="len"/> bayt aktarır: ara belleğe 8 MB'lık bloklar halinde read,
        /// ardından write. Her bloktan sonra ilerleme bildirilir ve iptal denetlenir (iptal en geç bir blok sonra etki eder).
        /// Başarılıysa null, değilse neden ("iptal edildi" dahil).
        /// </summary>
        private async Task<string> CardCopyBytesAsync(int inFd, int outFd, string buf, long len, long inStart, long outStart)
        {
            string bad = await CardCopyLoopAsync(inFd, outFd, buf, len);
            if (bad != null) return bad;
            // Doğrulama (G42.11): iki dosyanın konumu tam beklenen yerde mi? Araya giren bir cevap okunan bayt sayısını
            // yanlış gösterseydi konumlar tutmazdı. lseek 32 bitlik döndürür: 4 GB'a göre (mod 2^32) karşılaştırılır.
            string v = await CheckPositionAsync(inFd, inStart + len, "kaynak");
            if (v == null) v = await CheckPositionAsync(outFd, outStart + len, "hedef");
            return v;
        }

        private async Task<string> CheckPositionAsync(int fd, long expected, string what)
        {
            string cmd = "lseek " + fd + ", 0, 1";
            ShellResponse r = await Exec(cmd, ShortTimeoutSec, true);
            OpResult common = CheckCommon(r, cmd);
            if (common != null)
            {
                if (r.Failure != null) { SetError(common); return "doğrulanamadı (" + common.Message + ")"; }
                return null;   // lseek yok / desteklenmiyor: doğrulama atlanır
            }
            if (!r.ReturnCode.HasValue || r.ReturnCode.Value == -1) return null;
            uint got = unchecked((uint)r.ReturnCode.Value);
            uint want = unchecked((uint)(expected & 0xFFFFFFFFL));
            if (got == want) return null;
            return "doğrulama başarısız: " + what + " dosyasında konum " + DeviceSpace.FormatBytes(expected) + " olmalıydı, kart " +
                   got + " bildirdi (aktarılan veri eksik / fazla)";
        }

        private async Task<string> CardCopyLoopAsync(int inFd, int outFd, string buf, long len)
        {
            long done = 0;
            while (done < len)
            {
                if (Cancelled) return "iptal edildi";
                int n = (int)Math.Min(ChunkBytes, len - done);
                string read = "read " + inFd + ", " + buf + ", " + n;
                ShellResponse r = await Exec(read, CopyTimeoutSec(n), true);
                string why = FdProblem(r, read);
                if (why != null) return "kaynaktan okunamadı (" + why + ")";
                int got = r.ReturnCode.Value;
                if (got <= 0) return "kaynak dosya beklenenden kısa (" + DeviceSpace.FormatBytes(done) + " sonra bitti)";
                string write = "write " + outFd + ", " + buf + ", " + got;
                r = await Exec(write, CopyTimeoutSec(got), true);
                why = FdProblem(r, write);
                if (why != null) return "hedefe yazılamadı (" + why + ")";
                if (r.ReturnCode.Value != got)
                    return "hedefe yazılamadı (" + got + " bayt yerine " + r.ReturnCode.Value + "; disk dolu olabilir)";
                done += got;
                if (_tp != null) _tp.CardBytes(done);
            }
            return null;
        }

        /// <summary>Kartta ara bellek ayırır (malloc); başarılıysa adresi ("0x…"), değilse null (neden <paramref name="why"/>).</summary>
        private async Task<string> CardAllocAsync(Action<string> why)
        {
            string cmd = "malloc " + ChunkBytes;
            ShellResponse r = await Exec(cmd, ShortTimeoutSec);
            OpResult common = CheckCommon(r, cmd);
            if (common != null)
            {
                if (r.Failure != null || common.MissingCommand != null) SetError(common);
                why(common.Message);
                return null;
            }
            if (r.ReturnHex == null || r.ReturnHex == "0x0" || r.ReturnCode == 0)
            {
                why("kartta " + DeviceSpace.FormatBytes(ChunkBytes) + " ara bellek ayrılamadı (malloc)");
                return null;
            }
            await EnsureBootTickAsync();
            if (_host != null) _host.AddCleanup("buf:" + r.ReturnHex, "free " + r.ReturnHex, 1, true, _bootTick);
            return r.ReturnHex;
        }

        private async Task CardFreeAsync(string buf)
        {
            ShellResponse r = await Exec("free " + buf, ShortTimeoutSec, true);
            if (r.Failure == null && _host != null) _host.RemoveCleanup("buf:" + buf);
        }

        /// <summary>Kart dosyasını kapatır (bağlantı koptuysa denenmez).</summary>
        private async Task<ShellResponse> CardCloseAsync(int fd, int timeoutSec)
        {
            ShellResponse r = await Exec("close " + fd, timeoutSec, true);
            if (r.Failure == null && _host != null) _host.RemoveCleanup("fd:" + fd);
            return r;
        }

        /// <summary>open'dan dönen tanıtıcıyı kaydeder: bağlantı koparsa yeniden bağlanınca kapatılır (G42.8).</summary>
        private async Task TrackFdAsync(int fd)
        {
            await EnsureBootTickAsync();
            if (_host != null) _host.AddCleanup("fd:" + fd, "close " + fd, 0, true, _bootTick);
        }

        /// <summary>Yarım kalabilecek hedef dosya: bağlantı koparsa yeniden bağlanınca silinir (kart yeniden başlasa da).</summary>
        private void TrackPartial(string path)
        {
            if (_host != null) _host.AddCleanup("rm:" + path, "rm " + FsPath.Quote(path), 2, false, _bootTick);
        }

        private void UntrackPartial(string path)
        {
            if (_host != null) _host.RemoveCleanup("rm:" + path);
        }

        private async Task EnsureBootTickAsync()
        {
            if (_bootTick.HasValue || _host == null) return;
            ShellResponse r = await Exec("tickGet", ShortTimeoutSec, true);
            if (r.Failure == null && r.ReturnCode.HasValue) _bootTick = unchecked((uint)r.ReturnCode.Value);
        }

        /// <summary>
        /// Büyük dosyayı karta parça parça aktarır (G39 / G41). Kartta hedef dosya bir kez açılır (O_WRONLY|O_CREAT|O_TRUNC)
        /// ve 8 MB'lık ara bellek ayrılır. Her parça (64 MB) FTP'ye gönderilir, kartta açılır, 8 MB'lık read / write
        /// bloklarıyla hedefin sonuna eklenir, kapatılır ve FTP'den silinir. Kartın FTP sürücüsü hiçbir zaman parça
        /// boyutundan büyük dosya açmaz. FTP gönderimi iptalde hemen kesilir; kartta en geç bir blok sonra durulur.
        /// Hata / iptalde hedef kapatılıp yarım dosya silinir. Başarılıysa null, değilse neden.
        /// </summary>
        private async Task<string> UploadInPartsAsync(IFileUploader uploader, TransferSettings settings, string local, string name, long size,
                                                      string dst, string step, IProgress<string> progress, FtpCopyTracker tracker)
        {
            int parts = (int)((size + PartBytes - 1) / PartBytes);
            Action<string> show = text =>
            {
                PendingCommand = text;
                Raise();
                if (progress != null) progress.Report(text);
            };

            string openOut = "open " + FsPath.Quote(dst) + ", 0x601, 0644";
            show("Kartta hedef dosya açılıyor " + step + SizeNote(size) + "  ·  " + openOut);
            if (_tp != null) _tp.Note("Kartta hedef dosya açılıyor (" + dst + ")");
            ShellResponse r = await Exec(openOut, ShortTimeoutSec);
            string why = FdProblem(r, openOut);
            if (why != null) return "kartta " + dst + " yazmak için açılamadı (" + why + ")";
            int outFd = r.ReturnCode.Value;
            await TrackFdAsync(outFd);
            TrackPartial(dst);

            string failure = null;
            string buf = await CardAllocAsync(w => failure = w);
            int done = 0;
            string pendingPart = null;   // FTP'ye gönderilmiş, henüz silinmemiş parça
            for (int p = 0; p < parts && failure == null; p++)
            {
                if (Cancelled) { failure = "iptal edildi"; break; }
                long offset = p * PartBytes;
                long len = Math.Min(PartBytes, size - offset);
                string partName = name + ".part" + (p + 1);
                string pstep = step + "  ·  parça " + (p + 1) + "/" + parts + " (" + DeviceSpace.FormatBytes(len) + ")";

                show("FTP'ye gönderiliyor " + pstep);
                if (tracker != null) tracker.Add(partName, false);
                pendingPart = partName;
                if (_tp != null) _tp.StartFtp("Parça " + (p + 1) + "/" + parts + ": FTP'ye gönderiliyor", len);
                try
                {
                    await uploader.UploadFileRangeAsync(local, offset, len, partName, _tp != null ? (Action<long>)_tp.FtpBytes : null, CancelToken);
                    if (_tp != null) _tp.EndFtp();
                }
                catch (OperationCanceledException) { failure = "iptal edildi"; break; }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical("FTP parça " + partName, ex);
                    failure = "parça " + (p + 1) + "/" + parts + " FTP'ye gönderilemedi (" + FtpErrorText(ex) + ")";
                    break;
                }

                string src = FsPath.Join(settings.CardPathPrefix, partName);
                string openIn = "open " + FsPath.Quote(src) + ", 0, 0";
                show("Kartta parça açılıyor " + pstep + "  ·  " + openIn);
                if (_tp != null) _tp.StartCard("Parça " + (p + 1) + "/" + parts + ": kartta açılıp hedefe ekleniyor", len);
                r = await Exec(openIn, CopyTimeoutSec(len));
                why = FdProblem(r, openIn);
                if (why != null) { failure = "parça " + (p + 1) + "/" + parts + " kartta açılamadı (kaynak " + src + "; " + why + ")"; break; }
                int inFd = r.ReturnCode.Value;
                await TrackFdAsync(inFd);

                show("Kartta ekleniyor " + pstep);
                string copyFail = await CardCopyBytesAsync(inFd, outFd, buf, len, 0, offset);
                if (Error == null) await CardCloseAsync(inFd, ShortTimeoutSec);
                if (copyFail != null)
                {
                    failure = copyFail == "iptal edildi" ? copyFail : "parça " + (p + 1) + "/" + parts + ": " + copyFail;
                    break;
                }
                if (_tp != null) _tp.EndCard();
                done++;
                try { await uploader.DeleteAsync(partName, false); if (tracker != null) tracker.Remove(partName); }
                catch (Exception ex) { ErrorText.LogTechnical("FTP parça silme " + partName, ex); }
                pendingPart = null;
            }

            // Hata / iptalde o anki parça FTP'de kalmasın (silinemezse "FTP kopyalarını sil" listesinde kalır)
            if (pendingPart != null)
            {
                try { await uploader.DeleteAsync(pendingPart, false); if (tracker != null) tracker.Remove(pendingPart); }
                catch (Exception ex) { ErrorText.LogTechnical("FTP parça silme " + pendingPart, ex); }
            }

            if (Error != null && failure != null) return failure + "; " + done + "/" + parts + " parça aktarılmıştı";
            if (buf != null) await CardFreeAsync(buf);
            ShellResponse closed = await CardCloseAsync(outFd, ShortTimeoutSec);
            if (failure == null && (closed.Failure != null || closed.ReturnCode != 0))
                failure = "karttaki dosya kapatılamadı (" + (closed.Failure ?? ("dönüş değeri " + closed.ReturnCode)) + ")";
            if (failure == null) { UntrackPartial(dst); return null; }
            // Yarım dosya kartta bırakılmaz
            if (closed.Failure == null)
            {
                ShellResponse rmr = await Exec("rm " + FsPath.Quote(dst), ShortTimeoutSec);
                if (rmr.Failure == null) UntrackPartial(dst);
            }
            return failure + "; " + done + "/" + parts + " parça aktarılmıştı, kartta yarım kalan dosya silindi";
        }

        /// <summary>
        /// Büyük kart dosyasını bilgisayara parça parça alır (G41): kaynak kartta bir kez açılır, her parça için FTP'de
        /// (kartın FTP sürücüsüyle) geçici bir dosya açılıp 8 MB'lık read / write bloklarıyla doldurulur ve kapatılır
        /// (sürücü dosyayı bu sırada FTP'ye yazar), ardından bilgisayara indirilip yerel dosyanın sonuna eklenir ve
        /// FTP'den silinir. İptal: FTP indirmesi hemen kesilir, kartta en geç bir blok sonra durulur. Hata / iptalde
        /// yarım yerel dosya ve FTP'deki geçici parça silinir. Başarılıysa null, değilse neden.
        /// </summary>
        private async Task<string> FetchInPartsAsync(FsEntry entry, string localPath, IFileUploader ftp, TransferSettings settings, string tempBase)
        {
            long size = entry.Size ?? 0;
            int parts = (int)((size + PartBytes - 1) / PartBytes);
            string openIn = "open " + FsPath.Quote(entry.FullPath) + ", 0, 0";
            PendingCommand = "Kartta dosya açılıyor  ·  " + openIn;
            Raise();
            if (_tp != null) _tp.Note("Kartta dosya açılıyor (" + entry.FullPath + ")");
            ShellResponse r = await Exec(openIn, ShortTimeoutSec);
            string why = FdProblem(r, openIn);
            if (why != null) return "kartta okumak için açılamadı (" + why + ")";
            int inFd = r.ReturnCode.Value;
            await TrackFdAsync(inFd);

            string failure = null;
            string buf = await CardAllocAsync(w => failure = w);
            string pendingRemote = null;
            int done = 0;
            try { System.IO.File.Create(localPath).Dispose(); }
            catch (Exception ex) { failure = "bilgisayara yazılamadı (" + ErrorText.Describe(ex) + ")"; }

            for (int p = 0; p < parts && failure == null; p++)
            {
                if (Cancelled) { failure = "iptal edildi"; break; }
                long len = Math.Min(PartBytes, size - p * PartBytes);
                string partName = tempBase + ".part" + (p + 1);
                string remote = FsPath.Join(settings.CardPathPrefix, partName);
                string label = "Parça " + (p + 1) + "/" + parts;

                // 1) Kartta: parçayı FTP'deki geçici dosyaya yaz
                string openOut = "open " + FsPath.Quote(remote) + ", 0x601, 0644";
                PendingCommand = label + ": kartta FTP'ye yazılıyor  ·  " + entry.Name;
                Raise();
                if (_tp != null) _tp.StartCard(label + ": kartta FTP'ye yazılıyor", len);
                r = await Exec(openOut, ShortTimeoutSec);
                why = FdProblem(r, openOut);
                if (why != null) { failure = label + " için FTP'de geçici dosya açılamadı (" + why + ")"; break; }
                int outFd = r.ReturnCode.Value;
                await TrackFdAsync(outFd);
                pendingRemote = partName;
                string copyFail = await CardCopyBytesAsync(inFd, outFd, buf, len, p * PartBytes, 0);
                if (Error != null) { failure = label + ": " + (copyFail ?? "bağlantı koptu"); break; }
                // Kapatınca kartın FTP sürücüsü dosyayı sunucuya yazar: parça büyüklüğünde süre tanınır
                ShellResponse closed = await CardCloseAsync(outFd, CopyTimeoutSec(len));
                if (copyFail != null) { failure = copyFail == "iptal edildi" ? copyFail : label + ": " + copyFail; break; }
                if (closed.Failure != null || closed.ReturnCode != 0)
                {
                    failure = label + " FTP'ye yazılamadı (kapatılırken " + (closed.Failure ?? ("dönüş değeri " + closed.ReturnCode)) + ")";
                    break;
                }
                if (_tp != null) _tp.EndCard();

                // 2) Bilgisayara: FTP'den indir, yerel dosyanın sonuna ekle
                if (Cancelled) { failure = "iptal edildi"; break; }
                PendingCommand = label + ": FTP'den indiriliyor  ·  " + entry.Name;
                Raise();
                if (_tp != null) _tp.StartFtp(label + ": FTP'den bilgisayara indiriliyor", len);
                try
                {
                    await ftp.DownloadFileAsync(partName, localPath, _tp != null ? (Action<long>)_tp.FtpBytes : null, CancelToken, true);
                    if (_tp != null) _tp.EndFtp();
                }
                catch (OperationCanceledException) { failure = "iptal edildi"; break; }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical("FTP parça indirme " + partName, ex);
                    failure = label + " FTP'den indirilemedi (" + FtpErrorText(ex) + ")";
                    break;
                }
                long localLen = LocalSize(localPath);
                if (localLen != p * PartBytes + len)
                {
                    failure = label + " doğrulama başarısız: bilgisayardaki dosya " + DeviceSpace.FormatBytes(p * PartBytes + len) +
                              " olmalıydı, " + DeviceSpace.FormatBytes(localLen) + " oldu";
                    break;
                }
                try { await ftp.DeleteAsync(partName, false); pendingRemote = null; }
                catch (Exception ex) { ErrorText.LogTechnical("FTP parça silme " + partName, ex); }
                done++;
            }

            if (Error == null)
            {
                if (buf != null) await CardFreeAsync(buf);
                await CardCloseAsync(inFd, ShortTimeoutSec);
            }
            if (pendingRemote != null)
            {
                try { await ftp.DeleteAsync(pendingRemote, false); }
                catch (Exception ex) { ErrorText.LogTechnical("FTP parça silme " + pendingRemote, ex); }
            }
            if (failure == null) return null;
            try { if (System.IO.File.Exists(localPath)) System.IO.File.Delete(localPath); }
            catch (Exception ex) { ErrorText.LogTechnical("yarım dosya silme " + localPath, ex); }
            return failure + "; " + done + "/" + parts + " parça alınmıştı, bilgisayardaki yarım dosya silindi";
        }

        /// <summary>open'ın döndürdüğü dosya tanıtıcısında sorun (yoksa null). Bağlantı / eksik komut hatası Error'a yazılır.</summary>
        private string FdProblem(ShellResponse r, string cmd)
        {
            OpResult common = CheckCommon(r, cmd);
            if (common != null)
            {
                if (r.Failure != null || common.MissingCommand != null) SetError(common);
                return common.Message;
            }
            if (!r.ReturnCode.HasValue) return "kartın cevabında dönüş değeri bulunamadı";
            if (r.ReturnCode.Value < 0) return "dönüş değeri " + r.ReturnCode.Value;
            return null;
        }

        private static long LocalSize(string path)
        {
            try { return new System.IO.FileInfo(path).Length; } catch { return 0; }
        }

        /// <summary>Durum metni için boyut notu: "  ·  2,5 GB" (büyük dosyada "birkaç dakika sürebilir" ile).</summary>
        private static string SizeNote(long bytes)
        {
            if (bytes <= 0) return "";
            string s = "  ·  " + DeviceSpace.FormatBytes(bytes);
            if (bytes >= 100L * 1024 * 1024) s += " (büyük dosya: kartta kopyalama dakikalar sürebilir)";
            return s;
        }

        /// <summary>Yolun cihazı: "/ata0a/logs" → "/ata0a".</summary>
        public static string DeviceOf(string path)
        {
            if (string.IsNullOrEmpty(path) || path[0] != '/') return path;
            int k = path.IndexOf('/', 1);
            return k < 0 ? path : path.Substring(0, k);
        }

        /// <summary>Hedef kartın FAT diski mi (/ata…, /bd…)?</summary>
        public static bool IsFatDisk(string path)
        {
            return WantsSpace(DeviceOf(path));
        }

        /// <summary>
        /// Yüklemeden önce hedef diskte yer var mı? Boş alan dosyaları FTP'ye göndermeden önce dosFsShow ile güncel
        /// olarak okunur. Hedefte aynı adla duran dosyaların boyutu (üzerine yazılacak) boş alana eklenir. Boş alan
        /// öğrenilemezse yükleme engellenmez. Yer yetmiyorsa hata, yoksa null.
        /// </summary>
        private async Task<OpResult> CheckFreeSpaceAsync(string destDir, long needBytes, IList<string> localPaths)
        {
            string device = DeviceOf(destDir);
            if (needBytes <= 0 || !WantsSpace(device)) return null;
            PendingCommand = "Kartta boş alan denetleniyor (" + device + ")";
            Raise();
            DeviceSpace sp = null;
            try
            {
                ShellResponse r = await _exec("dosFsShow " + FsPath.Quote(device), SpaceTimeoutSec);
                if (r != null && r.Failure == null) sp = DosFsShowParser.Parse(r.OutputLines);
            }
            catch (Exception ex) { ErrorText.LogTechnical("dosFsShow " + device, ex); }
            if (sp == null || !sp.HasFree) return null;
            _space[device] = sp;

            long reclaim = 0;
            if (destDir == Current.Path)
            {
                var names = new HashSet<string>(localPaths.Select(p => System.IO.Path.GetFileName(p.TrimEnd('\\', '/'))), StringComparer.OrdinalIgnoreCase);
                foreach (FsEntry e in Entries)
                    if (e.Kind == FsKind.File && e.Size.HasValue && names.Contains(e.Name)) reclaim += e.Size.Value;
            }
            if (needBytes <= sp.Free + reclaim) return null;
            return OpResult.Fail("Kartın diskinde yeterli boş alan yok: yüklenecek " + DeviceSpace.FormatBytes(needBytes) + ", " +
                                 device + " üzerinde boş " + DeviceSpace.FormatBytes(sp.Free) + ". Hiçbir şey gönderilmedi.");
        }

        /// <summary>Yüklenecek öğenin adı / varlığıyla ilgili sorun (yoksa null). Kartın kabuğu ASCII dışı adları güvenle işleyemez.</summary>
        /// <summary>
        /// FTP çalışma klasöründe tek bir aktarıma özel geçici ad: "_tkt_" + 8 onaltılık + "_" + asıl ad. Aynı ad aynı anda
        /// birden çok kartın aktarımında kullanılsa da çakışmaz; önek "FTP kopyalarını sil"in artık taramasıyla tanınır.
        /// </summary>
        public static string FtpTempName(string name)
        {
            return "_tkt_" + Guid.NewGuid().ToString("N").Substring(0, 8) + "_" + name;
        }

        /// <summary>Büyük dosyanın FTP parçalarının ortak adı (parçalar "….partN"): "_parca_" + 8 onaltılık + "_" + asıl ad.</summary>
        public static string FtpPartBase(string name)
        {
            return "_parca_" + Guid.NewGuid().ToString("N").Substring(0, 8) + "_" + name;
        }

        public static string UploadNameProblem(string localPath, string name, bool isDir)
        {
            if (string.IsNullOrEmpty(name)) return "geçersiz yol";
            if (!isDir && !System.IO.File.Exists(localPath)) return "bilgisayarda bulunamadı (" + localPath + ")";
            if (name.IndexOf('"') >= 0) return "adında çift tırnak (\") var; kartın kabuğu bu adı işleyemez";
            if (name.Any(c => c > 126 || c < 32))
                return "adında Türkçe ya da özel karakter var (" + new string(name.Where(c => c > 126 || c < 32).Distinct().ToArray()) +
                       "); kartın kabuğu bu adı doğru yazamaz. Dosyayı İngilizce karakterlerle yeniden adlandırın";
            return null;
        }

        // ---------- Kart başına FTP ----------

        /// <summary>
        /// Kartın FTP bilgisini (sunucu, kullanıcı, parola) kartın kendisinden alır (version). Ham cevap
        /// tanılama paneline parolası gizlenmiş olarak yazılır.
        /// </summary>
        public async Task<CardFtpResult> ObtainFtpAsync()
        {
            if (Busy) return new CardFtpResult { Error = "Başka bir işlem sürüyor." };
            BeginWork(CardFtpConfigurator.Command + "  ·  kartın FTP bilgisi alınıyor");
            try
            {
                CardFtpResult r = await CardFtpConfigurator.ObtainAsync((c, t) => Exec(c, t));
                if (r.MaskedResponse != null) LastResponse = r.MaskedResponse;   // parola hiçbir zaman panelde görünmez
                if (!r.Ok)
                {
                    Error = r.Error;
                    ErrorIsWarning = r.MissingCommand != null;
                }
                return r;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("version (FTP bilgisi)", ex);
                var r = new CardFtpResult { Error = "Kartın FTP bilgisi alınamadı: " + ErrorText.Describe(ex) };
                Error = r.Error;
                return r;
            }
            finally
            {
                EndWork();
            }
        }

        public sealed class FtpTestStep
        {
            public string Name;
            public bool Ok;
            public bool Skipped;
            public string Detail;
        }

        /// <summary>
        /// FTP'nin gerçekten kullanılabildiğini aşama aşama sınar (yalnız bağlantı değil): oturum + listeleme,
        /// FTP'ye yazma, KARTIN aynı dosyayı görmesi ve silme. Bağlantı sınaması başarılı olsa da yükleme
        /// başarısız olabildiği için yazma ve kart tarafı ayrıca denenir.
        /// </summary>
        public async Task<List<FtpTestStep>> TestFtpAsync(IFileUploader up, TransferSettings eff, IProgress<string> progress)
        {
            var steps = new List<FtpTestStep>();
            string probe = "_vision_sinama_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".txt";
            Func<string, Func<Task<string>>, Task<bool>> run = async (name, op) =>
            {
                if (progress != null) progress.Report(name + "…");
                var st = new FtpTestStep { Name = name };
                steps.Add(st);
                try { st.Detail = await op(); st.Ok = true; }
                catch (Exception ex) { st.Detail = FtpErrorText(ex); ErrorText.LogTechnical("FTP sınama: " + name, ex); }
                return st.Ok;
            };

            if (!await run("FTP oturumu ve " + TransferSettings.WorkFolderName + " çalışma klasörü",
                    async () => { await up.EnsureWorkFolderAsync(); await up.TestAsync(); return "ftp://" + eff.FtpHost + eff.NormalizedRemoteDir; }))
                return steps;
            if (!await run("FTP'ye yazma (deneme dosyası)", async () => { await up.UploadBytesAsync(System.Text.Encoding.ASCII.GetBytes("Vision FTP sinamasi\r\n"), probe); return probe; }))
                return steps;

            // Kart aynı dosyayı görüyor mu? (yükleme sonrası kartta copy için şart)
            string cardDir = eff.CardPathPrefix;
            if (Busy)
                steps.Add(new FtpTestStep { Name = "Kartın dosyayı görmesi", Skipped = true, Detail = "başka bir işlem sürüyor" });
            else
            {
                BeginWork("FTP sınaması: kart " + cardDir + " klasörünü listeliyor");
                try
                {
                    string cmd = _listCommand + " " + FsPath.Quote(cardDir);
                    ShellResponse lr = await Exec(cmd, ShortTimeoutSec);
                    if (lr.UndefinedSymbol != null && _listCommand == "ll") { _listCommand = "ls"; cmd = "ls " + FsPath.Quote(cardDir); lr = await Exec(cmd, ShortTimeoutSec); }
                    var st = new FtpTestStep { Name = "Kartın dosyayı görmesi (" + cardDir + ")" };
                    if (lr.Failure != null) st.Detail = lr.Failure;
                    else if (!lr.IsSuccess) st.Detail = "kart bu klasörü listeleyemedi (" + cmd + (lr.ReturnCode.HasValue ? " → " + lr.ReturnCode.Value : "") + "). Kartın gördüğü yol yanlış olabilir.";
                    else if (!lr.OutputLines.Any(l => l.Contains(probe))) st.Detail = "kart klasörü listeledi ama deneme dosyasını göremedi: FTP klasörü ile kartın gördüğü yol aynı yer değil.";
                    else { st.Ok = true; st.Detail = FsPath.Join(cardDir, probe); }
                    steps.Add(st);
                }
                finally { EndWork(); }
            }

            await run("Deneme dosyasını FTP'den silme", async () => { await up.DeleteAsync(probe, false); return probe; });
            return steps;
        }

        /// <summary>Kartın FTP'de bıraktığı kopyaları siler (kullanıcı "FTP kopyalarını sil" deyince).</summary>
        public async Task<OpResult> DeleteFtpCopiesAsync(IFileUploader up, FtpCopyTracker tracker)
        {
            if (Busy) return Reject("Başka bir işlem sürüyor.");
            var items = tracker.Items;
            if (items.Count == 0) return Reject("FTP'de silinecek kopya yok.");
            BeginWork("FTP kopyaları siliniyor");
            int ok = 0;
            var failed = new List<string>();
            try
            {
                foreach (var it in items)
                {
                    PendingCommand = "FTP'den siliniyor: " + it.Name;
                    Raise();
                    try { await up.DeleteAsync(it.Name, it.IsDirectory); tracker.Remove(it.Name); ok++; }
                    catch (Exception ex)
                    {
                        var fo = ex as FtpOperationException;
                        var we = (fo != null ? fo.InnerException : ex) as System.Net.WebException;
                        var r = we != null ? we.Response as System.Net.FtpWebResponse : null;
                        if (r != null && r.StatusCode == System.Net.FtpStatusCode.ActionNotTakenFileUnavailable)
                        {
                            tracker.Remove(it.Name); ok++;   // zaten yok (ör. elle silinmiş): listeden çıkar
                            continue;
                        }
                        ErrorText.LogTechnical("FTP kopyası silme " + it.Name, ex);
                        failed.Add(it.Name + " (" + FtpErrorText(ex) + ")");
                    }
                }
                if (failed.Count == 0) { Notice = ok + " FTP kopyası silindi."; return OpResult.Success(Notice); }
                var res = OpResult.Fail((ok > 0 ? ok + " kopya silindi; " : "") + failed.Count + " kopya silinemedi: " + string.Join(" · ", failed));
                SetError(res);
                return res;
            }
            finally { EndWork(); }
        }

        // ---------- Ortak çalıştırma ----------

        /// <summary>Olay günlüğüne ve hata şeridine yazılan kart cevabının en fazla uzunluğu.</summary>
        private const int MaxAnswerLength = 200;

        /// <summary>Kartın bastığı metin tek satırda (boş satırlar atılır, uzunsa kısaltılır); metin basmadıysa null.</summary>
        internal static string CardAnswer(ShellResponse resp, int maxLength)
        {
            if (resp == null || resp.OutputLines == null) return null;
            string text = string.Join(" / ", resp.OutputLines.Select(l => l.Trim()).Where(l => l.Length > 0));
            if (text.Length == 0) return null;
            return text.Length > maxLength ? text.Substring(0, maxLength).TrimEnd() + "…" : text;
        }

        /// <summary>Komutun neden başarısız olduğu, kartın kendi cevabıyla: "dönüş değeri -1; kartın cevabı: …".</summary>
        internal static string FailureReason(ShellResponse resp, int maxLength)
        {
            string code = resp.ReturnCode.HasValue ? "dönüş değeri " + resp.ReturnCode.Value
                        : resp.TimedOut ? "kart zamanında cevap vermedi" : "dönüş değeri gelmedi";
            string answer = CardAnswer(resp, maxLength);
            return code + (answer != null ? "; kartın cevabı: " + answer : "");
        }

        /// <summary>
        /// Silme cevabının dönüş değeri okunamadığında öğe hâlâ kartta mı (G66.6)? Bulunduğu klasör listelenir; silme komutu
        /// yeniden gönderilmez. null: denetlenemedi. Gelen çıktının gerçekten liste olduğu denetlenir: silme sürüyorsa
        /// onun gecikmiş dönüş değeri bu komutun cevabı sanılabilir, boş çıktı "silindi" sayılmaz.
        /// </summary>
        private async Task<bool?> StillOnCardAsync(FsEntry entry, string deleteCmd, ShellResponse deleteResp)
        {
            ErrorText.LogDetail("silme cevabında dönüş değeri okunamadı, karttan bakılıyor: " + deleteCmd, deleteResp.Raw);
            string dir = ParentOf(entry);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                ShellResponse r = await Exec(_listCommand + " " + FsPath.Quote(dir), ShortTimeoutSec);
                if (r.Failure != null) return null;
                if (!r.IsSuccess || !LsParser.LooksLikeLongListing(r.OutputLines)) continue;
                return LsParser.Parse(r.OutputLines, dir).Any(x => string.Equals(x.Name, entry.Name, StringComparison.OrdinalIgnoreCase));
            }
            return null;
        }

        /// <param name="deleted">Silme komutuysa silinen öğe: cevap okunamazsa kartta hâlâ var mı diye bakılır (G66.6).</param>
        private async Task<OpResult> RunAsync(string cmd, int timeoutSec, string failPrefix, string successMessage, string failHint = null,
                                              FsEntry deleted = null)
        {
            if (Busy) return Reject("Başka bir işlem sürüyor.");
            BeginWork(cmd);
            try
            {
                ShellResponse resp = await Exec(cmd, timeoutSec);
                OpResult bad = CheckReturn(resp, failPrefix, failHint);
                if (bad != null)
                {
                    // Kartın bastığı metin de gösterilir: neden yalnız dönüş değerinden anlaşılmıyor (G66.2)
                    string answer = bad.MissingCommand == null && resp.Failure == null ? CardAnswer(resp, MaxAnswerLength) : null;
                    if (answer != null) bad.Message += " Kartın cevabı: " + answer;
                    if (deleted != null && bad.MissingCommand == null && resp.Failure == null && !resp.ReturnCode.HasValue)
                    {
                        bool? there = await StillOnCardAsync(deleted, cmd, resp);
                        if (there == false)
                        {
                            LogEvent(CardEventLog.Files, successMessage + "  (" + cmd + "; kartın cevabı okunamadı, silindiği listeden görüldü)");
                            await RefreshListingQuietly();
                            Notice = successMessage;
                            return new OpResult { Ok = true, Message = successMessage, Response = resp };
                        }
                        bad.Message += there == true ? " Öğe hâlâ kartta." : " Silinip silinmediği denetlenemedi; F5 ile listeyi yenileyin.";
                        await RefreshListingQuietly();   // içindekilerin bir kısmı silinmiş olabilir
                    }
                    SetError(bad);
                    LogEvent(CardEventLog.Files, "Başarısız: " + bad.Message + "  (" + cmd + ")");
                    return bad;
                }
                LogEvent(CardEventLog.Files, successMessage + "  (" + cmd + ")");
                await RefreshListingQuietly();
                Notice = successMessage;
                return new OpResult { Ok = true, Message = successMessage, Response = resp };
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("dosya gezgini " + cmd, ex);
                var r = OpResult.Fail(failPrefix + ": " + ErrorText.Describe(ex));
                SetError(r);
                LogEvent(CardEventLog.Files, "Başarısız: " + r.Message + "  (" + cmd + ")");
                return r;
            }
            finally
            {
                EndWork();
            }
        }

        /// <summary>İşlemden sonra mevcut klasörü yeniden listeler (geçmişe eklemez; başarısızsa eski liste kalır).</summary>
        private async Task RefreshListingQuietly()
        {
            OpResult r = await ListAsync(Current, null);
            if (r.Ok && _lastListing != null) Entries = _lastListing;
        }

        private async Task<ShellResponse> Exec(string cmd, int timeoutSec, bool chained = false)
        {
            ShellResponse resp = _host != null ? await _host.ExecuteAsync(cmd, timeoutSec, chained) : await _exec(cmd, timeoutSec);
            LastResponse = resp;
            return resp;
        }

        /// <summary>Gönderim hatası / zaman aşımı / eksik komut. Sorun yoksa null.</summary>
        private static OpResult CheckCommon(ShellResponse resp, string what)
        {
            if (resp.Failure != null) return new OpResult { Ok = false, Message = resp.Failure, Response = resp };
            if (resp.UndefinedSymbol != null)
                return new OpResult
                {
                    Ok = false,
                    MissingCommand = resp.UndefinedSymbol,
                    Response = resp,
                    Message = "Bu işlem için gereken \"" + resp.UndefinedSymbol + "\" komutu kartın imajında (sembol tablosunda) yok. " +
                              "Kartta hiçbir değişiklik yapılmadı.",
                };
            if (resp.TimedOut && !resp.ReturnCode.HasValue)
                return new OpResult { Ok = false, Response = resp, Message = "Kart zamanında cevap vermedi (\"" + what + "\")." };
            return null;
        }

        /// <summary>CheckCommon + dönüş değeri 0 kontrolü. Sorun yoksa null.</summary>
        private static OpResult CheckReturn(ShellResponse resp, string failPrefix, string hint)
        {
            OpResult common = CheckCommon(resp, resp.Command);
            if (common != null)
            {
                if (common.MissingCommand == null) common.Message = failPrefix + ": " + common.Message;
                return common;
            }
            if (!resp.ReturnCode.HasValue)
                return new OpResult { Ok = false, Response = resp, Message = failPrefix + ": kartın cevabında dönüş değeri bulunamadı." };
            if (resp.ReturnCode.Value != 0)
                return new OpResult
                {
                    Ok = false,
                    Response = resp,
                    Message = failPrefix + " (dönüş değeri " + resp.ReturnCode.Value + ")." + (hint != null ? " " + hint : ""),
                };
            return null;
        }

        private static string ParentOf(FsEntry e)
        {
            string p = e.FullPath;
            int i = p.LastIndexOf('/');
            if (i > 0) return p.Substring(0, i);
            int c = p.LastIndexOf(':');
            return c >= 0 ? p.Substring(0, c + 1) : "/";
        }

        /// <summary>Reddedilen (başlamadan geri çevrilen) istek sayısı: olay günlüğüne yalnız başlamış işlerin sonucu yazılır.</summary>
        private int _rejectCount;

        /// <summary>Kartın olay günlüğüne yazar (G49); oturumsuz yürütücüyle kurulduysa yazmaz.</summary>
        private void LogEvent(string category, string message)
        {
            if (_host == null || string.IsNullOrEmpty(message)) return;
            try { _host.LogEvent(category, message); } catch { }
        }

        /// <summary>Başlamış işin sonucunu günlüğe yazar; istek reddedildiyse (<paramref name="rejectsBefore"/> değişmişse) yazmaz.</summary>
        private void LogResult(OpResult r, int rejectsBefore, string category, string okMessage = null)
        {
            if (r == null) return;
            if (r.Ok) LogEvent(category, okMessage ?? r.Message);
            else if (_rejectCount == rejectsBefore) LogEvent(category, "Başarısız: " + (r.Detail ?? r.Message));
        }

        private OpResult Reject(string message)
        {
            _rejectCount++;
            Error = message;
            ErrorIsWarning = true;
            Notice = null;
            Raise();
            return OpResult.Fail(message);
        }

        private void SetError(OpResult r)
        {
            Error = r.Message;
            ErrorIsWarning = r.MissingCommand != null || r.IsWarning;
        }

        private void BeginWork(string pending)
        {
            Busy = true;
            Error = null;
            ErrorIsWarning = false;
            Notice = null;
            PendingCommand = pending;
            Raise();
        }

        private void EndWork()
        {
            Busy = false;
            PendingCommand = null;
            Raise();
        }

        private void Raise()
        {
            var h = Changed;
            if (h != null) h();
        }
    }
    /// <summary>Kart Dosya Gezgini'nde sıralama sütunu (G61.6). None: kartın verdiği sıra (varsayılan).</summary>
    public enum FileSortColumn { None = -1, Name = 0, Kind = 1, Size = 2, Modified = 3 }

    /// <summary>
    /// Kart Dosya Gezgini listesinin sıralaması (G61.6) ve klasörde ada göre arama (G61.7) — arayüzden bağımsız.
    /// Sıralamada cihazlar ve klasörler her zaman dosyaların üstünde kalır (Windows Gezgini gibi); değeri bilinmeyenler
    /// (boyut / tarih yok) yön ne olursa olsun sona gider; eşitlikte ad, sonra kartın verdiği sıra.
    /// </summary>
    public static class FileListOrder
    {
        private static readonly string[] Months = { "jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec" };

        public static List<FsEntry> Sort(IList<FsEntry> entries, FileSortColumn column, bool descending, DateTime now)
        {
            var list = new List<FsEntry>(entries ?? new List<FsEntry>());
            if (column == FileSortColumn.None) return list;
            var index = new Dictionary<FsEntry, int>();
            for (int i = 0; i < list.Count; i++) index[list[i]] = i;
            list.Sort((a, b) =>
            {
                int c = GroupRank(a).CompareTo(GroupRank(b));
                if (c != 0) return c;
                c = CompareBy(a, b, column, descending, now);
                if (c != 0) return c;
                c = NaturalCompare(a.Name, b.Name);
                return c != 0 ? c : index[a].CompareTo(index[b]);
            });
            return list;
        }

        /// <summary>Cihaz 0, klasör 1, türü bilinmeyen 2, dosya 3.</summary>
        private static int GroupRank(FsEntry e)
        {
            switch (e.Kind)
            {
                case FsKind.Device: return 0;
                case FsKind.Folder: return 1;
                case FsKind.File: return 3;
                default: return 2;
            }
        }

        private static int CompareBy(FsEntry a, FsEntry b, FileSortColumn column, bool descending, DateTime now)
        {
            int c;
            switch (column)
            {
                case FileSortColumn.Name:
                    c = NaturalCompare(a.Name, b.Name);
                    return descending ? -c : c;
                case FileSortColumn.Kind:
                    c = string.Compare(a.KindText, b.KindText, StringComparison.CurrentCultureIgnoreCase);
                    return descending ? -c : c;
                case FileSortColumn.Size:
                    return CompareNullable(SizeKey(a), SizeKey(b), descending);
                case FileSortColumn.Modified:
                    return CompareNullable(ParseModified(a.Modified, now), ParseModified(b.Modified, now), descending);
                default:
                    return 0;
            }
        }

        /// <summary>Boyut: dosyada boyutu, cihazda boş alanı; bilinmiyorsa null.</summary>
        private static long? SizeKey(FsEntry e)
        {
            if (e.Kind == FsKind.Device) return e.Space != null && e.Space.HasFree ? (long?)e.Space.Free : null;
            return e.Size;
        }

        /// <summary>Değeri olmayan her zaman sonda; olanlar yöne göre.</summary>
        private static int CompareNullable<T>(T? a, T? b, bool descending) where T : struct, IComparable<T>
        {
            if (!a.HasValue || !b.HasValue) return a.HasValue == b.HasValue ? 0 : a.HasValue ? -1 : 1;
            int c = a.Value.CompareTo(b.Value);
            return descending ? -c : c;
        }

        /// <summary>
        /// "ll"nin tarih sütunu: "Jun 12 14:30" (yıl yok: içinde bulunulan yıl; o tarih bugünden ileride kalıyorsa
        /// geçen yıl) ya da "Jun 12 2024". Okunamazsa null.
        /// </summary>
        public static DateTime? ParseModified(string text, DateTime now)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string[] p = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 3) return null;
            int month = Array.IndexOf(Months, p[0].ToLowerInvariant()) + 1;
            int day;
            if (month <= 0 || !int.TryParse(p[1], out day) || day < 1 || day > 31) return null;
            int year = now.Year, hour = 0, minute = 0;
            int colon = p[2].IndexOf(':');
            if (colon > 0)
            {
                if (!int.TryParse(p[2].Substring(0, colon), out hour) || !int.TryParse(p[2].Substring(colon + 1), out minute)) return null;
                if (hour > 23 || minute > 59) return null;
            }
            else if (!int.TryParse(p[2], out year) || year < 1900 || year > 9999) return null;
            if (day > DateTime.DaysInMonth(year, month)) return null;
            var d = new DateTime(year, month, day, hour, minute, 0);
            if (colon > 0 && d > now.AddDays(1))
            {
                if (day > DateTime.DaysInMonth(year - 1, month)) return null;
                d = new DateTime(year - 1, month, day, hour, minute, 0);
            }
            return d;
        }

        /// <summary>
        /// Doğal sıralama (Windows Gezgini gibi): büyük / küçük harf duyarsız, rakam dizileri sayı olarak karşılaştırılır
        /// ("log2" &lt; "log10"; baştaki sıfırlar eşitse sona kalan farka bakılır).
        /// </summary>
        public static int NaturalCompare(string a, string b)
        {
            a = a ?? ""; b = b ?? "";
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int si = i, sj = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string na = a.Substring(si, i - si).TrimStart('0'), nb = b.Substring(sj, j - sj).TrimStart('0');
                    if (na.Length != nb.Length) return na.Length.CompareTo(nb.Length);
                    int c = string.CompareOrdinal(na, nb);
                    if (c != 0) return c;
                    c = (i - si).CompareTo(j - sj);   // "01" ile "1": kısa olan önce
                    if (c != 0) return c;
                }
                else
                {
                    int c = string.Compare(a, i, b, j, 1, StringComparison.CurrentCultureIgnoreCase);
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }

        /// <summary>Klasörde arama (G61.7): adında sorgu geçen öğelerin sırası (büyük / küçük harf duyarsız). Boş sorgu: boş.</summary>
        public static List<int> NameMatches(IList<FsEntry> entries, string query)
        {
            var result = new List<int>();
            if (entries == null || string.IsNullOrEmpty(query)) return result;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && (entries[i].Name ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) result.Add(i);
            return result;
        }
    }
}
