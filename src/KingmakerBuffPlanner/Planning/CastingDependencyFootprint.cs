using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using KingmakerBuffPlanner.Domain.Effects;

namespace KingmakerBuffPlanner.Planning
{
    // What one executable casting may change (apply or remove) and what its
    // conditions test, as "<unit>\u001f<effect>" pairs over every unit it
    // may reach. A run that continues past a settled, unconfirmed casting
    // withholds a later casting whose changes or tests meet the unconfirmed
    // casting's changes (PR #33 review). Each unit's expression is bound
    // first, as the planner binds it for that recipient (caster facts and
    // the recipient's fixed facts, such as creature type, that no cast
    // changes), so a branch that cannot run on that unit changes nothing
    // there. Every remaining branch counts. A natively selected secondary
    // owner counts on every candidate. Dependency metadata only: never
    // executed and not part of a projection identity.
    public sealed class CastingDependencyFootprint
    {
        private const string UnknownOwner = "*\u001f";

        private CastingDependencyFootprint(IEnumerable<string> changes, IEnumerable<string> reads)
        {
            Changes = new ReadOnlyCollection<string>(changes.Distinct(StringComparer.Ordinal)
                .OrderBy(value => value, StringComparer.Ordinal).ToList());
            Reads = new ReadOnlyCollection<string>(reads.Distinct(StringComparer.Ordinal)
                .OrderBy(value => value, StringComparer.Ordinal).ToList());
        }

        public IReadOnlyList<string> Changes { get; private set; }
        public IReadOnlyList<string> Reads { get; private set; }

        // Null when nothing is known about a unit's expression or an owner
        // stays unresolved: the reach is unknown.
        public static CastingDependencyFootprint Compute(string casterUnitId, IEnumerable<string> units,
            Func<string, EffectExpression> boundForUnit)
        {
            if (units == null || boundForUnit == null) return null;
            var changes = new HashSet<string>(StringComparer.Ordinal);
            var reads = new HashSet<string>(StringComparer.Ordinal);
            int count = 0;
            foreach (string unit in units.Where(value => !string.IsNullOrEmpty(value)).Distinct(StringComparer.Ordinal))
            {
                count++;
                EffectExpression bound = boundForUnit(unit);
                if (bound == null) return null;
                Collect(bound, null, new EffectRecipientScope(bound, casterUnitId, unit), casterUnitId, unit,
                    changes, reads);
            }
            if (count == 0 || changes.Concat(reads).Any(pair => pair.StartsWith(UnknownOwner, StringComparison.Ordinal)))
                return null;
            return new CastingDependencyFootprint(changes, reads);
        }

        private static void Collect(EffectExpression expression, EffectTarget? outer, EffectRecipientScope scope,
            string caster, string recipient, HashSet<string> changes, HashSet<string> reads)
        {
            var leaf = expression as EffectLeafExpression;
            if (leaf != null)
            {
                IEnumerable<string> owners = leaf.SecondarySelection != null
                    ? leaf.SecondarySelection.CandidateUnitIds.Concat(leaf.SecondarySelection.PredictedUnitIds)
                    : new[] { scope.Owner(leaf, EffectRecipientScope.Resolve(leaf.Target, outer)) };
                foreach (string owner in owners) Add(changes, owner, leaf.EffectId);
                return;
            }
            var empty = expression as EmptyEffectExpression;
            if (empty != null)
            {
                if (empty.Removal != null)
                    Add(changes, scope.Owner(EffectRecipientScope.Resolve(empty.Removal.Target, outer)),
                        empty.Removal.EffectId);
                return;
            }
            var sequence = expression as SequenceEffectExpression;
            if (sequence != null)
            {
                foreach (EffectExpression child in sequence.Children)
                    Collect(child, outer, scope, caster, recipient, changes, reads);
                return;
            }
            var conditional = expression as ConditionalEffectExpression;
            if (conditional != null)
            {
                if (conditional.RecipientFactGate != null)
                    foreach (KeyValuePair<string, bool> fact in conditional.RecipientFactGate.Facts)
                        if (!RecipientFactGate.IsRelation(fact.Key))
                            Add(reads, recipient, RecipientFactGate.EffectIdOf(fact.Key));
                if (conditional.CasterFactGate != null)
                    foreach (KeyValuePair<string, bool> fact in conditional.CasterFactGate.Facts)
                    {
                        int level;
                        if (!CasterLevelPredicate.TryParse(fact.Key, out level)) Add(reads, caster, fact.Key);
                    }
                Collect(conditional.WhenTrue, outer, scope, caster, recipient, changes, reads);
                Collect(conditional.WhenFalse, outer, scope, caster, recipient, changes, reads);
                return;
            }
            var targeted = expression as TargetedEffectExpression;
            if (targeted != null)
            {
                Collect(targeted.Child, EffectRecipientScope.Resolve(targeted.Target, outer), scope, caster,
                    recipient, changes, reads);
                return;
            }
            var reference = expression as ReferencedAbilityExpression;
            if (reference != null) Collect(reference.Child, outer, scope, caster, recipient, changes, reads);
        }

        private static void Add(HashSet<string> pairs, string unit, string effect)
        {
            if (string.IsNullOrEmpty(effect)) return;
            pairs.Add(string.IsNullOrEmpty(unit) ? UnknownOwner + effect : unit + "\u001f" + effect);
        }
    }
}
