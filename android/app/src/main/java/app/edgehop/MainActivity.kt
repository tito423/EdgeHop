package app.edgehop

import android.app.Activity
import android.content.ClipboardManager
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.text.InputType
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.SeekBar
import android.widget.TextView
import android.widget.Toast
import java.net.Inet4Address
import java.net.NetworkInterface

class MainActivity : Activity() {
    private lateinit var a11yCard: LinearLayout
    private lateinit var a11yText: TextView
    private lateinit var fpText: TextView
    private lateinit var devices: LinearLayout
    private lateinit var statusText: TextView
    private val dp get() = resources.displayMetrics.density
    private val refresh: () -> Unit = { renderDevices() }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        Engine.init(this)
        Engine.start()
        window.decorView.layoutDirection = View.LAYOUT_DIRECTION_RTL

        val col = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(px(16), px(20), px(16), px(24))
            layoutDirection = View.LAYOUT_DIRECTION_RTL
        }
        setContentView(ScrollView(this).apply { addView(col); setBackgroundColor(Color.rgb(246, 247, 250)) })

        col.addView(text("EdgeHop", 26f, bold = true, color = Color.rgb(37, 99, 235)))
        col.addView(text("ماوس وكيبورد اللاب يتحكموا في الموبايل — وكأنه شاشة جنبه.", 14f, color = Color.DKGRAY))

        // --- accessibility status
        a11yCard = card(col)
        a11yText = text("", 15f)
        a11yCard.addView(a11yText)
        a11yCard.addView(button("فعّل خدمة EdgeHop") { startActivity(Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)) })
        if (Build.VERSION.SDK_INT >= 33) {
            a11yCard.addView(text("لو الخيار رمادي ومكتوب \"إعداد مقيد\": افتح معلومات التطبيق ← ⋮ ← \"السماح بالإعدادات المقيدة\" وبعدين ارجع فعّل الخدمة.", 12f, color = Color.GRAY))
            a11yCard.addView(button("معلومات التطبيق") {
                startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:$packageName")))
            })
        }

        // --- identity
        val idCard = card(col)
        idCard.addView(text("اسم الموبايل", 13f, color = Color.GRAY))
        val name = edit(Engine.name)
        idCard.addView(name)
        idCard.addView(text("كود الاقتران (نفس الكود على كل الأجهزة)", 13f, color = Color.GRAY))
        val code = edit(Engine.code).apply { typeface = Typeface.MONOSPACE; inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_CHARACTERS }
        idCard.addView(code)
        fpText = text("", 12f, color = Color.GRAY)
        idCard.addView(fpText)
        idCard.addView(row(
            button("حفظ") {
                if (Crypto.normalize(code.text.toString()).length < 6) {
                    toast("الكود لازم يكون 6 حروف/أرقام على الأقل"); return@button
                }
                Engine.setName(name.text.toString().trim())
                if (code.text.toString() != Engine.code) Engine.changeCode(code.text.toString().trim())
                toast("اتحفظ")
            },
            button("كود جديد") { code.setText(Crypto.newCode()) },
        ))

        // --- speed
        val speedCard = card(col)
        val speedLabel = text("", 13f, color = Color.GRAY)
        speedCard.addView(speedLabel)
        fun showSpeed() { speedLabel.text = "سرعة المؤشر على الموبايل: ×%.1f".format(Engine.cursorSpeed) }
        showSpeed()
        speedCard.addView(SeekBar(this).apply {
            max = 35
            progress = ((Engine.cursorSpeed - 0.5f) * 10).toInt()
            setOnSeekBarChangeListener(object : SeekBar.OnSeekBarChangeListener {
                override fun onProgressChanged(s: SeekBar?, p: Int, fromUser: Boolean) { Engine.cursorSpeed = 0.5f + p / 10f; showSpeed() }
                override fun onStartTrackingTouch(s: SeekBar?) {}
                override fun onStopTrackingTouch(s: SeekBar?) {}
            })
        })

        // --- devices
        val devCard = card(col)
        devCard.addView(text("الأجهزة", 16f, bold = true))
        statusText = text("", 12f, color = Color.GRAY)
        devCard.addView(statusText)
        devices = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        devCard.addView(devices)
        val ip = edit("").apply { hint = "IP الكمبيوتر، مثلًا 192.168.1.20"; inputType = InputType.TYPE_CLASS_TEXT }
        devCard.addView(ip)
        devCard.addView(button("اتصال يدوي") {
            val host = ip.text.toString().trim()
            if (host.isEmpty()) return@button
            Engine.manualPeers = Engine.manualPeers + host
            Engine.connect(host.substringBefore(':'), host.substringAfter(':', "${Engine.TCP_PORT}").toIntOrNull() ?: Engine.TCP_PORT)
            toast("بيحاول يتصل…")
        })

        // --- clipboard
        val clipCard = card(col)
        clipCard.addView(text("الحافظة", 16f, bold = true))
        clipCard.addView(text("اللي تنسخه على الكمبيوتر بيوصل هنا تلقائي. للعكس دوس الزرار ده (أو شارك أي نص مع EdgeHop).", 12f, color = Color.GRAY))
        clipCard.addView(button("ابعت الحافظة للأجهزة") {
            val cm = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
            val t = cm.primaryClip?.takeIf { it.itemCount > 0 }?.getItemAt(0)?.coerceToText(this)?.toString()
            if (t.isNullOrEmpty()) toast("الحافظة فاضية") else { Engine.shareClipboard(t); toast("اتبعت") }
        })
    }

    override fun onResume() {
        super.onResume()
        Engine.addListener(refresh)
        renderAll()
    }

    override fun onPause() {
        super.onPause()
        Engine.removeListener(refresh)
    }

    private fun a11yEnabled(): Boolean {
        val flat = Settings.Secure.getString(contentResolver, Settings.Secure.ENABLED_ACCESSIBILITY_SERVICES) ?: return false
        val me = ComponentName(this, EdgeHopService::class.java).flattenToString()
        return flat.split(':').any { it.equals(me, ignoreCase = true) }
    }

    private fun renderAll() {
        val on = a11yEnabled()
        a11yText.text = if (on) "✅ الخدمة شغالة — الموبايل جاهز يستقبل الماوس والكيبورد." else
            "⚠ لازم تفعّل خدمة EdgeHop في إمكانية الوصول عشان المؤشر والضغط والكتابة يشتغلوا على الموبايل."
        (a11yCard.background as GradientDrawable).setColor(if (on) Color.rgb(236, 253, 243) else Color.rgb(255, 247, 237))
        a11yCard.getChildAt(1).visibility = if (on) View.GONE else View.VISIBLE
        renderDevices()
    }

    private fun renderDevices() {
        fpText.text = "بصمة الكود: ${Engine.fingerprint.ifEmpty { "…" }}   •   IP الموبايل: ${localIp()}"
        devices.removeAllViews()
        val peers = Engine.peerList
        for (p in peers) {
            val state = when {
                Engine.controllerId == p.id -> "🖱 بيتحكم في الموبايل دلوقتي"
                Engine.remoteId == p.id -> "🖐 بتتحكم فيه باللمس"
                else -> "✅ متصل"
            }
            val rtt = if (p.rttMs < 0) "" else " • %.0f ms".format(p.rttMs)
            val r = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(0, px(8), 0, px(8)) }
            r.addView(text("${if (p.os == Os.WINDOWS) "💻" else "📱"}  ${p.name}", 15f, bold = true))
            r.addView(text("$state$rtt • ${p.remote.address.hostAddress}", 12f, color = Color.GRAY))
            r.addView(button("استخدم الموبايل كتاتش باد") {
                startActivity(Intent(this, TouchpadActivity::class.java).putExtra("id", p.id))
            })
            devices.addView(r)
        }
        for (s in Engine.seenList.filter { s -> peers.none { it.id == s.id } }) {
            val state = if (s.fingerprint == Engine.fingerprint) "⏳ بيتصل…" else "⚠ كود اقتران مختلف"
            devices.addView(text("${s.name} — $state", 14f).apply { setPadding(0, px(6), 0, px(6)) })
        }
        statusText.text = when {
            peers.isNotEmpty() -> "${peers.size} جهاز متصل"
            Engine.lastError.isNotEmpty() -> "بيدوّر على أجهزة… (آخر خطأ: ${Engine.lastError})"
            else -> "بيدوّر على أجهزة في نفس الواي فاي… شغّل EdgeHop على الكمبيوتر بنفس الكود."
        }
    }

    private fun localIp(): String = try {
        NetworkInterface.getNetworkInterfaces().toList().filter { it.isUp && !it.isLoopback }
            .flatMap { it.inetAddresses.toList() }.firstOrNull { it is Inet4Address }?.hostAddress ?: "—"
    } catch (_: Exception) { "—" }

    // ------------------------------------------------------------------ tiny view helpers

    private fun px(v: Int) = (v * dp).toInt()

    private fun text(s: String, size: Float, bold: Boolean = false, color: Int = Color.rgb(20, 20, 30)) = TextView(this).apply {
        text = s; textSize = size; setTextColor(color)
        if (bold) setTypeface(typeface, Typeface.BOLD)
        setPadding(0, px(4), 0, px(4))
        textAlignment = View.TEXT_ALIGNMENT_VIEW_START
    }

    private fun edit(value: String) = EditText(this).apply { setText(value); setSingleLine(); textSize = 16f }

    private fun button(label: String, onClick: () -> Unit) = Button(this).apply {
        text = label; isAllCaps = false; setOnClickListener { onClick() }
    }

    private fun row(vararg views: View) = LinearLayout(this).apply {
        orientation = LinearLayout.HORIZONTAL; gravity = Gravity.START
        views.forEach { addView(it, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f)) }
    }

    private fun card(parent: LinearLayout) = LinearLayout(this).apply {
        orientation = LinearLayout.VERTICAL
        setPadding(px(14), px(12), px(14), px(12))
        background = GradientDrawable().apply { setColor(Color.WHITE); cornerRadius = 14 * dp; setStroke(px(1), Color.rgb(226, 230, 238)) }
        parent.addView(this, LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT).apply { topMargin = px(12) })
    }

    private fun toast(s: String) = Toast.makeText(this, s, Toast.LENGTH_SHORT).show()

}
