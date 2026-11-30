using System;
using System.Linq;
using System.Reflection;
using KingmakerBuffPlanner.RuntimeTesting;
using KingmakerBuffPlanner.UI;
using UnityEngine;

namespace KingmakerBuffPlanner.Tests
{
    internal static partial class Program
    {
        private static void RunPlannerResolutionTests(string root)
        {
            Run("ui-resolution-scaling-uses-both-dimensions-no-downscale-or-ceiling", TestPlannerScaleTable);
            Run("ui-resolution-scaling-reopens-and-recovers-without-idle-reflow-or-drift", TestPlannerResolutionChanges);
            Run("ui-resolution-scaling-header-and-graph-fallback-use-logical-lane-insets", TestWorkspaceResizeGeometry);
            Run("ui-resolution-scaling-paper-keeps-logical-density-and-fallback-transforms", TestScaledParchment);
            Run("ui-resolution-scaling-scroll-offset-survives-and-clamps-to-new-extent", TestResizeScrollOffset);
            Run("ui-resolution-scaling-rendering-evidence-rejects-bad-root-and-nested-ownership", TestPlannerScalingEvidence);
            Run("ui-resolution-scaling-workspace-record-requires-observations-on-new-schema", TestScaledNativeRecord);
            Run("ui-resolution-scaling-clipped-controller-focus-cannot-inspect", () => TestResizeClippedFocus(root));
            Run("ui-resolution-scaling-controller-reader-rewraps-open-description", () => TestResizeOpenControllerReader(root));
        }

        private static void TestPlannerScaleTable()
        {
            var cases = new[]
            {
                Tuple.Create(1280, 720, 1f), Tuple.Create(1920, 1080, 1f),
                Tuple.Create(1920, 1200, 1f), Tuple.Create(2560, 1440, 4f / 3f),
                Tuple.Create(3440, 1440, 4f / 3f), Tuple.Create(3840, 2160, 2f),
                Tuple.Create(3440, 900, 1f), Tuple.Create(2160, 3840, 1.125f),
                Tuple.Create(2880, 1800, 1.5f), Tuple.Create(7680, 4320, 4f)
            };
            foreach (var sample in cases)
                Expect(Near(PlannerResolution.ScaleFor(sample.Item1, sample.Item2), sample.Item3),
                    "wrong scale for " + sample.Item1 + "x" + sample.Item2);
        }

        private static void TestPlannerResolutionChanges()
        {
            var workspace = new PlannerResolution();
            Expect(!workspace.Observe(0, 0) && !workspace.Available && workspace.Scale == 1f,
                "unavailable window must defer geometry with a safe initial scale");
            Expect(workspace.Observe(1920, 1080) && workspace.Observe(3840, 2160) &&
                Near(workspace.LogicalWidth, 1920f) && Near(workspace.LogicalHeight, 1080f),
                "same-aspect resize must be observed even with identical logical size");
            for (int i = 0; i < 4; i++)
            {
                Expect(!workspace.Observe(3840, 2160), "idle frame requested a refresh");
                Expect(!workspace.Observe(3840, 0) && !workspace.Available && workspace.Scale == 2f,
                    "temporarily invalid dimensions lost scale");
                Expect(workspace.Observe(3840, 2160) && workspace.Available && workspace.Scale == 2f,
                    "same-size recovery did not settle");
                Expect(workspace.Observe(3440, 1440) && Near(workspace.LogicalWidth, 2580f) &&
                    workspace.Observe(3840, 2160) && Near(workspace.LogicalWidth, 1920f),
                    "aspect changes drifted or failed to settle");
            }
            var reopened = new PlannerResolution();
            Expect(reopened.Observe(1920, 1200) && reopened.Scale == 1f && workspace.Scale == 2f,
                "a new root inherited the previous root's dimensions or mutated it");
        }

        private static void TestWorkspaceResizeGeometry()
        {
            var resolution = new PlannerResolution();
            resolution.Observe(3840, 2160);
            float width = resolution.LogicalWidth, height = resolution.LogicalHeight;
            Expect(Near(WorkspaceFooterLayout.FrameHeight(height, false), 996f) &&
                Near(WorkspaceFooterLayout.FrameHeight(height, true), 944f),
                "header fallback used physical units or the wrong controller frame inset");
            Expect(Near(WorkspaceFooterLayout.GraphViewportWidth(width, false), 1045.04f) &&
                Near(WorkspaceFooterLayout.GraphViewportWidth(width, true), 917.744f) &&
                Near(WorkspaceFooterLayout.GraphViewportHeight(height, false), 699.42f) &&
                Near(WorkspaceFooterLayout.GraphViewportHeight(height, true), 652.88f),
                "graph fallback did not match the settled frame, lane and viewport geometry");
            resolution.Observe(3440, 1440);
            Expect(WorkspaceFooterLayout.GraphViewportWidth(resolution.LogicalWidth, false) > 1400f &&
                Near(WorkspaceFooterLayout.GraphViewportHeight(resolution.LogicalHeight, false), 699.42f),
                "ultrawide lost its additional logical width");
        }

