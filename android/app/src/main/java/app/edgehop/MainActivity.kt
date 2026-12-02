package app.edgehop

import android.app.Activity
import android.content.ActivityNotFoundException
import android.content.ClipData
import android.content.ClipDescription
import android.content.ClipboardManager
import android.content.ComponentName
import android.content.Intent
import android.content.res.ColorStateList
import android.graphics.Typeface
import android.graphics.drawable.LayerDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.PersistableBundle
import android.provider.Settings
import android.text.InputFilter
import android.text.InputType
import android.view.Gravity
import android.view.View
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ProgressBar
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import app.edgehop.Ui.Companion.ACCENT
import app.edgehop.Ui.Companion.AMBER
import app.edgehop.Ui.Companion.BORDER
import app.edgehop.Ui.Companion.FIELD
import app.edgehop.Ui.Companion.GREEN
import app.edgehop.Ui.Companion.LILAC
import app.edgehop.Ui.Companion.MUTED
import app.edgehop.Ui.Companion.RED
import app.edgehop.Ui.Companion.TEXT
import app.edgehop.Ui.Companion.TINT
import kotlin.math.roundToInt

class MainActivity : Activity() {
    private companion object {
        const val SUPPORT_URL = "https://paypal.me/Tito320"
    }

    private val ui by lazy { Ui(this) }
    private val clipboard get() = getSystemService(ClipboardManager::class.java)
    private val refresh: () -> Unit = { renderNetwork() }
    private lateinit var screen: ScrollView
    private lateinit var status: LinearLayout
    private lateinit var dot: View
    private lateinit var statusLabel: TextView
    private lateinit var serviceOn: TextView
    private lateinit var serviceOff: LinearLayout
    private lateinit var devices: LinearLayout
    private lateinit var savedPeers: LinearLayout
    private lateinit var scanButton: Button
    private lateinit var scanSpinner: ProgressBar
    private lateinit var scanResult: TextView
    private lateinit var networkError: TextView
    private lateinit var ipValue: TextView
    private lateinit var fingerprintValue: TextView
    private lateinit var hostInput: EditText
    private lateinit var nameInput: EditText
    private lateinit var codeInput: EditText
    private lateinit var logButton: Button
    private lateinit var logPanel: LinearLayout
    private lateinit var logScroll: ScrollView
    private lateinit var logText: TextView
    private var serviceEnabled = false
    private var shownManual: Set<String>? = null
    private var shownDevices: List<Device>? = null
    private val latencyChips = mutableMapOf<String, TextView>()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        Engine.init(this)
        Engine.start()

