# LightSouls · Teslim ve kontroller

## Windows PCVR

Build klasörü `RPG_Experience/Builds/Delivery/Windows`. Klasörü bütün hâliyle taşı, PC’de başlığın OpenXR çalışma zamanını aç ve `LightSouls.exe` dosyasını çalıştır. `UnityPlayer.dll`, `LightSouls_Data` ve diğer build dosyaları EXE ile aynı klasörde kalmalı.

## Meta Quest

Build dosyası `RPG_Experience/Builds/Delivery/Android/LightSouls.apk`. Geliştirici modu açık başlığı USB ile bağla ve başlıktaki hata ayıklama isteğini onayla. Android SDK Platform Tools kuruluysa `adb devices` ile cihazı kontrol et, sonra `adb install -r LightSouls.apk` çalıştır. Başlığın uygulama kitaplığından LightSouls uygulamasını aç.

## Oynanış

1. Atölyede ustayı işaret edip kavrama tuşuyla konuş. Aynı tuş diyalogda sonraki satıra geçer.
2. Görevi aldıktan sonra kılıcı veya asayı raftan kavra. Sol çubukla ışınlan, sağ çubukla dön.
3. Eğitim için asayı sağ eline al. Tetiği basılı tutup havaya kapalı bir ters üçgen çiz, asanın ucunu hedefe yönelt ve tetiği bırak.
4. Arena kapısından geçip giriş rafındaki silahını tekrar al. Kılıcı savurarak veya ateş topuyla kurtları yen.
5. Dönüş kapısından atölyeye geç ve görevi tamamlamak için ustayla konuş.

Sol bilekte can ve mana görünür. Kırmızı iksir can, mavi iksir mana verir. İksiri kavra, ağzına yaklaştır, eğ ve kısa süre bekle.

## Üretim

Unity **6000.0.71f1** kullan. Windows için bu dalda Standalone Mono seçili. APK için Unity Hub’da bu sürüme Android Build Support, Android SDK & NDK Tools ve OpenJDK kurulmuş olmalı. [Unity Android bağımlılıkları](https://docs.unity3d.com/6000.0/Documentation/Manual/android-sdksetup.html)

Açık Unity Editörü’nü kapattıktan sonra, aşağıdaki komutları depo kökünde PowerShell’den sırayla çalıştır. `$unityEditor` değerini kendi Unity kurulumuna göre düzenle. Loglar Unity projesindeki `Logs` klasörüne yazılır.

```powershell
$unityEditor = 'C:\Users\USER\Desktop\CS\6000.0.71f1\Editor\Unity.exe'
$unityProject = (Resolve-Path 'RPG_Experience').Path
New-Item -ItemType Directory -Path (Join-Path $unityProject 'Logs') -Force | Out-Null

$windowsArgs = @('-batchmode', '-nographics', '-quit', '-projectPath', ('"' + $unityProject + '"'),
    '-buildTarget', 'StandaloneWindows64', '-executeMethod', 'LightSouls.EditorTools.DeliveryBuild.BuildWindows',
    '-logFile', ('"' + (Join-Path $unityProject 'Logs\Delivery-Windows.log') + '"'))
$windows = Start-Process -FilePath $unityEditor -ArgumentList $windowsArgs -WindowStyle Hidden -Wait -PassThru
if ($windows.ExitCode) { throw "Windows build exit code $($windows.ExitCode)" }

$androidArgs = @('-batchmode', '-nographics', '-quit', '-projectPath', ('"' + $unityProject + '"'),
    '-buildTarget', 'Android', '-executeMethod', 'LightSouls.EditorTools.DeliveryBuild.BuildAndroid',
    '-logFile', ('"' + (Join-Path $unityProject 'Logs\Delivery-Android.log') + '"'))
$android = Start-Process -FilePath $unityEditor -ArgumentList $androidArgs -WindowStyle Hidden -Wait -PassThru
if ($android.ExitCode) { throw "Android build exit code $($android.ExitCode)" }
```

Başlıksız geliştirme testi için Unity’de Hub sahnesini açıp Play’e bas. XR Interaction Simulator Editör’de otomatik başlar.
