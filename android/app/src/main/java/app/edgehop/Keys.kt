package app.edgehop

import android.accessibilityservice.AccessibilityService
import android.content.Context
import android.media.AudioManager
import android.os.Build
import android.os.Bundle
import android.os.SystemClock
import android.view.KeyEvent
import android.view.accessibility.AccessibilityNodeInfo

/**
 * Keyboard input on the phone.
 *
 * Android 13+: the accessibility service doubles as an input method (flagInputMethodEditor),
 * so text is committed and keys are sent through a real InputConnection, just like a keyboard.
 * Older Android: the focused text field is edited through accessibility actions.
 * Keys that mean something system-wide (Esc, Win, volume, media...) become global actions.
 */
class Keys(private val svc: AccessibilityService, private val scroll: (notches: Int) -> Unit) {
    private val audio = svc.getSystemService(Context.AUDIO_SERVICE) as AudioManager
    private var winDown = false
    private var winUsed = false

    fun handle(vk: Int, up: Boolean, mods: Int, text: String) {
        val isWin = vk == 0x5B || vk == 0x5C
        if (isWin) {
            if (!up) { winDown = true; winUsed = false }
            else { if (winDown && !winUsed) global(AccessibilityService.GLOBAL_ACTION_HOME); winDown = false }
            return
        }
        if (!up && winDown) winUsed = true
        if (vk in MODIFIERS) { sendKey(vk, up, mods); return }

        val ctrl = mods and Mods.CTRL != 0
        val alt = mods and Mods.ALT != 0
        val win = mods and Mods.WIN != 0

        if (!up) {
            // Shortcuts that act on the whole phone, not on a text field.
            when {
                win && vk == 0x44 -> return global(AccessibilityService.GLOBAL_ACTION_HOME)          // Win+D
                win && vk == 0x4E -> return global(AccessibilityService.GLOBAL_ACTION_NOTIFICATIONS) // Win+N
                win && vk == 0x41 -> return global(AccessibilityService.GLOBAL_ACTION_QUICK_SETTINGS)// Win+A
                win && vk == 0x4C && Build.VERSION.SDK_INT >= 28 -> return global(AccessibilityService.GLOBAL_ACTION_LOCK_SCREEN)
                alt && vk == 0x09 -> return global(AccessibilityService.GLOBAL_ACTION_RECENTS)       // Alt+Tab
                alt && vk == 0x73 -> return global(AccessibilityService.GLOBAL_ACTION_BACK)          // Alt+F4
                vk == 0x1B -> return global(AccessibilityService.GLOBAL_ACTION_BACK)                 // Esc
                vk == 0xA6 -> return global(AccessibilityService.GLOBAL_ACTION_BACK)
                vk == 0xAC -> return global(AccessibilityService.GLOBAL_ACTION_HOME)
                vk == 0x2C && Build.VERSION.SDK_INT >= 28 -> return global(AccessibilityService.GLOBAL_ACTION_TAKE_SCREENSHOT)
                vk == 0xAD -> return volume(AudioManager.ADJUST_TOGGLE_MUTE)
                vk == 0xAE -> return volume(AudioManager.ADJUST_LOWER)
                vk == 0xAF -> return volume(AudioManager.ADJUST_RAISE)
                vk in 0xB0..0xB3 -> return media(KeyMap.toAndroid(vk))
            }
        } else if (vk == 0x1B || vk in 0xAD..0xB3 || vk == 0xA6 || vk == 0xAC || vk == 0x2C) {
            return
        }

        // Printable text (already translated with the controller's keyboard layout).
        if (!up && text.isNotEmpty() && !ctrl && !alt && !win) {
            if (!commitText(text)) { if (focused() != null) fallbackInsert(text) else fallbackKey(vk, mods) }
            return
        }
        if (up && text.isEmpty() && vk in 0x30..0x5A && !ctrl && !alt) return

        if (!sendKey(vk, up, mods) && !up) fallbackKey(vk, mods)
    }

    // ------------------------------------------------------------------ Android 13+: InputConnection


    private fun commitText(text: String): Boolean {
        if (Build.VERSION.SDK_INT < 33) return false
        val ic = svc.inputMethod?.currentInputConnection ?: return false
        ic.commitText(text, 1, null)
        return true
    }

    private fun sendKey(vk: Int, up: Boolean, mods: Int): Boolean {
        if (Build.VERSION.SDK_INT < 33) return false
        val ic = svc.inputMethod?.currentInputConnection ?: return false
        val code = KeyMap.toAndroid(vk)
        if (code == KeyEvent.KEYCODE_UNKNOWN) return true
        val now = SystemClock.uptimeMillis()
        ic.sendKeyEvent(KeyEvent(now, now, if (up) KeyEvent.ACTION_UP else KeyEvent.ACTION_DOWN, code, 0,
            KeyMap.metaState(mods), -1, 0, KeyEvent.FLAG_SOFT_KEYBOARD or KeyEvent.FLAG_KEEP_TOUCH_MODE))
        return true
    }

    // ------------------------------------------------------------------ older Android: accessibility actions

