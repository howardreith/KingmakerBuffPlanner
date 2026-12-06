using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using KingmakerBuffPlanner.Domain.Planning;

namespace KingmakerBuffPlanner.Execution
{
    public enum CastExecutionStatus
    {
        Selected,
        Planned,
        StrategySelected,
        Queued,
        Submitted,
        CastStarted,
        SpendInvoked,
        ResourceSpent,
        EffectConfirmed,
        SkippedExisting,
        FailedValidation,
        FailedSubmission,
        FailedExecution,
        TimedOutUnconfirmed,
        ResidualStateUnsettled,
        ExecutorSelected,
        EffectObserved
    }

    public sealed class CastExecutionRecord
    {
        internal CastExecutionRecord(int stepIndex, CastStep step, CastExecutionStatus status, string detail)
        {
            StepIndex = stepIndex;
            SourceId = step.SourceId;
            AssignmentId = step.AssignmentId;
            ProviderKey = step.Provider.Canonical;
            AbilityKey = step.Provider.Ability.Canonical;
            CasterUnitId = step.Provider.CasterUnitId;
            TargetUnitIds = new ReadOnlyCollection<string>(step.TargetUnitIds.ToList());
            ExpectedRecipientUnitIds = new ReadOnlyCollection<string>(
                step.ExpectedRecipientUnitIds.ToList());
            PreCoveredRecipientUnitIds = new ReadOnlyCollection<string>(
                step.PreCoveredRecipientUnitIds.ToList());
            ResourcePoolKey = step.Reservation == null ? string.Empty : step.Reservation.PoolKey;
            ResourceTokenIds = new ReadOnlyCollection<string>(step.Reservation == null
                ? new List<string>() : step.Reservation.TokenIds.ToList());
            EnhancementIds = new ReadOnlyCollection<string>(step.EnhancementIds.ToList());
            OmittedEnhancementIds = new ReadOnlyCollection<string>(
                step.OmittedEnhancementIds.ToList());
            ExecutionStrategy = step.ExecutionStrategy;
            ExecutionStrategyReason = step.ExecutionStrategyReason;
            Status = status;
            Detail = detail ?? string.Empty;
        }

        public int StepIndex { get; private set; }
        public string SourceId { get; private set; }
        public string AssignmentId { get; private set; }
        public string ProviderKey { get; private set; }
        public string AbilityKey { get; private set; }
        public string CasterUnitId { get; private set; }
        public IReadOnlyList<string> TargetUnitIds { get; private set; }
        public IReadOnlyList<string> ExpectedRecipientUnitIds { get; private set; }
        public IReadOnlyList<string> PreCoveredRecipientUnitIds { get; private set; }
        public string ResourcePoolKey { get; private set; }
        public IReadOnlyList<string> ResourceTokenIds { get; private set; }
        public IReadOnlyList<string> EnhancementIds { get; private set; }
        public IReadOnlyList<string> OmittedEnhancementIds { get; private set; }
        public CastExecutionStrategy ExecutionStrategy { get; private set; }
        public string ExecutionStrategyReason { get; private set; }
        public CastExecutionStatus Status { get; private set; }
        public string Detail { get; private set; }
    }

    public sealed class ExecutionReport
    {
        private readonly List<CastExecutionRecord> _records = new List<CastExecutionRecord>();

        public ExecutionReport(CastPlan plan)
        {
            if (plan == null) throw new ArgumentNullException("plan");
            Planned = plan.Steps.Count;
            Skipped = plan.Outcomes.Count(o => o.Kind == TargetOutcomeKind.SkippedAlreadyActive);
            Unfulfilled = plan.Outcomes.Count(o => o.Kind == TargetOutcomeKind.Unfulfilled);
        }

