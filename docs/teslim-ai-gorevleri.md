# LightSouls · AI ajanlarıyla 24 saatlik teslim

**Teslim hedefi** — Oyuncu Hub’da ustayla konuşur, ekipmanı alır, gerçek bir rünle eğitim kuklasına isabet eder, Kurt Arenası’nı temizler ve ustaya dönüp görevi teslim eder. Bu akış hedef cihazda doğrulanır. [Sahne taraması ve temel 24 saat planı](teslim-24-saat.md)

AI ajanlarıyla süreyi kısaltan değişiklik, kod ve prefab işlerini paralel hazırlayıp sahneye bağlama işini dosya sahiplerine vermek. Fiziksel kontrolcü, başlık ve teslim build’i doğrulaması ekipte kalır. Süreler başlangıçtan itibaren geçen zamanı gösterir.

## Teslim dalı ve görev sonuçları

Dal `teslim/lightsouls-demo`. İstenen çıktılar Meta Quest APK ve Windows PCVR EXE. [Paketleme komutları ve kontrol notu](teslim-kurulum.md)

| Görev | Değişen davranış | Açık doğrulama |
| --- | --- | --- |
| 01 · Build | Windows için kurulu olan Mono kullanılıyor. Teslim listesinde Hub ilk, arena etkin, eski SampleScene devre dışı. Android derleme modülleri Unity Hub üzerinden ekleniyor. | İki platformun build sonucu ve cihaz açılışı. |
| 02 · Silah kapısı | Diyalog rafı açıyor. Arena kapısını kılıç veya asanın ilk gerçek XR seçimi açıyor. Yeni davranış Play Mode testlerine eklendi. | Başlıkta iki farklı silahla kapıyı dene. |
| 03 · Rün | Hedef isabette yeşil olup tekrar hazır hale geliyor. Asa atış, hatalı rün ve yetersiz manayı ayrı bildiriyor. | Kontrolcüyle gerçek rün çizimi, isabet ve okunabilirlik. |
| 04 · Hub | Görev panosu ilerlemeye göre metin değiştiriyor. Eğitim hedefi ve ekipman talimatı sahnede. Ustaya dönüşte tamamlanma ve ödül görünüyor. | İlk kez oynayan biriyle başlangıç ve görev teslimi. |
| 05 · Arena | Girişte 5 saniye hazırlık, önde ekipman rafı, Türkçe zafer ve dönüş, yenilgide kısa bildirimle yeniden deneme. 1 → 3 → 5 dalga sayıları korundu. | Gerçek kontrolcüyle savaş dengesi, retry ve dönme. |
| 06 · Bilek | Refler iki sahnenin PlayerStats bileşenlerine bağlı. | Farklı bilek açılarında okunabilirlik. |
| 07 · İksir | Can/mana şişeleri Hub rafında. Türkçe levha kavrama ve içmeyi anlatıyor. Etki ve tek tüketim kuralları korundu. | Eksik kaynakla içme ve sahnede yere bırakma. |
| 08 · Ortam | Hub duvarları ve arena sınırı mevcut malzemelerle yerleşti. | İki sahnenin görünümü ve cihazda kare süreleri. |
| 09 · Ses ve haptik | Kılıç isabeti, oyuncu hasarı ve açılan kapı artık sesli. Kılıç gerçek isabette titreşiyor. | Cihazda ses seviyesi ve kontrolcü titreşimi. |
| 10 · QA | Sahne ve prefab referansları kontrol edildi. Unity Play Mode turu çalıştırılıyor. | Test sonuçları ve gerçek cihaz turu. |
| 11 · Son paket | Her iki platform için komut satırı build girişleri ve kurulum notu hazır. | Son dosyalar, kurulum testi ve demo kaydı. |

## Dağıtım ve birleştirme

