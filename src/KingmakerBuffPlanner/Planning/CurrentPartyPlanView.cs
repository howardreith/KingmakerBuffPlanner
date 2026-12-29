using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Providers;

namespace KingmakerBuffPlanner.Planning
{
    // Which characters a casting needs that are not in the current party.
    [Flags]
    public enum CurrentPartyAbsence
    {
        None = 0,
        Caster = 1,
        Target = 2,
        Anchor = 4
    }

    // The saved plan as it applies to the characters who are here now. A
    // casting that needs someone who is away is hidden: it is not shown,
    // budgeted, checked or cast, and comes back when that character does.
    //
    // Pure and derived. The saved document stays the authority for editing,
    // persistence, Undo and identity; the filtered Document is a temporary
    // copy whose positions are renumbered only because a document must be
    // contiguous, and it is never persisted. Presence is judged by stable unit
    // ID against a valid snapshot and nothing else: spent slots, health, range
    // and capability are the compiler's findings about characters who are
    // here. A snapshot that cannot be trusted hides nothing (Known is false).
    public sealed class CurrentPartyPlanView
    {
        // The refusal of a run whose party could not be read.
        public const string MembershipUnavailable = "party-membership-unavailable";
        // The refusal of a run whose routine holds only hidden castings.
        public const string NothingForParty = "no-castings-for-party";

        private readonly Dictionary<string, CurrentPartyAbsence> _absences =
            new Dictionary<string, CurrentPartyAbsence>(StringComparer.Ordinal);
        private readonly HashSet<string> _present;
        private readonly Dictionary<string, int> _hiddenByRoutine =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private CurrentPartyPlanView(CastingPlanDocument saved, HashSet<string> present)
        {
            ViewsBuilt++;
            Saved = saved;
            _present = present;
            Known = present != null;
            MembershipSignature = SignatureOf(present);
            var included = new List<PlannedCasting>();
            foreach (PlannedCasting casting in saved.Castings)
            {
                CurrentPartyAbsence absence = Known ? AbsenceIn(casting, present) : CurrentPartyAbsence.None;
                if (absence == CurrentPartyAbsence.None)
                {
                    included.Add(casting);
                    continue;
                }
                _absences.Add(casting.CastingId, absence);
                int hidden;
                _hiddenByRoutine.TryGetValue(casting.RoutineId, out hidden);
                _hiddenByRoutine[casting.RoutineId] = hidden + 1;
            }
            Castings = new ReadOnlyCollection<PlannedCasting>(included);
            Document = _absences.Count == 0 ? saved : Renumbered(saved, included);
        }

        public static CurrentPartyPlanView For(CastingPlanDocument saved, PartyProviderSnapshot snapshot,
            PartySpellbookMembership membership = null)
        {
            return ForUnits(saved, MembersOf(snapshot, membership));
        }

        // Whether a snapshot says who is here: the one rule for hiding,
        // casting, and editing from what it shows.
        internal static bool Knows(PartyProviderSnapshot snapshot, PartySpellbookMembership membership)
        {
            return PresentSet(MembersOf(snapshot, membership)) != null;
        }

        private static IEnumerable<string> MembersOf(PartyProviderSnapshot snapshot, PartySpellbookMembership membership)
        {
            bool transitional = membership != null && !membership.Stable &&
                (membership.InstabilityReason == PartySpellbookMembership.PlayerStateUnavailable ||
                 membership.InstabilityReason == PartySpellbookMembership.LoadingInProcess);
            return snapshot == null || transitional ? null
                : snapshot.Units.Where(unit => unit != null).Select(unit => unit.UnitId);
        }

        // For a caller that knows only who is here; null or empty means the
        // party could not be read. A label needs CurrentPartyCounts instead.
        public static CurrentPartyPlanView ForUnits(CastingPlanDocument saved, IEnumerable<string> presentUnitIds)
        {
            if (saved == null) throw new ArgumentNullException("saved");
            return new CurrentPartyPlanView(saved, PresentSet(presentUnitIds));
        }

        // Null: nobody could be read, so who is here is unknown.
        internal static HashSet<string> PresentSet(IEnumerable<string> presentUnitIds)
        {
            HashSet<string> present = presentUnitIds == null ? null : new HashSet<string>(
                presentUnitIds.Where(id => !string.IsNullOrEmpty(id)), StringComparer.Ordinal);
            return present == null || present.Count == 0 ? null : present;
        }

        // The signature MembershipSignature has for exactly these units; empty
        // when the party could not be read.
        internal static string SignatureFor(IEnumerable<string> presentUnitIds)
        {
            return SignatureOf(PresentSet(presentUnitIds));
        }

        internal static string SignatureFor(PartyProviderSnapshot snapshot, PartySpellbookMembership membership)
        {
            return SignatureFor(MembersOf(snapshot, membership));
        }

        // Work a test can count: neither may grow on an idle frame.
        internal static int ViewsBuilt;
        internal static int TemporaryDocumentsBuilt;

