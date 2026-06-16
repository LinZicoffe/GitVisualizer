using System.Windows;
using Grid = System.Windows.Controls.Grid;

namespace GitVisualizer.Services;

public sealed class InputDialogWindow : Window
{
    public string Value { get; private set; } = string.Empty;

    public InputDialogWindow(string title, string prompt, string defaultValue)
    {
        Title = title;
        Width = 420;
        Height = 200;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;

        var tb = new System.Windows.Controls.TextBox
        {
            Text = defaultValue,
            Margin = new Thickness(16, 36, 16, 8),
            VerticalContentAlignment = VerticalAlignment.Center,
            FontSize = 14
        };
        tb.SelectAll();
        tb.Focus();

        var label = new System.Windows.Controls.TextBlock
        {
            Text = prompt,
            Margin = new Thickness(16, 12, 16, 0)
        };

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
            Value = tb.Text;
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

        var grid = new Grid();
        grid.Children.Add(label);
        grid.Children.Add(tb);
        grid.Children.Add(okBtn);
        grid.Children.Add(cancelBtn);
        Content = grid;

        Loaded += (_, _) => tb.Focus();
    }
}