| Zaman | Paralel işler | Birleştirme ve kontrol |
| --- | --- | --- |
| 0–2 saat | **01** ilk build ve cihaz, **02** silah kapısı, **03** rün ve hedef, **05** arena, **06** bilek göstergesi. | Bir ekip üyesi teslim platformunu netleştirir. Hub sahibi **04** ile öğretim metnini ve yerleşimi hazırlayabilir. |
| 2–8 saat | **02**, **03**, **05** ve **06** ilk çalışır sürümlerini hazırlar. | Hub sahibi **04** içinde 02 ve 03’ü bağlar. Hub ve arena sahipleri kendi sahnelerine 06’yı bağlar. Birleştirilmiş ilk oyun turu yapılır. |
| 8–14 saat | **10** ilk uçtan uca testi yapar. Vakit varsa **07** iksir, **08** ortam, **09** ses ve titreşim hazırlanır. | Önce akışı kesen hatalar çözülür. Hazır cila değişikliklerini yalnızca ilgili sahne veya prefab sahibi bağlar. |
| 14–20 saat | Özellikleri dondur. **10** başlıkta iki tur oynar. **11** teslim paketini ve kısa kontrol notunu hazırlar. | Tek entegrasyon sorumlusu son build adayını seçer. |
| 20–24 saat | **11** son build, yeniden kurulum testi ve kısa demo kaydı. | Aynı build dosyası test edilip paketlenir. |

- **Sahne sahipliği.** `Hub.unity` dosyasını 04, `WolfArena.unity` dosyasını 05 kaydeder. Diğer ajanlar prefab, script veya somut Inspector bağlantı notu teslim eder. İki sahip aynı ekip üyesi olabilir. Aynı Unity proje klasörünü birden fazla editörle açmak yerine bağımsız checkout varsa onu kullanın ya da editör erişimini sıraya koyun.
- **Paylaşılan dosyalar.** 02 görev/ekipman erişim mantığının, 03 asa ve rün dosyalarının, 06 bilek prefab’ının sahibidir. Sonraki iş aynı dosyaya dokunacaksa ilk değişiklik birleştirildikten sonra o dosyanın sahibine teslim edilir. Build ayarlarını 01 ve 11 aynı teslim sorumlusu üzerinden yürütür.
- **Ortak PlayMode testleri.** Silahsız giriş değişikliği, mevcut `WolfQuestSceneTests` dosyasındaki “konuşma biter bitmez kapı açık” beklentisini değiştirir. Arena hazırlık süresi eklenince ilk kurt için bekleme gerekebilir. 02 ve 05 bu iki beklentiyi tek birleştirme sırasında günceller.
- **Birleştirme.** Her iş küçük, gözden geçirilebilir bir diff teslim eder. Birleştiren kişi Unity’de eksik Inspector referansı, beklenmeyen sahne değişikliği ve kırmızı Console hatası kontrolü yapar. İlgili `.meta` dosyaları değişiklikle birlikte gider.
- **Test kaydı.** Hazır testleri çalıştırın ve sonucu otomasyon, Editör/simülatör veya fiziksel başlık olarak yazın. XR Interaction Simulator bu projede Editör’e özel. Başlıksız Windows açılış kontrolü ile başlıkta oynanabilirlik için ayrı kayıt tutun. Proje kilidi ya da donanım erişimi varsa hangi adımın açık kaldığını kaydedin.
- **Teslim biçimi.** Her ajan görevin sonunda değişen dosyaları, sahne sahibinin uygulayacağı Inspector adımlarını, test sonucunu ve kalan engelleri dört kısa maddeyle verir.

## 01 · Teslim platformu ve ilk build (P0)

**Amaç.** Paketleme hatasını ilk iki saatte ortaya çıkarmak. Quest APK gerekiyorsa incelenen Unity 6000.0.71f1 kurulumunda Android Build Support görünmedi. Bu durumda modülü Unity Hub’dan tamamlayacak veya hazır makine sağlayacak kişi erkenden belirlenir.

