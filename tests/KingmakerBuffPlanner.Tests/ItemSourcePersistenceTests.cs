using System;
using System.Collections.Generic;
using System.Linq;
using Kingmaker.Blueprints;
using Kingmaker.Blueprints.Items.Equipment;
using Kingmaker.EntitySystem.Persistence.JsonUtility;
using Kingmaker.Items;
using Kingmaker.Items.Slots;
using Kingmaker.UnitLogic;
using Kingmaker.UnitLogic.Abilities;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Effects;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Execution;
using KingmakerBuffPlanner.GameAdapters;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.Planning;
using KingmakerBuffPlanner.UI;
using Newtonsoft.Json;

namespace KingmakerBuffPlanner.Tests
{
    internal static partial class Program
    {
        private const string ItemSourceItemGuid = "aaaa0000000000000000000000000001";
        private const string ItemSourceAbilityGuid = "90e59f4a4ada87243b7b3535a06d0638";

        private static void RunItemSourcePersistenceTests(string root)
        {
            Run("item-source-survives-item-serialization-roundtrip", TestItemSourceSurvivesRoundtrip);
            Run("item-source-reload-and-reopen-keep-selection", () => TestItemSourceReloadAndReopen(root));
            Run("item-source-native-charges-keep-selection", TestItemSourceNativeCharges);
            Run("item-source-duplicate-copies-one-caster", () => TestItemSourceDuplicateCopies(root));
            Run("item-source-copies-on-different-casters-stay-separate", TestItemSourceCopiesAcrossCasters);
            Run("item-source-sibling-abilities-share-charges", TestItemSourceSiblingAbilities);
            Run("item-source-transitions-follow-the-contract", TestItemSourceTransitions);
            Run("item-source-legacy-token-reassignment", () => TestItemSourceReassignment(root, SourceKind.Item));
            Run("item-source-legacy-fact-reassignment", () => TestItemSourceReassignment(root, SourceKind.Fact));
            Run("item-source-corrupt-selection-is-refused", TestItemSourceCorruptSelections);
            Run("item-source-unresolved-wording-is-truthful", () => TestItemSourceWording(root));
            Run("variant-direct-spell-and-item-share-catalogue", () => TestMixedDirectSpellAndItem(root));
            Run("item-source-diagnostics-report-changes-once", () => TestItemSourceDiagnostics(root));
            Run("item-source-execution-binds-the-live-item", TestItemSourceExecutionBinding);
            Run("item-source-slot-rule-binds-its-slot", TestItemSourceSlotBinding);
            Run("item-source-single-remaining-copy-toggles-existing-casting",
                () => TestItemSourceSingleRemainingCopyToggle(root));
            Run("item-source-unresolved-casting-is-shown-not-doubled",
                () => TestItemSourceUnresolvedCastingIsNotDoubled(root));
            Run("item-source-single-remaining-copy-keeps-slot-in-execution", TestItemSourceSlotSurvivesCompilation);
            Run("item-source-single-remaining-copy-inspector-states-slot",
                () => TestItemSourceSingleRemainingCopyInspector(root));
        }

        // The Kingmaker save path deserializes ItemEntity through its
        // JsonConstructorMark constructor under OptInContractResolver. Only
        // the blueprint library is a fixture: ResourcesLibrary needs a game.
        private sealed class ItemFixtureBlueprintConverter : JsonConverter
        {
            private readonly Dictionary<string, BlueprintScriptableObject> _known;
            internal ItemFixtureBlueprintConverter(IEnumerable<BlueprintScriptableObject> known)
            {
                _known = known.ToDictionary(value => value.AssetGuid, StringComparer.Ordinal);
            }
            public override bool CanConvert(Type objectType)
            {
                return typeof(BlueprintScriptableObject).IsAssignableFrom(objectType);
            }
            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                writer.WriteValue(((BlueprintScriptableObject)value).AssetGuid);
            }
            public override object ReadJson(JsonReader reader, Type objectType, object existingValue,
                JsonSerializer serializer)
            {
                return reader.Value == null ? null : _known[(string)reader.Value];
            }
        }

        // The game's resolver chooses the persisted members and the load
        // constructor. BlueprintConverter is attached to the blueprint type,
        // so only that one contract is redirected to the fixture library.
        private sealed class ItemFixtureContractResolver : OptInContractResolver
        {
            private readonly ItemFixtureBlueprintConverter _blueprints;
            internal ItemFixtureContractResolver(ItemFixtureBlueprintConverter blueprints)
            {
                _blueprints = blueprints;
            }
            protected override Newtonsoft.Json.Serialization.JsonContract CreateContract(Type objectType)
            {
                Newtonsoft.Json.Serialization.JsonContract contract = base.CreateContract(objectType);
                if (_blueprints.CanConvert(objectType)) contract.Converter = _blueprints;
                return contract;
            }
        }

        private static ItemEntity ReloadItemThroughSaveContract(ItemEntity item,
            params BlueprintScriptableObject[] known)
        {
            var settings = new JsonSerializerSettings
            {
                ContractResolver = new ItemFixtureContractResolver(new ItemFixtureBlueprintConverter(known)),
                TypeNameHandling = TypeNameHandling.Auto
            };
            string json = JsonConvert.SerializeObject(item, typeof(ItemEntity), settings);
            var loaded = JsonConvert.DeserializeObject<ItemEntity>(json, settings);
            if (loaded == null || ReferenceEquals(loaded, item) || !(loaded is ItemEntityUsable) ||
                !ReferenceEquals(loaded.Blueprint, item.Blueprint) || loaded.Charges != item.Charges)
                throw new InvalidOperationException("The fixture did not reconstruct the saved item: " + json);
            return loaded;
        }

        // A load rebuilds the ability fact as well as the item; nothing is
        // reused from the pre-load object graph except the blueprints.
        private static AbilityData ItemAbilityAfterLoad(ItemEntity item, AbilityData before)
        {
            var fact = NativeObject<Ability>();
            SetNative(fact, "Blueprint", before.Blueprint);
            SetNative(fact, "SourceItem", item);
            var data = NativeObject<AbilityData>();
            SetNative(data, "Blueprint", before.Blueprint);
            SetNative(data, "Caster", before.Caster);
            SetNative(data, "Fact", fact);
            return data;
        }

        private static AbilityData ItemSourceFixture(int charges, out ItemEntity item)
        {
            AbilityData data = NativeItemAbility("signet", charges, out item);
            SetNative(data.Blueprint, "m_AssetGuid", ItemSourceAbilityGuid);
            SetNative(item.Blueprint, "m_AssetGuid", ItemSourceItemGuid);
            return data;
        }

        // The provider exactly as discovery publishes it for this item.
        private static ProviderSnapshot ItemSourceProvider(AbilityData data, KingmakerFactResource resource)
        {
            return FactFixtureProvider(data, resource);
        }

        private static ExplicitCastingPlan CompileItemSource(CastingPlanDocument document,
            ProviderSnapshot provider, ResourcePoolSnapshot pool)
        {
            UnitSnapshot[] units = new[] { "unit-cleric", "unit-t1" }.Select(id => new UnitSnapshot(id, id, false,
                string.Empty, new TargetValidationSnapshot(true, true, true, true))).ToArray();
            var snapshot = new PartyProviderSnapshot(units, new[] { provider }, new[] { pool });
            var options = new[] { new ProviderPlanningOption(provider, units.Select(unit => unit.UnitId),
                new[] { "unit-cleric" }, 1, 10) };
            EffectExpression expression = Leaf("signet-buff");
            var effects = new Dictionary<string, EffectExpression>(StringComparer.Ordinal)
            {
                { "ability|" + ItemSourceAbilityGuid, expression },
                { provider.Key.Ability.Canonical, expression }
            };
            return new ExplicitCastingCompiler().Compile(document, snapshot, options, effects,
                new CastEnhancementSnapshot[0]);
        }

