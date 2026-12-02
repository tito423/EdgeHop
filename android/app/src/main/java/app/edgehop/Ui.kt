package app.edgehop

import android.app.Activity
import android.content.res.ColorStateList
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.RippleDrawable
import android.graphics.drawable.StateListDrawable
import android.os.Build
import android.view.Gravity
import android.view.View
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.view.WindowManager
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.SeekBar
import android.widget.Switch
import android.widget.TextView
import kotlin.math.roundToInt

internal class Ui(private val activity: Activity) {
    fun dp(value: Int): Int = (value * activity.resources.displayMetrics.density).roundToInt()

    fun shape(fill: Int, radius: Int = 14, stroke: Int = 0) = GradientDrawable().apply {
        setColor(fill)
        cornerRadius = dp(radius).toFloat()
        if (stroke != 0) setStroke(dp(1), stroke)
    }

    fun gradient(top: Int, bottom: Int, radius: Int = 0, stroke: Int = 0) =
        GradientDrawable(GradientDrawable.Orientation.TL_BR, intArrayOf(top, bottom)).apply {
            cornerRadius = dp(radius).toFloat()
            if (stroke != 0) setStroke(dp(1), stroke)
        }

    fun ripple(surface: GradientDrawable) = RippleDrawable(
        ColorStateList.valueOf(0x32C4B5FD), surface, null,
    )

