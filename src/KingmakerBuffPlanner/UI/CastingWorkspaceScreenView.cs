using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kingmaker.Blueprints;
using Kingmaker.UI;
using Kingmaker.UnitLogic.Abilities.Blueprints;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Identity;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.Planning;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KingmakerBuffPlanner.UI
{
    // The casting-first workspace as the addendum v1.1 casting graph: a
    // narrow buff catalogue; for the selected buff, the casters with their
    // exact sources and what the whole plan leaves of each, one ink line and
    // one chip per planned casting, and the targets; the selected casting's
    // inspector; the two labelled budgets and the actions in the footer.
    //
    // The view renders CastingWorkspaceSession.BuildGraph read models and
    // sends session commands. It keeps no planner state of its own: no
    // counter, no targeting or budget rule, no persisted geometry. Lines and
    // chips are recomputed only on a refresh (a command, a selection, a
    // resize), never per frame.
    internal sealed partial class CastingWorkspaceScreenView : IDisposable
    {
        internal const string RootName = "KingmakerBuffPlanner.CastingWorkspaceRoot";

        private static readonly Color Ink = new Color(0.20f, 0.14f, 0.10f, 0.85f);
        private static readonly Color InkFaint = new Color(0.20f, 0.14f, 0.10f, 0.35f);
        // The inks the contrast tests measure on the paper (WP7).
        private static readonly Color Burgundy = KingmakerUiFactory.ToColor(PlannerParchmentPalette.Burgundy);
        private static readonly Color BlockedInk = KingmakerUiFactory.ToColor(PlannerParchmentPalette.BlockedInk, 0.95f);
        private static readonly Color LegalInk = KingmakerUiFactory.ToColor(PlannerParchmentPalette.LegalInk, 0.95f);
        // Native UI finish (UI-04): fine ink lines; the selected one heavier.
        private const float LineThickness = 1.5f;
        private const float SelectedLineThickness = 3f;
        private const float CorridorThickness = 24f;

        private readonly CastingWorkspaceSession _session;
        private readonly Func<CastingWorkspaceInputs> _inputs;
        private readonly Func<CastingWorkspaceInputs> _freshInputs;
        // The only reader of the two above.
        private WorkspaceDisplaySnapshot _shown;
        // Who is in the party at this moment, by ID; for the one edit that
        // must not trust the displayed snapshot (Clear plan).
        private readonly Func<IEnumerable<string>> _currentUnitIds;
        private readonly Action _close;
        private readonly Action _switchToClassic;
        private readonly bool _controllerAuthoring;
        private bool _controllerTextSettled;
        private PlannerWorkspaceTextFrameProbe _controllerTextProbe;
        private ControllerWorkspaceNavigator _controllerNavigation;
        private readonly Action<string> _controllerRunRequest;
        private PlannerUiTheme _theme;
        private PlannerNativeThemeSurface _nativeTheme;
        private RectTransform _root;
        private PlannerCanvasScaler _scaling;
        private RectTransform _frame;
        // WP7: the frame's native scroll paper (exact fallback: the flat
        // tint and outline above).
        private ParchmentSurface _frameParchment;
        // 0.4.2: the full-screen blocker showing the native table.
        private ParchmentBackdrop _backdrop;
        private int _uiLayer;
        private bool _disposed;
        private bool _importAnnounced;
        private float _reloadArmedUntil;
        private CastingGraphView _lastView;
        private string _nextRefreshCause;
        private double? _nextCommandAndPersistenceMilliseconds;
        private long? _nextInteractionStartedAt;
        private int _refreshSequence;
        private ExpectedStateFrameProbe _frameEndProbe;
        private long? _openRequestStartedAt;
        private double? _requestToRefreshMilliseconds;
        private double? _openDiscoveryMilliseconds;
        private double? _sessionBindingAndPersistenceMilliseconds;
        private double? _inputLeaseMilliseconds;
        private double? _viewConstructionMilliseconds;
        private double? _openReconciliationMilliseconds;
        private GraphLayoutResult _lastLayout;
        private GraphLayoutMetrics _lastMetrics;

        // Native UI finish (UI-03/UI-11): the game's own typography and paper
        // kit for every text and control the view draws.
        private PlannerNativeKit _kit;
        // Header.
        private TMP_Text _title;
        private TMP_Text _headerStatus;
        private RectTransform _routineBar;
        // Catalogue.
        private TMP_InputField _buffSearch;
        private RectTransform _catalogueContent;
        private TMP_Text _catalogueHint;
        private string _buffQuery = string.Empty;
        private PlannerSourceCategory _sourceCategory = PlannerSourceCategory.All;
        private readonly Dictionary<PlannerSourceCategory, Button> _categoryTabs =
            new Dictionary<PlannerSourceCategory, Button>();
        private const float SourceTabCaptionMax = 14f;
        private const float SourceTabCaptionMin = 9f;
        private readonly List<TMP_Text> _sourceTabCaptions = new List<TMP_Text>();
        private float _sourceTabsWidth = -1f;
        private string _sourceTabFit = "not-laid-out";
        // Graph.
        private Image _bannerIcon;
        private TMP_Text _bannerTitle;
        private TMP_Text _bannerDetail;
        private TMP_Text _guidance;
        private ScrollRect _graphScroll;
        private ParchmentRule _headerRule;
        private RectTransform _graphViewport;
        private RectTransform _graphContent;
        // Inspector.
        private RectTransform _inspectorContent;
        private TMP_Text _inspectorTitle;
        private int _sectionCount;
        private ScrollRect _inspectorScroll;
        private bool _showedProblems;
        private Vector2 _laidOutViewportSize;
        private bool _graphLayoutPending;
        internal string ProblemRevealCastingIdForRuntime { get; private set; }
        internal bool ProblemChipVisibleBeforeRevealForRuntime { get; private set; }
        internal float ProblemGraphScrollBeforeRevealForRuntime { get; private set; }
        // Footer: one action row. Owner request after 0.6.11: no idle
        // explanatory/status line and no "Saved" text; every action explains
        // itself in a tooltip. Problems (a refused command, a failed save, an
        // automatic edit) appear in the header's error-only notice, which
        // reserves no space and is empty while nothing needs attention.
        private TMP_Text _notice;
        private Button _noticeRecovery;
        private string _noticeText = string.Empty;
        private string _saveIndicator = string.Empty;
        // The last command problem, shown until the next command.
        private string _commandProblem;
        // A one-time load/import note, shown until the next command.
        private string _loadNote;
        // Runtime evidence only: the last command message, shown or not.
        private string _lastCommandMessage = string.Empty;
        private bool _feedbackShown;
        private Button _resourcesButton;
        private RectTransform _resources;
        private RectTransform _resourcesDialog;
        private Image _resourcesOpaqueBacking;
        private RectTransform _resourcesContent;
        private ScrollRect _resourcesScroll;
        private TMP_Text _resourcesSummary;
        private TMP_Text _resourcesSaveStatus;
        private Button _resourcesCloseButton;
        private Button _resourcesSelectedScopeButton;
        private Button _resourcesAllScopeButton;
        private WorkspaceResourceScope _resourceScope = WorkspaceResourceScope.SelectedRoutine;
        private Button _modeButton;
        private Button _policyButton;
        private Button _undoButton;
        private Button _runButton;
        // Native UI finish (UI-01): a right click shows the game's own
        // description window (NativeDescriptionPresenter), read-only: it
        // never authors, targets, casts or persists anything.
        private NativeDescriptionPresenter _description;
        private bool _descriptionShownLastFrame;
        private readonly Action<string> _log;

        // EndOfFrame is a render-stage boundary, not proof of pixels. Each
        // sample is correlated with a lightweight expected-state observation
        // and named handler-to-frame-end. A newer interaction explicitly
        // supersedes the older sample instead of inheriting its start time.
        private sealed class ExpectedStateFrameProbe : MonoBehaviour
        {
            private bool _pending;
            private int _sequence;
            private string _cause;
            private Action<string> _log;

            internal void Arm(long startedAt, int sequence, string cause,
                Func<string> observeExpectedState, Action<string> log)
            {
                if (_pending)
                    _log("[KBP-WORKSPACE-PERF] sequence=" + _sequence + ";cause=" + _cause +
                        ";outcome=superseded;supersededBySequence=" + sequence + ".");
                StopAllCoroutines();
                _pending = true;
                _sequence = sequence;
                _cause = cause;
                _log = log;
                StartCoroutine(Observe(startedAt, sequence, cause, observeExpectedState));
            }

            internal void Cancel(string reason)
            {
                if (!_pending) return;
                StopAllCoroutines();
                _log("[KBP-WORKSPACE-PERF] sequence=" + _sequence + ";cause=" + _cause +
                    ";outcome=cancelled;reason=" + reason + ".");
                _pending = false;
            }

            private IEnumerator Observe(long startedAt, int sequence,
                string cause, Func<string> observeExpectedState)
            {
                yield return new WaitForEndOfFrame();
                if (!_pending || sequence != _sequence) yield break;
                double milliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - startedAt) *
                    1000.0 / System.Diagnostics.Stopwatch.Frequency;
                string expectedState;
                try { expectedState = observeExpectedState == null ? "unobserved" : observeExpectedState(); }
                catch (Exception exception) { expectedState = "observation-error:" + exception.GetType().Name; }
                _log("[KBP-WORKSPACE-PERF] sequence=" + sequence + ";cause=" + cause +
                    ";handlerToFrameEndMs=" + milliseconds.ToString("F3") +
                    ";frame=" + Time.frameCount + ";expectedState=" + expectedState +
                    ";outcome=" + (expectedState.StartsWith("confirmed:", StringComparison.Ordinal)
                        ? "expected-state-observed" : "state-not-confirmed") + ".");
                _pending = false;
            }
        }

        private struct ResourceRebuildTiming
        {
            internal double InputMilliseconds;
            internal double CalculationMilliseconds;
            internal double RegionMilliseconds;
            internal double LayoutMilliseconds;
        }

        internal CastingWorkspaceScreenView(
            Component nativeCanvas,
            CastingWorkspaceSession session,
            Func<CastingWorkspaceInputs> inputsProvider,
            Func<CastingWorkspaceInputs> freshInputsProvider,
            Func<IEnumerable<string>> currentUnitIds,
            Action close,
            Action switchToClassic = null,
            Action<string> log = null, bool controllerAuthoring = false, Action<string> controllerRunRequest = null)
        {
            _controllerAuthoring = controllerAuthoring;
            _controllerRunRequest = controllerRunRequest;
            _log = log ?? (value => { });
            if (nativeCanvas == null)
                throw new ArgumentNullException("nativeCanvas");
            _session = session ?? throw new ArgumentNullException("session");
            _inputs = inputsProvider ?? throw new ArgumentNullException("inputsProvider");
            _freshInputs = freshInputsProvider ??
                throw new ArgumentNullException("freshInputsProvider");
            _shown = new WorkspaceDisplaySnapshot(_inputs, _freshInputs, _log);
            _currentUnitIds = currentUnitIds ?? throw new ArgumentNullException("currentUnitIds");
            _close = close ?? throw new ArgumentNullException("close");
            _switchToClassic = switchToClassic;
            _theme = PlannerUiTheme.Resolve(nativeCanvas);
            try
            {
                Build(nativeCanvas);
                _controllerNavigation = new ControllerWorkspaceNavigator(this, _kit, !controllerAuthoring);
            }
            catch { Dispose(); throw; }
        }

        internal bool CanRefreshLanguage
        {
            get { return !ControllerBlockingOverlayOpen && !NativeDescriptionBlocksWorkspace &&
                !_controllerNavigation.ModalOpen && !_buffSearch.isFocused && !PlannerImeGuard.Active &&
                !_clearInput.BlocksBackground && !Input.GetMouseButton(0); }
        }

        internal CastingWorkspaceScreenView CreateLanguageView(Component host)
        {
            return new CastingWorkspaceScreenView(host, _session, _inputs, _freshInputs, _currentUnitIds, _close,
                _switchToClassic, _log, _controllerAuthoring, _controllerRunRequest);
        }

        internal void RestoreLanguageView(CastingWorkspaceScreenView view)
        {
            // The same party stays on screen, also while it cannot be read.
            view._shown = _shown;
            view._sourceCategory = _sourceCategory;
            view._buffSearch.text = _buffQuery;
            view.RefreshView();
        }

        internal Transform ControllerFocusScope { get { return ClearPlanOpen ? _clearOverlay : ControllerResourcesOpen ? _resources : _root; } }
        internal bool ControllerBlockingOverlayOpen { get { return ClearPlanOpen || ControllerResourcesOpen; } }
        internal bool ControllerResourcesOpen { get { return _resources != null && _resources.gameObject.activeSelf; } }
        internal ScrollRect ControllerResourcesScroll { get { return _resourcesScroll; } }
        internal string ControllerEditingKey { get { return _session.EditingFocusCastingId ?? "draft"; } }
        internal string ControllerInitialFocusKey { get { return _lastView == null ? null : "buff/" + _lastView.SelectedSourceId; } }
        internal void ControllerCommand(ControllerWorkspaceCommand command) { if (_controllerNavigation != null) _controllerNavigation.Execute(command); }
        internal void ControllerCycleRoutine(int direction)
        {
            if (ClearPlanOpen || _clearInput.BlocksBackground) return;
            string[] ids = _session.Document.Routines.Select(r => r.RoutineId).ToArray();
            int index = Array.IndexOf(ids, _session.SelectedRoutineId);
            if (ids.Length > 0) Command(() => _session.SelectRoutine(ids[(index + (direction < 0 ? ids.Length - 1 : 1)) % ids.Length]), "controller-routine");
        }

        internal GameObject RootObject
        {
            get { return _root == null ? null : _root.gameObject; }
        }

        internal void BeginOpenMeasurement(long requestStartedAt,
            double requestToRefreshMilliseconds, double discoveryMilliseconds,
            double sessionBindingAndPersistenceMilliseconds,
            double inputLeaseMilliseconds, double constructionMilliseconds,
            double reconciliationMilliseconds)
        {
            _openRequestStartedAt = requestStartedAt;
            _requestToRefreshMilliseconds = requestToRefreshMilliseconds;
            _openDiscoveryMilliseconds = discoveryMilliseconds;
            _sessionBindingAndPersistenceMilliseconds =
                sessionBindingAndPersistenceMilliseconds;
            _inputLeaseMilliseconds = inputLeaseMilliseconds;
            _viewConstructionMilliseconds = constructionMilliseconds;
            _openReconciliationMilliseconds = reconciliationMilliseconds;
        }

        // Everyday-use v1.2's one continuous scroll (the two-page book art
        // stays retired), now drawn on the native paper when its donor
        // validates: which donors were borrowed and what every parchment
        // surface and rule drew (WP7).
        internal string PageArtEvidence
        {
            get { return "page=continuous-scroll;book-art-retired;" + WorkspacePaperEvidenceForRuntime; }
        }

        // The header notice as the player reads it (runtime evidence): empty
        // while nothing needs attention (the idle footer line is retired).
        internal string FooterResultTextForRuntime
        {
            get { return _notice == null ? null : _notice.gameObject.activeInHierarchy ? _notice.text : string.Empty; }
        }

        // Runtime evidence only: the last command message, whether or not
        // it was worth showing (successful edits are no longer announced).
        internal string LastCommandMessageForRuntime
        {
            get { return _lastCommandMessage; }
        }

        internal string WorkspacePaperEvidenceForRuntime
        {
            get { return _nativeTheme == null ? "parchment=unavailable" : _nativeTheme.ParchmentEvidence; }
        }

        // The last rendered read model and geometry (runtime evidence only).
        internal CastingGraphView LastGraphForRuntime { get { return _lastView; } }
        internal GraphLayoutResult LastLayoutForRuntime { get { return _lastLayout; } }
        internal GraphLayoutMetrics LastMetricsForRuntime { get { return _lastMetrics; } }

        // Human-feedback refinement runtime evidence. These reads expose the
        // rendered modal's observable state without rebuilding it or changing
        // the plan; screenshots remain the authority for appearance.
        internal bool ResourcesOpenForRuntime
        {
            get { return _resources != null && _resources.gameObject.activeInHierarchy; }
        }

        internal bool ResourcesTopmostForRuntime
        {
            get
            {
                return ResourcesOpenForRuntime && _resources.parent != null &&
                    _resources.GetSiblingIndex() == _resources.parent.childCount - 1;
            }
        }

        internal bool ResourcesCloseFocusedForRuntime
        {
            get
            {
                return ResourcesOpenForRuntime && EventSystem.current != null &&
                    _resourcesCloseButton != null &&
                    EventSystem.current.currentSelectedGameObject == _resourcesCloseButton.gameObject;
            }
        }

        internal bool ResourcesScrollClipsForRuntime
        {
            get
            {
                if (!ResourcesOpenForRuntime || _resourcesScroll == null ||
                    _resourcesScroll.viewport == null || _resourcesScroll.content == null) return false;
                RectTransform viewport = _resourcesScroll.viewport;
                RectMask2D rectMask = viewport.GetComponent<RectMask2D>();
                Mask mask = viewport.GetComponent<Mask>();
                return (rectMask != null && rectMask.enabled) || (mask != null && mask.enabled);
            }
        }

        internal float ResourcesScrollOverflowForRuntime
        {
            get
            {
                if (_resourcesScroll == null || _resourcesScroll.viewport == null ||
                    _resourcesScroll.content == null) return -1f;
                return Mathf.Max(0f, _resourcesScroll.content.rect.height -
                    _resourcesScroll.viewport.rect.height);
            }
        }

        internal Vector2? ResourcesPanelScreenSizeForRuntime
        {
            get
            {
                if (!ResourcesOpenForRuntime || _resourcesDialog == null) return null;
                Canvas canvas = _resourcesDialog.GetComponentInParent<Canvas>();
                Camera camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay
                    ? null : canvas.worldCamera;
                var corners = new Vector3[4];
                _resourcesDialog.GetWorldCorners(corners);
                Vector2 lower = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 upper = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                if (lower.x < 0f || lower.y < 0f || upper.x > Screen.width || upper.y > Screen.height)
                    return null;
                return new Vector2(upper.x - lower.x, upper.y - lower.y);
            }
        }

        internal bool ResourcesOpaqueParchmentForRuntime
        {
            get
            {
                return ResourcesOpenForRuntime && _resourcesOpaqueBacking != null &&
                    _resourcesOpaqueBacking.gameObject.activeInHierarchy &&
                    _resourcesOpaqueBacking.color.a >= 0.99f && _resourcesDialog != null &&
                    _resourcesOpaqueBacking.transform.GetSiblingIndex() <
                        _resourcesDialog.transform.GetSiblingIndex();
            }
        }

        internal string ResourcesSummaryForRuntime
        {
            get { return _resourcesSummary == null ? null : _resourcesSummary.text; }
        }

        internal string ResourcesSaveStatusForRuntime
        {
            get { return _resourcesSaveStatus == null ? null : _resourcesSaveStatus.text; }
        }

        internal string ResourcesScopeForRuntime
        {
            get { return _resourceScope.ToString(); }
        }

        // Actual accounting cells which intersect the masked viewport after
        // layout. Row identity is retained so runtime evidence can prove a
        // useful pool row, not merely the static column headings or summary.
        internal string[] ResourcesVisibleAccountingCellsForRuntime
        {
            get
            {
                if (!ResourcesOpenForRuntime || _resourcesContent == null ||
                    _resourcesScroll == null || _resourcesScroll.viewport == null)
                    return new string[0];
                Canvas.ForceUpdateCanvases();
                Rect viewport = _resourcesScroll.viewport.rect;
                return VisibleDetailCells(IsAccountingCell, viewport);
            }
        }

        private string[] VisibleDetailCells(Func<TMP_Text, bool> counted, Rect viewport)
        {
            return _resourcesContent.GetComponentsInChildren<TMP_Text>(false)
                .Where(text => counted(text) && text.isActiveAndEnabled &&
                    text.canvasRenderer != null && !text.canvasRenderer.cull &&
                    BoundsOverlap(RectTransformUtility.CalculateRelativeRectTransformBounds(
                        _resourcesScroll.viewport, text.rectTransform), viewport) &&
                    !string.IsNullOrWhiteSpace(text.text))
                .Select(text => text.transform.parent.name + "/" + text.name + "=" + text.text)
                .ToArray();
        }

        internal bool ResourcesAccountingUsesNativeLayerForRuntime
        {
            get
            {
                if (!ResourcesOpenForRuntime || _resourcesContent == null) return false;
                TMP_Text[] cells = _resourcesContent.GetComponentsInChildren<TMP_Text>(false)
                    .Where(IsAccountingCell).ToArray();
                return OnNativeLayer(cells);
            }
        }

        private bool OnNativeLayer(TMP_Text[] cells)
        {
            return cells.Length != 0 && cells.All(text => text.gameObject.layer == _uiLayer &&
                text.transform.parent != null && text.transform.parent.gameObject.layer == _uiLayer);
        }

        private static bool IsAccountingCell(TMP_Text text)
        {
            if (text == null || text.transform.parent == null) return false;
            string row = text.transform.parent.name ?? string.Empty;
            return row == "Columns" || row.StartsWith("Pool.", StringComparison.Ordinal);
        }

        private static bool BoundsOverlap(Bounds bounds, Rect rect)
        {
            return bounds.max.x > rect.xMin && bounds.min.x < rect.xMax &&
                bounds.max.y > rect.yMin && bounds.min.y < rect.yMax;
        }

        internal string AvailabilityPolicyCaptionForRuntime
        {
            get { return ButtonCaption(_policyButton); }
        }

        internal string RunCaptionForRuntime
        {
            get { return ButtonCaption(_runButton); }
        }

        private static string ButtonCaption(Button button)
        {
            TMP_Text caption = button == null ? null : button.GetComponentInChildren<TMP_Text>(true);
            return caption == null ? null : caption.text;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _session.CancelClearPlan();
            RestoreClearInputOwnership();
            if (_frameEndProbe != null)
                _frameEndProbe.Cancel("workspace-disposed-before-frame-end");
            if (_description != null) _description.Dispose();
            if (_controllerNavigation != null) _controllerNavigation.Dispose();
            _description = null;
            if (_root != null) DestroyRoot();
            if (_kit != null) _kit.Dispose();
            _root = null;
        }

        private void DestroyRoot()
        {
            _root.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(_root.gameObject);
        }

        // Escape leaves the focused casting (its inspector) first; returns
        // false when there was nothing to leave, so the caller closes.
        internal bool HandleEscape()
        {
            if (_disposed) return false;
            if (ClearPlanOpen) { CloseClearPlan(false); return true; }
            if (_clearInput.BlocksBackground) return true;
            if (_controllerNavigation != null && _controllerNavigation.CloseOwnedModal()) return true;
            // The native description is the innermost window: Escape closes
            // it first, leaving the planner exactly as it was. Shown at the
            // end of the last frame counts too: the game's own Escape
            // manager may have closed it earlier in this frame, and one
            // press never closes both it and the planner.
            bool described = NativeDescriptionPresenter.CloseIfOpen() || _descriptionShownLastFrame;
            _descriptionShownLastFrame = false;
            if (described)
            {
                _descriptionInput.Close(_workspaceKeyboardInput.Frame());
                return true;
            }
            if (NativeDescriptionBlocksWorkspace) return true;
            // Then the Resources details, if shown.
            if (_resources != null && _resources.gameObject.activeSelf)
            {
                CloseResources();
                return true;
            }
            if (_session.EditingFocusCastingId == null) return false;
            _session.ClearGraphFocus();
            RefreshView();
            return true;
        }

        // Called once at the end of every frame's planner tick.
        internal void NoteFrameEnd()
        {
            TickWorkspaceKeyboard();
            TickClearPlan();
            _descriptionShownLastFrame = NativeDescriptionPresenter.IsOpen;
            if (!_scaling.Resolution.Available) return;
            TickTooltip();
            FitSourceTabs();
            if (_controllerNavigation != null) _controllerNavigation.NoteFrameEnd();
            if (_controllerAuthoring && !_controllerTextSettled)
            {
                _controllerTextSettled = true;
                _controllerTextProbe.Arm(_root, _log, "open");
            }
        }

        // The source tabs follow the lane's width (SourceTabLayout); laid out
        // again only when that width changes.
        private void FitSourceTabs()
        {
            if (_sourceTabCaptions.Count == 0 || _sourceTabCaptions.Count != _categoryTabs.Count) return;
            RectTransform lane = _sourceTabCaptions[0].rectTransform.parent == null ? null
                : _sourceTabCaptions[0].rectTransform.parent.parent as RectTransform;
            float width = lane == null ? 0f : lane.rect.width;
            if (width <= 0f || Mathf.Abs(width - _sourceTabsWidth) < 0.5f) return;
            _sourceTabsWidth = width;
            if (_catalogueHint != null && _catalogueContent != null)
            {
                float height = Mathf.Max(18f, Mathf.Ceil(_catalogueHint.GetPreferredValues(
                    _catalogueHint.text, width, 0f).y));
                _catalogueHint.rectTransform.sizeDelta = new Vector2(0f, height);
                var scroll = RectOf(CatalogueScroll());
                scroll.offsetMin = new Vector2(scroll.offsetMin.x, height + 2f);
            }
            var measured = new float[_sourceTabCaptions.Count];
            for (int index = 0; index < measured.Length; index++)
            {
                TMP_Text caption = _sourceTabCaptions[index];
                caption.fontSize = SourceTabCaptionMax;
                measured[index] = Mathf.Max(1f, caption.GetPreferredValues(caption.text,
                    float.PositiveInfinity, float.PositiveInfinity).x);
            }
            SourceTabLayout layout = SourceTabLayout.Compute(width, measured, SourceTabCaptionMax, SourceTabCaptionMin);
            var parts = new List<string>();
            for (int index = 0; index < measured.Length; index++)
            {
                TMP_Text caption = _sourceTabCaptions[index];
                caption.fontSize = layout.CaptionSize;
                RectTransform tab = caption.rectTransform.parent as RectTransform;
                if (tab != null)
                {
                    tab.anchoredPosition = new Vector2(layout.Lefts[index], tab.anchoredPosition.y);
                    tab.sizeDelta = new Vector2(layout.Widths[index], tab.sizeDelta.y);
                }
                parts.Add(caption.text + ":" + Invariant(measured[index] * layout.CaptionSize / SourceTabCaptionMax) +
                    "/" + Invariant(layout.Widths[index] - 2f * SourceTabLayout.CaptionMargin));
            }
            _sourceTabFit = "size=" + Invariant(layout.CaptionSize) + ";fits=" + layout.Fits + ";row=" +
                Invariant(width) + ";" + string.Join(";", parts.ToArray());
        }

        private static string Invariant(float value)
        {
            return value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        // Runtime evidence: the source tabs' shared caption size and, per
        // tab, the caption's width against the room inside its margins.
        internal string SourceTabFitForRuntime
        {
            get { return _sourceTabFit; }
        }

        // Read-only observations of the laid-out controls, not a forced state.
        internal TMP_Text[] SourceTabCaptionsForRuntime
        {
            get { return _sourceTabCaptions.ToArray(); }
        }

        internal string[] CatalogueSourceIdsForRuntime
        {
            get
            {
                if (_catalogueContent == null) return new string[0];
                return _catalogueContent.Cast<Transform>()
                    .Where(child => child.gameObject.activeInHierarchy &&
                        child.name.StartsWith("Source.", StringComparison.Ordinal))
                    .Select(child => child.name.Substring("Source.".Length)).ToArray();
            }
        }

        internal string SpellInspectCasterForRuntime
        {
            get { return _description == null ? null : _description.LastCasterUnitId; }
        }

        internal string SpellInspectAbilityForRuntime
        {
            get { return _description == null ? null : _description.LastAbilityGuid; }
        }

        // A view-level problem from outside a command (a missing native
        // description): the same error-only notice.
        internal void ShowNotice(string text)
        {
            Feedback(text, true);
        }

        // One refresh renders the shared read models and, being an actual
        // presentation on screen, feeds the review coordinator.
        // The header rule sits in the gap above the routine bar when there is
        // one (ParchmentHeaderRule); re-placed on every refresh because the
        // frame's height is only known once the canvas has laid it out.
        private void PlaceHeaderRule()
        {
            if (_headerRule == null || !_scaling.Resolution.Available) return;
            float height = _frame.rect.height;
            if (height <= 0f) height = WorkspaceFooterLayout.FrameHeight(
                _scaling.Resolution.LogicalHeight, _controllerAuthoring);
            float? offset = ParchmentHeaderRule.OffsetBelowTop(height);
            _headerRule.Rect.gameObject.SetActive(offset.HasValue);
            if (offset.HasValue) _headerRule.Rect.anchoredPosition = new Vector2(0f, -offset.Value);
            _headerRule.Placement = offset.HasValue
                ? "below-header:" + offset.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                : "hidden:no-room-above-routines";
        }

        internal void RefreshView()
        {
            if (_disposed) return;
            if (_controllerNavigation != null) _controllerNavigation.BeforeRebuild();
            long totalStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            long interactionStarted = _openRequestStartedAt ?? _nextInteractionStartedAt ?? totalStarted;
            _openRequestStartedAt = null;
            _nextInteractionStartedAt = null;
            int sequence = ++_refreshSequence;
            string cause = _lastView == null ? "cold-open"
                : (_nextRefreshCause ?? "warm-refresh");
            _nextRefreshCause = null;
            double commandAndPersistenceMilliseconds =
                _nextCommandAndPersistenceMilliseconds ?? 0d;
            _nextCommandAndPersistenceMilliseconds = null;
            PlaceHeaderRule();
            float cataloguePosition = CatalogueScroll() == null ? 1f
                : CatalogueScroll().verticalNormalizedPosition;
            float inspectorPosition = _inspectorScroll == null ? 1f
                : _inspectorScroll.verticalNormalizedPosition;
            long stageStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            CastingWorkspaceInputs inputs = _shown.Draw();
            double displaySnapshotMilliseconds = ElapsedMilliseconds(stageStarted);
            stageStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            CastingGraphView view = _session.BuildGraph(inputs);
            bool inspectorFocusChanged = !string.Equals(_lastView == null ? null
                : _lastView.FocusedCastingId, view.FocusedCastingId, StringComparison.Ordinal);
            double calculationMilliseconds = ElapsedMilliseconds(stageStarted);
            stageStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            _session.PresentForReview(inputs);
            double reviewMilliseconds = ElapsedMilliseconds(stageStarted);
            _lastView = view;
            if (!_importAnnounced && _notice != null)
            {
                _importAnnounced = true;
                string import = (_session.LoadStatus == CastingPlanLoadStatus.RecoveredFromBackup
                        ? _session.StorageNotice : null) ?? PersistenceMessages.ForCastingLoad(_session.LoadStatus,
                    _session.PrimaryPlanFileExists, _session.LoadSourcePath, _session.LoadWarning,
                    _session.StorageHold) ?? DescribeImport(_session) ?? _session.StorageNotice;
                // A one-time load/import event, not idle chatter: shown until
                // the next command (a blocked import stays a problem).
                if (import != null)
                {
                    if (_session.LegacyImportBlocked) Feedback(import, true);
                    else _loadNote = import;
                }
            }
            stageStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            RebuildHeader(view);
            RebuildCatalogue(view);
            RebuildBanner(view);
            RebuildGraph(view);
            RebuildInspector(view);
            RebuildFooter(view);
            double regionMilliseconds = ElapsedMilliseconds(stageStarted);
            // Borrowed native artwork, fonts and the click sound reach the
            // rebuilt controls; every control is pointer-highlighted only.
            stageStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            if (_refreshSequence <= 2) PlannerWorkspaceTextProbe.Sample(_root, "before-theme", _log);
            if (_nativeTheme != null) _nativeTheme.ApplyTo(_root);
            KingmakerUiFactory.OwnPointerHighlights(_root);
            PropagateUiLayer();
            double themeMilliseconds = ElapsedMilliseconds(stageStarted);
            stageStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            Canvas.ForceUpdateCanvases();
            if (_refreshSequence <= 2) PlannerWorkspaceTextProbe.Sample(_root, "after-layout", _log);
            if (CatalogueScroll() != null) CatalogueScroll().verticalNormalizedPosition = cataloguePosition;
            if (_inspectorScroll != null)
            {
                // A newly selected casting starts with its identity and
                // actions visible. Refreshing that same casting keeps the
                // player's reading position.
                if (inspectorFocusChanged) _inspectorScroll.StopMovement();
                _inspectorScroll.verticalNormalizedPosition = inspectorFocusChanged ? 1f : inspectorPosition;
            }
            RevealPendingProblem();
            double layoutMilliseconds = ElapsedMilliseconds(stageStarted);
            _log("[KBP-WORKSPACE-PERF] sequence=" + sequence + ";cause=" + cause +
                ";requestToRefreshMs=" + (_requestToRefreshMilliseconds ?? 0d).ToString("F3") +
                ";discoveryMs=" + (_openDiscoveryMilliseconds ?? 0d).ToString("F3") +
                ";sessionBindingAndPersistenceMs=" +
                    (_sessionBindingAndPersistenceMilliseconds ?? 0d).ToString("F3") +
                ";inputLeaseMs=" + (_inputLeaseMilliseconds ?? 0d).ToString("F3") +
                ";viewConstructionMs=" + (_viewConstructionMilliseconds ?? 0d).ToString("F3") +
                ";openReconciliationMs=" + (_openReconciliationMilliseconds ?? 0d).ToString("F3") +
                ";commandAndPersistenceMs=" +
                    commandAndPersistenceMilliseconds.ToString("F3") +
                ";displaySnapshotMs=" + displaySnapshotMilliseconds.ToString("F3") +
                ";calculationMs=" + calculationMilliseconds.ToString("F3") +
                ";reviewMs=" + reviewMilliseconds.ToString("F3") +
                ";regionsMs=" + regionMilliseconds.ToString("F3") +
                ";themeMs=" + themeMilliseconds.ToString("F3") +
                ";layoutMs=" + layoutMilliseconds.ToString("F3") +
                ";presentedRefreshMs=" + ElapsedMilliseconds(totalStarted).ToString("F3"));
            _requestToRefreshMilliseconds = null;
            _openDiscoveryMilliseconds = null;
            _sessionBindingAndPersistenceMilliseconds = null;
            _inputLeaseMilliseconds = null;
            _viewConstructionMilliseconds = null;
            _openReconciliationMilliseconds = null;
            if (_frameEndProbe != null)
                _frameEndProbe.Arm(interactionStarted, sequence, cause,
                    () => ObserveGraphExpectedState(view), _log);
            if (_controllerNavigation != null) _controllerNavigation.Rebuild();
        }

        private string ObserveGraphExpectedState(CastingGraphView expected)
        {
            if (_disposed || _root == null || !_root.gameObject.activeInHierarchy)
                return "missing:workspace";
            if (!ReferenceEquals(_lastView, expected)) return "superseded:graph-model";
            if (_bannerTitle == null || !string.Equals(_bannerTitle.text,
                    expected.SelectedSourceCaption, StringComparison.Ordinal))
                return "mismatch:banner";
            return "confirmed:graph:routine=" + expected.SelectedRoutineId +
                ",source=" + expected.SelectedSourceId;
        }

        private static double ElapsedMilliseconds(long startedAt)
        {
            return (System.Diagnostics.Stopwatch.GetTimestamp() - startedAt) * 1000.0 /
                System.Diagnostics.Stopwatch.Frequency;
        }

        // Reflow the visible geometry using the last graph model. A pending
        // user reveal can complete after layout recovers.
        internal void TickGeometry()
        {
            if (_disposed) return;
            bool resolutionChanged = _scaling.ObserveViewport();
            if (!_scaling.Resolution.Available || _lastView == null) return;
            if (resolutionChanged || _graphLayoutPending ||
                (_graphViewport.rect.size - _laidOutViewportSize).sqrMagnitude > 1f)
            {
                var offsets = KingmakerUiFactory.CaptureScrollOffsets(_root);
                Canvas.ForceUpdateCanvases();
                PlaceHeaderRule();
                FitSourceTabs();
                FitControllerCatalogueRows();
                ResizeClearDialog();
                _nativeTheme.ResizeParchment();
                bool graphChanged = _graphLayoutPending ||
                    (_graphViewport.rect.size - _laidOutViewportSize).sqrMagnitude > 1f;
                if (graphChanged)
                {
                    _controllerNavigation.BeforeRebuild();
                    RebuildGraph(_lastView, false);
                    _nativeTheme.ApplyTo(_graphContent);
                    KingmakerUiFactory.OwnPointerHighlights(_graphContent);
                    PropagateUiLayer(_graphContent);
                }
                _controllerNavigation.ReflowAfterResize(graphChanged, () =>
                {
                    Canvas.ForceUpdateCanvases();
                    KingmakerUiFactory.RestoreScrollOffsets(offsets);
                });
            }
            RevealPendingProblem();
        }

        internal PlannerScalingEvidence ScalingForRuntime() { return _scaling.Capture(); }

        private void RevealPendingProblem()
        {
            string id = _session.ProblemNavigation.PendingRevealCastingId;
            if (id == null || _lastView == null ||
                !string.Equals(id, _lastView.FocusedCastingId, StringComparison.Ordinal)) return;
            Canvas.ForceUpdateCanvases();
            RectTransform chip = FindGraphPart("Casting." + id);
            RectTransform tile = _catalogueContent == null ? null
                : _catalogueContent.Find("Source." + _lastView.SelectedSourceId) as RectTransform;
            // Wait for every required rectangle before moving any scroll.
            // A partial layout must not repeatedly reclaim graph scrolling.
            if (!CanRevealInScroll(_graphScroll, chip) || !CanRevealInScroll(CatalogueScroll(), tile) ||
                _inspectorScroll == null || _inspectorScroll.viewport == null ||
                _inspectorScroll.viewport.rect.height <= 0) return;
            if (!string.Equals(ProblemRevealCastingIdForRuntime, id, StringComparison.Ordinal))
            {
                ProblemRevealCastingIdForRuntime = id;
                ProblemChipVisibleBeforeRevealForRuntime = ScreenCentre(chip) != null;
                ProblemGraphScrollBeforeRevealForRuntime = _graphScroll.verticalNormalizedPosition;
            }
            RevealInScroll(_graphScroll, chip);
            RevealInScroll(CatalogueScroll(), tile);
            _inspectorScroll.StopMovement();
            _inspectorScroll.verticalNormalizedPosition = 1f;
            _session.ProblemNavigation.CompleteReveal(id);
        }

        private static bool CanRevealInScroll(ScrollRect scroll, RectTransform target)
        {
            return scroll != null && target != null && scroll.content != null && scroll.viewport != null &&
                scroll.viewport.rect.height > 0;
        }

        private static void RevealInScroll(ScrollRect scroll, RectTransform target)
        {
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, target);
            float offset = CastingProblemScrollReveal.VerticalOffset(scroll.viewport.rect.yMin,
                scroll.viewport.rect.yMax, bounds.min.y, bounds.max.y, 12f);
            float overflow = scroll.content.rect.height - scroll.viewport.rect.height;
            scroll.StopMovement();
            if (overflow > 0)
                scroll.verticalNormalizedPosition = Mathf.Clamp01(
                    scroll.verticalNormalizedPosition - offset / overflow);
        }

        // ------------------------------------------------------------------
        // Runtime evidence seams (read-only)
        // ------------------------------------------------------------------

        private static RectTransform RectOf(Component component)
        {
            return (RectTransform)component.transform;
        }

        // Where a named part of the view is on screen, in Unity screen pixels
        // (origin bottom left); null when absent, inactive or off screen.
        // Parts: "search", "buff-grid" (the catalogue), "tile:<sourceId>",
        // "caster:<unitId>", "source:<unitId>:<index>", "target:<unitId>",
        // "chip:<castingId>", "line:<castingId>" (the middle of the inbound
        // segment's hit corridor).
        internal Vector2? ScreenPointForRuntime(string part)
        {
            RectTransform rect = null;
            if (part == "graph") rect = _graphScroll == null ? null : RectOf(_graphScroll);
            else if (part == "search") rect = _buffSearch == null ? null : RectOf(_buffSearch);
            else if (part == "buff-grid")
            {
                ScrollRect scroll = CatalogueScroll();
                rect = scroll == null ? null : RectOf(scroll);
            }
            else if (part != null && part.StartsWith("tile:", StringComparison.Ordinal) && _catalogueContent != null)
                rect = _catalogueContent.Find("Source." + part.Substring(5)) as RectTransform;
            else if (part != null && part.StartsWith("routine:", StringComparison.Ordinal) && _routineBar != null)
                rect = _routineBar.Find("Routine." + part.Substring(8)) as RectTransform;
            else if (part == "problem-next" && _inspectorContent != null)
                rect = _inspectorContent.Find("ProblemNext") as RectTransform;
            else if (part == "problem-previous" && _inspectorContent != null)
                rect = _inspectorContent.Find("ProblemPrevious") as RectTransform;
            else if (part == "undo")
                rect = _undoButton == null ? null : _undoButton.transform as RectTransform;
            else if ((part == "change-recipient" || part == "change-provider") && _inspectorContent != null)
            {
                string control = part == "change-recipient" ? "ChangeRecipient" : "ChangeProvider";
                rect = _inspectorContent.GetComponentsInChildren<RectTransform>(false)
                    .FirstOrDefault(value => value != null && value.name == control);
            }
            else if (part != null && _graphContent != null)
            {
                if (part.StartsWith("caster:", StringComparison.Ordinal))
                    rect = FindGraphPart("Caster." + part.Substring(7));
                else if (part.StartsWith("source:", StringComparison.Ordinal))
                    rect = FindGraphPart("Provider." + part.Substring(7).Replace(':', '.'));
                else if (part.StartsWith("target:", StringComparison.Ordinal))
                    rect = FindGraphPart("Target." + part.Substring(7));
                else if (part.StartsWith("chip:", StringComparison.Ordinal))
                    rect = FindGraphPart("Casting." + part.Substring(5));
                else if (part.StartsWith("line:", StringComparison.Ordinal))
                    rect = FindGraphPart("Line." + part.Substring(5) + ".in");
            }
            return ScreenCentre(rect);
        }

        private RectTransform FindGraphPart(string name)
        {
            foreach (RectTransform rect in _graphContent.GetComponentsInChildren<RectTransform>(false))
                if (rect != null && string.Equals(rect.name, name, StringComparison.Ordinal)) return rect;
            return null;
        }

        private static Vector2? ScreenCentre(RectTransform rect)
        {
            if (rect == null || !rect.gameObject.activeInHierarchy) return null;
            Canvas canvas = rect.GetComponentInParent<Canvas>();
            Camera camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : canvas.worldCamera;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 centre = RectTransformUtility.WorldToScreenPoint(camera, (corners[0] + corners[2]) * 0.5f);
            if (centre.x < 1f || centre.y < 1f || centre.x > Screen.width - 1 || centre.y > Screen.height - 1)
                return null;
            // A screen point behind a viewport mask is not visible evidence.
            foreach (Mask mask in rect.GetComponentsInParent<Mask>())
                if (mask.enabled && !RectTransformUtility.RectangleContainsScreenPoint(
                        RectOf(mask), centre, camera)) return null;
            foreach (RectMask2D mask in rect.GetComponentsInParent<RectMask2D>())
                if (mask.enabled && !RectTransformUtility.RectangleContainsScreenPoint(
                        RectOf(mask), centre, camera)) return null;
            return centre;
        }

        internal float ProblemChipVisibleFractionForRuntime(string castingId)
        {
            RectTransform chip = FindGraphPart("Casting." + castingId);
            if (chip == null || _graphViewport == null) return 0f;
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_graphViewport, chip);
            Rect viewport = _graphViewport.rect;
            float width = Mathf.Max(0f, Mathf.Min(viewport.xMax, bounds.max.x) - Mathf.Max(viewport.xMin, bounds.min.x));
            float height = Mathf.Max(0f, Mathf.Min(viewport.yMax, bounds.max.y) - Mathf.Max(viewport.yMin, bounds.min.y));
            return bounds.size.x <= 0 || bounds.size.y <= 0 ? 0f : width * height / (bounds.size.x * bounds.size.y);
        }

        internal bool? ProblemControlEnabledForRuntime(bool next)
        {
            Transform control = _inspectorContent == null ? null
                : _inspectorContent.Find(next ? "ProblemNext" : "ProblemPrevious");
            Button button = control == null ? null : control.GetComponent<Button>();
            return button == null ? (bool?)null : button.interactable;
        }

        internal string VisibleInspectorTextForRuntime
        {
            get
            {
                return _inspectorContent == null ? string.Empty : string.Join("\n",
                    _inspectorContent.GetComponentsInChildren<TMP_Text>()
                        .Where(text => ScreenCentre(text.rectTransform) != null)
                        .Select(text => text.text).ToArray());
            }
        }

        internal float InspectorScrollPositionForRuntime
        {
            get { return _inspectorScroll == null ? -1f : _inspectorScroll.verticalNormalizedPosition; }
        }

        internal string FooterSaveTextForRuntime
        {
            // "Not saved" while a save problem stands; empty otherwise (no
            // idle "Saved" text - autosave is the normal, silent case).
            get { return _notice == null ? null : _saveIndicator; }
        }

        internal bool SaveRecoveryShownForRuntime
        {
            get { return _noticeRecovery != null && _noticeRecovery.gameObject.activeInHierarchy; }
        }

        internal string FooterResultForRuntime
        {
            get { return _notice == null ? string.Empty : _noticeText; }
        }

        // Native UI finish evidence: the window title and every label the
        // player can see now (legacy and TextMeshPro text alike).
        internal string TitleTextForRuntime
        {
            // As read: the ornamental initial's markup is not part of it.
            get { return _title == null ? null : _title.GetParsedText(); }
        }

        internal IList<string> VisibleLabelsForRuntime()
        {
            var labels = new List<string>();
            if (_root == null) return labels;
            foreach (Text text in _root.GetComponentsInChildren<Text>(false))
                if (text != null && text.enabled && !string.IsNullOrEmpty(text.text)) labels.Add(text.text);
            foreach (TMPro.TMP_Text text in _root.GetComponentsInChildren<TMPro.TMP_Text>(false))
                if (text != null && text.enabled && !string.IsNullOrEmpty(text.text)) labels.Add(text.text);
            return labels;
        }

        // The right-click read of a part ("tile:<sourceId>", "chip:<id>",
        // "banner"), exactly as a right mouse click on it delivers it.
        internal bool RightClickForRuntime(string part)
        {
            RectTransform rect = null;
            if (part == "banner") rect = _bannerIcon == null ? null : RectOf(_bannerIcon);
            else if (part != null && part.StartsWith("tile:", StringComparison.Ordinal) && _catalogueContent != null)
                rect = _catalogueContent.Find("Source." + part.Substring(5)) as RectTransform;
            else if (part != null && part.StartsWith("chip:", StringComparison.Ordinal) && _graphContent != null)
                rect = FindGraphPart("Casting." + part.Substring(5));
            RightClickProxy proxy = rect == null ? null : rect.GetComponent<RightClickProxy>();
            if (proxy == null || proxy.OnRightClick == null) return false;
            proxy.OnRightClick();
            return true;
        }

        private ScrollRect CatalogueScroll()
        {
            return _catalogueContent == null ? null : _catalogueContent.GetComponentInParent<ScrollRect>();
        }

        internal string SearchTextForRuntime
        {
            get { return _buffSearch == null ? null : _buffSearch.text; }
        }

        internal bool SearchFocusedForRuntime
        {
            get { return _buffSearch != null && _buffSearch.isFocused; }
        }

        // Runtime evidence only: the search focused (or left) as a click
        // on it focuses it.
        internal void FocusSearchForRuntime(bool focus)
        {
            if (_buffSearch == null || EventSystem.current == null) return;
            if (focus)
            {
                EventSystem.current.SetSelectedGameObject(_buffSearch.gameObject);
                _buffSearch.ActivateInputField();
                return;
            }
            _buffSearch.DeactivateInputField();
            if (EventSystem.current.currentSelectedGameObject == _buffSearch.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
        }

        // Owned probe cleanup uses the real view binding and releases text focus.
        internal void RestoreSearchForRuntime(string text)
        {
            if (_buffSearch != null) _buffSearch.text = text ?? string.Empty;
            FocusSearchForRuntime(false);
        }

        // "<sourceId>|<label>|<selected>" for every catalogue entry shown now.
        internal IList<string> VisibleSourcesForRuntime()
        {
            var tiles = new List<string>();
            if (_catalogueContent == null) return tiles;
            foreach (Transform child in _catalogueContent)
            {
                if (child == null || !child.name.StartsWith("Source.", StringComparison.Ordinal)) continue;
                Transform label = child.Find("Name");
                TMP_Text text = label == null ? null : label.GetComponent<TMP_Text>();
                tiles.Add(child.name.Substring("Source.".Length) + "|" +
                    (text == null ? string.Empty : text.text) + "|" + (child.Find("Selected") != null));
            }
            return tiles;
        }

        internal float? BuffGridScrollForRuntime
        {
            get
            {
                ScrollRect scroll = CatalogueScroll();
                return scroll == null ? (float?)null : scroll.verticalNormalizedPosition;
            }
        }

        internal bool BuffGridOverflowsForRuntime
        {
            get
            {
                ScrollRect scroll = CatalogueScroll();
                if (scroll == null || scroll.content == null) return false;
                RectTransform viewport = scroll.viewport != null ? scroll.viewport : RectOf(scroll);
                return scroll.content.rect.height > viewport.rect.height + 1f;
            }
        }

        // The continuous scroll's own position (the graph area), for the
        // physical wheel judgement; null when the scroll is absent.
        internal float? GraphScrollPositionForRuntime
        {
            get
            {
                return _graphScroll == null || _graphScroll.viewport == null
                    ? (float?)null : _graphScroll.verticalNormalizedPosition;
            }
        }

        // True when the graph content is taller than the viewport (the
        // wheel has something to scroll).
        internal bool GraphScrollOverflowForRuntime
        {
            get
            {
                return _graphScroll != null && _graphScroll.content != null &&
                    _graphScroll.viewport != null &&
                    _graphScroll.content.rect.height > _graphScroll.viewport.rect.height + 1f;
            }
        }

        // The right-click inspect target for the physical scenario: the
        // focused casting's chip when it is on screen, else the first
        // casting chip on screen.
        internal string InspectTargetPartForRuntime
        {
            get
            {
                var candidates = new System.Collections.Generic.List<string>();
                if (_lastView != null && !string.IsNullOrEmpty(_lastView.FocusedCastingId))
                    candidates.Add("chip:" + _lastView.FocusedCastingId);
                if (_lastView != null)
                    foreach (var casting in _lastView.Castings)
                        candidates.Add("chip:" + casting.CastingId);
                foreach (string candidate in candidates)
                    if (ScreenPointForRuntime(candidate) != null) return candidate;
                return null;
            }
        }

        // How many castings the last built graph view holds (diagnostic for
        // the physical scenario: distinguishes an empty plan from a chip
        // that is merely off screen).
        internal int GraphCastingCountForRuntime
        {
            get { return _lastView == null ? 0 : _lastView.Castings.Count; }
        }

        internal string SelectedSourceIdForRuntime
        {
            get { return _lastView == null ? null : _lastView.SelectedSourceId; }
        }

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        private void Build(Component nativeCanvas)
        {
            // Top-level canvas in the game's own service-window pattern
            // (ScreenSpaceCamera bound to the native UI camera): a canvas
            // nested under StaticCanvas rendered in no path in earlier runs.
            _root = KingmakerUiFactory.CreateRect(RootName, null);
            Canvas nativeRootCanvas = nativeCanvas.GetComponent<Canvas>();
            Canvas canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            if (Kingmaker.Game.Instance != null && Kingmaker.Game.Instance.IsControllerGamepad)
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera = nativeRootCanvas == null ? null : nativeRootCanvas.worldCamera;
            canvas.planeDistance = nativeRootCanvas == null ? 100f : nativeRootCanvas.planeDistance;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32000;
            _scaling = PlannerCanvasScaler.Attach(canvas);
            _root.gameObject.AddComponent<GraphicRaycaster>();
            _frameEndProbe = _root.gameObject.AddComponent<ExpectedStateFrameProbe>();
            if (_controllerAuthoring) _controllerTextProbe = _root.gameObject.AddComponent<PlannerWorkspaceTextFrameProbe>();
            _description = new NativeDescriptionPresenter(canvas, _root, _log, NoteNativeDescriptionOpened);
            CanvasGroup group = _root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            KingmakerUiFactory.Stretch(_root);
            _nativeTheme = PlannerNativeThemeSurface.Attach(_root, nativeCanvas, _scaling.Resolution);
            _kit = _controllerAuthoring ? PlannerNativeKit.Controller(nativeCanvas) : PlannerNativeKit.Resolve(nativeCanvas);
            // The native UI camera culls by layer: every owned object carries
            // the native canvas's layer (factory objects default to 0).
            _uiLayer = nativeCanvas.gameObject.layer;
            _root.gameObject.layer = _uiLayer;
            RectTransform blocker = KingmakerUiFactory.CreateRect("Blocker", _root);
            KingmakerUiFactory.AddPanel(blocker, new Color(0f, 0f, 0f, 0.55f));
            KingmakerUiFactory.Stretch(blocker);
            // 0.4.2: the blocker shows the native table the game's own
            // windows lie on (its dimming tint is the exact fallback).
            _backdrop = new ParchmentBackdrop(blocker.GetComponent<Image>());
            _nativeTheme.RegisterBackdrop(_backdrop);
            _frame = KingmakerUiFactory.CreateRect("Frame", _root);
            KingmakerUiFactory.AddFramedPanel(_frame, _theme.ParchmentPanel, _theme.GoldAccent, 2f);
            KingmakerUiFactory.Stretch(_frame, WorkspaceFooterLayout.FrameInsetSide,
                WorkspaceFooterLayout.FrameInsetSide, WorkspaceFooterLayout.FrameInsetBottom,
                _controllerAuthoring ? WorkspaceFooterLayout.FrameInsetTopController : WorkspaceFooterLayout.FrameInsetTopMouse);
            // Everyday-use v1.2: one continuous scroll. The borrowed
            // two-page book sprite (with its central binding under the
            // graph connections) stays retired. WP7: the continuous
            // writing surface is the native scroll paper, one sheet with no
            // central fold, drawn under every lane; the flat tint and
            // outline above remain its exact fallback.
            _frameParchment = ParchmentSurface.Create(ParchmentSurfaces.WorkspaceFrame, _frame,
                ParchmentSurfaces.WorkspaceFrameOutsets, ParchmentSurfaces.WorkspaceFrameSheetOutsets,
                ParchmentSurfaces.FrameSheetUnitsPerTexel);
            BuildHeader(_frame);
            BuildCatalogue(_frame);
            BuildGraphArea(_frame);
            BuildInspector(_frame);
            BuildFooter(_frame);
            if (_scaling.Resolution.Available) Canvas.ForceUpdateCanvases();
            ApplyScrollPaper();
            foreach (ScrollRect lane in new[] { CatalogueScroll(), _graphScroll, _inspectorScroll })
                NativeScrollbar(lane);
            PropagateUiLayer();
        }

        // The game's own scrollbar art (the combat log's slider track and
        // handle, UI-11); the factory colours stay as the fallback.
        private void NativeScrollbar(ScrollRect scroll)
        {
            Scrollbar bar = scroll == null ? null : scroll.verticalScrollbar;
            Sprite track = _kit.Sprite("SliderArea");
            Sprite handle = _kit.Sprite("ScrollBar_Big_Handler");
            if (bar == null || track == null || handle == null) return;
            Image trackImage = bar.GetComponent<Image>();
            if (trackImage != null)
            {
                trackImage.sprite = track;
                trackImage.type = Image.Type.Sliced;
                trackImage.color = Color.white;
            }
            Image handleImage = bar.handleRect == null ? null : bar.handleRect.GetComponent<Image>();
            if (handleImage != null)
            {
                handleImage.sprite = handle;
                handleImage.type = Image.Type.Sliced;
                handleImage.color = Color.white;
            }
        }

        // Historical donors of the retired two-page book art, retained for
        // the evidence string only (everyday-use v1.2 removed their use:
        // the binding sat under the casting connections).
        internal static readonly string[] PageArtLocators =
        {
            "ServiceWindow/SpellBook/BookBackground",
            "ServiceWindow/CharacterScreen/BookBackground"
        };

        // The frame's paper and its scroll rules. The lanes' flat wells and
        // the footer ledger become light washes on the paper so the sheet
        // shows through (a translucent wash drops its Outline, which would
        // otherwise fill it - ParchmentSurfaces.WashKeepsOutline); the rules under the
        // header and above the footer close the scroll's body (hidden
        // without the paper, so a failed theme is exactly the flat look).
        // Nothing here reads or mutates a donor: the theme surface hands the
        // validated ScrollPaper/ScrollRule donors to these owned layers.
        private void ApplyScrollPaper()
        {
            foreach (ScrollRect lane in new[] { CatalogueScroll(), _graphScroll, _inspectorScroll })
                if (lane != null)
                    _frameParchment.AddWash(lane.GetComponent<Image>(), PlannerParchmentPalette.WellWashAlpha,
                        PlannerParchmentPalette.SheetWellWashAlpha);
            // Between the header row (its controls end 41 units down) and
            // the routine bar; and in the gap between the lanes and the one
            // footer action row (WorkspaceFooterLayout.RuleOffset).
            ParchmentRule header = ParchmentRule.Create("HeaderRule", _frame, _frameParchment, false);
            KingmakerUiFactory.SetAnchors(header.Rect, 0.028f, 1f, 0.972f, 1f);
            _headerRule = header;
            PlaceHeaderRule();
            ParchmentRule footer = ParchmentRule.Create("FooterRule", _frame, _frameParchment, false);
            KingmakerUiFactory.SetAnchors(footer.Rect, 0.028f, 0f, 0.972f, 0f,
                0f, 0f, WorkspaceFooterLayout.RuleOffset, -WorkspaceFooterLayout.RuleOffset);
            // The rules are part of the sheet: drawn right above the paper
            // and beneath every control, so a crowded small screen covers
            // them instead of striking through its routine tabs.
            header.Rect.SetSiblingIndex(1);
            footer.Rect.SetSiblingIndex(2);
            _nativeTheme.RegisterParchment(_frameParchment);
            _nativeTheme.RegisterRule(header);
            _nativeTheme.RegisterRule(footer);
        }

        // ------------------------------------------------------------------
        // Right-click spell description (read-only)
        // ------------------------------------------------------------------

        // Fires only for the right mouse button, leaving left-click
        // authoring semantics untouched on the same control.
        internal sealed class RightClickProxy : MonoBehaviour, IPointerClickHandler
        {
            internal Action OnRightClick;
            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData.button == PointerEventData.InputButton.Right && OnRightClick != null)
                    OnRightClick();
            }
        }

        internal bool SpellInspectOpen
        {
            get { return NativeDescriptionPresenter.IsOpen; }
        }

        internal void CloseSpellInspect()
        {
            NativeDescriptionPresenter.CloseIfOpen();
        }

        // Runtime evidence only: the native description of an ability, as a
        // right click on a part showing it opens it.
        internal bool OpenDescriptionForRuntime(AbilityKey ability, bool exactVariant, string casterUnitId)
        {
            CloseResources();
            return _description != null && _description.Open(ability, exactVariant, casterUnitId);
        }

        // Runtime layout probe only: a long text in the same native window.
        internal bool OpenDescriptionTextForRuntime(string title, string text)
        {
            CloseResources();
            return _description != null && _description.OpenText(title, text);
        }

        // What the open spell scroll drew and its input policy (runtime
        // evidence only).
        // What the planner's backdrop drew (runtime evidence only).
        internal string BackdropEvidenceForRuntime
        {
            get { return _backdrop == null ? "backdrop=not-built" : _backdrop.Evidence; }
        }

        internal string SpellInspectPaperEvidenceForRuntime
        {
            get
            {
                return _description == null ? "description=not-built" : "description=native-description-window;" +
                    _description.LiftEvidence + ";subject=" + (_description.LastSubject ?? "none") +
                    (_description.LastFailure == null ? string.Empty : ";failure=" + _description.LastFailure);
            }
        }

        // Fixed size at an anchor point: the pivot is the anchor, so the
        // offset is measured from that point inward.
        private static void CentreFixed(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 offset)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = offset;
        }

        // The open description's presentation, for the physical judgement:
        // the panel's on-screen size in pixels (zero when any corner is off
        // screen), its title and body text, how far the wrapped text
        // overflows the viewport, and the scroll position (1 = top).
        internal Vector2? SpellInspectPanelScreenSizeForRuntime
        {
            get
            {
                RectTransform panel = NativeDescriptionPresenter.Panel;
                if (!SpellInspectOpen || panel == null) return null;
                Canvas canvas = panel.GetComponentInParent<Canvas>();
                Camera camera = canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                    ? null : canvas.rootCanvas.worldCamera;
                var corners = new Vector3[4];
                panel.GetWorldCorners(corners);
                Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                if (low.x < 0f || low.y < 0f || high.x > Screen.width || high.y > Screen.height) return Vector2.zero;
                return high - low;
            }
        }

        internal Vector2? SpellInspectPanelCentreForRuntime
        {
            get { return SpellInspectOpen ? ScreenCentre(NativeDescriptionPresenter.Panel) : null; }
        }

        internal string SpellInspectTitleForRuntime
        {
            get { return SpellInspectOpen ? NativeDescriptionPresenter.Title : null; }
        }

        internal string SpellInspectBodyForRuntime
        {
            get { return SpellInspectOpen ? NativeDescriptionPresenter.Body : null; }
        }

        internal float SpellInspectOverflowForRuntime
        {
            get
            {
                ScrollRect scroll = NativeDescriptionPresenter.Scroll;
                if (!SpellInspectOpen || scroll == null || scroll.content == null || scroll.viewport == null) return 0f;
                return scroll.content.rect.height - scroll.viewport.rect.height;
            }
        }

        internal float? SpellInspectScrollPositionForRuntime
        {
            get
            {
                ScrollRect scroll = NativeDescriptionPresenter.Scroll;
                return SpellInspectOpen && scroll != null ? scroll.verticalNormalizedPosition : (float?)null;
            }
        }

        // Wires right-click on one control to show the ability's native
        // description: the caster's own spell or ability when the control
        // stands for a casting or a chosen caster/source. The catalogue
        // shows the base spell unless an item adopted the spell as a variant.
        // The plan is never changed.
        private void AddSpellInspect(Component control, System.Func<CastingGraphView> view,
            AbilityKey ability, bool exactVariant, string casterUnitId, string name)
        {
            if (control == null) return;
            RightClickProxy proxy = control.GetComponent<RightClickProxy>();
            if (proxy == null) proxy = control.gameObject.AddComponent<RightClickProxy>();
            RightClickProxy captured = proxy;
            captured.OnRightClick = () =>
            {
                bool inspectVariant = exactVariant || _shown.Drawn.InspectVariantInCatalogue(ability);
                if (_controllerAuthoring && _controllerNavigation != null)
                {
                    _controllerNavigation.ShowText(name, NativeDescriptionPresenter.ControllerDescription(ability, inspectVariant, casterUnitId));
                    return;
                }
                CloseResources();
                _lastView = view();
                if (_description == null || !_description.Open(ability, inspectVariant, casterUnitId))
                    ShowNotice(string.IsNullOrEmpty(name) ? PlannerText.Get("workspace.noDescription.generic") : PlannerText.Get("workspace.noDescription.named", name));
            };
        }

        private void PropagateUiLayer()
        {
            if (_root != null) PropagateUiLayer(_root);
        }

        private void PropagateUiLayer(RectTransform scope)
        {
            foreach (Transform node in scope.GetComponentsInChildren<Transform>(true))
                node.gameObject.layer = _uiLayer;
        }

        private void BuildHeader(RectTransform frame)
        {
            // Row 1, on the paper: the window's title (UI-07: "Buff Planner",
            // with the native ornamental initial, and no mode label), the
            // selected routine's count, Close.
            RectTransform header = KingmakerUiFactory.CreateRect("Header", frame);
            KingmakerUiFactory.SetAnchors(header, 0f, 1f, 1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, 48f);
            header.anchoredPosition = new Vector2(0f, 2f);
            _title = _kit.Text(header, "Title", PlannerText.Get("settings.heading"), PlannerTextRole.Title, 28f,
                TextAlignmentOptions.MidlineLeft);
            _title.enableWordWrapping = false;
            KingmakerUiFactory.SetAnchors(_title.rectTransform, 0f, 0f, 0.5f, 1f, 22f, 0f, 0f, 0f);
            _headerStatus = _kit.Text(header, "Status", string.Empty, PlannerTextRole.Secondary, 16f,
                TextAlignmentOptions.MidlineRight);
            _headerStatus.enableWordWrapping = false;
            KingmakerUiFactory.SetAnchors(_headerStatus.rectTransform, 0.4f, 0f, 1f, 1f, 0f, 126f, 0f, 0f);
            Button close = _kit.Button(header, "Close", PlannerText.Get("common.close"), () => _close(), PlannerTextRole.Button, 17f);
            RectTransform closeRect = RectOf(close);
            KingmakerUiFactory.SetAnchors(closeRect, 1f, 0f, 1f, 1f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.sizeDelta = new Vector2(106f, -8f);
            closeRect.anchoredPosition = new Vector2(-8f, 0f);
            // The error-only notice between the title and the routine count:
            // empty (and taking no room anywhere) unless a command was
            // refused, a save failed, or an automatic edit needs telling.
            _notice = _kit.Text(header, "Notice", string.Empty, PlannerTextRole.Body, 16f,
                TextAlignmentOptions.MidlineLeft);
            _notice.enableWordWrapping = true;
            _notice.overflowMode = TextOverflowModes.Ellipsis;
            _notice.enableAutoSizing = true;
            _notice.fontSizeMin = 13f;
            _notice.fontSizeMax = 16f;
            _notice.raycastTarget = true;
            KingmakerUiFactory.SetAnchors(_notice.rectTransform, 0.165f, 0f, 0.6f, 1f, 0f, 0f, 2f, 2f);
            _notice.gameObject.SetActive(false);
            // The notice can be longer than two lines; its full text is its tooltip.
            RegisterTooltip(_notice, "notice", null, () => new WorkspaceTooltipContent(string.Empty, _noticeText));
            _noticeRecovery = _kit.Button(header, "SaveRecovery", WorkspaceFooterText.RecoveryCaption(WorkspaceFooterText.RetrySaveAction),
                () => Command(RecoveryCommand, "command", false), PlannerTextRole.Button, 15f);
            KingmakerUiFactory.SetAnchors(RectOf(_noticeRecovery), 0.6f, 0f, 0.6f, 1f);
            RectOf(_noticeRecovery).pivot = new Vector2(0f, 0.5f);
            RectOf(_noticeRecovery).sizeDelta = new Vector2(136f, -8f);
            RectOf(_noticeRecovery).anchoredPosition = new Vector2(8f, 0f);
            RegisterTooltip(_noticeRecovery, "plan/save-recovery", "Header", () =>
                WorkspaceFooterTooltips.SaveRecovery(WorkspaceFooterText.RecoveryAction(_session.FooterSaveState),
                    WorkspaceFooterText.SaveProblem(_session.FooterSaveState)));
            _noticeRecovery.gameObject.SetActive(false);
            // Row 2, on the book's top edge: the routines.
            _routineBar = KingmakerUiFactory.CreateRect("RoutineBar", frame);
            KingmakerUiFactory.SetAnchors(_routineBar, 0f, 0.900f, 1f, ParchmentHeaderRule.RoutineBarTopAnchor,
                52f, 52f, 0f, 0f);
        }

        private void BuildCatalogue(RectTransform frame)
        {
            RectTransform lane = KingmakerUiFactory.CreateRect("Catalogue", frame);
            KingmakerUiFactory.SetAnchors(lane, 0.028f, 0f, _controllerAuthoring ? .23f : .163f,
                WorkspaceFooterLayout.LaneTopFraction, 0f, 0f, WorkspaceFooterLayout.LaneBottom, 0f);
            TextMeshProUGUI title = _kit.Text(lane, "LaneTitle", PlannerText.Get("workspace.buffs"), PlannerTextRole.Heading, 19f,
                TextAlignmentOptions.MidlineLeft);
            KingmakerUiFactory.SetAnchors(title.rectTransform, 0f, 1f, 1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(0f, 22f);
            // The one gesture no control shows (addendum 6).
            TextMeshProUGUI hint = _kit.Text(lane, "InspectHint", _controllerAuthoring ? PlannerText.Get("workspace.inspectController") : PlannerText.Get("workspace.inspectMouse"),
                PlannerTextRole.Small, 13f, TextAlignmentOptions.BottomLeft);
            KingmakerUiFactory.SetAnchors(hint.rectTransform, 0f, 0f, 1f, 0f);
            hint.rectTransform.pivot = new Vector2(0.5f, 0f);
            hint.rectTransform.sizeDelta = new Vector2(0f, 18f);
            _catalogueHint = hint;
            _buffSearch = _kit.InputField(lane, "BuffSearch", PlannerText.Get("workspace.search"));
            RectTransform search = RectOf(_buffSearch);
            KingmakerUiFactory.SetAnchors(search, 0f, 1f, 1f, 1f);
            search.pivot = new Vector2(0.5f, 1f);
            search.sizeDelta = new Vector2(0f, 30f);
            search.anchoredPosition = new Vector2(0f, -24f);
            _buffSearch.onValueChanged.AddListener(value =>
            {
                // View-only filter: never the session, draft or document.
                _buffQuery = value ?? string.Empty;
                if (_lastView != null)
                {
                    RebuildCatalogue(_lastView);
                    KingmakerUiFactory.OwnPointerHighlights(_catalogueContent);
                    PropagateUiLayer();
                    if (_controllerNavigation != null) _controllerNavigation.Rebuild();
                }
            });
            PlannerSourceCategory[] categories =
            {
                PlannerSourceCategory.All, PlannerSourceCategory.Spells,
                PlannerSourceCategory.Abilities, PlannerSourceCategory.Other
            };
            _sourceTabCaptions.Clear();
            for (int index = 0; index < categories.Length; index++)
            {
                PlannerSourceCategory captured = categories[index];
                Button tab = _kit.Button(lane, "SourceTab." + captured, PlannerText.Get("category." + captured), () =>
                    {
                        _sourceCategory = captured;
                        if (_lastView != null)
                        {
                            RebuildCatalogue(_lastView);
                            KingmakerUiFactory.OwnPointerHighlights(_catalogueContent);
                            PropagateUiLayer();
                            if (_controllerNavigation != null) _controllerNavigation.Rebuild();
                        }
                    }, PlannerTextRole.Button, 14f);
                // Placed by FitSourceTabs once the lane has its width: one
                // row, one caption size, each tab as wide as its caption needs.
                RectTransform rect = RectOf(tab);
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(60f, 28f);
                rect.anchoredPosition = new Vector2(index * 62f, -58f);
                TMP_Text caption = tab.GetComponentInChildren<TMP_Text>(true);
                if (caption != null)
                {
                    caption.enableAutoSizing = false;
                    caption.fontSize = SourceTabCaptionMax;
                    KingmakerUiFactory.Stretch(caption.rectTransform, SourceTabLayout.CaptionMargin,
                        SourceTabLayout.CaptionMargin, 2f, 2f);
                    _sourceTabCaptions.Add(caption);
                }
                _categoryTabs[captured] = tab;
            }
            _sourceTabsWidth = -1f;
            ScrollRect scroll = KingmakerUiFactory.CreateScrollView("Scroll", lane, _theme,
                out _catalogueContent, 16f);
            KingmakerUiFactory.SetAnchors(RectOf(scroll), 0f, 0f, 1f, 1f, 0f, 0f, 20f, 92f);
            ContentSizeFitter fitter = _catalogueContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            VerticalLayoutGroup rows = _catalogueContent.GetComponent<VerticalLayoutGroup>();
            if (rows != null) rows.spacing = 4f;
        }

        private void BuildGraphArea(RectTransform frame)
        {
            RectTransform area = KingmakerUiFactory.CreateRect("Graph", frame);
            KingmakerUiFactory.SetAnchors(area, WorkspaceFooterLayout.GraphLeft(_controllerAuthoring),
                0f, WorkspaceFooterLayout.GraphRight,
                WorkspaceFooterLayout.LaneTopFraction, 0f, 0f, WorkspaceFooterLayout.LaneBottom, 0f);
            // Banner: the selected buff, prominently, and the next step.
            RectTransform banner = KingmakerUiFactory.CreateRect("Banner", area);
            KingmakerUiFactory.SetAnchors(banner, 0f, 1f, 1f, 1f);
            banner.pivot = new Vector2(0.5f, 1f);
            banner.sizeDelta = new Vector2(0f, 78f);
            RectTransform icon = KingmakerUiFactory.CreateRect("Icon", banner);
            KingmakerUiFactory.SetAnchors(icon, 0f, 1f, 0f, 1f);
            icon.pivot = new Vector2(0f, 1f);
            icon.sizeDelta = new Vector2(52f, 52f);
            icon.anchoredPosition = new Vector2(2f, -2f);
            _bannerIcon = icon.gameObject.AddComponent<Image>();
            _bannerIcon.preserveAspect = true;
            _bannerIcon.raycastTarget = false;
            _kit.Frame(icon, PlannerNativeKit.ThinFrame, Color.white);
            _bannerTitle = _kit.Text(banner, "BuffName", string.Empty, PlannerTextRole.Strong, 24f,
                TextAlignmentOptions.TopLeft);
            _bannerTitle.enableWordWrapping = false;
            _bannerTitle.overflowMode = TextOverflowModes.Ellipsis;
            _bannerTitle.enableAutoSizing = true;
            _bannerTitle.fontSizeMin = 17f;
            _bannerTitle.fontSizeMax = 24f;
            KingmakerUiFactory.SetAnchors(_bannerTitle.rectTransform, 0f, 1f, 1f, 1f);
            _bannerTitle.rectTransform.pivot = new Vector2(0f, 1f);
            _bannerTitle.rectTransform.offsetMin = new Vector2(66f, -30f);
            _bannerTitle.rectTransform.offsetMax = new Vector2(-4f, 0f);
            _bannerDetail = _kit.Text(banner, "BuffDetail", string.Empty, PlannerTextRole.Secondary, 15f,
                TextAlignmentOptions.TopLeft);
            _bannerDetail.enableWordWrapping = false;
            _bannerDetail.overflowMode = TextOverflowModes.Ellipsis;
            KingmakerUiFactory.SetAnchors(_bannerDetail.rectTransform, 0f, 1f, 1f, 1f);
            _bannerDetail.rectTransform.offsetMin = new Vector2(66f, -53f);
            _bannerDetail.rectTransform.offsetMax = new Vector2(-4f, -30f);
            _guidance = _kit.Text(banner, "Guidance", string.Empty, PlannerTextRole.Strong, 16f,
                TextAlignmentOptions.TopLeft);
            _guidance.color = PlannerNativeKit.HeadingInk;
            _guidance.enableWordWrapping = false;
            _guidance.overflowMode = TextOverflowModes.Ellipsis;
            KingmakerUiFactory.SetAnchors(_guidance.rectTransform, 0f, 1f, 1f, 1f);
            _guidance.rectTransform.offsetMin = new Vector2(66f, -78f);
            _guidance.rectTransform.offsetMax = new Vector2(-4f, -53f);
            // Lane captions (UI-07: short headings).
            RectTransform captions = KingmakerUiFactory.CreateRect("LaneCaptions", area);
            KingmakerUiFactory.SetAnchors(captions, 0f, 1f, 1f, 1f);
            captions.pivot = new Vector2(0.5f, 1f);
            captions.sizeDelta = new Vector2(0f, 24f);
            captions.anchoredPosition = new Vector2(0f, -78f);
            AddLaneCaption(captions, "CasterCaption", PlannerText.Get("workspace.casterSource"), 0f, 0.36f);
            AddLaneCaption(captions, "CastingCaption", PlannerText.Get("workspace.castings"), 0.36f, 0.76f);
            AddLaneCaption(captions, "TargetCaption", PlannerText.Get("workspace.recipients"), 0.76f, 1f);
            _graphScroll = KingmakerUiFactory.CreateScrollView("Scroll", area, _theme, out _graphContent,
                WorkspaceFooterLayout.GraphScrollbarWidth);
            KingmakerUiFactory.SetAnchors(RectOf(_graphScroll), 0f, 0f, 1f, 1f, 0f, 0f, 0f,
                WorkspaceFooterLayout.GraphHeaderHeight);
            _graphViewport = _graphScroll.viewport;
            // Absolute placement: the graph lays itself out (no layout group),
            // so anchors and lines use the same computed geometry.
            UnityEngine.Object.DestroyImmediate(_graphContent.GetComponent<VerticalLayoutGroup>());
            _graphContent.anchorMin = new Vector2(0f, 1f);
            _graphContent.anchorMax = new Vector2(1f, 1f);
            _graphContent.pivot = new Vector2(0.5f, 1f);
        }

        private void AddLaneCaption(RectTransform parent, string name, string caption, float from, float to)
        {
            TextMeshProUGUI text = _kit.Text(parent, name, caption, PlannerTextRole.Heading, 18f,
                TextAlignmentOptions.MidlineLeft);
            text.enableWordWrapping = false;
            KingmakerUiFactory.SetAnchors(text.rectTransform, from, 0f, to, 1f, 6f, 4f, 0f, 0f);
        }

        private void BuildInspector(RectTransform frame)
        {
            RectTransform lane = KingmakerUiFactory.CreateRect("Inspector", frame);
            KingmakerUiFactory.SetAnchors(lane, .752f, 0f, .972f, WorkspaceFooterLayout.LaneTopFraction,
                0f, 0f, WorkspaceFooterLayout.LaneBottom, 0f);
            _inspectorTitle = _kit.Text(lane, "LaneTitle", PlannerText.Get("workspace.newCasting"), PlannerTextRole.Heading, 19f,
                TextAlignmentOptions.MidlineLeft);
            KingmakerUiFactory.SetAnchors(_inspectorTitle.rectTransform, 0f, 1f, 1f, 1f);
            _inspectorTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            _inspectorTitle.rectTransform.sizeDelta = new Vector2(0f, 24f);
            ScrollRect scroll = KingmakerUiFactory.CreateScrollView("Scroll", lane, _theme,
                out _inspectorContent, 16f);
            _inspectorScroll = scroll;
            KingmakerUiFactory.SetAnchors(RectOf(scroll), 0f, 0f, 1f, 1f, 0f, 0f, 0f, 28f);
            ContentSizeFitter fitter = _inspectorContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            VerticalLayoutGroup layout = _inspectorContent.GetComponent<VerticalLayoutGroup>();
            if (layout != null)
            {
                layout.spacing = 4f;
                layout.padding = new RectOffset(8, 8, 6, 10);
            }
        }

        // One compact action row (owner request after 0.6.11): the idle
        // explanatory/status line and the "Saved" text are gone, and their
        // band now belongs to the lanes (WorkspaceFooterLayout). Every action
        // explains itself - current state, what a click does, why it is
        // unavailable - in a tooltip on pointer hover and keyboard/controller
        // focus. Save problems and refusals use the header's error-only notice.
        private void BuildFooter(RectTransform frame)
        {
            RectTransform footer = KingmakerUiFactory.CreateRect("Footer", frame);
            KingmakerUiFactory.SetAnchors(footer, 0f, 0f, 1f, 0f, 52f, 44f,
                WorkspaceFooterLayout.RowBottom, -WorkspaceFooterLayout.RowTop);
            string[] names = { "Resources", "AvailabilityPolicy", "ExecutionMode", "ClearPlan", "Undo", "Run" };
            string[] keys = { "plan/resources", "plan/availability-policy", "plan/mode", "plan/clear", "plan/undo", "plan/run" };
            // Every caption a button can show, so its width fits each state at
            // full size (no truncation, no shrinking into illegibility).
            string[][] captions =
            {
                new[] { PlannerText.Get("footer.resources.title") },
                new[] { WorkspaceFooterTooltips.CastAvailableCaption, WorkspaceFooterTooltips.RequireFullCaption },
                new[] { WorkspaceFooterTooltips.ModeCaption("instant"), WorkspaceFooterTooltips.ModeCaption("animated") },
                new[] { PlannerText.Get("clear.title") },
                new[] { PlannerText.Get("undo.title") },
                _session.Document.Routines.Select(routine => WorkspaceFooterText.RunCaption(
                    _session.RoutineDisplayName(routine.RoutineId))).DefaultIfEmpty(
                        WorkspaceFooterText.RunCaption(_session.RoutineDisplayName(_session.SelectedRoutineId))).ToArray()
            };
            string[] initial = { PlannerText.Get("footer.resources.title"), PolicyCaption(), ModeCaption(), PlannerText.Get("clear.title"), PlannerText.Get("undo.title"),
                WorkspaceFooterText.RunCaption(_session.RoutineDisplayName(_session.SelectedRoutineId)) };
            Action[] actions =
            {
                ToggleResources, ToggleAvailabilityPolicyCommand, ToggleModeCommand, OpenClearPlan, UndoCommand,
                RunApply
            };
            Func<WorkspaceTooltipContent>[] tooltips =
            {
                WorkspaceFooterTooltips.Resources,
                () => WorkspaceFooterTooltips.Policy(_session.AvailabilityPolicy),
                () => WorkspaceFooterTooltips.Mode(_session.ExecutionMode),
                () => WorkspaceFooterTooltips.ClearPlan(_session.ClearPlanUnavailableReason, _session.Document.Castings.Count,
                    _session.HiddenCastingCount),
                () => WorkspaceFooterTooltips.Undo(_session.CanUndo, _session.UndoRestoresClearedCount),
                RunTooltip
            };
            float[] widths = { 128f, 196f, 154f, 128f, 88f, 176f };
            float right = 0f;
            for (int index = names.Length - 1; index >= 0; index--)
            {
                Action action = actions[index];
                // Undo restores the saved plan whoever is here.
                bool undo = names[index] == "Undo";
                Action invoke = names[index] == "Resources" || names[index] == "ClearPlan"
                    ? action : (Action)(() => Command(action, "command", !undo));
                Button button = _kit.Button(footer, names[index], initial[index], invoke,
                    PlannerTextRole.Button, names[index] == "Run" ? 19f : 16f);
                float width = FitCaptions(button, widths[index], captions[index]);
                RectTransform rect = RectOf(button);
                KingmakerUiFactory.SetAnchors(rect, 1f, 0f, 1f, 1f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.sizeDelta = new Vector2(width, 0f);
                rect.anchoredPosition = new Vector2(-right, 0f);
                right += width + 8f;
                RegisterTooltip(button, keys[index], "Footer", tooltips[index]);
                if (names[index] == "Resources") _resourcesButton = button;
                if (names[index] == "AvailabilityPolicy") _policyButton = button;
                if (names[index] == "ExecutionMode") _modeButton = button;
                if (names[index] == "Undo") _undoButton = button;
                if (names[index] == "ClearPlan") _clearPlanButton = button;
                if (names[index] == "Run") _runButton = button;
            }
            BuildResources(frame);
            ShowSaveState();
        }

        // The width a native button needs for its widest caption at its full
        // caption size (ControlCaptionFit), never below the design width.
        private static float FitCaptions(Button button, float designWidth, IEnumerable<string> captions)
        {
            TMP_Text label = button == null ? null : button.GetComponentInChildren<TMP_Text>(true);
            if (label == null) return designWidth;
            float widest = 0f;
            foreach (string caption in captions ?? new string[0])
            {
                Vector2 preferred = label.GetPreferredValues(caption ?? string.Empty);
                if (!float.IsNaN(preferred.x) && !float.IsInfinity(preferred.x)) widest = Mathf.Max(widest, preferred.x);
            }
            // The kit's caption sits 10 units inside each edge.
            return ControlCaptionFit.ResolveExtent(designWidth, ControlCaptionFit.RequiredWidth(widest, 10f) + 4f);
        }

        private WorkspaceTooltipContent RunTooltip()
        {
            string name = _session.RoutineDisplayName(_session.SelectedRoutineId);
            bool problem = false;
            string status = _lastView == null ? string.Empty : FooterStatus(_lastView, out problem);
            bool enabled = _runButton == null || _runButton.interactable;
            return WorkspaceFooterTooltips.Run(name, _session.AvailabilityPolicy, _session.ExecutionMode, status,
                enabled);
        }

        // The Resources details (UI-08): the selected routine considered on
        // its own beside the whole plan run without rest, as the existing
        // accounting states them, with that forecast's order and assumption.
        private void BuildResources(RectTransform frame)
        {
            _resources = KingmakerUiFactory.CreateRect("ResourceDetails", frame);
            KingmakerUiFactory.Stretch(_resources);
            RectTransform modalBlocker = KingmakerUiFactory.CreateRect("Blocker", _resources);
            KingmakerUiFactory.Stretch(modalBlocker);
            Image blocker = KingmakerUiFactory.AddPanel(modalBlocker,
                new Color(0.08f, 0.05f, 0.03f, 0.58f));
            blocker.raycastTarget = true;
            Button dismiss = modalBlocker.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = blocker;
            dismiss.onClick.AddListener(CloseResources);

            // PaperSlip preserves the approved native parchment texture, but
            // that sprite contains translucent regions. Back the complete
            // dialog bounds with opaque parchment so planner labels can never
            // bleed through its header, scope controls or summary.
            RectTransform opaqueBacking = KingmakerUiFactory.CreateRect("OpaqueParchment", _resources);
            KingmakerUiFactory.SetAnchors(opaqueBacking, 0.10f, 0.08f, 0.90f, 0.92f);
            Color opaqueParchment = _theme.ParchmentRaised;
            opaqueParchment.a = 1f;
            _resourcesOpaqueBacking = KingmakerUiFactory.AddPanel(opaqueBacking, opaqueParchment);
            _resourcesOpaqueBacking.raycastTarget = false;

            RectTransform dialog = KingmakerUiFactory.CreateRect("Dialog", _resources);
            _resourcesDialog = dialog;
            KingmakerUiFactory.SetAnchors(dialog, 0.10f, 0.08f, 0.90f, 0.92f);
            Image paper = _kit.Paint(dialog, PlannerNativeKit.PaperSlip, Color.white, true);
            if (paper == null)
                paper = KingmakerUiFactory.AddFramedPanel(dialog, _theme.ParchmentRaised,
                    _theme.GoldAccent);
            paper.color = Color.white;
            paper.raycastTarget = true;
            _kit.Frame(dialog, PlannerNativeKit.ThinFrame, Color.white);
            TextMeshProUGUI heading = _kit.Text(dialog, "Heading", PlannerText.Get("footer.resources.title"), PlannerTextRole.Heading, 22f,
                TextAlignmentOptions.TopLeft);
            _resourcesHeading = heading;
            KingmakerUiFactory.SetAnchors(heading.rectTransform, 0f, 1f, 1f, 1f, 24f, 160f, 0f, 0f);
            heading.rectTransform.pivot = new Vector2(0.5f, 1f);
            heading.rectTransform.sizeDelta = new Vector2(-184f, 34f);
            heading.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            _resourcesCloseButton = _kit.Button(dialog, "Close", PlannerText.Get("common.close"), CloseResources,
                PlannerTextRole.Button, 16f);
            KingmakerUiFactory.SetAnchors(RectOf(_resourcesCloseButton), 1f, 1f, 1f, 1f);
            RectOf(_resourcesCloseButton).pivot = new Vector2(1f, 1f);
            RectOf(_resourcesCloseButton).sizeDelta = new Vector2(118f, 34f);
            RectOf(_resourcesCloseButton).anchoredPosition = new Vector2(-22f, -16f);

            _resourcesSelectedScopeButton = _kit.Button(dialog, "SelectedRoutineScope",
                PlannerText.Get("resource.selected"), () => SetResourceScope(WorkspaceResourceScope.SelectedRoutine),
                PlannerTextRole.Button, 15f);
            KingmakerUiFactory.SetAnchors(RectOf(_resourcesSelectedScopeButton), 0f, 1f, 0f, 1f);
            RectOf(_resourcesSelectedScopeButton).pivot = new Vector2(0f, 1f);
            RectOf(_resourcesSelectedScopeButton).sizeDelta = new Vector2(190f, 34f);
            RectOf(_resourcesSelectedScopeButton).anchoredPosition = new Vector2(24f, -58f);
            _resourcesAllScopeButton = _kit.Button(dialog, "AllRoutinesScope",
                PlannerText.Get("resource.all"), () => SetResourceScope(WorkspaceResourceScope.AllRoutinesNoRest),
                PlannerTextRole.Button, 15f);
            KingmakerUiFactory.SetAnchors(RectOf(_resourcesAllScopeButton), 0f, 1f, 0f, 1f);
            RectOf(_resourcesAllScopeButton).pivot = new Vector2(0f, 1f);
            RectOf(_resourcesAllScopeButton).sizeDelta = new Vector2(220f, 34f);
            RectOf(_resourcesAllScopeButton).anchoredPosition = new Vector2(222f, -58f);

            _resourcesSummary = _kit.Text(dialog, "Summary", string.Empty, PlannerTextRole.Body, 15f,
                TextAlignmentOptions.TopLeft);
            _resourcesSummary.enableWordWrapping = true;
            _resourcesSummary.overflowMode = TextOverflowModes.Ellipsis;
            KingmakerUiFactory.SetAnchors(_resourcesSummary.rectTransform, 0f, 1f, 1f, 1f,
                24f, 24f, 0f, 0f);
            _resourcesSummary.rectTransform.pivot = new Vector2(0.5f, 1f);
            _resourcesSummary.rectTransform.sizeDelta = new Vector2(-48f, 48f);
            _resourcesSummary.rectTransform.anchoredPosition = new Vector2(0f, -98f);

            _resourcesScroll = KingmakerUiFactory.CreateScrollView("Accounting", dialog,
                _theme, out _resourcesContent, 16f);
            KingmakerUiFactory.Stretch(RectOf(_resourcesScroll), 22f, 22f, 54f, 152f);
            ContentSizeFitter fitter = _resourcesContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            NativeScrollbar(_resourcesScroll);
            _resourcesSaveStatus = _kit.Text(dialog, "SaveStatus", string.Empty,
                PlannerTextRole.Small, 13f, TextAlignmentOptions.MidlineLeft);
            _resourcesSaveStatus.enableWordWrapping = false;
            _resourcesSaveStatus.overflowMode = TextOverflowModes.Ellipsis;
            KingmakerUiFactory.SetAnchors(_resourcesSaveStatus.rectTransform,
                0f, 0f, 1f, 0f, 24f, 24f, 0f, 0f);
            _resourcesSaveStatus.rectTransform.pivot = new Vector2(0.5f, 0f);
            _resourcesSaveStatus.rectTransform.sizeDelta = new Vector2(-48f, 28f);
            _resourcesSaveStatus.rectTransform.anchoredPosition = new Vector2(0f, 18f);
            _resources.gameObject.SetActive(false);
        }

        private void ToggleResources()
        {
            if (ClearPlanOpen || _clearInput.BlocksBackground) return;
            if (_resources == null) return;
            if (_resources.gameObject.activeSelf)
            {
                CloseResources();
                return;
            }
            long startedAt = System.Diagnostics.Stopwatch.GetTimestamp();
            RenewPictureToLookAt();
            DismissTooltip();
            NativeDescriptionPresenter.CloseIfOpen();
            ResourceRebuildTiming timing;
            try { timing = RebuildResources(); }
            catch (Exception exception)
            {
                Feedback(PlannerText.Get("workspace.notice.resourceOpen", exception.Message), true);
                _log("[KBP-WORKSPACE] Resources refused: " + exception);
                _log("[KBP-WORKSPACE-PERF] cause=resources-open;outcome=refused;handlerMs=" +
                    ElapsedMilliseconds(startedAt).ToString("F3") + ".");
                return;
            }
            _resources.gameObject.SetActive(true);
            _resources.SetAsLastSibling();
            if (_savedPlanShown) RevealSelectedRoutine();
            if (_controllerTextProbe != null) _controllerTextProbe.Arm(_resources, _log, "resources-open");
            if (_controllerNavigation != null) _controllerNavigation.Rebuild();
            if (_resourcesButton != null && !_savedPlanShown) _kit.SetSelected(_resourcesButton, true);
            if (EventSystem.current != null && _resourcesCloseButton != null)
                EventSystem.current.SetSelectedGameObject(_resourcesCloseButton.gameObject);
            ArmResourcesFrameProbe(startedAt, _savedPlanShown ? "saved-plan-open" : "resources-open", timing);
        }

        // Resources and the saved plan are drawn from the picture. Looking
        // needs no second click: after another party came they show that one,
        // and without a readable party the last picture, which is then said.
        private void RenewPictureToLookAt()
        {
            string unread;
            if (_shown.AllowsCommand(_currentUnitIds, out unread)) return;
            if (_shown.Unread) Feedback(unread, true);
            RefreshView();
        }

        private void CloseResources()
        {
            if (_resources == null || !_resources.gameObject.activeSelf) return;
            if (_frameEndProbe != null)
                _frameEndProbe.Cancel("resources-closed-before-frame-end");
            _resources.gameObject.SetActive(false);
            Button origin = DetailOrigin();
            _savedPlanShown = false;
            _savedPlanReveal = null;
            if (_controllerNavigation != null) _controllerNavigation.Rebuild();
            if (_resourcesButton != null) _kit.SetSelected(_resourcesButton, false);
            if (EventSystem.current != null && origin != null)
                EventSystem.current.SetSelectedGameObject(origin.gameObject);
        }

        private void SetResourceScope(WorkspaceResourceScope scope)
        {
            if (_resourceScope == scope) return;
            long startedAt = System.Diagnostics.Stopwatch.GetTimestamp();
            RenewPictureToLookAt();
            WorkspaceResourceScope prior = _resourceScope;
            _resourceScope = scope;
            try
            {
                ResourceRebuildTiming timing = RebuildResources();
                ArmResourcesFrameProbe(startedAt, "resources-scope-" + scope, timing);
            }
            catch (Exception exception)
            {
                _resourceScope = prior;
                Feedback(PlannerText.Get("workspace.notice.resourceScope", exception.Message), true);
                _log("[KBP-WORKSPACE] Resources scope refused: " + exception);
                _log("[KBP-WORKSPACE-PERF] cause=resources-scope-" + scope +
                    ";outcome=refused;handlerMs=" + ElapsedMilliseconds(startedAt).ToString("F3") + ".");
            }
        }

        // Either use of this dialog can show an edit that is not on disk yet.
        private void ShowDetailSaveStatus()
        {
            string status = WorkspaceFooterText.DetailSaveStatus(_session.FooterSaveState);
            _resourcesSaveStatus.text = status;
            _resourcesSaveStatus.color = status.Length == 0 ? PlannerNativeKit.SecondaryInk : BlockedInk;
        }

        private ResourceRebuildTiming RebuildResources()
        {
            var timing = new ResourceRebuildTiming();
            if (_resourcesContent == null) return timing;
            long stageStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            CastingWorkspaceInputs inputs = _shown.Drawn;
            timing.InputMilliseconds = ElapsedMilliseconds(stageStarted);
            stageStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            _resourcesHeading.text = PlannerText.Get(_savedPlanShown ? "party.plan.title" : "footer.resources.title");
            _resourcesSelectedScopeButton.gameObject.SetActive(!_savedPlanShown);
            _resourcesAllScopeButton.gameObject.SetActive(!_savedPlanShown);
            // The plan list pins its column labels where the summary was, and
            // the summary takes the free space of the scope buttons.
            _resourcesSummary.rectTransform.anchoredPosition = new Vector2(0f, _savedPlanShown ? -56f : -98f);
            ShowSavedPlanColumns(_savedPlanShown);
            if (_savedPlanShown)
            {
                RebuildSavedPlan(inputs);
                timing.RegionMilliseconds = ElapsedMilliseconds(stageStarted);
                return timing;
            }
            WorkspaceResourceReport report = _session.BuildResourceReport(inputs, _resourceScope);
            timing.CalculationMilliseconds = ElapsedMilliseconds(stageStarted);
            stageStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            _resourcesSummary.text = report.ScopeLabel + " · " + report.Summary;
            ShowDetailSaveStatus();
            _kit.SetSelected(_resourcesSelectedScopeButton,
                _resourceScope == WorkspaceResourceScope.SelectedRoutine);
            _kit.SetSelected(_resourcesAllScopeButton,
                _resourceScope == WorkspaceResourceScope.AllRoutinesNoRest);
            float position = _resourcesScroll == null ? 1f
                : _resourcesScroll.verticalNormalizedPosition;
            KingmakerUiFactory.DestroyChildren(_resourcesContent);
            ResourceTableRow("Columns", PlannerText.Get("resource.column"), PlannerText.Get("resource.available"), PlannerText.Get("resource.needed"), PlannerText.Get("resource.spending"), PlannerText.Get("resource.short"),
                PlannerTextRole.Strong, false);
            if (report.Groups.Count == 0)
            {
                TMP_Text empty = _kit.Text(_resourcesContent, "Empty",
                    PlannerText.Get("resource.empty"), PlannerTextRole.Body, 15f,
                    TextAlignmentOptions.TopLeft);
                KingmakerUiFactory.AddLayout(empty.rectTransform, 34f);
            }
            foreach (WorkspaceResourceGroup group in report.Groups)
            {
                TMP_Text heading = _kit.Text(_resourcesContent, "Group." + group.Key,
                    group.Label, PlannerTextRole.Heading, 17f, TextAlignmentOptions.MidlineLeft);
                KingmakerUiFactory.AddLayout(heading.rectTransform, 32f);
                foreach (WorkspaceResourceRow row in group.Rows)
                    ResourceTableRow("Pool." + row.Category + "." + row.PoolKey,
                        row.Label, row.AvailableText, row.NeededText,
                        row.WouldSpendText, row.ShortText, PlannerTextRole.Body,
                        row.ShortBy != 0);
            }
            timing.RegionMilliseconds = ElapsedMilliseconds(stageStarted);
            stageStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            Canvas.ForceUpdateCanvases();
            if (_resourcesScroll != null)
                _resourcesScroll.verticalNormalizedPosition = position;
            timing.LayoutMilliseconds = ElapsedMilliseconds(stageStarted);
            return timing;
        }

        private void ArmResourcesFrameProbe(long startedAt, string cause,
            ResourceRebuildTiming timing)
        {
            int sequence = ++_refreshSequence;
            _log("[KBP-WORKSPACE-PERF] sequence=" + sequence + ";cause=" + cause +
                ";displaySnapshotMs=" + timing.InputMilliseconds.ToString("F3") +
                ";calculationMs=" + timing.CalculationMilliseconds.ToString("F3") +
                ";regionsMs=" + timing.RegionMilliseconds.ToString("F3") +
                ";themeMs=0.000;layoutMs=" + timing.LayoutMilliseconds.ToString("F3") +
                ";handlerSynchronousMs=" + ElapsedMilliseconds(startedAt).ToString("F3"));
            WorkspaceResourceScope expectedScope = _resourceScope;
            bool savedPlan = _savedPlanShown;
            if (_frameEndProbe != null)
                _frameEndProbe.Arm(startedAt, sequence, cause,
                    savedPlan ? (Func<string>)ObserveSavedPlan : () => ObserveResourcesExpectedState(expectedScope), _log);
        }

        private string ObserveResourcesExpectedState(WorkspaceResourceScope expectedScope)
        {
            if (!ResourcesOpenForRuntime) return "missing:resources";
            if (_savedPlanShown) return "superseded:saved-plan";
            if (_resourceScope != expectedScope) return "superseded:resource-scope";
            if (!ResourcesAccountingUsesNativeLayerForRuntime) return "mismatch:resource-layer";
            int cells = ResourcesVisibleAccountingCellsForRuntime.Length;
            return cells == 0 ? "mismatch:no-visible-accounting-cells"
                : "confirmed:resources:scope=" + expectedScope + ",visibleCells=" + cells;
        }

        private void ResourceTableRow(string name, string resource, string available,
            string needed, string spend, string shortBy, PlannerTextRole role, bool problem)
        {
            RectTransform row = KingmakerUiFactory.CreateRect(name, _resourcesContent);
            // CreateRect starts on Unity's default layer. These rows are
            // rebuilt after the one construction-time layer propagation, so
            // put each row on the native UI camera's layer before its cells
            // inherit the layer and render.
            row.gameObject.layer = _uiLayer;
            KingmakerUiFactory.AddLayout(row, 36f);
            ResourceCell(row, "Resource", resource, 0f, 0.46f, role, problem);
            ResourceCell(row, "AvailableNow", available, 0.46f, 0.60f, role, false);
            ResourceCell(row, "Needed", needed, 0.60f, 0.74f, role, false);
            ResourceCell(row, "Spend", spend, 0.74f, 0.88f, role, false);
            ResourceCell(row, "Short", shortBy, 0.88f, 1f, role, problem);
        }

        private void ResourceCell(RectTransform row, string name, string value,
            float from, float to, PlannerTextRole role, bool problem)
        {
            TextMeshProUGUI text = _kit.Text(row, name, value, role, 14f,
                from == 0f ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight);
            text.gameObject.layer = _uiLayer;
            text.enableAutoSizing = true;
            text.fontSizeMin = 10f;
            text.fontSizeMax = 14f;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            if (problem) text.color = BlockedInk;
            KingmakerUiFactory.SetAnchors(text.rectTransform, from, 0f, to, 1f,
                from == 0f ? 4f : 5f, to == 1f ? 4f : 5f, 0f, 0f);
        }

        // The save state, error-only (owner request after 0.6.11: autosave is
        // silent). A failed or refused save stays named in the header notice
        // - with Retry save or Reload - for as long as it stands, and the run
        // durability barrier is unchanged (CastingWorkspaceSession refuses a
        // Run whose intent is not durable).
        private void ShowSaveState()
        {
            if (_notice == null) return;
            string state = _session.FooterSaveState;
            string problem = WorkspaceFooterText.SaveProblem(state);
            _saveIndicator = WorkspaceFooterText.SaveIndicator(state);
            string action = WorkspaceFooterText.RecoveryAction(state);
            if (_noticeRecovery != null)
            {
                _noticeRecovery.gameObject.SetActive(action != null);
                if (action != null) PlannerNativeKit.SetCaption(_noticeRecovery, WorkspaceFooterText.RecoveryCaption(action));
            }
            ShowStandingNotice(problem);
        }

        private void RecoveryCommand()
        {
            string action = WorkspaceFooterText.RecoveryAction(_session.FooterSaveState);
            if (action == WorkspaceFooterText.ReloadAction)
            {
                ReloadCommand();
                return;
            }
            if (action == WorkspaceFooterText.RetrySaveAction)
            {
                bool saved = _session.RetryFailedSave();
                Feedback(saved ? PlannerText.Get("workspace.status.saveSuccess")
                    : WorkspaceFooterText.SaveProblem(_session.FooterSaveState), !saved);
            }
        }

        // A command's outcome. Only a problem is shown (until the next
        // command); a routine success ("Casting added", "Mode changed") is
        // no longer announced - the plan itself shows the change.
        private void Feedback(string text, bool problem = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            _lastCommandMessage = text;
            if (!problem) return;
            _commandProblem = text;
            _feedbackShown = true;
            ShowStandingNotice(WorkspaceFooterText.SaveProblem(_session.FooterSaveState));
        }

        // What the header notice says now, in priority order: the command
        // problem just reported, a standing save problem, an automatic
        // spellbook-removal edit (with its Undo), the last refused attempt
        // while its problems are being navigated, a one-time load note.
        private string StandingNotice(string saveProblem)
        {
            if (_feedbackShown && !string.IsNullOrEmpty(_commandProblem)) return _commandProblem;
            if (saveProblem != null) return saveProblem;
            string removal = _session.SpellbookReconciliationNotice;
            if (!string.IsNullOrEmpty(removal))
                return string.IsNullOrEmpty(_session.LastAttemptMessage) ||
                    _session.LastAttemptMessage.StartsWith(removal, StringComparison.Ordinal)
                    ? removal : PlannerText.Get("workspace.notice.lastAttempt", removal, _session.LastAttemptMessage);
            if (_session.ProblemNavigation.Active && !string.IsNullOrEmpty(_session.LastAttemptMessage))
                return _session.LastAttemptMessage;
            return _loadNote;
        }

        // Unity calls stay in their own frame: the commands above are also
        // driven by detached fixtures without a native runtime.
        private void ShowStandingNotice(string saveProblem)
        {
            if (ReferenceEquals(_notice, null)) return;
            RenderNotice(StandingNotice(saveProblem));
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void RenderNotice(string text)
        {
            _noticeText = text ?? string.Empty;
            bool show = _noticeText.Length != 0;
            if (_notice.gameObject.activeSelf != show) _notice.gameObject.SetActive(show);
            if (!string.Equals(_notice.text, _noticeText, StringComparison.Ordinal)) _notice.text = _noticeText;
            _notice.color = string.Equals(_noticeText, _loadNote, StringComparison.Ordinal)
                ? PlannerNativeKit.BodyInk : BlockedInk;
        }

        // ------------------------------------------------------------------
        // Rebuilds (on refresh only)
        // ------------------------------------------------------------------

        private void RebuildHeader(CastingGraphView view)
        {
            _headerStatus.text = WorkspaceHeaderText.Describe(view.SelectedRoutineName,
                view.RoutineCastingCount, view.RoutineReadyCount, view.RoutineHiddenCount) +
                (!_session.SavesRefused ? string.Empty
                    : _session.StorageHold != PlanHold.None ? PlannerText.Get("workspace.status.choose")
                    : _session.LegacyImportBlocked ? PlannerText.Get("workspace.status.importFile")
                    : PlannerText.Get("workspace.status.readFile"));
            KingmakerUiFactory.DestroyChildren(_routineBar);
            TextMeshProUGUI label = _kit.Text(_routineBar, "RoutineLabel", PlannerText.Get("workspace.routine"), PlannerTextRole.Heading, 18f,
                TextAlignmentOptions.MidlineLeft);
            KingmakerUiFactory.SetAnchors(label.rectTransform, 0f, 0f, 0f, 1f);
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(92f, 0f);
            float x = 96f;
            foreach (CastingGraphRoutineTab routine in view.Routines)
            {
                string captured = routine.RoutineId;
                Button tab = _kit.Button(_routineBar, "Routine." + captured,
                    routine.Name + " (" + routine.CastingCount + ")", () => Command(() =>
                        _session.SelectRoutine(captured), "routine-switch"), PlannerTextRole.Button, 16f);
                _kit.SetSelected(tab, routine.Selected);
                RectTransform rect = RectOf(tab);
                KingmakerUiFactory.SetAnchors(rect, 0f, 0.08f, 0f, 0.92f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(160f, 0f);
                rect.anchoredPosition = new Vector2(x, 0f);
                x += 168f;
            }
            BuildHiddenPlanButton(view.RoutineHiddenCount);
        }

        // Native UI finish (UI-06): each entry is a paper slip (the
        // character sheet's) with its framed icon, the name and type that
        // tell entries apart, and a planned-casting count only when there is
        // one; the selected entry wears the thin frame in burgundy.
        private void RebuildCatalogue(CastingGraphView view)
        {
            if (_controllerNavigation != null) _controllerNavigation.BeforeRebuild();
            foreach (KeyValuePair<PlannerSourceCategory, Button> pair in _categoryTabs)
                _kit.SetSelected(pair.Value, pair.Key == _sourceCategory);
            KingmakerUiFactory.DestroyChildren(_catalogueContent);
            int shown = 0;
            foreach (CastingGraphCatalogueEntry entry in view.Catalogue)
            {
                // The selected buff stays listed even when filtered out.
                if (!entry.Selected &&
                    (!WorkspaceSourceLabels.Matches(entry.Source, _buffQuery) ||
                     !WorkspaceSourceLabels.MatchesCategory(entry.Source, _sourceCategory))) continue;
                shown++;
                string captured = entry.SourceId;
                string count = CastingGraphText.CatalogueCount(entry.RoutineCount, entry.PlanCount,
                    view.SelectedRoutineName);
                RectTransform rect = KingmakerUiFactory.CreateRect("Source." + captured, _catalogueContent);
                KingmakerUiFactory.AddLayout(rect, count.Length == 0 ? 54f : 64f);
                Image background = _kit.Paint(rect, PlannerNativeKit.PaperSlip,
                    entry.Selected ? Color.white : new Color(1f, 1f, 1f, 0.82f), true) ??
                    KingmakerUiFactory.AddPanel(rect, entry.Selected
                        ? new Color(1f, 0.95f, 0.84f, 0.95f) : new Color(1f, 1f, 1f, 0f));
                Button button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                if (_controllerAuthoring) ControllerControlIdentity.Set(button, "buff/" + captured, "Catalogue");
                ApplyRowHover(button, entry.Selected);
                button.onClick.AddListener(() => Command(
                    () => _session.SelectGraphBuff(captured, _shown.Drawn), "buff-switch"));
                // Right-click reads the spell; it never selects, authors or
                // mutates anything (everyday-use v1.2 E05).
                AddSpellInspect(button, () => _session.BuildGraph(_shown.Drawn),
                    entry.Selected && view.SelectedSourceExact ? view.SelectedSourceAbility : entry.Source.IconAbility,
                    entry.Selected && view.SelectedSourceExact,
                    entry.Selected && view.SelectedSourceExact ? view.SelectedCasterUnitId : null, entry.Label);
                if (entry.Selected) _kit.Frame(rect, PlannerNativeKit.ThinFrame, PlannerNativeKit.Burgundy, "Selected");
                AddIcon(rect, entry.Source.IconAbility, 38f, 8f);
                TextMeshProUGUI name = _kit.Text(rect, "Name", entry.Label,
                    entry.Selected ? PlannerTextRole.Strong : PlannerTextRole.Body, 16f, TextAlignmentOptions.TopLeft);
                if (entry.Selected) name.color = PlannerNativeKit.Burgundy;
                name.enableAutoSizing = true;
                name.fontSizeMin = 11f;
                name.fontSizeMax = 16f;
                name.overflowMode = TextOverflowModes.Ellipsis;
                if (_controllerAuthoring)
                {
                    name.enableAutoSizing = false; name.fontSize = 18;
                    name.enableWordWrapping = true;
                }
                KingmakerUiFactory.Stretch(name.rectTransform, 54f, 8f, count.Length == 0 ? 5f : 20f, 6f);
                if (count.Length != 0)
                {
                    TextMeshProUGUI planned = _kit.Text(rect, "Count", count, PlannerTextRole.Small, 13f,
                        TextAlignmentOptions.BottomLeft);
                    planned.color = entry.RoutineCount == 0 ? PlannerNativeKit.SecondaryInk : LegalInk;
                    planned.enableWordWrapping = false;
                    KingmakerUiFactory.Stretch(planned.rectTransform, 54f, 8f, 4f, 40f);
                }
            }
            if (shown == 0)
            {
                TextMeshProUGUI none = _kit.Text(_catalogueContent, "NoMatch",
                    _buffQuery.Length == 0 ? PlannerText.Get("catalog.empty") : PlannerText.Get("workspace.search.missing", _buffQuery),
                    PlannerTextRole.Secondary, 15f, TextAlignmentOptions.MidlineLeft);
                KingmakerUiFactory.AddLayout(none.rectTransform, 30f);
            }
            FitControllerCatalogueRows();
        }

        private void FitControllerCatalogueRows()
        {
            if (!_controllerAuthoring || !_scaling.Resolution.Available) return;
            float width = Math.Max(100, _catalogueContent.rect.width - 64);
            foreach (Transform tile in _catalogueContent)
            {
                if (!tile.gameObject.activeSelf) continue;
                Transform child = tile.Find("Name");
                if (child == null) continue;
                TMP_Text name = child.GetComponent<TMP_Text>();
                tile.GetComponent<LayoutElement>().preferredHeight = Math.Max(64,
                    name.GetPreferredValues(name.text, width, 0).y + (tile.Find("Count") == null ? 16 : 32));
            }
        }

        private void RebuildBanner(CastingGraphView view)
        {
            Sprite icon = ResolveAbilityIcon(view.SelectedSourceIcon);
            _bannerIcon.sprite = icon;
            _bannerIcon.color = icon == null ? new Color(0f, 0f, 0f, 0f) : Color.white;
            _bannerTitle.text = view.SelectedSourceCaption;
            string kind = CastingGraphText.TargetingLabel(view.SelectedSourceIsGroup, view.SelectedSourceIsArea);
            _bannerDetail.text = view.OtherRoutineCastings == 0 ? PlannerText.Get("workspace.banner.routine", kind, view.Castings.Count, view.SelectedRoutineName)
                : PlannerText.Get("workspace.banner.other", kind, view.Castings.Count, view.SelectedRoutineName, view.OtherRoutineCastings);
            // The next step while adding; nothing while editing one casting
            // (the sidebar is about that casting then).
            CastingGraphCasterNode caster = view.CasterById(view.SelectedCasterUnitId);
            bool sourceChosen = caster != null && caster.Sources.Any(value => value.Selected);
            _guidance.text = view.Inspector != null ? string.Empty
                : CastingGraphText.NextStep(view.SelectedSourceId.Length != 0, caster != null, sourceChosen,
                    view.SelectedSourceIsGroup == true);
            // Right-click the selected-spell header: the exact variant's
            // description when a concrete row is selected, else base text.
            AddSpellInspect(_bannerIcon != null ? (Component)_bannerIcon : (Component)_bannerTitle,
                () => _session.BuildGraph(_shown.Drawn), view.SelectedSourceAbility,
                view.SelectedSourceExact, view.SelectedSourceExact ? view.SelectedCasterUnitId : null,
                view.SelectedSourceCaption);
        }

        private GraphLayoutMetrics MetricsFor(float width)
        {
            var metrics = new GraphLayoutMetrics { SourceRowHeight = 50f };
            float usable = Mathf.Max(600f, width);
            metrics.CasterLaneWidth = Mathf.Round(usable * 0.36f);
            metrics.TargetLaneWidth = Mathf.Round(usable * 0.24f);
            metrics.ChipLaneWidth = usable - metrics.CasterLaneWidth - metrics.TargetLaneWidth;
            metrics.ChipWidth = Mathf.Min(190f, metrics.ChipLaneWidth - 40f);
            return metrics;
        }

        // The graph viewport's size. A just-created root canvas may not have
        // taken its final size yet. Predict the viewport using the same
        // logical insets and anchors as the settled layout.
        private Vector2 GraphViewportSize()
        {
            Rect rect = _graphViewport.rect;
            if (rect.width > 300f && rect.height > 200f) return rect.size;
            return new Vector2(
                WorkspaceFooterLayout.GraphViewportWidth(_scaling.Resolution.LogicalWidth, _controllerAuthoring),
                WorkspaceFooterLayout.GraphViewportHeight(_scaling.Resolution.LogicalHeight, _controllerAuthoring));
        }

        private void RebuildGraph(CastingGraphView view, bool preserveNormalizedScroll = true)
        {
            _graphLayoutPending = !_scaling.Resolution.Available;
            if (_graphLayoutPending) return;
            float scroll = preserveNormalizedScroll ? _graphScroll.verticalNormalizedPosition : 1f;
            KingmakerUiFactory.DestroyChildren(_graphContent);
            Canvas.ForceUpdateCanvases();
            Vector2 viewport = GraphViewportSize();
            _laidOutViewportSize = _graphViewport.rect.size;
            GraphLayoutMetrics m = MetricsFor(viewport.x);
            GraphLayoutResult layout = CastingGraphLayout.Compute(view, m);
            _lastLayout = layout;
            _lastMetrics = m;
            float height = Mathf.Max(layout.Height, viewport.y);
            _graphContent.sizeDelta = new Vector2(0f, height);
            RectTransform lines = Layer("Lines");
            RectTransform chips = Layer("Chips");
            RectTransform casters = Layer("Casters");
            RectTransform targets = Layer("Targets");
            if (view.Casters.Count == 0)
                Hint(casters, "NoCaster", view.SelectedSourceId.Length == 0 ? string.Empty
                    : PlannerText.Get("workspace.graph.noneParty"), 6f, 10f, m.CasterLaneWidth - 12f);
            foreach (CastingGraphCasterNode caster in view.Casters)
                BuildCasterNode(casters, caster, layout, m);
            foreach (CastingGraphTargetNode target in view.Targets)
                BuildTargetNode(targets, target, layout, m);
            if (view.RoutineCastingCount == 0 && view.RoutineHiddenCount != 0)
                Hint(chips, "NoCasting", PlannerText.Get("party.none.hint", view.RoutineHiddenCount),
                    m.ChipLaneLeft + 16f, 40f, m.ChipLaneWidth - 32f);
            else if (view.Castings.Count == 0 && view.SelectedSourceId.Length != 0)
                Hint(chips, "NoCasting", PlannerText.Get("workspace.graph.emptyRoutine", view.SelectedRoutineName),
                    m.ChipLaneLeft + 16f, 40f, m.ChipLaneWidth - 32f);
            foreach (GraphConnection connection in layout.Connections)
            {
                CastingGraphCasting casting = view.CastingById(connection.CastingId);
                if (casting == null) continue;
                Color colour = casting.Selected ? Burgundy
                    : casting.Readiness == ResolvedCastingReadiness.Blocked ? BlockedInk
                    : casting.Readiness == ResolvedCastingReadiness.Ready ||
                      casting.Readiness == ResolvedCastingReadiness.AlreadySatisfied ? Ink : InkFaint;
                float thickness = casting.Selected ? SelectedLineThickness : LineThickness;
                DrawSegment(lines, "Ink." + casting.CastingId + ".in", connection.Inbound, colour, thickness);
                DrawSegment(lines, "Ink." + casting.CastingId + ".out", connection.Outbound, colour, thickness);
                foreach (KeyValuePair<string, GraphSegment> branch in connection.Branches)
                    DrawDashed(lines, "Branch." + casting.CastingId + "." + branch.Key, branch.Value,
                        casting.Selected ? Burgundy : InkFaint, 1.5f);
                // Wide invisible corridors: the line is easy to click without
                // pixel precision; both select this casting only.
                Corridor(lines, "Line." + casting.CastingId + ".in", connection.Inbound, casting.CastingId);
                Corridor(lines, "Line." + casting.CastingId + ".out", connection.Outbound, casting.CastingId);
            }
            foreach (GraphChipPlacement placement in layout.Chips)
            {
                CastingGraphCasting casting = view.CastingById(placement.CastingId);
                if (casting != null) BuildChip(chips, casting, placement, m);
            }
            if (preserveNormalizedScroll)
            {
                Canvas.ForceUpdateCanvases();
                _graphScroll.verticalNormalizedPosition = Mathf.Clamp01(scroll);
            }
        }

        private RectTransform Layer(string name)
        {
            RectTransform layer = KingmakerUiFactory.CreateRect(name, _graphContent);
            KingmakerUiFactory.Stretch(layer);
            return layer;
        }

        // Positions a child at graph coordinates (top-left origin, y down).
        private static RectTransform Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        private void Hint(RectTransform parent, string name, string text, float x, float y, float width)
        {
            if (string.IsNullOrEmpty(text)) return;
            TextMeshProUGUI hint = _kit.Text(parent, name, text, PlannerTextRole.Secondary, 15f,
                TextAlignmentOptions.TopLeft);
            hint.fontStyle = FontStyles.Italic;
            Place(hint.rectTransform, x, y, width, 80f);
        }

        // Native UI finish (UI-11): a caster is a framed portrait and name on
        // the paper; each exact source is a paper slip whose second line says
        // what the plan leaves of it and what it spends (UI-06/UI-07). The
        // chosen caster and source wear the thin frame in burgundy.
        private void BuildCasterNode(RectTransform layer, CastingGraphCasterNode caster, GraphLayoutResult layout,
            GraphLayoutMetrics m)
        {
            float top;
            if (!layout.CasterTops.TryGetValue(caster.UnitId, out top)) return;
            string captured = caster.UnitId;
            RectTransform header = Place(KingmakerUiFactory.CreateRect("Caster." + (caster.IsUnresolved
                ? "unresolved" : caster.UnitId), layer), 0f, top, m.CasterLaneWidth - 6f, m.CasterHeaderHeight - 4f);
            Image background = KingmakerUiFactory.AddPanel(header, caster.Selected
                ? new Color(1f, 0.95f, 0.84f, 0.55f) : new Color(1f, 1f, 1f, 0f));
            if (!caster.IsUnresolved)
            {
                Button button = header.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                ApplyRowHover(button, caster.Selected);
                button.onClick.AddListener(() => Command(() =>
                    SurfaceClick(_session.ClickGraphCaster(captured, _shown.Drawn)), "provider-switch"));
            }
            if (caster.Selected)
            {
                RectTransform rule = KingmakerUiFactory.CreateRect("Selected", header);
                KingmakerUiFactory.SetAnchors(rule, 0f, 0f, 0f, 1f);
                rule.pivot = new Vector2(0f, 0.5f);
                rule.sizeDelta = new Vector2(3f, 0f);
                KingmakerUiFactory.AddPanel(rule, PlannerNativeKit.Burgundy).raycastTarget = false;
            }
            AddPortrait(header, caster.IsUnresolved ? null : caster.UnitId, 44f, 8f);
            TextMeshProUGUI name = _kit.Text(header, "Name", caster.DisplayName, PlannerTextRole.Strong, 18f,
                TextAlignmentOptions.TopLeft);
            if (caster.Selected) name.color = PlannerNativeKit.Burgundy;
            name.enableWordWrapping = false;
            name.overflowMode = TextOverflowModes.Ellipsis;
            KingmakerUiFactory.Stretch(name.rectTransform, 60, 4, 22, 4);
            if (caster.Note.Length != 0)
            {
                TextMeshProUGUI note = _kit.Text(header, "Note", caster.Note, PlannerTextRole.Small, 13f,
                    TextAlignmentOptions.BottomLeft);
                if (caster.IsUnresolved) note.color = BlockedInk;
                note.enableWordWrapping = false;
                note.overflowMode = TextOverflowModes.Ellipsis;
                KingmakerUiFactory.Stretch(note.rectTransform, 60, 4, 4, 30);
            }
            for (int index = 0; index < caster.Sources.Count; index++)
            {
                CastingGraphSourceRow row = caster.Sources[index];
                float rowTop;
                if (!layout.SourceRowTops.TryGetValue(CastingGraphLayout.SourceRowKey(caster.UnitId, row.ProviderKey),
                        out rowTop)) continue;
                RectTransform rect = Place(KingmakerUiFactory.CreateRect("Provider." + caster.UnitId + "." + index,
                    layer), 22f, rowTop, m.CasterLaneWidth - 24f, m.SourceRowHeight - 4f);
                Image rowBackground = _kit.Paint(rect, PlannerNativeKit.PaperSlip,
                    row.Selected ? Color.white : new Color(1f, 1f, 1f, 0.78f), true) ??
                    KingmakerUiFactory.AddPanel(rect, row.Selected
                        ? new Color(0.99f, 0.90f, 0.78f, 1f) : new Color(1f, 0.97f, 0.90f, 0.55f));
                if (row.Selected) _kit.Frame(rect, PlannerNativeKit.ThinFrame, PlannerNativeKit.Burgundy, "Selected");
                Button button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = rowBackground;
                ApplyRowHover(button, row.Selected);
                string key = row.ProviderKey;
                ControllerControlIdentity.Set(button, "provider/" + caster.UnitId + "/" + key, "Casters");
                button.onClick.AddListener(() => Command(() =>
                    SurfaceClick(_session.ClickGraphSource(key, _shown.Drawn)), "provider-switch"));
                TextMeshProUGUI label = _kit.Text(rect, "Label", row.Label,
                    PlannerTextRole.Strong, 15f, TextAlignmentOptions.TopLeft);
                if (row.Selected) label.color = PlannerNativeKit.Burgundy;
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Ellipsis;
                KingmakerUiFactory.Stretch(label.rectTransform, 10, 8, 19, 2);
                TextMeshProUGUI count = _kit.Text(rect, "Capacity", CastingGraphText.SourceLine(row.Usable,
                        row.BlockedReason, row.CapacityText, row.PoolLabel, row.SharedPoolWith, row.Capacity != null && row.Capacity.Kind != CastingCapacityKind.Unknown),
                    PlannerTextRole.Small, 13f, TextAlignmentOptions.BottomLeft);
                count.color = row.Usable ? LegalInk : BlockedInk;
                count.enableAutoSizing = true;
                count.fontSizeMin = 10f;
                count.fontSizeMax = 13f;
                count.enableWordWrapping = false;
                count.overflowMode = TextOverflowModes.Ellipsis;
                KingmakerUiFactory.Stretch(count.rectTransform, 10, 8, 2, 23);
            }
        }

        // A recipient: framed portrait and name on a paper slip whose wash
        // says whether a click can give it this casting (the hint says what
        // the click does, UI-05).
        private void BuildTargetNode(RectTransform layer, CastingGraphTargetNode target, GraphLayoutResult layout,
            GraphLayoutMetrics m)
        {
            float top;
            if (!layout.TargetTops.TryGetValue(target.UnitId, out top)) return;
            string captured = target.UnitId;
            RectTransform rect = Place(KingmakerUiFactory.CreateRect("Target." + target.UnitId, layer),
                m.TargetLaneLeft + 6f, top, m.TargetLaneWidth - 8f, m.TargetNodeHeight);
            bool legal = target.Legality == CastingGraphTargetLegality.Legal;
            bool illegal = target.Legality == CastingGraphTargetLegality.Illegal;
            Color wash = legal ? new Color(0.86f, 0.93f, 0.80f, 1f)
                : illegal ? new Color(0.86f, 0.84f, 0.81f, 0.85f) : new Color(1f, 1f, 1f, 0.82f);
            Image background = _kit.Paint(rect, PlannerNativeKit.PaperSlip, wash, true) ??
                KingmakerUiFactory.AddPanel(rect, legal
                    ? new Color(0.93f, 0.97f, 0.88f, 0.80f) : new Color(1f, 0.97f, 0.90f, 0.45f));
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ApplyRowHover(button, false);
            button.onClick.AddListener(() => Command(() =>
                SurfaceClick(_session.ClickGraphRecipient(captured, _shown.Drawn)), "recipient-toggle"));
            Image portrait = AddPortrait(rect, target.UnitId, 62f, 8f);
            if (portrait != null && illegal) portrait.color = new Color(0.55f, 0.50f, 0.48f, 0.75f);
            TextMeshProUGUI name = _kit.Text(rect, "Name", target.DisplayName, PlannerTextRole.Strong, 16f,
                TextAlignmentOptions.TopLeft);
            name.enableWordWrapping = false;
            name.overflowMode = TextOverflowModes.Ellipsis;
            KingmakerUiFactory.Stretch(name.rectTransform, 64, 6, 48, 8);
            TextMeshProUGUI hint = _kit.Text(rect, "Hint", illegal ? target.IllegalReason : target.Hint,
                PlannerTextRole.Small, 13f, TextAlignmentOptions.TopLeft);
            hint.color = illegal ? BlockedInk : legal ? LegalInk : PlannerNativeKit.SecondaryInk;
            hint.enableAutoSizing = true;
            hint.fontSizeMin = 10f;
            hint.fontSizeMax = 13f;
            KingmakerUiFactory.Stretch(hint.rectTransform, 64, 6, 4, 30);
        }

        // Native UI finish (UI-04): a casting is a light paper slip (the
        // dialogue's notched sheet) on its ink line: its order and one
        // concise state ("Active · Will skip"), then only meaningful detail
        // (enabled enhancements, a group's reach). Selected: the thin frame
        // and order in burgundy; not ready: the state in the blocked ink.
        private void BuildChip(RectTransform layer, CastingGraphCasting casting, GraphChipPlacement placement,
            GraphLayoutMetrics m)
        {
            string captured = casting.CastingId;
            RectTransform rect = Place(KingmakerUiFactory.CreateRect("Casting." + casting.CastingId, layer),
                placement.Left.X, placement.Top, m.ChipWidth, m.ChipHeight);
            Image background = _kit.Paint(rect, PlannerNativeKit.PaperSlip, Color.white, true) ??
                KingmakerUiFactory.AddPanel(rect, KingmakerUiFactory.ToColor(casting.Selected
                    ? PlannerParchmentPalette.ChipGroundSelected : PlannerParchmentPalette.ChipGround));
            bool blocked = casting.Readiness == ResolvedCastingReadiness.Blocked || casting.ShortInOnePass;
            if (casting.Selected) _kit.Frame(rect, PlannerNativeKit.ThinFrame, PlannerNativeKit.Burgundy, "Selected");
            else if (blocked) _kit.Frame(rect, PlannerNativeKit.ThinFrame, BlockedInk, "Blocked");
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ApplyRowHover(button, casting.Selected);
            button.onClick.AddListener(() => Command(() => _session.FocusGraphCasting(captured)));
            AddSpellInspect(button, () => _session.BuildGraph(_shown.Drawn),
                casting.SpellAbility, true, casting.CasterUnitId, ChipInspectTitle(casting, _lastView));
            string status = (_session.ProblemNavigation.Active && casting.Selected
                ? PlannerText.Get("workspace.chip.problem", _session.ProblemNavigation.Position, _session.ProblemNavigation.Count) : casting.StatusLabel) +
                (casting.ShortInOnePass ? PlannerText.Get("workspace.chip.short") : string.Empty) +
                (casting.RedundantInOnePass ? PlannerText.Get("workspace.chip.covered") : string.Empty) +
                (casting.NeedsReview ? PlannerText.Get("workspace.chip.review") : string.Empty);
            TextMeshProUGUI first = _kit.Text(rect, "Status", casting.OrderLabel + "  " + status,
                PlannerTextRole.Strong, 15f, TextAlignmentOptions.TopLeft);
            first.color = blocked ? BlockedInk : casting.Selected ? PlannerNativeKit.Burgundy : PlannerNativeKit.BodyInk;
            first.enableAutoSizing = true;
            first.fontSizeMin = 11f;
            first.fontSizeMax = 15f;
            first.enableWordWrapping = false;
            first.overflowMode = TextOverflowModes.Ellipsis;
            var details = new List<string>();
            if (casting.IsGroup) details.Add(PlannerText.Get("workspace.chip.reach", casting.Beneficiaries.Count));
            details.AddRange(casting.EnhancementBadges.Where(value => !string.IsNullOrEmpty(value)));
            if (details.Count == 0)
            {
                KingmakerUiFactory.Stretch(first.rectTransform, 9, 7, 6, 6);
                first.alignment = TextAlignmentOptions.MidlineLeft;
                return;
            }
            KingmakerUiFactory.Stretch(first.rectTransform, 9, 7, 22, 4);
            TextMeshProUGUI second = _kit.Text(rect, "Detail", string.Join(" · ", details.ToArray()),
                PlannerTextRole.Small, 13f, TextAlignmentOptions.BottomLeft);
            second.enableAutoSizing = true;
            second.fontSizeMin = 10f;
            second.fontSizeMax = 13f;
            second.enableWordWrapping = false;
            second.overflowMode = TextOverflowModes.Ellipsis;
            KingmakerUiFactory.Stretch(second.rectTransform, 9, 7, 4, 25);
        }

        // The chip's spell title for the inspect: the provider key's tail
        // (book/level context lives in the inspector), or the order label.
        // "#2 Resistance": the casting's order and the spell as the game names
        // it; when the source is gone from the party snapshot, the buff shown
        // in the banner (the graph only shows that buff's castings) - never
        // a provider-key fragment (D12).
        internal static string ChipInspectTitle(CastingGraphCasting casting, CastingGraphView view)
        {
            string name = !string.IsNullOrWhiteSpace(casting.SpellTitle) ? casting.SpellTitle
                : view != null && !string.IsNullOrWhiteSpace(view.SelectedSourceCaption)
                    ? view.SelectedSourceCaption : "Spell";
            return (casting.OrderLabel + " " + name).Trim();
        }

        // A straight ink segment: one rotated Image (graph y points down,
        // Unity's up, so the angle is negated).
        private void DrawSegment(RectTransform layer, string name, GraphSegment segment, Color colour,
            float thickness)
        {
            if (segment.Length < 0.5f) return;
            RectTransform rect = KingmakerUiFactory.CreateRect(name, layer);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(segment.Length, thickness);
            rect.anchoredPosition = new Vector2(segment.Center.X, -segment.Center.Y);
            rect.localRotation = Quaternion.Euler(0f, 0f, -segment.AngleDegrees);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
        }

        // Derived beneficiary branch: dashes along the segment (never a
        // casting, never clickable).
        private void DrawDashed(RectTransform layer, string name, GraphSegment segment, Color colour, float thickness)
        {
            const float dash = 7f;
            const float gap = 5f;
            if (segment.Length < 1f) return;
            float dx = (segment.To.X - segment.From.X) / segment.Length;
            float dy = (segment.To.Y - segment.From.Y) / segment.Length;
            int index = 0;
            for (float start = 0f; start < segment.Length; start += dash + gap)
            {
                float end = Mathf.Min(segment.Length, start + dash);
                var from = new GraphPoint(segment.From.X + dx * start, segment.From.Y + dy * start);
                var to = new GraphPoint(segment.From.X + dx * end, segment.From.Y + dy * end);
                DrawSegment(layer, name + "." + index++, new GraphSegment(from, to), colour, thickness);
            }
        }

        // The invisible, wide hit corridor along a connection segment.
        private void Corridor(RectTransform layer, string name, GraphSegment segment, string castingId)
        {
            if (segment.Length < 2f) return;
            RectTransform rect = KingmakerUiFactory.CreateRect(name, layer);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(segment.Length, CorridorThickness);
            rect.anchoredPosition = new Vector2(segment.Center.X, -segment.Center.Y);
            rect.localRotation = Quaternion.Euler(0f, 0f, -segment.AngleDegrees);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            string captured = castingId;
            button.onClick.AddListener(() => Command(() => _session.FocusGraphCasting(captured)));
        }

        // Rows, chips and portraits: a restrained hover on their own panel,
        // exactly one control at a time (pointer-only highlight).
        private static void ApplyRowHover(Button button, bool selected)
        {
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = selected ? new Color(0.97f, 0.90f, 0.82f, 1f) : new Color(0.90f, 0.84f, 0.74f, 1f);
            colors.pressedColor = new Color(0.80f, 0.72f, 0.60f, 1f);
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.8f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            KingmakerUiFactory.OwnPointerHighlight(button);
        }

        private Image AddPortrait(RectTransform parent, string unitId, float size, float x)
        {
            RectTransform rect = KingmakerUiFactory.CreateRect("Portrait", parent);
            KingmakerUiFactory.SetAnchors(rect, 0f, 1f, 0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(size * 0.78f, size);
            rect.anchoredPosition = new Vector2(x, -4f);
            Sprite portrait = unitId == null ? null : BuffPlannerScreenView.ResolvePortrait(unitId);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = portrait;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.color = portrait == null ? new Color(0.35f, 0.25f, 0.18f, 0.35f) : Color.white;
            _kit.Frame(rect, PlannerNativeKit.PortraitFrame, Color.white);
            return image;
        }

        private void AddIcon(RectTransform parent, AbilityKey ability, float size, float x)
        {
            RectTransform rect = KingmakerUiFactory.CreateRect("Icon", parent);
            KingmakerUiFactory.SetAnchors(rect, 0f, 0.5f, 0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(x, 0f);
            Sprite icon = ResolveAbilityIcon(ability);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.color = icon == null ? new Color(0f, 0f, 0f, 0f) : Color.white;
            if (icon != null) _kit.Frame(rect, PlannerNativeKit.ThinFrame, Color.white);
        }

        private static Sprite ResolveAbilityIcon(AbilityKey ability)
        {
            if (ability == null) return null;
            try
            {
                if (!string.IsNullOrWhiteSpace(ability.VariantGuid))
                {
                    BlueprintAbility concrete = ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(ability.VariantGuid);
                    if (concrete != null && concrete.Icon != null) return concrete.Icon;
                }
                BlueprintAbility parent = ResourcesLibrary.TryGetBlueprint<BlueprintAbility>(ability.BaseAbilityGuid);
                return parent == null ? null : parent.Icon;
            }
            catch (Exception)
            {
                // A non-ability source (item, fact) shows no icon.
                return null;
            }
        }

        // ------------------------------------------------------------------
        // Inspector
        // ------------------------------------------------------------------

        private void RebuildInspector(CastingGraphView view)
        {
            KingmakerUiFactory.DestroyChildren(_inspectorContent);
            _sectionCount = 0;
            RebuildImportNotices();
            if (view.Inspector == null)
            {
                _inspectorTitle.text = PlannerText.Get("workspace.newCasting");
                RebuildNextCasting(view);
                return;
            }
            RebuildCastingInspector(view, view.Inspector);
        }

        // Native UI finish (UI-05), adding a casting: only the current step's
        // instruction, the chosen source in brief, the Share choice where it
        // applies, and the default for new castings - its own scope, named so.
        private void RebuildNextCasting(CastingGraphView view)
        {
            CastingGraphCasterNode caster = view.CasterById(view.SelectedCasterUnitId);
            CastingGraphSourceRow row = caster == null ? null
                : caster.Sources.FirstOrDefault(value => value.Selected);
            Line("NextStep", CastingGraphText.NextStep(view.SelectedSourceId.Length != 0, caster != null,
                row != null, view.SelectedSourceIsGroup == true), PlannerTextRole.Strong, 17f,
                PlannerNativeKit.HeadingInk);
            if (row != null)
            {
                Line("SourceDetail", caster.DisplayName + " · " + row.Label, PlannerTextRole.Body, 15f, null);
                Line("SourceCapacity", CastingGraphText.SourceLine(row.Usable, row.BlockedReason, row.CapacityText,
                    row.PoolLabel, row.SharedPoolWith, row.Capacity != null && row.Capacity.Kind != CastingCapacityKind.Unknown), PlannerTextRole.Small, 13f, row.Usable ? LegalInk : BlockedInk);
            }
            // v1.2 §7 / E16: the Share control sits between the exact
            // source and the target click - the owner's authoring order.
            if (row != null && view.NextCastingModifiers != null &&
                view.NextCastingModifiers.Count != 0)
            {
                Section(PlannerText.Get("workspace.share"));
                foreach (CastingGraphModifierOption modifier in view.NextCastingModifiers)
                {
                    string id = modifier.ModifierId;
                    Checkbox("DraftModifier." + id, modifier.Title, modifier.Selected,
                        () => Surface(_session.ToggleDraftTargetingModifier(id, _shown.Drawn), "share"),
                        modifier.Selected || modifier.Available);
                    ModifierDetail(modifier, "DraftModifier");
                }
            }
            // The default for the NEXT castings (each casting keeps its own
            // afterwards; its options change only that one).
            Section(PlannerText.Get("workspace.newCastings"));
            bool recastDraft = _session.Draft.ExistingEffectPolicy == ExistingEffectPolicy.Overwrite;
            Checkbox("DraftRecastPolicy", PlannerText.Get("workspace.recast"), recastDraft, () =>
            {
                _session.Draft.ExistingEffectPolicy = recastDraft
                    ? ExistingEffectPolicy.SkipAlreadyActive : ExistingEffectPolicy.Overwrite;
            });
        }

        // Native UI finish (UI-05), editing one casting, in the owner's
        // order: Done; caster -> recipient and the source; the one outcome
        // line; Recast if active; Enhancements; the resource summary; then,
        // set apart, Remove casting. An unresolved source offers removal at
        // the top, where a stale duplicate can be removed without hunting
        // through its unavailable options. Order stays available compactly;
        // routines are chosen above.
        private void RebuildCastingInspector(CastingGraphView view, CastingGraphInspector inspector)
        {
            _inspectorTitle.text = PlannerText.Get("workspace.options");
            CastingProblemNavigation problems = _session.ProblemNavigation;
            bool problem = problems.Active && string.Equals(problems.Current.CastingId,
                inspector.CastingId, StringComparison.Ordinal);
            CastingGraphCasting chip = inspector.Chip;
            bool unresolvedSource = chip != null && string.IsNullOrEmpty(chip.SourceProviderKey);
            if (problem)
            {
                Line("ProblemPosition", PlannerText.Get("workspace.inspect.problem", inspector.RoutineName, problems.Position, problems.Count), PlannerTextRole.Strong, 17f, PlannerNativeKit.Burgundy);
                Line("ProblemBuff", view.SelectedSourceCaption, PlannerTextRole.Strong, 16f, null);
            }
            else ActionButton("DoneEditing", PlannerText.Get("common.done"), () => _session.ClearGraphFocus(), 108f);
            // 2. Who casts it on whom, and from which source.
            Line("Headline", RelationLine(view, inspector), PlannerTextRole.Strong, 18f, null);
            string source = SourceCaption(view, chip);
            if (source.Length != 0) Line("Source", source, PlannerTextRole.Secondary, 15f, null);
            if (inspector.ItemSourceNote.Length != 0)
                Line("ItemSourceNote", inspector.ItemSourceNote, PlannerTextRole.Small, 13f,
                    chip != null && chip.NeedsItemSourceChoice ? BlockedInk : (Color?)null);
            if (unresolvedSource)
                ActionButton("Remove", PlannerText.Get("workspace.inspect.remove", chip.OrderLabel), RemoveCastingCommand);
            RectTransform change = Row("ExplicitChange", 32f);
            RowButton(change, "ChangeRecipient",
                _session.GraphEditIntent == CastingGraphEditIntent.ChangeRecipient
                    ? PlannerText.Get("workspace.cancelRecipient") : PlannerText.Get("workspace.changeRecipient"),
                ToggleRecipientEditCommand, 0f, 0.5f);
            RowButton(change, "ChangeProvider",
                _session.GraphEditIntent == CastingGraphEditIntent.ChangeProvider
                    ? PlannerText.Get("workspace.cancelCaster") : PlannerText.Get("workspace.changeCaster"),
                ToggleProviderEditCommand, 0.5f, 1f);
            if (_session.GraphEditIntent == CastingGraphEditIntent.ChangeRecipient)
                Line("ChangeRecipientHint", PlannerText.Get("workspace.chooseRecipient"),
                    PlannerTextRole.Small, 13f, Burgundy);
            else if (_session.GraphEditIntent == CastingGraphEditIntent.ChangeProvider)
                Line("ChangeProviderHint", PlannerText.Get("workspace.chooseCaster"),
                    PlannerTextRole.Small, 13f, Burgundy);
            // 3. The one outcome line.
            string status = chip == null ? PlannerText.Get("workspace.absent") : chip.StatusLabel;
            Line("CastingStatus", status, PlannerTextRole.Strong, 16f,
                problem || chip != null && chip.Readiness == ResolvedCastingReadiness.Blocked ? BlockedInk : LegalInk);
            foreach (string reason in problem ? problems.Current.Reasons.Select(WorkspaceReasonText.Describe)
                : inspector.Reasons)
                Line("Reason", problem ? PlannerText.Get("workspace.inspect.notReady", reason) : reason, PlannerTextRole.Small, 14f, BlockedInk);
            if (problem)
            {
                Button previous = ActionButton("ProblemPrevious", PlannerText.Get("workspace.prevProblem"),
                    () => _session.NavigateProblem(-1));
                Button next = ActionButton("ProblemNext", PlannerText.Get("workspace.nextProblem"),
                    () => _session.NavigateProblem(1));
                PlannerNativeKit.SetEnabled(previous, problems.CanPrevious);
                PlannerNativeKit.SetEnabled(next, problems.CanNext);
                ActionButton("DoneEditing", PlannerText.Get("common.done"), () => _session.ClearGraphFocus(), 108f);
            }
            if (chip != null && chip.ShortInOnePass)
                Line("ShortInOnePass", PlannerText.Get("workspace.shortfall"),
                    PlannerTextRole.Small, 14f, BlockedInk);
            if (chip != null && chip.RedundantInOnePass)
                Line("Redundant", PlannerText.Get("workspace.redundant"),
                    PlannerTextRole.Small, 14f, null);
            if (inspector.ExecutionLimitation.Length != 0)
                Line("Limitation", PlannerText.Get("authoring.inspector.limitation", inspector.ExecutionLimitation),
                    PlannerTextRole.Small, 14f, BlockedInk);
            if (inspector.ReviewItems.Count != 0)
            {
                Section(PlannerText.Get("workspace.review"));
                foreach (string item in inspector.ReviewItems)
                    Line("ReviewItem", "· " + item, PlannerTextRole.Small, 14f, BlockedInk);
                ActionButton("ResolveImportReview", PlannerText.Get("workspace.resolve"), () =>
                    Surface(_session.ResolveFocusedImportReview(), "resolve review"));
            }
            // 4. This casting's own existing-effect choice.
            Checkbox("FocusedRecastPolicy", PlannerText.Get("workspace.recast"), inspector.RecastsExisting,
                () => Surface(_session.SetFocusedRecastPolicy(inspector.RecastsExisting
                    ? ExistingEffectPolicy.SkipAlreadyActive : ExistingEffectPolicy.Overwrite), "recast"));
            // An imported casting may be in the wrong shape for its buff: a
            // single-target casting of a group buff can become one group
            // casting centred on its caster, and a group casting of a
            // single-target buff a casting on one chosen member. Offered
            // only when the buff needs it.
            PlannedCasting focused = inspector.Casting;
            bool group = focused.TargetMode != CastingTargetMode.DirectTarget;
            bool? groupAbility = _session.FocusedCastingIsGroupAbility(_shown.Drawn);
            if (!group)
            {
                if (groupAbility == true)
                    ActionButton("FocusedMode.Group", PlannerText.Get("workspace.groupMode"),
                        () => Surface(_session.SetFocusedTargeting(CastingTargetMode.CasterCenteredOrigin, null, null,
                            null), "mode"));
            }
            else if (groupAbility == false)
            {
                Line("SingleHint", PlannerText.Get("workspace.singleHint"),
                    PlannerTextRole.Small, 14f, BlockedInk);
                foreach (CastingGraphTargetNode target in view.Targets)
                {
                    string unit = target.UnitId;
                    ActionButton("FocusedSingle." + unit, PlannerText.Get("authoring.inspector.singleTarget", target.DisplayName),
                        () => Surface(_session.SetFocusedTargeting(CastingTargetMode.DirectTarget, unit, null, null),
                            "mode"));
                }
            }
            if (group && inspector.CoverageText.Length != 0)
                Line("Coverage", inspector.CoverageText, PlannerTextRole.Small, 14f, null);
            // v1.2 §7 / E16: this casting's own Share control - on/off
            // through the normal authoring boundary (announces, autosaves,
            // undoable), with the same honest availability the compiler
            // judges. Disabling keeps a now-illegal ally target visible
            // and repairable.
            if (inspector.Modifiers != null && inspector.Modifiers.Count != 0)
            {
                Section(PlannerText.Get("workspace.share"));
                foreach (CastingGraphModifierOption modifier in inspector.Modifiers)
                {
                    string id = modifier.ModifierId;
                    Checkbox("FocusedModifier." + id, modifier.Title, modifier.Selected,
                        () => Surface(_session.ToggleFocusedTargetingModifier(id, _shown.Drawn), "share"),
                        modifier.Selected || modifier.Available);
                    ModifierDetail(modifier, "FocusedModifier");
                }
            }
            // 5. Enhancements: this casting only.
            Section(PlannerText.Get("workspace.enhancements"));
            if (inspector.Enhancements.Count == 0)
                Line("NoEnhancement", PlannerText.Get("workspace.noEnhancements"), PlannerTextRole.Secondary, 15f, null);
            foreach (CastingGraphEnhancementOption option in inspector.Enhancements)
            {
                string id = option.EnhancementId;
                bool usable = option.Selected || option.UnavailableReason.Length == 0;
                Checkbox("Enhancement." + id, option.Name + (option.Selected && !option.Required
                        ? PlannerText.Get("authoring.inspector.optional") : string.Empty), option.Selected,
                    () => Surface(_session.ToggleFocusedEnhancement(id, _shown.Drawn), "enhancement"), usable);
                var detail = new List<string>();
                if (!string.IsNullOrEmpty(option.ExpectedEffect)) detail.Add(option.ExpectedEffect);
                if (!string.IsNullOrEmpty(option.SourceName)) detail.Add(option.SourceName);
                if (!string.IsNullOrEmpty(option.BudgetText)) detail.Add(option.BudgetText);
                if (detail.Count != 0)
                    Line("EnhancementDetail", string.Join(" · ", detail.ToArray()), PlannerTextRole.Small, 13f,
                        option.PoolRemaining == 0 && !option.Selected ? BlockedInk : (Color?)null, 30f);
                if (option.UnavailableReason.Length != 0 && !option.Selected)
                    Line("EnhancementUnavailable", option.UnavailableReason, PlannerTextRole.Small, 13f, BlockedInk, 30f);
            }
            // 6. What this casting spends: nominal when the run skips it.
            Section(PlannerText.Get("footer.resources.title"));
            bool skipped = chip != null && chip.Readiness == ResolvedCastingReadiness.AlreadySatisfied &&
                !inspector.RecastsExisting;
            if (inspector.CostLines.Count == 0)
                Line("NoCost", PlannerText.Get("workspace.free"), PlannerTextRole.Body, 15f, null);
            foreach (string cost in inspector.CostLines)
                Line("Cost", skipped ? PlannerText.Get("workspace.inspect.ifCast", cost) : cost, PlannerTextRole.Body, 15f, null);
            if (skipped)
                Line("SkippedSpends", PlannerText.Get("workspace.skipSpends"), PlannerTextRole.Small, 13f, null);
            ActionButton("OpenResources", PlannerText.Get("workspace.resourceDetail"), ToggleResources, 170f, true);
            // Order within the routine (compact).
            Line("RoutineLine", CastingGraphText.OrderLine(inspector), PlannerTextRole.Small, 14f, null);
            RectTransform order = Row("Order", 30f);
            Button earlier = RowButton(order, "FocusedOrder.Earlier", PlannerText.Get("workspace.earlier"),
                () => Surface(_session.MoveFocusedCastingWithinRoutine(-1), "move"), 0f, 0.5f);
            PlannerNativeKit.SetEnabled(earlier, inspector.CanMoveEarlier);
            Button later = RowButton(order, "FocusedOrder.Later", PlannerText.Get("workspace.later"),
                () => Surface(_session.MoveFocusedCastingWithinRoutine(1), "move"), 0.5f, 1f);
            PlannerNativeKit.SetEnabled(later, inspector.CanMoveLater);
            if (inspector.LastRun.Length != 0)
                Line("LastRun", PlannerText.Get("authoring.inspector.lastRun", inspector.LastRun), PlannerTextRole.Small, 13f, null);
            // WP3: a genuine Draft (an imported choice still to finish) can be
            // marked Ready. A Disabled record from an earlier version is shown
            // honestly - it is never cast and never blocks - and is removed,
            // not re-enabled; no new Disabled record or duplicate is authored.
            if (inspector.Casting.State == CastingAuthoringState.Draft)
                ActionButton("MarkReady", PlannerText.Get("workspace.ready"), () => Surface(_session.SetFocusedCastingState(
                    CastingAuthoringState.Ready), "mark ready"));
            if (inspector.Casting.State == CastingAuthoringState.Disabled)
                Line("LegacyDisabled", PlannerText.Get("authoring.inspector.disabled"), PlannerTextRole.Small, 14f, null);
            // 7. Set apart: removal (unresolved sources offered it above).
            if (!unresolvedSource)
            {
                Divider();
                ActionButton("Remove", PlannerText.Get("workspace.remove"), RemoveCastingCommand);
            }
        }

        private void RemoveCastingCommand()
        {
            AuthoringEditResult result = _session.RemoveFocusedCasting();
            if (!result.Applied) Surface(result, "remove");
            else Feedback(PlannerText.Get("workspace.removed"));
        }

        // "Linzi » Hedwirg" (the native face has no arrow glyph), or the
        // group's centre for a group casting.
        private static string RelationLine(CastingGraphView view, CastingGraphInspector inspector)
        {
            CastingGraphCasting chip = inspector.Chip;
            CastingGraphCasterNode caster = chip == null ? null : view.CasterById(chip.CasterUnitId);
            string casterName = caster == null ? PlannerText.Get("workspace.unknownCaster") : caster.DisplayName;
            PlannedCasting casting = inspector.Casting;
            if (casting.TargetMode == CastingTargetMode.DirectTarget)
            {
                CastingGraphTargetNode target = view.TargetById(casting.DirectTargetUnitId);
                return casterName + " » " + (target == null ? inspector.TargetLabel : target.DisplayName);
            }
            return inspector.TargetLabel;
        }

        // The casting's source as its caster's row names it ("Wizard ·
        // Level 1"), or nothing when that row is not shown.
        private static string SourceCaption(CastingGraphView view, CastingGraphCasting chip)
        {
            CastingGraphCasterNode caster = chip == null ? null : view.CasterById(chip.CasterUnitId);
            CastingGraphSourceRow row = caster == null ? null : caster.Sources.FirstOrDefault(value =>
                string.Equals(value.ProviderKey, chip.SourceProviderKey, StringComparison.Ordinal));
            return row == null ? string.Empty : row.Label;
        }

        private void ModifierDetail(CastingGraphModifierOption modifier, string prefix)
        {
            var detail = new List<string>();
            if (modifier.Detail.Length != 0) detail.Add(modifier.Detail);
            if (modifier.CostText.Length != 0) detail.Add(PlannerText.Get("authoring.inspector.modifierCost", modifier.CostText));
            if (detail.Count != 0)
                Line(prefix + "Detail", string.Join(" · ", detail.ToArray()), PlannerTextRole.Small, 13f, null, 30f);
            // A saved choice that no longer applies stays visible as a
            // repair warning; untick it to repair the casting.
            if (modifier.UnavailableReason.Length != 0 && (modifier.Selected || prefix == "DraftModifier"))
                Line(prefix + "Unavailable", (modifier.Selected ? PlannerText.Get("authoring.inspector.modifierUnavailable", WorkspaceReasonText.DescribeNested(modifier.UnavailableReason))
                    : PlannerText.Get("authoring.inspector.modifierUnavailablePlain", WorkspaceReasonText.DescribeNested(modifier.UnavailableReason))),
                    PlannerTextRole.Small, 13f, BlockedInk, 30f);
        }

        private void RebuildImportNotices()
        {
            IReadOnlyList<string> pending = _session.PendingImportNotices;
            if (pending.Count == 0) return;
            Section(PlannerText.Get("authoring.inspector.constraints", pending.Count));
            foreach (string notice in pending) Line("ImportNotice", "· " + _session.DescribeImportNotice(notice), PlannerTextRole.Small, 13f, null);
            Line("ImportNoticeRule", PlannerText.Get("workspace.ackNeeded"), PlannerTextRole.Small, 13f,
                BlockedInk);
            ActionButton("AcknowledgeImportNotices", PlannerText.Get("workspace.ack"), () =>
            {
                AuthoringEditResult result = _session.AcknowledgeImportNotices();
                Surface(result, "acknowledge");
                if (result.Applied) Feedback(PlannerText.Get("import.notice.acknowledged"));
            });
        }

        // A short native section heading, with a light rule between sections.
        private void Section(string caption)
        {
            if (_sectionCount++ > 0) Divider();
            TextMeshProUGUI label = _kit.Text(_inspectorContent, "Section." + caption, caption,
                PlannerTextRole.Heading, 17f, TextAlignmentOptions.BottomLeft);
            label.enableWordWrapping = false;
            KingmakerUiFactory.AddLayout(label.rectTransform, 24f);
        }

        private void Divider()
        {
            RectTransform slot = KingmakerUiFactory.CreateRect("Rule", _inspectorContent);
            KingmakerUiFactory.AddLayout(slot, 10f);
            RectTransform line = KingmakerUiFactory.CreateRect("Line", slot);
            KingmakerUiFactory.SetAnchors(line, 0f, 0.5f, 1f, 0.5f, 6f, 6f, 0f, 0f);
            line.sizeDelta = new Vector2(line.sizeDelta.x, 3f);
            if (_kit.Paint(line, "blockscroll_bottom", new Color(1f, 1f, 1f, 0.8f)) == null)
            {
                Image plain = line.gameObject.AddComponent<Image>();
                plain.color = new Color(PlannerNativeKit.BodyInk.r, PlannerNativeKit.BodyInk.g,
                    PlannerNativeKit.BodyInk.b, 0.25f);
                plain.raycastTarget = false;
            }
        }

        private TextMeshProUGUI Line(string name, string text, PlannerTextRole role, float size, Color? colour,
            float indent = 0f)
        {
            TextMeshProUGUI line = _kit.Text(_inspectorContent, name, text, role, size, TextAlignmentOptions.TopLeft);
            if (colour.HasValue) line.color = colour.Value;
            line.enableWordWrapping = true;
            if (indent > 0f) line.margin = new Vector4(indent, 0f, 0f, 0f);
            // Wrapped text takes its own preferred height in the column.
            return line;
        }

        private Button ActionButton(string name, string caption, Action action, float width = 0f, bool looks = false)
        {
            // What only looks renews the picture by itself.
            Action press = looks ? action : () => Command(action);
            if (width <= 0f)
            {
                Button wide = _kit.Button(_inspectorContent, name, caption, press,
                    PlannerTextRole.Button, 15f);
                KingmakerUiFactory.AddLayout(RectOf(wide), 32f);
                return wide;
            }
            // A compact control keeps its own width at the column's left.
            RectTransform slot = Row(name + ".Slot", 32f);
            Button button = _kit.Button(slot, name, caption, press, PlannerTextRole.Button, 15f);
            RectTransform rect = RectOf(button);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, 0f);
            rect.anchoredPosition = Vector2.zero;
            return button;
        }

        private Button Checkbox(string name, string caption, bool on, Action toggle, bool enabled = true)
        {
            Button box = _kit.Checkbox(_inspectorContent, name, caption, on, () => Command(toggle), enabled, 15f);
            KingmakerUiFactory.AddLayout(RectOf(box), 28f);
            return box;
        }

        private RectTransform Row(string name, float height)
        {
            RectTransform row = KingmakerUiFactory.CreateRect(name, _inspectorContent);
            KingmakerUiFactory.AddLayout(row, height);
            return row;
        }

        private Button RowButton(RectTransform row, string name, string caption, Action action, float from, float to)
        {
            Button button = _kit.Button(row, name, caption, () => Command(action), PlannerTextRole.Button, 15f);
            KingmakerUiFactory.SetAnchors(RectOf(button), from, 0f, to, 1f, from > 0f ? 3f : 0f,
                to < 1f ? 3f : 0f, 0f, 0f);
            return button;
        }

        // ------------------------------------------------------------------
        // Commands (all go through the session; the view refreshes after)
        // ------------------------------------------------------------------

        private void Command(Action action, string refreshCause = "command", bool readsParty = true)
        {
            if (_disposed || ClearPlanOpen || _clearInput.BlocksBackground || NativeDescriptionBlocksWorkspace) return;
            long commandStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            _nextInteractionStartedAt = commandStarted;
            // A command's problem lasts until the next command; a one-time
            // load note ends with the first command too.
            _feedbackShown = false;
            _commandProblem = null;
            _loadNote = null;
            string unread = null;
            try
            {
                if (readsParty && !_shown.AllowsCommand(_currentUnitIds, out unread)) Feedback(unread, true);
                else action();
            }
            catch (Exception exception)
            {
                // A failed command is told, never swallowed into a stale view.
                Feedback(PlannerText.Get("workspace.notice.command", exception.Message), true);
                Debug.LogError("[KBP-WORKSPACE] command failed: " + exception);
            }
            _nextCommandAndPersistenceMilliseconds = ElapsedMilliseconds(commandStarted);
            _nextRefreshCause = refreshCause;
            RefreshView();
        }

        // WP3: one short footer sentence per graph gesture; a refusal keeps
        // the casting unchanged and says why.
        private void SurfaceClick(CastingGraphClickResult result)
        {
            if (result == null) return;
            switch (result.Outcome)
            {
                case CastingGraphClickOutcome.Added:
                    Feedback(PlannerText.Get("workspace.added"));
                    return;
                case CastingGraphClickOutcome.Focused:
                    Feedback(PlannerText.Get("workspace.existing"));
                    return;
                case CastingGraphClickOutcome.DisambiguationRequired:
                    Feedback(PlannerText.Get("workspace.multiple"),
                        true);
                    return;
                case CastingGraphClickOutcome.Removed:
                    Feedback(PlannerText.Get("workspace.removed"));
                    return;
                case CastingGraphClickOutcome.Retargeted:
                    Feedback(PlannerText.Get("workspace.moved"));
                    return;
                case CastingGraphClickOutcome.Recentred:
                    Feedback(PlannerText.Get("workspace.recentered"));
                    return;
                case CastingGraphClickOutcome.ProviderChanged:
                    Feedback(string.IsNullOrEmpty(result.Edit.Reason) ? PlannerText.Get("workspace.caster.changed") : PlannerText.Get("workspace.caster.changeReason", result.Edit.Reason));
                    return;
                case CastingGraphClickOutcome.DraftConfigured:
                    return;
                default:
                    Surface(result.Edit, "that click");
                    return;
            }
        }

        // A denied operation explains itself; an applied one with a note
        // shows the note.
        private void Surface(AuthoringEditResult result, string action)
        {
            if (result == null) return;
            string labelKey;
            switch (action)
            {
                case "share": labelKey = "workspace.action.share"; break;
                case "resolve review": labelKey = "workspace.action.resolve_review"; break;
                case "recast": labelKey = "workspace.action.recast"; break;
                case "mode": labelKey = "workspace.action.mode"; break;
                case "enhancement": labelKey = "workspace.action.enhancement"; break;
                case "move": labelKey = "workspace.action.move"; break;
                case "mark ready": labelKey = "workspace.action.mark_ready"; break;
                case "remove": labelKey = "workspace.action.remove"; break;
                case "acknowledge": labelKey = "workspace.action.acknowledge"; break;
                case "that click": labelKey = "workspace.action.that_click"; break;
                case "change recipient": labelKey = "workspace.action.change_recipient"; break;
                case "change caster/source": labelKey = "workspace.action.change_caster_source"; break;
                default: labelKey = "workspace.action.edit"; break;
            }
            if (!result.Applied)
                Feedback(PlannerText.Get("workspace.action.refused", PlannerText.Get(labelKey),
                    WorkspaceRefusalText.Describe(result.Reason)), true);
            else if (!string.IsNullOrEmpty(result.Reason))
                Feedback(PlannerText.Get("workspace.action.note", PlannerText.Get(labelKey), result.Reason));
        }

        // The exceptional recovery action for a refused save (offered only
        // then - v1.2 §4): re-read the stored plan after the player moved
        // the unreadable file aside or repaired the previous plan.
        private void ReloadCommand()
        {
            // A reload that can replace edits not yet on disk asks for a second press.
            if (_session.IsDirty && Time.unscaledTime > _reloadArmedUntil)
            {
                _reloadArmedUntil = Time.unscaledTime + 5f;
                Feedback(PlannerText.Get("workspace.reload.confirm"), true);
                return;
            }
            _reloadArmedUntil = 0f;
            DismissTooltip();
            CastingPlanLoadStatus status = _session.Reload();
            // Castings kept across the reload are deliberate edits made
            // while saving was blocked: now that it is not, they save like
            // any other edit.
            bool keptSaved = _session.LastReloadNote != "kept-unsaved" || _session.RetryFailedSave();
            Feedback(_session.LegacyImportBlocked && _session.StorageHold == PlanHold.None
                ? DescribeImport(_session)
                : PersistenceMessages.ForCastingLoad(status, _session.PrimaryPlanFileExists,
                    _session.LoadSourcePath, _session.LoadWarning, _session.StorageHold) ??
                  (_session.LastReloadNote == "kept-unsaved"
                      ? (keptSaved
                          ? PlannerText.Get("workspace.reload.kept")
                          : WorkspaceFooterText.SaveProblem(_session.FooterSaveState))
                      : _session.LastReloadNote == "imported-into-unsaved"
                          ? PlannerText.Get("workspace.reload.imported")
                          : _session.ImportReport != null ? DescribeImport(_session)
                          : status == CastingPlanLoadStatus.Absent
                              ? PlannerText.Get("workspace.reload.new")
                              : PlannerText.Get("workspace.reload.done")),
                _session.LegacyImportBlocked || !keptSaved);
        }

        // Toggles only the execution mode; its caption (the CURRENT mode)
        // and an open tooltip update at once; the setting autosaves.
        private void ToggleModeCommand()
        {
            _session.SetExecutionMode(_session.ExecutionMode == "instant" ? "animated" : "instant");
            if (!ReferenceEquals(_modeButton, null)) SetCaptionOf(_modeButton, ModeCaption());
            _lastCommandMessage = WorkspaceFooterText.ModeChanged(_session.ExecutionMode);
            RenderTooltip();
        }

        // The same persisted availability policy the HUD, workspace Run,
        // keyboard and controller routes read (no new setting, no
        // migration): exactly one toggle per activation. The caption states
        // the CURRENT policy; the tooltip names what a click switches to.
        private void ToggleAvailabilityPolicyCommand()
        {
            string next = _session.AvailabilityPolicy == ExecutionProfile.RequireFullPlan
                ? ExecutionProfile.CastAvailable : ExecutionProfile.RequireFullPlan;
            _session.SetAvailabilityPolicy(next);
            if (!ReferenceEquals(_policyButton, null)) SetCaptionOf(_policyButton, PolicyCaption());
            _lastCommandMessage = WorkspaceFooterTooltips.PolicyCaption(next);
            RenderTooltip();
        }

        private void ToggleRecipientEditCommand()
        {
            if (_session.GraphEditIntent == CastingGraphEditIntent.ChangeRecipient)
            {
                _session.CancelGraphEditIntent();
                Feedback(PlannerText.Get("workspace.recipientCancelled"));
                return;
            }
            Surface(_session.BeginChangeRecipient(), "change recipient");
        }

        private void ToggleProviderEditCommand()
        {
            if (_session.GraphEditIntent == CastingGraphEditIntent.ChangeProvider)
            {
                _session.CancelGraphEditIntent();
                Feedback(PlannerText.Get("workspace.casterCancelled"));
                return;
            }
            Surface(_session.BeginChangeProvider(), "change caster/source");
        }

        private void UndoCommand()
        {
            if (!_session.Undo()) Feedback(PlannerText.Get("undo.nothing"));
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void SetCaptionOf(Button button, string caption)
        {
            PlannerNativeKit.SetCaption(button, caption);
        }

        private string ModeCaption()
        {
            return WorkspaceFooterTooltips.ModeCaption(_session.ExecutionMode);
        }

        private string PolicyCaption()
        {
            return WorkspaceFooterTooltips.PolicyCaption(_session.AvailabilityPolicy);
        }

        // What Run does now, or exactly why it cannot: the Run tooltip's
        // status (formerly the footer's idle line).
        private string FooterStatus(CastingGraphView view, out bool problem)
        {
            problem = false;
            CastingApplyDecision gate = view.SelectedRoutineGate;
            int notReady = gate == null ? 0 : gate.BlockingCastings.Count;
            int executable = gate == null ? 0 : gate.ExecutableCastingIds.Count;
            string otherBlock = gate == null || gate.Allowed || gate.BlockingReasons.Count == 0 ? null
                : WorkspaceReasonText.Describe(gate.BlockingReasons[0]);
            bool allowed = gate != null && gate.Allowed;
            problem = !allowed && view.RoutineCastingCount != 0;
            return WorkspaceFooterText.RunStatus(_session.DispatchDisposition, view.SelectedRoutineName,
                view.RoutineCastingCount, allowed, executable, notReady, otherBlock,
                view.OnePassShortCount,
                _session.ApplyMode == CastingApplyMode.ReadyCastsOnly,
                gate == null ? 0 : gate.Omissions.Count, view.RoutineHiddenCount);
        }

        private void RunApply()
        {
            if (_controllerAuthoring)
            {
                if (_controllerRunRequest != null) _controllerRunRequest(_session.SelectedRoutineId);
                else Feedback(PlannerText.Get("workspace.handoffUnavailable"), true);
                return;
            }
            CastingApplyMode mode = _session.ApplyMode;
            string name = _session.RoutineDisplayName(_session.SelectedRoutineId);
            CastingWorkspaceInputs inputs;
            try { inputs = _shown.ReadAfresh(); }
            catch (Exception exception)
            {
                // Without fresh discovery nothing is submitted.
                string refreshRefusal = PlannerText.Get("workspace.notice.refresh", name, exception.Message);
                _session.ReportRunRefusal(refreshRefusal);
                Feedback(refreshRefusal, true);
                return;
            }
            WorkspaceApplyResult result = _session.Apply(mode, _session.SelectedRoutineId, inputs);
            if (result.Allowed && result.Dispatch != null && result.Dispatch.Submitted)
            {
                // The run proceeds in the world; the result is reported at its end.
                _close();
                return;
            }
            string refusal = CastingRunPresentation.DescribeRefusal(name, result, _session);
            if (result.SpellbookReconciliation != null && result.SpellbookReconciliation.Applied)
                refusal = result.SpellbookReconciliation.Notice + " " + refusal;
            _session.RecordAttempt(refusal);
            Debug.Log("[KBP-CF-RUN] refused;reason=" + result.ReviewReason);
            if (result.Dispatch != null && !result.Dispatch.Submitted && result.Projection != null &&
                result.Projection.Converted)
                refusal += PlannerText.Get(result.Projection.Plan.Steps.Count == 1 ? "workspace.inspect.wouldCast.one" : "workspace.inspect.wouldCast.many", result.Projection.Plan.Steps.Count);
            Feedback(refusal, true);
        }

        private void RebuildFooter(CastingGraphView view)
        {
            _showedProblems = _session.ProblemNavigation.Active;
            if (_resources != null && _resources.gameObject.activeSelf)
                RebuildResources();
            if (_undoButton != null) PlannerNativeKit.SetEnabled(_undoButton, _session.CanUndo);
            if (_clearPlanButton != null) PlannerNativeKit.SetEnabled(_clearPlanButton, _session.CanClearPlan);
            // Run runs the SELECTED routine, so it says which one.
            if (_runButton != null)
                PlannerNativeKit.SetCaption(_runButton, WorkspaceFooterText.RunCaption(
                    _session.RoutineDisplayName(_session.SelectedRoutineId)));
            // Captions state the CURRENT policy and mode (also after a reload
            // or a change made elsewhere); open tooltips follow.
            if (_policyButton != null) PlannerNativeKit.SetCaption(_policyButton, PolicyCaption());
            if (_modeButton != null) PlannerNativeKit.SetCaption(_modeButton, ModeCaption());
            ShowSaveState();
            RetainTooltip();
        }

        private static string DescribeImport(CastingWorkspaceSession session)
        {
            if (!string.IsNullOrEmpty(session.AvailabilityMigrationNotice))
                return session.AvailabilityMigrationNotice;
            if (session.LegacyImportBlocked)
                return PlannerText.Get("workspace.notice.importFailed", session.LegacyImportBlockReason);
            CastingImportReport report = session.ImportReport;
            if (report == null) return null;
            return PlannerText.Get(report.ResultingCastingCount == 1 ? "workspace.import.summary.one" : "workspace.import.summary.many",
                report.ResultingCastingCount, report.ReadyCount, report.DraftCount,
                report.UnresolvedCasterCount == 0 ? string.Empty : PlannerText.Get("workspace.import.caster", report.UnresolvedCasterCount),
                report.GroupReviewCount == 0 ? string.Empty : PlannerText.Get("workspace.import.group", report.GroupReviewCount),
                report.Warnings.Count == 0 ? string.Empty : PlannerText.Get("workspace.import.warnings", report.Warnings.Count));
        }
    }
}
