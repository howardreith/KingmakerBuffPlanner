using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.Planning;
using KingmakerBuffPlanner.RuntimeTesting;
using KingmakerBuffPlanner.UI;

namespace KingmakerBuffPlanner.Tests
{
    // Regressions for the first review of the current-party change.
    internal static partial class Program
    {
        private static void RunCurrentPartyReviewTests(string root)
        {
            Run("current-party-hud-idle-frames-do-no-party-work", () => TestPartyHudIdle(root));
            Run("current-party-hud-text-follows-every-change", () => TestPartyHudChanges(root));
            Run("current-party-clear-press-reads-the-party-again", () => TestPartyClearPress(root));
            Run("current-party-complete-plan-shows-a-failed-save", () => TestPartyPlanSaveFailure(root));
            Run("current-party-complete-plan-has-its-own-frame-evidence", TestPartyPlanFrameEvidence);
            Run("current-party-open-controller-menu-recounts-after-a-run", () => TestPartyControllerRecount(root));
            Run("current-party-selection-follows-the-catalogue", () => TestPartySelectionCatalogue(root));
            Run("current-party-selection-after-last-repair-entry", () => TestPartySelectionRepair(root));
            Run("current-party-missing-metamagic-version-is-named", () => TestPartyMetamagicVersion(root));
            Run("current-party-removal-evidence-needs-the-exact-state", TestPartyRemovalEvidence);
            Run("current-party-complete-plan-does-not-claim-saved", TestPartyPlanWording);
        }

        private sealed class HudFixture
        {
            internal CastingWorkspaceSession Session;
            internal string Campaign = PartyCampaign;
            internal string[] Party;
            internal string Active;
            internal bool ClassicRunning;
            internal int Reads;
            internal readonly string[] Shown = new string[4];
            internal int Written;
            internal HudRoutineTooltips Texts;
            internal HudTooltipRefresh Refresh;

            // Composed as BuffPlannerUiRoot and the HUD controller compose it.
            internal HudFixture(CastingWorkspaceSession session, params string[] party)
            {
                Session = session;
                Party = party;
                Texts = new HudRoutineTooltips(() => Session, () => Campaign,
                    () => { Reads++; return Party; }, () => Active != null, () => false, () => Active);
                // The real controller asks for the routines together.
                Refresh = new HudTooltipRefresh(() =>
                    {
                        var state = new HudTooltipState(PlannerText.Language, true, null, ClassicRunning, false);
                        Texts.Fill(ref state);
                        return state;
                    },
                    buttons =>
                    {
                        List<string> routines = buttons.Where(id => id != "setup").ToList();
                        IReadOnlyList<string> texts = routines.Count == 0 ? null : Texts.Describe(routines);
                        return buttons.Select(id => id == "setup" ? "setup" : texts[routines.IndexOf(id)]).ToList();
                    },
                    (index, text) => { Shown[index] = text; Written++; });
            }

            internal string Hover(string routine)
            {
                int index = Array.IndexOf(HudTooltipRefresh.Buttons, routine);
                Refresh.Enter(index);
                return Shown[index];
            }

            // Party reads, views, renumbered documents, counting passes, texts.
            internal int[] Work()
            {
                return new[] { Reads, CurrentPartyPlanView.ViewsBuilt, CurrentPartyPlanView.TemporaryDocumentsBuilt,
                    CurrentPartyCounts.Passes, Written };
            }
        }

        private static string WorkSince(int[] before, int[] after)
        {
            return string.Join(",", after.Select((value, index) => (value - before[index]).ToString()).ToArray());
        }

