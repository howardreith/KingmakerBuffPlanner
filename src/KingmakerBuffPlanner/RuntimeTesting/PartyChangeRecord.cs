using System;
using System.Collections.Generic;
using System.Linq;

namespace KingmakerBuffPlanner.RuntimeTesting
{
    // What the open planner showed for one party.
    internal sealed class PartyChangeStage
    {
        public PartyChangeStage(string name) { Name = name; }

        public string Name { get; private set; }
        // Units the planner's own snapshot reads in the party.
        public readonly List<string> Party = new List<string>();
        // Units the drawn graph offers as recipients.
        public readonly List<string> DrawnTargets = new List<string>();
        // The drawn Long page: castings listed, and its hidden count.
        public readonly List<string> DrawnCastings = new List<string>();
        public int? DrawnHidden { get; set; }
        // Castings of Long that a run would be compiled from.
        public readonly List<string> LongPlan = new List<string>();
        // Empty when the stored plan is exactly the one written at the start.
        public string StoredDiff { get; set; }
        // Evidence only: localized text.
        public string LongTooltip { get; set; }
    }

    // live-workspace-party, judged without Unity: one saved plan, a party
    // that shrinks and forms again, and the Clear dialog cancelled while the
    // picture behind it is older than the party.
    //
    // The party change is a STAND-IN (StandIn): the game's own calls for
    // moving a member out of and back into the party, on the loaded
    // disposable save, in memory. It is not the journey to the capital, and a
    // pass does not claim that journey.
    internal sealed class PartyChangeRecord
    {
        internal const string StandIn = "stand-in:Player.DetachPartyMember+AttachPartyMember+InvalidateCharacterLists;" +
            "not-a-capital-visit;never-saved";
        internal const string Stays = "party-stays";
        internal const string CasterAway = "party-caster-away";
        internal const string TargetAway = "party-target-away";
        internal const string BothAway = "party-both-away";

        internal static readonly string[] LongCastings = { Stays, CasterAway, TargetAway };
        internal static readonly string[] AllCastings = { Stays, CasterAway, TargetAway, BothAway };

        public readonly PartyChangeStage Full = new PartyChangeStage("full");
        public readonly PartyChangeStage Away = new PartyChangeStage("away");
        public readonly PartyChangeStage Back = new PartyChangeStage("back");
        public readonly List<string> Detached = new List<string>();
        // Just before each Clear question: units still drawn from the older party.
        public readonly List<string> DrawnBeforeAwayQuestion = new List<string>();
        public readonly List<string> DrawnBeforeBackQuestion = new List<string>();
        public bool AwayQuestionShown;
        public bool AwayQuestionCancelled;
        public bool BackQuestionShown;
        public bool BackQuestionCancelled;
        // The complete plan, opened from the hidden count.
        public readonly List<string> SavedPlanRows = new List<string>();
        public bool SavedPlanClosed;
        public bool WorkspaceClosed;
        public readonly List<string> Notes = new List<string>();
        public readonly List<string> Failures = new List<string>();

        public IList<string> Violations()
        {
            var violations = new List<string>(Failures);
            if (Detached.Count == 0) violations.Add("party:nobody-detached");
            if (Detached.Any(id => !Full.Party.Contains(id))) violations.Add("party:detached-not-in-full-party");
            if (!Same(Away.Party, Full.Party.Where(id => !Detached.Contains(id))) || Away.Party.Count == 0)
                violations.Add("party:away-not-the-remaining-members");
            if (!Same(Back.Party, Full.Party)) violations.Add("party:back-not-the-full-party");

            Judge(violations, Full, LongCastings, 0);
            Judge(violations, Away, new[] { Stays }, 2);
            Judge(violations, Back, LongCastings, 0);

            // Each question must really have been asked over an older picture,
            // or the cancel proves nothing.
            Question(violations, "away", DrawnBeforeAwayQuestion, Full.DrawnTargets, AwayQuestionShown,
                AwayQuestionCancelled);
            Question(violations, "back", DrawnBeforeBackQuestion, Away.DrawnTargets, BackQuestionShown,
                BackQuestionCancelled);

            if (!Same(SavedPlanRows, AllCastings))
                violations.Add("saved-plan:rows:" + string.Join(",", SavedPlanRows.ToArray()));
            if (!SavedPlanClosed) violations.Add("saved-plan:not-closed");
            if (!WorkspaceClosed) violations.Add("workspace-not-closed");
            return violations;
        }

        private static void Judge(ICollection<string> violations, PartyChangeStage stage,
            IEnumerable<string> expected, int hidden)
        {
            string[] castings = expected.ToArray();
            if (!Same(stage.DrawnTargets, stage.Party)) violations.Add(stage.Name + ":drawn-party-is-not-the-party");
            if (!Same(stage.DrawnCastings, castings))
                violations.Add(stage.Name + ":drawn-castings:" + string.Join(",", stage.DrawnCastings.ToArray()));
            if (stage.DrawnHidden != hidden) violations.Add(stage.Name + ":drawn-hidden:" + stage.DrawnHidden);
            if (!Same(stage.LongPlan, castings))
                violations.Add(stage.Name + ":long-plan:" + string.Join(",", stage.LongPlan.ToArray()));
            if (stage.StoredDiff == null || stage.StoredDiff.Length != 0)
                violations.Add(stage.Name + ":stored-plan:" + (stage.StoredDiff ?? "not-read"));
        }

        private static void Question(ICollection<string> violations, string name, IEnumerable<string> drawnBefore,
            IEnumerable<string> older, bool shown, bool cancelled)
        {
            if (!Same(drawnBefore, older)) violations.Add("clear-" + name + ":picture-was-not-the-older-one");
            if (!shown) violations.Add("clear-" + name + ":question-not-shown");
            if (!cancelled) violations.Add("clear-" + name + ":not-cancelled");
        }

        private static bool Same(IEnumerable<string> left, IEnumerable<string> right)
        {
            return left.OrderBy(id => id, StringComparer.Ordinal)
                .SequenceEqual(right.OrderBy(id => id, StringComparer.Ordinal), StringComparer.Ordinal);
        }
    }
}
