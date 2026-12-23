using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public enum FaseWaktuHari
{
    Subuh = 0,
    Pagi = 1,
    Siang = 2,
    Sore = 3,
    Senja = 4,
    Malam = 5
}

/// <summary>
/// Sistem Siklus Waktu Dinamis (Subuh -> Pagi -> Siang -> Sore -> Senja -> Malam):
/// - Memulai setiap sesi permainan pada waktu Subuh (default 04:45).
/// - Menggerakkan rotasi Matahari (Directional Light), cahaya Bulan malam hari, kubah bintang malam,
///   warna &amp; ketebalan atmosfer Skybox Procedural (menggunakan salinan Material runtime agar aset asli aman),
///   pencahayaan Ambient Trilight (Sky, Equator, Ground), serta warna &amp; kerapatan kabut (Fog) secara mulus.
/// - Menyediakan data Jam, Menit, Hari, dan Fase Waktu secara real-time untuk ditampilkan di tengah-atas PlayerHUD.
/// </summary>
[DisallowMultipleComponent]
public class DayNightCycleSystem : MonoBehaviour
{
    public static DayNightCycleSystem Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    private const int VersiTuningDurasiTerbaru = 2;

    [Header("Konfigurasi Waktu & Durasi Siklus")]
    [Tooltip("Jam mulai di awal sesi permainan (4.75 = pukul 04:45 Subuh).")]
    [Range(0f, 23.99f)]
    [SerializeField] private float jamMulai = 4.75f;

    [Tooltip("Durasi nyata (detik) untuk 1 putaran penuh 24 jam Pagi -> Malam -> Pagi (1800 detik = 30 menit).")]
    [Min(30f)]
    [SerializeField] private float durasiSatuHariDetik = 1800f;
    [SerializeField, HideInInspector] private int _versiTuningDurasi = 0;

    [Tooltip("Jika aktif, waktu berhenti berjalan setelah mencapai larut malam (23:30). Jika nonaktif, siklus terus berputar 24 jam.")]
    [SerializeField] private bool berhentiDiLarutMalam = false;

    [Tooltip("Arah kompas terbit-terbenam matahari di dunia (derajat Y).")]
    [SerializeField] private float azimuthLintasanMatahari = 72f;

    [Header("Intensitas Cahaya Matahari & Bulan")]
    [SerializeField] private float intensitasMatahariMaks = 1.65f;
    [SerializeField] private float intensitasBulanMalam = 0.24f;
    [SerializeField] private bool tampilkanBintangMalam = true;

    private float _jamSaatIni = 4.75f;
    private int _hariKe = 1;

    private Light _cahayaMatahari;
    private Light _cahayaBulan;
    private PlayerMovement _playerMovement;
    private Camera _kameraUtama;

    private Material _materialSkyboxAsli;
    private Material _materialSkyboxRuntime;

    private GameObject _kubahBintangObj;
    private Material _materialBintang;
    private Mesh _meshBintang;

    private struct KeyframeAtmosfer
    {
        public float jam;
        public Color warnaMatahari;
        public float intensitasMatahari;
        public Color skyTint;
        public Color groundColor;
        public float atmosphereThickness;
        public float skyExposure;
        public Color ambientSky;
        public Color ambientEquator;
        public Color ambientGround;
        public Color fogColor;
        public float fogDensity;
    }

