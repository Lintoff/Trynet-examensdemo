using System.Data;
using Microsoft.EntityFrameworkCore;

namespace Trynet.Api.Data;

public interface IConsultantIdAllocator
{
    Task<long> NextAsync(CancellationToken ct);
}

public sealed class PostgresConsultantIdAllocator(TrynetDbContext db) : IConsultantIdAllocator
{
    public const string SequenceName = "candidate_consultant_number_seq";

    public async Task<long> NextAsync(CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = $"SELECT nextval('{SequenceName}')";
            command.CommandType = CommandType.Text;
            return Convert.ToInt64(await command.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
