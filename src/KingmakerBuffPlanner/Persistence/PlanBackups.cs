using System;
using System.IO;
using KingmakerBuffPlanner.Infrastructure;

namespace KingmakerBuffPlanner.Persistence
{
    // The three rotating backups of a plan file. A backup that cannot be read
    // never pushes a good one out of the chain: it is archived byte for byte
    // and its place is used again.
    internal static class PlanBackups
    {
        internal static void Rotate(string primary, int count, string previous, Func<string, bool> readable)
        {
            for (int index = count; index >= 1; index--)
            {
                string path = primary + ".bak" + index;
                if (FileProbe.File(path) == PathPresence.Missing) continue;
                byte[] raw = File.ReadAllBytes(path);
                string text = ProfileRepository.DecodeFileText(raw);
                if (readable(text))
                {
                    if (index < count) AtomicFile.WriteUtf8(primary + ".bak" + (index + 1), text);
                }
                else
                {
                    AtomicFile.WriteExactArchive(Path.GetDirectoryName(primary), "kbp-unreadable-" +
                        Path.GetFileName(path).Replace("kingmaker-buff-planner-", string.Empty) + "-" +
                        Hashing.Sha256Bytes(raw).Substring(0, 16), raw);
                    File.Delete(path);
                }
            }
            AtomicFile.WriteUtf8(primary + ".bak1", previous);
        }
    }
}
