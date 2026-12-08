// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProfanityFilter.Action;

internal sealed class Context
{
    private static readonly Lazy<Context> s_context = new(Create);

    public static Context Current => s_context.Value;

    public WebhookPayload? Payload { get; }
    public string? EventName { get; }
    public string? Sha { get; }
    public string? Ref { get; }
    public string? Workflow { get; }
    public string? Action { get; }
    public string? Actor { get; }
    public string? Job { get; }
    public long RunAttempt { get; }
    public long RunNumber { get; }
    public long RunId { get; }
    public string ApiUrl { get; }
    public string ServerUrl { get; }
    public string GraphQlUrl { get; }
    public ActionRepository Repo { get; }
    public ActionIssue Issue { get; }

    private Context() : this(ReadEventJson(), Env.GetEnvironmentVariable)
    {
    }

    internal Context(string? eventJson, Func<string, string?> getEnvironmentVariable)
    {
        if (!string.IsNullOrEmpty(eventJson))
        {
            Payload = JsonSerializer.Deserialize(
                eventJson, GitHubContextJsonContext.Default.WebhookPayload);
        }

        EventName = getEnvironmentVariable("GITHUB_EVENT_NAME");
        Sha = getEnvironmentVariable("GITHUB_SHA");
        Ref = getEnvironmentVariable("GITHUB_REF");
        Workflow = getEnvironmentVariable("GITHUB_WORKFLOW");
        Action = getEnvironmentVariable("GITHUB_ACTION");
        Actor = getEnvironmentVariable("GITHUB_ACTOR");
        Job = getEnvironmentVariable("GITHUB_JOB");
        RunAttempt = GetRunNumber("GITHUB_RUN_ATTEMPT", getEnvironmentVariable);
        RunNumber = GetRunNumber("GITHUB_RUN_NUMBER", getEnvironmentVariable);
        RunId = GetRunNumber("GITHUB_RUN_ID", getEnvironmentVariable);
        ApiUrl = getEnvironmentVariable("GITHUB_API_URL") ?? "https://api.github.com";
        ServerUrl = getEnvironmentVariable("GITHUB_SERVER_URL") ?? "https://github.com";
        GraphQlUrl = getEnvironmentVariable("GITHUB_GRAPHQL_URL") ?? "https://api.github.com/graphql";

        Repo = GetRepository(Payload, getEnvironmentVariable);
        Issue = new(
            Repo.Owner,
            Repo.Repo,
            Payload?.Issue?.Number ?? Payload?.PullRequest?.Number ?? 0);
    }

    public override string ToString() =>
        JsonSerializer.Serialize(this, GitHubContextJsonContext.Default.Context);

    private static Context Create() => new();

    private static string? ReadEventJson()
    {
        var eventPath = Env.GetEnvironmentVariable("GITHUB_EVENT_PATH");
        if (!string.IsNullOrWhiteSpace(eventPath) && File.Exists(eventPath))
        {
            return File.ReadAllText(eventPath);
        }

        Console.WriteLine($"GITHUB_EVENT_PATH ${eventPath} does not exist");

        return null;
    }

    private static long GetRunNumber(
        string name,
        Func<string, string?> getEnvironmentVariable) =>
        long.TryParse(getEnvironmentVariable(name), out var value) ? value : 10;

    private static ActionRepository GetRepository(
        WebhookPayload? payload,
        Func<string, string?> getEnvironmentVariable)
    {
        var repository = getEnvironmentVariable("GITHUB_REPOSITORY");
        if (!string.IsNullOrWhiteSpace(repository))
        {
            var parts = repository.Split('/');
            if (parts.Length == 2)
            {
                return new(parts[0], parts[1]);
            }
        }

        return new(
            payload?.Repository?.Owner?.Login ?? "",
            payload?.Repository?.Name ?? "");
    }
}

internal readonly record struct ActionRepository(string Owner, string Repo);

internal readonly record struct ActionIssue(string Owner, string Repo, long Number);

internal sealed class WebhookPayload
{
    [JsonPropertyName("repository")]
    public WebhookRepository? Repository { get; set; }

    [JsonPropertyName("issue")]
    public WebhookIssue? Issue { get; set; }

    [JsonPropertyName("pull_request")]
    public WebhookPullRequest? PullRequest { get; set; }

    [JsonPropertyName("comment")]
    public WebhookComment? Comment { get; set; }
}

internal sealed class WebhookRepository
{
    [JsonPropertyName("owner")]
    public WebhookOwner? Owner { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

internal sealed class WebhookOwner
{
    [JsonPropertyName("login")]
    public string? Login { get; set; }
}

internal sealed class WebhookIssue
{
    [JsonPropertyName("number")]
    public long Number { get; set; }

    [JsonPropertyName("html_url")]
    public string? HtmlUrl { get; set; }
}

internal sealed class WebhookPullRequest
{
    [JsonPropertyName("number")]
    public long Number { get; set; }

    [JsonPropertyName("html_url")]
    public string? HtmlUrl { get; set; }
}

internal sealed class WebhookComment
{
    [JsonPropertyName("id")]
    public long Id { get; set; }
}

[JsonSerializable(typeof(Context))]
[JsonSerializable(typeof(WebhookPayload))]
internal partial class GitHubContextJsonContext : JsonSerializerContext
{
}
