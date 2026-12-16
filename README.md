# NebulaSeal: Proje Dokümantasyonu ve Durum Raporu

> **Slogan:** Veriniz değişirse, zincir bilir.
> **Son güncelleme:** 16 Aralık 2026
> **Durum:** Geliştirme sürüyor. Çekirdek sistem, Multi-Sig, olay dinleyici (UC07) ve silinen kayıt tespiti çalışıyor. Performans ölçümü (NFR03) tamamlandı. Otomatik testlerin genişletilmesi, rapor ve sunum hazırlığı kaldı.
> **Not:** Bu dosyada hiçbir gizli değer (anahtar, parola) yoktur. Yalnızca gizli ayarların **adları** listelenmiştir.

## İçindekiler

1. [Proje özeti](#1-proje-özeti)
2. [Teknoloji yığını](#2-teknoloji-yığını)
3. [Mimari ve veri akışları](#3-mimari-ve-veri-akışları)
4. [Depo yapısı](#4-depo-yapısı)
5. [Akıllı kontratlar](#5-akıllı-kontratlar)
6. [API uç noktaları](#6-api-uç-noktaları)
7. [Veri modeli](#7-veri-modeli)
8. [Güvenlik tasarımı](#8-güvenlik-tasarımı)
9. [Gereksinim izlenebilirliği](#9-gereksinim-izlenebilirliği)
10. [Testler ve doğrulama](#10-testler-ve-doğrulama)
11. [Şimdiye kadar yapılanlar](#11-şimdiye-kadar-yapılanlar)
12. [Kalan işler (kod ve demo)](#12-kalan-işler-kod-ve-demo)
13. [Hocanın geri bildirimleri ve durumları](#13-hocanın-geri-bildirimleri-ve-durumları)
14. [Tez raporu durumu](#14-tez-raporu-durumu)
15. [Sınırlılıklar (Tartışma bölümüne)](#15-sınırlılıklar-tartışma-bölümüne)
16. [Gelecek çalışmalar](#16-gelecek-çalışmalar)
17. [Çalıştırma rehberi](#17-çalıştırma-rehberi)
18. [Demo senaryosu (sunum akışı)](#18-demo-senaryosu-sunum-akışı)
19. [Ekran görüntüsü listesi](#19-ekran-görüntüsü-listesi)
20. [Günlük komut kılavuzu ve güvenlik rutini](#20-günlük-komut-kılavuzu-ve-güvenlik-rutini)
21. [Gizli ayar envanteri (değersiz)](#21-gizli-ayar-envanteri-değersiz)
22. [Sorun giderme: karşılaştığımız hatalar](#22-sorun-giderme-karşılaştığımız-hatalar)

---

## 1. Proje özeti

**NebulaSeal**, kurumsal verinin bütünlüğünü blokzincir ile koruyan, Zero Trust ilkelerine dayalı bir lisans tezi prototipidir.

**Temel fikir:**

- Ham veri **SQL Server**'da (zincir dışı) tutulur.
- Her kaydın **HMAC-SHA256** özeti, bir Ethereum uyumlu blokzincirde (yerel **Anvil**) **mühürlenir**.
- Kayıtlar her okunduğunda SQL'deki **anlık veriden** özet yeniden üretilir ve zincirdeki mühürle karşılaştırılır. Uyuşmazlık varsa veri gösterilmez, alarm üretilir.
- **Kritik işlemler** (toplu silme gibi) tek bir yöneticinin kararına bırakılmaz, 4 yöneticiden **en az 3'ünün** zincir üzerindeki onayını gerektirir (3/4 çoklu imza).
- Her istek **kimlik doğrulama** (JWT) ve **rol bazlı yetkilendirmeden** geçer.

**Savunulan iddia:** "Zero Trust'ın temel ilkelerine dayalı, blokzincir destekli veri bütünlüğü ve çoklu imza tabanlı erişim kontrolü." İlke dört katmanda uygulanır:

1. Her istek kimlik doğrulamasından geçer (kısa ömürlü imzalı belirteç).
2. Yetkilendirme rol bazlı ve en az yetki ilkesiyle yapılır.
3. Veri her sorguda zincirdeki mühürle doğrulanır (veritabanı yöneticisi dahil kimseye koşulsuz güvenilmez).
4. Kritik işlemler tek kişiye bırakılmaz (3/4 onay).

**Kapsam dışı (sınırlılık olarak yazılacak):** cihaz güveni denetimi, ağ mikro-segmentasyonu, sürekli risk puanlaması.

**Literatürdeki konumu:** Mevcut çalışmalar bu özelliklerin birini ya da ikisini ele alır (blokzincirle veri bütünlüğü, blokzincir tabanlı Zero Trust erişim kontrolü, çoklu imza şemaları). NebulaSeal bunları **hibrit (SQL + zincir) tek bir sistemde** birleştirir.

---

## 2. Teknoloji yığını

| Katman | Teknoloji | Sürüm / Not |
|---|---|---|
| Çalışma zamanı | .NET | SDK 10.0.301 (.NET 10) |
| API | ASP.NET Core Web API (controller tabanlı) | net10.0 |
| Veritabanı | SQL Server Express | `.\SQLEXPRESS`, Windows kimlik doğrulaması |
| ORM | Entity Framework Core + SqlServer | 10.0.14 |
| Kimlik | ASP.NET Core Identity (EntityFrameworkCore) | 10.0.16 |
| Belirteç | JWT Bearer | Microsoft.AspNetCore.Authentication.JwtBearer 10.0.11 |
| Zincir istemcisi | Nethereum.Web3 | güncel kararlı sürüm (`.csproj`'a bakınız) |
| Akıllı kontrat | Solidity | `^0.8.24` |
| Kontrat araçları | Foundry (forge, anvil, cast) | 1.9.0 |
| Yerel zincir | Anvil | chainId 31337, `--state` ile kalıcı |
| Birim testleri | forge test, xUnit | 18 + 8 test |
| Arayüz | Düz HTML, CSS, JavaScript | çerçeve yok, API'den sunulur (`wwwroot`) |
| Sürüm kontrol | Git, GitHub | özel (private) depo |

**Sabitlenen güvenlik yamaları (bağımlılık taraması sonucu):** `Microsoft.OpenApi 2.7.5`, `System.Security.Cryptography.Pkcs 10.0.13`, `Microsoft.Bcl.Cryptography 10.0.16`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.16`.

> **Not (rapor kararı):** Bu paketlerden Pkcs ve Identity/Bcl yamalarına ilişkin bulgular **rapora eklenmeyecek**, yalnızca projede düzeltilmiştir. Rapordaki 4.5.2 bölümünde yalnızca `Microsoft.OpenApi` bulgusu anlatılır.

---

## 3. Mimari ve veri akışları

```
 Tarayıcı (NebulaSeal arayüzü: HTML/CSS/JS, JWT, HTTPS)
        │
        ▼
 ┌────────────────────────── .NET 10 Web API ───────────────────────────┐
 │  Kimlik (Identity + JWT)    Kayıt API    Kritik işlem API    Denetim  │
 │  HashService (HMAC-SHA256)  IntegrityService  IntegrityMonitor        │
 │  ChainService (HashRegistry)  MultiSigService (MultiSigAdmin)         │
 └───────────────┬────────────────────────────────┬─────────────────────┘
                 │ EF Core                        │ Nethereum (JSON-RPC)
                 ▼                                ▼
          SQL Server Express               Anvil (yerel blokzincir, 31337)
          - ham kurumsal veri              ├─ HashRegistry  (hash mühürleri)
          - kullanıcılar ve roller         └─ MultiSigAdmin (3/4 onay)
          - denetim izi, kritik talepler
```

### 3.1 Kayıt ekleme (UC01 + UC02)

1. İstemci kaydı gönderir, sunucu girdiyi doğrular (uzunluk, aralık).
2. SQL işlemi (transaction) başlar, kayıt eklenir.
3. `HashService`, kaydın **HMAC-SHA256** özetini üretir.
4. `ChainService`, özeti `HashRegistry.seal` ile zincire mühürler ve **zincirden geri okuyup** doğru yazıldığını teyit eder.
5. `MuhurTx` ve `MuhurZamaniUtc` alanları ve denetim izi kaydı (`MUHURLEME`) yazılır, işlem tamamlanır.
6. **Zincire yazılamazsa** SQL işlemi geri alınır (yarım kayıt kalmaz), istemciye 502 döner.

### 3.2 Kayıt okuma ve doğrulama (UC03 + UC04)

1. SQL'den kayıtlar okunur.
2. Her kayıt için zincirden son mühür okunur ve SQL'deki **anlık veriden** üretilen HMAC ile **sabit süreli** karşılaştırılır.
3. Sonuç: `Dogrulandi`, `Bozulmus` veya `Muhursuz`.
4. `Bozulmus` kayıtta **veri alanları istemciye hiç gönderilmez** (ad, departman, tutar boş), kırmızı alarm gösterilir.
5. Zincire **ulaşılamazsa** doğrulama yapılamadığı için **veri hiç gösterilmez** (503). İlke: doğrulayamıyorsam güvenmem.
6. Yanıt başlığında doğrulama süresi (`X-Dogrulama-Suresi-Ms`) döner (NFR03 ölçümü).

### 3.3 Denetim izi: alarm açılır/kapanır mantığı

- Bir kayıt bozulunca **tek** `MANIPULASYON_ALARMI` satırı yazılır (her turda tekrar yazılmaz).
- Kayıt orijinal haline dönünce **tek** `BUTUNLUK_YENIDEN_SAGLANDI` satırı yazılır.
- Böylece olayın başı ve sonu denetim izinde kalıcı görünür.
- `IntegrityMonitor`, kimse sayfayı açmasa da **her 30 saniyede** (`Monitor:IntervalSeconds`) tüm kayıtları tarar ve olayı "sistem (arka plan)" adıyla yazar.
- Aynı anda iki kaynak (istek ve arka plan) alarm yazmasın diye işlem **sıraya** alınır (semaphore).
- **Silinen kayıt:** İzleyici her turda zincirdeki `HashSealed` günlüğünden mühürlü tüm kimlikleri okur. "Zincirde mühürlü, SQL'de yok ve `MesruSilinenler`'de de yok" olan kayıt için **tek** `KAYIT_SILINMIS` satırı yazılır. Kayıt aynı değerlerle geri yüklenirse doğrulanınca `BUTUNLUK_YENIDEN_SAGLANDI` ile alarm kapanır. Sıra önemli: önce zincirdeki kimlikler, sonra SQL satırları okunur (aradan eklenen yeni kayıt yanlışlıkla silinmiş sayılmaz).

### 3.4 Kayıt güncelleme (UC01)

1. Güncellemeden **önce** mevcut kaydın bütünlüğü doğrulanır. Doğrulanamayan kayıt güncellenemez (409). Bozuk veriye yeni mühür aldırılamaz.
2. **Sürüm çakışması** kontrolü: istemcinin gördüğü sürüm farklıysa 409.
3. Sürüm 1 artar, yeni HMAC hesaplanır, zincire mühürlenir. **Eski mühürler olay günlüğünde silinmeden kalır.**
4. Zincire yazılamazsa SQL değişikliği geri alınır.

### 3.5 Kritik işlem: toplu silme (UC05, UC06, UC07)

1. Yönetici bir **departman** için toplu silme talebi açar. **SQL'de hiçbir şey silinmez** (FR05).
2. Talebin parametresinin (tür + departman) **HMAC özeti** zincire, `MultiSigAdmin.submitRequest` ile mühürlenir.
3. Yöneticiler **kendi cüzdanlarıyla** onay verir. Onay sayısı ve kimin onayladığı **zincirden** okunur. Aynı yönetici iki kez onaylayamaz.
4. Onaydan önce talebin SQL'deki parametresi, zincirdeki mühürle karşılaştırılır. Uyuşmuyorsa "Parametre bütünlüğü bozulmuş" gösterilir ve **onay engellenir**.
5. Üçüncü onayda kontrat talebi "onaylandı" yapar ve `RequestExecuted` olayını yayınlar.
6. `RequestExecutedListener` bu olayı zincirden okur, parametre bütünlüğünü doğrular ve silmeyi SQL'de **tek işlemde** uygular (bkz. 12.1). Parametre bozuksa silme yapılmaz, `KRITIK_PARAMETRE_ALARMI` yazılır.

**Tasarım kararı (imza):** Prototipte yönetici onaylarını **API imzalar** (4 yönetici anahtarı sunucuda `user-secrets`'te durur, yönetici giriş yaptıktan sonra kendi anahtarıyla). Tarayıcı cüzdanıyla (MetaMask) istemci tarafı imzalama, zaman ve çevrimdışı çalışma kısıtı nedeniyle **Gelecek Çalışmalar**'a bırakılmıştır.

---

## 4. Depo yapısı

```
blockchain-zerotrust-hybrid/
├── contracts/                      Foundry projesi
│   ├── src/
│   │   ├── HashRegistry.sol
│   │   └── MultiSigAdmin.sol
│   ├── test/
│   │   ├── HashRegistry.t.sol      7 test
│   │   └── MultiSigAdmin.t.sol     11 test
│   ├── script/                     (boş)
│   └── foundry.toml
├── src/
│   └── Api/                        .NET 10 Web API
│       ├── Controllers/            AuthController, KayitlarController,
│       │                           DenetimController, KritikIslemlerController
│       ├── Services/               TokenService, HashService, ChainService,
│       │                           IntegrityService, IntegrityMonitor, MultiSigService,
│       │                           RequestExecutedListener
│       ├── Models/                 Roles, KurumsalKayit, DenetimKaydi, KritikTalep,
│       │                           ZincirIsaretcisi, MesruSilinen, DTO'lar
│       ├── Data/                   AppDbContext
│       ├── Migrations/             EF Core göçleri
│       ├── wwwroot/                index.html, styles.css, durum.css,
│       │                           app.js, kritik.js, logo.svg
│       ├── Program.cs
│       └── appsettings.json        (gizli değer yok)
├── tests/
│   └── ZeroTrust.Api.Tests/        xUnit, HashServiceTests (8 test)
├── scripts/
│   └── olcum.ps1                   Performans ölçümü (NFR03), parola çalışırken sorulur
├── docs/                           rapor, ekran görüntüleri, bu dosya
├── .gitignore                      gizli dosyalar, bin/obj, out/cache
└── ZeroTrustHybrid.sln(x)
```

Repo **dışında** tutulanlar: `C:\dev\anvil-data\state.json` (Anvil durumu), `C:\dev\ekran-goruntuleri\` (ekran görüntüleri), `user-secrets` (kullanıcı profilinde).

---

## 5. Akıllı kontratlar

### 5.1 HashRegistry

- **Amaç:** Kayıt özetlerini zincire mühürlemek ve doğrulamak.
- **Yapı:** `struct Record { bytes32 dataHash; uint256 sealedAt; }`, `mapping(bytes32 => Record)`, `address immutable writer`.
- **Fonksiyonlar:** `seal(recordId, dataHash)` (yalnızca yazıcı cüzdan), `verify(recordId, dataHash)` (okuma), `getRecord(recordId)` (okuma).
- **Olay:** `HashSealed(recordId indexed, dataHash, sealedAt, sealedBy indexed)`.
- **Hatalar:** `NotWriter`, `EmptyHash`, `ZeroAddress`.
- **Kararlar:** Yazıcı adresi değiştirilemez (`immutable`). Boş hash reddedilir. Zaman damgası çağıranın beyanından değil `block.timestamp`'tan gelir. Güncellemede son değer değişir, geçmiş olay günlüğünde kalır.
- **Kayıt kimliği:** .NET'teki `Guid`, 32 bayta sıfır doldurularak `bytes32`'ye çevrilir.

### 5.2 MultiSigAdmin

- **Amaç:** Kritik işlemler için 3/4 onay.
- **Yapı:** `struct Transaction { actionType, actionHash, proposer, approvalCount, executed }`, `mapping(address => bool) isAdmin`, `mapping(uint256 => mapping(address => bool)) hasApproved`.
- **Sabitler:** `ADMIN_COUNT = 4`, `REQUIRED_APPROVALS = 3`.
- **Eylem türleri:** `BulkDelete` (0), `PermissionChange` (1), `SchemaChange` (2).
- **Fonksiyonlar:** `submitRequest`, `approve`, `getTransaction`, `transactionCount`.
- **Olaylar:** `RequestSubmitted`, `RequestApproved`, `RequestExecuted`.
- **Hatalar:** `NotAdmin`, `ZeroAddress`, `DuplicateAdmin`, `EmptyActionHash`, `UnknownRequest`, `AlreadyApproved`, `AlreadyExecuted`.
- **Kararlar:** Talepte ham veri değil işlem **özeti** saklanır. Üçüncü onayda talep `executed` olur. Kontrat dışa çağrı yapmaz (reentrancy yüzeyi yok), durum değişikliği olaydan önce yapılır (Check-Effects-Interactions). Üç onay yeterli olduğundan bir yönetici anahtarını kaybetse de sistem kilitlenmez (NFR04).

### 5.3 Anvil hesap rolleri

| Anvil hesabı | Rol |
|---|---|
| (0) | Kontratları yükleyen (deployer) |
| (1) | Yazıcı cüzdan (`HashRegistry.writer`), API'nin hash mühürleyen hesabı |
| (2), (3), (4), (5) | Dört yönetici cüzdanı (`MultiSigAdmin`) |

Adresler `appsettings.json` içinde (`Chain:HashRegistryAddress`, `Chain:MultiSigAddress`), özel anahtarlar `user-secrets`'te. Anvil sıfırlanırsa kontratlar **aynı sırayla** (önce HashRegistry, sonra MultiSigAdmin, aynı deployer hesabıyla) yüklenirse adresler aynı çıkar.

---

## 6. API uç noktaları

| Uç nokta | Yöntem | Erişim | Açıklama |
|---|---|---|---|
| `/api/auth/login` | POST | Herkes | Giriş, 15 dk geçerli JWT üretir. Tüm hata durumlarında aynı mesaj |
| `/api/auth/register` | POST | SistemYoneticisi | Yeni kullanıcı ve rol ataması (açık kayıt yok) |
| `/api/auth/me` | GET | Giriş yapmış | Belirteçteki e-posta ve rolleri döndürür |
| `/api/kayitlar` | GET | Her iki rol | Kayıtları zincire karşı doğrulayarak listeler |
| `/api/kayitlar` | POST | Her iki rol | Kayıt ekler, hash'i zincire mühürler |
| `/api/kayitlar/{id}` | PUT | Her iki rol | Kaydı günceller (sürüm kontrolü, yeniden mühür) |
| `/api/denetim` | GET | SistemYoneticisi | Son 50 denetim kaydı (yalnızca okunur) |
| `/api/kritik-islemler` | GET | SistemYoneticisi | Kritik talepler ve zincirden okunan onay durumları |
| `/api/kritik-islemler/toplu-silme` | POST | SistemYoneticisi | Departman için toplu silme talebi açar (silmez) |
| `/api/kritik-islemler/{id}/onayla` | POST | SistemYoneticisi | Giriş yapan yöneticinin cüzdanıyla onay verir |

**Roller:** `StandartKullanici`, `SistemYoneticisi`. Kritik işlem ve denetim uçları ayrıca, kullanıcının e-postasının zincirdeki bir yönetici cüzdanıyla eşleşmesini ister.

**Hata kodları:** 401 kimlik doğrulanmadı, 403 yetkisiz, 409 çakışma/bütünlük, 502 zincire yazılamadı, 503 zincire ulaşılamadı (doğrulama yapılamadı).

---

## 7. Veri modeli

**SQL Server veritabanı:** `ZeroTrustDb`

| Tablo | Amaç | Önemli alanlar |
|---|---|---|
| `AspNetUsers`, `AspNetRoles`, ... | Identity tabloları | parola özeti (tuzlu), kilitlenme sayacı |
| `Kayitlar` | Ham kurumsal veri | `Id`, `Ad`, `Departman`, `Tutar (18,4)`, `Surum`, `GuncellemeTarihiUtc`, `MuhurTx`, `MuhurZamaniUtc` |
| `DenetimKayitlari` | Denetim izi | `Olay`, `KayitId`, `Kullanici`, `Detay`, `ZamanUtc` |
| `KritikTalepler` | Kritik işlem talepleri | `ZincirTalepNo` (benzersiz), `Tur`, `Departman`, `ParametreHash`, `EtkilenenKayit`, `Olusturan`, `TalepTx`, `Uygulandi`, `UygulamaUtc`, `SilinenKayit` |
| `ZincirIsaretleri` | Olay dinleyicinin zincirde son işlediği blok | `Ad` (anahtar), `SonIslenenBlok`, `GuncellemeUtc` |
| `MesruSilinenler` | Onaylı toplu silmeyle silinen kayıtlar | `KayitId`, `ZincirTalepNo`, `SilinmeUtc` |

**Göçler (migrations):** `IlkKimlikSemasi`, `KurumsalKayitTablosu`, `MuhurAlanlari`, `DenetimIzi`, `KritikTalepler`, `OlayDinleyici`.

**Denetim olayları:** `MUHURLEME`, `KAYIT_GUNCELLENDI`, `MANIPULASYON_ALARMI`, `BUTUNLUK_YENIDEN_SAGLANDI`, `KRITIK_TALEP_ACILDI`, `KRITIK_ONAY_VERILDI`, `KRITIK_TALEP_ONAYLANDI`, `KRITIK_TALEP_UYGULANDI`, `KRITIK_PARAMETRE_ALARMI`, `KAYIT_SILINMIS`.

**Hash kanonik biçimleri (HMAC-SHA256, anahtar `Hash:Key`):**

- Kayıt: `v1|<Id>|<Surum>|<len>:<Ad>|<len>:<Departman>|<Tutar 4 ondalık>`
- Kritik talep: `v1-action|<len>:<tur>|<len>:<parametre>`
- Metin alanları Unicode **NFC** normalize edilir ve **uzunluk önekli** yazılır (alan sınırı kaydırma saldırısını engeller). Tutar 4 ondalıkla yazıldığı için veritabanı da `decimal(18,4)` tutar (yuvarlama farkı hash'i bozmasın).

---

## 8. Güvenlik tasarımı

| Konu | Karar |
|---|---|
| Parolalar | Tuzlanmış tek yönlü özet (ASP.NET Core Identity), en az 12 karakter, büyük/küçük harf, rakam, sembol |
| Hesap kilitleme | 5 başarısız denemede 15 dk kilit (doğru parola da reddedilir) |
| Belirteç | JWT, 15 dk, imza + süre + yayıncı + hedef doğrulanır, saat sapması 30 sn |
| Bilgi sızdırmama | Giriş başarısızlığında (hesap yok, parola yanlış, kilitli) aynı mesaj |
| Kapalı kayıt | Kendi kendine kayıt yok, kullanıcıyı yalnızca sistem yöneticisi oluşturur |
| Gizli bilgiler | Kodda/repoda yok, `user-secrets`'te. Veritabanı bağlantısı parola içermez (Windows kimliği) |
| Anahtar ayrımı | JWT anahtarı ve HMAC anahtarı **ayrı** (biri sızarsa diğeri etkilenmez) |
| İletişim | HTTPS, geliştirme sertifikası (`dotnet dev-certs https --trust`) |
| Tarayıcı güvenliği | CSP `default-src 'self'; frame-ancestors 'none'`, `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`. Kullanıcı verisi `textContent` ile yazılır (XSS'e karşı) |
| Hash tahmin direnci | Düz SHA-256 yerine **anahtarlı HMAC-SHA256**: anahtarsız saldırgan sözlük/kaba kuvvet ile tahmin yapamaz |
| Zamanlama saldırısı | Hash karşılaştırması `FixedTimeEquals` ile sabit sürede |
| Zero Trust (veri) | Doğrulanamayan veri gösterilmez, zincire ulaşılamazsa da gösterilmez |
| Zero Trust (kritik işlem) | Talep parametresi zincirdeki mühürle doğrulanmadan onay verilemez |
| Girdi doğrulama | Sunucu tarafında (uzunluk, aralık), istemciye güvenilmez |
| Bağımlılık taraması | `dotnet list package --vulnerable --include-transitive` düzenli çalıştırılır (açık çıkınca sürüm sabitlenir) |
| Git güvenliği | `.gitignore` gizli dosyaları engeller, her commit öncesi 60+ karakterlik rastgele metin taraması |

---

## 9. Gereksinim izlenebilirliği

| Kod | Gereksinim (özet) | Durum | Nerede / Nasıl |
|---|---|---|---|
| FR01 | Veri girişi/güncelleme + hash üretimi | ✅ | `KayitlarController` POST/PUT, `HashService` |
| FR02 | Hash'in zincire mühürlenmesi | ✅ | `ChainService.SealAsync`, `HashRegistry.seal` |
| FR03 | Veri doğrulama | ✅ | `IntegrityService.VerifyAsync`, `GET /api/kayitlar` |
| FR04 | Manipülasyon alarmı ve veri akışını kesme | ✅ | Bozuk kayıtta veri gizlenir, alarm + denetim izi, arka plan izleyici. SQL'den silinen kayıt için `KAYIT_SILINMIS` alarmı |
| FR05 | Kritik işlem talebi (hemen uygulanmaz) | ✅ | `POST /api/kritik-islemler/toplu-silme` |
| FR06 | 3/4 yönetici onayı | ✅ | Kontrat + API + arayüz, 4 yönetici cüzdanıyla uçtan uca doğrulandı |
| FR07 | Denetim izi | ✅ | `DenetimKayitlari`, `GET /api/denetim`, arayüz kartı. (Zincire özetlenmesi gelecek çalışma) |
| FR08 | Kimlik doğrulama | ✅ | Identity + JWT, kilitleme, giriş ekranı |
| FR09 | Rol bazlı yetkilendirme | ✅ | `[Authorize(Roles=...)]`, 401/403 testleri |
| UC07 | Onaylanan işlemin yürütülmesi | ✅ | `RequestExecutedListener`: işaretçi, idempotent uygulama, parametre kontrolü |
| NFR01 | Veri bütünlüğü | ✅ | HMAC mühür + sürekli doğrulama |
| NFR02 | Hiçbir aktöre koşulsuz güvenmeme | ✅ | Her istekte kimlik/yetki, her okumada zincir doğrulaması |
| NFR03 | Düşük maliyet / performans | ✅ | Gas raporu (`forge test --gas-report`) ve süre ölçümü (`scripts/olcum.ps1`), sonuçlar bölüm 10'da |
| NFR04 | Hata toleransı | ✅ | 3/4 senaryosu kontratta test edildi. Dinleyici yeniden başlatma ve işaretçi sıfırlama testi geçti (çift uygulama yok) |
| NFR05 | Modülerlik / katmanlı mimari | ✅ | Ağ adresleri ayarda, zincir erişimi tek serviste |

(⬜ yapılmadı, ⏳ kısmen / doğrulanıyor, ✅ tamam)

---

## 10. Testler ve doğrulama

| Test grubu | Araç | Sayı | Sonuç |
|---|---|---|---|
| HashRegistry kontrat testleri | `forge test` | 7 | ✅ geçti |
| MultiSigAdmin kontrat testleri | `forge test` | 11 | ✅ geçti |
| HashService birim testleri | xUnit (`dotnet test`) | 8 | ✅ geçti |
| API kimlik doğrulama / yetki | Manuel (PowerShell) | 5 senaryo | ✅ (401, 403, kilitlenme dahil) |
| Zincir entegrasyonu | Manuel (arayüz) | kayıt, doğrulama, manipülasyon, güncelleme, zincir kapalı | ✅ |
| Bağımlılık güvenlik taraması | `dotnet list package --vulnerable` | proje + test projesi | ✅ zafiyetli paket yok |

**HashServiceTests kapsamı:** aynı veri aynı hash, tutar/sürüm değişince hash değişir, farklı anahtar farklı hash (tahmin direnci), alan sınırı kaydırma, Unicode farklı gösterimi aynı hash, `Verify` değiştirilmiş veriyi yakalar, kısa anahtar reddedilir.

### Performans ölçümü (NFR03)

**Ortam:** Yerel makine, SQL Server Express, Anvil (blok anında üretilir), .NET API. Her seviyede 1 ısınma isteği atılıp 5 tekrar ölçüldü. Sunucu tarafı süre, `X-Dogrulama-Suresi-Ms` başlığından okundu (yalnızca zincir doğrulaması). Ölçüm betiği: `scripts/olcum.ps1`.

**Doğrulama süresi (`GET /api/kayitlar`, tüm kayıtlar zincire karşı doğrulanır):**

| Toplam kayıt | Doğrulama ort. (ms) | Min - Maks (ms) | Kayıt başına (ms) | Toplam istek ort. (ms) |
|---|---|---|---|---|
| 15 | 4,2 | 2 - 10 | 0,28 | 20,7 |
| 64 | 10,0 | 9 - 11 | 0,16 | 42,8 |
| 163 | 27,2 | 23 - 32 | 0,17 | 82,9 |

Doğrulama süresi kayıt sayısıyla yaklaşık **doğrusal** artar (kayıt başına yaklaşık 0,17 ms, kayıtlar zincire paralel sorulur). 163 kayıtta bile tam doğrulama 30 ms'nin altında kalır.

**Kayıt ekleme (SQL + zincire mühürleme + zincirden geri okuma), 157 istek:**

| Ort. (ms) | Medyan (ms) | Min (ms) | Maks (ms) |
|---|---|---|---|
| 28,8 | 19,1 | 16,1 | 146,1 |

**Gas (`forge test --gas-report`):**

| Kontrat | Yükleme maliyeti (gas) | Boyut (bayt) |
|---|---|---|
| HashRegistry | 301.299 | 1.534 |
| MultiSigAdmin | 886.069 | 4.446 |

| Fonksiyon | Min | Ort | Medyan | Maks | Çağrı |
|---|---|---|---|---|---|
| `HashRegistry.seal` | 22.760 | 47.880 | 50.950 | 69.450 | 6 |
| `HashRegistry.verify` | 3.012 | 4.704 | 5.128 | 5.128 | 5 |
| `MultiSigAdmin.submitRequest` | 24.181 | 81.609 | 100.695 | 100.695 | 8 |
| `MultiSigAdmin.approve` | 23.908 | 60.928 | 66.966 | 84.846 | 16 |

**Yorum:** Min değerler reddedilen (revert) test çağrılarından gelir, gerçek işlem maliyeti için Maks ve Medyan değerlerine bakılmalıdır. Raporlanan değerler kontrat içi yürütme maliyetidir, gerçek işlemde sabit taban maliyet ve calldata eklenir. **Doğrulama zincirde işlem değil okuma çağrısıdır (`eth_call`), bu yüzden gas ödenmez.** Gas yalnızca mühürleme ve Multi-Sig işlemlerinde harcanır. Kayıt ekleme ortalaması 28,8 ms, medyan 19,1 ms'dir. Anvil bloğu anında ürettiği için bu süre gerçek bir ağın blok süresini içermez (bkz. bölüm 15).

**Silinen kayıt tespiti (manuel doğrulandı):** SQL'den doğrudan silinen kayıt için en geç bir izleme turunda tek `KAYIT_SILINMIS` satırı yazılır (tekrar yazılmaz). Onaylı toplu silmeyle giden kayıtlar alarm üretmez. Silinen satır aynı değerlerle geri yüklenince `BUTUNLUK_YENIDEN_SAGLANDI` yazılır. ✅

**Olay dinleyici (manuel doğrulandı):** üçüncü onayda otomatik silme, API yeniden başlatınca çift uygulama olmaması, işaretçi sıfırlanınca çift uygulama olmaması, SQL'de talebin departmanı değiştirilince silmenin engellenmesi ve `KRITIK_PARAMETRE_ALARMI`. ✅

**Henüz yok:** `IntegrityService`/denetleyici/dinleyici için otomatik testler (zincir servisi somut sınıf, soyutlama gerekir), performans ölçüm tablosu.

---

## 11. Şimdiye kadar yapılanlar

| # | Aşama | Durum |
|---|---|---|
| 1 | Depo, klasör yapısı, `.gitignore`, ortam kurulumu (.NET 10, Foundry) | ✅ |
| 2 | `HashRegistry` ve `MultiSigAdmin` kontratları, 18 test | ✅ |
| 3 | `HashService` (HMAC-SHA256), `KurumsalKayit` modeli, 8 test | ✅ |
| 4 | Kimlik doğrulama: Identity, JWT, roller, kilitleme, giriş uçları | ✅ |
| 5 | Arayüz: NebulaSeal teması (nebula renkleri, cam kartlar, logo) | ✅ |
| 6 | Kayıt ekleme, SQL'e yazma, zincire mühürleme (rollback'li) | ✅ |
| 7 | Doğrulama, manipülasyon alarmı, veri gizleme, denetim izi | ✅ |
| 8 | Arka plan bütünlük izleyici (30 sn), alarm açılır/kapanır mantığı, 15 sn otomatik yenileme | ✅ |
| 9 | Kayıt güncelleme (bütünlük ön kontrolü, sürüm çakışması, yeniden mühür) | ✅ |
| 10 | Multi-Sig: yönetici cüzdan eşleştirmesi, talep/onay API'si, parametre bütünlüğü, "Kritik İşlemler" kartı, migration | ✅ 4 yönetici ile uçtan uca doğrulandı |
| 11 | Bağımlılık güvenlik yamaları (OpenApi, Pkcs, Bcl.Cryptography, Identity) | ✅ |
| 12 | Olay dinleyici (UC07): `RequestExecutedListener`, `ZincirIsaretleri` ve `MesruSilinenler` tabloları, `OlayDinleyici` göçü, parametre manipülasyonu testi | ✅ |
| 13 | Silinen kayıt tespiti (12.2): `HashSealed` günlüğü ile SQL karşılaştırması, `KAYIT_SILINMIS` alarmı, meşru silme istisnası, geri yüklemede alarmın kapanması | ✅ |
| 14 | Performans ölçümü (NFR03): `forge test --gas-report`, `scripts/olcum.ps1` (10/50/100 kayıt seviyeleri), sonuç tabloları | ✅ |

---

## 12. Kalan işler (kod ve demo)

Sunuma yaklaşık 10 gün kala önerilen sıra. Süreler tahmindir.

| Öncelik | İş | Kapsam | Süre |
|---|---|---|---|
| 1 | ~~Olay dinleyici (UC07)~~ | Tamamlandı (bölüm 11, aşama 12) | ✅ |
| 2 | ~~Silinen kayıt tespiti~~ | Tamamlandı (bölüm 11, aşama 13) | ✅ |
| 3 | ~~Multi-Sig uçtan uca doğrulama~~ | Tamamlandı | ✅ |
| 4 | ~~Performans ölçümü (NFR03)~~ | Tamamlandı (bölüm 10, bölüm 11 aşama 14) | ✅ |
| 5 | README ve çalıştırma betiği | Başkası projeyi çalıştırabilsin (bölüm 17'den türetilir) | 0,5 oturum |
| 6 | Arayüz cilası | Boş durumlar, mobil görünüm, erişilebilirlik gözden geçirme | 0,5-1 oturum |
| 7 | Ekran görüntüleri | Bölüm 19'daki liste, tek oturumda | 0,5 oturum |
| 8 | Demo provası ve **yedek ekran kaydı** | Canlı demo bozulursa kurtarır | 0,5 oturum |
| 9 | Rapor güncellemeleri | Bölüm 14 | 3-4 oturum |
| 10 | Sunum slaytları | Demo senaryosu + mimari + bulgular | 1-2 oturum |

### 12.1 Olay dinleyici tasarımı (uygulandı)

- `BackgroundService`, zincirdeki `RequestExecuted` olaylarını belirli aralıklarla okur (eth_getLogs).
- **Son işlenen blok numarası SQL'de saklanır** (yeni bir tablo, örn. `ZincirIsaretcisi`). API kapanırsa, açıldığında kaldığı bloktan devam eder. Olaylar zincirde kalıcı olduğu için **hiçbiri kaçmaz**.
- Her olay için ilgili `KritikTalep` bulunur ve silmeden önce **parametre bütünlüğü** doğrulanır (SQL'deki departmandan üretilen HMAC, olaydaki `actionHash` ile eşleşmeli). Eşleşmiyorsa silme **yapılmaz**, alarm yazılır.
- **Idempotent çalışma:** `Uygulandi` bayrağı ve benzersiz `ZincirTalepNo` sayesinde aynı talep iki kez uygulanmaz.
- Silme, `Uygulandi = true`, `SilinenKayit`, işaretçi güncellemesi ve denetim kaydı **tek SQL işleminde** yapılır (yarım uygulama kalmaz).
- Ek: silinen kayıtların kimlikleri "meşru silinenler" olarak kaydedilir (bkz. 12.2).

**Test sonucu:** İşaretçi sıfırlanıp API yeniden başlatıldığında olay yeniden okunur ama ikinci silme yapılmaz. SQL'de talebin departmanı değiştirilip üçüncü onay doğrudan zincire gönderildiğinde (`cast send`) silme yapılmaz ve `KRITIK_PARAMETRE_ALARMI` yazılır. Not: bu durumda talep zincirde "uygulandı", SQL'de `Uygulandi = 0` kalır (işaretçi ilerlediği için olay yeniden işlenmez). Bu, Tartışma bölümüne yazılabilecek bir sınırlılıktır.

### 12.2 Silinen kayıt tespiti (uygulandı)

- **Mevcut açık:** `IntegrityMonitor` yalnızca SQL'de var olan satırlara bakar. Biri bir satırı tamamen silerse alarm üretilmez.
- **Çözüm:** `HashRegistry`'deki `HashSealed` olay günlüğünden mühürlenmiş tüm kayıt kimlikleri okunur. "Zincirde mühürlü ama SQL'de yok" olanlar için `KAYIT_SILINMIS` alarmı yazılır.
- Dinleyicinin kendi uyguladığı meşru toplu silmeler alarm sayılmasın diye, silinen kimlikler ayrı bir tabloda (`MesruSilinenler`) tutulur.
- **Uygulama:** `ChainService.GetSealedRecordIdsAsync` (olay günlüğü), `IntegrityService.RecordDeletionsAsync` (karşılaştırma ve tek alarm), `IntegrityMonitor` (her turda önce zincir, sonra SQL). Yeni tablo gerekmedi.
- **Test sonucu:** SQL'den silinen kayıt için tek `KAYIT_SILINMIS` satırı, meşru toplu silmede alarm yok, geri yüklemede alarm kapanır.

---

## 13. Hocanın geri bildirimleri ve durumları

| Geri bildirim | Durum | Yapılan / yapılacak |
|---|---|---|
| Metin iki yana yaslı değil | ⬜ kontrol | "Normal" stilini iki yana yaslı yap, belgeyi gez |
| İngilizce kapakta undergraduate | ⬜ kontrol | "M.Sc. / PhD Thesis" yerine "B.Sc. / Undergraduate Thesis" |
| Zero Trust yalnızca hash karşılaştırması | ✅ | Kimlik doğrulama ve rol bazlı yetkilendirme eklendi (FR08, FR09, UC09, NFR02), 3.3'e Sıfır Güven paragrafı eklendi, kapsam dışı bileşenler sınırlılık olarak yazılacak |
| API 3. onayı nasıl algılar, kapanırsa ne olur | ✅ kod, ⬜ rapor | Olay dinleyici uygulandı ve test edildi (12.1: işaretçi + idempotent işleme). **Raporda risk tablosuna madde eklenecek** |
| Basit verilerin hash'i tahmin edilebilir mi | ✅ kod, ⬜ rapor | HMAC-SHA256 uygulandı. Raporda "SHA-256" ifadeleri tutarlılık için gözden geçirilecek, açıklayıcı paragraf eklenecek |
| Literatür zayıf (tek akademik kaynak) | ✅ | Kaynaklar doğrulanıp genişletildi, [3] künyesi düzeltildi, [13]-[16] doğrulanmış kaynaklarla değiştirildi, [17] JWT eklendi. Literatür paragrafları yeniden yazıldı |
| Karşılaştırma tablosu | ✖ | İstenmedi, yapılmayacak |
| Sonuç bölümü en sona | ⬜ | Proje bitince yazılacak |

---

## 14. Tez raporu durumu

### Tamamlanan / eklenen bölümler

- 3. bölüm: FR08, FR09, UC09, güncellenmiş NFR02, 3.3'e "Sıfır Güven İlkelerinin Uygulanması" paragrafı, risk matrisine "Üçüncü Taraf Bağımlılık Açığı" satırı
- 4.2 Mimari Detaylar (Tablo 4.1, 4.2, güvenlik kararları listesi)
- 4.3 Modül Gerçekleştirimleri (HashRegistry, MultiSigAdmin, 4.3.3 Kimlik Doğrulama; Tablo 4.3, 4.4, 4.5)
- 4.4 Kritik Kod Gerçekleştirmeleri (pseudo kod, Algoritma 4.1-4.4)
- 4.5 Yazılım Testleri (4.5.1 kontrat testleri Tablo 4.6 / Şekil 4.1, 4.5.2 bağımlılık taraması, 4.5.3 API testleri Tablo 4.7)
- Literatür bölümünün yeniden yazılması, kaynakça güncellemeleri

### Yapılacaklar

- [ ] **Giriş/Özet/Abstract/Anahtar kelimeler:** HMAC-SHA256, kimlik doğrulama, rol bazlı yetkilendirme, arka plan izleme eklenmeli
- [ ] **Tutarlılık:** "SHA-256" geçen yerler (FR01, NFR01, Tablo 3.6, Özet) **HMAC-SHA256** ile uyumlu hale getirilmeli
- [ ] **4.1'in başına:** "Geliştirilen sistem, NebulaSeal olarak adlandırılmıştır." cümlesi
- [ ] **4.2 / 4.3 güncellemeleri:** API katmanı, SQL, `IntegrityService`/`IntegrityMonitor`, kayıt güncelleme, Multi-Sig API ve olay dinleyici
- [ ] **4.4:** Doğrulama ve olay dinleyici algoritmaları (pseudo kod)
- [ ] **4.5:** Yeni testler (hash servisi 8 test, zincir entegrasyonu, manipülasyon, Multi-Sig, dinleyici, performans ölçümleri)
- [ ] **4.6 Kullanıcı Arayüzü Ekranları:** ekran görüntüleriyle (bölüm 19)
- [ ] **Risk tablosu:** "API'nin kapanması / olayın kaçırılması" satırı (önlem: işaretçi + idempotent işleme)
- [ ] **5. BÖLÜM Tartışma:** sınırlılıklar (bölüm 15)
- [ ] **6. BÖLÜM Sonuç ve Öneriler:** gelecek çalışmalar (bölüm 16)
- [ ] Hash tahmin edilebilirliği paragrafı (HMAC kararının gerekçesi)
- [ ] Biçim: iki yana yaslama, İngilizce kapakta undergraduate
- [ ] İçindekiler, Tablo/Şekil/Algoritma dizinleri, kaynakça numaralarının son kontrolü
- [ ] Numaralandırma: Tablo 4.5 (uç noktalar), 4.6 (kontrat testleri), 4.7 (API testleri), Şekil 4.1 (kontrat testi), 4.2-4.4 (API testleri). Yeni tablolar eklenince kaydır

---

## 15. Sınırlılıklar (Tartışma bölümüne)

1. **Yönetici anahtarları sunucuda:** Prototipte onayları API imzalar. Sunucuyu ele geçiren biri tek başına üç onay üretebilir. Zincirdeki 3/4 kuralı korunur ama anahtar saklama zayıflar. Gerçek ortamda donanım cüzdanı veya tarayıcı cüzdanı (MetaMask) ile istemci tarafı imzalama gerekir.
2. **Tek yazıcı cüzdan:** Hash mühürleme yetkisi tek bir hesapta. Bu anahtarı ele geçiren sahte mühür üretebilir.
3. **Denetim izi SQL'de:** Veritabanına erişimi olan biri denetim satırını değiştirebilir veya silebilir. Çözüm: denetim izinin özetini de zincire yazmak.
4. **Ölçüm ortamı:** Performans ölçümü tek makinede, anında blok üreten Anvil ile yapıldı. Gerçek bir ağda blok süresi (saniyeler) mühürleme süresine, ağ gecikmesi doğrulama süresine eklenir. Doğrulama okuma çağrısı olduğu için blok beklemez. Ölçek yalnızca 163 kayıta kadar denendi.
5. **Silinen kayıt tespiti ölçeklenmesi:** Tespit her turda zincirin tüm `HashSealed` günlüğünü okur. Prototip için yeterli, çok büyük kayıt sayısında artımlı okuma (son işlenen blok) gerekir. Tespit gecikmesi izleme aralığı kadardır (varsayılan 30 sn).
5. **HMAC anahtarı:** Kaybedilirse doğrulama yapılamaz, sızarsa tahmin saldırısı mümkün olur. Anahtar rotasyonu yok. Üretimde HSM veya Key Vault önerilir.
6. **Doğrulama yalnızca API'de:** HMAC anahtarı gizli olduğu için üçüncü taraflar bağımsız doğrulama yapamaz (kamu doğrulanabilirliği yok).
7. **Gizlilik:** Hash bütünlük sağlar, gizlilik sağlamaz. SQL'deki ham veri şifreli değil (TDE / Always Encrypted önerilir).
8. **Test ağı ve sertifika:** Yerel Anvil ağı kullanıldı, ana ağ maliyetleri ve gecikmeleri ölçülmedi. `TrustServerCertificate=True` ve geliştirme sertifikası yalnızca yerel geliştirme içindir.
9. **Zero Trust kapsamı:** Cihaz durumu denetimi, mikro-segmentasyon, sürekli risk puanlaması yok.
10. **Sabit yönetici kümesi:** Kontratta yönetici ekleme/çıkarma yok (4 sabit yönetici). Kritik talep iptali ve belirteç iptali (revoke) yok.
11. **Test kapsamı:** Kimlik doğrulama/yetki testleri manuel, API ve zincir servisleri için otomatik test yok.
12. **Ölçeklenebilirlik:** Doğrulama her kayıt için zincir sorgusu yapar (demo ölçeğinde yeterli), büyük veri için toplu doğrulama (Merkle ağacı vb.) gerekir.
13. **İzinli olmayan ağ:** Herkese açık zincirde hash'ler görünür. Gerçek kurulum için izinli (permissioned) ağ önerilir.

---

## 16. Gelecek çalışmalar

- Tarayıcı veya donanım cüzdanıyla **istemci tarafı çoklu imza** (anahtarlar sunucuya hiç girmez)
- Denetim izinin ve **Merkle kökünün** düzenli olarak zincire mühürlenmesi
- Anahtar yönetimi: HSM / Key Vault, HMAC anahtarı rotasyonu
- SQL tarafında şifreleme (TDE, Always Encrypted)
- İzinli blokzincir (Hyperledger Besu, Fabric) veya Layer-2 ile ölçeklenme ve maliyet analizi
- Yönetici kümesi yönetimi (ekleme/çıkarma, eşik değiştirme) ve talep iptali
- Cihaz güveni, mikro-segmentasyon ve sürekli risk puanlamasıyla tam Zero Trust mimarisi
- Otomatik entegrasyon ve yük testleri

---

## 17. Çalıştırma rehberi

**Önkoşullar:** .NET SDK 10, Foundry (Git Bash'te `foundryup`), SQL Server Express, Git Bash. İnternet **gerekmez** (paketler yüklüyse).

### 17.1 İlk kurulum (bir kez)

1. Depoyu klonla, `C:\dev\blockchain-zerotrust-hybrid` gibi **Türkçe karakter içermeyen** bir yola koy.
2. `user-secrets` ayarlarını yap (bölüm 21'deki adlarla, değerleri kendin üretirsin).
3. Anvil'i başlat, kontratları yükle (17.2), adresleri `appsettings.json`'a yaz.
4. Veritabanını oluştur:
   ```powershell
   cd src\Api
   $env:ASPNETCORE_ENVIRONMENT = "Development"
   dotnet ef database update
   ```
5. API'yi çalıştır, 3 ek yönetici hesabını oluştur (`/api/auth/register`).

### 17.2 Anvil ve kontratlar (Git Bash)

```bash
mkdir -p /c/dev/anvil-data
anvil --state /c/dev/anvil-data/state.json
```

Başka bir Git Bash penceresinde (ADRES0..5 yerine Anvil'in yazdığı hesap adreslerini koy):

```bash
cd /c/dev/blockchain-zerotrust-hybrid/contracts

forge create src/HashRegistry.sol:HashRegistry --rpc-url http://127.0.0.1:8545 --unlocked --from ADRES0 --broadcast --constructor-args ADRES1

forge create src/MultiSigAdmin.sol:MultiSigAdmin --rpc-url http://127.0.0.1:8545 --unlocked --from ADRES0 --broadcast --constructor-args "[ADRES2,ADRES3,ADRES4,ADRES5]"
```

Kontrol: `cast call <HashRegistryAdresi> "writer()(address)" --rpc-url http://127.0.0.1:8545` çıktısı ADRES1 olmalı.

### 17.3 Her açılışta (4 adım)

1. **Anvil'i başlat** (Git Bash): `anvil --state /c/dev/anvil-data/state.json`
2. **Kontratlar yerinde mi?** `cast call ... "writer()(address)" ...`. Boş/hata ise 17.2'deki iki `forge create` komutunu tekrarla.
3. **API'yi başlat** (PowerShell):
   ```powershell
   cd C:\dev\blockchain-zerotrust-hybrid\src\Api
   dotnet run --launch-profile https
   ```
4. Tarayıcıda `https://localhost:<port>` adresine git, giriş yap.

**Kapatırken:** API'yi ve Anvil'i `Ctrl+C` ile durdur (Anvil durumunu kapanırken kaydeder). Anvil sıfırlanırsa SQL'deki eski kayıtlar zincirde mühürsüz kalır, temiz demo için `DELETE FROM dbo.Kayitlar;` çalıştırıp baştan kayıt ekle.

### 17.4 Yönetici hesapları

- Yönetici 1: ilk yönetici hesabı (`Seed:AdminEmail`), Anvil hesabı (2)
- Yönetici 2, 3, 4: `yonetici2@ornek.com`, `yonetici3@ornek.com`, `yonetici4@ornek.com`, sırasıyla Anvil hesapları (3), (4), (5)
- Parolalar proje sahibinde, **bu dosyaya yazılmaz**.

---

## 18. Demo senaryosu (sunum akışı)

1. **Giriş:** NebulaSeal ekranı, yönetici girişi.
2. **Kayıt ve mühür:** Bir kayıt ekle. Arayüzde "Doğrulandı", **Anvil penceresinde** işlem satırı (zincire yazıldığının kanıtı).
3. **Saldırı:** SSMS'te tutarı doğrudan değiştir (`UPDATE TOP (1) dbo.Kayitlar SET Tutar = Tutar + 1000;`). En geç 15 sn içinde **kırmızı alarm**, satırda veri yok, denetim izinde alarm.
4. **Geri alma:** Değeri eski haline getir. "Bütünlük yeniden sağlandı" satırı. *(Veri düzelince sistem yeniden güvenir ama olay kalıcıdır.)*
5. **Arka plan izleyici:** Çıkış yap, veriyi boz, 45 sn bekle, giriş yap. Alarmı "sistem (arka plan)" yazmış olur.
6. **Güncelleme:** Kaydı düzenle, sürüm 2. `cast logs` ile zincirde **iki mühür olayı** (geçmiş silinmez).
7. **Zincir kapalıyken:** Anvil'i durdur. Kayıt ekleme reddedilir (yarım kayıt yok), liste **veri göstermez** (doğrulayamıyorsam güvenmem). Anvil'i aç.
8. **Yetki:** Belirteçsiz istek 401, standart kullanıcı yönetici işi 403, 5 yanlış parola sonrası hesap kilitlenir.
9. **Kritik işlem:** "Muhasebe" için toplu silme talebi (0/3), SQL'de hiçbir şey silinmez. Üç yönetici onaylar (1/3, 2/3, 3/3).
10. **Parametre manipülasyonu:** SQL'de talebin departmanını değiştir, **"Parametre bütünlüğü bozulmuş"** ve onay engellenir.
11. **Otomatik uygulama:** Üçüncü onaydan birkaç saniye sonra silme kendiliğinden uygulanır (kayıtlar kaybolur, denetim izinde `KRITIK_TALEP_UYGULANDI`). API'yi kapat-aç, işlem iki kez uygulanmaz.
11b. **Parametre saldırısı:** SQL'de talebin departmanını değiştir, üçüncü onayı doğrudan zincire gönder (`cast send`, Git Bash). Silme **yapılmaz**, denetim izinde `KRITIK_PARAMETRE_ALARMI` görünür.
11c. **Silinen kayıt:** SQL'den bir kaydı doğrudan sil (`DELETE FROM dbo.Kayitlar WHERE ...`). En geç 30-40 sn içinde denetim izinde `KAYIT_SILINMIS` alarmı. Aynı kaydı aynı değerlerle geri yükle, "Bütünlük yeniden sağlandı".
12. **Kapanış:** Sınırlılıklar ve gelecek çalışmalar (anahtarlar, cüzdan imzası, denetim izinin zincire yazılması).

---

## 19. Ekran görüntüsü listesi

Arayüz değiştikçe eskimemesi için bunlar **en sonda tek oturumda** alınır. Klasör: `C:\dev\ekran-goruntuleri` (repo dışı). Özel anahtar, parola veya JWT ekranda **olmamalı**.

| Dosya adı | İçerik | Rapor |
|---|---|---|
| 01-giris-ekrani | Logo, slogan, rozetler, giriş formu | 4.6 |
| 02-kayit-tablosu | Form, birkaç kayıt, yeşil "Doğrulandı" | 4.6 |
| 03-sql-kayitlar | `SELECT * FROM dbo.Kayitlar;` (`MuhurTx` dolu) | 4.3 / 4.5 |
| 04-anvil-islemler | Anvil'de `eth_sendRawTransaction` ve `Gas used` satırları (özel anahtar listesini kaydır) | 4.5 |
| 05-zincir-kapali-ekleme | Anvil kapalıyken kayıt ekleme hatası | 4.5 |
| 06-zincir-kapali-liste | Anvil kapalıyken "veri gösterilmedi" bandı | 4.5 |
| 07-manipulasyon-alarmi | Kırmızı bant, gizlenmiş satır, "Bütünlük hatası" | 4.5 / 4.6 |
| 08-sql-saldiri | SSMS'te `UPDATE` komutu ve sonucu | 4.5 |
| 09-denetim-izi | Alarm ve "yeniden sağlandı" satırları | 4.6 |
| 10-guncelleme | Düzenleme formu, sürüm 2 | 4.6 |
| 11-cast-logs | Zincirde aynı kayıt için iki `HashSealed` olayı | 4.5 |
| 12-kritik-bekliyor | Kritik İşlemler kartı, 0/3 | 4.6 |
| 13-kritik-onaylar | 2/3 ve onaylayan e-postalar | 4.6 |
| 14-kritik-onaylandi | 3/3 "Onaylandı" | 4.6 |
| 15-parametre-bozuk | "Parametre bütünlüğü bozulmuş" | 4.5 |
| 16-kritik-uygulandi | "Uygulandı", silinen kayıt sayısı | 4.6 |
| 16b-parametre-alarmi | `KRITIK_PARAMETRE_ALARMI` denetim satırı (SQL'de değiştirilen talep) | 4.5 |
| 16c-kayit-silinmis | `KAYIT_SILINMIS` denetim satırı (SQL'den silinen kayıt) | 4.5 |
| 17-dotnet-test | `dotnet test`, 8 test geçti | 4.5 |
| 17b-gas-raporu | `forge test --gas-report` tabloları (**mevcut**: `Gas_Report_1.png`, `Gas_Report_2.png`) | 4.5 |
| 17c-olcum-tablosu | `scripts/olcum.ps1` çıktısı (doğrulama ve kayıt ekleme süreleri) | 4.5 |
| 18-forge-test | 18 test geçti (**mevcut**: `Test_sonuçları.png`) | 4.5.1 (Şekil 4.1) |
| 19-bagimlilik-taramasi | "Güvenlik açığı olan paket yok" | 4.5.2 |
| 20-401 / 21-403 / 22-kilitlenme | Kimlik doğrulama denemeleri (**mevcut**) | 4.5.3 (Şekil 4.2-4.4) |

---

## 20. Günlük komut kılavuzu ve güvenlik rutini

**Derleme, test, tarama:**

```powershell
cd C:\dev\blockchain-zerotrust-hybrid
dotnet build
dotnet test
dotnet list src/Api/ZeroTrust.Api.csproj package --vulnerable --include-transitive
```

```bash
cd /c/dev/blockchain-zerotrust-hybrid/contracts
forge build
forge test -vv
```

**Commit öncesi güvenlik rutini (her seferinde):**

```powershell
cd C:\dev\blockchain-zerotrust-hybrid
git add .
git status --short
git diff --cached | Select-String -Pattern "[A-Za-z0-9+/]{60,}={0,2}"
```

- `status` listesinde `bin/`, `obj/`, `.env`, `*.key`, `appsettings.Development.json` **olmamalı**.
- Son komut **boş çıkmalı** (60 karakterden uzun rastgele görünen metin yok).
- Temizse: `git commit -m "..."` ve `git push`.

**Veritabanı göçü:**

```powershell
cd src\Api
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef migrations add <Ad>
dotnet ef database update
```

---

## 21. Gizli ayar envanteri (değersiz)

**`user-secrets` (proje klasöründen, repo dışı):**

| Anahtar adı | Açıklama |
|---|---|
| `Jwt:Key` | JWT imza anahtarı (64 bayt, base64) |
| `Hash:Key` | HMAC-SHA256 anahtarı (64 bayt, base64), JWT anahtarından **farklı** |
| `Seed:AdminEmail`, `Seed:AdminPassword` | İlk yönetici hesabı |
| `Chain:WriterPrivateKey` | Yazıcı cüzdan (Anvil hesap 1) özel anahtarı |
| `Chain:Admins:0..3:Email`, `Chain:Admins:0..3:PrivateKey` | Dört yöneticinin e-postası ve cüzdan anahtarı (Anvil hesapları 2-5) |

**`appsettings.json` (gizli değer yok):** `ConnectionStrings:Default`, `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpiresMinutes`, `Chain:RpcUrl`, `Chain:HashRegistryAddress`, `Chain:MultiSigAddress`. İsteğe bağlı: `Chain:ChainId` (varsayılan 31337), `Monitor:IntervalSeconds` (varsayılan 30).

> Anvil'in hazır hesap anahtarları herkesçe bilinen **test anahtarlarıdır**. Yalnızca yerel zincirde değeri vardır, gerçek bir ağda asla kullanılmaz.

---

## 22. Sorun giderme: karşılaştığımız hatalar

| Belirti | Sebep ve çözüm |
|---|---|
| `touch` tanınmıyor | PowerShell'de yok. `New-Item <dosya> -ItemType File` kullan |
| `dotnet add package` "net11.0 ile uyumsuz" | Sürüm yazılmayınca en yeni (11.0.0) seçiliyor. `--version 10.0.x` yaz |
| `NU1903` / `NU1902` uyarısı | Bağımlılıkta güvenlik açığı. Düzeltilmiş sürümü doğrudan `dotnet add package ... --version` ile sabitle |
| `dotnet ef` "Jwt:Key bulunamadı" veya "Chain:Admins altında 4 yönetici" | Araç uygulamayı başlatır. `$env:ASPNETCORE_ENVIRONMENT = "Development"` ver ve `user-secrets` ayarlarının yapılı olduğunu kontrol et |
| `The name '...' is used by an existing migration` | Migration zaten var. `dotnet ef migrations list` ve `dotnet ef database update` |
| Özel anahtar "not hex?" hatası | Anahtarın başında boşluk var. Yeniden kaydet, kodda `.Trim()` kullanılıyor |
| Windows PowerShell 5.1'de TLS hatası / bağlantı kapandı | `[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12`, **https** portunu (7xxx) kullan |
| Eski tasarım görünüyor | Tarayıcıda **Ctrl+F5** |
| Anvil kapanınca kayıtlar "Mühürsüz" | Anvil durumu sıfırlandı. `--state` ile aç, `Ctrl+C` ile kapat. Sıfırlandıysa kontratları yeniden yükle, temiz demo için `DELETE FROM dbo.Kayitlar;` |
| Konsolda "Multi-Sig dogrulama sorunu" | Ayardaki yönetici cüzdanı kontratta tanımlı değil. Yanlış Anvil hesabının anahtarı girilmiş olabilir (yönetici 1-4 için sırasıyla hesap 2-5) |
| `user-secrets` komutu çalışmıyor | Yalnızca `src\Api` klasöründe çalışır |
| `Remove-Item`, `cast`, `forge` bulunamıyor | `forge`/`cast`/`anvil` Git Bash'te çalışır, `dotnet` PowerShell'de |
| `Build failed. Use dotnet build to see the errors` | `dotnet ef` asıl hatayı göstermez. `dotnet build src\Api\ZeroTrust.Api.csproj 2>&1 \| Select-String "error"` ile gerçek hatayı gör |
| `NETSDK1045: ... .NET 10.0 hedeflemeyi desteklemiyor` | Bilgisayarda .NET 10 SDK yok (`dotnet --list-sdks` yalnızca 8/9 gösterir). https://dotnet.microsoft.com/download/dotnet/10.0 adresinden SDK'yı kur, yeni PowerShell aç |
| `dotnet ef` bulunamadı veya sürüm uyumsuz | `dotnet tool uninstall --global dotnet-ef`, sonra `dotnet tool install --global dotnet-ef --version 10.0.14`. 11.x sürümü .NET 10 projesiyle uyumsuz |
| `cast send` PowerShell'de bulunamıyor | `cast` yalnızca Git Bash'te çalışır, klasör önemli değil. Bulunamazsa `export PATH="$PATH:$HOME/.foundry/bin"` |
| Dinleyici zincir sıfırlandıktan sonra çalışmıyor | Anvil sıfırlandıysa eski işaretçi zincirin blok sayısından büyük kalır. Konsolda uyarı çıkar. `DELETE FROM dbo.ZincirIsaretleri;` çalıştır |
| Eski kayıtlar için `KAYIT_SILINMIS` satırları görünüyor | Beklenen davranış. Zincir mühürleri hatırlıyor ama SQL'de satır yok (örn. `DELETE FROM dbo.Kayitlar` ile temizlenenler). Temiz demo için Anvil durumunu da sıfırlayıp kontratları yeniden yükle |
| `olcum.ps1` kayıt sayısını hep 1 gösteriyor | Windows PowerShell 5.1 `ConvertFrom-Json` dizisini tek nesne verir. Sayımı `$parsed = $resp.Content \| ConvertFrom-Json` sonra `($parsed \| Measure-Object).Count` ile yap |
| `olcum.ps1` sonrası `KAYIT_SILINMIS` alarmları | Ölçüm kayıtları SQL'den `DELETE` ile silindi. Temizlik için `Olcum` departmanına toplu silme talebi aç ve 3 yöneticiyle onayla (meşru silme alarm üretmez) |

---

*Bu dosya proje ilerledikçe güncellenecektir. Her büyük adımdan sonra bölüm 9 (izlenebilirlik), 11 (yapılanlar), 12 (kalan işler) ve 14 (rapor durumu) tazelenir.*
