# Profanity Filter: Hosting

This .NET library adds the Potty Mouth profanity-filter API to an Aspire AppHost as a first-class `ContainerResource`. The default container image is `ghcr.io/ievangelist/profanity-filter-api:13.4.0`.

The integration is built for Aspire 17 and uses analyzer-validated `[AspireExport]` metadata, so the same package works from C# AppHosts and generated TypeScript and Go AppHost SDKs.

## Get started

To install the [ProfanityFilter.Hosting](https://www.nuget.org/packages/ProfanityFilter.Hosting) NuGet package:

```bash
aspire add ProfanityFilter.Hosting
```

## C# AppHost

Aspire 17 C# AppHosts reference the `Aspire.Hosting.AppHost` and `Aspire.Hosting.Dotnet` packages (the `Aspire.AppHost.Sdk` is obsolete) and add .NET projects by path with `AddDotnetProject`:

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var filter = builder.AddProfanityFilter("profanity-filter")
    .WithCustomDataBindMount("./CustomData");

builder.AddDotnetProject("api", "../src/MyApi/MyApi.csproj")
    .WithReference(filter)
    .WaitFor(filter);

builder.Build().Run();
```

## TypeScript AppHost

Use `apphost.mts` with the Aspire 17 generated SDK under `.aspire/modules`:

```ts
import { createBuilder } from "./.aspire/modules/aspire.mjs";

const builder = await createBuilder();

const filter = await builder
    .addProfanityFilter("profanity-filter")
    .withCustomDataBindMount("./CustomData");

await builder.addDotnetProject("api", "../src/MyApi/MyApi.csproj")
    .withReference(filter)
    .waitFor(filter);

const app = await builder.build();
await app.run();
```

## Go AppHost

Use `apphost.go` with `"language": "go"` in `aspire.config.json`. Aspire generates the Go SDK under `.aspire/modules`, and you import it as `apphost/modules/aspire`:

```go
package main

import (
	"log"

	"apphost/modules/aspire"
)

func main() {
	builder, err := aspire.CreateBuilder()
	if err != nil {
		log.Fatal(aspire.FormatError(err))
	}

	filter := builder.AddProfanityFilter("profanity-filter").
		WithCustomDataBindMount("./CustomData")

	builder.AddDotnetProject("api", "../src/MyApi/MyApi.csproj").
		WithReference(filter).
		WaitFor(filter)

	app, err := builder.Build()
	if err != nil {
		log.Fatal(aspire.FormatError(err))
	}
	if err := app.Run(); err != nil {
		log.Fatal(aspire.FormatError(err))
	}
}
```

`AddDotnetProject` comes from `Aspire.Hosting.Dotnet` (`aspire add Aspire.Hosting.Dotnet`). Do not edit files under `.aspire/modules`; Aspire regenerates them when packages are added or restored (`aspire restore`). Optional parameters become typed option values, such as `aspire.TelemetryRuntimeMetrics(false)` and `aspire.DetailedTracingEnabled(false)`.

## Exported API

| C# API | TypeScript API | Go API | Description |
| --- | --- | --- | --- |
| `AddProfanityFilter(name)` | `builder.addProfanityFilter(name)` | `builder.AddProfanityFilter(name)` | Adds the profanity-filter API container to the application model. |
| `WithCustomDataBindMount(source)` | `.withCustomDataBindMount(source)` | `.WithCustomDataBindMount(source)` | Bind-mounts newline-delimited `*.txt` word lists into `/app/CustomData`. |
| `ProfanityFilterResource.HttpsEndpoint` | `httpsEndpoint()` | `HttpsEndpoint()` | Exposes the HTTPS endpoint used by the generated connection string. |
| `WithTelemetry(logs, traces, metrics, runtimeMetrics)` | `.withTelemetry({ logs, traces, metrics, runtimeMetrics })` | `.WithTelemetry(aspire.TelemetryLogs(b), aspire.TelemetryTraces(b), aspire.TelemetryMetrics(b), aspire.TelemetryRuntimeMetrics(b))` | Toggles which OpenTelemetry signals the container emits (all default to `true`). |
| `WithDetailedTracing(enabled)` | `.withDetailedTracing({ enabled })` | `.WithDetailedTracing(aspire.DetailedTracingEnabled(b))` | Adds a child span per matching word list source to each filter trace. |
| `WithTraceSamplingRatio(ratio)` | `.withTraceSamplingRatio(ratio)` | `.WithTraceSamplingRatio(ratio)` | Samples a ratio (`0.0`–`1.0`) of root traces. |
| `WithLogLevel(logLevel)` | `.withLogLevel(logLevel)` | `.WithLogLevel(logLevel)` | Sets the minimum level (`Trace`, `Debug`, `Information`, …) for the filter's own logs. |

## Telemetry

The container exports OpenTelemetry structured logs, traces, and metrics. `AddProfanityFilter` calls `WithOtlpExporter()`, so everything appears in the Aspire dashboard under the resource with no extra setup:

- **Traces**: ASP.NET Core requests, outgoing `HttpClient` calls, SignalR hub invocations, and `profanity_filter.filter` spans with strategy, target, input/output length, match count, and a `profanity_filter.source.matched` event per matching word list. `profanity_filter.word_list.load` spans cover word list loading.
- **Metrics** (meter `ProfanityFilter`):
  - Requests, for REST and SignalR alike: `profanity_filter.requests` (by transport and `processed`/`rejected`/`error`/`cancelled` outcome), `profanity_filter.requests.active` (in flight), and `profanity_filter.request.duration` (average and percentile response times).
  - Filtering: `profanity_filter.operations`, `profanity_filter.operation.duration`, `profanity_filter.input.length`, and `profanity_filter.matches` (by strategy, source name, and `builtin`/`custom`/`additional` source kind).
  - Word lists: `profanity_filter.word_list.words` and `profanity_filter.word_list.load.duration`.
  - Live streams: `profanity_filter.hub.streams.active`, `profanity_filter.hub.stream.messages`, and `profanity_filter.hub.stream.duration`.
  - Built-in ASP.NET Core metrics cover connections and raw HTTP timing, for example `kestrel.active_connections`, `signalr.server.active_connections`, and `http.server.request.duration`. `HttpClient` and .NET runtime metrics are included too.
- **Logs**: structured, with scopes and formatted messages. Use `WithLogLevel("Debug")` to log every filter operation, or `"Trace"` to also log each matching source.

Raw input text and matched words are never recorded in telemetry.

```csharp
var filter = builder.AddProfanityFilter("profanity-filter")
    .WithTelemetry(runtimeMetrics: false)
    .WithDetailedTracing()
    .WithTraceSamplingRatio(0.25)
    .WithLogLevel("Debug");
```

```ts
const filter = await builder.addProfanityFilter("profanity-filter")
    .withTelemetry({ runtimeMetrics: false })
    .withDetailedTracing()
    .withTraceSamplingRatio(0.25)
    .withLogLevel("Debug");
```

```go
filter := builder.AddProfanityFilter("profanity-filter").
	WithTelemetry(aspire.TelemetryRuntimeMetrics(false)).
	WithDetailedTracing().
	WithTraceSamplingRatio(0.25).
	WithLogLevel("Debug")
```

The running API reports its effective configuration at `GET /profanity/telemetry`.

This library pairs with [ProfanityFilter.Client](https://www.nuget.org/packages/ProfanityFilter.Client), which registers typed REST and SignalR clients that consume the resource connection string.
