using System;
using System.Collections.Generic;
using System.Linq;
using KingmakerBuffPlanner.Domain.Effects;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;

namespace KingmakerBuffPlanner.Planning
{
    public sealed class CastPlanner
    {
        private readonly EffectPresenceEvaluator _presence = new EffectPresenceEvaluator();
        private readonly EffectiveProviderOptionResolver _targeting;

        public CastPlanner(EffectiveProviderOptionResolver targeting = null)
        {
            _targeting = targeting ?? new EffectiveProviderOptionResolver();
        }

        public CastPlan Plan(
            PartyProviderSnapshot snapshot,
            BuffCastRequest request,
            IEnumerable<ProviderPlanningOption> providerOptions,
            ProviderSelectionPolicy selectionPolicy,
            ActiveEffectSnapshot activeEffects,
            IEnumerable<CastEnhancementSnapshot> enhancements = null)
        {
            if (request == null) throw new ArgumentNullException("request");
            return PlanRoutine(snapshot, new[] { request }, providerOptions,
                selectionPolicy, activeEffects, enhancements);
        }

        public CastPlan PlanRoutine(
            PartyProviderSnapshot snapshot,
            IEnumerable<BuffCastRequest> requests,
            IEnumerable<ProviderPlanningOption> providerOptions,
            ProviderSelectionPolicy selectionPolicy,
            ActiveEffectSnapshot activeEffects,
            IEnumerable<CastEnhancementSnapshot> enhancements = null)
        {
            if (snapshot == null) throw new ArgumentNullException("snapshot");
            if (selectionPolicy == null) throw new ArgumentNullException("selectionPolicy");
            if (activeEffects == null) throw new ArgumentNullException("activeEffects");
            var requestList = (requests ?? throw new ArgumentNullException("requests")).ToList();
            if (requestList.Any(r => r == null)) throw new ArgumentException("Routine request is null.", "requests");
            var options = (providerOptions ?? throw new ArgumentNullException("providerOptions")).ToList();
            ValidateOptions(snapshot, options);
            var units = snapshot.Units.ToDictionary(u => u.UnitId, StringComparer.Ordinal);
            var outcomes = new List<TargetPlanOutcome>();
            var steps = new List<CastStep>();
            var diagnostics = new List<string>();
            var ledger = new ResourceLedger(snapshot.ResourcePools);
            var enhancementList = (enhancements ?? new CastEnhancementSnapshot[0]).ToList();
            if (enhancementList.Any(value => value == null) ||
                enhancementList.Select(value => value.EnhancementId).Distinct(StringComparer.Ordinal).Count() != enhancementList.Count)
                throw new ArgumentException("Enhancement catalog contains null or duplicate IDs.", "enhancements");
            var enhancementById = enhancementList.ToDictionary(value => value.EnhancementId, StringComparer.Ordinal);
            var enhancementRemaining = new Dictionary<string, int?>(StringComparer.Ordinal);
            foreach (IGrouping<string, CastEnhancementSnapshot> pool in enhancementList
                .GroupBy(value => value.UsagePoolId, StringComparer.Ordinal))
            {
                int?[] amounts = pool.Select(value => value.RemainingUses)
                    .Distinct().ToArray();
                if (amounts.Length != 1)
                    throw new ArgumentException("Enhancements sharing a usage pool disagree on remaining uses.",
                        "enhancements");
                enhancementRemaining.Add(pool.Key, amounts[0]);
            }
            // Budget identity: if an enhancement usage pool claims the same key
            // as a native resource pool, it is the same native budget and must
            // never be spent twice. Diagnose the collision instead of merging
            // two independent balances silently.
            foreach (ResourcePoolSnapshot pool in snapshot.ResourcePools)
                if (enhancementRemaining.ContainsKey(pool.PoolKey))
                    throw new ArgumentException(
                        "Enhancement usage pool collides with a native resource pool key: " + pool.PoolKey,
                        "enhancements");
            var castsByProvider = new Dictionary<string, int>(StringComparer.Ordinal);
            var materials = snapshot.Providers.Where(p => p.MaterialComponent != null)
                .GroupBy(p => p.MaterialComponent.ItemGuid, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Max(p => p.MaterialComponent.AvailableCount), StringComparer.Ordinal);
            var poolKinds = snapshot.ResourcePools.ToDictionary(p => p.PoolKey, p => p.Kind, StringComparer.Ordinal);
            var accounting = new AllocationAccounting(snapshot.ResourcePools, enhancementList);
            // Review R1-F5: the retired Classic path applies the casting-first
            // removal-conflict rule too (one routine = one state), so a saved
            // Classic setup never claims two mutually exclusive choices.
            var removals = new ExplicitCastingCompiler.RemovalConflictState();
            // Review R9 (R8-F3): the recipient state this routine's earlier
            // steps leave (one routine = one state); a later assignment's group
            // coverage is recomputed from it (Good Hope on an ally whose
            // Despair an earlier step cleared).
            var recipients = new SequentialRecipientState(false);
            recipients.EnterRoutine(string.Empty);
            // Review R10 (R8-F1): "<unit>\u001f<effect>" -> the casters whose
            // funded steps in this routine applied that caster-relative effect
            // there (a later skip on another caster's instance is withheld).
            // Recovery (R8-F1): every applier is kept, so once another caster
            // may have replaced an instance, a later step by its own caster
            // does not restore it as evidence.
            var overwritten = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            // Allocation order is the routine-wide explicit assignment order
            // with stable final tie-breakers; catalog sorting and dictionary
            // iteration order cannot influence it.
            foreach (BuffCastRequest request in requestList
                .OrderBy(r => r.Order)
                .ThenBy(r => r.Source.SourceId, StringComparer.Ordinal)
                .ThenBy(r => r.AssignmentId, StringComparer.Ordinal))
            {
                var pending = new List<string>();
                var ignored = new HashSet<string>(request.IgnoredEffectIds, StringComparer.Ordinal);
                // Review R8-F4: the applicable providers are resolved first, so
                // a skip is judged on each provider's bound branch for the
                // target (its fixed facts: Prayer's friendly branch).
                List<ProviderPlanningOption> sourceOptions = _targeting.Resolve(
                    snapshot, request, options, enhancementList)
                    .Select(option => recipients.Reevaluate(option, request.Source.Effects)).ToList();
                // Recovery (R12-F3): provider permission is decided before the
                // existing-effect decision, as allocation decides it: a banned
                // provider neither vetoes a skip nor defines what a skip
                // protects. (Resources are not permission: an enabled caster
                // with no slot left still satisfies with its active effect.)
                List<ProviderPlanningOption> permittedOptions = sourceOptions.Where(option =>
                    !selectionPolicy.BannedProviderKeys.Contains(option.Provider.Key.Canonical)).ToList();
                foreach (string targetId in request.TargetUnitIds)
                {
                    UnitSnapshot unit;
                    if (!units.TryGetValue(targetId, out unit))
                    {
                        outcomes.Add(Unfulfilled(request, targetId, "target-not-in-party"));
                        continue;
                    }
                    if (!unit.TargetValidation.Alive || !unit.TargetValidation.Friendly ||
                        !unit.TargetValidation.Targetable)
                    {
                        outcomes.Add(Unfulfilled(request, targetId, "target-currently-invalid"));
                        continue;
                    }
                    if (request.ExistingEffectPolicy == ExistingEffectPolicy.SkipAlreadyActive)
                    {
                        EffectPresenceResult presence = ClassicPresence(request, permittedOptions,
                            activeEffects, targetId, ignored, recipients, overwritten);
                        if (presence.Kind == EffectPresenceKind.Complete)
                        {
                            // A skip relying on an effect an earlier step of
                            // this routine removes is not satisfied.
                            // Review R9 (R8-F4): it relies on (and protects)
                            // exactly the branch that established it.
                            EffectChanges kept = ClassicKept(request, permittedOptions, targetId);
                            string removedBy = removals.RemovedByEarlier(string.Empty, kept);
                            if (removedBy != null)
                            {
                                string refusal = ExplicitCastingCompiler.EffectRemovedByEarlierCasting +
                                    ":" + removedBy;
                                outcomes.Add(Unfulfilled(request, targetId, refusal));
                                diagnostics.Add("unfulfilled:" + request.AssignmentId + ":" + targetId +
                                    ":" + refusal);
                                continue;
                            }
                            removals.Admit(string.Empty, request.AssignmentId, kept, false);
                            // Already-active skips never reserve or demand.
                            outcomes.Add(new TargetPlanOutcome(request.Source.SourceId,
                                request.AssignmentId, targetId,
                                TargetOutcomeKind.SkippedAlreadyActive,
                                request.Source.SourceId + ":already-active", presence.PresentMarkers));
                            continue;
                        }
                    }
                    pending.Add(targetId);
                }
                var context = new PlanContext(request, sourceOptions, selectionPolicy,
                    ledger, castsByProvider, poolKinds, materials, enhancementById,
                    enhancementRemaining, accounting, steps, outcomes, diagnostics);
                context.Removals = removals;
                context.Recipients = recipients;
                context.Overwritten = overwritten;
                if (request.Source.Grouping == CastGroupingKind.MassConfiguredTargets)
                    PlanMass(context, pending);
                else
                    PlanPerTarget(context, pending);
            }
            return new CastPlan(steps, outcomes, diagnostics, accounting.Build());
        }

