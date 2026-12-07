using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Kapı Aç")]
[assembly: AssemblyProduct("Kapı Aç")]
[assembly: AssemblyCompany("Önsel Özden")]
[assembly: AssemblyCopyright("Hazırlayan: Önsel Özden")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

static class Program
{
    public const string Ad = "Kapı Aç";
    public const string Surum = "1.1";
    public const string GosterOlay = "KapiAc_OnselOzden_Goster";
    public const string VarsayilanSeri = "Q15726805"; // DOSBİL iç ünite (paylaşılan cihaz)

    [STAThread]
    static void Main(string[] args)
    {
        try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288; }
        catch { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        bool sessiz = false, tepside = false;
        foreach (var a in args)
        {
            var s = a.ToLowerInvariant();
            if (s == "/ac" || s == "-ac") sessiz = true;
            if (s == "/tepsi" || s == "-tepsi") tepside = true;
        }

        // Masaüstü kısayolu: pencere açmadan kapıyı açar
        if (sessiz) { SessizAc(); return; }

        bool yeni;
        using (var m = new Mutex(true, "KapiAc_OnselOzden", out yeni))
        {
            if (!yeni)
            {
                // Zaten çalışıyor: saatin yanındaki programın penceresini öne getir
                if (!tepside) try { EventWaitHandle.OpenExisting(GosterOlay).Set(); } catch { }
                return;
            }
            var olay = new EventWaitHandle(false, EventResetMode.AutoReset, GosterOlay);
            var form = new AnaForm(tepside);
            var t = new Thread(() => { while (true) { olay.WaitOne(); try { form.BeginInvoke((Action)form.DisaridanGoster); } catch { } } });
            t.IsBackground = true; t.Start();
            Application.Run(form);
        }
    }

    static void SessizAc()
    {
        var hes = Ayar.Hesap();
        var c = Ayar.SeciliKilit();
        if (hes == null || c == null)
        {
            MessageBox.Show("Önce programı normal açıp giriş yapın ve kapıyı seçin.", Ad, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            var hc = new HikConnect();
            hc.Giris(hes[0], hes[1]);
            hc.KapiAc(c.Seri, c.Kanal, c.Kilit);
            Bildirim.Goster("Kapı açıldı ✓", c.Ad);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Kapı açılamadı:\n" + ex.Message, Ad, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

// Kısa süreli tepsi balonu (sessiz modda)
static class Bildirim
{
    public static void Goster(string baslik, string metin)
    {
        using (var ni = new NotifyIcon { Icon = Logo.Ikon() ?? SystemIcons.Information, Visible = true })
        {
            ni.ShowBalloonTip(2500, baslik, metin ?? "", ToolTipIcon.Info);
            var t = DateTime.Now;
            while ((DateTime.Now - t).TotalMilliseconds < 2600) { Application.DoEvents(); Thread.Sleep(50); }
            ni.Visible = false;
        }
    }
}

class Tema
{
    public Color Zemin, Kart, Yazi, Soluk, Vurgu, Kenar, Basari, Hata;
    public bool Koyu;
    public static readonly Tema Acik = new Tema { Zemin = Color.FromArgb(245, 247, 250), Kart = Color.White, Yazi = Color.FromArgb(20, 24, 31), Soluk = Color.FromArgb(110, 118, 130), Vurgu = Color.FromArgb(10, 92, 255), Kenar = Color.FromArgb(220, 224, 230), Basari = Color.FromArgb(0, 140, 70), Hata = Color.FromArgb(200, 40, 40), Koyu = false };
    public static readonly Tema KoyuT = new Tema { Zemin = Color.FromArgb(20, 24, 31), Kart = Color.FromArgb(32, 37, 46), Yazi = Color.FromArgb(235, 238, 243), Soluk = Color.FromArgb(150, 158, 170), Vurgu = Color.FromArgb(40, 115, 255), Kenar = Color.FromArgb(55, 62, 74), Basari = Color.FromArgb(60, 200, 120), Hata = Color.FromArgb(255, 90, 90), Koyu = true };
}

static class Logo
{
    static Image img;
    public static Image Al()
    {
        if (img == null)
        {
            var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo96.png");
            if (s != null) img = Image.FromStream(s);
        }
        return img;
    }
    public static Icon Ikon()
    {
        try
        {
            var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.ico");
            if (s != null) return new Icon(s);
        }
        catch { }
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { return null; }
    }
}

class Kapi
{
    public string Seri, Ad;
    public int Kanal, Kilit_;
    public int Kilit { get { return Kilit_; } }
    public bool Sifreli;
    public override string ToString() { return Ad; }
}

// Ayarlar HKCU\Software\KapiAc altında; şifre Windows DPAPI ile (sadece bu kullanıcı çözebilir) saklanır
static class Ayar
{
    const string Yol = @"Software\KapiAc";
    public static string Oku(string ad, string vars)
    {
        try { using (var k = Registry.CurrentUser.OpenSubKey(Yol)) { if (k != null) { var v = k.GetValue(ad) as string; if (v != null) return v; } } } catch { }
        return vars;
    }
    public static void Yaz(string ad, string deger) { try { using (var k = Registry.CurrentUser.CreateSubKey(Yol)) k.SetValue(ad, deger ?? ""); } catch { } }
    public static void Sil(string ad) { try { using (var k = Registry.CurrentUser.CreateSubKey(Yol)) k.DeleteValue(ad, false); } catch { } }

    static readonly byte[] Tuz = Encoding.UTF8.GetBytes("KapiAc-OnselOzden");
    public static string Gizle(string s)
    {
        var b = ProtectedData.Protect(Encoding.UTF8.GetBytes(s), Tuz, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(b);
    }
    public static string Coz(string s)
    {
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), Tuz, DataProtectionScope.CurrentUser)); }
        catch { return null; }
    }

    public static string[] Hesap()
    {
        var k = Oku("Hesap", ""); var s = Coz(Oku("Sifre", ""));
        if (k == "" || string.IsNullOrEmpty(s)) return null;
        return new[] { k, s };
    }
    public static void HesapKaydet(string k, string s) { Yaz("Hesap", k); Yaz("Sifre", Gizle(s)); }
    public static void HesapSil() { Sil("Hesap"); Sil("Sifre"); Sil("Seri"); Sil("DogrulamaKodu"); }

    public static Kapi SeciliKilit()
    {
        var seri = Oku("Seri", "");
        if (seri == "") return null;
        int kanal, kilit;
        int.TryParse(Oku("Kanal", "1"), out kanal);
        int.TryParse(Oku("Kilit", "0"), out kilit);
        return new Kapi { Seri = seri, Kanal = kanal, Kilit_ = kilit, Ad = Oku("KapiAdi", "Kapı"), Sifreli = Oku("Sifreli", "0") == "1" };
    }
    public static void KilitKaydet(Kapi k)
    {
        Yaz("Seri", k.Seri); Yaz("Kanal", k.Kanal.ToString()); Yaz("Kilit", k.Kilit.ToString());
        Yaz("KapiAdi", k.Ad); Yaz("Sifreli", k.Sifreli ? "1" : "0");
    }
    public static string DogrulamaKodu() { var v = Oku("DogrulamaKodu", ""); return v == "" ? null : Coz(v); }
    public static void DogrulamaKaydet(string kod) { Yaz("DogrulamaKodu", Gizle(kod)); }

    const string RunYol = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Baslangicta()
    {
        try { using (var k = Registry.CurrentUser.OpenSubKey(RunYol)) return k != null && k.GetValue("KapiAc") != null; } catch { return false; }
    }
    public static void BaslangicAyarla(bool ac)
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunYol))
            {
                if (ac) k.SetValue("KapiAc", "\"" + Application.ExecutablePath + "\" /tepsi");
                else k.DeleteValue("KapiAc", false);
            }
        }
        catch { }
    }
}

// ------------------------------------------------------------------
// Hik-Connect bulut istemcisi (telefondaki uygulamanın kullandığı API)
// ------------------------------------------------------------------
class HikConnect
{
    const string VarsayilanAdres = "https://api.hik-connect.com";
    const string FeatureCode = "deadbeef";
    string adres = VarsayilanAdres;
    string oturum;
    DateTime girisZamani;
    string hesap, sifre;
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    public bool GirisVar { get { return oturum != null; } }

