# Domain Modeli (Taslak)

> Madde 15. Faz 1'de entity'ler (madde 21), value object'ler (madde 22) ve EF Core konfigürasyonu (madde 23) bu taslağa göre yazılır.
> Kod adları İngilizce, açıklamalar Türkçe.

## Genel bakış

```mermaid
erDiagram
    Company ||--o{ User : "çalışanları"
    Company ||--o{ Category : "tanımlar"
    Company ||--o{ Transaction : "kaydeder"
    Company ||--o{ FxPosition : "taşır"
    Category ||--o{ Transaction : "sınıflar"
    User ||--o{ RefreshToken : "oturumları"
    ExchangeRate {
        string Currency
        date Date
    }
```

- **Şirket bazlı veriler** (`Company` altında): kullanıcı, kategori, işlem, döviz pozisyonu. Her birinde `CompanyId` bulunur; bir kullanıcı yalnızca kendi şirketinin verisini görür (madde 117).
- **Ortak veri:** `ExchangeRate` (TCMB kurları) tüm şirketler için aynıdır, şirkete bağlı değildir.

## Varlıklar

### Company (Şirket)

| Alan | Tip | Not |
| --- | --- | --- |
| Id | Guid | |
| Name | string | |
| TaxNumber | string? | Vergi no, isteğe bağlı |
| BaseCurrency | CurrencyCode | Her zaman TRY; raporlama para birimi |
| CreatedAt | DateTimeOffset | UTC |

### User (Kullanıcı)

| Alan | Tip | Not |
| --- | --- | --- |
| Id | Guid | |
| CompanyId | Guid | Bir kullanıcı tek bir şirkete aittir |
| Email | string | Benzersiz |
| PasswordHash | string | Parola asla düz metin tutulmaz (madde 30) |
| FullName | string | |
| Role | UserRole | `Manager` (Yönetici) / `Viewer` (Görüntüleyici) — madde 33 |
| CreatedAt | DateTimeOffset | UTC |

### RefreshToken

| Alan | Tip | Not |
| --- | --- | --- |
| Id | Guid | |
| UserId | Guid | |
| TokenHash | string | Token'ın kendisi değil, özeti saklanır |
| ExpiresAt | DateTimeOffset | |
| RevokedAt | DateTimeOffset? | İptal edildiyse dolu |

### Category (Kategori)

| Alan | Tip | Not |
| --- | --- | --- |
| Id | Guid | |
| CompanyId | Guid | Her şirket kendi kategorilerini tanımlar |
| Name | string | Ör. "Hammadde", "Maaş", "Satış" |
| Type | CategoryType | `Income` (gelir) / `Expense` (gider) |

### Transaction (İşlem)

| Alan | Tip | Not |
| --- | --- | --- |
| Id | Guid | |
| CompanyId | Guid | |
| CategoryId | Guid | Gelir mi gider mi, kategoriden gelir |
| Date | DateOnly | İşlemin iş tarihi (saat önemsiz) |
| Amount | Money | Orijinal tutar ve para birimi; her zaman pozitif |
| AmountTry | decimal | İşlem tarihindeki kurla TL karşılığı (anlık görüntü) |
| ExchangeRateUsed | decimal? | TL dışı işlemde kullanılan kur; TRY işlemde boş |
| Description | string? | |
| CreatedAt | DateTimeOffset | UTC |

### FxPosition (Döviz pozisyonu)

| Alan | Tip | Not |
| --- | --- | --- |
| Id | Guid | |
| CompanyId | Guid | |
| Kind | FxPositionKind | `Liability` (borç) / `Asset` (alacak) |
| Amount | Money | Döviz cinsinden; TRY olamaz |
| Counterparty | string? | Banka, tedarikçi, müşteri |
| DueDate | DateOnly? | Vade |
| CreatedAt | DateTimeOffset | UTC |

TL karşılığı **saklanmaz**; güncel kurla her istekte hesaplanır (madde 58).

### ExchangeRate (Kur)

| Alan | Tip | Not |
| --- | --- | --- |
| Id | long | |
| Currency | CurrencyCode | USD, EUR |
| Date | DateOnly | TCMB'nin açıkladığı gün |
| BuyingRate | decimal | Döviz alış |
| SellingRate | decimal | Döviz satış |
| Source | string | "TCMB EVDS" |

`(Currency, Date)` benzersizdir.

## Value object'ler

- **CurrencyCode:** `TRY`, `USD`, `EUR`. Serbest metin değil, sabit liste; yanlış kod derlemede ya da girişte yakalanır.
- **Money:** `decimal Amount` + `CurrencyCode Currency`. Farklı para birimindeki iki tutar doğrudan toplanamaz; önce TL'ye çevrilir.

## Kararlar

1. **Para `decimal` ile tutulur, `float`/`double` ile değil.** `double` ondalık sayıları ikilik tabanda yaklaşık tutar: `0.1 + 0.2` tam `0.3` etmez. Para toplamlarında bu kuruş hatalarına yol açar. (ML.NET tarafında `float` kullanılması bundan ayrıdır; orada amaç istatistik, muhasebe kaydı değil.)
2. **Borç satış kuruyla, alacak alış kuruyla değerlenir.** Şirket döviz borcunu ödemek için bankadan döviz satın alır; banka ona *satış* kurundan satar. Alacağını TL'ye çevirdiğinde ise bankaya döviz satar; banka *alış* kurundan alır. Bu, yöneticiye temkinli (kötümser) bir tablo gösterir. Panelde hangi kurun kullanıldığı yazılır.
3. **İşlemde TL karşılığı işlem günü sabitlenir.** Geçmiş bir dolar ödemesinin TL maliyeti o günün kuruyla gerçekleşmiştir; bugünün kuruyla yeniden hesaplanmaz. Döviz pozisyonu ise henüz ödenmemiş olduğu için güncel kurla değerlenir.
4. **Kur boşlukları:** TCMB hafta sonu ve tatilde kur açıklamaz. Boş günler için sahte satır üretilmez; bir tarih için "o gün ya da öncesindeki en son kur" kullanılır (madde 42).
5. **Tutar her zaman pozitif, yönü kategori belirler.** Böylece "eksi gelir" gibi tutarsız kayıtlar oluşamaz. Net nakit akışı = gelirler − giderler.
6. **Tarih tipleri:** İş tarihi `DateOnly` (saat ve saat dilimi karmaşası yok); kayıt zamanı `DateTimeOffset`, UTC.
7. **Bir kullanıcı tek şirkete aittir.** Çok şirketli üyelik bu projenin kapsamı dışında; gerekirse ileride ara tablo ile genişletilir.

## Sonra eklenecek varlıklar

- **AnomalyResult** (madde 99): işlem/kategori, tarih, skor, p-değeri, yöntem.
- **ForecastRun** (madde 88–91): model sürümü, eğitim tarihi, 30/60/90 günlük sonuçlar.
- **Gömülü anomali etiketleri** (madde 46): ölçüm için demo verisinden ayrı tutulur, ana tablolara karışmaz.