        private static CastingPlanDocument ThroughPlanFile(CastingPlanDocument document)
        {
            string json = JsonConvert.SerializeObject(CastingPlanProfile.FromDocument(document));
            return JsonConvert.DeserializeObject<CastingPlanProfile>(json).ToDocument();
        }

        private static void TestItemSourceSurvivesRoundtrip()
        {
            ItemEntity item;
            AbilityData before = ItemSourceFixture(3, out item);
            KingmakerFactResource selected = ReadNativeFact(before);
            ProviderSnapshot authored = ItemSourceProvider(before, selected);
            CastingPlanDocument saved = ThroughPlanFile(CastingDocument(DirectCasting("cast-4", "long",
                "unit-cleric", "unit-t1", "ability|" + ItemSourceAbilityGuid, authored.Key.Ability)));
            Expect(CompileItemSource(saved, authored, selected.Pool).Castings.Single().IsExecutable,
                "The casting was not executable from its original item.");

            ItemEntity loaded = ReloadItemThroughSaveContract(item, item.Blueprint);
            AbilityData after = ItemAbilityAfterLoad(loaded, before);
            KingmakerFactResource live = ReadNativeFact(after);
            Expect(!ReferenceEquals(loaded, item) && live.InstanceId != selected.InstanceId,
                "The fixture did not cross a real object-identity boundary.");
            ProviderSnapshot current = ItemSourceProvider(after, live);
            ResolvedCasting casting = CompileItemSource(ThroughPlanFile(saved), current, live.Pool)
                .Castings.Single();
            Expect(casting.IsExecutable,
                "A saved item casting lost its source across a save/load item reconstruction: " +
                string.Join(",", casting.ReadinessReasons.ToArray()));
            Expect(casting.Provider.Canonical == current.Key.Canonical &&
                KingmakerFactResources.ValidateBinding("unit-cleric", after, after, casting.Provider,
                    new ResourceReservation(live.Pool.PoolKey, 1, new string[0])) == null,
                "Compilation and native binding disagree about the live item.");
            after.Spend();
            Expect(loaded.Charges == 2 && item.Charges == 3,
                "Native spending did not debit exactly the reconstructed item.");
            string file = JsonConvert.SerializeObject(CastingPlanProfile.FromDocument(saved));
            Expect(!file.Contains(selected.InstanceId) && !file.Contains(ItemSourceSelector.LegacySessionPrefix),
                "A live object token reached the saved plan.");
        }

        // ------------------------------------------------------------------
        // Workspace fixtures: the discovered party is the only fixture
        // boundary; catalogue, session, repository and compiler are real.
        // ------------------------------------------------------------------

        private const string ItemPlanCampaign = "campaign:item-source";
        private const string ItemPlanSource = "ability|" + ItemSourceAbilityGuid;
        private static readonly string[] ItemPartyIds = { "unit-sayan", "unit-raine", "unit-tias" };

        private sealed class LiveItemCopy
        {
            internal ProviderSnapshot Provider;
            internal int Remaining;
        }

        private static AbilityKey ItemRule(string type)
        {
            return new AbilityKey(ItemSourceAbilityGuid, string.Empty, 0, SourceKind.Item,
                ItemSourceSelector.ForEquippedType(type));
        }

        private static AbilityKey ItemSlotRule(string type, string slot)
        {
            return new AbilityKey(ItemSourceAbilityGuid, string.Empty, 0, SourceKind.Item,
                ItemSourceSelector.ForEquippedSlot(type, slot));
        }

        private static LiveItemCopy Copy(string caster, AbilityKey ability, string token, int remaining,
            string type = null, string slot = null)
        {
            string slotSelector = slot == null ? string.Empty : ItemSourceSelector.ForEquippedSlot(type, slot);
            return new LiveItemCopy
            {
                Remaining = remaining,
                Provider = new ProviderSnapshot(new ProviderKey(caster, string.Empty, ability, token),
                    "Bless", 0, "item|" + token, 1, null, null, 5, 100, string.Empty, string.Empty,
                    "Blessed Signet", 0, string.Empty, slotSelector)
            };
        }

        private static CastingWorkspaceInputs ItemInputs(params LiveItemCopy[] copies)
        {
            UnitSnapshot[] units = ItemPartyIds.Select(id => new UnitSnapshot(id, id, false, string.Empty,
                new TargetValidationSnapshot(true, true, true, true))).ToArray();
            List<ProviderSnapshot> providers = copies.Select(copy => copy.Provider).ToList();
            var snapshot = new PartyProviderSnapshot(units, providers, copies.Select(copy =>
                new ResourcePoolSnapshot(copy.Provider.ResourcePoolKey, ResourcePoolKind.ItemCharges,
                    Math.Max(3, copy.Remaining), copy.Remaining, null)));
            List<ProviderPlanningOption> options = providers.Select(provider =>
                new ProviderPlanningOption(provider, ItemPartyIds, new[] { provider.Key.CasterUnitId }, 5, 100,
                    recipientIdsByAnchor: new Dictionary<string, IEnumerable<string>>(StringComparer.Ordinal)
                    {
                        { provider.Key.CasterUnitId, ItemPartyIds }
                    })).ToList();
            var effects = new Dictionary<string, EffectExpression>(StringComparer.Ordinal);
            foreach (ProviderSnapshot provider in providers)
                effects[provider.Key.Ability.Canonical] = new EffectLeafExpression(EffectKind.Buff,
                    "signet-buff", EffectTarget.Party, "fixture", "fixture/signet");
            var model = new PlannerSetupModel(BuffPlannerProfile.CreateDefault(ItemPlanCampaign), snapshot,
                new ActiveEffectSnapshot(null), effects, options, ignored => { });
            return new CastingWorkspaceInputs(snapshot, options, model.EffectsBySource,
                new CastEnhancementSnapshot[0]);
        }

        private static PlannedCasting SavedGroupCasting(string id, int order, AbilityKey ability, string caster)
        {
            return new PlannedCasting(id, "long", order, ItemPlanSource, ability, caster, null,
                CastingTargetMode.CasterCenteredOrigin, null, CastingOrigin.CasterCentered(), null,
                new[] { new TargetingModifierSelection("unused-modifier", false, null) },
                new[] { new AuthoredEnhancementSelection("optional-rod", false, null) },
                ExistingEffectPolicy.Overwrite, new[] { "marker" }, CastingAuthoringState.Ready, null);
        }

        private static CastingPlanDocument ItemPlan(params PlannedCasting[] castings)
        {
            return new CastingPlanDocument(ItemPlanCampaign, new[]
            {
                new RoutineDefinition("long", "Long"),
                new RoutineDefinition("important", "Important"),
                new RoutineDefinition("short", "Short")
            }, castings);
        }

        private static string StoreItemPlan(string root, string name, CastingPlanDocument document)
        {
            string directory = System.IO.Path.Combine(root, "item-source-" + name);
            if (System.IO.Directory.Exists(directory)) System.IO.Directory.Delete(directory, true);
            System.IO.Directory.CreateDirectory(directory);
            new CastingPlanRepository(directory).Save(CastingPlanProfile.FromDocument(document));
            return directory;
        }

        private static UI.CastingWorkspaceSession OpenItemPlan(string directory, CastingWorkspaceInputs inputs)
        {
            var session = new UI.CastingWorkspaceSession(directory, ItemPlanCampaign);
            session.SelectGraphBuff(ItemPlanSource, inputs);
            return session;
        }

        private static ResolvedCasting CompileOneItem(CastingPlanDocument document, CastingWorkspaceInputs inputs)
        {
            return new ExplicitCastingCompiler().Compile(document, inputs.Snapshot, inputs.ProviderOptions,
                inputs.EffectsBySource, new CastEnhancementSnapshot[0]).Castings.Single();
        }

