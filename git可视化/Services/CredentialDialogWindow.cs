using System.Windows;
using System.Windows.Controls;
using Grid = System.Windows.Controls.Grid;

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
        Height = 260;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;

        var info = new TextBlock
        {
            Text = $"请输入访问 {host} 的凭据。\nGitHub 需使用 Personal Access Token（非账号密码）。",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(16, 12, 16, 4),
            Opacity = 0.8
        };

        var userLabel = new TextBlock { Text = "用户名 (Username)", Margin = new Thickness(16, 8, 16, 2) };
        _userBox = new TextBox { Text = defaultUsername, Margin = new Thickness(16, 24, 16, 8), FontSize = 14 };

        var tokenLabel = new TextBlock { Text = "访问令牌 (Token)", Margin = new Thickness(16, 4, 16, 2) };
        _tokenBox = new PasswordBox { Margin = new Thickness(16, 24, 16, 8), FontSize = 14 };

        var okBtn = new Button
        {
            Content = "确定",
            Width = 80,
            Height = 32,
            Margin = new Thickness(0, 0, 12, 12),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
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
            Margin = new Thickness(0, 0, 96, 12),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsCancel = true
        };

        var grid = new Grid();
        grid.Children.Add(info);
        grid.Children.Add(userLabel);
        grid.Children.Add(_userBox);
        grid.Children.Add(tokenLabel);
        grid.Children.Add(_tokenBox);
        grid.Children.Add(okBtn);
        grid.Children.Add(cancelBtn);
        Content = grid;

        Loaded += (_, _) => _userBox.Focus();
    }
}
