using System;
using System.IO;
using KingmakerBuffPlanner.Infrastructure;

namespace KingmakerBuffPlanner.Persistence
{
    // Writes a plan file and keeps its three rotating backups. The backups
    // move only after the new plan is on disk, so a failed save costs none of
    // them. Until then the replaced plan waits beside the plan file.
    internal static class PlanBackups
    {
        internal static string WaitingPath(string primary) { return primary + ".prev"; }

        internal static void Store(string primary, byte[] bytes, int count, Func<byte[], bool> readable, Action<string> log)
        {
            Rotate(primary, count, readable, log);
            if (FileProbe.File(primary) == PathPresence.Missing)
            {
                AtomicFile.WriteNewBytes(primary, bytes);
                return;
            }
            // While an older plan still waits (a backup is locked), nothing is
            // replaced: the replaced plan would have no place to go.
            if (IsWaiting(primary)) throw new IOException("backups-busy");
            AtomicFile.Replace(primary, bytes, WaitingPath(primary));
            Rotate(primary, count, readable, log);
        }

        internal static bool IsWaiting(string primary)
        {
            return FileProbe.File(WaitingPath(primary)) != PathPresence.Missing;
        }

        // Moves a waiting plan to the first backup. The others move up only
        // as far as the first free place; only a full chain drops its oldest.
        // Every step is a move, so that a rotation stopped anywhere leaves one
        // free place and is finished by the next one. A damaged backup gives
        // up its place and is archived.
        internal static void Rotate(string primary, int count, Func<byte[], bool> readable, Action<string> log)
        {
            string waiting = WaitingPath(primary);
            if (FileProbe.File(waiting) == PathPresence.Missing) return;
            try
            {
                byte[] previous = File.ReadAllBytes(waiting);
                if (!readable(previous))
                {
                    Archive(primary, waiting, previous);
                    return;
                }
                int free = 0;
                for (int index = 1; index <= count && free == 0; index++)
                {
                    string path = primary + ".bak" + index;
                    byte[] raw = FileProbe.File(path) == PathPresence.Missing ? null : File.ReadAllBytes(path);
                    if (raw != null && !readable(raw))
                    {
                        Archive(primary, path, raw);
                        raw = null;
                    }
                    if (raw == null) free = index;
                }
                if (free == 0) File.Delete(primary + ".bak" + (free = count));
                for (int index = free; index > 1; index--)
                    File.Move(primary + ".bak" + (index - 1), primary + ".bak" + index);
                File.Move(waiting, primary + ".bak1");
            }
            catch (Exception exception)
            {
                // The plan itself is stored; the next save finishes this.
                log("[KBP-STORAGE] backups not rotated;reason=" + exception.GetType().Name + ".");
            }
        }

        private static void Archive(string primary, string path, byte[] raw)
        {
            AtomicFile.WriteExactArchive(Path.GetDirectoryName(primary), "kbp-unreadable-" +
                Path.GetFileName(path).Replace("kingmaker-buff-planner-", string.Empty) + "-" +
                Hashing.Sha256Bytes(raw).Substring(0, 16), raw);
            File.Delete(path);
        }
    }
}
