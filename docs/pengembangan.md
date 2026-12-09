# Panduan Pengembangan

[Kembali ke indeks](README.md)

## Build dan jalankan

```bash
dotnet build src/Bertahan/Bertahan.csproj
dotnet run --project src/Bertahan
```

Paket utama: `Avalonia` 12, `ThreeNet`, `ThreeNet.Avalonia`, dan `ThreeNet.Native` (versinya di `src/Bertahan/Version.props`, saat ini 0.12.2). Aset di `src/Bertahan/Assets/**` disalin ke folder output. Proyek ini tidak punya test project. Verifikasi dilakukan lewat **mode screenshot** dan **autoplay** di bawah.

## Mode screenshot dan autoplay

Game bisa dijalankan tanpa interaksi untuk mengambil gambar satu layar lalu menutup diri. Mode inilah yang dipakai untuk membuat semua screenshot dokumentasi.

```bash
Bertahan.exe --shot out.png --scene <scene> [opsi]
```

Selain `out.png`, dibuat juga `out.png.txt` berisi ringkasan: gelombang, fase, skor, kills, darah, nyawa, state, jumlah tanaman berayun, FPS, draw call, dan backend.

| Opsi | Arti |
|---|---|
| `--scene` | `title`, `village` (latar desa saja), `name`, `difficulty`, `chars`, `map`, `loading`, `scores`, `options`, `controls`, `about`, `ending`, `opening`, `level` |
| `--cam x,y,z,tx,ty,tz` | Mengunci kamera latar menu di posisi dan target tertentu (untuk close-up desa) |
| `--frames N` | Jumlah frame dirender sebelum capture (default 30) |
| `--warp S` | Maju cepat S detik simulasi: waktu desa di menu, atau lama pertarungan di level |
| `--time S` | Posisi waktu untuk `opening` dan `about` |
| `--level N` | Level (untuk `level`, `map`, `loading`) |
| `--wave N` | Langsung ke gelombang N (4 = gelombang bos) untuk menguji pertarungan bos |
| `--char id`, `--name "..."`, `--difficulty Bayi\|Pemberani\|MimpiBuruk`, `--retries N` | Data petualangan |
| `--autoplay` | Bot `Autopilot` yang bermain: mendekati zombi, menyerang, melempar molotov, memungut barang |
| `--overlay pause\|result\|preview` | Buka pause, tampilkan layar hasil (bila level selesai dalam `--warp`), atau ambil gambar sinematik tanpa HUD |
| `--quality 0-2` | Kualitas grafik (default 2 di mode ini) |
| `--render-scale K` | Kalikan resolusi render 3D (mis. 1.5 → gambar 1920×1080 dari jendela 1280×720) |

Contoh:

```bash
# desa di menu setelah 12 detik
Bertahan.exe --shot menu.png --scene title --warp 12
# bot bermain Level 1 sampai selesai, lalu layar hasil
Bertahan.exe --shot win.png --scene level --level 1 --warp 480 --autoplay --difficulty Bayi --overlay result --frames 60
# langsung ke pertarungan bos Level 10
Bertahan.exe --shot bos.png --scene level --level 10 --wave 4 --warp 12 --autoplay --difficulty Bayi
# adegan ke-2 cerita pembuka
Bertahan.exe --shot opening.png --scene opening --time 12
```

Variabel lingkungan:
- `BERTAHAN_SETTINGS=<path>` memakai file pengaturan lain, sehingga pengaturan dan Top Skor asli tidak tersentuh.
- `BERTAHAN_LOG=<path>` menulis log (backend, pembuatan renderer).
- `WGPU_BACKEND=dx12|vulkan` memaksa backend GPU.
- `BERTAHAN_TOUCH=1` menampilkan kontrol sentuh Android di desktop (untuk menguji tata letak dan membuat screenshot Play Store).

Tekan **F12** saat bermain untuk menyimpan screenshot ke `Pictures/Bertahan`.

## Android

Proyek `src/Bertahan.Android` (net10.0-android, API 26–36, arm64 + x64) memakai ulang kode, XAML, dan aset `src/Bertahan` lewat *link*. Bagian khusus Android:

- `MainApplication` menyalin aset dari APK ke penyimpanan internal (`AssetUnpacker`) sebelum Avalonia mulai, karena ThreeNet dan Avalonia membaca berkas lewat path.
- `AndroidAudio` memutar suara dengan `SoundPool`/`MediaPlayer`. Mixer ThreeNet **tidak boleh** dibuka di Android: native core-nya abort ("android context was not initialized") dan prosesnya mati tanpa bisa ditangkap `try/catch`.
- `GameView` dipakai desktop (di dalam `MainWindow`) maupun Android (single view). `UI/TouchControls` muncul saat bermain di perangkat sentuh.
- Marshal methods .NET Android dimatikan: dengan itu `Application.OnCreate` kadang gagal terdaftar (`UnsatisfiedLinkError n_onCreate`). Skrip rilis selalu build bersih.

