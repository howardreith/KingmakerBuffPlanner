using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KingmakerBuffPlanner.Infrastructure;

namespace KingmakerBuffPlanner.Persistence
{
    // Brings the plans out of the replaceable mod folder, where every release
    // up to 0.6.26 kept them. Every planner file there is first preserved
    // byte for byte; only what the real readers accept becomes an active plan.
    // The old files are never changed. Running it again changes nothing, and
    // an interrupted run is finished by the next one.
    internal static class ProfileUpgrade
    {
        internal static void Run(ProfileStorage storage, string oldSettingsDirectory)
        {
            if (!storage.IsDurable) return;
            ProfileRecovery.FinishInterrupted(storage);
            TakeOverOldFolder(storage, oldSettingsDirectory);
            ResumeWhole(storage);
            ResumeFromCopies(storage);
        }

        // The one note written right after the old folder was preserved. It
        // is gone when every campaign was taken over or has a note of its own.
        private const string UpgradeRecord = "upgrade";

        private static void ResumeWhole(ProfileStorage storage)
        {
            string copy = storage.Records.Read(UpgradeRecord).CopyingFrom;
            if (copy == null) return;
            string result = "done";
            try
            {
                string settings = Path.Combine(storage.RecoveryDirectory, copy, ProfileStorage.SettingsFolderName);
                if (FileProbe.Directory(settings) != PathPresence.Missing)
                {
                    int copied;
                    string failure = TakeOverAll(storage, PlanFolder.Read(settings), settings, out copied);
                    if (failure != null) result = "failed:" + failure;
                }
                else
                {
                    storage.Records.Update(UpgradeRecord, record => record.CopyingFrom = null);
                    result = "copy-missing";
                }
            }
            catch (Exception exception) { result = "failed:" + exception.GetType().Name; }
            storage.Log("[KBP-STORAGE] upgrade resumed from its copy;result=" + result + ".");
        }

        // From a folder and its exact recovery copy. Null, or what failed.
        private static string TakeOverAll(ProfileStorage storage, PlanFolder old, string copy, out int copied)
        {
            string failure = null;
            copied = 0;
            string name = Path.GetFileName(Path.GetDirectoryName(copy));
            List<Campaign> pending = old.Campaigns.ToList().Select(campaign =>
                new Campaign(storage, old, copy, campaign)).Where(campaign => campaign.IsPending).ToList();
            if (pending.Count != 0) storage.Records.Update(UpgradeRecord, record => record.CopyingFrom = name);
            bool noted = true;
            foreach (Campaign campaign in pending)
            {
                try { campaign.NoteCopy(name); }
                catch (Exception exception)
                {
                    failure = exception.GetType().Name;
                    noted = false;
                }
            }
            foreach (string campaign in old.Campaigns.ToList())
            {
                try
                {
                    using (storage.Exclusive(campaign, Patience))
                        if (new Campaign(storage, old, copy, campaign).TakeOver()) copied++;
                }
                catch (Exception exception)
                {
                    failure = exception.GetType().Name;
                    HoldUnlessStored(storage, old, campaign);
                }
            }
            try { TakeOverMode(storage, old, copy); }
            catch (Exception exception) { failure = exception.GetType().Name; }
            if (noted && storage.Records.Read(UpgradeRecord).CopyingFrom != null)
                storage.Records.Update(UpgradeRecord, record => record.CopyingFrom = null);
            return failure;
        }

        // An upgrade that was stopped and cannot go on from the old folder
        // (it was replaced meanwhile) goes on from the recovery copy.
        private static void ResumeFromCopies(ProfileStorage storage)
        {
            string[] names;
            try { names = storage.Records.Campaigns(); }
            catch (Exception) { return; }
            foreach (string campaign in names)
            {
                string copy = storage.Records.Read(campaign).CopyingFrom;
                if (copy == null) continue;
                string result = "done";
                try
                {
                    string settings = Path.Combine(storage.RecoveryDirectory, copy, ProfileStorage.SettingsFolderName);
                    PlanFolder files = PlanFolder.Read(settings);
                    if (files.Files.All(file => file.CampaignHash != campaign)) throw new IOException("copy-missing");
                    using (storage.Exclusive(campaign, Patience)) new Campaign(storage, files, settings, campaign).TakeOver();
                }
                // The record still names the copy: the campaign is not new.
                catch (Exception exception) { result = "failed:" + exception.GetType().Name; }
                storage.Log("[KBP-STORAGE] upgrade resumed from its copy;result=" + result + ".");
            }
        }

