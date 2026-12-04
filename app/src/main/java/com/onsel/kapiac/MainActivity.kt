package com.onsel.kapiac

import android.app.Activity
import android.app.AlertDialog
import android.appwidget.AppWidgetManager
import android.content.ComponentName
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.text.InputType
import android.view.Gravity
import android.view.HapticFeedbackConstants
import android.view.View
import android.widget.Button
import android.widget.EditText
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast

/** DOSBİL iç ünitesi (paylaşılan cihaz) */
const val VARSAYILAN_SERI = "Q15726805"

class MainActivity : Activity() {

    private val C_BG = Color.parseColor("#14181F")
    private val C_KART = Color.parseColor("#20252E")
    private val C_TXT = Color.parseColor("#EBEEF3")
    private val C_DIM = Color.parseColor("#969EAA")
    private val C_ACC = Color.parseColor("#0A5CFF")
    private val C_OK = Color.parseColor("#3CC878")
    private val C_ERR = Color.parseColor("#FF5A5A")

    private lateinit var ayar: Ayar
    private val ui = Handler(Looper.getMainLooper())
    private var hc: HikConnect? = null
    private var mesgul = false

    private lateinit var kok: LinearLayout
    private lateinit var lblKapi: TextView
    private lateinit var lblDurum: TextView
    private lateinit var btnAc: Button
    private lateinit var btnGoruntu: Button
    private lateinit var resim: ImageView

