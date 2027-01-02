using System;
using System.Collections.Generic;
using System.Linq;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.UI
{
    internal enum ControllerRoutineCommand
    {
        Up, Down, PreviousPage, NextPage, Confirm, Back
    }

    // Every operation is an edge. Native callbacks can arrive before or after
    // UMM's update; a neutral frame must precede the next accepted callback.
    // This also gates the first input after construction/reconnection.
    internal sealed class ControllerActivationLatch
    {
        private bool _waiting = true;
        private int _readyAfter = int.MaxValue;

        internal void Reset()
        {
            _waiting = true;
            _readyAfter = int.MaxValue;
        }

        internal void Observe(bool neutral, int frame)
        {
            if (!neutral) return;
            if (!_waiting) return;
            _waiting = false;
            _readyAfter = frame;
        }

        internal bool Ready(int frame)
        {
            return !_waiting && frame > _readyAfter;
        }

        internal bool Take(int frame)
        {
            if (!Ready(frame)) return false;
            Reset();
            return true;
        }

        internal bool CanRelease(bool neutral, int frame)
        {
            if (!neutral) { Reset(); return false; }
            Observe(true, frame);
            return Ready(frame);
        }
    }

    // Native TMP cancellation is observed BEFORE DeactivateInputField clears
    // focus. Retain that edge independently of selected/focused state at poll
    // time; never use a lingering wasCanceled flag on a later Back press.
    internal sealed class ControllerBackIntent<T> where T : class
    {
        private readonly Func<T> _selected;
        private readonly Func<T, bool> _focused;
        private readonly Action<T> _leaveText;
        private readonly Action _back;
        private bool _pending;
        private T _pendingText;
        private T _canceledText;
        private int _canceledFrame = int.MinValue;

        internal ControllerBackIntent(Func<T> selected, Func<T, bool> focused, Action<T> leaveText, Action back)
        { _selected = selected; _focused = focused; _leaveText = leaveText; _back = back; }

        internal void Reset()
        {
            _pending = false;
            _pendingText = _canceledText = null;
            _canceledFrame = int.MinValue;
        }

        internal void ObserveTextCancellation(T field, int frame)
        {
            _canceledText = field;
            _canceledFrame = frame;
            if (_pending) _pendingText = field;
        }

        internal bool Request(ControllerActivationLatch latch, int frame)
        {
            if (_pending || !latch.Take(frame)) return false;
            _pending = true;
            T field = _selected();
            _pendingText = field != null && _focused(field) ? field :
                frame == _canceledFrame ? _canceledText : null;
            return true;
        }
        internal void Complete(ControllerActivationLatch latch, bool neutral, int frame)
        {
            if (!_pending || !latch.CanRelease(neutral, frame)) return;
            _pending = false;
            T field = _pendingText;
            _pendingText = _canceledText = null;
            _canceledFrame = int.MinValue;
            if (field != null) _leaveText(field); else _back();
        }
    }

    internal static class ControllerResultScroll
    {
        // A percentage of the REPORT skips increasingly large sections. Move
        // 3/4 of the actual viewport instead, leaving overlap at every length.
        internal static float Next(float position, float contentHeight, float viewportHeight, int direction)
        {
            position = Math.Max(0, Math.Min(1, position));
            if (contentHeight <= viewportHeight) return 1;
            if (viewportHeight <= 0 || direction == 0) return position;
            float distance = .75f * viewportHeight / (contentHeight - viewportHeight);
            return Math.Max(0, Math.Min(1, position - Math.Sign(direction) * distance));
        }
    }

    // Focus and read-only results belong to the selector, never to authoring.
    // Commands delegate to the existing routine entry and host. In particular,
    // this class cannot compile, save, reconcile, accept or spend anything.
    internal sealed class ControllerRoutineModel
    {
        internal static readonly string[] RoutineIds = { "long", "important", "short" };
        private readonly CastingWorkspaceSession _session;
        // Null when the current party is not known: rows then show no count.
        private CurrentPartyCounts _party;
        private object _countedPlan;
        private readonly Func<IEnumerable<string>> _partyUnitIds;
        private readonly Func<string, bool> _run;
        private readonly Action _stop;
        private readonly Func<bool> _running;
        private readonly Func<string> _activeRoutine;
        private readonly string _unavailable;
        private bool _configureRequested;
        private readonly bool _requiresConversion;
        private bool _reviewingConversion;
        internal bool ConversionApproved { get { return _requiresConversion && _reviewingConversion && _configureRequested; } }

        internal ControllerRoutineModel(CastingWorkspaceSession session, string unavailable,
            Func<string, bool> run, Action stop, Func<bool> running, Func<string> activeRoutine, bool requiresConversion = false,
            Func<IEnumerable<string>> partyUnitIds = null)
        {
            _requiresConversion = requiresConversion;
            _session = session;
            _partyUnitIds = partyUnitIds;
            Recount();
            _unavailable = unavailable;
            _run = run;
            _stop = stop;
            _running = running;
            _activeRoutine = activeRoutine;
            Message = unavailable ?? PlannerText.Get("pad.intro");
            if (session != null && session.Document.Castings.Count == 0)
                Message = (session.LoadStatus == CastingPlanLoadStatus.Absent
                    ? PlannerText.Get("pad.empty.plan") : PlannerText.Get("pad.empty.buffs")) +
                    PlannerText.Get("pad.configure.tip");
            if (session != null && session.StorageNotice != null)
                Message += "\n" + session.StorageNotice;
            if (session != null && session.PersistenceBlocked)
                Message = PersistenceMessages.ForHold(session.StorageHold) ??
                    PlannerText.Get("pad.load.failed", session.LoadWarning);
            if (session != null)
            {
                string saveProblem = WorkspaceFooterText.SaveProblem(session.FooterSaveState);
                if (saveProblem != null)
                    Message = saveProblem + "\n" + (session.PersistenceBlocked ? Message :
                        PlannerText.Get("pad.load.warning", session.LoadWarning)) +
                        (session.LegacyImportBlocked ? "\n" + session.LegacyImportBlockReason : string.Empty);
                string latest = ControllerRoutineDetails.LatestOutcome(session);
                if (latest != null) Message = latest;
            }
            if (Running) Focus = 3;
            else if (requiresConversion) Focus = 4;
            else if (session != null && session.Document.Castings.Count == 0) Focus = 4;
        }

        internal int Focus { get; private set; }
        internal string Message { get; private set; }
        internal bool ResultsOpen { get; private set; }
        internal bool ConfigureRequested { get { return _configureRequested; } }
        internal string Summary { get { return Message.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? PlannerText.Get("pad.ready"); } }
        internal string ConfirmHint { get { return Focus == 4 ? (_requiresConversion ? (_reviewingConversion ? PlannerText.Get("pad.switch") : PlannerText.Get("pad.review")) : PlannerText.Get("pad.open")) : Focus == 5 ? PlannerText.Get("pad.results") : Focus == 3 ? PlannerText.Get("pad.stop") : PlannerText.Get("routine.run", RoutineName(Focus)); } }
        internal bool Running { get { return _running(); } }
        internal string ActiveRoutine { get { return _activeRoutine(); } }
        internal string CampaignId { get { return _session == null ? null : _session.CampaignId; } }

        internal string Settings
        {
            get
            {
                if (_session == null) return _unavailable ?? PlannerText.Get("pad.no.plan");
                return (_session.ExecutionMode == "instant" ? PlannerText.Get("pad.mode.instant") : PlannerText.Get("pad.mode.animated")) + " | " +
                    (_session.AvailabilityPolicy == ExecutionProfile.CastAvailable
                        ? PlannerText.Get("pad.policy.available") : PlannerText.Get("pad.policy.full")) + " | " +
                    WorkspaceFooterText.SaveStatus(_session.FooterSaveState);
            }
        }

        private string RoutineName(int index)
        {
            string id = RoutineIds[index];
            return _session == null ? PlannerText.Routine(id) : _session.RoutineDisplayName(id);
        }

        // Counted when the menu opens, after every run attempt (which can
        // retire castings even when it is refused) and when the plan changed;
        // never while drawing a row. A press checks the party afresh itself.
        private void Recount()
        {
            _countedPlan = _session == null ? null : _session.Document;
            _party = _session == null ? null : _session.PartyCountsFrom(_partyUnitIds);
        }

        // Cheap enough for every tick: one reference.
        internal bool PlanChanged { get { return _session != null && !ReferenceEquals(_countedPlan, _session.Document); } }

        internal void RecountChangedPlan()
        {
            if (PlanChanged) Recount();
        }

        internal string Row(int index)
        {
            if (index == 4) return _requiresConversion ? (_reviewingConversion ? PlannerText.Get("pad.switch.full") : PlannerText.Get("pad.review.setup")) : PlannerText.Get("pad.configure");
            if (index == 5) return PlannerText.Get("pad.explanations");
            if (index == 3) return Running ? PlannerText.Get("classic.stop.current", ActiveRoutine == null ? PlannerText.Get("classic.running.sequence") : PlannerText.Chinese ? PlannerText.Routine(ActiveRoutine) : ActiveRoutine) : PlannerText.Get("pad.stop.idle");
            string id = RoutineIds[index];
            string name = RoutineName(index);
            string caption = _party == null ? PlannerText.Get("routine.run", name)
                : _party.CountIn(id) == 0 && _party.HiddenIn(id) != 0
                ? PlannerText.Get("routine.runHidden", name, _party.HiddenIn(id))
                : PlannerText.Get("routine.runCount", name, _party.CountIn(id));
            return Running && ActiveRoutine == id ? PlannerText.Get("routine.running", caption) : caption;
        }

        internal void Move(int direction)
        {
            if (ResultsOpen) return;
            int[] order = { 4, 0, 1, 2, 3, 5 };
            Focus = order[(Array.IndexOf(order, Focus) + (direction < 0 ? 5 : 1)) % order.Length];
        }

        internal void FocusRoutine(string id)
        {
            int index = Array.IndexOf(RoutineIds, id);
            if (index >= 0) Focus = index;
        }

        internal bool Available(int index)
        {
            if (index == 4) return !Running;
            if (index == 5) return true;
            if (index == 3) return Running;
            return !Running && _session != null;
        }

        internal bool CloseResults()
        {
            if (!ResultsOpen) return false;
            ResultsOpen = false;
            return true;
        }

        internal bool CloseConversionReview()
        {
            if (!_reviewingConversion || _configureRequested) return false;
            _reviewingConversion = false;
            Message = PlannerText.Get("pad.classic.retained");
            return true;
        }

        internal void Confirm()
        {
            if (ResultsOpen) return;
            if (Focus == 5) { ResultsOpen = true; return; }
            if (Focus == 4)
            {
                if (_requiresConversion && !Running)
                {
                    if (!_reviewingConversion)
                    {
                        _reviewingConversion = true;
                        Message = PlannerText.Get("pad.classic.consent");
                    }
                    else _configureRequested = true;
                    return;
                }
                if (Running) Message = PlannerText.Get("pad.stop.before.edit");
                else if (_session == null) Message = _unavailable ?? PlannerText.Get("pad.session.unavailable");
                else _configureRequested = true;
                return;
            }
            if (Focus == 3)
            {
                if (!Running) { Message = PlannerText.Get("pad.no.active"); return; }
                Message = PlannerText.Get("pad.stop.requested");
                _stop();
                return;
            }
            if (Running)
            {
                Message = PlannerText.Get("pad.stop.running");
                return;
            }
            if (_session == null)
            {
                Message = _unavailable ?? PlannerText.Get("pad.configure.first");
                return;
            }
            bool answered = _run(RoutineIds[Focus]);
            Recount();
            if (!answered) Message = PlannerText.Get("pad.wait.load");
            if (Running) Focus = 3;
        }

        internal void ShowResult(string message)
        {
            Message = message ?? PlannerText.Get("pad.result.none");
            Recount();
        }
    }

    internal static class ControllerRoutineDetails
    {
        private static string RepairNote { get { return PlannerText.Get("pad.repair"); } }

        internal static string LatestOutcome(CastingWorkspaceSession session)
        {
            // The session keeps a newer refused attempt alongside the prior
            // completed report, and clears that message on later completion.
            if (!string.IsNullOrEmpty(session.LastAttemptMessage))
                return session.LastAttemptMessage + RepairNote;
            return session.LastRunReport == null ? null : Report(session.LastRunReport, session);
        }

        internal static string Report(CastingRunReport report, CastingWorkspaceSession session)
        {
            Func<string, string> label = session == null ? (Func<string, string>)(id => id) : session.CastingLabel;
            string name = session == null ? report.ScopeRoutineId : session.RoutineDisplayName(report.ScopeRoutineId);
            return CastingRunPresentation.Describe(report, name, label) + "\n\n" +
                string.Join("\n", report.Entries.Select(entry => label(entry.CastingId) + ": " +
                    CastingRunPresentation.DescribeEntry(entry)).ToArray());
        }

        internal static string Refusal(string summary, WorkspaceApplyResult result, CastingWorkspaceSession session)
        {
            return summary + "\n\n" + string.Join("\n", result.BlockingCastings.Select(blocker =>
                session.CastingLabel(blocker.CastingId) + ": " +
                string.Join("; ", blocker.Reasons.Select(WorkspaceReasonText.Describe).ToArray())).ToArray()) +
                RepairNote;
        }
    }
}
