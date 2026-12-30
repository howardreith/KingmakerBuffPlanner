using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker;
using Kingmaker.Blueprints.Classes.Spells;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.EntitySystem.Persistence;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using KingmakerBuffPlanner.Compatibility;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using KingmakerBuffPlanner.Discovery;
using KingmakerBuffPlanner.Domain.Effects;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Execution;

namespace KingmakerBuffPlanner.GameAdapters
{
    internal sealed class KingmakerPartySnapshotBuilder
    {
        // The game-free admission decisions (discovery gate, pools, provider
        // keys and costs; review R1-F8). This builder only reads live state.
        private readonly PartyProviderAdmission _admission;
        private readonly List<PartySourceDiscoveryTrace> _sourceTraces;
        private readonly List<PartyVariantEligibilityTrace> _variantTraces =
            new List<PartyVariantEligibilityTrace>();
        private readonly List<PartySpellbookRoleTrace> _spellbookRoleTraces =
            new List<PartySpellbookRoleTrace>();
        private int _spellbookCount;
        private string _blessMaterialEvidence = string.Empty;

        internal KingmakerPartySnapshotBuilder(EffectOverrideRegistry overrides = null)
        {
            _admission = new PartyProviderAdmission(new KingmakerBuffSourceDiscovery(overrides));
            _sourceTraces = _admission.Traces;
        }

        internal PartyCatalogDiscoveryDiagnostics Diagnostics { get; private set; }
        internal IDictionary<string, EffectExpression> EffectsBySource
        {
            get { return new Dictionary<string, EffectExpression>(_admission.EffectsBySource, StringComparer.Ordinal); }
        }

        internal PartyProviderSnapshot Build()
        {
            if (Game.Instance == null || Game.Instance.Player == null)
                throw new InvalidOperationException("Kingmaker player state is unavailable.");
            _admission.Clear();
            _variantTraces.Clear();
            _spellbookRoleTraces.Clear();
            _spellbookCount = 0;
            _blessMaterialEvidence = string.Empty;
            var units = CollectUnits(Game.Instance.Player.Party);
            var unitSnapshots = new List<UnitSnapshot>();
            var providers = new List<ProviderSnapshot>();
            var pools = new List<ResourcePoolSnapshot>();
            foreach (UnitEntityData unit in units)
            {
                unitSnapshots.Add(ToUnitSnapshot(unit, units));
                ScanSpellbooks(unit, providers, pools);
                ScanResourceAndFreeAbilities(unit, providers, pools);
            }
            var snapshot = new PartyProviderSnapshot(unitSnapshots, providers, pools);
            Diagnostics = new PartyCatalogDiscoveryDiagnostics(
                units.Count, _spellbookCount, _admission.RawCandidateCount, _admission.BeneficialCandidateCount,
                _admission.EffectsBySource.Count, providers.Count, _sourceTraces,
                _variantTraces, _spellbookRoleTraces, _blessMaterialEvidence);
            return snapshot;
        }

        // Who is in the party now, pets included: the same units Build reads,
        // by ID only. Null while the game is loading or has no party. Cheap
        // enough for a hover; it discovers nothing.
        internal static IReadOnlyList<string> CurrentUnitIds()
        {
            if (Game.Instance == null || Game.Instance.Player == null ||
                (LoadingProcess.Instance != null && LoadingProcess.Instance.IsLoadingInProcess)) return null;
            List<string> ids = CollectUnits(Game.Instance.Player.Party).Select(unit => unit.UniqueId).ToList();
            return ids.Count == 0 ? null : ids;
        }

