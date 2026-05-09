namespace CypherWorkbench;

/// <summary>
/// Application-wide settings, singleton.
/// </summary>
public class AppSettings
{
    public static AppSettings Instance { get; } = new();

    /// <summary>When true, the parse tree is fully expanded after every re-parse.</summary>
    public bool AutoExpandTree { get; set; } = true;

    /// <summary>When true, clicking in the editor selects the closest matching tree node.</summary>
    public bool SyncEditorToTree { get; set; } = true;
}
