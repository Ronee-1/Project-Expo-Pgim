using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Membangun dan memperbarui seluruh HUD permainan secara otomatis (Unity 6 uGUI):
/// 1. HUD Status Ringkas Tengah-Atas: LELAH!, TERPAPAR ASAP!, KEPANASAN API!, KEHABISAN OKSIGEN!, DARAH KRITIS!
/// 2. HUD Stats (Kiri-Bawah)  : Health, Oksigen, dan Sprint lengkap dengan ikon & animasi bar halus.
/// 3. HUD Item (Tengah-Bawah) : 4 Slot Tangan (APAR, Cangkul, Jaring, + Slot 4) lengkap dengan ikon & bar muatan.
/// 4. Reticle & Prompt Ambil  : Titik bidik tengah & petunjuk "[E] Ambil ..." saat mengarah ke objek item.
/// </summary>
[DisallowMultipleComponent]
public class PlayerHUD : MonoBehaviour
{
    public static PlayerHUD Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    [Header("Referensi Sistem (Otomatis Dicari Jika Kosong)")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private PlayerHotbar playerHotbar;

    [Header("Tema Warna Stats")]
    [SerializeField] private Color warnaHealth = new Color(0.94f, 0.27f, 0.27f, 1f);
    [SerializeField] private Color warnaOksigen = new Color(0.22f, 0.74f, 0.97f, 1f);
    [SerializeField] private Color warnaSprint = new Color(0.96f, 0.65f, 0.14f, 1f);
    [SerializeField] private Color warnaSprintLelah = new Color(0.85f, 0.36f, 0.20f, 1f);

    [Header("Tema Warna 4 Slot Tangan (Gaya Papan Kayu)")]
    [SerializeField] private Color warnaSlotNormal = new Color(0.86f, 0.80f, 0.72f, 0.94f);
    [SerializeField] private Color warnaSlotAktif = new Color(1.00f, 0.94f, 0.82f, 0.99f);
    [SerializeField] private Color warnaBorderNormal = new Color(0.78f, 0.58f, 0.32f, 0.55f);
    [SerializeField] private Color warnaBorderAktif = new Color(1.00f, 0.82f, 0.28f, 1f);

    [Header("Ukuran & Posisi UI Status (Lelah, Asap, dll.)")]
    [Tooltip("Skala ukuran panel status peringatan (Lelah, Terpapar Asap, dll.).")]
    [Range(0.5f, 1.5f)]
    [SerializeField] private float skalaPanelStatus = 1.0f;
    [Tooltip("Jarak vertikal panel status di atas titik tengah layar (crosshair).")]
    [SerializeField] private float offsetYPanelStatus = 155f;

    private class BarStatUI
    {
        public RectTransform fillRect;
        public RectTransform ghostRect;
        public Image fillImage;
        public Image iconBg;
        public Text labelNama;
        public Text labelNilai;
        public float nilaiTampil = 1f;
        public float nilaiGhost = 1f;
    }

    private class SlotTanganUI
    {
        public RectTransform rootRect;
        public Image bgImage;
        public Image borderImage;
        public Image indikatorAtas;
        public Image ikonItem;
        public Text teksNomor;
        public Text teksNama;
        public GameObject containerMuatan;
        public RectTransform fillMuatanRect;
        public Image fillMuatanImage;
        public float skalaSaatIni = 1f;
    }

    private class BannerStatusTengahUI
    {
        public GameObject rootObj;
        public RectTransform rootRect;
        public CanvasGroup canvasGroup;
        public Image bgImage;
        public Image borderImage;
        public Image stripKiri;
        public Image stripKanan;
        public Image ikonPeringatan;
        public Text teksJudulBesar;
        public Text teksSubjudul;
        public float alphaSaatIni;
        public float skalaSaatIni = 0.9f;
    }

    private struct InfoStatusAktif
    {
        public string judul;
        public string subjudul;
        public Color warnaAksen;
    }

    private const int MaksSlotBannerTengah = 3;

    private Canvas _canvas;
    private CanvasGroup _hudCanvasGroup;
    private Font _fontUtama;

    private BarStatUI _barHealth;
    private BarStatUI _barOksigen;
    private BarStatUI _barSprint;
    private readonly SlotTanganUI[] _slotUI = new SlotTanganUI[PlayerHotbar.JumlahSlotTangan];
    private RectTransform _rectContainerStatus;
    private readonly BannerStatusTengahUI[] _bannerStatusTengah = new BannerStatusTengahUI[MaksSlotBannerTengah];
    private readonly List<InfoStatusAktif> _daftarStatusAktif = new List<InfoStatusAktif>(4);

    private Text _teksInfoSlotAktif;
    private GameObject _panelPromptAmbil;
    private Text _teksPromptAmbil;
    private CanvasGroup _adsReticleGroup;
    private Image _vignetteBahaya;
    private Image _overlayBuramAsap;

    // UI Counter Api Dipadamkan (Sisi Kanan Layar)
    private RectTransform _rectPanelCounterKanan;
    private Image _borderCounterKanan;
    private Image _ikonApiCounterKanan;
    private Text _teksAngkaApiPadam;
    private Text _teksSubInfoApiPadam;
    private int _nilaiCounterTerakhir = -1;
    private int _sisaApiAktifTerakhir = -1;
    private float _skalaCounterKanan = 1f;
    private float _flashSuksesCounter = 0f;
    private float _timerPeringatanGaliGambut = 0f;
    private float _timerInfoGambutTerbuka = 0f;
    private float _timerNotifikasiCollectible = 0f;
    private string _judulNotifikasiCollectible = "";
    private string _subjudulNotifikasiCollectible = "";
    private Color _warnaNotifikasiCollectible = new Color(0.98f, 0.82f, 0.28f, 1f);

    // UI Jam & Siklus Waktu (Tengah-Atas Layar)
    private Image _borderJamTengahAtas;
    private Image _bgIkonJamAtas;
    private Image _ikonJamAtas;
    private Text _teksJamTengahAtas;
    private Text _teksFaseWaktuAtas;
    private RectTransform _fillProgresWaktuAtas;
    private Image _imgProgresWaktuAtas;
    private string _teksJamTerakhir = "";
    private string _teksFaseTerakhir = "";

    // UI Koin, Zona Aman Desa, & Gear Aktif (Sisi Kanan di bawah Counter Api)
    private Text _teksKoinHud;
    private Text _teksStatusDesaHud;
    private Text _teksGearAktifHud;
    private Image _borderKoinHud;

    // Cache aset prosedural agar bersih saat OnDestroy
    private readonly List<Texture2D> _teksturRuntime = new List<Texture2D>();
    private readonly List<Sprite> _spriteRuntime = new List<Sprite>();

    private Sprite _spriteKotakBulat;
    private Sprite _spriteBorderBulat;
    private Sprite _spriteLingkaran;
    private Sprite _spriteSegitigaPeringatan;
    private Sprite _spriteIkonApi;
    private Sprite _spriteIkonHealth;
    private Sprite _spriteIkonOksigen;
    private Sprite _spriteIkonSprint;

    private Sprite _spriteTanganKosong;
    private Sprite _spriteIkonApar;
    private Sprite _spriteIkonEmberAir;
    private Sprite _spriteIkonCangkul;
    private Sprite _spriteIkonJaring;
    private Sprite _spriteIkonPeta;
    private Sprite _spriteIkonMedkit;
    private Sprite _spriteIkonTabungO2;
    private Sprite _spriteIkonKapak;
    private Sprite _spriteIkonUmum;
    private Sprite _spriteIkonTranquilizer;
    private Sprite _spriteIkonTali;
    private Sprite _spriteIkonMatahari;
    private Sprite _spriteIkonBulanSabit;
    private Sprite _spriteIkonKoin;
    private Sprite _spriteVignette;

    // UI Panel Objektif Misi Per Hari (Kiri-Atas di bawah petunjuk Pause)
    private const int JumlahObjektifMisi = 5;
    private GameObject _panelObjektifRoot;
    private Text _teksJudulObjektif;
    private readonly Image[] _cekObjektif = new Image[JumlahObjektifMisi];
    private readonly Text[] _teksObjektif = new Text[JumlahObjektifMisi];
    private Text _teksPetunjukObjektif;
    private bool _objektifTerbuka = true;
    private float _timerRefreshObjektif = 0f;
    private readonly bool[] _objektifSelesai = new bool[JumlahObjektifMisi];
    private int _hariObjektifTerakhir = -1;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        SiapkanFontDanSpriteProsedural();
        BangunSeluruhAntarmukaHUD();
    }

    private void OnEnable()
    {
        PeatFire.OnPeringatanGaliTerlebihDahulu -= SaatPeringatanGaliGambut;
        PeatFire.OnPeringatanGaliTerlebihDahulu += SaatPeringatanGaliGambut;
        PeatFire.OnGambutTerbukaGlobal -= SaatGambutTerbukaUI;
        PeatFire.OnGambutTerbukaGlobal += SaatGambutTerbukaUI;
    }

    private void OnDisable()
    {
        PeatFire.OnPeringatanGaliTerlebihDahulu -= SaatPeringatanGaliGambut;
        PeatFire.OnGambutTerbukaGlobal -= SaatGambutTerbukaUI;
    }

    private void SaatPeringatanGaliGambut(PeatFire gambut)
    {
        _timerPeringatanGaliGambut = 2.6f;
    }

    private void SaatGambutTerbukaUI(PeatFire gambut)
    {
        _timerPeringatanGaliGambut = 0f;
        _timerInfoGambutTerbuka = 2.2f;
    }

    private void Start()
    {
        CariReferensiPemain();
        SegarkanTampilanSlot();
        PerbaruiBarStats(1f, true);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (playerHotbar != null)
        {
            playerHotbar.OnHotbarChanged -= SegarkanTampilanSlot;
        }

        for (int i = 0; i < _spriteRuntime.Count; i++)
        {
            if (_spriteRuntime[i] != null) Destroy(_spriteRuntime[i]);
        }
        for (int i = 0; i < _teksturRuntime.Count; i++)
        {
            if (_teksturRuntime[i] != null) Destroy(_teksturRuntime[i]);
        }
        _spriteRuntime.Clear();
        _teksturRuntime.Clear();
    }

    private void Update()
    {
        if (_canvas != null && !_canvas.enabled) return;

        CariReferensiPemain();
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) dt = 0.016f;

