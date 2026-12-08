# Rilis ke Google Play

[Kembali ke indeks](README.md)

Panduan ini berisi semua yang perlu diisi di **Google Play Console** saat mengunggah Bertahan! untuk Android, beserta letak berkas-berkasnya. Teks yang dicetak dalam blok kode bisa langsung disalin.

## 1. Membuat paket rilis

```powershell
powershell -ExecutionPolicy Bypass -File packaging\release-android.ps1
```

Hasilnya di `dist/`:

| Berkas | Untuk |
|---|---|
| `Bertahan-<versi>-android.aab` | **Diunggah ke Google Play** (Android App Bundle) |
| `Bertahan-<versi>-android.apk` | Dipasang langsung ke perangkat (`adb install`, atau salin ke HP), juga untuk lampiran GitHub Release |

Paket ditandatangani dengan **upload key** di `%USERPROFILE%\.bertahan\bertahan-upload.jks`; kata sandinya ada di `%USERPROFILE%\.bertahan\keystore.properties`. Keduanya **tidak** ada di repo.

> **Cadangkan kedua berkas itu** (misalnya ke penyimpanan terenkripsi / pengelola sandi). Dengan *Play App Signing*, Google menyimpan kunci penandatanganan aplikasi yang sebenarnya, jadi upload key yang hilang masih bisa di-reset lewat dukungan Play Console, tetapi prosesnya lama.

Sidik jari upload key (SHA-256), bila diminta Play Console:

```
53:A6:4C:56:DD:F1:F6:1E:05:E8:CE:31:B4:46:06:85:EF:54:3C:17:7E:77:E4:00:34:A6:31:33:44:7F:5C:BC
```

Nomor versi diambil dari `src/Bertahan/Version.props` (`BertahanVersion`). `versionCode` dihitung otomatis: 1.1.0 → `10100`, 1.2.3 → `10203`. **Setiap unggahan ke Play wajib punya versionCode lebih besar**, jadi naikkan `BertahanVersion` sebelum membuat rilis berikutnya.

## 2. Data teknis aplikasi

| Kolom | Nilai |
|---|---|
| Nama paket (application ID) | `com.subadubinstudios.bertahan` (**permanen**, tidak bisa diganti setelah diunggah) |
| versionName / versionCode | `1.1.0` / `10100` |
| minSdk / targetSdk | 26 (Android 8.0) / 36 (Android 16), sesuai syarat Play 2026 |
| ABI | `arm64-v8a`, `x86_64` (64-bit saja) |
| Fitur wajib | Vulkan 1.1, layar sentuh, orientasi landscape |
| Izin | tidak ada izin berbahaya (tanpa internet) |
| Ukuran | AAB ± 115 MB (dua ABI); Play mengirim hanya ABI perangkat, jauh di bawah batas 200 MB sehingga tidak perlu *asset pack* |

## 3. Buat aplikasi (Create app)

| Kolom | Isi |
|---|---|
| App name | `Bertahan! Zombi Kampung` |
| Default language | Indonesian – `id-ID` |
| App or game | **Game** |
| Free or paid | **Free** (gratis) |
| Declarations | centang kebijakan Developer Program dan US export laws |

## 4. Store listing (Grow > Store presence > Main store listing)

**App name** (23/30 karakter)
```
Bertahan! Zombi Kampung
```

**Short description** (76/80)
```
Lawan zombi folklor Indonesia bersama keluarga dan selamatkan Kampung Damai!
```

**Full description** (1915/4000)
```
Kampung Damai diserang! Pocong, tuyul, kuntilanak, genderuwo, sampai dukun zombi keluar dari kuburan dan menyerbu desa. Pilih anggota keluargamu dan BERTAHAN!

BERTAHAN! adalah game aksi bertahan hidup 3D dengan suasana kampung Indonesia: rumah panggung, sawah, pasar, kuburan, masjid, sampai candi kuno. Lawan gelombang demi gelombang zombi dari cerita rakyat dengan senjata seadanya dari dapur dan ladang.

FITUR
• 10 level penuh: dari Gerbang Kampung di siang hari sampai Candi Terlarang di bawah langit kutukan
• 6 karakter keluarga dengan kekuatan berbeda: Bapak, Ibu, Kakak, Ade, Kakek, dan Nenek
• Lebih dari 12 jenis musuh dari folklor Indonesia, plus bos raksasa di tiap zona
• Senjata khas kampung: pentungan, sapu lidi, wajan, bambu runcing, linggis, kampak, pacul, senapan tua, dan bom molotov
• 3 tingkat kesulitan: Bayi, Pemberani, dan Mimpi Buruk
• Siang, sore, malam, dan langit kutukan, lengkap dengan hujan, kabut, kilat, dan kunang-kunang
• Desa yang hidup: warga beraktivitas, ayam, kambing, sapi, kucing, dan burung berkeliaran
• Top Skor untuk tiap level
• Kontrol sentuh: joystick untuk bergerak, tombol serang dengan bidikan otomatis, guling, dan molotov

CARA BERMAIN
Gerakkan jagoanmu dengan sisi kiri layar. Tahan tombol SERANG untuk memukul zombi terdekat, atau geser tombolnya untuk membidik sendiri. Berguling untuk menghindar, lempar molotov ke gerombolan, dan pungut senjata baru di peta. Bertahanlah sampai gelombang terakhir dan kalahkan bosnya!

Kehabisan nyawa? Kamu masih punya 3 kesempatan mengulang level. Lewat dari itu, petualangan dimulai lagi dari level 1.

TANPA IKLAN, TANPA INTERNET
Bertahan! bisa dimainkan sepenuhnya offline, tanpa iklan, tanpa pembelian dalam aplikasi, dan tidak mengumpulkan data apa pun.

Butuh perangkat dengan dukungan grafis Vulkan (sebagian besar ponsel dan tablet Android 9 ke atas).

Dibuat oleh Ariana Mischa Fadhila dari Subadubin Studios.
```

