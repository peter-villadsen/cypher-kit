using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using CypherParser.Generated;

namespace CypherWorkbench;

/// <summary>
/// Represents a variable binding in Cypher scope.
/// </summary>
public class CypherVariable
{
    public string Name { get; set; } = string.Empty;
    /// <summary>Label(s) associated with this variable, if known (e.g. from (n:Person)).</summary>
    public List<string> Labels { get; set; } = new();
    /// <summary>Whether this is a node variable or relationship variable.</summary>
    public bool IsRelationship { get; set; }
    /// <summary>Character offset where this variable was introduced.</summary>
    public int DefinedAtIndex { get; set; }
}

/// <summary>
/// Represents the set of variables visible at a specific cursor position.
/// </summary>
public class ScopeInfo
{
    public List<CypherVariable> Variables { get; } = new();

    public CypherVariable? FindVariable(string name) =>
        Variables.FirstOrDefault(v => v.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Analyzes Cypher parse trees to determine variable scoping with full Cypher semantics:
/// - MATCH/OPTIONAL MATCH bind variables in patterns
/// - WITH projects only explicitly named variables forward (with optional aliases)
/// - UNION isolates branches
/// - UNWIND introduces a variable
/// - Subqueries (EXISTS) don't leak bindings
/// </summary>
public class CypherScopeAnalyzer
{
    /// <summary>
    /// Get all variables in scope at a given character offset in the source.
    /// </summary>
    public ScopeInfo GetScopeAt(IParseTree tree, int offset)
    {
        var scope = new ScopeInfo();

        if (tree is CypherParser.Generated.CypherParser.ScriptContext script)
        {
            var query = script.query();
            if (query != null)
                AnalyzeQuery(query, offset, scope);
        }

        return scope;
    }

    private void AnalyzeQuery(CypherParser.Generated.CypherParser.QueryContext query, int offset, ScopeInfo scope)
    {
        var regularQuery = query.regularQuery();
        if (regularQuery != null)
            AnalyzeRegularQuery(regularQuery, offset, scope);

        var standaloneCall = query.standaloneCall();
        if (standaloneCall != null)
            AnalyzeStandaloneCall(standaloneCall, offset, scope);
    }

    private void AnalyzeRegularQuery(CypherParser.Generated.CypherParser.RegularQueryContext ctx, int offset, ScopeInfo scope)
    {
        var singleQuery = ctx.singleQuery();
        if (singleQuery == null) return;

        // For UNION queries, find which branch the cursor is in
        var unions = ctx.unionSt();
        if (unions != null && unions.Length > 0)
        {
            // Check if cursor is in one of the union branches
            foreach (var union in unions)
            {
                var uQuery = union.singleQuery();
                if (uQuery != null && IsOffsetInNode(uQuery, offset))
                {
                    AnalyzeSingleQuery(uQuery, offset, scope);
                    return;
                }
            }
        }

        AnalyzeSingleQuery(singleQuery, offset, scope);
    }

    private void AnalyzeSingleQuery(CypherParser.Generated.CypherParser.SingleQueryContext ctx, int offset, ScopeInfo scope)
    {
        var singlePart = ctx.singlePartQ();
        if (singlePart != null)
        {
            AnalyzeSinglePartQuery(singlePart, offset, scope);
            return;
        }

        var multiPart = ctx.multiPartQ();
        if (multiPart != null)
            AnalyzeMultiPartQuery(multiPart, offset, scope);
    }

    private void AnalyzeMultiPartQuery(CypherParser.Generated.CypherParser.MultiPartQContext ctx, int offset, ScopeInfo scope)
    {
        // Multi-part query: (reading* updating* WITH)+ singlePartQ
        // Each WITH clause projects variables forward, resetting scope.
        var currentScope = new List<CypherVariable>();

        var readings = ctx.readingStatement();
        var withClauses = ctx.withSt();

        // Process clauses in order until we pass the cursor position
        int clauseIndex = 0;
        int withIndex = 0;

        // Walk all children in order to handle interleaving
        for (int i = 0; i < ctx.ChildCount; i++)
        {
            var child = ctx.GetChild(i);

            if (child is CypherParser.Generated.CypherParser.ReadingStatementContext reading)
            {
                if (IsOffsetInNode(reading, offset) || IsOffsetAfterNode(reading, offset))
                {
                    ExtractBindingsFromReading(reading, currentScope);
                    if (IsOffsetInNode(reading, offset))
                    {
                        scope.Variables.AddRange(currentScope);
                        return;
                    }
                }
                else
                {
                    ExtractBindingsFromReading(reading, currentScope);
                }
            }
            else if (child is CypherParser.Generated.CypherParser.UpdatingStatementContext updating)
            {
                if (IsOffsetInNode(updating, offset))
                {
                    ExtractBindingsFromUpdating(updating, currentScope);
                    scope.Variables.AddRange(currentScope);
                    return;
                }
                ExtractBindingsFromUpdating(updating, currentScope);
            }
            else if (child is CypherParser.Generated.CypherParser.WithStContext withSt)
            {
                if (IsOffsetInNode(withSt, offset))
                {
                    // Inside WITH: can see current scope
                    scope.Variables.AddRange(currentScope);
                    return;
                }

                // WITH resets scope to only projected variables
                currentScope = ProjectVariablesFromWith(withSt, currentScope);
            }
        }

        // Cursor is in the trailing singlePartQ
        var singlePart = ctx.singlePartQ();
        if (singlePart != null)
        {
            scope.Variables.AddRange(currentScope);
            AnalyzeSinglePartQuery(singlePart, offset, scope);
        }
    }

    private void AnalyzeSinglePartQuery(CypherParser.Generated.CypherParser.SinglePartQContext ctx, int offset, ScopeInfo scope)
    {
        var readings = ctx.readingStatement();
        if (readings != null)
        {
            foreach (var reading in readings)
            {
                ExtractBindingsFromReading(reading, scope.Variables);
                if (IsOffsetInNode(reading, offset))
                    return;
            }
        }

        var updatings = ctx.updatingStatement();
        if (updatings != null)
        {
            foreach (var updating in updatings)
            {
                ExtractBindingsFromUpdating(updating, scope.Variables);
                if (IsOffsetInNode(updating, offset))
                    return;
            }
        }
    }

    private void AnalyzeStandaloneCall(CypherParser.Generated.CypherParser.StandaloneCallContext ctx, int offset, ScopeInfo scope)
    {
        // YIELD items introduce variables
        var yieldItems = ctx.yieldItems();
        if (yieldItems != null)
        {
            foreach (var item in yieldItems.yieldItem())
            {
                var symbols = item.symbol();
                if (symbols != null && symbols.Length > 0)
                {
                    var varName = symbols[symbols.Length - 1].GetText();
                    scope.Variables.Add(new CypherVariable
                    {
                        Name = varName,
                        DefinedAtIndex = item.Start.StartIndex
                    });
                }
            }
        }
    }

    private void ExtractBindingsFromReading(CypherParser.Generated.CypherParser.ReadingStatementContext ctx, List<CypherVariable> vars)
    {
        var match = ctx.matchSt();
        if (match != null)
        {
            var patternWhere = match.patternWhere();
            if (patternWhere != null)
                ExtractBindingsFromPattern(patternWhere.pattern(), vars);
        }

        var unwind = ctx.unwindSt();
        if (unwind != null)
        {
            var sym = unwind.symbol();
            if (sym != null)
            {
                vars.Add(new CypherVariable
                {
                    Name = sym.GetText(),
                    DefinedAtIndex = sym.Start.StartIndex
                });
            }
        }
    }

    private void ExtractBindingsFromUpdating(CypherParser.Generated.CypherParser.UpdatingStatementContext ctx, List<CypherVariable> vars)
    {
        var create = ctx.createSt();
        if (create != null)
            ExtractBindingsFromPattern(create.pattern(), vars);

        var merge = ctx.mergeSt();
        if (merge != null)
        {
            var part = merge.patternPart();
            if (part != null)
                ExtractBindingsFromPatternPart(part, vars);
        }
    }

    private void ExtractBindingsFromPattern(CypherParser.Generated.CypherParser.PatternContext? pattern, List<CypherVariable> vars)
    {
        if (pattern == null) return;
        foreach (var part in pattern.patternPart())
            ExtractBindingsFromPatternPart(part, vars);
    }

    private void ExtractBindingsFromPatternPart(CypherParser.Generated.CypherParser.PatternPartContext part, List<CypherVariable> vars)
    {
        // Pattern part may have a variable assignment: p = (n)-[r]->(m)
        var symbols = part.symbol();
        if (symbols != null)
        {
            vars.Add(new CypherVariable
            {
                Name = symbols.GetText(),
                DefinedAtIndex = symbols.Start.StartIndex
            });
        }

        var elem = part.patternElem();
        if (elem != null)
            ExtractBindingsFromPatternElem(elem, vars);
    }

    private void ExtractBindingsFromPatternElem(CypherParser.Generated.CypherParser.PatternElemContext elem, List<CypherVariable> vars)
    {
        var node = elem.nodePattern();
        if (node != null)
            ExtractBindingsFromNodePattern(node, vars);

        var chains = elem.patternElemChain();
        if (chains != null)
        {
            foreach (var chain in chains)
            {
                var relPattern = chain.relationshipPattern();
                if (relPattern != null)
                    ExtractBindingsFromRelationshipPattern(relPattern, vars);

                var chainNode = chain.nodePattern();
                if (chainNode != null)
                    ExtractBindingsFromNodePattern(chainNode, vars);
            }
        }

        // Nested parenthesized pattern
        var nested = elem.patternElem();
        if (nested != null)
            ExtractBindingsFromPatternElem(nested, vars);
    }

    private void ExtractBindingsFromNodePattern(CypherParser.Generated.CypherParser.NodePatternContext node, List<CypherVariable> vars)
    {
        var sym = node.symbol();
        if (sym != null)
        {
            var labels = new List<string>();
            var nodeLabels = node.nodeLabels();
            if (nodeLabels != null)
            {
                foreach (var name in nodeLabels.name())
                    labels.Add(name.GetText());
            }

            vars.Add(new CypherVariable
            {
                Name = sym.GetText(),
                Labels = labels,
                IsRelationship = false,
                DefinedAtIndex = sym.Start.StartIndex
            });
        }
    }

    private void ExtractBindingsFromRelationshipPattern(CypherParser.Generated.CypherParser.RelationshipPatternContext rel, List<CypherVariable> vars)
    {
        var detail = rel.relationDetail();
        if (detail == null) return;

        var sym = detail.symbol();
        if (sym != null)
        {
            var relTypes = new List<string>();
            var types = detail.relationshipTypes();
            if (types != null)
            {
                foreach (var name in types.name())
                    relTypes.Add(name.GetText());
            }

            vars.Add(new CypherVariable
            {
                Name = sym.GetText(),
                Labels = relTypes,
                IsRelationship = true,
                DefinedAtIndex = sym.Start.StartIndex
            });
        }
    }

    private List<CypherVariable> ProjectVariablesFromWith(CypherParser.Generated.CypherParser.WithStContext withSt, List<CypherVariable> currentScope)
    {
        var projected = new List<CypherVariable>();
        var body = withSt.projectionBody();
        if (body == null) return projected;

        var items = body.projectionItems();
        if (items == null) return projected;

        // WITH * projects everything
        if (items.MULT() != null)
            return new List<CypherVariable>(currentScope);

        foreach (var item in items.projectionItem())
        {
            var alias = item.symbol();
            var expr = item.expression();

            if (alias != null)
            {
                // Projected with alias: WITH expr AS alias
                string aliasName = alias.GetText();
                // Try to carry label info from source variable
                var labels = new List<string>();
                string exprText = expr?.GetText() ?? "";
                var source = currentScope.FirstOrDefault(v => v.Name.Equals(exprText, StringComparison.OrdinalIgnoreCase));
                if (source != null) labels = source.Labels;

                projected.Add(new CypherVariable
                {
                    Name = aliasName,
                    Labels = labels,
                    DefinedAtIndex = alias.Start.StartIndex
                });
            }
            else if (expr != null)
            {
                // Simple projection: WITH n (just the variable name)
                string varName = expr.GetText();
                var source = currentScope.FirstOrDefault(v => v.Name.Equals(varName, StringComparison.OrdinalIgnoreCase));
                if (source != null)
                    projected.Add(source);
                else
                    projected.Add(new CypherVariable { Name = varName, DefinedAtIndex = expr.Start.StartIndex });
            }
        }

        return projected;
    }

    private static bool IsOffsetInNode(IParseTree node, int offset)
    {
        if (node is ParserRuleContext ctx)
        {
            int start = ctx.Start?.StartIndex ?? -1;
            int stop = ctx.Stop?.StopIndex ?? -1;
            return start >= 0 && stop >= 0 && offset >= start && offset <= stop;
        }
        return false;
    }

    private static bool IsOffsetAfterNode(IParseTree node, int offset)
    {
        if (node is ParserRuleContext ctx)
        {
            int stop = ctx.Stop?.StopIndex ?? -1;
            return stop >= 0 && offset > stop;
        }
        return false;
    }
}