    // Tabel kurva transisi atmosfer 24 jam (dirancang khusus untuk URP + Skybox/Procedural)
    private static readonly KeyframeAtmosfer[] KurvaAtmosfer =
    {
        // 00:00 - Tengah Malam Gelap
        new KeyframeAtmosfer
        {
            jam = 0.0f,
            warnaMatahari = new Color(0.35f, 0.45f, 0.68f),
            intensitasMatahari = 0.0f,
            skyTint = new Color(0.06f, 0.09f, 0.18f),
            groundColor = new Color(0.03f, 0.04f, 0.06f),
            atmosphereThickness = 0.42f,
            skyExposure = 0.22f,
            ambientSky = new Color(0.11f, 0.16f, 0.28f),
            ambientEquator = new Color(0.07f, 0.10f, 0.17f),
            ambientGround = new Color(0.03f, 0.04f, 0.07f),
            fogColor = new Color(0.04f, 0.06f, 0.11f),
            fogDensity = 0.0052f
        },
        // 04:30 - Awal Subuh (Fajar Biru Keunguan & Semburat Jingga Tipis di Cakrawala)
        new KeyframeAtmosfer
        {
            jam = 4.5f,
            warnaMatahari = new Color(0.88f, 0.52f, 0.42f),
            intensitasMatahari = 0.18f,
            skyTint = new Color(0.20f, 0.24f, 0.42f),
            groundColor = new Color(0.10f, 0.10f, 0.14f),
            atmosphereThickness = 1.15f,
            skyExposure = 0.58f,
            ambientSky = new Color(0.25f, 0.28f, 0.46f),
            ambientEquator = new Color(0.24f, 0.19f, 0.24f),
            ambientGround = new Color(0.08f, 0.08f, 0.10f),
            fogColor = new Color(0.20f, 0.21f, 0.32f),
            fogDensity = 0.0055f
        },
        // 05:30 - Puncak Subuh / Matahari Mulai Menyembul (Keemasan Merah Muda Sejuk)
        new KeyframeAtmosfer
        {
            jam = 5.5f,
            warnaMatahari = new Color(1.00f, 0.60f, 0.36f),
            intensitasMatahari = 0.72f,
            skyTint = new Color(0.46f, 0.42f, 0.52f),
            groundColor = new Color(0.22f, 0.19f, 0.19f),
            atmosphereThickness = 1.52f,
            skyExposure = 0.92f,
            ambientSky = new Color(0.56f, 0.48f, 0.55f),
            ambientEquator = new Color(0.48f, 0.34f, 0.28f),
            ambientGround = new Color(0.15f, 0.13f, 0.12f),
            fogColor = new Color(0.52f, 0.42f, 0.39f),
            fogDensity = 0.0046f
        },
        // 07:30 - Pagi Cerah Hangat
        new KeyframeAtmosfer
        {
            jam = 7.5f,
            warnaMatahari = new Color(1.00f, 0.86f, 0.68f),
            intensitasMatahari = 1.28f,
            skyTint = new Color(0.44f, 0.62f, 0.86f),
            groundColor = new Color(0.32f, 0.33f, 0.31f),
            atmosphereThickness = 1.05f,
            skyExposure = 1.18f,
            ambientSky = new Color(0.58f, 0.72f, 0.90f),
            ambientEquator = new Color(0.46f, 0.50f, 0.48f),
            ambientGround = new Color(0.20f, 0.20f, 0.17f),
            fogColor = new Color(0.62f, 0.72f, 0.80f),
            fogDensity = 0.0032f
        },
        // 12:00 - Siang Terik
        new KeyframeAtmosfer
        {
            jam = 12.0f,
            warnaMatahari = new Color(1.00f, 0.97f, 0.90f),
            intensitasMatahari = 1.65f,
            skyTint = new Color(0.38f, 0.64f, 0.95f),
            groundColor = new Color(0.36f, 0.37f, 0.35f),
            atmosphereThickness = 0.88f,
            skyExposure = 1.32f,
            ambientSky = new Color(0.66f, 0.80f, 0.98f),
            ambientEquator = new Color(0.52f, 0.56f, 0.54f),
            ambientGround = new Color(0.24f, 0.23f, 0.20f),
            fogColor = new Color(0.68f, 0.79f, 0.88f),
            fogDensity = 0.0025f
        },
        // 15:45 - Sore Hangat
        new KeyframeAtmosfer
        {
            jam = 15.75f,
            warnaMatahari = new Color(1.00f, 0.82f, 0.56f),
            intensitasMatahari = 1.42f,
            skyTint = new Color(0.50f, 0.60f, 0.74f),
            groundColor = new Color(0.36f, 0.34f, 0.32f),
            atmosphereThickness = 1.22f,
            skyExposure = 1.25f,
            ambientSky = new Color(0.72f, 0.68f, 0.68f),
            ambientEquator = new Color(0.52f, 0.43f, 0.34f),
            ambientGround = new Color(0.21f, 0.18f, 0.15f),
            fogColor = new Color(0.74f, 0.65f, 0.52f),
            fogDensity = 0.0033f
        },
        // 17:40 - Senja / Sore Keemasan Jingga (Nuansa Khas Skybox_sore)
        new KeyframeAtmosfer
        {
            jam = 17.67f,
            warnaMatahari = new Color(1.00f, 0.55f, 0.26f),
            intensitasMatahari = 1.05f,
            skyTint = new Color(0.64f, 0.46f, 0.36f),
            groundColor = new Color(0.35f, 0.30f, 0.28f),
            atmosphereThickness = 1.68f,
            skyExposure = 1.18f,
            ambientSky = new Color(0.92f, 0.56f, 0.32f),
            ambientEquator = new Color(0.54f, 0.33f, 0.22f),
            ambientGround = new Color(0.17f, 0.13f, 0.11f),
            fogColor = new Color(0.76f, 0.49f, 0.32f),
            fogDensity = 0.0042f
        },
        // 18:35 - Magrib / Peralihan Senja ke Malam
        new KeyframeAtmosfer
        {
            jam = 18.58f,
            warnaMatahari = new Color(0.72f, 0.36f, 0.32f),
            intensitasMatahari = 0.12f,
            skyTint = new Color(0.16f, 0.18f, 0.34f),
            groundColor = new Color(0.08f, 0.08f, 0.12f),
            atmosphereThickness = 0.92f,
            skyExposure = 0.45f,
            ambientSky = new Color(0.20f, 0.22f, 0.38f),
            ambientEquator = new Color(0.18f, 0.14f, 0.20f),
            ambientGround = new Color(0.06f, 0.06f, 0.09f),
            fogColor = new Color(0.12f, 0.13f, 0.22f),
            fogDensity = 0.0048f
        },
        // 19:45 - Malam Penuh
        new KeyframeAtmosfer
        {
            jam = 19.75f,
            warnaMatahari = new Color(0.35f, 0.45f, 0.68f),
            intensitasMatahari = 0.0f,
            skyTint = new Color(0.06f, 0.09f, 0.18f),
            groundColor = new Color(0.03f, 0.04f, 0.06f),
            atmosphereThickness = 0.42f,
            skyExposure = 0.22f,
            ambientSky = new Color(0.11f, 0.16f, 0.28f),
            ambientEquator = new Color(0.07f, 0.10f, 0.17f),
            ambientGround = new Color(0.03f, 0.04f, 0.07f),
            fogColor = new Color(0.04f, 0.06f, 0.11f),
            fogDensity = 0.0052f
        }
    };

