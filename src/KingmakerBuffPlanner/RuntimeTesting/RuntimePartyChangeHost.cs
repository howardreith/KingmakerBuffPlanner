using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Execution;
using KingmakerBuffPlanner.Infrastructure;
using KingmakerBuffPlanner.Planning;
using KingmakerBuffPlanner.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KingmakerBuffPlanner.RuntimeTesting
{
    // live-workspace-party (no synthetic input, nothing cast, nothing saved):
    // four castings are stored before the planner opens; the open planner then
    // sees members leave and return. Each time the Clear question is asked in
    // the same frame as the change, over the older picture, and cancelled.
    // PartyChangeRecord holds the rules and says what the party change is a
    // stand-in for.
    internal sealed partial class RuntimeTestHost
    {
        private const int PartyScenarioPrePhase = 170;
        private const int PartyScenarioOpenPhase = 171;
        private readonly PartyChangeRecord _partyRecord = new PartyChangeRecord();
        private readonly List<UnitEntityData> _partyDetached = new List<UnitEntityData>();
        private int _partyStep;
        private System.Diagnostics.Stopwatch _partyClock;
        private bool _partyScenarioWritten;
        private string _partyBuff;
        private Dictionary<string, string> _partyIntent;
        private Dictionary<string, List<string>> _partyOrder;

        private bool UpdatePartyScenarioBeforeOpen()
        {
            string campaign = Game.Instance == null || Game.Instance.Player == null
                ? null : Game.Instance.Player.GameId;
            CastingWorkspaceInputs inputs = BuffPlannerUiRoot.CastingWorkspaceFreshInputsForRuntime();
            if (campaign == null || inputs == null) return FinishPartyScenario("party:no-campaign-or-inputs");
            var earlier = new CastingWorkspaceSession(_modEntry.Path, campaign, new DisabledCastingDispatchBoundary());
            if (earlier.Document.Castings.Count != 0)
                return FinishPartyScenario("seed:plan-already-held:" + earlier.Document.Castings.Count);
            UnitEntityData main = Game.Instance.Player.MainCharacter.Value;
            if (main == null) return FinishPartyScenario("party:no-main-character");

            // Somebody who stays and somebody who leaves, each able to cast
            // the same plain buff on both (the drawn page lists one buff). The
            // main character always stays.
            List<ProviderPlanningOption> options = CastingQualificationRecipe.EligibleOptions(inputs, value => { })
                .Where(option => option.ReachableTargetIds != null &&
                    option.ReachableTargetIds.Contains(option.Provider.Key.CasterUnitId)).ToList();
            Func<ProviderPlanningOption, string> buff = option =>
                SingleCastProbeSelector.SourceIdFor(inputs.EffectsBySource, option.Provider.Key.Ability);
            ProviderPlanningOption leaves = null;
            ProviderPlanningOption stays = options
                .OrderBy(option => option.Provider.Key.CasterUnitId == main.UniqueId ? 0 : 1)
                .FirstOrDefault(candidate => (leaves = options.FirstOrDefault(option =>
                    option.Provider.Key.CasterUnitId != candidate.Provider.Key.CasterUnitId &&
                    option.Provider.Key.CasterUnitId != main.UniqueId && buff(option) == buff(candidate) &&
                    option.ReachableTargetIds.Contains(candidate.Provider.Key.CasterUnitId) &&
                    candidate.ReachableTargetIds.Contains(option.Provider.Key.CasterUnitId))) != null);
            if (stays == null) return FinishPartyScenario("seed:no-two-casters-of-one-buff");
            _partyBuff = buff(stays);
            string here = stays.Provider.Key.CasterUnitId;
            string away = leaves.Provider.Key.CasterUnitId;
            foreach (PlannedCasting casting in new[]
                {
                    PartyCasting(inputs, PartyChangeRecord.Stays, "long", stays, here),
                    PartyCasting(inputs, PartyChangeRecord.CasterAway, "long", leaves, here),
                    PartyCasting(inputs, PartyChangeRecord.TargetAway, "long", stays, away),
                    PartyCasting(inputs, PartyChangeRecord.BothAway, "important", leaves, away)
                })
            {
                AuthoringEditResult added = earlier.AddCastingForRuntime(casting);
                if (!added.Applied) return FinishPartyScenario("seed:refused:" + casting.CastingId + ":" + added.Reason);
            }
            if (!StoredIntent(campaign, out _partyIntent, out _partyOrder) ||
                _partyIntent.Count != PartyChangeRecord.AllCastings.Length)
                return FinishPartyScenario("seed:not-stored");

            var remain = new HashSet<string>(StringComparer.Ordinal) { main.UniqueId, here };
            foreach (UnitEntityData member in Game.Instance.Player.PartyCharacters.Select(value => value.Value))
                if (member != null && !remain.Contains(member.UniqueId)) _partyDetached.Add(member);
            _partyRecord.Notes.Add("stays=" + string.Join(",", remain.ToArray()) + ";caster-away=" + away);
            // Phase 22 opens the planner through the production path.
            _liveUiPhase = 22;
            return false;
        }

        private static PlannedCasting PartyCasting(CastingWorkspaceInputs inputs, string id, string routine,
            ProviderPlanningOption option, string target)
        {
            return new PlannedCasting(id, routine, 0,
                SingleCastProbeSelector.SourceIdFor(inputs.EffectsBySource, option.Provider.Key.Ability),
                option.Provider.Key.Ability, option.Provider.Key.CasterUnitId, option.Provider.Key.SpellbookGuid,
                CastingTargetMode.DirectTarget, target, null, null, null, null,
                ExistingEffectPolicy.SkipAlreadyActive, null, CastingAuthoringState.Ready, null);
        }

        private bool UpdatePartyScenarioOpened()
        {
            // A frame of neutral input and the engine capture fall in between.
            if (_partyClock == null) _partyClock = System.Diagnostics.Stopwatch.StartNew();
            if (_partyClock.ElapsedMilliseconds < 1500) return false;
            _partyClock = null;
            CastingWorkspaceScreenView view = BuffPlannerUiRoot.CastingWorkspaceViewForRuntime;
            if (view == null || !BuffPlannerUiRoot.IsCastingWorkspaceOpen)
                return FinishPartyScenario("party:workspace-closed-at-step-" + _partyStep);
            string failure = null;
            switch (_partyStep++)
            {
                case 0:
                    // The routine tab redraws with this buff selected.
                    BuffPlannerUiRoot.CastingWorkspaceSessionForRuntime().SelectGraphBuff(_partyBuff,
                        BuffPlannerUiRoot.CastingWorkspaceInputsForRuntime());
                    failure = PressPartyControl("Routine.long");
                    break;
                case 1:
                    ObserveParty(_partyRecord.Full, view);
                    ChangeParty(false);
                    failure = AskOverOlderPicture(view, _partyRecord.DrawnBeforeAwayQuestion);
                    break;
                case 2:
                    _partyRecord.AwayQuestionShown = view.ClearPlanOpen;
                    failure = PressPartyControl("Cancel");
                    break;
                case 3:
                    _partyRecord.AwayQuestionCancelled = !view.ClearPlanOpen;
                    ObserveParty(_partyRecord.Away, view);
                    failure = PressPartyControl("HiddenPlan");
                    break;
                case 4:
                    foreach (string row in view.SavedPlanVisibleCellsForRuntime.Select(cell => cell.Split('/')[0])
                            .Where(SavedPlanEvidence.IsRow).Distinct(StringComparer.Ordinal))
                        _partyRecord.SavedPlanRows.Add(row.Substring(SavedPlanEvidence.RowPrefix.Length));
                    CaptureScreenshot(Path.Combine(_request.EvidenceDirectory, "party-complete-plan.png"));
                    break;
                case 5:
                    if (!BuffPlannerUiRoot.HandleEscapeForRuntime()) failure = "party:escape-not-taken";
                    break;
                case 6:
                    _partyRecord.SavedPlanClosed = !view.ResourcesOpenForRuntime;
                    ChangeParty(true);
                    failure = AskOverOlderPicture(view, _partyRecord.DrawnBeforeBackQuestion);
                    break;
                case 7:
                    _partyRecord.BackQuestionShown = view.ClearPlanOpen;
                    failure = PressPartyControl("Cancel");
                    break;
                case 8:
                    _partyRecord.BackQuestionCancelled = !view.ClearPlanOpen;
                    ObserveParty(_partyRecord.Back, view);
                    break;
                default:
                    ProbeWorkspaceCloseResult closed = CloseProbeWorkspace();
                    _partyRecord.WorkspaceClosed = closed.Closed && closed.InputLeaseReleased &&
                        string.IsNullOrEmpty(closed.Failure);
                    _liveInitialCatalogEvidence = "party-scenario;workspaceRoot=active;legacyScreen=closed";
                    _workspaceInteractionEvidence = "party;" + PartyChangeRecord.StandIn + ";no-os-input";
                    _workspaceReopenEvidence = "party;no-reopen-claim";
                    return FinishPartyScenario(null);
            }
            return failure != null && FinishPartyScenario(failure);
        }

        private static string PressPartyControl(string name)
        {
            string pressed = BuffPlannerUiRoot.CastingWorkspaceInvokeControlForRuntime(name);
            return pressed == "invoked" ? null : "party:" + pressed;
        }

        // Clear plan, pressed in the frame of the party change: the picture
        // has had no chance to follow it.
        private static string AskOverOlderPicture(CastingWorkspaceScreenView view, List<string> drawn)
        {
            drawn.AddRange(DrawnTargets(view));
            return PressPartyControl("ClearPlan");
        }

        // The game's own calls, as Player.SwapAttachedAndDetachedPartyMembers
        // combines them (Player.Party is a cached list).
        private void ChangeParty(bool back)
        {
            Player player = Game.Instance.Player;
            foreach (UnitEntityData member in _partyDetached)
            {
                if (back) player.AttachPartyMember(member);
                else
                {
                    player.DetachPartyMember(member);
                    _partyRecord.Detached.Add(member.UniqueId);
                    // The native call takes the member's pet along.
                    if (member.Descriptor.Pet != null) _partyRecord.Detached.Add(member.Descriptor.Pet.UniqueId);
                }
            }
            player.InvalidateCharacterLists();
        }

        private static IEnumerable<string> DrawnTargets(CastingWorkspaceScreenView view)
        {
            return view.LastGraphForRuntime == null ? new string[0]
                : view.LastGraphForRuntime.Targets.Select(target => target.UnitId);
        }

        private void ObserveParty(PartyChangeStage stage, CastingWorkspaceScreenView view)
        {
            CaptureScreenshot(Path.Combine(_request.EvidenceDirectory, "party-" + stage.Name + ".png"));
            // The picture first: reading afresh below must not improve it.
            stage.DrawnTargets.AddRange(DrawnTargets(view));
            if (view.LastGraphForRuntime != null)
            {
                stage.DrawnCastings.AddRange(view.LastGraphForRuntime.Castings.Select(casting => casting.CastingId));
                stage.DrawnHidden = view.LastGraphForRuntime.RoutineHiddenCount;
            }
            CastingWorkspaceSession session = BuffPlannerUiRoot.CastingWorkspaceSessionForRuntime();
            CastingWorkspaceInputs inputs = BuffPlannerUiRoot.CastingWorkspaceFreshInputsForRuntime();
            if (session == null || inputs == null)
            {
                _partyRecord.Failures.Add(stage.Name + ":no-session-or-inputs");
                return;
            }
            stage.Party.AddRange(inputs.Snapshot.Units.Select(unit => unit.UnitId));
            stage.LongPlan.AddRange(session.CompileForRuntime(inputs, "long").Castings
                .Where(casting => casting.RoutineId == "long").Select(casting => casting.CastingId));
            Dictionary<string, string> intent;
            Dictionary<string, List<string>> order;
            stage.StoredDiff = !StoredIntent(Game.Instance.Player.GameId, out intent, out order)
                ? "unreadable" : IntentDiff(_partyIntent, _partyOrder, intent, order,
                    new HashSet<string>(StringComparer.Ordinal));
            stage.LongTooltip = BuffPlannerUiRoot.HudForRuntime == null ? null
                : BuffPlannerUiRoot.HudForRuntime.TooltipForRuntime("long");
        }

        private bool FinishPartyScenario(string failure)
        {
            if (failure != null) _partyRecord.Failures.Add(failure);
            var record = new JObject
            {
                { "schemaVersion", 1 },
                { "runId", _request.RunId },
                { "standIn", PartyChangeRecord.StandIn },
                { "detached", Ids(_partyRecord.Detached) },
                { "full", StageJson(_partyRecord.Full) },
                { "away", StageJson(_partyRecord.Away) },
                { "back", StageJson(_partyRecord.Back) },
                { "drawnBeforeAwayQuestion", Ids(_partyRecord.DrawnBeforeAwayQuestion) },
                { "drawnBeforeBackQuestion", Ids(_partyRecord.DrawnBeforeBackQuestion) },
                { "awayQuestionShown", _partyRecord.AwayQuestionShown },
                { "awayQuestionCancelled", _partyRecord.AwayQuestionCancelled },
                { "backQuestionShown", _partyRecord.BackQuestionShown },
                { "backQuestionCancelled", _partyRecord.BackQuestionCancelled },
                { "savedPlanRows", Ids(_partyRecord.SavedPlanRows) },
                { "savedPlanClosed", _partyRecord.SavedPlanClosed },
                { "workspaceClosed", _partyRecord.WorkspaceClosed },
                { "runsStarted", BuffPlannerUiRoot.CastingRunsStartedForRuntime },
                { "notes", Ids(_partyRecord.Notes) },
                { "failures", Ids(_partyRecord.Failures) },
                { "violations", Ids(_partyRecord.Violations()) }
            };
            AtomicFile.WriteUtf8(Path.Combine(_request.EvidenceDirectory, "party-change.json"),
                record.ToString(Formatting.Indented) + Environment.NewLine);
            _partyScenarioWritten = true;
            _completed = true;
            return true;
        }

        private static JObject StageJson(PartyChangeStage stage)
        {
            return new JObject
            {
                { "party", Ids(stage.Party) },
                { "drawnTargets", Ids(stage.DrawnTargets) },
                { "drawnCastings", Ids(stage.DrawnCastings) },
                { "drawnHidden", Nullable(stage.DrawnHidden) },
                { "longPlan", Ids(stage.LongPlan) },
                { "storedDiff", stage.StoredDiff },
                { "longTooltip", stage.LongTooltip }
            };
        }

        private static JArray Ids(IEnumerable<string> values)
        {
            return new JArray(values.Cast<object>().ToArray());
        }
    }
}
