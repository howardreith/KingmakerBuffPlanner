using System;
using KingmakerBuffPlanner.GameAdapters;
using KingmakerBuffPlanner.Infrastructure;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.RuntimeTesting;
using UnityModManagerNet;
using KingmakerBuffPlanner.UI;
using UnityEngine;

namespace KingmakerBuffPlanner
{
    public static class Main
    {
        private const string DefaultPlannerHotkey = "Ctrl+Shift+B";
        private static ModLog _log;
        private static RuntimeTestHost _runtimeTest;
        private static string _modPath;
        private static ProfileStorage _storage;
        private static bool _enabled;
        // The mod manager's own toggle; the runtime qualification never
        // enables a planner the manager has disabled.
        private static bool _managerEnabled = true;
        private static bool _firstUpdateLogged;
        private static bool _hotkeyArmedLogged;
        private static string _lastSnapshot = "bootstrap-not-loaded";
        private static int _hotkeyKeydownCount;
        private static UnityModManager.ModEntry _modEntry;
        private static PlannerUpdateDriver _updateDriver;
        private static PlannerUpdateFrameGate _updateFrameGate = new PlannerUpdateFrameGate();
        private static string _updateSource = "UMM.OnUpdate";

        internal static bool HotkeyArmed { get { return _hotkeyArmedLogged && _enabled; } }
        internal static int HotkeyKeydownCount { get { return _hotkeyKeydownCount; } }

        private static PlannerLanguageSettings _languageSettings;
        private static string _gameLocale;
        private static GUIStyle _languageButton;
        private static GUIStyle _settingsLabel;

        private static void UpdateLanguage()
        {
            string locale = KingmakerLanguage.Current;
            string language = PlannerLanguage.Resolve(_languageSettings.Language, locale);
            if (language == PlannerText.Language && locale == _gameLocale) return;
            if (!BuffPlannerUiRoot.CanChangePresentation(locale != _gameLocale)) return;
            PlannerText.Language = language;
            _gameLocale = locale;
            PlannerText.NativeChinese = locale == PlannerLanguage.Chinese;
            _modeMessage = string.Empty;
            BuffPlannerUiRoot.LanguageChanged();
        }

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            if (modEntry == null) throw new ArgumentNullException("modEntry");

            _log = new ModLog(modEntry.Logger);
            _modEntry = modEntry;
            PlannerText.Initialize(message => _log.Info("[KBP-TEXT] " + message));
            _languageSettings = UnityModManager.ModSettings.Load<PlannerLanguageSettings>(modEntry) ?? new PlannerLanguageSettings();
            _languageSettings.Language = PlannerLanguage.Normalize(_languageSettings.Language);
            _updateFrameGate = new PlannerUpdateFrameGate();
            _firstUpdateLogged = false;
            _hotkeyArmedLogged = false;
            _log.Info("[KBP-BOOT] Main.Load entered; assembly=" +
                typeof(Main).Assembly.FullName + ";modEntry.Enabled=" + modEntry.Enabled + ".");
            _modPath = modEntry.Path;
            // Before anything can read a plan: a test run never touches the
            // player's own plans (ProfileStorageStart).
            string[] arguments = Environment.GetCommandLineArgs();
            _storage = ProfileStorageStart.Open(arguments, RuntimeTestProtocol.ActivationFlag, _modPath,
                () => Application.persistentDataPath, message => _log.Info(message));
            modEntry.OnToggle = OnToggle;
            modEntry.OnUnload = OnUnload;
            modEntry.OnUpdate = OnUpdate;
            modEntry.OnGUI = OnGui;
            _log.Info("[KBP-BOOT] callbacks assigned;OnToggle=true;OnUpdate=true;" +
                "OnUnload=true;OnGUI=true.");
            try { ControllerRoutineIntegration.Install(_log); }
            catch (Exception exception)
            {
                _log.Error("[KBP-CONTROLLER] integration unavailable;existing mouse entry points remain available.", exception);
            }
            try
            {
                PlannerPointerOwnership.Install(_log);
                _log.Info("[KBP-BOOT] Harmony patch result;required=true;pointerPatchCount=2;" +
                    "targets=PointerController.Tick,CameraRig.GetCameraScrollShiftByMouse;" +
                    "scope=planner-pointer-regions.");
            }
            catch (Exception exception)
            {
                _log.Error("[KBP-BOOT] Harmony pointer ownership install failed;" +
                    "HotkeyArmedByOnUpdate=true;HUDRetryable=true.", exception);
            }
            try
            {
                PlannerHotkey.Install(_log);
                _log.Info("[KBP-HOTKEY] isolation patch result;required=true;" +
                    "plannerHotkey=" + DefaultPlannerHotkey + ".");
            }
            catch (Exception exception)
            {
                _log.Error("[KBP-HOTKEY] native binding isolation install failed;" +
                    "planner opening remains available from the HUD.", exception);
            }
            _runtimeTest = RuntimeTestHost.TryCreate(
                arguments,
                modEntry,
                _storage,
                _log);
            _log.Info("[KBP-BOOT] Main.Load exited;version=" + BuildInfo.Version +
                ";commit=" + BuildInfo.Commit + ";result=true.");
            return true;
        }

