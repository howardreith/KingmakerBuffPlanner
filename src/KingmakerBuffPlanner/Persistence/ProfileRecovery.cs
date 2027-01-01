using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Infrastructure;

namespace KingmakerBuffPlanner.Persistence
{
    // A copy of one campaign's plan that the player can choose.
    public sealed class PlanCandidate
    {
        internal PlanCandidate(string directory, bool imported, PlanFamily family, bool fromBackup,
            string sha256, DateTime written, string counts, int castings)
        {
            Directory = directory;
            Imported = imported;
            Family = family;
            FromBackup = fromBackup;
            Sha256 = sha256;
            Written = written;
            Counts = counts;
            Castings = castings;
        }

        internal string Directory { get; private set; }
        internal string Sha256 { get; private set; }
        // From the Import folder; otherwise kept by the planner itself.
        public bool Imported { get; private set; }
        public PlanFamily Family { get; private set; }
        // The plan file itself was unreadable or missing there.
        public bool FromBackup { get; private set; }
        public DateTime Written { get; private set; }
        // Castings per routine, in the plan's own order.
        public string Counts { get; private set; }
        public int Castings { get; private set; }
    }

    // The player's own choices about stored plans: use a copy, keep the
    // current plan, or begin a new one. Nothing here runs by itself. What is
    // replaced is preserved first, and a replacement counts as done only after
    // it was read back.
    internal sealed class ProfileRecovery
    {
        private const int ImportDepth = 4;
        private readonly ProfileStorage _storage;

        internal ProfileRecovery(ProfileStorage storage)
        {
            if (storage == null) throw new ArgumentNullException("storage");
            _storage = storage;
        }

        // How many folders under Import hold files of this campaign that no
        // reader accepts (damaged, or written by a newer planner).
        internal int UnusableImports { get; private set; }
        // Import holds plans, but of another campaign: they are never used here.
        internal bool OtherCampaignImports { get; private set; }

        internal IReadOnlyList<PlanCandidate> Find(string campaignId)
        {
            var found = new List<PlanCandidate>();
            UnusableImports = 0;
            OtherCampaignImports = false;
            if (!_storage.IsDurable) return found;
            string campaign = CastingPlanRepository.CampaignHashFor(campaignId);
            // In an open exchange the file in place is not in use either: its
            // copy is offered like the others.
            string current = _storage.IsUnfinished(campaign) ? null
                : ContentOf(new CastingPlanRepository(_storage).GetProfilePath(campaignId));
            foreach (string directory in Folders(_storage.ImportDirectory, ImportDepth))
                Consider(directory, true, campaignId, campaign, current, found);
            foreach (string directory in Folders(_storage.RecoveryDirectory, 2))
                Consider(directory, false, campaignId, campaign, current, found);
            return found.OrderByDescending(value => value.Imported).ThenByDescending(value => value.Written).ToList();
        }

        private void Consider(string directory, bool imported, string campaignId, string campaign, string current,
            List<PlanCandidate> found)
        {
            PlanFolder folder;
            try
            {
                folder = PlanFolder.Read(directory, campaign);
                if (imported && Directory.GetFiles(directory).Select(path => PlanFile.Describe(Path.GetFileName(path),
                        null, DateTime.MinValue)).Any(file => file != null && file.CampaignHash != null &&
                        file.CampaignHash != campaign)) OtherCampaignImports = true;
            }
            catch (Exception) { return; }
            if (folder.Files.All(file => file.Kind == PlanFileKind.Review)) return;
            PlanCandidate candidate = Evaluate(folder, directory, imported, campaignId, campaign);
            if (candidate == null)
            {
                if (imported) UnusableImports++;
                return;
            }
            if (candidate.Sha256 != current && found.All(value => value.Sha256 != candidate.Sha256)) found.Add(candidate);
        }

