using System;
using System.Collections.Generic;
using System.Linq;
using KingmakerBuffPlanner.Planning;

namespace KingmakerBuffPlanner.UI
{
    // Everything besides the party that a HUD tooltip's text depends on.
    // Compared once a frame, so it holds only references and flags that are
    // already at hand: nothing here is read from the party or computed from
    // the plan. The party itself is read when the pointer enters a button.
    internal struct HudTooltipState : IEquatable<HudTooltipState>
    {
        internal object Session;
        internal object Plan;
        internal object ClassicModel;
        internal string Language;
        internal string Campaign;
        internal string ActiveRoutine;
        internal string ExecutionMode;
        internal int Results;
        internal bool CastingFirst;
        internal bool Running;
        internal bool Held;
        internal bool ClassicRunning;
        internal bool ClassicHeld;

        internal HudTooltipState(string language, bool castingFirst, object classicModel, bool classicRunning,
            bool classicHeld) : this()
        {
            Language = language;
            CastingFirst = castingFirst;
            ClassicModel = classicModel;
            ClassicRunning = classicRunning;
            ClassicHeld = classicHeld;
        }

        public bool Equals(HudTooltipState other)
        {
            return ReferenceEquals(Session, other.Session) && ReferenceEquals(Plan, other.Plan) &&
                ReferenceEquals(ClassicModel, other.ClassicModel) &&
                string.Equals(Language, other.Language, StringComparison.Ordinal) &&
                string.Equals(Campaign, other.Campaign, StringComparison.Ordinal) &&
                string.Equals(ActiveRoutine, other.ActiveRoutine, StringComparison.Ordinal) &&
                string.Equals(ExecutionMode, other.ExecutionMode, StringComparison.Ordinal) &&
                Results == other.Results && CastingFirst == other.CastingFirst && Running == other.Running &&
                Held == other.Held && ClassicRunning == other.ClassicRunning && ClassicHeld == other.ClassicHeld;
        }

        public override bool Equals(object other) { return other is HudTooltipState && Equals((HudTooltipState)other); }
        public override int GetHashCode() { return Results; }
    }

    // When the four HUD tooltips are written: once when the HUD is built, all
    // of them when something they describe has changed, and the one under the
    // pointer as it enters. A frame in which nothing changed does no work.
    internal sealed class HudTooltipRefresh
    {
        internal static readonly string[] Buttons = { "setup", "long", "important", "short" };
        private readonly Func<HudTooltipState> _state;
        private readonly Func<IReadOnlyList<string>, IReadOnlyList<string>> _describe;
        private readonly Action<int, string> _show;
        private HudTooltipState _shown;
        private bool _written;

        internal HudTooltipRefresh(Func<HudTooltipState> state,
            Func<IReadOnlyList<string>, IReadOnlyList<string>> describe, Action<int, string> show)
        {
            _state = state;
            _describe = describe;
            _show = show;
        }

        internal void Tick()
        {
            HudTooltipState now = _state();
            if (_written && now.Equals(_shown)) return;
            // Noted first: a text that cannot be read is not retried each frame.
            _shown = now;
            _written = true;
            IReadOnlyList<string> texts = _describe(Buttons);
            for (int index = 0; index < Buttons.Length; index++) _show(index, texts[index]);
        }

        internal void Enter(int index)
        {
            if (index >= 0 && index < Buttons.Length) _show(index, Read(index));
        }

        internal string Read(int index) { return _describe(new[] { Buttons[index] })[0]; }
    }

    // The routine tooltips of the casting planner: how many castings the click
    // would try for the characters who are here, the run state and its stop
    // gesture, and the last press's result. It never compiles the plan,
    // discovers anything or starts a run; the click checks everything afresh.
    internal sealed class HudRoutineTooltips
    {
        private readonly Func<CastingWorkspaceSession> _session;
        private readonly Func<string> _loadedCampaign;
        private readonly Func<IEnumerable<string>> _partyUnitIds;
        private readonly Func<bool> _running;
        private readonly Func<bool> _held;
        private readonly Func<string> _activeRoutine;
        private readonly Dictionary<string, string> _lastPress = new Dictionary<string, string>(StringComparer.Ordinal);

        internal HudRoutineTooltips(Func<CastingWorkspaceSession> session, Func<string> loadedCampaign,
            Func<IEnumerable<string>> partyUnitIds, Func<bool> running, Func<bool> held, Func<string> activeRoutine)
        {
            _session = session;
            _loadedCampaign = loadedCampaign;
            _partyUnitIds = partyUnitIds;
            _running = running;
            _held = held;
            _activeRoutine = activeRoutine;
        }

        internal void Fill(ref HudTooltipState state)
        {
            CastingWorkspaceSession session = _session();
            state.Session = session;
            state.Plan = session == null ? null : session.Document;
            state.ExecutionMode = session == null ? null : session.ExecutionMode;
            state.Campaign = _loadedCampaign();
            state.Running = _running();
            state.Held = state.Running && _held();
            state.ActiveRoutine = state.Running ? _activeRoutine() : null;
            state.Results = Results;
        }

        // Changes with every result recorded or forgotten.
        internal int Results { get; private set; }

        internal void RecordPress(CastingWorkspaceSession session, string routineId, string result)
        {
            _lastPress[PressKey(session, routineId)] = result;
            Results++;
        }

        internal void ForgetPresses()
        {
            _lastPress.Clear();
            Results++;
        }

        internal IReadOnlyList<string> Describe(IEnumerable<string> routineIds)
        {
            if (_running())
            {
                string active = _activeRoutine();
                string waiting = _held() ? PlannerText.Get("run.root.waiting") : string.Empty;
                return routineIds.Select(id => waiting + (string.Equals(active, id, StringComparison.Ordinal)
                    ? PlannerText.Get("run.root.stop.active", PlainName(id))
                    : PlannerText.Get("run.root.stop.other"))).ToList();
            }
            CastingWorkspaceSession session = _session();
            // Final review B7: a session, or a press result, kept from another
            // campaign never describes the one now loaded.
            if (session != null && !string.Equals(session.CampaignId, _loadedCampaign(), StringComparison.Ordinal))
                session = null;
            // v1.2 section 5: the click itself authorizes the routine; the
            // tooltip never recomputes the plan.
            if (session == null)
                return routineIds.Select(id => CastingRunPresentation.RoutineTooltip(PlainName(id), null, null, null))
                    .ToList();
            // One read of the party and one count of the plan, however many
            // routines are asked for. No count when the party is unreadable.
            CurrentPartyCounts party = session.PartyCountsFor(_partyUnitIds());
            return routineIds.Select(id =>
            {
                string last;
                _lastPress.TryGetValue(PressKey(session, id), out last);
                return CastingRunPresentation.RoutineTooltip(session.RoutineDisplayName(id),
                    party == null ? (int?)null : party.CountIn(id), session.ExecutionMode, last,
                    party == null ? 0 : party.HiddenIn(id));
            }).ToList();
        }

        private static string PlainName(string routineId)
        {
            return char.ToUpperInvariant(routineId[0]) + routineId.Substring(1);
        }

        // A press result belongs to the campaign whose session produced it.
        private static string PressKey(CastingWorkspaceSession session, string routineId)
        {
            return (session == null ? string.Empty : session.CampaignId) + "|" + routineId;
        }
    }
}
