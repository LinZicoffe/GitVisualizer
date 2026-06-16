using System.Windows.Controls;
using UserControl = System.Windows.Controls.UserControl;
using GitVisualizer.ViewModels;

namespace GitVisualizer.Views;

public partial class CommitDetailView : UserControl
{
    public CommitDetailView() => InitializeComponent();

    private void FileList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is CommitDetailViewModel vm && FileList.SelectedItem is Models.DiffEntryModel entry)
        {
            vm.SelectFile(entry);
        }
    }
}