        private static bool OnToggle(UnityModManager.ModEntry modEntry, bool value)
        {
            _managerEnabled = value;
            _enabled = value;
            _log.Info("[KBP-BOOT] OnToggle invoked;value=" + value +
                ";modEntry.Enabled=" + (modEntry != null && modEntry.Enabled) + ".");
            // Review M3: disabling the mod must not leave a runtime probe run
            // able to continue on its own; its owner terminates and cleans up.
            if (!value) EndRuntimeTest("mod-disabled");
            BuffPlannerUiRoot.SetEnabled(value);
            if (value) EnsureUpdateDriver();
            return true;
        }

        // Neither a disabled nor an unloaded mod gets another update, so the
        // failed result is written now. Update alone knows whether it may.
        private static void EndRuntimeTest(string reason)
        {
            if (_runtimeTest == null) return;
            try { _runtimeTest.Shutdown(reason); }
            catch (Exception exception) { _log.Error("[KBP-PROBE] shutdown failed:" + reason, exception); }
            // Then it is over: nothing may follow what that result says.
            try { if (_runtimeTest.Update()) _runtimeTest = null; }
            catch (Exception exception) { _log.Error("[KBP-PROBE] shutdown result failed:" + reason, exception); }
        }

        // UMM's UI MonoBehaviour normally dispatches OnUpdate. Some valid
        // installations load mods without ever spawning that UI host; native
        // Harmony callbacks still run, but the planner root would stay absent.
        private static void EnsureUpdateDriver()
        {
            if (_updateDriver != null) return;
            GameObject owner = null;
            try
            {
                owner = new GameObject("KingmakerBuffPlanner.UpdateDriver");
                UnityEngine.Object.DontDestroyOnLoad(owner);
                _updateDriver = owner.AddComponent<PlannerUpdateDriver>();
                _log.Info("[KBP-BOOT] owned update driver installed;instance=" + owner.GetInstanceID() + ".");
            }
            catch (Exception exception)
            {
                if (owner != null) UnityEngine.Object.Destroy(owner);
                _log.Error("[KBP-BOOT] owned update driver unavailable;UMM update remains registered.", exception);
            }
        }

        internal static void OnDriverUpdate(float deltaTime)
        {
            if (_managerEnabled && _modEntry != null)
                PumpUpdate(_modEntry, deltaTime, "owned-driver");
        }

        // The mod manager's toggle as the runtime qualification drives it
        // (batch 3 review B7): the same two effects as OnToggle (the update
        // gate and the root's SetEnabled) without ending the runtime test
        // that drives it. While disabled the planner root is not ticked, as
        // with the manager's toggle (which also stops this mod's update as a
        // whole, and would end the runtime test). It never enables a planner
        // that the mod manager itself has disabled.
        internal static void SetEnabledForRuntime(bool value)
        {
            if (value && !_managerEnabled)
            {
                _log.Info("[KBP-BOOT] runtime toggle;value=True refused: the mod manager disabled the mod.");
                return;
            }
            _enabled = value;
            _log.Info("[KBP-BOOT] runtime toggle;value=" + value + ".");
            BuffPlannerUiRoot.SetEnabled(value);
        }

        private static void OnUpdate(UnityModManager.ModEntry modEntry, float deltaTime)
        {
            PumpUpdate(modEntry, deltaTime, "UMM.OnUpdate");
        }

        private static void PumpUpdate(UnityModManager.ModEntry modEntry, float deltaTime, string source)
        {
            if (!_updateFrameGate.TryEnter(Time.frameCount)) return;
            _updateSource = source;
            RuntimePerformanceDiagnostics.FrameStarted();
            long startedAt = RuntimePerformanceDiagnostics.BeginOperation();
            try
            {
                OnUpdateCore(modEntry, deltaTime);
            }
            finally
            {
                RuntimePerformanceDiagnostics.RecordOperation(
                    RuntimePerformanceOperation.MainUpdate, startedAt);
                RuntimePerformanceDiagnostics.FrameCompleted();
            }
        }

