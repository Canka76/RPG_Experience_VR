# LightSouls · 24 saatlik teslim planı

**Hedef demo (yaklaşık 5–8 dakika)** — Atölyede ustayı bul → görevi al → kılıcı ve asayı dene → ters üçgen çizip eğitim hedefine ateş topu isabet ettir → Kurt Arenası’nı temizle → atölyeye dönüp görevi teslim et → tamamlanma mesajını gör.

Ekip işi AI ajanlarına dağıtacaksa [görev kartları, sahne sahipliği ve hazır ajan promptları](teslim-ai-gorevleri.md) üzerinden ilerleyin.

Proje özetindeki zorunlu gösterimler nesne kavrama, VR’da rün çizme ve ateş topunun hedefe çarparak hasar vermesi. Atölyedeki eğitim hedefi bu üç davranışı aynı akışta gösterir. Kurt görevi demoya oynanabilir bir başlangıç, mücadele ve kapanış verir.

## Sahne taraması

| Sahne veya sistem | Mevcut durum | Teslim için açık iş |
| --- | --- | --- |
| [Hub](../RPG_Experience/Assets/LightSouls/Scenes/Hub.unity) | Build’in ilk sahnesi. Türkçe NPC diyaloğu, parşömen, raf, kılıç, asa ve arena kapısı bağlı. Scene görünümünde düz zemin, geçici NPC ve tek başına duran kapı var. | Başlangıç yönü ve ilk hedefi göster. Eğitim hedefini, kısa kontrol anlatımını ve sahneye uygun atölye dekorunu ekle. |
| [WolfArena](../RPG_Experience/Assets/LightSouls/Scenes/WolfArena.unity) | 1 → 3 → 5 kurt, alınan silahların konduğu raf, otomatik ölüm/yeniden deneme ve zaferden sonra dönüş kapısı bağlı. Düz bir alan, raf ve kapı ile kurulmuş. Zafer yazısı İngilizce. | Silahsız yola çıkmayı engelle. Ekipmanı almaya zaman ver. Arena sınırlarını ve hedefi görünür yap. Ölüm, kalan kurtlar ve dönüş için anlaşılır geri bildirim ekle. |
| [Bilek göstergesi](../RPG_Experience/Assets/LightSouls/Scenes/WristStatusTest.unity) ve [iksir prefab’ları](../RPG_Experience/Assets/LightSouls/Prefabs/Potions) | Can/mana göstergesi ayrı test sahnesinde. Hazır can ve mana iksirleri var. Ana akıştaki iki sahnede bu prefab’lar yerleştirilmemiş. | Bilek göstergesini iki sahneye bağla. Hazır iksirleri görünür bir noktaya yerleştir ve şişenin nasıl içildiğini göster. |
| [AnaScene](<../RPG_Experience/Assets/Sahne Dosyaları/AnaScene.unity>), [BasicScene](../RPG_Experience/Assets/_Project/Scenes/BasicScene.unity), [RuneDrawingSandbox](../RPG_Experience/Assets/_Project/Scenes/RuneDrawingSandbox.unity) | Asa/ateş topu ve hedef kuklası örnekleri ile ayrı rün test sahnesi var. | Hedefi ve çalışan XR girişini Hub’da kullan. Rün doğrulamasını hedef cihazda gerçek kontrolcüyle sına. |
| [Orman](<../RPG_Experience/Assets/Sahne Dosyaları/Orman.unity>), [SampleScene](../RPG_Experience/Assets/_Project/Scenes/SampleScene.unity) ve test sahneleri | Orman ve SampleScene ana göreve bağlı değil. SampleScene build listesinde ayrıca aktif. Diyalog, kurt dalgaları, bilek ve etkileşim için test sahneleri mevcut. | Gerekli dekoru mevcut sahnelerden al. Teslim build’inin sahne listesini Hub ve WolfArena üzerinden doğrula. |
| [Minion ve boss](../RPG_Experience/Assets/LightSouls/Editor/Combat/CombatTestSceneBuilder.cs) | AI ve test sahnesi üreticisi var. Hub’dan erişilebilen bir boss karşılaşması yok. | Boss puan kalemiyse çalışan kurt demosu ve ilk build çıktıktan sonra ele al. |

