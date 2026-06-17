using System.Windows;
using System.Windows.Controls;

namespace GitVisualizer.Services;

public sealed class IdentityDialogWindow : Window
{
    public string UserName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;

    public IdentityDialogWindow(string defaultName, string defaultEmail)
    {
        Title = "提交身份";
        Width = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        // 高度根据内容自适应：避免固定高度下控件被截断或与按钮重叠
        SizeToContent = SizeToContent.Height;

        var nameLabel = new TextBlock { Text = "姓名 (user.name)", Margin = new Thickness(16, 16, 16, 2) };
        var nameBox = new TextBox { Text = defaultName, Margin = new Thickness(16, 4, 16, 12), FontSize = 14 };

        var emailLabel = new TextBlock { Text = "邮箱 (user.email)", Margin = new Thickness(16, 0, 16, 2) };
        var emailBox = new TextBox { Text = defaultEmail, Margin = new Thickness(16, 4, 16, 12), FontSize = 14 };

        var okBtn = new Button
        {
            Content = "确定",
            Width = 80,
            Height = 32,
            IsDefault = true
        };
        okBtn.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(nameBox.Text) || string.IsNullOrWhiteSpace(emailBox.Text))
            {
                MessageBox.Show("姓名和邮箱都不能为空。", "提示");
                return;
            }
            UserName = nameBox.Text.Trim();
            Email = emailBox.Text.Trim();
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
        content.Children.Add(nameLabel);
        content.Children.Add(nameBox);
        content.Children.Add(emailLabel);
        content.Children.Add(emailBox);
        dock.Children.Add(content);

        Content = dock;

        Loaded += (_, _) => nameBox.Focus();
    }
}
