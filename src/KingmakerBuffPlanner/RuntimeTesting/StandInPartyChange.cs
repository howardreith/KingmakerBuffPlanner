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
    // was told to take, only in the session it started in, each once: a member
    // seen back in the party is owed no more, whatever happens to them later.
    // It calls itself settled only after reading back the party it found at
    // the start.
    internal sealed class StandInPartyChange
    {
        private readonly IStandInPartyGame _game;
        private readonly object _player;
        private readonly string _campaign;
        private readonly List<string> _attached;
        private readonly List<string> _detached;
        private readonly List<string> _present;
        // Whom the game was ever asked to move, and who is still to come back.
        private readonly List<string> _taken = new List<string>();
        private readonly List<string> _owed = new List<string>();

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
        // Everything that went wrong without being thrown, kept over retries.
        internal readonly List<string> Errors = new List<string>();

        internal void Take(IEnumerable<string> members)
        {
            foreach (string id in members.ToArray())
            {
                RequireSession();
                if (!_game.Attached().Contains(id)) throw new InvalidOperationException("party:not-a-member:" + id);
                _taken.Add(id);
                _owed.Add(id);
                try { _game.Detach(id); }
                finally
                {
                    // Not known either way: still owed, but not said to be gone.
                    bool? here = IsHere(id);
                    if (here == true) _owed.Remove(id);
                    else if (here == false) Moved.Add(id);
                }
                if (!Moved.Contains(id)) throw new InvalidOperationException("party:not-detached:" + id);
            }
            RequireSession();
            _game.Refresh();
        }

        // The scenario's own step. Restore still reads the result back.
        internal void Return()
        {
            foreach (string id in _owed.ToArray())
            {
                RequireSession();
                if (SeenBack(id)) continue;
                try { _game.Attach(id); }
                finally { SeenBack(id); }
            }
            RequireSession();
            _game.Refresh();
            // Whoever is back by now is owed no more, also when a list could
            // not be read at the time.
            foreach (string id in _owed.ToArray()) SeenBack(id);
        }

        // Safe to call at any point and any number of times.
        internal bool Restore()
        {
            if (Settled) return true;
            Unresolved.Clear();
            try
            {
                if (_taken.Count == 0) return Settled = true;
                foreach (string id in _owed.ToArray())
                {
                    // Asked before every call: returning one member runs the
                    // game's own handlers. Another campaign's party is
                    // nobody's to change.
                    if (AnotherSession()) return false;
                    Return(id);
                }
                if (AnotherSession()) return false;
                Attempt("refresh", _game.Refresh);
                if (AnotherSession()) return false;
                // One reading for what is still owed and for the comparison.
                string[] attached = _game.Attached().ToArray();
                _owed.RemoveAll(attached.Contains);
                Compare("attached", _attached, attached);
                Compare("detached", _detached, _game.Detached());
                Compare("present", _present, _game.Present());
            }
            catch (Exception exception)
            {
                Unresolved.Add("party:not-read-back:" + exception.GetType().Name + ":" + exception.Message);
                if (_owed.Count != 0) Unresolved.Add("party:not-seen-back:" + string.Join(",", _owed.ToArray()));
            }
            return Settled = Unresolved.Count == 0 && !AnotherSession();
        }

        private void Return(string id)
        {
            if (SeenBack(id)) return;
            // The game attaches only from its own detached list.
            if (_game.Detached().Contains(id)) Attempt("attach:" + id, () => _game.Attach(id));
            SeenBack(id);
        }

        // In the party, so owed no more.
        private bool SeenBack(string id)
        {
            bool back = IsHere(id) == true;
            if (back) _owed.Remove(id);
            return back;
        }

        // Null when it cannot be seen: another session's party says nothing
        // about it, and a list that cannot be read never hides the error of
        // the call before it.
        private bool? IsHere(string id)
        {
            try { return SameSession() ? _game.Attached().Contains(id) : (bool?)null; }
            catch (Exception exception)
            {
                Errors.Add("party:not-read:" + id + ":" + exception.GetType().Name + ":" + exception.Message);
                return null;
            }
        }

        private bool AnotherSession()
        {
            if (SameSession()) return false;
            Unresolved.Add(_owed.Count == 0 ? "party:another-session:not-read-back"
                : "party:another-session:not-returned-here:" + string.Join(",", _owed.ToArray()));
            return true;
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
    // writes the record. What is left unfinished is tried again a bounded
    // number of times before the host lets go, and is then named in the record
    // and in the run's result.
    internal sealed class PartyScenarioEnd
    {
        internal const int Tries = 5;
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
        // Tried at least once: no step of the scenario may follow.
        internal bool Ending { get { return _tries != 0; } }
        private int _tries;

        // What the host's own result says when the record cannot; null when done.
        internal string Outstanding
        {
            get
            {
                return Done ? null : !Ending ? "party:not-ended"
                    : "record-written=" + Written + ";" + string.Join("|", _record.Unresolved.ToArray());
            }
        }

        // One try, from the host's update. True when there is nothing more to
        // wait for: finished, or given up.
        internal bool EndOrGiveUp(string failure)
        {
            return End(failure) || _tries >= Tries;
        }

        // The host is going away and no update follows: every try that is
        // left now, and at least one.
        internal bool EndNow(string failure)
        {
            bool done = End(failure);
            while (!done && _tries < Tries) done = End(null);
            return done;
        }

        internal bool End(string failure)
        {
            if (Done) return true;
            _tries++;
            if (failure != null) _record.Failures.Add(failure);
            _record.Unresolved.Clear();
            string open;
            try { open = _closeWorkspace(); }
            catch (Exception exception) { open = exception.GetType().Name + ":" + exception.Message; }
            _record.WorkspaceClosed = open == null;
            if (open != null) _record.Unresolved.Add("workspace:" + open);
            _record.PartyRestored = Party == null || Party.Restore();
            if (Party != null)
            {
                _record.Unresolved.AddRange(Party.Unresolved);
                foreach (string error in Party.Errors) Remember(error);
            }
            foreach (string left in _record.Unresolved) Remember(left);
            Written = false;
            try { _write(); Written = true; }
            catch (Exception exception)
            {
                string unwritten = "record:" + exception.GetType().Name + ":" + exception.Message;
                _record.Unresolved.Add(unwritten);
                Remember(unwritten);
            }
            return Done = _record.Unresolved.Count == 0;
        }

        // Once, however often it is tried.
        private void Remember(string failure)
        {
            if (!_record.CleanupFailures.Contains(failure)) _record.CleanupFailures.Add(failure);
        }
    }
}
