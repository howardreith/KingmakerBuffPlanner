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
                Expect(view.RoutineHiddenCount == 0 && snapshot.Unread && !snapshot.AllowsCommand(out notice) &&
                    notice == PlannerText.Get("workspace.notice.partyUnreadable"), kind + ": opened for editing");
                session.BuildGraph(snapshot.Draw());
                untrusted = null;
                Expect(!snapshot.AllowsCommand(out notice) && notice == PlannerText.Get("workspace.notice.partyReadAgain") &&
                    session.BuildGraph(snapshot.Draw()).RoutineHiddenCount != 0 && snapshot.AllowsCommand(out notice),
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
            public IEnumerable<string> Attached() { return In; }
            public IEnumerable<string> Detached() { return Out; }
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
                if (kind == "write") ExpectThrows(() => end.End(failure), "an unwritten record counts as the end");
                else Expect(end.End(failure) == clean && end.Written, kind + ": ended " + !clean);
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
    }
}
