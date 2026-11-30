namespace Aldune.SyncServer.Tests;

/// <summary>A clock the test moves by hand.</summary>
internal sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>The registry of invitations and of the spaces created from them (the part of the server that is not in the environment).</summary>
public sealed class SyncRegistryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"aldune-registry-{Guid.NewGuid():N}");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero));

    private SyncRegistry Create(int maxSpaces = 20)
    {
        Directory.CreateDirectory(_dir);
        return new SyncRegistry(Path.Combine(_dir, "registry.json"), _clock, maxSpaces);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void AnInviteCreatesASpaceWhoseTokenResolvesToIt()
    {
        var registry = Create();
        var code = registry.CreateInvite("hermano", TimeSpan.FromDays(7)).Code;

        var result = registry.Redeem(code);

        Assert.Equal(RedeemStatus.Ok, result.Status);
        Assert.Matches("^u-[0-9a-f]{8}$", result.Space!);
        Assert.True(result.Token!.Length >= 40);
        Assert.Equal(result.Space, registry.Resolve("Bearer " + result.Token));
        Assert.Null(registry.Resolve("Bearer " + result.Token + "x"));
        Assert.Null(registry.Resolve(null));
    }

    private (SyncRegistry Registry, string Space, string OwnerToken) CreateSharedSpace()
    {
        var registry = Create();
        var created = registry.Redeem(registry.CreateInvite("Familia", TimeSpan.FromDays(7)).Code);
        return (registry, created.Space!, created.Token!);
    }

    [Fact]
    public void AJoinInviteGivesAPersonalTokenForTheSameSpace()
    {
        var (registry, space, ownerToken) = CreateSharedSpace();

        var join = registry.CreateJoinInvite(space, "Mamá", TimeSpan.FromDays(7))!;
        var result = registry.Redeem(join.Code);

        Assert.Equal(RedeemStatus.Ok, result.Status);
        Assert.Equal(space, result.Space);
        Assert.NotEqual(ownerToken, result.Token);
        Assert.Equal(space, registry.Resolve("Bearer " + result.Token));
        Assert.Equal(space, registry.Resolve("Bearer " + ownerToken));
        Assert.Single(registry.Spaces);
    }

    [Fact]
    public void AJoinInviteForAnUnknownSpaceIsRefused()
    {
        var registry = Create();
        Assert.Null(registry.CreateJoinInvite("u-00000000", null, TimeSpan.FromDays(1)));
    }

    [Fact]
    public void AJoinCodeWorksOnceAndExpires()
    {
        var (registry, space, _) = CreateSharedSpace();
        var once = registry.CreateJoinInvite(space, null, TimeSpan.FromDays(1))!.Code;
        Assert.Equal(RedeemStatus.Ok, registry.Redeem(once).Status);
        Assert.Equal(RedeemStatus.Invalid, registry.Redeem(once).Status);

        var late = registry.CreateJoinInvite(space, null, TimeSpan.FromDays(1))!.Code;
        _clock.Advance(TimeSpan.FromDays(1) + TimeSpan.FromSeconds(1));
        Assert.Equal(RedeemStatus.Invalid, registry.Redeem(late).Status);
    }

    [Fact]
    public void JoiningDoesNotCountAgainstTheLimitOfSpaces()
    {
        var registry = Create(maxSpaces: 1);
        var created = registry.Redeem(registry.CreateInvite(null, TimeSpan.FromDays(1)).Code);

        var join = registry.CreateJoinInvite(created.Space!, null, TimeSpan.FromDays(1))!;

        Assert.Equal(RedeemStatus.Ok, registry.Redeem(join.Code).Status);
    }

    [Fact]
    public void AMemberCanBeRevokedWithoutTouchingTheOthers()
    {
        var (registry, space, ownerToken) = CreateSharedSpace();
        var mom = registry.Redeem(registry.CreateJoinInvite(space, "Mamá", TimeSpan.FromDays(1))!.Code);
        var dad = registry.Redeem(registry.CreateJoinInvite(space, "Papá", TimeSpan.FromDays(1))!.Code);

        var members = registry.Members(space)!;
        Assert.Equal(["Mamá", "Papá"], members.Select(m => m.Label ?? "").Order().ToArray());
        Assert.True(registry.RevokeMember(space, members.Single(m => m.Label == "Mamá").Id));

        Assert.Null(registry.Resolve("Bearer " + mom.Token));
        Assert.Equal(space, registry.Resolve("Bearer " + dad.Token));
        Assert.Equal(space, registry.Resolve("Bearer " + ownerToken));
        Assert.False(registry.RevokeMember(space, "does-not-exist"));
        Assert.False(registry.RevokeMember("u-00000000", members[0].Id));
    }

    [Fact]
    public void RevokingTheSpaceCutsEveryMember()
    {
        var (registry, space, _) = CreateSharedSpace();
        var mom = registry.Redeem(registry.CreateJoinInvite(space, null, TimeSpan.FromDays(1))!.Code);

        Assert.True(registry.Revoke(space));

        Assert.Null(registry.Resolve("Bearer " + mom.Token));
        Assert.Null(registry.Members(space));
    }

    [Fact]
    public void MembersSurviveARestartAndAnOldRegistryStillLoads()
    {
        var (registry, space, _) = CreateSharedSpace();
        var mom = registry.Redeem(registry.CreateJoinInvite(space, "Mamá", TimeSpan.FromDays(1))!.Code);

        var again = new SyncRegistry(Path.Combine(_dir, "registry.json"), _clock, 20);
        Assert.Equal(space, again.Resolve("Bearer " + mom.Token));

        // A file written before members existed has neither "Members" nor an invite space.
        File.WriteAllText(Path.Combine(_dir, "old.json"), """{"Spaces":[{"Name":"u-aaaaaaaa","TokenHash":"00","Label":null,"CreatedAt":"2026-11-01T00:00:00+00:00"}],"Invites":[{"CodeHash":"11","Label":null,"ExpiresAt":"2030-01-01T00:00:00+00:00"}]}""");
        var old = new SyncRegistry(Path.Combine(_dir, "old.json"), _clock, 20);
        Assert.Single(old.Spaces);
        Assert.Empty(old.Members("u-aaaaaaaa")!);
    }

    [Fact]
    public void ACodeWorksOnlyOnce()
    {
        var registry = Create();
        var code = registry.CreateInvite(null, TimeSpan.FromDays(7)).Code;

        Assert.Equal(RedeemStatus.Ok, registry.Redeem(code).Status);
        Assert.Equal(RedeemStatus.Invalid, registry.Redeem(code).Status);
    }

    [Fact]
    public void AnExpiredCodeIsRefused()
    {
        var registry = Create();
        var code = registry.CreateInvite(null, TimeSpan.FromDays(1)).Code;

        _clock.Advance(TimeSpan.FromDays(1) + TimeSpan.FromSeconds(1));

        Assert.Equal(RedeemStatus.Invalid, registry.Redeem(code).Status);
        Assert.Empty(registry.Spaces);
    }

    [Fact]
    public void AGuessedCodeIsRefused()
    {
        var registry = Create();
        registry.CreateInvite(null, TimeSpan.FromDays(1));

        Assert.Equal(RedeemStatus.Invalid, registry.Redeem("not-a-real-code").Status);
        Assert.Equal(RedeemStatus.Invalid, registry.Redeem("").Status);
    }

    [Fact]
    public void TheServerNeverStoresTheCodeOrTheTokenInClear()
    {
        var registry = Create();
        var code = registry.CreateInvite("x", TimeSpan.FromDays(1)).Code;
        var token = registry.Redeem(code).Token!;

        var file = File.ReadAllText(Path.Combine(_dir, "registry.json"));

        Assert.DoesNotContain(code, file);
        Assert.DoesNotContain(token, file);
    }

    [Fact]
    public void TheRegistrySurvivesARestart()
    {
        var first = Create();
        var token = first.Redeem(first.CreateInvite("a", TimeSpan.FromDays(1)).Code).Token!;
        var pending = first.CreateInvite("b", TimeSpan.FromDays(1)).Code;

        var second = Create();

        Assert.NotNull(second.Resolve("Bearer " + token));
        Assert.Equal(RedeemStatus.Ok, second.Redeem(pending).Status);
    }

    [Fact]
    public void RevokingASpaceCutsItsTokenAndKeepsTheOthers()
    {
        var registry = Create();
        var a = registry.Redeem(registry.CreateInvite("a", TimeSpan.FromDays(1)).Code);
        var b = registry.Redeem(registry.CreateInvite("b", TimeSpan.FromDays(1)).Code);

        Assert.True(registry.Revoke(a.Space!));

        Assert.Null(registry.Resolve("Bearer " + a.Token));
        Assert.Equal(b.Space, registry.Resolve("Bearer " + b.Token));
        Assert.False(registry.Revoke(a.Space!));
    }

    [Fact]
    public void ThereIsALimitOfSpaces()
    {
        var registry = Create(maxSpaces: 1);
        Assert.Equal(RedeemStatus.Ok, registry.Redeem(registry.CreateInvite(null, TimeSpan.FromDays(1)).Code).Status);

        var code = registry.CreateInvite(null, TimeSpan.FromDays(1)).Code;

        Assert.Equal(RedeemStatus.Full, registry.Redeem(code).Status);
    }

    [Fact]
    public void TheInviteTimeToLiveIsCapped()
    {
        var registry = Create();

        var invite = registry.CreateInvite(null, TimeSpan.FromDays(3650));

        Assert.True(invite.ExpiresAt <= _clock.GetUtcNow().AddDays(30));
    }
}