        private static void OnUpdateCore(UnityModManager.ModEntry modEntry, float deltaTime)
        {
            if (!_firstUpdateLogged)
            {
                _firstUpdateLogged = true;
                _log.Info("[KBP-BOOT] OnUpdate first tick;enabled=" + _enabled +
                    ";modEntry.Active=" + (modEntry != null && modEntry.Active) +
                    ";source=" + _updateSource + ".");
            }

            UpdateLanguage();
            bool hotkeyDown = false;
            try
            {
                hotkeyDown = _enabled && PlannerHotkey.GetKeyDown();
                if (_enabled && !_hotkeyArmedLogged)
                {
                    _hotkeyArmedLogged = true;
                    _log.Info("[KBP-BOOT] PlannerHotkey handler armed;binding=" +
                        PlannerHotkey.Binding + ";source=" + _updateSource + ".");
                }
            }
            catch (Exception exception)
            {
                _log.Error("[KBP-BOOT] Planner hotkey polling failed.", exception);
            }

            if (_enabled)
            {
                try
                {
                    BuffPlannerUiRoot.Ensure(_modPath, _storage, _log);
                    if (hotkeyDown)
                    {
                        _hotkeyKeydownCount++;
                        _log.Info("[KBP-BOOT] PlannerHotkey keydown observed;binding=" +
                            PlannerHotkey.Binding + ";source=" + _updateSource + ".");
                        BuffPlannerUiRoot.HandlePlannerHotkey();
                    }
                    BuffPlannerUiRoot.TickOwned(deltaTime);
                }
                catch (Exception exception)
                {
                    _log.Error("[KBP-BOOT] root update failed;planner hotkey remains armed.", exception);
                }
            }

            RuntimeTestHost runtime = _runtimeTest;
            if (runtime == null || !runtime.Update()) return;
            _runtimeTest = null;
            BuffPlannerUiRoot.DestroyOwned();
            ControllerRoutineIntegration.Uninstall();
            PlannerPointerOwnership.Uninstall();
            PlannerHotkey.Uninstall();
        }

        private static string _modeMessage = string.Empty;

        private static void OnGui(UnityModManager.ModEntry modEntry)
        {
            try
            {
                if (_languageButton == null)
                {
                    var font = PlannerChineseFont.UnityFont;
                    _languageButton = new GUIStyle(GUI.skin.button) { font = font };
                    _settingsLabel = new GUIStyle(GUI.skin.label) { font = font, wordWrap = true };
                }
                GUILayout.Label(PlannerText.Get("settings.language"), _settingsLabel);
                GUILayout.BeginHorizontal();
                DrawLanguageOption(PlannerLanguage.Automatic, PlannerText.Get("settings.automatic"));
                DrawLanguageOption(PlannerLanguage.English, "English");
                DrawLanguageOption(PlannerLanguage.Chinese, "简体中文");
                GUILayout.EndHorizontal();
                DrawPlannerMode();
            }
            catch (Exception exception)
            {
                _log.Error("[KBP-MODE] planner mode panel failed.", exception);
            }
            try { DrawStoredPlans(); }
            catch (Exception exception)
            {
                _log.Error("[KBP-STORAGE] saved plans panel failed.", exception);
            }
            try
            {
                _lastSnapshot = BuffPlannerUiRoot.GetSnapshot();
                GUILayout.Label(PlannerText.Get("settings.diagnosticHeading"), _settingsLabel);
                GUILayout.TextArea(_lastSnapshot, GUILayout.MinHeight(100f));
                if (GUILayout.Button(PlannerText.Get("settings.diagnosticLog"), _languageButton))
                    _log.Info("[KBP-BOOT] snapshot;" + _lastSnapshot);
            }
            catch (Exception exception)
            {
                _log.Error("[KBP-BOOT] diagnostics panel failed.", exception);
            }
        }

        // Everyday-use v1.2 §3: the mod settings page is a normal entry
        // point, so it shows the casting-first planner as THE planner - no
        // Classic choice, no "experimental", no acceptance step. A stored
        // explicit classic choice from an earlier version gets one way
        // forward (PlannerSettingsText decides; this only draws it).
        private static void DrawLanguageOption(string value, string caption)
        {
            bool selected = _languageSettings.Language == value;
            if (GUILayout.Toggle(selected, caption, _languageButton) && !selected)
            {
                _languageSettings.Language = value;
                _languageSettings.Save(_modEntry);
            }
        }

