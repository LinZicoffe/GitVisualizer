using CommunityToolkit.Mvvm.ComponentModel;
using git可视化.Models;
using git可视化.Services;

namespace git可视化.ViewModels;

/// <summary>
/// GitHub 登录状态 ViewModel。绑定到标题栏，显示登录状态/用户名。
/// 实际的 token 输入由 <see cref="Services.GitHubLoginDialog"/> 收集。
/// </summary>
public partial class GitHubLoginViewModel : ObservableObject
{
    private readonly IGitHubService _github;
    private readonly IDialogService _dialogs;

    public GitHubLoginViewModel(IGitHubService github, IDialogService dialogs)
    {
        _github = github;
        _dialogs = dialogs;
        UpdateStatus();
    }

    [ObservableProperty] private GitHubUser? _currentUser;
    [ObservableProperty] private bool _isAuthenticated;
    [ObservableProperty] private string _loginStatus = "GitHub 未登录";
    [ObservableProperty] private int _rateLimitRemaining = -1;

    partial void OnCurrentUserChanged(GitHubUser? value) => UpdateStatus();

    /// <summary>打开登录对话框。成功后更新状态。</summary>
    public async Task<bool> LoginViaDialogAsync()
    {
        var dlg = new GitHubLoginDialog
        {
            Owner = System.Windows.Application.Current.Windows.OfType<System.Windows.Window>()
                        .FirstOrDefault(w => w.IsActive) ?? System.Windows.Application.Current.MainWindow
        };
        if (dlg.ShowDialog() != true) return false;
        return await LoginAsync(dlg.Token);
    }

    /// <summary>用给定 token 登录。</summary>
    public async Task<bool> LoginAsync(string token)
    {
        try
        {
            var user = await Task.Run(() => _github.AuthenticateAsync(token));
            CurrentUser = user;
            IsAuthenticated = true;
            LoginStatus = $"GitHub 已登录：{user.DisplayName}";
            return true;
        }
        catch (Exception ex)
        {
            _dialogs.Error($"GitHub 登录失败：{ex.Message}");
            return false;
        }
    }

    public void SignOut()
    {
        _github.SignOut();
        CurrentUser = null;
        IsAuthenticated = false;
        LoginStatus = "GitHub 未登录";
    }

    /// <summary>从 IGitHubService 同步状态（如外部刷新后）。</summary>
    public void SyncFromService()
    {
        RateLimitRemaining = _github.RateLimitRemaining;
        if (_github.IsAuthenticated && CurrentUser is null)
        {
            // 已登录但本地无用户对象 —— 状态可能来自别处，标记已登录
            LoginStatus = $"GitHub 已登录：{_github.CurrentUserLogin}";
            IsAuthenticated = true;
        }
    }

    private void UpdateStatus()
    {
        IsAuthenticated = CurrentUser is not null;
        LoginStatus = CurrentUser is { } u
            ? $"GitHub 已登录：{u.DisplayName}"
            : "GitHub 未登录";
    }
}