        public int Planned { get; private set; }
        public int Skipped { get; private set; }
        public int Unfulfilled { get; private set; }
        public IReadOnlyList<CastExecutionRecord> Records
        {
            get { return new ReadOnlyCollection<CastExecutionRecord>(_records); }
        }
        public int Queued { get { return _records.Count(r => r.Status == CastExecutionStatus.Queued); } }
        public int Submitted { get { return _records.Count(r => r.Status == CastExecutionStatus.Submitted); } }
        public int CastStarted { get { return _records.Count(r => r.Status == CastExecutionStatus.CastStarted); } }
        public int SpendInvocations { get { return _records.Count(r => r.Status == CastExecutionStatus.SpendInvoked); } }
        public int Confirmed { get { return _records.Count(r => r.Status == CastExecutionStatus.EffectConfirmed); } }
        public int SuccessfullyObserved { get { return Confirmed; } }
        public int ResourcesSpent { get { return _records.Count(r => r.Status == CastExecutionStatus.ResourceSpent); } }
        // Whether any cast was put to the game (queued, submitted, started,
        // spent or confirmed) - the animated executor queues and starts,
        // the instant one submits.
        public bool AnyCastAttempted
        {
            get
            {
                return _records.Any(r => r.Status == CastExecutionStatus.Queued ||
                    r.Status == CastExecutionStatus.Submitted || r.Status == CastExecutionStatus.CastStarted ||
                    r.Status == CastExecutionStatus.SpendInvoked || r.Status == CastExecutionStatus.ResourceSpent ||
                    r.Status == CastExecutionStatus.EffectConfirmed);
            }
        }
        public int Failed
        {
            get
            {
                return _records.Where(r =>
                        r.Status == CastExecutionStatus.FailedValidation ||
                        r.Status == CastExecutionStatus.FailedSubmission ||
                        r.Status == CastExecutionStatus.FailedExecution ||
                        r.Status == CastExecutionStatus.TimedOutUnconfirmed ||
                        r.Status == CastExecutionStatus.ResidualStateUnsettled)
                    .Select(r => r.StepIndex).Distinct().Count();
            }
        }

        internal void Add(int stepIndex, CastStep step, CastExecutionStatus status, string detail)
        {
            _records.Add(new CastExecutionRecord(stepIndex, step, status, detail));
        }
    }

    public sealed class CastRuntimeValidation
    {
        private CastRuntimeValidation(bool valid, string reason)
        {
            Valid = valid;
            Reason = reason ?? string.Empty;
        }

        public bool Valid { get; private set; }
        public string Reason { get; private set; }
        public static CastRuntimeValidation Pass() { return new CastRuntimeValidation(true, string.Empty); }
        public static CastRuntimeValidation Fail(string reason) { return new CastRuntimeValidation(false, reason); }
    }

    public interface IAnimatedCastOperation : IDisposable
    {
        bool IsCompleted { get; }
        bool IsStarted { get; }
        bool TimedOut { get; }
        bool Succeeded { get; }
        bool EffectsObserved { get; }
        bool ResourceSpent { get; }
        // Null when the game's counts are what the reservation needs (a free
        // one unlimited and unchanged, a finite one read on both sides),
        // else why they are not (review A7 and its re-review).
        string ResourceCountViolation { get; }
        bool HasResidualDeliveryState { get; }
        string Detail { get; }
    }

    // Optional: the game's available cast count for the source ability, read
    // before submission and at the terminal, and the raw balance of the
    // native ability resource it spends (null when unread or not an ability
    // resource), and for a prepared spell whether exactly one valid
    // preparation was consumed (null when not a prepared spell or unread).
    // Without it a settled, unconfirmed casting never lets a run continue.
    public interface IAvailableCountEvidence
    {
        int? AvailableBefore { get; }
        int? AvailableAfter { get; }
        int? ResourceBefore { get; }
        int? ResourceAfter { get; }
        bool? SinglePreparationSpent { get; }
    }

    public interface ICastRuntimeAdapter
    {
        bool IsInCombat { get; }
        CastRuntimeValidation Validate(CastStep step);
        IAnimatedCastOperation StartAnimated(CastStep step);
    }

    // Optional, read-only terminal evidence. Executors request it once per
    // terminal attempt; a diagnostic read must never change the cast verdict.
    public interface ICastEffectEvidence
    {
        string DescribeEffectEvidence(CastStep step);
    }

    internal static class CastEffectEvidence
    {
        internal static string Describe(object source, CastStep step)
        {
            var evidence = source as ICastEffectEvidence;
            if (evidence == null) return string.Empty;
            try { return ";effect-evidence:" + evidence.DescribeEffectEvidence(step); }
            catch (Exception exception)
            { return ";effect-evidence:unreadable:" + exception.GetType().Name; }
        }
    }

    // R579-2: what a native enhancement lease reports after its cleanup ran:
    // empty when every owned native state was verified restored to its
    // policy-expected value. Reading it AFTER Dispose is the contract.
    public interface IEnhancementCleanupOutcome
    {
        string CleanupFailure { get; }
    }

    public sealed class CastEnhancementPreparation : IDisposable
    {
        private CastEnhancementPreparation(bool valid, string reason, IDisposable lease,
            string cleanupFailure)
        {
            Valid = valid;
            Reason = reason ?? string.Empty;
            _lease = lease;
            _cleanupFailure = cleanupFailure ?? string.Empty;
        }

        private readonly IDisposable _lease;
        private readonly string _cleanupFailure;
        public bool Valid { get; private set; }
        public string Reason { get; private set; }
        public static CastEnhancementPreparation Pass(IDisposable lease)
        {
            return new CastEnhancementPreparation(true, string.Empty, lease, null);
        }

