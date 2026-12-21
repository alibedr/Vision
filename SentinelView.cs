using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Sentinel sekmesi (G28): kartın içindeki Sentinel web sunucusunun sayfası (http://kartIP:8080) uygulamanın İÇİNDE
    /// gösterilir; ayrı bir tarayıcı açılmaz. Solda bağlı kartlar Sentinel durumlarıyla, sağda seçilen kartın sayfası.
    /// Sayfa kendini yeniler; Vision yalnız gösterir. Sunucu çalışmıyorsa sayfanın yerine açıklama ve Başlat düğmesi çıkar.
    /// Sekme görünmüyorken sayfa kapatılır (kart boşuna sorgulanmasın); sekmeye dönünce yeniden açılır.
    /// </summary>
    public sealed partial class SentinelView : UserControl
    {
        private readonly Func<IList<CardConfig>> _cards;
        private readonly Func<CardConfig, CardSession> _sessionOf;   // oturumu olmayan kart için null

        private readonly Panel _top = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Theme.Surface };
        // Kart listesi ana pencerenin sol menüsünde durur (sekmeye göre değişen sol menü): Sidebar ile verilir
        private readonly Panel _left = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar };
        private readonly CardList _list = new CardList();

        /// <summary>Bağlı kartlar listesi: ana pencere bunu sol menüye koyar (Sentinel sekmesindeyken görünür, kapatılabilir).</summary>
        public Control Sidebar { get { return _left; } }
        private readonly Label _listEmpty = Theme.MakeLabel("", Theme.Ui, Theme.TextMuted);
        private readonly Panel _right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Window };
        private readonly Panel _pageBar = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Window };
        private readonly Label _pageTitle = Theme.MakeLabel("", Theme.UiBold, Theme.Text);
        private readonly Label _pageUrl = Theme.MakeLabel("", Theme.Mono, Theme.TextMuted);
        private readonly IconButton _refreshBtn = new IconButton(IconKind.Refresh, IconTone.Ghost);
        private readonly IconButton _toggleBtn = Theme.MakeButton("Başlat", IconKind.Pulse, Theme.ButtonKind.Secondary);
        private readonly Panel _pageHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Input };
        private readonly Label _overlay = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.TextMuted, BackColor = Theme.Input, Font = Theme.Ui };
        private readonly ToolTip _tips = new DarkToolTip();
        private readonly Label _engineNote = Theme.MakeLabel("", Theme.UiSmall, Theme.Warning);
        // Donmuş (kart kopunca son hâliyle kalan) sayfanın üstündeki şerit (G64.8)
        private readonly Label _frozenBar = new Label
        {
            Dock = DockStyle.Top, Height = 32, AutoSize = false, Visible = false, Font = Theme.Ui,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(14, 0, 14, 0),
            BackColor = Theme.WarningBanner, ForeColor = Theme.WarningBannerText,
        };
        /// <summary>
        /// Sentinel'i çalışan (ya da başlatılan) her kartın sayfası arka planda açık tutulur (G28.8): kart, Sentinel'e bağlı bir
        /// tarayıcı olduğu için "Browser bağlandı / bağlantısı kapandı" loglarını basmaz. Görünen yalnız seçili kartınkidir.
        /// </summary>
        private sealed class Slot
        {
            public CardConfig Card;
            public SentinelPage Page;
            public string NavigatedUrl;     // tarayıcıda açık olan adres (yoksa null)
            public DateTime RetryAtUtc;     // sayfa yüklenemediyse yeniden deneme zamanı
            public DateTime NextReloadUtc;  // eski görüntüleyicide düzenli yeniden yükleme
            public bool EverLoaded;         // sayfa en az bir kez yüklendi (donmuş görüntü ancak o zaman anlamlı)
            public bool Frozen;             // kart koptu: sayfa son hâliyle duruyor, Vision yönetmiyor (G64.8)
            public DateTime FrozenAtUtc;
        }

        /// <summary>Arka planda en fazla bu kadar kartın sayfası açık tutulur (her biri bir tarayıcı; bellek).</summary>
        public const int MaxBackgroundPages = 8;
        private readonly Dictionary<CardConfig, Slot> _slots = new Dictionary<CardConfig, Slot>();
        private bool _legacy;                  // Edge görüntüleyicisi başlatılamadı: eski görüntüleyici kullanılır

        // Sayfa kendini yeniler (Vision ayrıca yeniden yüklemez). Yalnız eski görüntüleyicide (WebView2 yok, betikler
        // çalışmayabilir) sayfa bu aralıkla yeniden yüklenir.
        private const int LegacyReloadSeconds = 2;
        private int _reloadEvery;              // 0: sayfanın kendi yenilemesi

        private CardConfig _selected;
        private bool _everShown;               // sekme en az bir kez açıldı (liste ve görünen sayfa ondan sonra)
        private string _listSignature;
        private string _barSignature;

        public SentinelView(Func<IList<CardConfig>> cards, Func<CardConfig, CardSession> sessionOf)
        {
            _cards = cards;
            _sessionOf = sessionOf;
            BackColor = Theme.Window;
            BuildLayout();
        }

        // =====================================================================
        // Yerleşim
        // =====================================================================

        private void BuildLayout()
        {
            var title = Theme.MakeLabel("Sentinel", Theme.Title, Theme.Text);
            title.Location = new Point(18, 9);
            var hint = Theme.MakeLabel("Kartın sağlık sayfası (CPU, task, socket) — kartın içindeki web sunucusundan (port " + SentinelTracker.Port +
                                       "), uygulamanın içinde. Başlatmak için kart penceresindeki nabız düğmesini kullanın.",
                                       Theme.UiSmall, Theme.TextMuted);
            hint.Location = new Point(19, 34);
            _top.Controls.AddRange(new Control[] { title, hint });
            _top.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, _top.Height - 1, _top.Width, _top.Height - 1); };

            // Sol: kartlar
            var caption = Theme.MakeLabel("BAĞLI KARTLAR", Theme.SectionHeader, Theme.TextMuted);
            caption.Dock = DockStyle.Top;
            caption.AutoSize = false;
            caption.Height = 34;
            caption.Padding = new Padding(14, 12, 0, 0);
            caption.BackColor = Theme.Sidebar;
            _list.Dock = DockStyle.Fill;
            _list.SelectedIndexChanged += (s, e) =>
            {
                var c = _list.SelectedIndex >= 0 ? _list.Items[_list.SelectedIndex] as CardConfig : null;
                if (c != null && c != _selected) { _selected = c; Tick(); }
            };
            _listEmpty.AutoSize = false;
            _listEmpty.Dock = DockStyle.Fill;
            _listEmpty.TextAlign = ContentAlignment.MiddleCenter;
            _listEmpty.BackColor = Theme.Sidebar;
            _listEmpty.Padding = new Padding(12);
            _listEmpty.Text = "Bağlı kart yok.\n\nKart Gezgini'nden bir karta bağlanın.";
            _left.Controls.Add(_list);
            _left.Controls.Add(_listEmpty);
            _left.Controls.Add(caption);
            Theme.ApplyDarkScrollBars(_list);

            // Sağ: sayfa çubuğu + sayfa
            _refreshBtn.Size = new Size(32, 32);
            _refreshBtn.SetTip(_tips, "Sayfayı yenile (F5)");
            _refreshBtn.Click += (s, e) => ReloadPage();
            _toggleBtn.Height = 32;
            _toggleBtn.Width = 110;
            _toggleBtn.Click += async (s, e) => await ToggleAsync();
            _engineNote.Visible = false;
            _pageBar.Controls.AddRange(new Control[] { _pageTitle, _pageUrl, _engineNote, _refreshBtn, _toggleBtn });
            _pageBar.Resize += (s, e) => LayoutPageBar();
            _pageBar.Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, _pageBar.Height - 1, _pageBar.Width, _pageBar.Height - 1); };
            _pageHost.Controls.Add(_overlay);
            _right.Controls.Add(_pageHost);
            _right.Controls.Add(_frozenBar);
            _right.Controls.Add(_pageBar);

            Controls.Add(_right);
            Controls.Add(_top);
        }

        private void LayoutPageBar()
        {
            int w = _pageBar.ClientSize.Width;
            _toggleBtn.Location = new Point(w - 14 - _toggleBtn.Width, 8);
            _refreshBtn.Location = new Point(_toggleBtn.Left - 6 - _refreshBtn.Width, 8);
            _pageTitle.Location = new Point(16, 15);
            _pageTitle.Size = _pageTitle.PreferredSize;
            _pageUrl.Location = new Point(_pageTitle.Right + 12, 15);
            _pageUrl.Size = _pageUrl.PreferredSize;
            _engineNote.Size = _engineNote.PreferredSize;
            _engineNote.Location = new Point(_refreshBtn.Left - 12 - _engineNote.Width, 17);
            int urlLimit = _engineNote.Visible && _engineNote.Text.Length > 0 ? _engineNote.Left : _refreshBtn.Left;
            _pageUrl.Visible = _pageUrl.Right < urlLimit - 8;
        }

        // =====================================================================
        // Dışarıdan
        // =====================================================================

        /// <summary>Kartı seçer (kart penceresinden "Sentinel sekmesinde aç").</summary>
        public void SelectCard(CardConfig card)
        {
            _selected = card;
            _listSignature = null;
            Tick();
        }

        /// <summary>
        /// Ana pencerenin zamanlayıcısından her zaman çağrılır. Sentinel'i çalışan / başlatılan kartların sayfaları, sekme
        /// hiç açılmamış olsa da arka planda açılır ve açık kalır (G28.6, G28.8); Sentinel durdurulunca kapatılır. Kart
        /// bağlantısı beklenmedik şekilde kopunca (ya da reboot'ta) sayfa son hâliyle kalır (G64.8).
        /// </summary>
        public void Tick()
        {
            ManagePages();
            if (Visible) _everShown = true;
            if (!_everShown) return;
            RefreshList();
            RefreshPage();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) Tick();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5) { ReloadPage(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // =====================================================================
        // Kart listesi
        // =====================================================================

        private sealed class Row
        {
            public CardConfig Card;
            public SentinelStatus Status;
            public bool Frozen;
        }

        private bool IsFrozen(CardConfig c)
        {
            Slot sl;
            return c != null && _slots.TryGetValue(c, out sl) && sl.Frozen;
        }

        /// <summary>Bağlı kartlar + bağlantısı kopmuş ama Sentinel sayfası son hâliyle duran kartlar (G64.8).</summary>
        private List<Row> ConnectedRows()
        {
            var rows = new List<Row>();
            foreach (CardConfig c in _cards())
            {
                CardSession s = _sessionOf(c);
                bool frozen = IsFrozen(c);
                if (s == null || (s.State != CardState.Connected && !frozen)) continue;
                rows.Add(new Row { Card = c, Status = s.Sentinel.Status, Frozen = frozen });
            }
            // Çalışanlar üstte, sonra kopmuş kartın son görüntüsü, sonra gruptaki sıra
            return rows.OrderBy(r => r.Status == SentinelStatus.Running && !r.Frozen ? 0 : r.Frozen ? 1 : r.Status == SentinelStatus.Stopped ? 3 : 2).ToList();
        }

        private void RefreshList()
        {
            List<Row> rows = ConnectedRows();
            if (_selected != null && rows.All(r => r.Card != _selected)) _selected = null;
            if (_selected == null)
            {
                Row first = rows.FirstOrDefault(r => r.Status == SentinelStatus.Running) ?? rows.FirstOrDefault();
                _selected = first != null ? first.Card : null;
            }

            string sig = string.Join("|", rows.Select(r => r.Card.Ip + r.Card.Label + ":" + r.Status + (r.Frozen ? "*" : ""))) + "#" + (_selected != null ? _selected.Ip + _selected.Label : "");
            if (sig == _listSignature) return;
            _listSignature = sig;

            _list.StatusOf = c => { CardSession s = _sessionOf(c); return s != null ? s.Sentinel.Status : SentinelStatus.Stopped; };
            _list.FrozenOf = IsFrozen;
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (Row r in rows) _list.Items.Add(r.Card);
                int i = _selected != null ? _list.Items.IndexOf(_selected) : -1;
                if (i >= 0) _list.SelectedIndex = i;
            }
            finally { _list.EndUpdate(); }
            _list.Invalidate();
            _list.Visible = rows.Count > 0;
            _listEmpty.Visible = rows.Count == 0;
        }

        // =====================================================================
        // Sayfa
        // =====================================================================

        private void RefreshPage()
        {
            CardSession s = _selected != null ? _sessionOf(_selected) : null;
            SentinelStatus st = s != null ? s.Sentinel.Status : SentinelStatus.Stopped;
            bool connected = s != null && s.State == CardState.Connected;
            string url = _selected != null ? SentinelTracker.UrlFor(_selected.Ip) : null;
            Slot selSlot = null;
            if (_selected != null) _slots.TryGetValue(_selected, out selSlot);
            bool frozen = selSlot != null && selSlot.Frozen;

            // Üst çubuk
            string barSig = (_selected != null ? _selected.Label + url : "") + st + connected + frozen;
            if (barSig != _barSignature)
            {
                _barSignature = barSig;
                _pageTitle.Text = _selected != null ? _selected.Label : "Kart seçilmedi";
                _pageUrl.Text = url ?? "";
                bool busy = st == SentinelStatus.Starting || st == SentinelStatus.Stopping;
                _toggleBtn.Label = st == SentinelStatus.Running ? "Durdur" : st == SentinelStatus.Starting ? "Başlatılıyor…"
                                 : st == SentinelStatus.Stopping ? "Durduruluyor…" : "Başlat";
                _toggleBtn.IconColor = st == SentinelStatus.Running ? Theme.Success : busy ? Theme.Warning : Color.Empty;
                _toggleBtn.Enabled = connected && !busy;
                _toggleBtn.SetTip(_tips, st == SentinelStatus.Running
                    ? "Sentinel'i durdur — karta " + SentinelTracker.StopCommand + " gönderilir"
                    : "Sentinel'i başlat — karta " + SentinelTracker.StartCommand + " gönderilir");
                // Donmuş sayfa: kart yeniden bağlanınca yenile canlı sayfaya döner; kart yokken yenileme son görüntüyü silerdi
                _refreshBtn.Enabled = frozen ? connected : st == SentinelStatus.Running;
                _refreshBtn.SetTip(_tips, frozen ? (connected ? "Canlı sayfaya dön (F5) — son görüntü kapanır" : "Kart bağlı değil: son görüntü korunuyor")
                                                 : "Sayfayı yenile (F5)");
                _toggleBtn.Visible = _selected != null;
                _refreshBtn.Visible = _selected != null;
                LayoutPageBar();
            }

            // Sayfa / açıklama
            Slot shown = null;
            if (frozen) shown = selSlot;
            else if (st == SentinelStatus.Running && connected && _selected != null) shown = selSlot;
            UpdateFrozenBar(frozen ? selSlot : null, connected);
            foreach (Slot sl in _slots.Values)
            {
                bool vis = sl == shown;
                if (sl.Page.Control.Visible != vis) sl.Page.Control.Visible = vis;
            }
            if (shown != null)
            {
                shown.Page.Control.BringToFront();
                if (_overlay.Visible) _overlay.Visible = false;
                return;
            }

            string text;
            if (_selected == null) text = "Bağlı kart yok.\n\nSentinel sayfası, bağlı ve Sentinel'i çalışan bir kart için gösterilir.";
            else if (st == SentinelStatus.Starting) text = "Sentinel başlatılıyor…\n\nKartın " + SentinelTracker.Port + " portu açılınca sayfa burada görünecek.";
            else if (st == SentinelStatus.Stopping) text = "Sentinel durduruluyor…";
            else if (st == SentinelStatus.Running)
                text = "Sentinel çalışıyor, ancak aynı anda en fazla " + MaxBackgroundPages + " kartın sayfası açık tutulabiliyor.\n\n" +
                       "Başka bir kartın Sentinel'ini durdurun.";
            else
            {
                string msg = s != null ? s.Sentinel.Message : null;
                text = "Bu kartta Sentinel çalışmıyor.\n\nBaşlatmak için sağ üstteki \"Başlat\"ı ya da kart penceresindeki nabız düğmesini kullanın." +
                       (msg != null ? "\n\n⚠  " + msg : "");
            }
            if (_overlay.Text != text) _overlay.Text = text;
            if (!_overlay.Visible) { _overlay.Visible = true; _overlay.BringToFront(); }
        }

        /// <summary>
        /// Sentinel'i çalışan ya da başlatılan bağlı kartların sayfalarını açık tutar (en fazla <see cref="MaxBackgroundPages"/>;
        /// seçili kart ve çalışanlar önce). Listeden çıkan kartın sayfası kapatılır.
        /// </summary>
        private void ManagePages()
        {
            DateTime now = DateTime.UtcNow;
            IList<CardConfig> cards = _cards();

            // Açık sayfalar: kart kopunca son hâliyle dondur, kart listeden çıkınca / bağlantı kesilince kapat (G64.8)
            foreach (KeyValuePair<CardConfig, Slot> kv in _slots.ToList())
            {
                CardSession s = _sessionOf(kv.Key);
                SentinelSlotAction act = SentinelFreeze.Decide(kv.Value.Frozen, cards.Contains(kv.Key),
                    s != null ? s.State : (CardState?)null, s != null ? s.Sentinel.Status : SentinelStatus.Stopped);
                if (act == SentinelSlotAction.Close) CloseSlot(kv.Key);
                else if (act == SentinelSlotAction.Freeze)
                {
                    kv.Value.Frozen = true;
                    kv.Value.FrozenAtUtc = now;
                    _listSignature = null;
                    _barSignature = null;
                    if (s != null) s.LogEvent(CardEventLog.Sentinel, "Kart bağlantısı koptu: Sentinel sayfası son hâliyle tutuluyor" +
                                                (kv.Value.EverLoaded ? "." : " (sayfa yüklendi bilgisi gelmemişti)."));
                }
                else if (act == SentinelSlotAction.Unfreeze) Unfreeze(kv.Value, now);
            }

            var wanted = new List<CardConfig>();
            foreach (CardConfig c in cards)
            {
                CardSession s = _sessionOf(c);
                if (s == null || s.State != CardState.Connected || IsFrozen(c)) continue;
                SentinelStatus st = s.Sentinel.Status;
                if (st == SentinelStatus.Running || st == SentinelStatus.Starting) wanted.Add(c);
            }
            wanted = wanted.OrderBy(c => c == _selected ? 0 : 1)
                           .ThenBy(c => _slots.ContainsKey(c) ? 0 : 1)   // açık sayfa yerini korur
                           .ThenBy(c => _sessionOf(c).Sentinel.Status == SentinelStatus.Running ? 0 : 1)
                           .Take(MaxBackgroundPages).ToList();

            foreach (CardConfig c in _slots.Where(kv => !kv.Value.Frozen && !wanted.Contains(kv.Key)).Select(kv => kv.Key).ToList()) CloseSlot(c);

            foreach (CardConfig c in wanted)
            {
                Slot slot;
                if (!_slots.TryGetValue(c, out slot))
                {
                    // Sınır doluysa en eski donmuş sayfa (seçili olan değil) yer açar; canlı sayfa önce gelir
                    if (_slots.Count >= MaxBackgroundPages && !EvictOldestFrozen()) continue;
                    slot = OpenSlot(c);
                }
                if (slot == null) continue;
                string url = SentinelTracker.UrlFor(c.Ip);
                if (slot.NavigatedUrl != url)
                {
                    if (now >= slot.RetryAtUtc)
                    {
                        slot.NavigatedUrl = url;
                        slot.NextReloadUtc = now.AddSeconds(Math.Max(_reloadEvery, 1));
                        slot.Page.Navigate(url);
                    }
                }
                else if (_reloadEvery > 0 && now >= slot.NextReloadUtc)
                {
                    // Eski görüntüleyicide düzenli yeniden yükleme (Edge'de sayfa kendini yeniler)
                    slot.Page.Reload();
                    slot.NextReloadUtc = now.AddSeconds(_reloadEvery);
                }
            }
        }

        /// <summary>Kart için görüntüleyici açar: önce Edge (WebView2), olmazsa eski görüntüleyici.</summary>
        private Slot OpenSlot(CardConfig card)
        {
            var slot = new Slot { Card = card };
            SentinelPage page = null;
            if (!_legacy)
            {
                try { page = new EdgeSentinelPage(); }
                catch (Exception ex)
                {
                    // Edge kitaplığı yüklenemedi (ör. lib klasörü eksik): eski görüntüleyiciyle devam
                    ErrorText.LogTechnical("Sentinel Edge WebView2", ex);
                    _legacy = true;
                    ShowLegacyNote(ex);
                }
            }
            if (page == null) page = new LegacySentinelPage();
            page.LoadFailed = () =>
            {
                // Sunucu henüz cevap veremedi: 2 sn sonra tekrar dene
                slot.NavigatedUrl = null;
                slot.RetryAtUtc = DateTime.UtcNow.AddSeconds(2);
            };
            page.Loaded = () =>
            {
                slot.EverLoaded = true;
                CardSession s = _sessionOf(card);
                if (s != null) s.Sentinel.ReportPageLoaded(DateTime.UtcNow);
            };
            var edge = page as EdgeSentinelPage;
            if (edge != null)
                edge.InitFailed = ex =>
                {
                    if (IsHandleCreated) BeginInvoke(new Action(() => FallBack(ex)));
                    else FallBack(ex);
                };
            slot.Page = page;
            page.Control.Visible = false;
            _pageHost.Controls.Add(page.Control);
            _slots[card] = slot;
            page.Start();
            return slot;
        }

        private void CloseSlot(CardConfig card)
        {
            Slot slot;
            if (!_slots.TryGetValue(card, out slot)) return;
            _slots.Remove(card);
            try { slot.Page.Blank(); } catch { }
            try { _pageHost.Controls.Remove(slot.Page.Control); slot.Page.Dispose(); } catch { }
        }

        /// <summary>Donmuş sayfa canlıya döner: adres yeniden açılır (Sentinel yeniden başlatıldı ya da kullanıcı yeniledi).</summary>
        private void Unfreeze(Slot slot, DateTime nowUtc)
        {
            slot.Frozen = false;
            slot.NavigatedUrl = null;
            slot.RetryAtUtc = nowUtc;
            _barSignature = null;
            _listSignature = null;
        }

        /// <summary>En eski donmuş sayfayı (seçili kartınki hariç) kapatır; kapatacak yoksa false.</summary>
        private bool EvictOldestFrozen()
        {
            Slot oldest = _slots.Values.Where(sl => sl.Frozen && sl.Card != _selected).OrderBy(sl => sl.FrozenAtUtc).FirstOrDefault();
            if (oldest == null) return false;
            CloseSlot(oldest.Card);
            return true;
        }

        private string _frozenBarText;

        private void UpdateFrozenBar(Slot slot, bool connected)
        {
            string text = null;
            if (slot != null)
            {
                string at = slot.FrozenAtUtc.ToLocalTime().ToString("HH:mm:ss");
                text = connected
                    ? "⚠  Kart yeniden bağlandı — bu, " + at + "'teki son görüntü. Canlı sayfa için Sentinel'i başlatın ya da yenileyin (F5)."
                    : "⚠  Kart bağlantısı koptu — " + at + "'teki son görüntü. Sayfa canlı değil, içinde gezinebilirsiniz.";
            }
            if (text == _frozenBarText) return;
            _frozenBarText = text;
            _frozenBar.Text = text ?? "";
            _frozenBar.Visible = text != null;
        }

        /// <summary>Edge görüntüleyicisi başlatılamadı: sayfalar eski görüntüleyiciyle yeniden açılır, düzenli yeniden yüklenir.</summary>
        private void FallBack(Exception ex)
        {
            if (_legacy || IsDisposed) return;
            _legacy = true;
            foreach (CardConfig c in _slots.Keys.ToList()) CloseSlot(c);
            ShowLegacyNote(ex);
            ManagePages();
            if (_everShown) RefreshPage();
        }

        private void ShowLegacyNote(Exception ex)
        {
            _reloadEvery = LegacyReloadSeconds;
            _engineNote.Text = "⚠  Edge görüntüleyicisi yok — eski görüntüleyici";
            _engineNote.Visible = true;
            _tips.SetToolTip(_engineNote, "Bu bilgisayarda Microsoft Edge WebView2 Runtime bulunamadı (" + ErrorText.Describe(ex) + ").\n" +
                                          "Sayfa Windows'un eski görüntüleyicisiyle gösteriliyor; sayfadaki betikler çalışmayabilir, bu yüzden düzenli yeniden yüklenir.\n" +
                                          "Microsoft'un \"WebView2 Runtime\" kurulumu yapılırsa sayfa tam çalışır.");
            _barSignature = null;
            LayoutPageBar();
        }

        private void ReloadPage()
        {
            Slot slot;
            if (_selected == null || !_slots.TryGetValue(_selected, out slot)) return;
            if (slot.Frozen)
            {
                // Kart yokken yenileme son görüntüyü silerdi; kart bağlıyken canlı sayfaya dönülür (G64.8)
                CardSession s = _sessionOf(_selected);
                if (s == null || s.State != CardState.Connected) return;
                Unfreeze(slot, DateTime.UtcNow);
                Tick();
                return;
            }
            if (slot.NavigatedUrl == null) return;
            slot.Page.Reload();
        }

        private async Task ToggleAsync()
        {
            CardSession s = _selected != null ? _sessionOf(_selected) : null;
            if (s == null || s.State != CardState.Connected) return;
            SentinelStatus st = s.Sentinel.Status;
            if (st == SentinelStatus.Starting || st == SentinelStatus.Stopping) return;
            bool stop = st == SentinelStatus.Running;
            if (stop) s.Sentinel.BeginStop(DateTime.UtcNow); else s.Sentinel.BeginStart(DateTime.UtcNow);
            _barSignature = null;
            RefreshPage();
            try
            {
                await s.SendCommandAsync(stop ? SentinelTracker.StopCommand : SentinelTracker.StartCommand, "sentinel");
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical(s.Card.DisplayName + " sentinel", ex);
                _overlay.Text = "Komut gönderilemedi: " + ErrorText.Describe(ex);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) foreach (Slot sl in _slots.Values) { try { sl.Page.Dispose(); } catch { } }
            base.Dispose(disposing);
        }

        /// <summary>
        /// Uygulama içindeki sayfa görüntüleyicisi (WebBrowser) varsayılan olarak çok eski (IE7) kipte çalışır;
        /// Vision.exe için IE11 kipi açılır (yalnız bu kullanıcı, yalnız bu exe; yönetici izni gerekmez).
        /// Program açılırken, hiçbir pencere oluşturulmadan çağrılır.
        /// </summary>
        public static void EnableModernPageMode()
        {
            try
            {
                string exe = System.IO.Path.GetFileName(Application.ExecutablePath);
                const string path = @"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION";
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(path))
                {
                    if (key == null) return;
                    object current = key.GetValue(exe);
                    if (!(current is int) || (int)current != 11001)
                        key.SetValue(exe, 11001, Microsoft.Win32.RegistryValueKind.DWord);
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("Sentinel sayfa kipi", ex);
            }
        }

        // =====================================================================
        // Kart listesi çizimi
        // =====================================================================

        private sealed class CardList : ListBox
        {
            private readonly Font _small = new Font("Segoe UI", 8f);

            public CardList()
            {
                BorderStyle = BorderStyle.None;
                DrawMode = DrawMode.OwnerDrawFixed;
                IntegralHeight = false;
                Font = Theme.Ui;
                ItemHeight = 46;
                BackColor = Theme.Sidebar;
                ForeColor = Theme.Text;
            }

            public Func<CardConfig, SentinelStatus> StatusOf { get; set; }
            public Func<CardConfig, bool> FrozenOf { get; set; }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= Items.Count) return;
                var card = (CardConfig)Items[e.Index];
                SentinelStatus st = StatusOf != null ? StatusOf(card) : SentinelStatus.Stopped;
                bool frozen = FrozenOf != null && FrozenOf(card);
                bool selected = (e.State & DrawItemState.Selected) != 0;
                Graphics g = e.Graphics;
                using (var b = new SolidBrush(selected ? Theme.TreeSelectedStrong : BackColor)) g.FillRectangle(b, e.Bounds);
                if (selected) using (var a = new SolidBrush(Theme.Accent)) g.FillRectangle(a, e.Bounds.X, e.Bounds.Y + 6, 3, e.Bounds.Height - 12);

                Color statusColor = frozen ? Theme.Warning
                                  : st == SentinelStatus.Running ? Theme.Success
                                  : st == SentinelStatus.Stopped ? Theme.TextFaint : Theme.Warning;
                IconRenderer.Draw(g, IconKind.Pulse, new RectangleF(e.Bounds.X + 14, e.Bounds.Y + 15, 16, 16), statusColor);

                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                int x = e.Bounds.X + 40;
                var r1 = new Rectangle(x, e.Bounds.Y + 7, e.Bounds.Right - x - 8, 18);
                TextRenderer.DrawText(g, card.Label, Theme.UiBold, r1, selected ? Theme.ListSelectedText : Theme.Text, flags);
                string status = frozen ? "koptu · son görüntü"
                              : st == SentinelStatus.Running ? "çalışıyor" : st == SentinelStatus.Starting ? "başlatılıyor…"
                              : st == SentinelStatus.Stopping ? "durduruluyor…" : "çalışmıyor";
                string group = card.Group != null ? card.Group.Name + "  ·  " : "";
                var r2 = new Rectangle(x, e.Bounds.Y + 25, e.Bounds.Right - x - 8, 16);
                TextRenderer.DrawText(g, group + status, _small, r2, st == SentinelStatus.Stopped && !frozen ? Theme.TextMuted : statusColor, flags);
                using (var p = new Pen(Theme.RowDivider)) g.DrawLine(p, e.Bounds.Left + 12, e.Bounds.Bottom - 1, e.Bounds.Right - 12, e.Bounds.Bottom - 1);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) _small.Dispose();
                base.Dispose(disposing);
            }
        }
    }
    /// <summary>Açık bir Sentinel sayfası için ne yapılacağı (G64.8).</summary>
    public enum SentinelSlotAction { Keep, Freeze, Close, Unfreeze }

    /// <summary>
    /// Kart bağlantısı kopunca Sentinel sayfasının son hâliyle kalma kuralı (G64.8; arayüzden bağımsız, test edilebilir).
    /// Edge'de açılan sayfa gibi: kart gidince sayfa kapanmaz, içinde gezilip son bilgiye (soketler, task'lar) bakılabilir.
    /// </summary>
    public static class SentinelFreeze
    {
        /// <param name="frozen">Sayfa şu an donmuş mu</param>
        /// <param name="cardListed">Kart hâlâ kart listesinde mi</param>
        /// <param name="state">Kartın bağlantı durumu (oturum yoksa null)</param>
        /// <param name="status">Kartın Sentinel durumu</param>
        public static SentinelSlotAction Decide(bool frozen, bool cardListed, CardState? state, SentinelStatus status)
        {
            if (!cardListed || !state.HasValue) return SentinelSlotAction.Close;
            CardState st = state.Value;
            if (frozen)
            {
                if (st == CardState.Disconnected) return SentinelSlotAction.Close;   // bağlantıyı kullanıcı kesti
                // Kart geri geldi: sayfa kendiliğinden yenilenmez (hatanın izi kaybolmasın); Sentinel yeniden başlatılınca canlıya dönülür
                if (st == CardState.Connected && status == SentinelStatus.Starting) return SentinelSlotAction.Unfreeze;
                return SentinelSlotAction.Keep;
            }
            if (st == CardState.Connected)
                return status == SentinelStatus.Running || status == SentinelStatus.Starting ? SentinelSlotAction.Keep
                                                                                              : SentinelSlotAction.Close;   // kullanıcı durdurdu
            // Beklenmeyen kopma, reboot, yeniden bağlanma: son görüntü tutulur. Kullanıcı bağlantıyı kestiyse kapanır.
            // (1.14 denemesi: "sayfa yüklendi" bilgisine bağlı tutulunca sayfa yine kapandı; sayfa ne gösteriyorsa o tutulur.)
            if (st == CardState.Disconnected) return SentinelSlotAction.Close;
            return SentinelSlotAction.Freeze;
        }
    }
}
