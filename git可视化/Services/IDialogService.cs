using System.Windows;
using GitVisualizer.Models;

namespace GitVisualizer.Services;

public interface IDialogService
{
    string? PickFolder(string? description = null);

    string? PickFile(string? filter = null, string? description = null);

    string? SaveFile(string? filter = null, string? defaultName = null);

    bool Confirm(string message, string title = "确认");

    bool ConfirmDanger(string message, string title = "危险操作");

    void Inform(string message, string title = "提示");

    void Error(string message, string title = "错误");

    string? Prompt(string message, string defaultValue = "", string title = "输入");

    (string name, string email)? PromptIdentity(string defaultName, string defaultEmail);

    /// <summary>弹出凭据输入对话框（用户名 + Token）。返回 null 表示用户取消。</summary>
    (string username, string token)? PromptCredential(string host, string defaultUsername = "");

    /// <summary>打开远程管理对话框（添加/删除/改名/Fetch/Push），关闭后调用 refresh 刷新。</summary>
    Task ShowRemoteManagerAsync(IGitService git, Func<string, Task> fetch, Func<string, Task> push, Func<Task> refresh);

    /// <summary>打开 GitHub 仓库浏览/创建/克隆对话框。</summary>
    Task ShowGitHubBrowserAsync(IGitHubService github, Func<GitHubRepository, Task> clone);

    /// <summary>打开 GitHub 登录对话框，返回输入的 token（取消返回 null）。</summary>
    string? PromptGitHubToken();
}