        private const int Patience = 2000;

        private static void TakeOverOldFolder(ProfileStorage storage, string oldSettingsDirectory)
        {
            PathPresence presence = FileProbe.Directory(oldSettingsDirectory);
            if (presence == PathPresence.Missing)
            {
                storage.Log("[KBP-STORAGE] start;source=user-data;oldFolder=absent.");
                return;
            }
            PlanFolder old;
            try
            {
                // A linked folder leads outside the mod folder.
                if (presence == PathPresence.Unreachable || FileProbe.IsLink(oldSettingsDirectory))
                    throw new IOException("unreachable");
                old = PlanFolder.Read(oldSettingsDirectory);
            }
            catch (Exception exception)
            {
                storage.OldFolderHold = PlanHold.OldCopyUnreachable;
                storage.Log("[KBP-STORAGE] start;source=user-data;oldFolder=unreachable;reason=" +
                    exception.GetType().Name + ".");
                return;
            }
            if (old.Files.Count == 0)
            {
                storage.Log("[KBP-STORAGE] start;source=user-data;oldFolder=empty.");
                return;
            }
            string copy = null;
            string failure = null;
            try { copy = PlanFolder.Preserve(storage, "mod-folder", old.Files); }
            catch (Exception exception) { failure = exception.GetType().Name; }
            int copied = 0;
            List<string> campaigns = old.Campaigns.ToList();
            if (copy != null)
            {
                try { failure = TakeOverAll(storage, old, copy, out copied); }
                catch (Exception exception)
                {
                    failure = exception.GetType().Name;
                    copy = null;
                }
            }
            if (copy == null)
                foreach (string campaign in campaigns) HoldUnlessStored(storage, old, campaign);
            storage.Log("[KBP-STORAGE] start;source=user-data;oldFolder=read;files=" + old.Files.Count +
                ";campaigns=" + campaigns.Count + ";copied=" + copied + ";held=" + storage.HeldCount +
                ";differing=" + storage.DifferingCount + ";failure=" + (failure ?? "none") + ".");
        }

        private static void HoldUnlessStored(ProfileStorage storage, PlanFolder old, string campaign)
        {
            storage.Hold(campaign, PlanFamily.Casting, PlanHold.OldCopyNotCopied);
            storage.Hold(campaign, PlanFamily.Classic, PlanHold.OldCopyNotCopied);
            try
            {
                Remember(storage, campaign, old.Of(campaign, PlanFileKind.Casting).Count != 0
                    ? PlanFamily.Casting : PlanFamily.Classic);
            }
            catch (Exception) { /* Logged as the failure that led here. */ }
        }

        // A held plan is still missing after the old folder was replaced.
        private static void Remember(ProfileStorage storage, string campaign, PlanFamily family)
        {
            CampaignRecord now = storage.Records.Read(campaign);
            if (now.Unreadable || (family == PlanFamily.Casting ? now.CastingHeld || now.CastingStored
                : now.ClassicHeld || now.ClassicStored)) return;
            storage.Records.Update(campaign, record =>
            {
                if (family == PlanFamily.Casting) record.CastingHeld = true;
                else record.ClassicHeld = true;
            });
        }

        // The planner choice is taken over once; later it is the player's.
        private static void TakeOverMode(ProfileStorage storage, PlanFolder old, string copy)
        {
            const string record = "planner-mode";
            PlanFile mode = old.Files.FirstOrDefault(file => file.Kind == PlanFileKind.Mode && file.Bytes != null);
            if (mode == null || storage.Records.Read(record).Unreadable ||
                storage.Records.Read(record).Settled.Count != 0) return;
            string warning;
            new PlannerModeStore(ProfileStorage.CopyAt(copy)).Load(out warning);
            if (warning.StartsWith("planner-mode-ignored", StringComparison.Ordinal)) return;
            string target = storage.PathOf(PlannerModeStore.FileName);
            if (FileProbe.File(target) == PathPresence.Missing) AtomicFile.WriteNewBytes(target, mode.Bytes);
            storage.Records.Update(record, value => value.Settled.Add(mode.Sha256));
        }

