using System.Reflection;
using System.Runtime.InteropServices;

// These fill the exe's version resource. Start menus, the taskbar and Task Manager show
// AssemblyTitle (the FileDescription) as the program name; without it csc writes a single
// space there and the pinned item has no name.
[assembly: AssemblyTitle("CsvLineSorter")]
[assembly: AssemblyProduct("CsvLineSorter")]
[assembly: AssemblyDescription("Sorts the lines of CSV files and compares two CSV files by key columns.")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: ComVisible(false)]
