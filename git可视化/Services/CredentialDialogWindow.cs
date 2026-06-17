using System.Windows;
using System.Windows.Controls;

namespace GitVisualizer.Services;

/// <summary>
/// HTTPS 凭据输入对话框。
/// 用于 fetch/push 前收集 GitHub Personal Access Token。
/// </summary>
public sealed class CredentialDialogWindow : Window
{
    public string UserName { get; private set; } = string.Empty;
    public string Token { get; private set; } = string.Empty;

    private readonly TextBox _userBox;
    private readonly PasswordBox _tokenBox;

    public CredentialDialogWindow(string host, string defaultUsername = "")
    {
        Title = "远程凭据";
        Width = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        // 高度根据内容自适应：info 文本含 {host} 且 TextWrapping=Wrap，
        // host 较长折行会增高该区域，固定高度下会与下方控件纵向重叠。
        SizeToContent = SizeToContent.Height;

        var info = new TextBlock
        {
            Text = $"请输入访问 {host} 的凭据。\nGitHub 需使用 Personal Access Token（非账号密码）。",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(16, 16, 16, 4),
            Opacity = 0.8
        };

        var userLabel = new TextBlock { Text = "用户名 (Username)", Margin = new Thickness(16, 0, 16, 2) };
        _userBox = new TextBox { Text = defaultUsername, Margin = new Thickness(16, 4, 16, 12), FontSize = 14 };

        var tokenLabel = new TextBlock { Text = "访问令牌 (Token)", Margin = new Thickness(16, 0, 16, 2) };
        _tokenBox = new PasswordBox { Margin = new Thickness(16, 4, 16, 12), FontSize = 14 };

        var okBtn = new Button
        {
            Content = "确定",
            Width = 80,
            Height = 32,
            IsDefault = true
        };
        okBtn.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_userBox.Text) || string.IsNullOrWhiteSpace(_tokenBox.Password))
            {
                MessageBox.Show("用户名和令牌都不能为空。", "提示");
                return;
            }
            UserName = _userBox.Text.Trim();
            Token = _tokenBox.Password.Trim();
            DialogResult = true;
        };

        var cancelBtn = new Button
        {
            Content = "取消",
            Width = 80,
            Height = 32,
            IsCancel = true
        };

        // 按钮区：右对齐水平排列，停靠在底部
        var buttonRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16, 0, 16, 16)
        };
        cancelBtn.Margin = new Thickness(0, 0, 8, 0);
        buttonRow.Children.Add(cancelBtn);
        buttonRow.Children.Add(okBtn);

        // DockPanel：按钮区固定底部，主内容垂直流式排列（不重叠）
        var dock = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(buttonRow, Dock.Bottom);
        dock.Children.Add(buttonRow);

        var content = new StackPanel();
        content.Children.Add(info);
        content.Children.Add(userLabel);
        content.Children.Add(_userBox);
        content.Children.Add(tokenLabel);
        content.Children.Add(_tokenBox);
        dock.Children.Add(content);

        Content = dock;

        Loaded += (_, _) => _userBox.Focus();
    }
}
