using System;
using System.IO;
using System.Linq;
using System.Threading;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Infrastructure;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.UI;
using Newtonsoft.Json.Linq;

namespace KingmakerBuffPlanner.Tests
{
    // The findings of the independent review of the storage change: each
    // sequence lost a plan, a backup or a decision before its fix.
    internal static partial class Program
    {
        private static void RunProfileReviewTests()
        {
            string root = Path.Combine(Path.GetTempPath(), "kbpr-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(root);
            try
            {
                Run("profile-review-locked-plan-is-not-replaced-by-its-backup", () => TestReviewLocked(root));
                Run("profile-review-two-writers-cannot-both-win", () => TestReviewTwoWriters(root));
                Run("profile-review-failed-saves-keep-the-backups", () => TestReviewFailedSaves(root));
                Run("profile-review-damaged-backup-costs-no-good-one", () => TestReviewDamagedBackup(root));
                Run("profile-review-classic-plan-changed-elsewhere", () => TestReviewClassic(root));
                Run("profile-review-question-names-the-plan-it-replaces", () => TestReviewQuestion(root));
                Run("profile-review-held-plan-is-remembered", () => TestReviewHeld(root));
                Run("profile-review-rejected-old-plan-stays-rejected", () => TestReviewRejected(root));
                Run("profile-review-adopted-work-stays-blocked", () => TestReviewAdopted(root));
                Run("profile-review-interrupted-copy-gets-its-backups", () => TestReviewSiblings(root));
                Run("profile-review-unrecorded-decision-is-not-done", () => TestReviewUnrecorded(root));
                Run("profile-review-interrupted-replacement-is-finished-or-undone", () => TestReviewReplacement(root));
                Run("profile-review-undo-leaves-another-writers-file", () => TestReviewUndo(root));
                Run("profile-review-busy-campaign-is-not-written", () => TestReviewBusy(root));
                Run("profile-review-second-save-before-the-replacement", () => TestReviewReplacedMeanwhile(root));
                Run("profile-review-open-exchange-blocks-every-writer", () => TestReviewOpenExchange(root));
                Run("profile-review-blocked-session-stays-blocked", () => TestReviewBlocked(root));
                Run("profile-review-interrupted-upgrade-without-its-old-folder", () => TestReviewUpgradeResumed(root));
                Run("profile-review-rotation-can-be-repeated", () => TestReviewRotation(root));
                Run("profile-review-locked-backup-loses-no-revision", () => TestReviewLockedBackup(root));
                Run("profile-review-plan-moved-aside-can-be-saved", () => TestReviewMovedAside(root));
                Run("profile-review-classic-warning-names-no-folder", () => TestReviewPrivacy(root));
            }
            finally { Directory.Delete(root, true); }
        }

        private static void Toggle(CastingWorkspaceSession session)
        {
            session.SetExecutionMode(session.ExecutionMode == "instant" ? "animated" : "instant");
        }

        private static void TestReviewLocked(string root)
        {
            Install game = new Install(root, "locked-plan");
            var repository = new CastingPlanRepository(game.Start());
            repository.Save(CastingPlanProfile.FromDocument(UpgradeDocument()));
            repository.Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            string before = Hashing.Sha256(plan);
            CastingWorkspaceSession session;
            using (new FileStream(plan, FileMode.Open, FileAccess.Read, FileShare.None)) session = game.Open();
            Expect(session.LoadStatus == CastingPlanLoadStatus.RecoveredFromBackup, "load: " + session.LoadStatus);
            Toggle(session);
            Expect(Hashing.Sha256(plan) == before && session.FooterSaveState.StartsWith("save-refused", StringComparison.Ordinal),
                "the newer plan was replaced: " + session.FooterSaveState);
            var adopted = new CastingWorkspaceSession(game.Start(), PartyCampaign, recovery: session.CaptureRecovery());
            Expect(Hashing.Sha256(plan) == before, "adopted work replaced the newer plan: " + adopted.FooterSaveState);
            session.Reload();
            Expect(session.Document.Castings.Count == 45 && session.FooterSaveState == "saved", "reload: " + session.FooterSaveState);
        }

        private static void TestReviewTwoWriters(string root)
        {
            Install game = new Install(root, "writers");
            ProfileStorage storage = game.Start();
            new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            for (int round = 0; round < 25; round++)
            {
                var writers = new[] { new CastingPlanRepository(storage), new CastingPlanRepository(storage) };
                CastingPlanProfile[] plans = writers.Select(writer => writer.Load(PartyCampaign).Profile).ToArray();
                for (int index = 0; index < 2; index++) plans[index].Ui.Scale = 1 + (index + 1) * 0.01f + round * 0.001f;
                int saved = 0;
                using (var together = new Barrier(2))
                {
                    Thread[] threads = Enumerable.Range(0, 2).Select(index => new Thread(() =>
                    {
                        together.SignalAndWait();
                        try { writers[index].Save(plans[index]); Interlocked.Increment(ref saved); }
                        catch (Exception) { /* The refused writer. */ }
                    })).ToArray();
                    foreach (Thread thread in threads) thread.Start();
                    foreach (Thread thread in threads) thread.Join();
                }
                Expect(saved == 1, "round " + round + ": " + saved + " writers saved over the same plan");
            }
        }

        private static void TestReviewFailedSaves(string root)
        {
            Install game = new Install(root, "failed-saves");
            CastingWorkspaceSession session = game.Open();
            new CastingPlanRepository(game.Start()).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            session.Reload();
            new CastingPlanRepository(game.Start()).Save(CastingPlanProfile.FromDocument(
                new CastingPlanDocument(PartyCampaign, CapitalDocument().Routines, new PlannedCasting[0])));
            session.Reload();
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            string stored = Contents(game.Stored);
            using (new FileStream(plan, FileMode.Open, FileAccess.Read, FileShare.Read))
                for (int edit = 0; edit < 4; edit++)
                {
                    Toggle(session);
                    Expect(!session.FooterSaveState.StartsWith("saved", StringComparison.Ordinal), session.FooterSaveState);
                }
            Expect(Contents(game.Stored) == stored, "failed saves changed the stored files");
            Toggle(session);
            Expect(session.FooterSaveState == "saved" && Enumerable.Range(1, 3).Any(index => File.Exists(plan + ".bak" + index) &&
                JObject.Parse(File.ReadAllText(plan + ".bak" + index))["castings"].Count() == 45), "the full plan is gone");
        }

        private static void TestReviewDamagedBackup(string root)
        {
            Install game = new Install(root, "damaged-backup").With("0.6.26");
            game.Start();
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            File.Copy(plan, plan + ".bak2", true);
            File.Copy(plan, plan + ".bak3", true);
            File.AppendAllText(plan + ".bak3", " ");
            File.WriteAllText(plan + ".bak1", "{ damaged");
            string last = Hashing.Sha256(plan + ".bak3");
            CastingWorkspaceSession session = game.Open();
            Toggle(session);
            Expect(session.FooterSaveState == "saved" && Hashing.Sha256(plan + ".bak3") == last, "the oldest good backup was dropped");
        }

        private static void TestReviewClassic(string root)
        {
            Install game = new Install(root, "classic-writers");
            ProfileStorage storage = game.Start();
            string plan = PlanFileOf(game.Stored, PartyCampaign, true);
            new ProfileRepository(storage).Save(UpgradeClassic(PartyCampaign));
            var first = new ProfileRepository(storage);
            BuffPlannerProfile mine = first.Load(PartyCampaign).Profile;
            var second = new ProfileRepository(storage);
            BuffPlannerProfile theirs = second.Load(PartyCampaign).Profile;
            theirs.Ui.Scale = 1.25f;
            second.Save(theirs);
            string before = Hashing.Sha256(plan);
            first.Save(mine);
            Expect(first.LastSaveRefusal != null && Hashing.Sha256(plan) == before, "another writer's classic plan was replaced");
            // Opened while locked: what was shown is not the stored plan.
            var late = new ProfileRepository(storage);
            BuffPlannerProfile shown;
            using (new FileStream(plan, FileMode.Open, FileAccess.Read, FileShare.None)) shown = late.Load(PartyCampaign).Profile;
            late.Save(shown);
            Expect(late.LastSaveRefusal != null && Hashing.Sha256(plan) == before, "a locked classic plan was replaced");
            BuffPlannerProfile open = late.Load(PartyCampaign).Profile;
            late.Save(open);
            Expect(late.LastSaveRefusal == null, "after loading again: " + late.LastSaveRefusal);
            // The complete plan that is open may be written again.
            foreach (string path in Directory.GetFiles(game.Stored, Path.GetFileName(plan) + "*")) File.Delete(path);
            late.Save(open);
            Expect(late.LastSaveRefusal == null && File.Exists(plan), "the open plan cannot be saved again: " + late.LastSaveRefusal);
            // A default shown for a damaged plan may not.
            File.WriteAllText(plan, "{ damaged");
            BuffPlannerProfile shownDefault = late.Load(PartyCampaign).Profile;
            File.Delete(plan);
            late.Save(shownDefault);
            Expect(late.LastSaveRefusal != null && !File.Exists(plan), "a default was saved for a plan that is gone");
            Expect(PersistenceMessages.ForClassicSaveRefusal("classic-plan-busy:backups") == PlannerText.Get("persistence.classic.saveBusy"),
                "a busy file must not ask to close the planner");
        }

        private static void TestReviewQuestion(string root)
        {
            Install game = new Install(root, "question");
            ProfileStorage storage = game.Start();
            StoredPlansPanel panel = game.Panel(storage);
            var session = new CastingWorkspaceSession(storage, PartyCampaign);
            Expect(session.AuthoringForTests.AddCasting(PartyCasting("first", "unit-bard", "unit-bard")).Applied, "first");
            panel.Show();
            panel.AskNew();
            Expect(panel.Question.Contains("1 castings"), "the question names an old plan: " + panel.Question);
            Expect(session.AuthoringForTests.AddCasting(PlannedCasting.WithOrder(
                PartyCasting("second", "unit-bard", "unit-bard"), 1)).Applied, "second");
            string before = Hashing.Sha256(PlanFileOf(game.Stored, PartyCampaign));
            Expect(!panel.Confirm() && Hashing.Sha256(PlanFileOf(game.Stored, PartyCampaign)) == before,
                "another plan than the named one was replaced");
            panel.AskNew();
            Expect(panel.Question.Contains("2 castings") && panel.Confirm(), "asked again: " + panel.Message);
        }

        private static void TestReviewHeld(string root)
        {
            Install game = new Install(root, "held").With("0.6.26");
            Expect(File.Exists(PlanFileOf(game.Old, OtherCampaign, true)), "the fixture has no classic plan");
            using (new FileStream(PlanFileOf(game.Old, OtherCampaign), FileMode.Open, FileAccess.Read, FileShare.None)) game.Start();
            game.ReplaceModFolder();
            CastingWorkspaceSession session = game.Open(OtherCampaign);
            Expect(session.StorageHold == PlanHold.EarlierPlanMissing && !session.MigrationStatus.HasValue,
                "the obsolete classic plan came back: " + session.LoadStatus + ";" + session.MigrationStatus);
            // While the old folder is still there, the next start finishes.
            game = new Install(root, "held-then-free").With("0.6.26");
            using (new FileStream(PlanFileOf(game.Old, OtherCampaign), FileMode.Open, FileAccess.Read, FileShare.None)) game.Start();
            session = game.Open(OtherCampaign);
            Expect(session.StorageHold == PlanHold.None && session.Document.Castings.Count == 3, "not finished: " + session.StorageHold);
        }

        private static void TestReviewRejected(string root)
        {
            foreach (bool keep in new[] { true, false })
            {
                Install game = new Install(root, "rejected").With("0.6.26");
                new CastingPlanRepository(ProfileStorage.Sandbox(game.Planner)).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
                StoredPlansPanel panel = game.Panel(game.Start());
                Expect(panel.OffersKeep, "no difference was shown");
                if (keep) panel.Keep();
                foreach (string path in Directory.GetFiles(game.Stored, "*casting*")) File.Delete(path);
                CastingWorkspaceSession session = game.Open();
                Expect(session.StorageHold == PlanHold.EarlierPlanMissing && session.Document.Castings.Count == 0,
                    (keep ? "the rejected" : "the differing") + " old plan came back: " + session.LoadStatus);
            }
        }

        private static void TestReviewAdopted(string root)
        {
            Install game = new Install(root, "adopted").With("0.0.19");
            File.Delete(PlanFileOf(game.Old, PartyCampaign, true));
            CastingWorkspaceSession session = game.Open();
            Expect(session.SavesRefused && session.StorageHold == PlanHold.OnlyBackupsLeft, "not held: " + session.StorageHold);
            Toggle(session);
            var adopted = new CastingWorkspaceSession(game.Start(), PartyCampaign, null, Install.Groupings,
                recovery: session.CaptureRecovery());
            Toggle(adopted);
            Expect(!File.Exists(PlanFileOf(game.Stored, PartyCampaign)) && adopted.SavesRefused && adopted.LegacyImportBlocked &&
                adopted.StorageHold == PlanHold.OnlyBackupsLeft, "an empty plan was saved for a held one: " + adopted.LoadStatus);
        }

        private static void TestReviewSiblings(string root)
        {
            Install whole = new Install(root, "siblings-reference").With("0.6.26");
            whole.Start();
            Install game = new Install(root, "siblings").With("0.6.26");
            CopyFolder(whole.Planner, game.Planner);
            string hash = CastingPlanRepository.CampaignHashFor(PartyCampaign);
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            File.WriteAllText(Path.Combine(game.Planner, "State", hash + ".json"), new JObject { { "schemaVersion", 1 },
                { "castingStored", false }, { "classicStored", false }, { "copying", "Casting:" + Hashing.Sha256(plan) },
                { "settledCopies", new JArray() } }.ToString());
            string[] siblings = Directory.GetFiles(game.Stored, "*" + hash + "*").Where(path => path != plan).ToArray();
            Expect(siblings.Length != 0, "the fixture has no backups");
            foreach (string path in siblings) File.Delete(path);
            game.Start();
            Expect(Contents(game.Stored) == Contents(whole.Stored), "backups or review were left out");
        }

        private static void TestReviewUnrecorded(string root)
        {
            Install game = new Install(root, "unrecorded").With("0.6.26");
            game.Start();
            Expect(new CastingWorkspaceSession(game.Mod, PartyCampaign).AuthoringForTests.AddCasting(PlannedCasting.WithOrder(
                PartyCasting("older-release", "unit-bard", "unit-bard"), 45)).Applied, "older edit");
            StoredPlansPanel panel = game.Panel(game.Start());
            string record = Path.Combine(game.Planner, "State", CastingPlanRepository.CampaignHashFor(PartyCampaign) + ".json");
            using (new FileStream(record, FileMode.Open, FileAccess.Read, FileShare.Read)) panel.Keep();
            Expect(panel.OffersKeep && panel.Message != PlannerText.Get("storage.done.keep"), "an unrecorded decision was called done");
            panel.Keep();
            Expect(!panel.OffersKeep && panel.Message == PlannerText.Get("storage.done.keep"), "retry: " + panel.Message);
        }

        // The game stops while a confirmed copy replaces the stored plan.
        private static void TestReviewReplacement(string root)
        {
            foreach (string point in new[] { "arrived", "half", "half-same-plan", "restored-by-hand", "half-without-copy",
                "nothing-before" })
            {
                Install game = new Install(root, "replacement-" + point);
                ProfileStorage storage = game.Start();
                if (point != "nothing-before")
                {
                    new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(UpgradeDocument()));
                    new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
                }
                string before = Contents(game.Stored);
                string plan = PlanFileOf(game.Stored, PartyCampaign);
                CopyFolder(UpgradeFixture("0.6.26"), game.Import);
                StoredPlansPanel panel = game.Panel(storage);
                panel.Choose(panel.Candidates.Single(value => value.Imported));
                Expect(panel.Confirm(), panel.Message);
                // The record as it was while the files were exchanged.
                string recordPath = Path.Combine(game.Planner, "State", CastingPlanRepository.CampaignHashFor(PartyCampaign) + ".json");
                JObject record = JObject.Parse(File.ReadAllText(recordPath));
                string copy = Directory.GetDirectories(game.Recovery).Select(Path.GetFileName)
                    .SingleOrDefault(name => name.StartsWith("replaced-", StringComparison.Ordinal));
                Expect((copy == null) == (point == "nothing-before"), "the earlier files were not kept");
                record["replacingFiles"] = new JArray(Directory.GetFiles(game.Stored, "*" +
                    CastingPlanRepository.CampaignHashFor(PartyCampaign) + "*").Select(path =>
                    (object)(Path.GetFileName(path) + ":" + Hashing.Sha256(path))).ToArray());
                record["replacing"] = Hashing.Sha256(plan);
                record["replacedCopy"] = copy;
                record["castingStored"] = point != "nothing-before";
                File.WriteAllText(recordPath, record.ToString());
                if (point == "nothing-before") File.Delete(plan);
                else if (point != "arrived") File.Copy(Path.Combine(game.Recovery, copy, "UserSettings", Path.GetFileName(plan)), plan, true);
                // The new plan alone is not the whole exchange.
                if (point == "half-same-plan")
                {
                    record["replacing"] = Hashing.Sha256(plan);
                    JArray files = (JArray)record["replacingFiles"];
                    files.Remove(files.First(value => ((string)value).StartsWith(Path.GetFileName(plan) + ":", StringComparison.Ordinal)));
                    files.Add(Path.GetFileName(plan) + ":" + Hashing.Sha256(plan));
                    File.WriteAllText(recordPath, record.ToString());
                    File.Delete(plan + ".bak1");
                }
                // The player puts a file of the exchange where it was not written.
                if (point == "restored-by-hand") File.Copy(plan + ".bak1", plan, true);
                string between = Contents(game.Stored);
                if (point == "half-without-copy") Directory.Delete(Path.Combine(game.Recovery, copy), true);
                storage = game.Start();
                var session = new CastingWorkspaceSession(storage, PartyCampaign);
                Toggle(session);
                Toggle(session);
                switch (point)
                {
                    case "arrived":
                        Expect(session.Document.Castings.Count == 52 && !session.SavesRefused, "not completed: " + session.LoadStatus);
                        break;
                    case "half-same-plan":
                        Expect(session.Document.Castings.Count == 45 && File.Exists(plan + ".bak1"), "called complete without its backups");
                        break;
                    case "half":
                        Expect(session.Document.Castings.Count == 45 && !session.SavesRefused, "not undone: " + session.LoadStatus);
                        Expect(before.Split('\n').All(file => SomeCopyIs(game.Planner, file.Substring(file.IndexOf('=') + 1))), "an earlier file is gone");
                        break;
                    case "nothing-before":
                        Expect(session.LoadStatus == CastingPlanLoadStatus.Loaded && session.Document.Castings.Count == 0,
                            "half a copy was used: " + session.LoadStatus + session.Document.Castings.Count);
                        break;
                    default:
                        Expect(session.StorageHold == PlanHold.ReplacementUnfinished && session.SavesRefused && Contents(game.Stored) == between,
                            "a mixed state was used: " + session.LoadStatus);
                        panel = game.Panel(storage);
                        Expect(panel.Current == PlannerText.Get("storage.hold.unfinished"), panel.Current);
                        panel.Choose(panel.Candidates.First(value => value.Castings == 52));
                        Expect(panel.Confirm() && game.Open().Document.Castings.Count == 52, "no way forward: " + panel.Message);
                        break;
                }
                JObject after = JObject.Parse(File.ReadAllText(recordPath));
                Expect(after.Value<string>("replacing") == null, point + ": the record still waits");
            }
        }

