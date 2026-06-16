using System.Windows;
using System.Windows.Input;
using UserControl = System.Windows.Controls.UserControl;

namespace GitVisualizer.Views;

public partial class HistoryView : UserControl
{
    public HistoryView() => InitializeComponent();

    private void HistoryScroll_ScrollChanged(object sender, System.Windows.Controls.ScrollChangedEventArgs e)
    {
        GraphHost.VerticalOffset = e.VerticalOffset;
    }

    private void Filter_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is ViewModels.HistoryViewModel vm)
        {
            vm.ApplyFilterCommand.Execute(null);
        }
    }
}