        // 300 frames of the HUD's own per-frame path with nothing happening.
        private static void TestPartyHudIdle(string root)
        {
            foreach (bool alone in new[] { false, true })
            {
                string dir;
                CastingWorkspaceSession session = PartySession(root, "hud-idle-" + alone, CapitalDocument(), out dir);
                string[] party = alone ? new[] { "unit-bard" } : Everyone;
                // Opened and closed once, as in the report.
                session.BuildGraph(alone ? PartyOf("unit-bard") : GraphInputs());
                var hud = new HudFixture(session, party);
                hud.Refresh.Tick();
                Expect(hud.Reads == 1 && hud.Written == 4 && hud.Shown[1].Contains(alone ? "5 castings" : "45 castings"),
                    "warm-up: reads=" + hud.Reads + ";" + hud.Shown[1]);
                int[] before = hud.Work();
                for (int frame = 0; frame < 300; frame++) hud.Refresh.Tick();
                string idle = WorkSince(before, hud.Work());
                // What the reviewed revision did in each of those frames: for
                // each of three routines, read the party and build its view.
                before = hud.Work();
                for (int frame = 0; frame < 300; frame++)
                    for (int routine = 0; routine < 3; routine++)
                    {
                        hud.Reads++;
                        CurrentPartyPlanView.ForUnits(session.Document, party);
                    }
                Console.WriteLine("[HUD-IDLE] party=" + (alone ? "solo" : "full") +
                    ";frames=300;reads,views,documents,passes,texts: reviewed=" + WorkSince(before, hud.Work()) +
                    ";now=" + idle);
                Expect(idle == "0,0,0,0,0", "idle frames worked: " + idle);
            }
            // The pointer reaches the refresh before the native tooltip shows.
            string cell = MemberBody(ProductionSource("UI", "BuffPlannerHudButtonController.cs"),
                "private Button CreatePlannerButton(");
            int entered = cell.IndexOf("_tooltipText.Enter(index)", StringComparison.Ordinal);
            Expect(cell.IndexOf("AddComponent<PlannerPointerSink>", StringComparison.Ordinal) > 0 && entered >
                cell.IndexOf("AddComponent<PlannerPointerSink>", StringComparison.Ordinal) &&
                cell.IndexOf("AddComponent<TooltipTrigger>", StringComparison.Ordinal) > entered,
                "the native tooltip hears the pointer first");
            // The HUD controller's frame path is that refresh and nothing else.
            string controller = ProductionSource("UI", "BuffPlannerHudButtonController.cs");
            string availability = WithoutComments(MemberBody(controller, "internal void RefreshAvailability("));
            string tick = WithoutComments(MemberBody(controller, "internal HudCandidateTickResult Tick("));
            Expect(availability.IndexOf("ooltip", StringComparison.Ordinal) < 0 &&
                System.Text.RegularExpressions.Regex.Matches(tick, "ooltip").Count == 2 &&
                tick.Contains("if (_tooltipText != null) _tooltipText.Tick();") &&
                controller.Contains("if (active && _tooltipText != null) _tooltipText.Enter(index);"),
                "the HUD's frame path writes tooltips another way");
        }

