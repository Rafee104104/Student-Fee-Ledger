using Npgsql;

sealed class RuleError(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

sealed class ApiErrors(RequestDelegate next, ILogger<ApiErrors> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception error) when (!context.Response.HasStarted)
        {
            var (status, message) = Describe(error);
            if (status >= 500)
            {
                logger.LogError(error, "Failed to handle {Path}", context.Request.Path);
            }

            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(new { error = message });
        }
    }

    private static (int Status, string Message) Describe(Exception error) => error switch
    {
        RuleError rule => (rule.Status, rule.Message),
        BadHttpRequestException request =>
            (request.StatusCode, "Check the request fields, data types and JSON format."),
        PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } =>
            (409, "That name or identifier is already in use."),
        PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } =>
            (422, "The selected branch, program or course does not exist."),
        PostgresException { SqlState: PostgresErrorCodes.CheckViolation } =>
            (422, "One of the values is outside the allowed range."),
        NpgsqlException => (503, "The database could not complete this request. Try again."),
        _ => (500, "The server could not finish this request. Please try again.")
    };
}