        private static void TestScaledParchment()
        {
            var resolution = new PlannerResolution();
            var outsets = new ParchmentInsets(20f, 20f, 20f, 20f);
            foreach (int height in new[] { 1080, 1440, 2160 })
            {
                resolution.Observe(height * 16 / 9, height);
                ParchmentSheetGeometry sheet = ParchmentSheetGeometry.For(
                    ParchmentSurfaces.FrameSheetUnitsPerTexel, resolution.LogicalHeight, 100f);
                Expect(sheet.Valid && Near(sheet.Borders.Left, 60f) &&
                    Near(sheet.Borders.Left * resolution.Scale, 60f * height / 1080f) &&
                    Near(sheet.Scaled(outsets).Left, 20f) && Near(sheet.SpritePixelsPerUnit, 200f),
                    "native paper density or border outsets applied the resolution scale twice");
                ParchmentLayerGeometry scroll = ParchmentLayerGeometry.For(NativeSpriteContract.ScrollPaper, 100f);
                Expect(scroll.Valid && Near(scroll.Scale, 0.5f) &&
                    Near((scroll.AnchorMax - scroll.AnchorMin) * scroll.Scale, 1f),
                    "fallback scroll paper lost its intentional transform");
            }
            resolution.Observe(1920, 1200);
            Expect(Near(ParchmentSheetGeometry.For(0.5f, resolution.LogicalHeight, 100f).Borders.Left,
                60f * 1200f / 1080f), "1x owner window lost its existing paper treatment");
        }

        private static void TestResizeScrollOffset()
        {
            Expect(Near(PlannerResolution.ClampScrollOffset(140f, 800f, 350f), 140f) &&
                Near(PlannerResolution.ClampScrollOffset(140f, 400f, 300f), 100f) &&
                Near(PlannerResolution.ClampScrollOffset(140f, 300f, 400f), 0f),
                "a resize reset or proportionally moved the content instead of clamping the old offset");
        }

        private static PlannerScalingEvidence FractionalScalingEvidence()
        {
            return new PlannerScalingEvidence
            {
                PixelWidth = 3440, PixelHeight = 1440, RootOwners = 1, NestedOwners = 0,
                AutomaticRootOwner = true, CanvasScale = 4f / 3f, PixelPerfect = true,
                LogicalWidth = 2580, LogicalHeight = 1080, ProjectedWidth = 3440, ProjectedHeight = 1440
            };
        }

        private static void TestPlannerScalingEvidence()
        {
            Expect(FractionalScalingEvidence().Valid, "valid fractional-scale rendering was rejected");
            foreach (var defect in new Action<PlannerScalingEvidence>[]
            {
                value => value.CanvasScale = 1f,
                value => value.CanvasScale = 2f,
                value => value.RootOwners = 0,
                value => value.RootOwners = 2,
                value => value.NestedOwners = 1,
                value => value.AutomaticRootOwner = false,
                value => value.LogicalWidth = 3440,
                value => value.ProjectedWidth = 6880,
                value => value.PixelHeight = 0,
                value => value.CanvasScale = float.NaN
            })
            {
                PlannerScalingEvidence evidence = FractionalScalingEvidence();
                defect(evidence);
                Expect(!evidence.Valid, "render diagnostics admitted invalid geometry or scaling ownership");
            }
        }

        private static void TestScaledNativeRecord()
        {
            NativeUiRecord record = CapturedNativeUiRecord(NativeUiRecord.FactsStage);
            record.SchemaVersion = 10;
            Expect(!record.Violations().Contains("planner-resolution-scaling"), "historical schema was reinterpreted");
            record.SchemaVersion = 11;
            Expect(record.Violations().Contains("planner-resolution-scaling"), "current evidence omitted the scaler");
            record.PlannerScaling = FractionalScalingEvidence();
            Expect(record.Violations().Count == 0, "native workspace record rejected valid scaling");
            record.PlannerScaling.NestedOwners = 1;
            Expect(record.Violations().Contains("planner-resolution-scaling"), "workspace evidence accepted nested scaling");
        }

