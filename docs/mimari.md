# Mimari (Taslak)

> Madde 16. Faz 1'de solution (madde 18–19) bu katmanlara göre kurulur. Varlıklar için bkz. [domain-modeli.md](domain-modeli.md).

## 1. Sistem görünümü

```mermaid
flowchart LR
    User([KOBİ yöneticisi]) --> Web[Angular istemci]
    Web -- "HTTP + JWT" --> Api[ASP.NET Core API]
    Api -- "SignalR (canlı kur, anomali bildirimi)" --> Web

    Api --> Pg[(PostgreSQL)]
    Api --> Redis[(Redis)]
    Api -- "günlük kur" --> Evds[TCMB EVDS]
    Api -- "IChatClient" --> Llm[Azure OpenAI<br/>yedek: OpenAI / Ollama]

    subgraph Offline["Çevrimdışı (uygulamanın parçası değil)"]
        Py[Python + Prophet] --- Csv[(54datasets3.csv)]
    end
```

- **Tek API süreci (modüler monolit).** Mikroservis yok: tek kişilik projede dağıtık sistemin getirdiği yük (ağ hataları, ayrı dağıtım, servisler arası yetki) kazandırdığından fazlasını götürür.
- **ML.NET API'nin içinde çalışır.** Ayrı bir Python servisi yok; araştırma sorusu zaten bunun mümkün olup olmadığı.
- **Prophet yalnızca karşılaştırma içindir.** Uygulamaya bağlanmaz; aynı veri ve aynı eğitim/test ayrımıyla çevrimdışı çalışır (madde 139–148).

## 2. Katmanlar (Clean Architecture)

```mermaid
flowchart TB
    Api[FinPulse.Api<br/>endpoint'ler, JWT, SignalR hub,<br/>BackgroundService'ler]
    Infra[FinPulse.Infrastructure<br/>EF Core, Redis, EVDS istemcisi,<br/>ML.NET, Agent Framework]
    App[FinPulse.Application<br/>kullanım senaryoları, arayüzler,<br/>doğrulama]
    Dom[FinPulse.Domain<br/>entity'ler, value object'ler,<br/>iş kuralları]

    Api --> App
    Api --> Infra
    Infra --> App
    App --> Dom
```

Oklar "referans verir" anlamındadır. **Bağımlılık hep içe doğru:** Domain hiçbir şeye bağlı değildir; Application yalnızca Domain'i bilir.

| Katman | Ne içerir | Neyi bilmez |
| --- | --- | --- |
| Domain | `Company`, `Transaction`, `FxPosition`, `Money`; "borç satış kuruyla değerlenir" gibi kurallar | Veritabanı, HTTP, ML.NET |
| Application | "Döviz pozisyonunu hesapla", "90 günlük tahmin üret" gibi kullanım senaryoları; `IExchangeRateProvider`, `ICashFlowForecaster`, `IAnomalyDetector` gibi arayüzler | Bu arayüzlerin nasıl gerçeklendiğini |
| Infrastructure | Arayüzlerin gerçekleri: EF Core + PostgreSQL, Redis önbelleği, EVDS `HttpClient`'ı, ML.NET modelleri, Agent Framework istemcisi | Endpoint'ler, kullanıcı arayüzü |
| Api | Endpoint'ler, kimlik doğrulama, SignalR hub, zamanlanmış işler; bağımlılıkları kaydeder | İş kuralları (Application'a devreder) |

**Neden böyle?** Örneğin tahmin modeli SSA'dan FastTree'ye ya da dil modeli Azure'dan Ollama'ya değiştiğinde yalnızca Infrastructure değişir. Application ve Domain aynı kalır, testleri de veritabanı veya model olmadan yazılabilir.

## 3. Veri akışları

### 3.1 Kur (madde 55–63)

```mermaid
sequenceDiagram
    participant Job as KurJob (BackgroundService)
    participant Evds as TCMB EVDS
    participant Pg as PostgreSQL
    participant R as Redis
    participant Hub as SignalR hub
    participant Web as Angular

    Job->>Evds: USD/EUR alış-satış (header: key)
    Evds-->>Job: günlük kur
    Job->>Pg: ExchangeRate kaydet (Currency, Date benzersiz)
    Job->>R: güncel kur (TTL)
    Job->>Hub: kur değişti
    Hub-->>Web: şirket grubuna yayın
    Web->>Web: kur kartı + döviz pozisyonu güncellenir
```

- **TCMB kurları günde bir kez açıklanır.** "Gerçek zamanlı" burada saniyelik piyasa verisi değil, yeni veri geldiği anda panelin kendiliğinden güncellenmesidir. Demoda kurların değişmesi için simülasyon modu kullanılır (madde 63); panelde kaynak her zaman yazılır.
- Okuma cache-aside ile yapılır: önce Redis, yoksa PostgreSQL (madde 57).

