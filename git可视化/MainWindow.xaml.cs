using System.Windows;
using GitVisualizer.ViewModels;

namespace GitVisualizer;

public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
{
    public MainWindow(MainViewModel vm)
    {
        DataContext = vm;
        InitializeComponent();
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.MessageBox.Show(
            "Git 可视化程序\nWPF + Wpf.Ui 4.3.0 + LibGit2Sharp\n迭代 2：仓库管理 · 状态暂存 · 提交 · 分支 · 历史图 · Diff · 远程协作 · GitHub 集成",
            "关于",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }
}
