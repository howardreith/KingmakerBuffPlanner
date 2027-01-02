using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using KingmakerBuffPlanner.Infrastructure;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace KingmakerBuffPlanner.Persistence
{
    public enum CastingPlanLoadStatus
    {
        Absent,
        Loaded,
        RecoveredFromBackup,
        UnsupportedSchema,
        Corrupt,
        // Files are there, or may be, but cannot be opened now.
        Unreachable,
        // No plan file here, and it is known that this is no new campaign.
        Held
    }

    public sealed class CastingPlanLoadResult
    {
        internal CastingPlanLoadResult(
            CastingPlanLoadStatus status, CastingPlanProfile profile,
            string sourcePath, string warning, PlanHold hold = PlanHold.None)
        {
            Hold = hold;
            Status = status;
            Profile = profile;
            SourcePath = sourcePath ?? string.Empty;
            Warning = warning ?? string.Empty;
        }

        public CastingPlanLoadStatus Status { get; private set; }
        public CastingPlanProfile Profile { get; private set; }
        public string SourcePath { get; private set; }
        public string Warning { get; private set; }
        // Why the plan is held (status Held only).
        public PlanHold Hold { get; private set; }
    }

    // Candidate-storage repository for the schema-6 casting plan. Failure
    // states are reported, never papered over: a corrupt or newer-schema
    // primary yields its status and leaves the bytes untouched, and Save
    // refuses to overwrite a primary it cannot read or that carries a newer
    // schema. No default profile is ever fabricated over unresolved data.
    public sealed partial class CastingPlanRepository
    {
        private const int BackupCount = 3;
        private readonly ProfileStorage _storage;
        private readonly string _settingsDirectory;
        // The plan file as this repository last read or wrote it, per
        // campaign: its content hash, or empty when there was none.
        private readonly Dictionary<string, string> _seen = new Dictionary<string, string>(StringComparer.Ordinal);

        public CastingPlanRepository(ProfileStorage storage)
        {
            if (storage == null) throw new ArgumentNullException("storage");
            _storage = storage;
            _settingsDirectory = storage.SettingsDirectory;
        }

        public CastingPlanLoadResult Load(string campaignId)
        {
            RequireCampaign(campaignId);
            if (!_storage.IsAvailable)
                return new CastingPlanLoadResult(CastingPlanLoadStatus.Held, null, string.Empty,
                    "storage-unavailable:" + _storage.Reason, PlanHold.StorageUnavailable);
            string primary = GetProfilePath(campaignId);
            // Until the plan file was read, no save may replace it.
            _seen[campaignId] = Unread;
            if (_storage.IsUnfinished(CampaignHash(campaignId)))
                return new CastingPlanLoadResult(CastingPlanLoadStatus.Held, null, string.Empty,
                    "held:" + PlanHold.ReplacementUnfinished, PlanHold.ReplacementUnfinished);
            var attempts = new List<string> { primary, PlanBackups.WaitingPath(primary) };
            for (int i = 1; i <= BackupCount; i++) attempts.Add(BackupPath(primary, i));
            string warnings = string.Empty;
            bool sawAny = false;
            bool unreachable = false;
            foreach (string path in attempts)
            {
                PathPresence presence = FileProbe.File(path);
                if (presence == PathPresence.Missing)
                {
                    if (path == primary) _seen[campaignId] = string.Empty;
                    continue;
                }
                sawAny = true;
                string json;
                try
                {
                    byte[] raw = File.ReadAllBytes(path);
                    if (path == primary) _seen[campaignId] = Hashing.Sha256Bytes(raw);
                    json = ProfileRepository.DecodeFileText(raw);
                }
                catch (Exception exception)
                {
                    unreachable = true;
                    warnings = AppendWarning(warnings,
                        Path.GetFileName(path) + ":unreadable:" + exception.GetType().Name);
                    continue;
                }
                int schema;
                if (!TryReadSchemaVersion(json, out schema))
                {
                    warnings = AppendWarning(warnings,
                        Path.GetFileName(path) + ":schema-version-missing");
                    continue;
                }
                // A newer-schema file is reported as such and never silently
                // resolved through an older sibling or backup.
                // Focused re-review: files that could not be read before it are
                // still named.
                if (schema > CastingPlanProfile.CurrentSchemaVersion)
                    return new CastingPlanLoadResult(
                        CastingPlanLoadStatus.UnsupportedSchema, null, path,
                        AppendWarning(warnings, "schema-version-newer:" + schema));
                int revision = ReadFormatRevision(json);
                if (revision > CastingPlanProfile.CurrentFormatRevision)
                    return new CastingPlanLoadResult(
                        CastingPlanLoadStatus.UnsupportedSchema, null, path,
                        AppendWarning(warnings, "format-revision-newer:" + revision));
                try
                {
                    CastingPlanProfile profile = Deserialize(json, campaignId);
                    if (schema < CastingPlanProfile.CurrentSchemaVersion)
                        return new CastingPlanLoadResult(
                            CastingPlanLoadStatus.UnsupportedSchema, null, path,
                            "schema-version-older:" + schema + ":migration-pending");
                    return new CastingPlanLoadResult(
                        string.Equals(path, primary, StringComparison.Ordinal)
                            ? CastingPlanLoadStatus.Loaded
                            : CastingPlanLoadStatus.RecoveredFromBackup,
                        profile, path, warnings);
                }
                catch (Exception exception)
                {
                    warnings = AppendWarning(warnings,
                        Path.GetFileName(path) + ":invalid:" + exception.Message);
                }
            }
            // Files existed but none parsed: that is corruption with the
            // accumulated evidence, not an absent profile.
            if (sawAny)
                return new CastingPlanLoadResult(
                    unreachable ? CastingPlanLoadStatus.Unreachable : CastingPlanLoadStatus.Corrupt,
                    null, primary, warnings);
            PlanHold hold = _storage.HoldFor(CampaignHash(campaignId), PlanFamily.Casting);
            return hold == PlanHold.None
                ? new CastingPlanLoadResult(CastingPlanLoadStatus.Absent, null, string.Empty, warnings)
                : new CastingPlanLoadResult(CastingPlanLoadStatus.Held, null, string.Empty, "held:" + hold, hold);
        }

        // The plan file was there and could not be read.
        private const string Unread = "unread";

        // The plan file this repository works from, so that a session that
        // adopts unsaved work keeps refusing to write over another one.
        internal string SeenContent(string campaignId)
        {
            string seen;
            return _seen.TryGetValue(campaignId, out seen) ? seen : null;
        }

        internal void ExpectContent(string campaignId, string seen)
        {
            if (seen != null) _seen[campaignId] = seen;
        }

        public void Save(CastingPlanProfile profile)
        {
            Validate(profile, profile == null ? null : profile.CampaignId);
            _storage.RequireWritable();
            Directory.CreateDirectory(_settingsDirectory);
            using (_storage.Exclusive(CampaignHash(profile.CampaignId))) SaveLocked(profile);
        }

        private void SaveLocked(CastingPlanProfile profile)
        {
            string path = GetProfilePath(profile.CampaignId);
            string seen = SeenContent(profile.CampaignId);
            if (_storage.IsUnfinished(CampaignHash(profile.CampaignId)))
                throw new InvalidDataException("refusing-to-save-held-plan:" + PlanHold.ReplacementUnfinished);
            PathPresence presence = FileProbe.File(path);
            if (presence == PathPresence.Unreachable)
                throw new InvalidDataException("refusing-to-overwrite-unreachable-primary");
            if (seen == Unread && presence != PathPresence.Missing)
                throw new InvalidDataException("refusing-to-overwrite-changed-primary");
            int before = 0;
            if (presence == PathPresence.Missing)
            {
                // A plan this repository read or wrote itself may be written
                // again when its file is gone: it is the complete document.
                PlanHold hold = (string.IsNullOrEmpty(seen) || seen == Unread) && !AnyBackup(path)
                    ? _storage.HoldFor(CampaignHash(profile.CampaignId), PlanFamily.Casting) : PlanHold.None;
                if (hold != PlanHold.None) throw new InvalidDataException("refusing-to-save-held-plan:" + hold);
            }
            else
            {
                byte[] raw = File.ReadAllBytes(path);
                string previous = ProfileRepository.DecodeFileText(raw);
                int schema;
                if (!TryReadSchemaVersion(previous, out schema) ||
                    schema > CastingPlanProfile.CurrentSchemaVersion ||
                    ReadFormatRevision(previous) > CastingPlanProfile.CurrentFormatRevision)
                    throw new InvalidDataException(
                        "refusing-to-overwrite-unreadable-or-newer-primary");
                // A readable primary that names another campaign (a copied
                // or misplaced file) is never replaced by this campaign's
                // save (batch 3, section 11).
                string owner = ReadCampaignId(previous);
                if (owner != null && !string.Equals(owner, profile.CampaignId, StringComparison.Ordinal))
                    throw new InvalidDataException("refusing-to-overwrite-another-campaigns-primary");
                // A primary this repository cannot load for this campaign (an
                // unknown member, an invalid casting, a newer revision's
                // content) is never replaced or rotated (batch 3 review B1):
                // its bytes stay; the save is refused and reported.
                try
                {
                    before = Deserialize(previous, profile.CampaignId).Castings.Count;
                }
                catch (Exception exception)
                {
                    throw new InvalidDataException(
                        "refusing-to-overwrite-invalid-primary:" + exception.Message, exception);
                }
                // A valid plan this repository has never seen was written by
                // someone else (a restored backup, a second game): it is not
                // replaced by a plan that does not contain it.
                if (seen != null && seen != Hashing.Sha256Bytes(raw))
                    throw new InvalidDataException("refusing-to-overwrite-changed-primary");
            }
            byte[] written = new UTF8Encoding(false).GetBytes(Serialize(profile));
            PlanBackups.Store(path, written, BackupCount, raw => IsReadable(raw, profile.CampaignId), _storage.Log);
            _seen[profile.CampaignId] = Hashing.Sha256Bytes(written);
            _storage.NoteStored(CampaignHash(profile.CampaignId), PlanFamily.Casting);
            _storage.Log("[KBP-STORAGE] saved;family=casting;before=" + before + ";after=" + profile.Castings.Count +
                ";routines=" + RoutineCounts(profile) + ".");
        }

        private static bool AnyBackup(string primary)
        {
            return FileProbe.File(PlanBackups.WaitingPath(primary)) != PathPresence.Missing ||
                Enumerable.Range(1, BackupCount).Any(index =>
                    FileProbe.File(BackupPath(primary, index)) != PathPresence.Missing);
        }

        // Castings per routine in the plan's own order; no name is written.
        internal static string RoutineCounts(CastingPlanProfile profile)
        {
            return string.Join("/", profile.Routines.Select(routine => profile.Castings.Count(casting =>
                casting.RoutineId == routine.RoutineId).ToString()).ToArray());
        }

        // Whether these bytes are a plan of this campaign that this version
        // reads completely.
        internal static bool IsReadable(byte[] raw, string campaignId)
        {
            try
            {
                string json = ProfileRepository.DecodeFileText(raw);
                int schema;
                if (!TryReadSchemaVersion(json, out schema) || schema != CastingPlanProfile.CurrentSchemaVersion ||
                    ReadFormatRevision(json) > CastingPlanProfile.CurrentFormatRevision) return false;
                Deserialize(json, campaignId);
                return true;
            }
            catch (Exception) { return false; }
        }

        // Tells two campaigns apart in a log without naming either.
        internal static string CampaignMark(string campaignId)
        {
            return string.IsNullOrEmpty(campaignId) ? "none" : "#" + CampaignHashFor(campaignId).Substring(0, 6);
        }

        internal static string TextOf(CastingPlanProfile profile) { return Serialize(profile); }

        // WP3/WP4 (0.4.0): before the first write that drops retired 0.3.0
        // semantics (required group recipients, combat/fallback
        // preferences), the exact primary bytes are archived once beside it
        // (read back and compared). Null when there is no primary yet.
        internal string ArchiveRetiredSemanticsOnce(string campaignId)
        {
            return ArchivePrimaryOnce(campaignId, RetiredSemanticsArchiveLabel);
        }

        internal const string RetiredSemanticsArchiveLabel = ".pre-0.4.0";

        // 0.4.2: before the first write that moves class/fact abilities to
        // their own catalogue identity, the exact primary is archived (a
        // downgrade can restore it).
        internal const string SourceIdentityArchiveLabel = ".pre-0.4.2-source-identity";

        // 0.4.2: before each save that retires castings of a spell removed
        // from a spellbook, the exact primary is archived (distinct contents
        // take the next numbered or content-keyed name; none is overwritten).
        internal const string SpellbookRemovalArchiveLabel = ".pre-spellbook-removal";

        // The exact stored primary, archived beside it under one label
        // (read back and compared; an archive holding other bytes is never
        // overwritten). Null when there is no primary yet.
        internal string ArchivePrimaryOnce(string campaignId, string label)
        {
            if (string.IsNullOrWhiteSpace(label))
                throw new ArgumentException("Archive label is required.", "label");
            _storage.RequireWritable();
            string primary = GetProfilePath(campaignId);
            if (FileProbe.File(primary) == PathPresence.Missing) return null;
            return AtomicFile.WriteExactArchive(_settingsDirectory,
                Path.GetFileNameWithoutExtension(primary) + label,
                File.ReadAllBytes(primary));
        }

        internal string GetProfilePath(string campaignId)
        {
            RequireCampaign(campaignId);
            return _storage.PathOf(
                "kingmaker-buff-planner-casting-" + CampaignHash(campaignId) + ".json");
        }

        // Absent -> 0 (an earlier revision); non-integer -> int.MaxValue
        // (treated as unknown/newer, never guessed).
        private static int ReadFormatRevision(string json)
        {
            try
            {
                JToken token = JObject.Parse(json)["formatRevision"];
                if (token == null || token.Type == JTokenType.Null) return 0;
                if (token.Type != JTokenType.Integer) return int.MaxValue;
                long value = (long)token;
                return value < 0 || value > int.MaxValue ? int.MaxValue : (int)value;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static string ReadCampaignId(string json)
        {
            try
            {
                JToken token = JObject.Parse(json)["campaignId"];
                return token != null && token.Type == JTokenType.String ? (string)token : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool TryReadSchemaVersion(string json, out int schemaVersion)
        {
            schemaVersion = 0;
            try
            {
                JObject document = JObject.Parse(json);
                JToken token = document["schemaVersion"];
                if (token == null || token.Type != JTokenType.Integer) return false;
                schemaVersion = (int)token;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static CastingPlanProfile Deserialize(string json, string campaignId)
        {
            RejectDuplicateProperties(json);
            var settings = Settings();
            settings.MissingMemberHandling = MissingMemberHandling.Error;
            CastingPlanProfile profile = JsonConvert.DeserializeObject<CastingPlanProfile>(
                json, settings);
            Validate(profile, campaignId);
            // Re-derive the domain document: full constructor invariants are
            // part of read validation, not just write validation.
            profile.ToDocument();
            return profile;
        }

        private static string Serialize(CastingPlanProfile profile)
        {
            return JsonConvert.SerializeObject(profile, Formatting.Indented, Settings()) +
                Environment.NewLine;
        }

        private static JsonSerializerSettings Settings()
        {
            return new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Include,
                TypeNameHandling = TypeNameHandling.None,
                PreserveReferencesHandling = PreserveReferencesHandling.None,
                ReferenceLoopHandling = ReferenceLoopHandling.Error,
                Converters = new List<JsonConverter> { new StringEnumConverter() }
            };
        }

        private static void Validate(CastingPlanProfile profile, string campaignId)
        {
            if (profile == null) throw new InvalidDataException("profile-null");
            if (profile.SchemaVersion != CastingPlanProfile.CurrentSchemaVersion)
                throw new InvalidDataException("schema-version");
            RequireCampaign(profile.CampaignId);
            if (campaignId != null && !string.Equals(profile.CampaignId, campaignId,
                    StringComparison.Ordinal))
                throw new InvalidDataException("campaign-id-mismatch");
            if (profile.Routines == null || profile.Castings == null ||
                profile.Ui == null || profile.Execution == null)
                throw new InvalidDataException("required-profile-section-null");
            if (profile.Routines.Count == 0)
                throw new InvalidDataException("routines-empty");
            RequireUnique(profile.Routines.Select(value =>
                value == null ? null : value.RoutineId), "routine-id");
            var routineIds = new HashSet<string>(
                profile.Routines.Select(value => value.RoutineId), StringComparer.Ordinal);
            RequireUnique(profile.Castings.Select(value =>
                value == null ? null : value.CastingId), "casting-id");
            foreach (PlannedCastingProfile casting in profile.Castings)
            {
                if (casting == null || casting.Ability == null ||
                    casting.RequiredCoverageUnitIds == null ||
                    casting.TargetingModifiers == null ||
                    casting.Enhancements == null ||
                    casting.IgnoredPresenceMarkers == null)
                    throw new InvalidDataException("invalid-casting");
                if (!routineIds.Contains(casting.RoutineId))
                    throw new InvalidDataException("casting-routine-unknown:" + casting.CastingId);
                casting.Ability.ToKey();
            }
            if (profile.Ui.Scale < 0.5f || profile.Ui.Scale > 3.0f)
                throw new InvalidDataException("ui-scale");
            if (profile.Execution.Mode != "animated" && profile.Execution.Mode != "instant")
                throw new InvalidDataException("execution-mode");
            PlannerHotkeyText.Validate(profile.Ui.Hotkey);
        }

        private static void RequireUnique(IEnumerable<string> values, string label)
        {
            var list = values.ToList();
            if (list.Any(string.IsNullOrWhiteSpace) ||
                list.Distinct(StringComparer.Ordinal).Count() != list.Count)
                throw new InvalidDataException("duplicate-or-empty-" + label);
        }

        private static string BackupPath(string primary, int index)
        {
            return primary + ".bak" + index;
        }

        // The shared short campaign hash used in candidate file names.
        internal static string CampaignHashFor(string campaignId)
        {
            return CampaignHash(campaignId);
        }

        private static string CampaignHash(string campaignId)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(new UTF8Encoding(false).GetBytes(campaignId));
                var result = new StringBuilder(24);
                for (int i = 0; i < 12; i++) result.Append(hash[i].ToString("x2"));
                return result.ToString();
            }
        }

        private static void RequireCampaign(string campaignId)
        {
            if (string.IsNullOrWhiteSpace(campaignId) || campaignId.Length > 512)
                throw new ArgumentException("Exact campaign ID is required.", "campaignId");
        }

        private static string AppendWarning(string current, string value)
        {
            return string.IsNullOrEmpty(current) ? value : current + " | " + value;
        }

        private static void RejectDuplicateProperties(string json)
        {
            var properties = new Stack<HashSet<string>>();
            using (var reader = new JsonTextReader(new StringReader(json)))
            {
                while (reader.Read())
                {
                    if (reader.TokenType == JsonToken.StartObject)
                        properties.Push(new HashSet<string>(StringComparer.Ordinal));
                    else if (reader.TokenType == JsonToken.PropertyName)
                    {
                        if (properties.Count == 0 ||
                            !properties.Peek().Add((string)reader.Value))
                            throw new InvalidDataException("duplicate-property");
                    }
                    else if (reader.TokenType == JsonToken.EndObject)
                    {
                        if (properties.Count == 0) throw new InvalidDataException("malformed-object");
                        properties.Pop();
                    }
                }
            }
            if (properties.Count != 0) throw new InvalidDataException("malformed-object");
        }
    }
}
