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
    /// Otomatik güncelleme (G61.8). Vision açılışta, pencere açılmadan önce paylaşılan güncelleme klasörüne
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
        public const string DefaultFolder = @"\\18.210.6.81\Vision\";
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

        /// <summary>
        /// Açılışta çağrılır (pencere açılmadan, Program.Main). Güncellendiyse true: Vision yeniden başlatılmıştır,
        /// çağıran hemen çıkmalıdır. Hiçbir hata dışarı sızmaz.
        /// </summary>
        public static bool RunAtStartup(string folder)
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            int cleaned = CleanupOld(appDir);
            if (cleaned > 0) ErrorText.LogDetail("güncelleme: önceki sürümden kalan " + cleaned + " dosya silindi", null);
            if (string.IsNullOrWhiteSpace(folder)) return false;   // config.xml'de boş: güncelleme kapalı
            if (IsUnder(appDir, folder))
            {
                // Vision doğrudan paylaşılan klasörden çalıştırılıyor: oradaki sürüm klasörlerine yazılmaz
                ErrorText.LogDetail("güncelleme: Vision güncelleme klasörünün içinden çalışıyor (" + appDir + "); atlandı", null);
                return false;
            }

            UpdateCandidate found;
            try
            {
                string host = UncHost(folder);
                if (host != null && !Reachable(host))
                {
                    ErrorText.LogDetail("güncelleme: " + folder + " ulaşılamadı (sunucu yanıt vermedi); atlandı", null);
                    return false;
                }
                Task<UpdateCandidate> scan = Task.Run(() => FindNewer(folder, CurrentVersion));
                if (!scan.Wait(ScanTimeoutMs))
                {
                    ErrorText.LogDetail("güncelleme: " + folder + " taraması zaman aşımına uğradı; atlandı", null);
                    return false;
                }
                found = scan.Result;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme: " + folder + " taranamadı", ex.GetBaseException());
                return false;
            }
            if (found == null) return false;

            using (var d = new UpdateDialog(found, CurrentVersion, appDir))
            {
                d.ShowDialog();
                if (!d.Succeeded) return false;
            }
            try
            {
                Process.Start(new ProcessStartInfo(Path.Combine(appDir, "Vision.exe")) { WorkingDirectory = appDir, UseShellExecute = false });
                return true;
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme: yeni sürüm başlatılamadı", ex);
                MessageBox.Show("Vision güncellendi ama yeniden başlatılamadı. Lütfen Vision'ı yeniden açın.\n\n" + ex.Message,
                                "Vision", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return true;   // eski sürüm dosyaları .eski: bu süreç devam etmesin
            }
        }
    }

    /// <summary>
    /// Güncelleme penceresi (G61.8): açılınca kendiliğinden güncellemeye başlar; bitince yalnız "Yeniden başlat"
    /// (kapatma düğmesi yok). Başarısızsa nedeni yazar, "Tamam" ile Vision eski sürümle açılır.
    /// </summary>
    internal sealed class UpdateDialog : Form
    {
        private readonly UpdateCandidate _found;
        private readonly string _appDir;
        private readonly Label _status;
        private readonly ProgressBar _bar;
        private readonly Button _button;
        private readonly LinkLabel _notes;
        private bool _done;

        public bool Succeeded { get; private set; }

        public UpdateDialog(UpdateCandidate found, Version current, string appDir)
        {
            _found = found;
            _appDir = appDir;
            Text = "Vision güncelleniyor";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ControlBox = false;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = Theme.Ui;
            ClientSize = new Size(460, 190);

            var title = Theme.MakeLabel("Vision " + Short(found.Version) + " yükleniyor", Theme.Title, Theme.Text);
            title.SetBounds(20, 18, 420, 28);
            var sub = Theme.MakeLabel("Kullandığınız sürüm: " + Short(current) + "  ·  Kaynak: " + found.Folder, Theme.UiSmall, Theme.TextMuted);
            sub.AutoSize = false;
            sub.AutoEllipsis = true;
            sub.SetBounds(20, 48, 420, 20);
            _bar = new ProgressBar { Minimum = 0, Maximum = 100 };
            _bar.SetBounds(20, 80, 420, 14);
            _status = Theme.MakeLabel("Yeni sürüm kopyalanıyor…", Theme.Ui, Theme.Text);
            _status.AutoSize = false;
            _status.SetBounds(20, 102, 420, 40);
            _notes = new LinkLabel { Text = "Neler yeni", AutoSize = true, Visible = false, LinkColor = Theme.Accent, ActiveLinkColor = Theme.Accent };
            _notes.Location = new Point(20, 152);
            _notes.LinkClicked += (s, e) => OpenNotes();
            _button = Theme.MakeButton("Yeniden başlat", Theme.ButtonKind.Primary);
            _button.SetBounds(300, 146, 140, 32);
            _button.Visible = false;
            _button.Click += (s, e) => Close();
            Controls.AddRange(new Control[] { title, sub, _bar, _status, _notes, _button });
        }

        private static string Short(Version v)
        {
            if (v == null) return "?";
            if (v.Revision > 0) return v.ToString(4);
            if (v.Build > 0) return v.ToString(3);
            return v.ToString(2);
        }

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

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_done) e.Cancel = true;   // güncelleme sürerken kapatılamaz (Alt+F4 dahil)
            base.OnFormClosing(e);
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Theme.ApplyDarkTitleBar(this);
            var progress = new Progress<int>(p => _bar.Value = Math.Max(0, Math.Min(100, p)));
            try
            {
                string staging = await Task.Run(() => AppUpdater.Stage(_found.Folder, _appDir, progress));
                _status.Text = "Dosyalar yerleştiriliyor…";
                await Task.Run(() => AppUpdater.Swap(staging, _appDir));
                Succeeded = true;
                ErrorText.LogDetail("güncelleme: " + AppUpdater.CurrentVersion + " → " + _found.Version + " (" + _found.Folder + ")", null);
                _bar.Value = 100;
                _status.Text = "Güncelleme tamamlandı. Vision yeni sürümle yeniden başlatılacak.";
                _notes.Visible = NotesPath != null;
                _button.Text = "Yeniden başlat";
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("güncelleme yapılamadı (" + _found.Folder + ")", ex);
                _status.ForeColor = Theme.Danger;
                _status.Text = "Güncelleme yapılamadı: " + ErrorText.Describe(ex) + "\nVision bu sürümle açılacak; bir sonraki açılışta yeniden denenir.";
                _button.Text = "Tamam";
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + 14);
                _button.Top += 14;
            }
            _done = true;
            _button.Visible = true;
            AcceptButton = _button;
            _button.Focus();
        }
    }
}
