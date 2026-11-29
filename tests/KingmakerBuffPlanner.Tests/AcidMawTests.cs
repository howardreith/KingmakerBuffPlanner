using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.UnitLogic.Mechanics.Actions;
using Kingmaker.Utility;
using KingmakerBuffPlanner.Discovery;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Effects;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Execution;
using KingmakerBuffPlanner.GameAdapters;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.Planning;
using KingmakerBuffPlanner.UI;
using Newtonsoft.Json.Linq;

namespace KingmakerBuffPlanner.Tests
{
    internal static partial class Program
    {
        private const string AcidMawAbility = "75de4ded3e731dc4f84d978fe947dc67";
        private const string AcidMawBuff = "f1a6799b05a40144d9acdbdca1d7c228";

        private static void RunAcidMawTests()
        {
            Run("acid-maw-owner-targets-own-pet-beneficiary-in-both-planners", TestAcidMawOwnerTarget);
            Run("acid-maw-native-target-and-pet-contract", TestAcidMawNativeContract);
            Run("acid-maw-invalid-planning-does-not-reserve", TestAcidMawInvalidPlanning);
            Run("acid-maw-other-casters-pets-are-unreachable", TestAcidMawOwnership);
            Run("acid-maw-mixed-and-indirect-pet-graphs-do-not-redirect", TestAcidMawGraphLimits);
            Run("acid-maw-executors-target-owner-and-confirm-fresh-pet-effect", TestAcidMawExecution);
            Run("acid-maw-executors-refuse-stale-ownership-before-submission", TestAcidMawStalePet);
            Run("acid-maw-existing-effect-is-assessed-on-the-pet", TestAcidMawExistingEffect);
            Run("acid-maw-option-transforms-preserve-the-route-and-refuse-sharing", TestAcidMawOptionTransforms);
            Run("acid-maw-saved-pet-assignment-derives-a-new-execution-identity", TestAcidMawPersistence);
            Run("acid-maw-ordinary-direct-and-personal-targets-remain-identities", TestAcidMawAdjacentTargeting);
            Run("acid-maw-classic-forecast-carries-coverage-on-the-pet", TestAcidMawClassicForecast);
            Run("acid-maw-animated-command-rechecks-pet-when-action-starts", TestAcidMawQueuedCommand);
        }

        private sealed class AcidMawParty
        {
            internal AcidMawParty(IEnumerable<UnitSnapshot> units = null)
            {
                var dump = new NativeBlueprintDump(AcidMawAbility, AcidMawBuff);
                Blueprint = dump.Get<BlueprintAbility>(AcidMawAbility);
                var admission = MbbAdmission(dump);
                var pools = new List<ResourcePoolSnapshot>();
                var providers = new List<ProviderSnapshot>();
                foreach (string caster in new[] { "ranger", "druid" })
                {
                    string book = "book-" + caster;
                    string token = PreparedSlotIds.Format(1, 0, 0);
                    string pool = PartyProviderAdmission.PoolKey(caster, book, "prepared-1");
                    pools.Add(new ResourcePoolSnapshot(pool, ResourcePoolKind.PreparedSlots, 1, 1,
                        new[] { new ResourceTokenSnapshot(token, MbbSpellKey(AcidMawAbility), 1,
                            PreparedSlotKind.Common, true, true, null) }));
                    MbbExpect(admission.AdmitSpell(caster, book, true, "Spellbook",
                        MbbRead(dump, AcidMawAbility, "Acid Maw", SourceKind.Spellbook, 8),
                        1, 0, pool, 1, new[] { token }, providers) != null,
                        "Acid Maw must reach planning through ordinary discovery and admission.");
                }
                Snapshot = new PartyProviderSnapshot(units ?? GmfUnits(), providers, pools);
                Effects = new Dictionary<string, EffectExpression>(admission.EffectsBySource);
                var nativeUnits = Snapshot.Units.ToDictionary(unit => unit.UnitId,
                    unit => AcidMawNativeUnit(unit.UnitId), StringComparer.Ordinal);
                Options = providers.Select(provider =>
                {
                    AbilityData ability = AcidMawNativeAbility(Blueprint, nativeUnits[provider.Key.CasterUnitId]);
                    return Option(provider, Snapshot.Units, true,
                        id => ability.CanTarget(new TargetWrapper(nativeUnits[id])));
                }).ToArray();
            }

