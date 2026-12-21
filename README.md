# NebulaSeal

> **Veriniz değişirse, zincir bilir.**

NebulaSeal, kurumsal verinin bütünlüğünü blokzincir ile koruyan, Zero Trust ilkelerine dayalı bir lisans tezi prototipidir.

- Ham veri **SQL Server**'da (zincir dışı) tutulur.
- Her kaydın **HMAC-SHA256** özeti, Ethereum uyumlu bir blokzincirde (yerel **Anvil**) **mühürlenir**.
- Kayıtlar her okunduğunda SQL'deki anlık veriden özet yeniden üretilir ve zincirdeki mühürle karşılaştırılır. Uyuşmazlık varsa veri gösterilmez ve alarm üretilir.
- Çalışan ekleme, çıkarma ve maaş değişikliği gibi **kritik işlemler** tek bir yöneticiye bırakılmaz: 4 yöneticiden **en az 3'ünün** zincir üzerindeki onayı gerekir (3/4 çoklu imza).
- Her istek **kimlik doğrulama** (JWT) ve **rol bazlı yetkilendirmeden** geçer. Her kullanıcı yalnızca kendi verisini görür.

> Bu dosyada hiçbir gizli değer (anahtar, parola) yoktur. Yalnızca gizli ayarların **adları** listelenmiştir.

## İçindekiler