        private static void TestPartyHudChanges(string root)
        {
            string dir;
            var boundary = new CountingDispatchBoundary();
            CastingWorkspaceSession session = PartySession(root, "hud-changes", CapitalDocument(), out dir,
                ExecutionProfile.CastAvailable, boundary);
            var hud = new HudFixture(session, Everyone);
            hud.Refresh.Tick();
            // The party changes with nothing else: the pointer reads it.
            hud.Party = new[] { "unit-bard" };
            int reads = hud.Reads;
            Expect(hud.Hover("long").Contains("5 castings") && hud.Reads == reads + 1, "solo: " + hud.Shown[1]);
            hud.Party = null;
            Expect(!hud.Hover("long").Contains("castings)") && !hud.Shown[1].Contains("45"), "unread: " + hud.Shown[1]);
            hud.Party = new[] { "unit-bard" };
            // An edit and its Undo reach the text without a hover, in one pass.
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            session.BuildGraph(solo);
            session.FocusCasting("cast-13");
            Expect(session.RemoveFocusedCasting().Applied, "edit");
            int passes = CurrentPartyCounts.Passes;
            reads = hud.Reads;
            hud.Refresh.Tick();
            Expect(hud.Shown[1].Contains("4 castings") && CurrentPartyCounts.Passes == passes + 1 && hud.Reads == reads + 1,
                "after an edit: " + hud.Shown[1]);
            Expect(session.Undo(), "undo");
            hud.Refresh.Tick();
            Expect(hud.Shown[1].Contains("5 castings"), "after Undo: " + hud.Shown[1]);
            // Run, stop gesture, result.
            string idle = hud.Shown[1];
            hud.Active = "long";
            reads = hud.Reads;
            hud.Refresh.Tick();
            Expect(hud.Shown[1] == PlannerText.Get("run.root.stop.active", "Long") &&
                hud.Shown[3] == PlannerText.Get("run.root.stop.other") && hud.Reads == reads, "running: " + hud.Shown[1]);
            hud.Active = null;
            hud.Texts.RecordPress(session, "long", "RESULT-A");
            hud.Refresh.Tick();
            Expect(hud.Shown[1].Contains("RESULT-A") && hud.Shown[1].Contains("5 castings") &&
                !hud.Shown[3].Contains("RESULT-A"), "result: " + hud.Shown[1]);
            // Another campaign: neither this plan nor its result.
            hud.Campaign = "another-campaign";
            hud.Refresh.Tick();
            Expect(!hud.Shown[1].Contains("RESULT-A") && !hud.Shown[1].Contains("5 castings"), "campaign: " + hud.Shown[1]);
            hud.Session = new CastingWorkspaceSession(dir, "another-campaign");
            hud.Refresh.Tick();
            Expect(!hud.Shown[1].Contains("RESULT-A") && hud.Hover("long") == hud.Shown[1], "its session: " + hud.Shown[1]);
            hud.Session = session;
            hud.Campaign = PartyCampaign;
            hud.Refresh.Tick();
            Expect(hud.Shown[1].Contains("RESULT-A"), "back: " + hud.Shown[1]);
            hud.Texts.ForgetPresses();
            hud.Refresh.Tick();
            Expect(hud.Shown[1] == idle, "forgotten: " + hud.Shown[1]);
            string language = PlannerText.Language;
            try
            {
                PlannerText.Language = PlannerLanguage.Chinese;
                hud.Refresh.Tick();
                Expect(hud.Shown[1] != idle && hud.Shown[1].Contains("5"), "language: " + hud.Shown[1]);
            }
            finally { PlannerText.Language = language; }
            // The Classic planner's run state counts as a change too.
            hud.Refresh.Tick();
            int written = hud.Written;
            hud.ClassicRunning = true;
            hud.Refresh.Tick();
            hud.Refresh.Tick();
            Expect(hud.Written == written + 4, "classic run: " + (hud.Written - written));
            Expect(boundary.Submissions == 0, "a tooltip ran something");
            // A stale tooltip decides nothing: the press uses the party it is given.
            CastingRunPolicy.Apply(session, null, "long", solo);
            Expect(boundary.Submissions == 1 && boundary.LastProjection.CastingIds.Count == 5, "the press");
            Expect(PartyIntent(session.Document) == PartyIntent(CapitalDocument()), "the plan changed");
        }

