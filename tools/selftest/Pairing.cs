namespace WormholeDrive.SelfTest;

/// <summary>Each of a row together with the one after it.</summary>
internal static class Pairing
{
    public static IEnumerable<(T Last, T Next)> Pairs<T>(this IEnumerable<T> row)
    {
        using IEnumerator<T> one = row.GetEnumerator();
        if (!one.MoveNext())
            yield break;
        for (T last = one.Current; one.MoveNext(); last = one.Current)
            yield return (last, one.Current);
    }
}
