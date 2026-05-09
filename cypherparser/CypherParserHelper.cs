using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using CypherParser.Generated;

namespace CypherParser;

/// <summary>
/// Convenience wrapper for parsing Cypher queries.
/// </summary>
public static class CypherParserHelper
{
    /// <summary>
    /// Parses a Cypher query string and returns the parse tree root.
    /// </summary>
    public static ParseResult Parse(string input)
    {
        var inputStream = new AntlrInputStream(input);
        var lexer = new Generated.CypherLexer(inputStream);
        var tokenStream = new CommonTokenStream(lexer);
        var parser = new Generated.CypherParser(tokenStream);

        var errorListener = new CollectingErrorListener();
        parser.RemoveErrorListeners();
        parser.AddErrorListener(errorListener);
        lexer.RemoveErrorListeners();
        lexer.AddErrorListener(errorListener);

        var tree = parser.script();

        return new ParseResult(tree, tokenStream, parser, errorListener.Errors);
    }
}

/// <summary>
/// Result of parsing a Cypher query, including the tree, tokens, and any errors.
/// </summary>
public class ParseResult
{
    public IParseTree Tree { get; }
    public CommonTokenStream TokenStream { get; }
    public Parser Parser { get; }
    public IReadOnlyList<SyntaxError> Errors { get; }
    public bool HasErrors => Errors.Count > 0;

    public ParseResult(IParseTree tree, CommonTokenStream tokenStream, Parser parser, IReadOnlyList<SyntaxError> errors)
    {
        Tree = tree;
        TokenStream = tokenStream;
        Parser = parser;
        Errors = errors;
    }
}

/// <summary>
/// Represents a syntax error found during parsing.
/// </summary>
public class SyntaxError
{
    public int Line { get; }
    public int Column { get; }
    public string Message { get; }
    public IToken? OffendingToken { get; }

    public SyntaxError(int line, int column, string message, IToken? offendingToken)
    {
        Line = line;
        Column = column;
        Message = message;
        OffendingToken = offendingToken;
    }

    public override string ToString() => $"Line {Line}:{Column} - {Message}";
}

internal class CollectingErrorListener : IAntlrErrorListener<int>, IAntlrErrorListener<IToken>
{
    private readonly List<SyntaxError> _errors = new();
    public IReadOnlyList<SyntaxError> Errors => _errors;

    public void SyntaxError(TextWriter output, IRecognizer recognizer, int offendingSymbol, int line,
        int charPositionInLine, string msg, RecognitionException e)
    {
        _errors.Add(new SyntaxError(line, charPositionInLine, msg, null));
    }

    public void SyntaxError(TextWriter output, IRecognizer recognizer, IToken offendingSymbol, int line,
        int charPositionInLine, string msg, RecognitionException e)
    {
        _errors.Add(new SyntaxError(line, charPositionInLine, msg, offendingSymbol));
    }
}
