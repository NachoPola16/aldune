using System.Text.Json;

namespace Aldune.Core.Tests;

/// <summary>The join link against the shared vectors (<c>tests/vectors/join-link.json</c>), which the Kotlin client checks too.</summary>
public sealed class JoinLinkTests
{
    private static JsonElement Vectors()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Aldune.slnx"))) dir = dir.Parent;
        var path = Path.Combine(dir?.FullName ?? throw new InvalidOperationException("Aldune.slnx not found"), "tests", "vectors", "join-link.json");
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
    }

    // A missing property reads as null: the older vectors have no "check".
    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.GetString() : null;

    [Fact]
    public void TheCheckOfASpaceKeyMatchesEveryVector()
    {
        var cases = Vectors().GetProperty("check").EnumerateArray().ToList();
        Assert.True(cases.Count >= 4);
        foreach (var vector in cases)
        {
            var key = Convert.FromHexString(vector.GetProperty("keyHex").GetString()!);
            var tag = vector.GetProperty("tag").GetString()!;
            var expected = vector.GetProperty("check").GetString()!;
            Assert.True(expected == SpaceKeyCheck.Compute(key, tag), vector.GetProperty("name").GetString());
            Assert.True(SpaceKeyCheck.Matches(key, tag, expected), vector.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void AKeyOrATagThatIsNotTheOneOfTheCheckDoesNotMatch()
    {
        var key = Convert.FromHexString("000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f");
        var check = SpaceKeyCheck.Compute(key, "space-u-abcd1234");
        Assert.False(SpaceKeyCheck.Matches(new byte[32], "space-u-abcd1234", check));
        Assert.False(SpaceKeyCheck.Matches(key, "space-u-00ff00ff", check));
        Assert.False(SpaceKeyCheck.Matches(key, "space-u-abcd1234", null));
        Assert.False(SpaceKeyCheck.Matches(key, "space-u-abcd1234", "short"));
        Assert.False(SpaceKeyCheck.Matches(key, null, check));
    }

    [Fact]
    public void ACheckIsElevenCharactersOfBase64Url()
    {
        Assert.Equal(11, SpaceKeyCheck.Compute(new byte[32], "space-u-abcd1234").Length);
        Assert.True(SpaceKeyCheck.IsWellFormed("FGnRRVJ8eas"));
        Assert.False(SpaceKeyCheck.IsWellFormed("FGnRRVJ8ea"));
        Assert.False(SpaceKeyCheck.IsWellFormed("FGnRRVJ8e+s"));
        Assert.False(SpaceKeyCheck.IsWellFormed(null));
    }

    [Fact]
    public void ThePrefixesAreTheOnesOfTheRealCodes()
    {
        var vectors = Vectors();
        Assert.Equal(BrandIdentity.SyncProfileCodePrefix, vectors.GetProperty("profilePrefix").GetString());
        Assert.Equal(SyncInvite.Prefix, vectors.GetProperty("invitePrefix").GetString());
    }

    [Fact]
    public void ReadsEveryVectorLink()
    {
        var cases = Vectors().GetProperty("find").EnumerateArray().ToList();
        Assert.True(cases.Count >= 10);
        foreach (var vector in cases)
        {
            var name = vector.GetProperty("name").GetString();
            var link = JoinLink.Find(vector.GetProperty("text").GetString());
            Assert.True(link is not null, name);
            Assert.True(Str(vector, "profileCode") == link!.ProfileCode, name);
            Assert.True(Str(vector, "invitation") == link.Invitation, name);
            Assert.True(Str(vector, "check") == link.Check, name);
        }
    }

    [Fact]
    public void RefusesWhatIsNotALink()
    {
        var cases = Vectors().GetProperty("notLinks").EnumerateArray().ToList();
        Assert.True(cases.Count >= 10);
        foreach (var vector in cases)
            Assert.True(JoinLink.Find(vector.GetProperty("text").GetString()) is null, vector.GetProperty("name").GetString());
        Assert.Null(JoinLink.Find(null));
    }

    [Fact]
    public void WritesEveryVectorLink()
    {
        foreach (var vector in Vectors().GetProperty("build").EnumerateArray())
        {
            var built = JoinLink.Build(Str(vector, "profileCode"), Str(vector, "invitation"), Str(vector, "webBase"), Str(vector, "check"));
            Assert.True(vector.GetProperty("link").GetString() == built, vector.GetProperty("name").GetString());
            // What is written is read back as the same parts.
            var read = JoinLink.Find(built)!;
            Assert.Equal(Str(vector, "profileCode"), read.ProfileCode);
            Assert.Equal(Str(vector, "invitation"), read.Invitation);
            Assert.Equal(Str(vector, "check"), read.Check);
        }
    }

    [Fact]
    public void ARealInvitationAndProfileCodeSurviveTheRoundTrip()
    {
        var key = new byte[32];
        var code = SyncShareCodeCodec.Encode(key, SyncScopeKind.Tag, [], "Familia", SyncTransportKind.Server, "https://sync.example.com/", "Familia");
        var invitation = SyncInvite.Format("https://sync.example.com/", "the-code");

        var read = JoinLink.Find(JoinLink.Build(code, invitation))!;

        Assert.Equal(code, read.ProfileCode);
        Assert.Equal(invitation, read.Invitation);
        Assert.True(SyncInvite.TryParse(read.Invitation, out _, out var oneUse));
        Assert.Equal("the-code", oneUse);
        Assert.Equal("Familia", SyncShareCodeCodec.Decode(read.ProfileCode!).ProfileName);
    }

    [Fact]
    public void BuildingWithNothingOrWithAnInvalidTextFails()
    {
        Assert.Throws<ArgumentException>(() => JoinLink.Build(null, null));
        Assert.Throws<FormatException>(() => JoinLink.Build("not-a-code", null));
        Assert.Throws<FormatException>(() => JoinLink.Build(null, "aldune-invite:ab+cd"));
        Assert.Throws<FormatException>(() => JoinLink.Build(null, "aldune-invite:abc", check: "short"));
    }

    [Fact]
    public void ALinkLongerThanTheLimitIsRefused()
    {
        Assert.Null(JoinLink.Find("aldune://join#v=1&p=" + new string('a', 9_000)));
    }
}