        private static PlanCandidate Evaluate(PlanFolder folder, string directory, bool imported, string campaignId,
            string campaign)
        {
            List<PlanFile> casting = folder.Of(campaign, PlanFileKind.Casting);
            if (casting.Count != 0)
            {
                CastingPlanLoadResult loaded = new CastingPlanRepository(ProfileStorage.CopyAt(directory)).Load(campaignId);
                if (loaded.Profile == null) return null;
                PlanFile file = casting.FirstOrDefault(value => string.Equals(value.Name,
                    Path.GetFileName(loaded.SourcePath), StringComparison.OrdinalIgnoreCase));
                return file == null || file.Bytes == null ? null : new PlanCandidate(directory, imported, PlanFamily.Casting,
                    file.Backup != 0, file.Sha256, file.Written, CastingPlanRepository.RoutineCounts(loaded.Profile),
                    loaded.Profile.Castings.Count);
            }
            List<PlanFile> classic = folder.Of(campaign, PlanFileKind.Classic);
            // A newer classic plan is never passed over for an older backup.
            if (classic.Any(file => file.Bytes == null || (file.Backup == 0 && ProfileRepository.IsNewer(file.Bytes))))
                return null;
            PlanFile plan = classic.FirstOrDefault(file => ProfileRepository.IsReadable(file.Bytes, campaignId));
            if (plan == null) return null;
            BuffPlannerProfile profile = ProfileRepository.ReadForImport(
                ProfileRepository.DecodeFileText(plan.Bytes), campaignId);
            int[] counts = profile.Routines.Select(routine => routine.Assignments.Sum(value =>
                value.CastingAssignments.Count)).ToArray();
            return new PlanCandidate(directory, imported, PlanFamily.Classic, plan.Backup != 0, plan.Sha256,
                plan.Written, string.Join("/", counts.Select(value => value.ToString()).ToArray()), counts.Sum());
        }

        // Replaces the campaign's plan with the chosen copy. unsaved is work of
        // the open planner that could not be saved; it is kept as a file too.
        // Returns null on success, otherwise a reason; then the earlier files
        // are back in place.
        internal string Use(string campaignId, PlanCandidate candidate,
            IDictionary<string, CastGroupingKind> groupings = null, CastingPlanProfile unsaved = null,
            string expected = null)
        {
            if (candidate == null) return "no-copy";
            string campaign = CastingPlanRepository.CampaignHashFor(campaignId);
            return Guarded("use-copy", () =>
            {
                // From here on the player's folder may change without effect.
                PlanFolder offered = PlanFolder.Read(candidate.Directory, campaign);
                if (offered.Files.All(file => file.Sha256 != candidate.Sha256)) return "copy-changed";
                string kept = PlanFolder.Preserve(_storage, candidate.Imported ? "import" : "chosen", offered.Files);
                byte[] plan;
                if (candidate.Family == PlanFamily.Casting)
                    plan = offered.Files.First(file => file.Sha256 == candidate.Sha256).Bytes;
                else
                    plan = Convert(campaignId, offered.Files.First(file => file.Sha256 == candidate.Sha256).Bytes, groupings);
                if (plan == null) return "classic-conversion-failed";
                List<PlanFile> backups = candidate.Family != PlanFamily.Casting ? new List<PlanFile>()
                    : offered.Of(campaign, PlanFileKind.Casting).Where(file => file.Backup != 0 &&
                        file.Sha256 != candidate.Sha256 && CastingPlanRepository.IsReadable(file.Bytes, campaignId)).ToList();
                PlanFile review = new CastingReviewStore(ProfileStorage.CopyAt(kept)).Load(campaignId).Warning.Length == 0
                    ? offered.Of(campaign, PlanFileKind.Review).FirstOrDefault() : null;
                PlanFile classic = offered.Of(campaign, PlanFileKind.Classic).FirstOrDefault(file => file.Backup == 0 &&
                    file.Bytes != null && ProfileRepository.IsReadable(file.Bytes, campaignId));
                return Replace(campaignId, campaign, plan, backups, review, classic, unsaved, expected);
            });
        }

        // An intentionally empty plan, stored like any other: what was there
        // before is preserved and no old plan is brought back by itself.
        internal string StartNew(string campaignId, CastingPlanProfile unsaved = null, string expected = null)
        {
            return Guarded("start-new", () => Replace(campaignId, CastingPlanRepository.CampaignHashFor(campaignId),
                new System.Text.UTF8Encoding(false).GetBytes(CastingPlanRepository.TextOf(
                    CastingPlanProfile.CreateDefault(campaignId))), new List<PlanFile>(), null, null, unsaved, expected));
        }

