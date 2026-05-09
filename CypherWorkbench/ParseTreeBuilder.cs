using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using CypherParser;
using CypherParser.Generated;

namespace CypherWorkbench;

/// <summary>
/// Converts an ANTLR parse tree into a hierarchy of <see cref="ParseTreeNode"/> for display.
/// </summary>
public static class ParseTreeBuilder
{
    public static ParseTreeNode Build(ParseResult result)
    {
        var root = BuildNode(result.Tree, result.Parser);

        // Append error nodes at the top level
        foreach (var error in result.Errors)
        {
            root.Children.Add(new ParseTreeNode
            {
                RuleName = "ERROR",
                DisplayText = error.Message,
                LocationText = $"[Ln {error.Line}, Col {error.Column}]",
                Kind = ParseTreeNodeKind.Error,
                Line = error.Line,
                Column = error.Column,
                StartIndex = error.OffendingToken?.StartIndex ?? -1,
                StopIndex = error.OffendingToken?.StopIndex ?? -1,
            });
        }

        return root;
    }

    private static ParseTreeNode BuildNode(IParseTree tree, Parser parser)
    {
        if (tree is ParserRuleContext ctx)
            return BuildRuleNode(ctx, parser);

        if (tree is ITerminalNode terminal)
            return BuildTerminalNode(terminal, parser);

        // Fallback for ErrorNode or other types
        return new ParseTreeNode
        {
            RuleName = "?",
            DisplayText = tree.GetText(),
            Kind = ParseTreeNodeKind.Error,
        };
    }

    private static ParseTreeNode BuildRuleNode(ParserRuleContext ctx, Parser parser)
    {
        string ruleName = parser.RuleNames[ctx.RuleIndex];
        int childCount = ctx.ChildCount;

        var startToken = ctx.Start;
        var stopToken = ctx.Stop;

        string span = "";
        string endInfo = "";
        if (startToken != null && stopToken != null)
        {
            int charCount = stopToken.StopIndex - startToken.StartIndex + 1;
            endInfo = $" → [Ln {stopToken.Line}, Col {stopToken.Column + 1 + stopToken.Text.Length}]";
            span = $"  ({charCount} chars)";
        }

        var node = new ParseTreeNode
        {
            RuleName = ruleName,
            DisplayText = ruleName,
            Kind = ParseTreeNodeKind.Rule,
            Line = startToken?.Line ?? 0,
            Column = (startToken?.Column ?? 0) + 1,
            StartIndex = startToken?.StartIndex ?? -1,
            StopIndex = stopToken?.StopIndex ?? -1,
            LocationText = startToken != null
                ? $"[Ln {startToken.Line}, Col {startToken.Column + 1}]{endInfo}{span}  ({childCount} children)"
                : "",
        };

        for (int i = 0; i < childCount; i++)
            node.Children.Add(BuildNode(ctx.GetChild(i), parser));

        return node;
    }

    private static ParseTreeNode BuildTerminalNode(ITerminalNode terminal, Parser parser)
    {
        var token = terminal.Symbol;
        string tokenTypeName = token.Type >= 0
            ? parser.Vocabulary.GetSymbolicName(token.Type) ?? token.Type.ToString()
            : "EOF";

        string displayText = token.Type == TokenConstants.EOF
            ? "<EOF>"
            : $"{tokenTypeName}: {Escape(token.Text)}";

        int channel = token.Channel;
        string channelInfo = channel switch
        {
            0 => "",
            1 => "  [HIDDEN]",
            2 => "  [COMMENTS]",
            _ => $"  [ch:{channel}]"
        };

        return new ParseTreeNode
        {
            RuleName = tokenTypeName,
            DisplayText = displayText,
            TokenType = tokenTypeName,
            Kind = terminal is IErrorNode ? ParseTreeNodeKind.Error : ParseTreeNodeKind.Token,
            Line = token.Line,
            Column = token.Column + 1,
            StartIndex = token.StartIndex,
            StopIndex = token.StopIndex,
            LocationText = token.Type == TokenConstants.EOF
                ? ""
                : $"[Ln {token.Line}, Col {token.Column + 1}]  idx {token.StartIndex}..{token.StopIndex}{channelInfo}",
        };
    }

    private static string Escape(string text)
    {
        if (text.Length > 40) text = text[..40] + "…";
        return text
            .Replace("\n", "\\n")
            .Replace("\r", "\\r")
            .Replace("\t", "\\t");
    }
}
