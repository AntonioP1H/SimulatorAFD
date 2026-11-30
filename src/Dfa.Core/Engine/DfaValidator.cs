using Dfa.Core.Models;

namespace Dfa.Core.Engine;

public enum IssueSeverity { Error, Warning, Information }
public sealed record DfaValidationIssue(IssueSeverity Severity, string Code, string Message);
public sealed record DfaValidationResult(IReadOnlyList<DfaValidationIssue> Issues)
{
    public bool IsValid => Issues.All(x => x.Severity != IssueSeverity.Error);
    public IEnumerable<DfaValidationIssue> Errors => Issues.Where(x => x.Severity == IssueSeverity.Error);
}

public static class DfaValidator
{
    public static DfaValidationResult Validate(DfaDefinition dfa)
    {
        var issues = new List<DfaValidationIssue>();
        var ids = dfa.States.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var group in dfa.States.GroupBy(x => x.Id, StringComparer.Ordinal).Where(g => g.Count() > 1))
            issues.Add(new(IssueSeverity.Error, "DUPLICATE_STATE_ID", $"Identificatorul intern «{group.Key}» este folosit de mai multe stări."));
        foreach (var group in dfa.States.GroupBy(x => x.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
            issues.Add(new(IssueSeverity.Error, "DUPLICATE_STATE_NAME", $"Numele stării «{group.Key}» este folosit de mai multe ori."));
        if (dfa.States.Count == 0) issues.Add(new(IssueSeverity.Error, "NO_STATES", "Automatul nu are nicio stare."));
        if (string.IsNullOrWhiteSpace(dfa.InitialStateId) || !ids.Contains(dfa.InitialStateId))
            issues.Add(new(IssueSeverity.Error, "NO_INITIAL", "Automatul nu are o stare inițială validă."));

        foreach (var group in dfa.SymbolClasses.GroupBy(x => x.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
            issues.Add(new(IssueSeverity.Error, "DUPLICATE_CLASS", $"Clasa de simboluri «{group.Key}» este definită de mai multe ori."));
        foreach (var symbolClass in dfa.SymbolClasses.Where(x => string.IsNullOrWhiteSpace(x.Name) || string.IsNullOrEmpty(x.Characters)))
            issues.Add(new(IssueSeverity.Error, "EMPTY_CLASS", "O clasă de simboluri trebuie să aibă nume și cel puțin un caracter."));
        foreach (var group in dfa.Alphabet.GroupBy(x => x, StringComparer.Ordinal).Where(g => g.Count() > 1))
            issues.Add(new(IssueSeverity.Error, "DUPLICATE_ALPHABET_LABEL", $"Eticheta «{group.Key}» apare de mai multe ori în alfabet."));
        var classes = dfa.SymbolClasses.GroupBy(x => x.Name, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var alphabet = dfa.Alphabet.ToHashSet(StringComparer.Ordinal);
        foreach (var symbol in dfa.Alphabet.Where(string.IsNullOrWhiteSpace))
            issues.Add(new(IssueSeverity.Error, "EMPTY_ALPHABET_SYMBOL", "Alfabetul conține o etichetă goală."));
        foreach (var symbol in dfa.Alphabet.Where(x => !classes.ContainsKey(x) && x.Length != 1))
            issues.Add(new(IssueSeverity.Error, "UNDEFINED_CLASS", $"Eticheta «{symbol}» nu este un caracter și nici o clasă definită."));

        foreach (var transition in dfa.Transitions)
        {
            if (!ids.Contains(transition.SourceId) || !ids.Contains(transition.DestinationId))
                issues.Add(new(IssueSeverity.Error, "UNKNOWN_STATE", "O tranziție referă o stare care nu mai există."));
            if (!alphabet.Contains(transition.Symbol))
                issues.Add(new(IssueSeverity.Error, "SYMBOL_OUTSIDE_ALPHABET", $"Simbolul «{transition.Symbol}» nu este declarat în alfabet."));
        }

        foreach (var stateGroup in dfa.Transitions.GroupBy(x => x.SourceId, StringComparer.Ordinal))
        {
            var represented = new Dictionary<char, string>();
            foreach (var transition in stateGroup)
            {
                IEnumerable<char> chars;
                if (classes.TryGetValue(transition.Symbol, out var symbolClass)) chars = symbolClass.Characters.Distinct();
                else if (transition.Symbol.Length == 1) chars = new[] { transition.Symbol[0] };
                else chars = Enumerable.Empty<char>();
                foreach (var ch in chars)
                {
                    if (represented.TryGetValue(ch, out var previous))
                    {
                        var stateName = dfa.States.FirstOrDefault(x => x.Id == stateGroup.Key)?.Name ?? stateGroup.Key;
                        issues.Add(new(IssueSeverity.Error, "NON_DETERMINISTIC",
                            $"Din {stateName} există mai multe tranziții pentru caracterul «{ch}» ({previous}, {transition.Symbol})."));
                    }
                    else represented[ch] = transition.Symbol;
                }
            }
        }

        if (ids.Contains(dfa.InitialStateId))
        {
            var reachable = new HashSet<string>(StringComparer.Ordinal) { dfa.InitialStateId };
            var queue = new Queue<string>(); queue.Enqueue(dfa.InitialStateId);
            while (queue.Count > 0)
            {
                var state = queue.Dequeue();
                foreach (var next in dfa.Transitions.Where(x => x.SourceId == state).Select(x => x.DestinationId))
                    if (ids.Contains(next) && reachable.Add(next)) queue.Enqueue(next);
            }
            foreach (var state in dfa.States.Where(x => !reachable.Contains(x.Id)))
                issues.Add(new(IssueSeverity.Warning, "UNREACHABLE_STATE", $"Starea {state.Name} nu este accesibilă din starea inițială."));
        }

        foreach (var state in dfa.States)
        foreach (var symbol in dfa.Alphabet)
            if (!dfa.Transitions.Any(t => t.SourceId == state.Id && t.Symbol == symbol))
                issues.Add(new(IssueSeverity.Information, "MISSING_TRANSITION", $"Lipsește tranziția din {state.Name} pentru {symbol}; intrarea se va respinge dacă este folosită."));
        return new(issues);
    }

    public static DfaTransition? FindTransition(DfaDefinition dfa, string stateId, char input)
    {
        var matches = dfa.Transitions.Where(t => t.SourceId == stateId &&
            (dfa.SymbolClasses.FirstOrDefault(c => c.Name == t.Symbol)?.Matches(input) ??
             (t.Symbol.Length == 1 && t.Symbol[0] == input))).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    public static bool IsInAlphabet(DfaDefinition dfa, char input) => dfa.Alphabet.Any(symbol =>
        dfa.SymbolClasses.FirstOrDefault(c => c.Name == symbol)?.Matches(input) ?? (symbol.Length == 1 && symbol[0] == input));
}