            internal BlueprintAbility Blueprint { get; }
            internal PartyProviderSnapshot Snapshot { get; }
            internal Dictionary<string, EffectExpression> Effects { get; }
            internal ProviderPlanningOption[] Options { get; }
            internal AbilityKey Ability { get { return Snapshot.Providers[0].Key.Ability; } }
            internal EffectExpression Effect { get { return Effects[Ability.Canonical]; } }

            internal ProviderPlanningOption Option(ProviderSnapshot provider, IEnumerable<UnitSnapshot> units,
                bool casterReadable, Func<string, bool> canTarget, Func<string, bool> ownsPet = null,
                EffectExpression expression = null, BlueprintAbility blueprint = null)
            {
                expression = expression ?? Effect;
                ProviderTargetingDecision decision = ProviderTargetingPlanner.Decide(provider, expression, units,
                    casterReadable, false, null, canTarget, null,
                    ownerPetPayload: KingmakerOwnerPetCast.MatchesPayload(blueprint ?? Blueprint, expression),
                    ownsEligiblePet: ownsPet ?? (id => id == provider.Key.CasterUnitId + "-pet"));
                return ProviderTargetingPlanner.BuildOption(provider, decision, CastExecutionStrategy.DirectRuleCast,
                    "ordinary-direct-rule-cast");
            }

            internal PlannedCasting Assignment(string caster, string pet,
                ExistingEffectPolicy policy = ExistingEffectPolicy.SkipAlreadyActive)
            {
                return DirectCasting("acid-maw", "long", caster, pet, Ability.Canonical, Ability,
                    existingEffectPolicy: policy);
            }

            internal ExplicitCastingPlan Compile(PlannedCasting casting,
                ActiveEffectSnapshot active = null, IEnumerable<ProviderPlanningOption> options = null)
            {
                return new ExplicitCastingCompiler().Compile(CastingDocument(casting), Snapshot, options ?? Options,
                    Effects, null, "long", null, false, active ?? GmfLive());
            }

            internal ExplicitStepConversion Convert(ExplicitCastingPlan plan, IEnumerable<ProviderPlanningOption> options = null)
            {
                CastingApplyDecision gate = new CastingExecutionGate().Evaluate(plan, CastingApplyMode.Ordinary, "long");
                return ExplicitCastingStepConverter.Convert(plan, gate, options ?? Options, Effects);
            }

            internal BuffCastRequest Request(string caster, string pet)
            {
                return new BuffCastRequest(new BuffSourceDefinition(Ability.Canonical, Ability, Effect,
                    CastGroupingKind.PerTarget), new[] { pet }, ExistingEffectPolicy.SkipAlreadyActive,
                    null, new EnhancementRequest[0], "acid-maw", caster, null, null, 0);
            }

            internal CastPlan Classic(string caster, string pet,
                ActiveEffectSnapshot active = null, IEnumerable<ProviderPlanningOption> options = null)
            {
                return new CastPlanner().PlanRoutine(Snapshot, new[] { Request(caster, pet) }, options ?? Options,
                    new ProviderSelectionPolicy(null, null, null), active ?? GmfLive());
            }

            internal ProviderSnapshot Provider(string caster)
            {
                return Snapshot.Providers.Single(provider => provider.Key.CasterUnitId == caster);
            }
        }

        private static void TestAcidMawOwnerTarget()
        {
            var party = new AcidMawParty();
            foreach (string caster in new[] { "ranger", "druid" })
            {
                string pet = caster + "-pet";
                ExplicitCastingPlan plan = party.Compile(party.Assignment(caster, pet));
                ExplicitStepConversion conversion = party.Convert(plan);
                MbbExpect(conversion.Converted, "Acid Maw conversion refused: " + conversion.Refusal);
                AssertAcidMawStep(conversion.Plan.Steps.Single(), caster, pet);
                AssertAcidMawStep(party.Classic(caster, pet).Steps.Single(), caster, pet);
            }
        }

        private static void AssertAcidMawStep(CastStep step, string caster, string pet)
        {
            MbbExpect(step.Provider.CasterUnitId == caster && step.TargetUnitIds.SequenceEqual(new[] { caster }),
                caster + " is the only accepted native target; planning chose [" +
                string.Join(",", step.TargetUnitIds) + "].");
            MbbExpect(!step.MassCast && step.ExpectedRecipientUnitIds.SequenceEqual(new[] { pet }) &&
                step.EffectObservationUnitIds.SequenceEqual(new[] { pet }) &&
                EffectExpressionTargetAnalysis.ContainsOnly(step.ExpectedEffects, EffectTarget.Pet),
                "The authored companion must remain the expected recipient of the Pet effect.");
            MbbExpect(step.Reservation.Units == 1 && step.Reservation.TokenIds.Count == 1,
                "Acid Maw must reserve one ordinary spell slot.");
        }