    public void Giris(string kullanici, string parola)
    {
        hesap = kullanici; sifre = parola;
        string md5;
        using (var h = MD5.Create())
        {
            var b = h.ComputeHash(Encoding.UTF8.GetBytes(parola));
            var sb = new StringBuilder(); foreach (var x in b) sb.Append(x.ToString("x2")); md5 = sb.ToString();
        }
        for (int deneme = 0; deneme < 3; deneme++)
        {
            var r = Istek("POST", adres + "/v3/users/login/v2", "account=" + Uri.EscapeDataString(kullanici) + "&password=" + md5, false);
            int kod = Kod(r);
            if (kod == 1013 || kod == 1014 || kod == 1226) throw new Exception("Kullanıcı adı veya şifre yanlış.");
            if (kod == 1015) throw new Exception("Hik-Connect güvenlik kodu (CAPTCHA) istedi. Telefondaki Hik-Connect'e bir kez çıkış/giriş yapıp tekrar deneyin.");
            var alan = Sozluk(r, "loginArea");
            if (kod == 1100 && alan != null && alan.ContainsKey("apiDomain"))
            {
                adres = "https://" + alan["apiDomain"]; continue;
            }
            var ses = Sozluk(r, "loginSession");
            if (ses == null || !ses.ContainsKey("sessionId"))
                throw new Exception("Giriş başarısız (kod " + kod + ": " + Mesaj(r) + ")");
            oturum = ses["sessionId"] as string;
            girisZamani = DateTime.Now;
            if (alan != null && alan.ContainsKey("apiDomain") && alan["apiDomain"] is string)
            {
                var yeni = "https://" + alan["apiDomain"];
                if (yeni != adres) adres = yeni;
            }
            return;
        }
        throw new Exception("Giriş başarısız (bölge yönlendirmesi).");
    }

    void OturumKontrol()
    {
        if (oturum == null || (DateTime.Now - girisZamani).TotalHours > 6)
        {
            if (hesap == null) throw new Exception("Giriş yapılmadı.");
            Giris(hesap, sifre);
        }
    }

    // Oturum düşerse bir kez yeniden giriş yapıp tekrar dener
    Dictionary<string, object> Cagir(string yontem, string yol, string govde)
    {
        OturumKontrol();
        try
        {
            var r = Istek(yontem, adres + yol, govde, true);
            int k = Kod(r);
            if (k == 401 || k == 1001 || k == 1002 || k == 1003 || k == 1004)
            {
                Giris(hesap, sifre);
                r = Istek(yontem, adres + yol, govde, true);
            }
            return r;
        }
        catch (WebException we)
        {
            var hr = we.Response as HttpWebResponse;
            if (hr != null && hr.StatusCode == HttpStatusCode.Unauthorized)
            {
                Giris(hesap, sifre);
                return Istek(yontem, adres + yol, govde, true);
            }
            throw;
        }
    }

