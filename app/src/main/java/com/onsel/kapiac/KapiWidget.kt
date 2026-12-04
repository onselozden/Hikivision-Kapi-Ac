package com.onsel.kapiac

import android.app.PendingIntent
import android.appwidget.AppWidgetManager
import android.appwidget.AppWidgetProvider
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.os.Handler
import android.os.Looper
import android.os.VibrationEffect
import android.os.Vibrator
import android.widget.RemoteViews
import android.widget.Toast

/** 1x1 küçük widget: dokununca kapıyı açar. */
class KapiWidget : AppWidgetProvider() {

    companion object {
        const val AC = "com.onsel.kapiac.AC"
        private const val NORMAL = 0; private const val BEKLE = 1; private const val TAMAM = 2; private const val HATA = 3

        fun guncelle(ctx: Context, durum: Int = NORMAL) {
            val m = AppWidgetManager.getInstance(ctx)
            val ids = m.getAppWidgetIds(ComponentName(ctx, KapiWidget::class.java))
            if (ids.isEmpty()) return
            val v = RemoteViews(ctx.packageName, R.layout.widget)
            v.setImageViewResource(R.id.dugme, when (durum) {
                BEKLE -> R.drawable.w_bekle; TAMAM -> R.drawable.w_tamam; HATA -> R.drawable.w_hata; else -> R.drawable.w_kapi
            })
            val i = Intent(ctx, KapiWidget::class.java).setAction(AC)
            v.setOnClickPendingIntent(R.id.dugme, PendingIntent.getBroadcast(ctx, 0, i,
                PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE))
            m.updateAppWidget(ids, v)
        }
    }

    override fun onUpdate(ctx: Context, m: AppWidgetManager, ids: IntArray) = guncelle(ctx)

    override fun onReceive(ctx: Context, intent: Intent) {
        super.onReceive(ctx, intent)
        if (intent.action != AC) return
        val ayar = Ayar(ctx)
        val kapi = ayar.kapi
        val hc = ayar.istemci()
        if (kapi == null || hc == null) {
            Toast.makeText(ctx, "Önce Kapı Aç uygulamasını açıp giriş yapın.", Toast.LENGTH_LONG).show()
            return
        }
        guncelle(ctx, BEKLE)
        val sonuc = goAsync()
        val ui = Handler(Looper.getMainLooper())
        Thread {
            val hata = try { hc.kapiAc(kapi); null } catch (e: Exception) { e.message ?: "Bağlantı hatası" }
            ui.post {
                if (hata == null) {
                    titret(ctx); guncelle(ctx, TAMAM)
                    Toast.makeText(ctx, "Kapı açıldı ✓", Toast.LENGTH_SHORT).show()
                } else {
                    guncelle(ctx, HATA)
                    Toast.makeText(ctx, "Açılamadı: $hata", Toast.LENGTH_LONG).show()
                }
                sonuc.finish()
                ui.postDelayed({ guncelle(ctx) }, 2500)
            }
        }.start()
    }

    private fun titret(ctx: Context) {
        try {
            val v = ctx.getSystemService(Vibrator::class.java)
            v?.vibrate(VibrationEffect.createOneShot(60, VibrationEffect.DEFAULT_AMPLITUDE))
        } catch (_: Exception) {}
    }
}
