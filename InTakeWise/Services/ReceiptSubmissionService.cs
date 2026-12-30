using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using InTakeWise.Data;
using InTakeWise.Models;
using InTakeWise.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace InTakeWise.Services;

public enum ReceiptSaveStatus { Saved, AlreadySaved, Conflict, Invalid }

public sealed record ReceiptSaveResult(ReceiptSaveStatus Status, IReadOnlyList<string> Errors);

public sealed class ReceiptSubmissionService(
    ApplicationDbContext context,
    DbContextOptions<ApplicationDbContext> options,
    IPantryUnitService units)
{
    public async Task<ReceiptSaveResult> SaveAsync(
        string userId,
        Guid submissionId,
        IReadOnlyList<PantryItemInputViewModel> rows,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        if (submissionId == Guid.Empty)
            throw new ArgumentException("A receipt ID is required.", nameof(submissionId));

        var merged = units.MergeRowsByFoodName(rows);
        if (merged.HasErrors)
            return new(ReceiptSaveStatus.Invalid, merged.Errors);

        if (merged.Rows.Count == 0)
            return new(ReceiptSaveStatus.Invalid, ["Add at least one receipt item."]);

        // Every execution strategy retry must reuse the original ID and reviewed items.
        var hash = ComputePayloadHash(merged.Rows);
        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(
            token => SaveAttemptAsync(userId, submissionId, hash, merged.Rows, token),
            cancellationToken);
    }

    private async Task<ReceiptSaveResult> SaveAttemptAsync(
        string userId,
        Guid submissionId,
        byte[] hash,
        IReadOnlyList<PantryItemInputViewModel> rows,
        CancellationToken cancellationToken)
    {
        await using var db = new ApplicationDbContext(options);

        // Two distinct receipts can also update the same pantry item.
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        // The unique index decides which request owns this submission. The row
        // commits with the pantry changes, so a failed save leaves the ID reusable.
        db.ReceiptSubmissions.Add(new ReceiptSubmission
        {
            UserId = userId,
            SubmissionId = submissionId,
            PayloadHash = hash
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is
            SqlException { Number: 2601 or 2627 } or SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            // Only the submission insert is in this catch. A food or pantry
            // constraint failure must still reach the controller as a save error.
            await transaction.RollbackAsync(cancellationToken);
            var savedHash = await context.ReceiptSubmissions.AsNoTracking()
                .Where(x => x.UserId == userId && x.SubmissionId == submissionId)
                .Select(x => x.PayloadHash)
                .SingleOrDefaultAsync(cancellationToken);

            if (savedHash is null)
                throw;

            return new(ComparePayloadHashes(savedHash, hash), Array.Empty<string>());
        }

        var affectedRows = await db.Users
            .Where(x => x.Id == userId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    x => EF.Property<long>(x, "PantryVersion"),
                    x => EF.Property<long>(x, "PantryVersion") + 1),
                cancellationToken);

        if (affectedRows != 1)
        {
            throw new DbUpdateConcurrencyException(
                "The pantry owner could not be found.");
        }

        var names = rows.Select(x => FoodItemNameNormalizer.NormalizeName(x.Name)).ToArray();
        var foods = await db.FoodItems
            .Where(x => names.Contains(x.NormalizedName))
            .ToDictionaryAsync(x => x.NormalizedName, cancellationToken);

        var pantry = await db.PantryItems
            .Where(x => x.UserId == userId && names.Contains(x.FoodItem.NormalizedName))
            .ToDictionaryAsync(x => x.FoodItemId, cancellationToken);

        foreach (var row in rows)
        {
            var name = FoodItemNameNormalizer.NormalizeName(row.Name);
            if (!foods.TryGetValue(name, out var food))
            {
                food = new FoodItem
                {
                    Name = FoodItemNameNormalizer.CleanDisplayName(row.Name),
                    NormalizedName = name
                };
                foods.Add(name, food);
            }

            if (!pantry.TryGetValue(food.Id, out var existing))
            {
                db.PantryItems.Add(new PantryItem
                {
                    UserId = userId,
                    FoodItem = food,
                    Quantity = row.Quantity!.Value,
                    Unit = row.Unit
                });
                continue;
            }

            var combined = units.MergeWithExisting(row.Name, row.Quantity!.Value, row.Unit,
                [new PantryQuantityItem { Quantity = existing.Quantity, Unit = existing.Unit }]);

            if (combined.HasErrors)
                return new(ReceiptSaveStatus.Invalid, combined.Errors);

            existing.Quantity = combined.Quantity;
            existing.Unit = combined.Unit;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(ReceiptSaveStatus.Saved, Array.Empty<string>());
    }

    internal static ReceiptSaveStatus ComparePayloadHashes(byte[] savedHash, byte[] incomingHash)
    {
        return savedHash.SequenceEqual(incomingHash) ? ReceiptSaveStatus.AlreadySaved : ReceiptSaveStatus.Conflict;
    }

    internal static byte[] ComputePayloadHash(IEnumerable<PantryItemInputViewModel> rows)
    {
        // MergeRowsByFoodName has already converted units. Ignore row order,
        // decimal scale, casing and form fields that do not affect stock.
        var items = rows.Select(row => new
        {
            Name = FoodItemNameNormalizer.NormalizeName(row.Name),
            Quantity = row.Quantity!.Value.ToString(
                "G29", CultureInfo.InvariantCulture),
            row.Unit
        }).OrderBy(item => item.Name, StringComparer.Ordinal);

        return SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(items));
    }
}
