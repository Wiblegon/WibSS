<div align="center">

# Wib'SS

**Minimal, hafif ve açık kaynak ekran görüntüsü aracı — Windows için.**

Lightshot tarzı bölge seçimi · Tam ekran oyun desteği · Link ile paylaşım · 24 dil · Mod eklentileri

</div>

---

## Neden Wib'SS?

- 🚀 **Hafif:** Arka planda boştayken ~5 MB bellekle bekler — Windows'un kendi
  aracından bile hafif.
- 🎮 **Oyun dostu:** Windows'un kendi Ekran Alıntısı aracının yakalayamadığı tam ekran
  oyunları yakalamak için DXGI Desktop Duplication kullanır; gerekirse klasik yönteme
  otomatik geçer. PrtSc tuşunu Windows'a kaptırmaz.
- 🔗 **Link ile paylaş:** Görüntüyü tek tuşla yükle, bağlantı otomatik panoya kopyalansın,
  karşı taraf tarayıcıdan baksın. Fotoğraf → link, bu kadar basit.
- 🌍 **24 dil:** İngilizce ve Türkçe başta olmak üzere dünyada en çok konuşulan diller.
- 🎨 **4 tema:** Koyu, Açık, OLED + iki renk seçerek kendi temanı oluştur.
- 🧩 **Mod eklentileri:** Herkesin ihtiyacı olmayan ekstra özellikler isteğe bağlı
  modlar olarak gelir. İsteyen açar, istemeyen sade kullanır.

## Kullanım

| Tuş | İşlev |
|---|---|
| `PrtSc` | Bölge seçerek ekran görüntüsü al |
| `Shift + PrtSc` | Ana monitörü al |
| `Ctrl + Shift + PrtSc` | Tüm monitörleri al |
| `Ctrl + C` | Seçimi panoya kopyala |
| `Ctrl + S` | Seçimi klasöre kaydet (varsayılan: `Resimler\WibSS`) |
| `Ctrl + D` | Yükle ve paylaşım bağlantısını panoya kopyala |
| `Ctrl + Z` | Yeniden çek |
| `Esc` | Vazgeç / kapat |

Kaydedilen dosyalar `11.06.2026 - 14.30.jpg` biçiminde adlandırılır. Kayıt biçimi
ayarlardan seçilir: JPG/JPEG (yüksek kalite, varsayılan), PNG, BMP veya TIFF. Bildirimleri
de ayarlardan yönetebilirsin (tümü / sadece paylaşım / kapalı). Tüm kısayollar
**Ayarlar**'dan değiştirilebilir. Ayarlara ulaşmak için saat yanındaki Wib'SS simgesine
sağ tıkla → **Ayarlar**. İlk açılışta kısa bir kullanım kılavuzu gösterilir; istediğin
zaman ayarlar penceresinin başlık çubuğundaki **?** düğmesinden tekrar açabilirsin.

> **Gizlilik notu:** Paylaş (Ctrl+D) özelliği görüntüyü `catbox.moe` adlı üçüncü taraf
> servise yükler ve kalıcı bir bağlantı üretir. Hassas görüntüler için kaydet/kopyala
> kullan.

> **Not:** Windows 11'de PrtSc tuşu varsayılan olarak Windows'un kendi Ekran Alıntısı
> aracına bağlı olabilir. Wib'SS bunu düşük seviyeli klavye kancasıyla aşar — yine de
> sorun yaşarsan: **Windows Ayarları → Erişilebilirlik → Klavye → "Ekran kesiti açmak
> için Print Screen tuşunu kullan"** seçeneğini kapat.

## Mod Eklentileri

Ayarlar penceresinin altındaki **Mod Eklentileri** bölümünden açılır:

- **Pencil & Shape Tool** — Düzenleme ekranına kalem (`W`), dikdörtgen (`A`), elips
  (`A`+`A`), ok işareti (`S`), fosforlu kalem ve metin (`D`) araçları ekler. 5 renk
  seçeneği ve "son çizimi geri al" düğmesi vardır. Her modun kısayolları, ayarlarda o
  modun hemen altında görünür ve değiştirilebilir.