        private static List<UnitEntityData> CollectUnits(IEnumerable<UnitEntityData> party)
        {
            var result = new Dictionary<string, UnitEntityData>(StringComparer.Ordinal);
            foreach (UnitEntityData unit in party ?? new UnitEntityData[0])
            {
                if (unit == null || string.IsNullOrWhiteSpace(unit.UniqueId)) continue;
                result[unit.UniqueId] = unit;
                UnitEntityData pet = unit.Descriptor == null ? null : unit.Descriptor.Pet;
                if (pet != null && !string.IsNullOrWhiteSpace(pet.UniqueId)) result[pet.UniqueId] = pet;
            }
            return result.Values.OrderBy(u => u.UniqueId, StringComparer.Ordinal).ToList();
        }

        private static UnitSnapshot ToUnitSnapshot(UnitEntityData unit, IEnumerable<UnitEntityData> units)
        {
            UnitEntityData master = units.FirstOrDefault(u => u.Descriptor != null &&
                u.Descriptor.Pet != null && u.Descriptor.Pet.UniqueId == unit.UniqueId);
            bool isPet = unit.Descriptor != null && unit.Descriptor.IsPet;
            return new UnitSnapshot(unit.UniqueId, unit.CharacterName, isPet,
                master == null ? string.Empty : master.UniqueId,
                KingmakerOwnerPetCast.ReadEligibility(unit));
        }

        private void ScanSpellbooks(
            UnitEntityData unit,
            List<ProviderSnapshot> providers,
            List<ResourcePoolSnapshot> pools)
        {
            List<Spellbook> spellbooks = unit.Descriptor.Spellbooks
                .Where(b => b != null && b.Blueprint != null)
                .OrderBy(b => b.Blueprint.AssetGuid, StringComparer.Ordinal).ToList();
            IReadOnlyDictionary<string, SpellbookRoleResolution> roles =
                new KingmakerSpellbookRoleAdapter().Resolve(spellbooks);
            foreach (Spellbook spellbook in spellbooks)
            {
                _spellbookCount++;
                SpellbookRoleResolution role;
                if (!roles.TryGetValue(spellbook.Blueprint.AssetGuid, out role))
                    role = new SpellbookRoleResolution(SpellbookRole.Ambiguous,
                        string.Empty, true, "role-resolution-missing-fail-soft");
                _spellbookRoleTraces.Add(new PartySpellbookRoleTrace(unit.UniqueId,
                    spellbook.Blueprint.AssetGuid, spellbook.Blueprint.Spontaneous,
                    role.Role, role.RelationshipTargetGuid, role.Included, role.Reason));
                if (!role.Included) continue;
                if (spellbook.Blueprint.Spontaneous)
                    ScanSpontaneousSpellbook(unit, spellbook, providers, pools);
                else
                    ScanPreparedSpellbook(unit, spellbook, providers, pools);
            }
        }

        private void ScanSpontaneousSpellbook(
            UnitEntityData unit,
            Spellbook spellbook,
            List<ProviderSnapshot> providers,
            List<ResourcePoolSnapshot> pools)
        {
            for (int level = 0; level <= spellbook.MaxSpellLevel; level++)
            {
                if (level == 0)
                {
                    ScanSpontaneousLevelZero(unit, spellbook, providers, pools);
                    continue;
                }
                ResourcePoolSnapshot levelPool = PartyProviderAdmission.SpontaneousLevelPool(
                    unit.UniqueId, spellbook.Blueprint.AssetGuid, level,
                    spellbook.GetSpontaneousSlots(level), spellbook.GetSpellsPerDay(level));
                string poolKey = levelPool.PoolKey;
                pools.Add(levelPool);
                foreach (KingmakerAbilitySelection selection in ExpandOwned(
                    spellbook.GetKnownSpells(level), unit, spellbook.Blueprint.AssetGuid))
                    AddSpellProvider(unit, spellbook, selection, poolKey, 1,
                        new string[0], providers);
                foreach (KingmakerAbilitySelection selection in ExpandOwned(
                    spellbook.GetCustomSpells(level), unit, spellbook.Blueprint.AssetGuid))
                    AddSpellProvider(unit, spellbook, selection, poolKey, 1,
                        new string[0], providers);
            }
        }

