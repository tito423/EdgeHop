package app.edgehop

import android.accessibilityservice.AccessibilityService
import android.content.ClipboardManager
import android.content.Context
import android.content.res.Configuration
import android.graphics.Point
import android.os.Handler
import android.os.Looper
import android.view.WindowManager
import android.view.accessibility.AccessibilityEvent

/**
 * The phone side of EdgeHop. Accessibility is the only non-root way for an app to show a
 * system-wide pointer, inject touches (gestures) and type into other apps.
 */
class EdgeHopService : AccessibilityService(), InputSink {
    private val main = Handler(Looper.getMainLooper())
    private lateinit var overlay: CursorOverlay
    private lateinit var gestures: Gestures
    private lateinit var keys: Keys
    private val lock = Any()

    // cursor state (guarded by lock; written from the network thread)
    private var x = 0f
    private var y = 0f
    private var w = 1080
    private var h = 1920
    private var leftDown = false
    private var active = false
    @Volatile private var renderPending = false

    private val render = Runnable {
        renderPending = false
        val (cx, cy) = synchronized(lock) { x to y }
        overlay.moveTo(cx, cy)
        if (leftDown) gestures.move(cx, cy)
    }

    private val clipListener = ClipboardManager.OnPrimaryClipChangedListener {
        try {
            val cm = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
            val text = cm.primaryClip?.takeIf { it.itemCount > 0 }?.getItemAt(0)?.coerceToText(this)?.toString()
            if (!text.isNullOrEmpty()) Engine.shareClipboard(text)
        } catch (_: Exception) { /* background clipboard access is restricted on Android 10+ */ }
    }

    override fun onServiceConnected() {
        super.onServiceConnected()
        Engine.init(this)
        overlay = CursorOverlay(this)
        gestures = Gestures(this)
        keys = Keys(this) { notches -> synchronized(lock) { gestures.scroll(x, y, notches * 120, 0) } }
        updateScreen()
        Engine.sink = this
        Engine.start()
        (getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager).addPrimaryClipChangedListener(clipListener)
    }

    override fun onUnbind(intent: android.content.Intent?): Boolean {
        shutdown()
        return super.onUnbind(intent)
    }

    override fun onDestroy() {
        shutdown()
        super.onDestroy()
    }

    private fun shutdown() {
        if (Engine.sink === this) Engine.sink = null
        if (::overlay.isInitialized) overlay.hide()
        try { (getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager).removePrimaryClipChangedListener(clipListener) } catch (_: Exception) {}
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        updateScreen()
    }

    @Suppress("DEPRECATION")
    private fun updateScreen() {
        val p = Point()
        (getSystemService(Context.WINDOW_SERVICE) as WindowManager).defaultDisplay.getRealSize(p)
        synchronized(lock) {
            w = p.x; h = p.y
            x = x.coerceIn(0f, w - 1f); y = y.coerceIn(0f, h - 1f)
        }
        gestures.screenW = p.x
        gestures.screenH = p.y
    }

    override fun onAccessibilityEvent(event: AccessibilityEvent?) {}
    override fun onInterrupt() {}

    // ------------------------------------------------------------------ InputSink (network thread)

    override fun onEnter(edge: Int, pos: Int) {
        synchronized(lock) {
            val f = pos / 65535f
            when (edge) {
                Edge.LEFT -> { x = 0f; y = f * (h - 1) }
                Edge.RIGHT -> { x = w - 1f; y = f * (h - 1) }
                Edge.TOP -> { x = f * (w - 1); y = 0f }
                Edge.BOTTOM -> { x = f * (w - 1); y = h - 1f }
                else -> { x = w / 2f; y = h / 2f }
            }
            active = true
        }
        main.post {
            overlay.show()
            overlay.setPressed(false)
            render.run()
            if (Engine.vibrateOnEnter) buzz()
        }
    }

    @Suppress("DEPRECATION")
    private fun buzz() {
        try {
            val v = if (android.os.Build.VERSION.SDK_INT >= 31)
                (getSystemService(Context.VIBRATOR_MANAGER_SERVICE) as android.os.VibratorManager).defaultVibrator
            else getSystemService(Context.VIBRATOR_SERVICE) as android.os.Vibrator
            if (android.os.Build.VERSION.SDK_INT >= 26) v.vibrate(android.os.VibrationEffect.createOneShot(18, 120))
            else v.vibrate(18)
        } catch (_: Exception) {}
    }

    override fun onMove(dx: Int, dy: Int) {
        val speed = Engine.cursorSpeed
        var exit = Edge.NONE
        var pos = 0
        synchronized(lock) {
            if (!active) return
            val nx = x + dx * speed
            val ny = y + dy * speed
            if (!leftDown) {
                exit = when {
                    nx < 0f -> Edge.LEFT
                    nx > w - 1f -> Edge.RIGHT
                    ny < 0f -> Edge.TOP
                    ny > h - 1f -> Edge.BOTTOM
                    else -> Edge.NONE
                }
                if (exit != Edge.NONE) {
                    pos = if (exit == Edge.LEFT || exit == Edge.RIGHT) (y / (h - 1) * 65535).toInt() else (x / (w - 1) * 65535).toInt()
                }
            }
            x = nx.coerceIn(0f, w - 1f)
            y = ny.coerceIn(0f, h - 1f)
        }
        if (exit != Edge.NONE && Engine.tryLeave(exit, pos.coerceIn(0, 65535))) {
            synchronized(lock) { active = false }
            main.post { overlay.hide() }
            return
        }
        if (!renderPending) {
            renderPending = true
            main.post(render)
        }
    }

    override fun onButton(button: Int, down: Boolean) {
        main.post {
            val (cx, cy) = synchronized(lock) { x to y }
            when (button) {
                1 -> {
                    synchronized(lock) { leftDown = down }
                    overlay.setPressed(down)
                    if (down) gestures.down(cx, cy) else gestures.up(cx, cy)
                }
                2 -> if (down) performGlobalAction(GLOBAL_ACTION_BACK)
                3 -> if (down) performGlobalAction(GLOBAL_ACTION_HOME)
                4 -> if (down) performGlobalAction(GLOBAL_ACTION_BACK)
                5 -> if (down) performGlobalAction(GLOBAL_ACTION_RECENTS)
            }
        }
    }

    override fun onWheel(v: Int, h: Int) {
        main.post {
            val (cx, cy) = synchronized(lock) { x to y }
            gestures.scroll(cx, cy, v, h)
        }
    }

    override fun onKey(vk: Int, up: Boolean, mods: Int, text: String) {
        main.post { keys.handle(vk, up, mods, text) }
    }

    override fun onRelease() {
        synchronized(lock) { active = false }
        main.post {
            if (leftDown) {
                val (cx, cy) = synchronized(lock) { leftDown = false; x to y }
                gestures.up(cx, cy)
            }
            overlay.hide()
        }
    }
}