- **Seçim Şekilleri** — Alan seçerken `1` dikdörtgen, `2` elips, `3` serbest çizim.
  Elips/serbest seçimlerde dışarıda kalan kısım saydam olur (PNG'de korunur).
- **Görselden Yazıya (OCR)** — `Ctrl+X` ile seçili alandaki yazıyı tanıyıp panoya
  kopyalar. Windows'un yerleşik yazı tanımasını kullanır, internet gerektirmez.
- **Küçük Klavye Modu** — PrtSc tuşu olmayan klavyeler için. Kısayollar otomatik olarak
  `Alt+H` (bölge), `Ctrl+Alt+H` (ana ekran), `Shift+Alt+H` (tüm ekranlar) olur.
- **Karşıya Yükleme (Paylaş)** — Varsayılan açıktır; link ile paylaşmayı hiç
  kullanmayanlar buradan kapatabilir (paylaş düğmesi ve kısayolu gizlenir).
- **Mouse İmlecini Yakala** — Varsayılan kapalıdır; açılırsa fare imleci de ekran
  görüntüsüne dahil edilir.

Yeni mod fikirlerin varsa issue açmaktan çekinme!

## Diller

Varsayılan dil İngilizce'dir; başka bir dil seçtiğinde dil paketi kurulur ve kalıcı
olarak etkin kalır. Desteklenenler: İngilizce, Türkçe, Çince, Hintçe, İspanyolca,
Fransızca, Arapça, Portekizce, Rusça, Endonezce, Almanca, Japonca, Vietnamca, Korece,
İtalyanca, Lehçe, Ukraynaca, Felemenkçe, Rumence, Yunanca, Macarca, Çekçe, İsveççe,
Danca.

Diller `Lang\*.json` dosyalarından okunur — yeni bir dil eklemek için `en.json`'u
kopyalayıp çevirmen yeterli. PR'lar memnuniyetle!

## Kurulum

### Tek komutla kurulum (PowerShell)

```powershell
irm https://raw.githubusercontent.com/KULLANICI_ADIN/WibSS/main/install.ps1 | iex
```

### Hazır sürüm (elle)

1. [Releases](../../releases) sayfasından indir:
   - `WibSS-v1.0-win-x64.zip` — **tam sürüm**, hiçbir kurulum gerektirmez (önerilen)
   - `WibSS-v1.0-win-x64-lite.zip` — küçük sürüm,
     [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) ister
2. Zip'i istediğin bir klasöre çıkar ve `WibSS.exe`'yi çalıştır.
3. İlk açılışta kullanım kılavuzu seni karşılar.

Gereksinim: Windows 10 (sürüm 1903+) veya Windows 11, 64-bit.

### Kaynaktan derleme

[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) kurulu olmalı.

```powershell
git clone https://github.com/KULLANICI_ADIN/WibSS.git
cd WibSS
.\build-release.ps1
# Çıktı: publish\WibSS.exe
```

## Teknik Detaylar

- **Dil/Çatı:** C# / WPF (.NET 8) — yalnızca Windows.
- **Yakalama:** Önce DXGI Desktop Duplication (boş kare doğrulamalı), monitör bazında
  GDI'ya zarif düşüş.
- **PrtSc:** RegisterHotKey + düşük seviyeli klavye kancası (WH_KEYBOARD_LL) — Windows
  kabuğu tuşu yutamasın diye.
- **Paylaşım:** catbox.moe dosya barındırma API'si (kalıcı bağlantı).
- **Ayarlar:** `%AppData%\WibSS\settings.json` içinde saklanır.
- **Başlangıçta açılma:** `HKCU\...\Run` kayıt defteri anahtarı ile (kurulum gerektirmez).

## Katkıda Bulunma

PR'lar ve issue'lar memnuniyetle karşılanır. Büyük bir değişiklik yapmadan önce
issue açıp tartışmak en sağlıklısı. Çeviri düzeltmeleri özellikle değerli!

## Lisans

[MIT](LICENSE) — dilediğin gibi kullan, değiştir, dağıt.
