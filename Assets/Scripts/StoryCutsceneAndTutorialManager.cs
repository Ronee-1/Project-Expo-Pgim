using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Mengelola:
/// 1. Cutscene Intro sebelum permainan (percakapan Kepala Desa &amp; Pemain untuk mengambil Jaring di tepi sungai lewat tengah hutan + aturan jam 19:00).
/// 2. Fase awal menuju tengah hutan &amp; sungai TANPA kebakaran terlebih dahulu sampai pemain menemukan Jaring.
/// 3. Cutscene Kebakaran Hutan yang terpicu saat pemain sudah masuk tengah hutan menuju sungai DAN sudah mengambil Jaring -> memicu spawn api &amp; kamera sorot kebakaran.
/// 4. Tutorial bermain interaktif langkah demi langkah tepat setelah cutscene kebakaran selesai.
/// </summary>
[DisallowMultipleComponent]
public class StoryCutsceneAndTutorialManager : MonoBehaviour
{
    public static StoryCutsceneAndTutorialManager Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    public static bool IsCutsceneAktif => Instance != null && Instance._cutsceneSedangJalan;

    public bool SudahTemukanKebakaran => _sudahTemukanKebakaran;
    public bool SudahLihatPembakarHari2 => _sudahLihatPembakarHari2;
    public bool PernahBukaToko => _pernahBukaToko;
    public bool TutorialAktif => _tutorialAktif;
    public bool SedangMisiMenujuHutan => (_cutsceneIntroSelesai && !_sudahTemukanKebakaran) || _menungguEventPembakarHari2;
    public bool SedangMisiHariKedua => _menungguEventPembakarHari2;

    private enum TargetFokusCutscene
    {
        OtomatisPembicara = 0,
        KepalaDesa = 1,
        Pemain = 2,
        PelakuPembakar = 3,
        PohonTerbakar = 4
    }

    private struct BarisDialog
    {
        public string pembicara;
        public Color warnaPembicara;
        public string isi;
        public TargetFokusCutscene targetFokus;
    }

    private static readonly BarisDialog[] DialogIntro =
    {
        new BarisDialog
        {
            pembicara = "KEPALA DESA",
            warnaPembicara = new Color(1.0f, 0.80f, 0.30f, 1f),
            isi = "Selamat pagi, Nak! Syukurlah kamu sudah siap. Desa kita butuh bantuanmu pagi ini."
        },
        new BarisDialog
        {
            pembicara = "KEPALA DESA",
            warnaPembicara = new Color(1.0f, 0.80f, 0.30f, 1f),
            isi = "Kemarin warga meninggalkan Jaring Desa di tepi sungai di balik tengah hutan. Tolong bantu masuk ke tengah hutan menuju sungai dan ambilkan Jaring itu, ya."
        },
        new BarisDialog
        {
            pembicara = "PEMAIN (RANGER)",
            warnaPembicara = new Color(0.42f, 0.88f, 1.0f, 1f),
            isi = "Baik, Pak Kepala Desa! Saya akan segera masuk ke tengah hutan menuju sungai untuk mencari dan mengambil Jaring itu."
        },
        new BarisDialog
        {
            pembicara = "KEPALA DESA",
            warnaPembicara = new Color(1.0f, 0.80f, 0.30f, 1f),
            isi = "Hati-hati di perjalanan. Musim kemarau kali ini sangat kering dan angin bertiup cukup kencang di dalam hutan."
        },
        new BarisDialog
        {
            pembicara = "KEPALA DESA",
            warnaPembicara = new Color(1.0f, 0.56f, 0.28f, 1f),
            isi = "Ingat satu aturan penting: kamu HARUS kembali ke Desa sebelum pukul 19:00 malam! Jika lewat jam 7 malam masih di hutan, kamu akan tersesat dan kehilangan semua uang serta gear yang dibawa."
        },
        new BarisDialog
        {
            pembicara = "KEPALA DESA",
            warnaPembicara = new Color(1.0f, 0.80f, 0.30f, 1f),
            isi = "Oh iya, bawa juga Ember Air dan Cangkul ini sebagai bekalmu di perjalanan — siapa tahu kamu membutuhkannya saat berada di hutan."
        },
        new BarisDialog
        {
            pembicara = "PEMAIN (RANGER)",
            warnaPembicara = new Color(0.42f, 0.88f, 1.0f, 1f),
            isi = "Terima kasih, Pak Kepala Desa! Ember Air dan Cangkul sudah saya simpan. Saya pasti kembali sebelum jam 19:00 — saya berangkat sekarang!"
        }
    };

    private static readonly BarisDialog[] DialogPagiHariKedua =
    {
        new BarisDialog
        {
            pembicara = "KEPALA DESA",
            warnaPembicara = new Color(1.0f, 0.80f, 0.30f, 1f),
            isi = "Selamat pagi, Nak! Syukurlah kamu sudah beristirahat. Tadi malam beberapa warga melihat cahaya obor mencurigakan dan mencium bau bensin dari arah tengah hutan!"
        },
        new BarisDialog
        {
            pembicara = "KEPALA DESA",
            warnaPembicara = new Color(1.0f, 0.62f, 0.28f, 1f),
            isi = "Aku curiga kebakaran kemarin bukan karena musim kemarau biasa... Tolong segera pergi ke tengah hutan untuk menyelidiki apa yang sebenarnya terjadi di sana!"
        },
        new BarisDialog
        {
            pembicara = "PEMAIN (RANGER)",
            warnaPembicara = new Color(0.42f, 0.88f, 1.0f, 1f),
            isi = "Siap, Pak Kepala Desa! Saya akan langsung memeriksa ke dalam hutan sekarang — dan tentu saya akan kembali ke Desa sebelum pukul 19:00!"
        }
    };

    private static readonly BarisDialog[] DialogPembakarHutanHari2 =
    {
        new BarisDialog
        {
            pembicara = "PEMAIN (RANGER)",
            warnaPembicara = new Color(0.42f, 0.88f, 1.0f, 1f),
            isi = "Hei!! Siapa di sana?! Tunggu... kenapa orang itu membawa obor api dan jerigen bensin di tengah hutan?!"
        },
        new BarisDialog
        {
            pembicara = "PELAKU PEMBAKAR HUTAN",
            warnaPembicara = new Color(1.0f, 0.32f, 0.24f, 1f),
            isi = "Hehehe... akhirnya hutan tua ini akan habis terbakar rata dengan tanah! Rasakan kobaran api ini!!"
        },
        new BarisDialog
        {
            pembicara = "PEMAIN (RANGER)",
            warnaPembicara = new Color(1.0f, 0.68f, 0.24f, 1f),
            isi = "BERHENTI!! JANGAN BAKAR HUTANNYA!!"
        },
        new BarisDialog
        {
            pembicara = "PELAKU PEMBAKAR HUTAN",
            warnaPembicara = new Color(1.0f, 0.32f, 0.24f, 1f),
            isi = "Sial, ada penjaga hutan! Kabur dulu — urus saja titik-titik api yang makin banyak ini sendirian!!"
        },
        new BarisDialog
        {
            pembicara = "PEMAIN (RANGER)",
            warnaPembicara = new Color(0.42f, 0.88f, 1.0f, 1f),
            isi = "Dia kabur ke dalam hutan!! Dan kebakaran sekarang jauh lebih banyak dari kemarin! Aku harus segera memadamkan api dan menyelamatkan satwa sebelum jam 19:00!",
            targetFokus = TargetFokusCutscene.PohonTerbakar
        }
    };

    private static readonly BarisDialog[] DialogTemukanApi =
    {
        new BarisDialog
        {
            pembicara = "PEMAIN (RANGER)",
            warnaPembicara = new Color(0.32f, 0.92f, 0.78f, 1f),
            isi = "Syukurlah! Jaring yang diminta Kepala Desa sudah kutemukan di tepi sungai!",
            targetFokus = TargetFokusCutscene.Pemain
        },
        new BarisDialog
        {
            pembicara = "PEMAIN (RANGER)",
            warnaPembicara = new Color(1.0f, 0.45f, 0.25f, 1f),
            isi = "Tunggu dulu... bau asap apa ini?! Astaga!! Ada kepulan asap tebal dan TITIK KEBAKARAN di tengah hutan! Api mulai membakar pepohonan dan tanah gambut!",
            targetFokus = TargetFokusCutscene.PohonTerbakar
        },
        new BarisDialog
        {
            pembicara = "PEMAIN (RANGER)",
            warnaPembicara = new Color(0.42f, 0.88f, 1.0f, 1f),
            isi = "Aku harus segera mencari alat pemadam (APAR, Ember Air, Cangkul), memadamkan api, menyelamatkan hewan hutan dengan Jaring ini, lalu kembali ke Desa sebelum jam 19:00!",
            targetFokus = TargetFokusCutscene.Pemain
        }
    };

    private enum ModeCutscene
    {
        TidakAda = 0,
        IntroKepalaDesa = 1,
        PenemuanKebakaran = 2,
        LaporanKepalaDesa = 3,
        BriefingHariKedua = 4,
        PembakarHutanHari2 = 5
    }

    private bool _cutsceneSedangJalan;
    private ModeCutscene _modeCutsceneAktif = ModeCutscene.TidakAda;
    private bool _cutsceneIntroSelesai;
    private bool _sudahTemukanKebakaran;
    private bool _menungguEventPembakarHari2;
    private bool _sudahLihatPembakarHari2;
    private bool _apiHari2SudahDinyalakan;
    private bool _pembakarSedangKabur;
    private bool _tutorialAktif;
    private bool _tutorialDilewati;
    private int _langkahTutorial;
    private bool _pernahBukaToko;

    private BarisDialog[] _dialogAktif;
    private int _indexDialog;
    private float _waktuBarisMulai;
    private bool _barisSelesaiKetik;

    // Target Jaring/Sungai, Pelaku Pembakar Hutan, & Kamera Cutscene
    private Vector3 _posisiTargetJaringSungai;
    private Vector3 _posisiApiFokusCutscene;
    private Vector3 _posisiTargetPembakarHari2;
    private GameObject _npcPembakarHutan;
    private RigKarakterLowPoly _rigPembakar;
    private Vector3 _posisiBadanPembakarDasar;
    private Transform _pembakarLenganKanan;
    private Transform _pembakarLenganKiri;
    private Transform _pembakarKakiKiri;
    private Transform _pembakarKakiKanan;
    private GameObject _oborPembakar;
    private Vector3 _arahKaburPembakar;
    private float _faseLariPembakar;
    private Camera _kameraCutscene;
    private Camera _kameraPemain;
    private Transform _playerTransform;
    private PlayerCharacterVisual3D _playerVisual3D;
    private TargetFokusCutscene _fokusKameraTerakhir = TargetFokusCutscene.OtomatisPembicara;
    private bool _kameraPerluPotongCepat = true;
    private float _waktuMulaiShotSaatIni;

    // UI Cutscene & Tutorial
    private Canvas _canvas;
    private Font _fontUtama;
    private readonly List<Texture2D> _teksturRuntime = new List<Texture2D>(4);
    private readonly List<Sprite> _spriteRuntime = new List<Sprite>(4);
    private Sprite _spriteKotakBulat;
    private Sprite _spriteBorderBulat;

    // Panel Cutscene
    private GameObject _panelCutscene;
    private Text _teksHeaderCutscene;
    private Text _teksPembicara;
    private Text _teksIsiDialog;
    private Text _teksProgresDialog;
    private Image _borderDialog;

