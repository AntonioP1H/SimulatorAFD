using Dfa.Core.Models;

namespace Dfa.Core.Engine;

public sealed record BatchTestResult(BatchTest Test, bool ActualAccepted, bool Passed, string Explanation);

public static class DfaOperations
{
    public static IReadOnlyList<BatchTestResult> RunBatch(DfaDocument document) => document.BatchTests.Select(test =>
    {
        var result = DfaRunner.Evaluate(document.Automaton, test.Input);
        return new BatchTestResult(test, result.Accepted, result.Accepted == test.ExpectedAccepted, result.Explanation);
    }).ToList();

    public static void CompleteWithTrap(DfaDefinition dfa)
    {
        if (dfa.States.Count == 0) return;
        var originalClasses = dfa.SymbolClasses.ToDictionary(x => x.Name, StringComparer.Ordinal);
        var concreteChars = new List<char>();
        foreach (var label in dfa.Alphabet)
        {
            if (originalClasses.TryGetValue(label, out var symbolClass)) concreteChars.AddRange(symbolClass.Characters);
            else if (label.Length == 1) concreteChars.Add(label[0]);
        }
        var concrete = concreteChars.Distinct().ToArray();
        var expanded = new List<DfaTransition>();
        foreach (var transition in dfa.Transitions)
        {
            IEnumerable<char> characters;
            if (originalClasses.TryGetValue(transition.Symbol, out var symbolClass)) characters = symbolClass.Characters.Distinct();
            else if (transition.Symbol.Length == 1) characters = new[] { transition.Symbol[0] };
            else characters = Enumerable.Empty<char>();
            foreach (var character in characters)
                expanded.Add(new DfaTransition { SourceId = transition.SourceId, Symbol = character.ToString(), DestinationId = transition.DestinationId });
        }
        dfa.Alphabet = concrete.Select(c => c.ToString()).ToList();
        dfa.SymbolClasses.Clear(); dfa.Transitions = expanded;
        var trap = dfa.States.FirstOrDefault(x => x.Name.StartsWith("qTrap", StringComparison.Ordinal));
        if (trap is null)
        {
            var name = "qTrap"; var suffix = 0;
            while (dfa.States.Any(x => x.Name == name)) name = $"qTrap{++suffix}";
            trap = new DfaState { Id = Guid.NewGuid().ToString("N"), Name = name, IsFinal = false };
            dfa.States.Add(trap);
        }
        trap.IsFinal = false;
        trap.FinalLabel = null;
        dfa.Transitions.RemoveAll(t => t.SourceId == trap.Id);
        foreach (var symbol in dfa.Alphabet)
            dfa.Transitions.Add(new DfaTransition { SourceId = trap.Id, Symbol = symbol, DestinationId = trap.Id });
        foreach (var state in dfa.States.Where(s => s.Id != trap.Id))
        foreach (var symbol in dfa.Alphabet)
            if (!dfa.Transitions.Any(t => t.SourceId == state.Id && t.Symbol == symbol))
                dfa.Transitions.Add(new DfaTransition { SourceId = state.Id, Symbol = symbol, DestinationId = trap.Id });
    }
}
