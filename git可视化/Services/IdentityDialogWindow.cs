using System.Windows;

namespace GitVisualizer.Services;

public sealed class IdentityDialogWindow : Window
{
    public string UserName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;

    public IdentityDialogWindow(string defaultName, string defaultEmail)
    {
        Title = "提交身份";
        Width = 440;
        Height = 240;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;

        var nameLabel = new System.Windows.Controls.TextBlock { Text = "姓名 (user.name)", Margin = new Thickness(16, 16, 16, 2) };
        var nameBox = new System.Windows.Controls.TextBox { Text = defaultName, Margin = new Thickness(16, 24, 16, 8), FontSize = 14 };

        var emailLabel = new System.Windows.Controls.TextBlock { Text = "邮箱 (user.email)", Margin = new Thickness(16, 8, 16, 2) };
        var emailBox = new System.Windows.Controls.TextBox { Text = defaultEmail, Margin = new Thickness(16, 24, 16, 8), FontSize = 14 };

        var okBtn = new System.Windows.Controls.Button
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
            if (string.IsNullOrWhiteSpace(nameBox.Text) || string.IsNullOrWhiteSpace(emailBox.Text))
            {
                MessageBox.Show("姓名和邮箱都不能为空。", "提示");
                return;
            }
            UserName = nameBox.Text.Trim();
            Email = emailBox.Text.Trim();
            DialogResult = true;
        };

        var cancelBtn = new System.Windows.Controls.Button
        {
            Content = "取消",
            Width = 80,
            Height = 32,
            Margin = new Thickness(0, 0, 96, 12),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsCancel = true
        };

        var grid = new System.Windows.Controls.Grid();
        grid.Children.Add(nameLabel);
        grid.Children.Add(nameBox);
        grid.Children.Add(emailLabel);
        grid.Children.Add(emailBox);
        grid.Children.Add(okBtn);
        grid.Children.Add(cancelBtn);
        Content = grid;
    }
}

