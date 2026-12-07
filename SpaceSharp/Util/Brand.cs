using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace SpaceSharp.Util;

/// <summary>The brand's typeface in the app: used for the product's name and for nothing else.</summary>
/// <remarks>The bundled file is a static ExtraBold with Basic Latin only, so it must never set translated text: a name in
/// another script would fall back glyph by glyph and no longer look like one word.</remarks>
public static class Brand
{
    /// <summary>The bundled Bricolage Grotesque, by the family name inside Assets/Fonts/BricolageGrotesque-ExtraBold.ttf.</summary>
    private const string WordmarkFamily = "avares://SpaceSharp/Assets/Fonts#Bricolage Grotesque";

    /// <summary>Sets the product's name in the wordmark's typeface: Bricolage Grotesque ExtraBold.</summary>
    /// <param name="name">The text block that shows "SpaceSharp". Left as it is when a reading font is chosen in
    /// Settings › Accessibility, so the name follows that font like the rest of the window.</param>
    public static void SetWordmarkFont(TextBlock name)
    {
        if (Accessibility.ReadingFontName() is not null)
        {
            return;
        }
        name.FontFamily = new FontFamily(WordmarkFamily);
        name.FontWeight = FontWeight.ExtraBold;
    }

    /// <summary>Writes the product's name as the wordmark: "Space" in the text color and "Sharp" in the brand's amber, in the
    /// wordmark's typeface.</summary>
    /// <param name="name">The text block that shows the name; its text is replaced.</param>
    /// <param name="theme">An element of the window the name is in, for the amber that reads on its theme.</param>
    public static void SetWordmark(TextBlock name, StyledElement theme)
    {
        var sharp = new Run("Sharp");
        sharp.Bind(TextElement.ForegroundProperty, theme.GetResourceObservable("Link"));
        name.Inlines!.Clear();
        name.Inlines.Add(new Run("Space"));
        name.Inlines.Add(sharp);
        SetWordmarkFont(name);
    }
}
