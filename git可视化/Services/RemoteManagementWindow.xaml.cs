using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using GitVisualizer.Helpers;

namespace GitVisualizer.Services;

/// <summary>
/// 远程仓库管理对话框。列出所有 remote，提供添加/删除/改名/改URL/Fetch/Push。
/// 通过回调通知父 VM 进行实际操作（保持 MVVM 边界）。
/// 界面由 XAML 定义，本类仅承载数据与事件逻辑。
/// </summary>
public sealed partial class RemoteManagementWindow : Window, INotifyPropertyChanged
{
    private readonly IGitService _git;
    private readonly IDialogService _dialogs;
    private readonly Func<string, Task> _fetchAsync;
    private readonly Func<string, Task> _pushAsync;

    private ObservableCollection<RemoteInfo> _remotes = new();
    private RemoteInfo? _selected;
    private string _status = string.Empty;

    public ObservableCollection<RemoteInfo> Remotes
    {
        get => _remotes;
        set { _remotes = value; OnPropertyChanged(); }
    }
    public RemoteInfo? SelectedRemote
    {
        get => _selected;
        set { _selected = value; OnPropertyChanged(); }
    }
    public string Status
    {
        get => _status;
        set { _status = value; OnPropertyChanged(); }
    }

    public RemoteManagementWindow(
        IGitService git,
        IDialogService dialogs,
        Func<string, Task> fetchAsync,
        Func<string, Task> pushAsync)
    {
        _git = git;
        _dialogs = dialogs;
        _fetchAsync = fetchAsync;
        _pushAsync = pushAsync;

        InitializeComponent();
        DataContext = this;
        Reload();
    }

    private void Reload()
    {
        try
        {
            Remotes = new ObservableCollection<RemoteInfo>(_git.GetRemotes());
            SelectedRemote = Remotes.FirstOrDefault();
        }
        catch (Exception ex)
        {
            Status = $"加载失败：{UrlHelper.RedactUrl(ex.Message)}";
        }
    }

    private void AddRemote_Click(object sender, RoutedEventArgs e)
    {
        var name = _dialogs.Prompt("远程名称（如 origin）：", "origin");
        if (string.IsNullOrWhiteSpace(name)) return;
        // P2-05：远程名称仅允许安全字符，拒绝空格/特殊字符，防止污染 .git/config
        if (!System.Text.RegularExpressions.Regex.IsMatch(name.Trim(), @"^[a-zA-Z0-9][a-zA-Z0-9._\-/]*$"))
        {
            Status = "远程名称包含非法字符。仅允许字母、数字、点、下划线、连字符、斜杠，且不能以连字符开头。";
            return;
        }
        var url = _dialogs.Prompt("远程 URL（如 https://github.com/user/repo.git）：");
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            _git.AddRemote(name.Trim(), url.Trim());
            Status = $"已添加远程：{name}";
            Reload();
        }
        catch (Exception ex) { Status = $"添加失败：{UrlHelper.RedactUrl(ex.Message)}"; }
    }

    private void RemoveRemote_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRemote is null) return;
        // 删除远程仅移除本地配置，不属于不可逆数据丢失，降为普通 Confirm。
        if (!_dialogs.Confirm($"确认删除远程 {SelectedRemote.Name}？相关 fetch/push 配置将一并移除。")) return;
        try
        {
            _git.RemoveRemote(SelectedRemote.Name);
            Status = $"已删除远程：{SelectedRemote.Name}";
            Reload();
        }
        catch (Exception ex) { Status = $"删除失败：{UrlHelper.RedactUrl(ex.Message)}"; }
    }

    private void RenameRemote_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRemote is null) return;
        var newName = _dialogs.Prompt($"将 {SelectedRemote.Name} 重命名为：", SelectedRemote.Name);
        if (string.IsNullOrWhiteSpace(newName)) return;
        try
        {
            _git.RenameRemote(SelectedRemote.Name, newName.Trim());
            Status = $"已重命名：{SelectedRemote.Name} → {newName}";
            Reload();
        }
        catch (Exception ex) { Status = $"重命名失败：{UrlHelper.RedactUrl(ex.Message)}"; }
    }

    private void SetUrl_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRemote is null) return;
        var url = _dialogs.Prompt($"修改 {SelectedRemote.Name} 的 URL：", SelectedRemote.Url);
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            _git.SetRemoteUrl(SelectedRemote.Name, url.Trim());
            Status = $"已更新 URL：{SelectedRemote.Name}";
            Reload();
        }
        catch (Exception ex) { Status = $"修改失败：{UrlHelper.RedactUrl(ex.Message)}"; }
    }

    private void Fetch_Click(object sender, RoutedEventArgs e) => _ = DoNetworkActionAsync("fetch");
    private void Push_Click(object sender, RoutedEventArgs e) => _ = DoNetworkActionAsync("push");
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private async Task DoNetworkActionAsync(string action)
    {
        if (SelectedRemote is null) return;
        try
        {
            Status = $"{action} 中…";
            if (action == "fetch")
                await _fetchAsync(SelectedRemote.Name);
            else
                await _pushAsync(SelectedRemote.Name);
            Status = $"{action} 完成。";
            Reload();
        }
        catch (Exception ex)
        {
            Status = $"{action} 失败：{UrlHelper.RedactUrl(ex.Message)}";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}