        PerbaruiBarStats(dt, false);
        PerbaruiJamSiklusTengahAtas();
        PerbaruiStatusBesarTengahLayar(dt);
        PerbaruiCounterApiKanan(dt);
        PerbaruiPanelKoinDanDesaKanan();
        PerbaruiPanelObjektif(dt);
        PerbaruiAnimasiSlotDanMuatan(dt);
        PerbaruiPromptInteraksi();
        PerbaruiReticleAds();
        PerbaruiVignetteBahaya(dt);
    }

    public void SetHudTampil(bool tampil)
    {
        if (_hudCanvasGroup == null) _hudCanvasGroup = GetComponent<CanvasGroup>();
        if (_hudCanvasGroup != null)
        {
            _hudCanvasGroup.alpha = tampil ? 1f : 0f;
            _hudCanvasGroup.interactable = false;
            _hudCanvasGroup.blocksRaycasts = false;
        }
        if (_canvas != null)
        {
            _canvas.enabled = tampil;
        }
    }

    public void SegarkanReferensiPemain()
    {
        PeatFire.OnPeringatanGaliTerlebihDahulu -= SaatPeringatanGaliGambut;
        PeatFire.OnPeringatanGaliTerlebihDahulu += SaatPeringatanGaliGambut;
        PeatFire.OnGambutTerbukaGlobal -= SaatGambutTerbukaUI;
        PeatFire.OnGambutTerbukaGlobal += SaatGambutTerbukaUI;
        _timerPeringatanGaliGambut = 0f;
        _timerInfoGambutTerbuka = 0f;
        _nilaiCounterTerakhir = -1;
        _sisaApiAktifTerakhir = -1;
        _flashSuksesCounter = 0f;
        _teksJamTerakhir = "";
        _teksFaseTerakhir = "";
        _timerRefreshObjektif = 0f;
        _hariObjektifTerakhir = -1;
        for (int i = 0; i < JumlahObjektifMisi; i++)
        {
            _objektifSelesai[i] = false;
        }
        playerStats = null;
        if (playerHotbar != null)
        {
            playerHotbar.OnHotbarChanged -= SegarkanTampilanSlot;
            playerHotbar = null;
        }
        CariReferensiPemain();
        SegarkanTampilanSlot();
    }

    private void CariReferensiPemain()
    {
        if (playerStats == null)
        {
            playerStats = PlayerStats.Instance != null
                ? PlayerStats.Instance
                : FindAnyObjectByType<PlayerStats>();
        }

        if (playerHotbar == null)
        {
            PlayerHotbar ditemukan = PlayerHotbar.Instance != null
                ? PlayerHotbar.Instance
                : FindAnyObjectByType<PlayerHotbar>();

            if (ditemukan != null)
            {
                playerHotbar = ditemukan;
                playerHotbar.OnHotbarChanged -= SegarkanTampilanSlot;
                playerHotbar.OnHotbarChanged += SegarkanTampilanSlot;
                SegarkanTampilanSlot();
            }
        }
    }

    // =========================================================================
    // PEMBANGUNAN HIERARKI UI (CANVAS, PERINGATAN TENGAH, STATS, 4 SLOT TANGAN)
    // =========================================================================

    private void BangunSeluruhAntarmukaHUD()
    {
        if (FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
        {
            GameObject esObj = new GameObject("Global_EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }

        _canvas = GetComponent<Canvas>();
        if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 50;

        _hudCanvasGroup = GetComponent<CanvasGroup>();
        if (_hudCanvasGroup == null) _hudCanvasGroup = gameObject.AddComponent<CanvasGroup>();
        _hudCanvasGroup.interactable = false;
        _hudCanvasGroup.blocksRaycasts = false;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        // 0. Overlay Vignette Halus (Efek Asap Pekat / Panas Api)
        BangunVignetteLayar();

        // 1. Panel HUD Stats: Health, Oksigen, Sprint (Kiri-Bawah)
        BangunPanelStatsKiriBawah();

        // 2. Panel HUD 4 Slot Tangan (Tengah-Bawah)
        BangunPanelEmpatSlotTangan();

        // 3. Crosshair Titik Tengah & Prompt Ambil Item
        BangunReticleDanPromptTengah();

        // 4. Panel Status Ringkas di Tengah-Atas Layar (LELAH, ASAP, API, KRITIS, dll.)
        BangunPanelPeringatanBesarTengah();

        // 5. Panel Counter Api yang Dipadamkan di Bagian Kanan Layar
        BangunPanelCounterApiKanan();

        // 5b. Panel Koin, Status Zona Desa, & Gear Toko di bawah Counter Api
        BangunPanelKoinDanDesaKanan();

        // 6. Petunjuk Singkat Pause & Pengaturan di Kiri-Atas Layar
        BangunPetunjukPauseKiriAtas();

        // 7. Panel Objektif Misi (Kiri-Atas di bawah Petunjuk Pause)
        BangunPanelObjektifKiriAtas();

        // 8. Panel Jam & Fase Siklus Waktu di Tengah-Atas Layar
        BangunPanelJamTengahAtas();

        if (!GameMenuController.IsGameplayActive)
        {
            SetHudTampil(false);
        }
    }

    private void BangunPetunjukPauseKiriAtas()
    {
        GameObject pillObj = BuatUIObject("Hint_PauseMenu_KiriAtas", transform);
        RectTransform rt = pillObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(28f, -26f);
        rt.sizeDelta = new Vector2(420f, 36f);

        Image bg = pillObj.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bg, 0.92f);
        bg.raycastTarget = false;

        GameObject borderObj = BuatUIObject("Border", pillObj.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        Image borderImg = borderObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(borderImg, new Color(0.84f, 0.64f, 0.34f, 0.58f));
        borderImg.raycastTarget = false;

        Text txt = BuatTeks(
            pillObj.transform,
            "LabelPauseHint",
            "[ESC] Pause  •  [I] / [Tab] Inventory  •  [O] Objektif",
            13,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(0.92f, 0.95f, 0.99f, 0.90f)
        );
        SetStretchPenuh(txt.GetComponent<RectTransform>());
    }

    private void BangunPanelObjektifKiriAtas()
    {
        _panelObjektifRoot = BuatUIObject("Panel_HUD_ObjektifKiriAtas", transform);
        RectTransform rt = _panelObjektifRoot.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(28f, -72f);
        rt.sizeDelta = new Vector2(430f, 236f);

        Image bg = _panelObjektifRoot.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bg, 0.93f);
        bg.raycastTarget = false;

        GameObject borderObj = BuatUIObject("BorderObjektif", _panelObjektifRoot.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        Image borderImg = borderObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(borderImg, new Color(0.86f, 0.66f, 0.36f, 0.62f));
        borderImg.raycastTarget = false;

        // Judul Panel Objektif
        _teksJudulObjektif = BuatTeks(
            _panelObjektifRoot.transform,
            "JudulObjektif",
            "OBJEKTIF MISI",
            16,
            FontStyle.Bold,
            TextAnchor.MiddleLeft,
            new Color(0.98f, 0.78f, 0.25f, 1f)
        );
        RectTransform rtJudul = _teksJudulObjektif.GetComponent<RectTransform>();
        rtJudul.anchorMin = new Vector2(0f, 1f);
        rtJudul.anchorMax = new Vector2(1f, 1f);
        rtJudul.pivot = new Vector2(0f, 1f);
        rtJudul.anchoredPosition = new Vector2(16f, -12f);
        rtJudul.sizeDelta = new Vector2(-32f, 24f);

        // 8 Baris Checklist Objektif
        for (int i = 0; i < JumlahObjektifMisi; i++)
        {
            float yPos = -42f - i * 26f;

            GameObject cekObj = BuatUIObject($"CekObjektif_{i}", _panelObjektifRoot.transform);
            RectTransform rtCek = cekObj.GetComponent<RectTransform>();
            rtCek.anchorMin = new Vector2(0f, 1f);
            rtCek.anchorMax = new Vector2(0f, 1f);
            rtCek.pivot = new Vector2(0f, 1f);
            rtCek.anchoredPosition = new Vector2(16f, yPos - 3f);
            rtCek.sizeDelta = new Vector2(16f, 16f);

            Image imgCek = cekObj.AddComponent<Image>();
            imgCek.sprite = _spriteKotakBulat;
            imgCek.type = Image.Type.Sliced;
            imgCek.color = new Color(0.45f, 0.50f, 0.58f, 0.55f);
            imgCek.raycastTarget = false;
            _cekObjektif[i] = imgCek;

            Text txtBaris = BuatTeks(
                _panelObjektifRoot.transform,
                $"TeksObjektif_{i}",
                "",
                13,
                FontStyle.Normal,
                TextAnchor.MiddleLeft,
                new Color(0.62f, 0.66f, 0.72f, 0.88f)
            );
            RectTransform rtTeks = txtBaris.GetComponent<RectTransform>();
            rtTeks.anchorMin = new Vector2(0f, 1f);
            rtTeks.anchorMax = new Vector2(1f, 1f);
            rtTeks.pivot = new Vector2(0f, 1f);
            rtTeks.anchoredPosition = new Vector2(40f, yPos);
            rtTeks.sizeDelta = new Vector2(-54f, 22f);
            _teksObjektif[i] = txtBaris;
        }

        // Petunjuk Objektif Aktif
        _teksPetunjukObjektif = BuatTeks(
            _panelObjektifRoot.transform,
            "PetunjukObjektif",
            "",
            12,
            FontStyle.Italic,
            TextAnchor.MiddleLeft,
            new Color(0.58f, 0.85f, 1.0f, 0.95f)
        );
        RectTransform rtHint = _teksPetunjukObjektif.GetComponent<RectTransform>();
        rtHint.anchorMin = new Vector2(0f, 1f);
        rtHint.anchorMax = new Vector2(1f, 1f);
        rtHint.pivot = new Vector2(0f, 1f);
        rtHint.anchoredPosition = new Vector2(16f, -178f);
        rtHint.sizeDelta = new Vector2(-32f, 22f);

        // Legenda Warna Ikon Hewan
        Text txtLegenda = BuatTeks(
            _panelObjektifRoot.transform,
            "LegendaIkonHewan",
            "Ikon hewan: Hijau = bisa diselamatkan  •  Merah = buas  •  Kuning = terbius",
            11,
            FontStyle.Normal,
            TextAnchor.MiddleLeft,
            new Color(0.84f, 0.78f, 0.66f, 0.88f)
        );
        RectTransform rtLeg = txtLegenda.GetComponent<RectTransform>();
        rtLeg.anchorMin = new Vector2(0f, 1f);
        rtLeg.anchorMax = new Vector2(1f, 1f);
        rtLeg.pivot = new Vector2(0f, 1f);
        rtLeg.anchoredPosition = new Vector2(16f, -204f);
        rtLeg.sizeDelta = new Vector2(-32f, 22f);
    }

    private bool PunyaItem(JenisItemTangan jenis)
    {
        if (playerHotbar != null && playerHotbar.CariIndexSlotBerdasarkanJenis(jenis) >= 0)
        {
            return true;
        }
        if (PlayerInventorySystem.Instance != null && PlayerInventorySystem.Instance.CariIndexTasBerdasarkanJenis(jenis) >= 0)
        {
            return true;
        }
        return false;
    }

    private void PerbaruiPanelObjektif(float dt)
    {
        if (_panelObjektifRoot == null) return;

        if (GameMenuController.IsGameplayActive)
        {
            bool tekanO = Input.GetKeyDown(KeyCode.O);
#if ENABLE_INPUT_SYSTEM
            if (!tekanO && Keyboard.current != null)
            {
                tekanO = Keyboard.current.oKey.wasPressedThisFrame;
            }
#endif
            if (tekanO)
            {
                _objektifTerbuka = !_objektifTerbuka;
                _panelObjektifRoot.SetActive(_objektifTerbuka);
                if (_objektifTerbuka) _timerRefreshObjektif = 0f;
            }
        }

        if (!_objektifTerbuka) return;

        _timerRefreshObjektif -= dt;
        if (_timerRefreshObjektif > 0f) return;
        _timerRefreshObjektif = 0.25f;

        DayCycleEconomyManager econ = DayCycleEconomyManager.Instance;
        StoryCutsceneAndTutorialManager story = StoryCutsceneAndTutorialManager.Instance;
        int hariKe = econ != null ? econ.HariKe : 1;

        if (_hariObjektifTerakhir != hariKe)
        {
            _hariObjektifTerakhir = hariKe;
            for (int i = 0; i < JumlahObjektifMisi; i++) _objektifSelesai[i] = false;
        }

        int apiHariIni = econ != null ? econ.ApiDipadamkanHariIni : (FlammableTree.JumlahApiDipadamkan + PeatFire.JumlahApiGambutDipadamkan);
        int sisaApi = FlammableTree.HitungApiPohonAktif() + PeatFire.HitungApiGambutAktif();
        int jinakHariIni = econ != null ? econ.HewanJinakHariIni : ForestAnimalAI.JumlahHewanDiselamatkan;
        int buasHariIni = econ != null ? econ.HewanBuasHariIni : ForestAnimalAI.JumlahHewanBuasDitangkap;
        int totalHewanHariIni = jinakHariIni + buasHariIni;

        string[] label;
        string[] petunjuk;

        if (hariKe == 1)
        {
            if (PunyaItem(JenisItemTangan.EmberAir) && PunyaItem(JenisItemTangan.Cangkul)) _objektifSelesai[0] = true;
            if (PunyaItem(JenisItemTangan.Jaring)) _objektifSelesai[1] = true;
            if (story != null && story.SudahTemukanKebakaran && sisaApi == 0 && apiHariIni >= 1) _objektifSelesai[2] = true;
            if (totalHewanHariIni >= 1) _objektifSelesai[3] = true;
            // Objektif 4 (Kembali ke Desa & lapor Pak Kades) selesai saat Hari 1 berakhir

            label = new[]
            {
                "Terima Ember Air & Cangkul dari Pak Kades",
                "Masuk ke tengah hutan & ambil Jaring di Sungai",
                story != null && story.SudahTemukanKebakaran
                    ? $"Padamkan titik kebakaran pertama ({apiHariIni}/{Mathf.Max(1, apiHariIni + sisaApi)})"
                    : "Periksa kondisi hutan di sekitar Sungai",
                $"Selamatkan satwa hutan (opsional: {totalHewanHariIni})",
                "Kembali ke Desa & lapor ke Pak Kades (< 19:00)"
            };

            petunjuk = new[]
            {
                "Ember Air & Cangkul otomatis masuk ke Hotbar setelah cutscene awal",
                "Ikuti jalan melewati tengah hutan menuju tepi sungai, lalu tekan [E]",
                "Gunakan Ember Air (isi ulang di sungai [E]) untuk memadamkan api",
                "Pegang Jaring lalu ayunkan [Klik Kiri / E] ke hewan berikon hijau (+75 Koin)",
                "Kembali ke Desa sebelum 19:00 lalu tekan [E] di dekat Pak Kades"
            };
        }
        else if (hariKe == 2)
        {
            bool sudahBukaAtauBeliShop =
                (story != null && story.PernahBukaToko) ||
                (playerStats != null && (playerStats.PunyaMaskerAsap || playerStats.PunyaBootTahanPanas)) ||
                (playerHotbar != null && playerHotbar.PunyaUpgradeNozzleApar);

            if (sudahBukaAtauBeliShop) _objektifSelesai[0] = true;
            if (story != null && story.SudahLihatPembakarHari2) _objektifSelesai[1] = true;
            if (story != null && story.SudahLihatPembakarHari2 && sisaApi == 0 && apiHariIni > 0) _objektifSelesai[2] = true;
            if (totalHewanHariIni >= 1) _objektifSelesai[3] = true;

            label = new[]
            {
                "Kunjungi Toko Desa [E] (Masker / Gear Pemadam)",
                "Selidiki cahaya mencurigakan di tengah hutan",
                story != null && story.SudahLihatPembakarHari2
                    ? $"Padamkan kebakaran besar hari ini ({apiHariIni}/{apiHariIni + sisaApi})"
                    : "Waspadai titik kebakaran di tengah hutan",
                $"Selamatkan / amankan satwa hutan ({totalHewanHariIni})",
                "Kembali ke Desa & lapor ke Pak Kades (< 19:00)"
            };

            petunjuk = new[]
            {
                "Tekan [E] di dekat Kios Toko Desa atau Pedagang untuk belanja Koin",
                "Masuk ke tengah hutan untuk memergoki penyebab kebakaran",
                "Api pohon: APAR / Ember  •  Api gambut: gali dulu pakai Cangkul",
                "Hewan hijau: wajib Jaring  •  Hewan merah buas: Bius + ikat Tali",
                "Kembali ke Desa sebelum 19:00 lalu lapor ke Pak Kades [E]"
            };
        }
        else
        {
            bool punyaPerlengkapan =
                (playerStats != null && (playerStats.PunyaMaskerAsap || playerStats.PunyaBootTahanPanas)) ||
                PunyaItem(JenisItemTangan.AparPemadam);

            if (punyaPerlengkapan) _objektifSelesai[0] = true;
            if (sisaApi == 0 && apiHariIni > 0) _objektifSelesai[1] = true;
            if (jinakHariIni >= 1) _objektifSelesai[2] = true;
            if (buasHariIni >= 1) _objektifSelesai[3] = true;

            label = new[]
            {
                "Lengkapi perlengkapan di Toko Desa [E]",
                $"Padamkan kebakaran hutan hari ini ({apiHariIni}/{apiHariIni + sisaApi})",
                $"Selamatkan satwa jinak berikon hijau ({jinakHariIni})",
                $"Amankan satwa buas (Tranquilizer + Tali: {buasHariIni})",
                "Kembali ke Desa & lapor ke Pak Kades (< 19:00)"
            };

            petunjuk = new[]
            {
                "Beli Masker Anti-Asap, Boot, Nozzle Pro, atau APAR di Toko Desa",
                "Api pohon: APAR / Ember  •  Api gambut: gali dulu pakai Cangkul",
                "Pegang Jaring lalu ayunkan [Klik Kiri / E] ke satwa berikon hijau",
                "Tembak bius (Tranquilizer) lalu ikat dengan Tali (+120 Koin)",
                "Kembali ke Desa sebelum 19:00 lalu tekan [E] di dekat Pak Kades"
            };
        }

        int indexAktif = -1;
        for (int i = 0; i < JumlahObjektifMisi; i++)
        {
            if (!_objektifSelesai[i])
            {
                indexAktif = i;
                break;
            }
        }

        Color warnaCekSelesai = new Color(0.36f, 0.94f, 0.56f, 1f);
        Color warnaTeksSelesai = new Color(0.68f, 0.92f, 0.72f, 0.88f);
        Color warnaCekAktif = new Color(1.00f, 0.82f, 0.30f, 1f);
        Color warnaCekTunda = new Color(0.62f, 0.52f, 0.40f, 0.60f);
        Color warnaTeksTunda = new Color(0.84f, 0.77f, 0.66f, 0.88f);

        for (int i = 0; i < JumlahObjektifMisi; i++)
        {
            Text t = _teksObjektif[i];
            Image cek = _cekObjektif[i];
            if (t == null || cek == null) continue;

            if (t.text != label[i]) t.text = label[i];

            if (_objektifSelesai[i])
            {
                cek.color = warnaCekSelesai;
                t.color = warnaTeksSelesai;
                t.fontStyle = FontStyle.Normal;
            }
            else if (i == indexAktif)
            {
                cek.color = warnaCekAktif;
                t.color = WoodUiTheme.WarnaTeksKrem;
                t.fontStyle = FontStyle.Bold;
            }
            else
            {
                cek.color = warnaCekTunda;
                t.color = warnaTeksTunda;
                t.fontStyle = FontStyle.Normal;
            }
        }

        string judulMisi = $"OBJEKTIF HARI {hariKe}";
        if (_teksJudulObjektif != null)
        {
            if (_teksJudulObjektif.text != judulMisi) _teksJudulObjektif.text = judulMisi;
            _teksJudulObjektif.color = indexAktif < 0 ? warnaCekSelesai : warnaCekAktif;
        }
        if (_teksPetunjukObjektif != null)
        {
            string hintBaru = indexAktif >= 0 ? petunjuk[indexAktif] : "Semua objektif hari ini selesai — lapor ke Pak Kades!";
            if (_teksPetunjukObjektif.text != hintBaru) _teksPetunjukObjektif.text = hintBaru;
        }
    }

    private void BangunPanelJamTengahAtas()
    {
        GameObject clockRoot = BuatUIObject("Panel_HUD_JamTengahAtas", transform);
        RectTransform rt = clockRoot.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -22f);
        rt.sizeDelta = new Vector2(236f, 66f);

        Image bg = clockRoot.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bg, 0.94f);
        bg.raycastTarget = false;

        GameObject borderObj = BuatUIObject("BorderJam", clockRoot.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        _borderJamTengahAtas = borderObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(_borderJamTengahAtas, new Color(0.92f, 0.74f, 0.40f, 0.70f));
        _borderJamTengahAtas.raycastTarget = false;

        // Lencana ikon Matahari / Bulan di sisi kiri kartu jam
        GameObject badgeObj = BuatUIObject("BadgeIkonWaktu", clockRoot.transform);
        RectTransform rtBadge = badgeObj.GetComponent<RectTransform>();
        rtBadge.anchorMin = new Vector2(0f, 0.5f);
        rtBadge.anchorMax = new Vector2(0f, 0.5f);
        rtBadge.pivot = new Vector2(0f, 0.5f);
        rtBadge.anchoredPosition = new Vector2(14f, 2f);
        rtBadge.sizeDelta = new Vector2(40f, 40f);

        _bgIkonJamAtas = badgeObj.AddComponent<Image>();
        _bgIkonJamAtas.sprite = _spriteKotakBulat;
        _bgIkonJamAtas.type = Image.Type.Sliced;
        _bgIkonJamAtas.color = new Color(0.16f, 0.20f, 0.32f, 0.92f);
        _bgIkonJamAtas.raycastTarget = false;

        GameObject glyphObj = BuatUIObject("IkonMatahariBulan", badgeObj.transform);
        RectTransform rtGlyph = glyphObj.GetComponent<RectTransform>();
        rtGlyph.anchorMin = new Vector2(0.5f, 0.5f);
        rtGlyph.anchorMax = new Vector2(0.5f, 0.5f);
        rtGlyph.sizeDelta = new Vector2(26f, 26f);
        _ikonJamAtas = glyphObj.AddComponent<Image>();
        _ikonJamAtas.sprite = _spriteIkonMatahari;
        _ikonJamAtas.color = new Color(0.75f, 0.80f, 1.0f, 1f);
        _ikonJamAtas.raycastTarget = false;

        // Angka jam besar (mis. 04:45)
        _teksJamTengahAtas = BuatTeks(
            clockRoot.transform,
            "TeksJamUtama",
            "04:45",
            24,
            FontStyle.Bold,
            TextAnchor.LowerLeft,
            new Color(0.97f, 0.98f, 1.0f, 0.98f)
        );
        RectTransform rtJam = _teksJamTengahAtas.GetComponent<RectTransform>();
        rtJam.anchorMin = new Vector2(0f, 0.42f);
        rtJam.anchorMax = new Vector2(1f, 1f);
        rtJam.offsetMin = new Vector2(66f, 0f);
        rtJam.offsetMax = new Vector2(-14f, -6f);

        // Label fase waktu & hari (mis. SUBUH • HARI 1)
        _teksFaseWaktuAtas = BuatTeks(
            clockRoot.transform,
            "TeksFaseWaktu",
            "SUBUH  •  HARI 1",
            11,
            FontStyle.Bold,
            TextAnchor.UpperLeft,
            new Color(0.72f, 0.78f, 1.0f, 0.94f)
        );
        RectTransform rtFase = _teksFaseWaktuAtas.GetComponent<RectTransform>();
        rtFase.anchorMin = new Vector2(0f, 0f);
        rtFase.anchorMax = new Vector2(1f, 0.44f);
        rtFase.offsetMin = new Vector2(67f, 9f);
        rtFase.offsetMax = new Vector2(-14f, 0f);

        // Bar progres tipis sepanjang dasar kartu jam
        GameObject trackObj = BuatUIObject("TrackSiklusHari", clockRoot.transform);
        RectTransform rtTrack = trackObj.GetComponent<RectTransform>();
        rtTrack.anchorMin = new Vector2(0f, 0f);
        rtTrack.anchorMax = new Vector2(1f, 0f);
        rtTrack.pivot = new Vector2(0.5f, 0f);
        rtTrack.offsetMin = new Vector2(14f, 5f);
        rtTrack.offsetMax = new Vector2(-14f, 8.5f);

        Image trackImg = trackObj.AddComponent<Image>();
        trackImg.color = new Color(1f, 1f, 1f, 0.10f);
        trackImg.raycastTarget = false;

        GameObject fillObj = BuatUIObject("FillSiklusHari", trackObj.transform);
        _fillProgresWaktuAtas = fillObj.GetComponent<RectTransform>();
        SetStretchPenuh(_fillProgresWaktuAtas);
        _imgProgresWaktuAtas = fillObj.AddComponent<Image>();
        _imgProgresWaktuAtas.color = new Color(0.68f, 0.74f, 1.0f, 0.90f);
        _imgProgresWaktuAtas.raycastTarget = false;
    }

    private void PerbaruiJamSiklusTengahAtas()
    {
        if (_teksJamTengahAtas == null) return;

        DayNightCycleSystem siklus = DayNightCycleSystem.Instance != null
            ? DayNightCycleSystem.Instance
            : DayNightCycleSystem.PastikanTersedia();
        if (siklus == null) return;

        string strJam = siklus.TeksJam24;
        if (_teksJamTerakhir != strJam)
        {
            _teksJamTerakhir = strJam;
            _teksJamTengahAtas.text = strJam;
        }

        string strFase = siklus.JamSaatIni >= 16.5f
            ? $"{siklus.NamaFaseSaatIni}  •  BATAS 19:00"
            : $"{siklus.NamaFaseSaatIni}  •  HARI {siklus.HariKe} (< 19:00)";
        Color aksen = siklus.JamSaatIni >= 18.0f
            ? new Color(1.0f, 0.34f, 0.28f, 1f)
            : siklus.WarnaAksenFaseSaatIni;

        if (_teksFaseTerakhir != strFase)
        {
            _teksFaseTerakhir = strFase;
            if (_teksFaseWaktuAtas != null)
            {
                _teksFaseWaktuAtas.text = strFase;
                _teksFaseWaktuAtas.color = Color.Lerp(aksen, Color.white, 0.22f);
            }
        }

        if (_ikonJamAtas != null)
        {
            bool pakaiIkonBulan = siklus.AdalahMalamAtauSubuhGelap;
            Sprite targetSprite = pakaiIkonBulan ? _spriteIkonBulanSabit : _spriteIkonMatahari;
            if (_ikonJamAtas.sprite != targetSprite)
            {
                _ikonJamAtas.sprite = targetSprite;
            }
            _ikonJamAtas.color = aksen;
        }

        if (_bgIkonJamAtas != null)
        {
            _bgIkonJamAtas.color = new Color(aksen.r * 0.24f, aksen.g * 0.24f, aksen.b * 0.28f, 0.92f);
        }

        if (_borderJamTengahAtas != null)
        {
            _borderJamTengahAtas.color = new Color(aksen.r, aksen.g, aksen.b, 0.34f);
        }

        if (_fillProgresWaktuAtas != null)
        {
            _fillProgresWaktuAtas.anchorMax = new Vector2(siklus.RasioHari01, 1f);
        }
        if (_imgProgresWaktuAtas != null)
        {
            _imgProgresWaktuAtas.color = new Color(aksen.r, aksen.g, aksen.b, 0.90f);
        }
    }

    private void BangunVignetteLayar()
    {
        GameObject blurObj = BuatUIObject("HazardBlurHaze", transform);
        SetStretchPenuh(blurObj.GetComponent<RectTransform>());
        _overlayBuramAsap = blurObj.AddComponent<Image>();
        _overlayBuramAsap.color = new Color(0.28f, 0.22f, 0.17f, 0f);
        _overlayBuramAsap.raycastTarget = false;

        GameObject vigObj = BuatUIObject("HazardVignette", transform);
        SetStretchPenuh(vigObj.GetComponent<RectTransform>());

        _vignetteBahaya = vigObj.AddComponent<Image>();
        _vignetteBahaya.sprite = _spriteVignette;
        _vignetteBahaya.color = new Color(0f, 0f, 0f, 0f);
        _vignetteBahaya.raycastTarget = false;
    }

    private void BangunPanelPeringatanBesarTengah()
    {
        GameObject container = BuatUIObject("Panel_StatusRingkas_TengahLayar", transform);
        _rectContainerStatus = container.GetComponent<RectTransform>();
        _rectContainerStatus.anchorMin = new Vector2(0.5f, 0.5f);
        _rectContainerStatus.anchorMax = new Vector2(0.5f, 0.5f);
        _rectContainerStatus.pivot = new Vector2(0.5f, 0f);
        // Posisi ringkas di atas titik tengah agar jelas terbaca tanpa menutupi arah bidikan
        _rectContainerStatus.anchoredPosition = new Vector2(0f, offsetYPanelStatus);
        _rectContainerStatus.sizeDelta = new Vector2(300f, 136f);
        _rectContainerStatus.localScale = Vector3.one * Mathf.Clamp(skalaPanelStatus, 0.4f, 2f);

        for (int i = 0; i < MaksSlotBannerTengah; i++)
        {
            float offsetY = i * 45f;
            _bannerStatusTengah[i] = BuatSatuBannerStatusBesar(container.transform, i, offsetY);
        }
    }

    private BannerStatusTengahUI BuatSatuBannerStatusBesar(Transform parent, int index, float offsetY)
    {
        BannerStatusTengahUI b = new BannerStatusTengahUI();

        b.rootObj = BuatUIObject($"BannerStatus_{index + 1}", parent);
        b.rootRect = b.rootObj.GetComponent<RectTransform>();
        b.rootRect.anchorMin = new Vector2(0.5f, 0f);
        b.rootRect.anchorMax = new Vector2(0.5f, 0f);
        b.rootRect.pivot = new Vector2(0.5f, 0f);
        b.rootRect.anchoredPosition = new Vector2(0f, offsetY);
        b.rootRect.sizeDelta = new Vector2(288f, 40f);

        b.canvasGroup = b.rootObj.AddComponent<CanvasGroup>();
        b.canvasGroup.alpha = 0f;
        b.canvasGroup.interactable = false;
        b.canvasGroup.blocksRaycasts = false;

        // Latar papan kayu ringkas & rapi
        b.bgImage = b.rootObj.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(b.bgImage, 0.94f);
        b.bgImage.raycastTarget = false;

        // Border halus di sekeliling badge status
        GameObject borderObj = BuatUIObject("GlowBorder", b.rootObj.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        b.borderImage = borderObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(b.borderImage, new Color(1f, 0.72f, 0.24f, 0.82f));
        b.borderImage.raycastTarget = false;

        // Strip aksen tipis kiri & kanan
        GameObject sKiri = BuatUIObject("StripKiri", b.rootObj.transform);
        RectTransform rtKiri = sKiri.GetComponent<RectTransform>();
        rtKiri.anchorMin = new Vector2(0f, 0.26f);
        rtKiri.anchorMax = new Vector2(0f, 0.74f);
        rtKiri.pivot = new Vector2(0f, 0.5f);
        rtKiri.anchoredPosition = new Vector2(4.5f, 0f);
        rtKiri.sizeDelta = new Vector2(3f, 0f);
        b.stripKiri = sKiri.AddComponent<Image>();
        b.stripKiri.raycastTarget = false;

        GameObject sKanan = BuatUIObject("StripKanan", b.rootObj.transform);
        RectTransform rtKanan = sKanan.GetComponent<RectTransform>();
        rtKanan.anchorMin = new Vector2(1f, 0.26f);
        rtKanan.anchorMax = new Vector2(1f, 0.74f);
        rtKanan.pivot = new Vector2(1f, 0.5f);
        rtKanan.anchoredPosition = new Vector2(-4.5f, 0f);
        rtKanan.sizeDelta = new Vector2(3f, 0f);
        b.stripKanan = sKanan.AddComponent<Image>();
        b.stripKanan.raycastTarget = false;

        // Ikon Segitiga Tanda Seru kecil di sisi kiri
        GameObject ikonObj = BuatUIObject("IkonPeringatan", b.rootObj.transform);
        RectTransform rtIkon = ikonObj.GetComponent<RectTransform>();
        rtIkon.anchorMin = new Vector2(0f, 0.5f);
        rtIkon.anchorMax = new Vector2(0f, 0.5f);
        rtIkon.pivot = new Vector2(0f, 0.5f);
        rtIkon.anchoredPosition = new Vector2(12f, 0f);
        rtIkon.sizeDelta = new Vector2(18f, 18f);
        b.ikonPeringatan = ikonObj.AddComponent<Image>();
        b.ikonPeringatan.sprite = _spriteSegitigaPeringatan;
        b.ikonPeringatan.preserveAspect = true;
        b.ikonPeringatan.raycastTarget = false;

        // Teks judul status ringkas ("LELAH!", "TERPAPAR ASAP!", "KEPANASAN API!", dll.)
        b.teksJudulBesar = BuatTeks(
            b.rootObj.transform,
            "JudulStatus",
            "PERINGATAN!",
            13,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            Color.white
        );
        RectTransform rtJudul = b.teksJudulBesar.GetComponent<RectTransform>();
        rtJudul.anchorMin = new Vector2(0f, 0.45f);
        rtJudul.anchorMax = new Vector2(1f, 1f);
        rtJudul.offsetMin = new Vector2(34f, 0f);
        rtJudul.offsetMax = new Vector2(-12f, -2f);

        Outline outlineJudul = b.teksJudulBesar.gameObject.AddComponent<Outline>();
        outlineJudul.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outlineJudul.effectDistance = new Vector2(1f, -1f);

        // Subjudul penjelasan singkat di bawah judul
        b.teksSubjudul = BuatTeks(
            b.rootObj.transform,
            "SubjudulStatus",
            "",
            10,
            FontStyle.Normal,
            TextAnchor.MiddleCenter,
            new Color(0.90f, 0.94f, 0.98f, 0.90f)
        );
        RectTransform rtSub = b.teksSubjudul.GetComponent<RectTransform>();
        rtSub.anchorMin = new Vector2(0f, 0f);
        rtSub.anchorMax = new Vector2(1f, 0.48f);
        rtSub.offsetMin = new Vector2(34f, 3f);
        rtSub.offsetMax = new Vector2(-12f, 0f);

        b.rootObj.SetActive(false);
        return b;
    }

    private void BangunPanelStatsKiriBawah()
    {
        GameObject panelStats = BuatUIObject("Panel_HUD_Stats", transform);
        RectTransform rtPanel = panelStats.GetComponent<RectTransform>();
        rtPanel.anchorMin = new Vector2(0f, 0f);
        rtPanel.anchorMax = new Vector2(0f, 0f);
        rtPanel.pivot = new Vector2(0f, 0f);
        rtPanel.anchoredPosition = new Vector2(28f, 26f);
        rtPanel.sizeDelta = new Vector2(336f, 168f);

        Image bgPanel = panelStats.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bgPanel, 0.94f);
        bgPanel.raycastTarget = false;

        GameObject borderObj = BuatUIObject("PanelBorder", panelStats.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        Image borderImg = borderObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(borderImg, new Color(0.86f, 0.66f, 0.36f, 0.65f));
        borderImg.raycastTarget = false;

        _barHealth = BuatBarStatTunggal(panelStats.transform, "Bar_Health", "HEALTH", _spriteIkonHealth, warnaHealth, -16f);
        _barOksigen = BuatBarStatTunggal(panelStats.transform, "Bar_Oksigen", "OKSIGEN", _spriteIkonOksigen, warnaOksigen, -66f);
        _barSprint = BuatBarStatTunggal(panelStats.transform, "Bar_Sprint", "SPRINT", _spriteIkonSprint, warnaSprint, -116f);
    }

    private BarStatUI BuatBarStatTunggal(
        Transform parent,
        string namaObj,
        string judulStat,
        Sprite ikonSprite,
        Color warnaUtama,
        float posYDariAtas)
    {
        BarStatUI bar = new BarStatUI();

        GameObject rowObj = BuatUIObject(namaObj, parent);
        RectTransform rtRow = rowObj.GetComponent<RectTransform>();
        rtRow.anchorMin = new Vector2(0f, 1f);
        rtRow.anchorMax = new Vector2(1f, 1f);
        rtRow.pivot = new Vector2(0.5f, 1f);
        rtRow.anchoredPosition = new Vector2(0f, posYDariAtas);
        rtRow.sizeDelta = new Vector2(-28f, 38f);

        GameObject iconBadge = BuatUIObject("IconBadge", rowObj.transform);
        RectTransform rtBadge = iconBadge.GetComponent<RectTransform>();
        rtBadge.anchorMin = new Vector2(0f, 0.5f);
        rtBadge.anchorMax = new Vector2(0f, 0.5f);
        rtBadge.pivot = new Vector2(0f, 0.5f);
        rtBadge.anchoredPosition = Vector2.zero;
        rtBadge.sizeDelta = new Vector2(34f, 34f);

        bar.iconBg = iconBadge.AddComponent<Image>();
        bar.iconBg.sprite = _spriteKotakBulat;
        bar.iconBg.type = Image.Type.Sliced;
        bar.iconBg.color = new Color(warnaUtama.r * 0.28f, warnaUtama.g * 0.28f, warnaUtama.b * 0.28f, 0.92f);
        bar.iconBg.raycastTarget = false;

        GameObject iconGlyph = BuatUIObject("IconGlyph", iconBadge.transform);
        RectTransform rtGlyph = iconGlyph.GetComponent<RectTransform>();
        rtGlyph.anchorMin = new Vector2(0.5f, 0.5f);
        rtGlyph.anchorMax = new Vector2(0.5f, 0.5f);
        rtGlyph.sizeDelta = new Vector2(22f, 22f);
        Image imgGlyph = iconGlyph.AddComponent<Image>();
        imgGlyph.sprite = ikonSprite;
        imgGlyph.color = warnaUtama;
        imgGlyph.raycastTarget = false;

        bar.labelNama = BuatTeks(
            rowObj.transform,
            "LabelNama",
            judulStat,
            13,
            FontStyle.Bold,
            TextAnchor.LowerLeft,
            new Color(0.92f, 0.95f, 0.98f, 0.95f)
        );
        RectTransform rtNama = bar.labelNama.GetComponent<RectTransform>();
        rtNama.anchorMin = new Vector2(0f, 0.5f);
        rtNama.anchorMax = new Vector2(1f, 1f);
        rtNama.offsetMin = new Vector2(44f, 1f);
        rtNama.offsetMax = new Vector2(-65f, 0f);

        bar.labelNilai = BuatTeks(
            rowObj.transform,
            "LabelNilai",
            "100%",
            13,
            FontStyle.Bold,
            TextAnchor.LowerRight,
            new Color(0.85f, 0.90f, 0.96f, 0.92f)
        );
        RectTransform rtNilai = bar.labelNilai.GetComponent<RectTransform>();
        rtNilai.anchorMin = new Vector2(0f, 0.5f);
        rtNilai.anchorMax = new Vector2(1f, 1f);
        rtNilai.offsetMin = new Vector2(160f, 1f);
        rtNilai.offsetMax = new Vector2(0f, 0f);

        GameObject trackObj = BuatUIObject("Track", rowObj.transform);
        RectTransform rtTrack = trackObj.GetComponent<RectTransform>();
        rtTrack.anchorMin = new Vector2(0f, 0f);
        rtTrack.anchorMax = new Vector2(1f, 0f);
        rtTrack.pivot = new Vector2(0f, 0f);
        rtTrack.offsetMin = new Vector2(44f, 3f);
        rtTrack.offsetMax = new Vector2(0f, 15f);

        Image trackImg = trackObj.AddComponent<Image>();
        trackImg.sprite = _spriteKotakBulat;
        trackImg.type = Image.Type.Sliced;
        trackImg.color = new Color(0.02f, 0.03f, 0.05f, 0.85f);
        trackImg.raycastTarget = false;

        RectMask2D mask = trackObj.AddComponent<RectMask2D>();
        mask.padding = Vector4.zero;

        GameObject ghostObj = BuatUIObject("GhostFill", trackObj.transform);
        bar.ghostRect = ghostObj.GetComponent<RectTransform>();
        SetStretchPenuh(bar.ghostRect);
        Image ghostImg = ghostObj.AddComponent<Image>();
        ghostImg.color = new Color(1f, 1f, 1f, 0.32f);
        ghostImg.raycastTarget = false;

        GameObject fillObj = BuatUIObject("MainFill", trackObj.transform);
        bar.fillRect = fillObj.GetComponent<RectTransform>();
        SetStretchPenuh(bar.fillRect);
        bar.fillImage = fillObj.AddComponent<Image>();
        bar.fillImage.color = warnaUtama;
        bar.fillImage.raycastTarget = false;

        GameObject glossObj = BuatUIObject("TopGloss", fillObj.transform);
        RectTransform rtGloss = glossObj.GetComponent<RectTransform>();
        rtGloss.anchorMin = new Vector2(0f, 0.55f);
        rtGloss.anchorMax = new Vector2(1f, 1f);
        rtGloss.offsetMin = Vector2.zero;
        rtGloss.offsetMax = Vector2.zero;
        Image glossImg = glossObj.AddComponent<Image>();
        glossImg.color = new Color(1f, 1f, 1f, 0.18f);
        glossImg.raycastTarget = false;

        return bar;
    }

    private void BangunPanelEmpatSlotTangan()
    {
        const float lebarSlot = 82f;
        const float jarakAntarSlot = 12f;
        float lebarTotal = (PlayerHotbar.JumlahSlotTangan * lebarSlot) + ((PlayerHotbar.JumlahSlotTangan - 1) * jarakAntarSlot);
        float lebarDock = lebarTotal + 28f;

        GameObject dockRoot = BuatUIObject("Panel_HUD_5SlotTangan", transform);
        RectTransform rtDock = dockRoot.GetComponent<RectTransform>();
        rtDock.anchorMin = new Vector2(0.5f, 0f);
        rtDock.anchorMax = new Vector2(0.5f, 0f);
        rtDock.pivot = new Vector2(0.5f, 0f);
        rtDock.anchoredPosition = new Vector2(0f, 26f);
        rtDock.sizeDelta = new Vector2(lebarDock, 102f);

        Image dockBg = dockRoot.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanUtama(dockBg, 0.95f);
        dockBg.raycastTarget = false;

        GameObject dockBorder = BuatUIObject("DockBorder", dockRoot.transform);
        SetStretchPenuh(dockBorder.GetComponent<RectTransform>());
        Image dockBorderImg = dockBorder.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(dockBorderImg, new Color(0.88f, 0.68f, 0.36f, 0.72f));
        dockBorderImg.raycastTarget = false;

        GameObject infoBanner = BuatUIObject("BannerSlotAktif", dockRoot.transform);
        RectTransform rtBanner = infoBanner.GetComponent<RectTransform>();
        rtBanner.anchorMin = new Vector2(0.5f, 1f);
        rtBanner.anchorMax = new Vector2(0.5f, 1f);
        rtBanner.pivot = new Vector2(0.5f, 0f);
        rtBanner.anchoredPosition = new Vector2(0f, 8f);
        rtBanner.sizeDelta = new Vector2(Mathf.Max(460f, lebarDock), 28f);

        Image bannerBg = infoBanner.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bannerBg, 0.92f);
        bannerBg.raycastTarget = false;

        _teksInfoSlotAktif = BuatTeks(
            infoBanner.transform,
            "TeksSlotAktif",
            "Slot Tangan [1] : Tangan Kosong",
            13,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(0.95f, 0.96f, 0.98f, 0.92f)
        );
        SetStretchPenuh(_teksInfoSlotAktif.GetComponent<RectTransform>());

        float mulaiX = -lebarTotal * 0.5f + (lebarSlot * 0.5f);

        for (int i = 0; i < PlayerHotbar.JumlahSlotTangan; i++)
        {
            float posX = mulaiX + i * (lebarSlot + jarakAntarSlot);
            _slotUI[i] = BuatSatuKotakSlotTangan(dockRoot.transform, i, posX, lebarSlot);
        }
    }

    private SlotTanganUI BuatSatuKotakSlotTangan(Transform parent, int index, float posX, float ukuran)
    {
        SlotTanganUI ui = new SlotTanganUI();

        GameObject slotObj = BuatUIObject($"SlotTangan_{index + 1}", parent);
        ui.rootRect = slotObj.GetComponent<RectTransform>();
        ui.rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        ui.rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        ui.rootRect.pivot = new Vector2(0.5f, 0.5f);
        ui.rootRect.anchoredPosition = new Vector2(posX, 0f);
        ui.rootRect.sizeDelta = new Vector2(ukuran, ukuran);

        ui.bgImage = slotObj.AddComponent<Image>();
        ui.bgImage.sprite = WoodUiTheme.SpritePapanGelap;
        ui.bgImage.type = Image.Type.Sliced;
        ui.bgImage.color = warnaSlotNormal;
        ui.bgImage.raycastTarget = false;

        GameObject borderObj = BuatUIObject("Border", slotObj.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        ui.borderImage = borderObj.AddComponent<Image>();
        ui.borderImage.sprite = WoodUiTheme.SpriteBingkaiKayu;
        ui.borderImage.type = Image.Type.Sliced;
        ui.borderImage.color = warnaBorderNormal;
        ui.borderImage.raycastTarget = false;

        GameObject aksenObj = BuatUIObject("IndikatorAktif", slotObj.transform);
        RectTransform rtAksen = aksenObj.GetComponent<RectTransform>();
        rtAksen.anchorMin = new Vector2(0.22f, 1f);
        rtAksen.anchorMax = new Vector2(0.78f, 1f);
        rtAksen.pivot = new Vector2(0.5f, 1f);
        rtAksen.anchoredPosition = new Vector2(0f, -2f);
        rtAksen.sizeDelta = new Vector2(0f, 3.5f);
        ui.indikatorAtas = aksenObj.AddComponent<Image>();
        ui.indikatorAtas.color = warnaBorderAktif;
        ui.indikatorAtas.raycastTarget = false;

        GameObject ikonObj = BuatUIObject("IkonItem", slotObj.transform);
        RectTransform rtIkon = ikonObj.GetComponent<RectTransform>();
        rtIkon.anchorMin = new Vector2(0.5f, 0.5f);
        rtIkon.anchorMax = new Vector2(0.5f, 0.5f);
        rtIkon.anchoredPosition = new Vector2(0f, 5f);
        rtIkon.sizeDelta = new Vector2(44f, 44f);
        ui.ikonItem = ikonObj.AddComponent<Image>();
        ui.ikonItem.sprite = _spriteTanganKosong;
        ui.ikonItem.preserveAspect = true;
        ui.ikonItem.color = new Color(1f, 1f, 1f, 0.22f);
        ui.ikonItem.raycastTarget = false;

        ui.teksNomor = BuatTeks(
            slotObj.transform,
            "NomorTombol",
            (index + 1).ToString(),
            13,
            FontStyle.Bold,
            TextAnchor.UpperLeft,
            new Color(1f, 1f, 1f, 0.75f)
        );
        RectTransform rtNomor = ui.teksNomor.GetComponent<RectTransform>();
        rtNomor.anchorMin = new Vector2(0f, 0f);
        rtNomor.anchorMax = new Vector2(1f, 1f);
        rtNomor.offsetMin = new Vector2(7f, 0f);
        rtNomor.offsetMax = new Vector2(0f, -5f);

        ui.teksNama = BuatTeks(
            slotObj.transform,
            "NamaPendek",
            "Kosong",
            11,
            FontStyle.Bold,
            TextAnchor.LowerCenter,
            new Color(0.80f, 0.85f, 0.92f, 0.65f)
        );
        RectTransform rtNama = ui.teksNama.GetComponent<RectTransform>();
        rtNama.anchorMin = new Vector2(0f, 0f);
        rtNama.anchorMax = new Vector2(1f, 0f);
        rtNama.pivot = new Vector2(0.5f, 0f);
        rtNama.offsetMin = new Vector2(4f, 8f);
        rtNama.offsetMax = new Vector2(-4f, 24f);

        ui.containerMuatan = BuatUIObject("BarMuatan", slotObj.transform);
        RectTransform rtMuatan = ui.containerMuatan.GetComponent<RectTransform>();
        rtMuatan.anchorMin = new Vector2(0f, 0f);
        rtMuatan.anchorMax = new Vector2(1f, 0f);
        rtMuatan.pivot = new Vector2(0.5f, 0f);
        rtMuatan.offsetMin = new Vector2(7f, 4f);
        rtMuatan.offsetMax = new Vector2(-7f, 8f);

        Image muatanTrack = ui.containerMuatan.AddComponent<Image>();
        muatanTrack.color = new Color(0f, 0f, 0f, 0.65f);
        muatanTrack.raycastTarget = false;

        GameObject muatanFill = BuatUIObject("Fill", ui.containerMuatan.transform);
        ui.fillMuatanRect = muatanFill.GetComponent<RectTransform>();
        SetStretchPenuh(ui.fillMuatanRect);

        ui.fillMuatanImage = muatanFill.AddComponent<Image>();
        ui.fillMuatanImage.color = new Color(0.35f, 0.88f, 0.98f, 0.95f);
        ui.fillMuatanImage.raycastTarget = false;
        ui.containerMuatan.SetActive(false);

        return ui;
    }

    private void BangunReticleDanPromptTengah()
    {
        GameObject dotObj = BuatUIObject("CenterReticle", transform);
        RectTransform rtDot = dotObj.GetComponent<RectTransform>();
        rtDot.anchorMin = new Vector2(0.5f, 0.5f);
        rtDot.anchorMax = new Vector2(0.5f, 0.5f);
        rtDot.sizeDelta = new Vector2(6f, 6f);

        Image dotImg = dotObj.AddComponent<Image>();
        dotImg.sprite = _spriteLingkaran;
        dotImg.color = new Color(1f, 1f, 1f, 0.72f);
        dotImg.raycastTarget = false;

        Outline dotOutline = dotObj.AddComponent<Outline>();
        dotOutline.effectColor = new Color(0f, 0f, 0f, 0.65f);
        dotOutline.effectDistance = new Vector2(1f, -1f);

        // Reticle khusus Aim Down Sight (ADS) Tranquilizer (muncul halus saat tahan Klik Kanan)
        GameObject adsObj = BuatUIObject("Reticle_ADS_Tranquilizer", transform);
        RectTransform rtAds = adsObj.GetComponent<RectTransform>();
        rtAds.anchorMin = new Vector2(0.5f, 0.5f);
        rtAds.anchorMax = new Vector2(0.5f, 0.5f);
        rtAds.sizeDelta = new Vector2(96f, 96f);
        _adsReticleGroup = adsObj.AddComponent<CanvasGroup>();
        _adsReticleGroup.alpha = 0f;
        _adsReticleGroup.interactable = false;
        _adsReticleGroup.blocksRaycasts = false;

        Color warnaGarisAds = new Color(0.98f, 0.84f, 0.28f, 0.92f);
        BuatGarisReticleAds(adsObj.transform, "GarisAtas", new Vector2(0f, 16f), new Vector2(2f, 16f), warnaGarisAds);
        BuatGarisReticleAds(adsObj.transform, "GarisBawah", new Vector2(0f, -16f), new Vector2(2f, 16f), warnaGarisAds);
        BuatGarisReticleAds(adsObj.transform, "GarisKiri", new Vector2(-16f, 0f), new Vector2(16f, 2f), warnaGarisAds);
        BuatGarisReticleAds(adsObj.transform, "GarisKanan", new Vector2(16f, 0f), new Vector2(16f, 2f), warnaGarisAds);

        _panelPromptAmbil = BuatUIObject("Prompt_AmbilItem", transform);
        RectTransform rtPrompt = _panelPromptAmbil.GetComponent<RectTransform>();
        rtPrompt.anchorMin = new Vector2(0.5f, 0.5f);
        rtPrompt.anchorMax = new Vector2(0.5f, 0.5f);
        rtPrompt.anchoredPosition = new Vector2(0f, -48f);
        rtPrompt.sizeDelta = new Vector2(540f, 38f);

        Image promptBg = _panelPromptAmbil.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(promptBg, 0.95f);
        promptBg.raycastTarget = false;

        _teksPromptAmbil = BuatTeks(
            _panelPromptAmbil.transform,
            "TeksPrompt",
            "[E] Ambil Item",
            15,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(0.98f, 0.85f, 0.35f, 1f)
        );
        SetStretchPenuh(_teksPromptAmbil.GetComponent<RectTransform>());
        _panelPromptAmbil.SetActive(false);
    }

    private void BangunPanelKoinDanDesaKanan()
    {
        // 1. Papan Koin (Ikon Besar di Atas + Angka Jumlah di Bawah, sejajar sebelah kiri papan Api)
        GameObject koinCard = BuatUIObject("Panel_HUD_KoinBesar", transform);
        RectTransform rtKoinCard = koinCard.GetComponent<RectTransform>();
        rtKoinCard.anchorMin = new Vector2(1f, 1f);
        rtKoinCard.anchorMax = new Vector2(1f, 1f);
        rtKoinCard.pivot = new Vector2(1f, 1f);
        rtKoinCard.anchoredPosition = new Vector2(-158f, -26f);
        rtKoinCard.sizeDelta = new Vector2(118f, 118f);

        Image bgKoin = koinCard.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bgKoin, 0.95f);
        bgKoin.raycastTarget = false;

        GameObject borderKoinObj = BuatUIObject("BorderKoinBesar", koinCard.transform);
        SetStretchPenuh(borderKoinObj.GetComponent<RectTransform>());
        Image borderKoinCard = borderKoinObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(borderKoinCard, new Color(1.00f, 0.82f, 0.30f, 0.78f));
        borderKoinCard.raycastTarget = false;

        GameObject ikonKoinObj = BuatUIObject("IkonKoinBesar", koinCard.transform);
        RectTransform rtIkonKoin = ikonKoinObj.GetComponent<RectTransform>();
        rtIkonKoin.anchorMin = new Vector2(0.5f, 1f);
        rtIkonKoin.anchorMax = new Vector2(0.5f, 1f);
        rtIkonKoin.pivot = new Vector2(0.5f, 1f);
        rtIkonKoin.anchoredPosition = new Vector2(0f, -12f);
        rtIkonKoin.sizeDelta = new Vector2(58f, 58f);
        Image imgIkonKoin = ikonKoinObj.AddComponent<Image>();
        imgIkonKoin.sprite = _spriteIkonKoin;
        imgIkonKoin.preserveAspect = true;
        imgIkonKoin.color = Color.white;
        imgIkonKoin.raycastTarget = false;

        _teksKoinHud = BuatTeks(
            koinCard.transform,
            "TeksKoinHud",
            "0",
            28,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(1.00f, 0.88f, 0.34f, 1f)
        );
        RectTransform rtAngkaKoin = _teksKoinHud.GetComponent<RectTransform>();
        rtAngkaKoin.anchorMin = new Vector2(0f, 0f);
        rtAngkaKoin.anchorMax = new Vector2(1f, 0f);
        rtAngkaKoin.pivot = new Vector2(0.5f, 0f);
        rtAngkaKoin.anchoredPosition = new Vector2(0f, 18f);
        rtAngkaKoin.sizeDelta = new Vector2(-10f, 32f);
        Outline outKoin = _teksKoinHud.gameObject.AddComponent<Outline>();
        outKoin.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outKoin.effectDistance = new Vector2(1.4f, -1.4f);

        Text subKoin = BuatTeks(
            koinCard.transform,
            "SubLabelKoin",
            "KOIN",
            10,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            WoodUiTheme.WarnaTeksSubjudul
        );
        RectTransform rtSubKoin = subKoin.GetComponent<RectTransform>();
        rtSubKoin.anchorMin = new Vector2(0f, 0f);
        rtSubKoin.anchorMax = new Vector2(1f, 0f);
        rtSubKoin.pivot = new Vector2(0.5f, 0f);
        rtSubKoin.anchoredPosition = new Vector2(0f, 5f);
        rtSubKoin.sizeDelta = new Vector2(-10f, 14f);

        // 2. Papan Ringkas Status Desa & Gear Aktif tepat di bawah kedua papan ikon besar
        GameObject panelObj = BuatUIObject("Panel_HUD_StatusDesa", transform);
        RectTransform rt = panelObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-28f, -152f);
        rt.sizeDelta = new Vector2(248f, 48f);

        Image bg = panelObj.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bg, 0.94f);
        bg.raycastTarget = false;

        GameObject borderObj = BuatUIObject("BorderDesa", panelObj.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        _borderKoinHud = borderObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(_borderKoinHud, new Color(0.92f, 0.74f, 0.36f, 0.68f));
        _borderKoinHud.raycastTarget = false;

        _teksStatusDesaHud = BuatTeks(
            panelObj.transform,
            "TeksStatusDesaHud",
            "DI ZONA AMAN DESA",
            12,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(0.42f, 0.94f, 0.60f, 0.98f)
        );
        RectTransform rtDesa = _teksStatusDesaHud.GetComponent<RectTransform>();
        rtDesa.anchorMin = new Vector2(0f, 0.44f);
        rtDesa.anchorMax = new Vector2(1f, 1f);
        rtDesa.offsetMin = new Vector2(10f, 0f);
        rtDesa.offsetMax = new Vector2(-10f, -3f);

        _teksGearAktifHud = BuatTeks(
            panelObj.transform,
            "TeksGearAktifHud",
            "",
            10,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(0.52f, 0.92f, 1.0f, 0.95f)
        );
        RectTransform rtGear = _teksGearAktifHud.GetComponent<RectTransform>();
        rtGear.anchorMin = new Vector2(0f, 0f);
        rtGear.anchorMax = new Vector2(1f, 0.46f);
        rtGear.offsetMin = new Vector2(10f, 3f);
        rtGear.offsetMax = new Vector2(-10f, 0f);
    }

    private void PerbaruiPanelKoinDanDesaKanan()
    {
        if (_teksKoinHud == null) return;

        DayCycleEconomyManager econ = DayCycleEconomyManager.Instance;
        int koin = econ != null ? econ.TotalKoin : 0;
        string teksKoin = koin.ToString();
        if (_teksKoinHud.text != teksKoin) _teksKoinHud.text = teksKoin;

        if (_teksStatusDesaHud != null && econ != null)
        {
            if (econ.IsPlayerDiDesa)
            {
                _teksStatusDesaHud.text = "DI DESA  •  ZONA AMAN";
                _teksStatusDesaHud.color = new Color(0.42f, 0.94f, 0.60f, 0.98f);
                if (_borderKoinHud != null) _borderKoinHud.color = new Color(0.38f, 0.90f, 0.56f, 0.72f);
            }
            else
            {
                bool mendesak = DayNightCycleSystem.Instance != null && DayNightCycleSystem.Instance.JamSaatIni >= 17.5f;
                _teksStatusDesaHud.text = $"DESA: {Mathf.RoundToInt(econ.JarakKeDesa)} m  (BATAS 19:00)";
                _teksStatusDesaHud.color = mendesak
                    ? new Color(1.0f, 0.42f, 0.34f, 1f)
                    : new Color(1.0f, 0.84f, 0.40f, 0.95f);
                if (_borderKoinHud != null)
                {
                    _borderKoinHud.color = mendesak
                        ? new Color(1.0f, 0.34f, 0.28f, 0.85f)
                        : new Color(0.92f, 0.74f, 0.36f, 0.68f);
                }
            }
        }

        if (_teksGearAktifHud != null)
        {
            string gear = "";
            if (playerStats != null && playerStats.PunyaMaskerAsap) gear += "MASKER • ";
            if (playerStats != null && playerStats.PunyaBootTahanPanas) gear += "BOOT • ";
            if (playerHotbar != null && playerHotbar.PunyaUpgradeNozzleApar) gear += "NOZZLE+";
            string trimmed = gear.TrimEnd(' ', '•');
            if (string.IsNullOrEmpty(trimmed)) trimmed = "Tekan [E] di Toko Desa untuk Gear";
            if (_teksGearAktifHud.text != trimmed) _teksGearAktifHud.text = trimmed;
        }
    }

    private void BangunPanelCounterApiKanan()
    {
        // Papan Api Dipadamkan (Ikon Api Besar di Atas + Angka Jumlah di Bawah)
        GameObject panelObj = BuatUIObject("Panel_HUD_CounterApiKanan", transform);
        _rectPanelCounterKanan = panelObj.GetComponent<RectTransform>();
        _rectPanelCounterKanan.anchorMin = new Vector2(1f, 1f);
        _rectPanelCounterKanan.anchorMax = new Vector2(1f, 1f);
        _rectPanelCounterKanan.pivot = new Vector2(1f, 1f);
        _rectPanelCounterKanan.anchoredPosition = new Vector2(-28f, -26f);
        _rectPanelCounterKanan.sizeDelta = new Vector2(118f, 118f);

        Image bg = panelObj.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(bg, 0.95f);
        bg.raycastTarget = false;

        GameObject borderObj = BuatUIObject("BorderCounter", panelObj.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        _borderCounterKanan = borderObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(_borderCounterKanan, new Color(0.98f, 0.64f, 0.28f, 0.78f));
        _borderCounterKanan.raycastTarget = false;

        // Ikon Api Besar di Bagian Atas Tengah
        GameObject glyphObj = BuatUIObject("IkonApiBesar", panelObj.transform);
        RectTransform rtGlyph = glyphObj.GetComponent<RectTransform>();
        rtGlyph.anchorMin = new Vector2(0.5f, 1f);
        rtGlyph.anchorMax = new Vector2(0.5f, 1f);
        rtGlyph.pivot = new Vector2(0.5f, 1f);
        rtGlyph.anchoredPosition = new Vector2(0f, -11f);
        rtGlyph.sizeDelta = new Vector2(60f, 60f);
        _ikonApiCounterKanan = glyphObj.AddComponent<Image>();
        _ikonApiCounterKanan.sprite = _spriteIkonApi;
        _ikonApiCounterKanan.preserveAspect = true;
        _ikonApiCounterKanan.color = new Color(1.0f, 0.56f, 0.16f, 1f);
        _ikonApiCounterKanan.raycastTarget = false;

        // Angka Besar Jumlah Api Dipadamkan tepat di Bawah Ikon
        _teksAngkaApiPadam = BuatTeks(
            panelObj.transform,
            "AngkaCounter",
            "0",
            28,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            WoodUiTheme.WarnaTeksKrem
        );
        RectTransform rtAngka = _teksAngkaApiPadam.GetComponent<RectTransform>();
        rtAngka.anchorMin = new Vector2(0f, 0f);
        rtAngka.anchorMax = new Vector2(1f, 0f);
        rtAngka.pivot = new Vector2(0.5f, 0f);
        rtAngka.anchoredPosition = new Vector2(0f, 18f);
        rtAngka.sizeDelta = new Vector2(-10f, 32f);

        Outline outAngka = _teksAngkaApiPadam.gameObject.AddComponent<Outline>();
        outAngka.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outAngka.effectDistance = new Vector2(1.4f, -1.4f);

        // Info Ringkas Sisa Api di Paling Bawah
        _teksSubInfoApiPadam = BuatTeks(
            panelObj.transform,
            "SubInfoApi",
            "SISA: 0",
            10,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            WoodUiTheme.WarnaTeksSubjudul
        );
        RectTransform rtSub = _teksSubInfoApiPadam.GetComponent<RectTransform>();
        rtSub.anchorMin = new Vector2(0f, 0f);
        rtSub.anchorMax = new Vector2(1f, 0f);
        rtSub.pivot = new Vector2(0.5f, 0f);
        rtSub.anchoredPosition = new Vector2(0f, 5f);
        rtSub.sizeDelta = new Vector2(-10f, 14f);
    }

    private void PerbaruiCounterApiKanan(float dt)
    {
        if (_rectPanelCounterKanan == null) return;

        int padamSaatIni = FlammableTree.JumlahApiDipadamkan + PeatFire.JumlahApiGambutDipadamkan;
        int sisaAktif = FlammableTree.HitungApiPohonAktif() + PeatFire.HitungApiGambutAktif();

        if (_nilaiCounterTerakhir >= 0 && padamSaatIni > _nilaiCounterTerakhir)
        {
            // Animasi lonjakan saat berhasil memadamkan api baru
            _skalaCounterKanan = 1.16f;
            _flashSuksesCounter = 1.0f;
        }

        if (padamSaatIni != _nilaiCounterTerakhir)
        {
            _nilaiCounterTerakhir = padamSaatIni;
            if (_teksAngkaApiPadam != null)
            {
                _teksAngkaApiPadam.text = padamSaatIni.ToString();
            }
        }

        if (sisaAktif != _sisaApiAktifTerakhir || _flashSuksesCounter > 0.01f)
        {
            _sisaApiAktifTerakhir = sisaAktif;
            if (_teksSubInfoApiPadam != null)
            {
                if (sisaAktif == 0 && padamSaatIni > 0)
                {
                    _teksSubInfoApiPadam.text = "PADAM SEMUA!";
                    _teksSubInfoApiPadam.color = new Color(0.38f, 0.96f, 0.58f, 1f);
                }
                else
                {
                    _teksSubInfoApiPadam.text = $"SISA: {sisaAktif}";
                    _teksSubInfoApiPadam.color = WoodUiTheme.WarnaTeksSubjudul;
                }
            }
        }

        _skalaCounterKanan = Mathf.Lerp(_skalaCounterKanan, 1f, 1f - Mathf.Exp(-12f * dt));
        _rectPanelCounterKanan.localScale = Vector3.one * _skalaCounterKanan;

        if (_flashSuksesCounter > 0f)
        {
            _flashSuksesCounter = Mathf.MoveTowards(_flashSuksesCounter, 0f, 1.8f * dt);
        }

        if (_borderCounterKanan != null)
        {
            Color borderNormal = (sisaAktif == 0 && padamSaatIni > 0)
                ? new Color(0.30f, 0.94f, 0.56f, 0.78f)
                : new Color(1f, 1f, 1f, 0.16f);
            Color borderFlash = new Color(0.35f, 0.98f, 0.62f, 1f);
            _borderCounterKanan.color = Color.Lerp(borderNormal, borderFlash, _flashSuksesCounter);
        }

        if (_ikonApiCounterKanan != null)
        {
            Color ikonNormal = (sisaAktif == 0 && padamSaatIni > 0)
                ? new Color(0.32f, 0.96f, 0.58f, 1f)
                : new Color(1.0f, 0.56f, 0.16f, 1f);
            _ikonApiCounterKanan.color = Color.Lerp(ikonNormal, Color.white, _flashSuksesCounter * 0.5f);
        }
    }

    // =========================================================================
    // PEMBARUAN STATUS RINGKAS DI TENGAH-ATAS LAYAR ("LELAH!", "ASAP!", DLL.)
    // =========================================================================

    private void PerbaruiStatusBesarTengahLayar(float dt)
    {
        if (_rectContainerStatus != null)
        {
            _rectContainerStatus.anchoredPosition = new Vector2(0f, offsetYPanelStatus);
            _rectContainerStatus.localScale = Vector3.one * Mathf.Clamp(skalaPanelStatus, 0.4f, 2f);
        }

        if (_timerPeringatanGaliGambut > 0f)
        {
            _timerPeringatanGaliGambut = Mathf.Max(0f, _timerPeringatanGaliGambut - dt);
        }
        if (_timerInfoGambutTerbuka > 0f)
        {
            _timerInfoGambutTerbuka = Mathf.Max(0f, _timerInfoGambutTerbuka - dt);
        }
        if (_timerNotifikasiCollectible > 0f)
        {
            _timerNotifikasiCollectible = Mathf.Max(0f, _timerNotifikasiCollectible - dt);
        }

        _daftarStatusAktif.Clear();

        if (_timerNotifikasiCollectible > 0f && !string.IsNullOrEmpty(_judulNotifikasiCollectible))
        {
            _daftarStatusAktif.Add(new InfoStatusAktif
            {
                judul = _judulNotifikasiCollectible,
                subjudul = _subjudulNotifikasiCollectible,
                warnaAksen = _warnaNotifikasiCollectible
            });
        }

        if (_timerPeringatanGaliGambut > 0f)
        {
            string labelCangkul = FormatLabelAlatDiHotbar(JenisItemTangan.Cangkul, "Cangkul", "Desa");
            _daftarStatusAktif.Add(new InfoStatusAktif
            {
                judul = "GALI TANAH GAMBUT DULU!",
                subjudul = $"Gunakan {labelCangkul} sebelum menyiram api gambut!",
                warnaAksen = new Color(1.0f, 0.62f, 0.14f, 1f)
            });
        }
        else if (_timerInfoGambutTerbuka > 0f)
        {
            string labelApar = FormatLabelAlatDiHotbar(JenisItemTangan.AparPemadam, "APAR", "Hutan");
            _daftarStatusAktif.Add(new InfoStatusAktif
            {
                judul = "BARA GAMBUT TERBUKA!",
                subjudul = $"Padamkan dengan {labelApar} atau Ember Air!",
                warnaAksen = new Color(0.32f, 0.92f, 0.64f, 1f)
            });
        }

        if (playerStats != null)
        {
            if (playerStats.IsMati)
            {
                _daftarStatusAktif.Add(new InfoStatusAktif
                {
                    judul = "PINGSAN / KEHABISAN DARAH!",
                    subjudul = "Kesehatan telah mencapai 0%",
                    warnaAksen = new Color(1.0f, 0.18f, 0.22f, 1f)
                });
            }
            else
            {
                // 1. Terkena panas kobaran api, batuk asap, pandangan buram, atau bahaya air sungai
                if (playerStats.SedangTerkenaPanasApi || playerStats.BaruSajaSentuhApi)
                {
                    _daftarStatusAktif.Add(new InfoStatusAktif
                    {
                        judul = "TERBAKAR API! (-25% HP)",
                        subjudul = "Menjauh dari kobaran api!",
                        warnaAksen = new Color(1.0f, 0.24f, 0.12f, 1f)
                    });
                }

                if (playerStats.BaruSajaBatuk)
                {
                    _daftarStatusAktif.Add(new InfoStatusAktif
                    {
                        judul = "TERBATUK ASAP API!",
                        subjudul = "Terlalu dekat api — pandangan buram & napas terganggu",
                        warnaAksen = new Color(1.0f, 0.56f, 0.16f, 1f)
                    });
                }
                else if (!playerStats.SedangTerkenaPanasApi && playerStats.IntensitasPandanganBuram > 0.35f)
                {
                    _daftarStatusAktif.Add(new InfoStatusAktif
                    {
                        judul = "PANDANGAN BURAM!",
                        subjudul = "Hawa panas & asap api mengganggu penglihatan",
                        warnaAksen = new Color(0.98f, 0.72f, 0.24f, 1f)
                    });
                }

                if (WaterHazard.SedangTerkenaBahayaAir)
                {
                    _daftarStatusAktif.Add(new InfoStatusAktif
                    {
                        judul = "BAHAYA AIR SUNGAI!",
                        subjudul = "Health berkurang di dalam air — segera naik ke darat!",
                        warnaAksen = new Color(0.20f, 0.78f, 0.96f, 1f)
                    });
                }

                // 2. Oksigen habis / sangat kritis vs Terpapar Asap
                if (playerStats.RasioOksigen <= 0.05f)
                {
                    _daftarStatusAktif.Add(new InfoStatusAktif
                    {
                        judul = "KEHABISAN OKSIGEN!",
                        subjudul = "Sesak napas — segera keluar dari asap!",
                        warnaAksen = new Color(1.0f, 0.18f, 0.32f, 1f)
                    });
                }
                else if (playerStats.SedangTerpaparAsap)
                {
                    _daftarStatusAktif.Add(new InfoStatusAktif
                    {
                        judul = "TERPAPAR ASAP!",
                        subjudul = "Oksigen menurun — jauhi kepulan asap tebal",
                        warnaAksen = new Color(1.0f, 0.76f, 0.14f, 1f)
                    });
                }
                else if (playerStats.RasioOksigen < 0.30f)
                {
                    _daftarStatusAktif.Add(new InfoStatusAktif
                    {
                        judul = "NAPAS MENIPIS!",
                        subjudul = "Oksigen rendah — hirup udara bersih",
                        warnaAksen = new Color(0.28f, 0.80f, 1.0f, 1f)
                    });
                }

                // 3. Status Lelah (Sprint habis / mencoba lari saat kelelahan)
                if (playerStats.KeletihanSprint)
                {
                    _daftarStatusAktif.Add(new InfoStatusAktif
                    {
                        judul = "LELAH!",
                        subjudul = "Stamina habis — berhenti berlari sejenak",
                        warnaAksen = new Color(1.0f, 0.48f, 0.12f, 1f)
                    });
                }

                // 4. Kesehatan rendah / kritis
                if (playerStats.RasioHealth <= 0.28f)
                {
                    _daftarStatusAktif.Add(new InfoStatusAktif
                    {
                        judul = "DARAH KRITIS!",
                        subjudul = "Kesehatan di bawah batas aman!",
                        warnaAksen = new Color(0.98f, 0.16f, 0.30f, 1f)
                    });
                }
            }
        }

        float gelombang = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);

        for (int i = 0; i < MaksSlotBannerTengah; i++)
        {
            BannerStatusTengahUI ui = _bannerStatusTengah[i];
            if (ui == null) continue;

            bool aktif = i < _daftarStatusAktif.Count;
            if (aktif)
            {
                if (!ui.rootObj.activeSelf)
                {
                    ui.rootObj.SetActive(true);
                    ui.skalaSaatIni = 0.92f;
                }

                InfoStatusAktif info = _daftarStatusAktif[i];
                if (ui.teksJudulBesar.text != info.judul) ui.teksJudulBesar.text = info.judul;
                if (ui.teksSubjudul.text != info.subjudul) ui.teksSubjudul.text = info.subjudul;

                Color warnaTerang = Color.Lerp(info.warnaAksen, Color.white, gelombang * 0.35f);
                ui.teksJudulBesar.color = warnaTerang;
                ui.ikonPeringatan.color = warnaTerang;
                ui.borderImage.color = new Color(warnaTerang.r, warnaTerang.g, warnaTerang.b, Mathf.Lerp(0.45f, 0.78f, gelombang));
                ui.stripKiri.color = warnaTerang;
                ui.stripKanan.color = warnaTerang;

                ui.alphaSaatIni = Mathf.MoveTowards(ui.alphaSaatIni, 1f, 8.5f * dt);
                float targetSkala = Mathf.Lerp(1.00f, 1.02f, gelombang);
                ui.skalaSaatIni = Mathf.Lerp(ui.skalaSaatIni, targetSkala, 1f - Mathf.Exp(-14f * dt));
            }
            else if (ui.rootObj.activeSelf)
            {
                ui.alphaSaatIni = Mathf.MoveTowards(ui.alphaSaatIni, 0f, 7.5f * dt);
                ui.skalaSaatIni = Mathf.Lerp(ui.skalaSaatIni, 0.95f, 1f - Mathf.Exp(-14f * dt));
                if (ui.alphaSaatIni <= 0.01f)
                {
                    ui.alphaSaatIni = 0f;
                    ui.rootObj.SetActive(false);
                }
            }

            ui.canvasGroup.alpha = ui.alphaSaatIni;
            ui.rootRect.localScale = Vector3.one * ui.skalaSaatIni;
        }
    }

    // =========================================================================
    // PEMBARUAN BAR STATS & 4 SLOT TANGAN
    // =========================================================================

    private void PerbaruiBarStats(float dt, bool instan)
    {
        float rHealth = playerStats != null ? playerStats.RasioHealth : 1f;
        float rOksigen = playerStats != null ? playerStats.RasioOksigen : 1f;
        float rSprint = playerStats != null ? playerStats.RasioSprint : 1f;

        bool kenaAsap = playerStats != null && playerStats.SedangTerpaparAsap;
        bool sprintLelah = playerStats != null && playerStats.KeletihanSprint;

        AnimasikanSatuBar(
            _barHealth,
            rHealth,
            warnaHealth,
            "HEALTH",
            $"{Mathf.CeilToInt(rHealth * 100f)}%",
            dt,
            instan,
            rHealth < 0.28f
        );

        AnimasikanSatuBar(
            _barOksigen,
            rOksigen,
            warnaOksigen,
            "OKSIGEN",
            $"{Mathf.CeilToInt(rOksigen * 100f)}%",
            dt,
            instan,
            rOksigen < 0.30f || kenaAsap
        );

        Color warnaBarSprint = sprintLelah ? warnaSprintLelah : warnaSprint;
        AnimasikanSatuBar(
            _barSprint,
            rSprint,
            warnaBarSprint,
            "SPRINT",
            $"{Mathf.CeilToInt(rSprint * 100f)}%",
            dt,
            instan,
            sprintLelah
        );
    }

    private static void AnimasikanSatuBar(
        BarStatUI bar,
        float targetRasio,
        Color warnaDasar,
        string teksJudul,
        string teksNilai,
        float dt,
        bool instan,
        bool kedipPeringatan)
    {
        if (bar == null) return;

        targetRasio = Mathf.Clamp01(targetRasio);

        if (instan)
        {
            bar.nilaiTampil = targetRasio;
            bar.nilaiGhost = targetRasio;
        }
        else
        {
            bar.nilaiTampil = Mathf.Lerp(bar.nilaiTampil, targetRasio, 1f - Mathf.Exp(-14f * dt));
            if (bar.nilaiGhost > bar.nilaiTampil)
            {
                bar.nilaiGhost = Mathf.MoveTowards(bar.nilaiGhost, bar.nilaiTampil, 0.32f * dt);
            }
            else
            {
                bar.nilaiGhost = bar.nilaiTampil;
            }
        }

        if (bar.fillRect != null) bar.fillRect.anchorMax = new Vector2(bar.nilaiTampil, 1f);
        if (bar.ghostRect != null) bar.ghostRect.anchorMax = new Vector2(bar.nilaiGhost, 1f);

        if (bar.fillImage != null)
        {
            if (kedipPeringatan)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
                bar.fillImage.color = Color.Lerp(warnaDasar, Color.white, pulse * 0.35f);
            }
            else
            {
                bar.fillImage.color = warnaDasar;
            }
        }

        if (bar.labelNama != null && bar.labelNama.text != teksJudul) bar.labelNama.text = teksJudul;
        if (bar.labelNilai != null && bar.labelNilai.text != teksNilai) bar.labelNilai.text = teksNilai;
    }

    public void SegarkanTampilanSlot()
    {
        int aktif = playerHotbar != null ? playerHotbar.IndexSlotAktif : 0;

        for (int i = 0; i < PlayerHotbar.JumlahSlotTangan; i++)
        {
            SlotTanganUI ui = _slotUI[i];
            if (ui == null) continue;

            bool isSelected = (i == aktif);
            PlayerHotbar.SlotTanganData data = playerHotbar != null ? playerHotbar.AmbilSlot(i) : null;
            bool kosong = (data == null || data.IsKosong);

            ui.bgImage.color = isSelected ? warnaSlotAktif : warnaSlotNormal;
            ui.borderImage.color = isSelected ? warnaBorderAktif : warnaBorderNormal;
            ui.indikatorAtas.enabled = isSelected;
            ui.teksNomor.color = isSelected
                ? warnaBorderAktif
                : new Color(1f, 1f, 1f, 0.55f);

            if (kosong)
            {
                ui.ikonItem.sprite = _spriteTanganKosong;
                ui.ikonItem.color = isSelected
                    ? new Color(1f, 1f, 1f, 0.36f)
                    : new Color(1f, 1f, 1f, 0.18f);
                ui.teksNama.text = "Kosong";
                ui.teksNama.color = new Color(0.75f, 0.80f, 0.88f, isSelected ? 0.72f : 0.42f);
                ui.containerMuatan.SetActive(false);
            }
            else
            {
                ui.ikonItem.sprite = data.ikonKustom != null
                    ? data.ikonKustom
                    : AmbilSpriteIkonBerdasarkanJenis(data.jenisItem);
                ui.ikonItem.color = data.warnaIkon.a > 0.05f ? data.warnaIkon : Color.white;
                ui.teksNama.text = PotongTeksPendek(data.namaItem, 10);
                ui.teksNama.color = isSelected
                    ? new Color(1f, 0.96f, 0.85f, 0.98f)
                    : new Color(0.88f, 0.92f, 0.96f, 0.80f);
                ui.containerMuatan.SetActive(data.gunakanMuatan);
            }
        }

        if (_teksInfoSlotAktif != null)
        {
            PlayerHotbar.SlotTanganData slotAktif = playerHotbar != null ? playerHotbar.SlotAktif : null;
            if (slotAktif == null || slotAktif.IsKosong)
            {
                _teksInfoSlotAktif.text = $"Slot Tangan [{aktif + 1}] : Tangan Kosong";
                _teksInfoSlotAktif.color = new Color(0.85f, 0.89f, 0.95f, 0.82f);
            }
            else
            {
                string aksi = AmbilPetunjukAksiItem(slotAktif);
                _teksInfoSlotAktif.text = $"Slot Tangan [{aktif + 1}] : {slotAktif.namaItem}   ({aksi})";
                _teksInfoSlotAktif.color = new Color(1f, 0.92f, 0.68f, 0.98f);
            }
        }
    }

    private static string AmbilPetunjukAksiItem(PlayerHotbar.SlotTanganData slot)
    {
        switch (slot.jenisItem)
        {
            case JenisItemTangan.AparPemadam:
                return slot.toolBawaanPermanen ? "Tahan Klik Kiri: Semprot Busa" : "Tahan Klik Kiri: Semprot  •  [G] Jatuhkan";
            case JenisItemTangan.EmberAir:
                if (slot.gunakanMuatan && slot.muatan <= 0.5f)
                {
                    return "Kosong (0%) — Dekati Air & [E] Isi Air  •  [G] Jatuhkan";
                }
                return slot.toolBawaanPermanen
                    ? "Klik Kiri: Siram Air  •  [E] Isi Air di Sungai"
                    : "Klik Kiri: Siram Air  •  [E] Isi Air di Sungai  •  [G] Jatuhkan";
            case JenisItemTangan.Cangkul:
                return slot.toolBawaanPermanen ? "Klik Kiri: Cangkul Sekat Bakar & Gambut" : "Klik Kiri: Cangkul Sekat & Gambut  •  [G] Jatuhkan";
            case JenisItemTangan.Jaring:
                return slot.toolBawaanPermanen ? "Klik Kiri / [E]: Selamatkan Satwa Hijau" : "Klik Kiri / [E]: Selamatkan Satwa Hijau  •  [G] Jatuhkan";
            case JenisItemTangan.Peta:
                return slot.toolBawaanPermanen ? "Klik Kiri / [M]: Buka Peta Wilayah" : "Klik Kiri / [M]: Buka Peta  •  [G] Jatuhkan";
            case JenisItemTangan.Medkit:
                return "Klik Kiri: Pulihkan +45% Health  •  [I] Inventory  •  [G] Jatuhkan";
            case JenisItemTangan.TabungOksigen:
                return "Klik Kiri: Isi +65% Oksigen & Jernihkan Pandangan  •  [G] Jatuhkan";
            case JenisItemTangan.Tranquilizer:
                return "Klik Kiri: Tembak Bius  •  Tahan Klik Kanan: Bidik (ADS)  •  [G] Jatuhkan";
            case JenisItemTangan.Tali:
                return "Klik Kiri / [E]: Ikat Hewan Terbius  •  [G] Jatuhkan";
            default:
                return slot.toolBawaanPermanen ? "Klik Kiri: Pakai" : "Klik Kiri: Pakai  •  [G] Jatuhkan";
        }
    }

    private void PerbaruiAnimasiSlotDanMuatan(float dt)
    {
        int aktif = playerHotbar != null ? playerHotbar.IndexSlotAktif : 0;

        for (int i = 0; i < PlayerHotbar.JumlahSlotTangan; i++)
        {
            SlotTanganUI ui = _slotUI[i];
            if (ui == null || ui.rootRect == null) continue;

            float targetSkala = (i == aktif) ? 1.08f : 1.0f;
            ui.skalaSaatIni = Mathf.Lerp(ui.skalaSaatIni, targetSkala, 1f - Mathf.Exp(-16f * dt));
            ui.rootRect.localScale = Vector3.one * ui.skalaSaatIni;

            if (playerHotbar != null)
            {
                PlayerHotbar.SlotTanganData data = playerHotbar.AmbilSlot(i);
                if (data != null && !data.IsKosong && data.gunakanMuatan && ui.fillMuatanRect != null)
                {
                    ui.fillMuatanRect.anchorMax = new Vector2(data.RasioMuatan, 1f);
                }
            }
        }
    }

    public void TampilkanNotifikasiCollectible(string judul, string subjudul, Color warnaAksen, float durasi = 3.2f)
    {
        _judulNotifikasiCollectible = judul;
        _subjudulNotifikasiCollectible = subjudul;
        _warnaNotifikasiCollectible = warnaAksen.a > 0.05f ? warnaAksen : new Color(0.98f, 0.82f, 0.28f, 1f);
        _timerNotifikasiCollectible = Mathf.Max(1.0f, durasi);
    }

    private string FormatLabelAlatDiHotbar(JenisItemTangan jenis, string namaDefault, string lokasiCollectible)
    {
        if (playerHotbar != null)
        {
            int idx = playerHotbar.CariIndexSlotBerdasarkanJenis(jenis);
            if (idx >= 0)
            {
                return $"{namaDefault} [{idx + 1}]";
            }
        }
        return $"{namaDefault} (cari di {lokasiCollectible})";
    }

    private void PerbaruiPromptInteraksi()
    {
        if (_panelPromptAmbil == null) return;

        PickupableItem target = playerHotbar != null ? playerHotbar.TargetPickupSaatIni : null;
        if (target != null)
        {
            if (!_panelPromptAmbil.activeSelf) _panelPromptAmbil.SetActive(true);

            int slotSudahAda = playerHotbar != null ? playerHotbar.CariIndexSlotBerdasarkanJenis(target.jenisItem) : -1;
            string label;
            if (slotSudahAda >= 0 && target.gunakanMuatan)
            {
                label = $"[E] Isi Ulang {target.namaItem} (Slot [{slotSudahAda + 1}])";
            }
            else if (target.adalahCollectible && !string.IsNullOrEmpty(target.lokasiInterestPoint))
            {
                label = $"[E] Ambil {target.namaItem}  •  Collectible ({target.lokasiInterestPoint})";
            }
            else
            {
                label = $"[E] Ambil {target.namaItem}";
            }

            if (_teksPromptAmbil.text != label) _teksPromptAmbil.text = label;
            _teksPromptAmbil.color = target.warnaIkon.a > 0.1f
                ? Color.Lerp(target.warnaIkon, Color.white, 0.35f)
                : new Color(0.98f, 0.85f, 0.35f, 1f);
            return;
        }

        // Prompt interaksi NPC Kepala Desa & Toko Peralatan Desa
        if (VillageShopSystem.Instance != null && !string.IsNullOrEmpty(VillageShopSystem.Instance.PromptInteraksiDesa))
        {
            if (!_panelPromptAmbil.activeSelf) _panelPromptAmbil.SetActive(true);
            string labelDesa = VillageShopSystem.Instance.PromptInteraksiDesa;
            if (_teksPromptAmbil.text != labelDesa) _teksPromptAmbil.text = labelDesa;
            _teksPromptAmbil.color = VillageShopSystem.Instance.WarnaPromptInteraksiDesa;
            return;
        }

        // Prompt interaksi [E] Isi Air ketika pemain memegang Ember Air dan menghadap/berada di tepi air sungai
        if (playerHotbar != null && playerHotbar.SedangMenatapAirUntukEmber)
        {
            if (!_panelPromptAmbil.activeSelf) _panelPromptAmbil.SetActive(true);

            string labelAir;
            Color warnaAir;
            if (playerHotbar.BisaIsiAirEmberSaatIni)
            {
                labelAir = "[E] Isi Air";
                warnaAir = new Color(0.42f, 0.90f, 1.0f, 1f);
            }
            else
            {
                labelAir = "Ember Air Sudah Penuh (100%)";
                warnaAir = new Color(0.72f, 0.92f, 0.98f, 0.88f);
            }

            if (_teksPromptAmbil.text != labelAir) _teksPromptAmbil.text = labelAir;
            _teksPromptAmbil.color = warnaAir;
            return;
        }

        PeatFire gambut = playerHotbar != null ? playerHotbar.TargetGambutSaatIni : null;
        if (gambut != null && !gambut.IsPadam)
        {
            if (!_panelPromptAmbil.activeSelf) _panelPromptAmbil.SetActive(true);
            string label;
            Color warnaTeks;
            if (!gambut.sudahDigali)
            {
                string labelCangkul = FormatLabelAlatDiHotbar(JenisItemTangan.Cangkul, "Cangkul", "Desa");
                int persenGali = Mathf.RoundToInt(gambut.ProgresGalian * 100f);
                label = persenGali > 0
                    ? $"Api Gambut — Gali dengan {labelCangkul} ({persenGali}%)"
                    : $"Api Gambut Bawah Tanah — Gali dengan {labelCangkul}";
                warnaTeks = new Color(1.0f, 0.74f, 0.28f, 1f);
            }
            else
            {
                string labelApar = FormatLabelAlatDiHotbar(JenisItemTangan.AparPemadam, "APAR", "Hutan");
                int sisaApi = Mathf.CeilToInt(gambut.healthApi);
                label = $"Bara Gambut Terbuka ({sisaApi}%) — Siram {labelApar} / Ember Air";
                warnaTeks = new Color(0.45f, 0.92f, 1.0f, 1f);
            }

            if (_teksPromptAmbil.text != label) _teksPromptAmbil.text = label;
            _teksPromptAmbil.color = warnaTeks;
            return;
        }

        ForestAnimalAI binatang = playerHotbar != null ? playerHotbar.TargetBinatangSaatIni : null;
        if (binatang != null && !binatang.SudahDiselamatkan)
        {
            if (!_panelPromptAmbil.activeSelf) _panelPromptAmbil.SetActive(true);
            string labelHewan;
            Color warnaHewan;
            if (binatang.BisaDiselamatkan)
            {
                bool sedangPegangJaring = playerHotbar != null &&
                                          playerHotbar.SlotAktif != null &&
                                          !playerHotbar.SlotAktif.IsKosong &&
                                          playerHotbar.SlotAktif.jenisItem == JenisItemTangan.Jaring;
                if (sedangPegangJaring)
                {
                    labelHewan = "[Klik Kiri / E] Selamatkan dengan Jaring";
                    warnaHewan = new Color(0.24f, 0.94f, 0.56f, 1f);
                }
                else
                {
                    string labelJaring = FormatLabelAlatDiHotbar(JenisItemTangan.Jaring, "Jaring", "Tepi Sungai");
                    labelHewan = $"Satwa Jinak — Wajib gunakan {labelJaring}";
                    warnaHewan = new Color(1.0f, 0.78f, 0.28f, 1f);
                }
            }
            else if (binatang.SedangTerbius)
            {
                labelHewan = "[E] / Klik Kiri dengan Tali: Ikat hewan";
                warnaHewan = new Color(0.98f, 0.78f, 0.22f, 1f);
            }
            else
            {
                labelHewan = "Semprot APAR/Air agar menjauh  •  Tembak Tranquilizer";
                warnaHewan = new Color(1.0f, 0.30f, 0.38f, 1f);
            }

            if (_teksPromptAmbil.text != labelHewan) _teksPromptAmbil.text = labelHewan;
            _teksPromptAmbil.color = warnaHewan;
            return;
        }

        if (_panelPromptAmbil.activeSelf)
        {
            _panelPromptAmbil.SetActive(false);
        }
    }

    private void BuatGarisReticleAds(Transform parent, string nama, Vector2 pos, Vector2 ukuran, Color warna)
    {
        GameObject obj = BuatUIObject(nama, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = ukuran;

        Image img = obj.AddComponent<Image>();
        img.color = warna;
        img.raycastTarget = false;

        Outline ol = obj.AddComponent<Outline>();
        ol.effectColor = new Color(0f, 0f, 0f, 0.78f);
        ol.effectDistance = new Vector2(1f, -1f);
    }

    private void PerbaruiReticleAds()
    {
        if (_adsReticleGroup == null) return;
        float targetAlpha = playerHotbar != null ? playerHotbar.ProgresBidikTranquilizer : 0f;
        _adsReticleGroup.alpha = targetAlpha;
    }

    private void PerbaruiVignetteBahaya(float dt)
    {
        if (playerStats == null) return;

        float buram = playerStats.IntensitasPandanganBuram;
        float batuk = playerStats.IntensitasBatukSaatIni;

        if (_overlayBuramAsap != null)
        {
            Color targetHaze = new Color(0.24f, 0.19f, 0.15f, Mathf.Clamp01(buram * 0.26f + batuk * 0.10f));
            _overlayBuramAsap.color = Color.Lerp(_overlayBuramAsap.color, targetHaze, 1f - Mathf.Exp(-8f * dt));
        }

        if (_vignetteBahaya == null) return;

        Color targetWarna = new Color(0f, 0f, 0f, 0f);
        if (playerStats.BaruSajaSentuhApi)
        {
            float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
            targetWarna = new Color(0.92f, 0.16f, 0.04f, Mathf.Lerp(0.30f, 0.56f, p));
        }
        else if (playerStats.SedangTerkenaPanasApi)
        {
            float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            targetWarna = new Color(0.85f, 0.18f, 0.04f, Mathf.Lerp(0.24f, 0.42f, p) + batuk * 0.10f);
        }
        else if (WaterHazard.SedangTerkenaBahayaAir)
        {
            float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
            targetWarna = new Color(0.08f, 0.42f, 0.55f, Mathf.Lerp(0.18f, 0.34f, p));
        }
        else if (buram > 0.05f || playerStats.SedangTerpaparAsap)
        {
            float a = Mathf.Clamp01(Mathf.Max(playerStats.IntensitasPaparanAsap, buram) * 0.38f + batuk * 0.14f);
            targetWarna = Color.Lerp(new Color(0.08f, 0.08f, 0.09f, a), new Color(0.42f, 0.16f, 0.06f, a), playerStats.IntensitasDekatApi * 0.65f);
        }

        _vignetteBahaya.color = Color.Lerp(_vignetteBahaya.color, targetWarna, 1f - Mathf.Exp(-7f * dt));
    }

    // =========================================================================
    // GENERATOR SPRITE & IKON PROSEDURAL TAJAM (TERMASUK CANGKUL & JARING)
    // =========================================================================

    private void SiapkanFontDanSpriteProsedural()
    {
        _fontUtama = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_fontUtama == null)
        {
            _fontUtama = Font.CreateDynamicFontFromOSFont(new string[] { "Segoe UI", "Arial", "Tahoma" }, 16);
        }

        _spriteKotakBulat = BuatSpriteKotakSudutBulat(64, 12f, false, 0f);
        _spriteBorderBulat = BuatSpriteKotakSudutBulat(64, 12f, true, 3.0f);
        _spriteLingkaran = BuatSpriteLingkaran(32);
        _spriteVignette = BuatSpriteVignetteLayar(128);
        _spriteSegitigaPeringatan = BuatSpriteSegitigaPeringatan(64);
        _spriteIkonApi = BuatSpriteIkonApi(64);

        _spriteIkonHealth = BuatSpriteIkonPalangMedis(48);
        _spriteIkonOksigen = BuatSpriteIkonOksigen(48);
        _spriteIkonSprint = BuatSpriteIkonPetirSprint(48);

        _spriteTanganKosong = BuatSpriteIkonTangan(64);
        _spriteIkonApar = BuatSpriteIkonTabungApar(64);
        _spriteIkonEmberAir = BuatSpriteIkonEmberAir(64);
        _spriteIkonCangkul = BuatSpriteIkonCangkul(64);
        _spriteIkonJaring = BuatSpriteIkonJaring(64);
        _spriteIkonPeta = BuatSpriteIkonPeta(64);
        _spriteIkonMedkit = BuatSpriteIkonKotakMedkit(64);
        _spriteIkonTabungO2 = BuatSpriteIkonTabungOksigen(64);
        _spriteIkonKapak = BuatSpriteIkonKapak(64);
        _spriteIkonUmum = BuatSpriteIkonItemUmum(64);
        _spriteIkonTranquilizer = BuatSpriteIkonTranquilizer(64);
        _spriteIkonTali = BuatSpriteIkonTali(64);
        _spriteIkonMatahari = BuatSpriteIkonMatahari(48);
        _spriteIkonBulanSabit = BuatSpriteIkonBulanSabit(48);
        _spriteIkonKoin = BuatSpriteIkonKoin(64);
    }

    private Sprite BuatSpriteIkonKoin(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
        float rLuar = size * 0.44f;
        float rCincin = size * 0.34f;
        float rInti = size * 0.30f;

        Color emasTepian = new Color(0.82f, 0.56f, 0.10f, 1f);
        Color emasTerang = new Color(1.00f, 0.88f, 0.30f, 1f);
        Color emasSedang = new Color(0.95f, 0.72f, 0.16f, 1f);
        Color kilau = new Color(1.00f, 0.98f, 0.78f, 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Vector2.Distance(p, c);
                float alpha = Mathf.Clamp01(rLuar - d + 0.8f);
                if (alpha <= 0.01f) continue;

                float grad = Mathf.Clamp01((p.y - p.x * 0.35f) / size + 0.35f);
                Color col;
                if (d > rCincin)
                {
                    col = Color.Lerp(emasTepian, emasTerang, grad);
                }
                else if (d > rInti)
                {
                    col = emasTepian;
                }
                else
                {
                    col = Color.Lerp(emasSedang, emasTerang, grad);
                    // Lambang berlian/bintang timbul di tengah koin
                    float dx = Mathf.Abs(p.x - c.x);
                    float dy = Mathf.Abs(p.y - c.y);
                    if (dx * 1.15f + dy * 0.82f < size * 0.16f)
                    {
                        col = Color.Lerp(col, kilau, 0.78f);
                    }
                    // Kilau diagonal halus di sisi kiri-atas koin
                    if (p.y > c.y + size * 0.06f && p.x < c.x - size * 0.04f && d < rInti - 1f)
                    {
                        col = Color.Lerp(col, kilau, 0.30f);
                    }
                }

                col.a = alpha;
                tex.SetPixel(x, y, col);
            }
        }

        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonMatahari(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
        float rInti = size * 0.21f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                float a = Mathf.Clamp01(rInti - d + 0.6f);
                if (a > 0f) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        // 8 pancaran sinar matahari
        for (int i = 0; i < 8; i++)
        {
            float rad = i * Mathf.PI * 0.25f;
            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            IsiGarisTebal(tex, c + dir * (size * 0.28f), c + dir * (size * 0.42f), size * 0.065f);
        }

        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonBulanSabit(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        Vector2 cUtama = new Vector2(size * 0.48f, size * 0.48f);
        Vector2 cPotong = new Vector2(size * 0.63f, size * 0.58f);
        float rUtama = size * 0.34f;
        float rPotong = size * 0.29f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float aLuar = Mathf.Clamp01(rUtama - Vector2.Distance(p, cUtama) + 0.6f);
                float aPotong = Mathf.Clamp01(Vector2.Distance(p, cPotong) - rPotong + 0.6f);
                float a = aLuar * aPotong;
                if (a > 0.01f) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        return DaftarkanSprite(tex, Vector4.zero);
    }

    public Sprite AmbilSpriteIkonItem(JenisItemTangan jenis)
    {
        return AmbilSpriteIkonBerdasarkanJenis(jenis);
    }

    private Sprite AmbilSpriteIkonBerdasarkanJenis(JenisItemTangan jenis)
    {
        switch (jenis)
        {
            case JenisItemTangan.AparPemadam: return _spriteIkonApar;
            case JenisItemTangan.EmberAir: return _spriteIkonEmberAir;
            case JenisItemTangan.Cangkul: return _spriteIkonCangkul;
            case JenisItemTangan.Jaring: return _spriteIkonJaring;
            case JenisItemTangan.Peta: return _spriteIkonPeta;
            case JenisItemTangan.Medkit: return _spriteIkonMedkit;
            case JenisItemTangan.TabungOksigen: return _spriteIkonTabungO2;
            case JenisItemTangan.Kapak: return _spriteIkonKapak;
            case JenisItemTangan.AlatUmum: return _spriteIkonUmum;
            case JenisItemTangan.Tranquilizer: return _spriteIkonTranquilizer;
            case JenisItemTangan.Tali: return _spriteIkonTali;
            default: return _spriteTanganKosong;
        }
    }

    private Sprite DaftarkanSprite(Texture2D tex, Vector4 border)
    {
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        _teksturRuntime.Add(tex);

        Sprite sp = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            100f,
            0u,
            SpriteMeshType.FullRect,
            border
        );
        _spriteRuntime.Add(sp);
        return sp;
    }

    private Sprite BuatSpriteKotakSudutBulat(int size, float radius, bool hanyaBorder, float tebalBorder)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = size * 0.5f;
        Vector2 innerHalf = new Vector2(half - radius - 1f, half - radius - 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(Mathf.Abs(x + 0.5f - half), Mathf.Abs(y + 0.5f - half));
                Vector2 q = p - innerHalf;
                float dist = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;

                float alphaLuar = Mathf.Clamp01(0.5f - dist);
                float alpha = alphaLuar;

                if (hanyaBorder)
                {
                    float alphaDalam = Mathf.Clamp01(0.5f - (dist + tebalBorder));
                    alpha = Mathf.Clamp01(alphaLuar - alphaDalam);
                }

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        float b = Mathf.Ceil(radius + 2f);
        return DaftarkanSprite(tex, new Vector4(b, b, b, b));
    }

    private Sprite BuatSpriteLingkaran(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float c = size * 0.5f;
        float r = c - 1.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                float a = Mathf.Clamp01(r - d + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteVignetteLayar(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float a = Mathf.SmoothStep(0.45f, 1.35f, r);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteSegitigaPeringatan(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        Vector2 atas = new Vector2(size * 0.50f, size * 0.88f);
        Vector2 kiri = new Vector2(size * 0.10f, size * 0.14f);
        Vector2 kanan = new Vector2(size * 0.90f, size * 0.14f);

        IsiGarisTebal(tex, atas, kiri, size * 0.09f);
        IsiGarisTebal(tex, kiri, kanan, size * 0.09f);
        IsiGarisTebal(tex, kanan, atas, size * 0.09f);
        // Tanda seru di tengah segitiga
        IsiGarisTebal(tex, new Vector2(size * 0.50f, size * 0.62f), new Vector2(size * 0.50f, size * 0.38f), size * 0.085f);
        IsiCincinAtauLingkaran(tex, new Vector2(size * 0.50f, size * 0.25f), size * 0.05f, 0f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonApi(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        // Bentuk lidah api berlapis (bulatan bara bawah + kerucut puncak lidah api + lidah samping)
        IsiCincinAtauLingkaran(tex, new Vector2(size * 0.50f, size * 0.34f), size * 0.24f, 0f);
        IsiSegitiga(
            tex,
            new Vector2(size * 0.26f, size * 0.36f),
            new Vector2(size * 0.74f, size * 0.36f),
            new Vector2(size * 0.52f, size * 0.88f)
        );
        IsiSegitiga(
            tex,
            new Vector2(size * 0.30f, size * 0.42f),
            new Vector2(size * 0.52f, size * 0.54f),
            new Vector2(size * 0.36f, size * 0.72f)
        );
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonPalangMedis(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        float c = size * 0.5f;
        IsiKotakHalus(tex, c, c, size * 0.24f, size * 0.68f, 3f);
        IsiKotakHalus(tex, c, c, size * 0.68f, size * 0.24f, 3f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonOksigen(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        IsiCincinAtauLingkaran(tex, new Vector2(size * 0.38f, size * 0.42f), size * 0.23f, size * 0.08f);
        IsiCincinAtauLingkaran(tex, new Vector2(size * 0.68f, size * 0.64f), size * 0.14f, size * 0.06f);
        IsiCincinAtauLingkaran(tex, new Vector2(size * 0.62f, size * 0.26f), size * 0.09f, 0f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonPetirSprint(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        Vector2 p1 = new Vector2(size * 0.58f, size * 0.86f);
        Vector2 p2 = new Vector2(size * 0.28f, size * 0.48f);
        Vector2 p3 = new Vector2(size * 0.52f, size * 0.48f);
        Vector2 p4 = new Vector2(size * 0.40f, size * 0.14f);
        Vector2 p5 = new Vector2(size * 0.72f, size * 0.54f);
        Vector2 p6 = new Vector2(size * 0.48f, size * 0.54f);

        IsiSegitiga(tex, p1, p2, p3);
        IsiSegitiga(tex, p4, p5, p6);
        IsiGarisTebal(tex, p3, p6, size * 0.12f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonTangan(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        IsiKotakHalus(tex, size * 0.52f, size * 0.34f, size * 0.36f, size * 0.30f, 5f);
        IsiGarisTebal(tex, new Vector2(size * 0.38f, size * 0.46f), new Vector2(size * 0.38f, size * 0.74f), size * 0.07f);
        IsiGarisTebal(tex, new Vector2(size * 0.48f, size * 0.48f), new Vector2(size * 0.48f, size * 0.80f), size * 0.07f);
        IsiGarisTebal(tex, new Vector2(size * 0.58f, size * 0.48f), new Vector2(size * 0.58f, size * 0.76f), size * 0.07f);
        IsiGarisTebal(tex, new Vector2(size * 0.67f, size * 0.44f), new Vector2(size * 0.67f, size * 0.68f), size * 0.065f);
        IsiGarisTebal(tex, new Vector2(size * 0.35f, size * 0.32f), new Vector2(size * 0.22f, size * 0.50f), size * 0.075f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonTabungApar(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        IsiKotakHalus(tex, size * 0.46f, size * 0.40f, size * 0.32f, size * 0.52f, 7f);
        IsiKotakHalus(tex, size * 0.46f, size * 0.70f, size * 0.12f, size * 0.12f, 2f);
        IsiGarisTebal(tex, new Vector2(size * 0.42f, size * 0.77f), new Vector2(size * 0.65f, size * 0.82f), size * 0.055f);
        IsiGarisTebal(tex, new Vector2(size * 0.52f, size * 0.72f), new Vector2(size * 0.74f, size * 0.52f), size * 0.055f);
        IsiGarisTebal(tex, new Vector2(size * 0.74f, size * 0.52f), new Vector2(size * 0.80f, size * 0.34f), size * 0.09f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonEmberAir(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        // Badan ember trapesium + bibir atas + gagang melengkung + tetesan air
        IsiKotakHalus(tex, size * 0.50f, size * 0.38f, size * 0.46f, size * 0.42f, 6f);
        IsiKotakHalus(tex, size * 0.50f, size * 0.58f, size * 0.54f, size * 0.09f, 3f);
        IsiGarisTebal(tex, new Vector2(size * 0.27f, size * 0.60f), new Vector2(size * 0.50f, size * 0.82f), size * 0.055f);
        IsiGarisTebal(tex, new Vector2(size * 0.50f, size * 0.82f), new Vector2(size * 0.73f, size * 0.60f), size * 0.055f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonCangkul(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        // Gagang kayu diagonal panjang + kolong besi + mata cangkul miring ke bawah
        Vector2 pangkalGagang = new Vector2(size * 0.18f, size * 0.18f);
        Vector2 ujungGagang = new Vector2(size * 0.68f, size * 0.78f);
        IsiGarisTebal(tex, pangkalGagang, ujungGagang, size * 0.085f);

        // Kolong pengikat cangkul
        IsiCincinAtauLingkaran(tex, new Vector2(size * 0.64f, size * 0.73f), size * 0.075f, 0f);

        // Daun mata cangkul lebar menekuk tajam ~72 derajat
        Vector2 leherMata = new Vector2(size * 0.64f, size * 0.73f);
        Vector2 ujungMata = new Vector2(size * 0.84f, size * 0.42f);
        IsiGarisTebal(tex, leherMata, ujungMata, size * 0.15f);
        IsiSegitiga(
            tex,
            new Vector2(size * 0.74f, size * 0.48f),
            new Vector2(size * 0.91f, size * 0.46f),
            new Vector2(size * 0.85f, size * 0.34f)
        );
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonJaring(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        // Gagang miring dari kiri-bawah ke bingkai lingkaran jaring di kanan-atas
        IsiGarisTebal(tex, new Vector2(size * 0.16f, size * 0.16f), new Vector2(size * 0.46f, size * 0.46f), size * 0.08f);

        Vector2 pusatHoop = new Vector2(size * 0.62f, size * 0.62f);
        float rHoop = size * 0.24f;
        IsiCincinAtauLingkaran(tex, pusatHoop, rHoop, size * 0.065f);

        // Garis anyaman jaring silang di dalam lingkaran
        IsiGarisTebal(tex, pusatHoop + new Vector2(-rHoop * 0.7f, 0f), pusatHoop + new Vector2(rHoop * 0.7f, 0f), size * 0.032f);
        IsiGarisTebal(tex, pusatHoop + new Vector2(0f, -rHoop * 0.7f), pusatHoop + new Vector2(0f, rHoop * 0.7f), size * 0.032f);
        IsiGarisTebal(tex, pusatHoop + new Vector2(-rHoop * 0.5f, -rHoop * 0.5f), pusatHoop + new Vector2(rHoop * 0.5f, rHoop * 0.5f), size * 0.030f);
        IsiGarisTebal(tex, pusatHoop + new Vector2(-rHoop * 0.5f, rHoop * 0.5f), pusatHoop + new Vector2(rHoop * 0.5f, -rHoop * 0.5f), size * 0.030f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonPeta(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        // Bingkai lembaran peta lipat 3 bagian + lekuk alur sungai + pin lokasi
        Vector2 bl = new Vector2(size * 0.14f, size * 0.18f);
        Vector2 tl = new Vector2(size * 0.14f, size * 0.78f);
        Vector2 m1b = new Vector2(size * 0.38f, size * 0.24f);
        Vector2 m1t = new Vector2(size * 0.38f, size * 0.84f);
        Vector2 m2b = new Vector2(size * 0.62f, size * 0.16f);
        Vector2 m2t = new Vector2(size * 0.62f, size * 0.76f);
        Vector2 br = new Vector2(size * 0.86f, size * 0.22f);
        Vector2 tr = new Vector2(size * 0.86f, size * 0.82f);

        float tGaris = size * 0.055f;
        // Garis tepi luar peta lipat
        IsiGarisTebal(tex, bl, tl, tGaris);
        IsiGarisTebal(tex, tl, m1t, tGaris);
        IsiGarisTebal(tex, m1t, m2t, tGaris);
        IsiGarisTebal(tex, m2t, tr, tGaris);
        IsiGarisTebal(tex, tr, br, tGaris);
        IsiGarisTebal(tex, bl, m1b, tGaris);
        IsiGarisTebal(tex, m1b, m2b, tGaris);
        IsiGarisTebal(tex, m2b, br, tGaris);

        // Garis lipatan vertikal dalam
        IsiGarisTebal(tex, m1b, m1t, size * 0.036f);
        IsiGarisTebal(tex, m2b, m2t, size * 0.036f);

        // Jalur sungai melengkung & titik posisi
        IsiGarisTebal(tex, new Vector2(size * 0.24f, size * 0.34f), new Vector2(size * 0.50f, size * 0.56f), size * 0.048f);
        IsiGarisTebal(tex, new Vector2(size * 0.50f, size * 0.56f), new Vector2(size * 0.76f, size * 0.44f), size * 0.048f);
        IsiCincinAtauLingkaran(tex, new Vector2(size * 0.68f, size * 0.62f), size * 0.075f, 0f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonKotakMedkit(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        IsiKotakHalus(tex, size * 0.50f, size * 0.45f, size * 0.62f, size * 0.46f, 6f);
        IsiGarisTebal(tex, new Vector2(size * 0.38f, size * 0.70f), new Vector2(size * 0.62f, size * 0.70f), size * 0.06f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonTabungOksigen(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        IsiKotakHalus(tex, size * 0.50f, size * 0.44f, size * 0.30f, size * 0.56f, 8f);
        IsiCincinAtauLingkaran(tex, new Vector2(size * 0.50f, size * 0.78f), size * 0.08f, 0f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonKapak(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        IsiGarisTebal(tex, new Vector2(size * 0.24f, size * 0.20f), new Vector2(size * 0.72f, size * 0.78f), size * 0.075f);
        IsiSegitiga(
            tex,
            new Vector2(size * 0.58f, size * 0.64f),
            new Vector2(size * 0.84f, size * 0.52f),
            new Vector2(size * 0.70f, size * 0.82f)
        );
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonItemUmum(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        IsiKotakHalus(tex, size * 0.50f, size * 0.50f, size * 0.52f, size * 0.52f, 8f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonTranquilizer(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        // Laras horizontal
        IsiGarisTebal(tex, new Vector2(size * 0.32f, size * 0.58f), new Vector2(size * 0.78f, size * 0.58f), size * 0.08f);
        // Badan & popor
        IsiKotakHalus(tex, size * 0.36f, size * 0.52f, size * 0.34f, size * 0.18f, 4f);
        // Pegangan bawah
        IsiGarisTebal(tex, new Vector2(size * 0.34f, size * 0.48f), new Vector2(size * 0.26f, size * 0.24f), size * 0.09f);
        // Ujung jarum bius segitiga kecil di depan laras
        IsiSegitiga(
            tex,
            new Vector2(size * 0.78f, size * 0.64f),
            new Vector2(size * 0.78f, size * 0.52f),
            new Vector2(size * 0.92f, size * 0.58f)
        );
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private Sprite BuatSpriteIkonTali(int size)
    {
        Texture2D tex = BuatKanvasKosong(size);
        Vector2 pusat = new Vector2(size * 0.48f, size * 0.52f);
        // 3 cincin gulungan tali konsentris
        IsiCincinAtauLingkaran(tex, pusat, size * 0.34f, size * 0.065f);
        IsiCincinAtauLingkaran(tex, pusat, size * 0.23f, size * 0.060f);
        IsiCincinAtauLingkaran(tex, pusat, size * 0.13f, size * 0.055f);
        // Ujung tali menjuntai ke kanan bawah
        IsiGarisTebal(tex, new Vector2(size * 0.66f, size * 0.32f), new Vector2(size * 0.86f, size * 0.16f), size * 0.065f);
        return DaftarkanSprite(tex, Vector4.zero);
    }

    private static Texture2D BuatKanvasKosong(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] kosong = new Color[size * size];
        tex.SetPixels(kosong);
        return tex;
    }

    private static void IsiKotakHalus(Texture2D tex, float cx, float cy, float w, float h, float r)
    {
        int size = tex.width;
        Vector2 half = new Vector2(w * 0.5f - r, h * 0.5f - r);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(Mathf.Abs(x + 0.5f - cx), Mathf.Abs(y + 0.5f - cy));
                Vector2 q = p - half;
                float dist = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
                float a = Mathf.Clamp01(0.5f - dist);
                if (a > 0f) GabungAlphaPutih(tex, x, y, a);
            }
        }
    }

    private static void IsiCincinAtauLingkaran(Texture2D tex, Vector2 center, float radiusLuar, float tebalCincin)
    {
        int size = tex.width;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                float aLuar = Mathf.Clamp01(radiusLuar - d + 0.5f);
                float a = aLuar;
                if (tebalCincin > 0.01f)
                {
                    float rDalam = Mathf.Max(0f, radiusLuar - tebalCincin);
                    float aDalam = Mathf.Clamp01(rDalam - d + 0.5f);
                    a = Mathf.Clamp01(aLuar - aDalam);
                }
                if (a > 0f) GabungAlphaPutih(tex, x, y, a);
            }
        }
    }

    private static void IsiGarisTebal(Texture2D tex, Vector2 a, Vector2 b, float ketebalan)
    {
        int size = tex.width;
        float radius = ketebalan * 0.5f;
        Vector2 ab = b - a;
        float abLenSq = Mathf.Max(0.0001f, ab.sqrMagnitude);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / abLenSq);
                float d = Vector2.Distance(p, a + ab * t);
                float alpha = Mathf.Clamp01(radius - d + 0.5f);
                if (alpha > 0f) GabungAlphaPutih(tex, x, y, alpha);
            }
        }
    }

    private static void IsiSegitiga(Texture2D tex, Vector2 v0, Vector2 v1, Vector2 v2)
    {
        int size = tex.width;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float d1 = SignSegitiga(p, v0, v1);
                float d2 = SignSegitiga(p, v1, v2);
                float d3 = SignSegitiga(p, v2, v0);
                bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
                bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
                if (!(hasNeg && hasPos))
                {
                    GabungAlphaPutih(tex, x, y, 1f);
                }
            }
        }
    }

    private static float SignSegitiga(Vector2 p1, Vector2 p2, Vector2 p3)
    {
        return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
    }

    private static void GabungAlphaPutih(Texture2D tex, int x, int y, float alpha)
    {
        Color c = tex.GetPixel(x, y);
        c.r = 1f;
        c.g = 1f;
        c.b = 1f;
        c.a = Mathf.Max(c.a, alpha);
        tex.SetPixel(x, y, c);
    }

    // =========================================================================
    // UTILITAS PEMBUAT OBJEK uGUI
    // =========================================================================

    private static GameObject BuatUIObject(string nama, Transform parent)
    {
        GameObject obj = new GameObject(nama, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static void SetStretchPenuh(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private Text BuatTeks(
        Transform parent,
        string nama,
        string isi,
        int ukuranFont,
        FontStyle gaya,
        TextAnchor perataan,
        Color warna)
    {
        GameObject obj = BuatUIObject(nama, parent);
        Text txt = obj.AddComponent<Text>();
        txt.font = _fontUtama;
        txt.text = isi;
        txt.fontSize = ukuranFont;
        txt.fontStyle = gaya;
        txt.alignment = perataan;
        txt.color = warna;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        Shadow shadow = obj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
        shadow.effectDistance = new Vector2(1f, -1f);

        return txt;
    }

    private static string PotongTeksPendek(string teks, int maksKarakter)
    {
        if (string.IsNullOrEmpty(teks)) return "Item";
        if (teks.Length <= maksKarakter) return teks;
        return teks.Substring(0, maksKarakter - 1) + "…";
    }
}