        private static UnitEntityData AcidMawNativeUnit(string id)
        {
            var unit = GmfDetached<UnitEntityData>();
            var descriptor = GmfDetached<UnitDescriptor>();
            GmfSet(unit, "<UniqueId>k__BackingField", id);
            GmfSet(unit, "<Descriptor>k__BackingField", descriptor);
            GmfSet(descriptor, "<Unit>k__BackingField", unit);
            GmfSet(descriptor, "State", GmfDetached<UnitState>());
            return unit;
        }

        private static void SetAcidMawNativePet(UnitEntityData owner, UnitEntityData pet)
        {
            UnitReference reference = pet == null ? default(UnitReference) : (UnitReference)pet;
            GmfSet(owner.Descriptor, "m_Pet", reference);
            if (pet != null) pet.Descriptor.Master = owner;
        }

        private static AbilityData AcidMawNativeAbility(BlueprintAbility blueprint, UnitEntityData owner)
        {
            var ability = GmfDetached<AbilityData>();
            GmfSet(ability, "Blueprint", blueprint);
            GmfSet(ability, "Caster", owner.Descriptor);
            return ability;
        }

        private static void TestAcidMawNativeContract()
        {
            var party = new AcidMawParty();
            var run = typeof(ContextActionsOnPet).GetMethod("RunAction", BindingFlags.Instance | BindingFlags.Public);
            List<string> members = MbbIlMembers(run);
            MbbExpect(members.Contains("call Kingmaker.UnitLogic.Mechanics.Actions.ContextAction::get_Target") &&
                members.Contains("callvirt Kingmaker.UnitLogic.UnitDescriptor::get_Pet") &&
                members.Contains("callvirt Kingmaker.UnitLogic.Mechanics.MechanicsContext::GetDataScope") &&
                members.Contains("callvirt Kingmaker.ElementsSystem.ActionList::Run"),
                "The native wrapper must scope its run actions to the target's pet.");
            MbbExpect(KingmakerOwnerPetCast.MatchesPayload(party.Blueprint, party.Effect),
                "The actual native blueprint and discovered Pet expression must agree.");
            UnitEntityData owner = AcidMawNativeUnit("ranger");
            UnitEntityData pet = AcidMawNativeUnit("ranger-pet");
            SetAcidMawNativePet(owner, pet);
            AbilityData ability = AcidMawNativeAbility(party.Blueprint, owner);
            MbbExpect(KingmakerOwnerPetCast.HasOwnerAnchor(ability) &&
                ability.CanTarget(new TargetWrapper(owner)) && !ability.CanTarget(new TargetWrapper(pet)),
                "Acid Maw's native CanTarget must admit the owner and refuse the pet.");
        }

        private static void AssertAcidMawBlocked(AcidMawParty party, string caster, string pet,
            IEnumerable<ProviderPlanningOption> options = null)
        {
            ExplicitCastingPlan plan = party.Compile(party.Assignment(caster, pet), options: options);
            ResolvedCasting casting = plan.Castings.Single();
            MbbExpect(!casting.IsExecutable && casting.Cost.Count == 0 && !party.Convert(plan, options).Converted,
                "A rejected pet assignment retained an executable casting or a reservation.");
            CastPlan classic = party.Classic(caster, pet, options: options);
            MbbExpect(classic.Steps.Count == 0 && classic.ResourceAllocations.All(line => line.AllocatedUsage == 0),
                "Classic planned or reserved a rejected pet assignment.");
        }

        private static void TestAcidMawInvalidPlanning()
        {
            const string owner = "ranger", pet = "ranger-pet";
            var party = new AcidMawParty();
            ProviderSnapshot provider = party.Provider(owner);
            foreach (TargetValidationSnapshot state in AcidMawIneligibleStates())
            {
                var invalidPet = new UnitSnapshot(pet, pet, true, owner, state);
                AssertAcidMawBlocked(new AcidMawParty(GmfUnits().Where(unit => unit.UnitId != pet)
                    .Concat(new[] { invalidPet })), owner, pet);
            }
            AssertAcidMawBlocked(new AcidMawParty(GmfUnits().Where(unit => unit.UnitId != pet)), owner, pet);
            foreach (ProviderPlanningOption invalid in new[]
            {
                party.Option(provider, party.Snapshot.Units, false, id => id == owner),
                party.Option(provider, party.Snapshot.Units, true, id => false),
                party.Option(provider, party.Snapshot.Units, true, id => id == owner, id => false)
            })
                AssertAcidMawBlocked(party, owner, pet, new[] { invalid });
        }

