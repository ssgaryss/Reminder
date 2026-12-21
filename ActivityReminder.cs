using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace RestReminder
{
    public sealed class ReminderItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public bool IsDaily { get; set; }
        public int Minutes { get; set; } = 60;
        public bool RotateActivity { get; set; }

        [XmlIgnore]
        public string ScheduleText => IsDaily
            ? $"每天 {Minutes / 60:00}:{Minutes % 60:00}"
            : $"每 {Minutes} 分钟";
    }

    internal static class ReminderStore
    {
        private static readonly string DefaultPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RestReminder", "reminders.xml");
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(List<ReminderItem>));

        internal static List<ReminderItem> Load(string? path = null)
        {
            path ??= DefaultPath;
            if (!File.Exists(path))
                return new List<ReminderItem>
                {
                    new ReminderItem { Id = "bedtime", Title = "该休息了", IsDaily = true, Minutes = 23 * 60 },
                    new ReminderItem { Id = "activity", Title = "起来活动", Minutes = 60, RotateActivity = true }
                };

            try
            {
                using var stream = File.OpenRead(path);
                using var reader = XmlReader.Create(stream, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                });
                var items = (List<ReminderItem>)Serializer.Deserialize(reader);
                Validate(items);
                return items;
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is XmlException)
            {
                throw new InvalidDataException("提醒配置文件格式错误。", ex);
            }
        }

        internal static void Save(List<ReminderItem> items, string? path = null)
        {
            Validate(items);
            path = Path.GetFullPath(path ?? DefaultPath);
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            // The temporary file and target must be on the same volume for atomic replacement.
            string temp = Path.Combine(directory, Path.GetRandomFileName());
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    Serializer.Serialize(stream, items);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private static void Validate(List<ReminderItem> items)
        {
            if (items == null) throw new InvalidDataException("无法读取提醒列表。");
            var ids = new HashSet<string>();
            foreach (var item in items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id))
                    throw new InvalidDataException("提醒编号缺失或重复。");
                if (string.IsNullOrWhiteSpace(item.Title))
                    throw new InvalidDataException("提醒内容不能为空。");
                if (item.IsDaily ? item.Minutes < 0 || item.Minutes >= 1440 : item.Minutes <= 0 || item.Minutes > 1440)
                    throw new InvalidDataException($"“{item.Title}”的提醒时间无效。");
            }
        }
    }

    internal sealed class ReminderClock
    {
        private sealed class Entry
        {
            internal readonly ReminderItem Item;
            // Snapshot the schedule because the UI may edit an existing item in place.
            internal readonly bool Daily;
            internal readonly int Minutes;
            internal DateTime Due;

            internal Entry(ReminderItem item)
            {
                Item = item;
                Daily = item.IsDaily;
                Minutes = item.Minutes;
            }

            internal DateTime Next(DateTime now)
            {
                if (!Daily) return now.AddMinutes(Minutes);
                var today = now.Date.AddMinutes(Minutes);
                return today > now ? today : today.AddDays(1);
            }
        }

        private Dictionary<string, Entry> entries = new Dictionary<string, Entry>();

        internal void Sync(List<ReminderItem> items, DateTime now)
        {
            var updated = new Dictionary<string, Entry>();
            foreach (var item in items)
            {
                if (!item.Enabled) continue;
                var entry = new Entry(item);
                entry.Due = entries.TryGetValue(item.Id, out var previous) &&
                    previous.Daily == entry.Daily && previous.Minutes == entry.Minutes
                    ? previous.Due : entry.Next(now);
                updated.Add(item.Id, entry);
            }
            entries = updated;
        }

        internal List<ReminderItem> Tick(DateTime now)
        {
            var due = new List<ReminderItem>();
            foreach (var entry in entries.Values)
            {
                if (entry.Due > now) continue;
                due.Add(entry.Item);
                // Keep the cadence through small timer delays without replaying missed reminders.
                entry.Due = entry.Daily ? entry.Next(now) : entry.Due.AddMinutes(entry.Minutes);
                if (entry.Due <= now) entry.Due = entry.Next(now);
            }
            return due;
        }

        internal void Snooze(ReminderItem item, DateTime now)
        {
            if (entries.TryGetValue(item.Id, out var entry)) entry.Due = now.AddMinutes(5);
        }

        internal void Reset(DateTime now)
        {
            foreach (var entry in entries.Values) entry.Due = entry.Next(now);
        }

        internal DateTime? NextDue(ReminderItem item) =>
            entries.TryGetValue(item.Id, out var entry) ? entry.Due : null;
    }
}
