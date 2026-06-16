using System.Windows;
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