        // Level 0: a spell the caster casts at will (the cantrip ability the
        // class grants) costs nothing; one without it spends a level-0 slot,
        // like any spontaneous level, exactly as the game's command does.
        private void ScanSpontaneousLevelZero(
            UnitEntityData unit,
            Spellbook spellbook,
            List<ProviderSnapshot> providers,
            List<ResourcePoolSnapshot> pools)
        {
            string unlimitedKey = PoolKey(unit.UniqueId, spellbook.Blueprint.AssetGuid, "unlimited");
            string slotKey = PoolKey(unit.UniqueId, spellbook.Blueprint.AssetGuid, "spontaneous-0");
            bool unlimitedAdded = false;
            bool slotsAdded = false;
            foreach (KingmakerAbilitySelection selection in ExpandOwned(
                    spellbook.GetKnownSpells(0), unit, spellbook.Blueprint.AssetGuid)
                .Concat(ExpandOwned(spellbook.GetCustomSpells(0), unit, spellbook.Blueprint.AssetGuid)))
            {
                string ambiguity;
                CantripPricing pricing = PriceCantrip(unit, spellbook, selection, out ambiguity);
                if (pricing == CantripPricing.Unresolved)
                {
                    TraceUnresolvedCantrip(unit, spellbook, selection, ambiguity);
                    continue;
                }
                if (pricing == CantripPricing.Free)
                {
                    if (!unlimitedAdded)
                        pools.Add(new ResourcePoolSnapshot(unlimitedKey, ResourcePoolKind.Unlimited, 0, 0, null));
                    unlimitedAdded = true;
                    AddSpellProvider(unit, spellbook, selection, unlimitedKey, 0, new string[0], providers);
                    continue;
                }
                if (!slotsAdded)
                {
                    int remaining = Math.Max(0, spellbook.GetSpontaneousSlots(0));
                    pools.Add(new ResourcePoolSnapshot(slotKey, ResourcePoolKind.SpontaneousLevel,
                        Math.Max(remaining, spellbook.GetSpellsPerDay(0)), remaining, null));
                }
                slotsAdded = true;
                AddSpellProvider(unit, spellbook, selection, slotKey, 1, new string[0], providers);
            }
        }

        private static CantripPricing PriceCantrip(UnitEntityData unit, Spellbook spellbook,
            KingmakerAbilitySelection selection, out string ambiguity)
        {
            AbilityData atWill = KingmakerAtWillCantrips.Resolve(unit,
                KingmakerAbilityVariants.ToAbilityKey(selection, SourceKind.Spellbook),
                spellbook.CasterLevel, out ambiguity);
            return AtWillCantripChoice.Price(atWill != null, ambiguity);
        }

        // Review A4: an ambiguous at-will cantrip is no provider at all (not
        // a level-0 slot); the refusal stays visible in the discovery trace.
        private void TraceUnresolvedCantrip(UnitEntityData unit, Spellbook spellbook,
            KingmakerAbilitySelection selection, string ambiguity)
        {
            _admission.RawCandidateCount++;
            _sourceTraces.Add(new PartySourceDiscoveryTrace(
                KingmakerAbilityVariants.ToAbilityKey(selection, SourceKind.Spellbook).Canonical,
                selection.Concrete.Blueprint.AssetGuid, selection.DisplayName, unit.UniqueId,
                spellbook.Blueprint.AssetGuid, !spellbook.Blueprint.Spontaneous, false,
                UnresolvedCantripPrefix + ambiguity));
        }

        internal const string UnresolvedCantripPrefix = "unresolved-cantrip:";
        internal const string UnresolvedFactPrefix = PartyProviderAdmission.UnresolvedFactPrefix;

