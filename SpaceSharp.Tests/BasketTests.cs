using SpaceSharp.Models;
using SpaceSharp.Services;

namespace SpaceSharp.Tests;

/// <summary>Collecting items for deletion.</summary>
public class BasketTests
{
    private static readonly SystemProtection Rules = SystemProtection.ForWindows(@"C:\");
    private readonly FsNode _root = TestTree.Dir(@"C:\");
    private readonly FsNode _games;
    private readonly FsNode _save;
    private readonly FsNode _movie;
    private readonly FsNode _hosts;

    public BasketTests()
    {
        _games = TestTree.Dir("Games", _root);
        _save = TestTree.File(_games, "save.dat", 100);
        _movie = TestTree.File(_games, "intro.mp4", 900, allocated: 1024);
        FsNode windows = TestTree.Dir("Windows", _root);
        _hosts = TestTree.File(windows, "hosts", 1);
        TestTree.Finish(_root);
    }

    [Fact]
    public void ItemsGoInOnceAndInOrder()
    {
        var basket = new Basket();
        int changes = 0;
        basket.Changed += () => changes++;

        BasketAdd first = basket.Add(new[] { _save, _movie }, Rules);
        BasketAdd again = basket.Add(new[] { _save }, Rules);

        Assert.Equal(2, first.Added);
        Assert.Equal(0, again.Added);
        Assert.Equal(1, again.AlreadyIn);
        Assert.Equal(new[] { _save, _movie }, basket.Items);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void WhatTheSystemNeedsIsRefused()
    {
        var basket = new Basket();

        BasketAdd result = basket.Add(new[] { _hosts, _save }, Rules);

        Assert.Equal(1, result.Added);
        Assert.Equal(new[] { _hosts }, result.Refused);
        Assert.Equal(new[] { _save }, basket.Items);
    }

    [Fact]
    public void TheScanItselfAndMergedBoxesAreLeftOutWithoutARefusal()
    {
        var basket = new Basket();
        int changes = 0;
        basket.Changed += () => changes++;

        BasketAdd result = basket.Add(new[] { _root, new FsNode("2 files", NodeKind.Group, _games) }, Rules);

        Assert.Equal(0, result.Added);
        Assert.Equal(0, result.AlreadyIn);
        Assert.Empty(result.Refused);
        Assert.Equal(0, basket.Count);
        Assert.Equal(0, changes);   // nothing went in, so nothing is redrawn
    }

    [Fact]
    public void AFolderTakesThePlaceOfItsContents()
    {
        var basket = new Basket();
        basket.Add(new[] { _save }, Rules);

        basket.Add(new[] { _games }, Rules);
        BasketAdd inside = basket.Add(new[] { _movie }, Rules);

        Assert.Equal(new[] { _games }, basket.Items);
        Assert.Equal(1, inside.AlreadyIn);
        Assert.True(basket.Holds(_movie));
        Assert.False(basket.Holds(_hosts));
    }

    [Fact]
    public void TheTotalFollowsTheMeasure()
    {
        var basket = new Basket();
        basket.Add(new[] { _save, _movie }, Rules);

        Assert.Equal(1000, basket.TotalSize(SizeMeasure.FileSize));
        Assert.Equal(1124, basket.TotalSize(SizeMeasure.SizeOnDisk));
    }

    [Fact]
    public void RemovingAndEmptyingReportAChange()
    {
        var basket = new Basket();
        basket.Add(new[] { _save, _movie }, Rules);
        int changes = 0;
        basket.Changed += () => changes++;

        Assert.True(basket.Remove(_save));
        Assert.False(basket.Remove(_save));
        basket.Clear();
        basket.Clear();

        Assert.Equal(0, basket.Count);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void WhatLeftTheTreeLeavesTheBasket()
    {
        var basket = new Basket();
        basket.Add(new[] { _save, _movie }, Rules);

        _save.RemoveFromTree(SizeMeasure.FileSize);
        int dropped = basket.Prune(_root);

        Assert.Equal(1, dropped);
        Assert.Equal(new[] { _movie }, basket.Items);
    }

    [Fact]
    public void AnotherScanOrNoScanEmptiesTheBasket()
    {
        var otherScan = new Basket();
        otherScan.Add(new[] { _save, _movie }, Rules);
        var noScan = new Basket();
        noScan.Add(new[] { _save, _movie }, Rules);

        Assert.Equal(2, otherScan.Prune(TestTree.Dir(@"D:\")));
        Assert.Equal(0, otherScan.Count);
        Assert.Equal(2, noScan.Prune(null));
        Assert.Equal(0, noScan.Count);
    }

    [Fact]
    public void PruningThatDropsNothingReportsNoChange()
    {
        var basket = new Basket();
        basket.Add(new[] { _save }, Rules);
        int changes = 0;
        basket.Changed += () => changes++;

        Assert.Equal(0, basket.Prune(_root));
        Assert.Equal(0, changes);
        Assert.Equal(new[] { _save }, basket.Items);
    }
}
