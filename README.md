# PollyExp - Polly Resilience Testing Experiment

An experimental .NET solution for testing and demonstrating resilience patterns using [Polly](https://github.com/App-vNext/Polly) and chaos engineering with [Simmy](https://github.com/Polly-Contrib/Simmy).

## 🎯 Purpose

This project demonstrates how to:
- Implement chaos engineering in .NET applications
- Test various Polly resilience policies against realistic failure scenarios
- Compare baseline performance vs resilience-enhanced performance
- Observe policy behavior under different failure conditions

## 🏗️ Architecture

### ChaosApi - Chaos Engineering API
A .NET 9.0 ASP.NET Core Web API that simulates various failure scenarios using Simmy fault injection.

**Endpoints:**
- **Reliable Endpoints** (baseline testing):
  - `GET /api/reliable/fast` - Consistent fast responses (10-50ms)
  - `GET /api/reliable/medium` - Consistent medium responses (200-800ms)
  - `GET /api/reliable/users` - Reliable database simulation (50-200ms)
- **Chaotic Endpoints** (10% failure injection):
  - `GET /api/fast` - Fast responses with latency injection
  - `GET /api/slow` - Slow responses with latency injection
  - `GET /api/database/users` - Database operations with chaos
  - `GET /api/external/weather` - External service simulation with chaos
  - `GET /api/files/{filename}` - File I/O operations with chaos
- **Utility Endpoints**:
  - `GET /api/health` - Health check
  - `GET /api/chaos/config` - Current chaos configuration

### PollyTests - Interactive Resilience Testing Console
A .NET 9.0 console application that tests various Polly resilience policies against the ChaosApi.

**Supported Policies:**
- Retry Policy (exponential backoff)
- Advanced Circuit Breaker + Bulkhead
- Timeout Policy (pessimistic strategy)
- Bulkhead Policy (concurrency limiting)
- Jitter Delay Retry (randomized backoff)
- Combined Policies (PolicyWrap)

## 🚀 Getting Started

### Prerequisites
- .NET 9.0 SDK
- Visual Studio 2022 or VS Code (optional)

### Running the Experiment

1. **Start the Chaos API** (in one terminal):
   ```bash
   dotnet run --project ChaosApi
   ```

   You should see startup logs like:
   ```
   🚀 ChaosApi started!
   Available endpoints:
     - GET /api/reliable/fast (baseline testing)
     - GET /api/reliable/medium (baseline testing)
     - GET /api/reliable/users (baseline testing)
     - GET /api/fast (with chaos)
     - GET /api/slow (with chaos)
     - GET /api/health (health check)
     - GET /api/chaos/config (chaos configuration)
   Chaos injection rates: 10% latency, 10% exceptions
   ```

   The API will start on https://localhost:7221

2. **Test API connectivity** (optional):
   Open a browser or use curl to test:
   - https://localhost:7221/api/health
   - https://localhost:7221/api/reliable/fast

3. **Run the Resilience Tests** (in another terminal):
   ```bash
   # Interactive mode
   dotnet run --project PollyTests

   # Or run specific tests
   dotnet run --project PollyTests -- --baseline
   dotnet run --project PollyTests -- --retry
   dotnet run --project PollyTests -- --circuit-breaker
   dotnet run --project PollyTests -- --all
   ```

### Troubleshooting

If you see HttpRequestExceptions with ~4000ms timeouts:
1. Make sure the ChaosApi is running: `dotnet run --project ChaosApi`
2. Check that the API is accessible at https://localhost:7221/api/health
3. The PollyTests will automatically try HTTP fallback if HTTPS fails

When the API is working correctly, you should see logs like:
```
info: Program[0]
      Reliable fast endpoint called
info: Program[0]
      Reliable fast endpoint responding successfully
```

### Available Test Options

| Flag | Description |
|------|-------------|
| `--baseline` | Test reliable endpoints without policies |
| `--retry` | Test retry policies against chaotic endpoints |
| `--circuit-breaker` | Test circuit breaker + bulkhead policies |
| `--timeout` | Test timeout policies against slow endpoints |
| `--bulkhead` | Test bulkhead policies with concurrent load |
| `--jitter` | Test jitter-based retry policies |
| `--combined` | Test combined policy wrapping |
| `--all` | Run all tests sequentially |

## ⚙️ Configuration

### Chaos Engineering Settings

Control chaos injection via environment variables:

```bash
# Enable/disable chaos types (default: true)
CHAOS_LATENCY_ENABLED=true
CHAOS_EXCEPTION_ENABLED=true

# Set injection rates 0.0-1.0 (default: 0.1 = 10%)
CHAOS_LATENCY_RATE=0.1
CHAOS_EXCEPTION_RATE=0.1

# Configure chaos values
CHAOS_LATENCY=1000  # Max latency in ms
```

### Example Chaos Configuration

```bash
# High chaos (50% failure rate)
set CHAOS_LATENCY_RATE=0.5
set CHAOS_EXCEPTION_RATE=0.5

# Low chaos (1% failure rate)
set CHAOS_LATENCY_RATE=0.01
set CHAOS_EXCEPTION_RATE=0.01
```

## 📊 What You'll Observe

### Baseline Tests
- **~100% success rate** against reliable endpoints
- Consistent response times
- No policy overhead

### Chaotic Endpoint Tests
- **~90% success rate** without policies (10% chaos injection)
- **Higher success rates** with retry policies
- **Controlled failures** with circuit breaker policies
- **Timeout protection** with timeout policies
- **Best performance** with combined policies

### Example Output
```
📊 Retry Policy Summary:
   Success Rate: 8/10 (80.0%)
   Failures:     2
   Avg Duration: 156.3ms
   Min Duration: 45.2ms
   Max Duration: 2104.7ms
   HttpRequestException: 1 occurrences
   TimeoutException: 1 occurrences
```

## 🧪 Experimental Features

This is an experimental project for learning and testing:

- **Simmy Integration** - Demonstrates fault injection patterns
- **Policy Comparison** - Side-by-side resilience policy evaluation
- **Interactive Testing** - Real-time policy behavior observation
- **Chaos Engineering** - Production-ready failure simulation techniques

## 🛠️ Development

### Building
```bash
dotnet build
```

### Project Structure
```
PollyExp/
├── ChaosApi/              # Web API with chaos injection
│   ├── Program.cs         # Minimal API endpoints with Simmy
│   └── ChaosApi.csproj    # Project with Polly/Simmy packages
└── PollyTests/            # Resilience testing console app
    ├── Program.cs         # Interactive policy testing
    └── PollyTests.csproj  # Project with Polly packages
```

## 📚 Learning Resources

- [Polly Documentation](https://www.pollydocs.org/)
- [Simmy Chaos Engineering](https://github.com/Polly-Contrib/Simmy)
- [.NET Resilience Patterns](https://docs.microsoft.com/en-us/dotnet/architecture/cloud-native/resilience-patterns)
- [Chaos Engineering Principles](https://principlesofchaos.org/)

## ⚠️ Important Notes

- This is an **experimental project** for learning and testing purposes
- **Not intended for production use** without significant modifications
- SSL validation is disabled for localhost testing
- Chaos injection may cause requests to fail by design
- Use reliable endpoints for baseline performance testing

## 🤝 Contributing

This is an experimental project. Feel free to:
- Experiment with different Polly policies
- Add new chaos injection scenarios
- Test different failure patterns
- Share your findings and improvements

## 📄 License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

---

*Built with .NET 9.0, Polly 8.6.3, and Simmy for chaos engineering experiments.*