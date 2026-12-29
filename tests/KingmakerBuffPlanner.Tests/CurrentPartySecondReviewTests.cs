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
using KingmakerBuffPlanner.UI;

namespace KingmakerBuffPlanner.Tests
{
    // Regressions for the second review of the current-party change.
    internal static partial class Program
    {
        private static void RunCurrentPartySecondReviewTests(string root)
        {
            foreach (string way in new[] { "cancel", "expired", "confirm" })
            {
                string value = way;
                Run("current-party-clear-dismissed-by-" + value + "-leaves-a-true-graph",
                    () => TestClearDismissal(root, value));
            }
            Run("current-party-clear-survives-failed-discovery", () => TestClearFailedDiscovery(root));
            Run("current-party-unread-party-lets-no-command-through", () => TestUnreadPartyCommands(root));
            Run("current-party-selection-after-refusal-and-removal", () => TestSelectionAfterRefusal(root));
            Run("current-party-complete-plan-recovery-names-its-window", () => TestPlanRecoveryWording(root));
            Run("current-party-hud-shows-a-mode-change-without-hover", () => TestHudModeChange(root));
        }

        // The open workspace without Unity: the root's cached snapshot and
        // fresh discovery, the graph as last drawn, the Clear dialog behind
        // its real input gate, and the click a portrait makes.
        private sealed class OpenWorkspace
        {
            internal readonly CastingWorkspaceSession Session;
            internal string[] Here;
            internal string[] Listed;       // what the party reader says; null follows Here
            internal bool DiscoveryFails;
            internal int Discoveries;
            internal readonly WorkspaceDisplaySnapshot Shown;
            internal CastingGraphView Drawn;
            internal int Redraws;
            internal string Notice;
            internal ClearPlanConfirmation Question;
            internal readonly WorkspaceModalInputGate Gate = new WorkspaceModalInputGate();
            internal int Frame = 1;
            private bool _model = true;
            private CastingWorkspaceInputs _cached;

            internal OpenWorkspace(CastingWorkspaceSession session, params string[] here)
            {
                Session = session;
                Here = here;
                Shown = new WorkspaceDisplaySnapshot(Display, Discover);
                Draw();
            }

            // BuffPlannerUiRoot.BuildCastingWorkspaceInputs.
            private CastingWorkspaceInputs Display()
            {
                if (!_model) throw new InvalidOperationException("Discovery has not produced a party model yet.");
                return _cached ?? (_cached = PartyOf(Here));
            }

            // BuffPlannerUiRoot.BuildFreshCastingWorkspaceInputs: a failed
            // refresh drops the model before it throws.
            private CastingWorkspaceInputs Discover()
            {
                Discoveries++;
                _model = !DiscoveryFails;
                if (DiscoveryFails) throw new InvalidOperationException("discovery failed");
                return _cached = PartyOf(Here);
            }

            private IEnumerable<string> Live()
            {
                string[] listed = Listed ?? Here;
                if (listed.Length == 1 && listed[0] == "throws") throw new InvalidOperationException("no party");
                return listed;
            }

            // CastingWorkspaceScreenView.RefreshView.
            internal void Draw()
            {
                Redraws++;
                Drawn = Session.BuildGraph(Shown.Draw());
            }

            internal void OpenClear()
            {
                Notice = null;
                Question = Session.AskClearPlan(Shown, Live, out string refusal);
                if (Shown.NeedsRedraw) Draw();
                if (Question == null) { Notice = refusal; return; }
                Gate.Open(Frame);
                Settle();
            }

            // CloseClearPlan, from Cancel, Escape, controller Back or expiry.
            internal void Dismiss(bool redraw = false)
            {
                Session.CancelClearPlan();
                Question = null;
                Gate.Close(Frame);
                if (redraw || Shown.NeedsRedraw) Draw();
            }

            internal AuthoringEditResult Confirm()
            {
                AuthoringEditResult result = Session.ConfirmClearPlan(Question, Shown, Live);
                Notice = result.Reason;
                Dismiss(true);
                return result;
            }

