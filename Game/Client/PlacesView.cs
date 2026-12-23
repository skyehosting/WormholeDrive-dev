using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The list of places in a drive's panel: where to, and what can be done with each. The server words every line; here they are put in
/// order and drawn. (Put together from the game's own controls and no control itself, as <see cref="DriveStatusView"/>.)
/// </summary>
internal sealed class PlacesView
{
    private const double NarrowBelow = 17.5, Widest = 32, LeastList = 15; // in heights of the text: 420 and 760 units as the game writes today, and six rows
    private const double Asks = 4; // seconds: how often it says that somebody still looks
    private static PlacesView? _holder; // the panel that has the list: two drives shown together would take it from each other

    private readonly Action<Request> _ask;
    private readonly double _text;
    private readonly ObservableCollection<PlaceItem> _items = [];
    private readonly Dictionary<string, PlaceItem> _byId = new();
    private readonly PlaceButtons _buttons;
    private readonly TextBox _search;
    private readonly ListBox _list;
    private readonly TextBlock _title, _only, _empty, _more, _antenna;
    private readonly Grid _view;
    private ScrollViewer? _panel; // what the game scrolls the whole page in
    private readonly DispatcherTimer _timer;
    private string? _marked;
    private bool _narrow, _filling, _broken;
    private double _waited;

    public Control View => _view;

