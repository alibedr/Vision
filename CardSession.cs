using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Vision
{
    /// <summary>
    /// Disconnected: kullanıcı bağlamadı / kesti.  Connecting: kullanıcı bağlanıyor.  Connected: bağlı ve sağlıklı.
    /// Error: bağlanılamadı (ya da otomatik yeniden bağlanma kapalıyken koptu).
    /// Recovering: bağlıyken koptu; izleyici, kart ulaşılabilir olunca kendiliğinden yeniden bağlar.
    /// Rebooting: karta reboot gönderildikten sonra beklenen kopma (G52); kırmızı uyarı yok, kart açılınca yeniden bağlanır.
    /// </summary>
    public enum CardState { Disconnected, Connecting, Connected, Error, Recovering, Rebooting }

    /// <summary>
    /// Bir kartın bağlantısı + gelen veri geçmişi. Görünümden (CardView) bağımsızdır:
    /// kart görünümü kapatılsa da bağlantı ve veri akışı sürer; tekrar açınca geçmiş geri gelir.
    /// Haberleşmenin kendisi değiştirilmeden TelnetClient üzerinden yapılır.
    /// </summary>
    public sealed class CardSession : IDisposable, ITransferHost
    {
        // Satır sınırına ek güvenlik: satır sonu içermeyen çok uzun akışlarda bellek sınırı
        private const int MaxHistoryChars = 4000000;
        private int _historyLines;   // _history içindeki '\n' sayısı

        private static readonly Regex Ansi =
            new Regex(@"\x1B\[[0-9;?]*[ -/]*[@-~]|\x1B[@-Z\\-_]", RegexOptions.Compiled);

        private readonly TelnetClient _client = new TelnetClient();
        private readonly AppSettings _settings;
        private readonly object _lock = new object();
        private readonly StringBuilder _history = new StringBuilder();
        private readonly StringBuilder _viewPending = new StringBuilder();
        private int _viewPendingLines;   // _viewPending içindeki '\n' sayısı (G64.3)
        private bool _viewAttached;
        private bool _atLineStart = true;
        private StreamWriter _log;
        private CardState _state = CardState.Disconnected;
        private int _connectGeneration;   // bağlanırken "Kes" denirse geç gelen bağlantıyı iptal etmek için
        private volatile bool _disposed;
        private int _recoverBusy;         // aynı kart için çakışan yeniden bağlanma denemesi olmasın (0/1)
        private int _recoverFailures;
        private DateTime _nextRecoverUtc;
        // Kesinti dönemi (G52): ilk kopmadan bağlantı kalıcı olarak geri gelene kadar tek olay. Yeniden bağlanıp birkaç saniye
        // içinde tekrar kopan (tutmayan) bağlantılar sessizdir; kalıcı bağlantıda toplam süre bir kez yazılır.
        private DateTime? _stablePendingSinceUtc;   // yeniden bağlandı, henüz kalıcı sayılmadı
        private int _flaps;                         // bu kesintide tutmayan yeniden bağlanma sayısı
        private bool _outageIsReboot;               // bu kesinti planlı bir yeniden başlatma
        private bool _ownRebootRetry;               // bu kesintiyi kendi reboot'umuz başlattı: sık dene (G53)
        private DateTime? _plannedRebootUtc;        // karta en son reboot benzeri komutun gönderildiği an
        private string _plannedRebootCommand;
        private readonly LineNormalizer _normalizer = new LineNormalizer();
        private readonly EchoFilter _echoFilter = new EchoFilter();
        private readonly TelnetLogin _login = new TelnetLogin();
        /// <summary>Kullanıcının bu kart için seçtiği hesap (null: varsayılan hesap).</summary>
        private string _loginAccount;
        /// <summary>Bu kartta reddedilen hesap ve şifresinin saklanan hâli: şifre değişmedikçe kendiliğinden denenmez.</summary>
        private string _rejectedUser, _rejectedSecret;
        private DateTime? _connectedSinceUtc;
        private readonly CommandHistory _commandHistory;
        private readonly ResponseSplitter _responses = new ResponseSplitter();   // dönüş değerleri (kilit içinde kullanılır)

        // Komutlar (terminal + dosya gezgini) bu kapıdan sırayla geçer: bir yakalama sürerken terminal
        // komutu beklemeye alınır, böylece iki komutun cevabı birbirine karışmaz.
        private readonly SemaphoreSlim _commandGate = new SemaphoreSlim(1, 1);
        private Capture _capture;
        private readonly List<TerminalTap> _taps = new List<TerminalTap>();   // gelen verinin kopyası (ör. boot ayarları penceresi)

        private sealed class Capture
        {
            public readonly StringBuilder Buffer = new StringBuilder();
            public DateTime LastDataUtc;
        }

        public CardSession(CardConfig card, AppSettings settings)
        {
            Card = card;
            _settings = settings;
            // Ortak geçmiş + bu kartın geçmişi (IP'ye göre; IP sonradan değişirse yeni IP'nin geçmişi kullanılır) — G61.2
            _commandHistory = new CommandHistory(CommandHistoryStore.SharedItems, CommandHistoryStore.Save,
                                                 CommandHistoryStore.PerCard, () => Card.Ip);
            _commandHistory.Library = LibraryCompletions.All;   // geçmişte yoksa Komut Kütüphanesi'nden (G61.3)
            _client.DataReceived += OnData;
            _client.Disconnected += OnClientDisconnected;
            Sentinel.Changed += OnSentinelChanged;
        }

        /// <summary>Kartın olay günlüğüne (logs\\olaylar) kayıt ekler (G49).</summary>
        public void LogEvent(string category, string message)
        {
            CardEventLog.Write(Card, category, message);
        }

        private void OnSentinelChanged(SentinelStatus before, SentinelStatus after, string message)
        {
            if (message != null) LogEvent(CardEventLog.Sentinel, message);
            else if (after == SentinelStatus.Running) LogEvent(CardEventLog.Sentinel, "Sentinel çalışıyor (port " + SentinelTracker.Port + " açık).");
            else if (after == SentinelStatus.Stopped && before != SentinelStatus.Starting) LogEvent(CardEventLog.Sentinel, "Sentinel durdu.");
        }

        public CardConfig Card { get; private set; }

        /// <summary>
        /// Bu kartın FTP bilgisi (karttan version komutuyla alınır; yalnız bellekte). Başka kartla paylaşılmaz.
        /// Bağlantı kopunca / kesilince silinir: yeniden bağlanınca karttan tekrar alınır (kart değişmiş olabilir).
        /// </summary>
        public CardFtpCredentials Ftp
        {
            get { lock (_lock) return _ftp; }
            set { lock (_lock) _ftp = value; }
        }
        private CardFtpCredentials _ftp;

        /// <summary>Bu kartın yüklemeleri sırasında FTP sunucusunda bırakılan kopyalar ("FTP kopyalarını sil" düğmesi).</summary>
        public FtpCopyTracker FtpCopies { get; } = new FtpCopyTracker();

        /// <summary>Kartın içindeki Sentinel web sunucusunun durumu (port 8080 denemesiyle izlenir).</summary>
        public SentinelTracker Sentinel { get; } = new SentinelTracker();
        public string LastError { get; private set; }

        /// <summary>Kullanıcı ekranında kırmızı gösterilecek uyarı satırlarının ön eki.</summary>
        public const string AlertPrefix = "!!! ";

        /// <summary>
        /// Bağlıyken bağlantı beklenmedik şekilde koptuysa kopma anı (UTC). Kullanıcı "Kes" dediyse,
        /// ya da hiç bağlanılamadıysa null. Yeniden bağlanınca temizlenir.
        /// </summary>
        public DateTime? DroppedAtUtc
        {
            get { lock (_lock) return _droppedAtUtc; }
        }
        private DateTime? _droppedAtUtc;

        /// <summary>
        /// Komut geçmişi: liste tüm kartlar ve genel komut çubuğuyla ortak ve kalıcıdır (CommandHistoryStore);
        /// ↑/↓ gezinme konumu bu karta aittir.
        /// </summary>
        public CommandHistory CommandHistory { get { return _commandHistory; } }

        /// <summary>
        /// Bu kartın terminal ekranındaki renklendirme kuralları (sağ tık → Renklendir). Kart penceresi kapatılıp yeniden
        /// açılsa da korunur; yalnız bu kartı etkiler. Arayüz iş parçacığından kullanılır.
        /// </summary>
        public HighlightRules Highlights { get { return _highlights; } }
        private readonly HighlightRules _highlights = new HighlightRules();

        /// <summary>Komut / dönüş değeri listesinin sürümü (değişince artar).</summary>
        public int ResponsesVersion { get { lock (_lock) return _responses.Version; } }

        /// <summary>Bu kartın komutları ve dönüş değerleri (eskiden yeniye, kopya).</summary>
        public List<CommandResponse> GetResponses()
        {
            lock (_lock) return _responses.Snapshot();
        }

        public void ClearResponses()
        {
            lock (_lock) _responses.ClearLog();
        }

        /// <summary>
        /// Bağlantının kurulduğu an (UTC). Bağlı değilken null. Görünümün açılış zamanından bağımsızdır;
        /// bağlantı kopunca sıfırlanır, yeniden bağlanınca baştan başlar.
        /// </summary>
        public DateTime? ConnectedSinceUtc
        {
            get { lock (_lock) return _connectedSinceUtc; }
        }

        /// <summary>Bağlı ise bağlantı süresi, değilse null.</summary>
        public TimeSpan? ConnectedDuration(DateTime nowUtc)
        {
            DateTime? since = ConnectedSinceUtc;
            if (since == null) return null;
            TimeSpan d = nowUtc - since.Value;
            return d < TimeSpan.Zero ? TimeSpan.Zero : d;
        }

        /// <summary>Süreyi SS:DD:ss biçiminde verir (24 saati aşınca saat büyümeye devam eder).</summary>
        public static string FormatDuration(TimeSpan d)
        {
            return string.Format("{0:00}:{1:00}:{2:00}", (long)d.TotalHours, d.Minutes, d.Seconds);
        }

        /// <summary>Son veri alma / gönderme zamanı (aktivite göstergeleri için).</summary>
        public DateTime LastRxUtc { get; private set; }
        public DateTime LastTxUtc { get; private set; }

        public CardState State
        {
            get { lock (_lock) return _state; }
        }

        private void ResetResponses(string note)
        {
            string late;
            lock (_lock) late = _responses.Reset(note, DateTime.UtcNow);
            if (late != null) Append(late);
        }

        /// <summary>Ayar kapatılınca: açık komutlar kapanır, bekletilen metin terminale verilir.</summary>
        public void SetResponseSeparation(bool on)
        {
            if (!on) ResetResponses("ayırma kapatıldı");
        }

        /// <summary>Durum değişince tetiklenir. Arka plan iş parçacığından gelebilir.</summary>
        public event Action<CardSession> StateChanged;

        private void SetState(CardState s, string error)
        {
            lock (_lock)
            {
                if (_state == s && error == null) return;
                _state = s;
                if (error != null) LastError = error;
                if (s != CardState.Connected) _ftp = null;   // FTP bilgisi bağlantıya aittir
                if (s != CardState.Connected && s != CardState.Connecting) _login.Stop();   // giriş bağlantıya aittir
            }
            var h = StateChanged;
            if (h != null) h(this);
        }

        // ---------- Bağlantı ----------

        public async Task ConnectAsync()
        {
            if (State == CardState.Connecting || State == CardState.Connected) return;

            string ip = Card.Ip;
            int port = Card.Group != null ? Card.Group.Port : 23;
            int gen;
            lock (_lock)
            {
                gen = ++_connectGeneration;
                _connectedSinceUtc = null;
                ResetOutage();
                _normalizer.Reset();
                _echoFilter.Clear();
                _login.Reset(DateTime.UtcNow);
            }
            ResetResponses("yeni bağlantı");
            SetState(CardState.Connecting, null);
            AppendSystem("Bağlanılıyor: " + ip + ":" + port + " ...");
            try
            {
                _client.KeepAlive = Monitor.ToKeepAlive();   // sağlık yoklaması mevcut sokette çalışır
                await _client.ConnectAsync(ip, port, Math.Max(1000, _settings.ConnectTimeoutMs)).ConfigureAwait(false);
                bool cancelled;
                lock (_lock) cancelled = gen != _connectGeneration;
                if (cancelled) { _client.Disconnect(); return; }
                AppendSystem("Bağlandı.");
                LogEvent(CardEventLog.Connection, "Bağlandı (" + ip + ":" + port + ").");
                lock (_lock) _connectedSinceUtc = DateTime.UtcNow;   // süre gerçek bağlantı anından başlar
                SetState(CardState.Connected, null);
                RunTransferCleanupSoon();
            }
            catch (Exception ex)
            {
                bool cancelled;
                lock (_lock) cancelled = gen != _connectGeneration;
                if (cancelled) return;
                string tr = ErrorText.Describe(ex);          // kullanıcıya Türkçe
                ErrorText.LogTechnical(Card.DisplayName + " bağlanma", ex);   // teknik ayrıntı log'a
                AppendSystem("Bağlanılamadı: " + tr);
                LogEvent(CardEventLog.Connection, "Bağlanılamadı: " + tr);
                SetState(CardState.Error, tr);
            }
        }

        public void Disconnect()
        {
            if (State == CardState.Disconnected) return;
            string outage = null;
            lock (_lock)
            {
                _connectGeneration++;
                _connectedSinceUtc = null;
                if (_droppedAtUtc.HasValue && !_stablePendingSinceUtc.HasValue)
                    outage = FormatDuration(DateTime.UtcNow - _droppedAtUtc.Value);
                ResetOutage();
            }
            _client.Disconnect();
            ResetResponses("bağlantı kesildi");
            AppendSystem("Bağlantı kapatıldı.");
            LogEvent(CardEventLog.Connection, "Bağlantı kullanıcı tarafından kesildi" + (outage != null ? " (kesinti " + outage + " sürüyordu)." : "."));
            SetState(CardState.Disconnected, null);
        }

        private ConnectionMonitorOptions Monitor
        {
            get { return _settings.Monitor ?? (_settings.Monitor = new ConnectionMonitorOptions()); }
        }

        // ---------- Planlı yeniden başlatma (G52) ----------

        private static readonly Regex RebootCommand = new Regex(
            @"^\s*(?:reboot(?:\s+\d+|\s*\(\s*\d*\s*\))?|FPGAGiveBoardReset(?:\s*\(\s*\))?)\s*;?\s*$", RegexOptions.Compiled);

        /// <summary>Kartı yeniden başlatan komut mu (reboot, reboot 2, reboot(2), FPGAGiveBoardReset)?</summary>
        public static bool IsRebootCommand(string cmd)
        {
            return cmd != null && RebootCommand.IsMatch(cmd);
        }

        // ---------- Yeniden bağlanma aralıkları (G53) ----------
        // Kartlara birden çok kişi bağlanabilir ama kartın logları kart açıldıktan sonra İLK bağlanan oturuma gider.
        // Reboot'u atanın Vision'ı sık dener, diğerleri önce bekler: kart açılınca loglar reboot'u atana gelir.
        // Süre sınırı yok: kart gelene kadar denenir (olay günlüğüne toplam kesinti süresi yazılır). Değerler bilerek
        // ayar dosyasında değil; testler kısaltabilsin diye static.

        /// <summary>Kendi gönderdiğimiz reboot'tan sonra deneme aralığı.</summary>
        internal static int OwnRebootRetryMs = 2000;
        /// <summary>Habersiz kopmada ilk denemeden önceki bekleme.</summary>
        internal static int UnplannedFirstDelayMs = 30000;
        /// <summary>Habersiz kopmada sonraki denemelerin aralığı.</summary>
        internal static int UnplannedRetryMs = 15000;

        /// <summary>Kesinti bilgisini sıfırlar (kilit içinde çağrılır).</summary>
        private void ResetOutage()
        {
            _ownRebootRetry = false;
            _droppedAtUtc = null;
            _stablePendingSinceUtc = null;
            _flaps = 0;
            _outageIsReboot = false;
        }

        /// <summary>Reboot'tan sonra kartın açılması için beklenen süre ("3 dk"); aşılırsa kırmızı uyarı (G52).</summary>
        public string RebootReturnText
        {
            get
            {
                int ms = Monitor.RebootReturnMs;
                return ms >= 60000 && ms % 60000 == 0 ? (ms / 60000) + " dk" : (int)Math.Round(ms / 1000.0) + " sn";
            }
        }

        /// <summary>Kesinti dönemi sürüyor mu (ilk kopmadan kalıcı yeniden bağlantıya kadar)?</summary>
        public bool InOutage { get { lock (_lock) return _droppedAtUtc.HasValue; } }

        /// <summary>Planlı yeniden başlatmada reboot'un gönderildiği an (Rebooting durumunda gösterilir).</summary>
        public DateTime? PlannedRebootUtc { get { lock (_lock) return _outageIsReboot ? _plannedRebootUtc : null; } }
        public string PlannedRebootCommand { get { lock (_lock) return _plannedRebootCommand; } }

        private void OnClientDisconnected(string reason)
        {
            // TelnetClient bu olayı yalnızca KURULU bir bağlantı beklenmedik şekilde kopunca tetikler:
            // kart kapattı (FIN), sıfırladı (RST) ya da sağlık yoklamaları (keepalive) art arda cevapsız kaldı.
            if (_disposed) return;
            DateTime now = DateTime.UtcNow;
            ConnectionMonitorOptions o = Monitor;
            bool auto = o.AutoReconnect;
            bool flap, reboot;
            string rebootCmd;
            DateTime rebootAt;
            lock (_lock)
            {
                // Yeniden bağlanıp kalıcı sayılmadan tekrar koptu: aynı kesintinin devamı (sessiz)
                flap = _stablePendingSinceUtc.HasValue && _droppedAtUtc.HasValue;
                _stablePendingSinceUtc = null;
                _connectedSinceUtc = null;
                if (flap) _flaps++;
                else
                {
                    _droppedAtUtc = now;
                    _flaps = 0;
                    _outageIsReboot = _plannedRebootUtc.HasValue && (now - _plannedRebootUtc.Value).TotalMilliseconds <= o.RebootDropWindowMs;
                }
                reboot = _outageIsReboot;
                rebootCmd = _plannedRebootCommand ?? "reboot";
                rebootAt = _plannedRebootUtc ?? now;
                if (!flap) _ownRebootRetry = _outageIsReboot;
                _recoverFailures = 0;
                // Yeniden bağlanma sırası (G53): reboot'u bu Vision attıysa hemen ve sık dener (kart açılınca loglar ona
                // gelsin); habersiz kopmada önce bekler (reboot'u atan başkasıysa önce o bağlansın), sonra seyrek dener.
                _nextRecoverUtc = now + TimeSpan.FromMilliseconds(_ownRebootRetry ? OwnRebootRetryMs
                                                                  : flap ? UnplannedRetryMs : UnplannedFirstDelayMs);
            }
            ResetResponses("bağlantı koptu");
            Exception cause = _client.LastError;
            string tr = ErrorText.DescribeDrop(cause);
            if (cause != null && !flap) ErrorText.LogTechnical(Card.DisplayName + " bağlantı koptu", cause);

            if (flap)
            {
                // Yazı ve günlük yok: kalıcı bağlantı gelince toplam süre bir kez yazılır
                SetState(reboot ? CardState.Rebooting : auto ? CardState.Recovering : CardState.Error, reboot ? null : tr);
                return;
            }
            if (reboot)
            {
                // Bizim gönderdiğimiz reboot: kırmızı uyarı yok (G52). Durum ancak bağlantı GERÇEKTEN kopunca değişir (1.14.1:
                // komut geçersiz olabilir ya da kart reboot'tan önce bilgi basabilir). Kopma ânı ve ne kadar bekleneceği yazılır.
                AppendSystem("Kart yeniden başlatılıyor (\"" + rebootCmd + "\", " + rebootAt.ToLocalTime().ToString("HH:mm:ss") +
                             ") — bağlantı koptu (" + now.ToLocalTime().ToString("HH:mm:ss") + "); kart açılınca bağlantı otomatik kurulacak, " +
                             RebootReturnText + " içinde açılmazsa uyarı verilecek.");
                LogEvent(CardEventLog.Reboot, "Kart yeniden başlıyor (\"" + rebootCmd + "\" gönderildikten sonra); bağlantı beklenen şekilde koptu.");
                SetState(CardState.Rebooting, null);
                return;
            }

            // Uyarı her kesintide YALNIZ BİR KEZ yazılır; yeniden bağlanma denemeleri ve tutmayan bağlantılar sessizdir
            AppendLine(AlertPrefix + "BAĞLANTI KESİLDİ (" + now.ToLocalTime().ToString("HH:mm:ss") + "): " + tr);
            if (auto) AppendSystem("Kart yeniden ulaşılabilir olduğunda bağlantı otomatik olarak kurulacak.");
            LogEvent(CardEventLog.Connection, "Bağlantı koptu: " + tr);
            SetState(auto ? CardState.Recovering : CardState.Error, tr);
        }

        /// <summary>Yeniden kurulan bağlantı yeterince sürdüyse kesintiyi kapatır: toplam süre bir kez yazılır (G52).</summary>
        private void CheckStable(DateTime nowUtc)
        {
            DateTime since, dropped, rebootAt;
            int flaps;
            bool reboot;
            string cmd;
            lock (_lock)
            {
                if (!_stablePendingSinceUtc.HasValue || _state != CardState.Connected) return;
                if ((nowUtc - _stablePendingSinceUtc.Value).TotalMilliseconds < Monitor.StableAfterMs) return;
                since = _stablePendingSinceUtc.Value;
                dropped = _droppedAtUtc ?? since;
                rebootAt = _plannedRebootUtc ?? dropped;
                flaps = _flaps;
                reboot = _outageIsReboot;
                cmd = _plannedRebootCommand ?? "reboot";
                _stablePendingSinceUtc = null;
                _droppedAtUtc = null;
                _flaps = 0;
                _outageIsReboot = false;
                if (reboot) { _plannedRebootUtc = null; _plannedRebootCommand = null; }
            }
            string at = since.ToLocalTime().ToString("HH:mm:ss");
            string flapNote = flaps > 0 ? " (arada " + flaps + " kez bağlanıp hemen koptu)" : "";
            if (reboot)
            {
                string total = FormatDuration(since - rebootAt);
                AppendSystem("Kart yeniden başladı, bağlantı kuruldu (" + at + ") — \"" + cmd + "\"dan bu yana " + total + flapNote + ".");
                LogEvent(CardEventLog.Reboot, "Kart yeniden başladı ve bağlantı kuruldu — \"" + cmd + "\"dan bu yana " + total + flapNote + ".");
            }
            else
            {
                string total = FormatDuration(since - dropped);
                AppendSystem("Bağlantı yeniden kuruldu (" + at + ") — kesinti süresi " + total + flapNote + ".");
                LogEvent(CardEventLog.Connection, "Bağlantı yeniden kuruldu — kesinti süresi " + total + flapNote + ".");
            }
            RunTransferCleanupSoon();
        }

        /// <summary>Planlı yeniden başlatmadan sonra kart süresinde açılmadıysa kırmızı uyarıya geçilir (G52).</summary>
        private void CheckRebootOverdue(DateTime nowUtc)
        {
            DateTime? at;
            string cmd;
            lock (_lock)
            {
                if (_state != CardState.Rebooting || !_outageIsReboot) return;
                at = _plannedRebootUtc ?? _droppedAtUtc;
                if (!at.HasValue || (nowUtc - at.Value).TotalMilliseconds < Monitor.RebootReturnMs) return;
                _outageIsReboot = false;
                cmd = _plannedRebootCommand ?? "reboot";
            }
            int min = (int)Math.Round(Monitor.RebootReturnMs / 60000.0);
            string tr = "kart \"" + cmd + "\"dan sonra " + min + " dk içinde açılmadı";
            AppendLine(AlertPrefix + "BAĞLANTI KURULAMADI (" + nowUtc.ToLocalTime().ToString("HH:mm:ss") + "): " + tr);
            AppendSystem("Kart ulaşılabilir olduğunda bağlantı otomatik olarak kurulacak.");
            LogEvent(CardEventLog.Connection, "Bağlantı koptu: " + tr + ".");
            SetState(CardState.Recovering, tr);
        }

        // ---------- Bağlantı izleme (ConnectionMonitor'ın tek zamanlayıcısından çağrılır) ----------

        /// <summary>Kopmadan bu yana başarısız yeniden bağlanma denemesi sayısı.</summary>
        public int RecoverFailures { get { lock (_lock) return _recoverFailures; } }

        /// <summary>
        /// İzleme adımı. Hiç beklemez (bloklamaz): gerekirse işi arka planda başlatır, böylece bir kart
        /// diğerlerini geciktirmez. Aynı kart için bir deneme sürerken yenisi başlatılmaz.
        /// </summary>
        public void MonitorTick(DateTime nowUtc)
        {
            if (_disposed) return;
            CardState st = State;
            ConnectionMonitorOptions o = Monitor;

            CheckStable(nowUtc);
            CheckRebootOverdue(nowUtc);
            LoginAction la;
            lock (_lock) la = _login.Tick(nowUtc);
            HandleLogin(la);
            st = State;

            if ((st == CardState.Recovering && o.AutoReconnect) || st == CardState.Rebooting)
            {
                DateTime due;
                lock (_lock) due = _nextRecoverUtc;
                if (nowUtc < due) return;
                if (Interlocked.CompareExchange(ref _recoverBusy, 1, 0) != 0) return;
                RunRecoverAsync();
            }
            else if (st == CardState.Connected && o.TelnetNopHeartbeat)
            {
                DateTime lastTraffic = LastRxUtc > LastTxUtc ? LastRxUtc : LastTxUtc;
                if ((nowUtc - lastTraffic).TotalMilliseconds < o.HeartbeatIntervalMs) return;
                if (!_commandGate.Wait(0)) return;   // komut sürüyorsa yoklama gönderme (eşzamanlı yazma yok)
                SendHeartbeatAsync();
            }
        }

        private async void RunRecoverAsync()
        {
            try { await TryRecoverAsync().ConfigureAwait(false); }
            catch (Exception ex) { ErrorText.LogTechnical(Card.DisplayName + " izleme", ex); }
            finally { Interlocked.Exchange(ref _recoverBusy, 0); }
        }

        private async void SendHeartbeatAsync()
        {
            try
            {
                LastTxUtc = DateTime.UtcNow;
                await _client.SendNopAsync().ConfigureAwait(false);
            }
            catch { /* hata varsa okuma döngüsü kopmayı zaten bildirir */ }
            finally { _commandGate.Release(); }
        }

        /// <summary>
        /// Kopmuş kartı aynı oturum (aynı TelnetClient) üzerinden yeniden bağlamayı dener; ek bağlantı açmaz.
        /// Başarısız denemeler sessizdir (terminale yazılmaz, durum değişmez → arayüz gereksiz güncellenmez).
        /// </summary>
        public async Task<bool> TryRecoverAsync()
        {
            CardState before = State;
            if (_disposed || (before != CardState.Recovering && before != CardState.Rebooting)) return false;
            ConnectionMonitorOptions o = Monitor;
            int gen;
            lock (_lock)
            {
                gen = ++_connectGeneration;
                _normalizer.Reset();
                _echoFilter.Clear();
                _login.Reset(DateTime.UtcNow);   // yeniden bağlanınca da giriş yapılır
            }
            try
            {
                _client.KeepAlive = o.ToKeepAlive();
                await _client.ConnectAsync(Card.Ip, Card.Group != null ? Card.Group.Port : 23, o.ReconnectTimeoutMs).ConfigureAwait(false);

                DateTime now = DateTime.UtcNow;
                lock (_lock)
                {
                    if (gen != _connectGeneration || _disposed)
                    {
                        _client.Disconnect();            // bu arada kullanıcı "Kes" dedi
                        return false;
                    }
                    _connectedSinceUtc = now;           // bağlantı süresi yeni bağlantıdan başlar
                    _recoverFailures = 0;
                    // Kesinti, bağlantı birkaç saniye tutunca kapanır (CheckStable): hemen kopan bağlantılar sessiz kalır
                    _stablePendingSinceUtc = now;
                }
                SetState(CardState.Connected, null);
                return true;
            }
            catch (Exception ex)
            {
                int failures;
                lock (_lock)
                {
                    if (gen != _connectGeneration) return false;
                    failures = ++_recoverFailures;
                    _nextRecoverUtc = DateTime.UtcNow + TimeSpan.FromMilliseconds(_ownRebootRetry ? OwnRebootRetryMs : UnplannedRetryMs);
                }
                if (failures == 1) ErrorText.LogTechnical(Card.DisplayName + " yeniden bağlanma", ex);
                return false;
            }
        }

        // ---------- Gönderme ----------

        /// <param name="source">Komutun nereden geldiği (dönüş değerleri panelinde gösterilir).</param>
        public async Task SendCommandAsync(string cmd, string source = "komut satırı")
        {
            if (State != CardState.Connected) throw new InvalidOperationException("Kart bağlı değil.");
            if (TransferActive) throw new InvalidOperationException(TransferBusyMessage);
            if (BootAutomationActive) throw new InvalidOperationException(BootAutomationBusyMessage);
            if (LoginPending) throw new InvalidOperationException(LoginBusyMessage);
            await _commandGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (State != CardState.Connected) throw new InvalidOperationException("Kart bağlı değil.");
                await SendTerminalCommandAsync(cmd, source).ConfigureAwait(false);
            }
            finally
            {
                _commandGate.Release();
            }
        }

        private async Task SendTerminalCommandAsync(string cmd, string source)
        {
            // Dönüş değeri bu komutla eşleşsin: komut karta gitmeden ÖNCE kaydedilir (cevap çok hızlı gelebilir)
            if (_settings.SeparateReturnValues && (cmd ?? "").Trim().Length > 0)
                lock (_lock) _responses.CommandSent(cmd.Trim(), source, DateTime.UtcNow);
            // Yerel eko yok (G64.6): komutu ekranda kartın kendi ekosu gösterir.
            // Planlı yeniden başlatma (G52): ardından gelen kopma kırmızı uyarı vermez. Durum gönderimde değişmez; bağlantı
            // gerçekten kopunca "yeniden başlatılıyor" olur (1.14.1: 1.14'teki "hemen" geçiş geri alındı).
            if (IsRebootCommand(cmd)) lock (_lock) { _plannedRebootUtc = DateTime.UtcNow; _plannedRebootCommand = cmd.Trim(); }
            LastTxUtc = DateTime.UtcNow;
            await _client.SendAsync(cmd + _settings.LineEndingChars).ConfigureAwait(false);
        }

        // ---------- Dosya aktarımı (G42) ----------

        private int _transferDepth;
        private readonly List<TransferCleanup> _cleanups = new List<TransferCleanup>();

        private sealed class TransferCleanup
        {
            public string Key, Command;
            public int Order;
            public bool SameBootOnly;
            public uint? BootTick;
        }

        /// <summary>
        /// Kart Dosya Gezgini bu kartta dosya aktarıyor: kullanıcının komutları (komut satırı, genel komut çubuğu, hızlı
        /// komut, Sentinel) gönderilmez. Araya giren bir komutun çıktısı aktarımın read / write cevaplarına karışıp
        /// dosyayı sessizce bozabilirdi (G42.10).
        /// </summary>
        public bool TransferActive { get { return Volatile.Read(ref _transferDepth) > 0; } }

        // ---------- Boot ayarı kaydı okuma / uygulama (G51) ----------

        private int _bootAutomation;

        /// <summary>Vision kartta bspBootChange / bootChange'i kendisi yürütüyor (boot ayarı kaydı): kullanıcı komutları gönderilmez.</summary>
        public bool BootAutomationActive { get { return Volatile.Read(ref _bootAutomation) > 0; } }

        public const string BootAutomationBusyMessage =
            "Kartta boot ayarları okunuyor / uygulanıyor (Boot ayarı kayıtları); komut gönderilmedi. İşlem bitince tekrar deneyin.";

        public IDisposable BeginBootAutomation()
        {
            Interlocked.Increment(ref _bootAutomation);
            return new ActionScope(() => Interlocked.Decrement(ref _bootAutomation));
        }

        /// <summary>Boot ayarı kaydının komutu: kullanıcı komutu gibi terminalde görünür, ama boot işlemi sürerken de gönderilebilir.</summary>
        internal async Task SendAutomationCommandAsync(string cmd, string source)
        {
            if (State != CardState.Connected) throw new InvalidOperationException("Kart bağlı değil.");
            if (TransferActive) throw new InvalidOperationException(TransferBusyMessage);
            await _commandGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (State != CardState.Connected) throw new InvalidOperationException("Kart bağlı değil.");
                await SendTerminalCommandAsync(cmd, source).ConfigureAwait(false);
            }
            finally
            {
                _commandGate.Release();
            }
        }

        private sealed class ActionScope : IDisposable
        {
            private Action _a;
            public ActionScope(Action a) { _a = a; }
            public void Dispose() { Action a = Interlocked.Exchange(ref _a, null); if (a != null) a(); }
        }

        public const string TransferBusyMessage =
            "Kartta dosya aktarımı sürüyor (Kart Dosya Gezgini); komut gönderilmedi. Aktarım bitince tekrar deneyin.";

        /// <summary>Kapanışta iptal süresi dolduysa: aktarım bayrağı bırakılır (Vision kapanabilsin).</summary>
        public void ForceEndTransfers()
        {
            Interlocked.Exchange(ref _transferDepth, 0);
        }

        public IDisposable BeginTransfer()
        {
            Interlocked.Increment(ref _transferDepth);
            return new TransferScope(this);
        }

        private sealed class TransferScope : IDisposable
        {
            private CardSession _s;
            public TransferScope(CardSession s) { _s = s; }
            public void Dispose()
            {
                CardSession s = Interlocked.Exchange(ref _s, null);
                if (s == null) return;
                Interlocked.Decrement(ref s._transferDepth);
            }
        }

        /// <summary>
        /// Aktarımın kartta açtığı bir kaynağı (dosya tanıtıcısı, ara bellek, yarım hedef dosya) kaydeder. Bağlantı aktarım
        /// sürerken koparsa Vision yeniden bağlanınca bunları kapatır / bırakır / siler (G42.8). sameBootOnly: yalnız kart
        /// yeniden başlamadıysa çalıştırılır (close / free; yeniden başlamışsa tanıtıcı ya da adres artık başkasının olabilir).
        /// </summary>
        public void AddCleanup(string key, string command, int order, bool sameBootOnly, uint? bootTick)
        {
            lock (_lock)
            {
                _cleanups.RemoveAll(c => c.Key == key);
                _cleanups.Add(new TransferCleanup { Key = key, Command = command, Order = order, SameBootOnly = sameBootOnly, BootTick = bootTick });
            }
        }

        public void RemoveCleanup(string key)
        {
            lock (_lock) _cleanups.RemoveAll(c => c.Key == key);
        }

        private void RunTransferCleanupSoon()
        {
            bool any;
            lock (_lock) any = _cleanups.Count > 0;
            if (any) Task.Run(() => RunTransferCleanupAsync());
        }

        private async Task RunTransferCleanupAsync()
        {
            try
            {
                await Task.Delay(1500).ConfigureAwait(false);   // istem ve karşılama yazıları gelsin
                List<TransferCleanup> items;
                lock (_lock)
                {
                    items = new List<TransferCleanup>(_cleanups);
                    _cleanups.Clear();
                }
                if (items.Count == 0 || State != CardState.Connected) { lock (_lock) _cleanups.AddRange(items); return; }
                ShellResponse t = await ExecuteAsync("tickGet", 6).ConfigureAwait(false);
                uint? now = t.Failure == null && t.ReturnCode.HasValue ? (uint?)unchecked((uint)t.ReturnCode.Value) : null;
                int done = 0, skipped = 0;
                items.Sort((a, b) => a.Order.CompareTo(b.Order));
                foreach (TransferCleanup c in items)
                {
                    bool sameBoot = now.HasValue && c.BootTick.HasValue && now.Value >= c.BootTick.Value;
                    if (c.SameBootOnly && !sameBoot) { skipped++; continue; }
                    ShellResponse r = await ExecuteAsync(c.Command, 10).ConfigureAwait(false);
                    if (r.Failure == null) done++;
                }
                string note = "Yarıda kalan dosya aktarımının kartta bıraktıkları temizlendi (" + done + " işlem" +
                              (skipped > 0 ? "; kart yeniden başladığı için " + skipped + " açık dosya / bellek zaten bırakılmış" : "") + ").";
                AppendSystem(note);
                LogEvent(CardEventLog.Transfer, note);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical(Card.DisplayName + " aktarım temizliği", ex);
            }
        }

        /// <summary>
        /// Satırı kartın beklediği girişe (ör. bspBootChange alanı) gönderir: satır sonu eklenir, komut geçmişine ve dönüş
        /// değerleri paneline yazılmaz. Kartın ekosu terminalde görünür.
        /// </summary>
        /// <summary>Komut sonuna eklenen satır sonu (ayarlardan; arka bağlantı da aynısını kullanır).</summary>
        public string LineEndingChars { get { return _settings.LineEndingChars; } }

        public Task SendInputLineAsync(string text)
        {
            if (State != CardState.Connected) throw new InvalidOperationException("Kart bağlı değil.");
            LastTxUtc = DateTime.UtcNow;
            return _client.SendAsync((text ?? "") + _settings.LineEndingChars);
        }

        /// <summary>
        /// Kart etkileşimli bir girişte (ör. bspBootChange alanları) bekliyor: dosya gezgini gibi arka plan komutları
        /// gönderilmez (gönderilseydi alanın değeri olarak yazılırdı).
        /// </summary>
        public bool InteractiveInputActive { get; set; }

        /// <summary>
        /// Genel komut çubuğundan açılan boot penceresi sürüyor (1.9): kart penceresinin komut satırı kilitli, yazılan şey
        /// boot alanına gitmesin. Tek kart penceresinde false (terminalden de devam edilebilir).
        /// </summary>
        public bool BootInputLocked { get; set; }

        public const string BootBusyMessage = "Kartta boot ayarları sürüyor; Boot ayarları penceresinden devam edin.";

        /// <summary>Kartın gönderdiği verinin (ANSI ayıklanmış, satır sonları "\n") kopyasını almaya başlar.</summary>
        public TerminalTap OpenTap()
        {
            var t = new TerminalTap(this);
            lock (_lock) _taps.Add(t);
            return t;
        }

        internal void CloseTap(TerminalTap t)
        {
            lock (_lock) _taps.Remove(t);
        }

        public Task SendRawAsync(string raw)
        {
            LastTxUtc = DateTime.UtcNow;
            return _client.SendAsync(raw);
        }

        // ---------- Komut çalıştırıp cevabı yakalama (dosya gezgini) ----------

        /// <summary>
        /// Komutu kartın MEVCUT bağlantısı üzerinden gönderir ve cevabını yakalar; yeni bağlantı açmaz.
        /// Yakalanan cevap terminal geçmişine yazılmaz (terminalin görünümü etkilenmez).
        /// Cevap, kabuğun dönüş değeri satırı ("value = N = 0x...") gelince tamamlanmış sayılır;
        /// gelmezse veri kesildikten sonra zaman aşımına uğrar.
        /// </summary>
        /// <param name="idleTimeoutSec">Dönüş satırı gelmeden önce bu kadar saniye veri gelmezse zaman aşımı
        /// (copy / xcopy gibi sessiz çalışan uzun işlemler için büyütülür).</param>
        public Task<ShellResponse> ExecuteAsync(string command, int idleTimeoutSec = 4)
        {
            return ExecuteAsync(command, idleTimeoutSec, false);
        }

        /// <param name="chained">
        /// Önceki komut da bu çağıranın ve tamamlandı (ör. dosya aktarımının art arda read / write komutları): hattın
        /// susması beklenmez. Bu bekleme kartın o an bastığı logların cevaba karışmasını önler; sürekli log basan kartta
        /// komut başına 2 sn'ye kadar sürer (G42.9).
        /// </param>
        public async Task<ShellResponse> ExecuteAsync(string command, int idleTimeoutSec, bool chained)
        {
            if (State != CardState.Connected)
                return ShellResponse.Failed(command, "Kart bağlı değil. Dosya gezgini ayrı bağlantı açmaz.", "");
            if (LoginPending) return ShellResponse.Failed(command, LoginBusyMessage, "");
            if (InteractiveInputActive)
                return ShellResponse.Failed(command, "Kartta boot ayarları (bspBootChange) düzenleniyor; komut gönderilmedi. " +
                                                     "Boot ayarları penceresi bitince tekrar deneyin.", "");

            await _commandGate.WaitAsync().ConfigureAwait(false);
            var cap = new Capture { LastDataUtc = DateTime.UtcNow };
            try
            {
                if (State != CardState.Connected)
                    return ShellResponse.Failed(command, "Kart bağlı değil. Dosya gezgini ayrı bağlantı açmaz.", "");

                // Önceki (terminal) komutun cevabı bitsin: hat kısa süre sessizleşene kadar bekle (en çok 2 sn)
                DateTime settleStart = DateTime.UtcNow;
                while (!chained && (DateTime.UtcNow - settleStart).TotalSeconds < 2 &&
                       ((DateTime.UtcNow - LastRxUtc).TotalMilliseconds < 200 || (DateTime.UtcNow - LastTxUtc).TotalMilliseconds < 200))
                {
                    await Task.Delay(20).ConfigureAwait(false);
                }

                lock (_lock)
                {
                    _capture = cap;
                    _echoFilter.Clear();
                }
                LastTxUtc = DateTime.UtcNow;
                try
                {
                    await _client.SendAsync(command + _settings.LineEndingChars).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical(Card.DisplayName + " " + command, ex);
                    return ShellResponse.Failed(command, "Komut gönderilemedi: " + ErrorText.Describe(ex), "");
                }

                DateTime start = DateTime.UtcNow;
                DateTime? valueSeenAt = null;
                while (true)
                {
                    await Task.Delay(20).ConfigureAwait(false);
                    string snapshot;
                    DateTime last;
                    lock (_lock)
                    {
                        snapshot = cap.Buffer.ToString();
                        last = cap.LastDataUtc;
                    }
                    DateTime now = DateTime.UtcNow;

                    if (State != CardState.Connected)
                        return ShellResponse.Failed(command, ErrorText.ConnectionLost + " — cevap tamamlanamadı.", snapshot);

                    // Bitiş işareti: dönüş satırı, ya da kabuk hatası (eksik komut: "value =" basılmaz)
                    if (valueSeenAt == null && (ShellResponse.HasReturnValue(snapshot) || ShellResponse.HasShellError(snapshot)))
                        valueSeenAt = now;
                    // Son çare: çıktı kabuk istemiyle bitti ve yarım saniyedir sessiz → kabuk yeni komut bekliyor
                    if (valueSeenAt == null && ShellResponse.EndsAtPrompt(snapshot) && (now - last).TotalMilliseconds >= 500)
                        valueSeenAt = now;

                    // Dönüş satırı geldi: ardından gelen istemi de yutmak için kısa bir sessizlik bekle
                    if (valueSeenAt != null &&
                        ((now - last).TotalMilliseconds >= 150 || (now - valueSeenAt.Value).TotalMilliseconds >= 600))
                    {
                        ShellResponse done = ShellResponse.Parse(command, snapshot);
                        ReturnPreambleToTerminal(done);
                        return done;
                    }

                    // Dönüş satırı hiç gelmedi: veri idleTimeoutSec kadar kesildiyse ya da toplam süre aşıldıysa vazgeç
                    double maxTotal = Math.Max(20, idleTimeoutSec * 2);
                    if (valueSeenAt == null && ((now - last).TotalSeconds >= idleTimeoutSec || (now - start).TotalSeconds >= maxTotal))
                    {
                        ShellResponse r = ShellResponse.Parse(command, snapshot);
                        r.TimedOut = true;
                        ReturnPreambleToTerminal(r);
                        return r;
                    }
                }
            }
            finally
            {
                lock (_lock)
                {
                    if (_capture == cap) _capture = null;
                }
                _commandGate.Release();
            }
        }

        /// <summary>Yakalamaya karışmış başka komut çıktısını (ör. terminalin gecikmiş cevabı) terminale geri ver.</summary>
        private void ReturnPreambleToTerminal(ShellResponse r)
        {
            if (string.IsNullOrEmpty(r.Preamble)) return;
            string text = r.Preamble;
            // Terminal komutunun gecikmiş cevabı: dönüş değeri varsa o da ayrılır (terminale karışmaz)
            if (_settings.SeparateReturnValues) lock (_lock) text = _responses.Process(text, DateTime.UtcNow);
            if (text.Length > 0) Append(text);
        }

        // ---------- Gelen veri ----------

        private void OnData(string raw)
        {
            DateTime now = DateTime.UtcNow;
            LastRxUtc = now;
            string text = Ansi.Replace(raw, "");
            LoginAction login = LoginAction.None;
            try
            {
                Feed(ref text, now, ref login);
            }
            finally
            {
                HandleLogin(login);   // kartın istemi terminale yazıldıktan sonra cevap verilir
            }
        }

        private void Feed(ref string text, DateTime now, ref LoginAction login)
        {
            lock (_lock)
            {
                text = _normalizer.Process(text);           // tüm satır sonu varyantları → tek '\n'
                login = _login.Feed(text, now, LoginUserPromptText, LoginPasswordPromptText, ResolveLogin);
                foreach (TerminalTap tap in _taps) tap.Append(text);
                if (_capture != null)
                {
                    // Dosya gezgini gibi bir yakalama sürüyor: cevap terminale değil yakalayıcıya gider
                    _capture.Buffer.Append(text);
                    _capture.LastDataUtc = now;
                    return;
                }
                text = _echoFilter.Filter(text, now);       // beklenen eko yoksa metne dokunmaz (yerel eko G64.6'da kaldırıldı)
                // Komut dönüş değerleri ("value = …") canlı loglardan ayrılır; yalnız açık bir komut varken
                if (_settings.SeparateReturnValues) text = _responses.Process(text, now);
            }
            if (text.Length > 0) Append(text);
        }

        // ---------- Telnet girişi (G65) ----------

        /// <summary>Girişin durumu (arayüz şeridi için).</summary>
        public LoginStatus LoginState { get { lock (_lock) return _login.Status; } }

        /// <summary>Girişte kullanılan / denenen hesabın kullanıcı adı.</summary>
        public string LoginUser { get { lock (_lock) return _login.User; } }

        /// <summary>Giriş durumu her değiştiğinde artar.</summary>
        public int LoginVersion { get { lock (_lock) return _login.Version; } }

        /// <summary>Kayıtlı giriş hesapları (ayarlardaki liste; "Başka hesapla dene" menüsü için).</summary>
        public IList<LoginAccount> LoginAccounts { get { return new List<LoginAccount>(_settings.LoginAccounts ?? new List<LoginAccount>()); } }

        /// <summary>Giriş sürüyor ya da kullanıcıyı bekliyor: karta komut gönderilmez.</summary>
        public bool LoginPending { get { lock (_lock) return _login.Pending; } }

        public const string LoginBusyMessage = "Kart kullanıcı adı / şifre bekliyor; komut gönderilmedi.";

        /// <summary>Giriş durumu değişince tetiklenir (arka plan iş parçacığından gelebilir).</summary>
        public event Action<CardSession> LoginChanged;

        /// <summary>Kilit içinde çağrılır: girişte kullanılacak hesap.</summary>
        private LoginCandidate ResolveLogin()
        {
            LoginAccount a = _loginAccount != null ? LoginAccountsLogic.Find(_settings.LoginAccounts, _loginAccount) : null;
            if (a == null) a = _settings.DefaultAccount();
            return Candidate(a);
        }

        /// <summary>
        /// İkinci bağlantı (boot ayarları, G62) için hesap: ana bağlantıda giriş yapılan hesap, yoksa varsayılan / seçilen hesap
        /// (null: kayıtlı hesap yok).
        /// </summary>
        public LoginCandidate LoginForSecondConnection()
        {
            lock (_lock)
            {
                LoginAccount a = null;
                if (_login.Status == LoginStatus.LoggedIn && _login.User != null) a = LoginAccountsLogic.Find(_settings.LoginAccounts, _login.User);
                LoginCandidate c = a != null ? Candidate(a) : ResolveLogin();
                if (c != null) c.Blocked = false;
                return c;
            }
        }

        public string LoginUserPromptText { get { return LoginAccountsLogic.Prompt(_settings.LoginUserPrompt, AppSettings.DefaultLoginUserPrompt); } }
        public string LoginPasswordPromptText { get { return LoginAccountsLogic.Prompt(_settings.LoginPasswordPrompt, AppSettings.DefaultLoginPasswordPrompt); } }

        private LoginCandidate Candidate(LoginAccount a)
        {
            if (a == null) return null;
            var c = new LoginCandidate { UserName = a.UserName, Password = LoginSecrets.Unprotect(a.ProtectedPassword) };
            c.Blocked = _rejectedUser != null && string.Equals(_rejectedUser, a.UserName, StringComparison.OrdinalIgnoreCase) &&
                        _rejectedSecret == a.ProtectedPassword;
            return c;
        }

        private void HandleLogin(LoginAction action)
        {
            if (action == LoginAction.None) return;
            string user;
            string pass = null;
            lock (_lock)
            {
                user = _login.User;
                if (action == LoginAction.SendPassword) pass = _login.TakePassword();
                if (action == LoginAction.Rejected)
                {
                    LoginAccount a = LoginAccountsLogic.Find(_settings.LoginAccounts, user);
                    _rejectedUser = user;
                    _rejectedSecret = a != null ? a.ProtectedPassword : null;
                }
                if (action == LoginAction.LoggedIn) { _rejectedUser = null; _rejectedSecret = null; }
            }
            switch (action)
            {
                case LoginAction.SendUser:
                    SendLoginLine(user);
                    break;
                case LoginAction.SendPassword:
                    SendLoginLine(pass);   // şifre ekrana, geçmişe, log'a ve olay kaydına yazılmaz
                    break;
                case LoginAction.NeedAccount:
                    bool unreadable = LoginState == LoginStatus.Unreadable;
                    string msg = unreadable
                        ? "Kart kullanıcı adı / şifre istiyor; \"" + user + "\" hesabının şifresi kayıtlı değil ya da bu bilgisayarda okunamadı (Kullanıcı Hesapları'nda şifreyi yeniden girin)."
                        : "Kart kullanıcı adı / şifre istiyor; kayıtlı hesap yok (Kullanıcı Hesapları'ndan ekleyin).";
                    AppendSystem(msg);
                    LogEvent(CardEventLog.Login, unreadable ? "Kart giriş istedi; \"" + user + "\" hesabının şifresi kayıtlı değil / okunamadı." : "Kart giriş istedi; kayıtlı hesap yok.");
                    break;
                case LoginAction.Blocked:
                    AppendSystem("Kart kullanıcı adı / şifre istiyor; \"" + user + "\" bu kartta reddedilmişti, kendiliğinden yeniden denenmedi.");
                    break;
                case LoginAction.Rejected:
                    AppendSystem("Giriş reddedildi (" + user + ").");
                    LogEvent(CardEventLog.Login, "Giriş reddedildi (" + user + ").");
                    break;
                case LoginAction.LoggedIn:
                    LogEvent(CardEventLog.Login, "Giriş yapıldı (" + user + ").");
                    break;
                case LoginAction.Stalled:
                    AppendSystem("Kullanıcı adından sonra şifre istemi gelmedi; giriş metinlerini Kullanıcı Hesapları'ndan kontrol edin.");
                    LogEvent(CardEventLog.Login, "Kullanıcı adından sonra şifre istemi gelmedi (" + user + ").");
                    break;
            }
            var h = LoginChanged;
            if (h != null) h(this);
        }

        private async void SendLoginLine(string text)
        {
            try
            {
                LastTxUtc = DateTime.UtcNow;
                await _client.SendAsync((text ?? "") + _settings.LineEndingChars).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Hata metnine gönderilen içerik eklenmez (şifre olabilir)
                ErrorText.LogTechnical(Card.DisplayName + " giriş", ex);
            }
        }

        /// <summary>
        /// Kullanıcı hesap seçti (null: varsayılan hesap) ya da hesap ekledi: kart istemdeyse hemen bu hesapla denenir,
        /// değilse istem gelince. Kullanıcının seçimi olduğu için daha önce reddedilmiş hesap da denenir.
        /// </summary>
        public void RetryLogin(string userName)
        {
            LoginAction a;
            lock (_lock)
            {
                if (userName != null) _loginAccount = userName;
                _rejectedUser = null;
                _rejectedSecret = null;
                a = _login.Retry(DateTime.UtcNow, ResolveLogin());
            }
            if (a == LoginAction.None) { var h = LoginChanged; if (h != null) h(this); return; }
            HandleLogin(a);
        }

        private void AppendSystem(string message)
        {
            AppendLine("*** " + message);
        }

        private void AppendLine(string line)
        {
            bool needBreak;
            lock (_lock) needBreak = !_atLineStart;
            Append((needBreak ? "\n" : "") + line + "\n");
        }

        private void Append(string text)
        {
            lock (_lock)
            {
                if (_settings.Timestamp) text = AddTimestamps(text);
                else _atLineStart = text[text.Length - 1] == '\n';

                _history.Append(text);
                _historyLines += CountNewlines(text);
                TrimHistory(false);
                if (_viewAttached)
                {
                    _viewPending.Append(text);
                    _viewPendingLines += CountNewlines(text);
                }

                if (_settings.LogToFile) WriteLog(text);
                else if (_log != null) { _log.Dispose(); _log = null; }
            }
        }

        /// <summary>Terminal satır sınırı (ayardan; tüm kartlar için ortak).</summary>
        public int MaxLines
        {
            get { return Math.Max(AppSettings.MinTerminalLines, _settings.MaxTerminalLines); }
        }

        private static int CountNewlines(string s)
        {
            int n = 0;
            foreach (char c in s) if (c == '\n') n++;
            return n;
        }

        /// <summary>
        /// Geçmişi satır sınırında tutar: en eski satırlar silinir, en yeniler kalır (hiçbir zaman tümü silinmez).
        /// Görünüm kapalıyken de bellek sınırlı kalır. exact=false iken sık kırpmamak için %10 pay bırakılır
        /// (görünüm açılırken zaten tam sınıra kırpılır). Kilit içinde çağrılmalı.
        /// </summary>
        private void TrimHistory(bool exact)
        {
            int limit = MaxLines;
            int allowed = exact ? limit : limit + Math.Max(20, limit / 10);
            // Görünümle aynı kural: satır sonu gelmemiş son satır (ör. "-> " istemi) da bir satır sayılır
            bool partial = _history.Length > 0 && _history[_history.Length - 1] != '\n';
            int count = _historyLines + (partial ? 1 : 0);
            if (count > allowed)
            {
                int remove = count - limit;             // tam sınıra in
                int idx = 0, seen = 0;
                for (int i = 0; i < _history.Length && seen < remove; i++)
                {
                    if (_history[i] == '\n') { seen++; idx = i + 1; }
                }
                _history.Remove(0, idx);
                _historyLines -= seen;
            }
            if (_history.Length > MaxHistoryChars)
            {
                int cut = _history.Length - MaxHistoryChars / 2;
                _historyLines -= CountNewlines(_history.ToString(0, cut));
                _history.Remove(0, cut);
            }
        }

        /// <summary>Satır sınırı değişince çağrılır: geçmiş hemen yeni sınıra kırpılır.</summary>
        public void ApplyLineLimit()
        {
            lock (_lock) TrimHistory(true);
        }

        private string AddTimestamps(string text)
        {
            var sb = new StringBuilder(text.Length + 32);
            foreach (char c in text)
            {
                if (_atLineStart)
                {
                    sb.Append('[').Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append("] ");
                    _atLineStart = false;
                }
                sb.Append(c);
                if (c == '\n') _atLineStart = true;
            }
            return sb.ToString();
        }

        private void WriteLog(string text)
        {
            try
            {
                if (_log == null)
                {
                    string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                    Directory.CreateDirectory(dir);
                    string group = Card.Group != null ? Card.Group.Name : "grup";
                    string name = string.Join("_", (group + "_" + Card.Ip).Split(Path.GetInvalidFileNameChars()));
                    string path = Path.Combine(dir, name + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".log");
                    _log = new StreamWriter(path, true, Encoding.UTF8) { AutoFlush = true };
                }
                _log.Write(text);
            }
            catch { }
        }

        // ---------- Görünüm bağlantısı ----------

        /// <summary>Görünüm açıldığında çağrılır: tüm geçmişi döndürür, sonraki veriler TakePending ile alınır.</summary>
        public string AttachView()
        {
            lock (_lock)
            {
                _viewAttached = true;
                _viewPending.Clear();
                _viewPendingLines = 0;
                TrimHistory(true);
                return _history.ToString();
            }
        }

        public void DetachView()
        {
            lock (_lock)
            {
                _viewAttached = false;
                _viewPending.Clear();
                _viewPendingLines = 0;
            }
        }

        /// <summary>Görünümün son çağrıdan bu yana basmadığı metin (yoksa null).</summary>
        public string TakePending()
        {
            string late;
            lock (_lock) late = _responses.FlushIfStale(DateTime.UtcNow);   // bekletilen yarım satır dönüş değeri çıkmadı
            if (late != null) Append(late);
            lock (_lock)
            {
                if (_viewPending.Length == 0) return null;
                string s = _viewPending.ToString();
                _viewPending.Clear();
                _viewPendingLines = 0;
                return s;
            }
        }

        /// <summary>
        /// Görünümün henüz almadığı satır sayısı. Fareyle seçim sürerken görünüm veriyi almaz (G64.3); bekleyenler
        /// "Yeni satırlar" göstergesinde bununla sayılır.
        /// </summary>
        public int PendingLineCount
        {
            get { lock (_lock) return _viewPendingLines; }
        }

        public void ClearHistory()
        {
            lock (_lock)
            {
                _history.Clear();
                _historyLines = 0;
                _viewPending.Clear();
                _viewPendingLines = 0;
            }
        }

        public void Dispose()
        {
            _disposed = true;                                   // izleyici bu kartı artık denemez
            lock (_lock) _connectGeneration++;                  // süren yeniden bağlanma sonucu yok sayılır
            _client.DataReceived -= OnData;
            _client.Disconnected -= OnClientDisconnected;
            _client.Dispose();
            lock (_lock)
            {
                if (_log != null) { _log.Dispose(); _log = null; }
            }
        }
    }
}