        // Review R8-F4: a Classic skip holds only when EVERY applicable
        // provider's bound branch for the target is present (evidence common
        // to the providers that may cast it; with none resolved, the
        // discovered expression as before). Review R8-F1: a caster-relative
        // effect counts only from an instance that provider's caster applied
        // (instance detail with a read origin); otherwise the skip is withheld.
        private EffectPresenceResult ClassicPresence(BuffCastRequest request,
            IReadOnlyList<ProviderPlanningOption> sourceOptions, ActiveEffectSnapshot activeEffects,
            string targetId, ISet<string> ignored, SequentialRecipientState recipients,
            IDictionary<string, HashSet<string>> overwritten)
        {
            ISet<ActiveEffectMarker> markers = activeEffects.GetEffects(targetId);
            List<EffectLeafExpression> leaves = EffectApplicationLifetime.Leaves(request.Source.Effects).ToList();
            // Greater Magic Fang repair (review round 2): the snapshot does not
            // say which weapon carries an enchantment (an Oil of Enhancement on
            // a sword has the same blueprint as a tier), and an enchantment's
            // caster level is unread, so - as in the casting-first policy - a
            // Greater Magic Fang tier never shows the casting is already active.
            bool tierSelection = CasterLevelPredicate.HasUnresolved(request.Source.Effects);
            bool permanentOnly = leaves.Count != 0 && leaves.All(leaf => leaf.PermanentApplication);
            IList<ProviderPlanningOption> candidates = sourceOptions.Count != 0
                ? sourceOptions.ToList() : new List<ProviderPlanningOption> { null };
            EffectPresenceResult first = null;
            foreach (ProviderPlanningOption option in candidates)
            {
                // Recovery (R9-F4): bound to the target's known state at this
                // point of the routine (fixed facts and every read or
                // projected mutable buff predicate); a genuinely unread
                // predicate stays unresolved.
                EffectExpression bound = option == null ? request.Source.Effects
                    : BindKnownState(option, request.Source.Effects, targetId);
                // Greater Magic Fang repair (review): with the caster-level
                // tier unbound (no provider, or an unknown caster level) no
                // present tier shows what this casting would apply.
                if (CasterLevelPredicate.HasUnresolved(bound))
                    return new EffectPresenceResult(EffectPresenceKind.Absent, new string[0]);
                // Review R9 (R8-F4): a skip that depends on the target's
                // relation to the caster needs that relation read and friendly;
                // an unread relation (a target outside every measured disk) or a
                // hostile one cannot establish the requested benefit (the raw
                // alternatives would let Prayer's enemy penalty alone count).
                // Review R10 (R9-F4): only relation predicates the native
                // action can evaluate count (not a verified empty checker's
                // never-run branch).
                if (EffectRecipientFactBinding.ReachableFactIds(bound).Any(RecipientFactGate.IsRelation) ||
                    (option != null && EffectRecipientFactBinding.HostileOnPath(
                        option.BindEffects(request.Source.Effects, targetId),
                        key => RecipientFactGate.IsRelation(key) ? option.RecipientFactRead(targetId, key)
                            : FixedFact(option, targetId, key) ?? option.RecipientFactRead(targetId, key))))
                    return new EffectPresenceResult(EffectPresenceKind.Absent, new string[0]);
                string caster = option == null ? request.CasterUnitId : option.Provider.Key.CasterUnitId;
                EffectPresenceResult result = _presence.EvaluateScoped(bound, (leaf, role) =>
                {
                    var marker = new ActiveEffectMarker(leaf.Kind, leaf.EffectId);
                    string owner = role == EffectTarget.Caster ? caster : targetId;
                    if (tierSelection && EffectApplicationLifetime.ReappliedEachCast(leaf)) return false;
                    // Review R10 (R9-F1): an effect made only of permanent
                    // native applications that an earlier funded step of this
                    // routine certainly left on the unit (a resistance chosen
                    // earlier, not removed since) is present: a repeat changes
                    // nothing.
                    if (permanentOnly && !leaf.CasterRelative && owner != null &&
                        recipients.Known(owner, leaf.EffectId) == true)
                        return true;
                    if (!markers.Contains(marker)) return false;
                    if (!leaf.CasterRelative)
                        // Review R10-F4: with instance detail, only a readable,
                        // effective (not suppressed) instance establishes it.
                        return !activeEffects.HasInstanceDetail ||
                            activeEffects.GetInstances(targetId).Any(instance => instance != null &&
                                instance.Marker.Equals(marker) && instance.SuppressionReadable && !instance.Suppressed);
                    // Review R10 (R8-F1): another caster's funded application
                    // earlier in this routine may have replaced the instance
                    // (coexistence unverified): no skip.
                    HashSet<string> appliers;
                    if (overwritten.TryGetValue(targetId + "\u001f" + leaf.EffectId, out appliers) &&
                        appliers.Any(applier => !string.Equals(applier, caster, StringComparison.Ordinal)))
                        return false;
                    // Review R9-F5: and only a readable, effective (not
                    // suppressed) instance of that caster.
                    return caster != null && activeEffects.HasInstanceDetail &&
                        activeEffects.GetInstances(targetId).Any(instance => instance != null &&
                            instance.Marker.Equals(marker) && string.Equals(instance.CasterUnitId, caster,
                                StringComparison.Ordinal) && instance.SuppressionReadable && !instance.Suppressed);
                }, ignored);
                if (result.Kind != EffectPresenceKind.Complete) return result;
                if (first == null) first = result;
            }
            return first;
        }