1. [Özellikler](#özellikler)
2. [Roller ve ekranlar](#roller-ve-ekranlar)
3. [Mimari](#mimari)
4. [Teknoloji yığını](#teknoloji-yığını)
5. [Depo yapısı](#depo-yapısı)
6. [Kurulum ve çalıştırma](#kurulum-ve-çalıştırma)
7. [API uç noktaları](#api-uç-noktaları)
8. [Veri modeli](#veri-modeli)
9. [Güvenlik tasarımı](#güvenlik-tasarımı)
10. [Testler](#testler)
11. [Demo akışı](#demo-akışı)
12. [Sınırlılıklar ve gelecek çalışmalar](#sınırlılıklar-ve-gelecek-çalışmalar)
13. [Sorun giderme](#sorun-giderme)

## Özellikler

| Özellik | Açıklama |
|---|---|
| Blokzincir mührü | Kayıt özeti (HMAC-SHA256) `HashRegistry` kontratına yazılır |
| Sürekli doğrulama | Her okumada SQL verisi zincire karşı doğrulanır; arka plan izleyici 30 sn'de bir kontrol eder |
| Manipülasyon alarmı | Bozulan veya SQL'den silinen kayıt için alarm, denetim izi, veri gizleme |
| 3/4 çoklu imza | Kritik talepler `MultiSigAdmin` kontratında 3 onay bekler |
| Çalışan talepleri | Yeni çalışan hesabı, çalışan çıkarma, maaş değişikliği, toplu departman silme |
| Olay dinleyici | 3. onaydan sonra talep otomatik uygulanır (idempotent, kaldığı yerden devam eder) |
| Bildirim kutusu | Talep açılınca diğer yöneticilere, maaş/işten çıkarma olunca çalışana bildirim |
| Kullanıcı bazlı erişim | Çalışan yalnızca kendi kaydını görür, kayıtlarında oynama olursa sade bir güvenlik uyarısı alır |
| Hesap güvenliği | Parola değiştirme, `@nebula` e-posta kuralı, geçici parola uyarısı, hesap kilitleme |
| Çok dilli arayüz | Türkçe / İngilizce (TR | EN düğmesi) |

## Roller ve ekranlar

| | Çalışan (Standart Kullanıcı) | Sistem Yöneticisi (4 kişi) |
|---|---|---|
| Sekmeler | Kayıtlarım, Profilim | Talep, Denetim İzi, Bildirimler, Profilim |
| Kendi kaydı (ad, departman, maaş, bütünlük durumu) | ✅ | n/a |
| Profil: ad, soyad, e-posta, parola değiştirme | ✅ | ✅ (yönetici cüzdanına bağlı e-posta sabit) |
| Çalışan listesi ve maaşlar | ❌ | ✅ |
| Talep açma ve onaylama | ❌ | ✅ |
| Denetim izi | ❌ | ✅ |
| Hesap açma | ❌ | Yalnızca 3 onaylı talep ile |

**Çalışan hesabı akışı:** Yönetici "Yeni Çalışan Talebi" açar (ad, soyad, geçici @nebula e-posta, geçici parola, departman, maaş). Hesap 3 onay tamamlanana kadar **kapalı** kalır. Çalışan geçici bilgilerle girince ana ekranda "e-postanızı ve şifrenizi güncelleyin" uyarısı çıkar (çarpı ile kapatılabilir). Kayıtlarında oynama varsa yalnızca "Güvenlik problemi oluştu. Lütfen yetkili biriyle iletişime geçiniz." görür.

## Mimari

```
Tarayıcı (HTML, CSS, JS; TR/EN)
   │  HTTPS + JWT
   ▼
ASP.NET Core Web API ─────────► SQL Server
   │   (kimlik, yetki,          (hesaplar, çalışan kayıtları, denetim izi,
   │    HMAC-SHA256 özeti)       talepler, bildirimler)
   ▼
Anvil / EVM zinciri
   ├── HashRegistry   (kayıt mühürleri)
   └── MultiSigAdmin  (3/4 onay)
        ▲
        └── RequestExecutedListener + IntegrityMonitor (arka plan servisleri)
```

Kritik talepler zincirde tek bir eylem türünü kullanır; talebin **gerçek türü ve tüm parametreleri** (ad, eski/yeni maaş, hedef çalışan vb.) HMAC özetine katılır. SQL'deki bir alan değiştirilirse özet uyuşmaz ve onay/uygulama engellenir.

## Teknoloji yığını

| Katman | Teknoloji |
|---|---|
| Çalışma zamanı | .NET 10 |
| API | ASP.NET Core Web API (controller tabanlı) |
| Veritabanı | SQL Server Express (Windows kimlik doğrulaması) |
| ORM | Entity Framework Core 10 |
| Kimlik | ASP.NET Core Identity, JWT Bearer |
| Zincir istemcisi | Nethereum.Web3 |
| Akıllı kontrat | Solidity ^0.8.24 |
| Kontrat araçları | Foundry (forge, anvil, cast) |
| Yerel zincir | Anvil (chainId 31337, `--state` ile kalıcı) |
| Testler | forge test, xUnit |
| Arayüz | Düz HTML, CSS, JavaScript (çerçeve yok, API'den sunulur) |

## Depo yapısı

```
blockchain-zerotrust-hybrid/
├── contracts/                      Foundry projesi
│   ├── src/                        HashRegistry.sol, MultiSigAdmin.sol
│   └── test/                       HashRegistry.t.sol (7), MultiSigAdmin.t.sol (11)
├── src/Api/                        .NET 10 Web API
│   ├── Controllers/                Auth, Profil, Kayitlar, Denetim, KritikIslemler, Bildirimler
│   ├── Services/                   TokenService, HashService, ChainService, IntegrityService,
│   │                               IntegrityMonitor, MultiSigService, RequestExecutedListener,
│   │                               EmailPolicy, TalepParametreleri, BildirimExtensions
│   ├── Models/                     Roles, KurumsalKayit, KullaniciProfili, Bildirim, TalepAyrinti,
│   │                               CalisanTalepleri, ProfilDtos, DenetimKaydi, KritikTalep,
│   │                               ZincirIsaretcisi, MesruSilinen, DTO'lar
│   ├── Data/                       AppDbContext
│   ├── Migrations/                 EF Core göçleri
│   ├── wwwroot/                    index.html, app.js, bildirimler.js, talepler.js,
│   │                               i18n.js, i18n/tr.js, i18n/en.js,
│   │                               styles.css, durum.css, sekmeler.css, dil.css, logo.svg
│   ├── Program.cs
│   └── appsettings.json            (gizli değer yok)
├── tests/ZeroTrust.Api.Tests/      xUnit: HashServiceTests, EmailPolicyTests
├── scripts/olcum.ps1               Performans ölçümü
├── docs/                           Rapor, ekran görüntüleri, proje dokümantasyonu
└── .gitignore
```

## Kurulum ve çalıştırma

**Önkoşullar:** .NET SDK 10, Foundry (Git Bash'te `foundryup`), SQL Server Express, Git Bash. Projeyi Türkçe karakter içermeyen bir klasöre koy (örn. `C:\dev\blockchain-zerotrust-hybrid`).

### 1) Gizli ayarlar (bir kez, `src/Api` klasöründen)

Değerleri kendin üret. Parola veya anahtarları dosyaya ya da repoya yazma.

```powershell
cd src\Api
dotnet user-secrets set "Jwt:Key" "<64 bayt base64>"
dotnet user-secrets set "Hash:Key" "<64 bayt base64, JWT anahtarından FARKLI>"
dotnet user-secrets set "Seed:AdminEmail" "<yonetici1@nebula.com>"
dotnet user-secrets set "Seed:AdminPassword" "<güçlü parola>"
dotnet user-secrets set "Chain:WriterPrivateKey" "<Anvil hesap 1 anahtarı>"
dotnet user-secrets set "Chain:Admins:0:Email" "<yonetici1@nebula.com>"
dotnet user-secrets set "Chain:Admins:0:PrivateKey" "<Anvil hesap 2 anahtarı>"
# Chain:Admins:1..3 için aynı şekilde (Anvil hesapları 3, 4, 5)
```

Rastgele 64 bayt üretmek için (PowerShell):

```powershell
$b = New-Object byte[] 64; [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
```

| Anahtar | Açıklama |
|---|---|
| `Jwt:Key`, `Hash:Key` | JWT imza anahtarı ve HMAC anahtarı (**ayrı** olmalı) |
| `Seed:AdminEmail`, `Seed:AdminPassword` | İlk yönetici hesabı |
| `Seed:UserEmail`, `Seed:UserPassword` | İsteğe bağlı demo çalışan (kaydı olmaz; gerçek çalışanlar talep ile eklenir) |
| `Chain:WriterPrivateKey` | Hash mühürleyen cüzdan (Anvil hesap 1) |
| `Chain:Admins:0..3:Email/PrivateKey` | Dört yöneticinin e-postası ve cüzdan anahtarı (Anvil hesapları 2-5) |

`appsettings.json` (gizli değer yok): `ConnectionStrings:Default`, `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpiresMinutes`, `Chain:RpcUrl`, `Chain:HashRegistryAddress`, `Chain:MultiSigAddress`. İsteğe bağlı: `Chain:ChainId` (31337), `Monitor:IntervalSeconds` (30), `Listener:IntervalSeconds` (5), `Auth:AllowedEmailDomain` (`nebula.com`).

> Anvil'in hazır hesap anahtarları herkesçe bilinen **test anahtarlarıdır**; yalnızca yerel zincirde değeri vardır.

### 2) Anvil ve kontratlar (Git Bash)

```bash
mkdir -p /c/dev/anvil-data
anvil --state /c/dev/anvil-data/state.json
```

Başka bir Git Bash penceresinde (ADRES0..5 yerine Anvil'in yazdığı hesap adresleri):

```bash
cd /c/dev/blockchain-zerotrust-hybrid/contracts

forge create src/HashRegistry.sol:HashRegistry --rpc-url http://127.0.0.1:8545 --unlocked --from ADRES0 --broadcast --constructor-args ADRES1

forge create src/MultiSigAdmin.sol:MultiSigAdmin --rpc-url http://127.0.0.1:8545 --unlocked --from ADRES0 --broadcast --constructor-args "[ADRES2,ADRES3,ADRES4,ADRES5]"
```

Çıkan kontrat adreslerini `appsettings.json` içindeki `Chain:HashRegistryAddress` ve `Chain:MultiSigAddress` alanlarına yaz.

### 3) Veritabanı (PowerShell)

```powershell
cd src\Api
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef database update
```

### 4) API'yi çalıştır

```powershell
cd src\Api
dotnet run --launch-profile https
```

Tarayıcıda `https://localhost:<port>` adresine git. İlk yönetici hesabıyla giriş yap. Diğer 3 yönetici hesabı için, yönetici belirteciyle `/api/auth/register` çağrılır (e-posta `@nebula.com` uzantılı olmalı ve `Chain:Admins` e-postalarıyla aynı olmalı, rol `SistemYoneticisi`):

```powershell
$token = "<yönetici 1 belirteci>"
Invoke-RestMethod -Method Post -Uri "https://localhost:<port>/api/auth/register" `
  -Headers @{ Authorization = "Bearer $token" } -ContentType "application/json" `
  -Body '{"email":"<yonetici2@nebula.com>","password":"<parola>","role":"SistemYoneticisi","ad":"<Ad>","soyad":"<Soyad>"}'
```

Çalışan hesapları **bu uçla açılmaz**, yönetici arayüzündeki "Talep" sekmesinden 3 onayla açılır.

### Her açılışta

1. Anvil'i başlat: `anvil --state /c/dev/anvil-data/state.json`
2. Kontratlar yerinde mi: `cast call <HashRegistryAdresi> "writer()(address)" --rpc-url http://127.0.0.1:8545` (çıktı ADRES1 olmalı; yoksa `forge create` komutlarını tekrarla)
3. API'yi başlat (yukarıdaki komut)

Kapatırken API'yi ve Anvil'i `Ctrl+C` ile durdur (Anvil durumunu kapanırken kaydeder).

## API uç noktaları

| Uç nokta | Yöntem | Erişim | Açıklama |
|---|---|---|---|
| `/api/auth/login` | POST | Herkes | Giriş, 15 dk geçerli JWT. Tüm hatalarda aynı mesaj |
| `/api/auth/register` | POST | Yönetici | Yalnızca yönetici hesabı açar |
| `/api/auth/me` | GET | Giriş yapmış | Belirteçteki e-posta ve roller |
| `/api/profil` | GET, PUT | Giriş yapmış | Kendi profili (ad, soyad, e-posta). Başkasının hesabına erişim yok |
| `/api/profil/parola` | POST | Giriş yapmış | Eski parola doğrulanır, yeni parola iki kez girilir |
| `/api/kayitlar` | GET | Her iki rol | Zincire karşı doğrulayarak listeler. Çalışan yalnızca kendi kaydını görür |
| `/api/kayitlar` | POST | Yönetici | Eski tip kurumsal kayıt ekler ve mühürler |
| `/api/kayitlar/{id}` | PUT | Yönetici | Eski tip kaydı günceller. Çalışan kayıtları yalnızca talep ile değişir |
| `/api/denetim` | GET | Yönetici | Son 50 denetim kaydı (salt okunur) |
| `/api/kritik-islemler` | GET | Yönetici | Talepler ve zincirden okunan onaylar |
| `/api/kritik-islemler/calisanlar` | GET | Yönetici | Bütünlüğü doğrulanmış çalışan kayıtları |
| `/api/kritik-islemler/calisan-ekle` | POST | Yönetici | Yeni çalışan talebi (hesap kapalı açılır) |
| `/api/kritik-islemler/calisan-cikar` | POST | Yönetici | Çalışan kaydını silme talebi |
| `/api/kritik-islemler/maas-degistir` | POST | Yönetici | Maaş zammı/düşüşü talebi |
| `/api/kritik-islemler/toplu-silme` | POST | Yönetici | Departman toplu silme talebi |
| `/api/kritik-islemler/{id}/onayla` | POST | Yönetici | Giriş yapan yöneticinin cüzdanıyla onay |
| `/api/bildirimler` | GET | Giriş yapmış | Kendi bildirimleri ve okunmamış sayısı |
| `/api/bildirimler/{id}/okundu`, `/okundu-hepsi` | POST | Giriş yapmış | Okundu işaretleme |

## Veri modeli

| Tablo | Amaç |
|---|---|
| `AspNetUsers`, `AspNetRoles`, ... | Identity tabloları (tuzlu parola özeti, kilitlenme sayacı) |
| `KullaniciProfilleri` | Ad, soyad, hesap durumu (Aktif / Beklemede / Cikarildi), güvenlik uyarısı bayrakları |
| `Kayitlar` | Çalışan ve kurumsal kayıtlar: `UserId` (sahip), `Ad`, `Departman`, `Tutar` (maaş), `Surum`, `MuhurTx` |
| `DenetimKayitlari` | Denetim izi (olay, kullanıcı, ayrıntı, zaman) |
| `KritikTalepler` | Talepler: zincir talep no, tür, `ParametreHash`, açan, uygulandı bilgisi |
| `TalepAyrintilari` | Çalışan taleplerinin ayrıntıları (hedef çalışan, eski/yeni maaş, ad, departman) |
| `Bildirimler` | Kullanıcı bildirimleri (tür + küçük JSON veri, okundu bilgisi) |
| `ZincirIsaretleri` | Olay dinleyicinin son işlediği blok |
| `MesruSilinenler` | Onaylı silmeyle silinen kayıtlar (alarm sayılmaz) |

Maaş ve departman profil tablosunda değil, **zincire mühürlü** `Kayitlar` içinde tutulur; böylece değiştirilirse yakalanır.

## Güvenlik tasarımı

| Konu | Karar |
|---|---|
| Parolalar | Tuzlanmış tek yönlü özet (Identity), en az 12 karakter, büyük/küçük harf, rakam, sembol |
| Hesap kilitleme | 5 başarısız denemede 15 dk kilit (parola doğrulama uçlarında da geçerli) |
| Belirteç | JWT, 15 dk, imza + süre + yayıncı + hedef doğrulanır |
| Bilgi sızdırmama | Giriş başarısızlığında hesap yok / parola yanlış / kilitli için aynı mesaj |
| Kapalı kayıt | Kendi kendine kayıt yok. Çalışan hesabı yalnızca 3 onaylı talep ile açılır |
| Geçici parola | Talep açılırken Identity ile özetlenir, hiçbir yerde düz yazı saklanmaz. Hesap 3 onaya kadar kapalı |
| En az yetki | Profil uçları hesabı URL'den değil belirteçten bulur. Çalışan yalnızca kendi kaydını alır (filtre sunucuda) |
| Mass-assignment | Profil güncelleme isteğinde maaş, departman, rol ve kimlik alanı yoktur |
| E-posta kuralı | `@nebula` alan adı zorunlu, alt alan adı ve benzeri adlar reddedilir. Yönetici cüzdanına bağlı e-posta değiştirilemez |
| Hash | Anahtarlı **HMAC-SHA256**, sabit süreli karşılaştırma. Kayıt sahibi (`UserId`) özete dahil |
| Zero Trust (veri) | Doğrulanamayan veri gösterilmez, zincire ulaşılamazsa da gösterilmez |
| Zero Trust (kritik işlem) | Talep parametreleri zincirdeki mühürle doğrulanmadan onay verilemez ve uygulanmaz |
| Çalışana mesaj | Bütünlük bozulursa teknik ayrıntı yerine sade güvenlik uyarısı gösterilir |
| Tarayıcı güvenliği | CSP `default-src 'self'`, `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`; kullanıcı verisi `textContent` ile yazılır |
| Gizli bilgiler | Kodda/repoda yok, `user-secrets`'te |

## Testler

| Test grubu | Araç | Kapsam |
|---|---|---|
| HashRegistry kontratı | `forge test` | 7 test |
| MultiSigAdmin kontratı | `forge test` | 11 test |
| HashService | xUnit | 8 test |
| EmailPolicy | xUnit | alan adı kuralı (11 durum) |
| Kimlik doğrulama, yetki, zincir entegrasyonu, talepler, bütünlük alarmı | Manuel | 401/403, kilitlenme, 3 onay akışı, manipülasyon |

```powershell
dotnet build
dotnet test
dotnet list src/Api/ZeroTrust.Api.csproj package --vulnerable --include-transitive
```

```bash
cd contracts
forge test -vv
```

## Demo akışı

1. **Çalışan ekleme:** Yönetici 1 yeni çalışan talebi açar (0/3). Diğer yöneticilerin Bildirimler sekmesine "talep onayınız bekleniyor" düşer. Üç yönetici onaylar, hesap açılır.
2. **Çalışan girişi:** Geçici bilgilerle giriş, güvenlik uyarısı (çarpı ile kapanır), yalnızca Kayıtlarım ve Profilim sekmeleri.
3. **Maaş zammı:** Maaş talebi, 3 onay, çalışanın ekranında yeni maaş ve "zam geldi" bildirimi.
4. **Saldırı:** SQL'de çalışanın `Tutar` değerini elle değiştir. Çalışan ekranında yalnızca "Güvenlik problemi oluştu" yazar, yönetici Denetim İzi'nde manipülasyon alarmı görünür.
5. **Parametre manipülasyonu:** SQL'de açık bir talebin parametresini değiştir. "Parametre bütünlüğü bozulmuş" görünür ve onay engellenir.
6. **Zincir kapalıyken:** Anvil'i durdur. Veri gösterilmez (doğrulayamıyorsam güvenmem).
7. **Çalışan çıkarma:** Talep, 3 onay, kayıt silinir, çalışana "işten çıkarıldınız" bildirimi.

## Sınırlılıklar ve gelecek çalışmalar

**Sınırlılıklar:**
- Yönetici onaylarını prototipte **API imzalar** (anahtarlar sunucuda). Gerçek ortamda imza istemci cüzdanında atılmalıdır.
- Tek yazıcı cüzdan; denetim izi SQL'de (zincire özetlenmesi yapılmadı).
- JWT belirteçleri sunucuda iptal edilemez (en fazla 15 dk geçerli kalır).
- Geçici parola sistem dışından çalışana iletilir. Onaylanmayan çalışan talebi iptal edilemez, hesap "Beklemede" kalır.
- HMAC anahtar rotasyonu yok; HMAC anahtarı gizli olduğu için üçüncü taraf bağımsız doğrulama yapamaz.
- Yerel Anvil ağı ile ölçüldü; ham veri şifreli değil; cihaz güveni, mikro-segmentasyon ve sürekli risk puanlaması kapsam dışı.
- API ve zincir servisleri için otomatik entegrasyon testi sınırlı.

**Gelecek çalışmalar:** istemci tarafı çoklu imza (tarayıcı/donanım cüzdanı), denetim izinin ve Merkle kökünün zincire mühürlenmesi, HSM/Key Vault ile anahtar yönetimi, SQL şifreleme (TDE), izinli blokzincir, yönetici kümesi yönetimi ve talep iptali, otomatik entegrasyon ve yük testleri.

## Sorun giderme

| Belirti | Çözüm |
|---|---|
| Giriş düğmesi hiçbir şey yapmıyor, hata yok | Konsolda (F12) 404 veren dosya var mı bak; `wwwroot` dosyaları eksik veya yanlış klasörde olabilir. Sonra **Ctrl+F5** |
| `dotnet ef` "Jwt:Key bulunamadı" / "Chain:Admins altında 4 yönetici" | `$env:ASPNETCORE_ENVIRONMENT = "Development"` ver, `user-secrets` ayarlarını kontrol et |
| `Build failed` ama sebep görünmüyor | `dotnet build src\Api\ZeroTrust.Api.csproj 2>&1 \| Select-String "error"` |
| Anvil kapanınca kayıtlar "Mühürsüz" | Anvil `--state` ile açılmalı; sıfırlandıysa kontratları yeniden yükle |
| Konsolda "Multi-Sig doğrulama sorunu" | Yönetici cüzdan anahtarı yanlış Anvil hesabına ait (yönetici 1-4 için sırasıyla hesap 2-5) |
| Dinleyici zincir sıfırlandıktan sonra çalışmıyor | `DELETE FROM dbo.ZincirIsaretleri;` |
| Eski tasarım görünüyor | Tarayıcıda **Ctrl+F5** |
| `forge`, `cast`, `anvil` bulunamıyor | Bunlar Git Bash'te çalışır, `dotnet` PowerShell'de |

## Lisans ve not

Bu proje bir lisans tezi prototipidir; üretim kullanımı için tasarlanmamıştır.