using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Sistem Peta Wilayah (WorldMapSystem):
/// 1. Memindai kontur fisik map secara langsung dari seluruh tile Terrain aktif, permukaan sungai (RiverWater),
///    sabuk hutan pembatas (Border_Forest), serta bangunan statis utama (Posko & Desa) — TANPA menampilkan
///    lokasi titik api agar eksplorasi pemadaman tetap menantang.
/// 2. Menghasilkan Texture2D topografi bergaya peta lapangan (relief hillshading, garis kontur, sungai & tepian pasir,
///    grid sektor, dan hutan tepi) yang dipakai bersama oleh model 3D Peta di tangan pemain serta layar UI Peta Detail.
/// 3. Menampilkan posisi dan arah hadap pemain secara real-time baik pada lembaran Peta 3D di tangan maupun saat
///    peta diperbesar (Klik Kiri saat memegang Peta atau tombol [M]).
/// </summary>
[DisallowMultipleComponent]
public class WorldMapSystem : MonoBehaviour
{
    public static WorldMapSystem Instance { get; private set; }

    public struct InfoLandmarkPeta
    {
        public string nama;
        public Vector2 uv;
        public Color warna;
    }

    private struct InfoTileTerrain
    {
        public TerrainData data;
        public float minX;
        public float maxX;
        public float minZ;
        public float maxZ;
        public float sizeX;
        public float sizeZ;
        public float baseY;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    public static bool IsMapOverlayOpen => Instance != null && Instance._petaTerbuka;

    [Header("Resolusi & Pengaturan Peta Fisik")]
    [SerializeField] private int resolusiTeksturPeta = 384;
    [SerializeField] private float lebarSabukHutanTepiMeter = 20f;
    [SerializeField] private float intervalKonturMeter = 2.5f;

    private Texture2D _teksturPeta;
    private Sprite _spritePeta;
    private bool _petaSudahDibangun;

    // Batas koordinat dunia map
    private float _worldMinX = -250f;
    private float _worldMaxX = 250f;
    private float _worldMinZ = -250f;
    private float _worldMaxZ = 250f;
    private float _permukaanAirY = 8.1f;
    private bool _adaSungai;
    private Bounds _boundsSungai;

    private readonly List<InfoLandmarkPeta> _daftarLandmark = new List<InfoLandmarkPeta>(8);
    private readonly List<Texture2D> _teksturUiRuntime = new List<Texture2D>(8);
    private readonly List<Sprite> _spriteUiRuntime = new List<Sprite>(8);

    // Referensi pemain & UI
    private Transform _playerTransform;
    private Camera _playerCamera;
    private PlayerHotbar _playerHotbar;

    private Canvas _canvas;
    private CanvasGroup _overlayGroup;
    private GameObject _panelRootOverlay;
    private RectTransform _rectKartuPeta;
    private RectTransform _rectAreaGambarPeta;
    private RawImage _rawGambarPeta;
    private RectTransform _rectIkonPemain;
    private RectTransform _rectKerucutPandang;
    private Text _teksKoordinatSektor;
    private readonly List<GameObject> _objekLabelLandmarkUI = new List<GameObject>(8);

    private Font _fontUtama;
    private Sprite _spriteKotakBulat;
    private Sprite _spriteBorderBulat;
    private Sprite _spritePanahPemain;
    private Sprite _spriteKerucutPandang;
    private Sprite _spriteTitikBulat;

    private bool _petaTerbuka;
    private bool _dibukaLewatKlikAlat;
    private float _alphaOverlay;
    private float _skalaOverlay = 0.92f;

    public Texture2D TeksturPeta
    {
        get
        {
            if (!_petaSudahDibangun || _teksturPeta == null)
            {
                BangunUlangPetaDariDunia();
            }
            return _teksturPeta;
        }
    }

    public static WorldMapSystem PastikanTersedia()
    {
        if (Instance != null)
        {
            return Instance;
        }

        WorldMapSystem existing = FindAnyObjectByType<WorldMapSystem>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("WorldMap_Canvas");
        Instance = go.AddComponent<WorldMapSystem>();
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

        SiapkanAsetSpriteUI();
        BangunAntarmukaOverlayPeta();
        SetPetaTerbuka(false, false, false);
    }

    private void Start()
    {
        CariReferensiPemain();
        if (!_petaSudahDibangun || _teksturPeta == null)
        {
            BangunUlangPetaDariDunia();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (_spritePeta != null) Destroy(_spritePeta);
        if (_teksturPeta != null) Destroy(_teksturPeta);

        for (int i = 0; i < _spriteUiRuntime.Count; i++)
        {
            if (_spriteUiRuntime[i] != null) Destroy(_spriteUiRuntime[i]);
        }
        for (int i = 0; i < _teksturUiRuntime.Count; i++)
        {
            if (_teksturUiRuntime[i] != null) Destroy(_teksturUiRuntime[i]);
        }
        _spriteUiRuntime.Clear();
        _teksturUiRuntime.Clear();
    }

    private void Update()
    {
        CariReferensiPemain();

        if (!GameMenuController.IsGameplayActive)
        {
            if (_petaTerbuka)
            {
                SetPetaTerbuka(false, false, false);
            }
            PerbaruiAnimasiOverlay(Time.unscaledDeltaTime);
            return;
        }

        // Pintasan tombol [M] untuk membuka/menutup tampilan peta selama pemain membawa item Peta di Hotbar atau Tas
        if (!PlayerInventorySystem.IsInventoryOpen && BacaInputTombolPetaM())
        {
            if (_petaTerbuka)
            {
                SetPetaTerbuka(false, false, true);
            }
            else if (PemainMemilikiItemPeta())
            {
                SetPetaTerbuka(true, false, true);
            }
            else
            {
                PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                    "BELUM MEMILIKI PETA WILAYAH!",
                    "Cari & ambil collectible Peta di dekat Water Tower",
                    new Color(0.98f, 0.84f, 0.38f, 1f),
                    2.8f
                );
            }
        }

        // Jika peta dibuka lewat Klik Kiri pada item Peta, klik kanan atau pindah ke slot bukan Peta otomatis menutup overlay
        if (_petaTerbuka)
        {
            if (BacaInputKlikKanan())
            {
                SetPetaTerbuka(false, false, true);
            }
            else if (_dibukaLewatKlikAlat && !SedangMemegangPetaDiTangan())
            {
                SetPetaTerbuka(false, false, false);
            }
        }

        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) dt = 0.016f;

        PerbaruiAnimasiOverlay(dt);

        if (_panelRootOverlay != null && _panelRootOverlay.activeSelf)
        {
            PerbaruiPosisiPemainDiOverlay();
        }
    }

    public void ResetSesiPeta()
    {
        SetPetaTerbuka(false, false, false);
        _playerTransform = null;
        _playerCamera = null;
        _playerHotbar = null;
        CariReferensiPemain();
        BangunUlangPetaDariDunia();
    }

    public void TogglePetaDariItemTangan()
    {
        SetPetaTerbuka(!_petaTerbuka, true, true);
    }

    public void TutupPetaJikaTerbuka(bool mainkanSuara = false)
    {
        if (_petaTerbuka)
        {
            SetPetaTerbuka(false, false, mainkanSuara);
        }
    }