### 3.2 Tahmin (madde 80–91)

```mermaid
flowchart LR
    Tx[(Transaction)] --> Prep[Günlük nakit akışı serisi<br/>+ takvim özellikleri]
    Prep --> Train[Eğitim job'ı<br/>SSA / FastTree]
    Train --> Model[[model.zip]]
    Model --> Engine[Tahmin servisi<br/>thread-safe]
    Engine --> Out[90 günlük günlük tahmin]
    Out --> Sum[30 / 60 / 90 günlük<br/>kümülatif toplam]
    Sum --> Run[(ForecastRun)]
```

- Eğitim **istek sırasında yapılmaz**. Periyodik bir job modeli eğitip dosyaya kaydeder; istek geldiğinde kayıtlı model yüklenip kullanılır (madde 88–91).
- 30/60/90 günlük değerler tek bir 90 günlük tahminin kümülatif toplamlarıdır; üç ayrı model yoktur.

### 3.3 Senaryo (madde 92–93)

Model çalıştırmaz, hesap yapar: `FxPosition` × (güncel kur × (1 + şok oranı)). Kullanıcı oranı kendisi seçer ya da tarihsel bir şoku seçer (Ağustos 2018, Aralık 2021).

### 3.4 Anomali (madde 94–101)

Yeni işlem kaydedilince ilgili kategorinin günlük serisinde IID spike kontrolü yapılır (deneyde SSA'dan iyi çıktı). Alarm varsa `AnomalyResult` kaydedilir ve SignalR ile panele bildirim gider.

### 3.5 Doğal dille soru (madde 107–123a)

```mermaid
sequenceDiagram
    participant Web as Angular
    participant Api as Chat endpoint
    participant Agent as Agent (MAF)
    participant Llm as Dil modeli
    participant Fn as Fonksiyonlar (Application)

    Web->>Api: "Önümüzdeki 3 ayda nakit sıkıntısı var mı?"
    Api->>Agent: soru + CompanyId (JWT'den)
    Agent->>Llm: soru + fonksiyon listesi
    Llm-->>Agent: GetCashFlowForecast(90) çağır
    Agent->>Fn: tahmin (yalnızca bu şirket)
    Fn-->>Agent: sayılar
    Agent->>Llm: sayılar
    Llm-->>Web: sade Türkçe cevap (akış)
```

- **Dil modeli veritabanına hiç erişmez.** Yalnızca bizim yazdığımız, salt okunur fonksiyonları çağırabilir; sayıları o fonksiyonlar üretir, model yalnızca anlatır.
- **`CompanyId` modelden değil, JWT'den gelir.** Model bir fonksiyonu yanlış parametreyle çağırsa bile başka şirketin verisine ulaşamaz (madde 117).
- Sağlayıcı `IChatClient` arkasındadır; Azure → OpenAI → Ollama geçişi kod değil ayar değişikliğidir.

### 3.6 Tahminden aksiyona (A–F; madde 39a–148a)

Tahmin tek başına "önümüzdeki 90 günde net nakit akışı şu" der. Yönetici ise "nakdim ne zaman sıkışır, ne yapabilirim?" diye sorar. Bu bölümdeki özellikler tahmini o soruya cevap verecek biçime çevirir.

```mermaid
flowchart LR
    Bal[Başlangıç bakiyesi<br/>+ minimum tampon] --> Cal
    Plan[(Planlı ödemeler<br/>maaş, kira, taksit, çek)] -- "kesin" --> Cal
    Fc[Tahmin servisi<br/>90 gün + güven aralığı] -- "belirsiz kısım" --> Cal
    Inv[(Faturalar)] --> Delay[Tahsilat gecikmesi<br/>F]
    Delay -- "beklenen tahsil günü" --> Cal
    What[What-if varsayımları<br/>C] -- "sanal planlı ödeme" --> Cal
    Cal[Nakit takvimi<br/>A] --> Run[Sıkışma tarihi<br/>ve olasılığı]
    Run --> Rules[Öneri kuralları<br/>C]
    Bud[Bütçe gerçekleşme<br/>+ ay sonu projeksiyonu<br/>B] --> Rules
    Fx[Döviz pozisyonu] --> Rules
    Rules --> Cards[Öneri kartları<br/>panel + sohbet]
```

- **Nakit takvimi (A) iki tür bilgiyi birleştirir.** Kesin bilinenler (planlı ödemeler, tahsilatlar) tahmin edilmez, olduğu gibi eklenir; ML modeli yalnızca gerçekten belirsiz olan kısmı tahmin eder. Sonuç, başlangıç bakiyesinden yürüyen günlük bakiye ve güven bandıdır. Sıkışma tarihi, bakiyenin minimum tamponun altına ilk düştüğü gündür; olasılığın nasıl hesaplanacağı (güven aralığından ya da simülasyonla) madde 91b'de seçilir.
- **What-if (C) yeni bir model değildir.** Her varsayım (yeni eleman, tek seferlik ödeme, tahsilat gecikmesi, kur şoku) nakit takvimine eklenen sanal bir planlı kalemdir ve aynı hesap yeniden çalışır. Madde 92'deki kur senaryosu bunun özel bir hâli olur.
- **Öneriler (C) kural tabanlıdır.** Sayıları kurallar üretir (ör. "X ödemesini 14 gün ertelemek açığı kapatır"), her kart hangi kuraldan ve hangi hesaptan çıktığını gösterir. Dil modeli yalnızca açıklar (karar 5). Kartlarda "yatırım tavsiyesi değildir" notu bulunur.
- **Bütçe (B):** ay sonu projeksiyonu = bu ay harcanan + kalan günler için kategori tahmini. Eşik (%80 / %100) aşılınca SignalR bildirimi gider (madde 62a).
- **Reel görünüm (D)** ayrı veri saklamaz; raporlamada bir seçenektir: reel tutar = nominal tutar × (TÜFE_baz ay / TÜFE_işlem ayı). TÜFE, kurla aynı EVDS istemcisiyle çekilir.
- **Otomatik kategori (E) ve tahsilat gecikmesi (F)** ML.NET'in zaman serisi dışındaki yeteneklerini (metin sınıflandırma, regresyon) kullanır. Araştırma sorusunu "yalnızca tahmin" dışına genişletir; ölçütler makro F1 ve MAE (gün), her biri basit bir baseline'la karşılaştırılır.

## 4. Kararlar

1. **Modüler monolit, tek API süreci.** Tek kişilik projede mikroservisin maliyeti faydasından büyük.
2. **Clean Architecture, dört proje.** Bağımlılık içe doğru; altyapı (veritabanı, model, dil modeli) değiştirilebilir ve testler altyapısız yazılabilir.
3. **Model eğitimi arka planda, tahmin isteği kayıtlı modelle.** Eğitim saniyeler sürebilir; kullanıcı beklememeli.
4. **Gerçek zamanlılık = sunucunun itmesi (SignalR).** Panel sürekli sorgu atmaz; değişiklik olunca sunucu haber verir.
5. **Dil modeli yalnızca arayüz.** Hesap yapmaz, veriye doğrudan erişmez; araştırma sorusu ML.NET tarafıyla ilgilidir.
6. **Gizli bilgiler koda girmez.** Geliştirmede user-secrets, Docker'da ortam değişkeni (EVDS anahtarı, LLM anahtarı, JWT imza anahtarı, bağlantı cümleleri).
7. **MediatR yerine kendi basit yapımız (madde 26).** Her istek bir sınıf (`GetForecastQuery`), her isteği tek bir handler karşılar; doğrulama ve loglama gibi ortak adımlar küçük bir dispatcher'da bir kez yazılır. Gerekçe: dış bağımlılık ve lisans sorunu yok, "isteği kim karşılıyor?" sorusu kodda açıkça görülür, öğrenme projesi için mekanizmanın kendisini yazmak öğretici.

8. **Repository / Unit of Work yerine `IAppDbContext` (madde 25).** Application'da tek bir arayüz `DbSet`'leri ve `SaveChangesAsync`'i açar; Infrastructure'daki `AppDbContext` bunu gerçekler. EF Core'un `DbSet`'i zaten repository, `SaveChangesAsync`'i zaten unit of work görevi görür; üstüne generic repository yazmak yalnızca kod ekler. Bedeli: Application, EF Core paketine (yalnızca çekirdek, PostgreSQL'e değil) bağımlıdır ve kullanım senaryosu testleri hafif bir veritabanı ister (SQLite in-memory veya Testcontainers, madde 52). Şirket filtresinin her sorguda unutulma riski madde 117'de EF Core global query filter ile kapatılır.

9. **Tahminden aksiyona katmanı hesap tabanlıdır (A–F, bölüm 3.6).** Nakit takvimi, sıkışma tarihi, what-if ve öneriler deterministik hesaplardır; ML yalnızca belirsiz kısmı (gelecek nakit akışı, tahsilat gecikmesi, kategori) üretir, dil modeli yalnızca anlatır. Gerekçe: her önerinin sayısı geriye doğru izlenebilir ve unit testle sabitlenebilir (madde 102a); tahmin modeli değişse bile öneri mantığı aynı kalır.

## 5. Açık sorular

- ML kodu Infrastructure içinde bir klasör mü, ayrı `FinPulse.ML` projesi mi? (madde 80'de karar verilecek; ilk tercih klasör, büyürse ayrılır)
