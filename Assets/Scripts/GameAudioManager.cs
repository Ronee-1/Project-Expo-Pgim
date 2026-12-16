using System;
using System.Collections.Generic;
using UnityEngine;

public enum JenisPermukaanPijakan
{
    RumputHutan = 0,
    Kayu = 1,
    Air = 2,
    Batu = 3
}

/// <summary>
/// Pengelola utama musik latar (Background Music), efek suara (SFX), langkah kaki (Footsteps),
/// suara alat pemadam, audio 3D kobaran api pohon/posko, ambience hutan, serta umpan balik suara bahaya & antarmuka UI.
/// Terintegrasi penuh dengan pengaturan volume pada <see cref="GameSettings"/>.
/// </summary>
[DisallowMultipleComponent]
public class GameAudioManager : MonoBehaviour
{
    public static GameAudioManager Instance { get; private set; }

    private const string FolderBgMusicAsset = "Assets/Audio/BG Music";
    private const string PathDefaultBgMusic = "Assets/Audio/BG Music/Forest Crescendo.mp3";
    private const string NamaResourceBgMusicRegistry = "BgMusicRegistry";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    [Header("Musik Latar / Background Music (Otomatis Muat dari Assets/Audio/BG Music)")]
    [SerializeField] private AudioClip klipMusikLatar;
    [SerializeField] private AudioClip[] daftarMusikLatar;

    [Header("Override Klip Langkah Kaki (Opsional - Otomatis Pakai SFX Bawaan Jika Kosong)")]
    [SerializeField] private AudioClip[] klipFootstepRumput;
    [SerializeField] private AudioClip[] klipFootstepKayu;
    [SerializeField] private AudioClip[] klipFootstepAir;
    [SerializeField] private AudioClip[] klipFootstepBatu;
    [SerializeField] private AudioClip klipLompat;
    [SerializeField] private AudioClip klipMendarat;

    [Header("Override Klip Alat & Interaksi (Opsional)")]
    [SerializeField] private AudioClip klipAparMulai;
    [SerializeField] private AudioClip klipAparSemprotLoop;
    [SerializeField] private AudioClip klipAyunRingan;
    [SerializeField] private AudioClip klipAyunBerat;
    [SerializeField] private AudioClip klipCangkulTanah;
    [SerializeField] private AudioClip klipSapuanJaring;
    [SerializeField] private AudioClip klipAmbilItem;
    [SerializeField] private AudioClip klipJatuhkanItem;
    [SerializeField] private AudioClip klipGantiSlot;
    [SerializeField] private AudioClip klipPakaiMedkit;
    [SerializeField] private AudioClip klipPakaiOksigen;

    [Header("Override Klip Api, Ambience, Status, & UI (Opsional)")]
    [SerializeField] private AudioClip klipApiBerkobarLoop;
    [SerializeField] private AudioClip klipDesisApi;
    [SerializeField] private AudioClip klipSuksesPadam;
    [SerializeField] private AudioClip klipSemuaApiPadam;
    [SerializeField] private AudioClip klipAmbienceHutanLoop;
    [SerializeField] private AudioClip klipBatukAsap;
    [SerializeField] private AudioClip klipNapasLelah;
    [SerializeField] private AudioClip klipDetakJantung;
    [SerializeField] private AudioClip klipUiHover;
    [SerializeField] private AudioClip klipUiKlik;
    [SerializeField] private AudioClip klipUiKembali;
    [SerializeField] private AudioClip klipPauseBuka;
    [SerializeField] private AudioClip klipPauseTutup;

    private const int JumlahEmitterApi3D = 4;

    private AudioSource _srcFootstep;
    private AudioSource _srcSfxPemain;
    private AudioSource _srcUi;
    private AudioSource _srcAparLoop;
    private AudioSource _srcAmbience;
    private AudioSource _srcBgMusic;
    private readonly AudioSource[] _emitterApi3D = new AudioSource[JumlahEmitterApi3D];

    private int _indeksMusikSaatIni;
    private float _faktorFadeInMusik;
    private bool _musikDiPauseKarenaVolumeNol;

    private Transform _campfireTransform;
    private float _timerCekCampfire;

    private bool _targetSemprotApar;
    private float _volumeAparSaatIni;
    private float _timerDesisSemprotApi;
    private bool _kakiKiriBerikutnya;
    private int _indeksFootstepTerakhir = -1;

    private float _waktuPreviewSliderTerakhir = -99f;
    private float _timerBatukSusulan;
    private float _intensitasBatukSusulan;
    private float _timerDetakJantung;
    private float _timerDesisPanasTubuh;
    private bool _sebelumnyaLelahSprint;

    private readonly RaycastHit[] _bufferRayPermukaan = new RaycastHit[6];

    public static GameAudioManager PastikanTersedia()
    {
        if (Instance != null) return Instance;

        GameAudioManager ditemukan = FindAnyObjectByType<GameAudioManager>();
        if (ditemukan != null)
        {
            Instance = ditemukan;
            return ditemukan;
        }

        GameObject audioObj = new GameObject("GameAudioManager");
        Instance = audioObj.AddComponent<GameAudioManager>();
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
        if (transform.parent == null)
        {
            DontDestroyOnLoad(gameObject);
        }

        GameSettings.PastikanDimuat();
        MuatKlipMusikLatarOtomatis();
        IsiFallbackKlipProsedural();
        BangunSumberAudio();
    }