    // Panel Misi Menuju Hutan (sebelum ketemu api)
    private GameObject _panelMisiHutan;
    private Text _teksMisiHutanJudul;
    private Text _teksMisiHutanJarak;

    // Panel Tutorial Interaktif (muncul setelah ketemu api)
    private GameObject _panelTutorial;
    private Text _teksTutorialLangkah;
    private Text _teksTutorialJudul;
    private Text _teksTutorialIsi;
    private Text _teksTutorialProgres;

    public static StoryCutsceneAndTutorialManager PastikanTersedia()
    {
        if (Instance != null) return Instance;

        StoryCutsceneAndTutorialManager existing = FindAnyObjectByType<StoryCutsceneAndTutorialManager>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("StoryCutsceneTutorial_Manager");
        Instance = go.AddComponent<StoryCutsceneAndTutorialManager>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        SiapkanAsetUI();
        BangunUICutsceneDanTutorial();
        SembunyikanSemuaPanel();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_kameraCutscene != null) Destroy(_kameraCutscene.gameObject);
        if (_npcPembakarHutan != null) Destroy(_npcPembakarHutan);
        for (int i = 0; i < _spriteRuntime.Count; i++)
            if (_spriteRuntime[i] != null) Destroy(_spriteRuntime[i]);
        for (int i = 0; i < _teksturRuntime.Count; i++)
            if (_teksturRuntime[i] != null) Destroy(_teksturRuntime[i]);
        _spriteRuntime.Clear();
        _teksturRuntime.Clear();
    }

    public void ResetStorySesiBaru()
    {
        _cutsceneSedangJalan = false;
        _modeCutsceneAktif = ModeCutscene.TidakAda;
        _cutsceneIntroSelesai = false;
        _sudahTemukanKebakaran = false;
        _menungguEventPembakarHari2 = false;
        _sudahLihatPembakarHari2 = false;
        _apiHari2SudahDinyalakan = false;
        _pembakarSedangKabur = false;
        _tutorialAktif = false;
        _tutorialDilewati = false;
        _langkahTutorial = 0;
        _pernahBukaToko = false;

        HapusNpcPembakarHutan();
        AturKameraCutscene(false);
        SembunyikanSemuaPanel();
        PerbaruiPosisiTargetJaringSungai();
    }

    /// <summary>
    /// Memulai Cutscene Pagi Hari ke-2 dari Kepala Desa untuk menyuruh pemain menyelidiki hutan
    /// (kebakaran belum muncul dulu sampai pemain memergoki pelaku pembakar hutan!).
    /// </summary>
    public void MulaiCutsceneHariKedua()
    {
        _menungguEventPembakarHari2 = false;
        _sudahLihatPembakarHari2 = false;
        _apiHari2SudahDinyalakan = false;
        _pembakarSedangKabur = false;
        HapusNpcPembakarHutan();

        // Tentukan titik pertemuan pelaku pembakar di tengah hutan (sekitar antara Desa & Sungai)
        PerbaruiPosisiTargetJaringSungai();
        DayCycleEconomyManager econ = DayCycleEconomyManager.PastikanTersedia();
        Vector3 desa = econ.PusatDesa;
        Vector3 tengah = Vector3.Lerp(desa, _posisiTargetJaringSungai, 0.62f);
        tengah.y = DayCycleEconomyManager.SampleTinggiTerrain(tengah.x, tengah.z, desa.y);
        if (tengah.y < 9.2f) tengah.y = 9.5f;
        _posisiTargetPembakarHari2 = tengah;

        MulaiUrutanDialog(DialogPagiHariKedua, ModeCutscene.BriefingHariKedua);
    }

    public void TandaiPernahBukaToko()
    {
        _pernahBukaToko = true;
    }

    /// <summary>
    /// Memulai Cutscene Intro percakapan Kepala Desa & Pemain saat tombol MULAI PERMAINAN ditekan.
    /// </summary>
    public void MulaiCutsceneIntro()
    {
        // Pastikan pemain & ekonomi sudah di posisi Desa, Hari 1 pukul 06:00, dan api masih belum menyala
        DayCycleEconomyManager econ = DayCycleEconomyManager.PastikanTersedia();
        econ.ResetSesiBaru();
        econ.TeleportPemainKeDesa();

        RandomFlammableTreeSpawner spawner = FindAnyObjectByType<RandomFlammableTreeSpawner>();
        if (spawner != null)
        {
            spawner.tundaSpawnAwalUntukStory = true;
            spawner.SembunyikanSemuaApiSementara();
        }

        _cutsceneIntroSelesai = false;
        _sudahTemukanKebakaran = false;
        _tutorialAktif = false;
        _tutorialDilewati = false;

        MulaiUrutanDialog(DialogIntro, ModeCutscene.IntroKepalaDesa);
    }

    /// <summary>
    /// Memulai Cutscene Percakapan Laporan langsung bersama Kepala Desa sebelum masuk ke Scene Perhitungan Penghasilan.
    /// </summary>
    public void MulaiCutsceneLaporanKepalaDesa()
    {
        if (_cutsceneSedangJalan) return;

        DayCycleEconomyManager econ = DayCycleEconomyManager.PastikanTersedia();
        int hariKe = econ.HariKe;
        int apiHariIni = econ.ApiDipadamkanHariIni;
        int jinakHariIni = econ.HewanJinakHariIni;
        int buasHariIni = econ.HewanBuasHariIni;
        int totalHewan = jinakHariIni + buasHariIni;

        string laporanPemain;
        string tanggapanKades;

        if (hariKe == 1)
        {
            laporanPemain = apiHariIni > 0
                ? $"Pak Kepala Desa, tadi saat mengambil Jaring di tepi sungai, saya menemukan titik kebakaran di tengah hutan! Saya sudah berhasil memadamkan {apiHariIni} titik api dan menyelamatkan {totalHewan} satwa hutan."
                : "Pak Kepala Desa, gawat! Tadi saat mengambil Jaring di tepi sungai, saya melihat titik kebakaran di tengah hutan! Saya belum sempat memadamkannya, tapi harus segera kembali sebelum malam.";

            tanggapanKades = apiHariIni > 0
                ? "Astaga, hutan kita benar-benar mulai terancam kebakaran! Kerja cepatmu sangat membantu, Nak. Mulai besok pasti akan muncul lebih banyak titik api di hutan — bersiaplah dan gunakan peralatan dari Toko Desa!"
                : "Astaga, kabar yang sangat mengkhawatirkan! Untung kamu pulang dengan selamat sebelum jam 19:00. Besok pagi kita harus segera bertindak sebelum apinya meluas ke seluruh hutan!";
        }
        else
        {
            laporanPemain = (apiHariIni > 0 || totalHewan > 0)
                ? $"Lapor, Pak Kepala Desa! Hari ke-{hariKe} ini saya berhasil memadamkan {apiHariIni} titik kebakaran dan menyelamatkan/mengamankan {totalHewan} satwa hutan sebelum malam tiba."
                : $"Lapor, Pak Kepala Desa! Saya kembali ke Desa tepat waktu pada Hari ke-{hariKe} untuk beristirahat dan bersiap menghadapi tugas esok hari.";

            tanggapanKades = (apiHariIni > 0 || totalHewan > 0)
                ? "Luar biasa, Nak! Warga desa sangat berterima kasih atas perjuanganmu menjaga hutan dan satwa hari ini."
                : "Baiklah, Nak. Keselamatanmu yang paling utama — pastikan kamu melengkapi gear di Toko Desa untuk besok.";
        }

        BarisDialog[] dialogLaporan =
        {
            new BarisDialog
            {
                pembicara = "KEPALA DESA",
                warnaPembicara = new Color(1.0f, 0.80f, 0.30f, 1f),
                isi = $"Selamat datang kembali, Nak! Syukurlah kamu sudah sampai di Desa sebelum malam. Bagaimana laporan tugasmu di Hari ke-{hariKe} ini?"
            },
            new BarisDialog
            {
                pembicara = "PEMAIN (RANGER)",
                warnaPembicara = new Color(0.42f, 0.88f, 1.0f, 1f),
                isi = laporanPemain
            },
            new BarisDialog
            {
                pembicara = "KEPALA DESA",
                warnaPembicara = new Color(1.0f, 0.80f, 0.30f, 1f),
                isi = tanggapanKades
            },
            new BarisDialog
            {
                pembicara = "KEPALA DESA",
                warnaPembicara = new Color(1.0f, 0.86f, 0.34f, 1f),
                isi = $"Baik, mari kita hitung rincian penghasilan koinmu untuk Hari ke-{hariKe} ini!"
            }
        };

        MulaiUrutanDialog(dialogLaporan, ModeCutscene.LaporanKepalaDesa);
    }

    private void MulaiUrutanDialog(BarisDialog[] daftar, ModeCutscene mode)
    {
        _dialogAktif = daftar;
        _indexDialog = 0;
        _modeCutsceneAktif = mode;
        _cutsceneSedangJalan = true;

        PlayerHotbar.Instance?.HentikanAksiSaatMenuTerbuka();
        PlayerInventorySystem.Instance?.TutupInventory(false);
        VillageShopSystem.Instance?.TutupToko(false);
        WorldMapSystem.Instance?.TutupPetaJikaTerbuka(false);

        if (PlayerHUD.Instance != null)
        {
            PlayerHUD.Instance.SetHudTampil(false);
        }

        if (_panelMisiHutan != null) _panelMisiHutan.SetActive(false);
        if (_panelTutorial != null) _panelTutorial.SetActive(false);
        if (_panelCutscene != null) _panelCutscene.SetActive(true);

        if (_teksHeaderCutscene != null)
        {
            if (mode == ModeCutscene.IntroKepalaDesa)
            {
                _teksHeaderCutscene.text = "PROLOG CERITA  •  DESA RIMBA";
                _teksHeaderCutscene.color = new Color(0.98f, 0.80f, 0.34f, 0.96f);
            }
            else if (mode == ModeCutscene.PenemuanKebakaran)
            {
                _teksHeaderCutscene.text = "KEJADIAN DARURAT  •  KEBAKARAN HUTAN";
                _teksHeaderCutscene.color = new Color(1.0f, 0.44f, 0.24f, 0.98f);
            }
            else if (mode == ModeCutscene.BriefingHariKedua)
            {
                _teksHeaderCutscene.text = "HARI KE-2  •  PENGARAHAN KEPALA DESA";
                _teksHeaderCutscene.color = new Color(1.0f, 0.84f, 0.36f, 0.98f);
            }
            else if (mode == ModeCutscene.PembakarHutanHari2)
            {
                _teksHeaderCutscene.text = "PERINGATAN  •  PELAKU PEMBAKAR HUTAN TERPERGOK!";
                _teksHeaderCutscene.color = new Color(1.0f, 0.34f, 0.24f, 0.98f);
            }
            else
            {
                _teksHeaderCutscene.text = "LAPORAN HARIAN  •  PERCAKAPAN KEPALA DESA";
                _teksHeaderCutscene.color = new Color(0.54f, 0.94f, 0.62f, 0.98f);
            }
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        _fokusKameraTerakhir = TargetFokusCutscene.OtomatisPembicara;
        _kameraPerluPotongCepat = true;
        _waktuMulaiShotSaatIni = Time.unscaledTime;

        SiapkanPosisiKarakterUntukCutscene(mode);
        AturKameraCutscene(true);

        TampilkanBarisDialog(0);
    }

    private void TampilkanBarisDialog(int idx)
    {
        if (_dialogAktif == null || idx < 0 || idx >= _dialogAktif.Length)
        {
            AkhiriCutsceneSaatIni();
            return;
        }

        _indexDialog = idx;
        _waktuBarisMulai = Time.unscaledTime;
        _barisSelesaiKetik = false;

        BarisDialog b = _dialogAktif[idx];
        if (_teksPembicara != null)
        {
            _teksPembicara.text = b.pembicara;
            _teksPembicara.color = b.warnaPembicara;
        }
        if (_borderDialog != null)
        {
            _borderDialog.color = new Color(b.warnaPembicara.r, b.warnaPembicara.g, b.warnaPembicara.b, 0.72f);
        }
        if (_teksIsiDialog != null) _teksIsiDialog.text = "";
        if (_teksProgresDialog != null)
        {
            _teksProgresDialog.text = $"{idx + 1} / {_dialogAktif.Length}   •   Tekan [SPACE] / Klik untuk lanjut";
        }

        // Aksi dramatis real-time saat Cutscene Pelaku Pembakar Hutan di Hari 2!
        if (_modeCutsceneAktif == ModeCutscene.PembakarHutanHari2)
        {
            if (idx == 1 && !_apiHari2SudahDinyalakan)
            {
                // Pelaku membakar hutan -> titik api langsung meletus makin banyak!
                NyalakanApiBesarOlehPembakar();
            }
            else if (idx == 3 && !_pembakarSedangKabur)
            {
                // Setelah hutan terbakar -> pelaku langsung kabur berlari cepat ke dalam hutan!
                MulaiPelakuKabur();
            }
        }

        TargetFokusCutscene fokusBaru = TentukanTargetFokusBarisAktif();
        if (fokusBaru != _fokusKameraTerakhir)
        {
            _fokusKameraTerakhir = fokusBaru;
            _kameraPerluPotongCepat = true;
            _waktuMulaiShotSaatIni = Time.unscaledTime;
        }
        PerbaruiAnimasiKameraCutscene();
    }

    public void LanjutBarisDialog()
    {
        if (!_cutsceneSedangJalan || _dialogAktif == null) return;

        GameAudioManager.Instance?.MainkanUiKlik(false);

        if (!_barisSelesaiKetik)
        {
            _barisSelesaiKetik = true;
            if (_teksIsiDialog != null) _teksIsiDialog.text = _dialogAktif[_indexDialog].isi;
            return;
        }

        if (_indexDialog + 1 < _dialogAktif.Length)
        {
            TampilkanBarisDialog(_indexDialog + 1);
        }
        else
        {
            AkhiriCutsceneSaatIni();
        }
    }

    public void LewatiCutscene()
    {
        if (!_cutsceneSedangJalan) return;
        GameAudioManager.Instance?.MainkanUiKlik(true);
        AkhiriCutsceneSaatIni();
    }

    private void AkhiriCutsceneSaatIni()
    {
        ModeCutscene modeSelesai = _modeCutsceneAktif;
        _cutsceneSedangJalan = false;
        _modeCutsceneAktif = ModeCutscene.TidakAda;

        if (_panelCutscene != null) _panelCutscene.SetActive(false);
        AturKameraCutscene(false);

        if (modeSelesai == ModeCutscene.LaporanKepalaDesa)
        {
            // Langsung masuk ke Scene Perhitungan Penghasilan hari itu!
            DayCycleEconomyManager.PastikanTersedia().SelesaikanHariDiDesa();
            return;
        }

        if (PlayerHUD.Instance != null)
        {
            PlayerHUD.Instance.SetHudTampil(true);
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        GameMenuController.Instance?.BlokirKlikAlatSementara(0.25f);

        if (modeSelesai == ModeCutscene.IntroKepalaDesa)
        {
            _cutsceneIntroSelesai = true;
            BerikanBekalEmberDanCangkulDariKades();
            PerbaruiPosisiTargetJaringSungai();
            if (_panelMisiHutan != null) _panelMisiHutan.SetActive(true);

            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "BEKAL DARI PAK KADES: EMBER AIR & CANGKUL!",
                "Masuk ke tengah hutan menuju Sungai untuk mengambil Jaring (kembali sebelum 19:00)",
                new Color(0.98f, 0.84f, 0.36f, 1f),
                5.2f
            );
        }
        else if (modeSelesai == ModeCutscene.PenemuanKebakaran)
        {
            // Baru selesai cutscene penemuan kebakaran -> aktifkan Tutorial Bermain!
            MulaiTutorialBermain();
        }
        else if (modeSelesai == ModeCutscene.BriefingHariKedua)
        {
            _menungguEventPembakarHari2 = true;
            if (_panelMisiHutan != null) _panelMisiHutan.SetActive(true);

            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "MISI HARI KE-2 DIMULAI!",
                "Masuk ke tengah hutan untuk menyelidiki pelaku pembakaran (kembali sebelum 19:00)",
                new Color(1.0f, 0.78f, 0.30f, 1f),
                4.8f
            );
        }
        else if (modeSelesai == ModeCutscene.PembakarHutanHari2)
        {
            // Pastikan api besar tetap menyala meskipun cutscene di-skip, dan bersihkan pelaku yang sudah kabur
            if (!_apiHari2SudahDinyalakan)
            {
                NyalakanApiBesarOlehPembakar();
            }
            HapusNpcPembakarHutan();

            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "PELAKU KABUR — KEBAKARAN MELUAS!",
                "Titik api makin banyak di seluruh hutan! Padamkan api & kembali ke Desa sebelum 19:00!",
                new Color(1.0f, 0.36f, 0.24f, 1f),
                4.8f
            );
        }
    }

    private static void BerikanBekalEmberDanCangkulDariKades()
    {
        PlayerHotbar hb = PlayerHotbar.Instance;
        if (hb == null) return;

        if (hb.CariIndexSlotBerdasarkanJenis(JenisItemTangan.EmberAir) < 0)
        {
            hb.TambahItemDariShop(JenisItemTangan.EmberAir, "Ember Air", new Color(0.28f, 0.78f, 0.98f, 1f), true, 100f);
        }
        if (hb.CariIndexSlotBerdasarkanJenis(JenisItemTangan.Cangkul) < 0)
        {
            hb.TambahItemDariShop(JenisItemTangan.Cangkul, "Cangkul", new Color(0.94f, 0.68f, 0.24f, 1f), false, 100f);
        }
        hb.PilihSlot(0);
    }

    private void PicuPenemuanKebakaranDiHutan()
    {
        if (_sudahTemukanKebakaran) return;
        _sudahTemukanKebakaran = true;

        if (_panelMisiHutan != null) _panelMisiHutan.SetActive(false);

        // Khusus Hari 1: hanya munculkan TEPAT 1 titik kebakaran!
        Vector3 acuanApi = _playerTransform != null ? _playerTransform.position : _posisiTargetJaringSungai;
        RandomFlammableTreeSpawner spawner = FindAnyObjectByType<RandomFlammableTreeSpawner>();
        if (spawner != null)
        {
            spawner.tundaSpawnAwalUntukStory = false;
            spawner.SpawnSatuTitikApiHariPertama(acuanApi);
        }

        // Cari pohon terbakar tunggal tersebut untuk disorot kamera cutscene kebakaran
        _posisiApiFokusCutscene = CariPosisiApiTerdekatUntukCutscene();

        GameAudioManager.Instance?.MainkanSentuhApi();
        MulaiUrutanDialog(DialogTemukanApi, ModeCutscene.PenemuanKebakaran);
    }

    private void MulaiTutorialBermain()
    {
        _tutorialAktif = true;
        _tutorialDilewati = false;
        _langkahTutorial = 0;

        if (_panelTutorial != null) _panelTutorial.SetActive(true);
        SegarkanTampilanTutorial();

        PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
            "TUTORIAL PEMADAMAN DIMULAI!",
            "Ikuti panduan di sisi kanan layar (tekan [T] untuk menyembunyikan)",
            new Color(1.0f, 0.64f, 0.22f, 1f),
            4.0f
        );
    }

    private void Update()
    {
        // 1. Update Cutscene (efek ketik, animasi karakter & pelaku pembakar, kamera sorot pembicara, & input lanjut)
        if (_cutsceneSedangJalan)
        {
            float dtCutscene = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            PerbaruiAnimasiKarakterCutscene(dtCutscene);
            PerbaruiAnimasiPelakuPembakar(dtCutscene);
            PerbaruiAnimasiKameraCutscene();
            PerbaruiEfekKetikDialog();
            BacaInputCutscene();
            return;
        }

        if (!GameMenuController.IsGameplayActive)
        {
            if (_panelMisiHutan != null && _panelMisiHutan.activeSelf) _panelMisiHutan.SetActive(false);
            if (_panelTutorial != null && _panelTutorial.activeSelf) _panelTutorial.SetActive(false);
            return;
        }

        if (_playerTransform == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) _playerTransform = pm.transform;
        }

        // 2. Fase menuju hutan sebelum kebakaran muncul (Hari 1)
        if (_cutsceneIntroSelesai && !_sudahTemukanKebakaran)
        {
            if (_panelMisiHutan != null && !_panelMisiHutan.activeSelf)
            {
                _panelMisiHutan.SetActive(true);
            }
            CekPemainMasukHutan();
            return;
        }

        // 2b. Fase menyelidiki tengah hutan di Hari 2 sebelum memergoki pelaku pembakar hutan
        if (_menungguEventPembakarHari2 && !_sudahLihatPembakarHari2)
        {
            if (_panelMisiHutan != null && !_panelMisiHutan.activeSelf)
            {
                _panelMisiHutan.SetActive(true);
            }
            CekPemainPergokiPembakarHari2();
            return;
        }

        // 3. Fase Tutorial Interaktif setelah menemukan titik kebakaran
        if (_tutorialAktif && !_tutorialDilewati)
        {
            if (_panelTutorial != null && !_panelTutorial.activeSelf)
            {
                _panelTutorial.SetActive(true);
            }

            if (CekTombolLewatiTutorial())
            {
                _tutorialDilewati = true;
                if (_panelTutorial != null) _panelTutorial.SetActive(false);
                GameAudioManager.Instance?.MainkanUiKlik(true);
                return;
            }

            EvaluasiProgresTutorial();
        }
    }

    private void CekPemainMasukHutan()
    {
        if (_playerTransform == null) return;

        bool punyaJaring = ApakahPemainPunyaJaring();
        if (!punyaJaring)
        {
            PerbaruiPosisiTargetJaringSungai();
        }

        DayCycleEconomyManager econ = DayCycleEconomyManager.Instance;
        Vector3 pusatDesa = econ != null ? econ.PusatDesa : new Vector3(-198f, 12f, 182f);

        Vector2 pXZ = new Vector2(_playerTransform.position.x, _playerTransform.position.z);
        Vector2 desaXZ = new Vector2(pusatDesa.x, pusatDesa.z);
        Vector2 sungaiXZ = new Vector2(_posisiTargetJaringSungai.x, _posisiTargetJaringSungai.z);

        float jarakDariDesa = Vector2.Distance(pXZ, desaXZ);
        float jarakKeSungai = Vector2.Distance(pXZ, sungaiXZ);

        // Syarat lokasi: pemain sudah masuk jauh di tengah hutan menuju sungai
        bool sudahDiTengahHutanMenujuSungai = jarakDariDesa >= 85f && (jarakKeSungai <= 72f || jarakKeSungai < jarakDariDesa);

        if (_teksMisiHutanJudul != null && _teksMisiHutanJarak != null)
        {
            if (!punyaJaring)
            {
                _teksMisiHutanJudul.text = "MISI KEPALA DESA: KE TENGAH HUTAN MENUJU SUNGAI & AMBIL JARING";
                _teksMisiHutanJarak.text = $"Jarak ke Jaring (Tepi Sungai): {Mathf.RoundToInt(jarakKeSungai)} m   •   Kembali ke Desa sebelum 19:00";
            }
            else
            {
                _teksMisiHutanJudul.text = "JARING DITEMUKAN! MASUK KE TENGAH HUTAN MENUJU SUNGAI";
                _teksMisiHutanJarak.text = $"Jarak ke area Sungai: {Mathf.RoundToInt(jarakKeSungai)} m   •   Kembali ke Desa sebelum 19:00";
            }
        }

        // Cutscene kebakaran hanya terpicu jika pemain SUDAH menemukan barang yang diminta (Jaring)
        // DAN sudah berada jauh di tengah hutan menuju sungai!
        if (punyaJaring && sudahDiTengahHutanMenujuSungai)
        {
            PicuPenemuanKebakaranDiHutan();
        }
    }

    private void CekPemainPergokiPembakarHari2()
    {
        if (_playerTransform == null) return;

        DayCycleEconomyManager econ = DayCycleEconomyManager.Instance;
        Vector3 pusatDesa = econ != null ? econ.PusatDesa : new Vector3(-198f, 12f, 182f);

        Vector2 pXZ = new Vector2(_playerTransform.position.x, _playerTransform.position.z);
        Vector2 desaXZ = new Vector2(pusatDesa.x, pusatDesa.z);
        Vector2 targetXZ = new Vector2(_posisiTargetPembakarHari2.x, _posisiTargetPembakarHari2.z);

        float jarakDariDesa = Vector2.Distance(pXZ, desaXZ);
        float jarakKeTarget = Vector2.Distance(pXZ, targetXZ);

        if (_teksMisiHutanJudul != null && _teksMisiHutanJarak != null)
        {
            _teksMisiHutanJudul.text = "MISI HARI 2: SELIDIKI TENGAH HUTAN — CARI PENYEBAB KEBAKARAN";
            _teksMisiHutanJarak.text = $"Jarak ke titik mencurigakan di Hutan: {Mathf.RoundToInt(jarakKeTarget)} m   •   Kembali sebelum 19:00";
        }

        // Begitu pemain sudah masuk ke tengah hutan di Hari 2 -> munculkan Cutscene Pelaku Pembakar Hutan!
        if (jarakDariDesa >= 78f || jarakKeTarget <= 36f)
        {
            PicuCutscenePembakarHutanHari2();
        }
    }

    private void PicuCutscenePembakarHutanHari2()
    {
        if (_sudahLihatPembakarHari2) return;
        _sudahLihatPembakarHari2 = true;
        _menungguEventPembakarHari2 = false;
        _apiHari2SudahDinyalakan = false;
        _pembakarSedangKabur = false;

        if (_panelMisiHutan != null) _panelMisiHutan.SetActive(false);

        // Tempatkan pelaku pembakar hutan ~16m di depan pandangan pemain di tengah hutan!
        Vector3 posPelaku = _posisiTargetPembakarHari2;
        if (_playerTransform != null)
        {
            Vector3 depan = new Vector3(_playerTransform.forward.x, 0f, _playerTransform.forward.z);
            if (depan.sqrMagnitude < 0.01f) depan = Vector3.forward;
            depan.Normalize();
            Vector3 kandidat = _playerTransform.position + depan * 16f;
            kandidat.x = Mathf.Clamp(kandidat.x, -210f, 210f);
            kandidat.z = Mathf.Clamp(kandidat.z, -210f, 210f);
            float yTanah = DayCycleEconomyManager.SampleTinggiTerrain(kandidat.x, kandidat.z, _playerTransform.position.y);
            if (yTanah > 8.9f)
            {
                posPelaku = new Vector3(kandidat.x, yTanah, kandidat.z);
            }
        }
        _posisiTargetPembakarHari2 = posPelaku;

        SpawnNpcPembakarHutan(posPelaku);
        MulaiUrutanDialog(DialogPembakarHutanHari2, ModeCutscene.PembakarHutanHari2);
    }

    private void NyalakanApiBesarOlehPembakar()
    {
        if (_apiHari2SudahDinyalakan) return;
        _apiHari2SudahDinyalakan = true;

        // Ayunkan tangan pembawa obor ke bawah
        if (_pembakarLenganKanan != null)
        {
            _pembakarLenganKanan.localRotation = Quaternion.Euler(-75f, 0f, -10f);
        }

        RandomFlammableTreeSpawner spawner = FindAnyObjectByType<RandomFlammableTreeSpawner>();
        if (spawner != null)
        {
            spawner.tundaSpawnAwalUntukStory = false;
            spawner.SpawnKebakaranBesarHariKedua(_posisiTargetPembakarHari2);
        }

        _posisiApiFokusCutscene = CariPosisiApiTerdekatUntukCutscene();
        GameAudioManager.Instance?.MainkanSentuhApi();
    }

    private void MulaiPelakuKabur()
    {
        _pembakarSedangKabur = true;
        _faseLariPembakar = 0f;

        if (_oborPembakar != null) _oborPembakar.SetActive(false);

        Vector3 dariPemain = _playerTransform != null
            ? (_posisiTargetPembakarHari2 - _playerTransform.position)
            : new Vector3(1f, 0f, -1f);
        dariPemain.y = 0f;
        _arahKaburPembakar = dariPemain.sqrMagnitude > 0.01f ? dariPemain.normalized : Vector3.forward;
        // Sedikit menyerong agar larinya tampak dramatis melintasi layar kamera
        _arahKaburPembakar = (Quaternion.Euler(0f, 28f, 0f) * _arahKaburPembakar).normalized;

        if (_npcPembakarHutan != null)
        {
            _npcPembakarHutan.transform.rotation = Quaternion.LookRotation(_arahKaburPembakar, Vector3.up);
        }
    }

    private void PerbaruiAnimasiPelakuPembakar(float dt)
    {
        if (_npcPembakarHutan == null || !_npcPembakarHutan.activeSelf) return;

        float t = Time.unscaledTime;

        // Efek kedip nyala obor yang hidup
        if (_rigPembakar.apiOborPivot != null && _oborPembakar != null && _oborPembakar.activeSelf)
        {
            float kedip = 0.90f + Mathf.Sin(t * 17f) * 0.14f + Mathf.Cos(t * 29f) * 0.06f;
            _rigPembakar.apiOborPivot.localScale = new Vector3(0.95f + Mathf.Sin(t * 13f) * 0.08f, kedip, 0.95f + Mathf.Cos(t * 15f) * 0.08f);
            if (_rigPembakar.lampuObor != null)
            {
                _rigPembakar.lampuObor.intensity = 6.2f + Mathf.Sin(t * 19f) * 1.4f;
            }
        }

        if (_pembakarSedangKabur)
        {
            _faseLariPembakar += dt * 16f;
            float ayun = Mathf.Sin(_faseLariPembakar) * 44f;
            float bob = Mathf.Abs(Mathf.Sin(_faseLariPembakar)) * 0.065f;

            if (_rigPembakar.badanPivot != null)
            {
                _rigPembakar.badanPivot.localPosition = _posisiBadanPembakarDasar + new Vector3(0f, bob, 0f);
                _rigPembakar.badanPivot.localRotation = Quaternion.Euler(14f, 0f, Mathf.Sin(_faseLariPembakar) * 3.5f);
            }
            if (_rigPembakar.kepalaPivot != null)
            {
                _rigPembakar.kepalaPivot.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            }
            if (_pembakarKakiKiri != null) _pembakarKakiKiri.localRotation = Quaternion.Euler(ayun, 0f, 0f);
            if (_pembakarKakiKanan != null) _pembakarKakiKanan.localRotation = Quaternion.Euler(-ayun, 0f, 0f);
            if (_pembakarLenganKiri != null) _pembakarLenganKiri.localRotation = Quaternion.Euler(-ayun * 0.9f, 0f, 8f);
            if (_pembakarLenganKanan != null) _pembakarLenganKanan.localRotation = Quaternion.Euler(ayun * 0.9f, 0f, -8f);

            Vector3 pos = _npcPembakarHutan.transform.position + _arahKaburPembakar * (14.5f * dt);
            pos.y = DayCycleEconomyManager.SampleTinggiTerrain(pos.x, pos.z, pos.y);
            _npcPembakarHutan.transform.position = pos;

            // Setelah lari jauh (>48m) menghilang di balik pepohonan
            if ((pos - _posisiTargetPembakarHari2).sqrMagnitude > 48f * 48f)
            {
                _npcPembakarHutan.SetActive(false);
            }
        }
        else
        {
            bool sedangBicara = TentukanTargetFokusBarisAktif() == TargetFokusCutscene.PelakuPembakar;
            float k = 1f - Mathf.Exp(-8.5f * dt);
            float napas = Mathf.Sin(t * 2.6f) * 0.015f;

            if (_rigPembakar.badanPivot != null)
            {
                float condong = sedangBicara ? 4.5f + Mathf.Sin(t * 5.8f) * 1.8f : 1.5f;
                float ayunB = sedangBicara ? Mathf.Sin(t * 4.0f) * 3.0f : 0f;
                _rigPembakar.badanPivot.localPosition = Vector3.Lerp(_rigPembakar.badanPivot.localPosition, _posisiBadanPembakarDasar + new Vector3(0f, napas, 0f), k);
                _rigPembakar.badanPivot.localRotation = Quaternion.Slerp(_rigPembakar.badanPivot.localRotation, Quaternion.Euler(condong, ayunB, 0f), k);
            }

            if (_rigPembakar.kepalaPivot != null)
            {
                float angguk = sedangBicara ? Mathf.Sin(t * 7.8f) * 5.5f : Mathf.Sin(t * 1.8f) * 1.6f;
                float miring = sedangBicara ? Mathf.Sin(t * 4.2f) * 4.2f : 0f;
                _rigPembakar.kepalaPivot.localRotation = Quaternion.Slerp(_rigPembakar.kepalaPivot.localRotation, Quaternion.Euler(angguk, 0f, miring), k);
            }

            if (_pembakarLenganKiri != null)
            {
                float gesturJerigen = sedangBicara ? -12f + Mathf.Sin(t * 4.2f) * 6f : -6f;
                _pembakarLenganKiri.localRotation = Quaternion.Slerp(_pembakarLenganKiri.localRotation, Quaternion.Euler(gesturJerigen, 0f, 8f), k);
            }

            if (_pembakarLenganKanan != null)
            {
                // Mengangkat obor menyala sambil tertawa jahat sebelum membakar
                float goyang = Mathf.Sin(t * 4.8f) * (sedangBicara ? 10f : 6f);
                float basePitch = _apiHari2SudahDinyalakan ? -46f : -112f;
                _pembakarLenganKanan.localRotation = Quaternion.Slerp(
                    _pembakarLenganKanan.localRotation,
                    Quaternion.Euler(basePitch + goyang, 0f, -12f),
                    k
                );
            }
        }
    }

    private void SpawnNpcPembakarHutan(Vector3 posTanah)
    {
        HapusNpcPembakarHutan();

        // Bangun model 3D Pelaku Pembakar Hutan bergaya Low-Poly Detail (seragam dengan Kades & Pemain)
        _rigPembakar = VillageNpcController.BangunModelKarakterLowPoly(
            "NPC_PembakarHutan_Cutscene",
            PeranNpcDesa.PelakuPembakar,
            posTanah,
            1.92f, // Sama tinggi dengan pemain & NPC lain (~3.7m)
            null,
            tambahColliderTubuh: false
        );

        GameObject root = _rigPembakar.root;
        if (_playerTransform != null)
        {
            Vector3 kePemain = _playerTransform.position - posTanah;
            kePemain.y = 0f;
            if (kePemain.sqrMagnitude > 0.01f)
            {
                root.transform.rotation = Quaternion.LookRotation(kePemain.normalized, Vector3.up);
            }
        }

        _posisiBadanPembakarDasar = _rigPembakar.badanPivot != null
            ? _rigPembakar.badanPivot.localPosition
            : new Vector3(0f, 0.82f, 0f);
        _pembakarKakiKiri = _rigPembakar.kakiKiriPivot;
        _pembakarKakiKanan = _rigPembakar.kakiKananPivot;
        _pembakarLenganKiri = _rigPembakar.lenganKiriPivot;
        _pembakarLenganKanan = _rigPembakar.lenganKananPivot;
        _oborPembakar = _rigPembakar.objekObor;
        _npcPembakarHutan = root;
    }

    private void HapusNpcPembakarHutan()
    {
        if (_npcPembakarHutan != null)
        {
            Destroy(_npcPembakarHutan);
            _npcPembakarHutan = null;
        }
        _rigPembakar = default;
        _pembakarLenganKanan = null;
        _pembakarLenganKiri = null;
        _pembakarKakiKiri = null;
        _pembakarKakiKanan = null;
        _oborPembakar = null;
    }

    private void EvaluasiProgresTutorial()
    {
        int totalApiPadam = FlammableTree.JumlahApiDipadamkan + PeatFire.JumlahApiGambutDipadamkan;
        int totalHewan = ForestAnimalAI.JumlahHewanDiselamatkan + ForestAnimalAI.JumlahHewanBuasDitangkap;
        bool punyaAlatPemadam = ApakahPemainPunyaAlatPemadam();
        int hariKe = DayCycleEconomyManager.Instance != null ? DayCycleEconomyManager.Instance.HariKe : 1;

        int langkahBaru = _langkahTutorial;
        if (_langkahTutorial == 0 && punyaAlatPemadam) langkahBaru = 1;
        else if (_langkahTutorial == 1 && totalApiPadam >= 1) langkahBaru = 2;
        else if (_langkahTutorial == 2 && totalHewan >= 1) langkahBaru = 3;
        else if (_langkahTutorial == 3 && hariKe >= 2) langkahBaru = 4;
        else if (_langkahTutorial == 4 && _pernahBukaToko)
        {
            _tutorialAktif = false;
            if (_panelTutorial != null) _panelTutorial.SetActive(false);
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "TUTORIAL SELESAI!",
                "Kamu sudah menguasai seluruh dasar pemadaman, penyelamatan, & toko desa!",
                new Color(0.32f, 0.94f, 0.56f, 1f),
                4.2f
            );
            return;
        }

        if (langkahBaru != _langkahTutorial)
        {
            _langkahTutorial = langkahBaru;
            GameAudioManager.Instance?.MainkanAmbilItem();
            SegarkanTampilanTutorial();
        }
    }

    private void SegarkanTampilanTutorial()
    {
        if (_teksTutorialLangkah == null) return;

        string[] judul =
        {
            "1. Ambil Peralatan Pemadam",
            "2. Padamkan Titik Kebakaran",
            "3. Selamatkan Satwa Hutan",
            "4. Kembali ke Desa (< 19:00)",
            "5. Belanja di Toko Desa"
        };

        string[] isi =
        {
            "Cari & tekan [E] untuk mengambil alat pemadam:\n• Cangkul di Desa  • Ember di Gubuk\n• Peta di Water Tower  • APAR di Hutan",
            "Pilih alat [1-5], arahkan ke api & tahan [Klik Kiri].\n• Api Pohon: APAR / Ember Air\n• Api Gambut: Gali dulu pakai Cangkul!",
            "Temukan satwa hutan berikon HIJAU.\nWajib gunakan Jaring (Klik Kiri / [E] saat memegang Jaring) untuk menyelamatkannya (+75 Koin).",
            "Pulanglah ke Zona Aman Desa sebelum pukul 19:00!\nBicara ke Kepala Desa [E] atau tunggu 19:00 di Desa untuk menerima Koin.",
            "Dekati Toko Peralatan Desa & tekan [E].\nBeli Masker Anti-Asap, Boot Tahan Panas, atau Nozzle APAR dengan Koinmu!"
        };

        int idx = Mathf.Clamp(_langkahTutorial, 0, judul.Length - 1);
        _teksTutorialLangkah.text = $"TUTORIAL BERMAIN  •  LANGKAH {idx + 1} / {judul.Length}";
        _teksTutorialJudul.text = judul[idx];
        _teksTutorialIsi.text = isi[idx];
        _teksTutorialProgres.text = "Tekan [T] untuk menyembunyikan tutorial";
    }

    private static bool ApakahPemainPunyaJaring()
    {
        if (PlayerHotbar.Instance != null && PlayerHotbar.Instance.CariIndexSlotBerdasarkanJenis(JenisItemTangan.Jaring) >= 0)
            return true;
        if (PlayerInventorySystem.Instance != null && PlayerInventorySystem.Instance.CariIndexTasBerdasarkanJenis(JenisItemTangan.Jaring) >= 0)
            return true;
        return false;
    }

    private static bool ApakahPemainPunyaAlatPemadam()
    {
        JenisItemTangan[] alatPemadam = { JenisItemTangan.AparPemadam, JenisItemTangan.EmberAir, JenisItemTangan.Cangkul };
        for (int i = 0; i < alatPemadam.Length; i++)
        {
            if (PlayerHotbar.Instance != null && PlayerHotbar.Instance.CariIndexSlotBerdasarkanJenis(alatPemadam[i]) >= 0)
                return true;
            if (PlayerInventorySystem.Instance != null && PlayerInventorySystem.Instance.CariIndexTasBerdasarkanJenis(alatPemadam[i]) >= 0)
                return true;
        }
        return false;
    }

    private void PerbaruiEfekKetikDialog()
    {
        if (_dialogAktif == null || _indexDialog < 0 || _indexDialog >= _dialogAktif.Length) return;
        if (_barisSelesaiKetik) return;

        string penuh = _dialogAktif[_indexDialog].isi;
        float elapsed = Time.unscaledTime - _waktuBarisMulai;
        int karakter = Mathf.FloorToInt(elapsed * 44f);
        if (karakter >= penuh.Length)
        {
            _barisSelesaiKetik = true;
            if (_teksIsiDialog != null) _teksIsiDialog.text = penuh;
        }
        else if (_teksIsiDialog != null)
        {
            _teksIsiDialog.text = penuh.Substring(0, Mathf.Max(0, karakter));
        }
    }

    private void BacaInputCutscene()
    {
        bool lanjut = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E);
        bool skip = Input.GetKeyDown(KeyCode.Escape);

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (!lanjut) lanjut = Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame;
            if (!skip) skip = Keyboard.current.escapeKey.wasPressedThisFrame;
        }
