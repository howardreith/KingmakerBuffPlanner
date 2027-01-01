using System;
using System.Collections.Generic;
using KingmakerBuffPlanner.Domain.Planning;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.UI;

// Only the test program compiles these: a test may name a temporary folder,
// production code must pass the storage it was given.
namespace KingmakerBuffPlanner.Persistence
{
    public sealed partial class CastingPlanRepository
    {
        public CastingPlanRepository(string folder) : this(ProfileStorage.Sandbox(folder)) { }
    }

    public sealed partial class ProfileRepository
    {
        public ProfileRepository(string folder) : this(ProfileStorage.Sandbox(folder)) { }
    }

    public sealed partial class CastingReviewStore
    {
        public CastingReviewStore(string folder) : this(ProfileStorage.Sandbox(folder)) { }
    }

    public sealed partial class PlannerModeStore
    {
        public PlannerModeStore(string folder) : this(ProfileStorage.Sandbox(folder)) { }
    }

    public sealed partial class CastingPlanMigrationService
    {
        public CastingPlanMigrationService(string folder) : this(ProfileStorage.Sandbox(folder)) { }
    }
}

namespace KingmakerBuffPlanner.UI
{
    public sealed partial class CastingWorkspaceSession
    {
        public CastingWorkspaceSession(string folder, string campaignId,
            ICastingDispatchBoundary dispatchBoundary = null,
            IDictionary<string, CastGroupingKind> legacyGroupings = null,
            Func<ClassicPlanInMemory> legacyProfile = null,
            PendingSessionRecovery recovery = null,
            Func<bool> isRunActive = null)
            : this(ProfileStorage.Sandbox(folder), campaignId, dispatchBoundary, legacyGroupings, legacyProfile,
                recovery, isRunActive) { }

        internal Planning.CastingAuthoringService AuthoringForTests { get { return _authoring; } }

        internal static string SavedIntentSignature(string folder, string campaignId, out string status)
        {
            return SavedIntentSignature(ProfileStorage.Sandbox(folder), campaignId, out status);
        }
    }
}
