using System.Data;
using Microsoft.Data.SqlClient;

sealed record SaveResult(int Status, DateTimeOffset? MeetingAt);
sealed record Notice(long Id, bool Accepted, DateTimeOffset RecordedAt, DateTimeOffset? MeetingAt);

sealed class InviteStore(InviteSettings settings)
{
    public async Task<SaveResult> SaveAsync(bool accepted, DateTimeOffset? meetingAt, CancellationToken ct)
    {
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = Procedure(connection, "SaveCoffeeResponse");
        command.Parameters.Add("@InviteHash", SqlDbType.Binary, 32).Value = settings.TokenHash;
        command.Parameters.Add("@Accepted", SqlDbType.Bit).Value = accepted;
        command.Parameters.Add("@MeetingAt", SqlDbType.DateTimeOffset).Value = (object?)meetingAt ?? DBNull.Value;
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("SQL kayıt sonucu dönmedi.");
        return new(reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetDateTimeOffset(1));
    }

    public async Task<Notice?> NextNoticeAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = Procedure(connection, "NextCoffeeNotice");
        command.Parameters.Add("@InviteHash", SqlDbType.Binary, 32).Value = settings.TokenHash;
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        return new(reader.GetInt64(0), reader.GetBoolean(1), reader.GetDateTimeOffset(2),
            reader.IsDBNull(3) ? null : reader.GetDateTimeOffset(3));
    }

    public async Task CompleteNoticeAsync(long id, CancellationToken ct)
    {
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = Procedure(connection, "CompleteCoffeeNotice");
        command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
        command.Parameters.Add("@InviteHash", SqlDbType.Binary, 32).Value = settings.TokenHash;
        await command.ExecuteNonQueryAsync(ct);
    }

    private static SqlCommand Procedure(SqlConnection connection, string name) => new($"dbo.{name}", connection)
    {
        CommandType = CommandType.StoredProcedure,
        CommandTimeout = 10
    };
}
