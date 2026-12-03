using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Vision
{
    /// <summary>İsteğe bağlı: konsol istemden sonra ne kadar bekleyip cevap vereceğini belirler (arka bağlantı: hemen).</summary>
    public interface IBootConsoleTiming
    {
        int SettleMs { get; }
    }

    /// <summary>
    /// Boot ayarları için karta açılan, kullanıcının görmediği İKİNCİ telnet bağlantısı (G62). Kartın logları ilk telnet
    /// oturumuna (ekrandaki terminal) gittiği için bu bağlantıda bspBootChange / bootChange çıktısına log karışmaz;
    /// alanlar beklemeden okunup yazılabilir. Karar D1'in (kart başına tek bağlantı) bilinçli istisnasıdır: yalnız boot
    /// ayarları penceresi / boot ayarı kayıtları açıkken vardır, kapanınca "logout" ile kapatılır. Kartlarda girişte
    /// kullanıcı adı / parola sorulmaz (ana bağlantıyla aynı).
    /// </summary>
    public sealed class BackgroundBootConsole : IBootConsole, IBootConsoleTiming, IDisposable
    {
        /// <summary>Bağlanınca kartın karşılama metninin bitmesi için beklenen sessizlik.</summary>
        public const int BannerSettleMs = 250;
        public const int BannerMaxMs = 3000;
        /// <summary>İstem görülünce cevap vermeden önce beklenen süre (temiz bağlantı: değer istemle aynı parçada gelir).</summary>
        public const int FastSettleMs = 40;

        private readonly CardSession _session;
        private readonly TelnetClient _client = new TelnetClient();
        private readonly List<TerminalTap.Chunk> _chunks = new List<TerminalTap.Chunk>();
        private readonly object _lock = new object();
        private DateTime _lastDataUtc;
        private bool _disposed;

        private BackgroundBootConsole(CardSession session)
        {
            _session = session;
            _client.DataReceived += OnData;
        }

        public CardSession Session { get { return _session; } }
        public int SettleMs { get { return FastSettleMs; } }
        public bool Connected { get { return !_disposed && _client.IsConnected; } }

        private void OnData(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            lock (_lock)
            {
                _lastDataUtc = DateTime.UtcNow;
                _chunks.Add(new TerminalTap.Chunk { Text = text, Utc = _lastDataUtc });
                if (_chunks.Count > 5000) _chunks.RemoveRange(0, _chunks.Count - 5000);
            }
        }

        /// <summary>
        /// Karta ikinci bağlantıyı açar ve kartın karşılama metnini bekler. Açılamazsa anlaşılır bir mesajla hata fırlatır
        /// (ör. kart aynı anda tek bağlantıya izin veriyor).
        /// </summary>
        public static async Task<BackgroundBootConsole> OpenAsync(CardSession session)
        {
            if (session == null) throw new InvalidOperationException("Kart yok.");
            var c = new BackgroundBootConsole(session);
            int port = session.Card.Group != null ? session.Card.Group.Port : 23;
            try
            {
                await c._client.ConnectAsync(session.Card.Ip, port, 5000).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                c.Dispose();
                ErrorText.LogTechnical(session.Card.DisplayName + " boot ayarları: ikinci bağlantı açılamadı", ex);
                throw new InvalidOperationException("Karta boot ayarları için ikinci bağlantı açılamadı (" + ErrorText.Describe(ex) +
                                                    "). Kart aynı anda tek telnet bağlantısına izin veriyor olabilir.", ex);
            }
            // Karşılama metni ve kabuk istemi gelsin (kısa sessizlik), sonra temiz başlanır
            DateTime start = DateTime.UtcNow;
            while ((DateTime.UtcNow - start).TotalMilliseconds < BannerMaxMs)
            {
                await Task.Delay(50).ConfigureAwait(false);
                DateTime last;
                bool any;
                lock (c._lock) { last = c._lastDataUtc; any = c._chunks.Count > 0 || last != DateTime.MinValue; }
                if (any && (DateTime.UtcNow - last).TotalMilliseconds >= BannerSettleMs) break;
                if (!c._client.IsConnected) break;
            }
            if (!c._client.IsConnected)
            {
                string said = c.TakeText().Trim();
                c.Dispose();
                throw new InvalidOperationException("Kart ikinci bağlantıyı kapattı" + (said.Length > 0 ? ": " + Short(said) : ".") +
                                                    " Kart aynı anda tek telnet bağlantısına izin veriyor olabilir.");
            }
            c.TakeText();
            session.LogEvent(CardEventLog.Boot, "Boot ayarları için arka bağlantı açıldı.");
            return c;
        }

        private static string Short(string s) { s = s.Replace("\r", " ").Replace("\n", " "); return s.Length > 120 ? s.Substring(0, 120) + "…" : s; }

        private string TakeText()
        {
            List<TerminalTap.Chunk> l = Take();
            if (l == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (TerminalTap.Chunk ch in l) sb.Append(ch.Text);
            return sb.ToString();
        }

        public void Begin() { Take(); }   // önceki komutun artığı karışmasın
        public void End() { }

        private string Eol { get { return _session.LineEndingChars; } }

        public Task SendCommandAsync(string command) { return _client.SendAsync((command ?? "") + Eol); }
        public Task SendLineAsync(string text) { return _client.SendAsync((text ?? "") + Eol); }
        public Task SendQuitAsync() { return _client.SendAsync(BootChangeParser.QuitChar); }

        public List<TerminalTap.Chunk> Take()
        {
            lock (_lock)
            {
                if (_chunks.Count == 0) return null;
                var l = new List<TerminalTap.Chunk>(_chunks);
                _chunks.Clear();
                return l;
            }
        }

        /// <summary>"logout" gönderip bağlantıyı kapatır (kartta boşta oturum kalmasın). Birden çok kez çağrılabilir.</summary>
        public async Task CloseAsync()
        {
            if (_disposed) return;
            if (_client.IsConnected)
            {
                try
                {
                    await _client.SendAsync("logout" + Eol).ConfigureAwait(false);
                    await Task.Delay(250).ConfigureAwait(false);
                }
                catch { }
            }
            Dispose();
            try { _session.LogEvent(CardEventLog.Boot, "Boot ayarları arka bağlantısı kapatıldı."); } catch { }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Unshare();
            _client.DataReceived -= OnData;
            try { _client.Disconnect(); } catch { }
            _client.Dispose();
        }

        // ---------- Paylaşım ve meşguliyet ----------

        // Boot ayarları penceresinin açık tuttuğu bağlantılar: boot ayarı kayıtları aynı karta üçüncü bağlantı açmaz
        private static readonly Dictionary<CardSession, BackgroundBootConsole> Shared = new Dictionary<CardSession, BackgroundBootConsole>();

        /// <summary>Bu bağlantıda şu an bir boot komutu çalışıyor (okuma / yazma).</summary>
        public bool Busy { get; private set; }

        /// <summary>Pencere bağlantıyı açık tutarken kaydeder (kayıtlar penceresi de onu kullanır).</summary>
        public void Share() { lock (Shared) Shared[_session] = this; }

        public void Unshare() { lock (Shared) { BackgroundBootConsole c; if (Shared.TryGetValue(_session, out c) && c == this) Shared.Remove(_session); } }

        /// <summary>Kartta arka bağlantıdan bir boot komutu çalışıyor mu (pencere ya da kayıtlar)?</summary>
        public static bool IsBusy(CardSession session)
        {
            lock (Shared) lock (Running) return Running.Contains(session);
        }

        private static readonly HashSet<CardSession> Running = new HashSet<CardSession>();

        /// <summary>Bu bağlantıda bir iş yürütür; kartta aynı anda tek boot komutu çalışır.</summary>
        public async Task<T> UseAsync<T>(Func<IBootConsole, Task<T>> work)
        {
            lock (Running)
            {
                if (Running.Contains(_session)) throw new InvalidOperationException("Kartta başka bir boot ayarı işlemi sürüyor; bitince tekrar deneyin.");
                Running.Add(_session);
            }
            Busy = true;
            try { return await work(this).ConfigureAwait(false); }
            finally { Busy = false; lock (Running) Running.Remove(_session); }
        }

        /// <summary>
        /// Boot ayarı kayıtları için: kartın boot ayarları penceresi açıksa onun bağlantısı kullanılır; değilse arka
        /// bağlantı açılır, iş yapılır, bağlantı kapatılır.
        /// </summary>
        public static async Task<T> RunAsync<T>(CardSession session, Func<IBootConsole, Task<T>> work)
        {
            BackgroundBootConsole shared;
            lock (Shared) Shared.TryGetValue(session, out shared);
            if (shared != null && shared.Connected) return await shared.UseAsync(work).ConfigureAwait(false);
            BackgroundBootConsole c = await OpenAsync(session).ConfigureAwait(false);
            try { return await c.UseAsync(work).ConfigureAwait(false); }
            finally { await c.CloseAsync().ConfigureAwait(false); }
        }
    }
}