    Dictionary<string, object> Istek(string yontem, string url, string govde, bool oturumlu)
    {
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = yontem;
        req.Timeout = 20000; req.ReadWriteTimeout = 20000;
        req.UserAgent = "KapiAc/1.1";
        req.Headers["clientType"] = "55";
        req.Headers["lang"] = "en-US";
        req.Headers["featureCode"] = FeatureCode;
        if (oturumlu && oturum != null) req.Headers["sessionId"] = oturum;
        if (govde != null)
        {
            var b = Encoding.UTF8.GetBytes(govde);
            req.ContentType = "application/x-www-form-urlencoded";
            req.ContentLength = b.Length;
            using (var s = req.GetRequestStream()) s.Write(b, 0, b.Length);
        }
        else if (yontem == "PUT" || yontem == "POST") req.ContentLength = 0;
        using (var res = (HttpWebResponse)req.GetResponse())
        using (var sr = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
        {
            var t = sr.ReadToEnd();
            try { return Json.Deserialize<Dictionary<string, object>>(t); }
            catch { throw new Exception("Sunucudan beklenmeyen yanıt: " + Kisalt(t)); }
        }
    }

    static string Kisalt(string s) { return s == null ? "" : s.Length > 200 ? s.Substring(0, 200) + "…" : s; }
    static Dictionary<string, object> Sozluk(Dictionary<string, object> d, string ad)
    {
        object o; return d != null && d.TryGetValue(ad, out o) ? o as Dictionary<string, object> : null;
    }
    static int Kod(Dictionary<string, object> r)
    {
        var m = Sozluk(r, "meta"); object o;
        if (m != null && m.TryGetValue("code", out o)) { int k; if (int.TryParse(Convert.ToString(o), out k)) return k; }
        return -1;
    }
    static string Mesaj(Dictionary<string, object> r)
    {
        var m = Sozluk(r, "meta"); object o;
        return m != null && m.TryGetValue("message", out o) ? Convert.ToString(o) : "";
    }
    static Dictionary<string, object> JsonMetin(object o)
    {
        var s = o as string; if (string.IsNullOrEmpty(s)) return null;
        try { return Json.Deserialize<Dictionary<string, object>>(s); } catch { return null; }
    }

    // Hesaptaki kapılar (kilitler) — kilit bilgisi olmayan cihazlar da "kanal 1" olarak listelenir
    public string Tani = "";
    const string Filtre = "TIME_PLAN,CONNECTION,SWITCH,STATUS,STATUS_EXT,WIFI,NODISTURB,P2P,KMS,HIDDNS";

    // Hesaptaki kapılar. Kendi cihazlar + paylaşılan cihazlar için birkaç listeye bakılır.
    public List<Kapi> Kilitler()
    {
        var liste = new List<Kapi>(); var yedek = new List<Kapi>();
        var gorulen = new HashSet<string>();
        var tani = new StringBuilder();
        string[] yollar = {
            "/v3/userdevices/v1/devices/pagelist?groupId=-1&limit=50&filter=" + Filtre,
            "/v3/userdevices/v1/resources/pagelist?groupId=-1&limit=50&filter=" + Filtre,
            "/v3/userdevices/v1/devices/pagelist?groupId=-2&limit=50&filter=" + Filtre,
            "/v3/userdevices/v1/resources/pagelist?groupId=-2&limit=50&filter=" + Filtre,
        };
        Exception ilkHata = null;
        for (int y = 0; y < yollar.Length; y++)
        {
            int offset = 0, sayi = 0; bool devam = true; string kodlar = "";
            try
            {
                while (devam && offset < 500)
                {
                    var r = Cagir("GET", yollar[y] + "&offset=" + offset, null);
                    kodlar = Kod(r).ToString();
                    sayi += SayfaIsle(r, liste, yedek, gorulen);
                    var sayfa = Sozluk(r, "page");
                    object hn; devam = sayfa != null && sayfa.TryGetValue("hasNext", out hn) && hn is bool && (bool)hn;
                    offset += 50;
                }
            }
            catch (Exception ex) { if (ilkHata == null && y == 0) ilkHata = ex; kodlar = "hata"; }
            tani.Append((y == 0 ? "" : " · ") + (char)('A' + y) + ":" + kodlar + "/" + sayi);
        }
        Tani = tani.ToString();
        if (liste.Count == 0 && yedek.Count == 0 && ilkHata != null) throw ilkHata;
        liste.AddRange(yedek);
        return liste;
    }

    int SayfaIsle(Dictionary<string, object> r, List<Kapi> liste, List<Kapi> yedek, HashSet<string> gorulen)
    {
        int sayi = 0;
        var durumlar = Sozluk(r, "statusInfos");
        var adlar = new Dictionary<string, string>();
        object o;
        if (r.TryGetValue("deviceInfos", out o) && o is object[])
            foreach (var x in (object[])o)
            {
                var c = x as Dictionary<string, object>; if (c == null || !c.ContainsKey("deviceSerial")) continue;
                string seri = Convert.ToString(c["deviceSerial"]);
                string ad = c.ContainsKey("name") ? Convert.ToString(c["name"]) : seri;
                adlar[seri] = ad; sayi++;
                if (!gorulen.Add(seri)) continue;
                string tur = c.ContainsKey("deviceType") ? Convert.ToString(c["deviceType"]) : "";
                var d = durumlar != null ? Sozluk(durumlar, seri) : null;
                bool sifreli = false;
                if (d != null && d.TryGetValue("isEncrypt", out o)) sifreli = Convert.ToString(o) == "1" || Convert.ToString(o).ToLower() == "true";
                bool bulundu = false;
                var opt = d != null ? Sozluk(d, "optionals") : null;
                if (opt != null && opt.TryGetValue("lockNum", out o))
                {
                    var ln = JsonMetin(o);
                    if (ln != null)
                        foreach (var kv in ln)
                        {
                            int kanal, adet;
                            if (!int.TryParse(kv.Key, out kanal)) continue;
                            int.TryParse(Convert.ToString(kv.Value), out adet);
                            for (int i = 0; i < Math.Max(adet, 0); i++)
                            {
                                liste.Add(new Kapi { Seri = seri, Kanal = kanal, Kilit_ = i, Sifreli = sifreli, Ad = ad + " — Kanal " + kanal + (adet > 1 ? ", Kilit " + (i + 1) : "") });
                                bulundu = true;
                            }
                        }
                }
                if (!bulundu)
                    yedek.Add(new Kapi { Seri = seri, Kanal = 1, Kilit_ = 0, Sifreli = sifreli, Ad = ad + (tur != "" ? " (" + tur + ")" : "") + " — Kanal 1" });
            }
        // Kaynak (kamera) listesi: paylaşılan cihazlar burada da gelebilir
        foreach (var anahtar in new[] { "resourceInfos", "cameraInfos" })
            if (r.TryGetValue(anahtar, out o) && o is object[])
                foreach (var x in (object[])o)
                {
                    var c = x as Dictionary<string, object>; if (c == null || !c.ContainsKey("deviceSerial")) continue;
                    string seri = Convert.ToString(c["deviceSerial"]); sayi++;
                    int kanal = 1; object k;
                    if (c.TryGetValue("localIndex", out k) || c.TryGetValue("channelNo", out k)) int.TryParse(Convert.ToString(k), out kanal);
                    if (kanal < 1) kanal = 1;
                    if (!gorulen.Add(seri + "#" + kanal) || gorulen.Contains(seri)) continue;
                    string ad = c.ContainsKey("resourceName") ? Convert.ToString(c["resourceName"]) : c.ContainsKey("cameraName") ? Convert.ToString(c["cameraName"]) : adlar.ContainsKey(seri) ? adlar[seri] : seri;
                    yedek.Add(new Kapi { Seri = seri, Kanal = kanal, Kilit_ = 0, Ad = ad + " — Kanal " + kanal + " (" + seri + ")" });
                }
        return sayi;
    }

    public void KapiAc(string seri, int kanal, int kilit)
    {
        var r = Cagir("PUT", "/v3/devconfig/v1/call/" + seri + "/" + kanal + "/remote/unlock?srcId=1&lockId=" + kilit + "&userType=0", null);
        int k = Kod(r);
        if (k == 2003 || k == 2009) throw new Exception("Cihaz çevrimdışı görünüyor.");
        if (k != 200) throw new Exception("Kapı açma reddedildi (kod " + k + ": " + Mesaj(r) + ")");
        object o; var d = r.TryGetValue("data", out o) ? JsonMetin(o) : null;
        if (d != null && d.ContainsKey("rc") && Convert.ToString(d["rc"]) != "1")
            throw new Exception("Cihaz kapı açma komutunu uygulamadı (rc=" + d["rc"] + "). Cihazın internet bağlantısını kontrol edin.");
    }

    // 1 = boşta, 2 = zil çalıyor, 3 = görüşmede; -1 = bilinmiyor/çevrimdışı
    public int CagriDurumu(string seri)
    {
        OturumKontrol();
        var url = adres + "/v3/devconfig/v1/call/" + seri + "/status?sessionId=" + Uri.EscapeDataString(oturum) + "&clientType=55&lang=en-US&featureCode=" + FeatureCode;
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.Timeout = 10000; req.UserAgent = "KapiAc/1.1";
        Dictionary<string, object> r;
        using (var res = (HttpWebResponse)req.GetResponse())
        using (var sr = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
            r = Json.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
        int k = Kod(r);
        if (k == 401 || k == 1001 || k == 1002) { oturum = null; return -1; }
        if (k != 200) return -1;
        object o; var d = r.TryGetValue("data", out o) ? JsonMetin(o) : null;
        if (d == null) return 1;
        int cs; return d.ContainsKey("callStatus") && int.TryParse(Convert.ToString(d["callStatus"]), out cs) ? cs : -1;
    }

    // Kameradan anlık görüntü (cihaz buluta yükler, birkaç saniye sürer)
    // Bulut üzerinden anlık çekim (bazı iç üniteler desteklemiyor: kod 2009)
    public Image Goruntu(string seri, int kanal, bool sifreli, string dogrulamaKodu)
    {
        var r = Cagir("PUT", "/v3/devices/security/capture?deviceSerial=" + seri + "&channelNo=" + kanal + "&isEncrypted=" + (sifreli ? 1 : 0), null);
        var ci = Sozluk(r, "captureInfo"); object o;
        string url = ci != null && ci.TryGetValue("picUrl", out o) ? o as string : null;
        if (Kod(r) != 200 || string.IsNullOrEmpty(url)) throw new Exception("Görüntü alınamadı (kod " + Kod(r) + ": " + Mesaj(r) + ")");
        return ResimIndir(url, dogrulamaKodu);
    }

    public Image ResimIndir(string url, string dogrulamaKodu)
    {
        byte[] veri;
        using (var wc = new WebClient())
        {
            // Zil resimleri Hik-Connect API'sinden gelir: oturum başlıkları gerekli
            if (url.Contains("/v3/"))
            {
                OturumKontrol();
                wc.Headers["clientType"] = "55"; wc.Headers["lang"] = "en-US";
                wc.Headers["featureCode"] = FeatureCode; wc.Headers["sessionId"] = oturum;
            }
            veri = wc.DownloadData(url);
        }
        if (veri.Length > 0 && veri[0] == (byte)'{')
            throw new Exception("Resim indirilemedi: " + Kisalt(Encoding.UTF8.GetString(veri), 150));
        var sihir = Encoding.ASCII.GetBytes("hikencode");
        bool kodlu = veri.Length > 48;
        for (int i = 0; kodlu && i < sihir.Length; i++) if (veri[i] != sihir[i]) kodlu = false;
        if (kodlu)
        {
            if (string.IsNullOrEmpty(dogrulamaKodu)) throw new DogrulamaGerekli();
            veri = Coz(veri, dogrulamaKodu);
        }
        return Image.FromStream(new MemoryStream(veri));
    }

    // Cihazın kamera kanalları (iç ünitede dış ünite kamerası ayrı kanal olabilir)
    public List<int> Kanallar(string seri)
    {
        var l = new List<int>();
        try
        {
            var r = Cagir("GET", "/v3/userdevices/v1/cameras/info?deviceSerial=" + seri, null);
            object o;
            if (r.TryGetValue("cameraInfos", out o) && o is object[])
                foreach (var x in (object[])o)
                {
                    var c = x as Dictionary<string, object>; object k; int n;
                    if (c != null && c.TryGetValue("channelNo", out k) && int.TryParse(Convert.ToString(k), out n) && !l.Contains(n)) l.Add(n);
                }
        }
        catch { }
        return l;
    }

    static long Sayi(Dictionary<string, object> d, params string[] adlar)
    {
        foreach (var a in adlar) { object o; long v; if (d.TryGetValue(a, out o) && long.TryParse(Convert.ToString(o), out v)) return v; }
        return 0;
    }
    static string Metin(Dictionary<string, object> d, params string[] adlar)
    {
        foreach (var a in adlar) { object o; if (d.TryGetValue(a, out o)) { var s = o as string; if (!string.IsNullOrEmpty(s)) return s; } }
        return null;
    }

    // Son zil/çağrı mesajı (zile basılınca Hik-Connect'e resimli "ring the door" mesajı düşer)
    public Olay SonOlay(string seri)
    {
        string bugun = DateTime.Now.ToString("yyyyMMdd");
        var r = Cagir("GET", "/v3/unifiedmsg/list?serials=" + seri + "&stype=9904,2701&limit=3&date=" + bugun + "&endTime=", null);
        object o; object[] dizi = null;
        if (r.TryGetValue("message", out o)) dizi = o as object[];
        if (dizi == null || dizi.Length == 0) return null;
        Olay en = null; long enT = -1;
        foreach (var x in dizi)
        {
            var m = x as Dictionary<string, object>; if (m == null) continue;
            long t = Sayi(m, "time");
            if (t <= enT) continue;
            enT = t;
            string pic = Metin(m, "pic", "defaultPic");
            var ext = Sozluk(m, "ext");
            if (pic == null && ext != null) { var pics = Metin(ext, "pics"); if (pics != null) foreach (var p in pics.Split(';')) if (p != "") { pic = p; break; } }
            en = new Olay { Id = Metin(m, "msgId") ?? t.ToString(), Resim = pic, Tur = (int)Sayi(m, "subType"), ZamanYazi = Metin(m, "timeStr") ?? "" };
        }
        return en;
    }

    // Zil/olay mesajlarındaki son resim: (adres, zaman ms). Bulamazsa null.
    public KeyValuePair<string, long>? SonOlayResmi(string seri)
    {
        string bugun = DateTime.Now.ToString("yyyyMMdd");
        string enIyi = null; long enYeni = 0;
        string[] mesajYollari = {
            "/v3/unifiedmsg/list?serials=" + seri + "&stype=92&limit=5&date=" + bugun + "&endTime=",
            "/v3/unifiedmsg/list?serials=" + seri + "&stype=9904,2701&limit=5&date=" + bugun + "&endTime=",
            "/v3/unifiedmsg/list?serials=" + seri + "&limit=5&date=" + bugun + "&endTime=",
        };
        foreach (var yol in mesajYollari)
        {
            try
            {
                var r = Cagir("GET", yol, null); object o;
                object[] dizi = null;
                if (r.TryGetValue("message", out o)) dizi = o as object[];
                if (dizi == null && r.TryGetValue("messages", out o)) dizi = o as object[];
                if (dizi == null) continue;
                foreach (var x in dizi)
                {
                    var m = x as Dictionary<string, object>; if (m == null) continue;
                    string pic = Metin(m, "pic", "defaultPic");
                    var ext = Sozluk(m, "ext");
                    if (pic == null && ext != null)
                    {
                        var pics = Metin(ext, "pics");
                        if (pics != null) foreach (var p in pics.Split(';')) if (p != "") { pic = p; break; }
                    }
                    if (pic == null) continue;
                    long t = Sayi(m, "time");
                    if (t > enYeni || enIyi == null) { enYeni = t; enIyi = pic; }
                }
            }
            catch { }
            if (enIyi != null) break;
        }
        if (enIyi == null)
        {
            try
            {
                var r = Cagir("GET", "/v3/alarms/v2/advanced?deviceSerials=" + seri + "&queryType=-1&limit=3&stype=-1", null); object o;
                if (r.TryGetValue("alarms", out o) && o is object[])
                    foreach (var x in (object[])o)
                    {
                        var a = x as Dictionary<string, object>; if (a == null) continue;
                        string pic = Metin(a, "alarmPicUrl", "picUrl");
                        if (pic == null) continue;
                        long t = Sayi(a, "alarmStartTime", "alarmTime");
                        if (t > enYeni || enIyi == null) { enYeni = t; enIyi = pic; }
                    }
            }
            catch { }
        }
        if (enIyi == null) return null;
        return new KeyValuePair<string, long>(enIyi, enYeni);
    }

    // Zile basılınca: önce anlık çekim (tüm kanallar), olmazsa zil mesajındaki resim
    public Image ZilResmi(Kapi k, string kod, bool zilAni, out string bilgi)
    {
        bilgi = "";
        var kanallar = Kanallar(k.Seri);
        if (!kanallar.Contains(k.Kanal)) kanallar.Insert(0, k.Kanal);
        foreach (var kn in kanallar)
        {
            try { var img = Goruntu(k.Seri, kn, k.Sifreli, kod); bilgi = "Anlık görüntü (kanal " + kn + ")"; return img; }
            catch (DogrulamaGerekli) { throw; }
            catch { }
        }
        // Zil mesajının resmi buluta birkaç saniyede düşer: zil anındaysa biraz bekleyerek dene
        int deneme = zilAni ? 8 : 1;
        for (int i = 0; i < deneme; i++)
        {
            var son = SonOlayResmi(k.Seri);
            if (son.HasValue)
            {
                long ms = son.Value.Value;
                var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var zaman = ms > 100000000000L ? epoch.AddMilliseconds(ms).ToLocalTime()
                          : ms > 0 ? epoch.AddSeconds(ms).ToLocalTime() : DateTime.MinValue;
                bool taze = !zilAni || zaman == DateTime.MinValue || (DateTime.Now - zaman).TotalMinutes < 3;
                if (taze)
                {
                    var img = ResimIndir(son.Value.Key, kod);
                    bilgi = "Zil resmi" + (zaman != DateTime.MinValue ? " (" + zaman.ToString("HH:mm:ss") + ")" : "");
                    return img;
                }
            }
            if (i < deneme - 1) Thread.Sleep(3000);
        }
        throw new Exception("Bu cihazdan resim alınamadı. Ayarlar → Tanı raporu oluştur'u çalıştırıp raporu gönderin.");
    }

    // Tanı raporu: hangi yöntemin çalıştığını görmek için ham yanıtlar
    public string TaniRaporu(Kapi k)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Kapı Aç " + Program.Surum + " tanı raporu — " + DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss"));
        sb.AppendLine("Cihaz: " + k.Seri + " kanal " + k.Kanal + " şifreli=" + k.Sifreli);
        string bugun = DateTime.Now.ToString("yyyyMMdd");
        var istekler = new List<string[]> {
            new[] { "GET", "/v3/userdevices/v1/cameras/info?deviceSerial=" + k.Seri },
            new[] { "GET", "/v3/unifiedmsg/list?serials=" + k.Seri + "&stype=92&limit=3&date=" + bugun + "&endTime=" },
            new[] { "GET", "/v3/unifiedmsg/list?serials=" + k.Seri + "&stype=9904,2701&limit=3&date=" + bugun + "&endTime=" },
            new[] { "GET", "/v3/unifiedmsg/list?serials=" + k.Seri + "&limit=3&date=" + bugun + "&endTime=" },
            new[] { "GET", "/v3/alarms/v2/advanced?deviceSerials=" + k.Seri + "&queryType=-1&limit=3&stype=-1" },
            new[] { "PUT", "/v3/devices/security/capture?deviceSerial=" + k.Seri + "&channelNo=1&isEncrypted=0" },
            new[] { "PUT", "/v3/devices/security/capture?deviceSerial=" + k.Seri + "&channelNo=2&isEncrypted=0" },
        };
        foreach (var ist in istekler)
        {
            sb.AppendLine(); sb.AppendLine("### " + ist[0] + " " + ist[1]);
            try { sb.AppendLine(Kisalt(Json.Serialize(Cagir(ist[0], ist[1], null)), 3000)); }
            catch (Exception ex) { sb.AppendLine("HATA: " + ex.Message); }
        }
        sb.AppendLine(); sb.AppendLine("### Son zil resmi indirme");
        try
        {
            var o = SonOlay(k.Seri);
            if (o == null) sb.AppendLine("Zil mesajı yok");
            else
            {
                sb.AppendLine("msgId=" + o.Id + " tür=" + o.Tur + " zaman=" + o.ZamanYazi);
                foreach (bool basliklarla in new[] { false, true })
                {
                    sb.Append(basliklarla ? "Oturumlu: " : "Oturumsuz: ");
                    try
                    {
                        var req = (HttpWebRequest)WebRequest.Create(o.Resim);
                        req.Timeout = 15000; req.AllowAutoRedirect = true; req.UserAgent = "KapiAc/1.1";
                        if (basliklarla)
                        {
                            OturumKontrol();
                            req.Headers["clientType"] = "55"; req.Headers["lang"] = "en-US";
                            req.Headers["featureCode"] = FeatureCode; req.Headers["sessionId"] = oturum;
                        }
                        using (var res = (HttpWebResponse)req.GetResponse())
                        using (var ms = new MemoryStream())
                        {
                            res.GetResponseStream().CopyTo(ms);
                            var b = ms.ToArray();
                            sb.Append("HTTP " + (int)res.StatusCode + " " + res.ContentType + " " + b.Length + " bayt, son adres " + res.ResponseUri.Host + ", baş: ");
                            sb.AppendLine(b.Length > 0 && b[0] == (byte)'{' ? Kisalt(Encoding.UTF8.GetString(b), 300) : BitConverter.ToString(b, 0, Math.Min(12, b.Length)));
                        }
                    }
                    catch (WebException we)
                    {
                        var hr = we.Response as HttpWebResponse; string govde = "";
                        try { if (hr != null) using (var sr = new StreamReader(hr.GetResponseStream())) govde = Kisalt(sr.ReadToEnd(), 300); } catch { }
                        sb.AppendLine("HATA " + (hr != null ? ((int)hr.StatusCode).ToString() : we.Status.ToString()) + " " + govde);
                    }
                    catch (Exception ex) { sb.AppendLine("HATA " + ex.Message); }
                }
            }
        }
        catch (Exception ex) { sb.AppendLine("HATA: " + ex.Message); }

