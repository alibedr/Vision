using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Bir kartın boot ayarları ekranı (G27, 1.11'de yeniden yazıldı — G62). Kart terminalinden ya da genel komut
    /// çubuğundan bspBootChange / bootChange yazılınca komut ekrandaki terminale GÖNDERİLMEZ: karta kullanıcının görmediği
    /// ikinci bir telnet bağlantısı açılır (<see cref="BackgroundBootConsole"/>; kartın logları ilk oturuma gittiği için bu
    /// bağlantıya log karışmaz). Komut orada çalıştırılır, bütün alanlara Enter basılarak okunur ve liste halinde
    /// gösterilir. Kullanıcı istediği satırın değerini yerinde düzenler; "Karta uygula" komutu yeniden çalıştırıp
    /// değişen alanlara yeni değeri, diğerlerine Enter gönderir, ardından kart yeniden okunup doğrulanır. Pencere
    /// kapanınca arka bağlantı "logout" ile kapatılır. İki yerde kullanılır: tek kartın Boot ayarları penceresi ve genel
    /// komut çubuğundan açılan çok kartlı pencere.
    /// </summary>
    public sealed class BootChangePanel : UserControl
    {
        private const int FooterHeight = 64;

        private static readonly Dictionary<CardSession, BootChangePanel> Active = new Dictionary<CardSession, BootChangePanel>();

        /// <summary>Kartın açık boot ekranı; yoksa null.</summary>
        public static BootChangePanel Find(CardSession session)
        {
            BootChangePanel p;
            return session != null && Active.TryGetValue(session, out p) && !p.IsDisposed && !p._detached ? p : null;
        }

        private enum Stage { Connecting, Reading, Ready, Saving, Failed }

        /// <summary>Listedeki bir alan: kartın değeri ve (varsa) kullanıcının yazdığı yeni değer.</summary>
        internal sealed class Row
        {
            public string Label;
            public string CardValue = "";
            /// <summary>null: değişmedi; "" alanı boşalt; diğer: yeni değer.</summary>
            public string NewValue;
            public bool Uncertain;
            public bool Changed { get { return NewValue != null && NewValue != CardValue; } }
            public string Shown { get { return NewValue ?? CardValue; } }
        }

        public event Action<BootChangePanel> CloseRequested;
        /// <summary>Karta uygulama bitti (başarılı ya da değil).</summary>
        public event Action<BootChangePanel> Finished;
        public event Action<BootChangePanel> StateChanged;

        private readonly CardSession _session;
        private BackgroundBootConsole _console;
        private CancellationTokenSource _cts;
        private string _command;
        private Stage _stage = Stage.Connecting;
        private string _message;
        private Color _messageColor = Theme.TextMuted;
        private bool _lastSaveOk;
        private bool _detached;
        private List<Row> _rows = new List<Row>();
        private List<BootField> _readFields;   // son okumanın alanları (boot ayarı kaydı için)

        private readonly ToolTip _tips = new DarkToolTip();
        private readonly Label _title = Theme.MakeLabel("", Theme.Title, Theme.Text);
        private readonly Label _status = Theme.MakeLabel("", Theme.Ui, Theme.TextMuted);
        private readonly FieldList _list = new FieldList();
        private readonly TextBox _editor = new TextBox { Visible = false, BorderStyle = BorderStyle.FixedSingle };
        private readonly Label _empty = Theme.MakeLabel("", Theme.Ui, Theme.TextMuted);
        private readonly Label _footerHint = Theme.MakeLabel("Bir değere tıklayıp düzenleyin  ·  Enter: onayla  ·  Esc: vazgeç  ·  Ctrl+S: karta uygula", Theme.UiSmall, Theme.TextFaint);
        private readonly Button _save = Theme.MakeButton("Karta uygula", Theme.ButtonKind.Primary);
        private readonly Button _undo = Theme.MakeButton("Değişiklikleri geri al", Theme.ButtonKind.Secondary);
        private readonly Button _reread = Theme.MakeButton("Yeniden oku", Theme.ButtonKind.Secondary);
        private readonly Button _saveRecord = Theme.MakeButton("Bu ayarları kaydet…", Theme.ButtonKind.Secondary);
        private readonly Button _records = Theme.MakeButton("Boot ayarı kayıtları…", Theme.ButtonKind.Secondary);
        private readonly Button _close = Theme.MakeButton("Kapat", Theme.ButtonKind.Secondary);
        private int _editing = -1;

        /// <param name="lockCardInput">Eski davranıştan kalan parametre; arka bağlantıda kartın komut satırı kilitlenmez.</param>
        public BootChangePanel(CardSession session, string command, bool lockCardInput = false)
        {
            _session = session;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            Font = Theme.Ui;
            Active[session] = this;

            // --- Üst: başlık + durum
            var top = new Panel { Dock = DockStyle.Top, Height = 70, BackColor = Theme.Surface };
            top.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, top.Height - 1, top.Width, top.Height - 1); };
            _title.Location = new Point(18, 12);
            _status.Location = new Point(18, 40);
            _status.AutoSize = false;
            _status.Height = 22;
            top.Controls.AddRange(new Control[] { _title, _status });
            top.Resize += (s, e) => _status.Width = Math.Max(100, top.ClientSize.Width - 36);

            // --- Orta: alanlar (değer yerinde düzenlenir)
            var middle = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Input, Padding = new Padding(8, 6, 4, 0) };
            _list.Dock = DockStyle.Fill;
            _empty.AutoSize = false;
            _empty.Dock = DockStyle.Fill;
            _empty.TextAlign = ContentAlignment.MiddleCenter;
            _empty.BackColor = Theme.Input;
            Theme.StyleTextBox(_editor);
            _editor.Font = new Font("Consolas", 10.5f);
            middle.Controls.Add(_editor);
            middle.Controls.Add(_empty);
            middle.Controls.Add(_list);
            Theme.ApplyDarkScrollBars(_list);
            _list.MouseUp += (s, e) => { if (e.Button == MouseButtons.Left) { int i = _list.IndexFromPoint(e.Location); if (i >= 0 && _list.InValueArea(e.X)) BeginEdit(i); } };
            _list.DoubleClick += (s, e) => { if (_list.SelectedIndex >= 0) BeginEdit(_list.SelectedIndex); };
            _list.KeyDown += List_KeyDown;
            _list.Resize += (s, e) => PlaceEditor();
            _list.MouseWheel += (s, e) => CommitEdit(true);
            _editor.KeyDown += Editor_KeyDown;
            _editor.LostFocus += (s, e) => { if (_editing >= 0) CommitEdit(true, false); };
            _tips.SetToolTip(_list, "Değere tıklayın (ya da Enter / F2) ve düzenleyin. Değeri silip onaylamak alanı boşaltır.\nDeğişen alanlar işaretlenir; \"Karta uygula\" ile karta yazılır.");

            // --- Alt: düğmeler
            var footer = new Panel { Dock = DockStyle.Bottom, Height = FooterHeight, BackColor = Theme.Surface };
            footer.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, 0, footer.Width, 0); };
            _footerHint.BackColor = Color.Transparent;
            _save.Width = 130; _undo.Width = 170; _reread.Width = 110; _saveRecord.Width = 160; _records.Width = 170; _close.Width = 90;
            footer.Controls.AddRange(new Control[] { _footerHint, _records, _saveRecord, _reread, _undo, _save, _close });
            footer.Resize += (s, e) => LayoutFooter(footer);
            _tips.SetToolTip(_save, "Değişen alanları karta yazar (Ctrl+S): komut arka bağlantıda yeniden çalıştırılır, değişen alanlara\n" +
                                    "yeni değer, diğerlerine Enter gönderilir; ardından kart yeniden okunup doğrulanır.");
            _tips.SetToolTip(_undo, "Yazdığınız değişiklikleri bırakır; karta bir şey gönderilmez.");
            _tips.SetToolTip(_reread, "Kartın boot ayarlarını yeniden okur.");
            _tips.SetToolTip(_saveRecord, "Kartın okunan boot ayarlarını adıyla saklar (Boot ayarı kayıtları: karşılaştır, geri yükle).");
            _tips.SetToolTip(_records, "Bu kartın boot ayarı kayıtlarını açar.");
            _save.Click += async (s, e) => await SaveAsync();
            _undo.Click += (s, e) => { CommitEdit(false); foreach (Row r in _rows) r.NewValue = null; UpdateView(); };
            _reread.Click += async (s, e) => await RereadAsync();
            _saveRecord.Click += (s, e) => SaveAsRecord();
            _records.Click += (s, e) => BootRecordsDialog.ShowFor(OwnerWindow, _session.Card, _stage == Stage.Ready ? _readFields : null, _command);
            _close.Click += (s, e) => { var h = CloseRequested; if (h != null) h(this); };

            Controls.Add(middle);
            Controls.Add(top);
            Controls.Add(footer);
            Start(command);
        }

        private void LayoutFooter(Panel footer)
        {
            int y = (FooterHeight - _close.Height) / 2;
            int x = footer.ClientSize.Width - 16;
            foreach (Button b in new[] { _close, _save, _undo, _reread, _saveRecord, _records })
            {
                if (!b.Visible) continue;
                x -= b.Width;
                b.Location = new Point(x, y);
                x -= 8;
            }
            _footerHint.Location = new Point(16, (FooterHeight - _footerHint.PreferredHeight) / 2);
            _footerHint.Visible = 16 + _footerHint.PreferredWidth < x;
        }

        // =====================================================================
        // Dışarıya açık durum (pencereler bunları kullanır)
        // =====================================================================

        public CardSession Session { get { return _session; } }

        private bool Busy { get { return _stage == Stage.Connecting || _stage == Stage.Reading || _stage == Stage.Saving; } }
        private bool HasChanges { get { return _rows.Any(r => r.Changed); } }

        /// <summary>Okuma ya da kaydetme sürmüyor.</summary>
        public bool IsOver { get { return !Busy; } }
        /// <summary>Okuma / kaydetme sürüyor ya da uygulanmamış değişiklik var.</summary>
        public bool IsUnfinished { get { return Busy || HasChanges; } }
        /// <summary>Karta yazma sürüyor (pencere kapanırken beklenir).</summary>
        public bool IsSaving { get { return _stage == Stage.Saving; } }
        public bool NeedsCloseConfirm { get { return IsSaving || HasChanges; } }
        public int ChangeCount { get { return _rows.Count(r => r.Changed); } }
        public string CurrentFieldLabel { get { return ChangeCount + " değişiklik"; } }
        public bool AwaitingUser { get { return !Busy && HasChanges; } }
        public bool Succeeded { get { return _lastSaveOk && !HasChanges && !Busy; } }
        public bool QuitByUser { get { return false; } }
        public bool Failed { get { return _stage == Stage.Failed; } }

        public string ListStatus
        {
            get
            {
                switch (_stage)
                {
                    case Stage.Connecting: return "Bağlanılıyor…";
                    case Stage.Reading: return "Okunuyor…";
                    case Stage.Saving: return "Karta uygulanıyor…";
                    case Stage.Failed: return "✕  " + (_message ?? "Yapılamadı");
                }
                if (HasChanges) return ChangeCount + " değişiklik uygulanmadı";
                return _lastSaveOk ? "✓  Uygulandı" : _rows.Count + " alan okundu";
            }
        }

        public Color ListColor
        {
            get
            {
                if (_stage == Stage.Failed) return Theme.Danger;
                if (Busy) return Theme.Accent;
                if (HasChanges) return Theme.Warning;
                return _lastSaveOk ? Theme.Success : Theme.TextMuted;
            }
        }

        public void FocusInput() { if (_list.Visible) _list.Focus(); }

        /// <summary>Kapatırken: uygulanmamış değişiklik varsa karta uygular (bitince Finished).</summary>
        public void FinishRest() { if (HasChanges && !Busy) { var t = SaveAsync(); } }

        private IWin32Window OwnerWindow
        {
            get
            {
                Form f = FindForm();
                if (f == null) return this;
                return f.Owner ?? (IWin32Window)f;
            }
        }

        // =====================================================================
        // Okuma / yazma
        // =====================================================================

        /// <summary>Pencere açılınca (ya da komut yeniden yazılınca): kart yeniden okunur. Kaydetme sürüyorsa bir şey yapılmaz.</summary>
        public void Start(string command)
        {
            string cmd = BootRecordLogic.NormalizeCommand((command ?? "").Trim());
            if (string.IsNullOrEmpty(cmd)) cmd = BootRecordLogic.Commands[0];
            if (IsSaving || _stage == Stage.Reading || _stage == Stage.Connecting && _console != null) return;
            _command = cmd;
            _title.Text = _command + "  —  " + _session.Card.Label;
            _title.Size = _title.PreferredSize;
            var t = RereadAsync();
        }

        private async Task<bool> EnsureConsoleAsync()
        {
            if (_console != null && _console.Connected) return true;
            if (_console != null) { _console.Release(); _console = null; }
            SetStage(Stage.Connecting, "Karta boot ayarları için arka bağlantı açılıyor…", Theme.Accent);
            try
            {
                BackgroundBootConsole c = await BackgroundBootConsole.AcquireAsync(_session);   // kayıtlar penceresiyle ortak
                if (_detached) { c.Release(); return false; }
                _console = c;
                return true;
            }
            catch (Exception ex)
            {
                SetStage(Stage.Failed, ex.Message, Theme.Danger);
                return false;
            }
        }

        private async Task RereadAsync()
        {
            if (Busy && _stage != Stage.Connecting) return;
            if (HasChanges && _stage == Stage.Ready)
            {
                int c = ChoiceDialog.Ask(FindForm() ?? (IWin32Window)this, "Yeniden oku", ChangeCount + " değişiklik karta uygulanmadı.",
                    "Yeniden okursanız bu değişiklikler bırakılır.", new[] { "Yeniden oku", "Vazgeç" }, 1, 1);
                if (c != 0) return;
            }
            CommitEdit(false);
            if (!await EnsureConsoleAsync()) return;
            SetStage(Stage.Reading, "Kartın boot ayarları okunuyor (" + _command + ")…", Theme.Accent);
            BootRunResult r = await RunOnConsoleAsync(c => BootChangeRunner.ReadAsync(c, _command, _cts.Token));
            if (_detached) return;
            if (r == null || !r.Ok)
            {
                SetStage(Stage.Failed, "Okunamadı: " + (r != null ? r.Error : "bilinmeyen hata"), Theme.Danger);
                return;
            }
            _readFields = r.Fields;
            _rows = r.Fields.Select(f => new Row { Label = f.Label, CardValue = (f.CardValue ?? "").Trim(), Uncertain = f.Uncertain }).ToList();
            _lastSaveOk = false;
            BootRecordsDialog.ProvideCurrent(_session.Card, r.Fields, _command);
            SetStage(Stage.Ready, r.Fields.Count + " alan okundu. Değiştirmek istediğiniz değere tıklayın; bitince \"Karta uygula\".", Theme.TextMuted);
            if (_list.Items.Count > 0 && _list.SelectedIndex < 0) _list.SelectedIndex = 0;
            FocusInput();
        }

        private async Task<T> RunOnConsoleAsync<T>(Func<IBootConsole, Task<T>> work) where T : class
        {
            _cts = new CancellationTokenSource();
            try { return await _console.UseAsync(work); }
            catch (Exception ex)
            {
                ErrorText.LogTechnical(_session.Card.DisplayName + " boot ayarları (arka bağlantı)", ex);
                SetStage(Stage.Failed, ErrorText.Describe(ex), Theme.Danger);
                return null;
            }
            finally { _cts.Dispose(); _cts = null; }
        }

        /// <summary>Karta uygula: değişen alanlara yeni değer, diğerlerine Enter; ardından okunup doğrulanır.</summary>
        private async Task SaveAsync()
        {
            CommitEdit(true);
            if (Busy || !HasChanges) return;
            List<Row> changes = _rows.Where(r => r.Changed).ToList();
            if (!await EnsureConsoleAsync()) { RaiseFinished(); return; }
            SetStage(Stage.Saving, changes.Count + " alan karta yazılıyor…", Theme.Accent);
            var written = new List<string>();
            BootRunResult w = await RunOnConsoleAsync(c => BootChangeRunner.RunAsync(c, _command, f =>
            {
                Row row = _rows.FirstOrDefault(x => SameLabel(x.Label, f.Label));
                if (row == null || !row.Changed) return "";
                string onCard = (f.CardValue ?? "").Trim();
                if (row.NewValue == onCard && !f.Uncertain) return "";
                written.Add(row.Label + ": \"" + row.CardValue + "\" → \"" + row.NewValue + "\"");
                return row.NewValue.Length == 0 ? BootChangeParser.ClearToken : row.NewValue;
            }, _cts.Token));
            if (_detached) return;
            if (w == null || !w.Ok)
            {
                SetStage(Stage.Ready, "✕  Karta yazılamadı: " + (w != null ? w.Error : "bilinmeyen hata") + "  Değişiklikleriniz duruyor; yeniden deneyebilirsiniz.", Theme.Danger);
                _session.LogEvent(CardEventLog.Boot, _command + " (arka bağlantı) yazılamadı: " + (w != null ? w.Error : "?"));
                RaiseFinished();
                return;
            }

            // Doğrulama: yeniden okunur, yazılan her alan istenen değerde mi?
            SetStage(Stage.Saving, "Yazıldı; kart yeniden okunup doğrulanıyor…", Theme.Accent);
            BootRunResult v = await RunOnConsoleAsync(c => BootChangeRunner.ReadAsync(c, _command, _cts.Token));
            if (_detached) return;
            var expected = changes.ToDictionary(r => r.Label, r => r.NewValue);
            var mismatches = new List<string>();
            if (v != null && v.Ok)
            {
                foreach (KeyValuePair<string, string> kv in expected)
                {
                    BootField f = v.Fields.FirstOrDefault(x => SameLabel(x.Label, kv.Key));
                    string got = f != null ? (f.CardValue ?? "").Trim() : null;
                    if (got == null || f.Uncertain || got != kv.Value) mismatches.Add(kv.Key + ": kartta \"" + (got ?? "?") + "\", istenen \"" + kv.Value + "\"");
                }
                _readFields = v.Fields;
                _rows = v.Fields.Select(f => new Row { Label = f.Label, CardValue = (f.CardValue ?? "").Trim(), Uncertain = f.Uncertain }).ToList();
                BootRecordsDialog.ProvideCurrent(_session.Card, v.Fields, _command);
            }
            _session.LogEvent(CardEventLog.Boot, _command + " (arka bağlantı) — " + written.Count + " alan yazıldı: " + string.Join("; ", written) +
                              (mismatches.Count > 0 ? "  Doğrulanamayan: " + string.Join("; ", mismatches) : ""));
            if (v == null || !v.Ok)
            {
                _lastSaveOk = false;
                SetStage(Stage.Ready, "⚠  Yazıldı ama doğrulama için okunamadı: " + (v != null ? v.Error : "?") + "  \"Yeniden oku\" ile kontrol edin.", Theme.Warning);
            }
            else if (mismatches.Count > 0)
            {
                _lastSaveOk = false;
                SetStage(Stage.Ready, "⚠  " + mismatches.Count + " alan istenen değere getirilemedi: " + string.Join("; ", mismatches), Theme.Warning);
            }
            else
            {
                _lastSaveOk = true;
                string done = changes.Count + " alan karta uygulandı ve doğrulandı.";
                SetStage(Stage.Ready, "✓  " + done + " Yeni boot ayarları genellikle kart yeniden başlatılınca geçerli olur.", Theme.Success);
                // Reboot atılsın mı (G62.8): reboot / reboot 2 kullanıcı seçer, isteyen atmadan devam eder
                try
                {
                    string sent = await RebootOffer.AskAsync(FindForm() ?? (IWin32Window)this, _session, done, _command + " penceresi");
                    if (sent != null && !_detached)
                        SetStage(Stage.Ready, "✓  " + done + " \"" + sent + "\" gönderildi; kart açılınca Vision yeniden bağlanır.", Theme.Success);
                }
                catch (Exception ex)
                {
                    ErrorText.LogTechnical(_session.Card.DisplayName + " reboot", ex);
                    if (!_detached) SetStage(Stage.Ready, "✓  " + done + "  ✕ Reboot gönderilemedi: " + ErrorText.Describe(ex), Theme.Warning);
                }
            }
            RaiseFinished();
        }

        private void RaiseFinished() { var h = Finished; if (h != null) h(this); }

        private static bool SameLabel(string a, string b)
        {
            Func<string, string> n = x => System.Text.RegularExpressions.Regex.Replace(x ?? "", @"\s+", " ").Trim();
            return string.Equals(n(a), n(b), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>"Bu ayarları kaydet…": okunan değerler boot ayarı kaydı olarak saklanır (değişiklikler karta uygulandıktan sonra).</summary>
        private void SaveAsRecord()
        {
            if (_stage != Stage.Ready || _readFields == null) return;
            if (HasChanges)
            {
                ChoiceDialog.Ask(OwnerWindow, "Önce karta uygulayın", ChangeCount + " değişiklik henüz karta uygulanmadı.",
                    "Kayıt, kartın okunan ayarlarıyla oluşturulur. Değişiklikleri önce \"Karta uygula\" ile yazın ya da geri alın.", new[] { "Tamam" }, 0, -1);
                return;
            }
            List<string> unknown = _readFields.Where(f => f.Uncertain).Select(f => f.Label).ToList();
            if (unknown.Count > 0)
            {
                ChoiceDialog.Ask(OwnerWindow, "Kaydedilemedi", "Bazı alanların değeri okunamadı.", string.Join(", ", unknown) + " — \"Yeniden oku\" ile tekrar deneyin.", new[] { "Tamam" }, 0, -1);
                return;
            }
            BootRecord replace;
            string name = BootRecordsDialog.AskNewRecord(OwnerWindow, _session.Card, out replace);
            if (name == null) return;
            BootRecord rec = BootRecordLogic.FromFields(name, _command, _session.Card.Ip, _readFields, DateTime.Now);
            BootRecordsDialog.AddRecord(_session.Card, rec, replace, _command, _session, "Boot ayarları penceresinden");
            SetStage(Stage.Ready, "✓  \"" + rec.Name + "\" kaydedildi (" + rec.Fields.Count + " alan).", Theme.Success);
        }

        // =====================================================================
        // Yerinde düzenleme
        // =====================================================================

        private void BeginEdit(int index)
        {
            if (_stage != Stage.Ready || index < 0 || index >= _rows.Count) return;
            if (_editing >= 0 && _editing != index) CommitEdit(true);
            _editing = index;
            _list.SelectedIndex = index;
            _editor.Text = _rows[index].Shown;
            PlaceEditor();
            _editor.Visible = true;
            _editor.BringToFront();
            _editor.Focus();
            _editor.SelectAll();
        }

        private void PlaceEditor()
        {
            if (_editing < 0 || _editing >= _list.Items.Count) return;
            Rectangle r = _list.GetItemRectangle(_editing);
            Rectangle v = _list.ValueRect(r);
            Point p = _list.Parent.PointToClient(_list.PointToScreen(v.Location));
            _editor.SetBounds(p.X, p.Y + 3, Math.Max(80, v.Width - 8), v.Height - 6);
            if (r.Bottom < 0 || r.Top > _list.ClientSize.Height) CommitEdit(true);
        }

        /// <summary>Düzenlemeyi bitirir; keep: yazılan değer alınır (kartın değeriyle aynıysa değişiklik sayılmaz).</summary>
        private void CommitEdit(bool keep, bool refocus = true)
        {
            if (_editing < 0) return;
            int i = _editing;
            _editing = -1;
            if (keep && i < _rows.Count)
            {
                string v = _editor.Text.Trim();
                _rows[i].NewValue = v == _rows[i].CardValue && !_rows[i].Uncertain ? null : v;
            }
            _editor.Visible = false;
            UpdateView();
            if (refocus && _list.Visible && ContainsFocus) _list.Focus();
        }

        private void Editor_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = e.Handled = true; int i = _editing; CommitEdit(true); if (i + 1 < _rows.Count) _list.SelectedIndex = i + 1; }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = e.Handled = true; CommitEdit(false); }
            else if (e.KeyCode == Keys.Tab || e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                e.SuppressKeyPress = e.Handled = true;
                int next = _editing + (e.KeyCode == Keys.Up || e.Shift ? -1 : 1);
                CommitEdit(true);
                if (next >= 0 && next < _rows.Count) BeginEdit(next);
            }
            else if (e.KeyCode == Keys.S && e.Control) { e.SuppressKeyPress = e.Handled = true; CommitEdit(true); var t = SaveAsync(); }
        }

        private void List_KeyDown(object sender, KeyEventArgs e)
        {
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.F2) && _list.SelectedIndex >= 0) { e.SuppressKeyPress = e.Handled = true; BeginEdit(_list.SelectedIndex); }
            else if (e.KeyCode == Keys.Delete && _list.SelectedIndex >= 0 && _stage == Stage.Ready)
            {
                e.SuppressKeyPress = e.Handled = true;
                Row r = _rows[_list.SelectedIndex];
                r.NewValue = r.Changed ? null : r.NewValue;   // Delete: bu alandaki değişikliği geri al
                UpdateView();
            }
        }

        /// <summary>Pencerenin klavye önizlemesinden: Ctrl+S karta uygula, F5 yeniden oku. İşlendiyse true.</summary>
        public bool HandleKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.S && e.Control) { e.Handled = e.SuppressKeyPress = true; var t = SaveAsync(); return true; }
            if (e.KeyCode == Keys.F5) { e.Handled = e.SuppressKeyPress = true; var t = RereadAsync(); return true; }
            return false;
        }

        // =====================================================================
        // Görünüm
        // =====================================================================

        private void SetStage(Stage stage, string message, Color color)
        {
            _stage = stage;
            _message = message;
            _messageColor = color;
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(UpdateView)); return; }
            UpdateView();
        }

        private void UpdateView()
        {
            if (IsDisposed) return;
            _status.Text = _message ?? "";
            _status.ForeColor = _messageColor;
            bool ready = _stage == Stage.Ready;
            bool changes = HasChanges;
            _save.Enabled = ready && changes;
            _save.Text = changes ? "Karta uygula (" + ChangeCount + ")" : "Karta uygula";
            _undo.Visible = changes;
            _reread.Enabled = !Busy;
            _saveRecord.Enabled = ready && !changes && _readFields != null && _readFields.Count > 0;
            _records.Enabled = true;
            if (_footerHint.Parent != null) LayoutFooter((Panel)_footerHint.Parent);
            _list.SetRows(_rows, _stage == Stage.Ready);
            _list.Visible = _rows.Count > 0;
            _empty.Visible = _rows.Count == 0;
            _empty.Text = _stage == Stage.Failed ? (_message ?? "") : "Kartın boot ayarları okunuyor…";
            var h = StateChanged;
            if (h != null) h(this);
        }

        // =====================================================================
        // Kapatma
        // =====================================================================

        /// <summary>Ekran kapanırken: sürmekte olan okuma iptal edilir, arka bağlantı kapatılır. Birden çok kez çağrılabilir.</summary>
        public void Detach()
        {
            if (_detached) return;
            _detached = true;
            if (HasChanges)
                _session.LogEvent(CardEventLog.Boot, _command + " penceresi uygulanmamış " + ChangeCount + " değişiklikle kapatıldı (karta yazılmadı).");
            try { if (_cts != null) _cts.Cancel(); } catch { }
            BackgroundBootConsole c = _console;
            _console = null;
            if (c != null) c.Release();   // son kullanansa sürmekte olan iş bitince logout ile kapanır
            BootChangePanel p;
            if (Active.TryGetValue(_session, out p) && p == this) Active.Remove(_session);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { Detach(); _tips.Dispose(); }
            base.Dispose(disposing);
        }

        // Uygulama turu (G36) için
        internal Control[] TourStatus { get { return new Control[] { _title, _status }; } }
        internal Control[] TourCurrent { get { return new Control[] { _list }; } }
        internal Control[] TourInput { get { return new Control[] { _list }; } }
        internal Control[] TourActions { get { return new Control[] { _save, _reread }; } }
        internal Control TourList { get { return _list; } }
        internal Control TourLogs { get { return _status; } }
        internal Control[] TourRecords { get { return new Control[] { _records, _saveRecord }; } }
        internal Control TourClose { get { return _close; } }

        // =====================================================================

        /// <summary>Alan listesi: solda alan adı, sağda değer (değişenler vurgulu, eski değer küçük yazıyla).</summary>
        private sealed class FieldList : ListBox
        {
            private readonly Font _mono = new Font("Consolas", 10.5f);
            private readonly Font _small = new Font("Consolas", 8.5f);
            private readonly Font _label = new Font("Segoe UI", 9.75f);
            private List<Row> _rows = new List<Row>();
            private bool _editable;

            public FieldList()
            {
                BorderStyle = BorderStyle.None;
                DrawMode = DrawMode.OwnerDrawFixed;
                IntegralHeight = false;
                ItemHeight = 34;
                BackColor = Theme.Input;
                ForeColor = Theme.Text;
                Font = _label;
            }

            private int LabelWidth { get { return Math.Max(180, Math.Min(320, ClientSize.Width * 40 / 100)); } }

            public bool InValueArea(int x) { return x >= LabelWidth; }

            public Rectangle ValueRect(Rectangle row) { return new Rectangle(row.X + LabelWidth, row.Y, row.Width - LabelWidth - 4, row.Height); }

            public void SetRows(List<Row> rows, bool editable)
            {
                _editable = editable;
                bool same = rows == _rows && Items.Count == rows.Count;
                _rows = rows;
                if (!same)
                {
                    int sel = SelectedIndex;
                    BeginUpdate();
                    Items.Clear();
                    foreach (Row r in rows) Items.Add(r);
                    EndUpdate();
                    if (sel >= 0 && sel < Items.Count) SelectedIndex = sel;
                }
                Cursor = editable ? Cursors.IBeam : Cursors.Default;
                Invalidate();
            }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= _rows.Count) return;
                Row r = _rows[e.Index];
                bool selected = (e.State & DrawItemState.Selected) != 0;
                Graphics g = e.Graphics;
                Color back = selected ? Theme.Selection : (e.Index % 2 == 0 ? Theme.Input : Theme.ZebraRow);
                using (var b = new SolidBrush(back)) g.FillRectangle(b, e.Bounds);
                if (r.Changed) using (var b = new SolidBrush(Theme.Warning)) g.FillRectangle(b, e.Bounds.X, e.Bounds.Y + 4, 3, e.Bounds.Height - 8);
                const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
                var lr = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, LabelWidth - 16, e.Bounds.Height);
                TextRenderer.DrawText(g, r.Label, _label, lr, Theme.TextMuted, f);
                Rectangle vr = ValueRect(e.Bounds);
                if (r.Uncertain && r.NewValue == null)
                {
                    TextRenderer.DrawText(g, "okunamadı", _mono, vr, Theme.Warning, f);
                }
                else if (r.Changed)
                {
                    string nv = r.NewValue.Length == 0 ? "(boşaltılacak)" : r.NewValue;
                    var top = new Rectangle(vr.X, vr.Y + 1, vr.Width, vr.Height / 2 + 3);
                    var bottom = new Rectangle(vr.X, vr.Y + vr.Height / 2 + 1, vr.Width, vr.Height / 2 - 2);
                    TextRenderer.DrawText(g, nv, _mono, top, Theme.Warning, f);
                    TextRenderer.DrawText(g, "kartta: " + (r.CardValue.Length == 0 ? "(boş)" : r.CardValue), _small, bottom, Theme.TextFaint, f);
                }
                else
                {
                    TextRenderer.DrawText(g, r.CardValue.Length == 0 ? "(boş)" : r.CardValue, _mono, vr, r.CardValue.Length == 0 ? Theme.TextFaint : Theme.Text, f);
                }
                using (var pen = new Pen(Theme.RowDivider)) g.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }

            protected override void OnClientSizeChanged(EventArgs e) { base.OnClientSizeChanged(e); Invalidate(); }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { _mono.Dispose(); _small.Dispose(); _label.Dispose(); }
                base.Dispose(disposing);
            }
        }
    }
}
