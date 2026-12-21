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

### Rıhtım / Yağmur

![Rıhtım / Yağmur](docs/previews/Rihtim-Genel.png)

Saha seçiminden **RIHTIM / YAĞMUR** seçip üç botla antrenman yapabilir veya dört kişilik lobi açabilirsiniz. Tüm oyuncular aynı sürümü kullanmalı. Maçın kurucusu sahayı seçer ve kayma kararlarını kendi bilgisayarında hesaplar.

Islak zemin fren mesafesini uzatır. Top normal zeminden daha az seker ve su birikintilerinde yavaşlar. Hızlı koşarken birikintiye girmek veya sert dönüş yapmak düşmeye neden olabilir. Birikintide tam hızla ters yöne dönmek kaymayı denemenin en kolay yoludur. Kayma can kaybettirmez ve sekiz saniye boyunca tekrarlanmaz. Bütün karakterler ve botlar aynı kurallara tabidir.

Saha, tribün ve hava efektleri çalışma sırasında `ArenaRain` dosyalarından oluşturulur. `ArenaRain.WaterAt` hem zemin kaplaması hem oyun fiziği için su birikintilerinin konumunu belirler. Oyuncu hareketini `ArenaGame.Rain.cs`, topun sürtünme ve sekmesini `ArenaGame.Movement.cs` yönetir.

Windows test sürümünde `-batchmode -nographics -arenaSmoke -rain` ile saha testini çalıştırabilirsiniz. Dört oyunculu yerel bağlantı testi için önce `-arenaMatchTest host -rain`, ardından üç ayrı oyun örneğinde `-arenaMatchTest <oda-kodu> -rain` kullanın. Kod ilk örneğin günlüğündeki `MATCH_TEST_INVITE` satırında yer alır. Her örnek için ayrı bir `-logFile` seçin.

[Kayma animasyonu](docs/previews/Rihtim-Kayma.png) · [Tribünden görünüm](docs/previews/Rihtim-Tribun.png)

## Karakterler ve testler

15 futbolcu ortak fizik ve hareket kurallarını kullanır. Aynı karakteri seçen oyuncular farklı renklerde forma giyer. Ses ve açılış dosyaları `Assets/StreamingAssets` altındadır.

Windows geliştirme sürümünde `Build/KaosArena.exe -batchmode -nographics -arenaSmoke -logFile smoke.log` komutu Mahalle sahasını test eder. Sahil için `-beach` ekleyin.

- [Oyun tasarımı](docs/game-design.md)
- [Geliştirme geçmişi](docs/development-notes.md)
- [Karakter modelleri](docs/character-assets.md) · [İlk 10 futbolcu](docs/roster-v04.md) · [Kadın futbolcular](docs/women-v05.md)
- [Sahil sahası](docs/beach-v06.md) · [Önizlemeler](docs/previews/)
- [Önceki sürümlerin test notları](docs/status.md)
- [Ağ testi](tests/NetworkTest.csproj) · [Oda kodu testi](tests/RoomTest.csproj)