        private static TargetValidationSnapshot[] AcidMawIneligibleStates()
        {
            return new[]
            {
                new TargetValidationSnapshot(false, true, true, true),
                new TargetValidationSnapshot(true, false, true, true),
                new TargetValidationSnapshot(true, true, false, true),
                new TargetValidationSnapshot(true, true, true, false)
            };
        }

        private static void TestAcidMawOwnership()
        {
            var party = new AcidMawParty();
            AssertAcidMawBlocked(party, "ranger", "druid-pet");
            AssertAcidMawBlocked(party, "druid", "ranger-pet");
            AssertAcidMawBlocked(party, "ranger", "ranger");
            AssertAcidMawBlocked(party, "druid", "druid");
        }

        private static void TestAcidMawGraphLimits()
        {
            const string owner = "ranger", pet = "ranger-pet";
            var party = new AcidMawParty();
            ProviderSnapshot provider = party.Provider(owner);
            var reference = (ReferencedAbilityExpression)party.Effect;
            var extraTargetRoles = new[] { EffectTarget.Caster, EffectTarget.CurrentTarget,
                EffectTarget.Party, EffectTarget.AlliedAreaRecipients };
            var mixed = extraTargetRoles.Select(role => (EffectExpression)new SequenceEffectExpression(new[]
            {
                party.Effect, new EffectLeafExpression(EffectKind.Buff, "other-buff", role, "fixture", "other")
            })).Concat(new EffectExpression[]
            {
                new ReferencedAbilityExpression(reference.AbilityId, new ReferencedAbilityExpression("nested", reference.Child)),
                new ReferencedAbilityExpression(reference.AbilityId, new SequenceEffectExpression(
                    new[] { reference.Child }, new NearbyRecipientRule(10f, 1, false, true, false))),
                new ReferencedAbilityExpression(reference.AbilityId,
                    new ConditionalEffectExpression("unproved", reference.Child, EmptyEffectExpression.NoAction()))
            });
            foreach (EffectExpression expression in mixed)
            {
                ProviderPlanningOption option = party.Option(provider, party.Snapshot.Units, true, id => id == owner,
                    expression: expression);
                MbbExpect(option.NativeTargetForDirectBeneficiary(pet) == pet,
                    "An unproved graph received an owner-to-pet route.");
            }

            // Even a supplied pure Pet expression cannot hide an extra native action.
            var run = party.Blueprint.GetComponent<AbilityEffectRunAction>();
            var onPet = (ContextActionsOnPet)run.Actions.Actions.Single();
            run.Actions.Actions = run.Actions.Actions.Concat(onPet.Actions.Actions).ToArray();
            EffectExpression actual = new ActionGraphScanner().Scan(new KingmakerActionGraphAdapter().Adapt(party.Blueprint)).Expression;
            foreach (EffectExpression expression in new[] { party.Effect, actual })
            {
                ProviderPlanningOption option = party.Option(provider, party.Snapshot.Units, true, id => id == owner,
                    expression: expression);
                AssertAcidMawBlocked(party, owner, pet, new[] { option });
            }
        }

        private static void TestAcidMawExistingEffect()
        {
            var party = new AcidMawParty();
            var casting = party.Assignment("ranger", "ranger-pet");
            var effect = new ActiveEffectInstance(EffectKind.Buff, AcidMawBuff, 5000, 8, 0, casterUnitId: "ranger");
            ActiveEffectSnapshot onPet = GmfLive(new Dictionary<string, ActiveEffectInstance[]>
                { { "ranger-pet", new[] { effect } } });
            ActiveEffectSnapshot onOwner = GmfLive(new Dictionary<string, ActiveEffectInstance[]>
                { { "ranger", new[] { effect } } });
            ResolvedCasting satisfied = party.Compile(casting, onPet).Castings.Single();
            MbbExpect(satisfied.Readiness == ResolvedCastingReadiness.AlreadySatisfied && satisfied.Cost.Count == 0,
                "A sufficient Acid Maw buff on the pet should skip the cast without a reservation.");
            CastPlan classic = party.Classic("ranger", "ranger-pet", onPet);
            MbbExpect(classic.Steps.Count == 0 && classic.Outcomes.Single().Kind == TargetOutcomeKind.SkippedAlreadyActive &&
                classic.ResourceAllocations.All(line => line.AllocatedUsage == 0),
                "Classic should skip a pet already covered by Acid Maw.");
            AssertAcidMawStep(party.Convert(party.Compile(casting, onOwner)).Plan.Steps.Single(), "ranger", "ranger-pet");
            AssertAcidMawStep(party.Classic("ranger", "ranger-pet", onOwner).Steps.Single(), "ranger", "ranger-pet");
        }

