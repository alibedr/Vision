using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Terminalde arama (G61.5) — arayüzden bağımsız, test edilebilir kısım: eşleşmeleri bulur, sıradakini / öncekini seçer.
    /// Büyük / küçük harf duyarsızdır; eşleşmeler satır sonunu aşmaz (aranan metin tek satırdır).
    /// </summary>
    public static class TerminalSearchLogic
    {
        /// <summary>En fazla bu kadar eşleşme tutulur (sayaçta "N+" görünür).</summary>
        public const int MaxMatches = 10000;

        /// <summary>Metindeki tüm eşleşmelerin başlangıçları (artan sırada, üst üste binmeyen). Boş sorgu: boş liste.</summary>
        public static List<int> FindAll(string text, string query, int max = MaxMatches)
        {
            var result = new List<int>();
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return result;
            int i = 0;
            while (i <= text.Length - query.Length && result.Count < max)
            {
                int k = text.IndexOf(query, i, StringComparison.OrdinalIgnoreCase);
                if (k < 0) break;
                result.Add(k);
                i = k + Math.Max(1, query.Length);
            }
            return result;
        }

        /// <summary>
        /// Sıradaki eşleşmenin sırası: ileri ise from'dan SONRA başlayan ilk eşleşme (from dahil değil), geri ise from'dan
        /// ÖNCE başlayan son eşleşme; bulunamazsa öbür uca sarar. Eşleşme yoksa -1.
        /// </summary>
        public static int Step(IList<int> matches, int from, bool forward)
        {
            if (matches == null || matches.Count == 0) return -1;
            int lo = 0, hi = matches.Count;   // ilk matches[i] > from
            while (lo < hi) { int mid = (lo + hi) / 2; if (matches[mid] > from) hi = mid; else lo = mid + 1; }
            if (forward) return lo < matches.Count ? lo : 0;
            int j = lo - 1;
            if (j >= 0 && matches[j] == from) j--;
            return j >= 0 ? j : matches.Count - 1;
        }

        /// <summary>from'da ya da sonrasında başlayan ilk eşleşmenin sırası (yoksa başa sarar). Eşleşme yoksa -1.</summary>
        public static int FirstAtOrAfter(IList<int> matches, int from)
        {
            if (matches == null || matches.Count == 0) return -1;
            for (int i = 0; i < matches.Count; i++) if (matches[i] >= from) return i;
            return 0;
        }

        /// <summary>Sayaç metni: "3 / 12", eşleşme yoksa "Bulunamadı", sınıra ulaşıldıysa "3 / 10000+".</summary>
        public static string CountText(int current, int count, bool hasQuery)
        {
            if (!hasQuery) return "";
            if (count == 0) return "Bulunamadı";
            string total = count >= MaxMatches ? MaxMatches + "+" : count.ToString();
            return (current >= 0 ? (current + 1).ToString() : "–") + " / " + total;
        }
    }

    /// <summary>
    /// Terminalde arama (G61.5): kart (Telnet) ve seri pencerelerinin çıktı kutusunun sağ üstünde açılan küçük arama şeridi.
    /// Yazdıkça eşleşmeler çerçeveyle işaretlenir (metnin renklerine dokunulmaz: renklendirme ve gelen yeni metin
    /// etkilenmez), geçerli eşleşme seçilip görünür yere kaydırılır. Enter / F3 sonraki, Shift+Enter / Shift+F3 önceki,
    /// Esc kapatır. Metin değiştikçe (yeni çıktı, eski satırların silinmesi) eşleşmeler kısa aralıkla yeniden bulunur.
    /// </summary>
    public sealed class TerminalSearch : IDisposable
    {
        private readonly RichTextBox _box;
        private readonly Control _host;
        private readonly SearchBar _bar;
        private readonly Painter _painter;
        private readonly Timer _timer = new Timer { Interval = 300 };
        private readonly ToolTip _tips = new DarkToolTip();
        private List<int> _matches = new List<int>();
        private int _current = -1;
        private string _query = "";
        private bool _dirty;

        /// <summary>Şerit kapandı (sahip odağı geri verir).</summary>
        public event Action Closed;

        public TerminalSearch(RichTextBox box, Control host)
        {
            _box = box;
            _host = host;
            _bar = new SearchBar(_tips) { Visible = false };
            host.Controls.Add(_bar);
            _bar.BringToFront();
            _painter = new Painter(this);
            if (box.IsHandleCreated) _painter.AssignHandle(box.Handle);
            box.HandleCreated += (s, e) => _painter.AssignHandle(box.Handle);
            box.HandleDestroyed += (s, e) => _painter.ReleaseHandle();
            box.TextChanged += (s, e) => { if (IsOpen) _dirty = true; };
            host.Resize += (s, e) => Place();
            _timer.Tick += (s, e) => { if (_dirty) Refresh(false); };

            _bar.Query.TextChanged += (s, e) => { _query = _bar.Query.Text; Refresh(true); };
            _bar.Query.KeyDown += Query_KeyDown;
            _bar.Next.Click += (s, e) => { FindNext(true); _bar.Query.Focus(); };
            _bar.Prev.Click += (s, e) => { FindNext(false); _bar.Query.Focus(); };
            _bar.CloseButton.Click += (s, e) => Close();
        }

        public bool IsOpen { get { return _bar.Visible; } }

        /// <summary>Şeridi açar (açıksa yalnız odaklar). Çıktıda kısa, tek satırlık bir seçim varsa onu arar.</summary>
        public void Open()
        {
            string sel = _box.SelectionLength > 0 && _box.SelectionLength <= 200 ? _box.SelectedText : null;
            if (sel != null && (sel.IndexOf('\n') >= 0 || sel.IndexOf('\r') >= 0 || sel.Trim().Length == 0)) sel = null;
            if (!IsOpen)
            {
                Place();
                _bar.Visible = true;
                _bar.BringToFront();
                _timer.Start();
            }
            if (sel != null && sel != _bar.Query.Text) _bar.Query.Text = sel;   // TextChanged arar
            else Refresh(true);
            _bar.Query.Focus();
            _bar.Query.SelectAll();
        }

        public void Close()
        {
            if (!IsOpen) return;
            _timer.Stop();
            _bar.Visible = false;
            _matches = new List<int>();
            _current = -1;
            _dirty = false;
            _box.Invalidate();
            var h = Closed;
            if (h != null) h();
        }

        /// <summary>Sonraki / önceki eşleşme (şerit kapalıysa bir şey yapmaz).</summary>
        public void FindNext(bool forward)
        {
            if (!IsOpen) return;
            if (_dirty) Refresh(false);
            if (_matches.Count == 0) return;
            int from = _current >= 0 && _current < _matches.Count ? _matches[_current] : _box.SelectionStart;
            Go(TerminalSearchLogic.Step(_matches, from, forward));
        }

        /// <summary>
        /// Eşleşmeleri yeniden bulur. jump: sorgu değişti — ekranın üstünden itibaren ilk eşleşmeye gidilir. Değilse
        /// (metin değişti) görünüm oynamaz; geçerli eşleşme seçimden yeniden bulunur.
        /// </summary>
        private void Refresh(bool jump)
        {
            _dirty = false;
            _matches = TerminalSearchLogic.FindAll(_box.Text, _query);
            if (jump)
            {
                int top = FirstVisibleChar();
                int idx = TerminalSearchLogic.FirstAtOrAfter(_matches, top);
                if (idx >= 0) { Go(idx); return; }
                _current = -1;
            }
            else
            {
                int sel = _box.SelectionStart;
                _current = _box.SelectionLength == _query.Length ? _matches.BinarySearch(sel) : -1;
                if (_current < 0) _current = -1;
            }
            UpdateCount();
            _box.Invalidate();
        }

        private void Go(int index)
        {
            if (index < 0 || index >= _matches.Count) return;
            _current = index;
            _box.Select(_matches[index], _query.Length);
            _box.ScrollToCaret();
            UpdateCount();
            _box.Invalidate();
        }

        private void UpdateCount()
        {
            _bar.Count.Text = TerminalSearchLogic.CountText(_current, _matches.Count, _query.Length > 0);
            _bar.Count.ForeColor = _query.Length > 0 && _matches.Count == 0 ? Theme.Danger : Theme.TextMuted;
            _bar.Next.Enabled = _bar.Prev.Enabled = _matches.Count > 0;
        }

        private void Query_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.F3)
            {
                e.SuppressKeyPress = e.Handled = true;
                FindNext(!e.Shift);
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = e.Handled = true;
                Close();
            }
        }

        private int FirstVisibleChar()
        {
            if (!_box.IsHandleCreated) return 0;
            int line = (int)NativeMethods.SendMessage(_box.Handle, NativeMethods.EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
            return Math.Max(0, _box.GetFirstCharIndexFromLine(line));
        }

        private void Place()
        {
            if (_bar == null) return;
            int x = _host.ClientSize.Width - _bar.Width - SystemInformation.VerticalScrollBarWidth - 10;
            _bar.Location = new Point(Math.Max(4, x), 6);
        }

        // ---------- Çizim: eşleşmelerin çerçevesi ----------

        /// <summary>Görünen eşleşmelerin çerçevelerini çizer (RichEdit kendi çizimini bitirdikten sonra).</summary>
        private void PaintMatches()
        {
            if (!IsOpen || _matches.Count == 0 || _query.Length == 0 || !_box.IsHandleCreated) return;
            int first = FirstVisibleChar();
            int lastLine = _box.GetLineFromCharIndex(_box.GetCharIndexFromPosition(new Point(1, _box.ClientSize.Height - 1)));
            int end = _box.GetFirstCharIndexFromLine(lastLine + 1);
            if (end < 0) end = _box.TextLength;
            int i = TerminalSearchLogic.FirstAtOrAfter(_matches, first);
            if (i < 0 || _matches[i] < first) return;
            int lineHeight = _box.Font.Height;
            using (Graphics g = Graphics.FromHwnd(_box.Handle))
            using (var pen = new Pen(Theme.Warning, 1.5f))
            using (var strong = new Pen(Theme.Accent, 2.5f))
            {
                for (; i < _matches.Count && _matches[i] <= end; i++)
                {
                    int s = _matches[i];
                    Point a = _box.GetPositionFromCharIndex(s);
                    Point b = _box.GetPositionFromCharIndex(s + _query.Length);
                    int w = b.Y == a.Y && b.X > a.X ? b.X - a.X
                          : TextRenderer.MeasureText(g, _query, _box.Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                    if (a.Y > _box.ClientSize.Height || a.Y + lineHeight < 0 || a.X + w < 0 || a.X > _box.ClientSize.Width) continue;
                    g.DrawRectangle(i == _current ? strong : pen, a.X - 1, a.Y, w + 1, lineHeight - 1);
                }
            }
        }

        private sealed class Painter : NativeWindow
        {
            private const int WM_PAINT = 0x000F;
            private readonly TerminalSearch _owner;
            public Painter(TerminalSearch owner) { _owner = owner; }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg == WM_PAINT)
                {
                    try { _owner.PaintMatches(); }
                    catch (Exception ex) { ErrorText.LogTechnical("terminal arama çizimi", ex); }
                }
            }
        }

        private static class NativeMethods
        {
            public const int EM_GETFIRSTVISIBLELINE = 0x00CE;
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        }

        // ---------- Şerit ----------

        private sealed class SearchBar : Panel
        {
            public readonly TextBox Query = new TextBox();
            public readonly Label Count = Theme.MakeLabel("", Theme.UiSmall, Theme.TextMuted);
            public readonly IconButton Prev = new IconButton(IconKind.ChevronUp, IconTone.Ghost);
            public readonly IconButton Next = new IconButton(IconKind.ChevronDown, IconTone.Ghost);
            public readonly IconButton CloseButton = new IconButton(IconKind.Close, IconTone.Ghost);

            public SearchBar(ToolTip tips)
            {
                Size = new Size(330, 36);
                BackColor = Theme.SurfaceHigh;
                Padding = new Padding(8, 5, 6, 5);
                Theme.StyleTextBox(Query);
                Query.Font = Theme.Mono;
                Query.SetBounds(8, 6, 170, 24);
                Count.AutoSize = false;
                Count.TextAlign = ContentAlignment.MiddleRight;
                Count.SetBounds(180, 6, 70, 24);
                Prev.SetBounds(252, 5, 26, 26);
                Next.SetBounds(278, 5, 26, 26);
                CloseButton.SetBounds(302, 5, 26, 26);
                Prev.SetTip(tips, "Önceki eşleşme (Shift+Enter · Shift+F3)");
                Next.SetTip(tips, "Sonraki eşleşme (Enter · F3)");
                CloseButton.SetTip(tips, "Aramayı kapat (Esc)");
                Prev.TabStop = Next.TabStop = CloseButton.TabStop = false;
                Theme.SetCueBanner(Query, "Terminalde ara");
                Controls.AddRange(new Control[] { Query, Count, Prev, Next, CloseButton });
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            }
        }

        public void Dispose()
        {
            _timer.Dispose();
            _tips.Dispose();
            _painter.ReleaseHandle();
        }
    }
}
