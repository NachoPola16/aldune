package app.aldune.ui

import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LifecycleEventEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.aldune.R
import app.aldune.text.AndroidReleaseUpdate
import app.aldune.update.ApkUpdater
import app.aldune.update.UpdateFailure

/**
 * The two pop-ups of an in-app update: the one that explains why Android asks for «Install unknown apps» (and carries on when the person
 * comes back with it granted), and the one that says why an update did not install, with the release page as the way out.
 */
@Composable
fun UpdateInstallDialogs(viewModel: NotesViewModel) {
    val context = LocalContext.current
    val state by viewModel.installState.collectAsStateWithLifecycle()
    LifecycleEventEffect(Lifecycle.Event.ON_RESUME) { viewModel.resumeUpdateAfterPermission() }
    when (val s = state) {
        NotesViewModel.UpdateInstallState.NeedsPermission -> AlertDialog(
            onDismissRequest = viewModel::clearUpdateState,
            title = { Text(stringResource(R.string.update_permission_title), Modifier.semantics { heading() }) },
            text = { Text(stringResource(R.string.update_permission_body)) },
            confirmButton = { TextButton(onClick = { context.startActivity(ApkUpdater.permissionIntent(context)) }) { Text(stringResource(R.string.update_permission_open)) } },
            dismissButton = { TextButton(onClick = viewModel::clearUpdateState) { Text(stringResource(R.string.update_dismiss)) } },
        )
        is NotesViewModel.UpdateInstallState.Failed -> AlertDialog(
            onDismissRequest = viewModel::clearUpdateState,
            title = { Text(stringResource(R.string.update_failed_title), Modifier.semantics { heading() }) },
            text = { Text(stringResource(failureText(s.reason))) },
            confirmButton = {
                TextButton(onClick = {
                    viewModel.update.value?.let { found ->
                        context.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse(AndroidReleaseUpdate.PAGE + found.tag)))
                    }
                    viewModel.clearUpdateState()
                }) { Text(stringResource(R.string.update_open)) }
            },
            dismissButton = { TextButton(onClick = viewModel::clearUpdateState) { Text(stringResource(R.string.update_dismiss)) } },
        )
        else -> Unit
    }
}

private fun failureText(reason: UpdateFailure): Int = when (reason) {
    UpdateFailure.NoChecksum -> R.string.update_failed_nochecksum
    UpdateFailure.Download, UpdateFailure.TooBig -> R.string.update_failed_download
    UpdateFailure.BadChecksum, UpdateFailure.NotAnApk -> R.string.update_failed_checksum
    UpdateFailure.WrongPackage, UpdateFailure.WrongSigner -> R.string.update_failed_signer
    UpdateFailure.NotNewer -> R.string.update_failed_notnewer
    UpdateFailure.Install -> R.string.update_failed_install
}
