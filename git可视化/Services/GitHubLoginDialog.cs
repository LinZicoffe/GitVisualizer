using System.Windows;
using System.Windows.Controls;

namespace GitVisualizer.Services;

/// <summary>
/// GitHub PAT 登录对话框。PasswordBox 隐藏 token 输入。
/// 用户需在 https://github.com/settings/tokens 生成带 repo 权限的 Token。
/// </summary>
public sealed class GitHubLoginDialog : Window
{
    public string Token { get; private set; } = string.Empty;

    private readonly PasswordBox _tokenBox;

    public GitHubLoginDialog()
    {
        Title = "GitHub 登录";
        Width = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        // 高度根据内容自适应，避免固定高度下控件被截断或重叠
        SizeToContent = SizeToContent.Height;

        var info = new TextBlock
        {
            Text = "请粘贴 GitHub Personal Access Token（需 repo 权限）。\n" +
                   "Token 仅在本次会话内存中保存，退出程序即清除。",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(16, 16, 16, 4),
            Opacity = 0.85
        };

        var link = new TextBlock
        {
            Margin = new Thickness(16, 4, 16, 8),
            Opacity = 0.6,
            FontSize = 11
        };
        var linkBtn = new HyperlinkHelper();
        linkBtn.Url = "https://github.com/settings/tokens";
        linkBtn.Text = "→ 前往 GitHub 生成 Token";
        link.Inlines.Add(linkBtn.Hyperlink);

        var label = new TextBlock
        {
            Text = "Personal Access Token",
            Margin = new Thickness(16, 8, 16, 2)
        };
        _tokenBox = new PasswordBox
        {
            Margin = new Thickness(16, 4, 16, 12),
            FontSize = 14
        };

        var okBtn = new Button
        {
            Content = "验证并登录",
            Width = 110,
            Height = 32,
            IsDefault = true
        };
        okBtn.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_tokenBox.Password))
            {
                MessageBox.Show("Token 不能为空。", "提示");
                return;
            }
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

        // 用 DockPanel：按钮区固定在底部，主内容垂直流式排列（不重叠）
        var dock = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(buttonRow, Dock.Bottom);
        dock.Children.Add(buttonRow);

        var content = new StackPanel();
        content.Children.Add(info);
        content.Children.Add(link);
        content.Children.Add(label);
        content.Children.Add(_tokenBox);
        dock.Children.Add(content);

        Content = dock;

        Loaded += (_, _) => _tokenBox.Focus();
    }
}

/// <summary>构造可点击超链接的小工具。</summary>
internal sealed class HyperlinkHelper
{
    public string Url { get; set; } = "";
    public string Text { get; set; } = "";
    public System.Windows.Documents.Hyperlink Hyperlink
    {
        get
        {
            var run = new System.Windows.Documents.Run(Text);
            var hl = new System.Windows.Documents.Hyperlink(run);
            hl.NavigateUri = new Uri(Url);
            hl.RequestNavigate += (_, e) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); }
                catch { /* 忽略打开失败 */ }
            };
            return hl;
        }
    }
}