        private static void TestItemSourceReloadAndReopen(string root)
        {
            AbilityKey rule = ItemRule("signet");
            LiveItemCopy before = Copy("unit-sayan", rule, "session-item-before", 3);
            CastingWorkspaceInputs authored = ItemInputs(before);
            string directory = StoreItemPlan(root, "reload", ItemPlan());
            UI.CastingWorkspaceSession session = OpenItemPlan(directory, authored);
            session.SelectGraphCaster("unit-sayan", authored);
            Expect(session.SelectGraphSource(before.Provider.Key.Canonical, authored).Applied, "select source");
            UI.CastingGraphEditResult added = session.AddGraphCasting("unit-sayan", authored);
            Expect(added.Applied, "add casting");
            session.Save();
            string intent = session.DocumentIntentSignature();

            CastingWorkspaceInputs rescan = ItemInputs(Copy("unit-sayan", rule, "session-item-before", 3));
            Expect(session.BuildGraph(rescan).CastingById(added.CastingId).Readiness ==
                ResolvedCastingReadiness.Ready && session.DocumentIntentSignature() == intent,
                "A rescan changed the saved selection.");

            LiveItemCopy after = Copy("unit-sayan", rule, "session-item-after-load", 3);
            CastingWorkspaceInputs loaded = ItemInputs(after);
            UI.CastingWorkspaceSession reopened = OpenItemPlan(directory, loaded);
            UI.CastingGraphView view = reopened.BuildGraph(loaded);
            UI.CastingGraphCasting chip = view.CastingById(added.CastingId);
            Expect(reopened.DocumentIntentSignature() == intent, "Reopening rewrote the saved selection.");
            Expect(chip.Readiness == ResolvedCastingReadiness.Ready &&
                chip.SourceProviderKey == after.Provider.Key.Canonical && !chip.NeedsItemSourceChoice &&
                chip.Beneficiaries.Count == ItemPartyIds.Length,
                "The saved casting did not reconnect to the item discovered after a load.");
            var metrics = new UI.GraphLayoutMetrics();
            UI.GraphLayoutResult layout = UI.CastingGraphLayout.Compute(view, metrics);
            float rowCentre = layout.SourceRowTops[UI.CastingGraphLayout.SourceRowKey("unit-sayan",
                after.Provider.Key.Canonical)] + metrics.SourceRowHeight / 2f;
            Expect(Math.Abs(layout.Connections.Single().Inbound.From.Y - rowCentre) < 0.01f,
                "A resolved casting's connector did not attach to its source row.");
            Expect(reopened.CompileForRuntime(loaded, "long").CastingById(added.CastingId).Cost
                .Single().PoolKey == after.Provider.ResourcePoolKey,
                "The reservation did not bind to the live item's pool.");
        }

        private static void TestItemSourceNativeCharges()
        {
            ItemEntity item;
            AbilityData data = ItemSourceFixture(3, out item);
            KingmakerFactResource resource = ReadNativeFact(data);
            ProviderSnapshot provider = ItemSourceProvider(data, resource);
            CastingPlanDocument saved = ThroughPlanFile(CastingDocument(DirectCasting("cast-4", "long",
                "unit-cleric", "unit-t1", ItemPlanSource, provider.Key.Ability)));
            for (int spent = 1; spent <= 3; spent++)
            {
                data.Spend();
                resource = ReadNativeFact(data);
                ResolvedCasting casting = CompileItemSource(saved, provider, resource.Pool).Castings.Single();
                Expect(resource.Pool.Remaining == 3 - spent && casting.Provider != null &&
                    !casting.ReadinessReasons.Any(ItemSourceResolution.IsRefusal),
                    "Spending charges disturbed the saved selection.");
                Expect(casting.IsExecutable == (spent < 3) &&
                    (spent < 3 || casting.ReadinessReasons.Any(reason => reason.StartsWith(
                        "resource-pool-exhausted", StringComparison.Ordinal))),
                    "Exhausted charges were not reported as exhaustion.");
            }
            item.RestoreCharges();
            resource = ReadNativeFact(data);
            Expect(resource.Pool.Remaining == 5 && CompileItemSource(saved, provider, resource.Pool)
                .Castings.Single().IsExecutable, "Restored native charges did not restore the casting.");
        }

        private static void TestItemSourceDuplicateCopies(string root)
        {
            const string Type = "signet";
            Func<string, string, LiveItemCopy[]> party = (ringOne, ringTwo) => new[]
            {
                Copy("unit-sayan", ItemSlotRule(Type, "Ring1"), ringOne, 3, Type, "Ring1"),
                Copy("unit-sayan", ItemSlotRule(Type, "Ring2"), ringTwo, 1, Type, "Ring2")
            };
            LiveItemCopy[] session1 = party("session-item-a", "session-item-b");
            CastingWorkspaceInputs inputs = ItemInputs(session1);
            string directory = StoreItemPlan(root, "copies", ItemPlan(
                SavedGroupCasting("cast-1", 0, ItemRule(Type), "unit-sayan")));
            UI.CastingWorkspaceSession session = OpenItemPlan(directory, inputs);
            ResolvedCasting ambiguous = session.CompilePlan(inputs).CastingById("cast-1");
            Expect(ambiguous.Provider == null && !ambiguous.IsExecutable &&
                ambiguous.ReadinessReasons.Contains(ItemSourceResolution.Ambiguous + ":2"),
                "A plain rule silently chose between identical copies.");
            session.FocusGraphCasting("cast-1");
            Expect(session.BeginChangeProvider().Applied, "arm provider change");
            Expect(session.ClickGraphSource(session1[1].Provider.Key.Canonical, inputs).Outcome ==
                UI.CastingGraphClickOutcome.ProviderChanged, "The explicit copy choice was refused.");

            // A load: new objects, new tokens, and the copies may list in any order.
            LiveItemCopy[] loaded = party("session-item-c", "session-item-d");
            CastingWorkspaceInputs after = ItemInputs(loaded);
            var reopened = new UI.CastingWorkspaceSession(directory, ItemPlanCampaign);
            ResolvedCasting resolved = reopened.CompilePlan(after).CastingById("cast-1");
            Expect(resolved.IsExecutable && resolved.Provider.Canonical == loaded[1].Provider.Key.Canonical &&
                resolved.Cost.Single().PoolKey == loaded[1].Provider.ResourcePoolKey,
                "The explicit copy choice did not survive a load.");

            CastingPlanDocument two = ItemPlan(
                SavedGroupCasting("cast-1", 0, ItemSlotRule(Type, "Ring2"), "unit-sayan"),
                SavedGroupCasting("cast-2", 1, ItemSlotRule(Type, "Ring2"), "unit-sayan"));
            ExplicitCastingPlan plan = new ExplicitCastingCompiler().Compile(two, after.Snapshot,
                after.ProviderOptions, after.EffectsBySource, new CastEnhancementSnapshot[0]);
            Expect(plan.CastingById("cast-1").IsExecutable && !plan.CastingById("cast-2").IsExecutable &&
                plan.CastingById("cast-2").Cost.Count == 0 &&
                plan.Castings.All(casting => casting.Cost.All(line =>
                    line.PoolKey != loaded[0].Provider.ResourcePoolKey)),
                "Identical copies merged their charges.");
        }

