using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace CsvLineSorter
{
    /// <summary>The window: a Sort tab and a Diff tab that work independently, and a shared status bar.</summary>
    [DesignerCategory("Code")]
    internal sealed class MainForm : Form
    {
        private const string SortHint = "정렬: 파일을 추가하거나 탐색기에서 끌어다 놓고 [정렬]을 누르세요.";
        private const string DiffHint = "Diff: 왼쪽(1번)과 오른쪽(2번)에 파일을 넣고 [Diff]를 누르세요.";

        private readonly Font boldFont;
        private readonly TabControl modeTabs = new TabControl();
        private readonly SortPage sortPage;
        private readonly DiffPage diffPage;
        private readonly ToolStripStatusLabel messageLabel = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel infoLabel = new ToolStripStatusLabel();

        public MainForm()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Malgun Gothic", 9F);
            boldFont = new Font(Font, FontStyle.Bold);
            Text = Ui.AppTitle;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1100, 720);
            MinimumSize = new Size(760, 480);

            sortPage = new SortPage(boldFont, SetMessage);
            diffPage = new DiffPage(boldFont, SetMessage);
            sortPage.InfoChanged += delegate { ShowInfo(); };
            diffPage.InfoChanged += delegate { ShowInfo(); };

            modeTabs.Dock = DockStyle.Fill;
            modeTabs.Padding = new Point(20, 5);
            modeTabs.TabPages.Add(CreateModeTab("정렬", sortPage));
            modeTabs.TabPages.Add(CreateModeTab("Diff (두 파일 비교)", diffPage));
            modeTabs.SelectedIndexChanged += delegate
            {
                ShowInfo();
                SetMessage(IsSortMode ? SortHint : DiffHint);
            };

            StatusStrip statusStrip = new StatusStrip();
            messageLabel.Spring = true;
            messageLabel.TextAlign = ContentAlignment.MiddleLeft;
            messageLabel.Text = SortHint;
            statusStrip.Items.Add(messageLabel);
            statusStrip.Items.Add(infoLabel);

            Controls.Add(modeTabs);
            Controls.Add(statusStrip);
            ResumeLayout(false);
            PerformLayout();
        }

        private bool IsSortMode
        {
            get { return modeTabs.SelectedIndex == 0; }
        }

        /// <summary>Files given on the command line (or dropped on the exe icon) go to the Sort tab.</summary>
        public void AddFiles(IEnumerable<string> paths)
        {
            sortPage.AddFiles(paths);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.S))
            {
                if (IsSortMode)
                {
                    sortPage.SaveCurrentTab();
                }
                else
                {
                    SetMessage("Diff 결과는 저장하지 않습니다.");
                }

                return true;
            }

            // In the Sort tab Ctrl+Tab moves between result tabs instead of only moving the focus.
            if (IsSortMode && (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.Shift | Keys.Tab))
                && sortPage.SelectNextTab((keyData & Keys.Shift) == Keys.Shift))
            {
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
            int modified = sortPage.ModifiedCount;
            if (modified > 0 && !sortPage.ConfirmDiscard(modified))
            {
                e.Cancel = true;
            }

            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                boldFont.Dispose();
            }
        }

        private static TabPage CreateModeTab(string title, Control page)
        {
            TabPage tab = new TabPage(title);
            tab.UseVisualStyleBackColor = false;
            tab.BackColor = SystemColors.Control;
            tab.Controls.Add(page);
            return tab;
        }

        private void ShowInfo()
        {
            infoLabel.Text = IsSortMode ? sortPage.Info : diffPage.Info;
        }

        private void SetMessage(string message)
        {
            messageLabel.Text = message;
        }
    }
}
