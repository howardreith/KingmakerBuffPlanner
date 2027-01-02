using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using KingmakerBuffPlanner.Infrastructure;

namespace KingmakerBuffPlanner.Persistence
{
    public enum ProfileStorageKind
    {
        // The player's own plans, outside the mod folder.
        Durable,
        // A staged test run: only that run's own mod folder.
        Sandbox,
        // A preserved or offered folder: read, never saved to.
        Copy,
        // No trustworthy place: nothing is read or saved.
        Unavailable
    }

    public enum PlanFamily
    {
        Casting,
        Classic
    }

    // Why a campaign without a readable plan is not a new campaign. Nothing
    // is saved or converted for it until the player chooses.
    public enum PlanHold
    {
        None,
        StorageUnavailable,
        EarlierPlanMissing,
        OldCopyUnreadable,
        OldCopyNewer,
        OldCopyOtherCampaign,
        OldCopyUnreachable,
        OldCopyNotCopied,
        OnlyBackupsLeft,
        ReplacementUnfinished
    }

    // The one answer to "where are the plans" for every reader and writer.
    // It is resolved once at start and never falls back to another place.
    public sealed class ProfileStorage
    {
        internal const string FolderName = "KingmakerBuffPlanner";
        internal const string SettingsFolderName = "UserSettings";

        private readonly Dictionary<string, PlanHold> _holds = new Dictionary<string, PlanHold>(StringComparer.Ordinal);
        private readonly HashSet<string> _differing = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _recovered = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _copied = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _noted = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _oldCopies =
            new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        private ProfileStorage(ProfileStorageKind kind, string root, string settingsDirectory, string reason)
        {
            Kind = kind;
            Root = root ?? string.Empty;
            SettingsDirectory = settingsDirectory ?? string.Empty;
            Reason = reason ?? string.Empty;
            Log = message => { };
        }

        public ProfileStorageKind Kind { get; private set; }
        // Identifies this storage, also as the key of unsaved work.
        public string Root { get; private set; }
        public string SettingsDirectory { get; private set; }
        // Why nothing can be stored (Unavailable only).
        public string Reason { get; private set; }
        public bool IsAvailable { get { return Kind != ProfileStorageKind.Unavailable; } }
        public bool IsDurable { get { return Kind == ProfileStorageKind.Durable; } }

        // Counts, sources and reasons only: no path, campaign or plan text.
        internal Action<string> Log { get; set; }

        internal string RecoveryDirectory { get { return Path.Combine(Root, "Recovery"); } }
        internal string ImportDirectory { get { return Path.Combine(Root, "Import"); } }
        internal string RecordDirectory { get { return Path.Combine(Root, "State"); } }