        // Recovery (R9-F4): the expression as it acts on the target at this
        // point of the routine - the provider binding, its fixed facts, then
        // every non-relation recipient fact the option read or the routine's
        // earlier funded steps left known (a re-evaluated option carries that
        // state as its reads). Relations stay for the relation checks; an
        // unknown predicate stays unresolved.
        private static EffectExpression BindKnownState(ProviderPlanningOption option, EffectExpression expression,
            string targetId)
        {
            bool unresolved;
            return EffectRecipientFactBinding.Bind(option.BindForRecipient(expression, targetId),
                key => RecipientFactGate.IsRelation(key) ? null : option.RecipientFactRead(targetId, key),
                out unresolved);
        }

        // A fixed recipient fact the option read for the unit (creature type,
        // relation), or null.
        private static bool? FixedFact(ProviderPlanningOption option, string unit, string key)
        {
            IReadOnlyDictionary<string, bool> facts;
            bool value;
            return unit != null && option.FixedRecipientFacts.TryGetValue(unit, out facts) &&
                facts.TryGetValue(key, out value) ? value : (bool?)null;
        }

        // Review R9 (R8-F4): what a Classic skip relies on and protects - the
        // branch each applicable provider binds for the target (Prayer's
        // PrayerBuff on a friendly ally, never its enemy PrayerDebuff); with
        // no provider resolved, the discovered expression as before.
        private static EffectChanges ClassicKept(BuffCastRequest request,
            IReadOnlyList<ProviderPlanningOption> sourceOptions, string targetId)
        {
            if (sourceOptions.Count == 0)
                return EffectChangeAnalysis.Analyze(request.Source.Effects, request.CasterUnitId, targetId);
            return EffectChanges.Merge(sourceOptions.Select(option => EffectChangeAnalysis.Analyze(
                BindKnownState(option, request.Source.Effects, targetId), option.Provider.Key.CasterUnitId,
                targetId)));
        }

        private sealed class PlanContext
        {
            internal readonly BuffCastRequest Request;
            internal readonly List<ProviderPlanningOption> Options;
            internal readonly ProviderSelectionPolicy Policy;
            internal readonly ResourceLedger Ledger;
            internal readonly Dictionary<string, int> CastsByProvider;
            internal readonly Dictionary<string, ResourcePoolKind> PoolKinds;
            internal readonly Dictionary<string, int> Materials;
            internal readonly IDictionary<string, CastEnhancementSnapshot> Enhancements;
            internal readonly IDictionary<string, int?> EnhancementRemaining;
            internal readonly AllocationAccounting Accounting;
            internal readonly List<CastStep> Steps;
            internal readonly List<TargetPlanOutcome> Outcomes;
            internal readonly List<string> Diagnostics;
            internal ExplicitCastingCompiler.RemovalConflictState Removals =
                new ExplicitCastingCompiler.RemovalConflictState();
            internal SequentialRecipientState Recipients = new SequentialRecipientState(false);
            internal Dictionary<string, HashSet<string>> Overwritten =
                new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            // The removal conflict that refused a candidate on every centre.
            internal string RemovalConflict;
            // Whether some candidate had a conflict-free centre (then a
            // refusal is reported as funding/provider, review R3-F5).
            internal bool SafeCentreFound;

            internal PlanContext(BuffCastRequest request,
                List<ProviderPlanningOption> options, ProviderSelectionPolicy policy,
                ResourceLedger ledger, Dictionary<string, int> castsByProvider,
                Dictionary<string, ResourcePoolKind> poolKinds,
                Dictionary<string, int> materials,
                IDictionary<string, CastEnhancementSnapshot> enhancements,
                IDictionary<string, int?> enhancementRemaining,
                AllocationAccounting accounting, List<CastStep> steps,
                List<TargetPlanOutcome> outcomes, List<string> diagnostics)
            {
                Request = request;
                Options = options;
                Policy = policy;
                Ledger = ledger;
                CastsByProvider = castsByProvider;
                PoolKinds = poolKinds;
                Materials = materials;
                Enhancements = enhancements;
                EnhancementRemaining = enhancementRemaining;
                Accounting = accounting;
                Steps = steps;
                Outcomes = outcomes;
                Diagnostics = diagnostics;
            }
        }

