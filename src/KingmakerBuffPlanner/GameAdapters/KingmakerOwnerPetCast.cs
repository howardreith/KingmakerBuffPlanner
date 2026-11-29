using System;
using System.Linq;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.Utility;
using KingmakerBuffPlanner.Domain.Effects;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.GameAdapters
{
    internal static class KingmakerOwnerPetCast
    {
        // ContextActionsOnPet reads the native target's Descriptor.Pet.
        // Prove the complete payload, since discovery can also see Pet leaves
        // inside conditionals, areas and casts of other abilities.
        internal static bool MatchesPayload(BlueprintAbility blueprint, EffectExpression expression)
        {
            var source = expression as ReferencedAbilityExpression;
            var pet = source == null ? null : SingleChild(source.Child) as TargetedEffectExpression;
            var effect = pet == null || pet.Target != EffectTarget.Pet
                ? null : SingleChild(pet.Child) as EffectLeafExpression;
            if (effect == null || effect.Kind != EffectKind.Buff || effect.Target != EffectTarget.Pet ||
                blueprint == null || source.AbilityId != blueprint.AssetGuid ||
                blueprint.Range != AbilityRange.Personal || !blueprint.CanTargetSelf ||
                blueprint.StickyTouch != null || blueprint.GetComponent<AbilityTargetsAround>() != null ||
                blueprint.GetComponent<AbilityDeliverEffect>() != null ||
                blueprint.GetComponents<AbilityExecuteActionOnCast>().Any(component =>
                    component.Actions != null && component.Actions.Actions != null && component.Actions.Actions.Length != 0))
                return false;
            AbilityApplyEffect[] applications = blueprint.GetComponents<AbilityApplyEffect>().ToArray();
            var run = applications.Length == 1 && applications[0].GetType() == typeof(AbilityEffectRunAction)
                ? (AbilityEffectRunAction)applications[0] : null;
            var actions = run == null || run.Actions == null ? null : run.Actions.Actions;
            var onPet = actions != null && actions.Length == 1 ? actions[0] as ContextActionsOnPet : null;
            var petActions = onPet == null || onPet.GetType() != typeof(ContextActionsOnPet) || onPet.Actions == null
                ? null : onPet.Actions.Actions;
            var apply = petActions != null && petActions.Length == 1 ? petActions[0] as ContextActionApplyBuff : null;
            return apply != null && apply.GetType() == typeof(ContextActionApplyBuff) && !apply.ToCaster && apply.Buff != null &&
                effect.EffectId == apply.Buff.AssetGuid;
        }

        private static EffectExpression SingleChild(EffectExpression expression)
        {
            var sequence = expression as SequenceEffectExpression;
            while (sequence != null && sequence.NearbyRecipients == null && sequence.Children.Count == 1)
            {
                expression = sequence.Children[0];
                sequence = expression as SequenceEffectExpression;
            }
            return expression;
        }

        internal static bool IsEligible(TargetValidationSnapshot state)
        {
            return state.Alive && state.Conscious && state.Friendly && state.Targetable;
        }

        internal static bool HasOwnerAnchor(AbilityData ability)
        {
            try { return ability != null && ability.TargetAnchor == AbilityTargetAnchor.Owner; }
            catch (Exception) { return false; }
        }

        internal static TargetValidationSnapshot ReadEligibility(UnitEntityData unit)
        {
            var state = unit.Descriptor == null ? null : unit.Descriptor.State;
            return new TargetValidationSnapshot(state != null && !state.IsDead, state != null && state.IsConscious,
                unit.IsPlayerFaction, state != null && state.IsUntargetable.Count == 0);
        }

        internal static bool OwnsEligiblePet(UnitEntityData owner, string petId,
            Func<UnitEntityData, TargetValidationSnapshot> readEligibility = null)
        {
            try
            {
                if (owner == null || owner.Descriptor == null) return false;
                var read = readEligibility ?? ReadEligibility;
                UnitEntityData pet = owner.Descriptor.Pet;
                return pet != null && pet.UniqueId == petId && pet.Descriptor != null &&
                    (UnitEntityData)pet.Descriptor.Master == owner && IsEligible(read(owner)) && IsEligible(read(pet));
            }
            catch (Exception) { return false; }
        }

        internal static string Validate(CastStep step, AbilityData ability, UnitEntityData caster, TargetWrapper target,
            Func<UnitEntityData, TargetValidationSnapshot> readEligibility = null)
        {
            if (step.MassCast || (!step.HasRedirectedDirectTarget &&
                !EffectExpressionTargetAnalysis.ContainsOnly(step.ExpectedEffects, EffectTarget.Pet)))
                return null;
            string owner = step.Provider.CasterUnitId;
            if (step.TargetUnitIds.Count != 1 || step.TargetUnitIds[0] != owner ||
                step.ExpectedRecipientUnitIds.Count != 1 || step.ExpectedRecipientUnitIds[0] == owner ||
                caster == null || caster.UniqueId != owner || target == null || target.Unit != caster ||
                !CanTargetOwner(ability, target) || !MatchesPayload(ability.Blueprint, step.ExpectedEffects))
                return "owner-pet-route-invalid";
            return OwnsEligiblePet(caster, step.ExpectedRecipientUnitIds[0], readEligibility)
                ? null : "owner-pet-recipient-unavailable";
        }

        internal static bool TrySubmit(CastStep step, AbilityData ability, UnitEntityData caster, TargetWrapper target,
            Action submit, out string refusal, Func<UnitEntityData, TargetValidationSnapshot> readEligibility = null)
        {
            refusal = Validate(step, ability, caster, target, readEligibility);
            if (refusal != null) return false;
            submit();
            return true;
        }

        private static bool CanTargetOwner(AbilityData ability, TargetWrapper target)
        {
            try { return HasOwnerAnchor(ability) && ability.CanTarget(target); }
            catch (Exception) { return false; }
        }
    }

    // The normal native command path for a Personal owner target, with a
    // command-local guard. UnitCommand.Tick invokes these virtual methods;
    // native OnTick can spend on failed concentration and OnAction can cast.
    internal sealed class KingmakerOwnerPetCommand : UnitUseAbility
    {
        private readonly Func<string> _validateRoute;

        internal KingmakerOwnerPetCommand(AbilityData ability, TargetWrapper target, Func<string> validateRoute)
            : base(ability, target)
        {
            _validateRoute = validateRoute;
        }

        internal string RouteRefusal { get; private set; }

        private bool RouteIsValid()
        {
            RouteRefusal = _validateRoute == null ? "owner-pet-command-route-unavailable" : _validateRoute();
            return RouteRefusal == null;
        }

        protected override void OnTick()
        {
            if (!IsActed && !RouteIsValid()) ForceFinish(ResultType.Fail);
            else base.OnTick();
        }

        protected override ResultType OnAction()
        {
            return RouteIsValid() ? base.OnAction() : ResultType.Fail;
        }
    }
}
