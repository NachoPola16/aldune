package app.aldune.syncing

import app.aldune.core.JoinLink
import app.aldune.core.ProfileCodes
import app.aldune.core.SpaceKeyCheck
import app.aldune.core.SyncShareCodeData
import app.aldune.data.SyncProfile
import app.aldune.data.SyncProfileStore
import app.aldune.data.SyncTransportKind
import app.aldune.domain.Clock
import app.aldune.sync.HttpSyncTransport
import app.aldune.sync.Invitations
import app.aldune.sync.InviteException
import app.aldune.sync.InviteFailure
import app.aldune.sync.LookStore
import app.aldune.sync.SyncScope
import app.aldune.sync.SyncTransport
import app.aldune.sync.WebDavSyncTransport
import app.aldune.syncclient.FirstConnectChoice
import app.aldune.syncclient.FirstConnectDecision
import app.aldune.syncclient.JoinRemote
import app.aldune.syncclient.LocalSyncStore
import app.aldune.syncclient.ProfileCredentials
import app.aldune.syncclient.SecretVault
import app.aldune.syncclient.SyncClientSettings
import app.aldune.syncclient.SyncDecision
import app.aldune.syncclient.SyncEvent
import app.aldune.syncclient.SyncFailure
import app.aldune.syncclient.SyncFailureKind
import app.aldune.syncclient.SyncOutcome
import app.aldune.syncclient.LookAction
import app.aldune.syncclient.LookSync
import app.aldune.syncclient.LookValues
import app.aldune.syncclient.SyncSecrets
import app.aldune.syncclient.SyncStatus
import app.aldune.syncclient.SyncTriggerPolicy
import app.aldune.syncclient.VaultState
import app.aldune.syncclient.aggregateStatus
import app.aldune.syncclient.classifyFailure
import app.aldune.syncclient.checkJoinRemote
import app.aldune.syncclient.combineOutcomes
import app.aldune.syncclient.completeFirstConnect
import app.aldune.syncclient.firstConnectDecision
import app.aldune.syncclient.isSpaceOnAnotherServer
import app.aldune.syncclient.RejoinPlan
import app.aldune.syncclient.isSpaceHeldHere
import app.aldune.syncclient.planRejoin
import app.aldune.syncclient.runSync
import java.time.Duration
import java.time.Instant
import java.util.UUID
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

/** Programar y cancelar la sync periódica de segundo plano (WorkManager en la app). */
interface SyncSchedule {
    fun ensure()

    fun cancel()
}

/** Where this device's look lives: read it as the document's values, write the merged ones back to the settings. */
class LookAccess(val read: () -> LookValues, val write: (LookValues) -> Unit)

/** Lo que hace falta para conectar: el código ya leído, el transporte elegido, la URL y la credencial (ya validadas). */
class ConnectRequest(
    val share: SyncShareCodeData,
    val transport: SyncTransportKind,
    val url: String,
    val credentials: ProfileCredentials,
    val spaceInvitationTag: String? = null,
)

sealed interface ConnectResult {
    data object Connected : ConnectResult

    /** Hay notas en este dispositivo: el usuario decide si se suben o se descartan (spec F5 §4.8). Nada se ha guardado todavía. Solo para el primer perfil. */
    /** [tag]: el perfil es de una etiqueta; el aviso cuenta solo las notas con ella. */
    data class NeedsChoice(val noteCount: Int, val tag: String? = null, val canDiscard: Boolean = true) : ConnectResult

    /** Ya hay un perfil con esa clave y ese almacén: no se duplica. [name] es el del existente, para decírselo al usuario. */
    data class AlreadyConnected(val name: String) : ConnectResult

    data class Failed(val failure: SyncFailure) : ConnectResult

    /** This device already syncs that space with another server: a server with no notes cannot prove it is the right one. Nothing was saved. */
    data object SpaceOnOtherServer : ConnectResult
}