        private static void TestItemSourceCopiesAcrossCasters()
        {
            AbilityKey rule = ItemRule("signet");
            LiveItemCopy sayan = Copy("unit-sayan", rule, "session-item-s", 1);
            LiveItemCopy raine = Copy("unit-raine", rule, "session-item-r", 1);
            CastingWorkspaceInputs inputs = ItemInputs(sayan, raine);
            CastingPlanDocument document = ItemPlan(
                SavedGroupCasting("cast-1", 0, rule, "unit-sayan"),
                SavedGroupCasting("cast-2", 1, rule, "unit-sayan"),
                SavedGroupCasting("cast-3", 2, rule, "unit-raine"));
            ExplicitCastingPlan plan = new ExplicitCastingCompiler().Compile(document, inputs.Snapshot,
                inputs.ProviderOptions, inputs.EffectsBySource, new CastEnhancementSnapshot[0]);
            Expect(plan.CastingById("cast-1").Provider.Canonical == sayan.Provider.Key.Canonical &&
                plan.CastingById("cast-3").Provider.Canonical == raine.Provider.Key.Canonical,
                "A casting used another caster's copy.");
            Expect(plan.CastingById("cast-1").IsExecutable && !plan.CastingById("cast-2").IsExecutable &&
                plan.CastingById("cast-3").IsExecutable,
                "Sayan borrowed a charge from Raine's copy.");
        }

        private static void TestItemSourceSiblingAbilities()
        {
            ItemEntity item;
            AbilityData first = ItemSourceFixture(2, out item);
            ItemEntity unused;
            AbilityData second = NativeItemAbility("sibling", 2, out unused);
            SetNative(second.Blueprint, "m_AssetGuid", "90e59f4a4ada87243b7b3535a06d0639");
            ItemEntity loaded = ReloadItemThroughSaveContract(item, item.Blueprint);
            AbilityData firstLoaded = ItemAbilityAfterLoad(loaded, first);
            AbilityData secondLoaded = ItemAbilityAfterLoad(loaded, second);
            KingmakerFactResource firstResource = ReadNativeFact(firstLoaded);
            KingmakerFactResource secondResource = ReadNativeFact(secondLoaded);
            Expect(firstResource.Pool.PoolKey == secondResource.Pool.PoolKey,
                "One reconstructed item produced two charge pools.");
            ProviderSnapshot a = ItemSourceProvider(firstLoaded, firstResource);
            ProviderSnapshot b = ItemSourceProvider(secondLoaded, secondResource);
            UnitSnapshot[] units = new[] { "unit-cleric", "unit-t1" }.Select(id => new UnitSnapshot(id, id, false,
                string.Empty, new TargetValidationSnapshot(true, true, true, true))).ToArray();
            var snapshot = new PartyProviderSnapshot(units, new[] { a, b }, new[] { firstResource.Pool });
            ProviderPlanningOption[] options = new[] { a, b }.Select(provider => new ProviderPlanningOption(
                provider, units.Select(unit => unit.UnitId), new[] { "unit-cleric" }, 1, 10)).ToArray();
            EffectExpression expression = Leaf("signet-buff");
            var effects = new Dictionary<string, EffectExpression>(StringComparer.Ordinal)
            {
                { "source-a", expression }, { "source-b", expression },
                { a.Key.Ability.Canonical, expression }, { b.Key.Ability.Canonical, expression }
            };
            ExplicitCastingPlan plan = new ExplicitCastingCompiler().Compile(CastingDocument(
                DirectCasting("c1", "long", "unit-cleric", "unit-t1", "source-a", a.Key.Ability),
                DirectCasting("c2", "long", "unit-cleric", "unit-cleric", "source-b", b.Key.Ability),
                DirectCasting("c3", "long", "unit-cleric", "unit-cleric", "source-a", a.Key.Ability)),
                snapshot, options, effects, new CastEnhancementSnapshot[0]);
            Expect(plan.CastingById("c1").IsExecutable && plan.CastingById("c2").IsExecutable &&
                !plan.CastingById("c3").IsExecutable,
                "Sibling abilities did not share the item's real charge budget.");
        }

        private static void TestItemSourceTransitions()
        {
            const string Type = "signet";
            CastingPlanDocument plain = ItemPlan(SavedGroupCasting("cast-1", 0, ItemRule(Type), "unit-sayan"));
            CastingPlanDocument slotted = ItemPlan(
                SavedGroupCasting("cast-1", 0, ItemSlotRule(Type, "Ring2"), "unit-sayan"));
            LiveItemCopy unrelated = Copy("unit-tias", ItemRule("other-item"), "session-item-x", 3);

            ResolvedCasting removed = CompileOneItem(plain, ItemInputs(unrelated));
            Expect(removed.Provider == null && removed.ReadinessReasons.Contains(
                ItemSourceResolution.Missing + ":unit-sayan") &&
                !removed.ReadinessReasons.Any(reason => reason.StartsWith("caster-not-capable", StringComparison.Ordinal)),
                "An unequipped source was not reported as a missing saved item.");

            ResolvedCasting transferred = CompileOneItem(plain, ItemInputs(
                Copy("unit-raine", ItemRule(Type), "session-item-moved", 3)));
            Expect(transferred.Provider == null && transferred.CasterUnitId == "unit-sayan" &&
                transferred.ReadinessReasons.Contains(ItemSourceResolution.Missing + ":unit-sayan"),
                "A transferred item silently moved the casting to its new owner.");

            LiveItemCopy replacement = Copy("unit-sayan", ItemRule(Type), "session-item-new-copy", 2);
            ResolvedCasting replaced = CompileOneItem(plain, ItemInputs(replacement));
            Expect(replaced.IsExecutable && replaced.Provider.Canonical == replacement.Provider.Key.Canonical,
                "Another equipped copy of the type did not satisfy the rule.");

            ResolvedCasting otherType = CompileOneItem(plain, ItemInputs(
                Copy("unit-sayan", ItemRule("other-item"), "session-item-other", 3)));
            Expect(otherType.Provider == null, "A different item type satisfied the rule.");

            LiveItemCopy occupant = Copy("unit-sayan", ItemRule(Type), "session-item-one", 3, Type, "Ring2");
            ResolvedCasting kept = CompileOneItem(slotted, ItemInputs(occupant));
            Expect(kept.IsExecutable && kept.Provider.Canonical == occupant.Provider.Key.Canonical,
                "The named slot's occupant no longer satisfied the slot rule.");

            ResolvedCasting moved = CompileOneItem(slotted, ItemInputs(
                Copy("unit-sayan", ItemRule(Type), "session-item-one", 3, Type, "Ring1")));
            Expect(moved.Provider == null && moved.ReadinessReasons.Contains(ItemSourceResolution.SlotEmpty + ":Ring2"),
                "A copy in another slot silently satisfied the slot rule.");
        }