            // Neutral frames until the gate lets the background take input.
            internal void Settle()
            {
                for (int count = 0; count < 4; count++) Gate.Observe(true, ++Frame);
            }

            internal CastingGraphClickResult Click(string unitId)
            {
                Expect(!Gate.BlocksBackground, "the background is not interactive yet");
                CastingGraphClickResult result = null;
                Command(() => result = Session.ClickGraphRecipient(unitId, Shown.Drawn));
                return result;
            }

            // CastingWorkspaceScreenView.Command.
            internal void Command(Action action, bool readsParty = true)
            {
                string unread = null;
                if (readsParty && !Shown.AllowsCommand(out unread)) Notice = unread;
                else action();
                Draw();
            }

            // A run elsewhere drops the root's cached snapshot.
            internal void Forget() { _cached = null; }
            internal void Read() { Shown.TryReadAfresh(); }

            internal string Portrait(string unitId) { return Drawn.TargetById(unitId).Action.ToString(); }
            internal bool Draws(string castingId) { return Drawn.Castings.Any(value => value.CastingId == castingId); }
        }

        // The capital example after the player removed #13: the cleric's #12
        // still gives Linzi the same buff, but only while the cleric is here.
        private static OpenWorkspace CapitalWithoutThirteen(string root, string name, out string dir, params string[] here)
        {
            CastingPlanDocument all = CapitalDocument();
            CastingWorkspaceSession session = PartySession(root, name, PartyDocument(
                all.Castings.Where(value => value.CastingId != "cast-13")), out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            session.SelectRoutine("long");
            session.SelectGraphBuff(GraphSourceA, solo);
            session.SelectGraphCaster("unit-bard", solo);
            // The bard has two books with this buff.
            Expect(session.SelectGraphSource(solo.ProviderOptions.First(value => value.Provider.Key.SpellbookGuid ==
                "book-bard" && value.Provider.Key.Ability.Equals(GraphAbilityA)).Provider.Key.Canonical, solo).Applied,
                "fixture: the exact book");
            return new OpenWorkspace(session, here);
        }

        private static void TestClearDismissal(string root, string way)
        {
            foreach (bool joins in new[] { true, false })
            {
                string dir, told = way + (joins ? ", cleric joins: " : ", cleric leaves: ");
                string[] alone = { "unit-bard" }, both = { "unit-bard", "unit-cleric" };
                OpenWorkspace open = CapitalWithoutThirteen(root, "dismiss-" + way + joins, out dir, joins ? alone : both);
                string plan = PartyIntent(open.Session.Document), files = ProblemFiles(dir);
                Expect(open.Portrait("unit-bard") == (joins ? "Add" : "Remove") && open.Draws("cast-12") == !joins,
                    "fixture: " + open.Portrait("unit-bard") + ";" + open.Drawn.TargetById("unit-bard").IllegalReason + ";" + open.Drawn.TargetById("unit-bard").Hint + ";caster=" + open.Session.Draft.CasterUnitId);
                if (way == "confirm")
                {
                    // Changed between the question and the press.
                    open.OpenClear();
                    open.Here = joins ? both : alone;
                    Expect(!open.Confirm().Applied, told + "cleared for another party");
                }
                else
                {
                    open.Here = joins ? both : alone;
                    open.OpenClear();
                    Expect(open.Question != null && open.Discoveries == 1, told + "no question");
                    if (way == "expired")
                        open.Session.SetExecutionMode(open.Session.ExecutionMode == "instant" ? "animated" : "instant");
                    Expect(open.Session.IsClearPlanCurrent(open.Question) == (way != "expired"), told + "fixture: expiry");
                    if (way == "expired") files = ProblemFiles(dir);
                    // The question itself drew the party it was about.
                    int drawn = open.Redraws;
                    open.Dismiss(way == "expired");
                    Expect(open.Redraws == drawn + (way == "expired" ? 1 : 0), told + "needless redraw");
                }
                Expect(open.Gate.BlocksBackground, told + "input resumed before the graph was settled");
                Expect(open.Draws("cast-12") == joins, told + "#12 drawn=" + !joins);
                Expect(open.Portrait("unit-bard") == (joins ? "Remove" : "Add"),
                    told + "the portrait still says " + open.Portrait("unit-bard"));
                Expect(PartyIntent(open.Session.Document) == plan && ProblemFiles(dir) == files &&
                    (way == "expired" || !open.Session.CanUndo), told + "opening and leaving changed the plan");
                open.Settle();
                string says = open.Portrait("unit-bard");
                CastingGraphClickResult click = open.Click("unit-bard");
                Expect(click.Outcome.ToString() == (says == "Add" ? "Added" : "Removed") &&
                    open.Session.Document.Castings.Any(value => value.CastingId == "cast-12") == (says == "Add"),
                    told + "said " + says + ", did " + click.Outcome);
                Expect(open.Session.Undo() && PartyIntent(open.Session.Document) == plan, told + "Undo");
            }
        }

        private static void TestClearFailedDiscovery(string root)
        {
            foreach (string when in new[] { "opening", "pressing", "ids", "throws" })
            {
                string dir;
                CastingWorkspaceSession session = PartySession(root, "clear-fails-" + when, CapitalDocument(), out dir);
                var open = new OpenWorkspace(session, "unit-bard");
                string plan = PartyIntent(session.Document), files = ProblemFiles(dir);
                ClearPlanConfirmation old = null;
                if (when == "pressing")
                {
                    open.OpenClear();
                    old = open.Question;
                    Expect(old != null, "fixture: no question");
                }
                open.Here = new[] { "unit-bard", "unit-cleric" };
                if (when == "ids") open.Listed = new string[0];
                else if (when == "throws") open.Listed = new[] { "throws" };
                else open.DiscoveryFails = true;
                if (when == "pressing") Expect(!open.Confirm().Applied, when + ": cleared unread");
                else open.OpenClear();
                Expect(open.Question == null, when + ": a question was asked about an unread party");
                Expect(open.Notice == PlannerText.Get("clear.partyUnreadable"), when + ": " + open.Notice);
                Expect(open.Drawn != null && !open.Draws("cast-12"), when + ": the graph is gone or moved on");
                Expect(PartyIntent(session.Document) == plan && ProblemFiles(dir) == files && !session.CanUndo,
                    when + ": the failure changed the plan");
                // Discovery recovers. The old question stays dead.
                open.Listed = null;
                open.DiscoveryFails = false;
                if (old != null)
                {
                    open.Question = old;
                    Expect(!open.Confirm().Applied && PartyIntent(session.Document) == plan, when + ": the old question works");
                }
                open.Settle();
                open.OpenClear();
                Expect(open.Question != null && open.Draws("cast-12"), when + ": no new question: " + open.Notice);
                Expect(open.Confirm().Applied && session.Document.Castings.Count == 0, when + ": the new question fails");
                Expect(session.Undo() && PartyIntent(session.Document) == plan && session.Document.Castings.Count == 45 &&
                    !session.CanUndo, when + ": one Undo");
            }
        }

        // A picture that could not be renewed is for looking at only.
        private static void TestUnreadPartyCommands(string root)
        {
            string dir;
            OpenWorkspace open = CapitalWithoutThirteen(root, "unread", out dir, "unit-bard");
            string plan = PartyIntent(open.Session.Document), files = ProblemFiles(dir);
            open.Here = new[] { "unit-bard", "unit-cleric" };
            open.DiscoveryFails = true;
            open.Read();
            // Looking, resizing and hovering redraw from the last good picture.
            open.Draw();
            Expect(open.Shown.Unread && open.Portrait("unit-bard") == "Add" && open.Discoveries == 1, "the picture");
            Expect(open.Click("unit-bard") == null && open.Discoveries == 2 &&
                open.Notice == PlannerText.Get("workspace.notice.partyUnreadable"), "a click went through: " + open.Notice);
            // Undo and saving again need nobody's party.
            bool ran = false;
            open.Command(() => ran = true, false);
            Expect(ran && open.Discoveries == 2, "Undo waits for the party");
            open.DiscoveryFails = false;
            Expect(open.Click("unit-bard") == null && !open.Shown.Unread &&
                open.Notice == PlannerText.Get("workspace.notice.partyReadAgain") &&
                open.Portrait("unit-bard") == "Remove" && open.Draws("cast-12"), "the click chosen from the old picture");
            Expect(PartyIntent(open.Session.Document) == plan && ProblemFiles(dir) == files && !open.Session.CanUndo,
                "the plan changed");
            Expect(open.Click("unit-bard").Outcome == CastingGraphClickOutcome.Removed && open.Discoveries == 3, "the next click");
            Expect(open.Session.Undo() && PartyIntent(open.Session.Document) == plan, "Undo");
            open.Draw();
            // A snapshot replaced unseen decides nothing before it is drawn.
            open.Here = new[] { "unit-bard" };
            open.Forget();
            Expect(open.Portrait("unit-bard") == "Remove" && open.Click("unit-bard").Outcome ==
                CastingGraphClickOutcome.Removed && !open.Session.Document.Castings.Any(value => value.CastingId == "cast-12"),
                "the click did something else than the portrait said");
            // Nothing was ever read: opening still fails.
            var never = new WorkspaceDisplaySnapshot(() => { throw new InvalidOperationException("none"); }, () => null);
            bool threw = false;
            try { never.Draw(); } catch (InvalidOperationException) { threw = true; }
            Expect(threw && never.Unread == false && !never.TryReadAfresh() && never.Unread, "a workspace opened without a party");

            string clear = ProductionSource("UI", "CastingWorkspaceScreenView.ClearPlan.cs"),
                view = ProductionSource("UI", "CastingWorkspaceScreenView.cs");
            string close = MemberBody(clear, "private void CloseClearPlan("), ask = MemberBody(clear, "private void OpenClearPlan("),
                command = MemberBody(view, "private void Command(");
            Expect(close.IndexOf("_clearInput.Close(") >= 0 && close.IndexOf("_clearInput.Close(") < close.IndexOf("RefreshView()") &&
                close.IndexOf("RefreshView()") < close.IndexOf("_controllerNavigation.Rebuild()") &&
                close.Contains("if (redraw || _shown.NeedsRedraw) RefreshView();"), "a way out leaves the old graph");
            Expect(ask.IndexOf("AskClearPlan(_shown,") >= 0 && ask.IndexOf("RefreshView()") > ask.IndexOf("AskClearPlan(_shown,") &&
                ask.IndexOf("RefreshView()") < ask.IndexOf("_clearInput.Open("), "the question covers an old graph");
            Expect(MemberBody(clear, "private void ConfirmClearPlan(").Contains("CloseClearPlan(result.Applied, true);") &&
                MemberBody(clear, "private void TickClearPlan(").Contains("CloseClearPlan(false, true);") &&
                clear.Contains("if (_clearInput.Take(Time.frameCount)) CloseClearPlan(false);") &&
                MemberBody(view, "internal bool HandleEscape(").Contains("if (ClearPlanOpen) { CloseClearPlan(false); return true; }"),
                "a dismissal that does not redraw");
            Expect(MemberBody(view, "internal void RefreshView(").Contains("_shown.Draw()") && !view.Contains("_inputs()") &&
                !view.Contains("_freshInputs()") && !clear.Contains("_inputs") && !clear.Contains("_freshInputs") &&
                command.IndexOf("AllowsCommand(") < command.IndexOf("action()"), "a second reader of the party");
            Expect(!MemberBody(clear, "private void TickClearPlan(").Contains("_shown"), "a party read each frame");
        }

        // Require full plan, Run, and the refusal itself opens the casting
        // that the player then removes.
        private static void TestSelectionAfterRefusal(string root)
        {
            const string gone = "source-gone", lost = "source-lost";
            Func<string, string, PlannedCasting> missing = (id, source) => DirectCasting(id, "long", "unit-bard", "unit-bard",
                source, new AbilityKey(source + "-spell", null, 0, SourceKind.Spellbook, string.Empty), null, "book-bard");
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            Func<string, PlannedCasting[], CastingWorkspaceSession> refused = (name, castings) =>
            {
                string dir;
                CastingWorkspaceSession session = PartySession(root, name, PartyDocument(castings), out dir,
                    ExecutionProfile.RequireFullPlan, new CountingDispatchBoundary());
                session.SelectRoutine("long");
                session.BuildGraph(solo);
                Expect(!session.Apply(session.ApplyMode, "long", solo).Allowed && session.ProblemNavigation.Active,
                    "fixture: the run was not refused");
                Expect(session.BuildGraph(solo).SelectedSourceId == gone, "fixture: the refusal shows another casting");
                return session;
            };
            CastingWorkspaceSession one = refused("refused-one", new[]
                { PartyCasting("mine", "unit-bard", "unit-bard"), missing("gone", gone) });
            Expect(one.EditingFocusCastingId == "gone" && one.RemoveFocusedCasting().Applied, "remove");
            CastingGraphView first = one.BuildGraph(solo);
            ExpectListedSelection(first, "first redraw");
            Expect(first.SelectedSourceId == GraphSourceA && !one.ProblemNavigation.Active &&
                first.SelectedSourceCaption != PlannerText.Get("authoring.unnamedSource"),
                "first redraw: " + first.SelectedSourceId + ";" + first.SelectedSourceCaption);
            Expect(one.BuildGraph(solo).SelectedSourceId == GraphSourceA, "a valid selection moved");
            Expect(one.Undo(), "undo");
            Expect(one.BuildGraph(solo).Catalogue.Any(value => value.Source.SourceId == gone) &&
                one.Document.Castings.Any(value => value.CastingId == "gone"), "Undo lost the repair entry");

            CastingWorkspaceSession two = refused("refused-two", new[]
                { PartyCasting("mine", "unit-bard", "unit-bard"), missing("gone", gone), missing("lost", lost) });
            Expect(two.RemoveFocusedCasting().Applied, "remove one of two");
            CastingGraphView next = two.BuildGraph(solo);
            Expect(two.ProblemNavigation.Active && next.FocusedCastingId == "lost" && next.SelectedSourceId == lost,
                "the next problem is not shown: " + next.FocusedCastingId + ";" + next.SelectedSourceId);

            // Nothing else planned and nobody here casts anything.
            CastingWorkspaceInputs idle = PartyOf("unit-t2");
            string folder;
            CastingWorkspaceSession last = PartySession(root, "refused-last", PartyDocument(new[]
            {
                DirectCasting("gone", "long", "unit-t2", "unit-t2", gone,
                    new AbilityKey("gone-spell", null, 0, SourceKind.Spellbook, string.Empty), null, null)
            }), out folder, ExecutionProfile.RequireFullPlan, new CountingDispatchBoundary());
            last.SelectRoutine("long");
            last.BuildGraph(idle);
            Expect(!last.Apply(last.ApplyMode, "long", idle).Allowed && last.ProblemNavigation.Active &&
                last.RemoveFocusedCasting().Applied, "fixture: the last entry");
            CastingGraphView empty = last.BuildGraph(idle);
            Expect(string.IsNullOrEmpty(empty.SelectedSourceId) &&
                empty.SelectedSourceCaption == PlannerText.Get("authoring.noneSelected"),
                "an empty list keeps a selection: " + empty.SelectedSourceId + ";" + empty.SelectedSourceCaption);
        }

        // The complete-plan window after a failed save, whole texts.
        private static void TestPlanRecoveryWording(string root)
        {
            string dir, language = PlannerText.Language;
            CastingWorkspaceSession session = PartySession(root, "plan-words", PartyDocument(new[]
            {
                PartyCasting("mine", "unit-bard", "unit-bard"), PartyCasting("other", "unit-bard", "unit-bard", GraphSourceB),
                DirectCasting("nameless", "long", "unit-bard", "unit-bard", "source-gone",
                    new AbilityKey("gone-spell", null, 0, SourceKind.Spellbook, string.Empty), null, "book-bard")
            }), out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            session.BuildGraph(solo);
            string path = new CastingPlanRepository(dir).GetProfilePath(PartyCampaign);
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                session.FocusCasting("other");
                Expect(session.RemoveFocusedCasting().Applied, "edit");
                foreach (var text in new[]
                {
                    new { Language = PlannerLanguage.English, Close = " Close this window to ", Buff = "Buff (name not available)",
                        Saved = "saved buff", Other = "Resources" },
                    new { Language = PlannerLanguage.Chinese, Close = " \u8bf7\u5173\u95ed\u6b64\u7a97\u53e3\uff0c\u518d\u70b9\u51fb",
                        Buff = "\u589e\u76ca\uff08\u65e0\u6cd5\u83b7\u53d6\u540d\u79f0\uff09",
                        Saved = "\u5df2\u4fdd\u5b58\u7684\u589e\u76ca", Other = "\u201c\u8d44\u6e90\u201d" }
                })
                    try
                    {
                        PlannerText.Language = text.Language;
                        string status = WorkspaceFooterText.DetailSaveStatus(session.FooterSaveState);
                        string problem = WorkspaceFooterText.SaveProblem(session.FooterSaveState);
                        string caption = WorkspaceFooterText.RecoveryCaption(WorkspaceFooterText.RetrySaveAction);
                        Expect(status.StartsWith(problem + text.Close, StringComparison.Ordinal) &&
                            status.Substring(problem.Length).Contains(caption) && !status.Contains(text.Other),
                            text.Language + ": " + status);
                        WorkspaceSavedCasting row = session.BuildSavedPlan(solo)[0].Castings
                            .Single(value => value.CastingId == "nameless");
                        Expect(row.Buff == text.Buff, text.Language + ": " + row.Buff);
                        string all = string.Join("|", session.BuildSavedPlan(solo).SelectMany(routine => routine.Castings)
                            .SelectMany(value => new[] { value.Buff, value.Caster, value.Target, value.Absence }).ToArray());
                        Expect(all.IndexOf(text.Saved, StringComparison.OrdinalIgnoreCase) < 0, text.Language + ": " + all);
                    }
                    finally { PlannerText.Language = language; }
            }
            Expect(session.RetryFailedSave() &&
                WorkspaceFooterText.DetailSaveStatus(session.FooterSaveState).Length == 0, "retry");
        }

        private static void TestHudModeChange(string root)
        {
            string dir;
            CastingWorkspaceSession session = PartySession(root, "hud-mode", CapitalDocument(), out dir);
            var hud = new HudFixture(session, "unit-bard");
            hud.Refresh.Tick();
            object plan = session.Document;
            string before = hud.Shown[1], next = session.ExecutionMode == "instant" ? "animated" : "instant";
            session.SetExecutionMode(next);
            hud.Refresh.Tick();
            Expect(ReferenceEquals(plan, session.Document) && hud.Shown[1] != before && hud.Shown[1] == hud.Hover("long"),
                "the mode shown is still: " + hud.Shown[1]);
            int[] work = hud.Work();
            for (int frame = 0; frame < 300; frame++) hud.Refresh.Tick();
            Expect(WorkSince(work, hud.Work()) == "0,0,0,0,0", "idle frames worked: " + WorkSince(work, hud.Work()));
        }
    }
}