        private void ScanPreparedSpellbook(
            UnitEntityData unit,
            Spellbook spellbook,
            List<ProviderSnapshot> providers,
            List<ResourcePoolSnapshot> pools)
        {
            var allSlots = spellbook.GetAllMemorizedSpells().Where(s => s != null && s.Spell != null)
                .OrderBy(s => s.SpellLevel).ThenBy(s => s.Type).ThenBy(s => s.Index).ToList();
            // A memorized level-0 spell the caster casts at will costs
            // nothing; one without the cantrip ability is a prepared slot the
            // cast consumes, as the game's own spend does.
            var cantripSlots = allSlots.Where(s => s.SpellLevel == 0).ToList();
            var atWillSlots = new HashSet<SpellSlot>(ReferenceEqualityComparer<SpellSlot>.Instance);
            var unresolvedSlots = new HashSet<SpellSlot>(ReferenceEqualityComparer<SpellSlot>.Instance);
            if (cantripSlots.Count != 0)
            {
                string unlimitedKey = PoolKey(unit.UniqueId, spellbook.Blueprint.AssetGuid, "unlimited");
                bool unlimitedAdded = false;
                foreach (IGrouping<string, SpellSlot> group in cantripSlots.GroupBy(
                    s => ToAbilityKey(s.Spell, SourceKind.Spellbook).Canonical, StringComparer.Ordinal))
                {
                    List<KingmakerAbilitySelection> selections = ExpandOwned(
                        new[] { group.First().Spell }, unit, spellbook.Blueprint.AssetGuid).ToList();
                    if (selections.Count == 0) continue;
                    var pricings = new List<CantripPricing>();
                    var ambiguities = new List<string>();
                    foreach (KingmakerAbilitySelection selection in selections)
                    {
                        string ambiguity;
                        pricings.Add(PriceCantrip(unit, spellbook, selection, out ambiguity));
                        ambiguities.Add(ambiguity);
                    }
                    // Review A4: slots of an ambiguous cantrip are neither free
                    // nor paid providers; every variant of the group is traced
                    // (the re-review: siblings never vanish silently).
                    int firstUnresolved = pricings.IndexOf(CantripPricing.Unresolved);
                    if (firstUnresolved >= 0)
                    {
                        for (int variant = 0; variant < selections.Count; variant++)
                            TraceUnresolvedCantrip(unit, spellbook, selections[variant],
                                pricings[variant] == CantripPricing.Unresolved ? ambiguities[variant]
                                    : "group-of:" + ambiguities[firstUnresolved]);
                        foreach (SpellSlot slot in group) unresolvedSlots.Add(slot);
                        continue;
                    }
                    if (!pricings.All(pricing => pricing == CantripPricing.Free)) continue;
                    if (!unlimitedAdded)
                        pools.Add(new ResourcePoolSnapshot(unlimitedKey, ResourcePoolKind.Unlimited, 0, 0, null));
                    unlimitedAdded = true;
                    foreach (SpellSlot slot in group) atWillSlots.Add(slot);
                    foreach (KingmakerAbilitySelection selection in selections)
                        AddSpellProvider(unit, spellbook, selection, unlimitedKey, 0, new string[0], providers);
                }
            }
            var slots = allSlots.Where(s => !atWillSlots.Contains(s) && !unresolvedSlots.Contains(s)).ToList();
            if (slots.Count == 0) return;
            var ids = slots.ToDictionary(s => s, SlotId, ReferenceEqualityComparer<SpellSlot>.Instance);
            var tokens = new List<ResourceTokenSnapshot>();
            foreach (SpellSlot slot in slots)
            {
                string[] linked = (slot.LinkedSlots ?? new SpellSlot[0]).Where(ids.ContainsKey)
                    .Select(s => ids[s]).OrderBy(v => v, StringComparer.Ordinal).ToArray();
                tokens.Add(new ResourceTokenSnapshot(ids[slot], ToAbilityKey(slot.Spell, SourceKind.Spellbook),
                    slot.SpellLevel, ToSlotKind(slot), slot.Available, slot.IsMainSlot, linked));
            }
            if (tokens.Count == 0) return;
            string poolKey = PoolKey(unit.UniqueId, spellbook.Blueprint.AssetGuid, "prepared");
            pools.Add(new ResourcePoolSnapshot(poolKey, ResourcePoolKind.PreparedSlots,
                tokens.Count, tokens.Count(t => t.Available), tokens));
            foreach (IGrouping<string, SpellSlot> group in slots.GroupBy(
                s => ToAbilityKey(s.Spell, SourceKind.Spellbook).Canonical, StringComparer.Ordinal))
            {
                foreach (KingmakerAbilitySelection selection in ExpandOwned(
                    new[] { group.First().Spell }, unit, spellbook.Blueprint.AssetGuid))
                    AddSpellProvider(unit, spellbook, selection, poolKey, 1,
                        group.Where(s => s.IsMainSlot).Select(s => ids[s]), providers);
            }
        }