        private static void TestItemSourceReassignment(string root, SourceKind oldKind)
        {
            var oldAbility = new AbilityKey(ItemSourceAbilityGuid, string.Empty, 0, oldKind,
                oldKind == SourceKind.Item ? "session-item-dc140b0e464a45e69a8479e619fb1094" : string.Empty);
            AbilityKey rule = ItemRule("signet");
            LiveItemCopy live = Copy("unit-sayan", rule, "session-item-6cda24df", 3);
            CastingWorkspaceInputs inputs = ItemInputs(live);
            PlannedCasting original = SavedGroupCasting("cast-4", 1, oldAbility, "unit-sayan");
            string directory = StoreItemPlan(root, "reassign-" + oldKind, ItemPlan(
                SavedGroupCasting("cast-0", 0, rule, "unit-sayan"), original));
            UI.CastingWorkspaceSession session = OpenItemPlan(directory, inputs);
            string before = session.DocumentIntentSignature();
            ResolvedCasting stale = session.CompilePlan(inputs).CastingById("cast-4");
            Expect(stale.Provider == null && stale.ReadinessReasons.Any(reason => reason.StartsWith(
                oldKind == SourceKind.Item ? ItemSourceResolution.LegacySession : ItemSourceResolution.LegacyFact,
                StringComparison.Ordinal)) && session.DocumentIntentSignature() == before,
                "An old selection was silently reinterpreted or misreported.");

            session.FocusGraphCasting("cast-4");
            Expect(session.ClickGraphSource(live.Provider.Key.Canonical, inputs).Outcome ==
                UI.CastingGraphClickOutcome.DraftConfigured && session.DocumentIntentSignature() == before,
                "An ordinary source-row click repaired the focused casting implicitly.");
            session.FocusGraphCasting("cast-4");
            Expect(session.BeginChangeProvider().Applied, "arm provider change");
            Expect(session.ClickGraphSource(live.Provider.Key.Canonical, inputs).Outcome ==
                UI.CastingGraphClickOutcome.ProviderChanged, "The explicit reassignment was refused.");
            PlannedCasting repaired = session.Document.Castings.Single(value => value.CastingId == "cast-4");
            Expect(repaired.Ability.Equals(rule) && repaired.RoutineId == original.RoutineId &&
                repaired.Order == original.Order && repaired.CasterUnitId == original.CasterUnitId &&
                repaired.TargetMode == original.TargetMode && repaired.Origin.IsCasterCentered &&
                repaired.ExistingEffectPolicy == original.ExistingEffectPolicy &&
                repaired.IgnoredPresenceMarkers.SequenceEqual(original.IgnoredPresenceMarkers) &&
                repaired.Enhancements.Single().EnhancementId == "optional-rod" &&
                !repaired.Enhancements.Single().Required &&
                repaired.TargetingModifiers.Single().ModifierId == "unused-modifier" &&
                repaired.State == original.State && session.Document.Castings.Count == 2,
                "Reassignment changed more than the source.");
            Expect(!session.IsDirty, "The reassignment was not saved.");

            Expect(session.Undo() && session.DocumentIntentSignature() == before, "Undo did not restore the old source.");
            Expect(new UI.CastingWorkspaceSession(directory, ItemPlanCampaign).DocumentIntentSignature() == before,
                "Undo was not persisted.");
            session.FocusGraphCasting("cast-4");
            session.BeginChangeProvider();
            session.ClickGraphSource(live.Provider.Key.Canonical, inputs);

            LiveItemCopy reloaded = Copy("unit-sayan", rule, "session-item-after-repair", 3);
            CastingWorkspaceInputs after = ItemInputs(reloaded);
            ResolvedCasting resolved = new UI.CastingWorkspaceSession(directory, ItemPlanCampaign)
                .CompilePlan(after).CastingById("cast-4");
            Expect(resolved.IsExecutable && resolved.Provider.Canonical == reloaded.Provider.Key.Canonical,
                "The one-time repair did not survive the next load: " +
                string.Join(",", resolved.ReadinessReasons.ToArray()));
        }

        private static void TestItemSourceCorruptSelections()
        {
            CastingWorkspaceInputs inputs = ItemInputs(Copy("unit-sayan", ItemRule("signet"), "session-item-live", 3));
            foreach (string corrupt in new[] { string.Empty, "equipped-item:", "equipped-item:signet@", "equipped-item:signet@Pocket", "garbage" })
            {
                var ability = new AbilityKey(ItemSourceAbilityGuid, string.Empty, 0, SourceKind.Item, corrupt);
                ResolvedCasting casting = CompileOneItem(ThroughPlanFile(ItemPlan(
                    SavedGroupCasting("cast-1", 0, ability, "unit-sayan"))), inputs);
                Expect(casting.Provider == null && casting.ReadinessReasons.Contains(
                    ItemSourceResolution.Invalid + ":unit-sayan"),
                    "A corrupt selection was not refused: '" + corrupt + "'.");
            }
            Expect(ItemSourceSelector.ForDiscoveredItem("x", "Ring2", 1) == ItemSourceSelector.ForEquippedType("x") &&
                ItemSourceSelector.ForDiscoveredItem("x", "Ring2", 2) == ItemSourceSelector.ForEquippedSlot("x", "Ring2") &&
                ItemSourceSelector.ForDiscoveredItem("x", null, 2) == ItemSourceSelector.ForEquippedType("x"),
                "Discovery published the wrong selection rule.");
            Expect(ItemSourceSelector.Parse(ItemSourceSelector.ForEquippedSlot("x", "Quick3")).Kind ==
                ItemSelectionKind.EquippedSlot && ItemSourceSelector.SlotLabel("Set1Secondary") == "Weapon set 2 off hand" &&
                ItemSourceSelector.Parse("equipped-item:x").ItemBlueprintGuid == "x",
                "A valid selector did not parse.");
        }

        private static void TestItemSourceWording(string root)
        {
            var old = new AbilityKey(ItemSourceAbilityGuid, string.Empty, 0, SourceKind.Item, "session-item-old");
            CastingWorkspaceInputs inputs = ItemInputs(Copy("unit-sayan", ItemRule("signet"), "session-item-live", 3));
            string directory = StoreItemPlan(root, "wording", ItemPlan(SavedGroupCasting("cast-4", 0, old, "unit-sayan")));
            UI.CastingWorkspaceSession session = OpenItemPlan(directory, inputs);
            session.FocusGraphCasting("cast-4");
            UI.CastingGraphView view = session.BuildGraph(inputs);
            UI.CastingGraphCasting chip = view.CastingById("cast-4");
            Expect(chip.NeedsItemSourceChoice && chip.StatusLabel == UI.CastingGraphText.ItemSourceNeeded &&
                string.IsNullOrEmpty(chip.SourceProviderKey),
                "An unresolved item source was not shown as needing a source.");
            Expect(view.CasterById("unit-sayan").Note.Contains("Change caster/source") &&
                view.Inspector.ItemSourceNote.Contains("Change caster/source") &&
                view.Inspector.Reasons.All(reason => !reason.Contains("cannot cast")),
                "The unresolved source was not explained with its repair.");
            foreach (string code in new[] { ItemSourceResolution.Missing, ItemSourceResolution.Ambiguous,
                ItemSourceResolution.SlotEmpty, ItemSourceResolution.LegacySession, ItemSourceResolution.LegacyFact,
                ItemSourceResolution.Invalid })
            {
                string text = UI.WorkspaceReasonText.Describe(code + ":detail");
                Expect(text.Contains("Change caster/source") && !text.Contains("cannot cast") &&
                    !text.Contains("no casts left") && !text.Contains("prepared"),
                    "Reason text for " + code + " is not truthful: " + text);
            }
            Expect(UI.WorkspaceReasonText.Describe("resource-pool-exhausted:item") == "no casts left",
                "Exhausted charges changed meaning.");

            CastingWorkspaceInputs resolvedInputs = ItemInputs(Copy("unit-sayan", ItemRule("signet"), "session-item-live", 3));
            string resolvedDirectory = StoreItemPlan(root, "wording-resolved",
                ItemPlan(SavedGroupCasting("cast-4", 0, ItemRule("signet"), "unit-sayan")));
            UI.CastingWorkspaceSession resolvedSession = OpenItemPlan(resolvedDirectory, resolvedInputs);
            resolvedSession.FocusGraphCasting("cast-4");
            UI.CastingGraphView resolvedView = resolvedSession.BuildGraph(resolvedInputs);
            WorkspaceSourceOption buff = resolvedView.Catalogue.Single().Source;
            Expect(buff.DisplayName == "Bless" && resolvedView.SelectedSourceCaption == "Bless" &&
                WorkspaceSourceLabels.Matches(buff, "signet") &&
                resolvedView.Inspector.ItemSourceNote.Contains("Blessed Signet"),
                "The catalogue must name the granted spell and the inspector must identify the item.");
            Expect(resolvedView.Inspector.ItemSourceNote.Contains("whichever copy") &&
                !resolvedView.Inspector.ItemSourceNote.Contains("select again") &&
                resolvedView.Catalogue.All(entry => !entry.Label.Contains("select again")),
                "A resolved source kept the old reselection warning or hid its rule.");
        }