        sb.AppendLine(); sb.AppendLine("### Zil durumu");
        try { sb.AppendLine("callStatus = " + CagriDurumu(k.Seri)); } catch (Exception ex) { sb.AppendLine("HATA: " + ex.Message); }
        return sb.ToString();
    }

    static string Kisalt(string s, int n) { return s == null ? "" : s.Length > n ? s.Substring(0, n) + "…" : s; }

    static byte[] Coz(byte[] veri, string kod)
    {
        var anahtar = new byte[16]; var kb = Encoding.UTF8.GetBytes(kod); Array.Copy(kb, anahtar, Math.Min(16, kb.Length));
        var iv = new byte[16]; var ib = Encoding.ASCII.GetBytes("01234567"); Array.Copy(ib, iv, ib.Length);
        try
        {
            using (var aes = new AesManaged { Key = anahtar, IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 })
            using (var d = aes.CreateDecryptor())
            {
                var c = d.TransformFinalBlock(veri, 48, veri.Length - 48);
                if (c.Length < 2 || c[0] != 0xFF || c[1] != 0xD8) throw new DogrulamaGerekli();
                return c;
            }
        }
        catch (CryptographicException) { throw new DogrulamaGerekli(); }
    }
}

class Olay
{
    public string Id, Resim, ZamanYazi;
    public int Tur;
}