    private void SetPetaTerbuka(bool buka, bool dariKlikAlat, bool mainkanSuara)
    {
        if (buka && !_petaSudahDibangun)
        {
            BangunUlangPetaDariDunia();
        }

        bool berubah = _petaTerbuka != buka;
        _petaTerbuka = buka;
        if (buka)
        {
            _dibukaLewatKlikAlat = dariKlikAlat;
            if (_panelRootOverlay != null && !_panelRootOverlay.activeSelf)
            {
                _panelRootOverlay.SetActive(true);
                _skalaOverlay = 0.93f;
            }
            PerbaruiPosisiPemainDiOverlay();
        }
        else
        {
            _dibukaLewatKlikAlat = false;
        }

        if (berubah && mainkanSuara && Application.isPlaying)
        {
            GameAudioManager.Instance?.MainkanUiKlik(!buka);
        }
    }

    /// <summary>
    /// Mengonversi posisi dunia 3D (X, Z) ke koordinat UV peta [0..1] (U = Barat ke Timur, V = Selatan ke Utara).
    /// </summary>
    public Vector2 KonversiDuniaKeUV(Vector3 posisiDunia)
    {
        float lebarX = Mathf.Max(1f, _worldMaxX - _worldMinX);
        float lebarZ = Mathf.Max(1f, _worldMaxZ - _worldMinZ);
        float u = Mathf.Clamp01((posisiDunia.x - _worldMinX) / lebarX);
        float v = Mathf.Clamp01((posisiDunia.z - _worldMinZ) / lebarZ);
        return new Vector2(u, v);
    }

    // =========================================================================
    // GENERATOR TEKSTUR PETA FISIK (TERRAIN, SUNGAI, HUTAN TEPI, POSKO & DESA)
    // =========================================================================

