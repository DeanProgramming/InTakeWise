using InTakeWise.Data;
using InTakeWise.Services;
using InTakeWise.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace InTakeWise.Tests.Unit;

public sealed class ReceiptSubmissionServiceTests
{
    private readonly PantryUnitService _units = new();

    [Fact]
    public void EquivalentReceiptPayload_ReturnsAlreadySaved()
    {
        // Arrange
        var saved = Hash(Row("Chicken", 1m, "kg"), Row("Milk", 500m, "ml"));

        var retry = Hash(Row("MILK", 0.50m, "l"), Row(" chicken ", 750m, "grams"), Row("Chicken", 250m, "g"));

        // Act
        var status = ReceiptSubmissionService.ComparePayloadHashes(saved, retry);

        // Assert
        Assert.Equal(ReceiptSaveStatus.AlreadySaved, status);
    }

    [Theory]
    [InlineData("Chicken", 2, "kg")]
    [InlineData("Beef", 1, "kg")]
    [InlineData("Chicken", 1, "packs")]
    public void ChangedReceiptPayload_ReturnsConflict(string name, int quantity, string unit)
    {
        // Arrange
        var saved = Hash(
            Row("Chicken", 1m, "kg"));

        var retry = Hash(
            Row(name, quantity, unit));

        // Act
        var status = ReceiptSubmissionService.ComparePayloadHashes(
            saved, retry);

        // Assert
        Assert.Equal(ReceiptSaveStatus.Conflict, status);
    }

    [Fact]
    public async Task SaveAsync_RejectsEntireReceiptWhenOneItemIsInvalid()
    {
        // Arrange
        // Invalid rows must be rejected before database access.
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().Options;

        await using var db = new ApplicationDbContext(options);

        var sut = new ReceiptSubmissionService(db, options, _units);

        // Act
        var result = await sut.SaveAsync(
            "user-1",
            Guid.NewGuid(),
            [
                Row("Chicken", 1m, "kg"),
                Row("Tomatoes", 400m, "g"),
                Row("Tomatoes", 2m, "tins")
            ]);

        // Assert
        Assert.Equal(ReceiptSaveStatus.Invalid, result.Status);

        var error = Assert.Single(result.Errors);

        Assert.Contains("Tomatoes", error);
        Assert.Contains("incompatible", error);
    }

    private byte[] Hash(params PantryItemInputViewModel[] rows)
    {
        var merged = _units.MergeRowsByFoodName(rows);

        Assert.Empty(merged.Errors);
        Assert.NotEmpty(merged.Rows);

        return ReceiptSubmissionService.ComputePayloadHash(merged.Rows);
    }

    private static PantryItemInputViewModel Row(string name, decimal quantity, string unit) => new()
    {
        Name = name,
        Quantity = quantity,
        Unit = unit
    };
}