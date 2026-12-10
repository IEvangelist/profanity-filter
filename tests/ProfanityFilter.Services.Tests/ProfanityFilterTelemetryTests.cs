// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using ProfanityFilter.Services.Telemetry;

namespace ProfanityFilter.Services.Tests;

[TestClass]
[DoNotParallelize]
public sealed class ProfanityFilterTelemetryTests
{
    private const string Input = "This is a sentence with the word crap and shit.";

    private const string TestSourceName = $"{nameof(ProfanityFilterTelemetryTests)}.Parent";

    private static readonly ActivitySource s_testSource = new(TestSourceName);

    [TestMethod]
    public async Task FilterProfanityAsyncEmitsSpanWithoutRawText()
    {
        var activities = new ConcurrentBag<Activity>();
        using var listener = CreateActivityListener(activities);

        using (var parent = s_testSource.StartActivity("test-parent"))
        {
            Assert.IsNotNull(parent);

            await CreateService().FilterProfanityAsync(
                Input, new(ReplacementStrategy.Asterisk, FilterTarget.Body), CancellationToken.None);

            var span = activities.Single(
                a => a.ParentSpanId == parent.SpanId && a.OperationName == "profanity_filter.filter");

            Assert.AreEqual(ActivityKind.Internal, span.Kind);
            Assert.AreEqual(nameof(ReplacementStrategy.Asterisk), span.GetTagItem(ProfanityFilterTelemetry.Tags.Strategy));
            Assert.AreEqual(nameof(FilterTarget.Body), span.GetTagItem(ProfanityFilterTelemetry.Tags.Target));
            Assert.AreEqual(Input.Length, span.GetTagItem(ProfanityFilterTelemetry.Tags.InputLength));
            Assert.AreEqual(true, span.GetTagItem(ProfanityFilterTelemetry.Tags.ContainsProfanity));
            Assert.IsGreaterThanOrEqualTo(2, (int)span.GetTagItem(ProfanityFilterTelemetry.Tags.MatchCount)!);
            Assert.IsTrue(span.Events.Any(e => e.Name == "profanity_filter.source.matched"));

            var recorded = span.TagObjects.Select(t => t.Value?.ToString())
                .Concat(span.Events.SelectMany(e => e.Tags.Select(t => t.Value?.ToString())));

            foreach (var value in recorded)
            {
                Assert.IsFalse(value is not null && (value.Contains("crap", StringComparison.OrdinalIgnoreCase)
                    || value.Contains("shit", StringComparison.OrdinalIgnoreCase)
                    || value == Input), $"Raw text leaked into telemetry: '{value}'.");
            }

            Assert.IsFalse(activities.Any(a => a.OperationName == "profanity_filter.source" && a.ParentId == span.Id),
                "Per-source spans should only be emitted when detailed tracing is enabled.");
        }
    }

    [TestMethod]
    public async Task FilterProfanityAsyncEmitsPerSourceSpansWhenDetailedTracingEnabled()
    {
        var activities = new ConcurrentBag<Activity>();
        using var listener = CreateActivityListener(activities);

        using var parent = s_testSource.StartActivity("test-parent");
        Assert.IsNotNull(parent);

        await CreateService(new() { DetailedTracing = true }).FilterProfanityAsync(
            Input, new(ReplacementStrategy.Asterisk, FilterTarget.Body), CancellationToken.None);

        var span = activities.Single(
            a => a.ParentSpanId == parent.SpanId && a.OperationName == "profanity_filter.filter");

        var sourceSpans = activities.Where(a => a.ParentSpanId == span.SpanId && a.OperationName == "profanity_filter.source").ToArray();

        Assert.IsNotEmpty(sourceSpans);
        Assert.IsTrue(sourceSpans.All(s => s.GetTagItem(ProfanityFilterTelemetry.Tags.SourceName) is string { Length: > 0 }));
    }

    [TestMethod]
    public async Task FilterProfanityAsyncRecordsOperationAndMatchMetrics()
    {
        var measurements = new ConcurrentBag<(string Instrument, long Value, Dictionary<string, object?> Tags)>();

        using var meterListener = new MeterListener
        {
            InstrumentPublished = static (instrument, listener) =>
            {
                if (instrument.Meter.Name == ProfanityFilterTelemetry.Name)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            }
        };

        meterListener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            var tagMap = new Dictionary<string, object?>();
            foreach (var tag in tags)
            {
                tagMap[tag.Key] = tag.Value;
            }

            measurements.Add((instrument.Name, value, tagMap));
        });

        meterListener.Start();

        await CreateService().FilterProfanityAsync(
            Input, new(ReplacementStrategy.Grawlix, FilterTarget.Body), CancellationToken.None);

        Assert.IsTrue(measurements.Any(m =>
            m.Instrument == "profanity_filter.operations"
            && Equals(m.Tags.GetValueOrDefault(ProfanityFilterTelemetry.Tags.Strategy), nameof(ReplacementStrategy.Grawlix))
            && Equals(m.Tags.GetValueOrDefault(ProfanityFilterTelemetry.Tags.ContainsProfanity), true)));

        var matches = measurements.Where(m =>
            m.Instrument == "profanity_filter.matches"
            && Equals(m.Tags.GetValueOrDefault(ProfanityFilterTelemetry.Tags.Strategy), nameof(ReplacementStrategy.Grawlix)))
            .ToArray();

        Assert.IsNotEmpty(matches);
        Assert.IsTrue(matches.All(m =>
            Equals(m.Tags.GetValueOrDefault(ProfanityFilterTelemetry.Tags.SourceKind), ProfanityFilterTelemetry.SourceKinds.BuiltIn)
            || Equals(m.Tags.GetValueOrDefault(ProfanityFilterTelemetry.Tags.SourceKind), ProfanityFilterTelemetry.SourceKinds.Custom)));
    }

    private static DefaultProfaneContentFilterService CreateService(ProfanityFilterTelemetryOptions? options = null) => new(
        cache: new MemoryCache(Options.Create<MemoryCacheOptions>(new())),
        logger: NullLogger<DefaultProfaneContentFilterService>.Instance,
        telemetryOptions: options is null ? null : new StaticOptionsMonitor(options));

    private static ActivityListener CreateActivityListener(ConcurrentBag<Activity> activities)
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = static source =>
                source.Name == ProfanityFilterTelemetry.Name || source.Name == TestSourceName,
            Sample = static (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activities.Add
        };

        ActivitySource.AddActivityListener(listener);

        return listener;
    }

    private sealed class StaticOptionsMonitor(ProfanityFilterTelemetryOptions value) : IOptionsMonitor<ProfanityFilterTelemetryOptions>
    {
        public ProfanityFilterTelemetryOptions CurrentValue => value;

        public ProfanityFilterTelemetryOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<ProfanityFilterTelemetryOptions, string?> listener) => null;
    }
}