        val page = ui.column().apply {
            setPadding(ui.dp(14), ui.dp(14), ui.dp(14), ui.dp(24))
            isFocusableInTouchMode = true
        }
        val frame = FrameLayout(this).apply {
            val width = if (resources.configuration.screenWidthDp > 680) ui.dp(680) else MATCH_PARENT
            addView(page, FrameLayout.LayoutParams(width, WRAP_CONTENT, Gravity.TOP or Gravity.CENTER_HORIZONTAL))
        }
        screen = ScrollView(this).apply {
            isFillViewport = true
            isVerticalScrollBarEnabled = false
            addView(frame)
        }
        ui.screen(screen)
        setContentView(screen)
        ui.buildHero(page)
        ui.buildAccessibility(page)
        ui.buildDevices(page, savedInstanceState)
        ui.buildPairing(page, savedInstanceState)
        ui.buildPointer(page)
        ui.buildClipboard(page)
        ui.buildNetwork(page)
        ui.add(page, ui.button("دعم التطبيق") {
            try {
                startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(SUPPORT_URL)))
            } catch (_: ActivityNotFoundException) {
                toast("مفيش متصفح يفتح رابط الدعم")
            }
        })
        page.requestFocus()
        if (savedInstanceState != null) {
            setLogOpen(savedInstanceState.getBoolean("logOpen"))
            screen.post { screen.scrollTo(0, savedInstanceState.getInt("scroll")) }
        }
    }

    override fun onResume() {
        super.onResume()
        serviceEnabled = a11yEnabled()
        serviceOn.visible(serviceEnabled)
        serviceOff.visible(!serviceEnabled)
        Engine.uiVisible = true
        Engine.addListener(refresh)
        renderNetwork()
    }

    override fun onPause() {
        Engine.uiVisible = false
        Engine.removeListener(refresh)
        super.onPause()
    }

    override fun onSaveInstanceState(outState: Bundle) {
        super.onSaveInstanceState(outState)
        outState.putString("host", hostInput.text.toString())
        outState.putString("name", nameInput.text.toString())
        outState.putString("code", codeInput.text.toString())
        outState.putBoolean("logOpen", logPanel.visibility == View.VISIBLE)
        outState.putInt("scroll", screen.scrollY)
    }

    private fun Ui.buildHero(page: LinearLayout) {
        val hero = column().apply {
            background = gradient(0xFF18203F.toInt(), 0xFF292044.toInt(), 24, BORDER)
            val pad = dp(18)
            setPadding(pad, pad, pad, pad)
        }
        val header = row()
        val brand = column()
        add(brand, text("EdgeHop", 36f, TEXT, bold = true).apply {
            textAlignment = View.TEXT_ALIGNMENT_VIEW_START
        })
        add(brand, text("ماوس وكيبورد واحد لكل أجهزتك", 14f), 2)
        weight(header, brand)
        header.addView(ImageView(this@MainActivity).apply {
            setImageResource(R.drawable.ic_launcher)
            importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
        }, LinearLayout.LayoutParams(dp(56), dp(56)).apply { marginStart = dp(8) })
        add(hero, header)
        status = row().apply { setPadding(dp(10), dp(4), dp(10), dp(4)) }
        dot = View(this@MainActivity)
        status.addView(dot, LinearLayout.LayoutParams(dp(8), dp(8)).apply { marginEnd = dp(7) })
        statusLabel = text("", 13f, bold = true).apply {
            accessibilityLiveRegion = View.ACCESSIBILITY_LIVE_REGION_POLITE
        }
        status.addView(statusLabel)
        add(hero, status, 16, WRAP_CONTENT)
        add(page, hero)
    }

    private fun Ui.buildAccessibility(page: LinearLayout) {
        val panel = card(page)
        serviceOn = text("✓ الخدمة شغالة", 15f, GREEN, bold = true)
        add(panel, serviceOn)
        serviceOff = column()
        add(serviceOff, text("فعّل التحكم في الموبايل", 20f, TEXT, bold = true))
        add(serviceOff, text("خدمة إمكانية الوصول بتخلّي ماوس وكيبورد الكمبيوتر يشتغلوا على الموبايل."), 4)
        add(serviceOff, button("فعّل خدمة EdgeHop", primary = true) {
            startActivity(Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS))
        }, 12)
        if (Build.VERSION.SDK_INT >= 33) {
            add(serviceOff, text("لو الخيار مقفول، افتح معلومات التطبيق، ومن قائمة ⋮ اختار «السماح بالإعدادات المقيدة».", 13f), 10)
            add(serviceOff, button("معلومات التطبيق") {
                startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:$packageName")))
            }, 6)
        }
        add(panel, serviceOff)
    }

    private fun Ui.buildDevices(page: LinearLayout, state: Bundle?) {
        val panel = card(page, "الأجهزة")
        devices = column()
        add(panel, devices)
        val search = row()
        scanButton = button("دوّر في الشبكة", primary = true) {
            Engine.scanSubnet()
            if (Engine.lanIp.isEmpty()) toast("وصّل الموبايل بالواي فاي الأول")
            renderNetwork()
        }
        weight(search, scanButton)
        scanSpinner = ProgressBar(this@MainActivity).apply {
            indeterminateTintList = ColorStateList.valueOf(ACCENT)
            importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
        }
        search.addView(scanSpinner, LinearLayout.LayoutParams(dp(24), dp(24)).apply { marginStart = dp(12) })
        add(panel, search, 12)
        scanResult = text("", 13f, GREEN)
        add(panel, scanResult, 6)
        networkError = text("", 13f, AMBER)
        add(panel, networkError, 6)

        add(panel, text("اتصال يدوي", color = TEXT, bold = true), 14)
        hostInput = input(state?.getString("host").orEmpty(), "\u200FIP الكمبيوتر، مثلًا 192.168.1.20",
            InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_URI)
        add(panel, hostInput, 6)
        add(panel, button("اتصل") { connectManual() }, 6)
        savedPeers = column()
        add(panel, savedPeers)

        val details = column().apply {
            background = shape(FIELD, stroke = BORDER)
            setPadding(dp(10), dp(4), dp(10), dp(8))
        }
        ipValue = text("", 13f, LILAC, bold = true).apply {
            minHeight = dp(48)
            textDirection = View.TEXT_DIRECTION_RTL
            val copyIp = {
                val address = Engine.lanIp
                if (address.isNotEmpty()) copy("IP الموبايل", address)
            }
            setOnClickListener { copyIp() }
            setOnLongClickListener { copyIp(); true }
        }
        fingerprintValue = text("", 13f)
        add(details, ipValue)
        add(details, fingerprintValue)
        add(panel, details, 12)
    }

    private fun connectManual() {
        val endpoint = hostInput.text.toString().trim()
        val host = endpoint.substringBefore(':')
        val port = endpoint.substringAfter(':', Engine.TCP_PORT.toString()).toIntOrNull()
        if (host.isEmpty() || endpoint.any { it.isWhitespace() } || port == null || port !in 1..65535) {
            hostInput.requestFocus()
            hostInput.error = "اكتب عنوان الكمبيوتر صح"
            return
        }
        Engine.manualPeers = Engine.manualPeers + endpoint
        Engine.connect(host, port)
        renderManualPeers()
        toast("بيحاول يتصل…")
    }

    private fun Ui.buildPairing(page: LinearLayout, state: Bundle?) {
        val panel = card(page, "الاقتران")
        val nameLabel = text("اسم الموبايل", color = TEXT)
        nameInput = input(state?.getString("name") ?: Engine.name, "اسم الموبايل", InputType.TYPE_CLASS_TEXT)
        nameInput.id = View.generateViewId()
        nameLabel.labelFor = nameInput.id
        add(panel, nameLabel, 10)
        add(panel, nameInput, 4)

        val codeLabel = text("كود الاقتران", color = TEXT)
        codeInput = input(state?.getString("code") ?: Engine.code, "نفس الكود على كل الأجهزة",
            InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_CHARACTERS or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS,
            mono = true,
        ).apply {
            id = View.generateViewId()
            filters = arrayOf(InputFilter.AllCaps())
        }
        codeLabel.labelFor = codeInput.id
        add(panel, codeLabel, 10)
        add(panel, codeInput, 4)
        add(panel, text("استخدم نفس الكود على كل الأجهزة.", 13f), 4)
        val actions = row()
        weight(actions, button("حفظ", primary = true) {
            val code = codeInput.text.toString().trim()
            if (Crypto.normalize(code).length < 6) {
                toast("الكود لازم يكون 6 حروف/أرقام على الأقل")
                return@button
            }
            Engine.setName(nameInput.text.toString().trim())
            if (code != Engine.code) Engine.changeCode(code)
            toast("اتحفظ")
        })
        weight(actions, button("كود جديد") { codeInput.setText(Crypto.newCode()) }, 6)
        weight(actions, button("نسخ") {
            val code = codeInput.text.toString().trim()
            if (code.isNotEmpty()) copy("كود الاقتران", code, sensitive = true)
        }, 6)
        add(panel, actions, 12)
    }

    private fun Ui.buildPointer(page: LinearLayout) {
        val panel = card(page, "المؤشر")
        add(panel, slider("سرعة المؤشر", 0.5f, 4f, Engine.cursorSpeed) { Engine.cursorSpeed = it }, 12)
        add(panel, slider("حجم المؤشر", 0.7f, 2f, Engine.cursorSize) { Engine.cursorSize = it }, 4)
        add(panel, slider("سرعة السكرول", 0.5f, 3f, Engine.scrollSpeed) { Engine.scrollSpeed = it }, 4)
        add(panel, text("لون المؤشر", color = TEXT, bold = true), 4)
        val labels = arrayOf("أبيض", "أسود", "نيلي", "أخضر", "برتقالي", "أحمر")
        val swatches = mutableListOf<FrameLayout>()
        val perRow = if (resources.configuration.screenWidthDp < 370) 3 else 6
        lateinit var swatchRow: LinearLayout
        for (index in Engine.CURSOR_COLORS.indices) {
            if (index % perRow == 0) {
                swatchRow = row()
                add(panel, swatchRow, 4)
            }
            val swatch = FrameLayout(this@MainActivity).apply {
                minimumHeight = dp(48)
                minimumWidth = dp(48)
                contentDescription = "لون المؤشر: ${labels[index]}"
                addView(View(context), FrameLayout.LayoutParams(dp(30), dp(30), Gravity.CENTER))
                background = ripple(shape(TINT, 12)).apply {
                    setLayerInset(0, dp(3), dp(3), dp(3), dp(3))
                }
                setOnClickListener {
                    Engine.cursorColor = index
                    renderSwatches(swatches)
                }
            }
            swatches += swatch
            weight(swatchRow, swatch)
        }
        renderSwatches(swatches)
        add(panel, toggle("سكرول طبيعي (اعكس اتجاه العجلة)", Engine.naturalScroll) { Engine.naturalScroll = it }, 6)
        add(panel, toggle("اهتزاز لما المؤشر يدخل الموبايل", Engine.vibrateOnEnter) { Engine.vibrateOnEnter = it })
    }

    private fun renderSwatches(swatches: List<FrameLayout>) {
        swatches.forEachIndexed { index, swatch ->
            val selected = index == Engine.cursorColor
            swatch.isSelected = selected
            swatch.getChildAt(0).background = LayerDrawable(arrayOf(
                ui.shape(if (selected) ACCENT else TINT, 30),
                ui.shape(Engine.CURSOR_COLORS[index], 30, MUTED),
            )).apply {
                val inset = ui.dp(4)
                setLayerInset(1, inset, inset, inset, inset)
            }
        }
    }

    private fun Ui.buildClipboard(page: LinearLayout) {
        val panel = card(page, "الحافظة والتاتش باد")
        add(panel, toggle("مزامنة الحافظة تلقائي", Engine.clipboardSync) { Engine.clipboardSync = it }, 4)
        add(panel, button("ابعت الحافظة للأجهزة") {
            val text = clipboard.primaryClip?.takeIf { it.itemCount > 0 }
                ?.getItemAt(0)?.coerceToText(this@MainActivity)?.toString()
            if (text.isNullOrEmpty()) {
                toast("الحافظة فاضية")
            } else if (Engine.peerList.isEmpty()) {
                toast("مفيش أجهزة متصلة")
            } else {
                Engine.shareClipboard(text, force = true)
                toast("اتبعت")
            }
        }, 4)
        add(panel, slider("سرعة التاتش باد", 0.5f, 3f, Engine.touchpadSpeed) { Engine.touchpadSpeed = it }, 16)
    }

    private fun Ui.buildNetwork(page: LinearLayout) {
        val panel = card(page, "الشبكة")
        add(panel, toggle("دوّر تلقائي لما مفيش أجهزة متصلة", Engine.autoScan) { Engine.autoScan = it }, 4)
        logButton = button("سجل التشخيص ▾") { setLogOpen(logPanel.visibility != View.VISIBLE) }
        add(panel, logButton, 4)
        logPanel = column().apply { visibility = View.GONE }
        logText = text("", 12f).apply {
            typeface = Typeface.MONOSPACE
            textDirection = View.TEXT_DIRECTION_FIRST_STRONG
            gravity = Gravity.LEFT or Gravity.TOP
            setPadding(dp(10), dp(8), dp(10), dp(8))
        }
        logScroll = ScrollView(this@MainActivity).apply {
            background = shape(FIELD, stroke = BORDER)
            isNestedScrollingEnabled = true
            addView(logText)
        }
        logPanel.addView(logScroll, LinearLayout.LayoutParams(MATCH_PARENT, dp(176)))
        add(logPanel, button("نسخ السجل") {
            val lines = Engine.logSnapshot.takeLast(40)
            if (lines.isEmpty()) toast("السجل فاضي") else copy("سجل التشخيص", lines.joinToString("\n"))
        }, 6)
        add(panel, logPanel, 6)

        add(panel, text("لو الأجهزة مش ظاهرة", 15f, TEXT, bold = true), 14)
        for (tip in listOf(
            "خلّي الأجهزة على نفس شبكة الواي فاي وبنفس كود الاقتران.",
            "على الكمبيوتر، دوس «دوّر في الشبكة».",
            "لو عزل الأجهزة (AP/client isolation) شغّال في الراوتر، اقفله.",
            "لو جدار الحماية بتاع Avast أو McAfee أو أي برنامج تاني شغّال، اسمح لـ EdgeHop فيه.",
        )) add(panel, text("•  $tip", 13f), 6)
    }

    private fun setLogOpen(open: Boolean) {
        logPanel.visible(open)
        logButton.text = if (open) "سجل التشخيص ▴" else "سجل التشخيص ▾"
        if (open) renderLog(follow = true)
    }

    private fun renderLog(follow: Boolean = false) {
        if (logPanel.visibility != View.VISIBLE) return
        val stickToEnd = follow || !logScroll.canScrollVertically(1)
        val lines = Engine.logSnapshot.takeLast(40).joinToString("\n").ifEmpty { "مفيش أحداث في السجل لسه." }
        if (logText.text != lines) logText.text = lines
        if (stickToEnd) logScroll.post { logScroll.scrollTo(0, logText.height) }
    }

    private fun a11yEnabled(): Boolean {
        val enabled = Settings.Secure.getString(contentResolver, Settings.Secure.ENABLED_ACCESSIBILITY_SERVICES)
        val service = ComponentName(this, EdgeHopService::class.java)
        return enabled?.split(':')?.any { ComponentName.unflattenFromString(it) == service } == true
    }

    private fun renderNetwork() {
        val peers = Engine.peerList
        val fingerprint = Engine.fingerprint
        val scanning = Engine.scanning
        val address = Engine.lanIp
        val statusColor = when {
            !serviceEnabled -> RED
            peers.isNotEmpty() -> GREEN
            else -> AMBER
        }
        if (statusLabel.currentTextColor != statusColor) {
            status.background = ui.shape((statusColor and 0xFFFFFF) or 0x24000000, 30)
            dot.background = ui.shape(statusColor, 30)
            statusLabel.setTextColor(statusColor)
        }
        statusLabel.updateText(when {
            !serviceEnabled -> "الخدمة مش مفعّلة"
            peers.size == 1 -> "متصل بجهاز واحد"
            peers.size == 2 -> "متصل بجهازين"
            peers.isNotEmpty() -> "متصل بـ ${peers.size} أجهزة"
            address.isEmpty() -> "مش متوصل بواي فاي"
            else -> "بيدوّر على أجهزة…"
        })
        val shownAddress = if (address.isEmpty()) "مش متوصل بواي فاي" else "\u2066$address\u2069"
        ipValue.updateText("IP الموبايل: $shownAddress")
        ipValue.isClickable = address.isNotEmpty()
        ipValue.isLongClickable = address.isNotEmpty()
        fingerprintValue.updateText("بصمة الكود: ${fingerprint.ifEmpty { "…" }}")
        scanButton.isEnabled = !scanning
        scanButton.updateText(if (scanning) "بيدوّر…" else "دوّر في الشبكة")
        scanSpinner.visible(scanning)
        val result = Engine.scanFound
        scanResult.visible(!scanning && result.isNotEmpty())
        scanResult.updateText("البحث لقى أجهزة على: $result")
        val error = Engine.lastError
        networkError.visible(error.isNotEmpty())
        networkError.updateText("آخر خطأ: $error")

        val linked = peers.map { p ->
            val state = when (p.id) {
                Engine.controllerId -> "بيتحكم في الموبايل دلوقتي"
                Engine.remoteId -> "بتتحكم فيه بالتاتش باد"
                else -> "متصل"
            }
            Device(p.id, p.name, p.os, p.remote.address.hostAddress.orEmpty(), state, true)
        }
        val linkedIds = linked.mapTo(hashSetOf()) { it.id }
        val seen = Engine.seenList.filter { it.id !in linkedIds }.map {
            val state = if (it.fingerprint == fingerprint) "⏳ بيتصل…" else "⚠ كود اقتران مختلف"
            Device(it.id, it.name, it.os, it.address.hostAddress.orEmpty(), state, false)
        }
        renderDevices(linked.sortedBy { it.id } + seen.sortedBy { it.id })
        for (peer in peers) {
            val latency = peer.rttMs
            val label = latencyChips[peer.id] ?: continue
            label.visible(latency >= 0)
            if (latency < 0) continue
            val color = when {
                latency < 10 -> GREEN
                latency < 40 -> AMBER
                else -> RED
            }
            if (label.currentTextColor != color) {
                label.setTextColor(color)
                label.background = ui.shape((color and 0xFFFFFF) or 0x20000000, 30)
            }
            label.updateText("${latency.roundToInt()} مللي ثانية")
        }
        renderManualPeers()
        renderLog()
    }

    private data class Device(
        val id: String, val name: String, val os: Int, val address: String, val state: String, val linked: Boolean,
    )

    private fun renderDevices(list: List<Device>) = with(ui) {
        if (list == shownDevices) return@with
        shownDevices = list
        devices.removeAllViews()
        latencyChips.clear()
        if (list.isEmpty()) {
            add(devices, column().apply {
                background = shape(FIELD, 16, BORDER)
                setPadding(dp(12), dp(12), dp(12), dp(12))
                add(this, text("⌁", 28f, LILAC).apply { gravity = Gravity.CENTER })
                add(this, text("لسه مفيش أجهزة هنا", 15f, TEXT, bold = true).apply { gravity = Gravity.CENTER })
                add(this, text("شغّل EdgeHop على الكمبيوتر بنفس الكود، وخلّي الجهازين على نفس الواي فاي.", 13f).apply {
                    gravity = Gravity.CENTER
                }, 4)
            }, 10)
        }
        for (device in list) {
            val tile = column().apply {
                background = shape(FIELD, 16, BORDER)
                setPadding(dp(10), dp(10), dp(10), dp(10))
            }
            val heading = row()
            heading.addView(text(if (device.os == Os.WINDOWS) "💻" else "📱", 20f, TEXT).apply {
                gravity = Gravity.CENTER
                background = shape(TINT, 12)
                importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
            }, LinearLayout.LayoutParams(dp(42), dp(42)))
            val identity = column()
            add(identity, text(device.name, 16f, TEXT, bold = true))
            add(identity, text(device.state, 13f, if (device.linked) GREEN else AMBER))
            weight(heading, identity, 10)
            add(tile, heading)

            val details = row()
            weight(details, text(device.address, 13f).apply {
                typeface = Typeface.MONOSPACE
                textDirection = View.TEXT_DIRECTION_LTR
            })
            if (device.linked) {
                val latency = chip("", MUTED)
                latencyChips[device.id] = latency
                details.addView(latency)
            }
            add(tile, details, 6)
            if (device.linked) add(tile, button("تاتش باد") {
                startActivity(Intent(this@MainActivity, TouchpadActivity::class.java).putExtra("id", device.id))
            }, 8)
            add(devices, tile, 8)
        }
    }

    private fun renderManualPeers(): Unit = with(ui) {
        val peers = Engine.manualPeers
        if (peers == shownManual) return@with
        shownManual = peers
        savedPeers.removeAllViews()
        if (peers.isNotEmpty()) add(savedPeers, text("عناوين محفوظة", 13f), 10)
        for (endpoint in peers.sorted()) {
            add(savedPeers, button("✕  $endpoint") {
                Engine.forgetManual(endpoint)
                renderManualPeers()
            }.apply { contentDescription = "شيل العنوان $endpoint" }, 4, WRAP_CONTENT)
        }
    }

    private fun copy(label: String, value: String, sensitive: Boolean = false) {
        val clip = ClipData.newPlainText(label, value)
        if (sensitive && Build.VERSION.SDK_INT >= 33) clip.description.extras = PersistableBundle().apply {
            putBoolean(ClipDescription.EXTRA_IS_SENSITIVE, true)
        }
        clipboard.setPrimaryClip(clip)
        if (Build.VERSION.SDK_INT < 33) toast("اتنسخ")
    }

    private fun View.visible(show: Boolean) {
        visibility = if (show) View.VISIBLE else View.GONE
    }

    private fun TextView.updateText(value: String) {
        if (text != value) text = value
    }

    private fun toast(message: String) = Toast.makeText(this, message, Toast.LENGTH_SHORT).show()
}