    public float JamSaatIni => _jamSaatIni;
    public int HariKe => _hariKe;
    public int JamBulat => Mathf.FloorToInt(_jamSaatIni) % 24;
    public int MenitBulat => Mathf.Clamp(Mathf.FloorToInt((_jamSaatIni - Mathf.Floor(_jamSaatIni)) * 60f), 0, 59);
    public float RasioHari01 => Mathf.Clamp01(_jamSaatIni / 24f);
    public FaseWaktuHari FaseSaatIni => TentukanFaseWaktu(_jamSaatIni);
    public bool AdalahMalamAtauSubuhGelap => _jamSaatIni >= 18.25f || _jamSaatIni < 5.35f;
    public bool IsLewatJamBatasMalam => _jamSaatIni >= 19.0f;

    public string TeksJam24 => $"{JamBulat:00}:{MenitBulat:00}";

    public string NamaFaseSaatIni
    {
        get
        {
            switch (FaseSaatIni)
            {
                case FaseWaktuHari.Subuh: return "SUBUH";
                case FaseWaktuHari.Pagi:  return "PAGI";
                case FaseWaktuHari.Siang: return "SIANG";
                case FaseWaktuHari.Sore:  return "SORE";
                case FaseWaktuHari.Senja: return "SENJA";
                default:                  return "MALAM";
            }
        }
    }

