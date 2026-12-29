using System;
using System.Collections.Generic;
using System.Linq;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.UI
{
    public sealed class ClearPlanConfirmation
    {
        internal readonly CastingAuthoringService Authoring;
        internal readonly int Revision;

        // Who was here when the question was asked: its hidden count is only
        // true for them.
        internal readonly string Membership;

        internal ClearPlanConfirmation(CastingAuthoringService authoring, CurrentPartyPlanView party)
        {
            HiddenCount = party.HiddenCount;
            Membership = party.MembershipSignature;
            Authoring = authoring;
            Revision = authoring.CurrentRevision;
            CastingCount = authoring.Document.Castings.Count;
        }

        public int CastingCount { get; private set; }
        // Of those, the ones hidden because someone they need is away.
        public int HiddenCount { get; private set; }
        public string Message
        {
            get
            {
                if (HiddenCount != 0)
                    return PlannerText.Get(CastingCount == 1 ? "clear.warning.hidden.one" : "clear.warning.hidden.many",
                        CastingCount, HiddenCount);
                return (CastingCount == 1 ? PlannerText.Get("clear.warning.one", CastingCount) : PlannerText.Get("clear.warning.many", CastingCount));
            }
        }
    }

    public sealed partial class CastingWorkspaceSession
    {
        private ClearPlanConfirmation _pendingClearPlan;
        private readonly Func<bool> _isRunActive;

        public string ClearPlanUnavailableReason
        {
            get
            {
                if (_submissionInFlight || (_isRunActive != null && _isRunActive()) ||
                    (_lastInputs != null && _lastInputs.RunActive))
                    return PlannerText.Get("clear.running");
                return Document.Castings.Count == 0 ? PlannerText.Get("clear.empty") : null;
            }
        }

        public bool CanClearPlan { get { return ClearPlanUnavailableReason == null; } }

        public ClearPlanConfirmation BeginClearPlan(CastingWorkspaceInputs inputs = null)
        {
            if (inputs != null) _lastInputs = inputs;
            if (!CanClearPlan) return null;
            CurrentPartyPlanView party = PartyView(_lastInputs);
            if (_pendingClearPlan == null || _pendingClearPlan.Membership != party.MembershipSignature)
                _pendingClearPlan = new ClearPlanConfirmation(_authoring, party);
            return _pendingClearPlan;
        }

        public bool IsClearPlanCurrent(ClearPlanConfirmation confirmation)
        {
            return confirmation != null && ReferenceEquals(confirmation, _pendingClearPlan) &&
                ReferenceEquals(confirmation.Authoring, _authoring) &&
                confirmation.Revision == _authoring.CurrentRevision &&
                confirmation.Membership == PartyView(_lastInputs).MembershipSignature;
        }

        public void CancelClearPlan() { _pendingClearPlan = null; }

        // Opening the question. The open workspace renders one snapshot for as
        // long as it stays open, so who it shows is first compared with who is
        // here; a difference is read afresh, and the question counts that. A
        // party that cannot be read is not asked about.
        internal ClearPlanConfirmation AskClearPlan(WorkspaceDisplaySnapshot shown,
            Func<IEnumerable<string>> currentUnitIds, out string refusal)
        {
            CancelClearPlan();
            refusal = ClearPlanUnavailableReason;
            if (refusal != null) return null;
            string here = CurrentMembership(currentUnitIds, shown);
            if (here.Length == 0 || ((shown.Unread || here != PartyView(shown.Current).MembershipSignature) &&
                !shown.TryReadAfresh()))
            {
                refusal = PlannerText.Get("clear.partyUnreadable");
                return null;
            }
            ClearPlanConfirmation asked = BeginClearPlan(shown.Current);
            refusal = ClearPlanUnavailableReason;
            return asked;
        }

        // The press that clears. The displayed snapshot can only agree with
        // itself, so the party is read again here, once: the plan is cleared
        // only while exactly the characters the question was about are here.
        // Otherwise the question is over, whether or not they can be read.
        internal AuthoringEditResult ConfirmClearPlan(ClearPlanConfirmation confirmation,
            WorkspaceDisplaySnapshot shown, Func<IEnumerable<string>> currentUnitIds)
        {
            if (!CanClearPlan) return ClearPlan(confirmation, shown.Current);
            string here = CurrentMembership(currentUnitIds, shown);
            if (confirmation == null || shown.Unread || here.Length == 0 || here != confirmation.Membership)
            {
                CancelClearPlan();
                bool read = here.Length != 0 && shown.TryReadAfresh();
                return AuthoringEditResult.Refuse(PlannerText.Get(read ? "clear.partyChanged" : "clear.partyUnreadable"));
            }
            return ClearPlan(confirmation, shown.Current);
        }

        // Empty when it cannot be established. The picture is then no better
        // known than the list, so it can no longer be edited from either.
        private static string CurrentMembership(Func<IEnumerable<string>> currentUnitIds, WorkspaceDisplaySnapshot shown)
        {
            string here = string.Empty, reason = "the party lists nobody.";
            try { here = CurrentPartyPlanView.SignatureFor(currentUnitIds()); }
            catch (Exception exception) { reason = exception.Message; }
            if (here.Length == 0) shown.LostSight(reason);
            return here;
        }

        public AuthoringEditResult ClearPlan(ClearPlanConfirmation confirmation,
            CastingWorkspaceInputs inputs = null)
        {
            if (inputs != null) _lastInputs = inputs;
            if (!IsClearPlanCurrent(confirmation))
                return AuthoringEditResult.Refuse(PlannerText.Get("clear.changed"));
            CancelClearPlan();
            if (!CanClearPlan) return AuthoringEditResult.Refuse(ClearPlanUnavailableReason);
            AuthoringEditResult result = _authoring.RemoveCastings(
                Document.Castings.Select(value => value.CastingId).ToArray(), "clear-entire-plan");
            if (result.Applied)
            {
                ClearGraphFocus();
                // Review P3: a refused attempt's blockers named castings that
                // no longer exist; its navigation/message must not outlive them.
                LeaveProblemNavigation();
                _clearedAuthoring = _authoring;
                _clearedRevision = _authoring.CurrentRevision;
                _clearedCount = confirmation.CastingCount;
            }
            return result;
        }

        // The castings the NEXT Undo restores when that Undo reverts a Clear
        // plan (0 otherwise): the Undo tooltip names the real pending action.
        private CastingAuthoringService _clearedAuthoring;
        private int _clearedRevision = -1;
        private int _clearedCount;

        public int UndoRestoresClearedCount
        {
            get
            {
                return CanUndo && ReferenceEquals(_clearedAuthoring, _authoring) &&
                    _clearedRevision == _authoring.CurrentRevision ? _clearedCount : 0;
            }
        }
    }

    // A fresh neutral frame separates modal ownership transitions from activation.
    // Reuse the editor's edge latch without its native handoff behavior.
    internal sealed class WorkspaceModalInputGate
    {
        private readonly ControllerActivationLatch _latch = new ControllerActivationLatch();
        private int _transitionFrame;
        internal bool IsOpen { get; private set; }
        internal bool BlocksBackground { get; private set; }
        internal void Open(int frame)
        { IsOpen = BlocksBackground = true; _transitionFrame = frame; _latch.Reset(); }
        internal void Close(int frame)
        { IsOpen = false; BlocksBackground = true; _transitionFrame = frame; _latch.Reset(); }
        internal void Observe(bool neutral, int frame)
        {
            if (frame <= _transitionFrame || !BlocksBackground) return;
            _latch.Observe(neutral, frame);
            if (!IsOpen && _latch.Ready(frame)) BlocksBackground = false;
        }
        internal bool Take(int frame) { return IsOpen && _latch.Take(frame); }
        internal bool AllowsCommand(ControllerWorkspaceCommand command)
        {
            if (!IsOpen) return !BlocksBackground;
            return command == ControllerWorkspaceCommand.Confirm || command == ControllerWorkspaceCommand.Up ||
                command == ControllerWorkspaceCommand.Down || command == ControllerWorkspaceCommand.Left ||
                command == ControllerWorkspaceCommand.Right;
        }
    }
}
