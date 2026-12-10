# Potty Mouth — Profanity Filter WebApi container

[![Container image](https://img.shields.io/badge/ghcr.io-IEvangelist%2Fprofanity--filter.webapi-blue?logo=docker&logoColor=white)](https://github.com/IEvangelist/profanity-filter/pkgs/container/profanity-filter.webapi)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/IEvangelist/profanity-filter/blob/main/LICENSE)
[![Docs](https://img.shields.io/badge/docs-ievangelist.github.io%2Fprofanity--filter-brightgreen)](https://ievangelist.github.io/profanity-filter/)

A minimal Web API + SignalR hub that wraps the [Profanity Filter](https://github.com/IEvangelist/profanity-filter) engine — the same engine that powers the GitHub Action. Stream text in over HTTP or a SignalR hub, get the filtered result out, and pick from **14 replacement strategies** while you do it.

## Live demo

A short, silent recording of the playground filtering live over SignalR — the input pane on the left, the filtered output on the right, with the replacement strategy dropdown switching between Asterisk, Emoji, Redacted Rectangle, Middle Swear Emoji, Bleep, and First Letter + Asterisk.

<!-- GitHub renders <video> tags inline. GHCR and most markdown viewers do too. -->
<video src="https://ievangelist.github.io/profanity-filter/demo.webm"
       poster="https://ievangelist.github.io/profanity-filter/demo-poster.png"
       width="960"
       controls
       muted
       loop
       playsinline>
  Your browser does not support embedded video.
  <a href="https://ievangelist.github.io/profanity-filter/demo.webm">Download the demo</a>.
</video>

> [!TIP]
> If the embed above doesn't render in your container registry, watch it directly on the docs site: <https://ievangelist.github.io/profanity-filter/#see-it-in-action> — or grab the raw `.webm` here: <https://ievangelist.github.io/profanity-filter/demo.webm>.

A captions track (WebVTT) describing every step is also published alongside the video: <https://ievangelist.github.io/profanity-filter/demo.vtt>.

## Quick start

```bash
# Pull the latest WebApi container
docker pull ghcr.io/ievangelist/profanity-filter.webapi:latest

# Run it on http://localhost:8080
docker run --rm -p 8080:8080 ghcr.io/ievangelist/profanity-filter.webapi:latest
```

Then `POST` some text and pick a strategy:

```bash
curl -X POST http://localhost:8080/filter \
  -H "Content-Type: application/json" \
  -d '{"text":"This shit is broken, what the hell are we doing here?","strategy":"emoji"}'
```

## Replacement strategies

All 14 are implemented in [`MatchEvaluators.cs`](https://github.com/IEvangelist/profanity-filter/blob/main/src/ProfanityFilter.Services/Internals/MatchEvaluators.cs):

| Strategy                       | Example                |
| ------------------------------ | ---------------------- |
| `asterisk`                     | `****`                 |
| `random-asterisk`              | `* — ****`             |
| `middle-asterisk`              | `f**k`                 |
| `first-letter-then-asterisk`   | `f***`                 |
| `vowel-asterisk`               | `sh*t`                 |
| `emoji`                        | 💩                     |
| `anger-emoji`                  | 😡                     |
| `middle-swear-emoji`           | `f🤬k`                 |
| `bleep`                        | `bleep`                |
| `redacted-rectangle`           | `████`                 |
| `strike-through`               | <del>shit</del>        |
| `underscores`                  | `____`                 |
| `grawlix`                      | `#%$!`                 |
| `bold-grawlix`                 | **`#%$!`**             |

## Telemetry

The API emits OpenTelemetry structured logs, traces, and metrics, exported over OTLP whenever `OTEL_EXPORTER_OTLP_ENDPOINT` is set (Aspire sets it automatically). The `ProfanityFilter` activity source and meter cover processed requests (count, in-flight, and duration, by REST or SignalR transport), filter operations, matches by word list source, word list loading, and SignalR live streams. ASP.NET Core adds connection metrics such as `kestrel.active_connections` and `signalr.server.active_connections`. Raw input text and matched words are never recorded.

Control it with environment variables:

| Variable                                      | Default | Description                                                  |
| --------------------------------------------- | ------- | ------------------------------------------------------------ |
| `ProfanityFilter__Telemetry__Logs`            | `true`  | Export structured logs.                                      |
| `ProfanityFilter__Telemetry__Traces`          | `true`  | Collect traces.                                              |
| `ProfanityFilter__Telemetry__Metrics`         | `true`  | Collect metrics.                                             |
| `ProfanityFilter__Telemetry__RuntimeMetrics`  | `true`  | Collect .NET runtime metrics.                                |
| `ProfanityFilter__Telemetry__DetailedTracing` | `false` | Add a child span per word list source.                       |
| `ProfanityFilter__Telemetry__TraceSamplingRatio` | `1.0` | Ratio (`0.0`–`1.0`) of root traces sampled.                  |
| `Logging__LogLevel__ProfanityFilter`          | —       | Minimum log level, `Debug` logs every filter operation.      |

`GET /profanity/telemetry` returns the configuration currently in effect.

### Traces

| Span                                | When                                   | Key attributes                                                                                     |
| ----------------------------------- | -------------------------------------- | -------------------------------------------------------------------------------------------------- |
| `profanity_filter.filter`           | Every filter call (REST and SignalR)   | `profanity_filter.strategy`, `.target`, `.input.length`, `.output.length`, `.match.count`, `.contains_profanity`, `.source.count`, `.source.matched_count`, `.additional_source.count`, `.excluded_source.count`, `.excluded_word.count` |
| `profanity_filter.source`           | Per word list, with `DetailedTracing`  | `profanity_filter.source.name`, `.source.kind`, `.source.word_count`, `.match.count`               |
| `profanity_filter.word_list.load`   | First load of the word lists           | `profanity_filter.source.count`, `.word_list.word_count`                                           |

Spans nest under the ASP.NET Core request span (and the SignalR hub invocation span), so a single trace shows the full request.

### Metrics

All `ProfanityFilter` meter instruments. Durations are in seconds, so the dashboard can show averages and percentiles (P50, P90, P99).

| Instrument                                 | Type          | Unit          | Tags                                                       | Description                                                        |
| ------------------------------------------ | ------------- | ------------- | ---------------------------------------------------------- | ------------------------------------------------------------------ |
| `profanity_filter.requests`                | Counter       | `{request}`   | transport, outcome, strategy, target, contains_profanity   | Requests handled; outcome is `processed`, `rejected`, `error`, or `cancelled`. |
| `profanity_filter.requests.active`         | UpDownCounter | `{request}`   | transport                                                  | Requests currently in flight.                                      |
| `profanity_filter.request.duration`        | Histogram     | `s`           | transport, outcome, strategy, target, contains_profanity   | Receipt to response, the request/response time.                    |
| `profanity_filter.operations`              | Counter       | `{operation}` | strategy, target, contains_profanity                       | Filter operations performed.                                       |
| `profanity_filter.operation.duration`      | Histogram     | `s`           | strategy, target, contains_profanity                       | Time spent filtering only.                                         |
| `profanity_filter.input.length`            | Histogram     | `{character}` | strategy, target, contains_profanity                       | Size of submitted text.                                            |
| `profanity_filter.matches`                 | Counter       | `{match}`     | strategy, source.name, source.kind                         | Profane matches, by word list.                                     |
| `profanity_filter.word_list.words`         | Gauge         | `{word}`      | source.name, source.kind                                   | Words loaded per word list.                                        |
| `profanity_filter.word_list.load.duration` | Histogram     | `s`           |                                                            | Time to load the word lists.                                       |
| `profanity_filter.hub.streams.active`      | UpDownCounter | `{stream}`    |                                                            | Open SignalR live streams.                                         |
| `profanity_filter.hub.stream.duration`     | Histogram     | `s`           |                                                            | How long live streams stay open.                                   |
| `profanity_filter.hub.stream.messages`     | Histogram     | `{message}`   |                                                            | Messages filtered per live stream.                                 |

`transport` is `http` or `signalr`. Failed requests also carry `error.type`. Tag names are prefixed with `profanity_filter.` (for example `profanity_filter.transport`).

ASP.NET Core and .NET emit the rest, including:

- Connections: `kestrel.active_connections`, `kestrel.connection.duration`, `signalr.server.active_connections`, `signalr.server.connection.duration`.
- HTTP: `http.server.request.duration`, `http.server.active_requests`, `http.client.request.duration`.
- Runtime (when `RuntimeMetrics` is on): GC, heap, thread pool, CPU, and exception metrics from `System.Runtime`.

### Logs

Logs are exported as structured OTLP log records with scopes and parsed state values, so properties such as `Strategy`, `MatchCount`, `ConnectionId`, and `HubMethod` are filterable in the dashboard. Filter operations log at `Debug`; set `Logging__LogLevel__ProfanityFilter=Debug` (or `WithLogLevel("Debug")`) to see them.

## Learn more

* 🏠 Docs site — <https://ievangelist.github.io/profanity-filter/>
* 🧑‍🚀 Aspire AppHost — [`playground/apphost.cs`](https://github.com/IEvangelist/profanity-filter/blob/main/playground/apphost.cs)
* 🔌 SignalR hub — [`ProfanityHub.cs`](https://github.com/IEvangelist/profanity-filter/blob/main/src/ProfanityFilter.WebApi/Hubs/ProfanityHub.cs)
* 🌐 Vite client — [`api.ts`](https://github.com/IEvangelist/profanity-filter/blob/main/src/ProfanityFilter.Web/src/api.ts)
* 📦 All container tags — <https://github.com/IEvangelist/profanity-filter/pkgs/container/profanity-filter.webapi>

## License

MIT — see [`LICENSE`](https://github.com/IEvangelist/profanity-filter/blob/main/LICENSE).