    public void BangunUlangPetaDariDunia()
    {
        int res = Mathf.Clamp(resolusiTeksturPeta, 192, 768);

        // 1. Kumpulkan seluruh tile Terrain aktif di scene
        Terrain[] daftarTerrain = Terrain.activeTerrains;
        if (daftarTerrain == null || daftarTerrain.Length == 0)
        {
            daftarTerrain = FindObjectsByType<Terrain>();
        }

        List<InfoTileTerrain> tiles = new List<InfoTileTerrain>(8);
        if (daftarTerrain != null && daftarTerrain.Length > 0)
        {
            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minZ = float.MaxValue;
            float maxZ = float.MinValue;

            for (int i = 0; i < daftarTerrain.Length; i++)
            {
                Terrain t = daftarTerrain[i];
                if (t == null || t.terrainData == null || !t.gameObject.activeInHierarchy) continue;

                Vector3 pos = t.transform.position;
                Vector3 sz = t.terrainData.size;
                if (sz.x <= 0.1f || sz.z <= 0.1f) continue;

                InfoTileTerrain tile = new InfoTileTerrain
                {
                    data = t.terrainData,
                    minX = pos.x,
                    maxX = pos.x + sz.x,
                    minZ = pos.z,
                    maxZ = pos.z + sz.z,
                    sizeX = sz.x,
                    sizeZ = sz.z,
                    baseY = pos.y
                };
                tiles.Add(tile);

                if (tile.minX < minX) minX = tile.minX;
                if (tile.maxX > maxX) maxX = tile.maxX;
                if (tile.minZ < minZ) minZ = tile.minZ;
                if (tile.maxZ > maxZ) maxZ = tile.maxZ;
            }

            if (tiles.Count > 0)
            {
                _worldMinX = minX;
                _worldMaxX = maxX;
                _worldMinZ = minZ;
                _worldMaxZ = maxZ;
            }
        }

        // 2. Deteksi objek permukaan air sungai (RiverWater)
        _adaSungai = false;
        GameObject riverObj = GameObject.Find("RiverWater");
        if (riverObj != null && riverObj.activeInHierarchy)
        {
            _adaSungai = true;
            _permukaanAirY = riverObj.transform.position.y;
            Renderer rr = riverObj.GetComponent<Renderer>();
            if (rr != null)
            {
                _boundsSungai = rr.bounds;
            }
            else
            {
                _boundsSungai = new Bounds(
                    new Vector3((_worldMinX + _worldMaxX) * 0.5f, _permukaanAirY, (_worldMinZ + _worldMaxZ) * 0.5f),
                    new Vector3((_worldMaxX - _worldMinX) + 20f, 30f, (_worldMaxZ - _worldMinZ) + 20f)
                );
            }
        }

        // 3. Sampling tinggi permukaan dunia pada grid res x res
        float[] gridTinggi = new float[res * res];
        bool[] gridAir = new bool[res * res];
        float tinggiDaratMin = _adaSungai ? _permukaanAirY : float.MaxValue;
        float tinggiDaratMaks = _adaSungai ? (_permukaanAirY + 8f) : float.MinValue;

        float spanX = Mathf.Max(1f, _worldMaxX - _worldMinX);
        float spanZ = Mathf.Max(1f, _worldMaxZ - _worldMinZ);

        for (int py = 0; py < res; py++)
        {
            float v = (py + 0.5f) / res;
            float wz = _worldMinZ + v * spanZ;

            for (int px = 0; px < res; px++)
            {
                float u = (px + 0.5f) / res;
                float wx = _worldMinX + u * spanX;

                float h = SampleTinggiDariTiles(tiles, wx, wz);
                int idx = py * res + px;
                gridTinggi[idx] = h;

                bool diDalamBoundsAir = _adaSungai &&
                                        wx >= _boundsSungai.min.x && wx <= _boundsSungai.max.x &&
                                        wz >= _boundsSungai.min.z && wz <= _boundsSungai.max.z;

                bool adalahAir = diDalamBoundsAir && (h <= _permukaanAirY + 0.04f);
                gridAir[idx] = adalahAir;

                if (!adalahAir)
                {
                    if (h < tinggiDaratMin) tinggiDaratMin = h;
                    if (h > tinggiDaratMaks) tinggiDaratMaks = h;
                }
            }
        }

        if (tinggiDaratMaks <= tinggiDaratMin + 0.5f)
        {
            tinggiDaratMaks = tinggiDaratMin + 12f;
        }

        // 4. Warnai piksel peta bergaya kartografi lapangan (topografi, hillshade, sungai, hutan tepi, & grid)
        Color32[] pixels = new Color32[res * res];

        Color colAirDalam = new Color(0.11f, 0.35f, 0.56f, 1f);
        Color colAirSedang = new Color(0.17f, 0.49f, 0.70f, 1f);
        Color colAirDangkal = new Color(0.31f, 0.68f, 0.79f, 1f);
        Color colGarisTepiAir = new Color(0.08f, 0.27f, 0.44f, 1f);

        Color colPantaiPasir = new Color(0.77f, 0.71f, 0.53f, 1f);
        Color colDaratRendah = new Color(0.47f, 0.62f, 0.39f, 1f);
        Color colDaratSedang = new Color(0.39f, 0.55f, 0.33f, 1f);
        Color colDaratTinggi = new Color(0.57f, 0.59f, 0.41f, 1f);
        Color colPuncakBukit = new Color(0.68f, 0.62f, 0.48f, 1f);
        Color colKontur = new Color(0.28f, 0.24f, 0.17f, 1f);
        Color colHutanTepiDasar = new Color(0.18f, 0.35f, 0.21f, 1f);
        Color colHutanTepiTajuk = new Color(0.13f, 0.27f, 0.16f, 1f);

        float langkahMeterX = spanX / res;
        float langkahMeterZ = spanZ / res;
        Vector3 arahMatahari = new Vector3(-0.62f, 0.66f, 0.42f).normalized;
        float jarakKontur = Mathf.Max(1.0f, intervalKonturMeter);

        for (int py = 0; py < res; py++)
        {
            float wz = _worldMinZ + ((py + 0.5f) / res) * spanZ;
            int pyBawah = Mathf.Max(0, py - 1);
            int pyAtas = Mathf.Min(res - 1, py + 1);

            for (int px = 0; px < res; px++)
            {
                float wx = _worldMinX + ((px + 0.5f) / res) * spanX;
                int pxKiri = Mathf.Max(0, px - 1);
                int pxKanan = Mathf.Min(res - 1, px + 1);

                int idx = py * res + px;
                float h = gridTinggi[idx];
                Color warnaAkhir;

                if (gridAir[idx])
                {
                    float kedalaman = Mathf.Max(0f, _permukaanAirY - h);
                    if (kedalaman < 0.65f)
                    {
                        warnaAkhir = Color.Lerp(colAirDangkal, colAirSedang, kedalaman / 0.65f);
                    }
                    else
                    {
                        warnaAkhir = Color.Lerp(colAirSedang, colAirDalam, Mathf.Clamp01((kedalaman - 0.65f) / 2.2f));
                    }

                    // Garis riak kontur kedalaman halus di dalam sungai
                    float pitaAir = Mathf.Abs(Mathf.Sin((kedalaman * 3.6f) + (wx * 0.03f)));
                    if (pitaAir > 0.94f)
                    {
                        warnaAkhir = Color.Lerp(warnaAkhir, Color.white, 0.10f);
                    }

                    // Garis tepi sungai tegas jika bertetangga dengan daratan
                    bool tepiSungai = !gridAir[py * res + pxKiri] ||
                                      !gridAir[py * res + pxKanan] ||
                                      !gridAir[pyBawah * res + px] ||
                                      !gridAir[pyAtas * res + px];
                    if (tepiSungai)
                    {
                        warnaAkhir = Color.Lerp(warnaAkhir, colGarisTepiAir, 0.65f);
                    }
                }
                else
                {
                    // Warna elevasi daratan & tepian pasir sungai
                    float tinggiDariAir = _adaSungai ? (h - _permukaanAirY) : (h - tinggiDaratMin);
                    float tElev = Mathf.Clamp01((h - tinggiDaratMin) / (tinggiDaratMaks - tinggiDaratMin));

                    if (_adaSungai && tinggiDariAir < 0.62f)
                    {
                        warnaAkhir = Color.Lerp(colPantaiPasir, colDaratRendah, Mathf.Clamp01(tinggiDariAir / 0.62f));
                    }
                    else if (tElev < 0.38f)
                    {
                        warnaAkhir = Color.Lerp(colDaratRendah, colDaratSedang, tElev / 0.38f);
                    }
                    else if (tElev < 0.75f)
                    {
                        warnaAkhir = Color.Lerp(colDaratSedang, colDaratTinggi, (tElev - 0.38f) / 0.37f);
                    }
                    else
                    {
                        warnaAkhir = Color.Lerp(colDaratTinggi, colPuncakBukit, (tElev - 0.75f) / 0.25f);
                    }

                    // Relief hillshading dari gradien kemiringan Terrain
                    float dhDx = (gridTinggi[py * res + pxKanan] - gridTinggi[py * res + pxKiri]) / (2f * langkahMeterX);
                    float dhDz = (gridTinggi[pyAtas * res + px] - gridTinggi[pyBawah * res + px]) / (2f * langkahMeterZ);
                    Vector3 normalPermukaan = new Vector3(-dhDx * 1.45f, 1f, -dhDz * 1.45f).normalized;
                    float shade = Mathf.Clamp(Vector3.Dot(normalPermukaan, arahMatahari) * 0.55f + 0.64f, 0.66f, 1.16f);
                    warnaAkhir *= shade;
                    warnaAkhir.a = 1f;

                    // Garis kontur topografi setiap intervalKonturMeter
                    int pitaSekarang = Mathf.FloorToInt(h / jarakKontur);
                    int pitaKanan = Mathf.FloorToInt(gridTinggi[py * res + pxKanan] / jarakKontur);
                    int pitaAtas = Mathf.FloorToInt(gridTinggi[pyAtas * res + px] / jarakKontur);
                    if ((pitaSekarang != pitaKanan || pitaSekarang != pitaAtas) && tinggiDariAir > 0.35f)
                    {
                        bool konturUtama = (pitaSekarang % 4) == 0;
                        warnaAkhir = Color.Lerp(warnaAkhir, colKontur, konturUtama ? 0.34f : 0.18f);
                    }

                    // Sabuk Hutan Pembatas (Border Forest) selebar ~20m di sekeliling tepi luar map
                    float jarakKeTepi = Mathf.Min(
                        Mathf.Min(wx - _worldMinX, _worldMaxX - wx),
                        Mathf.Min(wz - _worldMinZ, _worldMaxZ - wz)
                    );
                    float variasiTepi = Mathf.Sin(wx * 0.11f) * 1.8f + Mathf.Cos(wz * 0.13f) * 1.8f;
                    if (jarakKeTepi <= lebarSabukHutanTepiMeter + variasiTepi)
                    {
                        float tHutan = Mathf.Clamp01(1f - (jarakKeTepi / Mathf.Max(2f, lebarSabukHutanTepiMeter + variasiTepi)));
                        float bobotHutan = Mathf.SmoothStep(0.18f, 0.92f, tHutan + 0.25f);
                        float polaTajuk = Mathf.Sin(wx * 0.65f + Mathf.Cos(wz * 0.42f) * 1.6f) * Mathf.Cos(wz * 0.65f - Mathf.Sin(wx * 0.38f) * 1.6f);
                        Color warnaKanopi = polaTajuk > 0.22f ? colHutanTepiTajuk : colHutanTepiDasar;
                        warnaAkhir = Color.Lerp(warnaAkhir, warnaKanopi * Mathf.Clamp(shade, 0.80f, 1.08f), bobotHutan);
                        warnaAkhir.a = 1f;
                    }
                }

                // Garis grid sektor kartografi halus (5x5 sektor @ 100m pada map 500m)
                bool garisGrid = ((px % (res / 5)) == 0 || (py % (res / 5)) == 0) &&
                                 px > 4 && px < res - 4 && py > 4 && py < res - 4;
                if (garisGrid)
                {
                    warnaAkhir = Color.Lerp(warnaAkhir, new Color(0.14f, 0.16f, 0.15f, 1f), 0.14f);
                }

                // Bingkai tepi kertas peta
                int marginBingkai = Mathf.Max(2, res / 110);
                if (px < marginBingkai || px >= res - marginBingkai || py < marginBingkai || py >= res - marginBingkai)
                {
                    warnaAkhir = new Color(0.24f, 0.19f, 0.13f, 1f);
                }

                pixels[idx] = warnaAkhir;
            }
        }

        // 5. Pindai & gambar landmark bangunan fisik statis (Posko, Desa, Gudang) TANPA titik api
        PindaiDanGambarLandmarkFisik(pixels, res);

        if (_teksturPeta == null || _teksturPeta.width != res || _teksturPeta.height != res)
        {
            if (_spritePeta != null) Destroy(_spritePeta);
            if (_teksturPeta != null) Destroy(_teksturPeta);

            _teksturPeta = new Texture2D(res, res, TextureFormat.RGBA32, false)
            {
                name = "Tex_WorldMap_Topografi",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _spritePeta = Sprite.Create(
                _teksturPeta,
                new Rect(0f, 0f, res, res),
                new Vector2(0.5f, 0.5f),
                100f
            );
        }

        _teksturPeta.SetPixels32(pixels);
        _teksturPeta.Apply(false, false);
        _petaSudahDibangun = true;

        if (_rawGambarPeta != null)
        {
            _rawGambarPeta.texture = _teksturPeta;
        }
        SegarkanLabelLandmarkUI();
    }

    private static float SampleTinggiDariTiles(List<InfoTileTerrain> tiles, float wx, float wz)
    {
        for (int i = 0; i < tiles.Count; i++)
        {
            InfoTileTerrain t = tiles[i];
            if (wx >= t.minX && wx <= t.maxX && wz >= t.minZ && wz <= t.maxZ)
            {
                float nx = Mathf.Clamp01((wx - t.minX) / t.sizeX);
                float nz = Mathf.Clamp01((wz - t.minZ) / t.sizeZ);
                return t.baseY + t.data.GetInterpolatedHeight(nx, nz);
            }
        }

        // Fallback ke tile terdekat bila tepat di perbatasan tepi
        if (tiles.Count > 0)
        {
            InfoTileTerrain t = tiles[0];
            float nx = Mathf.Clamp01((wx - t.minX) / t.sizeX);
            float nz = Mathf.Clamp01((wz - t.minZ) / t.sizeZ);
            return t.baseY + t.data.GetInterpolatedHeight(nx, nz);
        }

        return 10f;
    }

    private void PindaiDanGambarLandmarkFisik(Color32[] pixels, int res)
    {
        _daftarLandmark.Clear();

        // 1. Posko Utama
        GameObject poskoObj = GameObject.Find("posko");
        if (poskoObj == null) poskoObj = GameObject.Find("Posko");
        if (poskoObj != null && poskoObj.activeInHierarchy)
        {
            Vector3 posPosko = AmbilPusatVisualObjek(poskoObj);
            TambahLandmarkUnik("POSKO", posPosko, new Color(0.96f, 0.72f, 0.20f, 1f), pixels, res, true);
        }
        else
        {
            GameObject campfireOutpost = GameObject.Find("Campfire_Outpost");
            if (campfireOutpost != null && campfireOutpost.activeInHierarchy)
            {
                TambahLandmarkUnik("POSKO", campfireOutpost.transform.position, new Color(0.96f, 0.72f, 0.20f, 1f), pixels, res, true);
            }
        }

        // 2. Area Desa / Permukiman
        GameObject desaObj = GameObject.Find("Desa");
        if (desaObj != null && desaObj.activeInHierarchy)
        {
            // Gambar tapak atap rumah-rumah individual di dalam grup Desa agar bentuk permukiman terlihat jelas
            Transform trDesa = desaObj.transform;
            if (trDesa.childCount > 0)
            {
                Vector3 akumulasi = Vector3.zero;
                int hitungBangunan = 0;
                for (int i = 0; i < trDesa.childCount; i++)
                {
                    Transform anak = trDesa.GetChild(i);
                    if (anak == null || !anak.gameObject.activeInHierarchy) continue;
                    // Pastikan bukan titik api
                    if (anak.GetComponent<FlammableTree>() != null || anak.GetComponent<PeatFire>() != null) continue;

                    Vector3 pusatRumah = AmbilPusatVisualObjek(anak.gameObject);
                    Vector2 uvRumah = KonversiDuniaKeUV(pusatRumah);
                    GambarSimbolAtapBangunan(pixels, res, uvRumah, Mathf.Max(3, res / 115), new Color(0.76f, 0.42f, 0.25f, 1f));
                    akumulasi += pusatRumah;
                    hitungBangunan++;
                }

                Vector3 pusatDesa = hitungBangunan > 0 ? (akumulasi / hitungBangunan) : AmbilPusatVisualObjek(desaObj);
                TambahLandmarkUnik("DESA", pusatDesa, new Color(0.92f, 0.56f, 0.34f, 1f), pixels, res, hitungBangunan == 0);
            }
            else
            {
                TambahLandmarkUnik("DESA", AmbilPusatVisualObjek(desaObj), new Color(0.92f, 0.56f, 0.34f, 1f), pixels, res, true);
            }
        }

        // 3. Gubuk / Gudang Barat Laut
        GameObject gudangObj = GameObject.Find("gudang");
        if (gudangObj == null) gudangObj = GameObject.Find("Gudang");
        if (gudangObj != null && gudangObj.activeInHierarchy)
        {
            TambahLandmarkUnik("GUBUK", AmbilPusatVisualObjek(gudangObj), new Color(0.88f, 0.66f, 0.36f, 1f), pixels, res, true);
        }

        // 4. Water Tower (Menara Air)
        GameObject waterTowerObj = GameObject.Find("WaterTower");
        if (waterTowerObj == null) waterTowerObj = GameObject.Find("Water Tower");
        if (waterTowerObj != null && waterTowerObj.activeInHierarchy)
        {
            TambahLandmarkUnik("WATER TOWER", AmbilPusatVisualObjek(waterTowerObj), new Color(0.54f, 0.84f, 0.98f, 1f), pixels, res, true);
        }

        // 5. Jembatan Sungai bila ada di scene
        GameObject jembatanObj = GameObject.Find("PT_Wooden_Bridge_02");
        if (jembatanObj != null && jembatanObj.activeInHierarchy)
        {
            TambahLandmarkUnik("JEMBATAN", AmbilPusatVisualObjek(jembatanObj), new Color(0.76f, 0.62f, 0.42f, 1f), pixels, res, true);
        }
    }

    private void TambahLandmarkUnik(string nama, Vector3 posisiDunia, Color warna, Color32[] pixels, int res, bool gambarIkonUtama)
    {
        Vector2 uv = KonversiDuniaKeUV(posisiDunia);

        for (int i = 0; i < _daftarLandmark.Count; i++)
        {
            if (Vector2.Distance(_daftarLandmark[i].uv, uv) < 0.04f)
            {
                return;
            }
        }

        _daftarLandmark.Add(new InfoLandmarkPeta
        {
            nama = nama,
            uv = uv,
            warna = warna
        });

        if (gambarIkonUtama)
        {
            GambarSimbolAtapBangunan(pixels, res, uv, Mathf.Max(4, res / 82), warna);
        }
    }

    private static Vector3 AmbilPusatVisualObjek(GameObject root)
    {
        if (root == null) return Vector3.zero;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(false);
        if (renderers != null && renderers.Length > 0)
        {
            Bounds gabungan = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] is ParticleSystemRenderer) continue;
                gabungan.Encapsulate(renderers[i].bounds);
            }
            return gabungan.center;
        }
        return root.transform.position;
    }

    private static void GambarSimbolAtapBangunan(Color32[] pixels, int res, Vector2 uv, int radiusPx, Color warnaIsi)
    {
        int cx = Mathf.RoundToInt(uv.x * (res - 1));
        int cy = Mathf.RoundToInt(uv.y * (res - 1));
        Color32 outline = new Color32(32, 24, 18, 255);
        Color32 isi = warnaIsi;

        for (int dy = -radiusPx - 1; dy <= radiusPx + 1; dy++)
        {
            int y = cy + dy;
            if (y < 2 || y >= res - 2) continue;

            for (int dx = -radiusPx - 1; dx <= radiusPx + 1; dx++)
            {
                int x = cx + dx;
                if (x < 2 || x >= res - 2) continue;

                int maksDist = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                if (maksDist == radiusPx + 1)
                {
                    pixels[y * res + x] = outline;
                }
                else if (maksDist <= radiusPx)
                {
                    pixels[y * res + x] = isi;
                }
            }
        }
    }

    // =========================================================================
    // PEMBANGUNAN UI OVERLAY PETA WILAYAH (SAAT DI-KLIK / TOMBOL [M])
    // =========================================================================

    private void BangunAntarmukaOverlayPeta()
    {
        _canvas = GetComponent<Canvas>();
        if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 55; // Di atas PlayerHUD (50), di bawah GameMenuController (100)

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        _panelRootOverlay = BuatUIObject("Panel_OverlayPetaWilayah", transform);
        SetStretchPenuh(_panelRootOverlay.GetComponent<RectTransform>());

        _overlayGroup = _panelRootOverlay.AddComponent<CanvasGroup>();
        _overlayGroup.interactable = false;
        _overlayGroup.blocksRaycasts = false;
        _overlayGroup.alpha = 0f;

        // Kartu utama Peta di tengah layar (tidak mengunci gerak karakter agar tetap bisa jalan sambil orientasi)
        GameObject cardObj = BuatUIObject("KartuPetaLapangan", _panelRootOverlay.transform);
        _rectKartuPeta = cardObj.GetComponent<RectTransform>();
        _rectKartuPeta.anchorMin = new Vector2(0.5f, 0.5f);
        _rectKartuPeta.anchorMax = new Vector2(0.5f, 0.5f);
        _rectKartuPeta.pivot = new Vector2(0.5f, 0.5f);
        _rectKartuPeta.anchoredPosition = new Vector2(0f, 22f);
        _rectKartuPeta.sizeDelta = new Vector2(690f, 756f);

        Image cardBg = cardObj.AddComponent<Image>();
        cardBg.sprite = _spriteKotakBulat;
        cardBg.type = Image.Type.Sliced;
        cardBg.color = new Color(0.06f, 0.08f, 0.12f, 0.94f);
        cardBg.raycastTarget = false;

        GameObject cardBorder = BuatUIObject("BorderKartu", cardObj.transform);
        SetStretchPenuh(cardBorder.GetComponent<RectTransform>());
        Image cardBorderImg = cardBorder.AddComponent<Image>();
        cardBorderImg.sprite = _spriteBorderBulat;
        cardBorderImg.type = Image.Type.Sliced;
        cardBorderImg.color = new Color(0.92f, 0.72f, 0.30f, 0.55f);
        cardBorderImg.raycastTarget = false;

        // Judul & Info Kompas/Sektor di bagian atas kartu
        Text judul = BuatTeks(
            cardObj.transform,
            "JudulPeta",
            "PETA TOPOGRAFI WILAYAH",
            22,
            FontStyle.Bold,
            TextAnchor.MiddleLeft,
            new Color(0.98f, 0.88f, 0.62f, 1f)
        );
        RectTransform rtJudul = judul.GetComponent<RectTransform>();
        rtJudul.anchorMin = new Vector2(0f, 1f);
        rtJudul.anchorMax = new Vector2(1f, 1f);
        rtJudul.pivot = new Vector2(0.5f, 1f);
        rtJudul.offsetMin = new Vector2(28f, -46f);
        rtJudul.offsetMax = new Vector2(-260f, -14f);

        _teksKoordinatSektor = BuatTeks(
            cardObj.transform,
            "InfoSektorKompas",
            "Sektor C3  •  Utara (0°)",
            14,
            FontStyle.Bold,
            TextAnchor.MiddleRight,
            new Color(0.76f, 0.88f, 0.98f, 0.95f)
        );
        RectTransform rtSektor = _teksKoordinatSektor.GetComponent<RectTransform>();
        rtSektor.anchorMin = new Vector2(0f, 1f);
        rtSektor.anchorMax = new Vector2(1f, 1f);
        rtSektor.pivot = new Vector2(0.5f, 1f);
        rtSektor.offsetMin = new Vector2(300f, -46f);
        rtSektor.offsetMax = new Vector2(-28f, -14f);

        // Bingkai Kertas Peta Persegi (576 x 576)
        GameObject bingkaiKertas = BuatUIObject("BingkaiKertas", cardObj.transform);
        RectTransform rtBingkai = bingkaiKertas.GetComponent<RectTransform>();
        rtBingkai.anchorMin = new Vector2(0.5f, 0.5f);
        rtBingkai.anchorMax = new Vector2(0.5f, 0.5f);
        rtBingkai.pivot = new Vector2(0.5f, 0.5f);
        rtBingkai.anchoredPosition = new Vector2(0f, 14f);
        rtBingkai.sizeDelta = new Vector2(592f, 592f);

        Image imgBingkai = bingkaiKertas.AddComponent<Image>();
        imgBingkai.sprite = _spriteKotakBulat;
        imgBingkai.type = Image.Type.Sliced;
        imgBingkai.color = new Color(0.84f, 0.78f, 0.64f, 1f);
        imgBingkai.raycastTarget = false;

        GameObject areaPetaObj = BuatUIObject("AreaGambarPeta", bingkaiKertas.transform);
        _rectAreaGambarPeta = areaPetaObj.GetComponent<RectTransform>();
        _rectAreaGambarPeta.anchorMin = new Vector2(0.5f, 0.5f);
        _rectAreaGambarPeta.anchorMax = new Vector2(0.5f, 0.5f);
        _rectAreaGambarPeta.pivot = new Vector2(0.5f, 0.5f);
        _rectAreaGambarPeta.anchoredPosition = Vector2.zero;
        _rectAreaGambarPeta.sizeDelta = new Vector2(572f, 572f);

        _rawGambarPeta = areaPetaObj.AddComponent<RawImage>();
        _rawGambarPeta.raycastTarget = false;
        if (_teksturPeta != null)
        {
            _rawGambarPeta.texture = _teksturPeta;
        }

        // Lencana Arah Mata Angin (U, T, S, B)
        BuatLencanaMataAngin(bingkaiKertas.transform, "U", new Vector2(0.5f, 1f), new Vector2(0f, -14f), true);
        BuatLencanaMataAngin(bingkaiKertas.transform, "S", new Vector2(0.5f, 0f), new Vector2(0f, 14f), false);
        BuatLencanaMataAngin(bingkaiKertas.transform, "B", new Vector2(0f, 0.5f), new Vector2(14f, 0f), false);
        BuatLencanaMataAngin(bingkaiKertas.transform, "T", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), false);

        // Kerucut Pandang (FOV Cone) & Panah Posisi Pemain di atas AreaGambarPeta
        GameObject coneObj = BuatUIObject("KerucutPandangPemain", _rectAreaGambarPeta);
        _rectKerucutPandang = coneObj.GetComponent<RectTransform>();
        _rectKerucutPandang.anchorMin = Vector2.zero;
        _rectKerucutPandang.anchorMax = Vector2.zero;
        _rectKerucutPandang.pivot = new Vector2(0.5f, 0.5f);
        _rectKerucutPandang.sizeDelta = new Vector2(68f, 68f);
        Image imgCone = coneObj.AddComponent<Image>();
        imgCone.sprite = _spriteKerucutPandang;
        imgCone.color = new Color(1f, 0.92f, 0.36f, 0.34f);
        imgCone.raycastTarget = false;

        GameObject panahObj = BuatUIObject("PanahPosisiPemain", _rectAreaGambarPeta);
        _rectIkonPemain = panahObj.GetComponent<RectTransform>();
        _rectIkonPemain.anchorMin = Vector2.zero;
        _rectIkonPemain.anchorMax = Vector2.zero;
        _rectIkonPemain.pivot = new Vector2(0.5f, 0.5f);
        _rectIkonPemain.sizeDelta = new Vector2(26f, 26f);
        Image imgPanah = panahObj.AddComponent<Image>();
        imgPanah.sprite = _spritePanahPemain;
        imgPanah.color = new Color(1.0f, 0.24f, 0.18f, 1f);
        imgPanah.raycastTarget = false;

        Outline outPanah = panahObj.AddComponent<Outline>();
        outPanah.effectColor = new Color(1f, 0.96f, 0.84f, 0.95f);
        outPanah.effectDistance = new Vector2(1.4f, -1.4f);

        // Baris Legenda Peta Fisik (Tanpa Lokasi Titik Api)
        GameObject barLegenda = BuatUIObject("BarLegenda", cardObj.transform);
        RectTransform rtLegenda = barLegenda.GetComponent<RectTransform>();
        rtLegenda.anchorMin = new Vector2(0f, 0f);
        rtLegenda.anchorMax = new Vector2(1f, 0f);
        rtLegenda.pivot = new Vector2(0.5f, 0f);
        rtLegenda.offsetMin = new Vector2(28f, 44f);
        rtLegenda.offsetMax = new Vector2(-28f, 74f);

        BuatItemLegenda(barLegenda.transform, "Posisi Anda", new Color(1.0f, 0.24f, 0.18f, 1f), -248f);
        BuatItemLegenda(barLegenda.transform, "Sungai", new Color(0.20f, 0.55f, 0.76f, 1f), -106f);
        BuatItemLegenda(barLegenda.transform, "Daratan & Kontur", new Color(0.47f, 0.62f, 0.39f, 1f), 42f);
        BuatItemLegenda(barLegenda.transform, "Hutan Tepi & Posko", new Color(0.94f, 0.70f, 0.22f, 1f), 214f);

        // Petunjuk tutup di dasar kartu
        Text petunjukBawah = BuatTeks(
            cardObj.transform,
            "PetunjukTutupPeta",
            "[Klik Kiri / Klik Kanan / M]  Tutup Peta   •   Anda tetap dapat berjalan sambil membaca arah peta",
            13,
            FontStyle.Normal,
            TextAnchor.MiddleCenter,
            new Color(0.74f, 0.81f, 0.90f, 0.86f)
        );
        RectTransform rtHint = petunjukBawah.GetComponent<RectTransform>();
        rtHint.anchorMin = new Vector2(0f, 0f);
        rtHint.anchorMax = new Vector2(1f, 0f);
        rtHint.pivot = new Vector2(0.5f, 0f);
        rtHint.offsetMin = new Vector2(20f, 12f);
        rtHint.offsetMax = new Vector2(-20f, 38f);
    }

    private void BuatLencanaMataAngin(Transform parent, string huruf, Vector2 anchor, Vector2 offset, bool utara)
    {
        GameObject badge = BuatUIObject("Kompas_" + huruf, parent);
        RectTransform rt = badge.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = offset;
        rt.sizeDelta = new Vector2(28f, 28f);

        Image bg = badge.AddComponent<Image>();
        bg.sprite = _spriteKotakBulat;
        bg.type = Image.Type.Sliced;
        bg.color = utara ? new Color(0.68f, 0.18f, 0.14f, 0.94f) : new Color(0.10f, 0.13f, 0.18f, 0.88f);
        bg.raycastTarget = false;

        Text txt = BuatTeks(
            badge.transform,
            "Huruf",
            huruf,
            14,
            FontStyle.Bold,
            TextAnchor.MiddleCenter,
            utara ? new Color(1f, 0.95f, 0.82f, 1f) : new Color(0.88f, 0.92f, 0.96f, 0.95f)
        );
        SetStretchPenuh(txt.GetComponent<RectTransform>());
    }

    private void BuatItemLegenda(Transform parent, string teks, Color warnaSimbol, float posX)
    {
        GameObject item = BuatUIObject("Legenda_" + teks, parent);
        RectTransform rt = item.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(posX, 0f);
        rt.sizeDelta = new Vector2(150f, 26f);

        GameObject dot = BuatUIObject("Simbol", item.transform);
        RectTransform rtDot = dot.GetComponent<RectTransform>();
        rtDot.anchorMin = new Vector2(0f, 0.5f);
        rtDot.anchorMax = new Vector2(0f, 0.5f);
        rtDot.pivot = new Vector2(0f, 0.5f);
        rtDot.anchoredPosition = Vector2.zero;
        rtDot.sizeDelta = new Vector2(13f, 13f);

        Image imgDot = dot.AddComponent<Image>();
        imgDot.sprite = _spriteTitikBulat;
        imgDot.color = warnaSimbol;
        imgDot.raycastTarget = false;

        Text lbl = BuatTeks(
            item.transform,
            "Label",
            teks,
            12,
            FontStyle.Bold,
            TextAnchor.MiddleLeft,
            new Color(0.88f, 0.91f, 0.96f, 0.92f)
        );
        RectTransform rtLbl = lbl.GetComponent<RectTransform>();
        rtLbl.anchorMin = Vector2.zero;
        rtLbl.anchorMax = Vector2.one;
        rtLbl.offsetMin = new Vector2(19f, 0f);
        rtLbl.offsetMax = Vector2.zero;
    }

    private void SegarkanLabelLandmarkUI()
    {
        if (_rectAreaGambarPeta == null) return;

        for (int i = 0; i < _objekLabelLandmarkUI.Count; i++)
        {
            if (_objekLabelLandmarkUI[i] != null) Destroy(_objekLabelLandmarkUI[i]);
        }
        _objekLabelLandmarkUI.Clear();

        Vector2 ukuranPeta = _rectAreaGambarPeta.sizeDelta;

        for (int i = 0; i < _daftarLandmark.Count; i++)
        {
            InfoLandmarkPeta lm = _daftarLandmark[i];

            GameObject tagObj = BuatUIObject("TagLandmark_" + lm.nama, _rectAreaGambarPeta);
            RectTransform rt = tagObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0f);

            float px = Mathf.Clamp(lm.uv.x * ukuranPeta.x, 38f, ukuranPeta.x - 38f);
            float py = Mathf.Clamp(lm.uv.y * ukuranPeta.y + 8f, 14f, ukuranPeta.y - 28f);
            rt.anchoredPosition = new Vector2(px, py);
            float lebarTag = Mathf.Max(68f, lm.nama.Length * 7.8f + 16f);
            rt.sizeDelta = new Vector2(lebarTag, 20f);

            Image bg = tagObj.AddComponent<Image>();
            bg.sprite = _spriteKotakBulat;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.08f, 0.10f, 0.14f, 0.84f);
            bg.raycastTarget = false;

            Text txt = BuatTeks(
                tagObj.transform,
                "Teks",
                lm.nama,
                11,
                FontStyle.Bold,
                TextAnchor.MiddleCenter,
                Color.Lerp(lm.warna, Color.white, 0.35f)
            );
            SetStretchPenuh(txt.GetComponent<RectTransform>());

            // Pastikan panah pemain selalu dirender paling atas di atas label landmark
            _objekLabelLandmarkUI.Add(tagObj);
        }

        if (_rectKerucutPandang != null) _rectKerucutPandang.SetAsLastSibling();
        if (_rectIkonPemain != null) _rectIkonPemain.SetAsLastSibling();
    }

    private void PerbaruiAnimasiOverlay(float dt)
    {
        if (_panelRootOverlay == null || _overlayGroup == null) return;

        if (_petaTerbuka)
        {
            _alphaOverlay = Mathf.MoveTowards(_alphaOverlay, 1f, 8.5f * dt);
            _skalaOverlay = Mathf.Lerp(_skalaOverlay, 1f, 1f - Mathf.Exp(-16f * dt));
        }
        else if (_panelRootOverlay.activeSelf)
        {
            _alphaOverlay = Mathf.MoveTowards(_alphaOverlay, 0f, 9.5f * dt);
            _skalaOverlay = Mathf.Lerp(_skalaOverlay, 0.93f, 1f - Mathf.Exp(-16f * dt));
            if (_alphaOverlay <= 0.01f)
            {
                _alphaOverlay = 0f;
                _panelRootOverlay.SetActive(false);
            }
        }

        _overlayGroup.alpha = _alphaOverlay;
        if (_rectKartuPeta != null)
        {
            _rectKartuPeta.localScale = Vector3.one * _skalaOverlay;
        }
    }

    private void PerbaruiPosisiPemainDiOverlay()
    {
        if (_rectAreaGambarPeta == null || _rectIkonPemain == null) return;
        if (!AmbilStatusTransformPemain(out Vector2 uv, out float yaw)) return;

        Vector2 ukuran = _rectAreaGambarPeta.sizeDelta;
        Vector2 posPiksel = new Vector2(uv.x * ukuran.x, uv.y * ukuran.y);
        Quaternion rotasiUI = Quaternion.Euler(0f, 0f, -yaw);

        _rectIkonPemain.anchoredPosition = posPiksel;
        _rectIkonPemain.localRotation = rotasiUI;

        if (_rectKerucutPandang != null)
        {
            _rectKerucutPandang.anchoredPosition = posPiksel;
            _rectKerucutPandang.localRotation = rotasiUI;
        }

        if (_teksKoordinatSektor != null)
        {
            int kol = Mathf.Clamp(Mathf.FloorToInt(uv.x * 5f), 0, 4);
            int bar = Mathf.Clamp(Mathf.FloorToInt((1f - uv.y) * 5f), 0, 4);
            char hurufKolom = (char)('A' + kol);
            int angkaBaris = bar + 1;
            int derajatBulat = ((Mathf.RoundToInt(yaw) % 360) + 360) % 360;
            string namaArah = AmbilNamaMataAngin(derajatBulat);
            _teksKoordinatSektor.text = $"Sektor {hurufKolom}{angkaBaris}   •   {namaArah} ({derajatBulat}°)";
        }
    }

    public bool AmbilStatusTransformPemain(out Vector2 uvPemain, out float yawDerajat)
    {
        CariReferensiPemain();
        if (_playerTransform == null)
        {
            uvPemain = new Vector2(0.5f, 0.5f);
            yawDerajat = 0f;
            return false;
        }

        uvPemain = KonversiDuniaKeUV(_playerTransform.position);
        yawDerajat = _playerCamera != null
            ? _playerCamera.transform.eulerAngles.y
            : _playerTransform.eulerAngles.y;
        return true;
    }

    private static string AmbilNamaMataAngin(int derajat)
    {
        if (derajat >= 338 || derajat < 23) return "Utara";
        if (derajat < 68) return "Timur Laut";
        if (derajat < 113) return "Timur";
        if (derajat < 158) return "Tenggara";
        if (derajat < 203) return "Selatan";
        if (derajat < 248) return "Barat Daya";
        if (derajat < 293) return "Barat";
        return "Barat Laut";
    }

    private void CariReferensiPemain()
    {
        if (_playerHotbar == null)
        {
            _playerHotbar = PlayerHotbar.Instance != null
                ? PlayerHotbar.Instance
                : FindAnyObjectByType<PlayerHotbar>();
        }

        if (_playerTransform == null)
        {
            if (_playerHotbar != null)
            {
                _playerTransform = _playerHotbar.transform;
            }
            else
            {
                PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
                if (pm != null) _playerTransform = pm.transform;
            }
        }

        if (_playerCamera == null)
        {
            if (_playerTransform != null)
            {
                _playerCamera = _playerTransform.GetComponentInChildren<Camera>();
            }
            if (_playerCamera == null) _playerCamera = Camera.main;
        }
    }

    private bool PemainMemilikiItemPeta()
    {
        if (_playerHotbar != null)
        {
            for (int i = 0; i < PlayerHotbar.JumlahSlotTangan; i++)
            {
                PlayerHotbar.SlotTanganData slot = _playerHotbar.AmbilSlot(i);
                if (slot != null && !slot.IsKosong && slot.jenisItem == JenisItemTangan.Peta)
                {
                    return true;
                }
            }
        }

        if (PlayerInventorySystem.Instance != null &&
            PlayerInventorySystem.Instance.CariIndexTasBerdasarkanJenis(JenisItemTangan.Peta) >= 0)
        {
            return true;
        }

        return false;
    }

    private bool SedangMemegangPetaDiTangan()
    {
        if (_playerHotbar == null || _playerHotbar.SlotAktif == null) return false;
        return !_playerHotbar.SlotAktif.IsKosong && _playerHotbar.SlotAktif.jenisItem == JenisItemTangan.Peta;
    }

    private static bool BacaInputTombolPetaM()
    {
        bool tekan = Input.GetKeyDown(KeyCode.M);
#if ENABLE_INPUT_SYSTEM
        if (!tekan && Keyboard.current != null)
        {
            tekan = Keyboard.current.mKey.wasPressedThisFrame;
        }
#endif
        return tekan;
    }

    private static bool BacaInputKlikKanan()
    {
        bool klik = Input.GetMouseButtonDown(1);
#if ENABLE_INPUT_SYSTEM
        if (!klik && Mouse.current != null)
        {
            klik = Mouse.current.rightButton.wasPressedThisFrame;
        }
#endif
        return klik;
    }

    // =========================================================================
    // GENERATOR SPRITE PROSEDURAL UI PETA
    // =========================================================================

    private void SiapkanAsetSpriteUI()
    {
        _fontUtama = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_fontUtama == null)
        {
            _fontUtama = Font.CreateDynamicFontFromOSFont(new string[] { "Segoe UI", "Arial", "Tahoma" }, 16);
        }

        _spriteKotakBulat = BuatSpriteKotakBulat(64, 12f, false, 0f);
        _spriteBorderBulat = BuatSpriteKotakBulat(64, 12f, true, 2.8f);
        _spriteTitikBulat = BuatSpriteTitikBulat(32);
        _spritePanahPemain = BuatSpritePanahKompasPemain(64);
        _spriteKerucutPandang = BuatSpriteKerucutPandang(96);
    }

    private Sprite DaftarkanSpriteUI(Texture2D tex, Vector4 border)
    {
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        _teksturUiRuntime.Add(tex);

        Sprite sp = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            100f,
            0u,
            SpriteMeshType.FullRect,
            border
        );
        _spriteUiRuntime.Add(sp);
        return sp;
    }

    private Sprite BuatSpriteKotakBulat(int size, float radius, bool hanyaBorder, float tebal)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = size * 0.5f;
        Vector2 inner = new Vector2(half - radius - 1f, half - radius - 1f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(Mathf.Abs(x + 0.5f - half), Mathf.Abs(y + 0.5f - half));
                Vector2 q = p - inner;
                float dist = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
                float aLuar = Mathf.Clamp01(0.5f - dist);
                float a = aLuar;
                if (hanyaBorder)
                {
                    float aDalam = Mathf.Clamp01(0.5f - (dist + tebal));
                    a = Mathf.Clamp01(aLuar - aDalam);
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        float b = Mathf.Ceil(radius + 2f);
        return DaftarkanSpriteUI(tex, new Vector4(b, b, b, b));
    }

    private Sprite BuatSpriteTitikBulat(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float c = size * 0.5f;
        float r = c - 1.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
            }
        }
        return DaftarkanSpriteUI(tex, Vector4.zero);
    }

    private Sprite BuatSpritePanahKompasPemain(int size)
    {
        // Panah navigasi tajam menghadap +Y (Utara) dengan lekukan ekor chevron di bawah
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 puncak = new Vector2(size * 0.50f, size * 0.90f);
        Vector2 sayapKiri = new Vector2(size * 0.16f, size * 0.16f);
        Vector2 sayapKanan = new Vector2(size * 0.84f, size * 0.16f);
        Vector2 lekukTengah = new Vector2(size * 0.50f, size * 0.34f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                bool diSayapKiri = DiDalamSegitiga(p, puncak, sayapKiri, lekukTengah);
                bool diSayapKanan = DiDalamSegitiga(p, puncak, lekukTengah, sayapKanan);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, (diSayapKiri || diSayapKanan) ? 1f : 0f));
            }
        }
        return DaftarkanSpriteUI(tex, Vector4.zero);
    }

    private Sprite BuatSpriteKerucutPandang(int size)
    {
        // Sektor kerucut pandang lembut menghadap +Y
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 pusat = new Vector2(size * 0.5f, size * 0.5f);
        float rMaks = size * 0.48f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 v = new Vector2(x + 0.5f, y + 0.5f) - pusat;
                float r = v.magnitude;
                if (r < 2f || r > rMaks)
                {
                    tex.SetPixel(x, y, Color.clear);
                    continue;
                }

                float cosSudut = Vector2.Dot(v / r, Vector2.up); // cos(34 deg) ~ 0.829
                float fadeSudut = Mathf.SmoothStep(0.78f, 0.90f, cosSudut);
                float fadeJarak = 1f - Mathf.SmoothStep(0.15f, 1.0f, r / rMaks);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, fadeSudut * fadeJarak));
            }
        }
        return DaftarkanSpriteUI(tex, Vector4.zero);
    }

    private static bool DiDalamSegitiga(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
        float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
        float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
        bool neg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
        bool pos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
        return !(neg && pos);
    }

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

        Shadow sh = obj.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
        sh.effectDistance = new Vector2(1f, -1f);
        return txt;
    }
}

