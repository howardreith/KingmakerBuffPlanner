using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.Planning;
using KingmakerBuffPlanner.UI;

namespace KingmakerBuffPlanner.Tests
{
    // One saved plan, evaluated for whoever is in the party now: castings
    // that need someone who is away are hidden, never removed or rewritten.
    internal static partial class Program
    {
        private static void RunCurrentPartyTests(string root)
        {
            Run("current-party-capital-example-counts-lines-and-click", () => TestCurrentPartyCapital(root));
            Run("current-party-membership-by-id-and-genuine-problems", () => TestCurrentPartyMembership(root));
            Run("current-party-pets-and-group-centres", () => TestCurrentPartyPetsAndGroups(root));
            Run("current-party-leave-edit-save-reload-and-reunite", () => TestCurrentPartyDurability(root));
            Run("current-party-mixed-click-and-undo", () => TestCurrentPartyClickUndo(root));
            Run("current-party-catalogue-and-repair-entry", () => TestCurrentPartyCatalogue(root));
            Run("current-party-saved-plan-is-complete-and-read-only", () => TestCurrentPartySavedPlan(root));
            Run("current-party-hidden-only-and-empty-routines", () => TestCurrentPartyHiddenOnly(root));
            Run("current-party-hidden-castings-reserve-nothing", () => TestCurrentPartyResources(root));
            Run("current-party-gate-policies-ignore-hidden", () => TestCurrentPartyPolicies(root));
            foreach (string mode in new[] { "instant", "animated" })
            {
                string value = mode;
                Run("current-party-run-casts-only-here-" + value, () => TestCurrentPartyRun(root, value));
            }
            Run("current-party-unreadable-party-casts-and-changes-nothing", () => TestCurrentPartyUnreadable(root));
            Run("current-party-quick-run-counts-and-same-decision", () => TestCurrentPartyQuick(root));
            Run("current-party-moves-cross-visible-siblings", () => TestCurrentPartyMoves(root));
            Run("current-party-clear-names-hidden-and-expires", () => TestCurrentPartyClear(root));
            Run("current-party-prepared-removal-waits-for-return", () => TestCurrentPartyPrepared(root));
            Run("current-party-existing-protections-still-refuse", () => TestCurrentPartySafety(root));
            Run("current-party-text-in-both-languages", TestCurrentPartyText);
            RunCurrentPartyReviewTests(root);
            RunCurrentPartySecondReviewTests(root);
            RunCurrentPartyThirdReviewTests(root);
        }

        private const string PartyCampaign = "current-party-campaign";

        // The graph fixture's party reduced to the given members, as the
        // snapshot builder reports it: an absent unit has no unit record,
        // provider, pool, reach or anchor.
        private static CastingWorkspaceInputs PartyOf(params string[] present)
        {
            return PartyOf(GraphInputs(), present);
        }

        private static CastingWorkspaceInputs PartyOf(CastingWorkspaceInputs full, params string[] present)
        {
            var here = new HashSet<string>(present, StringComparer.Ordinal);
            List<ProviderSnapshot> providers = full.Snapshot.Providers.Where(value =>
                here.Contains(value.Key.CasterUnitId)).ToList();
            var pools = new HashSet<string>(providers.Select(value => value.ResourcePoolKey), StringComparer.Ordinal);
            var snapshot = new PartyProviderSnapshot(
                full.Snapshot.Units.Where(value => here.Contains(value.UnitId)), providers,
                full.Snapshot.ResourcePools.Where(value => pools.Contains(value.PoolKey)));
            List<ProviderPlanningOption> options = full.ProviderOptions
                .Where(value => here.Contains(value.Provider.Key.CasterUnitId))
                .Select(value => new ProviderPlanningOption(value.Provider,
                    value.ReachableTargetIds.Where(here.Contains), value.LegalAnchorIds.Where(here.Contains),
                    value.EffectiveCasterLevel, value.ExpectedDurationRounds, value.ExecutionStrategy,
                    value.ExecutionStrategyReason,
                    value.RecipientIdsByAnchor.Where(pair => here.Contains(pair.Key)).ToDictionary(
                        pair => pair.Key, pair => pair.Value.Where(here.Contains), StringComparer.Ordinal)))
                .ToList();
            return new CastingWorkspaceInputs(snapshot, options, full.EffectsBySource,
                full.Enhancements.Where(value => here.Contains(value.CasterUnitId)),
                full.TargetingModifiers, full.LiveEffects, full.CombatActive, full.SpellbookMembership,
                full.RunActive);
        }

        // Linzi (unit-bard) stands in for the character alone in the capital.
        private static PlannedCasting PartyCasting(string id, string caster, string target,
            string source = GraphSourceA, string routine = "long", string book = null,
            CastingAuthoringState state = CastingAuthoringState.Ready)
        {
            AbilityKey ability = source == GraphSourceA ? GraphAbilityA : source == GraphSourceB ? GraphAbilityB
                : source == GraphSourceM ? GraphAbilityM : GraphAbilityD;
            if (book == null) book = caster == "unit-bard" ? "book-bard" : caster == "unit-cleric" ? "book-cleric" : null;
            return DirectCasting(id, routine, caster, target, source, ability, null, book, state);
        }

        private static CastingPlanDocument PartyDocument(IEnumerable<PlannedCasting> castings,
            IEnumerable<string> notices = null)
        {
            var ordered = new List<PlannedCasting>();
            List<PlannedCasting> all = castings.ToList();
            foreach (string routine in new[] { "long", "important", "short" })
            {
                int order = 0;
                foreach (PlannedCasting casting in all.Where(value => value.RoutineId == routine))
                    ordered.Add(PlannedCasting.WithOrder(casting, order++));
            }
            return new CastingPlanDocument(PartyCampaign, new[]
            {
                new RoutineDefinition("long", "Long"), new RoutineDefinition("important", "Important"),
                new RoutineDefinition("short", "Short")
            }, ordered, notices);
        }

