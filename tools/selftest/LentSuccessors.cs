namespace WormholeDrive.Rules;

/// <summary>Successors for a test, from WORMHOLE_SELFTEST_SUCCESSORS ("old=new;old=new"): no block has been replaced so far that it could be tried with.</summary>
public static partial class BlockSuccessors
{
    static partial void Lend(Dictionary<Guid, Guid> list)
    {
        foreach (string pair in (Environment.GetEnvironmentVariable("WORMHOLE_SELFTEST_SUCCESSORS") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            list[Guid.Parse(pair.Split('=')[0])] = Guid.Parse(pair.Split('=')[1]);
    }
}
