using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace MacWin.Core;

public class CalendarEventItem
{
    public string Title { get; set; } = "";
    public DateTime StartLocal { get; set; }
    public DateTime EndLocal { get; set; }
    public bool IsAllDay { get; set; }
    public bool IsHoliday { get; set; }
    public string Location { get; set; } = "";
}

public class CalendarAgendaSnapshot
{
    public Dictionary<DateTime, List<string>> HolidaysByDate { get; } = new();
    public Dictionary<DateTime, List<CalendarEventItem>> EventsByDate { get; } = new();
    public List<CalendarEventItem> UpcomingEvents { get; } = new();
    public bool HasCalendarFeed { get; set; }
}

public class CalendarService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public async Task<CalendarAgendaSnapshot> FetchAsync(string countryCode, IEnumerable<string> icsUrls)
    {
        var snap = new CalendarAgendaSnapshot();
        string cc = string.IsNullOrWhiteSpace(countryCode) ? "IN" : countryCode.Trim().ToUpperInvariant();

        // 1. Public Holidays (Nager.Date API, no key required)
        int year = DateTime.Now.Year;
        await FetchHolidaysForYearAsync(year, cc, snap);
        if (DateTime.Now.Month == 12)
            await FetchHolidaysForYearAsync(year + 1, cc, snap);

        // 2. Google Calendar .ics feeds
        var urls = icsUrls.Where(u => !string.IsNullOrWhiteSpace(u)).ToList();
        snap.HasCalendarFeed = urls.Count > 0;

        foreach (var url in urls)
        {
            try
            {
                string ics = await Http.GetStringAsync(url.Trim());
                ParseIcs(ics, snap);
            }
            catch { }
        }

        // 3. Merge user's local scheduled events
        foreach (var le in AppConfig.Current.LocalEvents)
        {
            var key = le.StartLocal.Date;
            if (!snap.EventsByDate.TryGetValue(key, out var list))
            {
                list = new List<CalendarEventItem>();
                snap.EventsByDate[key] = list;
            }
            list.Add(new CalendarEventItem
            {
                Title = le.Title,
                StartLocal = le.StartLocal,
                EndLocal = le.EndLocal,
                IsAllDay = le.IsAllDay
            });
        }

        // 4. Build UpcomingEvents (today through +14 days)
        DateTime today = DateTime.Now.Date;
        DateTime horizon = today.AddDays(14);

        var allUpcoming = new List<CalendarEventItem>();
        foreach (var kv in snap.EventsByDate)
        {
            if (kv.Key >= today && kv.Key <= horizon)
                allUpcoming.AddRange(kv.Value);
        }
        foreach (var kv in snap.HolidaysByDate)
        {
            if (kv.Key >= today && kv.Key <= horizon)
            {
                foreach (var hName in kv.Value)
                {
                    allUpcoming.Add(new CalendarEventItem
                    {
                        Title = hName,
                        StartLocal = kv.Key,
                        EndLocal = kv.Key.AddDays(1),
                        IsAllDay = true,
                        IsHoliday = true
                    });
                }
            }
        }

        snap.UpcomingEvents.AddRange(
            allUpcoming
                .Where(e => e.IsAllDay || e.EndLocal >= DateTime.Now)
                .OrderBy(e => e.StartLocal)
                .Take(8));

        return snap;
    }

    private static async Task FetchHolidaysForYearAsync(int year, string cc, CalendarAgendaSnapshot snap)
    {
        // Use Google's official public holiday .ics for major regions (covers India, US, UK, etc. completely)
        string? googleHolidayCal = cc switch
        {
            "IN" => "en.indian%23holiday%40group.v.calendar.google.com",
            "US" => "en.usa%23holiday%40group.v.calendar.google.com",
            "GB" or "UK" => "en.uk%23holiday%40group.v.calendar.google.com",
            "CA" => "en.canadian%23holiday%40group.v.calendar.google.com",
            "AU" => "en.australian%23holiday%40group.v.calendar.google.com",
            _ => null
        };

        if (googleHolidayCal != null)
        {
            try
            {
                string icsUrl = $"https://calendar.google.com/calendar/ical/{googleHolidayCal}/public/basic.ics";
                string ics = await Http.GetStringAsync(icsUrl);
                var temp = new CalendarAgendaSnapshot();
                ParseIcs(ics, temp);
                foreach (var kv in temp.EventsByDate)
                {
                    if (kv.Key.Year != year) continue;
                    foreach (var ev in kv.Value)
                    {
                        if (!snap.HolidaysByDate.TryGetValue(kv.Key, out var list))
                        {
                            list = new List<string>();
                            snap.HolidaysByDate[kv.Key] = list;
                        }
                        if (!list.Contains(ev.Title)) list.Add(ev.Title);
                    }
                }
                if (snap.HolidaysByDate.Count > 0) return;
            }
            catch { }
        }

        try
        {
            string url = $"https://date.nager.at/api/v3/PublicHolidays/{year}/{cc}";
            string json = await Http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return;

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                string? dateStr = item.GetProperty("date").GetString();
                string? name = item.TryGetProperty("localName", out var ln) ? ln.GetString() : null;
                if (string.IsNullOrWhiteSpace(name) && item.TryGetProperty("name", out var n))
                    name = n.GetString();

                if (DateTime.TryParseExact(dateStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) &&
                    !string.IsNullOrWhiteSpace(name))
                {
                    if (!snap.HolidaysByDate.TryGetValue(dt.Date, out var list))
                    {
                        list = new List<string>();
                        snap.HolidaysByDate[dt.Date] = list;
                    }
                    if (!list.Contains(name)) list.Add(name);
                }
            }
        }
        catch { }
    }

    private static void ParseIcs(string ics, CalendarAgendaSnapshot snap)
    {
        // Unfold RFC 5545 folded lines (CRLF/LF followed by space or tab)
        var rawLines = ics.Replace("\r\n", "\n").Split('\n');
        var lines = new List<string>();
        foreach (var l in rawLines)
        {
            if ((l.StartsWith(' ') || l.StartsWith('\t')) && lines.Count > 0)
                lines[^1] += l[1..];
            else
                lines.Add(l);
        }

        bool inEvent = false;
        string summary = "", location = "", rrule = "";
        DateTime start = DateTime.MinValue, end = DateTime.MinValue;
        bool isAllDay = false;

        DateTime windowStart = new(DateTime.Now.Year, DateTime.Now.Month, 1);
        DateTime windowEnd = windowStart.AddMonths(2);

        foreach (var line in lines)
        {
            if (line.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                inEvent = true;
                summary = "";
                location = "";
                rrule = "";
                start = DateTime.MinValue;
                end = DateTime.MinValue;
                isAllDay = false;
                continue;
            }
            if (line.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                if (inEvent && !string.IsNullOrWhiteSpace(summary) && start != DateTime.MinValue)
                {
                    if (end == DateTime.MinValue) end = isAllDay ? start.AddDays(1) : start.AddHours(1);
                    TimeSpan duration = end - start;

                    if (string.IsNullOrWhiteSpace(rrule))
                    {
                        AddEventInstance(snap, summary, location, start, end, isAllDay);
                    }
                    else
                    {
                        ExpandRRule(snap, summary, location, start, duration, isAllDay, rrule, windowStart, windowEnd);
                    }
                }
                inEvent = false;
                continue;
            }

            if (!inEvent) continue;

            int colonIdx = line.IndexOf(':');
            if (colonIdx <= 0) continue;

            string propPart = line[..colonIdx];
            string valPart = line[(colonIdx + 1)..];
            string propName = propPart.Split(';')[0].ToUpperInvariant();

            switch (propName)
            {
                case "SUMMARY":
                    summary = UnescapeIcsText(valPart);
                    break;
                case "LOCATION":
                    location = UnescapeIcsText(valPart);
                    break;
                case "RRULE":
                    rrule = valPart.Trim();
                    break;
                case "DTSTART":
                    (start, isAllDay) = ParseIcsDateTime(valPart, ExtractTzid(propPart));
                    break;
                case "DTEND":
                    (end, _) = ParseIcsDateTime(valPart, ExtractTzid(propPart));
                    break;
            }
        }
    }

    private static void AddEventInstance(CalendarAgendaSnapshot snap, string summary, string location, DateTime start, DateTime end, bool isAllDay)
    {
        var key = start.Date;
        if (!snap.EventsByDate.TryGetValue(key, out var list))
        {
            list = new List<CalendarEventItem>();
            snap.EventsByDate[key] = list;
        }
        list.Add(new CalendarEventItem
        {
            Title = summary,
            StartLocal = start,
            EndLocal = end,
            IsAllDay = isAllDay,
            Location = location
        });
    }

    private static void ExpandRRule(CalendarAgendaSnapshot snap, string summary, string location, DateTime start, TimeSpan duration, bool isAllDay, string rrule, DateTime windowStart, DateTime windowEnd)
    {
        var parts = rrule.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .Where(kv => kv.Length == 2)
            .ToDictionary(kv => kv[0].ToUpperInvariant(), kv => kv[1].ToUpperInvariant());

        if (!parts.TryGetValue("FREQ", out var freq))
        {
            AddEventInstance(snap, summary, location, start, start + duration, isAllDay);
            return;
        }

        int interval = parts.TryGetValue("INTERVAL", out var iv) && int.TryParse(iv, out var ivVal) && ivVal > 0 ? ivVal : 1;
        int count = parts.TryGetValue("COUNT", out var ct) && int.TryParse(ct, out var ctVal) ? ctVal : int.MaxValue;
        DateTime until = windowEnd;
        if (parts.TryGetValue("UNTIL", out var un))
        {
            var (uDt, _) = ParseIcsDateTime(un);
            if (uDt != DateTime.MinValue && uDt < until) until = uDt;
        }

        DateTime cur = start;
        int emitted = 0;
        int safety = 0;
        while (cur <= until && emitted < count && safety++ < 2000)
        {
            if (cur.Date >= windowStart.Date && cur.Date <= windowEnd.Date)
                AddEventInstance(snap, summary, location, cur, cur + duration, isAllDay);

            emitted++;
            cur = freq switch
            {
                "DAILY" => cur.AddDays(interval),
                "WEEKLY" => cur.AddDays(7 * interval),
                "MONTHLY" => cur.AddMonths(interval),
                "YEARLY" => cur.AddYears(interval),
                _ => windowEnd.AddDays(1)
            };
        }
    }

    private static string ExtractTzid(string propPart)
    {
        foreach (var seg in propPart.Split(';'))
        {
            if (seg.StartsWith("TZID=", StringComparison.OrdinalIgnoreCase))
                return seg[5..].Trim('"');
        }
        return "";
    }

    private static (DateTime Dt, bool AllDay) ParseIcsDateTime(string val, string tzid = "")
    {
        val = val.Trim();
        if (val.Length == 8 && DateTime.TryParseExact(val, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dOnly))
            return (dOnly, true);

        if (val.EndsWith('Z') && DateTime.TryParseExact(val, "yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utcDt))
            return (utcDt.ToLocalTime(), false);

        if (DateTime.TryParseExact(val, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            if (!string.IsNullOrWhiteSpace(tzid))
            {
                try
                {
                    TimeZoneInfo? tz = null;
                    if (TimeZoneInfo.TryConvertIanaIdToWindowsId(tzid, out var winId))
                        tz = TimeZoneInfo.FindSystemTimeZoneById(winId);
                    else
                        tz = TimeZoneInfo.FindSystemTimeZoneById(tzid);

                    if (tz != null)
                        return (TimeZoneInfo.ConvertTime(parsed, tz, TimeZoneInfo.Local), false);
                }
                catch { }
            }
            return (parsed, false);
        }

        return (DateTime.MinValue, false);
    }

    private static string UnescapeIcsText(string s) =>
        s.Replace("\\n", " ").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\").Trim();
}
