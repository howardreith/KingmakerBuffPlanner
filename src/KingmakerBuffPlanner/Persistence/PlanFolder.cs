using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using KingmakerBuffPlanner.Infrastructure;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KingmakerBuffPlanner.Persistence
{
    internal enum PlanFileKind
    {
        Casting,
        Classic,
        Review,
        Mode,
        // Archives, unfinished temporary files and renamed copies: kept, but
        // never read as a plan.
        Other
    }

    internal sealed class PlanFile
    {
        internal PlanFile(string name, PlanFileKind kind, string campaignHash, int backup, byte[] bytes, DateTime written)
        {
            Name = name;
            Kind = kind;
            CampaignHash = campaignHash;
            Backup = backup;
            Bytes = bytes;
            Written = written;
            Sha256 = bytes == null ? null : Hashing.Sha256Bytes(bytes);
        }

        internal string Name { get; private set; }
        internal PlanFileKind Kind { get; private set; }
        internal string CampaignHash { get; private set; }
        // 0 for the plan itself, 1 to 3 for its backups.
        internal int Backup { get; private set; }
        // Null when the file is there but could not be read.
        internal byte[] Bytes { get; private set; }
        internal string Sha256 { get; private set; }
        internal DateTime Written { get; private set; }

        private static readonly Regex PlanName = new Regex(
            @"^kingmaker-buff-planner-(casting-|review-)?([0-9a-f]{24})\.json(?:\.bak([1-3]))?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Null for a file that is not the planner's.
        internal static PlanFile Describe(string name, byte[] bytes, DateTime written)
        {
            if (string.Equals(name, PlannerModeStore.FileName, StringComparison.OrdinalIgnoreCase))
                return new PlanFile(name, PlanFileKind.Mode, null, 0, bytes, written);
            Match match = PlanName.Match(name);
            if (match.Success)
            {
                string family = match.Groups[1].Value.ToLowerInvariant();
                int backup = match.Groups[3].Success ? match.Groups[3].Value[0] - '0' : 0;
                PlanFileKind kind = family == "casting-" ? PlanFileKind.Casting
                    : family == "review-" ? PlanFileKind.Review : PlanFileKind.Classic;
                if (kind != PlanFileKind.Review || backup == 0)
                    return new PlanFile(name, kind, match.Groups[2].Value.ToLowerInvariant(), backup, bytes, written);
            }
            string bare = name.TrimStart('.');
            return bare.StartsWith("kingmaker-buff-planner-", StringComparison.OrdinalIgnoreCase) ||
                bare.StartsWith("kbp-", StringComparison.OrdinalIgnoreCase) ||
                bare.StartsWith("planner-mode", StringComparison.OrdinalIgnoreCase)
                ? new PlanFile(name, PlanFileKind.Other, null, 0, bytes, written) : null;
        }
    }

    // The planner's own files in one folder, read once. Other files are left
    // alone, and links are never followed.
    internal sealed class PlanFolder
    {
        private PlanFolder(List<PlanFile> files) { Files = files; }

        internal IReadOnlyList<PlanFile> Files { get; private set; }

        internal static PlanFolder Read(string directory, string onlyCampaign = null)
        {
            var files = new List<PlanFile>();
            foreach (string path in Directory.GetFiles(directory).OrderBy(value => value, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(path);
                PlanFile described = PlanFile.Describe(name, null, DateTime.MinValue);
                if (described == null || (onlyCampaign != null && described.CampaignHash != onlyCampaign)) continue;
                byte[] bytes = null;
                DateTime written = DateTime.MinValue;
                try
                {
                    if (!FileProbe.IsLink(path))
                    {
                        written = File.GetLastWriteTimeUtc(path);
                        bytes = File.ReadAllBytes(path);
                    }
                }
                catch (Exception) { bytes = null; }
                files.Add(PlanFile.Describe(name, bytes, written));
            }
            return new PlanFolder(files);
        }

        internal IEnumerable<string> Campaigns
        {
            get { return Files.Where(file => file.CampaignHash != null).Select(file => file.CampaignHash).Distinct(); }
        }

        internal List<PlanFile> Of(string campaignHash, PlanFileKind kind)
        {
            return Files.Where(file => file.CampaignHash == campaignHash && file.Kind == kind)
                .OrderBy(file => file.Backup).ToList();
        }

        // The exact campaign ID these files name, when it is the campaign of
        // their file name; null otherwise. It is never guessed.
        internal string CampaignId(string campaignHash)
        {
            return Files.Where(file => file.CampaignHash == campaignHash && file.Bytes != null)
                .Select(CampaignIdIn).FirstOrDefault(id => id != null &&
                    CastingPlanRepository.CampaignHashFor(id) == campaignHash);
        }

        internal static string CampaignIdIn(PlanFile file)
        {
            try
            {
                JToken value = JObject.Parse(ProfileRepository.DecodeFileText(file.Bytes))["campaignId"];
                string id = value != null && value.Type == JTokenType.String ? (string)value : null;
                return string.IsNullOrWhiteSpace(id) || id.Length > 512 ? null : id;
            }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------
        // Preserved copies
        // ------------------------------------------------------------------

        // A byte-for-byte copy under Recovery, in the layout of a player's own
        // backup. It is named by its content, read back and compared, and its
        // manifest is written last: a copy without one is unfinished and is
        // completed by the next attempt. Returns the folder of the files.
        internal static string Preserve(ProfileStorage storage, string label, IEnumerable<PlanFile> source)
        {
            List<PlanFile> files = source.Where(file => file.Bytes != null)
                .OrderBy(file => file.Name, StringComparer.Ordinal).ToList();
            var listing = new StringBuilder();
            foreach (PlanFile file in files) listing.Append(file.Name).Append('\n').Append(file.Sha256).Append('\n');
            string copy = Path.Combine(storage.RecoveryDirectory,
                label + "-" + Hashing.Sha256Text(listing.ToString()).Substring(0, 12));
            string settings = Path.Combine(copy, ProfileStorage.SettingsFolderName);
            Directory.CreateDirectory(settings);
            foreach (PlanFile file in files)
            {
                string target = Path.Combine(settings, file.Name);
                if (!Holds(target, file)) AtomicFile.WriteBytes(target, file.Bytes);
                if (!Holds(target, file)) throw new IOException("recovery-copy-differs");
                try { File.SetLastWriteTimeUtc(target, file.Written); }
                catch (Exception) { /* Only shown to the player. */ }
            }
            string manifest = Path.Combine(copy, "manifest.json");
            if (FileProbe.File(manifest) != PathPresence.Present)
                AtomicFile.WriteUtf8(manifest, new JObject
                {
                    { "schemaVersion", 1 },
                    { "source", label },
                    { "files", new JArray(files.Select(file => (object)new JObject
                        {
                            { "name", file.Name }, { "bytes", file.Bytes.Length }, { "sha256", file.Sha256 }
                        }).ToArray()) }
                }.ToString(Formatting.Indented));
            return settings;
        }

        internal static bool Holds(string path, PlanFile file)
        {
            return FileProbe.File(path) == PathPresence.Present &&
                Hashing.Sha256Bytes(File.ReadAllBytes(path)) == file.Sha256;
        }
    }
}
