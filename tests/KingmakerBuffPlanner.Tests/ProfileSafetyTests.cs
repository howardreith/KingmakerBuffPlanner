using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using KingmakerBuffPlanner.Domain.Authoring;
using KingmakerBuffPlanner.Persistence;
using KingmakerBuffPlanner.UI;

namespace KingmakerBuffPlanner.Tests
{
    // Saved plans survive an access failure, a lost primary and a competing
    // writer: none of them may look like a new campaign or be replaced.
    internal static partial class Program
    {
        private static void RunProfileSafetyTests(string root)
        {
            Run("profile-safety-unreachable-folder-is-not-a-new-campaign", () => TestUnreachableFolder(root));
            Run("profile-safety-classic-backups-alone-are-not-an-empty-plan", () => TestClassicBackupOnly(root));
            Run("profile-safety-competing-write-is-not-replaced", () => TestCompetingWrite(root));
        }

        private static string SafetyDirectory(string root, string name)
        {
            string dir = Path.Combine(root, "safety-" + name);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            return dir;
        }

        // Runs the action while the current user may not read the folder.
        private static void WhileUnreachable(string directory, Action action)
        {
            var info = new DirectoryInfo(directory);
            var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User,
                FileSystemRights.ReadAndExecute | FileSystemRights.Write,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None,
                AccessControlType.Deny);
            DirectorySecurity security = info.GetAccessControl(AccessControlSections.Access);
            security.AddAccessRule(rule);
            info.SetAccessControl(security);
            try { action(); }
            finally
            {
                security.RemoveAccessRuleSpecific(rule);
                info.SetAccessControl(security);
            }
        }

        private static int StoredCastings(string directory, string campaign)
        {
            string primary = new CastingPlanRepository(directory).GetProfilePath(campaign);
            return Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(primary))["castings"].Count();
        }

        // Whether any plan file of the campaign still holds this many castings.
        private static bool AnyCopyHolds(string directory, string campaign, int castings)
        {
            string primary = new CastingPlanRepository(directory).GetProfilePath(campaign);
            return new[] { primary, primary + ".bak1", primary + ".bak2", primary + ".bak3" }.Where(File.Exists)
                .Any(path => Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(path))["castings"].Count() == castings);
        }

        private static void TestUnreachableFolder(string root)
        {
            string dir = SafetyDirectory(root, "unreachable");
            new CastingPlanRepository(dir).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            CastingWorkspaceSession session = null;
            WhileUnreachable(Path.Combine(dir, "UserSettings"),
                () => session = new CastingWorkspaceSession(dir, PartyCampaign));
            Expect(session.LoadStatus != CastingPlanLoadStatus.Absent,
                "a folder that could not be read was taken for a campaign without a plan");
            // The folder is readable again and the player edits on.
            foreach (string mode in new[] { "instant", "animated", "instant", "animated", "instant" })
                session.SetExecutionMode(mode);
            Expect(AnyCopyHolds(dir, PartyCampaign, 45) && StoredCastings(dir, PartyCampaign) == 45,
                "the 45 saved castings were replaced by the plan of a failed read");
        }

        private static void TestClassicBackupOnly(string root)
        {
            string dir = SafetyDirectory(root, "classic-backup");
            var classic = new ProfileRepository(dir);
            BuffPlannerProfile profile = ProfileFixture(PartyCampaign);
            classic.Save(profile);
            classic.Save(profile);
            File.Delete(classic.GetProfilePath(PartyCampaign));
            var session = new CastingWorkspaceSession(dir, PartyCampaign);
            Expect(session.SavesRefused && session.MigrationStatus != CastingMigrationStatus.LegacyAbsent,
                "a classic plan that is left only in its backups was reported as no plan at all");
        }

        private static void TestCompetingWrite(string root)
        {
            string dir = SafetyDirectory(root, "competing");
            var session = new CastingWorkspaceSession(dir, PartyCampaign);
            Expect(session.LoadStatus == CastingPlanLoadStatus.Absent, "fixture");
            // A restored backup (or a second game) writes the plan meanwhile.
            new CastingPlanRepository(dir).Save(CastingPlanProfile.FromDocument(CapitalDocument()));
            string path = new CastingPlanRepository(dir).GetProfilePath(PartyCampaign);
            byte[] stored = File.ReadAllBytes(path);
            session.SetExecutionMode(session.ExecutionMode == "instant" ? "animated" : "instant");
            Expect(File.ReadAllBytes(path).SequenceEqual(stored), "the other writer's 45 castings were replaced");
            Expect(session.AutosaveStatus.StartsWith("save-refused", StringComparison.Ordinal),
                "the refused save was not reported:" + session.AutosaveStatus);
        }
    }
}