## P0 · Teslim ve oynanabilirlik

- [ ] **Teslim hedefini ilk saat içinde sabitle.** Quest APK isteniyorsa Unity 6000.0.71f1’in bu kurulumunda Android Build Support bulunmuyor. SDK/NDK ve OpenJDK ile modülü eklemek veya hazır bir ekip makinesi kullanmak gerekiyor. PCVR hedefinde Windows build ve başlığın OpenXR çalışma zamanı ile ilk açılışı doğrula. İlk deneme build’ini bugün işin başında çıkar.
- [ ] **İlk 30 saniyeyi anlaşılır yap.** Hub açılışında usta ve “Konuş” etiketi zaten görünüyor. Hangi tuşla konuşulacağını, sol çubukla ışınlanmayı, sağ çubukla dönüşü ve kavrama tuşunu sahnenin içinde göster. Diyaloğun son satırını ilerletince “Görev alındı · Raftan bir silah al” mesajı görünsün. Parşömen kısa görev özeti olarak kalsın.
- [ ] **Rünü güvenli bir yerde öğret.** Hub’a kukla veya görünür bir hedef, ters üçgen görseli ve kısa talimat koy. Sağ elde asa → tetiği basılı tut → ters üçgen çiz → tetiği bırak. Gerçek kontrolcüyle geçerli ve geçersiz çizimi, ateş topunun isabetini ve mana düşüşünü doğrula. Atışın doğrulandığı, çizimin reddedildiği ve mananın yetmediği anlarda ayrı geri bildirim ver.
- [ ] **Silahsız giriş kilitlenmesini gider.** Görevi tamamlayan oyuncu raftan hiçbir şey almadan kapıdan geçebiliyor. Arena sadece Hub’da gerçekten alınan silahları rafa koyuyor ve dönüşü zaferden sonra açıyor. En az bir silah alınana kadar girişe izin verme ve rafta ne yapılması gerektiğini göster. Silah bırakma, kaybolma ve ölüm sonrası yeniden alınabilirliği dene.
- [ ] **Arena başlangıcını ve zorluğu test et.** İlk dalga sahne açılınca başlıyor. Oyuncuyu rafa bakacak şekilde doğur ve ilk saldırıdan önce silahı alabileceği kısa bir süre ver. Acemi bir oyuncuyla kılıç isabetini, kurt hasarını ve son dalgayı dene. Dalga zaman aşımı yaşayan kurtları sahnede bırakabildiği için kalabalıklaşma ve bir kurdun takılıp çıkışı kapalı tutması senaryolarını kontrol et. Gerekirse dalga boyutunu düşür.
- [ ] **Canı, manayı ve ölüm nedenini görünür yap.** Bilek göstergesini ana rig’de doğrula. Tutup bırakma gösterimi için Hub’da parşömenin yanına bir hazır iksir koy. Oyuncu öldüğünde kısa bir “Yenildin · Arena yeniden başlıyor” bildirimi göster. Yeniden doğunca tam can/mana, ilk dalga ve alınan silahlar geri gelsin. İkinci deneme de tamamlanabilsin.
- [ ] **Oyuncuya bittiğini söyle.** Zafer yazısını “Kurtlar yenildi · Atölyeye dön” yap ve dönüş kapısını işaretle. Dönüşte usta ile görev teslimi tetiklenince “Kurt Sınavı tamamlandı” göster. Hub’daki mevcut tek seferlik can/mana yenilemesini görünür bir ödül olarak belirt.
- [ ] **Temiz build’i baştan sona oyna.** Hub’dan başlayıp gerçek XR girdisiyle NPC, kavrama, kapı, rün, hasar, ölüm/yeniden deneme ve görev teslimini doğrula. Bir denemeyi kılıç, bir denemeyi asa ağırlıklı yap. Başlıkta denenmiş build’i paketle ve kısa kurulum/kontrol notu ekle.

