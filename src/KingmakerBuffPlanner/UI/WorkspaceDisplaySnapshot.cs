using System;

namespace KingmakerBuffPlanner.UI
{
    // The party snapshot the open workspace shows. The view draws from it, and
    // what a click does is decided by the snapshot that is drawn: a portrait
    // never does anything else than it says. A newer snapshot takes effect
    // only by being drawn. When the party cannot be read the last picture
    // stays, for looking at only, until a fresh read succeeds.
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

        // The last attempt to read the party failed.
        internal bool Unread { get; private set; }

        // For the redraw alone. Without a readable party the last good
        // snapshot is drawn again; with none yet, the open fails.
        internal CastingWorkspaceInputs Draw()
        {
            try
            {
                CastingWorkspaceInputs value = _display();
                if (value == null) throw new InvalidOperationException("No party snapshot.");
                if (!ReferenceEquals(value, Current))
                {
                    Current = value;
                    Unread = false;
                }
            }
            catch (Exception exception)
            {
                if (Current == null) throw;
                Fail(exception);
            }
            return Drawn = Current;
        }

        internal CastingWorkspaceInputs ReadAfresh()
        {
            try
            {
                CastingWorkspaceInputs value = _fresh();
                if (value == null) throw new InvalidOperationException("No party snapshot.");
                Unread = false;
                return Current = value;
            }
            catch (Exception exception)
            {
                Fail(exception);
                throw;
            }
        }

        internal bool TryReadAfresh()
        {
            try { ReadAfresh(); return true; }
            catch (Exception) { return false; }
        }

        // Before a command that acts on the party: nothing is changed on the
        // strength of a picture that could not be renewed. The command that
        // finds the party readable again only renews the picture, because it
        // was chosen from the old one.
        internal bool AllowsCommand(out string notice)
        {
            notice = null;
            if (!Unread) return true;
            notice = PlannerText.Get(TryReadAfresh() ? "workspace.notice.partyReadAgain"
                : "workspace.notice.partyUnreadable");
            return false;
        }

        private void Fail(Exception exception)
        {
            Unread = true;
            _log("[KBP-WORKSPACE] The party could not be read: " + exception.Message);
        }
    }
}
