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
        internal CampaignRecord() { Settled = new HashSet<string>(StringComparer.Ordinal); }

        internal bool CastingStored { get; set; }
        internal bool ClassicStored { get; set; }
        // The content of old copies already taken over, or kept aside by the
        // player's choice: they are never offered as news again.
        internal HashSet<string> Settled { get; private set; }
        // An upgrade that was started with this copy and not finished.
        internal string Copying { get; set; }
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
