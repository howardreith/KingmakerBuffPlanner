using System;
using System.Collections.Generic;
using System.Globalization;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Effects;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.UI
{
    // The game-world inputs one workspace refresh needs. In production these
    // come from the discovery/party/compatibility adapters; deterministic
    // fixtures supply them in integration tests. They are external game
    // boundaries, not substitutes for planner business services.
    public sealed class CastingWorkspaceInputs
    {
        private readonly Dictionary<string, string> _catalogSourceByAbility =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public CastingWorkspaceInputs(
            PartyProviderSnapshot snapshot,
            IEnumerable<ProviderPlanningOption> providerOptions,
            IReadOnlyDictionary<string, EffectExpression> effectsBySource,
            IEnumerable<CastEnhancementSnapshot> enhancements,
            IEnumerable<ICastingTargetingModifier> targetingModifiers = null,
            ActiveEffectSnapshot liveEffects = null,
            bool combatActive = false,
            PartySpellbookMembership spellbookMembership = null,
            bool runActive = false)
        {
            Snapshot = snapshot ?? throw new ArgumentNullException("snapshot");
            LiveEffects = liveEffects;
            CombatActive = combatActive;
            SpellbookMembership = spellbookMembership;
            RunActive = runActive;
            ProviderOptions = (providerOptions ?? new ProviderPlanningOption[0])
                .Where(value => value != null).ToList();
            EffectsBySource = effectsBySource ??
                throw new ArgumentNullException("effectsBySource");
            // Catalogue membership is semantic, while each provider keeps
            // its own expression and exact item identity. Discovery scans
            // identical item copies separately, so their expression objects
            // need not be the representative catalogue expression instance.
            foreach (ProviderPlanningOption option in ProviderOptions)
            {
                AbilityKey ability = option.Provider == null ? null : option.Provider.Key.Ability;
                if (ability == null || _catalogSourceByAbility.ContainsKey(ability.Canonical)) continue;
                EffectExpression expression;
                string sourceId = EffectsBySource.TryGetValue(ability.Canonical, out expression)
                    ? CatalogSourceIdentity.For(ability, expression) : null;
                _catalogSourceByAbility.Add(ability.Canonical,
                    sourceId != null && sourceId != ability.Canonical && EffectsBySource.ContainsKey(sourceId)
                        ? sourceId : null);
            }
            Enhancements = (enhancements ?? new CastEnhancementSnapshot[0])
                .Where(value => value != null).ToList();
            TargetingModifiers = (targetingModifiers ?? new ICastingTargetingModifier[0])
                .Where(value => value != null).ToList();
        }

        public PartyProviderSnapshot Snapshot { get; private set; }
        public IReadOnlyList<ProviderPlanningOption> ProviderOptions { get; private set; }
        public IReadOnlyDictionary<string, EffectExpression> EffectsBySource { get; private set; }
        internal string CatalogSourceFor(AbilityKey ability)
        {
            string sourceId;
            return ability != null && _catalogSourceByAbility.TryGetValue(ability.Canonical, out sourceId)
                ? sourceId : null;
        }

        internal bool IsAbilityKey(string key) { return _catalogSourceByAbility.ContainsKey(key); }

        internal bool InspectVariantInCatalogue(AbilityKey ability)
        {
            return ability != null && !string.IsNullOrEmpty(ability.VariantGuid) &&
                ProviderOptions.Any(option => option.Provider != null &&
                    option.Provider.InspectVariantInCatalogue && option.Provider.Key.Ability.Equals(ability));
        }

        public IReadOnlyList<CastEnhancementSnapshot> Enhancements { get; private set; }
        public IReadOnlyList<ICastingTargetingModifier> TargetingModifiers
        { get; private set; }
        // Live effects on the party (with instance detail in production);
        // null when unknown, which disables the live existing-effect skip.
        public ActiveEffectSnapshot LiveEffects { get; private set; }
        // WP4: the party is in combat now; every routine refuses globally.
        public bool CombatActive { get; private set; }
        // 0.4.2 (B): what each party spellbook holds, read natively with the
        // fresh discovery a run or an open uses; null when not read (render
        // refreshes), which never authorizes a removal.
        public PartySpellbookMembership SpellbookMembership { get; private set; }
        // A run is executing (its plan is immutable): no reconciliation.
        public bool RunActive { get; private set; }
    }

    // The boundary between the reviewed casting plan and native submission.
    // Production uses NativeCastingDispatchBoundary (the execution host runs
    // the exact projection through the existing executors); a runtime-test
    // session and the default constructor use DisabledCastingDispatchBoundary,
    // which records the attempted identity and refuses. Legacy expansion or
    // substitution paths never receive new-model intent.
    public interface ICastingDispatchBoundary
    {
        string DispositionReason { get; }

        // The boundary receives the EXACT approved projection (review K4):
        // a native adapter must execute these steps, identified by
        // projection.ProjectionId, never re-plan from the plan/decision.
        CastingDispatchOutcome Submit(
            ExplicitCastingPlan plan,
            CastingApplyDecision decision,
            string scopeRoutineId,
            ExplicitStepConversion projection);
    }

    public sealed class CastingDispatchOutcome
    {
        internal CastingDispatchOutcome(bool submitted, string reason,
            IReadOnlyList<string> castingIds)
        {
            Submitted = submitted;
            Reason = reason ?? string.Empty;
            CastingIds = castingIds;
        }

        public bool Submitted { get; private set; }
        public string Reason { get; private set; }
        public IReadOnlyList<string> CastingIds { get; private set; }
    }

    public sealed class DisabledCastingDispatchBoundary : ICastingDispatchBoundary
    {
        internal readonly List<string> RecordedSubmissions =
            new List<string>();
        internal ExplicitStepConversion LastProjection;
        private readonly string _reason;

        public DisabledCastingDispatchBoundary()
            : this(null)
        {
        }

        // A specific refusal (for example the runtime-test session lock);
        // the reason always starts with "native-submission-disabled".
        public DisabledCastingDispatchBoundary(string reason)
        {
            _reason = string.IsNullOrEmpty(reason) ||
                !reason.StartsWith("native-submission-disabled", StringComparison.Ordinal)
                    ? "native-submission-disabled:no-qualified-casting-first-executor"
                    : reason;
        }

        public string DispositionReason
        {
            get { return _reason; }
        }

        public CastingDispatchOutcome Submit(
            ExplicitCastingPlan plan,
            CastingApplyDecision decision,
            string scopeRoutineId,
            ExplicitStepConversion projection)
        {
            // Policy proof only: the exact reviewed identity is recorded and
            // refused. This is never a cast, never a gameplay result, and
            // never routes through a legacy expansion/substitution path.
            RecordedSubmissions.Add(
                (scopeRoutineId ?? "one-pass") + "|" +
                string.Join(",", decision.ExecutableCastingIds));
            LastProjection = projection;
            return new CastingDispatchOutcome(
                false, DispositionReason, decision.ExecutableCastingIds);
        }
    }

    // A locked runtime-test session's casting-first boundary: every
    // submission is refused with the session lock reason EXCEPT the one
    // execution an armed, allowance-bound grant approves (exactly its
    // routine, plan digest, execution mode and step budget; single use).
    // The grant is consulted at SUBMIT time, so a session that existed
    // before the harness armed the grant obeys it, and one created after a
    // disarm refuses again. The approved submission itself goes through
    // the production boundary built by the factory, never around it.
    public sealed class AllowanceBoundCastingDispatchBoundary : ICastingDispatchBoundary
    {
        internal readonly List<string> RecordedRefusals = new List<string>();
        private readonly Func<ICastingDispatchBoundary> _production;
        private readonly Func<string> _executionMode;

        public AllowanceBoundCastingDispatchBoundary(
            Func<ICastingDispatchBoundary> production, Func<string> executionMode)
        {
            if (production == null)
                throw new ArgumentNullException("production");
            if (executionMode == null)
                throw new ArgumentNullException("executionMode");
            _production = production;
            _executionMode = executionMode;
        }

        public string DispositionReason
        {
            get { return NativeCastingSessionPolicy.LockReason; }
        }

        public CastingDispatchOutcome Submit(
            ExplicitCastingPlan plan,
            CastingApplyDecision decision,
            string scopeRoutineId,
            ExplicitStepConversion projection)
        {
            string digest = Execution.CastingFirstPlanDigest.Of(scopeRoutineId, plan);
            string refusal;
            if (!NativeCastingSessionPolicy.TryConsumeCastingFirstGrant(scopeRoutineId, digest,
                    _executionMode(), decision == null ? 0 : decision.ExecutableCastingIds.Count,
                    out refusal))
            {
                string reason = NativeCastingSessionPolicy.LockReason + ":" + refusal;
                RecordedRefusals.Add((scopeRoutineId ?? "one-pass") + "|" + refusal);
                return new CastingDispatchOutcome(false, reason,
                    decision == null ? new string[0] : decision.ExecutableCastingIds);
            }
            return _production().Submit(plan, decision, scopeRoutineId, projection);
        }
    }

    public sealed class WorkspaceApplyResult
    {
        internal WorkspaceApplyResult(
            bool allowed,
            string reviewReason,
            CastingApplyDecision gateDecision,
            CastingDispatchOutcome dispatch,
            ExplicitStepConversion projection = null)
        {
            Allowed = allowed;
            ReviewReason = reviewReason ?? string.Empty;
            GateDecision = gateDecision;
            Dispatch = dispatch;
            Projection = projection;
        }

        // 0.4.2 (B): what the spellbook reconciliation did at this attempt's
        // boundary, before the gate saw the plan (never null after Apply).
        public SpellbookReconciliationOutcome SpellbookReconciliation { get; internal set; }

        // The exact executor steps an allowed decision projects to (one per
        // approved casting); null when the decision never reached
        // projection. Present even while native dispatch is disabled, so
        // the result can say precisely what WOULD run.
        public ExplicitStepConversion Projection { get; private set; }

        public bool Allowed { get; private set; }
        // Empty when the review coordinator permitted the submission.
        public string ReviewReason { get; private set; }
        public CastingApplyDecision GateDecision { get; private set; }
        public CastingDispatchOutcome Dispatch { get; private set; }
        public IReadOnlyList<CastingBlocker> BlockingCastings
        {
            get { return GateDecision == null ? (IReadOnlyList<CastingBlocker>)new CastingBlocker[0]
                : GateDecision.BlockingCastings; }
        }
    }

    // The primary casting-first workspace session: one connected controller
    // over the real authoring service (the only mutation authority), the
    // shared compiler/forecast/gate services, candidate persistence, and the
    // review coordinator. Browsing and previewing never mutate the document
    // and never approve anything; every mutation is an explicit command with
    // a disclosed scope and Undo; Apply routes through presented-plan review
    // (per routine, restorable across sessions) and preflight on the
    // caller's inputs before the injected dispatch boundary.
    public sealed partial class CastingWorkspaceSession
    {
        private readonly CastingPlanRepository _repository;
        private readonly CastingExecutionGate _gate = new CastingExecutionGate();
        private CastingWorkspaceInputs _lastInputs;
        private string _savedIntentSignature = string.Empty;
        private string _resolvedDraftKey = string.Empty;
        private string _draftProviderKey = string.Empty;
        private string _rememberedDirectRecipient = string.Empty;
        private readonly CastingForecastService _forecast =
            new CastingForecastService();
        private readonly CastingReviewCoordinator _review =
            new CastingReviewCoordinator();
        private readonly ICastingDispatchBoundary _dispatch;
        private readonly ExplicitCastingCompiler _compiler =
            new ExplicitCastingCompiler();
        private CastingAuthoringService _authoring;
        private CastingAuthoringService _calculationCacheAuthoring;
        private CastingWorkspaceInputs _calculationCacheInputs;
        private int _calculationCacheRevision = -1;
        private bool _calculationCacheStrictInstant;
        private readonly Dictionary<string, ExplicitCastingPlan> _compiledPlans =
            new Dictionary<string, ExplicitCastingPlan>(StringComparer.Ordinal);
        private CastingForecast _cachedOnePassForecast;
        internal int CompilationCountForRuntime { get; private set; }
        internal int ForecastCountForRuntime { get; private set; }
        private bool _submissionInFlight;
        // Player settings stored beside the document in the candidate
        // profile; loaded with it and written back by Save (never reset).
        private UiProfile _uiSettings = UiProfile.Default();
        private ExecutionProfile _executionSettings = ExecutionProfile.Default();
        private bool _availabilityMigrationPending;
        private bool _availabilityPolicyChosen;
        public string AvailabilityMigrationNotice { get; private set; }
        // Mutable only through InitializeReviewStore (ctor paths).
        private CastingReviewStore _reviewStore;

        public CastingWorkspaceSession(
            ProfileStorage storage, string campaignId,
            ICastingDispatchBoundary dispatchBoundary = null,
            IDictionary<string, CastGroupingKind> legacyGroupings = null,
            Func<ClassicPlanInMemory> legacyProfile = null,
            PendingSessionRecovery recovery = null,
            Func<bool> isRunActive = null)
        {
            _isRunActive = isRunActive;
            if (storage == null) throw new ArgumentNullException("storage");
            if (string.IsNullOrWhiteSpace(campaignId))
                throw new ArgumentException("Exact campaign ID is required.",
                    "campaignId");
            _repository = new CastingPlanRepository(storage);
            _storage = storage;
            _legacyGroupings = legacyGroupings;
            _legacyProfile = legacyProfile;
            _dispatch = dispatchBoundary ?? new DisabledCastingDispatchBoundary();
            CampaignId = campaignId;
            if (recovery != null)
            {
                // Review F1: adoption of a failed-flush intent. The
                // recovered document/settings are this session's own
                // authoritative state (the stored bytes may be stale or
                // unreadable — that is why the intent needed recovery), so
                // nothing is loaded from disk. The session then immediately
                // attempts to make the intent durable; until that succeeds
                // it stays honestly non-durable (dirty), never "Saved".
                if (!string.Equals(recovery.StorageRoot, storage.Root, StringComparison.Ordinal) ||
                    !string.Equals(recovery.CampaignId, campaignId, StringComparison.Ordinal))
                    throw new ArgumentException(
                        "The pending recovery belongs to a different storage or campaign.",
                        "recovery");
                _repository.ExpectContent(campaignId, recovery.SeenContent);
                LoadStatus = CastingPlanLoadStatus.Loaded;
                LoadWarning = string.Empty;
                if (recovery.Block != null)
                {
                    PersistenceBlocked = true;
                    LoadStatus = recovery.Block.LoadStatus;
                    LoadWarning = recovery.Block.LoadWarning;
                    StorageHold = recovery.Block.Hold;
                    LegacyImportBlocked = recovery.Block.LegacyImport;
                    LegacyImportBlockReason = recovery.Block.LegacyImportReason;
                }
                LoadSourcePath = _repository.GetProfilePath(campaignId);
                LastReloadNote = "recovered-pending:" + recovery.AutosaveStatus;
                ReplaceAuthoring(new CastingAuthoringService(recovery.Document));
                // PR #7 review R1: the archives the intent still owes are
                // restored before the first write below (the recovered
                // document is already normalized and pruned, so they cannot
                // be rediscovered from it).
                RestoreArchiveObligations(recovery.ArchiveObligations);
                _uiSettings = new UiProfile
                {
                    Scale = recovery.UiSettings.Scale,
                    Hotkey = recovery.UiSettings.Hotkey
                };
                _executionSettings = EnforcedSettings(recovery.ExecutionSettings);
                _executionModeChosen = recovery.ExecutionModeChosen;
                _availabilityPolicyChosen = recovery.AvailabilityPolicyChosen;
                RaiseCastingIdMark(_authoring.Document.Castings.Select(
                    value => value.CastingId));
                SelectedRoutineId = "long";
                InitializeReviewStore();
                _savedIntentSignature = string.Empty;
                PersistNow("recovery");
                return;
            }
            CastingPlanLoadResult loaded = _repository.Load(campaignId);
            LoadStatus = loaded.Status;
            LoadWarning = loaded.Warning;
            LoadSourcePath = loaded.SourcePath;
            StorageHold = loaded.Hold;
            switch (loaded.Status)
            {
                case CastingPlanLoadStatus.Loaded:
                case CastingPlanLoadStatus.RecoveredFromBackup:
                    ReplaceAuthoring(new CastingAuthoringService(
                        loaded.Profile.ToDocument()));
                    AdoptSettings(loaded.Profile);
                    NoteRetiredSemantics(loaded.Profile);
                    break;
                case CastingPlanLoadStatus.Absent:
                    // First open in this campaign: import the legacy
                    // (schema-5) plan through the migration boundary —
                    // exact original archived, legacy file untouched,
                    // candidate written and reopened — so the player's
                    // existing buffs are not silently lost (charter §7).
                    ReplaceAuthoring(new CastingAuthoringService(
                        MigrateLegacyOrEmpty(campaignId, legacyGroupings)));
                    break;
                default:
                    // Corrupt or unsupported candidate data is never
                    // overwritten by this session: editing starts from an
                    // empty in-memory document and saving stays refused
                    // until the operator resolves the stored bytes.
                    PersistenceBlocked = true;
                    ReplaceAuthoring(new CastingAuthoringService(NewDocument()));
                    break;
            }
            // The dirty baseline covers every load state — an absent or
            // blocked candidate starts exactly as clean as a loaded one.
            _savedIntentSignature = DocumentIntentSignature();
            // Everyday-use v1.2 §4: autosave IS persistence. Every
            // completed deliberate edit (the authoring service announces
            // exactly those, Undo included) is persisted immediately
            // through the existing atomic repository and campaign-bound
            // writer. Blocked or unreadable stored data keeps its existing
            // protection: the in-memory edit stays, the disk bytes stay,
            // and the failure is reported (never a silent default
            // overwrite, never "Saved" for an undurable revision).
            RaiseCastingIdMark(_authoring.Document.Castings.Select(value => value.CastingId));
            SelectedRoutineId = "long";
            InitializeReviewStore();
            LogLoad("open");
        }

        // Accepted review state from an earlier session: it authorizes only
        // contents whose digest still matches exactly. Shared by the normal
        // load path and recovery adoption (review F1).
        private void InitializeReviewStore()
        {
            _reviewStore = new CastingReviewStore(_storage);
            CastingReviewStoreLoad review = _reviewStore.Load(CampaignId);
            ReviewStoreWarning = review.Warning;
            foreach (KeyValuePair<string, string> pair in review.AcceptedDigests)
                _review.RestoreAccepted(pair.Key, pair.Value);
        }

        // Where this session's plan came from, in counts and reasons only.
        private void LogLoad(string cause)
        {
            _storage.Log("[KBP-STORAGE] loaded;cause=" + cause + ";source=" +
                _storage.Kind.ToString().ToLowerInvariant() + ";result=" + LoadStatus +
                ";castings=" + _authoring.Document.Castings.Count + ";hold=" + StorageHold +
                ";classicImport=" + (MigrationStatus.HasValue ? MigrationStatus.Value.ToString() : "not-attempted") + ".");
        }

        // v1.2 §4 persistence lifecycle (review R1/R2): ONE entry point
        // persists every completed deliberate change - document mutations
        // announced by the authoring service, the workflow's settings
        // changes, run-time flushes. There is no second revision counter
        // to suppress a later edit: each call persists the CURRENT
        // document+settings through the existing atomic repository, so a
        // settings save and a subsequent edit save can never collide.
        // Synchronous by design (discrete gestures); the last outcome is
        // recorded for the footer and the run durability barrier.
        private string _autosaveStatus;

        // Review R2: the ONE place the authoring service instance changes
        // (construction, reload, import). The previous instance's autosave
        // subscription is detached and the new instance's announcements
        // are connected exactly once, so a reload can never leave edits
        // unsaved, and no instance ever carries two subscriptions.
        private void ReplaceAuthoring(CastingAuthoringService replacement)
        {
            CancelClearPlan();
            if (replacement == null) throw new ArgumentNullException("replacement");
            // 0.4.2: every adopted document (load, reload, import, recovery)
            // carries class/fact abilities under their own catalogue
            // identity; the stored bytes are archived once before the next
            // write replaces them (SaveProfile).
            int migrated;
            CastingPlanDocument normalized = CastingSourceIdentityMigration.Normalize(
                replacement.Document, out migrated);
            if (migrated != 0)
            {
                replacement = new CastingAuthoringService(normalized);
                MigratedSourceIdentityCount += migrated;
                _sourceIdentityMigrationPending = true;
            }
            if (_authoring != null) _authoring.DocumentChanged -= OnDocumentChangedForAutosave;
            _authoring = replacement;
            _authoring.DocumentChanged += OnDocumentChangedForAutosave;
        }

        // Saved castings this session moved to their ability's own
        // catalogue identity (0.4.2), and whether the stored file still
        // awaits its one exact archive.
        public int MigratedSourceIdentityCount { get; private set; }
        private bool _sourceIdentityMigrationPending;
        public string SourceIdentityArchivePath { get; private set; }

        private void OnDocumentChangedForAutosave(CastingPlanDocument document, int revision)
        {
            CancelClearPlan();
            PersistNow("document");
        }

        private void AutosaveSettingsNow()
        {
            CancelClearPlan();
            PersistNow("settings");
        }

        // The single durability gate for a run (review R3): true when the
        // CURRENT authored intent is durable on disk (not dirty, and the
        // last persistence attempt did not fail or get refused).
        private bool IntentIsDurable
        {
            get
            {
                return !IsDirty && !SaveFailed && !SaveRefused;
            }
        }

        private bool SaveFailed
        {
            get
            {
                return _autosaveStatus != null &&
                    _autosaveStatus.StartsWith("save-failed", StringComparison.Ordinal);
            }
        }

        private bool SaveRefused
        {
            get
            {
                return _autosaveStatus != null &&
                    _autosaveStatus.StartsWith("save-refused", StringComparison.Ordinal);
            }
        }

        // WP3/WP4 (0.4.0): a loaded plan still carrying retired 0.3.0
        // semantics (required group recipients, combat/fallback choices).
        private bool _retiredSemanticsPending;

        // Required group recipients the loaded 0.3.0 plan stored; they no
        // longer constrain anything (archived, then dropped by the next save).
        public int RetiredGroupCoverageCount { get; private set; }
        // Where the exact pre-0.4.0 file was archived, once it was.
        public string RetiredSemanticsArchivePath { get; private set; }

        private void NoteRetiredSemantics(CastingPlanProfile profile)
        {
            RetiredGroupCoverageCount = profile == null ? 0 : profile.LegacyRequiredCoverageCount;
            _retiredSemanticsPending = RetiredGroupCoverageCount != 0 || (profile != null &&
                profile.Execution != null && profile.Execution.DiffersFromEnforcedPolicy);
        }

        // The one canonical write: archive retired semantics first, once. A
        // failed archive fails the save (the in-memory intent and the last
        // good file stay), so the 0.3.0 intent is never dropped unrecorded.
        private void SaveProfile()
        {
            if (_retiredSemanticsPending)
            {
                RetiredSemanticsArchivePath = _repository.ArchiveRetiredSemanticsOnce(CampaignId);
                _retiredSemanticsPending = false;
            }
            if (_sourceIdentityMigrationPending)
            {
                SourceIdentityArchivePath = _repository.ArchivePrimaryOnce(
                    CampaignId, CastingPlanRepository.SourceIdentityArchiveLabel);
                _sourceIdentityMigrationPending = false;
            }
            ArchiveBeforeSpellbookReconciliation();
            _repository.Save(CastingPlanProfile.FromDocument(
                _authoring.Document, _uiSettings, _executionSettings));
            _availabilityMigrationPending = false;
        }

        private void PersistNow(string cause)
        {
            if (PersistenceBlocked)
            {
                _autosaveStatus = "save-refused:stored-data-unresolved";
                return;
            }
            try
            {
                SaveProfile();
                _savedIntentSignature = DocumentIntentSignature();
                LoadStatus = CastingPlanLoadStatus.Loaded;
                LoadWarning = string.Empty;
                _autosaveStatus = "saved";
            }
            catch (Exception exception)
            {
                // The edit is kept in memory; the last good disk file is
                // untouched (the repository's atomic replace failed before
                // replacing anything). Never claim Saved.
                string reason = exception is InvalidDataException ? exception.Message : string.Empty;
                _autosaveStatus = reason == "refusing-to-overwrite-changed-primary" ? "save-refused:changed-on-disk"
                    : reason.StartsWith("refusing-to-save-held-plan", StringComparison.Ordinal) ? "save-refused:choose-plan"
                    : reason.StartsWith("profile-storage-unavailable", StringComparison.Ordinal) ? "save-refused:storage-unavailable"
                    : "save-failed:" + exception.GetType().Name;
                _storage.Log("[KBP-STORAGE] not saved;cause=" + cause + ";castings=" +
                    _authoring.Document.Castings.Count + ";reason=" + _autosaveStatus + ".");
            }
        }

        // One more persistence attempt after a failure (review addendum
        // §2): the footer's retry action and lifecycle flush paths use it.
        public bool RetryFailedSave()
        {
            if (!SaveFailed && !SaveRefused && !IsDirty) return true;
            PersistNow("retry");
            return IntentIsDurable;
        }

        // The explicit handoff of a non-durable intent to a recovery owner
        // (review F1): the LATEST document and settings, bound to this
        // session's own mod path and campaign, for a future session of the
        // exact same campaign to adopt. This is the ONLY way intent leaves
        // this session other than a successful save.
        public PendingSessionRecovery CaptureRecovery()
        {
            return new PendingSessionRecovery(_storage.Root, CampaignId,
                _authoring.Document, _uiSettings, _executionSettings,
                _autosaveStatus ?? AutosaveStatus, PendingArchiveObligations,
                _availabilityPolicyChosen, _executionModeChosen, _repository.SeenContent(CampaignId))
            {
                Block = !PersistenceBlocked || (!LegacyImportBlocked && StorageHold == PlanHold.None) ? null
                    : new PendingSessionBlock
                    {
                        LoadStatus = LoadStatus, LoadWarning = LoadWarning, Hold = StorageHold,
                        LegacyImport = LegacyImportBlocked, LegacyImportReason = LegacyImportBlockReason
                    }
            };
        }

        // The mandatory pre-write archives this session still owes, in the
        // order SaveProfile performs them (each flag clears only after its
        // archive was written and read back exact).
        public IReadOnlyList<string> PendingArchiveObligations
        {
            get
            {
                var labels = new List<string>();
                if (_retiredSemanticsPending) labels.Add(CastingPlanRepository.RetiredSemanticsArchiveLabel);
                if (_sourceIdentityMigrationPending) labels.Add(CastingPlanRepository.SourceIdentityArchiveLabel);
                if (_spellbookArchivePending) labels.Add(CastingPlanRepository.SpellbookRemovalArchiveLabel);
                return labels.AsReadOnly();
            }
        }

        // An obligation this build does not know cannot be honoured: the
        // adoption fails and the recovery entry stays in its store.
        private void RestoreArchiveObligations(IEnumerable<string> labels)
        {
            foreach (string label in labels ?? new string[0])
            {
                if (label == CastingPlanRepository.RetiredSemanticsArchiveLabel) _retiredSemanticsPending = true;
                else if (label == CastingPlanRepository.SourceIdentityArchiveLabel) _sourceIdentityMigrationPending = true;
                else if (label == CastingPlanRepository.SpellbookRemovalArchiveLabel) _spellbookArchivePending = true;
                else throw new ArgumentException("Unknown archive obligation in the recovered intent: " + label,
                    "recovery");
            }
        }

        // Passive save state for the footer (v1.2 §2): "saved" for the
        // durable current revision, otherwise the precise condition.
        public string AutosaveStatus
        {
            get
            {
                if (_availabilityMigrationPending && !SaveFailed && !SaveRefused) return "migration-pending";
                if (_autosaveStatus == "saved" && IsDirty) return "saving";
                return _autosaveStatus ?? (IsDirty ? "saving" : "saved");
            }
        }

        // What the footer shows, read on every refresh: a stored plan this
        // session refuses to overwrite (unreadable, newer, unresolved
        // import, a backup loaded over an unreadable primary) is "refused"
        // from the moment it is opened - not "saved" until an edit happens
        // to try a write - and an autosave failure shows as soon as it
        // happens.
        public string FooterSaveState
        {
            get
            {
                if (StorageHold == PlanHold.StorageUnavailable) return "save-refused:storage-unavailable";
                if (StorageHold != PlanHold.None) return "save-refused:choose-plan";
                if (LegacyImportBlocked) return "save-refused:legacy-import";
                if (SavesRefused) return "save-refused:stored-data-unresolved";
                return AutosaveStatus;
            }
        }

        // Persisted review state problems (unreadable file, failed write);
        // review then simply requires a fresh acceptance.
        public string ReviewStoreWarning { get; private set; }

        // Last review: whether the player changed the execution settings in
        // this session since they were last read from a plan (a merge into
        // castings added in the session writes them only then).
        private bool _executionModeChosen;

        private void AdoptSettings(CastingPlanProfile profile)
        {
            string chosenPolicy = _availabilityPolicyChosen ? AvailabilityPolicy : null;
            _executionModeChosen = false;
            _uiSettings = profile == null || profile.Ui == null
                ? UiProfile.Default()
                : new UiProfile { Scale = profile.Ui.Scale, Hotkey = profile.Ui.Hotkey };
            _executionSettings = profile == null || profile.Execution == null
                ? ExecutionProfile.Default()
                : EnforcedSettings(profile.Execution);
            bool legacy = profile != null &&
                (profile.FormatRevision ?? 0) < CastingPlanProfile.AvailabilityPolicyRevision;
            _availabilityMigrationPending = profile != null &&
                (legacy || (profile.Execution.AvailabilityPolicy != ExecutionProfile.CastAvailable &&
                            profile.Execution.AvailabilityPolicy != ExecutionProfile.RequireFullPlan));
            if (legacy)
            {
                _executionSettings.AvailabilityPolicy = chosenPolicy ?? ExecutionProfile.CastAvailable;
                AvailabilityMigrationNotice = PlannerText.Get("authoring.session.policy.migration");
            }
            else AvailabilityMigrationNotice = null;
        }

        // WP4: a stored 0.3.0 out-of-combat or animated-fallback choice is
        // read but never honoured; the next deliberate save writes the
        // enforced values (rotating the previous file into the backups).
        private ExecutionProfile EnforcedSettings(ExecutionProfile stored)
        {
            LegacyExecutionPreferencesOverridden = stored.DiffersFromEnforcedPolicy;
            return stored.WithEnforcedPolicy();
        }

        // Whether the loaded plan carried a 0.3.0 combat/fallback preference
        // that the enforced 0.4.0 policy overrides.
        public bool LegacyExecutionPreferencesOverridden { get; private set; }

        private static ExecutionProfile CopyOf(ExecutionProfile value)
        {
            return new ExecutionProfile
            {
                Mode = value.Mode,
                AllowAnimatedFallback = value.AllowAnimatedFallback,
                OutOfCombatOnly = value.OutOfCombatOnly,
                RecastExisting = value.RecastExisting,
                AvailabilityPolicy = ExecutionProfile.NormalizeAvailabilityPolicy(
                    value.AvailabilityPolicy)
            };
        }

        // The execution settings a run uses (a copy; edits go through the
        // setters below and are saved with the document).
        public ExecutionProfile ExecutionSettings
        {
            get { return CopyOf(_executionSettings); }
        }

        public string ExecutionMode
        {
            get { return _executionSettings.Mode; }
        }

        public string AvailabilityPolicy
        {
            get
            {
                return ExecutionProfile.NormalizeAvailabilityPolicy(
                    _executionSettings.AvailabilityPolicy);
            }
        }

        public CastingApplyMode ApplyMode
        {
            get
            {
                return AvailabilityPolicy == ExecutionProfile.CastAvailable
                    ? CastingApplyMode.ReadyCastsOnly
                    : CastingApplyMode.Ordinary;
            }
        }

        // "animated" (native casting animations, the default) or "instant".
        public void SetExecutionMode(string mode)
        {
            if (mode != "animated" && mode != "instant")
                throw new ArgumentException("Unknown execution mode.", "mode");
            ExecutionProfile next = CopyOf(_executionSettings);
            next.Mode = mode;
            _executionSettings = next;
            _executionModeChosen = true;
            AutosaveSettingsNow();
        }

        public void SetAvailabilityPolicy(string policy)
        {
            if (policy != ExecutionProfile.RequireFullPlan &&
                policy != ExecutionProfile.CastAvailable)
                throw new ArgumentException("Unknown availability policy.", "policy");
            if (AvailabilityPolicy == policy) return;
            _availabilityPolicyChosen = true;
            ExecutionProfile next = CopyOf(_executionSettings);
            next.AvailabilityPolicy = policy;
            _executionSettings = next;
            AutosaveSettingsNow();
        }

        public string CampaignId { get; private set; }
        // Whether the plan's primary file exists now (a backup loaded while it
        // is missing saves normally; one loaded while it is unreadable does
        // not). Read when the planner opens and on Reload.
        // Runtime evidence only: the stored plan file of this campaign.
        internal string PlanPathForRuntime
        {
            get { return _repository.GetProfilePath(CampaignId); }
        }

        public bool PrimaryPlanFileExists
        {
            get
            {
                return _storage.IsAvailable && Infrastructure.FileProbe.File(
                    _repository.GetProfilePath(CampaignId)) != Infrastructure.PathPresence.Missing;
            }
        }
        public CastingPlanLoadStatus LoadStatus { get; private set; }
        // Why this campaign's plan waits for the player's choice (None when
        // it does not). Nothing is saved or imported while it waits.
        public PlanHold StorageHold { get; private set; }

        // One quiet line about where the plan is kept, when there is news:
        // a differing old copy, a backup used by the upgrade, a finished
        // upgrade, or how to bring in an earlier plan when none was found.
        public string StorageNotice
        {
            get
            {
                if (!_storage.IsDurable || StorageHold != PlanHold.None) return null;
                string campaign = CastingPlanRepository.CampaignHashFor(CampaignId);
                if (_storage.HasDifferingCopy(campaign)) return PlannerText.Get("storage.notice.differing");
                if (_storage.WasRecovered(campaign)) return PlannerText.Get("storage.notice.recovered");
                if (LoadStatus == CastingPlanLoadStatus.Absent && _authoring.Document.Castings.Count == 0)
                    return PlannerText.Get("storage.notice.new");
                return _storage.WasCopied(campaign) && LoadStatus == CastingPlanLoadStatus.Loaded
                    ? PlannerText.Get("storage.notice.copied") : null;
            }
        }
        // The file the last load read or refused (the newer one, for an
        // unsupported plan).
        public string LoadSourcePath { get; private set; }
        // Focused re-review: what the last Reload did with castings added in
        // the session while no plan file existed ("kept-unsaved" or
        // "imported-into-unsaved"); null otherwise.
        public string LastReloadNote { get; private set; }

        // Whether a Save would be refused now: saving is blocked, or a backup
        // was loaded because the main file could not be read and it is still
        // there (the repository never overwrites it).
        public bool SavesRefused
        {
            get
            {
                return PersistenceBlocked || (LoadStatus == CastingPlanLoadStatus.RecoveredFromBackup &&
                    PrimaryPlanFileExists);
            }
        }
        public string LoadWarning { get; private set; }
        public bool PersistenceBlocked { get; private set; }

        // Browsing selection (focus only — never a mutation).
        public string SelectedSourceId { get; private set; }
        public string SelectedRoutineId { get; private set; }
        public string SelectedCasterUnitId { get; private set; }
        public string EditingFocusCastingId { get; private set; }

        // Draft defaults for the NEXT casting only; changes never
        // retroactively edit existing castings.
        public CastingDraft Draft { get; } = new CastingDraft();

        public CastingPlanDocument Document
        {
            get { return _authoring.Document; }
        }

        public bool CanUndo
        {
            get { return _authoring.CanUndo; }
        }

        public string DispatchDisposition
        {
            get { return _dispatch.DispositionReason; }
        }

        // Runtime evidence: the refusal reasons a locked session's boundary
        // itself recorded (machine reasons, not the player-facing text), so
        // a scenario can prove a press was refused BY THE LOCK.
        public IReadOnlyList<string> DispatchRefusalsForRuntime
        {
            get
            {
                var disabled = _dispatch as DisabledCastingDispatchBoundary;
                if (disabled != null)
                    return disabled.RecordedSubmissions
                        .Select(value => _dispatch.DispositionReason).ToList();
                var allowanceBound = _dispatch as AllowanceBoundCastingDispatchBoundary;
                if (allowanceBound != null)
                    return allowanceBound.RecordedRefusals
                        .Select(value => _dispatch.DispositionReason + ":" + value).ToList();
                return new List<string>();
            }
        }

        // ------------------------------------------------------------------
        // Browsing (pure)
        // ------------------------------------------------------------------

        public void SelectBuff(string sourceId)
        {
            LeaveProblemNavigation();
            string resolved = string.IsNullOrWhiteSpace(sourceId)
                ? string.Empty : sourceId;
            if (!string.Equals(resolved, SelectedSourceId,
                    StringComparison.Ordinal))
            {
                // A stale ability under a different displayed source must
                // never survive selection (review F1).
                Draft.Ability = null;
                _draftProviderKey = string.Empty;
                ClearDraftTransientChoices();
                CancelGraphEditIntent();
            }
            SelectedSourceId = resolved;
        }

        public void SelectRoutine(string routineId)
        {
            LeaveProblemNavigation();
            if (_authoring.Document.Routines.All(
                    value => value.RoutineId != routineId))
                throw new ArgumentException("Unknown routine.", "routineId");
            if (!string.Equals(SelectedRoutineId, routineId, StringComparison.Ordinal))
            {
                ClearDraftTransientChoices();
                CancelGraphEditIntent();
            }
            SelectedRoutineId = routineId;
        }

        // Selecting another caster changes editing focus only — existing
        // assignments and connections are untouched.
        public void SelectCaster(string casterUnitId)
        {
            LeaveProblemNavigation();
            string resolved = string.IsNullOrWhiteSpace(casterUnitId)
                ? null : casterUnitId;
            if (!string.Equals(resolved, SelectedCasterUnitId,
                    StringComparison.Ordinal))
            {
                Draft.Ability = null;
                _draftProviderKey = string.Empty;
                ClearDraftTransientChoices();
            }
            SelectedCasterUnitId = resolved;
        }

        // The caster lane's primary action: use this caster for the NEXT
        // casting (draft) and focus it. Never edits an existing casting.
        public void ChooseDraftCaster(string casterUnitId)
        {
            SelectCaster(casterUnitId);
            Draft.CasterUnitId = SelectedCasterUnitId;
        }

        // Targeting and enhancement choices describe one exact NEXT-casting
        // context. Clear the backing draft collections when that context
        // changes; merely focusing another saved casting never touches it.
        private void ClearDraftTransientChoices()
        {
            Draft.TargetingModifiers.Clear();
            Draft.Enhancements.Clear();
        }

        private HashSet<string> EnhancementIdsOf(string casterUnitId)
        {
            IEnumerable<CastEnhancementSnapshot> available = _lastInputs == null || _lastInputs.Enhancements == null
                ? (IEnumerable<CastEnhancementSnapshot>)new CastEnhancementSnapshot[0] : _lastInputs.Enhancements;
            return new HashSet<string>(available.Where(value => value != null &&
                    string.Equals(value.CasterUnitId, casterUnitId, StringComparison.Ordinal))
                .Select(value => value.EnhancementId), StringComparer.Ordinal);
        }

        private string EnhancementName(string enhancementId)
        {
            CastEnhancementSnapshot match = _lastInputs == null || _lastInputs.Enhancements == null ? null
                : _lastInputs.Enhancements.FirstOrDefault(value => value != null &&
                    string.Equals(value.EnhancementId, enhancementId, StringComparison.Ordinal));
            return match == null || string.IsNullOrWhiteSpace(match.DisplayName) ? enhancementId : match.DisplayName;
        }

        private static string UnitDisplayName(CastingWorkspaceInputs inputs,
            string unitId)
        {
            if (string.IsNullOrEmpty(unitId) || inputs == null ||
                inputs.Snapshot == null) return unitId;
            foreach (var unit in inputs.Snapshot.Units)
                if (unit != null && string.Equals(unit.UnitId, unitId,
                        StringComparison.Ordinal))
                    return string.IsNullOrWhiteSpace(unit.DisplayName)
                        ? unitId : unit.DisplayName;
            return unitId;
        }

        // Legacy import outcome on first open (null when a candidate already
        // existed). The report counts are shown to the player; import is
        // not execution readiness — imported drafts still need review.
        public CastingMigrationStatus? MigrationStatus { get; private set; }

        // Review K1: a legacy plan that exists but could not be imported
        // (unreadable, newer schema, unusable candidate, importer/archive
        // failure) BLOCKS the workspace: no empty replacement is saved and
        // Apply is refused, so missing work is never presented as absent.
        // Reload retries the import once the legacy file is repaired.
        public bool LegacyImportBlocked { get; private set; }
        public string LegacyImportBlockReason { get; private set; }
        private readonly ProfileStorage _storage;
        private readonly IDictionary<string, CastGroupingKind> _legacyGroupings;
        // Re-review: the classic planner's own in-memory plan (its sources
        // rebound to the party's abilities, which a casting-first refresh no
        // longer saves), read when an import runs; the import uses it only
        // while the classic file is still the bytes it came from (focused
        // re-review). The file itself is still read, archived and never
        // written.
        private readonly Func<ClassicPlanInMemory> _legacyProfile;

        private ClassicPlanInMemory ReadClassicPlanInMemory()
        {
            try { return _legacyProfile == null ? null : _legacyProfile(); }
            catch (Exception) { return null; }
        }

        private CastingPlanDocument BlockLegacyImport(string reason)
        {
            LegacyImportBlocked = true;
            LegacyImportBlockReason = reason ?? "unknown";
            PersistenceBlocked = true;
            return NewDocument();
        }
        public CastingImportReport ImportReport { get; private set; }
        public string MigrationWarning { get; private set; }

        private CastingPlanDocument MigrateLegacyOrEmpty(
            string campaignId, IDictionary<string, CastGroupingKind> groupings,
            CastingPlanDocument unsaved = null)
        {
            try
            {
                // Focused re-review: the Classic planner's groupings of the
                // same refresh as its plan, when it gives them.
                ClassicPlanInMemory inMemory = ReadClassicPlanInMemory();
                IDictionary<string, CastGroupingKind> effectiveGroupings =
                    inMemory != null && inMemory.Groupings != null ? inMemory.Groupings : groupings;
                CastingMigrationResult migration = new CastingPlanMigrationService(_storage)
                    .Migrate(campaignId, effectiveGroupings, inMemory, unsaved,
                        executionModeOverride: _executionModeChosen ? ExecutionMode : null,
                        availabilityPolicyOverride: _availabilityPolicyChosen ? AvailabilityPolicy : null);
                MigrationStatus = migration.Status;
                MigrationWarning = migration.Warning;
                switch (migration.Status)
                {
                    case CastingMigrationStatus.Migrated:
                        CastingPlanLoadResult reloaded = _repository.Load(campaignId);
                        if (reloaded.Status == CastingPlanLoadStatus.Loaded)
                        {
                            ImportReport = migration.ImportReport;
                            LoadStatus = reloaded.Status;
                            LoadWarning = reloaded.Warning;
                            // The legacy execution/UI settings travel with
                            // the import (the migration wrote them).
                            AdoptSettings(reloaded.Profile);
                            NoteRetiredSemantics(reloaded.Profile);
                            return reloaded.Profile.ToDocument();
                        }
                        MigrationWarning = "migrated-candidate-did-not-reopen:" +
                            reloaded.Status;
                        return BlockLegacyImport(MigrationWarning);
                    case CastingMigrationStatus.LegacyAbsent:
                        // Genuinely no previous plan: an empty, writable
                        // document is the correct start.
                        return NewDocument();
                    case CastingMigrationStatus.LegacyBackupsOnly:
                        // Only backups of the classic plan are left: the
                        // player decides whether one of them is the plan.
                        StorageHold = PlanHold.OnlyBackupsLeft;
                        return BlockLegacyImport(migration.Status.ToString());
                    default:
                        // LegacyUnreadable / CandidateUnusable /
                        // NewerCandidateRefused: the old plan exists but is
                        // not represented — block, never replace it.
                        return BlockLegacyImport(migration.Status + ":" +
                            (migration.Warning ?? string.Empty));
                }
            }
            catch (Exception exception)
            {
                MigrationWarning = "migration-exception:" + exception.GetType().Name +
                    ":" + exception.Message;
                return BlockLegacyImport(MigrationWarning);
            }
        }

        // Explicit acknowledgement of plan-wide legacy import notices;
        // undoable, and saved like any other edit.
        public AuthoringEditResult AcknowledgeImportNotices()
        {
            return _authoring.AcknowledgeImportNotices();
        }

        // The saved strings and acknowledgment keys stay byte-for-byte identical.
        // Imported provider keys may contain punctuation; read only the known trailing fields.
        internal string DescribeImportNotice(string notice)
        {
            const string prefix = "legacy-provider-preference:";
            const string bannedField = ";banned=";
            const string priorityField = ";priority=";
            const string maximumField = ";maximumCasts=";
            if (string.IsNullOrEmpty(notice) || !notice.StartsWith(prefix, StringComparison.Ordinal))
                return PlannerText.Get("import.notice.unknown");

            int bannedAt = notice.LastIndexOf(bannedField, StringComparison.Ordinal);
            int priorityAt = notice.LastIndexOf(priorityField, StringComparison.Ordinal);
            int maximumAt = notice.LastIndexOf(maximumField, StringComparison.Ordinal);
            if (bannedAt <= prefix.Length || priorityAt < bannedAt + bannedField.Length || maximumAt < priorityAt + priorityField.Length)
                return PlannerText.Get("import.notice.unknown");
            bool banned;
            if (!bool.TryParse(notice.Substring(bannedAt + bannedField.Length,
                    priorityAt - bannedAt - bannedField.Length), out banned))
                return PlannerText.Get("import.notice.unknown");
            string providerKey = notice.Substring(prefix.Length, bannedAt - prefix.Length);
            string priority = notice.Substring(priorityAt + priorityField.Length, maximumAt - priorityAt - priorityField.Length);
            string maximum = notice.Substring(maximumAt + maximumField.Length);
            string name = PlannerText.Get("import.notice.sourceAbsent");
            ProviderSnapshot provider = _lastInputs == null || _lastInputs.Snapshot == null ? null :
                _lastInputs.Snapshot.Providers.FirstOrDefault(p => p.Key.Canonical == providerKey);
            if (provider != null)
                name = PlannerText.Get("import.notice.namedSource", provider.DisplayName,
                    UnitDisplayName(_lastInputs, provider.Key.CasterUnitId));
            return PlannerText.Get("import.notice.provider", name, PlannerText.Get(banned ? "import.notice.yes" : "import.notice.no"),
                priority == "none" ? PlannerText.Get("import.notice.unset") : priority,
                maximum == "none" ? PlannerText.Get("import.notice.unset") : maximum);
        }

        public IReadOnlyList<string> PendingImportNotices
        {
            get { return _authoring.Document.PendingImportNotices; }
        }

        // Review L1: explicit resolution of the focused imported casting's
        // review items (undoable; discloses the legacy constraints).
        public AuthoringEditResult ResolveFocusedImportReview()
        {
            DropHiddenFocus();
            if (EditingFocusCastingId == null)
                return AuthoringEditResult.Refuse("no-editing-focus");
            return _authoring.ResolveImportReview(EditingFocusCastingId);
        }

        public void FocusCasting(string castingId)
        {
            LeaveProblemNavigation();
            if (castingId != null &&
                _authoring.Document.Castings.All(
                    value => value.CastingId != castingId))
                throw new ArgumentException("Unknown casting.", "castingId");
            EditingFocusCastingId = castingId;
            // Known, but not one of the current party's: nothing to edit.
            DropHiddenFocus();
        }

        // ------------------------------------------------------------------
        // Read models
        // ------------------------------------------------------------------

        // Compiles the whole-document plan (calculated state only — this
        // never presents or approves anything).
        public ExplicitCastingPlan CompilePlan(CastingWorkspaceInputs inputs)
        {
            return Compile(inputs, null, false);
        }

        public WorkspaceView BuildView(CastingWorkspaceInputs inputs)
        {
            // The selected-run plan reserves resources for the SELECTED
            // routine only; the explicitly labeled one-pass forecast is a
            // separate whole-document construction with effect projection
            // (review R3).
            SettleSelectionForParty(inputs);
            ExplicitCastingPlan plan = Compile(inputs, SelectedRoutineId, false);
            RefreshPoolLabels(inputs);
            // The buff shown selected is the one the draft and Add use (review
            // of 1332ed8..542cd66, P2-2): the first buff is committed as the
            // selection, not only highlighted.
            if (string.IsNullOrEmpty(SelectedSourceId))
            {
                string first = FirstSourceId(inputs);
                if (!string.IsNullOrEmpty(first)) SelectedSourceId = first;
            }
            string selectedSource = SelectedSourceId ?? string.Empty;
            var casters = BuildCasterRows(plan, inputs, selectedSource);
            var cards = BuildCards(plan, selectedSource);
            var namesByUnit = inputs.Snapshot.Units.ToDictionary(
                unit => unit.UnitId,
                unit => string.IsNullOrEmpty(unit.DisplayName)
                    ? unit.UnitId : unit.DisplayName,
                StringComparer.Ordinal);
            foreach (WorkspaceCastingCard card in cards)
                ApplyNames(card, namesByUnit);
            var budget = plan.BudgetLines
                .Select(line => new WorkspaceBudgetRow(line, BudgetLabel(line))).ToList();
            WorkspaceBudgetRow.DisambiguateLabels(budget);
            CastingApplyDecision selectedGate = _gate.Evaluate(
                plan, ApplyMode, SelectedRoutineId);
            CastingForecast onePass = ForecastOnePass(inputs);
            CastingApplyDecision onePassGate = _gate.Evaluate(
                onePass.Plan, ApplyMode);
            WorkspaceEditingScope scope = EditingFocusCastingId == null
                ? WorkspaceEditingScope.ConfigureNextCasting
                : WorkspaceEditingScope.EditingSingleCasting;
            // The casting as the player reads it (its place in the routine,
            // who casts it on whom), never its internal id; found in the whole
            // plan, not only among the selected buff's cards (review of
            // f7726c9..1332ed8, P3-F).
            WorkspaceCastingCard focusedCard = EditingFocusCastingId == null ? null
                : cards.FirstOrDefault(value => string.Equals(value.CastingId,
                    EditingFocusCastingId, StringComparison.Ordinal));
            if (EditingFocusCastingId != null && focusedCard == null)
            {
                ResolvedCasting focused = plan.Castings.FirstOrDefault(value => string.Equals(
                    value.CastingId, EditingFocusCastingId, StringComparison.Ordinal));
                focusedCard = focused == null ? null : BuildCards(plan, focused.SourceId, false)
                    .FirstOrDefault(value => string.Equals(value.CastingId,
                        EditingFocusCastingId, StringComparison.Ordinal));
                if (focusedCard != null) ApplyNames(focusedCard, namesByUnit);
            }
            string scopeLabel = EditingFocusCastingId == null
                ? "Configure next casting"
                : focusedCard == null ? "Editing one casting"
                : "Editing casting " + (focusedCard.Order + 1) + ": " + focusedCard.Headline;
            var view = new WorkspaceView(
                selectedSource, SelectedRoutineId, casters, cards, budget,
                _authoring.Document.Routines.Select(value => value.RoutineId)
                    .ToList(),
                selectedGate, onePassGate, _review.StatusFor(SelectedRoutineId),
                scope, scopeLabel,
                plan.Diagnostics,
                BuildDraftView(inputs, selectedSource, casters));
            List<ResolvedCasting> routineCastings = plan.Castings.Where(value => string.Equals(
                value.RoutineId, SelectedRoutineId, StringComparison.Ordinal)).ToList();
            view.RoutineCastingCount = routineCastings.Count;
            view.OnePassShortCount = onePass.Plan.Castings.Count(value =>
                string.Equals(value.RoutineId, SelectedRoutineId, StringComparison.Ordinal) &&
                value.Readiness == ResolvedCastingReadiness.Blocked &&
                plan.Castings.Any(alone => string.Equals(alone.CastingId, value.CastingId,
                    StringComparison.Ordinal) && alone.IsExecutable));
            view.RoutineReadyCount = routineCastings.Count(value =>
                value.Readiness == ResolvedCastingReadiness.Ready);
            BuildFocusedEnhancements(view, inputs);
            foreach (WorkspaceOriginOption origin in BuildFocusedOrigins(inputs))
                view._focusedOrigins.Add(origin);
            // Final review B2/B3: the provider pickers.
            PlannedCasting focusedRecord = FocusedCasting();
            if (focusedRecord != null)
                view._focusedProviders.AddRange(ProviderChoices(inputs, focusedRecord.SourceId,
                    null, focusedRecord.CasterUnitId, EffectiveRecordAbility(focusedRecord, inputs),
                    focusedRecord.SpellbookGuid));
            string providerDraftCaster = Draft.CasterUnitId ?? SelectedCasterUnitId;
            if (!string.IsNullOrEmpty(providerDraftCaster))
                view._draftProviders.AddRange(ProviderChoices(inputs,
                    string.IsNullOrEmpty(Draft.SourceId) ? selectedSource : Draft.SourceId,
                    providerDraftCaster, providerDraftCaster, Draft.Ability, Draft.SpellbookGuid));
            view._selectedBuffCards.AddRange(ShowWholeRoutine
                ? BuildCards(plan, selectedSource, false)
                : cards);
            return view;
        }

        // Origin options for the FOCUSED record, derived from THAT
        // record's own provider option — never the next-casting draft's
        // (review H2d).
        internal List<WorkspaceOriginOption> BuildFocusedOrigins(
            CastingWorkspaceInputs inputs)
        {
            var origins = new List<WorkspaceOriginOption>();
            if (EditingFocusCastingId == null || inputs == null) return origins;
            PlannedCasting focused = _authoring.Document.Castings
                .FirstOrDefault(value => value != null && string.Equals(
                    value.CastingId, EditingFocusCastingId,
                    StringComparison.Ordinal));
            if (focused == null || string.IsNullOrEmpty(focused.CasterUnitId))
                return origins;
            ProviderPlanningOption option = FindRecordOption(inputs, focused);
            if (option == null) return origins;
            foreach (string anchor in option.LegalAnchorIds)
                origins.Add(new WorkspaceOriginOption(anchor,
                    focused.Origin != null && !focused.Origin.IsCasterCentered &&
                    string.Equals(focused.Origin.AnchorUnitId, anchor,
                        StringComparison.Ordinal)));
            return origins;
        }

        // Whether an enhancement is offered for a casting of this ability by
        // its caster: exactly the compiler's applicability for the casting's
        // providers (a class feature only for the spells it lists, a rod by
        // its list or spell level), or, with no provider to judge, a class
        // feature only for a spell it lists. Live qualification showed
        // Powerful Change for scores with no qualifying spell offered on
        // every spell, because an empty list read as "any spell".
        internal static bool OffersEnhancement(CastEnhancementSnapshot enhancement, AbilityKey ability,
            string spellbookGuid, CastingWorkspaceInputs inputs)
        {
            return OffersEnhancement(enhancement, ability, spellbookGuid, inputs, null);
        }

        // The offer boundary also applies the meaningful-choice policy
        // (everyday-use v1.2 §8): applicable and fundable is not enough -
        // the choice must mean something for this exact provider. The
        // focused provider (when known) supplies the relevance facts.
        internal static bool OffersEnhancement(CastEnhancementSnapshot enhancement, AbilityKey ability,
            string spellbookGuid, CastingWorkspaceInputs inputs, ProviderSnapshot focusedProvider)
        {
            if (enhancement == null || ability == null) return false;
            // An enhancement that changes whom the spell reaches (Share
            // Transmutation) is not executed in this version: never offered,
            // only listed while a casting still holds it.
            if (enhancement.AffectsTargeting) return false;
            List<ProviderSnapshot> providers = (inputs == null || inputs.ProviderOptions == null
                    ? new ProviderPlanningOption[0] : inputs.ProviderOptions)
                .Where(option => option != null && option.Provider != null &&
                    string.Equals(option.Provider.Key.CasterUnitId, enhancement.CasterUnitId,
                        StringComparison.Ordinal) &&
                    string.Equals(option.Provider.Key.Ability.Canonical, ability.Canonical,
                        StringComparison.Ordinal) &&
                    (spellbookGuid == null || string.Equals(option.Provider.Key.SpellbookGuid,
                        spellbookGuid, StringComparison.Ordinal)))
                .Select(option => option.Provider).ToList();
            if (providers.Count != 0)
            {
                // Meaningful choices only: an applicable rod with no
                // meaningful effect on this buff is not offered.
                foreach (ProviderSnapshot provider in providers)
                {
                    if (!enhancement.IsApplicable(provider)) continue;
                    if (!Domain.Planning.CastEnhancementRelevance.IsRelevantOffer(enhancement, provider))
                        continue;
                    return true;
                }
                return false;
            }
            bool listed = enhancement.AbilityWhiteList.Contains(ability.BaseAbilityGuid) ||
                enhancement.AbilityWhiteList.Contains(ability.VariantGuid);
            return listed || (enhancement.Category != CastEnhancementCategory.ClassFeature &&
                enhancement.AbilityWhiteList.Count == 0);
        }

        // Enhancement options for the FOCUSED record, derived from that
        // record's own caster and ability — not the draft's (review G1).
        private void BuildFocusedEnhancements(
            WorkspaceView view, CastingWorkspaceInputs inputs)
        {
            if (EditingFocusCastingId == null ||
                inputs == null || inputs.Enhancements == null) return;
            PlannedCasting focused = _authoring.Document.Castings
                .FirstOrDefault(value => value != null && string.Equals(
                    value.CastingId, EditingFocusCastingId,
                    StringComparison.Ordinal));
            if (focused == null || focused.Ability == null ||
                string.IsNullOrEmpty(focused.CasterUnitId)) return;
            string baseGuid = focused.Ability.BaseAbilityGuid;
            string variantGuid = focused.Ability.VariantGuid;
            foreach (CastEnhancementSnapshot enhancement in inputs.Enhancements)
            {
                if (enhancement == null ||
                    !string.Equals(enhancement.CasterUnitId,
                        focused.CasterUnitId, StringComparison.Ordinal))
                    continue;
                bool chosen = focused.Enhancements.Any(selection => selection != null &&
                    string.Equals(selection.EnhancementId, enhancement.EnhancementId,
                        StringComparison.Ordinal));
                // A chosen enhancement is always listed: its chip is the only
                // control that removes it (re-review of the offer fix).
                if (!chosen && !OffersEnhancement(enhancement, EffectiveRecordAbility(focused, inputs), focused.SpellbookGuid, inputs))
                    continue;
                view._focusedEnhancements.Add(new WorkspaceEnhancementOption(
                    enhancement.EnhancementId, enhancement.DisplayName,
                    focused.Enhancements.Any(selection => selection != null &&
                        string.Equals(selection.EnhancementId,
                            enhancement.EnhancementId,
                            StringComparison.Ordinal))));
            }
        }

        // The buff grid's sources in the order a player reads them:
        // alphabetical by display name, then the disambiguating detail, then
        // the source id (the classic catalogue's order; the id order looked
        // arbitrary in live frame casting-ws-qual-20260923-r1-01).
        private List<WorkspaceSourceOption> BuildSourceOptions(
            CastingWorkspaceInputs inputs, string selectedSource)
        {
            var sources = new List<WorkspaceSourceOption>();
            if (inputs.EffectsBySource != null && inputs.ProviderOptions != null)
            {
                var sourceIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (ProviderPlanningOption option in inputs.ProviderOptions)
                {
                    if (option == null || option.Provider == null) continue;
                    foreach (string sourceId in SourceIdsForAbility(inputs, option.Provider.Key.Ability))
                        sourceIds.Add(sourceId);
                }
                var descriptors = new List<WorkspaceSourceDescriptor>();
                var icons = new Dictionary<string, AbilityKey>(StringComparer.Ordinal);
                var kinds = new Dictionary<string, List<SourceKind>>(StringComparer.Ordinal);
                var baseTexts = new Dictionary<string, string>(StringComparer.Ordinal);
                var baseDurations = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string sourceId in sourceIds.OrderBy(
                         value => value, StringComparer.Ordinal))
                {
                    EffectExpression labelExpression;
                    List<ProviderPlanningOption> serving = inputs.EffectsBySource.TryGetValue(
                            sourceId, out labelExpression)
                        ? inputs.ProviderOptions.Where(value => value != null &&
                            value.Provider != null &&
                            OptionServesSource(inputs, value, sourceId))
                            .ToList()
                        : new List<ProviderPlanningOption>();
                    // An item and a directly owned spell may share a variant row.
                    // Prefer the spell for presentation only. Keep every item as a
                    // searchable, selectable provider with its own equipment name.
                    var directSpell = serving.FirstOrDefault(value => value.Provider.InspectVariantInCatalogue);
                    string display = directSpell?.Provider.DisplayName ?? serving.Select(value => value.Provider)
                        .Select(provider => provider.Key.Ability.SourceKind == SourceKind.Item &&
                            !string.IsNullOrWhiteSpace(provider.DisplayName)
                            ? provider.DisplayName : provider.SourceDisplayName)
                        .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
                    var itemNames = serving
                        .Where(option => option.Provider.Key.Ability.SourceKind == SourceKind.Item)
                        .Select(option => option.Provider.SourceDisplayName).ToList();
                    // An unresolved source can still be named and searched.
                    if (labelExpression == null) serving.Clear();
                    kinds[sourceId] = serving
                        .Select(value => value.Provider.Key.Ability.SourceKind).ToList();
                    var presentation = serving
                        .OrderByDescending(value => value.Provider.InspectVariantInCatalogue)
                        .ThenBy(value => value.Provider.VariantOrder).ToList();
                    ProviderPlanningOption iconOption = presentation.FirstOrDefault();
                    if (iconOption != null)
                        icons[sourceId] = iconOption.Provider.Key.Ability;
                    ProviderPlanningOption textOption = presentation
                        .FirstOrDefault(value =>
                            !string.IsNullOrWhiteSpace(value.Provider.Description));
                    baseTexts[sourceId] = textOption == null
                        ? string.Empty : textOption.Provider.Description;
                    baseDurations[sourceId] = textOption == null
                        ? string.Empty : textOption.Provider.DurationText;
                    descriptors.Add(new WorkspaceSourceDescriptor(sourceId,
                        string.IsNullOrWhiteSpace(display) ? sourceId : display,
                        serving.Select(value => value.Provider.DisplayName),
                        serving.Select(value => WorkspaceSourceLabels.KindName(
                            value.Provider.Key.Ability.SourceKind)),
                        serving.Select(value => UnitDisplayName(inputs,
                            value.Provider.Key.CasterUnitId)), itemNames));
                }
                IReadOnlyDictionary<string, string> details =
                    WorkspaceSourceLabels.Details(descriptors);
                foreach (WorkspaceSourceDescriptor descriptor in descriptors)
                {
                    string detail;
                    details.TryGetValue(descriptor.SourceId, out detail);
                    AbilityKey icon;
                    icons.TryGetValue(descriptor.SourceId, out icon);
                    sources.Add(new WorkspaceSourceOption(
                        descriptor.SourceId, descriptor.DisplayName,
                        string.Equals(descriptor.SourceId, selectedSource,
                            StringComparison.Ordinal), detail, icon,
                        kinds[descriptor.SourceId],
                        baseTexts[descriptor.SourceId], baseDurations[descriptor.SourceId],
                        string.Join("\n", descriptor.ItemNames)));
                }
                sources.AddRange(RepairSourceOptions(inputs, sourceIds, selectedSource));
            }
            return WorkspaceSourceLabels.GridOrder(sources);
        }

        private WorkspaceDraftView BuildDraftView(
            CastingWorkspaceInputs inputs, string selectedSource,
            List<WorkspaceCasterRow> casters)
        {
            List<WorkspaceSourceOption> sources = inputs == null
                ? new List<WorkspaceSourceOption>() : BuildSourceOptions(inputs, selectedSource);
            string draftSource = string.IsNullOrEmpty(Draft.SourceId)
                ? selectedSource : Draft.SourceId;
            string draftCaster = Draft.CasterUnitId ?? SelectedCasterUnitId;
            int draftCandidates;
            ProviderPlanningOption draftOption = FindDraftOption(
                inputs, draftSource, draftCaster, out draftCandidates);
            var targets = inputs.Snapshot.Units
                .Select(unit => new WorkspaceTargetOption(
                    unit.UnitId, unit.DisplayName,
                    string.Equals(unit.UnitId, Draft.DirectTargetUnitId,
                        StringComparison.Ordinal),
                    draftOption == null ? (bool?)null
                        : draftOption.ReachableTargetIds.Contains(unit.UnitId)))
                .ToList();
            var origins = new List<WorkspaceOriginOption>();
            if (draftOption != null)
                foreach (string anchor in draftOption.LegalAnchorIds)
                    origins.Add(new WorkspaceOriginOption(anchor,
                        Draft.Origin != null && !Draft.Origin.IsCasterCentered &&
                        string.Equals(Draft.Origin.AnchorUnitId, anchor,
                            StringComparison.Ordinal)));
            var enhancements = new List<WorkspaceEnhancementOption>();
            AbilityKey enhancementAbility = Draft.Ability ??
                DraftAbilityFor(inputs);
            if (inputs.Enhancements != null && enhancementAbility != null &&
                !string.IsNullOrEmpty(draftCaster))
            {
                string baseGuid = enhancementAbility.BaseAbilityGuid;
                string variantGuid = enhancementAbility.VariantGuid;
                foreach (CastEnhancementSnapshot enhancement in inputs.Enhancements)
                {
                    if (enhancement == null ||
                        !string.Equals(enhancement.CasterUnitId, draftCaster,
                            StringComparison.Ordinal)) continue;
                    bool chosen = Draft.Enhancements.Any(selection => selection != null &&
                        string.Equals(selection.EnhancementId, enhancement.EnhancementId,
                            StringComparison.Ordinal));
                    if (!chosen && !OffersEnhancement(enhancement, enhancementAbility, Draft.SpellbookGuid, inputs))
                        continue;
                    enhancements.Add(new WorkspaceEnhancementOption(
                        enhancement.EnhancementId, enhancement.DisplayName,
                        Draft.Enhancements.Any(selection => selection != null &&
                            string.Equals(selection.EnhancementId,
                                enhancement.EnhancementId,
                                StringComparison.Ordinal))));
                }
            }
            return new WorkspaceDraftView(
                draftSource,
                draftCaster ?? string.Empty,
                Draft.TargetMode,
                Draft.DirectTargetUnitId ?? string.Empty,
                Draft.Origin == null || Draft.Origin.IsCasterCentered
                    ? string.Empty : Draft.Origin.AnchorUnitId,
                _rememberedDirectRecipient,
                Draft.State,
                sources,
                casters.Where(row => row.Capable).ToList(),
                targets, origins, enhancements);
        }

        // The spellbook the draft's current (source, caster) pair resolves
        // to — the exact expected authored spellbook for Add assertions.
        public string DraftSpellbookFor(CastingWorkspaceInputs inputs)
        {
            if (inputs == null) return null;
            string draftSource = string.IsNullOrEmpty(Draft.SourceId)
                ? SelectedSourceId : Draft.SourceId;
            int candidates;
            ProviderPlanningOption option = FindDraftOption(
                inputs, draftSource,
                Draft.CasterUnitId ?? SelectedCasterUnitId, out candidates);
            return candidates == 1 && option != null
                ? option.Provider.Key.SpellbookGuid : null;
        }

        // Resolves the exact discovered provider option serving the draft's
        // current source and caster (the ability the Add control authors).
        public AbilityKey DraftAbilityFor(CastingWorkspaceInputs inputs)
        {
            if (inputs == null) return null;
            string draftSource = string.IsNullOrEmpty(Draft.SourceId)
                ? SelectedSourceId : Draft.SourceId;
            int candidates;
            ProviderPlanningOption option = FindDraftOption(
                inputs, draftSource,
                Draft.CasterUnitId ?? SelectedCasterUnitId, out candidates);
            return candidates == 1 && option != null
                ? option.Provider.Key.Ability : null;
        }

        private ProviderPlanningOption FindDraftOption(
            CastingWorkspaceInputs inputs, string draftSource, string draftCaster,
            out int candidateCount)
        {
            candidateCount = 0;
            if (inputs.ProviderOptions == null ||
                inputs.EffectsBySource == null ||
                string.IsNullOrEmpty(draftCaster)) return null;
            if (string.IsNullOrEmpty(draftSource) || !inputs.EffectsBySource.ContainsKey(draftSource)) return null;
            ProviderPlanningOption match = null;
            foreach (ProviderPlanningOption option in inputs.ProviderOptions)
            {
                if (option == null || option.Provider == null ||
                    !string.Equals(option.Provider.Key.CasterUnitId,
                        draftCaster, StringComparison.Ordinal) ||
                    !OptionServesSource(inputs, option, draftSource))
                    continue;
                candidateCount++;
                if (match == null ||
                    string.Compare(option.Provider.Key.Canonical,
                        match.Provider.Key.Canonical,
                        StringComparison.Ordinal) < 0)
                    match = option;
            }
            return match;
        }

        // The record's own provider: its caster, ability and spellbook when
        // they single one out (final review B3: a caster with several ways
        // to cast the buff), else the draft rule's choice.
        private ProviderPlanningOption FindRecordOption(CastingWorkspaceInputs inputs,
            PlannedCasting record)
        {
            int candidates;
            ProviderPlanningOption fallback = FindDraftOption(
                inputs, record.SourceId, record.CasterUnitId, out candidates);
            if (record.Ability == null) return fallback;
            AbilityKey ability = ItemSourceResolution.EffectiveAbility(record.Ability, record.CasterUnitId,
                inputs.ProviderOptions.Where(option => option != null).Select(option => option.Provider));
            List<ProviderPlanningOption> matching = inputs.ProviderOptions.Where(option =>
                option != null && option.Provider != null &&
                string.Equals(option.Provider.Key.CasterUnitId, record.CasterUnitId,
                    StringComparison.Ordinal) &&
                string.Equals(option.Provider.Key.Ability.Canonical, ability.Canonical,
                    StringComparison.Ordinal) &&
                (record.SpellbookGuid == null || string.Equals(option.Provider.Key.SpellbookGuid,
                    record.SpellbookGuid, StringComparison.Ordinal))).ToList();
            // Copies the rule cannot tell apart stay unresolved here too, the
            // same answer the compiler gives.
            if (ability.SourceKind == SourceKind.Item && matching.Count > 1) return null;
            ProviderPlanningOption exact = matching.FirstOrDefault();
            // A saved fact/item selection names its exact source. A replacement
            // may be offered for explicit reselection, but must not appear
            // to be the unresolved casting's current source in its inspector.
            // This also keeps legacy free-Fact item records visibly unresolved.
            if (record.Ability.SourceKind != SourceKind.Spellbook) return exact;
            return candidates <= 1 ? fallback : exact ?? fallback;
        }

        // Final review B2/B3: every exact provider that can cast the given
        // buff - each capable caster, and each spellbook level, item or
        // ability of a caster that has several. onlyCaster narrows the list
        // to one caster (the next casting's chosen caster).
        internal List<WorkspaceProviderChoice> ProviderChoices(CastingWorkspaceInputs inputs,
            string sourceId, string onlyCaster, string selectedCaster, AbilityKey selectedAbility,
            string selectedSpellbook)
        {
            var choices = new List<WorkspaceProviderChoice>();
            if (inputs == null || inputs.ProviderOptions == null || inputs.EffectsBySource == null ||
                string.IsNullOrEmpty(sourceId) ||
                !inputs.EffectsBySource.ContainsKey(sourceId))
                return choices;
            List<ProviderPlanningOption> options = inputs.ProviderOptions
                .Where(value => value != null && value.Provider != null &&
                    (onlyCaster == null || string.Equals(value.Provider.Key.CasterUnitId,
                        onlyCaster, StringComparison.Ordinal)) &&
                    OptionServesSource(inputs, value, sourceId))
                .OrderBy(value => UnitDisplayName(inputs, value.Provider.Key.CasterUnitId),
                    StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(value => value.Provider.Key.Canonical, StringComparer.Ordinal)
                .ToList();
            foreach (ProviderPlanningOption option in options)
            {
                ProviderKey key = option.Provider.Key;
                bool sameAbility = selectedAbility != null && string.Equals(key.CasterUnitId,
                        selectedCaster, StringComparison.Ordinal) &&
                    string.Equals(key.Ability.Canonical, selectedAbility.Canonical,
                        StringComparison.Ordinal);
                int sameCount = options.Count(value => string.Equals(
                        value.Provider.Key.CasterUnitId, key.CasterUnitId, StringComparison.Ordinal) &&
                    string.Equals(value.Provider.Key.Ability.Canonical, key.Ability.Canonical,
                        StringComparison.Ordinal));
                string keyBook = string.IsNullOrEmpty(key.SpellbookGuid) ? null : key.SpellbookGuid;
                // Twins (one spell at two levels of one spellbook) are never
                // shown as the casting's source: it cannot pin one of them.
                bool selected = sameAbility && TwinCount(inputs, key) == 1 &&
                    (string.IsNullOrEmpty(selectedSpellbook)
                        ? sameCount == 1
                        : string.Equals(keyBook, selectedSpellbook, StringComparison.Ordinal));
                string casterName = UnitDisplayName(inputs, key.CasterUnitId);
                ResourcePoolSnapshot pool = inputs.Snapshot == null ? null : inputs.Snapshot.ResourcePools
                    .FirstOrDefault(value => string.Equals(value.PoolKey, option.Provider.ResourcePoolKey,
                        StringComparison.Ordinal));
                choices.Add(new WorkspaceProviderChoice(key.Canonical, key.CasterUnitId, casterName,
                    WorkspaceProviderLabels.Describe(casterName, option.Provider.SourceBookName,
                        option.Provider.SpellLevel, pool == null ? (ResourcePoolKind?)null : pool.Kind,
                        PoolLabel(option.Provider.ResourcePoolKey), option.Provider.EffectiveCasterLevel,
                        key.Ability.MetamagicMask), selected));
            }
            WorkspaceProviderLabels.Disambiguate(choices);
            return choices;
        }

        // Options of one caster that share an ability and a spellbook differ
        // only by spell level (the same spell known at two levels); a casting
        // records caster, ability and spellbook, so it cannot pin one of them.
        private static int TwinCount(CastingWorkspaceInputs inputs, ProviderKey key)
        {
            string book = string.IsNullOrEmpty(key.SpellbookGuid) ? null : key.SpellbookGuid;
            return inputs.ProviderOptions.Count(option => option != null && option.Provider != null &&
                string.Equals(option.Provider.Key.CasterUnitId, key.CasterUnitId, StringComparison.Ordinal) &&
                string.Equals(option.Provider.Key.Ability.Canonical, key.Ability.Canonical, StringComparison.Ordinal) &&
                string.Equals(string.IsNullOrEmpty(option.Provider.Key.SpellbookGuid) ? null
                    : option.Provider.Key.SpellbookGuid, book, StringComparison.Ordinal));
        }

        private static ProviderPlanningOption FindProviderOption(CastingWorkspaceInputs inputs,
            string sourceId, string providerKey)
        {
            if (inputs == null || inputs.ProviderOptions == null || inputs.EffectsBySource == null ||
                string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(providerKey) ||
                !inputs.EffectsBySource.ContainsKey(sourceId))
                return null;
            return inputs.ProviderOptions.FirstOrDefault(option => option != null &&
                option.Provider != null && string.Equals(option.Provider.Key.Canonical,
                    providerKey, StringComparison.Ordinal) &&
                OptionServesSource(inputs, option, sourceId));
        }

        private static bool OptionServesSource(
            CastingWorkspaceInputs inputs,
            ProviderPlanningOption option,
            string sourceId)
        {
            AbilityKey ability = option.Provider.Key.Ability;
            string catalogSource = inputs.CatalogSourceFor(ability);
            if (catalogSource != null)
                return string.Equals(catalogSource, sourceId, StringComparison.Ordinal);
            // Older callers can supply explicit aliases without a normalized
            // catalogue ID. Retain that contract, but never treat another
            // provider's raw ability key as a catalogue alias.
            EffectExpression sourceExpression;
            EffectExpression abilityExpression;
            return ability != null && (!inputs.IsAbilityKey(sourceId) || sourceId == ability.Canonical) &&
                inputs.EffectsBySource.TryGetValue(sourceId, out sourceExpression) &&
                inputs.EffectsBySource.TryGetValue(ability.Canonical, out abilityExpression) &&
                ReferenceEquals(abilityExpression, sourceExpression);
        }

        private static IEnumerable<string> SourceIdsForAbility(CastingWorkspaceInputs inputs, AbilityKey ability)
        {
            string catalogSource = inputs.CatalogSourceFor(ability);
            if (catalogSource != null)
            {
                yield return catalogSource;
                yield break;
            }
            EffectExpression expression;
            if (ability == null || !inputs.EffectsBySource.TryGetValue(ability.Canonical, out expression))
                yield break;
            foreach (KeyValuePair<string, EffectExpression> pair in inputs.EffectsBySource)
                if (!inputs.IsAbilityKey(pair.Key) && ReferenceEquals(pair.Value, expression))
                    yield return pair.Key;
        }

        // ------------------------------------------------------------------
        // Review and Apply (the actual presentation boundary)
        // ------------------------------------------------------------------

        // The view calls this when it actually renders a plan for review —
        // computing a preview alone is not presentation. The presented
        // contract is the SELECTED-RUN scope Apply will submit.
        public CastingPlanSignature PresentForReview(CastingWorkspaceInputs inputs)
        {
            ExplicitCastingPlan plan = Compile(inputs, SelectedRoutineId, false);
            CastingPlanSignature signature = ReviewSignature(plan, SelectedRoutineId);
            // Presentation never revokes a stored acceptance (it authorizes
            // only its exact digest); only Accept writes review state.
            _review.Present(SelectedRoutineId, signature);
            return signature;
        }

        public CastingReviewStatus ReviewStatusFor(string routineId)
        {
            return _review.StatusFor(routineId);
        }

        public CastingAcceptanceStanding AcceptanceStandingFor(string routineId)
        {
            return _review.StandingFor(routineId);
        }

        // The digest accepted for a routine (restored or given in this
        // session), or null.
        public string AcceptedDigestFor(string routineId)
        {
            string digest;
            return _review.AcceptedDigests.TryGetValue(routineId ?? string.Empty, out digest)
                ? digest : null;
        }

        private void PersistReviewState()
        {
            try
            {
                _reviewStore.Save(CampaignId, _review.AcceptedDigests);
                // Saved: an earlier load or save problem no longer applies.
                ReviewStoreWarning = string.Empty;
            }
            catch (Exception exception)
            {
                ReviewStoreWarning = "review-state-save-failed:" +
                    exception.GetType().Name + ":" + exception.Message;
            }
        }

        // The player accepts the contents as currently compiled; the
        // coordinator refuses when those contents were never presented or
        // have materially changed since presentation.
        public bool AcceptPresentedPlan(CastingWorkspaceInputs inputs)
        {
            ExplicitCastingPlan plan = Compile(inputs, SelectedRoutineId, false);
            bool accepted = _review.Accept(SelectedRoutineId,
                ReviewSignature(plan, SelectedRoutineId)).Allowed;
            if (accepted) PersistReviewState();
            return accepted;
        }

        // What the last attempt's own gate decided, for runtime evidence: a
        // plan compiled afterwards is not what was admitted. Null when the
        // attempt was refused before its gate.
        internal CastingApplyDecision LastAdmissionForRuntime { get; private set; }

        public WorkspaceApplyResult Apply(
            CastingApplyMode mode,
            string scopeRoutineId,
            CastingWorkspaceInputs inputs)
        {
            _lastInputs = inputs;
            SnapshotRunLabels(scopeRoutineId ?? SelectedRoutineId);
            // Every route enters through this boundary. A new attempt clears
            // stale reveal state, then an ordinary casting-specific refusal
            // focuses the first current blocker without authoring anything.
            if (ProblemNavigation.Active) ClearGraphFocus();
            else LeaveProblemNavigation();
            // 0.4.2 (B): a deliberate spellbook removal observed now retires
            // its dependent castings BEFORE the gate compiles the plan, on
            // every route (HUD-first included). A removal that could not be
            // saved gets one more flush, then refuses the run: a pruned plan
            // is never cast while it is not durable.
            SpellbookReconciliationOutcome reconciliation = ReconcileSpellbookRemovals(inputs);
            if (reconciliation.Applied && !IntentIsDurable) PersistNow("run-flush");
            WorkspaceApplyResult result = reconciliation.Applied && !IntentIsDurable
                ? new WorkspaceApplyResult(false,
                    "persistence-failed:" + (_autosaveStatus ?? "unknown"), null, null)
                : ApplyCore(mode, scopeRoutineId, inputs);
            result.SpellbookReconciliation = reconciliation;
            LastAdmissionForRuntime = result.GateDecision;
            if (!result.Allowed && result.BlockingCastings.Count != 0 &&
                mode == CastingApplyMode.Ordinary)
            {
                ProblemNavigation.Begin(result.GateDecision);
                FocusCurrentProblem();
            }
            if (!result.Allowed)
            {
                var lines = CastingRunPresentation.AdmissionLogLines(
                    RoutineDisplayName(scopeRoutineId ?? SelectedRoutineId), result,
                    _runOrder, RunCastingLabel, DescribeRunReason);
                if (!ProblemNavigation.Active) RecordAttempt(string.Join("\n", lines.ToArray()));
                EmitRunLog(lines, true);
            }
            return result;
        }

        private WorkspaceApplyResult ApplyCore(
            CastingApplyMode mode,
            string scopeRoutineId,
            CastingWorkspaceInputs inputs)
        {
            if (_submissionInFlight)
                return RefusedInFlight(null);
            // WP4: buff routines never run during combat. A global refusal,
            // before compilation, persistence, authorization or any native
            // submission; it names no casting and focuses none.
            if (inputs != null && inputs.CombatActive)
                return new WorkspaceApplyResult(false, CastingExecutionPolicy.CombatActive,
                    null, null);
            if (LegacyImportBlocked)
                return new WorkspaceApplyResult(false,
                    "legacy-import-unresolved:" + LegacyImportBlockReason,
                    null, null);
            // Review K3/L1: unacknowledged legacy provider bans/caps/
            // priorities are requested constraints; NO apply mode ignores
            // them (the gate enforces the same rule on the compiled plan).
            if (_authoring.Document.PendingImportNotices.Count != 0)
                return new WorkspaceApplyResult(false,
                    "import-notices-pending:" + _authoring.Document.PendingImportNotices.Count,
                    null, null);
            // Normalize the optional scope ONCE (review C1): the compiler,
            // gate, and dispatch must all see the same selected-run scope —
            // a null scope must never mean whole-plan to one consumer and
            // selected-routine to another.
            string scope = string.IsNullOrEmpty(scopeRoutineId)
                ? SelectedRoutineId : scopeRoutineId;
            // Who is here must be known before anything is cast for them.
            CurrentPartyPlanView party = PartyView(inputs);
            if (!party.Known)
                return new WorkspaceApplyResult(false,
                    CurrentPartyPlanView.MembershipUnavailable, null, null);
            // Every casting of this routine belongs to someone who is away:
            // there is nothing to attempt and nothing to report as skipped.
            if (party.CountIn(scope) == 0 && party.HiddenIn(scope) != 0)
                return new WorkspaceApplyResult(false,
                    CurrentPartyPlanView.NothingForParty + ":" + party.HiddenIn(scope), null, null);
            // The decision is computed from the selected-run plan as it
            // exists right now — the same scope that was presented — not
            // from any earlier preview or a whole-document compile whose
            // cross-routine reservations the scope filter cannot undo.
            ExplicitCastingPlan plan = Compile(inputs, scope, false);
            CastingApplyDecision decision = _gate.Evaluate(plan, mode, scope);
            // Freeze reason wording with the same fresh input as admission.
            // Later previews or native spending must not rewrite that cause.
            foreach (CastingOmission omission in decision.Omissions)
            {
                _runProviders[omission.CastingId] = plan.CastingById(omission.CastingId).Provider;
                foreach (string reason in omission.Reasons) DescribeRunReason(omission.CastingId, reason);
            }
            // A refused decision never reaches the boundary in any mode.
            if (!decision.Allowed)
                return new WorkspaceApplyResult(false,
                    "apply-refused:" + string.Join(",", decision.BlockingReasons.ToArray()),
                    decision, null);
            // Nothing to submit (every casting already active, disabled or
            // deliberately omitted): an honest no-op, not a failure and not
            // an execution.
            if (decision.ExecutableCastingIds.Count == 0)
                return new WorkspaceApplyResult(false,
                    "nothing-to-cast:" + decision.Omissions.Count, decision, null);
            // v1.2 §4/§5 durability barrier (review R3): native casts may
            // only be submitted for an intent that is durable on disk. A
            // failed or refused autosave gets one fresh flush attempt here;
            // if the CURRENT revision still cannot persist, the run is
            // refused with the precise reason, the in-memory edit and the
            // last good disk file stay untouched, and nothing is cast.
            // (The empty-plan no-op above never demands a write.)
            if (!IntentIsDurable)
            {
                string before = _autosaveStatus;
                PersistNow("run-flush");
                if (!IntentIsDurable)
                    return new WorkspaceApplyResult(false,
                        "persistence-failed:" + (_autosaveStatus ?? before ?? "unknown"),
                        decision, null);
            }
            CastingPlanSignature signature = ReviewSignature(plan, scope);
            // v1.2 §5: the deliberate Run request authorizes THIS exact
            // revision; no editor acceptance prerequisite remains. All
            // other refusals above (unresolved imports, blocked gate,
            // nothing to cast) are unchanged, and the digest recorded here
            // still fails a later submission after any material change.
            CastingReviewDecision review = _review.AuthorizeRun(scope, signature);
            if (!review.Allowed)
                return new WorkspaceApplyResult(
                    false, review.Reason, decision, null);
            // Project the approved castings onto executor steps BEFORE the
            // dispatch boundary: a plan that cannot become exactly one step
            // per approved casting is refused here, never partially run.
            ExplicitStepConversion projection = decision.Allowed
                ? ExplicitCastingStepConverter.Convert(plan, decision,
                    inputs.ProviderOptions, inputs.EffectsBySource,
                    ExplicitProjectionScope.Standard,
                    TargetingModifierEnhancementMap(inputs))
                : null;
            if (projection != null && !projection.Converted)
                return new WorkspaceApplyResult(false,
                    "execution-projection-refused:" + projection.Refusal,
                    decision, null, projection);
            var reporting = new AcceptedRunReporting(projection.ProjectionId,
                RoutineDisplayName(scope), _runLabels, _runReasons);
            try
            {
                _submissionInFlight = true;
                CastingDispatchOutcome dispatch = _dispatch.Submit(
                    plan, decision, scope, projection);
                if (dispatch.Submitted) _acceptedRunReporting = reporting;
                return new WorkspaceApplyResult(
                    dispatch.Submitted, dispatch.Submitted
                        ? string.Empty : dispatch.Reason,
                    decision, dispatch, projection);
            }
            finally
            {
                _submissionInFlight = false;
            }
        }

        private CastingPlanSignature ReviewSignature(
            ExplicitCastingPlan plan, string scopeRoutineId)
        {
            return AvailabilityPolicy == ExecutionProfile.CastAvailable
                ? CastingPlanSignature.For(plan, scopeRoutineId,
                    ExecutionProfile.CastAvailable)
                : CastingPlanSignature.For(plan, scopeRoutineId);
        }

        // The last production run started from this session (any route),
        // recorded by the run owner when the run reached its terminal.
        // The VERIFIED execution identities of enabled targeting modifiers:
        // for each registered modifier, each targeting-affecting enhancement
        // snapshot the installed integration produced for it (its
        // EnhancementId embeds the caster) maps modifierId|casterUnitId to
        // that exact enhancement id. The converter executes a modifier ONLY
        // through this mapping (fail-closed otherwise), so the step's
        // enhancement lease arms exactly the verified toggle for the one
        // cast and restores it on every terminal path.
        internal static Dictionary<string, string> TargetingModifierEnhancementMap(
            CastingWorkspaceInputs inputs)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (inputs == null || inputs.TargetingModifiers == null ||
                inputs.Enhancements == null)
                return map;
            foreach (ICastingTargetingModifier modifier in inputs.TargetingModifiers
                .Where(value => value != null))
                foreach (CastEnhancementSnapshot snapshot in inputs.Enhancements
                    .Where(value => value != null && value.AffectsTargeting &&
                        value.EnhancementId.StartsWith(modifier.ModifierId + "|",
                            StringComparison.Ordinal)))
                {
                    string key = modifier.ModifierId + "|" + snapshot.CasterUnitId;
                    if (!map.ContainsKey(key)) map[key] = snapshot.EnhancementId;
                }
            return map;
        }

        public CastingRunReport LastRunReport { get; private set; }

        internal void InvalidatePresentation()
        {
            _runReasons.Clear();
            _runLabels.Clear();
            LastAttemptMessage = null;
            _calculationCacheInputs = null;
        }

        // Deliberate attempts only. Rendering, discovery and controller handoff
        // never emit. The native writer is supplied at the composition root.
        public Action<IReadOnlyList<string>, bool> RunLog { get; set; }
        // These dictionaries belong only to the latest admission attempt.
        // A submitted run owns a separate frozen copy until its terminal.
        private Dictionary<string, string> _runLabels = new Dictionary<string, string>(StringComparer.Ordinal);
        private List<string> _runOrder = new List<string>();
        private Dictionary<string, string> _runReasons = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, ProviderKey> _runProviders = new Dictionary<string, ProviderKey>(StringComparer.Ordinal);
        private readonly HashSet<string> _reportedRuns = new HashSet<string>(StringComparer.Ordinal);
        private AcceptedRunReporting _acceptedRunReporting;

        private sealed class AcceptedRunReporting
        {
            internal readonly string ProjectionId;
            internal readonly string RoutineName;
            private readonly Dictionary<string, string> _labels;
            private readonly Dictionary<string, string> _reasons;

            internal AcceptedRunReporting(string projectionId, string routineName,
                IDictionary<string, string> labels, IDictionary<string, string> reasons)
            {
                ProjectionId = projectionId;
                RoutineName = routineName;
                _labels = new Dictionary<string, string>(labels, StringComparer.Ordinal);
                _reasons = new Dictionary<string, string>(reasons, StringComparer.Ordinal);
            }

            internal string Label(string id)
            {
                string label;
                return _labels.TryGetValue(id, out label) ? label : id;
            }

            internal string Reason(string castingId, string code)
            {
                string reason;
                return _reasons.TryGetValue(castingId + "\0" + code, out reason)
                    ? reason : WorkspaceReasonText.Describe(code);
            }
        }

        private void SnapshotRunLabels(string scope)
        {
            _runLabels = new Dictionary<string, string>(StringComparer.Ordinal);
            _runOrder = new List<string>();
            _runReasons = new Dictionary<string, string>(StringComparer.Ordinal);
            _runProviders.Clear();
            foreach (PlannedCasting casting in PartyCastings.Where(c => c.RoutineId == scope).OrderBy(c => c.Order))
            {
                _runOrder.Add(casting.CastingId);
                _runLabels[casting.CastingId] = casting.TargetMode == CastingTargetMode.DirectTarget || casting.Origin == null
                    ? PlannerText.Get("run.label.direct", CastingLabel(casting.CastingId), casting.Order + 1)
                    : PlannerText.Get("run.label.group", CastingLabel(casting.CastingId), casting.Order + 1,
                        UnitDisplayName(_lastInputs, casting.Origin.IsCasterCentered ? casting.CasterUnitId : casting.Origin.AnchorUnitId));
            }
        }

        public string RunCastingLabel(string id)
        {
            string label;
            return _runLabels.TryGetValue(id, out label) ? label : CastingLabel(id);
        }

        private string DescribeRunReason(string castingId, string code)
        {
            string text;
            string key = castingId + "\0" + code;
            if (_runReasons.TryGetValue(key, out text)) return text;
            text = WorkspaceReasonText.Describe(code);
            if (_lastInputs != null && _lastInputs.Snapshot != null)
            {
                var pool = _lastInputs.Snapshot.ResourcePools.FirstOrDefault(p =>
                    code.StartsWith("resource-pool-exhausted:" + p.PoolKey + ":", StringComparison.Ordinal) ||
                    code == "prepared-slots-exhausted:" + p.PoolKey);
                if (pool != null)
                {
                    ProviderKey providerKey;
                    _runProviders.TryGetValue(castingId, out providerKey);
                    var provider = _lastInputs.Snapshot.Providers.FirstOrDefault(p => p.Key.Equals(providerKey));
                    string resource = pool.Kind == ResourcePoolKind.PreparedSlots ? PlannerText.Get("run.resource.prepared")
                        : pool.Kind == ResourcePoolKind.SpontaneousLevel && provider != null
                            ? PlannerText.Get("run.resource.level", provider.SpellLevel)
                            : pool.Kind == ResourcePoolKind.ItemCharges ? PlannerText.Get("run.resource.item") : PlannerText.Get("run.resource.shared");
                    bool depleted = pool.Remaining == 0;
                    if (pool.Kind == ResourcePoolKind.PreparedSlots && provider != null)
                    {
                        var available = new HashSet<string>(pool.Tokens.Where(t => t.Available).Select(t => t.TokenId));
                        depleted = !pool.Tokens.Any(t => provider.EligibleTokenIds.Contains(t.TokenId) &&
                            available.Contains(t.TokenId) && t.LinkedTokenIds.All(available.Contains));
                    }
                    text = depleted ? PlannerText.Get("run.resource.exhausted", resource)
                        : provider != null && pool.Kind != ResourcePoolKind.PreparedSlots && pool.Remaining < provider.UnitsPerCast
                            ? PlannerText.Get("run.resource.insufficient", resource)
                            : PlannerText.Get("run.resource.prior", resource);
                }
                var enhancement = _lastInputs.Enhancements.FirstOrDefault(e =>
                    code == "enhancement-exhausted:" + e.EnhancementId ||
                    code.StartsWith("enhancement-pool-exhausted:" + e.UsagePoolId + ":", StringComparison.Ordinal));
                if (enhancement != null)
                    text = enhancement.RemainingUses == 0
                        ? PlannerText.Get("run.resource.enhancement.exhausted", enhancement.DisplayName)
                        : PlannerText.Get("run.resource.enhancement.prior", enhancement.DisplayName);
            }
            _runReasons[key] = text;
            return text;
        }

        private void EmitRunLog(IReadOnlyList<string> lines, bool warning)
        {
            try { if (RunLog != null) RunLog(lines, warning); }
            catch (Exception) { /* Feedback cannot change a casting verdict. */ }
        }

        public void ReportRunRefusal(string message)
        {
            RecordGlobalRefusal(message);
            EmitRunLog(new[] { CastingRunPresentation.GameLogRefusal(message) }, true);
        }

        public void RecordRunReport(CastingRunReport report)
        {
            if (report == null) return;
            if (!_reportedRuns.Add(report.RunId)) return;
            LastRunReport = report;
            LastAttemptMessage = null;
            AcceptedRunReporting reporting = _acceptedRunReporting;
            if (reporting != null && reporting.ProjectionId == report.ProjectionId)
            {
                _acceptedRunReporting = null;
                EmitRunLog(CastingRunPresentation.GameLogLines(report,
                    reporting.RoutineName, reporting.Label, reporting.Reason),
                    report.Cancelled || report.Halted || report.Failed != 0 || report.Omitted != 0);
                return;
            }
            EmitRunLog(CastingRunPresentation.GameLogLines(report,
                RoutineDisplayName(report.ScopeRoutineId), RunCastingLabel, DescribeRunReason),
                report.Cancelled || report.Halted || report.Failed != 0 || report.Omitted != 0);
        }

        // The last refused attempt from any route (HUD or planner), shown in
        // the planner footer until a later run reports.
        public string LastAttemptMessage { get; private set; }

        public void RecordAttempt(string message)
        {
            LastAttemptMessage = string.IsNullOrEmpty(message) ? null : message;
        }

        // "Spell (caster -> target)" for results and logs, from the last
        // discovery inputs; falls back to identifiers, never throws.
        public string CastingLabel(string castingId)
        {
            PlannedCasting casting = _authoring.Document.Castings.FirstOrDefault(
                value => value != null && string.Equals(value.CastingId, castingId,
                    StringComparison.Ordinal));
            if (casting == null) return castingId ?? string.Empty;
            string spell = PlannerText.Get("run.label.number", casting.Order + 1);
            if (_lastInputs != null && casting.Ability != null)
            {
                ProviderPlanningOption option = _lastInputs.ProviderOptions.FirstOrDefault(
                    value => value != null && value.Provider != null &&
                        string.Equals(value.Provider.Key.Ability.Canonical,
                            EffectiveRecordAbility(casting, _lastInputs).Canonical, StringComparison.Ordinal));
                if (option != null && !string.IsNullOrWhiteSpace(option.Provider.DisplayName))
                    spell = option.Provider.DisplayName;
            }
            string target = casting.TargetMode == CastingTargetMode.DirectTarget
                ? UnitDisplayName(_lastInputs, casting.DirectTargetUnitId)
                : PlannerText.Get("workspace.card.group");
            if (casting.TargetMode != CastingTargetMode.DirectTarget && casting.Origin != null)
            {
                string originId = casting.Origin.IsCasterCentered
                    ? casting.CasterUnitId : casting.Origin.AnchorUnitId;
                if (!string.IsNullOrEmpty(originId) && _lastInputs != null &&
                    _lastInputs.Snapshot != null && _lastInputs.Snapshot.Units.Any(unit =>
                        unit != null && string.Equals(unit.UnitId, originId, StringComparison.Ordinal)))
                    target = PlannerText.Get("authoring.session.run.centre", UnitDisplayName(_lastInputs, originId));
            }
            return spell + " (" + UnitDisplayName(_lastInputs, casting.CasterUnitId) +
                " -> " + target + ")";
        }

        // Player-facing names of resource pools (whose, and what kind), from
        // the party snapshot the view was built from. Pool keys are internal
        // identifiers and never shown.
        private Dictionary<string, string> _poolLabels =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private Dictionary<string, string> _enhancementPoolLabels =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static void ApplyNames(WorkspaceCastingCard card, Dictionary<string, string> namesByUnit)
        {
            card.ApplyDisplayNames(
                namesByUnit.TryGetValue(card.CasterUnitId ?? string.Empty,
                    out string casterName) ? casterName : null,
                card.DirectTargetUnitId == null ? null
                    : namesByUnit.TryGetValue(card.DirectTargetUnitId,
                        out string targetName) ? targetName : null,
                id => id != null && namesByUnit.TryGetValue(id,
                    out string unitName) ? unitName : id);
        }

        private void RefreshPoolLabels(CastingWorkspaceInputs inputs)
        {
            var labels = new Dictionary<string, string>(StringComparer.Ordinal);
            if (inputs != null)
            {
                var names = inputs.Snapshot.Units.ToDictionary(unit => unit.UnitId,
                    unit => string.IsNullOrWhiteSpace(unit.DisplayName) ? unit.UnitId : unit.DisplayName,
                    StringComparer.Ordinal);
                foreach (ResourcePoolSnapshot pool in inputs.Snapshot.ResourcePools)
                {
                    var drawing = inputs.Snapshot.Providers.Where(value =>
                        string.Equals(value.ResourcePoolKey, pool.PoolKey, StringComparison.Ordinal)).ToList();
                    // A pool shared by several units (item charges) has no
                    // single owner; a prepared pool spans every spell level,
                    // so only a spontaneous pool names its level.
                    var owners = drawing.Select(value => value.Key.CasterUnitId)
                        .Distinct(StringComparer.Ordinal).ToList();
                    var levels = drawing.Select(value => value.SpellLevel).Distinct().ToList();
                    var sourceNames = drawing.Select(value => value.SourceDisplayName)
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .Distinct(StringComparer.Ordinal).ToList();
                    string owner;
                    if (owners.Count != 1 || !names.TryGetValue(owners[0], out owner))
                        owner = null;
                    labels[pool.PoolKey] = WorkspacePoolLabels.Describe(pool.Kind,
                        pool.Kind == ResourcePoolKind.SpontaneousLevel && levels.Count == 1
                            ? levels[0] : (int?)null, owner,
                        sourceNames.Count == 1 ? sourceNames[0] : null);
                }
            }
            _poolLabels = labels;
            // Enhancement pools (rods and the like): whose, and which pool.
            var enhancementLabels = new Dictionary<string, string>(StringComparer.Ordinal);
            if (inputs != null && inputs.Enhancements != null)
            {
                var unitNames = inputs.Snapshot.Units.ToDictionary(unit => unit.UnitId,
                    unit => string.IsNullOrWhiteSpace(unit.DisplayName) ? unit.UnitId : unit.DisplayName,
                    StringComparer.Ordinal);
                foreach (IGrouping<string, CastEnhancementSnapshot> pool in inputs.Enhancements
                    .Where(value => value != null && !string.IsNullOrEmpty(value.UsagePoolId))
                    .GroupBy(value => value.UsagePoolId, StringComparer.Ordinal))
                {
                    var owners = pool.Select(value => value.CasterUnitId).Distinct(StringComparer.Ordinal).ToList();
                    var poolNames = pool.Select(value => value.UsagePoolDisplayName)
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .Distinct(StringComparer.Ordinal).ToList();
                    string owner;
                    if (owners.Count != 1 || !unitNames.TryGetValue(owners[0], out owner)) owner = null;
                    string what = poolNames.Count == 1 ? PlannerText.Get("authoring.session.pool.sourceUses", poolNames[0]) : PlannerText.Get("authoring.session.pool.enhanceUses");
                    enhancementLabels[pool.Key] = owner == null ? what : owner + ": " + what;
                }
            }
            _enhancementPoolLabels = enhancementLabels;
        }

        // A budget row's player-facing name by category (review of
        // f7726c9..1332ed8, P3-D): native pools as above, enhancement pools
        // by owner and pool name, material components by kind.
        internal string BudgetLabel(CastingBudgetLine line)
        {
            if (line == null) return PlannerText.Get("authoring.session.pool.generic");
            switch (line.Category)
            {
                case CastingCostCategory.NativePool:
                    return PoolLabel(line.PoolKey);
                case CastingCostCategory.EnhancementPool:
                    string label;
                    return line.PoolKey != null && _enhancementPoolLabels.TryGetValue(line.PoolKey, out label)
                        ? label : PlannerText.Get("authoring.session.pool.enhanceUses");
                default:
                    return PlannerText.Get("authoring.session.pool.material");
            }
        }

        internal string PoolLabel(string poolKey)
        {
            string label;
            return poolKey != null && _poolLabels.TryGetValue(poolKey, out label) ? label : PlannerText.Get("authoring.session.pool.generic");
        }

        internal string CostLabel(CastingCostLine line)
        {
            string count = line.Units > 1 ? " x" + line.Units : string.Empty;
            switch (line.Category)
            {
                case CastingCostCategory.NativePool:
                    return PoolLabel(line.PoolKey) + (line.Unlimited ? string.Empty : count);
                case CastingCostCategory.Material:
                    return PlannerText.Get("authoring.session.pool.material") + count;
                default:
                    string label;
                    return (line.PoolKey != null && _enhancementPoolLabels.TryGetValue(line.PoolKey, out label)
                        ? label : PlannerText.Get("authoring.session.pool.enhanceUse")) + count;
            }
        }

        public string RoutineDisplayName(string routineId)
        {
            RoutineDefinition routine = _authoring.Document.Routines.FirstOrDefault(
                value => value != null && string.Equals(value.RoutineId, routineId,
                    StringComparison.Ordinal));
            if (routine != null && routine.HasDefaultCaption) return PlannerText.Routine(routine.RoutineId);
            if (routine != null && !string.IsNullOrWhiteSpace(routine.Name)) return routine.Name;
            return string.IsNullOrEmpty(routineId) ? PlannerText.Get("workspace.routine")
                : (routineId == "long" || routineId == "short" || routineId == "important" ? PlannerText.Routine(routineId)
                    : char.ToUpperInvariant(routineId[0]) + routineId.Substring(1));
        }

        // ------------------------------------------------------------------
        // Authoring commands (explicit mutations with disclosed scope)
        // ------------------------------------------------------------------

        // Guarded-qualification seam: adds one exact, recipe-selected casting
        // through the authoring service (an ordinary undoable edit). The
        // player UI never calls it.
        internal AuthoringEditResult AddCastingForRuntime(PlannedCasting casting)
        {
            return _authoring.AddCasting(casting);
        }

        // Guarded qualification only (the shared-recipe witness phase): a
        // Disabled record with the legacy non-blocking omission. Players have
        // no Disable command since 0.4.0 (WP3).
        internal AuthoringEditResult DisableCastingForQualification(string castingId)
        {
            return _authoring.SetCastingState(castingId, CastingAuthoringState.Disabled);
        }

        public AuthoringEditResult AddCastingFromDraft(
            CastingWorkspaceInputs inputs = null)
        {
            // The view supplies fresh discovery inputs at click time; a
            // headless caller may pass them explicitly. Resolution never
            // depends on a prior BuildView having happened.
            if (inputs != null) _lastInputs = inputs;
            // A draft authored without clicking a buff uses the buff shown
            // selected, never "unsourced" (review of 1332ed8..542cd66, P2-2).
            if (string.IsNullOrEmpty(Draft.SourceId) && !string.IsNullOrEmpty(SelectedSourceId))
                Draft.SourceId = SelectedSourceId;
            // The visible controls set source and caster; the exact ability
            // is resolved HERE through the same discovery the plan compiles
            // from (review F1) — callers never compensate privately, and an
            // unresolvable or ambiguous draft is an explained refusal, never
            // a throw out of a UI callback or a substitute casting.
            string draftKey = DraftResolutionKey();
            if (Draft.Ability == null || !string.Equals(draftKey,
                    _resolvedDraftKey, StringComparison.Ordinal))
            {
                // Re-resolve whenever the (source, caster) pair changed, not
                // only when the ability is null: a stale ability or
                // spellbook under a different selection must never survive
                // to an authored record (review F1). Deliberately unresolved
                // intent keeps an explicitly supplied ability (the plan
                // marks it blocked); only a UI draft with no ability at all
                // refuses with an explanation.
                string refusal = ResolveDraftAbility();
                if (refusal != null)
                {
                    if (Draft.Ability == null)
                        return AuthoringEditResult.Refuse(refusal);
                    Draft.SpellbookGuid = null;
                }
            }
            try
            {
                PlannedCasting casting = Draft.Materialize(
                    NextCastingId(), SelectedRoutineId);
                return _authoring.AddCasting(casting);
            }
            catch (ArgumentException exception)
            {
                return AuthoringEditResult.Refuse("draft-invalid:" +
                    exception.Message);
            }
            catch (InvalidOperationException exception)
            {
                return AuthoringEditResult.Refuse("draft-invalid:" +
                    exception.Message);
            }
        }

        // Returns null when the draft ability was resolved; otherwise an
        // explained refusal reason. Resolution writes the ability and its
        // spellbook so Materialize and the compiler see the same option.
        private string ResolveDraftAbility()
        {
            if (_lastInputs == null)
                return "draft-ability-unresolved:no-discovery-inputs";
            string source = string.IsNullOrEmpty(Draft.SourceId)
                ? SelectedSourceId : Draft.SourceId;
            string caster = Draft.CasterUnitId ?? SelectedCasterUnitId;
            if (string.IsNullOrEmpty(caster))
                return "draft-ability-unresolved:no-caster-selected";
            int candidates;
            ProviderPlanningOption option = FindDraftOption(
                _lastInputs, source, caster, out candidates);
            if (candidates == 0)
                return "draft-ability-unresolved:no-provider-for-source-and-caster";
            if (candidates > 1)
                return "draft-ability-unresolved:exact-source-ambiguous:" +
                    candidates;
            Draft.Ability = option.Provider.Key.Ability;
            Draft.SpellbookGuid = option.Provider.Key.SpellbookGuid;
            _draftProviderKey = option.Provider.Key.Canonical;
            _resolvedDraftKey = DraftResolutionKey();
            return null;
        }

        private string DraftResolutionKey()
        {
            string source = string.IsNullOrEmpty(Draft.SourceId)
                ? SelectedSourceId : Draft.SourceId;
            string caster = Draft.CasterUnitId ?? SelectedCasterUnitId;
            return (source ?? string.Empty) + "" + (caster ?? string.Empty);
        }

        // Group-aware focused-casting targeting edit: mode, recipient,
        // origin, and coverage change together through the canonical
        // UpdateFocusedCasting command — never direct-target cloning on a
        // group record (review G2).
        public AuthoringEditResult SetFocusedTargeting(
            CastingTargetMode mode,
            string directTargetUnitId,
            string originAnchorUnitId,
            IEnumerable<string> requiredCoverageUnitIds)
        {
            DropHiddenFocus();
            if (EditingFocusCastingId == null)
                return AuthoringEditResult.Refuse("no-editing-focus");
            PlannedCasting focused = _authoring.Document.Castings
                .FirstOrDefault(value => value != null && string.Equals(
                    value.CastingId, EditingFocusCastingId,
                    StringComparison.Ordinal));
            if (focused == null)
                return AuthoringEditResult.Refuse("focused-casting-missing");
            if (!Enum.IsDefined(typeof(CastingTargetMode), mode))
                return AuthoringEditResult.Refuse("targeting-mode-unsupported");
            string direct = mode == CastingTargetMode.DirectTarget
                ? directTargetUnitId : null;
            CastingOrigin origin = mode == CastingTargetMode.DirectTarget
                ? null
                : mode == CastingTargetMode.AnchoredOrigin
                    ? CastingOrigin.Anchored(originAnchorUnitId)
                    : CastingOrigin.CasterCentered();
            try
            {
                // WP3: the members the group casting was expected to reach,
                // read before the change (prediction, not required intent).
                IReadOnlyList<string> reached = new string[0];
                if (focused.TargetMode != CastingTargetMode.DirectTarget &&
                    mode == CastingTargetMode.DirectTarget && _lastInputs != null)
                {
                    ResolvedCasting before = Compile(_lastInputs, focused.RoutineId, false)
                        .CastingById(focused.CastingId);
                    if (before != null) reached = before.PredictedBeneficiaryUnitIds;
                }
                AuthoringEditResult result = UpdateFocusedCasting(focused.WithTargeting(
                    mode, direct, origin, requiredCoverageUnitIds));
                // Focused re-review: a group casting made single-target names
                // the recipients it no longer reaches (Undo restores them).
                if (result.Applied && focused.TargetMode != CastingTargetMode.DirectTarget &&
                    mode == CastingTargetMode.DirectTarget)
                {
                    List<string> dropped = reached
                        .Where(unitId => !string.Equals(unitId, direct, StringComparison.Ordinal))
                        .Distinct(StringComparer.Ordinal).ToList();
                    if (dropped.Count != 0)
                        return new AuthoringEditResult(true, PlannerText.Get("authoring.target.dropped", string.Join(", ", dropped.Select(unitId => UnitDisplayName(_lastInputs, unitId)).ToArray())), result.Scope, result.AffectedCastingIds);
                }
                return result;
            }
            catch (ArgumentException exception)
            {
                return AuthoringEditResult.Refuse(
                    "targeting-invalid:" + exception.Message);
            }
        }

        // One coherent targeting-shape operation (reviews F3, H2): the
        // candidate state — recipient (given, remembered, or none), anchor,
        // and a SNAPSHOTTED coverage list — resolves completely before any
        // owned state changes, so refusals preserve the entire prior draft
        // and callers may safely pass the draft's own live coverage list.
        public AuthoringEditResult SetDraftTargeting(
            CastingTargetMode mode,
            string directTargetUnitId,
            string originAnchorUnitId,
            IEnumerable<string> requiredCoverageUnitIds)
        {
            if (!Enum.IsDefined(typeof(CastingTargetMode), mode))
                return AuthoringEditResult.Refuse("targeting-mode-unsupported");
            // H2c: snapshot the incoming coverage BEFORE touching the draft —
            // callers legitimately pass Draft.RequiredCoverageUnitIds.
            var coverage = new List<string>();
            foreach (string unitId in requiredCoverageUnitIds ?? new string[0])
                if (!string.IsNullOrWhiteSpace(unitId) &&
                    !coverage.Contains(unitId))
                    coverage.Add(unitId);
            if (mode == CastingTargetMode.DirectTarget)
            {
                string recipient = directTargetUnitId;
                bool restored = false;
                if (string.IsNullOrWhiteSpace(recipient) &&
                    !string.IsNullOrEmpty(_rememberedDirectRecipient))
                {
                    // H2a: the remembered-recipient restore resolves HERE,
                    // before validation, so the Restore control's
                    // null-recipient call can actually reach it.
                    recipient = _rememberedDirectRecipient;
                    restored = true;
                }
                if (string.IsNullOrWhiteSpace(recipient))
                    return AuthoringEditResult.Refuse(
                        "targeting-requires-direct-target:" +
                        "pick a recipient to switch back");
                if (!string.IsNullOrEmpty(Draft.DirectTargetUnitId))
                    _rememberedDirectRecipient = Draft.DirectTargetUnitId;
                Draft.TargetMode = mode;
                Draft.DirectTargetUnitId = recipient;
                Draft.RequiredCoverageUnitIds.Clear();
                Draft.Origin = null;
                return AuthoringEditResult.Accept(
                    restored ? "draft-targeting:restored-recipient"
                        : "draft-targeting",
                    new string[0]);
            }
            if (mode == CastingTargetMode.AnchoredOrigin &&
                string.IsNullOrWhiteSpace(originAnchorUnitId))
                return AuthoringEditResult.Refuse("targeting-requires-anchor");
            if (!string.IsNullOrEmpty(Draft.DirectTargetUnitId))
                _rememberedDirectRecipient = Draft.DirectTargetUnitId;
            Draft.TargetMode = mode;
            Draft.DirectTargetUnitId = null;
            Draft.RequiredCoverageUnitIds.Clear();
            foreach (string unitId in coverage)
                Draft.RequiredCoverageUnitIds.Add(unitId);
            Draft.Origin = mode == CastingTargetMode.AnchoredOrigin
                ? CastingOrigin.Anchored(originAnchorUnitId)
                : CastingOrigin.CasterCentered();
            return AuthoringEditResult.Accept("draft-targeting", new string[0]);
        }

        private PlannedCasting FocusedCasting()
        {
            return EditingFocusCastingId == null ? null : PartyCastings
                .FirstOrDefault(value => value != null && string.Equals(
                    value.CastingId, EditingFocusCastingId, StringComparison.Ordinal));
        }

        // Final review B3: the next casting uses exactly this provider (its
        // caster, and its spellbook level, item or ability), so a caster who
        // can cast the buff in several ways can still author it.
        public AuthoringEditResult ChooseDraftProvider(string providerKey,
            CastingWorkspaceInputs inputs = null)
        {
            if (inputs != null) _lastInputs = inputs;
            string source = string.IsNullOrEmpty(Draft.SourceId) ? SelectedSourceId : Draft.SourceId;
            ProviderPlanningOption option = FindProviderOption(_lastInputs, source, providerKey);
            if (option == null)
                return AuthoringEditResult.Refuse("provider-unavailable:" + providerKey);
            if (TwinCount(_lastInputs, option.Provider.Key) > 1)
                return AuthoringEditResult.Refuse("provider-not-pinnable:" + providerKey);
            if (!string.IsNullOrEmpty(_draftProviderKey) &&
                !string.Equals(_draftProviderKey, option.Provider.Key.Canonical,
                    StringComparison.Ordinal))
                ClearDraftTransientChoices();
            ChooseDraftCaster(option.Provider.Key.CasterUnitId);
            Draft.Ability = option.Provider.Key.Ability;
            Draft.SpellbookGuid = option.Provider.Key.SpellbookGuid;
            _draftProviderKey = option.Provider.Key.Canonical;
            _resolvedDraftKey = DraftResolutionKey();
            return AuthoringEditResult.Accept("draft-provider", new string[0]);
        }

        // Final review B2/B3: the focused casting is cast by exactly this
        // provider instead - its caster, ability and spellbook change
        // together and everything else stays. This is how an imported
        // casting whose old plan let the planner pick any caster gets its
        // caster in place. Enhancements belong to their caster (a rod in
        // someone's pack), so only those the new caster has are kept.
        public AuthoringEditResult SetFocusedProvider(string providerKey,
            CastingWorkspaceInputs inputs = null)
        {
            if (inputs != null) _lastInputs = inputs;
            if (EditingFocusCastingId == null)
                return AuthoringEditResult.Refuse("no-editing-focus");
            PlannedCasting focused = FocusedCasting();
            if (focused == null)
                return AuthoringEditResult.Refuse("focused-casting-missing");
            ProviderPlanningOption option = FindProviderOption(_lastInputs, focused.SourceId, providerKey);
            if (option == null)
                return AuthoringEditResult.Refuse("provider-unavailable:" + providerKey);
            ProviderKey key = option.Provider.Key;
            if (TwinCount(_lastInputs, key) > 1)
                return AuthoringEditResult.Refuse("provider-not-pinnable:" + providerKey);
            // An item's or ability's source has no spellbook ("" in the key,
            // null in the casting); both mean none (re-review).
            string keyBook = string.IsNullOrEmpty(key.SpellbookGuid) ? null : key.SpellbookGuid;
            string focusedBook = string.IsNullOrEmpty(focused.SpellbookGuid) ? null : focused.SpellbookGuid;
            bool sameCaster = string.Equals(focused.CasterUnitId, key.CasterUnitId, StringComparison.Ordinal);
            if (sameCaster && focused.Ability != null && string.Equals(focused.Ability.Canonical,
                    key.Ability.Canonical, StringComparison.Ordinal) &&
                string.Equals(focusedBook, keyBook, StringComparison.Ordinal))
                return AuthoringEditResult.Refuse("provider-unchanged");
            // Re-review: the same caster keeps every enhancement (a rod not
            // discovered right now stays visible as unavailable); another
            // caster keeps only the ones it has, and the edit names the ones
            // it could not take (Undo restores them).
            List<AuthoredEnhancementSelection> kept;
            var dropped = new List<string>();
            if (sameCaster)
                kept = focused.Enhancements.Where(value => value != null).ToList();
            else
            {
                HashSet<string> owned = EnhancementIdsOf(key.CasterUnitId);
                kept = focused.Enhancements.Where(value => value != null && owned.Contains(value.EnhancementId)).ToList();
                dropped.AddRange(focused.Enhancements.Where(value => value != null && !owned.Contains(value.EnhancementId))
                    .Select(value => EnhancementName(value.EnhancementId)));
            }
            AuthoringEditResult result;
            try
            {
                result = UpdateFocusedCasting(focused.WithProvider(key.CasterUnitId, key.Ability,
                    keyBook, kept));
            }
            catch (ArgumentException exception)
            {
                return AuthoringEditResult.Refuse("provider-invalid:" + exception.Message);
            }
            if (result.Applied && key.Ability.SourceKind == SourceKind.Item)
                LogItemSource("reassigned;casting=" + focused.CastingId + ";caster=" + key.CasterUnitId +
                    ";from=" + focused.Ability.SourceKind + ":" + focused.Ability.SpecialSourceId +
                    ";to=" + key.Ability.SpecialSourceId + ";live=" + key.SourceInstanceId);
            if (result.Applied && dropped.Count != 0)
                return new AuthoringEditResult(true, (dropped.Count == 1 ? PlannerText.Get("authoring.session.providerDropped.one", string.Join(", ", dropped))
                    : PlannerText.Get("authoring.session.providerDropped.many", string.Join(", ", dropped))), result.Scope, result.AffectedCastingIds);
            return result;
        }

        // Final review B2: skip the casting while its effect is already on
        // the target, or cast it again anyway.
        public AuthoringEditResult SetFocusedRecastPolicy(ExistingEffectPolicy policy)
        {
            PlannedCasting focused = FocusedCasting();
            if (focused == null)
                return AuthoringEditResult.Refuse("no-editing-focus");
            if (focused.ExistingEffectPolicy == policy)
                return AuthoringEditResult.Refuse("recast-policy-unchanged");
            return UpdateFocusedCasting(focused.WithExistingEffectPolicy(policy));
        }

        // Final review B2: move the focused casting to the end of another
        // routine, or one place earlier or later in its own.
        public AuthoringEditResult MoveFocusedCastingToRoutine(string routineId)
        {
            PlannedCasting focused = FocusedCasting();
            if (focused == null)
                return AuthoringEditResult.Refuse("no-editing-focus");
            if (string.Equals(focused.RoutineId, routineId, StringComparison.Ordinal))
                return AuthoringEditResult.Refuse("routine-unchanged");
            int count = _authoring.Document.Castings.Count(value => value != null &&
                string.Equals(value.RoutineId, routineId, StringComparison.Ordinal));
            return MoveFocusedCasting(routineId, count);
        }

        // One step past the next casting of the current party. Hidden
        // castings in between keep their order among themselves.
        public AuthoringEditResult MoveFocusedCastingWithinRoutine(int delta)
        {
            PlannedCasting focused = FocusedCasting();
            if (focused == null)
                return AuthoringEditResult.Refuse("no-editing-focus");
            List<PlannedCasting> routine = _authoring.Document.Castings.Where(value =>
                value != null && string.Equals(value.RoutineId, focused.RoutineId,
                    StringComparison.Ordinal)).ToList();
            CurrentPartyPlanView party = PartyView(_lastInputs);
            int position = routine.FindIndex(value => string.Equals(value.CastingId,
                focused.CastingId, StringComparison.Ordinal)) + delta;
            while (position >= 0 && position < routine.Count && party.Hides(routine[position].CastingId))
                position += delta < 0 ? -1 : 1;
            if (position < 0) return AuthoringEditResult.Refuse("already-first");
            if (position >= routine.Count) return AuthoringEditResult.Refuse("already-last");
            return MoveFocusedCasting(focused.RoutineId, position);
        }

        public AuthoringEditResult UpdateFocusedCasting(PlannedCasting replacement)
        {
            DropHiddenFocus();
            if (EditingFocusCastingId == null)
                return AuthoringEditResult.Refuse("no-editing-focus");
            if (!string.Equals(replacement.CastingId, EditingFocusCastingId,
                    StringComparison.Ordinal))
                return AuthoringEditResult.Refuse(
                    "replacement-does-not-match-focus:" + replacement.CastingId);
            return _authoring.UpdateCasting(replacement);
        }

        public AuthoringEditResult RemoveFocusedCasting()
        {
            DropHiddenFocus();
            if (EditingFocusCastingId == null)
                return AuthoringEditResult.Refuse("no-editing-focus");
            AuthoringEditResult result = _authoring.RemoveCasting(
                EditingFocusCastingId);
            if (result.Applied)
                // A removed record must not leave a stale focus id behind
                // (review F4).
                EditingFocusCastingId = null;
            return result;
        }

        public AuthoringEditResult MoveFocusedCasting(
            string targetRoutineId, int targetPosition)
        {
            DropHiddenFocus();
            if (EditingFocusCastingId == null)
                return AuthoringEditResult.Refuse("no-editing-focus");
            return _authoring.MoveCasting(
                EditingFocusCastingId, targetRoutineId, targetPosition);
        }

        // WP3 (0.4.0): the normal way to stop casting something is to remove
        // it; no new Disabled record is authored. A Disabled record an
        // earlier version saved stays readable, keeps its non-blocking
        // omission and can be removed. Marking a genuine Draft Ready stays.
        public AuthoringEditResult SetFocusedCastingState(CastingAuthoringState state)
        {
            DropHiddenFocus();
            if (EditingFocusCastingId == null)
                return AuthoringEditResult.Refuse("no-editing-focus");
            if (state == CastingAuthoringState.Disabled)
                return AuthoringEditResult.Refuse("disable-retired:remove-the-casting-instead");
            return _authoring.SetCastingState(EditingFocusCastingId, state);
        }

        public bool Undo()
        {
            int revision = _authoring.CurrentRevision;
            bool undone = _authoring.Undo();
            if (undone) NoteUndoForSpellbookReconciliation(revision);
            return undone;
        }

        // ------------------------------------------------------------------
        // Persistence (candidate storage; one canonical writer)
        // ------------------------------------------------------------------

        public void Save()
        {
            if (PersistenceBlocked)
                throw new InvalidOperationException(
                    "Candidate persistence is blocked: " + (LegacyImportBlocked ? "legacy-import" : LoadStatus.ToString()) +
                    " " + LoadWarning);
            // The loaded (or imported) player settings are written back
            // unchanged unless the player changed them - never reset to
            // defaults by a document save.
            SaveProfile();
            _savedIntentSignature = DocumentIntentSignature();
            // The primary is now written and current: a notice about a
            // missing file and a loaded backup no longer applies.
            LoadStatus = CastingPlanLoadStatus.Loaded;
            LoadWarning = string.Empty;
        }

        // Canonical authored-document comparison (review G5): the EXISTING
        // serialization model — every persisted authored field including
        // targeting-modifier parameters, exact sources, policies, and the
        // ordered routine definitions — not a selectively maintained
        // delimiter string. Derived observations are excluded by the
        // profile model itself.
        public string DocumentIntentSignature()
        {
            return ProfileIntentSignature(CampaignId, CastingPlanProfile.FromDocument(
                _authoring.Document, _uiSettings, _executionSettings));
        }

        // Canonical authored-plan content without UI or execution settings.
        // Qualification uses this to distinguish the one expected policy
        // setting write from any unintended assignment/variant/modifier/
        // enhancement or authored-order change.
        public string AuthoredPlanIntentSignature()
        {
            CastingPlanProfile profile = CastingPlanProfile.FromDocument(_authoring.Document);
            return Newtonsoft.Json.JsonConvert.SerializeObject(new
            {
                campaignId = profile.CampaignId,
                routines = profile.Routines,
                castings = profile.Castings,
                importNotices = profile.ImportNotices,
                acknowledgedImportNotices = profile.AcknowledgedImportNotices
            }, Newtonsoft.Json.Formatting.None);
        }

        // What a fresh session would read for this campaign, as the same
        // intent signature (a plain read: no import, no session), so the
        // in-game reload compares disk with what was saved, not the retained
        // session with itself (review of 1332ed8..542cd66, P2-1).
        // One casting exactly as a FRESH read of the stored plan reports it
        // (a new repository over this session's mod path: what a restart
        // loads), or null with the load status.
        internal PlannedCasting PersistedCastingForRuntime(string castingId, out string status)
        {
            CastingPlanLoadResult loaded = new CastingPlanRepository(_storage).Load(CampaignId);
            status = loaded.Status.ToString();
            if (loaded.Status != CastingPlanLoadStatus.Loaded || loaded.Profile == null) return null;
            return loaded.Profile.ToDocument().Castings.FirstOrDefault(value => value != null &&
                string.Equals(value.CastingId, castingId, StringComparison.Ordinal));
        }

        internal static string SavedIntentSignature(ProfileStorage storage, string campaignId, out string status)
        {
            CastingPlanLoadResult loaded = new CastingPlanRepository(storage).Load(campaignId);
            status = loaded.Status.ToString();
            if (loaded.Status != CastingPlanLoadStatus.Loaded || loaded.Profile == null) return null;
            CastingPlanProfile profile = loaded.Profile;
            UiProfile ui = profile.Ui == null ? UiProfile.Default()
                : new UiProfile { Scale = profile.Ui.Scale, Hotkey = profile.Ui.Hotkey };
            ExecutionProfile execution = profile.Execution == null
                ? ExecutionProfile.Default() : CopyOf(profile.Execution);
            return ProfileIntentSignature(campaignId,
                CastingPlanProfile.FromDocument(profile.ToDocument(), ui, execution));
        }

        private static string ProfileIntentSignature(string campaignId, CastingPlanProfile profile)
        {
            // Normalize the volatile schema stamp so equality reflects
            // CONTENT, and stamp the campaign binding explicitly.
            profile.SchemaVersion = 0;
            return campaignId + "" +
                Newtonsoft.Json.JsonConvert.SerializeObject(
                    profile, Newtonsoft.Json.Formatting.None,
                    new Newtonsoft.Json.JsonSerializerSettings
                    {
                        NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore,
                        Converters = { new Newtonsoft.Json.Converters.StringEnumConverter() }
                    });
        }

        // True when authored intent differs from the last explicitly saved
        // (or loaded) document — the dirty-state contract for close/reopen
        // preservation (review F6).
        public bool IsDirty
        {
            get { return _availabilityMigrationPending || !string.Equals(DocumentIntentSignature(),
                _savedIntentSignature ?? string.Empty,
                StringComparison.Ordinal); }
        }

        public CastingPlanLoadStatus Reload()
        {
            CancelClearPlan();
            LeaveProblemNavigation();
            CastingPlanLoadResult loaded = _repository.Load(CampaignId);
            LastReloadNote = null;
            StorageHold = loaded.Hold;
            // Re-review, then focused re-review: with no plan file on disk
            // (never saved, moved aside after it could not be read, or a
            // classic import that was blocked and may now be repaired) a
            // reload is a first open again. Saving is allowed unless the
            // classic import is still blocked; the classic plan is imported,
            // into the castings added in this session when there are any
            // (never replacing them); nothing is discarded.
            if (loaded.Status == CastingPlanLoadStatus.Absent)
            {
                LegacyImportBlocked = false;
                LegacyImportBlockReason = null;
                PersistenceBlocked = false;
                LoadStatus = CastingPlanLoadStatus.Absent;
                LoadWarning = string.Empty;
                LoadSourcePath = string.Empty;
                ImportReport = null;
                bool unsaved = _authoring.Document.Castings.Count != 0;
                CastingPlanDocument next = MigrateLegacyOrEmpty(CampaignId, _legacyGroupings,
                    unsaved ? _authoring.Document : null);
                bool imported = !LegacyImportBlocked && LoadStatus == CastingPlanLoadStatus.Loaded;
                if (imported || !unsaved)
                {
                    ReplaceAuthoring(new CastingAuthoringService(next));
                    EditingFocusCastingId = null;
                }
                // Only a plan written by the import is saved; anything else
                // added or changed here stays unsaved until Save.
                if (imported) _savedIntentSignature = DocumentIntentSignature();
                if (imported || !unsaved) _autosaveStatus = null;
                if (unsaved) LastReloadNote = imported ? "imported-into-unsaved" : "kept-unsaved";
                RaiseCastingIdMark(_authoring.Document.Castings.Select(value => value.CastingId));
                LogLoad("reload");
                return LoadStatus;
            }
            LoadStatus = loaded.Status;
            LoadWarning = loaded.Warning;
            LoadSourcePath = loaded.SourcePath;
            switch (loaded.Status)
            {
                case CastingPlanLoadStatus.Loaded:
                case CastingPlanLoadStatus.RecoveredFromBackup:
                    ReplaceAuthoring(new CastingAuthoringService(
                        loaded.Profile.ToDocument()));
                    AdoptSettings(loaded.Profile);
                    NoteRetiredSemantics(loaded.Profile);
                    PersistenceBlocked = false;
                    LegacyImportBlocked = false;
                    LegacyImportBlockReason = null;
                    // An earlier refusal was about the document just replaced.
                    _autosaveStatus = null;
                    // Focus cannot survive a document swap (review F4).
                    EditingFocusCastingId = null;
                    _savedIntentSignature = DocumentIntentSignature();
                    RaiseCastingIdMark(_authoring.Document.Castings.Select(value => value.CastingId));
                    break;
                default:
                    PersistenceBlocked = true;
                    LegacyImportBlocked = false;
                    LegacyImportBlockReason = null;
                    break;
            }
            LogLoad("reload");
            return loaded.Status;
        }

        // Focused re-review: whether the focused casting's buff is cast on a
        // group (true) or on one target (false) by the compiler's own rule,
        // or unknown (null); the focused single/group switch offers only the
        // mode that buff can use.
        public bool? FocusedCastingIsGroupAbility(CastingWorkspaceInputs inputs)
        {
            PlannedCasting focused = FocusedCasting();
            if (focused == null || inputs == null || inputs.EffectsBySource == null) return null;
            EffectExpression expression;
            if (!inputs.EffectsBySource.TryGetValue(focused.SourceId, out expression) &&
                (focused.Ability == null ||
                    !inputs.EffectsBySource.TryGetValue(focused.Ability.Canonical, out expression)))
                return null;
            CastGroupingKind grouping;
            if (!EffectExpressionTargetAnalysis.TryGetGrouping(expression, out grouping)) return null;
            return grouping == CastGroupingKind.MassConfiguredTargets;
        }

        // ------------------------------------------------------------------
        // Internals
        // ------------------------------------------------------------------

        private ExplicitCastingPlan Compile(
            CastingWorkspaceInputs inputs, string routineScope, bool projectEffects)
        {
            if (inputs == null) throw new ArgumentNullException("inputs");
            _lastInputs = inputs;
            EnsureCalculationCache(inputs);
            string key = (routineScope ?? "\0") +
                (projectEffects ? "\u0001project" : "\u0001plain");
            ExplicitCastingPlan cached;
            if (_compiledPlans.TryGetValue(key, out cached)) return cached;
            // Only the current party's castings take part: a hidden one
            // reserves nothing, projects nothing and blocks nothing.
            CurrentPartyPlanView party = PartyView(inputs);
            ExplicitCastingPlan plan = WithForgottenSpells(party.WithSavedPositions(_compiler.Compile(
                party.Document, inputs.Snapshot, inputs.ProviderOptions,
                inputs.EffectsBySource, inputs.Enhancements,
                routineScope, inputs.TargetingModifiers, projectEffects,
                inputs.LiveEffects, StrictInstant)), inputs, party);
            _compiledPlans[key] = plan;
            CompilationCountForRuntime++;
            LogItemSourceResolutions(plan, inputs);
            return plan;
        }

        // Diagnostic sink for item-source resolution (the mod log, not the
        // in-game log). A line is written only when a casting's result
        // changes, never on an ordinary refresh.
        public Action<string> DiagnosticLog { get; set; }
        private readonly Dictionary<string, string> _itemSourceLogged =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private void LogItemSourceResolutions(ExplicitCastingPlan plan, CastingWorkspaceInputs inputs)
        {
            if (DiagnosticLog == null) return;
            foreach (ResolvedCasting casting in plan.Castings.Where(ItemSourceResolution.IsItemRelated))
            {
                string line = ItemSourceResolution.Describe(casting, inputs.Snapshot.Providers);
                string previous;
                if (_itemSourceLogged.TryGetValue(casting.CastingId, out previous) &&
                    string.Equals(previous, line, StringComparison.Ordinal))
                    continue;
                _itemSourceLogged[casting.CastingId] = line;
                LogItemSource("resolution;" + line);
            }
        }

        private void LogItemSource(string detail)
        {
            try { if (DiagnosticLog != null) DiagnosticLog("[KBP-ITEM-SOURCE] " + detail); }
            catch (Exception) { }
        }

        private CastingForecast ForecastOnePass(CastingWorkspaceInputs inputs)
        {
            if (inputs == null) throw new ArgumentNullException("inputs");
            _lastInputs = inputs;
            EnsureCalculationCache(inputs);
            if (_cachedOnePassForecast != null) return _cachedOnePassForecast;
            CurrentPartyPlanView party = PartyView(inputs);
            CastingForecast forecast = _forecast.ForecastOnePass(
                party.Document, inputs.Snapshot, inputs.ProviderOptions,
                inputs.EffectsBySource, inputs.Enhancements,
                inputs.TargetingModifiers, StrictInstant);
            _cachedOnePassForecast = new CastingForecast(forecast.ScopeRoutineId, forecast.RoutineSequence,
                WithForgottenSpells(party.WithSavedPositions(forecast.Plan), inputs, party), forecast.Assumptions);
            ForecastCountForRuntime++;
            return _cachedOnePassForecast;
        }

        private void EnsureCalculationCache(CastingWorkspaceInputs inputs)
        {
            int revision = _authoring.CurrentRevision;
            bool strict = StrictInstant;
            if (ReferenceEquals(_calculationCacheAuthoring, _authoring) &&
                ReferenceEquals(_calculationCacheInputs, inputs) &&
                _calculationCacheRevision == revision &&
                _calculationCacheStrictInstant == strict)
                return;
            _calculationCacheAuthoring = _authoring;
            _calculationCacheInputs = inputs;
            _calculationCacheRevision = revision;
            _calculationCacheStrictInstant = strict;
            _compiledPlans.Clear();
            _cachedOnePassForecast = null;
        }

        // WP4: Instant mode is strict. A casting with no qualified instant
        // route is Not Ready while Instant is selected (never animated).
        private bool StrictInstant
        {
            get { return string.Equals(_executionSettings.Mode, "instant", StringComparison.Ordinal); }
        }

        // Guarded-scenario seam: the same deterministic compile Apply uses
        // (read-only; projectEffects=false), for evidence like the physical
        // scenario's published plan digest.
        internal ExplicitCastingPlan CompileForRuntime(
            CastingWorkspaceInputs inputs, string routineScope)
        {
            return Compile(inputs, routineScope, false);
        }

        private WorkspaceApplyResult RefusedInFlight(CastingApplyDecision decision)
        {
            return new WorkspaceApplyResult(
                false, "submission-already-in-flight", decision, null);
        }

        private string FirstSourceId(CastingWorkspaceInputs inputs)
        {
            PlannedCasting first = PartyView(inputs).Castings.FirstOrDefault();
            if (first != null) return first.SourceId;
            // With nothing authored, the initial selection is the first
            // buff of the grid (alphabetical), not a blank buff list (review
            // C1).
            if (inputs == null || inputs.ProviderOptions == null ||
                inputs.EffectsBySource == null || inputs.ProviderOptions.Count == 0)
                return string.Empty;
            WorkspaceSourceOption firstShown = BuildSourceOptions(inputs, null).FirstOrDefault();
            if (firstShown != null) return firstShown.SourceId;
            ProviderPlanningOption firstOption = inputs.ProviderOptions
                .Where(value => value != null && value.Provider != null)
                .OrderBy(value => value.Provider.Key.Canonical, StringComparer.Ordinal)
                .First();
            return SourceIdsForAbility(inputs, firstOption.Provider.Key.Ability)
                .OrderBy(value => value, StringComparer.Ordinal).FirstOrDefault() ?? string.Empty;
        }

        // Eligible casters for a source derive from the DISCOVERED provider
        // options, so a fresh buff shows its casters before anything is
        // authored (review C1). Every exact provider in the catalogue source
        // is eligible, including independently scanned identical item copies.
        // Plan-derived readiness stays separate and untouched.
        private static HashSet<string> CapableCasterUnitIdsForSource(
            CastingWorkspaceInputs inputs, string selectedSource)
        {
            var capable = new HashSet<string>(StringComparer.Ordinal);
            if (inputs == null || inputs.ProviderOptions == null ||
                inputs.EffectsBySource == null ||
                string.IsNullOrEmpty(selectedSource) ||
                !inputs.EffectsBySource.ContainsKey(selectedSource))
                return capable;
            foreach (ProviderPlanningOption option in inputs.ProviderOptions)
            {
                if (option == null || option.Provider == null) continue;
                if (!OptionServesSource(inputs, option, selectedSource)) continue;
                capable.Add(option.Provider.Key.CasterUnitId);
            }
            return capable;
        }

        private List<WorkspaceCasterRow> BuildCasterRows(
            ExplicitCastingPlan plan, CastingWorkspaceInputs inputs,
            string selectedSource)
        {
            // Capability per caster for the selected buff, separated from
            // this plan's current readiness reasons for that caster.
            HashSet<string> capableIds =
                CapableCasterUnitIdsForSource(inputs, selectedSource);
            var rows = new List<WorkspaceCasterRow>();
            foreach (UnitSnapshot unit in inputs.Snapshot.Units)
            {
                bool capable = capableIds.Contains(unit.UnitId);
                List<string> reasons = plan.Castings
                    .Where(value => value.CasterUnitId == unit.UnitId)
                    .SelectMany(value => value.ReadinessReasons)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(value => value, StringComparer.Ordinal).ToList();
                rows.Add(new WorkspaceCasterRow(
                    unit.UnitId, unit.DisplayName, capable, reasons,
                    unit.UnitId == SelectedCasterUnitId));
            }
            return rows;
        }

        // Castings lane scope: the selected buff's castings (default), or
        // every casting in the selected routine — the whole plan for that
        // routine, like Bubble Buffs' "Only Requested" overview. Browsing
        // scope never mutates the document.
        public bool ShowWholeRoutine { get; set; }

        private List<WorkspaceCastingCard> BuildCards(
            ExplicitCastingPlan plan, string selectedSource)
        {
            return BuildCards(plan, selectedSource, ShowWholeRoutine);
        }

        private List<WorkspaceCastingCard> BuildCards(
            ExplicitCastingPlan plan, string selectedSource, bool wholeRoutine)
        {
            var cards = new List<WorkspaceCastingCard>();
            foreach (ResolvedCasting casting in plan.Castings
                .Where(value => wholeRoutine
                    ? string.Equals(value.RoutineId, SelectedRoutineId,
                        StringComparison.Ordinal)
                    : string.Equals(value.SourceId, selectedSource,
                        StringComparison.Ordinal)))
            {
                string modeLabel;
                string originLabel = string.Empty;
                switch (casting.TargetMode)
                {
                    case CastingTargetMode.CasterCenteredOrigin:
                        modeLabel = PlannerText.Get("authoring.session.mode.caster");
                        originLabel = "Origin: caster";
                        break;
                    case CastingTargetMode.AnchoredOrigin:
                        modeLabel = PlannerText.Get("authoring.session.mode.anchor");
                        originLabel = "Origin: " + casting.Origin.AnchorUnitId;
                        break;
                    default:
                        modeLabel = PlannerText.Get("authoring.session.mode.direct");
                        break;
                }
                cards.Add(new WorkspaceCastingCard(
                    casting.CastingId, casting.RoutineId, casting.Order,
                    casting.CasterUnitId, casting.SourceId, modeLabel,
                    casting.DirectTargetUnitId, originLabel,
                    casting.RequiredCoverageUnitIds,
                    casting.PredictedBeneficiaryUnitIds,
                    casting.CoverageGaps.Select(gap => gap.UnitId).ToList(),
                    casting.Enhancements
                        .Select(value => value.EnhancementId +
                            (value.Required ? PlannerText.Get("authoring.session.required") : PlannerText.Get("authoring.session.optional")))
                        .ToList(),
                    casting.Cost.Select(CostLabel).ToList(),
                    casting.Readiness, casting.ReadinessReasons,
                    casting.CastingId == EditingFocusCastingId));
                cards[cards.Count - 1].ApplyRoutineName(RoutineDisplayName(casting.RoutineId));
                if (casting.Provenance != null)
                    cards[cards.Count - 1].ApplyReviewItems(
                        casting.Provenance.UnresolvedReviewItems,
                        casting.Provenance.ResolvedReviewItems);
                cards[cards.Count - 1].ApplyExecutionDetail(
                    ExplicitCastingStepConverter.StandardExecutionLimitation(casting,
                        TargetingModifierEnhancementMap(_lastInputs)),
                    casting.ExistingEffectNotes);
                CastingOutcomeEntry lastRun = LastRunReport == null ? null
                    : LastRunReport.Entries.FirstOrDefault(entry => string.Equals(
                        entry.CastingId, casting.CastingId, StringComparison.Ordinal));
                cards[cards.Count - 1].ApplyLastRun(
                    CastingRunPresentation.DescribeEntry(lastRun));
            }
            return cards;
        }

        private CastingPlanDocument NewDocument()
        {
            return new CastingPlanDocument(CampaignId,
                new[]
                {
                    new RoutineDefinition("long", "Long", true),
                    new RoutineDefinition("important", "Important", true),
                    new RoutineDefinition("short", "Short", true)
                },
                new PlannedCasting[0]);
        }

        // Final review B7: an id is never issued twice in a session. A new
        // casting gets an id above every id the document, the last run or
        // an earlier Add has used, so its card never shows the run of a
        // removed casting that once had the same id.
        private int _highestIssuedCastingIndex;

        // Re-review: the mark is raised by every id the session has seen - a
        // loaded or reloaded plan's and a run's - not only by the ids it
        // issued (a removed casting's id was seen when it entered the plan).
        private void RaiseCastingIdMark(IEnumerable<string> ids)
        {
            foreach (string id in ids ?? new string[0])
            {
                int index;
                if (id != null && id.StartsWith("cast-", StringComparison.Ordinal) &&
                    int.TryParse(id.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture,
                        out index) && index > _highestIssuedCastingIndex)
                    _highestIssuedCastingIndex = index;
            }
        }

        private string NextCastingId()
        {
            RaiseCastingIdMark(_authoring.Document.Castings.Select(value => value.CastingId)
                .Concat(LastRunReport == null ? new string[0]
                    : LastRunReport.Entries.Select(entry => entry.CastingId)));
            int highest = _highestIssuedCastingIndex;
            string candidate;
            do
            {
                highest++;
                candidate = "cast-" + highest;
            }
            while (_authoring.Document.Castings.Any(
                value => value.CastingId == candidate));
            _highestIssuedCastingIndex = highest;
            return candidate;
        }
    }

    // Player-facing defaults for the NEXT casting. Carrying defaults
    // forward never edits existing castings; Materialize builds one new
    // record from the current values.
    public sealed class CastingDraft
    {
        public string SourceId { get; set; }
        public AbilityKey Ability { get; set; }
        public string CasterUnitId { get; set; }
        public string SpellbookGuid { get; set; }
        public CastingTargetMode TargetMode { get; set; }
        public string DirectTargetUnitId { get; set; }
        public CastingOrigin Origin { get; set; }
        public List<string> RequiredCoverageUnitIds { get; } = new List<string>();
        public List<TargetingModifierSelection> TargetingModifiers { get; } =
            new List<TargetingModifierSelection>();
        public List<AuthoredEnhancementSelection> Enhancements { get; } =
            new List<AuthoredEnhancementSelection>();
        // New castings are Ready by default: a fully specified Add should
        // produce a casting that will run (first supervised session: the
        // extra Draft->Ready toggle was a stumbling block). A draft that
        // cannot be Ready (no caster) is refused with its reason.
        public CastingAuthoringState State { get; set; } =
            CastingAuthoringState.Ready;
        // Final review B2: whether the new casting is skipped while its
        // effect is already on the target (the default) or cast again.
        public ExistingEffectPolicy ExistingEffectPolicy { get; set; } =
            ExistingEffectPolicy.SkipAlreadyActive;

        internal PlannedCasting Materialize(string castingId, string routineId)
        {
            if (string.IsNullOrWhiteSpace(castingId))
                throw new ArgumentException("Casting ID is required.", "castingId");
            return new PlannedCasting(
                castingId, routineId, 0,
                string.IsNullOrWhiteSpace(SourceId) ? "unsourced" : SourceId,
                Ability ?? throw new InvalidOperationException(
                    "The draft needs an ability before it can become a casting."),
                CasterUnitId, SpellbookGuid, TargetMode, DirectTargetUnitId,
                Origin, RequiredCoverageUnitIds, TargetingModifiers,
                Enhancements, ExistingEffectPolicy, null,
                // A brand-new casting is a draft or ready intent; parking a
                // record before it exists is not a meaningful action.
                State == CastingAuthoringState.Disabled
                    ? CastingAuthoringState.Draft
                    : State,
                null);
        }
    }
}
