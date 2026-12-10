// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

namespace ProfanityFilter.Services;

internal static partial class Log
{
    [LoggerMessage(
        Message = """
            Source word list for profane content:
            """)]
    public static partial void SourceWordListingLead(
        this ILogger logger,
        LogLevel logLevel = LogLevel.Information);

    [LoggerMessage(
        Message = """
        "{Index} {File}"
        """)]
    public static partial void LogFileIndexAndName(
        this ILogger logger,
        int index,
        string file,
        LogLevel logLevel = LogLevel.Information);

    [LoggerMessage(
        EventId = 1001,
        Message = "Loaded {SourceCount} profane word list sources with {WordCount} words in {ElapsedMilliseconds:0.###} ms")]
    public static partial void LogWordListLoaded(
        this ILogger logger,
        int sourceCount,
        int wordCount,
        double elapsedMilliseconds,
        LogLevel logLevel = LogLevel.Information);

    [LoggerMessage(
        EventId = 1002,
        Message = "Filtered {InputLength} characters using {Strategy} ({Target}): contains profanity {ContainsProfanity}, {MatchCount} matches in {ElapsedMilliseconds:0.###} ms")]
    public static partial void LogFilterCompleted(
        this ILogger logger,
        string strategy,
        string target,
        int inputLength,
        bool containsProfanity,
        int matchCount,
        double elapsedMilliseconds,
        LogLevel logLevel = LogLevel.Debug);

    [LoggerMessage(
        EventId = 1003,
        Message = "Source {SourceName} ({SourceKind}) matched {MatchCount} profane words")]
    public static partial void LogSourceMatched(
        this ILogger logger,
        string sourceName,
        string sourceKind,
        int matchCount,
        LogLevel logLevel = LogLevel.Trace);

    [LoggerMessage(
        EventId = 1004,
        Message = "Failed to filter {InputLength} characters using {Strategy} ({Target})")]
    public static partial void LogFilterFailed(
        this ILogger logger,
        Exception exception,
        string strategy,
        string target,
        int inputLength,
        LogLevel logLevel = LogLevel.Error);
}