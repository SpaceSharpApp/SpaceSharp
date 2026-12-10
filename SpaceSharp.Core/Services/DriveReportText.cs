using System.Globalization;

namespace SpaceSharp.Services;

/// <summary>The report's numbers and dates as English text. A report reads the same whatever language the app is in, so nothing
/// here follows the current culture.</summary>
public static class DriveReportText
{
    private static readonly string[] Units = { "B", "KB", "MB", "GB", "TB", "PB" };
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;

    /// <summary>A byte count with binary units and no more digits than a reader takes in: two decimals below 10, one below 100,
    /// none above.</summary>
    /// <param name="bytes">A byte count; a negative one keeps its sign.</param>
    /// <returns>Text such as "290 GB", "58.4 GB" or "6.25 GB", with a decimal point.</returns>
    public static string Size(long bytes)
    {
        double value = bytes;
        int unit = 0;
        while (Math.Abs(value) >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        if (unit == 0)
        {
            return bytes.ToString(English) + " B";
        }

        double size = Math.Abs(value);
        string format = size < 10 ? "0.##" : size < 100 ? "0.#" : "0";
        return value.ToString(format, English) + " " + Units[unit];
    }

    /// <summary>A change in bytes with its sign written out.</summary>
    /// <param name="bytes">The change.</param>
    /// <returns>"+6.2 GB" or "−1.6 GB" with a true minus sign; "0 B" for no change.</returns>
    public static string Signed(long bytes) => bytes == 0 ? "0 B" : (bytes > 0 ? "+" : "−") + Size(Math.Abs(bytes));

    /// <summary>A count with thousands separated by commas.</summary>
    /// <param name="count">The count.</param>
    /// <returns>Text such as "412,806".</returns>
    public static string Count(long count) => count.ToString("N0", English);

    /// <summary>A count with the word for what is counted, in the singular for one.</summary>
    /// <param name="count">The count.</param>
    /// <param name="one">The word for one, such as "file".</param>
    /// <param name="many">The word for any other number, such as "files".</param>
    /// <returns>Text such as "1 file" or "14 files".</returns>
    public static string Counted(long count, string one, string many) => Count(count) + " " + (count == 1 ? one : many);

    /// <summary>A share as a whole percentage.</summary>
    /// <param name="share">The share, 0 to 1.</param>
    /// <returns>"28%"; "&lt;1%" for a share that is above zero and rounds to nothing.</returns>
    public static string Percent(double share)
    {
        double percent = Math.Clamp(share, 0, 1) * 100;
        if (percent > 0 && percent < 0.5)
        {
            return "<1%";
        }

        return Math.Round(percent, MidpointRounding.AwayFromZero).ToString("0", English) + "%";
    }

    /// <summary>A day, written out.</summary>
    /// <param name="local">The moment, in the time zone the reader is in.</param>
    /// <returns>Text such as "8 December 2026".</returns>
    public static string Day(DateTime local) => local.ToString("d MMMM yyyy", English);

    /// <summary>A day in its short form, for table cells.</summary>
    /// <param name="local">The moment, in the time zone the reader is in.</param>
    /// <returns>Text such as "8 Dec 2026".</returns>
    public static string ShortDay(DateTime local) => local.ToString("d MMM yyyy", English);

    /// <summary>A day and the time of day on the 24-hour clock.</summary>
    /// <param name="local">The moment, in the time zone the reader is in.</param>
    /// <returns>Text such as "8 December 2026, 10:42".</returns>
    public static string DayAndTime(DateTime local) => local.ToString("d MMMM yyyy, HH:mm", English);
}
