using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using SpaceSharp.Controls;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>The Credits window, opened from About.</summary>
/// <remarks>Two columns: what the app is built with and the typefaces it carries on one side, where the idea comes from, the
/// languages and the supporters on the other. Every project is one row that opens its home page.</remarks>
public sealed class CreditsWindow : Window
{
    private const string Licenses = AppInfo.Repository + "/blob/main/THIRD-PARTY.md";

    /// <summary>Builds the whole window in code: a header, the two columns, a licenses link and Close.</summary>
    public CreditsWindow()
    {
        Title = Strings.Get("About_Credits");
        Width = 800;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://SpaceSharp/Assets/SpaceSharp.ico")));
        TitleBarTheme.Attach(this);

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };

        // ---- header
        var header = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(28, 18, 28, 18) };
        header.Bind(Border.BackgroundProperty, this.GetResourceObservable("Panel"));
        header.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));
        var headerStack = new StackPanel { Spacing = 2 };
        headerStack.Children.Add(new TextBlock { Text = Strings.Get("Credits_Title"), FontSize = FontSizes.Heading, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        headerStack.Children.Add(new TextBlock { Text = Strings.Get("Credits_Thanks"), Classes = { "dim" }, TextWrapping = TextWrapping.Wrap });
        header.Child = headerStack;
        root.Children.Add(header);

        // ---- body
        // The versions are read from what the app is running on, so the window cannot fall behind the build.
        string dotNet = Environment.Version.ToString(2);
        string avalonia = typeof(Application).Assembly.GetName().Version?.ToString(3) ?? "";

        var left = new StackPanel();
        left.Children.Add(Heading(Strings.Get("Credits_BuiltWith"), false));
        left.Children.Add(Row(".NET", dotNet, Strings.Get("Credits_RoleDotNet"), ".NET Foundation", "MIT", "https://dotnet.microsoft.com"));
        left.Children.Add(Row("Avalonia UI", avalonia, Strings.Get("Credits_RoleAvalonia"), "AvaloniaUI O\u00DC", "MIT", "https://avaloniaui.net"));
        left.Children.Add(Row("SkiaSharp", "", Strings.Get("Credits_RoleSkia"), Strings.Get("Credits_BySkia"), "MIT", "https://github.com/mono/SkiaSharp"));
        left.Children.Add(Row("Velopack", "", Strings.Get("Credits_RoleVelopack"), "Caelan Sayler", "MIT", "https://velopack.io"));
        left.Children.Add(Row("Lucide", "", Strings.Get("Credits_RoleLucide"), Strings.Get("Credits_ByLucide"), "ISC", "https://lucide.dev"));
        left.Children.Add(Heading(Strings.Get("Credits_Typefaces"), true));
        left.Children.Add(Row("Inter", "", Strings.Get("Credits_RoleInter"), "Rasmus Andersson", "OFL", "https://rsms.me/inter/"));
        left.Children.Add(Row("Atkinson Hyperlegible", "", Strings.Get("Credits_RoleAtkinson"), "Braille Institute of America", "OFL", "https://www.brailleinstitute.org/freefont/"));
        left.Children.Add(Row("Bricolage Grotesque", "", Strings.Get("Credits_RoleBricolage"), "Mathieu Triay", "OFL", "https://github.com/ateliertriay/bricolage"));

        var right = new StackPanel();
        right.Children.Add(Heading(Strings.Get("Credits_Idea"), false));
        right.Children.Add(Row(Strings.Get("Credits_Treemaps"), "", Strings.Get("Credits_IdeaTreemaps"), "Ben Shneiderman", "1991", "https://www.cs.umd.edu/hcil/treemap-history/"));
        right.Children.Add(Row(Strings.Get("Credits_Squarified"), "", Strings.Get("Credits_IdeaSquarified"), "Mark Bruls, Kees Huizing, Jarke van Wijk", "2000", "https://www.win.tue.nl/~vanwijk/stm.pdf"));
        right.Children.Add(Row("SpaceMonger", "", Strings.Get("Credits_IdeaSpaceMonger"), "Sean Werkema", "", "https://www.stardock.com/products/spacemonger/"));
        right.Children.Add(Heading(Strings.Get("Credits_LanguagesHeading"), true));
        right.Children.Add(Paragraph(Strings.Get("Credits_LanguagesText")));
        right.Children.Add(Heading(Strings.Get("Credits_SupportersHeading"), true));
        IReadOnlyList<string> names = SupporterList.Names;
        right.Children.Add(Paragraph(Strings.Get(names.Count == 0 ? "Credits_SupportersNone" : "Credits_SupportersText")));
        if (names.Count > 0)
        {
            right.Children.Add(Names(names));
        }

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 36, Margin = new Thickness(28, 16, 28, 20) };
        body.Children.Add(left);
        Grid.SetColumn(right, 1);
        body.Children.Add(right);
        // Scrolls only when the text, in a long language or at a large text size, is taller than the screen.
        var scroller = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Grid.SetRow(scroller, 1);
        root.Children.Add(scroller);

        // ---- footer
        var footer = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(20, 12) };
        footer.Bind(Border.BorderBrushProperty, this.GetResourceObservable("Stroke"));
        var footerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var licenses = new Button { Classes = { "textlink" }, Content = Icons.WithText("Notes", Strings.Get("Credits_Licenses")), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        licenses.Click += (_, _) => OpenUrl(Licenses);
        footerGrid.Children.Add(licenses);
        var close = new Button { Classes = { "primary" }, Content = Strings.Get("About_Close"), IsDefault = true, IsCancel = true };
        close.Click += (_, _) => Close();
        Grid.SetColumn(close, 1);
        footerGrid.Children.Add(close);
        footer.Child = footerGrid;
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        Content = root;
    }

    /// <summary>The small dim line above a group of rows or a paragraph.</summary>
    /// <param name="text">The heading, already localized.</param>
    /// <param name="spaced">True for a heading that follows other content, which gets room above it.</param>
    /// <returns>The heading.</returns>
    private static TextBlock Heading(string text, bool spaced) => new()
    {
        Text = text,
        Classes = { "dim" },
        FontSize = FontSizes.Small,
        FontWeight = FontWeight.SemiBold,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, spaced ? 16 : 0, 0, 4)
    };

    /// <summary>One project or idea: its name with the version beside it and the license or year at the end, and under that
    /// what it does here and who made it. The whole row opens the home page.</summary>
    /// <param name="name">The project's own name.</param>
    /// <param name="version">The version in use; empty for none.</param>
    /// <param name="role">What it does in SpaceSharp, already localized.</param>
    /// <param name="maker">Who made it.</param>
    /// <param name="mark">The license's short name or a year; empty for none.</param>
    /// <param name="url">The home page.</param>
    /// <returns>The row, as a button.</returns>
    private Button Row(string name, string version, string role, string maker, string mark, string url)
    {
        var first = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        var title = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var nameRun = new Run(name) { FontWeight = FontWeight.SemiBold, FontSize = FontSizes.Large };
        nameRun.Bind(TextElement.ForegroundProperty, this.GetResourceObservable("Link"));
        title.Inlines!.Add(nameRun);
        if (version.Length > 0)
        {
            var versionRun = new Run("  " + version) { FontSize = FontSizes.Small };
            versionRun.Bind(TextElement.ForegroundProperty, this.GetResourceObservable("TextDim"));
            title.Inlines.Add(versionRun);
        }
        first.Children.Add(title);
        var markText = new TextBlock { Text = mark, Classes = { "dim" }, FontSize = FontSizes.Detail, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(markText, 1);
        first.Children.Add(markText);

        var second = new TextBlock { FontSize = FontSizes.Body, LineHeight = 18, TextWrapping = TextWrapping.Wrap };
        second.Inlines!.Add(new Run(role));
        var makerRun = new Run("  \u00B7  " + maker);
        makerRun.Bind(TextElement.ForegroundProperty, this.GetResourceObservable("TextDim"));
        second.Inlines.Add(makerRun);

        var lines = new StackPanel { Spacing = 1 };
        lines.Children.Add(first);
        lines.Children.Add(second);
        // The rows stand out past the column's edge by their padding, so the text lines up with the heading.
        var row = new Button { Classes = { "row" }, Content = lines, Height = double.NaN, Padding = new Thickness(10, 7), Margin = new Thickness(-10, 0), CornerRadius = new CornerRadius(6) };
        ToolTip.SetTip(row, url);
        row.Click += (_, _) => OpenUrl(url);
        return row;
    }

    /// <summary>A paragraph of dim text with links.</summary>
    /// <param name="markup">Text with optional "[label](url)" links; clicking one opens the url in the browser.</param>
    /// <returns>The paragraph.</returns>
    private LinkText Paragraph(string markup)
    {
        var text = new LinkText(markup) { Classes = { "dim" }, FontSize = FontSizes.Body, LineHeight = 19 };
        text.LinkClicked += OpenUrl;
        return text;
    }

    /// <summary>The supporters' names, in two columns.</summary>
    /// <param name="names">The people who bought a supporter key and asked to be named, as of this build.</param>
    /// <returns>The list.</returns>
    private static Grid Names(IReadOnlyList<string> names)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 16, RowSpacing = 3, Margin = new Thickness(0, 8, 0, 0) };
        for (int i = 0; i < names.Count; i++)
        {
            if (i % 2 == 0)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }
            var name = new TextBlock { Text = names[i], FontSize = FontSizes.Body, TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(name, i / 2);
            Grid.SetColumn(name, i % 2);
            grid.Children.Add(name);
        }
        return grid;
    }

    /// <summary>Opens a web address in the default browser; failures show an error dialog instead of throwing.</summary>
    /// <param name="url">Absolute http(s) address.</param>
    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex.IsLaunchFailure())
        {
            _ = Dialog.Error(this, "SpaceSharp", Strings.Format("About_BrowserFailed", url, ex.Message));
        }
    }
}
