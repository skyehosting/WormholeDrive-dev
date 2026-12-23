using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Keen.Game2.Client.UI.TerminalScreen.ControlPanel;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The known signatures in a drive's panel: a box to pick from where to go, and what can be done with each. The server words every line;
/// here they are put in order and drawn. (Put together from the game's own controls and no control itself, as <see cref="DriveStatusView"/>.)
/// </summary>
internal sealed class PlacesView
{
    private const double NarrowBelow = 17.5, LeastList = 12, ShareOfPanel = 0.4; // in heights of the text: 420 units as the game writes today, and five rows
    private const double Asks = 4, Waits = 0.5; // seconds: how often it says that somebody still looks; how often it looks whether it is its turn
    private static readonly IBrush Edge = new SolidColorBrush(Color.FromArgb(90, 160, 200, 220)), Ground = new SolidColorBrush(Color.FromArgb(70, 0, 0, 0));
    private static PlacesView? _holder; // the panel that has the list: two drives shown together would take it from each other

    private readonly Action<Request> _ask;
    private readonly double _text;
    private readonly ObservableCollection<PlaceItem> _items = [];
    private readonly Dictionary<string, PlaceItem> _byId = new();
    private readonly PlaceButtons _buttons;
    private readonly GateChoiceView _choice;
    private readonly ListBox _list;
    private readonly Border _box;
    private readonly TextBlock _only, _empty, _more;
    private readonly StackPanel _view;
    private ControlPanelViewModel? _page; // the game's, with what is selected in it
    private ScrollViewer? _panel; // what the game scrolls the whole page in
    private readonly DispatcherTimer _timer;
    private string? _marked;
    private bool _gps; // the player's GPS entries are in the list too
    private bool _narrow, _filling, _broken;
    private double _waited;

    public Control View => _view;

    /// <param name="ask">Asks the server something about this panel's drive.</param>
    /// <param name="text">The height the game writes its panels in.</param>
    public PlacesView(Action<Request> ask, double text)
    {
        (_ask, _text) = (ask, text);
        _buttons = new PlaceButtons(ask, text);
        _buttons.Unfold += Unfold;
        _choice = new GateChoiceView(ask, text);
        (_only, _empty, _more) = (Words(), Words(), Words());
        _list = MakeList();
        _box = new Border { BorderThickness = new Thickness(1), BorderBrush = Edge, Background = Ground, Child = _list };
        _view = new StackPanel { Spacing = text * 0.35, Margin = new Thickness(0, text * 0.2), Children = { _choice.View, _only, _box, _empty, _more, _buttons.View } };
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(Waits), DispatcherPriority.Background, (_, _) => Watch());
        _timer.Stop();
        _view.AttachedToVisualTree += (_, _) => Begin();
        _view.DetachedFromVisualTree += (_, _) => End();
        _view.SizeChanged += (_, _) => Refit();
    }

    private ListBox MakeList()
    {
        ListBox list = PlaceListBox.Make(_items, _text, Pick);
        list.MaxHeight = _text * LeastList;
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
        _page = _view.GetVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<ControlPanelViewModel>().FirstOrDefault();
        if (_page != null)
            _page.PropertyChanged += Selected;
        Refit();
        Take();
    }

    /// <summary>One drive is shown, or several at once: the list steers one, so with several it only says so.</summary>
    private void Selected(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(ControlPanelViewModel.HasMultipleBlocksSelected))
            Refresh();
    }

    private void End()
    {
        PlacesKnown.Changed -= Refresh;
        if (_panel != null)
            _panel.SizeChanged -= Resized;
        _timer.Stop();
        _timer.Interval = TimeSpan.FromSeconds(Waits);
        if (_page != null)
            _page.PropertyChanged -= Selected;
        _page = null;
        if (_holder == this)
            _holder = null;
    }

    /// <summary>No panel has the list, or one that is no longer on the screen.</summary>
    private static bool Free => _holder is not { InSight: true };

    /// <summary>It is on the screen: a ship's panel has the one for ships in it, a station's the one for gates, and the other isn't shown.</summary>
    private bool InSight => _view.GetVisualRoot() != null && (_view.GetVisualParent() as Visual)?.IsEffectivelyVisible != false;

    /// <summary>What it stands in is shown now, or not any more.</summary>
    public void Look()
    {
        if (_view.GetVisualRoot() != null)
            Take();
    }

    /// <summary>The list is this panel's from now on, if no other one has it.</summary>
    private void Take()
    {
        if (Free && InSight)
        {
            _holder = this;
            _waited = 0;
            _timer.Interval = TimeSpan.FromSeconds(Asks);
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
            if (InSight)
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
        bool several = _page is { HasMultipleBlocksSelected: true };
        bool there = mine && known && !several && list.Round > 0;
        PlacesHead head = there ? list.Head : new PlacesHead((string?)null);
        _view.IsVisible = mine;
        _box.IsVisible = there && (head.Only == null || list.Rows.Count > 0);
        _choice.Show(head.Finds);
        _buttons.View.IsVisible = !several;
        Say(_only, several ? PlaceTexts.OneDrive : !known ? PlaceTexts.OlderServer : there ? head.Only : _waited > 1.5 * Asks ? PlaceTexts.NoAnswer : null);
        Say(_empty, there ? head.Empty : null);
        Say(_more, there && head.More > 0 ? $"And {PlaceTexts.Count(head.More, "place")} more." : null);

        List<PlaceLine> before = _items.Select(i => i.Line).ToList();
        List<PlaceLine> lines = !there ? [] : keep && before.Count > 0 ? PlaceOrder.Held(before, list.Rows) : PlaceOrder.Lines(PlaceOrder.Folded(list.Rows, _gps, head.Goal), head.Only == null);
        _buttons.Gps(there ? list.Rows.Count(r => r.Gps == true) : 0, _gps);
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

    /// <summary>Puts the player's GPS entries into the list, or takes them out of it again.</summary>
    private void Unfold()
    {
        _gps = !_gps;
        Fill(keep: false);
        if (_gps && _items.FirstOrDefault(i => i.Row is { Gps: true }) is { } first) // (they stand last: out of sight in a long list)
            Dispatcher.UIThread.Post(() => _list.ScrollIntoView(first), DispatcherPriority.Background);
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

    /// <summary>In a narrow panel the distance stands under the name; and the list takes its share of a high one.</summary>
    private void Fit()
    {
        _list.MaxHeight = Math.Max(_text * LeastList, ShareOfPanel * (_panel?.Bounds.Height ?? 0));
        bool narrow = _view.Bounds.Width < _text * NarrowBelow;
        if (narrow == _narrow)
            return;
        _narrow = narrow;
        Fill(keep: true);
    }

    private static void Say(TextBlock line, string? text) => (line.Text, line.IsVisible) = (text, !string.IsNullOrEmpty(text));

    private TextBlock Words() => new() { FontSize = _text, TextWrapping = TextWrapping.Wrap };
}
