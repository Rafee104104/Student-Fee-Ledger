using System.Data;
using Npgsql;

sealed class Database(NpgsqlDataSource source)
{
    public string CacheNamespace { get; private set; } = "";

    public async Task<Session> OpenAsync()
    {
        var connection = await source.OpenConnectionAsync();
        return new Session(connection);
    }

    public async Task InitializeAsync()
    {
        var schemaPath = Path.Combine(AppContext.BaseDirectory, "schema.sql");
        var schema = await File.ReadAllTextAsync(schemaPath);

        await using var session = await OpenAsync();
        await session.BeginAsync();

        // Allow only one API replica to install the schema at a time.
        await session.ExecuteAsync("SELECT pg_advisory_xact_lock(402801)");
        await session.ExecuteAsync(schema);
        CacheNamespace = await session.RequiredAsync<string>(
            "SELECT cache_namespace::text FROM ledger_identity");

        await session.CommitAsync();
    }
}

sealed class Session(NpgsqlConnection connection) : IAsyncDisposable
{
    private NpgsqlTransaction? transaction;

    public async Task BeginAsync()
    {
        transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);
    }

    public Task CommitAsync()
    {
        if (transaction is null)
        {
            throw new InvalidOperationException("Begin a transaction before committing.");
        }

        return transaction.CommitAsync();
    }

    public async Task<int> ExecuteAsync(string sql, params (string, object)[] parameters)
    {
        await using var command = CreateCommand(sql, parameters);
        return await command.ExecuteNonQueryAsync();
    }

    public async Task<object?> ScalarAsync(string sql, params (string, object)[] parameters)
    {
        await using var command = CreateCommand(sql, parameters);
        var result = await command.ExecuteScalarAsync();
        return result is DBNull ? null : result;
    }

    // Use this for queries that always return one non-null value, e.g. INSERT RETURNING id.
    public async Task<T> RequiredAsync<T>(string sql, params (string, object)[] parameters)
    {
        var result = await ScalarAsync(sql, parameters);
        return result is T value
            ? value
            : throw new InvalidOperationException($"Expected a value of type {typeof(T).Name}.");
    }

    private NpgsqlCommand CreateCommand(string sql, (string Name, object Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            // Npgsql rolls back uncommitted writes when the transaction is disposed.
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
        finally
        {
            await connection.DisposeAsync();
        }
    }
}

static class JsonResponse
{
    // PostgreSQL already serialized this payload. Send it as JSON once.
    public static IResult FromSql(string? json, int status = 200)
    {
        if (json is null)
        {
            throw new RuleError(404, "Record not found.");
        }

        return Results.Content(json, "application/json", statusCode: status);
    }
}