        // Review R10 (R8-F1): a funded step's caster-relative applications,
        // by unit, with the step's caster.
        private static void RecordCasterRelative(PlanContext context, ProviderPlanningOption option,
            IEnumerable<string> reached)
        {
            List<string> effects = EffectApplicationLifetime.Leaves(context.Request.Source.Effects)
                .Where(leaf => leaf.CasterRelative).Select(leaf => leaf.EffectId)
                .Distinct(StringComparer.Ordinal).ToList();
            if (effects.Count == 0) return;
            foreach (string unit in reached.Distinct(StringComparer.Ordinal))
                foreach (string effect in effects)
                {
                    HashSet<string> appliers;
                    if (!context.Overwritten.TryGetValue(unit + "\u001f" + effect, out appliers))
                        context.Overwritten[unit + "\u001f" + effect] = appliers =
                            new HashSet<string>(StringComparer.Ordinal);
                    appliers.Add(option.Provider.Key.CasterUnitId);
                }
        }

        private static void PlanPerTarget(PlanContext context, IEnumerable<string> pending)
        {
            BuffCastRequest request = context.Request;
            var remaining = pending.ToList();
            foreach (string targetId in remaining.ToArray())
            {
                context.RemovalConflict = null;
                context.SafeCentreFound = false;
                Selection selection = SelectAndReserve(context, new[] { targetId }, remaining);
                if (selection == null)
                {
                    string failure = context.RemovalConflict != null && !context.SafeCentreFound
                        ? ExplicitCastingCompiler.RemovesPlannedEffect + ":" + context.RemovalConflict
                        : request.EnhancementIds.Count == 0
                        ? "no-valid-provider-or-resource" : "requested-enhancement-unavailable";
                    context.Outcomes.Add(Unfulfilled(request, targetId, failure));
                    context.Diagnostics.Add("unfulfilled:" + request.AssignmentId + ":" +
                        targetId + ":" + failure);
                    context.Diagnostics.Add(ProviderSelectionFailure(request, context));
                    RecordFailedDemand(context);
                    remaining.Remove(targetId);
                    continue;
                }
                string[] recipients = ExpectedRecipients(request.Source.Effects, selection.Option,
                    selection.Anchor, new[] { targetId });
                context.Steps.Add(new CastStep(request.Source.SourceId, request.AssignmentId,
                    selection.Option.Provider.Key, selection.Anchor,
                    new[] { selection.Option.NativeTargetForDirectBeneficiary(targetId) },
                    recipients, selection.Reservation, selection.MaterialReservation,
                    selection.Option.BindCasterLevel(request.Source.Effects), false,
                    selection.Option.ExecutionStrategy, selection.Option.ExecutionStrategyReason,
                    selection.AppliedEnhancementIds,
                    EnhancementUsage(selection.AppliedEnhancementIds, context.Enhancements),
                    selection.OmittedEnhancementIds));
                context.Removals.Admit(string.Empty, request.AssignmentId,
                    StepChanges(request, selection.Option, new[] { targetId }));
                context.Recipients.Record(selection.Option, request.Source.Effects,
                    recipients.Concat(new[] { targetId }), selection.Option.Provider.Key.CasterUnitId,
                    selection.Anchor);
                RecordCasterRelative(context, selection.Option, recipients.Concat(new[] { targetId }));
                context.Outcomes.Add(new TargetPlanOutcome(request.Source.SourceId,
                    request.AssignmentId, targetId, TargetOutcomeKind.Fulfilled,
                    request.AssignmentId + ":planned" +
                    (selection.OmittedEnhancementIds.Count == 0 ? string.Empty :
                        ":omitted-optional:" + string.Join(",", selection.OmittedEnhancementIds.ToArray())),
                    new string[0]));
                remaining.Remove(targetId);
            }
        }

        private static void PlanMass(PlanContext context, IEnumerable<string> pending)
        {
            BuffCastRequest request = context.Request;
            var remaining = pending.ToList();
            while (remaining.Count != 0)
            {
                context.RemovalConflict = null;
                context.SafeCentreFound = false;
                Selection selection = SelectAndReserve(context, remaining, remaining);
                if (selection == null)
                {
                    string failure = context.RemovalConflict != null && !context.SafeCentreFound
                        ? ExplicitCastingCompiler.RemovesPlannedEffect + ":" + context.RemovalConflict
                        : request.EnhancementIds.Count == 0
                        ? "no-valid-mass-provider-or-resource"
                        : "requested-enhancement-unavailable";
                    foreach (string targetId in remaining)
                        context.Outcomes.Add(Unfulfilled(request, targetId, failure));
                    context.Diagnostics.Add("unfulfilled-mass-targets:" + request.AssignmentId +
                        ":" + failure + ":" + string.Join(",", remaining.ToArray()));
                    context.Diagnostics.Add(ProviderSelectionFailure(request, context));
                    RecordFailedDemand(context);
                    break;
                }
                string[] covered = remaining.Where(id => selection.Option
                    .CoveredTargetIdsForAnchor(selection.Anchor).Contains(id))
                    .OrderBy(id => id, StringComparer.Ordinal).ToArray();
                string[] recipients = ExpectedRecipients(request.Source.Effects, selection.Option,
                    selection.Anchor, covered);
                // Review R10 (R9-F3): the step's predicted recipients are
                // friendly to the caster by construction, so its confirmation
                // expects only the beneficial branch of a relation predicate (a
                // fresh enemy penalty never confirms); analysis keeps using the
                // complete discovered expression.
                context.Steps.Add(new CastStep(request.Source.SourceId, request.AssignmentId,
                    selection.Option.Provider.Key, selection.Anchor, covered, recipients,
                    selection.Reservation, selection.MaterialReservation,
                    EffectRecipientFactBinding.BindFriendlyRelation(
                        selection.Option.BindCasterLevel(request.Source.Effects)), true,
                    selection.Option.ExecutionStrategy, selection.Option.ExecutionStrategyReason,
                    selection.AppliedEnhancementIds,
                    EnhancementUsage(selection.AppliedEnhancementIds, context.Enhancements),
                    selection.OmittedEnhancementIds));
                context.Removals.Admit(string.Empty, request.AssignmentId, StepChanges(request,
                    selection.Option, selection.Option.AffectedTargetIdsForAnchor(selection.Anchor), selection.Anchor));
                // Review R9 (R8-F3): every unit the step reaches enters the
                // routine's recipient state.
                context.Recipients.Record(selection.Option, request.Source.Effects,
                    recipients.Concat(selection.Option.AffectedTargetIdsForAnchor(selection.Anchor)),
                    selection.Option.Provider.Key.CasterUnitId, selection.Anchor);
                RecordCasterRelative(context, selection.Option,
                    recipients.Concat(selection.Option.AffectedTargetIdsForAnchor(selection.Anchor)));
                foreach (string targetId in covered)
                {
                    context.Outcomes.Add(new TargetPlanOutcome(request.Source.SourceId,
                        request.AssignmentId, targetId, TargetOutcomeKind.Fulfilled,
                        request.AssignmentId + ":planned-mass" +
                        (selection.OmittedEnhancementIds.Count == 0 ? string.Empty :
                            ":omitted-optional:" + string.Join(",", selection.OmittedEnhancementIds.ToArray())),
                        new string[0]));
                    remaining.Remove(targetId);
                }
            }
        }