**Kapsam.** `ProjectSettings/EditorBuildSettings.asset`, hedefe ait Build Profile ve XR ayarları. Hub ilk sahne, WolfArena erişilebilir olmalı. SampleScene teslimde kullanılacaksa rolünü kayda geçir. Teslim platformu henüz kararlaştırılmadıysa mevcut Windows desteğiyle açılış testi al ve sonucu geçici doğrulama olarak kaydet.

**Kabul.** Build sonucu, Unity sürümü, hedef platform, build dosyasının yolu ve Hub’a ilk açılış sonucu belli. Quest kurulumu veya PCVR OpenXR doğrulaması cihaz varsa yapılmış.

**AI promptu**

```text
LightSouls Unity projesinde 01 numaralı işi uygula. Repo içindeki RPG_Experience projesini kullan. Unity 6000.0.71f1, XRI 3.4.1 ve mevcut OpenXR/Build Profile ayarlarını incele. Teslim hedefi belirtilmişse o hedef için bugün bir deneme build’i çıkar. Belirtilmemişse mevcut Windows desteğiyle geçici açılış testi yap ve hedef kararı açık olarak raporla. Hub’ın ilk, WolfArena’nın etkin olduğunu doğrula. SampleScene’in teslim profilindeki durumunu raporla. Sahneleri değiştirme. Çıktı yolu, build sonucu, ilk açılış, test edilen ortam ve varsa tam hata metnini ver.
```

## 02 · Silahsız arena girişini önleme (P0)

**Amaç.** Diyaloğu bitirip ekipman almadan arenaya giren oyuncunun içeride mahsur kalmasını önlemek.

**Kapsam.** `HubQuestGiver`, `WolfQuestRun`, `QuestGearPickup` ve gerekirse mevcut geçiş API’si. Diyalog tamamlanınca rafın kilidi açılsın. Arena kapısı ilk başarılı XR kavramasından sonra açılabilsin. Durumu ve oyuncu metni için gereken bağlantıları 04’e ver.

**Kabul.** Görevden önce ekipman alınamıyor. Görevden sonra silah alınmadıysa kapı geçiş yapmıyor. Kılıç veya asadan herhangi biri ilk tutuşta yeterli. Alınan ekipman sahne geçişinde, yeniden denemede ve Hub’a dönüşte korunuyor.

**AI promptu**

```text
RPG_Experience/Assets/LightSouls altında 02 numaralı işi uygula. HubQuestGiver, WolfQuestRun ve QuestGearPickup akışını izle. Görev kabulünde rafı aç, arena geçişini en az bir ekipmanın oyuncu tarafından başarılı XR seçimiyle alınmasına bağla. İki silahtan biri yeterli. Mevcut görev tekrarlarını, sahne dönüşünü ve SceneLoadout davranışını koru. Hub ve WolfArena sahne dosyalarını kaydetme. Hub sahibine bağlanacak olayları ve “Önce raftan bir silah al” metninin hangi durumda gösterileceğini aktar. Mevcut WolfQuest testlerinden ilgili olanları çalıştır ve silahsız giriş için gerekiyorsa odaklı regresyon testi ekle. Değişen dosyaları ve doğrulama sonucunu ver.
```

## 03 · Rün, ateş topu ve güvenli eğitim hedefi (P0)

**Amaç.** Oyuncu savaşa girmeden önce gerçek kontrolcüyle ters üçgeni deneyip sonuç aldığını anlayabilsin.

**Kapsam.** `QuestStaff.prefab`, `SpellGestureInput`, `UnistrokeRuneRecognizer`, `FireballSpellCaster`, `DamageableTarget` ve mevcut kukla örneği. Kullanılabilir bir hedef prefab’ı veya var olan hedefin kurulumu ile kısa Türkçe rün talimatını 04’e teslim et. Başarılı atış, reddedilen rün ve yetersiz mana ayırt edilebilsin.

