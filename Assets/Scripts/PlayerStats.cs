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

    [Header("Efek Batuk & Pandangan Buram Dekat Api")]
    [Tooltip("Radius horizontal di sekitar kobaran api yang membuat pandangan buram & memicu batuk.")]
    [SerializeField] private float radiusEfekDekatApi = 11.5f;
    [SerializeField] private float kecepatanNaikBuram = 2.2f;
    [SerializeField] private float kecepatanPulihBuram = 1.35f;

    [Header("Sentuhan Langsung Api (-25% HP)")]
    [Range(0.05f, 1f)]
    [Tooltip("Persentase HP maksimum yang berkurang setiap kali pemain menyentuh api (0.25 = 25%).")]
    [SerializeField] private float persenDamageSentuhApi = 0.25f;
    [Tooltip("Jeda (detik) antar damage sentuhan api agar bar HP berkurang tegas 25% per sentuhan.")]
    [SerializeField] private float jedaSentuhApiDetik = 1.25f;
    [SerializeField] private float radiusSentuhApiPohon = 2.55f;
    [SerializeField] private float radiusSentuhApiGambut = 2.25f;
    [SerializeField] private float radiusSentuhApiUnggun = 1.45f;

    public event Action OnStatsChanged;
    public event Action<float> OnPemainBatuk;
    public event Action<float> OnSentuhApi;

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
    private float _intensitasDekatApi;
    private float _buramDasar;
    private float _intensitasPandanganBuram;
    private float _timerBatukBerikutnya = 0.9f;
    private float _timerDurasiBatuk;
    private float _intensitasBatukSaatIni;
    private float _kekuatanBatukAktif;
    private float _waktuTerakhirBatuk = -999f;
    private bool _sebelumnyaDalamZonaBatuk;
    private float _timerRedaEfekAsap;
    private float _waktuTerakhirSentuhApi = -999f;
    private bool _sedangMenyentuhApi;
    private Transform _campfireTransform;
    private float _timerCariCampfire;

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
    public float IntensitasDekatApi => _intensitasDekatApi;
    public float IntensitasPandanganBuram => _intensitasPandanganBuram;
    public bool SedangDekatApi => _intensitasDekatApi > 0.12f;
    public bool SedangBatuk => _timerDurasiBatuk > 0f;
    public bool BaruSajaBatuk => (Time.time - _waktuTerakhirBatuk) <= 1.55f;
    public float IntensitasBatukSaatIni => _intensitasBatukSaatIni;
    public bool SedangTerlindungiOksigen => _timerRedaEfekAsap > 0f;
    public bool SedangMenyentuhApi => _sedangMenyentuhApi;
    public bool BaruSajaSentuhApi => (Time.time - _waktuTerakhirSentuhApi) <= 0.85f;
    public bool IsMati => health <= 0f;

    // Perlengkapan Pasif dari Toko Desa
    public bool PunyaMaskerAsap { get; set; }
    public bool PunyaBootTahanPanas { get; set; }

    public void ResetGearPasif()
    {
        PunyaMaskerAsap = false;
        PunyaBootTahanPanas = false;
    }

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
            float bonusPulihBoot = PunyaBootTahanPanas ? 1.35f : 1.0f;
            sprint = Mathf.Min(maxSprint, sprint + pulihSprintPerDetik * bonusPulihBoot * dt);

            if (_keletihanSprint && RasioSprint >= ambangPulihKeletihan)
            {
                _keletihanSprint = false;
            }

            if (!Mathf.Approximately(sebelum, sprint)) berubah = true;
        }

        // 2. Evaluasi paparan asap & panas api dari seluruh FlammableTree & PeatFire aktif
        EvaluasiBahayaKebakaran(dt, ref berubah);

        // 2b. Perbarui efek batuk & pandangan buram saat dekat api / asap
        PerbaruiEfekBatukDanPandanganBuram(dt);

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

    public void RedakanEfekAsapSementara(float durasiDetik)
    {
        _timerRedaEfekAsap = Mathf.Max(_timerRedaEfekAsap, Mathf.Max(0f, durasiDetik));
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
        _intensitasDekatApi = 0f;
        _buramDasar = 0f;
        _intensitasPandanganBuram = 0f;
        _timerBatukBerikutnya = 0.9f;
        _timerDurasiBatuk = 0f;
        _intensitasBatukSaatIni = 0f;
        _kekuatanBatukAktif = 0f;
        _waktuTerakhirBatuk = -999f;
        _sebelumnyaDalamZonaBatuk = false;
        _timerRedaEfekAsap = 0f;
        _waktuTerakhirSentuhApi = -999f;
        _sedangMenyentuhApi = false;
        _campfireTransform = null;
        _timerCariCampfire = 0f;
        _waktuTerakhirDamage = -999f;
        _waktuTerakhirKurasOksigen = -999f;
        _waktuTerakhirSprint = -999f;
        _waktuTerakhirGagalSprint = -999f;
        OnStatsChanged?.Invoke();
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (!GameMenuController.IsGameplayActive || IsMati || hit.collider == null)
            return;

        bool sentuhApi = false;
        FlammableTree pohon = hit.collider.GetComponentInParent<FlammableTree>();
        if (pohon != null && pohon.IsTerbakar && pohon.IntensitasApi > 0.05f)
        {
            sentuhApi = true;
        }
        else
        {
            PeatFire gambut = hit.collider.GetComponentInParent<PeatFire>();
            if (gambut != null && !gambut.IsPadam && gambut.IntensitasApi > 0.05f)
            {
                sentuhApi = true;
            }
        }

        if (sentuhApi)
        {
            _sedangMenyentuhApi = true;
            _sedangTerbakarPanas = true;
            bool berubah = false;
            if (TerapkanDamageSentuhApi(ref berubah) && berubah)
            {
                OnStatsChanged?.Invoke();
            }
        }
    }

    private bool TerapkanDamageSentuhApi(ref bool berubah)
    {
        if (health <= 0f || (Time.time - _waktuTerakhirSentuhApi) < jedaSentuhApiDetik)
            return false;

        float faktorDamageBoot = PunyaBootTahanPanas ? 0.50f : 1.0f;
        float damageSentuh = maxHealth * Mathf.Clamp01(persenDamageSentuhApi) * faktorDamageBoot;
        KurangiHealthInternal(damageSentuh, ref berubah);
        _waktuTerakhirSentuhApi = Time.time;
        GameAudioManager.Instance?.MainkanSentuhApi();
        OnSentuhApi?.Invoke(persenDamageSentuhApi);
        return true;
    }

    private void EvaluasiBahayaKebakaran(float dt, ref bool berubah)
    {
        IReadOnlyList<FlammableTree> daftarPohon = FlammableTree.SemuaPohon;
        IReadOnlyList<PeatFire> daftarGambut = PeatFire.SemuaApiGambut;
        _sedangTerpaparAsap = false;
        _sedangTerbakarPanas = false;
        _sedangMenyentuhApi = false;
        _intensitasPaparanAsap = 0f;
        _intensitasDekatApi = 0f;

        bool adaPohon = daftarPohon != null && daftarPohon.Count > 0;
        bool adaGambut = daftarGambut != null && daftarGambut.Count > 0;

        Vector3 posisiPemain = transform.position;
        float totalFaktorAsap = 0f;
        float maksFaktorDekatApi = 0f;
        bool menyentuhApiFrameIni = false;

        float rAsapSq = radiusPaparanAsap * radiusPaparanAsap;
        float rEfekApi = Mathf.Max(4f, radiusEfekDekatApi);
        float rEfekApiSq = rEfekApi * rEfekApi;
        float rSentuhPohonSq = radiusSentuhApiPohon * radiusSentuhApiPohon;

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

                // Cek sentuhan langsung dengan kobaran api pohon (-25% HP)
                float intApi = pohon.IntensitasApi;
                if (intApi > 0.05f && jarakDatarSq <= rSentuhPohonSq && Mathf.Abs(selisihY) <= 5.5f)
                {
                    menyentuhApiFrameIni = true;
                }

                // Cek kedekatan dengan kobaran api/asap pekat untuk efek pandangan buram & batuk
                if ((intApi > 0.04f || intAsap > 0.10f) && jarakDatarSq < rEfekApiSq && selisihY >= -4f && selisihY <= 12f)
                {
                    float jarakDatar = Mathf.Sqrt(jarakDatarSq);
                    float faktorDekat = 1f - Mathf.Clamp01((jarakDatar - 2.2f) / Mathf.Max(1f, rEfekApi - 2.2f));
                    float bobot = faktorDekat * Mathf.Max(intApi, intAsap * 0.7f);
                    if (bobot > maksFaktorDekatApi)
                    {
                        maksFaktorDekatApi = bobot;
                    }
                }
            }
        }

        if (adaGambut)
        {
            float rAsapGambut = radiusPaparanAsap * 0.72f;
            float rAsapGambutSq = rAsapGambut * rAsapGambut;
            float rSentuhGambutSq = radiusSentuhApiGambut * radiusSentuhApiGambut;
            float rEfekGambut = Mathf.Max(3.5f, rEfekApi * 0.72f);
            float rEfekGambutSq = rEfekGambut * rEfekGambut;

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
                if (intBara > 0.05f && jarakDatarSq <= rSentuhGambutSq && Mathf.Abs(selisihY) <= 3.5f)
                {
                    menyentuhApiFrameIni = true;
                }

                if ((intBara > 0.04f || intAsap > 0.10f) && jarakDatarSq < rEfekGambutSq && selisihY >= -3f && selisihY <= 8f)
                {
                    float jarakDatar = Mathf.Sqrt(jarakDatarSq);
                    float faktorDekat = 1f - Mathf.Clamp01((jarakDatar - 1.8f) / Mathf.Max(1f, rEfekGambut - 1.8f));
                    float bobot = faktorDekat * Mathf.Max(intBara, intAsap * 0.75f) * (gambut.sudahDigali ? 1.1f : 1f);
                    if (bobot > maksFaktorDekatApi)
                    {
                        maksFaktorDekatApi = bobot;
                    }
                }
            }
        }

        // Cek sentuhan dengan api unggun posko (Campfire_Outpost)
        _timerCariCampfire -= dt;
        if (_campfireTransform == null && _timerCariCampfire <= 0f)
        {
            _timerCariCampfire = 2.5f;
            GameObject cf = GameObject.Find("Campfire_Outpost");
            if (cf != null) _campfireTransform = cf.transform;
        }
        if (_campfireTransform != null && _campfireTransform.gameObject.activeInHierarchy)
        {
            Vector3 posCf = _campfireTransform.position;
            float dx = posisiPemain.x - posCf.x;
            float dz = posisiPemain.z - posCf.z;
            float jarakDatarSq = (dx * dx) + (dz * dz);
            if (jarakDatarSq <= radiusSentuhApiUnggun * radiusSentuhApiUnggun && Mathf.Abs(posisiPemain.y - posCf.y) <= 2.2f)
            {
                menyentuhApiFrameIni = true;
            }
        }

        _intensitasDekatApi = Mathf.Clamp01(maksFaktorDekatApi);
        _sedangMenyentuhApi = menyentuhApiFrameIni;

        if (totalFaktorAsap > 0.01f)
        {
            _sedangTerpaparAsap = true;
            _intensitasPaparanAsap = Mathf.Clamp01(totalFaktorAsap);
            _waktuTerakhirKurasOksigen = Time.time;

            float sebelum = oxygen;
            float faktorMasker = PunyaMaskerAsap ? 0.25f : 1.0f;
            oxygen = Mathf.Max(0f, oxygen - (kurasOksigenAsapMaksPerDetik * _intensitasPaparanAsap * faktorMasker * dt));
            if (!Mathf.Approximately(sebelum, oxygen)) berubah = true;
        }

        if (menyentuhApiFrameIni)
        {
            _sedangTerbakarPanas = true;
            TerapkanDamageSentuhApi(ref berubah);
        }
        else if (BaruSajaSentuhApi)
        {
            _sedangTerbakarPanas = true;
        }
    }

    private void PerbaruiEfekBatukDanPandanganBuram(float dt)
    {
        if (_timerRedaEfekAsap > 0f)
        {
            _timerRedaEfekAsap = Mathf.Max(0f, _timerRedaEfekAsap - dt);
        }

        float paparanBatuk = Mathf.Max(_intensitasDekatApi, _intensitasPaparanAsap);
        if (RasioOksigen < 0.28f)
        {
            paparanBatuk = Mathf.Max(paparanBatuk, 0.55f);
        }
        if (_timerRedaEfekAsap > 0f)
        {
            paparanBatuk *= 0.1f;
        }
        else if (PunyaMaskerAsap)
        {
            paparanBatuk *= 0.25f;
        }

        bool dalamZonaBatuk = paparanBatuk > 0.14f && !IsMati;
        if (dalamZonaBatuk)
        {
            if (!_sebelumnyaDalamZonaBatuk)
            {
                _timerBatukBerikutnya = Mathf.Min(_timerBatukBerikutnya, Mathf.Lerp(1.25f, 0.45f, paparanBatuk));
            }

            _timerBatukBerikutnya -= dt;
            if (_timerBatukBerikutnya <= 0f)
            {
                _timerDurasiBatuk = 0.68f;
                _kekuatanBatukAktif = Mathf.Clamp(paparanBatuk, 0.35f, 1.0f);
                _waktuTerakhirBatuk = Time.time;
                _timerBatukBerikutnya = Mathf.Lerp(3.9f, 1.8f, paparanBatuk) + UnityEngine.Random.Range(-0.25f, 0.30f);

                GameAudioManager.Instance?.MainkanBatukAsap(_kekuatanBatukAktif);
                OnPemainBatuk?.Invoke(_kekuatanBatukAktif);
            }
        }
        else
        {
            _timerBatukBerikutnya = Mathf.Min(_timerBatukBerikutnya, 0.9f);
        }
        _sebelumnyaDalamZonaBatuk = dalamZonaBatuk;

        if (_timerDurasiBatuk > 0f)
        {
            _timerDurasiBatuk = Mathf.Max(0f, _timerDurasiBatuk - dt);
            float u = 1f - (_timerDurasiBatuk / 0.68f);
            float g1 = Mathf.Exp(-Mathf.Pow((u - 0.18f) / 0.11f, 2f));
            float g2 = Mathf.Exp(-Mathf.Pow((u - 0.56f) / 0.12f, 2f)) * 0.78f;
            _intensitasBatukSaatIni = Mathf.Clamp01((g1 + g2) * _kekuatanBatukAktif);
        }
        else
        {
            _intensitasBatukSaatIni = 0f;
        }

        float targetBuram = Mathf.Clamp01(Mathf.Max(_intensitasDekatApi, _intensitasPaparanAsap * 0.80f));
        if (_sedangTerbakarPanas)
        {
            targetBuram = Mathf.Max(targetBuram, 0.70f);
        }
        if (RasioOksigen < 0.30f)
        {
            targetBuram = Mathf.Clamp01(targetBuram + (1f - RasioOksigen / 0.30f) * 0.45f);
        }
        if (_timerRedaEfekAsap > 0f)
        {
            targetBuram *= 0.12f;
        }
        else if (PunyaMaskerAsap)
        {
            targetBuram *= 0.28f;
        }

        float laju = targetBuram > _buramDasar ? kecepatanNaikBuram : kecepatanPulihBuram;
        _buramDasar = Mathf.MoveTowards(_buramDasar, targetBuram, Mathf.Max(0.1f, laju) * dt);
        _intensitasPandanganBuram = Mathf.Clamp01(_buramDasar + _intensitasBatukSaatIni * 0.28f);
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
