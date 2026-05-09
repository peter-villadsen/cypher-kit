using CypherParser;
using CypherParser.Generated;

namespace CypherParser.Tests;

public class CypherParserTests
{
    [Fact]
    public void SimpleMatch_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse("MATCH (n) RETURN n");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void MatchWithLabel_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse("MATCH (p:Person) RETURN p.name");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void MatchWithRelationship_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse("MATCH (a:Person)-[:KNOWS]->(b:Person) RETURN a, b");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void MatchWithWhere_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse("MATCH (n:Movie) WHERE n.released > 2000 RETURN n.title");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void CreateNode_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse("CREATE (n:Person {name: \"Alice\", age: 30})");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void CreateRelationship_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse(
            "MATCH (a:Person {name: \"Alice\"}), (b:Person {name: \"Bob\"}) CREATE (a)-[:KNOWS]->(b)");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void MatchWithOrderByAndLimit_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse(
            "MATCH (n:Person) RETURN n.name ORDER BY n.name DESC LIMIT 10");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void MergeWithOnCreate_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse(
            "MERGE (n:Person {name: \"Charlie\"}) ON CREATE SET n.created = true");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void UnwindList_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse("UNWIND [1, 2, 3] AS x RETURN x");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void WithPipeline_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse(
            "MATCH (n:Person) WITH n.name AS name WHERE name STARTS WITH \"A\" RETURN name");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void DeleteNode_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse("MATCH (n:Temp) DETACH DELETE n");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void CaseExpression_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse(
            "MATCH (n) RETURN CASE WHEN n.age < 18 THEN \"minor\" ELSE \"adult\" END");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void OptionalMatch_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse(
            "MATCH (a:Person) OPTIONAL MATCH (a)-[:KNOWS]->(b) RETURN a.name, b.name");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void UnionQuery_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse(
            "MATCH (n:Person) RETURN n.name AS name UNION MATCH (n:Movie) RETURN n.title AS name");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void SyntaxError_IsDetected()
    {
        var result = CypherParserHelper.Parse("MATCH RETURN");
        Assert.True(result.HasErrors);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void CountFunction_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse("MATCH (n) RETURN count(n)");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    [Fact]
    public void VariableLengthPath_ParsesWithoutErrors()
    {
        var result = CypherParserHelper.Parse("MATCH (a)-[*]->(b) RETURN a, b");
        Assert.False(result.HasErrors, FormatErrors(result));
    }

    private static string FormatErrors(ParseResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));
}