#endif

        if (skip)
        {
            LewatiCutscene();
        }
        else if (lanjut)
        {
            LanjutBarisDialog();
        }
    }

    private static bool CekTombolLewatiTutorial()
    {
        bool t = Input.GetKeyDown(KeyCode.T);
#if ENABLE_INPUT_SYSTEM
        if (!t && Keyboard.current != null) t = Keyboard.current.tKey.wasPressedThisFrame;
#endif
        return t;
    }

    // =========================================================================
    // PENATAAN POSISI KARAKTER, ANIMASI CUTSCENE, & KAMERA SOROT PEMBICARA / API
    // =========================================================================

    private void PastikanReferensiPemain()
    {
        if (_playerTransform == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) _playerTransform = pm.transform;
        }
        if (_playerVisual3D == null && _playerTransform != null)
        {
            _playerVisual3D = PlayerCharacterVisual3D.PastikanTersedia(_playerTransform.gameObject);
        }
    }

    private VillageNpcController DapatkanNpcKepalaDesa()
    {
        if (VillageShopSystem.Instance != null && VillageShopSystem.Instance.NpcKepalaDesa != null)
        {
            return VillageShopSystem.Instance.NpcKepalaDesa;
        }

        VillageNpcController[] semuaNpc = FindObjectsByType<VillageNpcController>(FindObjectsSortMode.None);
        for (int i = 0; i < semuaNpc.Length; i++)
        {
            if (semuaNpc[i] != null && semuaNpc[i].peran == PeranNpcDesa.KepalaDesa)
            {
                return semuaNpc[i];
            }
        }
        return null;
    }

    private TargetFokusCutscene TentukanTargetFokusBarisAktif()
    {
        if (_dialogAktif != null && _indexDialog >= 0 && _indexDialog < _dialogAktif.Length)
        {
            BarisDialog baris = _dialogAktif[_indexDialog];
            if (baris.targetFokus != TargetFokusCutscene.OtomatisPembicara)
            {
                return baris.targetFokus;
            }

            if (!string.IsNullOrEmpty(baris.pembicara))
            {
                if (baris.pembicara.IndexOf("KEPALA DESA", StringComparison.OrdinalIgnoreCase) >= 0)
                    return TargetFokusCutscene.KepalaDesa;
                if (baris.pembicara.IndexOf("PEMBAKAR", StringComparison.OrdinalIgnoreCase) >= 0)
                    return TargetFokusCutscene.PelakuPembakar;
                if (baris.pembicara.IndexOf("PEMAIN", StringComparison.OrdinalIgnoreCase) >= 0)
                    return TargetFokusCutscene.Pemain;
            }
        }

        if (_modeCutsceneAktif == ModeCutscene.PenemuanKebakaran)
            return TargetFokusCutscene.PohonTerbakar;
        if (_modeCutsceneAktif == ModeCutscene.PembakarHutanHari2)
            return TargetFokusCutscene.PelakuPembakar;
        return TargetFokusCutscene.KepalaDesa;
    }

    private void SiapkanPosisiKarakterUntukCutscene(ModeCutscene mode)
    {
        PastikanReferensiPemain();
        if (_playerTransform == null) return;

        if (mode == ModeCutscene.IntroKepalaDesa ||
            mode == ModeCutscene.BriefingHariKedua ||
            mode == ModeCutscene.LaporanKepalaDesa)
        {
            VillageNpcController kades = DapatkanNpcKepalaDesa();
            if (kades != null)
            {
                // Posisikan Pemain berdiri rapi ~4.8m di depan Pak Kades dan saling berhadapan
                Vector3 posKades = kades.transform.position;
                Vector3 depanKades = kades.transform.forward;
                depanKades.y = 0f;
                if (depanKades.sqrMagnitude < 0.01f)
                {
                    Vector3 pusat = DayCycleEconomyManager.Instance != null ? DayCycleEconomyManager.Instance.PusatDesa : posKades + Vector3.left * 5f;
                    depanKades = pusat - posKades;
                    depanKades.y = 0f;
                }
                if (depanKades.sqrMagnitude < 0.01f) depanKades = Vector3.forward;
                depanKades.Normalize();

                float[] variasiSudut = { 0f, 24f, -24f, 48f, -48f, 90f, -90f };
                Vector3 posBerdiri = posKades + depanKades * 4.8f;
                for (int i = 0; i < variasiSudut.Length; i++)
                {
                    Vector3 arahUji = Quaternion.Euler(0f, variasiSudut[i], 0f) * depanKades;
                    Vector3 kandidat = posKades + arahUji * 4.8f;
                    float yTanah = DayCycleEconomyManager.SampleTinggiTerrain(kandidat.x, kandidat.z, posKades.y);
                    Vector3 ujiBola = new Vector3(kandidat.x, yTanah + 2.0f, kandidat.z);
                    if (!Physics.CheckSphere(ujiBola, 0.72f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        posBerdiri = new Vector3(kandidat.x, yTanah, kandidat.z);
                        break;
                    }
                }

                CharacterController cc = _playerTransform.GetComponent<CharacterController>();
                float offsetKaki = cc != null ? (cc.height * 0.5f - cc.center.y) : 1.85f;
                float yFinal = DayCycleEconomyManager.SampleTinggiTerrain(posBerdiri.x, posBerdiri.z, posKades.y);

                if (cc != null) cc.enabled = false;
                _playerTransform.position = new Vector3(posBerdiri.x, yFinal + offsetKaki + 0.05f, posBerdiri.z);

                Vector3 keKades = posKades - _playerTransform.position;
                keKades.y = 0f;
                if (keKades.sqrMagnitude > 0.01f)
                {
                    _playerTransform.rotation = Quaternion.LookRotation(keKades.normalized, Vector3.up);
                    kades.transform.rotation = Quaternion.LookRotation(-keKades.normalized, Vector3.up);
                }

                if (cc != null) cc.enabled = true;
                Physics.SyncTransforms();
                SinkronkanMouseLookPemain();
            }
        }
        else if (mode == ModeCutscene.PenemuanKebakaran)
        {
            // Arahkan Pemain menghadap ke arah pohon yang sedang terbakar
            Vector3 keApi = _posisiApiFokusCutscene - _playerTransform.position;
            keApi.y = 0f;
            if (keApi.sqrMagnitude > 0.01f)
            {
                _playerTransform.rotation = Quaternion.LookRotation(keApi.normalized, Vector3.up);
                SinkronkanMouseLookPemain();
            }
        }
        else if (mode == ModeCutscene.PembakarHutanHari2 && _npcPembakarHutan != null)
        {
            // Arahkan Pemain & Pelaku Pembakar Hutan saling berhadapan
            Vector3 kePelaku = _npcPembakarHutan.transform.position - _playerTransform.position;
            kePelaku.y = 0f;
            if (kePelaku.sqrMagnitude > 0.01f)
            {
                _playerTransform.rotation = Quaternion.LookRotation(kePelaku.normalized, Vector3.up);
                _npcPembakarHutan.transform.rotation = Quaternion.LookRotation(-kePelaku.normalized, Vector3.up);
                SinkronkanMouseLookPemain();
            }
        }
    }

    private void SinkronkanMouseLookPemain()
    {
        if (_playerTransform == null) return;
        MouseMovement mm = _playerTransform.GetComponentInChildren<MouseMovement>();
        if (mm != null)
        {
            mm.SinkronkanRotasiDariTransform();
        }
    }

    private void PerbaruiAnimasiKarakterCutscene(float dt)
    {
        PastikanReferensiPemain();
        TargetFokusCutscene fokus = TentukanTargetFokusBarisAktif();

        bool kadesBicara = fokus == TargetFokusCutscene.KepalaDesa;
        bool pemainBicara = fokus == TargetFokusCutscene.Pemain;

        VillageNpcController kades = DapatkanNpcKepalaDesa();
        Vector3? posisiWajahPemain = _playerVisual3D != null ? _playerVisual3D.DapatkanPosisiWajahDunia() : (Vector3?)null;
        Vector3? posisiWajahKades = kades != null ? kades.DapatkanPosisiWajahDunia() : (Vector3?)null;

        if (kades != null &&
            (_modeCutsceneAktif == ModeCutscene.IntroKepalaDesa ||
             _modeCutsceneAktif == ModeCutscene.BriefingHariKedua ||
             _modeCutsceneAktif == ModeCutscene.LaporanKepalaDesa))
        {
            kades.PerbaruiAnimasiCutscene(dt, kadesBicara, posisiWajahPemain);
        }

        if (_playerVisual3D != null)
        {
            Vector3? titikTatapPemain = null;
            if (_modeCutsceneAktif == ModeCutscene.IntroKepalaDesa ||
                _modeCutsceneAktif == ModeCutscene.BriefingHariKedua ||
                _modeCutsceneAktif == ModeCutscene.LaporanKepalaDesa)
            {
                titikTatapPemain = posisiWajahKades;
            }
            else if (_modeCutsceneAktif == ModeCutscene.PembakarHutanHari2)
            {
                titikTatapPemain = (_npcPembakarHutan != null && _npcPembakarHutan.activeSelf)
                    ? DapatkanPosisiWajahPembakar()
                    : _posisiApiFokusCutscene + Vector3.up * 3.5f;
            }
            else if (_modeCutsceneAktif == ModeCutscene.PenemuanKebakaran)
            {
                titikTatapPemain = _posisiApiFokusCutscene + Vector3.up * 3.5f;
            }

            _playerVisual3D.PerbaruiAnimasiCutscene(dt, pemainBicara, titikTatapPemain);
        }
    }

    private Vector3 DapatkanPosisiWajahPembakar()
    {
        if (_rigPembakar.kepalaPivot != null)
        {
            return _rigPembakar.kepalaPivot.TransformPoint(new Vector3(0f, 0.17f, 0.06f));
        }
        if (_npcPembakarHutan != null)
        {
            return _npcPembakarHutan.transform.position + Vector3.up * 3.28f;
        }
        return _posisiTargetPembakarHari2 + Vector3.up * 3.28f;
    }

    private Vector3 DapatkanArahHadapPembakar()
    {
        Vector3 arah = _rigPembakar.kepalaPivot != null
            ? _rigPembakar.kepalaPivot.forward
            : (_npcPembakarHutan != null ? _npcPembakarHutan.transform.forward : Vector3.forward);
        arah.y = 0f;
        if (arah.sqrMagnitude < 0.001f && _npcPembakarHutan != null)
        {
            arah = _npcPembakarHutan.transform.forward;
            arah.y = 0f;
        }
        return arah.sqrMagnitude > 0.001f ? arah.normalized : Vector3.forward;
    }

    private void AturKameraCutscene(bool aktif)
    {
        PastikanReferensiPemain();

        if (_kameraPemain == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) _kameraPemain = pm.GetComponentInChildren<Camera>(true);
            if (_kameraPemain == null) _kameraPemain = Camera.main;
        }

        if (!aktif)
        {
            if (_kameraCutscene != null) _kameraCutscene.gameObject.SetActive(false);
            if (_kameraPemain != null) _kameraPemain.enabled = true;
            if (_playerVisual3D != null) _playerVisual3D.SetPaksaTampilUntukCutscene(false);
            return;
        }

        if (_kameraCutscene == null)
        {
            GameObject camObj = new GameObject("StoryCutscene_Camera");
            _kameraCutscene = camObj.AddComponent<Camera>();
            _kameraCutscene.depth = 18f;
            _kameraCutscene.fieldOfView = 44f;
            _kameraCutscene.nearClipPlane = 0.15f;
            _kameraCutscene.farClipPlane = 800f;

            UniversalAdditionalCameraData urp = _kameraCutscene.GetUniversalAdditionalCameraData();
            if (urp != null) urp.renderPostProcessing = true;
        }

        _kameraCutscene.gameObject.SetActive(true);
        if (_kameraPemain != null) _kameraPemain.enabled = false;
        if (_playerVisual3D != null) _playerVisual3D.SetPaksaTampilUntukCutscene(true);
        _kameraPerluPotongCepat = true;
        PerbaruiAnimasiKameraCutscene();
    }

    private void PerbaruiAnimasiKameraCutscene()
    {
        if (_kameraCutscene == null || !_kameraCutscene.gameObject.activeSelf) return;

        TargetFokusCutscene fokus = TentukanTargetFokusBarisAktif();
        float waktuShot = Mathf.Max(0f, Time.unscaledTime - _waktuMulaiShotSaatIni);
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        Vector3 targetPosKam;
        Vector3 targetTitikLihat;
        float targetFov;

        if (fokus == TargetFokusCutscene.KepalaDesa)
        {
            VillageNpcController kades = DapatkanNpcKepalaDesa();
            Vector3 posisiWajah = kades != null
                ? kades.DapatkanPosisiWajahDunia()
                : ((VillageShopSystem.Instance != null && VillageShopSystem.Instance.PosisiKepalaDesa != Vector3.zero
                    ? VillageShopSystem.Instance.PosisiKepalaDesa
                    : (DayCycleEconomyManager.Instance != null ? DayCycleEconomyManager.Instance.PusatDesa : new Vector3(-198f, 12f, 182f)))
                   + Vector3.up * 3.28f);
            Vector3 arahWajah = kades != null ? kades.DapatkanArahHadapWajahDunia() : Vector3.forward;

            HitungKameraPotretWajah(
                posisiWajah,
                arahWajah,
                kades != null ? kades.transform : null,
                jarakIdeal: 2.70f,
                sudutSampingDerajat: 15f,
                waktuShot: waktuShot,
                out targetPosKam,
                out targetTitikLihat
            );
            targetFov = 42f;
        }
        else if (fokus == TargetFokusCutscene.Pemain)
        {
            PastikanReferensiPemain();
            Vector3 posisiWajah = _playerVisual3D != null
                ? _playerVisual3D.DapatkanPosisiWajahDunia()
                : (_playerTransform != null ? _playerTransform.position + Vector3.up * 1.45f : Vector3.up * 3.2f);
            Vector3 arahWajah = _playerVisual3D != null
                ? _playerVisual3D.DapatkanArahHadapWajahDunia()
                : (_playerTransform != null ? _playerTransform.forward : Vector3.forward);

            // Sudut berlawanan (-15°) dari Pak Kades (+15°) agar terasa seperti dialog shot-reverse-shot sinematik
            HitungKameraPotretWajah(
                posisiWajah,
                arahWajah,
                _playerTransform,
                jarakIdeal: 2.65f,
                sudutSampingDerajat: -15f,
                waktuShot: waktuShot,
                out targetPosKam,
                out targetTitikLihat
            );
            targetFov = 42f;
        }
        else if (fokus == TargetFokusCutscene.PelakuPembakar)
        {
            if (_npcPembakarHutan == null || !_npcPembakarHutan.activeSelf)
            {
                // Bila pelaku sudah menghilang jauh ke dalam hutan, alihkan sorotan ke pohon terbakar!
                HitungKameraPohonTerbakar(waktuShot, out targetPosKam, out targetTitikLihat);
                targetFov = 50f;
            }
            else if (_pembakarSedangKabur)
            {
                // Saat pelaku kabur berlari cepat: perlebar shot & ikuti larinya ke dalam hutan!
                Vector3 titikPelaku = _npcPembakarHutan.transform.position + Vector3.up * 2.5f;
                Vector3 arahDariPelaku = _playerTransform != null
                    ? (_playerTransform.position - _posisiTargetPembakarHari2)
                    : -_arahKaburPembakar;
                arahDariPelaku.y = 0f;
                if (arahDariPelaku.sqrMagnitude < 0.01f) arahDariPelaku = Vector3.back;
                arahDariPelaku.Normalize();

                Vector3 kanan = Vector3.Cross(Vector3.up, arahDariPelaku);
                targetPosKam = _posisiTargetPembakarHari2 + arahDariPelaku * 7.8f + kanan * 2.6f + Vector3.up * 3.8f;
                float tanah = DayCycleEconomyManager.SampleTinggiTerrain(targetPosKam.x, targetPosKam.z, _posisiTargetPembakarHari2.y);
                if (targetPosKam.y < tanah + 2.2f) targetPosKam.y = tanah + 2.2f;

                targetTitikLihat = titikPelaku;
                targetFov = 48f;
            }
            else
            {
                // Close-up dramatis muka bertopeng & obor menyala Pelaku Pembakar Hutan!
                Vector3 posisiWajah = DapatkanPosisiWajahPembakar();
                Vector3 arahWajah = DapatkanArahHadapPembakar();

                HitungKameraPotretWajah(
                    posisiWajah,
                    arahWajah,
                    _npcPembakarHutan.transform,
                    jarakIdeal: 2.95f,
                    sudutSampingDerajat: 18f,
                    waktuShot: waktuShot,
                    out targetPosKam,
                    out targetTitikLihat
                );
                targetFov = 43f;
            }
        }
        else
        {
            // TargetFokusCutscene.PohonTerbakar: sorot dramatis pohon yang sedang terbakar & asapnya!
            HitungKameraPohonTerbakar(waktuShot, out targetPosKam, out targetTitikLihat);
            targetFov = 50f;
        }

        Quaternion targetRotKam = Quaternion.LookRotation((targetTitikLihat - targetPosKam).normalized, Vector3.up);

        if (_kameraPerluPotongCepat || dt <= 0f)
        {
            _kameraCutscene.transform.position = targetPosKam;
            _kameraCutscene.transform.rotation = targetRotKam;
            _kameraCutscene.fieldOfView = targetFov;
            _kameraPerluPotongCepat = false;
        }
        else
        {
            float faktor = 1f - Mathf.Exp(-6.5f * dt);
            _kameraCutscene.transform.position = Vector3.Lerp(_kameraCutscene.transform.position, targetPosKam, faktor);
            _kameraCutscene.transform.rotation = Quaternion.Slerp(_kameraCutscene.transform.rotation, targetRotKam, faktor);
            _kameraCutscene.fieldOfView = Mathf.Lerp(_kameraCutscene.fieldOfView, targetFov, faktor);
        }
    }

    /// <summary>
    /// Menghitung posisi &amp; arah kamera medium close-up untuk menyorot wajah pembicara
    /// di bagian tengah-atas layar (bebas dari kotak dialog bawah) serta otomatis menghindari
    /// halangan dinding/pohon/bukit dengan SphereCast.
    /// </summary>
    private static void HitungKameraPotretWajah(
        Vector3 posisiWajah,
        Vector3 arahDepanWajah,
        Transform rootKarakter,
        float jarakIdeal,
        float sudutSampingDerajat,
        float waktuShot,
        out Vector3 posKamera,
        out Vector3 titikLihat)
    {
        arahDepanWajah.y = 0f;
        if (arahDepanWajah.sqrMagnitude < 0.001f) arahDepanWajah = Vector3.forward;
        arahDepanWajah.Normalize();

        // Bidik sedikit di bawah mata (sekitar dagu/leher) agar wajah & topi berada di area atas kotak dialog bawah
        titikLihat = posisiWajah - Vector3.up * 0.24f;

        // Gerak sinematik sangat halus agar kamera terasa hidup
        float driftSudut = Mathf.Sin(waktuShot * 0.45f) * 3.8f;
        float zoomHalus = Mathf.Clamp(waktuShot * 0.045f, 0f, 0.22f);
        float jarakTarget = Mathf.Max(1.85f, jarakIdeal - zoomHalus);

        float[] kandidatSudut =
        {
            sudutSampingDerajat + driftSudut,
            -sudutSampingDerajat - driftSudut,
            driftSudut * 0.5f
        };

        posKamera = posisiWajah + arahDepanWajah * jarakTarget + Vector3.up * 0.08f;
        float skorTerbaik = -1f;

        for (int i = 0; i < kandidatSudut.Length; i++)
        {
            Vector3 arahKam = Quaternion.Euler(0f, kandidatSudut[i], 0f) * arahDepanWajah;
            Vector3 kandidatPos = posisiWajah + arahKam * jarakTarget + Vector3.up * 0.08f;

            float tanah = DayCycleEconomyManager.SampleTinggiTerrain(kandidatPos.x, kandidatPos.z, posisiWajah.y - 3.2f);
            if (kandidatPos.y < tanah + 0.95f) kandidatPos.y = tanah + 0.95f;

            Vector3 vektor = kandidatPos - posisiWajah;
            float panjang = vektor.magnitude;
            if (panjang < 0.1f) continue;

            float jarakBebas = panjang;
            bool terhalang = false;
            RaycastHit[] hits = Physics.SphereCastAll(posisiWajah, 0.26f, vektor / panjang, panjang, ~0, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < hits.Length; h++)
            {
                Collider col = hits[h].collider;
                if (col == null) continue;
                if (rootKarakter != null && col.transform.IsChildOf(rootKarakter)) continue;
                if (hits[h].distance < jarakBebas)
                {
                    jarakBebas = hits[h].distance;
                    terhalang = true;
                }
            }

            if (!terhalang)
            {
                posKamera = kandidatPos;
                return;
            }

            float jarakAman = Mathf.Max(1.45f, jarakBebas - 0.30f);
            if (jarakAman > skorTerbaik)
            {
                skorTerbaik = jarakAman;
                posKamera = posisiWajah + (vektor / panjang) * jarakAman;
            }
        }
    }

    private void HitungKameraPohonTerbakar(float waktuShot, out Vector3 posKamera, out Vector3 titikLihat)
    {
        // Pastikan selalu merujuk ke pohon terbakar aktif terdekat
        Vector3 pusatApi = _posisiApiFokusCutscene;
        if (pusatApi == Vector3.zero)
        {
            pusatApi = CariPosisiApiTerdekatUntukCutscene();
            _posisiApiFokusCutscene = pusatApi;
        }

        titikLihat = pusatApi + Vector3.up * 3.8f;

        // Arahkan kamera dari sisi menuju Pemain agar terasa selaras dengan pandangan Pemain
        Vector3 arahDasar = _playerTransform != null
            ? (_playerTransform.position - pusatApi)
            : new Vector3(0.7f, 0f, -0.7f);
        arahDasar.y = 0f;
        if (arahDasar.sqrMagnitude < 0.01f) arahDasar = new Vector3(0.7f, 0f, -0.7f);
        arahDasar.Normalize();

        float orbit = Mathf.Sin(waktuShot * 0.30f) * 18f;
        Vector3 arahKam = Quaternion.Euler(0f, orbit, 0f) * arahDasar;
        float jarakApi = Mathf.Lerp(14.5f, 11.8f, Mathf.Clamp01(waktuShot * 0.12f));

        posKamera = titikLihat + arahKam * jarakApi + Vector3.up * 3.6f;

        float tanah = DayCycleEconomyManager.SampleTinggiTerrain(posKamera.x, posKamera.z, pusatApi.y);
        if (posKamera.y < tanah + 2.6f) posKamera.y = tanah + 2.6f;

        // Hindari batang pohon / batu menghalangi pandangan ke pohon terbakar
        Vector3 vektor = posKamera - titikLihat;
        float panjang = vektor.magnitude;
        if (panjang > 1f && Physics.SphereCast(titikLihat, 0.45f, vektor / panjang, out RaycastHit hit, panjang, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider != null && hit.distance > 4.5f && hit.collider.GetComponentInParent<FlammableTree>() == null)
            {
                posKamera = titikLihat + (vektor / panjang) * Mathf.Max(4.5f, hit.distance - 0.8f);
            }
        }
    }

    private void PerbaruiPosisiTargetJaringSungai()
    {
        GameObject jaringObj = GameObject.Find("Collectible_Jaring_Sungai");
        if (jaringObj != null && jaringObj.activeInHierarchy)
        {
            PickupableItem p = jaringObj.GetComponent<PickupableItem>();
            if (p == null || !p.SedangDipegang)
            {
                _posisiTargetJaringSungai = jaringObj.transform.position;
                return;
            }
        }

        // Fallback jika Jaring sudah diambil: pakai posisi Jembatan Kayu / Sungai
        GameObject jembatan = GameObject.Find("PT_Wooden_Bridge_02");
        if (jembatan != null)
        {
            _posisiTargetJaringSungai = jembatan.transform.position;
            return;
        }

        GameObject sungai = GameObject.Find("RiverWater");
        if (sungai != null)
        {
            _posisiTargetJaringSungai = sungai.transform.position;
            return;
        }

        _posisiTargetJaringSungai = new Vector3(-45f, 9f, -20f);
    }

    private Vector3 CariPosisiApiTerdekatUntukCutscene()
    {
        Vector3 acuan = _playerTransform != null ? _playerTransform.position : _posisiTargetJaringSungai;
        Vector3 terbaik = acuan + Vector3.forward * 15f;
        float distMin = float.MaxValue;

        IReadOnlyList<FlammableTree> semuaPohon = FlammableTree.SemuaPohon;
        if (semuaPohon != null)
        {
            for (int i = 0; i < semuaPohon.Count; i++)
            {
                FlammableTree p = semuaPohon[i];
                if (p == null || !p.IsTerbakar) continue;
                if (p.gameObject.name.IndexOf("Campfire", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                float d = Vector3.SqrMagnitude(p.transform.position - acuan);
                if (d < distMin)
                {
                    distMin = d;
                    terbaik = p.transform.position;
                }
            }
        }

        if (distMin == float.MaxValue && PeatFire.SemuaApiGambut != null)
        {
            for (int i = 0; i < PeatFire.SemuaApiGambut.Count; i++)
            {
                PeatFire pf = PeatFire.SemuaApiGambut[i];
                if (pf == null || pf.IsPadam) continue;
                float d = Vector3.SqrMagnitude(pf.transform.position - acuan);
                if (d < distMin)
                {
                    distMin = d;
                    terbaik = pf.transform.position;
                }
            }
        }

        return terbaik;
    }

    // =========================================================================
    // PEMBANGUNAN UI CUTSCENE, MISI HUTAN, & TUTORIAL INTERAKTIF
    // =========================================================================

    private void SembunyikanSemuaPanel()
    {
        if (_panelCutscene != null) _panelCutscene.SetActive(false);
        if (_panelMisiHutan != null) _panelMisiHutan.SetActive(false);
        if (_panelTutorial != null) _panelTutorial.SetActive(false);
    }

    private void BangunUICutsceneDanTutorial()
    {
        if (FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
        {
            GameObject esObj = new GameObject("Global_EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }

        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 175;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        BangunPanelCutscene();
        BangunPanelMisiHutan();
        BangunPanelTutorial();
    }

    private void BangunPanelCutscene()
    {
        _panelCutscene = BuatUIObject("Panel_StoryCutscene", transform);
        SetStretchPenuh(_panelCutscene.GetComponent<RectTransform>());

        // Letterbox sinematik atas & bawah
        GameObject barAtas = BuatUIObject("Letterbox_Atas", _panelCutscene.transform);
        RectTransform rtAtas = barAtas.GetComponent<RectTransform>();
        rtAtas.anchorMin = new Vector2(0f, 1f);
        rtAtas.anchorMax = new Vector2(1f, 1f);
        rtAtas.pivot = new Vector2(0.5f, 1f);
        rtAtas.sizeDelta = new Vector2(0f, 86f);
        Image imgAtas = barAtas.AddComponent<Image>();
        imgAtas.color = new Color(0.02f, 0.03f, 0.05f, 0.92f);

        _teksHeaderCutscene = BuatTeks(barAtas.transform, "LabelSinematik", "PROLOG CERITA  •  DESA RIMBA", 14, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.98f, 0.80f, 0.34f, 0.92f));
        RectTransform rtLA = _teksHeaderCutscene.GetComponent<RectTransform>();
        SetStretchPenuh(rtLA);
        rtLA.offsetMin = new Vector2(40f, 0f);

        // Tombol Lewati Cutscene di kanan atas
        GameObject btnSkipObj = BuatUIObject("Btn_LewatiCutscene", barAtas.transform);
        RectTransform rtSkip = btnSkipObj.GetComponent<RectTransform>();
        rtSkip.anchorMin = new Vector2(1f, 0.5f);
        rtSkip.anchorMax = new Vector2(1f, 0.5f);
        rtSkip.pivot = new Vector2(1f, 0.5f);
        rtSkip.anchoredPosition = new Vector2(-36f, 0f);
        rtSkip.sizeDelta = new Vector2(190f, 40f);
        Image imgSkip = btnSkipObj.AddComponent<Image>();
        WoodUiTheme.TerapkanTombolKayu(imgSkip, WoodUiTheme.WarnaTombolNormal);
        Button btnSkip = btnSkipObj.AddComponent<Button>();
        btnSkip.targetGraphic = imgSkip;
        btnSkip.onClick.AddListener(LewatiCutscene);
        Text lblSkip = BuatTeks(btnSkipObj.transform, "LblSkip", "LEWATI [ESC]", 13, FontStyle.Bold, TextAnchor.MiddleCenter, WoodUiTheme.WarnaTeksKrem);
        SetStretchPenuh(lblSkip.GetComponent<RectTransform>());
        WoodUiTheme.TambahBayanganTeks(lblSkip.gameObject);

        // Kotak Dialog Utama Papan Kayu di Bawah Layar
        GameObject boxDialog = BuatUIObject("Box_DialogCutscene", _panelCutscene.transform);
        RectTransform rtDialog = boxDialog.GetComponent<RectTransform>();
        rtDialog.anchorMin = new Vector2(0.5f, 0f);
        rtDialog.anchorMax = new Vector2(0.5f, 0f);
        rtDialog.pivot = new Vector2(0.5f, 0f);
        rtDialog.anchoredPosition = new Vector2(0f, 38f);
        rtDialog.sizeDelta = new Vector2(1140f, 210f);

        Image bgDialog = boxDialog.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanUtama(bgDialog, 0.97f);

        // Klik kotak dialog juga melanjutkan percakapan
        Button btnKlikDialog = boxDialog.AddComponent<Button>();
        btnKlikDialog.targetGraphic = bgDialog;
        btnKlikDialog.transition = Selectable.Transition.None;
        btnKlikDialog.onClick.AddListener(LanjutBarisDialog);

        GameObject borderObj = BuatUIObject("BorderDialog", boxDialog.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        _borderDialog = borderObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(_borderDialog, new Color(1.0f, 0.80f, 0.34f, 0.84f));
        _borderDialog.raycastTarget = false;

        _teksPembicara = BuatTeks(boxDialog.transform, "NamaPembicara", "KEPALA DESA", 18, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1.0f, 0.80f, 0.30f, 1f));
        RectTransform rtPem = _teksPembicara.GetComponent<RectTransform>();
        rtPem.anchorMin = new Vector2(0f, 1f);
        rtPem.anchorMax = new Vector2(1f, 1f);
        rtPem.pivot = new Vector2(0f, 1f);
        rtPem.anchoredPosition = new Vector2(32f, -18f);
        rtPem.sizeDelta = new Vector2(-64f, 30f);

        _teksIsiDialog = BuatTeks(boxDialog.transform, "IsiDialog", "", 22, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.95f, 0.97f, 1.0f, 0.98f));
        _teksIsiDialog.lineSpacing = 1.32f;
        RectTransform rtIsi = _teksIsiDialog.GetComponent<RectTransform>();
        rtIsi.anchorMin = new Vector2(0f, 0f);
        rtIsi.anchorMax = new Vector2(1f, 1f);
        rtIsi.offsetMin = new Vector2(32f, 44f);
        rtIsi.offsetMax = new Vector2(-32f, -56f);

        _teksProgresDialog = BuatTeks(boxDialog.transform, "ProgresDialog", "1 / 6 • Tekan [SPACE] untuk lanjut", 13, FontStyle.Italic, TextAnchor.MiddleRight, new Color(0.68f, 0.76f, 0.88f, 0.88f));
        RectTransform rtProg = _teksProgresDialog.GetComponent<RectTransform>();
        rtProg.anchorMin = new Vector2(0f, 0f);
        rtProg.anchorMax = new Vector2(1f, 0f);
        rtProg.pivot = new Vector2(0.5f, 0f);
        rtProg.anchoredPosition = new Vector2(0f, 14f);
        rtProg.sizeDelta = new Vector2(-64f, 24f);
    }

    private void BangunPanelMisiHutan()
    {
        _panelMisiHutan = BuatUIObject("Panel_MisiMenujuHutan", transform);
        RectTransform rt = _panelMisiHutan.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -100f);
        rt.sizeDelta = new Vector2(540f, 68f);

        Image bg = _panelMisiHutan.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bg, 0.95f);
        bg.raycastTarget = false;

        GameObject border = BuatUIObject("Border", _panelMisiHutan.transform);
        SetStretchPenuh(border.GetComponent<RectTransform>());
        Image bImg = border.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(bImg, new Color(1.0f, 0.80f, 0.34f, 0.78f));
        bImg.raycastTarget = false;

        _teksMisiHutanJudul = BuatTeks(_panelMisiHutan.transform, "Judul", "MISI KEPALA DESA: KE TENGAH HUTAN MENUJU SUNGAI & AMBIL JARING", 14, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1.0f, 0.84f, 0.34f, 1f));
        RectTransform rtJ = _teksMisiHutanJudul.GetComponent<RectTransform>();
        rtJ.anchorMin = new Vector2(0f, 0.5f);
        rtJ.anchorMax = new Vector2(1f, 1f);
        rtJ.offsetMin = new Vector2(14f, 0f);
        rtJ.offsetMax = new Vector2(-14f, -6f);

        _teksMisiHutanJarak = BuatTeks(_panelMisiHutan.transform, "Jarak", "Berjalanlah menuju Hutan...", 13, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.88f, 0.93f, 0.98f, 0.92f));
        RectTransform rtD = _teksMisiHutanJarak.GetComponent<RectTransform>();
        rtD.anchorMin = new Vector2(0f, 0f);
        rtD.anchorMax = new Vector2(1f, 0.52f);
        rtD.offsetMin = new Vector2(14f, 6f);
        rtD.offsetMax = new Vector2(-14f, 0f);
    }

    private void BangunPanelTutorial()
    {
        _panelTutorial = BuatUIObject("Panel_TutorialInteraktif", transform);
        RectTransform rt = _panelTutorial.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-28f, -214f);
        rt.sizeDelta = new Vector2(360f, 178f);

        Image bg = _panelTutorial.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bg, 0.95f);
        bg.raycastTarget = false;

        GameObject border = BuatUIObject("Border", _panelTutorial.transform);
        SetStretchPenuh(border.GetComponent<RectTransform>());
        Image bImg = border.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(bImg, new Color(0.96f, 0.76f, 0.36f, 0.82f));
        bImg.raycastTarget = false;

        _teksTutorialLangkah = BuatTeks(_panelTutorial.transform, "Langkah", "TUTORIAL BERMAIN • LANGKAH 1 / 5", 12, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.42f, 0.88f, 1.0f, 1f));
        RectTransform rtL = _teksTutorialLangkah.GetComponent<RectTransform>();
        rtL.anchorMin = new Vector2(0f, 1f);
        rtL.anchorMax = new Vector2(1f, 1f);
        rtL.pivot = new Vector2(0f, 1f);
        rtL.anchoredPosition = new Vector2(16f, -12f);
        rtL.sizeDelta = new Vector2(-32f, 20f);

        _teksTutorialJudul = BuatTeks(_panelTutorial.transform, "JudulTut", "", 17, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1.0f, 0.86f, 0.34f, 1f));
        RectTransform rtJT = _teksTutorialJudul.GetComponent<RectTransform>();
        rtJT.anchorMin = new Vector2(0f, 1f);
        rtJT.anchorMax = new Vector2(1f, 1f);
        rtJT.pivot = new Vector2(0f, 1f);
        rtJT.anchoredPosition = new Vector2(16f, -34f);
        rtJT.sizeDelta = new Vector2(-32f, 26f);

        _teksTutorialIsi = BuatTeks(_panelTutorial.transform, "IsiTut", "", 13, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.92f, 0.95f, 0.99f, 0.95f));
        _teksTutorialIsi.lineSpacing = 1.30f;
        RectTransform rtIT = _teksTutorialIsi.GetComponent<RectTransform>();
        rtIT.anchorMin = new Vector2(0f, 0f);
        rtIT.anchorMax = new Vector2(1f, 1f);
        rtIT.offsetMin = new Vector2(16f, 32f);
        rtIT.offsetMax = new Vector2(-16f, -64f);

        _teksTutorialProgres = BuatTeks(_panelTutorial.transform, "ProgTut", "Tekan [T] untuk menyembunyikan tutorial", 11, FontStyle.Italic, TextAnchor.MiddleLeft, new Color(0.66f, 0.74f, 0.84f, 0.85f));
        RectTransform rtPT = _teksTutorialProgres.GetComponent<RectTransform>();
        rtPT.anchorMin = new Vector2(0f, 0f);
        rtPT.anchorMax = new Vector2(1f, 0f);
        rtPT.pivot = new Vector2(0f, 0f);
        rtPT.anchoredPosition = new Vector2(16f, 10f);
        rtPT.sizeDelta = new Vector2(-32f, 18f);
    }

    private void SiapkanAsetUI()
    {
        _fontUtama = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_fontUtama == null) _fontUtama = Font.CreateDynamicFontFromOSFont("Segoe UI", 16);

        Texture2D texFill = BuatTeksturBulat(64, 14, false);
        _teksturRuntime.Add(texFill);
        _spriteKotakBulat = Sprite.Create(texFill, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));
        _spriteRuntime.Add(_spriteKotakBulat);

        Texture2D texBorder = BuatTeksturBulat(64, 14, true);
        _teksturRuntime.Add(texBorder);
        _spriteBorderBulat = Sprite.Create(texBorder, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));
        _spriteRuntime.Add(_spriteBorderBulat);
    }

    private static Texture2D BuatTeksturBulat(int size, int radius, bool hanyaBorder)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[size * size];
        float r = radius;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (size - 1 - r)));
                float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (size - 1 - r)));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = hanyaBorder
                    ? (dist <= r && dist >= r - 2.4f ? 1f : 0f)
                    : Mathf.Clamp01(r - dist + 0.5f);
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    private static GameObject BuatUIObject(string nama, Transform parent)
    {
        GameObject go = new GameObject(nama, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void SetStretchPenuh(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private Text BuatTeks(Transform parent, string nama, string isi, int ukuran, FontStyle gaya, TextAnchor rata, Color warna)
    {
        GameObject go = BuatUIObject(nama, parent);
        Text txt = go.AddComponent<Text>();
        txt.font = _fontUtama;
        txt.text = isi;
        txt.fontSize = ukuran;
        txt.fontStyle = gaya;
        txt.alignment = rata;
        txt.color = warna;
        txt.raycastTarget = false;
        return txt;
    }
}
