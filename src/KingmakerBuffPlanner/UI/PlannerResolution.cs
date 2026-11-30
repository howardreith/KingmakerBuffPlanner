using System;
using Newtonsoft.Json;

namespace KingmakerBuffPlanner.UI
{
    internal sealed class PlannerResolution
    {
        internal int Width { get; private set; }
        internal int Height { get; private set; }
        internal float Scale { get; private set; } = 1f;
        internal bool Available { get; private set; }
        internal float LogicalWidth { get { return Width / Scale; } }
        internal float LogicalHeight { get { return Height / Scale; } }

        internal static float ScaleFor(int width, int height)
        {
            return Math.Max(1f, Math.Min(width / 1920f, height / 1080f));
        }

        internal static float ClampScrollOffset(float offset, float contentHeight, float viewportHeight)
        {
            return Math.Max(0f, Math.Min(offset, contentHeight - viewportHeight));
        }

        // Retain the last valid sample, but require a fresh settle on recovery
        // even if the replacement window has exactly the same dimensions.
        internal bool Observe(int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                Available = false;
                return false;
            }
            if (Available && Width == width && Height == height) return false;
            Available = true;
            Width = width;
            Height = height;
            Scale = ScaleFor(width, height);
            return true;
        }
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class PlannerScalingEvidence
    {
        [JsonProperty("schemaVersion")] public int SchemaVersion { get; set; } = 1;
        [JsonProperty("pixelWidth")] public int PixelWidth { get; set; }
        [JsonProperty("pixelHeight")] public int PixelHeight { get; set; }
        [JsonProperty("rootOwners")] public int RootOwners { get; set; }
        [JsonProperty("nestedOwners")] public int NestedOwners { get; set; }
        [JsonProperty("automaticRootOwner")] public bool AutomaticRootOwner { get; set; }
        [JsonProperty("pixelPerfect")] public bool PixelPerfect { get; set; }
        [JsonProperty("canvasScale")] public float CanvasScale { get; set; }
        [JsonProperty("logicalWidth")] public float LogicalWidth { get; set; }
        [JsonProperty("logicalHeight")] public float LogicalHeight { get; set; }
        [JsonProperty("projectedWidth")] public float ProjectedWidth { get; set; }
        [JsonProperty("projectedHeight")] public float ProjectedHeight { get; set; }
        [JsonProperty("valid")]
        public bool Valid
        {
            get
            {
                float expected = PlannerResolution.ScaleFor(PixelWidth, PixelHeight);
                return SchemaVersion == 1 && PixelWidth > 0 && PixelHeight > 0 &&
                    RootOwners == 1 && NestedOwners == 0 && AutomaticRootOwner &&
                    Math.Abs(CanvasScale - expected) < 0.001f &&
                    Math.Abs(LogicalWidth * expected - PixelWidth) <= 2f &&
                    Math.Abs(LogicalHeight * expected - PixelHeight) <= 2f &&
                    Math.Abs(ProjectedWidth - PixelWidth) <= 2f &&
                    Math.Abs(ProjectedHeight - PixelHeight) <= 2f;
            }
        }
    }
}
