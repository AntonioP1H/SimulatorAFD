using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Dfa.Core.Models;

namespace Dfa.App.Controls;

public sealed class DfaGraphCanvas : Canvas
{
    private readonly Canvas _edges = new() { IsHitTestVisible = false };
    private readonly Canvas _nodes = new();
    private readonly Dictionary<string, Control> _nodeControls = new(StringComparer.Ordinal);
    private DfaDocument? _document;
    private string? _draggingId;
    private Point _dragOffset;
    private string? _highlightedState;
    private DfaTransition? _highlightedTransition;
    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#263248"));
    private static readonly IBrush Accent = new SolidColorBrush(Color.Parse("#3157C8"));
    private static readonly IBrush FinalBrush = new SolidColorBrush(Color.Parse("#E5F5EC"));

    public event Action<string>? StateSelected;
    public event Action<double, double>? AddRequested;
    public event Action? StateDragStarted;
    public event Action? StateDragCompleted;

    public DfaGraphCanvas()
    {
        Width = 760; Height = 560; Background = new SolidColorBrush(Color.Parse("#F7F9FC"));
        _edges.Width = Width; _edges.Height = Height; _nodes.Width = Width; _nodes.Height = Height;
        Children.Add(_edges); Children.Add(_nodes);
    }

    public void Display(DfaDocument document, string? highlightedState = null, DfaTransition? highlightedTransition = null)
    {
        _document = document; _highlightedState = highlightedState; _highlightedTransition = highlightedTransition;
        var maxX = document.Layout.Count == 0 ? 600 : document.Layout.Values.Max(x => x.X) + 190;
        var maxY = document.Layout.Count == 0 ? 420 : document.Layout.Values.Max(x => x.Y) + 145;
        Width = Math.Max(760, maxX); Height = Math.Max(560, maxY);
        _edges.Width = Width; _edges.Height = Height; _nodes.Width = Width; _nodes.Height = Height;
        _edges.Children.Clear(); _nodes.Children.Clear(); _nodeControls.Clear();
        DrawEdges(); DrawNodes();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.Source is Canvas && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            var p = e.GetPosition(this);
            AddRequested?.Invoke(Math.Max(12, p.X - 32), Math.Max(12, p.Y - 32));
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_document is null || _draggingId is null || !_document.Layout.TryGetValue(_draggingId, out var layout)) return;
        var p = e.GetPosition(this);
        layout.X = Math.Clamp(p.X - _dragOffset.X, 8, Width - 80);
        layout.Y = Math.Clamp(p.Y - _dragOffset.Y, 8, Height - 80);
        if (_nodeControls.TryGetValue(_draggingId, out var node)) { SetLeft(node, layout.X); SetTop(node, layout.Y); }
        DrawEdges();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_draggingId is not null)
        {
            _draggingId = null; e.Pointer.Capture(null); StateDragCompleted?.Invoke(); e.Handled = true;
        }
    }

    private void DrawEdges()
    {
        _edges.Children.Clear(); if (_document is null) return;
        var states = _document.Automaton.States.ToDictionary(x => x.Id, StringComparer.Ordinal);
        foreach (var group in _document.Automaton.Transitions.GroupBy(x => (x.SourceId, x.DestinationId)))
        {
            if (!states.ContainsKey(group.Key.SourceId) || !states.ContainsKey(group.Key.DestinationId)) continue;
            var source = _document.Layout.GetValueOrDefault(group.Key.SourceId) ?? new StateLayout();
            var target = _document.Layout.GetValueOrDefault(group.Key.DestinationId) ?? new StateLayout();
            var label = string.Join(", ", group.Select(x => x.Symbol));
            var active = group.Any(t => ReferenceEquals(t, _highlightedTransition));
            var edgeBrush = active ? Accent : Ink;
            if (group.Key.SourceId == group.Key.DestinationId)
            {
                var loop = new TextBlock { Text = $"↻ {label}", FontWeight = FontWeight.SemiBold, Foreground = edgeBrush };
                SetLeft(loop, source.X + 36); SetTop(loop, source.Y - 26); _edges.Children.Add(loop); continue;
            }
            var sx = source.X + 32; var sy = source.Y + 32; var tx = target.X + 32; var ty = target.Y + 32;
            var dx = tx - sx; var dy = ty - sy; var len = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            var ux = dx / len; var uy = dy / len;
            _edges.Children.Add(new Line { StartPoint = new Point(sx + ux * 34, sy + uy * 34),
                EndPoint = new Point(tx - ux * 38, ty - uy * 38), Stroke = edgeBrush, StrokeThickness = active ? 3 : 1.7 });
            var arrow = new TextBlock { Text = "›", FontSize = 24, Foreground = edgeBrush };
            SetLeft(arrow, tx - ux * 44 - 6); SetTop(arrow, ty - uy * 44 - 14); _edges.Children.Add(arrow);
            var text = new Border { Background = Brushes.White, BorderBrush = active ? Accent : new SolidColorBrush(Color.Parse("#D6DEEB")),
                BorderThickness = new Thickness(active ? 2 : 1), CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1),
                Child = new TextBlock { Text = label, FontSize = 12, Foreground = Ink } };
            SetLeft(text, (sx + tx) / 2 - 18); SetTop(text, (sy + ty) / 2 - 23); _edges.Children.Add(text);
        }
    }

    private void DrawNodes()
    {
        if (_document is null) return;
        foreach (var state in _document.Automaton.States)
        {
            var content = new StackPanel { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Spacing = 1 };
            if (state.Id == _document.Automaton.InitialStateId)
                content.Children.Add(new TextBlock { Text = "→ start", FontSize = 9, Foreground = Accent, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center });
            content.Children.Add(new TextBlock { Text = state.Name, FontWeight = FontWeight.Bold, FontSize = 13,
                Foreground = Ink, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center });
            if (!string.IsNullOrWhiteSpace(state.FinalLabel))
                content.Children.Add(new TextBlock { Text = state.FinalLabel, FontSize = 8,
                    Foreground = new SolidColorBrush(Color.Parse("#218653")), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center });
            var inner = new Border { Width = 58, Height = 58, CornerRadius = new CornerRadius(30),
                BorderBrush = state.IsFinal ? new SolidColorBrush(Color.Parse("#218653")) : Brushes.Transparent,
                BorderThickness = state.IsFinal ? new Thickness(2) : new Thickness(0), Padding = new Thickness(3),
                Background = state.IsFinal ? FinalBrush : Brushes.White, Child = content };
            var node = new Border { Width = 66, Height = 66, CornerRadius = new CornerRadius(34), Padding = new Thickness(3),
                BorderThickness = new Thickness(_highlightedState == state.Id ? 4 : 2),
                BorderBrush = _highlightedState == state.Id ? Accent : Ink, Background = Brushes.White,
                Child = inner, Cursor = new Cursor(StandardCursorType.Hand) };
            node.PointerPressed += (_, e) =>
            {
                StateSelected?.Invoke(state.Id);
                if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                {
                    _draggingId = state.Id; var p = e.GetPosition(this);
                    var pos = _document.Layout.GetValueOrDefault(state.Id) ?? new StateLayout();
                    _dragOffset = new Point(p.X - pos.X, p.Y - pos.Y); StateDragStarted?.Invoke();
                    e.Pointer.Capture(this); e.Handled = true;
                }
            };
            var position = _document.Layout.GetValueOrDefault(state.Id) ?? new StateLayout();
            SetLeft(node, position.X); SetTop(node, position.Y); _nodeControls[state.Id] = node; _nodes.Children.Add(node);
            var description = _document.Layout.GetValueOrDefault(state.Id)?.Description;
            if (!string.IsNullOrWhiteSpace(description))
            {
                var caption = new TextBlock { Text = description, Width = 128, FontSize = 9, Foreground = new SolidColorBrush(Color.Parse("#68758A")),
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap, TextAlignment = Avalonia.Media.TextAlignment.Center };
                SetLeft(caption, position.X - 30); SetTop(caption, position.Y + 67); _nodes.Children.Add(caption);
            }
        }
    }
}
