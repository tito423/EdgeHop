package app.edgehop

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder

/**
 * Lightweight silent foreground service so Android / MIUI / HyperOS does not freeze EdgeHop's
 * LAN sockets when the screen dims or the user switches apps.
 */
class KeepAliveService : Service() {
    companion object {
        private const val CHANNEL_ID = "edgehop_link"
        private const val NOTIF_ID = 47801

        fun ensureRunning(context: Context) {
            try {
                val intent = Intent(context, KeepAliveService::class.java)
                if (Build.VERSION.SDK_INT >= 26) context.startForegroundService(intent)
                else context.startService(intent)
            } catch (_: Exception) {
                // Best-effort: on Android 12+ background starts without foreground exemption may be deferred.
            }
        }
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        ensureChannel()
        val openIntent = PendingIntent.getActivity(
            this,
            0,
            Intent(this, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT,
        )
        val builder = if (Build.VERSION.SDK_INT >= 26) Notification.Builder(this, CHANNEL_ID)
        else @Suppress("DEPRECATION") Notification.Builder(this)
        val notif = builder
            .setContentTitle("EdgeHop")
            .setContentText("متصل بالشبكة المحلية وجاهز للتحكم")
            .setSmallIcon(R.drawable.ic_launcher)
            .setOngoing(true)
            .setContentIntent(openIntent)
            .build()
        try {
            if (Build.VERSION.SDK_INT >= 29) {
                startForeground(NOTIF_ID, notif, ServiceInfo.FOREGROUND_SERVICE_TYPE_CONNECTED_DEVICE)
            } else {
                startForeground(NOTIF_ID, notif)
            }
        } catch (_: Exception) {
            // Fallback if connectedDevice type is not permitted in an unusual ROM state.
            try { startForeground(NOTIF_ID, notif) } catch (_: Exception) {}
        }
        return START_STICKY
    }

    private fun ensureChannel() {
        if (Build.VERSION.SDK_INT < 26) return
        val nm = getSystemService(Context.NOTIFICATION_SERVICE) as NotificationManager
        if (nm.getNotificationChannel(CHANNEL_ID) != null) return
        val ch = NotificationChannel(CHANNEL_ID, "EdgeHop Connection", NotificationManager.IMPORTANCE_MIN).apply {
            setShowBadge(false)
            description = "Keeps the local mouse & keyboard link active without disconnects"
        }
        nm.createNotificationChannel(ch)
    }

    override fun onBind(intent: Intent?): IBinder? = null
}
