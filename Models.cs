using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Xml.Serialization;

namespace Vision
{
    /// <summary>Tek bir kartın yapılandırması.</summary>
    public sealed class CardConfig
    {
        [XmlAttribute] public string Ip { get; set; }

        /// <summary>
        /// İsteğe bağlı görünen ad (ör. "Haberlesme"). Yalnız gösterim içindir; bağlantı ve komutlar her zaman Ip ile yapılır.
        /// </summary>
        [XmlAttribute("Ad")] public string Name { get; set; }

        /// <summary>Kartın bağlı olduğu grup (kaydedilmez, yüklemede bağlanır).</summary>
        [XmlIgnore] public CardGroup Group { get; set; }

        /// <summary>
        /// Kartın hızlı komut düğmesinde SEÇİLİ komut (tıklayınca yalnız bu karta gönderilir; boş: ayarlanmamış).
        /// Önceki sürümler yalnız bunu okur; listeden biri seçilince güncellenir.
        /// </summary>
        [XmlAttribute("HizliKomut")] public string QuickCommand { get; set; }

        /// <summary>Hızlı komut düğmesindeki komutlar (en fazla <see cref="MaxQuickCommands"/>; G46). Biri seçili olur.</summary>
        [XmlArray("HizliKomutlar"), XmlArrayItem("Komut")] public List<string> QuickCommands { get; set; }

        public bool ShouldSerializeQuickCommands() { return QuickCommands != null && QuickCommands.Count > 0; }

        public const int MaxQuickCommands = 5;

        /// <summary>
        /// Hızlı komut listesini düzenler: eski tek komutlu kayıt listeye alınır, boş / yinelenen / fazla komutlar atılır,
        /// seçili komut listede değilse ilki seçilir.
        /// </summary>
        public void NormalizeQuickCommands()
        {
            List<string> list = QuickCommands;
            string active = QuickCommand;
            QuickCommandSet.Normalize(ref list, ref active);
            QuickCommands = list;
            QuickCommand = active;
        }

        /// <summary>Kullanıcının adıyla kaydettiği boot ayarları (en fazla <see cref="BootRecordLogic.MaxPerCard"/>; G51). Otomatik kaydedilmez.</summary>
        [XmlArray("BootKayitlari"), XmlArrayItem("Kayit")] public List<BootRecord> BootRecords { get; set; }

        public bool ShouldSerializeBootRecords() { return BootRecords != null && BootRecords.Count > 0; }

        /// <summary>Bu kartın boot ayarları için kullanılan komut (bspBootChange / bootChange); boşsa bspBootChange.</summary>
        [XmlAttribute("BootKomutu")] public string BootCommand { get; set; }

        /// <summary>Kartın yeniden başlatma düğmesinde seçili komut ("reboot" / "reboot 2").</summary>
        [XmlAttribute("Yeniden")] public RebootOption RebootOption { get; set; }

        /// <summary>Teknik kimlik (log / tanılama): "IP:port".</summary>
        [XmlIgnore] public string DisplayName { get { return Ip + ":" + (Group != null ? Group.Port : 23); } }

        [XmlIgnore] public bool HasName { get { return !string.IsNullOrWhiteSpace(Name); } }

        /// <summary>Kullanıcıya gösterilen etiket: ad yoksa yalnız IP, varsa "IP (Ad)".</summary>
        [XmlIgnore] public string Label { get { return HasName ? Ip + " (" + Name.Trim() + ")" : Ip; } }

        public const int MaxNameLength = 40;

        /// <summary>Görünen ad geçerliyse null, değilse Türkçe hata (boş = adı kaldır, geçerli).</summary>
        public static string ValidateName(string name)
        {
            string n = (name ?? "").Trim();
            if (n.Length == 0) return null;
            if (n.Length > MaxNameLength) return "Ad en fazla " + MaxNameLength + " karakter olabilir.";
            foreach (char c in n) if (c < 32) return "Ad tek satır olmalı.";
            return null;
        }
    }

    /// <summary>Aynı port üzerinden konuşan kartlardan oluşan grup.</summary>
    public sealed class CardGroup
    {
        public CardGroup()
        {
            Cards = new List<CardConfig>();
            Port = 23;
            Expanded = true;
        }

        [XmlAttribute] public string Name { get; set; }
        [XmlAttribute] public int Port { get; set; }
        [XmlAttribute] public bool Expanded { get; set; }

        [XmlElement("Card")] public List<CardConfig> Cards { get; set; }

        public void LinkCards()
        {
            foreach (var c in Cards) c.Group = this;
        }
    }

    /// <summary>
    /// Bağlantı izleme ayarları. Arayüzde yoktur; config.xml içindeki &lt;Monitor&gt; bölümünden
    /// mimariye dokunmadan değiştirilebilir. Varsayılanlarla kapanan / kablosu çekilen kart ~9 sn'de algılanır.
    /// </summary>
    public sealed class ConnectionMonitorOptions
    {
        public ConnectionMonitorOptions()
        {
            KeepAliveIdleMs = 3000;
            KeepAliveIntervalMs = 2000;
            KeepAliveProbeCount = 3;
            RetransmitTimeoutSec = 10;
            AutoReconnect = true;
            ReconnectTimeoutMs = 3000;
            TelnetNopHeartbeat = false;
            HeartbeatIntervalMs = 5000;
            MonitorTickMs = 1000;
            StableAfterMs = 5000;
            RebootDropWindowMs = 60000;
            RebootReturnMs = 180000;
        }

