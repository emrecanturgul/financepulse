# Demo Veri Üreticisi: Tasarım ve Kalibrasyon

> Maddeler 44–47. Üretici, panel gösterimi ile anomali ölçümü (madde 97) için kullanılan **sentetik** veriyi üretir. ML.NET–Prophet karşılaştırması bu veriyle değil, Salas-Molina vd. (2018) gerçek veri setiyle yapılır (bkz. `veri-seti-adaylari.md`, bölüm 5).

## 1. Amaç ve yaklaşım

Üretici, döviz yükümlülüğü olan bir KOBİ'nin yaklaşık 2,9 yıllık (varsayılan 2023-12-01 – 2026-10-31) günlük gelir ve gider işlemlerini üretir. Gerçekçilik için sayısal parametrelerin bir bölümü 54 KOBİ veri setinden kalibre edilmiştir; veri setinde karşılığı bulunmayan parametreler **varsayım** olarak işaretlenmiştir.

Önemli bir sınırlama: gerçek veri setinde yalnızca **günlük net nakit akışı** vardır (gelir ve gider ayrı değildir). Bu nedenle tek tek işlem büyüklükleri doğrudan ölçülemez; kalibrasyon, üretilen işlemlerin günlük net toplamının gerçek serinin istatistiklerine yaklaşması ilkesiyle yapılmıştır.

## 2. Gerçek veri analizi (madde 44)

Analiz, repo dışında tek kullanımlık bir Python betiğiyle yapılmıştır. Yalnızca iş günleri (Holiday = 0) ve en az 300 iş günü verisi olan 51 şirket kullanılmıştır (39.122 gözlem). Şirketler arası karşılaştırma için her şirketin serisi kendi ortalama ve standart sapmasıyla standartlaştırılmıştır (z-skoru).