        // The open workspace's own delegates: one cached snapshot to render,
        // a fresh one on demand, and who is here at this moment.
        private static void TestPartyClearPress(string root)
        {
            foreach (string moved in new[] { "none", "joined", "pet", "unreadable", "throws" })
            {
                string dir;
                CastingWorkspaceSession session = PartySession(root, "clear-press-" + moved, CapitalDocument(), out dir);
                string[] here = { "unit-bard" };
                CastingWorkspaceInputs cached = null;
                int fresh = 0;
                var shown = new WorkspaceDisplaySnapshot(() => cached ?? (cached = PartyOf(here)),
                    () => { fresh++; return cached = PartyOf(here); });
                bool failed = false;
                Func<IEnumerable<string>> live = () =>
                {
                    if (failed) throw new InvalidOperationException("no party");
                    return here;
                };
                session.BuildGraph(shown.Draw());
                string before = PartyIntent(session.Document), files = ProblemFiles(dir);
                string refusal;
                ClearPlanConfirmation asked = session.AskClearPlan(shown, live, out refusal);
                Expect(asked.HiddenCount == 40 && fresh == 0, "asked: " + asked.Message);
                if (moved == "joined") here = new[] { "unit-bard", "unit-cleric" };
                if (moved == "pet") here = new[] { "unit-bard", "unit-t3" };
                if (moved == "unreadable") here = new string[0];
                if (moved == "throws") failed = true;
                // Rendering cannot notice: the snapshot is the same object.
                Expect(session.IsClearPlanCurrent(asked), "fixture: the displayed snapshot is stale");
                AuthoringEditResult pressed = session.ConfirmClearPlan(asked, shown, live);
                if (moved == "none")
                {
                    Expect(pressed.Applied && fresh == 0 && session.Document.Castings.Count == 0, "clear: " + pressed.Reason);
                    Expect(session.Undo() && PartyIntent(session.Document) == before && !session.CanUndo, "Undo");
                    continue;
                }
                Expect(!pressed.Applied && PartyIntent(session.Document) == before && ProblemFiles(dir) == files &&
                    !session.CanUndo && fresh == (moved == "joined" || moved == "pet" ? 1 : 0), moved + ": the plan was edited or not read afresh");
                Expect(pressed.Reason == PlannerText.Get(moved == "joined" || moved == "pet" ? "clear.partyChanged"
                    : "clear.partyUnreadable"), moved + ": " + pressed.Reason);
                Expect(!session.ConfirmClearPlan(asked, shown, () => new[] { "unit-bard" }).Applied,
                    moved + ": the old question still works");
                if (moved != "joined") continue;
                ClearPlanConfirmation again = session.AskClearPlan(shown, live, out refusal);
                Expect(again.HiddenCount < 40 && session.ConfirmClearPlan(again, shown, live).Applied &&
                    session.UndoRestoresClearedCount == 45, "the current question: " + again.Message);
                Expect(session.Undo() && PartyIntent(session.Document) == before, "one Undo restores the whole plan");
            }
            string view = ProductionSource("UI", "CastingWorkspaceScreenView.ClearPlan.cs");
            Expect(MemberBody(view, "private void ConfirmClearPlan(").Contains(
                    "_session.ConfirmClearPlan(_clearConfirmation, _shown, _currentUnitIds)") &&
                !MemberBody(view, "private void TickClearPlan(").Contains("_currentUnitIds") &&
                ProductionSource("UI", "BuffPlannerUiRoot.cs").Replace("\r\n", "\n").Contains(
                    "BuildCastingWorkspaceInputs, BuildFreshCastingWorkspaceInputs,\n" +
                    "                    KingmakerPartySnapshotBuilder.CurrentUnitIds,"),
                "the Clear button does not read the party when pressed");
        }

        // The latest edit is in the list although its save failed.
        private static void TestPartyPlanSaveFailure(string root)
        {
            string dir;
            CastingWorkspaceSession session = PartySession(root, "plan-save", CapitalDocument(), out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            session.BuildGraph(solo);
            string path = new CastingPlanRepository(dir).GetProfilePath(PartyCampaign), disk = File.ReadAllText(path);
            Expect(WorkspaceFooterText.DetailSaveStatus(session.FooterSaveState).Length == 0, "an idle save line");
            string language = PlannerText.Language;
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                session.FocusCasting("cast-13");
                Expect(session.RemoveFocusedCasting().Applied, "edit");
                Expect(File.ReadAllText(path) == disk && session.BuildSavedPlan(solo)[0].Castings.Count == 44,
                    "fixture: the list is ahead of the file");
                foreach (string shown in new[] { PlannerLanguage.English, PlannerLanguage.Chinese })
                    try
                    {
                        PlannerText.Language = shown;
                        string status = WorkspaceFooterText.DetailSaveStatus(session.FooterSaveState);
                        Expect(status.StartsWith(WorkspaceFooterText.SaveProblem(session.FooterSaveState),
                                StringComparison.Ordinal) &&
                            status.Contains(WorkspaceFooterText.RecoveryCaption(WorkspaceFooterText.RetrySaveAction)),
                            shown + ": " + status);
                    }
                    finally { PlannerText.Language = language; }
            }
            Expect(session.RetryFailedSave() && File.ReadAllText(path) != disk &&
                WorkspaceFooterText.DetailSaveStatus(session.FooterSaveState).Length == 0, "the warning outlived the retry");
            string rebuild = MemberBody(ProductionSource("UI", "CastingWorkspaceScreenView.SavedPlan.cs"),
                "private void RebuildSavedPlan(");
            Expect(rebuild.Contains("ShowDetailSaveStatus();"), "the plan list does not show the save state");
        }

