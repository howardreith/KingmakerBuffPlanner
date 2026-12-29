using System;
using System.Collections.Generic;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Planning;
using KingmakerBuffPlanner.RuntimeTesting;
using KingmakerBuffPlanner.UI;

namespace KingmakerBuffPlanner.Tests
{
    // Regressions for the third review of the current-party change.
    internal static partial class Program
    {
        private static void RunCurrentPartyThirdReviewTests(string root)
        {
            foreach (string failure in UnreadableParties)
            {
                string value = failure;
                Run("current-party-unreadable-" + value + "-lets-no-stale-click-through",
                    () => TestStaleClickAfterUnreadable(root, value));
            }
            Run("current-party-opened-while-unreadable-is-for-looking-only", () => TestOpenedUnreadable(root));
            Run("current-party-stand-in-brings-everybody-back-from-any-failure", TestStandInRestores);
            Run("current-party-stand-in-touches-no-other-session", TestStandInOtherSession);
            Run("current-party-scenario-has-one-end", TestPartyScenarioEnd);
            Run("current-party-stand-in-owes-each-member-once", TestStandInOwesOnce);
            Run("current-party-stand-in-keeps-the-first-error", TestStandInFirstError);
            Run("current-party-scenario-end-tries-again-within-bounds", TestPartyScenarioRetries);
            Run("current-party-scenario-stops-without-its-picture", TestPartyPictures);
            Run("current-party-first-stale-click-only-renews", () => TestFirstStaleClick(root));
            Run("current-party-stand-in-loses-the-session", TestStandInLosesSession);
            Run("current-party-stand-in-sees-back-late", TestStandInSeenBackLate);
            Run("current-party-resources-after-a-party-change", () => TestResourcesAfterPartyChange(root));
            Run("current-party-failing-reader-costs-only-the-count", () => TestFailingReader(root));
            Run("spellbook-removal-announcement-is-recognised", TestRemovalAnnouncement);
        }

        // What the member reader can say, and what discovery can return,
        // without anyone knowing who is here.
        private static readonly string[] UnreadableParties =
            { "ids-null", "ids-empty", "ids-throws", "discovery-throws", "nobody", "loading", "no-player" };

        private static CastingWorkspaceInputs UntrustedParty(string kind)
        {
            // Loading and a missing player still list somebody: the bard.
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            if (kind == "nobody")
                return new CastingWorkspaceInputs(new PartyProviderSnapshot(new UnitSnapshot[0],
                    new ProviderSnapshot[0], new ResourcePoolSnapshot[0]), new ProviderPlanningOption[0],
                    solo.EffectsBySource, solo.Enhancements);
            return new CastingWorkspaceInputs(solo.Snapshot, solo.ProviderOptions, solo.EffectsBySource,
                solo.Enhancements, null, null, false, new PartySpellbookMembership(false, kind == "loading"
                    ? PartySpellbookMembership.LoadingInProcess : PartySpellbookMembership.PlayerStateUnavailable, null));
        }

        private static void MakeUnreadable(OpenWorkspace open, string failure)
        {
            if (failure == "ids-null") open.ListsNobody = true;
            else if (failure == "ids-empty") open.Listed = new string[0];
            else if (failure == "ids-throws") open.Listed = new[] { "throws" };
            else if (failure == "discovery-throws") open.DiscoveryFails = true;
            else open.Untrusted = failure;
        }

