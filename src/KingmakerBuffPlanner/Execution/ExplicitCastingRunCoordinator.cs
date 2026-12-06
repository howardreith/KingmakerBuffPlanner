using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using KingmakerBuffPlanner.Domain.Effects;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.Execution
{
    // The per-casting result of a coordinated explicit run.
    public sealed class ExplicitCastingRunEntry
    {
        internal ExplicitCastingRunEntry(string castingId, bool processed,
            bool nativeSubmissionReported, bool confirmed, string finalStatus,
            string detail, bool resourceSpentReported = false,
            bool spendInvoked = false, bool effectObserved = false,
            bool settledFailure = false)
        {
            SettledFailure = settledFailure;
            CastingId = castingId;
            Processed = processed;
            NativeSubmissionReported = nativeSubmissionReported;
            Confirmed = confirmed;
            FinalStatus = finalStatus ?? string.Empty;
            Detail = detail ?? string.Empty;
            ResourceSpentReported = resourceSpentReported;
            SpendInvoked = spendInvoked;
            EffectObserved = effectObserved;
        }

        // Resource spending is reported separately from the effect: the
        // executor observed the native resource being spent (ResourceSpent)
        // or invoked the native spend (SpendInvoked). Neither says anything
        // about whether the effect landed, and neither is ever reversed.
        public bool ResourceSpentReported { get; private set; }
        public bool SpendInvoked { get; private set; }
        public bool EffectObserved { get; private set; }
        // Not confirmed, but conclusively settled and confined to this
        // casting: the native command completed and cleaned up, it spent
        // exactly its reservation, and only the expected application is
        // unproven (for example the game kept an existing instance). Under
        // Cast available the run continued past it.
        public bool SettledFailure { get; private set; }

        public string CastingId { get; private set; }
        // Review L2: the executor was invoked for this casting (validation
        // may still have refused it before any native call). False when the
        // run halted, was cancelled or hit its limit before this casting.
        public bool Processed { get; private set; }
        // The executor reported a native submission/command for this
        // casting (queued, submitted, started, spend or effect records). A
        // validation refusal is Processed but never a submission.
        public bool NativeSubmissionReported { get; private set; }
        public bool Confirmed { get; private set; }
        public string FinalStatus { get; private set; }
        public string Detail { get; private set; }
    }

    public sealed class ExplicitCastingRunOutcome
    {
        internal ExplicitCastingRunOutcome(string projectionId,
            IList<ExplicitCastingRunEntry> entries, string haltedAfterCastingId,
            string haltReason, bool cancelled)
        {
            ProjectionId = projectionId ?? string.Empty;
            Entries = new ReadOnlyCollection<ExplicitCastingRunEntry>(entries);
            HaltedAfterCastingId = haltedAfterCastingId;
            HaltReason = haltReason ?? string.Empty;
            Cancelled = cancelled;
        }

        public string ProjectionId { get; private set; }
        public IReadOnlyList<ExplicitCastingRunEntry> Entries { get; private set; }
        public string HaltedAfterCastingId { get; private set; }
        public string HaltReason { get; private set; }
        // The run was disposed/abandoned by its owner before finishing. The
        // in-flight casting's executor was disposed (its own cleanup ran);
        // effects already applied and resources already spent are NOT
        // reversed — the entry reports what the executor recorded.
        public bool Cancelled { get; private set; }
        public bool Halted { get { return HaltedAfterCastingId != null || HaltReason.Length != 0; } }
        public bool AllConfirmed
        {
            get { return !Halted && Entries.All(entry => entry.Confirmed); }
        }
    }

    // Review K5/L2: runs an approved explicit projection through an
    // EXISTING executor (instant or animated, unchanged) one casting at a
    // time and stops all FUTURE submissions as soon as a casting is not
    // positively confirmed — validation/preparation/submission failure, a
    // required-enhancement failure, an unconfirmed or timed-out result,
    // unsettled residual state, or uncertain executor cleanup.
    //
    // The coordinator OWNS each nested executor iterator: it disposes it
    // exactly once on normal exhaustion, on failure, and when the OUTER
    // iterator is disposed while suspended (cancellation, deadline,
    // teardown), so the executor's own finally-block cleanup always runs.
    // Nothing is retried. Already-applied effects and spent resources are
    // not (and cannot be) rolled back; the outcome reports them truthfully.
    // The completion callback is invoked exactly once, including from the
    // cancellation path.
    //
    // Cast available (player report, 0.6.23): with continueAfterSettledFailure
    // a casting whose failure is conclusively settled and confined to itself
    // (see IsSettledFailure) no longer stops independent later castings. Its
    // actual spend and outcome are still reported as a failure. A later
    // casting that applies, removes or tests, on the same unit, an effect a
    // failed or withheld casting was expected to apply or remove may rest
    // on that expectation; it is withheld, never attempted, and its own
    // expected changes taint its successors the same way. What a casting
    // merely tests (a creature-type condition) never taints anything. Every
    // other failure still stops the run, and Require full plan never
    // continues.
    public sealed class ExplicitCastingRunCoordinator
    {
        // NotProcessed detail of a casting withheld after a settled failure.
        public const string WithheldPrefix = "withheld-dependent:";

        private static readonly CastExecutionStatus[] Stopping =
        {
            CastExecutionStatus.FailedValidation,
            CastExecutionStatus.FailedSubmission,
            CastExecutionStatus.FailedExecution,
            CastExecutionStatus.TimedOutUnconfirmed,
            CastExecutionStatus.ResidualStateUnsettled
        };

        private static readonly CastExecutionStatus[] SubmissionEvidence =
        {
            CastExecutionStatus.Queued,
            CastExecutionStatus.Submitted,
            CastExecutionStatus.CastStarted,
            CastExecutionStatus.SpendInvoked,
            CastExecutionStatus.ResourceSpent,
            CastExecutionStatus.EffectConfirmed
        };

        private readonly ICastExecutor _executor;
        private readonly int _maximumSubmissions;
        private readonly bool _continueAfterSettledFailure;

        public ExplicitCastingRunCoordinator(ICastExecutor executor,
            int maximumSubmissions = int.MaxValue, bool continueAfterSettledFailure = false)
        {
            _executor = executor ?? throw new ArgumentNullException("executor");
            if (maximumSubmissions < 1)
                throw new ArgumentOutOfRangeException("maximumSubmissions");
            _maximumSubmissions = maximumSubmissions;
            _continueAfterSettledFailure = continueAfterSettledFailure;
        }

        public IEnumerator Run(ExplicitStepConversion projection,
            Action<ExplicitCastingRunOutcome> completed)
        {
            return Run(projection, completed, null);
        }

        // castingFinished observes each casting as soon as its executor has
        // finished and been disposed (progress only: an observer exception
        // is swallowed and never changes the run).
        public IEnumerator Run(ExplicitStepConversion projection,
            Action<ExplicitCastingRunOutcome> completed,
            Action<ExplicitCastingRunEntry> castingFinished)
        {
            if (projection == null) throw new ArgumentNullException("projection");
            if (completed == null) throw new ArgumentNullException("completed");
            return RunCore(projection, completed, castingFinished);
        }

        private IEnumerator RunCore(ExplicitStepConversion projection,
            Action<ExplicitCastingRunOutcome> completed,
            Action<ExplicitCastingRunEntry> castingFinished)
        {
            var entries = new List<ExplicitCastingRunEntry>();
            if (!projection.Converted)
            {
                completed(new ExplicitCastingRunOutcome(projection.ProjectionId,
                    entries, null, "projection-not-converted:" + projection.Refusal, false));
                yield break;
            }
            bool reported = false;
            IEnumerator active = null;
            ExecutionReport activeReport = null;
            int activeIndex = -1;
            string haltedAfter = null;
            string haltReason = null;
            // Castings of this run that spent their reservation natively: a
            // confirmed one, or a settled failure (whose spend is proven).
            var spentSteps = new List<CastStep>();
            // "<unit>\u001f<effect>" pairs a failed or withheld casting was
            // expected to apply or remove; null: nothing is tainted yet.
            HashSet<string> tainted = null;
            bool taintedEverything = false;
            string taintOrigin = null;
            try
            {
                for (int index = 0; index < projection.Plan.Steps.Count; index++)
                {
                    string castingId = projection.CastingIds[index];
                    if (haltReason != null)
                    {
                        entries.Add(NotProcessed(castingId, haltReason));
                        continue;
                    }
                    if (index >= _maximumSubmissions)
                    {
                        haltReason = "submission-limit:" + _maximumSubmissions;
                        entries.Add(NotProcessed(castingId, haltReason));
                        continue;
                    }
                    CastStep planned = projection.Plan.Steps[index];
                    if (tainted != null)
                    {
                        StepFootprint footprint = Footprint(planned, Reach(projection, index));
                        if (taintedEverything || footprint == null || footprint.Changes.Overlaps(tainted) ||
                            footprint.Reads.Overlaps(tainted))
                        {
                            // Never attempted: its admission may rest on what
                            // the failed casting was expected to do.
                            if (footprint == null) taintedEverything = true;
                            else tainted.UnionWith(footprint.Changes);
                            entries.Add(new ExplicitCastingRunEntry(castingId, false, false, false,
                                "NotProcessed", WithheldPrefix + taintOrigin));
                            continue;
                        }
                    }
                    CastStep step = PreparedRunContext.ForStep(planned, spentSteps);
                    var single = new CastPlan(new[] { step },
                        new TargetPlanOutcome[0],
                        new[] { "explicit-run;projection=" + projection.ProjectionId +
                            ";casting=" + castingId });
                    var report = new ExecutionReport(single);
                    activeReport = report;
                    activeIndex = index;
                    try { active = _executor.Execute(single, report); }
                    catch (Exception exception)
                    {
                        active = null;
                        report.Add(0, step, CastExecutionStatus.FailedExecution,
                            "executor-acquire-exception:" + Describe(exception));
                    }
                    if (active == null && report.Records.Count == 0)
                        report.Add(0, step, CastExecutionStatus.FailedExecution,
                            "executor-returned-no-iterator");
                    while (active != null)
                    {
                        bool moved = false;
                        object current = null;
                        try
                        {
                            moved = active.MoveNext();
                            if (moved) current = active.Current;
                        }
                        catch (Exception exception)
                        {
                            moved = false;
                            report.Add(0, step, CastExecutionStatus.FailedExecution,
                                "executor-exception:" + Describe(exception));
                        }
                        if (!moved) break;
                        yield return current;
                    }
                    // Exhausted or failed: dispose exactly once. A disposal
                    // failure is uncertain cleanup, recorded beside (never
                    // instead of) any earlier failure.
                    string disposeFailure = DisposeOnce(ref active);
                    if (disposeFailure != null)
                        report.Add(0, step, CastExecutionStatus.ResidualStateUnsettled,
                            "executor-dispose-exception:" + disposeFailure);
                    activeReport = null;
                    activeIndex = -1;
                    ExplicitCastingRunEntry entry = Evaluate(castingId, report);
                    bool settled = !entry.Confirmed && _continueAfterSettledFailure &&
                        IsSettledFailure(report, step);
                    if (settled)
                        entry = new ExplicitCastingRunEntry(entry.CastingId, true,
                            entry.NativeSubmissionReported, false, entry.FinalStatus, entry.Detail,
                            entry.ResourceSpentReported, entry.SpendInvoked, entry.EffectObserved, true);
                    entries.Add(entry);
                    if (castingFinished != null)
                    {
                        try { castingFinished(entry); }
                        catch (Exception)
                        {
                            // Progress observation never alters the run.
                        }
                    }
                    if (!entry.Confirmed && !settled)
                    {
                        haltedAfter = castingId;
                        haltReason = entry.FinalStatus + ":" + entry.Detail;
                    }
                    else
                    {
                        if (settled)
                        {
                            StepFootprint footprint = Footprint(planned, Reach(projection, index));
                            if (tainted == null)
                            {
                                tainted = new HashSet<string>(StringComparer.Ordinal);
                                taintOrigin = castingId;
                            }
                            if (footprint == null) taintedEverything = true;
                            else tainted.UnionWith(footprint.Changes);
                        }
                        // A settled failure spent exactly its reservation (or
                        // nothing for an unlimited source): like a confirmed
                        // casting, its prepared copy is accounted for.
                        spentSteps.Add(planned);
                        // One frame between castings: an owner that stops the run
                        // here stops it BETWEEN castings (the next one never
                        // starts), not in the middle of the next submission.
                        if (index + 1 < projection.Plan.Steps.Count)
                            yield return null;
                    }
                }
                reported = true;
                completed(new ExplicitCastingRunOutcome(projection.ProjectionId, entries,
                    haltedAfter, haltReason, false));
            }
            finally
            {
                if (!reported)
                {
                    // The OUTER iterator was disposed (or an unexpected
                    // failure escaped) while a casting was in flight:
                    // propagate disposal so the executor's own cleanup runs.
                    string disposeFailure = DisposeOnce(ref active);
                    if (activeIndex >= 0 && activeReport != null)
                    {
                        CastStep step = projection.Plan.Steps[activeIndex];
                        if (disposeFailure != null)
                            activeReport.Add(0, step, CastExecutionStatus.ResidualStateUnsettled,
                                "executor-dispose-exception:" + disposeFailure);
                        ExplicitCastingRunEntry inFlight = Evaluate(
                            projection.CastingIds[activeIndex], activeReport);
                        entries.Add(new ExplicitCastingRunEntry(inFlight.CastingId, true,
                            inFlight.NativeSubmissionReported, false,
                            "Cancelled", "cancelled-in-flight;last:" + inFlight.FinalStatus +
                            ":" + inFlight.Detail, inFlight.ResourceSpentReported,
                            inFlight.SpendInvoked, inFlight.EffectObserved));
                        haltedAfter = inFlight.CastingId;
                    }
                    string cancelReason = "cancelled" +
                        (disposeFailure != null ? ";cleanup-uncertain:" + disposeFailure : string.Empty);
                    for (int index = entries.Count; index < projection.Plan.Steps.Count; index++)
                        entries.Add(NotProcessed(projection.CastingIds[index], cancelReason));
                    reported = true;
                    completed(new ExplicitCastingRunOutcome(projection.ProjectionId, entries,
                        haltedAfter, haltReason ?? cancelReason, true));
                }
            }
        }

        private static ExplicitCastingRunEntry NotProcessed(string castingId, string reason)
        {
            return new ExplicitCastingRunEntry(castingId, false, false, false,
                "NotProcessed", "halted:" + reason);
        }

        private static ExplicitCastingRunEntry Evaluate(string castingId, ExecutionReport report)
        {
            CastExecutionRecord stop = report.Records.FirstOrDefault(
                record => Stopping.Contains(record.Status));
            bool confirmed = stop == null && report.Records.Any(
                record => record.Status == CastExecutionStatus.EffectConfirmed);
            bool submitted = report.Records.Any(
                record => SubmissionEvidence.Contains(record.Status));
            // Animated records resource use after confirmation. Preserve the
            // confirmation's effect evidence in the run report instead of
            // replacing it with the final resource bookkeeping record.
            CastExecutionRecord last = confirmed
                ? report.Records.Last(record => record.Status == CastExecutionStatus.EffectConfirmed)
                : report.Records.LastOrDefault();
            string status = stop != null ? stop.Status.ToString()
                : last == null ? "NoRecord"
                : confirmed ? last.Status.ToString() : "NotConfirmed";
            string detail = stop != null ? stop.Detail
                : last == null ? "no-executor-record" : last.Status + ":" + last.Detail;
            // Confirmation and native spending are independent evidence.
            // In Animated mode the later ResourceSpent detail also proves
            // that the native command route completed; retain its actual
            // record alongside the confirmation, rather than inferring it
            // from the spending boolean or losing it to record ordering.
            if (confirmed)
            {
                string spending = string.Join(";", report.Records
                    .Where(record => record.Status == CastExecutionStatus.ResourceSpent ||
                        record.Status == CastExecutionStatus.SpendInvoked)
                    .Select(record => record.Status + ":" + record.Detail).ToArray());
                if (spending.Length != 0) detail += "|spending:" + spending;
            }
            // Every later stopping record (e.g. uncertain cleanup after a
            // failure) is kept in the detail, never replacing the first.
            string later = string.Join(";", report.Records
                .Where(record => Stopping.Contains(record.Status) && !ReferenceEquals(record, stop))
                .Select(record => record.Status + ":" + record.Detail).ToArray());
            if (later.Length != 0) detail += "|also:" + later;
            return new ExplicitCastingRunEntry(castingId, true, submitted, confirmed,
                status, detail,
                report.Records.Any(record => record.Status == CastExecutionStatus.ResourceSpent),
                report.Records.Any(record => record.Status == CastExecutionStatus.SpendInvoked),
                report.Records.Any(record => record.Status == CastExecutionStatus.EffectObserved ||
                    record.Status == CastExecutionStatus.EffectConfirmed));
        }

        // A failure is settled and confined to its casting only when ALL of:
        //  - its one stopping record is the executor's settled-unconfirmed
        //    terminal (CastSettlement): the native transaction or command
        //    completed (not timed out, not in flight) and the expected
        //    application alone is unproven;
        //  - no other stopping record exists: no refusal, submission or
        //    execution failure, count violation, unexpected spend, residual
        //    state or uncertain cleanup/disposal;
        //  - the native spend matches the reservation exactly: a finite
        //    source observed its resource decrease (and passed the count
        //    judgement), an unlimited one observed none.
        // A refusal before submission (a late shortage, a missing provider)
        // is NOT settled: the plan's model of the game was wrong somewhere.
        internal static bool IsSettledFailure(ExecutionReport report, CastStep step)
        {
            if (report == null || step == null || step.Reservation == null || !step.Reservation.CostKnown)
                return false;
            List<CastExecutionRecord> stops = report.Records
                .Where(record => Stopping.Contains(record.Status)).ToList();
            if (stops.Count != 1 || !CastSettlement.IsSettledUnconfirmed(stops[0])) return false;
            if (report.Records.Any(record => record.Status == CastExecutionStatus.EffectConfirmed))
                return false;
            bool spent = report.Records.Any(record => record.Status == CastExecutionStatus.ResourceSpent);
            return spent == !step.Reservation.Unlimited;
        }

        // What a casting's expected effect expression may change (apply or
        // remove) and what it tests, as "<unit>\u001f<effect>" pairs over every
        // unit it may reach: its recipients, plus the planner's recorded reach
        // of a group burst (units that only lose an effect, units possibly
        // reached). Every branch counts (the binding already removed the
        // impossible ones). A natively selected secondary owner counts on
        // every candidate. Null when the casting has no expression or no
        // recipient, or an owner stays unresolved: its reach is unknown.
        internal static StepFootprint Footprint(CastStep step, IEnumerable<string> reach = null)
        {
            if (step == null || step.ExpectedEffects == null || step.Provider == null) return null;
            List<string> recipients = step.ExpectedRecipientUnitIds
                .Concat(step.TargetUnitIds).Concat(reach ?? new string[0])
                .Where(id => !string.IsNullOrEmpty(id))
                .Distinct(StringComparer.Ordinal).ToList();
            if (recipients.Count == 0) return null;
            var footprint = new StepFootprint();
            string caster = step.Provider.CasterUnitId;
            foreach (string recipient in recipients)
            {
                var scope = new EffectRecipientScope(step.ExpectedEffects, caster, recipient);
                CollectFootprint(step.ExpectedEffects, null, scope, caster, recipient, footprint);
            }
            // An owner left unresolved may be anyone: the reach is unknown.
            return footprint.Changes.Concat(footprint.Reads)
                .Any(pair => pair.StartsWith(UnknownOwner, StringComparison.Ordinal)) ? null : footprint;
        }

        private static IEnumerable<string> Reach(ExplicitStepConversion projection, int index)
        {
            return index < projection.ReachUnitIds.Count && projection.ReachUnitIds[index] != null
                ? projection.ReachUnitIds[index] : (IEnumerable<string>)new string[0];
        }

        // Changes: what the casting may apply or remove. Reads: what its
        // conditions test. Only changes can make a later casting's plan wrong.
        internal sealed class StepFootprint
        {
            internal readonly HashSet<string> Changes = new HashSet<string>(StringComparer.Ordinal);
            internal readonly HashSet<string> Reads = new HashSet<string>(StringComparer.Ordinal);
        }

        private const string UnknownOwner = "*\u001f";

        private static void CollectFootprint(EffectExpression expression, EffectTarget? outer,
            EffectRecipientScope scope, string caster, string recipient, StepFootprint footprint)
        {
            var leaf = expression as EffectLeafExpression;
            if (leaf != null)
            {
                IEnumerable<string> owners = leaf.SecondarySelection != null
                    ? leaf.SecondarySelection.CandidateUnitIds.Concat(leaf.SecondarySelection.PredictedUnitIds)
                    : new[] { scope.Owner(leaf, EffectRecipientScope.Resolve(leaf.Target, outer)) };
                foreach (string owner in owners) AddPair(footprint.Changes, owner, leaf.EffectId);
                return;
            }
            var empty = expression as EmptyEffectExpression;
            if (empty != null)
            {
                if (empty.Removal != null)
                    AddPair(footprint.Changes, scope.Owner(EffectRecipientScope.Resolve(empty.Removal.Target, outer)),
                        empty.Removal.EffectId);
                return;
            }
            var sequence = expression as SequenceEffectExpression;
            if (sequence != null)
            {
                foreach (EffectExpression child in sequence.Children)
                    CollectFootprint(child, outer, scope, caster, recipient, footprint);
                return;
            }
            var conditional = expression as ConditionalEffectExpression;
            if (conditional != null)
            {
                if (conditional.RecipientFactGate != null)
                    foreach (KeyValuePair<string, bool> fact in conditional.RecipientFactGate.Facts)
                        if (!RecipientFactGate.IsRelation(fact.Key))
                            AddPair(footprint.Reads, recipient, RecipientFactGate.EffectIdOf(fact.Key));
                if (conditional.CasterFactGate != null)
                    foreach (KeyValuePair<string, bool> fact in conditional.CasterFactGate.Facts)
                    {
                        int level;
                        if (!CasterLevelPredicate.TryParse(fact.Key, out level))
                            AddPair(footprint.Reads, caster, fact.Key);
                    }
                CollectFootprint(conditional.WhenTrue, outer, scope, caster, recipient, footprint);
                CollectFootprint(conditional.WhenFalse, outer, scope, caster, recipient, footprint);
                return;
            }
            var targeted = expression as TargetedEffectExpression;
            if (targeted != null)
            {
                CollectFootprint(targeted.Child, EffectRecipientScope.Resolve(targeted.Target, outer),
                    scope, caster, recipient, footprint);
                return;
            }
            var reference = expression as ReferencedAbilityExpression;
            if (reference != null) CollectFootprint(reference.Child, outer, scope, caster, recipient, footprint);
        }

        private static void AddPair(HashSet<string> pairs, string unit, string effect)
        {
            if (string.IsNullOrEmpty(effect)) return;
            pairs.Add(string.IsNullOrEmpty(unit) ? UnknownOwner + effect : unit + "\u001f" + effect);
        }

        private static string DisposeOnce(ref IEnumerator active)
        {
            IEnumerator owned = active;
            active = null;
            var disposable = owned as IDisposable;
            if (disposable == null) return null;
            try
            {
                disposable.Dispose();
                return null;
            }
            catch (Exception exception)
            {
                return Describe(exception);
            }
        }

        private static string Describe(Exception exception)
        {
            return exception.GetType().Name + ":" + exception.Message;
        }
    }
    // The executors' marker for a settled unconfirmed terminal: the native
    // transaction (Instant) or command (Animated) completed without timing
    // out, and nothing but the expected application is unproven. Residual
    // state, cleanup, spending and count problems are separate stopping
    // records, judged by the coordinator.
    public static class CastSettlement
    {
        public const string InstantSettled =
            "expected-application-unconfirmed-after-confirmation-window;native-transaction-settled;";
        public const string AnimatedSettled =
            "expected-application-unconfirmed;native-command-settled;";

        public static bool IsSettledUnconfirmed(CastExecutionRecord record)
        {
            return record != null && record.Status == CastExecutionStatus.TimedOutUnconfirmed &&
                (record.Detail.StartsWith(InstantSettled, StringComparison.Ordinal) ||
                 record.Detail.StartsWith(AnimatedSettled, StringComparison.Ordinal));
        }
    }
}
