# 4.3 GERÇEK ZAMANLI MİMARİ (Taslak)

> Madde 78. İlk taslak; `04-veri-ve-mimari.md` bölüm 4.2.3'ün ayrıntısıdır. Numaralar rapor birleştirilirken (madde 159) kesinleşecek.
> Tablo numarası birleştirmede verilecek.

## 4.3.1 Gereksinim ve yöntem seçimi

Yönetici panelinde iki tür bilginin, kullanıcı sayfayı yenilemeden ekrana gelmesi istenmektedir: döviz kurundaki değişiklik ve bir gider bütçesinin eşik değerine ulaşması. İlki tüm kullanıcıları ilgilendirir ve seyrek değişir. İkincisi yalnızca bir şirketi ilgilendirir ve ne zaman oluşacağı önceden bilinemez.

Bu gereksinim için üç yaklaşım değerlendirilmiştir:

| Yaklaşım | Çalışma biçimi | Bu projedeki değerlendirme |
|---|---|---|
| Düzenli sorgulama (polling) | İstemci belirli aralıklarla sorar | Kur günde bir kez değiştiği için isteklerin neredeyse tamamı boşa gider; gecikme sorgu aralığı kadardır |
| Server-Sent Events | Sunucudan istemciye tek yönlü akış | İletişim yönü yeterlidir; ancak gruplama ve yeniden bağlanma mantığının ayrıca yazılması gerekir |
| SignalR | Uygun taşıma yöntemini seçen, hub ve grup kavramı sunan kütüphane | **Seçilen yöntem** |

SignalR, ASP.NET Core ile birlikte gelmektedir. Bu nedenle sunucu tarafında ek paket gerektirmemekte ve çalışmanın .NET ekosisteminde kalma amacına uymaktadır. Kütüphane sırasıyla WebSocket, Server-Sent Events ve uzun sorgulama (long polling) yöntemlerini destekler, sunucu ile istemcinin olanaklarına göre uygun olanı kendisi seçer [10].

## 4.3.2 Bileşenler

Hub (`/hubs/finance`) yalnızca sunucudan istemciye mesaj gönderir. İstemcinin çağırabileceği hiçbir metot tanımlanmamıştır. Veri değiştiren bütün istekler, doğrulama ve yetki kurallarının bulunduğu HTTP uç noktalarından geçmektedir. Böylece ikinci bir giriş noktasının ayrıca güvenceye alınması gerekmemektedir.

İş kurallarını içeren Application katmanı SignalR'ı tanımaz. Bu katmanda yalnızca `IRealtimeNotifier` arayüzü bulunur, SignalR'a bağlı gerçekleştirim ise Api katmanındadır. İletim teknolojisi değiştirilmek istenirse iş kurallarına dokunulmayacaktır.

| Mesaj | Ne zaman gönderilir | Kime gönderilir | İçerik |
|---|---|---|---|
| `ratesUpdated` | Kayıtlı güncel kur gerçekten değiştiğinde | Tüm bağlantılar | Yayın zamanı, güncel kurlar |
| `budgetThresholdCrossed` | Yeni bir gider işlemi, ayın bütçesinde %80 veya %100 sınırını geçtiğinde | İşlemin ait olduğu şirketin grubu | Yayın zamanı, kategori, ay, eşik, bütçe, harcanan tutar, kullanım oranı |

## 4.3.3 Kur güncellemesinin akışı

```mermaid
sequenceDiagram
    participant Job as Arka plan servisi
    participant Evds as TCMB EVDS
    participant Pg as PostgreSQL
    participant R as Redis
    participant Hub as SignalR hub
    participant Web as Angular paneli
    participant Api as HTTP API

    Job->>Pg: önceki güncel kurları oku
    Job->>Evds: son günlerin kurlarını iste
    Evds-->>Job: kurlar
    Job->>Pg: yeni kurları kaydet
    Job->>R: güncel kur kaydını yenile
    alt kur değiştiyse
        Job->>Hub: ratesUpdated
        Hub-->>Web: tüm bağlantılara
        Web->>Web: kur kartlarını yerinde güncelle
        Web->>Api: döviz pozisyonunu yeniden iste
    else değişmediyse
        Job->>Job: mesaj gönderme
    end
```

`[Şekil 4.3: Kur güncellemesinin panele ulaşması]`

Bu akışta iki tasarım kararı öne çıkmaktadır:

- **Sıralama:** Mesaj, veritabanı ve önbellek güncellendikten sonra gönderilir. Mesaj önce gönderilseydi, mesajı alıp hemen sorgu yapan istemci eski kuru görebilirdi.
- **Değişiklik denetimi:** Servis saatte bir çalışır, TCMB ise kurları iş günlerinde bir kez açıklar. Yenileme öncesi ve sonrası kurlar karşılaştırılır, fark yoksa mesaj gönderilmez.