        /// <summary>Yeniden kurulan bağlantı bu kadar sürünce kalıcı sayılır; daha önce koparsa aynı kesintinin devamıdır (G52).</summary>
        public int StableAfterMs { get; set; }
        /// <summary>Reboot gönderildikten sonra bu süre içindeki kopma beklenen (planlı) kopmadır (G52).</summary>
        public int RebootDropWindowMs { get; set; }
        /// <summary>Planlı yeniden başlatmada kart bu süre içinde geri gelmezse kırmızı uyarı verilir (G52).</summary>
        public int RebootReturnMs { get; set; }

        /// <summary>Son trafikten sonra ilk sağlık yoklamasına kadar geçen süre.</summary>
        public int KeepAliveIdleMs { get; set; }
        /// <summary>Yoklamalar arası süre (= yoklama başına zaman aşımı).</summary>
        public int KeepAliveIntervalMs { get; set; }
        /// <summary>Kopma ilanı için ardışık cevapsız yoklama sayısı (tek kayıp kopma sayılmaz).</summary>
        public int KeepAliveProbeCount { get; set; }
        /// <summary>Gönderilen veri hiç onaylanmazsa bağlantının düşürüleceği süre (Windows).</summary>
        public int RetransmitTimeoutSec { get; set; }
        /// <summary>Bağlıyken kopan kart, ulaşılabilir olunca kendiliğinden yeniden bağlansın.</summary>
        public bool AutoReconnect { get; set; }
        // Yeniden bağlanma aralıkları 1.7'den beri ayar değil (CardSession.OwnRebootRetryMs / UnplannedFirstDelayMs /
        // UnplannedRetryMs, G53). Eski config.xml'deki ReconnectMinMs / ReconnectMaxMs okunurken yok sayılır.
        public int ReconnectTimeoutMs { get; set; }
        /// <summary>İsteğe bağlı: boştaki bağlantıya telnet NOP gönder (varsayılan kapalı; keepalive yeterli).</summary>
        public bool TelnetNopHeartbeat { get; set; }
        public int HeartbeatIntervalMs { get; set; }
        public int MonitorTickMs { get; set; }

        public TelnetClient.KeepAliveOptions ToKeepAlive()
        {
            return new TelnetClient.KeepAliveOptions
            {
                IdleMs = KeepAliveIdleMs,
                IntervalMs = KeepAliveIntervalMs,
                ProbeCount = KeepAliveProbeCount,
                RetransmitTimeoutSec = RetransmitTimeoutSec,
            };
        }

    }

    /// <summary>Yeniden başlatma komutu seçimi: "reboot" ya da "reboot 2".</summary>
    public enum RebootOption { Reboot = 0, Reboot2 = 1 }

    public static class RebootCommands
    {
        public static string CommandFor(RebootOption o) { return o == RebootOption.Reboot2 ? "reboot 2" : "reboot"; }
        public static RebootOption Toggle(RebootOption o) { return o == RebootOption.Reboot2 ? RebootOption.Reboot : RebootOption.Reboot2; }
    }

    /// <summary>Tüm kartlar için ortak terminal ayarları.</summary>
    public sealed class AppSettings
    {
        public AppSettings()
        {
            Monitor = new ConnectionMonitorOptions();
            Transfer = new TransferSettings();
            ConnectTimeoutMs = DefaultConnectTimeoutMs;
            MaxTerminalLines = DefaultMaxTerminalLines;
            LineEnding = "CRLF";
            Timestamp = true;   // zaman damgası varsayılan açık (G33.3)
            SeparateReturnValues = true;
            TerminalZoom = DefaultTerminalZoom;
            GlobalRebootOption = RebootOption.Reboot;
            LoginAccounts = new List<LoginAccount>();
            LoginUserPrompt = DefaultLoginUserPrompt;
            LoginPasswordPrompt = DefaultLoginPasswordPrompt;
        }

        public string LineEnding { get; set; }   // CRLF, CR, LF, NONE

        // ---------- Telnet girişi (G65) ----------

        public const string DefaultLoginUserPrompt = "Kullanici:";
        public const string DefaultLoginPasswordPrompt = "Password:";

        /// <summary>
        /// Kartın telnet girişinde kullanılacak hesaplar (G65.1). Kullanıcı adları açık (ne olduğu görülsün), şifreler
        /// Windows'un kullanıcıya özel şifrelemesiyle (<see cref="LoginSecrets"/>). Sayı sınırı yok.
        /// </summary>
        [XmlArray("GirisHesaplari"), XmlArrayItem("Hesap")] public List<LoginAccount> LoginAccounts { get; set; }

        /// <summary>Vision'ın kartlara girdiği hesabın kullanıcı adı; yoksa null (G65.1).</summary>
        [XmlElement("VarsayilanHesap")] public string DefaultLoginAccount { get; set; }

        /// <summary>Kartın kullanıcı adı istemi; imaj değişince "Kullanıcı Hesapları" penceresinden değiştirilir (G65.1).</summary>
        [XmlElement("GirisKullaniciIstemi")] public string LoginUserPrompt { get; set; }

        /// <summary>Kartın şifre istemi (G65.1).</summary>
        [XmlElement("GirisSifreIstemi")] public string LoginPasswordPrompt { get; set; }

        /// <summary>Varsayılan hesap; tanımlı değilse ya da listede yoksa null.</summary>
        public LoginAccount DefaultAccount()
        {
            return LoginAccountsLogic.Find(LoginAccounts, DefaultLoginAccount);
        }

