using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace KingmakerBuffPlanner.RuntimeTesting
{
    // The open planner for one party. "Graph" is the read model the view was
    // last built from, not the pixels: those are the capture's.
    internal sealed class PartyChangeStage
    {
        public PartyChangeStage(string name) { Name = name; }

        public string Name { get; private set; }
        // Units the planner's own snapshot reads in the party.
        public readonly List<string> Party = new List<string>();
        // Units the graph offers as recipients.
        public readonly List<string> GraphTargets = new List<string>();
        // The Long page: castings listed, and its hidden count.
        public readonly List<string> GraphCastings = new List<string>();
        public int? GraphHidden { get; set; }
        // Castings of Long that a run would be compiled from.
        public readonly List<string> LongPlan = new List<string>();
        // Empty when the stored castings and their order within each routine
        // are those written at the start. Nothing else in the file is compared.
        public string StoredDiff { get; set; }
        // Computed for this record: not the text a player had on screen.
        public string ComputedLongTooltip { get; set; }

        // Whether the graph shows what this stage recorded of it. The targets
        // alone are everybody here, on any page.
        internal bool IsStill(IEnumerable<string> targets, IEnumerable<string> castings, int hidden)
        {
            return GraphTargets.SequenceEqual(targets, StringComparer.Ordinal) &&
                GraphCastings.SequenceEqual(castings, StringComparer.Ordinal) && GraphHidden == hidden;
        }
    }

    // One finished screenshot, taken while nothing else happened.
    internal sealed class PartyChangeCapture
    {
        public PartyChangeCapture(string stage, string sha256, bool nonBlack, string luma)
        {
            Stage = stage;
            Sha256 = sha256;
            NonBlack = nonBlack;
            Luma = luma;
        }

        public static string FileFor(string stage) { return "party-" + stage + ".png"; }

        public string Stage { get; private set; }
        public string Sha256 { get; private set; }
        public bool NonBlack { get; private set; }
        public string Luma { get; private set; }

        internal string Problem
        {
            get
            {
                return Sha256 == null || Sha256.Length != 64 ? "capture:" + Stage + ":no-file"
                    : !NonBlack ? "capture:" + Stage + ":black" : null;
            }
        }
    }

    // live-workspace-party, judged without Unity: one saved plan, a party
    // that shrinks and forms again, and the Clear dialog cancelled while the
    // picture behind it is older than the party.
    //
    // The party change is a STAND-IN (StandIn): the game's own calls for
    // moving a member out of and back into the party, on the loaded
    // disposable save, in memory. What a pass does not show is NotShown.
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
        internal static readonly string[] CaptureStages = { "full", "away", "saved-plan", "back" };

        internal static readonly string[] NotShown =
        {
            "a real capital visit", "a party of one, unless literalSolo is true",
            "the HUD tooltip a player had on screen", "a physical click on a portrait",
            "that the screenshots look right: they are only finished, not black and each unlike the one before",
            "controller navigation and focus", "a successful cast with hidden castings"
        };

        public readonly PartyChangeStage Full = new PartyChangeStage("full");
        public readonly PartyChangeStage Away = new PartyChangeStage("away");
        public readonly PartyChangeStage Back = new PartyChangeStage("back");
        // Members the game moved out, each with its pet.
        public readonly List<string> Detached = new List<string>();
        // Just before each Clear question: units the graph still offered from the older party.
        public readonly List<string> GraphBeforeAwayQuestion = new List<string>();
        public readonly List<string> GraphBeforeBackQuestion = new List<string>();
        public bool AwayQuestionShown;
        public bool AwayQuestionCancelled;
        public bool BackQuestionShown;
        public bool BackQuestionCancelled;
        // The complete plan, opened from the hidden count.
        public readonly List<string> SavedPlanRows = new List<string>();
        public bool SavedPlanClosed;
        public readonly List<PartyChangeCapture> Captures = new List<PartyChangeCapture>();
        // Set by PartyScenarioEnd.
        public bool WorkspaceClosed;
        public bool PartyRestored;
        public readonly List<string> Notes = new List<string>();
        // Why the scenario ended early.
        public readonly List<string> Failures = new List<string>();
        // What went wrong while cleaning up, and what is still not as it was.
        public readonly List<string> CleanupFailures = new List<string>();
        public readonly List<string> Unresolved = new List<string>();

        public bool LiteralSolo { get { return Away.Party.Count == 1; } }

        public IList<string> Violations()
        {
            var violations = new List<string>(Failures);
            violations.AddRange(CleanupFailures.Select(value => "cleanup:" + value));
            violations.AddRange(Unresolved.Select(value => "unresolved:" + value));
            if (!PartyRestored) violations.Add("cleanup:party-not-restored");
            if (!WorkspaceClosed) violations.Add("cleanup:workspace-not-closed");

            foreach (IEnumerable<string> ids in new[] { Full.Party, Away.Party, Back.Party, Detached })
                if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct(StringComparer.Ordinal).Count() != ids.Count())
                    violations.Add("party:blank-or-repeated-member");
            if (Detached.Count == 0) violations.Add("party:nobody-detached");
            if (Away.Party.Count == 0) violations.Add("party:nobody-stayed");
            // Exactly those who left, and nobody else, neither more nor fewer.
            if (!Same(Detached, Full.Party.Except(Away.Party, StringComparer.Ordinal)))
                violations.Add("party:detached-is-not-who-left");
            if (Away.Party.Except(Full.Party, StringComparer.Ordinal).Any()) violations.Add("party:somebody-joined");
            if (!Same(Back.Party, Full.Party)) violations.Add("party:back-not-the-full-party");

            Judge(violations, Full, LongCastings, 0);
            Judge(violations, Away, new[] { Stays }, 2);
            Judge(violations, Back, LongCastings, 0);

            // Each question must really have been asked over an older picture,
            // or the cancel proves nothing.
            Question(violations, "away", GraphBeforeAwayQuestion, Full.GraphTargets, AwayQuestionShown,
                AwayQuestionCancelled);
            Question(violations, "back", GraphBeforeBackQuestion, Away.GraphTargets, BackQuestionShown,
                BackQuestionCancelled);

            if (!Same(SavedPlanRows, AllCastings))
                violations.Add("saved-plan:rows:" + string.Join(",", SavedPlanRows.ToArray()));
            if (!SavedPlanClosed) violations.Add("saved-plan:not-closed");

            if (!Captures.Select(value => value.Stage).SequenceEqual(CaptureStages, StringComparer.Ordinal))
                violations.Add("captures:" + string.Join(",", Captures.Select(value => value.Stage).ToArray()));
            foreach (PartyChangeCapture capture in Captures)
            {
                if (capture.Problem != null) violations.Add(capture.Problem);
            }
            for (int index = 1; index < Captures.Count; index++)
                if (Captures[index].Sha256 == Captures[index - 1].Sha256)
                    violations.Add("capture:" + Captures[index].Stage + ":same-picture-as-before");
            return violations;
        }

        // party-change.json. The launcher judges the same fields by the same
        // rules (Get-KbpPartyRecordProblem in RuntimeAutomation.Common.ps1);
        // party-change-cases.json holds both to the same cases.
        public JObject ToJson(string runId, int runsStarted)
        {
            return new JObject
            {
                { "schemaVersion", 2 },
                { "runId", runId },
                { "standIn", StandIn },
                { "literalSolo", LiteralSolo },
                { "notShown", Ids(NotShown) },
                { "detached", Ids(Detached) },
                { "full", StageJson(Full) },
                { "away", StageJson(Away) },
                { "back", StageJson(Back) },
                { "graphBeforeAwayQuestion", Ids(GraphBeforeAwayQuestion) },
                { "graphBeforeBackQuestion", Ids(GraphBeforeBackQuestion) },
                { "awayQuestionShown", AwayQuestionShown },
                { "awayQuestionCancelled", AwayQuestionCancelled },
                { "backQuestionShown", BackQuestionShown },
                { "backQuestionCancelled", BackQuestionCancelled },
                { "savedPlanRows", Ids(SavedPlanRows) },
                { "savedPlanClosed", SavedPlanClosed },
                { "captures", new JArray(Captures.Select(capture => (object)new JObject
                    {
                        { "stage", capture.Stage },
                        { "file", PartyChangeCapture.FileFor(capture.Stage) },
                        { "sha256", capture.Sha256 },
                        { "nonBlack", capture.NonBlack },
                        { "luma", capture.Luma }
                    }).ToArray()) },
                { "workspaceClosed", WorkspaceClosed },
                { "partyRestored", PartyRestored },
                { "runsStarted", runsStarted },
                { "notes", Ids(Notes) },
                { "failures", Ids(Failures) },
                { "cleanupFailures", Ids(CleanupFailures) },
                { "unresolved", Ids(Unresolved) },
                { "violations", Ids(Violations()) }
            };
        }

        private static JObject StageJson(PartyChangeStage stage)
        {
            return new JObject
            {
                { "party", Ids(stage.Party) },
                { "graphTargets", Ids(stage.GraphTargets) },
                { "graphCastings", Ids(stage.GraphCastings) },
                { "graphHidden", stage.GraphHidden },
                { "longPlan", Ids(stage.LongPlan) },
                { "storedDiff", stage.StoredDiff },
                { "computedLongTooltip", stage.ComputedLongTooltip }
            };
        }

        private static JArray Ids(IEnumerable<string> values)
        {
            return new JArray(values.Cast<object>().ToArray());
        }

        private static void Judge(ICollection<string> violations, PartyChangeStage stage,
            IEnumerable<string> expected, int hidden)
        {
            string[] castings = expected.ToArray();
            if (!Same(stage.GraphTargets, stage.Party)) violations.Add(stage.Name + ":graph-party-is-not-the-party");
            if (!Same(stage.GraphCastings, castings))
                violations.Add(stage.Name + ":graph-castings:" + string.Join(",", stage.GraphCastings.ToArray()));
            if (stage.GraphHidden != hidden) violations.Add(stage.Name + ":graph-hidden:" + stage.GraphHidden);
            if (!Same(stage.LongPlan, castings))
                violations.Add(stage.Name + ":long-plan:" + string.Join(",", stage.LongPlan.ToArray()));
            if (stage.StoredDiff == null || stage.StoredDiff.Length != 0)
                violations.Add(stage.Name + ":stored-plan:" + (stage.StoredDiff ?? "not-read"));
        }

        private static void Question(ICollection<string> violations, string name, IEnumerable<string> graphBefore,
            IEnumerable<string> older, bool shown, bool cancelled)
        {
            if (!Same(graphBefore, older)) violations.Add("clear-" + name + ":picture-was-not-the-older-one");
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
