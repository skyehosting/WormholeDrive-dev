namespace WormholeDrive.Rules;

/// <summary>What players read about places and signatures that go from one to another.</summary>
public static class ShareTexts
{
    /// <summary>Behind what a place is, in the list of whoever shares it.</summary>
    public const string Shared = "shared with your faction";
    /// <summary>Before what a place is, in the others' lists.</summary>
    public static string From(IEnumerable<string> names) => $"from {string.Join(" and ", names)}";
    public static string IsShared(string name, bool mates) => mates ? $"{name} is shared with your faction." : $"{name} is shared, but nobody is in your faction yet.";
    public static string IsNotShared(string name) => $"{name} is no longer shared.";
    public static string Told(string name, int people) => people switch
    {
        0 => "Nobody of your faction is in the game who doesn't know it yet.",
        1 => $"You have told one of your faction: {name}.",
        _ => $"You have told {people:N0} of your faction: {name}.",
    };
    /// <summary>For whoever is told.</summary>
    public static string Tells(string who, string name) => $"{who} tells your faction: {name}. It is in your drive's list.";
    /// <summary>For the crew of a drive that was set to go there.</summary>
    public static string Ended(string name) => PlaceTexts.Capital($"{name} isn't shared any more. Pick another place.");
    public const string EndedWhy = "not shared any more";
    /// <summary>For somebody who has gone over to another faction.</summary>
    public static string OtherFaction(int places) => $"You are among other people in your faction now: {PlaceTexts.Count(places, "place")} you shared with the ones before {(places == 1 ? "is" : "are")} no longer shared.";
}
