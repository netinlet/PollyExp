using Polly;
using Polly.Contrib.Simmy;
using Polly.Contrib.Simmy.Latency;
using Polly.Contrib.Simmy.Outcomes;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Add console logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Simmy chaos policies - using just latency for now to avoid conflicts
var latencyPolicy = MonkeyPolicy.InjectLatencyAsync(with =>
    with.Latency(TimeSpan.FromMilliseconds(GetChaosValue("latency", 100, 5000)))
        .InjectionRate(GetChaosRate("latency"))
        .Enabled(GetChaosEnabled("latency")));

// Exception policy - simplified to avoid parameter conflicts
var exceptionPolicy = MonkeyPolicy.InjectExceptionAsync(with =>
    with.Fault(new HttpRequestException("Chaos monkey strikes!"))
        .InjectionRate(GetChaosRate("exception"))
        .Enabled(GetChaosEnabled("exception")));

// Use just latency policy for now - can add exception back later
var chaosPolicy = latencyPolicy;


// Fast endpoint (< 100ms)
app.MapGet("/api/fast", async (HttpContext context, ILogger<Program> logger) =>
{
    logger.LogInformation("Fast endpoint called");
    try
    {
        return await chaosPolicy.ExecuteAsync(async () =>
        {
            await Task.Delay(Random.Shared.Next(10, 50));
            logger.LogInformation("Fast endpoint responding successfully");
            return Results.Ok(new { message = "Fast response", timestamp = DateTime.UtcNow, processingTime = "10-50ms" });
        });
    }
    catch (Exception ex)
    {
        logger.LogWarning("Fast endpoint chaos injection triggered: {ExceptionType}", ex.GetType().Name);
        throw; // Re-throw for Polly policies to handle
    }
})
.WithName("FastEndpoint")
.WithSummary("Fast endpoint with chaos injection");

// Slow endpoint (1-5 seconds)
app.MapGet("/api/slow", async (HttpContext context) =>
{
    return await chaosPolicy.ExecuteAsync(async () =>
    {
        var delay = Random.Shared.Next(1000, 5000);
        await Task.Delay(delay);
        return Results.Ok(new { message = "Slow response", timestamp = DateTime.UtcNow, processingTime = $"{delay}ms" });
    });
})
.WithName("SlowEndpoint")
.WithSummary("Slow endpoint with chaos injection");

// Database-like operations
app.MapGet("/api/database/users", async (HttpContext context) =>
{
    return await chaosPolicy.ExecuteAsync(async () =>
    {
        await Task.Delay(Random.Shared.Next(100, 500)); // Simulate DB query
        var users = Enumerable.Range(1, 10).Select(i => new
        {
            Id = i,
            Name = $"User {i}",
            Email = $"user{i}@example.com",
            CreatedAt = DateTime.UtcNow.AddDays(-Random.Shared.Next(1, 365))
        }).ToArray();
        return Results.Ok(users);
    });
})
.WithName("GetUsers")
.WithSummary("Database-like operation with chaos injection");

app.MapPost("/api/database/users", async (HttpContext context) =>
{
    return await chaosPolicy.ExecuteAsync(async () =>
    {
        await Task.Delay(Random.Shared.Next(200, 800)); // Simulate DB insert
        var user = new
        {
            Id = Random.Shared.Next(1000, 9999),
            Name = "New User",
            Email = "newuser@example.com",
            CreatedAt = DateTime.UtcNow
        };
        return Results.Created($"/api/database/users/{user.Id}", user);
    });
})
.WithName("CreateUser")
.WithSummary("Database insert operation with chaos injection");

// External service calls
app.MapGet("/api/external/weather", async (HttpContext context) =>
{
    return await chaosPolicy.ExecuteAsync(async () =>
    {
        await Task.Delay(Random.Shared.Next(500, 2000)); // Simulate external API call
        var weather = new
        {
            Temperature = Random.Shared.Next(-10, 40),
            Description = new[] { "Sunny", "Cloudy", "Rainy", "Stormy" }[Random.Shared.Next(4)],
            Humidity = Random.Shared.Next(30, 90),
            Location = "Test City",
            Timestamp = DateTime.UtcNow
        };
        return Results.Ok(weather);
    });
})
.WithName("ExternalWeather")
.WithSummary("External service call with chaos injection");

// File I/O operations
app.MapGet("/api/files/{filename}", async (string filename, HttpContext context) =>
{
    return await chaosPolicy.ExecuteAsync(async () =>
    {
        await Task.Delay(Random.Shared.Next(100, 1000)); // Simulate file read
        var fileContent = new
        {
            FileName = filename,
            Size = Random.Shared.Next(1024, 1024 * 1024),
            Content = $"File content for {filename}",
            LastModified = DateTime.UtcNow.AddDays(-Random.Shared.Next(1, 30))
        };
        return Results.Ok(fileContent);
    });
})
.WithName("GetFile")
.WithSummary("File I/O operation with chaos injection");