**Kabul.** Doğru rün ateş topu çıkarır, mana harcar ve hedef isabette belirgin tepki verir. Hatalı rün ve yetersiz mana atış üretmez. Art arda denemede hedef kullanılabilir kalır veya yeniden hazır hâle gelir. Mevcut asanın arena kullanımı çalışır.

**AI promptu**

```text
LightSouls için 03 numaralı işi uygula. QuestStaff.prefab ve mevcut rün → ateş topu → DamageableTarget hattını yeniden kullan. BasicScene veya AnaScene’deki kukla örneğinden Hub’a yerleştirilebilen tekrar kullanılabilir bir eğitim hedefi çıkar ya da var olan uygun prefab’ı belirle. Sağ elde asa, tetik basılıyken ters üçgen çiz, hedefe yönel ve bırak akışını mevcut girdilere göre doğrula. Başarı, hatalı rün, yetersiz mana ve isabet için ayrı anlaşılır geri bildirim sağla. Hub ve WolfArena dosyalarını kaydetme. Hub sahibine prefab yolunu, ölçek/yerleşim bilgisini ve Türkçe talimatı ver. Örnek rün girdisi, simülatör ve gerçek kontrolcü testlerinden hangilerini yaptığını ayrı ayrı yaz.
```

## 04 · Hub sahnesi, ilk yönlendirme ve görev teslimi (P0)

**Amaç.** Oyuncu dışarıdan açıklama almadan ustayı, silahları, alıştırmayı ve arenayı bulsun. Dönüşte oyunun tamamlandığını anlasın.

**Kapsam.** `Hub.unity` sahne sahipliği. Var olan “Konuş” işaretine gerçek girdi talimatını ekle. Görev kabulü, silah koşulu ve hedef için 02/03 çıktısını bağla. Parşömenin yanına tutup bırakılabilen bir hazır iksir koy. 06 hazır olunca bilek göstergesini bağla. Görev teslimi metnini ve tek seferlik can/mana yenilemesinin oyuncuya gösterilmesini düzenle.

**Kabul.** Açılışta usta ve ilk adım belli. Diyaloğun ardından rafın açılması, silah alınınca kapının açılması ve hedef alanı anlaşılır. Dönüşte “Kurt Sınavı tamamlandı” görünür ve ödül bir defa uygulanır.

**AI promptu**

```text
04 numaralı işin Hub.unity sahibisin. Sahneyi Play Mode’da ilk kez giren oyuncu gibi incele. Var olan NPC, parşömen, raf ve kapıyı kullan. Konuşma ve kavrama tuşunu sahnede göster; görev kabulünde “Raftan bir silah al” yönlendirmesini ve 02’nin kapı durumunu bağla. 03’ün eğitim hedefini ve ters üçgen talimatını rafa yakın, güvenli bir yere yerleştir. Gösterim için hazır bir iksir yerleştir, 06’nın bilek göstergesini kendi rig’ine bağla. Kurtlar yenilip oyuncu ustaya dönünce Türkçe tamamlanma ve mevcut can/mana ödülü bilgisini göster. Ödülün bir kez verilmesini koru. 02 veya 03 henüz hazır değilse tamamlanmış gibi işaretleme ve bekleyen bağlantıyı yaz. WolfArena’yı kaydetme. Hub açılışını ve sahnedeki referansları doğrula.
```

## 05 · WolfArena başlangıcı, dalga dengesi ve dönüş (P0)

**Amaç.** Oyuncu ilk saldırıdan önce silahını bulabilsin, ölünce ne olduğunu anlasın ve son kurttan sonra çıkışı görebilsin.

**Kapsam.** `WolfArena.unity` sahne sahipliği. `WolfArenaProgress`, `WaveEncounter`, `SceneLoadout` ve `WolfArenaNavigation`. Spawn yönü, rafa erişim, kısa hazırlık, ölüm bildirimi, geri dönüş ve zafer metni. 06 hazır olunca arena rig’ine bilek göstergesini bağla.

