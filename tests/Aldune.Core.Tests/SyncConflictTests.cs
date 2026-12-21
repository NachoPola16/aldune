using Microsoft.Data.Sqlite;

namespace Aldune.Core.Tests;

/// <summary>
/// Reproduces the first real multi-device scenarios against two independent databases and one
/// shared folder transport. These tests deliberately sync in both directions instead of testing
/// only SyncVersion.Compare, because the dangerous bugs live at the boundary between tombstones,
/// encrypted envelopes and repository application.
/// </summary>
public sealed class SyncConflictTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"aldune-sync-conflicts-{Guid.NewGuid():N}");
    private readonly string _sharedFolder;
    private readonly Device _deviceA;
    private readonly Device _deviceB;

    public SyncConflictTests()
    {
        _sharedFolder = Path.Combine(_root, "shared");
        Directory.CreateDirectory(_sharedFolder);
        _deviceA = CreateDevice("device-a");
        _deviceB = CreateDevice("device-b");
    }

    [Fact]
    public void Signal_IsSyncedAfterSyncing_AndPendingAfterALocalEdit()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        SyncSignalState SignalOnA() => NoteSyncSignal.For(
            _deviceA.Repository.GetAllForSync().Single(), _deviceA.Settings,
            _deviceA.Repository.GetSyncBases().GetValueOrDefault(note.Id), false);

        Assert.Equal(SyncSignalState.Synced, SignalOnA());
        _deviceA.Repository.UpdateText(note.Id, "editada");
        Assert.Equal(SyncSignalState.Pending, SignalOnA());
    }

    [Fact]
    public void ConcurrentEdits_UseTheNewestVersionAndConverge()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        // B publishes first; A edits second, so A is the deterministic winner. B must converge
        // to A on its next sync instead of keeping the stale local text.
        _deviceB.Repository.UpdateText(note.Id, "edit from B");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Thread.Sleep(20);
        _deviceA.Repository.UpdateText(note.Id, "edit from A");

        var uploaded = _deviceA.Sync.Synchronize();
        var downloaded = _deviceB.Sync.Synchronize();

        Assert.True(uploaded.Succeeded, uploaded.Error);
        Assert.True(downloaded.Succeeded, downloaded.Error);
        // Solo A vio las dos ediciones: el conflicto es suyo. B no había tocado nada desde la última
        // versión común, así que recibir la de A es una actualización normal.
        Assert.Equal(1, uploaded.ConflictsResolved);
        Assert.Equal(0, downloaded.ConflictsResolved);
        Assert.Equal("edit from A", _deviceB.Repository.GetAllForSync().Single().Text);
        Assert.Empty(_deviceB.Sync.GetConflicts());

        // The losing version remains recoverable locally and can be promoted deliberately. The
        // restore gets a fresh timestamp so the next sync can publish the user's decision.
        var conflict = _deviceA.Sync.GetConflicts().Single();
        Assert.True(_deviceA.Repository.HasSyncConflict(note.Id));
        Assert.False(_deviceB.Repository.HasSyncConflict(note.Id));
        Assert.True(_deviceA.Sync.RestoreConflict(conflict.Id));
        Assert.Equal("edit from B", _deviceA.Repository.GetAllForSync().Single().Text);
        Assert.Empty(_deviceA.Sync.GetConflicts());
    }

    [Fact]
    public void MergeConflict_KeepsLinesFromBothVersionsAndClosesTheConflict()
    {
        var note = _deviceA.Repository.Create("compra\npan", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        // The same line edited differently on both sides: not something the automatic merge can decide.
        _deviceB.Repository.UpdateText(note.Id, "compra\npan integral");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Thread.Sleep(20);
        _deviceA.Repository.UpdateText(note.Id, "compra\npan de molde");
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);

        var conflict = _deviceA.Sync.GetConflicts().Single();
        Assert.True(_deviceA.Sync.MergeConflict(conflict.Id));

        Assert.Equal("compra\npan integral\npan de molde", _deviceA.Repository.GetAllForSync().Single().Text);
        Assert.Empty(_deviceA.Sync.GetConflicts());
        Assert.False(_deviceA.Sync.MergeConflict(conflict.Id)); // ya no existe
    }

    [Fact]
    public void SuccessiveTextEditsFromAnotherDevice_DoNotConflict_WhenAnotherProfileAdvancedTheLocalNote()
    {
        // Real case (a family list synced through two profiles): the phone's first edit reaches this PC through
        // the OTHER profile, so the note moves ahead but this profile's agreed base stays behind. The phone's second
        // edit then arrives here as the remote side. Both sides "changed since the base", and the same lines differ,
        // yet they are two successive edits of one device: there is nothing to choose, the newest simply wins.
        var note = _deviceA.Repository.Create("compra\npan", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        _deviceB.Repository.UpdateText(note.Id, "compra\npan integral");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        _deviceA.Repository.ApplySyncNote(_deviceB.Repository.GetById(note.Id)!, "device-b");

        Thread.Sleep(20);
        _deviceB.Repository.UpdateText(note.Id, "compra\npan de molde");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        var result = _deviceA.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(0, result.ConflictsResolved);
        Assert.Empty(_deviceA.Sync.GetConflicts());
        Assert.Equal("compra\npan de molde", _deviceA.Repository.GetById(note.Id)!.Text);
        AssertQuietRound();
    }

    [Fact]
    public void DivergentProtectedVersionsFromTheSameDevice_StayAConflict()
    {
        const string password = "test password";
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        _deviceA.Repository.Protect(note.Id, password);
        ShareKeyAndSynchronizeInitialNote(note.Id);

        _deviceB.Repository.UpdateProtectedText(note.Id, "first edit", password);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        var firstEdit = _deviceB.Repository.GetById(note.Id)!;
        _deviceA.Repository.ApplySyncNote(firstEdit, "device-b");

        Thread.Sleep(20);
        _deviceB.Repository.UpdateProtectedText(note.Id, "second edit", password);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        var secondEdit = _deviceB.Repository.GetById(note.Id)!;

        var result = _deviceA.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(1, result.ConflictsResolved);
        var conflict = Assert.Single(_deviceA.Sync.GetConflicts());
        Assert.Equal(secondEdit.ProtectedContent!.CipherText, _deviceA.Repository.GetById(note.Id)!.ProtectedContent!.CipherText);
        Assert.Equal(firstEdit.ProtectedContent!.CipherText, conflict.Losing.Note!.ProtectedContent!.CipherText);
    }

    [Fact]
    public void TrashAndEditFromTheSameDevice_StayAConflict()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        _deviceB.Repository.UpdateText(note.Id, "edited");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        _deviceA.Repository.ApplySyncNote(_deviceB.Repository.GetById(note.Id)!, "device-b");

        Thread.Sleep(20);
        _deviceB.Repository.SetState(note.Id, NoteState.Trashed);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        var result = _deviceA.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(1, result.ConflictsResolved);
        var conflict = Assert.Single(_deviceA.Sync.GetConflicts());
        Assert.Equal(NoteState.Trashed, _deviceA.Repository.GetById(note.Id)!.State);
        Assert.Equal(NoteState.Active, conflict.Losing.Note!.State);
        Assert.Equal("edited", conflict.Losing.Note.Text);
    }

    [Fact]
    public void LocalEditAndRemoteEditWithOwnDeviceId_StayAConflictWithoutAnotherProfileBase()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        // A restored installation can continue from an older copy with the same device id.
        _deviceB.Settings.SyncDeviceId = _deviceA.Settings.SyncDeviceId;
        _deviceA.Repository.UpdateText(note.Id, "local edit");
        Thread.Sleep(20);
        _deviceB.Repository.UpdateText(note.Id, "remote edit");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        var result = _deviceA.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(1, result.ConflictsResolved);
        var conflict = Assert.Single(_deviceA.Sync.GetConflicts());
        Assert.Equal(_deviceA.Settings.SyncDeviceId, conflict.Winner.DeviceId);
        Assert.Equal(conflict.Winner.DeviceId, conflict.Losing.DeviceId);
        Assert.Equal("remote edit", _deviceA.Repository.GetById(note.Id)!.Text);
        Assert.Equal("local edit", conflict.Losing.Note!.Text);
    }

    [Fact]
    public void RestoredDeviceThatAlreadyUploadedElsewhere_KeepsTheOlderRemoteBranch()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        _deviceB.Settings.SyncDeviceId = _deviceA.Settings.SyncDeviceId;
        _deviceB.Repository.UpdateText(note.Id, "before restore");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Thread.Sleep(20);
        _deviceA.Repository.UpdateText(note.Id, "after restore");
        var local = _deviceA.Repository.GetById(note.Id)!;
        _deviceA.Repository.SetSyncBases(new Dictionary<Guid, SyncBaseVersion>
        {
            [note.Id] = new(local.UpdatedAt, _deviceA.Settings.SyncDeviceId!)
        }, "other-profile");

        var result = _deviceA.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Contains(_deviceA.Repository.GetVersions(note.Id), version => version.Text == "before restore");
    }

    [Fact]
    public void ADeletionFromTheSameDeviceAgainstALocalUnsyncedEdit_StaysAConflict()
    {
        // The same-device rule is for successive edits only: a deletion would otherwise erase text nobody had a chance to keep.
        var note = _deviceA.Repository.Create("compra\npan", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        _deviceB.Repository.UpdateText(note.Id, "compra\npan integral");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        _deviceA.Repository.ApplySyncNote(_deviceB.Repository.GetById(note.Id)!, "device-b");

        Thread.Sleep(20);
        Assert.True(_deviceB.Repository.Delete(note.Id));
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        var result = _deviceA.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(1, result.ConflictsResolved);
        Assert.Single(_deviceA.Sync.GetConflicts());
    }

    [Fact]
    public void SameChangeOnBothDevices_IsNotAConflict()
    {
        // La migración de temas recolorea la misma nota en cada equipo que actualiza: mismo
        // resultado, fechas distintas. Antes eso contaba como conflicto (IsRealConflict solo mira
        // fechas) y llenaba la cola con falsos conflictos.
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        _deviceB.Repository.SetColor(note.Id, "#C2D4FF");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Thread.Sleep(20);
        _deviceA.Repository.SetColor(note.Id, "#C2D4FF");

        var uploaded = _deviceA.Sync.Synchronize();
        var downloaded = _deviceB.Sync.Synchronize();

        Assert.True(uploaded.Succeeded, uploaded.Error);
        Assert.True(downloaded.Succeeded, downloaded.Error);
        Assert.Equal(0, uploaded.ConflictsResolved);
        Assert.Empty(_deviceA.Sync.GetConflicts());
        Assert.Empty(_deviceB.Sync.GetConflicts());
        Assert.Equal("#C2D4FF", _deviceB.Repository.GetAllForSync().Single().Color);
    }

    [Fact]
    public void ThemeMigrationOnBothDevices_ConvergesWithoutConflict()
    {
        // El caso real: los dos equipos actualizan a la 1.5 y migran la misma nota del Sereno
        // antiguo antes de sincronizar.
        var note = _deviceA.Repository.Create("original", NoteThemes.LegacySereneLightColors[2], "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        ThemeMigrations.Run(_deviceA.Settings, _deviceA.Repository);
        ThemeMigrations.Run(_deviceB.Settings, _deviceB.Repository);
        foreach (var device in new[] { _deviceA, _deviceB, _deviceA })
        {
            var result = device.Sync.Synchronize();
            Assert.True(result.Succeeded, result.Error);
            Assert.Equal(0, result.ConflictsResolved);
        }

        var renewed = NoteThemes.Resolve(NoteThemes.SereneId, null).LightColors[2];
        Assert.Equal(renewed, _deviceA.Repository.GetAllForSync().Single().Color);
        Assert.Equal(renewed, _deviceB.Repository.GetAllForSync().Single().Color);
        Assert.Empty(_deviceA.Sync.GetConflicts());
        Assert.Empty(_deviceB.Sync.GetConflicts());
    }

    [Fact]
    public void ThemeMigration_DoesNotBeatARealEditFromAnOlderVersion()
    {
        // B sigue en la 1.4 y edita el texto; A migra después. La edición del usuario tiene que
        // ganar: el recoloreo conserva la fecha de la nota (+1 ms) y no puede pasar por delante.
        var note = _deviceA.Repository.Create("original", NoteThemes.LegacySereneDarkColors[1], "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        Thread.Sleep(20);
        _deviceB.Repository.UpdateText(note.Id, "edit from B");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        ThemeMigrations.Run(_deviceA.Settings, _deviceA.Repository);

        var result = _deviceA.Sync.Synchronize();
        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(0, result.ConflictsResolved);
        Assert.Equal("edit from B", _deviceA.Repository.GetAllForSync().Single().Text);
    }

    [Fact]
    public void ThemeMigrationOnALateDevice_DoesNotConflictWithEditsMadeElsewhere()
    {
        // El camino normal con varios equipos: B actualiza, migra y luego se edita la nota en B;
        // días después actualiza A. El recoloreo de A no es un cambio del usuario: no hay nada que elegir.
        var note = _deviceA.Repository.Create("original", NoteThemes.LegacySereneDarkColors[3], "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        ThemeMigrations.Run(_deviceB.Settings, _deviceB.Repository);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Thread.Sleep(20);
        _deviceB.Repository.UpdateText(note.Id, "edit from B");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        ThemeMigrations.Run(_deviceA.Settings, _deviceA.Repository);
        var result = _deviceA.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(0, result.ConflictsResolved);
        var onA = _deviceA.Repository.GetAllForSync().Single();
        Assert.Equal("edit from B", onA.Text);
        Assert.Equal(NoteThemes.Resolve(NoteThemes.SereneId, null).DarkColors[3], onA.Color);
    }

    [Fact]
    public void ALocalEditAfterMigration_DoesNotConflictWithTheOtherDevicesRecolor()
    {
        // Al revés: B solo migró; A migró y además editó. Gana la edición de A sin dejar conflicto.
        var note = _deviceA.Repository.Create("original", NoteThemes.LegacySereneDarkColors[4], "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        ThemeMigrations.Run(_deviceB.Settings, _deviceB.Repository);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        ThemeMigrations.Run(_deviceA.Settings, _deviceA.Repository);
        Thread.Sleep(20);
        _deviceA.Repository.UpdateText(note.Id, "edit from A");

        var uploaded = _deviceA.Sync.Synchronize();
        var downloaded = _deviceB.Sync.Synchronize();

        Assert.True(uploaded.Succeeded, uploaded.Error);
        Assert.Equal(0, uploaded.ConflictsResolved);
        Assert.Equal(0, downloaded.ConflictsResolved);
        Assert.Equal("edit from A", _deviceB.Repository.GetAllForSync().Single().Text);
    }

    [Fact]
    public void RecolorOnOneDeviceAndEditOnTheOther_MergesAndKeepsTheEdit()
    {
        // La equivalencia no puede tragarse una edición real: color en B, texto en A. Ahora se fusionan.
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        _deviceB.Repository.SetColor(note.Id, "#C2D4FF");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Thread.Sleep(20);
        _deviceA.Repository.UpdateText(note.Id, "edit from A");

        var uploaded = _deviceA.Sync.Synchronize();

        Assert.True(uploaded.Succeeded, uploaded.Error);
        Assert.Equal(0, uploaded.ConflictsResolved);
        Assert.Equal(1, uploaded.Merged);
        var merged = _deviceA.Repository.GetAllForSync().Single();
        Assert.Equal("edit from A", merged.Text);
        Assert.Equal("#C2D4FF", merged.Color);
    }

    [Fact]
    public void DismissAllConflicts_ClearsTheQueueWithoutTouchingTheNotes()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        // Two divergent edits leave a conflict on A, the side that saw both. Dismissing all has to empty the
        // queue without applying anything and without touching the notes themselves.
        _deviceB.Repository.UpdateText(note.Id, "edit from B");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Thread.Sleep(20);
        _deviceA.Repository.UpdateText(note.Id, "edit from A");
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        var conflictsBefore = _deviceA.Sync.GetConflicts().Count;
        Assert.True(conflictsBefore > 0);
        var textBefore = _deviceA.Repository.GetAllForSync().Single().Text;

        var dismissed = _deviceA.Sync.DismissAllConflicts();

        Assert.Equal(conflictsBefore, dismissed);
        Assert.Empty(_deviceA.Sync.GetConflicts());
        Assert.Equal(textBefore, _deviceA.Repository.GetAllForSync().Single().Text);
        Assert.Equal(0, _deviceA.Sync.DismissAllConflicts());
    }

    [Fact]
    public void NewerEdit_BeatsAnOlderLocalDeleteAndReachesTheDeletingDevice()
    {
        // A borra (lápida local) sin sincronizar; B edita después y sube. En la pasada de A la versión remota es más reciente que
        // su lápida: se aplica. La foto local solo guarda notas vivas, así que "no está en la foto" no puede contar como "cambió aquí".
        var note = _deviceA.Repository.Create("original", "#AAE6B1", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        Assert.True(_deviceA.Repository.Delete(note.Id));
        Thread.Sleep(20);
        _deviceB.Repository.UpdateText(note.Id, "edit after the delete");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        var result = _deviceA.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("edit after the delete", _deviceA.Repository.GetAllForSync().Single().Text);
        Assert.Equal(1, result.Downloaded);
    }

    [Fact]
    public void NewerDelete_BeatsAnOlderEditAndDoesNotResurrect()
    {
        var note = _deviceA.Repository.Create("original", "#AAE6B1", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        _deviceB.Repository.UpdateText(note.Id, "stale edit");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Thread.Sleep(20);
        Assert.True(_deviceA.Repository.Delete(note.Id));

        var uploaded = _deviceA.Sync.Synchronize();
        var downloaded = _deviceB.Sync.Synchronize();

        Assert.True(uploaded.Succeeded, uploaded.Error);
        Assert.True(downloaded.Succeeded, downloaded.Error);
        Assert.Equal(1, uploaded.ConflictsResolved);
        Assert.Equal(0, downloaded.ConflictsResolved);
        Assert.Empty(_deviceB.Repository.GetAllForSync());
        Assert.Equal("device-a", _deviceB.Repository.GetSyncTombstones().Single().DeviceId);
    }

    [Fact]
    public void TombstoneEnvelope_UsesPublishingDeviceForTieBreaks()
    {
        var noteId = Guid.NewGuid();
        var deletedAt = DateTimeOffset.UtcNow;
        var tombstone = new SyncTombstone(noteId, deletedAt, "database-owner");

        var envelope = SyncEnvelopeCodec.CreateTombstone(tombstone, new byte[32], "publishing-device");

        Assert.Equal("publishing-device", envelope.DeviceId);
        Assert.Equal(deletedAt, envelope.UpdatedAt);
    }

    [Fact]
    public void TombstoneEnvelope_IsAuthenticatedWithTheSyncKey()
    {
        var key = new byte[32];
        var envelope = SyncEnvelopeCodec.CreateTombstone(
            new SyncTombstone(Guid.NewGuid(), DateTimeOffset.UtcNow, "a"), key, "a");

        Assert.True(SyncEnvelopeCodec.IsAuthenticTombstone(envelope, key));

        var otherKey = new byte[32];
        otherKey[0] = 1;
        Assert.False(SyncEnvelopeCodec.IsAuthenticTombstone(envelope, otherKey));

        // Cambiar la fecha visible (para ganar a cualquier edición) rompe la autenticación.
        envelope.UpdatedAt = envelope.UpdatedAt.AddYears(10);
        Assert.False(SyncEnvelopeCodec.IsAuthenticTombstone(envelope, key));
    }

    [Fact]
    public void ForgedTombstone_IsIgnoredAndTheNoteStaysAsItWas()
    {
        // Quien puede escribir en el almacén (el servidor, el NAS, la cuenta de Nextcloud) pero no
        // tiene la clave no puede fabricar un borrado: antes bastaba un sobre sin cifrar con el id
        // y una fecha futura para borrar la nota para siempre en todos los dispositivos.
        var note = _deviceA.Repository.Create("importante", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        new FolderSyncTransport(_sharedFolder).Write(new SyncEnvelope
        {
            NoteId = note.Id,
            Tombstone = true,
            UpdatedAt = DateTimeOffset.UtcNow.AddYears(1),
            DeviceId = "attacker",
        });

        var result = _deviceB.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        var survivor = Assert.Single(_deviceB.Repository.GetAllForSync());
        Assert.Equal("importante", survivor.Text);
        Assert.Equal(NoteState.Active, survivor.State);
        Assert.Empty(_deviceB.Repository.GetSyncTombstones());
        Assert.Empty(_deviceB.Sync.GetConflicts());
    }

    [Fact]
    public void ForgedTombstone_ForANoteThisDeviceNeverHad_IsIgnored()
    {
        _deviceA.Sync.ImportSyncCode(_deviceB.Sync.GetOrCreateSyncCode());
        var unknown = Guid.NewGuid();
        new FolderSyncTransport(_sharedFolder).Write(new SyncEnvelope
        {
            NoteId = unknown,
            Tombstone = true,
            UpdatedAt = DateTimeOffset.UtcNow,
            DeviceId = "attacker",
        });

        var result = _deviceA.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Empty(_deviceA.Repository.GetSyncTombstones());
    }

    [Fact]
    public void SelectedScope_ExchangesOnlyTheChosenNote()
    {
        var selected = _deviceA.Repository.Create("shared", "#EBD38B", "primary");
        _deviceA.Repository.Create("private", "#AAE6B1", "primary");
        _deviceA.Settings.SyncScope = SyncScopeKind.SelectedNotes;
        _deviceA.Settings.SyncNoteIds = new List<Guid> { selected.Id };

        var code = _deviceA.Sync.GetOrCreateSyncCode();
        _deviceB.Sync.ImportSyncCode(code);
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Assert.Single(_deviceB.Repository.GetAllForSync());

        _deviceB.Repository.Create("created on B", "#83E7F2", "primary");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);

        Assert.DoesNotContain(_deviceA.Repository.GetAllForSync(), note => note.Text == "created on B");
    }

    [Fact]
    public void SharedProfileCodeCarriesTheSelectionToANewDevice()
    {
        var selected = _deviceA.Repository.Create("shared with another user", "#EBD38B", "primary");
        _deviceA.Repository.Create("private", "#AAE6B1", "primary");
        _deviceA.Settings.SyncScope = SyncScopeKind.SelectedNotes;
        _deviceA.Settings.SyncNoteIds = new List<Guid> { selected.Id };

        var code = _deviceA.Sync.GetOrCreateShareCode();
        _deviceB.Sync.ImportSyncCode(code);

        Assert.Equal(SyncScopeKind.SelectedNotes, _deviceB.Settings.SyncScope);
        Assert.Equal(new[] { selected.Id }, _deviceB.Settings.SyncNoteIds);
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Assert.Equal("shared with another user", _deviceB.Repository.GetAllForSync().Single().Text);
    }

    [Fact]
    public void RevokingSharedAccessRequiresANewInvitation()
    {
        var note = _deviceA.Repository.Create("shared", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        Assert.True(_deviceA.Sync.RevokeSharedAccess(out var error), error);

        // El código antiguo ya no puede descifrar la nueva versión del sobre.
        var oldCodeResult = _deviceB.Sync.Synchronize();
        Assert.False(oldCodeResult.Succeeded);

        _deviceB.Sync.ImportSyncCode(_deviceA.Sync.GetOrCreateSyncCode());
        var updated = _deviceB.Sync.Synchronize();
        Assert.True(updated.Succeeded, updated.Error);
        Assert.Equal("shared", _deviceB.Repository.GetAllForSync().Single().Text);
    }

    [Fact]
    public void DeletionsStayAuthenticAfterRevokingSharedAccess()
    {
        // Al rotar la clave los borrados se vuelven a firmar con la nueva. Si la fecha del sobre se
        // cambiara después de firmar, el otro dispositivo los tomaría por falsos y no borraría.
        var kept = _deviceA.Repository.Create("se queda", "#EBD38B", "primary");
        var deleted = _deviceA.Repository.Create("se borra", "#AAE6B1", "primary");
        _deviceB.Sync.ImportSyncCode(_deviceA.Sync.GetOrCreateSyncCode());
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Assert.Equal(2, _deviceB.Repository.GetAllForSync().Count);

        Assert.True(_deviceA.Repository.Delete(deleted.Id));
        Assert.True(_deviceA.Sync.RevokeSharedAccess(out var error), error);
        _deviceB.Sync.ImportSyncCode(_deviceA.Sync.GetOrCreateSyncCode());
        var result = _deviceB.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(kept.Id, Assert.Single(_deviceB.Repository.GetAllForSync()).Id);
    }

    [Fact]
    public void ForgedFutureTombstone_DoesNotFreezeTheNote()
    {
        // Un borrado sin firmar con fecha futura ganaba siempre la comparación de versiones: el
        // almacén se negaba a guardar encima cualquier edición y la nota dejaba de sincronizarse
        // sin ningún error. Ahora se quita del almacén y la nota se vuelve a publicar.
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        new FolderSyncTransport(_sharedFolder).Write(new SyncEnvelope
        {
            NoteId = note.Id,
            Tombstone = true,
            UpdatedAt = DateTimeOffset.UtcNow.AddYears(50),
            DeviceId = "attacker",
        });

        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        _deviceA.Repository.UpdateText(note.Id, "editada en A");
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        Assert.Equal("editada en A", Assert.Single(_deviceB.Repository.GetAllForSync()).Text);
    }

    [Fact]
    public void UnsignedTombstone_IsIgnored_TheNoteStaysActiveAndIsPublishedAgain()
    {
        // Un borrado sin firma ya no manda la nota a la papelera: quien tuviera el token sin la clave podía
        // vaciar las notas con ellos (la purga a los 30 días los hacía definitivos). Se ignora, y como su fecha
        // es más nueva que la de la nota se quita del almacén para que la nota vuelva a publicarse.
        var note = _deviceA.Repository.Create("borrada por quien no tiene la clave", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        new FolderSyncTransport(_sharedFolder).Write(new SyncEnvelope
        {
            NoteId = note.Id,
            Tombstone = true,
            UpdatedAt = DateTimeOffset.UtcNow,
            DeviceId = "old-device",
        });

        var result = _deviceB.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(NoteState.Active, Assert.Single(_deviceB.Repository.GetAllForSync()).State);
        Assert.Empty(_deviceB.Repository.GetSyncTombstones());

        // La nota sigue activa en el otro equipo y el almacén vuelve a tener su versión firmada.
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.Equal(NoteState.Active, Assert.Single(_deviceA.Repository.GetAllForSync()).State);
        Assert.False(new FolderSyncTransport(_sharedFolder).ReadAll().Single(o => o.Envelope.NoteId == note.Id).Envelope.Tombstone);
    }

    [Fact]
    public void AnUnreadableObject_IsSkippedAndTheRestStillSyncs()
    {
        // Un solo objeto que no se puede descifrar paraba toda la sincronización de todos los
        // dispositivos hasta borrarlo a mano.
        var note = _deviceA.Repository.Create("buena", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        new FolderSyncTransport(_sharedFolder).Write(new SyncEnvelope
        {
            NoteId = Guid.NewGuid(),
            UpdatedAt = DateTimeOffset.UtcNow,
            DeviceId = "other",
            CipherText = Convert.ToBase64String(new byte[32]),
            Nonce = Convert.ToBase64String(new byte[12]),
            Tag = Convert.ToBase64String(new byte[16]),
        });
        _deviceA.Repository.UpdateText(note.Id, "sigue sincronizando");

        var uploaded = _deviceA.Sync.Synchronize();
        var downloaded = _deviceB.Sync.Synchronize();

        Assert.True(uploaded.Succeeded, uploaded.Error);
        Assert.True(downloaded.Succeeded, downloaded.Error);
        Assert.Equal("sigue sincronizando", Assert.Single(_deviceB.Repository.GetAllForSync()).Text);
    }

    [Fact]
    public void ADeviceWithARevokedCode_FailsBeforeUploadingAnything()
    {
        // Con el código revocado no puede leer nada del almacén. Antes subía primero sus notas nuevas,
        // cifradas con la clave vieja, y el resto de dispositivos ya no podía sincronizar.
        var note = _deviceA.Repository.Create("compartida", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        Assert.True(_deviceA.Sync.RevokeSharedAccess(out var error), error);
        var stale = _deviceB.Repository.Create("nueva en B con el código viejo", "#AAE6B1", "primary");

        var result = _deviceB.Sync.Synchronize();

        Assert.False(result.Succeeded);
        Assert.DoesNotContain(new FolderSyncTransport(_sharedFolder).ReadAll(), item => item.Envelope.NoteId == stale.Id);
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
    }

    [Fact]
    public void ChangingOnlyTheTags_Syncs()
    {
        var note = _deviceA.Repository.Create("con etiquetas", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        Thread.Sleep(20);

        _deviceA.Repository.SetTags(note.Id, new[] { "Trabajo" });
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        Assert.Equal(new[] { "Trabajo" }, Assert.Single(_deviceB.Repository.GetAllForSync()).Tags);
    }

    [Fact]
    public void DeletingATag_Syncs()
    {
        var note = _deviceA.Repository.Create("con etiquetas", "#EBD38B", "primary");
        _deviceA.Repository.SetTags(note.Id, new[] { "Trabajo" });
        ShareKeyAndSynchronizeInitialNote(note.Id);
        Thread.Sleep(20);

        _deviceA.Repository.DeleteTag("Trabajo");
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        Assert.Empty(Assert.Single(_deviceB.Repository.GetAllForSync()).Tags);
    }

    // Una versión recibida se tiene que reconocer como la misma que hay en el almacén. Antes cada
    // dispositivo firmaba con su propio id todo lo que tenía, y en el empate de fecha el id decidía:
    // el de id mayor volvía a subir lo recibido y el de id menor lo volvía a aplicar (y a guardar
    // como conflicto) en cada sincronización, para siempre.
    [Fact]
    public void NoteReceivedFromTheOtherDevice_IsNotEchoedBackOnLaterSyncs()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        AssertQuietRound();
        Assert.Empty(_deviceA.Sync.GetConflicts());
        Assert.Empty(_deviceB.Sync.GetConflicts());
    }

    [Fact]
    public void EditReceivedByTheLowerDeviceId_IsNotReappliedOnLaterSyncs()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        Thread.Sleep(20);

        _deviceB.Repository.UpdateText(note.Id, "edit from B");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.Equal("edit from B", _deviceA.Repository.GetAllForSync().Single().Text);

        AssertQuietRound();
    }

    [Fact]
    public void DeletionReceivedFromTheOtherDevice_IsNotEchoedBackOnLaterSyncs()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        Thread.Sleep(20);

        Assert.True(_deviceA.Repository.Delete(note.Id));
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        var applied = _deviceB.Sync.Synchronize();
        Assert.Equal(1, applied.TombstonesApplied);

        AssertQuietRound();
    }

    // Una edición normal en otro dispositivo no es un conflicto: este no había cambiado nada desde
    // la última versión común. Antes se guardaba uno por cada nota que llegaba cambiada, y la cola
    // de conflictos se llenaba (un usuario llegó a tener 200) de "versiones perdedoras" que solo
    // eran la versión anterior de la misma nota.
    [Fact]
    public void EditMadeOnlyOnTheOtherDevice_IsNotAConflict()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        Thread.Sleep(20);

        _deviceA.Repository.UpdateText(note.Id, "edit from A");
        var uploaded = _deviceA.Sync.Synchronize();
        var downloaded = _deviceB.Sync.Synchronize();

        Assert.Equal(0, uploaded.ConflictsResolved);
        Assert.Equal(0, downloaded.ConflictsResolved);
        Assert.Equal("edit from A", _deviceB.Repository.GetAllForSync().Single().Text);
        Assert.Empty(_deviceA.Sync.GetConflicts());
        Assert.Empty(_deviceB.Sync.GetConflicts());

        // Y en el otro sentido, ya con la base guardada en los dos.
        Thread.Sleep(20);
        _deviceB.Repository.UpdateText(note.Id, "edit from B");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.Equal("edit from B", _deviceA.Repository.GetAllForSync().Single().Text);
        Assert.Empty(_deviceA.Sync.GetConflicts());
        Assert.Empty(_deviceB.Sync.GetConflicts());
    }

    [Fact]
    public void DeletionMadeOnlyOnTheOtherDevice_IsNotAConflict()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        Thread.Sleep(20);

        Assert.True(_deviceA.Repository.Delete(note.Id));
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        var applied = _deviceB.Sync.Synchronize();

        Assert.Equal(1, applied.TombstonesApplied);
        Assert.Equal(0, applied.ConflictsResolved);
        Assert.Empty(_deviceB.Sync.GetConflicts());
    }

    // Tras actualizar desde una versión sin base ni autor, las notas que ya coinciden (misma fecha,
    // aunque cada dispositivo las firmara con su id) no deben inventarse conflictos.
    [Fact]
    public void AfterUpgrading_NotesThatAlreadyMatch_DoNotBecomeConflicts()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        ForgetSyncHistory(_deviceA);
        ForgetSyncHistory(_deviceB);

        foreach (var device in new[] { _deviceA, _deviceB, _deviceA, _deviceB })
            Assert.Equal(0, device.Sync.Synchronize().ConflictsResolved);
        Assert.Empty(_deviceA.Sync.GetConflicts());
        Assert.Empty(_deviceB.Sync.GetConflicts());
        AssertQuietRound();
        Thread.Sleep(20);
        _deviceA.Repository.UpdateText(note.Id, "edit from A");
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.Equal(0, _deviceB.Sync.Synchronize().ConflictsResolved);
        Assert.Empty(_deviceB.Sync.GetConflicts());
    }

    [Fact]
    public void TagScope_RemovingTheTagHere_DoesNotRevertTheNoteToTheStoreVersion()
    {
        // Con alcance por etiqueta, la nota que pierde la etiqueta sale del lado local pero su versión vieja
        // (aún etiquetada) sigue en el almacén y sí entra en el lado remoto: la sync la tomaba por una nota
        // nueva y la aplicaba encima, deshaciendo la edición y devolviéndole la etiqueta.
        UseTagScope("Trabajo");
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        _deviceA.Repository.SetTags(note.Id, new[] { "Trabajo" });
        ShareKeyAndSynchronizeInitialNote(note.Id);
        Thread.Sleep(20);

        _deviceB.Repository.UpdateText(note.Id, "editada en B");
        _deviceB.Repository.SetTags(note.Id, Array.Empty<string>());
        var result = _deviceB.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        var kept = _deviceB.Repository.GetById(note.Id)!;
        Assert.Equal("editada en B", kept.Text);
        Assert.Empty(kept.Tags);
    }

    [Fact]
    public void TagScope_AnOlderRemoteDeletion_DoesNotDeleteANoteThatLeftTheTagLater()
    {
        UseTagScope("Trabajo");
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        _deviceA.Repository.SetTags(note.Id, new[] { "Trabajo" });
        ShareKeyAndSynchronizeInitialNote(note.Id);

        Assert.True(_deviceA.Repository.Delete(note.Id));
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Thread.Sleep(20);
        _deviceB.Repository.UpdateText(note.Id, "editada en B");
        _deviceB.Repository.SetTags(note.Id, Array.Empty<string>());
        var result = _deviceB.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("editada en B", _deviceB.Repository.GetById(note.Id)?.Text);
    }

    [Fact]
    public void TagScope_ANewerRemoteDeletion_DoesNotDeleteANoteThatIsOutsideTheScope()
    {
        // Quien comparte el código de un perfil por etiqueta no puede borrar notas que este equipo tiene fuera
        // del alcance: el borrado remoto, aunque esté firmado y sea más reciente, no se aplica a lo no etiquetado.
        UseTagScope("Trabajo");
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        _deviceA.Repository.SetTags(note.Id, new[] { "Trabajo" });
        ShareKeyAndSynchronizeInitialNote(note.Id);
        _deviceB.Repository.SetTags(note.Id, Array.Empty<string>());
        Thread.Sleep(20);

        Assert.True(_deviceA.Repository.Delete(note.Id));
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        var result = _deviceB.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.NotNull(_deviceB.Repository.GetById(note.Id));
        Assert.Equal(0, result.TombstonesApplied);
    }

    [Fact]
    public void TagScope_ANewerRemoteVersionWithTheTag_StillReachesANoteThatDoesNotHaveIt()
    {
        // El arreglo de arriba no puede cerrar la puerta a lo nuevo: si otro equipo etiqueta después una nota
        // que aquí no lo está, esa versión más reciente tiene que llegar.
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        UseTagScope("Trabajo");
        Thread.Sleep(20);

        _deviceA.Repository.UpdateText(note.Id, "etiquetada en A");
        _deviceA.Repository.SetTags(note.Id, new[] { "Trabajo" });
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        var result = _deviceB.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        var received = _deviceB.Repository.GetById(note.Id)!;
        Assert.Equal("etiquetada en A", received.Text);
        Assert.Equal(new[] { "Trabajo" }, received.Tags);
    }

    [Fact]
    public void RevokingSharedAccess_KeepsTheDockOrderInTheRekeyedNotes()
    {
        // La rotación vuelve a cifrar cada nota con fecha nueva; si el sobre nuevo no lleva la posición del mazo,
        // un equipo que se une con el código nuevo recibe las notas sin orden.
        var first = _deviceA.Repository.Create("first", "#EBD38B", "primary");
        var second = _deviceA.Repository.Create("second", "#EBD38B", "primary");
        _deviceA.Repository.MoveNote(second.Id, 0, new[] { first.Id, second.Id });
        _deviceA.Sync.GetOrCreateSyncCode();
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);

        Assert.True(_deviceA.Sync.RevokeSharedAccess(out var error), error);
        _deviceB.Sync.ImportSyncCode(_deviceA.Sync.GetOrCreateSyncCode());
        var result = _deviceB.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.NotNull(_deviceB.Repository.GetById(second.Id)!.DockPosition);
        Assert.Equal("second", _deviceB.Repository.GetByState(NoteState.Active).First().Text);
    }

    private void UseTagScope(string tag)
    {
        foreach (var device in new[] { _deviceA, _deviceB })
        {
            device.Settings.SyncScope = SyncScopeKind.Tag;
            device.Settings.SyncTag = tag;
        }
    }

    private static void ForgetSyncHistory(Device device)
    {
        using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = device.DatabasePath }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM SyncBase; UPDATE Note SET SyncAuthorDeviceId = NULL;";
        command.ExecuteNonQuery();
    }

    private void AssertQuietRound()
    {
        for (int round = 0; round < 2; round++)
        {
            foreach (var device in new[] { _deviceA, _deviceB })
            {
                var result = device.Sync.Synchronize();
                Assert.True(result.Succeeded, result.Error);
                Assert.Equal(0, result.Uploaded);
                Assert.Equal(0, result.Downloaded);
                Assert.Equal(0, result.ConflictsResolved);
            }
        }
    }

    private void ShareKeyAndSynchronizeInitialNote(Guid noteId)
    {
        var code = _deviceA.Sync.GetOrCreateSyncCode();
        _deviceB.Sync.ImportSyncCode(code);

        var uploaded = _deviceA.Sync.Synchronize();
        var downloaded = _deviceB.Sync.Synchronize();

        Assert.True(uploaded.Succeeded, uploaded.Error);
        Assert.True(downloaded.Succeeded, downloaded.Error);
        Assert.Equal(1, downloaded.Downloaded);
        Assert.Equal(noteId, _deviceB.Repository.GetAllForSync().Single().Id);
    }

    [Fact]
    public void DockOrderTravelsInsideTheEncryptedEnvelope()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        // El orden viaja solo si tiene momento: arrastrar pone fecha a la nota para que el sobre se
        // vuelva a publicar. Sin eso el segundo dispositivo conservaría el orden antiguo.
        var first = _deviceA.Repository.Create("first", "#EBD38B", "primary");
        var second = _deviceA.Repository.Create("second", "#EBD38B", "primary");
        var ids = _deviceA.Repository.GetByState(NoteState.Active).Select(n => n.Id).ToList();
        var before = _deviceA.Repository.GetById(first.Id)!.UpdatedAt;
        _deviceA.Repository.MoveNote(second.Id, targetIndex: 0, ids);

        Assert.True(_deviceA.Repository.GetById(second.Id)!.UpdatedAt > before);
        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        Assert.Equal("second", _deviceB.Repository.GetByState(NoteState.Active).First().Text);
        Assert.NotNull(_deviceB.Repository.GetById(second.Id)!.DockPosition);
    }

    [Fact]
    public void LinkedNoteWithoutSync_IsNeitherOverwrittenNorPublished()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        _deviceB.Repository.UpdateText(note.Id, "edit from B");
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        // A la vincula a un archivo sin sync y la edita: lo de B no debe pisarla, ni lo de A salir.
        _deviceA.Repository.SaveFileLink(new NoteFileLink(note.Id, @"C:\apuntes\tema.md", false, null, null, null));
        _deviceA.Repository.UpdateText(note.Id, "local de A");
        var result = _deviceA.Sync.Synchronize();

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("local de A", _deviceA.Repository.GetById(note.Id)!.Text);
        Assert.Empty(_deviceA.Sync.GetConflicts());
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);
        Assert.Equal("edit from B", _deviceB.Repository.GetById(note.Id)!.Text);
    }

    [Fact]
    public void LinkedNoteWithoutSync_SurvivesARemoteDeletion()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);

        _deviceA.Repository.SaveFileLink(new NoteFileLink(note.Id, @"C:\apuntes\tema.md", false, null, null, null));
        Assert.True(_deviceB.Repository.Delete(note.Id));
        Assert.True(_deviceB.Sync.Synchronize().Succeeded);

        Assert.True(_deviceA.Sync.Synchronize().Succeeded);
        Assert.NotNull(_deviceA.Repository.GetById(note.Id));
        Assert.NotNull(_deviceA.Repository.GetFileLink(note.Id));
    }

    [Fact]
    public void LinkedNoteWithoutSync_SurvivesAnUnsignedRemoteDeletion()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        ShareKeyAndSynchronizeInitialNote(note.Id);
        _deviceA.Repository.SaveFileLink(new NoteFileLink(note.Id, @"C:\apuntes\tema.md", false, null, null, null));
        new FolderSyncTransport(_sharedFolder).Write(new SyncEnvelope
        {
            NoteId = note.Id,
            Tombstone = true,
            UpdatedAt = DateTimeOffset.UtcNow,
            DeviceId = "old-device",
        });

        Assert.True(_deviceA.Sync.Synchronize().Succeeded);

        Assert.Equal(NoteState.Active, _deviceA.Repository.GetById(note.Id)!.State);
    }

    [Fact]
    public void LinkedNoteWithSync_TravelsLikeANormalNote()
    {
        var note = _deviceA.Repository.Create("original", "#EBD38B", "primary");
        _deviceA.Repository.SaveFileLink(new NoteFileLink(note.Id, @"C:\apuntes\tema.md", true, null, null, null));
        ShareKeyAndSynchronizeInitialNote(note.Id);

        Assert.Null(_deviceB.Repository.GetFileLink(note.Id));
        Assert.Equal("original", _deviceB.Repository.GetById(note.Id)!.Text);
    }

    [Fact]
    public void Signal_SaysExcludedForALinkedNoteWithoutSync()
    {
        var note = _deviceA.Repository.Create("x", "#EBD38B", "primary");
        _deviceA.Repository.SaveFileLink(new NoteFileLink(note.Id, @"C:\a.md", false, null, null, null));

        var state = NoteSyncSignal.For(note, _deviceA.Settings, null, false, _deviceA.Repository.GetUnsyncedLinkedNoteIds());

        Assert.Equal(SyncSignalState.Excluded, state);
    }

    private Device CreateDevice(string deviceId)
    {
        var deviceRoot = Path.Combine(_root, deviceId);
        Directory.CreateDirectory(deviceRoot);
        var settingsPath = Path.Combine(deviceRoot, "settings.json");
        var settingsService = new SettingsService(settingsPath);
        var settings = new AppSettings
        {
            SyncEnabled = true,
            SyncTransport = SyncTransportKind.Folder,
            SyncFolderPath = _sharedFolder,
            SyncDeviceId = deviceId
        };
        settingsService.Save(settings);

        var databasePath = Path.Combine(deviceRoot, "notes.db");
        var repository = new NotesRepository(
            new NotesDatabase(databasePath),
            new ContentCipher(new byte[32]));
        return new Device(databasePath, repository, settings, new SyncService(repository, settings, settingsService));
    }

    public void Dispose()
    {
        foreach (var device in new[] { _deviceA, _deviceB })
        {
            using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = device.DatabasePath }.ToString());
            SqliteConnection.ClearPool(connection);
        }

        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private sealed record Device(string DatabasePath, NotesRepository Repository, AppSettings Settings, SyncService Sync);
}
