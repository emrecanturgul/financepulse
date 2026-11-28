# 4. VERİ KAYNAKLARI VE SİSTEM MİMARİSİ (Taslak)

> Madde 53. İlk taslak; bölüm numarası rapor birleştirilirken (madde 159) kesinleşecek. Gerçek zamanlı iletim ayrıntıları madde 78'de genişletilecek.
> `[doğrula]` işaretli bilgiler rapora girmeden önce birincil kaynaktan kontrol edilmelidir.

## 4.1 Veri kaynakları

Platformda dört tür veri kullanılmaktadır: kamu kaynaklı makroekonomik veriler, model karşılaştırması için gerçek işletme verisi, gösterim amaçlı sentetik veri ve kullanıcının kendi girdiği planlama verileri. Bu ayrım bilinçli olarak yapılmıştır. Araştırma sorusuna verilecek cevabın gerçek veriye dayanması, platformun işlevlerinin ise gizlilik kısıtı olmadan gösterilebilmesi amaçlanmıştır.

### 4.1.1 TCMB Elektronik Veri Dağıtım Sistemi (EVDS)

Döviz kurları ve tüketici fiyat endeksi, TCMB'nin EVDS web servisinden alınmaktadır. Servisin güncel adresi `https://evds3.tcmb.gov.tr/igmevdsms-dis/` olup, kullanıcıya özel API anahtarı her istekte `key` adlı HTTP başlığıyla gönderilmektedir. Anahtar URL'de yer almadığı için sunucu ve ara katman kayıtlarına düşmemektedir. Sorgu parametreleri (seri kodları, tarih aralığı, yanıt biçimi) temel adresin hemen ardından gelmektedir.

- **Döviz kurları:** ABD doları ve avro için TCMB döviz alış ve döviz satış kurları kullanılmaktadır (seri kodları `TP.DK.USD.A.YTL`, `TP.DK.USD.S.YTL` ve avro karşılıkları). Kurlar iş günlerinde günde bir kez açıklanmakta, açıklanmayan günler için servis boş değer döndürmektedir. Platform bu günleri kaydetmemekte, bir tarih için kur gerektiğinde o tarihteki ya da ondan önceki son açıklanan kuru kullanmaktadır. Döviz borçları satış kuru, döviz alacakları alış kuru ile değerlenmektedir. Bu seçim, işletmenin borcunu kapatmak için döviz satın alacağı, alacağını ise TL'ye çevirirken döviz satacağı varsayımına dayanmaktadır.
- **Tüketici fiyat endeksi (TÜFE):** Raporların enflasyondan arındırılmış (reel) gösterimi için aylık genel TÜFE serisi `TP.TUKFIY2025.GENEL` (2025=100) kullanılmaktadır. TÜİK'in 2026 başında baz yılı 2025=100 olarak güncellemesiyle birlikte seri 2005 yılına kadar geriye doğru zincirlenmiş olarak yayımlanmaktadır `[doğrula: TÜİK duyurusu]`. 28 Kasım 2026'da yapılan canlı sorguda seri Ocak 2023 – Ekim 2026 aralığı için 46 aylık değer döndürmüş, Ekim 2026 endeks değeri 140,77 olarak alınmıştır.

Reel değerleme şu şekilde yapılmaktadır: *m* ayına ait bir tutar, en son TÜFE değeri açıklanmış baz ay *b* için

  reel tutar = nominal tutar × TÜFE(*b*) / TÜFE(*m*)

formülüyle baz ayın fiyatlarına taşınmaktadır. TÜFE'si henüz açıklanmamış aylar için çarpan 1 alınmakta ve bu aylar yanıtta ayrıca işaretlenmektedir. Yuvarlama tek tek işlemlerde değil, toplanmış tutarlarda bir kez yapılmaktadır. Böylece satır bazında yuvarlamanın biriktireceği kuruş hataları önlenmektedir.