    public Color WarnaAksenFaseSaatIni
    {
        get
        {
            switch (FaseSaatIni)
            {
                case FaseWaktuHari.Subuh: return new Color(0.68f, 0.74f, 1.00f, 1f);
                case FaseWaktuHari.Pagi:  return new Color(1.00f, 0.86f, 0.42f, 1f);
                case FaseWaktuHari.Siang: return new Color(1.00f, 0.95f, 0.56f, 1f);
                case FaseWaktuHari.Sore:  return new Color(1.00f, 0.72f, 0.30f, 1f);
                case FaseWaktuHari.Senja: return new Color(1.00f, 0.48f, 0.24f, 1f);
                default:                  return new Color(0.46f, 0.72f, 0.98f, 1f);
            }
        }
    }

    public static DayNightCycleSystem PastikanTersedia()
    {
        if (Instance != null)
        {
            return Instance;
        }

        DayNightCycleSystem existing = FindAnyObjectByType<DayNightCycleSystem>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("DayNightCycle_System");
        Instance = go.AddComponent<DayNightCycleSystem>();
        return Instance;
    }

    private void OnValidate()
    {
        TerapkanMigrasiDurasiJikaPerlu();
    }

    private void TerapkanMigrasiDurasiJikaPerlu()
    {
        if (_versiTuningDurasi >= VersiTuningDurasiTerbaru)
            return;

        if (durasiSatuHariDetik <= 960f)
        {
            durasiSatuHariDetik = 1800f;
        }
        berhentiDiLarutMalam = false;
        _versiTuningDurasi = VersiTuningDurasiTerbaru;
    }

    private void Awake()
    {
        TerapkanMigrasiDurasiJikaPerlu();
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        _jamSaatIni = Mathf.Repeat(jamMulai, 24f);
        _hariKe = 1;
        SiapkanReferensiCahayaDanSkybox();
        SiapkanKubahBintangMalam();
        TerapkanVisualWaktu(_jamSaatIni);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        // Pulihkan referensi material Skybox asli agar aset proyek bersih
        if (_materialSkyboxAsli != null && RenderSettings.skybox == _materialSkyboxRuntime)
        {
            RenderSettings.skybox = _materialSkyboxAsli;
        }

        if (_materialSkyboxRuntime != null) Destroy(_materialSkyboxRuntime);
        if (_materialBintang != null) Destroy(_materialBintang);
        if (_meshBintang != null) Destroy(_meshBintang);
    }

    public void ResetSiklusKeSubuh()
    {
        TerapkanMigrasiDurasiJikaPerlu();
        _jamSaatIni = Mathf.Repeat(jamMulai, 24f);
        _hariKe = 1;
        SiapkanReferensiCahayaDanSkybox();
        SiapkanKubahBintangMalam();
        TerapkanVisualWaktu(_jamSaatIni);
    }

    /// <summary>
    /// Mengatur jam dan nomor hari secara langsung (dipakai oleh DayCycleEconomyManager untuk sistem hari 06:00 - 19:00).
    /// </summary>
    public void SetWaktuDanHari(float jamBaru, int hariBaru)
    {
        TerapkanMigrasiDurasiJikaPerlu();
        _jamSaatIni = Mathf.Repeat(jamBaru, 24f);
        _hariKe = Mathf.Max(1, hariBaru);
        SiapkanReferensiCahayaDanSkybox();
        SiapkanKubahBintangMalam();
        TerapkanVisualWaktu(_jamSaatIni);
    }

    private void Update()
    {
        if (GameMenuController.IsGameplayActive)
        {
            float lajuJamPerDetik = 24f / Mathf.Max(30f, durasiSatuHariDetik);
            float jamBerikutnya = _jamSaatIni + lajuJamPerDetik * Time.deltaTime;

            if (berhentiDiLarutMalam)
            {
                _jamSaatIni = Mathf.Min(23.5f, jamBerikutnya);
            }
            else if (jamBerikutnya >= 24f)
            {
                _jamSaatIni = jamBerikutnya - 24f;
                _hariKe++;
            }
            else
            {
                _jamSaatIni = jamBerikutnya;
            }
        }

        TerapkanVisualWaktu(_jamSaatIni);
        SinkronkanPosisiKubahBintang();
    }

