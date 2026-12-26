# BTF Press Recorder

[English](README.md)

Project Zomboid (Build 42) modu [Before The Fall](https://steamcommunity.com/sharedfiles/filedetails/?id=3835122133)'da televizyon muhabiri oynarken seni kaydeden küçük bir Windows
programı. Kendi mikrofonuna konuşursun, kameramanın beşten geriye sayar, haber de senin sesinle video olarak kaydedilir.

Bir Project Zomboid modu yalnızca ne kadar yüksek sesle konuştuğunu bilebilir; ses ya da görüntü kaydedemez. O kısmı bu
program yapar ve oyunun yanında açık durur.

![Haber çekilirken kaydedici](docs/recording_tr.png)

> Muhabirlik mesleği modun herkese açık sürümünde henüz yok. Daha sonraki bir güncellemeyle gelecek.

## Ne yapar?

- Oyundaki kamera çalışırken sesini kaydeder ve oyunun vizör içinde kalan kısmını çeker.
- Kameramanına öğrettiğin kelimeyi dinler ("kayıt", "kestik" ya da istediğin dilde başka bir kelime).
- Sesine filtre ekler: stüdyo, televizyon, radyo, telefon, telsiz, eski kaset, sokak, megafon, kötü sinyal.
- Biten haberi MP4 olarak kaydeder.

## Kullanım

1. [Releases](../../releases) sayfasından `BTF Press Recorder.exe` dosyasını indir ve oyundan önce ya da oyun açıkken
   çalıştır. Kurulum yok. Dosya imzalı olmadığı için Windows ilk seferde uyarabilir; istersen kendin de derleyebilirsin (aşağıda).
   Releases sayfası boşsa program şimdilik yalnızca böyle elde edilir.
2. Pencereyi açık bırak ve oyunda muhabir olarak işe başla.
3. Kameramanının yanında konuşma tuşunu (K) basılı tut ve kelimeni söyle. Oyun önce izin ister.
4. Çekimden sonra oyundaki kurgu odasında bir ses seç ve haberi merkeze gönder. Haber "Son haberler" altında görünür.

Dil oyuna göre değişir (İngilizce ya da Türkçe).

64 bit Windows 10 ya da 11 ve bir mikrofon gerekir.

## Gizlilik

- Mikrofon yalnızca oyun istediğinde açılır: konuşma tuşu basılıyken (ve bıraktıktan sonra 0,7 saniye), geri sayımda ve REC
  yanarken. Pencere bunu her zaman gösterir.
- Görüntü yalnızca REC yanarken ve yalnızca oyundan alınır. Tam ekran oyunun önüne başka bir pencere gelirse o çekilmez.
  Görüntüyü kapatabilirsin.
- Programda internete bağlanan hiçbir kod yoktur. Her şey
  `C:\Users\<sen>\Zomboid\mod_storage\<mod>\press` klasöründe kalır: `films` biten haberler, `takes` kayıtlar.
- Öğrettiğin kelimelerin kaydı değil, yalnızca sesini anlatan sayılar saklanır.

## Derleme

```
build.cmd
```

Windows ile gelen C# derleyicisini (.NET Framework 4) kullanır, bir şey kurman gerekmez. Program `build` klasörüne çıkar.
`build.cmd test` testleri de derler ve pencere gerektirmeyenleri çalıştırır. Testler yapay ses kullanır, mikrofonunu açmaz.

Oyunla program iki küçük metin dosyası üzerinden konuşur. Kaydediciyi kendi modunla kullanmak istersen
[PROTOCOL.md](PROTOCOL.md) bunları anlatır (İngilizce).

## Lisans

[MIT](LICENSE). Bu bir hayran projesidir, Project Zomboid'in yapımcısı The Indie Stone ile ilgisi yoktur.
