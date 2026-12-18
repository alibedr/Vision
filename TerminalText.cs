using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Vision
{
    /// <summary>
    /// Karttan gelen satır sonlarını tek bir '\n'e çevirir. Durumludur: paketlere bölünmüş
    /// satır sonlarını da doğru birleştirir.
    ///   \r\n, \n\r, \r\r\n  → tek satır sonu   (eskiden bazı varyantlar çift satır üretiyordu)
    ///   tek \r ya da tek \n → tek satır sonu
    ///   \r\0 (telnet CR-NUL) → tek satır sonu
    /// </summary>
    public sealed class LineNormalizer
    {
        // Az önce bir satır sonu yazıldıysa, onunla çift oluşturabilecek karakter ('\0' = yok)
        private char _partner;

        public string Process(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (c == '\0') continue;                       // telnet CR NUL dolgusu

                if (c == '\r' || c == '\n')
                {
                    if (c == _partner)
                    {
                        _partner = '\0';                       // çiftin ikinci yarısı: yut
                        continue;
                    }
                    if (c == '\r' && _partner == '\n')
                        continue;                              // \r\r\n içindeki fazladan \r: yut, \n'yi beklemeye devam

                    sb.Append('\n');
                    _partner = c == '\r' ? '\n' : '\r';
                    continue;
                }

                _partner = '\0';
                sb.Append(c);
            }
            return sb.ToString();
        }

        public void Reset()
        {
            _partner = '\0';
        }
    }

    /// <summary>
    /// Yerel eko açıkken, kartın aynı komutu / Enter'ı geri ekolamasından doğan tekrarları ayıklar.
    /// Cihaz Enter'ı "\r\n" olarak ekolar; yerel eko da satırı bitirdiği için eskiden araya boş satır giriyordu.
    /// Yalnızca gönderimden hemen sonra gelen ve beklenen ekoyla birebir eşleşen veri yutulur;
    /// cihaz cevabı asla kırpılmaz.
    /// </summary>
    public sealed class EchoFilter
    {
        private static readonly TimeSpan Window = TimeSpan.FromSeconds(2);

        private string _expectCommand;    // cihaz komut metnini de ekolarsa beklenen "cmd\n"
        private bool _expectNewline;      // cihaz yalnızca Enter'ı ekolarsa beklenen "\n"
        private DateTime _expiresUtc;

        /// <summary>Komut gönderildiğinde çağrılır (yerel eko satırı zaten ekrana yazılmıştır).</summary>
        public void Expect(string command, DateTime nowUtc)
        {
            _expectCommand = command.Length > 0 ? command + "\n" : null;
            _expectNewline = true;
            _expiresUtc = nowUtc + Window;
        }

        /// <summary>Gelen (normalize edilmiş) metinden beklenen ekoyu çıkarır.</summary>
        public string Filter(string text, DateTime nowUtc)
        {
            if (!_expectNewline || text.Length == 0) return text;
            if (nowUtc > _expiresUtc) { Clear(); return text; }

            // 1) Cihaz komutu ve Enter'ı birlikte ekoladı: "cmd\n..." → "..."
            if (_expectCommand != null && text.StartsWith(_expectCommand, StringComparison.Ordinal))
            {
                int echoLength = _expectCommand.Length;   // Clear() alanı sıfırlamadan önce al
                Clear();
                return text.Substring(echoLength);
            }
            // 2) Cihaz yalnızca Enter'ı ekoladı: "\n..." → "..."
            if (text[0] == '\n')
            {
                Clear();
                return text.Substring(1);
            }
            // 3) Eko yok: cihaz doğrudan cevap verdi; dokunma
            Clear();
            return text;
        }

        public void Clear()
        {
            _expectCommand = null;
            _expectNewline = false;
        }
    }

    /// <summary>
    /// Komut geçmişi. Yukarı ok daha eski komuta, aşağı ok daha yeniye gider;
    /// en yeninin de ötesine inince kullanıcının yazmakta olduğu metne (taslağa) döner.
    /// Aynı komut yinelenmez (en yeniye taşınır), boş komut saklanmaz.
    /// Tüm kartlar ve genel komut çubuğu AYNI kalıcı ortak listeyi paylaşır (CommandHistoryStore): uygulama kapanıp
    /// açılınca geçmiş ve otomatik tamamlama korunur. 1.11'den beri (G61.2) kartlar komutu ayrıca kendi geçmişine de
    /// yazar (IP'ye göre, CommandHistoryStore.PerCard); öneri, ↑ / ↓ ve arama önce o kartın komutlarını kullanır.
    /// Gezinme konumu (↑/↓) her nesnenin kendisinindir.
    /// </summary>
    public sealed class CommandHistory
    {
        /// <summary>Saklanacak en fazla komut; aşılınca en eski (en uzun süredir kullanılmayan) silinir.</summary>
        public const int MaxItems = 5000;

        private readonly List<string> _items;
        private readonly Action _changed;
        private readonly KeyedHistoryStore _perSource;
        private readonly Func<string> _sourceKey;
        private List<string> _nav;        // null: geçmişte gezinilmiyor; gezinirken başta alınan sıra (bu kaynak → ortak)
        private int _navPos;
        private string _draft = "";

        /// <summary>Ortak, kalıcı geçmiş (genel komut çubuğu: birden çok karta gönderdiği için kaynağı yok).</summary>
        public CommandHistory() : this(CommandHistoryStore.SharedItems, CommandHistoryStore.Save) { }

        /// <summary>
        /// Verilen ortak listeyi kullanan geçmiş; changed: liste değişince çağrılır (kaydetme). perSource / sourceKey
        /// verilirse (kart: IP, seri: port) komutlar o kaynağın geçmişine de yazılır; öneri, ↑ / ↓ ve arama önce o
        /// kaynağın komutlarını, sonra ortak geçmişi kullanır (1.11, G61.2).
        /// </summary>
        public CommandHistory(List<string> items, Action changed, KeyedHistoryStore perSource = null, Func<string> sourceKey = null)
        {
            _items = items ?? new List<string>();
            _changed = changed;
            _perSource = perSource;
            _sourceKey = sourceKey;
        }

        /// <summary>
        /// Kütüphane adayları (G61.3): verilirse otomatik tamamlama ve Tab, geçmişteki eşleşmelerden SONRA bunları da
        /// önerir. ↑ / ↓ ve geçmiş penceresi kütüphaneyi kullanmaz (orada yalnız yazılmış komutlar). null: kütüphane yok.
        /// </summary>
        public Func<IList<LibraryCompletion>> Library { get; set; }

        /// <summary>Bu kaynağın komutları (eskiden yeniye); kaynak yoksa boş.</summary>
        public IList<string> OwnItems
        {
            get
            {
                if (_perSource == null || _sourceKey == null) return new List<string>().AsReadOnly();
                return _perSource.Items(_sourceKey());
            }
        }

        /// <summary>Tüm komutlar, kullanılacak sırayla: önce bu kaynağınkiler, sonra ortak geçmiş; her grupta en yeni önce.</summary>
        public List<string> Ordered()
        {
            IList<string> own = OwnItems;
            var result = new List<string>(own.Count + _items.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = own.Count - 1; i >= 0; i--) if (seen.Add(own[i])) result.Add(own[i]);
            for (int i = _items.Count - 1; i >= 0; i--) if (seen.Add(_items[i])) result.Add(_items[i]);
            return result;
        }

        /// <summary>Komut sayısı (bu kaynak + ortak, tekrarsız).</summary>
        public int Count { get { return Ordered().Count; } }

        /// <summary>Bu kaynakta yazılmış komut sayısı.</summary>
        public int OwnCount { get { return OwnItems.Count; } }

        /// <summary>Ortak geçmiş, eskiden yeniye.</summary>
        public IList<string> Items { get { return _items.AsReadOnly(); } }

        /// <summary>
        /// Komutu geçmişe ekler (ortak geçmişe ve varsa bu kaynağınkine). Aynı komut daha önce varsa yinelenmez, en yeniye
        /// taşınır (↑ ve otomatik tamamlama en son kullanılanı önce bulur). Boş ya da çok satırlı komut saklanmaz.
        /// </summary>
        public void Add(string command)
        {
            if (!string.IsNullOrEmpty(command) && command.IndexOf('\n') < 0 && command.IndexOf('\r') < 0)
            {
                int existing = _items.LastIndexOf(command);
                if (existing != _items.Count - 1 || _items.Count == 0)
                {
                    if (existing >= 0) _items.RemoveAt(existing);
                    _items.Add(command);
                    while (_items.Count > MaxItems) _items.RemoveAt(0);
                    OnChanged();
                }
                if (_perSource != null && _sourceKey != null) _perSource.Add(_sourceKey(), command);
            }
            ResetNavigation();
        }

        /// <summary>Komutu geçmişten siler: ortak geçmişten ve TÜM kaynakların geçmişinden (yeniden önerilmesin). Silindiyse true.</summary>
        public bool Remove(string command)
        {
            if (command == null) return false;
            bool any = false;
            int i = _items.LastIndexOf(command);
            if (i >= 0) { _items.RemoveAt(i); any = true; }
            if (_perSource != null && _perSource.RemoveEverywhere(command)) any = true;
            if (!any) return false;
            ResetNavigation();
            if (i >= 0) OnChanged();
            return true;
        }

        /// <summary>Tüm geçmişi siler (ortak geçmiş ve tüm kaynakların geçmişi).</summary>
        public void Clear()
        {
            bool had = _items.Count > 0;
            if (_perSource != null) _perSource.ClearAll();
            ResetNavigation();
            if (!had) return;
            _items.Clear();
            OnChanged();
        }

        /// <summary>
        /// Geriye doğru arama (Ctrl+R): metni İÇEREN komutlar (büyük/küçük harf duyarsız), Ordered sırasıyla (önce bu
        /// kaynağınkiler, her grupta en yeni önce). Boş sorgu tüm geçmişi döndürür.
        /// </summary>
        public List<string> Search(string query)
        {
            string q = query ?? "";
            if (q.Length == 0) return Ordered();
            return Ordered().Where(c => c.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        private void OnChanged()
        {
            var h = _changed;
            if (h != null) h();
        }

        /// <summary>↑/↓ ile geçmişte geziniliyor mu?</summary>
        public bool IsNavigating { get { return _nav != null; } }

        /// <summary>
        /// Otomatik tamamlama adayları: yazılanla başlayan (büyük/küçük harf duyarsız), ondan uzun komutlar; önce bu
        /// kaynağınkiler, sonra ortak geçmiş (her grupta en son kullanılan önce), en sonda Komut Kütüphanesi (alfabetik,
        /// geçmiştekiler tekrarlanmaz). Tab bu sırayla dolaşır.
        /// </summary>
        public List<string> Candidates(string typed)
        {
            if (string.IsNullOrEmpty(typed)) return new List<string>();
            Func<string, bool> match = c => c.Length > typed.Length && c.StartsWith(typed, StringComparison.OrdinalIgnoreCase);
            List<string> result = Ordered().Where(match).ToList();
            IList<LibraryCompletion> lib = LibraryItems();
            if (lib.Count > 0)
            {
                var seen = new HashSet<string>(result, StringComparer.Ordinal);
                foreach (LibraryCompletion l in lib)
                    if (match(l.Text) && seen.Add(l.Text)) result.Add(l.Text);
            }
            return result;
        }

        private IList<LibraryCompletion> LibraryItems()
        {
            Func<IList<LibraryCompletion>> f = Library;
            IList<LibraryCompletion> lib = f != null ? f() : null;
            return lib ?? new List<LibraryCompletion>();
        }

        /// <summary>
        /// Aday kütüphaneden geliyorsa (geçmişte yoksa) soluk öneride yanında gösterilecek kısa açıklama; geçmişteki bir
        /// komutsa ya da açıklaması yoksa null. Açıklaması olmayan kütüphane adayı için boş metin döner.
        /// </summary>
        public string LibraryHint(string candidate)
        {
            if (string.IsNullOrEmpty(candidate)) return null;
            IList<LibraryCompletion> lib = LibraryItems();
            if (lib.Count == 0) return null;
            LibraryCompletion hit = lib.FirstOrDefault(l => l.Text == candidate);
            if (hit == null || Ordered().Contains(candidate)) return null;
            return hit.Hint ?? "";
        }

        /// <summary>Otomatik tamamlama önerisi: ilk aday (bu kaynağın en son kullanılanı, yoksa ortak geçmişinki). Yoksa null.</summary>
        public string Suggest(string typed)
        {
            return Candidates(typed).FirstOrDefault();
        }

        /// <summary>Daha eski komut (önce bu kaynağınkiler, sonra ortak geçmiş). Gidilecek yer yoksa null (metin değişmesin).</summary>
        public string Previous(string currentText)
        {
            if (_nav == null)
            {
                List<string> ordered = Ordered();
                if (ordered.Count == 0) return null;
                _nav = ordered;
                _navPos = 0;
                _draft = currentText ?? "";
                return _nav[0];
            }
            if (_navPos >= _nav.Count - 1) return null;
            _navPos++;
            return _nav[_navPos];
        }

        /// <summary>Daha yeni komut; en yeninin ötesinde taslak döner. Gezinilmiyorsa null.</summary>
        public string Next()
        {
            if (_nav == null) return null;
            _navPos--;
            if (_navPos < 0)
            {
                string draft = _draft;
                ResetNavigation();
                return draft;
            }
            return _nav[_navPos];
        }

        public void ResetNavigation()
        {
            _nav = null;
            _navPos = 0;
            _draft = "";
        }
    }
}

namespace Vision
{
    /// <summary>
    /// "↓ Yeni Satırlar (N)" göstergesinin durumu (arayüzden bağımsız, test edilebilir).
    /// Kural: kullanıcı aşağıda değilken gelen ilk satırda bir kez görünür, sonra yalnız sayaç artar.
    /// Yalnız KULLANICININ en alta inmesi (ya da göstergeye tıklaması) gizler ve sıfırlar; program metin
    /// eklerken oluşan geçici kaymalar (BeginAppend/EndAppend arası) dikkate alınmaz.
    /// </summary>
    public sealed class NewLinesIndicator
    {
        private bool _appending;
        private bool _shown;

        /// <summary>Gösterge görünür: eklenmiş yeni satırlar var ya da fareyle seçim sürerken bekletilen satırlar var.</summary>
        public bool Visible { get { return _shown || Held > 0; } }
        public int Count { get; private set; }

        /// <summary>
        /// Fareyle seçim sürerken ekrana eklenmeden bekletilen satır sayısı (G64.3). Göstergede sayaca eklenir; fare bırakılıp
        /// satırlar eklenince sahibi 0 yapar. Kullanıcının en alta inmesi bunu sıfırlamaz (satırlar henüz ekranda değil).
        /// </summary>
        public int Held { get; private set; }

        public void SetHeld(int lines) { Held = Math.Max(0, lines); }

        /// <summary>Gösterge metni (yalnız sayaç değişir; görünürlük her satırda yeniden kurulmaz).</summary>
        public string Text
        {
            get
            {
                int n = Count + Held;
                return "↓  Yeni Satırlar (" + (n > 999 ? "999+" : n.ToString()) + ")";
            }
        }

        public void BeginAppend() { _appending = true; }

        /// <summary>Ekleme bitti. userWasAtBottom: kullanıcı eklemeden ÖNCE en alttaydı (akışı izliyordu).</summary>
        public void EndAppend(int newLines, bool userWasAtBottom)
        {
            _appending = false;
            if (userWasAtBottom) { Reset(); return; }   // en alttaysa akış izlenir, gösterge yok
            if (newLines <= 0) return;
            Count += newLines;
            _shown = true;                              // zaten görünürse yalnız sayaç değişir
        }

        /// <summary>Kaydırma olayı. Program eklerken gelenler yok sayılır.</summary>
        public void OnScroll(bool atBottom)
        {
            if (_appending) return;
            if (_shown && atBottom) Reset();
        }

        /// <summary>Göstergeye tıklandı (çağıran en alta kaydırır).</summary>
        public void OnClick() { Reset(); }

        public void Reset()
        {
            _shown = false;
            Count = 0;
        }
    }
}

namespace Vision
{
    /// <summary>Terminal satır sınırı hesabı (arayüzden bağımsız, test edilebilir).</summary>
    public static class LineBudget
    {
        /// <summary>
        /// Metin kutusundaki satır durumu: lastLineIndex = son satırın sıfır tabanlı numarası,
        /// endsWithNewline = metin '\n' ile bitiyor (son satır boş). Silinmesi gereken en eski satır sayısını döndürür.
        /// </summary>
        public static int ExcessLines(int lastLineIndex, bool endsWithNewline, int limit)
        {
            int count = lastLineIndex + (endsWithNewline ? 0 : 1);
            return Math.Max(0, count - Math.Max(1, limit));
        }
    }
}
