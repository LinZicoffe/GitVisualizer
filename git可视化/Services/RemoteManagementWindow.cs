using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using WpfButton = System.Windows.Controls.Button;

namespace git可视化.Services;

/// <summary>
/// 远程仓库管理对话框。列出所有 remote，提供添加/删除/改名/改URL/Fetch/Push。
/// 通过回调通知父 VM 进行实际操作（保持 MVVM 边界）。
/// </summary>
public sealed class RemoteManagementWindow : Window, INotifyPropertyChanged
{
    private readonly IGitService _git;
    private readonly IDialogService _dialogs;
    private readonly Func<string, Task> _fetchAsync;
    private readonly Func<string, Task> _pushAsync;
    private readonly Func<Task> _refreshAsync;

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
        Func<string, Task> pushAsync,
        Func<Task> refreshAsync)
    {
        _git = git;
        _dialogs = dialogs;
        _fetchAsync = fetchAsync;
        _pushAsync = pushAsync;
        _refreshAsync = refreshAsync;

        Title = "远程管理";
        Width = 540;
        Height = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        BuildContent();
        Reload();
    }

    private void BuildContent()
    {
        var dock = new DockPanel { LastChildFill = true };

        // 顶部说明
        var header = new TextBlock
        {
            Text = "管理远程仓库（origin 等）。修改会立即写入 .git/config。",
            Margin = new Thickness(12),
            Opacity = 0.8,
            TextWrapping = TextWrapping.Wrap
        };
        DockPanel.SetDock(header, Dock.Top);
        dock.Children.Add(header);

        // 底部按钮区
        var btnPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(8)
        };
        DockPanel.SetDock(btnPanel, Dock.Bottom);
        dock.Children.Add(btnPanel);

        var btnAdd = MakeBtn("添加", AddRemote_Click, isPrimary: true);
        var btnRemove = MakeBtn("删除", RemoveRemote_Click);
        var btnRename = MakeBtn("改名", RenameRemote_Click);
        var btnSetUrl = MakeBtn("改 URL", SetUrl_Click);
        var btnFetch = MakeBtn("Fetch", async (_, _) => await DoNetworkActionAsync("fetch"));
        var btnPush = MakeBtn("Push", async (_, _) => await DoNetworkActionAsync("push"));
        var btnClose = MakeBtn("关闭", (_, _) => Close());

        foreach (var b in new[] { btnAdd, btnRemove, btnRename, btnSetUrl, btnFetch, btnPush, btnClose })
        {
            b.Margin = new Thickness(4, 0, 0, 0);
            btnPanel.Children.Add(b);
        }

        // 状态文本
        var statusTb = new TextBlock
        {
            Margin = new Thickness(12, 0, 12, 4),
            Opacity = 0.7,
            FontSize = 11
        };
        statusTb.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Status)) { Source = this });
        DockPanel.SetDock(statusTb, Dock.Bottom);
        dock.Children.Add(statusTb);

        // 列表
        var lb = new ListBox
        {
            Margin = new Thickness(8, 0, 8, 0),
            Background = System.Windows.Media.Brushes.Transparent,
            BorderThickness = new Thickness(0)
        };
        lb.SetBinding(ItemsControl.ItemsSourceProperty,
            new System.Windows.Data.Binding(nameof(Remotes)) { Source = this });
        lb.SetBinding(Selector.SelectedItemProperty,
            new System.Windows.Data.Binding(nameof(SelectedRemote)) { Source = this, Mode = System.Windows.Data.BindingMode.TwoWay });

        var template = new DataTemplate();
        var factory = new FrameworkElementFactory(typeof(Grid));
        var col1 = new FrameworkElementFactory(typeof(TextBlock));
        col1.SetValue(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(RemoteInfo.Name)));
        col1.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        col1.SetValue(Grid.ColumnProperty, 0);
        var col2 = new FrameworkElementFactory(typeof(TextBlock));
        col2.SetValue(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(RemoteInfo.Url)));
        col2.SetValue(TextBlock.OpacityProperty, 0.7);
        col2.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        col2.SetValue(Grid.ColumnProperty, 1);
        col2.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 0, 0, 0));

        var cols = new FrameworkElementFactory(typeof(ColumnDefinition));
        cols.SetValue(ColumnDefinition.WidthProperty, new GridLength(80));
        var cols2 = new FrameworkElementFactory(typeof(ColumnDefinition));
        cols2.SetValue(ColumnDefinition.WidthProperty, new GridLength(1, GridUnitType.Star));
        factory.AppendChild(cols);
        factory.AppendChild(cols2);
        factory.AppendChild(col1);
        factory.AppendChild(col2);
        template.VisualTree = factory;
        lb.ItemTemplate = template;

        dock.Children.Add(lb);

        Content = dock;
    }

    private WpfButton MakeBtn(string text, RoutedEventHandler handler, bool isPrimary = false)
    {
        var b = new WpfButton
        {
            Content = text,
            Width = 64,
            Height = 30,
            Padding = new Thickness(4)
        };
        if (isPrimary) b.FontWeight = FontWeights.SemiBold;
        b.Click += handler;
        return b;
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
            Status = $"加载失败：{ex.Message}";
        }
    }

    private void AddRemote_Click(object sender, RoutedEventArgs e)
    {
        var name = _dialogs.Prompt("远程名称（如 origin）：", "origin");
        if (string.IsNullOrWhiteSpace(name)) return;
        var url = _dialogs.Prompt("远程 URL（如 https://github.com/user/repo.git）：");
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            _git.AddRemote(name.Trim(), url.Trim());
            Status = $"已添加远程：{name}";
            Reload();
        }
        catch (Exception ex) { Status = $"添加失败：{ex.Message}"; }
    }

    private void RemoveRemote_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedRemote is null) return;
        if (!_dialogs.ConfirmDanger($"确认删除远程 {SelectedRemote.Name}？相关 fetch/push 配置将一并移除。")) return;
        try
        {
            _git.RemoveRemote(SelectedRemote.Name);
            Status = $"已删除远程：{SelectedRemote.Name}";
            Reload();
        }
        catch (Exception ex) { Status = $"删除失败：{ex.Message}"; }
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
        catch (Exception ex) { Status = $"重命名失败：{ex.Message}"; }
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
        catch (Exception ex) { Status = $"修改失败：{ex.Message}"; }
    }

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
            Status = $"{action} 失败：{ex.Message}";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}
