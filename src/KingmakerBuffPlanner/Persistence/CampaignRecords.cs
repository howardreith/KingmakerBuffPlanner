using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KingmakerBuffPlanner.Infrastructure;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KingmakerBuffPlanner.Persistence
{
    internal sealed class CampaignRecord
    {
        internal CampaignRecord()
        {
            Settled = new HashSet<string>(StringComparer.Ordinal);
            ReplacingFiles = new HashSet<string>(StringComparer.Ordinal);
        }

        internal bool CastingStored { get; set; }
        internal bool ClassicStored { get; set; }
        // The content of old copies already taken over, or kept aside by the
        // player's choice: they are never offered as news again.
        internal HashSet<string> Settled { get; private set; }
        // An upgrade that was started with this copy and not finished.
        internal string Copying { get; set; }
        // The recovery copy an unfinished upgrade takes this campaign from;
        // enough to finish it after the old folder itself is gone.
        internal string CopyingFrom { get; set; }
        // An old plan that is there but could not be taken over: without it
        // the campaign is not a new one, also after the old folder is gone.
        internal bool CastingHeld { get; set; }
        internal bool ClassicHeld { get; set; }
        // A replacement the player confirmed and that is not finished: the
        // content of the new plan, and the recovery copy of the files before
        // it (null when there were none).
        internal string Replacing { get; set; }
        internal string ReplacedCopy { get; set; }
        // Every file the replacement writes, as "name:content".
        internal HashSet<string> ReplacingFiles { get; private set; }
        // There is a record, but it cannot be read: something was stored.
        internal bool Unreadable { get; set; }
    }

    // What was stored or taken over for each campaign, kept beside and not
    // inside UserSettings. It is evidence, never the plan: it can show that a
    // plan is missing only as long as the record itself survives.
    internal sealed class CampaignRecords
    {
        private const int SchemaVersion = 1;
        private readonly string _directory;

        internal CampaignRecords(string directory) { _directory = directory; }

        // The campaigns with a record, by hash.
        internal string[] Campaigns()
        {
            return FileProbe.Directory(_directory) == PathPresence.Missing ? new string[0]
                : Directory.GetFiles(_directory, "*.json").Select(Path.GetFileNameWithoutExtension)
                    .Where(name => name.Length == 24 && name.All(Uri.IsHexDigit)).ToArray();
        }

        internal CampaignRecord Read(string name)
        {
            var record = new CampaignRecord();
            string path = PathFor(name);
            switch (FileProbe.File(path))
            {
                case PathPresence.Missing:
                    record.Unreadable = FileProbe.Directory(_directory) == PathPresence.Unreachable;
                    return record;
                case PathPresence.Unreachable:
                    record.Unreadable = true;
                    return record;
            }
            try
            {
                JObject root = JObject.Parse(File.ReadAllText(path));
                if (root.Value<int?>("schemaVersion") != SchemaVersion)
                    return new CampaignRecord { Unreadable = true };
                record.CastingStored = root.Value<bool?>("castingStored") == true;
                record.ClassicStored = root.Value<bool?>("classicStored") == true;
                record.Copying = root.Value<string>("copying");
                record.CopyingFrom = root.Value<string>("copyingFrom");
                record.CastingHeld = root.Value<bool?>("castingHeld") == true;
                record.ClassicHeld = root.Value<bool?>("classicHeld") == true;
                record.Replacing = root.Value<string>("replacing");
                record.ReplacedCopy = root.Value<string>("replacedCopy");
                foreach (JToken value in root["replacingFiles"] as JArray ?? new JArray())
                    record.ReplacingFiles.Add((string)value);
                foreach (JToken value in (JArray)root["settledCopies"]) record.Settled.Add((string)value);
                return record;
            }
            catch (Exception) { return new CampaignRecord { Unreadable = true }; }
        }

        internal void Update(string name, Action<CampaignRecord> change)
        {
            CampaignRecord record = Read(name);
            // A record of a newer planner, or a damaged one, keeps its bytes.
            if (record.Unreadable) throw new InvalidDataException("campaign-record-unreadable");
            change(record);
            Directory.CreateDirectory(_directory);
            AtomicFile.WriteUtf8(PathFor(name), new JObject
            {
                { "schemaVersion", SchemaVersion },
                { "castingStored", record.CastingStored },
                { "classicStored", record.ClassicStored },
                { "copying", record.Copying },
                { "copyingFrom", record.CopyingFrom },
                { "castingHeld", record.CastingHeld },
                { "classicHeld", record.ClassicHeld },
                { "replacing", record.Replacing },
                { "replacedCopy", record.ReplacedCopy },
                { "replacingFiles", new JArray(record.ReplacingFiles.OrderBy(value => value, StringComparer.Ordinal)
                    .Cast<object>().ToArray()) },
                { "settledCopies", new JArray(record.Settled.OrderBy(value => value, StringComparer.Ordinal)
                    .Cast<object>().ToArray()) }
            }.ToString(Formatting.Indented));
        }

        // After the player's own choice: an unreadable record is kept under
        // another name and a new one is begun.
        internal void Replace(string name, Action<CampaignRecord> change)
        {
            string path = PathFor(name);
            if (Read(name).Unreadable && FileProbe.File(path) == PathPresence.Present)
            {
                AtomicFile.WriteExactArchive(_directory, name + ".unreadable", File.ReadAllBytes(path));
                File.Delete(path);
            }
            Update(name, change);
        }

        private string PathFor(string name) { return Path.Combine(_directory, name + ".json"); }
    }
}
