using System;
using System.Collections;
using KingmakerBuffPlanner.Domain.Planning;

namespace KingmakerBuffPlanner.Execution
{
    public sealed class InstantCastExecutor : ICastExecutor
    {
        private readonly IInstantCastRuntimeAdapter _runtime;
        private readonly bool _outOfCombatOnly;
        private readonly int _batchSize;

        public InstantCastExecutor(IInstantCastRuntimeAdapter runtime, bool outOfCombatOnly, int batchSize = 8)
        {
            _runtime = runtime ?? throw new ArgumentNullException("runtime");
            if (batchSize < 1 || batchSize > 64) throw new ArgumentOutOfRangeException("batchSize");
            _outOfCombatOnly = outOfCombatOnly;
            _batchSize = batchSize;
        }

        public IEnumerator Execute(CastPlan plan, ExecutionReport report)
        {
            if (plan == null) throw new ArgumentNullException("plan");
            if (report == null) throw new ArgumentNullException("report");
            int sinceYield = 0;
            bool priorTransactionUnsettled = false;
            for (int index = 0; index < plan.Steps.Count; index++)
            {
                CastStep step = plan.Steps[index];
                report.Add(index, step, CastExecutionStatus.StrategySelected,
                    "configured-mode:instant;selected-strategy:" +
                    step.ExecutionStrategy + ";reason:" +
                    step.ExecutionStrategyReason);
                if (priorTransactionUnsettled)
                    report.Add(index, step, CastExecutionStatus.FailedValidation,
                        "prior-instant-transaction-unsettled");
                else if (_outOfCombatOnly && _runtime.IsInCombat)
                    report.Add(index, step, CastExecutionStatus.FailedValidation, "combat-policy");
                else if (step.Reservation == null || !step.Reservation.CostKnown)
                    // Review M1: an unknown cost (missing reservation or an
                    // unverified zero) is never treated as free.
                    report.Add(index, step, CastExecutionStatus.FailedValidation,
                        "reservation-cost-unknown");
                else
                {
                    CastEnhancementPreparation enhancement = Prepare(step);
                    if (!enhancement.Valid)
                    {
                        // C853-2A: the rejected cast is never attempted, and
                        // a partial setup's own cleanup outcome stays
                        // observable: residual state halts later casts.
                        if (enhancement.CleanupFailure.Length != 0)
                        {
                            priorTransactionUnsettled = true;
                            report.Add(index, step,
                                CastExecutionStatus.ResidualStateUnsettled,
                                "enhancement-cleanup-failed:" +
                                    enhancement.CleanupFailure);
                        }
                        report.Add(index, step, CastExecutionStatus.FailedValidation,
                            "enhancement-unavailable:" + enhancement.Reason);
                    }
                    else
                    {
                        bool runtimeLifecycleEntered = false;
                        bool runtimeLifecycleSettled = false;
                        bool unsettledReported = false;
                        try
                        {
                            CastRuntimeValidation validation;
                            try { validation = _runtime.Validate(step); }
                            catch (Exception exception)
                            {
                                validation = CastRuntimeValidation.Fail(
                                    "validation-exception:" +
                                    exception.GetType().FullName + ":" +
                                    exception.Message);
                            }
                            if (!validation.Valid)
                                report.Add(index, step,
                                    CastExecutionStatus.FailedValidation,
                                    validation.Reason);
                            else
                            {
                                InstantCastResult result = null;
                                Exception submissionFailure = null;
                                runtimeLifecycleEntered = true;
                                try { result = _runtime.Fire(step); }
                                catch (Exception exception)
                                {
                                    submissionFailure = exception;
                                }
                                if (submissionFailure != null)
                                {
                                    InstantCastCompletion failedCleanup =
                                        Cleanup(step);
                                    runtimeLifecycleSettled =
                                        failedCleanup.Complete;
                                    report.Add(index, step,
                                        CastExecutionStatus.FailedSubmission,
                                        "instant-exception:" +
                                        submissionFailure.GetType().FullName + ":" +
                                        submissionFailure.Message +
                                        ";cleanup-complete:" +
                                        failedCleanup.Complete +
                                        ";cleanup-state:" +
                                        failedCleanup.Detail);
                                    if (!failedCleanup.Complete &&
                                        failedCleanup.ResidualDeliveryState)
                                    {
                                        priorTransactionUnsettled = true;
                                        unsettledReported = true;
                                        report.Add(index, step,
                                            CastExecutionStatus
                                                .ResidualStateUnsettled,
                                            failedCleanup.Detail);
                                    }
                                }
                                else if (result == null)
                                {
                                    InstantCastCompletion nullCleanup =
                                        Cleanup(step);
                                    runtimeLifecycleSettled =
                                        nullCleanup.Complete;
                                    report.Add(index, step,
                                        CastExecutionStatus.FailedSubmission,
                                        "instant-result-null;cleanup-complete:" +
                                        nullCleanup.Complete +
                                        ";cleanup-state:" +
                                        nullCleanup.Detail);
                                    if (!nullCleanup.Complete &&
                                        nullCleanup.ResidualDeliveryState)
                                    {
                                        priorTransactionUnsettled = true;
                                        unsettledReported = true;
                                        report.Add(index, step,
                                            CastExecutionStatus
                                                .ResidualStateUnsettled,
                                            nullCleanup.Detail);
                                    }
                                }
                                else
                                {
                                    if (result.Submitted)
                                    {
                                        report.Add(index, step,
                                            CastExecutionStatus.Submitted,
                                            "rule-cast-submitted");
                                        report.Add(index, step,
                                            CastExecutionStatus.CastStarted,
                                            "rule-cast-started");
                                    }
                                    if (result.SpendInvoked)
                                        report.Add(index, step,
                                            CastExecutionStatus.SpendInvoked,
                                            "ability-data-spend-invoked");
                                    if (result.ResourceSpent)
                                        report.Add(index, step,
                                            CastExecutionStatus.ResourceSpent,
                                            "native-resource-delta-observed");

                                    bool observed = result.EffectsObserved;
                                    InstantCastCompletion completion = result.Submitted
                                        ? InspectCompletion(step)
                                        : InstantCastCompletion.Settled(
                                            "rule-cast-not-submitted");
                                    for (int confirmationFrame = 0;
                                        result.Submitted &&
                                        (!completion.Complete ||
                                         (result.Succeeded && !observed)) &&
                                        confirmationFrame < 12;
                                        confirmationFrame++)
                                    {
                                        yield return null;
                                        if (result.Succeeded && !observed)
                                            observed = _runtime.EffectsObserved(step);
                                        // A settled transaction stays the
                                        // record: the runtime forgets a
                                        // settled touch, so inspecting it
                                        // again while the effect lands would
                                        // report a generic settlement instead
                                        // (kbp040-rc1-cast-sticky-instant).
                                        if (!completion.Complete)
                                            completion = InspectCompletion(step);
                                    }
                                    InstantCastCompletion cleanup = completion;
                                    if (!completion.Complete)
                                        cleanup = Cleanup(step);
                                    runtimeLifecycleSettled = cleanup.Complete;
                                    string terminalDetail = result.Detail +
                                        ";transaction-complete:" +
                                        completion.Complete +
                                        ";transaction-state:" +
                                        completion.Detail +
                                        ";cleanup-complete:" + cleanup.Complete +
                                        ";cleanup-state:" + cleanup.Detail;
                                    terminalDetail += CastEffectEvidence.Describe(_runtime, step);
                                    if (observed)
                                        report.Add(index, step, CastExecutionStatus.EffectObserved,
                                            "expected-effects-observed");
                                    if (!result.Submitted)
                                        report.Add(index, step,
                                            CastExecutionStatus.FailedSubmission,
                                            terminalDetail);
                                    else if (!result.Succeeded ||
                                        completion.Failed || cleanup.Failed)
                                        report.Add(index, step,
                                            CastExecutionStatus.FailedExecution,
                                            terminalDetail);
                                    else
                                        report.Add(index, step,
                                            observed && completion.Complete
                                                ? CastExecutionStatus.EffectConfirmed
                                                : CastExecutionStatus.TimedOutUnconfirmed,
                                            (observed
                                                ? "expected-effects-observed;"
                                                // The transaction itself completed and
                                                // used exactly one cast: only the
                                                // application is unproven.
                                                : completion.Complete && cleanup.Complete &&
                                                  AvailableCountJudgement.SingleCastSpend(step.Reservation,
                                                      result.AvailableBefore, result.AvailableAfter,
                                                      result.ResourceBefore, result.ResourceAfter,
                                                      result.SinglePreparationSpent)
                                                    ? CastSettlement.InstantSettled
                                                    : "expected-application-unconfirmed-after-confirmation-window;") +
                                            terminalDetail);
                                    if (result.ResourceSpent && step.Reservation.Unlimited)
                                        // Review M1: a verified free source must
                                        // not consume a paid resource.
                                        report.Add(index, step,
                                            CastExecutionStatus.FailedExecution,
                                            "unexpected-resource-spent-on-unlimited-source;" +
                                            result.Detail);
                                    else if (result.ResourceCountViolation != null)
                                        // Review A7: counts that do not show
                                        // what the reservation needs are
                                        // uncertainty.
                                        report.Add(index, step,
                                            CastExecutionStatus.FailedExecution,
                                            AvailableCountJudgement.PrefixFor(step.Reservation) +
                                            result.ResourceCountViolation + ";" +
                                            result.Detail);
                                    if (!cleanup.Complete &&
                                        cleanup.ResidualDeliveryState)
                                    {
                                        priorTransactionUnsettled = true;
                                        unsettledReported = true;
                                        report.Add(index, step,
                                            CastExecutionStatus
                                                .ResidualStateUnsettled,
                                            cleanup.Detail);
                                    }
                                }
                            }
                        }
                        finally
                        {
                            if (runtimeLifecycleEntered &&
                                !runtimeLifecycleSettled &&
                                !unsettledReported)
                            {
                                InstantCastCompletion finalCleanup =
                                    Cleanup(step);
                                if (finalCleanup.Failed)
                                    report.Add(index, step,
                                        CastExecutionStatus.FailedExecution,
                                        "iterator-finalizer:" +
                                            finalCleanup.Detail);
                                if (!finalCleanup.Complete &&
                                    finalCleanup.ResidualDeliveryState &&
                                    !unsettledReported)
                                {
                                    priorTransactionUnsettled = true;
                                    report.Add(index, step,
                                        CastExecutionStatus
                                            .ResidualStateUnsettled,
                                        "iterator-finalizer:" +
                                            finalCleanup.Detail);
                                }
                            }
                            enhancement.Dispose();
                            // R579-2: a lease that could not verify its
                            // native restoration is unsettled state: reported
                            // honestly, and no later cast inherits it.
                            if (enhancement.CleanupFailure.Length != 0)
                            {
                                priorTransactionUnsettled = true;
                                report.Add(index, step,
                                    CastExecutionStatus.ResidualStateUnsettled,
                                    "enhancement-cleanup-failed:" +
                                        enhancement.CleanupFailure);
                            }
                        }
                    }
                }
                sinceYield++;
                if (sinceYield >= _batchSize)
                {
                    sinceYield = 0;
                    yield return null;
                }
            }
        }