        // A ring grants the same child as a directly prepared spell. Either
        // provider can sort first, and the translated spell can sort on
        // either side of the ring. Neither order should edit an existing plan.
        private static void TestMixedDirectSpellAndItem(string root)
        {
            const string ring = "Ring of Power";
            var itemKey = new AbilityKey("a7da3ba438104506b788249f024361fd",
                "7c5d556b9a5883048bf030e20daebe31", 0, SourceKind.Item,
                ItemSourceSelector.ForEquippedType("bbfe969c65a24855b3977b8ecf4e0c9b"));
            var bookKey = new AbilityKey(itemKey.BaseAbilityGuid, itemKey.VariantGuid, 0, SourceKind.Spellbook, "");
            var slots = new ResourcePoolSnapshot("slots", ResourcePoolKind.SpontaneousLevel, 3, 3, null);
            var free = new ResourcePoolSnapshot("ring", ResourcePoolKind.Unlimited, 0, 0, null);
            foreach (string spell in new[] { "Stoneskin, Communal", "Peau de pierre, commune" })
            foreach (bool itemFirst in new[] { true, false })
            {
                var item = new ProviderSnapshot(new ProviderKey(itemFirst ? "a" : "b", "", itemKey, "ring"),
                    ring + " — " + spell, 0, free.PoolKey, 0, null, description: "Ring text",
                    durationText: "Ring duration", sourceDisplayName: ring);
                var book = new ProviderSnapshot(new ProviderKey(itemFirst ? "b" : "a", "book", bookKey, "level-5"),
                    spell, 5, slots.PoolKey, 1, null, description: "Spell text",
                    durationText: "Spell duration", sourceDisplayName: spell, inspectVariantInCatalogue: true);
                var party = DuplicateItemInputs(new[] { item, book }.OrderBy(p => p.Key.Canonical,
                    StringComparer.Ordinal), new[] { free, slots });
                string directory;
                var session = DuplicateItemSession(root, "mixed-" + spell[0] + "-" + itemFirst, out directory);
                var row = session.BuildGraph(party.Inputs).Catalogue.Single();
                Expect(row.Label == spell && WorkspaceSourceLabels.Matches(row.Source, ring) &&
                    row.Source.Description == "Spell text" && row.Source.DurationText == "Spell duration" &&
                    WorkspaceSourceLabels.MatchesCategory(row.Source, PlannerSourceCategory.Spells) &&
                    WorkspaceSourceLabels.MatchesCategory(row.Source, PlannerSourceCategory.Other) &&
                    party.Inputs.InspectVariantInCatalogue(row.Source.IconAbility),
                    "The shared row lost the spell, its description or the equipment search: " + row.Label);
                AddDuplicateItemCasting(session, party, item, "item-target-1");
                Expect(itemKey.Equals(session.Document.Castings.Single().Ability) &&
                    !party.Inputs.InspectVariantInCatalogue(itemKey),
                    "The catalogue spell replaced an explicit ring choice.");

                // Both keys have appeared as Classic representatives. Reload a
                // profile containing one of each under the same shared source.
                var profile = BuffPlannerProfile.CreateDefault(DuplicateItemCampaign);
                profile.Routines[0].Assignments.Add(Assignment(row.SourceId, itemKey, new[] { "item-target-1" }));
                profile.Routines[1].Assignments.Add(Assignment(row.SourceId, bookKey, new[] { "item-target-2" }));
                var repository = new ProfileRepository(directory);
                repository.Save(profile);
                var loaded = repository.Load(DuplicateItemCampaign);
                int saves = 0;
                Action<BuffPlannerProfile> save = value => { saves++; repository.Save(value); };
                var classic = new PlannerSetupModel(loaded.Profile, party.Snapshot, new ActiveEffectSnapshot(null),
                    party.Effects, party.Options, save);
                CatalogFilterDiagnostics diagnostics;
                var filter = new CatalogFilterState { Search = ring };
                var found = filter.Apply(classic, "long", out diagnostics).Single();
                Expect(found.DisplayName == spell && found.Description == "Spell text" &&
                    found.DurationText == "Spell duration", "Classic lost the spell text or ring search.");
                Expect(saves == 0 && loaded.PrimarySha256 == repository.Load(DuplicateItemCampaign).PrimarySha256 &&
                    itemKey.Equals(classic.Profile.Routines[0].Assignments.Single().Ability.ToKey()) &&
                    bookKey.Equals(classic.Profile.Routines[1].Assignments.Single().Ability.ToKey()),
                    "Displaying " + spell + " changed a valid Classic assignment.");

                var remaining = DuplicateItemInputs(new[] { book }, new[] { slots });
                new PlannerSetupModel(classic.Profile, remaining.Snapshot, new ActiveEffectSnapshot(null),
                    remaining.Effects, remaining.Options, save);
                Expect(saves == 1 && bookKey.Equals(repository.Load(DuplicateItemCampaign).Profile
                    .Routines[0].Assignments.Single().Ability.ToKey()),
                    "Removing the ring failed to rebind the missing Classic representative.");
            }
        }

        private static void TestItemSourceDiagnostics(string root)
        {
            var old = new AbilityKey(ItemSourceAbilityGuid, string.Empty, 0, SourceKind.Item, "session-item-old");
            CastingWorkspaceInputs inputs = ItemInputs(Copy("unit-sayan", ItemRule("signet"), "session-item-live", 3));
            string directory = StoreItemPlan(root, "diagnostics", ItemPlan(SavedGroupCasting("cast-4", 0, old, "unit-sayan")));
            UI.CastingWorkspaceSession session = OpenItemPlan(directory, inputs);
            var lines = new List<string>();
            session.DiagnosticLog = lines.Add;
            session.CompilePlan(inputs);
            session.BuildGraph(inputs);
            session.BuildGraph(ItemInputs(Copy("unit-sayan", ItemRule("signet"), "session-item-live", 3)));
            Expect(lines.Count == 1 && lines[0].StartsWith("[KBP-ITEM-SOURCE] resolution;casting=cast-4", StringComparison.Ordinal) &&
                lines[0].Contains("caster=unit-sayan") && lines[0].Contains("saved=Item:session-item-old") &&
                lines[0].Contains(ItemSourceResolution.LegacySession) && lines[0].Contains("session-item-live"),
                "Diagnostics did not report exactly one complete line: " + string.Join(" || ", lines.ToArray()));
            session.FocusGraphCasting("cast-4");
            session.BeginChangeProvider();
            session.ClickGraphSource(inputs.ProviderOptions.Single().Provider.Key.Canonical, inputs);
            Expect(lines.Any(line => line.Contains("reassigned;casting=cast-4") && line.Contains("from=Item:session-item-old")),
                "The explicit reassignment was not recorded.");
        }

        private static void TestItemSourceExecutionBinding()
        {
            ItemEntity item;
            AbilityData before = ItemSourceFixture(3, out item);
            CastingPlanDocument saved;
            ExplicitCastingPlan plan;
            CastingApplyDecision decision;
            NativeFactProjection(before, 1, out saved, out plan, out decision);
            ItemEntity loaded = ReloadItemThroughSaveContract(item, item.Blueprint);
            AbilityData after = ItemAbilityAfterLoad(loaded, before);
            CastingPlanDocument retained;
            ExplicitStepConversion projection = NativeFactProjection(after, 1, out retained, out plan, out decision, saved);
            Expect(projection.Converted, "The reconstructed item did not project: " + projection.Refusal);
            var runtime = new NativeFactRuntime(after);
            CastingExecutionHost host = NativeFactHost(runtime, false);
            new NativeCastingDispatchBoundary(host, () => null).Submit(plan, decision, "long", projection);
            while (host.IsRunning) host.Pump();
            Expect(host.LastReport.Succeeded && runtime.Submissions == 1 && loaded.Charges == 2 && item.Charges == 3,
                "Discovery, reservation, binding and native spending disagreed about the live item.");
            KingmakerFactResource live = ReadNativeFact(after);
            ProviderSnapshot provider = ItemSourceProvider(after, live);
            ItemEntity otherItem;
            AbilityData other = ItemSourceFixture(3, out otherItem);
            Expect(KingmakerFactResources.ValidateBinding("unit-cleric", other, other, provider.Key, null) != null,
                "Execution bound to a different live copy than the one planned.");
        }

