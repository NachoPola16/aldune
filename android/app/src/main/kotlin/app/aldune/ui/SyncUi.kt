package app.aldune.ui

import android.text.format.DateUtils
import android.view.WindowManager
import androidx.activity.compose.LocalActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.platform.LocalClipboard
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import androidx.lifecycle.viewmodel.compose.viewModel
import kotlinx.coroutines.Job
import androidx.lifecycle.compose.LifecycleEventEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.aldune.data.BackgroundRunStore
import app.aldune.syncclient.BackgroundMessage
import app.aldune.syncclient.formatBackground
import app.aldune.R
import app.aldune.capture.CaptureRequest
import app.aldune.core.JoinLink
import app.aldune.core.ProfileCodes
import app.aldune.syncclient.JoinPlan
import app.aldune.syncclient.JoinPieces
import app.aldune.syncclient.planJoin
import app.aldune.syncing.leavesNothingConnected
import kotlinx.coroutines.NonCancellable
import app.aldune.data.SyncProfile
import app.aldune.data.SyncTransportKind
import app.aldune.sync.Invitations
import app.aldune.sync.InviteException
import app.aldune.sync.InviteFailure
import app.aldune.sync.SyncScope
import app.aldune.syncclient.isCleartextOutsideLan
import app.aldune.syncclient.CredentialsCheck
import app.aldune.syncclient.CredentialsError
import app.aldune.syncclient.FirstConnectChoice
import app.aldune.syncclient.ProfileCredentials
import app.aldune.syncclient.ProfileParse
import app.aldune.syncclient.ProfileParseError
import app.aldune.syncclient.RelativeTime
import app.aldune.syncclient.StatusLine
import app.aldune.syncclient.StatusMessage
import app.aldune.syncclient.SyncFailureKind
import app.aldune.syncclient.SyncStatus
import app.aldune.syncclient.formatStatus
import app.aldune.syncclient.parseProfileInput
import app.aldune.syncclient.validateCredentials
import app.aldune.syncing.ConnectRequest
import app.aldune.syncing.ConnectResult
import app.aldune.syncing.RejoinResult
import app.aldune.syncing.SyncController
import java.time.Instant
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.withContext
import kotlinx.coroutines.launch

/** Side margin of the Sync panels. Their pressable rows are widened by it (`widenBy`) so the pressed highlight reaches the screen edges. */
private val SYNC_PANEL_INSET = 16.dp

/** La hora de ahora, refrescada cada 30 s: «hace 3 min» tiene que ir cambiando sin que ocurra nada más en pantalla. */
@Composable
fun rememberNow(): Instant {
    var now by remember { mutableStateOf(Instant.now()) }
    LaunchedEffect(Unit) {
        while (true) {
            delay(30_000)
            now = Instant.now()
        }
    }
    return now
}

@Composable
fun relativeText(relative: RelativeTime): String {
    val context = LocalContext.current
    return when (relative) {
        RelativeTime.JustNow -> stringResource(R.string.rel_just_now)
        is RelativeTime.Minutes -> stringResource(R.string.rel_minutes, relative.count)
        is RelativeTime.Hours -> stringResource(R.string.rel_hours, relative.count)
        is RelativeTime.Days -> stringResource(R.string.rel_days, relative.count)
        is RelativeTime.Date -> DateUtils.formatDateTime(context, relative.at.toEpochMilli(), DateUtils.FORMAT_SHOW_DATE or DateUtils.FORMAT_ABBREV_MONTH)
    }
}

/** La línea de estado en el idioma de la interfaz. Los casos y los tiempos los decide `formatStatus` (JVM); aquí solo se traducen. */
@Composable
fun statusText(line: StatusLine): String {
    val since = line.relative?.let { relativeText(it) }
    return when (line.message) {
        StatusMessage.NOT_CONFIGURED -> ""
        StatusMessage.NEVER_SYNCED -> stringResource(R.string.sync_status_never)
        StatusMessage.SYNCING -> stringResource(R.string.sync_status_syncing)
        StatusMessage.LAST_SYNC -> stringResource(R.string.sync_status_last, since.orEmpty())
        StatusMessage.OFFLINE ->
            if (since != null) stringResource(R.string.sync_status_offline_since, since) else stringResource(R.string.sync_status_offline)
        StatusMessage.UNAUTHORIZED -> stringResource(R.string.sync_status_unauthorized)
        StatusMessage.KEY_CHANGED -> stringResource(R.string.sync_status_key_changed)
        StatusMessage.SERVER_ERROR -> stringResource(R.string.sync_status_server_error)
        StatusMessage.TOO_LARGE -> stringResource(R.string.sync_status_too_large)
        StatusMessage.UNSUPPORTED_FORMAT -> stringResource(R.string.sync_status_unsupported)
        StatusMessage.UNKNOWN_ERROR -> stringResource(R.string.sync_status_unknown)
    }
}

/** El texto de un fallo al conectar (misma tabla que el estado). */
@Composable
private fun failureText(kind: SyncFailureKind): String = stringResource(
    when (kind) {
        SyncFailureKind.OFFLINE -> R.string.sync_status_offline
        SyncFailureKind.UNAUTHORIZED -> R.string.sync_status_unauthorized
        SyncFailureKind.KEY_CHANGED -> R.string.sync_status_key_changed
        SyncFailureKind.SERVER_ERROR -> R.string.sync_status_server_error
        SyncFailureKind.TOO_LARGE -> R.string.sync_status_too_large
        SyncFailureKind.UNSUPPORTED_FORMAT -> R.string.sync_status_unsupported
        SyncFailureKind.UNKNOWN -> R.string.sync_status_unknown
    },
)

