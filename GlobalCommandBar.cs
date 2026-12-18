using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Ana pencerenin altındaki genel komut çubuğu: yazılan komutu çalışma alanında AÇIK olan
    /// tüm kartlara gönderir. Kart komut satırlarından görsel olarak ayrışır (vurgu renkli şerit ve etiket).
    /// Komut geçmişi kartlarla ortak ve kalıcıdır (yukarı / aşağı ok, Ctrl+R ya da geçmiş düğmesiyle arama).
    /// </summary>
    public sealed class GlobalCommandBar : UserControl
    {
        private static Color BarBack { get { return Theme.CommandBarBack; } }
        private static Color FieldBack { get { return Theme.CommandFieldBack; } }
        private static Color FieldBorder { get { return Theme.CommandFieldBorder; } }

        private readonly Func<IList<CardSession>> _targets;
        private readonly CommandHistory _history = new CommandHistory();
        private InputAutoComplete _autoComplete;

        private readonly Label _title = new GlyphLabel { Text = "⇶  TÜM AÇIK KARTLARA", Font = Theme.SectionHeader, ForeColor = Theme.Accent, AutoSize = true, BackColor = Color.Transparent };
        private readonly Label _targetInfo = Theme.MakeLabel("", Theme.UiSmall, Theme.TextMuted);
        private readonly Panel _fieldBorder = new Panel { BackColor = FieldBorder, Padding = new Padding(1) };
        private readonly Panel _field = new Panel { Dock = DockStyle.Fill, BackColor = FieldBack, Padding = new Padding(10, 7, 8, 4) };
        private readonly TextBox _input = new TextBox { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill };
        private readonly IconButton _sendBtn = new IconButton(IconKind.SendAll, IconTone.Primary);   // "Hepsine Gönder"
        private readonly IconButton _historyBtn = new IconButton(IconKind.History, IconTone.Ghost) { IconSize = 15, TabStop = false };
        private readonly Label _result = new GlyphLabel { Font = Theme.UiSmall, ForeColor = Theme.TextMuted, AutoSize = true, BackColor = Color.Transparent };
        private readonly ToolTip _tips = new DarkToolTip();
        private bool _sending;
        private int _targetCount;

        // Hızlı komut, reboot / reboot 2 ve anlık kayıt (tüm açık kartlar)
        private static readonly RepeatGuard Guard = new RepeatGuard(TimeSpan.FromSeconds(4));
        private readonly AppSettings _settings;
        private readonly Action _saveSettings;
        private readonly SplitActionButton _quickBtn = new SplitActionButton { MainIcon = IconKind.Bolt, AccentIcon = true, ToggleIcon = IconKind.ChevronDown };
        private readonly SplitActionButton _rebootBtn = new SplitActionButton { MainIcon = IconKind.Power };
        private readonly IconButton _saveBtn = new IconButton(IconKind.Save, IconTone.Secondary);
        private readonly IconButton _clearAllBtn = new IconButton(IconKind.Clear, IconTone.Secondary);
        private readonly ContextMenuStrip _quickMenu = new ContextMenuStrip();
        private readonly Timer _rebootCooldown = new Timer { Interval = 4000 };

        /// <summary>"Dosyaya kaydet": ekrandaki tüm kartların o anki terminal içeriği ayrı dosyalara kaydedilmeli.</summary>
        public event Action SaveSnapshotsRequested;

        /// <summary>"Tümünü temizle": ekrandaki tüm kartların terminal ekranı temizlenmeli.</summary>
        public event Action ClearAllRequested;

        /// <summary>Tümünü temizle düğmesine basıldı (onay ana pencerede; reboot'taki "Temizleyip yeniden başlat" ClearAllRequested'ı onaysız kullanır).</summary>
        public event Action ClearAllClicked;

        public GlobalCommandBar(Func<IList<CardSession>> openSessions, AppSettings settings, Action saveSettings)
        {
            _targets = openSessions;
            _settings = settings;
            _saveSettings = saveSettings;
            Height = 58;
            BackColor = BarBack;
            DoubleBuffered = true;

            _input.BackColor = FieldBack;
            _input.ForeColor = Theme.Text;
            _input.Font = new Font("Consolas", 10.5f);
            Theme.SetCueBanner(_input, "Komut yazıp Enter'a basın — ekrandaki tüm kartlara aynı anda gönderilir");
            _historyBtn.Dock = DockStyle.Right;
            _historyBtn.Width = 26;
            _historyBtn.Click += (s, e) => ShowHistory();
            _field.Controls.Add(_input);
            _field.Controls.Add(_historyBtn);   // komut alanının sağında: geçmiş + geriye doğru arama
            _fieldBorder.Controls.Add(_field);

            _sendBtn.Width = 40;
            _sendBtn.Height = 34;
            _sendBtn.IconSize = 18;
            _result.AutoSize = false;
            _result.AutoEllipsis = true;
            _result.TextAlign = ContentAlignment.MiddleLeft;

            _quickBtn.Font = Theme.Ui;
            _quickBtn.Height = 34;
            _rebootBtn.Height = 34;
            _saveBtn.Size = new Size(36, 34);
            _clearAllBtn.Size = new Size(36, 34);
            _quickMenu.Renderer = new DarkMenuRenderer();
            _quickMenu.ShowImageMargin = false;
            _saveBtn.SetTip(_tips, "Dosyaya kaydet — ekrandaki HER kartın terminalinde şu an görünen içeriği\nkartın kendi dosyasına kaydeder (kart başına ayrı dosya; sürekli kayıt başlatmaz)");
            _clearAllBtn.SetTip(_tips, "Tümünü temizle — ekrandaki HER kartın terminal ekranını ve geçmişini temizler\n(kartlardaki silgi düğmesiyle aynı işi tüm kartlara bir kerede yapar; onay sorar, karta komut gönderilmez)");
            _clearAllBtn.AccessibleName = "Tüm kartların ekranını temizle";
            Controls.AddRange(new Control[] { _title, _targetInfo, _fieldBorder, _sendBtn, _quickBtn, _rebootBtn, _saveBtn, _clearAllBtn, _result });
            _quickBtn.MainClick += async (s, e) => await RunQuickAsync();
            _quickBtn.ToggleClick += (s, e) => ShowQuickMenu();
            _quickBtn.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) ShowQuickMenu(); };
            _rebootBtn.MainClick += async (s, e) => await RunRebootAsync();
            _rebootBtn.ToggleClick += (s, e) => ToggleReboot();
            _rebootCooldown.Tick += (s, e) => { _rebootCooldown.Stop(); UpdateTargets(); };
            _saveBtn.Click += (s, e) => { var h = SaveSnapshotsRequested; if (h != null) h(); };
            _clearAllBtn.Click += (s, e) => { var h = ClearAllClicked; if (h != null) h(); };   // ana pencere onay sorar
            RefreshQuickButton();
            RefreshRebootButton();

            _historyBtn.SetTip(_tips, "Komut geçmişi (Ctrl+R) — daha önce yazılan tüm komutları listeler ve içinde arar;\nseçilen komut komut satırına yazılır (gönderilmez)");
            _sendBtn.SetTip(_tips, "Hepsine Gönder (Enter)\nYalnızca Telnet sekmesinde açık olan kartlara gönderilir.\nBağlı olmayan açık kartlar atlanır ve raporlanır.");
            _sendBtn.AccessibleName = "Hepsine Gönder";
            _input.KeyDown += Input_KeyDown;
            HistoryWheel.Attach(_input, () => _input.Enabled,
                () => { string prev = _history.Previous(_input.Text); if (prev != null) _autoComplete.SetTextQuiet(prev); },
                () => { string next = _history.Next(); if (next != null) _autoComplete.SetTextQuiet(next); });
            _history.Library = LibraryCompletions.All;                         // geçmişte yoksa kütüphaneden (G61.3)
            _autoComplete = new InputAutoComplete(_input, () => _history);   // ortak, kalıcı geçmişten tamamlama
            _sendBtn.Click += async (s, e) => await SendAsync();
            _field.Click += (s, e) => _input.Focus();

            UpdateTargets();
        }

        public void FocusInput()
        {
            _input.Focus();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int h = Height;
            int left = 18;
            _title.Location = new Point(left, 13);
            _targetInfo.Location = new Point(left, 31);
            int fieldX = left + 178;
            int resultW = Width >= 1300 ? 300 : 180;   // sonuç her zaman görünür kalır
            int y = (h - 34) / 2 + 1;
            // Sağdan sola: [sonuç] [temizle] [kaydet] [reboot ⇄] [hızlı komut] [Hepsine Gönder] [komut alanı]
            int x = Width - 16 - resultW;
            _result.SetBounds(x, y, resultW, 34);
            x -= 12 + _clearAllBtn.Width; _clearAllBtn.Location = new Point(x, y);
            x -= 6 + _saveBtn.Width; _saveBtn.Location = new Point(x, y);
            _rebootBtn.Width = _rebootBtn.GetPreferredSize(Size.Empty).Width;
            x -= 6 + _rebootBtn.Width; _rebootBtn.Location = new Point(x, y);
            x -= 6 + _quickBtn.Width; _quickBtn.Location = new Point(x, y);
            x -= 6 + _sendBtn.Width; _sendBtn.Location = new Point(x, y);
            _fieldBorder.SetBounds(fieldX, y, Math.Max(120, x - 10 - fieldX), 34);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            // Kart komut satırlarından ayırt etmek için üstte vurgu çizgisi ve solda şerit
            using (var top = new SolidBrush(Theme.Accent))
            {
                e.Graphics.FillRectangle(top, 0, 0, Width, 2);
                e.Graphics.FillRectangle(top, 0, 0, 4, Height);
            }
        }

        /// <summary>Hedef kart sayısını günceller (görünümler veya bağlantılar değişince çağrılır).</summary>
        public void UpdateTargets()
        {
            IList<CardSession> targets = _targets();
            _targetCount = targets.Count;
            int connected = targets.Count(t => t.State == CardState.Connected);
            string info = _targetCount == 0 ? "Ekranda kart yok" : _targetCount + " kart ekranda  ·  " + connected + " bağlı";
            if (_targetInfo.Text != info) _targetInfo.Text = info;
            _targetInfo.ForeColor = _targetCount > 0 && connected < _targetCount ? Theme.Warning : Theme.TextMuted;

            bool canSend = _targetCount > 0 && connected > 0 && !_sending;
            if (_sendBtn.Enabled != canSend) _sendBtn.Enabled = canSend;
            if (_quickBtn.Enabled != canSend) _quickBtn.Enabled = canSend;
            bool canReboot = canSend && !_rebootCooldown.Enabled;
            if (_rebootBtn.Enabled != canReboot) _rebootBtn.Enabled = canReboot;
            bool canSave = _targetCount > 0;
            if (_saveBtn.Enabled != canSave) _saveBtn.Enabled = canSave;
            if (_clearAllBtn.Enabled != canSave) _clearAllBtn.Enabled = canSave;
        }

        // ---------- Genel hızlı komut ----------

        // Genel hızlı komutlar (G46): en fazla 5, biri seçili; kartlarınkiyle aynı davranış
        private QuickCommandSet _quickSet;

        private QuickCommandSet QuickSet
        {
            get
            {
                if (_quickSet == null)
                    _quickSet = new QuickCommandSet(
                        () =>
                        {
                            if (_settings.GlobalQuickCommands == null)
                            {
                                List<string> l = null; string a = _settings.GlobalQuickCommand;
                                QuickCommandSet.Normalize(ref l, ref a);
                                _settings.GlobalQuickCommands = l; _settings.GlobalQuickCommand = a;
                            }
                            return _settings.GlobalQuickCommands;
                        },
                        () => _settings.GlobalQuickCommand,
                        v => _settings.GlobalQuickCommand = v,
                        () => { RefreshQuickButton(); if (_saveSettings != null) _saveSettings(); },
                        (title, current, validate) => InputDialog.Ask(FindForm(), "Genel " + title.Substring(0, 1).ToLowerInvariant() + title.Substring(1),
                            "Seçiliyken tıklayınca ekrandaki tüm bağlı kartlara gönderilecek komut:", current, validate));
                return _quickSet;
            }
        }

        private void RefreshQuickButton()
        {
            string cmd = QuickSet.Active;
            _quickBtn.MainText = cmd.Length == 0 ? "Hızlı komut" : cmd;
            Size ts = TextRenderer.MeasureText(_quickBtn.MainText, _quickBtn.Font, Size.Empty, TextFormatFlags.NoPadding);
            _quickBtn.Width = Math.Min(194, Math.Max(128, ts.Width + 9 + 21 + 8 + 24));
            _tips.SetToolTip(_quickBtn, QuickSet.Tip("ekrandaki tüm BAĞLI kartlara birer kez gönderir."));
            _quickBtn.AccessibleName = cmd.Length == 0 ? "Genel hızlı komut ayarla" : "Genel hızlı komut: " + cmd;
            OnResize(EventArgs.Empty);
        }

        private void ShowQuickMenu()
        {
            QuickSet.ShowMenu(_quickMenu, _quickBtn);
        }

        private async Task RunQuickAsync()
        {
            string cmd = QuickSet.Active;
            if (cmd.Length == 0) { QuickSet.AddCommand(); return; }
            await BroadcastAsync(cmd, "genel hızlı komut", false);
        }

        // ---------- Genel reboot / reboot 2 ----------

        private void RefreshRebootButton()
        {
            string cmd = RebootCommands.CommandFor(_settings.GlobalRebootOption);
            _rebootBtn.MainText = cmd;
            _tips.SetToolTip(_rebootBtn, "Sol: \"" + cmd + "\" komutunu ekrandaki tüm bağlı kartlara birer kez gönderir (kartlar yeniden başlar).\n" +
                                         "Sağdaki ⇄: reboot ↔ reboot 2 seçimini değiştirir (hiçbir şey göndermez).");
            OnResize(EventArgs.Empty);
        }

        private void ToggleReboot()
        {
            _settings.GlobalRebootOption = RebootCommands.Toggle(_settings.GlobalRebootOption);   // yalnız seçim
            RefreshRebootButton();
            if (_saveSettings != null) _saveSettings();
        }

        private async Task RunRebootAsync()
        {
            // Onay (G45): tüm kartlar yeniden başlar; varsayılan "Vazgeç"
            string cmd = RebootCommands.CommandFor(_settings.GlobalRebootOption);
            int n = _targets().Count(s => s.State == CardState.Connected);
            if (n == 0) { ShowResult("Ekranda bağlı kart yok — " + cmd + " gönderilmedi.", Theme.Warning, null); return; }
            // Üçüncü seçenek (G50): reboot gönderilir, SONRA genel Temizle düğmesinin yaptığı temizlik (ekrandaki tüm kartlar);
            // önce temizlenince kartların ekoladığı "reboot" temiz ekranda kalıyordu (G64.2)
            int c = ChoiceDialog.Ask(FindForm(), "Tüm kartları yeniden başlat",
                "Ekrandaki " + n + " bağlı karta \"" + cmd + "\" gönderilsin mi?",
                "Kartların hepsi yeniden başlar; bağlantılar kopar, kartlar açılınca Vision kendiliğinden yeniden bağlanır. Kartlarda süren işler yarıda kalır.\n" +
                "\"Temizleyip yeniden başlat\" reboot'u gönderdikten sonra ekrandaki tüm kartların ekranını temizler (genel Temizle düğmesiyle aynı).",
                new[] { "Vazgeç", n == 1 ? "Yeniden başlat" : n + " kartı yeniden başlat", "Temizleyip yeniden başlat" }, 0, new[] { 1, 2 });
            if (c != 1 && c != 2) return;
            bool clear = c == 2;
            if (!Guard.TryEnter(this, DateTime.UtcNow)) return;      // art arda tıklama: 4 sn içinde ikinci kez gitmez
            _rebootCooldown.Stop();
            _rebootCooldown.Start();
            UpdateTargets();
            foreach (CardSession s in _targets().Where(t => t.State == CardState.Connected && !t.InteractiveInputActive && !t.LoginPending))
            {
                s.LogEvent(CardEventLog.Reboot, "\"" + cmd + "\" gönderildi (genel komut çubuğundan" + (clear ? ", ekranlar temizlenerek" : "") + ").");
            }
            await BroadcastAsync(cmd, "genel reboot", false);
            if (clear) { var h = ClearAllRequested; if (h != null) h(); }
        }

        /// <summary>Komutu ekrandaki kartlara (her birine bir kez) gönderir ve sonucu gösterir.</summary>
        private async Task BroadcastAsync(string cmd, string source, bool fromInput)
        {
            if (_sending) return;
            IList<CardSession> targets = _targets();
            if (targets.Count == 0) { ShowResult("Ekranda açık kart yok — komut gönderilmedi.", Theme.Warning, null); return; }
            _sending = true;
            UpdateTargets();
            // Boot ayarları süren kartlar atlanır (1.9): genel komut, hızlı komut ya da reboot kartın sorduğu boot alanına
            // değer olarak gidip ayarı bozardı. Pencereler açılmadan önce belirlenir (yeni açılanlar komutu almalı).
            List<CardSession> busy = targets.Where(t => t != null && t.InteractiveInputActive).Distinct().ToList();
            List<CardSession> login = targets.Where(t => t != null && !t.InteractiveInputActive && t.LoginPending).Distinct().ToList();   // G65.5
            if (OpenBootChangeWindows(targets, cmd)) { _sending = false; UpdateTargets(); return; }   // ayrı bağlantıda (G62)
            BroadcastResult r;
            try { r = await CommandBroadcaster.SendToAllAsync(targets.Where(t => !busy.Contains(t) && !login.Contains(t)).ToList(), cmd, source); }
            finally { _sending = false; UpdateTargets(); }
            foreach (CardSession s in busy) r.Failed.Add(new KeyValuePair<CardSession, string>(s, "boot ayarları sürüyor"));
            foreach (CardSession s in login) r.Failed.Add(new KeyValuePair<CardSession, string>(s, "kullanıcı adı / şifre bekliyor"));
            ReportBroadcast(cmd, r, fromInput);
        }

        /// <summary>
        /// bspBootChange / bootChange: bağlı hedef kartlar için tek pencere açılır — solda kartlar ızgaradaki sırayla (grup,
        /// IP), sağda seçilen kartın boot ekranı (1.9; önceden her karta ayrı pencere açılıyordu). Tek kart: Boot ayarları penceresi.
        /// </summary>
        /// <returns>Komut boot komutuysa true: kartların terminaline gönderilmez (pencere ayrı bağlantı kullanır).</returns>
        private bool OpenBootChangeWindows(IList<CardSession> targets, string cmd)
        {
            if (!BootChangeParser.IsBootChangeCommand(cmd)) return false;
            List<CardSession> cards = targets.Where(t => t != null).Distinct()
                .Where(s => s.State == CardState.Connected && !s.InteractiveInputActive && !s.TransferActive).ToList();
            if (cards.Count == 0) { ShowResult("Boot ayarları için bağlı kart yok.", Theme.Warning, null); return true; }
            try { BootChangeMultiDialog.Begin(cards, FindForm(), cmd); }
            catch (Exception ex) { ErrorText.LogTechnical("boot ayarları penceresi (genel)", ex); }
            return true;
        }

        private async void Input_KeyDown(object sender, KeyEventArgs e)
        {
            if (_autoComplete.HandleKeyDown(e)) return;   // Tab / ↓ / → / Esc
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                await SendAsync();
            }
            else if (e.KeyCode == Keys.Up && !e.Control && !e.Alt)
            {
                e.SuppressKeyPress = true;
                string prev = _history.Previous(_input.Text);
                if (prev != null) _autoComplete.SetTextQuiet(prev);
            }
            else if (e.KeyCode == Keys.Down && !e.Control && !e.Alt)
            {
                e.SuppressKeyPress = true;
                string next = _history.Next();
                if (next != null) _autoComplete.SetTextQuiet(next);
            }
            else if (e.KeyCode == Keys.R && e.Control && !e.Alt)
            {
                e.SuppressKeyPress = true;    // Ctrl+R: geriye doğru arama
                e.Handled = true;
                ShowHistory();
            }
        }

        /// <summary>Komutu komut satırına yazar (gönderilmez) ve odaklanır (Komut Kütüphanesi'nden aktarma).</summary>
        public void InsertCommand(string command)
        {
            _history.ResetNavigation();
            _autoComplete.SetTextQuiet(command ?? "");
            _input.Focus();
            ShowResult("ℹ  Kütüphaneden alındı — düzenleyip Enter ile ekrandaki kartlara gönderin", Theme.TextMuted, null);
        }

        /// <summary>Komut geçmişi penceresini açar; seçilen komut komut satırına yazılır (gönderilmez).</summary>
        private void ShowHistory()
        {
            string query = _input.SelectionLength > 0 ? _input.SelectedText : _input.Text;
            string chosen = CommandHistoryDialog.Pick(FindForm(), _history, query, "Tüm açık kartlar");
            if (chosen == null) return;
            _history.ResetNavigation();
            _autoComplete.SetTextQuiet(chosen);
            _input.Focus();
        }

        private async Task SendAsync()
        {
            if (_sending) return;
            IList<CardSession> targets = _targets();
            string cmd = _input.Text;

            if (targets.Count == 0)
            {
                ShowResult("Ekranda açık kart yok — komut gönderilmedi.", Theme.Warning, null);
                return;
            }

            _sending = true;
            UpdateTargets();
            if (OpenBootChangeWindows(targets, cmd))
            {
                // Komut kartların terminaline gönderilmez: her kart Boot ayarları penceresinde ayrı bağlantıda okunur (G62)
                _sending = false;
                UpdateTargets();
                _history.Add(cmd);
                _input.Clear();
                return;
            }
            BroadcastResult r;
            try
            {
                r = await CommandBroadcaster.SendToAllAsync(targets, cmd);
            }
            finally
            {
                _sending = false;
                UpdateTargets();
            }
            ReportBroadcast(cmd, r, true);
        }

        private void ReportBroadcast(string cmd, BroadcastResult r, bool fromInput)
        {
            if (r.Sent.Count > 0 && fromInput)
            {
                _history.Add(cmd);
                _input.Clear();
            }
            string prefix = fromInput ? "" : "\"" + cmd + "\": ";

            string failedList = string.Join(", ", r.Failed.Select(f => f.Key.Card.Ip + " (" + f.Value + ")"));
            if (r.Failed.Count == 0)
                ShowResult("✓  " + prefix + r.Sent.Count + "/" + r.Total + " karta gönderildi", Theme.Success, null);
            else if (r.Sent.Count == 0)
                ShowResult("✕  " + prefix + "Hiçbir karta gönderilemedi: " + failedList, Theme.Danger, failedList);
            else
                ShowResult("⚠  " + prefix + r.Sent.Count + "/" + r.Total + " karta gönderildi · gönderilemedi: " + failedList, Theme.Warning, failedList);
        }

        public void ShowResult(string text, Color color, string tooltip)
        {
            _result.Text = text;
            _result.ForeColor = color;
            _tips.SetToolTip(_result, tooltip ?? text);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _tips.Dispose(); _quickMenu.Dispose(); _rebootCooldown.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
