using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;

namespace CypherWorkbench;

public partial class CompletionPopup : UserControl
{
    private readonly ObservableCollection<CompletionItem> _items = new();

    public event EventHandler<CompletionItem>? ItemSelected;

    public CompletionPopup()
    {
        InitializeComponent();
        CompletionList.ItemsSource = _items;
    }

    public bool IsOpen => Visibility == Visibility.Visible;

    public void Show(List<CompletionItem> items, Point position)
    {
        _items.Clear();
        if (items.Count == 0)
        {
            Hide();
            return;
        }

        foreach (var item in items)
            _items.Add(item);

        Margin = new Thickness(position.X, position.Y, 0, 0);
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        Visibility = Visibility.Visible;

        if (_items.Count > 0)
            CompletionList.SelectedIndex = 0;
    }

    public void Hide()
    {
        Visibility = Visibility.Collapsed;
        _items.Clear();
    }

    public void MoveSelection(int delta)
    {
        if (_items.Count == 0) return;
        int newIndex = CompletionList.SelectedIndex + delta;
        newIndex = Math.Max(0, Math.Min(_items.Count - 1, newIndex));
        CompletionList.SelectedIndex = newIndex;
        CompletionList.ScrollIntoView(CompletionList.SelectedItem);
    }

    public void AcceptSelected()
    {
        if (CompletionList.SelectedItem is CompletionItem item)
        {
            Hide();
            ItemSelected?.Invoke(this, item);
        }
    }

    /// <summary>Filter the current items by prefix.</summary>
    public void Filter(List<CompletionItem> items)
    {
        _items.Clear();
        foreach (var item in items)
            _items.Add(item);

        if (_items.Count == 0)
        {
            Hide();
            return;
        }

        if (_items.Count > 0)
            CompletionList.SelectedIndex = 0;
    }

    private void CompletionList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Could show extra detail here in the future
    }
}
