using System;
using System.Collections;
using KingmakerBuffPlanner.Domain.Planning;

namespace KingmakerBuffPlanner.Execution
{
    public sealed class AnimatedCastExecutor : ICastExecutor
    {
        private readonly ICastRuntimeAdapter _runtime;
        private readonly bool _outOfCombatOnly;
        private readonly string _configuredMode;

        public AnimatedCastExecutor(ICastRuntimeAdapter runtime,
            bool outOfCombatOnly, string configuredMode = "animated")
        {
            _runtime = runtime ?? throw new ArgumentNullException("runtime");
            _outOfCombatOnly = outOfCombatOnly;
            _configuredMode = configuredMode ?? "animated";
        }

        public IEnumerator Execute(CastPlan plan, ExecutionReport report)
        {
            if (plan == null) throw new ArgumentNullException("plan");
            if (report == null) throw new ArgumentNullException("report");
            bool priorTransactionUnsettled = false;
            for (int index = 0; index < plan.Steps.Count; index++)
            {
                CastStep step = plan.Steps[index];
                report.Add(index, step, CastExecutionStatus.StrategySelected,
                    "configured-mode:" + _configuredMode +
                    ";selected-strategy:native-command;provider-capability:" +
                    step.ExecutionStrategy + ";reason:" +
                    step.ExecutionStrategyReason);
                if (priorTransactionUnsettled)
                {
                    report.Add(index, step, CastExecutionStatus.FailedValidation,
                        "prior-animated-transaction-unsettled");
                    continue;
                }
                if (_outOfCombatOnly && _runtime.IsInCombat)
                {
                    report.Add(index, step, CastExecutionStatus.FailedValidation, "combat-policy");
                    continue;
                }
                if (step.Reservation == null || !step.Reservation.CostKnown)
                {
                    // Review M1: an unknown cost is never treated as free.
                    report.Add(index, step, CastExecutionStatus.FailedValidation,
                        "reservation-cost-unknown");
                    continue;
                }
                CastEnhancementPreparation enhancement = Prepare(step);
                if (!enhancement.Valid)
                {
                    // C853-2A: the rejected cast is never attempted, and a
                    // partially-set-up native state's own cleanup outcome
                    // stays observable: residual state halts later casts.
                    if (enhancement.CleanupFailure.Length != 0)
                    {
                        priorTransactionUnsettled = true;
                        report.Add(index, step,
                            CastExecutionStatus.ResidualStateUnsettled,
                            "enhancement-cleanup-failed:" + enhancement.CleanupFailure);
                    }
                    report.Add(index, step, CastExecutionStatus.FailedValidation,
                        "enhancement-unavailable:" + enhancement.Reason);
                    continue;
                }
                CastRuntimeValidation validation;
                try { validation = _runtime.Validate(step); }
                catch (Exception exception)
                {
                    validation = CastRuntimeValidation.Fail(
                        "validation-exception:" + exception.GetType().FullName +
                        ":" + exception.Message);
                }
                if (!validation.Valid)
                {
                    enhancement.Dispose();
                    if (enhancement.CleanupFailure.Length != 0)
                    {
                        priorTransactionUnsettled = true;
                        report.Add(index, step,
                            CastExecutionStatus.ResidualStateUnsettled,
                            "enhancement-cleanup-failed:" +
                            enhancement.CleanupFailure);
                    }
                    report.Add(index, step, CastExecutionStatus.FailedValidation,
                        validation.Reason);
                    continue;
                }
                IAnimatedCastOperation operation;
                try { operation = _runtime.StartAnimated(step); }
                catch (Exception exception)
                {
                    enhancement.Dispose();
                    if (enhancement.CleanupFailure.Length != 0)
                    {
                        priorTransactionUnsettled = true;
                        report.Add(index, step,
                            CastExecutionStatus.ResidualStateUnsettled,
                            "enhancement-cleanup-failed:" +
                            enhancement.CleanupFailure);
                    }
                    report.Add(index, step, CastExecutionStatus.FailedSubmission,
                        "start-exception:" + exception.GetType().FullName + ":" + exception.Message);
                    continue;
                }
                if (operation == null)
                {
                    enhancement.Dispose();
                    if (enhancement.CleanupFailure.Length != 0)
                    {
                        priorTransactionUnsettled = true;
                        report.Add(index, step,
                            CastExecutionStatus.ResidualStateUnsettled,
                            "enhancement-cleanup-failed:" +
                            enhancement.CleanupFailure);
                    }
                    report.Add(index, step, CastExecutionStatus.FailedSubmission, "operation-null");
                    continue;
                }
                Exception cleanupFailure = null;
                Exception operationFailure = null;
                bool operationBodyCompleted = false;
                string enhancementCleanupDetail = null;
                try
                {
                    report.Add(index, step, CastExecutionStatus.Queued, "animated-command-queued");
                    bool startedRecorded = false;
                    while (true)
                    {
                        bool completed = false;
                        try
                        {
                            completed = operation.IsCompleted;
                            if (!startedRecorded && operation.IsStarted)
                            {
                                report.Add(index, step,
                                    CastExecutionStatus.CastStarted,
                                    "animated-command-started");
                                startedRecorded = true;
                            }
                        }
                        catch (Exception exception)
                        { operationFailure = exception; }
                        if (completed || operationFailure != null) break;
                        yield return null;
                    }
                    if (operationFailure == null)
                    {
                        try
                        {
                            if (!startedRecorded && operation.IsStarted)
                                report.Add(index, step,
                                    CastExecutionStatus.CastStarted,
                                    "animated-command-started");
                            bool resourceSpent = operation.ResourceSpent;
                            bool operationSucceeded = false;
                            try
                            {
                                operationSucceeded = operation.Succeeded;
                                bool effectsObserved = operation.EffectsObserved;
                                string terminalDetail = operation.Detail +
                                    CastEffectEvidence.Describe(operation, step);
                                if (effectsObserved)
                                    report.Add(index, step, CastExecutionStatus.EffectObserved,
                                        "expected-effects-observed;" + terminalDetail);
                                if (operation.TimedOut)
                                    report.Add(index, step,
                                        CastExecutionStatus.TimedOutUnconfirmed,
                                        terminalDetail);
                                else if (!operationSucceeded)
                                    report.Add(index, step,
                                        CastExecutionStatus.FailedExecution,
                                        terminalDetail);
                                else if (effectsObserved)
                                    report.Add(index, step,
                                        CastExecutionStatus.EffectConfirmed,
                                        "expected-effects-observed;" +
                                        terminalDetail);
                                else
                                    // The command completed and succeeded,
                                    // using exactly one cast: only the
                                    // application is unproven.
                                    report.Add(index, step,
                                        CastExecutionStatus.TimedOutUnconfirmed,
                                        (SingleCastSpend(operation, step)
                                            ? CastSettlement.AnimatedSettled
                                            : "expected-application-unconfirmed;") +
                                        terminalDetail);
                            }
                            finally
                            {
                                // Preserve the established successful command
                                // evidence/order used by qualification readers.
                                // A failed command or observer still retains
                                // the resource decrease already read above.
                                if (resourceSpent)
                                    report.Add(index, step, CastExecutionStatus.ResourceSpent,
                                        operationSucceeded ? "native-command-spend-completed"
                                            : "native-resource-delta-observed");
                            }
                            if (resourceSpent && step.Reservation.Unlimited)
                                report.Add(index, step,
                                    CastExecutionStatus.FailedExecution,
                                    "unexpected-resource-spent-on-unlimited-source;" +
                                    operation.Detail);
                            else if (operation.ResourceCountViolation != null)
                                // Review A7: counts that do not show what the
                                // reservation needs are uncertainty, never
                                // success.
                                report.Add(index, step,
                                    CastExecutionStatus.FailedExecution,
                                    AvailableCountJudgement.PrefixFor(step.Reservation) +
                                    operation.ResourceCountViolation + ";" +
                                    operation.Detail);
                        }
                        catch (Exception exception)
                        { operationFailure = exception; }
                    }
                    if (operationFailure != null)
                        report.Add(index, step,
                            CastExecutionStatus.FailedExecution,
                            "animated-operation-exception:" +
                            operationFailure.GetType().FullName + ":" +
                            operationFailure.Message);
                    operationBodyCompleted = true;
                }
                finally
                {
                    try { operation.Dispose(); }
                    catch (Exception exception)
                    {
                        cleanupFailure = exception;
                    }
                    finally
                    {
                        enhancement.Dispose();
                        // R736-2: on a disposal-only exit (cancellation,
                        // deadline, teardown - the code after this block
                        // never runs) the enhancement outcome is REPORTED
                        // here, never merely captured: the unsettled native
                        // state detail survives the iterator's death next
                        // to the interruption record. Clearing the detail
                        // after reporting keeps normal completion from
                        // double-reporting in the post-block.
                        enhancementCleanupDetail =
                            enhancement.CleanupFailure.Length == 0
                                ? null : enhancement.CleanupFailure;
                        if (!operationBodyCompleted && enhancementCleanupDetail != null)
                        {
                            report.Add(index, step,
                                CastExecutionStatus.ResidualStateUnsettled,
                                "enhancement-cleanup-failed:" + enhancementCleanupDetail);
                            enhancementCleanupDetail = null;
                        }
                    }
                    // Review L2: when the iterator is disposed while the
                    // operation is in flight (owner cancellation), the code
                    // after this block never runs; report the abandonment
                    // and the cleanup outcome here instead of losing them.
                    if (!operationBodyCompleted)
                    {
                        report.Add(index, step, CastExecutionStatus.FailedExecution,
                            "animated-operation-abandoned-in-flight");
                        bool residual;
                        try { residual = operation.HasResidualDeliveryState; }
                        catch (Exception) { residual = true; }
                        if (cleanupFailure != null || residual)
                            report.Add(index, step,
                                CastExecutionStatus.ResidualStateUnsettled,
                                cleanupFailure == null
                                    ? "animated-delivery-state-remained-after-cancel-cleanup;" +
                                        SafeDetail(operation)
                                    : "animated-cancel-cleanup-exception:" +
                                        cleanupFailure.GetType().FullName + ":" +
                                        cleanupFailure.Message);
                    }
                }
                try
                {
                    // R579-2/C853-2B: an enhancement lease that could not
                    // verify its native restoration is unsettled state
                    // exactly like a delivery residue: reported, and no
                    // later cast runs until the state is re-established.
                    if (enhancementCleanupDetail != null)
                    {
                        priorTransactionUnsettled = true;
                        report.Add(index, step,
                            CastExecutionStatus.ResidualStateUnsettled,
                            "enhancement-cleanup-failed:" + enhancementCleanupDetail);
                    }
                    if (cleanupFailure != null ||
                        operation.HasResidualDeliveryState)
                    {
                        priorTransactionUnsettled = true;
                        report.Add(index, step,
                            CastExecutionStatus.ResidualStateUnsettled,
                            cleanupFailure == null
                                ? "animated-delivery-state-remained-after-cleanup;" +
                                    operation.Detail
                                : "animated-cleanup-exception:" +
                                    cleanupFailure.GetType().FullName + ":" +
                                    cleanupFailure.Message);
                    }
                }
                catch (Exception exception)
                {
                    priorTransactionUnsettled = true;
                    report.Add(index, step,
                        CastExecutionStatus.ResidualStateUnsettled,
                        "animated-residual-inspection-exception:" +
                        exception.GetType().FullName + ":" +
                        exception.Message);
                }
                yield return null;
            }
        }

        private static bool SingleCastSpend(IAnimatedCastOperation operation, CastStep step)
        {
            var counts = operation as IAvailableCountEvidence;
            return counts != null && AvailableCountJudgement.SingleCastSpend(step.Reservation,
                counts.AvailableBefore, counts.AvailableAfter, counts.ResourceBefore, counts.ResourceAfter,
                counts.SinglePreparationSpent);
        }

        private static string SafeDetail(IAnimatedCastOperation operation)
        {
            try { return operation.Detail; }
            catch (Exception exception) { return "detail-exception:" + exception.GetType().Name; }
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
