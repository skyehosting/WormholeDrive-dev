using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Media;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>Who can find the gate of a station's drive: one of three, above the list of places. It is only there for those who have a say in it.</summary>
internal sealed class GateChoiceView
{
    private readonly ObservableCollection<PlaceItem> _items = [];
    private readonly ListBox _list;
    private GateFinds? _has;

    public Control View { get; }

    /// <param name="ask">Asks the server.</param>
    /// <param name="text">The height of the text.</param>
    public GateChoiceView(Action<Request> ask, double text)
    {
        _list = PlaceListBox.Make(_items, text, item =>
        {
            if (item is { Chosen: false, Row: { } row })
                ask(new Request(ServerWords.Findable) { Id = row.Id });
        });
        View = new StackPanel
        {
            Spacing = text * 0.2, IsVisible = false, Margin = new Avalonia.Thickness(0, 0, 0, text * 0.6),
            Children = { new TextBlock { Text = GateFinds.Title, FontSize = text, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap }, _list },
        };
    }

    /// <param name="finds">What holds now; null: there is nothing to choose here.</param>
    public void Show(GateFinds? finds)
    {
        View.IsVisible = finds != null;
        if (finds == null || finds == _has)
            return;
        _has = finds;
        IReadOnlyList<PlaceRow> rows = finds.Rows();
        while (_items.Count < rows.Count)
            _items.Add(new PlaceItem());
        for (int i = 0; i < _items.Count; i++)
            _items[i].Say(new PlaceLine("", rows[i]), picks: true, chosen: rows[i].Id == finds.Choice, narrow: false);
    }
}