class DogrulamaGerekli : Exception
{
    public DogrulamaGerekli() : base("Görüntü şifreli; cihazın doğrulama kodu gerekli.") { }
}

// ------------------------------------------------------------------
// Ana pencere
// ------------------------------------------------------------------
class AnaForm : Form
{
    Tema tema;
    MenuStrip menu;
    ToolStripMenuItem miAcik, miKoyu, miBaslangic, miBildirim;
    Label lblBaslik, lblKapi, lblDurum;
    Button btnAc, btnGoruntu, btnKapat;
    PictureBox pbLogo, pbGoruntu;
    Panel pnlGoruntu;
    NotifyIcon tepsi;
    System.Windows.Forms.Timer zilZaman;
    HikConnect hc = new HikConnect();
    Kapi kilit;
    bool mesgul, cikiyor, zilCaliyor, tepsideBasla;
    int sonDurum = 1;

    public AnaForm(bool tepside)
    {
        tepsideBasla = tepside;
        Text = Program.Ad;
        var ik = Logo.Ikon(); if (ik != null) Icon = ik;
        Font = new Font("Segoe UI", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 560);

        menu = new MenuStrip { Dock = DockStyle.Top };
        var mHesap = new ToolStripMenuItem("Ayarlar");
        mHesap.DropDownItems.Add(new ToolStripMenuItem("Kapıyı seç…", null, delegate { KapiSec(true); }));
        mHesap.DropDownItems.Add(new ToolStripMenuItem("Hesabı değiştir…", null, delegate { HesapDegistir(); }));
        mHesap.DropDownItems.Add(new ToolStripMenuItem("Doğrulama kodunu gir…", null, delegate { DogrulamaSor(); }));
        mHesap.DropDownItems.Add(new ToolStripMenuItem("Tanı raporu oluştur", null, delegate { TaniRaporu(); }));
        mHesap.DropDownItems.Add(new ToolStripSeparator());
        mHesap.DropDownItems.Add(new ToolStripMenuItem("Masaüstüne \"Kapıyı Aç\" kısayolu", null, delegate { Kisayol(); }));
        miBildirim = new ToolStripMenuItem("Zil çalınca haber ver", null, delegate { miBildirim.Checked = !miBildirim.Checked; Ayar.Yaz("Bildirim", miBildirim.Checked ? "1" : "0"); ZilAyarla(); });
        miBaslangic = new ToolStripMenuItem("Windows ile başlat (simge durumunda)", null, delegate { miBaslangic.Checked = !miBaslangic.Checked; Ayar.BaslangicAyarla(miBaslangic.Checked); });
        mHesap.DropDownItems.Add(miBildirim);
        mHesap.DropDownItems.Add(miBaslangic);
        var mTema = new ToolStripMenuItem("Tema");
        miAcik = new ToolStripMenuItem("Beyaz (açık)", null, delegate { TemaUygula(Tema.Acik, true); });
        miKoyu = new ToolStripMenuItem("Siyah (koyu)", null, delegate { TemaUygula(Tema.KoyuT, true); });
        mTema.DropDownItems.Add(miAcik); mTema.DropDownItems.Add(miKoyu);
        var mHak = new ToolStripMenuItem("Hakkında", null, delegate { using (var h = new HakkindaForm(tema)) h.ShowDialog(this); });
        menu.Items.Add(mHesap); menu.Items.Add(mTema); menu.Items.Add(mHak);
        MainMenuStrip = menu;

        pbLogo = new PictureBox { Image = Logo.Al(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(44, 44), Location = new Point(20, 40) };
        lblBaslik = new Label { Text = Program.Ad, Font = new Font("Segoe UI", 15f, FontStyle.Bold), AutoSize = true, Location = new Point(72, 40) };
        lblKapi = new Label { Text = "", AutoSize = false, Size = new Size(350, 20), Location = new Point(74, 68) };

        btnAc = new Button { Text = "KAPIYI AÇ", Location = new Point(20, 100), Size = new Size(400, 90), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 20f, FontStyle.Bold), ForeColor = Color.White, Cursor = Cursors.Hand };
        btnAc.FlatAppearance.BorderSize = 0;
        btnAc.Click += delegate { KapiyiAc(); };

        pnlGoruntu = new Panel { Location = new Point(20, 206), Size = new Size(400, 240) };
        pbGoruntu = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
        pnlGoruntu.Controls.Add(pbGoruntu);
        pbGoruntu.Paint += GoruntuBosYazi;

        btnGoruntu = new Button { Text = "Son Zil Resmi", Location = new Point(20, 456), Size = new Size(400, 36), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Cursor = Cursors.Hand };
        btnGoruntu.Click += delegate { GoruntuAl(false); };

        lblDurum = new Label { Text = "", AutoSize = false, Size = new Size(262, 44), Location = new Point(20, 504) };
        btnKapat = new Button { Text = "Programı Kapat", Location = new Point(290, 508), Size = new Size(130, 32), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
        btnKapat.Click += delegate { cikiyor = true; Close(); };

        Controls.AddRange(new Control[] { pbLogo, lblBaslik, lblKapi, btnAc, pnlGoruntu, btnGoruntu, lblDurum, btnKapat, menu });

        // Tepsi simgesi
        tepsi = new NotifyIcon { Icon = ik ?? SystemIcons.Application, Text = Program.Ad, Visible = true };
        var cm = new ContextMenuStrip();
        cm.Items.Add("Kapıyı Aç", null, delegate { KapiyiAc(); });
        cm.Items.Add("Pencereyi göster", null, delegate { Goster(); });
        cm.Items.Add("Masaüstüne \"Kapıyı Aç\" kısayolu", null, delegate { Kisayol(); if (!Visible) tepsi.ShowBalloonTip(2000, Program.Ad, lblDurum.Text, ToolTipIcon.Info); });
        cm.Items.Add(new ToolStripSeparator());
        cm.Items.Add("Programı Kapat", null, delegate { cikiyor = true; Close(); });
        tepsi.ContextMenuStrip = cm;
        tepsi.DoubleClick += delegate { Goster(); };
        tepsi.BalloonTipClicked += delegate { Goster(); };

        zilZaman = new System.Windows.Forms.Timer { Interval = 3000 };
        zilZaman.Tick += delegate { ZilKontrol(); };

        miBildirim.Checked = Ayar.Oku("Bildirim", "1") == "1";
        miBaslangic.Checked = Ayar.Baslangicta();
        TemaUygula(Ayar.Oku("Tema", "acik") == "koyu" ? Tema.KoyuT : Tema.Acik, false);

        KeyPreview = true;
        KeyDown += (s, e) => { if (e.KeyCode == Keys.F5) GoruntuAl(false); };
        Shown += delegate { Basla(); };
    }

    protected override void SetVisibleCore(bool value)
    {
        if (tepsideBasla && !IsHandleCreated) { CreateHandle(); value = false; Basla(); }
        base.SetVisibleCore(value);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Zil bildirimi açıksa kapatınca tepsiye iner
        if (!cikiyor && miBildirim.Checked && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true; Hide();
            if (Ayar.Oku("TepsiIpucu", "0") != "1")
            {
                tepsi.ShowBalloonTip(3000, Program.Ad, "Program saat yanında çalışmaya devam ediyor; zil çalınca haber verecek.", ToolTipIcon.Info);
                Ayar.Yaz("TepsiIpucu", "1");
            }
            return;
        }
        zilZaman.Stop();
        tepsi.Visible = false;
        base.OnFormClosing(e);
    }

    public void DisaridanGoster() { Goster(); }

    void Goster()
    {
        Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        TopMost = true; Activate(); TopMost = false;
    }

    bool baslatildi;
    void Basla()
    {
        if (baslatildi) return; baslatildi = true;
        kilit = Ayar.SeciliKilit();
        KapiYazisi();
        var hes = Ayar.Hesap();
        if (hes == null)
        {
            if (!Visible) Goster();
            if (!HesapDegistir()) Durum("Giriş yapılmadı. Ayarlar → Hesabı değiştir.", "hata");
            return;
        }
        Arkada("Bağlanıyor…", delegate { hc.Giris(hes[0], hes[1]); }, delegate
        {
            Durum("Hazır.", "ok");
            if (kilit == null) KapiSec(false);
            ZilAyarla();
        });
    }

    bool HesapDegistir()
    {
        using (var f = new GirisForm(tema, Ayar.Oku("Hesap", "")))
        {
            if (f.ShowDialog(this) != DialogResult.OK) return false;
            var yeni = new HikConnect();
            try { Cursor = Cursors.WaitCursor; yeni.Giris(f.Kullanici, f.Sifre); }
            catch (Exception ex) { Cursor = Cursors.Default; MessageBox.Show(this, ex.Message, Program.Ad, MessageBoxButtons.OK, MessageBoxIcon.Error); return HesapDegistir(); }
            Cursor = Cursors.Default;
            if (Ayar.Oku("Hesap", "") != f.Kullanici) { Ayar.HesapSil(); kilit = null; }
            Ayar.HesapKaydet(f.Kullanici, f.Sifre);
            hc = yeni;
            Durum("Giriş yapıldı.", "ok");
            KapiSec(false);
            ZilAyarla();
            return true;
        }
    }

    void KapiSec(bool elle)
    {
        if (!hc.GirisVar && Ayar.Hesap() == null) { HesapDegistir(); return; }
        List<Kapi> liste = null;
        Arkada("Cihazlar alınıyor…", delegate
        {
            if (!hc.GirisVar) { var h = Ayar.Hesap(); hc.Giris(h[0], h[1]); }
            liste = hc.Kilitler();
        }, delegate
        {
            Kapi secilen = null;
            if (liste.Count == 0)
                secilen = new Kapi { Seri = Program.VarsayilanSeri, Kanal = 1, Kilit_ = 0, Ad = "Dosbil Kapı (" + Program.VarsayilanSeri + ")" };
            else if (liste.Count == 1 && !elle) secilen = liste[0];
            else
                using (var f = new SecimForm(tema, liste, kilit))
                {
                    var dr = f.ShowDialog(this);
                    if (dr == DialogResult.OK) secilen = f.Secilen;
                    else if (dr == DialogResult.Retry) secilen = ElleKapi();
                }
            if (secilen == null) return;
            kilit = secilen; Ayar.KilitKaydet(kilit); KapiYazisi();
            Durum("Kapı seçildi: " + kilit.Ad, "ok");
            ZilAyarla();
        });
    }

    // Paylaşılan cihaz listede görünmezse: iç ünitenin seri numarasıyla elle ekleme
    Kapi ElleKapi()
    {
        using (var f = new ElleForm(tema, kilit))
        {
            if (f.ShowDialog(this) != DialogResult.OK) return null;
            return new Kapi { Seri = f.Seri, Kanal = f.Kanal, Kilit_ = 0, Ad = "Kapı (" + f.Seri + ") — Kanal " + f.Kanal, Sifreli = false };
        }
    }

    void KapiYazisi() { lblKapi.Text = kilit != null ? kilit.Ad : "Kapı seçilmedi"; }

    void KapiyiAc()
    {
        if (kilit == null) { Goster(); KapiSec(true); return; }
        if (mesgul) return;
        var k = kilit;
        btnAc.Text = "Açılıyor…";
        Arkada("Kapı açılıyor…", delegate { hc.KapiAc(k.Seri, k.Kanal, k.Kilit); }, delegate
        {
            Durum("Kapı açıldı ✓  (" + DateTime.Now.ToString("HH:mm:ss") + ")", "ok");
            btnAc.BackColor = tema.Basari; btnAc.Text = "AÇILDI ✓";
            if (!Visible) tepsi.ShowBalloonTip(2000, "Kapı açıldı ✓", k.Ad, ToolTipIcon.Info);
            var t = new System.Windows.Forms.Timer { Interval = 2500 };
            t.Tick += delegate { t.Stop(); t.Dispose(); btnAc.BackColor = tema.Vurgu; btnAc.Text = "KAPIYI AÇ"; };
            t.Start();
        }, delegate { btnAc.Text = "KAPIYI AÇ"; });
    }

    void GoruntuAl(bool otomatik)
    {
        if (kilit == null) { if (!otomatik) KapiSec(true); return; }
        if (mesgul) return;
        var k = kilit; var kod = Ayar.DogrulamaKodu(); Image img = null; bool kodLazim = false; string bilgi = "";
        btnGoruntu.Text = "Görüntü alınıyor…";
        Arkada(otomatik ? "Zil resmi bekleniyor…" : "Görüntü isteniyor (birkaç saniye sürer)…", delegate
        {
            var son = hc.SonOlay(k.Seri);
            if (son != null && !string.IsNullOrEmpty(son.Resim))
            {
                try { img = hc.ResimIndir(son.Resim, kod); bilgi = "Son zil: " + son.ZamanYazi; }
                catch (DogrulamaGerekli) { kodLazim = true; }
            }
            if (img == null && !kodLazim)
                try { img = hc.ZilResmi(k, kod, false, out bilgi); }
                catch (DogrulamaGerekli) { kodLazim = true; }
        }, delegate
        {
            btnGoruntu.Text = "Son Zil Resmi";
            if (kodLazim)
            {
                Durum("Görüntü şifreli: cihaz etiketindeki 6 harfli doğrulama kodu gerekli.", "hata");
                if (!otomatik && DogrulamaSor()) GoruntuAl(false);
                return;
            }
            var eski = pbGoruntu.Image; pbGoruntu.Image = img; if (eski != null) eski.Dispose();
            Durum(bilgi != "" ? bilgi : "Görüntü: " + DateTime.Now.ToString("HH:mm:ss"), "ok");
        }, delegate { btnGoruntu.Text = "Son Zil Resmi"; });
    }

    void TaniRaporu()
    {
        if (kilit == null) { KapiSec(true); return; }
        if (mesgul) return;
        var k = kilit; string rapor = null;
        Arkada("Tanı raporu hazırlanıyor…", delegate
        {
            if (!hc.GirisVar) { var h = Ayar.Hesap(); hc.Giris(h[0], h[1]); }
            rapor = hc.TaniRaporu(k);
        }, delegate
        {
            var yol = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "KapiAc-Tani.txt");
            File.WriteAllText(yol, rapor, Encoding.UTF8);
            try { Clipboard.SetText(rapor); } catch { }
            try { Process.Start("notepad.exe", "\"" + yol + "\""); } catch { }
            Durum("Tanı raporu masaüstüne kaydedildi (KapiAc-Tani.txt).", "ok");
        });
    }