        // One campaign of the old folder.
        private sealed class Campaign
        {
            private readonly ProfileStorage _storage;
            private readonly string _hash;
            private readonly string _id;
            private readonly ProfileStorage _copy;
            private readonly List<PlanFile> _casting;
            private readonly List<PlanFile> _classic;
            private readonly PlanFile _review;
            private readonly bool _convertedBefore;
            private readonly CampaignRecord _record;

            internal Campaign(ProfileStorage storage, PlanFolder old, string copy, string hash)
            {
                _storage = storage;
                _hash = hash;
                _id = old.CampaignId(hash);
                _copy = ProfileStorage.CopyAt(copy);
                _casting = old.Of(hash, PlanFileKind.Casting);
                _classic = old.Of(hash, PlanFileKind.Classic);
                _review = old.Of(hash, PlanFileKind.Review).FirstOrDefault();
                _record = storage.Records.Read(hash);
                // Traces of a casting plan whose own files are gone.
                PlanFile classicPlan = _classic.FirstOrDefault(file => file.Backup == 0);
                string archive = classicPlan == null || classicPlan.Sha256 == null ? null
                    : "kbp-casting-" + classicPlan.Sha256.Substring(0, 24);
                _convertedBefore = _casting.Count == 0 && (_review != null || old.Files.Any(file =>
                    file.Kind == PlanFileKind.Other && (file.Name.StartsWith("kingmaker-buff-planner-casting-" + hash,
                        StringComparison.OrdinalIgnoreCase) || (archive != null &&
                        file.Name.StartsWith(archive, StringComparison.OrdinalIgnoreCase)))));
            }

            // Written for every campaign before the first one is taken over.
            internal void NoteCopy(string name)
            {
                if (_record.CopyingFrom != name)
                    _storage.Records.Update(_hash, record => record.CopyingFrom = name);
            }

            internal bool IsPending
            {
                get
                {
                    return !_record.Unreadable && !(IsSettled(_record.CastingStored, _casting) &&
                        IsSettled(_record.ClassicStored, _classic));
                }
            }

            private bool IsSettled(bool stored, List<PlanFile> files)
            {
                return stored || files.Count == 0 || _record.Settled.Contains(files[0].Sha256 ?? string.Empty);
            }

            // True when something was copied into the active folder.
            internal bool TakeOver()
            {
                bool copied = TakeOverFamilies();
                if (_storage.Records.Read(_hash).CopyingFrom != null)
                    _storage.Records.Update(_hash, record => record.CopyingFrom = null);
                return copied;
            }

            private bool TakeOverFamilies()
            {
                foreach (PlanFile file in _casting.Concat(_classic))
                    if (file.Backup == 0 && file.Sha256 != null) _storage.NoteOldCopy(_hash, file.Sha256);
                bool casting = TakeOverFamily(PlanFamily.Casting, _casting);
                bool classic = TakeOverFamily(PlanFamily.Classic, _classic);
                if (_convertedBefore && !_record.CastingStored && !_record.Unreadable &&
                    !AnyStored(PlanFamily.Casting))
                {
                    // The old classic plan was already converted and the result
                    // is missing: converting it again would bring back an
                    // obsolete plan without a word.
                    _storage.Records.Update(_hash, record => record.CastingStored = true);
                }
                if (casting || classic) _storage.MarkCopied(_hash);
                return casting || classic;
            }

