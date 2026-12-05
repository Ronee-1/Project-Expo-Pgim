using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Komponen runtime untuk objek pohon yang dapat TERBAKAR dan DIPADAMKAN.
/// - Padamkan(kekuatan)   : mengurangi healthApi (misal dari semprotan APAR / air) hingga padam.
/// - Nyalakan()           : menyalakan (ulang) api pada pohon.
/// - PadamkanSeketika()   : langsung memadamkan api.
/// Semua pohon aktif terdaftar di <see cref="SemuaPohon"/> sehingga sistem lain
/// (misal PlayerStats untuk oksigen / panas) dapat membaca intensitas api & asapnya.
/// </summary>
[DisallowMultipleComponent]
public class FlammableTree : MonoBehaviour
{
    private static readonly List<FlammableTree> semuaPohon = new List<FlammableTree>();

    /// <summary>Total pohon/titik api yang berhasil dipadamkan pada sesi permainan saat ini.</summary>
    public static int JumlahApiDipadamkan { get; private set; }

    /// <summary>Dipanggil secara global setiap kali ada api yang berhasil dipadamkan (mengirim total baru & objek pohonnya).</summary>
    public static event Action<int, FlammableTree> OnApiDipadamkanGlobal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDaftarStatis()
    {
        semuaPohon.Clear();
        JumlahApiDipadamkan = 0;
        OnApiDipadamkanGlobal = null;
    }

    public static void ResetCounterApiDipadamkan()
    {
        JumlahApiDipadamkan = 0;
    }

