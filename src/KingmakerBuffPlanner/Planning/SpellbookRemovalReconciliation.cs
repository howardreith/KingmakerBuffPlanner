using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Providers;

namespace KingmakerBuffPlanner.Planning
{
    public enum SpellbookRemovalReason
    {
        NoLongerPrepared
    }

    // One saved casting whose exact spell the caster's own identifiable book
    // positively no longer holds.
    public sealed class SpellbookRemovalCandidate
    {
        internal SpellbookRemovalCandidate(PlannedCasting casting,
            SpellbookRemovalReason reason, string observationKey)
        {
            CastingId = casting.CastingId;
            RoutineId = casting.RoutineId;
            CasterUnitId = casting.CasterUnitId;
            SpellbookGuid = casting.SpellbookGuid;
            Ability = casting.Ability;
            Reason = reason;
            ObservationKey = observationKey;
        }

        public string CastingId { get; private set; }
        public string RoutineId { get; private set; }
        public string CasterUnitId { get; private set; }
        public string SpellbookGuid { get; private set; }
        public AbilityKey Ability { get; private set; }
        public SpellbookRemovalReason Reason { get; private set; }
        // caster|book|member|book-digest: the exact observation that proved
        // the removal (the suppression identity after an Undo).
        public string ObservationKey { get; private set; }
    }

    public sealed class SpellbookReconciliationDecision
    {
        internal SpellbookReconciliationDecision(
            IEnumerable<SpellbookRemovalCandidate> removals,
            IEnumerable<KeyValuePair<string, string>> kept)
        {
            Removals = new ReadOnlyCollection<SpellbookRemovalCandidate>(removals.ToList());
            Kept = new ReadOnlyDictionary<string, string>(kept.ToDictionary(
                pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));
        }

        public IReadOnlyList<SpellbookRemovalCandidate> Removals { get; private set; }
        // Every spellbook casting not removed, with the reason it stays.
        public IReadOnlyDictionary<string, string> Kept { get; private set; }
    }

    // 0.4.2 (B): decides which saved castings a deliberate spellbook removal
    // retires. Pure: the native adapter supplies the membership facts and
    // the session owns the single compound edit. A casting goes only when
    // its caster's identified book was completely and stably read and holds
    // no copy of the casting's exact spell (base ability, the parent of a
    // variant, and metamagic). Spent or exhausted slots, absent or
    // incapacitated casters, unreadable or unproven books, unstable reads
    // and classifier rejections all keep the casting. So does a spontaneous
    // caster who no longer knows the spell: that casting stays in the plan,
    // blocked for exactly that reason, until the player changes or removes it; nothing is matched by
    // name, effect, catalogue presence or spendable providers.
    public static class SpellbookRemovalReconciliation
    {
        public const string NotSpellbookCasting = "not-a-spellbook-casting";
        public const string NoCasterOrBook = "no-caster-or-book";
        public const string MembershipUnknown = "membership-unknown";
        public const string BookNotObserved = "book-not-observed";
        public const string StillMember = "still-held-by-the-book";
        public const string UndoRestored = "undo-restored-same-observation";
        public const string SpellUnresolved = "spell-not-in-this-game";
        public const string KnownSpellForgotten = "known-spell-forgotten";
        public const string KnownVersionMissing = "known-spell-version-missing";
        public const string OutsideCurrentParty = "outside-current-party";

        public static SpellbookReconciliationDecision Decide(
            CastingPlanDocument document,
            PartySpellbookMembership membership,
            IReadOnlyDictionary<string, string> undoRestored,
            CurrentPartyPlanView party = null)
        {
            if (document == null) throw new ArgumentNullException("document");
            var removals = new List<SpellbookRemovalCandidate>();
            var kept = new List<KeyValuePair<string, string>>();
            foreach (PlannedCasting casting in document.Castings)
            {
                // A casting nobody can use now is not judged now, even when
                // its caster's book is readable (the target may be away). It
                // is judged afresh once everyone it needs is back.
                if (party != null && party.Hides(casting.CastingId))
                {
                    kept.Add(new KeyValuePair<string, string>(casting.CastingId, OutsideCurrentParty));
                    continue;
                }
                string reason;
                SpellbookRemovalCandidate candidate = Evaluate(casting, membership,
                    undoRestored, out reason);
                if (candidate != null) removals.Add(candidate);
                else if (reason != null)
                    kept.Add(new KeyValuePair<string, string>(casting.CastingId, reason));
            }
            return new SpellbookReconciliationDecision(removals, kept);
        }

        // What the casting's own spontaneous book, completely read, positively
        // no longer holds: KnownSpellForgotten (no version of the spell) or
        // KnownVersionMissing (the spell, but not with this metamagic). Null
        // when it holds the casting's spell or proves nothing.
        public static string MissingFromKnownBook(PlannedCasting casting, PartySpellbookMembership membership)
        {
            string reason;
            Evaluate(casting, membership, null, out reason);
            return reason == KnownSpellForgotten || reason == KnownVersionMissing ? reason : null;
        }

        private static SpellbookRemovalCandidate Evaluate(PlannedCasting casting,
            PartySpellbookMembership membership,
            IReadOnlyDictionary<string, string> undoRestored, out string reason)
        {
            reason = null;
            if (casting.Ability == null || casting.Ability.SourceKind != SourceKind.Spellbook)
                return null;
            if (string.IsNullOrWhiteSpace(casting.CasterUnitId) ||
                string.IsNullOrWhiteSpace(casting.SpellbookGuid))
            {
                reason = NoCasterOrBook;
                return null;
            }
            if (membership == null)
            {
                reason = MembershipUnknown;
                return null;
            }
            if (!membership.Stable)
            {
                reason = "membership-unstable:" + membership.InstabilityReason;
                return null;
            }
            SpellbookMembershipFact book = membership.Find(casting.CasterUnitId,
                casting.SpellbookGuid);
            if (book == null)
            {
                reason = BookNotObserved;
                return null;
            }
            if (book.Status != SpellbookMembershipStatus.Complete)
            {
                reason = "book-" + book.Status + ":" + book.StatusReason;
                return null;
            }
            string member = SpellbookMembershipFact.MemberKey(casting.Ability.BaseAbilityGuid,
                casting.Ability.MetamagicMask);
            if (book.Copies(member) > 0)
            {
                reason = StillMember;
                return null;
            }
            // A missing mod is not a removal: a spell the running game does
            // not know cannot be in any book.
            if (!membership.SpellResolves(casting.Ability.BaseAbilityGuid))
            {
                reason = SpellUnresolved;
                return null;
            }
            if (book.Kind != SpellbookMembershipKind.Prepared)
            {
                reason = book.HoldsAnyVersion(casting.Ability.BaseAbilityGuid)
                    ? KnownVersionMissing : KnownSpellForgotten;
                return null;
            }
            string observation = casting.CasterUnitId + "|" + casting.SpellbookGuid + "|" +
                member + "|" + book.Digest;
            string restored;
            if (undoRestored != null &&
                undoRestored.TryGetValue(casting.CastingId, out restored) &&
                string.Equals(restored, observation, StringComparison.Ordinal))
            {
                reason = UndoRestored;
                return null;
            }
            return new SpellbookRemovalCandidate(casting,
                SpellbookRemovalReason.NoLongerPrepared, observation);
        }
    }
}