        // The stored plan stays; the differing old copy is not news any more.
        // False when that could not be recorded.
        internal bool KeepCurrent(string campaignId)
        {
            string campaign = CastingPlanRepository.CampaignHashFor(campaignId);
            return _storage.Settle(campaign, FileProbe.File(new CastingPlanRepository(_storage)
                .GetProfilePath(campaignId)) == PathPresence.Present);
        }

        // Identifies the stored plan a question is about.
        internal string StoredContent(string campaignId)
        {
            try
            {
                return ContentOf(PlanFolder.Read(_storage.SettingsDirectory,
                    CastingPlanRepository.CampaignHashFor(campaignId)));
            }
            catch (Exception) { return "unread"; }
        }

        private static string ContentOf(PlanFolder folder)
        {
            return string.Join("|", folder.Files.Select(file => file.Name + file.Sha256).ToArray());
        }

        internal const string Unfinished = "unfinished";
        internal const string Changed = "changed";

        // At start, before anything is read: a replacement that the game did
        // not finish is completed when the new plan had arrived, and undone
        // otherwise. What is found in between is preserved as well.
        internal static void FinishInterrupted(ProfileStorage storage)
        {
            string[] names;
            try { names = storage.Records.Campaigns(); }
            catch (Exception) { return; }
            foreach (string campaign in names)
            {
                if (storage.Records.Read(campaign).Replacing == null) continue;
                string result;
                try
                {
                    using (storage.Exclusive(campaign, 2000)) result = Finish(storage, campaign);
                }
                catch (Exception exception)
                {
                    // The record stays, and with it the campaign's hold.
                    result = "failed:" + exception.GetType().Name;
                }
                storage.Log("[KBP-STORAGE] interrupted replacement;result=" + result + ".");
            }
        }

        private static string Finish(ProfileStorage storage, string campaign)
        {
            // Read again under the lock: another game may just have finished.
            CampaignRecord record = storage.Records.Read(campaign);
            if (record.Replacing == null) return "already-finished";
            string directory = storage.SettingsDirectory;
            PlanFolder now = PlanFolder.Read(directory, campaign);
            if (now.Files.Any(file => file.Bytes == null)) throw new IOException("unreachable");
            // Complete only with its backups, and without those before it.
            if (now.Of(campaign, PlanFileKind.Casting).Any(file => file.Backup == 0 && file.Sha256 == record.Replacing) &&
                record.ReplacingFiles.All(wanted => now.Files.Any(file => EntryOf(file.Name, file.Sha256) == wanted)) &&
                now.Of(campaign, PlanFileKind.Casting).All(file => record.ReplacingFiles.Contains(EntryOf(file.Name, file.Sha256))))
            {
                if (!storage.Settle(campaign, true)) throw new IOException("not-recorded");
                return "completed";
            }
            var before = new List<PlanFile>();
            if (record.ReplacedCopy != null)
            {
                before.AddRange(PlanFolder.Read(Path.Combine(storage.RecoveryDirectory, record.ReplacedCopy,
                    ProfileStorage.SettingsFolderName), campaign).Files);
                if (before.Count == 0 || before.Any(file => file.Bytes == null)) throw new IOException("copy-unreachable");
            }
            if (now.Files.Count != 0) PlanFolder.Preserve(storage, "interrupted", now.Files);
            // Content of neither side was written by somebody else since: it
            // is not undone, the player chooses.
            if (now.Files.Any(file => !record.ReplacingFiles.Contains(EntryOf(file.Name, file.Sha256)) &&
                before.All(value => value.Name != file.Name || value.Sha256 != file.Sha256)))
                throw new InvalidDataException("changed-since");
            Restore(directory, campaign, before, null);
            storage.Records.Update(campaign, ClearExchange);
            return "undone";
        }

        private static string EntryOf(string name, string sha256) { return name.ToLowerInvariant() + ":" + sha256; }

        private static void ClearExchange(CampaignRecord record)
        {
            record.Replacing = null;
            record.ReplacedCopy = null;
            record.ReplacingFiles.Clear();
        }

