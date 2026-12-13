# Nabız

[English](README.en.md)

Windows 10 için küçük bir sistem monitörü. CPU, GPU, RAM, disk ve ağ kullanımını bütün pencerelerin üstünde gösterir.

Kendi ihtiyacım için yaptım; belki başkasının da işine yarar diye paylaşıyorum.

![Üç farklı tema ve gösterim şekliyle dikey panel](docs/tr/panel.png)

![Yatay şerit düzeni](docs/tr/strip.png)

## Neler yapıyor

- CPU, GPU, RAM, disk okuma/yazma ve ağ indirme/yükleme değerlerini canlı gösterir.
- Birden fazla ekran kartı varsa her birini Görev Yöneticisi'ndeki numarasıyla ayrı gösterir.
- Her değer için ayrı gösterim şekli seçilir: satır, hız kadranı, halka, dikey/yatay bar, LED, büyük rakam, alan grafiği, ısı kutusu, çekirdek barları.
- Dikey panel ya da yatay şerit olarak durur. Altı hazır tema, özel renkler, yazı boyutu ve şeffaflık ayarı var.
- Kilitlenince tıklamalar alttaki pencereye geçer.
- Arayüz Türkçe ve İngilizce.

![Ayarlar penceresi](docs/tr/settings.png)

## Kullanım

[Releases](https://github.com/cavdar1016/nabiz/releases) sayfasından birini indir. İkisi de yönetici izni istemez:

- **`NabizSetup.exe` (kurulum):** Başlat menüsüne ekler; istersen masaüstü kısayolu koyar ve Windows ile başlatır. Güncellemek için yeni sürümü üstüne kur, ayarların korunur. Ayarlar → Uygulamalar'dan kaldırılır.
- **`Nabiz_portable.exe` (taşınabilir):** kurulum gerektirmeyen tek dosya.

Dosyalar imzalı olmadığı için Windows SmartScreen ilk açılışta uyarı gösterebilir. İstersen kaynak kodundan kendin derleyebilirsin.

- **Taşı:** sol tuşla sürükle.
- **Ayarlar:** monitöre çift tıkla, sağ tık menüsünü ya da tepsi ikonunu kullan.
- **Kilitliyken:** tepsi ikonundan ya da Nabız'ı tekrar çalıştırarak ayarlara ulaş.

Ayarlar exe'nin yanındaki `settings.json` dosyasında durur (kurulumda `%LOCALAPPDATA%\Programs\Nabiz`). Taşınabilir kopyayı başka bilgisayara ya da format sonrasına taşımak için ikisini birlikte kopyala; "Windows ile başlat" seçeneğini yeniden işaretlemen gerekir. Exe yazılamayan bir klasördeyse ayarlar `%APPDATA%\Nabiz` altına kaydedilir.

## Gereksinim

Windows 10 1607 veya üstü. GPU değeri için 1709+ ve güncel ekran kartı sürücüsü gerekir; yoksa "N/A" yazar.

Şimdiye kadar yalnızca bir bilgisayarda (Windows 10 22H2, Intel + NVIDIA) denendi. Başka bir sistemde sorun görürsen issue açabilirsin.

## Değerlerin anlamı

- **CPU:** Görev Yöneticisi ile aynı sayaç (% Processor Utility).
- **GPU:** kartın en yoğun motorunun yükü.
- **Ağ:** fiziksel kartların toplamı. VPN ve sanal kartlar çift saymamak için atlanır. Hız Mbps olarak gösterilir; ayarlardan MB/sn seçilebilir.
- **Disk ve ağ çizimleri:** hızın doğal bir tavanı olmadığı için son 120 ölçümün en yükseğine göre ölçeklenir. Ayarlardan sabit bir tavan yazılabilir.
- %2'ye kadar olan oynamalarda çizimler kıpırdamaz; kesin değer yazıdadır.

## Derleme

.NET SDK yalnızca derlemek için gerekir:

```powershell
dotnet build src\Nabiz.csproj -c Release
```

`build.ps1` aynı işi `%USERPROFILE%\dotnet-sdk` altındaki taşınabilir SDK ile yapar; başka yer için `-Sdk <klasör>`. [Inno Setup 6](https://jrsoftware.org/isinfo.php) kuruluysa `NabizSetup.exe`'yi de üretir. İkon: `py -3.12 tools\make_icon.py`.

Yeni dil eklemek için `src\Texts.En.cs` dosyasını kopyalayıp çevir, sınıfı `src\Texts.cs` içindeki `All` listesine ekle.

## Lisans

[MIT](LICENSE). Kod, [Claude Code](https://claude.com/claude-code) ile birlikte yazıldı.
