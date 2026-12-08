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

    private static string? Str(JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.Null ? null : e.GetProperty(name).GetString();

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
            var built = JoinLink.Build(Str(vector, "profileCode"), Str(vector, "invitation"), Str(vector, "webBase"));
            Assert.True(vector.GetProperty("link").GetString() == built, vector.GetProperty("name").GetString());
            // What is written is read back as the same two parts.
            var read = JoinLink.Find(built)!;
            Assert.Equal(Str(vector, "profileCode"), read.ProfileCode);
            Assert.Equal(Str(vector, "invitation"), read.Invitation);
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
    }

    [Fact]
    public void ALinkLongerThanTheLimitIsRefused()
    {
        Assert.Null(JoinLink.Find("aldune://join#v=1&p=" + new string('a', 9_000)));
    }
}