    private void OnEnable()
    {
        GameSettings.OnSettingsChanged -= TerapkanPerubahanVolume;
        GameSettings.OnSettingsChanged += TerapkanPerubahanVolume;

        FlammableTree.OnApiDipadamkanGlobal -= SaatAdaApiPohonPadam;
        FlammableTree.OnApiDipadamkanGlobal += SaatAdaApiPohonPadam;

        PeatFire.OnApiGambutDipadamkanGlobal -= SaatAdaApiGambutPadam;
        PeatFire.OnApiGambutDipadamkanGlobal += SaatAdaApiGambutPadam;

        PeatFire.OnGambutTerbukaGlobal -= SaatGambutTerbuka;
        PeatFire.OnGambutTerbukaGlobal += SaatGambutTerbuka;
    }

    private void Start()
    {
        SegarkanIkatanEventGlobal();
        TerapkanPerubahanVolume();
        PastikanMusikLatarBerjalan();
        if (_srcAmbience != null && !_srcAmbience.isPlaying && _srcAmbience.clip != null)
        {
            _srcAmbience.Play();
        }
    }

    private void OnDisable()
    {
        GameSettings.OnSettingsChanged -= TerapkanPerubahanVolume;
        FlammableTree.OnApiDipadamkanGlobal -= SaatAdaApiPohonPadam;
        PeatFire.OnApiGambutDipadamkanGlobal -= SaatAdaApiGambutPadam;
        PeatFire.OnGambutTerbukaGlobal -= SaatGambutTerbuka;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void SegarkanIkatanEventGlobal()
    {
        FlammableTree.OnApiDipadamkanGlobal -= SaatAdaApiPohonPadam;
        FlammableTree.OnApiDipadamkanGlobal += SaatAdaApiPohonPadam;
        PeatFire.OnApiGambutDipadamkanGlobal -= SaatAdaApiGambutPadam;
        PeatFire.OnApiGambutDipadamkanGlobal += SaatAdaApiGambutPadam;
        PeatFire.OnGambutTerbukaGlobal -= SaatGambutTerbuka;
        PeatFire.OnGambutTerbukaGlobal += SaatGambutTerbuka;
        _campfireTransform = null;
        _sebelumnyaLelahSprint = false;
        _timerBatukSusulan = 0f;
        SetSemprotanAparAktif(false, false);
        PastikanMusikLatarBerjalan();
    }

    private void Update()
    {
        float unscaledDt = Time.unscaledDeltaTime;
        if (unscaledDt <= 0f) unscaledDt = 0.016f;

        bool sedangDijeda = Time.timeScale <= 0.0001f;
        float musicVol = GameSettings.MusicVolume;
        float sfxVol = GameSettings.SfxVolume;
        float ambVol = GameSettings.AmbienceVolume;

        // 0. Kelola pemutaran musik latar (aktif mulus baik di Menu Utama maupun saat Gameplay)
        PerbaruiMusikLatar(unscaledDt, musicVol);

        // 1. Kelola suara loop semprotan APAR
        float targetVolApar = (!sedangDijeda && _targetSemprotApar) ? (0.72f * sfxVol) : 0f;
        _volumeAparSaatIni = Mathf.MoveTowards(_volumeAparSaatIni, targetVolApar, 5.5f * unscaledDt);
        if (_srcAparLoop != null)
        {
            _srcAparLoop.volume = _volumeAparSaatIni;
            if (_volumeAparSaatIni > 0.005f)
            {
                if (!_srcAparLoop.isPlaying && _srcAparLoop.clip != null) _srcAparLoop.Play();
            }
            else if (_srcAparLoop.isPlaying)
            {
                _srcAparLoop.Pause();
            }
        }

        // 2. Kelola suara latar angin hutan (lebih lembut saat Pause Menu terbuka)
        if (_srcAmbience != null)
        {
            float faktorMenu = sedangDijeda ? 0.35f : 1.0f;
            _srcAmbience.volume = 0.42f * ambVol * faktorMenu;
            if (_srcAmbience.volume > 0.002f && !_srcAmbience.isPlaying && _srcAmbience.clip != null)
            {
                _srcAmbience.Play();
            }
        }

        // 3. Perbarui emitter 3D kobaran api terdekat & umpan balik status bahaya pemain
        PerbaruiEmitterApi3D(sedangDijeda, ambVol);

        if (!sedangDijeda)
        {
            PerbaruiSfxStatusBahayaPemain(Time.deltaTime);
        }
    }

    // =========================================================================
    // API PUBLIK: FOOTSTEPS, LOMPAT, & DETEKSI PERMUKAAN
    // =========================================================================

    public JenisPermukaanPijakan DeteksiPermukaanDiBawah(Transform playerTransform)
    {
        if (playerTransform == null) return JenisPermukaanPijakan.RumputHutan;

        Vector3 asal = playerTransform.position + Vector3.up * 0.4f;
        CharacterController cc = playerTransform.GetComponent<CharacterController>();
        if (cc != null)
        {
            float skalaY = Mathf.Abs(playerTransform.lossyScale.y);
            Vector3 pusat = playerTransform.TransformPoint(cc.center);
            asal = pusat + Vector3.down * (cc.height * 0.5f * skalaY - 0.35f);
        }

        int jumlahHit = Physics.RaycastNonAlloc(asal, Vector3.down, _bufferRayPermukaan, 1.5f, ~0, QueryTriggerInteraction.Collide);
        float terdekat = float.MaxValue;
        Collider colTerdekat = null;

        for (int i = 0; i < jumlahHit; i++)
        {
            Collider c = _bufferRayPermukaan[i].collider;
            if (c == null || c.transform.IsChildOf(playerTransform)) continue;

            // Prioritaskan deteksi air sungai jika kaki menyentuh RiverWater
            if (MengandungKata(c.gameObject.name, "Water") || MengandungKata(c.gameObject.name, "River"))
            {
                return JenisPermukaanPijakan.Air;
            }

            if (_bufferRayPermukaan[i].distance < terdekat)
            {
                terdekat = _bufferRayPermukaan[i].distance;
                colTerdekat = c;
            }
        }

        if (colTerdekat == null) return JenisPermukaanPijakan.RumputHutan;
        if (colTerdekat is TerrainCollider) return JenisPermukaanPijakan.RumputHutan;

        string namaObj = colTerdekat.gameObject.name;
        string namaInduk = colTerdekat.transform.parent != null ? colTerdekat.transform.parent.name : "";

        if (MengandungKata(namaObj, "Water") || MengandungKata(namaObj, "River"))
            return JenisPermukaanPijakan.Air;

        if (MengandungKata(namaObj, "House") || MengandungKata(namaObj, "Wood") ||
            MengandungKata(namaObj, "Floor") || MengandungKata(namaObj, "Stair") ||
            MengandungKata(namaObj, "Terrace") || MengandungKata(namaObj, "Roof") ||
            MengandungKata(namaObj, "Canopy") || MengandungKata(namaObj, "Bridge") ||
            MengandungKata(namaInduk, "House") || MengandungKata(namaInduk, "posko") ||
            MengandungKata(namaInduk, "gudang") || MengandungKata(namaInduk, "Wooden"))
        {
            return JenisPermukaanPijakan.Kayu;
        }

        if (MengandungKata(namaObj, "Ground") || MengandungKata(namaObj, "Grass") || MengandungKata(namaObj, "Bush"))
            return JenisPermukaanPijakan.RumputHutan;

        return JenisPermukaanPijakan.Batu;
    }

    public void MainkanFootstep(JenisPermukaanPijakan permukaan, bool sedangSprint, bool sedangJongkok = false)
    {
        if (_srcFootstep == null || Time.timeScale <= 0.0001f) return;

        AudioClip[] daftar = AmbilDaftarKlipPermukaan(permukaan);
        if (daftar == null || daftar.Length == 0) return;

        int idx = UnityEngine.Random.Range(0, daftar.Length);
        if (daftar.Length > 1 && idx == _indeksFootstepTerakhir)
        {
            idx = (idx + 1) % daftar.Length;
        }
        _indeksFootstepTerakhir = idx;

        AudioClip klip = daftar[idx];
        if (klip == null) return;

        // Alternasi halus kaki kiri & kanan + variasi pitch agar terdengar sangat organik
        float offsetKaki = _kakiKiriBerikutnya ? -0.03f : 0.03f;
        _kakiKiriBerikutnya = !_kakiKiriBerikutnya;

        float basePitch = sedangJongkok ? 0.91f : (sedangSprint ? 1.07f : 0.98f);
        _srcFootstep.pitch = Mathf.Clamp(basePitch + offsetKaki + UnityEngine.Random.Range(-0.045f, 0.045f), 0.80f, 1.25f);

        float volDasar = sedangJongkok ? 0.30f : (sedangSprint ? 0.78f : 0.54f);
        if (permukaan == JenisPermukaanPijakan.Air) volDasar *= 1.08f;
        _srcFootstep.PlayOneShot(klip, volDasar * GameSettings.SfxVolume);
    }

    public void MainkanLompat(JenisPermukaanPijakan permukaan)
    {
        if (_srcFootstep == null || Time.timeScale <= 0.0001f) return;

        if (klipLompat != null)
        {
            _srcFootstep.pitch = UnityEngine.Random.Range(0.95f, 1.06f);
            _srcFootstep.PlayOneShot(klipLompat, 0.68f * GameSettings.SfxVolume);
        }

        // Tambahkan bunyi tolakan pijakan sesuai permukaan
        MainkanFootstep(permukaan, true);
    }

    public void MainkanMendarat(JenisPermukaanPijakan permukaan, float kecepatanJatuh)
    {
        if (_srcFootstep == null || Time.timeScale <= 0.0001f) return;

        float intensitas = Mathf.Clamp(kecepatanJatuh / 14f, 0.35f, 1.0f);
        if (klipMendarat != null)
        {
            _srcFootstep.pitch = UnityEngine.Random.Range(0.92f, 1.04f);
            _srcFootstep.PlayOneShot(klipMendarat, 0.82f * intensitas * GameSettings.SfxVolume);
        }

        if (permukaan == JenisPermukaanPijakan.Air || permukaan == JenisPermukaanPijakan.Kayu)
        {
            MainkanFootstep(permukaan, intensitas > 0.65f);
        }
    }

    // =========================================================================
    // API PUBLIK: ALAT PEMADAM, ITEM, & UI
    // =========================================================================

    public void SetSemprotanAparAktif(bool aktif, bool mengenaiApiAktif)
    {
        if (aktif && !_targetSemprotApar && _srcSfxPemain != null && klipAparMulai != null && Time.timeScale > 0.0001f)
        {
            _srcSfxPemain.pitch = UnityEngine.Random.Range(0.96f, 1.05f);
            _srcSfxPemain.PlayOneShot(klipAparMulai, 0.68f * GameSettings.SfxVolume);
        }

        _targetSemprotApar = aktif;

        // Desisan uap saat busa APAR mengenai pohon yang sedang menyala
        if (aktif && mengenaiApiAktif && Time.timeScale > 0.0001f)
        {
            _timerDesisSemprotApi -= Time.deltaTime;
            if (_timerDesisSemprotApi <= 0f)
            {
                _timerDesisSemprotApi = 0.36f;
                if (_srcSfxPemain != null && klipDesisApi != null)
                {
                    _srcSfxPemain.pitch = UnityEngine.Random.Range(0.92f, 1.12f);
                    _srcSfxPemain.PlayOneShot(klipDesisApi, 0.44f * GameSettings.SfxVolume);
                }
            }
        }
    }

    public void MainkanAyunanAlat(JenisItemTangan jenis)
    {
        if (_srcSfxPemain == null || Time.timeScale <= 0.0001f) return;
        AudioClip klip = (jenis == JenisItemTangan.Cangkul || jenis == JenisItemTangan.Kapak) ? klipAyunBerat : klipAyunRingan;
        if (klip == null) return;

        _srcSfxPemain.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
        _srcSfxPemain.PlayOneShot(klip, 0.65f * GameSettings.SfxVolume);
    }

    public void MainkanHantamanCangkul()
    {
        if (_srcSfxPemain == null || klipCangkulTanah == null || Time.timeScale <= 0.0001f) return;
        _srcSfxPemain.pitch = UnityEngine.Random.Range(0.93f, 1.07f);
        _srcSfxPemain.PlayOneShot(klipCangkulTanah, 0.85f * GameSettings.SfxVolume);
    }

    public void MainkanSiramEmberAir()
    {
        if (_srcSfxPemain == null || Time.timeScale <= 0.0001f) return;
        AudioClip klipAir = (klipFootstepAir != null && klipFootstepAir.Length > 0) ? klipFootstepAir[0] : klipDesisApi;
        if (klipAir != null)
        {
            _srcSfxPemain.pitch = UnityEngine.Random.Range(0.92f, 1.06f);
            _srcSfxPemain.PlayOneShot(klipAir, 0.88f * GameSettings.SfxVolume);
        }
        if (klipDesisApi != null)
        {
            _srcSfxPemain.PlayOneShot(klipDesisApi, 0.42f * GameSettings.SfxVolume);
        }
    }

    public void MainkanSapuanJaring()
    {
        if (_srcSfxPemain == null || klipSapuanJaring == null || Time.timeScale <= 0.0001f) return;
        _srcSfxPemain.pitch = UnityEngine.Random.Range(0.95f, 1.08f);
        _srcSfxPemain.PlayOneShot(klipSapuanJaring, 0.76f * GameSettings.SfxVolume);
    }

    public void MainkanAmbilItem()
    {
        if (_srcSfxPemain == null || klipAmbilItem == null) return;
        _srcSfxPemain.pitch = UnityEngine.Random.Range(0.97f, 1.04f);
        _srcSfxPemain.PlayOneShot(klipAmbilItem, 0.78f * GameSettings.SfxVolume);
    }

    public void MainkanJatuhkanItem()
    {
        if (_srcSfxPemain == null || klipJatuhkanItem == null) return;
        _srcSfxPemain.pitch = UnityEngine.Random.Range(0.94f, 1.04f);
        _srcSfxPemain.PlayOneShot(klipJatuhkanItem, 0.72f * GameSettings.SfxVolume);
    }

    public void MainkanGantiSlot()
    {
        if (_srcSfxPemain == null || klipGantiSlot == null || Time.timeScale <= 0.0001f) return;
        _srcSfxPemain.pitch = UnityEngine.Random.Range(0.95f, 1.08f);
        _srcSfxPemain.PlayOneShot(klipGantiSlot, 0.50f * GameSettings.SfxVolume);
    }

    public void MainkanPakaiItem(JenisItemTangan jenis)
    {
        if (_srcSfxPemain == null) return;
        AudioClip klip = jenis == JenisItemTangan.TabungOksigen ? klipPakaiOksigen : klipPakaiMedkit;
        if (klip == null) return;

        _srcSfxPemain.pitch = 1.0f;
        _srcSfxPemain.PlayOneShot(klip, 0.80f * GameSettings.SfxVolume);
    }

    public void MainkanBatukAsap(float intensitas = 0.7f)
    {
        if (_srcSfxPemain == null || klipBatukAsap == null || Time.timeScale <= 0.0001f) return;
        float sfxVol = GameSettings.SfxVolume;
        if (sfxVol <= 0.001f) return;

        float bobot = Mathf.Clamp01(intensitas);
        _srcSfxPemain.pitch = UnityEngine.Random.Range(0.90f, 1.06f);
        _srcSfxPemain.PlayOneShot(klipBatukAsap, Mathf.Lerp(0.68f, 0.98f, bobot) * sfxVol);

        if (bobot >= 0.58f)
        {
            _timerBatukSusulan = UnityEngine.Random.Range(0.24f, 0.34f);
            _intensitasBatukSusulan = bobot * 0.76f;
        }
    }

    public void MainkanSentuhApi()
    {
        if (_srcSfxPemain == null || Time.timeScale <= 0.0001f) return;
        float sfxVol = GameSettings.SfxVolume;
        if (sfxVol <= 0.001f || klipDesisApi == null) return;

        _srcSfxPemain.pitch = UnityEngine.Random.Range(1.06f, 1.18f);
        _srcSfxPemain.PlayOneShot(klipDesisApi, 0.78f * sfxVol);
    }

    public void MainkanUiHover()
    {
        if (_srcUi == null || klipUiHover == null) return;
        _srcUi.pitch = UnityEngine.Random.Range(0.98f, 1.04f);
        _srcUi.PlayOneShot(klipUiHover, 0.45f * GameSettings.SfxVolume);
    }

    public void MainkanUiKlik(bool kembali = false)
    {
        if (_srcUi == null) return;
        AudioClip klip = kembali ? klipUiKembali : klipUiKlik;
        if (klip == null) return;

        _srcUi.pitch = 1.0f;
        _srcUi.PlayOneShot(klip, 0.75f * GameSettings.SfxVolume);
    }

    public void MainkanPreviewSliderVolume()
    {
        if (_srcUi == null || klipUiHover == null) return;
        if (Time.unscaledTime - _waktuPreviewSliderTerakhir < 0.085f) return;

        _waktuPreviewSliderTerakhir = Time.unscaledTime;
        _srcUi.pitch = 1.08f;
        _srcUi.PlayOneShot(klipUiHover, 0.55f * Mathf.Max(0.12f, GameSettings.SfxVolume));
    }

    public void MainkanTogglePause(bool dibuka)
    {
        if (_srcUi == null) return;
        AudioClip klip = dibuka ? klipPauseBuka : klipPauseTutup;
        if (klip == null) return;

        _srcUi.pitch = 1.0f;
        _srcUi.PlayOneShot(klip, 0.65f * GameSettings.SfxVolume);
    }

    // =========================================================================
    // INTERNAL: PEMBANGUNAN SUMBER AUDIO, EMITTER API 3D, & STATUS PEMAIN
    // =========================================================================

    private void IsiFallbackKlipProsedural()
    {
        if (klipFootstepRumput == null || klipFootstepRumput.Length == 0) klipFootstepRumput = ProceduralSfxLibrary.AmbilFootstepRumput();
        if (klipFootstepKayu == null || klipFootstepKayu.Length == 0) klipFootstepKayu = ProceduralSfxLibrary.AmbilFootstepKayu();
        if (klipFootstepAir == null || klipFootstepAir.Length == 0) klipFootstepAir = ProceduralSfxLibrary.AmbilFootstepAir();
        if (klipFootstepBatu == null || klipFootstepBatu.Length == 0) klipFootstepBatu = ProceduralSfxLibrary.AmbilFootstepBatu();

        if (klipLompat == null) klipLompat = ProceduralSfxLibrary.AmbilLompat();
        if (klipMendarat == null) klipMendarat = ProceduralSfxLibrary.AmbilMendarat();
        if (klipAparMulai == null) klipAparMulai = ProceduralSfxLibrary.AmbilAparMulai();
        if (klipAparSemprotLoop == null) klipAparSemprotLoop = ProceduralSfxLibrary.AmbilAparLoop();
        if (klipAyunRingan == null) klipAyunRingan = ProceduralSfxLibrary.AmbilAyunRingan();
        if (klipAyunBerat == null) klipAyunBerat = ProceduralSfxLibrary.AmbilAyunBerat();
        if (klipCangkulTanah == null) klipCangkulTanah = ProceduralSfxLibrary.AmbilCangkulTanah();
        if (klipSapuanJaring == null) klipSapuanJaring = ProceduralSfxLibrary.AmbilSapuanJaring();
        if (klipApiBerkobarLoop == null) klipApiBerkobarLoop = ProceduralSfxLibrary.AmbilApiBerkobarLoop();
        if (klipDesisApi == null) klipDesisApi = ProceduralSfxLibrary.AmbilDesisApi();
        if (klipSuksesPadam == null) klipSuksesPadam = ProceduralSfxLibrary.AmbilSuksesPadam();
        if (klipSemuaApiPadam == null) klipSemuaApiPadam = ProceduralSfxLibrary.AmbilSemuaApiPadam();
        if (klipAmbilItem == null) klipAmbilItem = ProceduralSfxLibrary.AmbilPickupItem();
        if (klipJatuhkanItem == null) klipJatuhkanItem = ProceduralSfxLibrary.AmbilDropItem();
        if (klipGantiSlot == null) klipGantiSlot = ProceduralSfxLibrary.AmbilGantiSlot();
        if (klipPakaiMedkit == null) klipPakaiMedkit = ProceduralSfxLibrary.AmbilPakaiMedkit();
        if (klipPakaiOksigen == null) klipPakaiOksigen = ProceduralSfxLibrary.AmbilPakaiOksigen();
        if (klipBatukAsap == null) klipBatukAsap = ProceduralSfxLibrary.AmbilBatukAsap();
        if (klipNapasLelah == null) klipNapasLelah = ProceduralSfxLibrary.AmbilNapasLelah();
        if (klipDetakJantung == null) klipDetakJantung = ProceduralSfxLibrary.AmbilDetakJantung();
        if (klipAmbienceHutanLoop == null) klipAmbienceHutanLoop = ProceduralSfxLibrary.AmbilAmbienceHutanLoop();
        if (klipUiHover == null) klipUiHover = ProceduralSfxLibrary.AmbilUiHover();
        if (klipUiKlik == null) klipUiKlik = ProceduralSfxLibrary.AmbilUiKlik();
        if (klipUiKembali == null) klipUiKembali = ProceduralSfxLibrary.AmbilUiKembali();
        if (klipPauseBuka == null) klipPauseBuka = ProceduralSfxLibrary.AmbilPauseBuka();
        if (klipPauseTutup == null) klipPauseTutup = ProceduralSfxLibrary.AmbilPauseTutup();
    }

    private void BangunSumberAudio()
    {
        _srcFootstep = BuatChildAudioSource("Audio_Footsteps", false, 0f);
        _srcSfxPemain = BuatChildAudioSource("Audio_PlayerSFX", false, 0f);
        _srcUi = BuatChildAudioSource("Audio_UI", false, 0f);
        _srcUi.ignoreListenerPause = true;

        _srcAparLoop = BuatChildAudioSource("Audio_AparSprayLoop", true, 0f);
        _srcAparLoop.clip = klipAparSemprotLoop;
        _srcAparLoop.volume = 0f;

        _srcAmbience = BuatChildAudioSource("Audio_ForestAmbience", true, 0f);
        _srcAmbience.clip = klipAmbienceHutanLoop;
        _srcAmbience.volume = 0.42f * GameSettings.AmbienceVolume;

        _srcBgMusic = BuatChildAudioSource("Audio_BackgroundMusic", true, 0f);
        _srcBgMusic.ignoreListenerPause = true;
        _srcBgMusic.priority = 32;
        _srcBgMusic.clip = AmbilKlipMusikAktif();
        _srcBgMusic.loop = HitungJumlahKlipMusik() <= 1;
        _srcBgMusic.volume = 0f;
        _faktorFadeInMusik = 0f;

        for (int i = 0; i < JumlahEmitterApi3D; i++)
        {
            AudioSource em = BuatChildAudioSource($"Audio_Fire3DEmitter_{i + 1}", true, 1f);
            em.clip = klipApiBerkobarLoop;
            em.rolloffMode = AudioRolloffMode.Linear;
            em.minDistance = 2.8f;
            em.maxDistance = 38f;
            em.dopplerLevel = 0f;
            em.pitch = 0.94f + i * 0.04f;
            em.volume = 0f;
            _emitterApi3D[i] = em;
        }
    }

    private AudioSource BuatChildAudioSource(string namaObj, bool loop, float spatialBlend)
    {
        Transform existing = transform.Find(namaObj);
        GameObject go = existing != null ? existing.gameObject : new GameObject(namaObj);
        if (existing == null) go.transform.SetParent(transform, false);

        AudioSource src = go.GetComponent<AudioSource>();
        if (src == null) src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = spatialBlend;
        return src;
    }

    private void TerapkanPerubahanVolume()
    {
        GameSettings.TerapkanKeAudioListener();

        if (_srcBgMusic != null)
        {
            float musicVol = GameSettings.MusicVolume;
            if (musicVol > 0.001f)
            {
                // Saat pemain menggeser slider volume musik, langsung terdengar sesuai nyaringnya tanpa tertahan fade-in awal
                _faktorFadeInMusik = 1f;
                PastikanMusikLatarBerjalan();
            }
            _srcBgMusic.volume = Mathf.Clamp01(musicVol * _faktorFadeInMusik);
        }
    }

    // =========================================================================
    // INTERNAL: PEMUTAR MUSIK LATAR (MENU UTAMA & GAMEPLAY)
    // =========================================================================

    private void MuatKlipMusikLatarOtomatis()
    {
        List<AudioClip> terkumpul = new List<AudioClip>();

        if (klipMusikLatar != null)
        {
            terkumpul.Add(klipMusikLatar);
        }

        if (daftarMusikLatar != null)
        {
            for (int i = 0; i < daftarMusikLatar.Length; i++)
            {
                AudioClip c = daftarMusikLatar[i];
                if (c != null && !terkumpul.Contains(c))
                {
                    terkumpul.Add(c);
                }
            }
        }

        // Muat dari BgMusicRegistry di Resources (bekerja di Editor maupun Standalone Build)
        BgMusicRegistry registry = Resources.Load<BgMusicRegistry>(NamaResourceBgMusicRegistry);
        if (registry != null && registry.daftarKlipMusik != null)
        {
            for (int i = 0; i < registry.daftarKlipMusik.Length; i++)
            {
                AudioClip c = registry.daftarKlipMusik[i];
                if (c != null && !terkumpul.Contains(c))
                {
                    terkumpul.Add(c);
                }
            }
        }

#if UNITY_EDITOR
        // Fallback langsung dari folder Assets/Audio/BG Music saat Play di Unity Editor
        if (terkumpul.Count == 0)
        {
            AudioClip klipDefault = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(PathDefaultBgMusic);
            if (klipDefault != null)
            {
                terkumpul.Add(klipDefault);
            }

            if (UnityEditor.AssetDatabase.IsValidFolder(FolderBgMusicAsset))
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets("t:AudioClip", new[] { FolderBgMusicAsset });
                for (int i = 0; i < guids.Length; i++)
                {
                    string assetPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                    AudioClip c = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
                    if (c != null && !terkumpul.Contains(c))
                    {
                        terkumpul.Add(c);
                    }
                }
            }
        }
#endif

        if (terkumpul.Count > 0)
        {
            daftarMusikLatar = terkumpul.ToArray();
            if (klipMusikLatar == null)
            {
                klipMusikLatar = daftarMusikLatar[0];
            }
        }
    }

