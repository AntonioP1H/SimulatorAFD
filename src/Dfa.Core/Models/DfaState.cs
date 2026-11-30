namespace Dfa.Core.Models;

public sealed class DfaState
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "q0";
    public bool IsFinal { get; set; }
    public string? FinalLabel { get; set; }

    public DfaState Clone() => new() { Id = Id, Name = Name, IsFinal = IsFinal, FinalLabel = FinalLabel };
}