        /// <summary>
        /// Otomatik güncelleme klasörü (G61.8): Vision açılışta buradaki "v1.12" gibi sürüm klasörlerine bakar. Ayarlar
        /// penceresinde yoktur; yalnız config.xml elle düzenlenerek değiştirilir. Değer yoksa (null) açılışta
        /// AppUpdater.DefaultFolder yazılır; boş metin güncellemeyi kapatır.
        /// </summary>
        [XmlElement("GuncellemeKlasoru")] public string UpdateFolder { get; set; }
        // "Yerel eko" 1.14'ten beri yok (G64.6): komutu ekranda kartın kendi ekosu gösterir. Eski config.xml'deki
        // LocalEcho okunurken yok sayılır.
        public bool Timestamp { get; set; }
        /// <summary>
        /// Eski "Dosyaya kaydet" (sürekli kayıt) anahtarı. Yerine kart başına / genel anlık kayıt düğmeleri geldi;
        /// alan yalnız eski ayar dosyalarıyla uyum için okunur ve her açılışta kapatılır.
        /// </summary>
        public bool LogToFile { get; set; }

        /// <summary>Komut dönüş değerleri ("value = …") canlı terminal akışından ayrılıp kartın dönüş panelinde gösterilir.</summary>
        public bool SeparateReturnValues { get; set; }

        public const float DefaultTerminalZoom = 1.0f;
        public const float MinTerminalZoom = 0.6f;
        public const float MaxTerminalZoom = 2.5f;

        /// <summary>Tüm kart terminallerinin ortak yakınlaştırma oranı (1.0 = %100).</summary>
        public float TerminalZoom { get; set; }

        /// <summary>Genel komut çubuğunun hızlı komutu (boş: ayarlanmamış).</summary>
        public string GlobalQuickCommand { get; set; }

        /// <summary>Genel komut çubuğunun hızlı komutları (en fazla 5; seçili olan GlobalQuickCommand; G46).</summary>
        public List<string> GlobalQuickCommands { get; set; }

        public bool ShouldSerializeGlobalQuickCommands() { return GlobalQuickCommands != null && GlobalQuickCommands.Count > 0; }

        /// <summary>Genel komut çubuğunda seçili yeniden başlatma komutu.</summary>
        public RebootOption GlobalRebootOption { get; set; }

        /// <summary>Yakınlaştırma adımları (%60 … %250).</summary>
        public static readonly float[] ZoomSteps = { 0.6f, 0.7f, 0.8f, 0.9f, 1.0f, 1.1f, 1.25f, 1.4f, 1.6f, 1.8f, 2.0f, 2.25f, 2.5f };

        /// <summary>Bir sonraki (+1) / önceki (-1) yakınlaştırma adımı; sınırda kalır.</summary>
        public static float StepZoom(float current, int step)
        {
            float cur = ClampZoom(current);
            int i = Array.FindIndex(ZoomSteps, z => z >= cur - 0.001f);
            if (i < 0) i = ZoomSteps.Length - 1;
            if (step > 0 && ZoomSteps[i] <= cur + 0.001f) i++;
            else if (step < 0) i--;
            return ZoomSteps[Math.Max(0, Math.Min(ZoomSteps.Length - 1, i))];
        }

        public static float ClampZoom(float z)
        {
            if (float.IsNaN(z) || z <= 0) return DefaultTerminalZoom;
            return Math.Max(MinTerminalZoom, Math.Min(MaxTerminalZoom, (float)Math.Round(z, 2)));
        }

        public const int DefaultConnectTimeoutMs = 40000;   // 10000 ms'nin 4 katı (ilk sürüm 5000 ms, sonra 10000 ms idi)

        /// <summary>Önceki sürümlerin varsayılanları: kayıtlı ayarda bunlardan biri varsa yeni varsayılana yükseltilir.</summary>
        private static readonly int[] LegacyDefaultConnectTimeouts = { 5000, 10000 };
        public const int DefaultMaxTerminalLines = 1000;
        public const int MinTerminalLines = 100;
        public const int MaxTerminalLinesLimit = 100000;

        /// <summary>"Bağlantı Kur" ile bağlanırken en fazla beklenecek süre (ms). Kart hızlı cevap verirse beklenmez.</summary>
        public int ConnectTimeoutMs { get; set; }

        /// <summary>Her kartın terminalinde tutulacak en fazla satır; aşılınca en eski satırlar silinir.</summary>
        public int MaxTerminalLines { get; set; }

        /// <summary>Sol menü daraltılmış mı — Telnet sekmesinde (Kart Gezgini). Tercih sekme başına hatırlanır.</summary>
        public bool SidebarCollapsed { get; set; }
        /// <summary>Sol menü daraltılmış mı — Kart Dosya Gezgini sekmesinde (Kart Gezgini).</summary>
        public bool FilesSidebarCollapsed { get; set; }
        /// <summary>Sol menü daraltılmış mı — Seri sekmesinde (seri portlar).</summary>
        public bool SerialSidebarCollapsed { get; set; }
        /// <summary>Sol menü daraltılmış mı — Sentinel sekmesinde (bağlı kartlar).</summary>
        public bool SentinelSidebarCollapsed { get; set; }
        /// <summary>Sol menü daraltılmış mı — Komut Kütüphanesi sekmesinde (arama ve modül ağacı).</summary>
        public bool CommandsSidebarCollapsed { get; set; }

        /// <summary>Eski sürümlerin tema ayarı (koyu / açık). Yeni sürüm UiThemeId kullanır; uyumluluk için güncel tutulur.</summary>
        public ThemeMode UiTheme { get; set; }

        /// <summary>Seçili hazır tema (ThemeCatalog kimliği: koyu, acik, solarized…). Sekme şeridindeki Temalar menüsünden seçilir.</summary>
        public string UiThemeId { get; set; }

        /// <summary>Kullanıcının hazır temalarda değiştirdiği renkler (yalnız varsayılandan farklı olanlar).</summary>
        public List<ThemeCustomization> ThemeCustomizations { get; set; }

        /// <summary>Seçili temanın kullanıcı değişiklikleriyle birlikte 10 temel rengi.</summary>
        public Color[] EffectiveThemeColors()
        {
            return ThemeCatalog.EffectiveColors(ThemeCatalog.FindOrDefault(UiThemeId), ThemeCustomizations);
        }

