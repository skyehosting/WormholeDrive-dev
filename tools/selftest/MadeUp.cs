using System.Diagnostics;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Multiplayer;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>The made-up players there are, and what the plugin is told when it asks the game for its players. The game itself never hears of them.</summary>
internal static class MadeUp
{
    private const int First = 7801;
    private static readonly List<(ClientId Client, Stranger Who)> People = [];
    private static volatile (ClientId Client, Stranger Who)[] _here = [];
    private static int _next = First;

    public static ClientId Add(Stranger one)
    {
        var client = new ClientId(_next++);
        lock (People)
        {
            People.Add((client, one));
            _here = [.. People];
        }
        return client;
    }

    public static void Remove(Stranger one)
    {
        lock (People)
        {
            People.RemoveAll(p => p.Who == one);
            _here = [.. People];
        }
    }

    public static void AfterClientOf(Entity entity, ref ClientId? __result)
    {
        foreach ((ClientId client, Stranger who) in _here)
            if (who.Body == entity && Ours())
                __result = client;
    }

    public static void AfterClients(ref IEnumerable<ClientId> __result)
    {
        if (_here.Length > 0 && Ours())
            __result = [.. __result.Concat(_here.Select(p => p.Client)).Distinct()];
    }

    public static bool BeforeIdentityOf(ClientId clientId, ref IdentityId __result)
    {
        foreach ((ClientId client, Stranger who) in _here)
            if (client.Id == clientId.Id)
            {
                __result = who.Identity;
                return false;
            }
        return true;
    }

    public static void AfterPlayers(ref IEnumerable<IdentityId> __result)
    {
        if (_here.Length > 0 && Ours())
            __result = [.. __result.Concat(_here.Select(p => p.Who.Identity)).Distinct()];
    }

    public static void AfterIsPlayer(IdentityId identity, ref bool __result) => __result |= _here.Any(p => p.Who.Identity == identity) && Ours();

    /// <summary>Whether two are in one faction, by the keys they are kept under.</summary>
    public static void AfterTogether(string a, string b, ref bool __result)
    {
        foreach ((_, Stranger who) in _here)
            __result |= who.Friend && (a == who.Who.Key || b == who.Who.Key) && a.Length > 0 && b.Length > 0;
    }

    /// <summary>What goes to one of them is kept, and not sent: there is nobody at the other end.</summary>
    [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.First)] // (the test world listens there too)
    public static bool BeforeSent(ClientId client, string json)
    {
        foreach ((ClientId theirs, Stranger who) in _here)
            if (theirs.Id == client.Id)
            {
                who.Hears(json);
                return false;
            }
        return client.Id < First; // (one who has just left)
    }

    /// <summary>Whether it is the plugin that asks.</summary>
    private static bool Ours() => new StackTrace(2, false).GetFrames().Take(8).Any(f => f.GetMethod()?.DeclaringType is { } type && type.Assembly == typeof(MadeUp).Assembly && type != typeof(MadeUp));
}