        // The replacement fails at its last step while somebody else has put
        // a backup in place of the one it wrote.
        private static void TestReviewUndo(string root)
        {
            Install game = new Install(root, "undo");
            ProfileStorage storage = game.Start();
            new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            string stored = Hashing.Sha256(plan);
            CopyFolder(UpgradeFixture("0.6.26"), game.Import);
            StoredPlansPanel panel = game.Panel(storage);
            panel.Choose(panel.Candidates.Single(value => value.Imported));
            string theirs = Path.Combine(game.Stored, "kingmaker-buff-planner-review-" +
                CastingPlanRepository.CampaignHashFor(PartyCampaign) + ".json");
            using (var watcher = new FileSystemWatcher(game.Stored, Path.GetFileName(plan) + ".bak1"))
            using (new FileStream(plan, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var seen = new ManualResetEvent(false);
                watcher.Renamed += (sender, change) => seen.Set();
                watcher.EnableRaisingEvents = true;
                Expect(!panel.Confirm(), "a failed replacement was reported as done");
                Expect(seen.WaitOne(5000), "the replacement never began");
            }
            Expect(Hashing.Sha256(plan) == stored && !File.Exists(plan + ".bak1") && !File.Exists(theirs), "not undone");
            // The same undo with a file it did not write.
            var written = new System.Collections.Generic.Dictionary<string, string> { { Path.GetFileName(plan) + ".bak1", "content it wrote" } };
            File.Copy(plan, plan + ".bak1");
            typeof(ProfileRecovery).GetMethod("Restore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                .Invoke(null, new object[] { game.Stored, CastingPlanRepository.CampaignHashFor(PartyCampaign), new PlanFile[0], written });
            Expect(File.Exists(plan) && File.Exists(plan + ".bak1"), "another writer's file was deleted");
        }

        private static void TestReviewBusy(string root)
        {
            Install game = new Install(root, "busy");
            ProfileStorage storage = game.Start();
            var session = new CastingWorkspaceSession(storage, PartyCampaign);
            Toggle(session);
            CopyFolder(UpgradeFixture("0.6.26"), game.Import);
            StoredPlansPanel panel = game.Panel(storage);
            string before = Contents(game.Stored);
            using (game.Start().Exclusive(CastingPlanRepository.CampaignHashFor(PartyCampaign)))
            {
                Toggle(session);
                Expect(session.FooterSaveState.StartsWith("save-failed", StringComparison.Ordinal), session.FooterSaveState);
                panel.Choose(panel.Candidates.Single(value => value.Imported));
                Expect(!panel.Confirm(), "replaced while another game writes");
            }
            Expect(Contents(game.Stored) == before, "a busy campaign was written");
            Expect(session.RetryFailedSave() && Directory.GetFiles(game.Stored, "*.lock").Length == 0, "after the other writer: " + session.FooterSaveState);
        }

        // Another game saves after the answer and before the exchange.
        private static void TestReviewReplacedMeanwhile(string root)
        {
            Install game = new Install(root, "meanwhile");
            ProfileStorage storage = game.Start();
            new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(UpgradeDocument()));
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            string saved = null;
            var panel = new StoredPlansPanel(storage, () => PartyCampaign, null, () =>
            {
                // Asked for after the panel compared the stored plan.
                var other = new CastingPlanRepository(storage);
                other.Load(PartyCampaign);
                other.Save(CastingPlanProfile.FromDocument(CapitalDocument()));
                saved = Hashing.Sha256(plan);
                return null;
            }, null, null);
            panel.Show();
            panel.AskNew();
            Expect(!panel.Confirm() && Hashing.Sha256(plan) == saved, "a plan the question did not name was replaced");
        }

        // A game stopped in the middle of an exchange; a second one still
        // runs with the plan from before, and somebody else changes a file.
        private static void TestReviewOpenExchange(string root)
        {
            Install game = new Install(root, "exchange");
            ProfileStorage storage = game.Start();
            new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            CastingWorkspaceSession second = game.Open();
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            string recordPath = Path.Combine(game.Planner, "State", CastingPlanRepository.CampaignHashFor(PartyCampaign) + ".json");
            string copy = Path.GetFileName(Path.GetDirectoryName(PlanFolder.Preserve(storage, "replaced",
                PlanFolder.Read(game.Stored, CastingPlanRepository.CampaignHashFor(PartyCampaign)).Files)));
            JObject record = JObject.Parse(File.ReadAllText(recordPath));
            record["replacing"] = new string('a', 64);
            record["replacedCopy"] = copy;
            File.WriteAllText(recordPath, record.ToString());
            string before = Hashing.Sha256(plan);
            Toggle(second);
            Expect(Hashing.Sha256(plan) == before && second.FooterSaveState.StartsWith("save-refused", StringComparison.Ordinal),
                "saved into an open exchange: " + second.FooterSaveState);
            // Content of neither side: the player's newer work, not undone.
            CastingPlanProfile newer = CastingPlanProfile.FromDocument(UpgradeDocument());
            File.WriteAllText(plan, CastingPlanRepository.TextOf(newer));
            before = Hashing.Sha256(plan);
            storage = game.Start();
            Expect(Hashing.Sha256(plan) == before, "newer work was undone");
            StoredPlansPanel panel = game.Panel(storage);
            Expect(panel.Current == PlannerText.Get("storage.hold.unfinished"), panel.Current);
            panel.Choose(panel.Candidates.First(value => value.Castings == newer.Castings.Count));
            Expect(panel.Confirm() && game.Open().Document.Castings.Count == newer.Castings.Count, "no way forward: " + panel.Message);
        }

        private static void TestReviewBlocked(string root)
        {
            Install game = new Install(root, "blocked");
            ProfileStorage storage = game.Start();
            for (int save = 0; save < 2; save++)
                new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            File.Delete(plan);
            CastingWorkspaceSession session;
            using (new FileStream(plan + ".bak1", FileMode.Open, FileAccess.Read, FileShare.None)) session = game.Open();
            Expect(session.PersistenceBlocked, "not blocked: " + session.LoadStatus);
            Toggle(session);
            var adopted = new CastingWorkspaceSession(game.Start(), PartyCampaign, recovery: session.CaptureRecovery());
            Toggle(adopted);
            Expect(!File.Exists(plan), "an empty plan was saved beside the only backup");
            adopted.Reload();
            Expect(adopted.Document.Castings.Count == 45 && !adopted.SavesRefused, "reload: " + adopted.LoadStatus);
        }

        // The game stops during the first start, and the mod folder is
        // replaced before the next one.
        private static void TestReviewUpgradeResumed(string root)
        {
            Install whole = new Install(root, "resumed-reference").With("0.6.26");
            whole.Start();
            string hash = CastingPlanRepository.CampaignHashFor(PartyCampaign);
            string content = Hashing.Sha256(PlanFileOf(whole.Old, PartyCampaign));
            string copy = Path.GetFileName(Directory.GetDirectories(whole.Recovery).Single());
            foreach (string point in new[] { "marked", "plan-stored", "copy-lost" })
            {
                Install game = new Install(root, "resumed-" + point);
                CopyFolder(whole.Planner, game.Planner);
                string plan = PlanFileOf(game.Stored, PartyCampaign);
                File.WriteAllText(Path.Combine(game.Planner, "State", hash + ".json"), new JObject { { "schemaVersion", 1 },
                    { "castingStored", false }, { "classicStored", false }, { "copying", "Casting:" + content },
                    { "copyingFrom", copy }, { "settledCopies", new JArray() } }.ToString());
                foreach (string path in Directory.GetFiles(game.Stored, "*" + hash + "*"))
                    if (path != plan || point != "plan-stored") File.Delete(path);
                if (point == "copy-lost") Directory.Delete(game.Recovery, true);
                CastingWorkspaceSession session = game.Open();
                if (point == "copy-lost") Expect(session.SavesRefused && session.StorageHold != PlanHold.None, "a lost plan looks new");
                else Expect(Contents(game.Stored) == Contents(whole.Stored) && session.Document.Castings.Count == 52,
                    point + ": not resumed: " + session.LoadStatus);
            }
            // Stopped before the first campaign: every campaign is known.
            Install early = new Install(root, "resumed-early");
            CopyFolder(whole.Recovery, early.Recovery);
            foreach (string campaign in new[] { PartyCampaign, OtherCampaign })
            {
                Directory.CreateDirectory(Path.Combine(early.Planner, "State"));
                File.WriteAllText(Path.Combine(early.Planner, "State", CastingPlanRepository.CampaignHashFor(campaign) + ".json"),
                    new JObject { { "schemaVersion", 1 }, { "copyingFrom", copy }, { "settledCopies", new JArray() } }.ToString());
            }
            Expect(early.Open().Document.Castings.Count == 52 && early.Open(OtherCampaign).Document.Castings.Count == 3, "early: not resumed");
            // Stopped right after the copy: nothing is known but the copy.
            Install first = new Install(root, "resumed-first");
            CopyFolder(whole.Recovery, first.Recovery);
            Directory.CreateDirectory(Path.Combine(first.Planner, "State"));
            File.WriteAllText(Path.Combine(first.Planner, "State", "upgrade.json"),
                new JObject { { "schemaVersion", 1 }, { "copyingFrom", copy }, { "settledCopies", new JArray() } }.ToString());
            first.Start();
            Expect(Contents(first.Stored) == Contents(whole.Stored), "first: not resumed");
            string settled = Contents(first.Planner);
            first.Start();
            Expect(Contents(first.Planner) == settled, "resumed twice");
        }

        private static void TestReviewRotation(string root)
        {
            Install game = new Install(root, "rotation");
            ProfileStorage storage = game.Start();
            var repository = new CastingPlanRepository(storage);
            var contents = new System.Collections.Generic.List<string>();
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            CastingPlanProfile profile = CastingPlanProfile.FromDocument(CapitalDocument());
            for (int save = 0; save < 5; save++)
            {
                profile.Ui.Scale = 1 + save * 0.1f;
                repository.Save(profile);
                contents.Add(Hashing.Sha256(plan));
            }
            Func<string> chain = () => string.Join(",", Enumerable.Range(0, 4).Select(index => contents.IndexOf(
                Hashing.Sha256(plan + (index == 0 ? "" : ".bak" + index))).ToString()).ToArray());
            Expect(chain() == "4,3,2,1" && !File.Exists(plan + ".prev"), "chain: " + chain());
            // Stopped after each step of a rotation: the next save goes on.
            string kept = Path.Combine(game.Base, "kept");
            CopyFolder(game.Stored, kept);
            for (int step = 0; step < 5; step++)
            {
                Directory.Delete(game.Stored, true);
                CopyFolder(kept, game.Stored);
                // Plan 4 is stored, 3 waits, 2 and 1 and 0 are the backups.
                File.Move(plan + ".bak1", plan + ".prev");
                File.Move(plan + ".bak2", plan + ".bak1");
                File.Move(plan + ".bak3", plan + ".bak2");
                if (step == 2) File.Move(plan + ".bak2", plan + ".bak3");
                if (step == 3)
                {
                    File.Move(plan + ".bak2", plan + ".bak3");
                    File.Move(plan + ".bak1", plan + ".bak2");
                }
                profile.Ui.Scale = 2;
                var later = new CastingPlanRepository(storage);
                later.Load(PartyCampaign);
                // The waiting plan can be read but not moved for a while.
                if (step == 4)
                    using (new FileStream(plan + ".prev", FileMode.Open, FileAccess.Read, FileShare.Read))
                        try { later.Save(profile); }
                        catch (IOException) { /* Refused until it can move. */ }
                later.Save(profile);
                if (contents.Count == 5) contents.Add(Hashing.Sha256(plan));
                Expect(chain() == "5,4,3,2" && !File.Exists(plan + ".prev"), "after step " + step + ": " + chain());
            }
        }

        private static void TestReviewLockedBackup(string root)
        {
            Install game = new Install(root, "locked-backup");
            ProfileStorage storage = game.Start();
            for (int save = 0; save < 2; save++)
                new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            CastingWorkspaceSession session = game.Open();
            string stored;
            using (new FileStream(plan + ".bak1", FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Toggle(session);
                stored = Hashing.Sha256(plan);
                Toggle(session);
                Toggle(session);
                Toggle(session);
                Expect(SomeCopyIs(game.Stored, stored), "a saved revision is nowhere any more");
                // No exchange either while an older plan still waits.
                CopyFolder(UpgradeFixture("0.6.26"), game.Import);
                StoredPlansPanel panel = game.Panel(storage);
                panel.Choose(panel.Candidates.First(value => value.Imported));
                Expect(!panel.Confirm(), "replaced beside a waiting plan");
            }
            Expect(session.RetryFailedSave() && !File.Exists(plan + ".prev") && SomeCopyIs(game.Stored, stored), "retry: " + session.FooterSaveState);
        }

        // The advice for a plan that cannot be opened: move it aside.
        private static void TestReviewMovedAside(string root)
        {
            Install game = new Install(root, "moved-aside");
            ProfileStorage storage = game.Start();
            for (int save = 0; save < 2; save++)
                new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            CastingWorkspaceSession session;
            using (new FileStream(plan, FileMode.Open, FileAccess.Read, FileShare.None)) session = game.Open();
            File.Move(plan, Path.Combine(game.Base, "aside.json"));
            Toggle(session);
            Expect(session.FooterSaveState == "saved" && File.Exists(plan), "the backup cannot be saved: " + session.FooterSaveState);
        }

        private static void TestReviewPrivacy(string root)
        {
            Install game = new Install(root, "privacy");
            ProfileStorage storage = game.Start();
            var repository = new ProfileRepository(storage);
            repository.Save(UpgradeClassic(PartyCampaign));
            string plan = PlanFileOf(game.Stored, PartyCampaign, true);
            using (new FileStream(plan, FileMode.Open, FileAccess.Read, FileShare.None))
                Expect(!repository.Load(PartyCampaign).Warning.Contains(game.Base), repository.Load(PartyCampaign).Warning);
            File.WriteAllText(plan, File.ReadAllText(plan).Replace("\"schemaVersion\": ", "\"schemaVersion\": \"private words\", \"x\": "));
            ProfileLoadResult loaded = repository.Load(PartyCampaign);
            repository.Save(loaded.Profile);
            Expect(loaded.Warning.Length != 0 && !loaded.Warning.Contains("private words") &&
                !repository.LastSaveRefusal.Contains("private words"), loaded.Warning + repository.LastSaveRefusal);
        }
    }
}
