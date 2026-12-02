package app.edgehop

import android.annotation.SuppressLint
import android.app.Activity
import android.content.Context
import android.graphics.Canvas
import android.graphics.Paint
import android.os.Bundle
import android.os.SystemClock
import android.text.InputType
import android.text.TextUtils
import android.view.Gravity
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.View
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.WindowManager
import android.view.inputmethod.BaseInputConnection
import android.view.inputmethod.EditorInfo
import android.view.inputmethod.InputConnection
import android.view.inputmethod.InputMethodManager
import android.widget.FrameLayout
import android.widget.LinearLayout
import kotlin.math.abs
import kotlin.math.hypot
import kotlin.math.min

/**
 * The other direction: the phone's screen becomes a touchpad + keyboard for a PC.
 *   1 finger: move · tap: click · tap then hold-and-drag: drag
 *   2 fingers: scroll · 2-finger tap: right click
 */
class TouchpadActivity : Activity() {
    private lateinit var pad: Pad
    private var targetId = ""

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        targetId = intent.getStringExtra("id") ?: run { finish(); return }
        val peer = Engine.get(targetId) ?: run { finish(); return }

        val ui = Ui(this)
        pad = Pad(this, ui)
        val root = ui.column()
        val header = ui.row()
        val heading = ui.column()
        ui.add(heading, ui.text("تاتش باد", 24f, Ui.TEXT, bold = true))
        ui.add(heading, ui.text("بتتحكم في ${peer.name}", 14f).apply {
            maxLines = 2
            ellipsize = TextUtils.TruncateAt.END
        })
        ui.weight(header, heading)
        header.addView(ui.chip("متصل", Ui.GREEN))
        ui.add(root, header)
        root.addView(pad, LinearLayout.LayoutParams(MATCH_PARENT, 0, 1f).apply {
            topMargin = ui.dp(12)
        })

        // Mouse buttons stay on their physical sides even though the labels are RTL.
        val bar = ui.row().apply { layoutDirection = View.LAYOUT_DIRECTION_LTR }
        fun btn(label: String, primary: Boolean = false, onTouch: (Boolean) -> Unit) = ui.button(label, primary).apply {
            @SuppressLint("ClickableViewAccessibility")
            setOnTouchListener { _, e ->
                when (e.actionMasked) {
                    MotionEvent.ACTION_DOWN -> onTouch(true)
                    MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> onTouch(false)
                }
                false
            }
        }
        ui.weight(bar, btn("كليك شمال") { Engine.sendToRemote(Msg.button(1, it)) })
        ui.weight(bar, btn("⌨ كيبورد", primary = true) { if (!it) pad.toggleKeyboard() }, 8)
        ui.weight(bar, btn("كليك يمين") { Engine.sendToRemote(Msg.button(2, it)) }, 8)
        ui.add(root, bar, 10)
        ui.screen(root, padding = 14)
        setContentView(root)