        private static CastingWorkspaceSession PartySession(string root, string name,
            CastingPlanDocument document, out string dir, string policy = ExecutionProfile.CastAvailable,
            ICastingDispatchBoundary dispatch = null, Func<bool> isRunActive = null)
        {
            dir = Path.Combine(root, "current-party-" + name);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            ExecutionProfile execution = ExecutionProfile.Default();
            execution.AvailabilityPolicy = policy;
            new CastingPlanRepository(dir).Save(CastingPlanProfile.FromDocument(document, execution: execution));
            return new CastingWorkspaceSession(dir, PartyCampaign, dispatch, isRunActive: isRunActive);
        }

        // The owner's report: 45 Long castings, 40 of them needing someone
        // away; #12 (away caster) and #13 (Linzi) are the same buff on Linzi.
        private static CastingPlanDocument CapitalDocument()
        {
            var castings = new List<PlannedCasting>();
            for (int number = 1; number <= 45; number++)
            {
                string id = "cast-" + number;
                if (number == 12) castings.Add(PartyCasting(id, "unit-cleric", "unit-bard"));
                else if (number == 13) castings.Add(PartyCasting(id, "unit-bard", "unit-bard"));
                else if (number == 20 || number == 30)
                    castings.Add(PartyCasting(id, "unit-bard", "unit-bard", GraphSourceB));
                else if (number == 31 || number == 44)
                    castings.Add(PartyCasting(id, "unit-bard", "unit-bard", GraphSourceD));
                // Away caster, away target, and both.
                else if (number % 3 == 0) castings.Add(PartyCasting(id, "unit-cleric", "unit-bard", GraphSourceB));
                else if (number % 3 == 1) castings.Add(PartyCasting(id, "unit-bard", "unit-t1", GraphSourceD));
                else castings.Add(PartyCasting(id, "unit-cleric", "unit-t2", GraphSourceB));
            }
            return PartyDocument(castings);
        }

