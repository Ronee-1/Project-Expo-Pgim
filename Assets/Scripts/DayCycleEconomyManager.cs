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
/// Mengelola Sistem Hari (06:00 - 19:00), Zona Aman Desa, Currency (Koin),
/// Laporan Akhir Hari, dan Penalti Tersesat di Hutan jika belum kembali ke Desa pada jam 19:00.
/// </summary>
[DisallowMultipleComponent]
public class DayCycleEconomyManager : MonoBehaviour
{
    public static DayCycleEconomyManager Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    public static bool IsOverlayAktif => Instance != null && Instance._overlayTerbuka;

    [Header("Konfigurasi Jam & Zona Aman Desa")]
    [SerializeField] private float jamMulaiHari = 6.0f;
    [SerializeField] private float jamBatasKembali = 19.0f;
    [SerializeField] private float radiusZonaAmanDesa = 38f;

    [Header("Nilai Hadiah Currency (Koin)")]
    [SerializeField] private int koinPerApiPadam = 50;
    [SerializeField] private int koinPerHewanJinak = 75;
    [SerializeField] private int koinPerHewanBuas = 120;

    public int TotalKoin { get; private set; }
    public int HariKe { get; private set; } = 1;
    public Vector3 PusatDesa { get; private set; }
    public float RadiusDesa => radiusZonaAmanDesa;
    public float JamBatasKembali => jamBatasKembali;

    public bool IsPlayerDiDesa { get; private set; }
    public float JarakKeDesa { get; private set; }

    public int ApiDipadamkanHariIni => Mathf.Max(0, (FlammableTree.JumlahApiDipadamkan + PeatFire.JumlahApiGambutDipadamkan) - _snapshotApiAwalHari);
    public int HewanJinakHariIni => Mathf.Max(0, ForestAnimalAI.JumlahHewanDiselamatkan - _snapshotHewanJinakAwalHari);
    public int HewanBuasHariIni => Mathf.Max(0, ForestAnimalAI.JumlahHewanBuasDitangkap - _snapshotHewanBuasAwalHari);

    public event Action<int> OnKoinBerubah;
    public event Action<int, bool> OnHariBerakhir; // (hariKe, suksesDiDesa)

    private int _snapshotApiAwalHari;
    private int _snapshotHewanJinakAwalHari;
    private int _snapshotHewanBuasAwalHari;

    private bool _sudahPeringatan17;
    private bool _sudahPeringatan18;
    private bool _sudahPeringatan1830;
    private bool _hariSudahSelesai;
    private bool _overlayTerbuka;
    private bool _terakhirSuksesDiDesa;

    private Transform _playerTransform;

    // Scene Perhitungan Penghasilan (Kamera Sinematik + Animasi Hitung Koin Bertahap)
    private Camera _kameraSceneLaporan;
    private Camera _kameraPemain;
    private bool _sedangAnimasiTally;
    private float _waktuMulaiTally;
    private int _tallyApiJumlah;
    private int _tallyJinakJumlah;
    private int _tallyBuasJumlah;
    private int _tallyKoinApi;
    private int _tallyKoinJinak;
    private int _tallyKoinBuas;
    private int _tallyTotalHadiah;
    private int _tallySaldoSebelum;
    private int _tallyTahapSuaraTerakhir;
    private Button _btnLanjutHari;

    // UI Modal Laporan Akhir Hari / Tersesat di Hutan
    private Canvas _canvas;
    private CanvasGroup _rootGroup;
    private GameObject _panelRoot;
    private Image _borderKartu;
    private Text _teksTagAtas;
    private Text _teksJudulUtama;
    private Text _teksDeskripsi;
    private Text _teksRincianKiri;
    private Text _teksRincianKanan;
    private Text _teksTotalHadiah;
    private Text _teksLabelTombol;
    private Image _imgTombolLanjut;
    private Font _fontUtama;

    private readonly List<Texture2D> _teksturRuntime = new List<Texture2D>(4);
    private readonly List<Sprite> _spriteRuntime = new List<Sprite>(4);
    private Sprite _spriteKotakBulat;
    private Sprite _spriteBorderBulat;

