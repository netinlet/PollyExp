using Polly;
using Polly.Extensions.Http;
using Polly.Timeout;
using System.Diagnostics;

namespace PollyTests;

class Program
{
    private static readonly HttpClient httpClient = new(new HttpClientHandler()
    {
        ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true // Skip SSL validation for localhost
    });
    private static string baseUrl = "https://localhost:7221";

    static async Task Main(string[] args)
    {
        Console.WriteLine("=== Polly Resilience Testing Console ===");
        Console.WriteLine($"Target API: {baseUrl}");
        Console.WriteLine("Testing API connectivity...");

        // Test basic connectivity first
        await TestConnectivity();
        Console.WriteLine();

        if (args.Length > 0)
        {
            await RunTestByFlag(args[0]);
            return;
        }

        await RunInteractiveMode();
    }

    static async Task RunTestByFlag(string flag)
    {
        switch (flag.ToLower())
        {
            case "--retry":
                await TestRetryPolicy();
                break;
            case "--circuit-breaker":
                await TestCircuitBreakerPolicy();
                break;
            case "--timeout":
                await TestTimeoutPolicy();
                break;
            case "--bulkhead":
                await TestBulkheadPolicy();
                break;
            case "--jitter":
                await TestJitterRetryPolicy();
                break;
            case "--combined":
                await TestCombinedPolicies();
                break;
            case "--baseline":
                await TestBaseline();
                break;
            case "--all":
                await RunAllTests();
                break;
            default:
                Console.WriteLine($"Unknown flag: {flag}");
                ShowHelp();
                break;
        }
    }

    static async Task RunInteractiveMode()
    {
        while (true)
        {
            ShowMenu();
            var choice = Console.ReadLine();

            switch (choice)
            {
                case "1":
                    await TestRetryPolicy();
                    break;
                case "2":
                    await TestCircuitBreakerPolicy();
                    break;
                case "3":
                    await TestTimeoutPolicy();
                    break;
                case "4":
                    await TestBulkheadPolicy();
                    break;
                case "5":
                    await TestJitterRetryPolicy();
                    break;
                case "6":
                    await TestCombinedPolicies();
                    break;
                case "7":
                    await TestBaseline();
                    break;
                case "8":
                    await RunAllTests();
                    break;
                case "0":
                case "exit":
                case "quit":
                    Console.WriteLine("Goodbye!");
                    return;
                default:
                    Console.WriteLine("Invalid choice. Please try again.");
                    break;
            }

            Console.WriteLine("\nPress any key to continue...");
            Console.ReadKey();
            Console.Clear();
        }
    }

    static void ShowMenu()
    {
        Console.WriteLine("Choose a resilience policy to test:");
        Console.WriteLine("1. Retry Policy (vs chaotic endpoints)");
        Console.WriteLine("2. Circuit Breaker + Bulkhead (vs chaotic endpoints)");
        Console.WriteLine("3. Timeout Policy (vs slow endpoints)");
        Console.WriteLine("4. Bulkhead Policy (concurrent testing)");
        Console.WriteLine("5. Jitter Delay Retry (vs chaotic endpoints)");
        Console.WriteLine("6. Combined Policies (PolicyWrap)");
        Console.WriteLine("7. Baseline Test (vs reliable endpoints)");
        Console.WriteLine("8. Run All Tests");
        Console.WriteLine("0. Exit");
        Console.Write("Enter your choice: ");
    }

    static void ShowHelp()
    {
        Console.WriteLine("Available flags:");
        Console.WriteLine("  --retry          Test retry policy");
        Console.WriteLine("  --circuit-breaker Test circuit breaker policy");
        Console.WriteLine("  --timeout        Test timeout policy");
        Console.WriteLine("  --bulkhead       Test bulkhead policy");
        Console.WriteLine("  --jitter         Test jitter retry policy");
        Console.WriteLine("  --combined       Test combined policies");
        Console.WriteLine("  --baseline       Test baseline (reliable endpoints)");
        Console.WriteLine("  --all            Run all tests");
    }

