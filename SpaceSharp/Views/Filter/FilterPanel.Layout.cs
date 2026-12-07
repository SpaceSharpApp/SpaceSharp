using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SpaceSharp.Controls;
using SpaceSharp.Models;
using SpaceSharp.Services;
using SpaceSharp.Util;

namespace SpaceSharp.Views;

/// <summary>The filter panel: when the drawer shows.</summary>
internal sealed partial class FilterPanel
{
    /// <summary>Builds the drawer on first use and brings it up to date.</summary>
    internal void ApplyLayout()
    {
        if (_drawerContent.Children.Count == 0)
        {
            BuildDrawer();
        }
        Sync();
    }

    /// <summary>
    /// The filter works on the map, so its drawer shows only there: leaving the map puts it away,
    /// and coming back brings it out again if it was open. The filter itself stays applied either way.
    /// </summary>
    internal void KeepWithMap()
    {
        bool onMap = Host.MapShowing;
        if (!onMap && _drawer.IsVisible)
        {
            _drawerParked = true;
            _drawer.IsVisible = false;
        }
        else if (onMap && _drawerParked)
        {
            _drawerParked = false;
            _drawer.IsVisible = true;
            Sync();
        }
    }

    /// <summary>The Filter button: opens or closes the drawer, going to the map first when another view is showing.</summary>
    internal void Toggle()
    {
        if (!Host.MapShowing)
        {
            // The filter works on the map: go there and bring it out.
            Host.ShowMap();
            ShowFace();
            return;
        }
        bool opensDrawer = !_drawer.IsVisible;
        _drawer.IsVisible = opensDrawer;
        if (opensDrawer)
        {
            _drawerName?.Focus();
        }
        Sync();
    }

    /// <summary>Opens the drawer and puts the cursor in its name box.</summary>
    internal void Focus()
    {
        if (!Host.MapShowing)
        {
            Host.ShowMap();
        }
        _drawer.IsVisible = true;
        Sync();
        _drawerName?.Focus();
        _drawerName?.SelectAll();
    }

    /// <summary>Opens the drawer without moving the focus.</summary>
    internal void ShowFace()
    {
        if (!Host.MapShowing)
        {
            _drawerParked = true;   // it comes out when the map does
            return;
        }
        _drawer.IsVisible = true;
        Sync();
    }

    /// <summary>Closes the drawer and hands the keyboard back to the map.</summary>
    internal void CloseDrawer()
    {
        _drawer.IsVisible = false;
        Host.FocusMap();
    }

    /// <summary>True when the drawer's name box has keyboard focus.</summary>
    internal bool HasFocus => _drawerName is { IsFocused: true };
}
