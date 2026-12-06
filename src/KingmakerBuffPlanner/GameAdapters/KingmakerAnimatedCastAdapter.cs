using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Blueprints;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using Kingmaker.UnitLogic.Abilities.Components;
using Kingmaker.UnitLogic.Commands;
using Kingmaker.UnitLogic.Commands.Base;
using Kingmaker.UnitLogic.Parts;
using Kingmaker.Utility;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Effects;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Execution;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.GameAdapters
{
    internal sealed class KingmakerAnimatedCastAdapter : ICastRuntimeAdapter, ICastEnhancementRuntimeAdapter
    {
        public bool IsInCombat
        {
            get { return Game.Instance != null && Game.Instance.Player != null && Game.Instance.Player.IsInCombat; }
        }

        public CastRuntimeValidation Validate(CastStep step)
        {
            CastRuntimeValidation common = ValidateSource(step, false);
            if (!common.Valid) return common;
            ResolvedCast resolved;
            string reason;
            if (!TryResolve(step, out resolved, out reason))
                return CastRuntimeValidation.Fail(reason);
            AbilityEffectStickyTouch sticky = resolved.Ability.Blueprint == null
                ? null : resolved.Ability.Blueprint.StickyTouch;
            if (sticky == null)
                return CanTarget(resolved.Ability, resolved.Target)
                    ? CastRuntimeValidation.Pass()
                    : CastRuntimeValidation.Fail("target-invalid");

            if (KingmakerStickyTouchCastAdapter.HasHeldTouch(
                    resolved.Caster, null))
                return CastRuntimeValidation.Fail(
                    "sticky-touch-held-charge-already-active");
            BlueprintAbility delivery = sticky.TouchDeliveryAbility;
            if (delivery != null &&
                KingmakerStickyTouchCastAdapter.FindDeliveryCommand(
                    resolved.Caster, delivery, null) != null)
                return CastRuntimeValidation.Fail(
                    "sticky-delivery-command-already-active");
            CastExecutionCapability capability =
                KingmakerStickyTouchCastAdapter.Classify(
                    resolved.Ability.Blueprint);
            if (capability.Strategy ==
                CastExecutionStrategy.StickyTouchDeliveryRuleCast)
            {
                StickyTouchCastResolution resolution;
                if (!KingmakerStickyTouchCastAdapter.TryCreateDelivery(
                        resolved.Ability, out resolution, out reason))
                    return CastRuntimeValidation.Fail(
                        "sticky-delivery-resolution:" + reason);
                if (!CanTarget(resolution.ExecutionAbility, resolved.Target))
                    return CastRuntimeValidation.Fail(
                        "sticky-delivery-target-invalid");
            }
            if (!CanTarget(resolved.Ability, resolved.Target))
                return CastRuntimeValidation.Fail("carrier-target-invalid");
            return CastRuntimeValidation.Pass();
        }

        internal CastRuntimeValidation ValidateSource(CastStep step,
            bool validateTarget)
        {
            if (step == null) throw new ArgumentNullException("step");
            ResolvedCast resolved;
            string reason;
            if (!TryResolve(step, out resolved, out reason)) return CastRuntimeValidation.Fail(reason);
            return ValidateResolvedSource(step, resolved, validateTarget);
        }

        internal static CastRuntimeValidation ValidateResolvedSource(CastStep step,
            ResolvedCast resolved, bool validateTarget)
        {
            string routeRefusal = KingmakerOwnerPetCast.Validate(step, resolved.Ability, resolved.Caster, resolved.Target);
            if (routeRefusal != null) return CastRuntimeValidation.Fail(routeRefusal);
            string countRefusal = AvailableCountJudgement.BeforeSubmission(step.Reservation,
                SafeAvailableCount(resolved.Ability));
            if (countRefusal != null) return CastRuntimeValidation.Fail(countRefusal);
            if (resolved.Caster.Descriptor == null || resolved.Caster.Descriptor.State == null ||
                resolved.Caster.Descriptor.State.IsDead || !resolved.Caster.Descriptor.State.IsConscious)
                return CastRuntimeValidation.Fail("caster-incapacitated");
            // The cast command's own guard (IsAvailable: the spellbook can
            // spend it and the caster can cast it); IsAvailableForCast alone
            // passed a spellbook cantrip the command then failed.
            if (!resolved.Ability.IsAvailable) return CastRuntimeValidation.Fail("ability-unavailable");
            if (!MaterialComponentAvailability.IsSatisfied(
                resolved.Ability.RequireMaterialComponent,
                () => resolved.Ability.HasEnoughMaterialComponent))
                return CastRuntimeValidation.Fail("material-component-unavailable");
            if (validateTarget && !CanTarget(resolved.Ability,
                    resolved.Target))
                return CastRuntimeValidation.Fail("target-invalid");
            return CastRuntimeValidation.Pass();
        }

        public CastEnhancementPreparation PrepareEnhancements(CastStep step)
        {
            return new KingmakerCastEnhancementAdapter().Prepare(step);
        }

        public IAnimatedCastOperation StartAnimated(CastStep step)
        {
            ResolvedCast resolved;
            string reason;
            if (!TryResolve(step, out resolved, out reason))
                throw new InvalidOperationException(reason);
            CastRuntimeValidation finalValidation = ValidateResolvedSource(step, resolved, true);
            if (!finalValidation.Valid) throw new InvalidOperationException(finalValidation.Reason);
            AbilityEffectStickyTouch sticky = resolved.Ability.Blueprint == null
                ? null : resolved.Ability.Blueprint.StickyTouch;
            BlueprintAbility delivery = sticky == null
                ? null : sticky.TouchDeliveryAbility;
            if (sticky != null &&
                KingmakerStickyTouchCastAdapter.HasHeldTouch(
                    resolved.Caster, null))
                throw new InvalidOperationException(
                    "sticky-touch-held-charge-already-active");
            UnitCommand command = step.HasRedirectedDirectTarget
                ? new KingmakerOwnerPetCommand(resolved.Ability, resolved.Target,
                    () => KingmakerOwnerPetCast.Validate(step, resolved.Ability, resolved.Caster, resolved.Target))
                : UnitUseAbility.CreateCastCommand(resolved.Ability, resolved.Target);
            if (command == null) throw new InvalidOperationException("Kingmaker returned no cast command.");
            // Final review A3: the read before submission that confirmation
            // is judged against; without it nothing is queued.
            string baselineFailure;
            EffectBaseline baseline = KingmakerEffectInstanceReader.ReadBaseline(step, out baselineFailure);
            if (baseline == null)
                throw new InvalidOperationException("effect-baseline-unreadable:" + baselineFailure);
            int? availableBefore = SafeAvailableCount(resolved.Ability);
            int? resourceBefore = KingmakerFactResources.RawResourceAmount(resolved.Ability);
            string countRefusal = AvailableCountJudgement.BeforeSubmission(step.Reservation, availableBefore);
            if (countRefusal != null) throw new InvalidOperationException(countRefusal);
            UnitCommand previousCommand = resolved.Caster.Commands.PreviousCommand;
            IList<KeyValuePair<string, bool>> preparedBefore =
                ReadPreparedAvailability(resolved.Caster, step.Provider);
            List<PreparedSlotCandidate> preparedCandidates = ReadPreparedCandidates(resolved.Caster, step.Provider);
            if (!KingmakerOwnerPetCast.TrySubmit(step, resolved.Ability, resolved.Caster, resolved.Target,
                    () =>
                    {
                        resolved.Caster.Commands.AddToQueue(command);
                    }, out reason))
                throw new InvalidOperationException(reason);
            return new KingmakerAnimatedOperation(command, step,
                resolved.Caster, resolved.Target, resolved.Ability,
                delivery, previousCommand, availableBefore, resolved.Resolution, baseline,
                preparedBefore, resourceBefore, preparedCandidates);
        }

        internal static bool TryResolve(CastStep step, out ResolvedCast resolved, out string reason)
        {
            resolved = null;
            reason = string.Empty;
            if (Game.Instance == null || Game.Instance.Player == null)
                return Fail("player-state-unavailable", out reason);
            Dictionary<string, UnitEntityData> units = CollectUnits();
            UnitEntityData caster;
            if (!units.TryGetValue(step.Provider.CasterUnitId, out caster))
                return Fail("caster-not-in-party", out reason);
            string targetId = step.MassCast
                ? step.AnchorUnitId
                : step.TargetUnitIds.FirstOrDefault();
            UnitEntityData target;
            if (string.IsNullOrEmpty(targetId) || !units.TryGetValue(targetId, out target))
                return Fail("target-not-in-party", out reason);
            string resolution;
            string refusal;
            AbilityData ability = ResolveAbility(caster, step.Provider, step.Reservation,
                out resolution, out refusal, false, step.RequiredItemSelector);
            if (ability == null) return Fail(refusal ?? "provider-ability-not-found", out reason);
            resolved = new ResolvedCast(caster, ability, new TargetWrapper(target)) { Resolution = resolution };
            return true;
        }

        internal static AbilityData ResolveAbility(UnitEntityData caster, ProviderKey provider)
        {
            string resolution;
            string refusal;
            return ResolveAbility(caster, provider, null, out resolution, out refusal);
        }

        // The step's own source, by its reservation (review A2): what a probe
        // observes is what the step casts. Observation reads a reserved
        // prepared slot even after the cast consumed it (review N3: a
        // consumed slot is still the source); execution needs it available.
        internal static AbilityData ResolveAbility(UnitEntityData caster, CastStep step)
        {
            string resolution;
            string refusal;
            return ResolveAbility(caster, step.Provider, step.Reservation, out resolution, out refusal, true,
                step.RequiredItemSelector);
        }

        // resolution: how the authored provider became the ability data the
        // game casts (provenance for the evidence); refusal: why it cannot,
        // when that is more than "not found".
        private static AbilityData ResolveAbility(
            UnitEntityData caster,
            ProviderKey provider,
            ResourceReservation reservation,
            out string resolution,
            out string refusal,
            bool forObservation = false,
            string requiredItemSelector = null)
        {
            resolution = null;
            refusal = null;
            IReadOnlyList<string> reservedTokenIds = reservation == null ? null : reservation.TokenIds;
            if (provider.Ability.SourceKind == SourceKind.Spellbook)
            {
                List<Spellbook> ownedBooks = caster.Descriptor.Spellbooks.Where(b => b != null &&
                    b.Blueprint != null).ToList();
                Spellbook book = ownedBooks.FirstOrDefault(b => b != null &&
                    b.Blueprint != null && b.Blueprint.AssetGuid == provider.SpellbookGuid);
                if (book == null || !new KingmakerSpellbookRoleAdapter().IsIncluded(book, ownedBooks))
                    return null;
                // A level-0 entry is cast at will through the cantrip ability
                // the class grants, exactly as the game's action bar casts
                // it; the entry itself needs a level-0 slot the book lacks.
                // The step's reservation decides the route (review A2): a
                // free casting is never paid from a slot, and a paid one never
                // turns free.
                CantripRoute route = AtWillCantripChoice.Route(provider.SourceInstanceId == AtWillSourceInstance,
                    reservation == null ? (bool?)null : reservation.Unlimited);
                if (route == CantripRoute.Refused)
                {
                    refusal = AtWillCantripChoice.FreeReservationRefusal;
                    return null;
                }
                if (route == CantripRoute.AtWillOnly || route == CantripRoute.AtWillThenSlot)
                {
                    string atWillProvenance;
                    AbilityData atWill = KingmakerAtWillCantrips.Resolve(caster, provider.Ability,
                        book.CasterLevel, out refusal, out atWillProvenance);
                    if (atWill != null)
                    {
                        // Provenance (re-review): the chosen class ability, its
                        // caster level, how many at-will abilities qualified and
                        // the pool the plan reserved.
                        resolution = "at-will-cantrip-ability;authored=spellbook:" + provider.SpellbookGuid +
                            "/level-0;cast=" + KingmakerStickyTouchCastAdapter.Identity(atWill) + ";" +
                            atWillProvenance + ";pool=" + (reservation == null ? "unreserved" : reservation.PoolKey);
                        return atWill;
                    }
                    // Ambiguous at-will abilities are refused, never guessed
                    // and never replaced by the slot-bound spellbook entry.
                    if (refusal != null) return null;
                    if (route == CantripRoute.AtWillOnly)
                    {
                        refusal = AtWillCantripChoice.MissingRefusal;
                        return null;
                    }
                }
                if (reservedTokenIds != null && reservedTokenIds.Count != 0)
                {
                    if (forObservation)
                    {
                        foreach (SpellSlot slot in book.GetAllMemorizedSpells().Where(s => s != null &&
                            s.Spell != null && s.IsMainSlot && reservedTokenIds.Contains(SlotId(s))))
                        {
                            AbilityData match = KingmakerAbilityVariants.Resolve(
                                slot.Spell, provider.Ability);
                            if (match != null)
                            {
                                resolution = "reserved-memorized-slot:" + SlotId(slot);
                                return match;
                            }
                        }
                        return null;
                    }
                    Dictionary<string, AbilityData> matches;
                    List<PreparedSlotCandidate> candidates = PreparedCandidates(book, provider, out matches);
                    string chosen = PreparedSlotChoice.Choose(reservedTokenIds,
                        reservation.EarlierConfirmedTokenIds, candidates, out resolution, out refusal);
                    return chosen == null ? null : matches[chosen];
                }
                foreach (SpellSlot slot in book.GetAllMemorizedSpells().Where(s => s != null &&
                    s.Spell != null && s.IsMainSlot))
                {
                    AbilityData match = KingmakerAbilityVariants.Resolve(
                        slot.Spell, provider.Ability);
                    if (match != null)
                    {
                        resolution = "memorized-slot:" + SlotId(slot);
                        return match;
                    }
                }
                AbilityData known = ResolveSource(
                    book.GetAllKnownSpells(), provider);
                if (known != null)
                {
                    resolution = "known-spell:spellbook:" + provider.SpellbookGuid;
                    return known;
                }
                for (int level = 0; level <= book.MaxSpellLevel; level++)
                {
                    AbilityData custom = ResolveSource(
                        book.GetCustomSpells(level), provider);
                    if (custom != null)
                    {
                        resolution = "custom-spell:spellbook:" + provider.SpellbookGuid;
                        return custom;
                    }
                }
                return null;
            }
            if (provider.Ability.SourceKind == SourceKind.Item ||
                provider.Ability.SourceKind == SourceKind.AbilityResource ||
                provider.Ability.SourceKind == SourceKind.Fact)
            {
                // Review A3: an owned ability of the provider's own kind (free
                // or resource-bound) and, for a step, exactly its reserved
                // pool, priced as discovery prices it; never one of another
                // cost. Equivalent sources are counted in the provenance.
                var candidates = new List<KeyValuePair<FactSourceCandidate, AbilityData>>();
                var bindingRefusals = new List<string>();
                int index = 0;
                // In discovery's own order (by blueprint, stable), so the
                // first of equivalent sources is the one discovery priced.
                foreach (Ability fact in caster.Descriptor.Abilities.Enumerable
                    .Where(value => value != null && value.Data != null && value.Data.Blueprint != null)
                    .OrderBy(value => value.Blueprint.AssetGuid, StringComparer.Ordinal))
                {
                    index++;
                    // Cheap filter first: only the authored ability or its
                    // parent can match (re-review: no variant expansion of
                    // unrelated abilities).
                    BlueprintAbility blueprint = fact.Data.Blueprint;
                    if (blueprint.AssetGuid != provider.Ability.BaseAbilityGuid &&
                        (blueprint.Parent == null || blueprint.Parent.AssetGuid != provider.Ability.BaseAbilityGuid))
                        continue;
                    KingmakerAbilitySelection selection = KingmakerAbilityVariants.ResolveSelection(
                        fact.Data, provider.Ability);
                    if (selection == null) continue;
                    string bindingRefusal = KingmakerFactResources.ValidateBinding(caster.UniqueId,
                        selection.Source, selection.Concrete, provider, reservation, requiredItemSelector);
                    if (bindingRefusal != null) { bindingRefusals.Add(bindingRefusal); continue; }
                    KingmakerFactResource resource;
                    string resourceRefusal;
                    if (!KingmakerFactResources.TryRead(caster.UniqueId, selection.Source,
                            selection.Concrete, out resource, out resourceRefusal))
                    { bindingRefusals.Add(resourceRefusal); continue; }
                    string poolKey = resource.Pool.PoolKey;
                    candidates.Add(new KeyValuePair<FactSourceCandidate, AbilityData>(
                        new FactSourceCandidate(blueprint.AssetGuid + "#" + index,
                            SafeSpellbookBound(fact.Data), resource.Kind == SourceKind.AbilityResource, poolKey,
                            SafeCasterLevel(selection.Concrete)),
                        selection.Concrete));
                }
                int equivalents;
                FactSourceCandidate chosen = FactSourceChoice.Choose(candidates.Select(pair => pair.Key),
                    provider.Ability.SourceKind == SourceKind.AbilityResource,
                    reservation == null ? null : reservation.PoolKey, out equivalents, out refusal);
                if (chosen == null)
                {
                    if (bindingRefusals.Count != 0)
                        refusal += ";binding-refusals=" + string.Join(",", bindingRefusals.Distinct().ToArray());
                    return null;
                }
                resolution = "ability:" + provider.Ability.SourceKind + ";pool=" + chosen.PoolKey +
                    ";fact=" + chosen.Identity + ";cl=" + chosen.CasterLevel + ";equivalent-sources=" + equivalents;
                return candidates.First(pair => ReferenceEquals(pair.Key, chosen)).Value;
            }
            return null;
        }

        internal const string AtWillSourceInstance = "level-0|heighten-0";

        private static bool SafeSpellbookBound(AbilityData data)
        {
            try { return data.Spellbook != null; }
            catch (Exception) { return true; }
        }

        private static int SafeCasterLevel(AbilityData data)
        {
            try { return data.CalculateParams().CasterLevel; }
            catch (Exception) { return -1; }
        }

        private static bool SourceInstanceMatches(AbilityData data, string sourceInstance)
        {
            int heighten = data.MetamagicData == null ? 0 : data.MetamagicData.HeightenLevel;
            return sourceInstance == "level-" + data.SpellLevel + "|heighten-" + heighten;
        }

        private static AbilityData ResolveSource(
            IEnumerable<AbilityData> sources, ProviderKey provider)
        {
            foreach (AbilityData source in sources ?? new AbilityData[0])
            {
                AbilityData match = KingmakerAbilityVariants.Resolve(
                    source, provider.Ability);
                if (match != null &&
                    SourceInstanceMatches(match, provider.SourceInstanceId))
                    return match;
            }
            return null;
        }

        internal static Dictionary<string, UnitEntityData> CollectUnits()
        {
            var units = new Dictionary<string, UnitEntityData>(StringComparer.Ordinal);
            foreach (UnitEntityData unit in Game.Instance.Player.Party ?? new List<UnitEntityData>())
            {
                if (unit == null || string.IsNullOrWhiteSpace(unit.UniqueId)) continue;
                units[unit.UniqueId] = unit;
                UnitEntityData pet = unit.Descriptor == null ? null : unit.Descriptor.Pet;
                if (pet != null && !string.IsNullOrWhiteSpace(pet.UniqueId)) units[pet.UniqueId] = pet;
            }
            return units;
        }

        // Review N3: every memorized main slot of the provider's spellbook as
        // an observation view - including consumed (unavailable) slots -
        // for reading EXACTLY the reserved source after a cast.
        internal static List<ProbeSlotView> ObserveSpellbookSlots(UnitEntityData caster, ProviderKey provider)
        {
            var views = new List<ProbeSlotView>();
            if (provider.Ability.SourceKind != SourceKind.Spellbook) return views;
            Spellbook book = caster.Descriptor.Spellbooks.FirstOrDefault(b => b != null &&
                b.Blueprint != null && b.Blueprint.AssetGuid == provider.SpellbookGuid);
            if (book == null) return views;
            foreach (SpellSlot slot in book.GetAllMemorizedSpells().Where(s => s != null))
                views.Add(new ProbeSlotView(SlotId(slot), slot.Available, slot.IsMainSlot,
                    slot.Spell != null &&
                    KingmakerAbilityVariants.Resolve(slot.Spell, provider.Ability) != null));
            return views;
        }

        // Every memorized slot of the book, in the game's own list order, with
        // the preparation the game's spend treats it as. Spellbook.Spend
        // (SpendInternal, installed 2.1.7b) walks a level's slots from the
        // last one back and spends the first available slot whose spell
        // Equals the cast AbilityData - it takes no slot - so slots of one
        // EquivalenceKey are interchangeable to it.
        private static List<PreparedSlotCandidate> PreparedCandidates(Spellbook book,
            ProviderKey provider, out Dictionary<string, AbilityData> matches)
        {
            matches = new Dictionary<string, AbilityData>(StringComparer.Ordinal);
            var candidates = new List<PreparedSlotCandidate>();
            var representatives = new List<SpellSlot>();
            foreach (SpellSlot slot in book.GetAllMemorizedSpells().Where(s => s != null && s.Spell != null))
            {
                int preparation = representatives.FindIndex(other => SameNativePreparation(other, slot));
                if (preparation < 0)
                {
                    representatives.Add(slot);
                    preparation = representatives.Count - 1;
                }
                AbilityData match = KingmakerAbilityVariants.Resolve(slot.Spell, provider.Ability);
                string id = SlotId(slot);
                if (match != null && !matches.ContainsKey(id)) matches[id] = match;
                candidates.Add(new PreparedSlotCandidate(id, slot.Available, slot.IsMainSlot,
                    match != null, "preparation-" + preparation,
                    (slot.LinkedSlots ?? new SpellSlot[0]).Where(s => s != null).Select(SlotId)));
            }
            return candidates;
        }

        private static bool SameNativePreparation(SpellSlot left, SpellSlot right)
        {
            return left.SpellLevel == right.SpellLevel && left.Type == right.Type &&
                left.IsOpposition == right.IsOpposition && left.BusySlotsCount == right.BusySlotsCount &&
                left.Spell != null && left.Spell.Equals(right.Spell);
        }

        // Read-only native spend evidence: every memorized slot of the
        // step's book and whether it is available, in the game's order.
        // Every memorized slot with a spell, with its links and whether it
        // matches the provider, as the slot resolver reads them; null for a
        // spontaneous book or when unread. Read before and after a cast to
        // judge PreparedSpendEvidence.SinglePreparationSpent.
        internal static List<PreparedSlotCandidate> ReadPreparedCandidates(
            UnitEntityData caster, ProviderKey provider)
        {
            try
            {
                if (caster == null || provider == null ||
                    provider.Ability.SourceKind != SourceKind.Spellbook) return null;
                Spellbook book = caster.Descriptor.Spellbooks.FirstOrDefault(b => b != null &&
                    b.Blueprint != null && b.Blueprint.AssetGuid == provider.SpellbookGuid);
                if (book == null || book.Blueprint.Spontaneous) return null;
                Dictionary<string, AbilityData> matches;
                return PreparedCandidates(book, provider, out matches);
            }
            catch (Exception) { return null; }
        }

        internal static bool? SinglePreparationSpent(List<PreparedSlotCandidate> before,
            UnitEntityData caster, CastStep step)
        {
            if (before == null) return null;
            List<PreparedSlotCandidate> after = ReadPreparedCandidates(caster, step.Provider);
            return after != null && PreparedSpendEvidence.SinglePreparationSpent(before,
                after.Select(slot => new KeyValuePair<string, bool>(slot.SlotId, slot.Available)).ToList(),
                step.Reservation.Units);
        }

        internal static IList<KeyValuePair<string, bool>> ReadPreparedAvailability(
            UnitEntityData caster, ProviderKey provider)
        {
            try
            {
                if (caster == null || provider == null ||
                    provider.Ability.SourceKind != SourceKind.Spellbook) return null;
                Spellbook book = caster.Descriptor.Spellbooks.FirstOrDefault(b => b != null &&
                    b.Blueprint != null && b.Blueprint.AssetGuid == provider.SpellbookGuid);
                if (book == null || book.Blueprint.Spontaneous) return null;
                return book.GetAllMemorizedSpells().Where(s => s != null)
                    .Select(s => new KeyValuePair<string, bool>(SlotId(s), s.Available)).ToList();
            }
            catch (Exception) { return null; }
        }

        private static string SlotId(SpellSlot slot)
        {
            return PreparedSlotIds.Format(slot.SpellLevel, (int)slot.Type, slot.Index);
        }

        private static bool Fail(string value, out string reason)
        {
            reason = value;
            return false;
        }

        // Null when unread (review A7); the game's own -1 means unlimited.
        internal static int? SafeAvailableCount(AbilityData ability)
        {
            try { return ability == null ? (int?)null : ability.GetAvailableForCastCount(); }
            catch (Exception) { return null; }
        }

        internal static bool CanTarget(AbilityData ability, TargetWrapper target)
        {
            try { return ability != null && target != null && ability.CanTarget(target); }
            catch (Exception) { return false; }
        }

        internal static string ExpectedEffectIds(EffectExpression expression)
        {
            var ids = new SortedSet<string>(StringComparer.Ordinal);
            CollectEffectIds(expression, ids);
            return string.Join(",", ids.ToArray());
        }

        private static void CollectEffectIds(EffectExpression expression, ISet<string> ids)
        {
            var leaf = expression as EffectLeafExpression;
            if (leaf != null) { ids.Add(leaf.EffectId); return; }
            var sequence = expression as SequenceEffectExpression;
            if (sequence != null)
            {
                foreach (EffectExpression child in sequence.Children) CollectEffectIds(child, ids);
                return;
            }
            var conditional = expression as ConditionalEffectExpression;
            if (conditional != null)
            {
                CollectEffectIds(conditional.WhenTrue, ids);
                CollectEffectIds(conditional.WhenFalse, ids);
                return;
            }
            var targeted = expression as TargetedEffectExpression;
            if (targeted != null) { CollectEffectIds(targeted.Child, ids); return; }
            var referenced = expression as ReferencedAbilityExpression;
            if (referenced != null) CollectEffectIds(referenced.Child, ids);
        }

        internal sealed class ResolvedCast
        {
            internal ResolvedCast(UnitEntityData caster, AbilityData ability, TargetWrapper target)
            {
                Caster = caster;
                Ability = ability;
                Target = target;
            }
            internal UnitEntityData Caster;
            internal AbilityData Ability;
            internal TargetWrapper Target;
            // How the authored provider became this ability (provenance).
            internal string Resolution;
        }

        private sealed class KingmakerAnimatedOperation : IAnimatedCastOperation, ICastEffectEvidence,
            IAvailableCountEvidence
        {
            private readonly UnitCommand _carrierCommand;
            private readonly CastStep _step;
            private readonly UnitEntityData _caster;
            private readonly TargetWrapper _target;
            private readonly AbilityData _sourceAbility;
            private readonly BlueprintAbility _deliveryBlueprint;
            private readonly UnitCommand _previousCommandAtStart;
            private readonly int? _availableBefore;
            private readonly int? _resourceBefore;
            private readonly List<PreparedSlotCandidate> _preparedCandidates;
            private readonly string _resolution;
            private readonly EffectBaseline _baseline;
            private readonly AnimatedStickyTouchLifecycle _stickyLifecycle;
            private readonly IList<KeyValuePair<string, bool>> _preparedBefore;
            private int _postCompletionFrames;
            private int _pollFrames;
            private bool? _observed;
            private bool _timedOut;
            private bool _disposed;
            private UnitUseAbility _deliveryCommand;
            private AnimatedStickyTouchLifecycleDecision _stickyDecision;

            internal KingmakerAnimatedOperation(UnitCommand command, CastStep step,
                UnitEntityData caster, TargetWrapper target,
                AbilityData sourceAbility,
                BlueprintAbility deliveryBlueprint,
                UnitCommand previousCommandAtStart, int? availableBefore, string resolution,
                EffectBaseline baseline, IList<KeyValuePair<string, bool>> preparedBefore,
                int? resourceBefore = null, List<PreparedSlotCandidate> preparedCandidates = null)
            {
                _resourceBefore = resourceBefore;
                _preparedCandidates = preparedCandidates;
                _preparedBefore = preparedBefore;
                _resolution = resolution ?? "unrecorded";
                _baseline = baseline;
                _carrierCommand = command;
                _step = step;
                _caster = caster;
                _target = target;
                _sourceAbility = sourceAbility;
                _deliveryBlueprint = deliveryBlueprint;
                _previousCommandAtStart = previousCommandAtStart;
                _availableBefore = availableBefore;
                if (_deliveryBlueprint != null)
                    _stickyLifecycle = new AnimatedStickyTouchLifecycle(3600);
            }

            public bool IsCompleted
            {
                get
                {
                    // H1/H2 (0.6.11 review): the executor judges only after the
                    // command ends; each running poll records what this
                    // attempt applied, before a short-lived application expires.
                    if (_observed != true) KingmakerEffectInstanceReader.RecordProgress(_step, _baseline);
                    if (_stickyLifecycle != null)
                    {
                        CaptureDeliveryCommand();
                        _stickyDecision = _stickyLifecycle.Observe(
                            StickySnapshot());
                        _timedOut = _stickyDecision.TimedOut;
                        return _stickyDecision.Complete;
                    }
                    if (++_pollFrames >= 3600 &&
                        !_carrierCommand.IsFinished)
                    {
                        _timedOut = true;
                        return true;
                    }
                    if (!_carrierCommand.IsFinished) return false;
                    if (_carrierCommand.Result !=
                        UnitCommand.ResultType.Success) return true;
                    if (EffectsObserved) return true;
                    return ++_postCompletionFrames >= 12;
                }
            }

            public bool IsStarted { get { return _carrierCommand.IsStarted; } }
            public bool TimedOut { get { return _timedOut; } }
            public bool Succeeded
            {
                get
                {
                    return _stickyLifecycle == null
                        ? _carrierCommand.Result ==
                            UnitCommand.ResultType.Success
                        : _stickyDecision != null &&
                            _stickyDecision.Succeeded;
                }
            }
            public bool ResourceSpent
            {
                get { return AvailableCountJudgement.Spent(_availableBefore, SafeAvailableCount(_sourceAbility)); }
            }
            public int? AvailableBefore { get { return _availableBefore; } }
            public int? AvailableAfter { get { return SafeAvailableCount(_sourceAbility); } }
            public int? ResourceBefore { get { return _resourceBefore; } }
            public int? ResourceAfter { get { return KingmakerFactResources.RawResourceAmount(_sourceAbility); } }
            public bool? SinglePreparationSpent
            {
                get { return KingmakerAnimatedCastAdapter.SinglePreparationSpent(_preparedCandidates, _caster, _step); }
            }
            // Review A7: a free casting must read unlimited and unchanged; a
            // finite one must read both of its counts (re-review).
            public string ResourceCountViolation
            {
                get
                {
                    return AvailableCountJudgement.Violation(_step.Reservation, _availableBefore,
                        SafeAvailableCount(_sourceAbility));
                }
            }
            // Final review A3: only an instance this attempt put there
            // confirms, judged against the read taken before the command was
            // queued; presence alone never does, and an empty recipient set
            // confirms nothing (A2).
            public bool EffectsObserved
            {
                get
                {
                    if (_observed == true) return true;
                    bool observed = KingmakerEffectInstanceReader.AppliedByThisAttempt(_step, _baseline);
                    if (observed) _observed = true;
                    return observed;
                }
            }
            public bool HasResidualDeliveryState
            {
                get
                {
                    if (_deliveryBlueprint == null) return false;
                    bool held = KingmakerStickyTouchCastAdapter.HasHeldTouch(
                        _caster, _deliveryBlueprint);
                    UnitUseAbility active =
                        KingmakerStickyTouchCastAdapter.FindDeliveryCommand(
                            _caster, _deliveryBlueprint, null);
                    return held || active != null ||
                        (_deliveryCommand != null &&
                            !_deliveryCommand.IsFinished);
                }
            }
            public string DescribeEffectEvidence(CastStep step)
            {
                return KingmakerEffectInstanceReader.Describe(_step, _baseline);
            }

            public string Detail
            {
                get
                {
                    var ownerPet = _carrierCommand as KingmakerOwnerPetCommand;
                    return "original-command-start:" +
                        _carrierCommand.IsStarted +
                        ";original-command-end:" +
                        _carrierCommand.IsFinished +
                        ";original-command-result:" +
                        _carrierCommand.Result +
                        (ownerPet == null || ownerPet.RouteRefusal == null ? string.Empty :
                            ";owner-pet-command-refused:" + ownerPet.RouteRefusal) +
                        ";delivery-command-identified:" +
                        (_deliveryCommand != null) +
                        ";delivery-command-start:" +
                        (_deliveryCommand != null &&
                            _deliveryCommand.IsStarted) +
                        ";delivery-command-end:" +
                        (_deliveryCommand != null &&
                            _deliveryCommand.IsFinished) +
                        ";delivery-command-result:" +
                        (_deliveryCommand == null ? "none" :
                            _deliveryCommand.Result.ToString()) +
                        ";held-touch:" +
                        (_deliveryBlueprint != null &&
                            KingmakerStickyTouchCastAdapter.HasHeldTouch(
                                _caster, _deliveryBlueprint)) +
                        ";lifecycle:" + (_stickyDecision == null
                            ? "ordinary-or-pending" :
                                _stickyDecision.Detail) +
                        ";timed-out:" + _timedOut +
                        ";available-before:" + AvailableCountJudgement.Format(_availableBefore) +
                        ";available-after:" +
                        AvailableCountJudgement.Format(SafeAvailableCount(_sourceAbility)) +
                        ";carrier-guid:" + (_sourceAbility.Blueprint == null
                            ? "none" : _sourceAbility.Blueprint.AssetGuid) +
                        ";delivery-guid:" + (_deliveryBlueprint == null
                            ? "none" : _deliveryBlueprint.AssetGuid) +
                        ";expected-effects:" + ExpectedEffectIds(_step.ExpectedEffects) +
                        ";resolution:" + _resolution +
                        ";source-ability-data:" + KingmakerStickyTouchCastAdapter.Identity(_sourceAbility) +
                        ";reservation-pool:" + _step.Reservation.PoolKey +
                        ";reservation-unlimited:" + _step.Reservation.Unlimited +
                        ";reservation-native-units:" + _step.Reservation.Units +
                        ";reservation-tokens:" + string.Join(",", _step.Reservation.TokenIds.ToArray()) +
                        ";earlier-confirmed-tokens:" +
                        string.Join(",", _step.Reservation.EarlierConfirmedTokenIds.ToArray()) +
                        ";" + PreparedSpendEvidence.Describe(_preparedBefore,
                            ReadPreparedAvailability(_caster, _step.Provider)) +
                        ";" + KingmakerFactResources.Describe(_sourceAbility) +
                        ";targets:" + string.Join(",",
                            _step.ExpectedRecipientUnitIds.ToArray()) +
                        ";effects-observed:" + EffectsObserved;
                }
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                CaptureDeliveryCommand();
                InterruptIfRunning(_deliveryCommand);
                InterruptIfRunning(_carrierCommand);
                if (_deliveryBlueprint != null)
                    KingmakerStickyTouchCastAdapter.RemoveHeldTouch(
                        _caster, _deliveryBlueprint);
            }

            private AnimatedStickyTouchLifecycleSnapshot StickySnapshot()
            {
                bool selfTarget = _target != null &&
                    _target.Unit == _caster;
                return new AnimatedStickyTouchLifecycleSnapshot(
                    _carrierCommand.IsFinished,
                    _carrierCommand.IsFinished &&
                        _carrierCommand.Result ==
                            UnitCommand.ResultType.Success,
                    !selfTarget,
                    _deliveryCommand != null,
                    _deliveryCommand != null &&
                        _deliveryCommand.IsFinished,
                    _deliveryCommand != null &&
                        _deliveryCommand.IsFinished &&
                        _deliveryCommand.Result ==
                            UnitCommand.ResultType.Success,
                    KingmakerStickyTouchCastAdapter.HasHeldTouch(
                        _caster, _deliveryBlueprint),
                    EffectsObserved);
            }

            private void CaptureDeliveryCommand()
            {
                if (_deliveryCommand != null ||
                    _deliveryBlueprint == null) return;
                UnitUseAbility candidate =
                    KingmakerStickyTouchCastAdapter.FindDeliveryCommand(
                        _caster, _deliveryBlueprint, _target, true);
                if (candidate != null && !object.ReferenceEquals(
                        candidate, _previousCommandAtStart))
                    _deliveryCommand = candidate;
            }

            private static void InterruptIfRunning(UnitCommand command)
            {
                if (command == null || command.IsFinished) return;
                try { command.Interrupt(true); }
                catch (Exception) { }
            }
        }
    }

}
