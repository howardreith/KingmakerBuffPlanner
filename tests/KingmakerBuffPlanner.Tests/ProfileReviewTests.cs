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
            late.Save(late.Load(PartyCampaign).Profile);
            Expect(late.LastSaveRefusal == null, "after loading again: " + late.LastSaveRefusal);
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
            foreach (string point in new[] { "arrived", "half", "half-without-copy", "nothing-before" })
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
                record["replacing"] = Hashing.Sha256(plan);
                record["replacedCopy"] = copy;
                record["castingStored"] = point != "nothing-before";
                File.WriteAllText(recordPath, record.ToString());
                if (point == "nothing-before") File.Delete(plan);
                else if (point != "arrived") File.Copy(Path.Combine(game.Recovery, copy, "UserSettings", Path.GetFileName(plan)), plan, true);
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
