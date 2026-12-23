using Aldune.Core;
using Xunit;

namespace Aldune.Core.Tests;

public class SyncAnyEnabledTests
{
    [Fact]
    public void Fresh_settings_have_no_sync()
    {
        Assert.False(SyncProfileStore.AnyEnabled(new AppSettings()));
    }

    [Fact]
    public void The_profile_being_edited_counts_through_the_loose_fields()
    {
        var settings = new AppSettings { SyncEnabled = true };

        Assert.True(SyncProfileStore.AnyEnabled(settings));
    }

    [Fact]
    public void Another_enabled_profile_counts()
    {
        var settings = new AppSettings { ActiveSyncProfileId = "a" };
        settings.SyncProfiles.Add(new SyncProfileSettings { Id = "a" });
        settings.SyncProfiles.Add(new SyncProfileSettings { Id = "b", SyncEnabled = true });

        Assert.True(SyncProfileStore.AnyEnabled(settings));
    }

    [Fact]
    public void A_stale_copy_of_the_active_profile_does_not_count()
    {
        var settings = new AppSettings { ActiveSyncProfileId = "a", SyncEnabled = false };
        settings.SyncProfiles.Add(new SyncProfileSettings { Id = "a", SyncEnabled = true });

        Assert.False(SyncProfileStore.AnyEnabled(settings));
    }


    [Fact]
    public void A_settings_file_with_a_null_profile_list_has_no_sync()
    {
        Assert.False(SyncProfileStore.AnyEnabled(new AppSettings { SyncProfiles = null! }));
    }
}