    public static FaseWaktuHari TentukanFaseWaktu(float jam)
    {
        float h = Mathf.Repeat(jam, 24f);
        if (h >= 4.5f && h < 6.0f)   return FaseWaktuHari.Subuh;
        if (h >= 6.0f && h < 10.5f)  return FaseWaktuHari.Pagi;
        if (h >= 10.5f && h < 15.0f) return FaseWaktuHari.Siang;
        if (h >= 15.0f && h < 17.2f) return FaseWaktuHari.Sore;
        if (h >= 17.2f && h < 18.5f) return FaseWaktuHari.Senja;
        return FaseWaktuHari.Malam;
    }

    // =========================================================================
    // PENERAPAN PENCAHAYAAN MATAHARI, BULAN, SKYBOX, AMBIENT, & FOG
    // =========================================================================

    private void SiapkanReferensiCahayaDanSkybox()
    {
        // 1. Cari Directional Light utama (Matahari)
        if (_cahayaMatahari == null)
        {
            if (RenderSettings.sun != null)
            {
                _cahayaMatahari = RenderSettings.sun;
            }
            else
            {
                Light[] semuaLampu = FindObjectsByType<Light>();
                for (int i = 0; i < semuaLampu.Length; i++)
                {
                    if (semuaLampu[i] != null &&
                        semuaLampu[i].type == LightType.Directional &&
                        semuaLampu[i] != _cahayaBulan)
                    {
                        _cahayaMatahari = semuaLampu[i];
                        break;
                    }
                }
            }

            if (_cahayaMatahari != null && RenderSettings.sun == null)
            {
                RenderSettings.sun = _cahayaMatahari;
            }
        }

        // 2. Buat cahaya Bulan lembut khusus malam hari agar hutan tetap memiliki siluet jelas dari atas
        if (_cahayaBulan == null)
        {
            Transform existingMoon = transform.Find("DirectionalLight_BulanMalam");
            if (existingMoon != null)
            {
                _cahayaBulan = existingMoon.GetComponent<Light>();
            }
            if (_cahayaBulan == null)
            {
                GameObject moonObj = new GameObject("DirectionalLight_BulanMalam");
                moonObj.transform.SetParent(transform, false);
                moonObj.transform.rotation = Quaternion.Euler(46f, azimuthLintasanMatahari + 155f, 0f);
                _cahayaBulan = moonObj.AddComponent<Light>();
                _cahayaBulan.type = LightType.Directional;
                _cahayaBulan.color = new Color(0.50f, 0.66f, 0.94f, 1f);
                _cahayaBulan.intensity = 0f;
                _cahayaBulan.shadows = LightShadows.Soft;

                UniversalAdditionalLightData urpMoon = _cahayaBulan.GetUniversalAdditionalLightData();
                if (urpMoon != null)
                {
                    urpMoon.usePipelineSettings = true;
                }
            }
        }

        // 3. Kloning Material Skybox ke instansi runtime agar perubahan warna langit tidak mengotori file .mat di proyek
        if (_materialSkyboxRuntime == null && RenderSettings.skybox != null)
        {
            _materialSkyboxAsli = RenderSettings.skybox;
            _materialSkyboxRuntime = new Material(_materialSkyboxAsli)
            {
                name = _materialSkyboxAsli.name + "_RuntimeDayNight"
            };
            RenderSettings.skybox = _materialSkyboxRuntime;
        }

        if (_playerMovement == null)
        {
            _playerMovement = FindAnyObjectByType<PlayerMovement>();
        }
    }