        private enum AcidMawApplication { Fresh, Refresh, OwnerOnly, Unchanged }

        // Unity's submission and faction reads are the external boundaries.
        // CanTarget, owner/pet reference checks and effect judgement use the
        // native assembly and the same production helpers as both adapters.
        private sealed class AcidMawWorld : ICastRuntimeAdapter, IInstantCastRuntimeAdapter
        {
            private readonly AbilityData _ability;
            private readonly UnitEntityData _owner;
            private readonly UnitEntityData _pet;
            private readonly AcidMawApplication _application;
            private readonly Dictionary<string, ObservedEffectInstance> _effects =
                new Dictionary<string, ObservedEffectInstance>(StringComparer.Ordinal);
            private EffectBaseline _baseline;
            internal TargetValidationSnapshot PetState = new TargetValidationSnapshot(true, true, true, true);
            internal Action<AcidMawWorld> BeforeSubmission;
            internal int RemainingSlots = 1;
            internal readonly List<string> SubmittedTargets = new List<string>();

            internal AcidMawWorld(BlueprintAbility blueprint, string ownerId, AcidMawApplication application)
            {
                _owner = AcidMawNativeUnit(ownerId);
                _pet = AcidMawNativeUnit(ownerId + "-pet");
                SetAcidMawNativePet(_owner, _pet);
                _ability = AcidMawNativeAbility(blueprint, _owner);
                _application = application;
                if (application == AcidMawApplication.Refresh || application == AcidMawApplication.Unchanged ||
                    application == AcidMawApplication.OwnerOnly)
                    _effects[_pet.UniqueId] = Effect("old", 100L);
            }

            public bool IsInCombat { get { return false; } }

            private UnitEntityData NativeTarget(CastStep step)
            {
                string id = step.TargetUnitIds.Single();
                return id == _owner.UniqueId ? _owner : id == _pet.UniqueId ? _pet : null;
            }

            private TargetValidationSnapshot ReadEligibility(UnitEntityData unit)
            {
                return unit == _owner ? new TargetValidationSnapshot(true, true, true, true) : PetState;
            }

            internal string RouteRefusal(CastStep step)
            {
                UnitEntityData target = NativeTarget(step);
                return KingmakerOwnerPetCast.Validate(step, _ability, _owner,
                    target == null ? null : new TargetWrapper(target), ReadEligibility);
            }

            public CastRuntimeValidation Validate(CastStep step)
            {
                string refusal = RouteRefusal(step);
                return refusal == null ? CastRuntimeValidation.Pass() : CastRuntimeValidation.Fail(refusal);
            }

            internal void ReplacePet() { SetAcidMawNativePet(_owner, AcidMawNativeUnit("replacement")); }
            internal void RemovePet() { SetAcidMawNativePet(_owner, null); }
            internal void ChangeMaster() { _pet.Descriptor.Master = AcidMawNativeUnit("different-owner"); }

            public InstantCastResult Fire(CastStep step)
            {
                _baseline = new EffectBaseline(step.EffectObservationUnitIds.ToDictionary(id => id, Read,
                    StringComparer.Ordinal));
                if (BeforeSubmission != null) BeforeSubmission(this);
                UnitEntityData target = NativeTarget(step);
                string refusal;
                if (!KingmakerOwnerPetCast.TrySubmit(step, _ability, _owner, new TargetWrapper(target),
                        () => Submit(step, target), out refusal, ReadEligibility))
                    return new InstantCastResult(false, false, false, false, refusal);
                return new InstantCastResult(true, true, EffectsObserved(step), true, "fixture");
            }

            private void Submit(CastStep step, UnitEntityData target)
            {
                SubmittedTargets.Add(target.UniqueId);
                RemainingSlots -= step.Reservation.Units;
                string pet = target.Descriptor.Pet.UniqueId;
                if (_application == AcidMawApplication.Fresh) _effects[pet] = Effect("new", 500L);
                if (_application == AcidMawApplication.Refresh) _effects[pet] = Effect("old", 500L);
                if (_application == AcidMawApplication.OwnerOnly) _effects[target.UniqueId] = Effect("new", 500L);
            }

