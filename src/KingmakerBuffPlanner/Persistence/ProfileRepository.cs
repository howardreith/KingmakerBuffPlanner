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
    public sealed class ProfileLoadResult
    {
        internal ProfileLoadResult(BuffPlannerProfile profile, bool recovered, bool migrated, string sourcePath, string warning,
            string primarySha256 = null, PlanHold hold = PlanHold.None)
        {
            Hold = hold;
            Profile = profile;
            RecoveredFromBackup = recovered;
            Migrated = migrated;
            SourcePath = sourcePath ?? string.Empty;
            Warning = warning ?? string.Empty;
            PrimarySha256 = primarySha256;
        }

        // Re-review (focused): the SHA-256 of the primary file's bytes this
        // profile was read from; null when it came from a backup or is a new
        // default (the casting-first import binds the in-memory plan to it).
        public string PrimarySha256 { get; private set; }

        // Why no plan is shown although this is no new campaign.
        public PlanHold Hold { get; private set; }

        public BuffPlannerProfile Profile { get; private set; }
        public bool RecoveredFromBackup { get; private set; }
        public bool Migrated { get; private set; }
        public string SourcePath { get; private set; }
        public string Warning { get; private set; }
    }

    public sealed partial class ProfileRepository
    {
        private const int BackupCount = 3;
        private readonly ProfileStorage _storage;
        private readonly string _settingsDirectory;
        // The content of each campaign's plan file as this repository last
        // read or wrote it (empty: there was none).
        private readonly Dictionary<string, string> _seen = new Dictionary<string, string>(StringComparer.Ordinal);
        private const string Unread = "unread";

        public ProfileRepository(ProfileStorage storage)
        {
            if (storage == null) throw new ArgumentNullException("storage");
            _storage = storage;
            _settingsDirectory = storage.SettingsDirectory;
        }

        public ProfileLoadResult Load(string campaignId)
        {
            RequireCampaign(campaignId);
            if (!_storage.IsAvailable)
                return new ProfileLoadResult(BuffPlannerProfile.CreateDefault(campaignId), false, false,
                    string.Empty, string.Empty, null, PlanHold.StorageUnavailable);
            string primary = GetProfilePath(campaignId);
            _seen[campaignId] = Unread;
            if (_storage.IsUnfinished(CampaignHash(campaignId)))
                return new ProfileLoadResult(BuffPlannerProfile.CreateDefault(campaignId), false, false,
                    string.Empty, string.Empty, null, PlanHold.ReplacementUnfinished);
            var attempts = new List<string> { primary, PlanBackups.WaitingPath(primary) };
            for (int i = 1; i <= BackupCount; i++) attempts.Add(BackupPath(primary, i));
            string warning = string.Empty;
            bool sawAny = false;
            for (int i = 0; i < attempts.Count; i++)
            {
                string path = attempts[i];
                if (FileProbe.File(path) == PathPresence.Missing)
                {
                    if (i == 0) _seen[campaignId] = string.Empty;
                    continue;
                }
                sawAny = true;
                try
                {
                    bool migrated;
                    // Focused re-review: the hash is of the very bytes parsed.
                    byte[] raw = File.ReadAllBytes(path);
                    if (i == 0) _seen[campaignId] = Hashing.Sha256Bytes(raw);
                    string original = DecodeFileText(raw);
                    BuffPlannerProfile profile = Deserialize(original, campaignId, out migrated);
                    if (migrated)
                        ArchivePreMigrationOriginal(path, raw);
                    return new ProfileLoadResult(profile, i != 0, migrated, path, warning,
                        i == 0 ? Hashing.Sha256Bytes(raw) : null);
                }
                catch (Exception exception)
                {
                    // What is shown now is not that file's plan.
                    if (i == 0) _seen[campaignId] = Unread;
                    // The warning is logged: no path and no saved text in it.
                    warning = AppendWarning(warning, Path.GetFileName(path) + ": " + ReasonOf(exception));
                }
            }
            return new ProfileLoadResult(BuffPlannerProfile.CreateDefault(campaignId), false, false,
                string.Empty, warning, null, sawAny ? PlanHold.None
                    : _storage.HoldFor(CampaignHash(campaignId), PlanFamily.Classic));
        }

        // The planner's own reason code, or the kind of error: never the text
        // of a system message, which can name folders or saved values.
        private static string ReasonOf(Exception exception)
        {
            string code = exception is InvalidDataException ? exception.Message.Split(':')[0] : string.Empty;
            return code.Length != 0 && code.All(letter => (letter >= 'a' && letter <= 'z') || letter == '-')
                ? code : exception.GetType().Name;
        }

        internal static bool IsReadable(byte[] raw, string campaignId)
        {
            try
            {
                ReadForImport(DecodeFileText(raw), campaignId);
                return true;
            }
            catch (Exception) { return false; }
        }

        internal static bool IsNewer(byte[] raw)
        {
            try
            {
                JToken schema = JObject.Parse(DecodeFileText(raw))["schemaVersion"];
                return schema != null && schema.Type == JTokenType.Integer &&
                    (long)schema > BuffPlannerProfile.CurrentSchemaVersion;
            }
            catch (Exception) { return false; }
        }

        // The rotating .bak chain is overwritten by ordinary saves; a schema
        // migration preserves the exact original bytes once, outside that
        // chain, so a failed migration always leaves a recoverable
        // pre-migration file. An archive already at the name is reused only
        // when it holds exactly these bytes (review of rc4). The short name
        // keeps the full path far below MAX_PATH even under deep settings
        // directories.
        private void ArchivePreMigrationOriginal(string primary, byte[] original)
        {
            AtomicFile.WriteExactArchive(Path.GetDirectoryName(primary),
                "kbp-pre-schema-" + Path.GetFileName(primary)
                    .Replace("kingmaker-buff-planner-", string.Empty)
                    .Replace(".json", string.Empty), original);
        }

        // The text of a settings file exactly as File.ReadAllText reads it
        // (UTF-8, byte-order mark detected), from bytes already read.
        internal static string DecodeFileText(byte[] raw)
        {
            using (var reader = new StreamReader(new MemoryStream(raw), Encoding.UTF8, true))
                return reader.ReadToEnd();
        }

        internal static string TryHash(string path)
        {
            try { return Hashing.Sha256(path); }
            catch (Exception) { return null; }
        }

        public void Save(BuffPlannerProfile profile)
        {
            Validate(profile, profile == null ? null : profile.CampaignId);
            IDisposable alone;
            try { alone = _storage.Exclusive(CampaignHash(profile.CampaignId)); }
            catch (Exception exception)
            {
                LastSaveRefusal = "classic-plan-busy:" + exception.GetType().Name;
                return;
            }
            using (alone) SaveLocked(profile);
        }

        private void SaveLocked(BuffPlannerProfile profile)
        {
            string path = GetProfilePath(profile.CampaignId);
            if (_storage.IsUnfinished(CampaignHash(profile.CampaignId)))
            {
                LastSaveRefusal = "classic-plan-held:" + PlanHold.ReplacementUnfinished;
                return;
            }
            PathPresence presence = _storage.IsAvailable ? FileProbe.File(path) : PathPresence.Missing;
            string seen;
            _seen.TryGetValue(profile.CampaignId, out seen);
            // The complete plan that is open may be written again when its
            // file is gone; a default shown instead of a plan may not.
            PlanHold hold = presence == PathPresence.Missing && !AnyBackup(path) &&
                (string.IsNullOrEmpty(seen) || seen == Unread)
                ? _storage.HoldFor(CampaignHash(profile.CampaignId), PlanFamily.Classic) : PlanHold.None;
            if (hold != PlanHold.None || presence == PathPresence.Unreachable)
            {
                LastSaveRefusal = "classic-plan-held:" +
                    (hold == PlanHold.None ? PlanHold.OldCopyUnreachable : hold);
                return;
            }
            _storage.RequireWritable();
            Directory.CreateDirectory(_settingsDirectory);
            byte[] written = new UTF8Encoding(false).GetBytes(Serialize(profile));
            if (presence == PathPresence.Present)
            {
                byte[] raw = File.ReadAllBytes(path);
                try
                {
                    bool migrated;
                    Deserialize(DecodeFileText(raw), profile.CampaignId, out migrated);
                }
                catch (Exception exception)
                {
                    // Review K1 / charter §7.1: an unresolved (corrupt or
                    // newer-schema) primary is NEVER replaced by an ordinary
                    // save — not even by a recovered default. Its exact bytes
                    // are quarantined as evidence and the save is refused
                    // (recorded, not thrown: UI callbacks keep working).
                    // Replacement requires the explicit recovery operation
                    // ReplaceUnresolvedPrimary.
                    QuarantineUnreadablePrimary(path);
                    LastSaveRefusal = "legacy-primary-unresolved:" + ReasonOf(exception);
                    return;
                }
                // Another plan than the one that was opened (a second game, a
                // restored backup, a file that was locked then) is kept.
                if (seen != null && seen != Hashing.Sha256Bytes(raw))
                {
                    LastSaveRefusal = ChangedRefusal;
                    return;
                }
            }
            if (PlanBackups.IsWaiting(path))
            {
                PlanBackups.Rotate(path, BackupCount, raw => IsReadable(raw, profile.CampaignId), _storage.Log);
                if (PlanBackups.IsWaiting(path))
                {
                    LastSaveRefusal = "classic-plan-busy:backups";
                    return;
                }
            }
            LastSaveRefusal = null;
            PlanBackups.Store(path, written, BackupCount, raw => IsReadable(raw, profile.CampaignId), _storage.Log);
            _seen[profile.CampaignId] = Hashing.Sha256Bytes(written);
            _storage.NoteStored(CampaignHash(profile.CampaignId), PlanFamily.Classic);
        }

        internal bool AnyBackup(string primary)
        {
            return _storage.IsAvailable && (FileProbe.File(PlanBackups.WaitingPath(primary)) != PathPresence.Missing ||
                Enumerable.Range(1, BackupCount).Any(index =>
                FileProbe.File(BackupPath(primary, index)) != PathPresence.Missing));
        }

        internal const string ChangedRefusal = "classic-plan-changed";

        // Null after a successful save; the refusal reason otherwise.
        public string LastSaveRefusal { get; private set; }

        // Explicit, owner-directed recovery: quarantine the unresolved
        // primary's exact bytes, then replace it. Never called implicitly.
        public string ReplaceUnresolvedPrimary(BuffPlannerProfile profile)
        {
            Validate(profile, profile == null ? null : profile.CampaignId);
            string path = GetProfilePath(profile.CampaignId);
            string archive = File.Exists(path) ? QuarantineUnreadablePrimary(path) : null;
            Directory.CreateDirectory(_settingsDirectory);
            AtomicFile.WriteUtf8(path, Serialize(profile));
            LastSaveRefusal = null;
            return archive;
        }

        internal string QuarantineUnreadablePrimary(string primary)
        {
            byte[] bytes = File.ReadAllBytes(primary);
            string hash;
            using (SHA256 sha = SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(bytes))
                    .Replace("-", string.Empty).ToLowerInvariant();
            return AtomicFile.WriteExactArchive(Path.GetDirectoryName(primary),
                "kbp-unreadable-" + Path.GetFileName(primary)
                    .Replace("kingmaker-buff-planner-", string.Empty)
                    .Replace(".json", string.Empty) + "-" + hash.Substring(0, 16), bytes);
        }

        internal string GetProfilePath(string campaignId)
        {
            RequireCampaign(campaignId);
            return _storage.PathOf(
                "kingmaker-buff-planner-" + CampaignHash(campaignId) + ".json");
        }

        // The Classic loader's own strict reading of a Classic file, for the
        // casting-first import (final review B1): an older schema is migrated
        // in memory exactly as Load migrates it, and nothing is written.
        internal static BuffPlannerProfile ReadForImport(string json, string campaignId)
        {
            bool migrated;
            return Deserialize(json, campaignId, out migrated);
        }

        private static BuffPlannerProfile Deserialize(string json, string campaignId, out bool migrated)
        {
            RejectDuplicateProperties(json);
            JObject document = JObject.Parse(json);
            migrated = ProfileMigrator.Migrate(document);
            var settings = Settings();
            settings.MissingMemberHandling = MissingMemberHandling.Error;
            BuffPlannerProfile profile = document.ToObject<BuffPlannerProfile>(JsonSerializer.Create(settings));
            Validate(profile, campaignId);
            return profile;
        }

        private static string Serialize(BuffPlannerProfile profile)
        {
            return JsonConvert.SerializeObject(profile, Formatting.Indented, Settings()) + Environment.NewLine;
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

        private static void Validate(BuffPlannerProfile profile, string campaignId)
        {
            if (profile == null) throw new InvalidDataException("profile-null");
            if (profile.SchemaVersion != BuffPlannerProfile.CurrentSchemaVersion)
                throw new InvalidDataException("schema-version");
            RequireCampaign(profile.CampaignId);
            if (campaignId != null && !string.Equals(profile.CampaignId, campaignId, StringComparison.Ordinal))
                throw new InvalidDataException("campaign-id-mismatch");
            if (profile.Routines == null || profile.ProviderPreferences == null ||
                profile.HiddenSourceIds == null || profile.Ui == null || profile.Execution == null)
                throw new InvalidDataException("required-profile-section-null");
            RequireUnique(profile.Routines.Select(r => r == null ? null : r.RoutineId), "routine-id");
            RequireUnique(profile.ProviderPreferences.Select(p => p == null ? null : p.ProviderKey), "provider-key");
            if (profile.ProviderPreferences.Any(preference =>
                    (preference.Priority != null && preference.Priority.Value < 0) ||
                    (preference.MaximumCasts != null &&
                        preference.MaximumCasts.Value < 1)))
                throw new InvalidDataException("invalid-provider-preference");
            foreach (RoutineProfile routine in profile.Routines)
            {
                if (string.IsNullOrWhiteSpace(routine.Name) || routine.Assignments == null)
                    throw new InvalidDataException("invalid-routine");
                RequireUnique(routine.Assignments.Select(a => a == null ? null : a.SourceId), "source-id");
                var assignmentIds = new List<string>();
                var assignmentOrders = new List<int>();
                foreach (SourceAssignmentProfile assignment in routine.Assignments)
                {
                    if (assignment.Ability == null || assignment.IgnoredPresenceMarkers == null ||
                        assignment.CastingAssignments == null)
                        throw new InvalidDataException("invalid-assignment");
                    assignment.Ability.ToKey();
                    foreach (CastingAssignmentProfile casting in assignment.CastingAssignments)
                    {
                        if (casting == null || string.IsNullOrWhiteSpace(casting.AssignmentId) ||
                            casting.TargetUnitIds == null || casting.Enhancements == null)
                            throw new InvalidDataException("invalid-casting-assignment");
                        assignmentIds.Add(casting.AssignmentId);
                        assignmentOrders.Add(casting.Order);
                        RequireUnique(casting.TargetUnitIds, "assignment-target-unit-id");
                        RequireUnique(casting.Enhancements.Select(e =>
                            e == null ? null : e.EnhancementId), "assignment-enhancement-id");
                        foreach (EnhancementSelectionProfile selection in casting.Enhancements)
                            if (selection == null ||
                                string.IsNullOrWhiteSpace(selection.EnhancementId))
                                throw new InvalidDataException("invalid-enhancement-selection");
                    }
                }
                RequireUnique(assignmentIds, "assignment-id");
                // The routine-wide allocation order must be an explicit total
                // order: duplicates would make allocation depend on iteration
                // details instead of configuration.
                if (assignmentOrders.Distinct().Count() != assignmentOrders.Count)
                    throw new InvalidDataException("duplicate-assignment-order");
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

        private static string BackupPath(string primary, int index) { return primary + ".bak" + index; }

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
                        if (properties.Count == 0 || !properties.Peek().Add((string)reader.Value))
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

    internal static class ProfileMigrator
    {
        internal static bool Migrate(JObject document)
        {
            JToken schema = document["schemaVersion"];
            if (schema == null || schema.Type != JTokenType.Integer) throw new InvalidDataException("schema-version-missing");
            int version = (int)schema;
            bool migrated = false;
            if (version == 1)
            {
                if (document["ui"] == null) document["ui"] = JObject.FromObject(UiProfile.Default());
                if (document["execution"] == null)
                    document["execution"] = JObject.FromObject(ExecutionProfile.Default());
                document["schemaVersion"] = 2;
                version = 2;
                migrated = true;
            }
            if (version == 2)
            {
                JObject ui = document["ui"] as JObject;
                if (ui == null) throw new InvalidDataException("ui-missing");
                string hotkey = (string)ui["hotkey"];
                if (string.IsNullOrWhiteSpace(hotkey) ||
                    string.Equals(hotkey, "F10", StringComparison.OrdinalIgnoreCase))
                    ui["hotkey"] = PlannerHotkeyText.Default;
                JObject execution = document["execution"] as JObject;
                if (execution == null) throw new InvalidDataException("execution-missing");
                if (execution["recastExisting"] == null) execution["recastExisting"] = false;
                document["hiddenSourceIds"] = new JArray();
                document["schemaVersion"] = 3;
                version = 3;
                migrated = true;
            }
            if (version == 3)
            {
                JArray routines = document["routines"] as JArray;
                if (routines == null) throw new InvalidDataException("routines-missing");
                foreach (JObject routine in routines.OfType<JObject>())
                {
                    JArray assignments = routine["assignments"] as JArray;
                    if (assignments == null) throw new InvalidDataException("assignments-missing");
                    foreach (JObject assignment in assignments.OfType<JObject>())
                        if (assignment["selectedEnhancementIds"] == null)
                            assignment["selectedEnhancementIds"] = new JArray();
                }
                document["schemaVersion"] = 4;
                version = 4;
                migrated = true;
            }
            if (version == 4)
            {
                JArray routines = document["routines"] as JArray;
                if (routines == null) throw new InvalidDataException("routines-missing");
                foreach (JObject routine in routines.OfType<JObject>())
                {
                    JArray assignments = routine["assignments"] as JArray;
                    if (assignments == null) throw new InvalidDataException("assignments-missing");
                    // Legacy planning allocated sources in source-ID order;
                    // migration makes exactly that order explicit per child so
                    // v5 allocation reproduces v4 results without guessing.
                    int order = 0;
                    foreach (JObject assignment in assignments.OfType<JObject>()
                        .OrderBy(item => (string)item["sourceId"], StringComparer.Ordinal))
                    {
                        JArray targets = assignment["wantedTargetUnitIds"] as JArray;
                        JArray enhancements = assignment["selectedEnhancementIds"] as JArray;
                        var children = new JArray();
                        var child = new JObject
                        {
                            ["assignmentId"] = "legacy-" + (string)assignment["sourceId"],
                            ["order"] = order++,
                            ["casterUnitId"] = null,
                            ["spellbookGuid"] = null,
                            ["providerKey"] = null,
                            ["targetUnitIds"] = targets ?? new JArray(),
                            ["enhancements"] = new JArray(
                                (enhancements ?? new JArray()).OfType<JValue>()
                                .Select(value => new JObject
                                {
                                    ["enhancementId"] = value,
                                    ["required"] = true
                                }))
                        };
                        children.Add(child);
                        assignment["castingAssignments"] = children;
                        assignment.Remove("wantedTargetUnitIds");
                        assignment.Remove("selectedEnhancementIds");
                    }
                }
                document["schemaVersion"] = 5;
                version = 5;
                migrated = true;
            }
            if (version != BuffPlannerProfile.CurrentSchemaVersion)
                throw new InvalidDataException("unsupported-schema-version:" + version);
            JArray hidden = document["hiddenSourceIds"] as JArray;
            if (hidden != null && hidden.Count != 0)
            {
                hidden.RemoveAll();
                migrated = true;
            }
            return migrated;
        }
    }

    internal static class PlannerHotkeyText
    {
        internal const string Default = "Ctrl+Shift+B";

        internal static void Validate(string value)
        {
            if (value != "Ctrl+Shift+B" && value != "Ctrl+Shift+P")
                throw new InvalidDataException("planner-hotkey");
        }
    }
}
