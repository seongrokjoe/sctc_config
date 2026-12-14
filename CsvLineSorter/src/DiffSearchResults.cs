using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace CsvLineSorter
{
    /// <summary>
    /// The list under one side of the Diff with every cell that [모두 찾기] found in that file, in the order the
    /// rows are shown. Choosing an entry shows that cell in the grid above.
    /// </summary>
    [DesignerCategory("Code")]
    internal sealed class DiffSearchResults : Panel
    {
        private readonly int side;
        private readonly Label titleLabel = new Label();
        private readonly Button closeButton;
        private readonly ListView list = new BufferedListView();
        private List<DiffMatch> matches = new List<DiffMatch>();
        private string[] columnTitles = new string[0];
        private bool columnsSized;
        private bool updating;

        public DiffSearchResults(int side)
        {
            this.side = side;
            Dock = DockStyle.Fill;

            titleLabel.AutoSize = false;
            titleLabel.AutoEllipsis = true;
            titleLabel.UseMnemonic = false;
            titleLabel.Dock = DockStyle.Fill;
            titleLabel.TextAlign = ContentAlignment.MiddleLeft;
            closeButton = Ui.CreateButton("닫기", delegate
            {
                EventHandler handler = CloseRequested;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            });

            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.GridLines = true;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.VirtualMode = true;
            list.Columns.Add("줄", 40, HorizontalAlignment.Right);
            list.Columns.Add("구분", 40);
            list.Columns.Add("열", 40);
            list.Columns.Add("찾은 값", 40);
            list.Columns.Add("행 내용 (원본 그대로)", 40);
            list.RetrieveVirtualItem += OnRetrieveVirtualItem;
            list.SelectedIndexChanged += delegate { ChooseSelected(false); };
            list.MouseClick += delegate { ChooseSelected(false); };
            list.ItemActivate += delegate { ChooseSelected(true); };

            Controls.Add(list);
            Controls.Add(Ui.CreateStretchRow(0, titleLabel, closeButton));
            Clear();
        }

        /// <summary>Raised when an entry is chosen; true when it was opened with Enter or a double click.</summary>
        public event Action<DiffMatch, bool> MatchChosen;

        public event EventHandler CloseRequested;

        /// <summary>The text the list was made for, or null when the list is closed.</summary>
        public string Term { get; private set; }

        public int Count
        {
            get { return matches.Count; }
        }

        /// <param name="hiddenCount">Matches in rows that are hidden now, so not in the list.</param>
        /// <param name="titles">The column titles of the grid, for the 열 column.</param>
        public void ShowMatches(string term, List<DiffMatch> found, int hiddenCount, string[] titles)
        {
            SizeColumns();
            columnTitles = titles;
            SetMatches(term, found);
            if (found.Count > 0)
            {
                list.EnsureVisible(0);
            }

            int rowCount = found.Select(match => match.RowIndex).Distinct().Count();
            string text = side + "번 검색 결과  \"" + term + "\"  "
                + (found.Count == 0 ? "찾지 못했습니다" : found.Count + "칸 (" + rowCount + "행)");
            if (hiddenCount > 0)
            {
                text += "  ·  숨긴 같은 행에 " + hiddenCount + "칸 더";
            }

            titleLabel.Text = text;
            closeButton.Visible = true;
        }

        public void Clear()
        {
            SetMatches(null, new List<DiffMatch>());
            titleLabel.Text = side + "번 파일: 위쪽 찾기 칸에서 [모두 찾기]를 누르면 찾은 칸이 여기에 나옵니다.";
            closeButton.Visible = false;
        }

        /// <summary>Selects the first entry, which shows its cell in the grid.</summary>
        public void SelectFirst()
        {
            if (matches.Count > 0)
            {
                list.SelectedIndices.Add(0);
            }
        }

        private void SetMatches(string term, List<DiffMatch> found)
        {
            updating = true;
            try
            {
                list.SelectedIndices.Clear();
                Term = term;
                matches = found;
                list.VirtualListSize = found.Count;
                list.Invalidate();
            }
            finally
            {
                updating = false;
            }
        }

        /// <summary>Sizes the columns once, from the font the list has by then, so they follow the screen's DPI.</summary>
        private void SizeColumns()
        {
            if (columnsSized)
            {
                return;
            }

            int unit = list.Font.Height;
            int[] widths = { unit * 4, unit * 4, unit * 9, unit * 12, unit * 40 };
            for (int i = 0; i < widths.Length; i++)
            {
                list.Columns[i].Width = widths[i];
            }

            columnsSized = true;
        }

        private void ChooseSelected(bool open)
        {
            Action<DiffMatch, bool> handler = MatchChosen;
            if (updating || handler == null || list.SelectedIndices.Count == 0)
            {
                return;
            }

            int index = list.SelectedIndices[0];
            if (index >= 0 && index < matches.Count)
            {
                handler(matches[index], open);
            }
        }

        private void OnRetrieveVirtualItem(object sender, RetrieveVirtualItemEventArgs e)
        {
            // The list can ask for an old index while its size is being changed.
            if (e.ItemIndex < 0 || e.ItemIndex >= matches.Count)
            {
                e.Item = new ListViewItem(Enumerable.Repeat(string.Empty, list.Columns.Count).ToArray());
                return;
            }

            DiffMatch match = matches[e.ItemIndex];
            DiffRow row = match.Row;
            string[] raw = row.RawOf(side);
            ListViewItem item = new ListViewItem(new[]
            {
                row.LineOf(side).ToString(CultureInfo.InvariantCulture),
                KindText(row, match.Column),
                match.Column < columnTitles.Length
                    ? columnTitles[match.Column]
                    : (match.Column + 1).ToString(CultureInfo.InvariantCulture),
                DiffSearch.CellAt(row, side, match.Column) ?? string.Empty,
                raw == null ? string.Empty : string.Join(",", raw),
            });
            item.BackColor = KindBack(row, match.Column);
            e.Item = item;
        }

        private static bool CellDiffers(DiffRow row, int column)
        {
            return row.Differs != null && column < row.Differs.Length && row.Differs[column];
        }

        private static string KindText(DiffRow row, int column)
        {
            switch (row.Kind)
            {
                case DiffRowKind.Changed:
                    return CellDiffers(row, column) ? "다른 값" : "다른 행";
                case DiffRowKind.Only1:
                    return "1번에만";
                case DiffRowKind.Only2:
                    return "2번에만";
                default:
                    return "같음";
            }
        }

        /// <summary>The same colors as the cell in the grid.</summary>
        private static Color KindBack(DiffRow row, int column)
        {
            switch (row.Kind)
            {
                case DiffRowKind.Changed:
                    return CellDiffers(row, column) ? DiffPage.ChangedCellBack : DiffPage.ChangedRowBack;
                case DiffRowKind.Only1:
                    return DiffPage.Only1Back;
                case DiffRowKind.Only2:
                    return DiffPage.Only2Back;
                default:
                    return SystemColors.Window;
            }
        }

        private sealed class BufferedListView : ListView
        {
            public BufferedListView()
            {
                DoubleBuffered = true;
            }
        }
    }
}
