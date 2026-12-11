using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CsvLineSorter
{
    /// <summary>
    /// The Diff tab: file 1 on the left and file 2 on the right, as in WinMerge. Both grids show the same
    /// list of aligned rows, so row N on the left and row N on the right belong together, and they scroll together.
    /// </summary>
    [DesignerCategory("Code")]
    internal sealed class DiffPage : Panel
    {
        private const string Legend = "빨간 칸: 다른 값  ·  노란 행: 다른 값이 있는 행  ·  파랑/초록 행: 한쪽에만 있는 행  ·  "
            + "회색: 그 파일에 없는 행  ·  노란 열 제목: 기준 컬럼";

        private const string CopyHint = "복사: 칸을 고르거나 줄 번호를 눌러 행을 고른 뒤 Ctrl+C (원본과 같은 쉼표 구분 형식)  ·  "
            + "Ctrl+Shift+C: 고른 행 전체  ·  오른쪽 클릭 메뉴";

        private static readonly Color ChangedText = Color.FromArgb(210, 0, 0);
        private static readonly Color ChangedCellBack = Color.FromArgb(255, 205, 205);
        private static readonly Color ChangedRowBack = Color.FromArgb(255, 249, 214);
        private static readonly Color Only1Back = Color.FromArgb(225, 238, 255);
        private static readonly Color Only2Back = Color.FromArgb(222, 245, 226);
        private static readonly Color MissingBack = Color.FromArgb(232, 232, 232);
        private static readonly Color SectionBack = Color.FromArgb(214, 222, 235);
        private static readonly Color KeyHeaderBack = Color.FromArgb(255, 236, 160);

        private readonly Action<string> showMessage;
        private readonly Font boldFont;
        private readonly TextBox keyColumnsBox = new TextBox();
        private readonly CheckBox useHeaderCheck = new CheckBox();
        private readonly CheckBox changedOnlyCheck = new CheckBox();
        private readonly Label summaryLabel = new Label();
        private readonly TextBox path1Box = new TextBox();
        private readonly TextBox path2Box = new TextBox();
        private readonly DiffGrid grid1 = new DiffGrid();
        private readonly DiffGrid grid2 = new DiffGrid();
        private readonly Control pane1;
        private readonly Control pane2;
        private DiffResult result;
        private List<DiffRow> visibleRows = new List<DiffRow>();
        private bool syncing;

        public DiffPage(Font boldFont, Action<string> showMessage)
        {
            this.boldFont = boldFont;
            this.showMessage = showMessage;
            Info = string.Empty;
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Control;
            Padding = new Padding(8, 6, 8, 4);

            pane1 = CreatePane(1, "1번 (왼쪽)", path1Box, grid1);
            pane2 = CreatePane(2, "2번 (오른쪽)", path2Box, grid2);
            TableLayoutPanel panes = new TableLayoutPanel();
            panes.Dock = DockStyle.Fill;
            panes.ColumnCount = 2;
            panes.RowCount = 1;
            panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            panes.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            panes.Controls.Add(pane1, 0, 0);
            panes.Controls.Add(pane2, 1, 0);

            summaryLabel.AutoSize = true;
            summaryLabel.UseMnemonic = false;
            summaryLabel.Dock = DockStyle.Top;
            summaryLabel.Padding = new Padding(3, 4, 3, 4);
            summaryLabel.Text = "왼쪽(1번)과 오른쪽(2번)에 비교할 파일을 넣고 [Diff]를 누르세요. "
                + "탐색기에서 각 쪽으로 끌어다 놓거나 [열기...]를 누릅니다. 두 파일을 한 번에 끌어다 놓아도 됩니다.";

            // Docked controls are laid out from the last added to the first.
            Controls.Add(panes);
            Controls.Add(summaryLabel);
            Controls.Add(CreateOptionsBar());
            Ui.EnableFileDrop(this, OnFileDrop);
        }

        public event EventHandler InfoChanged;

        /// <summary>Summary of the last Diff, for the status bar.</summary>
        public string Info { get; private set; }

        private Control CreateOptionsBar()
        {
            FlowLayoutPanel bar = Ui.CreateBar();
            Ui.AddInline(bar, Ui.CreateLabel("기준 컬럼:"), 3);
            keyColumnsBox.Text = "1";
            keyColumnsBox.Width = 90;
            keyColumnsBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    RunDiff();
                }
            };
            Ui.AddInline(bar, keyColumnsBox, 3);
            Label hint = Ui.CreateLabel("(쉼표로 여러 개, 예: 1,3)");
            hint.ForeColor = SystemColors.GrayText;
            Ui.AddInline(bar, hint, 3);

            useHeaderCheck.Text = "첫 행을 헤더로 사용 (주석 제외)";
            useHeaderCheck.Checked = true;
            Ui.AddInline(bar, useHeaderCheck, 20);
            bar.Controls.Add(Ui.CreateActionButton("Diff", boldFont, delegate { RunDiff(); }));

            changedOnlyCheck.Text = "다른 행만 보기";
            changedOnlyCheck.CheckedChanged += delegate { ShowRows(); };
            Ui.AddInline(bar, changedOnlyCheck, 20);
            return bar;
        }

        private Control CreatePane(int side, string title, TextBox pathBox, DiffGrid grid)
        {
            TableLayoutPanel pathRow = new TableLayoutPanel();
            pathRow.Dock = DockStyle.Top;
            pathRow.AutoSize = true;
            pathRow.ColumnCount = 3;
            pathRow.RowCount = 1;
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pathRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label label = Ui.CreateLabel(title);
            label.AutoSize = true;
            label.Font = boldFont;
            label.Anchor = AnchorStyles.Left;
            pathBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Button open = Ui.CreateButton("열기...", delegate { BrowseFile(side); });
            pathRow.Controls.Add(label, 0, 0);
            pathRow.Controls.Add(pathBox, 1, 0);
            pathRow.Controls.Add(open, 2, 0);

            SetUpGrid(grid, side);
            Panel pane = new Panel();
            pane.Dock = DockStyle.Fill;
            pane.Margin = new Padding(0, 0, side == 1 ? 3 : 0, 0);
            pane.Controls.Add(grid);
            pane.Controls.Add(pathRow);
            return pane;
        }

        private void SetUpGrid(DiffGrid grid, int side)
        {
            grid.Dock = DockStyle.Fill;
            grid.VirtualMode = true;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.AllowUserToOrderColumns = false;
            grid.BackgroundColor = SystemColors.Window;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = SystemColors.Control;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            // The line numbers are the row headers: clicking one selects the whole row.
            grid.SelectionMode = DataGridViewSelectionMode.RowHeaderSelect;
            grid.RowHeadersVisible = true;
            grid.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
            grid.RowHeadersDefaultCellStyle.BackColor = SystemColors.Control;
            grid.TopLeftHeaderCell.Value = "줄";

            grid.CellValueNeeded += (sender, e) => OnCellValueNeeded(side, e);
            grid.CellFormatting += (sender, e) => OnCellFormatting(side, e);
            grid.CellPainting += (sender, e) => OnCellPainting(side, e);
            grid.RowPrePaint += OnRowPrePaint;
            grid.Scroll += OnGridScroll;
            grid.ColumnWidthChanged += OnColumnWidthChanged;

            grid.CopyRequested += wholeRows => CopySelection(grid, side, wholeRows);
            grid.CellMouseDown += (sender, e) => SelectOnRightClick(grid, e);
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(CreateMenuItem("복사", "Ctrl+C", delegate { CopySelection(grid, side, false); }));
            menu.Items.Add(CreateMenuItem("선택한 행 전체 복사", "Ctrl+Shift+C", delegate { CopySelection(grid, side, true); }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(CreateMenuItem("모두 선택", "Ctrl+A", delegate { grid.SelectAll(); }));
            grid.ContextMenuStrip = menu;
        }

        private static ToolStripMenuItem CreateMenuItem(string text, string shortcut, EventHandler onClick)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text, null, onClick);
            item.ShortcutKeyDisplayString = shortcut;
            return item;
        }

        /// <summary>A right click outside the selection selects the clicked cell or row first, as in Excel.</summary>
        private static void SelectOnRightClick(DataGridView grid, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0)
            {
                return;
            }

            if (e.ColumnIndex < 0)
            {
                if ((grid.Rows.GetRowState(e.RowIndex) & DataGridViewElementStates.Selected) == 0)
                {
                    grid.ClearSelection();
                    grid.Rows[e.RowIndex].Selected = true;
                }
            }
            else if (!grid[e.ColumnIndex, e.RowIndex].Selected)
            {
                grid.ClearSelection();
                grid.CurrentCell = grid[e.ColumnIndex, e.RowIndex];
            }
        }

        /// <summary>
        /// Copies the selection of one side as comma-separated lines in that file's own format.
        /// The clipboard keeps the text after this program closes.
        /// </summary>
        private void CopySelection(DataGridView grid, int side, bool wholeRows)
        {
            SortedDictionary<int, SortedSet<int>> selection = new SortedDictionary<int, SortedSet<int>>();
            if (grid.AreAllCellsSelected(false))
            {
                for (int row = 0; row < grid.RowCount; row++)
                {
                    selection.Add(row, null);
                }
            }
            else
            {
                foreach (DataGridViewCell cell in grid.SelectedCells)
                {
                    SortedSet<int> columns;
                    if (!selection.TryGetValue(cell.RowIndex, out columns))
                    {
                        columns = new SortedSet<int>();
                        selection.Add(cell.RowIndex, columns);
                    }

                    columns.Add(cell.ColumnIndex);
                }
            }

            int copiedRows;
            string text = DiffCopy.BuildText(visibleRows, side, selection, wholeRows, out copiedRows);
            if (text.Length == 0)
            {
                showMessage("복사할 내용이 없습니다. 구역 제목 줄과 회색 빈 행은 복사되지 않습니다.");
                return;
            }

            try
            {
                DataObject data = new DataObject();
                data.SetData(DataFormats.UnicodeText, text);
                data.SetData(DataFormats.Text, text);
                Clipboard.SetDataObject(data, true, 5, 100);
            }
            catch (ExternalException)
            {
                Ui.ShowWarning(this, "다른 프로그램이 클립보드를 쓰고 있어서 복사하지 못했습니다. 다시 시도하세요.");
                return;
            }

            showMessage(side + "번 파일의 " + copiedRows + "행을 원본과 같은 쉼표 구분 형식으로 복사했습니다. "
                + "메모장 같은 곳에 Ctrl+V로 붙여 넣으세요.");
        }

        /// <summary>
        /// Two or more files fill both sides in order. One file goes to the side it was dropped on,
        /// or to the first empty side when it was dropped on the options.
        /// </summary>
        private void OnFileDrop(object sender, DragEventArgs e)
        {
            string[] files = Ui.DroppedPaths(e).Where(path => File.Exists(path)).Select(path => Path.GetFullPath(path)).ToArray();
            if (files.Length == 0)
            {
                showMessage("폴더가 아닌 파일을 끌어다 놓으세요.");
                return;
            }

            if (files.Length >= 2)
            {
                SetPath(path1Box, files[0]);
                SetPath(path2Box, files[1]);
                showMessage("1번(왼쪽)과 2번(오른쪽) 파일을 넣었습니다."
                    + (files.Length > 2 ? " 세 번째 파일부터는 쓰지 않습니다." : string.Empty) + " [Diff]를 누르세요.");
                return;
            }

            int side = SideOf((Control)sender);
            if (side == 0)
            {
                side = path1Box.Text.Trim().Length > 0 && path2Box.Text.Trim().Length == 0 ? 2 : 1;
            }

            SetPath(side == 1 ? path1Box : path2Box, files[0]);
            showMessage(side + "번 파일을 넣었습니다. 양쪽 파일이 준비되면 [Diff]를 누르세요.");
        }

        private int SideOf(Control control)
        {
            for (Control current = control; current != null; current = current.Parent)
            {
                if (current == pane1)
                {
                    return 1;
                }

                if (current == pane2)
                {
                    return 2;
                }
            }

            return 0;
        }

        private void BrowseFile(int side)
        {
            TextBox pathBox = side == 1 ? path1Box : path2Box;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = side + "번 파일 선택";
                dialog.Filter = "CSV 파일 (*.csv)|*.csv|모든 파일 (*.*)|*.*";
                string current = CleanPath(pathBox.Text);
                if (current.Length > 0 && File.Exists(current))
                {
                    dialog.InitialDirectory = Path.GetDirectoryName(current);
                }

                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    SetPath(pathBox, dialog.FileName);
                }
            }
        }

        /// <summary>Shows the end of a long path, where the file name is.</summary>
        private static void SetPath(TextBox pathBox, string path)
        {
            pathBox.Text = path;
            pathBox.Select(pathBox.TextLength, 0);
            pathBox.ScrollToCaret();
        }

        private static string CleanPath(string text)
        {
            return text.Trim().Trim('"');
        }

        private void RunDiff()
        {
            string path1 = CleanPath(path1Box.Text);
            string path2 = CleanPath(path2Box.Text);
            if (path1.Length == 0 || path2.Length == 0)
            {
                Ui.ShowWarning(this, "왼쪽(1번)과 오른쪽(2번)에 비교할 파일을 넣으세요.\n탐색기에서 각 쪽으로 끌어다 놓거나 [열기...]를 누릅니다.");
                return;
            }

            if (!File.Exists(path1) || !File.Exists(path2))
            {
                Ui.ShowWarning(this, "파일이 없습니다:\n" + (File.Exists(path1) ? path2 : path1));
                return;
            }

            int[] keyColumns;
            if (!CsvDiff.TryParseKeyColumns(keyColumnsBox.Text, out keyColumns))
            {
                Ui.ShowWarning(this, "기준 컬럼은 1부터 시작하는 열 번호를 쉼표로 구분해 적습니다.\n예: 1 또는 1,3");
                keyColumnsBox.Focus();
                return;
            }

            TextFile file1;
            TextFile file2;
            try
            {
                file1 = TextFile.Read(path1);
                file2 = TextFile.Read(path2);
            }
            catch (IOException ex)
            {
                Ui.ShowWarning(this, "파일을 읽지 못했습니다.\n\n" + ex.Message);
                return;
            }
            catch (UnauthorizedAccessException ex)
            {
                Ui.ShowWarning(this, "파일을 읽지 못했습니다.\n\n" + ex.Message);
                return;
            }

            DiffResult diff = CsvDiff.Compare(file1.Lines, file2.Lines, keyColumns, useHeaderCheck.Checked);
            int largestKey = keyColumns.Max() + 1;
            if (largestKey > diff.ColumnCount)
            {
                Ui.ShowWarning(this, "기준 컬럼 " + largestKey + "번이 없습니다. 두 파일의 열은 최대 " + diff.ColumnCount + "개입니다.");
                keyColumnsBox.Focus();
                return;
            }

            Display(diff, keyColumns);
            showMessage("Diff를 마쳤습니다. 기준 컬럼 값이 같은 행끼리 같은 줄에 맞춰 보여 주고, 다른 값은 빨간색입니다.");
        }

        private void Display(DiffResult diff, int[] keyColumns)
        {
            result = diff;
            Info = "기준 컬럼 " + CsvDiff.FormatKeyColumns(keyColumns) + "  |  같음 " + diff.SameCount
                + "  |  다름 " + diff.ChangedCount + "  |  1번에만 " + diff.Only1Count + "  |  2번에만 " + diff.Only2Count;
            string summary = Info;
            if (diff.Duplicate1Count + diff.Duplicate2Count > 0)
            {
                summary += "\n기준 값이 겹치는 행은 나온 순서대로 짝지었습니다 (1번 " + diff.Duplicate1Count
                    + "행, 2번 " + diff.Duplicate2Count + "행)";
            }

            summaryLabel.Text = summary + "\n" + Legend + "\n" + CopyHint;
            EventHandler handler = InfoChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }

            BuildColumns(grid1, diff.Header1, diff, keyColumns);
            BuildColumns(grid2, diff.Header2, diff, keyColumns);
            SetColumnWidths();
            ShowRows();
        }

        private void BuildColumns(DataGridView grid, string[] header, DiffResult diff, int[] keyColumns)
        {
            grid.RowCount = 0;
            grid.Columns.Clear();
            grid.RowTemplate.Height = grid.Font.Height + 8;
            for (int column = 0; column < diff.ColumnCount; column++)
            {
                string title = (column + 1).ToString(CultureInfo.InvariantCulture);
                if (header != null && column < header.Length)
                {
                    title += ": " + header[column];
                }

                DataGridViewColumn added = AddColumn(grid, title);
                if (keyColumns.Contains(column))
                {
                    added.HeaderCell.Style.BackColor = KeyHeaderBack;
                    added.HeaderCell.Style.Font = boldFont;
                }

                if (HeaderDiffers(column, diff.Header1, diff.Header2))
                {
                    added.HeaderCell.Style.ForeColor = ChangedText;
                }
            }
        }

        private static DataGridViewColumn AddColumn(DataGridView grid, string title)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.HeaderText = title;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.FillWeight = 1;
            grid.Columns.Add(column);
            return column;
        }

        private static bool HeaderDiffers(int column, string[] header1, string[] header2)
        {
            if (header1 == null || header2 == null)
            {
                return false;
            }

            string name1 = column < header1.Length ? header1[column] : string.Empty;
            string name2 = column < header2.Length ? header2[column] : string.Empty;
            return name1 != name2;
        }

        /// <summary>
        /// Gives a column the same width on both sides, fitted to both titles and the first rows of both files,
        /// so the two grids line up and scroll sideways together.
        /// </summary>
        private void SetColumnWidths()
        {
            TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            int[] widths = new int[grid1.Columns.Count];
            for (int i = 0; i < widths.Length; i++)
            {
                widths[i] = Math.Max(
                    TextRenderer.MeasureText(grid1.Columns[i].HeaderText, boldFont, Size.Empty, flags).Width,
                    TextRenderer.MeasureText(grid2.Columns[i].HeaderText, boldFont, Size.Empty, flags).Width);
            }

            foreach (DiffRow row in result.Rows.Where(r => r.Kind != DiffRowKind.Section).Take(500))
            {
                for (int side = 1; side <= 2; side++)
                {
                    string[] values = row.ValuesOf(side);
                    for (int column = 0; values != null && column < values.Length && column < widths.Length; column++)
                    {
                        Widen(widths, column, values[column], flags);
                    }
                }
            }

            int largestLine = result.Rows.Select(row => Math.Max(row.Line1, row.Line2)).DefaultIfEmpty(0).Max();
            int lineWidth = Math.Max(
                TextRenderer.MeasureText("줄", Font, Size.Empty, flags).Width,
                TextRenderer.MeasureText(largestLine.ToString(CultureInfo.InvariantCulture), Font, Size.Empty, flags).Width);

            int padding = Font.Height;
            int maxWidth = TextRenderer.MeasureText(new string('0', 32), Font).Width;
            syncing = true;
            try
            {
                grid1.RowHeadersWidth = lineWidth + padding;
                grid2.RowHeadersWidth = lineWidth + padding;
                for (int i = 0; i < widths.Length; i++)
                {
                    int width = Math.Min(widths[i] + padding, maxWidth);
                    grid1.Columns[i].Width = width;
                    grid2.Columns[i].Width = width;
                }
            }
            finally
            {
                syncing = false;
            }
        }

        private void Widen(int[] widths, int index, string text, TextFormatFlags flags)
        {
            if (!string.IsNullOrEmpty(text))
            {
                widths[index] = Math.Max(widths[index], TextRenderer.MeasureText(text, Font, Size.Empty, flags).Width);
            }
        }

        private void ShowRows()
        {
            if (result == null)
            {
                return;
            }

            visibleRows = changedOnlyCheck.Checked
                ? result.Rows.Where(row => row.Kind != DiffRowKind.Same).ToList()
                : result.Rows;
            foreach (DataGridView grid in new[] { grid1, grid2 })
            {
                grid.RowCount = 0;
                grid.RowCount = visibleRows.Count;
                grid.Invalidate();
            }
        }

        private void OnCellValueNeeded(int side, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= visibleRows.Count)
            {
                return;
            }

            string[] values = visibleRows[e.RowIndex].ValuesOf(side);
            e.Value = values != null && e.ColumnIndex < values.Length ? values[e.ColumnIndex] : null;
        }

        /// <summary>Draws the line number of that side's file in the row header.</summary>
        private void OnCellPainting(int side, DataGridViewCellPaintingEventArgs e)
        {
            if (e.ColumnIndex != -1 || e.RowIndex < 0 || e.RowIndex >= visibleRows.Count)
            {
                return;
            }

            e.Paint(e.ClipBounds,
                DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground);
            DiffRow row = visibleRows[e.RowIndex];
            if (row.ValuesOf(side) != null)
            {
                bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
                Rectangle bounds = new Rectangle(e.CellBounds.Left, e.CellBounds.Top, e.CellBounds.Width - 6, e.CellBounds.Height);
                TextRenderer.DrawText(e.Graphics, row.LineOf(side).ToString(CultureInfo.InvariantCulture), Font, bounds,
                    selected ? SystemColors.HighlightText : SystemColors.GrayText,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            e.Handled = true;
        }

        private void OnCellFormatting(int side, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= visibleRows.Count)
            {
                return;
            }

            DiffRow row = visibleRows[e.RowIndex];
            if (row.Kind == DiffRowKind.Section)
            {
                return;
            }

            if (row.ValuesOf(side) == null)
            {
                e.CellStyle.BackColor = MissingBack;
                return;
            }

            int column = e.ColumnIndex;
            if (row.Kind == DiffRowKind.Changed)
            {
                if (column >= 0 && column < row.Differs.Length && row.Differs[column])
                {
                    e.CellStyle.ForeColor = ChangedText;
                    e.CellStyle.BackColor = ChangedCellBack;
                }
                else
                {
                    e.CellStyle.BackColor = ChangedRowBack;
                }
            }
            else if (row.Kind == DiffRowKind.Only1)
            {
                e.CellStyle.BackColor = Only1Back;
            }
            else if (row.Kind == DiffRowKind.Only2)
            {
                e.CellStyle.BackColor = Only2Back;
            }
        }

        /// <summary>Section rows are drawn as one band across the grid.</summary>
        private void OnRowPrePaint(object sender, DataGridViewRowPrePaintEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= visibleRows.Count || visibleRows[e.RowIndex].Kind != DiffRowKind.Section)
            {
                return;
            }

            DataGridView grid = (DataGridView)sender;
            using (SolidBrush brush = new SolidBrush(SectionBack))
            {
                e.Graphics.FillRectangle(brush, e.RowBounds);
            }

            Rectangle textBounds = new Rectangle(
                e.RowBounds.Left + 6, e.RowBounds.Top, Math.Max(0, grid.ClientSize.Width - 12), e.RowBounds.Height);
            TextRenderer.DrawText(e.Graphics, visibleRows[e.RowIndex].Title, boldFont, textBounds, SystemColors.ControlText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            e.Handled = true;
        }

        private void OnGridScroll(object sender, ScrollEventArgs e)
        {
            if (syncing)
            {
                return;
            }

            DataGridView source = (DataGridView)sender;
            DataGridView target = source == grid1 ? grid2 : grid1;
            syncing = true;
            try
            {
                if (e.ScrollOrientation == ScrollOrientation.VerticalScroll)
                {
                    if (source.FirstDisplayedScrollingRowIndex >= 0 && source.FirstDisplayedScrollingRowIndex < target.RowCount)
                    {
                        target.FirstDisplayedScrollingRowIndex = source.FirstDisplayedScrollingRowIndex;
                    }
                }
                else
                {
                    target.HorizontalScrollingOffset = source.HorizontalScrollingOffset;
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                // The other side cannot scroll that far (for example while the window is being resized).
            }
            finally
            {
                syncing = false;
            }

            if (e.ScrollOrientation == ScrollOrientation.HorizontalScroll)
            {
                // A sideways scroll only shifts the drawn pixels, which breaks the section titles
                // drawn across the whole row, so draw both grids again.
                source.Invalidate();
                target.Invalidate();
            }
        }

        private void OnColumnWidthChanged(object sender, DataGridViewColumnEventArgs e)
        {
            if (syncing)
            {
                return;
            }

            DataGridView target = sender == grid1 ? grid2 : grid1;
            if (e.Column.Index < target.Columns.Count)
            {
                syncing = true;
                try
                {
                    target.Columns[e.Column.Index].Width = e.Column.Width;
                }
                finally
                {
                    syncing = false;
                }
            }
        }
    }
}
