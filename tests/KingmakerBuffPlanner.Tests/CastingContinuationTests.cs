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
                Run("cast-continuation-unaffected-overlap-does-not-withhold-" + mode,
                    () => TestContinuationUnaffectedOverlap(mode));
                Run("cast-continuation-multi-point-spend-needs-raw-balance-" + mode,
                    () => TestContinuationMultiPointSpend(mode));
                Run("cast-continuation-linked-prepared-slots-settle-" + mode,
                    () => TestContinuationLinkedPreparedSlots(mode));
                Run("cast-continuation-withheld-cause-names-its-failure-" + mode,
                    () => TestContinuationWithheldCause(mode));
            }
            Run("cast-continuation-single-preparation-evidence", TestContinuationSinglePreparationEvidence);
            Run("cast-continuation-settled-touch-delivery-is-not-a-timeout", TestContinuationStickySettled);
            Run("cast-continuation-touch-delivered-at-the-limit-completes-its-window", TestContinuationStickyAtLimit);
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
        private static ExplicitStepConversion TypeCheckConversion()
        {
            string blessing = MbbPointGroupSpells[0][1], reduce = MbbPointGroupSpells[5][1];
            var dump = new NativeBlueprintDump(MbbPointGroupSpells[0][1], MbbPointGroupSpells[0][2],
                MbbPointGroupSpells[5][1], MbbPointGroupSpells[5][2]);
            float radius = 15f * 0.3048f;
            var positions = new Dictionary<string, float>(StringComparer.Ordinal) { { "a", 0f }, { "x", radius * 0.25f } };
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
            return ContinuationConversion(plan, party);
        }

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
            // Both unbound expressions test the ally's creature type; the
            // per-recipient binding resolves that fixed fact for the ally.
            Func<int, CastingDependencyFootprint> unbound = index => CastingDependencyFootprint.Compute(
                conversion.Plan.Steps[index].Provider.CasterUnitId, conversion.ReachUnitIds[index],
                unit => conversion.Plan.Steps[index].ExpectedEffects);
            Expect(unbound(0) != null && unbound(1) != null && unbound(0).Reads.Intersect(unbound(1).Reads).Any() &&
                conversion.Footprints[0] != null && conversion.Footprints[1] != null,
                "fixture: the two spells no longer share a creature-type check");
            var runtime = new ContinuationRuntime(id => id != "reduce");
            ExplicitCastingRunOutcome outcome = RunContinuation(conversion, runtime, mode);
            Expect(runtime.Fired.SequenceEqual(new[] { "reduce", "blessing" }) && runtime.Spent == 2 &&
                outcome.Entries[0].SettledFailure && outcome.Entries[1].Confirmed && !outcome.Halted,
                "a shared type check withheld an independent spell: fired=" + string.Join(",", runtime.Fired) +
                " " + string.Join(" | ", outcome.Entries.Select(entry => entry.CastingId + "=" + entry.FinalStatus +
                    ":" + entry.Detail)));
        }

        // Second review P2: two Blessing of Luck and Resolve, Mass casts, each
        // centred on a different living ally. Their bursts overlap only on an
        // undead ally (Jaethal); the caster lacks Undead Arcana, so neither
        // cast can change anything on her. After the first goes unconfirmed,
        // the second is independent and runs.
        private static void TestContinuationUnaffectedOverlap(string mode)
        {
            string blessing = MbbPointGroupSpells[0][1];
            const string undead = "734a29b693e9ec346ba2951b27987e33";
            // The undead type is a referenced fixture blueprint (its native
            // type is recorded), so the fixture reads it as a fixed fact.
            var dump = new NativeBlueprintDump(blessing, MbbPointGroupSpells[0][2]);
            var positions = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                { "a", 30f }, { "l", 0f }, { "j", 8f }, { "r", 16f }
            };
            MbbParty party = MbbMassParty(dump, new Dictionary<string, int> { { "a", 3 } },
                new Dictionary<string, string[]> { { "a", new[] { blessing } } }, positions,
                unitHasFact: (unit, fact) => unit == "j" && fact == undead);
            AbilityKey key = MbbSpellKey(blessing);
            ExplicitCastingPlan plan = new ExplicitCastingCompiler().Compile(CastingDocument(
                    GroupCasting("left", "long", "a", key.Canonical, key, new[] { "l" }, null,
                        CastingTargetMode.AnchoredOrigin, "l"),
                    GroupCasting("right", "long", "a", key.Canonical, key, new[] { "r" }, null,
                        CastingTargetMode.AnchoredOrigin, "r")),
                party.Snapshot, party.Options, party.Effects, new CastEnhancementSnapshot[0]);
            ResolvedCasting left = plan.CastingById("left"), right = plan.CastingById("right");
            Expect(left.Readiness == ResolvedCastingReadiness.Ready && right.Readiness == ResolvedCastingReadiness.Ready &&
                left.PredictedBeneficiaryUnitIds.SequenceEqual(new[] { "l" }) &&
                right.PredictedBeneficiaryUnitIds.SequenceEqual(new[] { "r" }),
                "fixture: left=" + left.Readiness + " [" + string.Join(",", left.PredictedBeneficiaryUnitIds) + "] right=" +
                right.Readiness + " [" + string.Join(",", right.PredictedBeneficiaryUnitIds) + "]");
            ExplicitStepConversion conversion = ContinuationConversion(plan, party);
            Expect(conversion.ReachUnitIds[0].Contains("j") && conversion.ReachUnitIds[1].Contains("j") &&
                !conversion.ReachUnitIds[0].Contains("r") && !conversion.ReachUnitIds[1].Contains("l"),
                "fixture: the bursts do not overlap only on the undead ally: " +
                string.Join(",", conversion.ReachUnitIds[0]) + " / " + string.Join(",", conversion.ReachUnitIds[1]));
            Expect(conversion.Footprints[0] != null && conversion.Footprints[1] != null &&
                !conversion.Footprints[0].Changes.Concat(conversion.Footprints[1].Changes)
                    .Any(pair => pair.StartsWith("j\u001f", StringComparison.Ordinal)),
                "an undead ally neither cast can affect was given a change");
            var runtime = new ContinuationRuntime(id => id != "left");
            ExplicitCastingRunOutcome outcome = RunContinuation(conversion, runtime, mode);
            Expect(runtime.Fired.SequenceEqual(new[] { "left", "right" }) && runtime.Spent == 2 &&
                outcome.Entries[0].SettledFailure && outcome.Entries[1].Confirmed,
                "an unaffected ally in both bursts withheld the second Blessing: fired=" + string.Join(",", runtime.Fired) +
                " " + string.Join(" | ", outcome.Entries.Select(entry => entry.CastingId + "=" + entry.Detail)));
        }

        // Second review P2: an ability costing two points of its resource.
        // From 5 points, a correct cast leaves 3 and an extra point spent
        // leaves 2; both read 2 -> 1 available casts. Only the raw balance
        // fallen by exactly the reserved cost settles the casting.
        private static void TestContinuationMultiPointSpend(string mode)
        {
            ResourceReservation twoPoints = new ResourceReservation("unit|resource|fixture", 2, new string[0], false);
            Expect(AvailableCountJudgement.SingleCastSpend(twoPoints, 2, 1, 5, 3) &&
                !AvailableCountJudgement.SingleCastSpend(twoPoints, 2, 1, 5, 2) &&
                !AvailableCountJudgement.SingleCastSpend(twoPoints, 2, 1),
                "a multi-point spend was judged by its cast count alone");
            string blessing = MbbPointGroupSpells[0][1];
            var dump = new NativeBlueprintDump(blessing, MbbPointGroupSpells[0][2]);
            var positions = new Dictionary<string, float>(StringComparer.Ordinal) { { "a", 0f }, { "x", 1f } };
            MbbParty party = MbbMassParty(dump, new Dictionary<string, int> { { "a", 3 } },
                new Dictionary<string, string[]> { { "a", new[] { blessing } } }, positions);
            AbilityKey key = MbbSpellKey(blessing);
            ExplicitCastingPlan plan = new ExplicitCastingCompiler().Compile(CastingDocument(
                    GroupCasting("blessing", "long", "a", key.Canonical, key, new[] { "x" }, null,
                        CastingTargetMode.AnchoredOrigin, "x")),
                party.Snapshot, party.Options, party.Effects, new CastEnhancementSnapshot[0]);
            CastStep step = ContinuationConversion(plan, party).Plan.Steps[0].WithReservation(twoPoints);
            foreach (int rawAfter in new[] { 3, 2 })
            {
                var runtime = new ContinuationRuntime(id => false) { RawBefore = 5, RawAfter = rawAfter };
                var single = new CastPlan(new[] { step }, new TargetPlanOutcome[0], new[] { "multi-point" });
                var report = new ExecutionReport(single);
                ICastExecutor executor = mode == "instant"
                    ? (ICastExecutor)new InstantCastExecutor(runtime, false) : new AnimatedCastExecutor(runtime, false);
                System.Collections.IEnumerator run = executor.Execute(single, report);
                int moves = 0;
                while (run.MoveNext())
                    if (++moves > 200) throw new InvalidOperationException("The cast did not terminate.");
                bool settled = report.Records.Any(CastSettlement.IsSettledUnconfirmed);
                Expect(settled == (rawAfter == 3),
                    "raw balance 5 -> " + rawAfter + " for a two-point cost was " + (settled ? "" : "not ") + "settled");
            }
        }

        // Third review P2: a specialist's opposition-school preparation takes a
        // main slot and its linked slot. Exactly that pair consumed is one
        // preparation; a partial, extra, foreign or restored slot is not.
        private static void TestContinuationSinglePreparationEvidence()
        {
            Func<string, bool, bool, bool, string[], PreparedSlotCandidate> slot = (id, available, main, matches, links) =>
                new PreparedSlotCandidate(id, available, main, matches, "preparation-0", links);
            var before = new List<PreparedSlotCandidate>
            {
                slot("1-0-0", true, true, true, new[] { "1-0-1" }),
                slot("1-0-1", true, false, true, new[] { "1-0-0" }),
                slot("1-0-2", true, true, true, new string[0]),
                slot("1-0-3", false, true, true, new string[0])
            };
            Func<bool[], IList<KeyValuePair<string, bool>>> after = states => before.Select((value, index) =>
                new KeyValuePair<string, bool>(value.SlotId, states[index])).ToList();
            Expect(PreparedSpendEvidence.SinglePreparationSpent(before, after(new[] { false, false, true, false }), 2),
                "the exact linked pair was not one preparation");
            Expect(!PreparedSpendEvidence.SinglePreparationSpent(before, after(new[] { false, true, true, false }), 2) &&
                !PreparedSpendEvidence.SinglePreparationSpent(before, after(new[] { false, false, false, false }), 2) &&
                !PreparedSpendEvidence.SinglePreparationSpent(before, after(new[] { false, false, true, true }), 2) &&
                !PreparedSpendEvidence.SinglePreparationSpent(before, after(new[] { true, true, false, false }), 2) &&
                !PreparedSpendEvidence.SinglePreparationSpent(before,
                    after(new[] { false, false, true, false }).Take(3).ToList(), 2) &&
                !PreparedSpendEvidence.SinglePreparationSpent(before, null, 2) &&
                !PreparedSpendEvidence.SinglePreparationSpent(before, after(new[] { false, false, true, false }), 3),
                "a partial, extra, restored, mismatched or unread slot change passed as one preparation");
            var foreign = new List<PreparedSlotCandidate>(before);
            foreign[0] = slot("1-0-0", true, true, false, new[] { "1-0-1" });
            Expect(!PreparedSpendEvidence.SinglePreparationSpent(foreign, after(new[] { false, false, true, false }), 2),
                "another spell's linked preparation passed as this cast's");
            // Fourth review P2: a cast count cannot see another spell's slot,
            // so a prepared reservation needs the slot proof even for one slot;
            // only a slotless one-unit cost rests on the count.
            var oneSlot = new ResourceReservation("pool", 1, new[] { "1-0-2" });
            var slotless = new ResourceReservation("pool", 1, new string[0]);
            Expect(AvailableCountJudgement.SingleCastSpend(oneSlot, 3, 2, singlePreparationSpent: true) &&
                !AvailableCountJudgement.SingleCastSpend(oneSlot, 3, 2, singlePreparationSpent: false) &&
                !AvailableCountJudgement.SingleCastSpend(oneSlot, 3, 2) &&
                !AvailableCountJudgement.SingleCastSpend(oneSlot, 3, 1, singlePreparationSpent: true) &&
                AvailableCountJudgement.SingleCastSpend(slotless, 3, 2),
                "a one-slot prepared spend was judged without its slot evidence");
        }

        // Third review P2: a recast from an opposition-school preparation
        // consumed exactly its two linked slots and kept the existing buff;
        // the unrelated, funded buff next in the routine still runs. Without
        // slot evidence, or with a partial or extra spend, the run stops.
        private static void TestContinuationLinkedPreparedSlots(string mode)
        {
            ExplicitStepConversion pair = TypeCheckConversion();
            CastStep linked = pair.Plan.Steps[0].WithReservation(new ResourceReservation(
                pair.Plan.Steps[0].Reservation.PoolKey, 2, new[] { "1-0-0", "1-0-1" }, false));
            var steps = new[] { linked, pair.Plan.Steps[1] };
            ExplicitStepConversion conversion = ExplicitStepConversion.Success(
                new CastPlan(steps, new TargetPlanOutcome[0], new[] { "linked-prepared" }),
                pair.CastingIds.ToList(), ExplicitProjectionScope.Standard, "linked-prepared", "linked-prepared",
                pair.ReachUnitIds.ToList(), pair.Footprints.ToList());
            foreach (bool? exact in new bool?[] { true, false, null })
            {
                var runtime = new ContinuationRuntime(id => id != "reduce") { PreparedExact = exact };
                ExplicitCastingRunOutcome outcome = RunContinuation(conversion, runtime, mode);
                bool continued = exact == true;
                Expect(runtime.Fired.SequenceEqual(continued ? new[] { "reduce", "blessing" } : new[] { "reduce" }) &&
                    outcome.Entries[0].SettledFailure == continued && outcome.Halted == !continued,
                    "linked-slot evidence " + (exact.HasValue ? exact.Value.ToString() : "unread") + ": fired=" +
                    string.Join(",", runtime.Fired) + " halted=" + outcome.Halted);
            }
        }

        // Third review (diagnostic): casts 1 and 3 fail independently and cast
        // 4 depends only on cast 3. Cast 4 is withheld, naming cast 3.
        private static void TestContinuationWithheldCause(string mode)
        {
            string blessing = MbbPointGroupSpells[0][1];
            var dump = new NativeBlueprintDump(blessing, MbbPointGroupSpells[0][2]);
            var positions = new Dictionary<string, float>(StringComparer.Ordinal)
            {
                { "a", 60f }, { "p", 0f }, { "q", 20f }, { "r", 40f }
            };
            MbbParty party = MbbMassParty(dump, new Dictionary<string, int> { { "a", 4 } },
                new Dictionary<string, string[]> { { "a", new[] { blessing } } }, positions);
            AbilityKey key = MbbSpellKey(blessing);
            Func<string, string, PlannedCasting> cast = (id, ally) => GroupCasting(id, "long", "a", key.Canonical, key,
                new[] { ally }, null, CastingTargetMode.AnchoredOrigin, ally);
            ExplicitCastingPlan plan = new ExplicitCastingCompiler().Compile(CastingDocument(
                    cast("cast-1", "p"), cast("cast-2", "q"), cast("cast-3", "r"), cast("cast-4", "r")),
                party.Snapshot, party.Options, party.Effects, new CastEnhancementSnapshot[0]);
            Expect(plan.Castings.All(casting => casting.Readiness == ResolvedCastingReadiness.Ready),
                "fixture castings not ready: " + string.Join(" ", plan.Castings.Select(casting =>
                    casting.CastingId + "=" + casting.Readiness + ":" + string.Join(",", casting.ReadinessReasons))));
            ExplicitStepConversion conversion = ContinuationConversion(plan, party);
            var runtime = new ContinuationRuntime(id => id == "cast-2");
            ExplicitCastingRunOutcome outcome = RunContinuation(conversion, runtime, mode);
            Expect(runtime.Fired.SequenceEqual(new[] { "cast-1", "cast-2", "cast-3" }) &&
                outcome.Entries[0].SettledFailure && outcome.Entries[1].Confirmed && outcome.Entries[2].SettledFailure &&
                outcome.Entries[3].Detail == ExplicitCastingRunCoordinator.WithheldPrefix + "cast-3",
                "withheld cause: fired=" + string.Join(",", runtime.Fired) + " " +
                string.Join(" | ", outcome.Entries.Select(entry => entry.CastingId + "=" + entry.Detail)));
        }

        // Second review P3: delivery finished on the poll before the frame
        // limit, with no held charge. The observation window still runs in
        // full and ends settled, not timed out.
        private static void TestContinuationStickyAtLimit()
        {
            var lifecycle = new AnimatedStickyTouchLifecycle(20, 12);
            AnimatedStickyTouchLifecycleDecision decision = null;
            for (int poll = 1; poll <= 18; poll++)
                decision = lifecycle.Observe(StickyLifecycle(true, true, true, true, false, false, false, false));
            Expect(!decision.Complete, "a running delivery finished early");
            int polls = 18;
            do
            {
                decision = lifecycle.Observe(StickyLifecycle(true, true, true, true, true, true, false, false));
                polls++;
                Expect(!decision.TimedOut, "a delivery finished at poll 19 timed out at poll " + polls);
            }
            while (!decision.Complete && polls < 60);
            Expect(decision.Complete && decision.Succeeded && polls == 30 &&
                decision.Detail == "sticky-touch-delivery-settled:expected-effects-not-observed",
                "the observation window after a late delivery ended at poll " + polls + ": " + decision.Detail);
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
            // The raw ability-resource balance this fixture reports (null: none).
            internal int? RawBefore;
            internal int? RawAfter;
            // Whether exactly one valid preparation was consumed (null: unread).
            internal bool? PreparedExact;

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
                    step.Reservation.Unlimited ? -1 : after, RawBefore, RawAfter, PreparedExact);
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
                public int? ResourceBefore { get { return _result.ResourceBefore; } }
                public int? ResourceAfter { get { return _result.ResourceAfter; } }
                public bool? SinglePreparationSpent { get { return _result.SinglePreparationSpent; } }
                public void Dispose() { }
            }
        }
    }
}
