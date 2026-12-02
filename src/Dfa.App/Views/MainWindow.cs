using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Dfa.App.Controls;
using Dfa.Core.Engine;
using Dfa.Core.Models;
using Dfa.Core.Samples;
using Dfa.Core.Serialization;

namespace Dfa.App.Views;

public sealed class MainWindow : Window
{
    private DfaDocument _document = DfaSamples.EvenNumberOfA();
    private DfaDocument? _registration = DfaSamples.RomanianRegistration();
    private DfaDocument? _miniLexer = DfaSamples.IdentifierAndNumber();
    private readonly Stack<DfaDocument> _undo = new();
    private readonly Stack<DfaDocument> _redo = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private DfaRunner? _runner;
    private string? _selectedStateId;
    private string? _lastError;
    private TabControl _tabs = new();
    private DfaGraphCanvas _graph = new();
    private ComboBox _statePicker = new();
    private ComboBox _fromPicker = new();
    private ComboBox _toPicker = new();
    private ComboBox _samplePicker = new();
    private ComboBox _guessPicker = new();
    private TextBlock _guessFeedback = new();
    private int _guessCorrect;
    private int _guessTotal;
    private TextBox _stateName = new();
    private TextBox _stateDescription = new();
    private TextBox _alphabet = new();
    private TextBox _classes = new();
    private TextBox _transitionSymbol = new();
    private TextBlock _editorStatus = new();
    private TextBlock _transitionTable = new();
    private TextBox _simInput = new();
    private TextBlock _simStatus = new();
    private TextBlock _simBand = new();
    private TextBlock _simCurrent = new();
    private ListBox _executionRows = new();
    private TextBox _batchInput = new();
    private TextBlock _batchStatus = new();
    private TextBox _registrationInput = new();
    private TextBlock _registrationStatus = new();
    private TextBox _lexerInput = new();
    private TextBlock _lexerStatus = new();
    private int _speedMs = 600;

    private static readonly IBrush Ink = Brush("#233047");
    private static readonly IBrush Accent = Brush("#3157C8");
    private static readonly IBrush Muted = Brush("#68758A");
    private static readonly IBrush Panel = Brush("#F5F7FB");

    public MainWindow()
    {
        Title = "Simulator AFD · Limbaje Formale și Automate";
        Width = 1480; Height = 940; MinWidth = 1120; MinHeight = 760;
        Background = Brushes.White;
        _timer.Tick += (_, _) =>
        {
            if (_runner is null || !_runner.StepForward()) { StopTimer(); return; }
            RefreshSimulation();
            if (_runner.IsAtEnd) StopTimer();
        };
        Content = BuildShell();
        RefreshAll();
    }