        /// <summary>
        /// Varsayılan değişikliklerinin kayıtlı ayarlara bir kez uygulanması için sürüm. 1: zaman damgası açık (G33.3).
        /// Eski ayar dosyasında yoktur (0); yükseltme bir kez yapılır, kullanıcı sonra kapatırsa korunur.
        /// </summary>
        public int DefaultsRevision { get; set; }

        /// <summary>
        /// İzlenen / "bir daha gösterme" denen uygulama turunun sürümü (G36). Tur, bundan küçükse ilk açılışta kendiliğinden
        /// açılır. Tura yeni adımlar eklendiğinde CurrentTourVersion artırılırsa tur yeniden gösterilir.
        /// </summary>
        public int TourVersionSeen { get; set; }

        /// <summary>"Bu sürümde neler yeni" penceresinin en son gösterildiği sürüm (G63.2); yoksa null.</summary>
        [XmlElement("SonGosterilenSurum")] public string LastSeenVersion { get; set; }
        public const int CurrentTourVersion = 2;
        private const int CurrentDefaultsRevision = 1;

        /// <summary>"Birlikte aç (salt okunur)" açıklama penceresi bir daha gösterilmesin.</summary>
        public bool HideReadOnlyOpenInfo { get; set; }

        /// <summary>Kayıttan gelen değerleri geçerli aralığa çeker.</summary>
        public void Normalize()
        {
            // Eski sürümün varsayılanı dosyaya yazılmış olabilir; kullanıcı elle başka bir değer girdiyse dokunulmaz
            if (ConnectTimeoutMs < 1000 || Array.IndexOf(LegacyDefaultConnectTimeouts, ConnectTimeoutMs) >= 0)
                ConnectTimeoutMs = DefaultConnectTimeoutMs;
            if (MaxTerminalLines < MinTerminalLines) MaxTerminalLines = MinTerminalLines;
            if (MaxTerminalLines > MaxTerminalLinesLimit) MaxTerminalLines = MaxTerminalLinesLimit;
            TerminalZoom = ClampZoom(TerminalZoom);
            if (!Enum.IsDefined(typeof(RebootOption), GlobalRebootOption)) GlobalRebootOption = RebootOption.Reboot;
            List<string> gq = GlobalQuickCommands;
            string ga = GlobalQuickCommand;
            QuickCommandSet.Normalize(ref gq, ref ga);
            GlobalQuickCommands = gq;
            GlobalQuickCommand = ga;
            if (!Enum.IsDefined(typeof(ThemeMode), UiTheme)) UiTheme = ThemeMode.Dark;
            // Önceki sürümden geçiş: yalnız koyu / açık vardı
            if (ThemeCatalog.Find(UiThemeId) == null)
                UiThemeId = UiTheme == ThemeMode.Light ? ThemeCatalog.LightId : ThemeCatalog.DarkId;
            if (ThemeCustomizations == null) ThemeCustomizations = new List<ThemeCustomization>();
            ThemeCustomizations.RemoveAll(c => c == null || ThemeCatalog.Find(c.ThemeId) == null);
            LogToFile = false;   // sürekli kayıt kaldırıldı: anlık kayıt düğmeleri kullanılır
            if (DefaultsRevision < 1) Timestamp = true;   // eski varsayılan (kapalı) kaydedilmişti: bir kez açılır
            if (DefaultsRevision < CurrentDefaultsRevision) DefaultsRevision = CurrentDefaultsRevision;
            if (Transfer != null) Transfer.ApplyNewDefaults();
        }

        public ConnectionMonitorOptions Monitor { get; set; }
        /// <summary>Bilgisayardan karta yükleme (FTP + kartta copy/xcopy) ayarları.</summary>
        public TransferSettings Transfer { get; set; }

        [XmlIgnore]
        public string LineEndingChars
        {
            get
            {
                switch (LineEnding)
                {
                    case "CR": return "\r";
                    case "LF": return "\n";
                    case "NONE": return "";
                    default: return "\r\n";
                }
            }
        }
    }

    [XmlRoot("TelnetCards")]   // eski ad: mevcut config.xml dosyaları okunmaya devam etsin diye değiştirilmedi
    public sealed class AppConfig
    {
        public AppConfig()
        {
            Groups = new List<CardGroup>();
            Settings = new AppSettings();
            SerialPorts = new List<SerialPortProfile>();
        }

        [XmlArray("Groups"), XmlArrayItem("Group")] public List<CardGroup> Groups { get; set; }

        /// <summary>Seri sekmesindeki COM portlarının ayarları ve adları.</summary>
        [XmlArray("SeriPortlar"), XmlArrayItem("Port")] public List<SerialPortProfile> SerialPorts { get; set; }

        public bool ShouldSerializeSerialPorts() { return SerialPorts != null && SerialPorts.Count > 0; }
        public AppSettings Settings { get; set; }

        /// <summary>boot-kayitlari.xml'de olup kartı bulunamayan kayıtlar (G62.6): kaydedilirken aynen geri yazılır.</summary>
        [XmlIgnore] public List<CardBootRecords> UnattachedBootRecords { get; set; }
    }

    /// <summary>
    /// Yapılandırmayı kullanıcının bilgisayarında, %APPDATA%\TelnetCards\config.xml dosyasında saklar
    /// (projenin ilk sürümündeki gibi). Böylece yeni bir Vision sürümü indirilip başka bir klasörden
    /// çalıştırıldığında gruplar, kartlar ve ayarlar kaybolmaz; her sürüm aynı dosyayı kullanır.
    /// AppData'da dosya yoksa ilk açılışta eski konumlardaki (exe yanındaki Konfig klasörü, %APPDATA%\Kartograf)
    /// yapılandırma oraya kopyalanır; eskisi yedek olarak yerinde kalır.
    /// </summary>
    public static class ConfigStore
    {
        /// <summary>Bir önceki sürümün exe yanında kullandığı klasör (yalnız taşıma için okunur).</summary>
        public const string LegacyPortableFolderName = "Konfig";
        public const string FileName = "config.xml";

