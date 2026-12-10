// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

namespace ProfanityFilter.WebApi.Hubs;

internal sealed class ProfanityHub(
    IProfaneContentFilterService filter,
    ILogger<ProfanityHub> logger) : Hub
{
    [HubMethodName("live")]
    public async IAsyncEnumerable<ProfanityFilterResponse> LiveStream(
        IAsyncEnumerable<ProfanityFilterRequest> liveRequests,
        [EnumeratorCancellation]
        CancellationToken cancellationToken)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["ConnectionId"] = Context.ConnectionId,
            ["HubMethod"] = "live"
        });

        logger.LogStartedStream(Context.ConnectionId);

        HubTelemetry.ActiveStreams.Add(1);

        var startTimestamp = Stopwatch.GetTimestamp();
        var messageCount = 0;

        try
        {
            await foreach (var request in liveRequests.WithCancellation(cancellationToken))
            {
                // Disposed after the response is sent, so the duration covers receipt to response.
                using var requestScope = RequestTelemetry.Start(RequestTelemetry.SignalR);

                var parameters = new FilterParameters(
                    request.Strategy, request.Target);

                FilterResult result;

                try
                {
                    result = await filter.FilterProfanityAsync(
                        request.Text, parameters, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    requestScope.Failed(ex);
                    throw;
                }

                messageCount++;

                requestScope.Processed(request.Strategy, request.Target, result.IsFiltered);

                // Always return a response, even if no profanity was found
                yield return ProfanityFilterResponse.From(result, request.Strategy);
            }
        }
        finally
        {
            var elapsed = Stopwatch.GetElapsedTime(startTimestamp);

            HubTelemetry.ActiveStreams.Add(-1);
            HubTelemetry.StreamDuration.Record(elapsed.TotalSeconds);
            HubTelemetry.StreamMessages.Record(messageCount);

            logger.LogEndingStream(Context.ConnectionId, messageCount, elapsed.TotalSeconds);
        }
    }
}
