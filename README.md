# Rıhtım

Windows için cam görünümlü, Türkçe bir dock.

*A glass-style dock for Windows with a Turkish interface: folder panels, instant file and content search, open windows, volume, Wi‑Fi, Bluetooth, battery and clock.*

## Neler yapar

- Klasörün üzerine gelince içindekiler yana doğru açılır
- **Ctrl + Boşluk** ile dosya, program ve belge içeriği arar (txt, md, csv, docx, xlsx, pptx). Türkçe karakter ayırmaz: "yazilim" yazınca "yazılım" da bulunur
- Açık pencereleri listeler, tek tek ya da topluca kapatır
- Ses, Wi‑Fi, Bluetooth, pil, saat ve takvim
- Klasör, program ve site eklenir; simgeler kendi resminizle değiştirilebilir
- Birden fazla ekranda çalışır
- İsterseniz Windows görev çubuğunu gizler

## Kurulum

1. [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0) kurulu olmalı
2. [Son sürümden](https://github.com/Limonluck/rihtim/releases/latest) `Rihtim.zip` dosyasını indirip bir klasöre çıkarın
3. `Rihtim.exe` dosyasını açın

Program imzalı değildir, Windows ilk açılışta uyarı gösterebilir. İsterseniz aşağıdaki adımla kendiniz derleyebilirsiniz.

`PdfOnizle.exe` ve `Baglanti.exe`, `Rihtim.exe` ile aynı klasörde kalmalı. Bilgisayarla birlikte açılması için `Rihtim.exe` kısayolunu `shell:startup` klasörüne koyun.

## Kullanım

| İş | Nasıl |
|---|---|
| Aramak | Ctrl + Boşluk |
| Ayarlar | Dock üzerinde sağ tık |
| Simge boyu | Dock üzerinde Ctrl + fare tekerleği |
| Ses seviyesi | Ses simgesi üzerinde fare tekerleği |
| Kapatmak | Sağ tık, "Rıhtımı kapat" |

Görev çubuğunu gizlediyseniz ve program beklenmedik şekilde kapandıysa `Rihtim.exe` dosyasını yeniden açıp sağ tık menüsünden çubuğu geri getirin.

## Gizlilik

Arama dizini yalnızca bellekte tutulur, program internete bir şey göndermez. Ayarlar `Rihtim.exe` yanındaki `ayarlar.json` dosyasındadır.

Arama, belgelerin içindeki eşleşen satırı ekranda gösterir. Şifrelerinizi metin dosyasında tutuyorsanız onlar da arama sonucunda görünebilir.

## Derleme

Windows 10/11 x64 ve [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) gerekir.

```powershell
powershell -ExecutionPolicy Bypass -File derle.ps1
```

Çıktı `cikti` klasörüne yazılır.

## Lisans

[MIT](LICENSE)