        private void ScanResourceAndFreeAbilities(
            UnitEntityData unit,
            List<ProviderSnapshot> providers,
            List<ResourcePoolSnapshot> pools)
        {
            var poolKeys = new HashSet<string>(pools.Select(p => p.PoolKey), StringComparer.Ordinal);
            // Identical copies on this caster need the slot-qualified rule.
            Dictionary<string, int> copies = unit.Descriptor.Abilities.Enumerable
                .Where(a => a != null && a.Data != null && a.Data.SourceItem != null &&
                    a.Data.SourceItem.Blueprint != null)
                .Select(a => a.Data.SourceItem).Distinct()
                .GroupBy(item => item.Blueprint.AssetGuid, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
            foreach (Ability fact in unit.Descriptor.Abilities.Enumerable
                .Where(a => a != null && a.Data != null && a.Data.Blueprint != null)
                .OrderBy(a => a.Blueprint.AssetGuid, StringComparer.Ordinal))
            {
                AbilityData source = fact.Data;
                if (source.Spellbook != null) continue;
                foreach (KingmakerAbilitySelection selection in
                    ExpandOwned(new[] { source }, unit, string.Empty))
                    AddFactProvider(unit, selection, providers, pools, poolKeys, copies);
            }
        }

        private IEnumerable<KingmakerAbilitySelection> ExpandOwned(
            IEnumerable<AbilityData> source, UnitEntityData unit, string spellbookGuid)
        {
            return KingmakerAbilityVariants.Expand(source, trace =>
                _variantTraces.Add(new PartyVariantEligibilityTrace(
                    unit == null ? string.Empty : unit.UniqueId,
                    spellbookGuid,
                    trace.SourceGuid,
                    trace.ChildGuid,
                    trace.Eligible,
                    trace.Reason)));
        }

        private void AddFactProvider(
            UnitEntityData unit,
            KingmakerAbilitySelection selection,
            List<ProviderSnapshot> providers,
            List<ResourcePoolSnapshot> pools,
            HashSet<string> poolKeys,
            Dictionary<string, int> itemCopies)
        {
            AbilityData data = selection.Concrete;
            KingmakerFactResource nativeResource;
            string resourceRefusal;
            bool resourceKnown = KingmakerFactResources.TryRead(unit.UniqueId,
                selection.Source, data, out nativeResource, out resourceRefusal);
            SourceKind sourceKind = resourceKnown ? nativeResource.Kind :
                data.SourceItem != null ? SourceKind.Item : SourceKind.Fact;
            AbilityKey ability = KingmakerAbilityVariants.ToAbilityKey(selection, sourceKind);
            string slotSelector = string.Empty;
            if (resourceKnown && sourceKind == SourceKind.Item)
            {
                string itemGuid = data.SourceItem.Blueprint.AssetGuid;
                string slot = KingmakerFactResources.EquippedSlotId(unit.Descriptor, data.SourceItem);
                if (slot != null) slotSelector = ItemSourceSelector.ForEquippedSlot(itemGuid, slot);
                int copies;
                itemCopies.TryGetValue(itemGuid, out copies);
                ability = new AbilityKey(ability.BaseAbilityGuid, ability.VariantGuid,
                    ability.MetamagicMask, sourceKind,
                    ItemSourceSelector.ForDiscoveredItem(itemGuid, slot, copies));
            }
            _admission.AdmitFact(unit.UniqueId, Read(selection, ability,
                    data.SourceItem == null ? selection.SourceDisplayName : data.SourceItem.Name),
                resourceKnown, nativeResource, resourceRefusal, slotSelector, providers, pools, poolKeys);
        }

        // The live values one owned selection contributes (read lazily, only
        // once discovery admits it).
        private static ProviderAbilityRead Read(KingmakerAbilitySelection selection, AbilityKey ability,
            string sourceDisplayName)
        {
            AbilityData data = selection.Concrete;
            var read = ProviderAbilityRead.ForSelection(selection, ability,
                selection.DisplayName, sourceDisplayName, () => data.Blueprint.Name);
            read.CasterLevelRead = () => CasterLevel(data);
            read.DescriptionRead = () => Description(selection);
            read.DurationTextRead = () => DurationText(selection);
            read.MaterialRead = () => ToMaterialRequirement(selection);
            return read;
        }

        private void AddSpellProvider(
            UnitEntityData unit,
            Spellbook spellbook,
            KingmakerAbilitySelection selection,
            string poolKey,
            int cost,
            IEnumerable<string> tokens,
            List<ProviderSnapshot> providers)
        {
            AbilityData data = selection.Concrete;
            if (data == null || data.Blueprint == null) return;
            if (data.Blueprint.AssetGuid == "90e59f4a4ada87243b7b3535a06d0638")
                _blessMaterialEvidence = DescribeMaterialComponent(data);
            AbilityKey ability = KingmakerAbilityVariants.ToAbilityKey(
                selection, SourceKind.Spellbook);
            AbilityData source = selection.Source;
            int heighten = source.MetamagicData == null
                ? 0 : source.MetamagicData.HeightenLevel;
            _admission.AdmitSpell(unit.UniqueId, spellbook.Blueprint.AssetGuid,
                !spellbook.Blueprint.Spontaneous, SpellbookName(spellbook),
                Read(selection, ability, selection.SourceDisplayName),
                source.SpellLevel, heighten, poolKey, cost, tokens, providers);
        }

        // The spellbook as the game names it, else its class; empty when
        // neither can be read.
        private static string SpellbookName(Spellbook spellbook)
        {
            try
            {
                string name = spellbook.Blueprint.DisplayName;
                if (string.IsNullOrWhiteSpace(name) && spellbook.Blueprint.CharacterClass != null)
                    name = spellbook.Blueprint.CharacterClass.Name;
                return name ?? string.Empty;
            }
            catch (Exception) { return string.Empty; }
        }

        private static int CasterLevel(AbilityData data)
        {
            try { return Math.Max(0, data.CalculateParams().CasterLevel); }
            catch (Exception) { return 0; }
        }

        private static AbilityKey ToAbilityKey(AbilityData data, SourceKind sourceKind)
        {
            BlueprintAbility blueprint = data.Blueprint;
            string baseGuid = blueprint.Parent == null ? blueprint.AssetGuid : blueprint.Parent.AssetGuid;
            string variantGuid = blueprint.Parent == null ? string.Empty : blueprint.AssetGuid;
            int metamagic = data.MetamagicData == null ? 0 : (int)data.MetamagicData.MetamagicMask;
            return new AbilityKey(baseGuid, variantGuid, metamagic, sourceKind, string.Empty);
        }

        private static MaterialRequirementSnapshot ToMaterialRequirement(
            KingmakerAbilitySelection selection)
        {
            AbilityData data = selection.Concrete;
            BlueprintAbility.MaterialComponentData material = data.Blueprint.MaterialComponent;
            if (!data.RequireMaterialComponent || material.Item == null || material.Count < 1)
            {
                data = selection.Source;
                material = data.Blueprint.MaterialComponent;
            }
            if (!data.RequireMaterialComponent || material.Item == null || material.Count < 1)
                return null;
            return new MaterialRequirementSnapshot(material.Item.AssetGuid, material.Count,
                Game.Instance.Player.Inventory.Count(material.Item));
        }

        private static string Description(KingmakerAbilitySelection selection)
        {
            string value = selection.Concrete.Blueprint.Description;
            return string.IsNullOrWhiteSpace(value)
                ? selection.SourceBlueprint.Description ?? string.Empty
                : value;
        }

        private static string DurationText(KingmakerAbilitySelection selection)
        {
            string value = selection.Concrete.Blueprint.LocalizedDuration == null
                ? string.Empty
                : selection.Concrete.Blueprint.LocalizedDuration.ToString();
            if (!string.IsNullOrWhiteSpace(value)) return value;
            return selection.SourceBlueprint.LocalizedDuration == null
                ? string.Empty
                : selection.SourceBlueprint.LocalizedDuration.ToString();
        }

        private static string DescribeMaterialComponent(AbilityData data)
        {
            BlueprintAbility.MaterialComponentData material = data.Blueprint.MaterialComponent;
            string item = material == null || material.Item == null
                ? "none" : material.Item.AssetGuid;
            int count = material == null ? 0 : material.Count;
            bool hasEnough;
            try { hasEnough = data.HasEnoughMaterialComponent; }
            catch (Exception exception)
            {
                return "blueprint=" + data.Blueprint.AssetGuid + ",require=" +
                    data.RequireMaterialComponent + ",item=" + item + ",count=" + count +
                    ",hasEnough=threw:" + exception.GetType().Name;
            }
            return "blueprint=" + data.Blueprint.AssetGuid + ",require=" +
                data.RequireMaterialComponent + ",item=" + item + ",count=" + count +
                ",hasEnough=" + hasEnough + ",consumableRequired=" +
                (data.RequireMaterialComponent && material != null &&
                    material.Item != null && material.Count > 0);
        }

        private static string PoolKey(string unitId, string spellbookGuid, string suffix)
        {
            return PartyProviderAdmission.PoolKey(unitId, spellbookGuid, suffix);
        }

        private static string SlotId(SpellSlot slot)
        {
            return PreparedSlotIds.Format(slot.SpellLevel, (int)slot.Type, slot.Index);
        }

        private static PreparedSlotKind ToSlotKind(SpellSlot slot)
        {
            if (slot.IsOpposition) return PreparedSlotKind.Opposition;
            SpellSlotType type = slot.Type;
            if (type == SpellSlotType.Domain) return PreparedSlotKind.Domain;
            if (type == SpellSlotType.DomainAndCommon) return PreparedSlotKind.DomainAndCommon;
            if (type == SpellSlotType.Opposite) return PreparedSlotKind.Opposition;
            if (type == SpellSlotType.Favorite) return PreparedSlotKind.Favorite;
            return PreparedSlotKind.Common;
        }
    }

