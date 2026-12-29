using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.UI
{
    // Read models of the casting-graph workspace (addendum v1.1): for the
    // selected buff, casters with their exact sources, one chip and one
    // connection per planned casting, and the targets. Everything here is
    // derived from the canonical document and the compiled plans each
    // refresh; nothing is persisted and the view keeps no ledger of its own.

    public sealed class CastingGraphRoutineTab
    {
        internal CastingGraphRoutineTab(string routineId, string name, int castingCount, bool selected)
        {
            RoutineId = routineId ?? string.Empty;
            Name = string.IsNullOrWhiteSpace(name) ? RoutineId : name;
            CastingCount = castingCount;
            Selected = selected;
        }

        public string RoutineId { get; private set; }
        public string Name { get; private set; }
        public int CastingCount { get; private set; }
        public bool Selected { get; private set; }
    }

    public sealed class CastingGraphCatalogueEntry
    {
        internal CastingGraphCatalogueEntry(WorkspaceSourceOption source, int routineCount,
            int planCount)
        {
            Source = source ?? throw new ArgumentNullException("source");
            RoutineCount = routineCount;
            PlanCount = planCount;
        }

        public WorkspaceSourceOption Source { get; private set; }
        public string SourceId { get { return Source.SourceId; } }
        public string Label { get { return Source.Label; } }
        public bool Selected { get { return Source.Selected; } }
        // Castings of this buff in the selected routine, and in the whole plan.
        public int RoutineCount { get; private set; }
        public int PlanCount { get; private set; }
    }

    // One exact way a caster can cast the selected buff (a spellbook level,
    // an item or an ability resource) and what the WHOLE plan leaves of it.
    public sealed class CastingGraphSourceRow
    {
        internal CastingGraphSourceRow(
            string providerKey, string casterUnitId, string label, string detail,
            string poolKey, string poolLabel, ResourcePoolKind? poolKind,
            CastingCapacityEstimate capacity, string capacityText, bool pinnable,
            string blockedReason, bool selected, bool group,
            string description = "", string durationText = "")
        {
            ProviderKey = providerKey ?? string.Empty;
            CasterUnitId = casterUnitId ?? string.Empty;
            Label = label ?? string.Empty;
            Detail = detail ?? string.Empty;
            PoolKey = poolKey ?? string.Empty;
            PoolLabel = poolLabel ?? string.Empty;
            PoolKind = poolKind;
            Capacity = capacity;
            CapacityText = capacityText ?? string.Empty;
            Pinnable = pinnable;
            BlockedReason = blockedReason ?? string.Empty;
            Selected = selected;
            IsGroup = group;
            Description = description ?? string.Empty;
            DurationText = durationText ?? string.Empty;
        }

        public string ProviderKey { get; private set; }
        public string CasterUnitId { get; private set; }
        // "Bard level 2", "Mutagen", "Wand of Shield".
        public string Label { get; private set; }
        // Full provider description (spellbook, slot kind, caster level).
        public string Detail { get; private set; }
        public string PoolKey { get; private set; }
        // The pool that controls the count ("level 2 spell slot").
        public string PoolLabel { get; private set; }
        public ResourcePoolKind? PoolKind { get; private set; }
        public CastingCapacityEstimate Capacity { get; private set; }
        // "3 of 4 casts remaining", "1 exact slot ready", PlannerText.Get("graph.capacity.unlimited").
        public string CapacityText { get; private set; }
        // False when the casting could not record which of two identical
        // entries it means (the same spell at two levels of one book).
        public bool Pinnable { get; private set; }
        // Why a new casting from this source cannot be added now (empty when
        // it can): no casts left, material unavailable, not pinnable.
        public string BlockedReason { get; private set; }
        public bool Selected { get; private set; }
        // The ability reaches a group from one origin (one casting, several
        // beneficiaries); otherwise it has one direct target.
        public bool IsGroup { get; private set; }
        // The exact concrete variant's native localized description and
        // duration (read-only spell facts for the right-click inspect).
        public string Description { get; private set; }
        public string DurationText { get; private set; }
        // Labels of this caster's other rows drawing on the same pool: their
        // counts are alternatives, never a sum.
        public IReadOnlyList<string> SharedPoolWith { get { return _sharedPoolWith; } }
        internal readonly List<string> _sharedPoolWith = new List<string>();
        public bool Usable { get { return BlockedReason.Length == 0; } }
    }

    public sealed class CastingGraphCasterNode
    {
        internal CastingGraphCasterNode(string unitId, string displayName, bool selected,
            IEnumerable<CastingGraphSourceRow> sources, string note, bool unresolved)
        {
            UnitId = unitId ?? string.Empty;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? UnitId : displayName;
            Selected = selected;
            Sources = new ReadOnlyCollection<CastingGraphSourceRow>(
                (sources ?? new CastingGraphSourceRow[0]).ToList());
            Note = note ?? string.Empty;
            IsUnresolved = unresolved;
        }

        public string UnitId { get; private set; }
        public string DisplayName { get; private set; }
        public bool Selected { get; private set; }
        public IReadOnlyList<CastingGraphSourceRow> Sources { get; private set; }
        // Readiness/availability summary for the caster as a whole.
        public string Note { get; private set; }
        // The anchor for imported castings that have no caster yet.
        public bool IsUnresolved { get; private set; }
    }

    // A targeting modifier the player may arm on the NEXT casting (between
    // the exact source and the target click) or on the FOCUSED casting
    // (its own inspector). Availability is judged with the same pure
    // resolver the compiler uses, so the shown reason is the reason the
    // cast would give. v1.2 §7 / E16.
    public sealed class CastingGraphModifierOption
    {
        internal CastingGraphModifierOption(string modifierId, string title, string detail,
            string costText, bool selected, bool available, string unavailableReason)
        {
            ModifierId = modifierId ?? string.Empty;
            Title = string.IsNullOrWhiteSpace(title) ? ModifierId : title;
            Detail = detail ?? string.Empty;
            CostText = costText ?? string.Empty;
            Selected = selected;
            Available = available;
            UnavailableReason = unavailableReason ?? string.Empty;
        }

        public string ModifierId { get; private set; }
        public string Title { get; private set; }
        public string Detail { get; private set; }
        public string CostText { get; private set; }
        public bool Selected { get; private set; }
        public bool Available { get; private set; }
        // Empty when available; the honest reason otherwise (the caster
        // lacks the feature, the source is not verified, the spell can
        // already target others, ...).
        public string UnavailableReason { get; private set; }
    }

    public enum CastingGraphTargetLegality
    {
        // No source is selected, so legality is not known yet.
        Unknown,
        Legal,
        Illegal
    }

    // The session's authoritative interpretation of a recipient click. The
    // view renders this decision; the click handler executes the same one.
    public enum CastingGraphRecipientAction
    {
        Add,
        Remove,
        InspectGroupCoverage,
        InspectItemSource,
        Disambiguate,
        Retarget,
        Recentre,
        Refuse
    }

    public sealed class CastingGraphTargetNode
    {
        internal CastingGraphTargetNode(string unitId, string displayName,
            CastingGraphTargetLegality legality, string illegalReason,
            IEnumerable<string> castingIds, WorkspaceRecipientCoverage coverage, string hint,
            CastingGraphRecipientAction action = CastingGraphRecipientAction.Refuse)
        {
            UnitId = unitId ?? string.Empty;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? UnitId : displayName;
            Legality = legality;
            IllegalReason = illegalReason ?? string.Empty;
            CastingIds = new ReadOnlyCollection<string>((castingIds ?? new string[0]).ToList());
            Coverage = coverage;
            Hint = hint ?? string.Empty;
            Action = action;
        }

        public string UnitId { get; private set; }
        public string DisplayName { get; private set; }
        public CastingGraphTargetLegality Legality { get; private set; }
        public string IllegalReason { get; private set; }
        // Castings of the selected buff in the selected routine that reach
        // this unit directly or take it as their group origin.
        public IReadOnlyList<string> CastingIds { get; private set; }
        public WorkspaceRecipientCoverage Coverage { get; private set; }
        // What a click does now ("Adds a casting", "Shows casting #2", ...).
        public string Hint { get; private set; }
        public CastingGraphRecipientAction Action { get; private set; }
    }

    public sealed class CastingGraphCasting
    {
        internal CastingGraphCasting(
            string castingId, string routineId, int order, string casterUnitId,
            string sourceProviderKey, CastingTargetMode targetMode, string targetUnitId,
            IEnumerable<string> beneficiaries, IEnumerable<string> requiredCoverage,
            IEnumerable<string> coverageGaps, ResolvedCastingReadiness readiness,
            string statusLabel, string reasonText, IEnumerable<string> enhancementBadges,
            string costText, bool selected, CastingAuthoringState state, bool needsReview,
            bool shortInOnePass, bool redundantInOnePass = false,
            string spellDescription = "", string spellDurationText = "", string spellTitle = "",
            AbilityKey spellAbility = null)
        {
            SpellAbility = spellAbility;
            RedundantInOnePass = redundantInOnePass;
            SpellDescription = spellDescription ?? string.Empty;
            SpellDurationText = spellDurationText ?? string.Empty;
            SpellTitle = spellTitle ?? string.Empty;
            CastingId = castingId ?? string.Empty;
            RoutineId = routineId ?? string.Empty;
            Order = order;
            CasterUnitId = casterUnitId;
            SourceProviderKey = sourceProviderKey;
            TargetMode = targetMode;
            TargetUnitId = targetUnitId;
            Beneficiaries = new ReadOnlyCollection<string>((beneficiaries ?? new string[0]).ToList());
            RequiredCoverage = new ReadOnlyCollection<string>((requiredCoverage ?? new string[0]).ToList());
            CoverageGaps = new ReadOnlyCollection<string>((coverageGaps ?? new string[0]).ToList());
            Readiness = readiness;
            StatusLabel = statusLabel ?? string.Empty;
            ReasonText = reasonText ?? string.Empty;
            EnhancementBadges = new ReadOnlyCollection<string>(
                (enhancementBadges ?? new string[0]).ToList());
            CostText = costText ?? string.Empty;
            Selected = selected;
            State = state;
            NeedsReview = needsReview;
            ShortInOnePass = shortInOnePass;
        }

        public string CastingId { get; private set; }
        public string RoutineId { get; private set; }
        // Position in its routine (0-based); the chip shows Order + 1.
        public int Order { get; private set; }
        public string OrderLabel { get { return "#" + (Order + 1); } }
        // Null for an imported casting with no caster yet.
        public string CasterUnitId { get; private set; }
        // The exact source row the connection starts from; null when the
        // casting's source did not resolve (the line starts at the caster).
        public string SourceProviderKey { get; private set; }
        public CastingTargetMode TargetMode { get; private set; }
        // The direct target, or the group's origin unit (the caster itself
        // for a caster-centred casting).
        public string TargetUnitId { get; private set; }
        // Group only: predicted beneficiaries (derived branches, not castings).
        public IReadOnlyList<string> Beneficiaries { get; private set; }
        public IReadOnlyList<string> RequiredCoverage { get; private set; }
        public IReadOnlyList<string> CoverageGaps { get; private set; }
        public ResolvedCastingReadiness Readiness { get; private set; }
        public string StatusLabel { get; private set; }
        public string ReasonText { get; private set; }
        // This casting's exact native spell description/duration (for the
        // read-only right-click inspect on its chip).
        public string SpellDescription { get; private set; }
        public string SpellDurationText { get; private set; }
        // The casting's spell as the game names it (the source's localized
        // display name), for the right-click description's title (D12: the
        // title was the provider key's last segment, e.g. "heighten-0").
        public string SpellTitle { get; private set; }
        // The exact ability this casting casts (its provider's), for the
        // native description window.
        public AbilityKey SpellAbility { get; private set; }
        public IReadOnlyList<string> EnhancementBadges { get; private set; }
        public string CostText { get; private set; }
        public bool Selected { get; private set; }
        public CastingAuthoringState State { get; private set; }
        public bool NeedsReview { get; private set; }
        // The saved item selection found no live source: the repair is a
        // source choice, not a resource or capability problem.
        public bool NeedsItemSourceChoice { get; internal set; }
        // Ready in its routine alone, but short of a resource when every
        // routine runs in one pass.
        public bool ShortInOnePass { get; private set; }
        // Ready on its own, but an earlier identical casting in the one-pass
        // sequence already gives its recipients the effect, so with "skip if
        // active" it would be skipped and spend nothing.
        public bool RedundantInOnePass { get; private set; }
        public bool IsGroup { get { return TargetMode != CastingTargetMode.DirectTarget; } }
        // Castings sharing caster, source and target with this one (parallel
        // castings stay separate chips; the index keeps their lines apart).
        public int ParallelIndex { get; internal set; }
        public int ParallelCount { get; internal set; }
    }

    public sealed class CastingGraphEnhancementOption
    {
        internal CastingGraphEnhancementOption(
            string enhancementId, string name, string mechanism, string sourceName,
            bool selected, bool required, string unavailableReason, string costText,
            string poolLabel, int? poolRemaining, int? poolAvailable, string budgetText,
            string expectedEffect)
        {
            EnhancementId = enhancementId ?? string.Empty;
            Name = string.IsNullOrWhiteSpace(name) ? EnhancementId : name;
            Mechanism = mechanism ?? string.Empty;
            SourceName = sourceName ?? string.Empty;
            Selected = selected;
            Required = required;
            UnavailableReason = unavailableReason ?? string.Empty;
            CostText = costText ?? string.Empty;
            PoolLabel = poolLabel ?? string.Empty;
            PoolRemaining = poolRemaining;
            PoolAvailable = poolAvailable;
            BudgetText = budgetText ?? string.Empty;
            ExpectedEffect = expectedEffect ?? string.Empty;
        }

        public string EnhancementId { get; private set; }
        public string Name { get; private set; }
        // PlannerText.Get("graph.enhancement.rod") or PlannerText.Get("graph.enhancement.feature").
        public string Mechanism { get; private set; }
        // The item or feature that provides it.
        public string SourceName { get; private set; }
        public bool Selected { get; private set; }
        // Required on new castings; false only for imported optional intent.
        public bool Required { get; private set; }
        // Why it cannot be added to this casting (empty when it can).
        public string UnavailableReason { get; private set; }
        public string CostText { get; private set; }
        public string PoolLabel { get; private set; }
        // Uses left in its pool after the whole plan (null: unknown).
        public int? PoolRemaining { get; private set; }
        public int? PoolAvailable { get; private set; }
        public string BudgetText { get; private set; }
        public string ExpectedEffect { get; private set; }
        public bool CanAdd { get { return !Selected && UnavailableReason.Length == 0; } }
    }

    public sealed class CastingGraphInspector
    {
        internal CastingGraphInspector(PlannedCasting casting, CastingGraphCasting chip,
            string title, string headline, string casterName, string sourceLabel,
            string targetLabel, string routineName, int routineCount,
            IEnumerable<string> reasons, IEnumerable<string> reviewItems,
            IEnumerable<string> costLines, IEnumerable<CastingGraphEnhancementOption> enhancements,
            IEnumerable<WorkspaceProviderChoice> providers,
            IEnumerable<CastingGraphTargetNode> retargets, string coverageText,
            string description, string durationText,
            string limitation, IEnumerable<string> existingEffectNotes, string lastRun)
        {
            Casting = casting ?? throw new ArgumentNullException("casting");
            Chip = chip;
            Title = title ?? string.Empty;
            Headline = headline ?? string.Empty;
            CasterName = casterName ?? string.Empty;
            SourceLabel = sourceLabel ?? string.Empty;
            TargetLabel = targetLabel ?? string.Empty;
            RoutineName = routineName ?? string.Empty;
            RoutineCount = routineCount;
            VisiblePosition = casting.Order;
            Reasons = new ReadOnlyCollection<string>((reasons ?? new string[0]).ToList());
            ReviewItems = new ReadOnlyCollection<string>((reviewItems ?? new string[0]).ToList());
            CostLines = new ReadOnlyCollection<string>((costLines ?? new string[0]).ToList());
            Enhancements = new ReadOnlyCollection<CastingGraphEnhancementOption>(
                (enhancements ?? new CastingGraphEnhancementOption[0]).ToList());
            Providers = new ReadOnlyCollection<WorkspaceProviderChoice>(
                (providers ?? new WorkspaceProviderChoice[0]).ToList());
            Retargets = new ReadOnlyCollection<CastingGraphTargetNode>(
                (retargets ?? new CastingGraphTargetNode[0]).ToList());
            CoverageText = coverageText ?? string.Empty;
            Description = description ?? string.Empty;
            DurationText = durationText ?? string.Empty;
            ExecutionLimitation = limitation ?? string.Empty;
            ExistingEffectNotes = new ReadOnlyCollection<string>(
                (existingEffectNotes ?? new string[0]).ToList());
            LastRun = lastRun ?? string.Empty;
        }

        public PlannedCasting Casting { get; private set; }
        public string CastingId { get { return Casting.CastingId; } }
        // What this casting's item selection means, or how to repair it.
        public string ItemSourceNote { get; internal set; } = string.Empty;
        // Targeting modifiers (Share Transmutation) for THIS casting -
        // on/off with the same honest availability the compiler judges.
        public IReadOnlyList<CastingGraphModifierOption> Modifiers { get; internal set; }
        // The focused casting's exact native spell description/duration
        // (read-only facts for the right-click inspect).
        public string Description { get; private set; }
        public string DurationText { get; private set; }
        public CastingGraphCasting Chip { get; private set; }
        public string Title { get; private set; }
        public string Headline { get; private set; }
        public string CasterName { get; private set; }
        public string SourceLabel { get; private set; }
        public string TargetLabel { get; private set; }
        public string RoutineName { get; private set; }
        public int RoutineCount { get; private set; }
        // RoutineCount and VisiblePosition (from 0) count the castings of the
        // current party; Casting.Order is the saved position among them all.
        public int VisiblePosition { get; internal set; }
        public int RoutineHiddenCount { get; internal set; }
        public bool CanMoveEarlier { get { return VisiblePosition > 0; } }
        public bool CanMoveLater { get { return VisiblePosition < RoutineCount - 1; } }
        public IReadOnlyList<string> Reasons { get; private set; }
        public IReadOnlyList<string> ReviewItems { get; private set; }
        public IReadOnlyList<string> CostLines { get; private set; }
        public IReadOnlyList<CastingGraphEnhancementOption> Enhancements { get; private set; }
        // Every exact provider of this buff (to change caster or source).
        public IReadOnlyList<WorkspaceProviderChoice> Providers { get; private set; }
        // Units this casting may be moved to (legal for its own source).
        public IReadOnlyList<CastingGraphTargetNode> Retargets { get; private set; }
        public string CoverageText { get; private set; }
        public string ExecutionLimitation { get; private set; }
        public IReadOnlyList<string> ExistingEffectNotes { get; private set; }
        public string LastRun { get; private set; }
        public bool RecastsExisting
        {
            get { return Casting.ExistingEffectPolicy == ExistingEffectPolicy.Overwrite; }
        }
    }

    // The whole read model the Unity graph view renders after a refresh.
    public sealed class CastingGraphView
    {
        internal CastingGraphView()
        {
        }

        public string SelectedSourceId { get; internal set; }
        public string SelectedSourceCaption { get; internal set; }
        // The selected exact source row's native spell description and
        // duration (empty when no concrete row is selected; read-only).
        public string SelectedSourceDescription { get; internal set; }
        public string SelectedSourceDurationText { get; internal set; }
        // True when a concrete caster/source row is selected, so the
        // description is the exact variant's; false = base text.
        public bool SelectedSourceExact { get; internal set; }
        public AbilityKey SelectedSourceIcon { get; internal set; }
        // The selected caster/source row's exact ability (the buff's base
        // ability when no row is selected), for the native description.
        public AbilityKey SelectedSourceAbility { get; internal set; }
        // True for a group buff, false for single target, null unknown.
        public bool? SelectedSourceIsGroup { get; internal set; }
        public bool SelectedSourceIsArea { get; internal set; }
        public string SelectedRoutineId { get; internal set; }
        public string SelectedRoutineName { get; internal set; }
        public IReadOnlyList<CastingGraphRoutineTab> Routines { get; internal set; }
        public IReadOnlyList<CastingGraphCatalogueEntry> Catalogue { get; internal set; }
        public IReadOnlyList<CastingGraphCasterNode> Casters { get; internal set; }
        public string SelectedCasterUnitId { get; internal set; }
        public string SelectedProviderKey { get; internal set; }
        public IReadOnlyList<CastingGraphTargetNode> Targets { get; internal set; }
        // Targeting modifiers (Share Transmutation) offered for the NEXT
        // casting once its exact caster/source is chosen - the control
        // between the source and the target click (E16).
        public IReadOnlyList<CastingGraphModifierOption> NextCastingModifiers { get; internal set; }
        public IReadOnlyList<CastingGraphCasting> Castings { get; internal set; }
        // Castings of this buff in OTHER routines (not drawn; counted).
        public int OtherRoutineCastings { get; internal set; }
        public string FocusedCastingId { get; internal set; }
        public CastingGraphInspector Inspector { get; internal set; }
        // The next step, in words.
        public string Guidance { get; internal set; }
        public string SelectedRunLabel { get; internal set; }
        public IReadOnlyList<string> SelectedRunBudget { get; internal set; }
        public string OnePassLabel { get; internal set; }
        public IReadOnlyList<string> OnePassBudget { get; internal set; }
        public int OnePassShortCount { get; internal set; }
        public CastingApplyDecision SelectedRoutineGate { get; internal set; }
        public CastingReviewStatus ReviewStatus { get; internal set; }
        public int RoutineCastingCount { get; internal set; }
        // Saved castings of this routine that need someone who is away.
        public int RoutineHiddenCount { get; internal set; }
        public int RoutineReadyCount { get; internal set; }

        public CastingGraphCasting CastingById(string castingId)
        {
            return (Castings ?? new CastingGraphCasting[0]).FirstOrDefault(value =>
                string.Equals(value.CastingId, castingId, StringComparison.Ordinal));
        }

        public CastingGraphTargetNode TargetById(string unitId)
        {
            return (Targets ?? new CastingGraphTargetNode[0]).FirstOrDefault(value =>
                string.Equals(value.UnitId, unitId, StringComparison.Ordinal));
        }

        // A party member's caster node; never the "Needs a caster" node,
        // which stands for no unit (review: a null id matched it).
        public CastingGraphCasterNode CasterById(string unitId)
        {
            if (string.IsNullOrEmpty(unitId)) return null;
            return (Casters ?? new CastingGraphCasterNode[0]).FirstOrDefault(value =>
                string.Equals(value.UnitId, unitId, StringComparison.Ordinal));
        }
    }

    // The result of a graph authoring gesture: the edit itself, the casting
    // it concerns, and whether an existing casting was shown instead of a
    // new one being created (an assigned target is never silently stolen).
    public sealed class CastingGraphEditResult
    {
        internal CastingGraphEditResult(AuthoringEditResult edit, string castingId,
            bool showedExisting)
        {
            Edit = edit;
            CastingId = castingId;
            ShowedExisting = showedExisting;
        }

        public AuthoringEditResult Edit { get; private set; }
        public string CastingId { get; private set; }
        public bool ShowedExisting { get; private set; }
        public bool Applied { get { return Edit != null && Edit.Applied; } }
    }

    // Player-facing words for the graph (pure; tested).
    public static class CastingGraphText
    {
        // "Casting 2 of 5 in Long"; while others are hidden the saved position
        // and the place among the visible ones differ, so both are named.
        public static string OrderLine(CastingGraphInspector inspector)
        {
            return inspector.RoutineHiddenCount == 0
                ? PlannerText.Get("authoring.inspector.order", inspector.VisiblePosition + 1, inspector.RoutineCount,
                    inspector.RoutineName)
                : PlannerText.Get("party.inspector.order", inspector.Casting.Order + 1, inspector.VisiblePosition + 1,
                    inspector.RoutineCount, inspector.RoutineName);
        }

        public static string TargetingLabel(bool? group, bool area)
        {
            return area ? PlannerText.Get("graph.target.area") : group == true ? PlannerText.Get("graph.target.group")
                : group == false ? PlannerText.Get("graph.target.single") : PlannerText.Get("graph.target.unknown");
        }
        // What a source can still fund after the whole plan, as the caster
        // lane shows it.
        public static string Capacity(CastingCapacityEstimate estimate, ResourcePoolKind? kind,
            int unitsPerCast)
        {
            if (estimate == null) return PlannerText.Get("graph.capacity.unknown");
            if (estimate.Kind == CastingCapacityKind.Unlimited) return PlannerText.Get("graph.capacity.unlimited");
            if (estimate.Kind == CastingCapacityKind.Unknown) return PlannerText.Get("graph.capacity.unknown");
            int count = estimate.AdditionalCastings;
            string more = estimate.IsLowerBound ? "+" : string.Empty;
            if (count == 0)
            {
                if (estimate.LimitingCategory == CastingCostCategory.Material)
                    return PlannerText.Get("graph.capacity.noMaterial");
                if (kind == ResourcePoolKind.PreparedSlots) return PlannerText.Get("graph.capacity.noPrepared");
                int? total = Casts(estimate.NativeAvailableNow, unitsPerCast);
                return PlannerText.Get("graph.capacity.empty", total == null ? "?" : total.Value.ToString());
            }
            string limited = estimate.LimitingCategory == CastingCostCategory.Material
                ? PlannerText.Get("graph.capacity.materialLimit") : string.Empty;
            if (kind == ResourcePoolKind.PreparedSlots)
                return (count == 1 ? PlannerText.Get("graph.capacity.prepared.one", count + more, limited)
                    : PlannerText.Get("graph.capacity.prepared.many", count + more, limited));
            int? all = Casts(estimate.NativeAvailableNow, unitsPerCast);
            bool showAll = all != null && !estimate.IsLowerBound && all.Value >= count;
            int noun = showAll ? all.Value : count;
            return (showAll && noun == 1 ? PlannerText.Get("graph.capacity.knownTotal.one", count + more, all.Value, limited)
                    : !showAll && noun == 1 ? PlannerText.Get("graph.capacity.remaining.one", count + more, limited)
                    : showAll && noun != 1 ? PlannerText.Get("graph.capacity.knownTotal.many", count + more, all.Value, limited)
                    : PlannerText.Get("graph.capacity.remaining.many", count + more, limited));
        }

        private static int? Casts(int? units, int unitsPerCast)
        {
            if (units == null) return null;
            return unitsPerCast <= 1 ? units : units / unitsPerCast;
        }

        // Why a new casting cannot come from this source now; empty when it
        // can. The plan's own capacity decides, never a view count.
        // withoutPlan is the same source asked against the native resources
        // with NO plan reservations (owner playtest after 0.6.11: a cleared
        // plan still read PlannerText.Get("graph.source.reserved") for a caster whose
        // prepared slots were genuinely spent). Only a shortage the plan's
        // own reservations cause is attributed to the plan; a source that is
        // empty even with nothing planned says so honestly.
        public const string ReservedByPlanReason = "No casts left after the rest of the plan.";
        public const string NoPreparedUsesReason = "No prepared uses remaining.";
        public const string NoUsesReason = "No uses remaining.";

        public static string BlockedReason(CastingCapacityEstimate estimate, bool pinnable,
            CastingCapacityEstimate withoutPlan = null, ResourcePoolKind? kind = null)
        {
            if (!pinnable)
                return kind == ResourcePoolKind.ItemCharges
                    ? PlannerText.Get("graph.blocked.itemCopies")
                    : PlannerText.Get("graph.blocked.level");
            if (estimate == null || estimate.Kind == CastingCapacityKind.Unknown)
                return string.Empty;
            if (estimate.CanFundAnother) return string.Empty;
            if (estimate.LimitingCategory == CastingCostCategory.Material)
                return PlannerText.Get("graph.blocked.material");
            if (withoutPlan != null && withoutPlan.Kind == CastingCapacityKind.Finite &&
                !withoutPlan.CanFundAnother && withoutPlan.LimitingCategory != CastingCostCategory.Material)
                return kind == ResourcePoolKind.PreparedSlots ? NoPreparedUsesReason : NoUsesReason;
            return ReservedByPlanReason;
        }

        public static bool IsGenuineExhaustion(string blockedReason)
        {
            return string.Equals(blockedReason, NoPreparedUsesReason, StringComparison.Ordinal) ||
                string.Equals(blockedReason, NoUsesReason, StringComparison.Ordinal);
        }

        // What an enhancement is expected to change, from its verified kind
        // only (unknown effects are said to be unknown).
        public static string ExpectedEffect(CastEnhancementSnapshot enhancement)
        {
            if (enhancement == null) return string.Empty;
            if (enhancement.AffectsTargeting)
                return PlannerText.Get("graph.enhancement.targeting");
            if (enhancement.Category == CastEnhancementCategory.MetamagicRod)
            {
                var parts = new List<string>();
                int mask = enhancement.MetamagicMask;
                if ((mask & ExistingEffectSufficiency.ExtendMetamagicFlag) != 0)
                    parts.Add(PlannerText.Get("graph.enhancement.extend"));
                if ((mask & 1) != 0) parts.Add(PlannerText.Get("graph.enhancement.empower"));
                if ((mask & 2) != 0) parts.Add(PlannerText.Get("graph.enhancement.maximize"));
                if ((mask & 16) != 0) parts.Add(PlannerText.Get("graph.enhancement.heighten"));
                return parts.Count == 0
                    ? PlannerText.Get("graph.enhancement.unknownMeta", enhancement.EffectDisplayName)
                    : char.ToUpperInvariant(parts[0][0]) + string.Join(", ", parts.ToArray()).Substring(1) + ".";
            }
            if (!string.IsNullOrWhiteSpace(enhancement.Description))
            {
                string description = enhancement.Description.Trim();
                return description.Length <= 160 ? description : description.Substring(0, 157) + "...";
            }
            return PlannerText.Get("graph.enhancement.unknown", enhancement.EffectDisplayName);
        }

        public static string Mechanism(CastEnhancementSnapshot enhancement)
        {
            if (enhancement == null) return string.Empty;
            return enhancement.Category == CastEnhancementCategory.MetamagicRod
                ? PlannerText.Get("graph.enhancement.rod") : PlannerText.Get("graph.enhancement.feature");
        }

        // An enhancement's own applicability refusal, in words.
        public static string Applicability(string failure)
        {
            switch (failure ?? string.Empty)
            {
                case "": return string.Empty;
                case "caster-mismatch": return PlannerText.Get("graph.enhancement.owner");
                case "source-not-spellbook": return PlannerText.Get("graph.enhancement.spellOnly");
                case "spellbook-not-qualified": return PlannerText.Get("graph.enhancement.wrongBook");
                case "ability-not-qualified": return PlannerText.Get("graph.enhancement.wrongSpell");
                case "metamagic-already-applied": return PlannerText.Get("graph.enhancement.duplicate");
                case "spell-level-exceeds-limit": return PlannerText.Get("graph.enhancement.tooHigh");
                case "category-unsupported": return PlannerText.Get("graph.enhancement.unsupported");
                default: return failure.Replace('-', ' ') + ".";
            }
        }

        // Native UI finish (UI-04): the casting card's state as one short
        // phrase. An active effect and what the run does about it are two
        // facts, never collapsed: PlannerText.Get("graph.card.skip") (the policy skips an
        // active effect), PlannerText.Get("graph.card.recast") (it is active, or present but
        // not sufficient, and this casting casts again anyway).
        public static string ItemSourceNeeded { get { return PlannerText.Get("graph.card.itemSource"); } }

        public static string CardStatus(ResolvedCastingReadiness readiness, bool cannotRunYet,
            IEnumerable<string> existingEffectCodes)
        {
            switch (readiness)
            {
                case ResolvedCastingReadiness.AlreadySatisfied: return PlannerText.Get("graph.card.skip");
                case ResolvedCastingReadiness.Ready:
                    if (cannotRunYet) return PlannerText.Get("graph.card.wait");
                    bool present = (existingEffectCodes ?? new string[0]).Any(code => code != null &&
                        (code.StartsWith("existing-active-recast:", StringComparison.Ordinal) ||
                         code.StartsWith("existing-insufficient:", StringComparison.Ordinal)));
                    return present ? PlannerText.Get("graph.card.recast") : PlannerText.Get("graph.card.ready");
                case ResolvedCastingReadiness.Disabled: return PlannerText.Get("graph.card.disabled");
                case ResolvedCastingReadiness.Draft: return PlannerText.Get("graph.card.draft");
                default: return PlannerText.Get("graph.card.blocked");
            }
        }

        // What the authoritative recipient decision does now. Focus alone
        // never changes this action; Retarget/Recentre are available only
        // while the corresponding explicit one-shot edit is armed.
        public static string RecipientHint(CastingGraphRecipientAction action,
            bool group, string castingLabel, string reason)
        {
            switch (action)
            {
                case CastingGraphRecipientAction.Add:
                    return group ? PlannerText.Get("graph.recipient.addGroup") : PlannerText.Get("graph.recipient.add");
                case CastingGraphRecipientAction.Remove:
                    return PlannerText.Get("graph.recipient.remove", castingLabel);
                case CastingGraphRecipientAction.InspectGroupCoverage:
                    return PlannerText.Get("graph.recipient.covered", castingLabel);
                case CastingGraphRecipientAction.InspectItemSource:
                    return PlannerText.Get("graph.recipient.missingSource", castingLabel);
                case CastingGraphRecipientAction.Disambiguate:
                    return PlannerText.Get("graph.recipient.multiple", castingLabel);
                case CastingGraphRecipientAction.Retarget:
                    return PlannerText.Get("graph.recipient.move");
                case CastingGraphRecipientAction.Recentre:
                    return PlannerText.Get("graph.recipient.centre");
                default:
                    return string.IsNullOrEmpty(reason) ? PlannerText.Get("graph.recipient.unavailable") : reason;
            }
        }

        // The sidebar's single instruction while adding a casting.
        public static string NextStep(bool buffSelected, bool casterChosen, bool sourceChosen, bool group)
        {
            if (!buffSelected) return PlannerText.Get("graph.step.buff");
            if (!casterChosen || !sourceChosen) return PlannerText.Get("graph.step.source");
            return group ? PlannerText.Get("graph.step.origin") : PlannerText.Get("graph.step.recipient");
        }

        // A source row's second line: what the plan leaves of it and which
        // resource it spends; a source that cannot fund another casting says
        // so first.
        public static string SourceLine(bool usable, string blockedReason, string capacity, string poolLabel,
            IEnumerable<string> sharedWith, bool capacityKnown = true)
        {
            var parts = new List<string>();
            bool genuine = !usable && IsGenuineExhaustion(blockedReason);
            if (!usable)
                parts.Add(string.Equals(blockedReason, ReservedByPlanReason,
                    StringComparison.Ordinal) ? PlannerText.Get("graph.source.reserved") : blockedReason == NoPreparedUsesReason ? PlannerText.Get("graph.capacity.preparedSpent").TrimEnd('.')
                    : blockedReason == NoUsesReason ? PlannerText.Get("graph.capacity.spent").TrimEnd('.') : (blockedReason ?? string.Empty).TrimEnd('.'));
            // A genuinely empty source has nothing more to count: "No prepared
            // slot left" or "0 / 0 remaining" would only repeat the reason.
            if (!genuine && !string.IsNullOrEmpty(capacity) && (usable || capacityKnown)) parts.Add(capacity);
            if (!string.IsNullOrEmpty(poolLabel)) parts.Add(poolLabel);
            List<string> shared = (sharedWith ?? new string[0]).Where(value => !string.IsNullOrEmpty(value)).ToList();
            string line = string.Join(" · ", parts.Where(value => value.Length != 0).ToArray());
            return shared.Count == 0 ? line : PlannerText.Get("graph.source.shared", line, string.Join(", ", shared.ToArray()));
        }

        // A catalogue entry's planned-casting count, only when it says
        // something: castings in the selected routine, or in others.
        public static string CatalogueCount(int routineCount, int planCount, string routineName)
        {
            if (routineCount > 0)
                return (planCount <= routineCount ? PlannerText.Get("graph.count.routine", routineCount, routineName)
                    : PlannerText.Get("graph.count.routineAndPlan", routineCount, routineName, planCount));
            if (planCount > 0) return PlannerText.Get("graph.count.other", planCount);
            return string.Empty;
        }

        public static string Guidance(bool buffSelected, string casterName, int casterSources,
            string sourceLabel, bool group, int castingsShown)
        {
            if (!buffSelected) return PlannerText.Get("graph.guidance.buff");
            if (string.IsNullOrEmpty(casterName))
                return castingsShown == 0
                    ? PlannerText.Get("graph.guidance.caster")
                    : PlannerText.Get("graph.guidance.edit");
            if (string.IsNullOrEmpty(sourceLabel))
                return PlannerText.Get("graph.guidance.exact", casterName, casterSources);
            return group
                ? PlannerText.Get("graph.guidance.origin", casterName, sourceLabel)
                : PlannerText.Get("graph.guidance.recipient", casterName, sourceLabel);
        }
    }

    // Pure geometry of the graph (graph-local pixels: origin at the content's
    // top-left, x to the right, y DOWN). The Unity view only places objects
    // at these positions; layout decisions are tested here.
    public struct GraphPoint
    {
        public GraphPoint(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X;
        public float Y;
    }

    public struct GraphSegment
    {
        public GraphSegment(GraphPoint from, GraphPoint to)
        {
            From = from;
            To = to;
            float dx = to.X - from.X;
            float dy = to.Y - from.Y;
            Length = (float)Math.Sqrt(dx * dx + dy * dy);
            // Angle in the y-down graph frame; the view negates it for Unity's
            // y-up frame.
            AngleDegrees = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
            Center = new GraphPoint((from.X + to.X) / 2f, (from.Y + to.Y) / 2f);
        }

        public GraphPoint From;
        public GraphPoint To;
        public float Length;
        public float AngleDegrees;
        public GraphPoint Center;

        // Distance from a point to this segment (hit-corridor contract).
        public float DistanceTo(GraphPoint point)
        {
            float dx = To.X - From.X;
            float dy = To.Y - From.Y;
            float lengthSquared = dx * dx + dy * dy;
            float t = lengthSquared <= 0f ? 0f
                : ((point.X - From.X) * dx + (point.Y - From.Y) * dy) / lengthSquared;
            t = Math.Max(0f, Math.Min(1f, t));
            float px = From.X + t * dx - point.X;
            float py = From.Y + t * dy - point.Y;
            return (float)Math.Sqrt(px * px + py * py);
        }
    }

    public sealed class GraphLayoutMetrics
    {
        public float CasterLaneWidth = 330f;
        public float ChipLaneWidth = 250f;
        public float TargetLaneWidth = 230f;
        public float CasterHeaderHeight = 58f;
        public float SourceRowHeight = 46f;
        public float CasterGap = 12f;
        public float TargetNodeHeight = 92f;
        public float TargetGap = 8f;
        public float ChipWidth = 176f;
        public float ChipHeight = 48f;
        public float ChipGap = 8f;
        public float TopPadding = 8f;
        public float BottomPadding = 12f;
        // Parallel castings' anchors are spread by this much per index.
        public float ParallelSpread = 6f;

        public float ChipLaneLeft { get { return CasterLaneWidth; } }
        public float TargetLaneLeft { get { return CasterLaneWidth + ChipLaneWidth; } }
        public float Width { get { return CasterLaneWidth + ChipLaneWidth + TargetLaneWidth; } }
    }

    public sealed class GraphChipPlacement
    {
        internal GraphChipPlacement(string castingId, float top, GraphPoint left, GraphPoint right)
        {
            CastingId = castingId;
            Top = top;
            Left = left;
            Right = right;
        }

        public string CastingId { get; private set; }
        public float Top { get; private set; }
        public GraphPoint Left { get; private set; }
        public GraphPoint Right { get; private set; }
    }

    public sealed class GraphConnection
    {
        internal GraphConnection(string castingId, GraphSegment inbound, GraphSegment outbound,
            IEnumerable<KeyValuePair<string, GraphSegment>> branches)
        {
            CastingId = castingId;
            Inbound = inbound;
            Outbound = outbound;
            Branches = new ReadOnlyCollection<KeyValuePair<string, GraphSegment>>(
                (branches ?? new KeyValuePair<string, GraphSegment>[0]).ToList());
        }

        public string CastingId { get; private set; }
        // Caster/source anchor -> chip.
        public GraphSegment Inbound { get; private set; }
        // Chip -> direct target or group origin.
        public GraphSegment Outbound { get; private set; }
        // Group only: chip -> each other predicted beneficiary (dashed,
        // derived; never a casting, never a cost).
        public IReadOnlyList<KeyValuePair<string, GraphSegment>> Branches { get; private set; }
    }

    public sealed class GraphLayoutResult
    {
        internal GraphLayoutResult()
        {
        }

        public float Height { get; internal set; }
        public IReadOnlyDictionary<string, float> CasterTops { get; internal set; }
        // Keyed by caster unit id + "|" + provider key.
        public IReadOnlyDictionary<string, float> SourceRowTops { get; internal set; }
        public IReadOnlyDictionary<string, float> TargetTops { get; internal set; }
        public IReadOnlyList<GraphChipPlacement> Chips { get; internal set; }
        public IReadOnlyList<GraphConnection> Connections { get; internal set; }

        public GraphChipPlacement ChipFor(string castingId)
        {
            return Chips.FirstOrDefault(value => string.Equals(value.CastingId, castingId,
                StringComparison.Ordinal));
        }

        public GraphConnection ConnectionFor(string castingId)
        {
            return Connections.FirstOrDefault(value => string.Equals(value.CastingId, castingId,
                StringComparison.Ordinal));
        }
    }

    public static class CastingGraphLayout
    {
        public static string SourceRowKey(string casterUnitId, string providerKey)
        {
            return (casterUnitId ?? string.Empty) + "|" + (providerKey ?? string.Empty);
        }

        // Places caster nodes (with their source rows) and target nodes in
        // fixed lanes, then one chip per casting in the middle lane as close
        // as possible to halfway between its anchors without overlapping any
        // other chip (a deterministic sweep in ideal-position order).
        public static GraphLayoutResult Compute(CastingGraphView view, GraphLayoutMetrics metrics)
        {
            if (view == null) throw new ArgumentNullException("view");
            GraphLayoutMetrics m = metrics ?? new GraphLayoutMetrics();
            var casterTops = new Dictionary<string, float>(StringComparer.Ordinal);
            var sourceTops = new Dictionary<string, float>(StringComparer.Ordinal);
            var targetTops = new Dictionary<string, float>(StringComparer.Ordinal);
            float y = m.TopPadding;
            foreach (CastingGraphCasterNode caster in view.Casters ?? new CastingGraphCasterNode[0])
            {
                casterTops[caster.UnitId] = y;
                y += m.CasterHeaderHeight;
                foreach (CastingGraphSourceRow row in caster.Sources)
                {
                    sourceTops[SourceRowKey(caster.UnitId, row.ProviderKey)] = y;
                    y += m.SourceRowHeight;
                }
                y += m.CasterGap;
            }
            float casterBottom = y;
            y = m.TopPadding;
            foreach (CastingGraphTargetNode target in view.Targets ?? new CastingGraphTargetNode[0])
            {
                targetTops[target.UnitId] = y;
                y += m.TargetNodeHeight + m.TargetGap;
            }
            float targetBottom = y;
            var anchors = new List<KeyValuePair<CastingGraphCasting, GraphPoint[]>>();
            foreach (CastingGraphCasting casting in view.Castings ?? new CastingGraphCasting[0])
            {
                GraphPoint from = SourceAnchor(casting, casterTops, sourceTops, m);
                GraphPoint to = TargetAnchor(casting.TargetUnitId, targetTops, m);
                float spread = (casting.ParallelIndex - (casting.ParallelCount - 1) / 2f) * m.ParallelSpread;
                from = new GraphPoint(from.X, from.Y + spread);
                to = new GraphPoint(to.X, to.Y + spread);
                anchors.Add(new KeyValuePair<CastingGraphCasting, GraphPoint[]>(casting,
                    new[] { from, to }));
            }
            // Ideal chip centre: halfway between the anchors; ties keep the
            // routine order so the layout is deterministic.
            var ordered = anchors
                .Select(pair => new
                {
                    Casting = pair.Key,
                    From = pair.Value[0],
                    To = pair.Value[1],
                    Ideal = (pair.Value[0].Y + pair.Value[1].Y) / 2f - m.ChipHeight / 2f
                })
                .OrderBy(value => value.Ideal)
                .ThenBy(value => value.Casting.Order)
                .ThenBy(value => value.Casting.CastingId, StringComparer.Ordinal)
                .ToList();
            var chips = new List<GraphChipPlacement>();
            var connections = new List<GraphConnection>();
            float next = m.TopPadding;
            float chipLeftX = m.ChipLaneLeft + (m.ChipLaneWidth - m.ChipWidth) / 2f;
            float chipRightX = chipLeftX + m.ChipWidth;
            foreach (var item in ordered)
            {
                float top = Math.Max(item.Ideal, next);
                next = top + m.ChipHeight + m.ChipGap;
                var left = new GraphPoint(chipLeftX, top + m.ChipHeight / 2f);
                var right = new GraphPoint(chipRightX, top + m.ChipHeight / 2f);
                chips.Add(new GraphChipPlacement(item.Casting.CastingId, top, left, right));
                var branches = new List<KeyValuePair<string, GraphSegment>>();
                if (item.Casting.IsGroup)
                    foreach (string unitId in item.Casting.Beneficiaries)
                    {
                        if (string.Equals(unitId, item.Casting.TargetUnitId, StringComparison.Ordinal) ||
                            !targetTops.ContainsKey(unitId)) continue;
                        branches.Add(new KeyValuePair<string, GraphSegment>(unitId,
                            new GraphSegment(right, TargetAnchor(unitId, targetTops, m))));
                    }
                connections.Add(new GraphConnection(item.Casting.CastingId,
                    new GraphSegment(item.From, left), new GraphSegment(right, item.To), branches));
            }
            // Chips keep the routine order on screen reading: the list is
            // returned in routine order, geometry in its own order.
            chips = chips.OrderBy(chip => (view.CastingById(chip.CastingId) ?? Dummy).Order).ToList();
            float chipBottom = next;
            return new GraphLayoutResult
            {
                Height = Math.Max(Math.Max(casterBottom, targetBottom), chipBottom) + m.BottomPadding,
                CasterTops = casterTops,
                SourceRowTops = sourceTops,
                TargetTops = targetTops,
                Chips = chips,
                Connections = connections
            };
        }

        private static readonly CastingGraphCasting Dummy = new CastingGraphCasting(
            string.Empty, string.Empty, int.MaxValue, null, null, CastingTargetMode.DirectTarget,
            null, null, null, null, ResolvedCastingReadiness.Draft, null, null, null, null, false,
            CastingAuthoringState.Draft, false, false);

        private static GraphPoint SourceAnchor(CastingGraphCasting casting,
            Dictionary<string, float> casterTops, Dictionary<string, float> sourceTops,
            GraphLayoutMetrics m)
        {
            string caster = casting.CasterUnitId ?? string.Empty;
            float top;
            if (casting.SourceProviderKey != null &&
                sourceTops.TryGetValue(SourceRowKey(caster, casting.SourceProviderKey), out top))
                return new GraphPoint(m.CasterLaneWidth, top + m.SourceRowHeight / 2f);
            if (casterTops.TryGetValue(caster, out top))
                return new GraphPoint(m.CasterLaneWidth, top + m.CasterHeaderHeight / 2f);
            return new GraphPoint(m.CasterLaneWidth, m.TopPadding);
        }

        private static GraphPoint TargetAnchor(string unitId, Dictionary<string, float> targetTops,
            GraphLayoutMetrics m)
        {
            float top;
            if (unitId != null && targetTops.TryGetValue(unitId, out top))
                return new GraphPoint(m.TargetLaneLeft, top + m.TargetNodeHeight * 0.4f);
            return new GraphPoint(m.TargetLaneLeft, m.TopPadding);
        }
    }
}
