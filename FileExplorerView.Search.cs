using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Kart Dosya Gezgini: sütuna tıklayarak sıralama (G61.6) ve içinde bulunulan klasörde ada göre arama (G61.7).
    /// İkisi de listelenmiş içerikle çalışır, karta komut göndermez.
    /// </summary>
    public sealed partial class FileExplorerView
    {
        // ---------- Sıralama (G61.6) ----------

        // Vision açılınca her zaman kartın verdiği sıra (kalıcı değil); seçilen sıralama klasör değişince de sürer
        private FileSortColumn _sortColumn = FileSortColumn.None;
        private bool _sortDescending;

        /// <summary>Başlığa tıklama: aynı sütunsa yön değişir, değilse o sütuna göre artan. Yol sütunu sıralamaz.</summary>
        private void OnColumnClick(int column)
        {
            if (column < (int)FileSortColumn.Name || column > (int)FileSortColumn.Modified) return;
            var col = (FileSortColumn)column;
            if (_sortColumn == col) _sortDescending = !_sortDescending;
            else { _sortColumn = col; _sortDescending = false; }
            _list.SortColumn = (int)_sortColumn;
            _list.SortDescending = _sortDescending;
            if (_browser == null) { _list.Invalidate(); return; }

            // Seçim ve odaktaki öğe korunur
            var selected = new HashSet<string>(_list.SelectedItems.Cast<ListViewItem>()
                .Select(i => i.Tag as FsEntry).Where(x => x != null).Select(x => x.FullPath), StringComparer.Ordinal);
            var focused = _list.FocusedItem != null ? _list.FocusedItem.Tag as FsEntry : null;
            _list.Tag = null;
            FillList(_browser, false);
            if (selected.Count == 0) return;
            _list.BeginUpdate();
            ListViewItem first = null;
            foreach (ListViewItem it in _list.Items)
            {
                var en = it.Tag as FsEntry;
                bool sel = en != null && selected.Contains(en.FullPath);
                it.Selected = sel;
                if (sel && first == null) first = it;
                if (en != null && focused != null && en.FullPath == focused.FullPath) it.Focused = true;
            }
            _list.EndUpdate();
            if (first != null) first.EnsureVisible();
        }

        // ---------- Klasörde arama (G61.7) ----------

        private SearchBar _findBar;
        private readonly ToolTip _findTips = new DarkToolTip();
        private List<int> _findMatches = new List<int>();
        private int _findCurrent = -1;
        private string _findQuery = "";
        private string _findFolder;

        private void BuildFind(Control listHost)
        {
            _findBar = new SearchBar(_findTips, "Bu klasörde ada göre ara") { Visible = false };
            listHost.Controls.Add(_findBar);
            _findBar.BringToFront();
            listHost.Resize += (s, e) => PlaceFind();
            _findBar.Query.TextChanged += (s, e) => { _findQuery = _findBar.Query.Text; RefreshFind(true); };
            _findBar.Query.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.F3)
                {
                    e.SuppressKeyPress = e.Handled = true;
                    FindStep(!e.Shift);
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = e.Handled = true;
                    CloseFind();
                }
            };
            _findBar.Next.Click += (s, e) => { FindStep(true); _findBar.Query.Focus(); };
            _findBar.Prev.Click += (s, e) => { FindStep(false); _findBar.Query.Focus(); };
            _findBar.CloseButton.Click += (s, e) => CloseFind();
        }

        private bool FindOpen { get { return _findBar != null && _findBar.Visible; } }

        private void OpenFind()
        {
            if (_findBar == null || _browser == null || !_browser.Loaded) return;
            if (!FindOpen)
            {
                PlaceFind();
                _findFolder = _browser.Current.Path;
                _findBar.Visible = true;
                _findBar.BringToFront();
                RefreshFind(true);
            }
            _findBar.Query.Focus();
            _findBar.Query.SelectAll();
        }

        private void CloseFind()
        {
            if (!FindOpen) return;
            _findBar.Visible = false;
            _findMatches = new List<int>();
            _findCurrent = -1;
            _list.SearchMatches = null;
            _list.Invalidate();
            _list.Focus();   // seçili dosya seçili kalır: açılabilir / indirilebilir / silinebilir
        }

        /// <summary>Liste yeniden dolunca: klasör değiştiyse arama kapanır, değilse eşleşmeler yeniden bulunur.</summary>
        private void OnListFilled(FileBrowser b)
        {
            if (!FindOpen) return;
            if (b == null || !b.Loaded || b.Current.Path != _findFolder) { CloseFind(); return; }
            RefreshFind(false);
        }

        private List<FsEntry> ListedEntries()
        {
            return _list.Items.Cast<ListViewItem>().Select(i => i.Tag as FsEntry).ToList();
        }

        /// <summary>jump: sorgu değişti — ilk eşleşme seçilip gösterilir. Değilse seçim oynamaz.</summary>
        private void RefreshFind(bool jump)
        {
            _findMatches = FileListOrder.NameMatches(ListedEntries(), _findQuery);
            _list.SearchMatches = new HashSet<int>(_findMatches);
            if (jump && _findMatches.Count > 0) { GoFind(0); return; }
            int sel = _list.SelectedIndices.Count == 1 ? _list.SelectedIndices[0] : -1;
            _findCurrent = sel >= 0 ? _findMatches.IndexOf(sel) : -1;
            UpdateFindCount();
            _list.Invalidate();
        }

        private void FindStep(bool forward)
        {
            if (_findMatches.Count == 0) return;
            int from = _findCurrent >= 0 ? _findMatches[_findCurrent]
                     : _list.FocusedItem != null ? _list.FocusedItem.Index : -1;
            GoFind(TerminalSearchLogic.Step(_findMatches, from, forward));
        }

        private void GoFind(int index)
        {
            if (index < 0 || index >= _findMatches.Count) return;
            _findCurrent = index;
            int row = _findMatches[index];
            _list.BeginUpdate();
            _list.SelectedIndices.Clear();
            ListViewItem it = _list.Items[row];
            it.Selected = true;
            it.Focused = true;
            _list.EndUpdate();
            it.EnsureVisible();
            UpdateFindCount();
            _list.Invalidate();
        }

        private void UpdateFindCount()
        {
            bool has = _findQuery.Length > 0;
            _findBar.Count.Text = TerminalSearchLogic.CountText(_findCurrent, _findMatches.Count, has);
            _findBar.Count.ForeColor = has && _findMatches.Count == 0 ? Theme.Danger : Theme.TextMuted;
            _findBar.Next.Enabled = _findBar.Prev.Enabled = _findMatches.Count > 0;
        }

        private void PlaceFind()
        {
            if (_findBar == null || _findBar.Parent == null) return;
            Control host = _findBar.Parent;
            int x = host.ClientSize.Width - _findBar.Width - SystemInformation.VerticalScrollBarWidth - 10;
            _findBar.Location = new Point(Math.Max(4, x), 34);   // sütun başlıklarının altında
        }
    }
}
