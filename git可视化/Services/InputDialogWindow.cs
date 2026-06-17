using System.Windows;
using System.Windows.Controls;

namespace GitVisualizer.Services;

public sealed class InputDialogWindow : Window
{
    public string Value { get; private set; } = string.Empty;

    public InputDialogWindow(string title, string prompt, string defaultValue)
    {
        Title = title;
        Width = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        // 高度根据内容自适应：避免固定高度下控件被截断或与按钮重叠
        SizeToContent = SizeToContent.Height;

        var label = new TextBlock
        {
            Text = prompt,
            Margin = new Thickness(16, 16, 16, 4)
        };

        var tb = new TextBox
        {
            Text = defaultValue,
            Margin = new Thickness(16, 4, 16, 12),
            VerticalContentAlignment = VerticalAlignment.Center,
            FontSize = 14
        };

        var okBtn = new Button
        {
            Content = "确定",
            Width = 80,
            Height = 32,
            IsDefault = true
        };
        okBtn.Click += (_, _) =>
        {
            Value = tb.Text;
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
        content.Children.Add(label);
        content.Children.Add(tb);
        dock.Children.Add(content);

        Content = dock;

        Loaded += (_, _) => { tb.SelectAll(); tb.Focus(); };
    }
}
