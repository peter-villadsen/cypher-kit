using System.Text.Json;
using System.Text.Json.Serialization;

namespace CypherWorkbench;

/// <summary>
/// Represents the schema of a graph database: node labels with properties, and relationship types.
/// </summary>
public class GraphSchema
{
    [JsonPropertyName("nodes")]
    public List<NodeSchema> Nodes { get; set; } = new();

    [JsonPropertyName("relationships")]
    public List<RelationshipSchema> Relationships { get; set; } = new();

    /// <summary>Find a node schema by label name (case-insensitive).</summary>
    public NodeSchema? FindNode(string label) =>
        Nodes.FirstOrDefault(n => n.Label.Equals(label, StringComparison.OrdinalIgnoreCase));

    /// <summary>Find a relationship schema by type name (case-insensitive).</summary>
    public RelationshipSchema? FindRelationship(string type) =>
        Relationships.FirstOrDefault(r => r.Type.Equals(type, StringComparison.OrdinalIgnoreCase));

    /// <summary>Get all label names.</summary>
    public IEnumerable<string> GetLabels() => Nodes.Select(n => n.Label);

    /// <summary>Get all relationship type names.</summary>
    public IEnumerable<string> GetRelationshipTypes() => Relationships.Select(r => r.Type);

    public string ToJson() => JsonSerializer.Serialize(this, SerializerOptions);

    public static GraphSchema FromJson(string json) =>
        JsonSerializer.Deserialize<GraphSchema>(json, SerializerOptions) ?? new GraphSchema();

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>Creates the default schema with sample data.</summary>
    public static GraphSchema CreateDefault() => new()
    {
        Nodes = new List<NodeSchema>
        {
            new()
            {
                Label = "Person",
                Properties = new List<PropertySchema>
                {
                    new() { Name = "name", Type = "string" },
                    new() { Name = "age", Type = "integer" },
                    new() { Name = "email", Type = "string" },
                    new() { Name = "born", Type = "integer" }
                }
            },
            new()
            {
                Label = "Actor",
                Properties = new List<PropertySchema>
                {
                    new() { Name = "name", Type = "string" },
                    new() { Name = "born", Type = "integer" },
                    new() { Name = "oscars", Type = "integer" },
                    new() { Name = "nationality", Type = "string" }
                }
            },
            new()
            {
                Label = "Movie",
                Properties = new List<PropertySchema>
                {
                    new() { Name = "title", Type = "string" },
                    new() { Name = "released", Type = "integer" },
                    new() { Name = "genre", Type = "string" },
                    new() { Name = "rating", Type = "float" }
                }
            }
        },
        Relationships = new List<RelationshipSchema>
        {
            new()
            {
                Type = "KNOWS",
                Properties = new List<PropertySchema>
                {
                    new() { Name = "since", Type = "integer" },
                    new() { Name = "strength", Type = "float" }
                },
                FromLabels = new List<string> { "Person" },
                ToLabels = new List<string> { "Person" }
            },
            new()
            {
                Type = "ACTS_IN",
                Properties = new List<PropertySchema>
                {
                    new() { Name = "role", Type = "string" },
                    new() { Name = "year", Type = "integer" }
                },
                FromLabels = new List<string> { "Actor" },
                ToLabels = new List<string> { "Movie" }
            }
        }
    };
}

public class NodeSchema
{
    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;

    [JsonPropertyName("properties")]
    public List<PropertySchema> Properties { get; set; } = new();
}

public class RelationshipSchema
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("properties")]
    public List<PropertySchema> Properties { get; set; } = new();

    [JsonPropertyName("fromLabels")]
    public List<string> FromLabels { get; set; } = new();

    [JsonPropertyName("toLabels")]
    public List<string> ToLabels { get; set; } = new();
}

public class PropertySchema
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = "string";
}
