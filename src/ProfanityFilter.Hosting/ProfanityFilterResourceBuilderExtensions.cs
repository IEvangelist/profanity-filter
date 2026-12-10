// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace Aspire.Hosting;
#pragma warning restore IDE0130 // Namespace does not match folder structure

/// <summary>
/// Provides extension methods for building profanity filter resources.
/// </summary>
public static class ProfanityFilterResourceBuilderExtensions
{
    /// <summary>
    /// Adds a profanity filter resource to the distributed application builder.
    /// </summary>
    /// <ats-summary>Adds a Profanity Filter container resource to the distributed application.</ats-summary>
    /// <remarks>
    /// This version of the package defaults to the
    /// <inheritdoc cref="ProfanityFilterContainerImageDetails.Registry"/>/<inheritdoc cref="ProfanityFilterContainerImageDetails.Image"/>:<inheritdoc cref="ProfanityFilterContainerImageDetails.Tag"/> container image.
    /// </remarks>
    /// <param name="builder">The distributed application builder.</param>
    /// <param name="name">The name of the resource.</param>
    /// <param name="devCertPassword">The optional password resource builder.</param>
    /// <returns>An <see cref="IResourceBuilder{ProfanityFilterResource}"/> for the profanity filter resource.</returns>
    /// <example>
    /// Add a profanity filter container to the application model and reference it in a .NET project. Additionally, in this
    /// example a bind mount is added to the container to allow data to be persisted across container restarts.
    /// <code lang="csharp">
    /// var builder = DistributedApplication.CreateBuilder(args);
    ///
    /// var profanityFilter = builder.AddProfanityFilter("profanity-filter");
    ///
    /// var api = builder.AddProject&lt;Projects.Api&gt;("api")
    ///    .WithReference(profanityFilter);
    ///
    /// builder.Build().Run();
    /// </code>
    /// </example>
    [AspireExport]
    public static IResourceBuilder<ProfanityFilterResource> AddProfanityFilter(
        this IDistributedApplicationBuilder builder,
        [ResourceName] string name,
        IResourceBuilder<ParameterResource>? devCertPassword = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var resource = new ProfanityFilterResource(name);

        var profanityFilter = builder.AddResource(resource)
            .WithImage(ProfanityFilterContainerImageDetails.Image)
            .WithImageRegistry(ProfanityFilterContainerImageDetails.Registry)
            .WithImageTag(ProfanityFilterContainerImageDetails.Tag)
            .WithContainerName(name)
            .WithBindMount(Path.Combine(builder.GetAspireTempPath(), "Data"), @"/var/tmp")
            .WithLifetime(ContainerLifetime.Persistent)
            .WithOtlpExporter()
            .RunWithHttpsDevCert(devCertPassword);

        return profanityFilter;
    }