        private static void TestItemSourceSlotBinding()
        {
            ItemEntity item;
            AbilityData data = ItemSourceFixture(3, out item);
            var body = NativeObject<UnitBody>();
            var ringOne = NativeObject<EquipmentSlot<BlueprintItemEquipmentRing>>();
            var ringTwo = NativeObject<EquipmentSlot<BlueprintItemEquipmentRing>>();
            SetNative(body, "Ring1", ringOne);
            SetNative(body, "Ring2", ringTwo);
            SetNative(data.Caster, "Body", body);
            SetNative(item, "HoldingSlot", ringTwo);
            Expect(KingmakerFactResources.EquippedSlotId(data.Caster, item) == "Ring2", "The worn slot was not located.");
            KingmakerFactResource resource = ReadNativeFact(data);
            var key = new ProviderKey("unit-cleric", string.Empty, ItemSlotRule(ItemSourceItemGuid, "Ring2"), resource.InstanceId);
            Expect(KingmakerFactResources.ValidateBinding("unit-cleric", data, data, key, null) == null,
                "The slot rule refused the item in its slot.");
            SetNative(item, "HoldingSlot", ringOne);
            Expect(KingmakerFactResources.ValidateBinding("unit-cleric", data, data, key, null) != null,
                "The slot rule bound an item in another slot.");
        }

        // Authors a Ring 2 selection while two copies are equipped, then
        // returns the plan directory as saved through the real session.
        private static string AuthorRingTwoCasting(string root, string name, string type, out string castingId)
        {
            LiveItemCopy[] both =
            {
                Copy("unit-sayan", ItemSlotRule(type, "Ring1"), "session-item-one", 3, type, "Ring1"),
                Copy("unit-sayan", ItemSlotRule(type, "Ring2"), "session-item-two", 3, type, "Ring2")
            };
            CastingWorkspaceInputs inputs = ItemInputs(both);
            string directory = StoreItemPlan(root, name, ItemPlan());
            UI.CastingWorkspaceSession session = OpenItemPlan(directory, inputs);
            session.SelectGraphCaster("unit-sayan", inputs);
            Expect(session.SelectGraphSource(both[1].Provider.Key.Canonical, inputs).Applied, "select Ring 2");
            UI.CastingGraphEditResult added = session.AddGraphCasting("unit-sayan", inputs);
            Expect(added.Applied, "add the Ring 2 casting");
            session.Save();
            castingId = added.CastingId;
            return directory;
        }

        private static void TestItemSourceSingleRemainingCopyToggle(string root)
        {
            const string Type = "signet";
            string castingId;
            string directory = AuthorRingTwoCasting(root, "toggle-single", Type, out castingId);
            LiveItemCopy remaining = Copy("unit-sayan", ItemRule(Type), "session-item-left", 3, Type, "Ring2");
            CastingWorkspaceInputs after = ItemInputs(remaining);
            UI.CastingWorkspaceSession reopened = OpenItemPlan(directory, after);
            Expect(reopened.BuildGraph(after).CastingById(castingId).Readiness == ResolvedCastingReadiness.Ready,
                "The Ring 2 casting did not resolve to the sole remaining copy.");
            Expect(reopened.SelectGraphSource(remaining.Provider.Key.Canonical, after).Applied, "select remaining source");
            Expect(reopened.BuildGraph(after).TargetById("unit-sayan").Action == UI.CastingGraphRecipientAction.Remove,
                "The recipient did not recognize its existing casting.");
            UI.CastingGraphClickResult click = reopened.ClickGraphRecipient("unit-sayan", after);
            Expect(click.Outcome == UI.CastingGraphClickOutcome.Removed && click.CastingId == castingId &&
                reopened.Document.Castings.Count == 0,
                "The click did not remove the existing casting: " + click.Outcome + ", castings=" +
                reopened.Document.Castings.Count);
            Expect(new UI.CastingWorkspaceSession(directory, ItemPlanCampaign).Document.Castings.Count == 0,
                "A second casting was persisted.");

            // The direct add path has the same guard, and leaves the rule intact.
            directory = AuthorRingTwoCasting(root, "guard-single", Type, out castingId);
            reopened = OpenItemPlan(directory, after);
            reopened.SelectGraphSource(remaining.Provider.Key.Canonical, after);
            UI.CastingGraphEditResult direct = reopened.AddGraphCasting("unit-sayan", after);
            Expect(!direct.Applied && direct.ShowedExisting && direct.CastingId == castingId &&
                reopened.Document.Castings.Single().Ability.Equals(ItemSlotRule(Type, "Ring2")),
                "The add guard allowed a duplicate or rewrote the saved slot rule.");

            // Neighbours from the review's table: both must keep toggling off.
            LiveItemCopy single = Copy("unit-sayan", ItemRule(Type), "session-item-solo", 3);
            CastingWorkspaceInputs singleInputs = ItemInputs(single);
            string ordinary = StoreItemPlan(root, "toggle-ordinary", ItemPlan(
                SavedGroupCasting("cast-1", 0, ItemRule(Type), "unit-sayan")));
            UI.CastingWorkspaceSession plain = OpenItemPlan(ordinary, singleInputs);
            plain.SelectGraphSource(single.Provider.Key.Canonical, singleInputs);
            Expect(plain.ClickGraphRecipient("unit-sayan", singleInputs).Outcome == UI.CastingGraphClickOutcome.Removed &&
                plain.Document.Castings.Count == 0, "An ordinary single-copy casting stopped toggling off.");

            directory = AuthorRingTwoCasting(root, "toggle-both", Type, out castingId);
            LiveItemCopy[] both =
            {
                Copy("unit-sayan", ItemSlotRule(Type, "Ring1"), "session-item-c", 3, Type, "Ring1"),
                Copy("unit-sayan", ItemSlotRule(Type, "Ring2"), "session-item-d", 3, Type, "Ring2")
            };
            CastingWorkspaceInputs bothInputs = ItemInputs(both);
            UI.CastingWorkspaceSession stillTwo = OpenItemPlan(directory, bothInputs);
            stillTwo.SelectGraphSource(both[1].Provider.Key.Canonical, bothInputs);
            Expect(stillTwo.ClickGraphRecipient("unit-sayan", bothInputs).Outcome == UI.CastingGraphClickOutcome.Removed &&
                stillTwo.Document.Castings.Count == 0, "A slot casting with both copies equipped stopped toggling off.");
        }

