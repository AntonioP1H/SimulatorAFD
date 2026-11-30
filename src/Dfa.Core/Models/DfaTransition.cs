namespace Dfa.Core.Models;

public sealed class DfaTransition
{
    public string SourceId { get; set; } = "";
    public string Symbol { get; set; } = "a";
    public string DestinationId { get; set; } = "";
    public DfaTransition Clone() => new() { SourceId = SourceId, Symbol = Symbol, DestinationId = DestinationId };
}
