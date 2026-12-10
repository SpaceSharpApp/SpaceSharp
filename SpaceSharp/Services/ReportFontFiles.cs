using Avalonia.Platform;

namespace SpaceSharp.Services;

/// <summary>The report's font files, which travel inside the app: Inter from the Avalonia package the whole app is set in, and
/// the wordmark's Bricolage Grotesque from the app's own assets.</summary>
public static class ReportFontFiles
{
    private const string InterFolder = "avares://Avalonia.Fonts.Inter/Assets/";

    /// <summary>Opens one typeface's font file.</summary>
    /// <param name="font">The typeface.</param>
    /// <returns>The file as a stream the caller closes; null when the app's resources do not hold it, so the report falls back
    /// to a system font and is still written.</returns>
    public static Stream? Open(ReportFont font)
    {
        string address = font switch
        {
            ReportFont.Regular => InterFolder + "Inter-Regular.ttf",
            ReportFont.SemiBold => InterFolder + "Inter-SemiBold.ttf",
            ReportFont.Bold => InterFolder + "Inter-Bold.ttf",
            _ => "avares://SpaceSharp/Assets/Fonts/BricolageGrotesque-ExtraBold.ttf"
        };
        try
        {
            return AssetLoader.Open(new Uri(address));
        }
        catch (Exception ex) when (ex is FileNotFoundException or InvalidOperationException or ArgumentException)
        {
            // A font that is not in the resources is no reason to fail the report: a system font stands in.
            return null;
        }
    }
}
