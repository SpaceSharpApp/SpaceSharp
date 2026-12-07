using Avalonia.Controls;

namespace SpaceSharp;

/// <summary>The side panel's own measures: how narrow it can get, and how its two lists share its height.</summary>
public partial class MainWindow
{
    /// <summary>The narrowest the side panel can be dragged: wide enough that a drive's two lines stay two lines and no word is
    /// broken in the middle. The same number is the panel's MinWidth in the markup.</summary>
    private const double SidePanelMinWidth = 340;

    /// <summary>Gives the drive list its height. With notes under it, it keeps the height set by the handle and the notes take the
    /// rest of the panel. Before a scan, and for a scan with no notes, there is nothing under it, so it takes the whole panel and
    /// scrolls only when the drives do not fit in the window.</summary>
    private void SizeDriveList()
    {
        DriveScroller.MaxHeight = _notesShown ? Math.Max(72, _settings.DriveListHeight) : double.PositiveInfinity;
        if (SidePanel.Child is Grid rows)
        {
            // Row 2 is the drive list, row 7 the notes: whichever is in use gets the room that is left.
            rows.RowDefinitions[2].Height = _notesShown ? GridLength.Auto : GridLength.Star;
            rows.RowDefinitions[7].Height = _notesShown ? GridLength.Star : GridLength.Auto;
        }
    }
}