    private int HitungJumlahKlipMusik()
    {
        if (daftarMusikLatar != null && daftarMusikLatar.Length > 0) return daftarMusikLatar.Length;
        return klipMusikLatar != null ? 1 : 0;
    }

    private AudioClip AmbilKlipMusikAktif()
    {
        if (daftarMusikLatar != null && daftarMusikLatar.Length > 0)
        {
            _indeksMusikSaatIni = Mathf.Clamp(_indeksMusikSaatIni, 0, daftarMusikLatar.Length - 1);
            if (daftarMusikLatar[_indeksMusikSaatIni] != null)
            {
                return daftarMusikLatar[_indeksMusikSaatIni];
            }
        }
        return klipMusikLatar;
    }

    public void PastikanMusikLatarBerjalan()
    {
        if (_srcBgMusic == null) return;

        if (_srcBgMusic.clip == null)
        {
            MuatKlipMusikLatarOtomatis();
            _srcBgMusic.clip = AmbilKlipMusikAktif();
            _srcBgMusic.loop = HitungJumlahKlipMusik() <= 1;
        }

        if (_srcBgMusic.clip == null || GameSettings.MusicVolume <= 0.001f)
            return;

        if (_srcBgMusic.clip.loadState == AudioDataLoadState.Unloaded)
        {
            _srcBgMusic.clip.LoadAudioData();
        }

        if (_srcBgMusic.clip.loadState == AudioDataLoadState.Loading)
            return;

        if (!_srcBgMusic.isPlaying)
        {
            if (_musikDiPauseKarenaVolumeNol)
            {
                _musikDiPauseKarenaVolumeNol = false;
                _srcBgMusic.UnPause();
            }

            if (!_srcBgMusic.isPlaying)
            {
                _srcBgMusic.Play();
            }
        }
    }

