using System.Windows;

namespace CypherWorkbench;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        AutoExpandCheckBox.IsChecked = AppSettings.Instance.AutoExpandTree;
        SyncEditorToTreeCheckBox.IsChecked = AppSettings.Instance.SyncEditorToTree;
    }

    private void OK_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.Instance.AutoExpandTree = AutoExpandCheckBox.IsChecked == true;
        AppSettings.Instance.SyncEditorToTree = SyncEditorToTreeCheckBox.IsChecked == true;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