        // False: who is here could not be established, so nothing is hidden
        // and nothing may be cast.
        public bool Known { get; private set; }
        // The sorted unit IDs of the party this view was built for.
        public string MembershipSignature { get; private set; }
        public CastingPlanDocument Saved { get; private set; }
        // The castings that apply now, in authored order, renumbered. The
        // saved document itself when nothing is hidden.
        public CastingPlanDocument Document { get; private set; }
        // The same castings exactly as saved, with their saved positions.
        public IReadOnlyList<PlannedCasting> Castings { get; private set; }

        public int HiddenCount { get { return _absences.Count; } }

        public int HiddenIn(string routineId)
        {
            int hidden;
            return routineId != null && _hiddenByRoutine.TryGetValue(routineId, out hidden) ? hidden : 0;
        }

        public int CountIn(string routineId)
        {
            return Castings.Count(value => string.Equals(value.RoutineId, routineId, StringComparison.Ordinal));
        }

        public bool Hides(string castingId)
        {
            return castingId != null && _absences.ContainsKey(castingId);
        }

        public CurrentPartyAbsence AbsenceOf(string castingId)
        {
            CurrentPartyAbsence absence;
            return castingId != null && _absences.TryGetValue(castingId, out absence)
                ? absence : CurrentPartyAbsence.None;
        }

        public bool IsPresent(string unitId)
        {
            return !Known || (unitId != null && _present.Contains(unitId));
        }

        // A plan compiled from Document, with each casting's saved position
        // back in place of its temporary one.
        internal ExplicitCastingPlan WithSavedPositions(ExplicitCastingPlan plan)
        {
            if (plan == null || ReferenceEquals(Document, Saved)) return plan;
            Dictionary<string, int> saved = Castings.ToDictionary(value => value.CastingId, value => value.Order,
                StringComparer.Ordinal);
            return plan.WithCastings(plan.Castings.Select(value =>
                value.With(saved[value.CastingId], value.ReadinessReasons)));
        }

        // Only an assigned character can be absent. A casting with no caster
        // is unfinished work, not someone away.
        internal static CurrentPartyAbsence AbsenceIn(PlannedCasting casting, HashSet<string> present)
        {
            var absence = CurrentPartyAbsence.None;
            if (casting.CasterUnitId != null && !present.Contains(casting.CasterUnitId))
                absence |= CurrentPartyAbsence.Caster;
            if (casting.TargetMode == CastingTargetMode.DirectTarget)
            {
                if (casting.DirectTargetUnitId != null && !present.Contains(casting.DirectTargetUnitId))
                    absence |= CurrentPartyAbsence.Target;
            }
            else if (casting.Origin != null && !casting.Origin.IsCasterCentered &&
                !string.IsNullOrEmpty(casting.Origin.AnchorUnitId) &&
                !present.Contains(casting.Origin.AnchorUnitId))
                absence |= CurrentPartyAbsence.Anchor;
            return absence;
        }

        private static CastingPlanDocument Renumbered(CastingPlanDocument saved, IEnumerable<PlannedCasting> included)
        {
            TemporaryDocumentsBuilt++;
            var next = new Dictionary<string, int>(StringComparer.Ordinal);
            var copies = new List<PlannedCasting>();
            foreach (PlannedCasting casting in included)
            {
                int position;
                next.TryGetValue(casting.RoutineId, out position);
                next[casting.RoutineId] = position + 1;
                copies.Add(PlannedCasting.WithOrder(casting, position));
            }
            return new CastingPlanDocument(saved.CampaignId, saved.Routines, copies,
                saved.ImportNotices, saved.AcknowledgedImportNotices);
        }

        private static string SignatureOf(IEnumerable<string> present)
        {
            return present == null ? string.Empty
                : string.Join("\n", present.OrderBy(id => id, StringComparer.Ordinal).ToArray());
        }
    }

    // How many castings of each routine apply now and how many are hidden, for
    // a label: one pass over the saved plan, by the same rule as the view, with
    // no renumbered copy of it.
    public sealed class CurrentPartyCounts
    {
        private readonly Dictionary<string, int> _here = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _hidden = new Dictionary<string, int>(StringComparer.Ordinal);

        // Counting passes, for the same tests as CurrentPartyPlanView.ViewsBuilt.
        internal static int Passes;

        private CurrentPartyCounts(CastingPlanDocument saved, HashSet<string> present)
        {
            Passes++;
            foreach (PlannedCasting casting in saved.Castings)
            {
                Dictionary<string, int> counts = CurrentPartyPlanView.AbsenceIn(casting, present) ==
                    CurrentPartyAbsence.None ? _here : _hidden;
                counts[casting.RoutineId] = In(counts, casting.RoutineId) + 1;
            }
        }

        // Null when the party could not be read: no count is then true.
        public static CurrentPartyCounts For(CastingPlanDocument saved, IEnumerable<string> presentUnitIds)
        {
            if (saved == null) throw new ArgumentNullException("saved");
            HashSet<string> present = CurrentPartyPlanView.PresentSet(presentUnitIds);
            return present == null ? null : new CurrentPartyCounts(saved, present);
        }

        public int CountIn(string routineId) { return In(_here, routineId); }
        public int HiddenIn(string routineId) { return In(_hidden, routineId); }

        private static int In(Dictionary<string, int> counts, string routineId)
        {
            int count;
            return routineId != null && counts.TryGetValue(routineId, out count) ? count : 0;
        }
    }
}
