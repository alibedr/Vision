using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Vision
{
    /// <summary>İsteğe bağlı: konsol istemden sonra ne kadar bekleyip cevap vereceğini belirler (arka bağlantı: hemen).</summary>
    public interface IBootConsoleTiming
    {
        int SettleMs { get; }
        /// <summary>Yeni veri gelene kadar (en fazla ms) bekler; veri gelir gelmez döner (yoklama gecikmesi olmasın).</summary>
        Task WaitForDataAsync(int ms);
    }

    /// <summary>
    /// Boot ayarları için karta açılan, kullanıcının görmediği İKİNCİ telnet bağlantısı (G62). Kartın logları ilk telnet
    /// oturumuna (ekrandaki terminal) gittiği için bu bağlantıda bspBootChange / bootChange çıktısına log karışmaz;
    /// alanlar beklemeden okunup yazılabilir. Karar D1'in (kart başına tek bağlantı) bilinçli istisnasıdır: yalnız boot
    /// ayarları penceresi / boot ayarı kayıtları açıkken vardır, kapanınca "logout" ile kapatılır. Kart girişte kullanıcı
    /// adı / şifre isterse ana bağlantıdaki hesapla girilir (G65.6).
    /// </summary>
    public sealed class BackgroundBootConsole : IBootConsole, IBootConsoleTiming, IDisposable
    {
        /// <summary>Bağlanınca kartın karşılama metninin bitmesi için beklenen sessizlik (kabuk istemi "->" görülürse beklenmez).</summary>
        public const int BannerSettleMs = 150;
        public const int BannerMaxMs = 3000;
        /// <summary>İstem görülünce cevap vermeden önce beklenen süre (temiz bağlantı: değer istemle aynı parçada gelir).</summary>
        public const int FastSettleMs = 10;

        private readonly CardSession _session;
        private readonly TelnetClient _client = new TelnetClient();
        private readonly List<TerminalTap.Chunk> _chunks = new List<TerminalTap.Chunk>();
        private readonly object _lock = new object();
        private DateTime _lastDataUtc;
        private string _lastText = "";
        private bool _disposed;
        private readonly SemaphoreSlim _signal = new SemaphoreSlim(0, 1);

        private BackgroundBootConsole(CardSession session)
        {
            _session = session;
            _client.DataReceived += OnData;
        }

        public CardSession Session { get { return _session; } }
        public int SettleMs { get { return FastSettleMs; } }
        public bool Connected { get { return !_disposed && !_broken && _client.IsConnected; } }

        private void OnData(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            lock (_lock)
            {
                _lastDataUtc = DateTime.UtcNow;
                _lastText = (_lastText + text);
                if (_lastText.Length > 64) _lastText = _lastText.Substring(_lastText.Length - 64);
                _chunks.Add(new TerminalTap.Chunk { Text = text, Utc = _lastDataUtc });
                if (_chunks.Count > 5000) _chunks.RemoveRange(0, _chunks.Count - 5000);
            }
            try { if (_signal.CurrentCount == 0) _signal.Release(); } catch { }
        }

        public async Task WaitForDataAsync(int ms)
        {
            try { await _signal.WaitAsync(ms).ConfigureAwait(false); } catch { }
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
                await c.WaitForDataAsync(50).ConfigureAwait(false);
                DateTime last;
                bool any;
                string tail;
                lock (c._lock) { last = c._lastDataUtc; any = c._chunks.Count > 0 || last != DateTime.MinValue; tail = c._lastText; }
                if (any && tail.TrimEnd().EndsWith("->") && tail.EndsWith(" ")) break;   // kabuk istemi geldi: hazır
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
            try
            {
                await c.LoginIfAskedAsync().ConfigureAwait(false);   // kart kullanıcı adı / şifre istiyorsa (G65.6)
            }
            catch
            {
                c.Dispose();
                throw;
            }
            c.TakeText();
            session.LogEvent(CardEventLog.Boot, "Boot ayarları için arka bağlantı açıldı.");
            return c;
        }

        /// <summary>Giriş adımı için bekleme süresi (istem / cevap).</summary>
        public const int LoginStepMs = 5000;

        /// <summary>Kartın son (bitmemiş) satırı.</summary>
        private string LastLine()
        {
            string t;
            lock (_lock) t = _lastText;
            t = t.Replace("\r", "");
            int nl = t.LastIndexOf('\n');
            return nl >= 0 ? t.Substring(nl + 1) : t;
        }

        /// <summary>Son satır bu istem olana kadar (en çok ms) bekler.</summary>
        private async Task<bool> WaitPromptAsync(string prompt, string other, int ms)
        {
            DateTime start = DateTime.UtcNow;
            while ((DateTime.UtcNow - start).TotalMilliseconds < ms && _client.IsConnected)
            {
                string line = LastLine();
                if (TelnetLogin.IsPrompt(line, prompt)) return true;
                if (other != null && TelnetLogin.IsPrompt(line, other)) return false;
                await WaitForDataAsync(50).ConfigureAwait(false);
            }
            return TelnetLogin.IsPrompt(LastLine(), prompt);
        }

        /// <summary>
        /// Kart bağlanınca kullanıcı adı istiyorsa ana bağlantıdaki hesapla girer. Hesap yoksa ya da giriş reddedilirse
        /// anlaşılır bir mesajla hata fırlatır (tek deneme). Şifre hiçbir yere yazılmaz.
        /// </summary>
        private async Task LoginIfAskedAsync()
        {
            string userPrompt = _session.LoginUserPromptText, passPrompt = _session.LoginPasswordPromptText;
            if (!TelnetLogin.IsPrompt(LastLine(), userPrompt)) return;   // kart giriş istemiyor
            LoginCandidate acc = _session.LoginForSecondConnection();
            if (acc == null) throw new InvalidOperationException("Kart ikinci bağlantıda kullanıcı adı / şifre istiyor; kayıtlı hesap yok (Kullanıcı Hesapları).");
            if (acc.Password == null)
                throw new InvalidOperationException("Kart ikinci bağlantıda kullanıcı adı / şifre istiyor; \"" + acc.UserName + "\" hesabının şifresi kayıtlı değil ya da bu bilgisayarda okunamadı.");
            Take();
            lock (_lock) _lastText = "";
            await SendLineAsync(acc.UserName).ConfigureAwait(false);
            if (!await WaitPromptAsync(passPrompt, userPrompt, LoginStepMs).ConfigureAwait(false))
                throw new InvalidOperationException("Boot ayarları için ikinci bağlantıda giriş yapılamadı (" + acc.UserName + "): şifre istemi gelmedi.");
            lock (_lock) _lastText = "";
            await SendLineAsync(acc.Password).ConfigureAwait(false);
            acc.Password = null;
            // İstem yeniden gelirse reddedildi; kabuk istemi ya da sessizlik gelirse girildi
            DateTime start = DateTime.UtcNow;
            DateTime quietFrom = DateTime.UtcNow;
            while ((DateTime.UtcNow - start).TotalMilliseconds < LoginStepMs && _client.IsConnected)
            {
                await WaitForDataAsync(50).ConfigureAwait(false);
                string tail;
                DateTime last;
                lock (_lock) { tail = _lastText; last = _lastDataUtc; }
                string line = LastLine();
                bool newLine = tail.IndexOf('\n') >= 0;
                if (newLine && (TelnetLogin.IsPrompt(line, userPrompt) || TelnetLogin.IsPrompt(line, passPrompt)))
                {
                    _session.LogEvent(CardEventLog.Login, "Boot ayarları bağlantısında giriş reddedildi (" + acc.UserName + ").");
                    throw new InvalidOperationException("Boot ayarları için ikinci bağlantıda giriş reddedildi (" + acc.UserName + ").");
                }
                if (newLine && tail.TrimEnd().EndsWith("->") && tail.EndsWith(" ")) break;
                if (last > quietFrom) quietFrom = last;
                if (newLine && (DateTime.UtcNow - quietFrom).TotalMilliseconds >= TelnetLogin.SuccessQuietMs) break;
            }
            if (!_client.IsConnected) throw new InvalidOperationException("Kart giriş sırasında ikinci bağlantıyı kapattı.");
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
            _client.DataReceived -= OnData;
            try { _client.Disconnect(); } catch { }
            _client.Dispose();
        }

        // ---------- Tek komut (Dosya Gezgini'nde cihaz denetimi, G62.5) ----------

        /// <summary>
        /// Bu bağlantıda bir kabuk komutu çalıştırır ve kabuk istemi ("-> ") gelene kadar çıktıyı toplar. Zaman aşımında
        /// null döner ve bağlantı bozuk sayılır (kart komutu hâlâ çalıştırıyor olabilir; bir sonraki alan yeni bağlantı açar).
        /// <see cref="UseAsync"/> içinden çağrılmalıdır.
        /// </summary>
        public async Task<ShellResponse> ExecAsync(string command, int timeoutMs)
        {
            Take();
            await SendCommandAsync(command).ConfigureAwait(false);
            var sb = new System.Text.StringBuilder();
            DateTime start = DateTime.UtcNow, last = start, end = start.AddMilliseconds(timeoutMs);
            DateTime? valueSeenAt = null;
            while (DateTime.UtcNow < end && Connected)
            {
                await WaitForDataAsync(50).ConfigureAwait(false);
                List<TerminalTap.Chunk> l = Take();
                DateTime now = DateTime.UtcNow;
                if (l != null && l.Count > 0) { foreach (TerminalTap.Chunk ch in l) sb.Append(ch.Text); last = now; }
                string text = sb.ToString();
                // Ana oturumdaki gibi (CardSession.ExecuteAsync): bitiş "value = …" satırı ya da kabuk hatasıdır. Yalnız
                // istem yetmez; bağlantı açılışından geç gelen bir "-> " cevabın sonu sanılıp dönüş değeri okunamıyordu.
                if (valueSeenAt == null && (ShellResponse.HasReturnValue(text) || ShellResponse.HasShellError(text))) valueSeenAt = now;
                if (valueSeenAt == null && ShellResponse.EndsAtPrompt(text) && (now - last).TotalMilliseconds >= 500) valueSeenAt = now;
                if (valueSeenAt != null && (ShellResponse.EndsAtPrompt(text) || (now - last).TotalMilliseconds >= 150 ||
                                            (now - valueSeenAt.Value).TotalMilliseconds >= 600))
                    return ShellResponse.Parse(command, text);
            }
            _broken = true;
            Dispose();   // kabuk komutta takılı kaldı: bu bağlantı bir daha kullanılmaz
            return null;
        }

        private bool _broken;

        // ---------- Paylaşım ve meşguliyet ----------

        // Kart başına tek arka bağlantı: Boot ayarları penceresi ve boot ayarı kayıtları aynı bağlantıyı kullanır; son
        // kullanan bırakınca kapatılır (kartta üçüncü oturum açılmaz, açık pencere varken yeniden bağlanılmaz).
        private sealed class Entry { public Task<BackgroundBootConsole> Opening; public int Refs; }
        private static readonly Dictionary<CardSession, Entry> Pool = new Dictionary<CardSession, Entry>();

        /// <summary>Kartın arka bağlantısını alır (açık değilse açar); işi bitince <see cref="Release"/> çağrılmalı.</summary>
        public static async Task<BackgroundBootConsole> AcquireAsync(CardSession session)
        {
            Task<BackgroundBootConsole> t = null;
            BackgroundBootConsole stale = null;
            lock (Pool)
            {
                Entry e;
                if (Pool.TryGetValue(session, out e))
                {
                    bool dead = e.Opening.IsCompleted && (e.Opening.Status != TaskStatus.RanToCompletion || !e.Opening.Result.Connected);
                    if (dead)
                    {
                        Pool.Remove(session);
                        if (e.Opening.Status == TaskStatus.RanToCompletion) stale = e.Opening.Result;
                    }
                    else { e.Refs++; t = e.Opening; }
                }
                if (t == null)
                {
                    e = new Entry { Opening = OpenAsync(session), Refs = 1 };
                    Pool[session] = e;
                    t = e.Opening;
                }
            }
            if (stale != null) stale.Dispose();
            try { return await t.ConfigureAwait(false); }
            catch
            {
                lock (Pool) { Entry e; if (Pool.TryGetValue(session, out e) && e.Opening == t) Pool.Remove(session); }
                throw;
            }
        }

        /// <summary>Bağlantıyı bırakır; son kullanan bırakınca (sürmekte olan iş bitince) logout ile kapatılır.</summary>
        public void Release()
        {
            bool close;
            lock (Pool)
            {
                Entry e;
                bool mine = Pool.TryGetValue(_session, out e) && e.Opening.Status == TaskStatus.RanToCompletion && e.Opening.Result == this;
                if (mine) { e.Refs--; close = e.Refs <= 0; if (close) Pool.Remove(_session); }
                else close = true;
            }
            if (close) { var t = CloseWhenIdleAsync(); }
        }

        private async Task CloseWhenIdleAsync()
        {
            for (int i = 0; i < 100 && Busy; i++) await Task.Delay(50).ConfigureAwait(false);
            await CloseAsync().ConfigureAwait(false);
        }

        /// <summary>Bu bağlantıda şu an bir boot komutu çalışıyor (okuma / yazma).</summary>
        public bool Busy { get; private set; }

        /// <summary>Kartta arka bağlantıdan bir boot komutu çalışıyor mu (pencere ya da kayıtlar)?</summary>
        public static bool IsBusy(CardSession session)
        {
            lock (Running) return Running.Contains(session);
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

        /// <summary>Kartın arka bağlantısında tek bir iş yapar (bağlantı başkası kullanmıyorsa sonra kapatılır).</summary>
        public static async Task<T> RunAsync<T>(CardSession session, Func<IBootConsole, Task<T>> work)
        {
            BackgroundBootConsole c = await AcquireAsync(session).ConfigureAwait(false);
            try { return await c.UseAsync(work).ConfigureAwait(false); }
            finally { c.Release(); }
        }
    }
}
