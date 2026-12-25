namespace WormholeDrive.SelfTest;

/// <summary>Writes down every block of the game with its size, the sides it holds on to and its ports. Only when asked for by name.</summary>
internal static class BlockSheets
{
    public static TestCase Test { get; } = new([], "Block sheets", Write);

    private static IEnumerable<Step> Write(Bench on)
    {
        foreach (string name in BlockBook.All.Keys.Order(StringComparer.Ordinal))
            on.Note(BlockBook.Get(name).Sheet());
        yield return on.Wait(0.1);
    }
}
