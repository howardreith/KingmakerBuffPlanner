using System;
using System.Collections.Generic;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Effects;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.UI
{
    // The casting-graph workspace (addendum v1.1): buff -> caster/source ->
    // target creates one casting, drawn as one connection; the casting's
    // inspector edits only that casting. Selection and focus never mutate
    // the document; every mutation goes through the authoring service with
    // its disclosed scope and Undo. Capacity comes from the compiled plans'
    // own ledgers - the graph keeps no counter of its own.
    public sealed partial class CastingWorkspaceSession
    {
        // ------------------------------------------------------------------
        // Focus (never a mutation)
        // ------------------------------------------------------------------

        // Chooses the buff the graph shows. The chosen caster stays chosen
        // when it can cast the new buff too; its source is re-chosen only
        // when it has exactly one way to cast it.
        public void SelectGraphBuff(string sourceId, CastingWorkspaceInputs inputs = null)
        {
            if (inputs != null) _lastInputs = inputs;
            string previousCaster = Draft.CasterUnitId ?? SelectedCasterUnitId;
            bool changed = !string.Equals(sourceId ?? string.Empty, SelectedSourceId ?? string.Empty,
                StringComparison.Ordinal);
            SelectBuff(sourceId);
            Draft.SourceId = SelectedSourceId;
            EditingFocusCastingId = null;
            if (!changed) return;
            Draft.Ability = null;
            Draft.SpellbookGuid = null;
            _draftProviderKey = string.Empty;
            _resolvedDraftKey = string.Empty;
            if (previousCaster != null && _lastInputs != null &&
                CapableCasterUnitIdsForSource(_lastInputs, SelectedSourceId).Contains(previousCaster))
                SelectGraphCaster(previousCaster);
            else
            {
                SelectCaster(null);
                Draft.CasterUnitId = null;
            }
        }

        // Chooses who casts the next casting. A caster with exactly one way to
        // cast the selected buff has that source chosen with it; with several,
        // the exact source must be chosen before a casting can be added.
        public void SelectGraphCaster(string casterUnitId, CastingWorkspaceInputs inputs = null)
        {
            if (inputs != null) _lastInputs = inputs;
            EditingFocusCastingId = null;
            ConfigureGraphDraftCaster(casterUnitId);
        }

        // Recomputes the exact next-casting context before replacing its
        // provider key. This matters when the player clicks the already
        // selected caster's header: a multi-source caster moves from an
        // exact provider to "choose a source", which is a real context
        // transition even though the caster itself did not change.
        private void ConfigureGraphDraftCaster(string casterUnitId)
        {
            string previousProviderKey = _draftProviderKey ?? string.Empty;
            ChooseDraftCaster(casterUnitId);
            ProviderPlanningOption exact = null;
            if (_lastInputs != null && !string.IsNullOrEmpty(casterUnitId))
            {
                List<ProviderPlanningOption> sources = SourceOptionsFor(_lastInputs,
                    SelectedSourceId, casterUnitId);
                if (sources.Count == 1 && TwinCount(_lastInputs, sources[0].Provider.Key) == 1)
                    exact = sources[0];
            }
            string nextProviderKey = exact == null ? string.Empty : exact.Provider.Key.Canonical;
            if (!string.Equals(previousProviderKey, nextProviderKey, StringComparison.Ordinal))
                ClearDraftTransientChoices();
            Draft.Ability = exact == null ? null : exact.Provider.Key.Ability;
            Draft.SpellbookGuid = exact == null ? null : exact.Provider.Key.SpellbookGuid;
            _draftProviderKey = nextProviderKey;
            _resolvedDraftKey = exact == null ? string.Empty : DraftResolutionKey();
        }

        // Chooses the exact source (spellbook level, item or ability) of the
        // next casting, and its caster with it.
        public AuthoringEditResult SelectGraphSource(string providerKey,
            CastingWorkspaceInputs inputs = null)
        {
            LeaveProblemNavigation();
            AuthoringEditResult result = ChooseDraftProvider(providerKey, inputs);
            if (result.Applied)
            {
                EditingFocusCastingId = null;
                CancelGraphEditIntent();
            }
            return result;
        }

        // Focuses one casting and shows it where it lives (its buff and its
        // routine). Only the focus changes.
        public void FocusGraphCasting(string castingId)
        {
            CancelGraphEditIntent();
            FocusCasting(castingId);
            PlannedCasting casting = FocusedCasting();
            if (casting == null) return;
            if (!string.Equals(SelectedSourceId, casting.SourceId, StringComparison.Ordinal))
            {
                SelectBuff(casting.SourceId);
                Draft.SourceId = casting.SourceId;
            }
            if (!string.Equals(SelectedRoutineId, casting.RoutineId, StringComparison.Ordinal))
                SelectRoutine(casting.RoutineId);
        }

        public void ClearGraphFocus()
        {
            LeaveProblemNavigation();
            EditingFocusCastingId = null;
            CancelGraphEditIntent();
        }

        // ------------------------------------------------------------------
        // Authoring (explicit, undoable, disclosed scope)
        // ------------------------------------------------------------------

        // The graph's primary gesture: with a buff and an exact source
        // chosen, clicking a legal target adds ONE casting from that source
        // to that target (a group ability: one casting centred there) and
        // focuses it; sibling castings are untouched. A target that already
        // has a casting of this buff in this routine is never silently
        // stolen or doubled: its casting is shown instead.
        public CastingGraphEditResult AddGraphCasting(string unitId,
            CastingWorkspaceInputs inputs = null)
        {
            LeaveProblemNavigation();
            if (inputs != null) _lastInputs = inputs;
            if (_lastInputs == null)
                return GraphRefusal("draft-ability-unresolved:no-discovery-inputs");
            ProviderPlanningOption option = ResolveDraftOption(out string draftRefusal);
            if (option == null) return GraphRefusal(draftRefusal);
            string source = SelectedSourceId;
            string caster = Draft.CasterUnitId ?? SelectedCasterUnitId;
            UnitSnapshot unit = _lastInputs.Snapshot.Units.FirstOrDefault(value =>
                string.Equals(value.UnitId, unitId, StringComparison.Ordinal));
            if (unit == null) return GraphRefusal("target-not-in-party:" + unitId);
            bool? group = IsGroupSource(_lastInputs, source);
            if (group == null) return GraphRefusal("ability-targeting-unsupported:" + source);
            PlannedCasting existing = ExistingCastingFor(source, option.Provider.Key.Ability, caster,
                SelectedRoutineId, unitId, group.Value);
            if (existing != null)
            {
                EditingFocusCastingId = existing.CastingId;
                CancelGraphEditIntent();
                return new CastingGraphEditResult(AuthoringEditResult.Refuse(
                    "target-already-has-casting:" + existing.CastingId), existing.CastingId, true);
            }
            PlannedCasting casting;
            string castingId = NextCastingId();
            if (!group.Value)
            {
                // §4: the draft's selected targeting modifiers resolve
                // BEFORE the reach check — a personal spell with Share
                // selected reaches the allies the verified modifier adds,
                // exactly as the compiler will judge it. The modifier sees
                // the COMPLETE prospective intent (review F2: the same
                // resolver the compiler uses, never a null casting).
                casting = new PlannedCasting(castingId, SelectedRoutineId, 0, source,
                    option.Provider.Key.Ability, caster, NullIfEmpty(option.Provider.Key.SpellbookGuid),
                    CastingTargetMode.DirectTarget, unitId, null, null,
                    Draft.TargetingModifiers.ToList(), Draft.Enhancements.ToList(),
                    Draft.ExistingEffectPolicy, null, CastingAuthoringState.Ready, null);
                ProviderPlanningOption effective = option;
                if (Draft.TargetingModifiers.Count != 0)
                {
                    string modifierRefusal;
                    effective = ApplyGraphTargetingModifiers(Draft.TargetingModifiers,
                        _lastInputs, casting, option, out modifierRefusal);
                    if (effective == null) return GraphRefusal(modifierRefusal);
                }
                if (!effective.ReachableTargetIds.Contains(unitId))
                    return GraphRefusal("target-unreachable:" + unitId);
                string invalid = InvalidTargetReason(unit);
                if (invalid != null) return GraphRefusal(invalid + ":" + unitId);
            }
            else
            {
                CastingTargetMode mode;
                CastingOrigin origin;
                if (string.Equals(unitId, caster, StringComparison.Ordinal) &&
                    option.LegalAnchorIds.Contains(caster))
                {
                    mode = CastingTargetMode.CasterCenteredOrigin;
                    origin = CastingOrigin.CasterCentered();
                }
                else if (option.LegalAnchorIds.Contains(unitId))
                {
                    mode = CastingTargetMode.AnchoredOrigin;
                    origin = CastingOrigin.Anchored(unitId);
                }
                else return GraphRefusal("origin-anchor-illegal:" + unitId);
                casting = new PlannedCasting(castingId, SelectedRoutineId, 0, source,
                    option.Provider.Key.Ability, caster, NullIfEmpty(option.Provider.Key.SpellbookGuid),
                    mode, null, origin, null, null, null, Draft.ExistingEffectPolicy, null,
                    CastingAuthoringState.Ready, null);
            }
            AuthoringEditResult result = _authoring.AddCasting(casting);
            if (result.Applied)
            {
                EditingFocusCastingId = casting.CastingId;
                CancelGraphEditIntent();
            }
            return new CastingGraphEditResult(result, result.Applied ? casting.CastingId : null, false);
        }

        // Adds or removes one enhancement on the FOCUSED casting only. Only a
        // verified enhancement of that casting's own caster that applies to
        // its exact source can be added; an incompatible one (a second rod) is
        // refused with its reason, never swapped for the one already chosen.
        // A pool that cannot fund it is not refused here: the compiler blocks
        // the casting atomically and the budget shows the deficit.
        public AuthoringEditResult ToggleFocusedEnhancement(string enhancementId,
            CastingWorkspaceInputs inputs = null)
        {
            if (inputs != null) _lastInputs = inputs;
            PlannedCasting focused = FocusedCasting();
            if (focused == null) return AuthoringEditResult.Refuse("no-editing-focus");
            if (string.IsNullOrWhiteSpace(enhancementId))
                return AuthoringEditResult.Refuse("enhancement-unavailable:");
            if (focused.Enhancements.Any(value => string.Equals(value.EnhancementId, enhancementId,
                    StringComparison.Ordinal)))
                return UpdateFocusedCasting(focused.WithEnhancementSelections(
                    focused.Enhancements.Where(value => !string.Equals(value.EnhancementId,
                        enhancementId, StringComparison.Ordinal))));
            if (_lastInputs == null)
                return AuthoringEditResult.Refuse("draft-ability-unresolved:no-discovery-inputs");
            CastEnhancementSnapshot enhancement = _lastInputs.Enhancements.FirstOrDefault(value =>
                string.Equals(value.EnhancementId, enhancementId, StringComparison.Ordinal) &&
                string.Equals(value.CasterUnitId, focused.CasterUnitId, StringComparison.Ordinal));
            if (enhancement == null)
                return AuthoringEditResult.Refuse("enhancement-unavailable:" + enhancementId);
            if (enhancement.AffectsTargeting)
                return AuthoringEditResult.Refuse("enhancement-changes-targeting:" + enhancementId);
            if (!OffersEnhancement(enhancement, EffectiveRecordAbility(focused, _lastInputs), focused.SpellbookGuid, _lastInputs))
                return AuthoringEditResult.Refuse("enhancement-not-applicable:" + enhancementId);
            // Everyday-use v1.2 §8: a NEW choice must also be meaningful
            // for this exact buff; removing a saved irrelevant choice is
            // always allowed (it stays visible and explained).
            ProviderSnapshot addProvider = FindRecordOption(_lastInputs, focused) == null
                ? null : FindRecordOption(_lastInputs, focused).Provider;
            string relevanceFailure = Domain.Planning.CastEnhancementRelevance.OfferFailure(
                enhancement, addProvider);
            if (relevanceFailure.Length != 0)
                return AuthoringEditResult.Refuse("enhancement-not-meaningful:" + enhancementId +
                    ":" + relevanceFailure);
            ProviderPlanningOption option = FindRecordOption(_lastInputs, focused);
            string failure = option == null ? string.Empty
                : enhancement.ApplicabilityFailure(option.Provider);
            if (failure.Length != 0)
                return AuthoringEditResult.Refuse("enhancement-not-applicable:" + enhancementId +
                    ":" + failure);
            List<CastEnhancementSnapshot> combined = focused.Enhancements
                .Select(selection => _lastInputs.Enhancements.FirstOrDefault(value =>
                    string.Equals(value.EnhancementId, selection.EnhancementId,
                        StringComparison.Ordinal) &&
                    string.Equals(value.CasterUnitId, focused.CasterUnitId, StringComparison.Ordinal)))
                .Where(value => value != null).Concat(new[] { enhancement }).ToList();
            if (!CastEnhancementSnapshot.AreCompatible(combined))
                return AuthoringEditResult.Refuse("enhancement-incompatible:" + enhancementId);
            return UpdateFocusedCasting(focused.WithEnhancementSelections(focused.Enhancements
                .Concat(new[] { new AuthoredEnhancementSelection(enhancementId, true, null) })));
        }

        // Moves the focused casting to another recipient: a direct casting to
        // another target, a group casting to another origin. Portrait clicks
        // reach it through ClickGraphRecipient, which judges legality first.
        public AuthoringEditResult RetargetFocusedCasting(string unitId)
        {
            PlannedCasting focused = FocusedCasting();
            if (focused == null) return AuthoringEditResult.Refuse("no-editing-focus");
            if (focused.TargetMode == CastingTargetMode.DirectTarget)
            {
                if (string.Equals(focused.DirectTargetUnitId, unitId, StringComparison.Ordinal))
                    return AuthoringEditResult.Refuse("target-unchanged");
                return SetFocusedTargeting(CastingTargetMode.DirectTarget, unitId, null, null);
            }
            bool casterCentred = string.Equals(unitId, focused.CasterUnitId, StringComparison.Ordinal);
            return SetFocusedTargeting(
                casterCentred ? CastingTargetMode.CasterCenteredOrigin : CastingTargetMode.AnchoredOrigin,
                null, casterCentred ? null : unitId, focused.RequiredCoverageUnitIds);
        }

        // ------------------------------------------------------------------
        // Read model
        // ------------------------------------------------------------------

        public CastingGraphView BuildGraph(CastingWorkspaceInputs inputs)
        {
            if (inputs == null) throw new ArgumentNullException("inputs");
            // The selected run (live effects, this routine's reservations)
            // and the explicitly labelled one-pass sequence over the whole
            // plan: the two budget views the addendum requires. The caster
            // lane's counts come from the one-pass plan's own ledger.
            SettleSelectionForParty(inputs);
            CurrentPartyPlanView party = PartyView(inputs);
            ExplicitCastingPlan plan = Compile(inputs, SelectedRoutineId, false);
            CastingApplyDecision routineGate = _gate.Evaluate(
                plan, ApplyMode, SelectedRoutineId);
            RefreshProblemNavigation(routineGate);
            // After it: removing the last blocker ends the navigation that was
            // holding the removed casting's buff selected.
            SettleBuffSelection(inputs);
            CastingForecast onePass = ForecastOnePass(inputs);
            RefreshPoolLabels(inputs);
            if (EditingFocusCastingId != null && FocusedCasting() == null)
                EditingFocusCastingId = null;
            if (string.IsNullOrEmpty(SelectedSourceId))
            {
                string first = FirstSourceId(inputs);
                if (!string.IsNullOrEmpty(first)) SelectedSourceId = first;
            }
            string source = SelectedSourceId ?? string.Empty;
            if (string.IsNullOrEmpty(Draft.SourceId)) Draft.SourceId = source;
            var names = inputs.Snapshot.Units.ToDictionary(unit => unit.UnitId,
                unit => string.IsNullOrWhiteSpace(unit.DisplayName) ? unit.UnitId : unit.DisplayName,
                StringComparer.Ordinal);
            Func<string, string> nameOf = unitId => unitId == null ? null
                : names.TryGetValue(unitId, out string name) ? name : unitId;
            var view = new CastingGraphView
            {
                SelectedSourceId = source,
                SelectedRoutineId = SelectedRoutineId,
                SelectedRoutineName = RoutineDisplayName(SelectedRoutineId),
                FocusedCastingId = EditingFocusCastingId
            };
            List<WorkspaceSourceOption> sources = BuildSourceOptions(inputs, source);
            // A casting-specific refusal remains inspectable when discovery
            // no longer supplies its buff. Keep a selected reveal target;
            // this placeholder provides no provider or readiness judgment.
            if (ProblemNavigation.Active && !sources.Any(value =>
                    string.Equals(value.SourceId, source, StringComparison.Ordinal)))
                sources.Add(new WorkspaceSourceOption(source, PlannerText.Get("authoring.savedUnavailable"), true,
                    iconAbility: FocusedCasting()?.Ability));
            WorkspaceSourceOption selected = sources.FirstOrDefault(value => value.Selected);
            view.SelectedSourceCaption = selected == null ? (source.Length == 0 ? PlannerText.Get("authoring.noneSelected")
                : PlannerText.Get("authoring.unnamedSource")) : selected.Label;
            view.SelectedSourceIcon = selected == null ? null : selected.IconAbility;
            view.SelectedSourceIsGroup = source.Length == 0 ? null : IsGroupSource(inputs, source);
            view.Routines = _authoring.Document.Routines.Select(routine => new CastingGraphRoutineTab(
                routine.RoutineId, RoutineDisplayName(routine.RoutineId),
                party.CountIn(routine.RoutineId),
                string.Equals(routine.RoutineId, SelectedRoutineId, StringComparison.Ordinal))).ToList();
            view.Catalogue = sources.Select(value => new CastingGraphCatalogueEntry(value,
                party.Castings.Count(casting =>
                    string.Equals(casting.SourceId, value.SourceId, StringComparison.Ordinal) &&
                    string.Equals(casting.RoutineId, SelectedRoutineId, StringComparison.Ordinal)),
                party.Castings.Count(casting =>
                    string.Equals(casting.SourceId, value.SourceId, StringComparison.Ordinal))))
                .ToList();
            // Castings of the selected buff in the selected routine: the graph.
            List<ResolvedCasting> shown = plan.Castings.Where(value =>
                string.Equals(value.SourceId, source, StringComparison.Ordinal) &&
                string.Equals(value.RoutineId, SelectedRoutineId, StringComparison.Ordinal)).ToList();
            view.OtherRoutineCastings = party.Castings.Count(value =>
                string.Equals(value.SourceId, source, StringComparison.Ordinal) &&
                !string.Equals(value.RoutineId, SelectedRoutineId, StringComparison.Ordinal));
            List<CastingGraphCasting> chips = BuildGraphChips(plan, onePass.Plan, shown, inputs);
            view.Castings = chips;
            view.Casters = BuildGraphCasters(inputs, onePass.Plan, source, chips);
            CastingGraphCasterNode chosenCaster = view.Casters.FirstOrDefault(value => value.Selected);
            view.SelectedCasterUnitId = chosenCaster == null ? null : chosenCaster.UnitId;
            CastingGraphSourceRow chosenRow = chosenCaster == null ? null
                : chosenCaster.Sources.FirstOrDefault(value => value.Selected);
            view.SelectedSourceDescription = chosenRow == null ? string.Empty : chosenRow.Description;
            view.SelectedSourceDurationText = chosenRow == null ? string.Empty : chosenRow.DurationText;
            view.SelectedSourceExact = chosenRow != null;
            view.SelectedProviderKey = chosenRow == null ? null : chosenRow.ProviderKey;
            ProviderPlanningOption chosenOption = chosenRow == null ? null
                : FindProviderOption(inputs, source, chosenRow.ProviderKey);
            view.SelectedSourceAbility = chosenOption == null || chosenOption.Provider == null
                ? view.SelectedSourceIcon : chosenOption.Provider.Key.Ability;
            EffectExpression selectedExpression = DiscoveredEffectLookup.ForAbility(inputs.EffectsBySource,
                view.SelectedSourceAbility, source);
            view.SelectedSourceIsArea = selectedExpression != null && EffectExpressionTargetAnalysis.Contains(
                selectedExpression, EffectTarget.AlliedAreaRecipients);
            // §4: the target lane shows the SAME eligibility the Add path
            // and the compiler judge — the draft's selected targeting
            // modifiers applied to the chosen option, with the complete
            // prospective draft intent (review F2). v1.2 §7/E16: the
            // modifier controls (Share Transmutation) sit exactly here —
            // after the exact source, before the target click.
            ProviderPlanningOption targetOption = chosenOption;
            string targetRefusal = chosenOption == null
                ? "draft-ability-unresolved:exact-source-not-selected" : null;
            PlannedCasting draftIntent = chosenOption == null ||
                string.IsNullOrEmpty(Draft.CasterUnitId ?? chosenCaster?.UnitId)
                    ? null : ProspectiveDraftCasting(chosenOption);
            if (draftIntent != null)
            {
                view.NextCastingModifiers = BuildModifierOptions(inputs, draftIntent,
                    chosenOption, Draft.TargetingModifiers);
                if (Draft.TargetingModifiers.Count != 0)
                {
                    targetOption = ApplyGraphTargetingModifiers(Draft.TargetingModifiers,
                        inputs, draftIntent, chosenOption, out targetRefusal);
                }
            }
            view.Targets = BuildGraphTargets(inputs, targetOption, view.SelectedSourceIsGroup,
                targetRefusal, plan, chips);
            view.Inspector = BuildGraphInspector(inputs, plan, onePass.Plan, chips, nameOf);
            view.Guidance = CastingGraphText.Guidance(source.Length != 0,
                chosenCaster == null ? null : chosenCaster.DisplayName,
                chosenCaster == null ? 0 : chosenCaster.Sources.Count,
                chosenRow == null ? null : chosenRow.Label,
                view.SelectedSourceIsGroup == true, chips.Count);
            // Budgets: the selected run and the whole plan in one pass, each
            // labelled; a preview never approves anything.
            view.SelectedRunLabel = PlannerText.Get("authoring.runAlone", RoutineDisplayName(SelectedRoutineId));
            view.SelectedRunBudget = FooterLinesOf(plan);
            view.OnePassLabel = PlannerText.Get("authoring.onePass", string.Join(" > ", _authoring.Document.Routines.Select(value => RoutineDisplayName(value.RoutineId)).ToArray()));
            view.OnePassBudget = FooterLinesOf(onePass.Plan);
            view.SelectedRoutineGate = routineGate;
            view.ReviewStatus = _review.StatusFor(SelectedRoutineId);
            List<ResolvedCasting> routineCastings = plan.Castings.Where(value => string.Equals(
                value.RoutineId, SelectedRoutineId, StringComparison.Ordinal)).ToList();
            view.RoutineCastingCount = routineCastings.Count;
            view.RoutineHiddenCount = party.HiddenIn(SelectedRoutineId);
            view.RoutineReadyCount = routineCastings.Count(value =>
                value.Readiness == ResolvedCastingReadiness.Ready);
            view.OnePassShortCount = onePass.Plan.Castings.Count(value =>
                string.Equals(value.RoutineId, SelectedRoutineId, StringComparison.Ordinal) &&
                value.Readiness == ResolvedCastingReadiness.Blocked &&
                plan.Castings.Any(alone => string.Equals(alone.CastingId, value.CastingId,
                    StringComparison.Ordinal) && alone.IsExecutable));
            return view;
        }

        private IReadOnlyList<string> FooterLinesOf(ExplicitCastingPlan plan)
        {
            var rows = plan.BudgetLines.Select(line => new WorkspaceBudgetRow(line, BudgetLabel(line)))
                .ToList();
            WorkspaceBudgetRow.DisambiguateLabels(rows);
            return WorkspaceBudgetRow.FooterLines(rows);
        }

        private List<CastingGraphCasting> BuildGraphChips(ExplicitCastingPlan plan,
            ExplicitCastingPlan onePass, List<ResolvedCasting> shown, CastingWorkspaceInputs inputs)
        {
            var chips = new List<CastingGraphCasting>();
            foreach (ResolvedCasting casting in shown)
            {
                PlannedCasting record = _authoring.Document.Castings.FirstOrDefault(value =>
                    string.Equals(value.CastingId, casting.CastingId, StringComparison.Ordinal));
                string target = casting.TargetMode == CastingTargetMode.DirectTarget
                    ? casting.DirectTargetUnitId
                    : casting.TargetMode == CastingTargetMode.CasterCenteredOrigin
                        ? casting.CasterUnitId : casting.Origin == null ? null : casting.Origin.AnchorUnitId;
                bool review = casting.Provenance != null && casting.Provenance.UnresolvedReviewItems.Count != 0;
                string reason = casting.ReadinessReasons
                    .Where(code => !review || !code.StartsWith("import-review-unresolved",
                        StringComparison.Ordinal))
                    .Select(WorkspaceReasonText.Describe).FirstOrDefault() ??
                    (review ? PlannerText.Get("authoring.importReview") : string.Empty);
                ResolvedCasting whole = onePass.CastingById(casting.CastingId);
                ProviderPlanningOption chipOption = casting.Provider == null ? null
                    : inputs.ProviderOptions.FirstOrDefault(value => value != null &&
                        value.Provider != null && string.Equals(value.Provider.Key.Canonical,
                            casting.Provider.Canonical, StringComparison.Ordinal));
                string chipDescription = chipOption == null
                    ? string.Empty : chipOption.Provider.Description;
                string chipDuration = chipOption == null
                    ? string.Empty : chipOption.Provider.DurationText;
                string chipTitle = chipOption == null
                    ? string.Empty : chipOption.Provider.DisplayName;
                chips.Add(new CastingGraphCasting(casting.CastingId, casting.RoutineId,
                    casting.Order, casting.CasterUnitId,
                    casting.Provider == null ? null : casting.Provider.Canonical,
                    casting.TargetMode, target,
                    casting.TargetMode == CastingTargetMode.DirectTarget ? new string[0]
                        : (IEnumerable<string>)casting.PredictedBeneficiaryUnitIds,
                    casting.RequiredCoverageUnitIds,
                    casting.CoverageGaps.Select(gap => gap.UnitId),
                    casting.Readiness, GraphStatusLabel(casting, inputs), reason,
                    casting.Enhancements.Select(selection => EnhancementBadge(inputs,
                        selection.EnhancementId, casting.CasterUnitId)),
                    string.Join(", ", casting.Cost.Select(CostLabel).ToArray()),
                    string.Equals(casting.CastingId, EditingFocusCastingId, StringComparison.Ordinal),
                    record == null ? CastingAuthoringState.Draft : record.State, review,
                    casting.IsExecutable && whole != null &&
                        whole.Readiness == ResolvedCastingReadiness.Blocked,
                    casting.IsExecutable && whole != null &&
                        whole.Readiness == ResolvedCastingReadiness.AlreadySatisfied,
                    chipDescription, chipDuration, chipTitle,
                    casting.Provider == null ? null : casting.Provider.Ability)
                {
                    NeedsItemSourceChoice = casting.ReadinessReasons.Any(ItemSourceResolution.IsRefusal)
                });
            }
            // Parallel castings (same caster, source and target) stay distinct.
            foreach (IGrouping<string, CastingGraphCasting> same in chips.GroupBy(value =>
                (value.CasterUnitId ?? string.Empty) + "|" + (value.SourceProviderKey ?? string.Empty) +
                "|" + (value.TargetUnitId ?? string.Empty), StringComparer.Ordinal))
            {
                int index = 0;
                int count = same.Count();
                foreach (CastingGraphCasting chip in same.OrderBy(value => value.Order))
                {
                    chip.ParallelIndex = index++;
                    chip.ParallelCount = count;
                }
            }
            return chips;
        }

        private static string GraphStatusLabel(ResolvedCasting casting,
            CastingWorkspaceInputs inputs = null)
        {
            bool cannotRun = casting.Readiness == ResolvedCastingReadiness.Ready &&
                ExplicitCastingStepConverter.StandardExecutionLimitation(casting,
                    TargetingModifierEnhancementMap(inputs)) != null;
            if (casting.ReadinessReasons.Any(ItemSourceResolution.IsRefusal))
                return CastingGraphText.ItemSourceNeeded;
            return CastingGraphText.CardStatus(casting.Readiness, cannotRun, casting.ExistingEffectNotes);
        }

        private string EnhancementBadge(CastingWorkspaceInputs inputs, string enhancementId,
            string casterUnitId)
        {
            CastEnhancementSnapshot enhancement = inputs == null ? null : inputs.Enhancements
                .FirstOrDefault(value => string.Equals(value.EnhancementId, enhancementId,
                        StringComparison.Ordinal) &&
                    string.Equals(value.CasterUnitId, casterUnitId, StringComparison.Ordinal));
            if (enhancement == null) return EnhancementName(enhancementId);
            return EnhancementTitle(enhancement);
        }

        // The enhancement's own effect name ("Extend Spell", "Powerful
        // Change") when it has one, else the item/feature name.
        private static string EnhancementTitle(CastEnhancementSnapshot enhancement)
        {
            string effect = enhancement.EffectDisplayName;
            bool generic = string.IsNullOrWhiteSpace(effect) ||
                string.Equals(effect, "Metamagic", StringComparison.Ordinal) ||
                string.Equals(effect, "Class feature", StringComparison.Ordinal);
            return generic ? enhancement.DisplayName : effect;
        }

        private List<CastingGraphCasterNode> BuildGraphCasters(CastingWorkspaceInputs inputs,
            ExplicitCastingPlan onePass, string source, List<CastingGraphCasting> chips)
        {
            var nodes = new List<CastingGraphCasterNode>();
            HashSet<string> capable = CapableCasterUnitIdsForSource(inputs, source);
            var partyIds = new HashSet<string>(inputs.Snapshot.Units.Select(unit => unit.UnitId),
                StringComparer.Ordinal);
            // Every caster a shown casting starts from stays on the page too,
            // even one that can no longer cast the buff, so no line dangles.
            var casting = new HashSet<string>(chips.Where(value => value.CasterUnitId != null &&
                partyIds.Contains(value.CasterUnitId)).Select(value => value.CasterUnitId),
                StringComparer.Ordinal);
            if (chips.Any(value => value.CasterUnitId == null))
                nodes.Add(new CastingGraphCasterNode(string.Empty, PlannerText.Get("authoring.needsCaster"), false, null,
                    PlannerText.Get("authoring.unassigned"), true));
            // Only while the party cannot be read (nothing is hidden then).
            else if (chips.Any(value => !partyIds.Contains(value.CasterUnitId)))
                nodes.Add(new CastingGraphCasterNode(string.Empty, PlannerText.Get("party.absent.caster"), false, null,
                    PlannerText.Get("party.unreadable"), true));
            string chosenCaster = Draft.CasterUnitId ?? SelectedCasterUnitId;
            // Every row with the caster's name, so a pool shared across the
            // party (item charges) is disclosed under each caster.
            var allRows = new List<KeyValuePair<string, CastingGraphSourceRow>>();
            // The same native resources with no plan reservations at all: a
            // source that is empty even then is genuinely spent, never
            // "none left after the plan" (owner report after 0.6.11 Clear).
            CastingCapacity withoutPlan = null;
            foreach (UnitSnapshot unit in inputs.Snapshot.Units)
            {
                if (!capable.Contains(unit.UnitId) && !casting.Contains(unit.UnitId)) continue;
                List<ProviderPlanningOption> options = SourceOptionsFor(inputs, source, unit.UnitId);
                var rows = new List<CastingGraphSourceRow>();
                foreach (ProviderPlanningOption option in options)
                {
                    ProviderSnapshot provider = option.Provider;
                    ResourcePoolSnapshot pool = inputs.Snapshot.ResourcePools.FirstOrDefault(value =>
                        string.Equals(value.PoolKey, provider.ResourcePoolKey, StringComparison.Ordinal));
                    CastingCapacityEstimate estimate = onePass.Capacity == null ? null
                        : onePass.Capacity.AdditionalCastings(provider);
                    bool pinnable = TwinCount(inputs, provider.Key) == 1;
                    CastingCapacityEstimate unreserved = null;
                    if (estimate != null && estimate.Kind == CastingCapacityKind.Finite && !estimate.CanFundAnother)
                    {
                        if (withoutPlan == null)
                            withoutPlan = new CastingCapacity(new CastingBudgetLedger(inputs.Snapshot,
                                inputs.Enhancements ?? new CastEnhancementSnapshot[0]));
                        unreserved = withoutPlan.AdditionalCastings(provider);
                    }
                    bool selectedRow = string.Equals(chosenCaster, unit.UnitId, StringComparison.Ordinal) &&
                        Draft.Ability != null &&
                        string.Equals(Draft.Ability.Canonical, provider.Key.Ability.Canonical,
                            StringComparison.Ordinal) &&
                        string.Equals(NullIfEmpty(Draft.SpellbookGuid), NullIfEmpty(provider.Key.SpellbookGuid),
                            StringComparison.Ordinal);
                    rows.Add(new CastingGraphSourceRow(provider.Key.Canonical, unit.UnitId,
                        SourceRowLabel(provider, pool), WorkspaceProviderLabels.Describe(null,
                            provider.SourceBookName, provider.SpellLevel, pool == null ? (ResourcePoolKind?)null
                                : pool.Kind, PoolLabel(provider.ResourcePoolKey), provider.EffectiveCasterLevel,
                            provider.Key.Ability.MetamagicMask),
                        provider.ResourcePoolKey, SourcePoolLabel(provider, pool),
                        pool == null ? (ResourcePoolKind?)null : pool.Kind, estimate,
                        CastingGraphText.Capacity(estimate, pool == null ? (ResourcePoolKind?)null : pool.Kind,
                            provider.UnitsPerCast),
                        pinnable, CastingGraphText.BlockedReason(estimate, pinnable, unreserved,
                            pool == null ? (ResourcePoolKind?)null : pool.Kind), selectedRow,
                        IsGroupSource(inputs, source) == true,
                        provider.Description, provider.DurationText));
                }
                string displayName = string.IsNullOrWhiteSpace(unit.DisplayName) ? unit.UnitId : unit.DisplayName;
                allRows.AddRange(rows.Select(row => new KeyValuePair<string, CastingGraphSourceRow>(displayName, row)));
                string note = chips.Any(value => value.NeedsItemSourceChoice &&
                        string.Equals(value.CasterUnitId, unit.UnitId, StringComparison.Ordinal))
                    ? PlannerText.Get("authoring.itemRepair")
                    : !capable.Contains(unit.UnitId) ? PlannerText.Get("authoring.cannotCast")
                    : rows.Count > 1 && !rows.Any(value => value.Selected) ? PlannerText.Get("authoring.chooseSource")
                    : rows.Count != 0 && rows.All(value => !value.Usable) ? PlannerText.Get("authoring.depleted")
                    : string.Empty;
                nodes.Add(new CastingGraphCasterNode(unit.UnitId, unit.DisplayName,
                    string.Equals(chosenCaster, unit.UnitId, StringComparison.Ordinal), rows, note, false));
            }
            // A pool is shared by every row that draws on it: the same
            // caster's other sources by label, another caster's with the
            // caster's name. Each row's count is what is left for it alone.
            // At-will sources (no pool key) share nothing.
            foreach (KeyValuePair<string, CastingGraphSourceRow> entry in allRows)
            {
                CastingGraphSourceRow row = entry.Value;
                if (string.IsNullOrEmpty(row.PoolKey)) continue;
                row._sharedPoolWith.AddRange(allRows.Where(other => !ReferenceEquals(other.Value, row) &&
                        string.Equals(other.Value.PoolKey, row.PoolKey, StringComparison.Ordinal))
                    .Select(other => string.Equals(other.Value.CasterUnitId, row.CasterUnitId, StringComparison.Ordinal)
                        ? other.Value.Label : other.Key + ": " + other.Value.Label));
            }
            return nodes;
        }

        private List<CastingGraphTargetNode> BuildGraphTargets(CastingWorkspaceInputs inputs,
            ProviderPlanningOption option, bool? group, string draftRefusal,
            ExplicitCastingPlan plan, List<CastingGraphCasting> chips)
        {
            var targets = new List<CastingGraphTargetNode>();
            foreach (UnitSnapshot unit in inputs.Snapshot.Units)
            {
                List<CastingGraphCasting> touching = chips.Where(value =>
                    string.Equals(value.TargetUnitId, unit.UnitId, StringComparison.Ordinal) ||
                    (value.IsGroup && value.Beneficiaries.Contains(unit.UnitId))).ToList();
                WorkspaceRecipientCoverage coverage = touching.Any(value =>
                        value.Readiness == ResolvedCastingReadiness.Ready)
                    ? WorkspaceRecipientCoverage.CoveredReady
                    : touching.Count != 0 ? WorkspaceRecipientCoverage.CoveredNotReady
                    : WorkspaceRecipientCoverage.None;
                GraphRecipientDecision decision = DecideGraphRecipient(unit.UnitId, inputs,
                    option, group, draftRefusal, plan);
                CastingGraphTargetLegality legality = decision.Action ==
                        CastingGraphRecipientAction.Refuse
                    ? (decision.Unknown ? CastingGraphTargetLegality.Unknown
                        : CastingGraphTargetLegality.Illegal)
                    : decision.Action == CastingGraphRecipientAction.Disambiguate
                        ? CastingGraphTargetLegality.Unknown : CastingGraphTargetLegality.Legal;
                string reason = decision.Action == CastingGraphRecipientAction.Refuse
                    ? decision.Reason : string.Empty;
                string castingLabel = string.Join(", ", decision.CastingIds.Select(castingId =>
                {
                    CastingGraphCasting chip = chips.FirstOrDefault(value => string.Equals(
                        value.CastingId, castingId, StringComparison.Ordinal));
                    return chip == null ? castingId : chip.OrderLabel;
                }).ToArray());
                string hint = CastingGraphText.RecipientHint(decision.Action,
                    decision.Group, castingLabel, decision.Reason);
                targets.Add(new CastingGraphTargetNode(unit.UnitId, unit.DisplayName, legality, reason,
                    touching.Select(value => value.CastingId), coverage, hint, decision.Action));
            }
            return targets;
        }

        private CastingGraphInspector BuildGraphInspector(CastingWorkspaceInputs inputs,
            ExplicitCastingPlan plan, ExplicitCastingPlan onePass, List<CastingGraphCasting> chips,
            Func<string, string> nameOf)
        {
            PlannedCasting focused = FocusedCasting();
            if (focused == null) return null;
            ResolvedCasting resolved = plan.CastingById(focused.CastingId);
            CastingGraphCasting chip = chips.FirstOrDefault(value => string.Equals(value.CastingId,
                focused.CastingId, StringComparison.Ordinal));
            ProviderPlanningOption option = focused.CasterUnitId == null ? null
                : FindRecordOption(inputs, focused);
            CurrentPartyPlanView party = PartyView(inputs);
            List<PlannedCasting> siblings = party.Castings.Where(value => string.Equals(
                value.RoutineId, focused.RoutineId, StringComparison.Ordinal)).ToList();
            int routineCount = siblings.Count;
            string casterName = focused.CasterUnitId == null ? PlannerText.Get("authoring.missingCaster") : nameOf(focused.CasterUnitId);
            string targetLabel;
            switch (focused.TargetMode)
            {
                case CastingTargetMode.CasterCenteredOrigin:
                    targetLabel = PlannerText.Get("authoring.centreCaster", casterName);
                    break;
                case CastingTargetMode.AnchoredOrigin:
                    targetLabel = PlannerText.Get("authoring.centreAnchor", nameOf(focused.Origin.AnchorUnitId));
                    break;
                default:
                    targetLabel = nameOf(focused.DirectTargetUnitId);
                    break;
            }
            ResourcePoolSnapshot pool = option == null ? null : inputs.Snapshot.ResourcePools
                .FirstOrDefault(value => string.Equals(value.PoolKey, option.Provider.ResourcePoolKey,
                    StringComparison.Ordinal));
            string sourceLabel = option == null ? PlannerText.Get("authoring.unresolved")
                : SourceRowLabel(option.Provider, pool) + " · " + SourcePoolLabel(option.Provider, pool);
            bool review = focused.Provenance != null && focused.Provenance.UnresolvedReviewItems.Count != 0;
            IEnumerable<string> reasons = resolved == null ? new string[0] : resolved.ReadinessReasons
                .Where(code => !review || !code.StartsWith("import-review-unresolved", StringComparison.Ordinal))
                .Select(WorkspaceReasonText.Describe).Distinct(StringComparer.Ordinal);
            IEnumerable<string> reviewItems = !review ? new string[0] : focused.Provenance
                .UnresolvedReviewItems.Select(item => WorkspaceReasonText.DescribeReviewItem(item, nameOf));
            var costLines = new List<string>();
            CastingCapacity capacity = onePass.Capacity;
            if (resolved != null && resolved.Cost.Count != 0)
                foreach (CastingCostLine line in resolved.Cost)
                    costLines.Add(CostLabel(line) + LeftAfterPlan(capacity, line.Category, line.PoolKey,
                        line.Unlimited));
            else if (resolved != null)
                foreach (string shape in resolved.CostShape)
                {
                    int first = shape.IndexOf(':');
                    int last = shape.LastIndexOf(':');
                    if (first < 0 || last <= first) continue;
                    CastingCostCategory category;
                    if (!Enum.TryParse(shape.Substring(0, first), out category)) continue;
                    string key = shape.Substring(first + 1, last - first - 1);
                    int units;
                    int.TryParse(shape.Substring(last + 1), out units);
                    // An at-will source's pool has no count to show.
                    bool unlimited = category == CastingCostCategory.NativePool && capacity != null &&
                        capacity.NativeKind(key) == ResourcePoolKind.Unlimited;
                    costLines.Add(PlannerText.Get("authoring.wouldSpend", CostLabel(new CastingCostLine(category, key, Math.Max(units, 1), null, null)), LeftAfterPlan(capacity, category, key, unlimited)));
                }
            var enhancements = new List<CastingGraphEnhancementOption>();
            if (inputs.Enhancements != null && focused.CasterUnitId != null)
            {
                List<CastEnhancementSnapshot> chosenSnapshots = focused.Enhancements
                    .Select(selection => inputs.Enhancements.FirstOrDefault(value =>
                        string.Equals(value.EnhancementId, selection.EnhancementId, StringComparison.Ordinal) &&
                        string.Equals(value.CasterUnitId, focused.CasterUnitId, StringComparison.Ordinal)))
                    .Where(value => value != null).ToList();
                foreach (CastEnhancementSnapshot enhancement in inputs.Enhancements.Where(value =>
                    value != null && string.Equals(value.CasterUnitId, focused.CasterUnitId,
                        StringComparison.Ordinal)))
                {
                    AuthoredEnhancementSelection selection = focused.Enhancements.FirstOrDefault(value =>
                        string.Equals(value.EnhancementId, enhancement.EnhancementId, StringComparison.Ordinal));
                    bool chosen = selection != null;
                    if (!chosen)
                    {
                        if (!OffersEnhancement(enhancement, EffectiveRecordAbility(focused, inputs), focused.SpellbookGuid, inputs))
                            continue;
                        // Applicable but (for rods) a meaningless choice for
                        // this buff: not offered, with the reason recorded
                        // on the option so it is never a mystery (§8).
                        if (!Domain.Planning.CastEnhancementRelevance.IsRelevantOffer(enhancement,
                                option == null ? null : option.Provider))
                            continue;
                    }
                    int? remaining = capacity == null ? null : capacity.EnhancementRemaining(enhancement.UsagePoolId);
                    int? available = capacity == null ? null : capacity.EnhancementAvailableNow(enhancement.UsagePoolId);
                    string unavailable = string.Empty;
                    if (!chosen)
                    {
                        if (enhancement.AffectsTargeting)
                            unavailable = PlannerText.Get("authoring.changesTarget");
                        else if (option != null)
                            unavailable = CastingGraphText.Applicability(enhancement.ApplicabilityFailure(option.Provider));
                        if (unavailable.Length == 0 && !CastEnhancementSnapshot.AreCompatible(
                                chosenSnapshots.Concat(new[] { enhancement })))
                            unavailable = PlannerText.Get("authoring.cannotCombine", string.Join(", ", chosenSnapshots.Select(EnhancementTitle).ToArray()));
                        if (unavailable.Length == 0 && enhancement.RemainingUses == 0)
                            unavailable = PlannerText.Get("authoring.noUses");
                        if (unavailable.Length == 0 && remaining != null &&
                            remaining.Value < enhancement.UsageUnitsPerCast)
                            unavailable = PlannerText.Get("authoring.insufficientUses", remaining.Value, enhancement.UsageUnitsPerCast);
                    }
                    string poolName = enhancement.UsagePoolDisplayName;
                    enhancements.Add(new CastingGraphEnhancementOption(enhancement.EnhancementId,
                        EnhancementTitle(enhancement), CastingGraphText.Mechanism(enhancement),
                        enhancement.DisplayName, chosen, selection == null || selection.Required, unavailable,
                        (enhancement.UsageUnitsPerCast != 1 ? PlannerText.Get("authoring.use.many", enhancement.UsageUnitsPerCast, poolName)
                    : PlannerText.Get("authoring.use.one", enhancement.UsageUnitsPerCast, poolName)), poolName, remaining, available,
                        remaining == null ? PlannerText.Get("authoring.usesUnknown", poolName)
                            : (available != null ? PlannerText.Get("authoring.left.known", poolName, remaining.Value, available.Value)
                    : PlannerText.Get("authoring.left.unknown", poolName, remaining.Value)),
                        CastingGraphText.ExpectedEffect(enhancement)));
                }
            }
            IEnumerable<WorkspaceProviderChoice> providers = ProviderChoices(inputs, focused.SourceId, null,
                focused.CasterUnitId, focused.Ability, focused.SpellbookGuid);
            // E16/E17: the focused casting's own modifier controls, judged
            // against its UNMODIFIED option (the retarget block below
            // reassigns option with its selected modifiers applied).
            List<CastingGraphModifierOption> modifierOptions = BuildModifierOptions(
                inputs, focused, option, focused.TargetingModifiers);
            var retargets = new List<CastingGraphTargetNode>();
            if (option != null)
            {
                // §4: retarget eligibility sees the focused casting's own
                // selected modifiers, mirroring the compiler — with the
                // COMPLETE focused intent (review F2).
                string retargetModifierRefusal;
                ProviderPlanningOption retargetOption = ApplyGraphTargetingModifiers(
                    focused.TargetingModifiers, inputs, focused, option,
                    out retargetModifierRefusal);
                if (retargetOption != null) option = retargetOption;
                bool group = focused.TargetMode != CastingTargetMode.DirectTarget;
                foreach (UnitSnapshot unit in inputs.Snapshot.Units)
                {
                    bool legal = group ? option.LegalAnchorIds.Contains(unit.UnitId)
                        : option.ReachableTargetIds.Contains(unit.UnitId) && InvalidTargetReason(unit) == null;
                    if (!legal) continue;
                    retargets.Add(new CastingGraphTargetNode(unit.UnitId, unit.DisplayName,
                        CastingGraphTargetLegality.Legal, string.Empty, new string[0],
                        WorkspaceRecipientCoverage.None, string.Empty));
                }
            }
            string coverageText = string.Empty;
            if (focused.TargetMode != CastingTargetMode.DirectTarget && resolved != null)
                // WP3: read-only information; whoever the area reaches when
                // it is cast is affected and nobody is required.
                coverageText = PlannerText.Get("authoring.reach", resolved.PredictedBeneficiaryUnitIds.Count, string.Join(", ", resolved.PredictedBeneficiaryUnitIds.Select(nameOf).ToArray()));
            CastingOutcomeEntry lastRun = LastRunReport == null ? null : LastRunReport.Entries
                .FirstOrDefault(entry => string.Equals(entry.CastingId, focused.CastingId, StringComparison.Ordinal));
            ProviderPlanningOption inspectOption = option;
            string inspectDescription = inspectOption == null ? string.Empty
                : inspectOption.Provider.Description;
            string inspectDuration = inspectOption == null ? string.Empty
                : inspectOption.Provider.DurationText;
            CastingGraphInspector inspector = new CastingGraphInspector(focused, chip,
                PlannerText.Get("authoring.castingOrdinal", focused.Order + 1, RoutineDisplayName(focused.RoutineId)),
                casterName + " → " + targetLabel, casterName, sourceLabel, targetLabel,
                RoutineDisplayName(focused.RoutineId), routineCount, reasons, reviewItems, costLines,
                enhancements, providers, retargets, coverageText,
                inspectDescription, inspectDuration,
                resolved == null ? null : CastingRunPresentation.DescribeLimitation(
                    ExplicitCastingStepConverter.StandardExecutionLimitation(resolved,
                        TargetingModifierEnhancementMap(inputs))),
                resolved == null ? new string[0] : resolved.ExistingEffectNotes.Select(note =>
                    CastingRunPresentation.DescribeExistingEffectNote(note, nameOf)),
                CastingRunPresentation.DescribeEntry(lastRun));
            inspector.Modifiers = modifierOptions;
            inspector.VisiblePosition = siblings.FindIndex(value => string.Equals(value.CastingId,
                focused.CastingId, StringComparison.Ordinal));
            inspector.RoutineHiddenCount = party.HiddenIn(focused.RoutineId);
            inspector.ItemSourceNote = ItemSourceNote(focused, option, chip, casterName);
            return inspector;
        }

        // The selection contract in the player's words; never a physical
        // identity claim, because the game cannot provide one.
        private static string ItemSourceNote(PlannedCasting focused, ProviderPlanningOption option,
            CastingGraphCasting chip, string casterName)
        {
            if (chip != null && chip.NeedsItemSourceChoice)
                return PlannerText.Get("authoring.repairItem");
            if (option == null || option.Provider.Key.Ability.SourceKind != SourceKind.Item) return string.Empty;
            // The saved rule, not the live key: a slot rule is still in force
            // when discovery publishes a sole remaining copy under the plain rule.
            ItemSourceSelection selection = ItemSourceSelector.Parse(focused.Ability.SpecialSourceId);
            string item = option.Provider.SourceDisplayName;
            if (selection.Kind == ItemSelectionKind.EquippedSlot)
                return PlannerText.Get("authoring.itemSlot", item, casterName, ItemSourceSelector.SlotLabel(selection.SlotId, (slot, index) => PlannerText.Get("slot." + slot, index)));
            return selection.Kind == ItemSelectionKind.EquippedType
                ? PlannerText.Get("authoring.itemType", item, casterName) : string.Empty;
        }

        private static string LeftAfterPlan(CastingCapacity capacity, CastingCostCategory category,
            string poolKey, bool unlimited)
        {
            if (capacity == null || unlimited) return string.Empty;
            int? remaining;
            int? available;
            switch (category)
            {
                case CastingCostCategory.NativePool:
                    remaining = capacity.NativeRemaining(poolKey);
                    available = capacity.NativeAvailableNow(poolKey);
                    break;
                case CastingCostCategory.EnhancementPool:
                    remaining = capacity.EnhancementRemaining(poolKey);
                    available = capacity.EnhancementAvailableNow(poolKey);
                    break;
                default:
                    return string.Empty;
            }
            if (remaining == null) return PlannerText.Get("authoring.afterUnknown");
            return (available != null ? PlannerText.Get("authoring.after.known", remaining.Value, available.Value)
                    : PlannerText.Get("authoring.after.unknown", remaining.Value));
        }

        // v1.2 (S7) / E16: arm or disarm a targeting modifier (Share
        // Transmutation) on the NEXT casting - the control between the
        // exact source and the target click. Enabling validates through
        // the SAME pure resolver the compiler and the Add path use, so a
        // refusal here is the honest reason the cast would give. This
        // mutates the DRAFT only (the next casting's defaults): it is not
        // a document edit and persists exactly when the added casting
        // persists.
        public AuthoringEditResult ToggleDraftTargetingModifier(string modifierId,
            CastingWorkspaceInputs inputs = null)
        {
            if (inputs != null) _lastInputs = inputs;
            if (string.IsNullOrWhiteSpace(modifierId))
                return AuthoringEditResult.Refuse("targeting-modifier-unavailable:");
            if (_lastInputs == null)
                return AuthoringEditResult.Refuse("draft-ability-unresolved:no-discovery-inputs");
            TargetingModifierSelection existing = Draft.TargetingModifiers.FirstOrDefault(
                value => string.Equals(value.ModifierId, modifierId, StringComparison.Ordinal));
            if (existing != null)
            {
                // Disarming is always allowed: the next casting simply
                // returns to the unmodified spell.
                Draft.TargetingModifiers.Remove(existing);
                return AuthoringEditResult.Accept(
                    "draft-targeting-modifier-off:" + modifierId, new string[0]);
            }
            string draftRefusal;
            ProviderPlanningOption option = ResolveDraftOption(out draftRefusal);
            if (option == null) return AuthoringEditResult.Refuse(draftRefusal);
            ICastingTargetingModifier resolved = RegisteredModifier(_lastInputs, modifierId);
            if (resolved == null)
                return AuthoringEditResult.Refuse("targeting-modifier-unavailable:" + modifierId);
            PlannedCasting prospective = ProspectiveDraftCasting(option);
            string modifierRefusal;
            if (ApplyGraphTargetingModifiers(
                    new[] { new TargetingModifierSelection(modifierId, true, null) },
                    _lastInputs, prospective, option, out modifierRefusal) == null)
                return AuthoringEditResult.Refuse(modifierRefusal);
            Draft.TargetingModifiers.Add(
                new TargetingModifierSelection(modifierId, true, null));
            return AuthoringEditResult.Accept(
                "draft-targeting-modifier-on:" + modifierId, new string[0]);
        }

        // The focused casting's own Share control (E16/E17): on/off through
        // the normal authoring boundary, so the change announces, autosaves
        // and is undoable exactly like every deliberate edit. Disabling
        // keeps a now-illegal ally target as blocked, repairable intent.
        public AuthoringEditResult ToggleFocusedTargetingModifier(string modifierId,
            CastingWorkspaceInputs inputs = null)
        {
            if (inputs != null) _lastInputs = inputs;
            PlannedCasting focused = FocusedCasting();
            if (focused == null) return AuthoringEditResult.Refuse("no-editing-focus");
            if (string.IsNullOrWhiteSpace(modifierId))
                return AuthoringEditResult.Refuse("targeting-modifier-unavailable:");
            if (_lastInputs == null)
                return AuthoringEditResult.Refuse("draft-ability-unresolved:no-discovery-inputs");
            bool selected = focused.TargetingModifiers.Any(value =>
                string.Equals(value.ModifierId, modifierId, StringComparison.Ordinal));
            List<TargetingModifierSelection> next = selected
                ? focused.TargetingModifiers.Where(value => !string.Equals(value.ModifierId,
                        modifierId, StringComparison.Ordinal)).ToList()
                : focused.TargetingModifiers.Concat(
                        new[] { new TargetingModifierSelection(modifierId, true, null) })
                    .ToList();
            if (!selected)
            {
                ICastingTargetingModifier resolved = RegisteredModifier(_lastInputs, modifierId);
                if (resolved == null)
                    return AuthoringEditResult.Refuse(
                        "targeting-modifier-unavailable:" + modifierId);
                ProviderPlanningOption option = FindRecordOption(_lastInputs, focused);
                if (option == null)
                    return AuthoringEditResult.Refuse(
                        "source-unresolved:targeting-modifier:" + modifierId);
                string modifierRefusal;
                if (ApplyGraphTargetingModifiers(next, _lastInputs, focused, option,
                        out modifierRefusal) == null)
                    return AuthoringEditResult.Refuse(modifierRefusal);
            }
            return UpdateFocusedCasting(new PlannedCasting(focused.CastingId,
                focused.RoutineId, focused.Order, focused.SourceId, focused.Ability,
                focused.CasterUnitId, focused.SpellbookGuid, focused.TargetMode,
                focused.DirectTargetUnitId, focused.Origin, focused.RequiredCoverageUnitIds,
                next, focused.Enhancements, focused.ExistingEffectPolicy,
                focused.IgnoredPresenceMarkers, focused.State, focused.Provenance));
        }

        // The exact option the next casting would use (the same resolution
        // AddGraphCasting performs, shared with the modifier controls).
        private ProviderPlanningOption ResolveDraftOption(out string refusal)
        {
            refusal = null;
            string source = SelectedSourceId;
            if (string.IsNullOrEmpty(source)) { refusal = "no-buff-selected"; return null; }
            string caster = Draft.CasterUnitId ?? SelectedCasterUnitId;
            if (string.IsNullOrEmpty(caster))
            { refusal = "draft-ability-unresolved:no-caster-selected"; return null; }
            List<ProviderPlanningOption> sources = SourceOptionsFor(_lastInputs, source, caster);
            if (sources.Count == 0)
            { refusal = "draft-ability-unresolved:no-provider-for-source-and-caster"; return null; }
            ProviderPlanningOption option = Draft.Ability == null ? null : sources.FirstOrDefault(
                value => string.Equals(value.Provider.Key.Ability.Canonical,
                        Draft.Ability.Canonical, StringComparison.Ordinal) &&
                    string.Equals(NullIfEmpty(value.Provider.Key.SpellbookGuid),
                        NullIfEmpty(Draft.SpellbookGuid), StringComparison.Ordinal));
            if (option == null)
            {
                refusal = sources.Count > 1
                    ? "draft-ability-unresolved:exact-source-ambiguous:" + sources.Count
                    : "draft-ability-unresolved:no-provider-for-source-and-caster";
                return null;
            }
            if (TwinCount(_lastInputs, option.Provider.Key) > 1)
            { refusal = "provider-not-pinnable:" + option.Provider.Key.Canonical; return null; }
            return option;
        }

        // The draft's own intent as a shape-valid prospective record (the
        // target is the lane's decision, so the caster stands in; the
        // modifiers judge caster and source only).
        private PlannedCasting ProspectiveDraftCasting(ProviderPlanningOption option)
        {
            string caster = Draft.CasterUnitId ?? SelectedCasterUnitId;
            return new PlannedCasting("draft-prospective", SelectedRoutineId, 0,
                SelectedSourceId, option.Provider.Key.Ability, caster,
                NullIfEmpty(option.Provider.Key.SpellbookGuid),
                CastingTargetMode.DirectTarget, caster, null, null,
                Draft.TargetingModifiers.ToList(), Draft.Enhancements.ToList(),
                Draft.ExistingEffectPolicy, null, CastingAuthoringState.Ready, null);
        }

        private static ICastingTargetingModifier RegisteredModifier(
            CastingWorkspaceInputs inputs, string modifierId)
        {
            if (inputs == null || inputs.TargetingModifiers == null) return null;
            return inputs.TargetingModifiers.FirstOrDefault(value => value != null &&
                string.Equals(value.ModifierId, modifierId, StringComparison.Ordinal));
        }

        // The modifier control rows for a resolved option and intent: each
        // REGISTERED modifier with the honest availability the pure resolver
        // reports for this exact caster and source, and the presentation
        // facts of the matching verified enhancement snapshot.
        internal static List<CastingGraphModifierOption> BuildModifierOptions(
            CastingWorkspaceInputs inputs, PlannedCasting intent,
            ProviderPlanningOption option,
            IReadOnlyList<TargetingModifierSelection> selected)
        {
            var rows = new List<CastingGraphModifierOption>();
            if (inputs == null || inputs.TargetingModifiers == null || option == null ||
                intent == null)
                return rows;
            foreach (ICastingTargetingModifier modifier in inputs.TargetingModifiers
                .Where(value => value != null))
            {
                bool isSelected = (selected ?? new TargetingModifierSelection[0]).Any(value =>
                    value != null && value.Enabled && string.Equals(value.ModifierId,
                        modifier.ModifierId, StringComparison.Ordinal));
                string refusal;
                bool available = ApplyGraphTargetingModifiers(
                    new[] { new TargetingModifierSelection(modifier.ModifierId, true, null) },
                    inputs, intent, option, out refusal) != null;
                // WP3 (0.4.0): a caster and exact source with no such
                // mechanism get no row and no explanation. A selected one
                // that is no longer available stays visible as repair intent.
                if (!isSelected && !available && MechanismAbsent(refusal)) continue;
                string title = modifier.ModifierId;
                string detail = string.Empty;
                string cost = string.Empty;
                CastEnhancementSnapshot snapshot = (inputs.Enhancements ??
                    new CastEnhancementSnapshot[0]).FirstOrDefault(value => value != null &&
                    value.AffectsTargeting &&
                    string.Equals(value.CasterUnitId, option.Provider.Key.CasterUnitId,
                        StringComparison.Ordinal) &&
                    value.EnhancementId.StartsWith(modifier.ModifierId + "|",
                        StringComparison.Ordinal));
                if (snapshot != null)
                {
                    title = snapshot.DisplayName;
                    detail = snapshot.Description;
                    cost = (snapshot.UsageUnitsPerCast != 1 && snapshot.RemainingUses != null ? PlannerText.Get("authoring.modifier.many.balance", snapshot.UsageUnitsPerCast, snapshot.UsagePoolDisplayName, snapshot.RemainingUses.Value)
                    : snapshot.UsageUnitsPerCast != 1 && snapshot.RemainingUses == null ? PlannerText.Get("authoring.modifier.many.unknown", snapshot.UsageUnitsPerCast, snapshot.UsagePoolDisplayName)
                    : snapshot.UsageUnitsPerCast == 1 && snapshot.RemainingUses != null ? PlannerText.Get("authoring.modifier.one.balance", snapshot.UsageUnitsPerCast, snapshot.UsagePoolDisplayName, snapshot.RemainingUses.Value)
                    : PlannerText.Get("authoring.modifier.one.unknown", snapshot.UsageUnitsPerCast, snapshot.UsagePoolDisplayName));
                }
                rows.Add(new CastingGraphModifierOption(modifier.ModifierId, title, detail,
                    cost, isSelected, available, available ? string.Empty : refusal));
            }
            return rows;
        }

        // The modifier does not apply to this caster and exact source at all
        // (as opposed to applying but being blocked right now): the caster
        // lacks the feature, the exact spell is not one it supports, or the
        // spell already reaches others.
        private static bool MechanismAbsent(string refusal)
        {
            string[] parts = (refusal ?? string.Empty).Split(':');
            string inner = parts.Length >= 3 && parts[0] == "targeting-modifier-unavailable"
                ? parts[2] : parts.Length == 2 && parts[0] == "targeting-modifier-unavailable"
                    ? "unregistered" : parts[0];
            return inner == "unregistered" || inner == "share-feature-unavailable" ||
                inner == "share-source-not-supported" || inner == "share-not-needed" ||
                inner == "share-source-unresolved";
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        // Every discovered provider option of one caster that serves the
        // source (its exact sources), in a stable readable order.
        private static List<ProviderPlanningOption> SourceOptionsFor(CastingWorkspaceInputs inputs,
            string sourceId, string casterUnitId)
        {
            if (inputs == null || inputs.ProviderOptions == null || inputs.EffectsBySource == null ||
                string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(casterUnitId) ||
                !inputs.EffectsBySource.ContainsKey(sourceId))
                return new List<ProviderPlanningOption>();
            return inputs.ProviderOptions.Where(option => option != null && option.Provider != null &&
                    string.Equals(option.Provider.Key.CasterUnitId, casterUnitId, StringComparison.Ordinal) &&
                    OptionServesSource(inputs, option, sourceId))
                .OrderBy(option => option.Provider.SourceBookName, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(option => option.Provider.SpellLevel)
                .ThenBy(option => option.Provider.Key.Canonical, StringComparer.Ordinal)
                .ToList();
        }

        // Review addendum §4 / F2: the SAME pure modifier-aware targeting
        // the compiler applies, for the graph's own eligibility decisions
        // (next-casting targets, Add, focused retarget). The modifier
        // receives the COMPLETE intent record — the prospective casting
        // being authored (draft or focused) — exactly as the compiler's
        // ApplyTargetingModifiers passes the real record; there is no
        // second resolver loop with a null casting. Returns null and the
        // refusal reason when a selected modifier cannot apply.
        private static ProviderPlanningOption ApplyGraphTargetingModifiers(
            IReadOnlyList<TargetingModifierSelection> selections,
            CastingWorkspaceInputs inputs, PlannedCasting casting,
            ProviderPlanningOption option, out string refusal)
        {
            refusal = null;
            foreach (TargetingModifierSelection selection in
                (IEnumerable<TargetingModifierSelection>)(selections ??
                    new TargetingModifierSelection[0]))
            {
                if (selection == null || !selection.Enabled) continue;
                IReadOnlyList<ICastingTargetingModifier> registered = inputs == null
                    ? new ICastingTargetingModifier[0]
                    : inputs.TargetingModifiers ?? new ICastingTargetingModifier[0];
                ICastingTargetingModifier resolved = registered.FirstOrDefault(value =>
                    value != null && string.Equals(value.ModifierId, selection.ModifierId,
                        StringComparison.Ordinal));
                if (resolved == null)
                {
                    refusal = "targeting-modifier-unavailable:" + selection.ModifierId;
                    return null;
                }
                CastingModifierResult result = resolved.Apply(casting, option);
                if (!result.IsApplied)
                {
                    refusal = "targeting-modifier-unavailable:" + selection.ModifierId + ":" +
                        result.UnavailableReason;
                    return null;
                }
                option = result.Option;
            }
            return option;
        }

        // True for a group ability, false for a single-target one, null when
        // its targeting is not understood (the compiler's own rule).
        private static bool? IsGroupSource(CastingWorkspaceInputs inputs, string sourceId)
        {
            EffectExpression expression;
            if (inputs == null || inputs.EffectsBySource == null || string.IsNullOrEmpty(sourceId) ||
                !inputs.EffectsBySource.TryGetValue(sourceId, out expression))
                return null;
            CastGroupingKind grouping;
            if (!EffectExpressionTargetAnalysis.TryGetGrouping(expression, out grouping)) return null;
            return grouping == CastGroupingKind.MassConfiguredTargets;
        }

        private PlannedCasting ExistingCastingFor(string sourceId, AbilityKey ability, string casterUnitId,
            string routineId, string unitId, bool group)
        {
            // SourceId is the normalized buff while AbilityKey keeps an
            // exact variant distinct. Legacy duplicates are surfaced by the
            // direct-manipulation layer for explicit disambiguation.
            List<PlannedCasting> same = PartyCastings.Where(casting =>
                string.Equals(casting.SourceId, sourceId, StringComparison.Ordinal) &&
                CompareToSelected(casting, ability, casterUnitId, _lastInputs) != ItemSourceMatch.Different &&
                string.Equals(casting.RoutineId, routineId, StringComparison.Ordinal))
                .OrderBy(casting => casting.Order).ThenBy(casting => casting.CastingId, StringComparer.Ordinal)
                .ToList();
            if (!group)
                return same.FirstOrDefault(casting => casting.TargetMode == CastingTargetMode.DirectTarget &&
                    string.Equals(casting.DirectTargetUnitId, unitId, StringComparison.Ordinal));
            List<PlannedCasting> groups = same.Where(casting =>
                casting.TargetMode != CastingTargetMode.DirectTarget).ToList();
            PlannedCasting centred = groups.FirstOrDefault(casting => string.Equals(
                casting.TargetMode == CastingTargetMode.CasterCenteredOrigin ? casting.CasterUnitId
                    : casting.Origin == null ? null : casting.Origin.AnchorUnitId,
                unitId, StringComparison.Ordinal));
            if (centred != null || groups.Count == 0 || _lastInputs == null) return centred;
            // A unit a group casting of this buff already reaches is shown
            // that casting; clicking a covered member never adds a second
            // group cast.
            ExplicitCastingPlan plan = Compile(_lastInputs, routineId, false);
            return groups.FirstOrDefault(casting =>
            {
                ResolvedCasting resolved = plan.CastingById(casting.CastingId);
                return resolved != null && resolved.PredictedBeneficiaryUnitIds.Contains(unitId);
            });
        }

        private static string InvalidTargetReason(UnitSnapshot unit)
        {
            if (!unit.TargetValidation.Alive) return "target-not-alive";
            if (!unit.TargetValidation.Conscious) return "target-not-conscious";
            if (!unit.TargetValidation.Friendly) return "target-not-friendly";
            if (!unit.TargetValidation.Targetable) return "target-not-targetable";
            return null;
        }

        // The source row's own name: a spellbook by name and level, an
        // ability or item by its resource.
        private static string SourceRowLabel(ProviderSnapshot provider, ResourcePoolSnapshot pool)
        {
            string metamagic = provider.Key.Ability.MetamagicMask != 0 ? PlannerText.Get("authoring.metamagicSuffix") : string.Empty;
            if (!string.IsNullOrWhiteSpace(provider.SourceBookName))
                return PlannerText.Get("authoring.sourceLevel", provider.SourceBookName, provider.SpellLevel, metamagic);
            string resource = pool == null ? PlannerText.Get("authoring.resource") : WorkspacePoolLabels.Describe(pool.Kind, null, null,
                provider.SourceDisplayName);
            // Identical copies are told apart by the slot the rule names.
            ItemSourceSelection selection = ItemSourceSelector.Parse(provider.Key.Ability.SpecialSourceId);
            string copy = provider.Key.Ability.SourceKind == SourceKind.Item &&
                selection.Kind == ItemSelectionKind.EquippedSlot
                    ? " · " + ItemSourceSelector.SlotLabel(selection.SlotId, (slot, index) => PlannerText.Get("slot." + slot, index)) : string.Empty;
            return char.ToUpperInvariant(resource[0]) + resource.Substring(1) + copy + metamagic;
        }

        // The pool that controls a source row's count, without its owner
        // (the row sits under its caster already).
        private static string SourcePoolLabel(ProviderSnapshot provider, ResourcePoolSnapshot pool)
        {
            if (pool == null) return PlannerText.Get("authoring.unknownResource");
            return WorkspacePoolLabels.Describe(pool.Kind,
                pool.Kind == ResourcePoolKind.SpontaneousLevel || pool.Kind == ResourcePoolKind.PreparedSlots
                    ? provider.SpellLevel : (int?)null, null, provider.SourceDisplayName);
        }

        private static string NullIfEmpty(string value)
        {
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private static CastingGraphEditResult GraphRefusal(string reason)
        {
            return new CastingGraphEditResult(AuthoringEditResult.Refuse(reason), null, false);
        }
    }
}
