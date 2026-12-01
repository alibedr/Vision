using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Komut satırına geçmişe dayalı otomatik tamamlama ekler. Mevcut CommandHistory kullanılır (ayrı geçmiş tutulmaz).
    /// Yazılanla başlayan ilk adayın (önce bu kartın / portun en son kullanılanı, sonra ortak geçmiş — G61.2, en sonda
    /// Komut Kütüphanesi — G61.3; kütüphaneden gelen önerinin yanında "· Kütüphane: açıklama") eksik kısmı, metnin hemen
    /// sağında soluk renkle gösterilir:
    ///   Tab  ·  ↓ (geçmişte gezinilmiyorsa)  ·  → (imleç sondaysa)  → öneri kabul edilir (komut ÇALIŞTIRILMAZ)
    ///   Tab'a yeniden basmak sıradaki adaya, Shift+Tab öncekine geçer (sonda başa sarar); sağda soluk "2/3" gösterilir.
    ///   Esc  → öneri gizlenir (adaylar arasında gezinirken yazılan metne döner);  yazmaya devam etmek öneriyi
    ///   günceller;  Enter yalnız yazılanı gönderir.
    /// </summary>
    public sealed class InputAutoComplete
    {
        private readonly TextBox _box;
        private readonly Func<CommandHistory> _history;
        private readonly GhostText _ghost = new GhostText();
        private bool _suppress;
        private bool _dismissed;
        private string _suggestion;
        private readonly CompletionCycle _cycle = new CompletionCycle();

        public InputAutoComplete(TextBox box, Func<CommandHistory> history)
        {
            _box = box;
            _history = history;
            _ghost.Font = box.Font;
            _ghost.ForeColor = Theme.TextFaint;
            _ghost.BackColor = box.BackColor;
            _ghost.Visible = false;
            box.Controls.Add(_ghost);

            box.TextChanged += (s, e) => { if (!_suppress) { _dismissed = false; _cycle.Stop(); } Refresh(); };
            box.KeyUp += (s, e) => Refresh();
            box.MouseUp += (s, e) => Refresh();
            box.GotFocus += (s, e) => Refresh();
            box.LostFocus += (s, e) => Refresh();
            box.Resize += (s, e) => Refresh();
            box.FontChanged += (s, e) => { _ghost.Font = box.Font; Refresh(); };
            box.BackColorChanged += (s, e) => _ghost.BackColor = box.BackColor;
            box.ReadOnlyChanged += (s, e) => Refresh();
            // Tab normalde odağı taşır; öneri görünürken kabul tuşu olsun
            box.PreviewKeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Tab || e.Control || e.Alt) return;
                if (_cycle.Active || _suggestion != null) e.IsInputKey = true;   // Tab / Shift+Tab: öneri ve adaylar
            };
            _ghost.MouseDown += (s, e) => { box.Focus(); box.SelectionStart = box.TextLength; };
        }

        /// <summary>Şu an gösterilen öneri (tam komut); yoksa null.</summary>
        public string Suggestion { get { return _suggestion; } }

        /// <summary>
        /// Sahibin KeyDown işleyicisinin EN BAŞINDA çağrılır. Tuş öneriyle ilgiliyse işler ve true döner
        /// (sahip başka bir şey yapmamalı). Enter'a hiç dokunmaz.
        /// </summary>
        public bool HandleKeyDown(KeyEventArgs e)
        {
            if (e.Alt || e.Control) return false;
            // Adaylar arasında gezinme (G61.2): Tab sıradaki, Shift+Tab önceki aday
            if (e.KeyCode == Keys.Tab && (_cycle.Active || _suggestion != null))
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                if (!_cycle.Active)
                {
                    CommandHistory hist = _history();
                    List<string> all = hist != null ? hist.Candidates(_box.Text) : new List<string>();
                    if (all.Count == 0) return true;
                    _cycle.Start(_box.Text, all, !e.Shift);
                }
                else _cycle.Step(!e.Shift);
                SetCycleText(_cycle.Current);
                return true;
            }
            if (e.KeyCode == Keys.Escape && _cycle.Active)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                string typed = _cycle.Prefix;
                _cycle.Stop();
                SetCycleText(typed);
                _dismissed = true;
                Refresh();
                return true;
            }
            if (_suggestion == null) return false;
            bool atEnd = _box.SelectionLength == 0 && _box.SelectionStart == _box.TextLength;
            CommandHistory h = _history();

            bool accept = (e.KeyCode == Keys.Right && atEnd && !e.Shift) ||
                          (e.KeyCode == Keys.Down && !e.Shift && (h == null || !h.IsNavigating));
            if (accept)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                Accept();
                return true;
            }
            if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                _dismissed = true;
                Refresh();
                return true;
            }
            return false;
        }

        /// <summary>Adaylar arasında gezinirken metni değiştirir (gezinme bozulmasın diye TextChanged yok sayılır).</summary>
        private void SetCycleText(string text)
        {
            _suppress = true;
            try
            {
                _box.Text = text;
                _box.SelectionStart = _box.TextLength;
            }
            finally
            {
                _suppress = false;
            }
            Refresh();
        }

        /// <summary>Metni programdan ayarlar (ör. ↑/↓ geçmiş): kullanıcı yeniden yazana kadar öneri gösterilmez.</summary>
        public void SetTextQuiet(string text)
        {
            _cycle.Stop();
            _suppress = true;
            try
            {
                _box.Text = text;
                _box.SelectionStart = _box.TextLength;
            }
            finally
            {
                _suppress = false;
            }
            _dismissed = true;
            Refresh();
        }

        private void Accept()
        {
            _cycle.Stop();
            string s = _suggestion;
            _suppress = true;
            try
            {
                _box.Text = s;
                _box.SelectionStart = _box.TextLength;
            }
            finally
            {
                _suppress = false;
            }
            _dismissed = false;
            Refresh();
        }

        /// <summary>Öneriyi yeniden hesaplar ve soluk metni yazılanın hemen sağına yerleştirir.</summary>
        public void Refresh()
        {
            string typed = _box.Text;
            CommandHistory h = _history();
            bool atEnd = _box.SelectionLength == 0 && _box.SelectionStart == typed.Length;
            // Gezinirken metin artık o aday değilse (imleç / odak değişti, başka yerden yazıldı) gezinme biter
            if (_cycle.Active && (typed != _cycle.Current || !_box.Focused || _box.ReadOnly)) _cycle.Stop();
            string s = null;
            if (!_cycle.Active && !_dismissed && atEnd && _box.Focused && !_box.ReadOnly && typed.Length > 0 && h != null && !h.IsNavigating)
                s = h.Suggest(typed);
            _suggestion = s;

            string ghost = s != null ? s.Substring(typed.Length) + LibraryNote(h, s)
                         : _cycle.Active && atEnd && (_cycle.Count > 1 || LibraryNote(h, typed).Length > 0)
                           ? (_cycle.Count > 1 ? "   " + (_cycle.Position + 1) + "/" + _cycle.Count : "") + LibraryNote(h, typed)
                           : null;
            if (ghost == null || typed.Length == 0)
            {
                if (_ghost.Visible) _ghost.Visible = false;
                return;
            }

            // Son karakterin konumu + genişliği = soluk metnin başlangıcı
            Point p = _box.GetPositionFromCharIndex(typed.Length - 1);
            int w = TextRenderer.MeasureText(typed.Substring(typed.Length - 1), _box.Font, Size.Empty,
                                             TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            int x = p.X + w;
            if (x >= _box.ClientSize.Width - 6) { _ghost.Visible = false; return; }   // metin kutuya sığmıyor

            _ghost.Text = ghost;
            Size size = TextRenderer.MeasureText(_ghost.Text, _box.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            _ghost.Bounds = new Rectangle(x, Math.Max(0, p.Y), Math.Min(size.Width + 2, _box.ClientSize.Width - x), Math.Max(size.Height, _box.ClientSize.Height - Math.Max(0, p.Y)));
            _ghost.Invalidate();
            if (!_ghost.Visible) _ghost.Visible = true;
        }

        /// <summary>Aday Komut Kütüphanesi'nden geliyorsa soluk metnin sonuna eklenen not (G61.3); değilse boş.</summary>
        private static string LibraryNote(CommandHistory h, string candidate)
        {
            string hint = h != null ? h.LibraryHint(candidate) : null;
            if (hint == null) return "";
            return "   · Kütüphane" + (hint.Length > 0 ? ": " + hint : "");
        }

        /// <summary>Kenar boşluğu olmadan metin çizen hafif denetim (Label'ın iç boşluğu hizayı bozardı).</summary>
        private sealed class GhostText : Control
        {
            public GhostText()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
                SetStyle(ControlStyles.Selectable, false);
                TabStop = false;
                Cursor = Cursors.IBeam;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                using (var bg = new SolidBrush(BackColor)) e.Graphics.FillRectangle(bg, ClientRectangle);
                TextRenderer.DrawText(e.Graphics, Text, Font, new Point(0, 0), ForeColor, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                Invalidate();
            }
        }
    }

    /// <summary>
    /// Tab ile adaylar arasında gezinme durumu (arayüzden bağımsız, test edilebilir — G61.2). Başlarken yazılan metin
    /// (Prefix) ve adaylar saklanır; Step ileri / geri gider, uçlarda başa / sona sarar.
    /// </summary>
    public sealed class CompletionCycle
    {
        private List<string> _items;

        public bool Active { get { return _items != null; } }
        public string Prefix { get; private set; }
        public int Position { get; private set; }
        public int Count { get { return _items == null ? 0 : _items.Count; } }
        public string Current { get { return _items == null ? null : _items[Position]; } }

        /// <summary>Gezinmeyi başlatır: ileri ise ilk aday, geri ise son aday seçilir.</summary>
        public void Start(string prefix, IList<string> candidates, bool forward)
        {
            if (candidates == null || candidates.Count == 0) { Stop(); return; }
            _items = new List<string>(candidates);
            Prefix = prefix ?? "";
            Position = forward ? 0 : _items.Count - 1;
        }

        public void Step(bool forward)
        {
            if (_items == null) return;
            int n = _items.Count;
            Position = forward ? (Position + 1) % n : (Position - 1 + n) % n;
        }

        public void Stop()
        {
            _items = null;
            Prefix = null;
            Position = 0;
        }
    }

    /// <summary>
    /// Komut satırının üzerinde fare tekerleği: yukarı = önceki komut, aşağı = sonraki komut (↑ / ↓ ile aynı).
    /// Ctrl + tekerlek dokunulmadan bırakılır. Hassas tekerleklerde küçük adımlar biriktirilir (120 = bir çentik).
    /// Olay işlendi sayılır; komut satırının üstündeyken kart penceresi / ızgara kaymaz.
    /// </summary>
    public static class HistoryWheel
    {
        public static void Attach(TextBox box, Func<bool> enabled, Action older, Action newer)
        {
            int pending = 0;
            box.MouseWheel += (s, e) =>
            {
                if ((Control.ModifierKeys & Keys.Control) != 0) return;
                var he = e as HandledMouseEventArgs;
                if (he != null) he.Handled = true;
                if (enabled != null && !enabled()) return;
                pending += e.Delta;
                while (pending >= 120) { pending -= 120; older(); }
                while (pending <= -120) { pending += 120; newer(); }
            };
        }
    }
}
