# Hızlı Panel – geliştirme kılavuzu

Bu dosya, programı ileride geliştirecek yapay zekâ (veya kişi) içindir. Değişiklikten önce tamamını okuyun.
Kılavuz ve kaynak kod exe'nin içinde de gömülüdür: Ayarlar → "Kılavuz ve kaynak kodu kaydet…".

## Program ne yapar
Oyundayken bir tuşa (varsayılan F8) basınca oyunun üstünde düğmeli bir panel açılır. Düğmeye tıklanınca ona atanan kısayol
(ör. Ctrl+Alt+1) klavyeden basılmış gibi Windows'a gönderilir. Asıl kullanım: klavyede basması zor Ses Merkezi kısayolları.

## Kullanıcı ve beklentileri
- Programcı değil, Türkçe konuşur. Arayüz sade Türkçe olmalı.
- Program **bağımsız** kalmalı: Ses Merkezi'ne ya da başka bir programa bağlanmasını istemedi.
- Bilgisayarı zayıf: zamanlayıcı, tarama, klavye/fare kancası (hook) eklemeyin; boşta işlemci kullanımı 0 kalmalı.
- Windows ile kendiliğinden başlamaz; kullanıcı başlatır.
- Oyunları genelde çerçevesiz pencerede, bazen tam ekranda oynar.
- Biten exe masaüstüne sürüm numarasıyla kopyalanır (`HizliPanel-X.Y.exe`).

## Derleme ve test
- C# **5** / .NET Framework 4.8, Windows'taki hazır `csc.exe`. `?.`, `$""`, `nameof`, `out var` derlenmez; `async/await` derlenir.
- `DERLE.bat [C:\klasor\ekran.png]` derler ve sahte tuşlarla testleri çalıştırır; resim adı verilirse pencereleri de çizer (`.png`, `.2.png`, `.3.png`, `.4.png`).
- `test\Test.exe /canli`: gerçek pencere ve gerçek tuşlarla (Ctrl+Alt+Shift+F22/F23) dener. Birkaç saniye odağı alır; kullanıcı oyundayken çalıştırmayın.
- Kaynak dosyaları UTF-8'dir. Kullanıcının çalışan programını kapatmayın; yeni sürüm yeni dosya adıyla çıkar.
- Yeni sürüm: `DERLE.bat` (3 yer) ve `App.cs` (AssemblyVersion).

## Dosyalar
- `src/Tuslar.cs` – Windows çağrıları, `Combo` (kısayol), tuş listesi, `Sender` (SendInput)
- `src/Ayar.cs` – `Tile` (düğme), `Settings`; veri: `%APPDATA%\HizliPanel\ayarlar.txt`
- `src/Panel.cs` – panel penceresi, açma tuşu, odak yönetimi, kısayolu çalıştırma
- `src/Pencereler.cs` – düğme ve ayar pencereleri
- `src/App.cs` – başlangıç, tek kopya, tepsi simgesi

## Bilinmesi gereken kararlar
- **Kısayol, panel hâlâ öndeyken gönderilir** (varsayılan). Genel kısayolları arka plandaki programlar yine duyar; oyun ise tuşları görmez
  ("1" silah değiştirmez) ve oyunun yönetici olması gönderimi engellemez. `ToFront` düğmelerinde önce oyuna dönülür, sonra gönderilir.
- Gönderim sırasında `busy` açıktır: panel kendi gönderdiği tuşlara (Esc, 1-9, Alt+F4) ve odak kaybına tepki vermez.
- Kapanışta odak yalnızca panel hâlâ öndeyse oyuna verilir; kısayol başka pencere açtıysa (Win+Shift+S gibi) ona dokunulmaz.
- Fare yan tuşuyla açma bilerek yok: kanca gerekir, yüksek hızlı (8000 Hz) farede her harekette çalışır. Yan tuşa fare programından F8 atanmalı.
- Kısayolu "tuşlara basarak seçme" bilerek yok: başka programın kaydettiği kısayol bize ulaşmaz, o programda çalışır.
- Bas-Konuş (basılı tutma) desteklenmez.