    private fun focused(): AccessibilityNodeInfo? =
        try { svc.rootInActiveWindow?.findFocus(AccessibilityNodeInfo.FOCUS_INPUT)?.takeIf { it.isEditable } } catch (_: Exception) { null }

    private fun currentText(n: AccessibilityNodeInfo): String {
        if (Build.VERSION.SDK_INT >= 26 && n.isShowingHintText) return ""
        return n.text?.toString() ?: ""
    }

    private fun selection(n: AccessibilityNodeInfo, len: Int): Pair<Int, Int> {
        var s = n.textSelectionStart
        var e = n.textSelectionEnd
        if (s < 0 || e < 0) { s = len; e = len }
        if (s > e) { val t = s; s = e; e = t }
        return s.coerceIn(0, len) to e.coerceIn(0, len)
    }

    private fun setText(n: AccessibilityNodeInfo, text: String, cursor: Int) {
        n.performAction(AccessibilityNodeInfo.ACTION_SET_TEXT, Bundle().apply {
            putCharSequence(AccessibilityNodeInfo.ACTION_ARGUMENT_SET_TEXT_CHARSEQUENCE, text)
        })
        select(n, cursor, cursor)
    }

    private fun select(n: AccessibilityNodeInfo, s: Int, e: Int) {
        n.performAction(AccessibilityNodeInfo.ACTION_SET_SELECTION, Bundle().apply {
            putInt(AccessibilityNodeInfo.ACTION_ARGUMENT_SELECTION_START_INT, s)
            putInt(AccessibilityNodeInfo.ACTION_ARGUMENT_SELECTION_END_INT, e)
        })
    }

    private fun fallbackInsert(text: String) {
        val n = focused() ?: return
        val cur = currentText(n)
        val (s, e) = selection(n, cur.length)
        setText(n, cur.substring(0, s) + text + cur.substring(e), s + text.length)
    }

    private fun fallbackKey(vk: Int, mods: Int) {
        val n = focused()
        val ctrl = mods and Mods.CTRL != 0
        val shift = mods and Mods.SHIFT != 0
        if (n == null) {
            // No text field: keys that browse instead.
            when (vk) {
                0x26 -> scroll(1); 0x28 -> scroll(-1)
                0x21 -> scroll(4); 0x22 -> scroll(-4)
                0x20 -> scroll(if (shift) 4 else -4)
                0x08 -> global(AccessibilityService.GLOBAL_ACTION_BACK)
            }
            return
        }
        val cur = currentText(n)
        val (s, e) = selection(n, cur.length)
        when {
            ctrl && vk == 0x41 -> select(n, 0, cur.length)
            ctrl && vk == 0x43 -> n.performAction(AccessibilityNodeInfo.ACTION_COPY)
            ctrl && vk == 0x58 -> n.performAction(AccessibilityNodeInfo.ACTION_CUT)
            ctrl && vk == 0x56 -> n.performAction(AccessibilityNodeInfo.ACTION_PASTE)
            vk == 0x08 -> when { // Backspace
                s != e -> setText(n, cur.removeRange(s, e), s)
                s > 0 -> setText(n, cur.removeRange(s - 1, s), s - 1)
            }
            vk == 0x2E -> when { // Delete
                s != e -> setText(n, cur.removeRange(s, e), s)
                s < cur.length -> setText(n, cur.removeRange(s, s + 1), s)
            }
            vk == 0x25 -> if (shift) select(n, s, (e - 1).coerceAtLeast(0)) else select(n, (s - 1).coerceAtLeast(0), (s - 1).coerceAtLeast(0))
            vk == 0x27 -> if (shift) select(n, s, (e + 1).coerceAtMost(cur.length)) else (e + 1).coerceAtMost(cur.length).let { select(n, it, it) }
            vk == 0x24 -> select(n, 0, 0)
            vk == 0x23 -> select(n, cur.length, cur.length)
            vk == 0x0D -> {
                if (Build.VERSION.SDK_INT >= 30 &&
                    n.actionList.any { it.id == android.R.id.accessibilityActionImeEnter }
                ) n.performAction(android.R.id.accessibilityActionImeEnter)
                else if (n.isMultiLine) fallbackInsert("\n")
            }
            vk == 0x09 -> fallbackInsert("\t")
        }
    }

    // ------------------------------------------------------------------ system

    private fun global(action: Int) { svc.performGlobalAction(action) }

    private fun volume(direction: Int) {
        audio.adjustSuggestedStreamVolume(direction, AudioManager.USE_DEFAULT_STREAM_TYPE, AudioManager.FLAG_SHOW_UI)
    }

    private fun media(code: Int) {
        val now = SystemClock.uptimeMillis()
        audio.dispatchMediaKeyEvent(KeyEvent(now, now, KeyEvent.ACTION_DOWN, code, 0))
        audio.dispatchMediaKeyEvent(KeyEvent(now, now, KeyEvent.ACTION_UP, code, 0))
    }

    companion object {
        private val MODIFIERS = setOf(0x10, 0x11, 0x12, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x14)
    }
}
