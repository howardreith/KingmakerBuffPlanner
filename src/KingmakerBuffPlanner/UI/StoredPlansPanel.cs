using System;
using System.Collections.Generic;
using System.Linq;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Persistence;

namespace KingmakerBuffPlanner.UI
{
    // The "Saved plans" part of the mod settings page, without its drawing:
    // where the plans are, which copies of the loaded campaign exist, and the
    // player's confirmed choice. The disk is read when the page first shows a
    // campaign and after an action, never per frame.
    internal sealed class StoredPlansPanel
    {
        private readonly ProfileStorage _storage;
        private readonly ProfileRecovery _recovery;
        private readonly Func<string> _campaign;
        // Why plans cannot be changed now (a routine runs), or null.
        private readonly Func<string> _busy;
        // Work of the open planner that is not on disk, or null.
        private readonly Func<CastingPlanProfile> _unsaved;
        private readonly Func<IDictionary<string, CastGroupingKind>> _groupings;
        // The plan on disk is another one now: drop what is in memory.
        private readonly Action _replaced;
        private string _shown;
        private bool _startNew;
        // The stored plan the question names.
        private string _asked;

        internal StoredPlansPanel(ProfileStorage storage, Func<string> campaign, Func<string> busy,
            Func<CastingPlanProfile> unsaved, Func<IDictionary<string, CastGroupingKind>> groupings, Action replaced)
        {
            _storage = storage ?? throw new ArgumentNullException("storage");
            _campaign = campaign ?? throw new ArgumentNullException("campaign");
            _busy = busy ?? (() => null);
            _unsaved = unsaved ?? (() => null);
            _groupings = groupings ?? (() => null);
            _replaced = replaced ?? (() => { });
            _recovery = new ProfileRecovery(storage);
            Candidates = new PlanCandidate[0];
        }

        internal bool HasFolders { get { return _storage.IsDurable; } }
        internal string PlansFolder { get { return _storage.SettingsDirectory; } }
        internal string ImportFolder { get { return _storage.ImportDirectory; } }
        internal IReadOnlyList<PlanCandidate> Candidates { get; private set; }
        internal string Current { get; private set; }
        internal string Message { get; private set; }
        // What Confirm would do, in words; null when nothing is asked.
        internal string Question { get; private set; }
        internal PlanCandidate Chosen { get; private set; }
        internal bool OffersKeep { get; private set; }
        internal bool OffersChoices { get { return _shown != null && _storage.IsDurable; } }

        // Called before drawing; cheap while the campaign stays the same.
        internal void Show()
        {
            string campaign = _campaign();
            if (string.IsNullOrWhiteSpace(campaign)) campaign = null;
            if (campaign == _shown && Current != null) return;
            _shown = campaign;
            Message = null;
            Look();
        }

        // Reads the stored plan and the offered copies again.
        internal void Look()
        {
            Cancel();
            Candidates = new PlanCandidate[0];
            OffersKeep = false;
            if (!_storage.IsDurable)
            {
                Current = PlannerText.Get(_storage.IsAvailable ? "storage.panel.testRun" : "storage.hold.unavailable");
                return;
            }
            if (_shown == null)
            {
                Current = PlannerText.Get("storage.panel.noCampaign");
                return;
            }
            ReadCurrent();
            Candidates = _recovery.Find(_shown);
            if (Candidates.All(value => !value.Imported))
                Message = _recovery.UnusableImports != 0 ? PlannerText.Get("storage.panel.importUnusable")
                    : _recovery.OtherCampaignImports ? PlannerText.Get("storage.panel.importOther") : Message;
        }

        // The plan as it is stored now: the planner may have saved since.
        private void ReadCurrent()
        {
            CastingPlanLoadResult loaded = new CastingPlanRepository(_storage).Load(_shown);
            OffersKeep = _storage.HasDifferingCopy(CastingPlanRepository.CampaignHashFor(_shown));
            Current = loaded.Profile != null
                ? PlannerText.Get(OffersKeep ? "storage.panel.currentDiffers" : "storage.panel.current",
                    loaded.Profile.Castings.Count, CastingPlanRepository.RoutineCounts(loaded.Profile))
                : PersistenceMessages.ForHold(loaded.Hold) ?? (loaded.Status == CastingPlanLoadStatus.Absent
                    ? PlannerText.Get("storage.panel.none") : PlannerText.Get("storage.panel.unreadable"));
            _asked = _recovery.StoredContent(_shown);
        }

        internal static string Describe(PlanCandidate candidate)
        {
            return PlannerText.Get(candidate.Imported ? "storage.copy.imported" : "storage.copy.kept",
                candidate.Written.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), candidate.Castings, candidate.Counts) +
                (candidate.Family == PlanFamily.Classic ? " " + PlannerText.Get("storage.copy.classic") : string.Empty) +
                (candidate.FromBackup ? " " + PlannerText.Get("storage.copy.backup") : string.Empty);
        }

        internal void Choose(PlanCandidate candidate)
        {
            Cancel();
            if (candidate == null || !OffersChoices) return;
            ReadCurrent();
            Chosen = candidate;
            Question = PlannerText.Get("storage.ask.use", Describe(candidate), Current);
        }

        internal void AskNew()
        {
            Cancel();
            if (!OffersChoices) return;
            ReadCurrent();
            _startNew = true;
            Question = PlannerText.Get("storage.ask.new", Current);
        }

        internal void Cancel()
        {
            Chosen = null;
            _startNew = false;
            Question = null;
        }

        internal void Keep()
        {
            if (!OffersKeep) return;
            bool kept = _recovery.KeepCurrent(_shown);
            Look();
            Message = PlannerText.Get(kept ? "storage.done.keep" : "storage.failed.keep");
        }

        // True when the stored plan is now the chosen one.
        internal bool Confirm()
        {
            if (Question == null) return false;
            PlanCandidate chosen = Chosen;
            bool startNew = _startNew;
            Cancel();
            string busy = _busy();
            // A question about one campaign is never answered for another.
            if (busy != null || _campaign() != _shown)
            {
                Message = busy ?? PlannerText.Get("storage.panel.noCampaign");
                return false;
            }
            if (_recovery.StoredContent(_shown) != _asked)
            {
                Look();
                Message = PlannerText.Get("storage.failed.changed");
                return false;
            }
            string failure = startNew ? _recovery.StartNew(_shown, _unsaved())
                : _recovery.Use(_shown, chosen, _groupings(), _unsaved());
            if (failure == null) _replaced();
            Look();
            Message = failure == null ? PlannerText.Get(startNew ? "storage.done.new" : "storage.done.use", Current)
                : failure == ProfileRecovery.Unfinished ? PlannerText.Get("storage.hold.unfinished")
                : PlannerText.Get("storage.failed", failure);
            return failure == null;
        }
    }
}