        private static Selection SelectAndReserve(PlanContext context,
            IEnumerable<string> requiredTargets, IEnumerable<string> allRemainingTargets)
        {
            BuffCastRequest request = context.Request;
            string[] required = requiredTargets.ToArray();
            string[] allRemaining = allRemainingTargets.ToArray();
            IEnumerable<ProviderPlanningOption> eligible = context.Options;
            string pinFailure = null;
            // Pins are hard eligibility constraints applied before any
            // ranking: an unavailable pinned caster/provider stays visible
            // and unresolved rather than falling back to another candidate.
            if (request.CasterUnitId != null)
            {
                IEnumerable<ProviderPlanningOption> pinned = eligible.Where(option =>
                    string.Equals(option.Provider.Key.CasterUnitId, request.CasterUnitId,
                        StringComparison.Ordinal));
                if (!pinned.Any()) pinFailure = "pinned-caster-unavailable:" + request.CasterUnitId;
                else eligible = pinned;
            }
            if (request.SpellbookGuid != null)
            {
                IEnumerable<ProviderPlanningOption> pinned = eligible.Where(option =>
                    string.Equals(option.Provider.Key.SpellbookGuid, request.SpellbookGuid,
                        StringComparison.Ordinal));
                if (!pinned.Any()) pinFailure = pinFailure ?? "pinned-spellbook-unavailable:" + request.SpellbookGuid;
                else eligible = pinned;
            }
            if (request.ProviderKeyConstraint != null)
            {
                IEnumerable<ProviderPlanningOption> pinned = eligible.Where(option =>
                    string.Equals(option.Provider.Key.Canonical, request.ProviderKeyConstraint,
                        StringComparison.Ordinal));
                if (!pinned.Any()) pinFailure = pinFailure ?? "pinned-provider-unavailable:" + request.ProviderKeyConstraint;
                else eligible = pinned;
            }
            if (pinFailure != null)
            {
                context.Diagnostics.Add("pin-unresolved:" + request.AssignmentId +
                    ":" + pinFailure);
                return null;
            }
            // Every intended cast counts its configured enhancement demand once
            // up front — including casts that later proceed without an
            // optional enhancement — so requested/unmet reflect configured
            // intent rather than only the successful subset.
            context.Accounting.RecordEnhancementDemand(
                request.EnhancementSelections
                    .Where(selection => context.Enhancements.ContainsKey(selection.EnhancementId))
                    .Select(selection => selection.EnhancementId),
                context.Enhancements, request.AssignmentId);
            IEnumerable<ProviderPlanningOption> candidates = eligible.Where(option =>
                !context.Policy.BannedProviderKeys.Contains(option.Provider.Key.Canonical) &&
                HasMaterial(option.Provider, context.Materials) &&
                option.LegalAnchorIds.Count != 0 &&
                (!option.RequiresOwnerPetCast || request.Source.Grouping == CastGroupingKind.PerTarget) &&
                required.Any(id => option.ReachableTargetIds.Contains(id)) &&
                IsUnderCap(option.Provider.Key.Canonical, context.Policy, context.CastsByProvider));
            // Recovery (R11-F2): each permitted candidate's best feasible
            // single cast - its enhancement set and its best legal centre
            // whose cast removes nothing an earlier step provides - is decided
            // BEFORE any reservation, and equally prioritized candidates are
            // compared by what that one cast covers (a bard whose single disk
            // covers both requested allies beats one that needs a disk each).
            // Explicit priorities and pins still decide first; the union of a
            // provider's reachable units only breaks ties after that.
            var assessed = candidates.Select(option =>
            {
                var candidate = new CandidateCast { Option = option, Enhancements = ResolveEnhancementSet(context, option) };
                if (!candidate.Enhancements.Available) return candidate;
                // R1-F5 / review R2-F4: the best legal centre whose cast
                // does NOT remove an effect an earlier step of this routine
                // provides; a conflicting centre is skipped before anything
                // is reserved, and only when every centre conflicts is the
                // candidate refused (with the conflict named).
                foreach (string centre in option.LegalAnchorIds
                    .Where(value => option.CoveredTargetIdsForAnchor(value)
                        .Any(id => required.Contains(id)))
                    // Review R11-F2: the centre covering the most outstanding
                    // requested recipients wins; being requested itself only
                    // breaks ties (an unrequested ally midway between two
                    // requested ones covers both with one cast).
                    .OrderByDescending(value => option.CoveredTargetIdsForAnchor(value)
                        .Count(id => allRemaining.Contains(id)))
                    .ThenByDescending(value => required.Contains(value))
                    .ThenBy(value => value, StringComparer.Ordinal))
                {
                    string conflict = context.Removals.RemovesProvided(string.Empty, StepChanges(request, option,
                        request.Source.Grouping == CastGroupingKind.MassConfiguredTargets
                            ? option.AffectedTargetIdsForAnchor(centre) : (IEnumerable<string>)required,
                        request.Source.Grouping == CastGroupingKind.MassConfiguredTargets ? centre : null));
                    if (conflict == null)
                    {
                        candidate.Anchor = centre;
                        candidate.Coverage = option.CoveredTargetIdsForAnchor(centre).Count(id => allRemaining.Contains(id));
                        break;
                    }
                    candidate.FirstConflict = candidate.FirstConflict ?? conflict;
                }
                return candidate;
            }).ToList();
            foreach (CandidateCast candidate in assessed
                .OrderBy(c => Priority(c.Option, context.Policy))
                .ThenByDescending(c => c.Coverage)
                .ThenByDescending(c => allRemaining.All(id => c.Option.ReachableTargetIds.Contains(id)))
                .ThenByDescending(c => allRemaining.Count(id => c.Option.ReachableTargetIds.Contains(id)))
                .ThenByDescending(c => c.Option.EffectiveCasterLevel)
                .ThenByDescending(c => c.Option.ExpectedDurationRounds)
                .ThenBy(c => ResourceRank(context.PoolKinds[c.Option.Provider.ResourcePoolKey]))
                .ThenBy(c => c.Option.Provider.Key.Canonical, StringComparer.Ordinal))
            {
                ProviderPlanningOption option = candidate.Option;
                EnhancementSetResolution enhancements = candidate.Enhancements;
                if (!enhancements.Available)
                    continue;
                string anchor = candidate.Anchor;
                if (string.IsNullOrWhiteSpace(anchor))
                {
                    // Every centre of this candidate conflicts.
                    context.RemovalConflict = context.RemovalConflict ?? candidate.FirstConflict;
                    continue;
                }
                // Review R3-F5: a safe centre exists, so a later refusal is a
                // funding or provider problem, not a removal conflict.
                context.SafeCentreFound = true;
                ResourceReservation reservation;
                string reason;
                // A candidate's full requirements — resource pool, material,
                // and enhancement charges — are committed together below; a
                // candidate rejected before that point leaks no reservation.
                if (!context.Ledger.TryReserve(option.Provider, out reservation, out reason)) continue;
                MaterialReservation materialReservation = ReserveMaterial(option.Provider, context.Materials);
                context.Accounting.RecordNativeAllocation(option.Provider.ResourcePoolKey,
                    reservation.Units, request.AssignmentId);
                ReserveEnhancements(enhancements.AppliedIds, context.Enhancements,
                    context.EnhancementRemaining);
                context.Accounting.RecordEnhancementAllocation(enhancements.AppliedIds,
                    context.Enhancements, request.AssignmentId);                string key = option.Provider.Key.Canonical;
                context.CastsByProvider[key] = context.CastsByProvider.ContainsKey(key)
                    ? context.CastsByProvider[key] + 1 : 1;
                return new Selection(option, anchor, reservation, materialReservation,
                    enhancements.AppliedIds, enhancements.OmittedIds);
            }
            return null;
        }

