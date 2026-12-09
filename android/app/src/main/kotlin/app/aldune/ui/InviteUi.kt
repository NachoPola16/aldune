package app.aldune.ui

import android.content.ClipData
import android.content.ClipDescription
import android.content.Intent
import android.content.pm.ApplicationInfo
import android.os.Build
import android.os.PersistableBundle
import android.text.format.DateUtils
import android.view.WindowManager
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.Checkbox
import androidx.compose.ui.semantics.Role
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.activity.compose.LocalActivity
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.ClipEntry
import androidx.compose.ui.platform.LocalClipboard
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewmodel.compose.viewModel
import app.aldune.R
import app.aldune.core.ProfileCodes
import app.aldune.core.SyncShareCodeData
import app.aldune.data.SyncProfile
import app.aldune.data.SyncTransportKind
import app.aldune.sync.Invitations
import app.aldune.sync.InviteException
import app.aldune.sync.SpaceInfo
import app.aldune.sync.SyncScope
import app.aldune.syncclient.ProfileCredentials
import app.aldune.syncclient.QrEncoder
import app.aldune.syncclient.isCleartextOutsideLan
import app.aldune.syncing.ConnectRequest
import app.aldune.syncing.ConnectResult
import app.aldune.syncing.SyncController
import java.security.SecureRandom
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/**
 * Holds the freshly created invitation (code + QR, which carry the profile key) across activity recreation (rotation, theme, language).
 * Kept only in memory, never in a Bundle or rememberSaveable; losing it would orphan the space just created on the server. The admin token
 * is deliberately NOT held here.
 */
internal class InviteViewModel : ViewModel() {
    var profileId: String? = null
    var invitation by mutableStateOf<String?>(null)

    /** The key code of a space invitation: shown apart from [invitation] (the link carries no key), so both are cleared together. */
    var keyCode by mutableStateOf<String?>(null)

    fun clear() { invitation = null; keyCode = null }
}

/** One piece of a space invitation (the link or the key code) with its own QR, copy and share buttons; the clipboard entry is marked sensitive. */
@Composable
private fun androidx.compose.foundation.layout.ColumnScope.InvitePiece(title: Int?, text: String, onCopied: () -> Unit) {
    val context = LocalContext.current
    val clipboard = LocalClipboard.current
    val scope = rememberCoroutineScope()
    if (title != null) Text(stringResource(title), style = MaterialTheme.typography.titleSmall, modifier = Modifier.semantics { heading() })
    Text(text, style = MaterialTheme.typography.bodySmall)
    QrCode(text, Modifier.align(Alignment.CenterHorizontally))
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        TextButton(onClick = {
            val clip = ClipData.newPlainText("Aldune", text)
            // Keeps the keyboard's clipboard preview and the system copy toast from showing the code (API 33+).
            if (Build.VERSION.SDK_INT >= 33) {
                clip.description.extras = PersistableBundle().apply { putBoolean(ClipDescription.EXTRA_IS_SENSITIVE, true) }
            }
            scope.launch { clipboard.setClipEntry(ClipEntry(clip)) }
            onCopied()
        }) { Text(stringResource(R.string.invite_copy)) }
        TextButton(onClick = {
            val send = Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, text)
            runCatching { context.startActivity(Intent.createChooser(send, null)) }
        }) { Text(stringResource(R.string.invite_share)) }
    }
}

/**
 * «Invitar a alguien» y «Personas de este servidor» (docs/SYNC.md → «Invitations»), del lado de quien aloja. Las dos cosas piden el token de
 * administrador del servidor: **no se guarda en ningún sitio** (ni en el perfil ni en el estado guardado), se escribe cada vez y vive solo
 * mientras el diálogo está abierto. Las llamadas son red: fuera del hilo de la interfaz.
 */