    bool DogrulamaSor()
    {
        using (var f = new MetinForm(tema, "Doğrulama Kodu", "Cihaz etiketindeki doğrulama kodu\n(genelde 6 büyük harf, ör. ABCDEF):", true))
        {
            if (f.ShowDialog(this) != DialogResult.OK || f.Deger.Trim() == "") return false;
            Ayar.DogrulamaKaydet(f.Deger.Trim());
            return true;
        }
    }

    // ---- Zil takibi ----
    void ZilAyarla()
    {
        if (miBildirim.Checked && kilit != null && Ayar.Hesap() != null) zilZaman.Start(); else zilZaman.Stop();
    }

    bool zilSorguda;
    int zilTur;
    string bilinenOlay;                 // en son görülen zil mesajı
    readonly object olayKilit = new object();
    DateTime sonZilBildirimi = DateTime.MinValue;

    // 3 sn'de bir çağrı durumu, 6 sn'de bir yeni zil mesajı kontrolü
    void ZilKontrol()
    {
        if (zilSorguda || kilit == null) return;
        zilSorguda = true;
        var seri = kilit.Seri; int durum = -1; Olay yeniOlay = null;
        bool mesajBak = (++zilTur % 2) == 1;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                if (!hc.GirisVar) { var h = Ayar.Hesap(); if (h != null) hc.Giris(h[0], h[1]); }
                durum = hc.CagriDurumu(seri);
            }
            catch { durum = -1; }
            if (mesajBak)
                try
                {
                    var o = hc.SonOlay(seri);
                    lock (olayKilit)
                    {
                        if (o != null)
                        {
                            if (bilinenOlay == null) bilinenOlay = o.Id;      // ilk açılış: eski mesajlar bildirilmez
                            else if (o.Id != bilinenOlay) { bilinenOlay = o.Id; yeniOlay = o; }
                        }
                        else if (bilinenOlay == null) bilinenOlay = "";
                    }
                }
                catch { }
            try
            {
                BeginInvoke((Action)delegate
                {
                    zilSorguda = false;
                    if (yeniOlay != null && yeniOlay.Tur == 2701) ZilCaldi(yeniOlay);
                    else if (durum == 2 && sonDurum != 2) ZilCaldi(null);
                    if (durum != 2 && zilCaliyor) zilCaliyor = false;
                    if (durum != -1) sonDurum = durum;
                });
            }
            catch { zilSorguda = false; }
        });
    }

    bool zilResmiAliniyor;
    void ZilCaldi(Olay olay)
    {
        zilCaliyor = true;
        if ((DateTime.Now - sonZilBildirimi).TotalSeconds > 45)
        {
            sonZilBildirimi = DateTime.Now;
            System.Media.SystemSounds.Exclamation.Play();
            tepsi.ShowBalloonTip(8000, "🔔 Kapı zili çalıyor", "Açmak için pencereden \"KAPIYI AÇ\"a basın.", ToolTipIcon.Warning);
            Goster();
        }
        if (kilit == null || (zilResmiAliniyor && olay == null)) return;
        zilResmiAliniyor = true;
        var k = kilit; var kod = Ayar.DogrulamaKodu();
        Durum("🔔 Zil çalıyor — resim alınıyor…", "aktif");
        // Resim arkada alınır; KAPIYI AÇ düğmesi bu sırada kullanılabilir kalır
        ThreadPool.QueueUserWorkItem(delegate
        {
            Image img = null; string bilgi = "", hata = null;
            try
            {
                var o = olay;
                if (o == null)
                {
                    // Çağrı durumu önce geldi: resimli mesajın düşmesini bekle (en çok ~25 sn)
                    string onceki; lock (olayKilit) onceki = bilinenOlay;
                    for (int i = 0; i < 9 && o == null; i++)
                    {
                        var s2 = hc.SonOlay(k.Seri);
                        if (s2 != null && s2.Id != onceki) { o = s2; lock (olayKilit) bilinenOlay = s2.Id; }
                        else Thread.Sleep(3000);
                    }
                }
                if (o == null || string.IsNullOrEmpty(o.Resim)) hata = "Zil resmi gelmedi.";
                else { img = hc.ResimIndir(o.Resim, kod); bilgi = "Zil: " + o.ZamanYazi; }
            }
            catch (DogrulamaGerekli) { hata = "Resim şifreli: Ayarlar → Doğrulama kodunu gir."; }
            catch (Exception ex) { hata = ex.Message; }
            try
            {
                BeginInvoke((Action)delegate
                {
                    zilResmiAliniyor = false;
                    if (img != null)
                    {
                        var eski = pbGoruntu.Image; pbGoruntu.Image = img; if (eski != null) eski.Dispose();
                        Durum("🔔 " + bilgi, "ok");
                    }
                    else Durum("🔔 Zil çaldı. " + hata, "hata");
                });
            }
            catch { zilResmiAliniyor = false; }
        });
    }

    // ---- Yardımcılar ----
    void Arkada(string mesaj, Action is_, Action bitti, Action hata = null)
    {
        mesgul = true; Durum(mesaj, "aktif");
        btnAc.Enabled = btnGoruntu.Enabled = false;
        ThreadPool.QueueUserWorkItem(delegate
        {
            Exception err = null;
            try { is_(); } catch (Exception ex) { err = ex; }
            try
            {
                BeginInvoke((Action)delegate
                {
                    mesgul = false; btnAc.Enabled = btnGoruntu.Enabled = true;
                    if (err != null)
                    {
                        var we = err as WebException;
                        Durum(we != null ? "Bağlantı hatası: " + we.Message : err.Message, "hata");
                        if (hata != null) hata();
                        if (!Visible) tepsi.ShowBalloonTip(4000, Program.Ad, err.Message, ToolTipIcon.Error);
                    }
                    else bitti();
                });
            }
            catch { }
        });
    }

    void Durum(string s, string tur) { lblDurum.Text = s; lblDurum.Tag = tur; Renk(lblDurum); }
    void Renk(Label l)
    {
        var tur = l.Tag as string;
        l.ForeColor = tur == "ok" ? tema.Basari : tur == "hata" ? tema.Hata : tur == "aktif" ? tema.Vurgu : tema.Soluk;
    }

    void GoruntuBosYazi(object s, PaintEventArgs e)
    {
        if (pbGoruntu.Image != null) return;
        var r = pbGoruntu.ClientRectangle;
        TextRenderer.DrawText(e.Graphics, "Zile basılınca kapıdaki kişinin resmi burada görünür.\n\"Son Zil Resmi\" en son zil resmini getirir.", Font, r, tema.Soluk,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    void Kisayol()
    {
        try
        {
            var masa = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var yol = Path.Combine(masa, "Kapıyı Aç.lnk");
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { yol });
            var lt = lnk.GetType();
            lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { Application.ExecutablePath });
            lt.InvokeMember("Arguments", BindingFlags.SetProperty, null, lnk, new object[] { "/ac" });
            lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { Application.ExecutablePath + ",0" });
            lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "Kapıyı tek tıkla açar" });
            lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { Path.GetDirectoryName(Application.ExecutablePath) });
            lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
            Durum("Masaüstüne \"Kapıyı Aç\" kısayolu eklendi.", "ok");
        }
        catch (Exception ex) { Durum("Kısayol oluşturulamadı: " + ex.Message, "hata"); }
    }

    void TemaUygula(Tema t, bool kaydet)
    {
        tema = t;
        BackColor = t.Zemin;
        menu.BackColor = t.Kart; menu.ForeColor = t.Yazi;
        menu.Renderer = new ToolStripProfessionalRenderer(new MenuRenk(t));
        foreach (ToolStripMenuItem m in menu.Items)
        {
            m.ForeColor = t.Yazi;
            foreach (ToolStripItem a in m.DropDownItems) { a.BackColor = t.Kart; a.ForeColor = t.Yazi; }
        }
        miAcik.Checked = !t.Koyu; miKoyu.Checked = t.Koyu;
        lblBaslik.ForeColor = t.Yazi; lblKapi.ForeColor = t.Soluk;
        btnAc.BackColor = t.Vurgu;
        btnGoruntu.BackColor = t.Kart; btnGoruntu.ForeColor = t.Yazi; btnGoruntu.FlatAppearance.BorderColor = t.Kenar;
        btnKapat.BackColor = t.Kart; btnKapat.ForeColor = t.Hata; btnKapat.FlatAppearance.BorderColor = t.Kenar;
        pnlGoruntu.BackColor = t.Kart; pbGoruntu.BackColor = t.Kart;
        pbGoruntu.Invalidate();
        if (lblDurum.Tag != null) Renk(lblDurum); else lblDurum.ForeColor = t.Soluk;
        if (kaydet) Ayar.Yaz("Tema", t.Koyu ? "koyu" : "acik");
    }
}

