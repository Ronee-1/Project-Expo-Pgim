using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Komponen runtime untuk objek pohon yang dapat terbakar (misalnya Spruce_008)
/// dan dipadamkan secara bertahap menggunakan semprotan APAR / air.
/// </summary>
[DisallowMultipleComponent]
public class FlammableTree : MonoBehaviour
{
    [Header("Status & Referensi Kebakaran")]
    public float healthApi = 100f;
    public bool sedangTerbakar = true;
    public ParticleSystem efekApi;
    public ParticleSystem efekAsap;
    public Light cahayaApi;

    [Header("Pengaturan Visual Gosong & Pemadaman")]
    [Tooltip("Waktu (detik) hingga warna seluruh bagian pohon berubah menjadi arang hitam pekat.")]
    [SerializeField] private float durasiMenghitam = 25f;

    [Tooltip("Waktu (detik) untuk mengecilkan dan menghentikan kepulan asap secara halus setelah api padam.")]
    [SerializeField] private float durasiRedupAsap = 3.5f;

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

    private float rateEmisiApiAwal = 70f;
    private float rateEmisiAsapAwal = 22f;
    private ParticleSystem.MinMaxCurve startSizeAsapAwal = new ParticleSystem.MinMaxCurve(1f);
    private float intensitasCahayaAwal = 5f;

    private void Awake()
    {
        maxHealthApi = Mathf.Max(1f, healthApi);

        // Cari otomatis referensi child jika belum terhubung di Inspector
        if (efekApi == null)
        {
            Transform apiTransform = transform.Find("Api_Pohon");
            if (apiTransform != null)
            {
                efekApi = apiTransform.GetComponent<ParticleSystem>();
            }
        }

        if (efekAsap == null)
        {
            Transform asapTransform = transform.Find("Asap_Pohon");
            if (asapTransform != null)
            {
                efekAsap = asapTransform.GetComponent<ParticleSystem>();
            }
        }

        if (cahayaApi == null)
        {
            Transform cahayaTransform = transform.Find("Cahaya_Pohon");
            if (cahayaTransform != null)
            {
                cahayaApi = cahayaTransform.GetComponent<Light>();
            }
            else
            {
                cahayaApi = GetComponentInChildren<Light>();
            }
        }

        SimpanNilaiAwalEfek();
        SiapkanMaterialMeshRenderer();
    }

    private void Start()
    {
        if (!sedangTerbakar || healthApi <= 0f)
        {
            PicuStatusPadam();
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

            // Gelapkan warna seluruh MeshRenderer pohon menuju hitam arang (Color.black) secara bertahap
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
    /// Mengurangi darah api (healthApi) saat disemprot APAR/air serta mengecilkan
    /// emisi partikel api secara proporsional hingga benar-benar padam.
    /// </summary>
    /// <param name="kekuatanSemprot">Jumlah pengurangan healthApi (misal damage per detik * Time.deltaTime).</param>
    public void Padamkan(float kekuatanSemprot)
    {
        if (!sedangTerbakar || kekuatanSemprot <= 0f)
        {
            return;
        }

        healthApi = Mathf.Max(0f, healthApi - kekuatanSemprot);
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

        if (healthApi <= 0f)
        {
            PicuStatusPadam();
        }
    }

    private void PicuStatusPadam()
    {
        healthApi = 0f;
        sedangTerbakar = false;
        sudahPadam = true;

        // Matikan efekApi
        if (efekApi != null)
        {
            ParticleSystem.EmissionModule emisiApi = efekApi.emission;
            emisiApi.rateOverTime = 0f;
            efekApi.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        // Matikan cahayaApi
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
            if (rateEmisiApiAwal <= 0f)
            {
                rateEmisiApiAwal = 70f;
            }
        }

        if (efekAsap != null)
        {
            rateEmisiAsapAwal = efekAsap.emission.rateOverTimeMultiplier;
            if (rateEmisiAsapAwal <= 0f)
            {
                rateEmisiAsapAwal = 22f;
            }

            startSizeAsapAwal = efekAsap.main.startSize;
        }

        if (cahayaApi != null)
        {
            intensitasCahayaAwal = cahayaApi.intensity;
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
                if (mat == null)
                {
                    continue;
                }

                bool adaBase = mat.HasProperty(BaseColorId);
                bool adaColor = mat.HasProperty(ColorId);
                if (!adaBase && !adaColor)
                {
                    continue;
                }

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
            if (slot.materialInstance == null)
            {
                continue;
            }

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
        if (efekAsap == null)
        {
            return;
        }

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
