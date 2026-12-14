using System;
using System.Collections.Generic;

namespace CsvLineSorter
{
    /// <summary>A cell of file 1 or 2 that holds the searched text.</summary>
    internal sealed class DiffMatch
    {
        public DiffMatch(int rowIndex, int column, DiffRow row)
        {
            RowIndex = rowIndex;
            Column = column;
            Row = row;
        }

        /// <summary>Index in the rows shown when the search ran.</summary>
        public int RowIndex { get; private set; }

        public int Column { get; private set; }

        public DiffRow Row { get; private set; }
    }

    /// <summary>
    /// Finds text in the cells of one side of the Diff, in the order the cells are shown: row by row, left to right.
    /// A cell matches when its value contains the text; English letters match in either case.
    /// </summary>
    internal static class DiffSearch
    {
        public static bool Contains(string value, string term)
        {
            return !string.IsNullOrEmpty(term) && !string.IsNullOrEmpty(value)
                && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>The value of file 1 or 2 in a cell, or null when that file has no row or no such column there.</summary>
        public static string CellAt(DiffRow row, int side, int column)
        {
            string[] values = row.ValuesOf(side);
            return values != null && column >= 0 && column < values.Length ? values[column] : null;
        }

        public static List<DiffMatch> FindAll(IList<DiffRow> rows, int side, int columnCount, string term)
        {
            List<DiffMatch> matches = new List<DiffMatch>();
            for (int row = 0; row < rows.Count; row++)
            {
                for (int column = 0; column < columnCount; column++)
                {
                    if (Contains(CellAt(rows[row], side, column), term))
                    {
                        matches.Add(new DiffMatch(row, column, rows[row]));
                    }
                }
            }

            return matches;
        }

        public static int Count(IEnumerable<DiffRow> rows, int side, int columnCount, string term)
        {
            int count = 0;
            foreach (DiffRow row in rows)
            {
                for (int column = 0; column < columnCount; column++)
                {
                    if (Contains(CellAt(row, side, column), term))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>
        /// Finds the next matching cell after the start cell (or the previous one before it), going on from the other
        /// end when it reaches one; <paramref name="wrapped"/> tells that it did. A start row of -1 means no start cell:
        /// the search begins at the first cell (or the last one going back) and does not wrap.
        /// The start cell itself is checked last, so a cell that is the only match is found again.
        /// </summary>
        public static bool FindNext(IList<DiffRow> rows, int side, int columnCount, string term,
            int startRow, int startColumn, bool forward, out int foundRow, out int foundColumn, out bool wrapped)
        {
            foundRow = -1;
            foundColumn = -1;
            wrapped = false;
            long total = (long)rows.Count * columnCount;
            if (total == 0 || string.IsNullOrEmpty(term))
            {
                return false;
            }

            bool hasStart = startRow >= 0 && startRow < rows.Count && startColumn >= 0 && startColumn < columnCount;
            long start = hasStart ? (long)startRow * columnCount + startColumn : (forward ? -1 : total);
            long step = forward ? 1 : -1;
            for (long k = 1; k <= total; k++)
            {
                long position = start + k * step;
                if (position < 0 || position >= total)
                {
                    wrapped = true;
                    position = (position % total + total) % total;
                }

                int row = (int)(position / columnCount);
                int column = (int)(position % columnCount);
                if (Contains(CellAt(rows[row], side, column), term))
                {
                    foundRow = row;
                    foundColumn = column;
                    return true;
                }
            }

            wrapped = false;
            return false;
        }
    }
}
