// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

using System.Diagnostics.Metrics;

namespace ProfanityFilter.Services.Telemetry;

/// <summary>
/// Exposes the OpenTelemetry-compatible <see cref="System.Diagnostics.ActivitySource"/> and
/// <see cref="System.Diagnostics.Metrics.Meter"/> used by the profanity filter.
/// </summary>
/// <remarks>
/// Raw user input and matched words are never recorded as span attributes or metric tags,
/// only shapes such as lengths, counts, strategies, and source names.
/// </remarks>
public static class ProfanityFilterTelemetry
{
    /// <summary>
    /// The name of the <see cref="System.Diagnostics.ActivitySource"/> and
    /// <see cref="System.Diagnostics.Metrics.Meter"/> used by the profanity filter.
    /// </summary>
    public const string Name = "ProfanityFilter";

    private static readonly string? s_version =
        typeof(ProfanityFilterTelemetry).Assembly.GetName().Version?.ToString();

    private static IReadOnlyList<Measurement<long>> s_wordListWords = [];

    /// <summary>
    /// The activity source used to create profanity filter spans.
    /// </summary>
    public static ActivitySource ActivitySource { get; } = new(Name, s_version);

    /// <summary>
    /// The meter used to create profanity filter instruments.
    /// </summary>
    public static Meter Meter { get; } = new(Name, s_version);

    internal static readonly Counter<long> FilterOperations = Meter.CreateCounter<long>(
        name: "profanity_filter.operations",
        unit: "{operation}",
        description: "The number of filter operations performed.");

    internal static readonly Histogram<double> FilterDuration = Meter.CreateHistogram<double>(
        name: "profanity_filter.operation.duration",
        unit: "s",
        description: "The duration of filter operations.",
        tags: null,
        advice: new InstrumentAdvice<double>
        {
            HistogramBucketBoundaries =
            [
                0.0001, 0.00025, 0.0005, 0.001, 0.0025, 0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5
            ]
        });

    internal static readonly Histogram<int> InputLength = Meter.CreateHistogram<int>(
        name: "profanity_filter.input.length",
        unit: "{character}",
        description: "The length of the text submitted for filtering.",
        tags: null,
        advice: new InstrumentAdvice<int>
        {
            HistogramBucketBoundaries = [0, 16, 64, 256, 1_024, 4_096, 16_384, 65_536]
        });

    internal static readonly Counter<long> Matches = Meter.CreateCounter<long>(
        name: "profanity_filter.matches",
        unit: "{match}",
        description: "The number of profane matches detected, by source.");

    internal static readonly Histogram<double> WordListLoadDuration = Meter.CreateHistogram<double>(
        name: "profanity_filter.word_list.load.duration",
        unit: "s",
        description: "The duration of loading the profane word lists.",
        tags: null,
        advice: new InstrumentAdvice<double>
        {
            HistogramBucketBoundaries =
            [
                0.001, 0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10
            ]
        });

    internal static readonly ObservableGauge<long> WordListWords = Meter.CreateObservableGauge(
        name: "profanity_filter.word_list.words",
        observeValues: static () => Volatile.Read(ref s_wordListWords),
        unit: "{word}",
        description: "The number of profane words currently loaded, by source.");

    internal static void RecordWordListSnapshot(IEnumerable<(string Source, int WordCount)> sources)
    {
        Measurement<long>[] measurements =
        [
            .. sources.Select(static source =>
            {
                var (name, kind) = DescribeSource(source.Source, isAdditional: false);

                return new Measurement<long>(
                    source.WordCount,
                    new KeyValuePair<string, object?>(Tags.SourceName, name),
                    new KeyValuePair<string, object?>(Tags.SourceKind, kind));
            })
        ];

        Volatile.Write(ref s_wordListWords, measurements);
    }

    /// <summary>
    /// Well-known attribute and tag names used by profanity filter telemetry.
    /// </summary>
    public static class Tags
    {
        /// <summary>The replacement strategy used.</summary>
        public const string Strategy = "profanity_filter.strategy";

        /// <summary>The filter target used.</summary>
        public const string Target = "profanity_filter.target";

        /// <summary>Whether the input contained profanity.</summary>
        public const string ContainsProfanity = "profanity_filter.contains_profanity";

        /// <summary>The length of the input text.</summary>
        public const string InputLength = "profanity_filter.input.length";

        /// <summary>The length of the filtered output text.</summary>
        public const string OutputLength = "profanity_filter.output.length";

        /// <summary>The number of profane matches.</summary>
        public const string MatchCount = "profanity_filter.match.count";

        /// <summary>The number of word list sources evaluated.</summary>
        public const string SourceCount = "profanity_filter.source.count";

        /// <summary>The number of sources that produced at least one match.</summary>
        public const string MatchedSourceCount = "profanity_filter.source.matched_count";

        /// <summary>The name of a word list source (file name without extension).</summary>
        public const string SourceName = "profanity_filter.source.name";

        /// <summary>The kind of a word list source: <c>builtin</c>, <c>custom</c>, or <c>additional</c>.</summary>
        public const string SourceKind = "profanity_filter.source.kind";

        /// <summary>The number of words in a source.</summary>
        public const string SourceWordCount = "profanity_filter.source.word_count";

        /// <summary>The number of additional sources supplied with the request.</summary>
        public const string AdditionalSourceCount = "profanity_filter.additional_source.count";

        /// <summary>The number of excluded sources supplied with the request.</summary>
        public const string ExcludedSourceCount = "profanity_filter.excluded_source.count";

        /// <summary>The number of excluded words supplied with the request.</summary>
        public const string ExcludedWordCount = "profanity_filter.excluded_word.count";

        /// <summary>The total number of words loaded across all sources.</summary>
        public const string WordCount = "profanity_filter.word_list.word_count";
    }

    /// <summary>
    /// Well-known values for <see cref="Tags.SourceKind"/>.
    /// </summary>
    public static class SourceKinds
    {
        /// <summary>A word list that ships with the filter.</summary>
        public const string BuiltIn = "builtin";

        /// <summary>A word list mounted into the <c>CustomData</c> folder or custom data path.</summary>
        public const string Custom = "custom";

        /// <summary>A word list supplied in-process via <c>FilterParameters.AdditionalFilterSources</c>.</summary>
        public const string Additional = "additional";
    }

    internal static (string Name, string Kind) DescribeSource(string source, bool isAdditional)
    {
        if (isAdditional)
        {
            // Additional sources are caller supplied; avoid unbounded tag cardinality.
            return (SourceKinds.Additional, SourceKinds.Additional);
        }

        var name = Path.GetFileNameWithoutExtension(source);
        var directory = Path.GetFileName(Path.GetDirectoryName(source));

        var kind = string.Equals(directory, "Data", StringComparison.OrdinalIgnoreCase)
            ? SourceKinds.BuiltIn
            : SourceKinds.Custom;

        return (string.IsNullOrWhiteSpace(name) ? source : name, kind);
    }
}