    /// <param name="ask">Asks the server something about this panel's drive.</param>
    /// <param name="text">The height the game writes its panels in.</param>
    public PlacesView(Action<Request> ask, double text)
    {
        (_ask, _text) = (ask, text);
        _buttons = new PlaceButtons(ask, text);
        _title = Words(FontWeight.Bold);
        _title.VerticalAlignment = VerticalAlignment.Center;
        (_only, _empty, _more, _antenna) = (Words(), Words(), Words(), Words());
        _search = new TextBox { Watermark = "Search", FontSize = text, MaxLength = PlaceBook.LongestName, MinWidth = text * 6, MinHeight = text * 1.7, VerticalContentAlignment = VerticalAlignment.Center };
        _search.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
                Fill(keep: false);
        };
        _list = MakeList();
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,2*"), RowDefinitions = new RowDefinitions("Auto,Auto"), Children = { _title, _search } };
        Grid.SetColumn(_search, 1);
        // (In a column that grows no wider than can be read, and what is left over beside it: so it begins where the lines above begin.)
        _view = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(1000, GridUnitType.Star) { MaxWidth = text * Widest }, new ColumnDefinition(1, GridUnitType.Star) },
            Children = { new StackPanel { Spacing = text * 0.35, Margin = new Thickness(0, text * 0.6, 0, 0), Children = { top, _only, _list, _empty, _more, _buttons.View, _antenna } } },
        };
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(Asks), DispatcherPriority.Background, (_, _) => Watch());
        _timer.Stop();
        _view.AttachedToVisualTree += (_, _) => Begin();
        _view.DetachedFromVisualTree += (_, _) => End();
        _view.SizeChanged += (_, _) => Refit();
    }

    private ListBox MakeList()
    {
        var row = new PlaceRowView(_text);
        var list = new ListBox
        {
            ItemsSource = _items, SelectionMode = SelectionMode.Single, MaxHeight = _text * LeastList, Background = Brushes.Transparent, Padding = default,
            ItemTemplate = new FuncDataTemplate<PlaceItem>((_, _) => row.Make()),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled); // (long names end in dots, nothing is moved sideways)
        ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Auto);
        // The game centres what stands in its lists; here every line goes from edge to edge.
        list.Styles.Add(new Style(x => x.OfType<ListBoxItem>()) { Setters = { new Setter(ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch), new Setter(TemplatedControl.PaddingProperty, default(Thickness)), new Setter(Layoutable.MarginProperty, default(Thickness)), new Setter(Layoutable.MinHeightProperty, 0.0) } });
        list.Styles.Add(new Style(x => x.OfType<ListBoxItem>().Template().OfType<ContentPresenter>().Name("PART_ContentPresenter")) { Setters = { new Setter(ContentPresenter.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch) } });
        list.ContainerPrepared += (_, e) =>
        {
            bool row1 = e.Index >= 0 && e.Index < _items.Count && _items[e.Index].IsRow;
            (e.Container.IsHitTestVisible, e.Container.Focusable) = (row1, row1); // (headings are passed over, by the mouse and by the arrows)
        };
        list.SelectionChanged += (_, _) =>
        {
            if (_filling)
                return;
            _marked = (list.SelectedItem as PlaceItem)?.Row?.Id;
            Tell();
        };
        list.AddHandler(InputElement.TappedEvent, (_, e) => Pick((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as PlaceItem));
        list.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key != Key.Enter)
                return;
            e.Handled = true;
            Pick(list.SelectedItem as PlaceItem);
        }, RoutingStrategies.Tunnel);
        list.PointerExited += (_, _) => Fill(keep: false);
        return list;
    }

    /// <summary>A place is picked with one click; one that can't be is only marked.</summary>
    private void Pick(PlaceItem? item)
    {
        if (item is { CanPick: true, Chosen: false, Row: { } row } && PlacesKnown.List.Head.Only == null)
            _ask(new Request("goal") { Id = row.Id });
    }

    private void Begin()
    {
        PlacesKnown.Changed += Refresh;
        _panel = _view.FindAncestorOfType<ScrollViewer>();
        if (_panel != null)
            _panel.SizeChanged += Resized;
        Refit();
        Take();
    }

    private void End()
    {
        PlacesKnown.Changed -= Refresh;
        if (_panel != null)
            _panel.SizeChanged -= Resized;
        _timer.Stop();
        if (_holder == this)
            _holder = null;
    }

    /// <summary>No panel has the list, or one that is no longer on the screen.</summary>
    private static bool Free => _holder == null || _holder._view.GetVisualRoot() == null;

    /// <summary>The list is this panel's from now on, if no other one has it.</summary>
    private void Take()
    {
        if (Free)
        {
            _holder = this;
            _waited = 0;
            PlacesKnown.Begin();
            Watch();
        }
        _timer.Start();
        Refresh();
    }

    private void Watch()
    {
        if (Free)
        {
            Take();
            return;
        }
        if (_holder != this || !ServerRules.Knows.Contains(ServerWords.Places))
            return;
        PlaceList list = PlacesKnown.List;
        _ask(new Request("watch") { Id = list.Round > 0 ? list.Round.ToString() : null });
        if (list.Round == 0 && (_waited += Asks) > 1.5 * Asks)
            Refresh();
    }

    /// <summary>After the game is done putting everything in its place: what is changed in the middle of that would be missed.</summary>
    private void Refit() => Dispatcher.UIThread.Post(Fit, DispatcherPriority.Background);
    private void Resized(object? sender, SizeChangedEventArgs e) => Refit();

    private void Refresh() => Fill(keep: _list.IsPointerOver);

    /// <summary>Puts in what there is now. A mistake in here takes the list away, and not the player's game with it.</summary>
    /// <param name="keep">Somebody points at the list: nothing in it moves, only what it says changes.</param>
    private void Fill(bool keep)
    {
        if (_broken)
            return;
        try
        {
            Put(keep);
        }
        catch (Exception ex)
        {
            _broken = true;
            _view.IsVisible = false;
            _timer.Stop();
            Log.Write($"The list of places can't be shown: {ex}");
        }
    }

    private void Put(bool keep)
    {
        bool mine = _holder == this, known = ServerRules.Knows.Contains(ServerWords.Places);
        PlaceList list = PlacesKnown.List;
        bool there = mine && known && list.Round > 0;
        PlacesHead head = there ? list.Head : new PlacesHead((string?)null);
        _view.IsVisible = mine;
        _title.Text = head.Only == null ? "Where to" : "Known places";
        _search.IsVisible = _list.IsVisible = there;
        Say(_only, !known ? PlaceTexts.OlderServer : there ? head.Only : _waited > 1.5 * Asks ? PlaceTexts.NoAnswer : null);
        Say(_empty, there ? head.Empty : null);
        Say(_more, there && head.More > 0 ? $"And {PlaceTexts.Count(head.More, "place")} more." : null);
        Say(_antenna, there ? head.Antenna : null);

        List<PlaceLine> before = _items.Select(i => i.Line).ToList();
        List<PlaceLine> lines = !there ? [] : keep && before.Count > 0 ? PlaceOrder.Held(before, list.Rows) : PlaceOrder.Lines(list.Rows, head.Only == null, _search.Text);
        bool first = _items.Count == 0 && lines.Count > 0;
        _filling = true;
        InPlace.Make(_items, lines.Select(l => Item(l, head)).ToList());
        if (first)
            _marked = head.Goal ?? (head.Only == null ? PlaceOrder.Ahead.Id : null);
        PlaceItem? marked = _items.FirstOrDefault(i => i.Row != null && i.Row.Id == _marked);
        if (_list.SelectedItem != marked)
            _list.SelectedItem = marked;
        _filling = false;
        if (first && marked != null)
            Dispatcher.UIThread.Post(() => _list.ScrollIntoView(marked), DispatcherPriority.Background); // (once the lines have their places)
        Tell();
    }

    private PlaceItem Item(PlaceLine line, PlacesHead head)
    {
        string id = line.Row == null ? $"#{line.Heading}" : line.Row.Id;
        if (!_byId.TryGetValue(id, out PlaceItem? item))
            _byId[id] = item = new PlaceItem();
        item.Say(line, picks: head.Only == null, chosen: line.Row != null && head.Only == null && line.Row.Id == (head.Goal ?? PlaceOrder.Ahead.Id), _narrow);
        return item;
    }

    private void Tell() => _buttons.For(_items.FirstOrDefault(i => i.Row != null && i.Row.Id == _marked)?.Row, _holder == this && PlacesKnown.List.Head.Marks, _holder == this ? PlacesKnown.List.Head.Help : HelpState.None);

    /// <summary>What stands beside each other in a wide panel stands below each other in a narrow one; and the list takes its share of a high one.</summary>
    private void Fit()
    {
        _list.MaxHeight = Math.Max(_text * LeastList, 0.55 * (_panel?.Bounds.Height ?? 0));
        bool narrow = _view.Bounds.Width < _text * NarrowBelow;
        if (narrow == _narrow)
            return;
        _narrow = narrow;
        Grid.SetRow(_search, narrow ? 1 : 0);
        Grid.SetColumn(_search, narrow ? 0 : 1);
        Grid.SetColumnSpan(_search, narrow ? 2 : 1);
        Grid.SetColumnSpan(_title, narrow ? 2 : 1);
        Fill(keep: true);
    }

    private static void Say(TextBlock line, string? text) => (line.Text, line.IsVisible) = (text, !string.IsNullOrEmpty(text));

    private TextBlock Words(FontWeight weight = FontWeight.Normal) => new() { FontSize = _text, FontWeight = weight, TextWrapping = TextWrapping.Wrap };
}
