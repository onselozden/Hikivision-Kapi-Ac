package com.onsel.kapiac

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL
import java.net.URLEncoder
import java.security.MessageDigest
import javax.crypto.Cipher
import javax.crypto.spec.IvParameterSpec
import javax.crypto.spec.SecretKeySpec

class Kapi(val seri: String, val kanal: Int, val kilit: Int, val ad: String, val sifreli: Boolean)

class DogrulamaGerekli : Exception("Görüntü şifreli; cihazın doğrulama kodu gerekli.")

/** Hik-Connect bulut API'si (telefondaki uygulamanın kullandığı). */
class HikConnect(private val hesap: String, private val sifreMd5: String) {

    private var adres = "https://api.hik-connect.com"
    private var oturum: String? = null
    private var girisZamani = 0L

    companion object {
        const val FEATURE = "deadbeef"
        fun md5(s: String): String =
            MessageDigest.getInstance("MD5").digest(s.toByteArray()).joinToString("") { "%02x".format(it) }
    }

    fun giris() {
        repeat(3) {
            val r = istek("POST", "$adres/v3/users/login/v2",
                "account=" + URLEncoder.encode(hesap, "UTF-8") + "&password=" + sifreMd5, false)
            val kod = kod(r)
            when (kod) {
                1013, 1014, 1226 -> throw Exception("Kullanıcı adı veya şifre yanlış.")
                1015 -> throw Exception("Hik-Connect güvenlik kodu istedi. Hik-Connect uygulamasında bir kez çıkış/giriş yapıp tekrar deneyin.")
            }
            val alan = r.optJSONObject("loginArea")
            val domain = alan?.optString("apiDomain").orEmpty()
            if (kod == 1100 && domain.isNotEmpty()) { adres = "https://$domain"; return@repeat }
            val ses = r.optJSONObject("loginSession")
                ?: throw Exception("Giriş başarısız (kod $kod: ${mesaj(r)})")
            oturum = ses.getString("sessionId")
            girisZamani = System.currentTimeMillis()
            if (domain.isNotEmpty()) adres = "https://$domain"
            return
        }
        throw Exception("Giriş başarısız (bölge yönlendirmesi).")
    }

    private fun kontrol() {
        if (oturum == null || System.currentTimeMillis() - girisZamani > 6 * 3600_000L) giris()
    }

    private fun cagir(yontem: String, yol: String): JSONObject {
        kontrol()
        var r = istek(yontem, adres + yol, null, true)
        if (kod(r) in setOf(401, 1001, 1002, 1003, 1004)) { giris(); r = istek(yontem, adres + yol, null, true) }
        return r
    }

    private fun istek(yontem: String, url: String, govde: String?, oturumlu: Boolean): JSONObject {
        val c = URL(url).openConnection() as HttpURLConnection
        c.requestMethod = yontem
        c.connectTimeout = 15000; c.readTimeout = 20000
        c.setRequestProperty("clientType", "55")
        c.setRequestProperty("lang", "en-US")
        c.setRequestProperty("featureCode", FEATURE)
        if (oturumlu) oturum?.let { c.setRequestProperty("sessionId", it) }
        if (govde != null) {
            c.doOutput = true
            c.setRequestProperty("Content-Type", "application/x-www-form-urlencoded")
            c.outputStream.use { it.write(govde.toByteArray()) }
        } else if (yontem == "PUT" || yontem == "POST") {
            c.doOutput = true; c.setFixedLengthStreamingMode(0); c.outputStream.close()
        }
        val kodHttp = c.responseCode
        if (kodHttp == 401 && oturumlu) { oturum = null; return JSONObject("{\"meta\":{\"code\":401}}") }
        val akim = if (kodHttp >= 400) c.errorStream else c.inputStream
        val t = akim?.bufferedReader()?.use { it.readText() } ?: ""
        return try { JSONObject(t) } catch (e: Exception) { throw Exception("Beklenmeyen yanıt (HTTP $kodHttp)") }
    }

    private fun kod(r: JSONObject) = r.optJSONObject("meta")?.optInt("code", -1) ?: -1
    private fun mesaj(r: JSONObject) = r.optJSONObject("meta")?.optString("message").orEmpty()

    var tani = ""
    private val filtre = "TIME_PLAN,CONNECTION,SWITCH,STATUS,STATUS_EXT,WIFI,NODISTURB,P2P,KMS,HIDDNS"

    /** Kendi + paylaşılan cihazlar: birkaç listeye bakılır, tekrar edenler atlanır. */
    fun kapilar(): List<Kapi> {
        val liste = ArrayList<Kapi>(); val yedek = ArrayList<Kapi>(); val gorulen = HashSet<String>()
        val yollar = listOf(
            "/v3/userdevices/v1/devices/pagelist?groupId=-1&limit=50&filter=$filtre",
            "/v3/userdevices/v1/resources/pagelist?groupId=-1&limit=50&filter=$filtre",
            "/v3/userdevices/v1/devices/pagelist?groupId=-2&limit=50&filter=$filtre",
            "/v3/userdevices/v1/resources/pagelist?groupId=-2&limit=50&filter=$filtre")
        val t = StringBuilder(); var ilkHata: Exception? = null
        yollar.forEachIndexed { y, yol ->
            var offset = 0; var sayi = 0; var devam = true; var kodlar = ""
            try {
                while (devam && offset < 500) {
                    val r = cagir("GET", "$yol&offset=$offset")
                    kodlar = kod(r).toString()
                    sayi += sayfaIsle(r, liste, yedek, gorulen)
                    devam = r.optJSONObject("page")?.optBoolean("hasNext") == true
                    offset += 50
                }
            } catch (e: Exception) { if (y == 0) ilkHata = e; kodlar = "hata" }
            if (y > 0) t.append(" · ")
            t.append('A' + y).append(':').append(kodlar).append('/').append(sayi)
        }
        tani = t.toString()
        if (liste.isEmpty() && yedek.isEmpty()) ilkHata?.let { throw it }
        return liste + yedek
    }

