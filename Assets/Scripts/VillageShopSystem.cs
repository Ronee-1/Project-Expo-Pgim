using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Sistem Toko Peralatan Desa & NPC Kepala Desa:
/// 1. Membangun NPC Kepala Desa & Kios Toko Desa 3D di area Desa lengkap dengan papan nama.
/// 2. Pemain dapat menekan [E] di dekat Kepala Desa untuk melapor & mengakhiri hari (klaim Koin).
/// 3. Pemain dapat menekan [E] di dekat Toko Desa untuk membeli Masker Anti-Asap, Boot Tahan Panas,
///    Nozzle APAR, Tabung Oksigen, Medkit, APAR, Ember Air, dan Cangkul.
/// </summary>
[DisallowMultipleComponent]
public class VillageShopSystem : MonoBehaviour
{
    public static VillageShopSystem Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    public static bool IsShopOpen => Instance != null && Instance._shopTerbuka;

    public Vector3 PosisiKepalaDesa { get; private set; }
    public VillageNpcController NpcKepalaDesa { get; private set; }
    public Vector3 PosisiTokoDesa { get; private set; }
    public string PromptInteraksiDesa { get; private set; } = "";
    public Color WarnaPromptInteraksiDesa { get; private set; } = new Color(1.0f, 0.85f, 0.34f, 1f);

    private enum TipeBarangShop
    {
        MaskerAsap,
        BootTahanPanas,
        NozzleAparPro,
        TabungOksigen,
        Medkit,
        AparPemadam,
        EmberAir,
        Cangkul,
        Tranquilizer,
        Tali
    }

    private struct ItemKatalogShop
    {
        public TipeBarangShop tipe;
        public string nama;
        public string deskripsi;
        public int harga;
        public Color warnaAksen;
        public bool adalahGearPasif;
    }

    private static readonly ItemKatalogShop[] Katalog =
    {
        new ItemKatalogShop
        {
            tipe = TipeBarangShop.MaskerAsap,
            nama = "Masker Anti-Asap",
            deskripsi = "Mengurangi kurasan oksigen, batuk, & pandangan buram asap hingga 75%.",
            harga = 100,
            warnaAksen = new Color(0.32f, 0.88f, 0.96f, 1f),
            adalahGearPasif = true
        },
        new ItemKatalogShop
        {
            tipe = TipeBarangShop.BootTahanPanas,
            nama = "Boot Tahan Panas",
            deskripsi = "Mengurangi damage sentuhan api 50% & pemulihan sprint +35% lebih cepat.",
            harga = 140,
            warnaAksen = new Color(0.98f, 0.64f, 0.24f, 1f),
            adalahGearPasif = true
        },
        new ItemKatalogShop
        {
            tipe = TipeBarangShop.NozzleAparPro,
            nama = "Nozzle APAR Pro",
            deskripsi = "Kekuatan padam APAR +45% lebih kuat & konsumsi busa 25% lebih hemat.",
            harga = 180,
            warnaAksen = new Color(0.96f, 0.34f, 0.28f, 1f),
            adalahGearPasif = true
        },
        new ItemKatalogShop
        {
            tipe = TipeBarangShop.TabungOksigen,
            nama = "Tabung Oksigen",
            deskripsi = "Suplai konsumabel: pulihkan +65 Oksigen & jernihkan pandangan dari asap.",
            harga = 60,
            warnaAksen = new Color(0.28f, 0.84f, 0.98f, 1f),
            adalahGearPasif = false
        },
        new ItemKatalogShop
        {
            tipe = TipeBarangShop.Medkit,
            nama = "Medkit Darurat",
            deskripsi = "Suplai konsumabel: pulihkan +45 Health saat terluka di lapangan.",
            harga = 75,
            warnaAksen = new Color(0.96f, 0.32f, 0.36f, 1f),
            adalahGearPasif = false
        },
        new ItemKatalogShop
        {
            tipe = TipeBarangShop.AparPemadam,
            nama = "APAR Pemadam (100%)",
            deskripsi = "Tabung APAR pemadam api penuh (atau isi ulang 100% jika sudah punya).",
            harga = 150,
            warnaAksen = new Color(0.95f, 0.26f, 0.22f, 1f),
            adalahGearPasif = false
        },
        new ItemKatalogShop
        {
            tipe = TipeBarangShop.EmberAir,
            nama = "Ember Air Baja (Penuh)",
            deskripsi = "Ember air penuh (100%) siap siram untuk memadamkan api pohon & gambut.",
            harga = 80,
            warnaAksen = new Color(0.30f, 0.78f, 0.98f, 1f),
            adalahGearPasif = false
        },
        new ItemKatalogShop
        {
            tipe = TipeBarangShop.Cangkul,
            nama = "Cangkul Sekat Bakar",
            deskripsi = "Menggali api gambut bawah tanah & membuat parit sekat bakar di hutan.",
            harga = 90,
            warnaAksen = new Color(0.94f, 0.68f, 0.26f, 1f),
            adalahGearPasif = false
        },
        new ItemKatalogShop
        {
            tipe = TipeBarangShop.Tranquilizer,
            nama = "Senapan Bius (Tranquilizer)",
            deskripsi = "8 peluru bius untuk melumpuhkan hewan buas (Serigala & Beruang).",
            harga = 130,
            warnaAksen = new Color(0.98f, 0.78f, 0.22f, 1f),
            adalahGearPasif = false
        },
        new ItemKatalogShop
        {
            tipe = TipeBarangShop.Tali,
            nama = "Tali Penangkap Satwa",
            deskripsi = "Mengikat & mengamankan hewan buas yang sudah terbius (+120 Koin).",
            harga = 70,
            warnaAksen = new Color(0.86f, 0.70f, 0.44f, 1f),
            adalahGearPasif = false
        }
    };

