using Dfa.Core.Models;

namespace Dfa.Core.Samples;

public static class DfaSamples
{
    private static DfaDocument Build(
        string name, string description, string[] alphabet,
        (string Name, bool Final, string? Label, string Meaning)[] states,
        (string From, string Symbol, string To)[] transitions,
        BatchTest[]? tests = null,
        SymbolClass[]? classes = null)
    {
        var dfaStates = states.Select(s => new DfaState
        {
            Id = s.Name, Name = s.Name, IsFinal = s.Final, FinalLabel = s.Label
        }).ToList();
        var dfa = new DfaDefinition
        {
            Name = name, Description = description, InitialStateId = dfaStates[0].Id,
            States = dfaStates,
            Alphabet = alphabet.ToList(),
            SymbolClasses = (classes ?? []).Select(x => x.Clone()).ToList(),
            Transitions = transitions.Select(t => new DfaTransition
            {
                SourceId = t.From, Symbol = t.Symbol, DestinationId = t.To
            }).ToList()
        };
        var layout = new Dictionary<string, StateLayout>(StringComparer.Ordinal);
        for (var i = 0; i < states.Length; i++)
            layout[states[i].Name] = new StateLayout
            {
                X = 90 + (i % 4) * 145,
                Y = 75 + (i / 4) * 145,
                Description = states[i].Meaning
            };
        return new DfaDocument { Automaton = dfa, Layout = layout, BatchTests = (tests ?? []).Select(x => x.Clone()).ToList() };
    }

    public static IReadOnlyList<DfaDocument> All() =>
    [
        EvenNumberOfA(), StartsWithA(), EndsWithAb(), ContainsAba(), BinaryDivisibleByThree(), LengthMultipleOfThree(),
        RomanianRegistration(), IdentifierAndNumber()
    ];

    public static DfaDocument EvenNumberOfA() => Build(
        "Număr par de a", "Cuvinte peste {a,b} cu număr par de a.", ["a", "b"],
        [("q0", true, null, "Am citit un număr par de a."), ("q1", false, null, "Am citit un număr impar de a.")],
        [("q0", "a", "q1"), ("q0", "b", "q0"), ("q1", "a", "q0"), ("q1", "b", "q1")],
        [new() { Input = "", ExpectedAccepted = true }, new() { Input = "bb", ExpectedAccepted = true }, new() { Input = "abba", ExpectedAccepted = true }, new() { Input = "a", ExpectedAccepted = false }, new() { Input = "bab", ExpectedAccepted = false }]);

    public static DfaDocument StartsWithA() => Build(
        "Începe cu a", "Cuvinte peste {a,b} care încep cu a.", ["a", "b"],
        [("q0", false, null, "Aștept primul simbol."), ("q1", true, null, "Primul simbol a fost a; orice continuare este permisă."), ("qTrap", false, null, "Primul simbol a fost b; cuvântul nu mai poate fi acceptat.")],
        [("q0", "a", "q1"), ("q0", "b", "qTrap"), ("q1", "a", "q1"), ("q1", "b", "q1"), ("qTrap", "a", "qTrap"), ("qTrap", "b", "qTrap")],
        [new() { Input = "a", ExpectedAccepted = true }, new() { Input = "abb", ExpectedAccepted = true }, new() { Input = "", ExpectedAccepted = false }, new() { Input = "ba", ExpectedAccepted = false }]);

    public static DfaDocument EndsWithAb() => Build(
        "Se termină în ab", "Cuvinte peste {a,b} al căror sufix este ab.", ["a", "b"],
        [("q0", false, null, "Nu am un sufix relevant."), ("q1", false, null, "Ultimul simbol este a."), ("q2", true, null, "Ultimele două simboluri sunt ab.")],
        [("q0", "a", "q1"), ("q0", "b", "q0"), ("q1", "a", "q1"), ("q1", "b", "q2"), ("q2", "a", "q1"), ("q2", "b", "q0")],
        [new() { Input = "ab", ExpectedAccepted = true }, new() { Input = "bab", ExpectedAccepted = true }, new() { Input = "aab", ExpectedAccepted = true }, new() { Input = "", ExpectedAccepted = false }, new() { Input = "ba", ExpectedAccepted = false }, new() { Input = "abb", ExpectedAccepted = false }]);