    private void PerbaruiMusikLatar(float unscaledDt, float musicVol)
    {
        if (_srcBgMusic == null) return;

        if (_srcBgMusic.clip == null)
        {
            MuatKlipMusikLatarOtomatis();
            _srcBgMusic.clip = AmbilKlipMusikAktif();
            if (_srcBgMusic.clip == null) return;
        }

        int jumlahKlip = HitungJumlahKlipMusik();
        _srcBgMusic.loop = jumlahKlip <= 1;

        if (musicVol <= 0.001f)
        {
            _srcBgMusic.volume = 0f;
            if (_srcBgMusic.isPlaying)
            {
                _srcBgMusic.Pause();
                _musikDiPauseKarenaVolumeNol = true;
            }
            return;
        }

        if (!_srcBgMusic.isPlaying)
        {
            if (_srcBgMusic.clip.loadState == AudioDataLoadState.Unloaded)
            {
                _srcBgMusic.clip.LoadAudioData();
                return;
            }

            if (_srcBgMusic.clip.loadState == AudioDataLoadState.Loading)
            {
                return;
            }

            if (_musikDiPauseKarenaVolumeNol)
            {
                _musikDiPauseKarenaVolumeNol = false;
                _srcBgMusic.UnPause();
            }

            if (!_srcBgMusic.isPlaying)
            {
                // Bila terdapat lebih dari satu lagu di folder BG Music, lanjutkan ke lagu berikutnya setelah lagu selesai
                if (jumlahKlip > 1 && _srcBgMusic.time <= 0.01f && _faktorFadeInMusik >= 0.99f)
                {
                    _indeksMusikSaatIni = (_indeksMusikSaatIni + 1) % jumlahKlip;
                    _srcBgMusic.clip = AmbilKlipMusikAktif();
                    if (_srcBgMusic.clip != null && _srcBgMusic.clip.loadState == AudioDataLoadState.Unloaded)
                    {
                        _srcBgMusic.clip.LoadAudioData();
                        return;
                    }
                }

                if (_srcBgMusic.clip != null && _srcBgMusic.clip.loadState == AudioDataLoadState.Loaded)
                {
                    _srcBgMusic.Play();
                }
            }
        }

        if (_faktorFadeInMusik < 1f)
        {
            _faktorFadeInMusik = Mathf.MoveTowards(_faktorFadeInMusik, 1f, 1.25f * unscaledDt);
        }

        _srcBgMusic.volume = Mathf.Clamp01(musicVol * _faktorFadeInMusik);
    }