### Grafis

Semua berkas ada di [`packaging/android/playstore/`](../packaging/android/playstore/).

| Aset | Berkas | Spesifikasi Play |
|---|---|---|
| App icon | `icon-512.png` | 512×512, PNG 32-bit |
| Feature graphic | `feature-graphic.png` | 1024×500, PNG tanpa alpha |
| Phone screenshots (2–8) | `screenshots/01…08-*.png` | 1920×1080 (16:9 landscape) |
| 7-inch & 10-inch tablet screenshots | berkas yang sama | minimal sisi 1080 px, 16:9 |

Urutan yang disarankan: `01-gelombang`, `02-bos`, `03-kutukan`, `04-sawah`, `08-zona`, `05-keluarga`, `06-peta`, `07-judul`.

Untuk membuat ulang (misalnya setelah tampilan berubah):

```bash
dotnet build src/Bertahan/Bertahan.csproj
packaging/android/make_store_assets.sh          # screenshot + feature graphic
python packaging/android/make_android_icons.py   # ikon launcher + icon-512.png
```

*Preview video* (opsional, disarankan untuk game): unggah rekaman gameplay ke YouTube (publik atau *unlisted*, tanpa iklan) lalu tempel tautannya.

### Kategori dan kontak (Store settings)

| Kolom | Isi |
|---|---|
| App category | **Game → Action** (Aksi) |
| Tags | Action, Survival, Zombie, Casual, Offline |
| Email | email pengembang (wajib, ditampilkan publik) |
| Website | `https://github.com/SyubadubinStudios/bertahan` |
| Phone | opsional, boleh dikosongkan |

### Listing bahasa Inggris (opsional, Add translation → English (United States) – en-US)

**App name**
```
Bertahan! Village Zombies
```

**Short description** (74/80)
```
Fight Indonesian folklore zombies with your family and save Kampung Damai!
```

**Full description** (1413/4000)
```
Kampung Damai is under attack! Pocong, tuyul, kuntilanak, genderuwo and even a zombie shaman rise from the graveyard and storm the village. Pick a family member and BERTAHAN (hold on)!

BERTAHAN! is a 3D survival action game set in an Indonesian village: stilt houses, rice fields, a market, a graveyard, a mosque and an ancient temple. Fight wave after wave of folklore zombies with whatever you can grab from the kitchen and the fields.

FEATURES
• 10 full levels, from the village gate at noon to the Forbidden Temple under a cursed sky
• 6 family characters with different strengths: Father, Mother, Big Sister, Little Brother, Grandpa and Grandma
• More than 12 enemy types from Indonesian folklore, plus a giant boss in every zone
• Village weapons: club, broom, frying pan, bamboo spear, crowbar, axe, hoe, old rifle and molotov
• 3 difficulty levels: Bayi (Baby), Pemberani (Brave) and Mimpi Buruk (Nightmare)
• Day, dusk, night and a cursed sky, with rain, mist, lightning and fireflies
• A living village: busy villagers, chickens, goats, cows, cats and birds
• Top Scores for every level
• Touch controls: a stick to move, an attack button with auto-aim, roll and molotov

No ads, no in-app purchases, no internet needed, and no data collected.

Requires a device with Vulkan graphics (most Android 9+ phones and tablets). The game is in Indonesian.

Made by Ariana Mischa Fadhila of Subadubin Studios.
```

## 5. App content (Policy and programs > App content)

| Bagian | Jawaban |
|---|---|
| **Privacy policy** | `https://github.com/SyubadubinStudios/bertahan/blob/main/docs/kebijakan-privasi.md` (repo harus publik; atau aktifkan GitHub Pages dan pakai URL-nya) |
| **App access** | *All functionality is available without any access restrictions* |
| **Ads** | *No, my app does not contain ads* |
| **Content rating** | lihat bagian 6 |
| **Target audience and content** | Usia **13–15, 16–17, dan 18+**. *Appeals to children?* **No**. (Jangan pilih kelompok di bawah 13 agar tidak masuk program *Families*: ada tema horor/hantu dan kekerasan kartun.) |
| **News app** | No |
| **COVID-19 contact tracing** | No |
| **Data safety** | lihat bagian 7 |
| **Government app** | No |
| **Financial features** | *My app doesn't provide any financial features* |
| **Health** | *My app does not have any health features* |
| **Advertising ID** | *No* (aplikasi tidak memakai Advertising ID; izin `AD_ID` tidak ada) |