    private fun sayfaIsle(r: JSONObject, liste: MutableList<Kapi>, yedek: MutableList<Kapi>, gorulen: MutableSet<String>): Int {
        var sayi = 0
        val durumlar = r.optJSONObject("statusInfos")
        val adlar = HashMap<String, String>()
        r.optJSONArray("deviceInfos")?.let { cihazlar ->
            for (i in 0 until cihazlar.length()) {
                val c = cihazlar.optJSONObject(i) ?: continue
                val seri = c.optString("deviceSerial"); if (seri.isEmpty()) continue
                val ad = c.optString("name", seri); adlar[seri] = ad; sayi++
                if (!gorulen.add(seri)) continue
                val d = durumlar?.optJSONObject(seri)
                val sifreli = d?.opt("isEncrypt")?.toString().let { it == "1" || it == "true" }
                var bulundu = false
                val ln = d?.optJSONObject("optionals")?.optString("lockNum").orEmpty()
                if (ln.isNotEmpty()) try {
                    val j = JSONObject(ln)
                    for (k in j.keys()) {
                        val kanal = k.toIntOrNull() ?: continue
                        val adet = j.optInt(k, 0)
                        for (n in 0 until adet) {
                            liste.add(Kapi(seri, kanal, n, "$ad — Kanal $kanal" + if (adet > 1) ", Kilit ${n + 1}" else "", sifreli))
                            bulundu = true
                        }
                    }
                } catch (_: Exception) {}
                val tur = c.optString("deviceType")
                if (!bulundu) yedek.add(Kapi(seri, 1, 0, ad + (if (tur.isNotEmpty()) " ($tur)" else "") + " — Kanal 1", sifreli))
            }
        }
        for (anahtar in listOf("resourceInfos", "cameraInfos")) {
            val dizi = r.optJSONArray(anahtar) ?: continue
            for (i in 0 until dizi.length()) {
                val c = dizi.optJSONObject(i) ?: continue
                val seri = c.optString("deviceSerial"); if (seri.isEmpty()) continue
                sayi++
                var kanal = c.optString("localIndex", c.optString("channelNo", "1")).toIntOrNull() ?: 1
                if (kanal < 1) kanal = 1
                if (seri in gorulen || !gorulen.add("$seri#$kanal")) continue
                val ad = c.optString("resourceName").ifEmpty { c.optString("cameraName") }.ifEmpty { adlar[seri] ?: seri }
                yedek.add(Kapi(seri, kanal, 0, "$ad — Kanal $kanal ($seri)", false))
            }
        }
        return sayi
    }

    fun kapiAc(k: Kapi) {
        val r = cagir("PUT", "/v3/devconfig/v1/call/${k.seri}/${k.kanal}/remote/unlock?srcId=1&lockId=${k.kilit}&userType=0")
        val kd = kod(r)
        if (kd == 2003 || kd == 2009) throw Exception("Cihaz çevrimdışı görünüyor.")
        if (kd != 200) throw Exception("Kapı açma reddedildi (kod $kd: ${mesaj(r)})")
        val data = r.optString("data")
        if (data.isNotEmpty()) try {
            val rc = JSONObject(data).opt("rc")?.toString()
            if (rc != null && rc != "1") throw Exception("Cihaz komutu uygulamadı (rc=$rc).")
        } catch (e: org.json.JSONException) {}
    }

    fun goruntu(k: Kapi, dogrulama: String?): Bitmap {
        val r = cagir("PUT", "/v3/devices/security/capture?deviceSerial=${k.seri}&channelNo=${k.kanal}&isEncrypted=${if (k.sifreli) 1 else 0}")
        val url = r.optJSONObject("captureInfo")?.optString("picUrl").orEmpty()
        if (kod(r) != 200 || url.isEmpty()) throw Exception("Görüntü alınamadı (kod ${kod(r)}: ${mesaj(r)})")
        var veri = (URL(url).openConnection() as HttpURLConnection).run {
            connectTimeout = 15000; readTimeout = 20000; inputStream.use { it.readBytes() }
        }
        if (veri.size > 48 && String(veri, 0, 9) == "hikencode") {
            if (dogrulama.isNullOrEmpty()) throw DogrulamaGerekli()
            veri = coz(veri, dogrulama)
        }
        return BitmapFactory.decodeByteArray(veri, 0, veri.size) ?: throw Exception("Görüntü çözülemedi.")
    }

    private fun coz(veri: ByteArray, kod: String): ByteArray {
        val kb = kod.toByteArray(); val key = ByteArray(16); kb.copyInto(key, endIndex = minOf(16, kb.size))
        val iv = ByteArray(16); "01234567".toByteArray().copyInto(iv)
        return try {
            val c = Cipher.getInstance("AES/CBC/PKCS5Padding")
            c.init(Cipher.DECRYPT_MODE, SecretKeySpec(key, "AES"), IvParameterSpec(iv))
            val out = c.doFinal(veri, 48, veri.size - 48)
            if (out.size < 2 || out[0] != 0xFF.toByte() || out[1] != 0xD8.toByte()) throw DogrulamaGerekli()
            out
        } catch (e: DogrulamaGerekli) { throw e } catch (e: Exception) { throw DogrulamaGerekli() }
    }
}
