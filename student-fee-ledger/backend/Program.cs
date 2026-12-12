using Microsoft.AspNetCore.Routing;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

if (string.IsNullOrEmpty(config["urls"]))
{
    builder.WebHost.UseUrls("http://localhost:8080");
}

var postgresConnection = config["PG_CONNECTION"]
    ?? throw new InvalidOperationException("Set PG_CONNECTION.");
var redisConnection = config["REDIS_CONNECTION"] ?? "localhost:6379";
var uiOrigin = config["UI_ORIGIN"] ?? "http://localhost:5173";

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(postgresConnection));
builder.Services.AddSingleton<Database>();
builder.Services.AddSingleton(services =>
    new LineCache(redisConnection, services.GetRequiredService<ILogger<LineCache>>()));

builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy
        .WithOrigins(uiOrigin)
        .AllowAnyMethod()
        .AllowAnyHeader());
});

var app = builder.Build();
app.UseCors();
app.UseMiddleware<ApiErrors>();

await app.Services.GetRequiredService<Database>().InitializeAsync();

app.MapGet("/health", async (Database database) =>
{
    await using var session = await database.OpenAsync();
    await session.ScalarAsync("SELECT 1");
    return Results.Ok(new { status = "ready" });
});

Catalog.Map(app);
Enrollment.Map(app);
Students.Map(app);
Journal.Map(app);
Reports.Map(app);

app.Run();
