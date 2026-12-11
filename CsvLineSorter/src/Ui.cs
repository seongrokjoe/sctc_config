using System;
using System.Drawing;
using System.Windows.Forms;

namespace CsvLineSorter
{
    /// <summary>Small helpers shared by the Sort and Diff pages.</summary>
    internal static class Ui
    {
        public const string AppTitle = "CSV Line Sorter";

        public static FlowLayoutPanel CreateBar()
        {
            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Top;
            bar.AutoSize = true;
            bar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            bar.WrapContents = true;
            return bar;
        }

        /// <summary>Adds a control that is shorter than the buttons, centered vertically in the row.</summary>
        public static void AddInline(FlowLayoutPanel bar, Control control, int leftMargin)
        {
            if (!(control is TextBox))
            {
                control.AutoSize = true;
            }

            control.Anchor = AnchorStyles.Left;
            control.Margin = new Padding(leftMargin, 3, 3, 3);
            bar.Controls.Add(control);
        }

        public static Label CreateLabel(string text)
        {
            Label label = new Label();
            label.Text = text;
            label.UseMnemonic = false;
            return label;
        }

        public static Button CreateButton(string text, EventHandler onClick)
        {
            Button button = new Button();
            button.Text = text;
            button.AutoSize = true;
            button.Padding = new Padding(6, 2, 6, 2);
            button.Click += onClick;
            return button;
        }

        /// <summary>The bold main button of a page, such as [정렬] or [Diff].</summary>
        public static Button CreateActionButton(string text, Font boldFont, EventHandler onClick)
        {
            Button button = CreateButton(text, onClick);
            button.Margin = new Padding(12, 3, 3, 3);
            button.MinimumSize = new Size(80, 0);
            button.Font = boldFont;
            return button;
        }

        public static void ShowWarning(IWin32Window owner, string message)
        {
            MessageBox.Show(owner, message, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>Every control is its own drop target, so each one in the tree gets the handlers.</summary>
        public static void EnableFileDrop(Control control, DragEventHandler onDrop)
        {
            control.AllowDrop = true;
            control.DragEnter += OnFileDragOver;
            control.DragOver += OnFileDragOver;
            control.DragDrop += onDrop;
            foreach (Control child in control.Controls)
            {
                EnableFileDrop(child, onDrop);
            }
        }

        public static string[] DroppedPaths(DragEventArgs e)
        {
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            return paths ?? new string[0];
        }

        private static void OnFileDragOver(object sender, DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }
    }
}