    private const float JarakInteraksiNpc = 7.5f;
    private const float JarakMulaiPudarLabel = 9.0f;
    private const float JarakMaksTampilLabel = 14.0f;
    private const float SkalaNpcKepalaDesa = 1.92f; // Tinggi ~3.7m, sejajar mata dengan Player (CharacterController.height = 3.7m)
    private const float SkalaKiosTokoDesa = 1.88f;  // Kios & Pedagang proporsional dengan Player & rumah kayu Desa

    private struct InfoLabelDunia
    {
        public Transform transform;
        public TextMesh textMesh;
        public Color warnaAsli;
    }

    private bool _shopTerbuka;
    private int _targetInteraksi; // 0 = tidak ada, 1 = Kepala Desa, 2 = Toko Desa
    private Transform _playerTransform;
    private Camera _kameraPemain;

    private GameObject _containerDesaNpc;
    private GameObject _kiosTokoRoot;
    private VillageNpcController _npcPedagang;
    private readonly List<InfoLabelDunia> _billboardLabels = new List<InfoLabelDunia>(8);

    // UI Toko
    private Canvas _canvas;
    private CanvasGroup _rootGroup;
    private GameObject _panelShop;
    private Text _teksSaldoShop;
    private Text _teksInfoStatusShop;
    private Font _fontUtama;

    private readonly List<Button> _tombolBeli = new List<Button>(8);
    private readonly List<Image> _bgTombolBeli = new List<Image>(8);
    private readonly List<Text> _labelTombolBeli = new List<Text>(8);

    private readonly List<Texture2D> _teksturRuntime = new List<Texture2D>(4);
    private readonly List<Sprite> _spriteRuntime = new List<Sprite>(4);
    private Sprite _spriteKotakBulat;
    private Sprite _spriteBorderBulat;

    public static VillageShopSystem PastikanTersedia()
    {
        if (Instance != null) return Instance;

        VillageShopSystem existing = FindAnyObjectByType<VillageShopSystem>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("VillageShop_System");
        Instance = go.AddComponent<VillageShopSystem>();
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
        BangunUITokoDesa();
        SetShopTampil(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_containerDesaNpc != null) Destroy(_containerDesaNpc);

        for (int i = 0; i < _spriteRuntime.Count; i++)
            if (_spriteRuntime[i] != null) Destroy(_spriteRuntime[i]);
        for (int i = 0; i < _teksturRuntime.Count; i++)
            if (_teksturRuntime[i] != null) Destroy(_teksturRuntime[i]);
        _spriteRuntime.Clear();
        _teksturRuntime.Clear();
    }

    public void BangunUlangNpcDanTokoDiDesa()
    {
        if (_containerDesaNpc != null)
        {
            Destroy(_containerDesaNpc);
        }
        _billboardLabels.Clear();

        DayCycleEconomyManager econ = DayCycleEconomyManager.PastikanTersedia();
        econ.HitungPusatDesa();
        Vector3 pusat = econ.PusatDesa;

        _containerDesaNpc = new GameObject("Container_Desa_NPC_Dan_Toko");

        // 1. Posisi NPC Kepala Desa (tetap statis di posnya di Desa)
        Vector3 posKades = CariTitikDatarBebas(pusat + new Vector3(6.0f, 0f, -3.5f), pusat.y);
        PosisiKepalaDesa = posKades;
        BuatNpcKepalaDesa(posKades, pusat, _containerDesaNpc.transform);

        // 2. Posisi Kios Toko Desa + NPC Pedagang (bisa berkeliling sekitar toko & alun-alun)
        Vector3 posToko = CariTitikDatarBebas(pusat + new Vector3(-7.5f, 0f, -4.5f), pusat.y);
        PosisiTokoDesa = posToko;
        BuatKiosTokoDesa(posToko, pusat, _containerDesaNpc.transform);

        // 3. Spawn 4 Warga Desa yang bebas berjalan-jalan di area Desa
        SpawnWargaDesaBerkeliling(pusat, _containerDesaNpc.transform);

        TutupToko(false);
    }

    private void Update()
    {
        PerbaruiBillboardLabel();

        if (_shopTerbuka)
        {
            if (CekTombolEsc())
            {
                TutupToko(true);
            }
            return;
        }

        if (!GameMenuController.IsGameplayActive)
        {
            PromptInteraksiDesa = "";
            _targetInteraksi = 0;
            return;
        }

        if (_playerTransform == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) _playerTransform = pm.transform;
        }