        if (!Engine.startRemote(targetId)) finish()
    }

    override fun onDestroy() {
        if (Engine.remoteId == targetId) Engine.stopRemote()
        super.onDestroy()
    }

    /** Hardware keyboard attached to the phone: forward keys as-is. */
    override fun dispatchKeyEvent(e: KeyEvent): Boolean {
        if (e.keyCode == KeyEvent.KEYCODE_BACK || e.keyCode == KeyEvent.KEYCODE_VOLUME_UP || e.keyCode == KeyEvent.KEYCODE_VOLUME_DOWN)
            return super.dispatchKeyEvent(e)
        val vk = KeyMap.toVk(e.keyCode)
        if (vk == 0 || e.action == KeyEvent.ACTION_MULTIPLE) return super.dispatchKeyEvent(e)
        val up = e.action == KeyEvent.ACTION_UP
        val ch = e.unicodeChar
        val text = if (!up && ch > 0x1F && !e.isCtrlPressed && !e.isAltPressed) String(Character.toChars(ch)) else ""
        Engine.sendToRemote(Msg.key(vk, up, KeyMap.modsOf(e), text))
        return true
    }

    private class Pad(context: Context, ui: Ui) : FrameLayout(context) {
        private val dp = resources.displayMetrics.density
        private val gridPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = 0x319181FF }
        private val hint: LinearLayout
        private var lastX = 0f
        private var lastY = 0f
        private var downAt = 0L
        private var moved = 0f
        private var twoFinger = false
        private var twoFingerMoved = false
        private var lastTapUp = 0L
        private var dragging = false
        private var scrollAccY = 0f
        private var scrollAccX = 0f
        private var fracX = 0f
        private var fracY = 0f
        private var keyboardShown = false

        init {
            isFocusable = true
            isFocusableInTouchMode = true
            background = ui.gradient(Ui.FIELD, Ui.CARD, 24, Ui.BORDER)
            clipToOutline = true
            setWillNotDraw(false)
            hint = ui.column().apply {
                val pad = ui.dp(10)
                setPadding(pad, pad, pad, pad)
                background = ui.shape(Ui.FIELD, 16, Ui.BORDER)
                ui.add(this, ui.text("حرّك بإصبع واضغط بلمسة", 14f, Ui.TEXT, bold = true).apply {
                    gravity = Gravity.CENTER
                })
                ui.add(this, ui.text("إصبعين للسكرول، ولمسة بإصبعين لكليك يمين", 12f).apply {
                    gravity = Gravity.CENTER
                }, 3)
            }
            addView(hint, LayoutParams(LayoutParams.WRAP_CONTENT, LayoutParams.WRAP_CONTENT, Gravity.CENTER).apply {
                setMargins(ui.dp(12), 0, ui.dp(12), 0)
            })
        }

        override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
            super.onSizeChanged(w, h, oldw, oldh)
            hint.visibility = if (h >= 100 * dp) View.VISIBLE else View.INVISIBLE
        }

        override fun onDraw(canvas: Canvas) {
            super.onDraw(canvas)
            val step = 20 * dp
            var x = (width % step) / 2
            while (x < width) {
                var y = (height % step) / 2
                while (y < height) {
                    canvas.drawCircle(x, y, dp, gridPaint)
                    y += step
                }
                x += step
            }
        }

        @SuppressLint("ClickableViewAccessibility")
        override fun onTouchEvent(e: MotionEvent): Boolean {
            when (e.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    lastX = e.x; lastY = e.y; downAt = SystemClock.uptimeMillis(); moved = 0f
                    twoFinger = false; twoFingerMoved = false
                    if (downAt - lastTapUp < 280) { dragging = true; Engine.sendToRemote(Msg.button(1, true)) }
                }
                MotionEvent.ACTION_POINTER_DOWN -> if (e.pointerCount == 2) {
                    twoFinger = true; scrollAccX = 0f; scrollAccY = 0f
                    lastX = (e.getX(0) + e.getX(1)) / 2; lastY = (e.getY(0) + e.getY(1)) / 2
                }
                MotionEvent.ACTION_MOVE -> {
                    if (twoFinger && e.pointerCount >= 2) {
                        val cx = (e.getX(0) + e.getX(1)) / 2; val cy = (e.getY(0) + e.getY(1)) / 2
                        scrollAccY += cy - lastY; scrollAccX += cx - lastX
                        lastX = cx; lastY = cy
                        val step = 18 * dp
                        while (abs(scrollAccY) >= step) {
                            // natural scrolling: fingers up -> content down
                            Engine.sendToRemote(Msg.wheel(if (scrollAccY > 0) 120 else -120, 0))
                            scrollAccY -= if (scrollAccY > 0) step else -step
                            twoFingerMoved = true
                        }
                        while (abs(scrollAccX) >= step) {
                            Engine.sendToRemote(Msg.wheel(0, if (scrollAccX > 0) -120 else 120))
                            scrollAccX -= if (scrollAccX > 0) step else -step
                            twoFingerMoved = true
                        }
                    } else if (!twoFinger) {
                        val dx = e.x - lastX; val dy = e.y - lastY
                        lastX = e.x; lastY = e.y
                        val dist = hypot(dx, dy)
                        moved += dist
                        // pointer acceleration: slow = precise, fast = covers the whole screen
                        val gain = (1.0f + min(3.0f, dist / (6 * dp))) * 1.4f / dp * 2f
                        val speed = Engine.touchpadSpeed.coerceIn(0.25f, 4f)
                        fracX += dx * gain * speed; fracY += dy * gain * speed
                        val ix = fracX.toInt(); val iy = fracY.toInt()
                        if (ix != 0 || iy != 0) {
                            fracX -= ix; fracY -= iy
                            Engine.sendToRemote(Msg.move(ix, iy))
                        }
                    }
                }
                MotionEvent.ACTION_POINTER_UP -> if (twoFinger && e.pointerCount == 2 && !twoFingerMoved &&
                    SystemClock.uptimeMillis() - downAt < 300
                ) {
                    Engine.sendToRemote(Msg.button(2, true)); Engine.sendToRemote(Msg.button(2, false))
                    twoFingerMoved = true
                }
                MotionEvent.ACTION_UP -> {
                    val now = SystemClock.uptimeMillis()
                    if (dragging) {
                        dragging = false
                        Engine.sendToRemote(Msg.button(1, false))
                        lastTapUp = 0
                    } else if (!twoFinger && moved < 10 * dp && now - downAt < 220) {
                        Engine.sendToRemote(Msg.button(1, true)); Engine.sendToRemote(Msg.button(1, false))
                        lastTapUp = now
                    }
                }
                MotionEvent.ACTION_CANCEL -> if (dragging) { dragging = false; Engine.sendToRemote(Msg.button(1, false)) }
            }
            return true
        }

        fun toggleKeyboard() {
            val imm = context.getSystemService(Context.INPUT_METHOD_SERVICE) as InputMethodManager
            keyboardShown = !keyboardShown
            if (keyboardShown) { requestFocus(); imm.showSoftInput(this, InputMethodManager.SHOW_FORCED) }
            else imm.hideSoftInputFromWindow(windowToken, 0)
        }

        override fun onCheckIsTextEditor() = true

        override fun onCreateInputConnection(out: EditorInfo): InputConnection {
            out.inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS
            out.imeOptions = EditorInfo.IME_FLAG_NO_EXTRACT_UI or EditorInfo.IME_FLAG_NO_FULLSCREEN or EditorInfo.IME_ACTION_NONE
            return RemoteConnection(this)
        }
    }

    /** Soft keyboard -> remote typing. Composing text is mirrored with backspaces + retyping. */
    private class RemoteConnection(view: View) : BaseInputConnection(view, false) {
        private var composing = ""

        private fun key(vk: Int) {
            Engine.sendToRemote(Msg.key(vk, false, 0, ""))
            Engine.sendToRemote(Msg.key(vk, true, 0, ""))
        }

        private fun type(s: String) { if (s.isNotEmpty()) Engine.sendToRemote(Msg.key(0, false, 0, s)) }

        private fun replaceComposing(new: String) {
            var p = 0
            while (p < composing.length && p < new.length && composing[p] == new[p]) p++
            repeat(composing.length - p) { key(0x08) }
            type(new.substring(p))
        }

        override fun commitText(text: CharSequence, newCursorPosition: Int): Boolean {
            replaceComposing(text.toString()); composing = ""; return true
        }

        override fun setComposingText(text: CharSequence, newCursorPosition: Int): Boolean {
            replaceComposing(text.toString()); composing = text.toString(); return true
        }

        override fun finishComposingText(): Boolean { composing = ""; return true }

        override fun deleteSurroundingText(beforeLength: Int, afterLength: Int): Boolean {
            repeat(beforeLength) { key(0x08) }
            repeat(afterLength) { key(0x2E) }
            return true
        }

        override fun performEditorAction(actionCode: Int): Boolean { key(0x0D); return true }

        override fun sendKeyEvent(event: KeyEvent): Boolean {
            val vk = KeyMap.toVk(event.keyCode)
            if (vk != 0) {
                composing = ""
                Engine.sendToRemote(Msg.key(vk, event.action == KeyEvent.ACTION_UP, KeyMap.modsOf(event), ""))
            }
            return true
        }
    }
}