    static async Task TestConnectivity()
    {
        // Try HTTPS first
        try
        {
            Console.WriteLine($"Attempting to connect to {baseUrl}/api/health...");
            var response = await httpClient.GetAsync($"{baseUrl}/api/health");
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                Console.WriteLine("✅ API is accessible via HTTPS!");
                Console.WriteLine($"Health check response: {response.StatusCode}");
                return;
            }
            else
            {
                Console.WriteLine($"❌ HTTPS returned status: {response.StatusCode}");
            }
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"❌ HTTPS connection failed: {ex.Message}");
        }

        // Try HTTP as fallback
        try
        {
            var httpUrl = "http://localhost:5202";
            Console.WriteLine($"Trying HTTP fallback: {httpUrl}/api/health...");
            var response = await httpClient.GetAsync($"{httpUrl}/api/health");
            if (response.IsSuccessStatusCode)
            {
                Console.WriteLine("✅ API is accessible via HTTP!");
                Console.WriteLine($"Health check response: {response.StatusCode}");
                Console.WriteLine("⚠️  Switching to HTTP for tests");
                baseUrl = httpUrl;
                return;
            }
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"❌ HTTP connection also failed: {ex.Message}");
        }

        Console.WriteLine("❌ Cannot connect to API on either HTTPS or HTTP");
        Console.WriteLine("Make sure the ChaosApi is running with: dotnet run --project ChaosApi");
    }

    static async Task TestRetryPolicy()
    {
        Console.WriteLine("\n=== Testing Retry Policy ===");

        var retryPolicy = Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                onRetry: (outcome, timespan, retryCount, context) =>
                {
                    Console.WriteLine($"  Retry {retryCount}: Waiting {timespan.TotalSeconds:F1}s before next attempt");
                });

        await RunTest("Retry Policy", retryPolicy, "/api/external/weather", 5);
    }

    static async Task TestCircuitBreakerPolicy()
    {
        Console.WriteLine("\n=== Testing Circuit Breaker + Bulkhead ===");

        // Create a simple circuit breaker using advanced syntax
        var circuitBreakerPolicy = Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .AdvancedCircuitBreakerAsync(
                failureThreshold: 0.5,
                samplingDuration: TimeSpan.FromSeconds(10),
                minimumThroughput: 3,
                durationOfBreak: TimeSpan.FromSeconds(10),
                onBreak: (exception, duration) =>
                {
                    Console.WriteLine($"  Circuit breaker opened for {duration.TotalSeconds}s due to: {exception.GetType().Name}");
                },
                onReset: () =>
                {
                    Console.WriteLine("  Circuit breaker reset - back to closed state");
                },
                onHalfOpen: () =>
                {
                    Console.WriteLine("  Circuit breaker half-open - testing if service recovered");
                });

        var bulkheadPolicy = Policy.BulkheadAsync(maxParallelization: 2, maxQueuingActions: 4,
            onBulkheadRejectedAsync: (context) =>
            {
                Console.WriteLine("  Bulkhead rejected - too many concurrent requests");
                return Task.CompletedTask;
            });

        var combinedPolicy = Policy.WrapAsync(bulkheadPolicy, circuitBreakerPolicy);

        await RunTest("Circuit Breaker + Bulkhead", combinedPolicy, "/api/slow", 10);
    }

    static async Task TestTimeoutPolicy()
    {
        Console.WriteLine("\n=== Testing Timeout Policy ===");

        var timeoutPolicy = Policy.TimeoutAsync(4, TimeoutStrategy.Pessimistic,
            onTimeoutAsync: (context, timespan, task) =>
            {
                Console.WriteLine($"  Operation timed out after {timespan.TotalSeconds}s");
                return Task.CompletedTask;
            });

        Console.WriteLine("Testing against slow endpoints (1-5s response time, 4s timeout)...");
        await RunTest("Timeout Policy", timeoutPolicy, "/api/slow", 8);
    }

    static async Task TestBulkheadPolicy()
    {
        Console.WriteLine("\n=== Testing Bulkhead Policy ===");

        var bulkheadPolicy = Policy.BulkheadAsync(
            maxParallelization: 3,
            maxQueuingActions: 2,
            onBulkheadRejectedAsync: (context) =>
            {
                Console.WriteLine($"  Bulkhead rejected request - max concurrency reached");
                return Task.CompletedTask;
            });

        Console.WriteLine("Testing concurrent requests (max 3 parallel, 2 queued)...");
        var tasks = new List<Task>();

        for (int i = 0; i < 8; i++)
        {
            int requestId = i + 1;
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    await bulkheadPolicy.ExecuteAsync(async () =>
                    {
                        Console.WriteLine($"  Request {requestId}: Starting");
                        await httpClient.GetAsync($"{baseUrl}/api/database/users");
                        Console.WriteLine($"  Request {requestId}: Completed");
                    });
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  Request {requestId}: Failed - {ex.GetType().Name}");
                }
            }));
        }

        await Task.WhenAll(tasks);
    }

    static async Task TestJitterRetryPolicy()
    {
        Console.WriteLine("\n=== Testing Jitter Delay Retry ===");

        var jitterRetryPolicy = Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .WaitAndRetryAsync(
                retryCount: 4,
                sleepDurationProvider: (retryAttempt, context) =>
                {
                    var baseDelay = TimeSpan.FromSeconds(Math.Pow(2, retryAttempt));
                    var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 1000));
                    var totalDelay = baseDelay.Add(jitter);
                    Console.WriteLine($"  Retry {retryAttempt}: Base delay {baseDelay.TotalSeconds:F1}s + jitter {jitter.TotalMilliseconds}ms = {totalDelay.TotalSeconds:F1}s");
                    return totalDelay;
                },
                onRetry: (outcome, timespan, retryCount, context) =>
                {
                    Console.WriteLine($"  Attempt {retryCount} failed, waiting {timespan.TotalSeconds:F1}s");
                });

        await RunTest("Jitter Retry Policy", jitterRetryPolicy, "/api/external/weather", 3);
    }

    static async Task TestCombinedPolicies()
    {
        Console.WriteLine("\n=== Testing Combined Policies (PolicyWrap) ===");

        var retryPolicy = Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .WaitAndRetryAsync(2, retryAttempt => TimeSpan.FromSeconds(retryAttempt));

        var circuitBreakerPolicy = Policy
            .Handle<HttpRequestException>()
            .AdvancedCircuitBreakerAsync(0.5, TimeSpan.FromSeconds(10), 2, TimeSpan.FromSeconds(5));

        var timeoutPolicy = Policy.TimeoutAsync(3);

        var bulkheadPolicy = Policy.BulkheadAsync(2, 1);

        var combinedPolicy = Policy.WrapAsync(retryPolicy, circuitBreakerPolicy, timeoutPolicy, bulkheadPolicy);

        Console.WriteLine("Policy stack: Retry -> Circuit Breaker -> Timeout -> Bulkhead");
        await RunTest("Combined Policies", combinedPolicy, "/api/slow", 5);
    }

    static async Task TestBaseline()
    {
        Console.WriteLine("\n=== Testing Baseline (No Policies, Reliable Endpoints) ===");

        // No policy - direct HTTP calls to reliable endpoints
        var noPolicyPolicy = Policy.NoOpAsync();

        Console.WriteLine("Testing reliable fast endpoint...");
        await RunTest("Baseline Fast", noPolicyPolicy, "/api/reliable/fast", 10);

        await Task.Delay(1000);

        Console.WriteLine("Testing reliable medium endpoint...");
        await RunTest("Baseline Medium", noPolicyPolicy, "/api/reliable/medium", 5);

        await Task.Delay(1000);

        Console.WriteLine("Testing reliable users endpoint...");
        await RunTest("Baseline Users", noPolicyPolicy, "/api/reliable/users", 5);
    }

    static async Task RunAllTests()
    {
        Console.WriteLine("\n=== Running All Resilience Tests ===");

        await TestBaseline();
        await Task.Delay(2000);

        await TestRetryPolicy();
        await Task.Delay(2000);

        await TestTimeoutPolicy();
        await Task.Delay(2000);

        await TestJitterRetryPolicy();
        await Task.Delay(2000);

        await TestBulkheadPolicy();
        await Task.Delay(2000);

        await TestCircuitBreakerPolicy();
        await Task.Delay(2000);

        await TestCombinedPolicies();

        Console.WriteLine("\n=== All Tests Completed ===");
    }

    static async Task RunTest(string policyName, IAsyncPolicy policy, string endpoint, int requestCount)
    {
        var results = new List<TestResult>();
        Console.WriteLine($"\nTesting {policyName} with {requestCount} requests to {endpoint}");
        Console.WriteLine(new string('-', 60));

        for (int i = 1; i <= requestCount; i++)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                await policy.ExecuteAsync(async () =>
                {
                    Console.WriteLine($"    Making request to {baseUrl}{endpoint}");
                    var response = await httpClient.GetAsync($"{baseUrl}{endpoint}");
                    Console.WriteLine($"    Response status: {response.StatusCode}");
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadAsStringAsync();
                });

                stopwatch.Stop();
                results.Add(new TestResult { Success = true, Duration = stopwatch.Elapsed });
                Console.WriteLine($"  Request {i:D2}: ✓ Success ({stopwatch.ElapsedMilliseconds:D4}ms)");
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                results.Add(new TestResult { Success = false, Duration = stopwatch.Elapsed, Error = ex.GetType().Name });
                Console.WriteLine($"  Request {i:D2}: ✗ Failed  ({stopwatch.ElapsedMilliseconds:D4}ms) - {ex.GetType().Name}: {ex.Message}");
            }

            await Task.Delay(100); // Small delay between requests
        }

        PrintTestSummary(policyName, results);
    }

    static void PrintTestSummary(string policyName, List<TestResult> results)
    {
        var successCount = results.Count(r => r.Success);
        var failureCount = results.Count - successCount;
        var successRate = (double)successCount / results.Count * 100;
        var avgDuration = results.Average(r => r.TotalMilliseconds);
        var minDuration = results.Min(r => r.TotalMilliseconds);
        var maxDuration = results.Max(r => r.TotalMilliseconds);

        Console.WriteLine(new string('=', 60));
        Console.WriteLine($"📊 {policyName} Summary:");
        Console.WriteLine($"   Success Rate: {successCount}/{results.Count} ({successRate:F1}%)");
        Console.WriteLine($"   Failures:     {failureCount}");
        Console.WriteLine($"   Avg Duration: {avgDuration:F1}ms");
        Console.WriteLine($"   Min Duration: {minDuration:F1}ms");
        Console.WriteLine($"   Max Duration: {maxDuration:F1}ms");

        var errorGroups = results.Where(r => !r.Success).GroupBy(r => r.Error);
        foreach (var group in errorGroups)
        {
            Console.WriteLine($"   {group.Key}: {group.Count()} occurrences");
        }

        Console.WriteLine(new string('=', 60));
    }

    record TestResult
    {
        public bool Success { get; init; }
        public TimeSpan Duration { get; init; }
        public string? Error { get; init; }
        public double TotalMilliseconds => Duration.TotalMilliseconds;
    }
}