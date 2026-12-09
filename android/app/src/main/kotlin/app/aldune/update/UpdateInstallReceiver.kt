package app.aldune.update

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.pm.PackageInstaller
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow

/** What the system installer said, for the screen: set by [UpdateInstallReceiver]. A successful install replaces the process, so only failures show. */
object UpdateInstallResult {
    /** The last [PackageInstaller] status code the system sent (`null` until one arrives). */
    private val _status = MutableStateFlow<Int?>(null)
    val status: StateFlow<Int?> = _status
    fun report(status: Int) { _status.value = status }
    fun clear() { _status.value = null }
}

class UpdateInstallReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        when (intent.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE)) {
            // The system asks the person to confirm (first time, or an Android that always asks): show its dialog.
            PackageInstaller.STATUS_PENDING_USER_ACTION -> {
                @Suppress("DEPRECATION")
                val confirm = if (android.os.Build.VERSION.SDK_INT >= 33) intent.getParcelableExtra(Intent.EXTRA_INTENT, Intent::class.java)
                else intent.getParcelableExtra<Intent>(Intent.EXTRA_INTENT)
                if (confirm != null) context.startActivity(confirm.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
            }
            else -> UpdateInstallResult.report(intent.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE))
        }
    }
}
