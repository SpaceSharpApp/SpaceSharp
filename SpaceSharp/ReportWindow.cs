using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp;

/// <summary>The Drive report window: the report's parts as a strip of small pages that are ticked on and off, then the paper,
/// then Save, which asks where to save, writes the PDF and opens it. The choices are kept in Settings for next time.</summary>
public sealed partial class ReportWindow : Window
{
    private readonly MainWindow _main;
    private readonly AppSettings _settings = AppSettings.Current;
    private readonly ReportSource _source;
    private readonly string _name;
    private readonly Dictionary<ReportSections, CheckBox> _sectionBoxes = new();
    private readonly CheckBox _cover = new();
    private readonly Button _paperA4 = new() { Content = "A4", Classes = { "segment-part" }, FontSize = FontSizes.Small, Padding = new Thickness(14, 0) };
    private readonly Button _paperLetter = new() { Content = "Letter", Classes = { "segment-part" }, FontSize = FontSizes.Small, Padding = new Thickness(14, 0), BorderThickness = new Thickness(1, 0, 0, 0) };
    private readonly CheckBox _open = new() { Content = Strings.Get("Report_Open"), FontSize = FontSizes.Emphasis, VerticalAlignment = VerticalAlignment.Center };
    private readonly List<Action> _showPages = new();
    private ReportPaper _paper = ReportPaper.A4;
    private bool _saving;
    private readonly Button _save = new() { Content = Strings.Get("Report_Save"), Classes = { "primary" }, IsDefault = true, MinWidth = 110 };
    private readonly TextBlock _note = new() { FontSize = FontSizes.Small, VerticalAlignment = VerticalAlignment.Center, Classes = { "dim" } };

    /// <summary>Builds the window.</summary>
    /// <param name="main">The main window, for the status line.</param>
    /// <param name="source">The scan the report is about, with its drive, comparison and notes.</param>
    /// <param name="name">What the scanned place is called in the window and in the suggested file name, such as "C:" or a folder's name.</param>
    public ReportWindow(MainWindow main, ReportSource source, string name)
    {
        _main = main;
        _source = source;
        _name = name;
        Title = Strings.Get("Report_Title");
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        TitleBarTheme.Attach(this);

        var all = new StackPanel();
        all.Children.Add(BuildHead());
        all.Children.Add(Line());
        all.Children.Add(BuildPages());
        all.Children.Add(Line());
        all.Children.Add(BuildLayout());
        all.Children.Add(Line());
        all.Children.Add(BuildButtons());
        Content = all;
        LoadSettings();
        ShowChoices();
    }

    // ---------------------------------------------------------------- building

    /// <summary>The heading and the line under it that says what the report is.</summary>
    /// <returns>The panel.</returns>
    private StackPanel BuildHead()
    {
        var head = new StackPanel { Spacing = 6, Margin = new Thickness(Side, 20, Side, 18) };
        head.Children.Add(new TextBlock { Text = Strings.Get("Report_Title"), FontSize = FontSizes.Title, FontWeight = FontWeight.Bold });
        head.Children.Add(new TextBlock { Text = Strings.Format("Report_Sub", _name), FontSize = FontSizes.Small, TextWrapping = TextWrapping.Wrap, Classes = { "dim" } });
        return head;
    }

