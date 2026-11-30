using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace KingmakerBuffPlanner.UI
{
    internal sealed class PlannerUiTheme
    {
        internal const string ParchmentPath = "ServiceWindow/CharacterScreen/BookBackground";
        internal const string HeaderFramePath =
            "ServiceWindow/CharacterScreen/BuffsAndConditions/Label/Background";
        internal const string CardFramePath =
            "ServiceWindow/SpellBook/Container_Book/Book/Image_Book/Container_SpellsLeft/" +
            "Spells_Container/SpellBookItem/Item/BakgroundBorder";
        internal const string CardNamePath =
            "ServiceWindow/SpellBook/Container_Book/Book/Image_Book/Container_SpellsLeft/" +
            "Spells_Container/SpellBookItem/Item/BakgroundFillSpellName";
        internal const string ButtonNormalPath =
            "ServiceWindow/CharacterScreen/LevelBox/Button_LevelUp";
        internal const string ButtonPressedPath =
            "ServiceWindow/SpellBook/Container_Book/BookDescription/SpellBookToggles/" +
            "ClassBookmark/BackgroundMark";
        internal const string ToggleNormalPath =
            "ServiceWindow/Inventory/Stash/Filters/SwitchBar/All";
        internal const string ToggleOnPath =
            "ServiceWindow/Inventory/Stash/Filters/SwitchBar/All/Selected";
        internal const string PortraitFramePath = "Party/Character/Frame";
        internal const string SelectedOrnamentPath = "Party/Character/Highlight";

        internal Font BodyFont;
        internal Font HeaderFont;
        internal Material BodyTextMaterial;
        internal Sprite ParchmentBackgroundSprite;
        internal Sprite NativeFrameSprite;
        internal Sprite NativeCardSprite;
        internal Sprite NativeCardNameSprite;
        internal Sprite NativeButtonNormal;
        internal Sprite NativeButtonPressed;
        internal Sprite NativeToggleOff;
        internal Sprite NativeToggleOn;
        internal Sprite NativePortraitFrame;
        internal Sprite NativeSelectedOrnament;
        internal Color ParchmentBackground = new Color(0.922f, 0.871f, 0.765f, 1f);
        internal Color ParchmentPanel = new Color(0.965f, 0.890f, 0.725f, 0.88f);
        internal Color ParchmentRaised = new Color(0.985f, 0.925f, 0.795f, 0.96f);
        internal Color ServiceSurface = new Color(0.965f, 0.865f, 0.665f, 0.70f);
        internal Color DarkBrownText = new Color(0.16f, 0.14f, 0.11f, 1f);
        internal Color MutedBrownText = new Color(0.38f, 0.26f, 0.16f, 1f);
        // Warm ivory (PlannerButtonPalette.Caption): the light-cream caption it
        // replaces measured 3.0:1 on the lighter stone.
        internal Color ButtonText = new Color(0.980f, 0.955f, 0.870f, 1f);
        internal Color BurgundyPrimary = new Color(0.493f, 0.168f, 0.098f, 1f);
        internal Color GoldAccent = new Color(0.52f, 0.20f, 0.08f, 1f);
        internal Color GreenSuccess = new Color(0.329f, 0.569f, 0.357f, 1f);
        internal Color AmberWarning = new Color(0.82f, 0.62f, 0.20f, 1f);
        internal Color RedFailure = new Color(0.843f, 0.475f, 0.412f, 1f);
        internal Color DisabledGray = new Color(0.547f, 0.547f, 0.547f, 0.8f);
        internal string ResolutionSummary;

        internal static PlannerUiTheme Resolve(Component nativeRoot)
        {
            var theme = new PlannerUiTheme();
            Text nativeText = nativeRoot == null ? null : nativeRoot.GetComponentInChildren<Text>(true);
            theme.BodyFont = nativeText == null || nativeText.font == null
                ? Resources.GetBuiltinResource<Font>("Arial.ttf") : nativeText.font;
            theme.HeaderFont = theme.BodyFont;
            theme.BodyTextMaterial = nativeText == null ? null : nativeText.material;
            if (PlannerChineseFont.Required && PlannerChineseFont.UnityFont != null)
            {
                theme.BodyFont = theme.HeaderFont = PlannerChineseFont.UnityFont;
                theme.BodyTextMaterial = null;
            }
            if (nativeRoot != null)
            {
                Transform root = nativeRoot.transform;
                theme.ParchmentBackgroundSprite = SpriteAt(root, ParchmentPath);
                theme.NativeFrameSprite = SpriteAt(root, HeaderFramePath);
                theme.NativeCardSprite = SpriteAt(root, CardFramePath);
                theme.NativeCardNameSprite = SpriteAt(root, CardNamePath);
                theme.NativeButtonNormal = SpriteAt(root, ButtonNormalPath);
                theme.NativeButtonPressed = SpriteAt(root, ButtonPressedPath);
                theme.NativeToggleOff = SpriteAt(root, ToggleNormalPath);
                theme.NativeToggleOn = SpriteAt(root, ToggleOnPath);
                theme.NativePortraitFrame = SpriteAt(root, PortraitFramePath);
                theme.NativeSelectedOrnament = SpriteAt(root, SelectedOrnamentPath);
            }
            theme.ResolutionSummary = "parchment=" + Name(theme.ParchmentBackgroundSprite) +
                ";frame=" + Name(theme.NativeFrameSprite) + ";card=" +
                Name(theme.NativeCardSprite) + ";cardName=" + Name(theme.NativeCardNameSprite) +
                ";button=" + Name(theme.NativeButtonNormal) + ";pressed=" +
                Name(theme.NativeButtonPressed) + ";toggleOff=" + Name(theme.NativeToggleOff) +
                ";toggleOn=" + Name(theme.NativeToggleOn) + ";portrait=" +
                Name(theme.NativePortraitFrame) + ";selected=" +
                Name(theme.NativeSelectedOrnament) + ";font=" +
                (theme.BodyFont == null ? "missing" : theme.BodyFont.name) + ";textMaterial=" +
                (theme.BodyTextMaterial == null || theme.BodyTextMaterial.shader == null
                    ? "UI/Default" : theme.BodyTextMaterial.shader.name);
            return theme;
        }

        private static Sprite SpriteAt(Transform root, string path)
        {
            Transform transform = root == null ? null : root.Find(path);
            Image image = transform == null ? null : transform.GetComponent<Image>();
            return image == null ? null : image.sprite;
        }

        private static string Name(Sprite sprite)
        {
            return sprite == null ? "fallback" : sprite.name;
        }
    }

    // Marker for the factory's stone action buttons (see CreateButton).
    internal sealed class PlannerActionButton : MonoBehaviour
    {
    }

    // Guarded runtime diagnostics only: restores the rc6 button behaviour
    // (default navigation, donor state sprites on every button, the old
    // light-cream caption and parchment tint), so one scenario can show the
    // owner-reported screen and the corrected one on the same binary with
    // only this switch changed. Production never sets it.
    internal static class PlannerUiReproduction
    {
        internal static bool Rc6ButtonBehaviour { get; set; }
    }

    internal static class KingmakerUiFactory
    {
        internal static RectTransform CreateRect(string name, Transform parent)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)gameObject.transform;
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            return rect;
        }

        internal static Image AddPanel(RectTransform rect, Color color, Sprite sprite = null)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            }
            return image;
        }

        internal static Image AddFramedPanel(
            RectTransform rect,
            Color color,
            Color border,
            float thickness = 1f)
        {
            Image image = AddPanel(rect, color);
            Outline outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = border;
            outline.effectDistance = new Vector2(thickness, -thickness);
            outline.useGraphicAlpha = true;
            return image;
        }

        internal static Text CreateText(
            string name,
            Transform parent,
            PlannerUiTheme theme,
            string value,
            int size,
            TextAnchor alignment)
        {
            RectTransform rect = CreateRect(name, parent);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = theme.BodyFont;
            text.fontSize = size;
            text.resizeTextForBestFit = false;
            text.resizeTextMinSize = size;
            text.resizeTextMaxSize = size;
            if (theme.BodyTextMaterial != null) text.material = theme.BodyTextMaterial;
            text.color = theme.DarkBrownText;
            text.alignment = alignment;
            text.text = value ?? string.Empty;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        internal static Button CreateButton(
            string name,
            Transform parent,
            PlannerUiTheme theme,
            string label,
            UnityAction action)
        {
            RectTransform rect = CreateRect(name, parent);
            bool rc6 = PlannerUiReproduction.Rc6ButtonBehaviour;
            // White base: the state tints of PlannerButtonPalette darken the
            // native stone so the ivory caption reads in every state.
            Image image = AddPanel(rect, rc6 ? theme.ParchmentRaised : Color.white,
                theme.NativeButtonNormal);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            // Marks a stone action button: only these take the native button
            // artwork and palette (portrait tiles and cards keep their own).
            rect.gameObject.AddComponent<PlannerActionButton>();
            if (rc6) ApplyRc6Colors(button, theme);
            else ApplyPalette(button, false);
            OwnPointerHighlight(button);
            if (action != null) button.onClick.AddListener(action);
            Text text = CreateText("Label", rect, theme, label, 17, TextAnchor.MiddleCenter);
            text.color = rc6 ? ToColor(PlannerButtonPalette.PreviousCaption) : theme.ButtonText;
            text.fontStyle = FontStyle.Bold;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = 17;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            if (!rc6)
            {
                // A restrained shadow keeps glyph edges crisp on the stone.
                Shadow shadow = text.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
                shadow.effectDistance = new Vector2(1f, -1f);
            }
            Stretch(text.rectTransform, 5, 5, 1, 1);
            SetButtonLabel(button, label);
            return button;
        }

        // The rc6 button colours, for the guarded reproduction only.
        private static void ApplyRc6Colors(Button button, PlannerUiTheme theme)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.92f, 0.72f, 1f);
            colors.pressedColor = new Color(0.76f, 0.60f, 0.43f, 1f);
            colors.disabledColor = theme.DisabledGray;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (theme.NativeButtonPressed != null)
            {
                SpriteState sprites = button.spriteState;
                sprites.pressedSprite = theme.NativeButtonPressed;
                button.spriteState = sprites;
            }
        }

        // The planner's measured button states (PlannerButtonPalette) as a
        // Unity colour transition on the stone. selected=true is a chosen tab
        // or toggle (burgundy).
        internal static void ApplyPalette(Selectable control, bool selected)
        {
            if (control == null) return;
            control.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = control.colors;
            colors.normalColor = ToColor(selected ? PlannerButtonPalette.SelectedTint : PlannerButtonPalette.NormalTint);
            colors.highlightedColor = ToColor(selected ? PlannerButtonPalette.SelectedHoverTint : PlannerButtonPalette.HoverTint);
            colors.pressedColor = ToColor(PlannerButtonPalette.PressedTint);
            colors.disabledColor = ToColor(PlannerButtonPalette.DisabledTint);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.06f;
            control.colors = colors;
        }

        // Enabled state and caption together: a disabled control keeps a
        // legible, visibly muted caption (the colour transition only reaches
        // the stone).
        internal static void SetInteractable(Button button, bool interactable)
        {
            if (button == null) return;
            button.interactable = interactable;
            Transform child = button.transform.Find("Label");
            Text label = child == null ? null : child.GetComponent<Text>();
            if (label != null)
                label.color = ToColor(interactable ? PlannerButtonPalette.Caption
                    : PlannerButtonPalette.DisabledCaption);
        }

        // The installed Unity UI draws the EventSystem's current selection as
        // Highlighted even after the pointer has left it (Selectable.
        // IsHighlighted ORs in hasSelection), and a pointer press selects any
        // control whose navigation is not None. So a clicked control stays lit
        // while another is hovered: two highlights. Planner controls are
        // pointer-driven and never take the selection, so the one highlight
        // is the control under the pointer.
        internal static void OwnPointerHighlight(Selectable control)
        {
            if (control == null || control is InputField || control is TMPro.TMP_InputField) return;
            if (PlannerUiReproduction.Rc6ButtonBehaviour) return;
            Navigation navigation = control.navigation;
            navigation.mode = Navigation.Mode.None;
            control.navigation = navigation;
        }

        // Applies OwnPointerHighlight to every control under a root (rebuilt
        // rows included); InputFields keep their focus behaviour.
        internal static int OwnPointerHighlights(Transform root)
        {
            if (root == null) return 0;
            int count = 0;
            foreach (Selectable control in root.GetComponentsInChildren<Selectable>(true))
            {
                if (control == null || control is InputField || control is TMPro.TMP_InputField) continue;
                if (control.navigation.mode != Navigation.Mode.None) count++;
                OwnPointerHighlight(control);
            }
            return count;
        }

        internal static Color ToColor(UiRgb value, float alpha = 1f)
        {
            return new Color(value.R, value.G, value.B, alpha);
        }

        internal static Text SetButtonLabel(Button button, string value)
        {
            if (button == null) throw new ArgumentNullException("button");
            Transform child = button.transform.Find("Label");
            Text label = child == null ? null : child.GetComponent<Text>();
            if (label == null) throw new InvalidOperationException("Button label is missing: " + button.name);
            label.text = string.IsNullOrWhiteSpace(value) ? "Unavailable" : value;
            label.enabled = true;
            label.gameObject.SetActive(true);
            label.canvasRenderer.SetAlpha(1f);
            Color color = label.color;
            label.color = new Color(color.r, color.g, color.b, 1f);
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.transform.SetAsLastSibling();
            Stretch(label.rectTransform, 5, 5, 1, 1);
            return label;
        }

        internal static InputField CreateInputField(
            string name,
            Transform parent,
            PlannerUiTheme theme,
            string placeholder)
        {
            RectTransform rect = CreateRect(name, parent);
            AddFramedPanel(rect, theme.ParchmentRaised, theme.GoldAccent);
            Text inputText = CreateText("Text", rect, theme, string.Empty, 17, TextAnchor.MiddleLeft);
            inputText.supportRichText = false;
            Stretch(inputText.rectTransform, 10, 8, 5, 5);
            Text hint = CreateText("Placeholder", rect, theme, placeholder, 17, TextAnchor.MiddleLeft);
            hint.color = theme.MutedBrownText;
            hint.fontStyle = FontStyle.Italic;
            Stretch(hint.rectTransform, 10, 8, 5, 5);
            rect.gameObject.AddComponent<PlannerImeGuard>();
            InputField field = rect.gameObject.AddComponent<InputField>();
            field.textComponent = inputText;
            field.placeholder = hint;
            field.targetGraphic = rect.GetComponent<Image>();
            return field;
        }

        internal static ScrollRect CreateScrollView(
            string name,
            Transform parent,
            PlannerUiTheme theme,
            out RectTransform content,
            float scrollbarWidth = 0f)
        {
            RectTransform root = CreateRect(name, parent);
            AddFramedPanel(root, theme.ParchmentPanel, theme.GoldAccent);
            ScrollRect scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            RectTransform viewport = CreateRect("Viewport", root);
            float rightInset = scrollbarWidth > 0f ? 3f + scrollbarWidth : 3f;
            Stretch(viewport, 3, rightInset, 3, 3);
            Image viewportImage = AddPanel(viewport, Color.white);
            // Mask uses the graphic's alpha-clipped pixels to write its stencil.
            // showMaskGraphic=false already suppresses the visible color, so the
            // stencil source itself must remain opaque.
            viewportImage.color = Color.white;
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.spacing = 4;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            scroll.viewport = viewport;
            scroll.content = content;
            if (scrollbarWidth > 0f)
            {
                scroll.verticalScrollbar = CreateVerticalScrollbar(
                    root, theme, scrollbarWidth);
                scroll.verticalScrollbarVisibility =
                    ScrollRect.ScrollbarVisibility.Permanent;
            }
            return scroll;
        }

        // The scrollbar is intentionally a static visual here: value is synced
        // by the owning ScrollRect and handle size is set by the caller after
        // it sizes the content, so exactly one component drives each property.
        private static Scrollbar CreateVerticalScrollbar(
            RectTransform root, PlannerUiTheme theme, float width)
        {
            RectTransform barRect = CreateRect("VerticalScrollbar", root);
            SetAnchors(barRect, 1f, 0f, 1f, 1f, -(width + 3f), 3f, 3f, 3f);
            Image track = AddPanel(barRect, theme.ParchmentPanel);
            track.raycastTarget = true;
            RectTransform sliding = CreateRect("SlidingArea", barRect);
            Stretch(sliding, 2, 2, 2, 2);
            RectTransform handleRect = CreateRect("Handle", sliding);
            Stretch(handleRect);
            Image handle = AddPanel(handleRect, theme.BurgundyPrimary);
            handle.raycastTarget = true;
            Scrollbar bar = barRect.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.targetGraphic = handle;
            bar.handleRect = handleRect;
            bar.value = 1f;
            return bar;
        }

        internal static void Stretch(RectTransform rect, float left = 0, float right = 0,
            float bottom = 0, float top = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        internal static void SetAnchors(RectTransform rect, float minX, float minY,
            float maxX, float maxY, float left = 0, float right = 0, float bottom = 0, float top = 0)
        {
            rect.anchorMin = new Vector2(minX, minY);
            rect.anchorMax = new Vector2(maxX, maxY);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        internal static LayoutElement AddLayout(RectTransform rect, float height)
        {
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            LayoutElement layout = rect.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = height;
            layout.minHeight = height;
            return layout;
        }

        internal static void DestroyChildren(RectTransform parent)
        {
            for (int index = parent.childCount - 1; index >= 0; index--)
            {
                GameObject child = parent.GetChild(index).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        // Grows an already-built button so its fully styled caption fits
        // without shrinking below the readable size. Called only at rebuild
        // boundaries after a forced layout pass, never per frame; the
        // designed geometry is a floor, so captions can only gain room.
        internal static void FitButtonToCaption(RectTransform rect,
            float designMinimumWidth, float designMinimumHeight)
        {
            if (rect == null) return;
            Button button = rect.GetComponent<Button>();
            Text label = button == null ? null : button.GetComponentInChildren<Text>(true);
            if (label == null) return;
            float requiredWidth = ControlCaptionFit.ResolveExtent(designMinimumWidth,
                ControlCaptionFit.RequiredWidth(label.preferredWidth, 5f));
            float requiredHeight = ControlCaptionFit.ResolveExtent(designMinimumHeight,
                ControlCaptionFit.RequiredHeight(label.preferredHeight, 1f));
            if (requiredWidth > rect.rect.width)
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, requiredWidth);
            if (requiredHeight > rect.rect.height)
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, requiredHeight);
        }

        internal static void ForceLayout(RectTransform root)
        {
            if (root == null) return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(root);
            Canvas.ForceUpdateCanvases();
        }

        // All owned vertical scroll contents are top-anchored. Keep their
        // logical offset through reflow, clamping only to the new extent.
        internal static Dictionary<ScrollRect, float> CaptureScrollOffsets(RectTransform scope)
        {
            var offsets = new Dictionary<ScrollRect, float>();
            foreach (ScrollRect scroll in scope.GetComponentsInChildren<ScrollRect>(false))
                if (scroll.vertical && scroll.content != null && scroll.viewport != null)
                    offsets.Add(scroll, scroll.content.anchoredPosition.y);
            return offsets;
        }

        internal static void RestoreScrollOffsets(Dictionary<ScrollRect, float> offsets)
        {
            foreach (KeyValuePair<ScrollRect, float> entry in offsets)
            {
                ScrollRect scroll = entry.Key;
                if (scroll == null || scroll.content == null || scroll.viewport == null) continue;
                Vector2 position = scroll.content.anchoredPosition;
                float offset = PlannerResolution.ClampScrollOffset(entry.Value, scroll.content.rect.height,
                    scroll.viewport.rect.height);
                if (position.y == offset) continue;
                scroll.content.anchoredPosition = new Vector2(position.x, offset);
                if (offset != entry.Value) scroll.StopMovement();
            }
        }
    }
}