        // The planner has found out that it cannot tell who is here. A click
        // chosen from the picture it still shows changes nothing, however
        // often it is tried, and the first one after the party is known again
        // only renews the picture.
        private static void TestStaleClickAfterUnreadable(string root, string failure)
        {
            foreach (bool pressing in new[] { false, true })
            foreach (bool leaves in new[] { true, false })
            {
                string dir, told = failure + (pressing ? ", pressing, " : ", opening, ") + (leaves ? "cleric left: " : "cleric back: ");
                string[] alone = { "unit-bard" }, both = { "unit-bard", "unit-cleric" };
                OpenWorkspace open = CapitalWithoutThirteen(root, "stale-" + failure + pressing + leaves, out dir,
                    leaves ? both : alone);
                CastingWorkspaceSession session = open.Session;
                string plan = PartyIntent(session.Document), files = ProblemFiles(dir);
                bool undo = session.CanUndo;
                string old = leaves ? "Remove" : "Add";
                Expect(open.Portrait("unit-bard") == old && open.Draws("cast-12") == leaves, told + "fixture");
                if (pressing) { open.OpenClear(); Expect(open.Question != null, told + "fixture: no question"); }
                open.Here = leaves ? alone : both;
                MakeUnreadable(open, failure);
                if (pressing) Expect(!open.Confirm().Applied, told + "cleared");
                else open.OpenClear();
                bool refused = open.Question == null && open.Notice == PlannerText.Get("clear.partyUnreadable");
                if (!refused) open.Dismiss();
                open.Settle();
                Expect(refused, told + "a question about an unknown party: " + open.Notice);
                Expect(open.Portrait("unit-bard") == old && open.Draws("cast-12") == leaves,
                    told + "the last known picture is gone");
                Action unchanged = () => Expect(PartyIntent(session.Document) == plan && ProblemFiles(dir) == files &&
                    session.CanUndo == undo, told + "a stale click edited or saved the plan");
                bool discovers = failure.StartsWith("ids-", StringComparison.Ordinal);
                if (!discovers)
                {
                    // Still unreadable: every try is refused.
                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        CastingGraphClickResult stale = open.Click("unit-bard");
                        unchanged();
                        Expect(stale == null && open.Shown.Unread &&
                            open.Notice == PlannerText.Get("workspace.notice.partyUnreadable"), told + "click " + open.Notice);
                        Expect(open.Portrait("unit-bard") == old, told + "the picture moved on without a party");
                    }
                    // Undo and saving again wait for nobody.
                    bool ran = false;
                    open.Command(() => ran = true, false);
                    Expect(ran && open.Shown.Unread, told + "Undo waits for the party");
                    open.DiscoveryFails = false;
                    open.Untrusted = null;
                }
                // Discovery answers (it may do so before the member reader
                // does): the click renews the picture and is spent on that.
                CastingGraphClickResult first = open.Click("unit-bard");
                unchanged();
                Expect(first == null && !open.Shown.Unread &&
                    open.Notice == PlannerText.Get("workspace.notice.partyReadAgain"), told + "recovery: " + open.Notice);
                string now = leaves ? "Add" : "Remove";
                Expect(open.Portrait("unit-bard") == now && open.Draws("cast-12") == !leaves,
                    told + "recovered to " + open.Portrait("unit-bard"));
                open.Listed = null;
                open.ListsNobody = false;
                // The next one means what it says.
                CastingGraphClickResult click = open.Click("unit-bard");
                Expect(click != null && click.Outcome.ToString() == (leaves ? "Added" : "Removed") &&
                    session.Document.Castings.Any(value => value.CastingId == "cast-12") == leaves, told + "the deliberate click");
                Expect(session.Undo() && PartyIntent(session.Document) == plan && session.CanUndo == undo, told + "Undo");
                // Clear asks again, about the party that is here.
                open.Draw();
                open.OpenClear();
                Expect(open.Question != null && open.Confirm().Applied && session.Document.Castings.Count == 0,
                    told + "no new Clear: " + open.Notice);
                Expect(session.Undo() && PartyIntent(session.Document) == plan, told + "Undo of Clear");
            }
        }

        // Nothing better was ever read: the plan is shown whole, as before,
        // and cannot be edited until the party is known.
        private static void TestOpenedUnreadable(string root)
        {
            foreach (string kind in new[] { "nobody", "loading", "no-player" })
            {
                string dir;
                CastingWorkspaceSession session = PartySession(root, "opened-" + kind, CapitalDocument(), out dir);
                session.SelectRoutine("long");
                string plan = PartyIntent(session.Document), files = ProblemFiles(dir);
                string untrusted = kind;
                CastingWorkspaceInputs shown = UntrustedParty(kind);
                var snapshot = new WorkspaceDisplaySnapshot(() => shown,
                    () => shown = untrusted == null ? PartyOf("unit-bard") : UntrustedParty(untrusted));
                CastingGraphView view = session.BuildGraph(snapshot.Draw());
                string notice;
                Expect(view.RoutineHiddenCount == 0 && snapshot.Unread && !snapshot.AllowsCommand(() => new[] { "unit-bard" }, out notice) &&
                    notice == PlannerText.Get("workspace.notice.partyUnreadable"), kind + ": opened for editing");
                session.BuildGraph(snapshot.Draw());
                untrusted = null;
                Expect(!snapshot.AllowsCommand(() => new[] { "unit-bard" }, out notice) && notice == PlannerText.Get("workspace.notice.partyReadAgain") &&
                    session.BuildGraph(snapshot.Draw()).RoutineHiddenCount != 0 && snapshot.AllowsCommand(() => new[] { "unit-bard" }, out notice),
                    kind + ": did not recover");
                Expect(PartyIntent(session.Document) == plan && ProblemFiles(dir) == files && !session.CanUndo, kind + ": edited");
            }
        }

