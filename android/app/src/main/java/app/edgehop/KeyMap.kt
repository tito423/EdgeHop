package app.edgehop

import android.view.KeyEvent

/** Windows virtual-key codes <-> Android key codes. */
object KeyMap {
    private val vkToAndroid = HashMap<Int, Int>()
    private val androidToVk = HashMap<Int, Int>()

    private fun pair(vk: Int, code: Int) {
        vkToAndroid.putIfAbsent(vk, code)
        androidToVk.putIfAbsent(code, vk)
    }

    init {
        for (i in 0..25) pair(0x41 + i, KeyEvent.KEYCODE_A + i)
        for (i in 0..9) pair(0x30 + i, KeyEvent.KEYCODE_0 + i)
        for (i in 0..11) pair(0x70 + i, KeyEvent.KEYCODE_F1 + i)
        for (i in 0..9) pair(0x60 + i, KeyEvent.KEYCODE_NUMPAD_0 + i)
        pair(0x08, KeyEvent.KEYCODE_DEL)
        pair(0x09, KeyEvent.KEYCODE_TAB)
        pair(0x0D, KeyEvent.KEYCODE_ENTER)
        pair(0x1B, KeyEvent.KEYCODE_ESCAPE)
        pair(0x20, KeyEvent.KEYCODE_SPACE)
        pair(0x21, KeyEvent.KEYCODE_PAGE_UP)
        pair(0x22, KeyEvent.KEYCODE_PAGE_DOWN)
        pair(0x23, KeyEvent.KEYCODE_MOVE_END)
        pair(0x24, KeyEvent.KEYCODE_MOVE_HOME)
        pair(0x25, KeyEvent.KEYCODE_DPAD_LEFT)
        pair(0x26, KeyEvent.KEYCODE_DPAD_UP)
        pair(0x27, KeyEvent.KEYCODE_DPAD_RIGHT)
        pair(0x28, KeyEvent.KEYCODE_DPAD_DOWN)
        pair(0x2C, KeyEvent.KEYCODE_SYSRQ)
        pair(0x2D, KeyEvent.KEYCODE_INSERT)
        pair(0x2E, KeyEvent.KEYCODE_FORWARD_DEL)
        pair(0xA0, KeyEvent.KEYCODE_SHIFT_LEFT)
        pair(0xA1, KeyEvent.KEYCODE_SHIFT_RIGHT)
        pair(0x10, KeyEvent.KEYCODE_SHIFT_LEFT)
        pair(0xA2, KeyEvent.KEYCODE_CTRL_LEFT)
        pair(0xA3, KeyEvent.KEYCODE_CTRL_RIGHT)
        pair(0x11, KeyEvent.KEYCODE_CTRL_LEFT)
        pair(0xA4, KeyEvent.KEYCODE_ALT_LEFT)
        pair(0xA5, KeyEvent.KEYCODE_ALT_RIGHT)
        pair(0x12, KeyEvent.KEYCODE_ALT_LEFT)
        pair(0x5B, KeyEvent.KEYCODE_META_LEFT)
        pair(0x5C, KeyEvent.KEYCODE_META_RIGHT)
        pair(0x14, KeyEvent.KEYCODE_CAPS_LOCK)
        pair(0xBA, KeyEvent.KEYCODE_SEMICOLON)
        pair(0xBB, KeyEvent.KEYCODE_EQUALS)
        pair(0xBC, KeyEvent.KEYCODE_COMMA)
        pair(0xBD, KeyEvent.KEYCODE_MINUS)
        pair(0xBE, KeyEvent.KEYCODE_PERIOD)
        pair(0xBF, KeyEvent.KEYCODE_SLASH)
        pair(0xC0, KeyEvent.KEYCODE_GRAVE)
        pair(0xDB, KeyEvent.KEYCODE_LEFT_BRACKET)
        pair(0xDC, KeyEvent.KEYCODE_BACKSLASH)
        pair(0xDD, KeyEvent.KEYCODE_RIGHT_BRACKET)
        pair(0xDE, KeyEvent.KEYCODE_APOSTROPHE)
        pair(0x6A, KeyEvent.KEYCODE_NUMPAD_MULTIPLY)
        pair(0x6B, KeyEvent.KEYCODE_NUMPAD_ADD)
        pair(0x6D, KeyEvent.KEYCODE_NUMPAD_SUBTRACT)
        pair(0x6E, KeyEvent.KEYCODE_NUMPAD_DOT)
        pair(0x6F, KeyEvent.KEYCODE_NUMPAD_DIVIDE)
        pair(0xAD, KeyEvent.KEYCODE_VOLUME_MUTE)
        pair(0xAE, KeyEvent.KEYCODE_VOLUME_DOWN)
        pair(0xAF, KeyEvent.KEYCODE_VOLUME_UP)
        pair(0xB0, KeyEvent.KEYCODE_MEDIA_NEXT)
        pair(0xB1, KeyEvent.KEYCODE_MEDIA_PREVIOUS)
        pair(0xB2, KeyEvent.KEYCODE_MEDIA_STOP)
        pair(0xB3, KeyEvent.KEYCODE_MEDIA_PLAY_PAUSE)
        pair(0xA6, KeyEvent.KEYCODE_BACK)
        pair(0xAC, KeyEvent.KEYCODE_HOME)
    }

    fun toAndroid(vk: Int): Int = vkToAndroid[vk] ?: KeyEvent.KEYCODE_UNKNOWN
    fun toVk(code: Int): Int = androidToVk[code] ?: 0

    fun metaState(mods: Int): Int {
        var m = 0
        if (mods and Mods.SHIFT != 0) m = m or KeyEvent.META_SHIFT_ON or KeyEvent.META_SHIFT_LEFT_ON
        if (mods and Mods.CTRL != 0) m = m or KeyEvent.META_CTRL_ON or KeyEvent.META_CTRL_LEFT_ON
        if (mods and Mods.ALT != 0) m = m or KeyEvent.META_ALT_ON or KeyEvent.META_ALT_LEFT_ON
        if (mods and Mods.WIN != 0) m = m or KeyEvent.META_META_ON or KeyEvent.META_META_LEFT_ON
        if (mods and Mods.CAPS != 0) m = m or KeyEvent.META_CAPS_LOCK_ON
        return m
    }

    fun modsOf(e: KeyEvent): Int {
        var m = 0
        if (e.isShiftPressed) m = m or Mods.SHIFT
        if (e.isCtrlPressed) m = m or Mods.CTRL
        if (e.isAltPressed) m = m or Mods.ALT
        if (e.isMetaPressed) m = m or Mods.WIN
        if (e.isCapsLockOn) m = m or Mods.CAPS
        return m
    }
}