// Health check endpoint without chaos
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "healthy",
    timestamp = DateTime.UtcNow,
    chaos = new
    {
        latency = new { enabled = GetChaosEnabled("latency"), rate = GetChaosRate("latency") },
        exception = new { enabled = GetChaosEnabled("exception"), rate = GetChaosRate("exception") },
        behavior = new { enabled = GetChaosEnabled("behavior"), rate = GetChaosRate("behavior") }
    }
}))
.WithName("HealthCheck")
.WithSummary("Health check endpoint");

// Reliable endpoints without chaos for baseline testing
app.MapGet("/api/reliable/fast", async (HttpContext context, ILogger<Program> logger) =>
{
    logger.LogInformation("Reliable fast endpoint called");
    await Task.Delay(Random.Shared.Next(10, 50));
    logger.LogInformation("Reliable fast endpoint responding successfully");
    return Results.Ok(new { message = "Reliable fast response", timestamp = DateTime.UtcNow, processingTime = "10-50ms" });
})
.WithName("ReliableFast")
.WithSummary("Reliable fast endpoint without chaos");

app.MapGet("/api/reliable/medium", async (HttpContext context, ILogger<Program> logger) =>
{
    logger.LogInformation("Reliable medium endpoint called");
    await Task.Delay(Random.Shared.Next(200, 800));
    logger.LogInformation("Reliable medium endpoint responding successfully");
    return Results.Ok(new { message = "Reliable medium response", timestamp = DateTime.UtcNow, processingTime = "200-800ms" });
})
.WithName("ReliableMedium")
.WithSummary("Reliable medium endpoint without chaos");

app.MapGet("/api/reliable/users", async (HttpContext context, ILogger<Program> logger) =>
{
    logger.LogInformation("Reliable users endpoint called");
    await Task.Delay(Random.Shared.Next(50, 200)); // Simulate fast DB query
    var users = Enumerable.Range(1, 5).Select(i => new
    {
        Id = i,
        Name = $"User {i}",
        Email = $"user{i}@example.com",
        CreatedAt = DateTime.UtcNow.AddDays(-Random.Shared.Next(1, 365))
    }).ToArray();
    logger.LogInformation("Reliable users endpoint responding successfully");
    return Results.Ok(users);
})
.WithName("ReliableGetUsers")
.WithSummary("Reliable database operation without chaos");

// Configuration endpoint
app.MapGet("/api/chaos/config", (HttpContext context) =>
{
    var config = new
    {
        latency = new
        {
            enabled = GetChaosEnabled("latency"),
            rate = GetChaosRate("latency"),
            minMs = GetChaosValue("latency-min", 100, 100),
            maxMs = GetChaosValue("latency-max", 5000, 5000)
        },
        exception = new
        {
            enabled = GetChaosEnabled("exception"),
            rate = GetChaosRate("exception")
        },
        behavior = new
        {
            enabled = GetChaosEnabled("behavior"),
            rate = GetChaosRate("behavior"),
            minMs = GetChaosValue("behavior-min", 50, 50),
            maxMs = GetChaosValue("behavior-max", 2000, 2000)
        }
    };
    return Results.Ok(config);
})
.WithName("ChaosConfig")
.WithSummary("Current chaos configuration");

var logger = app.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("🚀 ChaosApi started!");
logger.LogInformation("Available endpoints:");
logger.LogInformation("  - GET /api/reliable/fast (baseline testing)");
logger.LogInformation("  - GET /api/reliable/medium (baseline testing)");
logger.LogInformation("  - GET /api/reliable/users (baseline testing)");
logger.LogInformation("  - GET /api/fast (with chaos)");
logger.LogInformation("  - GET /api/slow (with chaos)");
logger.LogInformation("  - GET /api/health (health check)");
logger.LogInformation("  - GET /api/chaos/config (chaos configuration)");
logger.LogInformation("Chaos injection rates: {LatencyRate}% latency, {ExceptionRate}% exceptions",
    GetChaosRate("latency") * 100, GetChaosRate("exception") * 100);

app.Run();

// Helper functions for chaos configuration
static bool GetChaosEnabled(string type)
{
    var env = Environment.GetEnvironmentVariable($"CHAOS_{type.ToUpper()}_ENABLED");
    return bool.TryParse(env, out var enabled) ? enabled : true; // Default to enabled
}

static double GetChaosRate(string type)
{
    var env = Environment.GetEnvironmentVariable($"CHAOS_{type.ToUpper()}_RATE");
    return double.TryParse(env, out var rate) ? rate : 0.1; // Default to 10% for dramatic demonstration
}

static int GetChaosValue(string type, int defaultValue, int maxValue = 0)
{
    var env = Environment.GetEnvironmentVariable($"CHAOS_{type.ToUpper()}");
    return int.TryParse(env, out var value) ? value : defaultValue;
}

static Exception GetRandomException()
{
    var exceptions = new Exception[]
    {
        new TimeoutException("Simulated timeout error"),
        new HttpRequestException("Simulated network error"),
        new InvalidOperationException("Simulated service unavailable"),
        new TaskCanceledException("Simulated operation cancelled"),
        new ApplicationException("Simulated application error")
    };
    return exceptions[Random.Shared.Next(exceptions.Length)];
}