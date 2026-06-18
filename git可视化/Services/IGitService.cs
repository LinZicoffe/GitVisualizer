using GitVisualizer.Helpers;
using GitVisualizer.Models;

namespace GitVisualizer.Services;

/// <summary>
/// Git 操作抽象。所有 ViewModel 都依赖此接口，便于替换底层实现（LibGit2Sharp / CLI / Mock）。
/// </summary>
public interface IGitService : IDisposable
{
    bool IsRepositoryOpen { get; }

    string RepositoryPath { get; }

    /// <summary>打开本地仓库。path 可指向仓库根目录或 .git 目录。</summary>
    /// <exception cref="GitServiceException">路径不是有效的 Git 仓库。</exception>
    RepositoryInfo Open(string path);

    void Close();

    bool IsValidRepository(string path);

    RepositoryInfo Init(string path, bool bare = false);

    RepositoryInfo Clone(string sourceUrl, string destPath, string? branch = null, int? depth = null, IProgress<string>? progress = null, CancellationToken cancellationToken = default);

    // —— 状态与暂存 ——

    IReadOnlyList<FileChangeModel> GetStatus();

    void Stage(IEnumerable<string> paths);

    void StageAll();

    void Unstage(IEnumerable<string> paths);

    void UnstageAll();

    void DiscardWorkspaceChanges(IEnumerable<string> paths);

    void RemoveUntrackedFiles();

    // —— 提交 ——

    string Commit(string message, string? authorName = null, string? authorEmail = null, bool amend = false, bool allowEmpty = false);

    // —— 分支 ——

    IReadOnlyList<BranchModel> GetBranches();

    void Checkout(string branchName);

    void CreateBranch(string name, string? startPointSha = null);

    void DeleteBranch(string name, bool force = false);

    void RenameBranch(string oldName, string newName);

    void SetCurrentBranchUpstream(string remoteName, string remoteBranchName);

    // —— 历史 ——

    /// <summary>获取拓扑排序的提交历史。</summary>
    /// <param name="maxCount">最多返回多少条；null 表示无限制（受限于内部上限）。</param>
    IReadOnlyList<CommitModel> GetHistory(int? maxCount = 1000);

    /// <summary>获取指向每个 SHA 的引用名（用于 decorate 显示）。</summary>
    IReadOnlyDictionary<string, IReadOnlyList<string>> GetRefDecorations();

    // —— Diff ——

    /// <summary>工作区 vs 暂存区（未暂存的改动）。</summary>
    IReadOnlyList<DiffEntryModel> DiffWorkdirVsIndex();

    /// <summary>暂存区 vs HEAD（已暂存的改动）。</summary>
    IReadOnlyList<DiffEntryModel> DiffIndexVsHead();

    /// <summary>工作区 vs HEAD（全部改动）。</summary>
    IReadOnlyList<DiffEntryModel> DiffWorkdirVsHead();

    /// <summary>两个提交之间的差异。</summary>
    IReadOnlyList<DiffEntryModel> DiffCommits(string oldSha, string newSha);

    /// <summary>指定提交相对于其父提交的改动。首次提交则与空树比较。</summary>
    IReadOnlyList<DiffEntryModel> DiffCommitVsParent(string sha);

    // —— 远程管理（迭代2）——

    IReadOnlyList<RemoteInfo> GetRemotes();

    /// <summary>添加远程仓库（git remote add）。</summary>
    void AddRemote(string name, string url);

    /// <summary>删除远程仓库（git remote remove）。</summary>
    void RemoveRemote(string name);

    /// <summary>重命名远程仓库（git remote rename）。</summary>
    void RenameRemote(string oldName, string newName);

    /// <summary>修改远程仓库 URL（git remote set-url）。isPushUrl=true 时仅改 push url。</summary>
    void SetRemoteUrl(string name, string url, bool isPushUrl = false);

    // —— 网络传输（迭代2）——

    /// <summary>抓取远程（git fetch）。prune=true 时清理已删除的远程分支。</summary>
    void Fetch(string remoteName, bool prune = false, IProgress<string>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>拉取并合并当前分支（git pull，合并策略）。</summary>
    void Pull(IProgress<string>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 推送当前分支到远程（git push）。
    /// branchName 为空时推送当前分支到其 upstream；force=true 强制推送。
    /// </summary>
    void Push(string remoteName, string? branchName = null, bool force = false, IProgress<string>? progress = null, CancellationToken cancellationToken = default);

    // —— 标签 ——

    IReadOnlyList<TagModel> GetTags();

    void CreateTag(string name, string? targetSha, string? message);

    void DeleteTag(string name);

    // —— 储藏（迭代1仅列举接口，迭代3补 add/pop）——

    IReadOnlyList<StashModel> GetStashes();

    // —— 撤销/重置 ——

    void Reset(ResetMode mode, string toSha);

    void RevertCommit(string sha);

    // —— 配置 ——

    IReadOnlyDictionary<string, string> GetConfig(ConfigurationLevel level);

    void SetConfig(ConfigurationLevel level, string key, string value);

    void UnsetConfig(ConfigurationLevel level, string key);

    (string? name, string? email) GetUserIdentity(ConfigurationLevel level);

    // —— 仓库摘要 ——

    /// <summary>仓库摘要。<paramref name="pendingChanges"/> 提供预计算的待处理改动数，避免内部重复 RetrieveStatus 扫描；null 表示自行扫描。</summary>
    RepositoryInfo Summarize(int? pendingChanges = null);
}

public enum ResetMode { Soft, Mixed, Hard, Keep }

public enum ConfigurationLevel { Local, Global, System }

public sealed class RemoteInfo
{
    public string Name { get; init; } = string.Empty;
    public string Url { get; init; } = string.Empty;
    public string PushUrl { get; init; } = string.Empty;

    public IReadOnlyList<string> FetchRefSpecs { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> PushRefSpecs { get; init; } = Array.Empty<string>();

    /// <summary>用于只读显示的脱敏 URL（剥离内嵌 userinfo，避免 token 明文出现在列表/侧栏）。
    /// 编辑入口（Prompt 默认值）仍用 <see cref="Url"/>：编辑需要真实值，脱敏值写回会破坏 URL。</summary>
    public string RedactedUrl => UrlHelper.RedactUrl(Url);
}
