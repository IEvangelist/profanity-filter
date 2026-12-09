// Copyright (c) David Pine. All rights reserved.
// Licensed under the MIT License.

namespace ProfanityFilter.Action.Tests;

[TestClass]
public class ContextTests
{
    [TestMethod]
    public void ContextReadsIssueCommentPayloadAndEnvironment()
    {
        const string eventJson = """
            {
              "repository": { "name": "payload-repo", "owner": { "login": "payload-owner" } },
              "issue": { "number": 42, "html_url": "https://github.com/owner/repo/issues/42" },
              "comment": { "id": 123456 }
            }
            """;

        var environment = new Dictionary<string, string?>
        {
            ["GITHUB_EVENT_NAME"] = "issue_comment",
            ["GITHUB_ACTION"] = "created",
            ["GITHUB_ACTOR"] = "contributor",
            ["GITHUB_REPOSITORY"] = "owner/repo"
        };
        var context = new Context(eventJson, name => environment.GetValueOrDefault(name));

        Assert.AreEqual("issue_comment", context.EventName);
        Assert.AreEqual("created", context.Action);
        Assert.AreEqual("contributor", context.Actor);
        Assert.AreEqual("owner", context.Repo.Owner);
        Assert.AreEqual("repo", context.Repo.Repo);
        Assert.AreEqual(42L, context.Issue.Number);
        Assert.AreEqual(123456L, context.Payload?.Comment?.Id);
        Assert.AreEqual("https://github.com/owner/repo/issues/42", context.Payload?.Issue?.HtmlUrl);
    }

    [TestMethod]
    public void ContextReadsPullRequestPayload()
    {
        const string eventJson = """
            {
              "repository": { "name": "repo", "owner": { "login": "owner" } },
              "pull_request": { "number": 24, "html_url": "https://github.com/owner/repo/pull/24" }
            }
            """;

        var context = new Context(eventJson, static _ => null);

        Assert.AreEqual("owner", context.Repo.Owner);
        Assert.AreEqual("repo", context.Repo.Repo);
        Assert.AreEqual(24L, context.Issue.Number);
        Assert.AreEqual("https://github.com/owner/repo/pull/24", context.Payload?.PullRequest?.HtmlUrl);
    }
}
