using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CsvLineSorter
{
    /// <summary>The Sort tab: a file list, sort options and one editor tab per sorted file.</summary>
    [DesignerCategory("Code")]
    internal sealed class SortPage : Panel
    {
        private readonly Action<string> showMessage;
        private readonly Font boldFont;
        private readonly Font editorFont = new Font("Consolas", 10F);
        private readonly ListBox fileList = new ListBox();
        private readonly RadioButton ascendingRadio = new RadioButton();
        private readonly RadioButton descendingRadio = new RadioButton();
        private readonly CheckBox keepHeaderCheck = new CheckBox();
        private readonly TabControl tabs = new TabControl();

        public SortPage(Font boldFont, Action<string> showMessage)
        {
            this.boldFont = boldFont;
            this.showMessage = showMessage;
            Info = string.Empty;
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Control;
            Padding = new Padding(8, 6, 8, 4);

            // Docked controls are laid out from the last added to the first.
            Controls.Add(CreateTabs());
            Controls.Add(CreateOutputBar());
            Controls.Add(CreateOptionsBar());
            Controls.Add(CreateFileGroup());
            Controls.Add(CreateFileBar());
            Ui.EnableFileDrop(this, OnFileDrop);
        }

        public event EventHandler InfoChanged;

        /// <summary>Details of the selected result tab, for the status bar.</summary>
        public string Info { get; private set; }

        public int ModifiedCount
        {
            get { return tabs.TabPages.Cast<TabPage>().Count(IsModified); }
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
                if (fileList.Items.Cast<string>().Any(item => SamePath(item, fullPath)))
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

            showMessage(message + " 정렬 방향을 고르고 [정렬]을 누르세요.");
        }

        /// <summary>Moves to the next or previous result tab; false when there is nothing to move to.</summary>
        public bool SelectNextTab(bool backward)
        {
            if (tabs.TabCount < 2)
            {
                return false;
            }

            int step = backward ? tabs.TabCount - 1 : 1;
            tabs.SelectedIndex = (tabs.SelectedIndex + step) % tabs.TabCount;
            return true;
        }

        public void SaveCurrentTab()
        {
            SortedDocument document = tabs.SelectedTab == null ? null : GetDocument(tabs.SelectedTab);
            if (document == null)
            {
                showMessage("저장할 탭이 없습니다. 먼저 [정렬]을 누르세요.");
                return;
            }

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
                showMessage("저장했습니다: " + dialog.FileName);
            }
        }

        /// <summary>Asks before edited, unsaved tabs are thrown away; true to go on.</summary>
        public bool ConfirmDiscard(int modifiedCount)
        {
            DialogResult answer = MessageBox.Show(this,
                "직접 수정하고 저장하지 않은 정렬 탭이 " + modifiedCount + "개 있습니다.\n수정 내용을 버리고 계속할까요?",
                Ui.AppTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            return answer == DialogResult.Yes;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                editorFont.Dispose();
            }
        }

        private Control CreateFileBar()
        {
            FlowLayoutPanel bar = Ui.CreateBar();
            bar.Controls.Add(Ui.CreateButton("파일 추가...", delegate { BrowseFiles(); }));
            bar.Controls.Add(Ui.CreateButton("선택 제거", delegate { RemoveSelectedFiles(); }));
            bar.Controls.Add(Ui.CreateButton("모두 제거", delegate { RemoveAllFiles(); }));
            return bar;
        }

        private Control CreateFileGroup()
        {
            GroupBox group = new GroupBox();
            group.Text = "정렬할 파일 (탐색기에서 여러 파일을 끌어다 놓을 수 있습니다. Delete 키로 선택 제거)";
            group.Dock = DockStyle.Top;
            group.Height = 130;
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

        private Control CreateOptionsBar()
        {
            FlowLayoutPanel bar = Ui.CreateBar();
            bar.Padding = new Padding(0, 4, 0, 0);
            ascendingRadio.Text = "오름차순";
            ascendingRadio.Checked = true;
            descendingRadio.Text = "내림차순";
            keepHeaderCheck.Text = "첫 행을 헤더로 고정 (주석 제외)";
            keepHeaderCheck.Checked = true;
            Ui.AddInline(bar, ascendingRadio, 3);
            Ui.AddInline(bar, descendingRadio, 8);
            Ui.AddInline(bar, keepHeaderCheck, 20);
            bar.Controls.Add(Ui.CreateActionButton("정렬", boldFont, delegate { SortFiles(); }));
            return bar;
        }

        private Control CreateOutputBar()
        {
            FlowLayoutPanel bar = Ui.CreateBar();
            bar.Padding = new Padding(0, 4, 0, 2);
            bar.Controls.Add(Ui.CreateButton("저장... (Ctrl+S)", delegate { SaveCurrentTab(); }));
            bar.Controls.Add(Ui.CreateButton("탭 닫기", delegate { CloseCurrentTab(); }));
            return bar;
        }

        private Control CreateTabs()
        {
            tabs.Dock = DockStyle.Fill;
            tabs.ShowToolTips = true;
            tabs.SelectedIndexChanged += delegate { UpdateInfo(); };
            return tabs;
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

        private void OnFileDrop(object sender, DragEventArgs e)
        {
            AddFiles(Ui.DroppedPaths(e));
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
                showMessage("목록에서 파일 " + selected.Count + "개를 제거했습니다. 열린 탭은 그대로 둡니다.");
            }
        }

        private void RemoveAllFiles()
        {
            fileList.Items.Clear();
            showMessage("파일 목록을 비웠습니다. 열린 탭은 그대로 둡니다.");
        }

        private void SortFiles()
        {
            if (fileList.Items.Count == 0)
            {
                showMessage("정렬할 파일을 먼저 추가하세요.");
                return;
            }

            bool descending = descendingRadio.Checked;
            bool keepHeader = keepHeaderCheck.Checked;
            List<string> paths = fileList.Items.Cast<string>().ToList();

            int modified = paths.Select(path => FindTab(path)).Count(page => page != null && IsModified(page));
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

            UpdateInfo();
            int sortedCount = paths.Count - errors.Count;
            showMessage("파일 " + sortedCount + "개를 " + (descending ? "내림차순" : "오름차순")
                + "으로 정렬했습니다. 아직 저장되지 않았습니다. 저장하려면 탭을 고르고 [저장...]을 누르세요.");

            if (errors.Count > 0)
            {
                Ui.ShowWarning(this, "다음 파일을 읽지 못했습니다.\n\n" + string.Join("\n", errors));
            }
        }

        private TabPage AddTab(string path)
        {
            TextBox editor = CreateEditor();
            TabPage page = new TabPage(Path.GetFileName(path));
            page.ToolTipText = path;
            page.Tag = new SortedDocument(path, editor);
            page.Controls.Add(editor);
            Ui.EnableFileDrop(page, OnFileDrop);
            tabs.TabPages.Add(page);
            return page;
        }

        private TabPage FindTab(string path)
        {
            return tabs.TabPages.Cast<TabPage>().FirstOrDefault(page => SamePath(GetDocument(page).SourcePath, path));
        }

        private static SortedDocument GetDocument(TabPage page)
        {
            return (SortedDocument)page.Tag;
        }

        private static bool IsModified(TabPage page)
        {
            return GetDocument(page).Editor.Modified;
        }

        private static bool SamePath(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private void ShowSaveError(Exception ex)
        {
            MessageBox.Show(this, "저장하지 못했습니다.\n\n" + ex.Message, Ui.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void CloseCurrentTab()
        {
            TabPage page = tabs.SelectedTab;
            if (page == null)
            {
                return;
            }

            if (IsModified(page) && !ConfirmDiscard(1))
            {
                return;
            }

            tabs.TabPages.Remove(page);
            page.Dispose();
            UpdateInfo();
        }

        private void UpdateInfo()
        {
            // A new tab is selected as soon as it is added, before its result is shown.
            SortedDocument document = tabs.SelectedTab == null ? null : GetDocument(tabs.SelectedTab);
            if (document == null || document.Result == null)
            {
                SetInfo(string.Empty);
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
            SetInfo(string.Join("  |  ", parts));
        }

        private void SetInfo(string info)
        {
            Info = info;
            EventHandler handler = InfoChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }
}
