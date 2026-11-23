using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace NoNoStandalone
{
    internal sealed class CommandUsageEntry
    {
        public string Key;
        public int UseCount;
        public DateTime LastUsedAt;
        public bool Favorite;
    }

    internal static class CommandUsageStore
    {
        private static readonly object Gate = new object();
        private static readonly string StoreFile = Path.Combine(PanelStorage.Root, "command-usage.tsv");

        public static CommandUsageEntry Get(string key)
        {
            if (String.IsNullOrWhiteSpace(key))
            {
                return new CommandUsageEntry();
            }

            lock (Gate)
            {
                Dictionary<string, CommandUsageEntry> entries = LoadNoLock();
                CommandUsageEntry entry;
                if (entries.TryGetValue(key, out entry))
                {
                    return entry;
                }
            }

            return new CommandUsageEntry { Key = key };
        }

        public static void Record(string key)
        {
            if (String.IsNullOrWhiteSpace(key))
            {
                return;
            }

            lock (Gate)
            {
                Dictionary<string, CommandUsageEntry> entries = LoadNoLock();
                CommandUsageEntry entry;
                if (!entries.TryGetValue(key, out entry))
                {
                    entry = new CommandUsageEntry { Key = key };
                    entries.Add(key, entry);
                }

                entry.UseCount++;
                entry.LastUsedAt = DateTime.Now;
                SaveNoLock(entries);
            }
        }

        public static bool ToggleFavorite(string key)
        {
            if (String.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            lock (Gate)
            {
                Dictionary<string, CommandUsageEntry> entries = LoadNoLock();
                CommandUsageEntry entry;
                if (!entries.TryGetValue(key, out entry))
                {
                    entry = new CommandUsageEntry { Key = key };
                    entries.Add(key, entry);
                }

                entry.Favorite = !entry.Favorite;
                SaveNoLock(entries);
                return entry.Favorite;
            }
        }

        private static Dictionary<string, CommandUsageEntry> LoadNoLock()
        {
            Dictionary<string, CommandUsageEntry> entries = new Dictionary<string, CommandUsageEntry>(StringComparer.OrdinalIgnoreCase);
            List<string[]> rows = PanelStorage.LoadRows(StoreFile);
            for (int i = 0; i < rows.Count; i++)
            {
                string[] row = rows[i];
                if (row.Length < 4 || String.IsNullOrWhiteSpace(row[0]))
                {
                    continue;
                }

                int useCount;
                Int32.TryParse(row[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out useCount);
                CommandUsageEntry entry = new CommandUsageEntry();
                entry.Key = row[0];
                entry.UseCount = Math.Max(0, useCount);
                entry.LastUsedAt = PanelStorage.ParseDate(row[2]);
                entry.Favorite = String.Equals(row[3], "1", StringComparison.Ordinal);
                entries[entry.Key] = entry;
            }

            return entries;
        }

        private static void SaveNoLock(Dictionary<string, CommandUsageEntry> entries)
        {
            List<CommandUsageEntry> ordered = new List<CommandUsageEntry>(entries.Values);
            ordered.Sort(delegate(CommandUsageEntry left, CommandUsageEntry right)
            {
                if (left.Favorite != right.Favorite)
                {
                    return left.Favorite ? -1 : 1;
                }
                return right.LastUsedAt.CompareTo(left.LastUsedAt);
            });

            List<string[]> rows = new List<string[]>();
            int maximum = Math.Min(ordered.Count, 200);
            for (int i = 0; i < maximum; i++)
            {
                CommandUsageEntry entry = ordered[i];
                rows.Add(new string[]
                {
                    entry.Key ?? "",
                    entry.UseCount.ToString(CultureInfo.InvariantCulture),
                    PanelStorage.FormatDate(entry.LastUsedAt),
                    entry.Favorite ? "1" : "0"
                });
            }

            PanelStorage.SaveRows(StoreFile, rows);
        }
    }

    internal sealed class PinnedClipboardItem
    {
        public string Id;
        public string Text;
        public string Label;
        public DateTime CreatedAt;
        public DateTime LastUsedAt;
    }

    internal static class PinnedClipboardStore
    {
        private static readonly object Gate = new object();
        private static readonly string StoreFile = Path.Combine(PanelStorage.Root, "pinned-clipboard.tsv");

        public static event EventHandler Changed;

        public static List<PinnedClipboardItem> Load()
        {
            lock (Gate)
            {
                return LoadNoLock();
            }
        }

        public static PinnedClipboardItem FindByText(string text)
        {
            if (String.IsNullOrEmpty(text))
            {
                return null;
            }

            lock (Gate)
            {
                List<PinnedClipboardItem> entries = LoadNoLock();
                for (int i = 0; i < entries.Count; i++)
                {
                    if (String.Equals(entries[i].Text, text, StringComparison.Ordinal))
                    {
                        return entries[i];
                    }
                }
            }

            return null;
        }

        public static PinnedClipboardItem Pin(string text, string label)
        {
            if (String.IsNullOrWhiteSpace(text))
            {
                throw new InvalidOperationException("没有可固定的文本内容。");
            }

            PinnedClipboardItem result;
            lock (Gate)
            {
                List<PinnedClipboardItem> entries = LoadNoLock();
                result = null;
                for (int i = 0; i < entries.Count; i++)
                {
                    if (String.Equals(entries[i].Text, text, StringComparison.Ordinal))
                    {
                        result = entries[i];
                        break;
                    }
                }

                if (result == null)
                {
                    result = new PinnedClipboardItem();
                    result.Id = Guid.NewGuid().ToString("N");
                    result.Text = text;
                    result.CreatedAt = DateTime.Now;
                    entries.Insert(0, result);
                }

                result.Label = String.IsNullOrWhiteSpace(label) ? CreateLabel(text) : label.Trim();
                result.LastUsedAt = DateTime.Now;
                SaveNoLock(entries);
            }

            RaiseChanged();
            return result;
        }

        public static bool Remove(string id)
        {
            if (String.IsNullOrWhiteSpace(id))
            {
                return false;
            }

            bool removed = false;
            lock (Gate)
            {
                List<PinnedClipboardItem> entries = LoadNoLock();
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    if (String.Equals(entries[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        entries.RemoveAt(i);
                        removed = true;
                    }
                }

                if (removed)
                {
                    SaveNoLock(entries);
                }
            }

            if (removed)
            {
                RaiseChanged();
            }
            return removed;
        }

        public static void Touch(string id)
        {
            if (String.IsNullOrWhiteSpace(id))
            {
                return;
            }

            lock (Gate)
            {
                List<PinnedClipboardItem> entries = LoadNoLock();
                for (int i = 0; i < entries.Count; i++)
                {
                    if (String.Equals(entries[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        entries[i].LastUsedAt = DateTime.Now;
                        SaveNoLock(entries);
                        return;
                    }
                }
            }
        }

        private static List<PinnedClipboardItem> LoadNoLock()
        {
            List<PinnedClipboardItem> entries = new List<PinnedClipboardItem>();
            List<string[]> rows = PanelStorage.LoadRows(StoreFile);
            for (int i = 0; i < rows.Count; i++)
            {
                string[] row = rows[i];
                if (row.Length < 5 || String.IsNullOrWhiteSpace(row[0]) || String.IsNullOrEmpty(row[1]))
                {
                    continue;
                }

                PinnedClipboardItem entry = new PinnedClipboardItem();
                entry.Id = row[0];
                entry.Text = row[1];
                entry.Label = row[2];
                entry.CreatedAt = PanelStorage.ParseDate(row[3]);
                entry.LastUsedAt = PanelStorage.ParseDate(row[4]);
                entries.Add(entry);
            }

            entries.Sort(delegate(PinnedClipboardItem left, PinnedClipboardItem right)
            {
                return right.LastUsedAt.CompareTo(left.LastUsedAt);
            });
            return entries;
        }

        private static void SaveNoLock(List<PinnedClipboardItem> entries)
        {
            List<string[]> rows = new List<string[]>();
            int maximum = Math.Min(entries.Count, 100);
            for (int i = 0; i < maximum; i++)
            {
                PinnedClipboardItem entry = entries[i];
                rows.Add(new string[]
                {
                    entry.Id ?? Guid.NewGuid().ToString("N"),
                    entry.Text ?? "",
                    entry.Label ?? CreateLabel(entry.Text),
                    PanelStorage.FormatDate(entry.CreatedAt),
                    PanelStorage.FormatDate(entry.LastUsedAt)
                });
            }

            PanelStorage.SaveRows(StoreFile, rows);
        }

        private static string CreateLabel(string text)
        {
            string value = (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            return value.Length <= 36 ? value : value.Substring(0, 36) + "...";
        }

        private static void RaiseChanged()
        {
            EventHandler handler = Changed;
            if (handler != null)
            {
                handler(null, EventArgs.Empty);
            }
        }
    }

    internal sealed class ReminderItem
    {
        public string Id;
        public string Text;
        public string NotePath;
        public DateTime CreatedAt;
        public DateTime DueAt;
        public DateTime NotifiedAt;
        public DateTime CompletedAt;

        public bool IsCompleted
        {
            get { return CompletedAt != DateTime.MinValue; }
        }
    }

    internal static class ReminderStore
    {
        private static readonly object Gate = new object();
        private static readonly string StoreFile = Path.Combine(PanelStorage.Root, "reminders.tsv");

        public static event EventHandler Changed;

        public static ReminderItem Add(string text, string notePath, DateTime dueAt)
        {
            ReminderItem item = new ReminderItem();
            item.Id = Guid.NewGuid().ToString("N");
            item.Text = text ?? "";
            item.NotePath = notePath ?? "";
            item.CreatedAt = DateTime.Now;
            item.DueAt = dueAt;

            lock (Gate)
            {
                List<ReminderItem> items = LoadNoLock();
                items.Add(item);
                SaveNoLock(items);
            }

            RaiseChanged();
            return item;
        }

        public static List<ReminderItem> Load(bool includeCompleted)
        {
            lock (Gate)
            {
                List<ReminderItem> items = LoadNoLock();
                if (includeCompleted)
                {
                    return items;
                }

                items.RemoveAll(delegate(ReminderItem item) { return item.IsCompleted; });
                return items;
            }
        }

        public static List<ReminderItem> TakeDue(DateTime now)
        {
            List<ReminderItem> due = new List<ReminderItem>();
            lock (Gate)
            {
                List<ReminderItem> items = LoadNoLock();
                for (int i = 0; i < items.Count; i++)
                {
                    ReminderItem item = items[i];
                    if (!item.IsCompleted && item.NotifiedAt == DateTime.MinValue && item.DueAt <= now)
                    {
                        item.NotifiedAt = now;
                        due.Add(item);
                    }
                }

                if (due.Count > 0)
                {
                    SaveNoLock(items);
                }
            }

            if (due.Count > 0)
            {
                RaiseChanged();
            }
            return due;
        }

        public static bool Complete(string id)
        {
            return Update(id, delegate(ReminderItem item)
            {
                item.CompletedAt = DateTime.Now;
            });
        }

        public static bool Snooze(string id, TimeSpan delay)
        {
            return Update(id, delegate(ReminderItem item)
            {
                item.DueAt = DateTime.Now.Add(delay);
                item.NotifiedAt = DateTime.MinValue;
                item.CompletedAt = DateTime.MinValue;
            });
        }

        public static bool Delete(string id)
        {
            if (String.IsNullOrWhiteSpace(id))
            {
                return false;
            }

            bool removed = false;
            lock (Gate)
            {
                List<ReminderItem> items = LoadNoLock();
                for (int i = items.Count - 1; i >= 0; i--)
                {
                    if (String.Equals(items[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        items.RemoveAt(i);
                        removed = true;
                    }
                }

                if (removed)
                {
                    SaveNoLock(items);
                }
            }

            if (removed)
            {
                RaiseChanged();
            }
            return removed;
        }

        private static bool Update(string id, Action<ReminderItem> update)
        {
            if (String.IsNullOrWhiteSpace(id) || update == null)
            {
                return false;
            }

            bool updated = false;
            lock (Gate)
            {
                List<ReminderItem> items = LoadNoLock();
                for (int i = 0; i < items.Count; i++)
                {
                    if (String.Equals(items[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        update(items[i]);
                        updated = true;
                        break;
                    }
                }

                if (updated)
                {
                    SaveNoLock(items);
                }
            }

            if (updated)
            {
                RaiseChanged();
            }
            return updated;
        }

        private static List<ReminderItem> LoadNoLock()
        {
            List<ReminderItem> items = new List<ReminderItem>();
            List<string[]> rows = PanelStorage.LoadRows(StoreFile);
            for (int i = 0; i < rows.Count; i++)
            {
                string[] row = rows[i];
                if (row.Length < 7 || String.IsNullOrWhiteSpace(row[0]))
                {
                    continue;
                }

                ReminderItem item = new ReminderItem();
                item.Id = row[0];
                item.Text = row[1];
                item.NotePath = row[2];
                item.CreatedAt = PanelStorage.ParseDate(row[3]);
                item.DueAt = PanelStorage.ParseDate(row[4]);
                item.NotifiedAt = ParseOptionalDate(row[5]);
                item.CompletedAt = ParseOptionalDate(row[6]);
                items.Add(item);
            }

            items.Sort(delegate(ReminderItem left, ReminderItem right)
            {
                if (left.IsCompleted != right.IsCompleted)
                {
                    return left.IsCompleted ? 1 : -1;
                }
                return left.DueAt.CompareTo(right.DueAt);
            });
            return items;
        }

        private static void SaveNoLock(List<ReminderItem> items)
        {
            items.Sort(delegate(ReminderItem left, ReminderItem right)
            {
                return left.DueAt.CompareTo(right.DueAt);
            });

            List<string[]> rows = new List<string[]>();
            for (int i = 0; i < items.Count; i++)
            {
                ReminderItem item = items[i];
                rows.Add(new string[]
                {
                    item.Id ?? Guid.NewGuid().ToString("N"),
                    item.Text ?? "",
                    item.NotePath ?? "",
                    PanelStorage.FormatDate(item.CreatedAt),
                    PanelStorage.FormatDate(item.DueAt),
                    FormatOptionalDate(item.NotifiedAt),
                    FormatOptionalDate(item.CompletedAt)
                });
            }

            PanelStorage.SaveRows(StoreFile, rows);
        }

        private static string FormatOptionalDate(DateTime value)
        {
            return value == DateTime.MinValue ? "" : PanelStorage.FormatDate(value);
        }

        private static DateTime ParseOptionalDate(string value)
        {
            return String.IsNullOrWhiteSpace(value) ? DateTime.MinValue : PanelStorage.ParseDate(value);
        }

        private static void RaiseChanged()
        {
            EventHandler handler = Changed;
            if (handler != null)
            {
                handler(null, EventArgs.Empty);
            }
        }
    }

    internal static class ReminderParser
    {
        private static readonly Regex MinutesAfter = new Regex(@"^(\d{1,4})\s*分钟后$", RegexOptions.Compiled);
        private static readonly Regex HoursAfter = new Regex(@"^(\d{1,3})\s*小时后$", RegexOptions.Compiled);
        private static readonly Regex MonthDayTime = new Regex(@"^(\d{1,2})[-/](\d{1,2})\s+(\d{1,2}):(\d{2})$", RegexOptions.Compiled);

        public static bool TryParse(string input, out string content, out DateTime? dueAt, out string error)
        {
            content = (input ?? "").Trim();
            dueAt = null;
            error = "";
            if (content.Length == 0)
            {
                error = "请输入要记录的内容。";
                return false;
            }

            int marker = content.LastIndexOf('@');
            if (marker <= 0 || marker >= content.Length - 1)
            {
                return true;
            }

            string suffix = content.Substring(marker + 1).Trim();
            DateTime parsed;
            if (TryParseDue(suffix, DateTime.Now, out parsed))
            {
                content = content.Substring(0, marker).Trim();
                if (content.Length == 0)
                {
                    error = "提醒前需要有记录内容。";
                    return false;
                }

                dueAt = parsed;
                return true;
            }

            if (LooksLikeReminderSuffix(suffix))
            {
                error = "无法识别提醒时间。可使用“@明天 10:00”“@30分钟后”或“@2026-08-08 10:00”。";
                return false;
            }

            return true;
        }

        internal static bool TryParseDue(string suffix, DateTime now, out DateTime dueAt)
        {
            dueAt = DateTime.MinValue;
            if (String.IsNullOrWhiteSpace(suffix))
            {
                return false;
            }

            string value = suffix.Trim();
            Match match = MinutesAfter.Match(value);
            if (match.Success)
            {
                int minutes = Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                dueAt = now.AddMinutes(minutes);
                return minutes > 0;
            }

            match = HoursAfter.Match(value);
            if (match.Success)
            {
                int hours = Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                dueAt = now.AddHours(hours);
                return hours > 0;
            }

            if (TryParseRelativeDay(value, "今天", now.Date, out dueAt) ||
                TryParseRelativeDay(value, "明天", now.Date.AddDays(1), out dueAt) ||
                TryParseRelativeDay(value, "后天", now.Date.AddDays(2), out dueAt))
            {
                return dueAt > now;
            }

            match = MonthDayTime.Match(value);
            if (match.Success)
            {
                int month = Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                int day = Int32.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                int hour = Int32.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
                int minute = Int32.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture);
                try
                {
                    dueAt = new DateTime(now.Year, month, day, hour, minute, 0);
                    if (dueAt <= now)
                    {
                        dueAt = dueAt.AddYears(1);
                    }
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            DateTime parsed;
            if (DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out parsed))
            {
                if (parsed.Year == 1)
                {
                    parsed = now.Date.Add(parsed.TimeOfDay);
                    if (parsed <= now)
                    {
                        parsed = parsed.AddDays(1);
                    }
                }
                dueAt = parsed;
                return dueAt > now;
            }

            return false;
        }

        private static bool TryParseRelativeDay(string value, string prefix, DateTime date, out DateTime dueAt)
        {
            dueAt = DateTime.MinValue;
            if (!value.StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase))
            {
                return false;
            }

            string timeText = value.Substring(prefix.Length).Trim();
            if (timeText.Length == 0)
            {
                dueAt = date.AddHours(9);
                return true;
            }

            TimeSpan time;
            if (!TimeSpan.TryParse(timeText, CultureInfo.CurrentCulture, out time) || time.TotalHours >= 24)
            {
                return false;
            }

            dueAt = date.Add(time);
            return true;
        }

        private static bool LooksLikeReminderSuffix(string suffix)
        {
            if (String.IsNullOrWhiteSpace(suffix))
            {
                return false;
            }

            char first = suffix.Trim()[0];
            return Char.IsDigit(first) ||
                suffix.StartsWith("今天", StringComparison.CurrentCultureIgnoreCase) ||
                suffix.StartsWith("明天", StringComparison.CurrentCultureIgnoreCase) ||
                suffix.StartsWith("后天", StringComparison.CurrentCultureIgnoreCase) ||
                suffix.IndexOf("分钟后", StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                suffix.IndexOf("小时后", StringComparison.CurrentCultureIgnoreCase) >= 0;
        }
    }

    internal static class FuzzyTextMatcher
    {
        public static int Score(string query, string candidate)
        {
            if (String.IsNullOrWhiteSpace(query))
            {
                return 100;
            }
            if (String.IsNullOrWhiteSpace(candidate))
            {
                return -1;
            }

            string q = query.Trim().ToLower(CultureInfo.CurrentCulture);
            string c = candidate.Trim().ToLower(CultureInfo.CurrentCulture);
            if (String.Equals(q, c, StringComparison.CurrentCulture))
            {
                return 1200;
            }
            if (c.StartsWith(q, StringComparison.CurrentCulture))
            {
                return 1000 - Math.Min(200, c.Length - q.Length);
            }

            int contains = c.IndexOf(q, StringComparison.CurrentCulture);
            if (contains >= 0)
            {
                return 800 - Math.Min(300, contains * 6);
            }

            int queryIndex = 0;
            int firstMatch = -1;
            int gaps = 0;
            int lastMatch = -1;
            for (int i = 0; i < c.Length && queryIndex < q.Length; i++)
            {
                if (c[i] != q[queryIndex])
                {
                    continue;
                }

                if (firstMatch < 0)
                {
                    firstMatch = i;
                }
                if (lastMatch >= 0)
                {
                    gaps += i - lastMatch - 1;
                }
                lastMatch = i;
                queryIndex++;
            }

            if (queryIndex != q.Length)
            {
                return -1;
            }

            return 500 - Math.Min(350, gaps * 8 + firstMatch * 4);
        }
    }

    internal static class ProductivitySelfTest
    {
        public static bool Run()
        {
            string content;
            DateTime? dueAt;
            string error;
            if (!ReminderParser.TryParse("检查构建 @明天 10:00", out content, out dueAt, out error) ||
                content != "检查构建" || !dueAt.HasValue)
            {
                return false;
            }

            if (!ReminderParser.TryParse("联系 dev@example.com", out content, out dueAt, out error) || dueAt.HasValue)
            {
                return false;
            }

            return FuzzyTextMatcher.Score("proj", "Open project") > 0 &&
                FuzzyTextMatcher.Score("xyz", "Open project") < 0;
        }
    }
}