@Composable
internal fun InviteDialog(controller: SyncController, profile: SyncProfile, onDone: () -> Unit) {
    val scope = rememberCoroutineScope()
    val context = LocalContext.current
    val clipboard = LocalClipboard.current
    // Nada de esto es rememberSaveable a propósito: el token de administrador no debe pasar por el estado guardado.
    var admin by remember { mutableStateOf("") }
    var label by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<Int?>(null) }
    var notice by remember { mutableStateOf<Int?>(null) }
    val holder: InviteViewModel = viewModel()
    // An invitation belongs to the profile that created it; a stale one from another profile is never shown.
    if (holder.profileId != profile.id) { holder.profileId = profile.id; holder.clear() }
    var invitation by holder::invitation
    var people by remember { mutableStateOf<List<SpaceInfo>?>(null) }
    var revoking by remember { mutableStateOf<SpaceInfo?>(null) }
    val url = profile.url
    val shared = Invitations.isManagedSpaceTag((profile.scope as? SyncScope.Tag)?.tag)

    // While an invitation is on screen (it carries the profile key): no screenshots and no Recents thumbnail. Same pattern as the code field in
    // SyncUi: release builds only, and the flag is left alone if another screen already set it.
    val activity = LocalActivity.current
    val showingInvitation = invitation != null
    DisposableEffect(showingInvitation) {
        val window = activity?.window
        val debuggable = activity != null && activity.applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE != 0
        val added = showingInvitation && !debuggable && window != null &&
            window.attributes.flags and WindowManager.LayoutParams.FLAG_SECURE == 0
        if (added) window.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        onDispose { if (added) window.clearFlags(WindowManager.LayoutParams.FLAG_SECURE) }
    }
    // The admin token travels with every call here: over plain http outside the home network it needs the same explicit confirmation as the sync token.
    val needsHttpConfirm = isCleartextOutsideLan(url)
    var httpAccepted by remember { mutableStateOf(false) }
    val httpBlocked = needsHttpConfirm && !httpAccepted

    fun <T> call(work: suspend () -> T, done: (T) -> Unit) {
        if (admin.isBlank()) { error = R.string.invite_err_need_admin; return }
        busy = true; error = null; notice = null
        scope.launch {
            val result = withContext(Dispatchers.IO) { runCatching { work() } }
            busy = false
            result.onSuccess(done).onFailure { error = inviteErrorText((it as? InviteException)?.failure) }
        }
    }

    fun loadPeople(thenNotice: Int? = null) = call({ Invitations.listSpaces(url, admin) }) { people = it; notice = thenNotice }

    val title = when {
        people != null -> R.string.people_title
        else -> R.string.invite_create_title
    }
    AlertDialog(
        onDismissRequest = { if (!busy) { holder.clear(); onDone() } },
        title = { Text(stringResource(title), Modifier.semantics { heading() }) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                val text = invitation
                val list = people
                when {
                    text != null -> {
                        val keyCode = holder.keyCode
                        Text(stringResource(if (keyCode != null) R.string.space_invite_ready else R.string.invite_created_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        // A space invitation is two pieces (the link has no key in it); a plain invitation is one.
                        if (keyCode != null) {
                            InvitePiece(R.string.space_invite_link_title, text) { notice = R.string.invite_copied }
                            InvitePiece(R.string.space_invite_key_title, keyCode) { notice = R.string.invite_copied }
                        } else {
                            InvitePiece(null, text) { notice = R.string.invite_copied }
                        }
                        Text(stringResource(R.string.invite_scan_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        notice?.let { Text(stringResource(it), style = MaterialTheme.typography.bodySmall) }
                    }
                    list != null -> {
                        Text(stringResource(R.string.people_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        if (list.isEmpty()) Text(stringResource(R.string.people_empty))
                        list.forEach { space ->
                            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                                Column(Modifier.weight(1f)) {
                                    Text(space.label?.takeIf { it.isNotBlank() } ?: stringResource(R.string.people_unnamed))
                                    Text(
                                        stringResource(R.string.people_joined, joinedDate(space)),
                                        style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
                                    )
                                }
                                TextButton(enabled = !busy, onClick = { revoking = space }) {
                                    Text(stringResource(R.string.people_revoke), color = MaterialTheme.colorScheme.error)
                                }
                            }
                        }
                        notice?.let { Text(stringResource(it), style = MaterialTheme.typography.bodySmall) }
                    }
                    else -> {
                        Text(stringResource(R.string.invite_create_hint), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        OutlinedTextField(
                            value = admin, onValueChange = { admin = it; error = null }, modifier = Modifier.fillMaxWidth(), singleLine = true,
                            label = { Text(stringResource(R.string.invite_admin_token)) }, visualTransformation = PasswordVisualTransformation(),
                            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password),
                        )
                        OutlinedTextField(
                            value = label, onValueChange = { label = it.take(60) }, modifier = Modifier.fillMaxWidth(), singleLine = true,
                            label = { Text(stringResource(R.string.invite_label_label)) },
                        )
                        if (needsHttpConfirm) {
                            Row(
                    Modifier.fillMaxWidth().toggleable(value = httpAccepted, role = Role.Checkbox, onValueChange = { httpAccepted = it }),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    Checkbox(checked = httpAccepted, onCheckedChange = null)
                    Text(stringResource(R.string.sync_http_public_confirm), Modifier.padding(start = 12.dp, top = 8.dp, bottom = 8.dp), style = MaterialTheme.typography.bodySmall)
                }
                        }
                        TextButton(enabled = !busy && !httpBlocked, onClick = { loadPeople() }) { Text(stringResource(R.string.people_button)) }
                    }
                }
                error?.let { Text(stringResource(it), color = MaterialTheme.colorScheme.error) }
            }
        },
        confirmButton = {
            if (invitation == null && people == null) {
                TextButton(enabled = !busy && !httpBlocked, onClick = {
                    call({
                        if (shared) controller.inviteToSpace(profile.id, admin, label).let { it.link to it.keyCode }
                        else Invitations.create(url, admin, label) to null
                    }) { holder.invitation = it.first; holder.keyCode = it.second }
                }) {
                    Text(stringResource(R.string.invite_create_action))
                }
            } else {
                TextButton(onClick = { holder.clear(); people = null; notice = null }) { Text(stringResource(R.string.scan_qr_back)) }
            }
        },
        dismissButton = { TextButton(enabled = !busy, onClick = { holder.clear(); onDone() }) { Text(stringResource(R.string.done)) } },
    )

    revoking?.let { space ->
        val who = space.label?.takeIf { it.isNotBlank() } ?: stringResource(R.string.people_unnamed)
        AlertDialog(
            onDismissRequest = { revoking = null },
            title = { Text(stringResource(R.string.people_revoke_title), Modifier.semantics { heading() }) },
            text = { Text(stringResource(R.string.people_revoke_body, who)) },
            confirmButton = {
                TextButton(onClick = {
                    revoking = null
                    call({ Invitations.revokeSpace(url, admin, space.name) }) { loadPeople(R.string.people_revoked) }
                }) { Text(stringResource(R.string.people_revoke), color = MaterialTheme.colorScheme.error) }
            },
            dismissButton = { TextButton(onClick = { revoking = null }) { Text(stringResource(R.string.cancel)) } },
        )
    }
}

@Composable
internal fun CreateSpaceDialog(controller: SyncController, initialUrl: String, onDone: () -> Unit) {
    val scope = rememberCoroutineScope()
    var url by remember { mutableStateOf(initialUrl) }
    var name by remember { mutableStateOf("") }
    var admin by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<Int?>(null) }
    var httpAccepted by remember(url) { mutableStateOf(false) }
    val requiresConfirmation = isCleartextOutsideLan(url)
    AlertDialog(
        onDismissRequest = { if (!busy) onDone() },
        title = { Text(stringResource(R.string.space_create)) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(name, { name = it.take(60) }, label = { Text(stringResource(R.string.space_name)) }, singleLine = true, enabled = !busy)
                OutlinedTextField(url, { url = it }, label = { Text(stringResource(R.string.sync_url_label)) }, singleLine = true, enabled = !busy)
                OutlinedTextField(admin, { admin = it }, label = { Text(stringResource(R.string.invite_admin_token)) },
                    singleLine = true, enabled = !busy, visualTransformation = PasswordVisualTransformation(),
                    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password))
                if (requiresConfirmation) {
                    Row(Modifier.toggleable(httpAccepted, enabled = !busy, role = Role.Checkbox, onValueChange = { httpAccepted = it }),
                        verticalAlignment = Alignment.CenterVertically) {
                        Checkbox(httpAccepted, onCheckedChange = null)
                        Text(stringResource(R.string.sync_http_public_confirm))
                    }
                }
                error?.let { Text(stringResource(it), color = MaterialTheme.colorScheme.error) }
            }
        },
        confirmButton = {
            TextButton(enabled = !busy && name.isNotBlank() && url.isNotBlank() && admin.isNotBlank() && (!requiresConfirmation || httpAccepted),
                onClick = {
                    val origin = Invitations.spaceOrigin(url)
                    if (origin == null) {
                        error = R.string.sync_cred_url_invalid
                        return@TextButton
                    }
                    busy = true
                    error = null
                    scope.launch {
                        try {
                            val label = name.trim()
                            val token = withContext(Dispatchers.IO) {
                                val invitation = Invitations.create(origin, admin, label)
                                Invitations.redeem(checkNotNull(Invitations.parse(invitation)))
                            }
                            val key = ByteArray(32).also { SecureRandom().nextBytes(it) }
                            try {
                                val tag = withContext(Dispatchers.IO) {
                                    Invitations.managedSpaceTag(Invitations.currentSpace(origin, token))
                                        ?: throw InviteException(app.aldune.sync.InviteFailure.NOT_SUPPORTED)
                                }
                                val share = SyncShareCodeData(key, ProfileCodes.SCOPE_TAG, emptyList(), tag = tag, profileName = label)
                                val result = controller.connect(ConnectRequest(share, SyncTransportKind.SERVER, origin, ProfileCredentials.Token(token)))
                                if (result == ConnectResult.Connected) onDone()
                                else error = R.string.invite_err_server
                            } finally {
                                key.fill(0)
                            }
                        } catch (e: InviteException) {
                            error = inviteErrorText(e.failure)
                        } finally {
                            busy = false
                        }
                    }
                }) { Text(stringResource(R.string.invite_create_action)) }
        },
        dismissButton = { TextButton(enabled = !busy, onClick = onDone) { Text(stringResource(R.string.cancel)) } },
    )
}

@Composable
private fun joinedDate(space: SpaceInfo): String =
    DateUtils.formatDateTime(LocalContext.current, space.createdAt.toEpochMilli(), DateUtils.FORMAT_SHOW_DATE or DateUtils.FORMAT_SHOW_YEAR or DateUtils.FORMAT_ABBREV_MONTH)

/** El QR sobre blanco con su zona de silencio de 4 módulos: es lo que necesita un lector aunque la interfaz esté en modo oscuro. */
@Composable
private fun QrCode(text: String, modifier: Modifier = Modifier) {
    val modules = remember(text) { QrEncoder.modules(text) }
    Canvas(modifier.size(220.dp)) {
        drawRect(Color.White)
        val cell = size.width / (modules.size + 8)
        for (y in modules.indices) for (x in modules.indices) {
            if (modules[y][x]) drawRect(Color.Black, Offset((x + 4) * cell, (y + 4) * cell), Size(cell + 0.5f, cell + 0.5f))
        }
    }
}
