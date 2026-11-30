using Dfa.Core.Models;

namespace Dfa.Core.Engine;

public sealed record DfaExecutionStep(int Number, string Read, string Remaining, string StateBefore, string StateAfter,
    bool IsBlocked = false, string? Explanation = null);
public sealed record DfaRunResult(bool Accepted, string FinalStateId, string Explanation, int? ErrorPosition);

public sealed class DfaRunner
{
    public string Input { get; }
    public IReadOnlyList<DfaExecutionStep> Steps { get; }
    public DfaRunResult Result { get; }
    public int CurrentStepIndex { get; private set; }
    public DfaExecutionStep CurrentStep => Steps[CurrentStepIndex];
    public bool IsAtEnd => CurrentStepIndex >= Steps.Count - 1;

    public DfaRunner(DfaDefinition dfa, string input)
    {
        var validation = DfaValidator.Validate(dfa);
        if (!validation.IsValid)
            throw new InvalidOperationException(string.Join(Environment.NewLine, validation.Errors.Select(x => x.Message)));
        Input = input ?? "";
        var byId = dfa.States.ToDictionary(x => x.Id, StringComparer.Ordinal);
        var state = dfa.InitialStateId;
        var steps = new List<DfaExecutionStep> { new(0, "—", Input.Length == 0 ? "ε" : Input, state, state) };
        DfaRunResult result = new(false, state, "Simularea nu a fost finalizată.", null);
        var blocked = false;
        for (var i = 0; i < Input.Length; i++)
        {
            var ch = Input[i]; var before = state;
            if (!DfaValidator.IsInAlphabet(dfa, ch))
            {
                var message = $"RESPINS: simbolul «{ch}» nu aparține alfabetului (poziția {i + 1}).";
                steps.Add(new(i + 1, ch.ToString(), Input[i..], before, before, true, message));
                result = new(false, state, message, i + 1); blocked = true; break;
            }
            var transition = DfaValidator.FindTransition(dfa, state, ch);
            if (transition is null)
            {
                var stateName = byId[state].Name;
                var message = $"RESPINS: din {stateName} nu există tranziție pe «{ch}» (poziția {i + 1}).";
                steps.Add(new(i + 1, ch.ToString(), Input[i..], before, before, true, message));
                result = new(false, state, message, i + 1); blocked = true; break;
            }
            state = transition.DestinationId;
            var rest = i + 1 == Input.Length ? "ε" : Input[(i + 1)..];
            steps.Add(new(i + 1, ch.ToString(), rest, before, state));
        }
        if (!blocked)
        {
            var final = byId[state];
            result = final.IsFinal
                ? new(true, state, $"ACCEPTAT: cuvântul s-a terminat în starea finală {final.Name}.", null)
                : new(false, state, $"RESPINS: cuvântul s-a terminat în {final.Name}, care nu este finală.", null);
        }
        Steps = steps; Result = result; CurrentStepIndex = 0;
    }

    public bool StepForward() { if (IsAtEnd) return false; CurrentStepIndex++; return true; }
    public bool StepBack() { if (CurrentStepIndex == 0) return false; CurrentStepIndex--; return true; }
    public void Reset() => CurrentStepIndex = 0;
    public void RunToEnd() => CurrentStepIndex = Steps.Count - 1;
    public static DfaRunResult Evaluate(DfaDefinition dfa, string input) => new DfaRunner(dfa, input).Result;
}