        // The player's plans, in their own folder of the game's per-user data
        // folder. A folder a mod update could replace is refused.
        internal static ProfileStorage Durable(string persistentDataPath, string modPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(persistentDataPath) || !Path.IsPathRooted(persistentDataPath))
                    return Unavailable("no-user-data-folder");
                string root = Path.Combine(Path.GetFullPath(persistentDataPath), FolderName);
                string game = GameFolderOf(modPath);
                if (game != null && IsWithin(root, game)) return Unavailable("user-data-inside-game-folder");
                string settings = Path.Combine(root, SettingsFolderName);
                Directory.CreateDirectory(settings);
                Directory.CreateDirectory(Path.Combine(root, "Import"));
                // Listing proves that the folder can be read.
                Directory.GetFileSystemEntries(settings);
                return new ProfileStorage(ProfileStorageKind.Durable, root, settings, null);
            }
            catch (Exception exception)
            {
                return Unavailable("user-data-folder:" + exception.GetType().Name);
            }
        }

        internal static ProfileStorage Sandbox(string modPath)
        {
            if (string.IsNullOrWhiteSpace(modPath) || !Path.IsPathRooted(modPath))
                throw new ArgumentException("Absolute mod path is required.", "modPath");
            return new ProfileStorage(ProfileStorageKind.Sandbox, modPath,
                Path.Combine(Path.GetFullPath(modPath), SettingsFolderName), null);
        }

        internal static ProfileStorage CopyAt(string settingsDirectory)
        {
            if (string.IsNullOrWhiteSpace(settingsDirectory) || !Path.IsPathRooted(settingsDirectory))
                throw new ArgumentException("Absolute folder is required.", "settingsDirectory");
            return new ProfileStorage(ProfileStorageKind.Copy, settingsDirectory, settingsDirectory, null);
        }

        internal static ProfileStorage Unavailable(string reason)
        {
            return new ProfileStorage(ProfileStorageKind.Unavailable, "unavailable:" + reason, null, reason);
        }

        internal string PathOf(string fileName)
        {
            return IsAvailable ? Path.Combine(SettingsDirectory, fileName) : fileName;
        }

        internal void RequireWritable()
        {
            if (Kind == ProfileStorageKind.Unavailable)
                throw new InvalidDataException("profile-storage-unavailable:" + Reason);
            if (Kind == ProfileStorageKind.Copy)
                throw new InvalidOperationException("A preserved copy is never written.");
        }

        // One writer at a time for a campaign's files, also across two running
        // games: from reading what is there until the new files are complete.
        // The lock ends with its process. Another writer is waited for briefly;
        // then the save fails and can be tried again.
        internal IDisposable Exclusive(string campaignHash, int patienceMilliseconds = 150)
        {
            if (!IsDurable) return null;
            Directory.CreateDirectory(SettingsDirectory);
            string path = PathOf(".kbp-" + campaignHash + ".lock");
            Stopwatch waited = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1,
                        FileOptions.DeleteOnClose);
                }
                catch (DirectoryNotFoundException) { throw; }
                catch (IOException) { if (waited.ElapsedMilliseconds > patienceMilliseconds) throw; }
                // Also seen for a moment while the other writer's lock goes.
                catch (UnauthorizedAccessException) { if (waited.ElapsedMilliseconds > 150) throw; }
                Thread.Sleep(10);
            }
        }

        // ------------------------------------------------------------------
        // What is known about a campaign beside its plan files
        // ------------------------------------------------------------------

        internal CampaignRecords Records { get { return new CampaignRecords(RecordDirectory); } }

        // The old folder could not be read at all: no campaign without a plan
        // here can be called new.
        internal PlanHold OldFolderHold { get; set; }

        // Asked only when this storage holds no plan file of the family.
        internal PlanHold HoldFor(string campaignHash, PlanFamily family)
        {
            if (Kind == ProfileStorageKind.Unavailable) return PlanHold.StorageUnavailable;
            if (!IsDurable) return PlanHold.None;
            PlanHold hold;
            if (_holds.TryGetValue(HoldKey(campaignHash, family), out hold)) return hold;
            CampaignRecord record = Records.Read(campaignHash);
            if (record.Replacing != null) return PlanHold.ReplacementUnfinished;
            if (record.Unreadable || record.ClassicHeld || record.Copying != null || record.CopyingFrom != null || (family == PlanFamily.Casting
                ? record.CastingStored || record.CastingHeld : record.ClassicStored))
                return PlanHold.EarlierPlanMissing;
            return OldFolderHold;
        }

        internal void Hold(string campaignHash, PlanFamily family, PlanHold reason)
        {
            _holds[HoldKey(campaignHash, family)] = reason;
        }

        internal bool IsHeld(string campaignHash, PlanFamily family)
        {
            return _holds.ContainsKey(HoldKey(campaignHash, family));
        }

        // The files of this campaign are between two plans: none of them is
        // read or saved until the exchange is finished or undone. Asked on
        // disk, because another running game may have begun it.
        internal bool IsUnfinished(string campaignHash)
        {
            return IsDurable && Records.Read(campaignHash).Replacing != null;
        }

        internal int HeldCount { get { return _holds.Count; } }
        internal int DifferingCount { get { return _differing.Count; } }

        internal void MarkDiffering(string campaignHash) { _differing.Add(campaignHash); }
        internal bool HasDifferingCopy(string campaignHash) { return _differing.Contains(campaignHash); }
        internal void MarkRecovered(string campaignHash) { _recovered.Add(campaignHash); }
        internal bool WasRecovered(string campaignHash) { return _recovered.Contains(campaignHash); }
        internal void MarkCopied(string campaignHash) { _copied.Add(campaignHash); }
        internal bool WasCopied(string campaignHash) { return _copied.Contains(campaignHash); }

        // The plan files the old folder holds for a campaign, by content.
        internal void NoteOldCopy(string campaignHash, string sha256)
        {
            HashSet<string> known;
            if (!_oldCopies.TryGetValue(campaignHash, out known))
                _oldCopies[campaignHash] = known = new HashSet<string>(StringComparer.Ordinal);
            known.Add(sha256);
        }

        // The player chose the plan of this campaign: every copy still in the
        // old folder is settled, and nothing is held any more. False when the
        // choice could not be recorded: then it does not count as made.
        internal bool Settle(string campaignHash, bool castingStored)
        {
            if (!IsDurable) return false;
            HashSet<string> known;
            _oldCopies.TryGetValue(campaignHash, out known);
            try
            {
                Records.Replace(campaignHash, record =>
                {
                    if (castingStored)
                    {
                        // A missing classic plan was part of the question.
                        record.CastingStored = true;
                        record.ClassicStored = FileProbe.File(PathOf("kingmaker-buff-planner-" + campaignHash +
                            ".json")) != PathPresence.Missing;
                    }
                    if (known != null) record.Settled.UnionWith(known);
                    record.Copying = null;
                    record.CopyingFrom = null;
                    record.Replacing = null;
                    record.ReplacedCopy = null;
                    record.ReplacingFiles.Clear();
                    record.CastingHeld = false;
                    record.ClassicHeld = false;
                });
            }
            catch (Exception exception)
            {
                Log("[KBP-STORAGE] record failed;reason=" + exception.GetType().Name + ".");
                return false;
            }
            _holds.Remove(HoldKey(campaignHash, PlanFamily.Casting));
            _holds.Remove(HoldKey(campaignHash, PlanFamily.Classic));
            _differing.Remove(campaignHash);
            _recovered.Remove(campaignHash);
            return true;
        }

        // A saved plan leaves a record outside UserSettings, so that its later
        // disappearance is noticed. A failure to record never fails the save.
        internal void NoteStored(string campaignHash, PlanFamily family)
        {
            if (!IsDurable || !_noted.Add(HoldKey(campaignHash, family))) return;
            try
            {
                CampaignRecord current = Records.Read(campaignHash);
                if (current.Unreadable ||
                    (family == PlanFamily.Casting ? current.CastingStored : current.ClassicStored)) return;
                Records.Update(campaignHash, record =>
                {
                    if (family == PlanFamily.Casting) record.CastingStored = true;
                    else record.ClassicStored = true;
                });
            }
            catch (Exception exception)
            {
                _noted.Remove(HoldKey(campaignHash, family));
                Log("[KBP-STORAGE] record failed;reason=" + exception.GetType().Name + ".");
            }
        }

        private static string HoldKey(string campaignHash, PlanFamily family) { return family + "|" + campaignHash; }

        private static string GameFolderOf(string modPath)
        {
            if (string.IsNullOrWhiteSpace(modPath) || !Path.IsPathRooted(modPath)) return null;
            DirectoryInfo mods = new DirectoryInfo(Path.GetFullPath(modPath).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)).Parent;
            return mods == null || mods.Parent == null || mods.Parent.Parent == null ? null : mods.Parent.FullName;
        }

        private static bool IsWithin(string path, string folder)
        {
            string parent = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            return (path + Path.DirectorySeparatorChar).StartsWith(parent, StringComparison.OrdinalIgnoreCase);
        }
    }
}
