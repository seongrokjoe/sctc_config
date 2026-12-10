using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CsvLineSorter
{
    [DesignerCategory("Code")]
    internal sealed class MainForm : Form
    {
        private const string AppTitle = "CSV Line Sorter";

        private readonly ListBox fileList = new ListBox();
        private readonly RadioButton ascendingRadio = new RadioButton();
        private readonly RadioButton descendingRadio = new RadioButton();
        private readonly CheckBox keepHeaderCheck = new CheckBox();
        private readonly TabControl tabs = new TabControl();
        private readonly ToolStripStatusLabel messageLabel = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel documentLabel = new ToolStripStatusLabel();
        private readonly Font editorFont = new Font("Consolas", 10F);

        public MainForm()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Malgun Gothic", 9F);
            Text = AppTitle;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1000, 700);
            MinimumSize = new Size(700, 450);

            // Docked controls are laid out from the last added to the first,
            // so the fill control is added first and the top bar last.
            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.Padding = new Padding(8, 6, 8, 4);
            content.Controls.Add(CreateTabs());
            content.Controls.Add(CreateOutputBar());
            content.Controls.Add(CreateFileGroup());
            content.Controls.Add(CreateInputBar());

            StatusStrip statusStrip = new StatusStrip();
            messageLabel.Spring = true;
            messageLabel.TextAlign = ContentAlignment.MiddleLeft;
            messageLabel.Text = "CSV 파일을 추가하거나 탐색기에서 끌어다 놓으세요.";
            statusStrip.Items.Add(messageLabel);
            statusStrip.Items.Add(documentLabel);

            Controls.Add(content);
            Controls.Add(statusStrip);
            EnableFileDrop(this);

            ResumeLayout(false);
            PerformLayout();
        }

        /// <summary>Adds files to the list. Folders, missing paths and files already listed are skipped.</summary>
        public void AddFiles(IEnumerable<string> paths)
        {
            int added = 0;
            int skipped = 0;
            foreach (string path in paths)
            {
                if (!File.Exists(path))
                {
                    skipped++;
                    continue;
                }

                string fullPath = Path.GetFullPath(path);
                if (fileList.Items.Cast<string>().Any(item => string.Equals(item, fullPath, StringComparison.OrdinalIgnoreCase)))
                {
                    skipped++;
                    continue;
                }

                fileList.Items.Add(fullPath);
                added++;
            }

            if (added + skipped == 0)
            {
                return;
            }

            string message = "파일 " + added + "개를 추가했습니다.";
            if (skipped > 0)
            {
                message += " (폴더·중복·없는 파일 " + skipped + "개 제외)";
            }

            SetMessage(message + " 정렬 방향을 고르고 [정렬]을 누르세요.");
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.S))
            {
                SaveCurrentTab();
                return true;
            }

            // Ctrl+Tab would otherwise only move the focus out of the editor.
            if ((keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.Shift | Keys.Tab)) && tabs.TabCount > 1)
            {
                int step = (keyData & Keys.Shift) == Keys.Shift ? tabs.TabCount - 1 : 1;
                tabs.SelectedIndex = (tabs.SelectedIndex + step) % tabs.TabCount;
                return true;
            }

            // A multiline TextBox does not handle Ctrl+A by itself.
            TextBox textBox = ActiveControl as TextBox;
            if (keyData == (Keys.Control | Keys.A) && textBox != null)
            {
                textBox.SelectAll();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            int modified = tabs.TabPages.Cast<TabPage>().Count(page => GetDocument(page).Editor.Modified);
            if (modified > 0 && !ConfirmDiscard(modified))
            {
                e.Cancel = true;
            }

            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                editorFont.Dispose();
            }

            base.Dispose(disposing);
        }

        private Control CreateInputBar()
        {
            FlowLayoutPanel bar = CreateBar();
            bar.Controls.Add(CreateButton("파일 추가...", delegate { BrowseFiles(); }));
            bar.Controls.Add(CreateButton("선택 제거", delegate { RemoveSelectedFiles(); }));
            bar.Controls.Add(CreateButton("모두 제거", delegate { RemoveAllFiles(); }));

            ascendingRadio.Text = "오름차순";
            ascendingRadio.Checked = true;
            descendingRadio.Text = "내림차순";
            keepHeaderCheck.Text = "첫 행을 헤더로 고정 (주석 제외)";
            keepHeaderCheck.Checked = true;

            foreach (ButtonBase option in new ButtonBase[] { ascendingRadio, descendingRadio, keepHeaderCheck })
            {
                option.AutoSize = true;
                option.Anchor = AnchorStyles.Left;
                option.Margin = new Padding(12, 3, 3, 3);
                bar.Controls.Add(option);
            }

            Button sortButton = CreateButton("정렬", delegate { SortFiles(); });
            sortButton.Margin = new Padding(16, 3, 3, 3);
            sortButton.MinimumSize = new Size(90, 0);
            sortButton.Font = new Font(Font, FontStyle.Bold);
            bar.Controls.Add(sortButton);
            return bar;
        }

        private Control CreateFileGroup()
        {
            GroupBox group = new GroupBox();
            group.Text = "정렬할 파일 (탐색기에서 여러 파일을 끌어다 놓을 수 있습니다. Delete 키로 선택 제거)";
            group.Dock = DockStyle.Top;
            group.Height = 150;
            group.Padding = new Padding(6, 4, 6, 6);

            fileList.Dock = DockStyle.Fill;
            fileList.IntegralHeight = false;
            fileList.HorizontalScrollbar = true;
            fileList.SelectionMode = SelectionMode.MultiExtended;
            fileList.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Delete)
                {
                    RemoveSelectedFiles();
                }
            };

            group.Controls.Add(fileList);
            return group;
        }

        private Control CreateOutputBar()
        {
            FlowLayoutPanel bar = CreateBar();
            bar.Padding = new Padding(0, 4, 0, 2);
            bar.Controls.Add(CreateButton("저장... (Ctrl+S)", delegate { SaveCurrentTab(); }));
            bar.Controls.Add(CreateButton("탭 닫기", delegate { CloseCurrentTab(); }));
            return bar;
        }

        private Control CreateTabs()
        {
            tabs.Dock = DockStyle.Fill;
            tabs.ShowToolTips = true;
            tabs.SelectedIndexChanged += delegate { ShowDocumentInfo(); };
            return tabs;
        }

        private static FlowLayoutPanel CreateBar()
        {
            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Top;
            bar.AutoSize = true;
            bar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            bar.WrapContents = true;
            return bar;
        }

        private static Button CreateButton(string text, EventHandler onClick)
        {
            Button button = new Button();
            button.Text = text;
            button.AutoSize = true;
            button.Padding = new Padding(6, 2, 6, 2);
            button.Click += onClick;
            return button;
        }

        private TextBox CreateEditor()
        {
            TextBox editor = new TextBox();
            editor.Multiline = true;
            editor.AcceptsReturn = true;
            editor.AcceptsTab = true;
            editor.WordWrap = false;
            editor.ScrollBars = ScrollBars.Both;
            editor.MaxLength = 0;
            editor.HideSelection = false;
            editor.BorderStyle = BorderStyle.None;
            editor.Font = editorFont;
            editor.Dock = DockStyle.Fill;
            return editor;
        }

        /// <summary>Every control is its own drop target, so each one needs the handlers.</summary>
        private void EnableFileDrop(Control control)
        {
            control.AllowDrop = true;
            control.DragEnter += OnFileDragOver;
            control.DragOver += OnFileDragOver;
            control.DragDrop += OnFileDrop;
            foreach (Control child in control.Controls)
            {
                EnableFileDrop(child);
            }
        }

        private void OnFileDragOver(object sender, DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void OnFileDrop(object sender, DragEventArgs e)
        {
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null)
            {
                AddFiles(paths);
            }
        }

        private void BrowseFiles()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "정렬할 파일 선택";
                dialog.Filter = "CSV 파일 (*.csv)|*.csv|모든 파일 (*.*)|*.*";
                dialog.Multiselect = true;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    AddFiles(dialog.FileNames);
                }
            }
        }

        private void RemoveSelectedFiles()
        {
            List<object> selected = fileList.SelectedItems.Cast<object>().ToList();
            foreach (object item in selected)
            {
                fileList.Items.Remove(item);
            }

            if (selected.Count > 0)
            {
                SetMessage("목록에서 파일 " + selected.Count + "개를 제거했습니다. 열린 탭은 그대로 둡니다.");
            }
        }

        private void RemoveAllFiles()
        {
            fileList.Items.Clear();
            SetMessage("파일 목록을 비웠습니다. 열린 탭은 그대로 둡니다.");
        }

        private void SortFiles()
        {
            if (fileList.Items.Count == 0)
            {
                SetMessage("정렬할 파일을 먼저 추가하세요.");
                return;
            }

            bool descending = descendingRadio.Checked;
            bool keepHeader = keepHeaderCheck.Checked;
            List<string> paths = fileList.Items.Cast<string>().ToList();

            int modified = paths.Select(path => FindTab(path)).Count(page => page != null && GetDocument(page).Editor.Modified);
            if (modified > 0 && !ConfirmDiscard(modified))
            {
                return;
            }

            List<string> errors = new List<string>();
            TabPage firstPage = null;
            UseWaitCursor = true;
            try
            {
                foreach (string path in paths)
                {
                    try
                    {
                        TextFile file = TextFile.Read(path);
                        SortResult result = LineSorter.Sort(file.Lines, descending, keepHeader);
                        TabPage page = FindTab(path) ?? AddTab(path);
                        GetDocument(page).Show(file, result, descending);
                        if (firstPage == null)
                        {
                            firstPage = page;
                        }
                    }
                    catch (IOException ex)
                    {
                        errors.Add(path + "\n  " + ex.Message);
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        errors.Add(path + "\n  " + ex.Message);
                    }
                }
            }
            finally
            {
                UseWaitCursor = false;
            }

            if (firstPage != null)
            {
                tabs.SelectedTab = firstPage;
            }

            ShowDocumentInfo();
            int sortedCount = paths.Count - errors.Count;
            SetMessage("파일 " + sortedCount + "개를 " + (descending ? "내림차순" : "오름차순")
                + "으로 정렬했습니다. 아직 저장되지 않았습니다. 저장하려면 탭을 고르고 [저장...]을 누르세요.");

            if (errors.Count > 0)
            {
                MessageBox.Show(this, "다음 파일을 읽지 못했습니다.\n\n" + string.Join("\n", errors),
                    AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private TabPage AddTab(string path)
        {
            TextBox editor = CreateEditor();
            TabPage page = new TabPage(Path.GetFileName(path));
            page.ToolTipText = path;
            page.Tag = new SortedDocument(path, editor);
            page.Controls.Add(editor);
            EnableFileDrop(page);
            tabs.TabPages.Add(page);
            return page;
        }

        private TabPage FindTab(string path)
        {
            return tabs.TabPages.Cast<TabPage>().FirstOrDefault(
                page => string.Equals(GetDocument(page).SourcePath, path, StringComparison.OrdinalIgnoreCase));
        }

        private static SortedDocument GetDocument(TabPage page)
        {
            return (SortedDocument)page.Tag;
        }

        private void SaveCurrentTab()
        {
            if (tabs.SelectedTab == null)
            {
                SetMessage("저장할 탭이 없습니다. 먼저 [정렬]을 누르세요.");
                return;
            }

            SortedDocument document = GetDocument(tabs.SelectedTab);
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "정렬 결과 저장";
                dialog.Filter = "CSV 파일 (*.csv)|*.csv|모든 파일 (*.*)|*.*";
                if (!string.Equals(Path.GetExtension(document.SourcePath), ".csv", StringComparison.OrdinalIgnoreCase))
                {
                    dialog.FilterIndex = 2;
                }

                dialog.InitialDirectory = Path.GetDirectoryName(document.SourcePath);
                dialog.FileName = document.DefaultSaveName;
                dialog.OverwritePrompt = true;
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    TextFile.Write(dialog.FileName, document.Editor.Text, document.Encoding, document.LineEnding);
                }
                catch (IOException ex)
                {
                    ShowSaveError(ex);
                    return;
                }
                catch (UnauthorizedAccessException ex)
                {
                    ShowSaveError(ex);
                    return;
                }

                document.Editor.Modified = false;
                SetMessage("저장했습니다: " + dialog.FileName);
            }
        }

        private void ShowSaveError(Exception ex)
        {
            MessageBox.Show(this, "저장하지 못했습니다.\n\n" + ex.Message, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void CloseCurrentTab()
        {
            TabPage page = tabs.SelectedTab;
            if (page == null)
            {
                return;
            }

            if (GetDocument(page).Editor.Modified && !ConfirmDiscard(1))
            {
                return;
            }

            tabs.TabPages.Remove(page);
            page.Dispose();
            ShowDocumentInfo();
        }

        private bool ConfirmDiscard(int modifiedCount)
        {
            DialogResult answer = MessageBox.Show(this,
                "직접 수정하고 저장하지 않은 탭이 " + modifiedCount + "개 있습니다.\n수정 내용을 버리고 계속할까요?",
                AppTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            return answer == DialogResult.Yes;
        }

        private void ShowDocumentInfo()
        {
            // A new tab is selected as soon as it is added, before its result is shown.
            SortedDocument document = tabs.SelectedTab == null ? null : GetDocument(tabs.SelectedTab);
            if (document == null || document.Result == null)
            {
                documentLabel.Text = string.Empty;
                return;
            }

            SortResult result = document.Result;
            List<string> parts = new List<string>();
            parts.Add(document.Descending ? "내림차순" : "오름차순");
            parts.Add("주석 " + result.CommentCount);
            if (result.HeaderKept)
            {
                parts.Add("헤더 1");
            }

            parts.Add("데이터 " + result.DataCount);
            if (result.BlankCount > 0)
            {
                parts.Add("빈 줄 " + result.BlankCount + "개 제거");
            }

            parts.Add(TextFile.DescribeEncoding(document.Encoding));
            parts.Add(TextFile.DescribeLineEnding(document.LineEnding));
            documentLabel.Text = string.Join("  |  ", parts);
        }

        private void SetMessage(string message)
        {
            messageLabel.Text = message;
        }
    }
}