        // The game's own rules: a member moves between two lists, and the
        // party the planner reads is a cache of the first.
        private sealed class FakeParty : IStandInPartyGame
        {
            internal readonly List<string> In = new List<string> { "main", "bard", "cleric", "ranger" };
            internal readonly List<string> Out = new List<string> { "benched" };
            internal readonly List<string> Calls = new List<string>();
            internal Func<string, bool> Breaks = call => false;   // after the call took effect
            internal Func<string, bool> Refuses = call => false;  // before it does anything
            internal bool Cached = true;                          // the game refreshes when told to
            private string[] _cache;

            internal FakeParty() { Rebuild(); }

            public object Player { get; set; } = new object();
            public string Campaign { get; set; } = "campaign";
            internal bool Unreadable;
            public IEnumerable<string> Attached()
            {
                if (Unreadable) throw new InvalidOperationException("no list");
                return In;
            }
            internal bool OutUnreadable;
            public IEnumerable<string> Detached()
            {
                if (OutUnreadable) throw new InvalidOperationException("no other list");
                return Out;
            }
            // The ranger's pet comes and goes with the ranger.
            public IEnumerable<string> Present() { return _cache; }
            public void Detach(string id) { Move("detach", id, In, Out); }
            public void Attach(string id) { Move("attach", id, Out, In); }
            public void Refresh() { Call("refresh", () => { if (Cached) Rebuild(); }); }

            private void Rebuild() { _cache = In.Concat(In.Contains("ranger") ? new[] { "pet" } : new string[0]).ToArray(); }

            private void Move(string verb, string id, List<string> from, List<string> to)
            {
                Call(verb + ":" + id, () =>
                {
                    if (from.Remove(id)) to.Add(id);
                    else throw new InvalidOperationException("the game has no such member there: " + id);
                });
            }

            private void Call(string call, Action action)
            {
                if (Refuses(call)) { Calls.Add("refused " + call); throw new InvalidOperationException(call); }
                action();
                Calls.Add(call);
                if (Breaks(call)) throw new InvalidOperationException(call);
            }

            internal int Count(string call) { return Calls.Count(value => value == call); }
            internal string State()
            {
                return string.Join(",", In.OrderBy(id => id).ToArray()) + "|" + string.Join(",", Out.OrderBy(id => id).ToArray()) +
                    "|" + string.Join(",", _cache.OrderBy(id => id).ToArray());
            }
        }

        private static readonly string[] Leaving = { "cleric", "ranger" };

        private static void ExpectThrows(Action action, string what)
        {
            bool threw = false;
            try { action(); }
            catch (InvalidOperationException) { threw = true; }
            Expect(threw, what);
        }

