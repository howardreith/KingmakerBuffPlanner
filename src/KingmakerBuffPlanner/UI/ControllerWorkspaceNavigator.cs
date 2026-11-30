using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KingmakerBuffPlanner.UI
{
    internal sealed class ControllerControlIdentity : MonoBehaviour
    {
        internal string Key, Region;
        internal Func<string> Explanation;
        internal static void Set(Component control, string key, string region)
        {
            var identity = control.gameObject.AddComponent<ControllerControlIdentity>();
            identity.Key = key; identity.Region = region;
        }
    }

    // Thin Unity presentation bridge. All edits are the existing controls'
    // semantic callbacks; there is no pointer-coordinate or Unity Submit path.
    internal sealed class ControllerWorkspaceNavigator : IDisposable
    {
        private readonly CastingWorkspaceScreenView _workspace;
        private readonly PlannerNativeKit _kit;
        private readonly Transform _root;
        private readonly ControllerWorkspaceFocus _focus = new ControllerWorkspaceFocus();
        private readonly Dictionary<string, RectTransform> _rects = new Dictionary<string, RectTransform>();
        private readonly Action _refreshLayout, _rebuild;
        private readonly Action<bool> _drawFocus;
        private readonly Action<RectTransform> _dismissModal;
        private readonly Vector3[] _corners = new Vector3[4];
        private RectTransform _outline;
        private ScrollRect _readingScroll;
        private ScrollRect _resizeFocusScroll;
        private float _resizeFocusOffset;
        private TMP_Text _hint;
        private RectTransform _modal;
        private ScrollRect _reader;
        private ReaderLayout _readerLayout;
        private ControllerSearchKeyboard _keyboard;
        private TMP_InputField _search;
        private TMP_Text _keyboardText;
        private TMP_Text _keyboardHints;
        private readonly List<Image> _keys = new List<Image>();
        private string _returnKey, _scope, _resourcesOrigin;
        private bool _disposed, _initialFocusPending = true;
        private readonly bool _keyboardPresentation;
        private bool _keyboardFocusActive;
        private UnityEngine.EventSystems.EventSystem _keyboardEvents;
        private bool _priorKeyboardNavigation;
        private static readonly string[] Regions = { "Header", "Routines", "Catalogue", "Casters", "Castings", "Recipients", "Inspector", "Footer", "Resources", "ClearPlan" };

        internal ControllerWorkspaceNavigator(CastingWorkspaceScreenView workspace, PlannerNativeKit kit, bool keyboardPresentation = false)
        {
            _keyboardPresentation = keyboardPresentation;
            _refreshLayout = RefreshLayout; _rebuild = Rebuild; _drawFocus = DrawFocus;
            _dismissModal = DismissModal;
            _workspace = workspace; _kit = kit; _root = workspace.RootObject.transform;
            _hint = kit.Text(_root, "ControllerHints", "", PlannerTextRole.Body, 18, TextAlignmentOptions.MidlineLeft);
            KingmakerUiFactory.SetAnchors(_hint.rectTransform, 0, 0, 1, 0, 28, 28, 0, 0);
            _hint.rectTransform.sizeDelta = new Vector2(_hint.rectTransform.sizeDelta.x, 48);
            _hint.rectTransform.pivot = new Vector2(.5f, 0);
            _hint.rectTransform.anchoredPosition = new Vector2(0, 52);
            RectTransform glyphs = KingmakerUiFactory.CreateRect("MappedControllerHints", _root);
            KingmakerUiFactory.SetAnchors(glyphs, 0, 0, 1, 0);
            glyphs.pivot = new Vector2(.5f, 0); glyphs.sizeDelta = new Vector2(0, 48);
            ControllerRoutineView.Hint(glyphs, _hint, RewiredConsts.Action.Confirm, PlannerText.Get("pad.select"), 20, 4, 150);
            ControllerRoutineView.Hint(glyphs, _hint, RewiredConsts.Action.Decline, PlannerText.Get("pad.back"), 210, 4, 150);
            ControllerRoutineView.Hint(glyphs, _hint, RewiredConsts.Action.Func01, PlannerText.Get("pad.inspect"), 400, 4, 150);
            ControllerRoutineView.Hint(glyphs, _hint, RewiredConsts.Action.LeftUp, PlannerText.Get("pad.routine"), 590, 4, 150);
            ControllerRoutineView.Hint(glyphs, _hint, RewiredConsts.Action.RightUp, PlannerText.Get("pad.routine"), 780, 4, 150);
            if (_keyboardPresentation) { glyphs.gameObject.SetActive(false); _hint.gameObject.SetActive(false); }
            _outline = KingmakerUiFactory.CreateRect("ControllerFocus", _root);
            Image fill = _outline.gameObject.AddComponent<Image>();
            fill.color = new Color(.1f, .8f, 1f, .06f); fill.raycastTarget = false;
            // Keep the focus marker outside rebuilt controls and scroll masks.
            // Opaque border strips do not inherit the translucent fill's alpha.
            _outline.gameObject.layer = _root.gameObject.layer;
            AddFocusBorder("Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -3), Vector2.zero);
            AddFocusBorder("Bottom", Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 3));
            AddFocusBorder("Left", Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(3, 0));
            AddFocusBorder("Right", new Vector2(1, 0), Vector2.one, new Vector2(-3, 0), Vector2.zero);
            Rebuild();
            if (_keyboardPresentation) CaptureKeyboardNavigation(UnityEngine.EventSystems.EventSystem.current);
        }

        private void CaptureKeyboardNavigation(UnityEngine.EventSystems.EventSystem events)
        {
            // Native Submit would also activate the pointer's last selected button.
            _keyboardEvents = events;
            if (events == null) return;
            _priorKeyboardNavigation = events.sendNavigationEvents;
            events.sendNavigationEvents = false;
        }

        private void AddFocusBorder(string name, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform edge = KingmakerUiFactory.CreateRect(name, _outline);
            edge.gameObject.layer = _root.gameObject.layer;
            edge.anchorMin = min; edge.anchorMax = max;
            edge.offsetMin = offsetMin; edge.offsetMax = offsetMax;
            Image image = edge.gameObject.AddComponent<Image>();
            image.color = new Color(.02f, .48f, .72f, 1f); image.raycastTarget = false;
        }

        internal string FocusKey { get { return _focus.Key; } }
        internal bool ModalOpen { get { return _modal != null; } }
        internal void RestoreFocus(string key)
        {
            _resizeFocusScroll = null;
            if (key == null)
            {
                ControllerFocusItem fallback = _focus.Items.FirstOrDefault(i => i.Enabled && i.Region == "Footer") ??
                    _focus.Items.FirstOrDefault(i => i.Enabled);
                key = fallback == null ? null : fallback.Key;
            }
            _focus.Restore(key); DrawFocus(true);
        }
        internal void CycleKeyboardFocus(int direction)
        {
            if (_workspace.NativeDescriptionBlocksWorkspace) return;
            _resizeFocusScroll = null;
            _keyboardFocusActive = true;
            var items = _focus.Items.ToList();
            if (items.Count == 0) return;
            int index = items.FindIndex(i => i.Key == _focus.Key);
            _focus.Restore(items[(index + items.Count + direction) % items.Count].Key);
            _drawFocus(true);
        }
        internal bool KeyboardFocusActive { get { return _keyboardFocusActive; } }
        internal void BeforeRebuild()
        {
            if (_outline != null) _outline.gameObject.SetActive(false);
        }

        internal void NoteFrameEnd()
        {
            if (_disposed || _modal != null || (_keyboardPresentation && !_keyboardFocusActive)) return;
            if (_resizeFocusScroll != null)
            {
                RectTransform focused;
                if (_resizeFocusScroll.content != null &&
                    Mathf.Abs(_resizeFocusOffset - _resizeFocusScroll.content.anchoredPosition.y) < 0.01f &&
                    _focus.Key != null && _rects.TryGetValue(_focus.Key, out focused) &&
                    focused != null && !IsVisible(focused))
                {
                    DrawPaneFocus(_resizeFocusScroll);
                    return;
                }
                _resizeFocusScroll = null;
            }
            // Layout and scroll inertia can move a control without a new input.
            if (_focus.ReadingScrollKey != null)
            {
                if (_readingScroll == null) _focus.ClearReading();
                else
                {
                    RefreshLayout();
                    if (!_focus.KeepVisible(_focus.ReadingScrollKey))
                    { DrawPaneFocus(_readingScroll); return; }
                    _readingScroll = null;
                }
            }
            RectTransform rect;
            if (_focus.Key != null && _rects.TryGetValue(_focus.Key, out rect) && rect != null && !IsVisible(rect))
            {
                RefreshLayout();
                ScrollRect scroll = rect.GetComponentInParent<ScrollRect>();
                if (scroll == null) { DrawFocus(true); return; }
                if (!_focus.KeepVisible(Path(scroll.transform, _root)))
                { _readingScroll = scroll; DrawPaneFocus(scroll); return; }
            }
            DrawFocus(false);
        }

        internal void Rebuild()
        {
            _resizeFocusScroll = null;
            RebuildControls(true);
        }

        internal void ReflowAfterResize(bool graphRebuilt, Action settleAndRestoreScroll)
        {
            // A stretched reader can rewrap the same text into more lines.
            // Update its extent before clamping any saved scroll positions.
            _readerLayout?.Resize();
            settleAndRestoreScroll();
            if (_modal != null) return;
            if (graphRebuilt) RebuildControls(false);
            if (_focus.ReadingScrollKey == null) PreserveClippedFocus();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void PreserveClippedFocus()
        {
            RectTransform focused;
            if (_focus.Key == null || !_rects.TryGetValue(_focus.Key, out focused) ||
                focused == null || IsVisible(focused)) return;
            ScrollRect scroll = focused.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null) return;
            // Preserve the exact focus key and the scroll offset if reflow
            // clips the control. A pane outline stays visible until input.
            _resizeFocusScroll = scroll;
            _resizeFocusOffset = scroll.content.anchoredPosition.y;
        }

        private void RebuildControls(bool reveal)
        {
            if (_disposed || _keyboard != null || _reader != null) return;
            Transform scope = _workspace.ControllerFocusScope;
            string scopeId = _workspace.ClearPlanOpen ? "ClearPlan" : _workspace.ControllerResourcesOpen ? "Resources" : "Workspace";
            bool enteringClear = scopeId == "ClearPlan" && _scope != scopeId;
            if (_scope != scopeId)
            {
                if (scopeId == "Resources") _resourcesOrigin = _focus.Key;
                _focus.ClearReading(); _readingScroll = null;
                _scope = scopeId;
            }
            var targets = new List<ControllerFocusItem>();
            _rects.Clear();
            Canvas.ForceUpdateCanvases();
            foreach (Button button in scope.GetComponentsInChildren<Button>(false))
            {
                if (!button.gameObject.activeInHierarchy || button.name == "Blocker") continue;
                ControllerControlIdentity identity = button.GetComponent<ControllerControlIdentity>();
                string region = scopeId != "Workspace" ? scopeId : identity != null ? identity.Region : Region(button.transform);
                if (region == null) continue;
                string key = identity == null ? Path(button.transform, _root) : identity.Key;
                if (region == "Inspector") key = "inspection/" + _workspace.ControllerEditingKey + "/" + key;
                Button captured = button;
                string details = Details(button);
                RectTransform rect = button.transform as RectTransform;
                if (rect == null) continue;
                _rects[key] = rect;
                var proxy = button.GetComponent<CastingWorkspaceScreenView.RightClickProxy>();
                targets.Add(new ControllerFocusItem(key, region, details, button.isActiveAndEnabled && button.IsInteractable(),
                    () =>
                    {
                        if (captured != null && captured.isActiveAndEnabled && captured.gameObject.activeInHierarchy && captured.IsInteractable()) captured.onClick.Invoke();
                        else ShowText(PlannerText.Get("pad.unavailable"), details);
                    }, null,
                    proxy != null && proxy.OnRightClick != null ? proxy.OnRightClick : (Action)(() => ShowText(PlannerText.Get("pad.details"), details)),
                    BoundsOf(rect), IsVisible(rect), ScrollKey(rect)));
            }
            foreach (TMP_InputField field in scope.GetComponentsInChildren<TMP_InputField>(false))
            {
                if (!field.gameObject.activeInHierarchy) continue;
                TMP_InputField captured = field;
                string key = Path(field.transform, _root);
                RectTransform rect = field.transform as RectTransform;
                if (rect == null) continue;
                _rects[key] = rect;
                targets.Add(new ControllerFocusItem(key, "Catalogue", PlannerText.Get("pad.search"), field.IsInteractable(), () => OpenKeyboard(captured),
                    null, null, BoundsOf(rect), IsVisible(rect), ScrollKey(rect)));
            }
            _focus.Replace(targets.OrderBy(t => Array.IndexOf(Regions, t.Region)));
            if (enteringClear) _focus.Restore("clear/cancel");
            if (scopeId == "Workspace" && _initialFocusPending && _workspace.ControllerInitialFocusKey != null)
            {
                _focus.Restore(_workspace.ControllerInitialFocusKey);
                _initialFocusPending = false;
            }
            if (scopeId == "Workspace" && _resourcesOrigin != null)
            { _focus.Restore(_resourcesOrigin); _resourcesOrigin = null; }
            if (reveal && _focus.ReadingScrollKey != null && _readingScroll != null &&
                Path(_readingScroll.transform, _root) == _focus.ReadingScrollKey)
            {
                RefreshLayout();
                if (!_focus.KeepVisible(_focus.ReadingScrollKey))
                { DrawPaneFocus(_readingScroll); return; }
                _readingScroll = null;
            }
            else if (reveal && _focus.ReadingScrollKey != null)
            { _focus.ClearReading(); _readingScroll = null; }
            DrawFocus(reveal);
        }

        private static string DisplayRegion(string region)
        {
            return !string.IsNullOrEmpty(region) && Array.IndexOf(Regions, region) >= 0
                ? PlannerText.Get("classic.region." + region) : region ?? string.Empty;
        }

        private static string Region(Transform control)
        {
            for (Transform node = control; node != null; node = node.parent)
            {
                if (node.name.StartsWith("Caster.", StringComparison.Ordinal) || node.name.StartsWith("Provider.", StringComparison.Ordinal)) return "Casters";
                if (node.name.StartsWith("Casting.", StringComparison.Ordinal)) return "Castings";
                if (node.name.StartsWith("Target.", StringComparison.Ordinal)) return "Recipients";
                if (node.name == "Catalogue" || node.name == "Inspector" || node.name == "Footer") return node.name;
                if (node.name == "Header") return "Header";
                if (node.name == "RoutineBar") return "Routines";
            }
            return null;
        }

        private static string Path(Transform node, Transform root)
        {
            var names = new List<string>();
            for (; node != null && node != root; node = node.parent) names.Add(Uri.EscapeDataString(node.name));
            names.Reverse(); return string.Join("/", names.ToArray());
        }

        private static string Details(Button button)
        {
            var lines = button.GetComponentsInChildren<TMP_Text>(false).Select(t => t.text).Where(t => !string.IsNullOrEmpty(t)).ToList();
            ControllerControlIdentity identity = button.GetComponent<ControllerControlIdentity>();
            if (identity != null && identity.Explanation != null) lines.Add(identity.Explanation());
            // Options' explanatory siblings remain available on disabled controls.
            Transform parent = button.transform.parent;
            if (parent != null && parent.name == "Content")
                for (int i = button.transform.GetSiblingIndex() + 1; i < parent.childCount; i++)
                {
                    Transform next = parent.GetChild(i);
                    if (!next.gameObject.activeSelf) continue;
                    if (next.GetComponent<Button>() != null || next.name.StartsWith("Section", StringComparison.Ordinal)) break;
                    TMP_Text text = next.GetComponent<TMP_Text>();
                    if (text != null && !string.IsNullOrEmpty(text.text)) lines.Add(text.text);
                }
            return lines.Count == 0 ? button.name : string.Join("\n", lines.ToArray());
        }

        internal void Execute(ControllerWorkspaceCommand command)
        {
            if (_disposed || _workspace.NativeDescriptionBlocksWorkspace) return;
            if (!_workspace.ClearPlanAllowsCommand(command)) return;
            _resizeFocusScroll = null;
            if (_keyboardPresentation) _keyboardFocusActive = true;
            if (_keyboard != null)
            {
                if (command == ControllerWorkspaceCommand.Up) _keyboard.Move(0, -1);
                if (command == ControllerWorkspaceCommand.Down) _keyboard.Move(0, 1);
                if (command == ControllerWorkspaceCommand.Left) _keyboard.Move(-1, 0);
                if (command == ControllerWorkspaceCommand.Right) _keyboard.Move(1, 0);
                if (command == ControllerWorkspaceCommand.Confirm) _keyboard.Confirm();
                if (_keyboard.Finished) FinishKeyboard(); else DrawKeyboard();
                return;
            }
            if (_reader != null)
            {
                if (command == ControllerWorkspaceCommand.Up || command == ControllerWorkspaceCommand.ScrollUp) Scroll(_reader, -1);
                if (command == ControllerWorkspaceCommand.Down || command == ControllerWorkspaceCommand.ScrollDown) Scroll(_reader, 1);
                if (command == ControllerWorkspaceCommand.Confirm) CloseOwnedModal();
                return;
            }
            if (command == ControllerWorkspaceCommand.PreviousRoutine || command == ControllerWorkspaceCommand.NextRoutine)
            {
                _focus.ClearReading(); _readingScroll = null;
                if (!_workspace.ControllerBlockingOverlayOpen) _workspace.ControllerCycleRoutine(command == ControllerWorkspaceCommand.PreviousRoutine ? -1 : 1);
                return;
            }
            _refreshLayout();
            if (command == ControllerWorkspaceCommand.Up || command == ControllerWorkspaceCommand.Down ||
                command == ControllerWorkspaceCommand.Left || command == ControllerWorkspaceCommand.Right)
            { _readingScroll = null; _focus.Move(command); }
            if (command == ControllerWorkspaceCommand.Confirm)
            {
                string unavailable = _focus.Confirm();
                if (_focus.ReadingScrollKey != null) return;
                if (unavailable != null) ShowText(PlannerText.Get("pad.unavailable"), unavailable);
                _rebuild(); return;
            }
            if (command == ControllerWorkspaceCommand.Inspect)
            {
                if (_focus.ReadingScrollKey != null) return;
                ControllerFocusItem focused = _focus.Current;
                if (focused != null && focused.Visible && focused.Inspect != null) focused.Inspect();
                return;
            }
            if (command == ControllerWorkspaceCommand.ScrollUp || command == ControllerWorkspaceCommand.ScrollDown)
            {
                ScrollWorkspace(command == ControllerWorkspaceCommand.ScrollUp ? -1 : 1);
                return;
            }
            _drawFocus(true);
        }

        private void ScrollWorkspace(int direction)
        {
            ScrollRect scroll = _workspace.ControllerResourcesOpen ? _workspace.ControllerResourcesScroll : FocusedScroll();
            Scroll(scroll, direction);
            RefreshLayout();
            string scrollKey = scroll == null ? null : Path(scroll.transform, _root);
            bool visible = scrollKey != null && _focus.KeepVisible(scrollKey);
            // Keep the requested scroll position while text fills the pane.
            // A pane border replaces the hidden button border until a
            // control returns to view; Confirm remains non-actionable.
            _readingScroll = visible ? null : scroll;
            if (_readingScroll != null) DrawPaneFocus(_readingScroll);
            else DrawFocus(false);
        }

        private ScrollRect FocusedScroll()
        {
            RectTransform rect;
            ScrollRect scroll = _focus.Key != null && _rects.TryGetValue(_focus.Key, out rect) && rect != null
                ? rect.GetComponentInParent<ScrollRect>() : null;
            if (scroll != null || _focus.Current == null) return scroll;
            // Search/filter controls belong to the catalogue pane even though
            // they sit above its viewport rather than inside the ScrollRect.
            foreach (ControllerFocusItem item in _focus.Items.Where(item => item.Region == _focus.Current.Region))
                if (_rects.TryGetValue(item.Key, out rect) && rect != null &&
                    (scroll = rect.GetComponentInParent<ScrollRect>()) != null) return scroll;
            return null;
        }

        private string ScrollKey(RectTransform rect)
        {
            ScrollRect scroll = rect == null ? null : rect.GetComponentInParent<ScrollRect>();
            return scroll == null ? null : Path(scroll.transform, _root);
        }

        private void RefreshLayout()
        {
            Canvas.ForceUpdateCanvases();
            foreach (KeyValuePair<string, RectTransform> pair in _rects)
                if (pair.Value != null && pair.Value.gameObject.activeInHierarchy)
                    _focus.UpdateLayout(pair.Key, BoundsOf(pair.Value), IsVisible(pair.Value), ScrollKey(pair.Value));
        }

        private ControllerFocusBounds BoundsOf(RectTransform rect)
        {
            rect.GetWorldCorners(_corners);
            Vector3 first = _root.InverseTransformPoint(_corners[0]);
            float minX = first.x, minY = first.y, maxX = first.x, maxY = first.y;
            for (int index = 1; index < _corners.Length; index++)
            {
                Vector3 point = _root.InverseTransformPoint(_corners[index]);
                minX = Math.Min(minX, point.x); minY = Math.Min(minY, point.y);
                maxX = Math.Max(maxX, point.x); maxY = Math.Max(maxY, point.y);
            }
            return new ControllerFocusBounds(minX, minY, maxX, maxY);
        }

        private bool VisibleBounds(RectTransform target, out ControllerFocusBounds visible)
        {
            visible = BoundsOf(target);
            for (Transform node = target.parent; node != null; node = node.parent)
            {
                RectTransform rect = node as RectTransform;
                Mask mask = node.GetComponent<Mask>();
                RectMask2D rectMask = node.GetComponent<RectMask2D>();
                if (rect != null && (node == _root || (mask != null && mask.isActiveAndEnabled) ||
                    (rectMask != null && rectMask.isActiveAndEnabled)))
                {
                    ControllerFocusBounds clip = BoundsOf(rect);
                    visible = new ControllerFocusBounds(Math.Max(visible.MinX, clip.MinX), Math.Max(visible.MinY, clip.MinY),
                        Math.Min(visible.MaxX, clip.MaxX), Math.Min(visible.MaxY, clip.MaxY));
                }
                if (node == _root) break;
            }
            return visible.MaxX > visible.MinX && visible.MaxY > visible.MinY;
        }

        private bool IsVisible(RectTransform rect)
        {
            ControllerFocusBounds visible;
            if (!VisibleBounds(rect, out visible)) return false;
            ControllerFocusBounds whole = BoundsOf(rect);
            return visible.MaxY - visible.MinY >= Math.Min(24f, (whole.MaxY - whole.MinY) * .5f) &&
                visible.MaxX - visible.MinX >= Math.Min(24f, (whole.MaxX - whole.MinX) * .5f);
        }

        private static void Scroll(ScrollRect scroll, int direction)
        {
            if (scroll == null || scroll.viewport == null || scroll.content == null) return;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = ControllerResultScroll.Next(scroll.verticalNormalizedPosition,
                scroll.content.rect.height, scroll.viewport.rect.height, direction);
        }

        private void DrawFocus(bool reveal)
        {
            if (_disposed || _outline == null || _modal != null) return;
            if (_keyboardPresentation && !_keyboardFocusActive) { _outline.gameObject.SetActive(false); return; }
            if (_focus.ReadingScrollKey != null && _readingScroll != null)
            { DrawPaneFocus(_readingScroll); return; }
            RectTransform rect;
            if (_focus.Key == null || !_rects.TryGetValue(_focus.Key, out rect) || rect == null)
            { _outline.gameObject.SetActive(false); return; }
            if (reveal) Reveal(rect);
            if (!PlaceOutline(rect)) return;
            ControllerFocusItem current = _focus.Current;
            string caption = current == null ? "" : current.Caption.Split('\n')[0];
            _hint.text = PlannerText.Get("pad.focus.keys", current == null ? "" : DisplayRegion(current.Region) + " > ", caption);
        }

        private void DrawPaneFocus(ScrollRect scroll)
        {
            if (_disposed || _outline == null || _modal != null) return;
            if (scroll == null || scroll.viewport == null || !PlaceOutline(scroll.viewport))
            { _outline.gameObject.SetActive(false); return; }
            ControllerFocusItem current = _focus.Current;
            _hint.text = PlannerText.Get("pad.scroll.keys", current == null ? "" : current.Region + " > ");
        }

        private bool PlaceOutline(RectTransform rect)
        {
            ControllerFocusBounds visible;
            if (!VisibleBounds(rect, out visible))
            { _outline.gameObject.SetActive(false); return false; }
            // Root ownership avoids stale mask culling and destruction when a
            // focused catalogue/inspector row is rebuilt. Clip explicitly so
            // the marker can never paint over another pane.
            _outline.gameObject.SetActive(true);
            _outline.anchorMin = _outline.anchorMax = ((RectTransform)_root).pivot;
            _outline.pivot = new Vector2(.5f, .5f);
            _outline.anchoredPosition = new Vector2(visible.CenterX, visible.CenterY);
            _outline.sizeDelta = new Vector2(visible.MaxX - visible.MinX, visible.MaxY - visible.MinY);
            _outline.SetAsLastSibling();
            return true;
        }

        private static void Reveal(RectTransform target)
        {
            ScrollRect scroll = target.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null || scroll.viewport == null) return;
            scroll.StopMovement();
            Canvas.ForceUpdateCanvases();
            Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, target);
            Rect v = scroll.viewport.rect;
            float dy = b.max.y > v.yMax ? b.max.y - v.yMax : b.min.y < v.yMin ? b.min.y - v.yMin : 0;
            Vector2 p = scroll.content.anchoredPosition; p.y -= dy; scroll.content.anchoredPosition = p;
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition);
        }

        private RectTransform CreateModal(string title)
        {
            _returnKey = _focus.Key;
            _outline.SetParent(_root, false); _outline.gameObject.SetActive(false);
            RectTransform backdrop = KingmakerUiFactory.CreateRect("ControllerModal", _root);
            KingmakerUiFactory.Stretch(backdrop);
            KingmakerUiFactory.AddPanel(backdrop, new Color(0, 0, 0, .75f));
            RectTransform panel = KingmakerUiFactory.CreateRect("Paper", backdrop);
            KingmakerUiFactory.SetAnchors(panel, .12f, .12f, .88f, .88f);
            KingmakerUiFactory.AddPanel(panel, new Color(.94f, .89f, .77f, 1));
            _kit.Frame(panel, "common_frame", Color.white);
            TMP_Text heading = _kit.Text(panel, "Title", title, PlannerTextRole.Title, 26);
            KingmakerUiFactory.SetAnchors(heading.rectTransform, 0, 1, 1, 1, 24, 24, 0, 0);
            heading.rectTransform.pivot = new Vector2(.5f, 1); heading.rectTransform.sizeDelta = new Vector2(heading.rectTransform.sizeDelta.x, 48);
            _modal = backdrop; backdrop.SetAsLastSibling();
            // Review P2: the workspace tooltip of the control behind this
            // dialog must not stay (or be re-raised) above it.
            if (_workspace != null) _workspace.NavigatorModalOpened();
            return panel;
        }

        internal void ShowText(string title, string text)
        {
            if (_disposed || _modal != null) return;
            RectTransform panel = CreateModal(title);
            RectTransform viewport = KingmakerUiFactory.CreateRect("Viewport", panel);
            KingmakerUiFactory.Stretch(viewport, 24, 24, 68, 62);
            viewport.gameObject.AddComponent<RectMask2D>();
            _reader = viewport.gameObject.AddComponent<ScrollRect>();
            _reader.horizontal = false; _reader.movementType = ScrollRect.MovementType.Clamped;
            _reader.viewport = viewport;
            TMP_Text body = _kit.Text(viewport, "Body", text ?? PlannerText.Get("pad.no.details"), PlannerTextRole.Body, 20);
            RectTransform content = body.rectTransform;
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = Vector2.zero;
            _reader.content = content;
            _readerLayout = new ReaderLayout(() => viewport.rect.size,
                width => body.GetPreferredValues(body.text, width, 0f).y,
                height => content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height));
            Canvas.ForceUpdateCanvases();
            _readerLayout.Resize();
            _reader.verticalNormalizedPosition = 1;
            TMP_Text footer = _kit.Text(panel, "Hints", PlannerText.Get("pad.details.keys"), PlannerTextRole.Body, 18);
            KingmakerUiFactory.SetAnchors(footer.rectTransform, 0, 0, 1, 0, 24, 24, 0, 0);
            footer.rectTransform.pivot = new Vector2(.5f, 0); footer.rectTransform.sizeDelta = new Vector2(footer.rectTransform.sizeDelta.x, 48);
        }

        private void OpenKeyboard(TMP_InputField field)
        {
            if (_modal != null) return;
            // Optional pointer typing must not remain an underlying focused
            // field while controller Back belongs to this keyboard modal.
            if (field.isFocused) field.DeactivateInputField();
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            _search = field; _keyboard = new ControllerSearchKeyboard(field.text);
            RectTransform panel = CreateModal(PlannerText.Get("pad.search.title"));
            _keyboardText = _kit.Text(panel, "Draft", _keyboard.Draft, PlannerTextRole.Strong, 24);
            KingmakerUiFactory.SetAnchors(_keyboardText.rectTransform, 0, .78f, 1, .88f, 24, 24, 0, 0);
            _keyboardHints = _kit.Text(panel, "Hints", "", PlannerTextRole.Body, 18);
            KingmakerUiFactory.SetAnchors(_keyboardHints.rectTransform, 0, 0, 1, .10f, 24, 24, 0, 0);
            for (int index = 0; index < ControllerSearchKeyboard.Keys.Length; index++)
            {
                RectTransform cell = KingmakerUiFactory.CreateRect("Key." + ControllerSearchKeyboard.Keys[index], panel);
                int col = index % ControllerSearchKeyboard.Columns, row = index / ControllerSearchKeyboard.Columns;
                KingmakerUiFactory.SetAnchors(cell, .04f + col * .115f, .65f - row * .105f, .145f + col * .115f, .74f - row * .105f);
                Image fill = KingmakerUiFactory.AddPanel(cell, Color.white); _keys.Add(fill);
                TMP_Text caption = _kit.Text(cell, "Caption", ControllerSearchKeyboard.Caption(index), PlannerTextRole.Body, 20, TextAlignmentOptions.Center);
                KingmakerUiFactory.Stretch(caption.rectTransform, 2, 2, 2, 2);
            }
            DrawKeyboard();
        }

        private void DrawKeyboard()
        {
            _keyboardText.text = _keyboard.Draft + "_";
            for (int i = 0; i < _keys.Count; i++) _keys[i].color = i == _keyboard.Focus ? new Color(.45f, .75f, 1, 1) : new Color(.84f, .77f, .61f, 1);
            _hint.text = PlannerText.Get("pad.keyboard.keys", ControllerSearchKeyboard.Caption(_keyboard.Focus));
            _keyboardHints.text = _hint.text;
        }

        private void FinishKeyboard()
        {
            bool accept = _keyboard.Accepted; string draft = _keyboard.Draft; TMP_InputField field = _search;
            CloseOwnedModal();
            if (accept && field != null) field.text = draft;
            Rebuild();
        }

        internal bool CloseOwnedModal()
        {
            if (_modal == null) return false;
            _dismissModal(_modal);
            _modal = null; _reader = null; _readerLayout = null; _keyboard = null; _search = null; _keys.Clear();
            _rebuild(); _focus.Restore(_returnKey); _returnKey = null; _drawFocus(true);
            return true;
        }

        private static void DismissModal(RectTransform modal)
        {
            modal.gameObject.SetActive(false);
            DestroyControl(modal);
        }

        private sealed class ReaderLayout
        {
            private readonly Func<Vector2> _viewportSize;
            private readonly Func<float, float> _measureText;
            private readonly Action<float> _setContentHeight;

            internal ReaderLayout(Func<Vector2> viewportSize, Func<float, float> measureText,
                Action<float> setContentHeight)
            {
                _viewportSize = viewportSize;
                _measureText = measureText;
                _setContentHeight = setContentHeight;
            }

            internal void Resize()
            {
                Vector2 viewport = _viewportSize();
                if (viewport.x <= 0f || viewport.y <= 0f) return;
                _setContentHeight(Math.Max(viewport.y, _measureText(viewport.x) + 16f));
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_keyboardEvents != null) _keyboardEvents.sendNavigationEvents = _priorKeyboardNavigation;
            if (_modal != null) DestroyControl(_modal);
            if (_outline != null) DestroyControl(_outline);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void DestroyControl(RectTransform control)
        {
            UnityEngine.Object.Destroy(control.gameObject);
        }
    }
}
