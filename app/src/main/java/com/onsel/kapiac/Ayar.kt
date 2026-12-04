package com.onsel.kapiac

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/** Ayarlar. Şifre düz yazılmaz: yalnızca MD5'i, Android Keystore anahtarıyla şifrelenip saklanır. */
class Ayar(ctx: Context) {
    private val p = ctx.getSharedPreferences("kapiac", Context.MODE_PRIVATE)

    var hesap: String
        get() = p.getString("hesap", "") ?: ""
        set(v) = p.edit().putString("hesap", v).apply()

    var sifreMd5: String?
        get() = p.getString("sifre", null)?.let { coz(it) }
        set(v) = p.edit().putString("sifre", v?.let { sifrele(it) }).apply()

    var dogrulama: String?
        get() = p.getString("dogrulama", null)?.let { coz(it) }
        set(v) = p.edit().putString("dogrulama", v?.let { sifrele(it) }).apply()

    var kapi: Kapi?
        get() {
            val s = p.getString("seri", null) ?: return null
            return Kapi(s, p.getInt("kanal", 1), p.getInt("kilit", 0), p.getString("kapiAdi", "Kapı") ?: "Kapı", p.getBoolean("sifreli", false))
        }
        set(k) {
            val e = p.edit()
            if (k == null) e.remove("seri") else e.putString("seri", k.seri).putInt("kanal", k.kanal)
                .putInt("kilit", k.kilit).putString("kapiAdi", k.ad).putBoolean("sifreli", k.sifreli)
            e.apply()
        }

    fun hazir() = hesap.isNotEmpty() && sifreMd5 != null && kapi != null
    fun istemci(): HikConnect? { val m = sifreMd5 ?: return null; return if (hesap.isEmpty()) null else HikConnect(hesap, m) }

    fun cikis() { p.edit().clear().apply() }

    // ---- Android Keystore ----
    private fun anahtar(): SecretKey {
        val ks = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        (ks.getEntry("kapiac", null) as? KeyStore.SecretKeyEntry)?.let { return it.secretKey }
        val g = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
        g.init(KeyGenParameterSpec.Builder("kapiac", KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
            .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build())
        return g.generateKey()
    }
    private fun sifrele(s: String): String {
        val c = Cipher.getInstance("AES/GCM/NoPadding"); c.init(Cipher.ENCRYPT_MODE, anahtar())
        return Base64.encodeToString(c.iv + c.doFinal(s.toByteArray()), Base64.NO_WRAP)
    }
    private fun coz(s: String): String? = try {
        val b = Base64.decode(s, Base64.NO_WRAP)
        val c = Cipher.getInstance("AES/GCM/NoPadding")
        c.init(Cipher.DECRYPT_MODE, anahtar(), GCMParameterSpec(128, b, 0, 12))
        String(c.doFinal(b, 12, b.size - 12))
    } catch (e: Exception) { null }
}
