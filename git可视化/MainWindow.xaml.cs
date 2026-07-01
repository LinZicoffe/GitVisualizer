using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using GitVisualizer.ViewModels;

namespace GitVisualizer;

public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
{
    public MainWindow(MainViewModel vm)
    {
        DataContext = vm;
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        // DWMWA_USE_IMMERSIVE_DARK_MODE = 20（Win10 20H1+ / Win11）：
        // 通知 DWM 使用深色标题栏按钮，解决 Win10 下 Mica 暗色背景上按钮黑底黑字不可见的问题。
        int useDarkMode = 1;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDarkMode, sizeof(int));
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.MessageBox.Show(
            "Git 可视化程序\nWPF + Wpf.Ui 4.3.0 + LibGit2Sharp\n迭代 2：仓库管理 · 状态暂存 · 提交 · 分支 · 历史图 · Diff · 远程协作 · GitHub 集成",
            "关于",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}