    internal sealed class PartyCatalogDiscoveryDiagnostics
    {
        internal PartyCatalogDiscoveryDiagnostics(
            int partyUnitCount,
            int spellbookCount,
            int rawCandidateCount,
            int beneficialCandidateCount,
            int normalizedEntryCount,
            int providerCount,
            IEnumerable<PartySourceDiscoveryTrace> sources,
            IEnumerable<PartyVariantEligibilityTrace> variants,
            IEnumerable<PartySpellbookRoleTrace> spellbookRoles,
            string blessMaterialEvidence)
        {
            PartyUnitCount = partyUnitCount;
            SpellbookCount = spellbookCount;
            RawCandidateCount = rawCandidateCount;
            BeneficialCandidateCount = beneficialCandidateCount;
            NormalizedEntryCount = normalizedEntryCount;
            ProviderCount = providerCount;
            Sources = (sources ?? new PartySourceDiscoveryTrace[0]).ToArray();
            Variants = (variants ?? new PartyVariantEligibilityTrace[0])
                .GroupBy(value => value.Canonical, StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(value => value.Canonical, StringComparer.Ordinal).ToArray();
            SpellbookRoles = (spellbookRoles ?? new PartySpellbookRoleTrace[0])
                .OrderBy(value => value.CasterUnitId, StringComparer.Ordinal)
                .ThenBy(value => value.SpellbookGuid, StringComparer.Ordinal).ToArray();
            BlessMaterialEvidence = blessMaterialEvidence ?? string.Empty;
        }

        internal int PartyUnitCount { get; private set; }
        internal int SpellbookCount { get; private set; }
        internal int RawCandidateCount { get; private set; }
        internal int BeneficialCandidateCount { get; private set; }
        internal int NormalizedEntryCount { get; private set; }
        internal int ProviderCount { get; private set; }
        internal IReadOnlyList<PartySourceDiscoveryTrace> Sources { get; private set; }
        internal IReadOnlyList<PartyVariantEligibilityTrace> Variants { get; private set; }
        internal IReadOnlyList<PartySpellbookRoleTrace> SpellbookRoles { get; private set; }
        internal string BlessMaterialEvidence { get; private set; }

        public override string ToString()
        {
            return "party=" + PartyUnitCount + ";spellbooks=" + SpellbookCount +
                ";raw=" + RawCandidateCount + ";beneficial=" + BeneficialCandidateCount +
                ";normalized=" + NormalizedEntryCount + ";providers=" + ProviderCount;
        }
    }

