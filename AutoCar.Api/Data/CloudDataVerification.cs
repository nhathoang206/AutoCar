using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace AutoCar.Api.Data;

public static class CloudDataVerification
{
    public sealed record Result(long Source, long Matched, long Missing, long Different, long DestinationOnly)
    {
        public bool SourcePreserved => Missing == 0 && Different == 0;
    }

    public static async Task Run(IConfiguration config, PostgresDbContext target, bool ignoreViewCounts = false)
    {
        var sourceString = config.GetConnectionString("SqlServerSource");
        if (string.IsNullOrWhiteSpace(sourceString))
            throw new CloudOperationException("Configure ConnectionStrings:SqlServerSource locally to verify the original data.");
        await using var source = new SqlConnection(sourceString);
        await source.OpenAsync();
        await using var sourceTx = (SqlTransaction)await source.BeginTransactionAsync(IsolationLevel.Serializable);
        await using var targetTx = await target.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var connection = (NpgsqlConnection)target.Database.GetDbConnection();
        var preserved = true;
        if (ignoreViewCounts) Console.WriteLine("Ignoring CarVariants.Views, which changes when a car is viewed. All other source scalar values are compared.");
        foreach (var entity in SqlServerDataTransfer.OrderedEntities(target.Model))
        {
            var name = entity.GetTableName()!;
            var store = StoreObjectIdentifier.Table(name, entity.GetSchema());
            var properties = entity.GetProperties().Where(p => p.Name != "RowVersion" &&
                !(ignoreViewCounts && name == "CarVariants" && p.Name == "Views")).ToArray();
            var columns = properties.Select(p => p.GetColumnName(store)!).ToArray();
            var keyIndexes = entity.FindPrimaryKey()!.Properties.Select(p => Array.IndexOf(properties, p)).ToArray();
            await using var selectSource = new SqlCommand(
                $"SELECT {string.Join(",", columns.Select(c => "[" + c.Replace("]", "]]") + "]"))} FROM [dbo].[{name.Replace("]", "]]")}]", source, sourceTx) { CommandTimeout = 120 };
            await using var selectTarget = new NpgsqlCommand(
                $"SELECT {string.Join(",", columns.Select(Quote))} FROM {Quote(entity.GetSchema()!)}.{Quote(name)}", connection,
                (NpgsqlTransaction)targetTx.GetDbTransaction()) { CommandTimeout = 120 };
            await using var sourceRows = await selectSource.ExecuteReaderAsync();
            await using var targetRows = await selectTarget.ExecuteReaderAsync();
            var differences = new Dictionary<int, long>();
            var result = await CompareRows(sourceRows, targetRows, keyIndexes,
                index => differences[index] = differences.GetValueOrDefault(index) + 1);
            preserved &= result.SourcePreserved;
            Console.WriteLine($"{name}: source={result.Source}; matched={result.Matched}; missing={result.Missing}; different={result.Different}; destination-only={result.DestinationOnly}");
            if (differences.Count > 0)
                Console.WriteLine("  Different columns: " + string.Join(", ", differences.OrderBy(x => x.Key).Select(x => $"{columns[x.Key]}={x.Value}")));
        }
        if (!preserved)
            throw new CloudOperationException("Source verification found missing or different rows. No data was changed. Review the differences before any further transfer.");
        Console.WriteLine($"Verified all 21 tables: every source row and compared scalar value is preserved (except regenerated RowVersion{(ignoreViewCounts ? " and live view counts" : "")}). Additional Cloud rows were retained. No data was changed.");
    }

    // Only counts leave this process. Account hashes, tokens and business values are never logged.
    public static async Task<Result> CompareRows(DbDataReader source, DbDataReader target, int[] keyIndexes, Action<int>? onDifferentColumn = null)
    {
        var expected = await Fingerprints(source, keyIndexes);
        var actual = await Fingerprints(target, keyIndexes);
        long matched = 0, missing = 0, different = 0;
        foreach (var (key, value) in expected)
        {
            if (!actual.TryGetValue(key, out var other)) missing++;
            else if (value.SequenceEqual(other)) matched++;
            else
            {
                different++;
                for (var i = 0; i < value.Length; i++)
                    if (value[i] != other[i]) onDifferentColumn?.Invoke(i);
            }
        }
        return new(expected.Count, matched, missing, different, actual.Keys.LongCount(k => !expected.ContainsKey(k)));
    }

    private static async Task<Dictionary<string, string[]>> Fingerprints(DbDataReader rows, int[] keyIndexes)
    {
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        while (await rows.ReadAsync())
        {
            var values = Enumerable.Range(0, rows.FieldCount).Select(i => Normalize(rows.GetValue(i))).ToArray();
            var key = Digest(keyIndexes.Select(i => values[i]));
            result.Add(key, values.Select(value => Digest([value])).ToArray());
        }
        return result;
    }

    private static string? Normalize(object value) => value switch
    {
        DBNull => null,
        byte[] bytes => Convert.ToBase64String(bytes),
        DateTimeOffset date => Timestamp(date.UtcDateTime),
        DateTime date => Timestamp(date.ToUniversalTime()),
        decimal number => number.ToString("G29", CultureInfo.InvariantCulture),
        IFormattable formatted => formatted.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()
    };

    // PostgreSQL timestamps store microseconds; SQL Server datetimeoffset can store 100 ns ticks.
    private static string Timestamp(DateTime utc) =>
        new DateTime(utc.Ticks - utc.Ticks % 10, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    private static string Digest(IEnumerable<string?> values) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(values))));
    private static string Quote(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";
}
