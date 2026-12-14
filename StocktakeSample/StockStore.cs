using System.Text.Json;

namespace StocktakeSample;

sealed record StockItem(string Sku, string Name, string Location, int Expected);
sealed record StockCount(string Sku, int Quantity, string? PhotoName, bool? IsDamaged = null);

sealed class StockStore(string directory)
{
    public static IReadOnlyList<StockItem> Catalog { get; } =
    [
        new("BIN-101", "Storage bin", "Aisle A · Shelf 1", 12),
        new("TAPE-204", "Packing tape", "Aisle A · Shelf 3", 24),
        new("GLOVE-310", "Work gloves", "Aisle B · Shelf 2", 8)
    ];

    string CountsPath => Path.Combine(directory, "counts.json");

    public async Task<IReadOnlyList<StockCount>> LoadAsync()
    {
        if (!File.Exists(CountsPath))
            return [];

        await using var file = File.OpenRead(CountsPath);
        return await JsonSerializer.DeserializeAsync<StockCount[]>(file) ?? [];
    }

    public string GetPhotoPath(string name) => Path.Combine(directory, name);

    public async Task<StockCount> SaveAsync(
        IReadOnlyDictionary<string, StockCount> counts, string sku, int quantity, bool isDamaged, byte[]? damagePhoto)
    {
        Directory.CreateDirectory(directory);
        if (!isDamaged)
            damagePhoto = null;

        var previousPhoto = counts.GetValueOrDefault(sku)?.PhotoName;
        var photoName = isDamaged ? (damagePhoto is null ? previousPhoto : $"{Guid.NewGuid():N}.jpg") : null;
        var updated = new StockCount(sku, quantity, photoName, isDamaged);
        var pendingPath = CountsPath + ".tmp";

        try
        {
            if (damagePhoto is not null)
                await File.WriteAllBytesAsync(GetPhotoPath(photoName!), damagePhoto);

            var snapshot = counts.Values.Where(count => count.Sku != sku).Append(updated).ToArray();
            await using (var file = File.Create(pendingPath))
                await JsonSerializer.SerializeAsync(file, snapshot);

            File.Move(pendingPath, CountsPath, overwrite: true);
        }
        catch
        {
            TryDelete(pendingPath);
            if (damagePhoto is not null)
                TryDelete(GetPhotoPath(photoName!));
            throw;
        }

        if (previousPhoto is not null && previousPhoto != photoName)
            TryDelete(GetPhotoPath(previousPhoto));

        return updated;
    }

    static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
