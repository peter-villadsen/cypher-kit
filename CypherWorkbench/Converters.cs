using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace CypherWorkbench;

/// <summary>
/// Converts a <see cref="ParseTreeNodeKind"/> to a foreground brush.
/// Rules are dark blue, tokens are dark green, errors are red.
/// </summary>
public class NodeKindToBrushConverter : IValueConverter
{
    private static readonly Brush RuleBrush = new SolidColorBrush(Color.FromRgb(0, 51, 153));
    private static readonly Brush TokenBrush = new SolidColorBrush(Color.FromRgb(0, 102, 51));
    private static readonly Brush ErrorBrush = Brushes.Red;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is ParseTreeNodeKind kind ? kind switch
        {
            ParseTreeNodeKind.Rule => RuleBrush,
            ParseTreeNodeKind.Token => TokenBrush,
            ParseTreeNodeKind.Error => ErrorBrush,
            _ => Brushes.Black
        } : Brushes.Black;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// Converts a <see cref="ParseTreeNodeKind"/> to a small text icon.
/// </summary>
public class NodeKindToIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is ParseTreeNodeKind kind ? kind switch
        {
            ParseTreeNodeKind.Rule => "📁",
            ParseTreeNodeKind.Token => "🔤",
            ParseTreeNodeKind.Error => "❌",
            _ => "•"
        } : "•";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// Converts a <see cref="CompletionKind"/> to a small text icon for the completion popup.
/// </summary>
public class CompletionKindToIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is CompletionKind kind ? kind switch
        {
            CompletionKind.Keyword => "🔑",
            CompletionKind.Label => "🏷️",
            CompletionKind.RelationshipType => "🔗",
            CompletionKind.Property => "📋",
            CompletionKind.Variable => "📌",
            CompletionKind.Function => "ƒ",
            _ => "•"
        } : "•";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
