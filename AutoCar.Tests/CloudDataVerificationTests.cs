using System.Data;
using AutoCar.Api.Data;
using Xunit;

namespace AutoCar.Tests;

public class CloudDataVerificationTests
{
    [Fact]
    public async Task VerificationDetectsMissingChangedAndAdditionalRowsRegardlessOfOrder()
    {
        using var source = Rows([1, "unchanged"], [2, "old"], [3, "missing"]);
        using var target = Rows([4, "cloud-only"], [2, "changed"], [1, "unchanged"]);
        var result = await CloudDataVerification.CompareRows(source, target, [0]);
        Assert.Equal(new CloudDataVerification.Result(3, 1, 1, 1, 1), result);
        Assert.False(result.SourcePreserved);
    }

    [Fact]
    public async Task VerificationNormalizesUtcDecimalAndBinaryButDistinguishesNullAndEmpty()
    {
        using var source = Rows([1, 12.00m, new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.FromHours(7)).AddTicks(1234567), new byte[] { 1, 2 }, DBNull.Value]);
        using var target = Rows([1, 12m, new DateTime(2026, 12, 19, 5, 0, 0, DateTimeKind.Utc).AddTicks(1234560), new byte[] { 1, 2 }, DBNull.Value]);
        Assert.True((await CloudDataVerification.CompareRows(source, target, [0])).SourcePreserved);
        using var nullRow = Rows([1, DBNull.Value]);
        using var emptyRow = Rows([1, ""]);
        Assert.Equal(1, (await CloudDataVerification.CompareRows(nullRow, emptyRow, [0])).Different);
    }

    [Fact]
    public async Task VerificationUsesEveryCompositeKeyColumnAndAllowsCloudAdditions()
    {
        using var source = Rows(["user", "Admin", "membership"]);
        using var target = Rows(["user", "Customer", "membership"], ["user", "Admin", "membership"]);
        var result = await CloudDataVerification.CompareRows(source, target, [0, 1]);
        Assert.True(result.SourcePreserved);
        Assert.Equal(1, result.DestinationOnly);
    }

    private static DataTableReader Rows(params object[][] rows)
    {
        var table = new DataTable();
        for (var i = 0; i < rows[0].Length; i++) table.Columns.Add("Column" + i, typeof(object));
        foreach (var row in rows) table.Rows.Add(row);
        return table.CreateDataReader();
    }
}