    /// <summary>The row under the pages: the paper as a two-part switch, then whether the report opens once it is saved.
    /// It wraps, so a long translation takes a second line instead of being cut off.</summary>
    /// <returns>The row.</returns>
    private WrapPanel BuildLayout()
    {
        var row = new WrapPanel { Margin = new Thickness(Side, 10, Side, 10) };
        var paperLabel = new TextBlock { Text = Strings.Get("Report_Paper"), FontSize = FontSizes.Emphasis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        var parts = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto") };
        Grid.SetColumn(_paperLetter, 1);
        parts.Children.Add(_paperA4);
        parts.Children.Add(_paperLetter);
        _paperA4.Click += (_, _) => PickPaper(ReportPaper.A4);
        _paperLetter.Click += (_, _) => PickPaper(ReportPaper.Letter);
        var paper = new StackPanel { Orientation = Orientation.Horizontal, Height = 36, Margin = new Thickness(0, 0, 28, 0) };
        paper.Children.Add(paperLabel);
        paper.Children.Add(new Border { Child = parts, Height = 28, VerticalAlignment = VerticalAlignment.Center, Classes = { "segments" } });
        row.Children.Add(paper);
        _open.Height = 36;
        row.Children.Add(_open);
        return row;
    }

    /// <summary>The bottom row: the note shown while the file is written on the left, Cancel and Save on the right.</summary>
    /// <returns>The row.</returns>
    private DockPanel BuildButtons()
    {
        var row = new DockPanel { Margin = new Thickness(Side, 14, Side, 16), LastChildFill = false };
        _save.Click += (_, _) => SaveAsync().Detach();
        var cancel = new Button { Content = Strings.Get("Main_Cancel"), Classes = { "tool" }, IsCancel = true, MinWidth = 88, Margin = new Thickness(0, 0, 8, 0) };
        cancel.Click += (_, _) => Close();
        DockPanel.SetDock(_save, Dock.Right);
        DockPanel.SetDock(cancel, Dock.Right);
        row.Children.Add(_save);
        row.Children.Add(cancel);
        DockPanel.SetDock(_note, Dock.Left);
        row.Children.Add(_note);
        return row;
    }

    /// <summary>A thin line across the window between its parts.</summary>
    /// <returns>The line.</returns>
    private Border Line()
    {
        var line = new Border { Height = 1 };
        line.Bind(Border.BackgroundProperty, this.GetResourceObservable("Stroke"));
        return line;
    }

    // ---------------------------------------------------------------- state

    /// <summary>The sections last time's choices kept, every one when nothing valid is stored.</summary>
    /// <returns>The stored sections.</returns>
    private ReportSections StoredSections() =>
        Enum.TryParse(_settings.ReportSections, out ReportSections stored) ? stored & ReportSections.All : ReportSections.All;

    /// <summary>Reads last time's choices from Settings into the controls.</summary>
    private void LoadSettings()
    {
        ReportSections stored = StoredSections();
        foreach ((ReportSections section, CheckBox box) in _sectionBoxes)
        {
            box.IsChecked = stored.HasFlag(section);
        }
        _cover.IsChecked = _settings.ReportCover;
        _open.IsChecked = _settings.ReportOpen;
        _paper = string.Equals(_settings.ReportPaper, nameof(ReportPaper.Letter), StringComparison.OrdinalIgnoreCase) ? ReportPaper.Letter : ReportPaper.A4;
    }

    /// <summary>Picks the paper and fills its part of the switch.</summary>
    /// <param name="paper">The paper to print on.</param>
    private void PickPaper(ReportPaper paper)
    {
        _paper = paper;
        ShowChoices();
    }

    /// <summary>Draws the window as the choices stand: every page lit or faded, the picked paper filled, and how many pages are chosen.</summary>
    private void ShowChoices()
    {
        foreach (Action show in _showPages)
        {
            show();
        }
        _paperA4.Classes.Set("active", _paper == ReportPaper.A4);
        _paperLetter.Classes.Set("active", _paper == ReportPaper.Letter);
        int chosen = _sectionBoxes.Values.Count(box => box.IsChecked == true) + (_cover.IsChecked == true ? 1 : 0);
        _note.Text = _saving ? Strings.Get("Report_Saving") : Strings.Format("Report_Chosen", chosen, _sectionBoxes.Count + 1);
    }

    /// <summary>Writes the choices to Settings. A section this scan could not offer keeps the choice it had.</summary>
    /// <param name="options">The options the report was written with.</param>
    private void SaveSettings(ReportOptions options)
    {
        ReportSections kept = StoredSections();
        foreach (ReportSections section in _sectionBoxes.Keys)
        {
            kept = options.Sections.HasFlag(section) ? kept | section : kept & ~section;
        }
        _settings.ReportSections = kept.ToString();
        _settings.ReportCover = options.Cover;
        _settings.ReportPaper = options.Paper.ToString();
        _settings.ReportOpen = _open.IsChecked == true;
    }

    /// <summary>The options as the controls stand.</summary>
    /// <returns>The options; a section that is not offered is not included.</returns>
    private ReportOptions Options()
    {
        ReportSections sections = ReportSections.None;
        foreach ((ReportSections section, CheckBox box) in _sectionBoxes)
        {
            if (box.IsChecked == true)
            {
                sections |= section;
            }
        }
        return new ReportOptions(_cover.IsChecked == true, _paper, sections);
    }

    // ---------------------------------------------------------------- actions

    /// <summary>Asks where to save, then gathers the report, lays it out and writes the PDF off the UI thread.</summary>
    /// <returns>A task that ends when the file is written and the window closed, the dialog was cancelled, or the failure has been shown.</returns>
    private async Task SaveAsync()
    {
        ReportOptions options = Options();
        string day = _source.ScannedUtc.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string stem = TableExport.FileStem($"SpaceSharp report {_name} {day}");
        string? path = await this.PickSavePathAsync(Strings.Get("Report_Title"), stem + ".pdf", "PDF", "pdf", null, "application/pdf");
        if (path is null)
        {
            return;
        }

        _save.IsEnabled = false;
        _saving = true;
        ShowChoices();
        ReportSource source = _source with { NowUtc = DateTime.UtcNow };
        try
        {
            // The font files are opened here, on the UI thread that owns the app's resources; the rest reads only the tree.
            using var fonts = new ReportFonts(ReportFontFiles.Open);
            await Task.Run(() =>
            {
                DriveReport report = DriveReportBuilder.Build(source);
                ReportDocument document = DriveReportLayout.Compose(report, options, fonts);
                ReportPdf.Save(path, document, fonts);
            });
            SaveSettings(options);
            _main.ShowStatus(Strings.Format("Status_ReportSaved", path));
            if (_open.IsChecked == true)
            {
                OpenSaved(path);
            }
            Close();
        }
        catch (Exception ex) when (ex.IsFileSystemFailure())
        {
            _save.IsEnabled = true;
            _saving = false;
            ShowChoices();
            await Dialog.Error(this, Strings.Get("Report_Title"), ex.Message);
        }
    }

    /// <summary>Opens the saved report in the PC's PDF viewer.</summary>
    /// <param name="path">The file that was just written.</param>
    private static void OpenSaved(string path)
    {
        try
        {
            Trash.Open(path);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            // No app is set up to open PDF files: the report is saved all the same, and the status line says where.
        }
    }
}