/** Ajustes → Sincronización: la lista de perfiles conectados, «Añadir otro perfil» y el interruptor del segundo plano. */
@Composable
fun SyncSection(viewModel: NotesViewModel) {
    val controller by viewModel.sync.collectAsStateWithLifecycle()
    val c = controller ?: return
    val profiles by c.profiles.collectAsStateWithLifecycle()
    val status by c.status.collectAsStateWithLifecycle()
    Section(R.string.sync_title)
    // What the server can and cannot see, said up front: it is the first thing people wonder before connecting a device.
    Text(
        stringResource(R.string.sync_security_note), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
        modifier = Modifier.padding(horizontal = 16.dp, vertical = 4.dp),
    )
    // Held by the ViewModel (memory only), so rotating does not lose the step, the code or the token.
    val form = viewModel<ConnectFormViewModel>()
    var adding by form::adding
    var creatingSpace by remember { mutableStateOf(false) }
    OutlinedButton(onClick = { creatingSpace = true }, modifier = Modifier.padding(start = SYNC_PANEL_INSET, end = SYNC_PANEL_INSET, top = 8.dp, bottom = 14.dp)) {
        Text(stringResource(R.string.space_create))
    }
    if (creatingSpace) {
        val url = profiles.firstOrNull { it.transport == SyncTransportKind.SERVER }?.url.orEmpty()
        CreateSpaceDialog(c, url, onDone = { creatingSpace = false })
    }
    // Un código compartido desde otra app (WhatsApp, correo…) llega aquí: se abre el formulario con el código puesto.
    val capture by viewModel.capture.collectAsStateWithLifecycle()
    var sharedCode by remember { mutableStateOf<String?>(null) }
    LaunchedEffect(capture) {
        (capture as? CaptureRequest.ProfileCode)?.takeIf { it.confirmed }?.let { sharedCode = it.code; adding = true; viewModel.captureHandled() }
    }
    if (profiles.isEmpty()) {
        ConnectForm(c, additional = false, initialCode = sharedCode, onCodeTaken = { sharedCode = null }, onDone = { adding = false; sharedCode = null })
    } else {
        profiles.forEach { ConnectedPanel(c, it) }
        Column(Modifier.padding(horizontal = 16.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            // «Sincronizar ahora» es de toda la sync, no de un perfil: una pasada recorre todos.
            Button(enabled = !status.running, onClick = { c.request(app.aldune.syncclient.SyncEvent.ManualSync) }) { Text(stringResource(R.string.sync_now)) }
            Text(stringResource(R.string.sync_backup_note), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant, modifier = Modifier.padding(top = 8.dp))
            if (adding) ConnectForm(c, additional = true, initialCode = sharedCode, onCodeTaken = { sharedCode = null }, onDone = { adding = false; sharedCode = null })
            else OutlinedButton(onClick = { adding = true }) { Text(stringResource(R.string.sync_add_profile)) }
            HorizontalDivider(Modifier.padding(vertical = 12.dp))
        }
        val settings by viewModel.settings.collectAsStateWithLifecycle()
        SwitchRow(stringResource(R.string.sync_in_background), stringResource(R.string.sync_in_background_hint), settings.syncInBackground) { on ->
            viewModel.updateSettings { it.copy(syncInBackground = on) }
        }
        if (settings.syncInBackground) BackgroundInfo()
    }
}

/** Lo que Ajustes cuenta del segundo plano: la última pasada, que Android decide cuándo corre y si la tiene restringida. */
@Composable
private fun BackgroundInfo() {
    val context = LocalContext.current
    val store = remember { BackgroundRunStore(context) }
    var last by remember { mutableStateOf(store.load()) }
    var restricted by remember { mutableStateOf(isBackgroundRestricted(context)) }
    LifecycleEventEffect(Lifecycle.Event.ON_RESUME) { last = store.load(); restricted = isBackgroundRestricted(context) }
    val now = rememberNow()
    val line = formatBackground(enabled = true, last = last, restricted = restricted, now = now)
    val since = line.relative?.let { relativeText(it) }.orEmpty()
    Column(Modifier.padding(horizontal = 16.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        when (line.message) {
            BackgroundMessage.NEVER_RAN -> Text(stringResource(R.string.bg_never), style = MaterialTheme.typography.bodyMedium)
            BackgroundMessage.OK -> Text(stringResource(R.string.bg_ok, since), style = MaterialTheme.typography.bodyMedium)
            BackgroundMessage.OFFLINE -> Text(stringResource(R.string.bg_offline, since), style = MaterialTheme.typography.bodyMedium)
            BackgroundMessage.FAILED -> Text(
                stringResource(R.string.bg_failed, since, line.failure?.let { failureText(it) }.orEmpty()),
                style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.error,
            )
            BackgroundMessage.DISABLED -> Unit
        }
        if (line.restricted) {
            Text(stringResource(R.string.bg_restricted), style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.error)
            OutlinedButton(onClick = {
                context.startActivity(
                    Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", context.packageName, null)).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
                )
            }) { Text(stringResource(R.string.bg_battery_settings)) }
        }
    }
}

/** El usuario (o el sistema) puso la app en modo restringido: no corre nada en segundo plano. Antes de la API 28 no existe. */
private fun isBackgroundRestricted(context: Context): Boolean =
    Build.VERSION.SDK_INT >= Build.VERSION_CODES.P &&
        (context.getSystemService(Context.ACTIVITY_SERVICE) as android.app.ActivityManager).isBackgroundRestricted

/** The member token of a space invitation this device already redeemed, on the server [url]: what gives the membership back if the connection does not happen. */
private class RedeemedSpace(val url: String, val token: String) {
    override fun toString() = "RedeemedSpace($url, ***)"
}

/**
 * State of the connect form. In memory only, never in a Bundle: the code carries the key of the profile and the token is a secret. It
 * survives a rotation; leaving the screen empties it.
 */
internal class ConnectFormViewModel : ViewModel() {
    var adding by mutableStateOf(false)
    var code by mutableStateOf("")
    var pieces by mutableStateOf(JoinPieces())
    var redeemed: Any? = null
    var errorText by mutableStateOf<Int?>(null)
    var alreadyName by mutableStateOf<String?>(null)
    var parsed by mutableStateOf<ProfileParse.Parsed?>(null)
    var transport by mutableStateOf(SyncTransportKind.SERVER)
    var url by mutableStateOf("")
    var token by mutableStateOf("")
    var username by mutableStateOf("")
    var password by mutableStateOf("")
    var failureKind by mutableStateOf<SyncFailureKind?>(null)
    var busy by mutableStateOf(false)
    var pending by mutableStateOf<ConnectRequest?>(null)
    var pendingNotes by mutableStateOf(0)
    var pendingTag by mutableStateOf<String?>(null)
    var pendingCanDiscard by mutableStateOf(true)
    var discardRequest by mutableStateOf<ConnectRequest?>(null)
    var publicHttpAccepted by mutableStateOf(false)

    /** The connection or redemption in course, cancelled if the screen is left. */
    var job: Job? = null

    /** Gives the membership back (own token, so it is never an admin action). A failing clean-up must never hide the real error. */
    suspend fun giveBack() {
        val member = redeemed as? RedeemedSpace ?: return
        redeemed = null
        withContext(Dispatchers.IO + NonCancellable) { runCatching { Invitations.leaveSpace(member.url, member.token) } }
    }

    /** The screen was left: a redeemed token still here would leave a member nobody can see, so it is given back from a scope that outlives it. */
    fun leave() {
        job?.cancel()
        val member = redeemed as? RedeemedSpace
        redeemed = null
        if (member != null) {
            @OptIn(kotlinx.coroutines.DelicateCoroutinesApi::class)
            kotlinx.coroutines.GlobalScope.launch(Dispatchers.IO) { runCatching { Invitations.leaveSpace(member.url, member.token) } }
        }
        code = ""; pieces = JoinPieces(); errorText = null; alreadyName = null; parsed = null; transport = SyncTransportKind.SERVER
        url = ""; token = ""; username = ""; password = ""; failureKind = null; busy = false; pending = null; discardRequest = null
        publicHttpAccepted = false; adding = false
    }

    override fun onCleared() = leave()
}

@Composable
private fun ConnectForm(controller: SyncController, additional: Boolean, initialCode: String? = null, onCodeTaken: () -> Unit = {}, onDone: () -> Unit) {
    val scope = rememberCoroutineScope()
    val clipboard = LocalClipboard.current
    // Nada de esto es rememberSaveable a propósito: el código lleva la clave y el token es un secreto; no deben pasar por el estado guardado.
    // It lives in a ViewModel: kept in memory across a rotation, dropped when the screen is really left.
    val form = viewModel<ConnectFormViewModel>()
    var code by form::code
    // The invitation link and the key code of a shared space arrive apart, in either order: the first one waits here for the second.
    var pieces by form::pieces
    // The member token of a redeemed space invitation, until the connection is made: whatever fails or is cancelled before gives it back.
    var redeemed by form::redeemed
    var errorText by form::errorText
    var alreadyName by form::alreadyName
    // Pasted, scanned or shared text: a link or a key code of a space goes to its piece; anything else fills the field as before.
    fun take(text: String) {
        val next = pieces.accept(text)
        if (next != null) { pieces = next; code = "" } else code = ProfileCodes.findShareCode(text) ?: text.trim()
        errorText = null; alreadyName = null
    }
    // El código compartido se recoge una vez: si no, tras conectar el formulario reaparecería con el código viejo.
    LaunchedEffect(initialCode) { if (initialCode != null) { take(initialCode); onCodeTaken() } }
    var parsed by form::parsed
    var transport by form::transport
    var url by form::url
    var token by form::token
    var username by form::username
    var password by form::password
    val scanner = rememberLauncherForActivityResult(ScanQrContract()) { scanned ->
        // Igual que «Pegar»: solo rellena el campo (o guarda la pieza); validar y continuar sigue siendo de «Continuar».
        if (!scanned.isNullOrBlank()) take(scanned)
    }
    var failureKind by form::failureKind
    var busy by form::busy
    var pending by form::pending
    var pendingNotes by form::pendingNotes
    var pendingTag by form::pendingTag
    var pendingCanDiscard by form::pendingCanDiscard
    var discardRequest by form::discardRequest
    var publicHttpAccepted by form::publicHttpAccepted
    val inviteProfileName = stringResource(R.string.invite_profile_name)

    // Mientras el campo del código está a la vista (lleva la clave del perfil): ni capturas ni miniatura en Recientes. Solo en la app de
    // producción (en la de depuración se hacen capturas), y sin tocar el flag si ya lo puso otra pantalla (notas protegidas).
    val activity = LocalActivity.current
    val showingCodeField = parsed == null
    DisposableEffect(showingCodeField) {
        val window = activity?.window
        val debuggable = activity != null && activity.applicationInfo.flags and android.content.pm.ApplicationInfo.FLAG_DEBUGGABLE != 0
        val added = showingCodeField && !debuggable && window != null &&
            window.attributes.flags and WindowManager.LayoutParams.FLAG_SECURE == 0
        if (added) window!!.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        onDispose { if (added) window!!.clearFlags(WindowManager.LayoutParams.FLAG_SECURE) }
    }

    // Leaving the form (back, another screen) gives back a redeemed invitation and forgets everything; a rotation keeps it all.
    DisposableEffect(Unit) {
        onDispose { if (activity?.isChangingConfigurations != true) form.leave() }
    }

    suspend fun giveBack() = form.giveBack()

    fun abandon() { form.viewModelScope.launch { giveBack() } }

    fun reset() {
        code = ""; pieces = JoinPieces(); parsed = null; url = ""; token = ""; username = ""; password = ""; errorText = null; failureKind = null; pending = null; alreadyName = null; publicHttpAccepted = false
    }

    fun connect(request: ConnectRequest, choice: FirstConnectChoice?) {
        busy = true
        errorText = null
        failureKind = null
        alreadyName = null
        // In the ViewModel scope: a rotation in the middle of connecting must not cancel it.
        form.job = form.viewModelScope.launch {
            val result = try {
                controller.connect(request, choice, onSaved = { redeemed = null })
            } catch (e: Throwable) {
                giveBack()
                busy = false
                throw e
            }
            if (result.leavesNothingConnected()) giveBack()
            when (result) {
                ConnectResult.Connected -> { redeemed = null; reset(); onDone() }
                ConnectResult.SpaceOnOtherServer -> errorText = R.string.space_on_other_server
                is ConnectResult.NeedsChoice -> {
                    pending = request
                    pendingNotes = result.noteCount
                    pendingTag = result.tag
                    pendingCanDiscard = result.canDiscard
                }
                is ConnectResult.AlreadyConnected -> alreadyName = result.name
                is ConnectResult.Failed -> failureKind = result.failure.kind
            }
            busy = false
        }
    }

    Column(Modifier.padding(horizontal = SYNC_PANEL_INSET), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        val step = parsed
        if (step == null) {
            Text(stringResource(if (additional) R.string.sync_add_intro else R.string.sync_intro), color = MaterialTheme.colorScheme.onSurfaceVariant)
            if (!additional) Text(stringResource(R.string.sync_howto), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            OutlinedTextField(
                value = code, onValueChange = { code = it; errorText = null; alreadyName = null }, modifier = Modifier.fillMaxWidth(),
                label = { Text(stringResource(R.string.sync_code_label)) }, minLines = 2, maxLines = 4,
                keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.None, autoCorrectEnabled = false, keyboardType = KeyboardType.Ascii),
                isError = errorText != null, supportingText = errorText?.let { { Text(stringResource(it)) } },
            )
            Text(stringResource(R.string.sync_invite_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            // An invitation over plain http outside the home network sends its one-use code and then the token unprotected: same confirmation as the manual route.
            // A join link (profile + invitation, or either) is read once here; the rest of the screen sees what it asks for.
            // Text typed or pasted in the field is read together with the piece that is already waiting; text that is neither a link nor a
            // key code of a space is the old input (profile code or plain invitation) and ignores the waiting piece.
            val typed = remember(code, pieces) { if (code.isBlank()) pieces else pieces.accept(code) }
            val plan = remember(typed) { typed?.plan() }
            val input = (plan as? JoinPlan.Single)?.text ?: code
            val planInvitation = when (plan) {
                is JoinPlan.Connect -> plan.invitation
                is JoinPlan.NeedsKeyCode -> plan.invitation
                else -> null
            }
            val inviteNeedsHttpConfirm = (planInvitation ?: Invitations.parse(input))?.let { isCleartextOutsideLan(it.serverUrl) } == true
            var inviteHttpAccepted by remember(code, pieces) { mutableStateOf(false) }
            val waitingForPiece = plan is JoinPlan.NeedsKeyCode || plan is JoinPlan.NeedsLink || plan == JoinPlan.KeyMismatch
            if (plan is JoinPlan.Connect) {
                Text(stringResource(R.string.sync_join_confirm, plan.profile.profileName ?: plan.tag, plan.tag, plan.invitation.serverUrl))
            }
            when (plan) {
                is JoinPlan.NeedsKeyCode -> Text(stringResource(R.string.sync_join_need_key))
                is JoinPlan.NeedsLink -> Text(stringResource(R.string.sync_join_need_link))
                JoinPlan.KeyMismatch -> Text(stringResource(R.string.sync_join_key_mismatch), color = MaterialTheme.colorScheme.error)
                else -> Unit
            }
            alreadyName?.let { Text(stringResource(R.string.sync_already_connected, it), color = MaterialTheme.colorScheme.error) }
            failureKind?.let { Text(failureText(it), color = MaterialTheme.colorScheme.error) }
            if (inviteNeedsHttpConfirm) {
                Row(
                    Modifier.widenBy(SYNC_PANEL_INSET).toggleable(value = inviteHttpAccepted, role = Role.Checkbox, onValueChange = { inviteHttpAccepted = it })
                        .padding(horizontal = SYNC_PANEL_INSET),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Checkbox(checked = inviteHttpAccepted, onCheckedChange = null)
                    Text(stringResource(R.string.sync_http_public_confirm), Modifier.padding(start = 12.dp, top = 8.dp, bottom = 8.dp), style = MaterialTheme.typography.bodySmall)
                }
            }
            // Pegar solo cuando se pulsa: Aldune no lee el portapapeles por su cuenta.
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(onClick = {
                    scope.launch {
                        val pasted = clipboard.getClipEntry()?.clipData?.takeIf { it.itemCount > 0 }?.getItemAt(0)?.text?.toString()
                        if (!pasted.isNullOrBlank()) {
                            take(pasted)
                            // El código lleva la clave del perfil: ya está en el campo, no hace falta que siga en el portapapeles (donde lo ven
                            // los gestores de portapapeles y otras apps con acceso). Solo se vacía si lo pegado era un código de perfil o un enlace.
                            if (JoinLink.find(pasted) != null || ProfileCodes.findShareCode(pasted) != null) clipboard.setClipEntry(null)
                        }
                    }
                }) { Text(stringResource(R.string.sync_paste)) }
                OutlinedButton(onClick = { scanner.launch(Unit) }) { Text(stringResource(R.string.scan_qr)) }
                if (!pieces.isEmpty) TextButton(onClick = { pieces = JoinPieces(); errorText = null; alreadyName = null }) { Text(stringResource(R.string.cancel)) }
            }
            Button(enabled = !busy && !waitingForPiece && (!inviteNeedsHttpConfirm || inviteHttpAccepted), onClick = {
                if (plan == JoinPlan.Broken) { errorText = R.string.sync_join_broken; return@Button }
                // Both pieces of a space invitation (the link and, apart, the key code; the key was already checked against the link, before
                // anything is redeemed): the invitation gives this person a token of their own for the shared space, and the key code gives the
                // key and the tag. Nothing to type: it connects.
                val invitation = (plan as? JoinPlan.Connect)?.invitation ?: Invitations.parse(input)
                if (invitation != null) {
                    // Before anything is redeemed: a space this device already holds on another server must not burn the one-use invitation.
                    val joinTag = (plan as? JoinPlan.Connect)?.tag
                    if (joinTag != null && controller.holdsSpaceOnAnotherServer(joinTag, invitation.serverUrl)) {
                        errorText = R.string.space_on_other_server
                        return@Button
                    }
                    if (joinTag != null) {
                        val heldBy = controller.profileHoldingSpace(joinTag, invitation.serverUrl)
                        if (heldBy != null) { alreadyName = heldBy; return@Button }
                    }
                    busy = true; errorText = null; failureKind = null; alreadyName = null
                    form.job = form.viewModelScope.launch {
                        // El canje es red: fuera del hilo de la interfaz. Sin enlace de perfil, la clave de sync se genera aquí y nunca sale del móvil.
                        val redeemResult = withContext(Dispatchers.IO) { runCatching { Invitations.redeem(invitation) } }
                        val token = redeemResult.getOrNull()
                        if (token == null) {
                            errorText = inviteErrorText((redeemResult.exceptionOrNull() as? InviteException)?.failure)
                            busy = false
                        } else {
                            val share = (plan as? JoinPlan.Connect)?.profile ?: run {
                                val key = ByteArray(32).also { java.security.SecureRandom().nextBytes(it) }
                                app.aldune.core.SyncShareCodeData(key, ProfileCodes.SCOPE_ALL, emptyList(), profileName = inviteProfileName)
                            }
                            busy = false
                            if (plan is JoinPlan.Connect) {
                                redeemed = RedeemedSpace(invitation.serverUrl, token)
                                // The invitation is spent and the key now lives in the request: nothing of it stays on the form.
                                pieces = JoinPieces(); code = ""
                            }
                            connect(
                                ConnectRequest(share, SyncTransportKind.SERVER, invitation.serverUrl, ProfileCredentials.Token(token),
                                    spaceInvitationTag = (plan as? JoinPlan.Connect)?.tag),
                                null,
                            )
                        }
                    }
                    return@Button
                }
                when (val result = parseProfileInput(input)) {
                    is ProfileParse.Rejected -> errorText = parseErrorText(result.error)
                    is ProfileParse.Parsed -> {
                        parsed = result
                        when (result) {
                            is ProfileParse.Server -> { transport = SyncTransportKind.SERVER; url = result.url }
                            is ProfileParse.WebDav -> { transport = SyncTransportKind.WEBDAV; url = result.url }
                            is ProfileParse.NeedsTransport -> { transport = SyncTransportKind.SERVER; url = "" }
                        }
                    }
                }
            }) { Text(stringResource(R.string.sync_continue)) }
        } else {
            if (step is ProfileParse.NeedsTransport) {
                for ((kind, label) in listOf(SyncTransportKind.SERVER to R.string.sync_transport_server, SyncTransportKind.WEBDAV to R.string.sync_transport_webdav)) {
                    Row(
                        Modifier.widenBy(SYNC_PANEL_INSET).selectable(selected = transport == kind, role = Role.RadioButton, onClick = { transport = kind })
                            .padding(horizontal = SYNC_PANEL_INSET),
                        verticalAlignment = Alignment.CenterVertically,
                    ) {
                        RadioButton(selected = transport == kind, onClick = null)
                        Text(stringResource(label), Modifier.padding(start = 12.dp, top = 8.dp, bottom = 8.dp))
                    }
                }
            }
            OutlinedTextField(
                value = url, onValueChange = { url = it }, modifier = Modifier.fillMaxWidth(), singleLine = true,
                label = { Text(stringResource(R.string.sync_url_label)) }, keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri),
            )
            // La URL venía en el código: si es de otro (QR pegado por ahí), lo que se escriba abajo se le enviaría. Se destaca el host real.
            val fromCode = (step as? ProfileParse.Server)?.url ?: (step as? ProfileParse.WebDav)?.url
            if (fromCode != null) {
                // The host of the address as it is written now: that is where the token or password would go.
                val host = runCatching { java.net.URI(url.trim()).host }.getOrNull()
                if (!host.isNullOrEmpty()) Text(stringResource(R.string.sync_code_host_warning, host), color = MaterialTheme.colorScheme.error, fontWeight = FontWeight.Bold)
            }
            if (transport == SyncTransportKind.WEBDAV) Text(stringResource(R.string.sync_webdav_slash_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            if (url.trim().startsWith("http://", ignoreCase = true)) Text(stringResource(R.string.sync_http_warning), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
            // Guía para montar el servidor propio: la de GitHub, en español si el móvil está en español (si no, en inglés).
            val guideContext = androidx.compose.ui.platform.LocalContext.current
            TextButton(onClick = {
                val file = if (java.util.Locale.getDefault().language == "es") "SYNC.es.md" else "SYNC.md"
                runCatching {
                    guideContext.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse("https://github.com/NachoPola16/aldune/blob/main/docs/$file")))
                }
            }) { Text(stringResource(R.string.sync_guide_link)) }
            // http fuera de la red local: el aviso no basta, se pide confirmar (en casa por la LAN se sigue admitiendo sin esto).
            val needsHttpConfirm = isCleartextOutsideLan(url)
            if (needsHttpConfirm) {
                Row(
                    Modifier.widenBy(SYNC_PANEL_INSET).toggleable(value = publicHttpAccepted, role = Role.Checkbox, onValueChange = { publicHttpAccepted = it })
                        .padding(horizontal = SYNC_PANEL_INSET),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Checkbox(checked = publicHttpAccepted, onCheckedChange = null)
                    Text(stringResource(R.string.sync_http_public_confirm), Modifier.padding(start = 12.dp, top = 8.dp, bottom = 8.dp), style = MaterialTheme.typography.bodySmall)
                }
            }
            if (transport == SyncTransportKind.SERVER) {
                OutlinedTextField(
                    value = token, onValueChange = { token = it }, modifier = Modifier.fillMaxWidth(), singleLine = true,
                    label = { Text(stringResource(R.string.sync_token_label)) }, visualTransformation = PasswordVisualTransformation(),
                    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password),
                )
            } else {
                OutlinedTextField(
                    value = username, onValueChange = { username = it }, modifier = Modifier.fillMaxWidth(), singleLine = true,
                    label = { Text(stringResource(R.string.sync_username_label)) },
                )
                OutlinedTextField(
                    value = password, onValueChange = { password = it }, modifier = Modifier.fillMaxWidth(), singleLine = true,
                    label = { Text(stringResource(R.string.sync_password_label)) }, visualTransformation = PasswordVisualTransformation(),
                    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password),
                )
            }
            errorText?.let { Text(stringResource(it), color = MaterialTheme.colorScheme.error) }
            alreadyName?.let { Text(stringResource(R.string.sync_already_connected, it), color = MaterialTheme.colorScheme.error) }
            failureKind?.let { Text(failureText(it), color = MaterialTheme.colorScheme.error) }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                Button(enabled = !busy && (!needsHttpConfirm || publicHttpAccepted), onClick = {
                    val credentials = if (transport == SyncTransportKind.SERVER) ProfileCredentials.Token(token) else ProfileCredentials.Basic(username, password)
                    when (val check = validateCredentials(url, credentials)) {
                        is CredentialsCheck.Invalid -> errorText = credentialErrorText(check.errors)
                        is CredentialsCheck.Valid -> connect(ConnectRequest(step.profile, transport, check.url, check.credentials), null)
                    }
                }) { Text(stringResource(if (busy) R.string.sync_connecting else R.string.sync_connect)) }
                TextButton(enabled = !busy, onClick = { reset(); if (additional) onDone() }) { Text(stringResource(R.string.cancel)) }
            }
        }
    }

    pending?.let { request ->
        // Subir es lo seguro y lo que ocupa el botón principal. Descartar no se deshace: va aparte, en rojo, y pide una segunda confirmación
        // (en un teléfono estrecho los botones se apilaban y «Descartarlas» quedaba pegado a «Cancelar»).
        AlertDialog(
            onDismissRequest = { pending = null; abandon() },
            title = { Text(stringResource(R.string.first_connect_title), Modifier.semantics { heading() }) },
            text = {
                Column {
                    if (pendingCanDiscard) {
                        Text(pendingTag?.let { stringResource(R.string.first_connect_body_tag, pendingNotes, it) } ?: stringResource(R.string.first_connect_body, pendingNotes))
                        TextButton(onClick = { discardRequest = request; pending = null }, modifier = Modifier.padding(top = 8.dp)) {
                            Text(stringResource(R.string.first_connect_discard), color = MaterialTheme.colorScheme.error)
                        }
                    } else {
                        // The server has no notes to prove it is the right one, so name it: that is what the user has to trust.
                        val host = runCatching { java.net.URI(request.url).host }.getOrNull()?.takeIf { it.isNotEmpty() } ?: request.url
                        Text(stringResource(R.string.first_connect_preserve_tag, pendingNotes, pendingTag.orEmpty(), host))
                    }
                }
            },
            confirmButton = { TextButton(onClick = { pending = null; connect(request, FirstConnectChoice.UPLOAD) }) { Text(stringResource(R.string.first_connect_upload)) } },
            dismissButton = { TextButton(onClick = { pending = null; abandon() }) { Text(stringResource(R.string.cancel)) } },
        )
    }

    discardRequest?.let { request ->
        AlertDialog(
            onDismissRequest = { discardRequest = null; abandon() },
            title = { Text(stringResource(R.string.first_connect_discard_title), Modifier.semantics { heading() }) },
            text = { Text(pendingTag?.let { stringResource(R.string.first_connect_discard_body_tag, pendingNotes, it) } ?: stringResource(R.string.first_connect_discard_body, pendingNotes)) },
            confirmButton = {
                TextButton(onClick = { discardRequest = null; connect(request, FirstConnectChoice.DISCARD) }) {
                    Text(stringResource(R.string.first_connect_discard), color = MaterialTheme.colorScheme.error)
                }
            },
            dismissButton = { TextButton(onClick = { discardRequest = null; abandon() }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}

internal fun inviteErrorText(failure: InviteFailure?): Int = when (failure) {
    InviteFailure.INVALID_CODE -> R.string.invite_err_invalid
    InviteFailure.NOT_ALLOWED -> R.string.invite_err_not_allowed
    InviteFailure.OFFLINE -> R.string.invite_err_offline
    InviteFailure.NOT_SUPPORTED -> R.string.invite_err_not_supported
    InviteFailure.SERVER_FULL -> R.string.invite_err_full
    InviteFailure.TOO_MANY_ATTEMPTS -> R.string.invite_err_busy
    else -> R.string.invite_err_server
}

private fun parseErrorText(error: ProfileParseError): Int = when (error) {
    ProfileParseError.EMPTY -> R.string.sync_parse_empty
    ProfileParseError.NOT_A_CODE -> R.string.sync_parse_not_code
    ProfileParseError.INVALID -> R.string.sync_parse_invalid
    ProfileParseError.FOLDER_NOT_SUPPORTED -> R.string.sync_parse_folder
}

/** Un solo mensaje cada vez (el primero que toque): el campo concreto lo resuelve el usuario al verlo. */
private fun credentialErrorText(errors: Set<CredentialsError>): Int = when {
    CredentialsError.URL_EMPTY in errors -> R.string.sync_cred_url_empty
    CredentialsError.URL_INVALID in errors -> R.string.sync_cred_url_invalid
    CredentialsError.TOKEN_EMPTY in errors -> R.string.sync_cred_token_empty
    CredentialsError.USERNAME_EMPTY in errors -> R.string.sync_cred_username_empty
    else -> R.string.sync_cred_password_empty
}

@Composable
private fun ConnectedPanel(controller: SyncController, profile: SyncProfile) {
    val scope = rememberCoroutineScope()
    val status: SyncStatus = controller.statuses.collectAsStateWithLifecycle().value[profile.id] ?: SyncStatus()
    val unreadable = profile.id in controller.unreadable.collectAsStateWithLifecycle().value
    val now = rememberNow()
    val line = formatStatus(status, now)
    var confirming by remember { mutableStateOf(false) }
    var editing by remember { mutableStateOf(false) }
    var rejoining by remember { mutableStateOf(false) }
    // A space profile (a dedicated tag of the server) whose membership is gone: the key is still here, so a fresh link is all it takes.
    val isSpace = profile.transport == SyncTransportKind.SERVER && (profile.scope as? SyncScope.Tag)?.tag.let { app.aldune.sync.Invitations.isManagedSpaceTag(it) }
    val membershipGone = isSpace && !unreadable && line.failure?.kind == SyncFailureKind.UNAUTHORIZED
    // Saveable (a plain Boolean) so the dialog, and the invitation held by its ViewModel, survive a rotation.
    var inviting by rememberSaveable { mutableStateOf(false) }

    Column(Modifier.padding(horizontal = SYNC_PANEL_INSET), verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Text(stringResource(R.string.sync_connected_to, profile.profileName?.takeIf { it.isNotBlank() } ?: profile.url))
        Text(scopeText(profile.scope), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        if (unreadable) {
            Text(stringResource(R.string.sync_secrets_unreadable), color = MaterialTheme.colorScheme.error)
        } else {
            val isError = line.icon == app.aldune.syncclient.StatusIcon.ERROR
            Text(statusText(line), color = if (isError) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onSurface)
            line.failure?.detail?.let {
                Text(
                    stringResource(R.string.sync_technical_detail) + ": " + it, style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
        }
        if (!unreadable) {
            // The look rides along with the notes (docs/specs/2026-11-01-sync-look-design.md): per profile, off by default.
            Row(
                // Widened over the panel's own padding so the pressed highlight runs edge to edge; the padding after `toggleable` puts the text back.
                Modifier.widenBy(SYNC_PANEL_INSET).toggleable(value = profile.syncLook, role = Role.Switch, onValueChange = { controller.setSyncLook(profile.id, it) })
                    .padding(horizontal = SYNC_PANEL_INSET),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Column(Modifier.weight(1f).padding(end = 16.dp, top = 6.dp, bottom = 6.dp)) {
                    Text(stringResource(R.string.sync_look_title))
                    Text(stringResource(R.string.sync_look_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                androidx.compose.material3.Switch(checked = profile.syncLook, onCheckedChange = null)
            }
        }
        // Los botones del perfil en una fila que envuelve (como en Windows), no uno por línea: tres botones sueltos a distinto ancho dejaban un borde derecho
        // irregular y alargaban el panel.
        @OptIn(androidx.compose.foundation.layout.ExperimentalLayoutApi::class)
        androidx.compose.foundation.layout.FlowRow(
            Modifier.padding(top = 4.dp), horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            if (membershipGone) Button(onClick = { rejoining = true }) { Text(stringResource(R.string.sync_rejoin_button)) }
            if (!unreadable) OutlinedButton(onClick = { editing = true }) { Text(stringResource(R.string.sync_edit_server)) }
            if (profile.transport == SyncTransportKind.SERVER && !unreadable) {
                OutlinedButton(onClick = { inviting = true }) { Text(stringResource(R.string.invite_create_button)) }
            }
            OutlinedButton(onClick = { confirming = true }) { Text(stringResource(R.string.sync_disconnect)) }
        }
        HorizontalDivider(Modifier.padding(vertical = 12.dp))
    }

    if (editing) EditServerDialog(controller, profile, onDone = { editing = false })
    if (rejoining) RejoinDialog(controller, profile, onDone = { rejoining = false })
    if (inviting) InviteDialog(controller, profile, onDone = { inviting = false })

    if (confirming) {
        AlertDialog(
            onDismissRequest = { confirming = false },
            title = { Text(stringResource(R.string.sync_disconnect_title), Modifier.semantics { heading() }) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text(stringResource(R.string.sync_disconnect_body))
                    if (isSpace) Text(stringResource(R.string.sync_disconnect_space_note))
                }
            },
            confirmButton = { TextButton(onClick = { confirming = false; scope.launch { controller.disconnect(profile.id) } }) { Text(stringResource(R.string.sync_disconnect)) } },
            dismissButton = { TextButton(onClick = { confirming = false }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}

@Composable
private fun scopeText(scope: SyncScope): String = when (scope) {
    SyncScope.All -> stringResource(R.string.sync_scope_all)
    is SyncScope.SelectedNotes -> stringResource(R.string.sync_scope_chosen, scope.noteIds.size)
    is SyncScope.Tag -> if (scope.tag.isNullOrBlank()) stringResource(R.string.sync_scope_all) else stringResource(R.string.sync_scope_tag, scope.tag!!)
}

/** Joins a space again after the membership was lost: the key stays on the phone, so only a fresh invitation link is asked for. */
@Composable
private fun RejoinDialog(controller: SyncController, profile: SyncProfile, onDone: () -> Unit) {
    val scope = rememberCoroutineScope()
    var link by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var errorText by remember { mutableStateOf<Int?>(null) }
    var failureKind by remember { mutableStateOf<SyncFailureKind?>(null) }
    AlertDialog(
        onDismissRequest = { if (!busy) onDone() },
        title = { Text(stringResource(R.string.sync_rejoin_title), Modifier.semantics { heading() }) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(stringResource(R.string.sync_rejoin_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                OutlinedTextField(
                    value = link, onValueChange = { link = it; errorText = null; failureKind = null }, modifier = Modifier.fillMaxWidth(),
                    label = { Text(stringResource(R.string.sync_rejoin_link_label)) }, keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri),
                )
                errorText?.let { Text(stringResource(it), color = MaterialTheme.colorScheme.error) }
                failureKind?.let { Text(failureText(it), color = MaterialTheme.colorScheme.error) }
            }
        },
        confirmButton = {
            TextButton(enabled = !busy && link.isNotBlank(), onClick = {
                busy = true; errorText = null; failureKind = null
                scope.launch {
                    when (val result = controller.rejoin(profile.id, link)) {
                        RejoinResult.Done -> onDone()
                        RejoinResult.WrongSpace -> errorText = R.string.sync_rejoin_wrong
                        RejoinResult.Broken -> errorText = R.string.sync_rejoin_broken
                        is RejoinResult.InviteFailed -> errorText = inviteErrorText(result.failure)
                        is RejoinResult.Failed -> failureKind = result.failure.kind
                    }
                    busy = false
                }
            }) { Text(stringResource(if (busy) R.string.sync_connecting else R.string.sync_rejoin_button)) }
        },
        dismissButton = { TextButton(enabled = !busy, onClick = onDone) { Text(stringResource(R.string.cancel)) } },
    )
}

/**
 * Cambia la dirección (y, si se escribe, el token o la contraseña) de un perfil conectado sin desconectarlo. Los campos secretos vacíos
 * conservan el valor actual: el panel no conoce la credencial guardada y no hace falta que la conozca.
 */
@Composable
private fun EditServerDialog(controller: SyncController, profile: SyncProfile, onDone: () -> Unit) {
    val scope = rememberCoroutineScope()
    var url by remember { mutableStateOf(profile.url) }
    var token by remember { mutableStateOf("") }
    var username by remember { mutableStateOf("") }
    var password by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var errorText by remember { mutableStateOf<Int?>(null) }
    var failureKind by remember { mutableStateOf<SyncFailureKind?>(null) }
    val server = profile.transport == SyncTransportKind.SERVER

    AlertDialog(
        onDismissRequest = { if (!busy) onDone() },
        title = { Text(stringResource(R.string.sync_edit_title), Modifier.semantics { heading() }) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(stringResource(R.string.sync_edit_note), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                OutlinedTextField(
                    value = url, onValueChange = { url = it; errorText = null }, modifier = Modifier.fillMaxWidth(), singleLine = true,
                    label = { Text(stringResource(R.string.sync_url_label)) }, keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri),
                )
                if (url.trim().startsWith("http://", ignoreCase = true)) Text(stringResource(R.string.sync_http_warning), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
                if (server) {
                    OutlinedTextField(
                        value = token, onValueChange = { token = it }, modifier = Modifier.fillMaxWidth(), singleLine = true,
                        label = { Text(stringResource(R.string.sync_token_label)) }, placeholder = { Text(stringResource(R.string.sync_edit_keep_hint)) },
                        visualTransformation = PasswordVisualTransformation(), keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password),
                    )
                } else {
                    OutlinedTextField(
                        value = username, onValueChange = { username = it }, modifier = Modifier.fillMaxWidth(), singleLine = true,
                        label = { Text(stringResource(R.string.sync_username_label)) }, placeholder = { Text(stringResource(R.string.sync_edit_keep_hint)) },
                    )
                    OutlinedTextField(
                        value = password, onValueChange = { password = it }, modifier = Modifier.fillMaxWidth(), singleLine = true,
                        label = { Text(stringResource(R.string.sync_password_label)) }, placeholder = { Text(stringResource(R.string.sync_edit_keep_hint)) },
                        visualTransformation = PasswordVisualTransformation(), keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password),
                    )
                }
                errorText?.let { Text(stringResource(it), color = MaterialTheme.colorScheme.error) }
                failureKind?.let { Text(failureText(it), color = MaterialTheme.colorScheme.error) }
            }
        },
        confirmButton = {
            TextButton(enabled = !busy, onClick = {
                // Credencial nueva solo si se escribió algo; si no, nula = conservar la actual.
                val typed: ProfileCredentials? = when {
                    server && token.isNotBlank() -> ProfileCredentials.Token(token)
                    !server && (username.isNotBlank() || password.isNotEmpty()) -> ProfileCredentials.Basic(username, password)
                    else -> null
                }
                // La URL se valida con una credencial de relleno si no hay nueva (solo importa su forma).
                val probe = typed ?: if (server) ProfileCredentials.Token("x") else ProfileCredentials.Basic("x", "x")
                when (val check = validateCredentials(url, probe)) {
                    is CredentialsCheck.Invalid -> errorText = credentialErrorText(check.errors)
                    is CredentialsCheck.Valid -> {
                        busy = true; errorText = null; failureKind = null
                        scope.launch {
                            val failure = controller.updateServer(profile.id, check.url, typed?.let { check.credentials })
                            busy = false
                            if (failure == null) onDone() else failureKind = failure.kind
                        }
                    }
                }
            }) { Text(stringResource(if (busy) R.string.sync_connecting else R.string.sync_edit_save)) }
        },
        dismissButton = { TextButton(enabled = !busy, onClick = onDone) { Text(stringResource(R.string.cancel)) } },
    )
}
