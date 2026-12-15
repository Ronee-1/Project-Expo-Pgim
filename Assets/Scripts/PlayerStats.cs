using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mengelola statistik utama pemain: Health, Oksigen, dan Sprint (Stamina).
/// Terintegrasi otomatis dengan:
/// - PlayerMovement (konsumsi & pemulihan Sprint saat berlari).
/// - FlammableTree.SemuaPohon (pengurangan Oksigen saat berada di area asap tebal,
///   serta pengurangan Health saat terlalu dekat dengan kobaran api atau kehabisan oksigen).
/// - PlayerHUD (tampilan bar Health, Oksigen, dan Sprint secara real-time).
/// </summary>
[DisallowMultipleComponent]
public class PlayerStats : MonoBehaviour
{
    public static PlayerStats Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    [Header("Health (Kesehatan)")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float health = 100f;
    [Tooltip("Pemulihan alami Health per detik saat aman dari api & asap.")]
    [SerializeField] private float regenHealthPerDetik = 2.0f;
    [Tooltip("Jeda (detik) setelah terkena damage sebelum Health mulai pulih perlahan.")]
    [SerializeField] private float jedaRegenHealth = 6.0f;

    [Header("Oksigen (Pernapasan)")]
    [SerializeField] private float maxOxygen = 100f;
    [SerializeField] private float oxygen = 100f;
    [Tooltip("Pengurangan Oksigen maksimum per detik saat berada tepat di pusat asap tebal.")]
    [SerializeField] private float kurasOksigenAsapMaksPerDetik = 14f;
    [Tooltip("Radius horizontal paparan asap dari pohon yang terbakar/berasap.")]
    [SerializeField] private float radiusPaparanAsap = 16f;
    [Tooltip("Tinggi kolom paparan asap ke atas dari pangkal pohon.")]
    [SerializeField] private float tinggiKolomAsap = 28f;
    [Tooltip("Kecepatan pemulihan Oksigen per detik saat berada di udara bersih.")]
    [SerializeField] private float pulihOksigenPerDetik = 16f;
    [Tooltip("Jeda singkat (detik) sebelum Oksigen mulai pulih setelah keluar dari asap.")]
    [SerializeField] private float jedaPulihOksigen = 0.75f;
    [Tooltip("Damage ke Health per detik saat Oksigen habis (0%).")]
    [SerializeField] private float damageSesakNapasPerDetik = 9f;

    private const int VersiTuningSprintTerbaru = 1;

    [Header("Sprint (Stamina Lari)")]
    [SerializeField] private float maxSprint = 100f;
    [SerializeField] private float sprint = 100f;
    [Tooltip("Konsumsi Sprint per detik selama berlari cepat (10 = durasi sprint penuh ~10 detik).")]
    [SerializeField] private float kurasSprintPerDetik = 10f;
    [Tooltip("Kecepatan pemulihan Sprint per detik saat berhenti sprint.")]
    [SerializeField] private float pulihSprintPerDetik = 22f;
    [Tooltip("Jeda (detik) setelah berhenti lari sebelum Sprint mulai terisi kembali.")]
    [SerializeField] private float jedaPulihSprint = 0.55f;
    [Range(0.05f, 0.5f)]
    [Tooltip("Rasio minimum Sprint yang harus pulih kembali setelah habis total (mencegah efek patah-patah).")]
    [SerializeField] private float ambangPulihKeletihan = 0.15f;
    [SerializeField, HideInInspector] private int _versiTuningSprint = 0;

    [Header("Bahaya Panas Kobaran Api")]
    [Tooltip("Jarak dari batang pohon terbakar yang menyebabkan luka bakar pada Health.")]
    [SerializeField] private float radiusPanasApi = 4.2f;
    [Tooltip("Damage maksimum per detik saat berdiri tepat di dalam kobaran api.")]
    [SerializeField] private float damageApiMaksPerDetik = 18f;

    public event Action OnStatsChanged;

    private float _waktuTerakhirDamage = -999f;
    private float _waktuTerakhirKurasOksigen = -999f;
    private float _waktuTerakhirSprint = -999f;
    private float _waktuTerakhirGagalSprint = -999f;
    private int _frameTerakhirSprint = -10;

    private bool _keletihanSprint;
    private bool _sedangSprint;
    private bool _sedangTerpaparAsap;
    private bool _sedangTerbakarPanas;
    private float _intensitasPaparanAsap;

    // Properti Publik Read-Only untuk HUD & Sistem Lain
    public float Health => health;
    public float MaxHealth => maxHealth;
    public float RasioHealth => maxHealth > 0.001f ? Mathf.Clamp01(health / maxHealth) : 0f;

    public float Oxygen => oxygen;
    public float MaxOxygen => maxOxygen;
    public float RasioOksigen => maxOxygen > 0.001f ? Mathf.Clamp01(oxygen / maxOxygen) : 0f;

    public float Sprint => sprint;
    public float MaxSprint => maxSprint;
    public float RasioSprint => maxSprint > 0.001f ? Mathf.Clamp01(sprint / maxSprint) : 0f;

    public bool KeletihanSprint => _keletihanSprint || (Time.time - _waktuTerakhirGagalSprint < 1.2f);
    public bool SedangSprint => _sedangSprint;
    public bool BisaSprint => !_keletihanSprint && sprint > 0.1f && health > 0f;
    public bool SedangTerpaparAsap => _sedangTerpaparAsap;
    public bool SedangTerkenaPanasApi => _sedangTerbakarPanas;
    public float IntensitasPaparanAsap => _intensitasPaparanAsap;
    public bool IsMati => health <= 0f;

    private void OnValidate()
    {
        TerapkanMigrasiTuningSprintJikaPerlu();
    }

    private void TerapkanMigrasiTuningSprintJikaPerlu()
    {
        if (_versiTuningSprint >= VersiTuningSprintTerbaru)
            return;

        // Migrasi nilai lama (kurasSprintPerDetik = 22 -> ~4.5 detik) ke durasi sprint lebih panjang (~10 detik)
        if (kurasSprintPerDetik >= 18f || kurasSprintPerDetik <= 0.05f)
        {
            kurasSprintPerDetik = 10f;
        }
        if (pulihSprintPerDetik < 22f)
        {
            pulihSprintPerDetik = 22f;
        }
        if (jedaPulihSprint > 0.55f)
        {
            jedaPulihSprint = 0.55f;
        }
        if (ambangPulihKeletihan > 0.15f)
        {
            ambangPulihKeletihan = 0.15f;
        }

        _versiTuningSprint = VersiTuningSprintTerbaru;
    }

    private void Awake()
    {
        TerapkanMigrasiTuningSprintJikaPerlu();

        if (Instance == null || Instance == this)
        {
            Instance = this;
        }

        maxHealth = Mathf.Max(1f, maxHealth);
        maxOxygen = Mathf.Max(1f, maxOxygen);
        maxSprint = Mathf.Max(1f, maxSprint);

        health = Mathf.Clamp(health, 0f, maxHealth);
        oxygen = Mathf.Clamp(oxygen, 0f, maxOxygen);
        sprint = Mathf.Clamp(sprint, 0f, maxSprint);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (!GameMenuController.IsGameplayActive) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        bool berubah = false;

        // Status sprint otomatis false bila GunakanSprint tidak dipanggil pada frame ini/sebelumnya
        if (Time.frameCount - _frameTerakhirSprint > 1)
        {
            _sedangSprint = false;
        }

        // 1. Pemulihan Sprint saat tidak sedang berlari
        if (!_sedangSprint && sprint < maxSprint && (Time.time - _waktuTerakhirSprint) >= jedaPulihSprint)
        {
            float sebelum = sprint;
            sprint = Mathf.Min(maxSprint, sprint + pulihSprintPerDetik * dt);

            if (_keletihanSprint && RasioSprint >= ambangPulihKeletihan)
            {
                _keletihanSprint = false;
            }

            if (!Mathf.Approximately(sebelum, sprint)) berubah = true;
        }

        // 2. Evaluasi paparan asap & panas api dari seluruh FlammableTree aktif
        EvaluasiBahayaKebakaran(dt, ref berubah);

        // 3. Pemulihan Oksigen saat berada di udara segar
        if (!_sedangTerpaparAsap && oxygen < maxOxygen && (Time.time - _waktuTerakhirKurasOksigen) >= jedaPulihOksigen)
        {
            float sebelum = oxygen;
            oxygen = Mathf.Min(maxOxygen, oxygen + pulihOksigenPerDetik * dt);
            if (!Mathf.Approximately(sebelum, oxygen)) berubah = true;
        }

        // 4. Sesak napas bila Oksigen habis total
        if (oxygen <= 0.001f && health > 0f)
        {
            KurangiHealthInternal(damageSesakNapasPerDetik * dt, ref berubah);
        }

        // 5. Pemulihan Health perlahan saat kondisi aman & oksigen cukup
        if (regenHealthPerDetik > 0f &&
            health > 0f &&
            health < maxHealth &&
            !_sedangTerbakarPanas &&
            RasioOksigen > 0.4f &&
            (Time.time - _waktuTerakhirDamage) >= jedaRegenHealth)
        {
            float sebelum = health;
            health = Mathf.Min(maxHealth, health + regenHealthPerDetik * dt);
            if (!Mathf.Approximately(sebelum, health)) berubah = true;
        }

        if (berubah)
        {
            OnStatsChanged?.Invoke();
        }
    }

    /// <summary>
    /// Dipanggil oleh PlayerMovement setiap frame saat pemain menahan tombol Sprint sambil bergerak.
    /// Mengembalikan true bila Sprint berhasil digunakan (pemain diizinkan berlari cepat).
    /// </summary>
    public bool GunakanSprint(float deltaTime)
    {
        if (!BisaSprint || deltaTime <= 0f)
        {
            if (health > 0f && (_keletihanSprint || sprint <= 0.5f))
            {
                _waktuTerakhirGagalSprint = Time.time;
            }
            _sedangSprint = false;
            return false;
        }

        _sedangSprint = true;
        _frameTerakhirSprint = Time.frameCount;
        _waktuTerakhirSprint = Time.time;

        float sebelum = sprint;
        sprint = Mathf.Max(0f, sprint - kurasSprintPerDetik * deltaTime);

        if (sprint <= 0.001f)
        {
            sprint = 0f;
            _keletihanSprint = true;
            _sedangSprint = false;
        }

        if (!Mathf.Approximately(sebelum, sprint))
        {
            OnStatsChanged?.Invoke();
        }

        return !_keletihanSprint;
    }

    public void KurangiHealth(float jumlah)
    {
        if (jumlah <= 0f) return;
        bool berubah = false;
        KurangiHealthInternal(jumlah, ref berubah);
        if (berubah) OnStatsChanged?.Invoke();
    }

    public void PulihkanHealth(float jumlah)
    {
        if (jumlah <= 0f || health <= 0f) return;
        float sebelum = health;
        health = Mathf.Min(maxHealth, health + jumlah);
        if (!Mathf.Approximately(sebelum, health)) OnStatsChanged?.Invoke();
    }

    public void PulihkanOksigen(float jumlah)
    {
        if (jumlah <= 0f) return;
        float sebelum = oxygen;
        oxygen = Mathf.Min(maxOxygen, oxygen + jumlah);
        if (!Mathf.Approximately(sebelum, oxygen)) OnStatsChanged?.Invoke();
    }

    public void PulihkanSprint(float jumlah)
    {
        if (jumlah <= 0f) return;
        float sebelum = sprint;
        sprint = Mathf.Min(maxSprint, sprint + jumlah);
        if (_keletihanSprint && RasioSprint >= ambangPulihKeletihan)
        {
            _keletihanSprint = false;
        }
        if (!Mathf.Approximately(sebelum, sprint)) OnStatsChanged?.Invoke();
    }

    public void ResetSemuaStats()
    {
        TerapkanMigrasiTuningSprintJikaPerlu();
        maxHealth = Mathf.Max(1f, maxHealth);
        maxOxygen = Mathf.Max(1f, maxOxygen);
        maxSprint = Mathf.Max(1f, maxSprint);
        health = maxHealth;
        oxygen = maxOxygen;
        sprint = maxSprint;
        _keletihanSprint = false;
        _sedangSprint = false;
        _sedangTerpaparAsap = false;
        _sedangTerbakarPanas = false;
        _intensitasPaparanAsap = 0f;
        _waktuTerakhirDamage = -999f;
        _waktuTerakhirKurasOksigen = -999f;
        _waktuTerakhirSprint = -999f;
        _waktuTerakhirGagalSprint = -999f;
        OnStatsChanged?.Invoke();
    }

    private void EvaluasiBahayaKebakaran(float dt, ref bool berubah)
    {
        IReadOnlyList<FlammableTree> daftarPohon = FlammableTree.SemuaPohon;
        IReadOnlyList<PeatFire> daftarGambut = PeatFire.SemuaApiGambut;
        _sedangTerpaparAsap = false;
        _sedangTerbakarPanas = false;
        _intensitasPaparanAsap = 0f;

        bool adaPohon = daftarPohon != null && daftarPohon.Count > 0;
        bool adaGambut = daftarGambut != null && daftarGambut.Count > 0;
        if (!adaPohon && !adaGambut)
            return;

        Vector3 posisiPemain = transform.position;
        float totalFaktorAsap = 0f;
        float maksFaktorApi = 0f;

        float rAsapSq = radiusPaparanAsap * radiusPaparanAsap;
        float rApiSq = radiusPanasApi * radiusPanasApi;

        if (adaPohon)
        {
            for (int i = 0; i < daftarPohon.Count; i++)
            {
                FlammableTree pohon = daftarPohon[i];
                if (pohon == null) continue;

                // Abaikan objek posko api unggun bila kebetulan memiliki komponen FlammableTree
                if (pohon.gameObject.name.IndexOf("Campfire", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                Vector3 posPohon = pohon.transform.position;
                float dx = posisiPemain.x - posPohon.x;
                float dz = posisiPemain.z - posPohon.z;
                float jarakDatarSq = (dx * dx) + (dz * dz);
                float selisihY = posisiPemain.y - posPohon.y;

                // Cek paparan asap tebal di sekitar pohon hingga menjalar ke atas
                float intAsap = pohon.IntensitasAsap;
                if (intAsap > 0.02f && jarakDatarSq < rAsapSq && selisihY >= -4f && selisihY <= tinggiKolomAsap)
                {
                    float jarakDatar = Mathf.Sqrt(jarakDatarSq);
                    float faktorDekat = 1f - Mathf.Clamp01(jarakDatar / radiusPaparanAsap);
                    // Kuadrat halus agar makin dekat ke pusat kepulan asap makin terasa pekat
                    float kontribusi = intAsap * Mathf.Lerp(0.25f, 1f, faktorDekat * faktorDekat);
                    totalFaktorAsap += kontribusi;
                }

                // Cek bahaya panas kobaran api langsung
                float intApi = pohon.IntensitasApi;
                if (intApi > 0.05f && jarakDatarSq < rApiSq && Mathf.Abs(selisihY) <= 6f)
                {
                    float jarakDatar = Mathf.Sqrt(jarakDatarSq);
                    float faktorPanas = (1f - Mathf.Clamp01(jarakDatar / radiusPanasApi)) * intApi;
                    if (faktorPanas > maksFaktorApi)
                    {
                        maksFaktorApi = faktorPanas;
                    }
                }
            }
        }

        if (adaGambut)
        {
            float rAsapGambut = radiusPaparanAsap * 0.72f;
            float rAsapGambutSq = rAsapGambut * rAsapGambut;
            float rBaraGambut = Mathf.Max(2.2f, radiusPanasApi * 0.65f);
            float rBaraGambutSq = rBaraGambut * rBaraGambut;

            for (int i = 0; i < daftarGambut.Count; i++)
            {
                PeatFire gambut = daftarGambut[i];
                if (gambut == null || gambut.IsPadam) continue;

                Vector3 posGambut = gambut.transform.position;
                float dx = posisiPemain.x - posGambut.x;
                float dz = posisiPemain.z - posGambut.z;
                float jarakDatarSq = (dx * dx) + (dz * dz);
                float selisihY = posisiPemain.y - posGambut.y;

                float intAsap = gambut.IntensitasAsap;
                if (intAsap > 0.02f && jarakDatarSq < rAsapGambutSq && selisihY >= -3f && selisihY <= tinggiKolomAsap * 0.7f)
                {
                    float jarakDatar = Mathf.Sqrt(jarakDatarSq);
                    float faktorDekat = 1f - Mathf.Clamp01(jarakDatar / rAsapGambut);
                    totalFaktorAsap += intAsap * 0.75f * Mathf.Lerp(0.20f, 1f, faktorDekat * faktorDekat);
                }

                float intBara = gambut.IntensitasApi;
                if (intBara > 0.05f && jarakDatarSq < rBaraGambutSq && Mathf.Abs(selisihY) <= 4f)
                {
                    float jarakDatar = Mathf.Sqrt(jarakDatarSq);
                    float faktorPanas = (1f - Mathf.Clamp01(jarakDatar / rBaraGambut)) * intBara * 0.8f;
                    if (faktorPanas > maksFaktorApi)
                    {
                        maksFaktorApi = faktorPanas;
                    }
                }
            }
        }

        if (totalFaktorAsap > 0.01f)
        {
            _sedangTerpaparAsap = true;
            _intensitasPaparanAsap = Mathf.Clamp01(totalFaktorAsap);
            _waktuTerakhirKurasOksigen = Time.time;

            float sebelum = oxygen;
            oxygen = Mathf.Max(0f, oxygen - (kurasOksigenAsapMaksPerDetik * _intensitasPaparanAsap * dt));
            if (!Mathf.Approximately(sebelum, oxygen)) berubah = true;
        }

        if (maksFaktorApi > 0.01f)
        {
            _sedangTerbakarPanas = true;
            KurangiHealthInternal(damageApiMaksPerDetik * maksFaktorApi * dt, ref berubah);
        }
    }

    private void KurangiHealthInternal(float jumlah, ref bool berubah)
    {
        if (jumlah <= 0f || health <= 0f) return;
        _waktuTerakhirDamage = Time.time;
        float sebelum = health;
        health = Mathf.Max(0f, health - jumlah);
        if (!Mathf.Approximately(sebelum, health)) berubah = true;
    }
}