Veriler bir arka plan servisiyle düzenli olarak güncellenmektedir. Kurlar saatlik olarak son beş gün için, TÜFE ise günlük olarak son dört ay için yeniden sorgulanmaktadır. Boş tabloda ilk çalıştırmada geçmiş veri toplu olarak içe aktarılmaktadır: kurlar için üç yıl, TÜFE için beş yıl. Ağ hatalarına karşı istemcide üstel bekleme süreli yeniden deneme, istek başına ve toplam zaman aşımı ile devre kesici kullanılmaktadır. Servisin JSON yerine HTML döndürdüğü durumlar (ör. bakım sayfası) hata olarak ele alınmaktadır.

### 4.1.2 Model karşılaştırması için gerçek veri

ML.NET ile Prophet'in karşılaştırılması Salas-Molina vd. (2018) tarafından yayımlanan, 54 İspanyol KOBİ'sine ait günlük net nakit akışı verisi üzerinde yapılmaktadır [6]. Türk KOBİ'lerine ait kamuya açık günlük nakit akışı verisine ulaşılamadığı için bu veri seti tercih edilmiştir (bkz. 1.5). Analizde yalnızca iş günleri kullanılmakta, çok kısa seriye sahip bir şirket dışarıda bırakılmaktadır `[doğrula: şirket sayısı ve dışlama ölçütü yöntem bölümüyle aynı olmalı]`. Net nakit akışı sıfır ve negatif değerler içerdiğinden yüzde hata ölçütleri (MAPE) kullanılmamakta, MAE, RMSE ve MASE ölçütleri tercih edilmektedir [7].

### 4.1.3 Gösterim için sentetik veri

