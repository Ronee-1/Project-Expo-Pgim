using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public enum StatusLayarMenu
{
    StartMenu = 0,
    SedangBermain = 1,
    PauseMenu = 2,
    SettingsDariStart = 3,
    SettingsDariPause = 4
}

/// <summary>
/// Sistem antarmuka uGUI lengkap untuk:
/// 1. Start Game Menu (dengan latar pemandangan 3D hutan hidup, panduan kontrol singkat, & mulai permainan).
/// 2. Pause Menu (buka/tutup dengan tombol [ESC] atau [P], lanjutkan, pengaturan, ulangi sesi, kembali ke menu utama, keluar).
/// 3. Settings Panel (pengaturan real-time Mouse Sensitivity, Master Volume, BG Music Volume, SFX Volume, & Ambience Volume).
/// </summary>
[DisallowMultipleComponent]
public class GameMenuController : MonoBehaviour
{
    public static GameMenuController Instance { get; private set; }

    private static bool _lewatiStartMenuSaatReloadBerikutnya;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
        _lewatiStartMenuSaatReloadBerikutnya = false;
    }

    /// <summary>True hanya saat pemain sedang aktif bermain di lapangan (bukan di Start Menu / Pause / Settings / Cutscene / Toko / Laporan Hari).</summary>
    public static bool IsGameplayActive =>
        (Instance == null || Instance._status == StatusLayarMenu.SedangBermain) &&
        !StoryCutsceneAndTutorialManager.IsCutsceneAktif &&
        !DayCycleEconomyManager.IsOverlayAktif &&
        !VillageShopSystem.IsShopOpen;

    /// <summary>True bila permainan sedang dijeda di Pause Menu atau Settings dari Pause.</summary>
    public static bool IsPaused =>
        Instance != null &&
        (Instance._status == StatusLayarMenu.PauseMenu || Instance._status == StatusLayarMenu.SettingsDariPause);

    /// <summary>True bila pemain diizinkan menembakkan APAR / mengayunkan alat (mencegah klik tombol UI bocor ke aksi klik kiri).</summary>
    public static bool BolehGunakanAlatTangan =>
        IsGameplayActive &&
        !PlayerInventorySystem.IsInventoryOpen &&
        (Instance == null || Instance._timerBlokirKlikAlat <= 0f);

    public void BlokirKlikAlatSementara(float durasiDetik = 0.20f)
    {
        _timerBlokirKlikAlat = Mathf.Max(_timerBlokirKlikAlat, durasiDetik);
    }

    public StatusLayarMenu StatusSaatIni => _status;

    [Header("Konfigurasi Awal Menu")]
    [SerializeField] private bool tampilkanStartMenuSaatMulai = true;

    private StatusLayarMenu _status = StatusLayarMenu.StartMenu;
    private float _timerBlokirKlikAlat;

    // Hirarki UI
    private Canvas _canvas;
    private Font _fontUtama;
    private Image _backdropOverlay;
    private CanvasGroup _grupRootOverlay;

    private GameObject _panelStartMenu;
    private GameObject _panelPanduanKontrol;
    private GameObject _panelPauseMenu;
    private GameObject _panelSettings;

    private Text _teksInfoSesiPause;
    private Text _teksSubjudulSettings;

    // Komponen Slider Settings
    private Slider _sliderMouseSens;
    private Text _nilaiMouseSens;
    private Slider _sliderMasterVol;
    private Text _nilaiMasterVol;
    private Slider _sliderMusicVol;
    private Text _nilaiMusicVol;
    private Slider _sliderSfxVol;
    private Text _nilaiSfxVol;
    private Slider _sliderAmbienceVol;
    private Text _nilaiAmbienceVol;
    private bool _sedangSinkronisasiSlider;

    // Kamera Pemandangan Start Menu
    private Camera _mainCameraPemain;
    private Camera _kameraPemandanganStart;
    private Vector3 _pusatOrbitKamera;
    private float _sudutDasarOrbit;

    // Cache Aset Prosedural UI
    private readonly List<Texture2D> _teksturRuntime = new List<Texture2D>();
    private readonly List<Sprite> _spriteRuntime = new List<Sprite>();
    private Sprite _spriteKotakBulat;
    private Sprite _spriteBorderBulat;
    private Sprite _spriteLingkaran;
    private Sprite _spriteIkonApi;

    public static GameMenuController PastikanTersedia()
    {
        if (Instance != null) return Instance;

        GameMenuController ada = FindAnyObjectByType<GameMenuController>();
        if (ada != null)
        {
            Instance = ada;
            return ada;
        }

        GameObject menuObj = new GameObject("GameMenu_Canvas");
        Instance = menuObj.AddComponent<GameMenuController>();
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

        GameSettings.PastikanDimuat();
        PastikanEventSystemMandiri();
        SiapkanFontDanSprite();
        BangunAntarmukaMenu();
    }

    private void Start()
    {
        SegarkanModeAwalSesi();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            if (Time.timeScale == 0f) Time.timeScale = 1f;
        }

        if (_kameraPemandanganStart != null)
        {
            Destroy(_kameraPemandanganStart.gameObject);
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

    public void SegarkanModeAwalSesi()
    {
        PastikanEventSystemMandiri();
        SinkronkanNilaiKeSlider();

        if (_lewatiStartMenuSaatReloadBerikutnya || !tampilkanStartMenuSaatMulai)
        {
            _lewatiStartMenuSaatReloadBerikutnya = false;
            SetStatusMenu(StatusLayarMenu.SedangBermain, false);
        }
        else
        {
            SetStatusMenu(StatusLayarMenu.StartMenu, false);
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) dt = 0.016f;

        if (_timerBlokirKlikAlat > 0f)
        {
            if (!ApakahKlikKiriDitahan())
            {
                _timerBlokirKlikAlat = Mathf.Min(_timerBlokirKlikAlat, 0.04f);
            }
            _timerBlokirKlikAlat -= dt;
        }

        BacaInputTombolPause();

        if (_status == StatusLayarMenu.StartMenu || _status == StatusLayarMenu.SettingsDariStart)
        {
            PerbaruiAnimasiKameraStartMenu();
        }

        if (_status == StatusLayarMenu.PauseMenu && _teksInfoSesiPause != null)
        {
            int padam = FlammableTree.JumlahApiDipadamkan + PeatFire.JumlahApiGambutDipadamkan;
            int aktif = FlammableTree.HitungApiPohonAktif() + PeatFire.HitungApiGambutAktif();
            _teksInfoSesiPause.text = $"Api Dipadamkan: {padam}   •   Sisa Titik Api: {aktif}";
        }
    }

    // =========================================================================
    // KONTROL TRANSISI ANTAR MENU & AKSI TOMBOL
    // =========================================================================

    private void BacaInputTombolPause()
    {
        bool tekanEsc = Input.GetKeyDown(KeyCode.Escape);
        bool tekanP = Input.GetKeyDown(KeyCode.P);

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (!tekanEsc) tekanEsc = Keyboard.current.escapeKey.wasPressedThisFrame;
            if (!tekanP) tekanP = Keyboard.current.pKey.wasPressedThisFrame;
        }
#endif

        if (!tekanEsc && !tekanP) return;

        switch (_status)
        {
            case StatusLayarMenu.SedangBermain:
                if (StoryCutsceneAndTutorialManager.IsCutsceneAktif ||
                    DayCycleEconomyManager.IsOverlayAktif ||
                    VillageShopSystem.IsShopOpen)
                {
                    return;
                }
                if (PlayerInventorySystem.IsInventoryOpen)
                {
                    if (tekanEsc)
                    {
                        PlayerInventorySystem.Instance.TutupInventory(true);
                    }
                    return;
                }
                BukaPauseMenu();
                break;

            case StatusLayarMenu.PauseMenu:
                LanjutkanPermainan();
                break;

            case StatusLayarMenu.SettingsDariPause:
                if (tekanEsc) TutupSettingsDanKembali();
                break;

            case StatusLayarMenu.SettingsDariStart:
                if (tekanEsc) TutupSettingsDanKembali();
                break;

            case StatusLayarMenu.StartMenu:
                if (tekanEsc && _panelPanduanKontrol != null && _panelPanduanKontrol.activeSelf)
                {
                    _panelPanduanKontrol.SetActive(false);
                    GameAudioManager.Instance?.MainkanUiKlik(true);
                }
                break;
        }
    }

    public void MulaiPermainanDariStartMenu()
    {
        GameAudioManager.Instance?.MainkanUiKlik(false);

        // Pastikan statistik pemain bersih 100% saat mulai dari Start Menu
        if (PlayerStats.Instance != null)
        {
            PlayerStats.Instance.ResetSemuaStats();
            PlayerStats.Instance.ResetGearPasif();
        }
        FlammableTree.ResetCounterApiDipadamkan();
        PeatFire.ResetCounterApiGambutDipadamkan();
        ForestAnimalAI.ResetCounterHewanDiselamatkan();

        SetStatusMenu(StatusLayarMenu.SedangBermain, false);

        // Mulai Cutscene Intro (percakapan Kepala Desa & Pemain) sebelum masuk hutan
        StoryCutsceneAndTutorialManager.PastikanTersedia().MulaiCutsceneIntro();
    }

    public void BukaPauseMenu()
    {
        if (_status != StatusLayarMenu.SedangBermain) return;
        SetStatusMenu(StatusLayarMenu.PauseMenu, true);
    }

    public void LanjutkanPermainan()
    {
        SetStatusMenu(StatusLayarMenu.SedangBermain, true);
    }

    public void BukaSettingsDariStart()
    {
        GameAudioManager.Instance?.MainkanUiKlik(false);
        SinkronkanNilaiKeSlider();
        SetStatusMenu(StatusLayarMenu.SettingsDariStart, false);
    }

    public void BukaSettingsDariPause()
    {
        GameAudioManager.Instance?.MainkanUiKlik(false);
        SinkronkanNilaiKeSlider();
        SetStatusMenu(StatusLayarMenu.SettingsDariPause, false);
    }

    public void TutupSettingsDanKembali()
    {
        GameSettings.SimpanKeDisk();
        GameAudioManager.Instance?.MainkanUiKlik(true);

        if (_status == StatusLayarMenu.SettingsDariPause)
        {
            SetStatusMenu(StatusLayarMenu.PauseMenu, false);
        }
        else
        {
            SetStatusMenu(StatusLayarMenu.StartMenu, false);
        }
    }

    public void TogglePanduanKontrolStart()
    {
        if (_panelPanduanKontrol == null) return;
        bool targetAktif = !_panelPanduanKontrol.activeSelf;
        _panelPanduanKontrol.SetActive(targetAktif);
        GameAudioManager.Instance?.MainkanUiKlik(!targetAktif);
    }

    public void UlangiPermainanSekarang()
    {
        GameSettings.SimpanKeDisk();
        GameAudioManager.Instance?.MainkanUiKlik(false);

        Time.timeScale = 1f;
        _lewatiStartMenuSaatReloadBerikutnya = true;
        Scene aktif = SceneManager.GetActiveScene();
        SceneManager.LoadScene(aktif.name);
    }

    public void KembaliKeMenuUtama()
    {
        GameSettings.SimpanKeDisk();
        GameAudioManager.Instance?.MainkanUiKlik(true);

        Time.timeScale = 1f;
        _lewatiStartMenuSaatReloadBerikutnya = false;
        Scene aktif = SceneManager.GetActiveScene();
        SceneManager.LoadScene(aktif.name);
    }

    public void KeluarPermainan()
    {
        GameSettings.SimpanKeDisk();
        GameAudioManager.Instance?.MainkanUiKlik(true);
        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetStatusMenu(StatusLayarMenu statusBaru, bool mainkanSfxTogglePause)
    {
        _status = statusBaru;

        bool diStart = (statusBaru == StatusLayarMenu.StartMenu);
        bool diPause = (statusBaru == StatusLayarMenu.PauseMenu);
        bool diSettings = (statusBaru == StatusLayarMenu.SettingsDariStart || statusBaru == StatusLayarMenu.SettingsDariPause);
        bool sedangMain = (statusBaru == StatusLayarMenu.SedangBermain);

        if (_panelStartMenu != null) _panelStartMenu.SetActive(diStart);
        if (_panelPauseMenu != null) _panelPauseMenu.SetActive(diPause);
        if (_panelSettings != null) _panelSettings.SetActive(diSettings);

        if (_teksSubjudulSettings != null && diSettings)
        {
            _teksSubjudulSettings.text = statusBaru == StatusLayarMenu.SettingsDariPause
                ? "Sesuaikan sensitivitas kamera, volume musik latar, & efek suara (permainan tetap dijeda)"
                : "Sesuaikan sensitivitas kamera, volume musik latar, & efek suara sebelum bertugas";
        }

        if (_backdropOverlay != null)
        {
            _backdropOverlay.enabled = !sedangMain;
            _backdropOverlay.color = (diStart || statusBaru == StatusLayarMenu.SettingsDariStart)
                ? new Color(0.03f, 0.05f, 0.08f, 0.54f)
                : new Color(0.03f, 0.05f, 0.09f, 0.78f);
        }

        if (_grupRootOverlay != null)
        {
            _grupRootOverlay.alpha = sedangMain ? 0f : 1f;
            _grupRootOverlay.interactable = !sedangMain;
            _grupRootOverlay.blocksRaycasts = !sedangMain;
        }

        // Atur visibilitas HUD permainan agar bersih saat di Start Menu maupun Pause Menu
        if (PlayerHUD.Instance != null)
        {
            PlayerHUD.Instance.SetHudTampil(sedangMain);
        }

        // Atur kamera pemandangan Start Menu vs kamera FPP pemain
        bool pakaiKameraPemandangan = (statusBaru == StatusLayarMenu.StartMenu || statusBaru == StatusLayarMenu.SettingsDariStart);
        AturKameraPemandanganStart(pakaiKameraPemandangan);

        // Atur Time.timeScale & kursor mouse
        if (sedangMain)
        {
            Time.timeScale = 1f;
            _timerBlokirKlikAlat = 0.22f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            GameSettings.TerapkanSemuaKeScene();

            if (mainkanSfxTogglePause)
            {
                GameAudioManager.Instance?.MainkanTogglePause(false);
            }
        }
        else
        {
            // Saat Start Menu, biarkan Time.timeScale = 1 agar partikel api & pepohonan tetap hidup di latar belakang.
            // Saat Pause Menu, bekukan Time.timeScale = 0 agar seluruh simulasi berhenti tepat di tempat.
            bool bekukanWaktu = (statusBaru == StatusLayarMenu.PauseMenu || statusBaru == StatusLayarMenu.SettingsDariPause);
            Time.timeScale = bekukanWaktu ? 0f : 1f;

            if (PlayerHotbar.Instance != null)
            {
                PlayerHotbar.Instance.HentikanAksiSaatMenuTerbuka();
            }
            PlayerInventorySystem.Instance?.TutupInventory(false);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (mainkanSfxTogglePause)
            {
                GameAudioManager.Instance?.MainkanTogglePause(true);
            }
        }
    }

    // =========================================================================
    // KAMERA PEMANDANGAN 3D DI BELAKANG START MENU
    // =========================================================================

    private void AturKameraPemandanganStart(bool aktifkan)
    {
        if (_mainCameraPemain == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) _mainCameraPemain = pm.GetComponentInChildren<Camera>();
            if (_mainCameraPemain == null) _mainCameraPemain = Camera.main;
        }

        if (!aktifkan)
        {
            if (_kameraPemandanganStart != null && _kameraPemandanganStart.gameObject.activeSelf)
            {
                _kameraPemandanganStart.gameObject.SetActive(false);
            }
            if (_mainCameraPemain != null)
            {
                _mainCameraPemain.enabled = true;
            }
            return;
        }

        if (_kameraPemandanganStart == null)
        {
            GameObject camObj = new GameObject("StartMenu_ScenicCamera");
            _kameraPemandanganStart = camObj.AddComponent<Camera>();
            _kameraPemandanganStart.depth = 15f;
            _kameraPemandanganStart.fieldOfView = 56f;
            _kameraPemandanganStart.nearClipPlane = 0.3f;
            _kameraPemandanganStart.farClipPlane = 1000f;

            if (_mainCameraPemain != null)
            {
                _kameraPemandanganStart.clearFlags = _mainCameraPemain.clearFlags;
                _kameraPemandanganStart.backgroundColor = _mainCameraPemain.backgroundColor;
                _kameraPemandanganStart.cullingMask = _mainCameraPemain.cullingMask;
            }

            UniversalAdditionalCameraData urpData = _kameraPemandanganStart.GetUniversalAdditionalCameraData();
            if (urpData != null)
            {
                urpData.renderPostProcessing = true;
            }

            // Tentukan titik pusat pemandangan di sekitar posko / posisi awal pemain
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            Transform acuan = pm != null ? pm.transform : (_mainCameraPemain != null ? _mainCameraPemain.transform : transform);
            _pusatOrbitKamera = acuan.position + acuan.forward * 14f;
            _sudutDasarOrbit = acuan.eulerAngles.y + 180f;
        }

        if (!_kameraPemandanganStart.gameObject.activeSelf)
        {
            _kameraPemandanganStart.gameObject.SetActive(true);
        }

        // Matikan hanya komponen Camera pada Main Camera (GameObject tetap aktif agar AudioListener tetap hidup!)
        if (_mainCameraPemain != null)
        {
            _mainCameraPemain.enabled = false;
        }

        PerbaruiAnimasiKameraStartMenu();
    }

    private void PerbaruiAnimasiKameraStartMenu()
    {
        if (_kameraPemandanganStart == null || !_kameraPemandanganStart.gameObject.activeSelf) return;

        float t = Time.unscaledTime;
        float ayunSudut = _sudutDasarOrbit + Mathf.Sin(t * 0.16f) * 22f;
        float rad = ayunSudut * Mathf.Deg2Rad;
        float radiusOrbit = 22f;

        Vector3 posKamera = _pusatOrbitKamera + new Vector3(Mathf.Sin(rad) * radiusOrbit, 15.5f, Mathf.Cos(rad) * radiusOrbit);

        // Pastikan kamera tidak pernah masuk ke bawah bukit Terrain
        Terrain terrainAktif = Terrain.activeTerrain;
        if (terrainAktif != null)
        {
            float tinggiTanah = terrainAktif.SampleHeight(posKamera) + terrainAktif.transform.position.y;
            if (posKamera.y < tinggiTanah + 12f)
            {
                posKamera.y = tinggiTanah + 12f;
            }
        }

        _kameraPemandanganStart.transform.position = posKamera;
        Vector3 titikLihat = _pusatOrbitKamera + Vector3.up * 3.5f;
        _kameraPemandanganStart.transform.rotation = Quaternion.LookRotation((titikLihat - posKamera).normalized, Vector3.up);
    }

    // =========================================================================
    // PEMBANGUNAN HIERARKI UI (START MENU, PAUSE MENU, & SETTINGS)
    // =========================================================================

    private static void PastikanEventSystemMandiri()
    {
        EventSystem es = FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);
        if (es != null)
        {
            // Jika EventSystem sebelumnya berada di bawah objek lain yang bisa dimatikan, lepaskan ke root
            if (!es.gameObject.activeInHierarchy)
            {
                es.transform.SetParent(null, false);
                es.gameObject.SetActive(true);
            }
            return;
        }

        GameObject esObj = new GameObject("Global_EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<StandaloneInputModule>();
    }

    private void BangunAntarmukaMenu()
    {
        _canvas = GetComponent<Canvas>();
        if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 200;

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

        _grupRootOverlay = GetComponent<CanvasGroup>();
        if (_grupRootOverlay == null) _grupRootOverlay = gameObject.AddComponent<CanvasGroup>();

        // Latar gelap transparan penuh layar
        GameObject bgObj = BuatUIObject("Menu_Backdrop", transform);
        SetStretchPenuh(bgObj.GetComponent<RectTransform>());
        _backdropOverlay = bgObj.AddComponent<Image>();
        _backdropOverlay.color = new Color(0.03f, 0.05f, 0.08f, 0.58f);
        _backdropOverlay.raycastTarget = true;

        BangunPanelStartMenu();
        BangunPanelPauseMenu();
        BangunPanelSettings();
    }

    private void BangunPanelStartMenu()
    {
        _panelStartMenu = BuatUIObject("Panel_StartGameMenu", transform);
        SetStretchPenuh(_panelStartMenu.GetComponent<RectTransform>());

        // Kartu Utama di Sisi Kiri-Tengah agar pemandangan hutan tetap terlihat luas di kanan
        GameObject card = BuatKartuUtama(_panelStartMenu.transform, "StartMenu_Card", new Vector2(540f, 610f));
        RectTransform rtCard = card.GetComponent<RectTransform>();
        rtCard.anchorMin = new Vector2(0.5f, 0.5f);
        rtCard.anchorMax = new Vector2(0.5f, 0.5f);
        rtCard.anchoredPosition = new Vector2(-310f, 0f);

        // Lencana Ikon Api di Atas Judul
        GameObject badge = BuatUIObject("HeroBadge", card.transform);
        RectTransform rtBadge = badge.GetComponent<RectTransform>();
        rtBadge.anchorMin = new Vector2(0.5f, 1f);
        rtBadge.anchorMax = new Vector2(0.5f, 1f);
        rtBadge.pivot = new Vector2(0.5f, 1f);
        rtBadge.anchoredPosition = new Vector2(0f, -34f);
        rtBadge.sizeDelta = new Vector2(72f, 72f);

        Image badgeBg = badge.AddComponent<Image>();
        badgeBg.sprite = _spriteKotakBulat;
        badgeBg.type = Image.Type.Sliced;
        badgeBg.color = new Color(0.26f, 0.13f, 0.06f, 0.96f);

        GameObject ikonApiObj = BuatUIObject("FlameGlyph", badge.transform);
        RectTransform rtFlame = ikonApiObj.GetComponent<RectTransform>();
        rtFlame.anchorMin = new Vector2(0.5f, 0.5f);
        rtFlame.anchorMax = new Vector2(0.5f, 0.5f);
        rtFlame.sizeDelta = new Vector2(46f, 46f);
        Image flameImg = ikonApiObj.AddComponent<Image>();
        flameImg.sprite = _spriteIkonApi;
        flameImg.color = new Color(1.0f, 0.58f, 0.16f, 1f);
        flameImg.preserveAspect = true;

        Text tagAtas = BuatTeks(
            card.transform,
            "TagOperasi",
            "SIMULASI PEMADAM KEBAKARAN HUTAN",
            13,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(1.0f, 0.68f, 0.24f, 0.95f)
        );
        AturPosisiBarisAtas(tagAtas.GetComponent<RectTransform>(), -118f, 24f, 36f);

        Text judulGame = BuatTeks(
            card.transform,
            "JudulGame",
            "EXTINGUISHERE",
            44,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(0.98f, 0.99f, 1.0f, 1f)
        );
        AturPosisiBarisAtas(judulGame.GetComponent<RectTransform>(), -144f, 56f, 32f);
        TambahkanOutlineTeks(judulGame.gameObject);

        Text subJudul = BuatTeks(
            card.transform,
            "SubJudulGame",
            "Padamkan titik api liar, buat sekat bakar, dan lindungi hutan desa.",
            15,
            FontStyle.Normal,
            TextAnchor.MiddleCenter,
            new Color(0.76f, 0.83f, 0.92f, 0.90f)
        );
        AturPosisiBarisAtas(subJudul.GetComponent<RectTransform>(), -202f, 44f, 44f);

        BuatGarisPemisah(card.transform, -258f);

        // Tombol-tombol Start Menu
        BuatTombolMenu(
            card.transform,
            "Btn_MulaiGame",
            "MULAI PERMAINAN",
            new Vector2(0f, -284f),
            new Vector2(436f, 58f),
            true,
            false,
            MulaiPermainanDariStartMenu
        );

        BuatTombolMenu(
            card.transform,
            "Btn_SettingsStart",
            "PENGATURAN (SENSITIVITY & AUDIO)",
            new Vector2(0f, -356f),
            new Vector2(436f, 52f),
            false,
            false,
            BukaSettingsDariStart
        );

        BuatTombolMenu(
            card.transform,
            "Btn_PanduanKontrol",
            "PANDUAN KONTROL",
            new Vector2(0f, -422f),
            new Vector2(436f, 52f),
            false,
            false,
            TogglePanduanKontrolStart
        );

        BuatTombolMenu(
            card.transform,
            "Btn_KeluarStart",
            "KELUAR PERMAINAN",
            new Vector2(0f, -488f),
            new Vector2(436f, 52f),
            false,
            true,
            KeluarPermainan
        );

        Text catatanBawah = BuatTeks(
            card.transform,
            "CatatanEsc",
            "Tekan [ESC] kapan saja saat bermain untuk membuka Pause Menu",
            12,
            FontStyle.Italic,
            TextAnchor.MiddleCenter,
            new Color(0.62f, 0.70f, 0.80f, 0.82f)
        );
        AturPosisiBarisAtas(catatanBawah.GetComponent<RectTransform>(), -560f, 26f, 28f);

        // Kartu Panduan Kontrol di Sisi Kanan (Bisa Di-toggle)
        _panelPanduanKontrol = BuatKartuUtama(_panelStartMenu.transform, "Card_PanduanKontrol", new Vector2(545f, 506f));
        RectTransform rtKontrol = _panelPanduanKontrol.GetComponent<RectTransform>();
        rtKontrol.anchorMin = new Vector2(0.5f, 0.5f);
        rtKontrol.anchorMax = new Vector2(0.5f, 0.5f);
        rtKontrol.anchoredPosition = new Vector2(288f, 0f);

        Text judulKontrol = BuatTeks(
            _panelPanduanKontrol.transform,
            "JudulKontrol",
            "PANDUAN KONTROL PEMAIN",
            22,
            FontStyle.Bold,
            TextAnchor.MiddleLeft,
            new Color(1.0f, 0.78f, 0.30f, 1f)
        );
        AturPosisiBarisAtas(judulKontrol.GetComponent<RectTransform>(), -28f, 34f, 34f);

        BuatGarisPemisah(_panelPanduanKontrol.transform, -72f);

        string isiKontrol =
            "<b>[W / A / S / D]</b>   Bergerak (Mouse + A/D di udara: Air Strafe)\n" +
            "<b>[Left Shift]</b>        Lari cepat (Sprint)\n" +
            "<b>[Ctrl / C]</b>           Jongkok (tahan Ctrl / toggle C)\n" +
            "<b>[Space]</b>              Melompat\n" +
            "<b>[Mouse]</b>             Arah pandang kamera FPP\n" +
            "<b>[1 - 5 / Scroll]</b>   Pilih slot alat di Hotbar\n" +
            "<b>[I / Tab]</b>            Buka / tutup Inventory (Tas & Hotbar)\n" +
            "<b>[Klik Kiri / M]</b>    Pakai alat aktif  /  Buka Peta (jika sudah diambil)\n" +
            "<b>[E]  &  [G]</b>          Ambil collectible alat di map  /  Jatuhkan item\n" +
            "<b>[ESC] / [P]</b>         Buka Pause Menu & Pengaturan";

        Text teksKontrol = BuatTeks(
            _panelPanduanKontrol.transform,
            "IsiKontrol",
            isiKontrol,
            15,
            FontStyle.Normal,
            TextAnchor.UpperLeft,
            new Color(0.90f, 0.94f, 0.98f, 0.95f)
        );
        teksKontrol.supportRichText = true;
        teksKontrol.lineSpacing = 1.40f;
        AturPosisiBarisAtas(teksKontrol.GetComponent<RectTransform>(), -90f, 322f, 34f);

        BuatTombolMenu(
            _panelPanduanKontrol.transform,
            "Btn_TutupKontrol",
            "TUTUP PANDUAN",
            new Vector2(0f, -428f),
            new Vector2(472f, 46f),
            false,
            false,
            TogglePanduanKontrolStart
        );

        // Tampilkan panduan kontrol secara bawaan di samping Start Menu agar pemain baru langsung paham
        _panelPanduanKontrol.SetActive(true);
    }

    private void BangunPanelPauseMenu()
    {
        _panelPauseMenu = BuatUIObject("Panel_PauseMenu", transform);
        SetStretchPenuh(_panelPauseMenu.GetComponent<RectTransform>());

        GameObject card = BuatKartuUtama(_panelPauseMenu.transform, "PauseMenu_Card", new Vector2(530f, 560f));

        Text badgePause = BuatTeks(
            card.transform,
            "BadgePause",
            "PERMAINAN DIJEDA",
            13,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(1.0f, 0.68f, 0.22f, 0.96f)
        );
        AturPosisiBarisAtas(badgePause.GetComponent<RectTransform>(), -30f, 22f, 32f);

        Text judulPause = BuatTeks(
            card.transform,
            "JudulPause",
            "PAUSE MENU",
            36,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            Color.white
        );
        AturPosisiBarisAtas(judulPause.GetComponent<RectTransform>(), -54f, 46f, 32f);
        TambahkanOutlineTeks(judulPause.gameObject);

        // Pill info progres api sesi saat ini
        GameObject infoPill = BuatUIObject("InfoSesiPill", card.transform);
        RectTransform rtPill = infoPill.GetComponent<RectTransform>();
        rtPill.anchorMin = new Vector2(0.5f, 1f);
        rtPill.anchorMax = new Vector2(0.5f, 1f);
        rtPill.pivot = new Vector2(0.5f, 1f);
        rtPill.anchoredPosition = new Vector2(0f, -110f);
        rtPill.sizeDelta = new Vector2(436f, 36f);

        Image pillBg = infoPill.AddComponent<Image>();
        pillBg.sprite = _spriteKotakBulat;
        pillBg.type = Image.Type.Sliced;
        pillBg.color = new Color(0.09f, 0.13f, 0.20f, 0.92f);

        _teksInfoSesiPause = BuatTeks(
            infoPill.transform,
            "TeksInfoSesi",
            "Api Dipadamkan: 0   •   Sisa Titik Api: 0",
            14,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(0.95f, 0.88f, 0.68f, 0.96f)
        );
        SetStretchPenuh(_teksInfoSesiPause.GetComponent<RectTransform>());

        BuatGarisPemisah(card.transform, -162f);

        BuatTombolMenu(
            card.transform,
            "Btn_Resume",
            "LANJUTKAN PERMAINAN  [ESC]",
            new Vector2(0f, -184f),
            new Vector2(436f, 56f),
            true,
            false,
            LanjutkanPermainan
        );

        BuatTombolMenu(
            card.transform,
            "Btn_SettingsPause",
            "PENGATURAN (SENSITIVITY & AUDIO)",
            new Vector2(0f, -254f),
            new Vector2(436f, 50f),
            false,
            false,
            BukaSettingsDariPause
        );

        BuatTombolMenu(
            card.transform,
            "Btn_RestartPause",
            "ULANGI PERMAINAN (RESTART)",
            new Vector2(0f, -318f),
            new Vector2(436f, 50f),
            false,
            false,
            UlangiPermainanSekarang
        );

        BuatTombolMenu(
            card.transform,
            "Btn_MainMenuPause",
            "KEMBALI KE MENU UTAMA",
            new Vector2(0f, -382f),
            new Vector2(436f, 50f),
            false,
            false,
            KembaliKeMenuUtama
        );

        BuatTombolMenu(
            card.transform,
            "Btn_QuitPause",
            "KELUAR PERMAINAN",
            new Vector2(0f, -446f),
            new Vector2(436f, 50f),
            false,
            true,
            KeluarPermainan
        );

        _panelPauseMenu.SetActive(false);
    }

    private void BangunPanelSettings()
    {
        _panelSettings = BuatUIObject("Panel_Settings", transform);
        SetStretchPenuh(_panelSettings.GetComponent<RectTransform>());

        GameObject card = BuatKartuUtama(_panelSettings.transform, "Settings_Card", new Vector2(650f, 666f));

        Text badge = BuatTeks(
            card.transform,
            "BadgeSettings",
            "KONFIGURASI KONTROL & SUARA",
            13,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            new Color(1.0f, 0.68f, 0.22f, 0.96f)
        );
        AturPosisiBarisAtas(badge.GetComponent<RectTransform>(), -26f, 22f, 36f);

        Text judul = BuatTeks(
            card.transform,
            "JudulSettings",
            "PENGATURAN",
            34,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            Color.white
        );
        AturPosisiBarisAtas(judul.GetComponent<RectTransform>(), -48f, 42f, 36f);
        TambahkanOutlineTeks(judul.gameObject);

        _teksSubjudulSettings = BuatTeks(
            card.transform,
            "SubSettings",
            "Sesuaikan sensitivitas kamera, volume musik latar, & efek suara",
            14,
            FontStyle.Normal,
            TextAnchor.MiddleCenter,
            new Color(0.75f, 0.82f, 0.91f, 0.88f)
        );
        AturPosisiBarisAtas(_teksSubjudulSettings.GetComponent<RectTransform>(), -92f, 24f, 36f);

        BuatGarisPemisah(card.transform, -128f);

        // 1. Slider Mouse Sensitivity
        BuatBarisSliderPengaturan(
            card.transform,
            "Row_MouseSensitivity",
            "MOUSE SENSITIVITY (KECEPATAN KAMERA)",
            "Kecepatan putaran arah pandang kiri/kanan & atas/bawah",
            -144f,
            GameSettings.MinMouseSensitivity,
            GameSettings.MaxMouseSensitivity,
            true,
            GameSettings.MouseSensitivity,
            new Color(0.98f, 0.64f, 0.18f, 1f),
            out _sliderMouseSens,
            out _nilaiMouseSens,
            SaatSliderMouseBerubah
        );

        // 2. Slider Master Volume
        BuatBarisSliderPengaturan(
            card.transform,
            "Row_MasterVolume",
            "MASTER VOLUME (VOLUME UTAMA)",
            "Mengatur keras-lembut seluruh suara permainan secara keseluruhan",
            -228f,
            0f,
            1f,
            false,
            GameSettings.MasterVolume,
            new Color(0.26f, 0.78f, 0.98f, 1f),
            out _sliderMasterVol,
            out _nilaiMasterVol,
            SaatSliderMasterVolumeBerubah
        );

        // 3. Slider BG Music Volume (Musik Latar Menu Utama & Gameplay)
        BuatBarisSliderPengaturan(
            card.transform,
            "Row_MusicVolume",
            "BG MUSIC VOLUME (VOLUME MUSIK LATAR)",
            "Mengatur seberapa nyaring musik latar di menu utama & saat bermain",
            -312f,
            0f,
            1f,
            false,
            GameSettings.MusicVolume,
            new Color(0.76f, 0.48f, 1.0f, 1f),
            out _sliderMusicVol,
            out _nilaiMusicVol,
            SaatSliderMusicVolumeBerubah
        );

        // 4. Slider SFX Volume (Footsteps & Efek Alat)
        BuatBarisSliderPengaturan(
            card.transform,
            "Row_SfxVolume",
            "SFX & FOOTSTEPS VOLUME (EFEK SUARA)",
            "Suara langkah kaki, semprotan APAR, cangkul, jaring, item, & tombol UI",
            -396f,
            0f,
            1f,
            false,
            GameSettings.SfxVolume,
            new Color(0.34f, 0.92f, 0.62f, 1f),
            out _sliderSfxVol,
            out _nilaiSfxVol,
            SaatSliderSfxVolumeBerubah
        );

        // 5. Slider Ambience & Fire Volume
        BuatBarisSliderPengaturan(
            card.transform,
            "Row_AmbienceVolume",
            "AMBIENCE & FIRE VOLUME (SUARA ALAM & API)",
            "Suara gemuruh kobaran api pohon 3D dan hembusan angin hutan",
            -480f,
            0f,
            1f,
            false,
            GameSettings.AmbienceVolume,
            new Color(1.0f, 0.50f, 0.24f, 1f),
            out _sliderAmbienceVol,
            out _nilaiAmbienceVol,
            SaatSliderAmbienceVolumeBerubah
        );

        BuatGarisPemisah(card.transform, -570f);

        // Tombol Bawah: Tes Suara, Reset Default, & Kembali
        BuatTombolMenu(
            card.transform,
            "Btn_TesSuara",
            "TES SUARA",
            new Vector2(-192f, -588f),
            new Vector2(168f, 48f),
            false,
            false,
            TesSuaraDariSettings
        );

        BuatTombolMenu(
            card.transform,
            "Btn_ResetDefault",
            "RESET DEFAULT",
            new Vector2(-6f, -588f),
            new Vector2(180f, 48f),
            false,
            false,
            ResetPengaturanKeDefault
        );

        BuatTombolMenu(
            card.transform,
            "Btn_SimpanKembali",
            "SIMPAN & KEMBALI",
            new Vector2(188f, -588f),
            new Vector2(184f, 48f),
            true,
            false,
            TutupSettingsDanKembali
        );

        SinkronkanNilaiKeSlider();
        _panelSettings.SetActive(false);
    }

    // =========================================================================
    // CALLBACK SLIDER SETTINGS
    // =========================================================================

    private void SinkronkanNilaiKeSlider()
    {
        _sedangSinkronisasiSlider = true;

        float sens = GameSettings.MouseSensitivity;
        float master = GameSettings.MasterVolume;
        float music = GameSettings.MusicVolume;
        float sfx = GameSettings.SfxVolume;
        float amb = GameSettings.AmbienceVolume;

        if (_sliderMouseSens != null) _sliderMouseSens.SetValueWithoutNotify(sens);
        if (_sliderMasterVol != null) _sliderMasterVol.SetValueWithoutNotify(master);
        if (_sliderMusicVol != null) _sliderMusicVol.SetValueWithoutNotify(music);
        if (_sliderSfxVol != null) _sliderSfxVol.SetValueWithoutNotify(sfx);
        if (_sliderAmbienceVol != null) _sliderAmbienceVol.SetValueWithoutNotify(amb);

        PerbaruiLabelSlider(sens, master, music, sfx, amb);
        _sedangSinkronisasiSlider = false;
    }

    private void PerbaruiLabelSlider(float sens, float master, float music, float sfx, float amb)
    {
        if (_nilaiMouseSens != null)
        {
            float rasioDefault = sens / GameSettings.DefaultMouseSensitivity;
            _nilaiMouseSens.text = $"{Mathf.RoundToInt(sens)}  ({rasioDefault:0.0}x)";
        }
        if (_nilaiMasterVol != null) _nilaiMasterVol.text = $"{Mathf.RoundToInt(master * 100f)}%";
        if (_nilaiMusicVol != null) _nilaiMusicVol.text = $"{Mathf.RoundToInt(music * 100f)}%";
        if (_nilaiSfxVol != null) _nilaiSfxVol.text = $"{Mathf.RoundToInt(sfx * 100f)}%";
        if (_nilaiAmbienceVol != null) _nilaiAmbienceVol.text = $"{Mathf.RoundToInt(amb * 100f)}%";
    }

    private void SaatSliderMouseBerubah(float nilai)
    {
        if (_sedangSinkronisasiSlider) return;
        GameSettings.SetMouseSensitivity(nilai);
        PerbaruiLabelSlider(GameSettings.MouseSensitivity, GameSettings.MasterVolume, GameSettings.MusicVolume, GameSettings.SfxVolume, GameSettings.AmbienceVolume);
    }

    private void SaatSliderMasterVolumeBerubah(float nilai)
    {
        if (_sedangSinkronisasiSlider) return;
        GameSettings.SetMasterVolume(nilai);
        PerbaruiLabelSlider(GameSettings.MouseSensitivity, GameSettings.MasterVolume, GameSettings.MusicVolume, GameSettings.SfxVolume, GameSettings.AmbienceVolume);
        GameAudioManager.Instance?.MainkanPreviewSliderVolume();
    }

    private void SaatSliderMusicVolumeBerubah(float nilai)
    {
        if (_sedangSinkronisasiSlider) return;
        GameSettings.SetMusicVolume(nilai);
        PerbaruiLabelSlider(GameSettings.MouseSensitivity, GameSettings.MasterVolume, GameSettings.MusicVolume, GameSettings.SfxVolume, GameSettings.AmbienceVolume);
    }

    private void SaatSliderSfxVolumeBerubah(float nilai)
    {
        if (_sedangSinkronisasiSlider) return;
        GameSettings.SetSfxVolume(nilai);
        PerbaruiLabelSlider(GameSettings.MouseSensitivity, GameSettings.MasterVolume, GameSettings.MusicVolume, GameSettings.SfxVolume, GameSettings.AmbienceVolume);
        GameAudioManager.Instance?.MainkanPreviewSliderVolume();
    }

    private void SaatSliderAmbienceVolumeBerubah(float nilai)
    {
        if (_sedangSinkronisasiSlider) return;
        GameSettings.SetAmbienceVolume(nilai);
        PerbaruiLabelSlider(GameSettings.MouseSensitivity, GameSettings.MasterVolume, GameSettings.MusicVolume, GameSettings.SfxVolume, GameSettings.AmbienceVolume);
    }

    private void TesSuaraDariSettings()
    {
        if (GameAudioManager.Instance != null)
        {
            GameAudioManager.Instance.MainkanAmbilItem();
        }
    }

    private void ResetPengaturanKeDefault()
    {
        GameSettings.ResetKeDefault();
        SinkronkanNilaiKeSlider();
        GameAudioManager.Instance?.MainkanUiKlik(false);
    }

    // =========================================================================
    // KOMPONEN PEMBANGUN KARTU, TOMBOL INTERAKTIF, & SLIDER MODERN
    // =========================================================================

    private GameObject BuatKartuUtama(Transform parent, string nama, Vector2 ukuran)
    {
        GameObject card = BuatUIObject(nama, parent);
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = ukuran;

        Image bg = card.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanUtama(bg, 0.97f);

        // Lis kayu emas hangat di bagian atas papan
        GameObject topAccent = BuatUIObject("TopAccent", card.transform);
        RectTransform rtTop = topAccent.GetComponent<RectTransform>();
        rtTop.anchorMin = new Vector2(0.08f, 1f);
        rtTop.anchorMax = new Vector2(0.92f, 1f);
        rtTop.pivot = new Vector2(0.5f, 1f);
        rtTop.anchoredPosition = new Vector2(0f, -4f);
        rtTop.sizeDelta = new Vector2(0f, 3.5f);
        Image imgTop = topAccent.AddComponent<Image>();
        imgTop.color = new Color(1.0f, 0.78f, 0.34f, 0.85f);
        imgTop.raycastTarget = false;

        GameObject border = BuatUIObject("CardBorder", card.transform);
        SetStretchPenuh(border.GetComponent<RectTransform>());
        Image imgBorder = border.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(imgBorder, new Color(0.86f, 0.66f, 0.36f, 0.78f));
        imgBorder.raycastTarget = false;

        return card;
    }

    private GameObject BuatTombolMenu(
        Transform parent,
        string namaObj,
        string labelTeks,
        Vector2 posDariTengahAtas,
        Vector2 ukuran,
        bool tombolUtama,
        bool tombolBahaya,
        UnityEngine.Events.UnityAction aksiKlik)
    {
        GameObject btnObj = BuatUIObject(namaObj, parent);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = posDariTengahAtas;
        rt.sizeDelta = ukuran;

        Color warnaNormal;
        Color warnaHover;
        Color warnaTekan;
        Color warnaTeks;
        Color warnaAksen;

        if (tombolUtama)
        {
            warnaNormal = new Color(1.00f, 0.78f, 0.42f, 0.98f);
            warnaHover = new Color(1.00f, 0.88f, 0.56f, 1.00f);
            warnaTekan = new Color(0.82f, 0.60f, 0.28f, 1.00f);
            warnaTeks = WoodUiTheme.WarnaTeksKrem;
            warnaAksen = new Color(1f, 0.92f, 0.62f, 1f);
        }
        else if (tombolBahaya)
        {
            warnaNormal = new Color(0.92f, 0.48f, 0.42f, 0.96f);
            warnaHover = new Color(1.00f, 0.60f, 0.54f, 1.00f);
            warnaTekan = new Color(0.72f, 0.34f, 0.30f, 1.00f);
            warnaTeks = new Color(1.0f, 0.94f, 0.90f, 0.98f);
            warnaAksen = new Color(1.0f, 0.54f, 0.46f, 1f);
        }
        else
        {
            warnaNormal = new Color(0.92f, 0.86f, 0.78f, 0.96f);
            warnaHover = new Color(1.00f, 0.95f, 0.86f, 1.00f);
            warnaTekan = new Color(0.76f, 0.68f, 0.58f, 1.00f);
            warnaTeks = WoodUiTheme.WarnaTeksKrem;
            warnaAksen = new Color(1.00f, 0.80f, 0.36f, 0.92f);
        }

        Image bg = btnObj.AddComponent<Image>();
        bg.sprite = WoodUiTheme.SpritePapanTombol;
        bg.type = Image.Type.Sliced;
        bg.color = Color.white;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = bg;
        ColorBlock cb = btn.colors;
        cb.normalColor = warnaNormal;
        cb.highlightedColor = warnaHover;
        cb.selectedColor = warnaHover;
        cb.pressedColor = warnaTekan;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;

        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        if (aksiKlik != null)
        {
            btn.onClick.AddListener(aksiKlik);
        }

        // Strip indikator kecil di sisi kiri tombol
        GameObject strip = BuatUIObject("LeftAccent", btnObj.transform);
        RectTransform rtStrip = strip.GetComponent<RectTransform>();
        rtStrip.anchorMin = new Vector2(0f, 0.20f);
        rtStrip.anchorMax = new Vector2(0f, 0.80f);
        rtStrip.pivot = new Vector2(0f, 0.5f);
        rtStrip.anchoredPosition = new Vector2(6f, 0f);
        rtStrip.sizeDelta = new Vector2(4.5f, 0f);
        Image imgStrip = strip.AddComponent<Image>();
        imgStrip.color = warnaAksen;
        imgStrip.raycastTarget = false;

        GameObject border = BuatUIObject("Border", btnObj.transform);
        SetStretchPenuh(border.GetComponent<RectTransform>());
        Image imgBorder = border.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(imgBorder, tombolUtama
            ? new Color(1f, 0.86f, 0.46f, 0.72f)
            : new Color(0.76f, 0.56f, 0.30f, 0.46f));
        imgBorder.raycastTarget = false;

        Text lbl = BuatTeks(
            btnObj.transform,
            "Label",
            labelTeks,
            tombolUtama ? 17 : 15,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            warnaTeks
        );
        SetStretchPenuh(lbl.GetComponent<RectTransform>());
        WoodUiTheme.TambahBayanganTeks(lbl.gameObject);
        if (tombolUtama) TambahkanOutlineTeks(lbl.gameObject);

        // Pasang umpan balik animasi hover & suara hover
        MenuButtonHoverFx hoverFx = btnObj.AddComponent<MenuButtonHoverFx>();
        hoverFx.Konfigurasi(rt);

        return btnObj;
    }

    private void BuatBarisSliderPengaturan(
        Transform parent,
        string namaRow,
        string judulPengaturan,
        string deskripsiSingkat,
        float posYDariAtas,
        float minVal,
        float maxVal,
        bool angkaBulat,
        float nilaiAwal,
        Color warnaFill,
        out Slider sliderKeluar,
        out Text labelNilaiKeluar,
        UnityEngine.Events.UnityAction<float> onChanged)
    {
        GameObject row = BuatUIObject(namaRow, parent);
        RectTransform rtRow = row.GetComponent<RectTransform>();
        rtRow.anchorMin = new Vector2(0f, 1f);
        rtRow.anchorMax = new Vector2(1f, 1f);
        rtRow.pivot = new Vector2(0.5f, 1f);
        rtRow.anchoredPosition = new Vector2(0f, posYDariAtas);
        rtRow.sizeDelta = new Vector2(-76f, 76f);

        Text lblJudul = BuatTeks(
            row.transform,
            "Judul",
            judulPengaturan,
            14,
            FontStyle.Bold,
            TextAnchor.UpperLeft,
            new Color(0.95f, 0.97f, 1.0f, 0.98f)
        );
        RectTransform rtJudul = lblJudul.GetComponent<RectTransform>();
        rtJudul.anchorMin = new Vector2(0f, 1f);
        rtJudul.anchorMax = new Vector2(1f, 1f);
        rtJudul.pivot = new Vector2(0f, 1f);
        rtJudul.offsetMin = new Vector2(0f, -22f);
        rtJudul.offsetMax = new Vector2(-130f, 0f);

        Text lblDesc = BuatTeks(
            row.transform,
            "Deskripsi",
            deskripsiSingkat,
            12,
            FontStyle.Normal,
            TextAnchor.UpperLeft,
            new Color(0.66f, 0.74f, 0.84f, 0.86f)
        );
        RectTransform rtDesc = lblDesc.GetComponent<RectTransform>();
        rtDesc.anchorMin = new Vector2(0f, 1f);
        rtDesc.anchorMax = new Vector2(1f, 1f);
        rtDesc.pivot = new Vector2(0f, 1f);
        rtDesc.offsetMin = new Vector2(0f, -40f);
        rtDesc.offsetMax = new Vector2(-130f, -21f);

        // Badge angka di kanan atas baris
        GameObject badgeNilai = BuatUIObject("BadgeNilai", row.transform);
        RectTransform rtBadge = badgeNilai.GetComponent<RectTransform>();
        rtBadge.anchorMin = new Vector2(1f, 1f);
        rtBadge.anchorMax = new Vector2(1f, 1f);
        rtBadge.pivot = new Vector2(1f, 1f);
        rtBadge.anchoredPosition = new Vector2(0f, -2f);
        rtBadge.sizeDelta = new Vector2(118f, 30f);

        Image bgBadge = badgeNilai.AddComponent<Image>();
        bgBadge.sprite = _spriteKotakBulat;
        bgBadge.type = Image.Type.Sliced;
        bgBadge.color = new Color(0.09f, 0.13f, 0.20f, 0.95f);
        bgBadge.raycastTarget = false;

        labelNilaiKeluar = BuatTeks(
            badgeNilai.transform,
            "TeksNilai",
            "100%",
            13,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            warnaFill
        );
        SetStretchPenuh(labelNilaiKeluar.GetComponent<RectTransform>());

        // Komponen Slider uGUI Interaktif
        GameObject sliderObj = BuatUIObject("SliderControl", row.transform);
        RectTransform rtSlider = sliderObj.GetComponent<RectTransform>();
        rtSlider.anchorMin = new Vector2(0f, 0f);
        rtSlider.anchorMax = new Vector2(1f, 0f);
        rtSlider.pivot = new Vector2(0.5f, 0f);
        rtSlider.offsetMin = new Vector2(0f, 4f);
        rtSlider.offsetMax = new Vector2(0f, 30f);

        // Area sentuh transparan agar seluruh tinggi baris slider mudah diklik & digeser
        Image hitImg = sliderObj.AddComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0.001f);
        hitImg.raycastTarget = true;

        GameObject trackBg = BuatUIObject("Background", sliderObj.transform);
        RectTransform rtTrack = trackBg.GetComponent<RectTransform>();
        rtTrack.anchorMin = new Vector2(0f, 0.5f);
        rtTrack.anchorMax = new Vector2(1f, 0.5f);
        rtTrack.offsetMin = new Vector2(0f, -6f);
        rtTrack.offsetMax = new Vector2(0f, 6f);
        Image imgTrack = trackBg.AddComponent<Image>();
        imgTrack.sprite = _spriteKotakBulat;
        imgTrack.type = Image.Type.Sliced;
        imgTrack.color = new Color(0.02f, 0.03f, 0.06f, 0.92f);
        imgTrack.raycastTarget = false;

        GameObject fillArea = BuatUIObject("Fill Area", sliderObj.transform);
        RectTransform rtFillArea = fillArea.GetComponent<RectTransform>();
        rtFillArea.anchorMin = new Vector2(0f, 0.5f);
        rtFillArea.anchorMax = new Vector2(1f, 0.5f);
        rtFillArea.offsetMin = new Vector2(0f, -6f);
        rtFillArea.offsetMax = new Vector2(0f, 6f);

        GameObject fillObj = BuatUIObject("Fill", fillArea.transform);
        RectTransform rtFill = fillObj.GetComponent<RectTransform>();
        SetStretchPenuh(rtFill);
        Image imgFill = fillObj.AddComponent<Image>();
        imgFill.sprite = _spriteKotakBulat;
        imgFill.type = Image.Type.Sliced;
        imgFill.color = warnaFill;
        imgFill.raycastTarget = false;

        GameObject handleArea = BuatUIObject("Handle Slide Area", sliderObj.transform);
        RectTransform rtHandleArea = handleArea.GetComponent<RectTransform>();
        rtHandleArea.anchorMin = new Vector2(0f, 0.5f);
        rtHandleArea.anchorMax = new Vector2(1f, 0.5f);
        rtHandleArea.offsetMin = new Vector2(10f, -11f);
        rtHandleArea.offsetMax = new Vector2(-10f, 11f);

        GameObject handleObj = BuatUIObject("Handle", handleArea.transform);
        RectTransform rtHandle = handleObj.GetComponent<RectTransform>();
        rtHandle.sizeDelta = new Vector2(22f, 0f);
        Image imgHandle = handleObj.AddComponent<Image>();
        imgHandle.sprite = _spriteLingkaran;
        imgHandle.color = Color.white;
        imgHandle.raycastTarget = true;

        Outline handleOutline = handleObj.AddComponent<Outline>();
        handleOutline.effectColor = new Color(0f, 0f, 0f, 0.70f);
        handleOutline.effectDistance = new Vector2(1.2f, -1.2f);

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.fillRect = rtFill;
        slider.handleRect = rtHandle;
        slider.targetGraphic = imgHandle;
        slider.minValue = minVal;
        slider.maxValue = maxVal;
        slider.wholeNumbers = angkaBulat;
        slider.SetValueWithoutNotify(nilaiAwal);

        Navigation nav = slider.navigation;
        nav.mode = Navigation.Mode.None;
        slider.navigation = nav;

        if (onChanged != null)
        {
            slider.onValueChanged.AddListener(onChanged);
        }

        sliderKeluar = slider;
    }

    private void BuatGarisPemisah(Transform parent, float posYDariAtas)
    {
        GameObject line = BuatUIObject("Divider", parent);
        RectTransform rt = line.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, posYDariAtas);
        rt.sizeDelta = new Vector2(-68f, 1.5f);
        Image img = line.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0.09f);
        img.raycastTarget = false;
    }

    private static void AturPosisiBarisAtas(RectTransform rt, float yDariAtas, float tinggi, float paddingHorizontal)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, yDariAtas);
        rt.sizeDelta = new Vector2(-paddingHorizontal * 2f, tinggi);
    }

    private static void TambahkanOutlineTeks(GameObject obj)
    {
        Outline o = obj.AddComponent<Outline>();
        o.effectColor = new Color(0f, 0f, 0f, 0.85f);
        o.effectDistance = new Vector2(1.5f, -1.5f);
    }

    private static bool ApakahKlikKiriDitahan()
    {
        bool tahan = Input.GetMouseButton(0);
#if ENABLE_INPUT_SYSTEM
        if (!tahan && Mouse.current != null)
        {
            tahan = Mouse.current.leftButton.isPressed;
        }
#endif
        return tahan;
    }

    // =========================================================================
    // HELPER OBJEK UI & SPRITE PROSEDURAL
    // =========================================================================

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

    private Text BuatTeks(
        Transform parent,
        string nama,
        string isi,
        int ukuranFont,
        FontStyle gaya,
        TextAnchor perataan,
        Color warna)
    {
        GameObject go = BuatUIObject(nama, parent);
        Text txt = go.AddComponent<Text>();
        txt.font = _fontUtama;
        txt.text = isi;
        txt.fontSize = ukuranFont;
        txt.fontStyle = gaya;
        txt.alignment = perataan;
        txt.color = warna;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        return txt;
    }

    private void SiapkanFontDanSprite()
    {
        _fontUtama = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_fontUtama == null)
        {
            _fontUtama = Font.CreateDynamicFontFromOSFont(new string[] { "Segoe UI", "Arial", "Tahoma" }, 16);
        }

        _spriteKotakBulat = BuatSpriteKotakBulat(64, 12f, false, 0f);
        _spriteBorderBulat = BuatSpriteKotakBulat(64, 12f, true, 2.5f);
        _spriteLingkaran = BuatSpriteLingkaran(48);
        _spriteIkonApi = BuatSpriteApiSederhana(64);
    }

    private Sprite BuatSpriteKotakBulat(int size, float radius, bool hanyaBorder, float tebalBorder)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = size * 0.5f;
        Vector2 b = new Vector2(half - radius - 1f, half - radius - 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(Mathf.Abs(x + 0.5f - half), Mathf.Abs(y + 0.5f - half));
                Vector2 q = p - b;
                float dist = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;

                float alpha;
                if (!hanyaBorder)
                {
                    alpha = Mathf.Clamp01(0.5f - dist);
                }
                else
                {
                    float luar = Mathf.Clamp01(0.5f - dist);
                    float dalam = Mathf.Clamp01(0.5f - (dist + tebalBorder));
                    alpha = Mathf.Clamp01(luar - dalam);
                }

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        _teksturRuntime.Add(tex);

        float slice = Mathf.Ceil(radius + 2f);
        Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(slice, slice, slice, slice));
        _spriteRuntime.Add(sp);
        return sp;
    }

    private Sprite BuatSpriteLingkaran(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = size * 0.5f;
        float rad = half - 1.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                float a = Mathf.Clamp01(rad - d + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        _teksturRuntime.Add(tex);
        Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        _spriteRuntime.Add(sp);
        return sp;
    }

    private Sprite BuatSpriteApiSederhana(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) / size;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size;
                float goyangan = Mathf.Sin(ny * 6.2f) * 0.05f * ny;
                float dx = Mathf.Abs(nx - (0.5f + goyangan));

                float lebarApi = ny < 0.35f
                    ? Mathf.Lerp(0.08f, 0.31f, Mathf.Sin((ny / 0.35f) * Mathf.PI * 0.5f))
                    : Mathf.Lerp(0.31f, 0.01f, Mathf.Pow((ny - 0.35f) / 0.56f, 0.85f));

                float a = (ny >= 0.08f && ny <= 0.91f) ? Mathf.Clamp01((lebarApi - dx) * size * 0.65f) : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply();
        _teksturRuntime.Add(tex);
        Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        _spriteRuntime.Add(sp);
        return sp;
    }

    /// <summary>
    /// Efek animasi skala halus & suara hover saat kursor melintasi tombol menu.
    /// </summary>
    private sealed class MenuButtonHoverFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private RectTransform _rect;
        private bool _hovered;
        private float _skala = 1f;

        public void Konfigurasi(RectTransform rect)
        {
            _rect = rect;
        }

        private void OnDisable()
        {
            _hovered = false;
            _skala = 1f;
            if (_rect != null) _rect.localScale = Vector3.one;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            GameAudioManager.Instance?.MainkanUiHover();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
        }

        private void Update()
        {
            if (_rect == null) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) dt = 0.016f;

            float target = _hovered ? 1.028f : 1.0f;
            _skala = Mathf.Lerp(_skala, target, 1f - Mathf.Exp(-18f * dt));
            _rect.localScale = Vector3.one * _skala;
        }
    }
}