        // C853-2A: a FAILED preparation also carries the observable cleanup
        // outcome of the native lease it already disposed - partial setup is
        // cleaned up, and that cleanup's own result must not vanish.
        public static CastEnhancementPreparation Fail(string reason,
            string cleanupFailure = null)
        {
            return new CastEnhancementPreparation(false, reason, null, cleanupFailure);
        }
        // R579-2: the observable cleanup outcome of the disposed lease
        // (empty when the lease is absent or verified everything clean).
        public string CleanupFailure
        {
            get
            {
                if (_cleanupFailure.Length != 0) return _cleanupFailure;
                IEnhancementCleanupOutcome outcome = _lease as
                    IEnhancementCleanupOutcome;
                return outcome == null ? string.Empty : outcome.CleanupFailure;
            }
        }

        public void Dispose()
        {
            if (_lease != null) _lease.Dispose();
        }
    }

    public interface ICastEnhancementRuntimeAdapter
    {
        CastEnhancementPreparation PrepareEnhancements(CastStep step);
    }

    public interface ICastExecutor
    {
        IEnumerator Execute(CastPlan plan, ExecutionReport report);
    }

    public sealed class InstantCastResult
    {
        public InstantCastResult(bool submitted, bool succeeded, bool effectsObserved, bool resourceSpent, string detail)
            : this(submitted, succeeded, effectsObserved, resourceSpent,
                resourceSpent, detail)
        {
        }

        public InstantCastResult(bool submitted, bool succeeded,
            bool effectsObserved, bool resourceSpent, bool spendInvoked,
            string detail, string resourceCountViolation = null,
            int? availableBefore = null, int? availableAfter = null,
            int? resourceBefore = null, int? resourceAfter = null,
            bool? singlePreparationSpent = null)
        {
            SinglePreparationSpent = singlePreparationSpent;
            AvailableBefore = availableBefore;
            AvailableAfter = availableAfter;
            ResourceBefore = resourceBefore;
            ResourceAfter = resourceAfter;
            Submitted = submitted;
            Succeeded = succeeded;
            EffectsObserved = effectsObserved;
            ResourceSpent = resourceSpent;
            SpendInvoked = spendInvoked;
            Detail = detail ?? string.Empty;
            ResourceCountViolation = resourceCountViolation;
        }
        public bool Submitted { get; private set; }
        public bool Succeeded { get; private set; }
        public bool EffectsObserved { get; private set; }
        public bool ResourceSpent { get; private set; }
        public bool SpendInvoked { get; private set; }
        public string Detail { get; private set; }
        // As IAnimatedCastOperation.ResourceCountViolation (review A7).
        public string ResourceCountViolation { get; private set; }
        // As IAvailableCountEvidence; null when unread.
        public int? AvailableBefore { get; private set; }
        public int? AvailableAfter { get; private set; }
        public int? ResourceBefore { get; private set; }
        public int? ResourceAfter { get; private set; }
        public bool? SinglePreparationSpent { get; private set; }
    }

    public sealed class InstantCastCompletion
    {
        private InstantCastCompletion(bool complete,
            bool residualDeliveryState, bool failed, string detail)
        {
            Complete = complete;
            ResidualDeliveryState = residualDeliveryState;
            Failed = failed;
            Detail = detail ?? string.Empty;
        }

        public bool Complete { get; private set; }
        public bool ResidualDeliveryState { get; private set; }
        public bool Failed { get; private set; }
        public string Detail { get; private set; }

        public static InstantCastCompletion Settled(string detail)
        {
            return new InstantCastCompletion(true, false, false, detail);
        }

        public static InstantCastCompletion FailedSettled(string detail)
        {
            return new InstantCastCompletion(true, false, true, detail);
        }

        public static InstantCastCompletion Pending(string detail)
        {
            return new InstantCastCompletion(false, true, false, detail);
        }
    }

    public static class RuleCastSpendPolicy
    {
        public static bool ShouldInvokeSpend(bool submitted, bool umdFailed)
        {
            return submitted && !umdFailed;
        }
    }

    public sealed class AnimatedStickyTouchLifecycleSnapshot
    {
        public AnimatedStickyTouchLifecycleSnapshot(
            bool carrierFinished,
            bool carrierSucceeded,
            bool deliveryExpected,
            bool deliveryIdentified,
            bool deliveryFinished,
            bool deliverySucceeded,
            bool heldTouch,
            bool effectsObserved)
        {
            CarrierFinished = carrierFinished;
            CarrierSucceeded = carrierSucceeded;
            DeliveryExpected = deliveryExpected;
            DeliveryIdentified = deliveryIdentified;
            DeliveryFinished = deliveryFinished;
            DeliverySucceeded = deliverySucceeded;
            HeldTouch = heldTouch;
            EffectsObserved = effectsObserved;
        }

