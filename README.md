# Kaos Arena

Dört kaleli futbol oyunu. Her oyuncu kendi kalesini korur. Üç gol yiyen elenir ve son kalan kazanır. Maçı lobi kurucusunun bilgisayarı yönetir. Kurucu ayrıldığında maç sona erer.

## Oyunu açma

1. Bu dalın kök klasörünü Unity **2022.3.21f1** ile açın.
2. Editörde `Assets/Scenes/Arena.unity` sahnesini açıp Play'e basın. Saha ve karakterler oyun başlarken oluşturulur.
3. Windows sürümü için **Kaos Arena → Build Windows Test** komutunu çalıştırın. Dağıtım için `Build` klasörünün tamamını paylaşın. Aynı maça katılan herkes aynı sürümü kullanmalı.

**Antrenman • 3 Bot** ile tek başınıza oynayabilirsiniz. Dört kişilik maç için sahayı seçip **Lobi Oluştur** ile oda açın. Kodu diğer üç oyuncuya gönderin. Herkes karakterini seçip **Hazırım** düğmesine bastığında kurucu maçı başlatır. Farklı ağlardan katılım için kurucunun bilgisayarına doğrudan erişim veya ortak bir sanal ağ gerekir.

**Kontroller**
WASD ile hareket edin, fareyle yön verin. Sol tuşu basılı tutup bırakarak şut çekin. Şutu hazırlarken fareyi aşağı çekerek topu kaldırabilirsiniz. Sağ tuş kayarak müdahale, boşluk zıplama, Tab izleyici kamerası ve Esc menü içindir. F11 veya Alt + Enter ile tam ekranı değiştirebilirsiniz.

## Saha seçimi

- **Mahalle** sert zeminli ilk sahadır.
- **Sahil / Kum** yavaş yuvarlanan topu ve sahaya sıçrayan dalgalarıyla kumda oynanır.

## Karakterler ve testler

15 futbolcu ortak fizik ve hareket kurallarını kullanır. Aynı karakteri seçen oyuncular farklı renklerde forma giyer. Ses ve açılış dosyaları `Assets/StreamingAssets` altındadır.

Windows geliştirme sürümünde `Build/KaosArena.exe -batchmode -nographics -arenaSmoke -logFile smoke.log` komutu Mahalle sahasını test eder. Sahil için `-beach` ekleyin.

- [Oyun tasarımı](docs/game-design.md)
- [Geliştirme geçmişi](docs/development-notes.md)
- [Karakter modelleri](docs/character-assets.md) · [İlk 10 futbolcu](docs/roster-v04.md) · [Kadın futbolcular](docs/women-v05.md)
- [Sahil sahası](docs/beach-v06.md) · [Önizlemeler](docs/previews/)
- [Önceki sürümlerin test notları](docs/status.md)
- [Ağ testi](tests/NetworkTest.csproj) · [Oda kodu testi](tests/RoomTest.csproj)