        private static void TestResizeClippedFocus(string root)
        {
            var fixture = new DescriptionViewFixture(root, "resize-controller-focus");
            Assembly product = fixture.Product;
            Type itemType = product.GetType("KingmakerBuffPlanner.UI.ControllerFocusItem", true);
            Type boundsType = product.GetType("KingmakerBuffPlanner.UI.ControllerFocusBounds", true);
            Type commandType = product.GetType("KingmakerBuffPlanner.UI.ControllerWorkspaceCommand", true);
            object bounds = Activator.CreateInstance(boundsType, ViewInputMembers, null,
                new object[] { 0f, 0f, 100f, 40f }, null);
            int descriptions = 0;
            var items = Array.CreateInstance(itemType, 1);
            items.SetValue(Activator.CreateInstance(itemType, ViewInputMembers, null,
                new object[] { "offscreen-casting", "Graph", "Casting", true, (Action)(() => { }),
                    null, (Action)(() => descriptions++), bounds, false, "graph-scroll" }, null), 0);
            ViewInputCall(fixture.Focus, "Replace", new object[] { items });
            object inspect = Enum.Parse(commandType, "Inspect");
            ViewInputCall(fixture.Navigator, "Execute", inspect);
            Expect(fixture.FocusKey == "offscreen-casting" && descriptions == 0,
                "an offscreen focus opened a native description");
            ViewInputCall(fixture.Focus, "UpdateLayout", "offscreen-casting", bounds, true, "graph-scroll");
            ViewInputCall(fixture.Navigator, "Execute", inspect);
            Expect(descriptions == 1, "visible focus could not open its description after reflow");
        }

        private static void TestResizeOpenControllerReader(string root)
        {
            var fixture = new DescriptionViewFixture(root, "resize-open-reader");
            object navigator = fixture.Navigator;
            Type navigatorType = navigator.GetType();
            var resolution = new PlannerResolution();
            Func<Vector2> viewportSize = () => new Vector2(
                resolution.LogicalWidth * .76f - 48f, resolution.LogicalHeight * .76f - 130f);
            string description = string.Join(" ", Enumerable.Repeat("protective enhancement", 400)) +
                "\nThe final sentence belongs inside the scrollable area.";

            // Stand in for TMP's width-dependent measurement and writes to
            // the RectTransform. The actual navigator runs the resize and close paths.
            Func<float, float> measureText = width =>
            {
                int lines = 0;
                foreach (string paragraph in description.Split('\n'))
                {
                    lines++;
                    float used = 0f;
                    foreach (string word in paragraph.Split(' '))
                    {
                        float wordWidth = word.Length * 10f;
                        if (used > 0f && used + wordWidth > width)
                        {
                            lines++;
                            used = 0f;
                        }
                        used += wordWidth + 10f;
                    }
                }
                return lines * 24f;
            };
            float contentHeight = 0f, scrollOffset = 200f;
            Type layoutType = navigatorType.GetNestedType("ReaderLayout", BindingFlags.NonPublic);
            object layout = Activator.CreateInstance(layoutType, ViewInputMembers, null,
                new object[] { viewportSize, measureText, (Action<float>)(value => contentHeight = value) }, null);
            SetNative(navigator, "_readerLayout", layout);
            object modal = DetachedViewObject(typeof(RectTransform));
            SetNative(navigator, "_modal", modal);
            SetNative(navigator, "_reader", DetachedViewObject(navigatorType.GetField("_reader", ViewInputMembers).FieldType));
            SetNative(navigator, "_returnKey", fixture.FocusKey);
            SetNative(navigator, "_keys", Activator.CreateInstance(navigatorType.GetField("_keys", ViewInputMembers).FieldType));
            object dismissed = null;
            SetNative(navigator, "_dismissModal", (Action<RectTransform>)(value => dismissed = value));

            resolution.Observe(3440, 1440);
            ViewInputCall(layout, "Resize");
            float wideHeight = contentHeight;
            Action restoreScroll = () => scrollOffset = PlannerResolution.ClampScrollOffset(
                scrollOffset, contentHeight, viewportSize().y);
            resolution.Observe(3840, 2160);
            ViewInputCall(navigator, "ReflowAfterResize", true, restoreScroll);
            Expect((bool)ViewInputCall(navigator, "get_ModalOpen") && dismissed == null,
                "resizing dismissed the reader");
            Expect(contentHeight > wideHeight && Near(scrollOffset, 200f),
                "the open reader did not rewrap before restoring its scroll offset");

            Vector2 narrow = viewportSize();
            float position = 1f - scrollOffset / (contentHeight - narrow.y);
            for (int page = 0; page < 32 && position > 0f; page++)
                position = ControllerResultScroll.Next(position, contentHeight, narrow.y, 1);
            scrollOffset = (1f - position) * (contentHeight - narrow.y);
            Expect(Near(position, 0f) && scrollOffset + narrow.y >= measureText(narrow.x),
                "the controller could not scroll far enough to reach the final line");

            resolution.Observe(3440, 1440);
            ViewInputCall(navigator, "ReflowAfterResize", true, restoreScroll);
            Expect(Near(contentHeight, wideHeight) && Near(scrollOffset, wideHeight - viewportSize().y),
                "expanding the reader did not clamp the offset to its shorter content");
            ViewInputCall(fixture.Focus, "Restore", "plan/run");
            Expect((bool)ViewInputCall(navigator, "CloseOwnedModal") && ReferenceEquals(dismissed, modal) &&
                !(bool)ViewInputCall(navigator, "get_ModalOpen") && fixture.FocusKey == "plan/undo",
                "closing the resized reader did not restore its original focus");
        }
    }
}