        private InstantCastCompletion InspectCompletion(CastStep step)
        {
            try
            {
                return _runtime.InspectCompletion(step) ??
                    InstantCastCompletion.Pending(
                        "completion-inspection-returned-null");
            }
            catch (Exception exception)
            {
                return InstantCastCompletion.Pending(
                    "completion-inspection-exception:" +
                    exception.GetType().FullName + ":" + exception.Message);
            }
        }

        private InstantCastCompletion Cleanup(CastStep step)
        {
            try
            {
                return _runtime.Cleanup(step) ??
                    InstantCastCompletion.Pending(
                        "completion-cleanup-returned-null");
            }
            catch (Exception exception)
            {
                return InstantCastCompletion.Pending(
                    "completion-cleanup-exception:" +
                    exception.GetType().FullName + ":" + exception.Message);
            }
        }

        private CastEnhancementPreparation Prepare(CastStep step)
        {
            // A casting-first step is prepared even with no enhancement, so
            // nothing the casting did not choose stays switched on for it.
            if (step.EnhancementIds.Count == 0 && !step.ExactEnhancements)
                return CastEnhancementPreparation.Pass(null);
            var runtime = _runtime as ICastEnhancementRuntimeAdapter;
            if (runtime == null)
                return step.EnhancementIds.Count == 0 ? CastEnhancementPreparation.Pass(null)
                    : CastEnhancementPreparation.Fail("runtime-adapter-unsupported");
            try
            {
                return runtime.PrepareEnhancements(step) ??
                    CastEnhancementPreparation.Fail("preparation-result-null");
            }
            catch (Exception exception)
            {
                return CastEnhancementPreparation.Fail("preparation-exception:" +
                    exception.GetType().FullName + ":" + exception.Message);
            }
        }
    }
}