    @Suppress("DEPRECATION")
    fun screen(root: View, padding: Int = 0) {
        val window = activity.window
        window.clearFlags(WindowManager.LayoutParams.FLAG_FULLSCREEN)
        window.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE)
        root.layoutDirection = View.LAYOUT_DIRECTION_RTL
        window.decorView.layoutDirection = View.LAYOUT_DIRECTION_RTL
        val gap = dp(padding)
        root.setPadding(gap, gap, gap, gap)
        root.background = GradientDrawable(
            GradientDrawable.Orientation.TOP_BOTTOM, intArrayOf(BACKGROUND, BACKGROUND_END),
        )
        if (Build.VERSION.SDK_INT >= 35) {
            window.setDecorFitsSystemWindows(false)
            window.isNavigationBarContrastEnforced = false
            window.insetsController?.let {
                it.setSystemBarsAppearance(
                    0, WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS or
                        WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS,
                )
            }
            root.setOnApplyWindowInsetsListener { view, insets ->
                val bars = insets.getInsets(WindowInsets.Type.systemBars() or WindowInsets.Type.displayCutout())
                val ime = insets.getInsets(WindowInsets.Type.ime())
                view.setPadding(bars.left + gap, bars.top + gap, bars.right + gap, maxOf(bars.bottom, ime.bottom) + gap)
                WindowInsets.CONSUMED
            }
        } else {
            window.statusBarColor = BACKGROUND
            window.navigationBarColor = BACKGROUND_END
            window.decorView.systemUiVisibility = 0
        }
    }

    fun column() = LinearLayout(activity).apply { orientation = LinearLayout.VERTICAL }

    fun row() = LinearLayout(activity).apply {
        orientation = LinearLayout.HORIZONTAL
        gravity = Gravity.CENTER_VERTICAL
    }

    fun add(parent: LinearLayout, view: View, gap: Int = 0, width: Int = MATCH_PARENT) {
        parent.addView(view, LinearLayout.LayoutParams(width, WRAP_CONTENT).apply { topMargin = dp(gap) })
    }

    fun weight(row: LinearLayout, view: View, gap: Int = 0) {
        row.addView(view, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f).apply { marginStart = dp(gap) })
    }

    fun text(label: String, size: Float = 14f, color: Int = MUTED, bold: Boolean = false) =
        TextView(activity).apply {
            text = label
            textSize = size
            setTextColor(color)
            if (bold) typeface = Typeface.DEFAULT_BOLD
            gravity = Gravity.START or Gravity.CENTER_VERTICAL
        }

    fun card(parent: LinearLayout, title: String = "") = column().apply {
        val pad = dp(16)
        setPadding(pad, pad, pad, pad)
        background = shape(CARD, 20, BORDER)
        elevation = dp(2).toFloat()
        if (title.isNotEmpty()) add(this, text(title, 20f, TEXT, bold = true))
        add(parent, this, 12)
    }

    fun button(label: String, primary: Boolean = false, action: (() -> Unit)? = null) = Button(activity).apply {
        text = label
        isAllCaps = false
        textSize = 14f
        typeface = Typeface.DEFAULT_BOLD
        gravity = Gravity.CENTER
        setTextColor(ColorStateList(
            arrayOf(intArrayOf(-android.R.attr.state_enabled), intArrayOf()),
            intArrayOf(MUTED, if (primary) Color.WHITE else LILAC),
        ))
        minHeight = dp(48)
        minimumHeight = dp(48)
        minWidth = dp(48)
        minimumWidth = dp(48)
        setPadding(dp(8), dp(6), dp(8), dp(6))
        background = StateListDrawable().apply {
            addState(intArrayOf(-android.R.attr.state_enabled), shape(FIELD, stroke = BORDER))
            val surface = if (primary) gradient(0xFF4F46C5.toInt(), 0xFF7842CF.toInt(), 14) else shape(TINT, stroke = BORDER)
            addState(intArrayOf(), ripple(surface))
        }
        stateListAnimator = null
        if (action != null) setOnClickListener { action() }
    }

    fun chip(label: String, color: Int) = text(label, 12f, color, bold = true).apply {
        background = shape((color and 0xFFFFFF) or 0x20000000, 30)
        setPadding(dp(9), dp(4), dp(9), dp(4))
    }

    fun input(value: String, hintText: String, flags: Int, mono: Boolean = false) = EditText(activity).apply {
        setSingleLine()
        inputType = flags
        textSize = 16f
        setTextColor(TEXT)
        setHintTextColor(MUTED)
        if (mono) typeface = Typeface.MONOSPACE
        gravity = Gravity.START or Gravity.CENTER_VERTICAL
        textAlignment = View.TEXT_ALIGNMENT_VIEW_START
        textDirection = if (mono) View.TEXT_DIRECTION_LTR else View.TEXT_DIRECTION_FIRST_STRONG_RTL
        background = StateListDrawable().apply {
            addState(intArrayOf(android.R.attr.state_focused), shape(FIELD, stroke = ACCENT))
            addState(intArrayOf(), shape(FIELD, stroke = BORDER))
        }
        minHeight = dp(50)
        setPadding(dp(12), dp(8), dp(12), dp(8))
        if (Build.VERSION.SDK_INT >= 29) {
            textCursorDrawable = textCursorDrawable?.mutate()?.apply { setTint(ACCENT) }
        }
        hint = hintText
        setText(value)
    }

    fun slider(label: String, low: Float, high: Float, value: Float, change: (Float) -> Unit) = column().apply {
        val heading = row()
        val amount = chip("", LILAC).apply {
            typeface = Typeface.MONOSPACE
            textDirection = View.TEXT_DIRECTION_LTR
            importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
        }
        weight(heading, text(label, color = TEXT, bold = true))
        heading.addView(amount)
        add(this, heading)
        add(this, SeekBar(activity).apply {
            contentDescription = label
            minimumHeight = dp(48)
            setPadding(dp(7), 0, dp(7), 0)
            max = ((high - low) * 10).roundToInt()
            progress = ((value - low) * 10).roundToInt()
            progressTintList = ColorStateList.valueOf(ACCENT)
            progressBackgroundTintList = ColorStateList.valueOf(BORDER)
            thumbTintList = ColorStateList.valueOf(LILAC)
            keyProgressIncrement = 1
            fun update(progress: Int): Float {
                val tenths = (low * 10).roundToInt() + progress
                amount.text = "×${tenths / 10}.${tenths % 10}"
                if (Build.VERSION.SDK_INT >= 30) stateDescription = amount.text
                return tenths / 10f
            }
            update(progress)
            setOnSeekBarChangeListener(object : SeekBar.OnSeekBarChangeListener {
                override fun onProgressChanged(bar: SeekBar, progress: Int, fromUser: Boolean) {
                    val selected = update(progress)
                    if (fromUser) change(selected)
                }

                override fun onStartTrackingTouch(bar: SeekBar) = Unit
                override fun onStopTrackingTouch(bar: SeekBar) = Unit
            })
        })
    }

    fun toggle(label: String, checked: Boolean, change: (Boolean) -> Unit) = Switch(activity).apply {
        text = label
        textSize = 14f
        setTextColor(TEXT)
        minHeight = dp(48)
        switchPadding = dp(12)
        val states = arrayOf(intArrayOf(android.R.attr.state_checked), intArrayOf())
        thumbTintList = ColorStateList(states, intArrayOf(LILAC, MUTED))
        trackTintList = ColorStateList(states, intArrayOf(0xFF6746C2.toInt(), BORDER))
        isChecked = checked
        setOnCheckedChangeListener { _, on -> change(on) }
    }

    companion object {
        val BACKGROUND = 0xFF0B1020.toInt()
        val BACKGROUND_END = 0xFF111833.toInt()
        val CARD = 0xFF161D35.toInt()
        val BORDER = 0xFF2C3657.toInt()
        val FIELD = 0xFF10162B.toInt()
        val TINT = 0xFF222745.toInt()
        val ACCENT = 0xFF9181FF.toInt()
        val LILAC = 0xFFD4CAFF.toInt()
        val TEXT = 0xFFE5E7EB.toInt()
        val MUTED = 0xFFA2AFC5.toInt()
        val GREEN = 0xFF53DDB0.toInt()
        val AMBER = 0xFFFFC465.toInt()
        val RED = 0xFFFF969D.toInt()
    }
}
