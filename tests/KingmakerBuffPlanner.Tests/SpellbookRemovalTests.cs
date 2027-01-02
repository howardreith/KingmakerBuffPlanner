using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Effects;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.Planning;
using KingmakerBuffPlanner.RuntimeTesting;
using KingmakerBuffPlanner.UI;

namespace KingmakerBuffPlanner.Tests
{
    // 0.4.2 (B): removing a spell from a caster's prepared loadout retires
    // the saved castings that depend on it - and nothing else does. A
    // spontaneous caster who forgets a spell keeps its castings, blocked. Real authoring, compiler, gate, session, repository and
    // temporary files; only the native observations (the party snapshot
    // and the spellbook membership facts) are fixtures. The spell is the
    // vanilla Mind Blank (MindBlank df2a0ba6..., 0.4.1 catalogue export);
    // the owner's two stale records are reproduced as Felix's and Leinna's.
    internal static partial class Program
    {
        private const string MindBlankGuid = "df2a0ba6b6dcecf429cbb80a56fee5cf";
        private const string HeroismGuid = "5ab0d42fb68c9e34abae4921822b9d63";
        private static readonly AbilityKey MindBlankAbility = new AbilityKey(
            MindBlankGuid, string.Empty, 0, SourceKind.Spellbook, string.Empty);
        private static readonly AbilityKey ExtendedMindBlankAbility = new AbilityKey(
            MindBlankGuid, string.Empty, 8, SourceKind.Spellbook, string.Empty);
        private static readonly AbilityKey HeroismAbility = new AbilityKey(
            HeroismGuid, string.Empty, 0, SourceKind.Spellbook, string.Empty);
        private static readonly EffectExpression MindBlankEffect = new EffectLeafExpression(
            EffectKind.Buff, "mind-blank-buff", EffectTarget.CurrentTarget, "ContextActionApplyBuff",
            MindBlankGuid + "/0:ActionList/0:ContextActionApplyBuff");
        private static readonly EffectExpression HeroismEffect = new EffectLeafExpression(
            EffectKind.Buff, "heroism-buff", EffectTarget.CurrentTarget, "ContextActionApplyBuff",
            HeroismGuid + "/0:ActionList/0:ContextActionApplyBuff");
        private const string RemovalCampaign = "campaign:spellbook-removal";

        private static void RunSpellbookRemovalTests(string root)
        {
            Run("spellbook-removal-native-contract-2-1-7b", TestInstalledSpellbookMembershipContract);
            Run("spellbook-removal-compound-authoring-edit", TestRemoveCastingsCompoundEdit);
            Run("spellbook-removal-decision-table", TestSpellbookRemovalDecisionTable);
            Run("spellbook-removal-cold-load-hud-first", () => TestColdLoadHudFirstRemoval(root));
            Run("spellbook-removal-final-copy-unprepare", () => TestFinalCopyUnprepare(root));
            Run("spellbook-removal-one-of-two-copies-keeps", () => TestOneOfTwoCopiesKeeps(root));
            Run("spellbook-removal-spent-slot-keeps-across-reload", () => TestSpentSlotKeeps(root));
            Run("spellbook-removal-uncertainty-never-deletes", () => TestUncertaintyNeverDeletes(root));
            Run("spellbook-removal-known-spell-forgotten", () => TestKnownSpellForgotten(root));
            Run("spellbook-removal-variant-and-metamagic-identity", () => TestVariantMetamagicIdentity(root));
            Run("spellbook-removal-undo-idempotence-and-restart", () => TestUndoIdempotenceRestart(root));
            Run("spellbook-removal-save-failure-blocks-the-run", () => TestRemovalSaveFailure(root));
            Run("spellbook-removal-archive-failure-blocks-the-run", () => TestRemovalArchiveFailure(root));
            Run("spellbook-removal-archive-obligation-survives-recovery", () => TestRemovalArchiveObligationRecovery(root));
            Run("spellbook-removal-leaves-no-stale-problem-focus", () => TestRemovalProblemNavigation(root));
            Run("spellbook-removal-physical-judgement", TestPhysicalRemovalJudgement);
            Run("spellbook-removal-exact-launcher-request-admission", TestRemovalRequestAdmission);
            Run("spellbook-removal-request-routes-to-the-removal-press", TestRemovalRequestRouting);
            Run("spellbook-removal-no-input-scenario-judgement", TestRemovalScenarioJudgement);
            Run("spellbook-removal-no-input-scenario-admission-and-routing", TestRemovalScenarioAdmissionAndRouting);
            Run("spellbook-removal-live-phase-ids-are-isolated", TestLivePhaseIdsAreIsolated);
        }

