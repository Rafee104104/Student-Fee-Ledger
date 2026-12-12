using StackExchange.Redis;

// Each entry holds the course fees and discounts fixed at admission.
sealed class LineCache : IDisposable
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(6);
    private readonly Lazy<Task<ConnectionMultiplexer>> connection;
    private readonly ILogger<LineCache> logger;

    public LineCache(string connectionString, ILogger<LineCache> logger)
    {
        this.logger = logger;

        var options = ConfigurationOptions.Parse(connectionString);
        options.AbortOnConnectFail = false;
        options.ConnectRetry = 0;
        options.ConnectTimeout = 600;
        options.AsyncTimeout = 600;

        connection = new(() => ConnectionMultiplexer.ConnectAsync(options));
    }

    public async Task<string?> ReadAsync(string key)
    {
        try
        {
            var client = await connection.Value;
            if (client.IsConnected)
            {
                var value = await client.GetDatabase().StringGetAsync(key);
                return (string?)value;
            }
        }
        catch (RedisException error)
        {
            logger.LogDebug(error, "Reading admission fees from PostgreSQL");
        }

        return null;
    }

    public async Task WriteAsync(string key, string lines)
    {
        try
        {
            var client = await connection.Value;
            if (client.IsConnected)
            {
                await client.GetDatabase().StringSetAsync(key, lines, Lifetime);
            }
        }
        catch (RedisException error)
        {
            logger.LogDebug(error, "Skipped enrollment cache write");
        }
    }

    public void Dispose()
    {
        if (connection.IsValueCreated && connection.Value.IsCompletedSuccessfully)
        {
            connection.Value.Result.Dispose();
        }
    }
}
