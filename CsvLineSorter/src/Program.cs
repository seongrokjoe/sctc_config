using System;
using System.Windows.Forms;

namespace CsvLineSorter
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            MainForm form = new MainForm();

            // Files dropped on the exe icon arrive as arguments.
            form.AddFiles(args);
            Application.Run(form);
        }
    }
}
