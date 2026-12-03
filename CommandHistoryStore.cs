using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Vision
{
    /// <summary>
    /// Kullanıcının yazdığı tüm komutların kalıcı, ortak listesi. %APPDATA%\TelnetCards\KomutGecmisi.txt dosyasında
    /// (UTF-8, satır başına bir komut, eskiden yeniye) tutulur; config.xml ile aynı klasördedir, bu yüzden yeni bir
    /// Vision sürümü başka klasörden çalıştırılsa da geçmiş kaybolmaz. Liste ilk kullanımda dosyadan okunur,
    /// her değişiklikte (yeni komut, silme) hemen kaydedilir. Tüm kartlar ve genel komut çubuğu bu listeyi paylaşır.
    /// Yalnız arayüz iş parçacığından kullanılır.
    /// </summary>
    public static class CommandHistoryStore
    {
        public const string FileName = "KomutGecmisi.txt";

        /// <summary>Kart başına geçmiş (anahtar: kartın IP'si) — 1.11, G61.2.</summary>
        public static readonly KeyedHistoryStore PerCard = new KeyedHistoryStore("KartKomutGecmisi.txt", "kart komut geçmişi");

        private static List<string> _items;
        private static bool _saveErrorLogged;

        /// <summary>Kayıt dosyası (test için değiştirilebilir; ilk kullanımdan ÖNCE ayarlanmalı).</summary>
        public static string FilePath =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.DataFolder, FileName);

        /// <summary>Ortak liste (eskiden yeniye). İlk erişimde dosyadan yüklenir.</summary>
        public static List<string> SharedItems
        {
            get
            {
                if (_items == null) _items = Load(FilePath);
                return _items;
            }
        }

        /// <summary>Dosyadaki komutları okur (boş satırlar ve tekrarlar atlanır, en yeni kopya kalır). Dosya yoksa boş liste.</summary>
        public static List<string> Load(string path)
        {
            var list = new List<string>();
            try
            {
                if (!File.Exists(path)) return list;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                // Sondan başa: aynı komut birden çok kez yazılmışsa en yeni konumu kalır
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    string c = lines[i];
                    if (c.Length == 0 || !seen.Add(c)) continue;
                    list.Add(c);
                    if (list.Count >= CommandHistory.MaxItems) break;
                }
                list.Reverse();
            }
            catch (Exception ex)
            {
                // Okunamayan dosya: yedeklenir (üzerine yazılınca eski komutlar tamamen kaybolmasın), boş geçmişle devam edilir
                ErrorText.LogTechnical("komut geçmişi okuma " + path, ex);
                try { File.Copy(path, path + ".bozuk", true); } catch { }
            }
            return list;
        }

        /// <summary>Ortak listeyi dosyaya yazar (önce geçici dosyaya, sonra yerine). Hata uygulamayı durdurmaz.</summary>
        public static void Save()
        {
            if (_items == null) return;
            try
            {
                Write(FilePath, _items);
            }
            catch (Exception ex)
            {
                if (!_saveErrorLogged) ErrorText.LogTechnical("komut geçmişi kaydetme " + FilePath, ex);
                _saveErrorLogged = true;   // her komutta aynı hatayı tekrar tekrar yazma
            }
        }

        public static void Write(string path, IList<string> items)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            var sb = new StringBuilder();
            foreach (string c in items)
            {
                if (string.IsNullOrEmpty(c) || c.IndexOf('\n') >= 0 || c.IndexOf('\r') >= 0) continue;
                sb.Append(c).Append("\r\n");
            }
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
    /// <summary>
    /// Kaynak başına (kartın IP'si ya da seri port) kalıcı komut geçmişleri — 1.11 (G61.2). Ortak geçmişe ek olarak her
    /// kaynakta yazılan komutlar ayrıca tutulur; otomatik tamamlama ve ↑ / ↓ önce bunlara bakar (aynı komutun başka
    /// kartta yazılmış farklı sonu öne geçmesin). Dosya: UTF-8, satır başına "anahtar[TAB]komut", eskiden yeniye; kaynaklar
    /// en son kullanılandan sonra yazılır. Ortak geçmiş dosyası (KomutGecmisi.txt) değişmez: eski sürümler onu okumaya devam
    /// eder, bu dosya yoksa (ilk açılış) kaynak geçmişleri boş başlar. Yalnız arayüz iş parçacığından kullanılır.
    /// </summary>
    public sealed class KeyedHistoryStore
    {
        /// <summary>Kaynak başına en fazla komut; aşılınca en eski silinir.</summary>
        public const int MaxPerKey = 500;
        /// <summary>En fazla kaynak; aşılınca en uzun süredir kullanılmayanın geçmişi silinir (eski IP'ler birikmesin).</summary>
        public const int MaxKeys = 64;

        private readonly string _what;
        private Dictionary<string, List<string>> _lists;
        private List<string> _order;   // kaynaklar, en uzun süredir kullanılmayandan en son kullanılana
        private bool _saveErrorLogged;

        /// <summary>Kayıt dosyası (test için değiştirilebilir; ilk kullanımdan ÖNCE ayarlanmalı).</summary>
        public string FilePath { get; set; }

        public KeyedHistoryStore(string fileName, string what)
        {
            FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppInfo.DataFolder, fileName);
            _what = what;
        }

        private void EnsureLoaded()
        {
            if (_lists != null) return;
            _lists = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            _order = new List<string>();
            Load(FilePath, _lists, _order);
        }

        public static string NormalizeKey(string key)
        {
            return string.IsNullOrWhiteSpace(key) ? null : key.Trim();
        }

        /// <summary>Kaynağın geçmişi (eskiden yeniye; salt okunur). Anahtar boşsa ya da geçmiş yoksa boş liste.</summary>
        public IList<string> Items(string key)
        {
            EnsureLoaded();
            key = NormalizeKey(key);
            List<string> list;
            if (key == null || !_lists.TryGetValue(key, out list)) return new List<string>().AsReadOnly();
            return list.AsReadOnly();
        }

        /// <summary>Komutu kaynağın geçmişine ekler (varsa en yeniye taşınır) ve kaydeder.</summary>
        public void Add(string key, string command)
        {
            key = NormalizeKey(key);
            if (key == null || !IsStorable(command)) return;
            EnsureLoaded();
            List<string> list;
            if (!_lists.TryGetValue(key, out list)) { list = new List<string>(); _lists[key] = list; }
            bool wasNewest = list.Count > 0 && list[list.Count - 1] == command;
            bool keyNewest = _order.Count > 0 && string.Equals(_order[_order.Count - 1], key, StringComparison.OrdinalIgnoreCase);
            if (wasNewest && keyNewest) return;
            int existing = list.LastIndexOf(command);
            if (existing >= 0) list.RemoveAt(existing);
            list.Add(command);
            while (list.Count > MaxPerKey) list.RemoveAt(0);
            Touch(key);
            Save();
        }

        private void Touch(string key)
        {
            int i = _order.FindIndex(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) _order.RemoveAt(i);
            _order.Add(key);
            while (_order.Count > MaxKeys)
            {
                _lists.Remove(_order[0]);
                _order.RemoveAt(0);
            }
        }

        /// <summary>Komutu tüm kaynakların geçmişinden siler (geçmiş penceresinden silme). Silindiyse true.</summary>
        public bool RemoveEverywhere(string command)
        {
            if (command == null) return false;
            EnsureLoaded();
            bool any = false;
            foreach (List<string> list in _lists.Values)
                while (list.Remove(command)) any = true;
            if (any) Save();
            return any;
        }

        /// <summary>Tüm kaynakların geçmişini siler (geçmiş penceresinde "Tümünü sil").</summary>
        public void ClearAll()
        {
            EnsureLoaded();
            if (_lists.Count == 0) return;
            _lists.Clear();
            _order.Clear();
            Save();
        }

        private void Save()
        {
            try { Write(FilePath, _lists, _order); }
            catch (Exception ex)
            {
                if (!_saveErrorLogged) ErrorText.LogTechnical(_what + " kaydetme " + FilePath, ex);
                _saveErrorLogged = true;
            }
        }

        private static bool IsStorable(string command)
        {
            return !string.IsNullOrEmpty(command) && command.IndexOf('\n') < 0 && command.IndexOf('\r') < 0;
        }

        /// <summary>
        /// Dosyayı okur: boş / bozuk satırlar atlanır, aynı kaynakta tekrarlanan komutun en yeni kopyası kalır, sınırlar
        /// uygulanır. Dosya yoksa boş. Okunamayan dosya ".bozuk" olarak yedeklenir.
        /// </summary>
        public static void Load(string path, Dictionary<string, List<string>> lists, List<string> order)
        {
            try
            {
                if (!File.Exists(path)) return;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                var seen = new HashSet<string>(StringComparer.Ordinal);   // "anahtar\tkomut" (anahtar küçük harfle)
                var reversed = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                var keysNewestFirst = new List<string>();
                // Sondan başa: en yeni kopya ve kaynakların son kullanım sırası
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    string line = lines[i];
                    int tab = line.IndexOf('\t');
                    if (tab <= 0 || tab == line.Length - 1) continue;
                    string key = NormalizeKey(line.Substring(0, tab));
                    string cmd = line.Substring(tab + 1);
                    if (key == null || !seen.Add(key.ToLowerInvariant() + "\t" + cmd)) continue;
                    List<string> list;
                    if (!reversed.TryGetValue(key, out list))
                    {
                        if (reversed.Count >= MaxKeys) continue;
                        list = new List<string>();
                        reversed[key] = list;
                        keysNewestFirst.Add(key);
                    }
                    if (list.Count < MaxPerKey) list.Add(cmd);
                }
                for (int k = keysNewestFirst.Count - 1; k >= 0; k--)
                {
                    string key = keysNewestFirst[k];
                    List<string> list = reversed[key];
                    list.Reverse();
                    lists[key] = list;
                    order.Add(key);
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("kaynak komut geçmişi okuma " + path, ex);
                lists.Clear();
                order.Clear();
                try { File.Copy(path, path + ".bozuk", true); } catch { }
            }
        }

        /// <summary>
        /// Dosyaya yazar (önce geçici dosyaya, sonra yerine). Kaynaklar son kullanım sırasıyla: okununca sıra korunur
        /// (her kaynağın en yeni komutu dosyada o kaynağın son satırıdır).
        /// </summary>
        public static void Write(string path, Dictionary<string, List<string>> lists, IList<string> order)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            var sb = new StringBuilder();
            foreach (string key in order)
            {
                List<string> list;
                if (!lists.TryGetValue(key, out list)) continue;
                foreach (string c in list)
                {
                    if (!IsStorable(c)) continue;
                    sb.Append(key).Append('\t').Append(c).Append("\r\n");
                }
            }
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
