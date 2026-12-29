using System;
using System.Collections;
using System.Linq;
using System.Collections.Generic;
using Kingmaker;
using Kingmaker.GameModes;
using Kingmaker.UI;
using Kingmaker.UI.Common;
using Kingmaker.UI.Selection;
using Kingmaker.PubSubSystem;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Domain.Providers;
using KingmakerBuffPlanner.Execution;
using KingmakerBuffPlanner.GameAdapters;
using KingmakerBuffPlanner.Infrastructure;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.Planning;
using KingmakerBuffPlanner.RuntimeTesting;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KingmakerBuffPlanner.UI
{
    internal sealed class BuffPlannerUiRoot : MonoBehaviour, IPlannerRoutineRunner,
        ISceneHandler, IAreaLoadingStagesHandler, IAreaActivationHandler, IFullScreenUIHandler
    {
        private const string ObjectName = "KingmakerBuffPlanner.UiRoot";
        private static BuffPlannerUiRoot _instance;
        // Live EventBus subscriptions held by planner roots (reload evidence:
        // exactly one across area and save loads).
        private static int _activeEventSubscriptions;
        private PlannerUiSession _session;
        private ModLog _log;
        private string _modPath;
        private bool _enabled = true;
        private bool _quickStartPending;
        private BuffPlannerUiLifecycleDiagnostics _diagnostics;
        private BuffPlannerHudButtonController _hud;
        private BuffPlannerScreenController _screen;
        private BuffPlannerInputLease _workspaceInputLease;
        // Review F1: every controlled session transition (campaign switch,
        // teardown) goes through this owner, which hands a failed-flush
        // intent to the process-wide recovery store before relinquishing
        // it — a replacement root or a return to the campaign adopts it
        // through the normal factory.
        private CastingSessionOwner _castingSessions;
        private CastingWorkspaceSession CastingSession
        {
            get { return _castingSessions == null ? null : _castingSessions.Current; }
        }
        private CastingWorkspaceScreenView _castingWorkspace;
        private ControllerRoutineMenu _controllerRoutines;
        private Component _controllerHost;
        private TMPro.TMP_Text _controllerDonor;
        private ControllerEditorInputBoundary _controllerEditor;
        private object _controllerArea;
        private object _controllerUi;
        private string _controllerCampaign;
        private bool _controllerAreaUnloading;
        private bool _editorReturnRequested;
        private string _controllerConfirmRoutine;
        private ControllerTransitionInputGuard _controllerTransition;
        private readonly ControllerActivationLatch _authoringExitLatch = new ControllerActivationLatch();
        private ControllerSurfaceHandoff _controllerBookHandoff;
        private ControllerSurfaceHandoff _controllerQuickReturn;
        // Successful workspace opens (runtime evidence: one per handoff).
        private int _castingWorkspaceOpens;
        // 0.4.2: one native paper-opening sound per successful open.
        private WorkspaceOpenSoundCue _workspaceOpenSoundCue;
        private WorkspaceOpenSoundCue _workspaceOpenSound
        {
            get
            {
                return _workspaceOpenSoundCue ??
                    (_workspaceOpenSoundCue = new WorkspaceOpenSoundCue(PlayNativeSetupOpenSound));
            }
        }
        private BuffPlannerSpellbookEntryController _spellbookEntry;
        private BuffPlannerQuickExecuteController _quick;
        private int _runtimeOpenCycles;
        private int _runtimeReconstructionCount;
        private int _runtimeObservedFrames;
        private UiInputIsolationProbeResult _runtimeInputProbe;
        private UiInputIsolationProbe _runtimePhysicalProbe;
        private UiInputIsolationProbeResult _runtimePhysicalInput;
        private readonly Dictionary<string, QuickExecutionResult> _runtimeQuickResults =
            new Dictionary<string, QuickExecutionResult>(StringComparer.Ordinal);
        private QuickExecutionResult _runtimeFirstLongResult;
        private QuickExecutionResult _lastQuickResult;
        private bool _runtimeBaselineCaptured;
        private bool _runtimePausedBefore;
        private bool _runtimeSelectionDisabledBefore;
        private GameModeType _runtimeModeBefore;
        private bool _runtimeReconstructionPending;
        private IDisposable _eventSubscription;
        private bool _disposed;
        private readonly HudInstallInvalidationGate _hudInstallGate =
            new HudInstallInvalidationGate();
        private int _tickCount;
        private int _lifecycleSignalCount;
        private readonly Dictionary<string, int> _lifecycleSignalsByName =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private int _lastLoggedHudIdentity = int.MinValue;
        private bool _lastLoggedHudActive;
        private int _hudInstallExceptionCount;
        private int _hudTickExceptionCount;
        // Casting-first production execution: one host owns at most one run;
        // Tick pumps it; disable/unload/teardown shut it down.
        private CastingExecutionHost _castingHost;
        private PlannerModeStore _plannerModeStore;
        private PlannerMode _plannerMode = PlannerMode.Classic;
        private string _plannerModeWarning = string.Empty;
        private Action<QuickExecutionResult> _pendingCastingCompletion;
        // The last casting-first outcome per routine (refusal or run
        // result), shown on demand in that routine HUD tooltip.
        private readonly Dictionary<string, string> _lastCastingPress =
            new Dictionary<string, string>(StringComparer.Ordinal);
        // World-running time (milliseconds) for the casting host deadline: it
        // advances only while casting can execute.
        private readonly CastingWorldClock _castingWorldClock = new CastingWorldClock();
        private bool _castingRunHeld;

        // Whether a cast can execute in the world now: the Default game mode
        // and not paused. A rule submitted while the world is held (paused,
        // a dialog, or a full-screen window such as the planner itself) is
        // queued but does not execute, so its confirmation window would
        // expire with the effect still absent (probe
        // casting-probe-cast-20260923-p1-01 cast inside the open planner).
        internal static bool WorldRunsForCasting
        {
            get
            {
                return Game.Instance != null && !Game.Instance.IsPaused &&
                    Game.Instance.CurrentMode == GameModeType.Default;
            }
        }

        internal static string WorldStateForRuntime
        {
            get
            {
                return Game.Instance == null ? "game=absent"
                    : "mode=" + Game.Instance.CurrentMode + ";paused=" + Game.Instance.IsPaused;
            }
        }

        public int Priority { get { return 400; } }

        internal static void Ensure(string modPath, ModLog log)
        {
            if (_instance != null) return;
            var gameObject = new GameObject(ObjectName);
            DontDestroyOnLoad(gameObject);
            _instance = gameObject.AddComponent<BuffPlannerUiRoot>();
            _instance.Initialize(modPath, log);
            log.Info("[KBP-BOOT] controller constructed;instance=" +
                gameObject.GetInstanceID() + ";retained=static;dontDestroyOnLoad=true.");
        }

        internal static void SetEnabled(bool enabled)
        {
            ControllerRoutineIntegration.SetEnabled(enabled);
            if (_instance == null) return;
            _instance._enabled = enabled;
            if (enabled)
            {
                if (_instance._castingHost != null) _instance._castingHost.Resume();
                _instance.RequestHudInstall("mod-enabled", true);
            }
            else
            {
                // A running routine ends through its owned terminal (the
                // executor restores any temporary native state) before the
                // player UI is released: the casting-first host's run and a
                // Classic run alike.
                if (_instance._castingHost != null)
                    _instance._castingHost.Shutdown("mod-disabled");
                _instance.EndClassicRun("mod-disabled");
                _instance.SuspendHudInstall("mod-disabled");
                _instance.ReleasePlayerUi();
            }
        }

        // ------------------------------------------------------------------
        // Planner mode (the deliberate, player-facing activation path)
        // ------------------------------------------------------------------

        internal static bool IsCastingFirstSelected
        {
            get { return _instance != null && _instance._plannerMode == PlannerMode.CastingFirst; }
        }

        internal static bool ControllerAuthoringAvailable
        {
            get { return _instance != null && _instance._enabled && !_instance._controllerAreaUnloading && _instance._castingHost != null &&
                !_instance._castingHost.IsRunning && _instance._castingWorkspace == null &&
                _instance._controllerRoutines == null && _instance._controllerBookHandoff == null; }
        }

        internal static bool HasInstance { get { return _instance != null; } }

        // The stored mode, or null before the root is constructed (the
        // settings page can draw before the first update).
        internal static PlannerMode? SelectedPlannerMode
        {
            get { return _instance == null ? (PlannerMode?)null : _instance._plannerMode; }
        }

        // Qualification seams: fresh discovery exactly as Apply uses it, and
        // the production executor for given execution settings.
        internal static CastingWorkspaceInputs CastingWorkspaceFreshInputsForRuntime()
        {
            return _instance == null ? null : _instance.BuildFreshCastingWorkspaceInputs();
        }

        internal static ICastExecutor CreateCastingExecutorForRuntime(ExecutionProfile settings)
        {
            if (_instance == null) throw new InvalidOperationException("UI root is absent.");
            return _instance.CreateCastingExecutor(settings ?? ExecutionProfile.Default());
        }

        // The planner's own execution host, which this root pumps once per
        // frame while the world runs (runtime qualification submits its
        // approved runs to it through the qualification boundary).
        internal static CastingExecutionHost CastingHostForRuntime
        {
            get
            {
                if (_instance == null || _instance._castingHost == null)
                    throw new InvalidOperationException("UI root casting host is absent.");
                return _instance._castingHost;
            }
        }

        // A routine press exactly as the HUD button delivers it (the single
        // routine entry); while a run is active this is the player's stop.
        internal static bool PressRoutineForRuntime(string routineId)
        {
            return _instance != null && _instance.ExecuteRoutineRequest(routineId);
        }

        // Runtime evidence: how many production casting runs started in
        // this session, and the current dispatch disposition.
        internal static int CastingRunsStartedForRuntime
        {
            get { return _instance == null || _instance._castingHost == null
                ? 0 : _instance._castingHost.StartedRuns; }
        }

        // Whether the native Escape menu (Save/Load/Options) is showing.
        // It is a fullscreen veil that absorbs HUD clicks, and a stale
        // dismissal escape can leave it open behind the workspace; the
        // physical scenario probes it before the cold moon click. UIWindow
        // keeps its GameObject active while hidden, so the logical show
        // state is the only honest signal (beta-a4f78d6fr7: an
        // activeInHierarchy probe false-positived on the hidden window and
        // the recovery escapes oscillated the menu).
        internal static bool NativeEscMenuOpenForRuntime
        {
            get
            {
                foreach (Kingmaker.UI.ServiceWindow.EscMenuWindow window in
                    Resources.FindObjectsOfTypeAll<Kingmaker.UI.ServiceWindow.EscMenuWindow>())
                    if (window != null && window.IsShow)
                        return true;
                return false;
            }
        }

        // Reload evidence (mission section 8): live EventBus subscriptions,
        // lifecycle signals by name, whether the HUD is installed, and how
        // many HUD roots exist in the loaded scenes.
        internal static int ActiveEventSubscriptionsForRuntime
        {
            get { return _activeEventSubscriptions; }
        }

        internal static int LifecycleSignalsForRuntime(string name)
        {
            int seen;
            return _instance != null && _instance._lifecycleSignalsByName.TryGetValue(name, out seen) ? seen : 0;
        }

        internal static bool IsHudInstalledForRuntime
        {
            get { return _instance != null && _instance._hud != null && _instance._hud.IsInstalled; }
        }

        // Every HUD root in the loaded scenes, inactive ones included (review
        // of 1332ed8..542cd66, P2-1): FindObjectsOfType sees active objects
        // only; FindObjectsOfTypeAll also returns assets, so scene objects
        // are kept.
        internal static int HudRootCountForRuntime
        {
            get
            {
                return Resources.FindObjectsOfTypeAll<RectTransform>().Count(rect =>
                    rect != null && rect.gameObject.scene.IsValid() &&
                    string.Equals(rect.name, BuffPlannerHudButtonController.RootName, StringComparison.Ordinal));
            }
        }

        internal static string CastingDispatchDispositionForRuntime
        {
            get { return _instance == null || _instance.CastingSession == null
                ? "no-session" : _instance.CastingSession.DispatchDisposition; }
        }

        internal static bool IsCastingRunActive
        {
            get { return _instance != null && _instance._castingHost != null &&
                _instance._castingHost.IsRunning; }
        }

        // Returns null on success, otherwise why the mode was not changed.
        internal static string TrySetPlannerMode(PlannerMode mode)
        {
            if (_instance == null) return PlannerText.Get("run.root.notloaded");
            return _instance.SetPlannerMode(mode);
        }

        private string SetPlannerMode(PlannerMode mode)
        {
            if (mode == _plannerMode) return null;
            if (NativeCastingSessionPolicy.Locked)
                return PlannerText.Get("run.root.testmode");
            if ((_castingHost != null && _castingHost.IsRunning) ||
                (_session != null && _session.IsExecuting) || _quickStartPending)
                return PlannerText.Get("run.root.busy");
            // Neither planner may stay open across the switch.
            CloseCastingWorkspace();
            if (_screen != null) _screen.Close();
            try { _plannerModeStore.Save(mode); }
            catch (Exception exception)
            {
                _log.Error("[KBP-MODE] planner mode could not be saved.", exception);
                return PlannerText.Get("run.root.save.mode", exception.Message);
            }
            _plannerMode = mode;
            if (_screen != null) _screen.DiscardUnshownResult();
            _log.Info("[KBP-MODE] planner mode set;mode=" + mode + ";store=" +
                _plannerModeStore.FilePath + ".");
            return null;
        }

        // The deliberate in-planner route between the planners (addendum 7):
        // the mode is saved exactly like the UMM setting, the open planner
        // closes and the chosen one opens. A refusal (a routine running, an
        // automated session) changes nothing and is shown in the planner.
        private void SwitchPlannerFromScreen(PlannerMode mode)
        {
            string refusal = SetPlannerMode(mode);
            if (refusal != null)
            {
                _log.Info("[KBP-MODE] planner switch refused;mode=" + mode + ";reason=" + refusal + ".");
                if (_screen != null && _screen.View != null) _screen.View.ShowNotice(refusal);
                if (_castingWorkspace != null) _castingWorkspace.ShowNotice(refusal);
                return;
            }
            if (!OpenSetup()) LogUiUnavailable("planner-switch:" + mode);
        }

        // Casting-first routes are active for the chosen mode, or for a
        // runtime-test session that selected the workspace.
        private bool CastingFirstActive
        {
            get { return CastingWorkspaceDevSelection.Enabled ||
                _plannerMode == PlannerMode.CastingFirst; }
        }

        internal static void DestroyOwned()
        {
            if (_instance == null) return;
            _instance.ReleaseAll();
            Destroy(_instance.gameObject);
            _instance = null;
        }

        internal static void HandlePlannerHotkey()
        {
            if (_instance == null)
            {
                return;
            }
            _instance.RequestHudInstall("planner-hotkey", false);
            // The hotkey TOGGLES the casting workspace: closing must not
            // fall through to OpenSetup, which would destroy and silently
            // reconstruct the candidate session (review R2).
            if (_instance._castingWorkspace != null)
            {
                if (_instance._castingWorkspace.ClearPlanBlocksBackground) return;
                _instance.CloseCastingWorkspace();
                _instance._log.Info("[KBP-BOOT] casting workspace close requested;source=PlannerHotkey.");
                return;
            }
            if (_instance._screen.LifecycleState != PlannerScreenLifecycleState.Closed)
            {
                _instance._screen.Close();
                _instance._log.Info("[KBP-BOOT] full-screen close requested;source=PlannerHotkey.");
                return;
            }
            // Native UI finish (UI-02): from an open native window the
            // hotkey switches windows - the native one closes through its
            // own close control, then the planner opens.
            if (_instance.TryBeginWindowHandoff()) return;
            if (!_instance.OpenSetup())
                _instance.LogUiUnavailable(_instance._screen.LastFailure);
        }

        // The planner hotkey pressed while a native service window shows:
        // the same bounded handoff the spellbook entry uses (native close
        // first, wait for its full-screen release, then open).
        private readonly SpellbookHandoffStateMachine _windowHandoff = new SpellbookHandoffStateMachine();
        private bool _windowHandoffActive;

        private static bool NativeServiceWindowShown()
        {
            Kingmaker.UI.ServiceWindow.ServiceWindowController controller =
                Game.Instance == null || Game.Instance.UI == null ? null : Game.Instance.UI.ServiceWindow;
            return controller != null && controller.WindowTabs != null && controller.WindowTabs.IsShow;
        }

        private bool TryBeginWindowHandoff()
        {
            if (_windowHandoffActive || !NativeServiceWindowShown()) return _windowHandoffActive;
            StaticCanvas canvas = StaticCanvas.Instance;
            Transform close = canvas == null || canvas.ServiceWindow == null ? null
                : canvas.ServiceWindow.transform.Find(SpellbookWindowLocator.NativeClosePath);
            UnityEngine.UI.Button button = close == null ? null : close.GetComponent<UnityEngine.UI.Button>();
            if (button == null || !button.IsInteractable())
            {
                _log.Info("[KBP-WINDOW] hotkey switch refused;reason=native-close-affordance-missing.");
                return false;
            }
            _windowHandoff.Begin();
            _windowHandoffActive = true;
            _log.Info("[KBP-WINDOW] hotkey switch begin;native=service-window.");
            button.onClick.Invoke();
            return true;
        }

        private void TickWindowHandoff()
        {
            if (!_windowHandoffActive) return;
            bool nativeActive = NativeServiceWindowShown() || (Game.Instance != null &&
                Game.Instance.IsModeActive(GameModeType.FullScreenUi));
            if (_windowHandoff.ObserveRelease(nativeActive))
            {
                bool accepted = false;
                try { accepted = OpenSetup(); }
                catch (Exception exception) { _log.Error("[KBP-WINDOW] hotkey switch open failed.", exception); }
                _windowHandoff.ObserveOpenResult(accepted);
            }
            else if (_windowHandoff.ObservePresentation(_castingWorkspace != null))
            {
                _windowHandoffActive = false;
                _log.Info("[KBP-WINDOW] hotkey switch completed;planner=open.");
            }
            if (_windowHandoff.State == SpellbookHandoffState.Failed)
            {
                _windowHandoffActive = false;
                _log.Info("[KBP-WINDOW] hotkey switch failed;reason=" + _windowHandoff.Failure + ".");
            }
        }

        internal static void TickOwned(float deltaTime)
        {
            _ownedTicks++;
            if (_instance != null) _instance.Tick(deltaTime);
        }

        // How often the mod's update has ticked the planner root (the
        // qualification's held disable must see no tick).
        private static long _ownedTicks;
        internal static long OwnedTicksForRuntime { get { return _ownedTicks; } }

        internal static bool IsHudInstalled
        {
            get { return _instance != null && _instance._hud != null && _instance._hud.IsInstalled; }
        }

        internal static string HudFailure
        {
            get { return _instance == null || _instance._hud == null
                ? string.Empty : _instance._hud.LastFailure; }
        }

        internal static bool IsScreenOpen
        {
            get { return _instance != null && _instance._screen != null && _instance._screen.IsOpen; }
        }

        // WP2B guarded spellbook scenario: the owned spellbook entry and the
        // number of successful workspace opens (read-only evidence).
        internal static BuffPlannerSpellbookEntryController SpellbookEntryForRuntime
        {
            get { return _instance == null ? null : _instance._spellbookEntry; }
        }

        internal static int CastingWorkspaceOpensForRuntime
        {
            get { return _instance == null ? 0 : _instance._castingWorkspaceOpens; }
        }

        // Native opening sounds the workspace posted (runtime evidence: one
        // per successful closed->open transition).
        internal static int CastingWorkspaceOpenSoundsForRuntime
        {
            get
            {
                return _instance == null || _instance._workspaceOpenSoundCue == null
                    ? 0 : _instance._workspaceOpenSoundCue.PlayedCount;
            }
        }

        private void EmitWorkspaceOpenSound()
        {
            bool played = _workspaceOpenSound.CompleteOpen(_castingWorkspace != null);
            _log.Info(played
                ? "[KBP-WORKSPACE-SOUND] event=CharacterScreenOpen(Wwise JournalOpen);" +
                    "transition=closed-to-open;opens=" + _castingWorkspaceOpens +
                    ";played=" + _workspaceOpenSound.PlayedCount + "."
                : "[KBP-WORKSPACE-SOUND] unavailable;transition=closed-to-open;failure=" +
                    (_workspaceOpenSound.LastFailure ?? "ui-sound-manager-missing") + ".");
        }

        // The casting-first workspace view is open. Distinct from
        // IsScreenOpen, which reflects only the legacy catalog screen;
        // qualification must never accept the legacy screen as workspace
        // evidence.
        internal static bool IsCastingWorkspaceOpen
        {
            get { return _instance != null && _instance._castingWorkspace != null; }
        }

        // The open casting-first view, for the physical-input scenario's
        // read-only evidence (screen points, search, tiles, scroll); null
        // when closed.
        internal static CastingWorkspaceScreenView CastingWorkspaceViewForRuntime
        {
            get { return _instance == null ? null : _instance._castingWorkspace; }
        }

        // Read-only runtime postcondition for the manual terminal step
        // (review J2): the production close must release the input lease.
        internal static bool IsCastingWorkspaceInputLeaseHeldForRuntime
        {
            get { return _instance != null && _instance._workspaceInputLease != null; }
        }

        // Runtime-only close seam for diagnostic bisection: closing the
        // workspace without routing through HandlePlannerHotkey (whose
        // toggle would immediately reopen it through OpenSetup).
        internal static void CloseCastingWorkspaceForRuntime()
        {
            if (_instance != null) _instance.CloseCastingWorkspace();
        }

        // Native UI finish (UI-02): the planner is one of the game's windows.
        // A native full-screen window shown while it is open (a hotkey, a
        // HUD button, the spellbook's own tabs) takes over: the planner
        // closes at once - its session, plan and selection kept for the
        // next open - and hands the game's full-screen state to that window
        // instead of ending it underneath (StaticCanvas keeps one flag).
        public void HandleFullScreenUiChanged(bool state, Kingmaker.UI.FullScreenUITypes.FullScreenUIType type)
        {
            if (state && !KingmakerPlannerInputBoundary.RaisingOwnNotification) CloseControllerRoutines();
            if (!PlannerWindowTransition.YieldsTo(_castingWorkspace != null,
                    KingmakerPlannerInputBoundary.RaisingOwnNotification, state)) return;
            try
            {
                YieldToNativeWindow(type.ToString());
            }
            catch (Exception exception)
            {
                _log.Error("[KBP-WINDOW] yielding to the native window failed.", exception);
            }
        }

        private void YieldToNativeWindow(string window)
        {
            if (_workspaceInputLease != null)
            {
                _workspaceInputLease.ReleaseToNativeWindow();
                _workspaceInputLease = null;
            }
            CloseCastingWorkspace();
            _castingWorkspaceYields++;
            _log.Info("[KBP-WINDOW] planner closed for a native window;window=" + window +
                ";fullScreen=kept-by-native.");
        }

        private int _castingWorkspaceYields;

        internal static int CastingWorkspaceYieldsForRuntime
        {
            get { return _instance == null ? 0 : _instance._castingWorkspaceYields; }
        }

        // Runtime-only seam (native UI finish): the planner's own Escape
        // handling, exactly as an Escape key press reaches it, without OS
        // input; true when a planner window took it.
        internal static bool HandleEscapeForRuntime()
        {
            return _instance != null && _instance.TakeEscape("runtime-escape");
        }

        // Runtime-only seam: the HUD controller (its owned cells and the
        // native panel they extend), for the no-input native UI evidence.
        internal static BuffPlannerHudButtonController HudForRuntime
        {
            get { return _instance == null ? null : _instance._hud; }
        }

        // Escape first leaves the workspace's innermost surface (its spell
        // description, then its focused casting); only then does it close
        // the workspace, before the legacy screen is consulted (never open
        // together). Either way the planner took this Escape: the game's own
        // Escape binding must not also open its menu.
        private bool TakeEscape(string source)
        {
            bool taken = false;
            if (_castingWorkspace != null)
            {
                PlannerHotkey.MarkEscapeTaken();
                taken = true;
                if (!_castingWorkspace.HandleEscape())
                {
                    RequestWorkspaceClose();
                    _log.Info("[KBP-BOOT] casting workspace close requested;source=" + source + ".");
                }
            }
            else if (_screen.LifecycleState != PlannerScreenLifecycleState.Closed)
            {
                PlannerHotkey.MarkEscapeTaken();
                taken = true;
                _screen.Close();
            }
            return taken;
        }

        // Runtime-only seams for the hover diagnostic: the Classic screen
        // opened directly (whatever the planner mode, never while the
        // workspace is open) so the rc6 reproduction and the corrected
        // behaviour are compared on one binary, and the open planner roots.
        internal static bool OpenClassicForRuntime()
        {
            if (_instance == null || _instance._castingWorkspace != null || _instance._screen == null) return false;
            if (_instance._screen.LifecycleState != PlannerScreenLifecycleState.Closed) return false;
            return _instance._screen.Open();
        }

        internal static GameObject ClassicRootForRuntime
        {
            get
            {
                return _instance == null || _instance._screen == null || _instance._screen.View == null
                    ? null : _instance._screen.View.RootObject;
            }
        }

        // Active planner roots in the scene (the workspace and the Classic
        // screen): exactly one while a planner is open.
        internal static int PlannerRootCountForRuntime()
        {
            int count = 0;
            foreach (RectTransform rect in UnityEngine.Object.FindObjectsOfType<RectTransform>())
            {
                if (rect == null || !rect.gameObject.activeInHierarchy) continue;
                if (string.Equals(rect.name, CastingWorkspaceScreenView.RootName, StringComparison.Ordinal) ||
                    string.Equals(rect.name, BuffPlannerScreenView.RootName, StringComparison.Ordinal))
                    count++;
            }
            return count;
        }

        // Runtime seams for the guarded interaction scenario: the LIVE
        // session owned by the open workspace view and fresh production
        // inputs. The scenario issues canonical session commands (labeled
        // direct session calls, never physical-input claims) and captures
        // the rendered view states between steps.
        internal static CastingWorkspaceSession CastingWorkspaceSessionForRuntime()
        {
            return _instance == null ? null : _instance.CastingSession;
        }

        internal static CastingWorkspaceInputs CastingWorkspaceInputsForRuntime()
        {
            return _instance == null ? null : _instance.BuildCastingWorkspaceInputs();
        }

        // Invokes the PRODUCTION onClick wiring of a named workspace button
        // (review F2 control path). Returns null when the button does not
        // exist; the caller records that honestly instead of silently
        // falling back.
        internal static string CastingWorkspaceInvokeControlForRuntime(
            string buttonName)
        {
            CastingWorkspaceScreenView view =
                _instance == null ? null : _instance._castingWorkspace;
            GameObject root = view == null ? null : view.RootObject;
            if (root == null) return "workspace-missing";
            UnityEngine.UI.Button[] buttons =
                root.GetComponentsInChildren<UnityEngine.UI.Button>(true);
            // A same-frame rebuild leaves the destroyed-pending OLD buttons
            // (SetActive(false) + deferred Destroy) attached until end of
            // frame; among same-named matches the LIVE one is the real
            // control. Callback coverage is still not reachability: if no
            // match is active (or interactable) the control is reported as
            // such (review G4).
            UnityEngine.UI.Button live = null;
            UnityEngine.UI.Button anyMatch = null;
            foreach (UnityEngine.UI.Button button in buttons)
            {
                if (button == null || !string.Equals(button.name, buttonName,
                        StringComparison.Ordinal)) continue;
                if (anyMatch == null) anyMatch = button;
                if (button.gameObject.activeInHierarchy)
                {
                    live = button;
                    break;
                }
            }
            if (live == null)
                return anyMatch == null
                    ? "control-missing:" + buttonName
                    : "control-inactive:" + buttonName;
            if (!live.interactable)
                return "control-not-interactable:" + buttonName;
            live.onClick.Invoke();
            return "invoked";
        }

        // Runtime presentation evidence for the workspace root: whether the
        // GameObject hierarchy is actually active, sized, and carrying
        // renderable text. A non-null view field alone proved insufficient
        // (run casting-ws-root-200200: object present, screen showed only
        // the game HUD).
        internal static string CastingWorkspacePresentationEvidence()
        {
            CastingWorkspaceScreenView view =
                _instance == null ? null : _instance._castingWorkspace;
            if (view == null) return "workspace=missing";
            string pageArt = view.PageArtEvidence;
            GameObject root = view.RootObject;
            if (root == null) return "workspace=root-null";
            RectTransform rect = (RectTransform)root.transform;
            var sb = new System.Text.StringBuilder();
            sb.Append("workspace=present;").Append(pageArt)
                .Append(";activeSelf=").Append(root.activeSelf)
                .Append(";activeInHierarchy=").Append(root.activeInHierarchy)
                .Append(";childCount=").Append(root.transform.childCount)
                .Append(";rect=").Append(rect.rect.width.ToString("F0"))
                .Append("x").Append(rect.rect.height.ToString("F0"))
                .Append(";parent=").Append(root.transform.parent == null
                    ? "null" : root.transform.parent.name);
            Canvas canvas = root.GetComponent<Canvas>();
            if (canvas != null)
                sb.Append(";canvasEnabled=").Append(canvas.enabled)
                    .Append(";sortingOrder=").Append(canvas.sortingOrder)
                    .Append(";overrideSorting=").Append(canvas.overrideSorting);
            CanvasGroup group = root.GetComponent<CanvasGroup>();
            if (group != null)
                sb.Append(";alpha=").Append(group.alpha.ToString("F2"))
                    .Append(";blocksRaycasts=").Append(group.blocksRaycasts)
                    .Append(";interactable=").Append(group.interactable);
            UnityEngine.UI.Text[] legacyTexts =
                root.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            TMPro.TMP_Text[] tmpTexts =
                root.GetComponentsInChildren<TMPro.TMP_Text>(true);
            int renderableTexts = 0;
            foreach (UnityEngine.UI.Text text in legacyTexts)
                if (text != null && text.gameObject.activeInHierarchy &&
                    text.font != null && text.enabled) renderableTexts++;
            foreach (TMPro.TMP_Text text in tmpTexts)
                if (text != null && text.gameObject.activeInHierarchy &&
                    text.font != null && text.enabled) renderableTexts++;
            sb.Append(";texts=").Append(legacyTexts.Length + tmpTexts.Length)
                .Append(";legacyTexts=").Append(legacyTexts.Length)
                .Append(";tmpTexts=").Append(tmpTexts.Length)
                .Append(";renderableTexts=").Append(renderableTexts)
                .Append(";rootLayer=").Append(root.layer);
            Canvas rootCanvas = canvas == null ? null : canvas.rootCanvas;
            sb.Append(";rootCanvas=").Append(rootCanvas == null
                    ? "null" : rootCanvas.name)
                .Append(";rootMode=").Append(rootCanvas == null
                    ? "null" : rootCanvas.renderMode.ToString())
                .Append(";rootOrder=").Append(rootCanvas == null
                    ? "null" : rootCanvas.sortingOrder.ToString());
            // Scale evidence (mission section 10, resolutions and scales):
            // the workspace is its own top-level canvas; the native UI
            // canvas and its scaler say how the game scales its own UI.
            // The scaler is read on the native ROOT canvas (a scaler lives on
            // the root, not necessarily on StaticCanvas itself); invariant
            // number formats.
            System.Globalization.CultureInfo invariant = System.Globalization.CultureInfo.InvariantCulture;
            Canvas nativeCanvas = StaticCanvas.Instance == null
                ? null : StaticCanvas.Instance.GetComponent<Canvas>();
            Canvas nativeRoot = nativeCanvas == null ? null : nativeCanvas.rootCanvas;
            UnityEngine.UI.CanvasScaler nativeScaler = nativeRoot == null
                ? null : nativeRoot.GetComponent<UnityEngine.UI.CanvasScaler>();
            sb.Append(";screen=").Append(Screen.width).Append("x").Append(Screen.height)
                .Append(";ownScale=").Append(canvas == null ? "null" : canvas.scaleFactor.ToString("F3", invariant))
                .Append(";nativeRoot=").Append(nativeRoot == null ? "null" : nativeRoot.name)
                .Append(";nativeScale=").Append(nativeRoot == null ? "null" : nativeRoot.scaleFactor.ToString("F3", invariant))
                .Append(";nativeScaler=").Append(nativeScaler == null ? "none"
                    : nativeScaler.uiScaleMode + "/" + nativeScaler.referenceResolution.x.ToString("F0", invariant) + "x" +
                        nativeScaler.referenceResolution.y.ToString("F0", invariant) + "/" + nativeScaler.screenMatchMode +
                        "/match" + nativeScaler.matchWidthOrHeight.ToString("F2", invariant) +
                        "/factor" + nativeScaler.scaleFactor.ToString("F2", invariant));
            // Per-node dump (bounded): which graphics exist, their rect
            // sizes, and their effective colors — the discriminator for
            // "blocker renders but frame/texts invisible".
            var nodes = new System.Text.StringBuilder();
            AppendNodeDump(root.transform, 0, 3, nodes);
            sb.Append(";nodes=").Append(nodes);
            return sb.ToString();
        }

        private static void AppendNodeDump(
            Transform node, int depth, int maxDepth, System.Text.StringBuilder sink)
        {
            if (node == null || depth > maxDepth || sink.Length > 1600) return;
            var rect = node as RectTransform;
            sink.Append('/').Append(node.name);
            if (node.gameObject.activeSelf) sink.Append("@on"); else sink.Append("@OFF");
            if (rect != null)
                sink.Append(rect.rect.width.ToString("F0")).Append("x")
                    .Append(rect.rect.height.ToString("F0"));
            UnityEngine.UI.Image image =
                node.GetComponent<UnityEngine.UI.Image>();
            if (image != null)
                sink.Append(":Img").Append(image.enabled ? "+" : "-")
                    .Append("a").Append(image.color.a.ToString("F2"));
            UnityEngine.UI.Text text = node.GetComponent<UnityEngine.UI.Text>();
            if (text != null)
                sink.Append(":Txt").Append(text.enabled ? "+" : "-")
                    .Append("a").Append(text.color.a.ToString("F2"))
                    .Append("l").Append(text.text.Length);
            TMPro.TMP_Text tmpText = node.GetComponent<TMPro.TMP_Text>();
            if (tmpText != null)
                sink.Append(":TMP").Append(tmpText.enabled ? "+" : "-")
                    .Append("a").Append(tmpText.color.a.ToString("F2"))
                    .Append("l").Append(tmpText.text.Length);
            for (int i = 0; i < node.childCount; i++)
                AppendNodeDump(node.GetChild(i), depth + 1, maxDepth, sink);
        }

        internal static bool IsRuntimeReconstructionPending
        {
            get { return _instance != null && _instance._runtimeReconstructionPending; }
        }

        internal static string GetSnapshot()
        {
            if (_instance == null) return "controller=absent;plannerHotkey=polling-owned-by-Main";
            BuffPlannerUiRoot root = _instance;
            string mode = Game.Instance == null ? "game-null" : Game.Instance.CurrentMode.ToString();
            return "controller=" + root.gameObject.GetInstanceID() +
                ";enabled=" + root._enabled +
                ";disposed=" + root._disposed +
                ";ticks=" + root._tickCount +
                ";eventBusSubscribed=" + (root._eventSubscription != null) +
                ";lifecycleSignals=" + root._lifecycleSignalCount +
                ";mode=" + mode +
                ";staticCanvas=" + (StaticCanvas.Instance != null) +
                ";eventSystem=" + (EventSystem.current == null ? "null" : EventSystem.current.name) +
                ";hudInstalled=" + (root._hud != null && root._hud.IsInstalled) +
                ";hudCandidate=" + (root._hud == null ? 0 : root._hud.RootInstanceId) +
                ";hudAttempts=" + (root._hud == null ? 0 : root._hud.InstallAttempts) +
                ";hudCandidateCreates=" + (root._hud == null ? 0 : root._hud.CandidateCreateCount) +
                ";hudState=" + root._hudInstallGate.State +
                ";hudInstallRequested=" + root._hudInstallGate.IsRequested +
                ";hudRetryScheduled=" + root._hudInstallGate.IsRetryScheduled +
                ";hudRetryFrames=" + root._hudInstallGate.RetryFramesRemaining +
                ";hudInstallInvalidations=" + root._hudInstallGate.RequestCount +
                ";hudInstallDispatches=" + root._hudInstallGate.AttemptCount +
                ";hudRetryRearms=" + root._hudInstallGate.RetryArmCount +
                ";hudRetryDispatches=" + root._hudInstallGate.RetryDispatchCount +
                ";hudHostIdentity=" + root._hudInstallGate.HostIdentity +
                ";hudHostActive=" + root._hudInstallGate.HostActive +
                ";hudAttemptResult=" + root._hudInstallGate.LastAttemptResult +
                ";hudCandidateResult=" + root._hudInstallGate.LastCandidateResult +
                ";hudTransition=" + root._hudInstallGate.LastTransition +
                ";hudAnchorIdentity=" + (root._hud == null ? 0 : root._hud.AnchorInstanceId) +
                ";hudNativeClusterIdentity=" + (root._hud == null ? 0 : root._hud.NativeClusterInstanceId) +
                ";hudRootActive=" + (root._hud != null && root._hud.RootActive) +
                ";hudAnchorActive=" + (root._hud != null && root._hud.AnchorActive) +
                ";hudNativeClusterActive=" + (root._hud != null && root._hud.NativeClusterActive) +
                ";hudHostingFailure=" + (root._hud == null ? "controller-null" : root._hud.HostingChainFailure) +
                ";hudValidationFailures=" + (root._hud == null ? 0 : root._hud.CandidateValidationFailures) +
                ";hudLastValidationFailure=" + (root._hud == null ? "controller-null" : root._hud.LastValidationFailure) +
                ";hudInstallExceptions=" + root._hudInstallExceptionCount +
                ";hudTickExceptions=" + root._hudTickExceptionCount +
                ";hudFailure=" + (root._hud == null ? "controller-null" : root._hud.LastFailure) +
                ";screenState=" + (root._screen == null ? "controller-null" : root._screen.LifecycleState.ToString()) +
                ";screenFailure=" + (root._screen == null ? "controller-null" : root._screen.LastFailure) +
                ";plannerHotkey=" + PlannerHotkey.Binding + ";armed-in-Main.OnUpdate" +
                ";plannerMode=" + root._plannerMode +
                (root._plannerModeWarning.Length == 0 ? string.Empty
                    : ";plannerModeWarning=" + root._plannerModeWarning) +
                ";castingFirstActive=" + root.CastingFirstActive +
                ";nativeCastingLocked=" + NativeCastingSessionPolicy.Locked +
                ";castingRun=" + (root._castingHost == null ? "host-missing"
                    : root._castingHost.IsRunning ? root._castingHost.ActiveRunId
                    : root._castingHost.Accepting ? "idle"
                    : "shutdown:" + root._castingHost.ShutdownReason);
        }

        internal static void BeginRuntimeSmoke()
        {
            if (_instance == null) throw new InvalidOperationException("UI root is absent.");
            CaptureRuntimeBaseline();
            _instance._runtimeOpenCycles++;
            if (StaticCanvas.Instance != null) _instance.OpenSetup();
        }

        internal static void CaptureRuntimeBaseline(bool refresh = false)
        {
            if (_instance == null) throw new InvalidOperationException("UI root is absent.");
            if (refresh || !_instance._runtimeBaselineCaptured)
            {
                _instance._runtimeBaselineCaptured = true;
                _instance._runtimePausedBefore = Game.Instance != null && Game.Instance.IsPaused;
                _instance._runtimeModeBefore = Game.Instance == null
                    ? default(GameModeType) : Game.Instance.CurrentMode;
                _instance._runtimeSelectionDisabledBefore = SelectionManager.Instance != null &&
                    SelectionManager.Instance.IsDisabled;
            }
        }

        internal static void ReconstructRuntimeSmoke()
        {
            if (_instance == null) throw new InvalidOperationException("UI root is absent.");
            int cycles = _instance._runtimeOpenCycles;
            int reconstructions = _instance._runtimeReconstructionCount;
            bool baselineCaptured = _instance._runtimeBaselineCaptured;
            bool pausedBefore = _instance._runtimePausedBefore;
            bool selectionDisabledBefore = _instance._runtimeSelectionDisabledBefore;
            GameModeType modeBefore = _instance._runtimeModeBefore;
            string modPath = _instance._modPath;
            ModLog log = _instance._log;
            DestroyOwned();
            Ensure(modPath, log);
            _instance._runtimeOpenCycles = cycles;
            _instance._runtimeReconstructionCount = reconstructions + 1;
            _instance._runtimeBaselineCaptured = baselineCaptured;
            _instance._runtimePausedBefore = pausedBefore;
            _instance._runtimeSelectionDisabledBefore = selectionDisabledBefore;
            _instance._runtimeModeBefore = modeBefore;
            _instance._runtimeReconstructionPending = true;
            _instance.RequestHudInstall("runtime-root-reconstruction", false);
        }

        internal static void CloseRuntimeSmoke()
        {
            if (_instance == null) throw new InvalidOperationException("UI root is absent.");
            _instance._screen.Close();
        }

        internal static void DispatchRuntimeHudLong()
        {
            if (_instance == null || _instance._hud == null ||
                !_instance._hud.DispatchRuntimeClick("long"))
                throw new InvalidOperationException("Runtime Long HUD click could not be dispatched.");
        }

        // Physical casting-first seams (v1.2 E12/E04-E06): the default
        // route flag and the live session's durable document signature
        // (browsing and inspecting must not mutate it); the started-run
        // count is CastingRunsStartedForRuntime above.
        internal static bool CastingFirstActiveForRuntime
        {
            get { return _instance != null && _instance.CastingFirstActive; }
        }

        internal static string CastingSessionDocumentSignatureForRuntime
        {
            get
            {
                CastingWorkspaceSession session = _instance == null
                    ? null : _instance.CastingSession;
                return session == null ? null : session.DocumentIntentSignature();
            }
        }

        internal static Vector2 HudButtonCenterForRuntime(string routineId)
        {
            if (_instance == null || _instance._hud == null)
                throw new InvalidOperationException("Runtime HUD is unavailable.");
            return _instance._hud.ButtonCenterForRuntime(routineId);
        }

        internal static Vector2 ScreenCenterForRuntime()
        {
            return new Vector2(Screen.width / 2f, Screen.height / 2f);
        }

        internal static Vector2 ModalBackgroundPointForRuntime()
        {
            return new Vector2(Screen.width / 2f, Screen.height - 4f);
        }

        internal static void BeginPhysicalInputProbe()
        {
            if (_instance == null) throw new InvalidOperationException("UI root is absent.");
            if (_instance._runtimePhysicalProbe != null) return;
            _instance._runtimePhysicalProbe = new UiInputIsolationProbe();
            _instance._hud.BeginRuntimePhysicalObservation();
        }

        internal static UiInputIsolationProbeResult PhysicalInputSnapshotForRuntime()
        {
            if (_instance == null) return null;
            if (_instance._runtimePhysicalProbe == null)
                return _instance._runtimePhysicalInput;
            _instance._runtimePhysicalInput = _instance._runtimePhysicalProbe.Snapshot();
            return _instance._runtimePhysicalInput;
        }

        internal static UiInputIsolationProbeResult EndPhysicalInputProbe()
        {
            if (_instance == null || _instance._runtimePhysicalProbe == null)
                return null;
            _instance._runtimePhysicalInput = _instance._runtimePhysicalProbe.Snapshot();
            _instance._runtimePhysicalProbe.Dispose();
            _instance._runtimePhysicalProbe = null;
            _instance._hud.EndRuntimePhysicalObservation();
            return _instance._runtimePhysicalInput;
        }

        internal static bool IsExecutingForRuntime
        {
            get { return _instance != null && _instance._session != null &&
                _instance._session.IsExecuting; }
        }

        internal static HudTooltipRuntimeDiagnostics TooltipDiagnosticsForRuntime()
        {
            return _instance == null || _instance._hud == null ? null :
                _instance._hud.GetTooltipDiagnostics();
        }

        internal static string PhysicalHoverSnapshotForRuntime(string routineId)
        {
            return _instance == null || _instance._hud == null ? "hud=missing" :
                _instance._hud.PhysicalHoverSnapshotForRuntime(routineId);
        }

        internal static QuickFlowDiagnostics QuickFlowForRuntime(string routineId)
        {
            return _instance == null ? null : _instance._diagnostics.GetFlow(routineId);
        }

        // rc4 review finding 2 (runtime evidence): the Classic route itself -
        // the Classic session's ExecuteRoutine, not the casting-first quick
        // run the HUD reaches in casting-first mode - pressed now, with what
        // it touched: whether it yielded, refreshed, previewed, replaced its
        // execution report, kept executing, or changed its profile file.
        internal static ClassicCombatProbe ClassicCombatProbeForRuntime(string routineId)
        {
            if (_instance == null || _instance._session == null ||
                Game.Instance == null || Game.Instance.Player == null)
                return null;
            PlannerUiSession session = _instance._session;
            string profilePath = session.ClassicProfilePath(Game.Instance.Player.GameId);
            Func<string> profileHash = () => System.IO.File.Exists(profilePath)
                ? Hashing.Sha256(profilePath) : "absent";
            string profileBefore = profileHash();
            int refreshes = session.RefreshCount;
            int previews = session.PreviewCount;
            ExecutionReport report = session.LastExecutionReport;
            QuickExecutionResult result = null;
            int yielded = 0;
            IEnumerator run = session.ExecuteRoutine(routineId, value => result = value, false);
            try
            {
                while (yielded < 1000 && run.MoveNext()) yielded++;
            }
            finally
            {
                IDisposable disposable = run as IDisposable;
                if (disposable != null) disposable.Dispose();
            }
            return new ClassicCombatProbe
            {
                Refusal = result == null ? "no-result" : result.Disposition + ":" + result.Message,
                Yielded = yielded,
                Refreshes = session.RefreshCount - refreshes,
                Previews = session.PreviewCount - previews,
                ReportChanged = !ReferenceEquals(report, session.LastExecutionReport),
                ExecutingAfter = session.IsExecuting,
                ProfileUnchanged = profileHash() == profileBefore
            };
        }

        internal static QuickExecutionResult QuickResultForRuntime(string routineId)
        {
            QuickExecutionResult result;
            return _instance != null && _instance._runtimeQuickResults.TryGetValue(
                routineId, out result) ? result : null;
        }

        internal static CatalogLayoutDiagnostics CatalogDiagnosticsForRuntime()
        {
            return _instance == null || _instance._screen == null ||
                _instance._screen.View == null ? null :
                _instance._screen.View.GetCatalogDiagnostics();
        }

        internal static bool SelectFirstRowForRuntime()
        {
            return _instance != null && _instance._screen != null &&
                _instance._screen.View != null &&
                _instance._screen.View.SelectFirstRowForRuntime();
        }

        internal static LiveRowRenderDiagnostics LiveRowRenderDiagnosticsForRuntime()
        {
            return _instance == null || _instance._screen == null ||
                _instance._screen.View == null ? null :
                _instance._screen.View.GetLiveRowRenderDiagnostics();
        }

        internal static bool PrepareVisualEvidenceForRuntime(string view)
        {
            return _instance != null && _instance._screen != null &&
                _instance._screen.View != null &&
                _instance._screen.View.PrepareVisualEvidenceForRuntime(view);
        }

        // Classic authoring through the classic screen's own controls: the
        // grid row of the ability and the details panel's target toggle for
        // the Long routine, then the casting mode. True when the routine now
        // wants that target in that mode.
        internal static bool ConfigureClassicCastForRuntime(string abilityGuid, string targetUnitId,
            string executionMode)
        {
            if (_instance == null || _instance._screen.View == null ||
                !_instance._screen.View.DispatchSourceRowForRuntime(abilityGuid)) return false;
            PlannerSetupModel model = _instance._session.Model;
            if (string.IsNullOrEmpty(targetUnitId)) return false;
            if (!model.IsTargetWanted("long", targetUnitId) &&
                !_instance._screen.View.DispatchTargetForRuntime(targetUnitId)) return false;
            // The casting mode through the Classic settings panel's own control.
            if (model.Profile.Execution.Mode != executionMode &&
                !_instance._screen.View.ToggleExecutionModeForRuntime()) return false;
            _instance._screen.View.RefreshCatalogForRuntime();
            return model.IsAssigned("long") && model.IsTargetWanted("long", targetUnitId) &&
                model.Profile.Execution.Mode == executionMode;
        }

        // The first party member the classic model can target.
        internal static string FirstClassicTargetForRuntime()
        {
            if (_instance == null || _instance._session == null || _instance._session.Model == null)
                return null;
            return _instance._session.Model.Snapshot.Units.Where(unit =>
                    unit.TargetValidation.Alive && unit.TargetValidation.Conscious &&
                    unit.TargetValidation.Friendly && unit.TargetValidation.Targetable)
                .Select(unit => unit.UnitId).FirstOrDefault();
        }

        // The classic routine's plan exactly as its execution will compute it.
        internal static CastPlan ClassicPlanForRuntime(string routineId)
        {
            if (_instance == null || _instance._session == null) return null;
            RoutinePlanResult preview = _instance._session.PreviewRoutine(routineId);
            return preview == null ? null : preview.Plan;
        }

        internal static ExecutionReport ClassicReportForRuntime
        {
            get { return _instance == null || _instance._session == null ? null : _instance._session.LastExecutionReport; }
        }

        internal static bool SelectAndConfigureBlessForRuntime(string executionMode)
        {
            if (_instance == null || _instance._screen.View == null ||
                !_instance._screen.View.DispatchBlessRowForRuntime()) return false;
            PlannerSetupModel model = _instance._session.Model;
            string target = model.Snapshot.Units.Where(unit =>
                    unit.TargetValidation.Alive && unit.TargetValidation.Conscious &&
                    unit.TargetValidation.Friendly && unit.TargetValidation.Targetable)
                .Select(unit => unit.UnitId).FirstOrDefault();
            if (string.IsNullOrEmpty(target)) return false;
            if (!model.IsTargetWanted("long", target) &&
                !_instance._screen.View.DispatchTargetForRuntime(target)) return false;
            if (!model.Profile.Execution.RecastExisting) model.ToggleRecastExisting();
            if (model.Profile.Execution.Mode != executionMode) model.ToggleExecutionMode();
            _instance._screen.View.RefreshCatalogForRuntime();
            return model.IsAssigned("long") && model.IsTargetWanted("long", target);
        }

        internal static void DispatchRuntimeInputSmoke()
        {
            if (_instance == null || !_instance._screen.IsOpen)
                throw new InvalidOperationException("Planner screen is not open.");
            using (var probe = new UiInputIsolationProbe())
                _instance._runtimeInputProbe = probe.Dispatch(_instance._screen.View);
        }

        internal static string DispatchCatalogControlsForRuntime()
        {
            return _instance == null || _instance._screen == null ||
                _instance._screen.View == null ? string.Empty :
                _instance._screen.View.DispatchCatalogControlsForRuntime();
        }

        internal static UiRootDiagnostics EndRuntimeSmoke()
        {
            if (_instance == null) throw new InvalidOperationException("UI root is absent.");
            BuffPlannerScreenView view = _instance._screen.View;
            UiInputIsolationProbeResult input = _instance._runtimeInputProbe;
            QuickFlowDiagnostics longFlow = _instance._diagnostics.GetFlow("long");
            PlannerPresentationValidation presentation = view == null ? null : view.LastValidation;
            UiRootDiagnostics result = new UiRootDiagnostics
            {
                RootCount = FindObjectsOfType<BuffPlannerUiRoot>().Length,
                RenderedOpenFrames = _instance._runtimeObservedFrames,
                OpenCloseCycles = _instance._runtimeOpenCycles,
                ScreenWidth = Screen.width,
                ScreenHeight = Screen.height,
                HudButtonCount = _instance._hud.ButtonCount,
                HudListenerCount = _instance._hud.ListenerCount,
                HudAnchorPath = _instance._hud.AnchorPath,
                HudRaycastCanvasPath = _instance._hud.RaycastCanvasPath,
                HudButtonOrder = _instance._hud.ButtonOrder,
                HudRowAboveNativeCluster = _instance._hud.RowAboveNativeCluster,
                HudRowLeftAlignedWithNativeCluster = _instance._hud.RowLeftAlignedWithNativeCluster,
                HudGlyphsCentered = _instance._hud.GlyphsCentered,
                HudHitboxesOwnRaycasts = _instance._hud.VisibleHitboxesOwnRaycasts,
                HudUnderlyingNativeActivationCount = _instance._hud.RuntimeUnderlyingNativeActivationCount,
                HotkeyArmed = Main.HotkeyArmed,
                HotkeyKeydownCount = Main.HotkeyKeydownCount,
                HudObjectEvidence = _instance._hud.ObjectEvidence,
                FullScreenRootCount = view == null ? 0 : view.RootCount,
                FullScreenOpaque = view != null && view.IsOpaque,
                FullScreenBlocksRaycasts = view != null && view.BlocksRaycasts,
                GraphicRaycasterPresent = view != null && view.HasGraphicRaycaster,
                PresentationValid = presentation != null && presentation.Valid,
                PresentationFailure = presentation == null ? "missing" : presentation.Failure,
                PresentationCoverage = presentation == null ? 0 : presentation.Coverage,
                PresentationOwnsCenterRaycast = presentation != null && presentation.OwnsCenterRaycast,
                PresentationDiagnostic = presentation == null ? "missing" : presentation.ToString(),
                PresentationValidatedCount = _instance._diagnostics.PresentationValidatedCount,
                PresentationValidatedOrder = _instance._diagnostics.PresentationValidatedOrder,
                InputLeaseAcquiredOrder = _instance._diagnostics.InputLeaseAcquiredOrder,
                LifecycleState = _instance._screen.LifecycleState.ToString(),
                PlannerOpen = _instance._screen.IsOpen,
                FullScreenModeActive = Game.Instance != null &&
                    Game.Instance.IsModeActive(GameModeType.FullScreenUi),
                SelectionDisabled = SelectionManager.Instance != null &&
                    SelectionManager.Instance.IsDisabled,
                EventSystemPresent = EventSystem.current != null,
                InputLeaseAcquireCount = _instance._diagnostics.InputLeaseAcquireCount,
                InputLeaseReleaseCount = _instance._diagnostics.InputLeaseReleaseCount,
                ScreenCreateCount = _instance._diagnostics.ScreenCreateCount,
                ScreenDestroyCount = _instance._diagnostics.ScreenDestroyCount,
                HudInstallCount = _instance._diagnostics.HudInstallCount,
                HudDestroyCount = _instance._diagnostics.HudDestroyCount,
                ReconstructionCount = _instance._runtimeReconstructionCount,
                NativeCampaignUiAvailable = StaticCanvas.Instance != null,
                PointerEventCount = _instance._diagnostics.PointerEventCount,
                ScrollEventCount = _instance._diagnostics.ScrollEventCount,
                DragEventCount = _instance._diagnostics.DragEventCount,
                LongPointerEventCount = longFlow.PointerEvents,
                LongPointerEnterCount = longFlow.PointerEnters,
                LongListenerCount = longFlow.Listeners,
                LongGroupResolvedCount = longFlow.GroupsResolved,
                LongPlanRevalidatedCount = longFlow.PlansRevalidated,
                LongExecutionInvokedCount = longFlow.ExecutionsInvoked,
                LongRefusalCount = longFlow.Refusals,
                LongResultPresentedCount = longFlow.ResultsPresented,
                LongResultMessage = _instance._runtimeFirstLongResult == null
                    ? string.Empty : _instance._runtimeFirstLongResult.Message,
                SetupTooltip = _instance._hud.TooltipForRuntime("setup"),
                LongTooltip = _instance._hud.TooltipForRuntime("long"),
                InputPlayerCommandCount = input == null ? -1 : input.PlayerCommandCount,
                InputMovementCommandCount = input == null ? -1 : input.MovementCommandCount,
                InputAbilityCommandCount = input == null ? -1 : input.AbilityCommandCount,
                InputSelectionEventCount = input == null ? -1 : input.SelectionEventCount,
                InputAbilityTargetEventCount = input == null ? -1 : input.AbilityTargetEventCount,
                InputSelectionUnchanged = input != null && input.SelectionUnchanged,
                InputCameraUnchanged = input != null && input.CameraUnchanged,
                InputScrollConsumed = input != null && input.ScrollConsumed,
                InputCancelConsumed = input != null && input.CancelConsumed,
                GroupSelectorChanged = input != null && input.GroupSelectorChanged,
                PausedBeforeOpen = _instance._runtimePausedBefore,
                SelectionDisabledBeforeOpen = _instance._runtimeSelectionDisabledBefore,
                ModeBeforeOpen = _instance._runtimeModeBefore.ToString()
            };
            CatalogLayoutDiagnostics catalog = view == null ? null : view.GetCatalogDiagnostics();
            HudTooltipRuntimeDiagnostics tooltip = _instance._hud.GetTooltipDiagnostics();
            UiInputIsolationProbeResult physical = PhysicalInputSnapshotForRuntime();
            result.CatalogEvidence = catalog == null ? "missing" : catalog.ToString();
            result.CatalogVisibleViewModels = catalog == null || catalog.Filters == null ? 0 :
                catalog.Filters.VisibleViewModels;
            result.CatalogInstantiatedRows = catalog == null ? 0 : catalog.InstantiatedRows;
            result.CatalogActiveRows = catalog == null ? 0 : catalog.ActiveRows;
            result.CatalogVisibleRows = catalog == null ? 0 : catalog.VisibleRows;
            result.CatalogSelectedDetailsBound = catalog != null && catalog.SelectedDetailsBound;
            result.CatalogBlessEvidence = catalog == null ? "missing" : catalog.BlessEvidence;
            result.CatalogProviderCount = catalog == null ? 0 : catalog.ProviderCount;
            result.CatalogAggregateAbilityCount = catalog == null ? 0 : catalog.AggregateAbilityCount;
            result.CatalogConsolidatedCardCount = catalog == null ? 0 : catalog.ConsolidatedCardCount;
            result.DirectSelectedTargetCount = catalog == null ? 0 : catalog.DirectSelectedTargetCount;
            result.IndirectCoveredTargetCount = catalog == null ? 0 : catalog.IndirectCoveredTargetCount;
            result.TooltipActive = tooltip != null && tooltip.Active;
            result.TooltipInsideScreen = tooltip != null && tooltip.InsideScreen;
            result.TooltipBounds = tooltip == null ? "missing" : tooltip.Bounds;
            result.TooltipListenerCount = tooltip == null ? 0 : tooltip.ListenerCount;
            result.TooltipRaycastGraphicCount = tooltip == null ? -1 : tooltip.RaycastGraphicCount;
            result.TooltipBlocksRaycasts = tooltip != null && tooltip.BlocksRaycasts;
            result.TooltipNativeTriggerCount = tooltip == null ? 0 : tooltip.NativeTriggerCount;
            result.TooltipUsesNativeParchmentPresentation = tooltip != null &&
                tooltip.UsesNativeParchmentPresentation;
            result.SetupOpenSoundCount = _instance._diagnostics.SetupOpenSoundCount;
            result.PhysicalInputPlayerCommandCount = physical == null ? -1 : physical.PlayerCommandCount;
            result.PhysicalInputMovementCommandCount = physical == null ? -1 : physical.MovementCommandCount;
            result.PhysicalInputAbilityCommandCount = physical == null ? -1 : physical.AbilityCommandCount;
            result.PhysicalInputSelectionEventCount = physical == null ? -1 : physical.SelectionEventCount;
            result.PhysicalInputAbilityTargetEventCount = physical == null ? -1 : physical.AbilityTargetEventCount;
            result.PhysicalInputSelectionUnchanged = physical != null && physical.SelectionUnchanged;
            result.PhysicalInputCameraUnchanged = physical != null && physical.CameraUnchanged;
            QuickExecutionResult importantResult = QuickResultForRuntime("important");
            QuickExecutionResult shortResult = QuickResultForRuntime("short");
            QuickExecutionResult longResult = QuickResultForRuntime("long");
            result.ImportantResultMessage = importantResult == null ? string.Empty :
                importantResult.Message;
            result.ShortResultMessage = shortResult == null ? string.Empty : shortResult.Message;
            result.ConfiguredLongResultMessage = longResult == null ? string.Empty : longResult.Message;
            result.ConfiguredLongDisposition = longResult == null ? string.Empty :
                longResult.Disposition.ToString();
            result.ConfiguredLongPlanned = longResult == null ? 0 : longResult.Planned;
            result.ConfiguredLongSubmitted = longResult == null ? 0 : longResult.Submitted;
            result.ConfiguredLongConfirmed = longResult == null ? 0 : longResult.Confirmed;
            _instance._screen.Close();
            result.InputLeaseReleaseCountAfterClose = _instance._diagnostics.InputLeaseReleaseCount;
            result.ScreenDestroyCountAfterClose = _instance._diagnostics.ScreenDestroyCount;
            result.FullScreenModeActiveAfterClose = Game.Instance != null &&
                Game.Instance.IsModeActive(GameModeType.FullScreenUi);
            result.SelectionDisabledAfterClose = SelectionManager.Instance != null &&
                SelectionManager.Instance.IsDisabled;
            result.PausedAfterClose = Game.Instance != null && Game.Instance.IsPaused;
            result.ModeAfterClose = Game.Instance == null
                ? default(GameModeType).ToString() : Game.Instance.CurrentMode.ToString();
            return result;
        }

        public bool TryStart(string routineId, Action<QuickExecutionResult> completed)
        {
            if (CastingFirstActive)
                return StartCastingFirstRoutine(routineId, completed, null);
            if (!_enabled || _session == null || _session.IsExecuting || _quickStartPending ||
                (_castingHost != null && _castingHost.IsRunning))
                return false;
            _quickStartPending = true;
            StartClassicRun(routineId, completed, false);
            return true;
        }

        public bool TryStartReadyOnly(string routineId, Action<QuickExecutionResult> completed)
        {
            if (CastingFirstActive)
                return StartCastingFirstRoutine(routineId, completed,
                    CastingApplyMode.ReadyCastsOnly);
            if (!_enabled || _session == null || _session.IsExecuting || _quickStartPending ||
                (_castingHost != null && _castingHost.IsRunning))
                return false;
            _quickStartPending = true;
            StartClassicRun(routineId, completed, true);
            return true;
        }

        // The casting-first quick-run shared by the HUD buttons, the planner
        // hotkey flow and any other routine route: the same session Apply as
        // the workspace (current preflight on FRESH discovery, the routine
        // accepted contents, the gate, the exact projection) and the same
        // production dispatch boundary. Pressing a routine while a run is
        // active is the deliberate stop of that run.
        private bool StartCastingFirstRoutine(string routineId,
            Action<QuickExecutionResult> completed, CastingApplyMode? requestedMode,
            bool openEditorOnRefusal = true)
        {
            if (!_enabled || _session == null) return false;
            if (_session.IsExecuting || _quickStartPending) return false;
            string name = CastingSession == null ? PlannerText.Routine(routineId) : CastingSession.RoutineDisplayName(routineId);
            if (_castingHost.IsRunning)
            {
                string running = _castingHost.ActiveScopeRoutineId;
                _castingHost.RequestStop(CastingExecutionHost.PlayerStopReason);
                _log.Info("[KBP-CF-RUN] stop requested by routine press;routine=" + routineId +
                    ";running=" + running + ";effective=after-current-cast.");
                CompleteQuick(completed, new QuickExecutionResult(routineId, name,
                    QuickExecutionDisposition.Refused,
                    running == null ? PlannerText.Get("run.root.stopUnnamed")
                        : PlannerText.Get("run.root.stopping", CastingSession == null ? PlannerText.Routine(running) : CastingSession.RoutineDisplayName(running)),
                    0, 0, 0));
                return true;
            }
            // One fresh discovery pass serves both the campaign identity and
            // the preflight inputs; a failed refresh refuses (never a stale
            // plan).
            CastingWorkspaceInputs inputs;
            try { inputs = BuildFreshCastingWorkspaceInputs(); }
            catch (Exception exception)
            {
                _log.Error("[KBP-CF-RUN] fresh preflight inputs unavailable;routine=" +
                    routineId + ".", exception);
                string refusal = PlannerText.Get("run.root.refresh.failed", name, exception.Message);
                if (CastingSession != null) CastingSession.ReportRunRefusal(refusal);
                if (_castingWorkspace != null) _castingWorkspace.ShowNotice(refusal);
                if (CastingSession == null) ReportClosedPlannerRefusal(refusal);
                CompleteQuick(completed, new QuickExecutionResult(routineId, name,
                    QuickExecutionDisposition.Refused,
                    refusal, 0, 0, 0));
                return true;
            }
            CastingWorkspaceSession session;
            string unavailable = EnsureCastingSession(out session, false);
            if (session == null)
            {
                ReportClosedPlannerRefusal(PlannerText.Get("run.root.run.unavailable", name, unavailable));
                CompleteQuick(completed, new QuickExecutionResult(routineId, name,
                    QuickExecutionDisposition.Refused,
                    PlannerText.Get("run.root.run.unavailable", name, unavailable), 0, 0, 0));
                return true;
            }
            name = session.RoutineDisplayName(routineId);
            CastingApplyMode mode = CastingRunPolicy.Resolve(session, requestedMode);
            WorkspaceApplyResult result;
            try { result = CastingRunPolicy.Apply(session, requestedMode, routineId, inputs); }
            catch (Exception exception)
            {
                _log.Error("[KBP-CF-RUN] apply failed before submission;routine=" +
                    routineId + ".", exception);
                ReportClosedPlannerRefusal(PlannerText.Get("run.root.precast.failed", name, exception.Message));
                CompleteQuick(completed, new QuickExecutionResult(routineId, name,
                    QuickExecutionDisposition.Failed,
                    PlannerText.Get("run.root.precast.failed", name, exception.Message),
                    0, 0, 0));
                return true;
            }
            LogSpellbookReconciliation("run:" + routineId, result.SpellbookReconciliation);
            bool reconciled = result.SpellbookReconciliation != null &&
                result.SpellbookReconciliation.Applied;
            if (reconciled && _castingWorkspace != null)
                _castingWorkspace.ShowNotice(result.SpellbookReconciliation.Notice);
            if (!result.Allowed)
            {
                string refusal = CastingRunPresentation.DescribeRefusal(name, result, session);
                if (reconciled) refusal = result.SpellbookReconciliation.Notice + " " + refusal;
                _log.Info("[KBP-CF-RUN] refused;routine=" + routineId + ";mode=" + mode +
                    ";reason=" + result.ReviewReason + ".");
                session.RecordAttempt(refusal);
                if (_castingWorkspace != null)
                {
                    _castingWorkspace.RefreshView();
                    _castingWorkspace.ShowNotice(refusal);
                }
                _lastCastingPress[PressKey(session, routineId)] = refusal;
                CompleteQuick(completed, new QuickExecutionResult(routineId, name,
                    QuickExecutionDisposition.Refused, refusal,
                    result.GateDecision == null ? 0 : result.GateDecision.ExecutableCastingIds.Count,
                    0, 0));
                if (!openEditorOnRefusal && _controllerRoutines != null)
                    _controllerRoutines.ShowResult(ControllerRoutineDetails.Refusal(refusal, result, session));
                // The session already logged this attempt, even with an open
                // editor. Only unrelated recovery/import workflows may open it.
                if (openEditorOnRefusal && CastingRunPresentation.OpensPlanner(result) &&
                    _castingWorkspace == null)
                {
                    try
                    {
                        if (!session.ProblemNavigation.Active) session.SelectRoutine(routineId);
                        OpenSetup();
                    }
                    catch (Exception exception)
                    {
                        _log.Error("[KBP-CF-RUN] opening the planner after a refusal failed.", exception);
                    }
                }
                return true;
            }
            _pendingCastingCompletion = completed;
            LogRunStarted(routineId, mode, result);
            return true;
        }

        private static void CompleteQuick(Action<QuickExecutionResult> completed,
            QuickExecutionResult result)
        {
            if (completed != null) completed(result);
        }

        // The running Classic routine, owned here (batch 3 review): the
        // coroutine, its outer iterator and the completion to present.
        private IEnumerator _classicRunIterator;
        private Coroutine _classicRunCoroutine;
        private string _classicRunRoutineId;
        private Action<QuickExecutionResult> _classicRunCompleted;

        private void StartClassicRun(string routineId, Action<QuickExecutionResult> completed,
            bool readyOnlyExplicit)
        {
            IEnumerator run = ExecuteQuickRoutine(routineId, completed, readyOnlyExplicit);
            _classicRunIterator = run;
            _classicRunRoutineId = routineId;
            _classicRunCompleted = completed;
            _classicRunCoroutine = StartCoroutine(run);
        }

        // The Classic run's owned terminal (mod disabled, area change,
        // teardown, a runtime scenario's end): the coroutine stops and its
        // iterators are disposed, which runs the executor's cleanup for the
        // cast in progress; a run that had not reported yet reports its
        // interruption.
        private void EndClassicRun(string reason)
        {
            _closeScreenForClassicRun = false;
            IEnumerator run = _classicRunIterator;
            if (run == null) return;
            _classicRunIterator = null;
            if (_classicRunCoroutine != null) StopCoroutine(_classicRunCoroutine);
            _classicRunCoroutine = null;
            try
            {
                IDisposable disposable = run as IDisposable;
                if (disposable != null) disposable.Dispose();
            }
            catch (Exception exception)
            {
                _log.Error("[KBP-QUICK] classic run cleanup failed;reason=" + reason + ".", exception);
            }
            if (_session != null && _session.IsExecuting)
            {
                QuickExecutionResult result = _session.EndInterruptedExecution(_classicRunRoutineId, reason);
                if (_classicRunCompleted != null) _classicRunCompleted(result);
            }
            _classicRunCompleted = null;
        }

        internal static void EndClassicRunForRuntime(string reason)
        {
            if (_instance != null) _instance.EndClassicRun(reason);
        }

        private IEnumerator ExecuteQuickRoutine(
            string routineId,
            Action<QuickExecutionResult> completed,
            bool readyOnlyExplicit)
        {
            bool completedCalled = false;
            Action<QuickExecutionResult> observedCompletion = result =>
            {
                completedCalled = true;
                if (completed != null) completed(result);
            };
            IEnumerator routine = null;
            try
            {
                // The session's own checks run at the press; only its casting
                // phase waits for the world (final review A1).
                routine = _session.ExecuteRoutine(routineId,
                    observedCompletion, readyOnlyExplicit);
                bool closeDecided = false;
                while (true)
                {
                    bool moved = false;
                    object current = null;
                    Exception failure = null;
                    try
                    {
                        moved = routine.MoveNext();
                        if (moved) current = routine.Current;
                    }
                    catch (Exception exception)
                    {
                        failure = exception;
                    }
                    if (failure != null)
                    {
                        if (!completedCalled)
                            observedCompletion(_session.AbortUnexpectedExecution(
                                routineId, failure));
                        yield break;
                    }
                    if (!moved) yield break;
                    // Final review A1 (re-review, focused): decided once, right
                    // after the press (the session accepts before its first
                    // yield): an accepted run started from the open Classic
                    // screen closes it, since it pauses the game, so the party
                    // casts at once; its result is shown the next time the
                    // planner opens. A planner opened later in the run stays
                    // open, and the run waits for it to close.
                    if (!closeDecided)
                    {
                        closeDecided = true;
                        if (ClassicRunScreenPolicy.CloseAfterPress(_session.IsExecuting,
                                _screen != null && _screen.IsOpen))
                            _closeScreenForClassicRun = true;
                    }
                    yield return current;
                }
            }
            finally
            {
                _quickStartPending = false;
                // A run stopped early still runs the session's own finally
                // (the executor's cleanup): the inner iterator is disposed
                // here, never abandoned.
                IDisposable inner = routine as IDisposable;
                if (inner != null)
                {
                    try { inner.Dispose(); }
                    catch (Exception exception)
                    {
                        _log.Error("[KBP-QUICK] classic routine cleanup failed.", exception);
                    }
                }
                if (completedCalled && ReferenceEquals(_classicRunCompleted, completed))
                {
                    _classicRunIterator = null;
                    _classicRunCoroutine = null;
                    _classicRunCompleted = null;
                }
            }
        }

        private void Initialize(string modPath, ModLog log)
        {
            _modPath = modPath;
            _log = log;
            _session = new PlannerUiSession(modPath, log);
            _session.ClassicSavesSuppressed = () => CastingFirstActive;
            _session.ClassicWorldRuns = () => WorldRunsForCasting && _castingWorkspace == null &&
                (_screen == null || !_screen.IsOpen);
            _plannerModeStore = new PlannerModeStore(modPath);
            string modeWarning;
            _plannerMode = _plannerModeStore.Load(out modeWarning);
            _plannerModeWarning = modeWarning ?? string.Empty;
            if (NativeCastingSessionPolicy.Locked)
            {
                // Automation runs are deterministic: a persisted player mode
                // never changes which planner a scenario drives (workspace
                // scenarios select casting-first explicitly).
                _plannerMode = PlannerMode.Classic;
                _plannerModeWarning = "runtime-test-session:persisted-mode-ignored";
            }
            _castingHost = new CastingExecutionHost(CreateCastingExecutor,
                () => _castingWorldClock.Milliseconds);
            _castingHost.RunCompleted = OnCastingRunCompleted;
            _castingSessions = new CastingSessionOwner(CreateCastingSession,
                CastingWorkspaceRecoveryStore.Default,
                message => _log.Info(message));
            _log.Info("[KBP-MODE] planner mode=" + _plannerMode +
                (_plannerModeWarning.Length == 0 ? string.Empty : ";warning=" + _plannerModeWarning) +
                ";nativeCastingLocked=" + NativeCastingSessionPolicy.Locked + ".");
            _diagnostics = new BuffPlannerUiLifecycleDiagnostics();
            _quick = new BuffPlannerQuickExecuteController(this, _diagnostics, PresentQuickResult);
            _screen = new BuffPlannerScreenController(_session, _diagnostics, log,
                routineId => ExecuteRoutineRequest(routineId), PlayNativeSetupOpenSound,
                routineId => ExecuteRoutineRequest(routineId, true),
                () => SwitchPlannerFromScreen(PlannerMode.CastingFirst));
            _hud = new BuffPlannerHudButtonController(_session, _diagnostics, log,
                () => { OpenSetup(); }, routineId => ExecuteRoutineRequest(routineId),
                CastingFirstRoutineTooltip, () => CastingFirstActive);
            _spellbookEntry = new BuffPlannerSpellbookEntryController(
                value => _log.Info(value),
                // A guarded runtime scenario may arm one simulated refusal
                // to prove recovery; ordinary play never arms it.
                () => !SpellbookHandoffFaults.ConsumeOpenRefusal() && OpenSetup(),
                // Final review B6: in casting-first mode the planner that
                // opens is the workspace, not the Classic screen.
                () => (_screen != null && _screen.IsOpen) || _castingWorkspace != null,
                PlannerUiTheme.Resolve(null),
                () => (_screen != null && _screen.LifecycleState ==
                    PlannerScreenLifecycleState.Open) || _castingWorkspace != null,
                RecoverSpellbookHandoff);
            try
            {
                _eventSubscription = EventBus.Subscribe((object)this);
                if (_eventSubscription != null) _activeEventSubscriptions++;
                _log.Info("[KBP-BOOT] EventBus subscribed;scene=true;areaStages=true;" +
                    "areaActivation=true;controller=" + gameObject.GetInstanceID() + ".");
            }
            catch (Exception exception)
            {
                _log.Error("[KBP-BOOT] EventBus subscription failed;" +
                    "HUD host-transition observation remains active.",
                    exception);
            }
        }

        // Single routine-execution entry for every route (HUD buttons, the
        // legacy screen, hotkey and spellbook flows). The quick controller
        // records the flow diagnostics and calls TryStart, which sends the
        // request to the casting-first pipeline whenever that planner is
        // active - no route can reach the legacy executor then.
        private bool ExecuteRoutineRequest(string routineId, bool readyOnly = false)
        {
            if (_quick == null) return false;
            return _quick.Execute(routineId, readyOnly);
        }

        private bool OpenSetup()
        {
            CloseControllerRoutines();
            if (CastingFirstActive)
                return OpenCastingWorkspace();
            return _screen != null && _screen.Open();
        }

        // Called only by the verified native menu's mapped Func01 binding.
        // Binding initializes the ordinary campaign session, with no mouse
        // editor construction and no discovery on focus/idle/repeated opens.
        internal static void OpenControllerRoutines(
            Kingmaker.UI._ConsoleUI.InGameMenu.BaseGameMenuView nativeMenu, TMPro.TMP_Text donor)
        {
            BuffPlannerUiRoot root = _instance;
            if (root == null || !root._enabled || root._controllerAreaUnloading || root._controllerRoutines != null ||
                Game.Instance == null || !Game.Instance.IsControllerGamepad ||
                Game.Instance.CurrentMode != GameModeType.Default ||
                root._castingWorkspace != null || root._screen.IsOpen) return;
            try
            {
                root._controllerHost = ControllerPresentationHost.Resolve(nativeMenu);
                root._controllerDonor = donor;
                root._controllerArea = Game.Instance.CurrentlyLoadedArea;
                root._controllerUi = Game.Instance.RootUiContext.InGameUiContext;
                root._controllerCampaign = Game.Instance.Player.GameId;
                root.OpenControllerQuick();
                if (root._controllerRoutines == null) throw new InvalidOperationException("Controller destination is unavailable;native menu retained.");
                ControllerRoutineIntegration.CloseNativeMenu(nativeMenu);
            }
            catch (Exception exception)
            {
                root.CloseControllerRoutines();
                root._log.Error("[KBP-CONTROLLER] open failed;owned input released.", exception);
            }
        }

        private bool ControllerContextValid()
        {
            Game game = Game.Instance;
            return _enabled && !_controllerAreaUnloading && Application.isFocused && game != null && game.IsControllerGamepad &&
                game.Player != null && game.Player.GameId == _controllerCampaign &&
                ReferenceEquals(game.CurrentlyLoadedArea, _controllerArea) && game.RootUiContext != null &&
                ReferenceEquals(game.RootUiContext.InGameUiContext, _controllerUi) && _controllerHost != null &&
                Kingmaker.Assets.Console.GamepadInput.GamePad.HasInstance &&
                Kingmaker.Assets.Console.GamepadInput.GamePad.Instance.Player.controllers.joystickCount > 0;
        }

        internal static void RequestControllerEditorFromBook(
            Kingmaker.UI._ConsoleUI.SpellBook.SpellBookView book,
            Kingmaker.Assets.Console.GamepadInput.InputLayer sourceLayer, TMPro.TMP_Text donor)
        {
            BuffPlannerUiRoot root = _instance;
            if (root == null || !root._enabled || root._controllerAreaUnloading || root._controllerBookHandoff != null ||
                root._castingWorkspace != null || root._controllerRoutines != null || root._castingHost.IsRunning ||
                book == null || ControllerSpellbookIntegration.Model(book) == null || donor == null || donor.font == null) return;
            var pad = Kingmaker.Assets.Console.GamepadInput.GamePad.Instance;
            int index = pad.Layers.IndexOf(sourceLayer);
            if (index < 0 || pad.CurrentInputLayer != sourceLayer) return;
            var below = index == 0 ? pad.BaseLayer : pad.Layers[index - 1];
            root._controllerHost = ControllerPresentationHost.Resolve(book);
            root._controllerDonor = donor;
            root._controllerCampaign = Game.Instance.Player.GameId;
            root._controllerArea = Game.Instance.CurrentlyLoadedArea;
            root._controllerUi = Game.Instance.RootUiContext.InGameUiContext;
            var vm = ControllerSpellbookIntegration.Model(book);
            root._controllerBookHandoff = new ControllerSurfaceHandoff(
                () => root.ControllerContextValid() && !root._castingHost.IsRunning &&
                    (ReferenceEquals(pad.CurrentInputLayer, sourceLayer) || ReferenceEquals(pad.CurrentInputLayer, below) || root.TransitionCurrent),
                () => book != null && ControllerSpellbookIntegration.Showing(book) && ControllerSpellbookIntegration.Model(book) == vm && !vm.MetamagicBuilderMode.Value &&
                    ReferenceEquals(pad.CurrentInputLayer, sourceLayer),
                () => { vm.Back(); root.AcquireTransition(below); },
                () => Game.Instance.CurrentMode == GameModeType.Default && !ControllerSpellbookIntegration.Showing(book) &&
                    (ReferenceEquals(pad.CurrentInputLayer, below) || root.TransitionCurrent),
                () => { root.ReleaseTransition(); root.BeginControllerAuthoring(); });
        }

        internal static bool RequestControllerEditorFromCard(
            Kingmaker.UI._ConsoleUI.InGameMenu.InGameMenuView menu,
            Kingmaker.Assets.Console.GamepadInput.InputLayer source,
            Kingmaker.Assets.Console.GamepadInput.InputLayer below, TMPro.TMP_Text donor, Canvas host, int generation)
        {
            BuffPlannerUiRoot root = _instance;
            if (root == null) return false;
            string refusal = null;
            if (!root._enabled) refusal = "disabled";
            else if (root._controllerAreaUnloading) refusal = "area-unloading";
            else if (root._controllerBookHandoff != null) refusal = "handoff-active";
            else if (root._castingWorkspace != null || root._controllerRoutines != null) refusal = "destination-busy";
            else if (menu == null || source == null) refusal = "missing-source";
            else if (donor == null || donor.font == null) refusal = "missing-donor";
            else if (host == null || !host.gameObject.activeInHierarchy) refusal = "missing-host";
            else if (!Kingmaker.Assets.Console.GamepadInput.GamePad.HasInstance) refusal = "missing-gamepad";
            else if (Game.Instance == null || Game.Instance.Player == null || Game.Instance.RootUiContext == null ||
                Game.Instance.RootUiContext.InGameUiContext == null) refusal = "missing-game-context";
            if (refusal != null)
            {
                root._log.Info("[KBP-CONTROLLER-CARD] request-refused:" + refusal +
                    ";menu=" + (menu == null ? "null" : menu.GetInstanceID().ToString()) +
                    ";generation=" + generation + ";source=" + CardLayer(source) + ";below=" + CardLayer(below));
                return false;
            }
            var pad = Kingmaker.Assets.Console.GamepadInput.GamePad.Instance;
            if (!ReferenceEquals(pad.CurrentInputLayer, source) && !ReferenceEquals(pad.CurrentInputLayer, below))
            { root._log.Info("[KBP-CONTROLLER-CARD] request-refused:native-takeover;" + CardState(menu, source, below, pad, generation)); return false; }
            if (pad.Layers.Contains(source) && !ReferenceEquals(pad.CurrentInputLayer, source))
            { root._log.Info("[KBP-CONTROLLER-CARD] request-refused:source-not-current;" + CardState(menu, source, below, pad, generation)); return false; }
            try
            {
                root._controllerHost = host;
                root._controllerDonor = donor;
                root._controllerCampaign = Game.Instance.Player.GameId;
                root._controllerArea = Game.Instance.CurrentlyLoadedArea;
                root._controllerUi = Game.Instance.RootUiContext.InGameUiContext;
                root.AcquireTransition(below);
                // The native VM calls its selected card action during disposal.
                // Never call Deselect/Confirm again from this route.
                string destinationOutcome = null;
                root._controllerBookHandoff = new ControllerSurfaceHandoff(
                    () => root.ControllerContextValid() && (ReferenceEquals(pad.CurrentInputLayer, source) || ReferenceEquals(pad.CurrentInputLayer, below) || root.TransitionCurrent),
                    () => true, () => { },
                    () => Game.Instance.CurrentMode == GameModeType.Default && (menu == null || !menu.gameObject.activeInHierarchy) &&
                        !pad.Layers.Contains(source) && (ReferenceEquals(pad.CurrentInputLayer, below) || root.TransitionCurrent),
                    () =>
                    {
                        root.ReleaseTransition();
                        destinationOutcome = ControllerCardDestination.Open(
                            () => root._castingHost.IsRunning,
                            () => root.OpenControllerQuick(),
                            () => root.BeginControllerAuthoring(),
                            () => root._controllerRoutines != null,
                            () => root._castingWorkspace != null,
                            () => !root.CastingFirstActive);
                    },
                    stage => root._log.Info("[KBP-CONTROLLER-CARD] " + stage +
                        ";" + CardState(menu, source, below, pad, generation)),
                    () => !root.ControllerContextValid() ? "lost-context" : "native-takeover",
                    null, () => destinationOutcome ?? "handoff-canceled:destination-unavailable");
                root._log.Info("[KBP-CONTROLLER-CARD] handoff-requested;" + CardState(menu, source, below, pad, generation));
                return true;
            }
            catch (Exception exception)
            {
                root._controllerBookHandoff = null;
                root.ReleaseTransition();
                root._log.Error("[KBP-CONTROLLER-CARD] request-refused:exception;" + CardState(menu, source, below, pad, generation), exception);
                return false;
            }
        }

        private static string CardState(Kingmaker.UI._ConsoleUI.InGameMenu.InGameMenuView menu,
            Kingmaker.Assets.Console.GamepadInput.InputLayer source,
            Kingmaker.Assets.Console.GamepadInput.InputLayer below,
            Kingmaker.Assets.Console.GamepadInput.GamePad pad, int generation)
        {
            return "menu=" + (menu == null ? "null" : menu.GetInstanceID().ToString()) +
                ";generation=" + generation +
                ";visible=" + (menu != null && menu.gameObject.activeInHierarchy) +
                ";mode=" + (Game.Instance == null ? "null" : Game.Instance.CurrentMode.ToString()) +
                ";source=" + CardLayer(source) + ";below=" + CardLayer(below) +
                ";current=" + CardLayer(pad.CurrentInputLayer) + ";base=" + CardLayer(pad.BaseLayer) +
                ";sourceInStack=" + pad.Layers.Contains(source);
        }

        private static string CardLayer(Kingmaker.Assets.Console.GamepadInput.InputLayer layer)
        { return layer == null ? "null" : layer.ContextName + "#" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(layer); }

        private bool TransitionCurrent { get { return _controllerTransition != null && _controllerTransition.Current && !_controllerTransition.Canceled; } }
        private void AcquireTransition(Kingmaker.Assets.Console.GamepadInput.InputLayer below)
        {
            if (_controllerTransition == null && ReferenceEquals(Kingmaker.Assets.Console.GamepadInput.GamePad.Instance.CurrentInputLayer, below))
                _controllerTransition = new ControllerTransitionInputGuard(_controllerHost, below);
        }
        private void ReleaseTransition()
        {
            var owned = _controllerTransition; _controllerTransition = null;
            if (owned != null) owned.Dispose();
        }

        private void BeginControllerAuthoring(bool convertClassic = false)
        {
            if (!ControllerContextValid() || _castingHost.IsRunning) return;
            CloseControllerRoutines();
            if (!CastingFirstActive && convertClassic)
            {
                string refused = SetPlannerMode(PlannerMode.CastingFirst);
                if (refused != null) { OpenControllerQuick(refused); return; }
            }
            if (!CastingFirstActive)
                OpenControllerQuick(PlannerText.Get("controller.classic.consentHint"));
            else if (!OpenCastingWorkspace() && ControllerContextValid())
                OpenControllerQuick(PlannerText.Get("controller.editor.unavailable"));
        }

        private void OpenControllerQuick(string notice = null)
        {
                BuffPlannerUiRoot root = this;
                if (!ControllerContextValid() || Game.Instance.CurrentMode != GameModeType.Default) return;
                if (_controllerDonor == null)
                    _controllerDonor = _controllerHost.GetComponentsInChildren<TMPro.TMP_Text>(true)
                        .FirstOrDefault(text => text != null && text.font != null);
                CastingWorkspaceSession session = null;
                string unavailable = null;
                string campaign = Game.Instance.Player == null ? null : Game.Instance.Player.GameId;
                if (!root.CastingFirstActive)
                    unavailable = PlannerText.Get("run.root.classic");
                else if (string.IsNullOrWhiteSpace(campaign))
                    unavailable = PlannerText.Get("run.root.noprofile");
                else
                {
                    bool refresh = root._session.Model == null || root._session.Model.Profile == null ||
                        root._session.Model.Profile.CampaignId != campaign;
                    unavailable = root.EnsureCastingSession(out session, refresh);
                    if (session != null && session.CampaignId != campaign)
                    {
                        session = null;
                        unavailable = PlannerText.Get("run.root.bind");
                    }
                }
                var model = new ControllerRoutineModel(session, unavailable,
                    routine => root.StartCastingFirstRoutine(routine, root.PresentQuickResult, null, false),
                    () => root._castingHost.RequestStop(CastingExecutionHost.PlayerStopReason),
                    () => root._castingHost.IsRunning,
                    () => root._castingHost.ActiveScopeRoutineId, !root.CastingFirstActive,
                    KingmakerPartySnapshotBuilder.CurrentUnitIds);
                if (_controllerConfirmRoutine != null)
                {
                    model.FocusRoutine(_controllerConfirmRoutine);
                    notice = PlannerText.Get("run.root.confirm", session == null ? PlannerText.Routine(_controllerConfirmRoutine) : session.RoutineDisplayName(_controllerConfirmRoutine));
                    _controllerConfirmRoutine = null;
                }
                root._controllerRoutines = new ControllerRoutineMenu(_controllerDonor, model, root._log.Info);
                if (notice != null) root._controllerRoutines.ShowResult(notice);
        }

        private void RequestWorkspaceClose()
        {
            if (_controllerEditor == null) CloseCastingWorkspace();
            else if (!_editorReturnRequested)
            {
                _editorReturnRequested = true; // semantic request, outside UI callback/Tick
                _authoringExitLatch.Reset();
            }
        }

        private void RequestControllerRun(string routine)
        {
            if (_controllerEditor == null || _castingHost.IsRunning || !ControllerContextValid()) return;
            _controllerConfirmRoutine = routine;
            RequestWorkspaceClose();
        }

        private void TickControllerAuthoring()
        {
            if (_controllerTransition != null && (!ControllerContextValid() || !_controllerTransition.Current || _controllerTransition.Canceled))
            {
                if (_controllerBookHandoff != null) _controllerBookHandoff.Cancel();
                if (_controllerQuickReturn != null) _controllerQuickReturn.Cancel();
                // A deliberate Back remains owned until release. Context loss
                // or native takeover cleans immediately without reopening.
                if (!ControllerContextValid() || !_controllerTransition.Current || ControllerRoutineMenu.ControlsAreNeutral()) ReleaseTransition();
            }
            ControllerNativeMenuCard.Tick();
            ControllerSpellbookIntegration.Tick();
            if (_controllerQuickReturn != null && _controllerQuickReturn.Tick(ControllerRoutineMenu.ControlsAreNeutral(), Time.frameCount))
            { _controllerQuickReturn = null; if (_controllerTransition != null && !_controllerTransition.Canceled) ReleaseTransition(); }
            if (_controllerBookHandoff != null && _controllerBookHandoff.Tick(ControllerRoutineMenu.ControlsAreNeutral(), Time.frameCount))
            { _controllerBookHandoff = null; if (_controllerTransition != null && !_controllerTransition.Canceled) ReleaseTransition(); }
            if (_controllerEditor != null)
            {
                if (!_controllerEditor.Valid) { CloseCastingWorkspace(); return; }
                _controllerEditor.Tick();
                if (!_editorReturnRequested || !_authoringExitLatch.CanRelease(ControllerRoutineMenu.ControlsAreNeutral() &&
                    !Input.GetMouseButton(0) && !Input.GetMouseButton(1), Time.frameCount)) return;
                string confirmRoutine = _controllerConfirmRoutine;
                CloseCastingWorkspace();
                if (ControllerContextValid())
                {
                    var pad = Kingmaker.Assets.Console.GamepadInput.GamePad.Instance;
                    var expected = pad.CurrentInputLayer;
                    AcquireTransition(expected);
                    _controllerQuickReturn = new ControllerSurfaceHandoff(
                        () => ControllerContextValid() && (ReferenceEquals(pad.CurrentInputLayer, expected) || TransitionCurrent),
                        () => true, () => { }, () => Game.Instance.CurrentMode == GameModeType.Default,
                        () => { ReleaseTransition(); _controllerConfirmRoutine = confirmRoutine; OpenControllerQuick(); });
                }
            }
            else if (_controllerRoutines != null && _controllerRoutines.ConfigureReady)
            {
                if (!ControllerContextValid()) { CloseControllerRoutines(); return; }
                if (_castingHost.IsRunning)
                { _controllerRoutines.ShowResult(PlannerText.Get("run.root.before.edit")); return; }
                BeginControllerAuthoring(_controllerRoutines.ConversionApproved);
            }
        }

        private void CloseControllerRoutines()
        {
            ControllerRoutineMenu menu = _controllerRoutines;
            _controllerRoutines = null;
            if (menu == null) return;
            try { menu.Dispose(); }
            catch (Exception exception)
            {
                _log.Error("[KBP-CONTROLLER] owned menu cleanup failed;native restoration is uncertain.", exception);
            }
        }

        // The casting-first planner (selected in the mod settings, or by a
        // workspace runtime scenario) renders instead of the classic screen.
        // It consumes the same discovery data through the classic session's
        // model (one snapshot, one option set, one effect map) and owns its
        // records through its own session; the classic authoring path is
        // never open at the same time. Its Apply reaches the native host
        // through the production dispatch boundary (refusing in an
        // automated test session; see NativeCastingSessionPolicy).
        private bool OpenCastingWorkspace()
        {
            long openRequestStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!_workspaceOpenSound.BeginOpen(_castingWorkspace != null)) return false;
            BuffPlannerInputLease lease = null;
            try
            {
                Component workspaceHost = Game.Instance != null && Game.Instance.IsControllerGamepad
                    ? _controllerHost : (Component)StaticCanvas.Instance;
                if (workspaceHost == null)
                {
                    _workspaceOpenSound.Cancel();
                    LogUiUnavailable("casting-workspace: campaign UI unavailable");
                    return false;
                }
                // Campaign identity resolves BEFORE any ownership is
                // acquired: an unresolved identity refuses without ever
                // holding the input lease, and every later failure path
                // funnels through the catch, which releases the local lease
                // exactly once (review H3).
                CastingWorkspaceSession workspaceSession;
                double discoveryMilliseconds;
                double sessionBindingAndPersistenceMilliseconds;
                string unresolved = EnsureCastingSession(out workspaceSession,
                    out discoveryMilliseconds, out sessionBindingAndPersistenceMilliseconds);
                string campaignId = workspaceSession == null ? null : workspaceSession.CampaignId;
                if (workspaceSession == null)
                {
                    // Unresolved/transitional campaign identity must not
                    // bind arbitrary work to an unknown-campaign fallback
                    // (review G3) — and must not leak an acquired lease.
                    _workspaceOpenSound.Cancel();
                    LogUiUnavailable(
                        "casting-workspace: campaign identity unresolved (" + unresolved + ")");
                    return false;
                }
                // Acquire the established game-mode/selection input lease
                // exactly once per open, AFTER identity resolves and BEFORE
                // construction; a failed acquire self-restores, and the
                // catch below releases this local reference on any
                // subsequent failure (reviews R2, H3).
                long leaseStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                IPlannerInputBoundary boundary;
                if (Game.Instance.IsControllerGamepad)
                {
                    if (_castingHost.IsRunning) throw new InvalidOperationException("Stop the active routine before editing.");
                    _controllerEditor = new ControllerEditorInputBoundary(() => TakeEscape("controller-Back"));
                    boundary = _controllerEditor;
                }
                else boundary = new KingmakerPlannerInputBoundary();
                if (_controllerEditor == null) lease = BuffPlannerInputLease.Acquire(boundary);
                double inputLeaseMilliseconds = ElapsedMilliseconds(leaseStarted);
                // A view lifetime owns one immutable display snapshot. Never
                // carry party/resources/effects from a previous open or scene.
                _workspaceInputs = null;
                long constructionStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                _castingWorkspace = new CastingWorkspaceScreenView(
                    workspaceHost, workspaceSession,
                    BuildCastingWorkspaceInputs, BuildFreshCastingWorkspaceInputs,
                    RequestWorkspaceClose,
                    // A runtime-test session selects the workspace itself and
                    // cannot switch planners (SetPlannerMode refuses there).
                    CastingWorkspaceDevSelection.Enabled || _controllerEditor != null ? (Action)null
                        : () => SwitchPlannerFromScreen(PlannerMode.Classic),
                    value => _log.Info(value), _controllerEditor != null,
                    _controllerEditor == null ? (Action<string>)null : RequestControllerRun);
                // For the controller route, construct the real presentation
                // and Close control before acquiring its input ownership.
                if (_controllerEditor != null)
                {
                    BindControllerWorkspace();
                    lease = BuffPlannerInputLease.Acquire(boundary);
                }
                double constructionMilliseconds = ElapsedMilliseconds(constructionStarted);
                _workspaceInputLease = lease;
                lease = null;
                long reconciliationStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                SpellbookReconciliationOutcome reconciliation =
                    ReconcileSpellbookOnOpen(workspaceSession);
                double reconciliationMilliseconds = ElapsedMilliseconds(reconciliationStarted);
                _castingWorkspace.BeginOpenMeasurement(openRequestStarted,
                    ElapsedMilliseconds(openRequestStarted), discoveryMilliseconds,
                    sessionBindingAndPersistenceMilliseconds, inputLeaseMilliseconds,
                    constructionMilliseconds, reconciliationMilliseconds);
                _castingWorkspace.RefreshView();
                if (_controllerEditor != null)
                    _castingWorkspace.ShowNotice(PlannerText.Get("run.root.controls"));
                if (reconciliation != null && reconciliation.Applied)
                    _castingWorkspace.ShowNotice(reconciliation.Notice);
                _castingWorkspaceOpens++;
                _log.Info("[KBP-WORKSPACE] casting-first workspace opened;" +
                    "campaign=" + campaignId +
                    ";dispatch=" + workspaceSession.DispatchDisposition +
                    ";load=" + workspaceSession.LoadStatus +
                    ";legacyImport=" + (workspaceSession.MigrationStatus.HasValue
                        ? workspaceSession.MigrationStatus.Value.ToString() : "not-attempted") +
                    (workspaceSession.ImportReport == null ? string.Empty
                        : ";imported=" + workspaceSession.ImportReport.ResultingCastingCount));
                EmitWorkspaceOpenSound();
                return true;
            }
            catch (Exception exception)
            {
                _workspaceOpenSound.Cancel();
                if (lease != null) lease.Dispose();
                CloseCastingWorkspace();
                _log.Error("[KBP-WORKSPACE] open failed.", exception);
                LogUiUnavailable("casting-workspace:" + exception.Message);
                return false;
            }
        }

        private void CloseCastingWorkspace()
        {
            _editorReturnRequested = false;
            _controllerConfirmRoutine = null;
            if (_workspaceInputLease != null)
            {
                _workspaceInputLease.Dispose();
                _workspaceInputLease = null;
            }
            _controllerEditor = null;
            if (_castingWorkspace == null) return;
            // Deliberate unsaved-state policy: closing discards in-memory
            // authoring edits; the next open reloads the last explicitly
            // saved document. The session is never silently reconstructed
            // while open.
            if (CastingSession != null && CastingSession.ProblemNavigation.Active)
                CastingSession.ClearGraphFocus();
            _castingWorkspace.Dispose();
            _castingWorkspace = null;
            _workspaceInputs = null;
            // Unsaved intent is PRESERVED across an ordinary close/reopen
            // (review F6): the session (document + undo history + dirty
            // state) survives; only the view is disposed. Full teardown
            // (ReleaseAll) is the defined discard point and logs it.
        }

        private bool _closeScreenForClassicRun;
        private CastingWorkspaceInputs _workspaceInputs;

        private CastingWorkspaceInputs BuildCastingWorkspaceInputs()
        {
            if (_session.Model == null)
                throw new InvalidOperationException(
                    "Discovery has not produced a party model yet.");
            // One immutable snapshot serves the open workspace. Selection,
            // focus and layout refreshes do not rediscover the party. Open
            // and every execution preflight replace it with a fresh snapshot.
            if (_workspaceInputs == null)
            {
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
                _workspaceInputs = CurrentCastingInputs();
                _log.Info("[KBP-WORKSPACE-PERF] displaySnapshotMs=" +
                    ElapsedMilliseconds(started).ToString("F3") + ".");
            }
            return _workspaceInputs;
        }

        // Apply and quick-run preflight: discovery is re-read NOW and a
        // failed refresh refuses the run instead of falling back to earlier
        // state (the lifetime snapshot above is for rendering only).
        private CastingWorkspaceInputs BuildFreshCastingWorkspaceInputs()
        {
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            _session.Refresh();
            if (_session.Model == null)
                throw new InvalidOperationException(_session.Status ?? "discovery failed");
            // 0.4.2 (B): the native spellbook contents are read with the same
            // fresh pass (runs and opens only, never a render refresh).
            _workspaceInputs = CurrentCastingInputs(
                new KingmakerSpellbookMembershipAdapter().Capture());
            _log.Info("[KBP-WORKSPACE-PERF] freshDiscoveryAndSnapshotMs=" +
                ElapsedMilliseconds(started).ToString("F3") + ".");
            return _workspaceInputs;
        }

        private static double ElapsedMilliseconds(long startedAt)
        {
            return (System.Diagnostics.Stopwatch.GetTimestamp() - startedAt) * 1000.0 /
                System.Diagnostics.Stopwatch.Frequency;
        }

        private CastingWorkspaceInputs CurrentCastingInputs(
            PartySpellbookMembership spellbookMembership = null)
        {
            return new CastingWorkspaceInputs(
                _session.Model.Snapshot,
                _session.ProviderOptions,
                _session.Model.EffectsBySource,
                _session.Model.Enhancements,
                ShareModifiersFor(_session.Model.Snapshot, _session.Model.Enhancements),
                _session.ActiveEffects,
                Game.Instance != null && Game.Instance.Player != null &&
                    Game.Instance.Player.IsInCombat,
                spellbookMembership,
                _castingHost != null && _castingHost.IsRunning);
        }

        // 0.4.2 (B): bounded evidence of every reconciliation boundary.
        private void LogSpellbookReconciliation(string boundary,
            SpellbookReconciliationOutcome outcome)
        {
            if (outcome == null) return;
            if (outcome.Applied)
                _log.Info("[KBP-SPELLBOOK-RECONCILE] applied;boundary=" + boundary +
                    ";removed=" + string.Join(",", outcome.RemovedCastingIds.ToArray()) +
                    ";durable=" + outcome.Durable + ";notice=" + outcome.Notice);
            else
                _log.Info("[KBP-SPELLBOOK-RECONCILE] " + outcome.Status.ToString().ToLowerInvariant() +
                    ";boundary=" + boundary + ";reason=" + outcome.Reason +
                    ";kept=" + (outcome.Decision == null ? 0 : outcome.Decision.Kept.Count) + ".");
        }

        // A closed->open transition is an idle boundary: an observed
        // deliberate spellbook removal retires its saved castings before the
        // first render. A failed fresh read leaves the plan untouched.
        private SpellbookReconciliationOutcome ReconcileSpellbookOnOpen(
            CastingWorkspaceSession session)
        {
            CastingWorkspaceInputs inputs;
            try { inputs = BuildFreshCastingWorkspaceInputs(); }
            catch (Exception exception)
            {
                _log.Error("[KBP-SPELLBOOK-RECONCILE] open read unavailable; plan unchanged.", exception);
                return null;
            }
            SpellbookReconciliationOutcome outcome = session.ReconcileSpellbookRemovals(inputs);
            LogSpellbookReconciliation("open", outcome);
            return outcome;
        }

        // The pure Share Transmutation modifier (everyday-use v1.2 §7,
        // review addendum §3, review F2): ONE registration whose capability
        // facts are the VERIFIED targeting-affecting enhancement snapshots
        // the installed-provider integration produced — feature ownership
        // per caster, that caster's own reservoir identity and per-use
        // cost, AND the exact supported ability/spellbook whitelists the
        // integration verified for that caster. The capability carries the
        // whole exact-source contract (plus its own legal recipients), so
        // the pure modifier can never accept an unrelated self-only source
        // of a caster whose one spell was verified. A casting by any
        // capable caster resolves its OWN reservoir; party order cannot
        // misattribute cost, and an incapable caster is refused honestly.
        // Planning-time only: no live state.
        private static KingmakerBuffPlanner.Planning.ICastingTargetingModifier[]
            ShareModifiersFor(
                KingmakerBuffPlanner.Domain.Providers.PartyProviderSnapshot snapshot,
                System.Collections.Generic.IReadOnlyList<Domain.Planning.CastEnhancementSnapshot> enhancements)
        {
            if (snapshot == null || snapshot.Units.Count == 0 || enhancements == null)
                return new KingmakerBuffPlanner.Planning.ICastingTargetingModifier[0];
            var capabilities = new System.Collections.Generic.List<
                KingmakerBuffPlanner.GameAdapters.ShareCastingModifier.ShareCapability>();
            foreach (Domain.Planning.CastEnhancementSnapshot enhancement in enhancements)
            {
                if (enhancement == null || !enhancement.AffectsTargeting) continue;
                if (!string.Equals(enhancement.SourceBlueprintGuid,
                        Compatibility.BrownFurShareTransmutationProfile.ActivatableGuid,
                        StringComparison.Ordinal)) continue;
                capabilities.Add(
                    new KingmakerBuffPlanner.GameAdapters.ShareCastingModifier.ShareCapability(
                        enhancement.CasterUnitId, enhancement.UsagePoolId,
                        enhancement.UsageUnitsPerCast, enhancement.RemainingUses,
                        enhancement.AbilityWhiteList, enhancement.SpellbookWhiteList,
                        // Verified recipients for this capability: the alive,
                        // friendly party the integration's recipient rule
                        // reaches. Per-capability (not a global list), so a
                        // future per-source recipient contract plugs in here.
                        snapshot.Units
                            .Where(unit => unit.TargetValidation != null &&
                                unit.TargetValidation.Alive && unit.TargetValidation.Friendly)
                            .Select(unit => unit.UnitId),
                        // R579-1: the verified execution identity the
                        // executor arms and strategy resolution sees.
                        enhancement.EnhancementId));
            }
            if (capabilities.Count == 0)
                return new KingmakerBuffPlanner.Planning.ICastingTargetingModifier[0];
            return new KingmakerBuffPlanner.Planning.ICastingTargetingModifier[]
            {
                new KingmakerBuffPlanner.GameAdapters.ShareCastingModifier(capabilities)
            };
        }

        // Resolves (or reuses) the casting-first session for the loaded
        // campaign. Returns null on success, otherwise why none exists.
        private string EnsureCastingSession(out CastingWorkspaceSession session,
            bool refresh = true)
        {
            double discoveryMilliseconds;
            double sessionBindingAndPersistenceMilliseconds;
            return EnsureCastingSession(out session, out discoveryMilliseconds,
                out sessionBindingAndPersistenceMilliseconds, refresh);
        }

        private string EnsureCastingSession(out CastingWorkspaceSession session,
            out double discoveryMilliseconds,
            out double sessionBindingAndPersistenceMilliseconds,
            bool refresh = true)
        {
            session = null;
            discoveryMilliseconds = 0d;
            sessionBindingAndPersistenceMilliseconds = 0d;
            if (refresh)
            {
                long discoveryStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                _session.Refresh();
                discoveryMilliseconds = ElapsedMilliseconds(discoveryStarted);
                _workspaceInputs = null;
            }
            string campaignId = _session.Model == null || _session.Model.Profile == null
                ? null : _session.Model.Profile.CampaignId;
            if (string.IsNullOrEmpty(campaignId))
                return string.IsNullOrEmpty(_session.Status) ? PlannerText.Get("run.root.no.campaign") : _session.Status;
            // Review F1: the transition owner performs the binding change:
            // the outgoing campaign's intent gets a durability attempt, and
            // a failure an explicit reachable recovery owner, before the
            // binding changes. Its file is its own campaign's, never the
            // new one's.
            long sessionStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            string refusal = _castingSessions.Ensure(campaignId, out session);
            sessionBindingAndPersistenceMilliseconds = ElapsedMilliseconds(sessionStarted);
            return refusal;
        }

        private CastingWorkspaceSession CreateCastingSession(string campaignId)
        {
            // Review F1/R579-3: a session whose discard-time flush failed
            // left its latest intent with the recovery store, bound to this
            // exact mod path and campaign. Adoption is TRANSACTIONAL: the
            // new session is constructed with the pending intent and the
            // entry leaves the store only after construction succeeds, so a
            // construction failure leaves the only recoverable copy exactly
            // where the next attempt can find it.
            CastingWorkspaceSession created = _castingSessions == null
                ? new CastingWorkspaceSession(_modPath, campaignId, CreateDispatchBoundary(),
                    _session.Model == null ? null : _session.Model.SourceGroupings(),
                    () => _session.Model == null ? null
                        : new ClassicPlanInMemory(_session.Model.Profile, _session.ClassicPrimarySha256,
                            _session.Model.SourceGroupings()),
                    isRunActive: () => _castingHost != null && _castingHost.IsRunning)
                : _castingSessions.Recovery.Adopt(_modPath, campaignId,
                    pending => new CastingWorkspaceSession(_modPath, campaignId,
                        CreateDispatchBoundary(),
                        _session.Model == null ? null : _session.Model.SourceGroupings(),
                        () => _session.Model == null ? null
                            : new ClassicPlanInMemory(_session.Model.Profile,
                                _session.ClassicPrimarySha256,
                                _session.Model.SourceGroupings()),
                        pending, () => _castingHost != null && _castingHost.IsRunning),
                    () => new CastingWorkspaceSession(_modPath, campaignId, CreateDispatchBoundary(),
                        _session.Model == null ? null : _session.Model.SourceGroupings(),
                        () => _session.Model == null ? null
                            : new ClassicPlanInMemory(_session.Model.Profile,
                                _session.ClassicPrimarySha256,
                                _session.Model.SourceGroupings()),
                        isRunActive: () => _castingHost != null && _castingHost.IsRunning));
            created.RunLog = WriteCastingRunLog;
            created.DiagnosticLog = line => Debug.Log(line);
            return created;
        }

        private void WriteCastingRunLog(IReadOnlyList<string> lines, bool warning)
        {
            foreach (string line in lines) WriteGameLog(line, warning, line);
        }

        // Ordinary play submits through the production boundary; a
        // runtime-test session is locked to an explicit refusal, with one
        // allowance-bound exception (an armed single-use grant approves
        // exactly its routine plan; NativeCastingSessionPolicy).
        private ICastingDispatchBoundary CreateDispatchBoundary()
        {
            if (NativeCastingSessionPolicy.Locked)
                return new AllowanceBoundCastingDispatchBoundary(
                    () => new NativeCastingDispatchBoundary(_castingHost,
                        () => CastingSession == null
                            ? ExecutionProfile.Default()
                            : CastingSession.ExecutionSettings,
                        message => _log.Info("[KBP-CF-RUN] " + message)),
                    () => CastingSession == null
                        ? ExecutionProfile.Default().Mode
                        : CastingSession.ExecutionSettings.Mode);
            return new NativeCastingDispatchBoundary(_castingHost,
                () => CastingSession == null
                    ? ExecutionProfile.Default()
                    : CastingSession.ExecutionSettings,
                message => _log.Info("[KBP-CF-RUN] " + message));
        }

        // The same executors and adapters the classic planner uses: animated
        // native casting in the explicit Animated mode; Instant mode through
        // the hybrid executor in strict mode (WP4: a step without an instant
        // route is refused, never animated). Combat refusal is the enforced
        // policy, not a setting.
        private ICastExecutor CreateCastingExecutor(ExecutionProfile settings)
        {
            if (!string.Equals(settings.Mode, "instant", StringComparison.Ordinal))
                return new AnimatedCastExecutor(new KingmakerAnimatedCastAdapter(),
                    CastingExecutionPolicy.OutOfCombatOnly);
            IEnumerable<CastEnhancementSnapshot> enhancements = _session.Model == null
                ? new CastEnhancementSnapshot[0] : _session.Model.Enhancements;
            var nativeCommand = new HashSet<string>(enhancements
                .Where(value => value != null && value.RequiresNativeCommand)
                .Select(value => value.EnhancementId), StringComparer.Ordinal);
            return new HybridCastExecutor(
                new KingmakerInstantCastAdapter(_log.Info), new KingmakerAnimatedCastAdapter(),
                CastingExecutionPolicy.AllowAnimatedFallback, CastingExecutionPolicy.OutOfCombatOnly,
                step => step.EnhancementIds.Any(nativeCommand.Contains),
                (index, step, animated, route) => _log.Info("[KBP-CF-ROUTE] step=" + index +
                    ";casting=" + step.AssignmentId + ";provider=" + step.Provider.Canonical +
                    ";animated=" + animated + ";" + route + "."),
                strictInstant: true);
        }

        private void OnCastingRunCompleted(CastingRunReport report)
        {
            // The next inputs re-read discovery (spent slots, new effects).
            _workspaceInputs = null;
            CastingWorkspaceSession session = CastingSession;
            string routineId = string.IsNullOrEmpty(report.ScopeRoutineId)
                ? "long" : report.ScopeRoutineId;
            string name = session == null ? routineId : session.RoutineDisplayName(routineId);
            if (session != null) session.RecordRunReport(report);
            LogRunReport(report, session);
            _lastCastingPress[PressKey(session, routineId)] = CastingRunPresentation.Describe(report, name,
                session == null ? (Func<string, string>)null : session.CastingLabel);
            Func<string, string> label = null;
            if (session != null) label = session.CastingLabel;
            QuickExecutionResult quick = CastingRunPresentation.ToQuickResult(report, name, label);
            Action<QuickExecutionResult> pending = _pendingCastingCompletion;
            _pendingCastingCompletion = null;
            try
            {
                if (pending != null) pending(quick);
                else PresentQuickResult(quick);
            }
            catch (Exception exception)
            {
                _log.Error("[KBP-CF-RUN] result presentation failed.", exception);
            }
            if (_controllerRoutines != null)
                _controllerRoutines.ShowResult(ControllerRoutineDetails.Report(report, session));
            // The session emitted the terminal result and named uncast entries.
            // With no session, retain the same fail-soft game-log path.
            if (session == null)
                WriteCastingRunLog(CastingRunPresentation.GameLogLines(report, name, id => id), true);
        }

        // A pre-session failure still reaches the game log with an open editor.
        private void ReportClosedPlannerRefusal(string refusal)
        {
            WriteGameLog(CastingRunPresentation.GameLogRefusal(refusal), true, refusal);
        }

        private void WriteGameLog(string line, bool warning, string detail)
        {
            try
            {
                if (!KingmakerGameLog.Write(line, warning, detail))
                    _log.Info("[KBP-GAMELOG] unavailable;line=" + line);
            }
            catch (Exception exception)
            {
                _log.Error("[KBP-GAMELOG] write failed;line=" + line, exception);
            }
        }

        // HUD routine tooltips in casting-first mode describe the casting
        // plan (not the classic profile): castings in the routine, the run
        // state, the stop gesture, and the last press's result.
        private string CastingFirstRoutineTooltip(string routineId)
        {
            if (!CastingFirstActive) return null;
            string name = char.ToUpperInvariant(routineId[0]) + routineId.Substring(1);
            if (_castingHost != null && _castingHost.IsRunning)
                return (_castingRunHeld
                        ? PlannerText.Get("run.root.waiting")
                        : string.Empty) +
                    (string.Equals(_castingHost.ActiveScopeRoutineId, routineId,
                        StringComparison.Ordinal)
                        ? PlannerText.Get("run.root.stop.active", name)
                        : PlannerText.Get("run.root.stop.other"));
            CastingWorkspaceSession session = CastingSession;
            // Final review B7: a session, or a press result, kept from another
            // campaign never describes the one now loaded.
            string loadedCampaignId = Game.Instance == null || Game.Instance.Player == null
                ? null : Game.Instance.Player.GameId;
            if (session != null && !string.Equals(session.CampaignId, loadedCampaignId,
                    StringComparison.Ordinal))
                session = null;
            // v1.2 §5: the click itself authorizes the routine; the tooltip
            // never recomputes the plan and never describes an acceptance.
            if (session == null)
                return CastingRunPresentation.RoutineTooltip(name, null, null, null);
            name = session.RoutineDisplayName(routineId);
            // The count is of the characters who are here at this moment, and is
            // left out when that cannot be read.
            CurrentPartyPlanView party = session.PartyViewForUnits(KingmakerPartySnapshotBuilder.CurrentUnitIds());
            string last;
            _lastCastingPress.TryGetValue(PressKey(session, routineId), out last);
            return CastingRunPresentation.RoutineTooltip(name, party == null ? (int?)null : party.CountIn(routineId),
                session.ExecutionMode, last, party == null ? 0 : party.HiddenIn(routineId));
        }

        // A press result belongs to the campaign whose session produced it.
        private static string PressKey(CastingWorkspaceSession session, string routineId)
        {
            return (session == null ? string.Empty : session.CampaignId) + "|" + routineId;
        }

        private void LogRunStarted(string routineId, CastingApplyMode mode,
            WorkspaceApplyResult result)
        {
            _log.Info("[KBP-CF-RUN] quick-run submitted;routine=" + routineId + ";mode=" + mode +
                ";dispatch=" + result.Dispatch.Reason +
                ";castings=" + string.Join(",", result.Projection.CastingIds.ToArray()) +
                ";projection=" + result.Projection.ProjectionId +
                ";omissions=" + result.GateDecision.Omissions.Count + ".");
        }

        private void LogRunReport(CastingRunReport report, CastingWorkspaceSession session)
        {
            _log.Info("[KBP-CF-RUN] terminal;run=" + report.RunId + ";routine=" +
                report.ScopeRoutineId + ";mode=" + report.Mode + ";projection=" +
                report.ProjectionId + ";terminal=" + report.TerminalReason +
                ";planned=" + report.Planned + ";submitted=" + report.Submitted +
                ";confirmed=" + report.Confirmed + ";failed=" + report.Failed +
                ";cancelled=" + report.CancelledCastings + ";notProcessed=" + report.NotProcessed +
                ";skipped=" + report.Skipped + ";omitted=" + report.Omitted +
                ";resourcesSpent=" + report.ResourcesSpent +
                ";cleanupFailures=" + string.Join("|", report.CleanupFailures.ToArray()) + ".");
            foreach (CastingOutcomeEntry entry in report.Entries)
                _log.Info("[KBP-CF-RUN] casting;run=" + report.RunId + ";casting=" +
                    entry.CastingId + ";label=" +
                    (session == null ? entry.CastingId : session.CastingLabel(entry.CastingId)) +
                    ";state=" + entry.State + ";planned=" + entry.Planned +
                    ";submitted=" + entry.Submitted + ";spendReported=" + entry.SpendReported +
                    ";nativeUnlimitedPlanned=" + entry.PlannedUnlimited +
                    ";nativeCostPlanned=" + entry.PlannedNativeCost +
                    ";spendInvoked=" + entry.SpendInvoked + ";resourceUseObserved=" + entry.ResourceSpentReported +
                    ";effectObserved=" + entry.EffectObserved +
                    ";settledFailure=" + entry.SettledFailure + ";withheld=" + entry.Withheld +
                    ";free=" + entry.FreeCast + ";detail=" + entry.Detail + ".");
        }

        // WP2B: a failed spellbook handoff lands the player in a usable
        // interface. A window that never closed is still the player's UI. A
        // window that closed while the planner did not become usable gets
        // any half-open planner disposed and the native spellbook reopened
        // through the game's own open contract (IServiceWindowUIHandler,
        // the same event the native HUD and hotkey raise), which restores
        // the planner button with it.
        private void RecoverSpellbookHandoff(SpellbookHandoffRecovery recovery, string failure)
        {
            if (recovery == SpellbookHandoffRecovery.KeepNativeWindow)
            {
                _log.Info("[KBP-SPELLBOOK] recovery: native window still open;failure=" +
                    failure + ".");
                return;
            }
            if (_castingWorkspace != null) CloseCastingWorkspace();
            if (_screen != null && _screen.IsOpen) _screen.Close();
            _log.Info("[KBP-SPELLBOOK] recovery: reopening native spellbook;failure=" +
                failure + ".");
            EventBus.RaiseEvent<IServiceWindowUIHandler>(handler => handler.HandleOpenSpellbook());
        }

        private bool PlayNativeSetupOpenSound()
        {
            if (Game.Instance == null || Game.Instance.UI == null ||
                Game.Instance.UI.Common == null || Game.Instance.UI.Common.UISound == null)
                return false;
            Game.Instance.UI.Common.UISound.Play(UISoundType.CharacterScreenOpen);
            return true;
        }

        internal static bool CanChangePresentation(bool nativeLocaleChanged)
        {
            var root = _instance;
            return root == null || ((root._castingHost == null || !root._castingHost.IsRunning) &&
                (root._session == null || !root._session.IsExecuting) && !root._quickStartPending &&
                (root._castingWorkspace == null || (!nativeLocaleChanged && root._castingWorkspace.CanRefreshLanguage)) &&
                root._controllerRoutines == null && (root._screen == null || !root._screen.IsOpen));
        }

        internal static void LanguageChanged()
        {
            if (_instance == null) return;
            var root = _instance;
            if (root.CastingSession != null) root.CastingSession.InvalidatePresentation();
            if (root._castingWorkspace == null) root._workspaceInputs = null;
            else
            {
                var prior = root._castingWorkspace;
                Component host = root._controllerEditor == null ? (Component)StaticCanvas.Instance : root._controllerHost;
                try { root.ReplaceWorkspaceForLanguage(() => prior.CreateLanguageView(host), prior.RestoreLanguageView); }
                catch (Exception error) { root._log.Error("[KBP-WORKSPACE] Language refresh failed; workspace closed.", error); }
            }
            root._lastCastingPress.Clear();
            if (root._hud != null) root._hud.RefreshNativeTooltipText();
            if (_instance._spellbookEntry != null) _instance._spellbookEntry.Release();
        }

        private void BindControllerWorkspace()
        {
            _controllerEditor.TextRoot = _castingWorkspace.RootObject.transform;
            _controllerEditor.Command = _castingWorkspace.ControllerCommand;
        }

        private void ReplaceWorkspaceForLanguage(Func<CastingWorkspaceScreenView> build,
            Action<CastingWorkspaceScreenView> restorePresentation)
        {
            try
            {
                // Dispose the old navigator before the new one captures the native navigation state.
                _castingWorkspace.Dispose();
                _castingWorkspace = build();
                restorePresentation(_castingWorkspace);
                if (_controllerEditor != null) BindControllerWorkspace();
            }
            catch
            {
                CloseCastingWorkspace();
                throw;
            }
        }

        private void Tick(float deltaTime)
        {
            if (!_enabled) return;
            long rootStartedAt = RuntimePerformanceDiagnostics.BeginOperation();
            _tickCount++;
            if (_controllerRoutines != null)
            {
                _controllerRoutines.Tick();
                if (!_controllerRoutines.IsOpen) _controllerRoutines = null;
            }
            try { TickControllerAuthoring(); }
            catch (Exception exception)
            {
                _log.Error("[KBP-CONTROLLER] authoring transition failed;releasing owned surfaces.", exception);
                CloseCastingWorkspace();
                CloseControllerRoutines();
            }
            // One step of the active casting run per frame (executors yield
            // per frame), only while the world runs and no planner window
            // holds the game; a held run waits, and its deadline counts only
            // running time. The host ends the run on its deadline.
            if (_castingHost != null)
            {
                bool worldRuns = WorldRunsForCasting && _castingWorkspace == null && !_screen.IsOpen;
                _castingRunHeld = _castingHost.IsRunning && !worldRuns;
                _castingWorldClock.Advance(worldRuns, deltaTime);
                if (worldRuns)
                {
                    try { _castingHost.Pump(); }
                    catch (Exception exception)
                    {
                        _log.Error("[KBP-CF-RUN] run pump failed.", exception);
                    }
                }
            }
            try
            {
                if (_spellbookEntry != null) _spellbookEntry.Tick();
                TickWindowHandoff();
                if (_castingWorkspace != null) _castingWorkspace.TickGeometry();
                if (!PlannerImeGuard.Active && Input.GetKeyDown(KeyCode.Escape))
                {
                    if (_controllerEditor != null) _controllerEditor.RequestBack();
                    else TakeEscape("Escape");
                }
                if (_castingWorkspace != null) _castingWorkspace.NoteFrameEnd();
                // The close an accepted Classic run asked for, one frame after
                // the press (never inside the button's own callback).
                if (_closeScreenForClassicRun)
                {
                    _closeScreenForClassicRun = false;
                    if (_screen.LifecycleState != PlannerScreenLifecycleState.Closed)
                    {
                        _screen.Close();
                        _log.Info("[KBP-QUICK] Classic screen closed for the accepted run.");
                    }
                }
                long screenStartedAt = RuntimePerformanceDiagnostics.BeginOperation();
                try { _screen.Tick(); }
                finally
                {
                    RuntimePerformanceDiagnostics.RecordOperation(
                        RuntimePerformanceOperation.ScreenTick, screenStartedAt);
                }
                StaticCanvas canvas = StaticCanvas.Instance;
                UISectionHUDController hudHost = canvas == null ? null : canvas.HUDController;
                int hudHostIdentity = hudHost == null ? 0 : hudHost.GetInstanceID();
                bool hudHostActive = hudHost != null && hudHost.gameObject.activeInHierarchy;
                LogHudHostTransition(hudHostIdentity, hudHostActive);
                HudInstallDispatchDecision installDecision = _hudInstallGate.ObserveHost(
                    hudHostIdentity, hudHostActive);
                if (installDecision == HudInstallDispatchDecision.Dispatch)
                    _log.Info("[KBP-BOOT] HUD installation dispatch requested;reason=" +
                        _hudInstallGate.LastTransition + ";dispatch=" +
                        _hudInstallGate.AttemptCount + ";retryDispatch=" +
                        _hudInstallGate.RetryDispatchCount + ";hud=" +
                        hudHostIdentity + ";active=" + hudHostActive + ".");
                if (installDecision == HudInstallDispatchDecision.Dispatch &&
                    !RuntimePerformanceDiagnostics.SuppressHudDiscovery)
                {
                    DispatchHudInstall(hudHost);
                }
                long hudTickStartedAt = RuntimePerformanceDiagnostics.BeginOperation();
                try
                {
                    HudCandidateTickResult candidateResult = _hud.Tick(hudHost);
                    ObserveHudCandidateResult(candidateResult);
                }
                catch (Exception exception)
                {
                    _hudTickExceptionCount++;
                    _log.Error("[KBP-BOOT] HUD candidate tick failed;owned UI will be " +
                        "disposed and retry re-armed.", exception);
                    try
                    {
                        _hud.RecoverFromFault("candidate-tick-exception");
                    }
                    catch (Exception cleanupException)
                    {
                        _log.Error("[KBP-BOOT] HUD owned-UI fault cleanup also failed;" +
                            "retry remains re-armed.", cleanupException);
                    }
                    ObserveHudCandidateResult(HudCandidateTickResult.Stale);
                }
                finally
                {
                    RuntimePerformanceDiagnostics.RecordOperation(
                        RuntimePerformanceOperation.HudTick, hudTickStartedAt);
                }
                CompleteRuntimeReconstructionWhenReady();
                if (_screen.IsOpen) _runtimeObservedFrames++;
            }
            catch (Exception exception)
            {
                _log.Error("Buff Planner UI update failed.", exception);
                _screen.Close();
            }
            finally
            {
                RuntimePerformanceDiagnostics.RecordOperation(
                    RuntimePerformanceOperation.UiRootTick, rootStartedAt);
            }
        }

        private void DispatchHudInstall(UISectionHUDController hudHost)
        {
            long installStartedAt = RuntimePerformanceDiagnostics.BeginOperation();
            HudInstallAttemptResult result;
            try
            {
                result = _hud.TryInstall(hudHost);
            }
            catch (Exception exception)
            {
                _hudInstallExceptionCount++;
                _log.Error("[KBP-BOOT] scoped HUD installation attempt failed;owned UI " +
                    "will be disposed and bounded retry re-armed.", exception);
                try
                {
                    _hud.RecoverFromFault("scoped-install-exception");
                }
                catch (Exception cleanupException)
                {
                    _log.Error("[KBP-BOOT] HUD owned-UI install cleanup also failed;" +
                        "retry remains re-armed.", cleanupException);
                }
                result = HudInstallAttemptResult.RetryableNotReady;
            }
            finally
            {
                RuntimePerformanceDiagnostics.RecordOperation(
                    RuntimePerformanceOperation.HudInstall, installStartedAt);
            }
            _hudInstallGate.RecordAttemptResult(result);
            _log.Info("[KBP-BOOT] scoped HUD attempt result;result=" + result +
                ";dispatch=" + _hudInstallGate.AttemptCount +
                ";retryDispatch=" + _hudInstallGate.RetryDispatchCount +
                ";hud=" + (hudHost == null ? 0 : hudHost.GetInstanceID()) +
                ";anchor=" + _hud.AnchorInstanceId + ";candidate=" + _hud.RootInstanceId +
                ";state=" + _hudInstallGate.State + ";failure=" + _hud.LastFailure + ".");
            if (result == HudInstallAttemptResult.RetryableNotReady ||
                result == HudInstallAttemptResult.StaleCandidateDisposed)
                LogHudRetryRearmed("attempt-" + result);
        }

        private void ObserveHudCandidateResult(HudCandidateTickResult result)
        {
            if (result == HudCandidateTickResult.None) return;
            HudCandidateTickResult previous = _hudInstallGate.LastCandidateResult;
            _hudInstallGate.RecordCandidateResult(result);
            if (result != HudCandidateTickResult.Pending || previous != result)
                _log.Info("[KBP-BOOT] HUD candidate transition;result=" + result +
                    ";candidate=" + _hud.RootInstanceId + ";anchor=" +
                    _hud.AnchorInstanceId + ";state=" + _hudInstallGate.State +
                    ";validationFrames=" + _hud.CandidateValidationFailures +
                    ";lastValidationFailure=" + _hud.LastValidationFailure + ".");
            if (result == HudCandidateTickResult.Expired ||
                result == HudCandidateTickResult.Stale)
                LogHudRetryRearmed("candidate-" + result);
        }

        private void LogHudHostTransition(int hudHostIdentity, bool hudHostActive)
        {
            if (hudHostIdentity == _lastLoggedHudIdentity &&
                hudHostActive == _lastLoggedHudActive) return;
            int previousIdentity = _lastLoggedHudIdentity == int.MinValue
                ? 0 : _lastLoggedHudIdentity;
            _lastLoggedHudIdentity = hudHostIdentity;
            _lastLoggedHudActive = hudHostActive;
            _log.Info("[KBP-BOOT] " + (hudHostActive
                    ? "active HUD detected" : "active HUD unavailable") +
                ";previous=" + previousIdentity +
                ";current=" + hudHostIdentity + ";active=" + hudHostActive +
                ";suspended=" + _hudInstallGate.IsSuspended + ".");
        }

        private void LogHudRetryRearmed(string reason)
        {
            _log.Info("[KBP-BOOT] HUD retry re-armed;reason=" + reason +
                ";retryArm=" + _hudInstallGate.RetryArmCount +
                ";retryAfterFrames=" + _hudInstallGate.RetryFramesRemaining +
                ";hud=" + _hudInstallGate.HostIdentity +
                ";active=" + _hudInstallGate.HostActive +
                ";state=" + _hudInstallGate.State + ".");
        }

        private void CompleteRuntimeReconstructionWhenReady()
        {
            if (!_runtimeReconstructionPending || !_hud.IsInstalled) return;
            if (!_hud.DispatchRuntimeClick("long")) return;
            _runtimeReconstructionPending = false;
            BeginRuntimeSmoke();
        }

        public void OnAreaBeginUnloading()
        {
            SignalLifecycle("OnAreaBeginUnloading", true);
            // An area change (including loading another save) ends a running
            // routine through its owned terminal; new runs remain possible.
            if (_castingHost != null) _castingHost.Cancel("area-unloading");
            // Last review: a result kept from before is dropped (another save
            // of the same playthrough shares its campaign); the interruption
            // of a running routine, reported next, is kept.
            if (_screen != null) _screen.DiscardUnshownResult();
            EndClassicRun("area-unloading");
            ReleasePlayerUi();
        }

        public void OnAreaDidLoad()
        {
            SignalLifecycle("OnAreaDidLoad", false);
        }

        public void OnAreaScenesLoaded()
        {
            SignalLifecycle("OnAreaScenesLoaded", false);
        }

        public void OnAreaLoadingComplete()
        {
            SignalLifecycle("OnAreaLoadingComplete", false);
        }

        public void OnAreaActivated()
        {
            SignalLifecycle("OnAreaActivated", false);
        }

        private void SignalLifecycle(string name, bool unloading)
        {
            _controllerAreaUnloading = unloading;
            _lifecycleSignalCount++;
            int seen;
            _lifecycleSignalsByName[name] = _lifecycleSignalsByName.TryGetValue(name, out seen) ? seen + 1 : 1;
            if (unloading || !_enabled) SuspendHudInstall(name);
            else RequestHudInstall(name, true);
            _log.Info("[KBP-BOOT] lifecycle callback;name=" + name +
                ";count=" + _lifecycleSignalCount + ";installRequested=" +
                _hudInstallGate.IsRequested + ";suspended=" +
                _hudInstallGate.IsSuspended + ";state=" +
                _hudInstallGate.State + ";mode=" +
                (Game.Instance == null ? "game-null" : Game.Instance.CurrentMode.ToString()) + ".");
        }

        private void RequestHudInstall(string reason, bool resume)
        {
            bool requested = resume
                ? _hudInstallGate.ResumeAndRequest(reason)
                : _hudInstallGate.Request(reason);
            if (!requested) return;
            _log.Info("[KBP-BOOT] HUD installation dispatch requested;reason=" + reason +
                ";request=" + _hudInstallGate.RequestCount +
                ";hud=" + _hudInstallGate.HostIdentity +
                ";active=" + _hudInstallGate.HostActive +
                ";state=" + _hudInstallGate.State + ".");
        }

        private void SuspendHudInstall(string reason)
        {
            if (!_hudInstallGate.Suspend(reason)) return;
            _runtimeReconstructionPending = false;
            _log.Info("[KBP-BOOT] HUD installation suspended;reason=" + reason +
                ";hud=" + _hudInstallGate.HostIdentity +
                ";active=" + _hudInstallGate.HostActive +
                ";state=" + _hudInstallGate.State + ".");
        }

        private void LogUiUnavailable(string reason)
        {
            string exact = string.IsNullOrEmpty(reason) ? "unknown-readiness-failure" : reason;
            _log.Info("Buff Planner UI is unavailable: " + exact);
            _log.Info("[KBP-BOOT] full-screen install failed;reason=" + exact +
                ";retryable=true;plannerHotkeyArmed=true.");
        }

        private void PresentQuickResult(QuickExecutionResult result)
        {
            if (_controllerRoutines != null) _controllerRoutines.ShowResult(result.Message);
            _lastQuickResult = result;
            if (result.RoutineId == "long" && _runtimeFirstLongResult == null)
                _runtimeFirstLongResult = result;
            _runtimeQuickResults[result.RoutineId] = result;
            // Focused re-review: a Classic result is kept for the Classic
            // screen only for this campaign, in Classic mode.
            if (_screen != null && !CastingFirstActive)
                _screen.Present(result, _session.Model == null || _session.Model.Profile == null
                    ? null : _session.Model.Profile.CampaignId);
            _log.Info("Routine UI result: " + result.RoutineId + " " +
                result.Disposition + " " + result.Message);
        }

        private void OnDisable()
        {
            if (_castingHost != null) _castingHost.Shutdown("ui-root-disabled");
            SuspendHudInstall("ui-root-disabled");
            ReleasePlayerUi();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                if (_controllerQuickReturn != null) _controllerQuickReturn.Cancel();
                if (_controllerBookHandoff != null) _controllerBookHandoff.Cancel();
                ReleaseTransition(); CloseControllerRoutines();
                if (_controllerEditor != null) CloseCastingWorkspace();
            }
        }

        private void OnEnable()
        {
            if (_castingHost != null && _enabled && !_disposed) _castingHost.Resume();
        }

        private void OnDestroy()
        {
            ReleaseAll();
            if (_instance == this) _instance = null;
        }

        private void ReleasePlayerUi()
        {
            ReleaseTransition();
            if (_controllerQuickReturn != null) _controllerQuickReturn.Cancel();
            _controllerQuickReturn = null;
            if (_controllerBookHandoff != null) _controllerBookHandoff.Cancel();
            _controllerBookHandoff = null;
            CloseControllerRoutines();
            _closeScreenForClassicRun = false;
            CloseCastingWorkspace();
            if (_screen != null) _screen.Close();
            if (_hud != null) _hud.Dispose();
        }

        private void ReleaseAll()
        {
            if (_disposed) return;
            _disposed = true;
            ReleaseTransition();
            if (_controllerQuickReturn != null) _controllerQuickReturn.Cancel();
            _controllerQuickReturn = null;
            if (_controllerBookHandoff != null) _controllerBookHandoff.Cancel();
            _controllerBookHandoff = null;
            CloseControllerRoutines();
            // End any casting run first, through its owned terminal, while
            // the result can still be logged and presented.
            if (_castingHost != null) _castingHost.Shutdown("root-teardown");
            EndClassicRun("root-teardown");
            StopAllCoroutines();
            CloseCastingWorkspace();
            if (_castingSessions != null)
            {
                // Review F1: teardown goes through the transition owner:
                // flush first; on failure the latest intent is REGISTERED
                // with the process-wide recovery store (a replacement root
                // adopts it through the normal factory), the session object
                // stays held by the owner for the process's remainder, and
                // the failure is logged loudly, never a silent drop.
                _castingSessions.Release("root-teardown");
                _log.Info("[KBP-WORKSPACE] session release at teardown;dirty=" +
                    (_castingSessions.Current == null ? false : _castingSessions.Current.IsDirty) +
                    ";autosave=" + (_castingSessions.Current == null
                        ? "no-session" : _castingSessions.Current.AutosaveStatus) + ".");
            }
            if (_runtimePhysicalProbe != null) _runtimePhysicalProbe.Dispose();
            _runtimePhysicalProbe = null;
            if (_spellbookEntry != null) _spellbookEntry.Release();
            _spellbookEntry = null;
            if (_eventSubscription != null)
            {
                _eventSubscription.Dispose();
                _eventSubscription = null;
                _activeEventSubscriptions--;
                _log.Info("[KBP-BOOT] EventBus unsubscribed;controller=" +
                    gameObject.GetInstanceID() + ".");
            }
            else EventBus.Unsubscribe((object)this);
            if (_screen != null) _screen.Dispose();
            if (_hud != null) _hud.Dispose();
            _screen = null;
            _hud = null;
            _quick = null;
            _log.Info("[KBP-BOOT] controller disposed;instance=" +
                gameObject.GetInstanceID() + ".");
        }
    }

    internal sealed class UiRootDiagnostics
    {
        internal int RootCount;
        internal int RenderedOpenFrames;
        internal int OpenCloseCycles;
        internal int ScreenWidth;
        internal int ScreenHeight;
        internal int HudButtonCount;
        internal int HudListenerCount;
        internal string HudAnchorPath;
        internal string HudRaycastCanvasPath;
        internal string HudButtonOrder;
        internal bool HudRowAboveNativeCluster;
        internal bool HudRowLeftAlignedWithNativeCluster;
        internal bool HudGlyphsCentered;
        internal bool HudHitboxesOwnRaycasts;
        internal int HudUnderlyingNativeActivationCount;
        internal bool HotkeyArmed;
        internal int HotkeyKeydownCount;
        internal string HudObjectEvidence;
        internal int FullScreenRootCount;
        internal bool FullScreenOpaque;
        internal bool FullScreenBlocksRaycasts;
        internal bool GraphicRaycasterPresent;
        internal bool PresentationValid;
        internal string PresentationFailure;
        internal float PresentationCoverage;
        internal bool PresentationOwnsCenterRaycast;
        internal string PresentationDiagnostic;
        internal int PresentationValidatedCount;
        internal int PresentationValidatedOrder;
        internal int InputLeaseAcquiredOrder;
        internal string LifecycleState;
        internal bool PlannerOpen;
        internal bool FullScreenModeActive;
        internal bool SelectionDisabled;
        internal bool EventSystemPresent;
        internal int InputLeaseAcquireCount;
        internal int InputLeaseReleaseCount;
        internal int InputLeaseReleaseCountAfterClose;
        internal int ScreenCreateCount;
        internal int ScreenDestroyCount;
        internal int ScreenDestroyCountAfterClose;
        internal int HudInstallCount;
        internal int HudDestroyCount;
        internal int ReconstructionCount;
        internal bool NativeCampaignUiAvailable;
        internal bool FullScreenModeActiveAfterClose;
        internal bool SelectionDisabledAfterClose;
        internal int PointerEventCount;
        internal int ScrollEventCount;
        internal int DragEventCount;
        internal int LongPointerEventCount;
        internal int LongPointerEnterCount;
        internal int LongListenerCount;
        internal int LongGroupResolvedCount;
        internal int LongPlanRevalidatedCount;
        internal int LongExecutionInvokedCount;
        internal int LongRefusalCount;
        internal int LongResultPresentedCount;
        internal string LongResultMessage;
        internal string SetupTooltip;
        internal string LongTooltip;
        internal int InputPlayerCommandCount;
        internal int InputMovementCommandCount;
        internal int InputAbilityCommandCount;
        internal int InputSelectionEventCount;
        internal int InputAbilityTargetEventCount;
        internal bool InputSelectionUnchanged;
        internal bool InputCameraUnchanged;
        internal bool InputScrollConsumed;
        internal bool InputCancelConsumed;
        internal bool GroupSelectorChanged;
        internal bool PausedBeforeOpen;
        internal bool PausedAfterClose;
        internal bool SelectionDisabledBeforeOpen;
        internal string ModeBeforeOpen;
        internal string ModeAfterClose;
        internal string CatalogEvidence;
        internal int CatalogVisibleViewModels;
        internal int CatalogInstantiatedRows;
        internal int CatalogActiveRows;
        internal int CatalogVisibleRows;
        internal bool CatalogSelectedDetailsBound;
        internal string CatalogBlessEvidence;
        internal int CatalogProviderCount;
        internal int CatalogAggregateAbilityCount;
        internal int CatalogConsolidatedCardCount;
        internal int DirectSelectedTargetCount;
        internal int IndirectCoveredTargetCount;
        internal bool TooltipActive;
        internal bool TooltipInsideScreen;
        internal string TooltipBounds;
        internal int TooltipListenerCount;
        internal int TooltipRaycastGraphicCount;
        internal bool TooltipBlocksRaycasts;
        internal int TooltipNativeTriggerCount;
        internal bool TooltipUsesNativeParchmentPresentation;
        internal int SetupOpenSoundCount;
        internal int PhysicalInputPlayerCommandCount;
        internal int PhysicalInputMovementCommandCount;
        internal int PhysicalInputAbilityCommandCount;
        internal int PhysicalInputSelectionEventCount;
        internal int PhysicalInputAbilityTargetEventCount;
        internal bool PhysicalInputSelectionUnchanged;
        internal bool PhysicalInputCameraUnchanged;
        internal string ImportantResultMessage;
        internal string ShortResultMessage;
        internal string ConfiguredLongResultMessage;
        internal string ConfiguredLongDisposition;
        internal int ConfiguredLongPlanned;
        internal int ConfiguredLongSubmitted;
        internal int ConfiguredLongConfirmed;
    }
}