        private static void TestPartyPlanFrameEvidence()
        {
            string[] rows = { "Saved.cast-13/Position=#13", "Saved.cast-13/Buff=Bless", "Saved.cast-20/Position=#20" };
            Expect(SavedPlanEvidence.Describe(true, 45, true, true, rows) == "confirmed:saved-plan:rows=2,visibleCells=3", "rows");
            Expect(SavedPlanEvidence.Describe(true, 45, true, true, new[] { "Group.long/Text=Long", "SavedPlanColumns/Buff=Buff" })
                .StartsWith("mismatch:", StringComparison.Ordinal), "headings alone were accepted");
            Expect(SavedPlanEvidence.Describe(true, 45, false, true, rows) == "mismatch:saved-plan-layer" &&
                SavedPlanEvidence.Describe(true, 45, true, false, rows) == "mismatch:saved-plan-column-labels" &&
                SavedPlanEvidence.Describe(false, 45, true, true, rows) == "missing:saved-plan", "a broken frame was accepted");
            Expect(SavedPlanEvidence.Describe(true, 0, false, true, new string[0]) == "confirmed:saved-plan:empty" &&
                SavedPlanEvidence.Describe(true, 45, false, true, new string[0]).StartsWith("mismatch:", StringComparison.Ordinal),
                "an empty plan and an empty screen are told apart");
            Expect(!SavedPlanEvidence.IsRow("SavedPlanColumns") && !SavedPlanEvidence.IsRow("Pool.x") &&
                SavedPlanEvidence.IsRow("Saved.cast-1"), "row names");
            // The labels are no longer list content, so the first routine is
            // the list's top and a later one starts at the viewport's top.
            Expect(SavedPlanScroll.Position(4f, 1600f, 400f) > 0.99f &&
                Math.Abs((1f - SavedPlanScroll.Position(600f, 1600f, 400f)) * 1200f - 600f) < 0.01f, "opening position");
            string list = MemberBody(ProductionSource("UI", "CastingWorkspaceScreenView.SavedPlan.cs"),
                "private void RebuildSavedPlan(");
            Expect(!list.Contains("party.plan.position"), "the column labels scroll with the list");
        }

        // One open menu: the press retires three castings in two routines.
        private static void TestPartyControllerRecount(string root)
        {
            string dir = RemovalDir(root, "party-menu", RemovalDocument());
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            CastingWorkspaceInputs inputs = RemovalInputs(new RemovalParty(), MindBlankRemoved());
            int reads = 0;
            var menu = new ControllerRoutineModel(session, null,
                id => { session.Apply(CastingApplyMode.Ordinary, id, inputs); return true; },
                () => { }, () => false, () => null,
                partyUnitIds: () => { reads++; return RemovalUnits; });
            string[] before = { menu.Row(0), menu.Row(1) };
            menu.Row(0); menu.Row(1); menu.Row(2);
            Expect(before[0] == PlannerText.Get("routine.runCount", "Long", 3) &&
                before[1] == PlannerText.Get("routine.runCount", "Important", 1) && reads == 1,
                "before: " + string.Join(" / ", before) + ";reads=" + reads);
            menu.FocusRoutine("long");
            menu.Confirm();
            Expect(session.LastSpellbookReconciliation.RemovedCastingIds.Count == 3, "fixture: nothing was retired");
            Expect(menu.Row(0) == PlannerText.Get("routine.runCount", "Long", 1) &&
                menu.Row(1) == PlannerText.Get("routine.runCount", "Important", 0),
                "the open menu kept old counts: " + menu.Row(0) + " / " + menu.Row(1));
            int settled = reads;
            for (int row = 0; row < 60; row++) menu.Row(row % 3);
            Expect(reads == settled, "drawing a row reads the party");
        }