    public static DayCycleEconomyManager PastikanTersedia()
    {
        if (Instance != null) return Instance;

        DayCycleEconomyManager existing = FindAnyObjectByType<DayCycleEconomyManager>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("DayCycleEconomy_Manager");
        Instance = go.AddComponent<DayCycleEconomyManager>();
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

        HitungPusatDesa();
        SiapkanAsetUI();
        BangunUILaporanHari();
        SetOverlayTampil(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_kameraSceneLaporan != null) Destroy(_kameraSceneLaporan.gameObject);
        for (int i = 0; i < _spriteRuntime.Count; i++)
            if (_spriteRuntime[i] != null) Destroy(_spriteRuntime[i]);
        for (int i = 0; i < _teksturRuntime.Count; i++)
            if (_teksturRuntime[i] != null) Destroy(_teksturRuntime[i]);
        _spriteRuntime.Clear();
        _teksturRuntime.Clear();
    }

    public void ResetSesiBaru()
    {
        HitungPusatDesa();
        TotalKoin = 0;
        HariKe = 1;
        _snapshotApiAwalHari = 0;
        _snapshotHewanJinakAwalHari = 0;
        _snapshotHewanBuasAwalHari = 0;
        _sudahPeringatan17 = false;
        _sudahPeringatan18 = false;
        _sudahPeringatan1830 = false;
        _hariSudahSelesai = false;
        SetOverlayTampil(false);

        DayNightCycleSystem siklus = DayNightCycleSystem.PastikanTersedia();
        if (siklus != null)
        {
            siklus.SetWaktuDanHari(jamMulaiHari, HariKe);
        }

        OnKoinBerubah?.Invoke(TotalKoin);
    }

    public void TambahKoin(int jumlah)
    {
        if (jumlah <= 0) return;
        TotalKoin += jumlah;
        OnKoinBerubah?.Invoke(TotalKoin);
    }

    public bool BayarKoin(int harga)
    {
        if (harga < 0 || TotalKoin < harga) return false;
        TotalKoin -= harga;
        OnKoinBerubah?.Invoke(TotalKoin);
        return true;
    }

    public void HitungPusatDesa()
    {
        Vector3 pusat = new Vector3(-198f, 12f, 182f);
        GameObject desa = GameObject.Find("Desa");
        if (desa == null) desa = GameObject.Find("desa");

        if (desa != null && desa.activeInHierarchy)
        {
            Transform tr = desa.transform;
            if (tr.childCount > 0)
            {
                Vector3 sum = Vector3.zero;
                int count = 0;
                for (int i = 0; i < tr.childCount; i++)
                {
                    Transform c = tr.GetChild(i);
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    Renderer r = c.GetComponentInChildren<Renderer>();
                    sum += r != null ? r.bounds.center : c.position;
                    count++;
                }
                if (count > 0)
                {
                    pusat = sum / count;
                }
            }
            else
            {
                pusat = desa.transform.position;
            }
        }

        pusat.y = SampleTinggiTerrain(pusat.x, pusat.z, pusat.y);
        PusatDesa = pusat;
    }

    public void TeleportPemainKeDesa()
    {
        HitungPusatDesa();
        PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
        if (pm == null) return;

        // Cari posisi aman di sekitar pusat desa (sedikit ke arah depan/tengah jalan desa)
        Vector3 target = CariTitikBerdiriAmanDiDesa();
        CharacterController cc = pm.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        pm.transform.position = target;

        // Arahkan pemain menghadap ke arah hutan (pusat map 0,0)
        Vector3 keHutan = new Vector3(-target.x, 0f, -target.z);
        if (keHutan.sqrMagnitude > 0.01f)
        {
            pm.transform.rotation = Quaternion.LookRotation(keHutan.normalized, Vector3.up);
        }

        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();
        _playerTransform = pm.transform;
    }

    private Vector3 CariTitikBerdiriAmanDiDesa()
    {
        Vector3[] kandidatOffset =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(5f, 0f, -5f),
            new Vector3(-5f, 0f, -5f),
            new Vector3(7f, 0f, 4f),
            new Vector3(-7f, 0f, 4f),
            new Vector3(10f, 0f, -8f)
        };

        for (int i = 0; i < kandidatOffset.Length; i++)
        {
            Vector3 p = PusatDesa + kandidatOffset[i];
            float y = SampleTinggiTerrain(p.x, p.z, PusatDesa.y);
            Vector3 uji = new Vector3(p.x, y + 2.1f, p.z);
            if (!Physics.CheckSphere(uji, 0.85f, ~0, QueryTriggerInteraction.Ignore))
            {
                return new Vector3(p.x, y + 2.0f, p.z);
            }
        }