    /// <summary>
    /// Configures which OpenTelemetry signals the profanity filter container emits. All signals are enabled by default,
    /// and are exported over OTLP to the Aspire dashboard.
    /// </summary>
    /// <ats-summary>Toggles the OpenTelemetry structured logs, traces, metrics, and runtime metrics emitted by the Profanity Filter container.</ats-summary>
    /// <param name="builder">The resource builder.</param>
    /// <param name="logs">Whether structured logs are exported. Defaults to <see langword="true"/>.</param>
    /// <param name="traces">Whether traces are collected. Defaults to <see langword="true"/>.</param>
    /// <param name="metrics">Whether metrics are collected. Defaults to <see langword="true"/>.</param>
    /// <param name="runtimeMetrics">Whether .NET runtime metrics are collected (requires <paramref name="metrics"/>). Defaults to <see langword="true"/>.</param>
    /// <returns>The <see cref="IResourceBuilder{T}"/>.</returns>
    /// <example>
    /// Keep traces and metrics, but disable structured logs and runtime metrics.
    /// <code lang="csharp">
    /// var profanityFilter = builder.AddProfanityFilter("profanity-filter")
    ///    .WithTelemetry(logs: false, runtimeMetrics: false);
    /// </code>
    /// </example>
    [AspireExport]
    public static IResourceBuilder<ProfanityFilterResource> WithTelemetry(
        this IResourceBuilder<ProfanityFilterResource> builder,
        bool logs = true,
        bool traces = true,
        bool metrics = true,
        bool runtimeMetrics = true)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            .WithEnvironment(TelemetryEnvironmentVariables.Logs, ToConfigValue(logs))
            .WithEnvironment(TelemetryEnvironmentVariables.Traces, ToConfigValue(traces))
            .WithEnvironment(TelemetryEnvironmentVariables.Metrics, ToConfigValue(metrics))
            .WithEnvironment(TelemetryEnvironmentVariables.RuntimeMetrics, ToConfigValue(runtimeMetrics));
    }

    /// <summary>
    /// Enables (or disables) detailed tracing, which records an additional child span for every word list source
    /// that matched during a filter operation. Matched words and input text are never recorded.
    /// </summary>
    /// <ats-summary>Enables a child span per matching word list source in Profanity Filter traces.</ats-summary>
    /// <param name="builder">The resource builder.</param>
    /// <param name="enabled">Whether detailed tracing is enabled. Defaults to <see langword="true"/>.</param>
    /// <returns>The <see cref="IResourceBuilder{T}"/>.</returns>
    [AspireExport]
    public static IResourceBuilder<ProfanityFilterResource> WithDetailedTracing(
        this IResourceBuilder<ProfanityFilterResource> builder,
        bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.WithEnvironment(TelemetryEnvironmentVariables.DetailedTracing, ToConfigValue(enabled));
    }

    /// <summary>
    /// Sets the ratio of traces that are sampled by the profanity filter container, between <c>0.0</c> and <c>1.0</c>.
    /// Requests that are already part of a sampled parent trace are always sampled.
    /// </summary>
    /// <ats-summary>Sets the trace sampling ratio (0.0 to 1.0) for the Profanity Filter container.</ats-summary>
    /// <param name="builder">The resource builder.</param>
    /// <param name="ratio">The sampling ratio, between <c>0.0</c> and <c>1.0</c>.</param>
    /// <returns>The <see cref="IResourceBuilder{T}"/>.</returns>
    [AspireExport]
    public static IResourceBuilder<ProfanityFilterResource> WithTraceSamplingRatio(
        this IResourceBuilder<ProfanityFilterResource> builder,
        double ratio)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentOutOfRangeException.ThrowIfLessThan(ratio, 0.0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ratio, 1.0);

        return builder.WithEnvironment(
            TelemetryEnvironmentVariables.TraceSamplingRatio,
            ratio.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Sets the minimum log level for the profanity filter's own log categories (for example
    /// <c>Trace</c>, <c>Debug</c>, <c>Information</c>, <c>Warning</c>, <c>Error</c>, <c>Critical</c>, or <c>None</c>).
    /// Use <c>Debug</c> to log each filter operation, or <c>Trace</c> to also log each matching word list source.
    /// </summary>
    /// <ats-summary>Sets the minimum log level (Trace, Debug, Information, Warning, Error, Critical, None) for Profanity Filter logs.</ats-summary>
    /// <param name="builder">The resource builder.</param>
    /// <param name="logLevel">The minimum log level name.</param>
    /// <returns>The <see cref="IResourceBuilder{T}"/>.</returns>
    [AspireExport]
    public static IResourceBuilder<ProfanityFilterResource> WithLogLevel(
        this IResourceBuilder<ProfanityFilterResource> builder,
        string logLevel)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(logLevel);

        if (Enum.TryParse<LogLevel>(logLevel, ignoreCase: true, out var level) is false)
        {
            throw new ArgumentException(
                $"'{logLevel}' is not a valid log level. Expected one of: {string.Join(", ", Enum.GetNames<LogLevel>())}.",
                nameof(logLevel));
        }

        return builder.WithEnvironment(TelemetryEnvironmentVariables.LogLevel, level.ToString());
    }

    private static string ToConfigValue(bool value) => value ? "true" : "false";

    /// <summary>
    /// Adds a bind mount for the <c>/app/CustomData</c> folder in the <see cref="ProfanityFilterResource"/>.
    /// Added data files should be newline delimited and have a <i>*.txt</i> file extension.
    /// </summary>
    /// <ats-summary>Bind-mounts a folder of custom newline-delimited *.txt word lists into the Profanity Filter container.</ats-summary>
    /// <param name="builder">The resource builder.</param>
    /// <param name="source">The source directory on the host to mount into the container.</param>
    /// <returns>The <see cref="IResourceBuilder{T}"/>.</returns>
    /// <example>
    /// Add a profanity filter container to the application model and reference it in a .NET project. Additionally, in this
    /// example a bind mount is added to the container to allow data to be persisted across container restarts.
    /// <code lang="csharp">
    /// var builder = DistributedApplication.CreateBuilder(args);
    ///
    /// var profanityFilter = builder.AddProfanityFilter("profanity-filter")
    ///    .WithDataBindMount("./CustomData");
    ///
    /// var api = builder.AddProject&lt;Projects.Api&gt;("api")
    ///    .WithReference(profanityFilter);
    ///
    /// builder.Build().Run();
    /// </code>
    /// </example>
    [AspireExport]
    public static IResourceBuilder<ProfanityFilterResource> WithCustomDataBindMount(
        this IResourceBuilder<ProfanityFilterResource> builder,
        string source)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(source);

        return builder.WithBindMount(source, "/app/CustomData", true);
    }
}