## 6. Content rating (kuesioner IARC)

Isi email kontak, pilih kategori **Game**, lalu jawab:

| Pertanyaan | Jawaban | Keterangan |
|---|---|---|
| Violence | **Yes** | kekerasan fantasi/kartun terhadap makhluk fantasi (zombi, hantu); tidak realistis |
| – kekerasan terhadap manusia yang realistis | No | musuh adalah zombi/hantu bergaya kartun |
| – darah | No | percikan zombi berwarna hijau, tidak ada darah merah/realistis |
| – kekerasan grafis / mutilasi | No | |
| Fear (tema seram/menakutkan) | **Yes** | hantu folklor (pocong, kuntilanak), suasana malam dan kuburan |
| Sexuality / Nudity | No | |
| Language (kata kasar) | No | |
| Controlled substances (narkoba, alkohol, rokok) | No | molotov adalah senjata lempar, bukan minuman |
| Gambling / simulated gambling | No | |
| Users interact / share content / chat | No | tidak ada fitur online |
| Shares user location | No | |
| Digital purchases | No | |
| Web browser / unrestricted internet | No | |

Perkiraan hasil: **PEGI 12 / ESRB Teen / IARC 12+** (bisa sedikit berbeda per wilayah).

## 7. Data safety

| Pertanyaan | Jawaban |
|---|---|
| Does your app collect or share any of the required user data types? | **No** |
| Is all of the user data collected by your app encrypted in transit? | (tidak muncul bila jawaban di atas *No*) |
| Do you provide a way for users to request that their data is deleted? | (tidak muncul) |

Alasannya: nama pemain, skor, dan pengaturan hanya disimpan di berkas lokal perangkat dan tidak pernah dikirim ke pengembang (lihat [kebijakan privasi](kebijakan-privasi.md)). Data yang hanya diproses di perangkat tidak termasuk "dikumpulkan" menurut definisi Google Play.

## 8. Rilis

### Akun developer pribadi baru: wajib *closed testing* dulu

Akun pribadi yang dibuat setelah 13 November 2023 harus menjalankan **closed test dengan minimal 12 penguji yang ikut (opt-in) selama 14 hari berturut-turut** sebelum boleh mengajukan akses *Production*. Langkahnya:

1. **Testing > Closed testing > Create track**, unggah `Bertahan-<versi>-android.aab`.
2. Tambahkan daftar email penguji (≥ 12 akun Google), bagikan tautan opt-in.
3. Setelah 14 hari, **Dashboard > Apply for production**, isi kuesioner singkat tentang pengujian.
4. Setelah disetujui: **Production > Create new release**, unggah AAB (atau promosikan rilis dari closed testing).

(Akun organisasi/perusahaan bisa langsung ke *Production*.)

### Saat membuat rilis

- **Play App Signing**: pilih *Use Google-generated key* (bawaan, disarankan).
- **Release name**: `1.1.0 (10100)`
- **Countries/regions**: Indonesia (dan negara lain bila diinginkan).
- **Release notes** (`id-ID`, 204/500):

```
<id-ID>
Rilis pertama di Android!
• Kontrol sentuh: joystick, tombol serang dengan bidikan otomatis, guling, dan molotov
• 10 level, 6 karakter keluarga, dan bos di tiap zona
• Bisa dimainkan offline, tanpa iklan
</id-ID>
```

### Pemeriksaan sebelum kirim

- [ ] AAB ditandatangani upload key (bukan debug key; skrip memberi peringatan bila kunci tidak ditemukan)
- [ ] `BertahanVersion` sudah dinaikkan dari rilis sebelumnya
- [ ] Pre-launch report Play Console tidak menunjukkan crash
- [ ] Diuji di perangkat asli: pembuka, menu, satu level penuh, jeda dan lanjut (tombol Kembali), keluar-masuk aplikasi

## 9. Catatan teknis Android

- Game memakai renderer Vulkan (wgpu). Manifest mewajibkan Vulkan 1.1, sehingga Play hanya menampilkan game untuk perangkat yang mendukung.
- Aset game (±50 MB) dibungkus di APK dan disalin ke penyimpanan internal aplikasi saat pertama kali dibuka setelah instal/update (beberapa detik).
- Audio di Android memakai `SoundPool`/`MediaPlayer` (mixer ThreeNet tidak bisa berjalan di Android).
- Data simpanan: `files/.config/Bertahan/settings.json` di penyimpanan internal aplikasi.
