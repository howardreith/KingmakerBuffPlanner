using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Infrastructure;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KingmakerBuffPlanner.Tests
{
    internal static partial class Program
    {
        private static void RunProfileUpgradeTests()
        {
            // A short folder of their own: the layouts are as deep as a real
            // installation and must fit the classic 260-character limit.
            string root = Path.Combine(Path.GetTempPath(), "kbpu-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(root);
            try
            {
                Run("profile-upgrade-casting-plans-survive-a-replaced-mod-folder", () => TestUpgradeCasting(root));
                Run("profile-upgrade-from-0.0.19-survives-a-replaced-mod-folder", () => TestUpgradeClassic(root));
                Run("profile-upgrade-capital-round-trip", () => TestUpgradeCapital(root));
                Run("profile-upgrade-cleared-plan-stays-cleared", () => TestUpgradeCleared(root));
                Run("profile-upgrade-import-after-a-lost-folder", () => TestUpgradeImport(root));
                Run("profile-upgrade-older-planner-wrote-again", () => TestUpgradeDowngrade(root));
                Run("profile-upgrade-stored-plan-gone-is-not-reimported", () => TestUpgradeStoredPlanGone(root));
                Run("profile-upgrade-unusable-old-plans-are-held", () => TestUpgradeUnusable(root));
                Run("profile-upgrade-old-folder-unreachable", () => TestUpgradeUnreachable(root));
                Run("profile-upgrade-interrupted-copies-are-finished", () => TestUpgradeInterrupted(root));
                Run("profile-upgrade-competing-writers", () => TestUpgradeCompeting(root));
                Run("profile-upgrade-failed-replacement-restores", () => TestUpgradeFailedReplacement(root));
                Run("profile-upgrade-installer-layouts", () => TestUpgradeInstallers(root));
                Run("profile-isolation-test-runs-never-touch-player-plans", () => TestIsolation(root));
                Run("profile-isolation-one-storage-for-all-production-code", TestOneStorage);
                Run("profile-storage-unavailable-is-visible", () => TestUnavailableStorage(root));
            }
            finally { Directory.Delete(root, true); }
        }

        private static int _installs;

        // A game folder with an installed mod, and the user's data folder
        // beside it (here with non-ASCII names, as on many players' disks).
        private sealed class Install
        {
            internal Install(string root, string name)
            {
                Base = Path.Combine(root, ++_installs + "-Jörg 测试");

                Directory.CreateDirectory(Mod);
                Directory.CreateDirectory(UserData);
                ReplaceModFolder();
            }

            // What the game's discovery tells about the classic plans' buff.
            internal static readonly Dictionary<string, CastGroupingKind> Groupings =
                new Dictionary<string, CastGroupingKind> { { "source-bulls", CastGroupingKind.PerTarget } };
            internal readonly List<string> Lines = new List<string>();
            internal string Base { get; private set; }
            internal string Mods { get { return Path.Combine(Base, "Game", "Mods"); } }
            internal string Mod { get { return Path.Combine(Mods, "KingmakerBuffPlanner"); } }
            internal string Old { get { return Path.Combine(Mod, "UserSettings"); } }
            internal string UserData { get { return Path.Combine(Base, "LocalLow"); } }
            internal string Planner { get { return Path.Combine(UserData, "KingmakerBuffPlanner"); } }
            internal string Stored { get { return Path.Combine(Planner, "UserSettings"); } }
            internal string Recovery { get { return Path.Combine(Planner, "Recovery"); } }
            internal string Import { get { return Path.Combine(Planner, "Import"); } }

            internal Install With(string release)
            {
                CopyFolder(UpgradeFixture(release), Old);
                return this;
            }

            // The whole mod folder deleted and the new one extracted.
            internal void ReplaceModFolder()
            {
                if (Directory.Exists(Mod)) Directory.Delete(Mod, true);
                Directory.CreateDirectory(Mod);
                foreach (string name in new[] { "Info.json", "KingmakerBuffPlanner.dll" })
                    File.WriteAllText(Path.Combine(Mod, name), "release file");
            }

            // A new game process.
            internal ProfileStorage Start(params string[] arguments)
            {
                return ProfileStorageStart.Open(arguments, "-kbpRuntimeTestRequest", Mod, () => UserData, Lines.Add);
            }

            internal CastingWorkspaceSession Open(string campaign = PartyCampaign)
            {
                return new CastingWorkspaceSession(Start(), campaign, null, Groupings);
            }

            internal StoredPlansPanel Panel(ProfileStorage storage, Func<CastingPlanProfile> unsaved = null,
                string campaign = PartyCampaign)
            {
                var panel = new StoredPlansPanel(storage, () => campaign, null, unsaved, () => Groupings, null);
                panel.Show();
                return panel;
            }
        }

        private static string UpgradeFixture(string release)
        {
            return Path.Combine(FindRepositoryRoot(), "tests", "KingmakerBuffPlanner.Tests", "Fixtures", "ProfileUpgrade", release);
        }

        private static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string path in Directory.GetFiles(from)) File.Copy(path, Path.Combine(to, Path.GetFileName(path)), true);
            foreach (string path in Directory.GetDirectories(from)) CopyFolder(path, Path.Combine(to, Path.GetFileName(path)));
        }

        // Every file below a folder with its content.
        private static string Contents(string folder)
        {
            return !Directory.Exists(folder) ? "absent" : string.Join("\n", Directory.GetFiles(folder, "*",
                SearchOption.AllDirectories).OrderBy(value => value, StringComparer.Ordinal).Select(path =>
                path.Substring(folder.Length) + "=" + Hashing.Sha256(path)).ToArray());
        }

        private static string PlanFileOf(string folder, string campaign, bool classic = false)
        {
            return Path.Combine(folder, "kingmaker-buff-planner-" + (classic ? "" : "casting-") +
                CastingPlanRepository.CampaignHashFor(campaign) + ".json");
        }

        private static string PlanText(CastingPlanDocument document)
        {
            return CastingPlanRepository.TextOf(CastingPlanProfile.FromDocument(document));
        }

        private static bool SomeCopyIs(string folder, string sha256)
        {
            return Directory.Exists(folder) && Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                .Any(path => Hashing.Sha256(path) == sha256);
        }

        // Case 1, 0.6.25 and 0.6.26 (both wrote exactly these files).
        private static void TestUpgradeCasting(string root)
        {
            Install game = new Install(root, "casting").With("0.6.26");
            string old = Contents(game.Old);
            Expect(old == Contents(UpgradeFixture("0.6.26")) && old.Split('\n').Length == 12, "fixture: " + old);
            ProfileStorage storage = game.Start();
            Expect(storage.IsDurable && Contents(game.Old) == old, "the old files were changed");
            string kept = Path.Combine(Directory.GetDirectories(game.Recovery).Single(), "UserSettings");
            Expect(Contents(kept) == old, "the preserved copy is not exact");
            // Before any campaign is opened both are complete in the new place.
            foreach (string path in Directory.GetFiles(game.Old).Where(value => !value.EndsWith(".orig", StringComparison.Ordinal)))
                Expect(Hashing.Sha256(path) == Hashing.Sha256(Path.Combine(game.Stored, Path.GetFileName(path))),
                    "not copied exactly: " + Path.GetFileName(path));
            for (int visit = 0; visit < 2; visit++)
            {
                CastingWorkspaceSession session = new CastingWorkspaceSession(storage, PartyCampaign);
                Expect(session.LoadStatus == CastingPlanLoadStatus.Loaded && !session.SavesRefused && !session.IsDirty &&
                    PlanText(session.Document) == PlanText(UpgradeDocument()), "visit " + visit + ": the plan differs");
                Expect(session.Document.Castings.Count(value => value.RoutineId == "long") == 45 &&
                    session.Document.Castings.Count == 52, "counts");
                Expect(new CastingReviewStore(storage).Load(PartyCampaign).AcceptedDigests["long"] == new string('a', 64), "review");
                var other = new CastingWorkspaceSession(storage, OtherCampaign);
                Expect(other.LoadStatus == CastingPlanLoadStatus.Loaded && !other.MigrationStatus.HasValue &&
                    other.Document.Castings.Count == 3, "visit " + visit + ": the unopened campaign: " + other.LoadStatus);
                string warning;
                Expect(new PlannerModeStore(storage).Load(out warning) == PlannerMode.CastingFirst && warning.Length == 0, "mode");
                Expect((session.StorageNotice == PlannerText.Get("storage.notice.copied")) == (visit == 0) &&
                    (visit == 0 || session.StorageNotice == null), "notice " + visit + ": " + session.StorageNotice);
                // The whole mod folder goes; a new process starts.
                string stored = Contents(game.Planner);
                game.ReplaceModFolder();
                storage = game.Start();
                Expect(Contents(game.Planner) == stored, "a later start changed the stored plans");
            }
            string log = string.Join("\n", game.Lines.ToArray());
            Expect(log.Contains("campaigns=2;copied=2;held=0;differing=0;failure=none") && !log.Contains(PartyCampaign) &&
                !log.Contains(OtherCampaign) && !log.Contains(game.Base) && !log.Contains("LocalLow"), "log: " + log);
        }

        // Case 1, skipping every release since the classic planner.
        private static void TestUpgradeClassic(string root)
        {
            Install game = new Install(root, "classic").With("0.0.19");
            string old = Contents(game.Old);
            game.Start();
            Expect(Contents(game.Old) == old && Contents(game.Stored) == old, "the classic files were not copied exactly");
            game.ReplaceModFolder();
            foreach (string campaign in new[] { PartyCampaign, OtherCampaign })
            {
                CastingWorkspaceSession session = game.Open(campaign);
                Expect(session.MigrationStatus == CastingMigrationStatus.Migrated && !session.SavesRefused &&
                    session.Document.Castings.Count == 3 && session.Document.Castings.Select(value => value.DirectTargetUnitId)
                        .OrderBy(value => value).SequenceEqual(new[] { "unit-bard", "unit-t1", "unit-t2" }),
                    "converted: " + session.MigrationStatus + ";" + session.Document.Castings.Count);
                Expect(Hashing.Sha256(PlanFileOf(game.Stored, campaign, true)) ==
                    Hashing.Sha256(PlanFileOf(UpgradeFixture("0.0.19"), campaign, true)), "the classic original changed");
                CastingWorkspaceSession again = game.Open(campaign);
                Expect(again.LoadStatus == CastingPlanLoadStatus.Loaded && !again.MigrationStatus.HasValue &&
                    PlanText(again.Document) == PlanText(session.Document), "the second opening differs");
            }
        }

        // Case 2: solo first, restarts while alone, one visible edit.
        private static void TestUpgradeCapital(string root)
        {
            Install game = new Install(root, "capital").With("0.6.26");
            CastingWorkspaceInputs solo = PartyOf("unit-bard"), full = GraphInputs();
            string intent = PartyIntent(UpgradeDocument());
            game.Start();
            string stored = Contents(game.Stored);
            foreach (CastingWorkspaceInputs inputs in new[] { solo, full, solo, solo, full })
            {
                CastingWorkspaceSession session = game.Open();
                session.SelectRoutine("long");
                CastingGraphView view = session.BuildGraph(inputs);
                session.BuildResourceReport(inputs, WorkspaceResourceScope.AllRoutinesNoRest);
                int shown = view.Routines.Single(value => value.RoutineId == "long").CastingCount;
                Expect(shown == (inputs == solo ? 5 : 45) && view.RoutineHiddenCount == (inputs == solo ? 40 : 0) &&
                    PartyIntent(session.Document) == intent && !session.IsDirty, "shown=" + shown);
                if (inputs == solo) Expect(session.CompilePlan(solo).Castings.Count == 8, "hidden castings take part: " +
                    session.CompilePlan(solo).Castings.Count);
            }
            Expect(Contents(game.Stored) == stored, "looking at the plan wrote something");
            CastingWorkspaceSession alone = game.Open();
            alone.SelectRoutine("long");
            alone.SelectGraphBuff(GraphSourceA, solo);
            alone.BuildGraph(solo);
            Expect(alone.ClickGraphRecipient("unit-bard", solo).Outcome == CastingGraphClickOutcome.Removed, "remove cast-13");
            alone.SelectGraphBuff(GraphSourceA, solo);
            alone.SelectGraphCaster("unit-bard", solo);
            Expect(alone.SelectGraphSource(GraphProviderKey("unit-bard", "book-bard", GraphAbilityA, "level-2"), solo).Applied, "source");
            CastingGraphEditResult again = alone.AddGraphCasting("unit-bard", solo);
            Expect(again.Applied &&
                alone.Document.Castings.Count(value => value.RoutineId == "long") == 45, "add again: " + (again.Edit == null ? "?" : again.Edit.Reason));
            Expect(alone.Undo() && alone.Undo() && PartyIntent(alone.Document) == intent, "Undo");
            // One more visible casting for 46 Long ones.
            alone.SelectRoutine("long");
            PlannedCasting extra = PlannedCasting.WithOrder(PartyCasting("added-alone", "unit-bard", "unit-bard", GraphSourceD), 45);
            var service = alone.AuthoringForTests;
            Expect(service.AddCasting(extra).Applied && alone.AutosaveStatus == "saved", "add: " + alone.AutosaveStatus);
            game.ReplaceModFolder();
            CastingWorkspaceSession together = game.Open();
            Expect(together.BuildGraph(full).Routines.Single(value => value.RoutineId == "long").CastingCount == 46 &&
                together.Document.Castings.Count == 53 && together.PartyView(full).HiddenCount == 0 && UpgradeDocument().Castings.All(
                    value => together.Document.Castings.Any(other => other.CastingId == value.CastingId)), "reunited plan");
        }

        // A saved empty plan is a plan: the old original never comes back.
        private static void TestUpgradeCleared(string root)
        {
            Install game = new Install(root, "cleared").With("0.6.26");
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            CastingWorkspaceSession session = game.Open();
            session.BuildGraph(solo);
            Expect(session.ClearPlan(session.BeginClearPlan(solo), solo).Applied, "clear");
            for (int start = 0; start < 2; start++)
            {
                CastingWorkspaceSession reopened = game.Open();
                Expect(reopened.LoadStatus == CastingPlanLoadStatus.Loaded && reopened.Document.Castings.Count == 0 &&
                    !reopened.SavesRefused && reopened.StorageNotice == null, "start " + start + ": " + reopened.LoadStatus + ";" +
                    reopened.Document.Castings.Count + ";" + reopened.StorageNotice);
            }
            // The other campaign's own classic original was converted long ago.
            Expect(game.Open(OtherCampaign).Document.Castings.Count == 3, "the other campaign was touched");
        }

        // Case 3: the mod folder was replaced before the first safe start.
        private static void TestUpgradeImport(string root)
        {
            Install game = new Install(root, "import");
            CastingWorkspaceSession session = game.Open();
            session.BuildGraph(PartyOf("unit-bard"));
            session.BuildGraph(GraphInputs());
            Expect(session.LoadStatus == CastingPlanLoadStatus.Absent && session.StorageNotice ==
                PlannerText.Get("storage.notice.new") && Directory.GetFiles(game.Stored).Length == 0, "opening wrote a plan");
            // A new partial plan is made first, and an edit could not be saved.
            Expect(session.AuthoringForTests.AddCasting(PartyCasting("partial", "unit-bard", "unit-bard")).Applied, "partial");
            string partial = Hashing.Sha256(PlanFileOf(game.Stored, PartyCampaign));
            ProfileStorage storage = game.Start();
            StoredPlansPanel panel = game.Panel(storage, () => CastingPlanProfile.FromDocument(
                PartyDocument(new[] { PartyCasting("unsaved-work", "unit-bard", "unit-bard") })));
            Expect(panel.Candidates.Count == 0 && panel.OffersChoices && panel.Current.StartsWith("1 casting", StringComparison.Ordinal),
                "nothing to offer: " + panel.Current);
            // Backups of another campaign, and damaged ones, are named, not used.
            CopyFolder(UpgradeFixture("0.6.26"), Path.Combine(game.Import, "other"));
            foreach (string path in Directory.GetFiles(Path.Combine(game.Import, "other"), "*" +
                CastingPlanRepository.CampaignHashFor(PartyCampaign) + "*")) File.Delete(path);
            panel.Look();
            Expect(panel.Candidates.Count == 0 && panel.Message == PlannerText.Get("storage.panel.importOther"), "other: " + panel.Message);
            Directory.Delete(Path.Combine(game.Import, "other"), true);
            // The player's backup of the whole mod folder, exactly as copied.
            string backup = Path.Combine(game.Import, "Mods", "KingmakerBuffPlanner", "UserSettings");
            CopyFolder(UpgradeFixture("0.6.26"), backup);
            string offered = Contents(game.Import);
            panel.Look();
            Expect(panel.Candidates.Count == 1 && panel.Candidates[0].Imported && panel.Candidates[0].Counts == "45/4/3", "offer");
            Expect(!panel.Confirm(), "confirmed without a question");
            panel.Choose(panel.Candidates[0]);
            Expect(panel.Question.Contains("52 castings") && panel.Question.Contains("1 casting"), panel.Question);
            panel.Cancel();
            Expect(!panel.Confirm() && Hashing.Sha256(PlanFileOf(game.Stored, PartyCampaign)) == partial, "cancel changed the plan");
            panel.Choose(panel.Candidates[0]);
            Expect(panel.Confirm(), panel.Message);
            Expect(Contents(game.Import) == offered, "the player's backup was changed");
            Expect(SomeCopyIs(game.Recovery, partial), "the replaced partial plan was not kept");
            Expect(Directory.GetFiles(game.Recovery, "*.json", SearchOption.AllDirectories).Any(path =>
                File.ReadAllText(path).Contains("unsaved-work")), "the unsaved work was not kept");
            game.ReplaceModFolder();
            CastingWorkspaceSession reopened = game.Open();
            Expect(reopened.LoadStatus == CastingPlanLoadStatus.Loaded && PlanText(reopened.Document) == PlanText(UpgradeDocument()) &&
                !reopened.SavesRefused, "the imported plan is not the backup");
            reopened.SetExecutionMode(reopened.ExecutionMode == "instant" ? "animated" : "instant");
            Expect(reopened.AutosaveStatus == "saved", "saving after the import: " + reopened.AutosaveStatus);
            // A classic backup is converted; the earlier plan is offered too.
            var classic = new Install(root, "import-classic");
            storage = classic.Start();
            CopyFolder(UpgradeFixture("0.0.19"), classic.Import);
            panel = classic.Panel(storage);
            panel.Choose(panel.Candidates.Single());
            Expect(panel.Confirm(), panel.Message);
            Expect(classic.Open().Document.Castings.Count == 3 && !Directory.GetDirectories(classic.Planner, "Work-*").Any(),
                "the classic backup was not converted");
            // Without any backup the player can still begin.
            var empty = new Install(root, "no-backup");
            Expect(empty.Open().AuthoringForTests.AddCasting(PartyCasting("first", "unit-bard", "unit-bard")).Applied &&
                empty.Open().Document.Castings.Count == 1, "an ordinary new plan");
        }

        // An older release runs again and saves into the mod folder.
        private static void TestUpgradeDowngrade(string root)
        {
            foreach (string choice in new[] { "keep", "use" })
            {
                Install game = new Install(root, "downgrade-" + choice).With("0.6.26");
                game.Start();
                var older = new CastingWorkspaceSession(game.Mod, PartyCampaign);
                Expect(older.AuthoringForTests.AddCasting(PlannedCasting.WithOrder(
                    PartyCasting("older-release", "unit-bard", "unit-bard"), 45)).Applied, "older edit");
                string old = Contents(game.Old), stored = Contents(game.Stored);
                ProfileStorage storage = game.Start();
                var session = new CastingWorkspaceSession(storage, PartyCampaign);
                Expect(session.StorageNotice == PlannerText.Get("storage.notice.differing") && session.Document.Castings.Count == 52 &&
                    Contents(game.Stored) == stored && Contents(game.Old) == old, "the older plan was taken or lost");
                StoredPlansPanel panel = game.Panel(storage);
                PlanCandidate divergent = panel.Candidates.Single(value => value.Castings == 53);
                Expect(panel.OffersKeep, "no choice");
                if (choice == "keep") panel.Keep();
                else
                {
                    panel.Choose(divergent);
                    Expect(panel.Confirm(), panel.Message);
                }
                CastingWorkspaceSession next = game.Open();
                Expect(next.StorageNotice == null && next.Document.Castings.Count == (choice == "keep" ? 52 : 53) &&
                    Contents(game.Old) == old, choice + ": " + next.StorageNotice + next.Document.Castings.Count);
            }
        }

        // The stored plan disappears while the stale original still exists.
        private static void TestUpgradeStoredPlanGone(string root)
        {
            Install game = new Install(root, "gone").With("0.6.26");
            game.Start();
            foreach (string path in Directory.GetFiles(game.Stored)) File.Delete(path);
            ProfileStorage storage = game.Start();
            foreach (string campaign in new[] { PartyCampaign, OtherCampaign })
            {
                var session = new CastingWorkspaceSession(storage, campaign);
                Expect(session.LoadStatus == CastingPlanLoadStatus.Held && session.StorageHold == PlanHold.EarlierPlanMissing &&
                    session.SavesRefused && !session.MigrationStatus.HasValue &&
                    session.FooterSaveState == "save-refused:choose-plan", campaign + ": " + session.LoadStatus);
                session.SetExecutionMode("instant");
                session.SetExecutionMode("animated");
                session.Reload();
                Expect(Directory.GetFiles(game.Stored).All(path => path.EndsWith("planner-mode.json", StringComparison.Ordinal)),
                    "something was written for a missing plan");
            }
            StoredPlansPanel panel = game.Panel(storage);
            Expect(panel.Current == PlannerText.Get("storage.hold.missing"), panel.Current);
            panel.Choose(panel.Candidates.First(value => value.Castings == 52));
            Expect(panel.Confirm() && game.Open().Document.Castings.Count == 52, "restored: " + panel.Message);
            panel = game.Panel(storage, null, OtherCampaign);
            panel.AskNew();
            Expect(panel.Confirm(), panel.Message);
            CastingWorkspaceSession begun = game.Open(OtherCampaign);
            Expect(begun.LoadStatus == CastingPlanLoadStatus.Loaded && begun.Document.Castings.Count == 0 && !begun.SavesRefused,
                "a new plan: " + begun.LoadStatus);
            // An old folder whose casting plan is already missing, with the
            // traces of its conversion: the classic plan is not converted again.
            Install traces = new Install(root, "traces").With("0.6.26");
            File.Delete(PlanFileOf(traces.Old, OtherCampaign));
            CastingWorkspaceSession held = traces.Open(OtherCampaign);
            Expect(held.StorageHold == PlanHold.EarlierPlanMissing && !held.MigrationStatus.HasValue, "traces: " + held.LoadStatus);
        }

        // Case 4: what the real readers refuse is preserved, never replaced.
        private static void TestUpgradeUnusable(string root)
        {
            foreach (string kind in new[] { "backup", "corrupt", "newer", "campaign", "classic-backups", "classic-newer", "truncated" })
            {
                Install game = new Install(root, "unusable-" + kind).With(kind.StartsWith("classic", StringComparison.Ordinal)
                    ? "0.0.19" : "0.6.26");
                string plan = PlanFileOf(game.Old, PartyCampaign, kind.StartsWith("classic", StringComparison.Ordinal));
                string text = File.ReadAllText(plan);
                switch (kind)
                {
                    case "backup": File.WriteAllText(plan, "{ damaged"); break;
                    case "corrupt":
                        foreach (string path in Directory.GetFiles(game.Old, Path.GetFileName(plan) + "*")) File.WriteAllText(path, "{ damaged");
                        break;
                    case "newer": File.WriteAllText(plan, "{ \"schemaVersion\": 99, \"campaignId\": \"" + PartyCampaign + "\" }"); break;
                    case "campaign":
                        foreach (string path in Directory.GetFiles(game.Old, Path.GetFileName(plan) + ".bak*")) File.Delete(path);
                        File.Copy(PlanFileOf(game.Old, OtherCampaign), plan, true); break;
                    case "classic-backups": File.Delete(plan); break;
                    case "classic-newer": File.WriteAllText(plan, "{ \"schemaVersion\": 99, \"campaignId\": \"" + PartyCampaign + "\" }"); break;
                    case "truncated":
                        foreach (string path in Directory.GetFiles(game.Old, Path.GetFileName(plan) + ".bak*")) File.Delete(path);
                        File.WriteAllText(plan, text.Substring(0, text.Length / 2));
                        break;
                }
                string old = Contents(game.Old);
                CastingWorkspaceSession session = null;
                for (int start = 0; start < 2; start++)
                {
                    session = game.Open();
                    session.SetExecutionMode("instant");
                    session.SetExecutionMode("animated");
                    Expect(Contents(game.Old) == old && Contents(Path.Combine(Directory.GetDirectories(game.Recovery)
                        .First(path => Path.GetFileName(path).StartsWith("mod-folder", StringComparison.Ordinal)), "UserSettings")) == old,
                        kind + ": not preserved");
                    if (kind == "backup") Expect(session.Document.Castings.Count == 51 && !session.SavesRefused &&
                        (start != 0 || session.StorageNotice == PlannerText.Get("storage.notice.recovered")),
                        "backup: " + session.LoadStatus + ";" + session.StorageNotice);
                    else Expect(session.SavesRefused && session.StorageHold != PlanHold.None && session.Document.Castings.Count == 0 &&
                        !File.Exists(PlanFileOf(game.Stored, PartyCampaign)), kind + ": " + session.LoadStatus + ";" + session.StorageHold);
                }
                PlanHold expected = kind == "backup" ? PlanHold.None : kind == "newer" || kind == "classic-newer" ? PlanHold.OldCopyNewer
                    : kind == "campaign" ? PlanHold.OldCopyOtherCampaign : kind == "classic-backups" ? PlanHold.OnlyBackupsLeft
                    : PlanHold.OldCopyUnreadable;
                Expect(session.StorageHold == expected, kind + ": " + session.StorageHold);
                // The neighbour is not affected.
                Expect(game.Open(OtherCampaign).Document.Castings.Count == 3, kind + ": the other campaign");
            }
        }

        private static void TestUpgradeUnreachable(string root)
        {
            Install game = new Install(root, "unreachable").With("0.6.26");
            WhileUnreachable(game.Old, () =>
            {
                CastingWorkspaceSession session = game.Open();
                session.SetExecutionMode("instant");
                session.SetExecutionMode("animated");
                Expect(session.StorageHold == PlanHold.OldCopyUnreachable && session.SavesRefused &&
                    Directory.GetFiles(game.Stored).Length == 0, "folder: " + session.LoadStatus + ";" + session.StorageHold);
            });
            Expect(game.Open().Document.Castings.Count == 52, "the next start did not finish");
            // One locked plan: its campaign waits, the other one is complete.
            game = new Install(root, "locked").With("0.6.26");
            using (new FileStream(PlanFileOf(game.Old, PartyCampaign), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                CastingWorkspaceSession session = game.Open();
                Expect(session.StorageHold == PlanHold.OldCopyUnreachable && session.SavesRefused &&
                    game.Open(OtherCampaign).Document.Castings.Count == 3, "locked: " + session.LoadStatus + ";" + session.StorageHold);
            }
            Expect(game.Open().Document.Castings.Count == 52, "the released plan was not taken over");
        }

        // A stop at any point of the copy: the next start ends complete.
        private static void TestUpgradeInterrupted(string root)
        {
            Install whole = new Install(root, "interrupted-reference").With("0.6.26");
            whole.Start();
            string hash = CastingPlanRepository.CampaignHashFor(PartyCampaign);
            string content = Hashing.Sha256(PlanFileOf(whole.Old, PartyCampaign));
            foreach (string point in new[] { "recovery-copy", "marked", "plan-stored", "plan-edited", "before-completion", "temporary" })
            {
                Install game = new Install(root, "interrupted-" + point).With("0.6.26");
                string plan = PlanFileOf(game.Stored, PartyCampaign);
                string record = Path.Combine(game.Planner, "State", hash + ".json");
                CopyFolder(whole.Planner, game.Planner);
                if (point == "recovery-copy")
                {
                    Directory.Delete(game.Stored, true);
                    Directory.Delete(Path.Combine(game.Planner, "State"), true);
                    string copy = Directory.GetDirectories(game.Recovery).Single();
                    File.Delete(Path.Combine(copy, "manifest.json"));
                    File.WriteAllText(Path.Combine(copy, "UserSettings", Path.GetFileName(plan)), "half");
                }
                else if (point == "before-completion") File.Delete(record);
                else
                {
                    File.WriteAllText(record, new JObject { { "schemaVersion", 1 }, { "castingStored", false }, { "classicStored", false },
                        { "copying", "Casting:" + content }, { "settledCopies", new JArray() } }.ToString());
                    foreach (string path in Directory.GetFiles(game.Stored, "*" + hash + "*"))
                        if (path != plan || point == "marked" || point == "temporary") File.Delete(path);
                    if (point == "temporary") File.WriteAllText(Path.Combine(game.Stored, "." + Path.GetFileName(plan) + ".0.tmp"), "half");
                    if (point == "plan-edited") new CastingPlanRepository(ProfileStorage.Sandbox(game.Planner)).Save(
                        CastingPlanProfile.FromDocument(CapitalDocument()));
                }
                CastingWorkspaceSession session = game.Open();
                Expect(!session.SavesRefused && session.Document.Castings.Count == (point == "plan-edited" ? 45 : 52),
                    point + ": " + session.LoadStatus + ";" + session.Document.Castings.Count);
                Expect(JObject.Parse(File.ReadAllText(record)).Value<bool>("castingStored"), point + ": not completed");
                Expect((point == "plan-edited") == (session.StorageNotice == PlannerText.Get("storage.notice.differing")),
                    point + ": " + session.StorageNotice);
                Expect(SomeCopyIs(game.Recovery, content), point + ": no exact copy");
            }
        }

        private static void TestUpgradeCompeting(string root)
        {
            Install game = new Install(root, "competing").With("0.6.26");
            // A plan is already in the new place and was never recorded.
            new CastingPlanRepository(ProfileStorage.Sandbox(game.Planner)).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            string before = Hashing.Sha256(plan);
            CastingWorkspaceSession first = game.Open();
            Expect(Hashing.Sha256(plan) == before && first.Document.Castings.Count == 45 &&
                first.StorageNotice == PlannerText.Get("storage.notice.differing"), "the stored plan was replaced");
            // Two open planners: the later one does not undo the earlier one.
            CastingWorkspaceSession second = game.Open();
            Expect(first.AuthoringForTests.AddCasting(PlannedCasting.WithOrder(PartyCasting("first", "unit-bard", "unit-bard"), 45)).Applied &&
                first.AutosaveStatus == "saved", "first");
            before = Hashing.Sha256(plan);
            second.SetExecutionMode(second.ExecutionMode == "instant" ? "animated" : "instant");
            Expect(second.FooterSaveState == "save-refused:changed-on-disk" && Hashing.Sha256(plan) == before &&
                WorkspaceFooterText.SaveProblem(second.FooterSaveState) == PlannerText.Get("footer.save.changed") &&
                WorkspaceFooterText.RecoveryAction(second.FooterSaveState) == WorkspaceFooterText.ReloadAction,
                "second: " + second.FooterSaveState);
            second.Reload();
            Expect(second.Document.Castings.Count == 46 && second.FooterSaveState == "saved", "reload: " + second.FooterSaveState);
            // Unsaved work handed to a new session keeps the same protection.
            CastingWorkspaceSession third = game.Open();
            second.SetExecutionMode(second.ExecutionMode == "instant" ? "animated" : "instant");
            before = Hashing.Sha256(plan);
            third.SetExecutionMode("animated");
            third.SetExecutionMode("instant");
            var adopted = new CastingWorkspaceSession(game.Start(), PartyCampaign, recovery: third.CaptureRecovery());
            adopted.RetryFailedSave();
            Expect(Hashing.Sha256(plan) == before, "adopted work replaced a newer plan");
            // A damaged backup never pushes a good one out.
            File.WriteAllText(plan + ".bak1", "{ damaged");
            string good = Hashing.Sha256(plan + ".bak2");
            CastingWorkspaceSession last = game.Open();
            for (int save = 0; save < 2; save++) last.SetExecutionMode(last.ExecutionMode == "instant" ? "animated" : "instant");
            Expect(Hashing.Sha256(plan + ".bak2") == good || Hashing.Sha256(plan + ".bak3") == good, "the good backup was rotated out");
            Expect(Directory.GetFiles(game.Stored, "kbp-unreadable-*").Length == 1, "the damaged backup was not kept");
        }

        // The replacement fails at its last step: everything is as before.
        private static void TestUpgradeFailedReplacement(string root)
        {
            Install game = new Install(root, "replacement");
            ProfileStorage storage = game.Start();
            new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            new CastingPlanRepository(storage).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            CopyFolder(UpgradeFixture("0.6.26"), game.Import);
            StoredPlansPanel panel = game.Panel(storage);
            string plan = PlanFileOf(game.Stored, PartyCampaign);
            string before = Contents(game.Stored);
            panel.Choose(panel.Candidates.Single());
            // Readable, so it can be preserved, but not replaceable.
            using (new FileStream(plan, FileMode.Open, FileAccess.Read, FileShare.Read))
                Expect(!panel.Confirm(), "a failed replacement was reported as done");
            Expect(panel.Message.StartsWith("Nothing was changed", StringComparison.Ordinal) && Contents(game.Stored) == before,
                "not restored: " + panel.Message);
            panel.Choose(panel.Candidates.Single(value => value.Imported));
            // The offered files change between the question and the answer.
            File.AppendAllText(PlanFileOf(game.Import, PartyCampaign), " ");
            Expect(!panel.Confirm() && Contents(game.Stored) == before, "another file than the offered one was used");
            panel.Choose(panel.Candidates.Single(value => value.Imported));
            Expect(panel.Confirm() && game.Open().Document.Castings.Count == 52, "retry: " + panel.Message);
        }

        // What each kind of update leaves in the mod folder (simulated on
        // disk from the manager's published source, not run by it).
        private static void TestUpgradeInstallers(string root)
        {
            foreach (string kind in new[] { "overlay", "manager-update", "manager-uninstall-install", "manager-revert", "delete-and-replace" })
            {
                // Before the first safe start: the plans depend on the folder.
                Install late = new Install(root, "late-" + kind).With("0.6.26");
                bool keeps = kind == "overlay" || kind == "manager-update";
                if (!keeps) late.ReplaceModFolder();
                CastingWorkspaceSession session = late.Open();
                Expect(session.Document.Castings.Count == (keeps ? 52 : 0) && (keeps || session.StorageNotice ==
                    PlannerText.Get("storage.notice.new")), kind + " before: " + session.Document.Castings.Count);
                // After it: nothing depends on the folder any more.
                Install safe = new Install(root, "safe-" + kind).With("0.6.26");
                safe.Start();
                if (!keeps) safe.ReplaceModFolder();
                Expect(safe.Open().Document.Castings.Count == 52 && safe.Open(OtherCampaign).Document.Castings.Count == 3, kind + " after");
            }
        }

        // Case 5: same campaign in the player's own folder.
        private static void TestIsolation(string root)
        {
            foreach (string run in new[] { "staged", "staged-and-requested", "requested-only", "requested-with-value", "damaged-sentinel",
                "empty-sentinel", "sentinel-folder", "another-lab" })
            {
                Install game = new Install(root, "isolation-" + run);
                CopyFolder(UpgradeFixture("0.6.26"), game.Stored);
                string canary = Contents(game.Planner);
                string sentinel = Path.Combine(game.Mods, ProfileStorageStart.SentinelName);
                bool staged = run.StartsWith("staged", StringComparison.Ordinal);
                if (staged) File.WriteAllText(sentinel, new JObject { { "schemaVersion", 1 }, { "runId", "run" },
                    { "token", "token" }, { "statePath", "C:\\state" } }.ToString());
                if (run == "damaged-sentinel") File.WriteAllText(sentinel, "{ damaged");
                if (run == "empty-sentinel") File.WriteAllText(sentinel, "{}");
                if (run == "another-lab") File.WriteAllText(Path.Combine(game.Mods, ".kmc-runtime-sentinel.json"), "{}");
                if (run == "sentinel-folder") Directory.CreateDirectory(sentinel);
                string[] arguments = run == "requested-only" || run == "staged-and-requested" ? new[] { "game.exe", "-KBPRUNTIMETESTREQUEST", "x" }
                    : run == "requested-with-value" ? new[] { "-kbpRuntimeTestRequest=x" } : new[] { "game.exe" };
                int asked = 0;
                ProfileStorage storage = null;
                // Even reading the player's folder would fail here.
                WhileUnreachable(game.Planner, () =>
                {
                    storage = ProfileStorageStart.Open(arguments, "-kbpRuntimeTestRequest", game.Mod,
                        () => { asked++; return game.UserData; }, game.Lines.Add);
                    Expect(storage.Kind == (staged ? ProfileStorageKind.Sandbox : ProfileStorageKind.Unavailable) && asked == 0,
                        run + ": " + storage.Kind + ";asked=" + asked);
                    var session = new CastingWorkspaceSession(storage, PartyCampaign);
                    session.AuthoringForTests.AddCasting(PartyCasting("lab", "unit-bard", "unit-bard"));
                    Expect((session.AutosaveStatus == "saved") == staged && session.SavesRefused == !staged, run + ": " + session.AutosaveStatus);
                    string warning;
                    new PlannerModeStore(storage).Load(out warning);
                    ProfileLoadResult classic = new ProfileRepository(storage).Load(PartyCampaign);
                    var repository = new ProfileRepository(storage);
                    repository.Save(classic.Profile);
                    Expect((repository.LastSaveRefusal == null) == staged, run + ": classic");
                    var panel = game.Panel(storage);
                    Expect(!panel.OffersChoices && !panel.HasFolders, run + ": panel");
                });
                Expect(Contents(game.Planner) == canary, run + ": the player's plans were touched");
                Expect(Directory.Exists(game.Old) == staged, run + ": the staged folder");
            }
        }

        // No production code names a plan folder of its own.
        private static void TestOneStorage()
        {
            string source = Path.Combine(FindRepositoryRoot(), "src", "KingmakerBuffPlanner");
            Func<string, string[]> naming = text => Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
                .Where(path => WithoutComments(File.ReadAllText(path)).Contains(text)).Select(Path.GetFileName)
                .OrderBy(value => value, StringComparer.Ordinal).ToArray();
            Expect(naming("\"UserSettings\"").SequenceEqual(new[] { "ProfileStorage.cs" }), string.Join(",", naming("\"UserSettings\"")));
            Expect(naming("persistentDataPath").Contains("Main.cs"), "Main does not name the user data folder");
            string main = WithoutComments(File.ReadAllText(Path.Combine(source, "Main.cs")));
            int opened = main.IndexOf("ProfileStorageStart.Open(", StringComparison.Ordinal);
            Expect(opened > 0 && opened < main.IndexOf("RuntimeTestHost.TryCreate(", StringComparison.Ordinal) &&
                opened < main.IndexOf("BuffPlannerUiRoot.Ensure(", StringComparison.Ordinal) &&
                opened < main.IndexOf("ControllerRoutineIntegration.Install(", StringComparison.Ordinal),
                "something starts before the storage is decided");
            string host = File.ReadAllText(Path.Combine(source, "RuntimeTesting", "RuntimeTestHost.cs"));
            Expect(host.Contains("storage.Kind != KingmakerBuffPlanner.Persistence.ProfileStorageKind.Sandbox"),
                "a test request is accepted outside a staged run");
        }

        private static void TestUnavailableStorage(string root)
        {
            foreach (string kind in new[] { "file-in-the-way", "inside-the-game", "no-path", "throws" })
            {
                Install game = new Install(root, "unavailable-" + kind).With("0.6.26");
                string old = Contents(game.Old);
                if (kind == "file-in-the-way") File.WriteAllText(game.Planner, "a file");
                ProfileStorage storage = ProfileStorageStart.Open(new string[0], "-kbpRuntimeTestRequest", game.Mod, () =>
                {
                    if (kind == "throws") throw new InvalidOperationException("fixture");
                    return kind == "no-path" ? string.Empty : kind == "inside-the-game" ? Path.Combine(game.Base, "Game", "Data") : game.UserData;
                }, game.Lines.Add);
                var session = new CastingWorkspaceSession(storage, PartyCampaign);
                session.SetExecutionMode("instant");
                Expect(storage.Kind == ProfileStorageKind.Unavailable && session.SavesRefused && session.LoadStatus == CastingPlanLoadStatus.Held &&
                    WorkspaceFooterText.SaveProblem(session.FooterSaveState) == PlannerText.Get("storage.hold.unavailable") &&
                    Contents(game.Old) == old && !Directory.Exists(Path.Combine(game.Base, "Game", "Data")), kind + ": " + session.FooterSaveState);
            }
            // The folder turns read-only after the start: the save says so.
            Install readOnly = new Install(root, "read-only").With("0.6.26");
            CastingWorkspaceSession open = readOnly.Open();
            string stored = Contents(readOnly.Stored);
            string state = null;
            WhileUnreachable(readOnly.Stored, () =>
            {
                open.SetExecutionMode(open.ExecutionMode == "instant" ? "animated" : "instant");
                state = open.FooterSaveState;
            });
            Expect(state.StartsWith("save-", StringComparison.Ordinal) && state != "saved" && Contents(readOnly.Stored) == stored &&
                open.Document.Castings.Count == 52, "read-only: " + state);
            Expect(open.RetryFailedSave() && readOnly.Open().Document.Castings.Count == 52, "retry: " + open.FooterSaveState);
        }

        private const string OtherCampaign = "campaign:other-never-opened";

        // The synthetic plans the released planners were given
        // (Fixtures/ProfileUpgrade/OldWriter.cs.txt).
        private static string UpgradeSeed(string name)
        {
            switch (name)
            {
                case "capital-id": return PartyCampaign;
                case "other-id": return OtherCampaign;
                case "capital": return CastingPlanRepository.TextOf(CastingPlanProfile.FromDocument(UpgradeDocument()));
                case "other-classic": return JsonConvert.SerializeObject(UpgradeClassic(OtherCampaign), Formatting.Indented);
                case "capital-classic-v4": return ClassicVersion4(PartyCampaign);
                case "other-classic-v4": return ClassicVersion4(OtherCampaign);
                default: throw new ArgumentException(name);
            }
        }

        // 45 Long castings of the report, with Important and Short ones.
        private static CastingPlanDocument UpgradeDocument()
        {
            List<PlannedCasting> castings = CapitalDocument().Castings.ToList();
            for (int number = 1; number <= 4; number++)
                castings.Add(PartyCasting("important-" + number, "unit-cleric", "unit-t1", GraphSourceB, "important"));
            for (int number = 1; number <= 3; number++)
                castings.Add(PartyCasting("short-" + number, "unit-bard", "unit-bard", GraphSourceD, "short"));
            return PartyDocument(castings);
        }

        private static BuffPlannerProfile UpgradeClassic(string campaign)
        {
            BuffPlannerProfile profile = BuffPlannerProfile.CreateDefault(campaign);
            profile.Routines[0].Assignments.Add(LegacyAssignment("source-bulls", CastingBuffAbility,
                PinnedChild("assignment-1", 0, "unit-cleric", "unit-t1"), PinnedChild("assignment-2", 1, "unit-cleric", "unit-t2")));
            profile.Routines[1].Assignments.Add(LegacyAssignment("source-bulls", CastingBuffAbility,
                PinnedChild("assignment-3", 0, "unit-cleric", "unit-bard")));
            for (int number = 1; number <= 4; number++)
                profile.ProviderPreferences.Add(new ProviderPreferenceProfile { ProviderKey = "provider-" + number, Priority = number });
            return profile;
        }

        // The classic format of 0.0.19, before per-casting assignments.
        private static string ClassicVersion4(string campaign)
        {
            Func<string, string[], JObject> assignment = (source, targets) => new JObject
            {
                { "sourceId", source }, { "ability", JObject.FromObject(AbilityKeyProfile.FromKey(CastingBuffAbility)) },
                { "wantedTargetUnitIds", new JArray(targets.Cast<object>().ToArray()) }, { "existingEffectPolicy", 0 },
                { "ignoredPresenceMarkers", new JArray() }, { "selectedEnhancementIds", new JArray() }
            };
            return new JObject
            {
                { "schemaVersion", 4 }, { "campaignId", campaign },
                { "routines", new JArray(
                    new JObject { { "routineId", "long" }, { "name", "Long" }, { "assignments",
                        new JArray(assignment("source-bulls", new[] { "unit-t1", "unit-t2" })) } },
                    new JObject { { "routineId", "important" }, { "name", "Important" }, { "assignments",
                        new JArray(assignment("source-bulls", new[] { "unit-bard" })) } },
                    new JObject { { "routineId", "short" }, { "name", "Short" }, { "assignments", new JArray() } }) },
                { "providerPreferences", new JArray(Enumerable.Range(1, 4).Select(number => (object)new JObject
                    { { "providerKey", "provider-" + number }, { "banned", false }, { "priority", number }, { "maximumCasts", null } }).ToArray()) },
                { "hiddenSourceIds", new JArray() },
                { "ui", new JObject { { "scale", 1.0 }, { "hotkey", "Ctrl+Shift+B" } } },
                { "execution", new JObject { { "mode", "animated" }, { "allowAnimatedFallback", true },
                    { "outOfCombatOnly", true }, { "recastExisting", false } } }
            }.ToString();
        }
    }
}