    /// <summary>Menghitung berapa banyak pohon di scene yang saat ini masih menyala terbakar.</summary>
    public static int HitungApiPohonAktif()
    {
        int aktif = 0;
        for (int i = 0; i < semuaPohon.Count; i++)
        {
            FlammableTree p = semuaPohon[i];
            if (p == null || !p.sedangTerbakar) continue;
            if (p.gameObject.name.IndexOf("Campfire", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            aktif++;
        }
        return aktif;
    }

    /// <summary>Daftar semua FlammableTree yang sedang aktif di scene.</summary>
    public static IReadOnlyList<FlammableTree> SemuaPohon => semuaPohon;

    [Header("Status & Referensi Kebakaran")]
    [Tooltip("Darah api saat ini. Saat mencapai 0, api padam.")]
    public float healthApi = 100f;

    [Tooltip("Centang = pohon sedang terbakar. Hapus centang = pohon dalam kondisi padam / tidak terbakar saat mulai.")]
    public bool sedangTerbakar = true;

    public ParticleSystem efekApi;
    public ParticleSystem efekAsap;
    public Light cahayaApi;

    [Header("Properti Terbakar / Padam")]
    [Tooltip("Darah api maksimum (nilai saat api dinyalakan).")]
    [SerializeField] private float healthApiMaksimum = 100f;

    [Tooltip("Izinkan pohon dinyalakan ulang setelah padam.")]
    public bool bisaDinyalakanUlang = true;

    [Tooltip("Api tumbuh kembali sebanyak ini per detik bila tidak disemprot lagi (0 = tidak tumbuh kembali).")]
    [SerializeField] private float pemulihanApiPerDetik = 4f;

    [Tooltip("Jeda (detik) setelah semprotan terakhir sebelum api mulai tumbuh kembali.")]
    [SerializeField] private float jedaPemulihanApi = 2f;

    [Header("Pengaturan Visual Gosong & Pemadaman")]
    [Tooltip("Waktu (detik) hingga warna seluruh bagian pohon berubah menjadi arang hitam pekat.")]
    [SerializeField] private float durasiMenghitam = 25f;

    [Tooltip("Waktu (detik) untuk mengecilkan dan menghentikan kepulan asap secara halus setelah api padam.")]
    [SerializeField] private float durasiRedupAsap = 3.5f;

    /// <summary>Dipanggil saat pohon mulai terbakar (Nyalakan).</summary>
    public event Action<FlammableTree> OnTerbakar;

    /// <summary>Dipanggil saat api pada pohon padam.</summary>
    public event Action<FlammableTree> OnPadam;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private struct SlotMaterialPohon
    {
        public Material materialInstance;
        public bool punyaBaseColor;
        public bool punyaColor;
        public Color warnaAwalBase;
        public Color warnaAwalLegacy;
    }

    private readonly List<SlotMaterialPohon> daftarMaterialPohon = new List<SlotMaterialPohon>();

    private float maxHealthApi = 100f;
    private float progresGosong;
    private bool sudahPadam;
    private float faktorAsapSisa = 1f;
    private float waktuTerakhirDisemprot = -999f;

    private float rateEmisiApiAwal = 85f;
    private float rateEmisiAsapAwal = 62f;
    private ParticleSystem.MinMaxCurve startSizeAsapAwal = new ParticleSystem.MinMaxCurve(2.5f);
    private float intensitasCahayaAwal = 6f;

    // ------------------------------------------------------------------
    // Properti publik (read-only)
    // ------------------------------------------------------------------

    /// <summary>True bila pohon sedang terbakar.</summary>
    public bool IsTerbakar => sedangTerbakar;

    /// <summary>True bila api pada pohon sudah padam.</summary>
    public bool IsPadam => !sedangTerbakar;

    public float HealthApiMaksimum => maxHealthApi;

    /// <summary>Intensitas api 0..1 (0 = padam, 1 = api penuh).</summary>
    public float IntensitasApi => sedangTerbakar ? Mathf.Clamp01(healthApi / maxHealthApi) : 0f;

    /// <summary>Intensitas asap 0..1 (masih tersisa sebentar setelah api padam).</summary>
    public float IntensitasAsap
    {
        get
        {
            if (sedangTerbakar) return 1f;
            return sudahPadam ? Mathf.Clamp01(faktorAsapSisa) : 0f;
        }
    }

    private void Awake()
    {
        maxHealthApi = Mathf.Max(1f, healthApiMaksimum);
        healthApi = Mathf.Clamp(healthApi, 0f, maxHealthApi);

        // Cari otomatis referensi child jika belum terhubung di Inspector
        if (efekApi == null)
        {
            Transform apiTransform = transform.Find("Api_Pohon");
            if (apiTransform != null) efekApi = apiTransform.GetComponent<ParticleSystem>();
        }

        if (efekAsap == null)
        {
            Transform asapTransform = transform.Find("Asap_Pohon");
            if (asapTransform != null) efekAsap = asapTransform.GetComponent<ParticleSystem>();
        }

        if (cahayaApi == null)
        {
            Transform cahayaTransform = transform.Find("Cahaya_Pohon");
            cahayaApi = cahayaTransform != null
                ? cahayaTransform.GetComponent<Light>()
                : GetComponentInChildren<Light>();
        }

        SimpanNilaiAwalEfek();
        SiapkanMaterialMeshRenderer();
    }

    private void OnEnable()
    {
        if (!semuaPohon.Contains(this)) semuaPohon.Add(this);
    }

    private void OnDisable()
    {
        semuaPohon.Remove(this);
    }

    private void Start()
    {
        if (!sedangTerbakar || healthApi <= 0f)
        {
            // Pohon dimulai dalam kondisi tidak terbakar: matikan semua efek tanpa sisa asap
            MatikanEfekSeketika();
        }
        else
        {
            TerapkanIntensitasApi();
        }
    }

    private void Update()
    {
        if (sedangTerbakar)
        {
            // Cek jika healthApi habis (misal diubah lewat skrip lain atau Inspector)
            if (healthApi <= 0f)
            {
                PicuStatusPadam();
                return;
            }

            // Api tumbuh kembali bila tidak disemprot lagi
            if (pemulihanApiPerDetik > 0f &&
                healthApi < maxHealthApi &&
                Time.time - waktuTerakhirDisemprot >= jedaPemulihanApi)
            {
                healthApi = Mathf.Min(maxHealthApi, healthApi + pemulihanApiPerDetik * Time.deltaTime);
                TerapkanIntensitasApi();
            }

            // Gelapkan warna seluruh MeshRenderer pohon menuju hitam arang secara bertahap
            if (progresGosong < 1f)
            {
                float lajuGosong = durasiMenghitam > 0.01f ? (Time.deltaTime / durasiMenghitam) : 1f;
                progresGosong = Mathf.MoveTowards(progresGosong, 1f, lajuGosong);
                PerbaruiWarnaArang(progresGosong);
            }
        }
        else if (sudahPadam && faktorAsapSisa > 0f)
        {
            // Kecilkan efekAsap secara halus setelah api padam
            float lajuRedup = durasiRedupAsap > 0.01f ? (Time.deltaTime / durasiRedupAsap) : 1f;
            faktorAsapSisa = Mathf.MoveTowards(faktorAsapSisa, 0f, lajuRedup);
            PerbaruiRedupAsap(faktorAsapSisa);
        }
    }

    /// <summary>
    /// Mengikat ulang referensi efek partikel & cahaya (berguna saat pohon di-spawn secara runtime)
    /// serta menyetel status awal terbakar / padam.
    /// </summary>
    public void KonfigurasiEfek(ParticleSystem api, ParticleSystem asap, Light cahaya, bool mulaiTerbakar)
    {
        efekApi = api;
        efekAsap = asap;
        cahayaApi = cahaya;

        maxHealthApi = Mathf.Max(1f, healthApiMaksimum);
        SimpanNilaiAwalEfek();
        SiapkanMaterialMeshRenderer();

        if (mulaiTerbakar)
        {
            healthApi = maxHealthApi;
            sedangTerbakar = true;
            sudahPadam = false;
            faktorAsapSisa = 1f;
            TerapkanIntensitasApi();
            PerbaruiRedupAsap(1f);
            if (efekApi != null && !efekApi.isPlaying) efekApi.Play(true);
            if (efekAsap != null && !efekAsap.isPlaying) efekAsap.Play(true);
            if (cahayaApi != null) cahayaApi.enabled = true;
        }
        else
        {
            MatikanEfekSeketika();
        }
    }

    // ------------------------------------------------------------------
    // API publik: TERBAKAR / PADAM
    // ------------------------------------------------------------------

    /// <summary>
    /// Mengurangi darah api (healthApi) saat disemprot APAR/air serta mengecilkan
    /// emisi partikel api secara proporsional hingga benar-benar padam.
    /// </summary>
    /// <param name="kekuatanSemprot">Jumlah pengurangan healthApi (misal damage per detik * Time.deltaTime).</param>
    public void Padamkan(float kekuatanSemprot)
    {
        if (!sedangTerbakar || kekuatanSemprot <= 0f) return;

        waktuTerakhirDisemprot = Time.time;
        healthApi = Mathf.Max(0f, healthApi - kekuatanSemprot);
        TerapkanIntensitasApi();

        if (healthApi <= 0f)
        {
            PicuStatusPadam();
        }
    }

    /// <summary>Langsung memadamkan api pada pohon.</summary>
    public void PadamkanSeketika()
    {
        if (!sedangTerbakar) return;
        Padamkan(healthApi + 1f);
    }

    /// <summary>
    /// Menyalakan (ulang) api pada pohon. Mengembalikan true bila berhasil dinyalakan.
    /// </summary>
    public bool Nyalakan()
    {
        if (sedangTerbakar) return false;
        if (!bisaDinyalakanUlang && progresGosong > 0f) return false;

        healthApi = maxHealthApi;
        sedangTerbakar = true;
        sudahPadam = false;
        faktorAsapSisa = 1f;
        waktuTerakhirDisemprot = -999f;

        if (efekApi != null)
        {
            ParticleSystem.EmissionModule emisiApi = efekApi.emission;
            emisiApi.enabled = true;
            emisiApi.rateOverTime = rateEmisiApiAwal;
            efekApi.Play(true);
        }

        if (efekAsap != null)
        {
            PerbaruiRedupAsap(1f);
            efekAsap.Play(true);
        }

        if (cahayaApi != null)
        {
            cahayaApi.enabled = true;
            cahayaApi.intensity = intensitasCahayaAwal;
        }

        OnTerbakar?.Invoke(this);
        return true;
    }

    [ContextMenu("Pohon Terbakar/Nyalakan Api")]
    private void ContextNyalakan()
    {
        if (Application.isPlaying)
        {
            Nyalakan();
        }
        else
        {
            sedangTerbakar = true;
            healthApi = Mathf.Max(1f, healthApiMaksimum);
        }
    }

    [ContextMenu("Pohon Terbakar/Padamkan Api")]
    private void ContextPadamkan()
    {
        if (Application.isPlaying)
        {
            PadamkanSeketika();
        }
        else
        {
            sedangTerbakar = false;
        }
    }

    // ------------------------------------------------------------------
    // Internal
    // ------------------------------------------------------------------

    private void TerapkanIntensitasApi()
    {
        float rasioSisaApi = Mathf.Clamp01(healthApi / maxHealthApi);

        // Kecilkan emission.rateOverTime partikel api secara proporsional dengan sisa healthApi
        if (efekApi != null)
        {
            ParticleSystem.EmissionModule emisiApi = efekApi.emission;
            emisiApi.rateOverTime = rateEmisiApiAwal * rasioSisaApi;
        }

        // Redupkan juga intensitas cahaya api secara proporsional agar transisi tampak alami
        if (cahayaApi != null)
        {
            cahayaApi.intensity = intensitasCahayaAwal * rasioSisaApi;
        }
    }

    private void PicuStatusPadam()
    {
        bool sebelumnyaTerbakar = sedangTerbakar;

        healthApi = 0f;
        sedangTerbakar = false;
        sudahPadam = true;

        if (efekApi != null)
        {
            ParticleSystem.EmissionModule emisiApi = efekApi.emission;
            emisiApi.rateOverTime = 0f;
            efekApi.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (cahayaApi != null)
        {
            cahayaApi.intensity = 0f;
            cahayaApi.enabled = false;
        }

        if (sebelumnyaTerbakar)
        {
            JumlahApiDipadamkan++;
            OnPadam?.Invoke(this);
            OnApiDipadamkanGlobal?.Invoke(JumlahApiDipadamkan, this);
        }
    }

    private void MatikanEfekSeketika()
    {
        healthApi = 0f;
        sedangTerbakar = false;
        sudahPadam = true;
        faktorAsapSisa = 0f;

        if (efekApi != null)
        {
            ParticleSystem.EmissionModule emisiApi = efekApi.emission;
            emisiApi.rateOverTime = 0f;
            efekApi.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        if (efekAsap != null)
        {
            ParticleSystem.EmissionModule emisiAsap = efekAsap.emission;
            emisiAsap.rateOverTime = 0f;
            efekAsap.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        if (cahayaApi != null)
        {
            cahayaApi.intensity = 0f;
            cahayaApi.enabled = false;
        }
    }

    private void SimpanNilaiAwalEfek()
    {
        if (efekApi != null)
        {
            rateEmisiApiAwal = efekApi.emission.rateOverTimeMultiplier;
            if (rateEmisiApiAwal <= 0f) rateEmisiApiAwal = 70f;
        }

        if (efekAsap != null)
        {
            rateEmisiAsapAwal = efekAsap.emission.rateOverTimeMultiplier;
            if (rateEmisiAsapAwal <= 0f) rateEmisiAsapAwal = 22f;
            startSizeAsapAwal = efekAsap.main.startSize;
        }

        if (cahayaApi != null)
        {
            intensitasCahayaAwal = cahayaApi.intensity;
            if (intensitasCahayaAwal <= 0f) intensitasCahayaAwal = 5f;
        }
    }

    private void SiapkanMaterialMeshRenderer()
    {
        daftarMaterialPohon.Clear();
        MeshRenderer[] semuaMeshRenderer = GetComponentsInChildren<MeshRenderer>();

        for (int i = 0; i < semuaMeshRenderer.Length; i++)
        {
            Material[] materialArray = semuaMeshRenderer[i].materials;
            for (int j = 0; j < materialArray.Length; j++)
            {
                Material mat = materialArray[j];
                if (mat == null) continue;

                bool adaBase = mat.HasProperty(BaseColorId);
                bool adaColor = mat.HasProperty(ColorId);
                if (!adaBase && !adaColor) continue;

                daftarMaterialPohon.Add(new SlotMaterialPohon
                {
                    materialInstance = mat,
                    punyaBaseColor = adaBase,
                    punyaColor = adaColor,
                    warnaAwalBase = adaBase ? mat.GetColor(BaseColorId) : Color.white,
                    warnaAwalLegacy = adaColor ? mat.GetColor(ColorId) : Color.white
                });
            }
        }
    }

    private void PerbaruiWarnaArang(float t)
    {
        for (int i = 0; i < daftarMaterialPohon.Count; i++)
        {
            SlotMaterialPohon slot = daftarMaterialPohon[i];
            if (slot.materialInstance == null) continue;

            if (slot.punyaBaseColor)
            {
                Color targetHitam = new Color(0f, 0f, 0f, slot.warnaAwalBase.a);
                slot.materialInstance.SetColor(BaseColorId, Color.Lerp(slot.warnaAwalBase, targetHitam, t));
            }

            if (slot.punyaColor)
            {
                Color targetHitam = new Color(0f, 0f, 0f, slot.warnaAwalLegacy.a);
                slot.materialInstance.SetColor(ColorId, Color.Lerp(slot.warnaAwalLegacy, targetHitam, t));
            }
        }
    }

    private void PerbaruiRedupAsap(float faktor)
    {
        if (efekAsap == null) return;

        ParticleSystem.EmissionModule emisiAsap = efekAsap.emission;
        emisiAsap.rateOverTime = rateEmisiAsapAwal * faktor;

        ParticleSystem.MainModule mainAsap = efekAsap.main;
        float skalaUkuran = Mathf.Lerp(0.25f, 1f, faktor);
        ParticleSystem.MinMaxCurve kurvaUkuran = startSizeAsapAwal;
        if (kurvaUkuran.mode == ParticleSystemCurveMode.TwoConstants)
        {
            kurvaUkuran.constantMin = startSizeAsapAwal.constantMin * skalaUkuran;
            kurvaUkuran.constantMax = startSizeAsapAwal.constantMax * skalaUkuran;
        }
        else if (kurvaUkuran.mode == ParticleSystemCurveMode.Constant)
        {
            kurvaUkuran.constant = startSizeAsapAwal.constant * skalaUkuran;
        }
        else
        {
            kurvaUkuran.curveMultiplier = startSizeAsapAwal.curveMultiplier * skalaUkuran;
        }
        mainAsap.startSize = kurvaUkuran;

        if (faktor <= 0.001f)
        {
            emisiAsap.rateOverTime = 0f;
            efekAsap.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void OnDestroy()
    {
        // Bersihkan instance material runtime agar tidak menimbulkan kebocoran memori
        for (int i = 0; i < daftarMaterialPohon.Count; i++)
        {
            if (daftarMaterialPohon[i].materialInstance != null)
            {
                Destroy(daftarMaterialPohon[i].materialInstance);
            }
        }
        daftarMaterialPohon.Clear();
    }
}
