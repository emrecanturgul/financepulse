# 1. GİRİŞ (Taslak)

> Madde 17. İlk taslak; rapor birleştirilirken (madde 159) son hâli verilecek.
> `[doğrula]` işaretli rakamlar, rapora girmeden önce birincil kaynaktan (TÜİK, TCMB) kontrol edilmelidir.

## 1.1 Problem tanımı

Küçük ve orta büyüklükteki işletmeler (KOBİ'ler), Türkiye'deki girişimlerin yaklaşık %99,7'sini oluşturmaktadır [1] `[doğrula]`. Bu işletmelerin önemli bir bölümü hammadde, makine veya ithal ürün alımları nedeniyle döviz cinsinden yükümlülük taşımakta, buna karşın gelirlerinin büyük kısmını Türk lirası olarak elde etmektedir. Türkiye Cumhuriyet Merkez Bankası (TCMB) verilerine göre finansal kesim dışındaki firmaların net döviz pozisyonu açığı 2026 yılında 200 milyar ABD dolarının üzerindedir [2] `[doğrula]`. Bu tablo yalnızca KOBİ'lere özgü olmamakla birlikte, kur hareketlerinin reel sektör için ne denli belirleyici bir risk unsuru olduğunu göstermektedir. Nitekim Ağustos 2018 ve Aralık 2021 dönemlerinde yaşanan ani kur yükselişleri, döviz borcu bulunan işletmelerin TL cinsinden yükümlülüklerini kısa sürede önemli ölçüde artırmıştır.

Bu ortamda bir KOBİ yöneticisinin düzenli olarak yanıtlaması gereken sorular şunlardır: Döviz borcunun bugünkü TL karşılığı nedir? Önümüzdeki 30, 60 ve 90 günde işletmenin nakit durumu ne olacaktır? Kur belirli bir oranda yükselirse borç yükü ve nakit dengesi nasıl etkilenir? Giderlerde olağan dışı bir hareket var mıdır? Büyük işletmeler bu soruları hazine birimleri ve kurumsal yazılımlar aracılığıyla yanıtlayabilmektedir. KOBİ'lerde ise bu analizler çoğunlukla elektronik tablolar üzerinde, elle ve dönemsel olarak yapılmakta ya da hiç yapılmamaktadır.

## 1.2 Mevcut çözümler ve eksiklikleri

KOBİ'lerin finansal izleme için başvurduğu araçlar genel olarak üç grupta toplanabilir:

- **Elektronik tablolar:** Esnek ve erişilebilir olmakla birlikte kur verisi elle güncellenir, tahmin ve anomali tespiti için yerleşik bir yöntem sunmaz ve hataya açıktır.
- **Muhasebe ve kurumsal kaynak planlama (ERP) yazılımları:** İşlem kaydı ve raporlama işlevlerini yerine getirir; ancak ileriye dönük nakit akışı tahmini, kur senaryosu analizi ve anomali tespiti genellikle ya bulunmaz ya da KOBİ bütçesini aşan ek modüller olarak sunulur.
- **Veri bilimi araçları:** Zaman serisi tahmini ve anomali tespiti için olgun kütüphaneler büyük ölçüde Python ekosisteminde yer almaktadır (ör. Prophet [3]). Yazılım altyapısı .NET üzerine kurulu bir işletme için bu durum ikinci bir teknoloji yığını, ayrı bir dağıtım süreci ve farklı uzmanlık gerektirmektedir.

Son madde bu çalışmanın çıkış noktasıdır. Microsoft, .NET geliştiricilerinin makine öğrenmesi modellerini ekosistemden çıkmadan eğitip kullanabilmesi için ML.NET kütüphanesini geliştirmiştir [4]. Ancak ML.NET'in, işletme nakit akışı gibi gürültülü ve takvim etkileri taşıyan gerçek finansal zaman serilerinde Python tabanlı yaygın araçlarla karşılaştırmalı başarımına ilişkin çalışma sınırlıdır `[literatür taramasında doğrula]`.

## 1.3 Amaç

Bu çalışmanın amacı, döviz yükümlülüğü bulunan KOBİ yöneticilerine yönelik, tamamen .NET ekosistemi içinde geliştirilmiş bir finansal analiz ve tahminleme platformu tasarlamak ve gerçekleştirmektir. Platform aşağıdaki işlevleri tek bir panelde sunmayı hedeflemektedir:

1. TCMB kaynaklı döviz kurlarının izlenmesi ve döviz pozisyonunun güncel TL karşılığının, yeni veri geldiğinde panele anında yansıtılması,
2. 30, 60 ve 90 günlük kümülatif nakit akışı tahmini,
3. Kur değişimi ve tarihsel kur şoku senaryolarına göre borç ve nakit etkisinin hesaplanması,
4. Günlük nakit akışında olağan dışı hareketlerin tespit edilmesi,
5. Yöneticinin finansal verileri hakkında doğal dilde soru sorabilmesi.

## 1.4 Araştırma sorusu

Platformun geliştirilmesinin yanı sıra çalışma şu soruyu yanıtlamayı amaçlamaktadır:

> **.NET kullanan bir işletme, nakit akışı tahmini ve anomali tespiti analizlerini kendi ekosisteminden çıkmadan, Python tabanlı yaygın araçlara yakın bir başarımla gerçekleştirebilir mi?**

Bu soruyu yanıtlamak amacıyla ML.NET ile kurulan iki model, tekil spektrum analizi (SSA) [5] ve takvim özellikleriyle zenginleştirilmiş bir regresyon modeli, Prophet [3] ile karşılaştırılacaktır. Karşılaştırma, Salas-Molina vd. [6] tarafından kamuya açılan, İspanya'daki 54 KOBİ'nin günlük net nakit akışını içeren gerçek veri seti üzerinde, tüm şirketler için aynı eğitim/test ayrımı kullanılarak yapılacaktır. Başarım ölçütü olarak MAE, RMSE ve MASE [7] kullanılacaktır. Net nakit akışı sıfır ve negatif değerler içerdiğinden MAPE tanımsız ya da yanıltıcı sonuç vereceği için kullanılmamaktadır.

## 1.5 Kapsam ve sınırlılıklar

- **Veri:** Türk KOBİ'lerine ait kamuya açık günlük nakit akışı verisine ulaşılamamıştır. Model karşılaştırması bu nedenle İspanyol KOBİ verisiyle yapılmaktadır. Türkiye'ye özgü koşullar, platformun gösterim verisi ve tarihsel kur şoku senaryoları aracılığıyla ele alınmaktadır.
- **Kur verisi:** TCMB döviz kurlarını iş günlerinde günde bir kez açıklamaktadır. Bu çalışmada "gerçek zamanlı" ifadesi saniyelik piyasa verisini değil, yeni veri oluştuğunda panelin kullanıcı müdahalesi olmadan güncellenmesini ifade etmektedir.
- **Dil modeli:** Doğal dille soru sorma işlevinde dil modeli yalnızca arayüz görevi görür. Hesaplamalar platformun kendi servisleri tarafından yapılır, dil modeli veritabanına doğrudan erişmez. Araştırma sorusu dil modelini değil, ML.NET tabanlı analizleri kapsamaktadır.
- **Tavsiye niteliği:** Platformun ürettiği tahmin ve senaryolar karar desteği amaçlıdır, yatırım tavsiyesi niteliği taşımaz.

## 1.6 Raporun düzeni

`[Diğer bölümler yazıldıkça doldurulacak: 2. Literatür, 3. Yöntem, 4. Sistem tasarımı, 5. Deneysel sonuçlar, 6. Sonuç ve öneriler]`

## Kaynaklar (bu bölüm için)

1. TÜİK, *Küçük ve Orta Büyüklükteki Girişim İstatistikleri* (en güncel yıl). `[doğrula: yıl ve oran bültenden alınacak]`
2. TCMB, *Finansal Kesim Dışındaki Firmaların Döviz Varlık ve Yükümlülükleri* (2026 tabloları). `[doğrula: ay ve tutar TCMB tablosundan alınacak]`
3. Taylor, S. J., Letham, B. (2018). Forecasting at scale. *The American Statistician*, 72(1), 37–45.
4. Ahmed, Z. vd. (2019). Machine Learning at Microsoft with ML.NET. *Proceedings of the 25th ACM SIGKDD International Conference on Knowledge Discovery & Data Mining*, 2448–2458.
5. Golyandina, N., Nekrutkin, V., Zhigljavsky, A. (2001). *Analysis of Time Series Structure: SSA and Related Techniques*. Chapman & Hall/CRC.
6. Salas-Molina, F., Rodríguez-Aguilar, J. A., Serrà, J., Guillén, M., Martin, F. J. (2018). Empirical analysis of daily cash flow time series and its implications for forecasting. *SORT*, 42(1), 73–98.
7. Hyndman, R. J., Koehler, A. B. (2006). Another look at measures of forecast accuracy. *International Journal of Forecasting*, 22(4), 679–688.