        private static void TestCurrentPartyCapital(string root)
        {
            string dir;
            CastingWorkspaceSession session = PartySession(root, "capital", CapitalDocument(), out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            session.SelectRoutine("long");
            session.SelectGraphBuff(GraphSourceA, solo);
            CastingGraphView view = session.BuildGraph(solo);
            var wrong = new List<string>();
            int tab = view.Routines.Single(value => value.RoutineId == "long").CastingCount;
            if (tab != 5) wrong.Add("tab=" + tab);
            if (view.RoutineCastingCount != 5 || view.RoutineReadyCount != 5)
                wrong.Add("header=" + view.RoutineReadyCount + " of " + view.RoutineCastingCount);
            if (!view.Castings.Select(value => value.CastingId).SequenceEqual(new[] { "cast-13" }))
                wrong.Add("lines=" + string.Join(",", view.Castings.Select(value => value.OrderLabel).ToArray()));
            if (view.Casters.Any(value => value.IsUnresolved)) wrong.Add("needs-a-caster-row");
            CastingGraphClickResult click = session.ClickGraphRecipient("unit-bard", solo);
            if (session.Document.Castings.Any(value => value.CastingId == "cast-13") ||
                session.Document.Castings.All(value => value.CastingId != "cast-12"))
                wrong.Add("click=" + click.Outcome);
            Expect(wrong.Count == 0, string.Join("; ", wrong.ToArray()));
        }

        private static readonly string[] Everyone = GraphUnits;

        private static string[] Without(params string[] away)
        {
            return Everyone.Except(away).ToArray();
        }

        private static string PartyIntent(CastingPlanDocument document)
        {
            return string.Join("|", document.Castings.Select(value => value.RoutineId + "#" + value.Order + ":" +
                value.CastingId + ":" + value.CasterUnitId + ">" + (value.DirectTargetUnitId ??
                    (value.Origin == null ? "" : value.Origin.AnchorUnitId ?? "self"))).ToArray());
        }

        // P04, P07: absence is judged by stable ID and only for assigned
        // characters; every other problem keeps its own reason.
        private static void TestCurrentPartyMembership(string root)
        {
            CastingPlanDocument plan = PartyDocument(new[]
            {
                PartyCasting("cast-1", "unit-cleric", "unit-t1"),
                PartyCasting("cast-2", "unit-bard", "unit-bard")
            });
            foreach (string[] away in new[] { new[] { "unit-cleric" }, new[] { "unit-t1" },
                new[] { "unit-cleric", "unit-t1" } })
            {
                CurrentPartyPlanView view = CurrentPartyPlanView.ForUnits(plan, Without(away));
                Expect(view.HiddenCount == 1 && view.HiddenIn("long") == 1 && view.CountIn("long") == 1 &&
                    view.Castings.Single().CastingId == "cast-2", "one casting was not counted once: " +
                        string.Join(",", away));
                Expect(((view.AbsenceOf("cast-1") & CurrentPartyAbsence.Caster) != 0) == away.Contains("unit-cleric") &&
                    ((view.AbsenceOf("cast-1") & CurrentPartyAbsence.Target) != 0) == away.Contains("unit-t1"),
                    "the reason names the wrong character");
            }
            // Someone else with Harrim's name is not Harrim.
            CastingWorkspaceInputs full = GraphInputs();
            var impostor = new UnitSnapshot("unit-other", DisplayOf("unit-cleric"), false, string.Empty,
                new TargetValidationSnapshot(true, true, true, true));
            CastingWorkspaceInputs swapped = PartyOf(full, Without("unit-cleric"));
            swapped = new CastingWorkspaceInputs(new PartyProviderSnapshot(
                swapped.Snapshot.Units.Concat(new[] { impostor }), swapped.Snapshot.Providers,
                swapped.Snapshot.ResourcePools), swapped.ProviderOptions, swapped.EffectsBySource,
                swapped.Enhancements);
            string dir;
            CastingWorkspaceSession session = PartySession(root, "membership", plan, out dir);
            Expect(session.PartyView(swapped).Hides("cast-1"), "a name stood in for an identity");
            Expect(!session.PartyView(full).Hides("cast-1") &&
                ReferenceEquals(session.PartyView(full).Document, session.Document),
                "the original did not bring the casting back unchanged");

            // Present but unable: visible, with the true reason.
            CastingPlanDocument problems = PartyDocument(new[]
            {
                PartyCasting("spent", "unit-bard", "unit-bard"),
                PartyCasting("down", "unit-bard", "unit-t4", GraphSourceD),
                PartyCasting("unknown", "unit-t1", "unit-bard", GraphSourceD),
                PartyCasting("import", null, "unit-bard", GraphSourceA, "long", null, CastingAuthoringState.Draft)
            });
            session = PartySession(root, "genuine", problems, out dir);
            CastingWorkspaceInputs spent = GraphInputs(bardLevel2: 0);
            CurrentPartyPlanView all = session.PartyView(spent);
            Expect(all.HiddenCount == 0, "a present character's problem was treated as absence");
            ExplicitCastingPlan compiled = session.CompilePlan(spent);
            Func<string, string> reasons = id => string.Join(",", compiled.CastingById(id).ReadinessReasons.ToArray());
            Expect(reasons("spent").Contains("exhausted"), "spent=" + reasons("spent"));
            Expect(reasons("down").Contains("target-not-conscious"), "down=" + reasons("down"));
            Expect(reasons("unknown").Contains("caster-not-capable"), "unknown=" + reasons("unknown"));
            session.SelectRoutine("long");
            session.SelectGraphBuff(GraphSourceA, spent);
            CastingGraphView graph = session.BuildGraph(spent);
            Expect(graph.Casters.Count(value => value.IsUnresolved) == 1 && graph.Castings.Count == 2,
                "the unassigned import is not the one line that needs a caster");
            // The import stays for repair while others are away, and goes
            // out of scope only with its own target.
            Expect(!session.PartyView(PartyOf("unit-bard")).Hides("import") &&
                session.PartyView(PartyOf("unit-cleric")).AbsenceOf("import") == CurrentPartyAbsence.Target,
                "an unassigned import was judged by a caster it does not have");
        }

        // P05, P06
        private static void TestCurrentPartyPetsAndGroups(string root)
        {
            CastingPlanDocument plan = PartyDocument(new[]
            {
                PartyCasting("pet", "unit-bard", "unit-t3", GraphSourceD),
                GroupCasting("self", "long", "unit-cleric", GraphSourceC, GraphAbilityC, null),
                GroupCasting("anchored", "long", "unit-cleric", GraphSourceC, GraphAbilityC, null, null,
                    CastingTargetMode.AnchoredOrigin, "unit-t1")
            });
            // unit-t3 stands for an animal companion; unit-t4 is a different one.
            Expect(CurrentPartyPlanView.ForUnits(plan, new[] { "unit-bard", "unit-cleric", "unit-t1", "unit-t4" })
                .AbsenceOf("pet") == CurrentPartyAbsence.Target, "another pet took the buff");
            Expect(!CurrentPartyPlanView.ForUnits(plan, new[] { "unit-bard", "unit-t3" }).Hides("pet"),
                "the original pet did not restore the casting");
            string dir;
            CastingWorkspaceSession session = PartySession(root, "groups", plan, out dir);
            ExplicitCastingPlan full = session.CompilePlan(GraphInputs());
            Expect(full.CastingById("self").PredictedBeneficiaryUnitIds.Contains("unit-t2"), "fixture coverage");
            // A beneficiary leaves: the same cast, fewer covered.
            CastingWorkspaceInputs fewer = PartyOf(Without("unit-t2"));
            ResolvedCasting self = session.CompilePlan(fewer).CastingById("self");
            Expect(self.Readiness == ResolvedCastingReadiness.Ready &&
                !self.PredictedBeneficiaryUnitIds.Contains("unit-t2") && self.PredictedBeneficiaryUnitIds.Contains("unit-t1") &&
                session.PartyView(fewer).HiddenCount == 0, "reach was not recomputed for who is here");
            // The chosen centre leaves: hidden, not recentred.
            CastingWorkspaceInputs noCentre = PartyOf(Without("unit-t1"));
            Expect(session.PartyView(noCentre).AbsenceOf("anchored") == CurrentPartyAbsence.Anchor &&
                !session.PartyView(noCentre).Hides("self") &&
                session.CompilePlan(noCentre).Castings.All(value => value.CastingId != "anchored") &&
                session.Document.Castings.Single(value => value.CastingId == "anchored").Origin.AnchorUnitId == "unit-t1",
                "an anchored casting was kept or recentred without its centre");
            Expect(session.PartyView(PartyOf(Without("unit-cleric"))).HiddenCount == 2, "both group castings need Harrim");
        }

        // P03
        private static void TestCurrentPartyDurability(string root)
        {
            CastingPlanDocument plan = PartyDocument(new[]
            {
                PartyCasting("cast-1", "unit-cleric", "unit-t1"),
                PartyCasting("cast-2", "unit-bard", "unit-bard"),
                PartyCasting("cast-3", "unit-cleric", "unit-bard", GraphSourceB),
                PartyCasting("cast-4", "unit-bard", "unit-bard", GraphSourceD),
                PartyCasting("cast-5", "unit-cleric", "unit-t2", GraphSourceA, "short")
            });
            string dir;
            CastingWorkspaceSession session = PartySession(root, "durability", plan, out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            string intent = session.DocumentIntentSignature();
            string files = ProblemFiles(dir);
            foreach (CastingWorkspaceInputs inputs in new[] { GraphInputs(), solo, PartyOf(Without("unit-t1")), solo })
            {
                session.SelectRoutine("long");
                session.BuildGraph(inputs);
                session.BuildResourceReport(inputs, WorkspaceResourceScope.AllRoutinesNoRest);
                session.BuildSavedPlan(inputs);
            }
            Expect(session.DocumentIntentSignature() == intent && !session.IsDirty && !session.CanUndo &&
                ProblemFiles(dir) == files, "leaving, looking and coming back edited or saved something");
            // One deliberate edit while alone.
            session.BuildGraph(solo);
            session.FocusCasting("cast-4");
            Expect(session.RemoveFocusedCasting().Applied, "the visible casting could not be removed");
            var reopened = new CastingWorkspaceSession(dir, PartyCampaign);
            CastingGraphView alone = reopened.BuildGraph(solo);
            Expect(alone.Routines.Single(value => value.RoutineId == "long").CastingCount == 1, "solo reload count");
            CastingPlanDocument expected = PartyDocument(plan.Castings.Where(value => value.CastingId != "cast-4"));
            Expect(PartyIntent(reopened.Document) == PartyIntent(expected), "reload changed hidden castings: " +
                PartyIntent(reopened.Document));
            CastingGraphView together = reopened.BuildGraph(GraphInputs());
            Expect(reopened.PartyView(GraphInputs()).HiddenCount == 0 && together.RoutineHiddenCount == 0 &&
                together.Routines.Single(value => value.RoutineId == "long").CastingCount == 3 &&
                together.Routines.Single(value => value.RoutineId == "short").CastingCount == 1 &&
                !reopened.IsDirty, "the reunited party did not get its plan back");
        }

        // P02
        private static void TestCurrentPartyClickUndo(string root)
        {
            string dir;
            CastingWorkspaceSession session = PartySession(root, "click", CapitalDocument(), out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            string before = PartyIntent(session.Document);
            session.SelectRoutine("long");
            session.SelectGraphBuff(GraphSourceA, solo);
            session.BuildGraph(solo);
            Expect(session.ClickGraphRecipient("unit-bard", solo).Outcome == CastingGraphClickOutcome.Removed,
                "the portrait did not act on the visible casting alone");
            Expect(session.Document.Castings.Count == 44 &&
                session.Document.Castings.Single(value => value.CastingId == "cast-12").CasterUnitId == "unit-cleric",
                "the hidden casting was touched");
            Expect(session.Undo() && PartyIntent(session.Document) == before, "Undo did not restore both assignments");
            // With everyone here the same click must ask: two castings match.
            CastingWorkspaceInputs full = GraphInputs();
            session.BuildGraph(full);
            Expect(session.ClickGraphRecipient("unit-bard", full).Outcome ==
                CastingGraphClickOutcome.DisambiguationRequired, "the full party lost its ambiguity question");
        }

        // P08
        private static void TestCurrentPartyCatalogue(string root)
        {
            const string gone = "source-gone";
            AbilityKey goneAbility = new AbilityKey("gone-spell", null, 0, SourceKind.Spellbook, string.Empty);
            CastingPlanDocument plan = PartyDocument(new[]
            {
                PartyCasting("away", "unit-alch", "unit-alch", GraphSourceM),
                DirectCasting("lost", "long", "unit-bard", "unit-bard", gone, goneAbility, null, "book-bard")
            });
            string dir;
            CastingWorkspaceSession session = PartySession(root, "catalogue", plan, out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            session.SelectRoutine("long");
            CastingGraphView full = session.BuildGraph(GraphInputs());
            Expect(full.Catalogue.Any(value => value.SourceId == GraphSourceM), "fixture: the mutagen is listed");
            session.SelectGraphBuff(GraphSourceM, GraphInputs());
            CastingGraphView view = session.BuildGraph(solo);
            Expect(view.Catalogue.All(value => value.SourceId != GraphSourceM) && view.SelectedSourceId != GraphSourceM,
                "a buff only an absent character has is still offered or selected");
            Expect(view.Catalogue.Single(value => value.SourceId == GraphSourceB).PlanCount == 0,
                "a usable buff with no casting is missing or miscounted");
            CastingGraphCatalogueEntry repair = view.Catalogue.Single(value => value.SourceId == gone);
            Expect(repair.RoutineCount == 1 && repair.Label.Length != 0, "the lost buff has no repair entry");
            session.SelectGraphBuff(gone, solo);
            view = session.BuildGraph(solo);
            Expect(view.SelectedSourceId == gone && view.Castings.Single().CastingId == "lost",
                "the repair entry does not open its casting");
            session.FocusCasting("lost");
            Expect(session.RemoveFocusedCasting().Applied, "the lost casting cannot be removed");
        }

        // P09
        private static void TestCurrentPartySavedPlan(string root)
        {
            string dir;
            CastingWorkspaceSession session = PartySession(root, "saved-plan", PartyDocument(new[]
            {
                PartyCasting("cast-1", "unit-cleric", "unit-bard"),
                PartyCasting("cast-2", "unit-bard", "unit-bard"),
                PartyCasting("cast-3", "unit-bard", "unit-t1", GraphSourceD),
                GroupCasting("cast-4", "short", "unit-cleric", GraphSourceC, GraphAbilityC, null, null,
                    CastingTargetMode.AnchoredOrigin, "unit-t1")
            }), out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            session.SelectRoutine("short");
            string intent = session.DocumentIntentSignature(), files = ProblemFiles(dir);
            // Nobody else has been seen by this session: say so, invent nothing.
            List<WorkspaceSavedRoutine> cold = session.BuildSavedPlan(solo).ToList();
            Expect(cold.Select(value => value.RoutineId).SequenceEqual(new[] { "long", "important", "short" }) &&
                cold.Sum(value => value.Castings.Count) == 4 && cold.Sum(value => value.HiddenCount) == 3,
                "the list is not the complete plan by routine");
            WorkspaceSavedCasting first = cold[0].Castings[0];
            Expect(first.PositionLabel == "#1" && first.Hidden && first.Caster == PlannerText.Get("party.away") &&
                first.Target == "Linzi" && first.Absence == PlannerText.Get("party.absent.caster"),
                "row: " + first.Caster + "/" + first.Target + "/" + first.Absence);
            Expect(!cold[0].Castings[1].Hidden && cold[0].Castings[1].Absence.Length == 0 &&
                cold[0].Castings[2].Absence == PlannerText.Get("party.absent.target") &&
                cold[2].Castings[0].Absence == PlannerText.Get("party.absent.casterCentre"), "wrong reasons");
            // A name this session has read is used after its owner leaves.
            session.BuildGraph(GraphInputs());
            Expect(session.BuildSavedPlan(solo)[0].Castings[0].Caster == "Harrim", "a known name was not used");
            Expect(session.SelectedRoutineId == "short" && session.DocumentIntentSignature() == intent &&
                !session.CanUndo && ProblemFiles(dir) == files, "reading the plan changed something");
            Expect(session.BuildGraph(GraphInputs()).RoutineHiddenCount == 0, "a full party shows a hidden count");
            Expect(SavedPlanScroll.Position(0f, 900f, 300f) == 1f && SavedPlanScroll.Position(300f, 900f, 300f) == 0.5f &&
                SavedPlanScroll.Position(850f, 900f, 300f) == 0f && SavedPlanScroll.Position(50f, 200f, 300f) == 1f,
                "the list does not open at the selected routine");
        }

        // P10
        private static void TestCurrentPartyHiddenOnly(string root)
        {
            foreach (string policy in new[] { ExecutionProfile.CastAvailable, ExecutionProfile.RequireFullPlan })
            {
                string dir;
                var boundary = new CountingDispatchBoundary();
                CastingWorkspaceSession session = PartySession(root, "hidden-only-" + policy, PartyDocument(new[]
                {
                    PartyCasting("cast-1", "unit-cleric", "unit-t1"), PartyCasting("cast-2", "unit-cleric", "unit-t2")
                }), out dir, policy, boundary);
                var log = new List<string>();
                session.RunLog = (lines, warning) => log.AddRange(lines);
                CastingWorkspaceInputs solo = PartyOf("unit-bard");
                session.SelectRoutine("long");
                CastingGraphView view = session.BuildGraph(solo);
                Expect(view.RoutineCastingCount == 0 && view.RoutineHiddenCount == 2 &&
                    WorkspaceHeaderText.Describe("Long", 0, 0, 2) == "Long · No castings for the current party" &&
                    WorkspaceHeaderText.Describe("Long", 0, 0) != WorkspaceHeaderText.Describe("Long", 0, 0, 2),
                    "a hidden-only routine reads like an empty one");
                WorkspaceApplyResult hidden = CastingRunPolicy.Apply(session, null, "long", solo);
                Expect(!hidden.Allowed && hidden.ReviewReason == CurrentPartyPlanView.NothingForParty + ":2" &&
                    hidden.Dispatch == null && hidden.BlockingCastings.Count == 0 && !session.ProblemNavigation.Active,
                    "hidden-only run: " + hidden.ReviewReason);
                Expect(log.Count == 1 && log[0].Contains("no castings for the current party"),
                    "hidden-only log: " + string.Join(" / ", log.ToArray()));
                log.Clear();
                WorkspaceApplyResult empty = CastingRunPolicy.Apply(session, null, "short", solo);
                Expect(!empty.Allowed && empty.ReviewReason != hidden.ReviewReason && log.Count == 1 &&
                    !log[0].Contains("current party"), "empty log: " + string.Join(" / ", log.ToArray()));
                Expect(boundary.Submissions == 0 && session.LastRunReport == null, "something was submitted");
                Expect(session.BuildResourceReport(solo, WorkspaceResourceScope.SelectedRoutine).Summary ==
                    "No castings for the current party. 2 hidden (outside party).", "resources summary");
                // New work is still possible here.
                session.SelectGraphBuff(GraphSourceB, solo);
                session.BuildGraph(solo);
                session.SelectGraphCaster("unit-bard", solo);
                session.BuildGraph(solo);
                CastingGraphClickResult added = session.ClickGraphRecipient("unit-bard", solo);
                Expect(added.Outcome == CastingGraphClickOutcome.Added &&
                    session.BuildGraph(solo).RoutineCastingCount == 1, "no new assignment: " + added.Outcome + ";" + (added.Edit == null ? "" : added.Edit.Reason));
            }
        }

        // P11
        private static void TestCurrentPartyResources(string root)
        {
            foreach (bool acrossRoutines in new[] { false, true })
            {
                string dir;
                var boundary = new CountingDispatchBoundary();
                CastingWorkspaceSession session = PartySession(root, "resources-" + acrossRoutines, PartyDocument(new[]
                {
                    PartyCasting("away", "unit-bard", "unit-t1"),
                    PartyCasting("here", "unit-bard", "unit-bard", GraphSourceA, acrossRoutines ? "important" : "long")
                }), out dir, ExecutionProfile.RequireFullPlan, boundary);
                string routine = acrossRoutines ? "important" : "long";
                CastingWorkspaceInputs full = GraphInputs(bardLevel2: 1);
                CastingWorkspaceInputs solo = PartyOf(full, "unit-bard");
                session.SelectRoutine(routine);
                CastingGraphView contested = session.BuildGraph(full);
                Expect(acrossRoutines ? contested.OnePassShortCount == 1 : contested.RoutineReadyCount == 1, "fixture: the slot is contested by the full party");
                CastingGraphView view = session.BuildGraph(solo);
                Expect(view.OnePassShortCount == 0 && view.RoutineReadyCount == 1, "a hidden casting still holds the last slot");
                foreach (WorkspaceResourceScope scope in new[] { WorkspaceResourceScope.SelectedRoutine,
                    WorkspaceResourceScope.AllRoutinesNoRest })
                {
                    WorkspaceResourceReport report = session.BuildResourceReport(solo, scope);
                    Expect(report.SavedCastingCount == 1 && report.ExecutableCastingCount == 1 && report.OmissionCount == 0,
                        scope + " counts hidden work");
                }
                WorkspaceApplyResult result = CastingRunPolicy.Apply(session, null, routine, solo);
                Expect(result.Allowed && boundary.LastProjection.CastingIds.SequenceEqual(new[] { "here" }),
                    "the visible casting did not get the slot: " + result.ReviewReason);
            }
        }

        // P12
        private static void TestCurrentPartyPolicies(string root)
        {
            foreach (string policy in new[] { ExecutionProfile.CastAvailable, ExecutionProfile.RequireFullPlan })
            {
                bool strict = policy == ExecutionProfile.RequireFullPlan;
                string dir;
                var boundary = new CountingDispatchBoundary();
                CastingWorkspaceSession session = PartySession(root, "policies-" + policy, PartyDocument(new[]
                {
                    PartyCasting("hidden", "unit-cleric", "unit-bard"),
                    PartyCasting("blocked", "unit-t1", "unit-bard", GraphSourceD),
                    PartyCasting("ready", "unit-bard", "unit-bard")
                }), out dir, policy, boundary);
                CastingWorkspaceInputs here = PartyOf("unit-bard", "unit-t1");
                session.SelectRoutine("long");
                WorkspaceApplyResult result = CastingRunPolicy.Apply(session, null, "long", here);
                Expect(result.GateDecision.Omissions.All(value => value.CastingId != "hidden") &&
                    result.BlockingCastings.All(value => value.CastingId != "hidden"), "a hidden casting was reported");
                if (strict)
                    Expect(!result.Allowed && result.BlockingCastings.Single().CastingId == "blocked" &&
                        session.ProblemNavigation.Count == 1 && boundary.Submissions == 0, "strict: " + result.ReviewReason);
                else
                    Expect(result.Allowed && boundary.LastProjection.CastingIds.SequenceEqual(new[] { "ready" }) &&
                        result.GateDecision.Omissions.Single().CastingId == "blocked", "available: " + result.ReviewReason);
                if (strict)
                {
                    // The blocker's caster leaves, and the ready one with it.
                    session.BuildGraph(PartyOf("unit-t2"));
                    Expect(!session.ProblemNavigation.Active && session.LastAttemptMessage ==
                        "Long has no castings for the current party. 3 hidden.", "after leaving: " + session.LastAttemptMessage);
                    session.BuildGraph(here);
                }
                // Repair: remove the blocker. Nothing about the hidden one is needed.
                session.FocusCasting("blocked");
                Expect(session.RemoveFocusedCasting().Applied, "the blocker could not be removed");
                result = CastingRunPolicy.Apply(session, null, "long", here);
                Expect(result.Allowed && result.GateDecision.Omissions.Count == 0 &&
                    boundary.LastProjection.CastingIds.SequenceEqual(new[] { "ready" }) &&
                    session.Document.Castings.Any(value => value.CastingId == "hidden"), "after repair: " + result.ReviewReason);
            }
        }

        private static void TestCurrentPartyRun(string root, string mode)
        {
            var run = new RepeatSession(root, mode, "current-party", true);
            var log = new List<string>();
            run.Session.RunLog = (lines, warning) => log.AddRange(lines);
            string[] here = { "unit-wizard", "unit-t2" };
            string[] ids = run.Session.Document.Castings.Select(value => value.CastingId).ToArray();
            string target = run.Session.Document.Castings[1].DirectTargetUnitId;
            Expect(ids.Length == 4 && target == "unit-t2", "fixture order");
            string intent = run.Session.DocumentIntentSignature();
            int slots = run.World.State.Tokens.Values.Count(value => value);
            WorkspaceApplyResult result = CastingRunPolicy.Apply(run.Session, null, "long",
                PartyOf(run.World.Inputs(), here));
            int frames = 0;
            while (run.Host.IsRunning && frames++ < 100) run.Host.Pump();
            Expect(result.Allowed && !run.Host.IsRunning && run.World.State.Fired.SequenceEqual(new[] { ids[1] }),
                "fired " + string.Join(",", run.World.State.Fired.ToArray()) + ";" + result.ReviewReason);
            Expect(run.Host.LastReport.Confirmed == 1 && run.Host.LastReport.Planned == 1 &&
                run.Host.LastReport.Omitted == 0 && run.Host.LastReport.Skipped == 0 &&
                run.World.State.Tokens.Values.Count(value => value) == slots - 1 &&
                run.World.State.SpontaneousRemaining == 1, "hidden work was reported or paid for");
            Expect(log.Count == 1 && run.Session.DocumentIntentSignature() == intent,
                "log: " + string.Join(" / ", log.ToArray()));
            // The others return: the rest of the same plan runs.
            result = CastingRunPolicy.Apply(run.Session, null, "long", run.World.Inputs());
            frames = 0;
            while (run.Host.IsRunning && frames++ < 100) run.Host.Pump();
            Expect(result.Allowed && run.Host.LastReport.Confirmed == 3 && run.Host.LastReport.Skipped == 1,
                "the reunited party did not get the rest");
        }

        // P14
        private static void TestCurrentPartyUnreadable(string root)
        {
            string dir;
            var boundary = new CountingDispatchBoundary();
            CastingWorkspaceSession session = PartySession(root, "unreadable", CapitalDocument(), out dir,
                ExecutionProfile.CastAvailable, boundary);
            session.SelectRoutine("long");
            CastingWorkspaceInputs full = GraphInputs(), solo = PartyOf("unit-bard");
            string files = ProblemFiles(dir);
            var nobody = new CastingWorkspaceInputs(new PartyProviderSnapshot(new UnitSnapshot[0],
                new ProviderSnapshot[0], new ResourcePoolSnapshot[0]), new ProviderPlanningOption[0], full.EffectsBySource, full.Enhancements);
            var loading = new CastingWorkspaceInputs(solo.Snapshot, solo.ProviderOptions, solo.EffectsBySource,
                solo.Enhancements, null, null, false, new PartySpellbookMembership(false,
                    PartySpellbookMembership.LoadingInProcess, null));
            foreach (CastingWorkspaceInputs unreadable in new[] { nobody, loading })
            {
                CurrentPartyPlanView view = session.PartyView(unreadable);
                Expect(!view.Known && view.HiddenCount == 0 && ReferenceEquals(view.Document, session.Document),
                    "an unreadable party was read as everyone leaving");
                WorkspaceApplyResult refused = CastingRunPolicy.Apply(session, null, "long", unreadable);
                Expect(!refused.Allowed && refused.ReviewReason == CurrentPartyPlanView.MembershipUnavailable &&
                    boundary.Submissions == 0, "an unreadable party was cast for: " + refused.ReviewReason);
            }
            Expect(ProblemFiles(dir) == files && session.Document.Castings.Count == 45, "the plan was changed");
            Expect(session.PartyCountsFor(null) == null && session.PartyCountsFor(new string[0]) == null,
                "a count is offered for an unreadable party");
            // Previewed with everyone, run alone: the run uses who is here.
            session.BuildGraph(full);
            WorkspaceApplyResult result = CastingRunPolicy.Apply(session, null, "long", solo);
            Expect(result.Allowed && boundary.LastProjection.CastingIds.SequenceEqual(new[]
                { "cast-13", "cast-20", "cast-30", "cast-31", "cast-44" }), "the run used the previewed party");
            // Another campaign's session starts with its own counts.
            var other = new CastingWorkspaceSession(dir, "another-campaign");
            Expect(other.HiddenCastingCount == 0 && other.BuildGraph(solo).RoutineHiddenCount == 0,
                "a hidden count crossed campaigns");
        }

        // P13
        private static void TestCurrentPartyQuick(string root)
        {
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            Func<IEnumerable<string>> ids = () => solo.Snapshot.Units.Select(value => value.UnitId);
            var casts = new List<string>();
            foreach (string route in new[] { "hud", "controller", "workspace" })
            {
                string dir;
                var boundary = new CountingDispatchBoundary();
                CastingWorkspaceSession session = PartySession(root, "quick-" + route, CapitalDocument(), out dir,
                    ExecutionProfile.CastAvailable, boundary);
                string files = ProblemFiles(dir);
                if (route == "controller")
                {
                    var menu = new ControllerRoutineModel(session, null, id =>
                        CastingRunPolicy.Apply(session, null, id, solo).Allowed, () => { }, () => false, () => null,
                        partyUnitIds: ids);
                    Expect(menu.Row(0).Contains("5 castings"), "controller count: " + menu.Row(0));
                    Expect(new ControllerRoutineModel(session, null, _ => false, () => { }, () => false, () => null,
                        partyUnitIds: () => null).Row(0) == PlannerText.Get("routine.run", "Long"),
                        "an uncertain party still shows a count");
                    menu.Confirm();
                }
                else
                {
                    if (route == "workspace") { session.SelectRoutine("long"); session.BuildGraph(solo); }
                    string tooltip = new HudRoutineTooltips(() => session, () => PartyCampaign, ids, () => false,
                        () => false, () => null).Describe(new[] { "long" })[0];
                    Expect(tooltip.Contains("5") && !tooltip.Contains("45"), "tooltip: " + tooltip);
                    Expect(boundary.Submissions == 0 && ProblemFiles(dir) == files, "reading a tooltip did something");
                    CastingRunPolicy.Apply(session, null, "long", solo);
                }
                Expect(boundary.Submissions == 1, route + " did not submit once");
                casts.Add(string.Join(",", boundary.LastProjection.CastingIds.ToArray()));
                Expect(ProblemFiles(dir) == files, route + " run rewrote the plan");
            }
            Expect(casts.Distinct().Count() == 1 && casts[0] == "cast-13,cast-20,cast-30,cast-31,cast-44",
                "routes disagree: " + string.Join(" / ", casts.ToArray()));
            Expect(CastingRunPresentation.RoutineTooltip("Long", 0, "instant", null, 40).Contains("40 hidden") &&
                !CastingRunPresentation.RoutineTooltip("Long", null, "instant", null).Contains("0 "),
                "hidden-only or unknown tooltip");
        }

        // P15
        private static void TestCurrentPartyMoves(string root)
        {
            string dir;
            CastingWorkspaceSession session = PartySession(root, "moves", PartyDocument(new[]
            {
                PartyCasting("X", "unit-cleric", "unit-bard"),
                PartyCasting("A", "unit-bard", "unit-bard"),
                PartyCasting("Y", "unit-cleric", "unit-t1"),
                PartyCasting("B", "unit-bard", "unit-bard", GraphSourceD)
            }), out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            Func<string> order = () => string.Join("", session.Document.Castings.Select(value => value.CastingId).ToArray());
            session.SelectRoutine("long");
            session.SelectGraphBuff(GraphSourceA, solo);
            session.FocusGraphCasting("A");
            CastingGraphInspector inspector = session.BuildGraph(solo).Inspector;
            Expect(!inspector.CanMoveEarlier && inspector.CanMoveLater && inspector.RoutineCount == 2 &&
                CastingGraphText.OrderLine(inspector) == "Saved position #2 · 1 of 2 for the current party in Long",
                "inspector: " + CastingGraphText.OrderLine(inspector));
            Expect(!session.MoveFocusedCastingWithinRoutine(-1).Applied && order() == "XAYB", "moved past only hidden castings");
            Expect(session.MoveFocusedCastingWithinRoutine(1).Applied && order() == "XYBA", "move later: " + order());
            Expect(!session.MoveFocusedCastingWithinRoutine(1).Applied, "moved past the end");
            Expect(session.MoveFocusedCastingWithinRoutine(-1).Applied &&
                order().IndexOf('A') < order().IndexOf('B') && order().IndexOf('X') < order().IndexOf('Y'),
                "move earlier: " + order());
            string moved = order();
            // Remove one, add another: a new ID, hidden order intact.
            session.FocusCasting("B");
            Expect(session.RemoveFocusedCasting().Applied, "remove");
            session.SelectGraphBuff(GraphSourceB, solo);
            session.BuildGraph(solo);
            session.SelectGraphCaster("unit-bard", solo);
            session.BuildGraph(solo);
            CastingGraphClickResult added = session.ClickGraphRecipient("unit-bard", solo);
            Expect(added.Outcome == CastingGraphClickOutcome.Added, "add: " + added.Outcome + ";" + (added.Edit == null ? "" : added.Edit.Reason));
            Expect(session.Document.Castings.Select(value => value.CastingId).Distinct().Count() == 4 &&
                session.Document.Castings.All(value => value.CastingId != "B"), "an ID was reused");
            Expect(session.Undo() && session.Undo() && order() == moved, "Undo: " + order());
            // The focused casting's caster leaves before the next click.
            CastingWorkspaceInputs full = GraphInputs();
            session.SelectGraphBuff(GraphSourceA, full);
            session.FocusGraphCasting("X");
            Expect(session.BuildGraph(full).FocusedCastingId == "X", "fixture focus");
            string intent = session.DocumentIntentSignature();
            session.BuildGraph(solo);
            Expect(session.EditingFocusCastingId == null && !session.RemoveFocusedCasting().Applied &&
                session.DocumentIntentSignature() == intent, "a stale focus edited a hidden casting");
            Expect(new CastingWorkspaceSession(dir, PartyCampaign).Document.Castings.Select(value => value.CastingId)
                .SequenceEqual(session.Document.Castings.Select(value => value.CastingId)), "reload order");
        }

        // P16
        private static void TestCurrentPartyClear(string root)
        {
            string dir;
            CastingWorkspaceSession session = PartySession(root, "clear", CapitalDocument(), out dir);
            CastingWorkspaceInputs solo = PartyOf("unit-bard"), full = GraphInputs();
            string before = PartyIntent(session.Document);
            session.SelectRoutine("short");
            ClearPlanConfirmation first = session.BeginClearPlan(solo);
            Expect(first.CastingCount == 45 && first.HiddenCount == 40 && first.Message.StartsWith(
                "Clear all 45 castings across all routines, including 40 hidden outside the current party?",
                StringComparison.Ordinal), first.Message);
            session.CancelClearPlan();
            Expect(PartyIntent(session.Document) == before && !session.CanUndo, "cancel edited");
            ClearPlanConfirmation stale = session.BeginClearPlan(solo);
            Expect(!session.ClearPlan(stale, full).Applied && PartyIntent(session.Document) == before,
                "a question about another party was accepted");
            ClearPlanConfirmation fresh = session.BeginClearPlan(full);
            Expect(fresh.HiddenCount == 0 && !fresh.Message.Contains("hidden"), "fresh: " + fresh.Message);
            fresh = session.BeginClearPlan(solo);
            Expect(session.ClearPlan(fresh, solo).Applied && session.Document.Castings.Count == 0 &&
                session.UndoRestoresClearedCount == 45, "clear left hidden castings");
            Expect(new CastingWorkspaceSession(dir, PartyCampaign).Document.Castings.Count == 0, "clear was not saved");
            Expect(session.Undo() && PartyIntent(session.Document) == before && !session.CanUndo, "one Undo did not restore all");
        }

        // P18
        private static void TestCurrentPartyPrepared(string root)
        {
            string dir = RemovalDir(root, "current-party", RemovalDocument());
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            // Tias is away. Felix and Leinna no longer prepare Mind Blank.
            CastingWorkspaceInputs full = RemovalInputs(new RemovalParty(), MindBlankRemoved());
            CastingWorkspaceInputs without = PartyOf(full, "unit-felix", "unit-leinna", "unit-sayan");
            SpellbookReconciliationOutcome outcome = session.ReconcileSpellbookRemovals(without);
            Expect(outcome.Applied && outcome.RemovedCastingIds.OrderBy(value => value).SequenceEqual(
                new[] { "cast-mb-felix", "cast-mb-leinna" }), "removed " + string.Join(",", outcome.RemovedCastingIds.ToArray()));
            Expect(outcome.Decision.Kept["cast-mb-leinna-imp"] == SpellbookRemovalReconciliation.OutsideCurrentParty &&
                session.SpellbookReconciliationArchivePath != null, "the hidden sibling was judged now");
            // Tias returns: fresh evidence decides.
            var held = new PartySpellbookMembership(true, null, new[]
            {
                Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared, Held(HeroismAbility)),
                Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
            }, new[] { new KeyValuePair<string, string>(MindBlankGuid, "Mind Blank") });
            Expect(!session.ReconcileSpellbookRemovals(RemovalInputs(
                new RemovalParty { LeinnaMindBlankSlots = 1 }, held)).Applied, "prepared again, yet removed on return");
            outcome = session.ReconcileSpellbookRemovals(full);
            Expect(outcome.Applied && outcome.RemovedCastingIds.SequenceEqual(new[] { "cast-mb-leinna-imp" }),
                "a confirmed removal was not applied on return");
            Expect(session.Undo() && session.Undo() && session.Document.Castings.Count == 5, "Undo");
        }

        // P19
        private static void TestCurrentPartySafety(string root)
        {
            CastingWorkspaceInputs solo = PartyOf("unit-bard");
            string dir;
            var boundary = new CountingDispatchBoundary();
            CastingWorkspaceSession session = PartySession(root, "notices", PartyDocument(
                new[] { PartyCasting("cast-1", "unit-cleric", "unit-t1"), PartyCasting("cast-2", "unit-bard", "unit-bard") },
                new[] { "legacy-ban:unit-cleric" }), out dir, ExecutionProfile.CastAvailable, boundary);
            foreach (CastingApplyMode mode in new[] { CastingApplyMode.Ordinary, CastingApplyMode.ReadyCastsOnly })
            {
                WorkspaceApplyResult result = session.Apply(mode, "long", solo);
                Expect(!result.Allowed && result.ReviewReason == "import-notices-pending:1", mode + ": " + result.ReviewReason);
            }
            session = PartySession(root, "combat", CapitalDocument(), out dir, ExecutionProfile.CastAvailable, boundary);
            WorkspaceApplyResult combat = session.Apply(CastingApplyMode.ReadyCastsOnly, "long", new CastingWorkspaceInputs(
                solo.Snapshot, solo.ProviderOptions, solo.EffectsBySource, solo.Enhancements, null, null, true));
            Expect(!combat.Allowed && combat.ReviewReason == CastingExecutionPolicy.CombatActive, "combat: " + combat.ReviewReason);
            Expect(boundary.Submissions == 0, "a protected run was submitted");
        }

        private static void TestCurrentPartyText()
        {
            Expect(WorkspaceHeaderText.Hidden(40) == "40 hidden (outside party)" &&
                WorkspaceHeaderText.Describe("Long", 5, 5, 40).Contains("5 of 5"), "header");
            string status = WorkspaceFooterText.RunStatus("native-casting-enabled", "Long", 0, false, 0, 0, null, 0,
                hidden: 40);
            Expect(status == "Long has no castings for the current party. 40 hidden.", status);
            string root = Path.Combine(FindRepositoryRoot(), "src", "KingmakerBuffPlanner", "Localization");
            var english = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(root, "enGB.json")));
            var chinese = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(root, "zhCN.json")));
            foreach (var pair in english)
                if (pair.Key.StartsWith("party.", StringComparison.Ordinal))
                    Expect(chinese[pair.Key] != null && (string)chinese[pair.Key] != (string)pair.Value,
                        "not translated: " + pair.Key);
        }
    }
}