            public IAnimatedCastOperation StartAnimated(CastStep step)
            {
                InstantCastResult submission = Fire(step);
                if (!submission.Submitted) throw new InvalidOperationException(submission.Detail);
                return new AcidMawAnimatedOperation(submission);
            }

            public bool EffectsObserved(CastStep step)
            {
                return AppliedEffectJudgement.AllReached(step.ExpectedRecipientUnitIds, step.ExpectedEffects,
                    _baseline, Read, step.PreCoveredRecipientUnitIds, step.Provider.CasterUnitId);
            }

            public InstantCastCompletion InspectCompletion(CastStep step)
            { return InstantCastCompletion.Settled("fixture-settled"); }

            public InstantCastCompletion Cleanup(CastStep step)
            { return InstantCastCompletion.Settled("fixture-clean"); }

            private ObservedEffectInstance Effect(string identity, long endTime)
            {
                return new ObservedEffectInstance(EffectKind.Buff, AcidMawBuff, identity, endTime, false,
                    casterUnitId: _owner.UniqueId);
            }

            private IEnumerable<ObservedEffectInstance> Read(string unit)
            {
                ObservedEffectInstance instance;
                return _effects.TryGetValue(unit, out instance) ? new[] { instance } : new ObservedEffectInstance[0];
            }
        }

        private sealed class AcidMawAnimatedOperation : IAnimatedCastOperation
        {
            private readonly InstantCastResult _result;
            internal AcidMawAnimatedOperation(InstantCastResult result) { _result = result; }
            public bool IsCompleted { get { return true; } }
            public bool IsStarted { get { return true; } }
            public bool TimedOut { get { return false; } }
            public bool Succeeded { get { return _result.Succeeded; } }
            public bool EffectsObserved { get { return _result.EffectsObserved; } }
            public bool ResourceSpent { get { return _result.ResourceSpent; } }
            public string ResourceCountViolation { get { return _result.ResourceCountViolation; } }
            public bool HasResidualDeliveryState { get { return false; } }
            public string Detail { get { return _result.Detail; } }
            public void Dispose() { }
        }

        private static ExplicitCastingRunEntry RunAcidMaw(ExplicitStepConversion conversion, AcidMawWorld world, bool animated)
        {
            ICastExecutor executor = animated ? (ICastExecutor)new AnimatedCastExecutor(world, true) :
                new InstantCastExecutor(world, true);
            ExplicitCastingRunOutcome outcome = null;
            GmfDrain(new ExplicitCastingRunCoordinator(executor).Run(conversion, value => outcome = value));
            return outcome.Entries.Single();
        }

        private static void TestAcidMawExecution()
        {
            var party = new AcidMawParty();
            foreach (string caster in new[] { "ranger", "druid" })
            {
                var casting = party.Assignment(caster, caster + "-pet", ExistingEffectPolicy.Overwrite);
                ExplicitStepConversion conversion = party.Convert(party.Compile(casting));
                foreach (bool animated in new[] { false, true })
                    foreach (AcidMawApplication application in Enum.GetValues(typeof(AcidMawApplication)))
                    {
                        var world = new AcidMawWorld(party.Blueprint, caster, application);
                        ExplicitCastingRunEntry result = RunAcidMaw(conversion, world, animated);
                        MbbExpect(result.NativeSubmissionReported && result.ResourceSpentReported &&
                            world.SubmittedTargets.SequenceEqual(new[] { caster }) && world.RemainingSlots == 0,
                            "The executor must submit exactly one owner-targeted spell-slot cast: " + result.Detail);
                        bool applied = application == AcidMawApplication.Fresh || application == AcidMawApplication.Refresh;
                        MbbExpect(result.Confirmed == applied && result.EffectObserved == applied,
                            "Confirmation must observe a fresh or refreshed effect on the pet: " + application + " " + result.Detail);
                    }
            }
        }