    private void SaatAdaApiPohonPadam(int totalPadam, FlammableTree pohon)
    {
        MainkanUmpanBalikSuksesPadam();
    }

    private void SaatAdaApiGambutPadam(int totalGambutPadam, PeatFire gambut)
    {
        MainkanUmpanBalikSuksesPadam();
    }

    private void SaatGambutTerbuka(PeatFire gambut)
    {
        if (_srcSfxPemain == null) return;
        if (klipDesisApi != null)
        {
            _srcSfxPemain.pitch = 0.88f;
            _srcSfxPemain.PlayOneShot(klipDesisApi, 0.58f * GameSettings.SfxVolume);
        }
    }

    private void MainkanUmpanBalikSuksesPadam()
    {
        if (_srcSfxPemain == null) return;

        if (klipDesisApi != null)
        {
            _srcSfxPemain.pitch = 1.0f;
            _srcSfxPemain.PlayOneShot(klipDesisApi, 0.72f * GameSettings.SfxVolume);
        }

        int sisaAktif = FlammableTree.HitungApiPohonAktif() + PeatFire.HitungApiGambutAktif();
        AudioClip chime = (sisaAktif == 0 && klipSemuaApiPadam != null) ? klipSemuaApiPadam : klipSuksesPadam;
        if (chime != null && _srcUi != null)
        {
            _srcUi.pitch = 1.0f;
            _srcUi.PlayOneShot(chime, 0.82f * GameSettings.SfxVolume);
        }
    }