            private bool TakeOverFamily(PlanFamily family, List<PlanFile> files)
            {
                if (files.Count == 0) return false;
                PlanFile plan = files.FirstOrDefault(file => file.Backup == 0);
                string content = plan == null ? files[0].Sha256 : plan.Sha256;
                bool stored = family == PlanFamily.Casting ? _record.CastingStored : _record.ClassicStored;
                bool resumed = content != null && _record.Copying == Mark(family, content);
                bool settled = content != null && _record.Settled.Contains(content);
                if (stored || _record.Unreadable || settled ||
                    (AnyStored(family) && !resumed && !StoredFilesAre(family, files)))
                {
                    // From now on it is known that a plan is stored here (or
                    // was, when the player decided against this old one): its
                    // disappearance never brings the old one back.
                    if (!stored && !_record.Unreadable && (AnyStored(family) || (settled && family == PlanFamily.Casting)))
                        _storage.Records.Update(_hash, record => MarkStored(record, family));
                    NoteDifference(family, plan);
                    return false;
                }
                // The plan itself arrived before the interruption and is never
                // written again. When it is not the copy any more (edited
                // since, or another writer), the copy is shown; otherwise what
                // is still missing beside it follows.
                bool arrived = resumed && FileProbe.File(StoredPath(family, 0)) == PathPresence.Present;
                if (arrived && (plan == null || !PlanFolder.Holds(StoredPath(family, 0), plan)))
                {
                    _storage.Records.Update(_hash, record => MarkStored(record, family));
                    NoteDifference(family, plan);
                    return false;
                }
                PlanHold hold;
                List<PlanFile> accepted = Accept(family, files, out hold);
                if (hold != PlanHold.None)
                {
                    _storage.Hold(_hash, family, hold);
                    // Without its classic plan nothing may look like "no plan".
                    if (family == PlanFamily.Classic && _casting.Count == 0)
                        _storage.Hold(_hash, PlanFamily.Casting, hold);
                    Remember(_storage, _hash, family);
                    return false;
                }
                _storage.Records.Update(_hash, record => record.Copying = Mark(family, content));
                foreach (PlanFile file in accepted.OrderBy(value => value.Backup))
                    if (!arrived || FileProbe.File(StoredPath(family, file.Backup)) == PathPresence.Missing)
                        Publish(StoredPath(family, file.Backup), file);
                if (family == PlanFamily.Casting) PublishReview();
                Verify(family);
                Finish(family, content);
                if (accepted.All(file => file.Backup != 0) && plan != null) _storage.MarkRecovered(_hash);
                return true;
            }

            // An old plan that differs from the stored one is shown to the
            // player, never taken: an older planner may have written it after
            // a downgrade. The unchanged original of a finished upgrade is not
            // news.
            private void NoteDifference(PlanFamily family, PlanFile plan)
            {
                if (plan == null || plan.Sha256 == null || _record.Settled.Contains(plan.Sha256)) return;
                string stored = StoredPath(family, 0);
                if (FileProbe.File(stored) == PathPresence.Present && PlanFolder.Holds(stored, plan))
                {
                    if (!_record.Unreadable) _storage.Records.Update(_hash, record => record.Settled.Add(plan.Sha256));
                    return;
                }
                _storage.MarkDiffering(_hash);
            }

            // The files the real readers accept for this campaign, or why the
            // old plan must wait for the player.
            private List<PlanFile> Accept(PlanFamily family, List<PlanFile> files, out PlanHold hold)
            {
                hold = PlanHold.None;
                if (files.Any(file => file.Bytes == null)) { hold = PlanHold.OldCopyUnreachable; return null; }
                if (_id == null)
                {
                    hold = files.Any(file => PlanFolder.CampaignIdIn(file) != null)
                        ? PlanHold.OldCopyOtherCampaign : PlanHold.OldCopyUnreadable;
                    return null;
                }
                if (family == PlanFamily.Casting)
                {
                    CastingPlanLoadStatus status = new CastingPlanRepository(_copy).Load(_id).Status;
                    if (status != CastingPlanLoadStatus.Loaded && status != CastingPlanLoadStatus.RecoveredFromBackup)
                    {
                        hold = status == CastingPlanLoadStatus.UnsupportedSchema ? PlanHold.OldCopyNewer
                            : files.Any(file => file.Backup == 0 && IsOtherCampaign(file)) ? PlanHold.OldCopyOtherCampaign
                            : PlanHold.OldCopyUnreadable;
                        return null;
                    }
                    return files.Where(file => CastingPlanRepository.IsReadable(file.Bytes, _id)).ToList();
                }
                // Classic: a plan the classic reader refuses is not replaced
                // by one of its backups without the player.
                PlanFile plan = files.FirstOrDefault(file => file.Backup == 0);
                List<PlanFile> readable = files.Where(file => ProfileRepository.IsReadable(file.Bytes, _id)).ToList();
                if (readable.Count == 0 || (plan != null && !readable.Contains(plan)))
                {
                    hold = plan != null && ProfileRepository.IsNewer(plan.Bytes) ? PlanHold.OldCopyNewer
                        : plan != null && IsOtherCampaign(plan) ? PlanHold.OldCopyOtherCampaign
                        : PlanHold.OldCopyUnreadable;
                    return null;
                }
                return readable;
            }