        private static string AppDataPath(string folder)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), folder, FileName);
        }

        /// <summary>Kalıcı yapılandırma dosyası: %APPDATA%\TelnetCards\config.xml.</summary>
        public static string AppDataConfigPath
        {
            get { return AppDataPath(AppInfo.DataFolder); }
        }

        /// <summary>Bir önceki sürümün exe yanındaki Konfig\config.xml dosyası.</summary>
        public static string LegacyPortablePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, LegacyPortableFolderName, FileName); }
        }

        /// <summary>Önceki sürümlerin kullandığı konumlar (yeniden eskiye).</summary>
        public static string[] LegacyPaths
        {
            get { return new[] { LegacyPortablePath, AppDataPath("Kartograf") }; }
        }

        /// <summary>
        /// Kullanılacak dosya: her zaman %APPDATA%\TelnetCards\config.xml.
        /// fallback=true ise bu klasöre yazılamıyor (ayarlar kaydedilemeyebilir).
        /// </summary>
        public static string ResolvePath(out bool fallback)
        {
            string path = AppDataConfigPath;
            fallback = !CanWrite(Path.GetDirectoryName(path));
            return path;
        }

        public static bool CanWrite(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".yazma-testi");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Dosya yoksa eski konumlardaki ilk yapılandırmayı kopyalar (taşımaz; eskisi yedek olarak kalır).
        /// Dosya varsa ama exe yanındaki Konfig\config.xml ondan DAHA YENİYSE (ilk sürümden kalma eski bir AppData
        /// dosyası + Konfig'li sürümde yapılmış güncel ayarlar) güncel olan alınır; AppData'daki eski dosya
        /// config.xml.onceki olarak yedeklenir. İlk kayıttan sonra AppData dosyası daha yeni olur, tekrar kopyalanmaz.
        /// </summary>
        public static string MigrateIfMissing(string path)
        {
            if (File.Exists(path))
            {
                string portable = LegacyPortablePath;
                try
                {
                    if (File.Exists(portable) &&
                        !string.Equals(Path.GetFullPath(portable), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) &&
                        File.GetLastWriteTimeUtc(portable) > File.GetLastWriteTimeUtc(path))
                    {
                        File.Copy(path, path + ".onceki", true);
                        File.Copy(portable, path, true);
                        return portable;
                    }
                }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical("yapılandırma taşıma " + portable, ex);
                }
                return null;
            }
            foreach (string old in LegacyPaths)
            {
                if (string.Equals(Path.GetFullPath(old), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if (!File.Exists(old)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.Copy(old, path);
                    return old;
                }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical("yapılandırma taşıma " + old, ex);
                }
            }
            return null;
        }

        // ---------- Üç dosya (G62.6) ----------
        // config.xml          : Vision'ın kendi ayarları (Settings, seri portlar)
        // kartlar.xml         : gruplar ve kartlar (boot ayarı kayıtları hariç)
        // boot-kayitlari.xml  : kartların kaydedilmiş boot ayarları
        // Bellekteki model değişmez (AppConfig.Groups → kartlar → BootRecords); yalnız diske üç dosya olarak yazılır. Her dosya
        // yalnız içeriği değişince yazılır: boot kayıtları dosyası ancak bir kayıt eklenince / değişince / silinince yazılır.

        public const string CardsFileName = "kartlar.xml";
        public const string BootRecordsFileName = "boot-kayitlari.xml";
        public const string BeforeSplitSuffix = ".tasinmadan-once";

        /// <summary>config.xml'in yanındaki kartlar dosyası.</summary>
        public static string CardsPath(string configPath) { return Path.Combine(Path.GetDirectoryName(configPath), CardsFileName); }

        /// <summary>config.xml'in yanındaki boot ayarı kayıtları dosyası.</summary>
        public static string BootRecordsPath(string configPath) { return Path.Combine(Path.GetDirectoryName(configPath), BootRecordsFileName); }

        /// <summary>Üç dosya: config.xml, kartlar.xml, boot-kayitlari.xml.</summary>
        public static string[] AllPaths(string configPath) { return new[] { configPath, CardsPath(configPath), BootRecordsPath(configPath) }; }

        // XmlAttributeOverrides ile oluşturulan serileştiriciler her seferinde yeni derleme üretir: bir kez oluşturulur
        private static readonly XmlSerializer FullSerializer = new XmlSerializer(typeof(AppConfig));
        private static readonly XmlSerializer SettingsSerializer = MakeSettingsSerializer();
        private static readonly XmlSerializer CardsSerializer = MakeCardsSerializer();
        private static readonly XmlSerializer BootSerializer = new XmlSerializer(typeof(BootRecordsFile));

        private static XmlSerializer MakeSettingsSerializer()
        {
            var o = new XmlAttributeOverrides();
            o.Add(typeof(AppConfig), "Groups", new XmlAttributes { XmlIgnore = true });
            return new XmlSerializer(typeof(AppConfig), o);
        }

        private static XmlSerializer MakeCardsSerializer()
        {
            var o = new XmlAttributeOverrides();
            o.Add(typeof(CardConfig), "BootRecords", new XmlAttributes { XmlIgnore = true });
            return new XmlSerializer(typeof(CardsFile), o);
        }

        /// <summary>
        /// Her dosyanın tek yedeği: bir önceki hali (dosya.onceki), dosya her yazıldığında eskisiyle güncellenir (G62.3).
        /// </summary>
        public const string PreviousSuffix = ".onceki";
        private const string OldDailyPrefix = ".yedek-";   // 1.12'nin ilk derlemelerindeki günlük yedekler (artık tutulmaz)

        private static bool SameBytes(byte[] data, string file)
        {
            try
            {
                if (!File.Exists(file)) return false;
                byte[] other = File.ReadAllBytes(file);
                return other.Length == data.Length && other.SequenceEqual(data);
            }
            catch { return false; }
        }

        /// <summary>1.12'nin ilk derlemelerinin bıraktığı günlük yedekleri (config.xml.yedek-2026-12-03 …) siler.</summary>
        public static void RemoveOldDailyBackups(string configPath)
        {
            try
            {
                string dir = Path.GetDirectoryName(configPath);
                if (!Directory.Exists(dir)) return;
                foreach (string p in AllPaths(configPath))
                    foreach (string f in Directory.GetFiles(dir, Path.GetFileName(p) + OldDailyPrefix + "*"))
                        try { File.Delete(f); } catch { }
            }
            catch (Exception ex) { ErrorText.LogTechnical("eski günlük yedekler", ex); }
        }

        /// <summary>Kurtarmada denenecek dosya: bir önceki hali (.onceki).</summary>
        public static List<string> RecoveryCandidates(string path)
        {
            return new List<string> { path + PreviousSuffix };
        }

        public static AppConfig Load(string path)
        {
            string from;
            bool failed;
            return LoadSafe(path, out from, out failed);
        }

        /// <summary>
        /// Üç dosyayı okur (G62.3, G62.6). Bir dosya o an başka bir süreç tarafından yazılıyorsa kısa aralıklarla yeniden
        /// denenir. Dosya yoksa ya da okunamıyorsa (bozuk dosya .bozuk olarak saklanır) o dosyanın yedekleri denenir: bir
        /// önceki hali (.onceki). recoveredFrom: yedekten gelen dosyaların adları (yoksa null).
        /// failed: dosyalardan biri okunamadı ve yedeği de yok.
        /// config.xml'de eski biçimdeki gruplar / kartlar / boot kayıtları varsa kartlar.xml ve boot-kayitlari.xml'e taşınır,
        /// geri okunarak doğrulanır, sonra config.xml'den silinir (eski config.xml .tasinmadan-once olarak saklanır).
        /// </summary>
        public static AppConfig LoadSafe(string path, out string recoveredFrom, out bool failed)
        {
            var recovered = new List<string>();
            failed = false;

            bool f1;
            AppConfig cfg = ReadPart<AppConfig>(path, FullSerializer, recovered, out f1,
                                                c => c.Groups != null && c.Groups.Count > 0 || c.Settings != null);
            bool f2;
            CardsFile cards = ReadPart<CardsFile>(CardsPath(path), CardsSerializer, recovered, out f2,
                                                  c => c.Groups != null && c.Groups.Count > 0);
            bool f3;
            BootRecordsFile boot = ReadPart<BootRecordsFile>(BootRecordsPath(path), BootSerializer, recovered, out f3,
                                                             b => b.Cards != null && b.Cards.Count > 0);
            failed = f1 || f2 || f3;
            recoveredFrom = recovered.Count > 0 ? string.Join(", ", recovered) : null;

            cfg = cfg ?? new AppConfig();
            List<CardGroup> legacy = cfg.Groups ?? new List<CardGroup>();
            bool hasLegacy = legacy.Count > 0;
            cfg.Groups = cards != null && cards.Groups != null ? cards.Groups : new List<CardGroup>();
            List<CardBootRecords> orphans = boot != null ? AttachBootRecords(cfg.Groups, boot.Cards) : new List<CardBootRecords>();
            if (hasLegacy) MergeGroups(cfg.Groups, legacy);   // config.xml'deki eski biçim (ya da eski bir sürümün eklediği kartlar)
            if (orphans.Count > 0) orphans = AttachBootRecords(cfg.Groups, orphans);
            foreach (CardBootRecords o in orphans)
                ErrorText.LogDetail("yapılandırma: " + o.Ip + " kartı bulunamadığı için " + o.Records.Count + " boot ayarı kaydı bağlanamadı (" +
                                    BootRecordsFileName + " içinde saklanmaya devam ediyor)", null);
            cfg.UnattachedBootRecords = orphans;   // kaybolmasın: bir sonraki kayıtta dosyaya aynen yazılır
            cfg = Prepare(cfg);

            if (hasLegacy && !f1) SplitLegacy(cfg, path);
            return cfg;
        }

        /// <summary>
        /// config.xml'deki eski biçimi üç dosyaya taşır: önce kartlar.xml ve boot-kayitlari.xml yazılır ve geri okunur; ikisi
        /// de doğruysa config.xml grupsuz yazılır. Bir adım başarısız olursa config.xml'e dokunulmaz (bir sonraki açılışta
        /// yeniden denenir).
        /// </summary>
        private static void SplitLegacy(AppConfig cfg, string path)
        {
            try
            {
                byte[] cardsBytes = Bytes(CardsSerializer, CardsFile.From(cfg));
                byte[] bootBytes = Bytes(BootSerializer, BootRecordsFile.From(cfg));
                WriteIfChanged(CardsPath(path), cardsBytes);
                WriteIfChanged(BootRecordsPath(path), bootBytes);
                if (!SameBytes(cardsBytes, CardsPath(path)) || !SameBytes(bootBytes, BootRecordsPath(path)))
                    throw new IOException("taşınan dosyalar geri okunamadı");
                // Geri okunup çözülebildiği de denetlenir
                bool e;
                if (TryRead<CardsFile>(CardsPath(path), CardsSerializer, false, out e) == null ||
                    TryRead<BootRecordsFile>(BootRecordsPath(path), BootSerializer, false, out e) == null)
                    throw new IOException("taşınan dosyalar çözülemedi");
                string keep = path + BeforeSplitSuffix;
                if (File.Exists(keep)) keep += "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Copy(path, keep);
                WriteIfChanged(path, Bytes(SettingsSerializer, cfg));
                ErrorText.LogDetail("yapılandırma: gruplar, kartlar ve boot ayarı kayıtları config.xml'den " + CardsFileName + " ve " +
                                    BootRecordsFileName + " dosyalarına taşındı (eski dosya: " + Path.GetFileName(keep) + ")", null);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("yapılandırma üç dosyaya taşınamadı (config.xml olduğu gibi kaldı)", ex);
            }
        }

        /// <summary>Eski biçimdeki grupları ekler: aynı adlı grup varsa kartları birleştirilir, aynı IP'li kart yeniden eklenmez.</summary>
        internal static void MergeGroups(List<CardGroup> into, List<CardGroup> from)
        {
            foreach (CardGroup g in from)
            {
                if (g == null) continue;
                CardGroup same = into.FirstOrDefault(x => string.Equals(x.Name, g.Name, StringComparison.Ordinal) && x.Port == g.Port);
                if (same == null) { into.Add(g); continue; }
                foreach (CardConfig c in g.Cards ?? new List<CardConfig>())
                {
                    CardConfig existing = same.Cards.FirstOrDefault(x => string.Equals(x.Ip, c.Ip, StringComparison.OrdinalIgnoreCase));
                    if (existing == null) { same.Cards.Add(c); continue; }
                    MergeRecords(existing, c.BootRecords);
                }
            }
        }

        private static void MergeRecords(CardConfig card, List<BootRecord> records)
        {
            if (records == null || records.Count == 0) return;
            if (card.BootRecords == null) card.BootRecords = new List<BootRecord>();
            foreach (BootRecord r in records)
                if (!card.BootRecords.Any(x => string.Equals(x.Name, r.Name, StringComparison.Ordinal))) card.BootRecords.Add(r);
        }

        /// <summary>
        /// boot-kayitlari.xml'deki kayıtları kartlara bağlar: önce grup adı + IP, bulunamazsa port + IP. Kartı bulunamayanlar
        /// döndürülür.
        /// </summary>
        private static List<CardBootRecords> AttachBootRecords(List<CardGroup> groups, List<CardBootRecords> entries)
        {
            var rest = new List<CardBootRecords>();
            foreach (CardBootRecords e in entries ?? new List<CardBootRecords>())
            {
                if (e == null || e.Records == null || e.Records.Count == 0) continue;
                CardConfig card = null;
                foreach (CardGroup g in groups)
                {
                    if (!string.Equals(g.Name, e.Group, StringComparison.Ordinal)) continue;
                    card = (g.Cards ?? new List<CardConfig>()).FirstOrDefault(c => string.Equals(c.Ip, e.Ip, StringComparison.OrdinalIgnoreCase));
                    if (card != null) break;
                }
                if (card == null)
                    foreach (CardGroup g in groups)
                    {
                        if (g.Port != e.Port) continue;
                        card = (g.Cards ?? new List<CardConfig>()).FirstOrDefault(c => string.Equals(c.Ip, e.Ip, StringComparison.OrdinalIgnoreCase));
                        if (card != null) break;
                    }
                if (card == null) { rest.Add(e); continue; }
                MergeRecords(card, e.Records);
            }
            return rest;
        }

        /// <summary>Bir dosyayı okur; okunamazsa yedeklerini dener (yeni kurulumda boş yedek alınmaz).</summary>
        private static T ReadPart<T>(string path, XmlSerializer serializer, List<string> recovered, out bool failed, Func<T, bool> hasContent) where T : class
        {
            failed = false;
            bool exists;
            T value = TryRead<T>(path, serializer, true, out exists);
            if (value != null) return value;
            foreach (string b in RecoveryCandidates(path))
            {
                bool e2;
                T c = TryRead<T>(b, serializer, false, out e2);
                if (c == null) continue;
                if (!exists && !hasContent(c)) continue;
                recovered.Add(Path.GetFileName(b));
                ErrorText.LogDetail("yapılandırma: " + path + (exists ? " okunamadı" : " bulunamadı") + "; yedekten geri yüklendi: " + b, null);
                return c;
            }
            failed = exists;
            return null;
        }

        private static T TryRead<T>(string path, XmlSerializer serializer, bool keepBroken, out bool exists) where T : class
        {
            exists = false;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                try
                {
                    // Başka bir Vision o an kaydediyorsa (sil + taşı) dosya kısa süre yok görünebilir
                    if (!File.Exists(path))
                    {
                        if (attempt < 3 && File.Exists(path + ".tmp")) { System.Threading.Thread.Sleep(150); continue; }
                        return null;
                    }
                    exists = true;
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        return (T)serializer.Deserialize(fs);
                }
                catch (IOException) { System.Threading.Thread.Sleep(150); }   // dosya o an kilitli: yeniden dene
                catch (Exception ex)
                {
                    // Bozuk dosya: saklanır (üzerine yazılmaz), yedekler denenir
                    ErrorText.LogTechnical("yapılandırma okunamadı " + path, ex);
                    if (keepBroken) { try { File.Copy(path, path + ".bozuk", true); } catch { } }
                    return null;
                }
            }
            return null;
        }

        private static AppConfig Prepare(AppConfig cfg)
        {
            if (cfg.Settings == null) cfg.Settings = new AppSettings();
            if (cfg.Settings.Monitor == null) cfg.Settings.Monitor = new ConnectionMonitorOptions();
            if (cfg.Settings.Transfer == null) cfg.Settings.Transfer = new TransferSettings();
            cfg.Settings.Normalize();
            if (cfg.Groups == null) cfg.Groups = new List<CardGroup>();
            foreach (var g in cfg.Groups)
            {
                if (g.Cards == null) g.Cards = new List<CardConfig>();
                g.LinkCards();
                foreach (CardConfig c in g.Cards) c.NormalizeQuickCommands();
            }
            return cfg;
        }

        /// <summary>
        /// Üç dosyaya kaydeder (G62.6); yalnız içeriği değişen dosya yazılır. Her yazmada önce geçici dosyaya yazılır, sonra
        /// yerine konur; bir önceki hâli dosya.onceki olarak saklanır (G62.3).
        /// </summary>
        public static void Save(AppConfig cfg, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Önce kartlar ve kayıtlar: config.xml'de eski biçim kalmışsa onlar yazılmadan config.xml'den silinmesin
            WriteIfChanged(CardsPath(path), Bytes(CardsSerializer, CardsFile.From(cfg)));
            WriteIfChanged(BootRecordsPath(path), Bytes(BootSerializer, BootRecordsFile.From(cfg)));
            WriteIfChanged(path, Bytes(SettingsSerializer, cfg));
        }

        private static byte[] Bytes(XmlSerializer serializer, object value)
        {
            using (var ms = new MemoryStream())
            {
                serializer.Serialize(ms, value);
                return ms.ToArray();
            }
        }

        /// <summary>İçerik aynıysa dokunmaz (false); değilse geçici dosya + yer değiştirme ile yazar, eskisini .onceki yapar.</summary>
        private static bool WriteIfChanged(string path, byte[] data)
        {
            if (SameBytes(data, path)) return false;
            string tmp = path + ".tmp";
            File.WriteAllBytes(tmp, data);
            if (File.Exists(path))
            {
                try { File.Copy(path, path + PreviousSuffix, true); } catch (Exception ex) { ErrorText.LogTechnical("yapılandırma önceki kopya " + path, ex); }
                File.Delete(path);
            }
            File.Move(tmp, path);
            return true;
        }
    }

    /// <summary>kartlar.xml: gruplar ve kartlar (boot ayarı kayıtları boot-kayitlari.xml'de; G62.6).</summary>
    [XmlRoot("Kartlar")]
    public sealed class CardsFile
    {
        public CardsFile() { Groups = new List<CardGroup>(); }

        [XmlArray("Groups"), XmlArrayItem("Group")] public List<CardGroup> Groups { get; set; }

        public static CardsFile From(AppConfig cfg) { return new CardsFile { Groups = cfg.Groups ?? new List<CardGroup>() }; }
    }

    /// <summary>boot-kayitlari.xml: kartların kaydedilmiş boot ayarları (G62.6). Kart, grup adı + port + IP ile bulunur.</summary>
    [XmlRoot("BootKayitlari")]
    public sealed class BootRecordsFile
    {
        public BootRecordsFile() { Cards = new List<CardBootRecords>(); }

        [XmlElement("Kart")] public List<CardBootRecords> Cards { get; set; }

        public static BootRecordsFile From(AppConfig cfg)
        {
            var f = new BootRecordsFile();
            foreach (CardGroup g in cfg.Groups ?? new List<CardGroup>())
                foreach (CardConfig c in g.Cards ?? new List<CardConfig>())
                    if (c.BootRecords != null && c.BootRecords.Count > 0)
                        f.Cards.Add(new CardBootRecords { Group = g.Name, Port = g.Port, Ip = c.Ip, Records = c.BootRecords });
            // Kartı bulunamayan kayıtlar silinmez (ör. kartlar.xml kaybolduysa kart yeniden eklenince geri bağlanır)
            if (cfg.UnattachedBootRecords != null) f.Cards.AddRange(cfg.UnattachedBootRecords);
            return f;
        }
    }

    public sealed class CardBootRecords
    {
        public CardBootRecords() { Records = new List<BootRecord>(); }

        [XmlAttribute("Grup")] public string Group { get; set; }
        [XmlAttribute("Port")] public int Port { get; set; }
        [XmlAttribute("Ip")] public string Ip { get; set; }
        [XmlElement("Kayit")] public List<BootRecord> Records { get; set; }
    }

    public static class IpUtil
    {
        /// <summary>Yalnızca dört bölümlü, geçerli IPv4 adreslerini kabul eder (ör. "10" gibi kısaltmaları reddeder).</summary>
        public static bool IsValidIPv4(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] parts = text.Trim().Split('.');
            if (parts.Length != 4) return false;
            foreach (string p in parts)
            {
                int v;
                if (p.Length == 0 || p.Length > 3 || !int.TryParse(p, out v) || v < 0 || v > 255) return false;
                foreach (char ch in p) if (ch < '0' || ch > '9') return false;
            }
            IPAddress ignored;
            return IPAddress.TryParse(text.Trim(), out ignored);
        }

        /// <summary>IP adresini 'offset' kadar ilerletir. Geçersizse ya da taşarsa null döner.</summary>
        public static string Increment(string ip, int offset)
        {
            if (!IsValidIPv4(ip)) return null;
            string[] p = ip.Trim().Split('.');
            long value = (long.Parse(p[0]) << 24) | (long.Parse(p[1]) << 16) | (long.Parse(p[2]) << 8) | long.Parse(p[3]);
            value += offset;
            if (value < 0 || value > 0xFFFFFFFFL) return null;
            return ((value >> 24) & 255) + "." + ((value >> 16) & 255) + "." + ((value >> 8) & 255) + "." + (value & 255);
        }
    }
}
