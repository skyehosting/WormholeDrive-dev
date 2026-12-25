namespace WormholeDrive.SelfTest;

/// <summary>Something a test waits for: what it is, how to tell that it is there, and how long it may take.</summary>
/// <param name="Must">Without it the test can't go on. Else it is noted as failed and the test goes on.</param>
internal sealed record Step(string What, Func<bool> Ready, double Seconds, bool Must, Func<string>? Seen = null);
