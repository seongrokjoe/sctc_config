using System;
using System.ComponentModel;
using System.Windows.Forms;

namespace CsvLineSorter
{
    /// <summary>
    /// A Diff grid whose Ctrl+C is handled by its page, so the copy is comma-separated text in the file's own
    /// format instead of the tab-separated text DataGridView copies by itself.
    /// </summary>
    [DesignerCategory("Code")]
    internal sealed class DiffGrid : DataGridView
    {
        public DiffGrid()
        {
            DoubleBuffered = true;
            ClipboardCopyMode = DataGridViewClipboardCopyMode.Disable;
        }

        /// <summary>Raised for Ctrl+C and Ctrl+Insert (false) and for Ctrl+Shift+C (true: whole rows).</summary>
        public event Action<bool> CopyRequested;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool cells = keyData == (Keys.Control | Keys.C) || keyData == (Keys.Control | Keys.Insert);
            bool wholeRows = keyData == (Keys.Control | Keys.Shift | Keys.C);
            Action<bool> handler = CopyRequested;
            if ((cells || wholeRows) && handler != null)
            {
                handler(wholeRows);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
