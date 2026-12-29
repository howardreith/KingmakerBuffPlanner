using System;
using System.Collections.Generic;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.UI
{
    // The party snapshot the open workspace shows. The view draws from it, and
    // what a click does is decided by the snapshot that is drawn: a portrait
    // never does anything else than it says. A newer snapshot takes effect
    // only by being drawn. When nobody can tell who is in the party (no
    // answer, an error, an empty party, a loading game) the last picture
    // stays, for looking at only, until a read that can.
    internal sealed class WorkspaceDisplaySnapshot
    {
        private readonly Func<CastingWorkspaceInputs> _display;
        private readonly Func<CastingWorkspaceInputs> _fresh;
        private readonly Action<string> _log;

        internal WorkspaceDisplaySnapshot(Func<CastingWorkspaceInputs> display, Func<CastingWorkspaceInputs> fresh,
            Action<string> log = null)
        {
            _display = display ?? throw new ArgumentNullException("display");
            _fresh = fresh ?? throw new ArgumentNullException("fresh");
            _log = log ?? (value => { });
        }

        // The newest snapshot that was read, and the one on screen.
        internal CastingWorkspaceInputs Current { get; private set; }
        internal CastingWorkspaceInputs Drawn { get; private set; }
        internal bool NeedsRedraw { get { return !ReferenceEquals(Current, Drawn); } }

        // Who is here is not known: found out by a read of this snapshot, or
        // by a lighter one elsewhere (LostSight).
        internal bool Unread { get; private set; }

        // The member list could not be read, so the picture may be of another
        // party. Nothing is discovered here.
        internal void LostSight(string reason)
        {
            Unread = true;
            _log("[KBP-WORKSPACE] The party could not be read: " + reason);
        }

        // For the redraw alone. Without a readable party the last good
        // snapshot is drawn again; with none yet, the open fails, or shows
        // the plan as it is when there is a snapshot that knows nobody.
        internal CastingWorkspaceInputs Draw()
        {
            try
            {
                CastingWorkspaceInputs value = _display();
                if (value == null) throw new InvalidOperationException("No party snapshot.");
                if (!ReferenceEquals(value, Current)) Take(value);
            }
            catch (Exception exception)
            {
                if (Current == null) throw;
                LostSight(exception.Message);
            }
            return Drawn = Current;
        }

        // What discovery found, also when it does not say who is here: a run
        // refuses that by itself. The picture only moves on to a known party.
        internal CastingWorkspaceInputs ReadAfresh()
        {
            try
            {
                CastingWorkspaceInputs value = _fresh();
                if (value == null) throw new InvalidOperationException("No party snapshot.");
                Take(value);
                return value;
            }
            catch (Exception exception)
            {
                LostSight(exception.Message);
                throw;
            }
        }

        private void Take(CastingWorkspaceInputs value)
        {
            bool known = CurrentPartyPlanView.Knows(value.Snapshot, value.SpellbookMembership);
            if (known || Current == null) Current = value;
            if (known) Unread = false;
            else LostSight("the snapshot names nobody, or the game is loading.");
        }

        internal bool TryReadAfresh()
        {
            try { ReadAfresh(); return !Unread; }
            catch (Exception) { return false; }
        }

        // Who is here now, by a light read of the member list. Empty when it
        // cannot be established; the picture is then no better known.
        internal string MembershipNow(Func<IEnumerable<string>> currentUnitIds)
        {
            string here = string.Empty, reason = "the party lists nobody.";
            try { here = CurrentPartyPlanView.SignatureFor(currentUnitIds()); }
            catch (Exception exception) { reason = exception.Message; }
            if (here.Length == 0) LostSight(reason);
            return here;
        }

        // Before a command that acts on the party: nothing is changed on the
        // strength of a picture that could not be renewed, or that shows other
        // people than are here. The command that finds either out only renews
        // the picture, because it was chosen from the old one.
        internal bool AllowsCommand(Func<IEnumerable<string>> currentUnitIds, out string notice)
        {
            notice = null;
            if (!Unread)
            {
                string here = MembershipNow(currentUnitIds);
                if (here.Length != 0 && Drawn != null &&
                    here == CurrentPartyPlanView.SignatureFor(Drawn.Snapshot, Drawn.SpellbookMembership)) return true;
            }
            notice = PlannerText.Get(TryReadAfresh() ? "workspace.notice.partyReadAgain"
                : "workspace.notice.partyUnreadable");
            return false;
        }
    }
}