        private static void TestAcidMawStalePet()
        {
            var party = new AcidMawParty();
            ExplicitStepConversion conversion = party.Convert(party.Compile(party.Assignment("ranger", "ranger-pet")));
            var changes = new Action<AcidMawWorld>[] { world => world.RemovePet(), world => world.ReplacePet(),
                world => world.ChangeMaster() }.Concat(AcidMawIneligibleStates().Select(state =>
                    (Action<AcidMawWorld>)(world => world.PetState = state)));
            foreach (bool animated in new[] { false, true })
                foreach (Action<AcidMawWorld> change in changes)
                    foreach (bool afterInitialValidation in new[] { false, true })
                    {
                        var world = new AcidMawWorld(party.Blueprint, "ranger", AcidMawApplication.Fresh);
                        if (afterInitialValidation) world.BeforeSubmission = change;
                        else change(world);
                        ExplicitCastingRunEntry result = RunAcidMaw(conversion, world, animated);
                        MbbExpect(!result.NativeSubmissionReported && !result.ResourceSpentReported && !result.Confirmed &&
                            world.SubmittedTargets.Count == 0 && world.RemainingSlots == 1 &&
                            result.Detail.Contains("owner-pet-recipient-unavailable"),
                            "Stale pet delivery must be refused before submission: " + result.Detail);
                    }
        }

        private static void TestAcidMawOptionTransforms()
        {
            var party = new AcidMawParty();
            ProviderPlanningOption option = party.Options.Single(value => value.Provider.Key.CasterUnitId == "ranger");
            var native = new CastEnhancementSnapshot("strategy-fixture", "ranger", "fixture", "Strategy",
                "", CastEnhancementCategory.MetamagicRod, 1, 3, 1, null, requiresNativeCommand: true);
            ProviderPlanningOption animated = CastEnhancementExecutionPolicy.Apply(new[] { native }, option);
            MbbExpect(animated.ExecutionStrategy == CastExecutionStrategy.NativeCommandRequired &&
                animated.NativeTargetForDirectBeneficiary("ranger-pet") == "ranger",
                "A strategy-only copy lost owner routing.");
            ProviderPlanningOption coverage = animated.WithRecipientIdsByAnchor(new Dictionary<string, IEnumerable<string>>
                { { "ranger", new[] { "druid-pet" } } });
            MbbExpect(coverage.ReachableTargetIds.SequenceEqual(new[] { "ranger-pet" }) &&
                coverage.CoveredTargetIdsForAnchor("ranger").SequenceEqual(new[] { "ranger-pet" }) &&
                coverage.NativeTargetForDirectBeneficiary("ranger-pet") == "ranger",
                "A coverage forecast changed the native pet relationship.");
            var share = new ShareCastingModifier(new[] { new ShareCastingModifier.ShareCapability("ranger", "reservoir",
                1, 1, new[] { AcidMawAbility }, new[] { "book-ranger" }, new[] { "druid-pet" }) });
            ProviderPlanningOption unavailable = party.Option(option.Provider, party.Snapshot.Units,
                true, id => id == "ranger", id => false);
            foreach (ProviderPlanningOption candidate in new[] { option, unavailable })
                MbbExpect(share.Apply(party.Assignment("ranger", "ranger-pet"), candidate).UnavailableReason ==
                    "owner-pet-route-cannot-be-shared", "A share capability cannot replace the owner-to-pet contract.");
        }

        private static void TestAcidMawAdjacentTargeting()
        {
            var dump = new NativeBlueprintDump(GmfOrdinaryAbility, GmfOrdinaryBuff, MbbFirebelly, MbbFirebellyBuff);
            foreach (var sample in new[] { new { Ability = GmfOrdinaryAbility, Unit = "ranger-pet" },
                new { Ability = MbbFirebelly, Unit = "druid" } })
            {
                GmfParty party = GmfDruidParty(dump, sample.Ability, 8, 1, id => id == sample.Unit);
                CastStep explicitStep = GmfConvert(party, GmfCompile(party, new[] { sample.Unit })).Plan.Steps.Single();
                CastStep classicStep = GmfClassicPlan(party, new[] { sample.Unit }).Steps.Single();
                foreach (CastStep step in new[] { explicitStep, classicStep })
                    MbbExpect(!step.MassCast && step.TargetUnitIds.SequenceEqual(new[] { sample.Unit }) &&
                        step.ExpectedRecipientUnitIds.SequenceEqual(new[] { sample.Unit }),
                        "Ordinary personal and direct buffs must preserve the target and recipient identity.");
            }
        }