        private static void DrawPlannerMode()
        {
            KingmakerBuffPlanner.Persistence.PlannerMode? mode = BuffPlannerUiRoot.SelectedPlannerMode;
            GUILayout.Label(PlannerSettingsText.Heading, _settingsLabel);
            GUILayout.Label(PlannerSettingsText.Describe(mode, PlannerHotkey.Binding), _settingsLabel);
            if (PlannerSettingsText.OffersSwitch(mode) &&
                GUILayout.Button(PlannerSettingsText.SwitchToCastingFirst, _languageButton, GUILayout.ExpandWidth(false)))
                _modeMessage = BuffPlannerUiRoot.TrySetPlannerMode(
                    KingmakerBuffPlanner.Persistence.PlannerMode.CastingFirst) ??
                    PlannerSettingsText.Switched(PlannerHotkey.Binding);
            if (!string.IsNullOrEmpty(_modeMessage)) GUILayout.Label(_modeMessage, _settingsLabel);
        }

        // StoredPlansPanel decides; this only draws it. An action runs in the
        // event of its click, so the layout may change: the page is redrawn.
        private static void DrawStoredPlans()
        {
            StoredPlansPanel panel = BuffPlannerUiRoot.StoredPlans;
            if (panel == null) return;
            if (Event.current.type == EventType.Layout) panel.Show();
            GUILayout.Label(PlannerText.Get("storage.panel.heading"), _settingsLabel);
            if (panel.Current != null) GUILayout.Label(panel.Current, _settingsLabel);
            Action clicked = null;
            if (panel.HasFolders)
            {
                GUILayout.Label(PlannerText.Get("storage.panel.folder", panel.PlansFolder), _settingsLabel);
                GUILayout.BeginHorizontal();
                if (StorageButton(PlannerText.Get("storage.button.plans"))) clicked = () => Application.OpenURL(panel.PlansFolder);
                if (StorageButton(PlannerText.Get("storage.button.import"))) clicked = () => Application.OpenURL(panel.ImportFolder);
                if (panel.OffersChoices && StorageButton(PlannerText.Get("storage.button.look"))) clicked = panel.Look;
                if (panel.OffersChoices && StorageButton(PlannerText.Get("storage.button.new"))) clicked = panel.AskNew;
                if (panel.OffersKeep && StorageButton(PlannerText.Get("storage.button.keep"))) clicked = panel.Keep;
                GUILayout.EndHorizontal();
                foreach (PlanCandidate candidate in panel.Candidates)
                {
                    PlanCandidate offered = candidate;
                    GUILayout.BeginHorizontal();
                    if (StorageButton(PlannerText.Get("storage.button.use"))) clicked = () => panel.Choose(offered);
                    GUILayout.Label(StoredPlansPanel.Describe(candidate), _settingsLabel);
                    GUILayout.EndHorizontal();
                }
            }
            if (panel.Question != null)
            {
                GUILayout.Label(panel.Question, _settingsLabel);
                GUILayout.BeginHorizontal();
                if (StorageButton(PlannerText.Get("storage.button.confirm"))) clicked = () => panel.Confirm();
                if (StorageButton(PlannerText.Get("storage.button.cancel"))) clicked = panel.Cancel;
                GUILayout.EndHorizontal();
            }
            if (!string.IsNullOrEmpty(panel.Message)) GUILayout.Label(panel.Message, _settingsLabel);
            if (clicked == null) return;
            clicked();
            GUIUtility.ExitGUI();
        }

        private static bool StorageButton(string text)
        {
            return GUILayout.Button(text, _languageButton, GUILayout.ExpandWidth(false));
        }

        private static bool OnUnload(UnityModManager.ModEntry modEntry)
        {
            _enabled = false;
            _managerEnabled = false;
            EndRuntimeTest("mod-unload");
            _runtimeTest = null;
            if (_updateDriver != null) UnityEngine.Object.Destroy(_updateDriver.gameObject);
            _updateDriver = null;
            _modEntry = null;
            _languageButton = null;
            _settingsLabel = null;
            BuffPlannerUiRoot.DestroyOwned();
            ControllerRoutineIntegration.Uninstall();
            PlannerPointerOwnership.Uninstall();
            PlannerHotkey.Uninstall();
            _log.Info("[KBP-BOOT] unloaded;disposed=true.");
            return true;
        }
    }

    public sealed class PlannerUpdateDriver : MonoBehaviour
    {
        private void Update() { Main.OnDriverUpdate(Time.deltaTime); }
    }
}
