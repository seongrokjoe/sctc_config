using System.IO;
using System.Text;
using System.Windows.Forms;

namespace CsvLineSorter
{
    /// <summary>One result tab: the editor and what is needed to save it like the source file.</summary>
    internal sealed class SortedDocument
    {
        public SortedDocument(string sourcePath, TextBox editor)
        {
            SourcePath = sourcePath;
            Editor = editor;
        }

        public string SourcePath { get; private set; }

        public TextBox Editor { get; private set; }

        public Encoding Encoding { get; private set; }

        public string LineEnding { get; private set; }

        public bool Descending { get; private set; }

        public SortResult Result { get; private set; }

        /// <summary>For example Alarm.csv becomes Alarm_sorted_asc.csv.</summary>
        public string DefaultSaveName
        {
            get
            {
                return Path.GetFileNameWithoutExtension(SourcePath)
                    + (Descending ? "_sorted_desc" : "_sorted_asc")
                    + Path.GetExtension(SourcePath);
            }
        }

        public void Show(TextFile file, SortResult result, bool descending)
        {
            Encoding = file.Encoding;
            LineEnding = file.LineEnding;
            Descending = descending;
            Result = result;

            // The TextBox needs CRLF. Saving converts back to the source file's line ending.
            string text = string.Join("\r\n", result.Lines);
            if (file.EndsWithLineBreak && result.Lines.Count > 0)
            {
                text += "\r\n";
            }

            Editor.Text = text;
            Editor.Modified = false;
            Editor.Select(0, 0);
            Editor.ScrollToCaret();
        }
    }
}
