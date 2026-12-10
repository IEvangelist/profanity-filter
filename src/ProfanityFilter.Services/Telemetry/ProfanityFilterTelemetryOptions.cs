// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

namespace ProfanityFilter.Services.Telemetry;

/// <summary>
/// Options that control the telemetry emitted by the profanity filter. Bound from the
/// <c>ProfanityFilter:Telemetry</c> configuration section, for example via environment
/// variables such as <c>ProfanityFilter__Telemetry__Traces=false</c>.
/// </summary>
public sealed class ProfanityFilterTelemetryOptions
{
    /// <summary>
    /// The configuration section these options bind to.
    /// </summary>
    public const string SectionName = "ProfanityFilter:Telemetry";

    /// <summary>
    /// Gets or sets whether structured logs are exported via OpenTelemetry. Defaults to <see langword="true"/>.
    /// </summary>
    public bool Logs { get; set; } = true;

    /// <summary>
    /// Gets or sets whether traces are collected and exported. Defaults to <see langword="true"/>.
    /// </summary>
    public bool Traces { get; set; } = true;

    /// <summary>
    /// Gets or sets whether metrics are collected and exported. Defaults to <see langword="true"/>.
    /// </summary>
    public bool Metrics { get; set; } = true;

    /// <summary>
    /// Gets or sets whether .NET runtime metrics (GC, thread pool, JIT, and so on) are collected.
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool RuntimeMetrics { get; set; } = true;

    /// <summary>
    /// Gets or sets whether a child span is recorded for every word list source evaluated during
    /// a filter operation. This is verbose (one span per source, per request) and defaults to
    /// <see langword="false"/>. Matched sources are always recorded as span events.
    /// </summary>
    public bool DetailedTracing { get; set; }

    /// <summary>
    /// Gets or sets the ratio of traces to sample, from <c>0.0</c> to <c>1.0</c>.
    /// Defaults to <c>1.0</c> (sample everything).
    /// </summary>
    public double TraceSamplingRatio { get; set; } = 1.0;
}
