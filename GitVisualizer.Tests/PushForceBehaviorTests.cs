using LibGit2Sharp;
using GitVisualizer.Services;
using Xunit;

namespace GitVisualizer.Tests;

/// <summary>
/// Push force 语义回归测试（P0 修复：LibGit2GitService.Network.cs 的 objectSpecifier 前导 '+'
/// 必须由 force 开关决定，而非历史 bug 的无条件强推）。
/// <para>保护点：普通 push（force:false）对非快进远程必须失败且<b>不得覆盖远程他人提交</b>；
/// 仅 force:true 才允许覆盖。</para>
/// <para>用本地 bare 仓库作为 remote，避免网络与凭据依赖——libgit2 的 local transport
/// 直接走文件系统，不触发 CredentialsProvider。</para>
/// </summary>
public sealed class PushForceBehaviorTests : IDisposable
{
    private readonly string _rootPath;
    private readonly string _workPath;
    private readonly string _remotePath;
    private readonly LibGit2GitService _git;

    // 由 Setup 写入：远程视角的独有提交 A，与本地构造的提交 B（均 descended-from 同一根 R，互不为祖）
    private string _remoteCommitA = string.Empty;
    private string _localCommitB = string.Empty;

    public PushForceBehaviorTests()
    {
        _rootPath = Path.Combine(Path.GetTempPath(), "gv-push-test-" + Guid.NewGuid().ToString("N"));
        _workPath = Path.Combine(_rootPath, "work");
        _remotePath = Path.Combine(_rootPath, "remote.git");
        Directory.CreateDirectory(_workPath);
        Directory.CreateDirectory(_remotePath);

        Repository.Init(_workPath);            // 工作仓库（非 bare，带工作区）
        Repository.Init(_remotePath, isBare: true);  // 远程桩：bare 仓库

        // 凭据预置：local transport 不应触发回调，但预置空 host 凭据以防 libgit2 实现差异导致回调被调用。
        var creds = new InMemoryCredentialStore();
        creds.Set(string.Empty, new GitCredential("tester", "dummy"));
        _git = new LibGit2GitService(creds);
    }

    [Fact]
    public void Push_ForceFalse_OnNonFastForward_ThrowsAndDoesNotOverwrite()
    {
        SetupDivergentRemoteAhead();

        // 普通 push（force:false）：本地 B 非远程 A 的后裔 → 非快进 → 必须失败
        Assert.Throws<GitServiceException>(() => _git.Push("origin", branchName: null, force: false));

        // 关键数据安全断言：远程引用未被覆盖，仍停留在远程独有的 A（而非本地的 B）
        Assert.Equal(_remoteCommitA, ReadRemoteMasterTip());
    }

    [Fact]
    public void Push_ForceTrue_OnNonFastForward_OverwritesRemote()
    {
        SetupDivergentRemoteAhead();

        // force push：明确允许覆盖，远程被改写为本地的 B
        _git.Push("origin", branchName: null, force: true);

        Assert.Equal(_localCommitB, ReadRemoteMasterTip());
    }

    /// <summary>构造「远程 master=A，本地 master=B，B 不 descended-from A」的非快进分叉状态。</summary>
    private void SetupDivergentRemoteAhead()
    {
        var sig = new Signature("tester", "tester@example.com", DateTimeOffset.Now);

        using (var work = new Repository(_workPath))
        {
            // origin -> 本地 bare remote（直接写 config，绕过 LibGit2GitService.AddRemote 的 URL 安全校验，
            // 因为本测试需要 file:// 形态的 local transport，而 AddRemote 会拒绝 file://）
            work.Network.Remotes.Add("origin", _remotePath);

            // 根提交 R 并推送，使远程 master = R
            WriteFile("f.txt", "root");
            Commands.Stage(work, "f.txt");
            var r = work.Commit("R", sig, sig);
            PushLocal(work, "refs/heads/master");

            // 远程推进到 A（R→A，快进），使远程 master = A
            WriteFile("f.txt", "A");
            Commands.Stage(work, "f.txt");
            var a = work.Commit("A", sig, sig);
            PushLocal(work, "refs/heads/master");
            _remoteCommitA = a.Sha;

            // 本地回退到 R，再构造与 A 内容不同的 B（R→B），形成与远程 A 的分叉
            work.Reset(LibGit2Sharp.ResetMode.Hard, r);
            WriteFile("f.txt", "B");
            Commands.Stage(work, "f.txt");
            var b = work.Commit("B", sig, sig);
            _localCommitB = b.Sha;
        }

        // 经被测服务打开工作仓库（后续 _git.Push 读取 repo.Head/master）
        _git.Open(_workPath);
    }

    /// <summary>用裸 LibGit2Sharp 向本地 remote 推送单条 refspec（测试桩，不经被测 Push 路径）。</summary>
    private static void PushLocal(Repository work, string refspec)
        => work.Network.Push(work.Network.Remotes["origin"], refspec, new PushOptions());

    private string ReadRemoteMasterTip()
    {
        using var remote = new Repository(_remotePath);
        return remote.Branches["master"].Tip.Sha;
    }

    private void WriteFile(string name, string content)
        => File.WriteAllText(Path.Combine(_workPath, name), content);

    public void Dispose()
    {
        try { _git.Dispose(); } catch { /* 清理失败不掩盖断言 */ }
        TryDelete(_workPath);
        TryDelete(_remotePath);
        TryDelete(_rootPath);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (!Directory.Exists(path)) return;
            // libgit2 写出的 pack/对象文件可能带只读属性，先全部归一为 Normal 再递归删除
            foreach (var f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try { File.SetAttributes(f, FileAttributes.Normal); } catch { /* 单文件属性重置失败忽略 */ }
            }
            Directory.Delete(path, recursive: true);
        }
        catch { /* 测试清理失败不应掩盖断言结果 */ }
    }
}