        private static void TestItemSourceSlotSurvivesCompilation()
        {
            ItemEntity item;
            AbilityData data = ItemSourceFixture(3, out item);
            var body = NativeObject<UnitBody>();
            var ringOne = NativeObject<EquipmentSlot<BlueprintItemEquipmentRing>>();
            var ringTwo = NativeObject<EquipmentSlot<BlueprintItemEquipmentRing>>();
            SetNative(body, "Ring1", ringOne);
            SetNative(body, "Ring2", ringTwo);
            SetNative(data.Caster, "Body", body);
            SetNative(item, "HoldingSlot", ringTwo);
            KingmakerFactResource resource = ReadNativeFact(data);
            // Discovery's view of the sole remaining copy: the plain rule,
            // with its slot published alongside.
            var provider = new ProviderSnapshot(new ProviderKey("unit-cleric", string.Empty,
                    new AbilityKey(ItemSourceAbilityGuid, string.Empty, 0, SourceKind.Item, resource.Selector),
                    resource.InstanceId), "Bless", 0, resource.Pool.PoolKey, resource.Cost, null, null, 1, 10,
                string.Empty, string.Empty, "Blessed Signet", 0, string.Empty,
                ItemSourceSelector.ForEquippedSlot(ItemSourceItemGuid, "Ring2"));
            UnitSnapshot[] units = new[] { "unit-cleric", "unit-t1" }.Select(id => new UnitSnapshot(id, id, false,
                string.Empty, new TargetValidationSnapshot(true, true, true, true))).ToArray();
            var snapshot = new PartyProviderSnapshot(units, new[] { provider }, new[] { resource.Pool });
            var options = new[] { new ProviderPlanningOption(provider, units.Select(unit => unit.UnitId),
                new[] { "unit-cleric" }, 1, 10) };
            EffectExpression expression = Leaf("signet-buff");
            var effects = new Dictionary<string, EffectExpression>(StringComparer.Ordinal)
            {
                { ItemPlanSource, expression }, { provider.Key.Ability.Canonical, expression }
            };
            CastingPlanDocument saved = ThroughPlanFile(CastingDocument(DirectCasting("cast-1", "long",
                "unit-cleric", "unit-t1", ItemPlanSource, ItemSlotRule(ItemSourceItemGuid, "Ring2"))));
            ExplicitCastingPlan plan = new ExplicitCastingCompiler().Compile(saved, snapshot, options, effects,
                new CastEnhancementSnapshot[0]);
            Expect(plan.Castings.Single().IsExecutable, "The slot rule did not resolve to its occupant.");
            ExplicitStepConversion conversion = ExplicitCastingStepConverter.Convert(plan,
                new CastingExecutionGate().Evaluate(plan, CastingApplyMode.Ordinary, "long"), options, effects);
            Expect(conversion.Converted, "conversion: " + conversion.Refusal);
            CastStep step = conversion.Plan.Steps.Single();
            Expect(step.Provider.Equals(provider.Key) &&
                step.RequiredItemSelector == ItemSourceSelector.ForEquippedSlot(ItemSourceItemGuid, "Ring2") &&
                conversion.CanonicalContract.Contains("requiredItemSelector"),
                "The authored slot rule did not travel with the live provider.");
            Expect(KingmakerFactResources.ValidateBinding("unit-cleric", data, data, step.Provider,
                    step.Reservation, step.RequiredItemSelector) == null,
                "Execution refused the item still in its saved slot.");
            SetNative(item, "HoldingSlot", ringOne);
            string refusal = KingmakerFactResources.ValidateBinding("unit-cleric", data, data, step.Provider,
                step.Reservation, step.RequiredItemSelector);
            Expect(refusal != null && refusal.Contains("left-saved-slot"),
                "Execution accepted the item after it left the slot the casting requires: " + (refusal ?? "accepted"));
        }

        private static void TestItemSourceUnresolvedCastingIsNotDoubled(string root)
        {
            const string Type = "signet";
            LiveItemCopy remaining = Copy("unit-sayan", ItemRule(Type), "session-item-left", 3, Type, "Ring2");
            CastingWorkspaceInputs oneCopy = ItemInputs(remaining);
            LiveItemCopy[] copies =
            {
                Copy("unit-sayan", ItemSlotRule(Type, "Ring1"), "session-item-a", 3, Type, "Ring1"),
                Copy("unit-sayan", ItemSlotRule(Type, "Ring2"), "session-item-b", 3, Type, "Ring2")
            };
            CastingWorkspaceInputs twoCopies = ItemInputs(copies);
            var cases = new[]
            {
                new { Name = "slot-empty", Saved = ItemSlotRule(Type, "Ring1"), Inputs = oneCopy, Row = remaining },
                new { Name = "ambiguous", Saved = ItemRule(Type), Inputs = twoCopies, Row = copies[1] }
            };
            foreach (var item in cases)
            {
                string directory = StoreItemPlan(root, "unresolved-" + item.Name, ItemPlan(
                    SavedGroupCasting("cast-1", 0, item.Saved, "unit-sayan")));
                UI.CastingWorkspaceSession session = OpenItemPlan(directory, item.Inputs);
                string before = session.DocumentIntentSignature();
                Expect(session.SelectGraphSource(item.Row.Provider.Key.Canonical, item.Inputs).Applied, "select row");
                UI.CastingGraphTargetNode portrait = session.BuildGraph(item.Inputs).TargetById("unit-sayan");
                Expect(portrait.Action == UI.CastingGraphRecipientAction.InspectItemSource &&
                    portrait.Hint.Contains("needs its source"),
                    item.Name + ": the unresolved casting was not surfaced: " + portrait.Action);
                UI.CastingGraphClickResult click = session.ClickGraphRecipient("unit-sayan", item.Inputs);
                Expect(click.Outcome == UI.CastingGraphClickOutcome.Focused && click.CastingId == "cast-1" &&
                    session.DocumentIntentSignature() == before,
                    item.Name + ": the click changed the plan: " + click.Outcome);
                session.SelectGraphSource(item.Row.Provider.Key.Canonical, item.Inputs);
                UI.CastingGraphEditResult direct = session.AddGraphCasting("unit-sayan", item.Inputs);
                Expect(!direct.Applied && direct.ShowedExisting && session.Document.Castings.Count == 1,
                    item.Name + ": the add path doubled an unresolved casting.");
            }

            // Two resolved copies stay independent sources on one recipient.
            string independent = StoreItemPlan(root, "unresolved-independent", ItemPlan(
                SavedGroupCasting("cast-1", 0, ItemSlotRule(Type, "Ring1"), "unit-sayan")));
            UI.CastingWorkspaceSession both = OpenItemPlan(independent, twoCopies);
            both.SelectGraphSource(copies[1].Provider.Key.Canonical, twoCopies);
            Expect(both.BuildGraph(twoCopies).TargetById("unit-sayan").Action == UI.CastingGraphRecipientAction.Add,
                "A different live copy was treated as the same source.");

            // Moving another casting onto this recipient honours the same comparison.
            var direct2 = new PlannedCasting("cast-2", "long", 1, ItemPlanSource, ItemSlotRule(Type, "Ring2"),
                "unit-sayan", null, CastingTargetMode.DirectTarget, "unit-raine", null, null, null, null,
                ExistingEffectPolicy.Overwrite, null, CastingAuthoringState.Ready, null);
            var direct1 = new PlannedCasting("cast-1", "long", 0, ItemPlanSource, ItemRule(Type),
                "unit-sayan", null, CastingTargetMode.DirectTarget, "unit-tias", null, null, null, null,
                ExistingEffectPolicy.Overwrite, null, CastingAuthoringState.Ready, null);
            string retarget = StoreItemPlan(root, "unresolved-retarget", ItemPlan(direct1, direct2));
            UI.CastingWorkspaceSession moving = OpenItemPlan(retarget, oneCopy);
            moving.FocusGraphCasting("cast-2");
            Expect(moving.BeginChangeRecipient().Applied, "arm recipient change");
            UI.CastingGraphClickResult moved = moving.ClickGraphRecipient("unit-tias", oneCopy);
            Expect(moved.Outcome == UI.CastingGraphClickOutcome.Refused &&
                moved.Edit.Reason.StartsWith("recipient-already-has-casting", StringComparison.Ordinal),
                "A retarget doubled the same live source on one recipient: " + moved.Outcome);
        }

        private static void TestItemSourceSingleRemainingCopyInspector(string root)
        {
            const string Type = "signet";
            string castingId;
            string directory = AuthorRingTwoCasting(root, "inspector-single", Type, out castingId);
            CastingWorkspaceInputs after = ItemInputs(
                Copy("unit-sayan", ItemRule(Type), "session-item-left", 3, Type, "Ring2"));
            UI.CastingWorkspaceSession reopened = OpenItemPlan(directory, after);
            reopened.FocusGraphCasting(castingId);
            string note = reopened.BuildGraph(after).Inspector.ItemSourceNote;
            Expect(note.Contains("Ring 2") && note.Contains("Blessed Signet") && !note.Contains("whichever"),
                "The inspector did not state the saved slot rule: " + note);
        }
    }
}
