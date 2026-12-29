using System;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Planning;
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
    }
}
