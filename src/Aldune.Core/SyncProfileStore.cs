namespace Aldune.Core;

/// <summary>
/// Compatibilidad y operaciones básicas de perfiles. El resto de la aplicación sigue trabajando
/// con los campos de sincronización históricos de <see cref="AppSettings"/>: antes de guardar se
/// copian al perfil activo y al cambiar de perfil se hace la operación inversa.
/// </summary>
public static class SyncProfileStore
{
    public static void Ensure(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        settings.SyncProfiles ??= new List<SyncProfileSettings>();
        settings.SyncProfiles.RemoveAll(profile => profile is null || string.IsNullOrWhiteSpace(profile.Id));

        if (settings.SyncProfiles.Count == 0)
        {
            settings.SyncProfiles.Add(CreateFromLegacy(settings, "Mis dispositivos"));
        }

        AssignBaseKeys(settings);
        UnifyDeviceIds(settings);

        var active = settings.SyncProfiles.FirstOrDefault(profile => profile.Id == settings.ActiveSyncProfileId)
                     ?? settings.SyncProfiles[0];
        settings.ActiveSyncProfileId = active.Id;
        LoadActiveToLegacy(settings);
    }

    public static SyncProfileSettings Create(AppSettings settings, string name)
    {
        Ensure(settings);

        var profile = new SyncProfileSettings
        {
            Name = string.IsNullOrWhiteSpace(name) ? $"Vínculo {settings.SyncProfiles.Count + 1}" : name.Trim(),
            SyncIntervalMinutes = 15,
        };
        profile.BaseKey = profile.Id;
        settings.SyncProfiles.Add(profile);
        settings.ActiveSyncProfileId = profile.Id;
        LoadActiveToLegacy(settings);
        return profile;
    }

    /// <summary>
    /// Todo perfil salvo el primero necesita su propia clave de bases. Los settings.json anteriores a la sync de
    /// varios perfiles no la traen: sus perfiles adicionales la reciben aquí, y el primero sigue con la vacía.
    /// </summary>
    private static void AssignBaseKeys(AppSettings settings)
    {
        for (int i = 1; i < settings.SyncProfiles.Count; i++)
        {
            var profile = settings.SyncProfiles[i];
            if (profile.BaseKey.Length == 0) profile.BaseKey = profile.Id;
        }
    }

    /// <summary>
    /// One device signs with one id in every profile (Android has always done so). Profiles used to get an id each, so a note
    /// edited here and relayed by another device through the other profile carried two authors, and the check that two versions of
    /// the same device are never concurrent could not recognise them. The first id found (profile order) wins; empty ones are filled.
    /// Returns whether anything changed, so the caller knows to save.
    /// </summary>
    public static bool UnifyDeviceIds(AppSettings settings)
    {
        var profiles = settings.SyncProfiles;
        if (profiles is null || profiles.Count == 0) return false;

        var shared = profiles.Select(profile => profile.SyncDeviceId).FirstOrDefault(id => !string.IsNullOrWhiteSpace(id));
        if (shared is null) return false;

        bool changed = false;
        foreach (var profile in profiles)
        {
            if (profile.SyncDeviceId == shared) continue;
            profile.SyncDeviceId = shared;
            changed = true;
        }
        if (settings.SyncDeviceId != shared)
        {
            settings.SyncDeviceId = shared;
            changed = true;
        }
        return changed;
    }

    /// <summary>Clave con la que el perfil activo guarda sus bases y conflictos: la suya, o su id si no es el primero y no tiene.</summary>
    public static string BaseKeyOfActive(AppSettings settings)
    {
        var profiles = settings.SyncProfiles;
        int index = profiles.FindIndex(profile => profile.Id == settings.ActiveSyncProfileId);
        if (index < 0) return "";
        return profiles[index].BaseKey.Length > 0 || index == 0 ? profiles[index].BaseKey : profiles[index].Id;
    }

    /// <summary>
    /// Las claves de base de los perfiles que cuentan para la señal de sync de una nota: los activados cuyo alcance la incluye. Un perfil
    /// apagado, o cuya etiqueta ya no abarca la nota, no refresca su base y no debe tirar la señal a «pendiente». El elegido en Ajustes se
    /// lee de los campos sueltos (lo que se está editando) y los demás de la lista.
    /// </summary>
    public static IReadOnlyCollection<string> BaseKeysCovering(AppSettings settings, Note note, IReadOnlySet<Guid>? localOnly)
    {
        var profiles = settings.SyncProfiles;
        // Ajustes antiguos sin lista de perfiles: un solo almacén, con la clave vacía.
        if (profiles is null || profiles.Count == 0) return settings.SyncEnabled ? [""] : [];

        var keys = new List<string>();
        for (int index = 0; index < profiles.Count; index++)
        {
            var profile = profiles[index];
            // Se llama en cada refresco de la señal de cada nota abierta: el alcance se lee directo del perfil, sin crear unos ajustes por cada uno.
            bool covers = profile.Id == settings.ActiveSyncProfileId
                ? settings.SyncEnabled && SyncScopeFilter.Includes(note, settings, localOnly)
                : profile.SyncEnabled && SyncScopeFilter.Includes(note, profile, localOnly);
            if (covers) keys.Add(profile.BaseKey.Length > 0 || index == 0 ? profile.BaseKey : profile.Id);
        }
        return keys;
    }

    /// <summary>Whether a manual sync has anything to run: the profile being edited (the loose fields) or any other enabled one.</summary>
    public static bool AnyEnabled(AppSettings settings) =>
        settings.SyncEnabled || (settings.SyncProfiles ?? []).Any(p => p.SyncEnabled && p.Id != settings.ActiveSyncProfileId);