        private string Guarded(string action, Func<string> run)
        {
            string result;
            if (!_storage.IsDurable) result = "storage-unavailable";
            else
            {
                try { result = run(); }
                catch (Exception exception) { result = exception.GetType().Name; }
            }
            _storage.Log("[KBP-STORAGE] " + action + ";result=" + (result ?? "done") + ".");
            return result;
        }

        private string Replace(string campaignId, string campaign, byte[] plan, List<PlanFile> backups,
            PlanFile review, PlanFile classic, CastingPlanProfile unsaved, string expected)
        {
            if (!CastingPlanRepository.IsReadable(plan, campaignId)) return "copy-unreadable";
            string directory = _storage.SettingsDirectory;
            Directory.CreateDirectory(directory);
            using (_storage.Exclusive(campaign, 2000))
                return ReplaceLocked(campaignId, campaign, directory, plan, backups, review, classic, unsaved, expected);
        }

        private string ReplaceLocked(string campaignId, string campaign, string directory, byte[] plan,
            List<PlanFile> backups, PlanFile review, PlanFile classic, CastingPlanProfile unsaved, string expected)
        {
            string primary = Path.Combine(directory, "kingmaker-buff-planner-casting-" + campaign + ".json");
            // Only the plan the player was asked about is replaced.
            if (expected != null && StoredContent(campaignId) != expected) return Changed;
            PlanBackups.Rotate(primary, 3, raw => CastingPlanRepository.IsReadable(raw, campaignId), _storage.Log);
            if (PlanBackups.IsWaiting(primary)) return "backups-busy";
            PlanFolder before = PlanFolder.Read(directory, campaign);
            if (before.Files.Any(file => file.Bytes == null)) return "current-plan-unreachable";
            if (unsaved != null)
                PlanFolder.Preserve(_storage, "unsaved", new[] { PlanFile.Describe(
                    "kingmaker-buff-planner-casting-" + campaign + ".json",
                    new System.Text.UTF8Encoding(false).GetBytes(CastingPlanRepository.TextOf(unsaved)), DateTime.UtcNow) });
            string copy = before.Files.Count == 0 ? null : Path.GetFileName(Path.GetDirectoryName(
                PlanFolder.Preserve(_storage, "replaced", before.Files)));
            // Another writer since the copy was made: nothing is replaced.
            PlanFolder now = PlanFolder.Read(directory, campaign);
            if (!Same(before, now)) return "current-plan-changed";
            string chosen = Hashing.Sha256Bytes(plan);
            _storage.Records.Replace(campaign, record =>
            {
                record.Replacing = chosen;
                record.ReplacedCopy = copy;
                record.ReplacingFiles.Clear();
                string name = Path.GetFileName(primary);
                record.ReplacingFiles.Add(EntryOf(name, chosen));
                record.ReplacingFiles.UnionWith(backups.Select(file => EntryOf(name + ".bak" + file.Backup, file.Sha256)));
                if (review != null && review.Bytes != null) record.ReplacingFiles.Add(EntryOf(review.Name, review.Sha256));
                if (classic != null && before.Files.All(file => file.Kind != PlanFileKind.Classic || file.Backup != 0))
                    record.ReplacingFiles.Add(EntryOf(classic.Name, classic.Sha256));
            });
            // What this replacement wrote: only that may be undone.
            var written = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                for (int index = 1; index <= 3; index++)
                {
                    PlanFile backup = backups.FirstOrDefault(file => file.Backup == index);
                    string path = primary + ".bak" + index;
                    written[Path.GetFileName(path)] = backup == null ? null : backup.Sha256;
                    if (backup != null) AtomicFile.WriteBytes(path, backup.Bytes);
                    else if (File.Exists(path)) File.Delete(path);
                }
                if (review != null && review.Bytes != null)
                {
                    written["kingmaker-buff-planner-review-" + campaign + ".json"] = review.Sha256;
                    AtomicFile.WriteBytes(_storage.PathOf("kingmaker-buff-planner-review-" + campaign + ".json"), review.Bytes);
                }
                string classicPath = _storage.PathOf("kingmaker-buff-planner-" + campaign + ".json");
                if (classic != null && FileProbe.File(classicPath) == PathPresence.Missing)
                {
                    written[Path.GetFileName(classicPath)] = classic.Sha256;
                    AtomicFile.WriteNewBytes(classicPath, classic.Bytes);
                }
                // The plan itself comes last: until then the earlier one is used.
                written[Path.GetFileName(primary)] = chosen;
                if (before.Files.Any(file => file.Kind == PlanFileKind.Casting && file.Backup == 0))
                    AtomicFile.WriteBytes(primary, plan);
                else AtomicFile.WriteNewBytes(primary, plan);
                // Read past the campaign's own open exchange.
                CastingPlanLoadResult stored = new CastingPlanRepository(ProfileStorage.CopyAt(directory)).Load(campaignId);
                if (stored.Status != CastingPlanLoadStatus.Loaded || ContentOf(primary) != chosen)
                    throw new InvalidDataException("stored-plan-differs");
            }
            catch (Exception exception)
            {
                try
                {
                    Restore(directory, campaign, before.Files, written);
                    _storage.Records.Update(campaign, ClearExchange);
                }
                catch (Exception)
                {
                    // The record stays: the next start finishes or undoes it.
                    return Unfinished;
                }
                return "not-stored:" + exception.GetType().Name;
            }
            // Without this note the exchange stays open, nothing is saved over
            // the new plan, and the next start completes it.
            return _storage.Settle(campaign, true) ? null : Unfinished;
        }