        // One candidate provider's best feasible single cast (recovery R11-F2).
        private sealed class CandidateCast
        {
            internal ProviderPlanningOption Option;
            internal EnhancementSetResolution Enhancements;
            internal string Anchor;
            internal string FirstConflict;
            internal int Coverage;
        }

        // Required-by-default enhancement policy with a documented
        // deterministic fallback: optional enhancements are dropped from the
        // END of the request order one at a time, and the whole remaining
        // set is revalidated against this provider before any omission is
        // accepted. Targeting modifiers (for example Share) are never
        // omissible — an optional policy cannot drop the modifier that makes
        // the recipient legal, so they stay in the set whenever their charges
        // exist and block the cast when they do not.
        private static EnhancementSetResolution ResolveEnhancementSet(
            PlanContext context, ProviderPlanningOption option)
        {
            List<EnhancementRequest> selections = context.Request.EnhancementSelections
                .Where(selection => context.Enhancements.ContainsKey(selection.EnhancementId))
                .ToList();
            List<string> missing = context.Request.EnhancementSelections
                .Where(selection => !context.Enhancements.ContainsKey(selection.EnhancementId))
                .Select(selection => selection.EnhancementId).ToList();
            List<EnhancementRequest> droppable = selections.Where(selection =>
                !selection.Required && !IsTargetingModifier(context, selection.EnhancementId))
                .ToList();
            List<EnhancementRequest> mandatory = selections.Except(droppable).ToList();
            for (int drop = 0; drop <= droppable.Count; drop++)
            {
                List<EnhancementRequest> candidate = mandatory
                    .Concat(droppable.Take(droppable.Count - drop)).ToList();
                if (missing.Any(id => candidate.Any(selection => selection.EnhancementId == id)))
                    continue;
                if (EnhancementsAvailable(option.Provider,
                        candidate.Select(selection => selection.EnhancementId).ToList(),
                        context.Enhancements, context.EnhancementRemaining))
                    return new EnhancementSetResolution(true,
                        candidate.Select(selection => selection.EnhancementId).ToList(),
                        droppable.Skip(droppable.Count - drop)
                            .Select(selection => selection.EnhancementId).ToList(),
                        null);
            }
            string failure = missing.Count != 0
                ? "enhancement-unknown:" + string.Join(",", missing.ToArray())
                : "requested-enhancement-unavailable";
            return new EnhancementSetResolution(false, new string[0], new string[0], failure);
        }

        private static bool IsTargetingModifier(PlanContext context, string enhancementId)
        {
            CastEnhancementSnapshot enhancement;
            return context.Enhancements.TryGetValue(enhancementId, out enhancement) &&
                enhancement.AffectsTargeting;
        }

        // What one Classic step may apply and realizably remove on its
        // recipients, from the option's own binding (as execution uses).
        // Recovery (R10-F1, R9-F5): a unit a mass step's centre only possibly
        // reaches contributes possible changes only (its reapplication never
        // restores an earlier removal).
        private static EffectChanges StepChanges(BuffCastRequest request, ProviderPlanningOption option,
            IEnumerable<string> recipients, string massAnchor = null)
        {
            return EffectChanges.Merge((recipients ?? new string[0]).Select(recipient =>
            {
                EffectChanges analyzed = EffectChangeAnalysis.Analyze(
                    option.BindForRecipient(request.Source.Effects, recipient),
                    option.Provider.Key.CasterUnitId, recipient);
                return massAnchor == null || option.ReachesDefinitely(massAnchor, recipient)
                    ? analyzed : analyzed.Possible();
            }));
        }

        private static void RecordFailedDemand(PlanContext context)
        {
            // Failed casts still count the native pool units of the best
            // remaining candidate when no provider could serve it; enhancement
            // demand was already recorded for the attempt itself.
            ProviderPlanningOption best = context.Options
                .Where(option => !context.Policy.BannedProviderKeys
                    .Contains(option.Provider.Key.Canonical))
                .OrderBy(o => Priority(o, context.Policy))
                .ThenBy(o => o.Provider.Key.Canonical, StringComparer.Ordinal)
                .FirstOrDefault();
            if (best != null)
                context.Accounting.RecordNativeDemand(best.Provider.ResourcePoolKey,
                    best.Provider.UnitsPerCast, context.Request.AssignmentId);
        }

