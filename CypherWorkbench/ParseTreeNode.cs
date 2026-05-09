using System.Collections.ObjectModel;

namespace CypherWorkbench;

public enum ParseTreeNodeKind
{
    Rule,
    Token,
    Error
}

/// <summary>
/// View model for a single node in the parse tree display.
/// </summary>
public class ParseTreeNode
{
    public string RuleName { get; set; } = string.Empty;
    public string DisplayText { get; set; } = string.Empty;
    public string LocationText { get; set; } = string.Empty;
    public string TokenType { get; set; } = string.Empty;
    public ParseTreeNodeKind Kind { get; set; }
    public int StartIndex { get; set; } = -1;
    public int StopIndex { get; set; } = -1;
    public int Line { get; set; }
    public int Column { get; set; }

    /// <summary>Icon hint for the converter (same as Kind but kept for binding).</summary>
    public ParseTreeNodeKind Icon => Kind;

    public ObservableCollection<ParseTreeNode> Children { get; } = new();
}