```bash
dotnet build src/Bertahan.Android -c Release -f net10.0-android   # atau packaging/release-android.ps1
adb install -r src/Bertahan.Android/bin/Release/net10.0-android/com.subadubinstudios.bertahan-Signed.apk
adb logcat -s DOTNET                                               # log game ("Bertahan: ...")
```

Build Debug memakai *fast deployment* dan hanya jalan lewat `dotnet build -t:Run`, bukan `adb install`. Mode screenshot juga ada di Android: tulis argumennya ke `args.txt` di folder eksternal aplikasi (dibaca sekali lalu dihapus), dan gambar ditulis ke path yang diberikan:

```bash
D=/sdcard/Android/data/com.subadubinstudios.bertahan/files
adb shell "echo '--shot $D/lv1.png --scene level --level 1 --autoplay --warp 15 --quality 0' > $D/args.txt"
adb shell monkey -p com.subadubinstudios.bertahan -c android.intent.category.LAUNCHER 1
adb pull $D/lv1.png; adb shell cat $D/lv1.png.txt
```

Ketukan sintetis `adb shell input tap` tidak sampai ke kontrol Avalonia; uji sentuhan dengan jari di perangkat asli.

Profil kinerja: di Android log `perf frames/s=... update=...ms draws=... px=...` ditulis ke logcat setiap 5 detik (`update` = waktu logika game per frame, sisanya renderer). Argumen tambahan untuk membandingkan pengaturan render: `--perf-deferred`, `--perf-noshadows`, `--perf-novsync`, `--perf-gpuskin` (skinning karakter di GPU), `--perf-scale K` (resolusi render). Di Android kualitas *Rendah* memakai render deferred tanpa bayangan pada resolusi 50%; hasil pengukurannya ada di [Rilis ke Google Play](playstore.md#9-kinerja-dan-perangkat-yang-didukung).

## Catatan teknis Three.Net

Beberapa hal penting yang ditemukan saat pengembangan:

1. **Satu renderer untuk satu scene.** Renderer Three.Net menyimpan cache sumber daya GPU berdasarkan handle. Jika renderer yang sama menggambar scene lain, mesh dan material bisa tertukar (misalnya bagian tubuh karakter memakai warna model lain). Karena itu `MainWindow.SetScene` **membuat ulang `ThreeNetView`** setiap kali scene berganti (cerita, menu, atau level).
2. **DX12 + MSAA pada sebagian GPU AMD** (misalnya RX 640) menghasilkan frame hitam pada target offscreen berukuran 256 px ke atas. `GpuBackend` menguji render 256 px dengan MSAA 4x lalu beralih ke Vulkan bila hasilnya hitam. Hasil uji disimpan (`ProbedBackend`, `ProbeVersion`).
3. **Kabut linear bawaan.** Selain `FogDensity` (eksponensial kuadrat), `SceneEnvironment.FogStart`/`FogEnd` (bawaan 10-100 m) juga berlaku dan membuat semua yang jauh, termasuk langit, menjadi putih. Semua scene mengatur `FogStart = 1000` dan `FogEnd = 5000`.
4. **Hindari `Geometry.ComputeTangents()` tanpa normal map.** Hasilnya bidang tanah tidak tergambar.
5. **Hindari material PBR untuk bidang datar yang sangat jauh.** Pada sudut landai ia memantulkan langit dan tampak seperti pita pucat. Gunakan Lambert.
6. **Tampilan hanya mulai merender setelah punya `Scene`.** Karena itu shell memasang scene kosong saat boot.
7. **Shader hook:** `Scene.CreateShader(source, ShaderLanguage.Glsl, name)`. Fungsi yang tersedia adalah `vec3 user_vertex(VertexContext)` dan `Surface user_surface(SurfaceContext, Surface)`, dengan akses ke `time`, `uv`, `custom0`, dan `custom1`. Dipakai untuk hujan.
8. `Node.Visible` tidak punya getter, jadi simpan status sendiri. `Node.Light` bertipe `Light?` (struct), jadi ubah dengan `light.Value with { ... }`.
9. Material hasil impor GLB tidak bisa diambil dari node. Untuk animasi angin, yang digoyang adalah **node model**-nya (anak dari pivot `PropLibrary.Place`), bukan vertex-nya.

## Konvensi kode

- Semua teks di dalam game berbahasa Indonesia. Id aset dan data juga berbahasa Indonesia (`gerbang`, `sawah`, `pasar`, `kuburan`, `Siang`/`Sore`/`Malam`).
- Tabel keseimbangan game ada di `Game/Defs.cs` dan `Game/Difficulty.cs`.
- UI dibangun dengan C# (bukan XAML) di atas `Kit` (warna, panel, teks) dan `MenuButton`. Layar baru diturunkan dari `Screen`.
