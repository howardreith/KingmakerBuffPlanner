using System;
using System.Linq;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Abilities.Components.Base;
using Kingmaker.UnitLogic.Mechanics.Actions;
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
            if (blueprint == null || blueprint.Range != AbilityRange.Personal || !blueprint.CanTargetSelf ||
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
            if (apply == null || apply.GetType() != typeof(ContextActionApplyBuff) || apply.ToCaster || apply.Buff == null)
                return false;

            var source = expression as ReferencedAbilityExpression;
            if (source == null || source.AbilityId != blueprint.AssetGuid) return false;
            var pet = SingleChild(source.Child) as TargetedEffectExpression;
            var effect = pet == null || pet.Target != EffectTarget.Pet
                ? null : SingleChild(pet.Child) as EffectLeafExpression;
            return effect != null && effect.Kind == EffectKind.Buff && effect.Target == EffectTarget.Pet &&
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

        internal static string Validate(CastStep step, BlueprintAbility blueprint, Func<bool> hasOwnerAnchor,
            Func<string, bool> ownsEligiblePet)
        {
            if (step.MassCast || (step.TargetUnitIds.SequenceEqual(step.ExpectedRecipientUnitIds) &&
                !EffectExpressionTargetAnalysis.ContainsOnly(step.ExpectedEffects, EffectTarget.Pet)))
                return null;
            string owner = step.Provider.CasterUnitId;
            if (step.TargetUnitIds.Count != 1 || step.TargetUnitIds[0] != owner ||
                step.ExpectedRecipientUnitIds.Count != 1 || step.ExpectedRecipientUnitIds[0] == owner ||
                !hasOwnerAnchor() || !MatchesPayload(blueprint, step.ExpectedEffects))
                return "owner-pet-route-invalid";
            return ownsEligiblePet(step.ExpectedRecipientUnitIds[0]) ? null : "owner-pet-recipient-unavailable";
        }
    }
}
