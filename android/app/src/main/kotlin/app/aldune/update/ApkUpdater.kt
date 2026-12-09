package app.aldune.update

import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.content.pm.PackageInfo
import android.content.pm.PackageInstaller
import android.content.pm.PackageManager
import android.os.Build
import app.aldune.R
import app.aldune.text.AndroidReleaseUpdate
import app.aldune.text.ApkTrust
import java.io.File
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL
import java.security.MessageDigest

/** Why an update did not install. The screen turns each into its own message. */
enum class UpdateFailure { NoChecksum, Download, TooBig, BadChecksum, NotAnApk, WrongPackage, NotNewer, WrongSigner, Install }

class UpdateException(val reason: UpdateFailure, cause: Throwable? = null) : Exception(reason.name, cause)

/**
 * Updating Aldune from inside the app: downloads the APK of the release, checks it and hands it to the system installer. Android itself
 * only accepts an update signed with the installed certificate; the checks here (GitHub's SHA-256 of the file, our own package and
 * certificate, a newer versionCode) fail earlier and say why. Design: `docs/specs/2026-12-09-android-in-app-update-design.md`.
 */
object ApkUpdater {
    private const val MAX_BYTES = 64L * 1024 * 1024
    const val ACTION_RESULT = "app.aldune.update.RESULT"

    /** Debug builds and forks are signed with another key: they keep opening the release page. */
    fun canSelfUpdate(context: Context): Boolean = runCatching {
        val certs = certsOf(packageInfo(context.packageManager, context.packageName, signatures = true))
        certs.isNotEmpty() && certs.all { it == ApkTrust.PINNED_CERT_SHA256 }
    }.getOrDefault(false)

    /** Settings → Install unknown apps → Aldune: asked for the first time an update is installed. */
    fun canInstall(context: Context): Boolean = context.packageManager.canRequestPackageInstalls()

    fun permissionIntent(context: Context): Intent =
        Intent(android.provider.Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, android.net.Uri.parse("package:${context.packageName}"))

    /**
     * Downloads the APK of [update] to the app's cache and checks it. Returns the verified file; throws [UpdateException] (and leaves
     * nothing behind) if any check fails. Blocking: call it off the main thread. [onProgress] gets 0..100.
     */
    fun downloadAndVerify(context: Context, update: AndroidReleaseUpdate.Update, onProgress: (Int) -> Unit): File {
        val expected = update.apkSha256 ?: throw UpdateException(UpdateFailure.NoChecksum)
        val folder = File(context.cacheDir, "updates").apply { deleteRecursively(); mkdirs() }
        val file = File(folder, "aldune-${update.version}.apk")
        try {
            download(context, update, expected, file, onProgress)
            verifyApk(context, file)
            expectedHash[file.path] = expected
            return file
        } catch (e: Throwable) {
            file.delete()
            throw e
        }
    }

    private fun download(context: Context, update: AndroidReleaseUpdate.Update, expected: String, file: File, onProgress: (Int) -> Unit) {
        val base = testBase(context)
        val url = if (base.isEmpty()) AndroidReleaseUpdate.apkUrl(update) else base + "/aldune-${update.version}.apk"
        // Only https (the release build never reads the test base), and a redirect must stay on https as well.
        if (base.isEmpty() && !url.startsWith("https://")) throw UpdateException(UpdateFailure.Download)
        val limit = minOf(MAX_BYTES, update.apkSize ?: MAX_BYTES)
        var connection = open(url)
        try {
            var hops = 0
            while (connection.responseCode in 301..308 && hops++ < 5) {
                val next = connection.getHeaderField("Location") ?: throw UpdateException(UpdateFailure.Download)
                val target = URL(URL(connection.url.toString()), next).toString()
                if (base.isEmpty() && !target.startsWith("https://")) throw UpdateException(UpdateFailure.Download)
                connection.disconnect()
                connection = open(target)
            }
            if (connection.responseCode != 200) throw UpdateException(UpdateFailure.Download)
            val total = connection.contentLengthLong.takeIf { it > 0 } ?: update.apkSize ?: -1L
            if (total > limit) throw UpdateException(UpdateFailure.TooBig)
            val digest = MessageDigest.getInstance("SHA-256")
            var read = 0L
            var lastPercent = -1
            connection.inputStream.use { input ->
                file.outputStream().use { output ->
                    val buffer = ByteArray(64 * 1024)
                    while (true) {
                        val n = input.read(buffer)
                        if (n < 0) break
                        read += n
                        if (read > limit) throw UpdateException(UpdateFailure.TooBig)
                        digest.update(buffer, 0, n)
                        output.write(buffer, 0, n)
                        if (total > 0) {
                            val percent = (read * 100 / total).toInt().coerceIn(0, 100)
                            if (percent != lastPercent) { lastPercent = percent; onProgress(percent) }
                        }
                    }
                }
            }
            if (update.apkSize != null && read != update.apkSize) throw UpdateException(UpdateFailure.Download)
            val actual = digest.digest().joinToString("") { "%02x".format(it) }
            if (actual != expected) throw UpdateException(UpdateFailure.BadChecksum)
        } catch (e: IOException) {
            throw UpdateException(UpdateFailure.Download, e)
        } finally {
            connection.disconnect()
        }
    }

