// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

#pragma warning disable IDE0130 // Namespace does not match folder structure
namespace Aspire.Hosting;
#pragma warning restore IDE0130 // Namespace does not match folder structure

/// <summary>
/// The environment variables that control the profanity filter container's telemetry. These bind to the
/// <c>ProfanityFilter:Telemetry</c> configuration section of the API.
/// </summary>
internal static class TelemetryEnvironmentVariables
{
    private const string Prefix = "ProfanityFilter__Telemetry__";

    internal const string Logs = Prefix + "Logs";
    internal const string Traces = Prefix + "Traces";
    internal const string Metrics = Prefix + "Metrics";
    internal const string RuntimeMetrics = Prefix + "RuntimeMetrics";
    internal const string DetailedTracing = Prefix + "DetailedTracing";
    internal const string TraceSamplingRatio = Prefix + "TraceSamplingRatio";

    internal const string LogLevel = "Logging__LogLevel__ProfanityFilter";
}