        private static void TestStandInRestores()
        {
            string before = new FakeParty().State();
            // Where the scenario stopped, by the last call that went wrong.
            foreach (string stop in new[]
                { "", "break detach:cleric", "refuse detach:cleric", "break detach:ranger", "refuse detach:ranger", "break refresh" })
            {
                var game = new FakeParty();
                var change = new StandInPartyChange(game);
                string call = stop.Length == 0 ? null : stop.Split(' ')[1];
                if (stop.StartsWith("break", StringComparison.Ordinal)) game.Breaks = value => value == call;
                else if (call != null) game.Refuses = value => value == call;
                if (call == null) change.Take(Leaving);
                else ExpectThrows(() => change.Take(Leaving), stop + ": the failure is swallowed");
                Expect(game.State() != before || stop == "refuse detach:cleric", stop + ": nothing was changed");
                Expect(!change.Settled && change.Moved.SequenceEqual(Leaving.Where(id => game.Out.Contains(id))),
                    stop + ": moved " + string.Join(",", change.Moved.ToArray()));
                game.Breaks = game.Refuses = value => false;
                string moved = string.Join(",", change.Moved.ToArray());
                Expect(change.Restore() && change.Restore() && change.Settled && game.State() == before,
                    stop + ": " + game.State() + " " + string.Join("|", change.Unresolved.ToArray()));
                Expect(change.Errors.Count == 0, stop + ": reported an error");
                foreach (string id in new[] { "main", "bard", "cleric", "ranger", "benched" })
                    Expect(game.Count("attach:" + id) == (moved.Split(',').Contains(id) ? 1 : 0), stop + ": attached " + id);
            }

            // Before the first return, half way through it, and after it.
            foreach (string stop in new[] { "refuse attach:cleric", "break attach:cleric", "refuse attach:ranger", "break refresh", "" })
            {
                var game = new FakeParty();
                var change = new StandInPartyChange(game);
                change.Take(Leaving);
                string call = stop.Length == 0 ? null : stop.Split(' ')[1];
                if (stop.StartsWith("break", StringComparison.Ordinal)) game.Breaks = value => value == call;
                else if (call != null) game.Refuses = value => value == call;
                if (call == null) change.Return();
                else ExpectThrows(change.Return, stop + ": the failure is swallowed");
                game.Breaks = game.Refuses = value => false;
                Expect(change.Restore() && change.Restore() && game.State() == before && game.Count("attach:cleric") == 1 &&
                    game.Count("attach:ranger") == 1 && game.Count("attach:benched") == 0, "return, " + stop + ": " + game.State());
            }

            // The cleanup itself fails: the others still return, what is left
            // is named, and the next try finishes without a second attach.
            var broken = new FakeParty();
            var owed = new StandInPartyChange(broken);
            owed.Take(Leaving);
            broken.Refuses = call => call == "attach:cleric";
            Expect(!owed.Restore() && !owed.Settled && broken.In.Contains("ranger") &&
                owed.Unresolved.Contains("party:attached:missing:cleric") && owed.Unresolved.Contains("party:detached:unexpected:cleric") &&
                owed.Unresolved.Contains("party:present:missing:cleric") && owed.Errors.Count == 1,
                "unfinished: " + string.Join("|", owed.Unresolved.ToArray()));
            broken.Refuses = call => false;
            Expect(owed.Restore() && broken.State() == before && broken.Count("attach:cleric") == 1 &&
                broken.Count("attach:ranger") == 1 && owed.Unresolved.Count == 0 && owed.Errors.Count == 1, "second try");

            // Back in the game's lists, but the party everybody reads is stale.
            var stale = new FakeParty();
            var unseen = new StandInPartyChange(stale);
            unseen.Take(Leaving);
            stale.Cached = false;
            Expect(!unseen.Restore() && unseen.Unresolved.SequenceEqual(new[]
                { "party:present:missing:cleric", "party:present:missing:ranger", "party:present:missing:pet" }),
                "a stale party list counts as restored: " + string.Join("|", unseen.Unresolved.ToArray()));

            // Somebody else changed the party meanwhile: not undone, but told.
            var other = new FakeParty();
            var watched = new StandInPartyChange(other);
            watched.Take(Leaving);
            other.In.Remove("bard");
            Expect(!watched.Restore() && other.Count("attach:bard") == 0 && other.In.Contains("cleric") &&
                watched.Unresolved.Contains("party:attached:missing:bard"), "an unrelated member");
            ExpectThrows(() => new StandInPartyChange(new FakeParty()).Take(new[] { "benched" }), "took somebody who was not here");
        }

        private static void TestStandInOtherSession()
        {
            foreach (string change in new[] { "campaign", "player", "no game" })
            {
                var game = new FakeParty();
                object player = game.Player;
                var party = new StandInPartyChange(game);
                party.Take(Leaving);
                string left = game.State();
                int calls = game.Calls.Count;
                if (change == "campaign") game.Campaign = "another";
                else if (change == "player") game.Player = new object();
                else { game.Player = null; game.Campaign = null; }
                Expect(!party.Restore() && !party.Settled && game.State() == left && game.Calls.Count == calls &&
                    party.Unresolved.SequenceEqual(new[] { "party:another-session:not-returned-here:cleric,ranger" }),
                    change + ": " + string.Join("|", party.Unresolved.ToArray()));
                ExpectThrows(party.Return, change + ": returned to another session");
                Expect(game.Calls.Count == calls, change + ": called the other session");
                game.Player = player;
                game.Campaign = "campaign";
                Expect(party.Restore() && game.State() == new FakeParty().State(), change + ": the original session again");
            }
        }

