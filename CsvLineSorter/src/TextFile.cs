using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CsvLineSorter
{
    /// <summary>
    /// A text file split into lines, with the encoding and line ending needed to write it back the same way.
    /// </summary>
    internal sealed class TextFile
    {
        private TextFile(Encoding encoding, string lineEnding, bool endsWithLineBreak, List<string> lines)
        {
            Encoding = encoding;
            LineEnding = lineEnding;
            EndsWithLineBreak = endsWithLineBreak;
            Lines = lines;
        }

        public Encoding Encoding { get; private set; }

        /// <summary>The first line terminator found in the file ("\r\n", "\n" or "\r"); "\r\n" when there is none.</summary>
        public string LineEnding { get; private set; }

        public bool EndsWithLineBreak { get; private set; }

        public List<string> Lines { get; private set; }

        public static TextFile Read(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            int bomLength;
            Encoding encoding = DetectEncoding(bytes, out bomLength);
            string text = encoding.GetString(bytes, bomLength, bytes.Length - bomLength);

            bool endsWithLineBreak = text.Length > 0
                && (text[text.Length - 1] == '\n' || text[text.Length - 1] == '\r');

            return new TextFile(encoding, DetectLineEnding(text), endsWithLineBreak, SplitLines(text));
        }

        /// <summary>Writes the text with the given encoding, turning every line break into the given line ending.</summary>
        public static void Write(string path, string text, Encoding encoding, string lineEnding)
        {
            File.WriteAllText(path, NormalizeLineEndings(text, lineEnding), encoding);
        }

        public static string NormalizeLineEndings(string text, string lineEnding)
        {
            string unified = text.Replace("\r\n", "\n").Replace('\r', '\n');
            return lineEnding == "\n" ? unified : unified.Replace("\n", lineEnding);
        }

        /// <summary>Splits on "\r\n", "\r" and "\n". A line break at the very end does not start another line.</summary>
        public static List<string> SplitLines(string text)
        {
            List<string> lines = new List<string>();
            int start = 0;
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (c != '\r' && c != '\n')
                {
                    i++;
                    continue;
                }

                lines.Add(text.Substring(start, i - start));
                i += (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') ? 2 : 1;
                start = i;
            }

            if (start < text.Length)
            {
                lines.Add(text.Substring(start));
            }

            return lines;
        }

        public static string DescribeEncoding(Encoding encoding)
        {
            if (encoding is UTF8Encoding)
            {
                return encoding.GetPreamble().Length > 0 ? "UTF-8 (BOM)" : "UTF-8";
            }

            if (encoding is UnicodeEncoding)
            {
                return encoding.CodePage == 1201 ? "UTF-16 BE" : "UTF-16 LE";
            }

            return "ANSI (CP" + encoding.CodePage + ")";
        }

        public static string DescribeLineEnding(string lineEnding)
        {
            if (lineEnding == "\n")
            {
                return "LF";
            }

            return lineEnding == "\r" ? "CR" : "CRLF";
        }

        private static Encoding DetectEncoding(byte[] bytes, out int bomLength)
        {
            if (StartsWith(bytes, 0xEF, 0xBB, 0xBF))
            {
                bomLength = 3;
                return new UTF8Encoding(true);
            }

            if (StartsWith(bytes, 0xFF, 0xFE))
            {
                bomLength = 2;
                return new UnicodeEncoding(false, true);
            }

            if (StartsWith(bytes, 0xFE, 0xFF))
            {
                bomLength = 2;
                return new UnicodeEncoding(true, true);
            }

            bomLength = 0;
            try
            {
                new UTF8Encoding(false, true).GetString(bytes);
                return new UTF8Encoding(false);
            }
            catch (DecoderFallbackException)
            {
                // Not valid UTF-8: use this PC's ANSI code page (CP949 on Korean Windows, which Excel uses for CSV).
                return Encoding.Default;
            }
        }

        private static bool StartsWith(byte[] bytes, params byte[] prefix)
        {
            if (bytes.Length < prefix.Length)
            {
                return false;
            }

            for (int i = 0; i < prefix.Length; i++)
            {
                if (bytes[i] != prefix[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static string DetectLineEnding(string text)
        {
            int index = text.IndexOfAny(new[] { '\r', '\n' });
            if (index < 0)
            {
                return "\r\n";
            }

            if (text[index] == '\n')
            {
                return "\n";
            }

            return index + 1 < text.Length && text[index + 1] == '\n' ? "\r\n" : "\r";
        }
    }
}