        // kbp042-removal-01: the exact request the launcher serialized for the
        // first removal run (Fixtures/, byte-identical to the run's
        // runtime-request.json, SHA-256 ab541d58...), which the host rejected
        // at boot with "invalid-request:physical-expectation". Only the run
        // identity, evidence directory and build identity are rebound to
        // this test build; every parameter is the launcher's own. The
        // production reader (TryReadWithinRoot: JSON contract, duplicate
        // keys, scenario, live-save family, parameter count, allowance
        // rules, evidence binding) admits it, and every narrowing it
        // enforced before still holds for removal.
        private static void TestRemovalRequestAdmission()
        {
            string fixture = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "tests",
                "KingmakerBuffPlanner.Tests", "Fixtures", "kbp042-removal-01-runtime-request.json"));
            JObject launcher = JObject.Parse(fixture);
            JObject parameters = (JObject)launcher["parameters"];
            if ((string)launcher["scenario"] != "live-workspace-physical" ||
                (string)parameters["physicalExpectation"] != "removal" || parameters.Count != 10 ||
                parameters["cfAllowance"] != null || (string)parameters["workingSaveName"] != "KBP_AUTOMATION_WORKING")
                throw new InvalidOperationException("The fixture is not the launcher's removal request.");
            int serial = 0;
            Func<Action<JObject>, string> admit = mutation =>
            {
                serial++;
                string directory = Path.Combine(_protocolEvidenceRoot, "rm-admit-" + serial);
                Directory.CreateDirectory(directory);
                JObject request = (JObject)launcher.DeepClone();
                request["runId"] = "rm-admit-" + serial;
                request["evidenceDirectory"] = directory;
                request["expectedCommit"] = BuildInfo.Commit;
                request["expectedModVersion"] = BuildInfo.Version;
                if (mutation != null) mutation(request);
                string path = Path.Combine(directory, "runtime-request.json");
                File.WriteAllText(path, request.ToString());
                string rejection;
                RuntimeTestRequest read = ReadProtocol(
                    new[] { "Kingmaker.exe", RuntimeTestProtocol.ActivationFlag, path }, out rejection);
                if (read == null && rejection.Length == 0) throw new InvalidOperationException("No verdict.");
                return read == null ? rejection : string.Empty;
            };
            string accepted = admit(null);
            if (accepted.Length != 0)
                throw new InvalidOperationException("The launcher's removal request is rejected: " + accepted);
            var narrowed = new List<KeyValuePair<string, Action<JObject>>>();
            Action<string, Action<JObject>> refuse = (reason, mutation) =>
                narrowed.Add(new KeyValuePair<string, Action<JObject>>(reason, mutation));
            // The expectation exists only on the physical scenario: on the
            // display-bound qualification scenario it is named; on another
            // live scenario it is an unlisted parameter.
            refuse("invalid-request:physical-expectation-only-with-physical", r =>
                {
                    r["scenario"] = "live-workspace-qual";
                    r["parameters"]["expectedScreen"] = "1920x1080";
                });
            refuse("invalid-request:live-save-parameters", r => r["scenario"] = "live-workspace-qual");
            foreach (KeyValuePair<string, Action<JObject>> shape in new Dictionary<string, Action<JObject>>
            {
                // Unknown values stay rejected.
                { "invalid-request:physical-expectation", r => r["parameters"]["physicalExpectation"] = "remove" },
                { "invalid-request:scenario", r => r["scenario"] = "live-workspace-retrain" },
                // Removal casts nothing: a casting allowance is refused.
                { "invalid-request:cf-allowance-only-with-cast-expectation",
                    r => r["parameters"]["cfAllowance"] = "{}" },
                // The approved disposable family only, never another save.
                { "invalid-request:live-save-names",
                    r => r["parameters"]["workingSaveName"] = "Felix main campaign" },
                { "invalid-request:live-save-family-scenario", r =>
                    {
                        r["parameters"]["workingSaveName"] = "KBP_ADVANCED_WORKING";
                        r["parameters"]["baselineSaveName"] = "KBP_ADVANCED_BASELINE";
                    } },
                { "invalid-request:live-save-hash:workingSha256", r => r["parameters"]["workingSha256"] = "x" },
                { "invalid-request:live-save-files-not-distinct",
                    r => r["parameters"]["workingFileName"] = r["parameters"]["baselineFileName"] },
                // No smuggled parameter, none missing.
                { "invalid-request:live-save-parameters", r => r["parameters"]["removalSpell"] = "any" },
                // The loaded build must be the build the request names.
                { "invalid-request:commit-mismatch", r => r["expectedCommit"] = "0b4b5a084f15213f83c40b0190b5dfcae723445a" },
                { "invalid-request:profile-mod-expectation",
                    r => ((JArray)r["expectedOptionalMods"]).RemoveAt(0) }
            })
                narrowed.Add(shape);
            foreach (KeyValuePair<string, Action<JObject>> shape in narrowed)
            {
                string rejection = admit(shape.Value);
                if (rejection != shape.Key)
                    throw new InvalidOperationException("Removal admission did not refuse with " + shape.Key +
                        ": " + (rejection.Length == 0 ? "accepted" : rejection));
            }
            string missing = admit(r => ((JObject)r["parameters"]).Remove("executionMode"));
            if (missing != "invalid-request:live-save-parameters")
                throw new InvalidOperationException("A removal request without its execution mode was " +
                    (missing.Length == 0 ? "accepted" : missing));
            // An evidence directory that already holds a result is a reused run.
            string reused = admit(r => File.WriteAllText(Path.Combine((string)r["evidenceDirectory"],
                "runtime-result.json"), "{}"));
            if (reused != "invalid-request:run-id-reused")
                throw new InvalidOperationException("A reused removal run was " +
                    (reused.Length == 0 ? "accepted" : reused));
        }

        // The admitted request reaches the removal press and nothing else:
        // the moon expectation is "removal" (never the allowance-bound cast
        // run), the problems and spellbook routes do not claim it, the
        // Unity-bound host sends step 101 to the removal press and only the
        // cast branch arms a casting grant; the press edits the books through
        // the game's own RemoveSpell and spend and then presses the moon.
        private static void TestRemovalRequestRouting()
        {
            if (RuntimeTestProtocol.MoonExpectationFor("removal") != "removal" ||
                RuntimeTestProtocol.MoonExpectationFor("remove") != "cast" ||
                RuntimeTestProtocol.MoonExpectationFor("select") != "select")
                throw new InvalidOperationException("The removal expectation is not routed as removal.");
            string runtime = Path.Combine(FindRepositoryRoot(), "src", "KingmakerBuffPlanner", "RuntimeTesting");
            string host = File.ReadAllText(Path.Combine(runtime, "RuntimeTestHost.cs")).Replace("\r\n", "\n");
            string press = File.ReadAllText(Path.Combine(runtime, "RuntimeSpellbookRemovalHost.cs"))
                .Replace("\r\n", "\n");
            string problems = File.ReadAllText(Path.Combine(runtime, "RuntimeProblemNavigationHost.cs"));
            string spellbook = File.ReadAllText(Path.Combine(runtime, "RuntimeSpellbookEntryHost.cs"));
            if (problems.IndexOf("\"removal\"", StringComparison.Ordinal) >= 0 ||
                spellbook.IndexOf("\"removal\"", StringComparison.Ordinal) >= 0)
                throw new InvalidOperationException("Another physical route claims the removal expectation.");
            int castBranch = host.IndexOf("if (_physicalRecord.MoonExpectation == \"cast\")", StringComparison.Ordinal);
            int arm = host.IndexOf("ArmCastingFirstGrant(", StringComparison.Ordinal);
            int removalBranch = host.IndexOf("if (_physicalRecord.MoonExpectation == \"removal\")\n" +
                "                {\n                    _physicalStep = RemovalStartStep;", StringComparison.Ordinal);
            int dispatch = host.IndexOf("if (_physicalStep >= RemovalStartStep && _physicalStep < RemovalStartStep + 10)\n" +
                "                return UpdateRemovalPress(view, settled);", StringComparison.Ordinal);
            if (castBranch < 0 || arm < castBranch || removalBranch < arm || dispatch < 0 ||
                host.IndexOf("ArmCastingFirstGrant(", arm + 1, StringComparison.Ordinal) >= 0)
                throw new InvalidOperationException("The host does not route removal to its press, or a grant " +
                    "can be armed outside the cast branch.");
            int pressStart = press.IndexOf("private bool UpdateRemovalPress(", StringComparison.Ordinal);
            int prepareStart = press.IndexOf("private string PrepareRemoval(", StringComparison.Ordinal);
            int prepared = press.IndexOf("string failure = PrepareRemoval(campaign, inputs);", pressStart < 0 ? 0 : pressStart,
                StringComparison.Ordinal);
            int moon = press.IndexOf("return PressColdMoon();", pressStart < 0 ? 0 : pressStart, StringComparison.Ordinal);
            int remove = press.IndexOf("removalBook.RemoveSpell(removedSpell);", prepareStart < 0 ? 0 : prepareStart,
                StringComparison.Ordinal);
            int spend = press.IndexOf("spendable.SpendFromSpellbook();", prepareStart < 0 ? 0 : prepareStart,
                StringComparison.Ordinal);
            if (pressStart < 0 || prepareStart < pressStart || prepared < pressStart || moon < prepared ||
                moon > prepareStart || remove < prepareStart || spend < remove ||
                press.IndexOf("ArmCastingFirstGrant", StringComparison.Ordinal) >= 0 ||
                press.IndexOf("Memorize(", StringComparison.Ordinal) >= 0)
                throw new InvalidOperationException("The removal press does not remove, spend, then press.");
        }

        // live-workspace-removal (no synthetic input; kbp042-removal-03/04
        // could not take the foreground): the same removal evidence plus a
        // cold press refused by the lock with nothing run or opened, and the
        // planner closed again.
        private static PhysicalWorkspaceRecord GoodRemovalScenarioRecord()
        {
            var record = new PhysicalWorkspaceRecord
            {
                MoonExpectation = "removal", ColdSessionBeforeMoon = true, EditorNeverOpenedBeforeMoon = true,
                MoonRunStarted = false, MoonWorkspaceStayedClosed = true, RemovalWorkspaceClosed = true,
                MoonRefusal = "native-submission-disabled:runtime-test-session;Refused:Casting is locked."
            };
            record.SeedLongCastings.Add("seed-long-1");
            record.RemovalAuthored.AddRange(new[] { "rm-known-long", "rm-known-important", "rm-other-book",
                "rm-spent-important", "rm-unrelated-draft" });
            record.RemovalKnownCaster = "unit-tartuccio";
            record.RemovalSpentCaster = "unit-linzi";
            record.RemovalKnownBefore = true;
            record.RemovalKnownAfter = false;
            record.RemovalSpentSlotsBefore = 2;
            record.RemovalSpentSlotsAfter = 0;
            record.RemovalSpentKnownAfter = true;
            record.RemovalStatus = "Unchanged";
            record.RemovalDurable = true;
            record.RemovalFooter = string.Empty;
            record.RemovalForgottenAdmission = record.RemovalForgottenReadiness =
                record.RemovalForgottenImportantReadiness = "Blocked:spell-no-longer-known:unit-tartuccio";
            record.RemovalStored.AddRange(new[] { "seed-long-1", "rm-known-long", "rm-known-important", "rm-other-book", "rm-spent-important",
                "rm-unrelated-draft" });
            record.RemovalLongPlan.AddRange(new[] { "seed-long-1", "rm-known-long" });
            record.RemovalBlockerReadiness = "Draft:caster-not-chosen";
            record.RemovalIntentKept = true;
            record.RemovalIntentDiff = string.Empty;
            record.RemovalPoolsBefore = "unit-linzi|spellbook|book-linzi|spontaneous-1=0";
            record.RemovalPoolsAfter = record.RemovalPoolsBefore;
            return record;
        }

        private static void TestRemovalScenarioJudgement()
        {
            Func<PhysicalWorkspaceRecord> good = GoodRemovalScenarioRecord;
            if (good().RemovalScenarioViolations().Count != 0)
                throw new InvalidOperationException("A clean removal scenario was refused: " +
                    string.Join("|", good().RemovalScenarioViolations().ToArray()));
            var shapes = new Dictionary<string, Action<PhysicalWorkspaceRecord>>
            {
                { "moon:run-without-grant", r => r.MoonRunStarted = true },
                { "moon:not-refused-by-lock:persistence-failed:io", r => r.MoonRefusal = "persistence-failed:io" },
                { "moon:editor-opened", r => r.MoonWorkspaceStayedClosed = false },
                { "moon:not-cold:session=True;editor=False", r => r.EditorNeverOpenedBeforeMoon = false },
                { "moon:seed:long=0", r => { r.SeedLongCastings.Clear(); r.RemovalLongPlan.Clear(); } },
                { "removal:workspace-not-closed", r => r.RemovalWorkspaceClosed = false },
                { "removal:removed:rm-other-book",
                    r => r.RemovalRemoved.Add("rm-other-book") },
                { "removal:forgotten-admission:not-omitted", r => r.RemovalForgottenAdmission = "not-omitted" },
                { "removal:forgotten-important-reason:Ready:", r => r.RemovalForgottenImportantReadiness = "Ready:" },
                { "removal:notice:", r => r.RemovalNoticeShown = true },
                { "removal:notice-not-read", r => r.RemovalFooter = null },
                { "removal:resources-changed-by-press",
                    r => r.RemovalPoolsAfter = "unit-linzi|spellbook|book-linzi|spontaneous-1=1" }
            };
            foreach (KeyValuePair<string, Action<PhysicalWorkspaceRecord>> shape in shapes)
            {
                PhysicalWorkspaceRecord bad = good();
                shape.Value(bad);
                if (!bad.RemovalScenarioViolations().Contains(shape.Key))
                    throw new InvalidOperationException("Removal scenario judgement missed " + shape.Key + ": " +
                        string.Join("|", bad.RemovalScenarioViolations().ToArray()));
            }
        }

        // The scenario is a no-input workspace scenario on the automation
        // family only, admitted with exactly the live-save contract, never
        // with a physical expectation or a casting allowance; the host runs
        // the removal and the press before the planner ever opens, presses
        // through the HUD's own routine entry (never OS input) and reads the
        // notice in the opened planner.
        private static void TestRemovalScenarioAdmissionAndRouting()
        {
            const string scenario = "live-workspace-removal";
            if (!RuntimeTestProtocol.IsRemovalScenario(scenario) || !RuntimeTestProtocol.IsWorkspaceScenario(scenario) ||
                !RuntimeTestProtocol.IsNoInputWorkspaceScenario(scenario) ||
                RuntimeTestProtocol.IsPhysicalWorkspaceScenario(scenario) ||
                RuntimeTestProtocol.IsAdvancedFamilyScenario(scenario) ||
                RuntimeTestProtocol.IsCastingQualificationScenario(scenario))
                throw new InvalidOperationException("The removal scenario is classified wrongly.");
            JObject launcher = JObject.Parse(File.ReadAllText(Path.Combine(FindRepositoryRoot(), "tests",
                "KingmakerBuffPlanner.Tests", "Fixtures", "kbp042-removal-01-runtime-request.json")));
            int serial = 0;
            Func<Action<JObject>, string> admit = mutation =>
            {
                serial++;
                string directory = Path.Combine(_protocolEvidenceRoot, "rm-scenario-" + serial);
                Directory.CreateDirectory(directory);
                JObject request = (JObject)launcher.DeepClone();
                request["runId"] = "rm-scenario-" + serial;
                request["scenario"] = scenario;
                request["evidenceDirectory"] = directory;
                request["expectedCommit"] = BuildInfo.Commit;
                request["expectedModVersion"] = BuildInfo.Version;
                ((JObject)request["parameters"]).Remove("physicalExpectation");
                if (mutation != null) mutation(request);
                string path = Path.Combine(directory, "runtime-request.json");
                File.WriteAllText(path, request.ToString());
                string rejection;
                RuntimeTestRequest read = ReadProtocol(
                    new[] { "Kingmaker.exe", RuntimeTestProtocol.ActivationFlag, path }, out rejection);
                return read == null ? rejection : string.Empty;
            };
            string accepted = admit(null);
            if (accepted.Length != 0)
                throw new InvalidOperationException("The removal scenario request is rejected: " + accepted);
            var refused = new List<KeyValuePair<string, Action<JObject>>>
            {
                // No physical expectation and no casting allowance: both are
                // parameters outside its exact live-save contract.
                new KeyValuePair<string, Action<JObject>>("invalid-request:live-save-parameters",
                    r => r["parameters"]["physicalExpectation"] = "removal"),
                new KeyValuePair<string, Action<JObject>>("invalid-request:live-save-parameters",
                    r => r["parameters"]["cfAllowance"] = "{}"),
                new KeyValuePair<string, Action<JObject>>("invalid-request:live-save-family-scenario", r =>
                    {
                        r["parameters"]["workingSaveName"] = "KBP_ADVANCED_WORKING";
                        r["parameters"]["baselineSaveName"] = "KBP_ADVANCED_BASELINE";
                    }),
                new KeyValuePair<string, Action<JObject>>("invalid-request:live-save-names",
                    r => r["parameters"]["workingSaveName"] = "Felix main campaign")
            };
            foreach (KeyValuePair<string, Action<JObject>> shape in refused)
            {
                string rejection = admit(shape.Value);
                if (rejection != shape.Key)
                    throw new InvalidOperationException("Removal scenario admission did not refuse with " +
                        shape.Key + ": " + (rejection.Length == 0 ? "accepted" : rejection));
            }
            string runtime = Path.Combine(FindRepositoryRoot(), "src", "KingmakerBuffPlanner", "RuntimeTesting");
            string host = File.ReadAllText(Path.Combine(runtime, "RuntimeTestHost.cs")).Replace("\r\n", "\n");
            string press = File.ReadAllText(Path.Combine(runtime, "RuntimeSpellbookRemovalHost.cs"))
                .Replace("\r\n", "\n");
            int seed = host.IndexOf("if (RuntimeTestProtocol.IsImportScenario(_request.Scenario)) SeedClassicPlanForImport();",
                StringComparison.Ordinal);
            int beforeOpen = host.IndexOf("_liveUiPhase = RemovalScenarioPrePhase;", StringComparison.Ordinal);
            int open = host.IndexOf("_liveUiPhase = 22;", seed < 0 ? 0 : seed, StringComparison.Ordinal);
            if (seed < 0 || beforeOpen < seed || open < beforeOpen ||
                host.IndexOf("_liveUiPhase = RemovalScenarioOpenPhase;", StringComparison.Ordinal) < 0 ||
                host.IndexOf("return UpdateRemovalScenarioBeforeOpen();", StringComparison.Ordinal) < 0 ||
                host.IndexOf("return UpdateRemovalScenarioOpened();", StringComparison.Ordinal) < 0)
                throw new InvalidOperationException("The host does not route the removal scenario before the open.");
            int scenarioStart = press.IndexOf("private bool UpdateRemovalScenarioBeforeOpen()", StringComparison.Ordinal);
            int scenarioEnd = press.IndexOf("private static void AddRemovalFields(", StringComparison.Ordinal);
            string scenarioCode = scenarioStart < 0 || scenarioEnd < scenarioStart ? string.Empty
                : press.Substring(scenarioStart, scenarioEnd - scenarioStart);
            int prepare = scenarioCode.IndexOf("PrepareRemoval(campaign, inputs);", StringComparison.Ordinal);
            int routine = scenarioCode.IndexOf("BuffPlannerUiRoot.PressRoutineForRuntime(\"long\")", StringComparison.Ordinal);
            if (prepare < 0 || routine < prepare || scenarioCode.IndexOf("RequestPhysical(", StringComparison.Ordinal) >= 0 ||
                scenarioCode.IndexOf("PressColdMoon", StringComparison.Ordinal) >= 0 ||
                scenarioCode.IndexOf("ArmCastingFirstGrant", StringComparison.Ordinal) >= 0)
                throw new InvalidOperationException("The removal scenario does not prepare and then press through " +
                    "the routine entry without OS input.");
        }

        private static void TestLivePhaseIdsAreIsolated()
        {
            string runtime = Path.Combine(FindRepositoryRoot(), "src", "KingmakerBuffPlanner", "RuntimeTesting");
            string host = File.ReadAllText(Path.Combine(runtime, "RuntimeTestHost.cs")).Replace("\r\n", "\n");
            string removal = File.ReadAllText(Path.Combine(runtime, "RuntimeSpellbookRemovalHost.cs"))
                .Replace("\r\n", "\n");
            string native = File.ReadAllText(Path.Combine(runtime, "RuntimeNativeUiHost.cs"))
                .Replace("\r\n", "\n");
            var phases = new Dictionary<int, string>();
            string party = File.ReadAllText(Path.Combine(runtime, "RuntimePartyChangeHost.cs"));
            foreach (string source in new[] { host, removal, native, party })
            {
                foreach (System.Text.RegularExpressions.Match match in
                    System.Text.RegularExpressions.Regex.Matches(source,
                        @"private const int (?<name>[A-Za-z0-9]+Phase) = (?<value>[0-9]+);"))
                {
                    string name = match.Groups["name"].Value;
                    int value = int.Parse(match.Groups["value"].Value);
                    string existing;
                    if (phases.TryGetValue(value, out existing))
                        throw new InvalidOperationException("Live UI phase collision: " + existing + " and " +
                            name + " both use " + value + ".");
                    phases.Add(value, name);
                }
            }
            foreach (string required in new[]
            {
                "HoverScenarioPhase", "HoverReopenPhase", "RemovalScenarioPrePhase",
                "RemovalScenarioOpenPhase", "PartyScenarioPrePhase", "PartyScenarioOpenPhase",
                "NativeUiPrePhase", "NativeUiOpenPhase"
            })
                if (!phases.Values.Contains(required))
                    throw new InvalidOperationException("Named live UI phase is missing: " + required + ".");

            if (!System.Text.RegularExpressions.Regex.IsMatch(host,
                    @"_liveUiPhase == RemovalScenarioPrePhase &&\s*RuntimeTestProtocol\.IsRemovalScenario") ||
                !System.Text.RegularExpressions.Regex.IsMatch(host,
                    @"_liveUiPhase == RemovalScenarioOpenPhase &&\s*RuntimeTestProtocol\.IsRemovalScenario") ||
                !System.Text.RegularExpressions.Regex.IsMatch(host,
                    @"_liveUiPhase == PartyScenarioPrePhase &&\s*RuntimeTestProtocol\.IsPartyScenario") ||
                !System.Text.RegularExpressions.Regex.IsMatch(host,
                    @"_liveUiPhase == PartyScenarioOpenPhase &&\s*RuntimeTestProtocol\.IsPartyScenario") ||
                !System.Text.RegularExpressions.Regex.IsMatch(host,
                    @"_liveUiPhase == NativeUiPrePhase &&\s*RuntimeTestProtocol\.IsNativeUiScenario") ||
                !System.Text.RegularExpressions.Regex.IsMatch(host,
                    @"_liveUiPhase == NativeUiOpenPhase &&\s*RuntimeTestProtocol\.IsNativeUiScenario"))
                throw new InvalidOperationException("A partial-host phase dispatch is not scoped to its scenario.");
        }

        // The native "removal" run's Unity-free judgement: a selection press
        // (refused by the lock) whose reconciliation took nothing: the
        // natively forgotten spell's castings stay, blocked for that reason.
        private static void TestPhysicalRemovalJudgement()
        {
            Func<PhysicalWorkspaceRecord> good = () =>
            {
                PhysicalWorkspaceRecord record = SelectionPressRecord("removal");
                record.Acknowledged.AddRange(record.ExpectedCastingActions);
                record.GraphOverflow = true;
                record.GraphScrollBefore = 1f;
                record.GraphScrollAfter = 0.4f;
                record.InspectOpened = true;
                record.InspectClosedByEscape = true;
                record.DocumentSignatureBeforeBrowse = "castings=17;revision=1";
                record.DocumentSignatureAfterInspect = "castings=17;revision=1";
                WithVisibleDescription(record);
                record.RemovalAuthored.AddRange(new[] { "rm-known-long", "rm-known-important", "rm-other-book",
                    "rm-spent-important", "rm-unrelated-draft" });
                record.RemovalKnownCaster = "unit-linzi";
                record.RemovalSpentCaster = "unit-tartuccio";
                record.RemovalKnownBefore = true;
                record.RemovalKnownAfter = false;
                record.RemovalSpentSlotsBefore = 4;
                record.RemovalSpentSlotsAfter = 0;
                record.RemovalSpentKnownAfter = true;
                record.RemovalStatus = "Unchanged";
                record.RemovalDurable = true;
                record.RemovalFooter = string.Empty;
                record.RemovalForgottenAdmission = record.RemovalForgottenReadiness =
                    record.RemovalForgottenImportantReadiness = "Blocked:spell-no-longer-known:unit-linzi";
                record.RemovalStored.AddRange(record.SeedLongCastings.Concat(record.SeedImportantCastings)
                    .Concat(record.SeedShortCastings).Concat(new[] { "rm-known-long", "rm-known-important", "rm-other-book", "rm-spent-important",
                        "rm-unrelated-draft" }));
                record.RemovalLongPlan.AddRange(record.SeedLongCastings.Concat(new[] { "rm-known-long" }));
                record.RemovalBlockerReadiness = "Draft:caster-not-chosen";
                record.RemovalIntentKept = true;
                record.RemovalIntentDiff = string.Empty;
                record.RemovalPoolsBefore = "unit-linzi|spontaneous|1=0;unit-tartuccio|spontaneous|1=3";
                record.RemovalPoolsAfter = record.RemovalPoolsBefore;
                return record;
            };
            if (!good().ExpectedCastingActions.SequenceEqual(PhysicalWorkspaceRecord.CastingActions))
                throw new InvalidOperationException("The removal run requests gestures beyond the selection run's.");
            if (good().Violations().Count != 0)
                throw new InvalidOperationException("A clean removal run was refused: " +
                    string.Join("|", good().Violations().ToArray()));
            var shapes = new Dictionary<string, Action<PhysicalWorkspaceRecord>>
            {
                { "removal:authored:4", r => r.RemovalAuthored.RemoveAt(4) },
                { "removal:other-book-not-another-caster", r => r.RemovalSpentCaster = "unit-linzi" },
                { "removal:native-remove:True>True", r => r.RemovalKnownAfter = true },
                { "removal:native-spend:4>1;known=True", r => r.RemovalSpentSlotsAfter = 1 },
                { "removal:native-spend:4>0;known=False", r => r.RemovalSpentKnownAfter = false },
                { "removal:outcome:Applied;durable=True", r => r.RemovalStatus = "Applied" },
                { "removal:outcome:Unchanged;durable=False", r => r.RemovalDurable = false },
                // The other book's and the spent book's castings never go with it.
                { "removal:removed:rm-other-book",
                    r => r.RemovalRemoved.Add("rm-other-book") },
                { "removal:removed:rm-known-long", r => r.RemovalRemoved.Add("rm-known-long") },
                { "removal:archived", r => r.RemovalArchived = true },
                { "removal:notice:Removed 2", r => r.RemovalNotice = "Removed 2" },
                { "removal:forgotten-reason:Blocked:caster-not-capable:unit",
                    r => r.RemovalForgottenReadiness = "Blocked:caster-not-capable:unit" },
                { "removal:forgotten-admission:not-omitted", r => r.RemovalForgottenAdmission = "not-omitted" },
                { "removal:forgotten-important-reason:Ready:", r => r.RemovalForgottenImportantReadiness = "Ready:" },
                { "removal:notice:", r => r.RemovalNoticeShown = true },
                { "removal:notice-not-read", r => r.RemovalFooter = null },
                { "moon:not-refused-by-lock:none", r => r.MoonRefusal = null },
                // The ordinary run must have evaluated the forgotten casting too.
                { "removal:long-plan:seed-long-1", r => r.RemovalLongPlan.Remove("rm-known-long") },
                // The unrelated blocker is not waived.
                { "removal:blocker-waived:Ready:", r => r.RemovalBlockerReadiness = "Ready:" },
                { "removal:blocker-waived:absent", r => r.RemovalBlockerReadiness = "absent" },
                { "removal:intent-changed:changed:seed-important-1",
                    r => { r.RemovalIntentKept = false; r.RemovalIntentDiff = "changed:seed-important-1"; } },
                { "removal:resources-changed-by-press",
                    r => r.RemovalPoolsAfter = "unit-linzi|spontaneous|1=0;unit-tartuccio|spontaneous|1=2" }
            };
            foreach (KeyValuePair<string, Action<PhysicalWorkspaceRecord>> shape in shapes)
            {
                PhysicalWorkspaceRecord bad = good();
                shape.Value(bad);
                if (!bad.Violations().Contains(shape.Key))
                    throw new InvalidOperationException("Removal judgement missed " + shape.Key + ": " +
                        string.Join("|", bad.Violations().ToArray()));
            }
            // The stored plan after the press: a forgotten casting,
            // the spent casting or a cold seed missing.
            foreach (Action<PhysicalWorkspaceRecord> stored in new Action<PhysicalWorkspaceRecord>[]
                {
                    r => r.RemovalStored.Remove("rm-known-long"),
                    r => r.RemovalStored.Remove("rm-spent-important"),
                    r => r.RemovalStored.Remove("rm-other-book"),
                    r => r.RemovalStored.Remove("rm-unrelated-draft"),
                    r => r.RemovalStored.Remove("seed-short-3")
                })
            {
                PhysicalWorkspaceRecord bad = good();
                stored(bad);
                if (!bad.Violations().Any(value => value.StartsWith("removal:stored:", StringComparison.Ordinal)))
                    throw new InvalidOperationException("Removal judgement missed a stored-plan defect: " +
                        string.Join("|", bad.Violations().ToArray()));
            }
        }

        // ---- fixtures ---------------------------------------------------

        private static readonly string[] RemovalUnits =
            { "unit-felix", "unit-leinna", "unit-sayan", "unit-tias" };

        private static string MindBlankSource()
        {
            return EffectAggregateIdentity.For(MindBlankEffect, MindBlankAbility.Canonical);
        }

        private static string HeroismSource()
        {
            return EffectAggregateIdentity.For(HeroismEffect, HeroismAbility.Canonical);
        }

        private static PlannedCasting RemovalCasting(string id, string routine, AbilityKey ability,
            string caster, string book, string target)
        {
            string source = ability.BaseAbilityGuid == HeroismGuid ? HeroismSource() : MindBlankSource();
            return new PlannedCasting(id, routine, 0, source, ability, caster, book,
                CastingTargetMode.DirectTarget, target, null, null, null, null,
                ExistingEffectPolicy.SkipAlreadyActive, null, CastingAuthoringState.Ready, null);
        }

        // The owner's shape: Mind Blank by Felix and Leinna in Long (and one
        // of Leinna's in Important), an unrelated Heroism, and Sayan's own
        // Mind Blank (another caster's equivalent spell) in Short.
        private static CastingPlanDocument RemovalDocument(params PlannedCasting[] extra)
        {
            var castings = new List<PlannedCasting>
            {
                RemovalCasting("cast-mb-felix", "long", MindBlankAbility, "unit-felix", "book-felix", "unit-felix"),
                RemovalCasting("cast-heroism", "long", HeroismAbility, "unit-felix", "book-felix", "unit-tias"),
                RemovalCasting("cast-mb-leinna", "long", MindBlankAbility, "unit-leinna", "book-leinna", "unit-leinna"),
                RemovalCasting("cast-mb-leinna-imp", "important", MindBlankAbility, "unit-leinna", "book-leinna", "unit-tias"),
                RemovalCasting("cast-mb-sayan", "short", MindBlankAbility, "unit-sayan", "book-sayan", "unit-sayan")
            };
            castings.AddRange(extra);
            var ordered = new List<PlannedCasting>();
            foreach (string routine in new[] { "long", "important", "short" })
            {
                int order = 0;
                foreach (PlannedCasting casting in castings.Where(value => value.RoutineId == routine))
                    ordered.Add(PlannedCasting.WithOrder(casting, order++));
            }
            return new CastingPlanDocument(RemovalCampaign, new[]
            {
                new RoutineDefinition("long", "Long"), new RoutineDefinition("important", "Important"),
                new RoutineDefinition("short", "Short")
            }, ordered);
        }

        private static string RemovalDir(string root, string name, CastingPlanDocument document)
        {
            string dir = Path.Combine(root, "sbr-" + name);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            new CastingPlanRepository(dir).Save(CastingPlanProfile.FromDocument(document,
                UiProfile.Default(), ExecutionProfile.Default()));
            return dir;
        }

        private sealed class RemovalParty
        {
            public int FelixMindBlankSlots = 0;
            public bool FelixMindBlankAvailable = true;
            public int LeinnaMindBlankSlots = 0;
            public bool SayanKnowsMindBlank = true;
        }

        // The native snapshot discovery would build: prepared providers exist
        // only for memorized slots (spent ones included), a spontaneous one
        // for a known spell.
        private static CastingWorkspaceInputs RemovalInputs(RemovalParty party,
            PartySpellbookMembership membership, bool runActive = false, bool combat = false,
            bool omitFelixMindBlankProvider = false)
        {
            var units = RemovalUnits.Select(id => new UnitSnapshot(id, RemovalName(id), false,
                string.Empty, new TargetValidationSnapshot(true, true, true, true))).ToList();
            var pools = new List<ResourcePoolSnapshot>();
            var providers = new List<ProviderSnapshot>();
            var options = new List<ProviderPlanningOption>();
            var felixTokens = new List<ResourceTokenSnapshot>
            {
                new ResourceTokenSnapshot("4|0|0", HeroismAbility, 3, PreparedSlotKind.Common, true, true, null)
            };
            for (int index = 0; index < party.FelixMindBlankSlots; index++)
                felixTokens.Add(new ResourceTokenSnapshot("8|0|" + index, MindBlankAbility, 8,
                    PreparedSlotKind.Common, party.FelixMindBlankAvailable, true, null));
            string felixPool = "unit-felix|spellbook|book-felix|prepared";
            pools.Add(new ResourcePoolSnapshot(felixPool, ResourcePoolKind.PreparedSlots,
                felixTokens.Count, felixTokens.Count(token => token.Available), felixTokens));
            AddRemovalProvider(providers, options, "unit-felix", "book-felix", HeroismAbility, 3,
                felixPool, new[] { "4|0|0" }, "Heroism");
            if (party.FelixMindBlankSlots > 0 && !omitFelixMindBlankProvider)
                AddRemovalProvider(providers, options, "unit-felix", "book-felix", MindBlankAbility, 8,
                    felixPool, felixTokens.Where(token => token.SlottedAbility.Equals(MindBlankAbility))
                        .Select(token => token.TokenId).ToArray(), "Mind Blank");
            if (party.LeinnaMindBlankSlots > 0)
            {
                string leinnaPool = "unit-leinna|spellbook|book-leinna|prepared";
                var leinnaTokens = Enumerable.Range(0, party.LeinnaMindBlankSlots)
                    .Select(index => new ResourceTokenSnapshot("8|0|" + index, MindBlankAbility, 8,
                        PreparedSlotKind.Common, true, true, null)).ToList();
                pools.Add(new ResourcePoolSnapshot(leinnaPool, ResourcePoolKind.PreparedSlots,
                    leinnaTokens.Count, leinnaTokens.Count, leinnaTokens));
                AddRemovalProvider(providers, options, "unit-leinna", "book-leinna", MindBlankAbility, 8,
                    leinnaPool, leinnaTokens.Select(token => token.TokenId).ToArray(), "Mind Blank");
            }
            if (party.SayanKnowsMindBlank)
            {
                string sayanPool = "unit-sayan|spellbook|book-sayan|spontaneous-8";
                pools.Add(new ResourcePoolSnapshot(sayanPool, ResourcePoolKind.SpontaneousLevel, 3, 3, null));
                AddRemovalProvider(providers, options, "unit-sayan", "book-sayan", MindBlankAbility, 8,
                    sayanPool, null, "Mind Blank");
            }
            var effects = new Dictionary<string, EffectExpression>(StringComparer.Ordinal)
            {
                { MindBlankAbility.Canonical, MindBlankEffect }, { MindBlankSource(), MindBlankEffect },
                { ExtendedMindBlankAbility.Canonical, MindBlankEffect },
                { HeroismAbility.Canonical, HeroismEffect }, { HeroismSource(), HeroismEffect }
            };
            return new CastingWorkspaceInputs(new PartyProviderSnapshot(units, providers, pools),
                options, effects, new CastEnhancementSnapshot[0], null, null, combat, membership,
                runActive);
        }

        private static void AddRemovalProvider(List<ProviderSnapshot> providers,
            List<ProviderPlanningOption> options, string caster, string book, AbilityKey ability,
            int level, string pool, string[] tokens, string name)
        {
            var provider = new ProviderSnapshot(new ProviderKey(caster, book, ability,
                    "level-" + level + "|heighten-0"), name, level, pool, 1, tokens, null, 15, 150,
                string.Empty, string.Empty, name, 0, "Wizard");
            providers.Add(provider);
            options.Add(new ProviderPlanningOption(provider, RemovalUnits, new[] { caster }, 15, 150));
        }

        private static string RemovalName(string unitId)
        {
            switch (unitId)
            {
                case "unit-felix": return "Felix";
                case "unit-leinna": return "Leinna";
                case "unit-sayan": return "Sayan";
                default: return "Tias";
            }
        }

        private static KeyValuePair<string, int> Held(AbilityKey ability, int copies = 1)
        {
            return new KeyValuePair<string, int>(SpellbookMembershipFact.MemberKey(
                ability.BaseAbilityGuid, ability.MetamagicMask), copies);
        }

        private static SpellbookMembershipFact Book(string caster, string book,
            SpellbookMembershipKind kind, params KeyValuePair<string, int>[] members)
        {
            return new SpellbookMembershipFact(caster, book, kind,
                SpellbookMembershipStatus.Complete, string.Empty, members);
        }

        // Felix and Leinna have taken Mind Blank out of their prepared
        // loadouts; Sayan (spontaneous) still knows it.
        private static PartySpellbookMembership MindBlankRemoved(
            params KeyValuePair<string, int>[] felixExtra)
        {
            return new PartySpellbookMembership(true, null, new[]
            {
                Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared,
                    new[] { Held(HeroismAbility) }.Concat(felixExtra).ToArray()),
                Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared),
                Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
            }, new[] { new KeyValuePair<string, string>(MindBlankGuid, "Mind Blank") });
        }

        private static string[] CastingIds(CastingWorkspaceSession session)
        {
            return session.Document.Castings.Select(value => value.CastingId).ToArray();
        }

        // ---- tests -----------------------------------------------------

        // The membership facts rest on the installed 2.1.7b spellbook
        // contract (MVID-pinned): spending a slot only clears its
        // availability, memorizing sets the spell and marks the slot
        // unavailable until rest, forgetting clears the spell, and the
        // memorized-spell query never looks at availability. So a spent or
        // freshly memorized slot still holds its spell, and only a forget
        // (or replacement) makes the book stop holding it.
        private static void TestInstalledSpellbookMembershipContract()
        {
            string game = Environment.GetEnvironmentVariable("KBP_TEST_GAME_PATH");
            if (string.IsNullOrWhiteSpace(game)) throw new InvalidOperationException("KBP_TEST_GAME_PATH is missing.");
            Assembly assembly = Assembly.LoadFrom(Path.Combine(game, "Kingmaker_Data", "Managed",
                "Assembly-CSharp.dll"));
            Expect(assembly.ManifestModule.ModuleVersionId.ToString("D") ==
                "07fa1e4d-8618-41b3-9b8d-faa17d3b26f7",
                "Installed Assembly-CSharp is not the inspected 2.1.7b contract.");
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            Type spellbook = assembly.GetType("Kingmaker.UnitLogic.Spellbook", true);
            Type slot = assembly.GetType("Kingmaker.UnitLogic.SpellSlot", true);
            FieldInfo available = slot.GetField("Available", all);
            FieldInfo spell = slot.GetField("Spell", all);
            Expect(available != null && spell != null, "SpellSlot.Available/Spell changed.");
            MethodInfo spend = slot.GetMethod("Spend", all, null, Type.EmptyTypes, null);
            Expect(spend != null && StoresConstant(spend, available, 0x16) && !Stores(spend, spell),
                "SpellSlot.Spend no longer only clears availability.");
            // Clear clears the slot and its linked (opposition) slots through
            // ClearInternal, which sets Spell to null.
            MethodInfo clear = slot.GetMethod("Clear", all, null, Type.EmptyTypes, null);
            MethodInfo clearInternal = slot.GetMethod("ClearInternal", all, null, Type.EmptyTypes, null);
            Expect(clear != null && clearInternal != null && Calls(clear, clearInternal) &&
                StoresConstant(clearInternal, spell, 0x14),
                "SpellSlot.Clear no longer clears the memorized spell.");
            MethodInfo memorize = spellbook.GetMethods(all).Single(method => method.Name == "Memorize");
            Expect(Stores(memorize, spell) && StoresConstant(memorize, available, 0x16),
                "Spellbook.Memorize no longer sets the spell and defers availability to rest.");
            MethodInfo forget = spellbook.GetMethods(all).Single(method => method.Name == "ForgetMemorized");
            Expect(Calls(forget, clear), "Spellbook.ForgetMemorized no longer clears the slot.");
            List<MethodInfo> query = spellbook.GetMethods(all).Where(method =>
                method.Name == "GetAllMemorizedSpells").Concat(spellbook.GetNestedTypes(all)
                    .SelectMany(nested => nested.GetMethods(all))
                    .Where(method => method.Name.Contains("GetAllMemorizedSpells"))).ToList();
            Expect(query.Count >= 1 && query.All(method => !Loads(method, available)) &&
                query.Any(method => Loads(method, spell)),
                "GetAllMemorizedSpells no longer filters on the held spell alone.");
            foreach (string name in new[] { "GetKnownSpells", "GetCustomSpells", "GetSpecialSpells" })
                Expect(spellbook.GetMethod(name, all, null, new[] { typeof(int) }, null) != null,
                    "Spellbook." + name + "(int) changed.");
            Type loading = assembly.GetType("Kingmaker.EntitySystem.Persistence.LoadingProcess", true);
            Expect(loading.GetProperty("IsLoadingInProcess", all) != null &&
                loading.GetProperty("Instance", all) != null, "LoadingProcess state changed.");
        }

        private static IEnumerable<KeyValuePair<int, int>> FieldOperands(MethodBase method, byte opcode)
        {
            MethodBody body = method == null ? null : method.GetMethodBody();
            byte[] il = body == null ? new byte[0] : body.GetILAsByteArray();
            for (int index = 0; index + 4 < il.Length; index++)
                if (il[index] == opcode)
                    yield return new KeyValuePair<int, int>(index, BitConverter.ToInt32(il, index + 1));
        }

        private static bool Matches(MethodBase method, int token, MemberInfo member)
        {
            try
            {
                MemberInfo resolved = member is FieldInfo
                    ? (MemberInfo)method.Module.ResolveField(token, method.DeclaringType.GetGenericArguments(), null)
                    : method.Module.ResolveMethod(token, method.DeclaringType.GetGenericArguments(), null);
                return resolved != null && resolved.MetadataToken == member.MetadataToken &&
                    resolved.Module == member.Module;
            }
            catch (ArgumentException) { return false; }
        }

        private static bool Stores(MethodBase method, FieldInfo field)
        {
            return FieldOperands(method, 0x7D).Any(pair => Matches(method, pair.Value, field));
        }

        // stfld <field> immediately preceded by the given constant opcode
        // (ldc.i4.0 = 0x16 for false, ldnull = 0x14).
        private static bool StoresConstant(MethodBase method, FieldInfo field, byte constant)
        {
            byte[] il = method.GetMethodBody().GetILAsByteArray();
            return FieldOperands(method, 0x7D).Any(pair => pair.Key > 0 && il[pair.Key - 1] == constant &&
                Matches(method, pair.Value, field));
        }

        private static bool Loads(MethodBase method, FieldInfo field)
        {
            return FieldOperands(method, 0x7B).Any(pair => Matches(method, pair.Value, field));
        }

        private static bool Calls(MethodBase method, MethodInfo target)
        {
            return FieldOperands(method, 0x28).Concat(FieldOperands(method, 0x6F))
                .Any(pair => Matches(method, pair.Value, target));
        }

        private static void TestRemoveCastingsCompoundEdit()
        {
            var service = new CastingAuthoringService(RemovalDocument());
            int announcements = 0;
            service.DocumentChanged += (document, revision) => announcements++;
            AuthoringEditResult removed = service.RemoveCastings(
                new[] { "cast-mb-felix", "cast-mb-leinna-imp" }, null);
            Expect(removed.Applied && announcements == 1, "the batch was not one announced edit");
            Expect(service.Document.Castings.Select(value => value.CastingId).SequenceEqual(
                    new[] { "cast-heroism", "cast-mb-leinna", "cast-mb-sayan" }) &&
                service.Document.Castings.Single(value => value.CastingId == "cast-heroism").Order == 0 &&
                service.Document.Castings.Single(value => value.CastingId == "cast-mb-leinna").Order == 1,
                "unaffected castings lost their ids or relative order");
            Expect(service.Undo() && service.Document.Castings.Count == 5 && !service.CanUndo,
                "one Undo did not restore the whole batch");
            Expect(!service.RemoveCastings(new[] { "cast-mb-felix", "missing" }, null).Applied &&
                !service.RemoveCastings(new[] { "cast-mb-felix", "cast-mb-felix" }, null).Applied &&
                !service.RemoveCastings(new string[0], null).Applied &&
                service.Document.Castings.Count == 5 && !service.CanUndo,
                "an invalid batch changed the plan");
        }

        private static void TestSpellbookRemovalDecisionTable()
        {
            CastingPlanDocument document = RemovalDocument();
            SpellbookReconciliationDecision decision = SpellbookRemovalReconciliation.Decide(
                document, MindBlankRemoved(), null);
            Expect(decision.Removals.Select(value => value.CastingId).OrderBy(value => value)
                    .SequenceEqual(new[] { "cast-mb-felix", "cast-mb-leinna", "cast-mb-leinna-imp" }) &&
                decision.Removals.All(value => value.Reason == SpellbookRemovalReason.NoLongerPrepared),
                "the removed spell's castings were not exactly identified");
            Expect(decision.Kept["cast-mb-sayan"] == SpellbookRemovalReconciliation.StillMember &&
                decision.Kept["cast-heroism"] == SpellbookRemovalReconciliation.StillMember,
                "castings whose spell the book still holds are not kept as such");
            // Exact book: Felix's second book still holds Mind Blank; only the
            // casting bound to the book that dropped it goes.
            CastingPlanDocument twoBooks = RemovalDocument(RemovalCasting("cast-mb-felix-book2", "short",
                MindBlankAbility, "unit-felix", "book-felix-2", "unit-tias"));
            SpellbookReconciliationDecision byBook = SpellbookRemovalReconciliation.Decide(twoBooks,
                new PartySpellbookMembership(true, null, new[]
                {
                    Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared, Held(HeroismAbility)),
                    Book("unit-felix", "book-felix-2", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                    Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                    Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
                }), null);
            Expect(byBook.Removals.Select(value => value.CastingId).SequenceEqual(new[] { "cast-mb-felix" }) &&
                byBook.Kept["cast-mb-felix-book2"] == SpellbookRemovalReconciliation.StillMember,
                "the removal was not scoped to the exact book");
            Expect(SpellbookRemovalReconciliation.Decide(document, null, null).Removals.Count == 0 &&
                SpellbookRemovalReconciliation.Decide(document,
                    PartySpellbookMembership.Unstable("loading-in-process"), null).Removals.Count == 0,
                "an unknown or unstable read authorized a removal");
        }

        // The owner's case: the records were left stale by an earlier
        // release; the first HUD press after loading (planner never opened)
        // retires them before the gate, in one undoable, archived save.
        private static void TestColdLoadHudFirstRemoval(string root)
        {
            string dir = RemovalDir(root, "cold-load", RemovalDocument());
            var repository = new CastingPlanRepository(dir);
            string primary = repository.GetProfilePath(RemovalCampaign);
            byte[] before = File.ReadAllBytes(primary);
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            CastingWorkspaceInputs inputs = RemovalInputs(new RemovalParty(), MindBlankRemoved());
            WorkspaceApplyResult result = session.Apply(CastingApplyMode.Ordinary, "long", inputs);
            SpellbookReconciliationOutcome outcome = result.SpellbookReconciliation;
            Expect(outcome != null && outcome.Applied && outcome.Durable &&
                outcome.RemovedCastingIds.OrderBy(value => value).SequenceEqual(
                    new[] { "cast-mb-felix", "cast-mb-leinna", "cast-mb-leinna-imp" }),
                "the stale Mind Blank castings were not retired at the HUD boundary");
            Expect(outcome.Notice == "Removed 3 Mind Blank castings: no longer prepared in Felix's and " +
                    "Leinna's spellbooks. Undo available.", "unexpected notice: " + outcome.Notice);
            Expect(result.GateDecision != null && result.GateDecision.Allowed &&
                result.Projection != null && result.Projection.Converted &&
                result.Projection.CastingIds.SequenceEqual(new[] { "cast-heroism" }),
                "the gate did not see the reconciled plan: " + result.ReviewReason);
            Expect(CastingIds(session).SequenceEqual(new[] { "cast-heroism", "cast-mb-sayan" }),
                "the plan does not hold exactly the unaffected castings");
            var reloaded = new CastingWorkspaceSession(dir, RemovalCampaign);
            Expect(CastingIds(reloaded).SequenceEqual(new[] { "cast-heroism", "cast-mb-sayan" }),
                "the removal was not saved");
            Expect(session.SpellbookReconciliationArchivePath != null &&
                File.ReadAllBytes(session.SpellbookReconciliationArchivePath).SequenceEqual(before),
                "the pre-removal plan was not archived byte-exact");
            Expect(session.CanUndo && session.Undo() && session.Document.Castings.Count == 5 &&
                !session.CanUndo, "one Undo did not restore the three castings");
        }

        // A real final-copy unprepare: with the copy held nothing happens;
        // the observation after the edit removes Felix's records only.
        private static void TestFinalCopyUnprepare(string root)
        {
            string dir = RemovalDir(root, "final-copy", RemovalDocument());
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            var party = new RemovalParty { FelixMindBlankSlots = 1, LeinnaMindBlankSlots = 1 };
            var held = new PartySpellbookMembership(true, null, new[]
            {
                Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared, Held(HeroismAbility), Held(MindBlankAbility)),
                Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
            });
            SpellbookReconciliationOutcome first = session.ReconcileSpellbookRemovals(
                RemovalInputs(party, held));
            Expect(first.Status == SpellbookReconciliationStatus.Unchanged && !session.CanUndo,
                "a held spell's castings were touched");
            party.FelixMindBlankSlots = 0;
            var afterEdit = new PartySpellbookMembership(true, null, new[]
            {
                Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared, Held(HeroismAbility)),
                Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
            }, new[] { new KeyValuePair<string, string>(MindBlankGuid, "Mind Blank") });
            SpellbookReconciliationOutcome second = session.ReconcileSpellbookRemovals(
                RemovalInputs(party, afterEdit));
            Expect(second.Applied && second.RemovedCastingIds.SequenceEqual(new[] { "cast-mb-felix" }) &&
                second.Notice.StartsWith("Removed 1 Mind Blank casting: no longer prepared in Felix's spellbook.",
                    StringComparison.Ordinal),
                "the final-copy unprepare did not retire exactly Felix's casting: " + second.Notice);
            Expect(CastingIds(session).SequenceEqual(new[] { "cast-heroism", "cast-mb-leinna",
                "cast-mb-leinna-imp", "cast-mb-sayan" }), "another caster's records were touched");
        }

        private static void TestOneOfTwoCopiesKeeps(string root)
        {
            PlannedCasting second = RemovalCasting("cast-mb-felix-2", "long", MindBlankAbility,
                "unit-felix", "book-felix", "unit-tias");
            string dir = RemovalDir(root, "two-copies", RemovalDocument(second));
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            // Two copies were prepared; one was taken out, one remains.
            var party = new RemovalParty { FelixMindBlankSlots = 1, LeinnaMindBlankSlots = 1 };
            var membership = new PartySpellbookMembership(true, null, new[]
            {
                Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared, Held(HeroismAbility), Held(MindBlankAbility, 1)),
                Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
            });
            CastingWorkspaceInputs inputs = RemovalInputs(party, membership);
            SpellbookReconciliationOutcome outcome = session.ReconcileSpellbookRemovals(inputs);
            Expect(outcome.Status == SpellbookReconciliationStatus.Unchanged &&
                session.Document.Castings.Count == 6, "removing one of two copies deleted castings");
            ExplicitCastingPlan plan = new ExplicitCastingCompiler().Compile(session.Document,
                inputs.Snapshot, inputs.ProviderOptions, inputs.EffectsBySource, inputs.Enhancements,
                "long", null, false, null, true);
            ResolvedCasting a = plan.CastingById("cast-mb-felix");
            ResolvedCasting b = plan.CastingById("cast-mb-felix-2");
            Expect((a.Readiness == ResolvedCastingReadiness.Ready) != (b.Readiness == ResolvedCastingReadiness.Ready),
                "the remaining capacity was not recomputed to one Felix Mind Blank");
        }

        // Casting the last prepared slot spends it; the book still holds the
        // spell (the slot keeps it until rest), so the casting stays, also
        // after the plan is reloaded from disk.
        private static void TestSpentSlotKeeps(string root)
        {
            string dir = RemovalDir(root, "spent", RemovalDocument());
            var spent = new RemovalParty
            {
                FelixMindBlankSlots = 1, FelixMindBlankAvailable = false, LeinnaMindBlankSlots = 1
            };
            var membership = new PartySpellbookMembership(true, null, new[]
            {
                Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared, Held(HeroismAbility), Held(MindBlankAbility)),
                Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
            });
            for (int pass = 0; pass < 2; pass++)
            {
                var session = new CastingWorkspaceSession(dir, RemovalCampaign);
                WorkspaceApplyResult result = session.Apply(CastingApplyMode.Ordinary, "long",
                    RemovalInputs(spent, membership));
                Expect(result.SpellbookReconciliation.Status == SpellbookReconciliationStatus.Unchanged &&
                    session.Document.Castings.Count == 5,
                    "a spent slot was mistaken for a removal (pass " + pass + ")");
                Expect(!result.Allowed && result.BlockingCastings.Any(value =>
                        value.CastingId == "cast-mb-felix"),
                    "the spent casting did not block honestly (pass " + pass + ")");
            }
        }

        // None of these observations proves a removal: the plan, its file
        // and its Undo history stay exactly as they were.
        private static void TestUncertaintyNeverDeletes(string root)
        {
            var party = new RemovalParty();
            var cases = new List<KeyValuePair<string, CastingWorkspaceInputs>>
            {
                Case("membership-not-read", RemovalInputs(party, null)),
                Case("loading", RemovalInputs(party, PartySpellbookMembership.Unstable("loading-in-process"))),
                Case("run-in-progress", RemovalInputs(party, MindBlankRemoved(), runActive: true)),
                Case("combat", RemovalInputs(party, MindBlankRemoved(), combat: true)),
                Case("caster-absent", RemovalInputs(party, new PartySpellbookMembership(true, null, new[]
                {
                    Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
                }))),
                Case("caster-unavailable", RemovalInputs(party, Status(SpellbookMembershipStatus.CasterUnavailable,
                    "caster-dead-or-unconscious"))),
                Case("optional-mod-contracts-missing", RemovalInputs(party, Status(
                    SpellbookMembershipStatus.RoleNotProven, "optional-spellbook-contracts-incomplete"))),
                Case("book-unreadable", RemovalInputs(party, Status(SpellbookMembershipStatus.Unreadable,
                    "read-failed:NullReferenceException"))),
                // The spellbook (a service window) is open mid-edit: the
                // adapter's own reason; nothing is concluded until it closes.
                Case("spellbook-open-mid-edit", RemovalInputs(party,
                    PartySpellbookMembership.Unstable("native-service-window-open"))),
                // The mod that provides the spell is not loaded: the books
                // read completely without it, which proves nothing.
                Case("spell-mod-not-loaded", RemovalInputs(party, new PartySpellbookMembership(true, null,
                    MindBlankRemoved().Books, null, null, guid => guid != MindBlankGuid)))
            };
            int caseIndex = 0;
            foreach (KeyValuePair<string, CastingWorkspaceInputs> item in cases)
            {
                string dir = RemovalDir(root, "u" + caseIndex++, RemovalDocument());
                string primary = new CastingPlanRepository(dir).GetProfilePath(RemovalCampaign);
                byte[] bytes = File.ReadAllBytes(primary);
                var session = new CastingWorkspaceSession(dir, RemovalCampaign);
                WorkspaceApplyResult result = session.Apply(CastingApplyMode.Ordinary, "long", item.Value);
                Expect(!result.SpellbookReconciliation.Applied && session.Document.Castings.Count == 5 &&
                    !session.CanUndo && File.ReadAllBytes(primary).SequenceEqual(bytes),
                    item.Key + " deleted or rewrote castings");
            }
            // The classifier rejects a spell the book still holds: the casting
            // stays and blocks with its real reason (not a removal).
            string rejectedDir = RemovalDir(root, "u-rejected", RemovalDocument());
            var rejected = new CastingWorkspaceSession(rejectedDir, RemovalCampaign);
            var held = new PartySpellbookMembership(true, null, new[]
            {
                Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared, Held(HeroismAbility), Held(MindBlankAbility)),
                Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
            });
            WorkspaceApplyResult blocked = rejected.Apply(CastingApplyMode.Ordinary, "long",
                RemovalInputs(new RemovalParty { FelixMindBlankSlots = 1, LeinnaMindBlankSlots = 1 },
                    held, omitFelixMindBlankProvider: true));
            Expect(!blocked.SpellbookReconciliation.Applied && rejected.Document.Castings.Count == 5 &&
                blocked.BlockingCastings.Any(value => value.CastingId == "cast-mb-felix" &&
                    value.Reasons.Any(reason => reason.StartsWith("caster-not-capable", StringComparison.Ordinal))),
                "a classifier rejection was treated as a removal or not reported");
        }

        private static KeyValuePair<string, CastingWorkspaceInputs> Case(string name,
            CastingWorkspaceInputs inputs)
        {
            return new KeyValuePair<string, CastingWorkspaceInputs>(name, inputs);
        }

        private static PartySpellbookMembership Status(SpellbookMembershipStatus status, string reason)
        {
            return new PartySpellbookMembership(true, null, new[]
            {
                new SpellbookMembershipFact("unit-felix", "book-felix", SpellbookMembershipKind.Prepared,
                    status, reason, null),
                new SpellbookMembershipFact("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared,
                    status, reason, null),
                Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
            });
        }

        // A spontaneous caster's book: a known spell explicitly forgotten
        // (retraining) keeps its castings, blocked for that exact reason, until the
        // player changes or removes them.
        private static void TestKnownSpellForgotten(string root)
        {
            var party = new RemovalParty { FelixMindBlankSlots = 1, LeinnaMindBlankSlots = 1,
                SayanKnowsMindBlank = false };
            Func<bool, PartySpellbookMembership> books = known => new PartySpellbookMembership(true, null, new[]
            {
                Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared, Held(HeroismAbility), Held(MindBlankAbility)),
                Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                known ? Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
                    : Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known)
            }, new[] { new KeyValuePair<string, string>(MindBlankGuid, "Mind Blank") });
            CastingWorkspaceInputs forgotten = RemovalInputs(party, books(false));
            const string why = "no longer knows this spell";
            foreach (bool hudFirst in new[] { false, true })
            {
                string dir = RemovalDir(root, "forgotten-" + hudFirst, RemovalDocument());
                var boundary = new CountingDispatchBoundary();
                var session = new CastingWorkspaceSession(dir, RemovalCampaign, boundary);
                session.SetAvailabilityPolicy(ExecutionProfile.RequireFullPlan);
                string files = ProblemFiles(dir), intent = session.DocumentIntentSignature();
                session.SelectRoutine("short");
                if (!hudFirst)
                {
                    SpellbookReconciliationOutcome outcome = session.ReconcileSpellbookRemovals(forgotten);
                    Expect(!outcome.Applied && outcome.RemovedCastingIds.Count == 0 && string.IsNullOrEmpty(outcome.Notice),
                        "opening the planner removed a forgotten spell's casting: " + outcome.Notice);
                }
                WorkspaceApplyResult run = CastingRunPolicy.Apply(session, null, "short", forgotten);
                Expect(!run.Allowed && run.BlockingCastings.Count == 1 &&
                    run.BlockingCastings[0].CastingId == "cast-mb-sayan" && boundary.Submissions == 0,
                    "strict run: " + run.ReviewReason);
                Expect(run.BlockingCastings[0].Reasons.Select(WorkspaceReasonText.Describe)
                    .Any(value => value.Contains(why)), "reason: " + string.Join("; ",
                        run.BlockingCastings[0].Reasons.Select(WorkspaceReasonText.Describe).ToArray()));
                CastingGraphView view = session.BuildGraph(forgotten);
                Expect(view.RoutineCastingCount == 1 && view.RoutineHiddenCount == 0 && view.RoutineReadyCount == 0,
                    "the casting is not shown as a problem");
                Expect(session.DocumentIntentSignature() == intent && !session.CanUndo && ProblemFiles(dir) == files &&
                    session.SpellbookReconciliationArchivePath == null, "the saved plan was edited");
                // The other policy leaves it out with the same reason.
                WorkspaceApplyResult available = session.Apply(CastingApplyMode.ReadyCastsOnly, "short", forgotten);
                Expect(!available.Allowed && available.GateDecision.Omissions.Single().CastingId == "cast-mb-sayan" &&
                    boundary.Submissions == 0, "cast available: " + available.ReviewReason);
                // Reload, then the player's own repair or removal.
                var reopened = new CastingWorkspaceSession(dir, RemovalCampaign, boundary);
                PlannedCasting saved = reopened.Document.Castings.Single(value => value.CastingId == "cast-mb-sayan");
                Expect(saved.CasterUnitId == "unit-sayan" && saved.SpellbookGuid == "book-sayan", "silently rebound");
                reopened.SelectRoutine("short");
                reopened.SelectGraphBuff(MindBlankSource(), forgotten);
                reopened.FocusGraphCasting("cast-mb-sayan");
                reopened.BuildGraph(forgotten);
                if (hudFirst)
                {
                    Expect(reopened.RemoveFocusedCasting().Applied && reopened.Undo() &&
                        reopened.Document.Castings.Count == 5, "explicit removal and its Undo");
                    // Learned again: the same casting is simply ready.
                    var again = new RemovalParty { FelixMindBlankSlots = 1, LeinnaMindBlankSlots = 1 };
                    Expect(reopened.CompilePlan(RemovalInputs(again, books(true))).CastingById("cast-mb-sayan").Readiness ==
                        ResolvedCastingReadiness.Ready, "learning the spell again did not restore it");
                }
                else
                {
                    string felix = forgotten.ProviderOptions.First(value => value.Provider.Key.CasterUnitId == "unit-felix" &&
                        value.Provider.Key.Ability.Equals(MindBlankAbility)).Provider.Key.Canonical;
                    AuthoringEditResult repaired = reopened.SetFocusedProvider(felix, forgotten);
                    Expect(repaired.Applied && CastingRunPolicy.Apply(reopened, null, "short", forgotten).Allowed &&
                        boundary.LastProjection.CastingIds.SequenceEqual(new[] { "cast-mb-sayan" }),
                        "explicit repair: " + repaired.Reason);
                }
            }
        }

        private static void TestVariantMetamagicIdentity(string root)
        {
            PlannedCasting extended = RemovalCasting("cast-mb-felix-ext", "long", ExtendedMindBlankAbility,
                "unit-felix", "book-felix", "unit-tias");
            var variantAbility = new AbilityKey(MindBlankGuid, "mind-blank-variant-child", 0,
                SourceKind.Spellbook, string.Empty);
            PlannedCasting variant = new PlannedCasting("cast-mb-variant", "long", 0, MindBlankSource(),
                variantAbility, "unit-leinna", "book-leinna", CastingTargetMode.DirectTarget, "unit-tias",
                null, null, null, null, ExistingEffectPolicy.SkipAlreadyActive, null,
                CastingAuthoringState.Ready, null);
            string dir = RemovalDir(root, "identity", RemovalDocument(extended, variant));
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            // Felix keeps a plain Mind Blank but no longer the Extended one;
            // Leinna's book holds the parent the variant casting chooses from.
            var membership = new PartySpellbookMembership(true, null, new[]
            {
                Book("unit-felix", "book-felix", SpellbookMembershipKind.Prepared, Held(HeroismAbility), Held(MindBlankAbility)),
                Book("unit-leinna", "book-leinna", SpellbookMembershipKind.Prepared, Held(MindBlankAbility)),
                Book("unit-sayan", "book-sayan", SpellbookMembershipKind.Known, Held(MindBlankAbility))
            });
            SpellbookReconciliationOutcome outcome = session.ReconcileSpellbookRemovals(RemovalInputs(
                new RemovalParty { FelixMindBlankSlots = 1, LeinnaMindBlankSlots = 1 }, membership));
            Expect(outcome.Applied && outcome.RemovedCastingIds.SequenceEqual(new[] { "cast-mb-felix-ext" }),
                "metamagic or variant identity was not exact: " +
                string.Join(",", outcome.RemovedCastingIds.ToArray()));
            Expect(session.Document.Castings.Any(value => value.CastingId == "cast-mb-variant") &&
                session.Document.Castings.Any(value => value.CastingId == "cast-mb-felix"),
                "a held parent or plain copy lost its casting");
        }

        // Undo restores intent without an endless re-prune; repeated
        // identical observations do nothing; a later book edit is a new
        // observation; a restart re-observes the unchanged book.
        private static void TestUndoIdempotenceRestart(string root)
        {
            string dir = RemovalDir(root, "undo", RemovalDocument());
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            CastingWorkspaceInputs removed = RemovalInputs(new RemovalParty(), MindBlankRemoved());
            Expect(session.ReconcileSpellbookRemovals(removed).Applied, "the removal was not applied");
            SpellbookReconciliationOutcome again = session.ReconcileSpellbookRemovals(removed);
            Expect(again.Status == SpellbookReconciliationStatus.Unchanged &&
                CastingIds(session).SequenceEqual(new[] { "cast-heroism", "cast-mb-sayan" }),
                "a repeated observation edited again");
            Expect(session.Undo() && session.Document.Castings.Count == 5 &&
                session.SpellbookReconciliationNotice == null, "Undo did not restore intent and retire the notice");
            SpellbookReconciliationOutcome afterUndo = session.ReconcileSpellbookRemovals(removed);
            Expect(afterUndo.Status == SpellbookReconciliationStatus.Unchanged && !session.CanUndo &&
                afterUndo.Decision.Kept["cast-mb-felix"] == SpellbookRemovalReconciliation.UndoRestored,
                "Undo was immediately re-pruned by the same observation");
            WorkspaceApplyResult blocked = session.Apply(CastingApplyMode.Ordinary, "long", removed);
            Expect(!blocked.SpellbookReconciliation.Applied && session.Document.Castings.Count == 5 &&
                blocked.BlockingCastings.Any(value => value.CastingId == "cast-mb-felix"),
                "the restored castings did not stay (blocked) under the same observation");
            // A new deliberate edit of Felix's book (another spell prepared).
            CastingWorkspaceInputs edited = RemovalInputs(new RemovalParty(),
                MindBlankRemoved(Held(new AbilityKey("ffffffffffffffffffffffffffffffff", string.Empty, 0,
                    SourceKind.Spellbook, string.Empty))));
            SpellbookReconciliationOutcome reedit = session.ReconcileSpellbookRemovals(edited);
            Expect(reedit.Applied && reedit.RemovedCastingIds.SequenceEqual(new[] { "cast-mb-felix" }),
                "a later edit of the same book was not a new observation");
            Expect(session.Undo(), "the second removal was not undoable");
            // A restart is a new session: the unchanged books are observed
            // again and the restored (saved) records are retired again once.
            var restarted = new CastingWorkspaceSession(dir, RemovalCampaign);
            Expect(restarted.Document.Castings.Count == 5, "Undo was not saved");
            SpellbookReconciliationOutcome cold = restarted.ReconcileSpellbookRemovals(removed);
            Expect(cold.Applied && cold.RemovedCastingIds.Count == 3 &&
                restarted.ReconcileSpellbookRemovals(removed).Status ==
                    SpellbookReconciliationStatus.Unchanged, "restart behaviour was not one removal");
        }

        // A removal that cannot be saved stays in memory (and for recovery),
        // says so, and refuses the run; once storage heals it is saved.
        private static void TestRemovalSaveFailure(string root)
        {
            string dir = RemovalDir(root, "save-failure", RemovalDocument());
            string primary = new CastingPlanRepository(dir).GetProfilePath(RemovalCampaign);
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            CastingWorkspaceInputs inputs = RemovalInputs(new RemovalParty(), MindBlankRemoved());
            using (new FileStream(primary, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                WorkspaceApplyResult result = session.Apply(CastingApplyMode.Ordinary, "long", inputs);
                Expect(result.SpellbookReconciliation.Applied && !result.SpellbookReconciliation.Durable &&
                    result.SpellbookReconciliation.Notice.Contains("Not saved yet"),
                    "the unsaved removal was not reported as unsaved");
                Expect(!result.Allowed && result.ReviewReason.StartsWith("persistence-failed",
                        StringComparison.Ordinal) && result.Dispatch == null,
                    "a pruned but undurable plan reached the boundary: " + result.ReviewReason);
                Expect(session.CaptureRecovery().Document.Castings.Count == 2,
                    "the recovery handoff does not hold the removal");
            }
            Expect(session.RetryFailedSave(), "the healed storage did not take the removal");
            Expect(new CastingWorkspaceSession(dir, RemovalCampaign).Document.Castings.Count == 2,
                "the removal is not durable after the retry");
        }

        // Only the pre-removal archive fails (its name is taken by a
        // directory; the plan file itself stays writable): the archive
        // failure fails the save, so the plan on disk is unchanged and the
        // pruned plan never reaches the boundary; once the archive can be
        // written the retry archives the exact original and saves.
        private static void TestRemovalArchiveFailure(string root)
        {
            string dir = RemovalDir(root, "archive-failure", RemovalDocument());
            string primary = new CastingPlanRepository(dir).GetProfilePath(RemovalCampaign);
            byte[] original = File.ReadAllBytes(primary);
            string archive = Path.Combine(Path.GetDirectoryName(primary),
                Path.GetFileNameWithoutExtension(primary) + CastingPlanRepository.SpellbookRemovalArchiveLabel + ".orig");
            Directory.CreateDirectory(archive);
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            WorkspaceApplyResult result = session.Apply(CastingApplyMode.Ordinary, "long",
                RemovalInputs(new RemovalParty(), MindBlankRemoved()));
            Expect(result.SpellbookReconciliation.Applied && !result.SpellbookReconciliation.Durable &&
                !result.Allowed && result.ReviewReason.StartsWith("persistence-failed", StringComparison.Ordinal) &&
                result.Dispatch == null && File.ReadAllBytes(primary).SequenceEqual(original),
                "an unarchived removal was saved or reached the boundary: " + result.ReviewReason);
            Directory.Delete(archive);
            Expect(session.RetryFailedSave() && File.ReadAllBytes(archive).SequenceEqual(original) &&
                new CastingWorkspaceSession(dir, RemovalCampaign).Document.Castings.Count == 2,
                "the healed archive did not keep the exact original before the save");
        }

        // PR #7 review R1: the mandatory pre-removal archive is an obligation
        // of the intent, not of the session object. The archive fails (its
        // name is taken; the plan file stays writable), the session is torn
        // down through the production owner, and a REPLACEMENT session
        // adopts the intent from the recovery store while the obstruction
        // remains: it must not write the pruned plan without the archive,
        // must stay non-durable and must refuse native dispatch; once the
        // archive can be written, the retry archives the exact original
        // before the pruned plan becomes durable.
        private static void TestRemovalArchiveObligationRecovery(string root)
        {
            string dir = RemovalDir(root, "archive-recovery", RemovalDocument());
            string primary = new CastingPlanRepository(dir).GetProfilePath(RemovalCampaign);
            byte[] original = File.ReadAllBytes(primary);
            string archive = Path.Combine(Path.GetDirectoryName(primary),
                Path.GetFileNameWithoutExtension(primary) + CastingPlanRepository.SpellbookRemovalArchiveLabel + ".orig");
            Directory.CreateDirectory(archive);
            var store = new CastingWorkspaceRecoveryStore();
            var messages = new List<string>();
            Func<string, CastingWorkspaceSession> factory = id => store.Adopt(dir, id,
                pending => new CastingWorkspaceSession(dir, id, new DisabledCastingDispatchBoundary(), null, null, pending),
                () => new CastingWorkspaceSession(dir, id, new DisabledCastingDispatchBoundary()));
            var owner = new CastingSessionOwner(factory, store, messages.Add);
            CastingWorkspaceSession session;
            Expect(owner.Ensure(RemovalCampaign, out session) == null, "the owner refused the campaign");
            WorkspaceApplyResult first = session.Apply(CastingApplyMode.Ordinary, "long",
                RemovalInputs(new RemovalParty(), MindBlankRemoved()));
            Expect(first.SpellbookReconciliation.Applied && !first.SpellbookReconciliation.Durable &&
                !first.Allowed && File.ReadAllBytes(primary).SequenceEqual(original),
                "the unarchived removal was saved or allowed: " + first.ReviewReason);
            owner.Release("root-teardown");
            Expect(store.HasPending(dir, RemovalCampaign), "the unarchived intent was not handed to recovery");
            PendingSessionRecovery captured = store.Peek(dir, RemovalCampaign);
            Expect(captured.StorageRoot == dir && captured.CampaignId == RemovalCampaign &&
                captured.ArchiveObligations.SequenceEqual(new[] { CastingPlanRepository.SpellbookRemovalArchiveLabel }),
                "the captured intent does not carry its archive obligation: " +
                    string.Join(",", captured.ArchiveObligations.ToArray()));
            // An obligation this build cannot honour refuses the adoption and
            // keeps the only recoverable copy in its store.
            var foreignStore = new CastingWorkspaceRecoveryStore();
            foreignStore.Register(new PendingSessionRecovery(dir, RemovalCampaign, captured.Document,
                captured.UiSettings, captured.ExecutionSettings, captured.AutosaveStatus,
                new[] { ".pre-unknown-obligation" }));
            bool refused = false;
            try
            {
                foreignStore.Adopt(dir, RemovalCampaign,
                    pending => new CastingWorkspaceSession(dir, RemovalCampaign,
                        new DisabledCastingDispatchBoundary(), null, null, pending),
                    () => new CastingWorkspaceSession(dir, RemovalCampaign, new DisabledCastingDispatchBoundary()));
            }
            catch (ArgumentException) { refused = true; }
            Expect(refused && foreignStore.HasPending(dir, RemovalCampaign) &&
                File.ReadAllBytes(primary).SequenceEqual(original),
                "an unknown archive obligation was adopted or dropped");
            session = null;
            var replacement = new CastingSessionOwner(factory, store, messages.Add);
            CastingWorkspaceSession revived;
            Expect(replacement.Ensure(RemovalCampaign, out revived) == null, "the replacement owner refused");
            Expect(File.ReadAllBytes(primary).SequenceEqual(original),
                "recovery wrote the pruned plan without the mandatory archive");
            Expect(revived.PendingArchiveObligations.SequenceEqual(
                    new[] { CastingPlanRepository.SpellbookRemovalArchiveLabel }) && !store.HasPending(dir, RemovalCampaign),
                "the replacement session does not owe the archive");
            Expect(revived.Document.Castings.Count == 2 && revived.IsDirty &&
                revived.AutosaveStatus.StartsWith("save-failed", StringComparison.Ordinal),
                "the recovered unarchived intent looks durable: " + revived.AutosaveStatus);
            Expect(!revived.RetryFailedSave() && File.ReadAllBytes(primary).SequenceEqual(original),
                "a retry under the obstruction wrote without the archive");
            WorkspaceApplyResult blocked = revived.Apply(CastingApplyMode.Ordinary, "long",
                RemovalInputs(new RemovalParty(), MindBlankRemoved()));
            Expect(!blocked.Allowed && blocked.Dispatch == null &&
                blocked.ReviewReason.StartsWith("persistence-failed", StringComparison.Ordinal),
                "an undurable recovered plan was let through: " + blocked.ReviewReason);
            Directory.Delete(archive);
            Expect(revived.RetryFailedSave(), "the healed retry did not save");
            Expect(File.ReadAllBytes(archive).SequenceEqual(original),
                "the archive is not the exact original plan");
            Expect(new CastingWorkspaceSession(dir, RemovalCampaign).Document.Castings.Count == 2 &&
                !revived.IsDirty && revived.AutosaveStatus == "saved" && revived.PendingArchiveObligations.Count == 0,
                "the pruned plan is not durable after the archive");
        }

        // WP2A: a blocked run focused a stale Mind Blank casting ("Problem 1
        // of 3"); after the removal the problem state holds no stale focus
        // and an unrelated blocker still blocks normally.
        private static void TestRemovalProblemNavigation(string root)
        {
            PlannedCasting draft = new PlannedCasting("cast-draft", "long", 0, HeroismSource(),
                HeroismAbility, null, null, CastingTargetMode.DirectTarget, "unit-tias", null, null,
                null, null, ExistingEffectPolicy.SkipAlreadyActive, null, CastingAuthoringState.Draft, null);
            string dir = RemovalDir(root, "problems", RemovalDocument(draft));
            var session = new CastingWorkspaceSession(dir, RemovalCampaign);
            WorkspaceApplyResult before = session.Apply(CastingApplyMode.Ordinary, "long",
                RemovalInputs(new RemovalParty(), null));
            Expect(!before.Allowed && session.ProblemNavigation.Active &&
                session.ProblemNavigation.Count == 3, "the stale records did not block first");
            WorkspaceApplyResult after = session.Apply(CastingApplyMode.Ordinary, "long",
                RemovalInputs(new RemovalParty(), MindBlankRemoved()));
            Expect(after.SpellbookReconciliation.Applied && !after.Allowed &&
                after.BlockingCastings.Select(value => value.CastingId).SequenceEqual(new[] { "cast-draft" }),
                "the unrelated blocker did not still block alone");
            Expect(session.ProblemNavigation.Active && session.ProblemNavigation.Count == 1 &&
                session.ProblemNavigation.Current.CastingId == "cast-draft" &&
                session.Document.Castings.All(value => value.CastingId != "cast-mb-felix") &&
                (session.EditingFocusCastingId == null || session.EditingFocusCastingId == "cast-draft"),
                "a removed casting kept problem focus");
        }
    }
}
