namespace WormholeDrive.SelfTest;

/// <summary>One test: the numbers it has on the operator's test page, its name, and its steps one after the other.</summary>
internal sealed record TestCase(int[] Numbers, string Name, Func<Bench, IEnumerable<Step>> Steps);