## P1 · Demo çalıştıktan sonra

- [ ] **İki sahneyi ayırt edilir yap.** Hazır asset’lerle Hub’a duvar, çalışma masası, ışık ve karakter modeli. Arena’ya görünür çevre sınırı, kurtların geldiği yön ve kapı çevresine işaret ekle. Dekor sonrasında teleport yüzeyleri, collider’lar, NavMesh, giriş yönü ve VR ölçeğini tekrar kontrol et.
- [ ] **Hazır iksirleri oyuna al.** En az bir can ve bir mana iksiri koy. “Kavra, ağzına götür ve eğ” ipucunu ekle. Azalan barı doldurma, tek tüketim ve yere düşürme senaryolarını dene.
- [ ] **En gerekli ses ve titreşimleri bağla.** Kılıç isabeti, rün onayı/hatası, oyuncu hasarı ve kapı açılışında oyuncunun sonucu anladığını kontrol et. Türkçe metinleri başlıkta normal mesafeden oku.
- [ ] **Sunumu toparla.** Başlangıca oyun adı ve tek satır amaç ekle. Kısa bir demo kaydı hazırla. Quest hedefinde canlı oynanışta kare süresi düşen noktaları ölç ve yalnızca belirgin sorunları düzelt.

**Teslim sonrası adaylar** — Boss ve ikinci zindan, fiziksel iksir üretimi, mikrofonla komut, tam ayarlar menüsü, kayıt ve envanter. Öğretim hedefi için bir rün tabelası ve kukla yeterli.

## Zaman planı

| Kalan iş süresi | Teslim noktası |
| --- | --- |
| 0–2 saat | Hedef cihazı ve ilk build’i doğrula. Hub’dan başlayan ilk turu dene ve akışı bozan sorunları sırala. |
| 2–8 saat | İlk etkileşimler, rün eğitimi, silah kapısı, arena hazırlığı ve savaş girdilerini bitir. Ortam ve build çalışmaları paralel ilerleyebilir. |
| 8–14 saat | Bilek, ölüm, zafer ve görev teslimi. Yalnızca bu akış çalışınca ortam, iksir ve ses cilasına geç. |
| 14–20 saat | Özellikleri dondur. Hedef cihazda biri ilk kez oynayan bir kişiyle turları tamamla. Akışı bozan hataları düzelt. |
| 20–24 saat | Son build, tekrar test, kurulum/kontrol notu ve demo kaydı. Süreyi build ve paketleme sorunları için de ayır. |

## Kabul turu

- [ ] İlk kez oynayan biri dışarıdan yönlendirme almadan ustayı buluyor, görevi alıyor ve silahını kavrıyor.
- [ ] Kukla gerçek bir rünle vuruluyor. Geçersiz çizimde ateş topu çıkmıyor. Geçerli çizimde mana düşüyor ve isabet anlaşılıyor.
- [ ] Oyuncu silahsız arenaya giremiyor. Arenada alınan silah erişilebilir. Son kurt yenilince dönüş açılıyor.
- [ ] Ölümde arenaya sağlıklı dönülebiliyor. Zaferden sonra ustayla konuşunca görev tamamlanıyor ve ödül bir kez uygulanıyor.
- [ ] Teslim build’i hedef cihazda Hub’dan açılıyor, geçişleri tamamlıyor ve demo sırasında oyunu durduran hata üretmiyor.

Unity’de Hub’ın Play Mode açılışı ve simülatörün görünmesi doğrulandı. WolfArena Scene görünümünde incelendi. İkinci Unity örneği proje zaten açık olduğu için Play Mode testlerini çalıştıramadı. Mevcut testler kurtların öldürülmesini doğrudan hasar çağrısıyla, rünü örnek çizgi verisiyle tetikliyor. Uçtan uca gerçek kontrolcü turu ve hedef cihaz build’i hâlâ doğrulanacak. [Mevcut uçtan uca test listesi](../RPG_Experience/Assets/LightSouls/Docs/E2E_TestChecklist.md)
