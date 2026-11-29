using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Aldune.Core.Tests;

/// <summary>
/// Ajuste «tareas hechas» por nota (Default / mantener en su sitio / bajar al final). Viaja con la nota como campo opcional del
/// contenido cifrado; las dos últimas políticas nunca borran. Ver docs/SYNC.md.
/// </summary>
public sealed class CompletedTasksPolicyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"aldune-ctp-{Guid.NewGuid():N}");
    private readonly string _sharedFolder;
    private readonly Device _a;
    private readonly Device _b;

    public CompletedTasksPolicyTests()
    {
        _sharedFolder = Path.Combine(_root, "shared");
        Directory.CreateDirectory(_sharedFolder);
        _a = CreateDevice("device-a");
        _b = CreateDevice("device-b");
    }

    [Fact]
    public void ANewNoteFollowsTheDeviceSettings()
    {
        var note = _a.Repository.Create("x", "#EBD38B", "primary");
        Assert.Equal(CompletedTasksPolicy.Default, _a.Repository.GetById(note.Id)!.CompletedTasks);
    }

    [Theory]
    [InlineData(CompletedTasksPolicy.KeepInPlace)]
    [InlineData(CompletedTasksPolicy.MoveToEnd)]
    public void ThePolicyIsStoredAndCountsAsAnEdit(CompletedTasksPolicy policy)
    {
        var note = _a.Repository.Create("x", "#EBD38B", "primary");
        var before = _a.Repository.GetById(note.Id)!.UpdatedAt;
        Thread.Sleep(15);

        _a.Repository.SetCompletedTasksPolicy(note.Id, policy);

        var read = _a.Repository.GetById(note.Id)!;
        Assert.Equal(policy, read.CompletedTasks);
        Assert.True(read.UpdatedAt > before);
        Assert.Equal(policy, _a.Repository.GetByState(NoteState.Active).Single().CompletedTasks);
    }

    [Fact]
    public void ThePolicyCyclesDefaultKeepEnd()
    {
        Assert.Equal(CompletedTasksPolicy.KeepInPlace, CompletedTasksPolicyRules.Next(CompletedTasksPolicy.Default));
        Assert.Equal(CompletedTasksPolicy.MoveToEnd, CompletedTasksPolicyRules.Next(CompletedTasksPolicy.KeepInPlace));
        Assert.Equal(CompletedTasksPolicy.Default, CompletedTasksPolicyRules.Next(CompletedTasksPolicy.MoveToEnd));
    }

    [Fact]
    public void OnlyDefaultMayDeleteAndOnlyWhenTheDeviceAsksForIt()
    {
        var deleting = new AppSettings { AutoHideCompletedTasks = true };
        var plain = new AppSettings { AutoHideCompletedTasks = false };

        Assert.True(CompletedTasksPolicyRules.MayDelete(CompletedTasksPolicy.Default, deleting));
        Assert.False(CompletedTasksPolicyRules.MayDelete(CompletedTasksPolicy.Default, plain));
        Assert.False(CompletedTasksPolicyRules.MayDelete(CompletedTasksPolicy.KeepInPlace, deleting));
        Assert.False(CompletedTasksPolicyRules.MayDelete(CompletedTasksPolicy.MoveToEnd, deleting));
    }

    [Fact]
    public void TheMoveToEndDecisionOverridesTheDeviceSettingBothWays()
    {
        var moving = new AppSettings { MoveCompletedTasksToEnd = true };
        var staying = new AppSettings { MoveCompletedTasksToEnd = false };

        Assert.True(CompletedTasksPolicyRules.ShouldMoveToEnd(CompletedTasksPolicy.Default, moving));
        Assert.False(CompletedTasksPolicyRules.ShouldMoveToEnd(CompletedTasksPolicy.Default, staying));
        Assert.False(CompletedTasksPolicyRules.ShouldMoveToEnd(CompletedTasksPolicy.KeepInPlace, moving));
        Assert.True(CompletedTasksPolicyRules.ShouldMoveToEnd(CompletedTasksPolicy.MoveToEnd, staying));
    }

    [Fact]
    public void ChangingTheDeviceSetting_ChangesOnlyTheNotesLeftOnAsInMySettings()
    {
        var inherited = _a.Repository.Create("☐ a", "#EBD38B", "primary");
        var keeps = _a.Repository.Create("☐ a", "#EBD38B", "primary");
        var moves = _a.Repository.Create("☐ a", "#EBD38B", "primary");
        _a.Repository.SetCompletedTasksPolicy(keeps.Id, CompletedTasksPolicy.KeepInPlace);
        _a.Repository.SetCompletedTasksPolicy(moves.Id, CompletedTasksPolicy.MoveToEnd);
        var settings = new AppSettings { MoveCompletedTasksToEnd = false, AutoHideCompletedTasks = false };
        (bool Move, bool Delete) Effective(Guid id)
        {
            var policy = _a.Repository.GetById(id)!.CompletedTasks;
            return (CompletedTasksPolicyRules.ShouldMoveToEnd(policy, settings), CompletedTasksPolicyRules.MayDelete(policy, settings));
        }
        var keepsBefore = Effective(keeps.Id);
        var movesBefore = Effective(moves.Id);
        Assert.Equal((false, false), Effective(inherited.Id));

        settings.MoveCompletedTasksToEnd = true;
        settings.AutoHideCompletedTasks = true;

        Assert.Equal((true, true), Effective(inherited.Id));    // the inherited note follows the switch...
        Assert.Equal(keepsBefore, Effective(keeps.Id));         // ...the notes with a choice of their own do not
        Assert.Equal(movesBefore, Effective(moves.Id));
        Assert.Equal((false, false), keepsBefore);
        Assert.Equal((true, false), movesBefore);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GoingBackToAsInMySettings_StoresNoValueOfItsOwn_WhateverTheDeviceSettingIsThen(bool deviceMoves)
    {
        // "As in my settings" is the absence of a choice (0), never a copy of the switch at that moment: a copy would stop following it.
        var settings = new AppSettings { MoveCompletedTasksToEnd = deviceMoves };
        var note = _a.Repository.Create("☐ a", "#EBD38B", "primary");
        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.MoveToEnd);

        // The menu item cycles: move to the end -> as in my settings.
        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicyRules.Next(CompletedTasksPolicy.MoveToEnd));

        var stored = _a.Repository.GetById(note.Id)!.CompletedTasks;
        Assert.Equal(CompletedTasksPolicy.Default, stored);
        Assert.Equal(deviceMoves, CompletedTasksPolicyRules.ShouldMoveToEnd(stored, settings));
        settings.MoveCompletedTasksToEnd = !deviceMoves;
        Assert.Equal(!deviceMoves, CompletedTasksPolicyRules.ShouldMoveToEnd(stored, settings));
    }

    [Fact]
    public void ThePruneNeverTouchesANoteThatKeepsOrMovesItsTasks()
    {
        var keep = _a.Repository.Create("[x] done", "#EBD38B", "primary");
        var move = _a.Repository.Create("[x] done", "#EBD38B", "primary");
        var plain = _a.Repository.Create("[x] done", "#EBD38B", "primary");
        _a.Repository.SetCompletedTasksPolicy(keep.Id, CompletedTasksPolicy.KeepInPlace);
        _a.Repository.SetCompletedTasksPolicy(move.Id, CompletedTasksPolicy.MoveToEnd);

        var skipped = _a.Repository.GetByState(NoteState.Active)
            .Where(n => n.CompletedTasks != CompletedTasksPolicy.Default).Select(n => n.Id).ToHashSet();

        Assert.Equal(new[] { keep.Id, move.Id }.OrderBy(i => i), skipped.OrderBy(i => i));
        Assert.DoesNotContain(plain.Id, skipped);
    }

    [Fact]
    public void ThePolicyReachesTheOtherDevice()
    {
        var note = _a.Repository.Create("[ ] milk", "#EBD38B", "primary");
        ShareKeyAndSync();

        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.KeepInPlace);
        SyncBoth();

        Assert.Equal(CompletedTasksPolicy.KeepInPlace, _b.Repository.GetById(note.Id)!.CompletedTasks);
        Assert.Equal("[ ] milk", _b.Repository.GetById(note.Id)!.Text);
    }

    [Fact]
    public void ADeviceWithAutoDeleteOn_AfterReceivingKeepInPlace_NeverDeletesThatNotesDoneTasks()
    {
        // The case of a shared list: one person sets "stay in place" and every other device, whatever its own switches say, must obey.
        var line = "☒ leche";
        var text = $"Compra\r\n{line}\r\n☐ pan";
        var shared = _a.Repository.Create(text, "#EBD38B", "primary");
        var control = _a.Repository.Create(text, "#EBD38B", "primary");   // same text, left on Default
        ShareKeyAndSync();
        _a.Repository.SetCompletedTasksPolicy(shared.Id, CompletedTasksPolicy.KeepInPlace);
        SyncBoth();

        // Device B has the done tasks expired and would delete them (auto-delete on).
        foreach (var id in new[] { shared.Id, control.Id })
            _b.Repository.RecordTaskCompletion(id, TaskCompletion.HashLine(line), DateTimeOffset.UtcNow - TimeSpan.FromDays(3));
        var changed = _b.Repository.PruneExpiredCompletedTasksInActiveNotes(TimeSpan.FromDays(1), new HashSet<Guid>());

        Assert.Equal(1, changed);                                                      // only the note left on Default
        Assert.Equal(text, _b.Repository.GetById(shared.Id)!.Text);                    // the shared list is untouched
        Assert.DoesNotContain(line, _b.Repository.GetById(control.Id)!.Text);
    }

    [Fact]
    public void TwoPeopleChangingThePolicyAtTheSameTime_EndUpWithTheSameChoiceOnBothDevices()
    {
        var note = _a.Repository.Create("Compra\r\n☒ leche", "#EBD38B", "primary");
        ShareKeyAndSync();

        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.KeepInPlace);
        Thread.Sleep(30);
        _b.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.MoveToEnd);   // the later choice
        SyncBoth();
        SyncBoth();

        var onA = _a.Repository.GetById(note.Id)!.CompletedTasks;
        var onB = _b.Repository.GetById(note.Id)!.CompletedTasks;
        Assert.Equal(onA, onB);
        Assert.Equal(CompletedTasksPolicy.MoveToEnd, onA);
        Assert.Equal("Compra\r\n☒ leche", _a.Repository.GetById(note.Id)!.Text);        // no copy, no loss of text
    }

    [Fact]
    public void ADeletionOnADefaultNoteTravels_ButTheDeletedTasksStayInTheHistoryOfTheDeviceThatDeleted()
    {
        var line = "☒ leche";
        var note = _a.Repository.Create($"Compra\r\n{line}", "#EBD38B", "primary");
        ShareKeyAndSync();
        _a.Repository.RecordVersion(note.Id, force: true);   // a recent version: the usual 5 minute gap must not hide the deletion
        _a.Repository.RecordTaskCompletion(note.Id, TaskCompletion.HashLine(line), DateTimeOffset.UtcNow - TimeSpan.FromDays(3));

        _a.Repository.PruneExpiredCompletedTasks(note.Id, _a.Repository.GetById(note.Id)!.Text, TimeSpan.FromDays(1));
        SyncBoth();

        Assert.DoesNotContain(line, _b.Repository.GetById(note.Id)!.Text);                 // the deletion reaches the other device...
        Assert.Contains(_a.Repository.GetVersions(note.Id), v => v.Text.Contains(line));   // ...but whoever deleted can still recover it
    }

    [Fact]
    public void GoingBackToDefaultTravelsToo_SoTheSettingCanBeUndone()
    {
        var note = _a.Repository.Create("x", "#EBD38B", "primary");
        ShareKeyAndSync();
        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.MoveToEnd);
        SyncBoth();
        Assert.Equal(CompletedTasksPolicy.MoveToEnd, _b.Repository.GetById(note.Id)!.CompletedTasks);

        _b.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.Default);
        SyncBoth();

        Assert.Equal(CompletedTasksPolicy.Default, _a.Repository.GetById(note.Id)!.CompletedTasks);
    }

    [Fact]
    public void ThePolicyOnItsOwnIsASyncedChange_SoTheNextPassIsQuiet()
    {
        var note = _a.Repository.Create("x", "#EBD38B", "primary");
        ShareKeyAndSync();
        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.KeepInPlace);
        SyncBoth();

        var again = _a.Sync.Synchronize();

        Assert.True(again.Succeeded, again.Error);
        Assert.Equal(0, again.Uploaded);
        Assert.Equal(0, again.Downloaded);
    }

    [Fact]
    public void ARekeyedEnvelopeKeepsThePolicy()
    {
        var key = new byte[32];
        var note = new Note
        {
            Id = Guid.NewGuid(), Text = "t", Color = "#EBD38B", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            State = NoteState.Active, ScreenOrigin = "primary", CompletedTasks = CompletedTasksPolicy.MoveToEnd
        };

        var envelope = SyncService.CreateRekeyedNoteEnvelope(note, key, "d", DateTimeOffset.UtcNow.AddMinutes(1));

        Assert.Equal(CompletedTasksPolicy.MoveToEnd, SyncEnvelopeCodec.DecryptNote(envelope, key).CompletedTasks);
    }

    [Fact]
    public void ADefaultNoteWritesNoNewFieldSoItsPayloadIsTheOneOfAnOlderVersion()
    {
        var key = new byte[32];
        var note = new Note
        {
            Id = Guid.NewGuid(), Text = "t", Color = "#EBD38B", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            State = NoteState.Active, ScreenOrigin = "primary"
        };

        Assert.False(PayloadOf(note, key).TryGetProperty("completedTasks", out _));
        note.CompletedTasks = CompletedTasksPolicy.KeepInPlace;
        Assert.Equal(1, PayloadOf(note, key).GetProperty("completedTasks").GetInt32());
        note.CompletedTasks = CompletedTasksPolicy.MoveToEnd;
        Assert.Equal(2, PayloadOf(note, key).GetProperty("completedTasks").GetInt32());
    }

    [Fact]
    public void AnEnvelopeWithAnUnknownPolicyNumberReadsAsDefaultInsteadOfFailing()
    {
        var key = new byte[32];
        var note = new Note
        {
            Id = Guid.NewGuid(), Text = "t", Color = "#EBD38B", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            State = NoteState.Active, ScreenOrigin = "primary", CompletedTasks = (CompletedTasksPolicy)7
        };

        var read = SyncEnvelopeCodec.DecryptNote(SyncEnvelopeCodec.CreateNote(note, key, "d"), key);

        Assert.Equal(CompletedTasksPolicy.Default, read.CompletedTasks);
    }

    [Fact]
    public void ThePolicyCountsInTheContentComparison()
    {
        var one = new Note
        {
            Id = Guid.NewGuid(), Text = "t", Color = "#EBD38B", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            State = NoteState.Active, ScreenOrigin = "primary"
        };
        var two = new Note
        {
            Id = one.Id, Text = "t", Color = "#EBD38B", CreatedAt = one.CreatedAt, UpdatedAt = one.UpdatedAt,
            State = NoteState.Active, ScreenOrigin = "primary", CompletedTasks = CompletedTasksPolicy.KeepInPlace
        };

        Assert.False(NoteEquivalence.SameContent(one, two));
    }

    // ---- Policy 3: delete done tasks after the NOTE's own delay (per-note, synced). docs/superpowers/specs/2026-11-29-per-note-done-delay-design.md ----

    [Theory]
    [InlineData(0, false)]
    [InlineData(59, false)]
    [InlineData(60, true)]
    [InlineData(1440, true)]
    [InlineData(525600, true)]
    [InlineData(525601, false)]
    [InlineData(-5, false)]
    public void ANoteDelayIsValidFromOneHourToOneYear(int minutes, bool valid) =>
        Assert.Equal(valid, CompletedTasksPolicyRules.IsValidNoteDelay(minutes));

    [Fact]
    public void ThePolicyCycleOfTheMenuNeverLandsOnDeleteAfter()
    {
        // The fourth choice needs a delay, so it is picked in its own dialog, not by cycling.
        Assert.Equal(CompletedTasksPolicy.Default, CompletedTasksPolicyRules.Next(CompletedTasksPolicy.MoveToEnd));
        Assert.Equal(CompletedTasksPolicy.Default, CompletedTasksPolicyRules.Next(CompletedTasksPolicy.DeleteAfterDelay));
    }

    [Fact]
    public void TheNoteDelayWinsOverTheDeviceSwitchBothWays()
    {
        TimeSpan? off = null, on = TimeSpan.FromDays(1);

        Assert.Equal(TimeSpan.FromHours(3), CompletedTasksPolicyRules.DeleteDelay(CompletedTasksPolicy.DeleteAfterDelay, 180, off));   // device switch off: the note still deletes
        Assert.Equal(TimeSpan.FromHours(3), CompletedTasksPolicyRules.DeleteDelay(CompletedTasksPolicy.DeleteAfterDelay, 180, on));    // device delay on: the note's own delay is used
        Assert.Null(CompletedTasksPolicyRules.DeleteDelay(CompletedTasksPolicy.KeepInPlace, 0, on));
        Assert.Null(CompletedTasksPolicyRules.DeleteDelay(CompletedTasksPolicy.MoveToEnd, 0, on));
        Assert.Equal(on, CompletedTasksPolicyRules.DeleteDelay(CompletedTasksPolicy.Default, 0, on));
        Assert.Null(CompletedTasksPolicyRules.DeleteDelay(CompletedTasksPolicy.Default, 0, off));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(-1)]
    [InlineData(600000)]
    public void DeleteAfterWithoutAValidDelayNeverMeansDeleteNow_ItReadsAsAsInMySettings(int minutes)
    {
        Assert.Null(CompletedTasksPolicyRules.DeleteDelay(CompletedTasksPolicy.DeleteAfterDelay, minutes, null));
        Assert.Equal(TimeSpan.FromDays(2), CompletedTasksPolicyRules.DeleteDelay(CompletedTasksPolicy.DeleteAfterDelay, minutes, TimeSpan.FromDays(2)));
        Assert.Equal((CompletedTasksPolicy.Default, 0), CompletedTasksPolicyRules.Resolve(CompletedTasksPolicy.DeleteAfterDelay, minutes));
    }

    [Fact]
    public void ADelayOnlyBelongsToDeleteAfter_OtherPoliciesDropIt()
    {
        Assert.Equal((CompletedTasksPolicy.DeleteAfterDelay, 180), CompletedTasksPolicyRules.Resolve(CompletedTasksPolicy.DeleteAfterDelay, 180));
        Assert.Equal((CompletedTasksPolicy.KeepInPlace, 0), CompletedTasksPolicyRules.Resolve(CompletedTasksPolicy.KeepInPlace, 180));
        Assert.Equal((CompletedTasksPolicy.Default, 0), CompletedTasksPolicyRules.Resolve(CompletedTasksPolicy.Default, 180));
        Assert.Equal((CompletedTasksPolicy.Default, 0), CompletedTasksPolicyRules.Resolve((CompletedTasksPolicy)9, 180));
    }

    [Fact]
    public void TheNoteDelayIsStoredAndCountsAsAnEdit()
    {
        var note = _a.Repository.Create("x", "#EBD38B", "primary");
        var before = _a.Repository.GetById(note.Id)!.UpdatedAt;
        Thread.Sleep(15);

        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.DeleteAfterDelay, 180);

        var read = _a.Repository.GetById(note.Id)!;
        Assert.Equal(CompletedTasksPolicy.DeleteAfterDelay, read.CompletedTasks);
        Assert.Equal(180, read.CompletedTasksDelayMinutes);
        Assert.True(read.UpdatedAt > before);
        Assert.Equal(180, _a.Repository.GetByState(NoteState.Active).Single().CompletedTasksDelayMinutes);
    }

    [Fact]
    public void ASmallDelayIsNotStored_TheNoteGoesBackToAsInMySettings()
    {
        var note = _a.Repository.Create("x", "#EBD38B", "primary");

        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.DeleteAfterDelay, 5);

        var read = _a.Repository.GetById(note.Id)!;
        Assert.Equal(CompletedTasksPolicy.Default, read.CompletedTasks);
        Assert.Equal(0, read.CompletedTasksDelayMinutes);
    }

    [Fact]
    public void ChangingToAnotherPolicyClearsTheDelay()
    {
        var note = _a.Repository.Create("x", "#EBD38B", "primary");
        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.DeleteAfterDelay, 180);

        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.KeepInPlace);

        Assert.Equal(0, _a.Repository.GetById(note.Id)!.CompletedTasksDelayMinutes);
    }

    [Fact]
    public void TheNoteDelayReachesTheOtherDevice()
    {
        var note = _a.Repository.Create("[ ] milk", "#EBD38B", "primary");
        ShareKeyAndSync();

        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.DeleteAfterDelay, 1440);
        SyncBoth();

        var onB = _b.Repository.GetById(note.Id)!;
        Assert.Equal(CompletedTasksPolicy.DeleteAfterDelay, onB.CompletedTasks);
        Assert.Equal(1440, onB.CompletedTasksDelayMinutes);
        Assert.Equal("[ ] milk", onB.Text);
    }

    [Fact]
    public void TheDelayAloneIsASyncedChange_SoTheNextPassIsQuiet()
    {
        var note = _a.Repository.Create("x", "#EBD38B", "primary");
        ShareKeyAndSync();
        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.DeleteAfterDelay, 180);
        SyncBoth();
        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.DeleteAfterDelay, 360);   // only the delay changes
        SyncBoth();
        Assert.Equal(360, _b.Repository.GetById(note.Id)!.CompletedTasksDelayMinutes);

        var again = _a.Sync.Synchronize();

        Assert.True(again.Succeeded, again.Error);
        Assert.Equal(0, again.Uploaded);
        Assert.Equal(0, again.Downloaded);
    }

    [Fact]
    public void TheDelayIsWrittenOnlyWithPolicy3_SoEveryOtherPayloadIsTheOneOfAnOlderVersion()
    {
        var key = new byte[32];
        var note = new Note
        {
            Id = Guid.NewGuid(), Text = "t", Color = "#EBD38B", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            State = NoteState.Active, ScreenOrigin = "primary"
        };

        Assert.False(PayloadOf(note, key).TryGetProperty("completedTasksDelay", out _));
        note.CompletedTasks = CompletedTasksPolicy.KeepInPlace;
        note.CompletedTasksDelayMinutes = 180;   // a stray value must not travel
        Assert.False(PayloadOf(note, key).TryGetProperty("completedTasksDelay", out _));
        note.CompletedTasks = CompletedTasksPolicy.DeleteAfterDelay;
        var payload = PayloadOf(note, key);
        Assert.Equal(3, payload.GetProperty("completedTasks").GetInt32());
        Assert.Equal(180, payload.GetProperty("completedTasksDelay").GetInt32());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(700000)]
    public void AnEnvelopeWithPolicy3AndAnInvalidOrMissingDelayReadsAsDefault_NeverAsDeleteNow(int minutes)
    {
        var key = new byte[32];
        var note = new Note
        {
            Id = Guid.NewGuid(), Text = "t", Color = "#EBD38B", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            State = NoteState.Active, ScreenOrigin = "primary", CompletedTasks = CompletedTasksPolicy.DeleteAfterDelay, CompletedTasksDelayMinutes = minutes
        };

        var read = SyncEnvelopeCodec.DecryptNote(SyncEnvelopeCodec.CreateNote(note, key, "d"), key);

        Assert.Equal(CompletedTasksPolicy.Default, read.CompletedTasks);
        Assert.Equal(0, read.CompletedTasksDelayMinutes);
    }

    [Fact]
    public void ARekeyedEnvelopeKeepsThePolicyAndTheDelay()
    {
        var key = new byte[32];
        var note = new Note
        {
            Id = Guid.NewGuid(), Text = "t", Color = "#EBD38B", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            State = NoteState.Active, ScreenOrigin = "primary", CompletedTasks = CompletedTasksPolicy.DeleteAfterDelay, CompletedTasksDelayMinutes = 90
        };

        var envelope = SyncService.CreateRekeyedNoteEnvelope(note, key, "d", DateTimeOffset.UtcNow.AddMinutes(1));

        var read = SyncEnvelopeCodec.DecryptNote(envelope, key);
        Assert.Equal(CompletedTasksPolicy.DeleteAfterDelay, read.CompletedTasks);
        Assert.Equal(90, read.CompletedTasksDelayMinutes);
    }

    [Fact]
    public void TheDelayCountsInTheContentComparison()
    {
        Note Make(int minutes) => new()
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"), Text = "t", Color = "#EBD38B", CreatedAt = DateTimeOffset.UnixEpoch, UpdatedAt = DateTimeOffset.UnixEpoch,
            State = NoteState.Active, ScreenOrigin = "primary", CompletedTasks = CompletedTasksPolicy.DeleteAfterDelay, CompletedTasksDelayMinutes = minutes
        };

        Assert.True(NoteEquivalence.SameContent(Make(180), Make(180)));
        Assert.False(NoteEquivalence.SameContent(Make(180), Make(360)));
    }

    [Fact]
    public void TheMergeKeepsPolicyAndDelayTogether_FromTheSideThatChangedThem()
    {
        Note Make(string text, CompletedTasksPolicy policy, int minutes, int second) => new()
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222222"), Text = text, Color = "#EBD38B", CreatedAt = DateTimeOffset.UnixEpoch,
            UpdatedAt = DateTimeOffset.UnixEpoch.AddSeconds(second), State = NoteState.Active, ScreenOrigin = "primary",
            CompletedTasks = policy, CompletedTasksDelayMinutes = minutes
        };
        var baseNote = Make("a\r\nb", CompletedTasksPolicy.Default, 0, 0);
        var local = Make("a\r\nb", CompletedTasksPolicy.DeleteAfterDelay, 180, 10);   // changed the rule
        var remote = Make("a\r\nb\r\nc", CompletedTasksPolicy.Default, 0, 20);        // changed the text

        var result = NoteMerge.Merge(baseNote, local, "a", remote, "b");

        Assert.False(result.Conflict);
        Assert.Equal(CompletedTasksPolicy.DeleteAfterDelay, result.Merged!.CompletedTasks);
        Assert.Equal(180, result.Merged.CompletedTasksDelayMinutes);
        Assert.Equal("a\r\nb\r\nc", result.Merged.Text);
    }

    [Fact]
    public void TwoPeopleSettingDifferentDelays_EndUpWithOneWholeChoice_NotAMixture()
    {
        var note = _a.Repository.Create("Compra\r\n☒ leche", "#EBD38B", "primary");
        ShareKeyAndSync();

        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.DeleteAfterDelay, 180);
        Thread.Sleep(30);
        _b.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.DeleteAfterDelay, 1440);   // the later choice
        SyncBoth();
        SyncBoth();

        var onA = _a.Repository.GetById(note.Id)!;
        var onB = _b.Repository.GetById(note.Id)!;
        Assert.Equal((onA.CompletedTasks, onA.CompletedTasksDelayMinutes), (onB.CompletedTasks, onB.CompletedTasksDelayMinutes));
        Assert.Equal((CompletedTasksPolicy.DeleteAfterDelay, 1440), (onA.CompletedTasks, onA.CompletedTasksDelayMinutes));
    }

    [Fact]
    public void ADeviceWithTheDeleteSwitchOff_ObeysTheNoteDelayItReceives_AndUsesTheNotesDelayNotItsOwn()
    {
        // The family case: A sets «delete after 1 h» on the shared list; B has «Delete completed tasks» off and a 1 day delay of its own.
        var line = "☒ leche";
        var kept = "☒ pan";
        var text = $"Compra\r\n{line}\r\n{kept}\r\n☐ huevos";
        var note = _a.Repository.Create(text, "#EBD38B", "primary");
        ShareKeyAndSync();
        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.DeleteAfterDelay, 60);
        SyncBoth();

        _b.Repository.RecordTaskCompletion(note.Id, TaskCompletion.HashLine(line), DateTimeOffset.UtcNow - TimeSpan.FromHours(2));      // past the note's hour
        _b.Repository.RecordTaskCompletion(note.Id, TaskCompletion.HashLine(kept), DateTimeOffset.UtcNow - TimeSpan.FromMinutes(20));   // still inside it
        var deviceB = new AppSettings { AutoHideCompletedTasks = false, AutoHideCompletedTasksDelayValue = 1, AutoHideCompletedTasksDelayUnit = TaskDelayUnit.Days };

        var changed = _b.Repository.PruneExpiredCompletedTasksInActiveNotes(deviceB, new HashSet<Guid>());
        SyncBoth();

        Assert.Equal(1, changed);
        var onB = _b.Repository.GetById(note.Id)!.Text;
        Assert.DoesNotContain(line, onB);
        Assert.Contains(kept, onB);
        Assert.Contains("☐ huevos", onB);
        Assert.Equal(onB, _a.Repository.GetById(note.Id)!.Text);   // A converges on the same text
    }

    [Fact]
    public void TheSweepTouchesNothingOnADeviceWithTheSwitchOff_WhenTheNoteHasNoRuleOfItsOwn()
    {
        var line = "☒ leche";
        var note = _a.Repository.Create($"Compra\r\n{line}", "#EBD38B", "primary");
        _a.Repository.RecordTaskCompletion(note.Id, TaskCompletion.HashLine(line), DateTimeOffset.UtcNow - TimeSpan.FromDays(30));

        var changed = _a.Repository.PruneExpiredCompletedTasksInActiveNotes(new AppSettings { AutoHideCompletedTasks = false }, new HashSet<Guid>());

        Assert.Equal(0, changed);
        Assert.Contains(line, _a.Repository.GetById(note.Id)!.Text);
    }

    [Fact]
    public void TheCheapCheckSeesOnlyActiveNotesWithAValidDeleteRule()
    {
        // The sweep of closed notes runs after every sync: with no rule of its own anywhere and the device switch off it must not read every note.
        var note = _a.Repository.Create("☒ a", "#EBD38B", "primary");
        Assert.False(_a.Repository.HasActiveNotesWithDeleteRule());

        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.KeepInPlace);
        Assert.False(_a.Repository.HasActiveNotesWithDeleteRule());

        _a.Repository.SetCompletedTasksPolicy(note.Id, CompletedTasksPolicy.DeleteAfterDelay, 180);
        Assert.True(_a.Repository.HasActiveNotesWithDeleteRule());

        _a.Repository.SetState(note.Id, NoteState.Trashed);
        Assert.False(_a.Repository.HasActiveNotesWithDeleteRule());
    }

    [Theory]
    [InlineData(60, 1, TaskDelayUnit.Hours)]
    [InlineData(180, 3, TaskDelayUnit.Hours)]
    [InlineData(1440, 1, TaskDelayUnit.Days)]
    [InlineData(2880, 2, TaskDelayUnit.Days)]
    [InlineData(10080, 1, TaskDelayUnit.Weeks)]
    [InlineData(20160, 2, TaskDelayUnit.Weeks)]
    [InlineData(1500, 25, TaskDelayUnit.Hours)]      // not a whole number of days: hours
    [InlineData(90, 2, TaskDelayUnit.Hours)]         // rounded up to the smallest unit a note accepts
    [InlineData(525600, 365, TaskDelayUnit.Days)]    // a year is 365 days, not a whole number of weeks
    public void ANoteDelayIsShownInTheLargestExactUnit_HoursAtLeast(int minutes, int expectedValue, TaskDelayUnit expectedUnit)
    {
        var (value, unit) = CompletedTasksPolicyRules.SplitNoteDelay(minutes);

        Assert.Equal((expectedValue, expectedUnit), (value, unit));
    }

    [Theory]
    [InlineData(3, TaskDelayUnit.Hours, 180)]
    [InlineData(1, TaskDelayUnit.Days, 1440)]
    [InlineData(2, TaskDelayUnit.Weeks, 20160)]
    [InlineData(0, TaskDelayUnit.Hours, 60)]          // never below the minimum
    [InlineData(999, TaskDelayUnit.Weeks, 525600)]    // never above a year
    [InlineData(30, TaskDelayUnit.Minutes, 60)]       // minutes are not a unit of a note delay: clamped to the hour
    public void TheNumberAndUnitTurnIntoAValidNoteDelay(int value, TaskDelayUnit unit, int expectedMinutes) =>
        Assert.Equal(expectedMinutes, CompletedTasksPolicyRules.NoteDelayMinutes(value, unit));

    private static JsonElement PayloadOf(Note note, byte[] key)
    {
        var envelope = SyncEnvelopeCodec.CreateNote(note, key, "d");
        using var cipher = new ContentCipher(key);
        var plain = cipher.Decrypt(new EncryptedContent(
            Convert.FromBase64String(envelope.CipherText!), Convert.FromBase64String(envelope.Nonce!), Convert.FromBase64String(envelope.Tag!)));
        return JsonDocument.Parse(Convert.FromBase64String(plain)).RootElement.Clone();
    }

    private void ShareKeyAndSync()
    {
        _b.Sync.ImportSyncCode(_a.Sync.GetOrCreateSyncCode());
        SyncBoth();
    }

    private void SyncBoth()
    {
        Assert.True(_a.Sync.Synchronize().Succeeded);
        Assert.True(_b.Sync.Synchronize().Succeeded);
        Assert.True(_a.Sync.Synchronize().Succeeded);
    }

    private Device CreateDevice(string deviceId)
    {
        var deviceRoot = Path.Combine(_root, deviceId);
        Directory.CreateDirectory(deviceRoot);
        var settingsService = new SettingsService(Path.Combine(deviceRoot, "settings.json"));
        var settings = new AppSettings
        {
            SyncEnabled = true, SyncTransport = SyncTransportKind.Folder, SyncFolderPath = _sharedFolder, SyncDeviceId = deviceId
        };
        settingsService.Save(settings);
        var databasePath = Path.Combine(deviceRoot, "notes.db");
        var repository = new NotesRepository(new NotesDatabase(databasePath), new ContentCipher(new byte[32]));
        return new Device(databasePath, repository, new SyncService(repository, settings, settingsService));
    }

    public void Dispose()
    {
        foreach (var device in new[] { _a, _b })
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = device.DatabasePath }.ToString());
            SqliteConnection.ClearPool(connection);
        }
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private sealed record Device(string DatabasePath, NotesRepository Repository, SyncService Sync);
}
