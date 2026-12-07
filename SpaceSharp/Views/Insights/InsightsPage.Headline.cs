using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;
using static SpaceSharp.Views.ViewParts;

namespace SpaceSharp.Views;

/// <summary>The Insights view: the hairline row and the bar colors the topics share.</summary>
public sealed partial class InsightsPage
{
    /// <summary>A fixed-height row with a hairline under it.</summary>
    /// <param name="content">The row's content; it must not already have a parent.</param>
    /// <param name="height">Row height in device-independent pixels.</param>
    /// <returns>The row, transparent so it can be made clickable.</returns>
    private Border Hairline(Control content, double height) =>
        new()
        {
            Height = height,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = content,
            Background = Brushes.Transparent,
            Classes = { "frame" }
        };

    /// <summary>The color of a bar, by what it stands for.</summary>
    /// <param name="key">GoodBar (green), OldBar (dim amber), FolderBar (blue), GrewBar, ShrankBar; any other key gives the theme accent.</param>
    /// <returns>The brush.</returns>
    private IBrush TileBrush(string key) => key switch
    {
        "GoodBar" => Chrome.Good,
        "OldBar" => BandBrush(2),
        "FolderBar" => new ImmutableSolidColorBrush(Color.FromRgb(0x4F, 0x7C, 0xAC)),
        "GrewBar" => Palette.GrewBrush,
        "ShrankBar" => Palette.ShrankBrush,
        _ => this.ThemeBrush("Accent", Palette.NewBrush)
    };
}