    override fun onCreate(b: Bundle?) {
        super.onCreate(b)
        ayar = Ayar(this)
        window.statusBarColor = C_BG; window.navigationBarColor = C_BG
        val sc = ScrollView(this).apply { setBackgroundColor(C_BG); isFillViewport = true }
        kok = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(20), dp(24), dp(20), dp(20)) }
        sc.addView(kok); setContentView(sc)
        if (ayar.sifreMd5 == null || ayar.hesap.isEmpty()) girisEkrani() else anaEkran()
    }

    // ---------- Giriş ----------
    private fun girisEkrani() {
        kok.removeAllViews()
        kok.addView(baslik())
        kok.addView(yazi("Telefondaki Hik-Connect hesabınızla giriş yapın.\nŞifrenin kendisi saklanmaz; yalnızca şifreli özeti telefonda tutulur.", C_DIM, 14f).apply { setPadding(0, dp(16), 0, dp(16)) })
        val k = kutu("Kullanıcı adı / e-posta / telefon").apply { setText(ayar.hesap) }
        val s = kutu("Şifre").apply { inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_PASSWORD }
        kok.addView(k); kok.addView(s)
        val durum = yazi("", C_DIM, 14f).apply { setPadding(0, dp(12), 0, 0) }
        val btn = dugme("Giriş", C_ACC, 18f, dp(54))
        btn.setOnClickListener {
            val kul = k.text.toString().trim(); val sif = s.text.toString()
            if (kul.isEmpty() || sif.isEmpty()) { durum.text = "Kullanıcı adı ve şifre girin."; durum.setTextColor(C_ERR); return@setOnClickListener }
            btn.isEnabled = false; durum.text = "Giriş yapılıyor…"; durum.setTextColor(C_ACC)
            val md5 = HikConnect.md5(sif)
            arkada({ HikConnect(kul, md5).also { it.giris() } }, { yeni ->
                if (ayar.hesap != kul) ayar.kapi = null
                ayar.hesap = kul; ayar.sifreMd5 = md5; hc = yeni
                anaEkran(); kapiSec(false)
            }, { e -> btn.isEnabled = true; durum.text = e; durum.setTextColor(C_ERR) })
        }
        kok.addView(bosluk(16)); kok.addView(btn); kok.addView(durum)
    }

    // ---------- Ana ekran ----------
    private fun anaEkran() {
        kok.removeAllViews()
        kok.addView(baslik())
        lblKapi = yazi(ayar.kapi?.ad ?: "Kapı seçilmedi", C_DIM, 14f).apply { setPadding(0, dp(4), 0, dp(20)) }
        kok.addView(lblKapi)

        btnAc = dugme("KAPIYI AÇ", C_ACC, 26f, dp(120))
        btnAc.setOnClickListener { it.performHapticFeedback(HapticFeedbackConstants.LONG_PRESS); kapiyiAc() }
        kok.addView(btnAc)

        kok.addView(bosluk(16))
        resim = ImageView(this).apply {
            adjustViewBounds = true; scaleType = ImageView.ScaleType.FIT_CENTER
            background = yuvarlak(C_KART, dp(14)); minimumHeight = dp(180)
            clipToOutline = true
        }
        kok.addView(resim, LinearLayout.LayoutParams(-1, -2))
        kok.addView(bosluk(10))
        btnGoruntu = dugme("Görüntü Al", C_KART, 16f, dp(50))
        btnGoruntu.setOnClickListener { goruntuAl() }
        kok.addView(btnGoruntu)

        lblDurum = yazi("", C_DIM, 14f).apply { setPadding(0, dp(12), 0, dp(12)) }
        kok.addView(lblDurum)

        val alt = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        fun link(t: String, f: () -> Unit) = yazi(t, C_ACC, 14f).apply {
            setPadding(0, dp(8), dp(18), dp(8)); setOnClickListener { f() }
        }
        alt.addView(link("Kapı seç") { kapiSec(true) })
        alt.addView(link("Elle") { elleEkle() })
        alt.addView(link("Widget ekle") { widgetEkle() })
        alt.addView(link("Kod") { dogrulamaSor(null) })
        alt.addView(link("Çıkış") { cikisSor() })
        alt.addView(link("Hakkında") { hakkinda() })
        kok.addView(android.widget.HorizontalScrollView(this).apply { isHorizontalScrollBarEnabled = false; addView(alt) })

        if (ayar.kapi == null && hc != null) kapiSec(false)
    }

    private fun istemci(): HikConnect? { if (hc == null) hc = ayar.istemci(); return hc }

    private fun kapiyiAc() {
        val k = ayar.kapi ?: return kapiSec(true)
        val c = istemci() ?: return girisEkrani()
        if (mesgul) return
        btnAc.text = "Açılıyor…"; durum("Kapı açılıyor…", C_ACC)
        arkada({ c.kapiAc(k) }, {
            durum("Kapı açıldı ✓", C_OK)
            btnAc.text = "AÇILDI ✓"; btnAc.background = yuvarlak(C_OK, dp(18))
            ui.postDelayed({ btnAc.text = "KAPIYI AÇ"; btnAc.background = yuvarlak(C_ACC, dp(18)) }, 2500)
        }, { e -> btnAc.text = "KAPIYI AÇ"; durum(e, C_ERR) })
    }

    private fun goruntuAl() {
        val k = ayar.kapi ?: return kapiSec(true)
        val c = istemci() ?: return girisEkrani()
        if (mesgul) return
        btnGoruntu.text = "Görüntü alınıyor…"; durum("Görüntü isteniyor (birkaç saniye sürer)…", C_ACC)
        val kod = ayar.dogrulama
        arkada({ c.goruntu(k, kod) }, { bmp ->
            btnGoruntu.text = "Görüntü Al"; resim.setImageBitmap(bmp); durum("Görüntü alındı.", C_OK)
        }, { e ->
            btnGoruntu.text = "Görüntü Al"; durum(e, C_ERR)
            if (e.contains("doğrulama kodu")) dogrulamaSor { goruntuAl() }
        })
    }

    private fun kapiSec(elle: Boolean) {
        val c = istemci() ?: return girisEkrani()
        durum("Cihazlar alınıyor…", C_ACC)
        arkada({ c.kapilar() }, { liste ->
            if (liste.isEmpty()) { sec(Kapi(VARSAYILAN_SERI, 1, 0, "Dosbil Kapı ($VARSAYILAN_SERI)", false)); return@arkada }
            if (liste.size == 1 && !elle) { sec(liste[0]); return@arkada }
            AlertDialog.Builder(this).setTitle("Kapıyı seçin")
                .setItems(liste.map { it.ad }.toTypedArray()) { _, i -> sec(liste[i]) }
                .setNeutralButton("Seri no ile ekle") { _, _ -> elleEkle() }
                .setNegativeButton("İptal", null).show()
            durum("", C_DIM)
        }, { e -> durum(e, C_ERR) })
    }

    /** Paylaşılan cihaz listede yoksa iç ünitenin seri numarasıyla elle ekleme. */
    private fun elleEkle() {
        val v = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(20), dp(8), dp(20), 0) }
        val seri = kutu("Seri no (ör. Q15726805)").apply {
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_CHARACTERS
            setText(ayar.kapi?.seri ?: VARSAYILAN_SERI)
        }
        val kanal = kutu("Kanal").apply { inputType = InputType.TYPE_CLASS_NUMBER; setText((ayar.kapi?.kanal ?: 1).toString()) }
        v.addView(seri); v.addView(kanal)
        AlertDialog.Builder(this).setTitle("Kapıyı elle ekle")
            .setMessage("İç ünite → Ayarlar → Cihaz Bilgisi → Seri No. Kanal genelde 1.")
            .setView(v).setPositiveButton("Kaydet") { _, _ ->
                val s = seri.text.toString().trim().uppercase()
                val k = kanal.text.toString().trim().toIntOrNull()?.takeIf { it > 0 } ?: 1
                if (s.length >= 5) sec(Kapi(s, k, 0, "Kapı ($s) — Kanal $k", false))
            }.setNegativeButton("İptal", null).show()
    }

    private fun sec(k: Kapi) {
        ayar.kapi = k; lblKapi.text = k.ad; durum("Kapı seçildi.", C_OK)
        KapiWidget.guncelle(this)
    }

    private fun dogrulamaSor(sonra: (() -> Unit)?) {
        val e = kutu("ABCDEF").apply { inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_CHARACTERS }
        AlertDialog.Builder(this).setTitle("Doğrulama kodu")
            .setMessage("Görüntü şifreliyse cihaz etiketindeki doğrulama kodu gerekir (genelde 6 büyük harf).")
            .setView(e).setPositiveButton("Kaydet") { _, _ ->
                val v = e.text.toString().trim().uppercase()
                if (v.isNotEmpty()) { ayar.dogrulama = v; sonra?.invoke() }
            }.setNegativeButton("İptal", null).show()
    }

    private fun widgetEkle() {
        val m = getSystemService(AppWidgetManager::class.java)
        if (Build.VERSION.SDK_INT >= 26 && m != null && m.isRequestPinAppWidgetSupported) {
            m.requestPinAppWidget(ComponentName(this, KapiWidget::class.java), null, null)
        } else Toast.makeText(this, "Ana ekranda boş yere basılı tutun → Widget'lar → Kapı Aç", Toast.LENGTH_LONG).show()
    }

    private fun cikisSor() {
        AlertDialog.Builder(this).setMessage("Hesaptan çıkılsın mı? Widget çalışmaz hale gelir.")
            .setPositiveButton("Çıkış") { _, _ -> ayar.cikis(); hc = null; KapiWidget.guncelle(this); girisEkrani() }
            .setNegativeButton("İptal", null).show()
    }

    private fun hakkinda() {
        val v = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; gravity = Gravity.CENTER_HORIZONTAL; setPadding(dp(20), dp(20), dp(20), dp(8)) }
        v.addView(ImageView(this).apply { setImageResource(R.mipmap.ic_launcher) }, LinearLayout.LayoutParams(dp(72), dp(72)))
        v.addView(TextView(this).apply { text = "Kapı Aç"; textSize = 20f; typeface = Typeface.DEFAULT_BOLD; gravity = Gravity.CENTER; setPadding(0, dp(10), 0, 0) })
        v.addView(TextView(this).apply { text = "Sürüm " + packageManager.getPackageInfo(packageName, 0).versionName; gravity = Gravity.CENTER })
        v.addView(TextView(this).apply { text = "Hazırlayan: Önsel Özden"; textSize = 16f; typeface = Typeface.DEFAULT_BOLD; gravity = Gravity.CENTER; setPadding(0, dp(12), 0, 0) })
        AlertDialog.Builder(this).setView(v).setPositiveButton("Tamam", null).show()
    }

    // ---------- Yardımcılar ----------
    private fun <T> arkada(is_: () -> T, ok: (T) -> Unit, hata: (String) -> Unit) {
        mesgul = true
        Thread {
            try { val r = is_(); ui.post { mesgul = false; ok(r) } }
            catch (e: Exception) { ui.post { mesgul = false; hata(e.message ?: "Bağlantı hatası") } }
        }.start()
    }

    private fun durum(s: String, renk: Int) { lblDurum.text = s; lblDurum.setTextColor(renk) }
    private fun dp(v: Int) = (v * resources.displayMetrics.density).toInt()
    private fun bosluk(h: Int) = View(this).apply { layoutParams = LinearLayout.LayoutParams(1, dp(h)) }
    private fun yuvarlak(renk: Int, r: Int) = GradientDrawable().apply { setColor(renk); cornerRadius = r.toFloat() }
    private fun yazi(t: String, renk: Int, size: Float) = TextView(this).apply { text = t; setTextColor(renk); textSize = size }
    private fun kutu(ipucu: String) = EditText(this).apply {
        hint = ipucu; setTextColor(C_TXT); setHintTextColor(C_DIM); isSingleLine = true
        background = yuvarlak(C_KART, dp(10)); setPadding(dp(14), dp(12), dp(14), dp(12))
        layoutParams = LinearLayout.LayoutParams(-1, -2).apply { topMargin = dp(8) }
    }
    private fun dugme(t: String, renk: Int, size: Float, h: Int) = Button(this).apply {
        text = t; textSize = size; setTextColor(Color.WHITE); typeface = Typeface.DEFAULT_BOLD; isAllCaps = false
        background = yuvarlak(renk, dp(18)); stateListAnimator = null
        layoutParams = LinearLayout.LayoutParams(-1, h)
    }
    private fun baslik() = LinearLayout(this).apply {
        orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL
        addView(ImageView(context).apply { setImageResource(R.mipmap.ic_launcher) }, LinearLayout.LayoutParams(dp(44), dp(44)))
        addView(TextView(context).apply { text = "Kapı Aç"; textSize = 24f; setTextColor(C_TXT); typeface = Typeface.DEFAULT_BOLD; setPadding(dp(12), 0, 0, 0) })
    }
}
