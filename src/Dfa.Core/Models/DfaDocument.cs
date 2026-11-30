namespace Dfa.Core.Models;

public sealed class DfaDocument
{
    public DfaDefinition Automaton { get; set; } = new();
    public Dictionary<string, StateLayout> Layout { get; set; } = new(StringComparer.Ordinal);
    public List<BatchTest> BatchTests { get; set; } = [];

    public DfaDocument Clone() => new()
    {
        Automaton = Automaton.Clone(),
        Layout = Layout.ToDictionary(x => x.Key, x => x.Value.Clone(), StringComparer.Ordinal),
        BatchTests = BatchTests.Select(x => x.Clone()).ToList()
    };
}

public sealed class StateLayout
{
    public double X { get; set; }
    public double Y { get; set; }
    public string Description { get; set; } = "";
    public StateLayout Clone() => new() { X = X, Y = Y, Description = Description };
}
