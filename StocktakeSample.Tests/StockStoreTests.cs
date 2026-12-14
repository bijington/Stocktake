using Xunit;

namespace StocktakeSample.Tests;

public sealed class StockStoreTests : IDisposable
{
    readonly string directory = Path.Combine(Path.GetTempPath(), $"stocktake-tests-{Guid.NewGuid():N}");

    [Fact]
    public async Task SavesZeroCountAndKeepsPhotoWhenOnlyQuantityChanges()
    {
        var store = new StockStore(directory);
        Assert.Empty(await store.LoadAsync());

        var counts = new Dictionary<string, StockCount>();
        var settled = await store.SaveAsync(counts, "BIN-101", 0, true, [1, 2, 3]);
        counts[settled.Sku] = settled;
        Assert.Equal(settled, Assert.Single(await new StockStore(directory).LoadAsync()));

        var updated = await store.SaveAsync(counts, "BIN-101", 10, true, null);

        Assert.Equal(settled.PhotoName, updated.PhotoName);
        Assert.Equal(updated, Assert.Single(await store.LoadAsync()));
        Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(store.GetPhotoPath(updated.PhotoName!)));
    }

    [Fact]
    public async Task ReplacesDamagePhotoAndPreservesOtherCounts()
    {
        var store = new StockStore(directory);
        var counts = new Dictionary<string, StockCount>();
        var bin = await store.SaveAsync(counts, "BIN-101", 10, true, [1]);
        counts[bin.Sku] = bin;
        var tape = await store.SaveAsync(counts, "TAPE-204", 24, false, null);
        counts[tape.Sku] = tape;

        var updated = await store.SaveAsync(counts, "BIN-101", 12, true, [2]);

        var saved = await store.LoadAsync();
        Assert.Equal(2, saved.Count);
        Assert.Contains(tape, saved);
        Assert.Contains(updated, saved);
        Assert.False(File.Exists(store.GetPhotoPath(bin.PhotoName!)));
        Assert.Equal(new byte[] { 2 }, await File.ReadAllBytesAsync(store.GetPhotoPath(updated.PhotoName!)));
    }

    [Fact]
    public async Task SavesDamageWithoutAPhotoAndClearsOldPhotoWhenDamageIsUntoggled()
    {
        var store = new StockStore(directory);
        var counts = new Dictionary<string, StockCount>();
        var marked = await store.SaveAsync(counts, "BIN-101", 10, true, null);
        Assert.True(Assert.Single(await store.LoadAsync()).IsDamaged);
        Assert.Null(marked.PhotoName);
        counts[marked.Sku] = marked;

        var photographed = await store.SaveAsync(counts, marked.Sku, 10, true, [1]);
        counts[marked.Sku] = photographed;
        var cleared = await store.SaveAsync(counts, marked.Sku, 10, false, [2]);

        Assert.False(cleared.IsDamaged);
        Assert.Null(cleared.PhotoName);
        Assert.Equal(cleared, Assert.Single(await store.LoadAsync()));
        Assert.Empty(Directory.GetFiles(directory, "*.jpg"));
    }

    [Fact]
    public async Task ReadsCountsSavedBeforeDamageStatusWasAdded()
    {
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "counts.json"),
            """[{"Sku":"BIN-101","Quantity":10,"PhotoName":"previous.jpg"}]""");

        var saved = Assert.Single(await new StockStore(directory).LoadAsync());

        Assert.Equal("previous.jpg", saved.PhotoName);
        Assert.Null(saved.IsDamaged);
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