İstemci tarafında kur kartları mesajın içeriğiyle, yeni bir istek yapılmadan güncellenir. Döviz pozisyonunun TL karşılığı gibi hesaplanmış değerler ise sunucudan yeniden istenir. Böylece değerleme kuralı (borçta satış, alacakta alış kuru) yalnızca sunucuda bulunur, iki ayrı yerde farklılaşma riski oluşmaz.

## 4.3.4 Bütçe eşiği uyarısı

Bir gider işlemi kaydedildiğinde ilgili kategorinin o aya ait toplam harcaması hesaplanır. İşlemden önceki toplam eşiğin altında, sonraki toplam eşikte veya üzerindeyse uyarı gönderilir:

  önceki harcama < bütçe × eşik ≤ sonraki harcama,  eşik ∈ {0,80; 1,00}

Bu koşul uyarının her işlemde değil, yalnızca sınırın geçildiği işlemde gönderilmesini sağlar. Tek bir işlem iki eşiği birden geçerse yalnızca %100 uyarısı iletilir. Karşılaştırma yuvarlanmış oranla değil tam tutarlarla yapılır; aksi hâlde %79,996'lık bir kullanım yuvarlanarak erken uyarı üretebilirdi. Harcama tanımı bütçe ekranıyla ortaktır, bu nedenle uyarıdaki tutar ile ekrandaki tutar aynı kurala dayanır.

Uyarı hangi ekran açık olursa olsun kısa süreli bir bildirim olarak gösterilir. İlgili ayın bütçe ekranı açıksa oradaki değerler de yenilenir.

## 4.3.5 Güvenlik

- **Kimlik doğrulama:** Hub'a yalnızca geçerli erişim belirteciyle bağlanılabilir. Tarayıcılar WebSocket bağlantısında özel başlık gönderemediğinden belirteç sorgu parametresiyle iletilir [11]. Sunucu bu yöntemi yalnızca `/hubs` ile başlayan adreslerde kabul eder.
- **Belirtecin kayıtlara düşmemesi:** Sorgu parametresindeki belirtecin sunucu kayıtlarına yazılması bilinen bir risktir. İstek kayıtlarında yalnızca adresin yolu tutulmaktadır. Bir otomatik test, belirtecin kayıtlarda yer almadığını denetlemektedir.
- **Şirket yalıtımı:** Bağlantının gireceği grup, doğrulanmış belirteçteki şirket kimliğinden belirlenir. İstemci grup seçemez. Belirtecinde geçerli şirket bilgisi bulunmayan bağlantı kapatılır.

## 4.3.6 Hata durumları

**Bildirim gönderilemezse** hata kayda geçirilir, ancak iş işlemi başarılı sayılır. Veri zaten kaydedilmiştir; bir bildirimin iletilememesi, kullanıcının işlem kaydını geçersiz kılmamalıdır.

**Bağlantı koparsa** istemci hemen, ardından 2, 5, 10 ve 30 saniye sonra, sonrasında her 30 saniyede bir yeniden dener ve denemeyi bırakmaz. SignalR'ın otomatik yeniden bağlanma özelliği ilk bağlantı kurulamadığında devreye girmediği için ilk bağlantıya ayrı bir deneme döngüsü eklenmiştir. Her denemeden önce erişim belirtecinin süresi denetlenir, bitmek üzereyse yenilenir.

**Kopukluk sırasında gönderilen mesajlar** kaybolur, sunucu bunları saklamaz. Bu nedenle özet, kur, döviz pozisyonu ve bütçe ekranları yeniden bağlanıldığında verilerini bir kez sunucudan ister. Bağlantının durumu panelde yalnızca renkle değil, simge ve yazıyla gösterilir.

## 4.3.7 Gösterim modu

TCMB kurları günde bir kez değiştiğinden canlı güncelleme bir sunum sırasında kendiliğinden gözlenemez. Bu nedenle geliştirme ortamında, simüle edilmiş kurları varsayılan olarak 15 saniyede bir değiştiren bir servis bulunmaktadır. Her adım en fazla ±%0,3'tür ve kur başlangıç değerinden ±%2'den fazla uzaklaşamaz. Servis yalnızca simülasyon kaynağından gelen satırları değiştirir, gerçek TCMB kayıtlarına dokunmaz. Geliştirme dışındaki ortamlarda bu ayar açılırsa uygulama başlamayı reddeder.

## 4.3.8 Gecikme ölçümü

Gecikme iki parça hâlinde ölçülmektedir:

1. **Sunucu içi:** Kur kaydının ve önbelleğin tamamlanmasından mesajın SignalR'a teslimine kadar geçen süre (sunucu kaydı).
2. **İletim:** Mesaja yazılan yayın zamanından tarayıcının mesajı aldığı ana kadar geçen süre. Panel son değeri ve son 20 mesajın ortancasını gösterir.

29 Aralık 2026'da, saniyede bir kur mesajı üretilerek art arda 100 mesaj ölçülmüştür. Mesajların tamamı istemciye ulaşmıştır.

**Tablo 4.x: Gerçek zamanlı iletim gecikmesi (n = 100, ms)**

