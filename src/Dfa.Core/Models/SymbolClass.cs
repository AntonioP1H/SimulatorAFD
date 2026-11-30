namespace Dfa.Core.Models;

public sealed class SymbolClass
{
    public string Name { get; set; } = "DIGIT";
    public string Characters { get; set; } = "0123456789";
    public bool Matches(char value) => Characters.Contains(value);
    public SymbolClass Clone() => new() { Name = Name, Characters = Characters };
}