        private static bool EnhancementsAvailable(
            ProviderSnapshot provider,
            IReadOnlyList<string> requestedIds,
            IDictionary<string, CastEnhancementSnapshot> enhancements,
            IDictionary<string, int?> remaining)
        {
            if (requestedIds == null || requestedIds.Count == 0) return true;
            var selected = new List<CastEnhancementSnapshot>();
            foreach (string id in requestedIds)
            {
                CastEnhancementSnapshot enhancement;
                if (!enhancements.TryGetValue(id, out enhancement) ||
                    !enhancement.IsApplicable(provider)) return false;
                selected.Add(enhancement);
            }
            if (!CastEnhancementSnapshot.AreCompatible(selected)) return false;
            foreach (KeyValuePair<string, int> requirement in
                CastEnhancementSnapshot.UsageRequirements(selected))
            {
                int? uses;
                if (!remaining.TryGetValue(requirement.Key, out uses) ||
                    (uses != null && uses.Value < requirement.Value))
                    return false;
            }
            return true;
        }

        private static void ReserveEnhancements(
            IEnumerable<string> requestedIds,
            IDictionary<string, CastEnhancementSnapshot> enhancements,
            IDictionary<string, int?> remaining)
        {
            List<CastEnhancementSnapshot> selected = (requestedIds ??
                new string[0]).Select(id => enhancements[id]).ToList();
            foreach (KeyValuePair<string, int> requirement in
                CastEnhancementSnapshot.UsageRequirements(selected))
            {
                int? uses = remaining[requirement.Key];
                if (uses != null)
                {
                    if (uses.Value < requirement.Value)
                        throw new InvalidOperationException(
                            "Enhancement usage ledger would become negative.");
                    remaining[requirement.Key] = uses.Value -
                        requirement.Value;
                }
            }
        }

        private static int Priority(ProviderPlanningOption option, ProviderSelectionPolicy policy)
        {
            int value;
            return policy.ExplicitPriorities.TryGetValue(option.Provider.Key.Canonical, out value)
                ? value
                : int.MaxValue;
        }

        private static IDictionary<string, int> EnhancementUsage(
            IEnumerable<string> requestedIds,
            IDictionary<string, CastEnhancementSnapshot> enhancements)
        {
            return CastEnhancementSnapshot.UsageRequirements((requestedIds ??
                new string[0]).Where(id => enhancements.ContainsKey(id))
                .Select(id => enhancements[id]))
                .ToDictionary(value => value.Key, value => value.Value,
                    StringComparer.Ordinal);
        }

        private static string[] ExpectedRecipients(EffectExpression effects,
            ProviderPlanningOption option, string anchorUnitId,
            IEnumerable<string> directTargets)
        {
            bool expands = EffectExpressionTargetAnalysis.Contains(effects, EffectTarget.Party) ||
                EffectExpressionTargetAnalysis.Contains(
                    effects, EffectTarget.AlliedAreaRecipients);
            return (expands ? option.CoveredTargetIdsForAnchor(anchorUnitId) : directTargets)
                .Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal).ToArray();
        }

        private static bool HasMaterial(ProviderSnapshot provider, Dictionary<string, int> materials)
        {
            MaterialRequirementSnapshot requirement = provider.MaterialComponent;
            if (requirement == null) return true;
            int remaining;
            return materials.TryGetValue(requirement.ItemGuid, out remaining) &&
                remaining >= requirement.RequiredCount;
        }

        private static MaterialReservation ReserveMaterial(
            ProviderSnapshot provider,
            Dictionary<string, int> materials)
        {
            MaterialRequirementSnapshot requirement = provider.MaterialComponent;
            if (requirement == null) return null;
            materials[requirement.ItemGuid] -= requirement.RequiredCount;
            return new MaterialReservation(requirement.ItemGuid, requirement.RequiredCount);
        }

        private static bool IsUnderCap(
            string providerKey,
            ProviderSelectionPolicy policy,
            Dictionary<string, int> castsByProvider)
        {
            int maximum;
            if (!policy.MaximumCasts.TryGetValue(providerKey, out maximum)) return true;
            int used;
            castsByProvider.TryGetValue(providerKey, out used);
            return used < maximum;
        }

        private static string ProviderSelectionFailure(
            BuffCastRequest request, PlanContext context)
        {
            List<ProviderPlanningOption> providers = context.Options.ToList();
            int banned = providers.Count(option =>
                context.Policy.BannedProviderKeys.Contains(option.Provider.Key.Canonical));
            int capped = providers.Count(option =>
                !context.Policy.BannedProviderKeys.Contains(option.Provider.Key.Canonical) &&
                !IsUnderCap(option.Provider.Key.Canonical, context.Policy, context.CastsByProvider));
            int policyEligible = providers.Count - banned - capped;
            string reason = request.CasterUnitId != null || request.ProviderKeyConstraint != null ||
                request.SpellbookGuid != null
                ? "pinned-constraint-refusal"
                : providers.Count == 0
                    ? "no-current-provider"
                    : policyEligible == 0
                        ? "provider-policy-refusal"
                        : "temporary-resource-or-target-unavailable";
            return "provider-selection-refused:assignment=" + request.AssignmentId +
                ";source=" + request.Source.SourceId +
                ";reason=" + reason + ";providers=" + providers.Count +
                ";banned=" + banned + ";at-cap=" + capped +
                ";policy-eligible=" + policyEligible;
        }

        private static int ResourceRank(ResourcePoolKind kind)
        {
            if (kind == ResourcePoolKind.Unlimited || kind == ResourcePoolKind.PreparedSlots) return 0;
            if (kind == ResourcePoolKind.AbilityResource || kind == ResourcePoolKind.ItemCharges) return 1;
            return 2;
        }

        private static void ValidateOptions(
            PartyProviderSnapshot snapshot,
            IEnumerable<ProviderPlanningOption> options)
        {
            var snapshotKeys = new HashSet<string>(snapshot.Providers.Select(p => p.Key.Canonical), StringComparer.Ordinal);
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (ProviderPlanningOption option in options)
            {
                if (!snapshotKeys.Contains(option.Provider.Key.Canonical))
                    throw new ArgumentException("Planning option provider is absent from the snapshot.", "options");
                if (!keys.Add(option.Provider.Key.Canonical))
                    throw new ArgumentException("Planning options contain a duplicate provider key.", "options");
            }
        }

