package app.edgehop

import android.app.Activity
import android.app.Application
import android.content.Intent
import android.os.Bundle
import android.widget.Toast

class App : Application() {
    override fun onCreate() {
        super.onCreate()
        Engine.init(this)
        Engine.start()
    }
}

/** "Share → EdgeHop": puts the shared text on the clipboard of every connected device. */
class ShareActivity : Activity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val text = intent?.takeIf { it.action == Intent.ACTION_SEND }?.getStringExtra(Intent.EXTRA_TEXT)
        if (text.isNullOrEmpty()) {
            Toast.makeText(this, "مفيش نص للمشاركة", Toast.LENGTH_SHORT).show()
        } else if (Engine.peerList.isEmpty()) {
            Toast.makeText(this, "مفيش أجهزة متصلة", Toast.LENGTH_SHORT).show()
        } else {
            Engine.shareClipboard(text)
            Toast.makeText(this, "اتبعت لحافظة ${Engine.peerList.size} جهاز", Toast.LENGTH_SHORT).show()
        }
        finish()
    }
}
