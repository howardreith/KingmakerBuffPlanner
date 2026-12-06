using System.Globalization;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.Execution
{
    // The game's cast count for a source ability, read around one cast
    // (batch 3 review A7). An unread count is null, never the game's own
    // unlimited (negative). A finite count that fell is a spend. A free
    // (unlimited) reservation must read unlimited and unchanged on both
    // sides; an unread count there is uncertainty, never success.
    public static class AvailableCountJudgement
    {
        public const string UncertainPrefix = "unlimited-source-count-uncertain:";
        public const string FiniteUncertainPrefix = "finite-source-count-uncertain:";

        // The final source object, after preparation, before native submission.
        // Availability counts are casts, not reservation cost units.
        public static string BeforeSubmission(ResourceReservation reservation, int? available)
        {
            if (reservation == null) return "source-reservation-missing";
            if (reservation.Unlimited)
                return available == -1 ? null : "unlimited-reservation-source-mismatch:" + Format(available);
            return !available.HasValue || available.Value < 0
                ? "finite-reservation-source-count-uncertain:" + Format(available)
                : available.Value == 0 ? "finite-source-exhausted" : null;
        }

        public static bool Spent(int? before, int? after)
        {
            return before.HasValue && after.HasValue && before.Value >= 0 && after.Value >= 0 &&
                after.Value < before.Value;
        }

        // Null when the counts prove a free casting spent nothing.
        public static string FreeViolation(int? before, int? after)
        {
            if (!before.HasValue || !after.HasValue)
                return "available-count-unread:" + Format(before) + ">" + Format(after);
            if (before.Value != -1 || after.Value != before.Value)
                return "available-count-not-unlimited:" + Format(before) + ">" + Format(after);
            return null;
        }

        // A finite (paid) casting must read both counts as finite
        // (re-review): an unread count is uncertainty, never "nothing spent".
        // Whether the spend matched the reservation is judged by the
        // qualification's own observations.
        public static string FiniteViolation(int? before, int? after)
        {
            if (!before.HasValue || !after.HasValue)
                return "available-count-unread:" + Format(before) + ">" + Format(after);
            if (before.Value < 0 || after.Value < 0)
                return "available-count-not-finite:" + Format(before) + ">" + Format(after);
            return null;
        }

        // Proof that one cast used exactly its reservation: a finite cast
        // count read on both sides that fell by exactly one, or an unlimited
        // one read unlimited and unchanged. A run continues past a settled,
        // unconfirmed casting only with this proof (an unexpected extra
        // decrease is not one cast's spend, even when it is a spend).
        // PR #33 review: a cast count hides the points of a multi-point cost
        // (cost 2 from 5 points reads 2 -> 1 whether 2 or 3 points went), so a
        // reservation of more than one unit also needs proof in its own
        // currency: a prepared spell's slots (singlePreparationSpent: exactly
        // one valid preparation consumed, linked slots included), or an
        // ability's raw resource balance read on both sides and fallen by
        // exactly the reserved units. Without either there is no proof.
        // Fourth review: a cast count also cannot see another spell's slot,
        // so any reservation of prepared-slot tokens, one slot included,
        // needs the slot proof; only a slotless one-unit cost rests on the
        // count alone.
        public static bool SingleCastSpend(ResourceReservation reservation, int? before, int? after,
            int? rawBefore = null, int? rawAfter = null, bool? singlePreparationSpent = null)
        {
            if (reservation == null || !before.HasValue || !after.HasValue) return false;
            if (reservation.Unlimited) return FreeViolation(before, after) == null;
            if (before.Value <= 0 || after.Value < 0 || before.Value - after.Value != 1) return false;
            if (reservation.TokenIds.Count != 0) return singlePreparationSpent == true;
            if (reservation.Units == 1) return true;
            return rawBefore.HasValue && rawAfter.HasValue && rawAfter.Value >= 0 &&
                rawBefore.Value - rawAfter.Value == reservation.Units;
        }

        // The violation for a step's reservation, or null (also for none).
        public static string Violation(ResourceReservation reservation, int? before, int? after)
        {
            if (reservation == null) return null;
            return reservation.Unlimited ? FreeViolation(before, after) : FiniteViolation(before, after);
        }

        // The failure prefix for a reservation's count violation.
        public static string PrefixFor(ResourceReservation reservation)
        {
            return reservation != null && reservation.Unlimited ? UncertainPrefix : FiniteUncertainPrefix;
        }

        public static string Format(int? count)
        {
            return count.HasValue ? count.Value.ToString(CultureInfo.InvariantCulture) : "unread";
        }
    }
}
