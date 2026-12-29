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
using Newtonsoft.Json.Linq;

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
            Run("current-party-live-scenario-judgement", TestPartyScenarioJudgement);
            Run("current-party-live-scenario-admission-and-routing", TestPartyScenarioAdmission);
        }

        // The open workspace without Unity: the root's cached snapshot and
        // fresh discovery, the graph as last drawn, the Clear dialog behind
        // its real input gate, and the click a portrait makes.
        private sealed class OpenWorkspace
        {
            internal readonly CastingWorkspaceSession Session;
            internal string[] Here;
            internal string[] Listed;       // what the party reader says; null follows Here
            internal bool ListsNobody;      // the party reader returns null
            internal bool DiscoveryFails;
            internal string Untrusted;      // "nobody", "loading" or "no-player": read, but not known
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
                return _cached = Untrusted == null ? PartyOf(Here) : UntrustedParty(Untrusted);
            }

            private IEnumerable<string> Live()
            {
                if (ListsNobody) return null;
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
                if (readsParty && !Shown.AllowsCommand(Live, out unread)) Notice = unread;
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
            // A party that changed unseen: the portrait still says what the old
            // picture means, so the click does nothing but renew it.
            open.Here = new[] { "unit-bard" };
            open.Forget();
            Expect(open.Portrait("unit-bard") == "Remove" && open.Click("unit-bard") == null &&
                PartyIntent(open.Session.Document) == plan && open.Portrait("unit-bard") == "Add" && !open.Draws("cast-12"),
                "the click acted on people who had left");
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

        // Shared with the launcher's own judge (Test-RuntimeLauncherFileWhatIf.ps1).
        private static JObject PartyCases()
        {
            return JObject.Parse(File.ReadAllText(Path.Combine(FindRepositoryRoot(), "tests",
                "KingmakerBuffPlanner.Tests", "Fixtures", "party-change-cases.json")));
        }

        private static PartyChangeRecord GoodPartyRecord() { return PartyRecordFrom((JObject)PartyCases()["good"]); }

        private static PartyChangeRecord PartyRecordFrom(JObject json)
        {
            var record = new PartyChangeRecord
            {
                AwayQuestionShown = (bool)json["awayQuestionShown"],
                AwayQuestionCancelled = (bool)json["awayQuestionCancelled"],
                BackQuestionShown = (bool)json["backQuestionShown"],
                BackQuestionCancelled = (bool)json["backQuestionCancelled"],
                SavedPlanClosed = (bool)json["savedPlanClosed"],
                WorkspaceClosed = (bool)json["workspaceClosed"],
                PartyRestored = (bool)json["partyRestored"]
            };
            Action<List<string>, JToken> fill = (list, values) => list.AddRange(values.Select(value => (string)value));
            foreach (PartyChangeStage stage in new[] { record.Full, record.Away, record.Back })
            {
                JToken value = json[stage.Name];
                fill(stage.Party, value["party"]);
                fill(stage.GraphTargets, value["graphTargets"]);
                fill(stage.GraphCastings, value["graphCastings"]);
                fill(stage.LongPlan, value["longPlan"]);
                stage.GraphHidden = (int?)value["graphHidden"];
                stage.StoredDiff = (string)value["storedDiff"];
                stage.ComputedLongTooltip = (string)value["computedLongTooltip"];
            }
            fill(record.Detached, json["detached"]);
            fill(record.GraphBeforeAwayQuestion, json["graphBeforeAwayQuestion"]);
            fill(record.GraphBeforeBackQuestion, json["graphBeforeBackQuestion"]);
            fill(record.SavedPlanRows, json["savedPlanRows"]);
            fill(record.Notes, json["notes"]);
            fill(record.Failures, json["failures"]);
            fill(record.CleanupFailures, json["cleanupFailures"]);
            fill(record.Unresolved, json["unresolved"]);
            foreach (JToken capture in json["captures"])
                record.Captures.Add(new PartyChangeCapture((string)capture["stage"], (string)capture["sha256"],
                    (bool)capture["nonBlack"], (string)capture["luma"]));
            return record;
        }

        private static void TestPartyScenarioJudgement()
        {
            if (GoodPartyRecord().Violations().Count != 0)
                throw new InvalidOperationException("A clean party run is refused: " +
                    string.Join("|", GoodPartyRecord().Violations().ToArray()));
            if (new PartyChangeRecord().Violations().Count == 0)
                throw new InvalidOperationException("A party run that observed nothing passes.");
            // What the host writes is what both judges are tested on.
            JObject cases = PartyCases();
            JObject written = GoodPartyRecord().ToJson("party-run", 0);
            if (!JToken.DeepEquals(written, cases["good"]))
                throw new InvalidOperationException("The fixture is not what the host writes: " + written);
            foreach (JProperty shared in ((JObject)cases["refusedByBoth"]).Properties())
            {
                var json = (JObject)cases["good"].DeepClone();
                foreach (JProperty change in ((JObject)shared.Value["set"]).Properties())
                    json.SelectToken(System.Text.RegularExpressions.Regex.Replace(change.Name, "\\.([0-9]+)", "[$1]"), true)
                        .Replace(change.Value.DeepClone());
                if (PartyRecordFrom(json).Violations().Count == 0)
                    throw new InvalidOperationException("The host passes what the launcher refuses: " + shared.Name);
            }
            var spoiled = new Dictionary<string, Action<PartyChangeRecord>>
            {
                { "party:nobody-detached", r => r.Detached.Clear() },
                { "party:detached-is-not-who-left", r => r.Away.Party.Add("b") },
                { "party:back-not-the-full-party", r => r.Back.Party.Remove("b") },
                // The reviewed defect: the dialog closes over the older picture.
                { "away:graph-party-is-not-the-party", r => r.Away.GraphTargets.Add("b") },
                { "back:graph-castings:party-stays", r => r.Back.GraphCastings.RemoveRange(1, 2) },
                { "away:graph-hidden:0", r => r.Away.GraphHidden = 0 },
                { "away:long-plan:party-stays,party-caster-away",
                    r => r.Away.LongPlan.Add(PartyChangeRecord.CasterAway) },
                { "away:stored-plan:lost:party-caster-away", r => r.Away.StoredDiff = "lost:party-caster-away" },
                { "back:stored-plan:not-read", r => r.Back.StoredDiff = null },
                { "clear-away:picture-was-not-the-older-one", r => r.GraphBeforeAwayQuestion.Remove("b") },
                { "clear-back:question-not-shown", r => r.BackQuestionShown = false },
                { "clear-away:not-cancelled", r => r.AwayQuestionCancelled = false },
                { "saved-plan:rows:party-stays", r => r.SavedPlanRows.RemoveRange(1, 3) },
                { "saved-plan:not-closed", r => r.SavedPlanClosed = false },
                { "cleanup:workspace-not-closed", r => r.WorkspaceClosed = false },
                { "cleanup:party-not-restored", r => r.PartyRestored = false },
                { "party:blank-or-repeated-member", r => r.Detached.Add("b") },
                { "capture:away:black", r => r.Captures[1] = new PartyChangeCapture("away", new string('1', 64), false, null) },
                { "capture:away:no-file", r => r.Captures[1] = new PartyChangeCapture("away", null, true, null) },
                { "party:control-missing:HiddenPlan", r => r.Failures.Add("party:control-missing:HiddenPlan") }
            };
            foreach (KeyValuePair<string, Action<PartyChangeRecord>> shape in spoiled)
            {
                PartyChangeRecord record = GoodPartyRecord();
                shape.Value(record);
                if (!record.Violations().Contains(shape.Key))
                    throw new InvalidOperationException("The party run was not refused with " + shape.Key + ": " +
                        string.Join("|", record.Violations().ToArray()));
            }
        }

        // No game here: the request the launcher writes, and source wiring.
        private static void TestPartyScenarioAdmission()
        {
            const string scenario = "live-workspace-party";
            if (!RuntimeTestProtocol.IsPartyScenario(scenario) || !RuntimeTestProtocol.IsWorkspaceScenario(scenario) ||
                !RuntimeTestProtocol.IsNoInputWorkspaceScenario(scenario) ||
                RuntimeTestProtocol.IsPhysicalWorkspaceScenario(scenario) ||
                RuntimeTestProtocol.IsAdvancedFamilyScenario(scenario) ||
                RuntimeTestProtocol.IsCastingQualificationScenario(scenario))
                throw new InvalidOperationException("The party scenario is classified wrongly.");
            JObject launcher = JObject.Parse(File.ReadAllText(Path.Combine(FindRepositoryRoot(), "tests",
                "KingmakerBuffPlanner.Tests", "Fixtures", "kbp042-removal-01-runtime-request.json")));
            int serial = 0;
            Func<Action<JToken>, string> admit = change =>
            {
                string id = "party-scenario-" + ++serial;
                string directory = Path.Combine(_protocolEvidenceRoot, id);
                Directory.CreateDirectory(directory);
                var request = (JObject)launcher.DeepClone();
                request["runId"] = id;
                request["scenario"] = scenario;
                request["evidenceDirectory"] = directory;
                request["expectedCommit"] = BuildInfo.Commit;
                request["expectedModVersion"] = BuildInfo.Version;
                ((JObject)request["parameters"]).Remove("physicalExpectation");
                if (change != null) change(request["parameters"]);
                string path = Path.Combine(directory, "runtime-request.json");
                File.WriteAllText(path, request.ToString());
                string rejection;
                return ReadProtocol(new[] { "Kingmaker.exe", RuntimeTestProtocol.ActivationFlag, path },
                    out rejection) == null ? rejection : string.Empty;
            };
            string accepted = admit(null);
            if (accepted.Length != 0)
                throw new InvalidOperationException("The party scenario request is rejected: " + accepted);
            if (admit(p => p["cfAllowance"] = "{}") != "invalid-request:live-save-parameters" ||
                admit(p => p["workingSaveName"] = "Felix main campaign") != "invalid-request:live-save-names" ||
                admit(p =>
                {
                    p["workingSaveName"] = "KBP_ADVANCED_WORKING";
                    p["baselineSaveName"] = "KBP_ADVANCED_BASELINE";
                }) != "invalid-request:live-save-family-scenario")
                throw new InvalidOperationException("The party scenario admits an allowance or another save.");

            string runtime = Path.Combine(FindRepositoryRoot(), "src", "KingmakerBuffPlanner", "RuntimeTesting");
            string host = File.ReadAllText(Path.Combine(runtime, "RuntimeTestHost.cs"));
            string party = File.ReadAllText(Path.Combine(runtime, "RuntimePartyChangeHost.cs"));
            foreach (string route in new[]
                {
                    "_liveUiPhase = PartyScenarioPrePhase;", "_liveUiPhase = PartyScenarioOpenPhase;",
                    "return UpdatePartyScenarioBeforeOpen();", "return UpdatePartyScenarioOpened();"
                })
                if (host.IndexOf(route, StringComparison.Ordinal) < 0)
                    throw new InvalidOperationException("The host does not route the party scenario: " + route);
            // Whatever ends the run, and no picture taken while the next step runs.
            if (!MemberBody(host, "internal void Shutdown(").Contains("EndPartyScenarioAtShutdown(reason);") ||
                !MemberBody(party, "private void EndPartyScenarioAtShutdown(").Contains("_partyEnd.EndNow(") ||
                !MemberBody(host, "private void TryWriteFailure(").Contains("_partyEnd.Outstanding"))
                throw new InvalidOperationException("The host's terminal does not end the party scenario.");
            foreach (string step in new[] { "private bool UpdatePartyScenarioBeforeOpen(", "private bool UpdatePartyScenarioOpened(" })
                if (MemberBody(party, step).IndexOf("_partyEnd.Ending) return RetryPartyEnd();", StringComparison.Ordinal) < 0)
                    throw new InvalidOperationException("A step can follow an unfinished cleanup.");
            if (!MemberBody(party, "private bool PartyCaptured(").Contains("failure = capture.Problem ??") ||
                !MemberBody(party, "private bool PartyCaptured(").Contains("shown.IsStill("))
                throw new InvalidOperationException("The scenario goes on without a usable picture.");
            foreach (string forbidden in new[]
                { " CaptureScreenshot(", "SaveGame", "RequestPhysical(", "ArmCastingFirstGrant", "PressRoutineForRuntime", "PressPartyControl(\"Clear\")" })
                if (party.IndexOf(forbidden, StringComparison.Ordinal) >= 0)
                    throw new InvalidOperationException("The party scenario must not use " + forbidden + ".");
        }
    }
}