        // Every ending is this one: here with a step's failure, with an
        // exception during the detachment, and with cleanups that fail.
        private static void TestPartyScenarioEnd()
        {
            foreach (string kind in new[]
                { "success", "failed step", "nothing taken", "not begun", "half taken", "window", "window throws", "party", "write" })
            {
                PartyChangeRecord record = GoodPartyRecord();
                record.WorkspaceClosed = record.PartyRestored = false;
                var game = new FakeParty();
                string before = game.State();
                int closes = 0, writes = 0;
                bool spoiled = true;
                var end = new PartyScenarioEnd(record, () =>
                {
                    closes++;
                    if (spoiled && kind == "window throws") throw new InvalidOperationException("window");
                    return spoiled && kind == "window" ? "closed=True;inputReleased=False" : null;
                }, () => { writes++; if (spoiled && kind == "write") throw new InvalidOperationException("disk"); });
                if (kind != "not begun") end.Party = new StandInPartyChange(game);
                if (kind == "half taken")
                {
                    game.Breaks = call => call == "detach:cleric";
                    ExpectThrows(() => end.Party.Take(Leaving), kind);
                    game.Breaks = call => false;
                }
                else if (end.Party != null && kind != "nothing taken") end.Party.Take(Leaving);
                if (kind == "party") game.Refuses = call => call == "attach:ranger";

                string failure = kind == "success" ? null : "step:" + kind;
                bool clean = kind != "window" && kind != "window throws" && kind != "party" && kind != "write";
                Expect(!end.Ending && end.Outstanding != null && end.End(failure) == clean && end.Ending &&
                    end.Written == (kind != "write") && (end.Outstanding == null) == clean, kind + ": ended " + !clean);
                if (kind == "write")
                    Expect(end.Outstanding == "record-written=False;record:InvalidOperationException:disk", "an unwritten record: " + end.Outstanding);
                Expect(end.Done == clean && (record.Violations().Count == 0) == (kind == "success"), kind + ": judged " +
                    string.Join("|", record.Violations().ToArray()));
                Expect(kind == "success" || record.Failures.SequenceEqual(new[] { failure }), kind + ": the reason is lost");
                // The members come home even when the planner does not close.
                Expect((game.State() == before) == (kind != "party"), kind + ": " + game.State());
                if (kind.StartsWith("window", StringComparison.Ordinal))
                    Expect(!record.WorkspaceClosed && record.PartyRestored && record.Unresolved.Count == 1 &&
                        record.CleanupFailures.Count == 1, kind + ": cleanup not told apart");
                if (kind == "party")
                    Expect(record.WorkspaceClosed && !record.PartyRestored && record.Failures.Count == 1 &&
                        record.Unresolved.Contains("party:attached:missing:ranger") &&
                        record.CleanupFailures.Any(value => value.StartsWith("party:attach:ranger:", StringComparison.Ordinal)),
                        "party cleanup: " + string.Join("|", record.CleanupFailures.ToArray()));

                // Shutdown afterwards, twice: finishes what is left, once.
                spoiled = false;
                game.Refuses = call => false;
                int written = writes, closed = closes;
                Expect(end.End("shutdown:mod-disabled") && end.End("shutdown:mod-unload") && end.Done &&
                    game.State() == before && writes == written + (clean ? 0 : 1) && closes == closed + (clean ? 0 : 1),
                    kind + ": repeated shutdown");
                Expect(record.Unresolved.Count == 0 && record.PartyRestored && record.WorkspaceClosed &&
                    game.Count("attach:cleric") <= 1 && game.Count("attach:ranger") <= 1, kind + ": attached twice");
                // A run that needed a second try is still not a success.
                Expect((record.Violations().Count == 0) == (kind == "success"), kind + ": turned into a pass");
            }
        }

        // Nothing has found the party changed or unreadable before this click.
        private static void TestFirstStaleClick(string root)
        {
            foreach (string failure in new[] { "", "ids-null", "ids-empty", "ids-throws" })
            foreach (bool leaves in new[] { true, false })
            {
                string dir, told = (failure.Length == 0 ? "readable" : failure) + (leaves ? ", cleric left: " : ", cleric back: ");
                string[] alone = { "unit-bard" }, both = { "unit-bard", "unit-cleric" };
                OpenWorkspace open = CapitalWithoutThirteen(root, "first-" + failure + leaves, out dir, leaves ? both : alone);
                string plan = PartyIntent(open.Session.Document), files = ProblemFiles(dir), old = leaves ? "Remove" : "Add";
                Expect(open.Portrait("unit-bard") == old && open.Discoveries == 0, told + "fixture");
                open.Here = leaves ? alone : both;
                if (failure.Length != 0) MakeUnreadable(open, failure);
                Expect(open.Click("unit-bard") == null && PartyIntent(open.Session.Document) == plan &&
                    ProblemFiles(dir) == files && open.Notice == PlannerText.Get("workspace.notice.partyReadAgain") &&
                    open.Portrait("unit-bard") == (leaves ? "Add" : "Remove") && open.Discoveries == 1,
                    told + "a click from the old picture: " + open.Notice);
                open.Listed = null;
                open.ListsNobody = false;
                CastingGraphClickResult click = open.Click("unit-bard");
                Expect(click != null && click.Outcome.ToString() == (leaves ? "Added" : "Removed") && open.Discoveries == 1,
                    told + "the deliberate click");
                Expect(open.Session.Undo() && PartyIntent(open.Session.Document) == plan, told + "Undo");
            }
        }