    private void PerbaruiEmitterApi3D(bool sedangDijeda, float ambVol)
    {
        if (sedangDijeda || ambVol <= 0.001f)
        {
            for (int i = 0; i < JumlahEmitterApi3D; i++)
            {
                if (_emitterApi3D[i] != null && _emitterApi3D[i].isPlaying)
                    _emitterApi3D[i].Pause();
            }
            return;
        }

        Camera cam = Camera.main;
        Vector3 posisiPendengar = cam != null ? cam.transform.position : transform.position;

        // Cari Campfire_Outpost sekali tiap beberapa detik bila belum tercatat
        _timerCekCampfire -= Time.unscaledDeltaTime;
        if (_campfireTransform == null && _timerCekCampfire <= 0f)
        {
            _timerCekCampfire = 3.0f;
            GameObject cf = GameObject.Find("Campfire_Outpost");
            if (cf != null) _campfireTransform = cf.transform;
        }

        // Ambil hingga 3 pohon terbakar terdekat + 1 slot untuk Campfire_Outpost jika dekat
        IReadOnlyList<FlammableTree> semua = FlammableTree.SemuaPohon;
        FlammableTree p0 = null, p1 = null, p2 = null;
        float d0 = float.MaxValue, d1 = float.MaxValue, d2 = float.MaxValue;

        if (semua != null)
        {
            for (int i = 0; i < semua.Count; i++)
            {
                FlammableTree p = semua[i];
                if (p == null || !p.IsTerbakar || p.IntensitasApi <= 0.02f) continue;

                float dSq = (p.transform.position - posisiPendengar).sqrMagnitude;
                if (dSq > 45f * 45f) continue;

                if (dSq < d0)
                {
                    d2 = d1; p2 = p1;
                    d1 = d0; p1 = p0;
                    d0 = dSq; p0 = p;
                }
                else if (dSq < d1)
                {
                    d2 = d1; p2 = p1;
                    d1 = dSq; p1 = p;
                }
                else if (dSq < d2)
                {
                    d2 = dSq; p2 = p;
                }
            }
        }

        AturSatuEmitterApi(_emitterApi3D[0], p0 != null ? p0.transform : null, p0 != null ? p0.IntensitasApi : 0f, ambVol * 0.80f, 0.0f);
        AturSatuEmitterApi(_emitterApi3D[1], p1 != null ? p1.transform : null, p1 != null ? p1.IntensitasApi : 0f, ambVol * 0.72f, 0.9f);
        AturSatuEmitterApi(_emitterApi3D[2], p2 != null ? p2.transform : null, p2 != null ? p2.IntensitasApi : 0f, ambVol * 0.65f, 1.8f);

        bool campfireDekat = _campfireTransform != null &&
                             _campfireTransform.gameObject.activeInHierarchy &&
                             (_campfireTransform.position - posisiPendengar).sqrMagnitude <= 30f * 30f;
        AturSatuEmitterApi(_emitterApi3D[3], campfireDekat ? _campfireTransform : null, campfireDekat ? 0.55f : 0f, ambVol * 0.55f, 2.5f);
    }