**Kabul.** İlk dalga ekipman alınabilecek süreden sonra gelir. Erken öldürmeler ve zaman aşımından kalan kurtlar sonunda çıkış doğru açılır. Ölüm yeni denemeyi tam can/mana ve alınan silahlarla başlatır. Zaferden sonra Türkçe dönüş yönlendirmesi görünür.

**AI promptu**

```text
05 numaralı işin WolfArena.unity sahibisin. Girişte oyuncuyu ekipman rafını görebilecek biçimde yerleştir. İlk kurt saldırısından önce kısa hazırlık süresi ver. Sahnedeki 1 → 3 → 5 dalga ayarını ve zaman aşımından kalan kurtların zafer hesabını mevcut WaveEncounter ile doğrula, deneme sonucu gerektiriyorsa dalgaları sadeleştir. Ölümde kısa Türkçe neden/yeniden başlama bildirimi göster ve mevcut retry hattının can/mana ile alınan ekipmanı geri getirdiğini kontrol et. Zaferde “Kurtlar yenildi · Atölyeye dön” metnini ve dönüş kapısını görünür yap. 06’nın bilek göstergesini arena rig’ine bağla. Hub’ı kaydetme. WolfWaveSceneTests ve ilgili tekrar testlerinden sonuç ver, gerçek cihaz gerektiren dengeleri açık bırak.
```

## 06 · Can ve mana göstergesini iki sahneye hazırlama (P0)

**Amaç.** Oyuncu can ve mana durumunu hareket ederken ve sahne değiştirirken bileğinde okuyabilsin.

**Kapsam.** `WristStatus.prefab`, `WristStatusView`, `WristStatusTest.unity` ve mevcut `PlayerStats`. Örnek sahnenin çalışır bağlantısını tekrar kullan. Hub ve arena sahiplerine aynı kurulum tarifini ver.

**Kabul.** Hasar, mana harcama, iksir ve yeniden doğma göstergede doğru görünür. Tek gösterge etkin. Sahne sahipleri yerleşimi kendi sahnelerinde doğrular.

**AI promptu**

```text
06 numaralı işi uygula. WristStatusTest.unity içindeki WristStatus.prefab ve PlayerStats bağlantısını incele. Mevcut göstergeyi Hub ve WolfArena rig’lerine uygulanabilir hâle getir. Gerekliyse yalnızca bilek prefab’ında veya ilgili UI kodunda düzeltme yap. 04 ve 05’e tam hierarchy konumunu, Inspector alanlarını ve okuma mesafesini kontrol etme adımlarını ver. Hub veya WolfArena dosyalarını kaydetme. Can, mana, kapanıp açılma ve sahne yeniden yüklemesi için mevcut WristStatus testlerini kullan. Hangi davranışın hangi ortamda doğrulandığını bildir.
```

## 07 · Hazır iksirler ve içme geri bildirimi (P1)

**Amaç.** Oyuncu iksiri ne zaman ve nasıl içeceğini bilsin. Can ve mana iksirlerinin farkı görünsün.

**Kapsam.** Mevcut `HealthPotion`, `ManaPotion`, `PotionDrinkDetector` ve etki prefab’ları. 04’teki hazır şişeyi kullan. Vakit varsa iki türü etiketle, arena sahibine uygun güvenli yerleşim ver. Fiziksel üretim teslim sonrasına kalır.

**Kabul.** Elde ağıza yaklaştırıp eğince doğru kaynak artar ve şişe bir kez tüketilir. Yerde bırakılan şişe tüketilmez. İpucu başlık mesafesinde okunur.

**AI promptu**

