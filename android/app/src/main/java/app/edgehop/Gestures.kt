package app.edgehop

import android.accessibilityservice.AccessibilityService
import android.accessibilityservice.GestureDescription
import android.graphics.Path
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.os.SystemClock
import android.annotation.TargetApi
import kotlin.math.abs
import kotlin.math.hypot

/**
 * Turns mouse buttons and wheel into touch gestures.
 *
 * Android 8+: a "live" stroke is started on button-down and continued every few ms, so drags,
 * long-presses and drag-and-drop behave exactly like a finger. Android 7 (or if the system
 * cancels a live stroke): the press is recorded and replayed as one gesture on button-up.
 * All methods must be called on the main thread.
 */
class Gestures(private val svc: AccessibilityService) {
    private val main = Handler(Looper.getMainLooper())
    private var liveSupported = Build.VERSION.SDK_INT >= 26

    // recorded mode
    private var downTime = 0L
    private val pts = ArrayList<FloatArray>()
    private var pressed = false
    private var live: Any? = null // LiveStroke on API 26+

    // wheel
    private var scrolling = false
    private var pendV = 0
    private var pendH = 0
    private var lastX = 0f
    private var lastY = 0f

    var screenW = 1080
    var screenH = 1920

    fun down(x: Float, y: Float) {
        if (pressed) return
        pressed = true
        downTime = SystemClock.uptimeMillis()
        pts.clear()
        pts += floatArrayOf(x, y)
        if (liveSupported) live = LiveStroke(x, y)
    }

    fun move(x: Float, y: Float) {
        if (!pressed) return
        val last = pts.last()
        if (abs(last[0] - x) < 0.5f && abs(last[1] - y) < 0.5f) return
        pts += floatArrayOf(x, y)
        if (Build.VERSION.SDK_INT >= 26) (live as? LiveStroke)?.moveTo(x, y)
    }

    fun up(x: Float, y: Float) {
        if (!pressed) return
        move(x, y)
        pressed = false
        val held = SystemClock.uptimeMillis() - downTime
        if (Build.VERSION.SDK_INT >= 26 && live is LiveStroke) {
            (live as LiveStroke).end()
            live = null
            return
        }
        replay(held)
    }

    private fun replay(held: Long) {
        val first = pts.first()
        val travelled = pts.maxOf { hypot(it[0] - first[0], it[1] - first[1]) }
        val path = Path().apply { moveTo(first[0], first[1]) }
        val duration: Long
        if (travelled < 12f) {
            duration = if (held >= 450) held.coerceAtMost(3000) else 40
        } else {
            for (i in 1 until pts.size) path.lineTo(pts[i][0], pts[i][1])
            duration = held.coerceIn(80, 8000)
        }
        dispatch(GestureDescription.StrokeDescription(path, 0, duration), null)
    }

    fun scroll(x: Float, y: Float, wheelV: Int, wheelH: Int) {
        if (pressed) return
        val k = Engine.scrollSpeed.coerceIn(0.25f, 4f) * (if (Engine.naturalScroll) -1f else 1f)
        pendV += (wheelV * k).toInt()
        pendH += (wheelH * k).toInt()
        lastX = x
        lastY = y
        if (!scrolling) pumpScroll()
    }

    private fun pumpScroll() {
        if (pendV == 0 && pendH == 0) return
        val notchV = pendV / 120f
        val notchH = pendH / 120f
        pendV = 0; pendH = 0
        // Keep the finger away from the screen edges (system back / notification gestures).
        val sx = lastX.coerceIn(screenW * 0.15f, screenW * 0.85f)
        val sy = lastY.coerceIn(screenH * 0.25f, screenH * 0.75f)
        // Wheel up (positive) shows earlier content: the finger moves down.
        val dy = (notchV * screenH * 0.10f).coerceIn(-screenH * 0.55f, screenH * 0.55f)
        val dx = (-notchH * screenW * 0.15f).coerceIn(-screenW * 0.6f, screenW * 0.6f)
        val ey = (sy + dy).coerceIn(screenH * 0.08f, screenH * 0.92f)
        val ex = (sx + dx).coerceIn(screenW * 0.05f, screenW * 0.95f)
        val path = Path().apply { moveTo(sx, sy); lineTo(ex, ey) }
        val dist = hypot(ex - sx, ey - sy)
        scrolling = true
        // Slow enough to scroll precisely without a big fling.
        dispatch(GestureDescription.StrokeDescription(path, 0, (120 + dist / 3f).toLong().coerceAtMost(600))) {
            scrolling = false
            pumpScroll()
        }
    }

    fun tap(x: Float, y: Float) {
        dispatch(GestureDescription.StrokeDescription(Path().apply { moveTo(x, y) }, 0, 40), null)
    }

    private fun dispatch(stroke: GestureDescription.StrokeDescription, done: ((Boolean) -> Unit)?) {
        val g = GestureDescription.Builder().addStroke(stroke).build()
        val ok = svc.dispatchGesture(g, object : AccessibilityService.GestureResultCallback() {
            override fun onCompleted(d: GestureDescription?) { done?.invoke(true) }
            override fun onCancelled(d: GestureDescription?) { done?.invoke(false) }
        }, main)
        if (!ok) done?.invoke(false)
    }

    @TargetApi(26)
    private inner class LiveStroke(x: Float, y: Float) {
        private var stroke: GestureDescription.StrokeDescription
        private var inFlight = false
        private var ending = false
        private var finished = false
        private var lx = x
        private var ly = y
        private var tx = x
        private var ty = y

        init {
            stroke = GestureDescription.StrokeDescription(Path().apply { moveTo(x, y) }, 0, 1, true)
            send()
        }

        fun moveTo(x: Float, y: Float) { tx = x; ty = y; pump() }

        fun end() { ending = true; pump() }

        private fun pump() {
            if (inFlight || finished) return
            if (tx != lx || ty != ly) {
                val p = Path().apply { moveTo(lx, ly); lineTo(tx, ty) }
                stroke = stroke.continueStroke(p, 0, SEGMENT_MS, !ending)
                lx = tx; ly = ty
                if (ending) finished = true
                send()
            } else if (ending) {
                stroke = stroke.continueStroke(Path().apply { moveTo(lx, ly) }, 0, 1, false)
                finished = true
                send()
            }
        }

        private fun send() {
            inFlight = true
            dispatch(stroke) { ok ->
                inFlight = false
                if (!ok && !finished) {
                    // The system dropped the live stroke: replay what we have and stop using live mode.
                    finished = true
                    liveSupported = false
                    if (!pressed) replay(SystemClock.uptimeMillis() - downTime)
                } else {
                    pump()
                }
            }
        }
    }

    companion object {
        private const val SEGMENT_MS = 8L
    }
}
