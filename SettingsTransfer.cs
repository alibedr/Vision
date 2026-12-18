using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Vision
{
    /// <summary>
    /// Ayarları dışa / içe aktarma (G63.3). Dışa aktarma: %APPDATA%\TelnetCards içindeki bütün .xml ve .txt dosyaları (Vision
    /// ayarları, kartlar, boot ayarı kayıtları, komut geçmişleri) tek bir .zip dosyasında. İçe aktarma: dosya denetlenir,
    /// özeti gösterilir; seçilen kip (Birleştir / Değiştir) bir hazırlık klasörüne yazılır ve Vision yeniden başlar. Asıl
    /// uygulama yeni Vision açılırken, ayarlar okunmadan önce yapılır (<see cref="ApplyPending"/>): eski Vision kapanırken
    /// kendi ayarlarını yazdığı için içe aktarılanların üzerine yazılmasın diye. Uygulamadan önce mevcut ayarlar
    /// kendiliğinden dışa aktarılır (geri dönülebilsin). Telnet giriş şifreleri dosyaya konmaz; içe aktarınca bu
    /// bilgisayardaki hesaplar ve şifreleri korunur (G65.7).
    /// </summary>
    public static class SettingsTransfer
    {
        public const string ManifestName = "Vision-ayarlari.bilgi";
        public const string PendingFolderName = "_ice_aktarilacak";
        public const string ModeFileName = "kip.bilgi";

        public enum Mode { Merge, Replace }

        /// <summary>Açılışta uygulanan içe aktarmanın sonucu (ana pencere gösterir; yoksa null).</summary>
        public static string StartupMessage { get; set; }

        /// <summary>Dosyadaki ayarların özeti.</summary>
        public sealed class PackageInfo
        {
            public List<string> Files = new List<string>();
            public int Groups, Cards, BootRecords, HistoryFiles;
            public bool HasSettings;
            public string ExportedVersion, ExportedAt, ExportedOn;   // bilgi dosyasından (yoksa null)

            public string Summary()
            {
                var parts = new List<string> { Groups + " grup", Cards + " kart", BootRecords + " boot ayarı kaydı" };
                if (HistoryFiles > 0) parts.Add(HistoryFiles + " komut geçmişi dosyası");
                if (HasSettings) parts.Add("Vision ayarları");
                return string.Join(", ", parts);
            }
        }

        /// <summary>Aktarılan dosyalar: veri klasörünün kendisindeki .xml ve .txt (yedekler, geçici dosyalar ve alt klasörler hariç).</summary>
        public static bool IsTransferable(string fileName)
        {
            string ext = Path.GetExtension(fileName ?? "");
            return string.Equals(ext, ".xml", StringComparison.OrdinalIgnoreCase) || string.Equals(ext, ".txt", StringComparison.OrdinalIgnoreCase);
        }

        public static List<string> TransferableFiles(string dataDir)
        {
            if (!Directory.Exists(dataDir)) return new List<string>();
            return Directory.GetFiles(dataDir).Where(f => IsTransferable(Path.GetFileName(f)))
                            .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static string DefaultFileName(DateTime now) { return "kullanici_ayarlari_" + now.ToString("yyyy-MM-dd") + ".zip"; }

        /// <summary>Ayarları dosyaya yazar; yazılan dosya sayısını döndürür.</summary>
        public static int Export(string dataDir, string zipPath)
        {
            List<string> files = TransferableFiles(dataDir);
            if (files.Count == 0) throw new InvalidOperationException("aktarılacak ayar dosyası yok");
            string tmp = zipPath + ".tmp";
            if (File.Exists(tmp)) File.Delete(tmp);
            using (var fs = new FileStream(tmp, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (string f in files)
                {
                    ZipArchiveEntry e = zip.CreateEntry(Path.GetFileName(f), CompressionLevel.Optimal);
                    using (Stream outS = e.Open())
                    using (var inS = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        if (string.Equals(Path.GetFileName(f), ConfigStore.FileName, StringComparison.OrdinalIgnoreCase))
                            WriteWithoutPasswords(inS, outS);   // giriş şifreleri dosyaya konmaz (G65.7)
                        else
                            inS.CopyTo(outS);
                    }
                }
                ZipArchiveEntry m = zip.CreateEntry(ManifestName);
                using (var w = new StreamWriter(m.Open(), new UTF8Encoding(false)))
                {
                    w.WriteLine("Surum=" + AppInfo.Version);
                    w.WriteLine("Tarih=" + DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
                    w.WriteLine("Bilgisayar=" + Environment.MachineName);
                }
            }
            if (File.Exists(zipPath)) File.Delete(zipPath);
            File.Move(tmp, zipPath);
            return files.Count;
        }

        /// <summary>
        /// Vision ayarlarını telnet giriş şifreleri olmadan yazar (kullanıcı adları, varsayılan hesap ve istem metinleri kalır).
        /// Şifreler bu Windows kullanıcısına bağlı saklanır (DPAPI): başka bilgisayarda zaten çözülemez, dosyada da bulunmaz.
        /// Dosya okunamazsa olduğu gibi kopyalanır (eski / bozuk dosyada şifre yoktur).
        /// </summary>
        public static void WriteWithoutPasswords(Stream input, Stream output)
        {
            var ms = new MemoryStream();
            input.CopyTo(ms);
            var doc = new System.Xml.XmlDocument { PreserveWhitespace = true };
            try
            {
                ms.Position = 0;
                doc.Load(ms);
            }
            catch (System.Xml.XmlException)
            {
                ms.Position = 0;
                ms.CopyTo(output);
                return;
            }
            System.Xml.XmlNodeList secrets = doc.SelectNodes("//GirisHesaplari/Hesap/Sifre");
            if (secrets != null)
                foreach (System.Xml.XmlNode n in secrets.Cast<System.Xml.XmlNode>().ToList())
                    if (n.ParentNode != null) n.ParentNode.RemoveChild(n);
            doc.Save(output);
        }

        /// <summary>
        /// İçe aktarmadan sonra: bu bilgisayardaki giriş şifreleri korunur (dosyada şifre yoktur). Aynı kullanıcı adının şifresi
        /// bu bilgisayardakinden alınır; yalnız burada olan hesaplar kalır; varsayılan hesap yoksa buradaki kullanılır.
        /// </summary>
        public static void KeepLoginAccounts(AppSettings target, AppSettings current)
        {
            if (target == null || current == null || current.LoginAccounts == null) return;
            if (target.LoginAccounts == null) target.LoginAccounts = new List<LoginAccount>();
            foreach (LoginAccount mine in current.LoginAccounts)
            {
                LoginAccount t = LoginAccountsLogic.Find(target.LoginAccounts, mine.UserName);
                if (t == null) target.LoginAccounts.Add(mine.Clone());
                else if (string.IsNullOrEmpty(t.ProtectedPassword)) t.ProtectedPassword = mine.ProtectedPassword;
            }
            if (LoginAccountsLogic.Find(target.LoginAccounts, target.DefaultLoginAccount) == null)
                target.DefaultLoginAccount = LoginAccountsLogic.Find(target.LoginAccounts, current.DefaultLoginAccount) != null
                    ? current.DefaultLoginAccount
                    : (target.LoginAccounts.Count > 0 ? target.LoginAccounts[0].UserName : null);
        }

        /// <summary>
        /// Dosyayı açıp denetler ve özetini döndürür. Uygun değilse anlaşılır bir nedenle hata fırlatır (hiçbir şeye
        /// dokunulmaz).
        /// </summary>
        public static PackageInfo Inspect(string zipPath)
        {
            string dir = Path.Combine(Path.GetTempPath(), AppInfo.DataFolder, "ice_aktarma_denetim_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                PackageInfo info = Extract(zipPath, dir);
                ReadContents(dir, info);
                return info;
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        /// <summary>Zip'i klasöre açar; yalnız aktarılabilir dosyalar ve bilgi dosyası kabul edilir.</summary>
        private static PackageInfo Extract(string zipPath, string dir)
        {
            var info = new PackageInfo();
            ZipArchive zip;
            try { zip = ZipFile.OpenRead(zipPath); }
            catch (Exception ex) { throw new InvalidDataException("dosya bir Vision ayar dosyası değil ya da bozuk (zip olarak açılamadı: " + ex.Message + ")"); }
            using (zip)
            {
                Directory.CreateDirectory(dir);
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    if (e.FullName.EndsWith("/")) continue;   // klasör girdisi
                    string name = e.FullName;
                    if (name.Contains("/") || name.Contains("\\") || name.Contains(".."))
                        throw new InvalidDataException("dosyada beklenmeyen klasör var (" + name + "); Vision'ın dışa aktardığı bir dosya değil");
                    if (string.Equals(name, ManifestName, StringComparison.OrdinalIgnoreCase))
                    {
                        using (var r = new StreamReader(e.Open(), Encoding.UTF8))
                        {
                            string line;
                            while ((line = r.ReadLine()) != null)
                            {
                                int eq = line.IndexOf('=');
                                if (eq <= 0) continue;
                                string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                                if (k == "Surum") info.ExportedVersion = v;
                                else if (k == "Tarih") info.ExportedAt = v;
                                else if (k == "Bilgisayar") info.ExportedOn = v;
                            }
                        }
                        continue;
                    }
                    if (!IsTransferable(name)) throw new InvalidDataException("dosyada beklenmeyen dosya var (" + name + "); Vision'ın dışa aktardığı bir dosya değil");
                    if (e.Length > 50L * 1024 * 1024) throw new InvalidDataException(name + " çok büyük");
                    e.ExtractToFile(Path.Combine(dir, name), true);
                    info.Files.Add(name);
                }
            }
            if (!info.Files.Any(f => IsSettingsFile(f)))
                throw new InvalidDataException("dosyada Vision ayarları yok (config.xml, kartlar.xml ya da boot-kayitlari.xml bulunamadı)");
            return info;
        }

        private static bool IsSettingsFile(string name)
        {
            return ConfigStore.AllPaths(Path.Combine("x", ConfigStore.FileName)).Any(p => string.Equals(Path.GetFileName(p), name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Açılmış klasördeki ayarları okur, sayar; okunamayan xml varsa hata.</summary>
        private static AppConfig ReadContents(string dir, PackageInfo info)
        {
            string from;
            bool failed;
            AppConfig cfg = ConfigStore.LoadSafe(Path.Combine(dir, ConfigStore.FileName), out from, out failed);
            if (failed) throw new InvalidDataException("dosyadaki ayarlar okunamadı (xml bozuk)");
            info.Groups = cfg.Groups.Count;
            info.Cards = cfg.Groups.Sum(g => g.Cards.Count);
            info.BootRecords = cfg.Groups.Sum(g => g.Cards.Sum(c => c.BootRecords != null ? c.BootRecords.Count : 0)) +
                               (cfg.UnattachedBootRecords != null ? cfg.UnattachedBootRecords.Sum(u => u.Records.Count) : 0);
            info.HasSettings = info.Files.Any(f => string.Equals(f, ConfigStore.FileName, StringComparison.OrdinalIgnoreCase));
            info.HistoryFiles = info.Files.Count(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase));
            return cfg;
        }

        /// <summary>İçe aktarmayı hazırlar: dosya hazırlık klasörüne açılır, kip yazılır. Uygulama yeni açılışta yapılır.</summary>
        public static void Stage(string zipPath, string dataDir, Mode mode)
        {
            string pending = Path.Combine(dataDir, PendingFolderName);
            if (Directory.Exists(pending)) Directory.Delete(pending, true);
            PackageInfo info = Extract(zipPath, pending);
            ReadContents(pending, info);   // bir kez daha denetlenir
            File.WriteAllText(Path.Combine(pending, ModeFileName), mode == Mode.Replace ? "degistir" : "birlestir", new UTF8Encoding(false));
        }

        /// <summary>Bekleyen içe aktarma var mı.</summary>
        public static bool HasPending(string dataDir)
        {
            return File.Exists(Path.Combine(dataDir, PendingFolderName, ModeFileName));
        }

        /// <summary>
        /// Vision açılırken, ayarlar okunmadan önce: bekleyen içe aktarma varsa uygular. Önce mevcut ayarlar
        /// <paramref name="backupDir"/> içine kendiliğinden dışa aktarılır. Sonucu (kullanıcıya gösterilecek kısa metin) ya da
        /// bekleyen yoksa null döndürür. Hata olursa mevcut ayarlara dokunulmamış olur ve hata metni döner.
        /// </summary>
        public static string ApplyPending(string configPath, string backupDir)
        {
            string dataDir = Path.GetDirectoryName(configPath);
            string pending = Path.Combine(dataDir, PendingFolderName);
            string modeFile = Path.Combine(pending, ModeFileName);
            if (!File.Exists(modeFile)) return null;
            try
            {
                Mode mode = File.ReadAllText(modeFile).Trim() == "degistir" ? Mode.Replace : Mode.Merge;
                string backup = null;
                if (TransferableFiles(dataDir).Count > 0)
                {
                    backup = BackupPath(backupDir, dataDir, DateTime.Now);
                    Export(dataDir, backup);
                }
                var info = new PackageInfo();
                info.Files.AddRange(Directory.GetFiles(pending).Select(Path.GetFileName).Where(IsTransferable));
                AppConfig incoming = ReadContents(pending, info);

                if (mode == Mode.Replace)
                {
                    string from0;
                    bool failed0;
                    AppConfig before = ConfigStore.LoadSafe(configPath, out from0, out failed0);
                    foreach (string f in TransferableFiles(dataDir)) File.Delete(f);
                    foreach (string f in info.Files) File.Copy(Path.Combine(pending, f), Path.Combine(dataDir, f), true);
                    // Eski biçimde (tek config.xml) gelen dosya bir sonraki okumada üç dosyaya taşınır
                    if (!failed0 && before.Settings != null && before.Settings.LoginAccounts != null && before.Settings.LoginAccounts.Count > 0)
                    {
                        // Giriş hesapları bu bilgisayarındır: dosyada şifre yoktur, buradakiler korunur (G65.7)
                        string from1;
                        bool failed1;
                        AppConfig after = ConfigStore.LoadSafe(configPath, out from1, out failed1);
                        if (!failed1)
                        {
                            KeepLoginAccounts(after.Settings, before.Settings);
                            ConfigStore.Save(after, configPath);
                        }
                    }
                }
                else
                {
                    string from;
                    bool failed;
                    AppConfig current = ConfigStore.LoadSafe(configPath, out from, out failed);
                    if (failed) throw new InvalidDataException("bu bilgisayardaki ayarlar okunamadı; birleştirme yapılmadı");
                    AppConfig merged = Merge(current, incoming, info.HasSettings);
                    ConfigStore.Save(merged, configPath);
                    foreach (string f in info.Files.Where(x => x.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)))
                        MergeHistoryFile(Path.Combine(pending, f), Path.Combine(dataDir, f));
                }
                Directory.Delete(pending, true);
                string msg = "Ayarlar içe aktarıldı (" + (mode == Mode.Replace ? "değiştirildi" : "birleştirildi") + "): " + info.Summary() + ".";
                if (backup != null) msg += " Önceki ayarlarınız: " + backup;
                ErrorText.LogDetail("ayar aktarma: " + msg, null);
                return msg;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("ayarlar içe aktarılamadı", ex);
                try { Directory.Delete(pending, true); } catch { }
                return "⚠ Ayarlar içe aktarılamadı: " + ErrorText.Describe(ex) + " Mevcut ayarlarınız değişmedi.";
            }
        }

        /// <summary>
        /// Birleştirme: dosyadaki gruplar / kartlar / boot kayıtları eklenir, mevcutlar korunur (aynı grup adı + port, aynı
        /// IP, aynı kayıt adı yinelenmez). Vision ayarları ve seri port ayarları dosyadakilerle güncellenir (uygulama turu ve
        /// sürüm notları işaretleri bu bilgisayarınki kalır).
        /// </summary>
        public static AppConfig Merge(AppConfig current, AppConfig incoming, bool takeSettings)
        {
            ConfigStore.MergeGroups(current.Groups, incoming.Groups);
            foreach (CardGroup g in current.Groups) g.LinkCards();
            if (incoming.UnattachedBootRecords != null && incoming.UnattachedBootRecords.Count > 0)
            {
                if (current.UnattachedBootRecords == null) current.UnattachedBootRecords = new List<CardBootRecords>();
                current.UnattachedBootRecords.AddRange(incoming.UnattachedBootRecords);
            }
            if (takeSettings && incoming.Settings != null)
            {
                AppSettings keep = current.Settings;
                KeepLoginAccounts(incoming.Settings, keep);
                incoming.Settings.TourVersionSeen = Math.Max(incoming.Settings.TourVersionSeen, keep.TourVersionSeen);
                incoming.Settings.LastSeenVersion = keep.LastSeenVersion;
                current.Settings = incoming.Settings;
                if (incoming.SerialPorts != null)
                    foreach (SerialPortProfile p in incoming.SerialPorts)
                    {
                        current.SerialPorts.RemoveAll(x => string.Equals(x.PortName, p.PortName, StringComparison.OrdinalIgnoreCase));
                        current.SerialPorts.Add(p);
                    }
            }
            return current;
        }

        /// <summary>
        /// Komut geçmişi birleştirme: dosyadaki satırlar önce, bu bilgisayarınkiler sonra (bunlar daha yeni sayılır). Okurken
        /// yinelenenler atılır ve sınır uygulanır (CommandHistoryStore / KeyedHistoryStore).
        /// </summary>
        public static void MergeHistoryFile(string incoming, string target)
        {
            var sb = new StringBuilder();
            foreach (string line in File.ReadAllLines(incoming, Encoding.UTF8)) if (line.Length > 0) sb.Append(line).Append("\r\n");
            if (File.Exists(target))
                foreach (string line in File.ReadAllLines(target, Encoding.UTF8)) if (line.Length > 0) sb.Append(line).Append("\r\n");
            string tmp = target + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(target)) File.Delete(target);
            File.Move(tmp, target);
        }

        /// <summary>İçe aktarmadan önceki kendiliğinden yedeğin yolu; klasöre yazılamazsa veri klasörü.</summary>
        public static string BackupPath(string preferredDir, string dataDir, DateTime now)
        {
            string name = "kullanici_ayarlari_ice_aktarmadan_once_" + now.ToString("yyyy-MM-dd_HH-mm-ss") + ".zip";
            if (!string.IsNullOrEmpty(preferredDir))
            {
                try
                {
                    string probe = Path.Combine(preferredDir, ".yazma_denemesi_" + Guid.NewGuid().ToString("N").Substring(0, 6));
                    File.WriteAllText(probe, "");
                    File.Delete(probe);
                    return Path.Combine(preferredDir, name);
                }
                catch { }
            }
            return Path.Combine(dataDir, name);
        }
    }
}