        // Puts the files of before back. With written (the content this
        // replacement put there, null for a file it removed) a file that
        // somebody else changed since is left alone.
        private static void Restore(string directory, string campaign, IEnumerable<PlanFile> before,
            Dictionary<string, string> written)
        {
            List<PlanFile> wanted = before.ToList();
            foreach (PlanFile file in PlanFolder.Read(directory, campaign).Files)
            {
                string ours;
                if (written != null && (!written.TryGetValue(file.Name, out ours) || ours != file.Sha256)) continue;
                if (wanted.All(value => value.Name != file.Name)) File.Delete(Path.Combine(directory, file.Name));
            }
            foreach (PlanFile file in wanted)
            {
                string path = Path.Combine(directory, file.Name);
                string ours;
                if (written != null && FileProbe.File(path) != PathPresence.Missing &&
                    (!written.TryGetValue(file.Name, out ours) || ours != ContentOf(path))) continue;
                if (!PlanFolder.Holds(path, file)) AtomicFile.WriteBytes(path, file.Bytes);
            }
        }

        private static bool Same(PlanFolder left, PlanFolder right)
        {
            return left.Files.Select(file => file.Name + file.Sha256).SequenceEqual(
                right.Files.Select(file => file.Name + file.Sha256));
        }

        // The ordinary validated classic import, in a folder of its own.
        private byte[] Convert(string campaignId, byte[] classic, IDictionary<string, CastGroupingKind> groupings)
        {
            string work = Path.Combine(_storage.Root, "Work-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            try
            {
                ProfileStorage scratch = ProfileStorage.Sandbox(work);
                Directory.CreateDirectory(scratch.SettingsDirectory);
                AtomicFile.WriteNewBytes(new ProfileRepository(scratch).GetProfilePath(campaignId), classic);
                CastingMigrationResult result = new CastingPlanMigrationService(scratch).Migrate(campaignId, groupings);
                return result.Status == CastingMigrationStatus.Migrated
                    ? File.ReadAllBytes(new CastingPlanRepository(scratch).GetProfilePath(campaignId)) : null;
            }
            finally
            {
                if (Directory.Exists(work)) Directory.Delete(work, true);
            }
        }

        private static string ContentOf(string path)
        {
            try { return Hashing.Sha256Bytes(File.ReadAllBytes(path)); }
            catch (Exception) { return null; }
        }

        // The folder and those below it; links are not followed.
        private static IEnumerable<string> Folders(string root, int depth)
        {
            if (FileProbe.Directory(root) != PathPresence.Present || FileProbe.IsLink(root)) yield break;
            yield return root;
            if (depth == 0) yield break;
            string[] below;
            try { below = Directory.GetDirectories(root); }
            catch (Exception) { yield break; }
            foreach (string directory in below.OrderBy(value => value, StringComparer.OrdinalIgnoreCase))
                foreach (string inner in Folders(directory, depth - 1)) yield return inner;
        }
    }
}
