# Builder

`HomeConnectBuilder.Create()` starts the configuration. `Build(actorSystem)` returns an `IHomeConnectClient` on your `ActorSystem`.

| Method | What it does | Default |
|---|---|---|
| `UseProduction()` / `UseSimulator()` | Sets the base address | required |
| `BaseAddress(uri)` | Custom base address, for example a test proxy | |
| `TokenProvider(func)` | Bearer token source, called per request and per (re)subscribe | required |
| `StaticAccessToken(token)` | Fixed token for short demos | |
| `UseHttpClient(client)` | Your own `HttpClient`. You own its lifetime | internal |
| `ConfigureHttpClient(action)` | Adjusts the internal `HttpClient` | |
| `CommandCapacity(n)` | Capacity of the bounded command channel | 64 |
| `RestParallelism(n)` | REST requests in flight | 4 |
| `MaxConcurrentSubscriptions(n)` | Parallel event streams | 4 |
| `RestTimeout(timeout)` | Timeout per REST request | 30 s |
| `RateLimit(requests, per)` | Shapes REST requests to a rate. Bursts are delayed, not failed | 50 per 60 s |
| `NoRateLimit()` | Turns the rate limit off | |
| `SseRestartSettings(settings)` | Backoff for resubscribing the event stream | 1 s to 60 s, random factor 0.2 |

## Commands covered

- Appliances: list, get
- Status: list, single
- Settings: list, single, set
- Programs: active (get, start, stop), selected (get, select), available (list, get)
- Program options: active and selected (list, get, set)
- Commands: list, execute
- Images: list, fetch bytes
- Events: all appliances or one