    private void TerapkanVisualWaktu(float jam)
    {
        if (_cahayaMatahari == null || _materialSkyboxRuntime == null)
        {
            SiapkanReferensiCahayaDanSkybox();
        }

        KeyframeAtmosfer status = EvaluasiKurvaAtmosfer(jam);

        // 1. Hitung sudut elevasi Matahari: terbit pukul 05:30 (0°), puncak pukul 12:00 (+82°), terbenam pukul 18:15 (0°)
        //    Gunakan pemetaan sinusoidal kontinu sepanjang 24 jam agar pergerakan bayangan selalu mulus
        float sudutFaseRad = ((jam - 5.75f) / 24f) * Mathf.PI * 2f;
        float elevasiMatahari = Mathf.Sin(sudutFaseRad) * 78f;
        // Geser azimuth dari Timur saat pagi ke Barat saat sore
        float progresSiang = Mathf.Clamp01((jam - 4.5f) / 14.5f);
        float yawMatahari = azimuthLintasanMatahari + Mathf.Lerp(-18f, 18f, progresSiang);

        // Gunakan putaran 0..360 penuh: (jam 05:45 = 0°, jam 12:00 = 90°, jam 18:15 = 180°, jam 00:00 = 270°)
        float sudutLintasanPenuh = ((jam - 5.75f) / 24f) * 360f;
        if (_cahayaMatahari != null)
        {
            _cahayaMatahari.transform.rotation = Quaternion.Euler(sudutLintasanPenuh, azimuthLintasanMatahari, 0f);
            float skalaPuncak = intensitasMatahariMaks / 1.65f;
            float targetIntensitas = status.intensitasMatahari * skalaPuncak;

            // Pastikan matahari tidak menyinari permukaan tanah dari bawah saat sudah tenggelam di bawah cakrawala
            if (elevasiMatahari < -3.5f)
            {
                targetIntensitas = 0f;
            }
            else if (elevasiMatahari < 2.0f)
            {
                targetIntensitas *= Mathf.InverseLerp(-3.5f, 2.0f, elevasiMatahari);
            }

            _cahayaMatahari.color = status.warnaMatahari;
            _cahayaMatahari.intensity = targetIntensitas;
            _cahayaMatahari.shadows = targetIntensitas > 0.04f ? LightShadows.Soft : LightShadows.None;
        }

        // 2. Cahaya Bulan malam hari (aktif lembut saat matahari tenggelam agar siluet hutan & bangunan tetap terbaca)
        if (_cahayaBulan != null)
        {
            float faktorMalam = 1f - Mathf.Clamp01(Mathf.InverseLerp(-6f, 4f, elevasiMatahari));
            float intBulan = intensitasBulanMalam * faktorMalam;
            _cahayaBulan.enabled = intBulan > 0.005f;
            _cahayaBulan.intensity = intBulan;
            _cahayaBulan.transform.rotation = Quaternion.Euler(46f, yawMatahari + 155f, 0f);
        }

        // 3. Perbarui properti Skybox Procedural
        if (_materialSkyboxRuntime != null)
        {
            if (_materialSkyboxRuntime.HasProperty("_SkyTint"))
                _materialSkyboxRuntime.SetColor("_SkyTint", status.skyTint);
            if (_materialSkyboxRuntime.HasProperty("_GroundColor"))
                _materialSkyboxRuntime.SetColor("_GroundColor", status.groundColor);
            if (_materialSkyboxRuntime.HasProperty("_AtmosphereThickness"))
                _materialSkyboxRuntime.SetFloat("_AtmosphereThickness", status.atmosphereThickness);
            if (_materialSkyboxRuntime.HasProperty("_Exposure"))
                _materialSkyboxRuntime.SetFloat("_Exposure", status.skyExposure);
            if (_materialSkyboxRuntime.HasProperty("_SunSize"))
            {
                // Matahari sedikit tampak lebih besar & dramatis di cakrawala Subuh dan Senja
                float faktorCakrawala = 1f - Mathf.Clamp01(Mathf.Abs(elevasiMatahari) / 28f);
                _materialSkyboxRuntime.SetFloat("_SunSize", Mathf.Lerp(0.038f, 0.056f, faktorCakrawala));
            }
        }

        // 4. Pencahayaan Ambient Trilight
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = status.ambientSky;
        RenderSettings.ambientEquatorColor = status.ambientEquator;
        RenderSettings.ambientGroundColor = status.ambientGround;
        RenderSettings.reflectionIntensity = Mathf.Lerp(0.35f, 1.0f, Mathf.Clamp01(status.skyExposure / 1.1f));

        // 5. Kabut atmosferik (hormati efek fog bawah air milik PlayerMovement bila kepala sedang menyelam)
        bool sedangDiBawahAir = _playerMovement != null && _playerMovement.IsHeadUnderwater;
        if (!sedangDiBawahAir)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = status.fogColor;
            RenderSettings.fogDensity = status.fogDensity;
        }

