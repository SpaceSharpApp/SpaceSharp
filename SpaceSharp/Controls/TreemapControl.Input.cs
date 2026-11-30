using Avalonia;
using Avalonia.Input;
using SpaceSharp.Models;

namespace SpaceSharp.Controls;

/// <summary>Input part of <see cref="TreemapControl"/>.</summary>
public sealed partial class TreemapControl
{
    // ================================================================= input

    /// <summary>Returns the deepest node under the point.</summary>
    /// <param name="point">A position in control pixels, as the pointer events report it.</param>
    /// <returns>The node of the last laid-out box containing the point (children are laid out after their parents, so the deepest wins), or
    /// null over the background. A collapsed chain reports its deepest folder.</returns>
    public FsNode? NodeAt(Point point)
    {
        for (int i = _items.Count - 1; i >= 0; i--)
        {
            if (_items[i].Bounds.Contains(point))
            {
                return _items[i].Node;
            }
        }
        return null;
    }

    /// <summary>Zooms around the pointer by one step per wheel notch, stopping any animation first.</summary>
    /// <param name="e">The wheel event.</param>
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_root is null)
        {
            return;
        }

        StopAnimation();
        _pinnedFocus = null;

        // Delta.Y is in notches; fractional on a trackpad
        ZoomAt(_zoom * Math.Pow(WheelStep, e.Delta.Y), e.GetPosition(this));
        e.Handled = true;
    }

    /// <summary>Starts a pan once the pressed pointer moved past the drag threshold, pans while one is on, otherwise tracks the hovered node for the tooltip.</summary>
    /// <param name="e">The pointer event.</param>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point position = e.GetPosition(this);

        if (_panArmed && !_panning && Distance(position, _panStart) >= DragThreshold)
        {
            StartPanning();
            _panStartOffset = _offset;
            _panStart = position;
        }

        if (_panning)
        {
            _offset = new Vector(
                _panStartOffset.X - (position.X - _panStart.X),
                _panStartOffset.Y - (position.Y - _panStart.Y));
            ClampOffset();
            Invalidate();
            return;
        }

        if (_carryArmed && !_carrying && Distance(position, _carryStart) >= DragThreshold)
        {
            StartCarrying();
        }
        if (_carrying)
        {
            CarryMoved?.Invoke(this, e);
            return;
        }

        FsNode? node = NodeAt(position);
        if (ReferenceEquals(node, _hoveredNode))
        {
            return;
        }

        _hoveredNode = node;
        DrawOverlay();
        HoveredNodeChanged?.Invoke(this, node);
    }

    /// <summary>Straight-line distance between two pointer positions.</summary>
    /// <param name="from">One position in control pixels.</param>
    /// <param name="to">The other position in control pixels.</param>
    /// <returns>The distance in pixels, compared with the 4 px drag threshold.</returns>
    private static double Distance(Point from, Point to)
    {
        double dx = from.X - to.X;
        double dy = from.Y - to.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Clears the hovered node and its tooltip, unless a pan is on.</summary>
    /// <param name="e">The pointer event.</param>
    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_panning || _hoveredNode is null)
        {
            return;
        }

        _hoveredNode = null;
        DrawOverlay();
        HoveredNodeChanged?.Invoke(this, null);
    }

    /// <summary>Takes focus, then: middle button pans a zoomed map, right button selects the node under the pointer for its menu, left button selects (Ctrl toggles, Shift extends), a double click activates, and a single click on a zoomed map arms a pan.</summary>
    /// <param name="e">The pointer event.</param>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        Point position = e.GetPosition(this);
        PointerPoint point = e.GetCurrentPoint(this);
        FsNode? node = NodeAt(position);

        if (point.Properties.IsMiddleButtonPressed)
        {
            if (_zoom > 1)
            {
                BeginPan(position, immediately: true, e.Pointer);
                e.Handled = true;
            }
            return;
        }

        if (point.Properties.IsRightButtonPressed)
        {
            if (node is not null && !_selection.Contains(node))
            {
                SelectedNode = node;
            }
            return;
        }

        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        // A plain press on a selected item may be the start of carrying the selection, so the selection is left alone until the release.
        bool plain = e.ClickCount == 1 && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift)) == KeyModifiers.None;
        bool wasSelected = node is not null && _selection.Contains(node);
        _collapseOnRelease = null;
        if (node is not null)
        {
            KeyModifiers modifiers = e.KeyModifiers;
            if (e.ClickCount == 1 && modifiers.HasFlag(KeyModifiers.Control))
            {
                ToggleSelected(node);
            }
            else if (e.ClickCount == 1 && modifiers.HasFlag(KeyModifiers.Shift))
            {
                SelectRangeTo(node);
            }
            else if (plain && wasSelected && _selection.Count > 1)
            {
                _collapseOnRelease = node;
            }
            else
            {
                SelectedNode = node;
            }
        }

        if (e.ClickCount == 2)
        {
            EndPan();
            EndCarry();
            if (node is not null)
            {
                NodeActivated?.Invoke(this, node);
            }
        }
        else if (CanCarry && plain && node is { IsReal: true } && (wasSelected || _zoom <= 1))
        {
            ArmCarry(position, e.Pointer);
        }
        else if (_zoom > 1)
        {
            BeginPan(position, immediately: false, e.Pointer);
        }

        e.Handled = true;
    }

    /// <summary>Ends a pan when the left or middle button comes up, and a carry when the left one does; a press that held a multiple selection for a carry that never started selects the pressed item now.</summary>
    /// <param name="e">The pointer event.</param>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton is MouseButton.Left or MouseButton.Middle)
        {
            EndPan();
        }
        if (e.InitialPressMouseButton != MouseButton.Left)
        {
            return;
        }

        // Read before the carry ends: letting go of the pointer capture clears both.
        bool carried = _carrying;
        FsNode? clicked = _collapseOnRelease;
        EndCarry();
        _collapseOnRelease = null;
        if (carried)
        {
            CarryEnded?.Invoke(this, e);
        }
        else if (clicked is not null)
        {
            // It was a click after all: the clicked item becomes the selection, as it would have on the press.
            SelectedNode = clicked;
        }
    }

    /// <summary>Remembers a press that may turn into carrying the selection, and captures the pointer so the drag keeps coming here.</summary>
    /// <param name="position">The press position in control pixels; the drag is measured from here.</param>
    /// <param name="pointer">The pressing pointer, captured until <see cref="EndCarry"/>.</param>
    private void ArmCarry(Point position, IPointer pointer)
    {
        _carryArmed = true;
        _carryStart = position;
        _carryPointer = pointer;
        pointer.Capture(this);
    }

    /// <summary>Turns an armed press into a carry once the pointer has moved 4 px: the hover is cleared and <see cref="CarryStarted"/> is raised with the real items of the selection.</summary>
    private void StartCarrying()
    {
        _carrying = true;
        _collapseOnRelease = null;
        Cursor = new Cursor(StandardCursorType.DragMove);
        if (_hoveredNode is not null)
        {
            _hoveredNode = null;
            DrawOverlay();
            HoveredNodeChanged?.Invoke(this, null);
        }
        CarryStarted?.Invoke(this, _selection.Where(selected => selected.IsReal).ToList());
    }

    /// <summary>Ends an armed or live carry, restoring the cursor and releasing the pointer; harmless when none is armed.</summary>
    private void EndCarry()
    {
        if (!_carryArmed)
        {
            return;
        }
        _carryArmed = false;
        _carrying = false;
        Cursor = Cursor.Default;
        if (_carryPointer?.Captured == this)
        {
            _carryPointer.Capture(null);
        }
        _carryPointer = null;
    }

    /// <summary>Forgets the pan or the carry when the pointer is taken away mid-drag; a live carry ends without a drop.</summary>
    /// <param name="e">The capture event.</param>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _panArmed = false;
        _panning = false;
        _panPointer = null;
        bool carried = _carrying;
        _carryArmed = false;
        _carrying = false;
        _carryPointer = null;
        _collapseOnRelease = null;
        Cursor = Cursor.Default;
        if (carried)
        {
            CarryEnded?.Invoke(this, null);
        }
    }
}