```text
07 numaralı işi uygula. Mevcut HealthPotion ve ManaPotion prefab’larını ve PotionDrinkDetector davranışını kullan. Türkçe can/mana ayrımı ve “Kavra, ağzına götür ve eğ” ipucunu hazırla. PotionFlowTests ve içme jesti için mevcut testleri çalıştır. Tek tüketim, doğru kaynak ve yere bırakma davranışını doğrula. Hub/WolfArena dosyalarına yazma; 04 ve 05’e prefab yolları ile güvenli yerleşimi ver. Yeni crafting sistemi açma.
```

## 08 · Hub ve arena çevresi (P1)

**Amaç.** Atölye ve arena birbirinden ayırt edilsin. Oyuncu yönü ve oynanabilir sınırı görebilsin.

**Kapsam.** Projedeki hazır çevre varlıklarından atölye içi ve arena sınırı için ayrı dekor grupları. Önce kapı, raf, NPC ve hedefin görünürlüğü. Yerleştirmeyi sahne sahipleri yapar.

**Kabul.** Dekor teleport hedeflerini ve erişimi kapatmıyor. Collider ile görsel sınır örtüşüyor. Kurtların NavMesh’i ve spawn noktaları çalışıyor. Kapı yazıları okunuyor.

**AI promptu**

```text
08 numaralı işi uygula. Projedeki hazır asset’lerle Hub için atölye çevresi, WolfArena için okunur sınır ve kapı işaretleri hazırla. Sahne başına ayrı prefab veya net yerleşim tarifi ver. Hub ve WolfArena sahnelerini kaydetme. Sahne sahiplerine teleport alanı, collider, ölçek, kapı açıklığı ve kurt NavMesh kontrolü için kısa liste bırak. Hedef ve ekipman rafı görünür kalsın. Yeni asset ithalatı veya kapsamlı ışıklandırma yalnızca mevcut varlıklar yetmezse gündeme gelsin.
```

## 09 · İsabet, hasar ve kapı geri bildirimi (P1)

**Amaç.** Oyuncu kılıcın isabetini, aldığı hasarı ve kapının açıldığını ses veya titreşimle fark etsin.

**Kapsam.** Var olan ses klipleri, `GrabHaptics`, kılıç, `PlayerStats` ve kapı olayları. Rün geri bildiriminde 03’ün yaptığı bağlantıyı kullan. Paylaşılan prefab değişikliği gerekiyorsa dosya sahibine net bağlantı adımı ver.

**Kabul.** Her olayda doğru geri bildirim bir kez çalar. İsabetsiz sallamada isabet sesi çıkmaz. Simülatörde ses, fiziksel kontrolcüde titreşim ayrı kontrol edilir.

**AI promptu**

```text
09 numaralı işi uygula. Kılıç isabeti, oyuncu hasarı ve arena kapısının açılışı için mevcut olayları ve ses/haptik bileşenlerini incele. En az değişiklikle duyulur ve ayırt edilebilir geri bildirim hazırla. 03’ün rün bağlarını yeniden kurma. Başka ajana ait sahne veya prefab için olay kaynağını, hedef bileşeni ve klibi içeren bağlantı notu ver. Aynı olayın iki kez çalmadığını kontrol et. Başlık yoksa fiziksel haptik testini açık olarak raporla.
```

## 10 · Entegrasyon, oyuncu turu ve hata önceliği (P0)

**Amaç.** Otomatik doğrulamayı ve gerçek oyuncu deneyimini ölçmek. Son saatlerde yalnızca teslimi bozan hataların önüne geçmek.

**Kapsam.** [Mevcut E2E listesi](../RPG_Experience/Assets/LightSouls/Docs/E2E_TestChecklist.md), mevcut EditMode/PlayMode testleri ve birleştirilmiş build. Biri kılıç, biri asa ağırlıklı iki tur. Turun birinde ölümü ve retry’ı dene. Mümkünse turlardan birini oyunu ilk kez gören biri oynasın.

**Kabul.** Her adım için başlık/simülatör/otomasyon durumu belli. Akışı kesen hatanın sahnesi, tekrar adımı, gözlenen sonucu ve sahibi var. Düzeltilen hata aynı senaryoda tekrar denenmiş.

