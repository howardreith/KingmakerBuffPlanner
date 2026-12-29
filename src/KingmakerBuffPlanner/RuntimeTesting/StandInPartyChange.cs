using System;
using System.Collections.Generic;
using System.Linq;

namespace KingmakerBuffPlanner.RuntimeTesting
{
    // The game's party as the stand-in uses it (NativeStandInParty). IDs are
    // unit IDs; the lists are the game's own, read again on every call.
    internal interface IStandInPartyGame
    {
        object Player { get; }
        string Campaign { get; }
        IEnumerable<string> Attached();
        IEnumerable<string> Detached();
        // Who the planner reads in the party, pets included.
        IEnumerable<string> Present();
        void Detach(string id);
        void Attach(string id);
        // The game caches its party lists.
        void Refresh();
    }

    // Takes members out of the loaded party and is answerable for bringing
    // them back, whatever happens in between. It touches only the members it
    // was told to take, only in the session it started in, and calls itself
    // settled only after reading back the party it found at the start.
    internal sealed class StandInPartyChange
    {
        private readonly IStandInPartyGame _game;
        private readonly object _player;
        private readonly string _campaign;
        private readonly List<string> _attached;
        private readonly List<string> _detached;
        private readonly List<string> _present;
        // Asked of the game, whether or not the call succeeded.
        private readonly List<string> _taken = new List<string>();

        internal StandInPartyChange(IStandInPartyGame game)
        {
            _game = game ?? throw new ArgumentNullException("game");
            _player = game.Player;
            _campaign = game.Campaign;
            if (_player == null || string.IsNullOrEmpty(_campaign))
                throw new InvalidOperationException("party:no-session");
            _attached = game.Attached().ToList();
            _detached = game.Detached().ToList();
            _present = (game.Present() ?? new string[0]).ToList();
        }

        // Members the game really moved out, in order.
        internal readonly List<string> Moved = new List<string>();
        internal bool Settled { get; private set; }
        // Of the last Restore: what is not as it was. Empty when settled.
        internal readonly List<string> Unresolved = new List<string>();
        // Everything that went wrong while restoring, kept over retries.
        internal readonly List<string> Errors = new List<string>();

        internal void Take(IEnumerable<string> members)
        {
            foreach (string id in members.ToArray())
            {
                RequireSession();
                if (!_game.Attached().Contains(id)) throw new InvalidOperationException("party:not-a-member:" + id);
                _taken.Add(id);
                try { _game.Detach(id); }
                finally { if (!_game.Attached().Contains(id)) Moved.Add(id); }
                if (!Moved.Contains(id)) throw new InvalidOperationException("party:not-detached:" + id);
            }
            _game.Refresh();
        }

        // The scenario's own step. Restore still reads the result back.
        internal void Return()
        {
            foreach (string id in _taken)
            {
                RequireSession();
                if (!_game.Attached().Contains(id)) _game.Attach(id);
            }
            _game.Refresh();
        }

        // Safe to call at any point and any number of times.
        internal bool Restore()
        {
            if (Settled) return true;
            Unresolved.Clear();
            try
            {
                if (_taken.Count == 0) return Settled = true;
                if (!SameSession())
                {
                    // Another campaign's party is nobody's to change.
                    Unresolved.Add("party:another-session:not-returned-here:" + string.Join(",", _taken.ToArray()));
                    return false;
                }
                foreach (string id in _taken) Return(id);
                Attempt("refresh", _game.Refresh);
                Compare("attached", _attached, _game.Attached());
                Compare("detached", _detached, _game.Detached());
                Compare("present", _present, _game.Present());
            }
            catch (Exception exception)
            {
                Unresolved.Add("party:not-read-back:" + exception.GetType().Name + ":" + exception.Message);
            }
            return Settled = Unresolved.Count == 0;
        }

        private void Return(string id)
        {
            if (_game.Attached().Contains(id)) return;
            // The game attaches only from its own detached list.
            if (_game.Detached().Contains(id)) Attempt("attach:" + id, () => _game.Attach(id));
        }

        private void Attempt(string what, Action action)
        {
            try { action(); }
            catch (Exception exception)
            {
                Errors.Add("party:" + what + ":" + exception.GetType().Name + ":" + exception.Message);
            }
        }

        // Each exactly as often as at the start; order is the game's.
        private void Compare(string list, IEnumerable<string> before, IEnumerable<string> now)
        {
            List<string> extra = (now ?? new string[0]).ToList();
            foreach (string id in before)
                if (!extra.Remove(id)) Unresolved.Add("party:" + list + ":missing:" + id);
            foreach (string id in extra) Unresolved.Add("party:" + list + ":unexpected:" + id);
        }

        private bool SameSession()
        {
            return ReferenceEquals(_game.Player, _player) &&
                string.Equals(_game.Campaign, _campaign, StringComparison.Ordinal);
        }

        private void RequireSession()
        {
            if (!SameSession()) throw new InvalidOperationException("party:another-session");
        }
    }

    // The one end of live-workspace-party: success, a failed step, an
    // exception, the deadline, the launcher's abort, disable and unload all
    // come here. It closes the planner it opened, brings the members back and
    // writes the record; what is left unfinished is tried again by the next
    // call and named in the record until then.
    internal sealed class PartyScenarioEnd
    {
        private readonly PartyChangeRecord _record;
        private readonly Func<string> _closeWorkspace;
        private readonly Action _write;

        // closeWorkspace: null when closed and its input released, else why not.
        internal PartyScenarioEnd(PartyChangeRecord record, Func<string> closeWorkspace, Action write)
        {
            _record = record;
            _closeWorkspace = closeWorkspace;
            _write = write;
        }

        // Null until members may be moved.
        internal StandInPartyChange Party { get; set; }
        internal bool Written { get; private set; }
        internal bool Done { get; private set; }

        internal bool End(string failure)
        {
            if (Done) return true;
            if (failure != null) _record.Failures.Add(failure);
            _record.Unresolved.Clear();
            string open;
            try { open = _closeWorkspace(); }
            catch (Exception exception) { open = exception.GetType().Name + ":" + exception.Message; }
            _record.WorkspaceClosed = open == null;
            if (open != null)
            {
                _record.Unresolved.Add("workspace:" + open);
                _record.CleanupFailures.Add("workspace:" + open);
            }
            int errors = Party == null ? 0 : Party.Errors.Count;
            _record.PartyRestored = Party == null || Party.Restore();
            if (Party != null)
            {
                _record.Unresolved.AddRange(Party.Unresolved);
                _record.CleanupFailures.AddRange(Party.Errors.Skip(errors));
                _record.CleanupFailures.AddRange(Party.Unresolved);
            }
            _write();
            Written = true;
            return Done = _record.Unresolved.Count == 0;
        }
    }
}