// ---- İletişim kutuları ----
class GirisForm : Form
{
    TextBox tbK, tbS;
    public string Kullanici { get { return tbK.Text.Trim(); } }
    public string Sifre { get { return tbS.Text; } }
    public GirisForm(Tema t, string kullanici)
    {
        Text = "Hik-Connect Girişi";
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(360, 250); Font = new Font("Segoe UI", 10f); BackColor = t.Zemin;
        var ik = Logo.Ikon(); if (ik != null) Icon = ik;
        var acik = new Label { Text = "Telefondaki Hik-Connect hesabınızla giriş yapın.\nŞifre bu bilgisayarda şifreli saklanır.", ForeColor = t.Soluk, Location = new Point(20, 14), Size = new Size(330, 40) };
        var l1 = new Label { Text = "Kullanıcı adı / e-posta / telefon", ForeColor = t.Yazi, Location = new Point(20, 60), AutoSize = true };
        tbK = new TextBox { Text = kullanici, Location = new Point(20, 82), Width = 320, BackColor = t.Kart, ForeColor = t.Yazi };
        var l2 = new Label { Text = "Şifre", ForeColor = t.Yazi, Location = new Point(20, 118), AutoSize = true };
        tbS = new TextBox { UseSystemPasswordChar = true, Location = new Point(20, 140), Width = 320, BackColor = t.Kart, ForeColor = t.Yazi };
        var ok = new Button { Text = "Giriş", DialogResult = DialogResult.OK, Size = new Size(100, 32), Location = new Point(240, 198), FlatStyle = FlatStyle.Flat, BackColor = t.Vurgu, ForeColor = Color.White };
        ok.FlatAppearance.BorderSize = 0;
        var ip = new Button { Text = "İptal", DialogResult = DialogResult.Cancel, Size = new Size(100, 32), Location = new Point(130, 198), FlatStyle = FlatStyle.Flat, BackColor = t.Kart, ForeColor = t.Yazi };
        ip.FlatAppearance.BorderColor = t.Kenar;
        AcceptButton = ok; CancelButton = ip;
        Controls.AddRange(new Control[] { acik, l1, tbK, l2, tbS, ok, ip });
        Shown += delegate { if (tbK.Text != "") tbS.Focus(); };
        FormClosing += (s, e) => { if (DialogResult == DialogResult.OK && (Kullanici == "" || Sifre == "")) { e.Cancel = true; MessageBox.Show(this, "Kullanıcı adı ve şifre girin.", Text); } };
    }
}

