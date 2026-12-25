namespace WormholeDrive.SelfTest;

/// <summary>A test can't go on: what it needs isn't there, or a step it builds on failed.</summary>
internal sealed class StopTest(string why) : Exception(why);
