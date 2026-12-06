using System;
using System.Collections.Generic;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Execution;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.Tests
{
    // PR #33 review: which later castings a settled, unconfirmed casting may
    // let run. Real native 2.1.7b blueprints, the production compiler, gate,
    // converter, executors and coordinator; only the game's answers are
    // simulated (ContinuationRuntime).
    internal static partial class Program
    {
        private static void RunCastingContinuationTests()
        {
            foreach (string executionMode in new[] { "instant", "animated" })
            {
                string mode = executionMode;
                Run("cast-continuation-area-removal-withholds-dependent-" + mode,
                    () => TestContinuationGoodHopeRemoval(mode));
                Run("cast-continuation-shared-type-check-does-not-withhold-" + mode,
                    () => TestContinuationSharedTypeCheck(mode));
            }
            Run("cast-continuation-settled-touch-delivery-is-not-a-timeout", TestContinuationStickySettled);
        }

        // Review P1: allies at 0, 10 and 20 feet; the one at 10 under Crushing
        // Despair. Good Hope centred on the ally at 0 benefits it and is
        // expected to clear the Despair of the ally at 10, who only loses an
        // effect: neither its anchor nor a beneficiary. A second Good Hope
        // centred at 20 feet is needed only for that cleared ally. With the
        // first cast unconfirmed, the second rests on an unproven removal and
        // must not spend a slot.
        private static void TestContinuationGoodHopeRemoval(string mode)
        {
            var dump = new NativeBlueprintDump(MbbGoodHope, MbbGoodHopeBuff);
            string despair = "buff-predicate:" + MbbCrushingDespairBuff;
            var positions = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                { "bard", 30f }, { "a", 0f }, { "m", 10f * 0.3048f }, { "f", 20f * 0.3048f }
            };
            MbbParty party = MbbGoodHopeParty(dump, positions,
                (unit, fact) => fact == despair && unit == "m", 2, id => id == "a" || id == "f");
            AbilityKey hope = party.Abilities[MbbGoodHope];
            ExplicitCastingPlan plan = new ExplicitCastingCompiler().Compile(CastingDocument(
                    GroupCasting("first", "long", "bard", hope.Canonical, hope, new[] { "a" }, null,
                        CastingTargetMode.AnchoredOrigin, "a"),
                    GroupCasting("second", "long", "bard", hope.Canonical, hope, new[] { "m" }, null,
                        CastingTargetMode.AnchoredOrigin, "f")),
                party.Snapshot, party.Options, party.Effects, new CastEnhancementSnapshot[0]);
            ResolvedCasting first = plan.CastingById("first"), second = plan.CastingById("second");
            Expect(first.Readiness == ResolvedCastingReadiness.Ready &&
                !first.PredictedBeneficiaryUnitIds.Contains("m") &&
                second.Readiness == ResolvedCastingReadiness.Ready && second.PredictedBeneficiaryUnitIds.Contains("m"),
                "fixture: the second Good Hope does not rest on the first's removal: first=" + first.Readiness + " [" +
                string.Join(",", first.PredictedBeneficiaryUnitIds) + "] second=" + second.Readiness + " [" +
                string.Join(",", second.PredictedBeneficiaryUnitIds) + "] " + string.Join(",", second.ReadinessReasons));
            ExplicitStepConversion conversion = ContinuationConversion(plan, party);
            CastStep firstStep = conversion.Plan.Steps[0];
            Expect(!firstStep.ExpectedRecipientUnitIds.Contains("m") && !firstStep.TargetUnitIds.Contains("m") &&
                conversion.ReachUnitIds[0].Contains("m"),
                "fixture: the cleared ally is not reached only through the planner's removal reach");
            var runtime = new ContinuationRuntime(id => id != "first");
            ExplicitCastingRunOutcome outcome = RunContinuation(conversion, runtime, mode);
            ExplicitCastingRunEntry withheld = outcome.Entries.Single(entry => entry.CastingId == "second");
            Expect(runtime.Fired.SequenceEqual(new[] { "first" }) && runtime.Spent == 1 &&
                outcome.Entries[0].SettledFailure && !withheld.Processed &&
                withheld.Detail == ExplicitCastingRunCoordinator.WithheldPrefix + "first",
                "the second Good Hope spent a slot on an unconfirmed removal: fired=" +
                string.Join(",", runtime.Fired) + " spent=" + runtime.Spent + " detail=" + withheld.Detail);
        }

        // Review P2: Reduce Person, Mass and Blessing of Luck and Resolve,
        // Mass on the same living ally both test its creature type; neither
        // changes it. An unconfirmed Reduce Person, Mass leaves the Blessing
        // independent: it runs.
        private static void TestContinuationSharedTypeCheck(string mode)
        {
            string blessing = MbbPointGroupSpells[0][1], reduce = MbbPointGroupSpells[5][1];
            var dump = new NativeBlueprintDump(MbbPointGroupSpells[0][1], MbbPointGroupSpells[0][2],
                MbbPointGroupSpells[5][1], MbbPointGroupSpells[5][2]);
            float radius = 15f * 0.3048f;
            var positions = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                { "a", 0f }, { "x", radius * 0.25f }
            };
            MbbParty party = MbbMassParty(dump, new Dictionary<string, int> { { "a", 3 } },
                new Dictionary<string, string[]> { { "a", new[] { reduce, blessing } } }, positions,
                unitHasFact: (unit, fact) => false);
            AbilityKey reduceKey = MbbSpellKey(reduce), blessingKey = MbbSpellKey(blessing);
            ExplicitCastingPlan plan = new ExplicitCastingCompiler().Compile(CastingDocument(
                    GroupCasting("reduce", "long", "a", reduceKey.Canonical, reduceKey, new[] { "x" }, null,
                        CastingTargetMode.AnchoredOrigin, "x"),
                    GroupCasting("blessing", "long", "a", blessingKey.Canonical, blessingKey, new[] { "x" }, null,
                        CastingTargetMode.AnchoredOrigin, "x")),
                party.Snapshot, party.Options, party.Effects, new CastEnhancementSnapshot[0]);
            Expect(plan.Castings.All(casting => casting.Readiness == ResolvedCastingReadiness.Ready),
                "fixture castings not ready: " + string.Join(" ", plan.Castings.Select(casting =>
                    casting.CastingId + "=" + casting.Readiness + ":" + string.Join(",", casting.ReadinessReasons))));
            ExplicitStepConversion conversion = ContinuationConversion(plan, party);
            ExplicitCastingRunCoordinator.StepFootprint reduceFootprint = ExplicitCastingRunCoordinator.Footprint(
                conversion.Plan.Steps[0], conversion.ReachUnitIds[0]);
            ExplicitCastingRunCoordinator.StepFootprint blessingFootprint = ExplicitCastingRunCoordinator.Footprint(
                conversion.Plan.Steps[1], conversion.ReachUnitIds[1]);
            Expect(reduceFootprint != null && blessingFootprint != null &&
                reduceFootprint.Reads.Overlaps(blessingFootprint.Reads),
                "fixture: the two spells no longer share a creature-type check");
            var runtime = new ContinuationRuntime(id => id != "reduce");
            ExplicitCastingRunOutcome outcome = RunContinuation(conversion, runtime, mode);
            Expect(runtime.Fired.SequenceEqual(new[] { "reduce", "blessing" }) && runtime.Spent == 2 &&
                outcome.Entries[0].SettledFailure && outcome.Entries[1].Confirmed && !outcome.Halted,
                "a shared type check withheld an independent spell: fired=" + string.Join(",", runtime.Fired) +
                " " + string.Join(" | ", outcome.Entries.Select(entry => entry.CastingId + "=" + entry.FinalStatus +
                    ":" + entry.Detail)));
        }

        // Review P2: a touch whose carrier and delivery both finished
        // successfully, with no held charge, is a completed command whose
        // effect is unconfirmed - not a timeout. A carrier still running at
        // the frame limit remains one.
        private static void TestContinuationStickySettled()
        {
            var lifecycle = new AnimatedStickyTouchLifecycle(3600, 12);
            AnimatedStickyTouchLifecycleDecision decision = null;
            for (int frame = 0; frame < 12; frame++)
            {
                decision = lifecycle.Observe(StickyLifecycle(true, true, true, true, true, true, false, false));
                Expect(frame == 11 || !decision.Complete, "settled touch finished early at frame " + frame);
            }
            Expect(decision.Complete && decision.Succeeded && !decision.TimedOut &&
                decision.Detail == "sticky-touch-delivery-settled:expected-effects-not-observed",
                "a finished touch delivery was reported as " + decision.Detail + ";timedOut=" + decision.TimedOut);
            var running = new AnimatedStickyTouchLifecycle(12, 12);
            for (int frame = 0; frame < 12; frame++)
                decision = running.Observe(StickyLifecycle(true, true, true, true, false, false, false, false));
            Expect(decision.Complete && decision.TimedOut && !decision.Succeeded,
                "a delivery still in flight at the limit escaped its timeout");
        }

        private static ExplicitStepConversion ContinuationConversion(ExplicitCastingPlan plan, MbbParty party)
        {
            CastingApplyDecision gate = new CastingExecutionGate().Evaluate(plan, CastingApplyMode.ReadyCastsOnly, "long");
            ExplicitStepConversion conversion = ExplicitCastingStepConverter.Convert(plan, gate, party.Options, party.Effects);
            Expect(conversion.Converted && conversion.ReachUnitIds.Count == conversion.Plan.Steps.Count,
                "fixture projection refused: " + conversion.Refusal);
            return conversion;
        }

        private static ExplicitCastingRunOutcome RunContinuation(ExplicitStepConversion conversion,
            ContinuationRuntime runtime, string mode)
        {
            ICastExecutor executor = mode == "instant"
                ? (ICastExecutor)new InstantCastExecutor(runtime, false) : new AnimatedCastExecutor(runtime, false);
            ExplicitCastingRunOutcome outcome = null;
            System.Collections.IEnumerator run = new ExplicitCastingRunCoordinator(executor, int.MaxValue, true)
                .Run(conversion, value => outcome = value);
            int moves = 0;
            while (run.MoveNext())
                if (++moves > 2000) throw new InvalidOperationException("The run did not terminate.");
            Expect(outcome != null, "the run reported no outcome");
            return outcome;
        }

        // Every cast completes natively and spends exactly one use; the
        // effect is confirmed only where the predicate says so.
        private sealed class ContinuationRuntime : IInstantCastRuntimeAdapter, ICastRuntimeAdapter
        {
            private readonly Func<string, bool> _confirmed;
            private readonly Dictionary<string, int> _available = new Dictionary<string, int>(StringComparer.Ordinal);
            internal readonly List<string> Fired = new List<string>();
            internal int Spent;

            internal ContinuationRuntime(Func<string, bool> confirmed) { _confirmed = confirmed; }

            public bool IsInCombat { get { return false; } }
            public CastRuntimeValidation Validate(CastStep step) { return CastRuntimeValidation.Pass(); }

            public InstantCastResult Fire(CastStep step)
            {
                Fired.Add(step.AssignmentId);
                int before;
                if (!_available.TryGetValue(step.Reservation.PoolKey, out before)) before = 3;
                int after = step.Reservation.Unlimited ? before : before - 1;
                _available[step.Reservation.PoolKey] = after;
                if (after < before) Spent++;
                return new InstantCastResult(true, true, _confirmed(step.AssignmentId), after < before, true,
                    "continuation-fixture", null, step.Reservation.Unlimited ? -1 : before,
                    step.Reservation.Unlimited ? -1 : after);
            }

            public bool EffectsObserved(CastStep step) { return _confirmed(step.AssignmentId); }
            public InstantCastCompletion InspectCompletion(CastStep step) { return InstantCastCompletion.Settled("fixture"); }
            public InstantCastCompletion Cleanup(CastStep step) { return InstantCastCompletion.Settled("fixture"); }
            public IAnimatedCastOperation StartAnimated(CastStep step) { return new Operation(Fire(step)); }

            private sealed class Operation : IAnimatedCastOperation, IAvailableCountEvidence
            {
                private readonly InstantCastResult _result;
                internal Operation(InstantCastResult result) { _result = result; }
                public bool IsCompleted { get { return true; } }
                public bool IsStarted { get { return true; } }
                public bool TimedOut { get { return false; } }
                public bool Succeeded { get { return true; } }
                public bool EffectsObserved { get { return _result.EffectsObserved; } }
                public bool ResourceSpent { get { return _result.ResourceSpent; } }
                public string ResourceCountViolation { get { return null; } }
                public bool HasResidualDeliveryState { get { return false; } }
                public string Detail { get { return _result.Detail; } }
                public int? AvailableBefore { get { return _result.AvailableBefore; } }
                public int? AvailableAfter { get { return _result.AvailableAfter; } }
                public void Dispose() { }
            }
        }
    }
}