    private static void AturSatuEmitterApi(AudioSource src, Transform target, float intensitas, float skalaVolume, float offsetWaktuAwal)
    {
        if (src == null) return;

        if (target == null || intensitas <= 0.01f)
        {
            src.volume = 0f;
            if (src.isPlaying) src.Pause();
            return;
        }

        src.transform.position = target.position + Vector3.up * 1.4f;
        src.volume = Mathf.Clamp01(intensitas * skalaVolume);
        if (!src.isPlaying && src.clip != null)
        {
            if (src.time <= 0.01f && offsetWaktuAwal < src.clip.length)
            {
                src.time = offsetWaktuAwal;
            }
            src.Play();
        }
    }

    private void PerbaruiSfxStatusBahayaPemain(float dt)
    {
        if (dt <= 0f || _srcSfxPemain == null) return;

        PlayerStats stats = PlayerStats.Instance;
        if (stats == null || stats.IsMati) return;

        float sfxVol = GameSettings.SfxVolume;
        if (sfxVol <= 0.001f) return;

        // 1. Suara napas terengah saat stamina sprint baru saja habis
        bool lelahSekarang = stats.KeletihanSprint;
        if (lelahSekarang && !_sebelumnyaLelahSprint && klipNapasLelah != null)
        {
            _srcSfxPemain.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
            _srcSfxPemain.PlayOneShot(klipNapasLelah, 0.62f * sfxVol);
        }
        _sebelumnyaLelahSprint = lelahSekarang;

        // 2. Suara batuk susulan yang tersinkron dengan siklus batuk di PlayerStats
        if (_timerBatukSusulan > 0f)
        {
            _timerBatukSusulan -= dt;
            if (_timerBatukSusulan <= 0f && klipBatukAsap != null)
            {
                _srcSfxPemain.pitch = UnityEngine.Random.Range(0.86f, 0.98f);
                _srcSfxPemain.PlayOneShot(klipBatukAsap, Mathf.Lerp(0.55f, 0.85f, _intensitasBatukSusulan) * sfxVol);
            }
        }

        // 3. Desis panas api saat berdiri terlalu dekat kobaran api
        if (stats.SedangTerkenaPanasApi)
        {
            _timerDesisPanasTubuh -= dt;
            if (_timerDesisPanasTubuh <= 0f && klipDesisApi != null)
            {
                _timerDesisPanasTubuh = 1.25f;
                _srcSfxPemain.pitch = 1.18f;
                _srcSfxPemain.PlayOneShot(klipDesisApi, 0.42f * sfxVol);
            }
        }

        // 4. Detak jantung saat Health kritis (< 28%)
        if (stats.RasioHealth <= 0.28f)
        {
            _timerDetakJantung -= dt;
            if (_timerDetakJantung <= 0f && klipDetakJantung != null)
            {
                _timerDetakJantung = Mathf.Lerp(0.68f, 1.05f, stats.RasioHealth / 0.28f);
                _srcSfxPemain.pitch = 1.0f;
                _srcSfxPemain.PlayOneShot(klipDetakJantung, 0.72f * sfxVol);
            }
        }
        else
        {
            _timerDetakJantung = 0f;
        }
    }

    private AudioClip[] AmbilDaftarKlipPermukaan(JenisPermukaanPijakan permukaan)
    {
        switch (permukaan)
        {
            case JenisPermukaanPijakan.Kayu: return klipFootstepKayu;
            case JenisPermukaanPijakan.Air: return klipFootstepAir;
            case JenisPermukaanPijakan.Batu: return klipFootstepBatu;
            default: return klipFootstepRumput;
        }
    }

    private static bool MengandungKata(string sumber, string kata)
    {
        return !string.IsNullOrEmpty(sumber) && sumber.IndexOf(kata, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
