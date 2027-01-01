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
            // An older plan that still waits is worth more than the one
            // replaced now: it is not pushed out.
            string waiting = WaitingPath(primary);
            if (FileProbe.File(waiting) == PathPresence.Missing) AtomicFile.Replace(primary, bytes, waiting);
            else AtomicFile.WriteBytes(primary, bytes);
            Rotate(primary, count, readable, log);
        }

        // Moves a waiting plan to the first backup. The others move up only
        // as far as the first free place; only a full chain drops its oldest.
        // A damaged backup gives up its place and is archived.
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
                var chain = new byte[count + 1][];
                int free = count;
                for (int index = 1; index <= count; index++)
                {
                    string path = primary + ".bak" + index;
                    byte[] raw = FileProbe.File(path) == PathPresence.Missing ? null : File.ReadAllBytes(path);
                    if (raw != null && !readable(raw))
                    {
                        Archive(primary, path, raw);
                        raw = null;
                    }
                    chain[index] = raw;
                    if (raw != null) continue;
                    free = index;
                    break;
                }
                for (int index = free; index > 1; index--)
                    AtomicFile.WriteBytes(primary + ".bak" + index, chain[index - 1]);
                AtomicFile.WriteBytes(primary + ".bak1", previous);
                File.Delete(waiting);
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
