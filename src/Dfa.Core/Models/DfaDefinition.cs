namespace Dfa.Core.Models;

public sealed class DfaDefinition
{
    public string Name { get; set; } = "Automat nou";
    public string Description { get; set; } = "";
    public string InitialStateId { get; set; } = "";
    public List<DfaState> States { get; set; } = [];
    public List<string> Alphabet { get; set; } = [];
    public List<SymbolClass> SymbolClasses { get; set; } = [];
    public List<DfaTransition> Transitions { get; set; } = [];

    public DfaDefinition Clone() => new()
    {
        Name = Name, Description = Description, InitialStateId = InitialStateId,
        States = States.Select(x => x.Clone()).ToList(), Alphabet = [.. Alphabet],
        SymbolClasses = SymbolClasses.Select(x => x.Clone()).ToList(),
        Transitions = Transitions.Select(x => x.Clone()).ToList()
    };
}
