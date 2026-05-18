# 🏰 Bannerlord Coop Mod — Kapsamlı Tasarım & Yol Haritası Dökümanı

> Mount & Blade II: Bannerlord için Ghost AI tabanlı kooperatif mod tasarım dökümanı.  
> Hedef: Bannerlord'un tüm özelliklerini (kampanya, diplomasi, evlilik, ekonomi, savaş vb.) iki oyuncuya taşımak.

---

## 📋 İçindekiler

1. [Mimari Genel Bakış](#mimari-genel-bakış)
2. [Ghost AI Sistemi](#ghost-ai-sistemi)
3. [Bağlantı & Başlatma Sistemi](#bağlantı--başlatma-sistemi)
4. [Karakter Oluşturma & İlk Katılım](#karakter-oluşturma--ilk-katılım)
5. [Dünya Haritası Coop](#dünya-haritası-coop)
6. [Savaş Sistemi Coop](#savaş-sistemi-coop)
7. [Diplomasi Sistemi](#diplomasi-sistemi)
8. [Evlilik & Aile Sistemi](#evlilik--aile-sistemi)
9. [Klan & Fraksiyon Yönetimi](#klan--fraksiyon-yönetimi)
10. [Ekonomi & Ticaret](#ekonomi--ticaret)
11. [Şehir & Kale Yönetimi](#şehir--kale-yönetimi)
12. [Lord & Vasal Sistemi](#lord--vasal-sistemi)
13. [Karakter Gelişimi & Beceriler](#karakter-gelişimi--beceriler)
14. [Ordu & Birlik Sistemi](#ordu--birlik-sistemi)
15. [Görev Sistemi](#görev-sistemi)
16. [Senkronizasyon Altyapısı](#senkronizasyon-altyapısı)
17. [Yol Haritası](#yol-haritası)
18. [Teknik Zorluklar & Çözüm Önerileri](#teknik-zorluklar--çözüm-önerileri)

---

## 🏗️ Mimari Genel Bakış

### Temel Yaklaşım: Host-Client (P2P)

```
[HOST]                          [CLIENT]
 Oyunu yükler                    Ana menüde bekler
 coop.start_local_server         coop.connect_to <ip> <port>
       │                                │
       ▼                                ▼
 Bağlantı isteğini alır  ◄─────  Bağlantı paketi gönderir
 coop.accept ile onaylar
       │
       ▼
 Kayıt dosyası yüklü     ◄─────  Client'ın save'e ilk katılımı?
 oyun devam eder                  → Karakter oluşturma ekranı
```

### Sunucu Modeli

- **Host makine** hem oyuncu hem sunucu görevini üstlenir (listen server)
- Tüm oyun durumu (world state) host tarafında yetkilidir (authoritative)
- Client, kendi aksiyonlarını host'a gönderir; host uygular ve sonucu geri yayar
- Harici bir dedicated server gerektirmez
- İki oyuncu modeli: **Host** ve **Client** (2 kişilik coop hedefleniyor, genişletme opsiyonel)

---

## 👻 Ghost AI Sistemi

Ghost AI bu modun en kritik özelliğidir. Her oyuncu, karşı oyuncunun bulunduğu dünyada o oyuncunun davranış kalıplarını taklit eden bir yapay zeka tarafından temsil edilir.

### Konsept

```
HOST TARAFINDA:
  ┌────────────────────────────────┐
  │  Host Dünyası                  │
  │  [HOST oyuncu karakteri]       │
  │  [CLIENT'ın Ghost AI'ı] ◄──── Client'ın son bilinen durumu
  └────────────────────────────────┘

CLIENT TARAFINDA:
  ┌────────────────────────────────┐
  │  Client Dünyası                │
  │  [CLIENT oyuncu karakteri]     │
  │  [HOST'un Ghost AI'ı]  ◄───── Host'un son bilinen durumu
  └────────────────────────────────┘
```

### Ghost AI'ın Davranış Katmanları

#### 1. Hareket & Navigasyon
- Ghost, gerçek oyuncunun dünya haritasındaki koordinatlarını gerçek zamanlı olarak alır
- Gerçek oyuncu hareket emri verdiğinde Ghost aynı hedefe doğru yürür
- Gerçek oyuncu durursa Ghost da durur
- Ağ gecikmesi varsa Ghost interpolasyon ile yumuşak hareket eder
- Gerçek oyuncu bir kasabaya girerse Ghost o kasabanın kapısında bekler

#### 2. Ordu Yönetimi
- Ghost, gerçek oyuncunun ordusunun bir kopyasını taşır (mirror army)
- Birlik kompozisyonu (süvari, piyade, okçu oranları) gerçek oyuncudan kopyalanır
- Birlik sayısı gerçek oyuncuyla eşdeğer tutulur (simüle amaçlı)
- Ghost'un ordusu düşmanla karşılaştığında otomatik muharebe kararı alır

#### 3. Savaş Davranışı
- Ghost, gerçek oyuncunun tercih ettiği savaş tarzını öğrenir:
  - Agresif mi yoksa savunmacı mı?
  - Hangi tür birlikleri önce kullanıyor?
  - Süvariyle mi flanklıyor yoksa okçularla mı başlıyor?
- Bu verilerden bir **Davranış Profili** oluşturulur ve Ghost bu profile göre hareket eder
- Ghost savaşa girdiğinde sonuç otomatik simüle edilir (savaş alanına girilmez)

#### 4. Diplomasi Davranışı
- Ghost, gerçek oyuncunun fraksiyon ilişkilerini yansıtır
- Gerçek oyuncu barış istemişse Ghost düşman lordlarla savaşmaz
- Gerçek oyuncu müttefik bir fraksiyonla ittifaktaysa Ghost o fraksiyona saldırmaz

#### 5. Ekonomi Davranışı
- Ghost'un "hayali" bir altın deposu vardır (gerçek oyuncunun altını baz alınır)
- Ghost kasabalara girdiğinde market fiyatlarını etkilemez (ghost ekonomisi ayrıdır)
- Gerçek oyuncu bir mülk satın aldığında Ghost'un kaydı güncellenir

#### 6. Senkronizasyon Frekansı
| Veri Türü | Güncelleme Sıklığı |
|---|---|
| Koordinat / Hareket | Her 200ms |
| Ordu kompozisyonu | Her değişimde (event-driven) |
| Altın / Envanter | Her değişimde |
| Diplomatik ilişkiler | Her değişimde |
| Beceri seviyeleri | Her 10 saniyede |
| Aile / klan durumu | Her değişimde |

### Ghost Görsel Temsili
- Ghost dünya haritasında yarı saydam bir karakter olarak görünür
- Üzerinde oyuncu adı ve bayrak simgesi bulunur
- Gerçek karakter ile aynı ekipman görünümünü taşır (kozmetik senkronizasyon)
- Ghost'a tıklanıldığında gerçek oyuncunun durum özeti açılır:
  - Konum, ordu büyüklüğü, altın, aktif görev

---

## 🖥️ Bağlantı & Başlatma Sistemi

### Host Tarafı Komutları

```bash
# Oyun yüklendikten sonra konsola yazılır:
coop.start_local_server [port]

# Örnek:
coop.start_local_server 7210

# Çıktı:
> [COOP] Sunucu başlatıldı. Port: 7210
> [COOP] Bağlantı bekleniyor...
```

```bash
# Gelen bağlantı isteğini kabul etmek için:
coop.accept

# Birden fazla bekleyen istek varsa:
coop.accept [oyuncu_adı]

# İsteği reddetmek için:
coop.reject
```

```bash
# Bağlı oyuncuyu atmak için:
coop.kick [oyuncu_adı]

# Sunucuyu kapatmak için:
coop.stop_server

# Bağlı oyuncuları listelemek için:
coop.list
```

### Client Tarafı Komutları

```bash
# Ana menüden konsola yazılır (oyun yüklü olmak zorunda değil):
coop.connect_to [ip] [port]

# Örnek:
coop.connect_to 192.168.1.105 7210

# Çıktı:
> [COOP] Bağlantı isteği gönderildi...
> [COOP] Host onayı bekleniyor...
> [COOP] Bağlantı kuruldu! Kayıt dosyası kontrol ediliyor...
```

```bash
# Bağlantıyı kesmek için:
coop.disconnect

# Bağlantı durumunu görmek için:
coop.status
```

### Bağlantı Akışı (Detaylı)

```
1. HOST: coop.start_local_server 7210
         └─► TCP listener başlar, handshake şifrelemesi hazırlanır

2. CLIENT: coop.connect_to 192.168.1.105 7210
           └─► TCP bağlantı paketi gönderilir
               Paket içeriği: { oyuncu_adı, mod_versiyonu, oyun_versiyonu }

3. HOST: "[COOP] Bağlantı isteği: PlayerName — coop.accept / coop.reject"
         coop.accept
         └─► Onay paketi gönderilir
             Paket içeriği: { save_id, world_date, mevcut_karakter_var_mı }

4. CLIENT: Onay paketi alınır
           ├─► Eğer bu save'e ilk kez katılıyorsa:
           │     → Karakter oluşturma ekranı açılır
           └─► Eğer daha önce katıldıysa:
                 → Doğrudan yükleme ekranı açılır

5. Yükleme tamamlandığında:
   HOST: Client'ın Ghost AI'ı spawn edilir (host koordinatlarının yakınında)
   CLIENT: Host'un Ghost AI'ı spawn edilir (client koordinatlarının yanında)
```

### Ağ Güvenliği & Bütünlük
- Mod versiyonu uyumsuzluğunda bağlantı reddedilir, hata mesajı gösterilir
- Oyun versiyonu uyumsuzluğunda uyarı verilir ama bağlantıya izin verilebilir (opsiyonel)
- Paket bütünlüğü için basit checksum doğrulaması
- Bant dışı (out-of-order) paketler sıralanır veya atılır

---

## 🧑 Karakter Oluşturma & İlk Katılım

### İlk Katılım Akışı

```
CLIENT, save'e ilk kez katılıyor:

1. Siyah ekran → "Bir kahraman dünyaya adım atıyor..." yazısı
2. Normal Bannerlord karakter oluşturma ekranı açılır:
   - Kökeni seçme (Vlandian, Battanian, Khuzait vb.)
   - Çocukluk / gençlik / yetişkinlik seçimleri
   - Görünüm editörü
   - İsim belirleme
3. "Oyunu Başlat" butonuna basılır
4. HOST tarafında bildirim: "[COOP] PlayerName karakterini oluşturdu ve dünyaya katıldı!"
5. CLIENT'ın karakteri HOST'un ordusunun yakınında, haritada güvenli bir noktada spawn edilir
6. HOST tarafında CLIENT'ın Ghost AI'ı, HOST'un yanında belirir
7. CLIENT tarafında HOST'un Ghost AI'ı, CLIENT'ın yanında belirir
```

### Spawn Konumu Mantığı

```
HOST konumu: (X_h, Y_h)
CLIENT spawn: (X_h + küçük_offset, Y_h + küçük_offset)
  └─► Offset hesaplanırken:
      - Spawn noktasının düşman bölgesi olmadığı kontrol edilir
      - Yakın köy veya yol tercih edilir
      - Deniz veya dağ içine spawn olmaz

HOST tarafında CLIENT Ghost spawn: (X_h + ghost_offset, Y_h)
CLIENT tarafında HOST Ghost spawn: (X_c + ghost_offset, Y_c)
```

### Başlangıç Koşulları
- Client karakteri, save'in mevcut tarihinde başlar (aynı dünya zamanı)
- Client başlangıçta küçük bir ordu ile gelir (Sandbox başlangıcı gibi)
- Client'ın klanı otomatik oluşturulur (Tier 0, bağımsız)
- İlişki değerleri sıfırdan başlar (host'un ilişkilerinden bağımsız)
- Client isterse host'un klanına katılabilir (bkz. Klan Sistemi)

---

## 🗺️ Dünya Haritası Coop

### Eş Zamanlı Hareket
- Her iki oyuncu dünya haritasında bağımsız olarak hareket eder
- Zaman akışı host tarafından kontrol edilir (authoritative time)
- Bir oyuncu menü açarsa zaman yavaşlar ama durmaz (single-player gibi değil)
- Bir oyuncu uyku/kamp moduna girerse diğeri etkilenmez

### Zaman Yönetimi
```
Zaman Durumu         HOST Etkisi              CLIENT Etkisi
─────────────────────────────────────────────────────────
Normal akış          Normal                   Normal
HOST menüde          %50 yavaş               Normal
CLIENT menüde        Normal                   %50 yavaş
İkisi de menüde      %50 yavaş               %50 yavaş
HOST savaşta         Savaş ekranı            Ghost AI devreye girer
CLIENT savaşta       Ghost AI devreye girer  Savaş ekranı
```

### Ortak Harita Olayları
- Fraksiyon savaş ilanları her iki oyuncuya bildirilir
- Kuşatmalar, yağmalar, turnuvalar her iki oyuncuda görünür
- Mevsim ve hava koşulları senkronize edilir
- Günlük olaylar (lord ölümleri, evlilikler, doğumlar vb.) her ikisine iletilir

### Harita Bildirimleri
```
[COOP] ⚔️  PlayerName savaşa girdi: Sturgian Ordu vs. Battanian Klanı
[COOP] 🏰  PlayerName Epicrotea'yı kuşatıyor
[COOP] 💀  PlayerName esir düştü! Kurtarmak ister misin? (coop.rescue)
[COOP] 💰  PlayerName yeni bir mülk satın aldı: Marunath Kalesi
[COOP] 🤝  PlayerName bir ittifak kurdu: Vlandia ile
```

---

## ⚔️ Savaş Sistemi Coop

### Aynı Savaşa Katılım

İki oyuncu aynı savaş alanındaysa:

```
HOST savaşa giriyor:
  └─► CLIENT'a bildirim: "[COOP] HOST bir savaşa giriyor. Katılmak ister misin? [E/H]"
      ├─► CLIENT "E" derse:
      │     - CLIENT savaş ekranına geçer
      │     - Her iki oyuncu aynı savaş sahnesinde görünür
      │     - HOST 1. orduyu, CLIENT 2. orduyu komuta eder
      └─► CLIENT "H" derse:
            - HOST normal savaşa girer
            - CLIENT'ın Ghost AI otomatik olarak HOST tarafında savaşır
```

### Birlikte Savaş Mekaniği
- Her oyuncu kendi birliklerini bağımsız olarak komuta eder
- Muharebe emirleri (ileri, geri çekil, flanklama) birbirinden bağımsız
- Konuşma balonlarıyla anlık koordinasyon mesajları
- Savaş sonunda kayıplar her oyuncunun kendi ordusundan düşülür
- Ganimet savaşa katılan her oyuncuya ayrı ayrı hesaplanır

### Savaş Türleri & Coop Davranışı

| Savaş Türü | Coop Davranışı |
|---|---|
| Açık alan muharebesi | İkisi de katılabilir, yan yana savaşır |
| Kuşatma (saldırı) | İkisi de katılır, farklı kapı/kule grupları alabilir |
| Kuşatma (savunma) | İkisi de katılır, farklı duvar segmentleri savunur |
| Haydut baskını | İkisi de katılabilir |
| Turnuva | Bireysel (karşı karşıya da gelebilirler) |
| Arena | Bireysel veya takım olarak |
| Düello | Oyuncular birbirine meydan okuyabilir |

### Esir Sistemi
- Bir oyuncu savaşı kaybedip esir düşerse diğerine bildirim gelir
- Kurtarma seçeneği: `coop.rescue` komutuyla kurtarma görevi başlatılabilir
- Fidye ödeme seçeneği: host, client'ı (veya tersi) fidye ödeyerek kurtarabilir
- Esirlik süresince Ghost AI o oyuncuyu temsil etmeye devam eder

---

## 🤝 Diplomasi Sistemi

### Bağımsız Diplomatik İlişkiler
- Her oyuncunun fraksiyonlarla ilişki puanları tamamen bağımsızdır
- Bir oyuncunun barış yapması diğerini etkilemez
- Bir oyuncunun savaş ilan etmesi diğer oyuncuya bildirilir ama onu bağlamaz

### Ortak Klanda Diplomasi (İki Oyuncu Aynı Klandardaysa)
- Diplomatik kararlar için **oy sistemi**:
  ```
  Savaş ilanı:   Host ve Client'ın onayı gerekir (veya klan lideri karar verir)
  Barış teklifi: İkisinden biri teklif eder, diğeri onaylar/reddeder
  İttifak:       İkisinden biri teklif eder, diğeri onaylar/reddeder
  ```
- Klan lideri (host veya seçilen oyuncu) son kararı verebilir
- Demokratik mod: her iki oyuncunun onayı zorunlu (ayar ile değiştirilebilir)

### Diplomatik Eylemler & Coop Uyumu

| Diplomatik Eylem | Coop Davranışı |
|---|---|
| Savaş ilanı | Bireysel (klan ortak değilse) / ortak onay (ortak klansa) |
| Barış teklifi | Bireysel veya ortak |
| İttifak kurma | Bireysel veya ortak |
| Haraç talep etme | Bireysel |
| Esir serbest bırakma | Bireysel |
| Lord devşirme | Bireysel |
| Fraksiyon liderliği seçimi | Her iki oyuncu oy kullanabilir |

### Diplomatik Bildirimler
```
[COOP] 🏴  PlayerName, Sturgia'ya savaş ilan etti!
[COOP] 🕊️  PlayerName, Khuzait ile barış görüşmesi başlattı. Onaylıyor musun? [E/H]
[COOP] 🤝  PlayerName, Vlandia ile ittifak kurdu.
[COOP] 👑  Fraksiyon liderlik seçimi başladı. Oyunu kullanmak ister misin?
```

---

## 💍 Evlilik & Aile Sistemi

### Bireysel Evlilik
- Her oyuncunun evlilik süreci tamamen bağımsızdır
- Bir oyuncu evlendiğinde diğerine bildirim gelir: `[COOP] 💍 PlayerName, Rhagaea ile evlendi!`
- Çocuklar her oyuncunun kendi hanesinde büyür

### Çapraz Evlilik (İki Oyuncu Birbirleriyle veya Aileler Arasında)
- Oyuncu A'nın çocuğu ile oyuncu B'nin çocuğu evlenebilir
- Bu siyasi bir ittifak sağlar ve her iki klana ilişki bonusu verir
- Düğün töreni için özel bir sahne tetiklenir (opsiyonel)

### Aile & Hane Senkronizasyonu
- Eşler, çocuklar ve kardeşler gerçek zamanlı senkronize edilir
- Bir oyuncunun aile üyesi öldüğünde diğeri bildirim alır
- Çocukların büyüme süreci (companion olma) her iki oyuncuya görünür

### Aile Ağacı Görüntüleme
- Coop panelinde her iki oyuncunun aile ağacı yan yana görülebilir
- Hangi evlilikler diplomatik bağ oluşturmuş görünür

---

## 👑 Klan & Fraksiyon Yönetimi

### İki Farklı Mod: Ayrı Klanlar / Ortak Klan

#### Mod 1: Ayrı Klanlar (Varsayılan)
- Her oyuncu kendi klanını yönetir
- İlişki puanları birbirinden bağımsız
- Aynı fraksiyonda vasal olabilirler
- Birbirlerine rakip de olabilirler (PvP seçeneği açıksa)

#### Mod 2: Ortak Klan
- İki oyuncu aynı klana üye olur
- Klan lideri: host (veya oylama ile belirlenir)
- Klan kaynaklarına (altın havuzu, mülkler) her iki oyuncu erişebilir
- Klan karar alma: lider kararlar verir, üye öneri sunar
- Klan üyesi olarak diğer oyuncu companion gibi görünür ama tam kontrol kendisindedir

### Fraksiyon İçi Politika
- Meclis oylamalarına her iki oyuncu katılabilir
- Kral seçimi: her iki oyuncu oy hakkı kullanır
- Yasa önerileri: ortak klansa birlikte sunar, ayrı klansa bağımsız

### Klan Tier İlerlemesi
- Her oyuncunun klan renomi (renown) bağımsız birikir
- Ortak klansa renomi havuzlanır ve her iki oyuncunun katkısı eklenir

---

## 💰 Ekonomi & Ticaret

### Bağımsız Ekonomi
- Her oyuncunun altını, envanteri ve ticaret ağı tamamen bağımsızdır
- Market fiyatları tek bir dünya ekonomisinden beslenir (her ikisi de etkiler)
- Bir oyuncu bir malı yığınla satın alırsa fiyat artar, diğeri de bu fiyat değişimini görür

### Oyuncular Arası Ticaret
```
HOST: coop.trade — Ticaret paneli açılır
CLIENT: coop.trade — Aynı panel açılır (karşılıklı)

Panel içeriği:
  [HOST ENVANTERİ]        [CLIENT ENVANTERİ]
  ────────────────        ────────────────
  Kılıç x1               Ok x50
  İpek x10               Altın: 5000 ⬆
  Altın: 12000

Drag & drop ile takas yapılır.
Her iki taraf onaylarsa takas gerçekleşir.
```

### Ortak Hazine (Opsiyonel)
- Ayarlardan "Ortak Klan Hazinesi" aktif edilebilir
- Her iki oyuncunun altını birleştirilir
- Harcamalar herkese bildirilir: `[COOP] 💸 PlayerName, ortak hazineden 5000 altın harcadı: Süvari birliği`

### Mülkiyet
- Köy, kasaba, kale mülkleri bireysel sahibinde kalır
- Ortak klansa mülkler klana ait sayılır, her ikisi de yönetim yetkisine sahip olur

---

## 🏰 Şehir & Kale Yönetimi

### Mülk Yönetim Paneli Paylaşımı
- Ortak klansa her iki oyuncu da mülk yönetim panelini açabilir
- Yapı inşaatı başlatma, garnizon takviyesi, vergi ayarı paylaşımlı
- Çakışma önleme: Aynı anda iki oyuncu aynı ayarı değiştirmeye çalışırsa uyarı verilir

### Vali (Governor) Ataması
- Bir oyuncu diğerini vali olarak atayabilir (ortak klansa)
- Vali, o mülk için bonus almaya başlar

### Kuşatma Koordinasyonu
```
HOST bir kaleyi kuşatıyor:
├─► CLIENT katılırsa:
│     - İki oyuncu saldırı planı belirleyebilir (harita üzerinde işaret)
│     - HOST ana kapıyı, CLIENT doğu duvarını hedefleyebilir
│     - Mühendislik ekipmanı (mancınık, kule) paylaşılır
└─► CLIENT katılmazsa:
      - Ghost AI HOST adına kuşatmaya katılır
```

---

## 🗡️ Lord & Vasal Sistemi

### Vasal İlişkileri
- İki oyuncu aynı fraksiyonda vasal olabilir
- Bir oyuncu kral/lider olursa diğerini vasal olarak atayabilir
- Vasal olan oyuncu ordu toplaması, mülk yönetimi haklarını korur

### Lider Değişimi
- Klan liderliği oyuncular arasında devredilebilir: `coop.transfer_leadership`
- Geçici liderlik: Host bağlantısı kesilirse Client geçici lider olur

### İhraç & Ceza
- Bir oyuncu klandan veya fraksiyondan ihraç edilirse oyunun standart kuralları uygulanır
- Diğer oyuncuya bildirim gönderilir

---

## 📈 Karakter Gelişimi & Beceriler

### Bağımsız Beceri Sistemi
- Her oyuncunun beceri puanları (Tek El, İki El, Atlı, Okçuluk, Atletizm, Strateji, vb.) tamamen bağımsızdır
- Deneyim kazanma gerçek eylemlerden gelir (aynı savaşa katılsalar da ayrı hesaplanır)
- Odaklanma puanları (focus points) bireysel

### Etki Alanı (Perk) Senkronizasyonu
- Bir oyuncunun kazandığı perk diğerini etkilemez
- Ancak ortak savaşta "lider bonusları" grup üyelerine uygulanabilir (opsiyonel ayar)

### Yaş & Ölüm
- Her oyuncunun karakteri bağımsız olarak yaşlanır
- Bir oyuncunun karakteri yaşlılıktan ölürse halefi seçme ekranı açılır; bu süreçte diğer oyuncu beklemez, oyun devam eder
- Ghost AI, halefi seçilene kadar ölen oyuncunun son durumunu yansıtmaya devam eder

---

## 🪖 Ordu & Birlik Sistemi

### Ordu Yönetimi
- Her oyuncunun ordusu tamamen bağımsızdır
- Büyük ordu sistemi: iki oyuncu ordularını birleştirebilir
  ```
  coop.merge_armies → Her iki ordu tek bir büyük ordu olur
                       Komuta hiyerarşisi: Yüksek Liderlik puanına sahip oyuncu lider olur
  coop.split_armies → Ordular tekrar ayrılır
  ```

### Birlik Paylaşımı
```
coop.transfer_troops [miktar] [birlik_tipi]
Örnek: coop.transfer_troops 50 cavalry
→ HOST 50 atlıyı CLIENT ordusuna transfer eder
```

### Moral & İaşe
- Her ordu kendi moral ve iaşe değerlerini bağımsız taşır
- Aynı kampı paylaşırlarsa iaşe bonusu uygulanır

---

## 📜 Görev Sistemi

### Bağımsız Görevler
- Her oyuncu kendi görevlerini bağımsız alır ve tamamlar
- Çakışma önleme: Aynı NPC'den iki oyuncu aynı görevi alamaz (birisi almışsa diğerine görev "meşgul" görünür)

### Ortak Görevler
- Bazı görevler iki oyuncuyu aynı anda hedefler:
  - "X kasabasından haydutları temizle" → Her ikisi de katılabilir
  - "Y kişiyi bul ve getir" → İlk ulaşan tamamlar
- Coop görev paneli: `coop.quests` — Ortak hedefler ve kimin ne yaptığı

### Ana Hikaye
- Ana hikaye görevi (Calradia'yı birleştirme) her iki oyuncuyla ilerlenir
- Kritik görev anlarında her iki oyuncunun orada olması tercih edilir ama zorunlu değil
- Bir oyuncu ana hikayeyi tamamlarsa diğerine bildirim gelir; diğeri de kendi versiyonunda ilerleyebilir

---

## 🔧 Senkronizasyon Altyapısı

### Paket Yapısı

```
[PAKET BAŞLIĞI]
  - Paket ID (uint32)
  - Zaman damgası (uint64)
  - Paket türü (enum: MOVE, EVENT, STATE, CHAT, COMMAND)
  - Veri boyutu (uint16)

[VERİ]
  - Tür'e göre değişen JSON veya binary payload
```

### Event Tipleri

```
WORLD_TIME_TICK         → Dünya zamanı senkronizasyonu (her 1 saniye)
PLAYER_POSITION         → Oyuncu koordinatı (her 200ms)
ARMY_COMPOSITION        → Ordu değişimi (event-driven)
DIPLOMATIC_CHANGE       → İlişki/savaş/barış değişimi
BATTLE_START            → Savaş başladı bildirimi
BATTLE_END              → Savaş sonucu
SETTLEMENT_CHANGE       → Mülk el değiştirdi
CHARACTER_STAT_UPDATE   → Beceri/level değişimi
FAMILY_EVENT            → Doğum, ölüm, evlilik
QUEST_UPDATE            → Görev durumu
CHAT_MESSAGE            → Metin mesajı
TRADE_REQUEST           → Takas teklifi
TRADE_CONFIRM           → Takas onayı
COMMAND                 → Konsol komutu yayını (coop.*)
```

### Bant Genişliği Tahmini

| Durum | Tahmini Veri (KB/s) |
|---|---|
| İkisi de haritada sessizce ilerlerken | ~2–5 KB/s |
| Aktif diplomasi/olay dönemi | ~10–20 KB/s |
| Savaş sırasında (aynı savaştaysa) | ~50–100 KB/s |
| Zirve (yoğun olay + savaş) | ~150 KB/s |

Yerel ağ (LAN) veya modern internet bağlantısı bu yükü kolaylıkla kaldırır.

### Bağlantı Kopması Yönetimi

```
Client bağlantısı koptu:
  └─► Ghost AI, Client'ın son durumundan devam eder
      HOST'a bildirim: "[COOP] PlayerName bağlantısı kesildi. Ghost AI devralıyor."
      Yeniden bağlanma penceresi: 5 dakika
      ├─► 5 dakika içinde bağlanırsa: kaldığı yerden devam eder
      └─► 5 dakika geçerse: Ghost AI "uyku moduna" girer (haritada durur)

Host bağlantısı koptu (kaza):
  └─► CLIENT oyununa geçici olarak "single-player like" mod girer
      Otomatik kayıt yapılır
      HOST yeniden bağlandığında: son ortak durum yüklenir
```

---

## 🗓️ Yol Haritası

### 🔴 Aşama 0 — Prototip & Proof of Concept (0–2 Ay)

**Hedef:** İki oyuncunun aynı haritada göründüğünü kanıtlamak.

- [ ] Temel TCP ağ katmanı (LiteNetLib entegrasyonu)
- [ ] `coop.start_local_server` ve `coop.connect_to` komutları
- [ ] `coop.accept` / `coop.reject` akışı
- [ ] Koordinat paketi gönderme/alma
- [ ] Ghost karakterin haritada spawn edilmesi (basit, statik)
- [ ] Temel metin sohbeti (`coop.say`)
- [ ] Mod versiyonu kontrolü

**Başarı Kriteri:** İki oyuncu birbirini haritada görebiliyor.

---

### 🟠 Aşama 1 — Ghost AI Temeli (2–5 Ay)

**Hedef:** Ghost AI'ın temel davranışlarını uygulamak.

- [ ] Ghost AI hareket senkronizasyonu (koordinat interpolasyonu)
- [ ] Ghost ordu kopyalama sistemi
- [ ] Ghost görsel temsili (yarı saydam karakter, oyuncu adı)
- [ ] İlk katılım akışı (karakter oluşturma → spawn)
- [ ] Spawn konumu hesaplama algoritması
- [ ] Temel durum paketi senkronizasyonu (altın, ordu boyutu)
- [ ] Bağlantı kopması → Ghost uyku modu

**Başarı Kriteri:** Ghost doğru konumda hareket ediyor, karakter oluşturma çalışıyor.

---

### 🟡 Aşama 2 — Savaş Sistemi Coop (5–9 Ay)

**Hedef:** İki oyuncunun aynı savaşta savaşabilmesi.

- [ ] Savaş başladığında diğer oyuncuya bildirim
- [ ] Katılım onayı sistemi
- [ ] Aynı savaş sahnesinde iki oyuncu spawn
- [ ] Birlik komuta senkronizasyonu
- [ ] Savaş sonucu ve kayıp senkronizasyonu
- [ ] Ganimet dağılım sistemi
- [ ] Ghost AI savaş simülasyonu (katılmayan oyuncu için)
- [ ] Esir düşme bildirimi ve `coop.rescue` komutu
- [ ] Turnuva & arena coop desteği

**Başarı Kriteri:** İki oyuncu yan yana savaşabiliyor, sonuçlar doğru hesaplanıyor.

---

### 🟢 Aşama 3 — Kampanya Derinliği (9–14 Ay)

**Hedef:** Bannerlord'un temel kampanya özelliklerinin coop'a taşınması.

- [ ] Diplomatik olay senkronizasyonu (savaş, barış, ittifak bildirimleri)
- [ ] Ortak klan sistemi
- [ ] Vasal / lord hiyerarşisi
- [ ] Ordu birleştirme (`coop.merge_armies`)
- [ ] Birlik transferi (`coop.transfer_troops`)
- [ ] Oyuncular arası ticaret paneli
- [ ] Görev çakışma önleme sistemi
- [ ] Mülk yönetim paneli paylaşımı
- [ ] Fraksiyon meclisi oylamalarına katılım
- [ ] Dünya olayı bildirimleri (lord ölümleri, mülk değişimleri vb.)

**Başarı Kriteri:** İki oyuncu tam kampanyayı coop oynayabiliyor.

---

### 🔵 Aşama 4 — Gelişmiş Özellikler (14–20 Ay)

**Hedef:** Bannerlord'un tüm özelliklerinin coop uyumu.

- [ ] Evlilik & aile sistemi senkronizasyonu
- [ ] Çapraz oyuncu evlilik sistemi
- [ ] Aile ağacı coop görünümü
- [ ] Yaşlanma & halef seçimi senkronizasyonu
- [ ] Ghost AI davranış profili öğrenmesi (savaş tarzı taklidi)
- [ ] Kuşatma koordinasyon sistemi (harita işaretleme)
- [ ] Ortak klan hazinesi
- [ ] Ortak görev sistemi
- [ ] `coop.quests` paneli
- [ ] Kampanya haritasında ping/işaret sistemi
- [ ] Coop istatistik paneli (toplam öldürme, savaş, kazanç vb.)

**Başarı Kriteri:** Evlilik dahil tüm özellikler sorunsuz çalışıyor.

---

### ⚪ Aşama 5 — Optimizasyon & Stabilite (20–24 Ay)

**Hedef:** Kararlı, kullanıma hazır yayın sürümü.

- [ ] Paket sıkıştırma ve bant genişliği optimizasyonu
- [ ] Büyük savaşlarda senkronizasyon performansı iyileştirme
- [ ] Kapsamlı hata yakalama ve loglama sistemi
- [ ] Otomatik kayıt ve kurtarma mekanizması
- [ ] Diğer modlarla uyumluluk test süreci
- [ ] Modder API'si (diğer modların coop event sistemine bağlanması)
- [ ] Kullanıcı arayüzü iyileştirmeleri (coop HUD, bağlantı göstergesi)
- [ ] Açık beta (Nexus Mods / GitHub)
- [ ] Kapsamlı dokümantasyon & wiki

**Başarı Kriteri:** Kararlı yayın; geniş oyuncu kitlesince test edilmiş.

---

## 🛠️ Teknik Zorluklar & Çözüm Önerileri

### 1. Kampanya Determinizm Sorunu
**Sorun:** Bannerlord kampanya motoru deterministik değil — aynı girdiler farklı sonuçlar verebilir.  
**Çözüm:** Host'u tek yetkili (authoritative) kaynak olarak kabul et. Client, host'tan gelen sonuçları uygular; kendi simülasyonuna güvenmez.

### 2. NPC AI Senkronizasyonu
**Sorun:** NPC kararları (lord hareketleri, ordu rotaları) her makinede farklı hesaplanabilir.  
**Çözüm:** NPC AI yalnızca host'ta çalışır. Client, NPC pozisyonlarını ve kararlarını host'tan alır; kendi NPC simülasyonunu çalıştırmaz.

### 3. Büyük Savaşlarda Ağ Yükü
**Sorun:** Yüzlerce birliğin pozisyonu anlık iletilemez.  
**Çözüm:** Savaş alanında LOD tabanlı güncelleme: yakın birliklere sık, uzak birliklere seyrek güncelleme. Yalnızca delta (değişen) verileri gönder.

### 4. Modding API Kısıtlamaları
**Sorun:** Bazı Bannerlord sistem özellikleri modding API'si tarafından erişime kapalı.  
**Çözüm:** Harmony ile ilgili metodlara prefix/postfix patch uygula. Gerektiğinde yansıma (reflection) kullan.

### 5. Zaman Senkronizasyonu
**Sorun:** Dünya zamanının iki makinede aynı ilerlemesi kritik.  
**Çözüm:** Host her saniye bir `WORLD_TIME_TICK` paketi yayar. Client bu pakete göre kendi zamanını ayarlar (NTP benzeri yaklaşım).

### 6. Kayıt Dosyası Uyumluluğu
**Sorun:** Client'ın verisi host'un kayıt dosyasına gömülmeli.  
**Çözüm:** Kayıt dosyasına bir `coop_data` bloğu eklenir. Bu blok client karakterini, klanını, ilişkilerini ve pozisyonunu içerir. Host bu bloğu yüklerken normal oyun verilerinden ayrı işler.

---

## 📌 Genel Tasarım İlkeleri

1. **Host Otoritesi:** Tüm oyun durumu host tarafında geçerlidir. Client hiçbir zaman kendi başına oyun durumunu değiştiremez; her eylem host'a gönderilir ve onaylanır.

2. **Ghost AI Şeffaflığı:** Ghost AI'ın ne yaptığı her zaman kullanıcıya görünür olmalıdır. Oyuncu "Ghost'um ne yapıyor?" diye sorduğunda bir bilgi paneli açılabilmeli.

3. **Graceful Degradation:** Bağlantı sorunlarında oyun yavaşlamaz veya çökmez. Ghost AI devralır ve oyun tek oyuncuya yakın bir deneyimle devam eder.

4. **Minimal Müdahale:** Vanilla Bannerlord deneyimini mümkün olduğunca korumak. Coop katmanı arka planda çalışır; oyuncular tek oyunculardaki gibi oynamaya devam eder.

5. **Genişletilebilirlik:** Modder API sayesinde diğer modlar coop event sistemine bağlanabilir. Böylece economy modları, diplomasi modları da coop'ta çalışabilir.

---

*Son güncelleme: Nisan 2026 — Aktif geliştirme aşaması: Aşama 0*