/** How joining a space again with a fresh link ended (see [SyncController.rejoin]). */
sealed interface RejoinResult {
    data object Done : RejoinResult
    /** The link is of another space or server (or has no check of the key): nothing was redeemed. */
    data object WrongSpace : RejoinResult
    /** The text is no join link, or the profile is not a space profile: nothing was done. */
    data object Broken : RejoinResult
    data class InviteFailed(val failure: InviteFailure?) : RejoinResult
    data class Failed(val failure: SyncFailure) : RejoinResult
}

/**
 * After a one-use invitation was redeemed (the server counts this device as a member), these outcomes leave nothing connected, so the
 * membership must be given back. [ConnectResult.NeedsChoice] is not one of them: the user still decides, and cancelling is what gives it back.
 */
internal fun ConnectResult.leavesNothingConnected(): Boolean = when (this) {
    ConnectResult.Connected, is ConnectResult.NeedsChoice -> false
    is ConnectResult.AlreadyConnected, is ConnectResult.Failed, ConnectResult.SpaceOnOtherServer -> true
}

/** The invitation link of a space and, apart, the key code: they must travel by different channels. */
class SpaceInvite(val link: String, val keyCode: String)

/**
 * Pega la sync con la app: guarda los perfiles, decide cuándo sincronizar con [SyncTriggerPolicy] y lanza las pasadas ([runSync]) de una en una.
 * Es cola fina: las reglas están en `syncclient` y se prueban en la JVM; aquí solo hay Android, hilos y persistencia.
 *
 * - **Varios perfiles** (spec de varios perfiles): una pasada recorre todos de uno en uno. Cada uno tiene su almacén remoto, sus secretos, sus
 *   bases y su estado; las notas y las lápidas son del dispositivo. El fallo de un perfil no impide que los demás sincronicen.
 * - **Silencioso** (decisión del usuario, spec F5 §1): un fallo solo cambia el estado; la política espera 60 s antes de reintentar solo.
 * - Conectar, desconectar y las pasadas se serializan con [passLock]: desconectar no puede dejar bases de un perfil olvidado escritas por una
 *   pasada que seguía en curso.
 */
