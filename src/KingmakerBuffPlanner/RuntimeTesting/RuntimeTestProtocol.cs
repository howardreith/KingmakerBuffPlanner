using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace KingmakerBuffPlanner.RuntimeTesting
{
    internal static class RuntimeTestProtocol
    {
        internal const string ActivationFlag = "-kbpRuntimeTestRequest";

        // The advanced copy's own compatibility profile (mission batch 3,
        // section 5): the Gunslinger 0.0.136 installation its seed was
        // created under. The advanced copy loads only under it, and it only
        // with the advanced copy.
        internal const string AdvancedProfileId = "advanced-gunslinger-0136";

        internal const string EvidenceRoot = @"C:\Dev\KingmakerBuffPlannerLab\runtime-evidence";

        internal static RuntimeTestRequest TryRead(string[] arguments, out string rejection)
        {
            return TryReadWithinRoot(arguments, EvidenceRoot, out rejection);
        }

        internal static RuntimeTestRequest TryReadWithinRoot(
            string[] arguments,
            string evidenceRoot,
            out string rejection)
        {
            rejection = string.Empty;
            if (arguments == null) return null;

            int flagIndex = -1;
            for (int i = 0; i < arguments.Length; i++)
            {
                if (!string.Equals(arguments[i], ActivationFlag, StringComparison.Ordinal)) continue;
                if (flagIndex >= 0)
                {
                    rejection = "duplicate-activation-flag";
                    return null;
                }

                flagIndex = i;
            }

            if (flagIndex < 0) return null;
            if (flagIndex + 1 >= arguments.Length || string.IsNullOrWhiteSpace(arguments[flagIndex + 1]))
            {
                rejection = "missing-request-path";
                return null;
            }

            try
            {
                string requestPath = RequireDescendant(arguments[flagIndex + 1], evidenceRoot);
                if (!File.Exists(requestPath)) throw new InvalidDataException("request-file-missing");
                string json = File.ReadAllText(requestPath);
                RejectDuplicateProperties(json);
                var settings = new JsonSerializerSettings
                {
                    MissingMemberHandling = MissingMemberHandling.Error,
                    NullValueHandling = NullValueHandling.Include
                };
                RuntimeTestRequest request = JsonConvert.DeserializeObject<RuntimeTestRequest>(json, settings);
                Validate(request, requestPath, evidenceRoot);
                return request;
            }
            catch (Exception exception)
            {
                rejection = "invalid-request:" + exception.Message;
                return null;
            }
        }

        private static void Validate(
            RuntimeTestRequest request,
            string requestPath,
            string evidenceRoot)
        {
            if (request == null) throw new InvalidDataException("request-null");
            if (request.SchemaVersion != 1) throw new InvalidDataException("schema-version");
            if (!request.Enabled) throw new InvalidDataException("not-enabled");
            if (!IsSafeIdentifier(request.RunId)) throw new InvalidDataException("run-id");
            if (!IsSafeIdentifier(request.ProfileId) ||
                (request.ProfileId != "native-only" && request.ProfileId != "call-of-the-wild" &&
                 request.ProfileId != "human-reproduction" && request.ProfileId != "full-user" &&
                 request.ProfileId != AdvancedProfileId))
                throw new InvalidDataException("profile-id");
            if (!IsKnownScenario(request.Scenario))
                throw new InvalidDataException("scenario");
            if (!string.Equals(request.ExpectedModVersion, BuildInfo.Version, StringComparison.Ordinal))
                throw new InvalidDataException("version-mismatch");
            if (!string.Equals(request.ExpectedCommit, BuildInfo.Commit, StringComparison.Ordinal))
                throw new InvalidDataException("commit-mismatch");
            if (!IsSha256(request.ExpectedPackageSha256) || !IsSha256(request.ExpectedDllSha256))
                throw new InvalidDataException("expected-hash");
            if (request.TimeoutSeconds < 5 || request.TimeoutSeconds > 1800)
                throw new InvalidDataException("timeout");
            ValidateParameters(request);
            // A request that stages a save pair has had its family checked
            // against the profile; any other request under the advanced
            // profile has no advanced copy to run.
            if (request.ProfileId == AdvancedProfileId && !request.Parameters.ContainsKey("workingSaveName"))
                throw new InvalidDataException("advanced-profile-without-advanced-copy");
            if (request.ExpectedOptionalMods == null || request.ExpectedBlueprintGuids == null)
                throw new InvalidDataException("compatibility-expectations");
            if (request.ExpectedLoader != null &&
                (!IsSafeIdentifier(request.ExpectedLoader.LoaderId) ||
                 !IsExpectedAssembly(request.ExpectedLoader.UnityModManager) ||
                 !IsExpectedAssembly(request.ExpectedLoader.Harmony12) ||
                 !IsExpectedAssembly(request.ExpectedLoader.Harmony2)))
                throw new InvalidDataException("loader-expectation");
            foreach (RuntimeExpectedOptionalMod mod in request.ExpectedOptionalMods)
                if (mod == null || !IsSafeIdentifier(mod.UmmId) || !IsSafeIdentifier(mod.AssemblyName) ||
                    !IsSha256(mod.AssemblySha256) || string.IsNullOrWhiteSpace(mod.Version))
                    throw new InvalidDataException("optional-mod-expectation");
            foreach (string guid in request.ExpectedBlueprintGuids)
                if (!IsBlueprintGuid(guid)) throw new InvalidDataException("expected-blueprint-guid");
            if (new HashSet<string>(request.ExpectedBlueprintGuids, StringComparer.Ordinal).Count !=
                request.ExpectedBlueprintGuids.Count)
                throw new InvalidDataException("duplicate-expected-blueprint-guid");
            if ((request.ProfileId == "native-only" && request.ExpectedOptionalMods.Count != 0) ||
                (request.ProfileId == "call-of-the-wild" && request.ExpectedOptionalMods.Count != 1) ||
                (request.ProfileId == "human-reproduction" && request.ExpectedOptionalMods.Count != 3) ||
                (request.ProfileId == "full-user" && request.ExpectedOptionalMods.Count != 15) ||
                (request.ProfileId == AdvancedProfileId && request.ExpectedOptionalMods.Count != 15))
                throw new InvalidDataException("profile-mod-expectation");
            if ((request.ProfileId == "native-only" && request.ExpectedBlueprintGuids.Count != 0) ||
                (request.ProfileId == "call-of-the-wild" && request.ExpectedBlueprintGuids.Count < 3))
                throw new InvalidDataException("profile-blueprint-expectation");

            string evidence = RequireDescendant(request.EvidenceDirectory, evidenceRoot);
            if (!Directory.Exists(evidence)) throw new InvalidDataException("evidence-directory-missing");
            string requestDirectory = Path.GetDirectoryName(requestPath).TrimEnd('\\');
            if (!string.Equals(evidence, requestDirectory, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("request-evidence-mismatch");
            string resultPath = Path.Combine(evidence, "runtime-result.json");
            if (File.Exists(resultPath)) throw new InvalidDataException("run-id-reused");
        }

        private static string RequireDescendant(string path, string root)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
                throw new InvalidDataException("absolute-path-required");
            string fullRoot = Path.GetFullPath(root).TrimEnd('\\');
            string fullPath = Path.GetFullPath(path).TrimEnd('\\');
            if (!fullPath.StartsWith(fullRoot + "\\", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("path-outside-root");
            return fullPath;
        }

        private static bool IsSafeIdentifier(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 100) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                    !(c >= '0' && c <= '9') && c != '.' && c != '_' && c != '-') return false;
            }

            return true;
        }

        // "<width>x<height>", each 640..7680.
        internal static bool IsScreenSize(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string[] parts = value.Split('x');
            int width;
            int height;
            return parts.Length == 2 && parts[0].Length <= 4 && parts[1].Length <= 4 &&
                parts[0].All(char.IsDigit) && parts[1].All(char.IsDigit) &&
                int.TryParse(parts[0], out width) && int.TryParse(parts[1], out height) &&
                width >= 640 && width <= 7680 && height >= 480 && height <= 4320;
        }

        private static bool IsExpectedAssembly(RuntimeExpectedAssembly assembly)

        {

            return assembly != null && IsSha256(assembly.Sha256) && System.Version.TryParse(assembly.Version, out _);

        }


        private static bool IsSha256(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length != 64) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f')) return false;
            }
            return true;
        }

        private static bool IsBlueprintGuid(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 32) return false;
            foreach (char c in value)
                if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f')) return false;
            return true;
        }

        internal static bool IsCatalogScenario(string scenario)
        {
            return string.Equals(scenario, "native-buff-catalog", StringComparison.Ordinal) ||
                string.Equals(scenario, "final-no-save-core", StringComparison.Ordinal);
        }

        internal static bool IsUiScenario(string scenario)
        {
            return string.Equals(scenario, "ui-root-smoke", StringComparison.Ordinal) ||
                string.Equals(scenario, "live-ui-bootstrap", StringComparison.Ordinal);
        }

        internal static bool IsLiveUiScenario(string scenario)
        {
            return string.Equals(scenario, "live-ui-bootstrap", StringComparison.Ordinal) ||
                IsWorkspaceScenario(scenario);
        }

        internal static bool IsWorkspaceScenario(string scenario)
        {
            return string.Equals(scenario, "live-workspace-qual",
                StringComparison.Ordinal) ||
                IsReloadScenario(scenario) ||
                IsImportScenario(scenario) ||
                IsManualWorkspaceScenario(scenario) ||
                IsProbeScenario(scenario) ||
                IsInspectionScenario(scenario) ||
                IsQualificationScenario(scenario) ||
                IsClassicCastScenario(scenario) ||
                IsPhysicalWorkspaceScenario(scenario) ||
                IsRemovalScenario(scenario) || IsPartyScenario(scenario) ||
                IsNativeUiScenario(scenario) || IsHeroismFixtureScenario(scenario);
        }

        // Physical input in the casting-first workspace (mission batch 3,
        // section 10): the workspace opens through the physical planner
        // hotkey like live-workspace-qual; then search typing, the wheel, a
        // press target, a focus loss of the game window and Escape are all
        // delivered by the operating system's input, never by callbacks.
        // Nothing is authored, saved or cast. An optional expectedScreen
        // ("<width>x<height>") names the resolution the launcher requested.
        internal static bool IsPhysicalWorkspaceScenario(string scenario)
        {
            return string.Equals(scenario, "live-workspace-physical", StringComparison.Ordinal);
        }

        // The workspace scenario plus an in-game reload (mission section 8,
        // save/reload): after the saved close and reopen, the planner is
        // closed, the exact WORKING save is loaded again through the game's
        // own Game.LoadGame under the guarded read-only loader, and the
        // reopened planner must show the saved plan for the same campaign
        // with one event subscription, one HUD root and no casting run.
        internal static bool IsReloadScenario(string scenario)
        {
            return string.Equals(scenario, "live-workspace-reload", StringComparison.Ordinal);
        }

        // First-open import in game (mission section 11): before the first
        // open the host writes a classic plan for the loaded campaign from
        // live discovery; the first open must import it through the
        // production migration (never modifying it, archiving it byte-exact,
        // making nothing Ready on its own). No synthetic input; automation
        // family only.
        internal static bool IsImportScenario(string scenario)
        {
            return string.Equals(scenario, "live-workspace-import", StringComparison.Ordinal);
        }

        // Guarded casting qualification through the PRODUCTION path.
        // "live-cast-qual-select" selects the recipe and forecasts every
        // step projection without constructing any boundary;
        // "live-cast-qual" additionally requires the run-bound schema-3
        // allowance (qualificationAllowance parameter) naming exactly those
        // projections, and is the only other path that can submit casts.
        internal static bool IsQualificationScenario(string scenario)
        {
            return string.Equals(scenario, "live-cast-qual-select", StringComparison.Ordinal) ||
                IsCastingQualificationScenario(scenario);
        }

        internal static bool IsCastingQualificationScenario(string scenario)
        {
            return string.Equals(scenario, "live-cast-qual", StringComparison.Ordinal);
        }

        internal static bool IsHeroismFixtureScenario(string scenario)
        {
            return string.Equals(scenario, "live-heroism-fixture-prepare", StringComparison.Ordinal);
        }

        internal const int QualificationRunDeadlineSeconds = 240;

        // Final review C3: a live run is bounded by the launcher's own
        // TimeoutSeconds, counted from the game's start, less a margin in
        // which the host ends the run and publishes its result (a tenth of
        // the timeout, 10 to 45 seconds); the launcher's abort marker,
        // written at its own deadline, ends the run at once. Either stop is
        // taken before any further native submission (the host's terminal
        // shutdown). Null while the run may continue.
        internal const string AbortMarkerFileName = "abort.json";

        internal static int OverallDeadlineMarginSeconds(int timeoutSeconds)
        {
            return Math.Min(45, Math.Max(10, timeoutSeconds / 10));
        }

        internal static string RunStopReason(DateTime nowUtc, DateTime processStartUtc,
            int timeoutSeconds, bool abortMarkerPresent)
        {
            if (abortMarkerPresent) return "aborted-by-launcher";
            if (nowUtc >= processStartUtc.AddSeconds(
                    timeoutSeconds - OverallDeadlineMarginSeconds(timeoutSeconds)))
                return "overall-deadline";
            return null;
        }

        // Classic cast scenarios (mission batch 3, section 6): the Classic
        // planner, the default mode, authored through its own screen
        // controls. "live-classic-select" records the classic plan and its
        // digest and never executes; "live-classic-cast" additionally needs
        // the run-bound classic allowance and executes that exact plan once
        // through the HUD's routine entry under a single-use grant.
        internal static bool IsClassicCastScenario(string scenario)
        {
            return string.Equals(scenario, "live-classic-select", StringComparison.Ordinal) ||
                IsCastingClassicScenario(scenario);
        }

        internal static bool IsCastingClassicScenario(string scenario)
        {
            return string.Equals(scenario, "live-classic-cast", StringComparison.Ordinal);
        }

        internal const int ClassicRunDeadlineSeconds = 180;

        // Read-only inspection of a loaded campaign copy (the advanced-copy
        // family first; the automation fixture is its smoke test): opens the
        // workspace through the production path with zero synthetic input,
        // records campaign, roster, pools, providers, enhancements and live
        // effects, closes the workspace, and never authors or submits.
        internal static bool IsInspectionScenario(string scenario)
        {
            return string.Equals(scenario, "live-advanced-inspect", StringComparison.Ordinal);
        }

        // The advanced copy is inspected before anything casts on it: the
        // non-casting inspection, workspace and qualification-selection
        // scenarios may load it; a casting qualification may load it only
        // with its run-bound allowance (and the launcher first requires a
        // passing inspection of the same bound pair).
        internal static bool IsAdvancedFamilyScenario(string scenario)
        {
            return IsInspectionScenario(scenario) ||
                string.Equals(scenario, "live-workspace-qual", StringComparison.Ordinal) ||
                string.Equals(scenario, "live-cast-qual-select", StringComparison.Ordinal) ||
                IsManualWorkspaceScenario(scenario);
        }

        // Single-cast probe scenarios. BOTH request zero synthetic input and
        // open the workspace through the production path like the manual
        // scenario. "live-cast-probe-select" only discovers and records the
        // exact probe selection and projection identity; it never constructs
        // a dispatch boundary. "live-cast-probe" additionally requires the
        // owner's run-bound one-shot allowance (probeAllowance parameter)
        // and is the ONLY path that can submit a native cast.
        internal static bool IsProbeScenario(string scenario)
        {
            return string.Equals(scenario, "live-cast-probe-select", StringComparison.Ordinal) ||
                IsCastingProbeScenario(scenario);
        }

        internal static bool IsCastingProbeScenario(string scenario)
        {
            return string.Equals(scenario, "live-cast-probe", StringComparison.Ordinal);
        }

        // Workspace scenarios that must never request synthetic input.
        internal static bool IsNoInputWorkspaceScenario(string scenario)
        {
            return IsManualWorkspaceScenario(scenario) || IsProbeScenario(scenario) ||
                IsInspectionScenario(scenario) || IsQualificationScenario(scenario) ||
                IsImportScenario(scenario) || IsClassicCastScenario(scenario) ||
                IsRemovalScenario(scenario) || IsPartyScenario(scenario) ||
                IsNativeUiScenario(scenario) || IsHeroismFixtureScenario(scenario);
        }

        // Native UI finish (KBP_NATIVE_UI_FINISH_2026-10-10): the HUD panel,
        // the spellbook footer pair, the spell description, window switching,
        // nested Escape and the game log, with zero synthetic OS input. The
        // automation fixture only; the "facts" stage records the native
        // contracts and frames, the "qualify" stage also judges the planner's
        // native integration (NativeUiRecord). Nothing is cast: the session
        // lock refuses its one routine press.
        internal static bool IsNativeUiScenario(string scenario)
        {
            return string.Equals(scenario, "live-workspace-native-ui", StringComparison.Ordinal);
        }

        internal static readonly string[] NativeUiStages = { "facts", "qualify" };

        // 0.4.2 (B): the spellbook-removal reconciliation with zero synthetic
        // input, for a desktop where the game cannot take the foreground
        // (kbp042-removal-03/04: a console window held it and the physical
        // run refused to deliver). The automation fixture only: a cold Long
        // seed, the physical "removal" expectation's castings and native
        // book edits (the game's own RemoveSpell and spend), then the Long
        // routine pressed through the HUD's own routine entry while the
        // planner has never been opened, the planner opened through the
        // production path, its notice read and the planner closed. Nothing
        // is cast: the runtime-test session lock refuses the press.
        internal static bool IsRemovalScenario(string scenario)
        {
            return string.Equals(scenario, "live-workspace-removal", StringComparison.Ordinal);
        }

        // The open planner while members leave the party and return, without
        // synthetic input (PartyChangeRecord). The change is an in-memory
        // stand-in for a capital visit; nothing is cast and nothing is saved
        // to the game. Automation family only.
        internal static bool IsPartyScenario(string scenario)
        {
            return string.Equals(scenario, "live-workspace-party", StringComparison.Ordinal);
        }

        internal const int ProbeRunDeadlineSeconds = 60;
        // How long the probe waits for the world to run after closing the
        // planner, in elapsed time.
        internal const int ProbeWorldWaitSeconds = 30;

        // The supervised manual-inspection scenario (review H1): the full
        // guarded pipeline through the opened workspace, then a BOUNDED
        // human-hold phase with all synthetic input suppressed. It requires
        // an explicit manualHoldSeconds parameter; the host acknowledges
        // manual-ready only with the workspace open and no input requested,
        // and terminal outcomes are done-marker, stop-marker, or deadline
        // (which is never acceptance).
        internal static bool IsManualWorkspaceScenario(string scenario)
        {
            return string.Equals(scenario, "live-workspace-manual",
                StringComparison.Ordinal);
        }

        internal static bool IsManualRehearsal(
            System.Collections.Generic.IDictionary<string, object> parameters)
        {
            object raw;
            return parameters != null && parameters.TryGetValue("manualRehearsal", out raw) &&
                raw is bool && (bool)raw;
        }

        internal static int ReadManualHoldSeconds(
            System.Collections.Generic.IDictionary<string, object> parameters)
        {
            if (parameters == null ||
                !parameters.ContainsKey("manualHoldSeconds"))
                throw new InvalidDataException("manual-hold-seconds-missing");
            object raw = parameters["manualHoldSeconds"];
            // Range-check at full width BEFORE narrowing (review C3): an
            // out-of-range long must never wrap into an accepted int.
            long seconds;
            if (raw is int) seconds = (int)raw;
            else if (raw is long) seconds = (long)raw;
            else throw new InvalidDataException("manual-hold-seconds-invalid");
            if (seconds < MinimumManualHoldSeconds ||
                seconds > MaximumManualHoldSeconds)
                throw new InvalidDataException("manual-hold-seconds-range");
            return (int)seconds;
        }

        // The launcher's [ValidateRange(30, 1200)] on -ManualHoldSeconds is
        // the same contract; the reader enforces it independently.
        internal const int MinimumManualHoldSeconds = 30;
        internal const int MaximumManualHoldSeconds = 1200;

        internal static bool IsNativeUiProbeScenario(string scenario)
        {
            return string.Equals(scenario, "ui-native-contract-probe", StringComparison.Ordinal);
        }

        internal static bool IsPerformanceScenario(string scenario)
        {
            return string.Equals(scenario, "performance-probe", StringComparison.Ordinal);
        }

        internal static bool IsLaunchRenderDiagnosticScenario(string scenario)
        {
            return string.Equals(scenario, "launch-render-diagnostic", StringComparison.Ordinal);
        }

        internal static bool IsMenuInputDiagnosticScenario(string scenario)
        {
            return string.Equals(scenario, "menu-input-diagnostic", StringComparison.Ordinal);
        }

        internal static bool IsMenuDiagnosticScenario(string scenario)
        {
            return IsLaunchRenderDiagnosticScenario(scenario) ||
                IsMenuInputDiagnosticScenario(scenario);
        }

        private static bool IsKnownScenario(string scenario)
        {
            return string.Equals(scenario, "mod-load-smoke", StringComparison.Ordinal) ||
                IsCatalogScenario(scenario) || IsUiScenario(scenario) ||
                IsNativeUiProbeScenario(scenario) || IsPerformanceScenario(scenario) ||
                IsMenuDiagnosticScenario(scenario) ||
                IsWorkspaceScenario(scenario);
        }

        private static void ValidateParameters(RuntimeTestRequest request)
        {
            if (request.Parameters == null) throw new InvalidDataException("parameters");
            int localeFields = 0;
            foreach (string name in new[] { "acceptanceGameLocale", "acceptancePlannerLanguage" })
            {
                object value;
                if (!request.Parameters.TryGetValue(name, out value)) continue;
                if (!IsNativeUiScenario(request.Scenario) || !request.Parameters.ContainsKey("expectedScreen"))
                    throw new InvalidDataException("locale-requires-native-ui-display");
                string locale = value as string;
                if (locale != PlannerLanguage.English && locale != PlannerLanguage.Chinese)
                    throw new InvalidDataException("acceptance-locale");
                localeFields++;
            }
            bool hasHeroismCondition = request.Parameters.ContainsKey("heroismCondition");
            if (IsHeroismFixtureScenario(request.Scenario))
            {
                ValidateLiveSaveParameters(request, 10);
                if (request.ProfileId != "full-user" || (string)request.Parameters["workingSaveName"] != "KBP_AUTOMATION_WORKING")
                    throw new InvalidDataException("heroism-fixture-automation-full-user-only");
                string condition = hasHeroismCondition ? request.Parameters["heroismCondition"] as string : null;
                if (condition != "absent" && condition != "present")
                    throw new InvalidDataException("heroism-fixture-condition");
                return;
            }
            if (hasHeroismCondition) throw new InvalidDataException("heroism-condition-only-with-fixture-preparation");
            if (IsManualWorkspaceScenario(request.Scenario))
            {
                // The manual scenario carries the EXACT live-save contract
                // plus exactly one permitted extension, the bounded hold
                // (review I4): no early return may bypass the guarded save
                // validation.
                string[] manualExact =
                {
                    "workingSaveName", "workingFileName", "workingSha256",
                    "baselineSaveName", "baselineFileName", "baselineSha256",
                    "expectedGameName", "expectedGameId", "executionMode",
                    "manualHoldSeconds"
                };
                // Final review C5: a rehearsal of the manual session is
                // labelled in its own request (manualRehearsal: true).
                bool rehearsal = request.Parameters.ContainsKey("manualRehearsal");
                if (rehearsal && !IsManualRehearsal(request.Parameters))
                    throw new InvalidDataException("manual-rehearsal-invalid");
                int manualTotal = manualExact.Length + (rehearsal ? 1 : 0);
                if (request.Parameters.Count != manualTotal ||
                    manualExact.Any(name =>
                        !request.Parameters.ContainsKey(name)))
                    throw new InvalidDataException("manual-save-parameters");
                ValidateLiveSaveParameters(request, manualTotal);
                ReadManualHoldSeconds(request.Parameters);
                return;
            }
            if (request.Parameters.ContainsKey("manualHoldSeconds"))
                throw new InvalidDataException(
                    "manual-hold-seconds-only-with-manual-scenario");
            if (request.Parameters.ContainsKey("manualRehearsal"))
                throw new InvalidDataException(
                    "manual-rehearsal-only-with-manual-scenario");
            // The probe allowance exists only on the casting probe scenario
            // (never on selection-only or any other scenario), as a string
            // the host parses strictly against this run id.
            bool hasAllowance = request.Parameters.ContainsKey("probeAllowance");
            if (hasAllowance && !IsCastingProbeScenario(request.Scenario))
                throw new InvalidDataException("probe-allowance-only-with-casting-probe");
            bool hasQualification = request.Parameters.ContainsKey("qualificationAllowance");
            if (hasQualification && !IsCastingQualificationScenario(request.Scenario))
                throw new InvalidDataException("qualification-allowance-only-with-casting-qualification");
            bool hasRecipe = request.Parameters.ContainsKey("qualificationRecipe");
            if (hasRecipe && !IsQualificationScenario(request.Scenario))
                throw new InvalidDataException("qualification-recipe-only-with-qualification");
            // A requested screen size exists only on the physical scenario and
            // on the standard workspace scenario (the layout at another
            // resolution, without physical input).
            bool hasScreen = request.Parameters.ContainsKey("expectedScreen");
            bool screenScenario = IsPhysicalWorkspaceScenario(request.Scenario) ||
                IsNativeUiScenario(request.Scenario) ||
                string.Equals(request.Scenario, "live-workspace-qual", StringComparison.Ordinal);
            // The native UI stage exists only on the native UI scenario,
            // which always names it.
            bool hasNativeUiStage = request.Parameters.ContainsKey("nativeUiStage");
            if (hasNativeUiStage && !IsNativeUiScenario(request.Scenario))
                throw new InvalidDataException("native-ui-stage-only-with-native-ui");
            if (!hasNativeUiStage && IsNativeUiScenario(request.Scenario))
                throw new InvalidDataException("native-ui-stage-required");
            if (hasNativeUiStage)
            {
                string stage = request.Parameters["nativeUiStage"] as string;
                if (stage == null || Array.IndexOf(NativeUiStages, stage) < 0)
                    throw new InvalidDataException("native-ui-stage");
                if (hasScreen && !IsScreenSize(request.Parameters["expectedScreen"] as string))
                    throw new InvalidDataException("expected-screen");
                ValidateLiveSaveParameters(request, 10 + (hasScreen ? 1 : 0) + localeFields);
                if (!string.Equals((string)request.Parameters["workingSaveName"], "KBP_AUTOMATION_WORKING",
                        StringComparison.Ordinal))
                    throw new InvalidDataException("native-ui-automation-fixture-only");
                return;
            }
            if (hasScreen && !screenScenario)
                throw new InvalidDataException("expected-screen-only-with-workspace-display");
            if (IsPhysicalWorkspaceScenario(request.Scenario) || hasScreen)
            {
                if (hasScreen && !IsScreenSize(request.Parameters["expectedScreen"] as string))
                    throw new InvalidDataException("expected-screen");
                // The moon-run expectation exists only on the physical
                // scenario; the cast expectation carries the run-bound
                // casting-first allowance (r10 defect: an unlisted parameter
                // made the host reject every physical request at boot and
                // the launcher time out at the menu).
                bool hasExpectation = request.Parameters.ContainsKey("physicalExpectation");
                if (hasExpectation)
                {
                    if (!IsPhysicalWorkspaceScenario(request.Scenario))
                        throw new InvalidDataException("physical-expectation-only-with-physical");
                    string expectation = request.Parameters["physicalExpectation"] as string;
                    if (expectation == null || Array.IndexOf(PhysicalExpectations, expectation) < 0)
                        throw new InvalidDataException("physical-expectation");
                }
                bool hasCfAllowance = request.Parameters.ContainsKey("cfAllowance");
                if (hasCfAllowance)
                {
                    if (!IsPhysicalWorkspaceScenario(request.Scenario))
                        throw new InvalidDataException("cf-allowance-only-with-physical");
                    if (!(request.Parameters["cfAllowance"] is string))
                        throw new InvalidDataException("cf-allowance-type");
                    if (!hasExpectation || !string.Equals(
                            request.Parameters["physicalExpectation"] as string, "cast",
                            StringComparison.Ordinal))
                        throw new InvalidDataException("cf-allowance-only-with-cast-expectation");
                }
                // These optional schema tags make the launcher require its newer
                // observation records. They confer no input or casting authority.
                // A historical request without either tag keeps its old shape.
                bool hasSearchSchema = request.Parameters.ContainsKey("physicalSearchSchema");
                if (hasSearchSchema)
                {
                    if (!hasExpectation || !string.Equals(
                            request.Parameters["physicalExpectation"] as string, "select", StringComparison.Ordinal))
                        throw new InvalidDataException("physical-search-schema-only-with-select");
                    if (!(request.Parameters["physicalSearchSchema"] is long) ||
                        (long)request.Parameters["physicalSearchSchema"] != 2L)
                        throw new InvalidDataException("physical-search-schema");
                }
                bool hasSpellbookSchema = request.Parameters.ContainsKey("physicalSpellbookSchema");
                if (hasSpellbookSchema)
                {
                    if (!hasExpectation || !string.Equals(
                            request.Parameters["physicalExpectation"] as string, "spellbook", StringComparison.Ordinal))
                        throw new InvalidDataException("physical-spellbook-schema-only-with-spellbook");
                    if (!(request.Parameters["physicalSpellbookSchema"] is long) ||
                        (long)request.Parameters["physicalSpellbookSchema"] != 2L)
                        throw new InvalidDataException("physical-spellbook-schema");
                }
                ValidateLiveSaveParameters(request, 9 + (hasScreen ? 1 : 0) +
                    (hasExpectation ? 1 : 0) + (hasCfAllowance ? 1 : 0) +
                    (hasSearchSchema ? 1 : 0) + (hasSpellbookSchema ? 1 : 0));
                return;
            }
            // The classic allowance exists only on the classic cast scenario,
            // as a string the host parses strictly against this run id.
            bool hasClassic = request.Parameters.ContainsKey("classicAllowance");
            if (hasClassic && !IsCastingClassicScenario(request.Scenario))
                throw new InvalidDataException("classic-allowance-only-with-classic-cast");
            if (IsClassicCastScenario(request.Scenario))
            {
                if (hasClassic && !(request.Parameters["classicAllowance"] is string))
                    throw new InvalidDataException("classic-allowance-type");
                ValidateLiveSaveParameters(request, 9 + (hasClassic ? 1 : 0));
                return;
            }
            if (IsQualificationScenario(request.Scenario))
            {
                if (hasQualification && !(request.Parameters["qualificationAllowance"] is string))
                    throw new InvalidDataException("qualification-allowance-type");
                if (hasRecipe && !Execution.CastingQualificationRecipe.IsKnown(
                        request.Parameters["qualificationRecipe"] as string))
                    throw new InvalidDataException("qualification-recipe-unknown");
                ValidateLiveSaveParameters(request, 9 + (hasQualification ? 1 : 0) + (hasRecipe ? 1 : 0),
                    hasQualification);
                // The selection run never casts and stays instant (its
                // forecast does not depend on the mode); a casting run
                // executes in the mode its allowance approves, animated or
                // instant, and the host refuses any other.
                if (!IsCastingQualificationScenario(request.Scenario) &&
                    !string.Equals(request.Parameters["executionMode"] as string, "instant",
                        StringComparison.Ordinal))
                    throw new InvalidDataException("qualification-selection-instant-only");
                return;
            }
            if (IsProbeScenario(request.Scenario))
            {
                if (hasAllowance && !(request.Parameters["probeAllowance"] is string))
                    throw new InvalidDataException("probe-allowance-type");
                ValidateLiveSaveParameters(request, 9 + (hasAllowance ? 1 : 0));
                if (!string.Equals(request.Parameters["executionMode"] as string, "instant",
                        StringComparison.Ordinal))
                    throw new InvalidDataException("probe-execution-mode-instant-only");
                return;
            }
            if (IsPerformanceScenario(request.Scenario))
            {
                string[] performanceNames =
                {
                    "durationSeconds", "disableHudDiscovery", "minimumFramesPerSecond"
                };
                if (request.Parameters.Count != performanceNames.Length ||
                    performanceNames.Any(name => !request.Parameters.ContainsKey(name)))
                    throw new InvalidDataException("performance-parameters");
                int duration;
                double minimum;
                try
                {
                    duration = Convert.ToInt32(request.Parameters["durationSeconds"]);
                    minimum = Convert.ToDouble(request.Parameters["minimumFramesPerSecond"]);
                }
                catch (Exception exception)
                {
                    throw new InvalidDataException("performance-parameter-type", exception);
                }
                if (duration < 5 || duration > 60)
                    throw new InvalidDataException("performance-duration");
                if (double.IsNaN(minimum) || double.IsInfinity(minimum) || minimum < 0 || minimum > 240)
                    throw new InvalidDataException("performance-minimum-fps");
                if (!(request.Parameters["disableHudDiscovery"] is bool))
                    throw new InvalidDataException("performance-disable-hud-discovery");
                return;
            }
            if (!IsLiveUiScenario(request.Scenario))
            {
                if (request.Parameters.Count != 0) throw new InvalidDataException("parameters");
                return;
            }
            string[] automaticExact =
            {
                "workingSaveName", "workingFileName", "workingSha256",
                "baselineSaveName", "baselineFileName", "baselineSha256",
                "expectedGameName", "expectedGameId", "executionMode"
            };
            if (request.Parameters.Count != automaticExact.Length)
                throw new InvalidDataException("live-save-parameters");
            ValidateLiveSaveParameters(request, automaticExact.Length);
        }

        // Every physical expectation the launcher may send (its -PhysicalExpectation
        // ValidateSet, checked for parity by the tests). 0.4.2 defect
        // kbp042-removal-01: "removal" was added to the launcher and the host
        // but not here, so the host rejected the request at boot and the
        // launcher timed out at the main menu.
        internal static readonly string[] PhysicalExpectations =
            { "cast", "select", "problems", "spellbook", "combat", "authoring", "removal" };

        // The moon expectation the casting-first physical sequence judges
        // (problems and spellbook runs are routed before it): anything not
        // named here is the allowance-bound cast run.
        internal static string MoonExpectationFor(string physicalExpectation)
        {
            return physicalExpectation == "select" || physicalExpectation == "combat" ||
                physicalExpectation == "authoring" || physicalExpectation == "removal"
                ? physicalExpectation : "cast";
        }

        // The guarded live-save contract shared by every scenario that
        // stages the WORKING campaign (reviews I4): exact keys, required
        // names, real SHA-256 values, distinct files, and a valid mode.
        // allowanceBound: the request carries a run-bound casting allowance,
        // the only way a casting scenario may load the advanced copy.

        private static void ValidateLiveSaveParameters(
            RuntimeTestRequest request, int expectedTotal, bool allowanceBound = false)
        {
            string[] exact =
            {
                "workingSaveName", "workingFileName", "workingSha256",
                "baselineSaveName", "baselineFileName", "baselineSha256",
                "expectedGameName", "expectedGameId", "executionMode"
            };
            if (request.Parameters.Count != expectedTotal ||
                exact.Any(name => !request.Parameters.ContainsKey(name)))
                throw new InvalidDataException("live-save-parameters");
            foreach (string name in exact)
            {
                object raw = request.Parameters[name];
                string value = raw as string;
                if (string.IsNullOrWhiteSpace(value)) throw new InvalidDataException("live-save-parameter:" + name);
                if (name.EndsWith("Sha256", StringComparison.Ordinal) && !IsSha256(value))
                    throw new InvalidDataException("live-save-hash:" + name);
            }
            string workingName = (string)request.Parameters["workingSaveName"];
            string baselineName = (string)request.Parameters["baselineSaveName"];
            bool automation = workingName == "KBP_AUTOMATION_WORKING" &&
                baselineName == "KBP_AUTOMATION_BASELINE";
            bool advanced = workingName == "KBP_ADVANCED_WORKING" &&
                baselineName == "KBP_ADVANCED_BASELINE";
            // Exactly one sealed family, never a mixed pair.
            if (!automation && !advanced)
                throw new InvalidDataException("live-save-names");
            if (advanced && !IsAdvancedFamilyScenario(request.Scenario) &&
                !(allowanceBound && IsCastingQualificationScenario(request.Scenario)))
                throw new InvalidDataException("live-save-family-scenario");
            if (advanced != (request.ProfileId == AdvancedProfileId))
                throw new InvalidDataException("live-save-family-profile");
            if (string.Equals((string)request.Parameters["workingFileName"],
                (string)request.Parameters["baselineFileName"], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("live-save-files-not-distinct");
            string executionMode = (string)request.Parameters["executionMode"];
            if (executionMode != "animated" && executionMode != "instant")
                throw new InvalidDataException("live-execution-mode");
        }

        private static void RejectDuplicateProperties(string json)
        {
            var objectProperties = new Stack<HashSet<string>>();
            using (var reader = new JsonTextReader(new StringReader(json)))
            {
                while (reader.Read())
                {
                    if (reader.TokenType == JsonToken.StartObject)
                        objectProperties.Push(new HashSet<string>(StringComparer.Ordinal));
                    else if (reader.TokenType == JsonToken.PropertyName)
                    {
                        if (objectProperties.Count == 0 ||
                            !objectProperties.Peek().Add((string)reader.Value))
                            throw new InvalidDataException("duplicate-property");
                    }
                    else if (reader.TokenType == JsonToken.EndObject)
                    {
                        if (objectProperties.Count == 0) throw new InvalidDataException("malformed-object");
                        objectProperties.Pop();
                    }
                }
            }

            if (objectProperties.Count != 0) throw new InvalidDataException("malformed-object");
        }
    }

    internal sealed class RuntimeTestRequest
    {
        [JsonProperty("schemaVersion", Required = Required.Always, Order = 1)]
        public int SchemaVersion { get; set; }

        [JsonProperty("enabled", Required = Required.Always, Order = 2)]
        public bool Enabled { get; set; }

        [JsonProperty("runId", Required = Required.Always, Order = 3)]
        public string RunId { get; set; }

        [JsonProperty("scenario", Required = Required.Always, Order = 4)]
        public string Scenario { get; set; }

        [JsonProperty("profileId", Required = Required.Always, Order = 5)]
        public string ProfileId { get; set; }

        [JsonProperty("expectedModVersion", Required = Required.Always, Order = 6)]
        public string ExpectedModVersion { get; set; }

        [JsonProperty("expectedCommit", Required = Required.Always, Order = 7)]
        public string ExpectedCommit { get; set; }

        [JsonProperty("evidenceDirectory", Required = Required.Always, Order = 8)]
        public string EvidenceDirectory { get; set; }

        [JsonProperty("expectedPackageSha256", Required = Required.Always, Order = 9)]
        public string ExpectedPackageSha256 { get; set; }

        [JsonProperty("expectedDllSha256", Required = Required.Always, Order = 10)]
        public string ExpectedDllSha256 { get; set; }

        [JsonProperty("timeoutSeconds", Required = Required.Always, Order = 11)]
        public int TimeoutSeconds { get; set; }

        [JsonProperty("exitAfterCompletion", Required = Required.Always, Order = 12)]
        public bool ExitAfterCompletion { get; set; }

        [JsonProperty("expectedOptionalMods", Required = Required.Always, Order = 13)]
        public List<RuntimeExpectedOptionalMod> ExpectedOptionalMods { get; set; }

        [JsonProperty("expectedBlueprintGuids", Required = Required.Always, Order = 14)]
        public List<string> ExpectedBlueprintGuids { get; set; }

        [JsonProperty("parameters", Required = Required.Always, Order = 15)]
        public Dictionary<string, object> Parameters { get; set; }

        // The measured loader row the launcher selected; the launcher always sends it and the result reader requires it.
        [JsonProperty("expectedLoader", Order = 16)]
        public RuntimeExpectedLoader ExpectedLoader { get; set; }
    }

    internal sealed class RuntimeExpectedLoader
    {
        [JsonProperty("loaderId", Required = Required.Always, Order = 1)] public string LoaderId { get; set; }
        [JsonProperty("unityModManager", Required = Required.Always, Order = 2)] public RuntimeExpectedAssembly UnityModManager { get; set; }
        [JsonProperty("harmony12", Required = Required.Always, Order = 3)] public RuntimeExpectedAssembly Harmony12 { get; set; }
        [JsonProperty("harmony2", Required = Required.Always, Order = 4)] public RuntimeExpectedAssembly Harmony2 { get; set; }
    }

    internal sealed class RuntimeExpectedAssembly
    {
        [JsonProperty("version", Required = Required.Always, Order = 1)] public string Version { get; set; }
        [JsonProperty("sha256", Required = Required.Always, Order = 2)] public string Sha256 { get; set; }
    }

    internal sealed class RuntimeExpectedOptionalMod
    {
        [JsonProperty("ummId", Required = Required.Always, Order = 1)] public string UmmId { get; set; }
        [JsonProperty("version", Required = Required.Always, Order = 2)] public string Version { get; set; }
        [JsonProperty("assemblyName", Required = Required.Always, Order = 3)] public string AssemblyName { get; set; }
        [JsonProperty("assemblySha256", Required = Required.Always, Order = 4)] public string AssemblySha256 { get; set; }
    }
}