        private static TargetPlanOutcome Unfulfilled(BuffCastRequest request,
            string targetId, string failure)
        {
            return new TargetPlanOutcome(request.Source.SourceId, request.AssignmentId,
                targetId, TargetOutcomeKind.Unfulfilled,
                request.AssignmentId + ":" + failure, new string[0]);
        }

        // Per-pool demand/allocation accounting. One instance per plan; the
        // plan's ResourceAllocations are built from it, so UI summaries and
        // execution share one authoritative result.
        private sealed class AllocationAccounting
        {
            private readonly Dictionary<string, ResourcePoolKind> _kinds =
                new Dictionary<string, ResourcePoolKind>(StringComparer.Ordinal);
            private readonly Dictionary<string, int> _available =
                new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly Dictionary<string, int> _requested =
                new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly Dictionary<string, int> _allocated =
                new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly Dictionary<string, HashSet<string>> _traces =
                new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

            internal AllocationAccounting(IEnumerable<ResourcePoolSnapshot> pools,
                IEnumerable<CastEnhancementSnapshot> enhancements)
            {
                foreach (ResourcePoolSnapshot pool in pools)
                    if (pool.Kind != ResourcePoolKind.Unlimited)
                    {
                        _kinds[pool.PoolKey] = pool.Kind;
                        _available[pool.PoolKey] = pool.Remaining;
                    }
                foreach (IGrouping<string, CastEnhancementSnapshot> group in enhancements
                    .GroupBy(value => value.UsagePoolId, StringComparer.Ordinal))
                {
                    // Unlimited usage pools are not budgets; only limited
                    // charge reservoirs get an accounting line.
                    if (group.First().RemainingUses == null) continue;
                    string key = UsagePoolKey(group.Key);
                    _kinds[key] = ResourcePoolKind.ItemCharges;
                    _available[key] = group.First().RemainingUses.Value;
                }
            }

            private static string UsagePoolKey(string usagePoolId)
            {
                return "enhancement:" + usagePoolId;
            }

            internal void RecordEnhancementDemand(IEnumerable<string> enhancementIds,
                IDictionary<string, CastEnhancementSnapshot> enhancements, string assignmentId)
            {
                foreach (KeyValuePair<string, int> requirement in UsageRequirements(
                        enhancementIds, enhancements))
                {
                    Add(UsagePoolKey(requirement.Key), requirement.Value, 0, assignmentId);
                }
            }

            internal void RecordEnhancementAllocation(IEnumerable<string> enhancementIds,
                IDictionary<string, CastEnhancementSnapshot> enhancements, string assignmentId)
            {
                // Demand was already recorded for the attempt; this adds only
                // the charges actually committed.
                foreach (KeyValuePair<string, int> requirement in UsageRequirements(
                        enhancementIds, enhancements))
                {
                    Add(UsagePoolKey(requirement.Key), 0, requirement.Value, assignmentId);
                }
            }

            internal void RecordNativeDemand(string poolKey, int units, string assignmentId)
            {
                Add(poolKey, units, 0, assignmentId);
            }

            internal void RecordNativeAllocation(string poolKey, int units, string assignmentId)
            {
                Add(poolKey, units, units, assignmentId);
            }

            private static Dictionary<string, int> UsageRequirements(
                IEnumerable<string> enhancementIds,
                IDictionary<string, CastEnhancementSnapshot> enhancements)
            {
                return CastEnhancementSnapshot.UsageRequirements((enhancementIds ??
                    new string[0]).Where(id => enhancements.ContainsKey(id))
                    .Select(id => enhancements[id]))
                    .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            }

            private void Add(string poolKey, int requested, int allocated, string assignmentId)
            {
                if (requested == 0 && allocated == 0) return;
                _requested[poolKey] = _requested.ContainsKey(poolKey)
                    ? _requested[poolKey] + requested : requested;
                _allocated[poolKey] = _allocated.ContainsKey(poolKey)
                    ? _allocated[poolKey] + allocated : allocated;
                HashSet<string> traces;
                if (!_traces.TryGetValue(poolKey, out traces))
                    _traces[poolKey] = traces = new HashSet<string>(StringComparer.Ordinal);
                traces.Add(assignmentId);
            }

            internal IReadOnlyList<ResourcePoolAllocation> Build()
            {
                var result = new List<ResourcePoolAllocation>();
                foreach (string poolKey in _requested.Keys
                    .Union(_allocated.Keys, StringComparer.Ordinal)
                    .OrderBy(key => key, StringComparer.Ordinal))
                {
                    int available;
                    _available.TryGetValue(poolKey, out available);
                    int requested, allocated;
                    _requested.TryGetValue(poolKey, out requested);
                    _allocated.TryGetValue(poolKey, out allocated);
                    ResourcePoolKind kind;
                    _kinds.TryGetValue(poolKey, out kind);
                    HashSet<string> traces;
                    _traces.TryGetValue(poolKey, out traces);
                    result.Add(new ResourcePoolAllocation(poolKey, kind, available,
                        requested, allocated, traces ?? new HashSet<string>()));
                }
                return result;
            }
        }

        private sealed class EnhancementSetResolution
        {
            internal EnhancementSetResolution(bool available, IReadOnlyList<string> appliedIds,
                IReadOnlyList<string> omittedIds, string failure)
            {
                Available = available;
                AppliedIds = appliedIds ?? new string[0];
                OmittedIds = omittedIds ?? new string[0];
                Failure = failure ?? string.Empty;
            }

            internal bool Available;
            internal IReadOnlyList<string> AppliedIds;
            internal IReadOnlyList<string> OmittedIds;
            internal string Failure;
        }

        private sealed class Selection
        {
            internal Selection(
                ProviderPlanningOption option,
                string anchor,
                ResourceReservation reservation,
                MaterialReservation materialReservation,
                IReadOnlyList<string> appliedEnhancementIds,
                IReadOnlyList<string> omittedEnhancementIds)
            {
                Option = option;
                Anchor = anchor;
                Reservation = reservation;
                MaterialReservation = materialReservation;
                AppliedEnhancementIds = appliedEnhancementIds;
                OmittedEnhancementIds = omittedEnhancementIds;
            }

            internal ProviderPlanningOption Option;
            internal string Anchor;
            internal ResourceReservation Reservation;
            internal MaterialReservation MaterialReservation;
            internal IReadOnlyList<string> AppliedEnhancementIds;
            internal IReadOnlyList<string> OmittedEnhancementIds;
        }
    }
}
