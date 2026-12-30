using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KingmakerBuffPlanner.UI
{
    // The complete saved plan, for reading: what is hidden because someone it
    // needs is away, and why. It uses the Resources dialog, so its blocker,
    // scrolling, Back/Escape and controller scope are the same, and it has no
    // control but Close: it never selects, edits, casts or changes a scope.
    internal sealed partial class CastingWorkspaceScreenView
    {
        private Button _hiddenPlanButton;
        private TMP_Text _resourcesHeading;
        private bool _savedPlanShown;
        private RectTransform _savedPlanReveal;
        private RectTransform _savedPlanColumns;

        // On the routine row's free right end, under the header's ready count
        // and clear of its notice, Retry save and Close.
        private void BuildHiddenPlanButton(int hidden)
        {
            _hiddenPlanButton = null;
            if (hidden == 0) return;
            string caption = WorkspaceHeaderText.Hidden(hidden);
            _hiddenPlanButton = _kit.Button(_routineBar, "HiddenPlan", caption, OpenSavedPlan,
                PlannerTextRole.Button, 15f);
            RectTransform rect = RectOf(_hiddenPlanButton);
            KingmakerUiFactory.SetAnchors(rect, 1f, 0.08f, 1f, 0.92f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(FitCaptions(_hiddenPlanButton, 220f, new[] { caption }), 0f);
            rect.anchoredPosition = Vector2.zero;
            RegisterTooltip(_hiddenPlanButton, "plan/hidden", "Routines", () => new WorkspaceTooltipContent(
                PlannerText.Get("party.plan.title"), PlannerText.Get("party.plan.hint")));
        }

        private void OpenSavedPlan()
        {
            if (_resources == null || _resources.gameObject.activeSelf) return;
            _savedPlanShown = true;
            ToggleResources();
            if (!_resources.gameObject.activeSelf) _savedPlanShown = false;
        }

        // Opening starts at the selected routine; a refresh keeps the place.
        private void RevealSelectedRoutine()
        {
            Canvas.ForceUpdateCanvases();
            if (_savedPlanReveal == null || _resourcesScroll == null || _resourcesScroll.viewport == null) return;
            _resourcesScroll.verticalNormalizedPosition = SavedPlanScroll.Position(
                -_savedPlanReveal.anchoredPosition.y -
                    _savedPlanReveal.rect.height * (1f - _savedPlanReveal.pivot.y),
                _resourcesContent.rect.height, _resourcesScroll.viewport.rect.height);
        }

        // The control Close returns to: the count that opened the list, or
        // Resources when that count is gone.
        private Button DetailOrigin()
        {
            return _savedPlanShown && _hiddenPlanButton != null ? _hiddenPlanButton : _resourcesButton;
        }

        private void RebuildSavedPlan(CastingWorkspaceInputs inputs)
        {
            IReadOnlyList<WorkspaceSavedRoutine> routines = _session.BuildSavedPlan(inputs);
            int total = routines.Sum(routine => routine.Castings.Count);
            int hidden = routines.Sum(routine => routine.HiddenCount);
            _resourcesSummary.text = PlannerText.Get("party.plan.summary", total, hidden);
            ShowDetailSaveStatus();
            float position = _resourcesScroll == null ? 1f : _resourcesScroll.verticalNormalizedPosition;
            KingmakerUiFactory.DestroyChildren(_resourcesContent);
            _savedPlanReveal = null;
            foreach (WorkspaceSavedRoutine routine in routines)
            {
                TMP_Text heading = _kit.Text(_resourcesContent, "Group." + routine.RoutineId,
                    routine.HiddenCount == 0
                        ? PlannerText.Get("party.plan.routine", routine.Name, routine.Castings.Count)
                        : PlannerText.Get("party.plan.routineHidden", routine.Name, routine.Castings.Count,
                            routine.HiddenCount),
                    PlannerTextRole.Heading, 17f, TextAlignmentOptions.MidlineLeft);
                heading.gameObject.layer = _uiLayer;
                KingmakerUiFactory.AddLayout(heading.rectTransform, 32f);
                if (string.Equals(routine.RoutineId, _session.SelectedRoutineId, StringComparison.Ordinal))
                    _savedPlanReveal = heading.rectTransform;
                foreach (WorkspaceSavedCasting casting in routine.Castings)
                    KingmakerUiFactory.AddLayout(SavedPlanRow(_resourcesContent, SavedPlanEvidence.RowPrefix +
                        casting.CastingId, casting.PositionLabel, casting.Buff, casting.Caster, casting.Target,
                        casting.Absence, PlannerTextRole.Body, casting.Hidden), 30f);
            }
            Canvas.ForceUpdateCanvases();
            if (_resourcesScroll != null) _resourcesScroll.verticalNormalizedPosition = position;
        }

        // The column labels stay in view above the list, over the same columns:
        // inset by the list's margin, border and padding, and its scrollbar.
        private void ShowSavedPlanColumns(bool shown)
        {
            if (_savedPlanColumns != null) _savedPlanColumns.gameObject.SetActive(shown);
            if (!shown || _savedPlanColumns != null) return;
            _savedPlanColumns = SavedPlanRow(_resourcesDialog, "SavedPlanColumns", PlannerText.Get("party.plan.position"),
                PlannerText.Get("party.plan.buff"), PlannerText.Get("party.plan.caster"),
                PlannerText.Get("party.plan.target"), PlannerText.Get("party.plan.reason"), PlannerTextRole.Strong, false);
            KingmakerUiFactory.SetAnchors(_savedPlanColumns, 0f, 1f, 1f, 1f, 29f, 45f, 0f, 0f);
            _savedPlanColumns.pivot = new Vector2(0.5f, 1f);
            _savedPlanColumns.sizeDelta = new Vector2(-74f, 28f);
            _savedPlanColumns.anchoredPosition = new Vector2(-8f, -120f);
        }

        // Rows of the list that the player can see, for runtime evidence.
        internal string[] SavedPlanVisibleCellsForRuntime
        {
            get
            {
                if (!ResourcesOpenForRuntime || !_savedPlanShown || _resourcesContent == null ||
                    _resourcesScroll == null || _resourcesScroll.viewport == null) return new string[0];
                Canvas.ForceUpdateCanvases();
                return VisibleDetailCells(IsSavedPlanCell, _resourcesScroll.viewport.rect);
            }
        }

        private static bool IsSavedPlanCell(TMP_Text text)
        {
            return text != null && text.transform.parent != null &&
                SavedPlanEvidence.IsRow(text.transform.parent.name);
        }

        private string ObserveSavedPlan()
        {
            if (!ResourcesOpenForRuntime || !_savedPlanShown)
                return SavedPlanEvidence.Describe(false, 0, false, false, null);
            TMP_Text[] rows = _resourcesContent.GetComponentsInChildren<TMP_Text>(false).Where(IsSavedPlanCell).ToArray();
            TMP_Text[] labels = _savedPlanColumns == null ? new TMP_Text[0]
                : _savedPlanColumns.GetComponentsInChildren<TMP_Text>(false);
            return SavedPlanEvidence.Describe(true, _session.Document.Castings.Count, OnNativeLayer(rows), OnNativeLayer(labels) &&
                labels.Length == 5 && labels.All(text => text.isActiveAndEnabled && !string.IsNullOrWhiteSpace(text.text)),
                SavedPlanVisibleCellsForRuntime);
        }

        private RectTransform SavedPlanRow(RectTransform parent, string name, string position, string buff,
            string caster, string target, string reason, PlannerTextRole role, bool hidden)
        {
            RectTransform row = KingmakerUiFactory.CreateRect(name, parent);
            row.gameObject.layer = _uiLayer;
            string[] names = { "Position", "Buff", "Caster", "Target", "Reason" };
            string[] values = { position, buff, caster, target, reason };
            float[] edges = { 0f, 0.07f, 0.33f, 0.50f, 0.68f, 1f };
            for (int index = 0; index < names.Length; index++)
            {
                TextMeshProUGUI text = _kit.Text(row, names[index], values[index], role, 14f,
                    TextAlignmentOptions.MidlineLeft);
                text.gameObject.layer = _uiLayer;
                text.enableAutoSizing = true;
                text.fontSizeMin = 10f;
                text.fontSizeMax = 14f;
                text.enableWordWrapping = false;
                text.overflowMode = TextOverflowModes.Ellipsis;
                if (hidden) text.color = PlannerNativeKit.SecondaryInk;
                KingmakerUiFactory.SetAnchors(text.rectTransform, edges[index], 0f, edges[index + 1], 1f,
                    4f, 4f, 0f, 0f);
            }
            return row;
        }
    }
}
