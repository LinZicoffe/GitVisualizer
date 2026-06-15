using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using git可视化.Models;
using WpfButton = System.Windows.Controls.Button;

namespace git可视化.Services;

/// <summary>
/// GitHub 仓库浏览/创建/克隆对话框。
/// 列出当前用户的所有仓库，支持搜索、创建新仓库、克隆到本地。
/// </summary>
public sealed class GitHubBrowserWindow : Window, INotifyPropertyChanged
{
    private readonly IGitHubService _github;
    private readonly IDialogService _dialogs;
    private readonly Func<GitHubRepository, Task> _cloneAsync;

    private ObservableCollection<GitHubRepository> _allRepos = new();
    private ObservableCollection<GitHubRepository> _filtered = new();
    private GitHubRepository? _selected;
    private string _filter = string.Empty;
    private string _status = "加载中…";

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

    public GitHubBrowserWindow(
        IGitHubService github,
        IDialogService dialogs,
        Func<GitHubRepository, Task> cloneAsync)
    {
        _github = github;
        _dialogs = dialogs;
        _cloneAsync = cloneAsync;

        Title = "GitHub 仓库";
        Width = 620;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        BuildContent();
        _ = LoadAsync();
    }

    private void BuildContent()
    {
        var dock = new DockPanel { LastChildFill = true };

        // 顶部：用户信息 + 新建按钮
        var topPanel = new StackPanel { Margin = new Thickness(12, 8, 12, 4) };
        DockPanel.SetDock(topPanel, Dock.Top);

        string userInfo;
        try { userInfo = $"已登录：{_github.CurrentUserLogin}"; }
        catch { userInfo = "已登录"; }

        var userTb = new TextBlock
        {
            Text = userInfo,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        };
        topPanel.Children.Add(userTb);

        var searchBox = new TextBox
        {
            Margin = new Thickness(0, 0, 0, 8),
            FontSize = 13
        };
        searchBox.SetBinding(TextBox.TextProperty,
            new System.Windows.Data.Binding(nameof(Filter)) { Source = this, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        searchBox.ToolTip = "按仓库名搜索";
        topPanel.Children.Add(searchBox);

        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCreate = new WpfButton { Content = "+ 新建仓库", Width = 100, Height = 28, Margin = new Thickness(0, 0, 8, 0) };
        btnCreate.Click += CreateRepo_Click;
        var btnRefresh = new WpfButton { Content = "刷新", Width = 64, Height = 28 };
        btnRefresh.Click += async (_, _) => await LoadAsync();
        btnRow.Children.Add(btnCreate);
        btnRow.Children.Add(btnRefresh);
        topPanel.Children.Add(btnRow);

        dock.Children.Add(topPanel);

        // 底部：状态
        var statusTb = new TextBlock { Margin = new Thickness(12, 4, 12, 8), Opacity = 0.6, FontSize = 11 };
        statusTb.SetBinding(TextBlock.TextProperty,
            new System.Windows.Data.Binding(nameof(Status)) { Source = this });
        DockPanel.SetDock(statusTb, Dock.Bottom);
        dock.Children.Add(statusTb);

        // 仓库列表
        var lb = new ListBox { Margin = new Thickness(8, 0, 8, 0), Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0) };
        lb.SetBinding(ItemsControl.ItemsSourceProperty,
            new System.Windows.Data.Binding(nameof(Repositories)) { Source = this });
        lb.SetBinding(Selector.SelectedItemProperty,
            new System.Windows.Data.Binding(nameof(SelectedRepo)) { Source = this, Mode = System.Windows.Data.BindingMode.TwoWay });
        lb.ItemTemplate = CreateRepoItemTemplate();
        dock.Children.Add(lb);

        Content = dock;
    }

    private DataTemplate CreateRepoItemTemplate()
    {
        var template = new DataTemplate();
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.PaddingProperty, new Thickness(8, 6, 8, 6));
        border.SetValue(Border.MarginProperty, new Thickness(0, 0, 0, 4));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        border.SetValue(Border.BackgroundProperty, new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromArgb(20, 128, 128, 128)));

        var grid = new FrameworkElementFactory(typeof(Grid));
        var col1 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col1.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
        var col2 = new FrameworkElementFactory(typeof(ColumnDefinition));
        col2.SetValue(ColumnDefinition.WidthProperty, GridLength.Auto);
        grid.AppendChild(col1);
        grid.AppendChild(col2);

        // 左侧：仓库名 + 描述
        var left = new FrameworkElementFactory(typeof(StackPanel));
        var nameRow = new FrameworkElementFactory(typeof(StackPanel));
        nameRow.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

        var lockIcon = new FrameworkElementFactory(typeof(TextBlock));
        lockIcon.SetValue(TextBlock.TextProperty, "🔒");
        lockIcon.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 0));
        lockIcon.SetValue(TextBlock.FontSizeProperty, 11.0);
        // 私有仓库才显示锁；用私有 BoolToVis 转换器避免依赖全局资源
        var visBinding = new System.Windows.Data.Binding(nameof(GitHubRepository.Private));
        visBinding.Converter = new PrivateToVisibilityConverter();
        lockIcon.SetValue(UIElement.VisibilityProperty, visBinding);
        nameRow.AppendChild(lockIcon);

        var name = new FrameworkElementFactory(typeof(TextBlock));
        name.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(GitHubRepository.Name)));
        name.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        nameRow.AppendChild(name);

        var desc = new FrameworkElementFactory(typeof(TextBlock));
        desc.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(GitHubRepository.Description)));
        desc.SetValue(TextBlock.OpacityProperty, 0.6);
        desc.SetValue(TextBlock.FontSizeProperty, 11.0);
        desc.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);

        left.AppendChild(nameRow);
        left.AppendChild(desc);
        grid.AppendChild(left);

        // 右侧：克隆按钮 + Stars
        var right = new FrameworkElementFactory(typeof(StackPanel));
        var stars = new FrameworkElementFactory(typeof(TextBlock));
        stars.SetBinding(TextBlock.TextProperty,
            new System.Windows.Data.Binding(nameof(GitHubRepository.Stars)) { StringFormat = "★ {0}" });
        stars.SetValue(TextBlock.FontSizeProperty, 10.0);
        stars.SetValue(TextBlock.OpacityProperty, 0.6);
        stars.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 0, 4));
        stars.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        right.AppendChild(stars);

        var cloneBtn = new FrameworkElementFactory(typeof(WpfButton));
        cloneBtn.SetValue(WpfButton.ContentProperty, "克隆到本地…");
        cloneBtn.SetValue(WpfButton.PaddingProperty, new Thickness(8, 2, 8, 2));
        cloneBtn.SetValue(WpfButton.HeightProperty, 26.0);
        cloneBtn.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        cloneBtn.AddHandler(WpfButton.ClickEvent, new RoutedEventHandler(CloneItem_Click));
        right.AppendChild(cloneBtn);

        grid.AppendChild(right);
        border.AppendChild(grid);
        template.VisualTree = border;
        return template;
    }

    private void CloneItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton btn && btn.DataContext is GitHubRepository repo)
        {
            _ = CloneAsync(repo);
        }
    }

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
            Status = $"克隆失败：{ex.Message}";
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
            Status = $"加载失败：{ex.Message}";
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
            Status = $"创建失败：{ex.Message}";
            _dialogs.Error($"创建仓库失败：{ex.Message}");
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

/// <summary>bool → Visibility 转换器（私有仓库锁图标用，避免依赖全局资源查找）。</summary>
internal sealed class PrivateToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => value is bool b && b ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => Binding.DoNothing;
}
