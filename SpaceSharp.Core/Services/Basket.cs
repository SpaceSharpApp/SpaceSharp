using SpaceSharp.Models;

namespace SpaceSharp.Services;

/// <summary>What one call to <see cref="Basket.Add"/> did with the items it was given.</summary>
/// <param name="Added">How many went into the basket.</param>
/// <param name="AlreadyIn">How many were in it already, themselves or inside a folder that is.</param>
/// <param name="Refused">The items the system needs, which never go in.</param>
public sealed record BasketAdd(int Added, int AlreadyIn, IReadOnlyList<FsNode> Refused);

/// <summary>The items collected for deletion: nothing happens to them until the user decides in the basket.</summary>
public sealed class Basket
{
    private readonly List<FsNode> _items = new();

    /// <summary>The items in the order they were added.</summary>
    public IReadOnlyList<FsNode> Items => _items;

    /// <summary>How many items are in the basket; a folder is one item.</summary>
    public int Count => _items.Count;

    /// <summary>Raised after the contents changed.</summary>
    public event Action? Changed;

    /// <summary>Puts items in the basket.</summary>
    /// <param name="nodes">The items; group boxes, free space and the scan's root are passed over silently.</param>
    /// <param name="protection">The rules that say what the system needs.</param>
    /// <returns>What happened. A folder takes the place of its own contents already in the basket, and an item inside a folder that is in
    /// the basket is counted as already in.</returns>
    public BasketAdd Add(IEnumerable<FsNode> nodes, SystemProtection protection)
    {
        int added = 0;
        int alreadyIn = 0;
        var refused = new List<FsNode>();
        foreach (FsNode node in nodes)
        {
            if (!node.IsReal || node.Parent is null)
            {
                continue;
            }
            if (protection.IsProtected(node))
            {
                refused.Add(node);
                continue;
            }
            if (Holds(node))
            {
                alreadyIn++;
                continue;
            }
            _items.RemoveAll(node.IsAncestorOf);
            _items.Add(node);
            added++;
        }
        if (added > 0)
        {
            Changed?.Invoke();
        }
        return new BasketAdd(added, alreadyIn, refused);
    }

    /// <summary>Whether an item is in the basket, itself or as part of a folder that is.</summary>
    /// <param name="node">Any node.</param>
    /// <returns>True when deleting the basket would delete it.</returns>
    public bool Holds(FsNode node) => _items.Any(item => ReferenceEquals(item, node) || item.IsAncestorOf(node));

    /// <summary>Takes one item out again.</summary>
    /// <param name="node">An item of <see cref="Items"/>.</param>
    /// <returns>False when it was not there.</returns>
    public bool Remove(FsNode node)
    {
        if (!_items.Remove(node))
        {
            return false;
        }
        Changed?.Invoke();
        return true;
    }

    /// <summary>Empties the basket; the files stay where they are.</summary>
    public void Clear()
    {
        if (_items.Count == 0)
        {
            return;
        }
        _items.Clear();
        Changed?.Invoke();
    }

    /// <summary>Drops the items that are no longer part of the open scan: deleted, rescanned, or from a scan that was closed.</summary>
    /// <param name="root">The open scan's root, or null when none is open, which empties the basket.</param>
    /// <returns>How many items were dropped.</returns>
    public int Prune(FsNode? root)
    {
        int dropped = _items.RemoveAll(item => !IsPartOf(item, root));
        if (dropped > 0)
        {
            Changed?.Invoke();
        }
        return dropped;
    }

    /// <summary>The space deleting everything in the basket would free.</summary>
    /// <param name="measure">Which size is summed.</param>
    /// <returns>The sum; hard links counted elsewhere add nothing.</returns>
    public long TotalSize(SizeMeasure measure) => _items.Sum(item => item.IsHardLinkDuplicate ? 0 : item.SizeFor(measure));

    /// <summary>Whether a node can still be reached from the root through each parent's list of children.</summary>
    private static bool IsPartOf(FsNode node, FsNode? root)
    {
        if (root is null)
        {
            return false;
        }
        FsNode current = node;
        while (!ReferenceEquals(current, root))
        {
            if (current.Parent is not { } parent || !parent.Children.Contains(current))
            {
                return false;
            }
            current = parent;
        }
        return true;
    }
}
