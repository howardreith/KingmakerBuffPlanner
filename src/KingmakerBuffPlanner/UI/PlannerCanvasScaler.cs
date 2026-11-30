using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace KingmakerBuffPlanner.UI
{
    // One scaler on each independently owned planner canvas. The view samples
    // before settling its layout so the scaler and geometry use the same viewport.
    [DisallowMultipleComponent]
    internal sealed class PlannerCanvasScaler : CanvasScaler
    {
        private readonly PlannerResolution _resolution = new PlannerResolution();
        private Canvas _canvas;

        internal PlannerResolution Resolution { get { return _resolution; } }

        internal static PlannerCanvasScaler Attach(Canvas canvas)
        {
            var scaler = canvas.gameObject.AddComponent<PlannerCanvasScaler>();
            scaler._canvas = canvas;
            scaler.uiScaleMode = ScaleMode.ConstantPixelSize;
            scaler.ObserveViewport();
            return scaler;
        }

        internal bool ObserveViewport()
        {
            Rect pixels = ActivePixels();
            if (!_resolution.Observe(Mathf.RoundToInt(pixels.width), Mathf.RoundToInt(pixels.height)))
                return false;
            scaleFactor = _resolution.Scale;
            // Apply now through CanvasScaler, independent of the order of
            // the planner tick and Unity's CanvasScaler.Update.
            Handle();
            Debug.Log("[KBP-UI-SCALE] " + name + ";pixels=" + _resolution.Width + "x" +
                _resolution.Height + ";canvasScale=" + _canvas.scaleFactor.ToString("0.####", CultureInfo.InvariantCulture));
            return true;
        }

        private Rect ActivePixels()
        {
            int width = Screen.width;
            int height = Screen.height;
            Camera camera = EventCamera;
            return width > 0 && height > 0 && camera != null
                ? camera.pixelRect
                : new Rect(0, 0, width, height);
        }

        private Camera EventCamera
        {
            get { return _canvas.renderMode == RenderMode.ScreenSpaceCamera ? _canvas.worldCamera : null; }
        }

        internal PlannerScalingEvidence Capture()
        {
            var root = (RectTransform)transform;
            var corners = new Vector3[4];
            root.GetWorldCorners(corners);
            Camera camera = EventCamera;
            Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 topRight = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            Rect pixels = ActivePixels();
            int rootOwners = GetComponents<CanvasScaler>().Length;
            return new PlannerScalingEvidence
            {
                PixelWidth = Mathf.RoundToInt(pixels.width),
                PixelHeight = Mathf.RoundToInt(pixels.height),
                RootOwners = rootOwners,
                NestedOwners = GetComponentsInChildren<CanvasScaler>(true).Length - rootOwners,
                AutomaticRootOwner = isActiveAndEnabled && _canvas.isRootCanvas &&
                    uiScaleMode == ScaleMode.ConstantPixelSize,
                PixelPerfect = _canvas.pixelPerfect,
                CanvasScale = _canvas.scaleFactor,
                LogicalWidth = root.rect.width,
                LogicalHeight = root.rect.height,
                ProjectedWidth = topRight.x - bottomLeft.x,
                ProjectedHeight = topRight.y - bottomLeft.y
            };
        }
    }
}
