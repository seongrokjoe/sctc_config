using System;
using System.Collections.Generic;
using System.Linq;

namespace CsvLineSorter
{
    internal sealed class SortResult
    {
        public SortResult(List<string> lines, int commentCount, bool headerKept, int dataCount, int blankCount)
        {
            Lines = lines;
            CommentCount = commentCount;
            HeaderKept = headerKept;
            DataCount = dataCount;
            BlankCount = blankCount;
        }

        public List<string> Lines { get; private set; }

        public int CommentCount { get; private set; }

        public bool HeaderKept { get; private set; }

        public int DataCount { get; private set; }

        /// <summary>Blank lines that were dropped from the result.</summary>
        public int BlankCount { get; private set; }
    }

    internal static class LineSorter
    {
        /// <summary>
        /// Result order: '#' comment lines in their original order, then the header line (when kept),
        /// then the other lines sorted with <see cref="NaturalStringComparer"/>. Blank lines are dropped.
        /// </summary>
        public static SortResult Sort(IList<string> lines, bool descending, bool keepHeader)
        {
            List<string> comments = new List<string>();
            List<string> data = new List<string>();
            string header = null;
            int blankCount = 0;

            foreach (string line in lines)
            {
                if (line.Trim().Length == 0)
                {
                    blankCount++;
                }
                else if (IsComment(line))
                {
                    comments.Add(line);
                }
                else if (keepHeader && header == null)
                {
                    header = line;
                }
                else
                {
                    data.Add(line);
                }
            }

            // OrderBy is stable, so lines that compare equal keep their original order.
            IEnumerable<string> ordered = descending
                ? data.OrderByDescending(line => line, NaturalStringComparer.Instance)
                : data.OrderBy(line => line, NaturalStringComparer.Instance);

            List<string> result = new List<string>(comments);
            if (header != null)
            {
                result.Add(header);
            }

            result.AddRange(ordered);
            return new SortResult(result, comments.Count, header != null, data.Count, blankCount);
        }

        public static bool IsComment(string line)
        {
            return line.TrimStart().StartsWith("#", StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Compares runs of digits by numeric value ("2" before "10") and other characters one by one, ignoring case.
    /// Strings that are still equal ("01" and "1", "a" and "A") are ordered ordinally so the result is fixed.
    /// </summary>
    internal sealed class NaturalStringComparer : IComparer<string>
    {
        public static readonly NaturalStringComparer Instance = new NaturalStringComparer();

        private NaturalStringComparer()
        {
        }

        public int Compare(string x, string y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x == null)
            {
                return -1;
            }

            if (y == null)
            {
                return 1;
            }

            int i = 0;
            int j = 0;
            while (i < x.Length && j < y.Length)
            {
                if (IsDigit(x[i]) && IsDigit(y[j]))
                {
                    int runStartX = i;
                    int runStartY = j;
                    while (i < x.Length && IsDigit(x[i]))
                    {
                        i++;
                    }

                    while (j < y.Length && IsDigit(y[j]))
                    {
                        j++;
                    }

                    int byNumber = CompareDigitRuns(x, runStartX, i, y, runStartY, j);
                    if (byNumber != 0)
                    {
                        return byNumber;
                    }
                }
                else
                {
                    int byChar = char.ToUpperInvariant(x[i]).CompareTo(char.ToUpperInvariant(y[j]));
                    if (byChar != 0)
                    {
                        return byChar;
                    }

                    i++;
                    j++;
                }
            }

            // The string that ran out first is a prefix of the other and comes first.
            int byRest = (x.Length - i).CompareTo(y.Length - j);
            if (byRest != 0)
            {
                return byRest;
            }

            return string.CompareOrdinal(x, y);
        }

        private static int CompareDigitRuns(string x, int startX, int endX, string y, int startY, int endY)
        {
            // Without leading zeros the longer run is the larger number, so runs of any length compare correctly.
            while (startX < endX - 1 && x[startX] == '0')
            {
                startX++;
            }

            while (startY < endY - 1 && y[startY] == '0')
            {
                startY++;
            }

            int byLength = (endX - startX).CompareTo(endY - startY);
            if (byLength != 0)
            {
                return byLength;
            }

            for (int k = 0; k < endX - startX; k++)
            {
                int byDigit = x[startX + k].CompareTo(y[startY + k]);
                if (byDigit != 0)
                {
                    return byDigit;
                }
            }

            return 0;
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }
    }
}
