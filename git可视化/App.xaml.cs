using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using GitVisualizer.Services;
using GitVisualizer.ViewModels;
using GitVisualizer.Views;
using Microsoft.Extensions.DependencyInjection;

namespace GitVisualizer;

public partial class App : Application
{
    private static readonly ServiceProvider _services = BuildServices();

    public static IServiceProvider Services => _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Wpf.Ui.Appearance.ApplicationThemeManager.Apply(
            Wpf.Ui.Appearance.ApplicationTheme.Dark, Wpf.Ui.Controls.WindowBackdropType.Mica);

        var mainWindow = _services.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // P0-3：先通知所有长跑操作取消（Clone/Fetch/Pull/Push/GitHub HTTP 经 CT 响应），
        // 再 Dispose 容器，杜绝后台任务访问已释放的 _repo 导致 ObjectDisposedException。
        // MainViewModel 不是 IDisposable 由容器管理，但它的 Dispose() 做取消协调，故显式调用。
        try { _services.GetRequiredService<MainViewModel>().Dispose(); }
        catch { /* 容器已释放或 VM 构造失败：跳过，不掩盖原始退出 */ }

        // IGitService 由 DI 容器管理, Dispose 时自动释放非托管资源
        _services.Dispose();
        base.OnExit(e);
    }

    private static ServiceProvider BuildServices()
    {
        var services = new ServiceCollection();

        // 服务层
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<ICredentialStore, InMemoryCredentialStore>();
        services.AddSingleton<IGitService, LibGit2GitService>();
        services.AddSingleton<IGitHubService, GitHubService>();
        // B 阶段：远程操作服务（从 MainViewModel 抽出的纯网络操作）+ Messenger（VM 间解耦通信）
        services.AddSingleton<IRemoteOperationsService, RemoteOperationsService>();
        services.AddSingleton<IMessenger, WeakReferenceMessenger>();

        // ViewModel 层（所有 VM 通过构造注入 IGitService 和 IDialogService）
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<GitHubLoginViewModel>();
        services.AddSingleton<RepositorySidebarViewModel>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<ChangesViewModel>();
        services.AddSingleton<CommitDetailViewModel>();

        // View 层
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }
}
