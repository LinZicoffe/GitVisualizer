using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using GitVisualizer.Helpers;
using GitVisualizer.Models;
using WpfButton = System.Windows.Controls.Button;

namespace GitVisualizer.Services;

/// <summary>
/// GitHub 仓库浏览/创建/克隆对话框。
/// 列出当前用户的所有仓库，支持搜索、创建新仓库、克隆到本地。
/// 界面由 XAML 定义，本类仅承载数据与事件逻辑。
/// </summary>
public sealed partial class GitHubBrowserWindow : Window, INotifyPropertyChanged
{
    private readonly IGitHubService _github;
    private readonly IDialogService _dialogs;
    private readonly Func<GitHubRepository, Task> _cloneAsync;

    private ObservableCollection<GitHubRepository> _allRepos = new();
    private ObservableCollection<GitHubRepository> _filtered = new();
    private GitHubRepository? _selected;
    private string _filter = string.Empty;
    private string _status = "加载中…";
    private string _userText = "已登录";

    public ObservableCollection<GitHubRepository> Repositories
    {
        get => _filtered;
        set { _filtered = value; OnPropertyChanged(); }
    }
    public GitHubRepository? SelectedRepo
    {
        get => _selected;
        set { _selected = value; OnPropertyChanged(); }
    }
    public string Filter
    {
        get => _filter;
        set { _filter = value; OnPropertyChanged(); ApplyFilter(); }
    }
    public string Status
    {
        get => _status;
        set { _status = value; OnPropertyChanged(); }
    }
    public string UserText
    {
        get => _userText;
        set { _userText = value; OnPropertyChanged(); }
    }

    public GitHubBrowserWindow(
        IGitHubService github,
        IDialogService dialogs,
        Func<GitHubRepository, Task> cloneAsync)
    {
        _github = github;
        _dialogs = dialogs;
        _cloneAsync = cloneAsync;

        try { UserText = $"已登录：{_github.CurrentUserLogin}"; }
        catch { UserText = "已登录"; }

        InitializeComponent();
        DataContext = this;
        _ = LoadAsync();
    }

    private void CloneItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton btn && btn.DataContext is GitHubRepository repo)
        {
            _ = CloneAsync(repo);
        }
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => _ = LoadAsync();

    private async Task CloneAsync(GitHubRepository repo)
    {
        Status = $"克隆 {repo.Name} 中…";
        try
        {
            await _cloneAsync(repo);
            Status = $"已克隆 {repo.Name}。";
        }
        catch (Exception ex)
        {
            Status = $"克隆失败：{UrlHelper.RedactUrl(ex.Message)}";
        }
    }

    private async Task LoadAsync()
    {
        Status = "正在加载仓库列表…";
        try
        {
            var list = await Task.Run(() => _github.ListMyRepositoriesAsync());
            _allRepos = new ObservableCollection<GitHubRepository>(list);
            ApplyFilter();
            Status = $"共 {list.Count} 个仓库 · API 剩余配额 {_github.RateLimitRemaining}";
        }
        catch (Exception ex)
        {
            Status = $"加载失败：{UrlHelper.RedactUrl(ex.Message)}";
        }
    }

    private void ApplyFilter()
    {
        if (string.IsNullOrWhiteSpace(Filter))
            Repositories = new ObservableCollection<GitHubRepository>(_allRepos);
        else
        {
            var f = Filter.Trim();
            Repositories = new ObservableCollection<GitHubRepository>(
                _allRepos.Where(r => r.Name.Contains(f, StringComparison.OrdinalIgnoreCase)
                                  || (r.Description?.Contains(f, StringComparison.OrdinalIgnoreCase) ?? false)));
        }
    }

    private void CreateRepo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new GitHubCreateRepoDialog
        {
            Owner = this
        };
        if (dlg.ShowDialog() != true) return;

        _ = CreateAsync(dlg.Request);
    }

    private async Task CreateAsync(CreateRepositoryRequest req)
    {
        Status = $"创建仓库 {req.Name} 中…";
        try
        {
            var created = await Task.Run(() => _github.CreateRepositoryAsync(req));
            Status = $"已创建：{created.FullName}";
            await LoadAsync();
            _dialogs.Inform($"仓库已创建：{created.HtmlUrl}");
        }
        catch (Exception ex)
        {
            Status = $"创建失败：{UrlHelper.RedactUrl(ex.Message)}";
            _dialogs.Error($"创建仓库失败：{UrlHelper.RedactUrl(ex.Message)}");
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

/// <summary>创建仓库的子对话框。</summary>
internal sealed class GitHubCreateRepoDialog : Window
{
    public CreateRepositoryRequest Request { get; private set; } = new();

    private readonly TextBox _nameBox;
    private readonly TextBox _descBox;
    private readonly CheckBox _privateBox;
    private readonly CheckBox _readmeBox;

    public GitHubCreateRepoDialog()
    {
        Title = "新建 GitHub 仓库";
        Width = 420;
        Height = 320;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;

        var panel = new StackPanel { Margin = new Thickness(16) };

        panel.Children.Add(new TextBlock { Text = "仓库名 *", Margin = new Thickness(0, 8, 0, 2) });
        _nameBox = new TextBox { Margin = new Thickness(0, 4, 0, 8), FontSize = 14 };
        panel.Children.Add(_nameBox);

        panel.Children.Add(new TextBlock { Text = "描述", Margin = new Thickness(0, 4, 0, 2) });
        _descBox = new TextBox { Margin = new Thickness(0, 4, 0, 8) };
        panel.Children.Add(_descBox);

        _privateBox = new CheckBox { Content = "私有仓库", Margin = new Thickness(0, 4, 0, 4) };
        panel.Children.Add(_privateBox);

        _readmeBox = new CheckBox { Content = "初始化 README", IsChecked = true, Margin = new Thickness(0, 0, 0, 12) };
        panel.Children.Add(_readmeBox);

        var btnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var okBtn = new WpfButton { Content = "创建", Width = 80, Height = 30, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        okBtn.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_nameBox.Text))
            {
                MessageBox.Show("仓库名不能为空。", "提示");
                return;
            }
            Request = new CreateRepositoryRequest
            {
                Name = _nameBox.Text.Trim(),
                Description = string.IsNullOrWhiteSpace(_descBox.Text) ? null : _descBox.Text.Trim(),
                Private = _privateBox.IsChecked == true,
                AutoInit = _readmeBox.IsChecked == true
            };
            DialogResult = true;
        };
        var cancelBtn = new WpfButton { Content = "取消", Width = 80, Height = 30, IsCancel = true };
        btnRow.Children.Add(okBtn);
        btnRow.Children.Add(cancelBtn);
        panel.Children.Add(btnRow);

        Content = panel;
        Loaded += (_, _) => _nameBox.Focus();
    }
}
