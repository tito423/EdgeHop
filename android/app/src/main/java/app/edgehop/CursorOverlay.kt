package app.edgehop

import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Path
import android.graphics.PixelFormat
import android.os.Build
import android.view.Gravity
import android.view.View
import android.view.WindowManager
import android.widget.FrameLayout

/**
 * Full-screen, untouchable accessibility overlay with a small arrow inside it. Moving the
 * arrow only changes its translation (a render-thread property), which is far cheaper than
 * relayouting a window for every mouse event.
 */
class CursorOverlay(private val context: Context) {
    private val wm = context.getSystemService(Context.WINDOW_SERVICE) as WindowManager
    private val density = context.resources.displayMetrics.density
    private val arrow = ArrowView(context)
    private val root = FrameLayout(context).apply {
        addView(arrow, FrameLayout.LayoutParams((22 * density).toInt(), (30 * density).toInt()))
    }
    private var attached = false
    private val origin = IntArray(2)

    init {
        // The overlay may not start at 0,0 (status bar / cutout on some devices).
        root.addOnLayoutChangeListener { v, _, _, _, _, _, _, _, _ -> v.getLocationOnScreen(origin) }
    }

    fun show() {
        if (attached) return
        // Pick up the size / colour chosen in the app.
        val scale = Engine.cursorSize.coerceIn(0.6f, 2.5f)
        arrow.scale = scale
        arrow.color = Engine.CURSOR_COLORS.getOrElse(Engine.cursorColor) { Color.WHITE }
        arrow.layoutParams = FrameLayout.LayoutParams((22 * density * scale).toInt(), (30 * density * scale).toInt())
        val lp = WindowManager.LayoutParams(
            WindowManager.LayoutParams.MATCH_PARENT,
            WindowManager.LayoutParams.MATCH_PARENT,
            WindowManager.LayoutParams.TYPE_ACCESSIBILITY_OVERLAY,
            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE or
                WindowManager.LayoutParams.FLAG_NOT_TOUCHABLE or
                WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN or
                WindowManager.LayoutParams.FLAG_LAYOUT_NO_LIMITS or
                WindowManager.LayoutParams.FLAG_HARDWARE_ACCELERATED,
            PixelFormat.TRANSLUCENT,
        ).apply {
            gravity = Gravity.TOP or Gravity.START
            if (Build.VERSION.SDK_INT >= 28) {
                layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
            }
            title = "EdgeHop cursor"
        }
        wm.addView(root, lp)
        attached = true
    }

    fun hide() {
        if (!attached) return
        try { wm.removeView(root) } catch (_: Exception) {}
        attached = false
    }

    /** The tip of the arrow is at (x, y) in screen pixels. */
    fun moveTo(x: Float, y: Float) {
        arrow.translationX = x - origin[0]
        arrow.translationY = y - origin[1]
    }

    fun setPressed(pressed: Boolean) {
        arrow.down = pressed
        arrow.invalidate()
    }

    private class ArrowView(context: Context) : View(context) {
        var down = false
        var scale = 1f
        var color = Color.WHITE
        private val d = context.resources.displayMetrics.density
        private val fill = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.FILL }
        private val stroke = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            style = Paint.Style.STROKE; color = Color.BLACK; strokeWidth = 1.6f * d; strokeJoin = Paint.Join.ROUND
        }
        private val path = Path().apply {
            // classic pointer, tip at (1,1)
            moveTo(1f, 1f); lineTo(1f, 21f); lineTo(6f, 16.5f); lineTo(9.5f, 24.5f); lineTo(12.5f, 23f)
            lineTo(9f, 15.2f); lineTo(15.5f, 15.2f); close()
        }

        init {
            setLayerType(LAYER_TYPE_HARDWARE, null)
            elevation = 4 * d
        }

        override fun onDraw(canvas: Canvas) {
            canvas.save()
            canvas.translate(-1f * d, -1f * d)
            canvas.scale(d * 1.15f * scale, d * 1.15f * scale)
            fill.color = if (down) Color.rgb(99, 102, 241) else color
            canvas.drawPath(path, fill)
            // Dark pointers get a light outline so they stay visible on dark apps.
            val lum = (Color.red(fill.color) * 299 + Color.green(fill.color) * 587 + Color.blue(fill.color) * 114) / 1000
            stroke.color = if (lum < 90) Color.WHITE else Color.BLACK
            stroke.strokeWidth = 1.4f
            canvas.drawPath(path, stroke)
            canvas.restore()
        }
    }
}
