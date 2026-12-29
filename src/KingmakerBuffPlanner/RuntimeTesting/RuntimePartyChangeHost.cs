using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kingmaker;
using Kingmaker.EntitySystem.Entities;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Execution;
using KingmakerBuffPlanner.GameAdapters;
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
    // stand-in for. Whatever ends the scenario, PartyScenarioEnd brings the
    // members back. Every screenshot has its own step: nothing is pressed and
    // nobody moves until it is on disk.
    internal sealed partial class RuntimeTestHost
    {
        private const int PartyScenarioPrePhase = 170;
        private const int PartyScenarioOpenPhase = 171;
        private readonly PartyChangeRecord _partyRecord = new PartyChangeRecord();
        private const int PartyCaptureMilliseconds = 10000;
        private const int PartyBlackRecaptures = 3;
        private const int PartyRetryMilliseconds = 500;
        private readonly List<string> _partyLeaving = new List<string>();
        private NativeStandInParty _partyGame;
        private PartyScenarioEnd _partyEnd;
        private int _partyBlackCaptures;
        private int _partyStep;
        private System.Diagnostics.Stopwatch _partyClock;
        private string _partyBuff;
        private Dictionary<string, string> _partyIntent;
        private Dictionary<string, List<string>> _partyOrder;

        private bool UpdatePartyScenarioBeforeOpen()
        {
            if (_partyEnd != null && _partyEnd.Ending) return RetryPartyEnd();
            _partyEnd = new PartyScenarioEnd(_partyRecord, ClosePartyWorkspace, WritePartyRecord);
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
                if (member != null && !remain.Contains(member.UniqueId)) _partyLeaving.Add(member.UniqueId);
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
            if (_partyEnd.Ending) return RetryPartyEnd();
            CastingWorkspaceScreenView view = BuffPlannerUiRoot.CastingWorkspaceViewForRuntime;
            if (view == null || !BuffPlannerUiRoot.IsCastingWorkspaceOpen)
                return FinishPartyScenario("party:workspace-closed-at-step-" + _partyStep);
            if (_partyClock == null) _partyClock = System.Diagnostics.Stopwatch.StartNew();
            string failure = null;
            switch (_partyStep)
            {
                case 0:
                    if (!PartySettled()) return false;
                    // The routine tab redraws with this buff selected.
                    BuffPlannerUiRoot.CastingWorkspaceSessionForRuntime().SelectGraphBuff(_partyBuff,
                        BuffPlannerUiRoot.CastingWorkspaceInputsForRuntime());
                    failure = PressPartyControl("Routine.long");
                    break;
                case 1:
                    if (!PartySettled()) return false;
                    ObserveParty(_partyRecord.Full, view);
                    BeginPartyCapture("full");
                    break;
                case 2:
                    if (!PartyCaptured("full", _partyRecord.Full, view, ref failure)) return false;
                    break;
                case 3:
                    TakePartyAway();
                    failure = AskOverOlderPicture(view, _partyRecord.GraphBeforeAwayQuestion);
                    break;
                case 4:
                    if (!PartySettled()) return false;
                    _partyRecord.AwayQuestionShown = view.ClearPlanOpen;
                    failure = PressPartyControl("Cancel");
                    break;
                case 5:
                    if (!PartySettled()) return false;
                    _partyRecord.AwayQuestionCancelled = !view.ClearPlanOpen;
                    ObserveParty(_partyRecord.Away, view);
                    BeginPartyCapture("away");
                    break;
                case 6:
                    if (!PartyCaptured("away", _partyRecord.Away, view, ref failure)) return false;
                    break;
                case 7:
                    failure = PressPartyControl("HiddenPlan");
                    break;
                case 8:
                    if (!PartySettled()) return false;
                    foreach (string row in SavedPlanRows(view)) _partyRecord.SavedPlanRows.Add(row);
                    BeginPartyCapture("saved-plan");
                    break;
                case 9:
                    if (!PartyCaptured("saved-plan", _partyRecord.Away, view, ref failure)) return false;
                    if (failure == null && !SavedPlanRows(view).SequenceEqual(_partyRecord.SavedPlanRows))
                        failure = "capture:saved-plan:the list changed meanwhile";
                    break;
                case 10:
                    if (!BuffPlannerUiRoot.HandleEscapeForRuntime()) failure = "party:escape-not-taken";
                    break;
                case 11:
                    if (!PartySettled()) return false;
                    _partyRecord.SavedPlanClosed = !view.ResourcesOpenForRuntime;
                    _partyEnd.Party.Return();
                    failure = AskOverOlderPicture(view, _partyRecord.GraphBeforeBackQuestion);
                    break;
                case 12:
                    if (!PartySettled()) return false;
                    _partyRecord.BackQuestionShown = view.ClearPlanOpen;
                    failure = PressPartyControl("Cancel");
                    break;
                case 13:
                    if (!PartySettled()) return false;
                    _partyRecord.BackQuestionCancelled = !view.ClearPlanOpen;
                    ObserveParty(_partyRecord.Back, view);
                    BeginPartyCapture("back");
                    break;
                case 14:
                    if (!PartyCaptured("back", _partyRecord.Back, view, ref failure)) return false;
                    break;
                default:
                    _liveInitialCatalogEvidence = "party-scenario;workspaceRoot=active;legacyScreen=closed";
                    _workspaceInteractionEvidence = "party;" + PartyChangeRecord.StandIn + ";no-os-input";
                    _workspaceReopenEvidence = "party;no-reopen-claim";
                    return FinishPartyScenario(null);
            }
            if (failure != null) return FinishPartyScenario(failure);
            _partyStep++;
            _partyClock = null;
            return false;
        }

        // Frames of neutral input after a press, before the next one.
        private bool PartySettled() { return _partyClock.ElapsedMilliseconds >= 1500; }

        private void BeginPartyCapture(string stage)
        {
            _partyBlackCaptures = 0;
            BeginWorkspaceCapture(PartyChangeCapture.FileFor(stage));
        }

        // False while the capture is on its way. The state it was taken of
        // must still be there when it is read back.
        private bool PartyCaptured(string stage, PartyChangeStage shown, CastingWorkspaceScreenView view,
            ref string failure)
        {
            string file = PartyChangeCapture.FileFor(stage);
            if (!ConsumeWorkspaceCapture(file))
            {
                if (_partyClock.ElapsedMilliseconds < PartyCaptureMilliseconds) return false;
                failure = "capture:" + stage + ":not-finished";
                return true;
            }
            MenuFrameLumaSummary luma = _workspaceFrameCapture.Summary;
            bool nonBlack = luma != null && luma.IsNonBlack;
            // A black frame is a known passing state of the display.
            if (!nonBlack && _partyBlackCaptures++ < PartyBlackRecaptures)
            {
                _partyClock = null;
                BeginWorkspaceCapture(file);
                return false;
            }
            string path = Path.Combine(_request.EvidenceDirectory, file);
            var capture = new PartyChangeCapture(stage, File.Exists(path) ? Hashing.Sha256(path) : null,
                nonBlack, luma == null ? null : luma.Describe());
            _partyRecord.Captures.Add(capture);
            // Without its picture the scenario ends here, before the next step.
            CastingGraphView graph = view.LastGraphForRuntime;
            failure = capture.Problem ?? (view.ClearPlanOpen || view.ResourcesOpenForRuntime != (stage == "saved-plan") ||
                graph == null || !shown.IsStill(GraphTargets(view), graph.Castings.Select(casting => casting.CastingId),
                    graph.RoutineHiddenCount) ? "capture:" + stage + ":the planner changed meanwhile" : null);
            return true;
        }

        private static List<string> SavedPlanRows(CastingWorkspaceScreenView view)
        {
            return view.SavedPlanVisibleCellsForRuntime.Select(cell => cell.Split('/')[0])
                .Where(SavedPlanEvidence.IsRow).Distinct(StringComparer.Ordinal)
                .Select(row => row.Substring(SavedPlanEvidence.RowPrefix.Length)).ToList();
        }

        private static string PressPartyControl(string name)
        {
            string pressed = BuffPlannerUiRoot.CastingWorkspaceInvokeControlForRuntime(name);
            return pressed == "invoked" ? null : "party:" + pressed;
        }

        // Clear plan, pressed in the frame of the party change: the picture
        // has had no chance to follow it.
        private static string AskOverOlderPicture(CastingWorkspaceScreenView view, List<string> graph)
        {
            graph.AddRange(GraphTargets(view));
            return PressPartyControl("ClearPlan");
        }

        // From here on the members are owed back (PartyScenarioEnd).
        private void TakePartyAway()
        {
            _partyGame = new NativeStandInParty();
            var change = new StandInPartyChange(_partyGame);
            _partyEnd.Party = change;
            try { change.Take(_partyLeaving); }
            finally
            {
                foreach (string id in change.Moved)
                {
                    _partyRecord.Detached.Add(id);
                    // The native call takes the member's pet along. Failing to
                    // name it must not hide why the detachment failed.
                    string pet = null;
                    try { pet = _partyGame.PetOf(id); }
                    catch (Exception exception)
                    {
                        _partyRecord.Failures.Add("party:pet-not-read:" + exception.GetType().Name + ":" + exception.Message);
                    }
                    if (pet != null) _partyRecord.Detached.Add(pet);
                }
            }
        }

        // The game's own calls, as Player.SwapAttachedAndDetachedPartyMembers
        // combines them (Player.Party is a cached list).
        private sealed class NativeStandInParty : IStandInPartyGame
        {
            public object Player { get { return Current; } }
            public string Campaign { get { return Current == null ? null : Current.GameId; } }
            private static Player Current { get { return Game.Instance == null ? null : Game.Instance.Player; } }

            public IEnumerable<string> Attached() { return Ids(Current.PartyCharacters.Select(value => value.Value)); }
            public IEnumerable<string> Detached() { return Ids(Current.DetachedPartyCharacters.Select(value => value.Value)); }
            public IEnumerable<string> Present() { return KingmakerPartySnapshotBuilder.CurrentUnitIds(); }
            public void Detach(string id) { Current.DetachPartyMember(Member(id)); }
            public void Attach(string id) { Current.AttachPartyMember(Member(id)); }
            public void Refresh() { Current.InvalidateCharacterLists(); }

            internal string PetOf(string id)
            {
                UnitEntityData pet = Member(id).Descriptor.Pet;
                return pet == null ? null : pet.UniqueId;
            }

            private static UnitEntityData Member(string id)
            {
                return Current.PartyCharacters.Concat(Current.DetachedPartyCharacters).Select(value => value.Value)
                    .First(unit => unit != null && unit.UniqueId == id);
            }

            private static IEnumerable<string> Ids(IEnumerable<UnitEntityData> units)
            {
                return units.Where(unit => unit != null).Select(unit => unit.UniqueId).ToList();
            }
        }

        private static IEnumerable<string> GraphTargets(CastingWorkspaceScreenView view)
        {
            return view.LastGraphForRuntime == null ? new string[0]
                : view.LastGraphForRuntime.Targets.Select(target => target.UnitId);
        }

        private void ObserveParty(PartyChangeStage stage, CastingWorkspaceScreenView view)
        {
            // The graph first: reading afresh below must not improve it.
            stage.GraphTargets.AddRange(GraphTargets(view));
            if (view.LastGraphForRuntime != null)
            {
                stage.GraphCastings.AddRange(view.LastGraphForRuntime.Castings.Select(casting => casting.CastingId));
                stage.GraphHidden = view.LastGraphForRuntime.RoutineHiddenCount;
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
            stage.ComputedLongTooltip = BuffPlannerUiRoot.HudForRuntime == null ? null
                : BuffPlannerUiRoot.HudForRuntime.TooltipForRuntime("long");
        }

        // Null when the planner is closed and gave its input back.
        private string ClosePartyWorkspace()
        {
            ProbeWorkspaceCloseResult closed = CloseProbeWorkspace();
            return closed.Closed && closed.InputLeaseReleased && string.IsNullOrEmpty(closed.Failure) ? null
                : "closed=" + closed.Closed + ";inputReleased=" + closed.InputLeaseReleased + ";" + closed.Failure;
        }

        private bool FinishPartyScenario(string failure)
        {
            _partyClock = System.Diagnostics.Stopwatch.StartNew();
            if (!_partyEnd.EndOrGiveUp(failure)) return false;
            LogPartyOutstanding();
            _completed = true;
            return true;
        }

        // Only the cleanup is tried again, never a step.
        private bool RetryPartyEnd()
        {
            return _partyClock.ElapsedMilliseconds >= PartyRetryMilliseconds && FinishPartyScenario(null);
        }

        // Every ending that is not a step's own: exception, deadline, abort,
        // disable, unload. Again after an unfinished one; nothing once done.
        private void EndPartyScenarioAtShutdown(string reason)
        {
            if (_partyEnd == null) return;
            _partyEnd.EndNow("shutdown:" + reason);
            LogPartyOutstanding();
        }

        private void LogPartyOutstanding()
        {
            if (!_partyEnd.Done)
                _log.Error("[KBP-PARTY] cleanup unfinished:" + _partyEnd.Outstanding,
                    new InvalidOperationException("party-cleanup-unfinished"));
        }

        private void WritePartyRecord()
        {
            JObject record = _partyRecord.ToJson(_request.RunId, BuffPlannerUiRoot.CastingRunsStartedForRuntime);
            AtomicFile.WriteUtf8(Path.Combine(_request.EvidenceDirectory, "party-change.json"),
                record.ToString(Formatting.Indented) + Environment.NewLine);
        }
    }
}
