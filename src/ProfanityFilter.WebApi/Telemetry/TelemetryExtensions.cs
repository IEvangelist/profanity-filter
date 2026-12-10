// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

using System.Diagnostics.Metrics;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace ProfanityFilter.WebApi.Telemetry;

internal static class TelemetryExtensions
{
    internal const string SignalRServerActivitySource = "Microsoft.AspNetCore.SignalR.Server";
    internal const string RuntimeMeter = "System.Runtime";

    /// <summary>
    /// Adds OpenTelemetry structured logging, tracing, and metrics. Each signal can be toggled via the
    /// <c>ProfanityFilter:Telemetry</c> configuration section, and data is exported over OTLP when
    /// <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is configured (as Aspire does automatically).
    /// </summary>
    internal static WebApplicationBuilder AddProfanityFilterTelemetry(this WebApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(ProfanityFilterTelemetryOptions.SectionName);

        builder.Services.AddOptions<ProfanityFilterTelemetryOptions>().Bind(section);

        var options = section.Get<ProfanityFilterTelemetryOptions>() ?? new();

        var useOtlpExporter = IsOtlpExporterConfigured(builder.Configuration);

        var openTelemetry = builder.Services.AddOpenTelemetry();

        if (options.Logs)
        {
            openTelemetry.WithLogging(
                logging =>
                {
                    if (useOtlpExporter)
                    {
                        logging.AddOtlpExporter();
                    }
                },
                static logging =>
                {
                    logging.IncludeFormattedMessage = true;
                    logging.IncludeScopes = true;
                    logging.ParseStateValues = true;
                });
        }

        if (options.Traces)
        {
            var ratio = Math.Clamp(options.TraceSamplingRatio, 0.0, 1.0);

            openTelemetry.WithTracing(tracing =>
            {
                tracing.SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(ratio)))
                    .AddSource(ProfanityFilterTelemetry.Name)
                    .AddSource(SignalRServerActivitySource)
                    .AddAspNetCoreInstrumentation(static aspnet => aspnet.RecordException = true)
                    .AddHttpClientInstrumentation(static http => http.RecordException = true);

                if (useOtlpExporter)
                {
                    tracing.AddOtlpExporter();
                }
            });
        }

        if (options.Metrics)
        {
            openTelemetry.WithMetrics(metrics =>
            {
                metrics.AddMeter(ProfanityFilterTelemetry.Name)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation();

                if (options.RuntimeMetrics)
                {
                    metrics.AddMeter(RuntimeMeter);
                }

                if (useOtlpExporter)
                {
                    metrics.AddOtlpExporter();
                }
            });
        }

        return builder;
    }

    internal static bool IsOtlpExporterConfigured(IConfiguration configuration) =>
        string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]) is false;
}

/// <summary>
/// Transport-agnostic request instruments for filter requests served over HTTP and SignalR,
/// recorded on the shared <see cref="ProfanityFilterTelemetry.Meter"/>.
/// </summary>
/// <remarks>
/// Connection level metrics (for example <c>kestrel.active_connections</c>,
/// <c>signalr.server.active_connections</c>, and <c>http.server.request.duration</c>) are emitted
/// by ASP.NET Core itself and aren't duplicated here.
/// </remarks>
internal static class RequestTelemetry
{
    internal const string Http = "http";
    internal const string SignalR = "signalr";

    internal const string Transport = "profanity_filter.transport";
    internal const string Outcome = "profanity_filter.request.outcome";

    internal static readonly Counter<long> Requests =
        ProfanityFilterTelemetry.Meter.CreateCounter<long>(
            name: "profanity_filter.requests",
            unit: "{request}",
            description: "The number of filter requests handled, by transport and outcome.");

    internal static readonly UpDownCounter<long> ActiveRequests =
        ProfanityFilterTelemetry.Meter.CreateUpDownCounter<long>(
            name: "profanity_filter.requests.active",
            unit: "{request}",
            description: "The number of filter requests currently being processed, by transport.");

    internal static readonly Histogram<double> RequestDuration =
        ProfanityFilterTelemetry.Meter.CreateHistogram<double>(
            name: "profanity_filter.request.duration",
            unit: "s",
            description: "The duration of filter requests, from receipt until the response is produced, by transport and outcome.",
            tags: null,
            advice: new InstrumentAdvice<double>
            {
                HistogramBucketBoundaries =
                [
                    0.0005, 0.001, 0.0025, 0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5
                ]
            });

    /// <summary>
    /// Starts measuring a request; dispose the returned scope after calling one of its <c>Complete</c> methods.
    /// </summary>
    internal static RequestScope Start(string transport) => new(transport);

    internal sealed class RequestScope : IDisposable
    {
        private readonly long _startTimestamp = Stopwatch.GetTimestamp();
        private TagList _tags;

        internal RequestScope(string transport)
        {
            _tags = new() { { Transport, transport } };

            ActiveRequests.Add(1, new KeyValuePair<string, object?>(Transport, transport));
        }

        internal void Processed(ReplacementStrategy strategy, FilterTarget target, bool containsProfanity)
        {
            _tags.Add(Outcome, "processed");
            _tags.Add(ProfanityFilterTelemetry.Tags.Strategy, strategy.ToString());
            _tags.Add(ProfanityFilterTelemetry.Tags.Target, target.ToString());
            _tags.Add(ProfanityFilterTelemetry.Tags.ContainsProfanity, containsProfanity);
        }

        internal void Rejected() => _tags.Add(Outcome, "rejected");

        internal void Failed(Exception exception)
        {
            _tags.Add(Outcome, "error");
            _tags.Add("error.type", exception.GetType().FullName);
        }

        public void Dispose()
        {
            var transport = _tags[0];

            ActiveRequests.Add(-1, transport);

            if (_tags.Count is 1)
            {
                // Neither processed, rejected, nor failed: the caller cancelled.
                _tags.Add(Outcome, "cancelled");
            }

            Requests.Add(1, _tags);
            RequestDuration.Record(Stopwatch.GetElapsedTime(_startTimestamp).TotalSeconds, _tags);
        }
    }
}

/// <summary>
/// SignalR live-stream instruments, recorded on the shared <see cref="ProfanityFilterTelemetry.Meter"/>.
/// </summary>
internal static class HubTelemetry
{
    internal static readonly UpDownCounter<long> ActiveStreams =
        ProfanityFilterTelemetry.Meter.CreateUpDownCounter<long>(
            name: "profanity_filter.hub.streams.active",
            unit: "{stream}",
            description: "The number of live SignalR filter streams currently open.");

    internal static readonly Histogram<double> StreamDuration =
        ProfanityFilterTelemetry.Meter.CreateHistogram<double>(
            name: "profanity_filter.hub.stream.duration",
            unit: "s",
            description: "The duration of live SignalR filter streams.",
            tags: null,
            advice: new InstrumentAdvice<double>
            {
                HistogramBucketBoundaries =
                [
                    0.1, 0.5, 1, 2.5, 5, 10, 30, 60, 120, 300, 600, 1_800, 3_600
                ]
            });

    internal static readonly Histogram<int> StreamMessages =
        ProfanityFilterTelemetry.Meter.CreateHistogram<int>(
            name: "profanity_filter.hub.stream.messages",
            unit: "{message}",
            description: "The number of messages filtered per live SignalR stream.",
            tags: null,
            advice: new InstrumentAdvice<int>
            {
                HistogramBucketBoundaries = [0, 1, 5, 10, 25, 50, 100, 250, 500, 1_000, 5_000]
            });
}
