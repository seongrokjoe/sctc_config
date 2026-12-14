using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CsvLineSorter
{
    internal enum DiffRowKind
    {
        Section,
        Same,
        Changed,
        Only1,
        Only2,
    }

    /// <summary>
    /// One aligned row of a side-by-side Diff: a section title, or the row of file 1 (left) and of file 2 (right).
    /// A side that has no row here has null values and line 0.
    /// </summary>
    internal sealed class DiffRow
    {
        public DiffRow(DiffRowKind kind, string title, CsvRecord record1, CsvRecord record2, bool[] differs)
        {
            Kind = kind;
            Title = title;
            if (record1 != null)
            {
                Line1 = record1.LineNumber;
                Values1 = record1.Fields;
                Raw1 = record1.RawFields;
            }

            if (record2 != null)
            {
                Line2 = record2.LineNumber;
                Values2 = record2.Fields;
                Raw2 = record2.RawFields;
            }

            Differs = differs;
        }

        public DiffRowKind Kind { get; private set; }

        /// <summary>Title of a section row; null for other rows.</summary>
        public string Title { get; private set; }

        public int Line1 { get; private set; }

        public string[] Values1 { get; private set; }

        public int Line2 { get; private set; }

        public string[] Values2 { get; private set; }

        /// <summary>The fields of file 1 exactly as written in the file, quotes included.</summary>
        public string[] Raw1 { get; private set; }

        public string[] Raw2 { get; private set; }

        /// <summary>Per column, true when the two files differ there; null when nothing differs.</summary>
        public bool[] Differs { get; private set; }

        /// <summary>The values of file 1 or 2, or null when that file has no row here.</summary>
        public string[] ValuesOf(int side)
        {
            return side == 1 ? Values1 : Values2;
        }

        /// <summary>The fields of file 1 or 2 as written in the file, or null when that file has no row here.</summary>
        public string[] RawOf(int side)
        {
            return side == 1 ? Raw1 : Raw2;
        }

        public int LineOf(int side)
        {
            return side == 1 ? Line1 : Line2;
        }
    }

    /// <summary>One block of the Diff: its title row and its rows, in no particular order.</summary>
    internal sealed class DiffSection
    {
        public DiffSection(string title, IEnumerable<DiffRow> rows)
        {
            Title = new DiffRow(DiffRowKind.Section, title, null, null, null);
            Rows = rows.ToList();
        }

        public DiffRow Title { get; private set; }

        public List<DiffRow> Rows { get; private set; }
    }

    internal sealed class DiffResult
    {
        public DiffResult()
        {
            Rows = new List<DiffRow>();
            Sections = new List<DiffSection>();
        }

        /// <summary>Every section title followed by its rows, in the order they are shown.</summary>
        public List<DiffRow> Rows { get; private set; }

        /// <summary>Rows in both files, rows only in file 1, rows only in file 2.</summary>
        public List<DiffSection> Sections { get; private set; }

        /// <summary>Header fields of each file, or null when the files are compared without a header.</summary>
        public string[] Header1 { get; set; }

        public string[] Header2 { get; set; }

        public int ColumnCount { get; set; }

        public int SameCount { get; set; }

        public int ChangedCount { get; set; }

        public int Only1Count { get; set; }

        public int Only2Count { get; set; }

        /// <summary>Rows whose key already appeared earlier in the same file.</summary>
        public int Duplicate1Count { get; set; }

        public int Duplicate2Count { get; set; }
    }

    internal static class CsvDiff
    {
        private const string KeySeparator = "\u001F";

        /// <summary>Parses "1" or "1,3" (1-based, spaces and empty parts ignored) into 0-based column indexes.</summary>
        public static bool TryParseKeyColumns(string text, out int[] columns)
        {
            List<int> list = new List<int>();
            foreach (string part in (text ?? string.Empty).Split(','))
            {
                string trimmed = part.Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                int number;
                if (!int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out number) || number < 1)
                {
                    columns = null;
                    return false;
                }

                if (!list.Contains(number - 1))
                {
                    list.Add(number - 1);
                }
            }

            columns = list.ToArray();
            return columns.Length > 0;
        }

        public static string FormatKeyColumns(int[] columns)
        {
            return string.Join(",", columns.Select(column => (column + 1).ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// Pairs the rows of both files whose key columns hold the same values, wherever the rows are.
        /// Comment and blank lines are skipped. Rows with a repeated key are paired in the order they appear.
        /// Result: paired rows, then rows only in file 1, then rows only in file 2, each sorted by the first column.
        /// </summary>
        public static DiffResult Compare(IList<string> lines1, IList<string> lines2, int[] keyColumns, bool hasHeader)
        {
            DiffResult result = new DiffResult();
            string[] header1;
            string[] header2;
            List<CsvRecord> records1 = ReadRecords(lines1, keyColumns, hasHeader, out header1);
            List<CsvRecord> records2 = ReadRecords(lines2, keyColumns, hasHeader, out header2);
            result.Header1 = header1;
            result.Header2 = header2;
            result.ColumnCount = Math.Max(CountColumns(records1, header1), CountColumns(records2, header2));

            Dictionary<string, Queue<CsvRecord>> waiting = new Dictionary<string, Queue<CsvRecord>>(StringComparer.Ordinal);
            foreach (CsvRecord record in records2)
            {
                Queue<CsvRecord> queue;
                if (waiting.TryGetValue(record.Key, out queue))
                {
                    result.Duplicate2Count++;
                }
                else
                {
                    queue = new Queue<CsvRecord>();
                    waiting.Add(record.Key, queue);
                }

                queue.Enqueue(record);
            }

            HashSet<string> seenKeys = new HashSet<string>(StringComparer.Ordinal);
            List<KeyValuePair<CsvRecord, CsvRecord>> pairs = new List<KeyValuePair<CsvRecord, CsvRecord>>();
            List<CsvRecord> only1 = new List<CsvRecord>();
            foreach (CsvRecord record in records1)
            {
                if (!seenKeys.Add(record.Key))
                {
                    result.Duplicate1Count++;
                }

                Queue<CsvRecord> queue;
                if (waiting.TryGetValue(record.Key, out queue) && queue.Count > 0)
                {
                    pairs.Add(new KeyValuePair<CsvRecord, CsvRecord>(record, queue.Dequeue()));
                }
                else
                {
                    only1.Add(record);
                }
            }

            List<CsvRecord> only2 = waiting.Values.SelectMany(queue => queue).ToList();

            List<DiffRow> pairRows = new List<DiffRow>();
            foreach (KeyValuePair<CsvRecord, CsvRecord> pair in pairs)
            {
                AddPair(result, pairRows, pair.Key, pair.Value);
            }

            result.Only1Count = only1.Count;
            result.Only2Count = only2.Count;

            result.Sections.Add(new DiffSection("양쪽 파일에 모두 있는 행 " + pairs.Count + "개 (같음 " + result.SameCount
                + ", 다름 " + result.ChangedCount + ")", pairRows));
            result.Sections.Add(new DiffSection("1번 파일에만 있는 행 " + only1.Count + "개",
                only1.Select(r => new DiffRow(DiffRowKind.Only1, null, r, null, null))));
            result.Sections.Add(new DiffSection("2번 파일에만 있는 행 " + only2.Count + "개",
                only2.Select(r => new DiffRow(DiffRowKind.Only2, null, null, r, null))));
            SortRows(result, 1, 0, false);
            return result;
        }

        /// <summary>
        /// Rebuilds <see cref="DiffResult.Rows"/>: every section stays in its place and only the rows inside it are
        /// ordered, by one column of file 1 or 2 (numbers by size, as in the Sort tab). A row the chosen file does not
        /// have is ordered by the other file's value. Equal values keep the order of their line numbers.
        /// </summary>
        public static void SortRows(DiffResult result, int side, int column, bool descending)
        {
            int other = side == 1 ? 2 : 1;
            Func<DiffRow, string> value = row => FieldAt(row.ValuesOf(side) ?? row.ValuesOf(other), column);
            Func<DiffRow, int> line = row => row.ValuesOf(side) != null ? row.LineOf(side) : row.LineOf(other);

            result.Rows.Clear();
            foreach (DiffSection section in result.Sections)
            {
                IOrderedEnumerable<DiffRow> ordered = descending
                    ? section.Rows.OrderByDescending(value, NaturalStringComparer.Instance)
                    : section.Rows.OrderBy(value, NaturalStringComparer.Instance);
                result.Rows.Add(section.Title);
                result.Rows.AddRange(ordered.ThenBy(line));
            }
        }

        private static void AddPair(DiffResult result, List<DiffRow> rows, CsvRecord record1, CsvRecord record2)
        {
            bool[] differs = new bool[result.ColumnCount];
            bool anyDifference = false;
            for (int column = 0; column < differs.Length; column++)
            {
                differs[column] = !string.Equals(
                    FieldAt(record1.Fields, column), FieldAt(record2.Fields, column), StringComparison.Ordinal);
                anyDifference |= differs[column];
            }

            if (anyDifference)
            {
                result.ChangedCount++;
            }
            else
            {
                result.SameCount++;
            }

            rows.Add(new DiffRow(anyDifference ? DiffRowKind.Changed : DiffRowKind.Same, null,
                record1, record2, anyDifference ? differs : null));
        }

        private static List<CsvRecord> ReadRecords(IList<string> lines, int[] keyColumns, bool hasHeader, out string[] header)
        {
            header = null;
            List<CsvRecord> records = new List<CsvRecord>();
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                if (line.Trim().Length == 0 || LineSorter.IsComment(line))
                {
                    continue;
                }

                string[] rawFields;
                string[] fields = CsvFields.Split(line, out rawFields);
                if (hasHeader && header == null)
                {
                    header = fields;
                    continue;
                }

                string[] keyParts = keyColumns.Select(column => FieldAt(fields, column)).ToArray();
                records.Add(new CsvRecord(i + 1, fields, rawFields, string.Join(KeySeparator, keyParts)));
            }

            return records;
        }

        private static int CountColumns(List<CsvRecord> records, string[] header)
        {
            int count = header == null ? 0 : header.Length;
            foreach (CsvRecord record in records)
            {
                count = Math.Max(count, record.Fields.Length);
            }

            return count;
        }

        private static string FieldAt(string[] fields, int column)
        {
            return column < fields.Length ? fields[column] : string.Empty;
        }
    }

    /// <summary>Turns a selection in one side of the Diff into text in that file's own comma-separated format.</summary>
    internal static class DiffCopy
    {
        /// <summary>
        /// Builds one line per selected row of file 1 or 2, in row order. Each line joins the selected fields
        /// exactly as written in the file (quotes included), so a whole row gives the original line back.
        /// Section titles and rows the file does not have are left out.
        /// </summary>
        /// <param name="selection">Selected column indexes per row index; null means the whole row.</param>
        /// <param name="wholeRows">Copy the whole line of every row that has a selected cell.</param>
        public static string BuildText(IList<DiffRow> rows, int side, SortedDictionary<int, SortedSet<int>> selection,
            bool wholeRows, out int copiedRows)
        {
            List<string> lines = new List<string>();
            bool allWhole = true;
            foreach (KeyValuePair<int, SortedSet<int>> entry in selection)
            {
                string[] raw = entry.Key >= 0 && entry.Key < rows.Count ? rows[entry.Key].RawOf(side) : null;
                if (raw == null)
                {
                    continue;
                }

                SortedSet<int> columns = entry.Value;
                if (wholeRows || columns == null || Enumerable.Range(0, raw.Length).All(column => columns.Contains(column)))
                {
                    lines.Add(string.Join(",", raw));
                    continue;
                }

                string[] parts = columns.Where(column => column < raw.Length).Select(column => raw[column]).ToArray();
                if (parts.Length > 0)
                {
                    lines.Add(string.Join(",", parts));
                    allWhole = false;
                }
            }

            copiedRows = lines.Count;
            if (lines.Count == 0)
            {
                return string.Empty;
            }

            // Whole lines end with a line break, like lines copied in a text editor; a few cells do not.
            return string.Join("\r\n", lines) + (allWhole ? "\r\n" : string.Empty);
        }
    }

    /// <summary>One data line of a CSV file.</summary>
    internal sealed class CsvRecord
    {
        public CsvRecord(int lineNumber, string[] fields, string[] rawFields, string key)
        {
            LineNumber = lineNumber;
            Fields = fields;
            RawFields = rawFields;
            Key = key;
        }

        /// <summary>1-based line number in the file.</summary>
        public int LineNumber { get; private set; }

        /// <summary>Field values, without the quotes around quoted fields.</summary>
        public string[] Fields { get; private set; }

        /// <summary>Fields exactly as written; joined with commas they give the original line back.</summary>
        public string[] RawFields { get; private set; }

        public string Key { get; private set; }
    }

    internal static class CsvFields
    {
        public static string[] Split(string line)
        {
            string[] rawFields;
            return Split(line, out rawFields);
        }

        /// <summary>
        /// Splits one line on commas. A field that starts with a double quote may contain commas,
        /// and "" inside it stands for one quote. The returned values leave those quotes out;
        /// rawFields keeps each field exactly as written, so joining them with commas gives the line back.
        /// </summary>
        public static string[] Split(string line, out string[] rawFields)
        {
            List<string> fields = new List<string>();
            List<string> raw = new List<string>();
            StringBuilder field = new StringBuilder();
            int fieldStart = 0;
            bool atFieldStart = true;
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c != '"')
                    {
                        field.Append(c);
                    }
                    else if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else if (c == ',')
                {
                    fields.Add(field.ToString());
                    raw.Add(line.Substring(fieldStart, i - fieldStart));
                    field.Clear();
                    fieldStart = i + 1;
                    atFieldStart = true;
                    continue;
                }
                else if (c == '"' && atFieldStart)
                {
                    quoted = true;
                }
                else
                {
                    field.Append(c);
                }

                atFieldStart = false;
            }

            fields.Add(field.ToString());
            raw.Add(line.Substring(fieldStart));
            rawFields = raw.ToArray();
            return fields.ToArray();
        }
    }
}
