using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Sistem Api Gambut Bawah Tanah (PeatFire) untuk Unity 6 URP:
/// 1. Saat belum digali (!sudahDigali), api membakar lapisan gambut di bawah tanah
///    dan hanya mengeluarkan kepulan asap gambut dari celah permukaan.
///    Semprotan APAR / siraman EmberAir belum dapat menembus tanah (memicu peringatan).
/// 2. Pemain harus menggali tanah gambut menggunakan Cangkul melalui <see cref="GaliGambut"/>
///    hingga <see cref="ketahananTanah"/> &lt;= 0 agar lubang galian &amp; bara bawah tanah terbuka.
/// 3. Setelah <see cref="sudahDigali"/> == true, pemain dapat memadamkan bara gambut
///    menggunakan APAR atau EmberAir melalui <see cref="PadamkanGambut"/> hingga <see cref="healthApi"/> &lt;= 0.
/// </summary>
[DisallowMultipleComponent]
public class PeatFire : MonoBehaviour
{
    private static readonly List<PeatFire> semuaApiGambut = new List<PeatFire>();

    /// <summary>Total titik api gambut yang berhasil dipadamkan pada sesi permainan ini.</summary>
    public static int JumlahApiGambutDipadamkan { get; private set; }

    /// <summary>Daftar seluruh titik PeatFire aktif di scene (untuk HUD, Audio, &amp; bahaya asap PlayerStats).</summary>
    public static IReadOnlyList<PeatFire> SemuaApiGambut => semuaApiGambut;

    /// <summary>Event UI/global saat pemain mencoba menyiram api gambut yang belum digali.</summary>
    public static event Action<PeatFire> OnPeringatanGaliTerlebihDahulu;

    /// <summary>Event global saat tanah gambut selesai digali dan bara terbuka.</summary>
    public static event Action<PeatFire> OnGambutTerbukaGlobal;

    /// <summary>Event global saat satu titik api gambut berhasil dipadamkan sepenuhnya.</summary>
    public static event Action<int, PeatFire> OnApiGambutDipadamkanGlobal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDaftarStatis()
    {
        semuaApiGambut.Clear();
        JumlahApiGambutDipadamkan = 0;
        OnPeringatanGaliTerlebihDahulu = null;
        OnGambutTerbukaGlobal = null;
        OnApiGambutDipadamkanGlobal = null;
    }

    public static void ResetCounterApiGambutDipadamkan()
    {
        JumlahApiGambutDipadamkan = 0;
    }

    /// <summary>
    /// Mereset seluruh titik PeatFire yang ada di scene ke kondisi awal belum digali &amp; menyala penuh
    /// (berguna saat Restart Sesi / Fast Enter Play Mode).
    /// </summary>
    public static void ResetSemuaApiGambutDiScene()
    {
        JumlahApiGambutDipadamkan = 0;
        for (int i = 0; i < semuaApiGambut.Count; i++)
        {
            if (semuaApiGambut[i] != null)
            {
                semuaApiGambut[i].ResetKeKondisiAwal();
            }
        }
    }

    /// <summary>Menghitung berapa banyak titik api gambut di scene yang masih menyala/berasap.</summary>
    public static int HitungApiGambutAktif()
    {
        int aktif = 0;
        for (int i = 0; i < semuaApiGambut.Count; i++)
        {
            PeatFire g = semuaApiGambut[i];
            if (g != null && !g.IsPadam)
            {
                aktif++;
            }
        }
        return aktif;
    }

    [Header("Status & Ketahanan Api Gambut")]
    public bool sudahDigali = false;
    public float ketahananTanah = 30f;
    public float healthApi = 100f;

    [Header("Referensi Visual & Partikel (Otomatis Dibuat Jika Kosong)")]
    public ParticleSystem efekAsapGambut;
    public ParticleSystem efekBaraTerbuka;
    public GameObject visualLubangGalian;

    [Header("Pengaturan Tambahan Deformasi & Visual")]
    [Tooltip("Jika aktif, saat tanah gambut terbuka juga memanggil deformasi cekungan Terrain cangkul.")]
    [SerializeField] private bool deformasiTerrainSaatTerbuka = true;

    [Tooltip("Buat visual permukaan tanah gambut retak, lubang bara, & partikel otomatis bila belum diisi di Inspector.")]
    [SerializeField] private bool bangunVisualOtomatisJikaKosong = true;

    public event Action<PeatFire> OnGambutTerbuka;
    public event Action<PeatFire> OnPadam;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private float _ketahananTanahAwal = 30f;
    private float _healthApiMaks = 100f;
    private float _rateEmisiAsapAwal = 56f;
    private float _rateEmisiBaraAwal = 78f;
    private float _rateEmisiPercikanCelahAwal = 46f;
    private float _intensitasCahayaAwal = 10.5f;
    private float _seedKedipCahaya;
    private bool _sudahPadam;

    private static Material _materialApiAditifCache;

    private Light _cahayaBara;
    private ParticleSystem _efekPercikanCelah;
    private GameObject _visualPermukaanRetak;
    private Material _matCelahRetakRuntime;
    private Material _matBaraMenyalaRuntime;
    private readonly List<Material> _daftarMaterialRuntime = new List<Material>();

