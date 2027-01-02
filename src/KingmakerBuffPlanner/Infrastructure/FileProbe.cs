using System;
using System.IO;

namespace KingmakerBuffPlanner.Infrastructure
{
    internal enum PathPresence
    {
        Missing,
        Present,
        // Something may be there, but it cannot be looked at.
        Unreachable
    }

    // File.Exists answers false for a file it may not read. Saved plans need
    // the difference: only a proven absence may be treated as "no plan".
    internal static class FileProbe
    {
        internal static PathPresence File(string path) { return Probe(path, false); }

        internal static PathPresence Directory(string path) { return Probe(path, true); }

        internal static bool IsLink(string path)
        {
            return (System.IO.File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }

        private static PathPresence Probe(string path, bool directory)
        {
            try
            {
                bool isDirectory = (System.IO.File.GetAttributes(path) & FileAttributes.Directory) != 0;
                return isDirectory == directory ? PathPresence.Present : PathPresence.Unreachable;
            }
            catch (FileNotFoundException) { return PathPresence.Missing; }
            catch (DirectoryNotFoundException) { return PathPresence.Missing; }
            catch (Exception) { return PathPresence.Unreachable; }
        }
    }
}
