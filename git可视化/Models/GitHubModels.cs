using System.Text.Json.Serialization;

namespace GitVisualizer.Models;

/// <summary>GitHub 用户信息（/user 端点返回的子集）。</summary>
public sealed class GitHubUser
{
    [JsonPropertyName("login")] public string Login { get; init; } = string.Empty;
    [JsonPropertyName("name")] public string? Name { get; init; }
    [JsonPropertyName("avatar_url")] public string AvatarUrl { get; init; } = string.Empty;
    [JsonPropertyName("html_url")] public string HtmlUrl { get; init; } = string.Empty;
    [JsonPropertyName("public_repos")] public int PublicRepos { get; init; }
    [JsonPropertyName("followers")] public int Followers { get; init; }

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Login : Name!;
}

/// <summary>GitHub 仓库信息（/user/repos 列表项的子集）。</summary>
public sealed class GitHubRepository
{
    [JsonPropertyName("id")] public long Id { get; init; }
    [JsonPropertyName("name")] public string Name { get; init; } = string.Empty;
    [JsonPropertyName("full_name")] public string FullName { get; init; } = string.Empty;
    [JsonPropertyName("description")] public string? Description { get; init; }
    [JsonPropertyName("private")] public bool Private { get; init; }
    [JsonPropertyName("clone_url")] public string CloneUrl { get; init; } = string.Empty;
    [JsonPropertyName("html_url")] public string HtmlUrl { get; init; } = string.Empty;
    [JsonPropertyName("language")] public string? Language { get; init; }
    [JsonPropertyName("stargazers_count")] public int Stars { get; init; }
    [JsonPropertyName("updated_at")] public DateTimeOffset UpdatedAt { get; init; }
    [JsonPropertyName("default_branch")] public string DefaultBranch { get; init; } = "main";

    /// <summary>owner login（用于克隆时拼接路径等）。</summary>
    [JsonPropertyName("owner")] public GitHubUser? Owner { get; init; }
}

/// <summary>创建新仓库的请求体（POST /user/repos）。</summary>
public sealed class CreateRepositoryRequest
{
    [JsonPropertyName("name")] public string Name { get; init; } = string.Empty;
    [JsonPropertyName("description")] public string? Description { get; init; }
    [JsonPropertyName("private")] public bool Private { get; init; }
    /// <summary>是否初始化 README（auto_init）。</summary>
    [JsonPropertyName("auto_init")] public bool AutoInit { get; init; }
    [JsonPropertyName("has_issues")] public bool HasIssues { get; init; } = true;
    [JsonPropertyName("has_wiki")] public bool HasWiki { get; init; } = true;
}
