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
    // One saved casting as the read-only saved-plan view lists it.
    public sealed class WorkspaceSavedCasting
    {
        internal WorkspaceSavedCasting(string castingId, int position, string buff, string caster,
            string target, string absence)
        {
            CastingId = castingId;
            Position = position;
            Buff = buff;
            Caster = caster;
            Target = target;
            Absence = absence;
        }

        public string CastingId { get; private set; }
        // The saved position in its routine, from 1; the same "#13" its line
        // in the graph carries.
        public int Position { get; private set; }
        public string PositionLabel { get { return "#" + Position; } }
        public string Buff { get; private set; }
        public string Caster { get; private set; }
        public string Target { get; private set; }
        public bool Hidden { get { return Absence.Length != 0; } }
        // Why it is hidden now; empty for a casting of the current party.
        public string Absence { get; private set; }
    }

    public sealed class WorkspaceSavedRoutine
    {
        internal WorkspaceSavedRoutine(string routineId, string name, IEnumerable<WorkspaceSavedCasting> castings)
        {
            RoutineId = routineId;
            Name = name;
            Castings = new ReadOnlyCollection<WorkspaceSavedCasting>(castings.ToList());
        }

        public string RoutineId { get; private set; }
        public string Name { get; private set; }
        public IReadOnlyList<WorkspaceSavedCasting> Castings { get; private set; }
        public int HiddenCount { get { return Castings.Count(value => value.Hidden); } }
    }

    // Where the saved-plan list starts when it opens: a routine's heading at
    // the top of the viewport, or as near as the list's end allows.
    internal static class SavedPlanScroll
    {
        // Unity's normalized vertical position: 1 is the top.
        internal static float Position(float headingOffset, float contentHeight, float viewportHeight)
        {
            float travel = contentHeight - viewportHeight;
            if (travel <= 0f) return 1f;
            return 1f - Math.Max(0f, Math.Min(1f, headingOffset / travel));
        }
    }

    // The complete-plan list's own frame evidence: its rows are castings, not
    // the resource pools the ordinary dialog counts.
    internal static class SavedPlanEvidence
    {
        internal const string RowPrefix = "Saved.";

        internal static bool IsRow(string rowName)
        {
            return rowName != null && rowName.StartsWith(RowPrefix, StringComparison.Ordinal);
        }

        // Cells are "row/column=text", only those the player can see.
        internal static string Describe(bool open, int castings, bool rowsOnLayer, bool labelsShown,
            string[] visibleCells)
        {
            if (!open) return "missing:saved-plan";
            if (!labelsShown) return "mismatch:saved-plan-column-labels";
            if (castings == 0) return "confirmed:saved-plan:empty";
            if (!rowsOnLayer) return "mismatch:saved-plan-layer";
            List<string> rows = (visibleCells ?? new string[0]).Select(value => value.Split('/')[0])
                .Where(IsRow).Distinct(StringComparer.Ordinal).ToList();
            return rows.Count == 0 ? "mismatch:no-visible-saved-castings"
                : "confirmed:saved-plan:rows=" + rows.Count + ",visibleCells=" + visibleCells.Length;
        }
    }

    // The session's editing and reading boundary for the current party. Every
    // consumer (graph, forecast, gate, run, resources, clicks, moves) reads
    // the one CurrentPartyPlanView built from the inputs it was given; edits
    // go to the saved document by casting ID.
    public sealed partial class CastingWorkspaceSession
    {
        private CurrentPartyPlanView _partyView;
        private CastingAuthoringService _partyViewAuthoring;
        private CastingWorkspaceInputs _partyViewInputs;
        private int _partyViewRevision;
        // Presentation only: names this session has read for a unit or spell,
        // so a hidden casting can be described after its owner left. Keyed by
        // stable ID; never a guess.
        private readonly Dictionary<string, string> _seenUnitNames =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private PartySpellbookMembership _seenMembership;

        public CurrentPartyPlanView PartyView(CastingWorkspaceInputs inputs)
        {
            if (_partyView != null && ReferenceEquals(_partyViewAuthoring, _authoring) &&
                ReferenceEquals(_partyViewInputs, inputs) && _partyViewRevision == _authoring.CurrentRevision)
                return _partyView;
            if (inputs != null && !ReferenceEquals(_partyViewInputs, inputs))
            {
                foreach (UnitSnapshot unit in inputs.Snapshot.Units)
                    if (unit != null && !string.IsNullOrWhiteSpace(unit.DisplayName))
                        _seenUnitNames[unit.UnitId] = unit.DisplayName;
                if (inputs.SpellbookMembership != null && inputs.SpellbookMembership.Stable)
                    _seenMembership = inputs.SpellbookMembership;
            }
            _partyView = CurrentPartyPlanView.For(_authoring.Document, inputs == null ? null : inputs.Snapshot,
                inputs == null ? null : inputs.SpellbookMembership);
            _partyViewAuthoring = _authoring;
            _partyViewInputs = inputs;
            _partyViewRevision = _authoring.CurrentRevision;
            return _partyView;
        }

        // Saved castings hidden for the inputs in use, in every routine.
        public int HiddenCastingCount { get { return PartyView(_lastInputs).HiddenCount; } }

        // The saved castings that apply now, for the inputs in use.
        private IReadOnlyList<PlannedCasting> PartyCastings
        {
            get { return PartyView(_lastInputs).Castings; }
        }

        // For surfaces that must not run discovery (HUD tooltip, controller
        // menu): counts for exactly these unit IDs, or null when the party
        // could not be read.
        internal CurrentPartyCounts PartyCountsFor(IEnumerable<string> presentUnitIds)
        {
            return CurrentPartyCounts.For(_authoring.Document, presentUnitIds);
        }

        // Read here, so that a reader that fails costs the count alone and
        // not the menu or the tooltip that wanted it.
        internal CurrentPartyCounts PartyCountsFrom(Func<IEnumerable<string>> partyUnitIds)
        {
            IEnumerable<string> here = null;
            try { if (partyUnitIds != null) here = partyUnitIds(); }
            catch (Exception) { }
            return PartyCountsFor(here);
        }

        // A focused casting whose people have left is no longer the subject of
        // any edit; the click that follows must not reach it.
        private void DropHiddenFocus()
        {
            if (EditingFocusCastingId == null || !PartyView(_lastInputs).Hides(EditingFocusCastingId)) return;
            EditingFocusCastingId = null;
            CancelGraphEditIntent();
        }

        // Before a render: anything selected that names someone who left is let
        // go. Choices about characters who are still here stay.
        private void SettleSelectionForParty(CastingWorkspaceInputs inputs)
        {
            _lastInputs = inputs;
            CurrentPartyPlanView party = PartyView(inputs);
            if (!party.Known) return;
            DropHiddenFocus();
            string draftCaster = Draft.CasterUnitId ?? SelectedCasterUnitId;
            if (draftCaster != null && !party.IsPresent(draftCaster) && !ProblemNavigation.Active)
                ConfigureGraphDraftCaster(null);
            if (!string.IsNullOrEmpty(Draft.DirectTargetUnitId) && !party.IsPresent(Draft.DirectTargetUnitId))
                Draft.DirectTargetUnitId = null;
            if (!string.IsNullOrEmpty(_rememberedDirectRecipient) && !party.IsPresent(_rememberedDirectRecipient))
                _rememberedDirectRecipient = string.Empty;
            if (Draft.Origin != null && !Draft.Origin.IsCasterCentered &&
                !party.IsPresent(Draft.Origin.AnchorUnitId))
                Draft.Origin = null;
        }

        // Before the workspace draws its buff list.
        private void SettleBuffSelection(CastingWorkspaceInputs inputs)
        {
            // The buff selected must be one the list offers, whether its last
            // provider left or its last casting was removed. Navigating a
            // refused run keeps showing the casting it names.
            if (!PartyView(inputs).Known || ProblemNavigation.Active || string.IsNullOrEmpty(SelectedSourceId) ||
                SourceIsListed(inputs, SelectedSourceId)) return;
            string first = FirstSourceId(inputs);
            SelectGraphBuff(!string.IsNullOrEmpty(first) && SourceIsListed(inputs, first) ? first : string.Empty, inputs);
        }

        // Whether someone here provides this buff or a casting here needs it
        // (a repair entry): what BuildSourceOptions lists, without building it.
        private bool SourceIsListed(CastingWorkspaceInputs inputs, string sourceId)
        {
            if (inputs.EffectsBySource == null || inputs.ProviderOptions == null) return true;
            return PartyView(inputs).Castings.Any(value =>
                    string.Equals(value.SourceId, sourceId, StringComparison.Ordinal)) ||
                inputs.ProviderOptions.Any(option => option != null && option.Provider != null &&
                    OptionServesSource(inputs, option, sourceId));
        }

        // Castings of the current party whose buff nobody here provides any
        // more: they stay selectable, so they can be repaired or removed.
        private IEnumerable<WorkspaceSourceOption> RepairSourceOptions(CastingWorkspaceInputs inputs,
            ICollection<string> provided, string selectedSource)
        {
            var missing = PartyView(inputs).Castings.Where(value => !provided.Contains(value.SourceId))
                .GroupBy(value => value.SourceId, StringComparer.Ordinal).ToList();
            return missing.Select(group =>
                {
                    AbilityKey ability = group.First().Ability;
                    string name = SavedBuffName(group.First(), inputs);
                    string unavailable = PlannerText.Get("authoring.savedUnavailable");
                    return new WorkspaceSourceOption(group.Key, name ?? unavailable,
                        string.Equals(group.Key, selectedSource, StringComparison.Ordinal),
                        name != null ? unavailable : missing.Count == 1 ? null : "#" + (group.First().Order + 1),
                        ability,
                        ability == null ? null : new[] { ability.SourceKind });
                });
        }

        // The buff's name from this party's discovery, else the game's own
        // name for the saved spell; null when neither knows it.
        private string SavedBuffName(PlannedCasting casting, CastingWorkspaceInputs inputs)
        {
            if (casting.Ability == null) return null;
            if (inputs != null)
                foreach (ProviderPlanningOption option in inputs.ProviderOptions)
                    if (option.Provider != null && !string.IsNullOrWhiteSpace(option.Provider.DisplayName) &&
                        string.Equals(option.Provider.Key.Ability.Canonical, casting.Ability.Canonical,
                            StringComparison.Ordinal))
                        return option.Provider.DisplayName;
            return _seenMembership == null ? null : _seenMembership.NameOf(casting.Ability.BaseAbilityGuid);
        }

        // The complete saved plan by routine, for reading only. It never
        // compiles, focuses, selects or changes anything.
        public IReadOnlyList<WorkspaceSavedRoutine> BuildSavedPlan(CastingWorkspaceInputs inputs)
        {
            CurrentPartyPlanView party = PartyView(inputs);
            return _authoring.Document.Routines.Select(routine => new WorkspaceSavedRoutine(routine.RoutineId,
                RoutineDisplayName(routine.RoutineId), _authoring.Document.Castings.Where(value =>
                        string.Equals(value.RoutineId, routine.RoutineId, StringComparison.Ordinal))
                    .Select(value => new WorkspaceSavedCasting(value.CastingId, value.Order + 1,
                        SavedBuffName(value, inputs) ?? PlannerText.Get("party.buffUnknown"),
                        value.CasterUnitId == null ? PlannerText.Get("authoring.missingCaster")
                            : SavedUnitName(value.CasterUnitId, party),
                        SavedTarget(value, party), AbsenceText(party.AbsenceOf(value.CastingId)))))).ToList();
        }

        private string SavedTarget(PlannedCasting casting, CurrentPartyPlanView party)
        {
            if (casting.TargetMode == CastingTargetMode.DirectTarget)
                return SavedUnitName(casting.DirectTargetUnitId, party);
            string centre = casting.Origin == null || casting.Origin.IsCasterCentered
                ? casting.CasterUnitId : casting.Origin.AnchorUnitId;
            return centre == null ? PlannerText.Get("workspace.card.group")
                : PlannerText.Get("authoring.session.run.centre", SavedUnitName(centre, party));
        }

        private string SavedUnitName(string unitId, CurrentPartyPlanView party)
        {
            string name;
            return unitId != null && _seenUnitNames.TryGetValue(unitId, out name) ? name
                : party.IsPresent(unitId) ? PlannerText.Get("party.nameUnknown")
                : PlannerText.Get("party.away");
        }

        internal static string AbsenceText(CurrentPartyAbsence absence)
        {
            bool caster = (absence & CurrentPartyAbsence.Caster) != 0;
            if ((absence & CurrentPartyAbsence.Target) != 0)
                return PlannerText.Get(caster ? "party.absent.casterTarget" : "party.absent.target");
            if ((absence & CurrentPartyAbsence.Anchor) != 0)
                return PlannerText.Get(caster ? "party.absent.casterCentre" : "party.absent.centre");
            return caster ? PlannerText.Get("party.absent.caster") : string.Empty;
        }
    }
}