| Ölçüm | En küçük | Ortanca | Ortalama | 95. yüzdelik | En büyük |
|---|---|---|---|---|---|
| Sunucu içi | 0,0 | 0,0 | 0,09 | 0,1 | 4,3 |
| İletim | −1 | 0 | −0,04 | 1 | 5 |

*Koşullar:* sunucu ve istemci aynı bilgisayarda (Intel Core i5-13500H, 15,6 GB bellek, Windows 11), tek WebSocket bağlantısı, Release derlemesi, simüle edilmiş kurlar, geçici PostgreSQL ve Redis. İstemci olarak tarayıcı yerine, panelin kullandığı SignalR paketi ve aynı gecikme formülüyle çalışan bir Node.js programı kullanılmıştır.

İletim süresindeki negatif değerler fiziksel olarak mümkün değildir. Yayın zamanı ve istemci saati milisaniye çözünürlüğünde olduğundan ve iki süreç saati ayrı ayrı okuduğundan, yaklaşık 1 ms'lik farklar ölçüm hatası düzeyindedir. Bu nedenle sonuç "0 ms" olarak değil, **100 mesajın 99'unda gecikmenin ölçüm çözünürlüğü düzeyinde (yaklaşık 1 ms) kaldığı** biçiminde yorumlanmalıdır. En büyük değerler bağlantının ilk mesajlarında görülmüştür; olası neden, kodun ilk çalıştırılmasındaki derleme ve hazırlık maliyetidir.

Ölçüm ağ gecikmesini, çok sayıda eşzamanlı bağlantıyı ve panelin ekranı yeniden çizme süresini kapsamamaktadır.

İletim ölçümü sunucu ile tarayıcının saatlerini karşılaştırdığı için yalnızca ikisi aynı makinede çalışırken güvenilirdir. Farklı makinelerde saat farkı doğrudan sonuca yansır. Ayrıca ölçüm, TCMB'nin kuru yayımlaması ile servisin bunu fark etmesi arasındaki süreyi kapsamaz. Bu süre, saatlik sorgu aralığı nedeniyle bir saate kadar çıkabilir ve uçtan uca gecikmenin asıl belirleyicisidir.

## 4.3.9 Doğrulama

Gerçek zamanlı iletim, test sunucusuna bağlanan gerçek bir SignalR istemcisiyle sınanmaktadır. Entegrasyon testleri şu davranışları kapsamaktadır:

- Belirteçsiz veya geçersiz belirteçle bağlantının reddedilmesi,
- Sorgu parametresindeki belirtecin hub dışındaki adreslerde kabul edilmemesi ve kayıtlara yazılmaması,
- Bir şirketin uyarısının başka bir şirkete ulaşmaması,
- %80 ve %100 eşiklerinin doğru sırayla, ikisi birden geçildiğinde yalnızca %100'ün iletilmesi,
- Kur değişmediğinde mesaj gönderilmemesi,
- Bildirim hatasının işlem kaydını ve kur yenilemeyi bozmaması.

Yeniden bağlanma ve ekran güncelleme davranışları istemci tarafında birim testleriyle, sahte bir bağlantı nesnesi üzerinden sınanmaktadır.

## 4.3.10 Sınırlılıklar

- **Tek sunucu:** Her SignalR sunucusu yalnızca kendi bağlantılarını bilir. Uygulama birden çok sunucuda çalıştırılırsa mesajların tüm istemcilere ulaşması için Redis backplane gibi bir ara katman gerekir [12]. Redis hâlihazırda önbellek olarak kullanılmakta, bu amaçla yapılandırılmamaktadır.
- **Açık bağlantı ve belirteç süresi:** SignalR varsayılan olarak, belirtecin süresi dolsa da açık bağlantıyı sürdürür [11]. Yetkisi kaldırılan bir kullanıcı, bağlantısı kapanana kadar şirketinin bildirimlerini almaya devam edebilir. `CloseOnAuthenticationExpiration` seçeneği bu süreyi sınırlayabilir.
- **Eşzamanlı işlemler:** Aynı kategoriye aynı anda kaydedilen iki işlem, birbirlerini "önceki harcama" içinde sayabilir. Bu durumda eşik uyarısı iki kez gönderilebilir veya hiç gönderilmeyebilir. Bütçe ekranındaki değerler bundan etkilenmez.
- **Kalıcı bildirim yoktur:** Uyarı, o anda bağlı olmayan kullanıcıya sonradan iletilmez.

## Kaynaklar (bu bölüm için)

Numaralar önceki bölümlerle ortaktır; birleştirmede tek kaynakçaya alınacaktır.

10. Microsoft, *Overview of ASP.NET Core SignalR*. https://learn.microsoft.com/aspnet/core/signalr/introduction (erişim: 29.12.2026).
11. Microsoft, *SignalR authentication and authorization*. https://learn.microsoft.com/aspnet/core/signalr/authn-and-authz (erişim: 29.12.2026).
12. Microsoft, *ASP.NET Core SignalR production hosting and scaling*. https://learn.microsoft.com/aspnet/core/signalr/scale (erişim: 29.12.2026).
