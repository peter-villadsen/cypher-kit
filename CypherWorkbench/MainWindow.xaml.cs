using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace CypherWorkbench;

public partial class MainWindow : Window
{
    private string? _currentFilePath;
    private readonly DispatcherTimer _parseTimer;
    private ParseTreeNode? _currentRoot;
    private bool _suppressSyncToTree;
    private bool _treeSelectionFromEditor;
    private GraphSchema _schema = GraphSchema.CreateDefault();
    private CompletionProvider _completionProvider;
    private int _completionStartOffset = -1;

    private static readonly Style ExpandedStyle;
    private static readonly Style DefaultStyle;

    static MainWindow()
    {
        ExpandedStyle = new Style(typeof(TreeViewItem));
        ExpandedStyle.Setters.Add(new Setter(TreeViewItem.IsExpandedProperty, true));
        ExpandedStyle.Seal();

        DefaultStyle = new Style(typeof(TreeViewItem));
        DefaultStyle.Seal();
    }

    public MainWindow()
    {
        _completionProvider = new CompletionProvider(_schema);
        InitializeComponent();

        _parseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _parseTimer.Tick += (_, _) =>
        {
            _parseTimer.Stop();
            UpdateParseTree();
        };

        CompletionPopupControl.ItemSelected += CompletionPopup_ItemSelected;

        Loaded += (_, _) =>
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, UpdateParseTree);
        };
    }

    private void UpdateParseTree()
    {
        try
        {
            var input = EditorTextBox.Text;
            var result = CypherParser.CypherParserHelper.Parse(input);

            _currentRoot = ParseTreeBuilder.Build(result);

            ParseTreeView.ItemContainerStyle = AppSettings.Instance.AutoExpandTree
                ? ExpandedStyle : DefaultStyle;

            ParseTreeView.ItemsSource = new[] { _currentRoot };

            if (result.HasErrors)
            {
                ErrorExpander.Visibility = Visibility.Visible;
                ErrorExpander.IsExpanded = true;
                ErrorListBox.ItemsSource = result.Errors.Select(e => e.ToString()).ToList();
                ErrorCountText.Text = $"{result.Errors.Count} error(s)";
                StatusText.Text = "Parse errors detected";
                ParseStatusIndicator.Fill = Brushes.Red;
            }
            else
            {
                ErrorExpander.Visibility = Visibility.Collapsed;
                ErrorListBox.ItemsSource = null;
                ErrorCountText.Text = "0 errors";
                StatusText.Text = "Parsed successfully";
                ParseStatusIndicator.Fill = Brushes.Green;
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Error: {ex.Message}";
        }
    }

    // --- Editor events ---

    private void EditorTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_parseTimer == null) return;
        _parseTimer.Stop();
        _parseTimer.Start();

        // Update completion filter as user types
        if (CompletionPopupControl != null && CompletionPopupControl.IsOpen)
            UpdateCompletionFilter();

        // Auto-trigger completion after typing a dot or colon
        if (CompletionPopupControl != null && !CompletionPopupControl.IsOpen)
        {
            int offset = EditorTextBox.CaretIndex;
            if (offset > 0)
            {
                char lastChar = EditorTextBox.Text[offset - 1];
                if (lastChar == '.' || lastChar == ':')
                    TriggerCompletion();
            }
        }
    }

    private void EditorTextBox_SelectionChanged(object sender, RoutedEventArgs e)
    {
        var text = EditorTextBox.Text;
        var caretIndex = EditorTextBox.CaretIndex;
        int line = 1, col = 1;
        for (int i = 0; i < caretIndex && i < text.Length; i++)
        {
            if (text[i] == '\n') { line++; col = 1; }
            else col++;
        }
        CursorPositionText.Text = $"Ln {line}, Col {col}";

        // Sync editor caret to nearest tree node
        if (!_suppressSyncToTree && AppSettings.Instance.SyncEditorToTree && _currentRoot != null)
        {
            var best = FindDeepestNodeAtOffset(_currentRoot, caretIndex);
            if (best != null)
            {
                _treeSelectionFromEditor = true;
                SelectTreeNode(ParseTreeView, best);
                _treeSelectionFromEditor = false;
            }
        }
    }

    // --- Parse tree selection: highlight source ---

    private void ParseTreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        // Only select text in the editor when the user clicked the tree directly.
        // If the editor already has focus, the user is typing — don't interfere.
        if (_treeSelectionFromEditor) return;
        if (EditorTextBox.IsKeyboardFocused) return;

        if (e.NewValue is ParseTreeNode node && node.StartIndex >= 0 && node.StopIndex >= 0)
        {
            int selectStart = Math.Max(0, node.StartIndex);
            int selectLength = Math.Max(0, node.StopIndex - node.StartIndex + 1);
            if (selectStart + selectLength <= EditorTextBox.Text.Length)
            {
                _suppressSyncToTree = true;
                // Defer focus+select so we don't fight the tree's click focus
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
                {
                    try
                    {
                        EditorTextBox.Focus();
                        EditorTextBox.Select(selectStart, selectLength);
                    }
                    finally
                    {
                        _suppressSyncToTree = false;
                    }
                });
            }
        }
    }

    // --- Find deepest tree node covering a given offset ---

    private static ParseTreeNode? FindDeepestNodeAtOffset(ParseTreeNode node, int offset)
    {
        if (node.StartIndex >= 0 && node.StopIndex >= 0)
        {
            if (offset < node.StartIndex || offset > node.StopIndex)
                return null;
        }

        // Search children depth-first for the most specific (deepest) match
        foreach (var child in node.Children)
        {
            var found = FindDeepestNodeAtOffset(child, offset);
            if (found != null)
                return found;
        }

        // If no child matched but this node covers the offset, return this node
        if (node.StartIndex >= 0 && node.StopIndex >= 0 &&
            offset >= node.StartIndex && offset <= node.StopIndex)
            return node;

        return null;
    }

    // --- Select a specific ParseTreeNode in the TreeView ---

    private static void SelectTreeNode(TreeView treeView, ParseTreeNode target)
    {
        // Build path from root to target
        if (treeView.ItemsSource == null) return;
        foreach (var rootItem in treeView.Items)
        {
            if (rootItem is ParseTreeNode rootNode)
            {
                var path = new List<ParseTreeNode>();
                if (FindPath(rootNode, target, path))
                {
                    ExpandAndSelect(treeView, path, 0);
                    return;
                }
            }
        }
    }

    private static bool FindPath(ParseTreeNode current, ParseTreeNode target, List<ParseTreeNode> path)
    {
        path.Add(current);
        if (ReferenceEquals(current, target))
            return true;

        foreach (var child in current.Children)
        {
            if (FindPath(child, target, path))
                return true;
        }

        path.RemoveAt(path.Count - 1);
        return false;
    }

    private static void ExpandAndSelect(ItemsControl container, List<ParseTreeNode> path, int index)
    {
        if (index >= path.Count) return;
        var node = path[index];

        if (container.ItemContainerGenerator.ContainerFromItem(node) is TreeViewItem tvi)
        {
            if (index == path.Count - 1)
            {
                tvi.IsSelected = true;
                tvi.BringIntoView();
            }
            else
            {
                tvi.IsExpanded = true;
                tvi.UpdateLayout();
                ExpandAndSelect(tvi, path, index + 1);
            }
        }
    }

    // --- Error list double-click: navigate to error ---

    private void ErrorListBox_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (ErrorListBox.SelectedItem is string errorText)
        {
            // Parse "Line X:Y - message"
            var parts = errorText.Split(' ', ':');
            if (parts.Length >= 3 && int.TryParse(parts[1], out int line) && int.TryParse(parts[2], out int col))
            {
                NavigateToLineCol(line, col);
            }
        }
    }

    private void NavigateToLineCol(int line, int col)
    {
        var text = EditorTextBox.Text;
        int currentLine = 1, idx = 0;
        while (idx < text.Length && currentLine < line)
        {
            if (text[idx] == '\n') currentLine++;
            idx++;
        }
        int pos = Math.Min(idx + col, text.Length);
        EditorTextBox.Focus();
        EditorTextBox.CaretIndex = pos;
    }

    // --- File menu ---

    private void New_Click(object sender, RoutedEventArgs e)
    {
        EditorTextBox.Text = string.Empty;
        _currentFilePath = null;
        Title = "Cypher Workbench";
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Cypher files (*.cypher;*.cql)|*.cypher;*.cql|All files (*.*)|*.*",
            DefaultExt = ".cypher"
        };
        if (dlg.ShowDialog() == true)
        {
            EditorTextBox.Text = File.ReadAllText(dlg.FileName);
            _currentFilePath = dlg.FileName;
            Title = $"Cypher Workbench - {Path.GetFileName(dlg.FileName)}";
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_currentFilePath != null)
            File.WriteAllText(_currentFilePath, EditorTextBox.Text);
        else
            SaveAs_Click(sender, e);
    }

    private void SaveAs_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "Cypher files (*.cypher)|*.cypher|CQL files (*.cql)|*.cql|All files (*.*)|*.*",
            DefaultExt = ".cypher"
        };
        if (dlg.ShowDialog() == true)
        {
            File.WriteAllText(dlg.FileName, EditorTextBox.Text);
            _currentFilePath = dlg.FileName;
            Title = $"Cypher Workbench - {Path.GetFileName(dlg.FileName)}";
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    // --- Tools menu ---

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SettingsWindow { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            UpdateParseTree();
        }
    }

    private void EditSchema_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SchemaEditorWindow(_schema) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.ResultSchema != null)
        {
            _schema = dlg.ResultSchema;
            _completionProvider = new CompletionProvider(_schema);
            StatusText.Text = "Schema updated";
        }
    }

    // --- Completion handling ---

    private void EditorTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (CompletionPopupControl.IsOpen)
        {
            switch (e.Key)
            {
                case Key.Down:
                    CompletionPopupControl.MoveSelection(1);
                    e.Handled = true;
                    return;
                case Key.Up:
                    CompletionPopupControl.MoveSelection(-1);
                    e.Handled = true;
                    return;
                case Key.Tab:
                    CompletionPopupControl.AcceptSelected();
                    e.Handled = true;
                    return;
                case Key.Enter:
                    CompletionPopupControl.AcceptSelected();
                    e.Handled = true;
                    return;
                case Key.Escape:
                    CompletionPopupControl.Hide();
                    _completionStartOffset = -1;
                    e.Handled = true;
                    return;
                case Key.Left:
                case Key.Right:
                case Key.Home:
                case Key.End:
                    // Navigation keys dismiss the popup
                    CompletionPopupControl.Hide();
                    _completionStartOffset = -1;
                    return;
            }
        }

        // Ctrl+Space triggers completion
        if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.Control)
        {
            TriggerCompletion();
            e.Handled = true;
        }
    }

    private void TriggerCompletion()
    {
        int offset = EditorTextBox.CaretIndex;
        var items = _completionProvider.GetCompletions(EditorTextBox.Text, offset);

        if (items.Count == 0)
        {
            CompletionPopupControl.Hide();
            return;
        }

        _completionStartOffset = GetWordStart(EditorTextBox.Text, offset);
        var caretRect = EditorTextBox.GetRectFromCharacterIndex(offset);
        var position = new Point(caretRect.X + EditorTextBox.Padding.Left,
                                 caretRect.Y + caretRect.Height + EditorTextBox.Padding.Top);

        CompletionPopupControl.Show(items, position);
    }

    private void CompletionPopup_ItemSelected(object? sender, CompletionItem item)
    {
        if (_completionStartOffset < 0) return;

        int offset = EditorTextBox.CaretIndex;
        int wordStart = _completionStartOffset;
        string textToInsert = item.Text;

        // Only replace the prefix the user typed, not the whole text
        int replaceLength = offset - wordStart;
        if (replaceLength < 0) replaceLength = 0;

        EditorTextBox.Select(wordStart, replaceLength);
        EditorTextBox.SelectedText = textToInsert;
        EditorTextBox.CaretIndex = wordStart + textToInsert.Length;
        _completionStartOffset = -1;
    }

    private void UpdateCompletionFilter()
    {
        if (!CompletionPopupControl.IsOpen) return;

        int offset = EditorTextBox.CaretIndex;

        // If cursor moved before completion start, dismiss
        if (offset < _completionStartOffset)
        {
            CompletionPopupControl.Hide();
            return;
        }

        var items = _completionProvider.GetCompletions(EditorTextBox.Text, offset);
        if (items.Count == 0)
            CompletionPopupControl.Hide();
        else
            CompletionPopupControl.Filter(items);
    }

    private static int GetWordStart(string text, int offset)
    {
        int pos = offset - 1;
        while (pos >= 0 && (char.IsLetterOrDigit(text[pos]) || text[pos] == '_'))
            pos--;
        return pos + 1;
    }
}