| Gözlem | Değer (şirketler arası medyan veya havuzlanmış) | Üretici kararı |
|---|---|---|
| Sıfır nakit akışlı gün oranı | %13,2 | İşlemsiz günler Poisson geliş sayısıyla doğal olarak oluşur; hedef ≈ %10–13 |
| Negatif gün oranı | %35,6 | Gider ağırlıklı günler doğal olarak oluşur |
| Ortalama / standart sapma | 0,013 (şirketlerin %73'ünde ortalama > 0) | Hafif pozitif net akış |
| Çarpıklık / aşırı basıklık | 0,51 / 43,9 (çok ağır kuyruk) | Log-normal tutarlar; ay sonu ve yıl sonu yığılmaları |
| \|z\| > 3 olan günlerin oranı | %1,7 (normalde %0,27) | Aynı mertebede olması hedeflenir |
| Ardışık gün otokorelasyonu (lag 1, 5, 21) | −0,02 / −0,01 / 0,02 | Günler arası bağımlılık yok; gürültü bağımsız üretilir |
| Haftanın günü etkisi | R² = 0,008; günlük ortalama z ∈ [−0,01; 0,02] | Etki yok sayılabilecek kadar küçük: ±%3 ağırlık |
| Ayın gününün etkisi | R² (medyan) = 0,095; en güçlüsü ay sonu | Aşağıya bakınız |
| Aylık mevsimsellik | Aralık hariç tüm aylarda \|z\| ≤ 0,03; Aralık +0,11 | Yıllık mevsimsellik eklenmedi (yalnızca Enerji'de, varsayım) |
| \|net\| log-sapması (sıfır olmayan günler) | 1,76 (çeyrekler 1,56–1,98) | Log-normal sigma ≈ 1,0 |
| En büyük %1 günün toplam mutlak tutardaki payı | %14 | Ağır kuyruk ile uyumlu |

**Ayın günü deseni (havuzlanmış ortalama z):** 1. gün +0,16; 20. gün +0,16; 25–26. günler −0,11 / −0,14; 30. gün +0,25; **31. gün +0,74**. 51 şirketten 10'unda 31. gün, 8'inde 30. gün güçlü pozitiftir (|t| > 4). Ayın **son iş günü** ortalama z = +0,47, ortalama mutlak z = 1,07 (diğer günlerde 0,40; yani yaklaşık 2,7 kat). **Aralık ayının son iş günü** ortalama z = +2,72 (n = 148), yani sıradan bir ay sonunun yaklaşık 5,8 katı. Şirket 24'te 2. gün güçlü negatif (−38,6), 20. gün (+31,3) ve 31. gün (+46,7) pozitiftir; 31 Aralık değerleri 317,9 / 191,9 / 285,1 (bin €) olup tekrarlı takvim olaylarıdır (ILERLEME "ÖNEMLİ BULGU").

Sonuç: gerçek veride güçlü olan tek şey **ay sonu / yıl sonu yığılması**; haftalık döngü ve aylık mevsimsellik ihmal edilebilir düzeydedir. Üretici de bunu yansıtır; bu nedenle ML modellerinin takvim özelliklerinden (ayın günü, ay sonu, yıl sonu) yararlanması beklenir.

## 3. Üretici tasarımı (madde 45)

Kod: `src/FinPulse.DemoData/Generation/DemoDataGenerator.cs`. Üretici saf ve belirlenimcidir: aynı `DemoDataOptions` (tohum, tarih aralığı, büyüme) her zaman aynı satırları ve etiketleri verir. Her kategori kendi rastgele akışını kullanır (`Seed * 1_000_003 + kategori no`), böylece bir kategoriyi değiştirmek diğerlerini kaydırmaz.

### 3.1 Takvim
Hafta sonları ve sabit tarihli resmî tatiller (1 Ocak, 23 Nisan, 1 Mayıs, 19 Mayıs, 15 Temmuz, 30 Ağustos, 29 Ekim) işlem yapılmayan gündür. Dini bayramlar her yıl kaydığı için **dahil edilmemiştir**; bayram günlerinde işlem üretilebilir (bilinen sınırlama).

### 3.2 Kategoriler ve parametreler

| Kategori | Tür | Desen | Başlangıç düzeyi (TL) | Kaynak |
|---|---|---|---|---|
| Satış Gelirleri | Gelir | Günlük Poisson (λ = 1,1), log-normal tutar (medyan 210.000; σ = 1,0) | ≈ 7–8 milyon/ay | σ: veri (log-sapma); düzey: varsayım |
| Personel Giderleri | Gider | Ayın 25'i (iş gününe ileri kaydırılır), tek ödeme, %1,5 gürültü | 1.500.000 | Gün: veride 25–26. gün negatif; düzey: varsayım |
| Kira | Gider | Ayın 10'u, sabit; her Ocak'ta yıllık artış | 240.000 | Gün: veride 10. gün negatif (zayıf); düzey: varsayım |
| Hammadde | Gider | Günlük Poisson (λ = 0,4), log-normal (medyan 170.000; σ = 1,0) | ≈ 3 milyon/ay | Varsayım |
| Enerji | Gider | Ayın 15'i; kış yüksek (±%20 kosinüs), %5 gürültü | 250.000 | Mevsimsellik: varsayım |
| Vergi ve Harçlar | Gider | Ayın 26'sı: önceki ayın satışlarının %7'si (KDV+SGK); Şub/May/Ağu/Kas 17'si: önceki 3 ay satışının %3,5'i (geçici vergi) | hesaplanır | Oranlar: varsayım; gün: 26. gün negatif |
| İthalat | Gider (USD) | Ayda 1–2 ödeme, rastgele iş günü, log-normal USD (medyan 38.000; σ = 0,5) | ≈ 60.000 USD/ay | Varsayım; TL karşılığı kurla |
| Genel Giderler | Gider | Günlük Poisson (λ = 0,35), log-normal (medyan 15.000; σ = 0,9) | ≈ 0,2 milyon/ay | Varsayım |

### 3.3 Eğilim, mevsimsellik, yıl sonu, gürültü
- **Eğilim:** TL tutarlar yılda %25 (bileşik) büyür (enflasyon + gerçek büyüme; varsayım). USD ithalat hacmi yılda %8 büyür; TL değeri kurla zaten artar.
- **Haftalık:** Pazartesi–Cuma ağırlıkları 0,97 / 1,00 / 1,01 / 1,03 / 0,99. Gerçek veride etki ihmal edilebilir olduğu için küçük tutulmuştur.
- **Aylık (ayın günü):** Ayın son iş gününde satış sayısı ×2,5 ve tutar ×1,5; 20. gün (veya sonraki iş günü) satış sayısı ×1,4; maaş, kira, enerji ve vergi ödemeleri sabit günlerde.
- **Yıl sonu:** Aralık'ın son iş gününde satış tutarı ek olarak ×2,6 (tahsilat yığılması). Gerçek veride bu gün ay sonu etkisinin yaklaşık 5,8 katıdır.
- **Gürültü:** Tüm tutarlar log-normal çarpanla gelir; geliş sayıları Poisson'dur.
- **Kura bağlı gider:** İthalat işlemleri USD üretilir. Yükleyici, `ExchangeRateLookup` ile işlem gününde veya öncesindeki **satış kurunu** kullanır (borç/alım için satış kuru; domain kararı 2). Hiç kur yoksa sabit kur (`--fallback-usd-rate`, varsayılan 35,00) kullanılır, kullanılan satır sayısı konsola yazılır.

### 3.4 Üretilen verinin gerçek veriyle karşılaştırması
Üretilen günlük net akış (iş günleri, 743 gün) ile gerçek verinin medyanları:

| Ölçüt | Gerçek | Üretilen |
|---|---|---|
| Sıfır gün oranı | %13,2 | ≈ %10 |
| Negatif gün oranı | %35,6 | ≈ %39 |
| \|z\| > 3 oranı | %1,7 | ≈ %2,1 |
| \|net\| log-sapması | 1,76 | ≈ 1,37 |
| Lag-1 otokorelasyon | −0,02 | ≈ 0,01 |
| Aşırı basıklık | 43,9 | ≈ 7 (daha hafif kuyruk) |
| Son iş günü / diğer günler (ort. \|z\|) | ≈ 2,7 | ≈ 1,9 |
| 25. gün ortalama z (maaş günü) | −0,11 | ≈ −1,5 (tek şirketin belirgin maaş günü, havuz değil) |

Üretilen veri ay sonu yığılmasını ve ağır kuyruğu gerçek verinin **yönünde** ama biraz daha **hafif** yansıtır; bu, anomali ölçümünde dedektörü zorlamayan, ancak takvim olaylarının yanlış alarm riskini gösteren makul bir ayardır. Bu farklar raporda sınırlılık olarak belirtilmelidir.

### 3.5 Planlı akışlar, bütçeler ve nakit konumu (madde 46a, modül 1)
Kod: `DemoDataGenerator.Planning.cs`. Bu bölüm rastgele sayı kullanmaz; mevcut işlemler ve anomali etiketleri değişmemiştir (bir test, varsayılan işlemlerin özetini sabitler). Tüm düzeyler varsayımdır.

**Planlı akışlar** dönemin bitiş tarihinden sonra başlar; dönem içindeki bir ödeme zaten işlem olarak kayıtlıdır ve iki kez sayılmamalıdır.

| Kalem | Kategori | Sıklık | Tarih |
|---|---|---|---|
| Aylık maaş ödemesi | Personel Giderleri | Aylık | 25'i |
| Fabrika kirası (iki kayıt) | Kira | Aylık | 10'u; ikinci kayıt Ocak artışıyla başlar |
| İşyeri sigorta poliçesi | Genel Giderler | Yıllık | bitiş + 20 gün |
| Makine bakım ödemesi | Genel Giderler | Tek sefer | bitiş + 45 gün |
| Sipariş avansı tahsilatı | Satış Gelirleri | Tek sefer | bitiş + 60 gün |

Enerji ve vergi planlı değildir; tutarları önceden bilinmediği için tahmine bırakılır. **Madde 91a için uyarı:** Maaş ve kira geçmiş işlemlerde de vardır. Nakit takvimi bu iki kategoriyi tahmin serisinden çıkarmalıdır, yoksa hem plandan hem tahminden iki kez düşülür.

**Bütçeler** beş gider kategorisi için son 12 ay ve sonraki 3 ay üretilir (75 kayıt): kategorinin beklenen aylık tutarı × 1,10. Hammadde bütçesi tedarikçi zammını ancak ertesi Ocak'ta yansıtır. İthalatın bütçesi yoktur (TL karşılığı kura bağlıdır), verginin de yoktur (satışı izler).

**Nakit konumu:** Açılış bakiyesi bitiş tarihinde aylık maaşın 1,5 katı, asgari tampon 0,5 katıdır.

### 3.6 Müşteriler, faturalar ve ödeme gecikmesi (madde 46a, modül 2)
Kod: `DemoDataGenerator.Invoices.cs`. Her satış işlemi tam olarak bir faturanın tahsilatıdır; ödenmiş faturaların toplamı satış gelirine eşittir. İşlemler değişmemiştir: vade ve düzenleme tarihi, tahsilat tarihinden geriye doğru hesaplanır.

**Gecikme (gün)** = müşterinin tipik gecikmesi + tutar etkisi + ay etkisi + normal gürültü; −10 ile 90 arasında sınırlanır. Tüm değerler varsayımdır.

| Etken | Değer |
|---|---|
| Müşteri | 12 müşteri, tipik gecikme 0–45 gün, vade 30/45/60 gün, gürültü σ = 2–12 |
| Tutar | Tutar iki katına çıktıkça +2 gün (−5 ile +8 arası) |
| Vade ayı | Temmuz ve Ağustos +5, Aralık −3 |

**Açık faturalar:** Aynı tahsilat süreci dönem bitişinden sonra 180 gün daha yürütülür; bitişten önce düzenlenmiş olanlar açık fatura olur. Böylece geç ödeyen müşterilerin açık bakiyedeki payı kendiliğinden yüksek çıkar.

Varsayılan veride 907 ödenmiş, 46 açık fatura (14'ü vadesi geçmiş) vardır; ortalama gecikme 13,1 gündür. Gecikmeyi genel ortalamayla tahmin etmenin MAE'si 11,6 gün, müşteri ortalamasıyla 5,0 gündür (aynı veri üzerinde ölçülmüştür, test ayrımı yoktur). Madde 101c'deki modelin anlamlı sayılması için müşteri ortalamasını geçmesi gerekir.

**Sınırlılıklar:** Gecikme kuralını biz yazdığımız için modelin bu verideki başarısı gerçek müşterilere genellenemez; raporda belirtilmelidir. Ayrıca satış tahmini açık faturaların tahsilatını da içerir; madde 101d ikisini doğrudan toplamamalıdır.

### 3.7 İşlem açıklamaları (madde 46a, modül 3)
Kod: `DemoDataGenerator.Descriptions.cs`. Kategori sınıflandırması (madde 101a) için etiketli metin sağlar; etiket, işlemin kendi kategorisidir. Yalnızca metin üretilir; tarih, tutar ve anomaliler değişmez.

Her kategorinin 5–11 cümle kalıbı vardır (müşteri/tedarikçi, ay, belge no ile doldurulur). Gerçek banka ve muhasebe metinlerindeki kusurlar eklenir; oranlar varsayımdır: %25 tamamı büyük harf, %20 Türkçe karaktersiz, %8 bir harf eksik, %6 kategorisi metinden anlaşılamayan genel ifade ("Giden EFT 14192").

Zamana göre %80/%20 ayrımda basit bir Naive Bayes %97,0 doğruluk ve 0,94 makro F1 verir; her işleme "Satış" demek %53,6 doğruluk verir. Madde 101a'daki ML.NET modeli bu değerlerle karşılaştırılmalıdır.

**Sınırlılık:** Kalıplar sınırlı sayıda ve elle yazılmış olduğundan aynı cümleler eğitim ve test bölümlerinde tekrar eder. Yüksek doğruluk, gerçek işletme metinlerinde aynı başarının elde edileceğini göstermez; raporda belirtilmelidir.

## 4. Gömülü anomaliler ve etiketler (madde 46)

Anomaliler, verinin ilk %25'inden sonra (modelin temiz geçmişi olsun diye) ve %95'ine kadar yedi bölmeye yayılır. Takvim kaynaklı günler (ay sonu, yıl sonu, ayın ilk ve 20. iş günü, ayın 24'ünden sonrası) anomali olarak **seçilmez**; bu günlerin yığılmaları gerçek desen olup etiketsizdir. Dolayısıyla dedektör bunlara alarm verirse yanlış pozitif sayılmalıdır.

| Tür | Adet | Kategori | Açıklama |
|---|---|---|---|
| `Spike` | 4 | Satış Gelirleri, Hammadde (2), Genel Giderler | Sıradan bir günde tek bir işlem, tipik tutarın 8–14 (Genel Giderler için 25–40) katı. Ek bir satır olarak eklenir. |
| `LevelShift` | 1 | Hammadde | Verinin yaklaşık %45–55'inden itibaren tüm Hammadde tutarları kalıcı olarak ×1,4 (tedarikçi fiyat artışı). |
| `DuplicatePayment` | 1 | Kira | Aynı gün, aynı tutar, aynı açıklamayla iki ödeme. |
| `LargeExpense` | 1 | Enerji | Normalde düşük oynaklıklı kalemde bir ayın faturası 4,5–6 kat. |

Etiketler **veritabanına yazılmaz**; üretim şeması değişmez. Yükleyici bunları JSON dosyası olarak yazar (varsayılan `anomaly-labels.json`, `--labels` ile değiştirilir; bu dosya repoya eklenmemelidir). Biçim:

```json
{
  "version": 1,
  "seed": 20260101,
  "companyId": "guid",
  "companyName": "Demo Ambalaj Sanayi A.Ş.",
  "startDate": "2023-12-01",
  "endDate": "2026-10-31",
  "anomalies": [
    {
      "id": "A01",
      "type": "Spike | LevelShift | DuplicatePayment | LargeExpense",
      "category": "Hammadde",
      "startDate": "2024-09-19",
      "endDate": "2024-09-19",
      "magnitude": 12.64,
      "affectedTransactionCount": 1,
      "transactionIds": ["guid"],
      "description": "..."
    }
  ]
}
```

- Nokta anomalilerinde (`Spike`, `LargeExpense`) `startDate = endDate` ve `transactionIds` tek işlemdir. `DuplicatePayment`'ta iki işlemin kimliği de listelenir (ikisi de çiftin parçasıdır).
- `LevelShift` için `startDate` **değişim noktası**, `endDate` serinin son günüdür; etkilenen işlem sayısı `affectedTransactionCount`'ta, `transactionIds` boştur.
- `magnitude`: normal değere göre çarpan (kopyalamada 2).
- Değerlendirme (madde 97): bir tespit, kategori eşleşmesi ve tarih (nokta anomalilerde aynı gün, düzey kaymasında değişim noktası ± tolerans) ile etikete eşlenir. Etiketsiz tespitler yanlış pozitiftir.
- Etiketler tohumdan belirlenimci üretilir; yalnızca `transactionIds` ve `companyId` her yüklemede değişir (kimlikler yükleme anında üretilir).

## 5. Tek komutla yükleme (madde 47)

```
dotnet run --project src/FinPulse.DemoData -- [--replace] [--seed N] [--start yyyy-MM-dd] [--end yyyy-MM-dd]
                                              [--fallback-usd-rate 35.00] [--labels yol]
```

**Seçim ve gerekçe:** Ayrı bir konsol projesi (`src/FinPulse.DemoData`, `FinPulse.slnx`'e eklendi). Geliştirme amaçlı bir HTTP uç noktası, üretim API'sine yalnızca demo için bir saldırı yüzeyi ve yetki istisnası eklerdi; konsol projesi ise API'den bağımsızdır, Infrastructure'a başvurur (Application'a Infrastructure üzerinden ulaşır), böylece domain kurucularını ve `ExchangeRateLookup`'ı doğrudan kullanır. Üretici mantığı (`Generation/`) veritabanından bağımsız saf koddur ve test projesinden doğrudan çağrılabilir.

- **Bağlantı:** API ile aynı user-secrets kimliği; ya da `ConnectionStrings__FinPulse` ortam değişkeni. `Production` ortamında çalışmayı reddeder.
- **Oluşturulanlar:** "Demo Ambalaj Sanayi A.Ş." şirketi, `manager@finpulse.local` (Manager) ve `viewer@finpulse.local` (Viewer) kullanıcıları, 8 kategori, işlemler, 3 döviz pozisyonu (USD kredi borcu 350.000, EUR tedarikçi borcu 120.000, USD ihracat alacağı 150.000; vadeler bitiş tarihinden 30–90 gün sonra), planlı nakit akışları, aylık bütçeler, 12 müşteri ve faturaları, şirketin açılış bakiyesi ile asgari tamponu.
- **Parolalar:** Her çalıştırmada rastgele (16 karakter) üretilir, **yalnızca konsola bir kez** yazılır; hiçbir yerde saklanmaz.
- **İki kez çalıştırma:** Demo şirketi varsa komut **reddeder** (çıkış kodu 2). `--replace` verilirse yalnızca bu şirketi (adı sabit, tüm kullanıcıları `@finpulse.local`) tek işlemle siler ve yeniden oluşturur. Başka bir şirkete ait demo e-postası ya da demo olmayan kullanıcı bulursa hiçbir şey silmeden durur. Tüm yazma işlemi tek veritabanı işlemindedir.
- **Kur:** Yüklemeden önce `POST /api/exchange-rates/import` ile TCMB kurları içe aktarılmalıdır; aksi hâlde ithalat satırları sabit kurla yazılır ve uyarı basılır.
