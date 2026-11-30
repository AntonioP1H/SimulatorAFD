namespace Dfa.Core.Models;

public sealed class BatchTest
{
    public string Input { get; set; } = "";
    public bool ExpectedAccepted { get; set; }
    public string? Note { get; set; }
    public BatchTest Clone() => new() { Input = Input, ExpectedAccepted = ExpectedAccepted, Note = Note };
}