        private static void ExpectListedSelection(CastingGraphView view, string where)
        {
            Expect(string.IsNullOrEmpty(view.SelectedSourceId) ||
                view.Catalogue.Any(value => value.SourceId == view.SelectedSourceId),
                where + ": the selected buff is not listed: " + view.SelectedSourceId + ";" + view.SelectedSourceCaption);
        }

        // A companion's buff with no casting is browsed, then they leave.
        private static void TestPartySelectionCatalogue(string root)
        {
            string dir;
            CastingWorkspaceSession session = PartySession(root, "browse", PartyDocument(new[]
                { PartyCasting("mine", "unit-bard", "unit-bard") }), out dir);
            CastingWorkspaceInputs full = GraphInputs(), solo = PartyOf("unit-bard");
            session.SelectRoutine("long");
            session.SelectGraphBuff(GraphSourceM, full);
            Expect(session.BuildGraph(full).SelectedSourceId == GraphSourceM, "fixture: the mutagen is selected");
            CastingGraphView view = session.BuildGraph(solo);
            ExpectListedSelection(view, "after leaving");
            Expect(view.SelectedSourceId == GraphSourceA && session.Draft.SourceId == GraphSourceA,
                "no fallback: " + view.SelectedSourceId);
            // Nobody here can cast anything and nothing is planned for them.
            session = PartySession(root, "browse-none", PartyDocument(new PlannedCasting[0]), out dir);
            session.SelectGraphBuff(GraphSourceM, full);
            session.BuildGraph(full);
            CastingWorkspaceInputs idle = PartyOf("unit-t2");
            Expect(idle.ProviderOptions.Count == 0, "fixture: unit-t2 provides nothing");
            view = session.BuildGraph(idle);
            Expect(string.IsNullOrEmpty(view.SelectedSourceId) &&
                view.SelectedSourceCaption == PlannerText.Get("authoring.noneSelected"),
                "a selection without a buff: " + view.SelectedSourceId + ";" + view.SelectedSourceCaption);
        }

        private static void TestPartySelectionRepair(string root)
        {
            const string gone = "source-gone";
            var goneAbility = new AbilityKey("gone-spell", null, 0, SourceKind.Spellbook, string.Empty);
            string dir;
            CastingWorkspaceSession session = PartySession(root, "browse-repair", PartyDocument(new[]
            {
                PartyCasting("mine", "unit-bard", "unit-bard"),
                DirectCasting("lost", "long", "unit-bard", "unit-bard", gone, goneAbility, null, "book-bard")
            }), out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            session.SelectRoutine("long");
            session.SelectGraphBuff(gone, solo);
            Expect(session.BuildGraph(solo).SelectedSourceId == gone, "fixture: the repair entry is selected");
            session.FocusCasting("lost");
            Expect(session.RemoveFocusedCasting().Applied, "the lost casting cannot be removed");
            CastingGraphView view = session.BuildGraph(solo);
            ExpectListedSelection(view, "after the last repair");
            Expect(view.SelectedSourceId == GraphSourceA, "no fallback: " + view.SelectedSourceId);
            // Undo brings the entry back and it can be chosen again.
            Expect(session.Undo(), "undo");
            session.SelectGraphBuff(gone, solo);
            Expect(session.BuildGraph(solo).SelectedSourceId == gone, "the restored entry cannot be chosen");
        }

        // A spontaneous caster deleted their Extended version and still knows
        // the plain spell.
        private static void TestPartyMetamagicVersion(string root)
        {
            CastingPlanDocument document = RemovalDocument();
            PlannedCasting plain = document.Castings.Single(value => value.CastingId == "cast-mb-sayan");
            var extended = new PlannedCasting(plain.CastingId, plain.RoutineId, plain.Order, plain.SourceId,
                ExtendedMindBlankAbility, plain.CasterUnitId, plain.SpellbookGuid, plain.TargetMode,
                plain.DirectTargetUnitId, plain.Origin, null, null, null, plain.ExistingEffectPolicy, null,
                CastingAuthoringState.Ready, null);
            document = new CastingPlanDocument(document.CampaignId, document.Routines,
                document.Castings.Select(value => value.CastingId == plain.CastingId ? extended : value));
            string dir = RemovalDir(root, "party-version", document);
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            string files = ProblemFiles(dir), intent = session.DocumentIntentSignature();
            Func<AbilityKey[], CastingWorkspaceInputs> knows = spells => RemovalInputs(
                new RemovalParty { FelixMindBlankSlots = 1, LeinnaMindBlankSlots = 1 },
                new PartySpellbookMembership(true, null, new[]
                {
                    Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared, Held(HeroismAbility), Held(MindBlankAbility)),
                    Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                    Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, spells.Select(value => Held(value)).ToArray())
                }, new[] { new KeyValuePair<string, string>(MindBlankGuid, "Mind Blank") }));
            Func<AbilityKey[], ResolvedCasting> compiled = spells =>
                session.CompilePlan(knows(spells)).CastingById("cast-mb-sayan");
            ResolvedCasting version = compiled(new[] { MindBlankAbility });
            string why = string.Join("; ", version.ReadinessReasons.Select(WorkspaceReasonText.Describe).ToArray());
            Expect(version.Readiness == ResolvedCastingReadiness.Blocked, "ready: " + version.Readiness);
            Expect(!why.Contains("no longer knows") && why.Contains("version") && why.Contains("metamagic"),
                "the plain spell is still known, yet: " + why);
            // Neither version left: then the spell itself is what is missing.
            why = string.Join("; ", compiled(new AbilityKey[0]).ReadinessReasons.Select(WorkspaceReasonText.Describe).ToArray());
            Expect(why.Contains("no longer knows this spell"), "forgotten: " + why);
            Expect(!session.ReconcileSpellbookRemovals(knows(new[] { MindBlankAbility })).Applied &&
                session.DocumentIntentSignature() == intent && ProblemFiles(dir) == files && !session.CanUndo &&
                session.Document.Castings.Single(value => value.CastingId == "cast-mb-sayan").Ability.MetamagicMask ==
                    ExtendedMindBlankAbility.MetamagicMask, "the assignment was changed instead of waiting for a repair");
        }