    public static bool DeleteActive(AppSettings settings)
    {
        Ensure(settings);
        if (settings.SyncProfiles.Count <= 1) return false;

        var index = settings.SyncProfiles.FindIndex(profile => profile.Id == settings.ActiveSyncProfileId);
        if (index < 0) index = 0;
        settings.SyncProfiles.RemoveAt(index);
        settings.ActiveSyncProfileId = settings.SyncProfiles[Math.Min(index, settings.SyncProfiles.Count - 1)].Id;
        LoadActiveToLegacy(settings);
        return true;
    }

    public static SyncProfileSettings GetActive(AppSettings settings)
    {
        Ensure(settings);
        return settings.SyncProfiles.First(profile => profile.Id == settings.ActiveSyncProfileId);
    }

    public static void LoadActiveToLegacy(AppSettings settings)
    {
        var profile = settings.SyncProfiles?.FirstOrDefault(item => item.Id == settings.ActiveSyncProfileId);
        if (profile is null) return;

        settings.SyncEnabled = profile.SyncEnabled;
        settings.SyncTransport = profile.SyncTransport;
        settings.SyncFolderPath = profile.SyncFolderPath;
        settings.SyncServerUrl = profile.SyncServerUrl;
        settings.WrappedSyncServerToken = Clone(profile.WrappedSyncServerToken);
        settings.SyncWebDavUsername = profile.SyncWebDavUsername;
        settings.WrappedSyncWebDavPassword = Clone(profile.WrappedSyncWebDavPassword);
        settings.SyncAutomatically = profile.SyncAutomatically;
        settings.SyncIntervalMinutes = profile.SyncIntervalMinutes;
        settings.LastSyncAt = profile.LastSyncAt;
        settings.SyncDeviceId = profile.SyncDeviceId;
        settings.WrappedSyncKey = Clone(profile.WrappedSyncKey);
        settings.WrappedPendingSyncKey = Clone(profile.WrappedPendingSyncKey);
        settings.SyncKeyRotationPending = profile.SyncKeyRotationPending;
        settings.SyncScope = profile.SyncScope;
        settings.SyncNoteIds = profile.SyncNoteIds?.ToList() ?? new List<Guid>();
        settings.SyncTag = profile.SyncTag;
    }

    public static void SaveActiveFromLegacy(AppSettings settings)
    {
        EnsureWithoutProjection(settings);
        var profile = settings.SyncProfiles?.FirstOrDefault(item => item.Id == settings.ActiveSyncProfileId);
        if (profile is null) return;

        profile.SyncEnabled = settings.SyncEnabled;
        profile.SyncTransport = settings.SyncTransport;
        profile.SyncFolderPath = settings.SyncFolderPath;
        profile.SyncServerUrl = settings.SyncServerUrl;
        profile.WrappedSyncServerToken = Clone(settings.WrappedSyncServerToken);
        profile.SyncWebDavUsername = settings.SyncWebDavUsername;
        profile.WrappedSyncWebDavPassword = Clone(settings.WrappedSyncWebDavPassword);
        profile.SyncAutomatically = settings.SyncAutomatically;
        profile.SyncIntervalMinutes = settings.SyncIntervalMinutes;
        profile.LastSyncAt = settings.LastSyncAt;
        profile.SyncDeviceId = settings.SyncDeviceId;
        profile.WrappedSyncKey = Clone(settings.WrappedSyncKey);
        profile.WrappedPendingSyncKey = Clone(settings.WrappedPendingSyncKey);
        profile.SyncKeyRotationPending = settings.SyncKeyRotationPending;
        profile.SyncScope = settings.SyncScope;
        profile.SyncNoteIds = settings.SyncNoteIds?.ToList() ?? new List<Guid>();
        profile.SyncTag = settings.SyncTag;
    }

    private static void EnsureWithoutProjection(AppSettings settings)
    {
        settings.SyncProfiles ??= new List<SyncProfileSettings>();
        if (settings.SyncProfiles.Count == 0)
        {
            settings.SyncProfiles.Add(CreateFromLegacy(settings, "Mis dispositivos"));
            settings.ActiveSyncProfileId = settings.SyncProfiles[0].Id;
        }
    }

    private static SyncProfileSettings CreateFromLegacy(AppSettings settings, string name) => new()
    {
        Name = name,
        SyncEnabled = settings.SyncEnabled,
        SyncTransport = settings.SyncTransport,
        SyncFolderPath = settings.SyncFolderPath,
        SyncServerUrl = settings.SyncServerUrl,
        WrappedSyncServerToken = Clone(settings.WrappedSyncServerToken),
        SyncWebDavUsername = settings.SyncWebDavUsername,
        WrappedSyncWebDavPassword = Clone(settings.WrappedSyncWebDavPassword),
        SyncAutomatically = settings.SyncAutomatically,
        SyncIntervalMinutes = settings.SyncIntervalMinutes,
        LastSyncAt = settings.LastSyncAt,
        SyncDeviceId = settings.SyncDeviceId,
        WrappedSyncKey = Clone(settings.WrappedSyncKey),
        WrappedPendingSyncKey = Clone(settings.WrappedPendingSyncKey),
        SyncKeyRotationPending = settings.SyncKeyRotationPending,
        SyncScope = settings.SyncScope,
        SyncNoteIds = settings.SyncNoteIds?.ToList() ?? new List<Guid>(),
        SyncTag = settings.SyncTag,
    };

    private static byte[]? Clone(byte[]? value) => value is null ? null : (byte[])value.Clone();
}