            private bool IsOtherCampaign(PlanFile file)
            {
                string id = PlanFolder.CampaignIdIn(file);
                return id != null && id != _id;
            }

            // Only into an empty place: a file that appeared meanwhile wins.
            private static void Publish(string target, PlanFile file)
            {
                if (FileProbe.File(target) == PathPresence.Missing) AtomicFile.WriteNewBytes(target, file.Bytes);
                if (!PlanFolder.Holds(target, file)) throw new IOException("another-file-appeared");
            }

            private void PublishReview()
            {
                if (_review == null || _review.Bytes == null ||
                    new CastingReviewStore(_copy).Load(_id).Warning.Length != 0) return;
                string target = _storage.PathOf(_review.Name.ToLowerInvariant());
                if (FileProbe.File(target) == PathPresence.Missing) AtomicFile.WriteNewBytes(target, _review.Bytes);
            }

            // Reopened through the production readers and compared as a whole:
            // campaign, routines, castings with their IDs and options, settings.
            private void Verify(PlanFamily family)
            {
                bool same;
                if (family == PlanFamily.Casting)
                {
                    CastingPlanLoadResult stored = new CastingPlanRepository(_storage).Load(_id);
                    CastingPlanLoadResult source = new CastingPlanRepository(_copy).Load(_id);
                    same = stored.Status == source.Status && stored.Profile != null &&
                        CastingPlanRepository.TextOf(stored.Profile) == CastingPlanRepository.TextOf(source.Profile);
                }
                else
                {
                    PlanFile first = _classic.First(file => ProfileRepository.IsReadable(file.Bytes, _id));
                    same = PlanFolder.Holds(StoredPath(family, first.Backup), first);
                }
                if (!same) throw new InvalidDataException("copied-plan-differs");
            }

            private void Finish(PlanFamily family, string content)
            {
                _storage.Records.Update(_hash, record =>
                {
                    MarkStored(record, family);
                    record.Settled.Add(content);
                });
            }

            private static void MarkStored(CampaignRecord record, PlanFamily family)
            {
                record.Copying = null;
                if (family == PlanFamily.Casting)
                {
                    record.CastingStored = true;
                    record.CastingHeld = false;
                }
                else
                {
                    record.ClassicStored = true;
                    record.ClassicHeld = false;
                }
            }

            private static string Mark(PlanFamily family, string content) { return family + ":" + content; }

            private string StoredPath(PlanFamily family, int backup)
            {
                return _storage.PathOf("kingmaker-buff-planner-" + (family == PlanFamily.Casting ? "casting-" : string.Empty) +
                    _hash + ".json" + (backup == 0 ? string.Empty : ".bak" + backup));
            }

            private bool AnyStored(PlanFamily family)
            {
                return Enumerable.Range(0, 4).Any(backup =>
                    FileProbe.File(StoredPath(family, backup)) != PathPresence.Missing);
            }

            private bool StoredFilesAre(PlanFamily family, List<PlanFile> files)
            {
                return Enumerable.Range(0, 4).All(backup =>
                {
                    string path = StoredPath(family, backup);
                    PathPresence presence = FileProbe.File(path);
                    if (presence == PathPresence.Missing) return true;
                    PlanFile file = files.FirstOrDefault(value => value.Backup == backup);
                    return presence == PathPresence.Present && file != null && file.Bytes != null &&
                        PlanFolder.Holds(path, file);
                });
            }
        }
    }
}