        public bool CarrierFinished { get; private set; }
        public bool CarrierSucceeded { get; private set; }
        public bool DeliveryExpected { get; private set; }
        public bool DeliveryIdentified { get; private set; }
        public bool DeliveryFinished { get; private set; }
        public bool DeliverySucceeded { get; private set; }
        public bool HeldTouch { get; private set; }
        public bool EffectsObserved { get; private set; }
    }

    public sealed class AnimatedStickyTouchLifecycleDecision
    {
        internal AnimatedStickyTouchLifecycleDecision(bool complete,
            bool succeeded, bool timedOut, string detail)
        {
            Complete = complete;
            Succeeded = succeeded;
            TimedOut = timedOut;
            Detail = detail ?? string.Empty;
        }

        public bool Complete { get; private set; }
        public bool Succeeded { get; private set; }
        public bool TimedOut { get; private set; }
        public string Detail { get; private set; }
    }

    public sealed class AnimatedStickyTouchLifecycle
    {
        private readonly int _maximumFrames;
        private readonly int _confirmationFrames;
        private int _frames;
        private int _settlingFrames;

        public AnimatedStickyTouchLifecycle(int maximumFrames)
            : this(maximumFrames, 12)
        {
        }

        public AnimatedStickyTouchLifecycle(int maximumFrames,
            int confirmationFrames)
        {
            if (maximumFrames < 1) throw new ArgumentOutOfRangeException("maximumFrames");
            if (confirmationFrames < 1)
                throw new ArgumentOutOfRangeException("confirmationFrames");
            _maximumFrames = maximumFrames;
            _confirmationFrames = confirmationFrames;
        }

        public AnimatedStickyTouchLifecycleDecision Observe(
            AnimatedStickyTouchLifecycleSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException("snapshot");
            _frames++;
            if (snapshot.CarrierFinished && !snapshot.CarrierSucceeded)
                return Failed("carrier-command-failed");
            if (snapshot.CarrierFinished && snapshot.DeliveryExpected &&
                snapshot.DeliveryIdentified && snapshot.DeliveryFinished &&
                !snapshot.DeliverySucceeded)
                return Failed("delivery-command-failed");

            string pending;
            if (!snapshot.CarrierFinished)
                pending = "carrier-command-running";
            else if (snapshot.DeliveryExpected &&
                !snapshot.DeliveryIdentified)
                pending = "delivery-command-not-yet-identified";
            else if (snapshot.DeliveryExpected &&
                snapshot.DeliveryIdentified && !snapshot.DeliveryFinished)
                pending = "delivery-command-running";
            else if (snapshot.HeldTouch)
                pending = "held-touch-not-released";
            else if (!snapshot.EffectsObserved)
                pending = "expected-effects-not-observed";
            else
                return new AnimatedStickyTouchLifecycleDecision(true, true,
                    false, "sticky-touch-lifecycle-complete");

            bool settlementOnly = snapshot.CarrierFinished &&
                snapshot.CarrierSucceeded &&
                (!snapshot.DeliveryExpected ||
                    (snapshot.DeliveryIdentified &&
                        snapshot.DeliveryFinished &&
                        snapshot.DeliverySucceeded)) &&
                !snapshot.HeldTouch && !snapshot.EffectsObserved;
            if (settlementOnly) _settlingFrames++;
            else _settlingFrames = 0;
            // PR #33 review: carrier and delivery finished successfully and no
            // touch is held. Nothing is in flight; only the application stays
            // unproven after the confirmation window. That is a completed,
            // successful command with unobserved effects, never a timeout.
            if (_settlingFrames >= _confirmationFrames)
                return new AnimatedStickyTouchLifecycleDecision(true, true,
                    false, "sticky-touch-delivery-settled:" + pending);
            // Second review: a delivery that finished just before the limit
            // still gets its whole observation window (at most
            // _confirmationFrames more polls). Only a carrier or delivery
            // still in flight, or a held touch, times out at the limit.
            if (_frames >= _maximumFrames && !settlementOnly)
                return new AnimatedStickyTouchLifecycleDecision(true, false,
                    true, "sticky-touch-lifecycle-timeout:" + pending);
            return new AnimatedStickyTouchLifecycleDecision(false, false,
                false, pending);
        }

        private static AnimatedStickyTouchLifecycleDecision Failed(string detail)
        {
            return new AnimatedStickyTouchLifecycleDecision(true, false,
                false, detail);
        }
    }

    public interface IInstantCastRuntimeAdapter
    {
        bool IsInCombat { get; }
        CastRuntimeValidation Validate(CastStep step);
        InstantCastResult Fire(CastStep step);
        bool EffectsObserved(CastStep step);
        InstantCastCompletion InspectCompletion(CastStep step);
        InstantCastCompletion Cleanup(CastStep step);
    }
}
