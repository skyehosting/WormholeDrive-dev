using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace WormholeDrive.Game.Client;

/// <summary>
/// How one line of the list of places is drawn: a ring to pick it (a dash where it can't be), a star, its name, how far it is, and
/// under that what is to be known. Everything is measured in the height of the text, so it fits whatever size the game writes in.
/// </summary>
/// <param name="text">The height of a name.</param>
internal sealed class PlaceRowView(double text)
{
    private static readonly Geometry StarShape = Geometry.Parse("M 12,1 L 15.2,8.3 L 23,9.1 L 17.1,14.4 L 18.8,22 L 12,18 L 5.2,22 L 6.9,14.4 L 1,9.1 L 8.8,8.3 Z");

    public Control Make()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions($"{Size(1.5)},{Size(1.3)},*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), Margin = new Thickness(text * 0.3, text * 0.15, text * 0.65, text * 0.15), Background = Brushes.Transparent };
        grid.Bind(Visual.OpacityProperty, new Binding(nameof(PlaceItem.Shade)));

        TextBlock name = Words(nameof(PlaceItem.Name), text, 2, 0);
        // (The panel is narrow in the game: a longer name goes on in the next line.)
        (name.TextWrapping, name.MaxLines, name.TextTrimming) = (TextWrapping.Wrap, 3, TextTrimming.CharacterEllipsis);
        TextBlock far = Words(nameof(PlaceItem.Far), text, 3, 0);
        far.Margin = new Thickness(text * 0.6, 0, 0, 0);
        TextBlock sub = Words(nameof(PlaceItem.Sub), text * 0.8, 2, 1);
        sub.TextWrapping = TextWrapping.Wrap;
        sub.Opacity = 0.75;
        Grid.SetColumnSpan(sub, 2);
        Show(sub, nameof(PlaceItem.HasSub));

        var ring = new Ellipse { StrokeThickness = Math.Max(1.5, text * 0.08) };
        Put(ring, 0, 0.75, nameof(PlaceItem.CanPick), Shape.StrokeProperty, name);
        var dot = new Ellipse();
        Put(dot, 0, 0.38, nameof(PlaceItem.Chosen), Shape.FillProperty, name);
        var dash = new Rectangle();
        Put(dash, 0, 0.5, nameof(PlaceItem.CanNotPick), Shape.FillProperty, name);
        dash.Height = Math.Max(1.5, text * 0.08);
        var star = new Avalonia.Controls.Shapes.Path { Data = StarShape, Stretch = Stretch.Uniform };
        Put(star, 1, 0.75, nameof(PlaceItem.Star), Shape.FillProperty, name);

        grid.Children.AddRange([ring, dot, dash, star, name, far, sub]);
        Show(grid, nameof(PlaceItem.IsRow));

        TextBlock heading = Words(nameof(PlaceItem.Heading), text * 0.8, 0, 0);
        heading.FontWeight = FontWeight.Bold;
        heading.Opacity = 0.75;
        heading.Margin = new Thickness(text * 0.3, text * 0.5, 0, text * 0.1);
        Show(heading, nameof(PlaceItem.IsHeading));
        return new Panel { Children = { grid, heading } };
    }

    private GridLength Size(double heights) => new(text * heights);

    private static TextBlock Words(string what, double size, int column, int row)
    {
        var words = new TextBlock { FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        words.Bind(TextBlock.TextProperty, new Binding(what));
        Grid.SetColumn(words, column);
        Grid.SetRow(words, row);
        return words;
    }

    /// <summary>A small shape in the first line, drawn in the colour the name is written in, so that it is seen on a marked line too.</summary>
    private void Put(Shape shape, int column, double size, string when, AvaloniaProperty brush, TextBlock name)
    {
        (shape.Width, shape.Height) = (text * size, text * size);
        (shape.HorizontalAlignment, shape.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
        shape.Bind(brush, name.GetObservable(TextBlock.ForegroundProperty).ToBinding());
        Grid.SetColumn(shape, column);
        Show(shape, when);
    }

    private static void Show(Control control, string when) => control.Bind(Visual.IsVisibleProperty, new Binding(when));
}
