// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

namespace ProfanityFilter.Services;

internal sealed partial class DefaultProfaneContentFilterService(
    IMemoryCache cache,
    ILogger<DefaultProfaneContentFilterService> logger,
    IOptionsMonitor<ProfanityFilterTelemetryOptions>? telemetryOptions = null) : IProfaneContentFilterService
{
    private const string ProfaneListKey = nameof(ProfaneListKey);

    /// <inheritdoc />
    public async Task<Dictionary<string, ProfaneSourceFilter>> ReadAllProfaneWordsAsync(
        CancellationToken cancellationToken)
    {
        return await cache.GetOrCreateAsync(ProfaneListKey, async entry =>
        {
            using var activity = ProfanityFilterTelemetry.ActivitySource.StartActivity(
                "profanity_filter.word_list.load", ActivityKind.Internal);

            var startTimestamp = Stopwatch.GetTimestamp();

            var fileNames = ProfaneContentReader.GetFileNames();

            logger.SourceWordListingLead();

            foreach (var (index, fileName) in fileNames.Select((f, i) => (i, f)))
            {
                logger.LogFileIndexAndName(index + 1, fileName);
            }

            ConcurrentDictionary<string, List<string>> allWords = new(
                fileNames.Select(
                    static fileName => new KeyValuePair<string, List<string>>(fileName, [])));

            await Parallel.ForEachAsync(
                source: fileNames,
                cancellationToken: cancellationToken,
                body: async (fileName, cancellationToken) =>
                {
                    var content = await ProfaneContentReader.ReadAsync(
                        fileName, cancellationToken);

                    if (string.IsNullOrWhiteSpace(content) is false)
                    {
                        var words = content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
                        for (var index = 0; index < words.Length; ++index)
                        {
                            var word = words[index].Trim();

                            if (string.IsNullOrWhiteSpace(word) is false)
                            {
                                var escapedWord = Regex.Escape(word);

                                allWords[fileName].Add(escapedWord);
                            }
                        }
                    }
                })
                .ConfigureAwait(false);

            foreach (var (source, set) in allWords)
            {
                cache.Set(source, set.ToFrozenSet());
            }

            var elapsed = Stopwatch.GetElapsedTime(startTimestamp);
            var totalWords = allWords.Sum(static kvp => kvp.Value.Count);

            ProfanityFilterTelemetry.WordListLoadDuration.Record(elapsed.TotalSeconds);
            ProfanityFilterTelemetry.RecordWordListSnapshot(
                allWords.Select(static kvp => (kvp.Key, kvp.Value.Count)));

            activity?.SetTag(ProfanityFilterTelemetry.Tags.SourceCount, allWords.Count);
            activity?.SetTag(ProfanityFilterTelemetry.Tags.WordCount, totalWords);

            logger.LogWordListLoaded(allWords.Count, totalWords, elapsed.TotalMilliseconds);

            return allWords.ToDictionary(
                static kvp => kvp.Key,
                static kvp => new ProfaneSourceFilter(kvp.Key, kvp.Value.ToFrozenSet()));
        }) ?? [];
    }

    /// <inheritdoc />
    public async ValueTask<FilterResult> FilterProfanityAsync(
        string? content,
        FilterParameters parameters,
        CancellationToken cancellationToken)
    {
        var (strategy, target) = parameters;

        using var activity = ProfanityFilterTelemetry.ActivitySource.StartActivity(
            "profanity_filter.filter", ActivityKind.Internal);

        var startTimestamp = Stopwatch.GetTimestamp();
        var inputLength = content?.Length ?? 0;
        var strategyName = strategy.ToString();
        var targetName = target.ToString();

        if (activity is { IsAllDataRequested: true })
        {
            activity.SetTag(ProfanityFilterTelemetry.Tags.Strategy, strategyName);
            activity.SetTag(ProfanityFilterTelemetry.Tags.Target, targetName);
            activity.SetTag(ProfanityFilterTelemetry.Tags.InputLength, inputLength);
            activity.SetTag(ProfanityFilterTelemetry.Tags.AdditionalSourceCount, parameters.AdditionalFilterSources?.Count ?? 0);
            activity.SetTag(ProfanityFilterTelemetry.Tags.ExcludedSourceCount, parameters.ExcludedFilterSources?.Count ?? 0);
            activity.SetTag(ProfanityFilterTelemetry.Tags.ExcludedWordCount, parameters.ExcludedWords?.Count ?? 0);
        }

        FilterResult result;

        try
        {
            result = await FilterCoreAsync(content, parameters, strategyName, activity, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddException(ex);

            TagList errorTags = new()
            {
                { ProfanityFilterTelemetry.Tags.Strategy, strategyName },
                { ProfanityFilterTelemetry.Tags.Target, targetName },
                { "error.type", ex.GetType().FullName }
            };

            ProfanityFilterTelemetry.FilterOperations.Add(1, errorTags);
            ProfanityFilterTelemetry.FilterDuration.Record(
                Stopwatch.GetElapsedTime(startTimestamp).TotalSeconds, errorTags);

            logger.LogFilterFailed(ex, strategyName, targetName, inputLength);

            throw;
        }

        var elapsed = Stopwatch.GetElapsedTime(startTimestamp);
        var matchCount = result.Matches?.Count ?? 0;
        var isFiltered = result.IsFiltered;

        TagList tags = new()
        {
            { ProfanityFilterTelemetry.Tags.Strategy, strategyName },
            { ProfanityFilterTelemetry.Tags.Target, targetName },
            { ProfanityFilterTelemetry.Tags.ContainsProfanity, isFiltered }
        };

        ProfanityFilterTelemetry.FilterOperations.Add(1, tags);
        ProfanityFilterTelemetry.FilterDuration.Record(elapsed.TotalSeconds, tags);
        ProfanityFilterTelemetry.InputLength.Record(inputLength, tags);

        if (activity is { IsAllDataRequested: true })
        {
            activity.SetTag(ProfanityFilterTelemetry.Tags.ContainsProfanity, isFiltered);
            activity.SetTag(ProfanityFilterTelemetry.Tags.MatchCount, matchCount);
            activity.SetTag(ProfanityFilterTelemetry.Tags.OutputLength, result.FinalOutput?.Length ?? inputLength);
        }

        logger.LogFilterCompleted(
            strategyName, targetName, inputLength, isFiltered, matchCount, elapsed.TotalMilliseconds);

        return result;
    }

    private async ValueTask<FilterResult> FilterCoreAsync(
        string? content,
        FilterParameters parameters,
        string strategyName,
        Activity? activity,
        CancellationToken cancellationToken)
    {
        var strategy = parameters.Strategy;

        FilterResult result = new(content, parameters);

        if (string.IsNullOrWhiteSpace(content))
        {
            return result;
        }

        var wordList = new Dictionary<string, ProfaneSourceFilter>(
            await ReadAllProfaneWordsAsync(cancellationToken).ConfigureAwait(false));

        foreach (var profaneSourceFilter in parameters.AdditionalFilterSources ?? [])
        {
            wordList[profaneSourceFilter.SourceName] = profaneSourceFilter;
        }

        if (parameters.ExcludedFilterSources is { Count: > 0 } excludedSources)
        {
            HashSet<string> normalizedExcludedSources =
            [
                with(capacity: excludedSources.Count, comparer: StringComparer.OrdinalIgnoreCase),
                .. excludedSources
                    .Where(static source => string.IsNullOrWhiteSpace(source) is false)
                    .Select(static source => NormalizeSourceName(source))
            ];

            foreach (var source in wordList.Keys.ToArray())
            {
                if (normalizedExcludedSources.Contains(NormalizeSourceName(source)))
                {
                    wordList.Remove(source);
                }
            }
        }

        if (parameters.ExcludedWords is { Count: > 0 } excludedWords)
        {
            HashSet<string> normalizedExcludedWords =
            [
                with(capacity: excludedWords.Count, comparer: StringComparer.OrdinalIgnoreCase),
                .. excludedWords
                    .Where(static word => string.IsNullOrWhiteSpace(word) is false)
                    .Select(static word => word.Trim())
            ];

            foreach (var (source, filter) in wordList.ToArray())
            {
                var filteredWords = filter.ProfaneWords
                    .Where(word => ShouldIncludeWord(word, normalizedExcludedWords))
                    .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

                if (filteredWords.Count is 0)
                {
                    wordList.Remove(source);
                    continue;
                }

                if (filteredWords.Count != filter.ProfaneWords.Count)
                {
                    wordList[source] = new ProfaneSourceFilter(source, filteredWords);
                }
            }
        }

        var getEvaluator = strategy.GetMatchEvaluator();
        var evaluator = getEvaluator(parameters);
        List<string>? matches = null;
        MatchEvaluator recordingEvaluator = match =>
        {
            (matches ??= []).Add(match.Value);

            return evaluator(match);
        };

        var stepContent = content;
        var detailedTracing = telemetryOptions?.CurrentValue.DetailedTracing is true;
        var matchedSourceCount = 0;
        HashSet<string>? additionalSourceNames = parameters.AdditionalFilterSources is { Count: > 0 } additional
            ? [.. additional.Select(static source => source.SourceName)]
            : null;

        activity?.SetTag(ProfanityFilterTelemetry.Tags.SourceCount, wordList.Count);

        foreach (var (source, filter) in wordList)
        {
            if (result is { Steps: null } or { Steps.Count: 0 })
            {
                result = result with
                {
                    Steps = [with(capacity: wordList.Count)]
                };
            }

            var (sourceName, sourceKind) = ProfanityFilterTelemetry.DescribeSource(
                source, additionalSourceNames?.Contains(source) is true);

            using var sourceActivity = detailedTracing
                ? ProfanityFilterTelemetry.ActivitySource.StartActivity(
                    "profanity_filter.source", ActivityKind.Internal)
                : null;

            var matchesBefore = matches?.Count ?? 0;

            FilterStep step = new(stepContent, source);

            var potentiallyReplacedContent =
                Regex.Replace(stepContent, filter.RegexPattern, recordingEvaluator, options: RegexOptions.IgnoreCase);

            if (stepContent != potentiallyReplacedContent)
            {
                stepContent = potentiallyReplacedContent;

                step = step with
                {
                    Output = potentiallyReplacedContent
                };
            }

            result.Steps.Add(step);

            var sourceMatchCount = (matches?.Count ?? 0) - matchesBefore;

            if (sourceActivity is { IsAllDataRequested: true })
            {
                sourceActivity.SetTag(ProfanityFilterTelemetry.Tags.SourceName, sourceName);
                sourceActivity.SetTag(ProfanityFilterTelemetry.Tags.SourceKind, sourceKind);
                sourceActivity.SetTag(ProfanityFilterTelemetry.Tags.SourceWordCount, filter.ProfaneWords.Count);
                sourceActivity.SetTag(ProfanityFilterTelemetry.Tags.MatchCount, sourceMatchCount);
            }

            if (sourceMatchCount > 0)
            {
                matchedSourceCount++;

                ProfanityFilterTelemetry.Matches.Add(
                    sourceMatchCount,
                    new KeyValuePair<string, object?>(ProfanityFilterTelemetry.Tags.Strategy, strategyName),
                    new KeyValuePair<string, object?>(ProfanityFilterTelemetry.Tags.SourceName, sourceName),
                    new KeyValuePair<string, object?>(ProfanityFilterTelemetry.Tags.SourceKind, sourceKind));

                activity?.AddEvent(new ActivityEvent(
                    "profanity_filter.source.matched",
                    tags: new ActivityTagsCollection
                    {
                        [ProfanityFilterTelemetry.Tags.SourceName] = sourceName,
                        [ProfanityFilterTelemetry.Tags.SourceKind] = sourceKind,
                        [ProfanityFilterTelemetry.Tags.MatchCount] = sourceMatchCount
                    }));

                logger.LogSourceMatched(sourceName, sourceKind, sourceMatchCount);
            }
        }

        activity?.SetTag(ProfanityFilterTelemetry.Tags.MatchedSourceCount, matchedSourceCount);

        return result with
        {
            Matches = matches
        };

        static string NormalizeSourceName(string source)
        {
            var fileName = Path.GetFileName(source);
            var withoutExtension = Path.GetFileNameWithoutExtension(fileName);

            return string.IsNullOrWhiteSpace(withoutExtension)
                ? source.Trim()
                : withoutExtension.Trim();
        }

        static bool ShouldIncludeWord(string word, HashSet<string> excludedWords)
        {
            var trimmedWord = word.Trim();

            if (excludedWords.Contains(trimmedWord))
            {
                return false;
            }

            var unescapedWord = Regex.Unescape(trimmedWord);

            return excludedWords.Contains(unescapedWord) is false;
        }
    }
}