        // The controller menu stays and the HUD tooltip stays casting-first.
        private static void TestFailingReader(string root)
        {
            string dir;
            CastingWorkspaceSession session = PartySession(root, "failing-reader", CapitalDocument(), out dir);
            bool fails = true;
            Func<IEnumerable<string>> reader = () =>
            {
                if (fails) throw new InvalidOperationException("no party");
                return new[] { "unit-bard" };
            };
            var menu = new ControllerRoutineModel(session, null, id => true, () => { }, () => false, () => null,
                partyUnitIds: reader);
            string unread = PlannerText.Get("routine.run", "Long");
            Expect(menu.Row(0) == unread, "the menu opened: " + menu.Row(0));
            fails = false;
            menu.ShowResult("done");
            string read = menu.Row(0);
            Expect(read != unread, "the menu counts again: " + read);
            fails = true;
            menu.ShowResult("done again");
            Expect(menu.Row(0) == unread, "the menu kept a count nobody could read: " + menu.Row(0));
            var tooltips = new HudRoutineTooltips(() => session, () => session.CampaignId, reader, () => false, () => false, () => null);
            string failed = tooltips.Describe(new[] { "long" })[0];
            Expect(failed == CastingRunPresentation.RoutineTooltip(session.RoutineDisplayName("long"), null,
                session.ExecutionMode, null, 0), "the tooltip: " + failed);
        }

        // Returned by the scenario, then moved by somebody else: not ours any
        // more, but told. The same between two tries.
        private static void TestStandInOwesOnce()
        {
            foreach (bool between in new[] { false, true })
            {
                var game = new FakeParty();
                var change = new StandInPartyChange(game);
                change.Take(Leaving);
                if (between)
                {
                    game.Refuses = call => call == "attach:ranger";
                    Expect(!change.Restore() && game.In.Contains("cleric"), "fixture");
                    game.Refuses = call => false;
                }
                else change.Return();
                game.Detach("cleric");
                Expect(!change.Restore() && !change.Restore() && game.Count("attach:cleric") == 1 && game.Out.Contains("cleric") &&
                    game.In.Contains("ranger") && change.Unresolved.Contains("party:attached:missing:cleric"),
                    "between=" + between + ": undid somebody else's change: " + game.State());
            }
            // Bringing the first one back runs the game's handlers, and one of
            // them starts another session: the second stays untouched there,
            // and whether the first arrived cannot be seen from there.
            foreach (bool step in new[] { true, false })
            {
                var game = new FakeParty();
                var change = new StandInPartyChange(game);
                change.Take(Leaving);
                game.Breaks = call => { if (call == "attach:cleric") game.Player = new object(); return false; };
                if (step) ExpectThrows(change.Return, "returned the second member to another session");
                Expect(!change.Restore() && game.Count("attach:ranger") == 0 && game.Count("refresh") == 1 &&
                    change.Unresolved.SequenceEqual(new[] { "party:another-session:not-returned-here:cleric,ranger" }),
                    "step=" + step + ": " + string.Join("|", change.Unresolved.ToArray()));
            }
        }

        // What went wrong first is what is thrown, also when the game's lists
        // cannot be read right after.
        private static void TestStandInFirstError()
        {
            var game = new FakeParty();
            var change = new StandInPartyChange(game);
            game.Breaks = call => { if (call == "detach:cleric") game.Unreadable = true; return call == "detach:cleric"; };
            string thrown = null;
            try { change.Take(Leaving); } catch (InvalidOperationException exception) { thrown = exception.Message; }
            Expect(thrown == "detach:cleric" && change.Moved.Count == 0 && change.Errors.Count == 1,
                "the first error is lost: " + thrown);
            Expect(!change.Restore() && change.Unresolved.Count != 0, "settled without reading");
            game.Unreadable = false;
            game.Breaks = call => false;
            Expect(change.Restore() && game.State() == new FakeParty().State() && game.Count("attach:cleric") == 1, "then: " + game.State());
            // Refused, and nobody could see it: not said to have left.
            var refused = new FakeParty();
            var unsure = new StandInPartyChange(refused);
            refused.Refuses = call => { refused.Unreadable = call == "detach:cleric"; return refused.Unreadable; };
            ExpectThrows(() => unsure.Take(Leaving), "went on after a refusal");
            refused.Unreadable = false;
            Expect(unsure.Moved.Count == 0 && unsure.Restore() && refused.State() == new FakeParty().State() &&
                refused.Count("attach:cleric") == 0, "claimed to have left: " + refused.State());
            // An error from before the end is in the record all the same.
            PartyChangeRecord record = GoodPartyRecord();
            Expect(new PartyScenarioEnd(record, () => null, () => { }) { Party = change }.End(null) && change.Errors.Count != 0 &&
                record.CleanupFailures.Count == change.Errors.Distinct().Count() && record.Violations().Count != 0, "an early error is not told");
        }

