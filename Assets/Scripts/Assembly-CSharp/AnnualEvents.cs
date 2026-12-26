using System;
using System.Globalization;

// Time values are on the same local clock as TFUtils.ServerTime.
internal static class AnnualEvents
{
    public static int Month(string category, string firstDay)
    {
        DateTime d;
        if (!DateTime.TryParseExact(firstDay, "dd/MM/yyyy", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out d) || d.Day != 1) return 0;
        if (category == "calendar_gift") return d.Month;
        if (category != "battle_level" && category != "battle_table" &&
            category != "battle_chair" && category != "menu_environment") return 0;
        return d.Month == 10 || d.Month == 12 ? d.Month : 0;
    }

    // Only repeat the legacy dated quests. Later one-off content keeps its own dates.
    public static bool Legacy(DateTime? start, DateTime? end)
    {
        if (!start.HasValue || !end.HasValue) return false;
        DateTime a = start.Value, b = end.Value;
        return (a == new DateTime(2015, 10, 16) && b == new DateTime(2015, 11, 16))
            || (a == new DateTime(2015, 12, 1) && b == new DateTime(2015, 12, 28))
            || (a == new DateTime(2016, 2, 1) && b == new DateTime(2016, 2, 29));
    }

    public static DateTime Project(DateTime template, int year)
    {
        // February's end is exclusive. Use the first of March in non-leap years.
        if (template.Month == 2 && template.Day == 29 && !DateTime.IsLeapYear(year))
            return new DateTime(year, 3, 1);
        return template.AddYears(year - template.Year);
    }

    public static bool InSeason(DateTime? start, DateTime? end, DateTime now)
    {
        return Legacy(start, end) && now >= Project(start.Value, now.Year)
            && now < Project(end.Value, now.Year);
    }

    // 2024 is the last complete premium calendar in db_GachaSchedule.
    // Project the end by the same number of years as the start. This keeps
    // the December–January interval intact even on January 1.
    public static bool RepeatChest(DateTime start, DateTime end, DateTime now,
                                   out DateTime activeStart, out DateTime activeEnd)
    {
        activeStart = activeEnd = default(DateTime);
        const int calendarYear = 2024;
        if (start.Year != calendarYear || now.Year <= calendarYear || end <= start) return false;
        int years = now.Year - calendarYear;
        if (start.AddYears(years) > now) years--;
        if (years <= 0 || end.Year + years > DateTime.MaxValue.Year) return false;
        activeStart = start.AddYears(years);
        activeEnd = end.AddYears(years);
        return activeStart <= now && now < activeEnd;
    }

    public static bool IsFestival(string party)
    {
        return party == "party_halloween" || party == "party_holiday";
    }

    public static DateTime ChestTime(string text)
    {
        return DateTimeOffset.Parse(text, CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces).LocalDateTime;
    }
}