        float yFallback = SampleTinggiTerrain(PusatDesa.x + 8f, PusatDesa.z - 8f, PusatDesa.y);
        return new Vector3(PusatDesa.x + 8f, yFallback + 2.05f, PusatDesa.z - 8f);
    }

    private void Update()
    {
        // Perbarui animasi & kamera Scene Perhitungan Penghasilan bila sedang terbuka
        if (_overlayTerbuka)
        {
            PerbaruiKameraSceneLaporan();
            if (_sedangAnimasiTally)
            {
                PerbaruiAnimasiPerhitunganPenghasilan();
            }
            return;
        }

        if (!GameMenuController.IsGameplayActive) return;

        if (_playerTransform == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) _playerTransform = pm.transform;
        }

        if (_playerTransform != null)
        {
            float dx = _playerTransform.position.x - PusatDesa.x;
            float dz = _playerTransform.position.z - PusatDesa.z;
            JarakKeDesa = Mathf.Sqrt(dx * dx + dz * dz);
            IsPlayerDiDesa = JarakKeDesa <= radiusZonaAmanDesa;
        }

        if (_hariSudahSelesai) return;

        DayNightCycleSystem siklus = DayNightCycleSystem.Instance;
        if (siklus == null) return;

        float jam = siklus.JamSaatIni;

        if (!_sudahPeringatan17 && jam >= 17.0f)
        {
            _sudahPeringatan17 = true;
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "SENJA TIBA (17:00)!",
                "Segera bersiap kembali ke Desa sebelum pukul 19:00 malam",
                new Color(1.0f, 0.68f, 0.24f, 1f),
                4.2f
            );
        }
        else if (!_sudahPeringatan18 && jam >= 18.0f)
        {
            _sudahPeringatan18 = true;
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "PERINGATAN: PUKUL 18:00!",
                "Sisa 1 jam! Segera kembali ke Zona Aman Desa atau kamu akan tersesat!",
                new Color(1.0f, 0.44f, 0.18f, 1f),
                4.8f
            );
        }
        else if (!_sudahPeringatan1830 && jam >= 18.5f)
        {
            _sudahPeringatan1830 = true;
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "WAKTU HAMPIR HABIS (18:30)!",
                "Kembali ke Desa SEKARANG — lewat 19:00 uang & gear akan hilang!",
                new Color(1.0f, 0.24f, 0.22f, 1f),
                5.0f
            );
        }

        if (jam >= jamBatasKembali)
        {
            if (IsPlayerDiDesa)
            {
                StoryCutsceneAndTutorialManager.PastikanTersedia().MulaiCutsceneLaporanKepalaDesa();
            }
            else
            {
                PicuTersesatDiHutan();
            }
        }
    }

    /// <summary>
    /// Menyelesaikan hari dengan aman di Desa (dipanggil otomatis saat 19:00 di dalam Desa,
    /// atau manual saat melapor ke Kepala Desa).
    /// </summary>
    public void SelesaikanHariDiDesa()
    {
        if (_hariSudahSelesai) return;
        _hariSudahSelesai = true;
        _terakhirSuksesDiDesa = true;

        int apiHariIni = ApiDipadamkanHariIni;
        int jinakHariIni = HewanJinakHariIni;
        int buasHariIni = HewanBuasHariIni;

        int koinApi = apiHariIni * koinPerApiPadam;
        int koinJinak = jinakHariIni * koinPerHewanJinak;
        int koinBuas = buasHariIni * koinPerHewanBuas;
        int totalHadiah = koinApi + koinJinak + koinBuas;

        _tallyApiJumlah = apiHariIni;
        _tallyJinakJumlah = jinakHariIni;
        _tallyBuasJumlah = buasHariIni;
        _tallyKoinApi = koinApi;
        _tallyKoinJinak = koinJinak;
        _tallyKoinBuas = koinBuas;
        _tallyTotalHadiah = totalHadiah;
        _tallySaldoSebelum = TotalKoin;
        _tallyTahapSuaraTerakhir = 0;
        _sedangAnimasiTally = true;
        _waktuMulaiTally = Time.unscaledTime;

        TambahKoin(totalHadiah);
        GameAudioManager.Instance?.MainkanUiKlik(false);

        if (_borderKartu != null) _borderKartu.color = new Color(0.96f, 0.78f, 0.34f, 0.90f);
        if (_teksTagAtas != null)
        {
            _teksTagAtas.text = $"HARI {HariKe} BERAKHIR  •  SCENE PERHITUNGAN PENGHASILAN";
            _teksTagAtas.color = new Color(1.0f, 0.86f, 0.38f, 1f);
        }
        if (_teksJudulUtama != null) _teksJudulUtama.text = $"PENGHASILAN HARI KE-{HariKe}";
        if (_teksDeskripsi != null)
        {
            _teksDeskripsi.text = "Laporan telah diterima oleh Kepala Desa! Menghitung hasil pemadaman kebakaran dan penyelamatan satwa hari ini... (tekan [SPACE] untuk mempercepat)";
        }

        if (_teksLabelTombol != null) _teksLabelTombol.text = $"MULAI HARI {HariKe + 1} (06:00 PAGI)";
        if (_imgTombolLanjut != null) _imgTombolLanjut.color = WoodUiTheme.WarnaTombolHijau;

        TampilkanModalHari(true);
        PerbaruiAnimasiPerhitunganPenghasilan();
        OnHariBerakhir?.Invoke(HariKe, true);
    }

    /// <summary>
    /// Dipanggil otomatis saat pukul 19:00 dan pemain belum berada di dalam Zona Aman Desa.
    /// Menghapus seluruh uang (Koin) dan seluruh gear yang ditemukan / dibeli.
    /// </summary>
    public void PicuTersesatDiHutan()
    {
        if (_hariSudahSelesai) return;
        _hariSudahSelesai = true;
        _terakhirSuksesDiDesa = false;

        int koinHilang = TotalKoin;
        TotalKoin = 0;
        OnKoinBerubah?.Invoke(TotalKoin);

        // Hilangkan seluruh gear di Hotbar, Tas Inventory, dan gear pasif
        if (PlayerHotbar.Instance != null)
        {
            PlayerHotbar.Instance.KosongkanSemuaGearDanInventory();
        }
        else
        {
            PlayerInventorySystem.Instance?.ResetInventorySesiBaru();
            PlayerStats.Instance?.ResetGearPasif();
        }

        GameAudioManager.Instance?.MainkanSentuhApi();

        if (_borderKartu != null) _borderKartu.color = new Color(0.96f, 0.28f, 0.24f, 0.90f);
        if (_teksTagAtas != null)
        {
            _teksTagAtas.text = $"HARI {HariKe} GAGAL  •  PUKUL 19:00 MALAM";
            _teksTagAtas.color = new Color(1.0f, 0.42f, 0.36f, 1f);
        }
        if (_teksJudulUtama != null) _teksJudulUtama.text = "TERSESAT DI HUTAN!";
        if (_teksDeskripsi != null)
        {
            _teksDeskripsi.text = "Malam telah tiba (19:00) dan kamu belum kembali ke Desa. Dalam gelapnya hutan, kamu tersesat hingga pagi — seluruh uang dan peralatan yang kamu bawa hilang!";
        }

        if (_teksRincianKiri != null)
        {
            _teksRincianKiri.text =
                "Status Kepulangan\n" +
                "Koin yang Hilang\n" +
                "Peralatan & Gear\n" +
                "Saldo Koin Tersisa";
        }
        if (_teksRincianKanan != null)
        {
            _teksRincianKanan.text =
                "Terlambat (> 19:00)\n" +
                $"-{koinHilang} Koin\n" +
                "Semua Hilang\n" +
                "0 Koin";
        }
        if (_teksTotalHadiah != null)
        {
            _teksTotalHadiah.text = "PENALTI: SEMUA UANG & GEAR HILANG";
            _teksTotalHadiah.color = new Color(1.0f, 0.38f, 0.34f, 1f);
        }
        if (_teksLabelTombol != null) _teksLabelTombol.text = $"BANGUN DI DESA — HARI {HariKe + 1}";
        if (_imgTombolLanjut != null) _imgTombolLanjut.color = WoodUiTheme.WarnaTombolBahaya;

        _sedangAnimasiTally = false;
        TampilkanModalHari(false);
        OnHariBerakhir?.Invoke(HariKe, false);
    }

    private void TampilkanModalHari(bool aktifkanKameraDesa)
    {
        PlayerHotbar.Instance?.HentikanAksiSaatMenuTerbuka();
        PlayerInventorySystem.Instance?.TutupInventory(false);
        VillageShopSystem.Instance?.TutupToko(false);
        WorldMapSystem.Instance?.TutupPetaJikaTerbuka(false);

        if (PlayerHUD.Instance != null)
        {
            PlayerHUD.Instance.SetHudTampil(false);
        }

        AturKameraSceneLaporan(aktifkanKameraDesa);
        SetOverlayTampil(true);
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void AturKameraSceneLaporan(bool aktif)
    {
        if (_kameraPemain == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) _kameraPemain = pm.GetComponentInChildren<Camera>();
            if (_kameraPemain == null) _kameraPemain = Camera.main;
        }

        if (!aktif)
        {
            if (_kameraSceneLaporan != null) _kameraSceneLaporan.gameObject.SetActive(false);
            if (_kameraPemain != null) _kameraPemain.enabled = true;
            return;
        }

        if (_kameraSceneLaporan == null)
        {
            GameObject camObj = new GameObject("EndOfDay_TallySceneCamera");
            _kameraSceneLaporan = camObj.AddComponent<Camera>();
            _kameraSceneLaporan.depth = 19f;
            _kameraSceneLaporan.fieldOfView = 52f;
            _kameraSceneLaporan.nearClipPlane = 0.2f;
            _kameraSceneLaporan.farClipPlane = 1200f;
            UniversalAdditionalCameraData urp = _kameraSceneLaporan.GetUniversalAdditionalCameraData();
            if (urp != null) urp.renderPostProcessing = true;
        }

        _kameraSceneLaporan.gameObject.SetActive(true);
        if (_kameraPemain != null) _kameraPemain.enabled = false;
        PerbaruiKameraSceneLaporan();
    }

    private void PerbaruiKameraSceneLaporan()
    {
        if (_kameraSceneLaporan == null || !_kameraSceneLaporan.gameObject.activeSelf) return;

        float t = Time.unscaledTime;
        float sudut = 0.6f + Mathf.Sin(t * 0.18f) * 0.45f;
        Vector3 pusat = PusatDesa + Vector3.up * 3.0f;
        Vector3 posKam = pusat + new Vector3(Mathf.Sin(sudut) * 20f, 10.5f, Mathf.Cos(sudut) * 20f);
        float tanah = SampleTinggiTerrain(posKam.x, posKam.z, pusat.y - 2f);
        if (posKam.y < tanah + 6f) posKam.y = tanah + 6f;

        _kameraSceneLaporan.transform.position = posKam;
        _kameraSceneLaporan.transform.rotation = Quaternion.LookRotation((pusat - posKam).normalized, Vector3.up);
    }

    private void PerbaruiAnimasiPerhitunganPenghasilan()
    {
        bool skipAnim = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
#if ENABLE_INPUT_SYSTEM
        if (!skipAnim && Keyboard.current != null)
        {
            skipAnim = Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame;
        }
#endif

        float elapsed = skipAnim ? 99f : (Time.unscaledTime - _waktuMulaiTally);

        // 4 tahap hitung bertahap (masing-masing ~0.55 detik)
        float t1 = Mathf.Clamp01(elapsed / 0.55f);
        float t2 = Mathf.Clamp01((elapsed - 0.55f) / 0.55f);
        float t3 = Mathf.Clamp01((elapsed - 1.10f) / 0.55f);
        float t4 = Mathf.Clamp01((elapsed - 1.65f) / 0.65f);

        int showApi = Mathf.RoundToInt(_tallyKoinApi * t1);
        int showJinak = Mathf.RoundToInt(_tallyKoinJinak * t2);
        int showBuas = Mathf.RoundToInt(_tallyKoinBuas * t3);
        int showTotal = Mathf.RoundToInt(_tallyTotalHadiah * t4);
        int showSaldo = _tallySaldoSebelum + showTotal;

        if (_tallyTahapSuaraTerakhir < 1 && t1 >= 1f) { _tallyTahapSuaraTerakhir = 1; GameAudioManager.Instance?.MainkanGantiSlot(); }
        if (_tallyTahapSuaraTerakhir < 2 && t2 >= 1f) { _tallyTahapSuaraTerakhir = 2; GameAudioManager.Instance?.MainkanGantiSlot(); }
        if (_tallyTahapSuaraTerakhir < 3 && t3 >= 1f) { _tallyTahapSuaraTerakhir = 3; GameAudioManager.Instance?.MainkanGantiSlot(); }
        if (_tallyTahapSuaraTerakhir < 4 && t4 >= 1f)
        {
            _tallyTahapSuaraTerakhir = 4;
            _sedangAnimasiTally = false;
            GameAudioManager.Instance?.MainkanAmbilItem();
            if (_teksDeskripsi != null)
            {
                _teksDeskripsi.text = "Perhitungan penghasilan selesai! Kamu bisa membelanjakan Koin di Toko Desa besok pagi.";
            }
        }

        if (_teksRincianKiri != null)
        {
            _teksRincianKiri.text =
                $"Api Dipadamkan ({_tallyApiJumlah} x {koinPerApiPadam})\n" +
                $"Satwa Jinak Diselamatkan ({_tallyJinakJumlah} x {koinPerHewanJinak})\n" +
                $"Satwa Buas Diamankan ({_tallyBuasJumlah} x {koinPerHewanBuas})\n" +
                $"Saldo Koin ({_tallySaldoSebelum} -> {TotalKoin})";
        }
        if (_teksRincianKanan != null)
        {
            _teksRincianKanan.text =
                $"+{showApi} Koin\n" +
                (elapsed >= 0.50f ? $"+{showJinak} Koin\n" : "...\n") +
                (elapsed >= 1.05f ? $"+{showBuas} Koin\n" : "...\n") +
                $"{showSaldo} Koin";
        }
        if (_teksTotalHadiah != null)
        {
            _teksTotalHadiah.text = $"TOTAL PENGHASILAN HARI {HariKe}:  +{showTotal} KOIN";
            _teksTotalHadiah.color = new Color(1.0f, 0.86f, 0.30f, 1f);
        }
    }

    public void LanjutKeHariBerikutnya()
    {
        if (_sedangAnimasiTally)
        {
            // Klik pertama saat masih menghitung -> langsung selesaikan hitungan
            _waktuMulaiTally = -999f;
            PerbaruiAnimasiPerhitunganPenghasilan();
            return;
        }

        GameAudioManager.Instance?.MainkanUiKlik(false);
        AturKameraSceneLaporan(false);
        SetOverlayTampil(false);
        Time.timeScale = 1f;
        if (PlayerHUD.Instance != null)
        {
            PlayerHUD.Instance.SetHudTampil(true);
        }

        HariKe++;
        _hariSudahSelesai = false;
        _sudahPeringatan17 = false;
        _sudahPeringatan18 = false;
        _sudahPeringatan1830 = false;

        // Catat snapshot baru untuk perhitungan pendapatan hari berikutnya
        _snapshotApiAwalHari = FlammableTree.JumlahApiDipadamkan + PeatFire.JumlahApiGambutDipadamkan;
        _snapshotHewanJinakAwalHari = ForestAnimalAI.JumlahHewanDiselamatkan;
        _snapshotHewanBuasAwalHari = ForestAnimalAI.JumlahHewanBuasDitangkap;

        // Reset waktu ke 06:00 Pagi
        DayNightCycleSystem siklus = DayNightCycleSystem.PastikanTersedia();
        if (siklus != null)
        {
            siklus.SetWaktuDanHari(jamMulaiHari, HariKe);
        }

        // Pulihkan kondisi fisik pemain (tanpa menghapus gear pasif jika sukses pulang)
        if (PlayerStats.Instance != null)
        {
            bool masker = PlayerStats.Instance.PunyaMaskerAsap;
            bool boot = PlayerStats.Instance.PunyaBootTahanPanas;
            PlayerStats.Instance.ResetSemuaStats();
            if (_terakhirSuksesDiDesa)
            {
                PlayerStats.Instance.PunyaMaskerAsap = masker;
                PlayerStats.Instance.PunyaBootTahanPanas = boot;
            }
        }

        // Kembalikan pemain ke Desa
        TeleportPemainKeDesa();

        // Jika sebelumnya tersesat dan kehilangan gear, respawn collectible di map agar pemain bisa mengambil alat lagi
        if (!_terakhirSuksesDiDesa)
        {
            WorldCollectibleSpawner.SpawnSemuaCollectibleDiMap();
        }

        // Respawn satwa baru untuk hari berikutnya
        ForestWildlifeSpawner.SpawnSemuaBinatangDiMap();

        RandomFlammableTreeSpawner spawner = FindAnyObjectByType<RandomFlammableTreeSpawner>();
        if (HariKe == 2)
        {
            // HARI KE-2: Jangan dulu ada kebakaran di pagi hari!
            // Putar Cutscene Pagi dari Pak Kades -> suruh selidiki hutan -> cutscene pelaku pembakar hutan!
            if (spawner != null)
            {
                spawner.tundaSpawnAwalUntukStory = true;
                spawner.SembunyikanSemuaApiSementara();
            }

            StoryCutsceneAndTutorialManager.PastikanTersedia().MulaiCutsceneHariKedua();
            return;
        }

        // HARI KE-3 dst.: Titik api besar langsung menyala di hutan
        if (spawner != null)
        {
            spawner.tundaSpawnAwalUntukStory = false;
            spawner.SpawnKebakaranBesarHariKedua(Vector3.zero);
        }

        // Tutup kursor & kembali bermain
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        GameMenuController.Instance?.BlokirKlikAlatSementara(0.25f);

        PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
            $"HARI {HariKe} DIMULAI (06:00 PAGI)",
            "Kunjungi Toko Desa [E] atau langsung bertugas ke hutan — kembali sebelum 19:00!",
            new Color(0.98f, 0.84f, 0.36f, 1f),
            4.2f
        );
    }

    // =========================================================================
    // PEMBANGUNAN UI LAPORAN AKHIR HARI / TERSESAT DI HUTAN
    // =========================================================================

    private void SetOverlayTampil(bool tampil)
    {
        _overlayTerbuka = tampil;
        if (_panelRoot != null) _panelRoot.SetActive(tampil);
        if (_rootGroup != null)
        {
            _rootGroup.alpha = tampil ? 1f : 0f;
            _rootGroup.interactable = tampil;
            _rootGroup.blocksRaycasts = tampil;
        }
    }

    private void BangunUILaporanHari()
    {
        if (FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
        {
            GameObject esObj = new GameObject("Global_EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }

        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 185;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();
        _rootGroup = gameObject.AddComponent<CanvasGroup>();

        _panelRoot = BuatUIObject("Panel_LaporanHari", transform);
        SetStretchPenuh(_panelRoot.GetComponent<RectTransform>());

        Image backdrop = _panelRoot.AddComponent<Image>();
        backdrop.color = new Color(0.04f, 0.03f, 0.02f, 0.54f);
        backdrop.raycastTarget = true;

        // Kartu Tengah
        GameObject card = BuatUIObject("Kartu_Laporan", _panelRoot.transform);
        RectTransform rtCard = card.GetComponent<RectTransform>();
        rtCard.anchorMin = new Vector2(0.5f, 0.5f);
        rtCard.anchorMax = new Vector2(0.5f, 0.5f);
        rtCard.sizeDelta = new Vector2(680f, 520f);

        Image bgCard = card.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanUtama(bgCard, 0.98f);

        GameObject borderObj = BuatUIObject("Border", card.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        _borderKartu = borderObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(_borderKartu, new Color(0.90f, 0.72f, 0.36f, 0.85f));
        _borderKartu.raycastTarget = false;

        _teksTagAtas = BuatTeks(card.transform, "TagAtas", "HARI 1 SELESAI", 14, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.40f, 0.94f, 0.62f, 1f));
        SetBarisAtas(_teksTagAtas.GetComponent<RectTransform>(), -26f, 24f, 36f);

        _teksJudulUtama = BuatTeks(card.transform, "JudulUtama", "LAPORAN TUGAS HARIAN", 34, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        SetBarisAtas(_teksJudulUtama.GetComponent<RectTransform>(), -58f, 44f, 36f);

        _teksDeskripsi = BuatTeks(card.transform, "Deskripsi", "", 15, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.80f, 0.86f, 0.94f, 0.92f));
        _teksDeskripsi.lineSpacing = 1.25f;
        SetBarisAtas(_teksDeskripsi.GetComponent<RectTransform>(), -110f, 64f, 44f);

        // Kotak Rincian
        GameObject boxRincian = BuatUIObject("BoxRincian", card.transform);
        RectTransform rtBox = boxRincian.GetComponent<RectTransform>();
        rtBox.anchorMin = new Vector2(0f, 1f);
        rtBox.anchorMax = new Vector2(1f, 1f);
        rtBox.pivot = new Vector2(0.5f, 1f);
        rtBox.anchoredPosition = new Vector2(0f, -190f);
        rtBox.sizeDelta = new Vector2(-72f, 160f);

        Image bgBox = boxRincian.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bgBox, 0.95f);

        _teksRincianKiri = BuatTeks(boxRincian.transform, "RincianKiri", "", 17, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.86f, 0.90f, 0.96f, 0.95f));
        _teksRincianKiri.lineSpacing = 1.55f;
        RectTransform rtKiri = _teksRincianKiri.GetComponent<RectTransform>();
        SetStretchPenuh(rtKiri);
        rtKiri.offsetMin = new Vector2(22f, 12f);
        rtKiri.offsetMax = new Vector2(-180f, -12f);

        _teksRincianKanan = BuatTeks(boxRincian.transform, "RincianKanan", "", 17, FontStyle.Bold, TextAnchor.MiddleRight, new Color(1.0f, 0.88f, 0.40f, 1f));
        _teksRincianKanan.lineSpacing = 1.55f;
        RectTransform rtKanan = _teksRincianKanan.GetComponent<RectTransform>();
        SetStretchPenuh(rtKanan);
        rtKanan.offsetMin = new Vector2(220f, 12f);
        rtKanan.offsetMax = new Vector2(-22f, -12f);

        _teksTotalHadiah = BuatTeks(card.transform, "TotalHadiah", "TOTAL PENDAPATAN: +0 KOIN", 20, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1.0f, 0.86f, 0.30f, 1f));
        SetBarisAtas(_teksTotalHadiah.GetComponent<RectTransform>(), -372f, 36f, 36f);

        // Tombol Lanjut Hari Berikutnya
        GameObject btnObj = BuatUIObject("Btn_LanjutHari", card.transform);
        RectTransform rtBtn = btnObj.GetComponent<RectTransform>();
        rtBtn.anchorMin = new Vector2(0.5f, 0f);
        rtBtn.anchorMax = new Vector2(0.5f, 0f);
        rtBtn.pivot = new Vector2(0.5f, 0f);
        rtBtn.anchoredPosition = new Vector2(0f, 32f);
        rtBtn.sizeDelta = new Vector2(460f, 58f);

        _imgTombolLanjut = btnObj.AddComponent<Image>();
        WoodUiTheme.TerapkanTombolKayu(_imgTombolLanjut, WoodUiTheme.WarnaTombolHijau);

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = _imgTombolLanjut;
        btn.onClick.AddListener(LanjutKeHariBerikutnya);

        _teksLabelTombol = BuatTeks(btnObj.transform, "LabelTombol", "MULAI HARI BERIKUTNYA", 17, FontStyle.Bold, TextAnchor.MiddleCenter, WoodUiTheme.WarnaTeksKrem);
        SetStretchPenuh(_teksLabelTombol.GetComponent<RectTransform>());
        WoodUiTheme.TambahBayanganTeks(_teksLabelTombol.gameObject);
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

    private static void SetBarisAtas(RectTransform rt, float yAtas, float tinggi, float marginHorizontal)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, yAtas);
        rt.sizeDelta = new Vector2(-marginHorizontal * 2f, tinggi);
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

    public static float SampleTinggiTerrain(float wx, float wz, float fallbackY)
    {
        Terrain[] terrains = Terrain.activeTerrains;
        if (terrains != null)
        {
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain t = terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 p = t.transform.position;
                Vector3 s = t.terrainData.size;
                if (wx >= p.x && wx <= p.x + s.x && wz >= p.z && wz <= p.z + s.z)
                {
                    return t.SampleHeight(new Vector3(wx, 0f, wz)) + p.y;
                }
            }
        }
        return fallbackY;
    }
}