class SecimForm : Form
{
    ListBox lb;
    public Kapi Secilen { get { return lb.SelectedItem as Kapi; } }
    public SecimForm(Tema t, List<Kapi> liste, Kapi mevcut)
    {
        Text = "Kapıyı Seç";
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 300); Font = new Font("Segoe UI", 10f); BackColor = t.Zemin;
        var ik = Logo.Ikon(); if (ik != null) Icon = ik;
        var l = new Label { Text = "Açılacak kapıyı seçin (diyafon dış ünitesi):", ForeColor = t.Yazi, Location = new Point(16, 12), AutoSize = true };
        lb = new ListBox { Location = new Point(16, 40), Size = new Size(388, 200), BackColor = t.Kart, ForeColor = t.Yazi, BorderStyle = BorderStyle.FixedSingle };
        foreach (var k in liste) lb.Items.Add(k);
        lb.SelectedIndex = 0;
        if (mevcut != null) for (int i = 0; i < liste.Count; i++) if (liste[i].Seri == mevcut.Seri && liste[i].Kanal == mevcut.Kanal && liste[i].Kilit == mevcut.Kilit) lb.SelectedIndex = i;
        var ok = new Button { Text = "Seç", DialogResult = DialogResult.OK, Size = new Size(100, 32), Location = new Point(304, 254), FlatStyle = FlatStyle.Flat, BackColor = t.Vurgu, ForeColor = Color.White };
        ok.FlatAppearance.BorderSize = 0;
        var ip = new Button { Text = "İptal", DialogResult = DialogResult.Cancel, Size = new Size(100, 32), Location = new Point(194, 254), FlatStyle = FlatStyle.Flat, BackColor = t.Kart, ForeColor = t.Yazi };
        ip.FlatAppearance.BorderColor = t.Kenar;
        var el = new Button { Text = "Seri no ile ekle…", DialogResult = DialogResult.Retry, Size = new Size(150, 32), Location = new Point(16, 254), FlatStyle = FlatStyle.Flat, BackColor = t.Kart, ForeColor = t.Yazi };
        el.FlatAppearance.BorderColor = t.Kenar;
        lb.DoubleClick += delegate { DialogResult = DialogResult.OK; };
        AcceptButton = ok; CancelButton = ip;
        Controls.AddRange(new Control[] { l, lb, ok, ip, el });
    }
}

class ElleForm : Form
{
    TextBox tbSeri, tbKanal;
    public string Seri { get { return tbSeri.Text.Trim().ToUpperInvariant(); } }
    public int Kanal { get { int k; return int.TryParse(tbKanal.Text.Trim(), out k) && k > 0 ? k : 1; } }
    public ElleForm(Tema t, Kapi mevcut)
    {
        Text = "Kapıyı Elle Ekle";
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(360, 250); Font = new Font("Segoe UI", 10f); BackColor = t.Zemin;
        var ik = Logo.Ikon(); if (ik != null) Icon = ik;
        var a = new Label { Text = "İç ünitenin seri numarası (iç ünite → Ayarlar → Cihaz Bilgisi → Seri No., ör. Q15726805):", ForeColor = t.Yazi, Location = new Point(16, 12), Size = new Size(330, 44) };
        tbSeri = new TextBox { Location = new Point(16, 60), Width = 328, BackColor = t.Kart, ForeColor = t.Yazi, CharacterCasing = CharacterCasing.Upper, Text = mevcut != null ? mevcut.Seri : Program.VarsayilanSeri };
        var b = new Label { Text = "Kanal (genelde 1):", ForeColor = t.Yazi, Location = new Point(16, 100), AutoSize = true };
        tbKanal = new TextBox { Location = new Point(16, 124), Width = 80, BackColor = t.Kart, ForeColor = t.Yazi, Text = mevcut != null ? mevcut.Kanal.ToString() : "1" };
        var ok = new Button { Text = "Kaydet", DialogResult = DialogResult.OK, Size = new Size(100, 32), Location = new Point(244, 200), FlatStyle = FlatStyle.Flat, BackColor = t.Vurgu, ForeColor = Color.White };
        ok.FlatAppearance.BorderSize = 0;
        var ip = new Button { Text = "İptal", DialogResult = DialogResult.Cancel, Size = new Size(100, 32), Location = new Point(134, 200), FlatStyle = FlatStyle.Flat, BackColor = t.Kart, ForeColor = t.Yazi };
        ip.FlatAppearance.BorderColor = t.Kenar;
        AcceptButton = ok; CancelButton = ip;
        Controls.AddRange(new Control[] { a, tbSeri, b, tbKanal, ok, ip });
        FormClosing += (s, e) => { if (DialogResult == DialogResult.OK && Seri.Length < 5) { e.Cancel = true; MessageBox.Show(this, "Seri numarasını girin.", Text); } };
    }
}

class MetinForm : Form
{
    TextBox tb;
    public string Deger { get { return tb.Text; } }
    public MetinForm(Tema t, string baslik, string aciklama, bool gizli)
    {
        Text = baslik;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(340, 170); Font = new Font("Segoe UI", 10f); BackColor = t.Zemin;
        var l = new Label { Text = aciklama, ForeColor = t.Yazi, Location = new Point(16, 12), Size = new Size(310, 46) };
        tb = new TextBox { Location = new Point(16, 66), Width = 308, UseSystemPasswordChar = gizli, BackColor = t.Kart, ForeColor = t.Yazi, CharacterCasing = CharacterCasing.Upper };
        var ok = new Button { Text = "Kaydet", DialogResult = DialogResult.OK, Size = new Size(100, 32), Location = new Point(224, 120), FlatStyle = FlatStyle.Flat, BackColor = t.Vurgu, ForeColor = Color.White };
        ok.FlatAppearance.BorderSize = 0;
        var ip = new Button { Text = "İptal", DialogResult = DialogResult.Cancel, Size = new Size(100, 32), Location = new Point(114, 120), FlatStyle = FlatStyle.Flat, BackColor = t.Kart, ForeColor = t.Yazi };
        AcceptButton = ok; CancelButton = ip;
        Controls.AddRange(new Control[] { l, tb, ok, ip });
    }
}

class MenuRenk : ProfessionalColorTable
{
    Tema t;
    public MenuRenk(Tema t) { this.t = t; UseSystemColors = false; }
    public override Color MenuStripGradientBegin { get { return t.Kart; } }
    public override Color MenuStripGradientEnd { get { return t.Kart; } }
    public override Color ToolStripDropDownBackground { get { return t.Kart; } }
    public override Color ImageMarginGradientBegin { get { return t.Kart; } }
    public override Color ImageMarginGradientMiddle { get { return t.Kart; } }
    public override Color ImageMarginGradientEnd { get { return t.Kart; } }
    public override Color MenuItemSelected { get { return t.Kenar; } }
    public override Color MenuItemSelectedGradientBegin { get { return t.Kenar; } }
    public override Color MenuItemSelectedGradientEnd { get { return t.Kenar; } }
    public override Color MenuItemPressedGradientBegin { get { return t.Kenar; } }
    public override Color MenuItemPressedGradientEnd { get { return t.Kenar; } }
    public override Color MenuItemBorder { get { return t.Kenar; } }
    public override Color MenuBorder { get { return t.Kenar; } }
    public override Color CheckBackground { get { return t.Kenar; } }
    public override Color CheckSelectedBackground { get { return t.Kenar; } }
}

class HakkindaForm : Form
{
    public HakkindaForm(Tema t)
    {
        Text = "Hakkında";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(340, 280);
        Font = new Font("Segoe UI", 10f);
        BackColor = t.Zemin;
        var ik = Logo.Ikon(); if (ik != null) Icon = ik;
        var pb = new PictureBox { Image = Logo.Al(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(80, 80), Location = new Point(130, 20) };
        var ad = new Label { Text = Program.Ad, Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = t.Yazi, TextAlign = ContentAlignment.MiddleCenter, Location = new Point(0, 108), Size = new Size(340, 28) };
        var sur = new Label { Text = "Sürüm " + Program.Surum, ForeColor = t.Soluk, TextAlign = ContentAlignment.MiddleCenter, Location = new Point(0, 136), Size = new Size(340, 22) };
        var ac = new Label { Text = "Hikvision diyafon kapısını Hik-Connect üzerinden açar", ForeColor = t.Soluk, Font = new Font("Segoe UI", 8.5f), TextAlign = ContentAlignment.MiddleCenter, Location = new Point(0, 158), Size = new Size(340, 20) };
        var haz = new Label { Text = "Hazırlayan: Önsel Özden", Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = t.Yazi, TextAlign = ContentAlignment.MiddleCenter, Location = new Point(0, 186), Size = new Size(340, 24) };
        var tamam = new Button { Text = "Tamam", DialogResult = DialogResult.OK, Size = new Size(100, 32), Location = new Point(120, 232), FlatStyle = FlatStyle.Flat, BackColor = t.Vurgu, ForeColor = Color.White };
        tamam.FlatAppearance.BorderSize = 0;
        AcceptButton = tamam; CancelButton = tamam;
        Controls.AddRange(new Control[] { pb, ad, sur, ac, haz, tamam });
    }
}
