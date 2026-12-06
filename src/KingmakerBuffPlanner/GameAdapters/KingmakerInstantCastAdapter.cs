using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules.Abilities;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using KingmakerBuffPlanner.Compatibility;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Execution;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.GameAdapters
{
    internal sealed class KingmakerInstantCastAdapter : IInstantCastRuntimeAdapter,
        ICastEnhancementRuntimeAdapter, ICastEffectEvidence
    {
        private readonly Dictionary<CastStep, StickyTouchTransaction> _transactions =
            new Dictionary<CastStep, StickyTouchTransaction>();
        private readonly Dictionary<CastStep, BrownFurDirectCastLease>
            _providerTransactions =
                new Dictionary<CastStep, BrownFurDirectCastLease>();
        // Final review A3: each fired step's read of its recipients' expected
        // effects, taken before submission.
        private readonly Dictionary<CastStep, EffectBaseline> _baselines =
            new Dictionary<CastStep, EffectBaseline>();

        private readonly Action<string> _diagnostic;

        internal KingmakerInstantCastAdapter(Action<string> diagnostic = null)
        {
            _diagnostic = diagnostic;
        }

        private void TraceProvider(CastStep step, string phase, string detail = "")
        {
            if (_diagnostic == null) return;
            try
            {
                _diagnostic("[KBP-PROVIDER-DIRECT] phase=" + phase +
                    ";utc=" + DateTime.UtcNow.ToString("O") +
                    ";source=" + step.SourceId + ";provider=" + step.Provider.Canonical +
                    ";targets=" + string.Join(",", step.TargetUnitIds.ToArray()) +
                    ";detail=" + detail);
            }
            catch (Exception) { /* Diagnostics must not change source or provider spending. */ }
        }

        public bool IsInCombat
        {
            get { return Game.Instance != null && Game.Instance.Player != null && Game.Instance.Player.IsInCombat; }
        }

        public CastRuntimeValidation Validate(CastStep step)
        {
            CastRuntimeValidation common = new KingmakerAnimatedCastAdapter()
                .ValidateSource(step, false);
            if (!common.Valid) return common;
            KingmakerAnimatedCastAdapter.ResolvedCast resolved;
            string reason;
            if (!KingmakerAnimatedCastAdapter.TryResolve(
                    step, out resolved, out reason))
                return CastRuntimeValidation.Fail(reason);
            if (step.ExecutionStrategy ==
                CastExecutionStrategy.StickyTouchDeliveryRuleCast)
            {
                StickyTouchCastResolution sticky;
                if (!KingmakerStickyTouchCastAdapter.TryCreateDelivery(
                        resolved.Ability, out sticky, out reason))
                    return CastRuntimeValidation.Fail(
                        "sticky-delivery-resolution:" + reason);
                if (!KingmakerAnimatedCastAdapter.CanTarget(
                        sticky.ExecutionAbility, resolved.Target))
                    return CastRuntimeValidation.Fail(
                        "sticky-delivery-target-invalid");
                string autoHit = KingmakerStickyTouchCastAdapter.AutoHitRefusal(
                    resolved.Caster, resolved.Target == null ? null : resolved.Target.Unit);
                if (autoHit != null)
                    return CastRuntimeValidation.Fail("sticky-delivery-not-auto-hit:" + autoHit);
                if (KingmakerStickyTouchCastAdapter.HasHeldTouch(
                        resolved.Caster, null))
                    return CastRuntimeValidation.Fail(
                        "sticky-touch-held-charge-already-active");
                if (KingmakerStickyTouchCastAdapter.FindDeliveryCommand(
                        resolved.Caster, sticky.DeliveryBlueprint,
                        null) != null)
                    return CastRuntimeValidation.Fail(
                        "sticky-delivery-command-already-active");
                return CastRuntimeValidation.Pass();
            }
            if (step.ExecutionStrategy ==
                CastExecutionStrategy.ProviderDirectRuleCast)
            {
                if (resolved.Ability.Blueprint != null &&
                    resolved.Ability.Blueprint.StickyTouch != null)
                    return CastRuntimeValidation.Fail(
                        "provider-direct-sticky-touch-unsupported");
                if (!KingmakerAnimatedCastAdapter.CanTarget(
                        resolved.Ability, resolved.Target))
                    return CastRuntimeValidation.Fail(
                        "provider-direct-target-invalid");
                BrownFurDirectCastStatusSnapshot status;
                if (!BrownFurDirectCastCompatibility.TryValidate(
                        resolved.Ability, resolved.Target, out status,
                        out reason))
                    return CastRuntimeValidation.Fail(
                        "provider-direct-preflight-contract:" + reason);
                if (status == null || !status.Accepted)
                    return CastRuntimeValidation.Fail(
                        "provider-direct-preflight-rejected:" +
                        (status == null ? "status-null" :
                            status.Describe()));
                return CastRuntimeValidation.Pass();
            }
            if (resolved.Ability.Blueprint != null &&
                resolved.Ability.Blueprint.StickyTouch != null)
                return CastRuntimeValidation.Fail(
                    "sticky-touch-provider-not-classified-for-direct-delivery");
            return KingmakerAnimatedCastAdapter.CanTarget(
                resolved.Ability, resolved.Target)
                ? CastRuntimeValidation.Pass()
                : CastRuntimeValidation.Fail("target-invalid");
        }

        public CastEnhancementPreparation PrepareEnhancements(CastStep step)
        {
            return new KingmakerCastEnhancementAdapter().Prepare(step);
        }

        public InstantCastResult Fire(CastStep step)
        {
            if (step.ExecutionStrategy == CastExecutionStrategy.ProviderDirectRuleCast)
                TraceProvider(step, "Fire-enter");
            CastRuntimeValidation finalValidation = Validate(step);
            if (!finalValidation.Valid)
                return new InstantCastResult(false, false, false, false, false,
                    "final-validation:" + finalValidation.Reason);
            KingmakerAnimatedCastAdapter.ResolvedCast resolved;
            string reason;
            if (!KingmakerAnimatedCastAdapter.TryResolve(step, out resolved, out reason))
                return new InstantCastResult(false, false, false, false, false,
                    "final-resolution:" + reason);
            finalValidation = KingmakerAnimatedCastAdapter.ValidateResolvedSource(step, resolved, false);
            if (!finalValidation.Valid)
                return new InstantCastResult(false, false, false, false, false,
                    "final-source-validation:" + finalValidation.Reason);
            // Final review A3: each expected recipient's instances of the
            // expected effects, read before anything is submitted; without
            // that read no confirmation is possible, so nothing is cast.
            string baselineFailure;
            EffectBaseline baseline = KingmakerEffectInstanceReader.ReadBaseline(step, out baselineFailure);
            if (baseline == null)
                return new InstantCastResult(false, false, false, false, false,
                    "effect-baseline-unreadable:" + baselineFailure);
            _baselines[step] = baseline;
            AbilityData sourceAbility = resolved.Ability;
            AbilityData executionAbility = sourceAbility;
            StickyTouchCastResolution stickyResolution = null;
            StickyTouchTransaction transaction = null;
            BrownFurDirectCastLease providerTransaction = null;
            BrownFurDirectCastStatusSnapshot providerStatus = null;
            bool providerDirect = step.ExecutionStrategy ==
                CastExecutionStrategy.ProviderDirectRuleCast;
            if (step.ExecutionStrategy ==
                CastExecutionStrategy.StickyTouchDeliveryRuleCast)
            {
                if (!KingmakerStickyTouchCastAdapter.TryCreateDelivery(
                        sourceAbility, out stickyResolution, out reason))
                    return new InstantCastResult(false, false, false, false,
                        false, "sticky-delivery-resolution:" + reason);
                executionAbility = stickyResolution.ExecutionAbility;
                transaction = new StickyTouchTransaction(
                    resolved.Caster, resolved.Target, stickyResolution);
            }
            else if (sourceAbility.Blueprint != null &&
                sourceAbility.Blueprint.StickyTouch != null)
                return new InstantCastResult(false, false, false, false,
                    false, "sticky-touch-provider-was-not-classified-for-direct-delivery");

            if (providerDirect)
            {
                if (_providerTransactions.ContainsKey(step))
                    return new InstantCastResult(false, false, false, false,
                        false, "provider-direct-step-already-active");
                TraceProvider(step, "Begin-enter");
                if (!BrownFurDirectCastCompatibility.TryBegin(sourceAbility,
                        resolved.Target, out providerTransaction,
                        out providerStatus, out reason))
                    return new InstantCastResult(false, false, false, false,
                        false, "provider-direct-reservation-contract:" +
                        reason);
                if (providerStatus == null || !providerStatus.Accepted)
                {
                    string rejected = providerStatus == null ? "status-null" :
                        providerStatus.Describe();
                    try
                    {
                        if (providerTransaction != null)
                            providerTransaction.Dispose();
                    }
                    catch (Exception exception)
                    {
                        rejected += ";rejected-handle-cleanup-exception:" +
                            exception.GetType().FullName;
                    }
                    return new InstantCastResult(false, false, false, false,
                        false, "provider-direct-reservation-rejected:" +
                        rejected);
                }
                _providerTransactions.Add(step, providerTransaction);
                TraceProvider(step, "Begin-accepted", providerStatus.Describe());
            }

            int? availableBefore = KingmakerAnimatedCastAdapter.SafeAvailableCount(
                sourceAbility);
            int? resourceBefore = KingmakerFactResources.RawResourceAmount(sourceAbility);
            string countRefusal = AvailableCountJudgement.BeforeSubmission(step.Reservation, availableBefore);
            if (countRefusal != null)
            {
                // A provider Begin lease may already exist. The executor's
                // exception path invokes lifecycle cleanup before restoring
                // enhancement state; no rule has been submitted.
                if (providerDirect) throw new InvalidOperationException(countRefusal);
                return new InstantCastResult(false, false, false, false, false, countRefusal);
            }
            IList<KeyValuePair<string, bool>> preparedBefore =
                KingmakerAnimatedCastAdapter.ReadPreparedAvailability(resolved.Caster, step.Provider);
            List<PreparedSlotCandidate> preparedCandidates =
                KingmakerAnimatedCastAdapter.ReadPreparedCandidates(resolved.Caster, step.Provider);
            RuleCastSpell rule = null;
            try
            {
                if (providerDirect) TraceProvider(step, "RuleCastSpell-enter");
                if (!KingmakerOwnerPetCast.TrySubmit(step, sourceAbility, resolved.Caster, resolved.Target,
                        () => rule = Rulebook.Trigger(new RuleCastSpell(executionAbility, resolved.Target)), out reason))
                    return new InstantCastResult(false, false, false, false, false, reason);
            }
            catch (Exception exception)
            {
                if (providerDirect) throw;
                return new InstantCastResult(false, false, false, false,
                    false, "rule-cast-exception:" +
                    exception.GetType().FullName + ":" + exception.Message);
            }
            if (transaction != null) _transactions[step] = transaction;
            Exception providerCompletionFailure = null;
            if (providerDirect)
            {
                try
                {
                    providerStatus = providerTransaction.CompleteRule(rule);
                    TraceProvider(step, "CompleteRule-returned", providerStatus.Describe());
                }
                catch (Exception exception)
                {
                    providerCompletionFailure = exception;
                    try { providerStatus = providerTransaction.Inspect(); }
                    catch (Exception) { }
                }
            }
            bool providerCommitted = !providerDirect ||
                (providerStatus != null && providerStatus.Accepted &&
                    providerStatus.Committed);
            bool spendInvoked = false;
            Exception spendFailure = null;
            if (providerCommitted &&
                RuleCastSpendPolicy.ShouldInvokeSpend(true, rule.IsUMDFailed))
            {
                spendInvoked = true;
                try { sourceAbility.Spend(); }
                catch (Exception exception) { spendFailure = exception; }
            }
            int? availableAfter = KingmakerAnimatedCastAdapter.SafeAvailableCount(
                sourceAbility);
            int? resourceAfter = KingmakerFactResources.RawResourceAmount(sourceAbility);
            bool? singlePreparationSpent = KingmakerAnimatedCastAdapter.SinglePreparationSpent(
                preparedCandidates, resolved.Caster, step);
            // Which slot the game's own spend consumed: it is not bound to
            // the resolved slot (Spellbook.SpendInternal takes the last equal one).
            string preparedSpend = PreparedSpendEvidence.Describe(preparedBefore,
                KingmakerAnimatedCastAdapter.ReadPreparedAvailability(resolved.Caster, step.Provider));
            bool spent = AvailableCountJudgement.Spent(availableBefore, availableAfter);
            // Review A7: a free casting must read unlimited and unchanged; a
            // finite one must read both of its counts (re-review).
            string countViolation = AvailableCountJudgement.Violation(step.Reservation, availableBefore, availableAfter);
            bool providerSucceeded = !providerDirect ||
                (providerStatus != null && providerStatus.Accepted &&
                    providerStatus.Committed &&
                    string.IsNullOrWhiteSpace(providerStatus.Failure) &&
                    providerCompletionFailure == null);
            bool observed = rule.Success && providerSucceeded &&
                EffectsObserved(step);
            string carrierGuid = sourceAbility.Blueprint == null
                ? string.Empty : sourceAbility.Blueprint.AssetGuid;
            string deliveryGuid = stickyResolution == null
                ? string.Empty : stickyResolution.DeliveryBlueprint.AssetGuid;
            return new InstantCastResult(true,
                rule.Success && spendFailure == null && providerSucceeded,
                observed, spent,
                spendInvoked,
                "rule-success:" + rule.Success + ";umd-failed:" + rule.IsUMDFailed +
                ";spell-failed:" + rule.IsSpellFailed + ";spend-invoked:" + spendInvoked +
                ";spend-failure:" + (spendFailure == null
                    ? "none" : spendFailure.GetType().FullName + ":" +
                        spendFailure.Message) +
                ";provider-direct:" + providerDirect +
                ";provider-status:" + (providerStatus == null ? "none" :
                    providerStatus.Describe()) +
                ";provider-completion-failure:" +
                    (providerCompletionFailure == null ? "none" :
                        providerCompletionFailure.GetType().FullName + ":" +
                        providerCompletionFailure.Message) +
                ";spend-owner:source-ability-data" +
                ";available-before:" + AvailableCountJudgement.Format(availableBefore) +
                ";available-after:" + AvailableCountJudgement.Format(availableAfter) +
                ";strategy:" + step.ExecutionStrategy +
                ";strategy-reason:" + step.ExecutionStrategyReason +
                ";carrier-guid:" + carrierGuid +
                ";delivery-guid:" + deliveryGuid +
                ";resolution:" + (resolved.Resolution ?? "unrecorded") +
                ";source-ability-data:" +
                KingmakerStickyTouchCastAdapter.Identity(sourceAbility) +
                ";reservation-pool:" + step.Reservation.PoolKey +
                ";reservation-unlimited:" + step.Reservation.Unlimited +
                ";reservation-native-units:" + step.Reservation.Units +
                ";reservation-tokens:" + string.Join(",", step.Reservation.TokenIds.ToArray()) +
                ";earlier-confirmed-tokens:" + string.Join(",", step.Reservation.EarlierConfirmedTokenIds.ToArray()) +
                ";" + preparedSpend +
                ";" + KingmakerFactResources.Describe(sourceAbility) +
                ";execution-ability-data:" +
                KingmakerStickyTouchCastAdapter.Identity(executionAbility) +
                ";rule-cast-submitted:true;expected-effects:" +
                KingmakerAnimatedCastAdapter.ExpectedEffectIds(step.ExpectedEffects) + ";targets:" +
                string.Join(",", step.ExpectedRecipientUnitIds.ToArray()) +
                ";carrier-command-created:false;delivery-command-created:false" +
                // Read in the frame of submission: the rule's buff lands on
                // a later tick, so false here is normal; the executor's own
                // later confirmation decides EffectConfirmed.
                ";effects-observed-at-submit:" + observed, countViolation,
                availableBefore, availableAfter, resourceBefore, resourceAfter, singlePreparationSpent);
        }

        // Final review A3: only an instance this attempt put there - new, or
        // refreshed to a later end, and not suppressed - confirms, judged
        // against the read taken before submission; presence alone never
        // does, and an empty recipient set confirms nothing (A2).
        public bool EffectsObserved(CastStep step)
        {
            EffectBaseline baseline;
            if (step == null || !_baselines.TryGetValue(step, out baseline)) return false;
            return KingmakerEffectInstanceReader.AppliedByThisAttempt(step, baseline);
        }

        public string DescribeEffectEvidence(CastStep step)
        {
            EffectBaseline baseline;
            _baselines.TryGetValue(step, out baseline);
            return KingmakerEffectInstanceReader.Describe(step, baseline);
        }

        public InstantCastCompletion InspectCompletion(CastStep step)
        {
            BrownFurDirectCastLease providerTransaction;
            if (_providerTransactions.TryGetValue(step,
                    out providerTransaction))
            {
                try
                {
                    return CompleteProviderTransaction(step,
                        providerTransaction, providerTransaction.Inspect(),
                        "inspect");
                }
                catch (Exception exception)
                {
                    return InstantCastCompletion.Pending(
                        "provider-direct-inspect-exception:" +
                        exception.GetType().FullName + ":" +
                        exception.Message);
                }
            }
            StickyTouchTransaction transaction;
            if (!_transactions.TryGetValue(step, out transaction))
                return InstantCastCompletion.Settled(
                    "ordinary-rule-cast-settled");
            bool heldTouch = KingmakerStickyTouchCastAdapter.HasHeldTouch(
                transaction.Caster,
                transaction.Resolution.DeliveryBlueprint);
            UnitUseAbility deliveryCommand =
                KingmakerStickyTouchCastAdapter.FindDeliveryCommand(
                    transaction.Caster,
                    transaction.Resolution.DeliveryBlueprint,
                    transaction.Target);
            bool residual = heldTouch || deliveryCommand != null;
            string detail = "held-touch:" + heldTouch +
                ";delivery-command-present:" + (deliveryCommand != null) +
                ";carrier-guid:" +
                transaction.Resolution.CarrierBlueprint.AssetGuid +
                ";delivery-guid:" +
                transaction.Resolution.DeliveryBlueprint.AssetGuid;
            if (residual) return InstantCastCompletion.Pending(detail);
            _transactions.Remove(step);
            return InstantCastCompletion.Settled(detail);
        }

        public InstantCastCompletion Cleanup(CastStep step)
        {
            BrownFurDirectCastLease providerTransaction;
            if (_providerTransactions.TryGetValue(step,
                    out providerTransaction))
            {
                try
                {
                    return CompleteProviderTransaction(step,
                        providerTransaction, providerTransaction.Cleanup(),
                        "cleanup");
                }
                catch (Exception exception)
                {
                    return InstantCastCompletion.Pending(
                        "provider-direct-cleanup-exception:" +
                        exception.GetType().FullName + ":" +
                        exception.Message);
                }
            }
            StickyTouchTransaction transaction;
            if (!_transactions.TryGetValue(step, out transaction))
                return InstantCastCompletion.Settled(
                    "ordinary-rule-cast-no-cleanup-required");
            UnitUseAbility deliveryCommand =
                KingmakerStickyTouchCastAdapter.FindDeliveryCommand(
                    transaction.Caster,
                    transaction.Resolution.DeliveryBlueprint,
                    transaction.Target);
            bool interrupted = false;
            if (deliveryCommand != null && !deliveryCommand.IsFinished)
            {
                try
                {
                    deliveryCommand.Interrupt(true);
                    interrupted = true;
                }
                catch (Exception) { }
            }
            bool heldRemoved = KingmakerStickyTouchCastAdapter.RemoveHeldTouch(
                transaction.Caster,
                transaction.Resolution.DeliveryBlueprint);
            bool residual = KingmakerStickyTouchCastAdapter.HasHeldTouch(
                    transaction.Caster,
                    transaction.Resolution.DeliveryBlueprint) ||
                KingmakerStickyTouchCastAdapter.FindDeliveryCommand(
                    transaction.Caster,
                    transaction.Resolution.DeliveryBlueprint,
                    transaction.Target) != null;
            if (!residual) _transactions.Remove(step);
            string detail = "sticky-delivery-cleanup;command-interrupted:" +
                interrupted + ";held-touch-removed:" + heldRemoved +
                ";residual-delivery-state:" + residual;
            return residual ? InstantCastCompletion.Pending(detail) :
                InstantCastCompletion.Settled(detail);
        }

        private InstantCastCompletion CompleteProviderTransaction(
            CastStep step, BrownFurDirectCastLease transaction,
            BrownFurDirectCastStatusSnapshot status, string operation)
        {
            if (status == null)
                return InstantCastCompletion.Pending(
                    "provider-direct-" + operation + "-status-null");
            string detail = "provider-direct-" + operation + ";" +
                status.Describe();
            if (!status.Complete)
                return InstantCastCompletion.Pending(detail);
            try { transaction.Dispose(); }
            catch (Exception exception)
            {
                return InstantCastCompletion.Pending(detail +
                    ";provider-direct-dispose-exception:" +
                    exception.GetType().FullName + ":" +
                    exception.Message);
            }
            _providerTransactions.Remove(step);
            return string.IsNullOrWhiteSpace(status.Failure)
                ? InstantCastCompletion.Settled(detail)
                : InstantCastCompletion.FailedSettled(detail);
        }

        private sealed class StickyTouchTransaction
        {
            internal StickyTouchTransaction(UnitEntityData caster,
                TargetWrapper target, StickyTouchCastResolution resolution)
            {
                Caster = caster;
                Target = target;
                Resolution = resolution;
            }

            internal UnitEntityData Caster;
            internal TargetWrapper Target;
            internal StickyTouchCastResolution Resolution;
        }
    }

    internal sealed class StickyTouchCastResolution
    {
        internal StickyTouchCastResolution(AbilityData sourceAbility,
            AbilityData executionAbility, BlueprintAbility carrierBlueprint,
            BlueprintAbility deliveryBlueprint)
        {
            SourceAbility = sourceAbility;
            ExecutionAbility = executionAbility;
            CarrierBlueprint = carrierBlueprint;
            DeliveryBlueprint = deliveryBlueprint;
        }

        internal AbilityData SourceAbility;
        internal AbilityData ExecutionAbility;
        internal BlueprintAbility CarrierBlueprint;
        internal BlueprintAbility DeliveryBlueprint;
    }

    internal static class KingmakerStickyTouchCastAdapter
    {
        internal static CastExecutionCapability Classify(BlueprintAbility carrier)
        {
            AbilityEffectStickyTouch sticky = carrier == null
                ? null : carrier.StickyTouch;
            BlueprintAbility delivery = sticky == null
                ? null : sticky.TouchDeliveryAbility;
            return StickyTouchExecutionClassifier.Classify(
                sticky != null,
                delivery != null,
                delivery != null &&
                    delivery.GetComponent<AbilityDeliverTouch>() != null,
                delivery != null && !delivery.CanTargetPoint &&
                    (delivery.CanTargetFriends ||
                        delivery.CanTargetEnemies),
                delivery != null && delivery.CanTargetSelf,
                delivery != null && delivery.CanTargetFriends,
                delivery != null && delivery.CanTargetEnemies,
                delivery != null && delivery.CanTargetPoint,
                delivery != null && delivery.EffectOnAlly == AbilityEffectOnUnit.Helpful,
                delivery == null || delivery.EffectOnEnemy == AbilityEffectOnUnit.Harmful);
        }

        // The native touch attack (RuleAttackRoll.OnTrigger, Kingmaker
        // 2.1.7b) auto-hits the caster itself, or a touched unit that is not
        // the caster's enemy, not of a neutral faction and not confused. A
        // rule-cast delivery is only submitted when that holds, so the
        // ally branch of the delivery is the one that runs and no attack is
        // rolled. Null when it holds, otherwise the reason.
        internal static string AutoHitRefusal(UnitEntityData caster, UnitEntityData target)
        {
            if (caster == null || target == null) return "touch-participant-missing";
            if (caster == target) return null;
            if (target.IsEnemy(caster)) return "touch-target-is-enemy";
            if (target.Faction != null && target.Faction.Neutral) return "touch-target-neutral-faction";
            if (target.Descriptor != null &&
                target.Descriptor.State.HasCondition(Kingmaker.UnitLogic.UnitCondition.Confusion))
                return "touch-target-confused";
            return null;
        }

        internal static bool TryCreateDelivery(AbilityData source,
            out StickyTouchCastResolution resolution, out string reason)
        {
            resolution = null;
            reason = string.Empty;
            if (source == null || source.Blueprint == null)
                return Fail("source-ability-data-missing", out reason);
            CastExecutionCapability capability = Classify(source.Blueprint);
            if (capability.Strategy !=
                    CastExecutionStrategy.StickyTouchDeliveryRuleCast)
                return Fail(capability.Reason, out reason);
            AbilityEffectStickyTouch sticky = source.Blueprint.StickyTouch;
            BlueprintAbility delivery = sticky.TouchDeliveryAbility;
            AbilityData execution;
            try
            {
                execution = new AbilityData(source, delivery)
                {
                    ConvertedFrom = source,
                    MetamagicData = source.MetamagicData,
                    OverrideDC = source.OverrideDC,
                    OverrideSpellLevel = source.OverrideSpellLevel,
                    ParamSpellbook = source.ParamSpellbook,
                    ParamSpellLevel = source.ParamSpellLevel,
                    ParamSpellSlot = source.ParamSpellSlot,
                    PotionForOther = source.PotionForOther,
                    SpellSource = source.SpellSource
                };
            }
            catch (Exception exception)
            {
                return Fail("delivery-ability-data-construction-exception:" +
                    exception.GetType().Name, out reason);
            }
            if (execution.Blueprint != delivery || execution.Caster !=
                    source.Caster || execution.ConvertedFrom != source ||
                execution.Fact != source.Fact || execution.Spellbook !=
                    source.Spellbook || execution.MetamagicData !=
                    source.MetamagicData)
                return Fail("delivery-ability-data-context-mismatch", out reason);
            if (execution.TargetAnchor != AbilityTargetAnchor.Unit)
                return Fail("delivery-ability-data-target-anchor-not-unit",
                    out reason);
            resolution = new StickyTouchCastResolution(source, execution,
                source.Blueprint, delivery);
            return true;
        }

        internal static bool HasHeldTouch(UnitEntityData caster,
            BlueprintAbility delivery)
        {
            if (caster == null || caster.Descriptor == null) return false;
            UnitPartTouch touch = caster.Descriptor.Get<UnitPartTouch>();
            return touch != null && touch.Ability != null &&
                (delivery == null || touch.Ability.Blueprint == delivery);
        }

        internal static UnitUseAbility FindDeliveryCommand(
            UnitEntityData caster, BlueprintAbility delivery,
            TargetWrapper target, bool includeFinished = false)
        {
            if (caster == null || caster.Commands == null || delivery == null)
                return null;
            foreach (UnitCommand command in caster.Commands)
            {
                UnitUseAbility match = MatchDeliveryCommand(
                    command, delivery, target);
                if (match != null && (includeFinished || !match.IsFinished))
                    return match;
            }
            UnitUseAbility previous = MatchDeliveryCommand(
                caster.Commands.PreviousCommand, delivery, target);
            return previous != null && (includeFinished ||
                !previous.IsFinished) ? previous : null;
        }

        internal static bool RemoveHeldTouch(UnitEntityData caster,
            BlueprintAbility delivery)
        {
            if (!HasHeldTouch(caster, delivery)) return true;
            try { caster.Descriptor.Remove<UnitPartTouch>(); }
            catch (Exception) { return false; }
            return !HasHeldTouch(caster, delivery);
        }

        internal static string Identity(AbilityData ability)
        {
            return ability == null ? "none" :
                RuntimeHelpers.GetHashCode(ability).ToString("x8") + "@" +
                (ability.Blueprint == null
                    ? "no-blueprint" : ability.Blueprint.AssetGuid);
        }

        private static UnitUseAbility MatchDeliveryCommand(
            UnitCommand command, BlueprintAbility delivery,
            TargetWrapper target)
        {
            UnitUseAbility use = command as UnitUseAbility;
            if (use == null || use.Spell == null ||
                use.Spell.Blueprint != delivery) return null;
            if (target == null || target.Unit == null) return use;
            return use.Target != null && use.Target.Unit == target.Unit
                ? use : null;
        }

        private static bool Fail(string value, out string reason)
        {
            reason = value;
            return false;
        }
    }
}