    public static DfaDocument ContainsAba() => Build(
        "Conține subcuvântul aba", "Cuvinte peste {a,b} care conțin aba.", ["a", "b"],
        [("q0", false, null, "Nu am recunoscut încă un prefix din aba."), ("q1", false, null, "Am recunoscut a."), ("q2", false, null, "Am recunoscut ab."), ("q3", true, null, "Subcuvântul aba a fost găsit; acceptarea este permanentă.")],
        [("q0", "a", "q1"), ("q0", "b", "q0"), ("q1", "a", "q1"), ("q1", "b", "q2"), ("q2", "a", "q3"), ("q2", "b", "q0"), ("q3", "a", "q3"), ("q3", "b", "q3")],
        [new() { Input = "aba", ExpectedAccepted = true }, new() { Input = "babab", ExpectedAccepted = true }, new() { Input = "abba", ExpectedAccepted = false }, new() { Input = "bbb", ExpectedAccepted = false }]);

    public static DfaDocument BinaryDivisibleByThree() => Build(
        "Binar divizibil cu 3", "Reprezentări binare fără restricții asupra zerourilor inițiale, divizibile cu 3.", ["0", "1"],
        [("r0", true, null, "Restul împărțirii la 3 este 0."), ("r1", false, null, "Restul împărțirii la 3 este 1."), ("r2", false, null, "Restul împărțirii la 3 este 2.")],
        [("r0", "0", "r0"), ("r0", "1", "r1"), ("r1", "0", "r2"), ("r1", "1", "r0"), ("r2", "0", "r1"), ("r2", "1", "r2")],
        [new() { Input = "0", ExpectedAccepted = true }, new() { Input = "11", ExpectedAccepted = true }, new() { Input = "110", ExpectedAccepted = true }, new() { Input = "1001", ExpectedAccepted = true }, new() { Input = "1", ExpectedAccepted = false }, new() { Input = "10", ExpectedAccepted = false }]);

    public static DfaDocument LengthMultipleOfThree() => Build(
        "Lungime multiplu de 3", "Cuvinte peste {a,b} cu lungimea multiplu de 3.", ["a", "b"],
        [("q0", true, null, "Lungimea citită este congruentă cu 0 modulo 3."), ("q1", false, null, "Lungimea citită este congruentă cu 1 modulo 3."), ("q2", false, null, "Lungimea citită este congruentă cu 2 modulo 3.")],
        [("q0", "a", "q1"), ("q0", "b", "q1"), ("q1", "a", "q2"), ("q1", "b", "q2"), ("q2", "a", "q0"), ("q2", "b", "q0")],
        [new() { Input = "", ExpectedAccepted = true }, new() { Input = "aba", ExpectedAccepted = true }, new() { Input = "bbbaaa", ExpectedAccepted = true }, new() { Input = "a", ExpectedAccepted = false }, new() { Input = "ab", ExpectedAccepted = false }]);

