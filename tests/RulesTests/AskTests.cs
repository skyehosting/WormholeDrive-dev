using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What a player's game may ask of the server, and how it is held to its bounds.</summary>
public class AskTests
{
    [Fact]
    public void A_request_arrives_as_it_was_sent()
    {
        Request sent = new("point") { Id = "p:41", Name = "Home" };
        Assert.Equal(sent, Request.Read(sent.ToJson()));
        Assert.Equal("""{"Do":"shutdown"}""", new Request("shutdown").ToJson());
        Assert.Equal(new Request("shutdown"), Request.Read(""" {"Do":" ShutDown ","Later":{"x":1}} """));  // from a newer game: what isn't known is passed over
    }

    [Theory]
    [InlineData(null), InlineData(""), InlineData("nonsense"), InlineData("[]"), InlineData("null"), InlineData("""{"Do":null}"""), InlineData("""{"Do":5}"""), InlineData("""{"Id":"x"}"""), InlineData("""{"Do":"\u0007"}""")]
    public void What_makes_no_sense_is_nothing(string? text) => Assert.Null(Request.Read(text));

    [Fact]
    public void A_name_is_one_short_line_of_text()
    {
        string Name(string name) => Request.Read(new Request("name") { Name = name }.ToJson())!.Name!;
        Assert.Equal("Home base", Name("  Ho\r\nme\u0000 base\u2028 "));
        Assert.Equal("evil", Name("\u202Eevil\u200B"));            // nothing that turns the rest of the line round
        Assert.Equal(40, Name(new string('x', 500)).Length);
        Assert.Equal("Łódź 基地", Name("Łódź 基地"));
        string rockets = Name(string.Concat(Enumerable.Repeat("🚀", 30)));  // never cut through the middle of a sign
        Assert.Equal(40, rockets.Length);
        Assert.False(char.IsHighSurrogate(rockets[^1]));
        Assert.Null(Request.Read(new Request("name") { Name = new string('x', 5000) }.ToJson()));
        Assert.Equal(100, Request.Read(new Request("goal") { Id = new string('i', 300) }.ToJson())!.Id!.Length);
    }

    [Fact]
    public void Ten_a_second_each_and_no_more()
    {
        var limit = new RequestLimit();
        for (int i = 0; i < 10; i++)
            Assert.True(limit.Allows(1, 5 + i * 0.05));
        Assert.False(limit.Allows(1, 5.9));
        Assert.True(limit.Allows(2, 5.9));          // somebody else's own ten
        Assert.True(limit.Allows(1, 6.01));
        for (int i = 0; i < 20; i++)
            limit.Allows(1, 100);
        Assert.True(limit.Allows(1, 0.5));          // another world, whose clock begins again
    }

    [Fact]
    public void An_older_game_is_told_once()
    {
        var games = new OlderGames();
        games.Greeted(1, 0);
        games.Greeted(2, 0);
        games.SaidHello(2);
        Assert.Empty(games.Due(29));
        Assert.Equal([1L], games.Due(31));
        games.Greeted(1, 32);                       // it asks again and again until it is answered
        Assert.Empty(games.Due(100));
        games.Forget(p => p == 2);
        games.Greeted(1, 200);                      // left and came back
        Assert.Equal([1L], games.Due(231));
        games.Greeted(3, 300);
        games.Forget(_ => false);
        Assert.Empty(games.Due(400));
    }

    /// <summary>A server before 0.9.0 says nothing of what it knows; a game before 0.9.0 reads past it.</summary>
    [Fact]
    public void What_a_server_knows_travels_with_its_rules()
    {
        string told = new News { Rules = new RulesNews(true) { Knows = [ServerWords.Shutdown] } }.ToJson();
        Assert.Equal(["shutdown"], News.Parse(told)!.Rules!.Knows!);
        Assert.Null(News.Parse("""{"V":11,"Rules":{"ReplaceFastTravel":true}}""")!.Rules!.Knows);
        Assert.Equal(11, News.Version);
    }
}
