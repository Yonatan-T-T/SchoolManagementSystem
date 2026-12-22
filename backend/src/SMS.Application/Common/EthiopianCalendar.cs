namespace SMS.Application.Common;

/// <summary>
/// The Ethiopian calendar: 12 months of 30 days and a 13th month (Pagume) of 5 days, or 6 in the year before a Gregorian leap
/// year. Used to print both calendars on report cards (question Q5). Screens stay Gregorian.
/// </summary>
public static class EthiopianCalendar
{
    // Calendrical Calculations (Reingold and Dershowitz): the Ethiopic epoch, 29 August 8 C.E. (Julian), as a fixed day number
    // where 1 January 1 C.E. (Gregorian) is day 1.
    private const int Epoch = 2796;

    public static readonly IReadOnlyList<string> MonthNames =
    [
        "Meskerem", "Tikimt", "Hidar", "Tahsas", "Tir", "Yekatit", "Megabit", "Miyazia", "Ginbot", "Sene", "Hamle", "Nehase", "Pagume",
    ];

    private static int FixedFrom(int year, int month, int day) => Epoch - 1 + 365 * (year - 1) + year / 4 + 30 * (month - 1) + day;

    public static (int Year, int Month, int Day) FromGregorian(DateOnly date)
    {
        int fixedDay = date.DayNumber + 1;
        int year = (int)Math.Floor((4.0 * (fixedDay - Epoch) + 1463) / 1461);
        int month = (fixedDay - FixedFrom(year, 1, 1)) / 30 + 1;
        int day = fixedDay + 1 - FixedFrom(year, month, 1);
        return (year, month, day);
    }

    public static DateOnly ToGregorian(int year, int month, int day) => DateOnly.FromDayNumber(FixedFrom(year, month, day) - 1);

    /// <summary>For example "Sene 30, 2018 E.C.".</summary>
    public static string Format(DateOnly date)
    {
        var (y, m, d) = FromGregorian(date);
        return $"{MonthNames[m - 1]} {d}, {y} E.C.";
    }

    /// <summary>For example "Sene 30, 2018 E.C. / 7 July 2026", or only the Gregorian date when the school turned the Ethiopian one off.</summary>
    public static string FormatBoth(DateOnly date, bool showEthiopian)
    {
        string gregorian = date.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        return showEthiopian ? $"{Format(date)} / {gregorian}" : gregorian;
    }
}