    public static DfaDocument RomanianRegistration()
    {
        var classes = new[]
        {
            new SymbolClass { Name = "LETTER_NOT_B", Characters = "ACDEFGHIJKLMNOPQRSTUVWXYZ" },
            new SymbolClass { Name = "LETTER", Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ" },
            new SymbolClass { Name = "DIGIT", Characters = "0123456789" },
            new SymbolClass { Name = "SPACE", Characters = " " }
        };
        var states = new[]
        {
            ("q0", false, (string?)null, "Aștept codul de județ: B sau două litere."),
            ("qB", false, (string?)null, "Am citit codul B; urmează un spațiu."),
            ("qCounty1", false, (string?)null, "Am citit prima literă a unui cod de două litere."),
            ("qCounty2", false, (string?)null, "Am citit codul de două litere; urmează un spațiu."),
            ("qB0", false, (string?)null, "După B și spațiu, aștept 2 sau 3 cifre."),
            ("qB1", false, (string?)null, "Am citit prima cifră pentru București."),
            ("qB2", false, (string?)null, "Am citit două cifre; pot continua cu a treia sau spațiu."),
            ("qB3", false, (string?)null, "Am citit trei cifre; urmează spațiul și trei litere."),
            ("qC0", false, (string?)null, "După codul de două litere și spațiu, aștept exact două cifre."),
            ("qC1", false, (string?)null, "Am citit prima cifră a numărului."),
            ("qC2", false, (string?)null, "Am citit două cifre; urmează spațiul și trei litere."),
            ("qL1", false, (string?)null, "Aștept prima literă din grupul final de trei."),
            ("qL2", false, (string?)null, "Am citit prima literă; mai aștept două."),
            ("qL3", false, (string?)null, "Am citit două litere; mai aștept una."),
            ("qL4", true, (string?)"Număr de înmatriculare valid", "Am citit exact trei litere; formatul este complet.")
        };
        var transitions = new[]
        {
            ("q0", "B", "qB"), ("q0", "LETTER_NOT_B", "qCounty1"),
            ("qB", "SPACE", "qB0"), ("qCounty1", "LETTER", "qCounty2"), ("qCounty2", "SPACE", "qC0"),
            ("qB0", "DIGIT", "qB1"), ("qB1", "DIGIT", "qB2"), ("qB2", "DIGIT", "qB3"),
            ("qB2", "SPACE", "qL1"), ("qB3", "SPACE", "qL1"),
            ("qC0", "DIGIT", "qC1"), ("qC1", "DIGIT", "qC2"), ("qC2", "SPACE", "qL1"),
            ("qL1", "LETTER", "qL2"), ("qL2", "LETTER", "qL3"), ("qL3", "LETTER", "qL4")
        };
        var tests = new[]
        {
            T("B 123 ABC", true), T("B 12 ABC", true), T("CJ 12 ABC", true), T("IS 07 XYZ", true),
            T("AG 99 ABC", true), T("AB 00 AAA", true), T("TM 45 XYZ", true), T("NT 10 QWE", true),
            T("B 1 ABC", false), T("B 1234 ABC", false), T("B123ABC", false), T("CJ 123 ABC", false),
            T("CJ 12 AB", false), T("CJ 12 ABCD", false), T("1J 12 ABC", false), T("CJ 1A ABC", false),
            T("CJ 12 abc", false), T(" B 12 ABC", false), T("B 12 AB1", false), T("CJ 12  ABC", false)
        };
        return Build("A1 · Validator numere de înmatriculare", "Format simplificat: B + 2/3 cifre sau cod de două litere + 2 cifre, apoi spațiu și trei litere A–Z.",
            ["B", "LETTER_NOT_B", "LETTER", "DIGIT", "SPACE"], states, transitions, tests, classes);
    }

    public static DfaDocument IdentifierAndNumber()
    {
        var classes = new[]
        {
            new SymbolClass { Name = "LETTER", Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz" },
            new SymbolClass { Name = "DIGIT", Characters = "0123456789" },
            new SymbolClass { Name = "UNDERSCORE", Characters = "_" },
            new SymbolClass { Name = "SIGN", Characters = "+-" },
            new SymbolClass { Name = "DOT", Characters = "." }
        };
        var states = new[]
        {
            ("q0", false, (string?)null, "Aștept începutul unui identificator sau al unui număr."),
            ("qSign", false, (string?)null, "Am citit semnul + sau -; urmează o cifră."),
            ("qInt", true, (string?)"Număr întreg", "Am citit una sau mai multe cifre."),
            ("qDot", false, (string?)null, "Am citit punctul zecimal; este obligatorie cel puțin o cifră."),
            ("qDecimal", true, (string?)"Număr zecimal", "Am citit cifre după punctul zecimal."),
            ("qId", true, (string?)"Identificator", "Am citit un identificator; pot urma litere, cifre sau underscore.")
        };
        var transitions = new[]
        {
            ("q0", "LETTER", "qId"), ("q0", "UNDERSCORE", "qId"), ("q0", "SIGN", "qSign"), ("q0", "DIGIT", "qInt"),
            ("qSign", "DIGIT", "qInt"),
            ("qInt", "DIGIT", "qInt"), ("qInt", "DOT", "qDot"),
            ("qDot", "DIGIT", "qDecimal"), ("qDecimal", "DIGIT", "qDecimal"),
            ("qId", "LETTER", "qId"), ("qId", "DIGIT", "qId"), ("qId", "UNDERSCORE", "qId")
        };
        var tests = new[]
        {
            T("_x1", true), T("suma", true), T("valoare_2", true), T("A", true), T("abc123", true),
            T("42", true), T("-7", true), T("+18", true), T("3.14", true), T("-0.5", true), T("0.0", true),
            T("1x", false), T("3.", false), T("-", false), T(".5", false), T("1.2.3", false), T("9_abc", false)
        };
        return Build("A3 · Mini-lexer identificatori și numere", "Recunoaște identificatori, numere întregi semnate și numere zecimale semnate.",
            ["LETTER", "DIGIT", "UNDERSCORE", "SIGN", "DOT"], states, transitions, tests, classes);
    }

    private static BatchTest T(string input, bool accepted) => new() { Input = input, ExpectedAccepted = accepted };
}
