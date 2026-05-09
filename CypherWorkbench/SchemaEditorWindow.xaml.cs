using System.Text.Json;
using System.Windows;

namespace CypherWorkbench;

public partial class SchemaEditorWindow : Window
{
    public GraphSchema? ResultSchema { get; private set; }

    public SchemaEditorWindow(GraphSchema currentSchema)
    {
        InitializeComponent();
        SchemaTextBox.Text = currentSchema.ToJson();
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ResultSchema = GraphSchema.FromJson(SchemaTextBox.Text);
            ValidationText.Text = string.Empty;
            DialogResult = true;
        }
        catch (JsonException ex)
        {
            ValidationText.Text = $"Invalid JSON: {ex.Message}";
        }
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        SchemaTextBox.Text = GraphSchema.CreateDefault().ToJson();
        ValidationText.Text = string.Empty;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