    internal sealed class PartyVariantEligibilityTrace
    {
        internal PartyVariantEligibilityTrace(
            string casterUnitId,
            string spellbookGuid,
            string sourceGuid,
            string childGuid,
            bool eligible,
            string reason)
        {
            CasterUnitId = casterUnitId ?? string.Empty;
            SpellbookGuid = spellbookGuid ?? string.Empty;
            SourceGuid = sourceGuid ?? string.Empty;
            ChildGuid = childGuid ?? string.Empty;
            Eligible = eligible;
            Reason = reason ?? string.Empty;
        }

        internal string CasterUnitId { get; private set; }
        internal string SpellbookGuid { get; private set; }
        internal string SourceGuid { get; private set; }
        internal string ChildGuid { get; private set; }
        internal bool Eligible { get; private set; }
        internal string Reason { get; private set; }
        internal string Canonical
        {
            get
            {
                return CasterUnitId + "|" + SpellbookGuid + "|" +
                    SourceGuid + "|" + ChildGuid + "|" + Eligible + "|" + Reason;
            }
        }
    }

    internal sealed class PartySpellbookRoleTrace
    {
        internal PartySpellbookRoleTrace(
            string casterUnitId,
            string spellbookGuid,
            bool spontaneous,
            SpellbookRole role,
            string relationshipTargetGuid,
            bool included,
            string reason)
        {
            CasterUnitId = casterUnitId ?? string.Empty;
            SpellbookGuid = spellbookGuid ?? string.Empty;
            Spontaneous = spontaneous;
            Role = role;
            RelationshipTargetGuid = relationshipTargetGuid ?? string.Empty;
            Included = included;
            Reason = reason ?? string.Empty;
        }

        internal string CasterUnitId { get; private set; }
        internal string SpellbookGuid { get; private set; }
        internal bool Spontaneous { get; private set; }
        internal SpellbookRole Role { get; private set; }
        internal string RelationshipTargetGuid { get; private set; }
        internal bool Included { get; private set; }
        internal string Reason { get; private set; }
    }

}