    /// <summary>True apabila api gambut telah benar-benar padam (healthApi &lt;= 0).</summary>
    public bool IsPadam => _sudahPadam || healthApi <= 0f;

    /// <summary>True apabila api gambut masih aktif membakar di bawah/permukaan tanah.</summary>
    public bool IsTerbakar => !IsPadam;

    public float KetahananTanahMaks => _ketahananTanahAwal;
    public float HealthApiMaks => _healthApiMaks;

    /// <summary>Rasio progres penggalian 0..1 (1 = sudah tergali terbuka).</summary>
    public float ProgresGalian => sudahDigali
        ? 1f
        : (_ketahananTanahAwal > 0.001f ? Mathf.Clamp01(1f - (ketahananTanah / _ketahananTanahAwal)) : 1f);

    /// <summary>Intensitas bara/api terbuka 0..1 (hanya memancarkan panas api terbuka sesudah digali).</summary>
    public float IntensitasApi => (!IsPadam && sudahDigali)
        ? Mathf.Clamp01(healthApi / _healthApiMaks)
        : 0f;

    /// <summary>Intensitas kepulan asap gambut 0..1 (tetap mengepul pekat sebelum maupun sesudah digali hingga padam).</summary>
    public float IntensitasAsap => !IsPadam
        ? Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(healthApi / _healthApiMaks))
        : 0f;

    private void Awake()
    {
        _ketahananTanahAwal = Mathf.Max(1f, ketahananTanah);
        _healthApiMaks = Mathf.Max(1f, healthApi);
        _seedKedipCahaya = (transform.position.x * 0.37f) + (transform.position.z * 0.73f);

        PastikanColliderDanReferensiVisual();
        SiapkanInstanceMaterialBaraRuntime();
        SimpanNilaiAwalPartikel();
        SinkronkanStatusVisualAwal();
    }

    /// <summary>Mengembalikan titik api gambut ini ke kondisi awal (belum digali, menyala/berasap).</summary>
    public void ResetKeKondisiAwal()
    {
        sudahDigali = false;
        ketahananTanah = Mathf.Max(1f, _ketahananTanahAwal);
        healthApi = Mathf.Max(1f, _healthApiMaks);
        _sudahPadam = false;

        if (visualLubangGalian != null && visualLubangGalian != gameObject)
        {
            visualLubangGalian.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        }
        if (efekBaraTerbuka != null)
        {
            efekBaraTerbuka.transform.localPosition = new Vector3(0f, 0.12f, 0f);
        }

        PerbaruiIntensitasEfekGambut();
        SinkronkanStatusVisualAwal();
    }

    private void OnEnable()
    {
        if (!semuaApiGambut.Contains(this))
        {
            semuaApiGambut.Add(this);
        }
    }

    private void OnDisable()
    {
        semuaApiGambut.Remove(this);
    }

    private void Start()
    {
        SinkronkanStatusVisualAwal();
    }

    private void Update()
    {
        if (_sudahPadam || healthApi <= 0f || _cahayaBara == null || !_cahayaBara.enabled)
            return;

        // Efek kedip nyala api alami agar pendar terbakar terlihat hidup dari kejauhan
        float rasio = Mathf.Clamp01(healthApi / _healthApiMaks);
        float faktorTahap = sudahDigali ? 1.0f : 0.68f;
        float noise = Mathf.PerlinNoise(Time.time * 4.8f, _seedKedipCahaya);
        float kedip = Mathf.Lerp(0.84f, 1.18f, noise);
        _cahayaBara.intensity = _intensitasCahayaAwal * faktorTahap * rasio * kedip;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _daftarMaterialRuntime.Count; i++)
        {
            if (_daftarMaterialRuntime[i] != null)
            {
                Destroy(_daftarMaterialRuntime[i]);
            }
        }
        _daftarMaterialRuntime.Clear();
    }

    // =========================================================================
    // API UTAMA: PENGGALIAN CANGKUL & PEMADAMAN APAR / EMBER AIR
    // =========================================================================

    /// <summary>
    /// Menggali lapisan tanah gambut penutup bara bawah tanah.
    /// Hanya diproses apabila <paramref name="alatDigunakan"/> adalah <see cref="JenisAlat.Cangkul"/>.
    /// </summary>
    public void GaliGambut(float kekuatanGali, JenisAlat alatDigunakan)
    {
        if (alatDigunakan != JenisAlat.Cangkul)
            return;

        if (_sudahPadam || healthApi <= 0f || kekuatanGali <= 0f)
            return;

        // Tampilkan percikan tanah setiap kali cangkul menghantam lahan gambut
        if (Application.isPlaying && TerrainFirebreakSystem.Instance != null)
        {
            TerrainFirebreakSystem.Instance.MainkanPartikelPercikanTanah(transform.position + Vector3.up * 0.08f, Vector3.up);
        }

        if (sudahDigali)
            return;

        ketahananTanah = Mathf.Max(0f, ketahananTanah - kekuatanGali);

        if (ketahananTanah <= 0f && !sudahDigali)
        {
            sudahDigali = true;
            ketahananTanah = 0f;

            // Panggil deformasi cekungan Terrain cangkul yang sudah ada bila berada di atas Terrain
            if (Application.isPlaying && deformasiTerrainSaatTerbuka)
            {
                TerrainFirebreakSystem firebreak = TerrainFirebreakSystem.PastikanTersedia();
                if (firebreak != null)
                {
                    firebreak.GaliCekunganSekatBakar(transform.position, Vector3.up);
                    SesuaikanTinggiVisualKePermukaanTerrain();
                }
            }

            if (_visualPermukaanRetak != null)
            {
                _visualPermukaanRetak.SetActive(false);
            }

            if (visualLubangGalian != null && visualLubangGalian != gameObject)
            {
                visualLubangGalian.SetActive(true);
            }

            if (efekBaraTerbuka != null)
            {
                efekBaraTerbuka.gameObject.SetActive(true);
                ParticleSystem.EmissionModule emBara = efekBaraTerbuka.emission;
                emBara.enabled = true;
                emBara.rateOverTime = _rateEmisiBaraAwal * Mathf.Clamp01(healthApi / _healthApiMaks);
                if (!efekBaraTerbuka.isPlaying)
                {
                    efekBaraTerbuka.Play(true);
                }
            }

            if (_cahayaBara != null)
            {
                _cahayaBara.enabled = true;
                _cahayaBara.intensity = _intensitasCahayaAwal * Mathf.Clamp01(healthApi / _healthApiMaks);
            }

            OnGambutTerbuka?.Invoke(this);
            OnGambutTerbukaGlobal?.Invoke(this);
        }
    }

    /// <summary>
    /// Menyiram/menyemprot bara api gambut yang telah digali.
    /// Jika belum digali (!sudahDigali), pemadaman diabaikan dan memunculkan peringatan log &amp; event UI.
    /// Jika sudahDigali == true dan memakai APAR atau EmberAir, mengurangi healthApi hingga padam total.
    /// </summary>
    public void PadamkanGambut(float kekuatanSiram, JenisAlat alatDigunakan)
    {
        if (_sudahPadam || healthApi <= 0f)
            return;

        if (!sudahDigali)
        {
            Debug.Log("Gali tanah gambut terlebih dahulu!");
            OnPeringatanGaliTerlebihDahulu?.Invoke(this);
            return;
        }

        if (alatDigunakan != JenisAlat.APAR && alatDigunakan != JenisAlat.EmberAir)
            return;

        if (kekuatanSiram <= 0f)
            return;

        healthApi = Mathf.Max(0f, healthApi - kekuatanSiram);
        PerbaruiIntensitasEfekGambut();

        if (healthApi <= 0f)
        {
            PicuPadamSepenuhnya();
        }
    }

    [ContextMenu("Api Gambut/Gali Seketika")]
    private void ContextGaliSeketika()
    {
        GaliGambut(ketahananTanah + 1f, JenisAlat.Cangkul);
    }

    [ContextMenu("Api Gambut/Padamkan Seketika")]
    private void ContextPadamkanSeketika()
    {
        if (!sudahDigali)
        {
            GaliGambut(ketahananTanah + 1f, JenisAlat.Cangkul);
        }
        PadamkanGambut(healthApi + 1f, JenisAlat.APAR);
    }

    // =========================================================================
    // INTERNAL: SINKRONISASI VISUAL, PEMADAMAN TOTAL, & PEMBANGUN PROSEDURAL URP
    // =========================================================================

    private void PerbaruiIntensitasEfekGambut()
    {
        float rasio = Mathf.Clamp01(healthApi / _healthApiMaks);

        if (efekBaraTerbuka != null && sudahDigali)
        {
            ParticleSystem.EmissionModule emBara = efekBaraTerbuka.emission;
            emBara.rateOverTime = _rateEmisiBaraAwal * rasio;
        }

        if (efekAsapGambut != null)
        {
            ParticleSystem.EmissionModule emAsap = efekAsapGambut.emission;
            emAsap.rateOverTime = _rateEmisiAsapAwal * Mathf.Lerp(0.25f, 1f, rasio);
        }

        if (_efekPercikanCelah != null)
        {
            ParticleSystem.EmissionModule emCelah = _efekPercikanCelah.emission;
            emCelah.rateOverTime = _rateEmisiPercikanCelahAwal * rasio;
        }

        if (_cahayaBara != null)
        {
            float faktorTahap = sudahDigali ? 1.0f : 0.68f;
            _cahayaBara.intensity = _intensitasCahayaAwal * faktorTahap * rasio;
        }

        if (_matBaraMenyalaRuntime != null)
        {
            Color warnaDasar = Color.Lerp(new Color(0.08f, 0.07f, 0.07f, 1f), new Color(1.0f, 0.44f, 0.10f, 1f), rasio);
            Color warnaEmisi = Color.Lerp(Color.black, new Color(5.4f, 1.62f, 0.24f, 1f), rasio);
            if (_matBaraMenyalaRuntime.HasProperty(BaseColorId)) _matBaraMenyalaRuntime.SetColor(BaseColorId, warnaDasar);
            if (_matBaraMenyalaRuntime.HasProperty(ColorId)) _matBaraMenyalaRuntime.SetColor(ColorId, warnaDasar);
            if (_matBaraMenyalaRuntime.HasProperty(EmissionColorId)) _matBaraMenyalaRuntime.SetColor(EmissionColorId, warnaEmisi);
        }

        if (_matCelahRetakRuntime != null)
        {
            Color warnaDasarCelah = Color.Lerp(new Color(0.08f, 0.07f, 0.07f, 1f), new Color(1.0f, 0.40f, 0.08f, 1f), rasio);
            Color warnaEmisiCelah = Color.Lerp(Color.black, new Color(4.6f, 1.32f, 0.18f, 1f), rasio);
            if (_matCelahRetakRuntime.HasProperty(BaseColorId)) _matCelahRetakRuntime.SetColor(BaseColorId, warnaDasarCelah);
            if (_matCelahRetakRuntime.HasProperty(ColorId)) _matCelahRetakRuntime.SetColor(ColorId, warnaDasarCelah);
            if (_matCelahRetakRuntime.HasProperty(EmissionColorId)) _matCelahRetakRuntime.SetColor(EmissionColorId, warnaEmisiCelah);
        }
    }

    private void PicuPadamSepenuhnya()
    {
        bool sebelumnyaAktif = !_sudahPadam;
        healthApi = 0f;
        _sudahPadam = true;

        MatikanSemuaPartikelDanCahaya();

        if (sebelumnyaAktif)
        {
            JumlahApiGambutDipadamkan++;
            OnPadam?.Invoke(this);
            OnApiGambutDipadamkanGlobal?.Invoke(JumlahApiGambutDipadamkan, this);
        }
    }

    private void MatikanSemuaPartikelDanCahaya()
    {
        HentikanPartikelPenuh(efekBaraTerbuka);
        HentikanPartikelPenuh(efekAsapGambut);

        // Pastikan seluruh sub-partikel api/asap lain di bawah objek ini juga ikut mati total
        ParticleSystem[] semuaPartikelChild = GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < semuaPartikelChild.Length; i++)
        {
            HentikanPartikelPenuh(semuaPartikelChild[i]);
        }

        if (_cahayaBara != null)
        {
            _cahayaBara.intensity = 0f;
            _cahayaBara.enabled = false;
        }

        if (_matBaraMenyalaRuntime != null)
        {
            Color arangBasah = new Color(0.06f, 0.06f, 0.07f, 1f);
            if (_matBaraMenyalaRuntime.HasProperty(BaseColorId)) _matBaraMenyalaRuntime.SetColor(BaseColorId, arangBasah);
            if (_matBaraMenyalaRuntime.HasProperty(ColorId)) _matBaraMenyalaRuntime.SetColor(ColorId, arangBasah);
            if (_matBaraMenyalaRuntime.HasProperty(EmissionColorId)) _matBaraMenyalaRuntime.SetColor(EmissionColorId, Color.black);
        }

        if (_matCelahRetakRuntime != null)
        {
            Color arangBasah = new Color(0.06f, 0.06f, 0.07f, 1f);
            if (_matCelahRetakRuntime.HasProperty(BaseColorId)) _matCelahRetakRuntime.SetColor(BaseColorId, arangBasah);
            if (_matCelahRetakRuntime.HasProperty(ColorId)) _matCelahRetakRuntime.SetColor(ColorId, arangBasah);
            if (_matCelahRetakRuntime.HasProperty(EmissionColorId)) _matCelahRetakRuntime.SetColor(EmissionColorId, Color.black);
        }
    }

    private static void HentikanPartikelPenuh(ParticleSystem ps)
    {
        if (ps == null) return;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.enabled = false;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void SimpanNilaiAwalPartikel()
    {
        if (efekAsapGambut != null)
        {
            _rateEmisiAsapAwal = efekAsapGambut.emission.rateOverTimeMultiplier;
            if (_rateEmisiAsapAwal <= 0f) _rateEmisiAsapAwal = 34f;
        }

        if (efekBaraTerbuka != null)
        {
            _rateEmisiBaraAwal = efekBaraTerbuka.emission.rateOverTimeMultiplier;
            if (_rateEmisiBaraAwal <= 0f) _rateEmisiBaraAwal = 55f;
        }

        if (_efekPercikanCelah != null)
        {
            _rateEmisiPercikanCelahAwal = _efekPercikanCelah.emission.rateOverTimeMultiplier;
            if (_rateEmisiPercikanCelahAwal <= 0f) _rateEmisiPercikanCelahAwal = 46f;
        }

        if (_cahayaBara != null)
        {
            _cahayaBara.range = Mathf.Max(_cahayaBara.range, 18f);
            _intensitasCahayaAwal = Mathf.Max(_cahayaBara.intensity, 10.5f);
        }
    }

    private void SinkronkanStatusVisualAwal()
    {
        if (healthApi <= 0f)
        {
            _sudahPadam = true;
            MatikanSemuaPartikelDanCahaya();
            return;
        }

        _sudahPadam = false;

        if (!sudahDigali)
        {
            if (_visualPermukaanRetak != null) _visualPermukaanRetak.SetActive(true);
            if (visualLubangGalian != null && visualLubangGalian != gameObject) visualLubangGalian.SetActive(false);

            if (efekBaraTerbuka != null)
            {
                efekBaraTerbuka.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                efekBaraTerbuka.gameObject.SetActive(false);
            }

            // Nyalakan pendar cahaya hangat terang dari retakan tanah gambut agar efek terbakar terlihat dari jauh
            if (_cahayaBara != null)
            {
                _cahayaBara.enabled = true;
                _cahayaBara.intensity = _intensitasCahayaAwal * 0.68f;
            }
        }
        else
        {
            if (_visualPermukaanRetak != null) _visualPermukaanRetak.SetActive(false);
            if (visualLubangGalian != null && visualLubangGalian != gameObject) visualLubangGalian.SetActive(true);

            if (efekBaraTerbuka != null)
            {
                efekBaraTerbuka.gameObject.SetActive(true);
                ParticleSystem.EmissionModule emBara = efekBaraTerbuka.emission;
                emBara.enabled = true;
                emBara.rateOverTime = _rateEmisiBaraAwal * Mathf.Clamp01(healthApi / _healthApiMaks);
                if (!efekBaraTerbuka.isPlaying) efekBaraTerbuka.Play(true);
            }

            if (_cahayaBara != null)
            {
                _cahayaBara.enabled = true;
                _cahayaBara.intensity = _intensitasCahayaAwal * Mathf.Clamp01(healthApi / _healthApiMaks);
            }
        }

        if (efekAsapGambut != null)
        {
            efekAsapGambut.gameObject.SetActive(true);
            ParticleSystem.EmissionModule emAsap = efekAsapGambut.emission;
            emAsap.enabled = true;
            emAsap.rateOverTime = _rateEmisiAsapAwal * Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(healthApi / _healthApiMaks));
            if (!efekAsapGambut.isPlaying) efekAsapGambut.Play(true);
        }

        if (_efekPercikanCelah != null)
        {
            _efekPercikanCelah.gameObject.SetActive(true);
            ParticleSystem.EmissionModule emCelah = _efekPercikanCelah.emission;
            emCelah.enabled = true;
            emCelah.rateOverTime = _rateEmisiPercikanCelahAwal * Mathf.Clamp01(healthApi / _healthApiMaks);
            if (!_efekPercikanCelah.isPlaying) _efekPercikanCelah.Play(true);
        }
    }

    private void SesuaikanTinggiVisualKePermukaanTerrain()
    {
        Terrain[] daftar = Terrain.activeTerrains;
        if (daftar == null || daftar.Length == 0) return;

        Vector3 pos = transform.position;
        for (int i = 0; i < daftar.Length; i++)
        {
            Terrain t = daftar[i];
            if (t == null || t.terrainData == null) continue;

            Vector3 tp = t.transform.position;
            Vector3 ts = t.terrainData.size;
            if (pos.x >= tp.x && pos.x <= tp.x + ts.x && pos.z >= tp.z && pos.z <= tp.z + ts.z)
            {
                float yPermukaanBaru = t.SampleHeight(pos) + tp.y;
                float offsetTurun = yPermukaanBaru - pos.y;
                if (visualLubangGalian != null)
                {
                    visualLubangGalian.transform.localPosition = new Vector3(0f, offsetTurun + 0.03f, 0f);
                }
                if (efekBaraTerbuka != null)
                {
                    efekBaraTerbuka.transform.localPosition = new Vector3(0f, offsetTurun + 0.12f, 0f);
                }
                break;
            }
        }
    }

    private void PastikanColliderDanReferensiVisual()
    {
        // Pastikan ada collider pipih lebar rata tanah agar bidikan Cangkul/APAR sangat mudah mengenai lahan gambut
        // tanpa menghalangi langkah kaki CharacterController pemain (stepOffset = 0.7).
        if (GetComponent<Collider>() == null && GetComponentInChildren<Collider>() == null)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.22f, 0f);
            box.size = new Vector3(5.2f, 0.52f, 5.2f);
        }

        if (efekAsapGambut == null)
        {
            Transform trAsap = transform.Find("Asap_Gambut");
            if (trAsap != null) efekAsapGambut = trAsap.GetComponent<ParticleSystem>();
        }

        if (efekBaraTerbuka == null)
        {
            Transform trBara = transform.Find("Bara_Terbuka");
            if (trBara != null) efekBaraTerbuka = trBara.GetComponent<ParticleSystem>();
        }

        if (visualLubangGalian == null)
        {
            Transform trLubang = transform.Find("Visual_LubangGalian");
            if (trLubang != null) visualLubangGalian = trLubang.gameObject;
        }

        Transform trPermukaan = transform.Find("Visual_PermukaanGambut");
        if (trPermukaan != null) _visualPermukaanRetak = trPermukaan.gameObject;

        Transform trPercikan = transform.Find("Percikan_ApiCelahGambut");
        if (trPercikan != null) _efekPercikanCelah = trPercikan.GetComponent<ParticleSystem>();

        Transform trCahaya = transform.Find("Cahaya_BaraGambut");
        if (trCahaya != null) _cahayaBara = trCahaya.GetComponent<Light>();

        if (!bangunVisualOtomatisJikaKosong)
            return;

        if (_visualPermukaanRetak == null && GetComponent<MeshRenderer>() == null)
        {
            _visualPermukaanRetak = BangunVisualPermukaanGambutRetak();
        }

        if (visualLubangGalian == null)
        {
            visualLubangGalian = BangunVisualLubangGalianBara();
        }

        if (efekAsapGambut == null)
        {
            efekAsapGambut = BangunPartikelAsapGambut();
        }

        if (_efekPercikanCelah == null)
        {
            _efekPercikanCelah = BangunPartikelPercikanCelahPermukaan();
        }

        if (efekBaraTerbuka == null)
        {
            efekBaraTerbuka = BangunPartikelBaraTerbuka();
        }

        if (_cahayaBara == null)
        {
            _cahayaBara = BangunCahayaBaraGambut();
        }
    }

    private void SiapkanInstanceMaterialBaraRuntime()
    {
        if (!Application.isPlaying)
            return;

        if (_matBaraMenyalaRuntime == null && visualLubangGalian != null)
        {
            MeshRenderer mr = visualLubangGalian.GetComponentInChildren<MeshRenderer>(true);
            if (mr != null && mr.sharedMaterials != null && mr.sharedMaterials.Length >= 2 && mr.sharedMaterials[1] != null)
            {
                Material[] mats = mr.materials;
                _matBaraMenyalaRuntime = mats[1];
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null) _daftarMaterialRuntime.Add(mats[i]);
                }
            }
        }

        if (_matCelahRetakRuntime == null && _visualPermukaanRetak != null)
        {
            MeshRenderer mr = _visualPermukaanRetak.GetComponentInChildren<MeshRenderer>(true);
            if (mr != null && mr.sharedMaterials != null && mr.sharedMaterials.Length >= 2 && mr.sharedMaterials[1] != null)
            {
                Material[] mats = mr.materials;
                _matCelahRetakRuntime = mats[1];
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null) _daftarMaterialRuntime.Add(mats[i]);
                }
            }
        }
    }

    // =========================================================================
    // FACTORY RUNTIME & EDITOR UNTUK MEMBUAT TITIK API GAMBUT SIAP PAKAI
    // =========================================================================

    public static PeatFire BuatTitikApiGambut(
        string namaObjek,
        Vector3 posisi,
        Quaternion rotasi,
        Transform parent = null)
    {
        GameObject go = new GameObject(namaObjek);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = posisi;
        go.transform.rotation = rotasi;

        PeatFire gambut = go.AddComponent<PeatFire>();
        return gambut;
    }

    private GameObject BangunVisualPermukaanGambutRetak()
    {
        GameObject obj = new GameObject("Visual_PermukaanGambut");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = Vector3.zero;

        Mesh mesh = BuatMeshGundukanGambut(false);
        MeshFilter mf = obj.AddComponent<MeshFilter>();
        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh;

        Material matTanahGambut = BuatMaterialLitRuntime("Mat_PermukaanTanahGambut", new Color(0.15f, 0.09f, 0.06f, 1f), 0.06f, new Color(0.28f, 0.06f, 0.01f, 1f));
        _matCelahRetakRuntime = BuatMaterialLitRuntime("Mat_CelahGambutHangus", new Color(1.0f, 0.42f, 0.08f, 1f), 0.14f, new Color(4.6f, 1.32f, 0.18f, 1f));

        mr.sharedMaterials = new Material[] { matTanahGambut, _matCelahRetakRuntime };
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
        return obj;
    }

    private GameObject BangunVisualLubangGalianBara()
    {
        GameObject obj = new GameObject("Visual_LubangGalian");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(0f, 0.02f, 0f);

        Mesh mesh = BuatMeshGundukanGambut(true);
        MeshFilter mf = obj.AddComponent<MeshFilter>();
        MeshRenderer mr = obj.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh;

        Material matTepiGalian = BuatMaterialLitRuntime("Mat_TepiLubangGambut", new Color(0.13f, 0.08f, 0.05f, 1f), 0.07f, Color.black);
        _matBaraMenyalaRuntime = BuatMaterialLitRuntime("Mat_IntiBaraGambut", new Color(1.0f, 0.46f, 0.10f, 1f), 0.16f, new Color(5.4f, 1.62f, 0.24f, 1f));

        mr.sharedMaterials = new Material[] { matTepiGalian, _matBaraMenyalaRuntime };
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
        return obj;
    }

    private ParticleSystem BangunPartikelAsapGambut()
    {
        GameObject asapObj = new GameObject("Asap_Gambut");
        asapObj.transform.SetParent(transform, false);
        asapObj.transform.localPosition = new Vector3(0f, 0.25f, 0f);

        ParticleSystem ps = asapObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psr = asapObj.GetComponent<ParticleSystemRenderer>();

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        // Kolom asap gambut tebal membubung tinggi 35-45m melampaui pucuk pohon agar mudah ditemukan dari jauh di map
        main.startLifetime = new ParticleSystem.MinMaxCurve(9.0f, 12.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.09f;
        main.maxParticles = 900;
        // Warna asap kebakaran gambut dengan pantulan cahaya oranye hangat di pangkal agar tampak membara dari jauh
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.62f, 0.46f, 0.30f, 0.94f),
            new Color(0.38f, 0.29f, 0.21f, 0.90f)
        );

        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 56f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 2.1f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.VelocityOverLifetimeModule vol = ps.velocityOverLifetime;
        vol.enabled = true;
        vol.space = ParticleSystemSimulationSpace.World;
        vol.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1.15f));
        vol.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.2f, 1f, 3.8f));
        vol.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.75f));

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gradAsap = new Gradient();
        gradAsap.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1.0f, 0.62f, 0.24f), 0.0f),
                new GradientColorKey(new Color(0.92f, 0.76f, 0.58f), 0.16f),
                new GradientColorKey(new Color(0.88f, 0.84f, 0.78f), 0.42f),
                new GradientColorKey(new Color(0.95f, 0.94f, 0.92f), 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.08f),
                new GradientAlphaKey(0.88f, 0.55f),
                new GradientAlphaKey(0.72f, 0.78f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        col.color = new ParticleSystem.MinMaxGradient(gradAsap);

        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.60f, 1f, 2.65f));

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 1.15f;
        noise.frequency = 0.18f;
        noise.scrollSpeed = 0.24f;

        Material matAsap = BurningTreeVFXBuilder.AmbilMaterialAsapTebalRuntime();
        if (matAsap != null) psr.sharedMaterial = matAsap;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        psr.sortingOrder = 1;

        return ps;
    }

    private ParticleSystem BangunPartikelBaraTerbuka()
    {
        GameObject baraObj = new GameObject("Bara_Terbuka");
        baraObj.transform.SetParent(transform, false);
        baraObj.transform.localPosition = new Vector3(0f, 0.14f, 0f);

        ParticleSystem ps = baraObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psr = baraObj.GetComponent<ParticleSystemRenderer>();

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 2.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.65f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.25f;
        main.maxParticles = 400;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.88f, 0.28f, 0.96f),
            new Color(1.0f, 0.36f, 0.06f, 0.96f)
        );

        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 72f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1.55f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gradBara = new Gradient();
        gradBara.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1.0f, 0.94f, 0.58f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.44f, 0.08f), 0.45f),
                new GradientColorKey(new Color(0.75f, 0.12f, 0.02f), 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.96f, 0.16f),
                new GradientAlphaKey(0.78f, 0.68f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        col.color = new ParticleSystem.MinMaxGradient(gradBara);

        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.95f, 1f, 0.15f));

        Material matApi = AmbilMaterialApiAditifRuntime();
        if (matApi != null) psr.sharedMaterial = matApi;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        psr.sortingOrder = 3;

        return ps;
    }

    /// <summary>
    /// Lidah api kecil &amp; percikan bara terang yang merembes keluar dari retakan permukaan gambut
    /// bahkan sebelum tanah digali, agar efek kebakaran gambut langsung bercahaya jelas dari kejauhan.
    /// </summary>
    private ParticleSystem BangunPartikelPercikanCelahPermukaan()
    {
        GameObject percikObj = new GameObject("Percikan_ApiCelahGambut");
        percikObj.transform.SetParent(transform, false);
        percikObj.transform.localPosition = new Vector3(0f, 0.32f, 0f);

        ParticleSystem ps = percikObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psr = percikObj.GetComponent<ParticleSystemRenderer>();

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 2.10f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.45f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.28f;
        main.maxParticles = 320;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.92f, 0.38f, 1.0f),
            new Color(1.0f, 0.48f, 0.10f, 1.0f)
        );

        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 46f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1.75f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1.0f, 0.96f, 0.65f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.54f, 0.12f), 0.45f),
                new GradientColorKey(new Color(0.95f, 0.22f, 0.04f), 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(1.0f, 0.14f),
                new GradientAlphaKey(0.85f, 0.62f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        col.color = new ParticleSystem.MinMaxGradient(grad);

        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.0f, 1f, 0.12f));

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.45f;
        noise.frequency = 0.55f;

        Material matApi = AmbilMaterialApiAditifRuntime();
        if (matApi != null) psr.sharedMaterial = matApi;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        psr.sortingOrder = 2;

        return ps;
    }

    public static Material AmbilMaterialApiAditifRuntime()
    {
        if (_materialApiAditifCache != null)
            return _materialApiAditifCache;

        Material baseMat = BurningTreeVFXBuilder.AmbilMaterialApiRuntime();
        if (baseMat == null) return null;

        Material mat = new Material(baseMat)
        {
            name = "Mat_URP_PeatFireGlowAdditive"
        };
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent + 5;

        _materialApiAditifCache = mat;
        return _materialApiAditifCache;
    }

    private Light BangunCahayaBaraGambut()
    {
        GameObject lightObj = new GameObject("Cahaya_BaraGambut");
        lightObj.transform.SetParent(transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 1.15f, 0f);

        Light pointLight = lightObj.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(1.0f, 0.52f, 0.14f, 1f);
        pointLight.intensity = 10.5f;
        pointLight.range = 18.5f;
        pointLight.shadows = LightShadows.None;
        pointLight.enabled = true;

        UniversalAdditionalLightData urpData = pointLight.GetUniversalAdditionalLightData();
        if (urpData != null)
        {
            urpData.usePipelineSettings = true;
        }

        return pointLight;
    }

    private Material BuatMaterialLitRuntime(string nama, Color warnaDasar, float smoothness, Color emisi)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (sh == null) sh = Shader.Find("Standard");

        Material mat = new Material(sh) { name = nama };
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, warnaDasar);
        if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, warnaDasar);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (emisi.maxColorComponent > 0.01f && mat.HasProperty(EmissionColorId))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor(EmissionColorId, emisi);
        }

        _daftarMaterialRuntime.Add(mat);
        return mat;
    }

    public static Mesh BuatMeshGundukanGambut(bool modeLubangTerbuka)
    {
        const int seg = 14;
        List<Vector3> verts = new List<Vector3>(256);
        List<Vector3> norms = new List<Vector3>(256);
        List<Vector2> uvs = new List<Vector2>(256);
        List<int> trisTanah = new List<int>(256);
        List<int> trisInti = new List<int>(256);

        Vector3[] cincinLuar = new Vector3[seg];
        Vector3[] cincinBibir = new Vector3[seg];
        Vector3[] cincinDalam = new Vector3[seg];

        for (int i = 0; i < seg; i++)
        {
            float rad = i * Mathf.PI * 2f / seg;
            float variasi = (i % 2 == 0) ? 1.08f : 0.91f;
            Vector3 arah = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));

            // Rok tepi ditanam -0.35m agar tidak pernah melayang di lereng, puncak cukup tinggi di atas rumput Terrain
            cincinLuar[i] = arah * (2.85f * variasi) + new Vector3(0f, -0.35f, 0f);
            if (modeLubangTerbuka)
            {
                // Bibir galian tanah gambut terangkat tegas & cekungan bara menyala lebar di tengah
                cincinBibir[i] = arah * (1.95f * variasi) + new Vector3(0f, 0.46f, 0f);
                cincinDalam[i] = arah * (1.35f * variasi) + new Vector3(0f, 0.12f, 0f);
            }
            else
            {
                // Gundukan tanah gambut hitam kering dengan celah-celah bara merah-oranye menyala dari bawah tanah
                cincinBibir[i] = arah * (1.85f * variasi) + new Vector3(0f, 0.36f, 0f);
                cincinDalam[i] = arah * (0.95f * variasi) + new Vector3(0f, 0.44f, 0f);
            }
        }

        Vector3 pusatInti = modeLubangTerbuka
            ? new Vector3(0f, 0.08f, 0f)
            : new Vector3(0f, 0.40f, 0f);

        for (int i = 0; i < seg; i++)
        {
            int next = (i + 1) % seg;
            TambahQuadDatar(verts, norms, uvs, trisTanah, cincinLuar[i], cincinBibir[i], cincinBibir[next], cincinLuar[next]);

            if (!modeLubangTerbuka && (i % 2 == 0))
            {
                // Jalur retakan bara menyala lebih rapat & terang di lereng gundukan gambut agar bercahaya dari jauh
                TambahQuadDatar(verts, norms, uvs, trisInti, cincinBibir[i], cincinDalam[i], cincinDalam[next], cincinBibir[next]);
            }
            else
            {
                TambahQuadDatar(verts, norms, uvs, trisTanah, cincinBibir[i], cincinDalam[i], cincinDalam[next], cincinBibir[next]);
            }

            TambahSegitigaDatar(verts, norms, uvs, trisInti, cincinDalam[i], pusatInti, cincinDalam[next]);
        }

        Mesh m = new Mesh
        {
            name = modeLubangTerbuka ? "Mesh_LubangGalianGambut" : "Mesh_PermukaanGambutRetak"
        };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetUVs(0, uvs);
        m.subMeshCount = 2;
        m.SetTriangles(trisTanah, 0);
        m.SetTriangles(trisInti, 1);
        m.RecalculateBounds();
        return m;
    }

    private static void TambahQuadDatar(
        List<Vector3> verts,
        List<Vector3> norms,
        List<Vector2> uvs,
        List<int> tris,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d)
    {
        TambahSegitigaDatar(verts, norms, uvs, tris, a, b, c);
        TambahSegitigaDatar(verts, norms, uvs, tris, a, c, d);
    }

    private static void TambahSegitigaDatar(
        List<Vector3> verts,
        List<Vector3> norms,
        List<Vector2> uvs,
        List<int> tris,
        Vector3 a,
        Vector3 b,
        Vector3 c)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (n.sqrMagnitude < 1e-8f) return;
        if (n.y < 0f)
        {
            // Pastikan winding selalu menghadap ke atas (+Y)
            Vector3 tmp = b;
            b = c;
            c = tmp;
            n = -n;
        }
        n.Normalize();

        int idx = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c);
        norms.Add(n); norms.Add(n); norms.Add(n);
        uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.up);
        tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
    }
}
