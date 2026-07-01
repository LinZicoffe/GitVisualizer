using System.Windows;
using GitVisualizer.Models;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;

namespace GitVisualizer.Services;

public sealed class DialogService : IDialogService
{
    private static Window ActiveWindow => Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current.MainWindow ?? throw new InvalidOperationException("应用程序窗口尚未初始化。");

    public string? PickFolder(string? description = null)
    {
        var owner = ActiveWindow;
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = description ?? "选择文件夹",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true
        };
        return dlg.ShowDialog(new Win32Window(owner)) == System.Windows.Forms.DialogResult.OK
            ? dlg.SelectedPath
            : null;
    }

    public string? PickFile(string? filter = null, string? description = null)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Filter = filter ?? "所有文件 (*.*)|*.*",
            Title = description ?? "选择文件",
            CheckFileExists = true
        };
        return dlg.ShowDialog(ActiveWindow) == true ? dlg.FileName : null;
    }

    public string? SaveFile(string? filter = null, string? defaultName = null)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Filter = filter ?? "所有文件 (*.*)|*.*",
            FileName = defaultName ?? string.Empty
        };
        return dlg.ShowDialog(ActiveWindow) == true ? dlg.FileName : null;
    }

    public bool Confirm(string message, string title = "确认")
    {
        return MessageBox.Show(ActiveWindow, message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
    }

    public bool ConfirmDanger(string message, string title = "危险操作")
    {
        return MessageBox.Show(ActiveWindow, message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    public void Inform(string message, string title = "提示")
    {
        MessageBox.Show(ActiveWindow, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    public void Error(string message, string title = "错误")
    {
        MessageBox.Show(ActiveWindow, message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }

    public string? Prompt(string message, string defaultValue = "", string title = "输入")
    {
        var dlg = new InputDialogWindow(title, message, defaultValue)
        {
            Owner = ActiveWindow
        };
        return dlg.ShowDialog() == true ? dlg.Value : null;
    }

    public (string name, string email)? PromptIdentity(string defaultName, string defaultEmail)
    {
        var dlg = new IdentityDialogWindow(defaultName, defaultEmail)
        {
            Owner = ActiveWindow
        };
        return dlg.ShowDialog() == true ? (dlg.UserName, dlg.Email) : null;
    }

    public (string username, string token)? PromptCredential(string host, string defaultUsername = "")
    {
        var dlg = new CredentialDialogWindow(host, defaultUsername)
        {
            Owner = ActiveWindow
        };
        return dlg.ShowDialog() == true ? (dlg.UserName, dlg.Token) : null;
    }

    public async Task ShowRemoteManagerAsync(IGitService git, Func<string, Task> fetch, Func<string, Task> push, Func<Task> refresh)
    {
        var dlg = new RemoteManagementWindow(git, this, fetch, push) { Owner = ActiveWindow };
        dlg.ShowDialog();
        await refresh();
    }

    public Task ShowGitHubBrowserAsync(IGitHubService github, Func<GitHubRepository, Task> clone)
    {
        // 对话框为模态 ShowDialog（同步），克隆在窗口内部触发；方法体无真正 await，
        // 故以返回 Task 的同步形式实现，避免无意义的 async/await Task.CompletedTask。
        var dlg = new GitHubBrowserWindow(github, this, clone) { Owner = ActiveWindow };
        dlg.ShowDialog();
        return Task.CompletedTask;
    }

    public string? PromptGitHubToken()
    {
        var dlg = new GitHubLoginDialog { Owner = ActiveWindow };
        return dlg.ShowDialog() == true ? dlg.Token : null;
    }

    private sealed class Win32Window : System.Windows.Forms.IWin32Window
    {
        private readonly Window _w;
        public Win32Window(Window w) => _w = w;
        public IntPtr Handle => new System.Windows.Interop.WindowInteropHelper(_w).Handle;
    }
}