        EvaluasiKedekatanNpc();
        BacaInputInteraksiDesa();
    }

    private void EvaluasiKedekatanNpc()
    {
        _targetInteraksi = 0;
        PromptInteraksiDesa = "";

        if (_playerTransform == null) return;

        if (_kameraPemain == null)
        {
            _kameraPemain = _playerTransform.GetComponentInChildren<Camera>(true);
            if (_kameraPemain == null) _kameraPemain = Camera.main;
        }
        if (_kameraPemain == null || !_kameraPemain.enabled) return;

        // Deteksi interaksi HANYA saat crosshair di tengah layar menghover Kepala Desa / Pedagang / Kios Toko
        Ray rayTengah = _kameraPemain.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int targetHover = CariTargetInteraksiDariRay(rayTengah, 0f);
        if (targetHover == 0)
        {
            // Fallback SphereCast tipis agar tetap nyaman saat membidik tepi tubuh NPC yang bergerak
            targetHover = CariTargetInteraksiDariRay(rayTengah, 0.14f);
        }

        if (targetHover == 2)
        {
            _targetInteraksi = 2;
            PromptInteraksiDesa = "[E] Buka Toko Peralatan Desa (Masker & Gear Pemadam)";
            WarnaPromptInteraksiDesa = new Color(0.40f, 0.90f, 1.0f, 1f);
        }
        else if (targetHover == 1)
        {
            _targetInteraksi = 1;
            bool masihMisiHutan = StoryCutsceneAndTutorialManager.Instance != null &&
                                  StoryCutsceneAndTutorialManager.Instance.SedangMisiMenujuHutan;
            PromptInteraksiDesa = masihMisiHutan
                ? "[E] Bicara dengan Kepala Desa"
                : "[E] Lapor ke Kepala Desa — Akhiri Hari & Terima Koin";
            WarnaPromptInteraksiDesa = new Color(1.0f, 0.84f, 0.34f, 1f);
        }
    }

    private int CariTargetInteraksiDariRay(Ray ray, float radiusBola)
    {
        RaycastHit[] hits = radiusBola > 0.001f
            ? Physics.SphereCastAll(ray, radiusBola, JarakInteraksiNpc, ~0, QueryTriggerInteraction.Ignore)
            : Physics.RaycastAll(ray, JarakInteraksiNpc, ~0, QueryTriggerInteraction.Ignore);

        if (hits == null || hits.Length == 0) return 0;

        float jarakTerdekat = float.MaxValue;
        Transform hitTerdekat = null;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null) continue;
            if (_playerTransform != null && col.transform.IsChildOf(_playerTransform)) continue;

            if (hits[i].distance < jarakTerdekat)
            {
                jarakTerdekat = hits[i].distance;
                hitTerdekat = col.transform;
            }
        }

        if (hitTerdekat == null) return 0;

        if (NpcKepalaDesa != null && hitTerdekat.IsChildOf(NpcKepalaDesa.transform))
            return 1;

        if (_npcPedagang != null && hitTerdekat.IsChildOf(_npcPedagang.transform))
            return 2;

        if (_kiosTokoRoot != null && hitTerdekat.IsChildOf(_kiosTokoRoot.transform))
            return 2;

        return 0;
    }

    private void BacaInputInteraksiDesa()
    {
        if (_targetInteraksi == 0) return;

        // Jangan bentrok jika pemain sedang menatap item pickup di dekat situ
        if (PlayerHotbar.Instance != null && PlayerHotbar.Instance.TargetPickupSaatIni != null)
            return;

        bool tekanE = Input.GetKeyDown(KeyCode.E);
#if ENABLE_INPUT_SYSTEM
        if (!tekanE && Keyboard.current != null) tekanE = Keyboard.current.eKey.wasPressedThisFrame;
#endif
        if (!tekanE) return;

        if (_targetInteraksi == 2)
        {
            BukaToko();
        }
        else if (_targetInteraksi == 1)
        {
            InteraksiKepalaDesa();
        }
    }

    private void InteraksiKepalaDesa()
    {
        if (StoryCutsceneAndTutorialManager.Instance != null &&
            StoryCutsceneAndTutorialManager.Instance.SedangMisiMenujuHutan)
        {
            GameAudioManager.Instance?.MainkanUiKlik(false);
            string pesan = StoryCutsceneAndTutorialManager.Instance.SedangMisiHariKedua
                ? "Cepat periksa cahaya mencurigakan di tengah hutan, dan kembali ke Desa sebelum jam 19:00!"
                : "Masuklah ke tengah hutan menuju Sungai untuk mengambil Jaring — jangan lupa pulang sebelum 19:00!";
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "PESAN KEPALA DESA",
                pesan,
                new Color(1.0f, 0.82f, 0.34f, 1f),
                4.2f
            );
            return;
        }

        // Ngobrol langsung dengan Kepala Desa (percakapan laporan -> lanjut scene perhitungan penghasilan)
        StoryCutsceneAndTutorialManager.PastikanTersedia().MulaiCutsceneLaporanKepalaDesa();
    }

    public void BukaToko()
    {
        if (!GameMenuController.IsGameplayActive) return;

        PlayerHotbar.Instance?.HentikanAksiSaatMenuTerbuka();
        PlayerInventorySystem.Instance?.TutupInventory(false);
        WorldMapSystem.Instance?.TutupPetaJikaTerbuka(false);

        StoryCutsceneAndTutorialManager.Instance?.TandaiPernahBukaToko();

        SetShopTampil(true);
        SegarkanTampilanShop();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        GameAudioManager.Instance?.MainkanTogglePause(true);
    }

    public void TutupToko(bool mainkanSuara = true)
    {
        bool sebelumnya = _shopTerbuka;
        SetShopTampil(false);

        if (GameMenuController.IsGameplayActive)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            GameMenuController.Instance?.BlokirKlikAlatSementara(0.20f);
        }

        if (sebelumnya && mainkanSuara)
        {
            GameAudioManager.Instance?.MainkanTogglePause(false);
        }
    }

    private void BeliBarang(int indexKatalog)
    {
        if (indexKatalog < 0 || indexKatalog >= Katalog.Length) return;

        ItemKatalogShop item = Katalog[indexKatalog];
        DayCycleEconomyManager econ = DayCycleEconomyManager.PastikanTersedia();

        if (SudahMemilikiGearPasif(item.tipe))
        {
            SetPesanStatusShop("Perlengkapan ini sudah kamu miliki dan sedang aktif!", new Color(0.98f, 0.82f, 0.34f, 1f));
            return;
        }

        if (econ.TotalKoin < item.harga)
        {
            SetPesanStatusShop($"Koin tidak cukup! Butuh {item.harga} Koin (Saldo: {econ.TotalKoin} Koin).", new Color(1.0f, 0.42f, 0.36f, 1f));
            GameAudioManager.Instance?.MainkanUiKlik(true);
            return;
        }

        bool berhasilTerapkan = TerapkanPembelian(item);
        if (!berhasilTerapkan)
        {
            SetPesanStatusShop("Hotbar & Tas Inventory penuh! Kosongkan 1 slot terlebih dahulu.", new Color(1.0f, 0.56f, 0.28f, 1f));
            return;
        }

        econ.BayarKoin(item.harga);
        GameAudioManager.Instance?.MainkanAmbilItem();
        SetPesanStatusShop($"Berhasil membeli {item.nama} (-{item.harga} Koin)!", new Color(0.34f, 0.94f, 0.58f, 1f));
        SegarkanTampilanShop();
    }

    private bool TerapkanPembelian(ItemKatalogShop item)
    {
        PlayerStats stats = PlayerStats.Instance;
        PlayerHotbar hotbar = PlayerHotbar.Instance;

        switch (item.tipe)
        {
            case TipeBarangShop.MaskerAsap:
                if (stats == null) return false;
                stats.PunyaMaskerAsap = true;
                return true;

            case TipeBarangShop.BootTahanPanas:
                if (stats == null) return false;
                stats.PunyaBootTahanPanas = true;
                return true;

            case TipeBarangShop.NozzleAparPro:
                if (hotbar == null) return false;
                hotbar.PunyaUpgradeNozzleApar = true;
                return true;

            case TipeBarangShop.TabungOksigen:
                return hotbar != null && hotbar.TambahItemDariShop(JenisItemTangan.TabungOksigen, "Tabung Oksigen", item.warnaAksen, true, 100f);

            case TipeBarangShop.Medkit:
                return hotbar != null && hotbar.TambahItemDariShop(JenisItemTangan.Medkit, "Medkit", item.warnaAksen, true, 100f);

            case TipeBarangShop.AparPemadam:
                return hotbar != null && hotbar.TambahItemDariShop(JenisItemTangan.AparPemadam, "APAR", item.warnaAksen, true, 100f);

            case TipeBarangShop.EmberAir:
                return hotbar != null && hotbar.TambahItemDariShop(JenisItemTangan.EmberAir, "Ember Air", item.warnaAksen, true, 100f);

            case TipeBarangShop.Cangkul:
                return hotbar != null && hotbar.TambahItemDariShop(JenisItemTangan.Cangkul, "Cangkul", item.warnaAksen, false, 100f);

            case TipeBarangShop.Tranquilizer:
                return hotbar != null && hotbar.TambahItemDariShop(JenisItemTangan.Tranquilizer, "Tranquilizer", item.warnaAksen, true, 100f);

            case TipeBarangShop.Tali:
                return hotbar != null && hotbar.TambahItemDariShop(JenisItemTangan.Tali, "Tali", item.warnaAksen, false, 100f);

            default:
                return false;
        }
    }

    private static bool SudahMemilikiGearPasif(TipeBarangShop tipe)
    {
        switch (tipe)
        {
            case TipeBarangShop.MaskerAsap:
                return PlayerStats.Instance != null && PlayerStats.Instance.PunyaMaskerAsap;
            case TipeBarangShop.BootTahanPanas:
                return PlayerStats.Instance != null && PlayerStats.Instance.PunyaBootTahanPanas;
            case TipeBarangShop.NozzleAparPro:
                return PlayerHotbar.Instance != null && PlayerHotbar.Instance.PunyaUpgradeNozzleApar;
            default:
                return false;
        }
    }

    private void SegarkanTampilanShop()
    {
        int saldo = DayCycleEconomyManager.Instance != null ? DayCycleEconomyManager.Instance.TotalKoin : 0;
        if (_teksSaldoShop != null)
        {
            _teksSaldoShop.text = $"SALDO KOIN:  {saldo} KOIN";
        }

        for (int i = 0; i < Katalog.Length && i < _tombolBeli.Count; i++)
        {
            ItemKatalogShop item = Katalog[i];
            bool sudahPunya = SudahMemilikiGearPasif(item.tipe);
            bool mampu = saldo >= item.harga;

            if (sudahPunya)
            {
                _labelTombolBeli[i].text = "AKTIF / DIMILIKI";
                _bgTombolBeli[i].color = WoodUiTheme.WarnaTombolHijau;
                _tombolBeli[i].interactable = false;
            }
            else if (mampu)
            {
                _labelTombolBeli[i].text = $"BELI  •  {item.harga} KOIN";
                _bgTombolBeli[i].color = WoodUiTheme.WarnaTombolUtama;
                _tombolBeli[i].interactable = true;
            }
            else
            {
                _labelTombolBeli[i].text = $"BELI  •  {item.harga} KOIN";
                _bgTombolBeli[i].color = new Color(0.62f, 0.56f, 0.50f, 0.84f);
                _tombolBeli[i].interactable = true;
            }
        }
    }

    private void SetPesanStatusShop(string pesan, Color warna)
    {
        if (_teksInfoStatusShop != null)
        {
            _teksInfoStatusShop.text = pesan;
            _teksInfoStatusShop.color = warna;
        }
    }

    // =========================================================================
    // PEMBANGUNAN 3D NPC KEPALA DESA, PEDAGANG, WARGA DESA, & KIOS TOKO
    // =========================================================================

    private void BuatNpcKepalaDesa(Vector3 posTanah, Vector3 pusatDesa, Transform parent)
    {
        VillageNpcController kades = VillageNpcController.BangunNpcDetailLowPoly(
            "NPC_KepalaDesa",
            PeranNpcDesa.KepalaDesa,
            posTanah,
            SkalaNpcKepalaDesa,
            pusatDesa,
            true, // Pak Kades tetap statis di tempatnya
            0f,
            parent
        );
        NpcKepalaDesa = kades;

        BuatLabelDunia(kades.transform, "KEPALA DESA", new Vector3(0f, 2.22f, 0f), new Color(1.0f, 0.86f, 0.36f, 1f));
    }

    private void BuatKiosTokoDesa(Vector3 posTanah, Vector3 pusatDesa, Transform parent)
    {
        GameObject root = new GameObject("Kios_TokoPeralatanDesa");
        _kiosTokoRoot = root;
        root.transform.SetParent(parent, false);
        root.transform.position = posTanah;
        root.transform.localScale = Vector3.one * SkalaKiosTokoDesa;

        Vector3 arah = (pusatDesa - posTanah);
        arah.y = 0f;
        if (arah.sqrMagnitude > 0.01f) root.transform.rotation = Quaternion.LookRotation(arah.normalized, Vector3.up);

        Material matKayu = BuatMat("Mat_TokoKayu", new Color(0.46f, 0.29f, 0.15f, 1f));
        Material matKayuGelap = BuatMat("Mat_TokoKayuGelap", new Color(0.28f, 0.17f, 0.09f, 1f));
        Material matKayuTerang = BuatMat("Mat_TokoKayuTerang", new Color(0.62f, 0.43f, 0.23f, 1f));
        Material matKanopiMerah = BuatMat("Mat_TokoKanopiMerah", new Color(0.76f, 0.28f, 0.14f, 1f));
        Material matKanopiKrem = BuatMat("Mat_TokoKanopiKrem", new Color(0.92f, 0.85f, 0.70f, 1f));
        Material matMasker = BuatMat("Mat_DisplayMasker", new Color(0.24f, 0.78f, 0.90f, 1f));
        Material matApar = BuatMat("Mat_DisplayApar", new Color(0.88f, 0.16f, 0.14f, 1f));
        Material matMedkit = BuatMat("Mat_DisplayMedkit", new Color(0.95f, 0.95f, 0.95f, 1f));
        Material matLentera = BuatMat("Mat_LenteraHangat", new Color(1.0f, 0.82f, 0.36f, 1f));

        // Meja kios kayu berlapis + lis atas + rak depan + peti barang samping
        BuatBagianBox(root.transform, "MejaKios", new Vector3(0f, 0.52f, 0.45f), new Vector3(3.2f, 1.04f, 0.92f), matKayu);
        BuatBagianBox(root.transform, "PapanMejaAtas", new Vector3(0f, 1.07f, 0.48f), new Vector3(3.38f, 0.10f, 1.06f), matKayuTerang);
        BuatBagianBox(root.transform, "LisDepanAtas", new Vector3(0f, 0.88f, 0.92f), new Vector3(3.16f, 0.10f, 0.08f), matKayuGelap);
        BuatBagianBox(root.transform, "LisDepanBawah", new Vector3(0f, 0.18f, 0.92f), new Vector3(3.16f, 0.12f, 0.08f), matKayuGelap);
        BuatBagianBox(root.transform, "PetiSamping", new Vector3(-2.05f, 0.38f, 0.30f), new Vector3(0.76f, 0.76f, 0.76f), matKayu);

        // 4 Tiang penyangga + palang atas
        BuatBagianBox(root.transform, "TiangKL", new Vector3(-1.52f, 1.48f, 0.85f), new Vector3(0.16f, 2.96f, 0.16f), matKayuGelap);
        BuatBagianBox(root.transform, "TiangKR", new Vector3(1.52f, 1.48f, 0.85f), new Vector3(0.16f, 2.96f, 0.16f), matKayuGelap);
        BuatBagianBox(root.transform, "TiangBL", new Vector3(-1.52f, 1.42f, -0.85f), new Vector3(0.16f, 2.84f, 0.16f), matKayuGelap);
        BuatBagianBox(root.transform, "TiangBR", new Vector3(1.52f, 1.42f, -0.85f), new Vector3(0.16f, 2.84f, 0.16f), matKayuGelap);
        BuatBagianBox(root.transform, "PapanNamaKayu", new Vector3(0f, 2.52f, 0.92f), new Vector3(2.45f, 0.38f, 0.09f), matKayuGelap);

        // Atap kanopi belang (terakota & krem)
        for (int s = 0; s < 5; s++)
        {
            float sx = -1.44f + s * 0.72f;
            GameObject strip = BuatBagianBox(
                root.transform,
                $"Kanopi_{s}",
                new Vector3(sx, 2.95f, 0f),
                new Vector3(0.72f, 0.12f, 2.42f),
                s % 2 == 0 ? matKanopiMerah : matKanopiKrem
            );
            strip.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
        }

        // Pajangan barang di atas meja (Masker, Kotak Medkit, Tabung Oksigen, & Tabung APAR)
        BuatBagianBox(root.transform, "DisplayMasker", new Vector3(-1.05f, 1.24f, 0.46f), new Vector3(0.44f, 0.24f, 0.34f), matMasker);
        BuatBagianBox(root.transform, "DisplayMedkit", new Vector3(-0.32f, 1.24f, 0.48f), new Vector3(0.42f, 0.24f, 0.32f), matMedkit);
        BuatBagianCylinder(root.transform, "DisplayOksigen", new Vector3(0.36f, 1.32f, 0.46f), new Vector3(0.20f, 0.24f, 0.20f), matMasker);
        BuatBagianCylinder(root.transform, "DisplayApar", new Vector3(1.02f, 1.36f, 0.46f), new Vector3(0.24f, 0.28f, 0.24f), matApar);

        // Lentera gantung di sudut tiang
        BuatBagianBox(root.transform, "LenteraGantung", new Vector3(1.52f, 2.24f, 1.06f), new Vector3(0.22f, 0.30f, 0.22f), matLentera);

        BuatLabelDunia(root.transform, "TOKO PERALATAN DESA", new Vector3(0f, 3.38f, 0f), new Color(1.0f, 0.88f, 0.46f, 1f));

        // NPC Pedagang detail yang bisa berjalan-jalan di sekitar kios & halaman Desa
        Vector3 posPedagang = CariTitikDatarBebas(posTanah + new Vector3(2.8f, 0f, 2.8f), pusatDesa.y);
        _npcPedagang = VillageNpcController.BangunNpcDetailLowPoly(
            "NPC_PedagangToko",
            PeranNpcDesa.PedagangToko,
            posPedagang,
            SkalaNpcKepalaDesa * 0.96f,
            posTanah,
            false, // Pedagang boleh berkeliling sekitar kios!
            13f,
            parent
        );
        BuatLabelDunia(_npcPedagang.transform, "PEDAGANG DESA", new Vector3(0f, 2.18f, 0f), new Color(0.55f, 0.92f, 1.0f, 1f));
    }

    private void SpawnWargaDesaBerkeliling(Vector3 pusatDesa, Transform parent)
    {
        PeranNpcDesa[] daftarPeran =
        {
            PeranNpcDesa.WargaPetani,
            PeranNpcDesa.WargaIbuDesa,
            PeranNpcDesa.WargaPenjaga,
            PeranNpcDesa.WargaPemuda
        };

        Vector3[] offsetAwal =
        {
            new Vector3(12f, 0f, 9f),
            new Vector3(-13f, 0f, 8f),
            new Vector3(9f, 0f, -14f),
            new Vector3(-12f, 0f, -13f)
        };

        for (int i = 0; i < daftarPeran.Length; i++)
        {
            Vector3 posWarga = CariTitikDatarBebas(pusatDesa + offsetAwal[i], pusatDesa.y);
            float skala = SkalaNpcKepalaDesa * (daftarPeran[i] == PeranNpcDesa.WargaIbuDesa ? 0.92f : 0.96f);
            VillageNpcController.BangunNpcDetailLowPoly(
                $"NPC_{daftarPeran[i]}_{i + 1}",
                daftarPeran[i],
                posWarga,
                skala,
                pusatDesa,
                false, // Warga desa bebas berjalan kemana-mana di area Desa!
                28f,
                parent
            );
        }
    }

    private void BuatLabelDunia(Transform parent, string teks, Vector3 localPos, Color warna)
    {
        GameObject obj = new GameObject("WorldLabel");
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;

        TextMesh tm = obj.AddComponent<TextMesh>();
        tm.text = teks;
        tm.fontSize = 48;
        tm.characterSize = 0.024f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = warna;

        _billboardLabels.Add(new InfoLabelDunia
        {
            transform = obj.transform,
            textMesh = tm,
            warnaAsli = warna
        });
    }

    private void PerbaruiBillboardLabel()
    {
        bool sembunyikanGlobal = !GameMenuController.IsGameplayActive ||
                                 StoryCutsceneAndTutorialManager.IsCutsceneAktif ||
                                 _shopTerbuka;

        Camera cam = _kameraPemain != null && _kameraPemain.enabled ? _kameraPemain : Camera.main;
        Vector3 posisiAcuan = _playerTransform != null
            ? _playerTransform.position
            : (cam != null ? cam.transform.position : Vector3.zero);
        bool punyaAcuan = _playerTransform != null || cam != null;

        for (int i = 0; i < _billboardLabels.Count; i++)
        {
            InfoLabelDunia info = _billboardLabels[i];
            Transform t = info.transform;
            if (t == null) continue;

            float jarak = punyaAcuan ? Vector3.Distance(posisiAcuan, t.position) : 0f;
            bool harusAktif = !sembunyikanGlobal && punyaAcuan && jarak < JarakMaksTampilLabel;

            if (t.gameObject.activeSelf != harusAktif)
            {
                t.gameObject.SetActive(harusAktif);
            }
            if (!harusAktif) continue;

            // Pudar halus saat pemain menjauh hingga benar-benar hilang pada JarakMaksTampilLabel
            if (info.textMesh != null)
            {
                float alpha = jarak <= JarakMulaiPudarLabel
                    ? 1f
                    : Mathf.Clamp01(1f - ((jarak - JarakMulaiPudarLabel) / (JarakMaksTampilLabel - JarakMulaiPudarLabel)));
                Color c = info.warnaAsli;
                c.a = info.warnaAsli.a * alpha;
                info.textMesh.color = c;
            }

            if (cam != null)
            {
                Vector3 dir = t.position - cam.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    t.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }
        }
    }

    private static Vector3 CariTitikDatarBebas(Vector3 target, float fallbackY)
    {
        float y = DayCycleEconomyManager.SampleTinggiTerrain(target.x, target.z, fallbackY);
        return new Vector3(target.x, y, target.z);
    }

    private static GameObject BuatBagianBox(Transform parent, string nama, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nama;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
        return go;
    }

    private static GameObject BuatBagianSphere(Transform parent, string nama, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = nama;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
        return go;
    }

    private static GameObject BuatBagianCylinder(Transform parent, string nama, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = nama;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
        return go;
    }

    private static Material BuatMat(string nama, Color warna)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material m = new Material(sh) { name = nama };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", warna);
        if (m.HasProperty("_Color")) m.SetColor("_Color", warna);
        return m;
    }

    // =========================================================================
    // PEMBANGUNAN UI TOKO DESA (uGUI)
    // =========================================================================

    private void SetShopTampil(bool tampil)
    {
        _shopTerbuka = tampil;
        if (_panelShop != null) _panelShop.SetActive(tampil);
        if (_rootGroup != null)
        {
            _rootGroup.alpha = tampil ? 1f : 0f;
            _rootGroup.interactable = tampil;
            _rootGroup.blocksRaycasts = tampil;
        }
    }

    private void BangunUITokoDesa()
    {
        if (FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
        {
            GameObject esObj = new GameObject("Global_EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }

        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 165;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();
        _rootGroup = gameObject.AddComponent<CanvasGroup>();

        _panelShop = BuatUIObject("Panel_TokoDesa", transform);
        SetStretchPenuh(_panelShop.GetComponent<RectTransform>());

        Image backdrop = _panelShop.AddComponent<Image>();
        backdrop.color = new Color(0.02f, 0.04f, 0.07f, 0.80f);
        backdrop.raycastTarget = true;

        GameObject card = BuatUIObject("Kartu_TokoDesa", _panelShop.transform);
        RectTransform rtCard = card.GetComponent<RectTransform>();
        rtCard.anchorMin = new Vector2(0.5f, 0.5f);
        rtCard.anchorMax = new Vector2(0.5f, 0.5f);
        rtCard.sizeDelta = new Vector2(1100f, 790f);

        Image bgCard = card.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanUtama(bgCard, 0.98f);

        GameObject border = BuatUIObject("Border", card.transform);
        SetStretchPenuh(border.GetComponent<RectTransform>());
        Image bImg = border.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(bImg, new Color(0.95f, 0.76f, 0.36f, 0.82f));
        bImg.raycastTarget = false;

        // Header Toko
        Text judul = BuatTeks(card.transform, "JudulShop", "TOKO PERALATAN PEMADAM DESA", 28, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
        RectTransform rtJ = judul.GetComponent<RectTransform>();
        rtJ.anchorMin = new Vector2(0f, 1f);
        rtJ.anchorMax = new Vector2(0.65f, 1f);
        rtJ.pivot = new Vector2(0f, 1f);
        rtJ.anchoredPosition = new Vector2(36f, -24f);
        rtJ.sizeDelta = new Vector2(0f, 40f);

        _teksSaldoShop = BuatTeks(card.transform, "SaldoShop", "SALDO KOIN:  0 KOIN", 22, FontStyle.Bold, TextAnchor.MiddleRight, new Color(1.0f, 0.86f, 0.30f, 1f));
        RectTransform rtS = _teksSaldoShop.GetComponent<RectTransform>();
        rtS.anchorMin = new Vector2(0.55f, 1f);
        rtS.anchorMax = new Vector2(1f, 1f);
        rtS.pivot = new Vector2(1f, 1f);
        rtS.anchoredPosition = new Vector2(-36f, -26f);
        rtS.sizeDelta = new Vector2(0f, 36f);

        _teksInfoStatusShop = BuatTeks(card.transform, "InfoStatusShop", "Beli Masker Anti-Asap & peralatan pendukung pemadaman dengan Koin hasil tugas harian.", 14, FontStyle.Italic, TextAnchor.MiddleLeft, new Color(0.76f, 0.84f, 0.94f, 0.90f));
        RectTransform rtI = _teksInfoStatusShop.GetComponent<RectTransform>();
        rtI.anchorMin = new Vector2(0f, 1f);
        rtI.anchorMax = new Vector2(1f, 1f);
        rtI.pivot = new Vector2(0f, 1f);
        rtI.anchoredPosition = new Vector2(36f, -66f);
        rtI.sizeDelta = new Vector2(-72f, 24f);

        // Grid 2 kolom x 5 baris untuk 10 barang
        _tombolBeli.Clear();
        _bgTombolBeli.Clear();
        _labelTombolBeli.Clear();

        for (int i = 0; i < Katalog.Length; i++)
        {
            int col = i % 2;
            int row = i / 2;
            float x = 36f + col * 520f;
            float y = -106f - row * 120f;
            BangunKartuItemShop(card.transform, i, Katalog[i], x, y);
        }

        // Tombol Tutup Toko di bawah
        GameObject btnTutupObj = BuatUIObject("Btn_TutupToko", card.transform);
        RectTransform rtTutup = btnTutupObj.GetComponent<RectTransform>();
        rtTutup.anchorMin = new Vector2(0.5f, 0f);
        rtTutup.anchorMax = new Vector2(0.5f, 0f);
        rtTutup.pivot = new Vector2(0.5f, 0f);
        rtTutup.anchoredPosition = new Vector2(0f, 22f);
        rtTutup.sizeDelta = new Vector2(300f, 48f);

        Image imgTutup = btnTutupObj.AddComponent<Image>();
        WoodUiTheme.TerapkanTombolKayu(imgTutup, WoodUiTheme.WarnaTombolNormal);

        Button btnTutup = btnTutupObj.AddComponent<Button>();
        btnTutup.targetGraphic = imgTutup;
        btnTutup.onClick.AddListener(() => TutupToko(true));

        Text lblTutup = BuatTeks(btnTutupObj.transform, "LblTutup", "TUTUP TOKO  [ESC]", 15, FontStyle.Bold, TextAnchor.MiddleCenter, WoodUiTheme.WarnaTeksKrem);
        SetStretchPenuh(lblTutup.GetComponent<RectTransform>());
        WoodUiTheme.TambahBayanganTeks(lblTutup.gameObject);
    }

    private void BangunKartuItemShop(Transform parent, int index, ItemKatalogShop item, float x, float y)
    {
        GameObject kartu = BuatUIObject($"ShopItem_{index}", parent);
        RectTransform rt = kartu.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(502f, 108f);

        Image bg = kartu.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bg, 0.95f);

        // Strip warna kiri
        GameObject strip = BuatUIObject("Strip", kartu.transform);
        RectTransform rtStrip = strip.GetComponent<RectTransform>();
        rtStrip.anchorMin = new Vector2(0f, 0.14f);
        rtStrip.anchorMax = new Vector2(0f, 0.86f);
        rtStrip.pivot = new Vector2(0f, 0.5f);
        rtStrip.anchoredPosition = new Vector2(8f, 0f);
        rtStrip.sizeDelta = new Vector2(6f, 0f);
        Image imgStrip = strip.AddComponent<Image>();
        imgStrip.color = item.warnaAksen;
        imgStrip.raycastTarget = false;

        string tagTipe = item.adalahGearPasif ? "GEAR PASIF" : "ALAT / SUPLAI";
        Text txtNama = BuatTeks(kartu.transform, "Nama", $"{item.nama}   <size=11><color=#9AB4D0>[{tagTipe}]</color></size>", 17, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
        txtNama.supportRichText = true;
        RectTransform rtNama = txtNama.GetComponent<RectTransform>();
        rtNama.anchorMin = new Vector2(0f, 1f);
        rtNama.anchorMax = new Vector2(1f, 1f);
        rtNama.pivot = new Vector2(0f, 1f);
        rtNama.anchoredPosition = new Vector2(24f, -10f);
        rtNama.sizeDelta = new Vector2(-36f, 26f);

        Text txtDesc = BuatTeks(kartu.transform, "Desc", item.deskripsi, 13, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.80f, 0.86f, 0.94f, 0.92f));
        RectTransform rtDesc = txtDesc.GetComponent<RectTransform>();
        rtDesc.anchorMin = new Vector2(0f, 0f);
        rtDesc.anchorMax = new Vector2(0.64f, 1f);
        rtDesc.offsetMin = new Vector2(24f, 12f);
        rtDesc.offsetMax = new Vector2(0f, -40f);

        // Tombol Beli di kanan bawah kartu
        GameObject btnObj = BuatUIObject("BtnBeli", kartu.transform);
        RectTransform rtBtn = btnObj.GetComponent<RectTransform>();
        rtBtn.anchorMin = new Vector2(1f, 0.5f);
        rtBtn.anchorMax = new Vector2(1f, 0.5f);
        rtBtn.pivot = new Vector2(1f, 0.5f);
        rtBtn.anchoredPosition = new Vector2(-14f, -12f);
        rtBtn.sizeDelta = new Vector2(158f, 44f);

        Image imgBtn = btnObj.AddComponent<Image>();
        WoodUiTheme.TerapkanTombolKayu(imgBtn, WoodUiTheme.WarnaTombolUtama);

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = imgBtn;
        int capturedIdx = index;
        btn.onClick.AddListener(() => BeliBarang(capturedIdx));

        Text lblBtn = BuatTeks(btnObj.transform, "LblBeli", $"BELI • {item.harga} KOIN", 13, FontStyle.Bold, TextAnchor.MiddleCenter, WoodUiTheme.WarnaTeksKrem);
        SetStretchPenuh(lblBtn.GetComponent<RectTransform>());
        WoodUiTheme.TambahBayanganTeks(lblBtn.gameObject);

        _tombolBeli.Add(btn);
        _bgTombolBeli.Add(imgBtn);
        _labelTombolBeli.Add(lblBtn);
    }

    private static bool CekTombolEsc()
    {
        bool esc = Input.GetKeyDown(KeyCode.Escape);
#if ENABLE_INPUT_SYSTEM
        if (!esc && Keyboard.current != null) esc = Keyboard.current.escapeKey.wasPressedThisFrame;
#endif
        return esc;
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
