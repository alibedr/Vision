using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Uygulama kabuğu: solda Kart Gezgini, sağda üst araç çubuğu + kart ızgarası, altta durum çubuğu.
    /// Kart oturumlarının (bağlantıların) sahibi burasıdır; görünümler açılıp kapansa da oturumlar yaşar.
    /// Her kartın üç durumu ayrıdır: yapılandırma (_config), bağlantı (CardSession.State), görünüm (_grid).
    /// Bağlantı işlemleri görünümü, görünüm işlemleri bağlantıyı değiştirmez.
    /// </summary>
    public sealed class MainForm : Form
    {
        private readonly string _configPath;
        /// <summary>%APPDATA% yapılandırma klasörüne yazılamadıysa durum çubuğunda gösterilecek not.</summary>
        private readonly string _configNote;
        private readonly AppConfig _config;
        private readonly Dictionary<CardConfig, CardSession> _sessions = new Dictionary<CardConfig, CardSession>();

        private readonly SplitContainer _split = new SplitContainer();
        private readonly CardExplorer _explorer;
        private readonly CardGrid _grid = new CardGrid { Dock = DockStyle.Fill };
        private readonly Label _workspaceTitle = Theme.MakeLabel("Telnet", Theme.Title, Theme.Text);
        private readonly Label _workspaceSub = Theme.MakeLabel("", Theme.UiSmall, Theme.TextMuted);
        private readonly ComboBox _lineEnd = new DarkComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 158 };

        /// <summary>Satır sonu seçeneği: kutuda kısa ad, açılan listede Türkçe açıklama gösterilir.</summary>
        private sealed class LineEndingOption
        {
            public string Short;     // kutuda görünen
            public string Detail;    // listede görünen açıklama
            public string Hint;      // ne zaman seçilir
            public override string ToString() { return Short; }
        }

        private static readonly LineEndingOption[] LineEndingOptions =
        {
            new LineEndingOption { Short = "CR+LF  (varsayılan)", Detail = "CR+LF  —  Satır başı + Yeni satır  (\\r\\n)", Hint = "Varsayılan. Telnet standardı; çoğu cihaz bununla çalışır." },
            new LineEndingOption { Short = "CR", Detail = "CR  —  Yalnız Satır başı  (\\r)", Hint = "Her Enter'da iki istem (->) geliyorsa bunu seçin." },
            new LineEndingOption { Short = "LF", Detail = "LF  —  Yalnız Yeni satır  (\\n)", Hint = "Linux/Unix tarzı cihazlar; komut gidip çalışmıyorsa deneyin." },
            new LineEndingOption { Short = "Yok", Detail = "Yok  —  Hiçbir şey ekleme", Hint = "Yazılan metin olduğu gibi gider (satır sonu eklenmez)." },
        };
        private readonly CheckBox _timestamp = new ToggleSwitch { Text = "Zaman damgası" };
        private readonly CheckBox _separate = new ToggleSwitch { Text = "Dönüş değerlerini ayır" };
        // Ortak terminal yakınlaştırması: [−] [%100] [+]
        private readonly IconButton _zoomOut = new IconButton(IconKind.Minus, IconTone.Ghost) { IconSize = 14 };
        private readonly IconButton _zoomIn = new IconButton(IconKind.Plus, IconTone.Ghost) { IconSize = 14 };
        private readonly IconButton _zoomReset = new IconButton(IconKind.None, IconTone.Ghost);
        private readonly NumericUpDown _maxLines = new NumericUpDown
        {
            Minimum = AppSettings.MinTerminalLines,
            Maximum = AppSettings.MaxTerminalLinesLimit,
            Increment = 500,
            Width = 76,
            ThousandsSeparator = true,
        };
        private readonly Button _closeAllBtn = Theme.MakeButton("Tümünü kapat", IconKind.Close, Theme.ButtonKind.Ghost);
        private readonly Button _accountsBtn = Theme.MakeButton("Kullanıcı Hesapları", IconKind.User, Theme.ButtonKind.Ghost);
        private readonly Label _statusLeft = new GlyphLabel { Font = Theme.UiSmall, ForeColor = Theme.TextMuted, AutoSize = true, BackColor = Color.Transparent };
        private readonly Label _statusRight = Theme.MakeLabel("", Theme.UiSmall, Theme.TextFaint);
        private readonly Label _signature = Theme.MakeLabel(AppInfo.Signature, Theme.UiSmall, Theme.TextMuted);
        private readonly Timer _uiTimer = new Timer { Interval = 40 };
        private readonly GlobalCommandBar _globalBar;
        private readonly FileExplorerView _fileExplorer;
        private readonly ConnectionMonitor _monitor;
        // İzleyicinin zamanlayıcı iş parçacığından güvenle okuyabilmesi için oturumların değişmez kopyası
        private volatile CardSession[] _sessionSnapshot = new CardSession[0];
        private readonly Panel _workspaceHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Window };
        private readonly TabStripButton _workspaceTab = new TabStripButton("Telnet", IconKind.Terminal);   // iç adı: çalışma alanı (Workspace)
        private readonly IconButton _sidebarToggle = new IconButton(IconKind.SidebarHide, IconTone.Ghost) { Inset = 5, IconSize = 18, TabStop = false };
        private readonly TabStripButton _filesTab = new TabStripButton("Kart Dosya Gezgini", IconKind.Folder);
        private readonly TabStripButton _commandsTab = new TabStripButton("Komut Kütüphanesi", IconKind.Book);
        private readonly CommandLibraryView _commandLibrary;
        private readonly TabStripButton _sentinelTab = new TabStripButton("Sentinel", IconKind.Pulse);
        private readonly SentinelView _sentinelView;
        // Seri Kanal sekmesi: COM portlarından karta doğrudan bağlantı; telnet altyapısından bağımsız
        private readonly TabStripButton _serialTab = new TabStripButton("Seri Kanal", IconKind.SerialPort);   // 1.11: "Seri" → "Seri Kanal" (G61.4)
        private readonly SerialView _serialView;
        private MainTab _activeTab = MainTab.Workspace;

        private enum MainTab { Workspace, Files, Commands, Sentinel, Serial }
        private volatile bool _statesDirty = true;

        public MainForm()
        {
            bool fallback;
            _configPath = ConfigStore.ResolvePath(out fallback);
            ConfigStore.MigrateIfMissing(_configPath);   // exe yanındaki eski Konfig\config.xml ilk açılışta %APPDATA%'ya kopyalanır
            string recoveredFrom;
            bool readFailed;
            _config = ConfigStore.LoadSafe(_configPath, out recoveredFrom, out readFailed);
            if (recoveredFrom != null)
            {
                // config.xml okunamadı / yoktu: yedekten geri gelindi, hemen kaydedilir (G62.3)
                _configNote = "Ayarlar okunamadı; yedekten geri yüklendi (" + System.IO.Path.GetFileName(recoveredFrom) + ")";
                try { ConfigStore.Save(_config, _configPath); } catch (Exception ex) { ErrorText.LogTechnical("yedekten geri yükleme kaydı", ex); }
            }
            else if (readFailed) _configNote = "Ayarlar okunamadı (okunamayan dosya .bozuk olarak saklandı) ve yedek bulunamadı";
            if (fallback) _configNote = "Ayarlar kaydedilemiyor (%APPDATA%\\" + AppInfo.DataFolder + " klasörüne yazılamadı)";
            // FTP bilgisi artık her karttan otomatik alınır: eski sürümlerde elle girilmiş parola dosyada tutulmaz
            if (_config.Settings.Transfer != null) _config.Settings.Transfer.ClearLegacyCredentials();

            Text = AppInfo.Name;   // geliştirici adı Hakkında'da ve durum çubuğunda yazar (G33.1)
            if (Theme.AppIcon != null) Icon = Theme.AppIcon;
            Size = new Size(1360, 820);
            MinimumSize = new Size(900, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            Font = Theme.Ui;
            KeyPreview = true;

            _explorer = new CardExplorer(_config.Groups, StateOf, IsOpen) { Dock = DockStyle.Fill };
            // Genel komut çubuğunun hedefi: yalnız çalışma alanında açık olan kartlar
            _globalBar = new GlobalCommandBar(() => _grid.Views.Select(v => v.Session).ToList(), _config.Settings, SaveConfig) { Dock = DockStyle.Bottom };
            // Dosya gezgini kartların MEVCUT oturumlarını kullanır (GetSession); ayrı bağlantı açmaz
            _fileExplorer = new FileExplorerView(() => _config.Groups.SelectMany(g => g.Cards).ToList(), GetSession, _config.Settings, SaveConfig)
            {
                Dock = DockStyle.Fill,
                Visible = false,
            };
            // Komut kütüphanesi exe'ye gömülü (Komutlar\Komutlar.xml kaynağı); uygulamadan değiştirilemez
            _commandLibrary = new CommandLibraryView(CommandLibrary.Embedded())   // gömülü, salt okunur
            {
                Dock = DockStyle.Fill,
                Visible = false,
            };
            // Kütüphaneden "Karta aktar": komut seçilen kartın (ya da genel çubuğun) komut satırına yazılır, gönderilmez
            _commandLibrary.EnableTransfer(() => _config.Groups, StateOf, TransferCommandToCard, TransferCommandToAll);
            // Sentinel: kartın içindeki web sunucusunun sayfası uygulama içinde (yalnız var olan oturumlar; yeni bağlantı açmaz)
            _sentinelView = new SentinelView(() => _config.Groups.SelectMany(g => g.Cards).ToList(), FindSession)
            {
                Dock = DockStyle.Fill,
                Visible = false,
            };
            _serialView = new SerialView(() => _config.SerialPorts ?? (_config.SerialPorts = new List<SerialPortProfile>()), SaveConfig)
            {
                Dock = DockStyle.Fill,
                Visible = false,
            };
            BuildLayout();
            LoadSettingsToUi();
            WireEvents();
            _grid.ApplyZoom(_config.Settings.TerminalZoom);
            UpdateZoomUi();

            // Periyodik bağlantı izleme: tek zamanlayıcı, tüm kartlar (yeni bağlantı açmaz)
            _monitor = new ConnectionMonitor(() => _sessionSnapshot, _config.Settings.Monitor.MonitorTickMs);

            _uiTimer.Tick += (s, e) => OnUiTick();
            _uiTimer.Start();
        }

        // ---------- Yerleşim ----------

        private void BuildLayout()
        {
            _split.Dock = DockStyle.Fill;
            _split.FixedPanel = FixedPanel.Panel1;
            _split.SplitterWidth = 3;
            _split.BackColor = Theme.Border;
            _split.Panel1.BackColor = Theme.Sidebar;
            _split.Panel2.BackColor = Theme.Window;
            _split.Panel1.Controls.Add(_explorer);
            // Sekmeye göre değişen sol menü: Seri sekmesinde seri portlar, Sentinel'de bağlı kartlar (ApplySidebar)
            _serialView.Sidebar.Visible = false;
            _sentinelView.Sidebar.Visible = false;
            _commandLibrary.Sidebar.Visible = false;
            _split.Panel1.Controls.Add(_serialView.Sidebar);
            _split.Panel1.Controls.Add(_sentinelView.Sidebar);
            _split.Panel1.Controls.Add(_commandLibrary.Sidebar);
            _commandLibrary.SidebarNeeded = () => { if (_activeTab == MainTab.Commands && _split.Panel1Collapsed) SetSidebarCollapsed(false); };

            // Çalışma alanı üst çubuğu
            var bar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Theme.Surface };
            _workspaceTitle.Location = new Point(18, 8);
            _workspaceSub.Location = new Point(19, 32);

            var options = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                BackColor = Theme.Surface,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            var lineLabel = Theme.MakeLabel("Satır sonu (Enter)", Theme.Ui, Theme.TextMuted);
            lineLabel.Margin = new Padding(0, 8, 4, 0);
            Theme.StyleCombo(_lineEnd);
            _lineEnd.Items.AddRange(LineEndingOptions);
            _lineEnd.DrawMode = DrawMode.OwnerDrawFixed;
            _lineEnd.ItemHeight = 20;
            _lineEnd.DropDownWidth = 600;
            _lineEnd.DrawItem += LineEnd_DrawItem;
            ((DarkComboBox)_lineEnd).ClosedText = o => ((LineEndingOption)o).Short;
            _lineEnd.Margin = new Padding(0, 4, 12, 0);
            foreach (var cb in new[] { _timestamp, _separate })
            {
                Theme.StyleCheck(cb);
                cb.Margin = new Padding(0, 5, 14, 0);
            }
            _closeAllBtn.Size = new Size(124, 30);
            _accountsBtn.Size = new Size(166, 30);
            _accountsBtn.Margin = new Padding(0, 1, 0, 0);
            _accountsBtn.Click += (s, e) => ShowLoginAccounts();
            var maxLinesLabel = Theme.MakeLabel("Satır sınırı", Theme.Ui, Theme.TextMuted);
            maxLinesLabel.Margin = new Padding(2, 8, 4, 0);
            Theme.StyleNumeric(_maxLines);
            _maxLines.Margin = new Padding(0, 4, 12, 0);
            _closeAllBtn.Margin = new Padding(0, 1, 0, 0);
            // Gruplar arasında ince ayraç: [satır sonu] | [zaman damgası · dönüş değerleri] | [satır sınırı] | [yazı] | [tümünü kapat]
            Func<Control> sep = () => new Panel { Width = 1, Height = 22, BackColor = Theme.Border, Margin = new Padding(4, 6, 16, 0) };
            var zoomLabel = Theme.MakeLabel("Yazı", Theme.Ui, Theme.TextMuted);
            zoomLabel.Margin = new Padding(0, 8, 2, 0);
            _zoomOut.Size = _zoomIn.Size = new Size(26, 28);
            _zoomReset.Size = new Size(50, 28);
            _zoomReset.Font = Theme.Ui;
            _zoomOut.Margin = _zoomIn.Margin = _zoomReset.Margin = new Padding(0, 2, 0, 0);
            _zoomIn.Margin = new Padding(0, 2, 12, 0);
            options.Controls.AddRange(new Control[] { lineLabel, _lineEnd, sep(), _timestamp, _separate, sep(), maxLinesLabel, _maxLines, sep(), zoomLabel, _zoomOut, _zoomReset, _zoomIn, sep(), _accountsBtn, sep(), _closeAllBtn });

            var tips = new DarkToolTip();
            tips.SetToolTip(_lineEnd,
                "Enter'a basınca komutun sonuna eklenip karta gönderilen görünmez karakter.\n\n" +
                "CR+LF (varsayılan): Satır başı + Yeni satır (\\r\\n) — telnet standardı, çoğu cihaz.\n" +
                "CR: Yalnız Satır başı (\\r) — her Enter'da iki istem geliyorsa seçin.\n" +
                "LF: Yalnız Yeni satır (\\n) — Linux/Unix tarzı cihazlar.\n" +
                "Yok: Hiçbir şey eklenmez — metin olduğu gibi gider.");
            tips.SetToolTip(_timestamp, "Gelen her satırın başına saat ekle");
            tips.SetToolTip(_separate, "Açık: komutların dönüş değerleri (\"value = …\", \"task spawned …\") canlı loglarla karışmaz;\n" +
                                       "her kartın altındaki \"Dönüş\" panelinde komutla birlikte gösterilir.\nKapalı: eskisi gibi terminalde görünür.");
            _zoomOut.SetTip(tips, "Tüm kart terminallerinde yazıyı küçült  (Ctrl + −  ya da  Ctrl + tekerlek)");
            _zoomIn.SetTip(tips, "Tüm kart terminallerinde yazıyı büyüt  (Ctrl + +  ya da  Ctrl + tekerlek)");
            _zoomReset.SetTip(tips, "Ortak yakınlaştırma — tıklayınca varsayılana (%100) döner  (Ctrl + 0)");
            string maxTip = "Her kartın terminalinde tutulacak en fazla satır (varsayılan " + AppSettings.DefaultMaxTerminalLines + ").\n" +
                            "Sınır aşılınca en eski satırlar silinir, yeni çıktı gelmeye devam eder.\n" +
                            "Tüm kartlara hemen uygulanır.  (" + AppSettings.MinTerminalLines + " – " + AppSettings.MaxTerminalLinesLimit.ToString("N0") + ")";
            tips.SetToolTip(_maxLines, maxTip);
            tips.SetToolTip(maxLinesLabel, maxTip);
            tips.SetToolTip(_closeAllBtn, "Tüm kart görünümlerini ekrandan kaldır (bağlantılar sürer)");
            tips.SetToolTip(_accountsBtn, "Kartların telnet girişinde kullanılan kullanıcı adı / şifre hesapları ve varsayılan hesap.\n" +
                                          "Kullanıcı adı / şifre soran kartlara Vision varsayılan hesapla girer.");

            bar.Controls.Add(_workspaceTitle);
            bar.Controls.Add(_workspaceSub);
            bar.Controls.Add(options);
            _optionsBar = options;   // uygulama turu
            bar.Resize += (s, e) =>
            {
                options.Location = new Point(Math.Max(8, bar.Width - options.Width - 14), 12);
                // Dar pencerede seçenekler başlığın üstüne binmesin: yer yoksa başlık gizlenir
                bool room = options.Left > _workspaceTitle.Left + Math.Max(_workspaceTitle.Width, _workspaceSub.Width) + 16;
                _workspaceTitle.Visible = _workspaceSub.Visible = room;
            };
            bar.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, bar.Height - 1, bar.Width, bar.Height - 1); };

            // Durum çubuğu
            var status = new Panel { Dock = DockStyle.Bottom, Height = 26, BackColor = Theme.Sidebar };
            _statusBar = status;     // uygulama turu
            _statusLeft.Location = new Point(12, 6);
            _statusRight.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            status.Controls.Add(_statusLeft);
            status.Controls.Add(_statusRight);
            status.Controls.Add(_signature);
            // İmza en sağda; kısayol ipuçları onun solunda (dar pencerede ipuçları gizlenir, imza kalır)
            status.Resize += (s, e) =>
            {
                _signature.Location = new Point(status.Width - _signature.Width - 14, 6);
                _statusRight.Location = new Point(_signature.Left - _statusRight.Width - 24, 6);
                _statusRight.Visible = _statusRight.Left > _statusLeft.Right + 24;
            };
            status.Paint += (s, e) =>
            {
                using (var p = new Pen(Theme.Border))
                {
                    e.Graphics.DrawLine(p, 0, 0, status.Width, 0);
                    if (_statusRight.Visible) e.Graphics.DrawLine(p, _signature.Left - 12, 7, _signature.Left - 12, status.Height - 7);
                }
            };
            _statusRight.Text = "Ctrl+N: kart ekle   ·   Ctrl+G: genel komut   ·   Ctrl+1 / 2 / 3 / 4 / 5: sekmeler   ·   F1: yardım";
            _signature.Cursor = Cursors.Hand;
            _signature.Click += (s, e) => ShowHelp(HelpPage.About);
            _signature.MouseEnter += (s, e) => _signature.ForeColor = Theme.Accent;
            _signature.MouseLeave += (s, e) => _signature.ForeColor = Theme.TextMuted;
            new DarkToolTip().SetToolTip(_signature, AppInfo.Copyright);

            // Sekme şeridi: [◀ kenar çubuğu] Telnet | Kart Dosya Gezgini | Seri Kanal | Sentinel | Komut Kütüphanesi
            var tabStrip = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Sidebar, Padding = new Padding(6, 0, 8, 0) };
            _workspaceTab.Dock = DockStyle.Left;
            _filesTab.Dock = DockStyle.Left;
            _commandsTab.Dock = DockStyle.Left;
            _sentinelTab.Dock = DockStyle.Left;
            _serialTab.Dock = DockStyle.Left;
            _sidebarToggle.Dock = DockStyle.Left;
            _sidebarToggle.Width = 42;
            tabStrip.Controls.Add(_commandsTab);     // Dock=Left: son eklenen en solda → Komut Kütüphanesi en sonda (5.)
            tabStrip.Controls.Add(_sentinelTab);
            tabStrip.Controls.Add(_serialTab);       // Seri: Kart Dosya Gezgini'nden sonra (3. sekme)
            tabStrip.Controls.Add(_filesTab);
            tabStrip.Controls.Add(_workspaceTab);
            tabStrip.Controls.Add(_sidebarToggle);
            BuildHeaderButtons(tabStrip);       // sağda: Yardım + tema (eski üst menü çubuğu kaldırıldı)
            _sidebarToggle.Click += (s, e) => SetSidebarCollapsed(!_split.Panel1Collapsed);
            tabStrip.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, tabStrip.Height - 1, tabStrip.Width, tabStrip.Height - 1); };
            _workspaceTab.Click += (s, e) => ShowTab(MainTab.Workspace);
            _filesTab.Click += (s, e) => ShowTab(MainTab.Files);
            _commandsTab.Click += (s, e) => ShowTab(MainTab.Commands);
            _sentinelTab.Click += (s, e) => ShowTab(MainTab.Sentinel);
            _serialTab.Click += (s, e) => ShowTab(MainTab.Serial);
            _workspaceTab.Active = true;

            // Genel komut çubuğu YALNIZ çalışma alanına aittir (dosya gezgini sekmesinde görünmez/kullanılamaz)
            _workspaceHost.Controls.Add(_grid);
            _workspaceHost.Controls.Add(bar);
            _workspaceHost.Controls.Add(_globalBar);
            _split.Panel2.Controls.Add(_workspaceHost);
            _split.Panel2.Controls.Add(_fileExplorer);
            _split.Panel2.Controls.Add(_commandLibrary);
            _split.Panel2.Controls.Add(_sentinelView);
            _split.Panel2.Controls.Add(_serialView);
            _split.Panel2.Controls.Add(tabStrip);

            Controls.Add(_split);
            Controls.Add(status);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkTitleBar(this);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                _split.Panel1MinSize = 220;
                _split.Panel2MinSize = 400;
                _split.SplitterDistance = 290;
            }
            catch (InvalidOperationException) { }
            ApplySidebar(_activeTab);   // son tercih (sekme başına)
            UpdateWorkspaceTitle();
            UpdateStatus();
        }

        private void WireEvents()
        {
            _explorer.AddCardsRequested += ShowAddCardsDialog;
            _explorer.OpenRequested += OpenCards;
            _explorer.ShowExactlyRequested += ShowExactly;
            _explorer.BrowseFilesRequested += card => { _fileExplorer.ShowCard(card); ShowTab(MainTab.Files); };
            _explorer.EventLogRequested += card => EventLogDialog.ShowFor(this, card);
            EventLogDialog.CardSource = () => _config.Groups.SelectMany(g => g.Cards).ToList();
            _explorer.BootRecordsRequested += card => BootRecordsDialog.ShowFor(this, card);
            BootRecordsDialog.CardSource = () => _config.Groups.SelectMany(g => g.Cards).ToList();
            BootRecordsDialog.SessionOf = FindSession;
            BootRecordsDialog.SaveConfig = SaveConfig;
            _fileExplorer.StateOf = StateOf;   // kart listesinde yalnız bağlı kartlar (G33.5)
            _fileExplorer.RefreshCards();
            _explorer.RenameCardRequested += RenameCard;
            _explorer.RenameGroupRequested += RenameGroup;
            // Dosya Gezgini'nde gezilen kart, Kart Gezgini'nde vurgulanır (yalnız o sekmedeyken)
            _fileExplorer.SelectedCardChanged += card => { if (_activeTab == MainTab.Files) _explorer.HighlightedCard = card; };
            _explorer.ConnectRequested += ConnectCards;
            _explorer.RemoveGroupRequested += RemoveGroup;
            _explorer.RemoveCardRequested += RemoveCard;
            _explorer.ConfigChanged += SaveConfig;

            _grid.ViewsChanged += (s, e) => { UpdateWorkspaceTitle(); _globalBar.UpdateTargets(); _statesDirty = true; };
            _grid.ZoomWheel += step => ChangeZoom(step);
            // Izgara sırası: Kart Gezgini'ndeki grup sırası, grup içinde IP (kapatılıp yeniden açılan kart en sona düşmez)
            _grid.Order = (a, b) => SelectionLogic.CompareDisplayOrder(GroupOrder(a.Card), a.Card.Ip, GroupOrder(b.Card), b.Card.Ip);
            _grid.CardConfigChanged += card => SaveConfig();
            _grid.SentinelRequested += card => { ShowTab(MainTab.Sentinel); _sentinelView.SelectCard(card); };
            _zoomOut.Click += (s, e) => ChangeZoom(-1);
            _zoomIn.Click += (s, e) => ChangeZoom(+1);
            _zoomReset.Click += (s, e) => SetZoom(AppSettings.DefaultTerminalZoom);
            _globalBar.SaveSnapshotsRequested += async () => await SaveAllSnapshotsAsync();
            _globalBar.ClearAllRequested += ClearAllTerminals;
            _globalBar.ClearAllClicked += AskClearAllTerminals;
            _closeAllBtn.Click += (s, e) => _grid.CloseAll();

            _lineEnd.SelectedIndexChanged += (s, e) => SaveSettingsFromUi();
            foreach (var cb in new[] { _timestamp, _separate })
                cb.CheckedChanged += (s, e) => SaveSettingsFromUi();
            _maxLines.ValueChanged += (s, e) => SaveSettingsFromUi();

            KeyDown += OnFormKeyDown;
        }

        /// <summary>Kutuda kısa ad; açılan listede açıklama + ne zaman seçileceği (iki renk).</summary>
        private void LineEnd_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            LineEndingOption o = LineEndingOptions[e.Index];
            bool inEditBox = (e.State & DrawItemState.ComboBoxEdit) != 0;
            bool selected = (e.State & DrawItemState.Selected) != 0 && !inEditBox;
            using (var bg = new SolidBrush(selected ? Theme.Selection : Theme.SurfaceHigh)) e.Graphics.FillRectangle(bg, e.Bounds);

            if (inEditBox)
            {
                TextRenderer.DrawText(e.Graphics, o.Short, Theme.Ui, e.Bounds, Theme.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                return;
            }
            var r = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height);
            // İpuçları aynı sütunda başlasın: en uzun açıklamanın genişliği kadar boşluk bırak
            int detailWidth = 0;
            foreach (LineEndingOption x in LineEndingOptions)
                detailWidth = Math.Max(detailWidth, TextRenderer.MeasureText(e.Graphics, x.Detail, Theme.UiBold, Size.Empty, TextFormatFlags.NoPrefix).Width);
            TextRenderer.DrawText(e.Graphics, o.Detail, e.Index == 0 ? Theme.UiBold : Theme.Ui, r, Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            var hintRect = new Rectangle(r.X + detailWidth + 14, r.Y, Math.Max(0, r.Right - (r.X + detailWidth + 14)), r.Height);
            TextRenderer.DrawText(e.Graphics, o.Hint, Theme.UiSmall, hintRect, selected ? Theme.Text : Theme.TextMuted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            // Seri terminalde Ctrl+harf (Ctrl+C, Ctrl+X, Ctrl+N …) karta gider: uygulama kısayolları devreye girmez
            if (_activeTab == MainTab.Serial && e.Control && !e.Alt && e.KeyCode >= Keys.A && e.KeyCode <= Keys.Z)
                return;
            // Seri terminale doğrudan yazarken F1–F12 karta gider (kart açılışında F2 / F10 menüleri); yardım menüden açılır
            if (_activeTab == MainTab.Serial && e.KeyCode >= Keys.F1 && e.KeyCode <= Keys.F12 && _serialView.TerminalFocused)
                return;
            if (e.KeyCode == Keys.F1)
            {
                e.SuppressKeyPress = true;
                ShowHelp(HelpPage.Guide);
            }
            else if (e.Control && !e.Shift && e.KeyCode == Keys.N)   // Ctrl+Shift+N: gezgin / kütüphane "yeni"
            {
                e.SuppressKeyPress = true;
                ShowAddCardsDialog(null);
            }
            else if (e.Control && !e.Shift && e.KeyCode == Keys.F && _activeTab == MainTab.Commands)
            {
                // Odak sol menüdeyken (kütüphane görünümünün dışında) de arama: menü kapalıysa açılır
                e.SuppressKeyPress = true;
                _commandLibrary.FocusSearch();
            }
            else if (e.Control && !e.Shift && e.KeyCode == Keys.B)
            {
                e.SuppressKeyPress = true;
                SetSidebarCollapsed(!_split.Panel1Collapsed);
            }
            else if (e.Control && !e.Shift && (e.KeyCode == Keys.D1 || e.KeyCode == Keys.D2 || e.KeyCode == Keys.D3 || e.KeyCode == Keys.D4 || e.KeyCode == Keys.D5))
            {
                e.SuppressKeyPress = true;
                // Sekme sırasıyla: Telnet, Kart Dosya Gezgini, Seri, Komut Kütüphanesi, Sentinel
                ShowTab(e.KeyCode == Keys.D1 ? MainTab.Workspace : e.KeyCode == Keys.D2 ? MainTab.Files
                      : e.KeyCode == Keys.D3 ? MainTab.Serial : e.KeyCode == Keys.D4 ? MainTab.Sentinel : MainTab.Commands);
            }
            else if (e.Control && e.KeyCode == Keys.G)
            {
                e.SuppressKeyPress = true;
                ShowTab(MainTab.Workspace);  // genel komut yalnız çalışma alanında
                _globalBar.FocusInput();
            }
            else if (e.Control && e.KeyCode == Keys.W && _grid.SelectedView != null && _activeTab == MainTab.Workspace)
            {
                e.SuppressKeyPress = true;
                _grid.Close(_grid.SelectedView);
            }
            else if (e.Control && !e.Alt && _activeTab == MainTab.Workspace &&
                     (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add || e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract ||
                      e.KeyCode == Keys.D0 || e.KeyCode == Keys.NumPad0))
            {
                // Ortak terminal yakınlaştırması: Ctrl + "+" / "−" / "0"
                e.SuppressKeyPress = true;
                if (e.KeyCode == Keys.D0 || e.KeyCode == Keys.NumPad0) SetZoom(AppSettings.DefaultTerminalZoom);
                else ChangeZoom(e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add ? +1 : -1);
            }
        }

        // ---------- Oturumlar ----------

        /// <summary>Kartın oturumu (yoksa null; oluşturmaz).</summary>
        private CardSession FindSession(CardConfig card)
        {
            CardSession s;
            return _sessions.TryGetValue(card, out s) ? s : null;
        }

        private CardSession GetSession(CardConfig card)
        {
            CardSession s;
            if (!_sessions.TryGetValue(card, out s))
            {
                s = new CardSession(card, _config.Settings);
                s.StateChanged += x => _statesDirty = true;
                _sessions.Add(card, s);
                _sessionSnapshot = _sessions.Values.ToArray();
            }
            return s;
        }

        private CardState StateOf(CardConfig card)
        {
            CardSession s;
            return _sessions.TryGetValue(card, out s) ? s.State : CardState.Disconnected;
        }

        private bool IsOpen(CardConfig card)
        {
            CardSession s;
            return _sessions.TryGetValue(card, out s) && _grid.FindView(s) != null;
        }

        /// <summary>
        /// Kartları Telnet sekmesine ekler (çift tık / sağ tık menüsü). Bağlantıya dokunmaz.
        /// En fazla 12 kart: boş yer kadar açılır, açılamayanlar bildirilir; açık kartlar kapatılmaz.
        /// </summary>
        private void OpenCards(List<CardConfig> cards)
        {
            ShowTab(MainTab.Workspace);
            List<CardSession> shown = _grid.Views.Select(v => v.Session).ToList();
            List<CardSession> rejected;
            List<CardSession> toOpen = SelectionLogic.LimitAdditive(shown, cards.Select(GetSession).ToList(), CardGrid.MaxViews, out rejected);

            CardView last = null;
            foreach (CardSession s in shown.Where(x => cards.Contains(x.Card))) last = _grid.Open(s);   // zaten açık: öne getir
            foreach (CardSession s in toOpen) last = _grid.Open(s) ?? last;
            if (last != null && cards.Count == 1) last.FocusInput();
            _statesDirty = true;
            if (rejected.Count > 0) WarnCardLimit(toOpen.Count, rejected);
        }

        /// <summary>
        /// Komut Kütüphanesi'nden "Karta aktar": kartı Telnet sekmesinde açar (açıksa öne getirir) ve komutu komut satırına
        /// yazar (göndermez). Kart bağlı değilse kart penceresi bağlanır ve bağlanınca yazar.
        /// </summary>
        private void TransferCommandToCard(CardConfig card, string command)
        {
            ShowTab(MainTab.Workspace);
            if (_activeTab != MainTab.Workspace) return;   // kütüphanede kaydedilmemiş değişiklik: kullanıcı vazgeçti
            OpenCards(new List<CardConfig> { card });
            CardView view = _grid.FindView(GetSession(card));
            if (view != null) view.InsertCommand(command);
        }

        /// <summary>Komut Kütüphanesi'nden "ekrandaki tüm kartlar": komut genel komut çubuğuna yazılır (gönderilmez).</summary>
        private void TransferCommandToAll(string command)
        {
            ShowTab(MainTab.Workspace);
            if (_activeTab != MainTab.Workspace) return;
            _globalBar.InsertCommand(command);
        }

        /// <summary>"Seçilenleri Göster": ekranda tam olarak bu kartlar kalır (en fazla 12). Bağlantıya dokunmaz.</summary>
        private void ShowExactly(List<CardConfig> cards)
        {
            ShowTab(MainTab.Workspace);
            List<CardSession> rejected = _grid.ShowExactly(cards.Select(GetSession).ToList());
            _statesDirty = true;
            if (rejected.Count > 0) WarnCardLimit(cards.Count - rejected.Count, rejected);
        }

        private void WarnCardLimit(int openedCount, List<CardSession> rejected)
        {
            string list = string.Join(", ", rejected.Take(8).Select(s => s.Card.Label)) + (rejected.Count > 8 ? " …" : "");
            string head = openedCount > 0
                ? "En fazla " + CardGrid.MaxViews + " kart aynı anda gösterilebilir. " + rejected.Count + " kart açılamadı."
                : "Ekranda zaten " + CardGrid.MaxViews + " kart var; " + rejected.Count + " kart açılamadı.";
            ChoiceDialog.Ask(this, "Kart sınırı", head,
                "Açılamayanlar: " + list + "\n\nYer açmak için ekrandaki bir kartı kapatın (✕). Ekrandaki kartlar ve bağlantılar değiştirilmedi.",
                new[] { "Tamam" }, 0, -1);
        }

        private void ConnectCards(List<CardConfig> cards, bool connect)
        {
            foreach (CardConfig card in cards)
            {
                CardSession s = GetSession(card);
                if (connect) { var ignored = s.ConnectAsync(); }
                else s.Disconnect();
            }
            _statesDirty = true;
        }

        private void DropSession(CardConfig card)
        {
            CardSession s;
            if (!_sessions.TryGetValue(card, out s)) return;
            _grid.CloseSession(s);
            _sessions.Remove(card);
            _sessionSnapshot = _sessions.Values.ToArray();   // silinen kart artık izlenmez
            s.Dispose();
        }

        // ---------- Grup / kart yönetimi ----------

        private void ShowAddCardsDialog(CardGroup target)
        {
            var names = _config.Groups.Select(g => g.Name).ToList();
            using (var dlg = new AddCardsDialog(names, target))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                CardGroup group = target;
                if (group == null)
                {
                    group = new CardGroup { Name = dlg.ResultGroupName, Port = dlg.ResultPort };
                    _config.Groups.Add(group);
                }
                foreach (string ip in dlg.ResultIps)
                    group.Cards.Add(new CardConfig { Ip = ip, Group = group });
                group.Expanded = true;
            }
            SaveConfig();
            _explorer.Rebuild();
            _fileExplorer.RefreshCards();
            UpdateStatus();
        }

        private void RemoveGroup(CardGroup group)
        {
            string msg = "\"" + group.Name + "\" grubu ve içindeki " + group.Cards.Count +
                         " kart silinsin mi?\n\nAçık bağlantılar kapatılır.";
            if (!Confirm(msg, "Grubu sil")) return;

            foreach (CardConfig c in group.Cards.ToList()) DropSession(c);
            _config.Groups.Remove(group);
            SaveConfig();
            _explorer.Rebuild();
            _fileExplorer.RefreshCards();
            UpdateStatus();
        }

        private void RemoveCard(CardConfig card)
        {
            if (!Confirm(card.Ip + " kartı \"" + card.Group.Name + "\" grubundan kaldırılsın mı?", "Kartı kaldır")) return;
            DropSession(card);
            card.Group.Cards.Remove(card);
            SaveConfig();
            _explorer.Rebuild();
            _fileExplorer.RefreshCards();
            UpdateStatus();
        }

        // ---------- Ortak terminal yakınlaştırması ----------

        /// <summary>Bir adım büyütür (+1) / küçültür (-1). Tüm kartlar aynı orana geçer.</summary>
        private void ChangeZoom(int step)
        {
            SetZoom(AppSettings.StepZoom(_config.Settings.TerminalZoom, step));
        }

        private void SetZoom(float zoom)
        {
            zoom = AppSettings.ClampZoom(zoom);
            bool changed = Math.Abs(zoom - _config.Settings.TerminalZoom) > 0.001f;
            _config.Settings.TerminalZoom = zoom;
            _grid.ApplyZoom(zoom);                 // merkezi değer: açık kartların hepsi + sonradan açılanlar
            UpdateZoomUi();
            if (changed) SaveConfig();
        }

        private void UpdateZoomUi()
        {
            float z = _config.Settings.TerminalZoom;
            _zoomReset.Label = "%" + (int)Math.Round(z * 100);
            _zoomOut.Enabled = z > AppSettings.MinTerminalZoom + 0.001f;
            _zoomIn.Enabled = z < AppSettings.MaxTerminalZoom - 0.001f;
        }

        // ---------- Genel temizleme ----------

        /// <summary>Ekrandaki tüm kartların terminal ekranını temizler (her kartın silgi düğmesiyle aynı iş).</summary>
        /// <summary>Tümünü temizle düğmesi: kaç kartın temizleneceğini söyleyerek onay sorar (varsayılan Vazgeç).</summary>
        private void AskClearAllTerminals()
        {
            int n = _grid.Views.Count;
            if (n == 0) { ClearAllTerminals(); return; }
            int c = ChoiceDialog.Ask(this, "Tüm kartları temizle",
                (n == 1 ? "Ekrandaki kartın" : "Ekrandaki " + n + " kartın") + " ekranı temizlensin mi?",
                "Her kartın ekranındaki çıktı ve ekran geçmişi silinir; geri alınamaz. Kartlara hiçbir şey gönderilmez.\n" +
                "Saklamak isterseniz önce genel \"Dosyaya kaydet\" ile kaydedin.",
                new[] { "Vazgeç", n == 1 ? "Temizle" : n + " kartı temizle" }, 0, 1);
            if (c == 1) ClearAllTerminals();
        }

        private void ClearAllTerminals()
        {
            List<CardView> views = _grid.Views.ToList();
            if (views.Count == 0) { _globalBar.ShowResult("Ekranda kart yok — temizlenecek terminal yok.", Theme.Warning, null); return; }
            foreach (CardView v in views) v.ClearTerminal();
            _globalBar.ShowResult("✓  " + views.Count + " kartın ekranı temizlendi", Theme.Success, null);
        }

        // ---------- Genel anlık kayıt ----------

        /// <summary>
        /// Genel komut çubuğunun hedefi olan (ekrandaki) kartların terminal içeriğini AYNI ANDA alır ve her kartı
        /// kendi dosyasına kaydeder. Ekranda olmayan kartlar kaydedilmez; bir kartın hatası diğerlerini durdurmaz.
        /// </summary>
        private async Task SaveAllSnapshotsAsync()
        {
            List<CardView> views = _grid.Views.ToList();
            if (views.Count == 0) { _globalBar.ShowResult("Ekranda kart yok — kaydedilecek terminal yok.", Theme.Warning, null); return; }
            DateTime at = DateTime.Now;
            var captured = views.Select(v => new { Card = v.Session.Card, Text = v.CaptureTerminalText() }).ToList();   // tıklama anı
            SnapshotResult[] results = await Task.WhenAll(captured.Select(c => TerminalSnapshot.SaveAsync(c.Card, c.Text, at)));
            int ok = results.Count(r => r.Ok);
            var failed = results.Where(r => !r.Ok).Select(r => r.Card.Label + " (" + r.Error + ")").ToList();
            string folder = TerminalSnapshot.TelnetFolder;
            string detail = string.Join("\n", results.Select(r => (r.Ok ? "✓ " + r.Card.Label + " → " + Path.GetFileName(r.Path) : "✕ " + r.Card.Label + ": " + r.Error)));
            if (failed.Count == 0)
                _globalBar.ShowResult("✓  " + ok + " kartın terminali ayrı dosyalara kaydedildi (logs\\TelnetLoglari)", Theme.Success, detail + "\n\nKlasör: " + folder);
            else if (ok == 0)
                _globalBar.ShowResult("✕  Hiçbir kart kaydedilemedi: " + string.Join(", ", failed), Theme.Danger, detail);
            else
                _globalBar.ShowResult("⚠  " + ok + "/" + results.Length + " kart kaydedildi · kaydedilemedi: " + string.Join(", ", failed), Theme.Warning, detail);
            foreach (CardView v in views)
            {
                SnapshotResult r = results.FirstOrDefault(x => x.Card == v.Session.Card);
                if (r != null) v.ShowToast(r.Ok ? "✓  Kaydedildi: " + Path.GetFileName(r.Path) + "  (klasörü açmak için tıklayın)" : "✕  Kaydedilemedi: " + r.Error, r.Ok, r.Path);
            }
        }

        private bool Confirm(string message, string title)
        {
            return ChoiceDialog.Ask(this, title, message, null, new[] { "Vazgeç", "Evet" }, 0, 1) == 1;
        }

        // ---------- Ayarlar ----------

        private bool _loadingSettings;

        private void LoadSettingsToUi()
        {
            _loadingSettings = true;
            AppSettings s = _config.Settings;
            switch (s.LineEnding)
            {
                case "CR": _lineEnd.SelectedIndex = 1; break;
                case "LF": _lineEnd.SelectedIndex = 2; break;
                case "NONE": _lineEnd.SelectedIndex = 3; break;
                default: _lineEnd.SelectedIndex = 0; break;
            }
            _timestamp.Checked = s.Timestamp;
            _separate.Checked = s.SeparateReturnValues;
            _maxLines.Value = Math.Max(_maxLines.Minimum, Math.Min(_maxLines.Maximum, s.MaxTerminalLines));
            _loadingSettings = false;
        }

        private void SaveSettingsFromUi()
        {
            if (_loadingSettings) return;
            AppSettings s = _config.Settings;
            switch (_lineEnd.SelectedIndex)
            {
                case 1: s.LineEnding = "CR"; break;
                case 2: s.LineEnding = "LF"; break;
                case 3: s.LineEnding = "NONE"; break;
                default: s.LineEnding = "CRLF"; break;
            }
            s.Timestamp = _timestamp.Checked;
            bool separateChanged = s.SeparateReturnValues != _separate.Checked;
            s.SeparateReturnValues = _separate.Checked;
            if (separateChanged)
                foreach (CardSession cs in _sessions.Values) cs.SetResponseSeparation(s.SeparateReturnValues);
            int maxLines = (int)_maxLines.Value;
            if (s.MaxTerminalLines != maxLines)
            {
                s.MaxTerminalLines = maxLines;
                // Görünümü kapalı kartların geçmişi de hemen kırpılır; açık kart pencereleri bir sonraki adımda uygular
                foreach (CardSession cs in _sessions.Values) cs.ApplyLineLimit();
            }
            SaveConfig();
        }

        /// <summary>"Kullanıcı Hesapları" penceresi (G65.2); Kaydet'te ayarlar dosyaya yazılır.</summary>
        internal void ShowLoginAccounts()
        {
            using (var d = new LoginAccountsDialog(_config.Settings))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
            }
            SaveConfig();
            // Hesap bekleyen kartlar yeni (varsayılan) hesapla denenir; reddedilen kartlarda kullanıcı hesabı şeritten seçer
            foreach (CardSession s in _sessions.Values)
            {
                LoginStatus ls = s.LoginState;
                if (ls == LoginStatus.NoAccount || ls == LoginStatus.Unreadable) s.RetryLogin(null);
            }
        }

        private void SaveConfig()
        {
            try { ConfigStore.Save(_config, _configPath); }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("yapılandırma kaydı", ex);
                _statusLeft.Text = "Yapılandırma kaydedilemedi (dosyaya yazılamadı)";
                _statusLeft.ForeColor = Theme.Danger;
            }
        }

        // ---------- Arayüz güncelleme ----------

        private void ShowHelp(HelpPage page)
        {
            using (var dlg = new HelpDialog(page)) dlg.ShowDialog(this);
        }

        /// <summary>Sekmeler arası geçiş (bağlantılar ve kart görünümleri etkilenmez).</summary>
        private void ShowTab(MainTab tab)
        {
            if (tab == _activeTab) return;
            // Komut kütüphanesinde kaydedilmemiş değişiklik varsa önce sor
            if (_activeTab == MainTab.Commands && !_commandLibrary.ConfirmLeave()) return;
            _activeTab = tab;
            _workspaceTab.Active = tab == MainTab.Workspace;
            _filesTab.Active = tab == MainTab.Files;
            _commandsTab.Active = tab == MainTab.Commands;
            _sentinelTab.Active = tab == MainTab.Sentinel;
            _serialTab.Active = tab == MainTab.Serial;
            _serialView.Visible = tab == MainTab.Serial;
            ApplySidebar(tab);
            _workspaceHost.Visible = tab == MainTab.Workspace;
            _fileExplorer.Visible = tab == MainTab.Files;
            _commandLibrary.Visible = tab == MainTab.Commands;
            _sentinelView.Visible = tab == MainTab.Sentinel;
            if (tab == MainTab.Files) _fileExplorer.Tick();
            _explorer.HighlightedCard = tab == MainTab.Files ? _fileExplorer.SelectedCard : null;
        }

        /// <summary>
        /// Kart Gezgini kenar çubuğunu daraltır / açar. Ağaç, seçim, işaretler ve sekmeler olduğu gibi kalır;
        /// sağdaki alan boşalan genişliği kullanır. Tercih kaydedilir.
        /// </summary>
        /// <summary>Etkin sekmenin sol menüsünü açar / kapatır; tercih o sekme için saklanır.</summary>
        private void SetSidebarCollapsed(bool collapsed)
        {
            if (SidebarCollapsedFor(_activeTab) != collapsed)
            {
                AppSettings st = _config.Settings;
                switch (_activeTab)
                {
                    case MainTab.Files: st.FilesSidebarCollapsed = collapsed; break;
                    case MainTab.Serial: st.SerialSidebarCollapsed = collapsed; break;
                    case MainTab.Sentinel: st.SentinelSidebarCollapsed = collapsed; break;
                    case MainTab.Commands: st.CommandsSidebarCollapsed = collapsed; break;
                    default: st.SidebarCollapsed = collapsed; break;
                }
                SaveConfig();
            }
            ApplySidebar(_activeTab);
        }

        private bool SidebarCollapsedFor(MainTab tab)
        {
            AppSettings st = _config.Settings;
            switch (tab)
            {
                case MainTab.Files: return st.FilesSidebarCollapsed;
                case MainTab.Serial: return st.SerialSidebarCollapsed;
                case MainTab.Sentinel: return st.SentinelSidebarCollapsed;
                case MainTab.Commands: return st.CommandsSidebarCollapsed;
                default: return st.SidebarCollapsed;
            }
        }

        /// <summary>
        /// Sekmeye göre değişen sol menü: Telnet ve Kart Dosya Gezgini'nde Kart Gezgini, Seri'de seri portlar, Sentinel'de
        /// bağlı kartlar, Komut Kütüphanesi'nde arama ve modül ağacı. Genişlik ortak (sekme değişince ekran kaymaz);
        /// açık / kapalı durumu her sekmede ayrı hatırlanır.
        /// </summary>
        private void ApplySidebar(MainTab tab)
        {
            _explorer.Visible = tab == MainTab.Workspace || tab == MainTab.Files;
            _serialView.Sidebar.Visible = tab == MainTab.Serial;
            _sentinelView.Sidebar.Visible = tab == MainTab.Sentinel;
            _commandLibrary.Sidebar.Visible = tab == MainTab.Commands;
            bool collapsed = SidebarCollapsedFor(tab);
            _split.Panel1Collapsed = collapsed;
            _sidebarToggle.Icon = collapsed ? IconKind.SidebarShow : IconKind.SidebarHide;
            string what = tab == MainTab.Serial ? "Seri portları" : tab == MainTab.Sentinel ? "Kart listesini"
                        : tab == MainTab.Commands ? "Komut listesini" : "Kart Gezgini'ni";
            _sidebarToggle.SetTip(_sidebarTips, (collapsed ? what + " göster" : what + " gizle") + "  (Ctrl+B)");
        }

        private readonly ToolTip _sidebarTips = new DarkToolTip();

        /// <summary>Kartın görünen adını verir / değiştirir / kaldırır (bağlantı her zaman IP ile yapılır).</summary>
        private int GroupOrder(CardConfig card)
        {
            int i = card.Group != null ? _config.Groups.IndexOf(card.Group) : -1;
            return i < 0 ? int.MaxValue : i;
        }

        private void RenameCard(CardConfig card)
        {
            string name = InputDialog.Ask(this, "Kart adı",
                card.Ip + " için görünen ad (ör. Haberlesme). Boş bırakılırsa ad kaldırılır; kart yalnız IP ile görünür.",
                card.Name ?? "", CardConfig.ValidateName);
            if (name == null) return;   // iptal
            string trimmed = name.Trim();
            card.Name = trimmed.Length == 0 ? null : trimmed;
            SaveConfig();
            _explorer.Rebuild();
            _grid.RefreshTitles();
            _fileExplorer.RefreshCards();
            _statesDirty = true;
        }

        /// <summary>
        /// Grubun adını değiştirir (sağ tık "Grubun adını değiştir…" ya da F2). Kartlar, bağlantılar ve port olduğu gibi
        /// kalır; ad her yerde (kart başlıkları, Dosya Gezgini, Sentinel, Komut Kütüphanesi) hemen güncellenir.
        /// </summary>
        private void RenameGroup(CardGroup group)
        {
            string name = InputDialog.Ask(this, "Grup adı", "\"" + group.Name + "\" grubunun yeni adı:", group.Name ?? "", text =>
            {
                string t = (text ?? "").Trim();
                if (t.Length == 0) return "Grup adı boş olamaz.";
                if (_config.Groups.Any(g => g != group && string.Equals(g.Name, t, StringComparison.OrdinalIgnoreCase)))
                    return "\"" + t + "\" adında bir grup zaten var.";
                return null;
            });
            if (name == null) return;   // iptal
            string trimmed = name.Trim();
            if (trimmed == group.Name) return;
            group.Name = trimmed;
            SaveConfig();
            _explorer.Rebuild();
            _grid.RefreshTitles();
            _fileExplorer.RefreshCards();
            _statesDirty = true;
        }

        // Sekme şeridinin sağı: [Yardım] [Temalar] — ayrı menü çubuğu yok
        private readonly TabStripButton _helpBtn = new TabStripButton("Yardım", IconKind.Info) { IsTab = false };
        private readonly TabStripButton _themeBtn = new TabStripButton("Temalar", IconKind.Palette) { IsTab = false };
        private readonly ContextMenuStrip _helpMenu = new ContextMenuStrip();
        private readonly ToolStripMenuItem _updateItem = new ToolStripMenuItem { Visible = false };
        private readonly ToolStripSeparator _updateSeparator = new ToolStripSeparator { Visible = false };
        private UpdateWatcher _updates;
        private const string HelpTip = "Kullanım kılavuzu, uygulama turu, log ve olay günlüğü klasörleri, sürüm notları, güncellemeler, hakkında  (F1: kılavuz)";

        /// <summary>Yeni sürüm bildirimi (G63.1): Yardım düğmesindeki nokta, ipucu ve menünün ilk satırı.</summary>
        private void RefreshUpdateNotice()
        {
            UpdateCandidate u = _updates != null ? _updates.Available : null;
            _helpBtn.Badge = u != null;
            _updateItem.Visible = _updateSeparator.Visible = u != null;
            if (u != null) _updateItem.Text = "Yeni sürüm var: Vision " + AppUpdater.Short(u.Version) + " — Güncelle…";
            _headerTips.SetToolTip(_helpBtn, u != null ? "Yeni sürüm var: Vision " + AppUpdater.Short(u.Version) + " (menüden güncelleyebilirsiniz)\n" + HelpTip : HelpTip);
        }
        private readonly ContextMenuStrip _themeMenu = new ContextMenuStrip();
        private readonly List<Image> _themeMenuImages = new List<Image>();
        private readonly DarkToolTip _headerTips = new DarkToolTip();

        /// <summary>Yardım ve tema düğmelerini sekme şeridinin sağına yerleştirir (F1 formda işlenir; tema kısayolu 1.9'da kaldırıldı, tema yalnız menüden seçilir).</summary>
        private void BuildHeaderButtons(Panel tabStrip)
        {
            _helpMenu.Renderer = new DarkMenuRenderer();
            _helpMenu.ShowImageMargin = false;
            Action<string, string, Action> item = (text, keys, action) =>
            {
                var it = new ToolStripMenuItem(text) { ForeColor = Theme.Text, ShortcutKeyDisplayString = keys };
                it.Click += (s, e) => action();
                _helpMenu.Items.Add(it);
            };
            // Yeni sürüm bulunduysa en üstte (G63.1); menü açılırken görünürlüğü ayarlanır
            _updateItem.Font = new Font(_helpMenu.Font, FontStyle.Bold);
            _updateItem.ForeColor = Theme.Warning;
            _updateItem.Click += (s, e) => { if (_updates != null) _updates.OfferAvailable(); };
            _helpMenu.Items.Add(_updateItem);
            _helpMenu.Items.Add(_updateSeparator);
            _helpMenu.Opening += (s, e) => RefreshUpdateNotice();
            item("Kullanım Kılavuzu", "F1", () => ShowHelp(HelpPage.Guide));
            item("Uygulama turu", null, StartTour);
            item("Sürüm notları", null, () => ShowWhatsNew(null, true));
            _helpMenu.Items.Add(new ToolStripSeparator());
            // Kullanıcının bakabileceği klasörler (ayar klasörü bilerek yok: ayarlar uygulamadan değiştirilir, elle düzenlenen
            // config.xml bozulabilir)
            item("Log klasörünü aç", null, () => OpenFolder(TerminalSnapshot.DefaultFolder, "log klasörü"));
            item("Olay günlükleri klasörünü aç", null, () => OpenFolder(CardEventLog.Folder, "olay günlükleri klasörü"));
            _helpMenu.Items.Add(new ToolStripSeparator());
            item("Ayarları dışa aktar…", null, ExportSettings);
            item("Ayarları içe aktar…", null, ImportSettings);
            _helpMenu.Items.Add(new ToolStripSeparator());
            item("Güncellemeleri denetle", null, async () => { if (_updates != null) await _updates.CheckAsync(false, true); });
            item("Hakkında", null, () => ShowHelp(HelpPage.About));

            _helpBtn.Dock = DockStyle.Right;
            _themeBtn.Dock = DockStyle.Right;
            _helpBtn.Click += (s, e) => _helpMenu.Show(_helpBtn, new Point(0, _helpBtn.Height));
            _themeMenu.Renderer = new DarkMenuRenderer();
            _themeBtn.Click += (s, e) =>
            {
                BuildThemeMenu();
                _themeMenu.Show(_themeBtn, new Point(0, _themeBtn.Height));
            };
            _headerTips.SetToolTip(_helpBtn, HelpTip);
            tabStrip.Controls.Add(_helpBtn);    // Dock=Right: son eklenen en sağda → [Yardım] [Temalar]
            tabStrip.Controls.Add(_themeBtn);
            RefreshThemeItem();
            Theme.Changed += RefreshThemeItem;   // düzenleyicideki anlık önizlemede de simge rengi güncel kalsın
        }

        /// <summary>Klasörü Windows Gezgini'nde açar (yoksa oluşturur).</summary>
        private void OpenFolder(string folder, string what)
        {
            try
            {
                Directory.CreateDirectory(folder);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical(what, ex);
                ChoiceDialog.Ask(this, "Klasör açılamadı", folder, ErrorText.Describe(ex), new[] { "Tamam" }, 0, -1);
            }
        }

        /// <summary>Temalar düğmesi: simge rengi geçerli temanın vurgusu.</summary>
        private void RefreshThemeItem()
        {
            ThemeDefinition def = ThemeCatalog.FindOrDefault(Theme.CurrentThemeId);
            _themeBtn.IconColor = Theme.Accent;
            _themeBtn.FitToText();
            string tip = "Tema: " + def.Name + "  ·  hazır temalar ve özelleştirme";
            _themeBtn.AccessibleName = tip;
            _headerTips.SetToolTip(_themeBtn, tip);
        }

        /// <summary>Temalar menüsü: hazır temalar (seçili olan işaretli, renk örneğiyle) ve "Temayı özelleştir…".</summary>
        private void BuildThemeMenu()
        {
            _themeMenu.Items.Clear();
            foreach (Image img in _themeMenuImages) img.Dispose();
            _themeMenuImages.Clear();
            List<ThemeCustomization> custom = _config.Settings.ThemeCustomizations;
            string group = null;
            foreach (ThemeDefinition def in ThemeCatalog.All)
            {
                if (def.Group != group)
                {
                    // Başlık: Vision temaları / Popüler editör temaları
                    if (group != null) _themeMenu.Items.Add(new ToolStripSeparator());
                    group = def.Group;
                    _themeMenu.Items.Add(new ToolStripMenuItem(group.ToUpper(new System.Globalization.CultureInfo("tr-TR"))) { Enabled = false, Font = Theme.SectionHeader });
                }
                bool customized = ThemeCatalog.IsCustomized(custom, def.Id);
                var it = new ToolStripMenuItem(def.Name + (customized ? "   (özelleştirildi)" : ""))
                {
                    ForeColor = Theme.Text,
                    Checked = string.Equals(def.Id, Theme.CurrentThemeId, StringComparison.OrdinalIgnoreCase),
                    Image = ThemeSwatch(ThemeCatalog.EffectiveColors(def, custom)),
                    ToolTipText = def.Description,
                };
                string id = def.Id;
                it.Click += (s, e) => SelectTheme(id);
                _themeMenu.Items.Add(it);
            }
            _themeMenu.Items.Add(new ToolStripSeparator());
            var edit = new ToolStripMenuItem("Temayı özelleştir…") { ForeColor = Theme.Text };
            edit.Click += (s, e) =>
            {
                ThemeEditorDialog.Edit(this, _config.Settings, SaveConfig);
                RefreshThemeItem();
            };
            _themeMenu.Items.Add(edit);
        }

        /// <summary>Menüde tema örneği: arka plan, panel, vurgu ve terminal yazısı şeritleri.</summary>
        private Image ThemeSwatch(Color[] c)
        {
            var bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                using (var b = new SolidBrush(c[(int)ThemeColorKey.Window])) g.FillRectangle(b, 1, 1, 14, 14);
                using (var b = new SolidBrush(c[(int)ThemeColorKey.Surface])) g.FillRectangle(b, 1, 1, 14, 5);
                using (var b = new SolidBrush(c[(int)ThemeColorKey.Accent])) g.FillRectangle(b, 3, 8, 5, 5);
                using (var b = new SolidBrush(c[(int)ThemeColorKey.Terminal])) g.FillRectangle(b, 9, 9, 5, 2);
                using (var p = new Pen(c[(int)ThemeColorKey.Border])) g.DrawRectangle(p, 1, 1, 13, 13);
            }
            _themeMenuImages.Add(bmp);
            return bmp;
        }

        /// <summary>Hazır temaya (kaydedilmiş değişiklikleriyle) geçer ve seçimi kaydeder; bağlantılar ve terminaller etkilenmez.</summary>
        private void SelectTheme(string id)
        {
            ThemeDefinition def = ThemeCatalog.FindOrDefault(id);
            Theme.Apply(def.Id, ThemeCatalog.EffectiveColors(def, _config.Settings.ThemeCustomizations));
            _config.Settings.UiThemeId = def.Id;
            _config.Settings.UiTheme = Theme.Mode;   // eski sürümlerle uyum
            RefreshThemeItem();
            SaveConfig();
        }

        private void OnUiTick()
        {
            // Sentinel: bağlı kartlarda port 8080 denemesi (zamanı gelince arka planda)
            DateTime now = DateTime.UtcNow;
            foreach (CardSession s in _sessions.Values) s.Sentinel.Tick(now, s.State == CardState.Connected, s.Card.Ip);
            _grid.Tick();
            _fileExplorer.Tick();
            _sentinelView.Tick();   // sekme görünmese de: açık sayfa arka planda sürer, sunucu durursa kapanır
            if (_statesDirty)
            {
                _statesDirty = false;
                _explorer.RefreshStates();
                _globalBar.UpdateTargets();
                UpdateStatus();
            }
        }

        private void UpdateWorkspaceTitle()
        {
            int n = _grid.Views.Count;
            _workspaceSub.Text = n == 0 ? "Açık kart yok" : n + " kart açık";
        }

        private void UpdateStatus()
        {
            int total = _config.Groups.Sum(g => g.Cards.Count);
            int connected = _sessions.Values.Count(s => s.State == CardState.Connected);
            int lost = _sessions.Values.Count(s => s.State == CardState.Recovering);
            int rebooting = _sessions.Values.Count(s => s.State == CardState.Rebooting);
            int errors = _sessions.Values.Count(s => s.State == CardState.Error);
            string text = _config.Groups.Count + " grup  ·  " + total + " kart  ·  " + connected + " bağlı";
            if (lost > 0) text += "  ·  " + lost + " bağlantısı kesik (izleniyor)";
            if (rebooting > 0) text += "  ·  " + rebooting + " yeniden başlatılıyor";
            if (errors > 0) text += "  ·  " + errors + " hatalı";
            if (_configNote != null) text += "  ·  " + _configNote;
            errors += lost;
            bool warn = errors > 0 || _configNote != null;
            _statusLeft.Text = (warn ? "⚠  " : "") + text;
            _statusLeft.ForeColor = warn ? Theme.Warning : Theme.TextMuted;
        }

        private bool _closeAfterTransfers;

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Komut kütüphanesinde kaydedilmemiş değişiklik varsa sor; vazgeçilirse kapanma
            if (!_closeAfterTransfers && !_commandLibrary.ConfirmLeave())
            {
                e.Cancel = true;
                ShowTab(MainTab.Commands);
                return;
            }
            // Dosya aktarımı sürüyorsa (G42.12): sor; kapatılacaksa önce temiz biçimde iptal et (kartta açılan dosyalar
            // kapatılır, ara bellek bırakılır, yarım dosya silinir), sonra kapan
            List<CardSession> busy = _sessions.Values.Where(s => s.TransferActive).ToList();
            if (busy.Count > 0 && e.CloseReason != CloseReason.WindowsShutDown)
            {
                e.Cancel = true;
                if (_closeAfterTransfers) return;      // iptal sürüyor; bitince kendiliğinden kapanır
                int c = ChoiceDialog.Ask(this, "Dosya aktarımı sürüyor",
                    (busy.Count == 1 ? busy[0].Card.Label + " kartında" : busy.Count + " kartta") + " dosya aktarımı sürüyor.",
                    "Kapatılırsa aktarım iptal edilir: kartta açılan dosyalar kapatılır, ayrılan bellek bırakılır ve yarım kalan dosya " +
                    "silinir. Bu birkaç saniye sürer; ardından Vision kapanır.",
                    new[] { "Vazgeç", "İptal et ve kapat" }, 0, 1);
                if (c != 1) return;
                _closeAfterTransfers = true;
                TransferProgress.CancelAll();
                _statusLeft.Text = "Dosya aktarımı iptal ediliyor; ardından Vision kapanacak…";
                DateTime until = DateTime.UtcNow.AddSeconds(90);
                var t = new Timer { Interval = 300 };
                t.Tick += (s, a) =>
                {
                    if (_sessions.Values.Any(x => x.TransferActive) && DateTime.UtcNow < until) return;
                    t.Stop();
                    t.Dispose();
                    foreach (var x in _sessions.Values) x.ForceEndTransfers();
                    Close();
                };
                t.Start();
                return;
            }
            _uiTimer.Stop();
            _monitor.Dispose();                     // izleme zamanlayıcısı durur
            _sessionSnapshot = new CardSession[0];
            SaveConfig();
            _grid.CloseAll();
            foreach (var s in _sessions.Values) s.Dispose();
            _sessions.Clear();
            base.OnFormClosing(e);
        }

        // =====================================================================
        // Uygulama turu (G36)
        // =====================================================================

        private TourController _tour;
        private Control _optionsBar;
        private Control _statusBar;
        private CardSession _tourSession;     // turda anlatılan (kullanıcının bağlandığı) kart
        private int _tourHighlightBase;

        /// <summary>Turu başlatır (ilk açılışta kendiliğinden ya da Yardım → Uygulama turu).</summary>
        private void StartTour()
        {
            if (_tour != null && _tour.IsOpen) return;
            MainTab returnTab = _activeTab;
            _tourSession = null;
            _tour = new TourController(this, BuildTourSteps());
            _tour.Closed += (completed, dontShow) =>
            {
                ShowTab(returnTab);
                if (completed || dontShow)
                {
                    _config.Settings.TourVersionSeen = AppSettings.CurrentTourVersion;
                    SaveConfig();
                }
                TourController t = _tour;
                _tour = null;
                _tourSession = null;
                BeginInvoke(new Action(() => { if (t != null) t.Dispose(); }));
            };
            _tour.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // İlk açılış: tur kendiliğinden (yerleşim otursun diye kısa bir gecikmeyle)
            if (_config.Settings.TourVersionSeen < AppSettings.CurrentTourVersion)
            {
                var t = new Timer { Interval = 700 };
                t.Tick += (s, a) => { t.Stop(); t.Dispose(); if (!IsDisposed && WindowState != FormWindowState.Minimized) StartTour(); };
                t.Start();
            }
            // Yeni sürüm (G62.4, G63.1): pencere açıldıktan sonra arka planda bakılır; varsa önde bir pencere sorar. Açık
            // kaldıkça günde bir kez yeniden bakılır; o zaman yalnız Yardım düğmesinde bildirim noktası yanar.
            _updates = new UpdateWatcher(this, () => _config.Settings.UpdateFolder == null ? AppUpdater.DefaultFolder : AppUpdater.MigrateFolder(_config.Settings.UpdateFolder));
            _updates.Changed += RefreshUpdateNotice;
            FormClosed += (s2, e2) => _updates.Dispose();

            // İçe aktarılan ayarların sonucu (G63.3)
            string imported = SettingsTransfer.StartupMessage;
            SettingsTransfer.StartupMessage = null;
            if (imported != null)
                BeginInvoke(new Action(() => ChoiceDialog.Ask(this, "Ayarları içe aktar",
                    imported.StartsWith("⚠") ? "Ayarlar içe aktarılamadı." : "Ayarlar içe aktarıldı.", imported.TrimStart('⚠', ' '),
                    new[] { "Tamam" }, 0, -1)));

            // Güncellemeden sonraki ilk açılış (G63.2): "Bu sürümde neler yeni" bir kez; kapanınca güncelleme denetimi başlar.
            // Tur açılacaksa (yeni kurulum / yeni tur) pencere gösterilmez, yalnız sürüm işaretlenir.
            AppSettings st = _config.Settings;
            bool tourPending = st.TourVersionSeen < AppSettings.CurrentTourVersion;
            bool show = !tourPending && ReleaseNotes.ShouldShow(st.LastSeenVersion, AppInfo.Version, st.TourVersionSeen > 0);
            Version previous = ReleaseNotes.ParseVersion(st.LastSeenVersion);
            if (st.LastSeenVersion != AppInfo.Version)
            {
                st.LastSeenVersion = AppInfo.Version;
                SaveConfig();
            }
            if (!show) { _updates.Start(); return; }
            var w = new Timer { Interval = 500 };
            w.Tick += (s, a) =>
            {
                w.Stop();
                w.Dispose();
                if (IsDisposed) return;
                ShowWhatsNew(previous, false);
                _updates.Start();
            };
            w.Start();
        }

        // ---------- Ayarları dışa / içe aktarma (G63.3) ----------

        private string DataFolder { get { return System.IO.Path.GetDirectoryName(ConfigStore.ResolvePath(out _ignoredFallback)); } }
        private bool _ignoredFallback;

        private void ExportSettings()
        {
            SaveConfig();   // son hal dosyalarda olsun
            using (var dlg = new SaveFileDialog
            {
                Title = "Ayarları dışa aktar",
                FileName = SettingsTransfer.DefaultFileName(DateTime.Now),
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory,
                Filter = "Vision ayar dosyası (*.zip)|*.zip",
                DefaultExt = "zip",
                OverwritePrompt = true,
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    int n = SettingsTransfer.Export(DataFolder, dlg.FileName);
                    int c = ChoiceDialog.Ask(this, "Ayarları dışa aktar", "Ayarlar dışa aktarıldı.",
                        System.IO.Path.GetFileName(dlg.FileName) + " (" + n + " dosya: Vision ayarları, kartlar, boot ayarı kayıtları, komut geçmişleri)\n\n" +
                        "Başka bir bilgisayarda Yardım → Ayarları içe aktar… ile bu dosyayı seçin.",
                        new[] { "Klasörü aç", "Tamam" }, 1, -1);
                    if (c == 0) OpenFolderSelecting(dlg.FileName);
                }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical("ayarlar dışa aktarılamadı", ex);
                    ChoiceDialog.Ask(this, "Ayarları dışa aktar", "Ayarlar dışa aktarılamadı.",
                        ErrorText.Describe(ex) + "\n\nSeçtiğiniz klasöre yazma izniniz olduğundan emin olun.", new[] { "Tamam" }, 0, -1);
                }
            }
        }

        private void ImportSettings()
        {
            string file;
            using (var dlg = new OpenFileDialog
            {
                Title = "Ayarları içe aktar",
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory,
                Filter = "Vision ayar dosyası (*.zip)|*.zip|Tüm dosyalar|*.*",
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                file = dlg.FileName;
            }
            SettingsTransfer.PackageInfo info;
            try { info = SettingsTransfer.Inspect(file); }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("ayar dosyası denetimi " + file, ex);
                ChoiceDialog.Ask(this, "Ayarları içe aktar", "Bu dosya içe aktarılamaz.",
                    ErrorText.Describe(ex) + "\n\nAyarlarınıza dokunulmadı. Yalnız Vision'da Yardım → Ayarları dışa aktar… ile oluşturulan dosyalar içe aktarılabilir.",
                    new[] { "Tamam" }, 0, -1);
                return;
            }
            string origin = info.ExportedOn != null
                ? "\n\n" + info.ExportedOn + " bilgisayarında" + (info.ExportedAt != null ? ", " + info.ExportedAt + " tarihinde" : "") +
                  (info.ExportedVersion != null ? " (Vision " + info.ExportedVersion + ")" : "") + " dışa aktarılmış."
                : "";
            int c = ChoiceDialog.Ask(this, "Ayarları içe aktar", "Dosyada: " + info.Summary() + "." + origin,
                "Birleştir: dosyadaki yeni gruplar, kartlar ve boot ayarı kayıtları eklenir, sizinkiler korunur; Vision ayarları ve " +
                "komut geçmişleri dosyadakilerle güncellenir.\nDeğiştir: bu bilgisayardaki bütün ayarlar dosyadakilerle değiştirilir.\n\n" +
                "İki durumda da önce mevcut ayarlarınız Vision klasörüne kendiliğinden kaydedilir; ardından Vision yeniden başlar.",
                new[] { "Vazgeç", "Değiştir", "Birleştir" }, 2, 1);
            if (c != 1 && c != 2) return;
            SettingsTransfer.Mode mode = c == 1 ? SettingsTransfer.Mode.Replace : SettingsTransfer.Mode.Merge;
            if (mode == SettingsTransfer.Mode.Replace)
            {
                int cards = _config.Groups.Sum(g => g.Cards.Count);
                int sure = ChoiceDialog.Ask(this, "Ayarları değiştir", "Bu bilgisayardaki ayarlar dosyadakilerle değiştirilsin mi?",
                    "Şu anki " + _config.Groups.Count + " grup ve " + cards + " kartınızdan dosyada olmayanlar listeden kalkar. " +
                    "Önceki ayarlarınız Vision klasörüne kaydedilir; gerekirse onu içe aktararak geri dönebilirsiniz.",
                    new[] { "Vazgeç", "Değiştir" }, 0, 1);
                if (sure != 1) return;
            }
            try { SettingsTransfer.Stage(file, DataFolder, mode); }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("ayar içe aktarma hazırlığı", ex);
                ChoiceDialog.Ask(this, "Ayarları içe aktar", "Ayarlar içe aktarılamadı.", ErrorText.Describe(ex) + "\n\nAyarlarınıza dokunulmadı.",
                    new[] { "Tamam" }, 0, -1);
                return;
            }
            AppUpdater.RestartAfterExit = true;
            Close();   // ayarlar yeni açılışta, bu pencere kapandıktan sonra uygulanır
        }

        private static void OpenFolderSelecting(string file)
        {
            try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + file + "\""); }
            catch (Exception ex) { ErrorText.LogTechnical("klasör açılamadı", ex); }
        }

        /// <summary>"Bu sürümde neler yeni" penceresi (G63.2): güncellemeden sonra ya da Yardım → Sürüm notları.</summary>
        private void ShowWhatsNew(Version previous, bool fromMenu)
        {
            try
            {
                using (var d = new WhatsNewDialog(ReleaseNotes.LoadEmbedded(), previous, fromMenu)) d.ShowDialog(this);
            }
            catch (Exception ex) { ErrorText.LogTechnical("sürüm notları", ex); }
        }

        /// <summary>Denetimlerin ekrandaki birleşik alanı (görünmeyenler atlanır); hiçbiri görünmüyorsa null.</summary>
        private static Rectangle? TourRect(params Control[] controls)
        {
            Rectangle? r = null;
            foreach (Control c in controls)
            {
                if (c == null || c.IsDisposed || !c.Visible || !c.IsHandleCreated) continue;
                Rectangle rr = c.Parent != null ? c.Parent.RectangleToScreen(c.Bounds) : c.RectangleToScreen(c.ClientRectangle);
                if (rr.Width <= 0 || rr.Height <= 0) continue;
                r = r.HasValue ? Rectangle.Union(r.Value, rr) : rr;
            }
            return r;
        }

        /// <summary>Pencerenin tüm iç alanı (kullanıcı pencerenin her yerini kullanacaksa).</summary>
        private static Rectangle? TourWhole(Form f)
        {
            return f != null && !f.IsDisposed && f.Visible ? f.RectangleToScreen(f.ClientRectangle) : (Rectangle?)null;
        }

        /// <summary>Turda anlatılan kart penceresi: kullanıcının bağlandığı kart, yoksa ekrandaki ilk kart.</summary>
        private CardView TourView()
        {
            if (_tourSession != null)
            {
                CardView v = _grid.FindView(_tourSession);
                if (v != null) return v;
            }
            return _grid.Views.Count > 0 ? _grid.Views[0] : null;
        }

        private bool TourConnected()
        {
            CardView v = TourView();
            return v != null && v.Session.State == CardState.Connected;
        }

        private BootChangeDialog TourBootDialog()
        {
            CardView v = TourView();
            return v != null ? BootChangeDialog.TourOpenFor(v.Session) : null;
        }

        private void TourShowFiles()
        {
            CardView v = TourView();
            if (v != null && v.Session.State == CardState.Connected) _fileExplorer.ShowCard(v.Session.Card);
            ShowTab(MainTab.Files);
        }

        private List<TourStep> BuildTourSteps()
        {
            Action telnet = () => ShowTab(MainTab.Workspace);
            Action files = TourShowFiles;
            Action commands = () =>
            {
                ShowTab(MainTab.Commands);
                if (_activeTab == MainTab.Commands && _split.Panel1Collapsed) SetSidebarCollapsed(false);   // liste ve arama sol menüde
            };
            Func<Func<CardView, Control[]>, Func<Rectangle?>> cardPart = pick => () =>
            {
                CardView v = TourView();
                return v != null ? TourRect(pick(v)) : null;
            };
            // Kart penceresi adımı: bölüm ekranda görünmüyorsa (kart yok / gizli) adım atlanır
            Func<Func<CardView, Control[]>, Func<bool>> cardShown = pick => () => cardPart(pick)() != null;
            Func<Form> addDialog = () => AddCardsDialog.TourOpen;
            Func<Form> bootDialog = TourBootDialog;
            Func<Func<AddCardsDialog, Control[]>, Func<Rectangle?>> addPart = pick => () =>
            {
                AddCardsDialog d = AddCardsDialog.TourOpen;
                return d != null ? TourRect(pick(d)) : null;
            };
            Func<Func<BootChangeDialog, Control[]>, Func<Rectangle?>> bootPart = pick => () =>
            {
                BootChangeDialog d = TourBootDialog();
                return d != null ? TourRect(pick(d)) : null;
            };
            Func<bool> hasView = () => TourView() != null;
            Func<bool> connected = TourConnected;

            var steps = new List<TourStep>();

            // ---------------- Giriş ----------------
            steps.Add(new TourStep
            {
                Title = "Vision'a hoş geldiniz",
                Body = () => "Vision, VxWorks kartlarına Telnet ile bağlanıp birden çok kartı aynı anda yönetmenizi sağlar.\n\n" +
                             "Bu turda birlikte bir kart ekleyip bağlanacağız; kart penceresinin her düğmesini, boot ayarları penceresini, " +
                             "renklendirmeyi, Kart Dosya Gezgini'ni, Seri Kanal sekmesini, Sentinel'i ve Komut Kütüphanesi'ni adım adım göreceğiz.\n\n" +
                             "Bazı adımlarda sizden bir işlem istenir (▶ Şimdi siz). İşlemi yapınca tur kendiliğinden ilerler; " +
                             "yapmak istemezseniz \"Bu adımı geç\". Turu Yardım → Uygulama turu'ndan istediğiniz zaman yeniden açabilirsiniz.",
                Enter = telnet,
            });
            steps.Add(new TourStep
            {
                Title = "Sekmeler",
                Body = () => "Telnet: kart terminalleri  ·  Kart Dosya Gezgini: kartın dosyaları  ·  Seri Kanal: COM portundan karta doğrudan bağlantı  ·  " +
                             "Sentinel: kartın sağlık sayfası  ·  Komut Kütüphanesi: hazır VxWorks komutları.\n\nKısayollar: Ctrl+1 / 2 / 3 / 4 / 5.\n\n" +
                             "Soldaki menü sekmeye göre değişir (Kart Gezgini, seri portlar, Sentinel kart listesi, Komut Kütüphanesi listesi); ◀ düğmesi ya da Ctrl+B " +
                             "o sekmenin menüsünü gizler / gösterir ve her sekme kendi durumunu hatırlar.",
                Target = () => TourRect(_workspaceTab, _filesTab, _serialTab, _sentinelTab, _commandsTab),
                Enter = telnet,
            });

            // ---------------- Kart ekleme ----------------
            steps.Add(new TourStep
            {
                Title = "Bir kart ekleyelim",
                Body = () => "Kartlar gruplar halinde tutulur (ör. bir test sehpasındaki kartlar). Önce bir grup oluşturup kartınızı ekleyelim.",
                Task = "Kart Ekle düğmesine basın (ya da Ctrl+N).",
                Target = () => TourRect(_explorer.TourAdd),
                WaitFor = () => AddCardsDialog.TourOpen != null,
                Enter = telnet,
            });
            steps.Add(new TourStep
            {
                Title = "Grup adı",
                Body = () => "Kartların toplanacağı grubun adı (ör. \"Test sehpası\"). Kart Gezgini'nde bu adla görünür; aynı adda iki grup olamaz.",
                Host = addDialog,
                Target = addPart(d => new[] { d.TourGroupName }),
            });
            steps.Add(new TourStep
            {
                Title = "Telnet portu",
                Body = () => "Gruptaki tüm kartlar bu porttan bağlanır. VxWorks Telnet için genellikle 23.",
                Host = addDialog,
                Target = addPart(d => new[] { d.TourPort }),
            });
            steps.Add(new TourStep
            {
                Title = "Başlangıç IP'si",
                Body = () => "İlk kartın IP adresi. Birden çok kart eklerseniz sonraki kartların IP'leri bundan sırayla türetilir (…10, …11, …12).",
                Host = addDialog,
                Target = addPart(d => new[] { d.TourStartIp }),
            });
            steps.Add(new TourStep
            {
                Title = "Kart sayısı",
                Body = () => "Gruba kaç kart ekleneceği (en fazla 128). Sayı değişince aşağıdaki IP listesi de değişir.",
                Host = addDialog,
                Target = addPart(d => new[] { d.TourCount }),
            });
            steps.Add(new TourStep
            {
                Title = "Sıralı doldur",
                Body = () => "Tüm IP alanlarını başlangıç IP'sinden yeniden sırayla doldurur — elle değiştirdikleriniz de dahil.",
                Host = addDialog,
                Target = addPart(d => new[] { d.TourFill }),
            });
            steps.Add(new TourStep
            {
                Title = "Kartların IP adresleri",
                Body = () => "Her kartın IP'si ayrı bir satırda. Elle değiştirdiğiniz alan korunur; değiştirmedikleriniz başlangıç IP'si " +
                             "değişince kendiliğinden güncellenir. Geçersiz IP kırmızıyla işaretlenir.",
                Host = addDialog,
                Target = addPart(d => d.TourIpList),
            });
            steps.Add(new TourStep
            {
                Title = "Grubu oluşturun",
                Body = () => "Grubu Oluştur grubu ve kartları Kart Gezgini'ne ekler; İptal hiçbir şey eklemez.",
                Task = "Alanları kendi kartınıza göre doldurup Grubu Oluştur'a basın.",
                Host = addDialog,
                Target = () => TourWhole(AddCardsDialog.TourOpen),
                WaitFor = () => AddCardsDialog.TourOpen == null,
            });

            // ---------------- Kart Gezgini ve bağlanma ----------------
            steps.Add(new TourStep
            {
                Title = "Kart Gezgini",
                Body = () => "Gruplar ve kartlar burada. Kartın yanındaki nokta bağlantı durumunu gösterir. Üstteki kutuyla IP ya da ada göre arayın.\n\n" +
                             "Sağ tık: bağlan / kes, adını değiştir (F2), dosyalarını gez, boot ayarı kayıtları, olay günlüğü, kaldır; grupta: gruba kart ekle, grubun adını değiştir, grubu sil.",
                Target = () => TourRect(_explorer.TourSearch, _explorer.TourTree),
                Enter = telnet,
            });
            steps.Add(new TourStep
            {
                Title = "Karta bağlanın",
                Body = () => "Bağlantı kurulunca tur kart penceresini anlatmaya geçer. Kart şu an erişilemiyorsa \"Bu adımı geç\" ile devam edin; " +
                             "bağlantı gerektiren adımlar atlanır.",
                Task = "Eklediğiniz karta çift tıklayın: kart ekranda açılır (çift tık bağlanmaz). Sonra kart penceresinin başlığındaki " +
                       "Bağlantı Kur düğmesine basın ya da listede karta sağ tıklayıp Bağlan'ı seçin.",
                Target = () => TourRect(_explorer.TourTree),
                WaitFor = () =>
                {
                    CardView v = _grid.Views.FirstOrDefault(x => x.Session.State == CardState.Connected);
                    if (v == null) return false;
                    _tourSession = v.Session;
                    return true;
                },
                Enter = telnet,
            });
            steps.Add(new TourStep
            {
                Title = "Birden çok karta bağlanma",
                Body = () => "Kartların kutularını işaretleyin: Bağlantı Kur işaretli kartların hepsine bağlanır, Seçilenleri Göster " +
                             "yalnız onları ekranda açar (en fazla 24 kart). Kenar çubuğunu sekme şeridinin solundaki düğmeyle daraltabilirsiniz.",
                Target = () => TourRect(_explorer.TourBottom),
                Enter = telnet,
            });
            steps.Add(new TourStep
            {
                Title = "Kart ekranları ve durum renkleri",
                Body = () => "Açılan her kart burada kendi terminaliyle görünür; pencere genişledikçe ızgara kendiliğinden yerleşir. " +
                             "Kartın rengi bağlantı durumunu gösterir. Bağlantı koparsa Vision kendiliğinden yeniden bağlanmayı dener; kopma bir kez " +
                             "yazılır, bağlantı gelince toplam kesinti süresi yazılır. Karta reboot gönderdiyseniz kopma beklenir: kırmızı uyarı " +
                             "yerine sarı \"yeniden başlatılıyor\" görünür.",
                Target = () => TourRect(_grid),
                Enter = telnet,
                Illustration = DrawTourStates,
                IllustrationHeight = 74,
            });

            // ---------------- Kart penceresi: başlık ----------------
            Action<string, string, Func<CardView, Control[]>> card = (title, body, pick) => steps.Add(new TourStep
            {
                Title = title,
                Body = () => body,
                Target = cardPart(pick),
                Available = cardShown(pick),
                Enter = telnet,
            });
            card("Kartın adı ve grubu",
                 "Kartın adı (ad verilmediyse IP'si) ve grubu. Üzerine gelince tam ad ve IP görünür; başlığa çift tık kartı büyütür.",
                 v => v.TourTitle);
            card("Bağlı kalma süresi",
                 "⏱ Bağlantı kurulduğu andan beri geçen süre. Bağlantı yokken --:--:-- görünür.",
                 v => new[] { v.TourUptime });
            card("RX / TX ışıkları",
                 "RX karttan veri gelirken, TX karta veri giderken yanar. Kartın cevap verip vermediğini bir bakışta görürsünüz.",
                 v => v.TourRxTx);
            card("Durum şeridi",
                 "Kartın bağlantı durumu yazıyla: bağlanıyor, yeniden bağlanıyor, hata… Bağlantı koparsa yeniden bağlanma denemeleri burada görünür.",
                 v => new[] { v.TourStateStrip });
            card("Bağlan / Bağlantıyı kes",
                 "Yalnız bu kartın bağlantısını keser ya da yeniden kurar; diğer kartlar etkilenmez.",
                 v => new[] { v.TourConnect });
            card("Dosyaya kaydet",
                 "Terminalde şu an görünen içeriği bu karta ait ayrı bir dosyaya kaydeder. Her tıklama yeni bir dosya; sürekli kayıt başlatmaz.",
                 v => new[] { v.TourSnapshot });
            card("Temizle",
                 "Kartın ekranını ve ekran geçmişini temizler; yanlışlıkla basılmasın diye önce onay sorar. Karta hiçbir şey göndermez.",
                 v => new[] { v.TourClear });
            card("Büyüt",
                 "Kartı tüm alana büyütür; tekrar basınca ızgaraya döner. Başlığa çift tık da aynı işi yapar.",
                 v => new[] { v.TourMax });
            card("Kapat",
                 "Kart penceresini ekrandan kaldırır; bağlantı ve kartın ayarları korunur. Kart Gezgini'nden yeniden açabilirsiniz.",
                 v => new[] { v.TourClose });

            // ---------------- Kart penceresi: çıktı ve komut satırı ----------------
            card("Kartın çıktısı",
                 "Yukarı kaydırıp eski satırlara bakarken ekran yerinde kalır; yeni satır gelince alttaki \"yeni satır\" balonu çıkar, " +
                 "tıklayınca en alta iner. Ctrl + fare tekerleği yazı boyutunu değiştirir.",
                 v => new[] { v.TourOutput });
            card("Dönüş değerleri",
                 "Komutların dönüş değerleri (value = …) canlı loglara karışmasın diye burada ayrı tutulur. Ok ile açılır / kapanır, " +
                 "silgi listeyi temizler (terminale dokunmaz).",
                 v => v.TourResponses);
            card("Komut satırı",
                 "Komutu yazıp Enter. ↑ / ↓ ya da komut satırının üzerinde fare tekerleği önceki komutlar; yazarken otomatik tamamlama önerir (önce bu kartta yazdıklarınız, sonra Komut Kütüphanesi; Tab'a yeniden basınca sıradaki). Ctrl+R komut geçmişinde geriye arar; Ctrl+F kartın çıktısında arar.",
                 v => new[] { v.TourInput });
            card("Komut geçmişi",
                 "Bu kartta yazılan tüm komutlar (uygulama kapansa da saklanır). Arayıp seçtiğiniz komut komut satırına yazılır, gönderilmez.",
                 v => new[] { v.TourHistory });
            card("Gönder",
                 "Komut satırındakini karta gönderir (Enter ile aynı).",
                 v => new[] { v.TourSend });
            card("Hızlı komut",
                 "Seçili hızlı komutu tek tıkla yalnız bu karta gönderir. Sağdaki ▾ (ya da sağ tık) en fazla 5 komutluk listeyi açar: " +
                 "bir komuta tıklamak onu seçer (göndermez); ekle, düzenle, sırala, kaldır.",
                 v => new[] { v.TourQuick });
            card("Reboot",
                 "Sol taraf onay alarak karta reboot komutunu gönderir (kart yeniden başlar). Onayda \"Temizleyip yeniden başlat\" önce ekranı temizler " +
                 "(Temizle düğmesiyle aynı), açılış çıktısı temiz ekranda görünür. Sağdaki ⇄ reboot ↔ reboot 2 seçimini değiştirir, bir şey göndermez.\n\n" +
                 "Reboot'tan sonraki kopma beklenir: kırmızı uyarı yerine sarı \"Kart yeniden başlatılıyor\" görünür, kart açılınca kendiliğinden bağlanılır.",
                 v => new[] { v.TourReboot });
            card("Sentinel düğmesi",
                 "Nabız düğmesi kartın Sentinel web sunucusunu başlatır / durdurur (yeşil: çalışıyor). Sentinel'e turun sonunda ayrıca bakacağız.",
                 v => new[] { v.TourSentinel });

            // ---------------- Boot ayarları ----------------
            steps.Add(new TourStep
            {
                Title = "Boot ayarları",
                Body = () => "Kart boot ayarlarını alan alan sorar; araya loglar girince takip etmek zorlaşır. Vision bu komutu görünce " +
                             "terminale göndermez: karta ayrı bir bağlantı açıp bütün ayarları okur ve bir pencerede gösterir.",
                Task = "Komut satırına kartınıza uygun olanı yazıp Enter'a basın: bspBootChange ya da bootChange.",
                Target = cardPart(v => new[] { v.TourInput }),
                Available = connected,
                WaitFor = () => TourBootDialog() != null,
                Enter = telnet,
            });
            Action<string, string, Func<BootChangeDialog, Control[]>> boot = (title, body, pick) => steps.Add(new TourStep
            {
                Title = title,
                Body = () => body,
                Host = bootDialog,
                Target = bootPart(pick),
            });
            boot("Durum",
                 "Vision karta görünmeyen ikinci bir bağlantı açar ve komutu orada çalıştırır; loglar terminalde akmaya devam eder, " +
                 "boot alanlarına karışmaz. Okuma, kaydetme ve doğrulamanın sonucu burada yazar.",
                 d => d.TourStatus);
            boot("Bütün alanlar",
                 "Kartın sorduğu alanların hepsi (boş olanlar dahil) okunup listelenir. Değiştirmek istediğiniz değere tıklayın (ya da Enter / F2), " +
                 "yazın ve Enter'a basın; değeri silip onaylamak alanı boşaltır. Değişen alanlar sarı işaretlenir, kartın değeri altında görünür.",
                 d => new[] { d.TourList });
            boot("Karta uygula",
                 "Karta uygula (Ctrl+S) komutu yeniden çalıştırır: değişen alanlara yeni değeri, diğerlerine Enter gönderir; ardından kartı yeniden " +
                 "okuyup doğrular. Yeniden oku (F5) kartın ayarlarını tekrar getirir.",
                 d => d.TourActions);
            boot("Boot ayarı kayıtları",
                 "\"Bu ayarları kaydet…\" kartın okunan boot ayarlarını adıyla saklar. \"Boot ayarı kayıtları…\" bu kartın kayıtlarını açar: kayıt şu " +
                 "anki ayarlarla karşılaştırılır ve önizleme + onayla aynı ya da başka bir karta geri yüklenir. Kayıtlar terminalde ya da Kart " +
                 "Gezgini'nde karta sağ tıklayınca da açılır.",
                 d => d.TourRecords);
            steps.Add(new TourStep
            {
                Title = "Boot penceresini kapatın",
                Body = () => "Pencere kapanınca tur kaldığı yerden devam eder.",
                Task = "Bir şey değiştirmediyseniz Kapat'a basın (değiştirdiyseniz uygulamadan kapatabilirsiniz).",
                Host = bootDialog,
                Target = () => TourWhole(TourBootDialog()),
                WaitFor = () => TourBootDialog() == null,
            });

            // ---------------- Renklendirme ----------------
            steps.Add(new TourStep
            {
                Title = "Ekranda renklendirme",
                Body = () => "Akan loglar arasında aradığınız metni (ör. \"error\") renklendirerek hemen göze çarpmasını sağlayabilirsiniz.",
                Task = "Terminalde bir kelimeyi fareyle seçin, sağ tıklayın → Renklendir → bir renk seçin.",
                Target = cardPart(v => new[] { v.TourOutput }),
                Available = hasView,
                Enter = () =>
                {
                    telnet();
                    CardView v = TourView();
                    _tourHighlightBase = v != null ? v.Session.Highlights.Count : 0;
                },
                WaitFor = () =>
                {
                    CardView v = TourView();
                    return v != null && v.Session.Highlights.Count > _tourHighlightBase;
                },
            });
            steps.Add(new TourStep
            {
                Title = "Renklendirme kuralları",
                Body = () => "Seçtiğiniz metnin ekrandaki ve bundan sonra gelecek tüm eşleşmeleri o renge boyanır. Kurallar karta aittir ve " +
                             "saklanır; aynı sağ tık menüsünden tek tek ya da hepsi birden kaldırılır.",
                Target = cardPart(v => new[] { v.TourOutput }),
                Available = hasView,
                Enter = telnet,
                Illustration = DrawTourHighlights,
                IllustrationHeight = 78,
            });

            // ---------------- Sağ tık: boot ayarı kayıtları ve olay günlüğü ----------------
            steps.Add(new TourStep
            {
                Title = "Boot ayarı kayıtları (sağ tık)",
                Body = () => "Terminalde sağ tıklayınca (ya da Kart Gezgini'nde karta sağ tıklayınca) \"Boot ayarı kayıtları…\" açılır. " +
                             "Burada kartın boot ayarları — FTP parolası dahil her alan — adıyla kaydedilir (kart başına en fazla 5, " +
                             "otomatik kayıt yok).\n\n" +
                             "Pencere açılınca kartın şu anki ayarları kendiliğinden okunur (kartta hiçbir şey değişmez); seçtiğiniz kayıt " +
                             "\"Kayıttaki\" ve \"Karttaki (şu an)\" olarak yan yana görünür, farklı alanlar vurgulanır.\n\n" +
                             "\"Karta uygula…\" önce değişecek alanları gösterir; onaylarsanız yalnız farklı alanlar yazılır, kart yeniden okunup " +
                             "doğrulanır ve yeniden başlatma önerilir. Başka kartın kaydı da uygulanabilir: o zaman kartın kendi IP adresi korunur.",
                Target = cardPart(v => new[] { v.TourOutput }),
                Available = hasView,
                Enter = telnet,
            });
            steps.Add(new TourStep
            {
                Title = "Olay günlüğü (sağ tık)",
                Body = () => "Terminalde sağ tıklayınca (ya da Kart Gezgini'nde karta sağ tıklayınca) \"Olay günlüğü…\" açılır: bu kartın " +
                             "zaman çizelgesi. Bağlandı / koptu (nedeni ve kesinti süresi), reboot'lar, boot ayarı değişiklikleri (eski → yeni), " +
                             "boot ayarı kayıtları, Sentinel, dosya işlemleri ve aktarımlar kaydedilir.\n\n" +
                             "\"Kart dün gece ne zaman koptu?\", \"Boot ayarını kim, ne zaman değiştirdi?\" gibi sorulara buradan bakılır. " +
                             "Kart, tür ve aramayla süzülür; en yeni olay üstte, hatalar kırmızı. CSV olarak kaydedilebilir. " +
                             "Kart başına en fazla 5 MB tutulur; dolunca en eski olaylar silinir.",
                Target = cardPart(v => new[] { v.TourOutput }),
                Available = hasView,
                Enter = telnet,
            });

            // ---------------- Tüm kartlar için ----------------
            steps.Add(new TourStep
            {
                Title = "Terminal ayarları",
                Body = () => "Tüm kartlar için: satır sonu, zaman damgası (satır başına saat), dönüş değerlerini ayır, " +
                             "kart başına en fazla satır, yazı boyutu ve Tümünü kapat.",
                Target = () => TourRect(_optionsBar),
                Enter = telnet,
            });
            steps.Add(new TourStep
            {
                Title = "Genel komut çubuğu",
                Body = () => "Buraya yazılan komut ekrandaki TÜM kartlara aynı anda gönderilir; her kartın cevabı kendi penceresinde görünür. " +
                             "Hızlı komut (en fazla 5 komut, ▾ ile seçilir) ve reboot (onay ister; isterseniz önce tüm ekranları temizler) da buradan tüm kartlara uygulanabilir. " +
                             "Dosya aktarımı süren kart atlanır.\n\n" +
                             "bspBootChange buradan gönderilirse tek pencere açılır: solda kartlar (grup ve IP sırasıyla, durumlarıyla), sağda " +
                             "seçilen kartın boot ekranı. Silgi tüm kartların ekranını temizler (önce sorar).",
                Target = () => TourRect(_globalBar),
                Enter = telnet,
            });

            // ---------------- Kart Dosya Gezgini ----------------
            Action<string, string, Func<Rectangle?>> fileStep = (title, body, target) => steps.Add(new TourStep
            {
                Title = title,
                Body = () => body,
                Target = target,
                Enter = files,
            });
            fileStep("Kart Dosya Gezgini",
                     "Kartın dosyalarını Windows Gezgini gibi gezersiniz. Üstte gezilecek kart seçilir: listede yalnız bağlı kartlar var, " +
                     "tur sizin kartınızı seçti. Seçili kart bağlı değilse yanında Bağlan çıkar.",
                     () => TourRect(_fileExplorer.TourCardBar));
            fileStep("Adres çubuğu, Geri ve Yenile",
                     "Adres çubuğu bulunduğunuz yolu gösterir; bir parçasına tıklayınca oraya dönersiniz. Geri (Backspace) bir üst klasöre çıkar, " +
                     "Yenile (F5) listeyi kartın güncel haliyle yeniler.",
                     () => TourRect(_fileExplorer.TourBack, _fileExplorer.TourRefresh, _fileExplorer.TourCrumbs));
            fileStep("Cihazlar ve dosyalar",
                     "Önce kartın cihazları (devs) listelenir; /ata ve /bd disklerinin boş / toplam alanı doluluk çubuğuyla görünür. " +
                     "Çift tıkla girin (girilemeyen cihazda uyarı çıkar). Dosyaya çift tık: salt okunur görüntüler.",
                     () => TourRect(_fileExplorer.TourList));
            fileStep("Yeni klasör",
                     "Bulunduğunuz klasörde yeni bir klasör oluşturur (Ctrl+Shift+N).",
                     () => TourRect(_fileExplorer.TourNewFolder));
            fileStep("Yükle",
                     "Bilgisayardan dosya ya da klasör seçip bulunduğunuz klasöre yükler (FTP üzerinden). Aynı işi sürükle-bırakla da yapabilirsiniz.",
                     () => TourRect(_fileExplorer.TourUpload));
            fileStep("FTP ayarları",
                     "Dişli: bu kartın FTP bilgileri (karttan otomatik okunur), bağlantı sınaması ve klasör ayarları. Çöp kutusu: yükleme " +
                     "sırasında FTP sunucusuna bırakılan kopyaları siler.",
                     () => TourRect(_fileExplorer.TourFtp));
            fileStep("Ham cevap",
                     "Kartın son komuta verdiği cevabı olduğu gibi gösterir; bir işlem beklendiği gibi gitmezse nedenini görmek için.",
                     () => TourRect(_fileExplorer.TourRaw));
            steps.Add(new TourStep
            {
                Title = "Sağ tık menüsü",
                Body = () => "Dosya ve klasör işlemleri sağ tık menüsünde.",
                Task = "Bir klasöre girip bir dosyaya ya da klasöre sağ tıklayın.",
                Target = () => TourRect(_fileExplorer.TourCrumbs, _fileExplorer.TourList),
                Available = connected,
                WaitFor = () => _fileExplorer.TourItemMenu.Visible,
                Enter = files,
            });
            steps.Add(new TourStep
            {
                Title = "Silme, kaydetme, ad değiştirme",
                Body = () => "Yeniden adlandır (F2): adı kartta değiştirir.\n" +
                             "Sil (Delete): onay sorar; klasör \"yalnız boşsa\" ya da içindekilerle birlikte silinir.\n" +
                             "Bilgisayara kaydet: dosyayı / klasörü bilgisayarınızda seçtiğiniz yere indirir.\n\n" +
                             "Ayrıca görüntüle, varsayılan uygulamayla / birlikte aç (salt okunur kopya), taşı ve kopyala. " +
                             "EFI klasörü kartın açılışı için gerekli olduğundan silinemez, taşınamaz.",
                Target = () => _fileExplorer.TourItemMenu.Visible ? _fileExplorer.TourItemMenu.Bounds : TourRect(_fileExplorer.TourList),
                Enter = files,
            });
            fileStep("Çoklu seçim",
                     "Ctrl+A tümünü seçer, Ctrl + tık öğe ekler / çıkarır, Shift + tık aralık seçer. Seçili öğeler birlikte silinir " +
                     "(tek onay), bilgisayara kaydedilir (tek ilerleme penceresi), taşınır / kopyalanır ve sürüklenir. Yeniden adlandırma, " +
                     "görüntüleme ve birlikte açma tek öğe içindir. Durum satırında seçimin özeti görünür.",
                     () => TourRect(_fileExplorer.TourList));
            fileStep("Sürükle-bırak",
                     "Karta: Windows Gezgini'nden ya da masaüstünden dosya / klasörü bu listeye sürükleyin; bulunduğunuz klasöre yüklenir.\n" +
                     "Bilgisayara: listedeki öğeyi (ya da seçili öğeleri) masaüstüne veya açık bir klasöre sürükleyin; bıraktığınızda karttan indirilir.\n" +
                     "Liste içinde: bir klasörün üstüne bırakmak taşır, Ctrl basılıysa kopyalar.",
                     () => TourRect(_fileExplorer.TourList));
            fileStep("Klasör yükleme",
                     "Klasör yüklerken bir dosya FTP'ye gönderilemez ya da kartta kopyalanamazsa yükleme durmaz: o dosya atlanır, " +
                     "kalanlar yüklenir. Sonunda kartta her dosyanın boyutu bilgisayardakiyle karşılaştırılır. Yüklenemeyenler sonda " +
                     "listelenir (ekranda ilk 5'i, Olay günlüğünde hepsi nedenleriyle).",
                     () => TourRect(_fileExplorer.TourUpload));
            fileStep("Büyük dosyalar ve ilerleme",
                     "64 MB'tan büyük dosyalar iki yönde de (klasörlerin içindekiler dahil) 64 MB'lık parçalar halinde aktarılır; kart " +
                     "tek seferde dev bir dosyayla uğraşmaz. Aktarımdan önce hedef diskte (kartta ya da bilgisayarda) yer olup olmadığına " +
                     "bakılır. Kart içinde büyük dosya kopyalama / taşımada da ilerleme penceresi açılır.\n\n" +
                     "Büyük aktarımlarda ilerleme penceresi açılır: yüzde, aktarılan / toplam, FTP ve kartın o anki hızı, bu hızlarla " +
                     "hesaplanan kalan süre. İptal FTP aktarımını hemen keser, kartta en geç 8 MB'lık bir blok sonra durur ve yarım " +
                     "kalan dosyayı siler. Yüklemede \"Arka planda sürdür\" pencereyi kapatır, aktarım sürer.\n\n" +
                     "Aktarım sürerken o karta komut gönderilmez (komut satırda bekler); aktarım sonunda boyut doğrulanır. Bağlantı " +
                     "koparsa Vision yeniden bağlanınca kartta açık kalan dosyaları kapatır, belleği bırakır ve yarım dosyayı siler; " +
                     "aktarım sürerken Vision kapatılırsa önce sorar.",
                     () => TourRect(_fileExplorer.TourList));

            // ---------------- Seri ----------------
            Action serial = () =>
            {
                ShowTab(MainTab.Serial);
                if (_split.Panel1Collapsed) SetSidebarCollapsed(false);   // port listesi sol menüde: tur için açılır
            };
            steps.Add(new TourStep
            {
                Title = "Seri Kanal sekmesi",
                Body = () => "Kartlara Telnet'in yanında COM portundan (USB-seri çevirici) da bağlanabilirsiniz; TeraTerm açmanıza gerek kalmaz. " +
                             "Telnet'ten bağımsızdır: kartın ağı yokken, boot sırasında ya da bootrom'dayken de çalışır.\n\n" +
                             "Solda bilgisayarda görünen portlar Windows'taki adlarıyla listelenir; yeşil nokta: açık.",
                Target = () => TourRect(_serialView.TourPorts),
                Enter = serial,
            });
            steps.Add(new TourStep
            {
                Title = "Port açma ve ayarlar",
                Body = () => "Porta çift tıklayın ya da seçip Aç'a basın: pencere açılır ve port açılır. Ayarlar…: baud rate, data, parity, stop, " +
                             "akış denetimi ve gönderme gecikmesi; kartın seri ayarlarıyla aynı olmalı (varsayılan 115200 8N1).\n\n" +
                             "Port numarası takılan USB girişine göre değişebileceği için porta bir ad verin (ör. \"Kart 3\").",
                Target = () => TourRect(_serialView.TourButtons),
                Enter = serial,
            });
            steps.Add(new TourStep
            {
                Title = "Seri Kanal pencereleri",
                Body = () => "En fazla " + SerialView.MaxViews + " port aynı anda, Telnet'teki gibi ızgarada; her pencere büyütülebilir.\n\n" +
                             "İki yoldan yazılır: alttaki komut satırına yazıp düzenleyin, Enter ile gönderin (↑ / ↓, tekerlek, Ctrl+R geçmiş) — " +
                             "ya da TeraTerm gibi terminale tıklayıp doğrudan yazın: her tuş anında karta gider (Backspace, oklar, F2, F10, Del…).\n\n" +
                             "Seçili metin Ctrl+C ile kopyalanır (seçim yoksa karta kesme gider), Ctrl+V yapıştırır. Yukarıdaki bir yere bakarken " +
                             "gelen çıktı ekranı kaydırmaz. Ekran logs\\SeriKanalLoglari klasörüne kaydedilir.\n\n" +
                             "BIOS / boot manager gibi tam ekran gösterimlerde pencere kendiliğinden TeraTerm'deki gibi Ekran görünümüne geçer; " +
                             "başlıktaki ekran / kitap düğmesiyle elle de geçilir.",
                Target = () => TourRect(_serialView.TourGrid),
                Enter = serial,
            });

            // ---------------- Sentinel ----------------
            steps.Add(new TourStep
            {
                Title = "Sentinel",
                Body = () => "Sentinel, kartın içinde çalışan küçük bir web sunucusudur; kartın sağlık sayfasını (CPU, task, socket…) yayınlar. " +
                             "Voltran imajlarında bulunur.\n\nKartınızdaki güncel imaj Voltran mı?",
                Target = cardPart(v => new[] { v.TourSentinel }),
                Available = connected,
                Enter = telnet,
                Choices = new List<TourChoice>
                {
                    new TourChoice { Label = "Evet, Voltran", Target = "sentinel-start" },
                    new TourChoice { Label = "Hayır", Target = "sentinel-general" },
                },
            });
            steps.Add(new TourStep
            {
                Id = "sentinel-general",
                Title = "Sentinel sekmesi",
                Body = () => "İmajında Sentinel bulunan bir kartta, kart penceresindeki nabız düğmesi karta " + SentinelTracker.StartCommand +
                             " gönderir ve Vision kartın " + SentinelTracker.Port + " portunu izler. Sunucu cevap verince kartın sağlık sayfası " +
                             "(CPU, task, socket…) bu sekmede, tarayıcı açmadan görünür. Sayfa kendini yeniler; başka sekmeye geçince de " +
                             "arka planda açık kalır. Durdurmak için aynı düğme (" + SentinelTracker.StopCommand + ").",
                Target = () => TourRect(_sentinelView),
                Enter = () => ShowTab(MainTab.Sentinel),
                NextId = "library",
            });
            steps.Add(new TourStep
            {
                Id = "sentinel-start",
                Title = "Sentinel'i başlatın",
                Body = () => "Düğme karta " + SentinelTracker.StartCommand + " gönderir; Vision kartın " + SentinelTracker.Port +
                             " portunu yoklar ve sunucu cevap verince düğme yeşil olur.",
                Task = "Kart penceresindeki nabız düğmesine basın.",
                Target = cardPart(v => new[] { v.TourSentinel }),
                Available = hasView,
                WaitFor = () =>
                {
                    CardView v = TourView();
                    return v != null && v.Session.Sentinel.Status == SentinelStatus.Running;
                },
                Enter = telnet,
            });
            Action sentinelTab = () =>
            {
                ShowTab(MainTab.Sentinel);
                if (_split.Panel1Collapsed) SetSidebarCollapsed(false);   // kart listesi sol menüde: tur için açılır
                CardView v = TourView();
                if (v != null) _sentinelView.SelectCard(v.Session.Card);
            };
            steps.Add(new TourStep
            {
                Title = "Sentinel sekmesi: kartlar",
                Body = () => "Kartlar ve Sentinel durumları. Bir karta tıklayınca sayfası sağda açılır. Kart penceresinde nabız düğmesine " +
                             "sağ tıklayıp \"Sentinel sekmesinde aç\" ile de buraya gelinir.",
                Target = () => TourRect(_sentinelView.TourCards),
                Enter = sentinelTab,
            });
            steps.Add(new TourStep
            {
                Title = "Sayfa çubuğu",
                Body = () => "Sayfanın adresi, Yenile (F5) ve Başlat / Durdur. Sayfa kendini yeniler; ayrıca bir şey seçmeniz gerekmez.",
                Target = () => TourRect(_sentinelView.TourBar),
                Enter = sentinelTab,
            });
            steps.Add(new TourStep
            {
                Title = "Kartın sağlık sayfası",
                Body = () => "Kartın Sentinel sayfası tarayıcı açmadan burada. Başka sekmeye geçseniz de arka planda açık kalır; döndüğünüzde " +
                             "kaldığı yerden sürer. İşiniz bitince nabız düğmesiyle durdurabilirsiniz.",
                Target = () => TourRect(_sentinelView.TourPage),
                Enter = sentinelTab,
            });

            // ---------------- Komut Kütüphanesi ----------------
            Action<string, string, Func<Rectangle?>> libStep = (title, body, target) => steps.Add(new TourStep
            {
                Title = title,
                Body = () => body,
                Target = target,
                Available = () => { commands(); return target() != null; },
                Enter = commands,
            });
            int libStart = steps.Count;
            libStep("Komut Kütüphanesi",
                    "VxWorks 6.4 komutları modüllere ayrılmış. Modülü açıp bir komut seçin; tümünü genişlet / daralt düğmeleri listenin üstünde.",
                    () => TourRect(_commandLibrary.TourTree));
            libStep("Arama",
                    "Komut adına, açıklamaya ya da modüle göre arar (Ctrl+F). Esc aramayı temizler.",
                    () => TourRect(_commandLibrary.TourSearch));
            libStep("Komut sayfası",
                    "Seçilen komutun açıklaması, yazılışı ve örnek çıktısı. Kütüphane Vision'a gömülüdür ve salt okunurdur; yazılışı Kopyala ile panoya alabilirsiniz.",
                    () => TourRect(_commandLibrary.TourDetail));
            libStep("Karta aktar",
                    "Komutu seçtiğiniz kartın komut satırına yazar — göndermez; parametreleri düzenleyip Enter'a basarsınız.",
                    () => TourRect(_commandLibrary.TourTransfer));
            steps[libStart].Id = "library";   // Sentinel'in "Hayır" dalı buraya döner

            // ---------------- Kapanış ----------------
            steps.Add(new TourStep
            {
                Id = "themes",
                Title = "Temalar",
                Body = () => "21 hazır tema: Vision temaları ve popüler editör temaları (Dark Modern, Dracula, Nord…). Temayı özelleştir ile " +
                             "renkleri değiştirip anlık görebilirsiniz. Seçili tema menüde işaretli görünür.",
                Target = () => TourRect(_themeBtn),
                Enter = telnet,
            });
            steps.Add(new TourStep
            {
                Title = "Yardım",
                Body = () => "Kullanım Kılavuzu (F1) her özelliği ayrıntılı anlatır. Bu turu buradan, Uygulama turu ile istediğiniz zaman yeniden açabilirsiniz.",
                Target = () => TourRect(_helpBtn),
                Enter = telnet,
            });
            steps.Add(new TourStep
            {
                Title = "Kısayollar",
                Body = () => "Alttaki durum çubuğu son işlemi ve kısayol ipuçlarını gösterir. En çok kullanılanlar:",
                Target = () => TourRect(_statusBar),
                Enter = telnet,
                Illustration = DrawTourShortcuts,
                IllustrationHeight = 118,
            });
            steps.Add(new TourStep
            {
                Title = "Hazırsınız",
                Body = () => "Turu tamamladınız. İyi çalışmalar!",
                Enter = telnet,
            });
            return steps;
        }

        // ---------- Tur çizimleri ----------

        private static void DrawTourStates(Graphics g, Rectangle r)
        {
            var items = new[] { CardState.Connected, CardState.Connecting, CardState.Recovering, CardState.Error, CardState.Disconnected, CardState.Rebooting };
            var labels = new[] { "Bağlı", "Bağlanıyor", "Yeniden bağlanıyor", "Hata", "Bağlı değil", "Yeniden başlatılıyor" };
            int colW = (r.Width - 16) / 3;
            for (int i = 0; i < items.Length; i++)
            {
                int x = r.X + 12 + (i % 3) * colW, y = r.Y + 12 + (i / 3) * 28;
                using (var b = new SolidBrush(Theme.StateColor(items[i]))) g.FillEllipse(b, x, y + 3, 12, 12);
                TextRenderer.DrawText(g, labels[i], Theme.UiSmall, new Point(x + 18, y + 1), Theme.Text);
            }
        }

        private static void DrawTourHighlights(Graphics g, Rectangle r)
        {
            Font mono = Theme.Mono;
            int y = r.Y + 8;
            Action<string[], Color[]> line = (parts, backs) =>
            {
                int x = r.X + 10;
                for (int i = 0; i < parts.Length; i++)
                {
                    Size sz = TextRenderer.MeasureText(g, parts[i], mono, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    if (backs[i] != Color.Empty)
                        using (var b = new SolidBrush(backs[i])) g.FillRectangle(b, x - 1, y, sz.Width + 2, sz.Height);
                    Color fore = backs[i] != Color.Empty ? Color.FromArgb(20, 20, 20) : Theme.Terminal;
                    TextRenderer.DrawText(g, parts[i], mono, new Point(x, y), fore, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    x += sz.Width;
                }
                y += 21;
            };
            Color none = Color.Empty, yellow = Color.FromArgb(255, 214, 0), red = Color.FromArgb(229, 57, 53);
            line(new[] { "-> ifShow \"motetsec0\"" }, new[] { none });
            line(new[] { "motetsec0: link ", "up", " 1000 Mbps" }, new[] { none, Color.FromArgb(67, 160, 71), none });
            line(new[] { "tNet0: ", "ERROR", " checksum on port 2" }, new[] { none, red, none });
        }

        private static void DrawTourShortcuts(Graphics g, Rectangle r)
        {
            var rows = new[]
            {
                new[] { "Ctrl+N", "Kart ekle" }, new[] { "Ctrl+1 … 5", "Sekmeler" },
                new[] { "Ctrl+R", "Komut geçmişinde ara" }, new[] { "F1", "Kullanım Kılavuzu" },
                new[] { "F2", "Ad değiştir" }, new[] { "F5", "Yenile" },
                new[] { "Ctrl + tekerlek", "Yazı boyutu" }, new[] { "Ctrl+B", "Sol menü" },
            };
            int colW = (r.Width - 12) / 2;
            for (int i = 0; i < rows.Length; i++)
            {
                int x = r.X + 10 + (i % 2) * colW, y = r.Y + 8 + (i / 2) * 26;
                TextRenderer.DrawText(g, rows[i][0], Theme.UiBold, new Point(x, y), Theme.Accent);
                TextRenderer.DrawText(g, rows[i][1], Theme.UiSmall, new Point(x + 96, y + 2), Theme.Text);
            }
        }
    }

    /// <summary>Sekme şeridindeki düz sekme düğmesi (etkin sekmenin altında vurgu çizgisi).</summary>
    internal sealed class TabStripButton : Control
    {
        private bool _active, _hover;
        private IconKind _icon;

        public TabStripButton(string text, IconKind icon)
        {
            Text = text;
            _icon = icon;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = new Font("Segoe UI Semibold", 9.5f);
            BackColor = Theme.Sidebar;
            Cursor = Cursors.Hand;
            Width = TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + 16 + 8 + 32;
        }

        public bool Active
        {
            get { return _active; }
            set { _active = value; Invalidate(); }
        }

        /// <summary>false: sekme değil, şeritteki bir düğme (Yardım, tema) — etkin çizgisi yok.</summary>
        public bool IsTab { get; set; } = true;

        public IconKind Icon
        {
            get { return _icon; }
            set { _icon = value; Invalidate(); }
        }

        /// <summary>Simge rengi (boşsa yazı rengi).</summary>
        public Color IconColor { get; set; }

        private bool _badge;

        /// <summary>Simgenin sağ üstünde bildirim noktası (ör. yeni sürüm var — G63.1).</summary>
        public bool Badge
        {
            get { return _badge; }
            set { if (_badge == value) return; _badge = value; Invalidate(); }
        }

        /// <summary>Genişliği yazıya göre yeniden hesaplar (metin değişince).</summary>
        public void FitToText()
        {
            Width = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + 16 + 8 + 32;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (var bg = new SolidBrush(Theme.Sidebar)) g.FillRectangle(bg, ClientRectangle);
            if (_hover && !_active)
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var path = IconRenderer.RoundRect(new RectangleF(4.5f, 6.5f, Width - 9, Height - 14), 5))
                using (var b = new SolidBrush(Theme.Hover)) g.FillPath(b, path);
            }
            Color fore = _active || _hover ? Theme.Text : Theme.TextMuted;
            Size ts = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding);
            int x = (Width - (16 + 8 + ts.Width)) / 2;
            Color iconColor = _active ? Theme.Accent : !IconColor.IsEmpty ? IconColor : fore;
            IconRenderer.Draw(g, _icon, new RectangleF(x, (Height - 16) / 2f - 1, 16, 16), iconColor);
            if (_badge)
            {
                // Telefondaki bildirim noktası gibi: simgenin sağ üstünde, arka plan renginde halkayla ayrılmış sarı nokta
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float cx = x + 14.5f, cy = (Height - 16) / 2f + 1;
                using (var ring = new SolidBrush(Theme.Sidebar)) g.FillEllipse(ring, cx - 5.5f, cy - 5.5f, 11, 11);
                using (var dot = new SolidBrush(Theme.Warning)) g.FillEllipse(dot, cx - 4f, cy - 4f, 8, 8);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x + 24, 0, ts.Width + 4, Height - 2), fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            if (_active && IsTab)
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var path = IconRenderer.RoundRect(new RectangleF(12, Height - 3, Width - 24, 4), 1.5f))
                using (var line = new SolidBrush(Theme.Accent)) g.FillPath(line, path);
            }
        }
    }
}
