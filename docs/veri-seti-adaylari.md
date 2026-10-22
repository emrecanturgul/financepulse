# Veri Seti Araştırması ve Veri Stratejisi

## 1. Aday veri setleri

| Veri seti | Gerçek mi | Kaynak | Süre | Lisans | Uygunluk |
|---|---|---|---|---|---|
| 54 KOBİ günlük nakit akışı (Salas-Molina vd., 2018) | Evet | İspanya'daki 54 KOBİ (yıllık ciro ≤ 10 milyon €) | 2009–2016 | Açık lisans belirtilmemiş, akademik atıfla kullanılır | En uygun: hedef değişkenle (günlük nakit akışı) birebir uyumlu |
| UCI Online Retail II | Evet | İngiltere'de tek bir online hediyelik eşya perakendecisi | Aralık 2009 – Aralık 2011 | CC BY 4.0 | Yedek: gerçek KOBİ geliri, ancak yalnızca gelir tarafı var |
| Olist Brazilian E-Commerce (Kaggle) | Evet | Brezilya'da çok satıcılı bir pazar yeri | 2016–2018 | Kaggle | Zayıf: tek bir KOBİ değil, platform verisi |

## 2. 54 KOBİ veri setinin yapısı
- 58.004 satır, 54 şirket, 2009-01-01 – 2016-08-28
- Kolonlar: Date, Company, NetCF (günlük net nakit akışı, bin €), Holiday, DayWeek, DayMonth
- Holiday = 1: çalışılmayan gün (hafta sonu + resmî tatil). Analizler yalnızca iş günleri (Holiday = 0) üzerinden yapılacak.
- İş günü bazında haftalık döngü uzunluğu 5'tir (SSA pencere seçiminde dikkate alınacak).

## 3. Karşılaştırma için seçilen şirketler

Seçim kriterleri: en az 4 yıllık veri, düşük sıfır gün oranı, kaynak makalede ortalama tahmincisinden anlamlı biçimde daha iyi tahmin edilebilir bulunmuş olmak.

| Şirket | Süre | İş günü | Sıfır gün % | Not |
|---|---|---|---|---|
| 24 | 4,4 yıl | 1097 | %8 | Kaynak makalede en tahmin edilebilir şirketlerden biri |
| 51 | 4,9 yıl | 1225 | %0,2 | Neredeyse hiç sıfır gün yok, en büyük hacim |
| 52 | 4,9 yıl | 1225 | %0,4 | 51 ile aynı dönem |
| 34 | 6,0 yıl | 1508 | %11,5 | En uzun seri |
| 49 (isteğe bağlı) | 4,0 yıl | 993 | %50 | Zor vaka: günlerin yarısı sıfır |

## 4. Değerlendirme metrikleri
MAPE kullanılmayacaktır. Net nakit akışı serilerinde ortalama sıfıra çok yakındır, bazı şirketlerde günlerin yarısından fazlası sıfır, bazılarında büyük bölümü negatiftir. MAPE gerçek değere böldüğü için bu serilerde tanımsız veya anlamsız sonuç verir.
Kullanılacak metrikler: MAE, RMSE ve MASE. Ayrıca ortalama ve hareketli ortalama tahmincileri referans (baseline) model olarak raporlanacaktır.

## 5. Karar: Hibrit veri stratejisi
Çalışmada iki farklı amaca hizmet eden hibrit bir veri stratejisi benimsenmiştir. ML.NET ile Prophet arasındaki tahmin başarımı karşılaştırması, Salas-Molina vd. (2018) tarafından kamuya açılan ve İspanya'daki 54 KOBİ'nin günlük net nakit akışını içeren gerçek veri seti üzerinde yapılacaktır. Böylece karşılaştırma sonuçlarının, araştırmacının kendi tasarladığı veri desenlerinden bağımsız olması sağlanmaktadır.

Platformun gösterimi için ise döviz pozisyonu, harcama kategorileri ve etiketlenmiş anomaliler gerektiğinden, desen tabanlı bir veri üretici geliştirilecektir. Üreticinin gerçekçiliğini artırmak amacıyla sıfır nakit akışlı gün oranı, negatif gün oranı ve haftalık döngü gibi istatistiksel özellikler gerçek veri setine göre kalibre edilecektir. Döviz kurları TCMB EVDS'den alınan gerçek verilerdir.

## 6. Kapsam notu
- Ana kapsama eklendi: Türkiye'ye özgü tarihsel kur şoku senaryoları (senaryo analizi modülünde).
- Zaman kalırsa: kur bilgisinin nakit akışı tahminine ek değişken olarak katılması; tahmin ve anomalilerin sade dille açıklanması.
- Not: Veri stratejisi ve kapsam kararları danışman onayına sunulacaktır.

## 7. Veriye erişim
Ham veri repoda tutulmaz. 54datasets3.csv dosyası kaynak makalede belirtilen adresten indirilip ml-python/data/ klasörüne konmalıdır.

## Kaynak
Salas-Molina, F., Rodríguez-Aguilar, J. A., Serrà, J., Guillén, M., Martin, F. J. (2018). Empirical analysis of daily cash flow time series and its implications for forecasting. SORT (Statistics and Operations Research Transactions), 42(1), 73–98.