/// <summary>
/// Penggerak real-time untuk model 3D Peta di tangan kanan FPP (Tool3D_Peta):
/// - Memasang tekstur topografi WorldMapSystem pada bidang kertas 3D.
/// - Menggerakkan & memutar pin panah merah posisi pemain langsung di atas kertas peta 3D sesuai pergerakan pemain.
/// </summary>
public class HandheldMap3DUpdater : MonoBehaviour
{
    public Renderer rendererBidangPeta;
    public Transform pinPemain3D;
    public Vector2 ukuranBidangKertas = new Vector2(0.24f, 0.24f);
    public float tinggiPinDariKertas = -0.0025f;

    private Material _materialInstansiPeta;

    private void OnEnable()
    {
        SinkronkanTeksturDanPin();
    }

    private void LateUpdate()
    {
        SinkronkanTeksturDanPin();
    }

    private void SinkronkanTeksturDanPin()
    {
        WorldMapSystem sys = WorldMapSystem.Instance != null
            ? WorldMapSystem.Instance
            : WorldMapSystem.PastikanTersedia();
        if (sys == null) return;

        Texture2D tex = sys.TeksturPeta;
        if (rendererBidangPeta != null && tex != null)
        {
            if (_materialInstansiPeta == null)
            {
                _materialInstansiPeta = rendererBidangPeta.material;
            }
            if (_materialInstansiPeta != null)
            {
                if (_materialInstansiPeta.HasProperty("_BaseMap") && _materialInstansiPeta.GetTexture("_BaseMap") != tex)
                {
                    _materialInstansiPeta.SetTexture("_BaseMap", tex);
                }
                if (_materialInstansiPeta.HasProperty("_MainTex") && _materialInstansiPeta.GetTexture("_MainTex") != tex)
                {
                    _materialInstansiPeta.SetTexture("_MainTex", tex);
                }
            }
        }

        if (pinPemain3D != null && sys.AmbilStatusTransformPemain(out Vector2 uv, out float yaw))
        {
            float lx = (uv.x - 0.5f) * ukuranBidangKertas.x;
            float ly = (uv.y - 0.5f) * ukuranBidangKertas.y;
            pinPemain3D.localPosition = new Vector3(lx, ly, tinggiPinDariKertas);
            pinPemain3D.localRotation = Quaternion.Euler(0f, 0f, -yaw);
        }
    }

    private void OnDestroy()
    {
        if (_materialInstansiPeta != null)
        {
            Destroy(_materialInstansiPeta);
        }
    }
}
