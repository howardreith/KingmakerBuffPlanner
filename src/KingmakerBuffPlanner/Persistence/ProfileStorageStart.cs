using System;
using System.IO;
using System.Linq;
using KingmakerBuffPlanner.Infrastructure;
using Newtonsoft.Json.Linq;

namespace KingmakerBuffPlanner.Persistence
{
    // Decides once, before anything reads a plan, whose plans this process may
    // touch. Any sign of a test run keeps it away from the player's plans: a
    // refused, missing or interrupted request is still a test run.
    internal static class ProfileStorageStart
    {
        internal const string SentinelName = ".kbp-runtime-sentinel.json";

        // userDataPath is only asked for in an ordinary game.
        internal static ProfileStorage Open(string[] arguments, string automationFlag, string modPath,
            Func<string> userDataPath, Action<string> log)
        {
            Action<string> write = log ?? (message => { });
            ProfileStorage storage;
            try
            {
                bool requested = arguments != null && arguments.Any(value => value != null &&
                    value.StartsWith(automationFlag, StringComparison.OrdinalIgnoreCase));
                string mods = Path.GetDirectoryName(Path.GetFullPath(modPath).TrimEnd(
                    Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                string sentinel = Path.Combine(mods, SentinelName);
                PathPresence staged = FileProbe.File(sentinel);
                if (staged == PathPresence.Present && IsRunSentinel(sentinel)) storage = ProfileStorage.Sandbox(modPath);
                else if (staged != PathPresence.Missing) storage = ProfileStorage.Unavailable("automation-run-unclear");
                // Another mod's test run that carries this mod along: each of
                // them marks the Mods folder with a sentinel of its own.
                else if (Directory.GetFileSystemEntries(mods, ".*sentinel.json").Length != 0)
                    storage = ProfileStorage.Unavailable("another-test-run");
                else if (requested) storage = ProfileStorage.Unavailable("automation-without-staged-run");
                else storage = ProfileStorage.Durable(userDataPath(), modPath);
            }
            catch (Exception exception)
            {
                storage = ProfileStorage.Unavailable("start:" + exception.GetType().Name);
            }
            storage.Log = write;
            if (!storage.IsDurable)
            {
                write("[KBP-STORAGE] start;source=" + storage.Kind.ToString().ToLowerInvariant() +
                    ";reason=" + (storage.Reason.Length == 0 ? "staged-test-run" : storage.Reason) + ".");
                return storage;
            }
            try { ProfileUpgrade.Run(storage, Path.Combine(Path.GetFullPath(modPath), ProfileStorage.SettingsFolderName)); }
            catch (Exception exception)
            {
                storage.OldFolderHold = PlanHold.OldCopyNotCopied;
                write("[KBP-STORAGE] upgrade failed;reason=" + exception.GetType().Name + ".");
            }
            return storage;
        }

        private static bool IsRunSentinel(string path)
        {
            try
            {
                JObject root = JObject.Parse(File.ReadAllText(path));
                return root.Value<int?>("schemaVersion") == 1 &&
                    IsText(root["runId"]) && IsText(root["token"]) && IsText(root["statePath"]);
            }
            catch (Exception) { return false; }
        }

        private static bool IsText(JToken value)
        {
            return value != null && value.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)value);
        }
    }
}