**AI promptu**

```text
10 numaralı QA işini uygula. Birleştirilmiş sürümde Hub → WolfArena → Hub akışını kontrol et. Silahsız kapı, silahın yeniden alınması, gerçek rün çizimi, hatalı rün, az mana, kılıç ve ateş topu hasarı, ölüm/yeniden deneme, son kurt, dönüş ve tek seferlik ödülü kapsa. Proje testlerini çalıştırabildiğin ölçüde çalıştır. Otomasyon, simülatör ve fiziksel başlık kanıtını ayrı yaz. İnsan veya cihaz gereken adımı devret ve doğrulanmadı olarak işaretle. Akışı kesen her hata için sahne, tekrar adımı, gözlenen/beklenen sonuç ve ilgili görev sahibini yaz. Test esnasında bulduğun ilgisiz işleri genişletme.
```

## 11 · Son build, kontrol notu ve kısa demo kaydı (P0)

**Amaç.** Teslimi alan kişi paketi açıp başkasına sormadan oyuna girebilsin.

**Kapsam.** 01’in doğruladığı hedef ve profil. Birleştirilmiş son sürüm, build paketi, kısa kurulum/kontrol notu ve vakit varsa demo kaydı. Ana sahneye oyun adı veya tek satır amaç eklenecekse 04’e ver.

**Kabul.** Paketin adı ve sürümü belli. Test edilen son build ile teslim edilen dosya aynı. Kurulum, kontroller ve bilinen sınırlamalar yazılı. Video varsa gerçek menü ve oynanıştan alınmış.

**AI promptu**

```text
11 numaralı teslim işini uygula. 01’in hedef platformunu ve 10’un test sonuçlarını kullan. Son birleştirilmiş sürümden teslim build’i üret ve mümkünse hedef cihazda aynı dosyayı kurarak Hub açılışı, rün, arena geçişi ve dönüşü yeniden doğrula. Kısa kurulum ve kontrol notuna hedef cihazı, Unity sürümünü, etkileşimleri, bilinen kısıtları ve build yolunu ekle. Vakit ve erişim varsa NPC → gerçek rün isabeti → arena → görev teslimini gösteren kısa kayıt hazırla. Dosyaları ekip için hazırla; dışarı gönderme veya yayımlama işi bu görevin dışında.
```

## Entegrasyon sorumlusu için genel AI promptu

```text
LightSouls/RPG_Experience_VR projesinin 24 saatlik teslimini koordine et. docs/teslim-24-saat.md ve docs/teslim-ai-gorevleri.md dosyalarını oku. Teslim hedefi Hub → usta → ekipman → gerçek rünle eğitim hedefi → Kurt Arenası → Hub → görev teslimi. 01, 02, 03, 05 ve 06’yı paralel hazırlığa al. 04 Hub.unity’nin, 05 WolfArena.unity’nin tek düzenleyicisi olsun. Aynı prefab veya scripti kullanan görevleri dosya sahibinden geçir ve bağımlılıklarını birleştirmeden sahne bağlantısı yapma.

Her işten değişen dosyaları, Inspector bağlantılarını, çalıştırılan testleri ve açık kalan doğrulamayı iste. İlk birleşik turda silahsız giriş, rün isabeti, ölüm/yeniden deneme ve dönüş engellerini çöz. P1 çalışmasını tamamlanmış P0 akışının ardından bağla. 14. saatte özellikleri dondur ve son sürenin en az dört saatini hedef cihaz testi ve paketlemeye ayır. Fiziksel başlık erişimi gerektiren adımları ekip üyesine ver. Editör, otomasyon ve gerçek XR sonuçlarını ayrı raporla. Hedef cihazda denenen build’in yolu, kurulum notu ve kalan engeller teslim çıktısı olsun.
```