        private static void TestAcidMawClassicForecast()
        {
            var party = new AcidMawParty();
            BuffPlannerProfile profile = BuffPlannerProfile.CreateDefault("acid-maw-forecast");
            foreach (RoutineProfile routine in profile.Routines.Where(value => value.RoutineId == "long" ||
                value.RoutineId == "short"))
            {
                SourceAssignmentProfile saved = Assignment(party.Ability.Canonical, party.Ability, new[] { "ranger-pet" });
                saved.CastingAssignments[0].CasterUnitId = "ranger";
                routine.Assignments.Add(saved);
            }
            SequentialForecastPlanner.Result forecast = SequentialForecastPlanner.Compute(profile, new[] { "long", "short" },
                party.Snapshot, GmfLive(), party.Effects, party.Options, null);
            AssertAcidMawStep(forecast.Occurrences[0].Plan.Steps.Single(), "ranger", "ranger-pet");
            CastPlan next = forecast.Occurrences[1].Plan;
            MbbExpect(next.Steps.Count == 0 && next.Outcomes.Single().UnitId == "ranger-pet" &&
                next.Outcomes.Single().Kind == TargetOutcomeKind.SkippedAlreadyActive,
                "The second routine should forecast the pet already covered, observed " +
                next.Outcomes.Single().Kind + ": " + next.Outcomes.Single().Reason);
        }

        private static void TestAcidMawQueuedCommand()
        {
            var party = new AcidMawParty();
            var world = new AcidMawWorld(party.Blueprint, "ranger", AcidMawApplication.Fresh);
            CastStep step = party.Classic("ranger", "ranger-pet").Steps.Single();
            MbbExpect(world.RouteRefusal(step) == null, "The original pet must be eligible at queue admission.");

            // Native command construction and queue ticking depend on Unity.
            // Run the production action override on the detached instance.
            var command = GmfDetached<KingmakerOwnerPetCommand>();
            GmfSet(command, "_validateRoute", (Func<string>)(() => world.RouteRefusal(step)));
            world.ReplacePet();
            var action = typeof(KingmakerOwnerPetCommand).GetMethod("OnAction", BindingFlags.Instance | BindingFlags.NonPublic);
            var result = (UnitCommand.ResultType)action.Invoke(command, null);
            MbbExpect(result == UnitCommand.ResultType.Fail && command.RouteRefusal == "owner-pet-recipient-unavailable",
                "The native action should stop before casting or spending when the pet changes after queue admission.");
        }

        private static void TestAcidMawPersistence()
        {
            var party = new AcidMawParty();
            const string owner = "ranger", pet = "ranger-pet";
            var assignment = party.Assignment(owner, pet);
            var document = CastingDocument(assignment);
            var repository = new CastingPlanRepository(Path.Combine(_protocolEvidenceRoot, "acid-maw-profile"));
            repository.Save(CastingPlanProfile.FromDocument(document));
            CastingPlanLoadResult loaded = repository.Load(document.CampaignId);
            MbbExpect(loaded.Status == CastingPlanLoadStatus.Loaded, "The saved pet assignment did not load.");
            PlannedCasting saved = loaded.Profile.ToDocument().Castings.Single();
            MbbExpect(saved.DirectTargetUnitId == pet && saved.CasterUnitId == owner && saved.Ability.Equals(assignment.Ability),
                "Loading changed the authored caster, companion or source.");
            ExplicitCastingPlan fixedPlan = party.Compile(saved);
            ExplicitStepConversion fixedProjection = party.Convert(fixedPlan);
            AssertAcidMawStep(fixedProjection.Plan.Steps.Single(), owner, pet);
            var step = JObject.Parse(fixedProjection.CanonicalContract)["steps"].Single();
            MbbExpect((string)step["targetUnitIds"].Single() == owner &&
                (string)step["expectedRecipientUnitIds"].Single() == pet, "The canonical projection lost the route.");

            ProviderSnapshot provider = party.Provider(owner);
            var previousOptions = new[] { new ProviderPlanningOption(provider, new[] { pet }, new[] { pet },
                provider.EffectiveCasterLevel, provider.ExpectedDurationRounds, CastExecutionStrategy.DirectRuleCast,
                "ordinary-direct-rule-cast") };
            ExplicitCastingPlan oldPlan = party.Compile(saved, options: previousOptions);
            ExplicitStepConversion oldProjection = party.Convert(oldPlan, previousOptions);
            MbbExpect(oldProjection.Plan.Steps.Single().TargetUnitIds.Single() == pet &&
                oldProjection.ProjectionId != fixedProjection.ProjectionId, "The native target must change the projection hash.");
            var review = new CastingReviewCoordinator();
            review.RestoreAccepted("long", CastingPlanSignature.For(oldPlan, "long").Digest);
            MbbExpect(review.TrySubmit("long", CastingPlanSignature.For(oldPlan, "long")).Allowed &&
                !review.TrySubmit("long", CastingPlanSignature.For(fixedPlan, "long")).Allowed,
                "Acceptance for the old pet-targeted cast must not transfer to the owner-targeted cast.");
        }
    }
}
