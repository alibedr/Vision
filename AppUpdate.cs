using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>Paylaşılan klasörde bulunan, kullanılandan yeni sürüm (G61.8).</summary>
    public sealed class UpdateCandidate
    {
        public string Folder { get; set; }
        public Version Version { get; set; }
    }

    /// <summary>
    /// Otomatik güncelleme (G61.8; 1.12'den beri önce sorar — G62.4: ana pencere açıldıktan sonra arka planda bakılır,
    /// yeni sürüm varsa kullanıcıya sorulur). Vision paylaşılan güncelleme klasörüne
    /// (config.xml → GuncellemeKlasoru; yoksa <see cref="DefaultFolder"/> yazılır) bakar. Klasördeki "v1.12" gibi
    /// alt klasörlerden içindeki Vision.exe'nin dosya sürümü en yüksek olan, çalışan sürümden yeniyse:
    ///   1) yeni sürümün dosyaları Vision'ın klasöründe geçici bir klasöre kopyalanır (ağdan okuma; burada bir sorun
    ///      çıkarsa Vision'ın kendi dosyalarına dokunulmamıştır),
    ///   2) Vision'ın yeni sürümde de bulunan dosyalarının adı ".eski" yapılır (Windows çalışan exe / DLL'in adının
    ///      değiştirilmesine izin verir), yeni dosyalar yerlerine taşınır; bir adım başarısız olursa her şey geri alınır,
    ///   3) kullanıcıya yalnız "Yeniden başlat" seçeneği gösterilir, Vision yeni sürümle açılır,
    ///   4) bir sonraki açılışta ".eski" dosyalar silinir.
    /// "logs" klasörüne ve yeni sürümde olmayan dosyalara dokunulmaz. Kartlar, ayarlar ve geçmiş AppData'dadır.
    /// Klasöre ulaşılamazsa (ağ yok, sunucu kapalı) birkaç saniye içinde sessizce geçilir; ayrıntı hatalar.log'a.
    /// </summary>
    public static class AppUpdater
    {
        /// <summary>config.xml'de değer yoksa yazılan güncelleme klasörü.</summary>
        public const string DefaultFolder = @"\\18.210.6.81\HSEIR\Vision\";

        /// <summary>1.11 ve 1.12'nin ilk derlemelerindeki varsayılan klasör; config.xml'de bu yazıyorsa yenisiyle değiştirilir.</summary>
        public const string OldDefaultFolder = @"\\18.210.6.81\Vision\";

        /// <summary>
        /// Ayardaki klasör eski varsayılansa yeni varsayılanı döndürür, değilse olduğu gibi. Büyük / küçük harf ve sondaki "\"
        /// fark etmez (paylaşım adı Windows'ta "HSEIR" ya da "hseir" görünebilir; ikisi aynı klasördür).
        /// </summary>
        public static string MigrateFolder(string folder)
        {
            if (folder == null) return null;
            return SameFolder(folder, OldDefaultFolder) ? DefaultFolder : folder;
        }

        /// <summary>İki klasör yolu aynı mı (büyük / küçük harf ve sondaki ayırıcı fark etmez).</summary>
        public static bool SameFolder(string a, string b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.Trim().TrimEnd('\\', '/'), b.Trim().TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        public const string OldSuffix = ".eski";
        public const string StagingFolderName = "_guncelleme";
        public const string LogsFolderName = "logs";
        /// <summary>Sunucuya ulaşılabiliyor mu sınaması (SMB, 445) için en fazla bekleme.</summary>
        public const int ReachTimeoutMs = 1500;
        /// <summary>Klasörü tarama için en fazla bekleme (ulaşılabilen ama yavaş paylaşım).</summary>
        public const int ScanTimeoutMs = 5000;

        private static readonly Regex VersionFolder = new Regex(@"^v(\d+(?:\.\d+){0,3})$", RegexOptions.IgnoreCase);

        /// <summary>Çalışan Vision'ın sürümü (derleme özniteliği: 1.11 → 1.11.0.0).</summary>
        public static Version CurrentVersion
        {
            get { return Normalize(typeof(AppUpdater).Assembly.GetName().Version); }
        }

        /// <summary>Eksik parçaları 0 yapar (1.11 → 1.11.0.0) — karşılaştırma tutarlı olsun.</summary>
        public static Version Normalize(Version v)
        {
            if (v == null) return null;
            return new Version(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build), Math.Max(0, v.Revision));
        }

        /// <summary>Dosya sürümü metni ("1.12.0.0") → Version; okunamazsa null.</summary>
        public static Version ParseVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string t = text.Trim();
            int sp = t.IndexOfAny(new[] { ' ', ',' });
            if (sp > 0) t = t.Substring(0, sp);
            Version v;
            if (!Version.TryParse(t, out v))
            {
                int n;
                if (!int.TryParse(t, out n)) return null;
                v = new Version(n, 0);
            }
            return Normalize(v);
        }

        /// <summary>Bir sürüm klasöründeki Vision.exe'nin dosya sürümü; exe yoksa ya da okunamazsa null.</summary>
        public static Version ReadExeVersion(string folder)
        {
            try
            {
                string exe = Path.Combine(folder, "Vision.exe");
                if (!File.Exists(exe)) return null;
                return ParseVersion(FileVersionInfo.GetVersionInfo(exe).FileVersion);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme: sürüm okunamadı " + folder, ex);
                return null;
            }
        }

        /// <summary>
        /// Güncelleme klasöründe çalışan sürümden yeni olan en yüksek sürüm; yoksa null. Yalnız "v" ile başlayıp
        /// numarayla devam eden klasörlere bakılır ("v1.12_hazirlaniyor" gibi adlar atlanır); sürüm klasör adından
        /// değil içindeki Vision.exe'den okunur. Hiçbir zaman eski sürüme dönülmez.
        /// </summary>
        public static UpdateCandidate FindNewer(string root, Version current, Func<string, Version> readVersion = null)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return null;
            readVersion = readVersion ?? ReadExeVersion;
            current = Normalize(current);
            UpdateCandidate best = null;
            foreach (string dir in Directory.GetDirectories(root))
            {
                if (!VersionFolder.IsMatch(Path.GetFileName(dir))) continue;
                Version v = Normalize(readVersion(dir));
                if (v == null || (current != null && v <= current)) continue;
                if (best == null || v > best.Version) best = new UpdateCandidate { Folder = dir, Version = v };
            }
            return best;
        }

        /// <summary>Sürüm klasöründeki dosyalar (klasöre göre yollar). "logs" klasörü ve ".eski" dosyalar alınmaz.</summary>
        public static List<string> SourceFiles(string sourceDir)
        {
            string root = Path.GetFullPath(sourceDir).TrimEnd('\\', '/');
            var result = new List<string>();
            foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(root.Length).TrimStart('\\', '/');
                if (IsSkipped(rel)) continue;
                result.Add(rel);
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        private static bool IsSkipped(string rel)
        {
            string first = rel.Split('\\', '/')[0];
            return string.Equals(first, LogsFolderName, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(first, StagingFolderName, StringComparison.OrdinalIgnoreCase) ||
                   rel.EndsWith(OldSuffix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 1. adım: yeni sürümü Vision'ın klasöründe geçici klasöre kopyalar (ağdan okuma). Vision'ın dosyalarına
        /// dokunmaz; başarısız olursa geçici klasör silinir ve hata fırlatılır.
        /// </summary>
        public static string Stage(string sourceDir, string appDir, IProgress<int> progress = null)
        {
            string staging = Path.Combine(appDir, StagingFolderName);
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            Directory.CreateDirectory(staging);   // yazma izni yoksa burada anlaşılır
            try
            {
                List<string> files = SourceFiles(sourceDir);
                if (!files.Any(f => string.Equals(f, "Vision.exe", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Sürüm klasöründe Vision.exe yok: " + sourceDir);
                for (int i = 0; i < files.Count; i++)
                {
                    string src = Path.Combine(sourceDir, files[i]);
                    string dst = Path.Combine(staging, files[i]);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(src, dst, true);
                    if (new FileInfo(dst).Length != new FileInfo(src).Length)
                        throw new IOException("Kopya eksik: " + files[i]);
                    if (progress != null) progress.Report((i + 1) * 100 / files.Count);
                }
                return staging;
            }
            catch
            {
                TryDeleteDir(staging);
                throw;
            }
        }

        /// <summary>
        /// 2. adım: geçici klasördeki dosyaları Vision'ın klasörüne yerleştirir. Var olan dosyanın adı ".eski" yapılır,
        /// yenisi yerine taşınır. Bir adım başarısız olursa yapılanlar geri alınır (taşınan yeni dosyalar silinir,
        /// ".eski"ler eski adlarına döner) ve hata fırlatılır. Başarıda geçici klasör silinir.
        /// </summary>
        public static void Swap(string staging, string appDir)
        {
            List<string> files = SourceFiles(staging);
            var renamed = new List<string>();   // adı .eski yapılan hedefler
            var placed = new List<string>();    // yerine taşınan yeni dosyalar
            try
            {
                foreach (string rel in files)
                {
                    string target = Path.Combine(appDir, rel);
                    if (File.Exists(target))
                    {
                        string old = target + OldSuffix;
                        if (File.Exists(old)) File.Delete(old);   // önceki güncellemeden kalan (silinemiyorsa hata: geri alınır)
                        File.Move(target, old);
                        renamed.Add(target);
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Move(Path.Combine(staging, rel), target);
                    placed.Add(target);
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme: dosyalar yerleştirilemedi, geri alınıyor", ex);
                foreach (string p in placed) { try { File.Delete(p); } catch (Exception e2) { ErrorText.LogTechnical("güncelleme geri alma (sil) " + p, e2); } }
                foreach (string t in renamed)
                {
                    try { if (!File.Exists(t)) File.Move(t + OldSuffix, t); }
                    catch (Exception e3) { ErrorText.LogTechnical("güncelleme geri alma (ad) " + t, e3); }
                }
                throw;
            }
            TryDeleteDir(staging);
        }

        /// <summary>Önceki güncellemeden kalan ".eski" dosyaları ve yarım kalmış geçici klasörü siler (kilitliyse sonra).</summary>
        public static int CleanupOld(string appDir)
        {
            int n = 0;
            try
            {
                foreach (string f in Directory.GetFiles(appDir, "*" + OldSuffix, SearchOption.AllDirectories))
                {
                    try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); n++; }
                    catch { }   // bir önceki süreç henüz kapanmadıysa: bir sonraki açılışta
                }
                TryDeleteDir(Path.Combine(appDir, StagingFolderName));
            }
            catch (Exception ex) { ErrorText.LogTechnical("güncelleme: eski dosyalar temizlenemedi", ex); }
            return n;
        }

        private static void TryDeleteDir(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (Exception ex) { ErrorText.LogTechnical("güncelleme: geçici klasör silinemedi " + dir, ex); }
        }

        /// <summary>dir, root'un içinde mi (ya da kendisi mi)? Yollar karşılaştırılamazsa false.</summary>
        public static bool IsUnder(string dir, string root)
        {
            try
            {
                string d = Path.GetFullPath(dir).TrimEnd('\\', '/') + "\\";
                string r = Path.GetFullPath(root).TrimEnd('\\', '/') + "\\";
                return d.StartsWith(r, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        /// <summary>"\\\\18.210.6.81\\Vision\\" → "18.210.6.81"; UNC değilse null.</summary>
        public static string UncHost(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith(@"\\")) return null;
            string rest = path.Substring(2);
            int slash = rest.IndexOfAny(new[] { '\\', '/' });
            string host = slash >= 0 ? rest.Substring(0, slash) : rest;
            return host.Length > 0 ? host : null;
        }

        /// <summary>Sunucunun dosya paylaşımı (445) kısa sürede yanıt veriyor mu? Ağ yokken Windows'un uzun beklemesini önler.</summary>
        private static bool Reachable(string host)
        {
            try
            {
                using (var c = new TcpClient())
                {
                    Task t = c.ConnectAsync(host, 445);
                    return t.Wait(ReachTimeoutMs) && c.Connected;
                }
            }
            catch { return false; }
        }

        /// <summary>Güncelleme yapıldı: Vision kapanınca yeni sürüm başlatılır (Program.Main).</summary>
        public static bool RestartAfterExit { get; set; }

        /// <summary>
        /// Açılışta, pencere açılmadan (Program.Main): önceki güncellemeden kalanlar silinir; Vision bir güncellemeden sonra
        /// yeniden başlatıldıysa ("--bekle=pid") eski süreç kapanana kadar beklenir — iki Vision aynı anda config.xml'e
        /// dokunmasın (G62.3).
        /// </summary>
        public static void PrepareAtStartup(string[] args)
        {
            foreach (string a in args ?? new string[0])
            {
                if (!a.StartsWith("--bekle=", StringComparison.Ordinal)) continue;
                int pid;
                if (!int.TryParse(a.Substring(8), out pid)) continue;
                try { using (Process p = Process.GetProcessById(pid)) p.WaitForExit(15000); }
                catch { }   // süreç zaten kapanmış
            }
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            int cleaned = CleanupOld(appDir);
            if (cleaned > 0) ErrorText.LogDetail("güncelleme: önceki sürümden kalan " + cleaned + " dosya silindi", null);
        }

        /// <summary>Vision kapandıktan sonra (Program.Main): güncelleme yapıldıysa yeni sürümü başlatır.</summary>
        public static void RestartIfRequested()
        {
            if (!RestartAfterExit) return;
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            try
            {
                Process.Start(new ProcessStartInfo(Path.Combine(appDir, "Vision.exe"), "--bekle=" + Process.GetCurrentProcess().Id)
                { WorkingDirectory = appDir, UseShellExecute = false });
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme: yeni sürüm başlatılamadı", ex);
                MessageBox.Show("Vision güncellendi ama yeniden başlatılamadı. Lütfen Vision'ı yeniden açın.\n\n" + ex.Message,
                                "Vision", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>Bir arama sonucu: bulunan daha yeni sürüm (yoksa null) ya da klasöre bakılamadıysa nedeni.</summary>
        internal sealed class SearchResult
        {
            public UpdateCandidate Found;
            public string Problem;   // null: klasöre bakıldı
        }

        /// <summary>
        /// Güncelleme klasöründe daha yeni sürüm arar (arka planda; sunucu cevap vermezse ya da tarama uzarsa beklemeden
        /// vazgeçer, nedeni hatalar.log'a yazılır).
        /// </summary>
        internal static Task<SearchResult> SearchAsync(string folder)
        {
            return Task.Run(() =>
            {
                if (string.IsNullOrWhiteSpace(folder)) return new SearchResult { Problem = "güncelleme klasörü ayarlanmamış (güncelleme kapalı)" };
                string appDir = AppDomain.CurrentDomain.BaseDirectory;
                if (IsUnder(appDir, folder))
                {
                    ErrorText.LogDetail("güncelleme: Vision güncelleme klasörünün içinden çalışıyor (" + appDir + "); atlandı", null);
                    return new SearchResult { Problem = "Vision güncelleme klasörünün içinden çalışıyor" };
                }
                string host = UncHost(folder);
                if (host != null && !Reachable(host))
                {
                    ErrorText.LogDetail("güncelleme: " + folder + " ulaşılamadı (sunucu yanıt vermedi); atlandı", null);
                    return new SearchResult { Problem = "güncelleme klasörüne ulaşılamadı (" + folder + ")" };
                }
                Task<UpdateCandidate> scan = Task.Run(() => FindNewer(folder, CurrentVersion));
                if (!scan.Wait(ScanTimeoutMs))
                {
                    ErrorText.LogDetail("güncelleme: " + folder + " taraması zaman aşımına uğradı; atlandı", null);
                    return new SearchResult { Problem = "güncelleme klasörü zamanında cevap vermedi (" + folder + ")" };
                }
                return new SearchResult { Found = scan.Result };
            });
        }

        /// <summary>
        /// Güncelle / Şimdi değil penceresini gösterir (G62.4). Güncellendiyse Vision kapanır ve yeni sürümle açılır (true).
        /// </summary>
        internal static bool Offer(Form owner, UpdateCandidate found)
        {
            if (found == null || owner == null || owner.IsDisposed) return false;
            using (var d = new UpdateDialog(found, CurrentVersion, AppDomain.CurrentDomain.BaseDirectory))
            {
                d.ShowDialog(owner);
                if (!d.Succeeded) return false;
            }
            RestartAfterExit = true;
            owner.Close();   // ayarlar kaydedilir; Program.Main yeni sürümü başlatır
            if (!owner.IsDisposed && owner.Visible)
                MessageBox.Show(owner, "Vision güncellendi. Kapattığınızda yeni sürümle yeniden açılacak.", "Vision",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        /// <summary>Sürümü kısa yazar: 1.13, 1.12.1.</summary>
        internal static string Short(Version v)
        {
            if (v == null) return "?";
            if (v.Revision > 0) return v.ToString(4);
            if (v.Build > 0) return v.ToString(3);
            return v.ToString(2);
        }
    }

    /// <summary>
    /// Yeni sürüm denetimi (G62.4, G63.1). Açılışta bakılır; bulunursa sorulur. Vision açık kaldıkça günde bir kez yeniden
    /// bakılır; bulunursa yalnız Yardım düğmesinde bildirim noktası yanar ve menüde "Yeni sürüm var" satırı çıkar (pencere
    /// açılmaz, işi bölmez). "Güncellemeleri denetle" ile elle de bakılır.
    /// </summary>
    internal sealed class UpdateWatcher : IDisposable
    {
        /// <summary>Açık kalan Vision'ın yeniden bakma aralığı.</summary>
        public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

        private readonly Form _owner;
        private readonly Func<string> _folder;
        private readonly Timer _timer = new Timer { Interval = 10 * 60 * 1000 };   // 10 dk'da bir "24 saat doldu mu?"
        private DateTime _lastCheckUtc = DateTime.MinValue;
        private bool _checking;

        /// <summary>Bulunan, henüz kurulmamış yeni sürüm (yoksa null).</summary>
        public UpdateCandidate Available { get; private set; }

        /// <summary>Available değişti (Yardım düğmesi ve menü yenilenir).</summary>
        public event Action Changed;

        public UpdateWatcher(Form owner, Func<string> folder)
        {
            _owner = owner;
            _folder = folder;
            _timer.Tick += async (s, e) =>
            {
                if (DateTime.UtcNow - _lastCheckUtc >= Interval) await CheckAsync(false, false);
            };
        }

        /// <summary>Açılıştaki denetim: bulunursa sorulur; sonra günlük denetim başlar.</summary>
        public async void Start()
        {
            await CheckAsync(true, false);
            _timer.Start();
        }

        /// <summary>
        /// Klasöre bakar. ask: bulunursa Güncelle / Şimdi değil sorulur. manual: "Güncellemeleri denetle" — sonuç ne olursa
        /// olsun kullanıcıya söylenir.
        /// </summary>
        public async Task CheckAsync(bool ask, bool manual)
        {
            if (_checking) return;
            _checking = true;
            try
            {
                AppUpdater.SearchResult r = await AppUpdater.SearchAsync(_folder());
                _lastCheckUtc = DateTime.UtcNow;
                if (_owner.IsDisposed) return;
                if (r.Problem == null && !SameCandidate(r.Found, Available))
                {
                    Available = r.Found;
                    Action h = Changed;
                    if (h != null) h();
                }
                if (r.Found != null && (ask || manual)) { AppUpdater.Offer(_owner, r.Found); return; }
                if (!manual) return;
                string current = AppUpdater.Short(AppUpdater.CurrentVersion);
                if (r.Problem != null)
                    ChoiceDialog.Ask(_owner, "Güncellemeleri denetle", "Güncelleme denetlenemedi.",
                        "Neden: " + r.Problem + ".\n\nVision " + current + " ile çalışmaya devam edebilirsiniz; bir sonraki açılışta yeniden bakılır.",
                        new[] { "Tamam" }, 0, -1);
                else
                    ChoiceDialog.Ask(_owner, "Güncellemeleri denetle", "Vision güncel.",
                        "Kullandığınız sürüm: " + current + ". Güncelleme klasöründe daha yeni bir sürüm yok.",
                        new[] { "Tamam" }, 0, -1);
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme denetimi", ex.GetBaseException());
            }
            finally { _checking = false; }
        }

        /// <summary>Menüdeki "Yeni sürüm var — Güncelle…": bulunan sürüm için pencere açılır.</summary>
        public void OfferAvailable()
        {
            if (Available != null) AppUpdater.Offer(_owner, Available);
        }

        private static bool SameCandidate(UpdateCandidate a, UpdateCandidate b)
        {
            if (a == null || b == null) return a == b;
            return a.Version == b.Version && string.Equals(a.Folder, b.Folder, StringComparison.OrdinalIgnoreCase);
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Dispose();
        }
    }

    /// <summary>
    /// Güncelleme penceresi (G62.4): önce sorar — "Vision 1.13 hazır (sizdeki 1.12). Şimdi güncellensin mi?" Güncelle:
    /// ilerleme çubuğuyla dosyalar yüklenir (bu sırada kapatılamaz), bitince pencere kendiliğinden kapanır ve Vision yeni
    /// sürümle yeniden açılır. Şimdi değil: bu sürümle devam edilir. Başarısızsa nedeni yazar, Vision bu sürümle sürer.
    /// </summary>
    internal sealed class UpdateDialog : Form
    {
        private readonly UpdateCandidate _found;
        private readonly string _appDir;
        private readonly Label _status;
        private readonly ProgressBar _bar;
        private readonly Button _update;
        private readonly Button _later;
        private readonly LinkLabel _notes;
        private bool _working;

        public bool Succeeded { get; private set; }

        public UpdateDialog(UpdateCandidate found, Version current, string appDir)
        {
            _found = found;
            _appDir = appDir;
            Text = "Vision güncellemesi";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = Theme.Ui;
            ClientSize = new Size(480, 200);

            var title = Theme.MakeLabel("Vision " + Short(found.Version) + " hazır", Theme.Title, Theme.Text);
            title.SetBounds(20, 18, 440, 30);
            var sub = Theme.MakeLabel("Kullandığınız sürüm: " + Short(current) + ". Şimdi güncellensin mi?", Theme.Ui, Theme.TextMuted);
            sub.AutoSize = false;
            sub.SetBounds(20, 52, 440, 22);
            _bar = new ProgressBar { Minimum = 0, Maximum = 100, Visible = false };
            _bar.SetBounds(20, 84, 440, 14);
            _status = Theme.MakeLabel("Güncelleme birkaç saniye sürer; bitince Vision kendiliğinden kapanıp yeni sürümle açılır. Kartlarınız ve ayarlarınız değişmez.",
                                      Theme.UiSmall, Theme.TextMuted);
            _status.AutoSize = false;
            _status.SetBounds(20, 104, 440, 40);
            _notes = new LinkLabel { Text = "Neler yeni", AutoSize = true, LinkColor = Theme.Accent, ActiveLinkColor = Theme.Accent, Visible = NotesPath != null };
            _notes.Location = new Point(20, 160);
            _notes.LinkClicked += (s, e) => OpenNotes();
            _update = Theme.MakeButton("Güncelle", Theme.ButtonKind.Primary);
            _update.SetBounds(340, 152, 120, 32);
            _later = Theme.MakeButton("Şimdi değil", Theme.ButtonKind.Secondary);
            _later.SetBounds(212, 152, 120, 32);
            _update.Click += async (s, e) => await RunAsync();
            _later.Click += (s, e) => Close();
            AcceptButton = _update;
            CancelButton = _later;
            Controls.AddRange(new Control[] { title, sub, _bar, _status, _notes, _later, _update });
        }

        private static string Short(Version v) { return AppUpdater.Short(v); }

        private string NotesPath
        {
            get
            {
                foreach (string n in new[] { "SurumNotlari.md", "SurumNotlari.txt" })
                {
                    string p = Path.Combine(_found.Folder, n);
                    try { if (File.Exists(p)) return p; } catch { }
                }
                return null;
            }
        }

        private void OpenNotes()
        {
            try { Process.Start(new ProcessStartInfo(NotesPath) { UseShellExecute = true }); }
            catch (Exception ex) { ErrorText.LogTechnical("güncelleme: sürüm notları açılamadı", ex); }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Theme.ApplyDarkTitleBar(this);
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_working) e.Cancel = true;   // dosyalar yazılırken kapatılamaz (Alt+F4 dahil)
            base.OnFormClosing(e);
        }

        private async Task RunAsync()
        {
            _working = true;
            ControlBox = false;
            _update.Visible = _later.Visible = false;
            _bar.Visible = true;
            _status.ForeColor = Theme.Text;
            _status.Text = "Yeni sürüm kopyalanıyor…";
            var progress = new Progress<int>(p => _bar.Value = Math.Max(0, Math.Min(100, p)));
            try
            {
                string staging = await Task.Run(() => AppUpdater.Stage(_found.Folder, _appDir, progress));
                _status.Text = "Dosyalar yerleştiriliyor…";
                await Task.Run(() => AppUpdater.Swap(staging, _appDir));
                Succeeded = true;
                ErrorText.LogDetail("güncelleme: " + AppUpdater.CurrentVersion + " → " + _found.Version + " (" + _found.Folder + ")", null);
                _bar.Value = 100;
                _status.Text = "Güncelleme tamamlandı. Vision yeniden başlatılıyor…";
                await Task.Delay(900);
                _working = false;
                Close();
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme yapılamadı (" + _found.Folder + ")", ex);
                _working = false;
                ControlBox = true;
                _bar.Visible = false;
                _status.ForeColor = Theme.Danger;
                _status.Text = "Güncelleme yapılamadı: " + ErrorText.Describe(ex) + "  Vision bu sürümle devam ediyor; bir sonraki açılışta yeniden sorulur.";
                _later.Text = "Tamam";
                _later.Visible = true;
                _later.Left = _update.Left;
                AcceptButton = _later;
                _later.Focus();
            }
        }
    }
}