Platformun panel, raporlama ve anomali tespiti işlevlerini göstermek için deterministik bir veri üreticisi geliştirilmiştir. Üretici, döviz yükümlülüğü bulunan kurgusal bir KOBİ'nin yaklaşık üç yıllık günlük gelir ve gider işlemlerini üretmektedir. Sıfır akışlı gün oranı, negatif gün oranı ve ay sonu yoğunlaşması gibi istatistikler 4.1.2'deki gerçek veri setinden kalibre edilmiş, veri setinde karşılığı bulunmayan parametreler varsayım olarak belgelenmiştir. Veriye bilerek yedi anomali gömülmüş ve bunların etiketleri ayrı bir dosyada saklanmıştır. Bu sayede anomali tespitinin başarımı (kesinlik ve duyarlılık) ölçülebilmektedir. Üreticinin bilinen sınırlılığı, gerçek veriye göre kuyrukların daha hafif kalmasıdır (aşırı basıklık 7'ye karşı 44).

### 4.1.4 Kullanıcı tarafından girilen planlama verileri

Tahminin belirsiz kısmı ML modelleriyle üretilirken, işletmenin önceden bildiği akışlar kullanıcı tarafından girilmektedir. Bunlar başlangıç nakit bakiyesi ve asgari nakit tamponu; maaş, kira ve kredi taksidi gibi tek seferlik ya da haftalık, aylık, yıllık tekrarlayan planlı ödeme ve tahsilatlar; gider kategorisi bazında aylık bütçeler ile müşteri ve tedarikçi faturalarıdır. Ayın 31'ine denk gelen bir tekrar o ayın son gününe, 29 Şubat'a denk gelen bir tekrar ise 28 Şubat'a kaydırılmaktadır. Faturaların vade ve tahsil tarihleri arasındaki fark, ileride müşteri bazında tahsilat gecikmesi tahmininde kullanılacaktır.

## 4.2 Sistem mimarisi

### 4.2.1 Genel görünüm

Platform tek bir ASP.NET Core API süreci, bir Angular istemci, PostgreSQL veritabanı ve Redis önbelleğinden oluşan modüler bir monolit olarak tasarlanmıştır (Şekil 4.1). Tek kişilik bir projede mikroservis mimarisinin getireceği dağıtım, ağ hatası ve servisler arası yetkilendirme yükü, sağlayacağı faydadan büyük görülmüştür. ML.NET modelleri ayrı bir servis olarak değil, API sürecinin içinde çalışacak şekilde konumlandırılmıştır. Araştırma sorusu zaten bunun mümkün olup olmadığıdır. Python ve Prophet yalnızca çevrimdışı karşılaştırma için kullanılmakta, uygulamaya bağlanmamaktadır.

`[Şekil 4.1: docs/mimari.md bölüm 1'deki sistem görünümü diyagramı]`

### 4.2.2 Katmanlı yapı

Sunucu uygulaması Clean Architecture ilkelerine göre dört projeye ayrılmıştır (Şekil 4.2). Bağımlılıklar her zaman içe doğrudur:

- **Domain:** Şirket, işlem, döviz pozisyonu, bütçe ve planlı akış gibi varlıkları ve bunlara ait iş kurallarını içerir. Hiçbir dış kütüphaneye bağlı değildir.
- **Application:** Kullanım senaryolarını (ör. "döviz pozisyonunu değerle", "bütçe kullanımını hesapla") ve dış dünyaya açılan arayüzleri tanımlar. Her istek ayrı bir komut ya da sorgu sınıfıyla temsil edilmekte, doğrulama kuralları FluentValidation ile ayrı sınıflarda yazılmaktadır.
- **Infrastructure:** Bu arayüzlerin gerçekleştirimlerini içerir: EF Core ile PostgreSQL erişimi, Redis önbelleği, EVDS istemcisi ve arka plan servisleri.
- **Api:** HTTP uç noktalarını, kimlik doğrulamayı ve SignalR hub'ını içerir.

Bu ayrımın pratik sonucu, örneğin kur kaynağının (gerçek EVDS ya da geliştirme ortamındaki simülasyon) veya ileride tahmin modelinin değiştirilmesinin yalnızca Infrastructure katmanını etkilemesidir.

`[Şekil 4.2: docs/mimari.md bölüm 2'deki katman diyagramı]`

### 4.2.3 Veri akışı ve gerçek zamanlı iletim

Kur verisinin izlediği yol şöyledir: Arka plan servisi EVDS'ten yeni kurları alır, PostgreSQL'e kaydeder ve Redis'teki güncel kur kaydını yeniler. Ardından kur gerçekten değiştiyse SignalR üzerinden bağlı tüm istemcilere bir `ratesUpdated` mesajı gönderir. Okuma isteklerinde önce Redis'e bakılmakta, bulunamazsa PostgreSQL'e gidilmektedir (cache-aside). Redis erişilemez olduğunda sistem doğrudan veritabanından okumaya devam etmektedir.

Gerçek zamanlılık, istemcinin sürekli sorgu atması yerine sunucunun değişiklik olduğunda haber vermesi (push) olarak ele alınmıştır. Kur verisi şirkete özel olmadığı için tüm bağlantılara, bütçe eşiği uyarısı gibi şirkete özel mesajlar ise yalnızca o şirketin grubuna gönderilmektedir. Bir bağlantının hangi gruba gireceği, istemcinin gönderdiği bir değere göre değil, doğrulanmış kimlik belirtecindeki şirket bilgisine göre belirlenmektedir. Mesaj gönderimindeki bir hata iş işlemini (ör. işlem kaydını) başarısız kılmamaktadır.

TCMB kurları günde bir kez açıkladığından, "gerçek zamanlı" ifadesi bu çalışmada yeni veri oluştuğunda panelin kullanıcı müdahalesi olmadan güncellenmesini ifade etmektedir (bkz. 1.5). Gösterim sırasında panelin davranışının gözlemlenebilmesi için yalnızca geliştirme ortamında çalışan bir demo modu bulunmaktadır. Bu mod simüle edilmiş kurları belirli aralıklarla küçük oranlarda değiştirmektedir. Üretim ortamında bu mod açılamamaktadır. Uçtan uca yapılan ilk ölçümde, kurun kaydedilmesinden mesajın istemciye ulaşmasına kadar geçen süre aynı makinede yaklaşık 6 ms olarak gözlenmiştir `[madde 77: daha uzun bir ölçüm serisiyle ortanca ve dağılım verilecek]`.

### 4.2.4 Güvenlik

- **Kimlik doğrulama:** Kısa ömürlü (15 dakika) JWT erişim belirteci ve yenileme belirteci kullanılmaktadır. İmza algoritması sabitlenmiş, saat kayması toleransı 30 saniyeyle sınırlandırılmıştır. SignalR bağlantısında tarayıcılar WebSocket açılışında başlık gönderemediği için belirteç yalnızca hub adreslerinde sorgu parametresinden kabul edilmekte ve kayıtlara yazılmamaktadır.
- **Yetkilendirme:** Yönetici ve görüntüleyici olmak üzere iki rol bulunmaktadır. Varsayılan politika her uç noktada oturum açılmış olmayı zorunlu kılmakta, yazma işlemleri yalnızca yöneticiye açılmaktadır.
- **Çok kiracılık:** Her sorgu, belirteçteki şirket kimliğiyle filtrelenmektedir. Başka bir şirkete ait kaydın kimliğiyle yapılan istekler, kaydın varlığını sızdırmamak için "bulunamadı" (404) olarak yanıtlanmaktadır.
- **Kötüye kullanıma karşı:** Giriş denemelerinde hesap bazlı kilit ve IP bazlı istek sınırı uygulanmaktadır. Tarih aralıkları, sayfa boyutları ve planlama tarihleri sınırlandırılarak tek bir isteğin sunucuyu meşgul etmesi engellenmektedir.
- **Gizli bilgiler:** EVDS anahtarı, JWT imza anahtarı ve bağlantı cümleleri kaynak koda ve sürüm kontrolüne girmemekte, geliştirme ortamında .NET user-secrets ile saklanmaktadır.

Geliştirme sürecinde üç ayrı güvenlik incelemesi yapılmış, bulunan sorunlar düzeltilerek her biri için otomatik test eklenmiştir `[madde 152'de özet tablo]`.

### 4.2.5 Test yaklaşımı

Domain kuralları ve doğrulama kuralları birim testleriyle, uç noktalar ise gerçek bir PostgreSQL örneği üzerinde (Testcontainers) entegrasyon testleriyle sınanmaktadır. Gerçek zamanlı iletim, test sunucusuna bağlanan gerçek bir SignalR istemcisiyle test edilmektedir. 28 Kasım 2026 itibarıyla sunucu tarafında yaklaşık 300 birim ve 270 entegrasyon testi, istemci tarafında yaklaşık 250 birim testi bulunmaktadır `[doğrula: rapor teslim tarihindeki sayılar]`. Testlerin yalnızca beklenen biçimi değil, dış servisin gerçek davranışını da yansıtması gerektiği geliştirme sırasında görülmüştür. EVDS istemcisi, birim testleri geçmesine rağmen yanlış istek yolu nedeniyle canlı serviste çalışmamış, bu hata ancak gerçek bir sorguyla fark edilmiştir. Bu nedenle dış servis istemcilerinin testlerinde canlı yanıtlardan alınmış örnekler kullanılmaktadır.

## Kaynaklar (bu bölüm için)

Numaralar Giriş bölümüyle ortaktır; birleştirmede tek kaynakçaya alınacaktır.

6. Salas-Molina, F., Rodríguez-Aguilar, J. A., Serrà, J., Guillén, M., Martin, F. J. (2018). Empirical analysis of daily cash flow time series and its implications for forecasting. *SORT*, 42(1), 73–98.
7. Hyndman, R. J., Koehler, A. B. (2006). Another look at measures of forecast accuracy. *International Journal of Forecasting*, 22(4), 679–688.
8. TCMB, *EVDS Web Servis Kullanım Kılavuzu* `[doğrula: güncel sürüm ve tarih]`.
9. TÜİK, *Tüketici Fiyat Endeksi, 2025=100 baz yılı geçişi* `[doğrula: duyuru tarihi]`.