    private fun open(url: String): HttpURLConnection = (URL(url).openConnection() as HttpURLConnection).apply {
        connectTimeout = 10_000
        readTimeout = 20_000
        instanceFollowRedirects = false
        setRequestProperty("User-Agent", "Aldune-Android")
    }

    private fun verifyApk(context: Context, file: File) {
        val pm = context.packageManager
        val info = runCatching { archiveInfo(pm, file.path) }.getOrNull() ?: throw UpdateException(UpdateFailure.NotAnApk)
        val current = packageInfo(pm, context.packageName, signatures = false)
        val verdict = ApkTrust.check(
            packageName = info.packageName ?: "", versionCode = versionCodeOf(info), certSha256s = certsOf(info),
            expectedPackage = context.packageName, currentVersionCode = versionCodeOf(current),
        )
        when (verdict) {
            ApkTrust.Verdict.Ok -> Unit
            ApkTrust.Verdict.WrongPackage -> throw UpdateException(UpdateFailure.WrongPackage)
            ApkTrust.Verdict.NotNewer -> throw UpdateException(UpdateFailure.NotNewer)
            ApkTrust.Verdict.WrongSigner -> throw UpdateException(UpdateFailure.WrongSigner)
        }
    }

    // The checksum each verified file must still have when it is copied into the installer session (see [install]).
    private val expectedHash = java.util.concurrent.ConcurrentHashMap<String, String>()

    /** Hands the verified [file] to the system installer; the result arrives at [UpdateInstallReceiver]. */
    fun install(context: Context, file: File) {
        val expected = expectedHash.remove(file.path) ?: throw UpdateException(UpdateFailure.Install)
        val installer = context.packageManager.packageInstaller
        val params = PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL).apply {
            setAppPackageName(context.packageName)
            if (Build.VERSION.SDK_INT >= 31) setRequireUserAction(PackageInstaller.SessionParams.USER_ACTION_NOT_REQUIRED)
        }
        val id = try { installer.createSession(params) } catch (e: IOException) { throw UpdateException(UpdateFailure.Install, e) }
        try {
            installer.openSession(id).use { session ->
                // Hashed again while it is copied: the file is checked once at download and must not have changed on its way to the installer.
                val digest = MessageDigest.getInstance("SHA-256")
                file.inputStream().use { input ->
                    session.openWrite("aldune.apk", 0, file.length()).use { out ->
                        val buffer = ByteArray(64 * 1024)
                        while (true) {
                            val n = input.read(buffer)
                            if (n < 0) break
                            digest.update(buffer, 0, n)
                            out.write(buffer, 0, n)
                        }
                        session.fsync(out)
                    }
                }
                if (digest.digest().joinToString("") { "%02x".format(it) } != expected) throw UpdateException(UpdateFailure.BadChecksum)
                val intent = Intent(context, UpdateInstallReceiver::class.java).setAction(ACTION_RESULT).setPackage(context.packageName)
                // MUTABLE: the system adds the status extras to this intent.
                val pending = PendingIntent.getBroadcast(context, id, intent, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_MUTABLE)
                session.commit(pending.intentSender)
            }
        } catch (e: UpdateException) {
            runCatching { installer.abandonSession(id) }
            throw e
        } catch (e: Exception) {
            runCatching { installer.abandonSession(id) }
            throw UpdateException(UpdateFailure.Install, e)
        }
    }

    /** Debug/test builds only: a local server to download from (`-PupdateTestBase`); empty in every build that is published. */
    internal fun testBase(context: Context): String = context.getString(R.string.update_test_base)

    /** Same, for the list of releases. */
    fun testApi(context: Context): String = context.getString(R.string.update_test_api)

    @Suppress("DEPRECATION")
    private fun packageInfo(pm: PackageManager, name: String, signatures: Boolean): PackageInfo =
        if (Build.VERSION.SDK_INT >= 28) pm.getPackageInfo(name, if (signatures) PackageManager.GET_SIGNING_CERTIFICATES else 0)
        else pm.getPackageInfo(name, if (signatures) PackageManager.GET_SIGNATURES else 0)

    @Suppress("DEPRECATION")
    private fun archiveInfo(pm: PackageManager, path: String): PackageInfo? =
        if (Build.VERSION.SDK_INT >= 28) pm.getPackageArchiveInfo(path, PackageManager.GET_SIGNING_CERTIFICATES)
        else pm.getPackageArchiveInfo(path, PackageManager.GET_SIGNATURES)

    @Suppress("DEPRECATION")
    private fun versionCodeOf(info: PackageInfo): Long = if (Build.VERSION.SDK_INT >= 28) info.longVersionCode else info.versionCode.toLong()

    @Suppress("DEPRECATION")
    private fun certsOf(info: PackageInfo): List<String> {
        val signatures = if (Build.VERSION.SDK_INT >= 28) info.signingInfo?.apkContentsSigners else info.signatures
        return signatures.orEmpty().map { s -> MessageDigest.getInstance("SHA-256").digest(s.toByteArray()).joinToString("") { "%02x".format(it) } }
    }
}