        // 6. Transparansi kubah bintang malam
        if (_kubahBintangObj != null && _materialBintang != null)
        {
            float alphaBintang = tampilkanBintangMalam
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, -10f, elevasiMatahari))
                : 0f;

            bool aktifkanBintang = alphaBintang > 0.01f;
            if (_kubahBintangObj.activeSelf != aktifkanBintang)
            {
                _kubahBintangObj.SetActive(aktifkanBintang);
            }

            if (aktifkanBintang)
            {
                float kelipHalus = 0.88f + 0.12f * Mathf.Sin(Time.time * 1.9f);
                Color cBintang = new Color(0.90f, 0.95f, 1.0f, alphaBintang * 0.88f * kelipHalus);
                if (_materialBintang.HasProperty("_BaseColor")) _materialBintang.SetColor("_BaseColor", cBintang);
                if (_materialBintang.HasProperty("_Color")) _materialBintang.SetColor("_Color", cBintang);
            }
        }
    }

    private static KeyframeAtmosfer EvaluasiKurvaAtmosfer(float jam)
    {
        float h = Mathf.Repeat(jam, 24f);
        int jumlah = KurvaAtmosfer.Length;

        KeyframeAtmosfer sebelum = KurvaAtmosfer[jumlah - 1];
        KeyframeAtmosfer sesudah = KurvaAtmosfer[0];
        float jamSebelum = sebelum.jam - 24f;
        float jamSesudah = sesudah.jam;

        for (int i = 0; i < jumlah; i++)
        {
            if (h < KurvaAtmosfer[i].jam)
            {
                sesudah = KurvaAtmosfer[i];
                jamSesudah = sesudah.jam;
                if (i == 0)
                {
                    sebelum = KurvaAtmosfer[jumlah - 1];
                    jamSebelum = sebelum.jam - 24f;
                }
                else
                {
                    sebelum = KurvaAtmosfer[i - 1];
                    jamSebelum = sebelum.jam;
                }
                break;
            }

            if (i == jumlah - 1)
            {
                sebelum = KurvaAtmosfer[i];
                jamSebelum = sebelum.jam;
                sesudah = KurvaAtmosfer[0];
                jamSesudah = sesudah.jam + 24f;
            }
        }

        float rentang = Mathf.Max(0.001f, jamSesudah - jamSebelum);
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((h - jamSebelum) / rentang));

        return new KeyframeAtmosfer
        {
            jam = h,
            warnaMatahari = Color.Lerp(sebelum.warnaMatahari, sesudah.warnaMatahari, t),
            intensitasMatahari = Mathf.Lerp(sebelum.intensitasMatahari, sesudah.intensitasMatahari, t),
            skyTint = Color.Lerp(sebelum.skyTint, sesudah.skyTint, t),
            groundColor = Color.Lerp(sebelum.groundColor, sesudah.groundColor, t),
            atmosphereThickness = Mathf.Lerp(sebelum.atmosphereThickness, sesudah.atmosphereThickness, t),
            skyExposure = Mathf.Lerp(sebelum.skyExposure, sesudah.skyExposure, t),
            ambientSky = Color.Lerp(sebelum.ambientSky, sesudah.ambientSky, t),
            ambientEquator = Color.Lerp(sebelum.ambientEquator, sesudah.ambientEquator, t),
            ambientGround = Color.Lerp(sebelum.ambientGround, sesudah.ambientGround, t),
            fogColor = Color.Lerp(sebelum.fogColor, sesudah.fogColor, t),
            fogDensity = Mathf.Lerp(sebelum.fogDensity, sesudah.fogDensity, t)
        };
    }

    // =========================================================================
    // KUBAH BINTANG PROSEDURAL RINGAN SAAT MALAM & AWAL SUBUH
    // =========================================================================

    private void SiapkanKubahBintangMalam()
    {
        if (_kubahBintangObj != null) return;

        _kubahBintangObj = new GameObject("KubahBintangMalam");
        _kubahBintangObj.transform.SetParent(transform, false);

        MeshFilter mf = _kubahBintangObj.AddComponent<MeshFilter>();
        MeshRenderer mr = _kubahBintangObj.AddComponent<MeshRenderer>();

        _meshBintang = BuatMeshKubahBintang(220, 780f);
        mf.sharedMesh = _meshBintang;

        // Prioritaskan Sprites/Default agar kubah bintang di kejauhan (780m) tidak tertelan kabut (Fog Mode Off)
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");

        _materialBintang = new Material(sh) { name = "Mat_BintangMalamRuntime" };
        if (_materialBintang.HasProperty("_Surface"))
        {
            _materialBintang.SetFloat("_Surface", 1f);
            _materialBintang.SetFloat("_Blend", 0f);
            _materialBintang.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _materialBintang.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _materialBintang.SetFloat("_ZWrite", 0f);
            _materialBintang.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _materialBintang.renderQueue = (int)RenderQueue.Transparent;
        }

        mr.sharedMaterial = _materialBintang;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private void SinkronkanPosisiKubahBintang()
    {
        if (_kubahBintangObj == null || !_kubahBintangObj.activeSelf) return;

        if (_kameraUtama == null)
        {
            _kameraUtama = Camera.main;
            if (_kameraUtama == null && _playerMovement != null)
            {
                _kameraUtama = _playerMovement.GetComponentInChildren<Camera>();
            }
        }

        if (_kameraUtama != null)
        {
            _kubahBintangObj.transform.position = _kameraUtama.transform.position;
            // Rotasi langit bintang sangat perlahan mengikuti perputaran bumi
            _kubahBintangObj.transform.rotation = Quaternion.Euler(0f, (_jamSaatIni / 24f) * 45f, 0f);
        }
    }

    private static Mesh BuatMeshKubahBintang(int jumlahBintang, float radiusKubah)
    {
        System.Random rng = new System.Random(20261214);
        List<Vector3> verts = new List<Vector3>(jumlahBintang * 4);
        List<int> tris = new List<int>(jumlahBintang * 6);

        for (int i = 0; i < jumlahBintang; i++)
        {
            float theta = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            // Sebar bintang di belahan langit atas (elevasi 8° hingga 88°)
            float sinPhi = Mathf.Lerp(0.14f, 0.998f, (float)rng.NextDouble());
            float cosPhi = Mathf.Sqrt(Mathf.Max(0f, 1f - sinPhi * sinPhi));

            Vector3 arah = new Vector3(Mathf.Cos(theta) * cosPhi, sinPhi, Mathf.Sin(theta) * cosPhi).normalized;
            Vector3 pusat = arah * radiusKubah;

            Vector3 kanan = Vector3.Cross(Vector3.up, arah);
            if (kanan.sqrMagnitude < 0.001f) kanan = Vector3.right;
            kanan.Normalize();
            Vector3 atas = Vector3.Cross(arah, kanan).normalized;

            float ukuran = Mathf.Lerp(2.2f, 5.4f, (float)(rng.NextDouble() * rng.NextDouble())) * 0.5f;
            Vector3 dx = kanan * ukuran;
            Vector3 dy = atas * ukuran;

            int v0 = verts.Count;
            // Quad berlian menghadap ke pusat kubah (-arah)
            verts.Add(pusat + dy);
            verts.Add(pusat + dx);
            verts.Add(pusat - dy);
            verts.Add(pusat - dx);

            tris.Add(v0); tris.Add(v0 + 1); tris.Add(v0 + 2);
            tris.Add(v0); tris.Add(v0 + 2); tris.Add(v0 + 3);
        }

        Mesh m = new Mesh { name = "Mesh_KubahBintangMalam" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.bounds = new Bounds(Vector3.zero, Vector3.one * (radiusKubah * 2.5f));
        return m;
    }
}