        // The game's own handlers may bring another campaign during any call.
        private static void TestStandInLosesSession()
        {
            foreach (bool there in new[] { false, true })
            {
                var game = new FakeParty();
                object player = game.Player;
                var change = new StandInPartyChange(game);
                game.Breaks = call =>
                {
                    if (call != "detach:ranger") return false;
                    game.Player = new object();
                    if (there) { game.In.Add("ranger"); game.Out.Remove("ranger"); }
                    return false;
                };
                ExpectThrows(() => change.Take(Leaving), "went on in another session");
                Expect(game.Count("refresh") == 0 && !change.Restore() && change.Unresolved.SequenceEqual(new[]
                    { "party:another-session:not-returned-here:cleric,ranger" }), there + ": " + string.Join("|", change.Unresolved.ToArray()));
                // The first session again, as it was left.
                game.Player = player;
                if (there) { game.In.Remove("ranger"); game.Out.Add("ranger"); }
                Expect(change.Restore() && game.State() == new FakeParty().State(), there + ": then " + game.State());
            }
        }

        // Seen back only at the end, because the list could not be read before.
        private static void TestStandInSeenBackLate()
        {
            foreach (bool step in new[] { false, true })
            {
                var game = new FakeParty();
                var change = new StandInPartyChange(game);
                change.Take(Leaving);
                game.Cached = false;
                game.Breaks = call =>
                {
                    if (call == "attach:cleric") game.Unreadable = true;
                    if (call == "attach:ranger" || call == "refresh") game.Unreadable = false;
                    return false;
                };
                if (step) change.Return();
                else Expect(!change.Restore(), "fixture");
                Expect(game.In.Contains("cleric") && game.In.Contains("ranger"), "fixture");
                // Somebody else's change is not undone.
                game.In.Remove("cleric");
                game.Out.Add("cleric");
                Expect(!change.Restore() && game.Count("attach:cleric") == 1 && change.Unresolved.Contains("party:attached:missing:cleric"),
                    "step=" + step + ": attached again: " + string.Join("|", change.Unresolved.ToArray()));
            }
            // With no list at all, those who are missing are still named.
            var blind = new FakeParty();
            var lost = new StandInPartyChange(blind);
            lost.Take(Leaving);
            blind.OutUnreadable = true;
            var end = new PartyScenarioEnd(new PartyChangeRecord(), () => null, () => { }) { Party = lost };
            Expect(!end.EndNow("shutdown") && end.Outstanding.Contains("party:not-seen-back:cleric,ranger"), "unnamed: " + end.Outstanding);
        }

        // Looking at Resources needs no second click, only the new party.
        private static void TestResourcesAfterPartyChange(string root)
        {
            string dir;
            CastingWorkspaceSession session = PartySession(root, "stale-resources", PartyDocument(new[]
            {
                PartyCasting("away", "unit-bard", "unit-t1"), PartyCasting("here", "unit-bard", "unit-bard")
            }), out dir);
            CastingWorkspaceInputs full = GraphInputs(bardLevel2: 1), solo = PartyOf(full, "unit-bard"), now = full;
            var shown = new WorkspaceDisplaySnapshot(() => now, () => now);
            shown.Draw();
            Expect(session.BuildResourceReport(shown.Drawn, WorkspaceResourceScope.SelectedRoutine).SavedCastingCount == 2, "fixture");
            now = solo;
            string notice;
            Expect(!shown.AllowsCommand(() => new[] { "unit-bard" }, out notice) && !shown.Unread, "the old picture counts");
            shown.Draw();
            WorkspaceResourceReport report = session.BuildResourceReport(shown.Drawn, WorkspaceResourceScope.SelectedRoutine);
            Expect(report.SavedCastingCount == 1 && report.ExecutableCastingCount == 1 && report.OmissionCount == 0,
                "the budget of the party that left");
            // The view itself needs the game: both ways in renew before they draw.
            string view = WithoutComments(ProductionSource("UI", "CastingWorkspaceScreenView.cs"));
            foreach (string way in new[] { "private void ToggleResources()", "private void SetResourceScope(" })
            {
                string body = MemberBody(view, way);
                int renew = body.IndexOf("RenewPictureToLookAt();", StringComparison.Ordinal);
                Expect(renew >= 0 && renew < body.IndexOf("RebuildResources()", StringComparison.Ordinal), way);
            }
            string looks = MemberBody(view, "private void RenewPictureToLookAt()");
            Expect(looks.Contains("_shown.AllowsCommand(_currentUnitIds") && looks.Contains("RefreshView();"), "renews nothing");
            Expect(view.Contains("ToggleResources, 170f, true)") &&
                MemberBody(view, "private Button ActionButton(").Contains("looks ? action :"), "the inspector's button needs a second click");
            // Neither a disabled nor an unloaded mod gets another update.
            string main = WithoutComments(ProductionSource("Main.cs")), over = MemberBody(main, "private static void EndRuntimeTest(");
            int shutdown = over.IndexOf("_runtimeTest.Shutdown(reason);", StringComparison.Ordinal);
            Expect(shutdown >= 0 && shutdown < over.IndexOf("if (_runtimeTest.Update()) _runtimeTest = null;", StringComparison.Ordinal) &&
                MemberBody(main, "private static bool OnToggle(").Contains("if (!value) EndRuntimeTest(") &&
                MemberBody(main, "private static bool OnUnload(").Contains("EndRuntimeTest("), "a run that was switched off leaves no result");
        }