    private Control BuildShell()
    {
        var shell = new DockPanel { LastChildFill = true, Margin = new Thickness(18) };
        var header = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 12) };
        header.Children.Add(new TextBlock { Text = "SIMULATOR DE AUTOMATE FINITE DETERMINISTE", FontSize = 11,
            FontWeight = FontWeight.Bold, Foreground = Accent });
        header.Children.Add(new TextBlock { Text = "Construiește. Simulează. Înțelege.", FontSize = 27, FontWeight = FontWeight.Bold, Foreground = Ink });
        header.Children.Add(new TextBlock { Text = "Editor AFD, execuție pas cu pas și două aplicații reale construite pe același motor.",
            FontSize = 13, Foreground = Muted });
        DockPanel.SetDock(header, Dock.Top); shell.Children.Add(header);

        _tabs = new TabControl();
        _tabs.Items.Add(new TabItem { Header = "Editor AFD", Content = BuildEditorTab() });
        _tabs.Items.Add(new TabItem { Header = "Simulator", Content = BuildSimulatorTab() });
        _tabs.Items.Add(new TabItem { Header = "Testare în lot", Content = BuildBatchTab() });
        _tabs.Items.Add(new TabItem { Header = "A1 · Înmatriculare", Content = BuildRegistrationTab() });
        _tabs.Items.Add(new TabItem { Header = "A3 · Mini-lexer", Content = BuildLexerTab() });
        shell.Children.Add(_tabs);
        return shell;
    }

    private Control BuildEditorTab()
    {
        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("*, 400"), ColumnSpacing = 14 };
        var graphCard = Card();
        var graphHeader = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 10) };
        graphHeader.Children.Add(new TextBlock { Text = "Graful automatului", FontWeight = FontWeight.Bold, FontSize = 17, Foreground = Ink });
        graphHeader.Children.Add(new TextBlock { Text = "clic pe spațiu liber: adaugă stare · trage un nod: mută", FontSize = 11, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
        graphCard.Children.Add(graphHeader);
        var graphScroll = new ScrollViewer { Content = _graph, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Height = 590 };
        graphCard.Children.Add(graphScroll);
        _graph.StateSelected += id => { _selectedStateId = id; RefreshEditorSelectors(); LoadSelectedState(); _graph.Display(_document, _selectedStateId); };
        _graph.AddRequested += (x, y) => Mutate(() =>
        {
            var i = 0; string name;
            do { name = $"q{i++}"; } while (_document.Automaton.States.Any(s => s.Name == name));
            var state = new DfaState { Name = name };
            _document.Automaton.States.Add(state);
            _document.Layout[state.Id] = new StateLayout { X = x, Y = y, Description = "Stare nouă" };
            if (string.IsNullOrEmpty(_document.Automaton.InitialStateId)) _document.Automaton.InitialStateId = state.Id;
            _selectedStateId = state.Id;
        }, "Stare adăugată.");
        _graph.StateDragStarted += () => PushUndoSnapshot();
        _graph.StateDragCompleted += () => { _redo.Clear(); _graph.Display(_document, _selectedStateId); UpdateEditorStatus("Poziția stării a fost actualizată."); };

        var editor = Card();
        editor.Children.Add(Heading("Editor și proprietăți"));
        editor.Children.Add(Label("Exemplu predefinit"));
        _samplePicker = Combo(["Număr par de a", "Începe cu a", "Se termină în ab", "Conține aba", "Binar divizibil cu 3", "Lungime multiplu de 3", "A1 · Număr de înmatriculare", "A3 · Identificatori și numere"]);
        _samplePicker.SelectedIndex = 0;
        _samplePicker.SelectionChanged += (_, _) => LoadSelectedSample(); editor.Children.Add(_samplePicker);
        var historyButtons = Row(Button("Undo", () => Undo()), Button("Redo", () => Redo()), Button("Stare nouă", () => AddStateNearCenter()));
        editor.Children.Add(historyButtons);
        editor.Children.Add(new Divider());
        editor.Children.Add(Heading("Starea selectată"));
        _statePicker = Combo([]); _statePicker.SelectionChanged += (_, _) =>
        {
            var name = _statePicker.SelectedItem as string;
            _selectedStateId = _document.Automaton.States.FirstOrDefault(s => s.Name == name)?.Id;
            LoadSelectedState(); _graph.Display(_document, _selectedStateId);
        };
        editor.Children.Add(Label("Stare")); editor.Children.Add(_statePicker);
        _stateName = new TextBox { Watermark = "Nume (ex. q0)" }; editor.Children.Add(Label("Redenumește")); editor.Children.Add(_stateName);
        _stateDescription = new TextBox { Watermark = "Descrierea informației memorate", AcceptsReturn = true, Height = 54, TextWrapping = TextWrapping.Wrap };
        editor.Children.Add(Label("Semnificația stării")); editor.Children.Add(_stateDescription);
        editor.Children.Add(Row(Button("Aplică numele/descrierea", ApplyStateProperties), Button("Șterge", DeleteSelectedState)));
        editor.Children.Add(Row(Button("Setează inițială", SetSelectedInitial), Button("Finală / nefinală", ToggleSelectedFinal)));
        editor.Children.Add(new Divider());
        editor.Children.Add(Heading("Alfabet și clase de simboluri"));
        _alphabet = new TextBox { Watermark = "a, b sau LETTER, DIGIT", AcceptsReturn = false };
        _classes = new TextBox { Watermark = "LETTER=ABCDEFGHIJKLMNOPQRSTUVWXYZ\nDIGIT=0123456789\nSPACE=\\s", AcceptsReturn = true, Height = 66 };
        editor.Children.Add(Label("Alfabet Σ · etichete separate prin virgulă")); editor.Children.Add(_alphabet);
        editor.Children.Add(Label("Clase · câte o linie NUME=caractere")); editor.Children.Add(_classes);
        editor.Children.Add(Button("Aplică alfabetul și clasele", ApplyAlphabet));
        editor.Children.Add(new Divider());
        editor.Children.Add(Heading("Tranziție δ"));
        _fromPicker = Combo([]); _toPicker = Combo([]);
        editor.Children.Add(Label("Din stare")); editor.Children.Add(_fromPicker);
        editor.Children.Add(Label("Simbol / clasă (separă mai multe prin virgulă)"));
        _transitionSymbol = new TextBox { Watermark = "a sau DIGIT" }; editor.Children.Add(_transitionSymbol);
        editor.Children.Add(Label("În stare")); editor.Children.Add(_toPicker);
        editor.Children.Add(Button("Adaugă tranziția", AddTransition));
        editor.Children.Add(Button("Șterge tranziția selectată (din / simbol)", DeleteTransition));
        editor.Children.Add(Button("Completează cu stare-capcană", CompleteTrap));
        editor.Children.Add(new Divider());
        editor.Children.Add(Heading("Tabelul de tranziții δ"));
        _transitionTable = new TextBlock { FontFamily = new FontFamily("Consolas"), FontSize = 11, TextWrapping = TextWrapping.Wrap, Foreground = Ink };
        editor.Children.Add(new Border { Background = Panel, CornerRadius = new CornerRadius(7), Padding = new Thickness(8), Child = _transitionTable });
        editor.Children.Add(Row(Button("Salvează JSON", SaveJson), Button("Încarcă JSON", LoadJson)));
        _editorStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Muted, FontSize = 11 };
        editor.Children.Add(_editorStatus);
        layout.Children.Add(graphCard);
        var editorScroll = new ScrollViewer { Content = editor, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        Grid.SetColumn(editorScroll, 1); layout.Children.Add(editorScroll);
        return layout;
    }

    private Control BuildSimulatorTab()
    {
        var panel = new StackPanel { Spacing = 12, Margin = new Thickness(8) };
        panel.Children.Add(Heading("Simulare simbol cu simbol"));
        panel.Children.Add(new TextBlock { Text = "Motorul calculează lista pașilor o singură dată. Pas înapoi doar mută cursorul, astfel încât execuția rămâne reproductibilă.", Foreground = Muted, TextWrapping = TextWrapping.Wrap });
        var inputRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*, Auto, Auto"), ColumnSpacing = 8 };
        _simInput = new TextBox { Watermark = "Cuvânt de intrare (gol = ε)" };
        inputRow.Children.Add(_simInput);
        var startButton = Button("Pornește", StartSimulation); Grid.SetColumn(startButton, 1); inputRow.Children.Add(startButton);
        var sampleButton = Button("Încarcă exemplul", () => { _simInput.Text = "abba"; StartSimulation(); });
        Grid.SetColumn(sampleButton, 2); inputRow.Children.Add(sampleButton);
        panel.Children.Add(inputRow);
        _simBand = new TextBlock { FontSize = 19, FontWeight = FontWeight.Bold, Foreground = Ink };
        panel.Children.Add(new Border { Background = Panel, CornerRadius = new CornerRadius(8), Padding = new Thickness(12), Child = _simBand });
        panel.Children.Add(Row(Button("|◀ Reset", ResetSimulation), Button("◀ Pas înapoi", StepBack), Button("Pas înainte ▶", StepForward), Button("Rulează până la final", RunToEnd), Button("▶ Play / Pauză", TogglePlay)));
        panel.Children.Add(Heading("Modul Ghicește · încearcă să prezici starea următoare"));
        _guessPicker = Combo([]);
        _guessFeedback = new TextBlock { Text = "Scor: 0/0", Foreground = Muted, TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(Row(Label("În ce stare ajunge automatul?"), _guessPicker, Button("Verifică predicția și avansează", GuessAndStep)));
        panel.Children.Add(_guessFeedback);
        var speed = Combo(["Rapid · 250 ms", "Normal · 600 ms", "Lent · 1200 ms"]); speed.SelectedIndex = 1;
        speed.SelectionChanged += (_, _) => { _speedMs = speed.SelectedIndex switch { 0 => 250, 2 => 1200, _ => 600 }; _timer.Interval = TimeSpan.FromMilliseconds(_speedMs); };
        panel.Children.Add(Row(Label("Viteză:"), speed));
        _simCurrent = new TextBlock { FontSize = 13, Foreground = Accent, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(_simCurrent);
        _simStatus = new TextBlock { FontSize = 14, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, Foreground = Ink };
        panel.Children.Add(_simStatus);
        panel.Children.Add(Heading("Tabelul de execuție"));
        _executionRows = new ListBox { Height = 330, FontFamily = new FontFamily("Consolas"), FontSize = 12 };
        panel.Children.Add(_executionRows);
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    }

    private Control BuildBatchTab()
    {
        var panel = new StackPanel { Spacing = 10, Margin = new Thickness(12), MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.Add(Heading("Testare în lot"));
        panel.Children.Add(new TextBlock { Text = "Scrie câte un test pe linie: +șir pentru ACCEPTAT, -șir pentru RESPINS. O linie cu doar + sau - reprezintă cuvântul vid. Lista este salvată în documentul AFD.", Foreground = Muted, TextWrapping = TextWrapping.Wrap });
        _batchInput = new TextBox { AcceptsReturn = true, Height = 220, Text = "+\n+bb\n+abba\n-a\n-bab", FontFamily = new FontFamily("Consolas") };
        panel.Children.Add(_batchInput);
        panel.Children.Add(Row(Button("Rulează testele", RunBatch), Button("Încarcă testele exemplului", () => LoadBatchIntoEditor())));
        _batchStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Ink };
        panel.Children.Add(_batchStatus);
        return panel;
    }

    private Control BuildRegistrationTab()
    {
        var p = BuildRealAppPanel("A1 · Validator de numere de înmatriculare", "Format simplificat din specificație: B + 2 sau 3 cifre, ori un cod de două litere + exact 2 cifre, apoi spațiu și trei litere A–Z.", out _registrationInput, out _registrationStatus,
            "Exemple: B 123 ABC · CJ 12 ABC · IS 07 XYZ");
        _registrationInput.TextChanged += (_, _) => ValidateRealInput(_registration!, _registrationInput, _registrationStatus, "Număr de înmatriculare");
        return p;
    }

    private Control BuildLexerTab()
    {
        var p = BuildRealAppPanel("A3 · Mini-lexer pentru identificatori și numere", "Recunoaște identificatori, numere întregi semnate și numere zecimale. Automatul folosește stări finale diferite pentru fiecare categorie.", out _lexerInput, out _lexerStatus,
            "Exemple: _x1 · suma · 42 · -7 · 3.14");
        _lexerInput.TextChanged += (_, _) => ValidateRealInput(_miniLexer!, _lexerInput, _lexerStatus, "Token");
        return p;
    }

    private Control BuildRealAppPanel(string title, string description, out TextBox input, out TextBlock status, string examples)
    {
        var panel = new StackPanel { Spacing = 13, Margin = new Thickness(18), MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.Add(Heading(title));
        panel.Children.Add(new TextBlock { Text = description, Foreground = Muted, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = examples, Foreground = Accent, FontSize = 12 });
        input = new TextBox { Watermark = "Tastează pentru validare live", FontSize = 18, MinWidth = 460 };
        panel.Children.Add(input);
        status = new TextBlock { Text = "Aștept intrarea…", FontSize = 17, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(status);
        panel.Children.Add(Button("Arată automatul în editor", () =>
        {
            var sample = title.StartsWith("A1", StringComparison.Ordinal) ? _registration! : _miniLexer!;
            SetDocument(sample.Clone()); _tabs.SelectedIndex = 0;
        }));
        return panel;
    }

    private void ValidateRealInput(DfaDocument sample, TextBox input, TextBlock status, string kind)
    {
        var value = input.Text ?? "";
        if (value.Length == 0) { status.Text = "Aștept intrarea…"; status.Foreground = Muted; return; }
        var result = DfaRunner.Evaluate(sample.Automaton, value);
        var currentState = sample.Automaton.States.FirstOrDefault(x => x.Id == result.FinalStateId);
        var stateDescription = currentState is not null && sample.Layout.TryGetValue(currentState.Id, out var stateLayout)
            ? stateLayout.Description : "";
        status.Text = result.Accepted
            ? $"✓ VALID · {kind}: {RecognizedKind(sample, result.FinalStateId)}"
            : $"✗ INVALID / INCOMPLET · {result.Explanation} {stateDescription}";
        status.Foreground = result.Accepted ? Brush("#18834F") : Brush("#B42318");
    }

    private static string RecognizedKind(DfaDocument doc, string stateId)
    {
        var state = doc.Automaton.States.First(x => x.Id == stateId);
        return state.FinalLabel ?? state.Name;
    }

    private void LoadSelectedSample()
    {
        if (_samplePicker.SelectedItem is not string name) return;
        var sample = DfaSamples.All().FirstOrDefault(x => x.Automaton.Name == name || x.Automaton.Name.StartsWith(name, StringComparison.Ordinal));
        if (sample is null)
        {
            sample = name switch
            {
                "A1 · Număr de înmatriculare" => DfaSamples.RomanianRegistration(),
                "A3 · Identificatori și numere" => DfaSamples.IdentifierAndNumber(),
                _ => DfaSamples.All().FirstOrDefault(x => x.Automaton.Name.Contains(name, StringComparison.Ordinal))
            };
        }
        if (sample is not null) SetDocument(sample.Clone());
    }

    private void SetDocument(DfaDocument document)
    {
        StopTimer(); _document = document; _selectedStateId = document.Automaton.InitialStateId;
        _runner = null; _undo.Clear(); _redo.Clear(); _guessCorrect = 0; _guessTotal = 0; RefreshAll();
        if (_batchInput is not null) LoadBatchIntoEditor();
    }

    private void RefreshAll()
    {
        _graph.Display(_document, _runner?.CurrentStep.StateAfter ?? _selectedStateId);
        RefreshEditorSelectors(); RefreshTransitionTable(); LoadSelectedState();
        RefreshSimulation();
        if (_batchInput is not null && string.IsNullOrWhiteSpace(_batchInput.Text)) LoadBatchIntoEditor();
    }

    private void RefreshEditorSelectors()
    {
        var names = _document.Automaton.States.Select(x => x.Name).ToList();
        FillCombo(_statePicker, names, SelectedState()?.Name);
        FillCombo(_fromPicker, names, names.FirstOrDefault());
        FillCombo(_toPicker, names, names.LastOrDefault());
        FillCombo(_guessPicker, names, names.FirstOrDefault());
        _alphabet.Text = string.Join(", ", _document.Automaton.Alphabet);
        _classes.Text = string.Join(Environment.NewLine, _document.Automaton.SymbolClasses.Select(x => $"{x.Name}={x.Characters}"));
    }

    private void LoadSelectedState()
    {
        var state = SelectedState();
        if (state is null) { _stateName.Text = ""; _stateDescription.Text = ""; return; }
        _stateName.Text = state.Name;
        _stateDescription.Text = _document.Layout.GetValueOrDefault(state.Id)?.Description ?? "";
    }

    private DfaState? SelectedState() => _document.Automaton.States.FirstOrDefault(s => s.Id == _selectedStateId);

    private void RefreshTransitionTable()
    {
        var lines = new List<string> { "stare  | " + string.Join(" | ", _document.Automaton.Alphabet) };
        foreach (var state in _document.Automaton.States)
        {
            var cells = _document.Automaton.Alphabet.Select(symbol =>
            {
                var tr = _document.Automaton.Transitions.FirstOrDefault(t => t.SourceId == state.Id && t.Symbol == symbol);
                return tr is null ? "—" : _document.Automaton.States.FirstOrDefault(s => s.Id == tr.DestinationId)?.Name ?? "?";
            });
            lines.Add($"{(state.Id == _document.Automaton.InitialStateId ? "→" : " ")}{(state.IsFinal ? "*" : " ")}{state.Name} | " + string.Join(" | ", cells));
        }
        _transitionTable.Text = string.Join(Environment.NewLine, lines);
    }

    private void Mutate(Action change, string success)
    {
        var hadSimulation = _runner is not null;
        PushUndoSnapshot();
        try
        {
            change();
            var validation = DfaValidator.Validate(_document.Automaton);
            var errors = validation.Errors.ToList();
            if (errors.Count > 0) throw new InvalidOperationException(string.Join(" ", errors.Select(x => x.Message)));
            _redo.Clear(); _runner = null; _guessCorrect = 0; _guessTotal = 0; StopTimer(); RefreshAll();
            UpdateEditorStatus(success + (hadSimulation ? " Simularea activă a fost resetată automat." : ""));
        }
        catch (Exception ex)
        {
            if (_undo.Count > 0) { _document = _undo.Pop(); _selectedStateId = _document.Automaton.InitialStateId; }
            RefreshAll(); UpdateEditorStatus("Operație anulată: " + ex.Message, true);
        }
    }

    private void PushUndoSnapshot() => _undo.Push(_document.Clone());
    private void Undo()
    {
        if (_undo.Count == 0) return; _redo.Push(_document.Clone()); _document = _undo.Pop();
        _selectedStateId = _document.Automaton.States.FirstOrDefault()?.Id; _runner = null; RefreshAll(); UpdateEditorStatus("Undo.");
    }
    private void Redo()
    {
        if (_redo.Count == 0) return; _undo.Push(_document.Clone()); _document = _redo.Pop();
        _selectedStateId = _document.Automaton.States.FirstOrDefault()?.Id; _runner = null; RefreshAll(); UpdateEditorStatus("Redo.");
    }

    private void AddStateNearCenter()
    {
        Mutate(() =>
        {
            var n = 0; string name; do { name = $"q{n++}"; } while (_document.Automaton.States.Any(x => x.Name == name));
            var state = new DfaState { Name = name }; _document.Automaton.States.Add(state);
            _document.Layout[state.Id] = new StateLayout { X = 300 + (_document.Automaton.States.Count % 3) * 125,
                Y = 170 + (_document.Automaton.States.Count / 3) * 115, Description = "Stare nouă" };
            if (string.IsNullOrWhiteSpace(_document.Automaton.InitialStateId)) _document.Automaton.InitialStateId = state.Id;
            _selectedStateId = state.Id;
        }, "Stare adăugată.");
    }

    private void ApplyStateProperties()
    {
        var state = SelectedState(); if (state is null) { UpdateEditorStatus("Selectează o stare.", true); return; }
        Mutate(() =>
        {
            var name = (_stateName.Text ?? "").Trim();
            if (name.Length == 0) throw new InvalidOperationException("Numele stării nu poate fi gol.");
            state.Name = name;
            if (!_document.Layout.TryGetValue(state.Id, out var layout)) _document.Layout[state.Id] = layout = new StateLayout();
            layout.Description = _stateDescription.Text ?? "";
        }, "Proprietățile stării au fost salvate.");
    }

    private void DeleteSelectedState()
    {
        var state = SelectedState(); if (state is null) return;
        Mutate(() =>
        {
            _document.Automaton.States.RemoveAll(x => x.Id == state.Id);
            _document.Automaton.Transitions.RemoveAll(x => x.SourceId == state.Id || x.DestinationId == state.Id);
            _document.Layout.Remove(state.Id);
            if (_document.Automaton.InitialStateId == state.Id)
                _document.Automaton.InitialStateId = _document.Automaton.States.FirstOrDefault()?.Id ?? "";
            _selectedStateId = _document.Automaton.States.FirstOrDefault()?.Id;
        }, "Starea a fost ștearsă împreună cu tranzițiile ei.");
    }

    private void SetSelectedInitial()
    {
        var state = SelectedState(); if (state is null) return;
        Mutate(() => _document.Automaton.InitialStateId = state.Id, $"{state.Name} este acum starea inițială.");
    }

    private void ToggleSelectedFinal()
    {
        var state = SelectedState(); if (state is null) return;
        Mutate(() => { state.IsFinal = !state.IsFinal; state.FinalLabel = state.IsFinal ? "Finală" : null; }, "Tipul stării a fost actualizat.");
    }

    private void ApplyAlphabet()
    {
        Mutate(() =>
        {
            var classes = new List<SymbolClass>();
            foreach (var rawLine in (_classes.Text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.TrimStart();
                var pair = line.Split('=', 2);
                if (pair.Length != 2 || pair[0].Trim().Length == 0) throw new InvalidOperationException($"Definiție de clasă invalidă: {line}");
                var characters = pair[1].Replace("\\s", " ", StringComparison.Ordinal).Replace("\\t", "\t", StringComparison.Ordinal);
                if (characters.Length == 0) throw new InvalidOperationException($"Clasa «{pair[0].Trim()}» nu conține caractere.");
                classes.Add(new SymbolClass { Name = pair[0].Trim(), Characters = characters });
            }
            var labels = (_alphabet.Text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.Ordinal).ToList();
            _document.Automaton.Alphabet = labels; _document.Automaton.SymbolClasses = classes;
            if (_document.Automaton.Transitions.Any(t => !labels.Contains(t.Symbol, StringComparer.Ordinal)))
                throw new InvalidOperationException("Alfabetul nu poate elimina simboluri folosite deja în tranziții.");
        }, "Alfabetul și clasele au fost actualizate.");
    }

    private void AddTransition()
    {
        var from = _document.Automaton.States.FirstOrDefault(x => x.Name == _fromPicker.SelectedItem as string);
        var to = _document.Automaton.States.FirstOrDefault(x => x.Name == _toPicker.SelectedItem as string);
        if (from is null || to is null) { UpdateEditorStatus("Adaugă și selectează stările întâi.", true); return; }
        var symbols = (_transitionSymbol.Text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (symbols.Length == 0) { UpdateEditorStatus("Introdu un simbol sau o clasă.", true); return; }
        Mutate(() =>
        {
            foreach (var symbol in symbols)
            {
                if (!_document.Automaton.Alphabet.Contains(symbol, StringComparer.Ordinal))
                    throw new InvalidOperationException($"«{symbol}» nu aparține alfabetului. Adaugă-l în Σ mai întâi.");
                if (_document.Automaton.Transitions.Any(t => t.SourceId == from.Id && t.Symbol == symbol))
                    throw new InvalidOperationException($"Din {from.Name} există deja o tranziție pentru «{symbol}». Șterge-o înainte de a crea alta.");
                _document.Automaton.Transitions.Add(new DfaTransition { SourceId = from.Id, Symbol = symbol, DestinationId = to.Id });
            }
        }, "Tranziția a fost adăugată.");
    }

    private void DeleteTransition()
    {
        var from = _document.Automaton.States.FirstOrDefault(x => x.Name == _fromPicker.SelectedItem as string);
        var symbol = (_transitionSymbol.Text ?? "").Trim();
        if (from is null || symbol.Length == 0) return;
        Mutate(() => _document.Automaton.Transitions.RemoveAll(t => t.SourceId == from.Id && t.Symbol == symbol), "Tranziția a fost ștearsă.");
    }

    private void CompleteTrap()
    {
        Mutate(() => DfaOperations.CompleteWithTrap(_document.Automaton), "Automatul a fost completat cu o stare-capcană. Clasele au fost extinse în simboluri concrete.");
    }

    private async void SaveJson()
    {
        try
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "data"); Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "automat-curent.dfa.json");
            await File.WriteAllTextAsync(path, DfaJson.Serialize(_document));
            UpdateEditorStatus($"Automat salvat în: {path}");
        }
        catch (Exception ex) { UpdateEditorStatus("Eroare la salvare: " + ex.Message, true); }
    }

    private async void LoadJson()
    {
        try
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "data");
            var path = Path.Combine(dir, "automat-curent.dfa.json");
            if (!File.Exists(path)) throw new FileNotFoundException("Nu există încă fișier salvat. Folosește Salvează JSON mai întâi.", path);
            var loaded = DfaJson.Deserialize(await File.ReadAllTextAsync(path));
            var validation = DfaValidator.Validate(loaded.Automaton);
            if (!validation.IsValid) throw new InvalidDataException(string.Join(" ", validation.Errors.Select(x => x.Message)));
            SetDocument(loaded); UpdateEditorStatus("Automatul a fost încărcat.");
        }
        catch (Exception ex) { UpdateEditorStatus("Eroare la încărcare: " + ex.Message, true); }
    }

    private void StartSimulation()
    {
        StopTimer(); _guessCorrect = 0; _guessTotal = 0;
        if (_guessFeedback is not null) _guessFeedback.Text = "Scor: 0/0";
        try { _runner = new DfaRunner(_document.Automaton, _simInput.Text ?? ""); RefreshSimulation(); }
        catch (Exception ex) { _simStatus.Text = "Nu se poate porni simularea: " + ex.Message; _simStatus.Foreground = Brush("#B42318"); }
    }
    private void StepForward() { if (_runner?.StepForward() == true) RefreshSimulation(); }
    private void GuessAndStep()
    {
        if (_runner is null) { StartSimulation(); if (_runner is null) return; }
        if (_runner.IsAtEnd) { _guessFeedback.Text = $"Scor final: {_guessCorrect}/{_guessTotal}. Resetează simularea pentru o rundă nouă."; return; }
        var expectedId = _runner.Steps[_runner.CurrentStepIndex + 1].StateAfter;
        var guessedName = _guessPicker.SelectedItem as string;
        var expectedName = _document.Automaton.States.FirstOrDefault(s => s.Id == expectedId)?.Name ?? expectedId;
        _guessTotal++;
        if (_document.Automaton.States.FirstOrDefault(s => s.Name == guessedName)?.Id == expectedId) _guessCorrect++;
        _guessFeedback.Text = $"{(_document.Automaton.States.FirstOrDefault(s => s.Name == guessedName)?.Id == expectedId ? "✓ Corect" : "✗ Nu chiar")}: starea următoare este {expectedName}. Scor: {_guessCorrect}/{_guessTotal}.";
        _guessFeedback.Foreground = _document.Automaton.States.FirstOrDefault(s => s.Name == guessedName)?.Id == expectedId ? Brush("#18834F") : Brush("#B42318");
        _runner.StepForward(); RefreshSimulation();
    }
    private void StepBack() { if (_runner?.StepBack() == true) RefreshSimulation(); }
    private void ResetSimulation() { StopTimer(); _runner?.Reset(); _guessCorrect = 0; _guessTotal = 0; _guessFeedback.Text = "Scor: 0/0"; RefreshSimulation(); }
    private void RunToEnd() { StopTimer(); _runner?.RunToEnd(); RefreshSimulation(); }
    private void TogglePlay()
    {
        if (_runner is null) StartSimulation();
        if (_runner is null) return;
        if (_timer.IsEnabled) StopTimer(); else if (!_runner.IsAtEnd) { _timer.Interval = TimeSpan.FromMilliseconds(_speedMs); _timer.Start(); }
    }
    private void StopTimer() { if (_timer.IsEnabled) _timer.Stop(); }

    private void RefreshSimulation()
    {
        if (_simBand is null || _simStatus is null || _executionRows is null) return;
        if (_runner is null)
        {
            _simBand.Text = "Banda de intrare: introduce un cuvânt și apasă Pornește.";
            _simCurrent.Text = ""; _simStatus.Text = ""; _executionRows.Items.Clear();
            _graph.Display(_document, _selectedStateId); return;
        }
        var step = _runner.CurrentStep;
        var consumed = step.IsBlocked ? Math.Max(0, step.Number - 1) : step.Number;
        var chars = _runner.Input.Length == 0 ? "ε" : string.Join("   ", _runner.Input.Select((c, i) => i < consumed ? $"‹{c}›" : i == consumed ? $"[{c}]" : c.ToString()));
        _simBand.Text = $"BANDĂ   {chars}     ·     citite: {Math.Min(step.Number, _runner.Input.Length)}/{_runner.Input.Length}";
        var state = _document.Automaton.States.FirstOrDefault(x => x.Id == step.StateAfter)?.Name ?? step.StateAfter;
        _simCurrent.Text = $"Pas {step.Number} · simbol: {step.Read} · rest: {step.Remaining} · stare curentă: {state}";
        _simStatus.Text = _runner.IsAtEnd ? _runner.Result.Explanation : (step.IsBlocked ? step.Explanation ?? "Blocaj." : "Simulare în curs…");
        _simStatus.Foreground = _runner.IsAtEnd ? (_runner.Result.Accepted ? Brush("#18834F") : Brush("#B42318")) : Accent;
        _executionRows.Items.Clear();
        foreach (var row in _runner.Steps)
        {
            var before = _document.Automaton.States.FirstOrDefault(x => x.Id == row.StateBefore)?.Name ?? row.StateBefore;
            var after = _document.Automaton.States.FirstOrDefault(x => x.Id == row.StateAfter)?.Name ?? row.StateAfter;
            var mark = row.Number == _runner.CurrentStepIndex ? "▶ " : "  ";
            _executionRows.Items.Add($"{mark}{row.Number,2} | {row.Read,-5} | {row.Remaining,-18} | {before} → {after}{(row.IsBlocked ? " · BLOCAJ" : "")}");
        }
        _executionRows.SelectedIndex = _runner.CurrentStepIndex;
        var activeTransition = step.Number > 0 && !step.IsBlocked
            ? DfaValidator.FindTransition(_document.Automaton, step.StateBefore, step.Read[0])
            : null;
        _graph.Display(_document, step.StateAfter, activeTransition);
    }

    private void LoadBatchIntoEditor() => _batchInput.Text = string.Join(Environment.NewLine, _document.BatchTests.Select(t => (t.ExpectedAccepted ? "+" : "-") + t.Input));
    private void RunBatch()
    {
        try
        {
            var tests = new List<BatchTest>();
            foreach (var line in (_batchInput.Text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (line.Length == 0 || (line[0] != '+' && line[0] != '-')) throw new FormatException($"Linie invalidă: {line}. Folosește +șir sau -șir.");
                tests.Add(new BatchTest { ExpectedAccepted = line[0] == '+', Input = line[1..] });
            }
            _document.BatchTests = tests;
            var results = DfaOperations.RunBatch(_document);
            var passed = results.Count(x => x.Passed);
            _batchStatus.Text = $"Rezultat: {passed}/{results.Count} teste corecte" + Environment.NewLine + string.Join(Environment.NewLine,
                results.Select(x => $"{(x.Passed ? "✓" : "✗")} «{(x.Test.Input.Length == 0 ? "ε" : x.Test.Input)}» · așteptat {(x.Test.ExpectedAccepted ? "acceptat" : "respins")}, obținut {(x.ActualAccepted ? "acceptat" : "respins")} · {x.Explanation}"));
            _batchStatus.Foreground = passed == results.Count ? Brush("#18834F") : Brush("#B42318");
        }
        catch (Exception ex) { _batchStatus.Text = "Eroare: " + ex.Message; _batchStatus.Foreground = Brush("#B42318"); }
    }

    private void UpdateEditorStatus(string message, bool error = false)
    {
        if (_editorStatus is null) return;
        _editorStatus.Text = message; _editorStatus.Foreground = error ? Brush("#B42318") : Muted;
    }

    private static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static StackPanel Card() => new() { Margin = new Thickness(8), Background = Brushes.White, Spacing = 8 };
    private static Control Heading(string text) => new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeight.Bold, Foreground = Ink, Margin = new Thickness(0, 2, 0, 5) };
    private static Control Label(string text) => new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Muted, Margin = new Thickness(0, 3, 0, 1) };
    private static Control Divider() => new Border { Height = 1, Background = Brush("#E6EAF1"), Margin = new Thickness(0, 7) };
    private static ComboBox Combo(IEnumerable<string> items)
    {
        var combo = new ComboBox { MinWidth = 120, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var item in items) combo.Items.Add(item);
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        return combo;
    }
    private static void FillCombo(ComboBox combo, IEnumerable<string> values, string? selected)
    {
        if (combo is null) return;
        combo.SelectionChanged -= NoopSelection;
        combo.Items.Clear(); foreach (var value in values) combo.Items.Add(value);
        combo.SelectedItem = selected is not null && combo.Items.Contains(selected) ? selected : combo.Items.FirstOrDefault();
    }
    private static void NoopSelection(object? sender, SelectionChangedEventArgs e) { }
    private static Button Button(string text, Action action)
    {
        var button = new Button { Content = text, Margin = new Thickness(0, 2, 5, 2), Padding = new Thickness(11, 7),
            Background = Brush("#EDF2FF"), Foreground = Brush("#2448A5"), CornerRadius = new CornerRadius(6) };
        button.Click += (_, _) => action(); return button;
    }
    private static StackPanel Row(params Control[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        foreach (var control in controls) row.Children.Add(control);
        return row;
    }
}