class SyncController(
    private val profileStore: SyncProfileStore,
    private val vaultFor: (String) -> SecretVault,
    /** La vista de sync de un perfil: bases y conflictos suyos, notas y lápidas de todos. */
    private val storeFor: (String) -> LocalSyncStore,
    private val clock: Clock,
    private val scope: CoroutineScope,
    private val schedule: SyncSchedule,
    /** Where the look of this device is read and written (the settings). Null = no look sync (tests, or nothing to repaint). */
    private val look: LookAccess? = null,
) {
    /** A pass took a newer look from the store and wrote it to the settings: the interface reloads them. */
    @Volatile
    var onLookApplied: (() -> Unit)? = null

    /** Una pasada cambió notas locales (recibidas, borradas, a la papelera o conflictos): la lista y los borradores tienen que enterarse. Lo pone la interfaz. */
    @Volatile
    var onNotesChanged: (() -> Unit)? = null

    /** Lo mismo para el contenedor (reconciliar los recordatorios): vale también sin interfaz, en una pasada del trabajador de segundo plano. */
    @Volatile
    var afterNotesChanged: (() -> Unit)? = null

    private fun notesChanged() {
        afterNotesChanged?.invoke()
        onNotesChanged?.invoke()
    }

    private val _profiles = MutableStateFlow(profileStore.loadAll())
    val profiles: StateFlow<List<SyncProfile>> = _profiles.asStateFlow()

    private val _statuses = MutableStateFlow(_profiles.value.associate { it.id to profileStore.loadStatus(it.id) })
    val statuses: StateFlow<Map<String, SyncStatus>> = _statuses.asStateFlow()

    /** El estado de toda la sync para la cabecera de la lista (ver `aggregateStatus`); el detalle por perfil está en [statuses]. */
    private val _status = MutableStateFlow(aggregateStatus(_statuses.value.values))
    val status: StateFlow<SyncStatus> = _status.asStateFlow()

    /** Perfiles cuyos secretos no se pueden abrir (el Keystore perdió la clave): hay que volver a pegar su código. */
    private val _unreadable = MutableStateFlow<Set<String>>(emptySet())
    val unreadable: StateFlow<Set<String>> = _unreadable.asStateFlow()

    private val _conflicted = MutableStateFlow<Set<String>>(emptySet())
    val conflicted: StateFlow<Set<String>> = _conflicted.asStateFlow()

    /** Por nota, la base más antigua entre los perfiles que la tienen: si algún perfil va por detrás, la fila sale como pendiente. */
    private val _bases = MutableStateFlow<Map<String, java.time.Instant>>(emptyMap())
    val bases: StateFlow<Map<String, java.time.Instant>> = _bases.asStateFlow()

    private val policy = SyncTriggerPolicy(clock, profileConfigured = _profiles.value.isNotEmpty())
    private val policyLock = Mutex()
    private val passLock = Mutex()
    private var timer: Job? = null

    init {
        scope.launch(Dispatchers.IO) {
            if (_profiles.value.isNotEmpty()) schedule.ensure()
            _unreadable.value = _profiles.value.filter { vaultFor(it.id).load() is VaultState.Unreadable }.map { it.id }.toSet()
            refreshConflicts()
        }
    }

    /** El ajuste «sincronizar en segundo plano» cambió: programa o cancela el trabajo periódico (`SyncWork.ensure` lee el ajuste). */
    fun refreshSchedule() {
        scope.launch(Dispatchers.IO) { if (_profiles.value.isNotEmpty()) schedule.ensure() }
    }

    fun request(event: SyncEvent) {
        scope.launch(Dispatchers.IO) { run(event) }
    }

    /** Como [request], pero espera a que termine la pasada que el evento provoque: el trabajador de segundo plano no puede acabar antes. */
    suspend fun run(event: SyncEvent) {
        when (val decision = policyLock.withLock { policy.onEvent(event) }) {
            SyncDecision.RunNow -> pass()
            is SyncDecision.RunAt -> arm(decision)
            SyncDecision.Nothing -> Unit
        }
    }

    private fun arm(decision: SyncDecision.RunAt) {
        timer?.cancel()
        timer = scope.launch(Dispatchers.IO) {
            delay(Duration.between(clock.now(), decision.at).toMillis().coerceAtLeast(0))
            run(SyncEvent.TimerFired)
        }
    }

    /** Una pasada y lo que la política decida después (una repetición, un temporizador…). La política da la pasada por en curso hasta [SyncEvent.SyncFinished]. */
    private suspend fun pass() {
        val outcome = try {
            passLock.withLock { runPass() }
        } catch (e: kotlinx.coroutines.CancellationException) {
            // A cancelled pass (WorkManager stopped the worker, the network constraint went away) must still end for the policy: otherwise it
            // keeps it "in progress" for the life of the process, swallows every later trigger and the list shows "Syncing…" forever.
            // The follow-up it may ask for runs in the app scope, not in this cancelled coroutine.
            val decision = withContext(NonCancellable) {
                policyLock.withLock { policy.onEvent(SyncEvent.SyncFinished(SyncOutcome.Failure(SyncFailure(SyncFailureKind.UNKNOWN, "Sync pass cancelled")))) }
            }
            when (decision) {
                SyncDecision.RunNow -> scope.launch(Dispatchers.IO) { pass() }
                is SyncDecision.RunAt -> arm(decision)
                SyncDecision.Nothing -> Unit
            }
            throw e
        }
        run(SyncEvent.SyncFinished(outcome))
    }

    /** Recorre todos los perfiles. El resultado que ve la política es el combinado: un fallo de cualquiera cuenta como fallo. */
    private suspend fun runPass(): SyncOutcome {
        val list = _profiles.value
        if (list.isEmpty()) return SyncOutcome.Failure(SyncFailure(SyncFailureKind.UNKNOWN, "No sync profile"))
        var changed = false
        val outcomes = list.map { profile ->
            val outcome = runProfilePass(profile)
            if (outcome is SyncOutcome.Success && outcome.received + outcome.tombstonesApplied + outcome.trashed + outcome.conflicts + outcome.merged > 0) changed = true
            outcome
        }
        refreshConflicts()
        if (changed) notesChanged()
        return combineOutcomes(outcomes)
    }

    /** Una pasada de un perfil. Un fallo suyo queda en su estado y no impide que los demás sincronicen. */
    private suspend fun runProfilePass(profile: SyncProfile): SyncOutcome {
        val secrets = (vaultFor(profile.id).load() as? VaultState.Ready)?.secrets
        if (secrets == null) {
            _unreadable.update { it + profile.id }
            return SyncOutcome.Failure(SyncFailure(SyncFailureKind.UNKNOWN, "The stored sync secrets can't be read"))
        }
        _unreadable.update { it - profile.id }
        val before = _statuses.value[profile.id] ?: SyncStatus()
        setStatus(profile.id, before.copy(running = true, lastAttemptAt = clock.now()))
        val outcome = withContext(Dispatchers.IO) {
            try {
                val transport = transportFor(profile.transport, profile.url, secrets.credentials)
                val result = runSync(storeFor(profile.id), transport, secrets.key, SyncClientSettings(profile.scope), profile.deviceId, clock)
                // The look rides along only after the notes synced fine, and never fails them.
                if (result is SyncOutcome.Success) reconcileLook(profile, transport, secrets.key)
                result
            } catch (e: kotlinx.coroutines.CancellationException) {
                // A cancelled pass (WorkManager, scope) is not a network failure: no "sync failed" sound and no retry. But the profile must stop
                // showing "Syncing…": nothing else would clear `running`.
                setStatus(profile.id, (_statuses.value[profile.id] ?: before).copy(running = false))
                throw e
            } catch (e: Exception) {
                // Un fallo de programa (dato local que no cuadra) no debe tumbar la app: queda en el estado, con su detalle, para el diagnóstico.
                SyncOutcome.Failure(classifyFailure(e))
            } finally {
                secrets.key.fill(0)
            }
        }
        val current = _statuses.value[profile.id] ?: SyncStatus()
        when (outcome) {
            is SyncOutcome.Success -> setStatus(profile.id, current.copy(running = false, lastSuccessAt = clock.now(), lastFailure = null))
            is SyncOutcome.Failure -> setStatus(profile.id, current.copy(running = false, lastFailure = outcome.failure))
        }
        return outcome
    }

    /**
     * The look document of the profile in this pass (docs/specs/2026-11-01-sync-look-design.md): push a change made here, pull a newer one made
     * elsewhere (`LookSync.decide`). Best effort: a server older than the route (404) or a failure waits for the next pass.
     */
    private fun reconcileLook(profile: SyncProfile, transport: SyncTransport, key: ByteArray) {
        val access = look ?: return
        if (!profile.syncLook || transport !is LookStore) return
        try {
            val local = access.read()
            val localHash = LookSync.hash(local)
            val blob = transport.readLook()
            val remote = blob?.let { LookSync.open(key, it) }
            // A document that exists but does not open (another key, damage) is not ours to replace: leave it and wait.
            if (blob != null && remote == null) return
            val lastStamp = profile.lookStampMs.takeIf { it > 0 }?.let(Instant::ofEpochMilli)
            when (LookSync.decide(localHash, profile.lookHash, lastStamp, remote?.stamp)) {
                LookAction.PUSH -> {
                    val now = clock.now()
                    transport.writeLook(LookSync.seal(key, now, profile.deviceId, LookSync.capture(local)))
                    rememberLook(profile.id, localHash, now)
                }
                LookAction.PULL -> if (remote != null) {
                    val merged = LookSync.apply(local, remote.look)
                    if (merged != local) {
                        access.write(merged)
                        onLookApplied?.invoke()
                    }
                    rememberLook(profile.id, LookSync.hash(access.read()), remote.stamp)
                }
                LookAction.NONE -> Unit
            }
        } catch (e: Exception) {
            // The notes already synced: the look waits for the next pass.
        }
    }

    private fun rememberLook(profileId: String, hash: String, stamp: Instant) {
        val current = _profiles.value.firstOrNull { it.id == profileId } ?: return
        val updated = current.copy(lookHash = hash, lookStampMs = stamp.toEpochMilli())
        profileStore.save(updated)
        _profiles.update { list -> list.map { if (it.id == profileId) updated else it } }
    }

    /** Turns the look sync of a profile on or off. Turning it on forgets what was remembered, so the first pass takes the look from the store if there is one, or sends this one. */
    fun setSyncLook(profileId: String, enabled: Boolean) {
        val current = _profiles.value.firstOrNull { it.id == profileId } ?: return
        val updated = current.copy(syncLook = enabled, lookHash = null, lookStampMs = 0L)
        profileStore.save(updated)
        _profiles.update { list -> list.map { if (it.id == profileId) updated else it } }
        if (enabled) request(SyncEvent.ManualSync)
    }

    private fun setStatus(profileId: String, status: SyncStatus) {
        _statuses.update { it + (profileId to status) }
        _status.value = aggregateStatus(_statuses.value.values)
        if (!status.running) profileStore.saveStatus(profileId, status)
    }

    /** Vuelve a leer qué notas tienen conflicto y las bases. La interfaz lo llama tras resolver uno (la sync lo hace sola al terminar una pasada). */
    fun refreshConflicts() {
        val stores = _profiles.value.map { storeFor(it.id) }
        _conflicted.value = stores.flatMap { it.conflictedNoteIds() }.toSet()
        val merged = HashMap<String, java.time.Instant>()
        for (store in stores) for ((id, base) in store.bases()) {
            val at = base.updatedAt.toInstant()
            merged.merge(id, at) { old, new -> if (new < old) new else old }
        }
        _bases.value = merged
    }

    // ───────────── Conectar y desconectar ─────────────

    /** Comprueba que el servidor contesta y que las credenciales valen. No escribe nada (solo lee el listado). */
    suspend fun testConnection(transport: SyncTransportKind, url: String, credentials: ProfileCredentials): SyncFailure? = withContext(Dispatchers.IO) {
        try {
            transportFor(transport, url, credentials).readAll()
            null
        } catch (e: Exception) {
            classifyFailure(e)
        }
    }

    /**
     * Conecta un perfil nuevo con [req]. El primer perfil, si ya hay notas en el dispositivo y no se ha dicho qué hacer con ellas ([choice]
     * nulo), devuelve [ConnectResult.NeedsChoice] sin tocar nada. Un perfil **adicional** nunca pregunta ni descarta (ver
     * `firstConnectDecision`). El orden importa: primero se guardan secretos y perfil y solo después se descartan notas, porque descartar no
     * se puede deshacer y un fallo al guardar no debe costar las notas.
     */
    /** True when this device already holds the space [tag] on a server other than [url]: checked before an invitation is redeemed. */
    fun holdsSpaceOnAnotherServer(tag: String, url: String): Boolean {
        val spaces = _profiles.value.filter { it.transport == SyncTransportKind.SERVER }
            .mapNotNull { p -> (p.scope as? SyncScope.Tag)?.tag?.let { it to p.url } }
        return isSpaceOnAnotherServer(tag, url, spaces)
    }

    /** The name of the profile that already syncs the space [tag] with this same server, or null: checked before an invitation is redeemed. */
    fun profileHoldingSpace(tag: String, url: String): String? {
        val held = _profiles.value.filter { it.transport == SyncTransportKind.SERVER }
            .mapNotNull { p -> (p.scope as? SyncScope.Tag)?.tag?.let { Triple(it, p.url, p) } }
        val spaces = held.map { it.first to it.second }
        if (!isSpaceHeldHere(tag, url, spaces)) return null
        val p = held.first { it.first.equals(tag, ignoreCase = true) && Invitations.spaceOrigin(it.second) == Invitations.spaceOrigin(url) }.third
        return p.profileName?.takeIf { it.isNotBlank() } ?: p.url
    }

    /**
     * [onSaved] runs once the profile is saved and just BEFORE it is published: publishing can remove the connect form from the screen
     * at once (first profile), and its clean-up must already know the membership is kept, or it would give it back.
     */
    suspend fun connect(req: ConnectRequest, choice: FirstConnectChoice? = null, onSaved: () -> Unit = {}): ConnectResult = withContext(Dispatchers.IO) {
        passLock.withLock {
            req.spaceInvitationTag?.let { tag ->
                val spaces = _profiles.value.filter { it.transport == SyncTransportKind.SERVER }
                    .mapNotNull { p -> (p.scope as? SyncScope.Tag)?.tag?.let { it to p.url } }
                if (isSpaceOnAnotherServer(tag, req.url, spaces)) return@withLock ConnectResult.SpaceOnOtherServer
            }
            val remoteCheck = try {
                if (req.spaceInvitationTag != null) {
                    val token = (req.credentials as ProfileCredentials.Token).token
                    val space = Invitations.currentSpace(req.url, token)
                    if (Invitations.managedSpaceTag(space) != req.spaceInvitationTag)
                        return@withLock ConnectResult.Failed(SyncFailure(SyncFailureKind.KEY_CHANGED))
                }
                val remote = transportFor(req.transport, req.url, req.credentials).readAll()
                req.spaceInvitationTag?.let { checkJoinRemote(remote, req.share.key, it) }
            } catch (e: Exception) {
                return@withLock ConnectResult.Failed(classifyFailure(e))
            }
            if (remoteCheck == JoinRemote.MISMATCH) return@withLock ConnectResult.Failed(SyncFailure(SyncFailureKind.KEY_CHANGED))
            val canDiscard = remoteCheck != JoinRemote.EMPTY
            val existing = _profiles.value
            // Misma clave y mismo almacén ya conectados: duplicarlo solo doblaría el trabajo y las pasadas.
            existing.firstOrNull { it.transport == req.transport && it.url == req.url && sameKey(it.id, req.share.key) }
                ?.let { return@withLock ConnectResult.AlreadyConnected(it.profileName?.takeIf { n -> n.isNotBlank() } ?: it.url) }

            val id = UUID.randomUUID().toString()
            val store = storeFor(id)
            val scope = SyncClientSettings.scopeOf(req.share.scope, req.share.noteIds, req.share.tag)
            val decision = firstConnectDecision(store.snapshot(), isFirstProfile = existing.isEmpty(), scope = scope)
            if (decision is FirstConnectDecision.AskUser && (choice == null || choice == FirstConnectChoice.DISCARD && !canDiscard)) {
                return@withLock ConnectResult.NeedsChoice(decision.noteCount, (scope as? SyncScope.Tag)?.tag?.takeIf { it.isNotBlank() }, canDiscard)
            }

            val profile = SyncProfile(id, req.transport, req.url, scope, req.share.profileName, profileStore.deviceId())
            try {
                vaultFor(id).save(SyncSecrets(req.share.key, req.credentials))
                profileStore.save(profile)
                completeFirstConnect(store, decision, choice)
            } catch (e: Exception) {
                // No dejar un fichero de secretos ni un perfil a medias que nadie vería en la lista.
                vaultFor(id).clear()
                profileStore.remove(id)
                throw e
            }
            _unreadable.update { it - id }
            onSaved()
            _profiles.value = existing + profile
            setStatus(id, SyncStatus())
            policyLock.withLock { policy.setProfileConfigured(true) }
            refreshConflicts()
            schedule.ensure()
            notesChanged()
            ConnectResult.Connected
        }.also { if (it == ConnectResult.Connected) request(SyncEvent.ManualSync) }
    }

    /**
     * Cambia la dirección y la credencial de un perfil ya conectado (p. ej. el servidor se mudó de dominio) **sin desconectar**: la clave, el
     * alcance, las bases y los conflictos del perfil se quedan como están. [credentials] nulo conserva la actual (solo cambia la dirección).
     * Se comprueba antes que el servidor nuevo contesta y que la credencial vale; si falla no se guarda nada. Devuelve el fallo, o nulo si se
     * guardó. El transporte no cambia (uno de servidor sigue siendo de servidor).
     */
    suspend fun updateServer(profileId: String, url: String, credentials: ProfileCredentials?): SyncFailure? = withContext(Dispatchers.IO) {
        val unknown = SyncFailure(SyncFailureKind.UNKNOWN, null, null)
        val profile = _profiles.value.firstOrNull { it.id == profileId } ?: return@withContext unknown
        passLock.withLock {
            val secrets = (vaultFor(profileId).load() as? VaultState.Ready)?.secrets ?: return@withLock unknown
            try {
                val chosen = credentials ?: secrets.credentials
                if ((profile.transport == SyncTransportKind.SERVER) != (chosen is ProfileCredentials.Token)) return@withLock unknown
                testConnection(profile.transport, url, chosen)?.let { return@withLock it }
                vaultFor(profileId).save(SyncSecrets(secrets.key, chosen))
                val updated = profile.copy(url = url)
                profileStore.save(updated)
                _profiles.update { list -> list.map { if (it.id == profileId) updated else it } }
                null
            } finally {
                secrets.key.fill(0)
            }
        }.also { if (it == null) request(SyncEvent.ManualSync) }
    }

    suspend fun inviteToSpace(profileId: String, admin: String, label: String): SpaceInvite = withContext(Dispatchers.IO) {
        val profile = _profiles.value.firstOrNull { it.id == profileId && it.transport == SyncTransportKind.SERVER }
        val tag = (profile?.scope as? SyncScope.Tag)?.tag?.takeIf(Invitations::isManagedSpaceTag)
        val origin = profile?.let { Invitations.spaceOrigin(it.url) }
        val secrets = profile?.takeIf { tag != null }?.let { (vaultFor(it.id).load() as? VaultState.Ready)?.secrets }
        if (profile == null || tag == null || origin == null || secrets == null) throw InviteException(InviteFailure.NOT_SUPPORTED)
        try {
            val credentials = secrets.credentials as ProfileCredentials.Token
            val space = Invitations.currentSpace(origin, credentials.token)
            if (Invitations.managedSpaceTag(space) != tag ||
                checkJoinRemote(HttpSyncTransport(origin, credentials.token).readAll(), secrets.key, tag) == JoinRemote.MISMATCH)
                throw InviteException(InviteFailure.NOT_SUPPORTED)
            val invitation = Invitations.createForSpace(origin, admin, space, label)
            val code = ProfileCodes.encode(
                secrets.key, ProfileCodes.SCOPE_TAG, emptyList(), profile.profileName,
                ProfileCodes.TRANSPORT_SERVER, origin, tag,
            )
            // The link carries only a check of the key (so the joiner can refuse a wrong key before redeeming); the key goes in its own code.
            SpaceInvite(JoinLink.build(null, invitation, origin, SpaceKeyCheck.compute(secrets.key, tag)), code)
        } finally {
            secrets.key.fill(0)
        }
    }

    private fun sameKey(profileId: String, key: ByteArray): Boolean {
        val secrets = (vaultFor(profileId).load() as? VaultState.Ready)?.secrets ?: return false
        return try {
            secrets.key.contentEquals(key)
        } finally {
            secrets.key.fill(0)
        }
    }

    /**
     * Desconecta un perfil sin tocar los demás: olvida su clave, su credencial, sus bases y sus conflictos. Las notas y las lápidas se quedan.
     * Al desconectar el último, la sync vuelve a estar apagada del todo.
     */
    suspend fun disconnect(profileId: String) = withContext(Dispatchers.IO + NonCancellable) {
        // NonCancellable: se lanza desde el panel del perfil, que sale de la composición (y cancela su scope) en cuanto el perfil desaparece de
        // la lista; sin esto, un cancelado a medias podría dejar la política y el trabajo periódico activos sin ningún perfil.
        passLock.withLock {
            leaveServerSpace(profileId)
            vaultFor(profileId).clear()
            profileStore.remove(profileId)
            storeFor(profileId).forgetSyncState()
            _profiles.update { list -> list.filter { it.id != profileId } }
            _statuses.update { it - profileId }
            _status.value = aggregateStatus(_statuses.value.values)
            _unreadable.update { it - profileId }
            if (_profiles.value.isEmpty()) {
                timer?.cancel()
                policyLock.withLock { policy.setProfileConfigured(false) }
                schedule.cancel()
            }
            refreshConflicts()
        }
    }

    /**
     * Best effort, before the credential is forgotten: gives the membership back so the owner does not keep a member nobody can use. Only a
     * member's own token leaves (any other, such as the owner's, gets a 404 and nothing happens); offline or revoked is fine, the disconnect goes on.
     */
    private suspend fun leaveServerSpace(profileId: String) {
        val profile = _profiles.value.firstOrNull { it.id == profileId && it.transport == SyncTransportKind.SERVER } ?: return
        val vault = (vaultFor(profileId).load() as? VaultState.Ready)?.secrets ?: return
        try {
            val token = (vault.credentials as? ProfileCredentials.Token)?.token ?: return
            kotlinx.coroutines.withTimeoutOrNull(5_000) { runCatching { Invitations.leaveSpace(profile.url, token) } }
        } finally {
            vault.key.fill(0)
        }
    }

    /**
     * Joins a space again after the membership was lost (the owner revoked it, or it was given back): the key is still here, so only a fresh
     * link is needed. The link must be of this very space (its check of the key) and server, decided before the one-use invitation is
     * redeemed; if what follows fails, the new membership is given back. Notes, tags and sync state of the profile are untouched.
     */
    suspend fun rejoin(profileId: String, linkText: String): RejoinResult = withContext(Dispatchers.IO) {
        val profile = _profiles.value.firstOrNull { it.id == profileId && it.transport == SyncTransportKind.SERVER } ?: return@withContext RejoinResult.Broken
        val tag = (profile.scope as? SyncScope.Tag)?.tag?.takeIf(Invitations::isManagedSpaceTag) ?: return@withContext RejoinResult.Broken
        val plan = (vaultFor(profileId).load() as? VaultState.Ready)?.secrets?.let { vault ->
            try { planRejoin(linkText, vault.key, tag, profile.url) } finally { vault.key.fill(0) }
        } ?: return@withContext RejoinResult.Broken
        val invitation = when (plan) {
            is RejoinPlan.Redeem -> plan.invitation
            RejoinPlan.WrongSpace -> return@withContext RejoinResult.WrongSpace
            RejoinPlan.Broken -> return@withContext RejoinResult.Broken
        }
        val token = try {
            Invitations.redeem(invitation)
        } catch (e: InviteException) {
            return@withContext RejoinResult.InviteFailed(e.failure)
        }
        suspend fun giveBack() { withContext(NonCancellable) { runCatching { Invitations.leaveSpace(profile.url, token) } } }
        val space = runCatching { Invitations.currentSpace(profile.url, token) }.getOrNull()
        if (space == null || Invitations.managedSpaceTag(space) != tag) { giveBack(); return@withContext RejoinResult.WrongSpace }
        val failure = updateServer(profileId, profile.url, ProfileCredentials.Token(token))
        if (failure != null) { giveBack(); return@withContext RejoinResult.Failed(failure) }
        RejoinResult.Done
    }

    private fun transportFor(kind: SyncTransportKind, url: String, credentials: ProfileCredentials): SyncTransport = when (kind) {
        SyncTransportKind.SERVER -> HttpSyncTransport(url, (credentials as ProfileCredentials.Token).token)
        SyncTransportKind.WEBDAV -> (credentials as ProfileCredentials.Basic).let { WebDavSyncTransport(url, it.username, it.password) }
    }
}