        // The host asks again until it is done or the tries are used up, and
        // at a shutdown at once.
        private static void TestPartyScenarioRetries()
        {
            foreach (bool now in new[] { false, true })
            foreach (int failing in new[] { 0, 1, PartyScenarioEnd.Tries - 1, 1000 })
            {
                var record = new PartyChangeRecord();
                var game = new FakeParty();
                int closes = 0;
                var end = new PartyScenarioEnd(record, () => { closes++; return null; }, () => { })
                { Party = new StandInPartyChange(game) };
                end.Party.Take(Leaving);
                game.Refuses = call => call == "attach:cleric" && game.Count("refused attach:cleric") < failing;
                int updates = 1;
                if (now) end.EndNow("reason");
                else for (bool over = end.EndOrGiveUp("reason"); !over; over = end.EndOrGiveUp(null)) updates++;
                bool done = failing < PartyScenarioEnd.Tries;
                string told = "now=" + now + ";failing=" + failing + ": ";
                Expect(end.Done == done && closes == Math.Min(failing + 1, PartyScenarioEnd.Tries) && (now || updates == closes),
                    told + "tries " + closes);
                Expect(done == (end.Outstanding == null) && game.In.Contains("cleric") == done && game.In.Contains("ranger") &&
                    record.Failures.SequenceEqual(new[] { "reason" }), told + end.Outstanding);
                Expect(record.CleanupFailures.Count == record.CleanupFailures.Distinct().Count() &&
                    (failing == 0) == (record.CleanupFailures.Count == 0) && record.Violations().Count != 0, told + "cleanup failures");
                if (!done) Expect(end.Outstanding.Contains("party:attached:missing:cleric"), told + end.Outstanding);
            }
            // A shutdown takes what is left of the tries, and at least one.
            int asked = 0;
            var stuck = new PartyScenarioEnd(new PartyChangeRecord(), () => { asked++; return "open"; }, () => { });
            for (int update = 0; update < PartyScenarioEnd.Tries - 2; update++) stuck.EndOrGiveUp(null);
            Expect(!stuck.EndNow("shutdown") && asked == PartyScenarioEnd.Tries, "tries over both ways: " + asked);
            Expect(!stuck.EndNow("shutdown") && asked == PartyScenarioEnd.Tries + 1, "the last shutdown: " + asked);
        }

        private static void TestPartyPictures()
        {
            string sha = new string('a', 64);
            Expect(new PartyChangeCapture("full", sha, true, null).Problem == null &&
                new PartyChangeCapture("full", sha, false, null).Problem == "capture:full:black" &&
                new PartyChangeCapture("full", null, true, null).Problem == "capture:full:no-file", "an unusable picture");
            // Another page offers the same people.
            PartyChangeStage back = GoodPartyRecord().Back;
            Expect(back.IsStill(back.GraphTargets, back.GraphCastings, 0) && !back.IsStill(back.GraphTargets, new[] { "party-both-away" }, 0) &&
                !back.IsStill(back.GraphTargets, back.GraphCastings, 1) && !back.IsStill(new[] { "a" }, back.GraphCastings, 0),
                "a picture of another page counts");
        }

        private static void TestRemovalAnnouncement()
        {
            foreach (string key in new[] { "spellbook.removal.durable", "spellbook.removal.unsaved" })
                Expect(PhysicalWorkspaceRecord.AnnouncesRemoval(PlannerText.Get(key, "Two castings removed.", "disk")), key);
            foreach (string notice in new[] { null, "", PlannerText.Get("workspace.added"), PlannerText.Get("clear.done") })
                Expect(!PhysicalWorkspaceRecord.AnnouncesRemoval(notice), "announced by: " + notice);
        }
    }
}
