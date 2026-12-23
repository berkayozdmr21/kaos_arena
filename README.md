# Kaos Arena

Dört kaleli futbol oyunu. Her oyuncu kendi kalesini korur. Üç gol yiyen elenir ve son kalan kazanır. Maçı lobi kurucusunun bilgisayarı yönetir. Kurucu ayrıldığında maç sona erer.

## Oynanış

[![Kaos Arena tanıtımı. Mahalle’de santra, Sahil’de kale savunması, Rıhtım’da yağmur, Zirve’de kar ve Uçuş’ta balonlar.](docs/previews/KaosArena-Tanitim.webp)](https://raw.githubusercontent.com/berkayozdmr21/kaos_arena/main/docs/previews/KaosArena-Oynanis-Tanitimi.mp4)

**[Sesli tanıtım videosunu aç](https://raw.githubusercontent.com/berkayozdmr21/kaos_arena/main/docs/previews/KaosArena-Oynanis-Tanitimi.mp4)** · 40 saniye · 720p · [MP4 dosyası](docs/previews/KaosArena-Oynanis-Tanitimi.mp4)

Mahalle’de top ortaya düştüğünde dört oyuncu da harekete geçer. Kendi kaleni koru, boşluk bulunca rakiplerinden birinin kalesine şut çek. Gol yersen top senin kalenden oyuna döner. Biri elendiğinde mücadele yeniden ortadan başlar.

Tanıtımda Mahalle ve Sahil’deki dört botlu maçlardan kesitler, Rıhtım’ın kaygan zemini, Zirve’nin karı ve balonlarla taşınan Uçuş sahası var. Görüntüler oyun içi kayıt kamerasıyla çekildi.

[Seslendirmeler ve lisanslar](docs/previews/Oynanis-Ses-Kaynaklari.txt)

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

### Zirve / Kar

![Zirve / Kar](docs/previews/Zirve-Genel.png)

**ZİRVE / KAR** dördüncü sahadır. Karla kaplı bu sahayı antrenman veya dört kişilik lobi için seçebilirsiniz. Kurucu saha seçimini, koşu hızını ve topun fizik kurallarını yönetir. Her oyuncu aynı Windows sürümünü kullanmalıdır.

Zirve'de azami koşu hızı 5,8 m/s yerine 4,64 m/s olur. Topun yuvarlanma direnci ve havadaki sürüklenmesi artar. Turuncu top ve mavi saha çizgileri yalnızca Zirve'de kullanılır. Oyuncuların nefesi ağız hareketini takip eder. Ayak ve top izleri yaklaşık dokuz saniyede kaybolur. Maç kamerasında sis, genel görünümden daha yoğundur.

Sahne ve efektler `ArenaSnow` dosyalarında, ortak geometri araçları `ArenaScenery.cs` içindedir. `ArenaGame.Movement.cs` top ve oyuncu fiziğini yönetir. Windows testinde `-arenaSmoke -snow` saha kontrollerini, `-arenaMatchTest host -snow` ile üç ayrı `-arenaMatchTest <oda-kodu> -snow` yerel bağlantı testini başlatır. Her süreçte ayrı `-logFile` kullanın. Geliştirme sürümünde `-arenaSnowCapture <boş-klasörün-tam-yolu>` ile oyun içi tanıtım kaydı alınabilir.

[Nefes buharı](docs/previews/Zirve-Nefes.png) · [Maç kamerası](docs/previews/Zirve-Gorus.png)

### Uçuş / Balon

![Uçuş / Balon](docs/previews/Ucus-Genel.png)

Beşinci sahayı **UÇUŞ / BALON** seçeneğiyle açabilirsiniz. Dört sıcak hava balonu platforma on altı halatla bağlıdır. Her sepette sekiz seyirci vardır. Sahanın yükselme hissi için bulutlar ve vadi hareket eder. Kale ve bariyer çarpışmaları sabit kalır.

Saha kenarındaki bayraklar yatay rüzgârın yönünü gösterir. `ArenaSky.WindAt` maç saatine göre esintiyi hesaplar. Kurucunun bilgisayarı bunu `ArenaState.breeze` ile herkese gönderir. `ArenaSky.Crosswind` yalnızca topun gidişine dik bileşeni uygular. Etki topun merkezi 38 cm'den yüksek olduğunda başlar, 1,95 m'de tam güce ulaşır. Yerden paslar ve dikey başlangıç atışı etkilenmez.

Windows geliştirme sürümünde `-arenaSmoke -sky` ile saha geçişleri ve çift yönlü şut testi yapılır. Yerel ağ testi için `-arenaMatchTest host -sky` çalıştırıp günlükteki davet koduyla üç ayrı `-arenaMatchTest <oda-kodu> -sky` örneği başlatın. Her biri için ayrı `-logFile` seçin. `-arenaSkyCapture <boş-klasörün-tam-yolu>` seçeneği oyun içi tanıtım görüntülerini ve sesi kaydeder.

[Seyirci sepeti](docs/previews/Ucus-Sepet.png) · [Havadan şut](docs/previews/Ucus-Sut.png)

## Karakterler ve testler

15 futbolcu ortak fizik ve hareket kurallarını kullanır. Aynı karakteri seçen oyuncular farklı renklerde forma giyer. Ses ve açılış dosyaları `Assets/StreamingAssets` altındadır.

Windows geliştirme sürümünde `Build/KaosArena.exe -batchmode -nographics -arenaSmoke -logFile smoke.log` komutu Mahalle sahasını test eder. Sahil için `-beach` ekleyin.

- [Oyun tasarımı](docs/game-design.md)
- [Geliştirme geçmişi](docs/development-notes.md)
- [Karakter modelleri](docs/character-assets.md) · [İlk 10 futbolcu](docs/roster-v04.md) · [Kadın futbolcular](docs/women-v05.md)
- [Sahil sahası](docs/beach-v06.md) · [Önizlemeler](docs/previews/)
- [Önceki sürümlerin test notları](docs/status.md)
- [Ağ testi](tests/NetworkTest.csproj) · [Oda kodu testi](tests/RoomTest.csproj)
