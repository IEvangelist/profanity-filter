// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace ProfanityFilter.WebApi.Telemetry;

/// <summary>
/// Describes the telemetry configuration currently in effect for the API.
/// </summary>
/// <param name="Logs">Whether structured logs are exported via OpenTelemetry.</param>
/// <param name="Traces">Whether traces are collected.</param>
/// <param name="Metrics">Whether metrics are collected.</param>
/// <param name="RuntimeMetrics">Whether .NET runtime metrics are collected.</param>
/// <param name="DetailedTracing">Whether a span is recorded per word list source.</param>
/// <param name="TraceSamplingRatio">The ratio of traces sampled.</param>
/// <param name="OtlpExporterConfigured">Whether an OTLP endpoint is configured for export.</param>
/// <param name="ActivitySources">The activity sources the API emits spans from.</param>
/// <param name="Meters">The meters the API emits metrics from.</param>
public sealed record class TelemetryResponse(
    bool Logs,
    bool Traces,
    bool Metrics,
    bool RuntimeMetrics,
    bool DetailedTracing,
    double TraceSamplingRatio,
    bool OtlpExporterConfigured,
    string[] ActivitySources,
    string[] Meters);

[JsonSourceGenerationOptions(
    defaults: JsonSerializerDefaults.Web,
    WriteIndented = true)]
[JsonSerializable(typeof(TelemetryResponse))]
internal sealed partial class TelemetryJsonSerializationContext : JsonSerializerContext;
