using Antlr4.Runtime;
using CypherParser;
using CypherParser.Generated;

namespace CypherWorkbench;

public enum CompletionKind
{
    Keyword,
    Label,
    RelationshipType,
    Property,
    Variable,
    Function
}

public class CompletionItem
{
    public string Text { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public CompletionKind Kind { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>
/// Determines what completions are available at a given cursor position.
/// </summary>
public class CompletionProvider
{
    private static readonly string[] CypherKeywords =
    {
        "MATCH", "OPTIONAL", "WHERE", "RETURN", "WITH", "CREATE", "MERGE",
        "DELETE", "DETACH", "SET", "REMOVE", "ORDER", "BY", "SKIP", "LIMIT",
        "UNION", "UNWIND", "AS", "DISTINCT", "CASE", "WHEN", "THEN", "ELSE", "END",
        "AND", "OR", "NOT", "XOR", "IN", "IS", "NULL", "TRUE", "FALSE",
        "STARTS", "ENDS", "CONTAINS", "EXISTS", "ALL", "ANY", "NONE", "SINGLE",
        "ON", "CALL", "YIELD", "ASC", "ASCENDING", "DESC", "DESCENDING"
    };

    private static readonly string[] CypherFunctions =
    {
        "count", "sum", "avg", "min", "max", "collect",
        "size", "length", "type", "id", "labels", "keys", "properties",
        "head", "last", "tail", "range", "reverse",
        "toInteger", "toFloat", "toString", "toBoolean",
        "trim", "ltrim", "rtrim", "replace", "substring", "split",
        "toLower", "toUpper", "left", "right",
        "abs", "ceil", "floor", "round", "sign", "rand",
        "coalesce", "timestamp", "date", "datetime", "duration"
    };

    private readonly GraphSchema _schema;
    private readonly CypherScopeAnalyzer _scopeAnalyzer = new();

    public CompletionProvider(GraphSchema schema)
    {
        _schema = schema;
    }

    /// <summary>
    /// Get completions at the specified offset in the source text.
    /// </summary>
    public List<CompletionItem> GetCompletions(string sourceText, int offset)
    {
        var context = DetermineContext(sourceText, offset);
        return context switch
        {
            CompletionContext.PropertyAccess pa => GetPropertyCompletions(sourceText, pa),
            CompletionContext.NodeLabel => GetLabelCompletions(),
            CompletionContext.RelationshipType => GetRelationshipTypeCompletions(),
            CompletionContext.General prefix => GetGeneralCompletions(sourceText, offset, prefix.Prefix),
            _ => new List<CompletionItem>()
        };
    }

    private CompletionContext DetermineContext(string text, int offset)
    {
        if (offset <= 0) return new CompletionContext.General("");

        // Walk backwards from cursor to understand context
        int pos = offset - 1;

        // Collect the word being typed (prefix)
        int wordEnd = pos;
        while (pos >= 0 && (char.IsLetterOrDigit(text[pos]) || text[pos] == '_'))
            pos--;

        string prefix = text[(pos + 1)..offset];

        // Check character just before the word
        int beforeWord = pos;
        while (beforeWord >= 0 && char.IsWhiteSpace(text[beforeWord]))
            beforeWord--;

        if (beforeWord >= 0)
        {
            char c = text[beforeWord];

            // After dot: property access
            if (c == '.')
            {
                // Find the variable name before the dot
                int varEnd = beforeWord - 1;
                while (varEnd >= 0 && char.IsWhiteSpace(text[varEnd]))
                    varEnd--;
                int varStart = varEnd;
                while (varStart >= 0 && (char.IsLetterOrDigit(text[varStart]) || text[varStart] == '_'))
                    varStart--;
                string varName = text[(varStart + 1)..(varEnd + 1)];
                return new CompletionContext.PropertyAccess(varName, prefix);
            }

            // After colon: could be label or relationship type
            if (c == ':')
            {
                // Determine if we're inside [...] (relationship) or (...) (node)
                if (IsInsideBrackets(text, beforeWord))
                    return new CompletionContext.RelationshipType();
                else
                    return new CompletionContext.NodeLabel();
            }
        }

        return new CompletionContext.General(prefix);
    }

    private List<CompletionItem> GetPropertyCompletions(string sourceText, CompletionContext.PropertyAccess pa)
    {
        var items = new List<CompletionItem>();

        // The source likely ends with "variable." which won't parse.
        // Append a dummy property name to make it parseable.
        string patchedSource = sourceText + "__dummy__";
        var result = CypherParserHelper.Parse(patchedSource);

        var variable = FindVariableInScope(result, patchedSource, pa.VariableName);

        // Fallback: use regex to find (varName:Label) patterns in text
        if (variable == null)
            variable = FindVariableByTextScan(sourceText, pa.VariableName);

        if (variable != null)
        {
            foreach (var label in variable.Labels)
            {
                var nodeSchema = _schema.FindNode(label);
                if (nodeSchema != null)
                {
                    foreach (var prop in nodeSchema.Properties)
                    {
                        if (string.IsNullOrEmpty(pa.Prefix) ||
                            prop.Name.StartsWith(pa.Prefix, StringComparison.OrdinalIgnoreCase))
                        {
                            items.Add(new CompletionItem
                            {
                                Text = prop.Name,
                                Detail = $"{prop.Type} (from {label})",
                                Kind = CompletionKind.Property,
                                SortOrder = 0
                            });
                        }
                    }
                }

                // Also check relationship properties
                var relSchema = _schema.FindRelationship(label);
                if (relSchema != null)
                {
                    foreach (var prop in relSchema.Properties)
                    {
                        if (string.IsNullOrEmpty(pa.Prefix) ||
                            prop.Name.StartsWith(pa.Prefix, StringComparison.OrdinalIgnoreCase))
                        {
                            items.Add(new CompletionItem
                            {
                                Text = prop.Name,
                                Detail = $"{prop.Type} (from {label})",
                                Kind = CompletionKind.Property,
                                SortOrder = 0
                            });
                        }
                    }
                }
            }
        }

        return items;
    }

    private CypherVariable? FindVariableInScope(ParseResult result, string source, string varName)
    {
        try
        {
            var scope = _scopeAnalyzer.GetScopeAt(result.Tree, source.Length);
            return scope.FindVariable(varName);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Text-based fallback: scan for (varName:Label) patterns when parser fails.
    /// </summary>
    private static CypherVariable? FindVariableByTextScan(string text, string varName)
    {
        // Match patterns like (cp:Actor) or (cp:Actor:Person)
        var regex = new System.Text.RegularExpressions.Regex(
            @"\(\s*" + System.Text.RegularExpressions.Regex.Escape(varName) + @"\s*:([\w:]+)\s*[\)\{]",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var match = regex.Match(text);
        if (match.Success)
        {
            var labels = match.Groups[1].Value.Split(':',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return new CypherVariable
            {
                Name = varName,
                Labels = labels.ToList(),
                IsRelationship = false
            };
        }

        // Also try relationship patterns [varName:TYPE]
        var relRegex = new System.Text.RegularExpressions.Regex(
            @"\[\s*" + System.Text.RegularExpressions.Regex.Escape(varName) + @"\s*:([\w:]+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        var relMatch = relRegex.Match(text);
        if (relMatch.Success)
        {
            var types = relMatch.Groups[1].Value.Split(':',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return new CypherVariable
            {
                Name = varName,
                Labels = types.ToList(),
                IsRelationship = true
            };
        }

        return null;
    }

    private List<CompletionItem> GetLabelCompletions()
    {
        return _schema.GetLabels().Select(label => new CompletionItem
        {
            Text = label,
            Detail = "Node label",
            Kind = CompletionKind.Label,
            SortOrder = 0
        }).ToList();
    }

    private List<CompletionItem> GetRelationshipTypeCompletions()
    {
        return _schema.GetRelationshipTypes().Select(type => new CompletionItem
        {
            Text = type,
            Detail = "Relationship type",
            Kind = CompletionKind.RelationshipType,
            SortOrder = 0
        }).ToList();
    }

    private List<CompletionItem> GetGeneralCompletions(string sourceText, int offset, string prefix)
    {
        var items = new List<CompletionItem>();

        // Keywords
        foreach (var kw in CypherKeywords)
        {
            if (string.IsNullOrEmpty(prefix) ||
                kw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                items.Add(new CompletionItem
                {
                    Text = kw,
                    Detail = "Keyword",
                    Kind = CompletionKind.Keyword,
                    SortOrder = 2
                });
            }
        }

        // Functions
        foreach (var fn in CypherFunctions)
        {
            if (string.IsNullOrEmpty(prefix) ||
                fn.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                items.Add(new CompletionItem
                {
                    Text = fn,
                    Detail = "Function",
                    Kind = CompletionKind.Function,
                    SortOrder = 3
                });
            }
        }

        // Variables in scope
        try
        {
            var result = CypherParserHelper.Parse(sourceText);
            var scope = _scopeAnalyzer.GetScopeAt(result.Tree, offset);
            foreach (var v in scope.Variables)
            {
                if (string.IsNullOrEmpty(prefix) ||
                    v.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    string labelInfo = v.Labels.Count > 0 ? $" :{string.Join(":", v.Labels)}" : "";
                    items.Add(new CompletionItem
                    {
                        Text = v.Name,
                        Detail = $"{(v.IsRelationship ? "Relationship" : "Variable")}{labelInfo}",
                        Kind = CompletionKind.Variable,
                        SortOrder = 1
                    });
                }
            }
        }
        catch
        {
            // If parse fails, still provide keywords
        }

        return items.OrderBy(i => i.SortOrder).ThenBy(i => i.Text).ToList();
    }

    private static bool IsInsideBrackets(string text, int pos)
    {
        // Walk back to find unmatched [ or (
        int depth = 0;
        for (int i = pos - 1; i >= 0; i--)
        {
            switch (text[i])
            {
                case ']': depth++; break;
                case '[':
                    if (depth == 0) return true;
                    depth--;
                    break;
                case ')': depth++; break;
                case '(':
                    if (depth == 0) return false;
                    depth--;
                    break;
            }
        }
        return false;
    }
}

/// <summary>
/// Discriminated union for completion context types.
/// </summary>
public abstract record CompletionContext
{
    public record PropertyAccess(string VariableName, string Prefix) : CompletionContext;
    public record NodeLabel() : CompletionContext;
    public record RelationshipType() : CompletionContext;
    public record General(string Prefix) : CompletionContext;
}
