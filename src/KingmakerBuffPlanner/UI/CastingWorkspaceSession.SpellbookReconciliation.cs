using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.UI
{
    public enum SpellbookReconciliationStatus
    {
        // Nothing was observed that could remove a casting (no membership
        // read, a run in progress, combat, unresolved stored data).
        Skipped,
        // Observed, and no saved casting depends on a removed spell.
        Unchanged,
        // One compound edit removed the dependent castings.
        Applied,
        // The authoring owner refused the edit (nothing changed).
        Refused
    }

    public sealed class SpellbookReconciliationOutcome
    {
        internal SpellbookReconciliationOutcome(SpellbookReconciliationStatus status,
            string reason, SpellbookReconciliationDecision decision,
            IEnumerable<string> removedCastingIds, string notice, bool durable)
        {
            Status = status;
            Reason = reason ?? string.Empty;
            Decision = decision;
            RemovedCastingIds = new ReadOnlyCollection<string>(
                (removedCastingIds ?? new string[0]).ToList());
            Notice = notice ?? string.Empty;
            Durable = durable;
        }

        public SpellbookReconciliationStatus Status { get; private set; }
        public string Reason { get; private set; }
        public SpellbookReconciliationDecision Decision { get; private set; }
        public IReadOnlyList<string> RemovedCastingIds { get; private set; }
        public string Notice { get; private set; }
        // The removal is on disk (false: kept in memory and for recovery,
        // and the run durability barrier refuses).
        public bool Durable { get; private set; }
        public bool Applied { get { return Status == SpellbookReconciliationStatus.Applied; } }

        internal static SpellbookReconciliationOutcome Skip(string reason)
        {
            return new SpellbookReconciliationOutcome(SpellbookReconciliationStatus.Skipped,
                reason, null, null, null, true);
        }
    }

    // 0.4.2 (B): a deliberate spellbook removal retires the saved castings
    // that depend on the removed spell, automatically, at an idle boundary
    // (planner open, and every run attempt before its gate). The decision
    // is the pure SpellbookRemovalReconciliation over native membership
    // facts; the edit is ONE authoring command (one history entry, one
    // autosave, one Undo); the stored plan is archived byte-exact before
    // that save. An Undo restores the castings and they stay until the same
    // book is observed with different contents (a new deliberate edit).
    public sealed partial class CastingWorkspaceSession
    {
        // Casting id -> the observation that removed it this session; a
        // casting back under the same observation was restored by Undo.
        private readonly Dictionary<string, string> _spellbookRemovedBy =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private int _spellbookReconciliationRevision = -1;
        private bool _spellbookArchivePending;

        // The last applied reconciliation's player notice (nonmodal, shown
        // in the planner footer until Undo or the next reconciliation).
        public string SpellbookReconciliationNotice { get; private set; }
        public SpellbookReconciliationOutcome LastSpellbookReconciliation { get; private set; }
        // Where the pre-reconciliation plan was archived, once it was.
        public string SpellbookReconciliationArchivePath { get; private set; }

        public SpellbookReconciliationOutcome ReconcileSpellbookRemovals(
            CastingWorkspaceInputs inputs)
        {
            SpellbookReconciliationOutcome outcome = ReconcileCore(inputs);
            LastSpellbookReconciliation = outcome;
            return outcome;
        }

        private SpellbookReconciliationOutcome ReconcileCore(CastingWorkspaceInputs inputs)
        {
            if (inputs == null || inputs.SpellbookMembership == null)
                return SpellbookReconciliationOutcome.Skip(
                    SpellbookRemovalReconciliation.MembershipUnknown);
            // Never during a run: its plan, decision and projection are
            // immutable once started.
            if (_submissionInFlight || inputs.RunActive)
                return SpellbookReconciliationOutcome.Skip("run-in-progress");
            if (inputs.CombatActive) return SpellbookReconciliationOutcome.Skip("combat");
            if (PersistenceBlocked || LegacyImportBlocked)
                return SpellbookReconciliationOutcome.Skip("stored-plan-unresolved");
            CurrentPartyPlanView party = PartyView(inputs);
            if (!party.Known) return SpellbookReconciliationOutcome.Skip(CurrentPartyPlanView.MembershipUnavailable);
            SpellbookReconciliationDecision decision = SpellbookRemovalReconciliation.Decide(
                _authoring.Document, inputs.SpellbookMembership,
                new ReadOnlyDictionary<string, string>(_spellbookRemovedBy), party);
            if (decision.Removals.Count == 0)
                return new SpellbookReconciliationOutcome(SpellbookReconciliationStatus.Unchanged,
                    string.Empty, decision, null, null, IntentIsDurable);
            List<string> ids = decision.Removals.Select(value => value.CastingId).ToList();
            string notice = ComposeRemovalNotice(decision.Removals, inputs);
            _spellbookArchivePending = true;
            AuthoringEditResult edit = _authoring.RemoveCastings(ids,
                "spellbook-removal:" + string.Join(",", ids.ToArray()));
            if (!edit.Applied)
            {
                _spellbookArchivePending = false;
                return new SpellbookReconciliationOutcome(SpellbookReconciliationStatus.Refused,
                    edit.Reason, decision, null, null, IntentIsDurable);
            }
            _spellbookReconciliationRevision = _authoring.CurrentRevision;
            foreach (SpellbookRemovalCandidate removal in decision.Removals)
                _spellbookRemovedBy[removal.CastingId] = removal.ObservationKey;
            if (EditingFocusCastingId != null && ids.Contains(EditingFocusCastingId))
                EditingFocusCastingId = null;
            bool durable = IntentIsDurable;
            SpellbookReconciliationNotice = durable ? PlannerText.Get("spellbook.removal.durable", notice)
                : PlannerText.Get("spellbook.removal.unsaved", notice, _autosaveStatus ?? PlannerText.Get("spellbook.removal.unknown"));
            return new SpellbookReconciliationOutcome(SpellbookReconciliationStatus.Applied,
                string.Empty, decision, ids, SpellbookReconciliationNotice, durable);
        }

        // "Removed 2 Mind Blank castings: no longer prepared in Felix's and
        // Leinna's spellbooks." - the actual spell, reason and casters.
        private string ComposeRemovalNotice(IEnumerable<SpellbookRemovalCandidate> removals,
            CastingWorkspaceInputs inputs)
        {
            var parts = new List<string>();
            foreach (var group in removals.GroupBy(value => value.Ability.BaseAbilityGuid, StringComparer.Ordinal)
                .OrderBy(value => SpellName(value.Key, inputs), StringComparer.OrdinalIgnoreCase))
            {
                int count = group.Count();
                List<string> casters = group.Select(value => UnitDisplayName(inputs,
                        value.CasterUnitId)).Distinct(StringComparer.Ordinal)
                    .OrderBy(value => value, StringComparer.OrdinalIgnoreCase).ToList();
                List<string> possessive = casters.Select(value => PlannerText.Get("spellbook.removal.owner", value)).ToList();
                string owners = possessive.Count == 1 ? PlannerText.Get("spellbook.removal.singleBook", possessive[0])
                    : PlannerText.Get("spellbook.removal.manyBooks",
                        string.Join(PlannerText.Get("spellbook.removal.ownerSeparator"), possessive.Take(possessive.Count - 1).ToArray()),
                        possessive[possessive.Count - 1]);
                parts.Add(PlannerText.Get(count == 1 ? "spellbook.removal.prepared.one" : "spellbook.removal.prepared.many",
                    count, SpellName(group.Key, inputs), owners));
            }
            return PlannerText.Get("spellbook.removal.sentence", string.Join(PlannerText.Get("spellbook.removal.sentenceSeparator"), parts.ToArray()));
        }

        private static string SpellName(string baseAbilityGuid, CastingWorkspaceInputs inputs)
        {
            string name = inputs == null || inputs.SpellbookMembership == null ? null
                : inputs.SpellbookMembership.NameOf(baseAbilityGuid);
            return name ?? PlannerText.Get("spellbook.removal.unnamed");
        }

        // An Undo of the reconciliation edit restores the castings (planner
        // intent, not the native book); the notice no longer applies.
        private void NoteUndoForSpellbookReconciliation(int revisionBeforeUndo)
        {
            if (revisionBeforeUndo == _spellbookReconciliationRevision)
            {
                SpellbookReconciliationNotice = null;
                _spellbookReconciliationRevision = -1;
            }
        }

        internal const string SpellNoLongerKnown = "spell-no-longer-known";
        internal const string SpellVersionUnavailable = "spell-version-unavailable";

        // The compiler finds no source for a forgotten spell and can only say
        // that the caster cannot cast it, or that the book does not match.
        // Where the caster's own book proves that the spell was forgotten, or
        // that only this metamagic version of it is gone, every surface gives
        // that as the reason.
        private ExplicitCastingPlan WithForgottenSpells(ExplicitCastingPlan plan, CastingWorkspaceInputs inputs,
            CurrentPartyPlanView party)
        {
            var missing = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (PlannedCasting casting in party.Castings)
            {
                string found = SpellbookRemovalReconciliation.MissingFromKnownBook(casting, inputs.SpellbookMembership);
                if (found != null)
                    missing[casting.CastingId] = found == SpellbookRemovalReconciliation.KnownVersionMissing
                        ? SpellVersionUnavailable : SpellNoLongerKnown;
            }
            if (missing.Count == 0) return plan;
            return plan.WithCastings(plan.Castings.Select(value => !missing.ContainsKey(value.CastingId) ? value
                : value.With(value.Order, value.ReadinessReasons.Select(reason =>
                    reason.StartsWith("caster-not-capable", StringComparison.Ordinal) ||
                    reason.StartsWith("spellbook-constraint-unsatisfied", StringComparison.Ordinal)
                        ? missing[value.CastingId] + ":" + value.CasterUnitId : reason)
                    .Distinct(StringComparer.Ordinal).ToList())));
        }

        // The exact stored plan before the reconciliation's save (SaveProfile).
        private void ArchiveBeforeSpellbookReconciliation()
        {
            if (!_spellbookArchivePending) return;
            SpellbookReconciliationArchivePath = _repository.ArchivePrimaryOnce(
                CampaignId, CastingPlanRepository.SpellbookRemovalArchiveLabel);
            _spellbookArchivePending = false;
        }
    }
}