        // A record is judged by the casting's whole state, not by a word in it.
        private static void TestPartyRemovalEvidence()
        {
            Func<string, IList<string>> judged = readiness =>
            {
                PhysicalWorkspaceRecord record = GoodRemovalScenarioRecord();
                record.RemovalForgottenReadiness = readiness;
                return record.RemovalScenarioViolations();
            };
            string caster = GoodRemovalScenarioRecord().RemovalKnownCaster;
            Expect(judged("Blocked:spell-no-longer-known:" + caster).Count == 0, "the true record is refused: " +
                string.Join("|", judged("Blocked:spell-no-longer-known:" + caster).ToArray()));
            foreach (string false_ in new[]
                {
                    "Ready:spell-no-longer-known:" + caster, "Draft:spell-no-longer-known:" + caster,
                    "Blocked:spell-no-longer-known:unit-linzi", "Blocked:spell-no-longer-known:" + caster + "-other",
                    "Blocked:spell-no-longer-known:", "Blocked:caster-not-capable:" + caster,
                    "Blocked:target-not-conscious:x,spell-no-longer-known:" + caster, "absent", null
                })
                Expect(judged(false_).Any(value => value.StartsWith("removal:forgotten-reason:", StringComparison.Ordinal)),
                    "accepted: " + (false_ ?? "none"));
        }

        // The list shows the plan in memory, which a failed save has not
        // reached, so none of its own text may call it saved.
        private static void TestPartyPlanWording()
        {
            string folder = Path.Combine(FindRepositoryRoot(), "src", "KingmakerBuffPlanner", "Localization");
            foreach (string file in new[] { "enGB.json", "zhCN.json" })
                foreach (var pair in Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(folder, file))))
                {
                    string text = (string)pair.Value;
                    if (pair.Key.StartsWith("party.plan.", StringComparison.Ordinal))
                        Expect(text.IndexOf("save", StringComparison.OrdinalIgnoreCase) < 0 && !text.Contains("\u4fdd\u5b58"),
                            file + " " + pair.Key + ": " + text);
                }
        }
    }
}
