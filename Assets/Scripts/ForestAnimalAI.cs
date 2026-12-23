using System.Collections.Generic;
using UnityEngine;

public enum JenisBinatang
{
    Rusa = 0,
    Kelinci = 1,
    Rubah = 2,
    Burung = 3,
    Serigala = 4,
    Beruang = 5
}

/// <summary>
/// Pengendali perilaku & animasi prosedural binatang hutan liar:
/// - Rusa, Kelinci, dan Rubah berkeliaran di daratan Terrain, merumput/diam sesekali,
///   menghindari air sungai & rintangan, serta lari menjauh dari kobaran api atau pemain yang berlari.
/// - Burung terbang berputar anggun di atas hutan, mengepakkan sayap & meluncur, serta menghindar dari api.
/// </summary>
[DisallowMultipleComponent]
public class ForestAnimalAI : MonoBehaviour
{
    private static readonly List<ForestAnimalAI> _semuaBinatang = new List<ForestAnimalAI>();
    public static IReadOnlyList<ForestAnimalAI> SemuaBinatang => _semuaBinatang;
    public static int JumlahHewanDiselamatkan { get; private set; }
    public static int JumlahHewanBuasDitangkap { get; private set; }

    public static void ResetCounterHewanDiselamatkan()
    {
        JumlahHewanDiselamatkan = 0;
        JumlahHewanBuasDitangkap = 0;
    }

    public static int HitungTotalHewanBisaDiselamatkan()
    {
        int total = 0;
        for (int i = 0; i < _semuaBinatang.Count; i++)
        {
            ForestAnimalAI a = _semuaBinatang[i];
            if (a != null && !a.adalahHewanBuas) total++;
        }
        return total;
    }

    public static int HitungSisaHewanJinak()
    {
        int total = 0;
        for (int i = 0; i < _semuaBinatang.Count; i++)
        {
            ForestAnimalAI a = _semuaBinatang[i];
            if (a != null && !a.adalahHewanBuas && !a._sudahDiselamatkan) total++;
        }
        return total;
    }

    public static int HitungSisaHewanBuas()
    {
        int total = 0;
        for (int i = 0; i < _semuaBinatang.Count; i++)
        {
            ForestAnimalAI a = _semuaBinatang[i];
            if (a != null && a.adalahHewanBuas && !a._sudahDiselamatkan) total++;
        }
        return total;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _semuaBinatang.Clear();
        JumlahHewanDiselamatkan = 0;
        JumlahHewanBuasDitangkap = 0;
    }

    [Header("Identitas, Status Buas/Jinak, & Wilayah Jelajah")]
    public JenisBinatang jenis = JenisBinatang.Rusa;
    public string namaTampil = "Rusa Hutan";
    public bool adalahHewanBuas = false;
    public Vector3 posisiAsal;
    public float radiusJelajah = 26f;
    public float batasMinX = -220f;
    public float batasMaxX = 220f;
    public float batasMinZ = -220f;
    public float batasMaxZ = 220f;
    public float permukaanAirY = 8.1f;

    [Header("Kecepatan Gerak")]
    public float kecepatanJalan = 2.4f;
    public float kecepatanLari = 7.2f;
    public float tinggiTerbangTarget = 16f;

    [Header("Pivot Animasi Prosedural")]
    public Transform badanPivot;
    public Transform kepalaPivot;
    public Transform ekorPivot;
    public Transform kakiDepanKiri;
    public Transform kakiDepanKanan;
    public Transform kakiBelakangKiri;
    public Transform kakiBelakangKanan;
    public Transform sayapKiriPivot;
    public Transform sayapKananPivot;

    [Header("Penanda Status Visual (Bisa Diselamatkan vs Hewan Buas)")]
    public Transform penandaPivot;
    public CanvasGroup penandaCanvasGroup;
    public Transform permataPenanda;

    public bool BisaDiselamatkan => !adalahHewanBuas && !_sudahDiselamatkan;
    public bool SudahDiselamatkan => _sudahDiselamatkan;
    public bool SedangTerbius => _sedangTerbius;
    public bool BisaDitangkapTali => adalahHewanBuas && _sedangTerbius && !_sudahDiselamatkan;

    private Vector3 _targetGerak;
    private bool _sedangDiam;
    private bool _sedangLari;
    private bool _sudahDiselamatkan;
    private bool _sedangEvakuasi;
    private float _timerEvakuasi;
    private bool _sedangTerbius;
    private float _timerBius;
    private float _timerDiusir;
    private Vector3 _sumberUsir;
    private MaterialPropertyBlock _mpb;
    private float _waktuSerangTerakhir = -999f;

    // Karakteristik Khusus Predator (Serigala = Panggil Kawanan, Beruang = Kejar Ganas) & Audio 3D Hewan
    private bool _sudahPanggilKawanan;
    private float _sudutKepungSerigala;
    private float _timerKawananAktif;
    private float _timerKejarBeruang;
    private bool _beruangSedangMengamuk;
    private AudioSource _audioHewan;
    private float _timerSuaraAmbient;
    private float _waktuSuaraTerakhir = -999f;
    private float _timerState;
    private float _faseAnimasi;
    private float _sudutOrbitBurung;
    private float _arahOrbitBurung = 1f;
    private float _radiusOrbitBurung = 22f;
    private float _faseAcak;

    private Vector3 _posisiBadanDasar;
    private Vector3 _posLokalPenandaDasar;
    private Vector3 _skalaDasar = Vector3.one;
    private Quaternion _rotKepalaDasar = Quaternion.identity;
    private Quaternion _rotEkorDasar = Quaternion.identity;
    private PlayerMovement _playerMovement;
    private Camera _kameraUtama;
    private Terrain[] _terrains;

    public void Konfigurasi(
        JenisBinatang jenisBinatang,
        Vector3 asal,
        float radius,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        float airY,
        float kecJalan,
        float kecLari,
        float tinggiTerbang,
        string namaHewan = "",
        bool buas = false)
    {
        jenis = jenisBinatang;
        if (!string.IsNullOrEmpty(namaHewan)) namaTampil = namaHewan;
        adalahHewanBuas = buas;
        posisiAsal = asal;
        radiusJelajah = Mathf.Max(6f, radius);
        batasMinX = minX;
        batasMaxX = maxX;
        batasMinZ = minZ;
        batasMaxZ = maxZ;
        permukaanAirY = airY;
        kecepatanJalan = kecJalan;
        kecepatanLari = kecLari;
        tinggiTerbangTarget = tinggiTerbang;
    }

    public bool Selamatkan(bool menggunakanJaring = false)
    {
        if (_sudahDiselamatkan) return false;

        if (adalahHewanBuas)
        {
            GameAudioManager.Instance?.MainkanUiKlik(true);
            if (_sedangTerbius)
            {
                PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                    "HEWAN TERBIUS!",
                    $"Gunakan Tali untuk mengikat {namaTampil}",
                    new Color(0.98f, 0.78f, 0.22f, 1f),
                    2.5f
                );
            }
            else
            {
                PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                    "HEWAN BUAS!",
                    "Bius dulu dengan Tranquilizer (cari di dekat Gubuk)",
                    new Color(0.96f, 0.24f, 0.34f, 1f),
                    2.5f
                );
            }
            return false;
        }

        if (!menggunakanJaring)
        {
            GameAudioManager.Instance?.MainkanUiKlik(true);
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "WAJIB GUNAKAN JARING!",
                $"Pegang Jaring terlebih dahulu untuk menyelamatkan {namaTampil}",
                new Color(1.0f, 0.78f, 0.26f, 1f),
                2.5f
            );
            return false;
        }

        _sudahDiselamatkan = true;
        _sedangEvakuasi = true;
        _timerEvakuasi = 0f;

        Collider rootCol = GetComponent<Collider>();
        if (rootCol != null) rootCol.enabled = false;
        if (penandaPivot != null) penandaPivot.gameObject.SetActive(false);

        JumlahHewanDiselamatkan++;
        MainkanSuaraHewan(false, 0.90f, true);
        GameAudioManager.Instance?.MainkanAmbilItem();

        int totalJinak = JumlahHewanDiselamatkan + HitungSisaHewanJinak();
        PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
            $"HEWAN DISELAMATKAN: {namaTampil.ToUpperInvariant()}!",
            $"Total terselamatkan: {JumlahHewanDiselamatkan} / {totalJinak}",
            new Color(0.18f, 0.90f, 0.48f, 1f),
            2.6f
        );
        return true;
    }

    public void UsirDenganAir(Vector3 sumber, float durasi)
    {
        if (!adalahHewanBuas || _sudahDiselamatkan || _sedangTerbius) return;

        if (_timerDiusir <= 0f)
        {
            MainkanSuaraHewan(true, 0.85f, true);
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                $"{namaTampil.ToUpperInvariant()} MENJAUH!",
                "Semprotan air membuatnya mundur — siapkan Tranquilizer",
                new Color(0.35f, 0.80f, 1f, 1f),
                2.2f
            );
        }

        _timerDiusir = Mathf.Max(_timerDiusir, durasi);
        _sumberUsir = sumber;
    }

    public bool Bius()
    {
        if (!adalahHewanBuas)
        {
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "HEWAN JINAK",
                "Tidak perlu dibius — gunakan Jaring untuk menyelamatkan",
                new Color(0.18f, 0.90f, 0.48f, 1f),
                2.2f
            );
            return false;
        }

        if (_sudahDiselamatkan) return false;

        _sedangTerbius = true;
        _timerBius = 25f;
        _timerDiusir = 0f;
        _sedangLari = false;
        _sedangDiam = true;

        PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
            $"{namaTampil.ToUpperInvariant()} TERBIUS!",
            "Segera ikat dengan Tali sebelum sadar (25 detik)",
            new Color(0.98f, 0.78f, 0.22f, 1f),
            2.8f
        );
        PerbaruiWarnaPenanda();
        return true;
    }

    public bool TangkapDenganTali()
    {
        if (_sudahDiselamatkan) return false;

        if (!adalahHewanBuas)
        {
            GameAudioManager.Instance?.MainkanUiKlik(true);
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "WAJIB GUNAKAN JARING!",
                $"Satwa hijau ({namaTampil}) hanya bisa diselamatkan menggunakan Jaring, bukan Tali",
                new Color(1.0f, 0.78f, 0.26f, 1f),
                2.5f
            );
            return false;
        }

        if (!_sedangTerbius)
        {
            GameAudioManager.Instance?.MainkanUiKlik(true);
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "BELUM TERBIUS!",
                "Tembak dengan Tranquilizer dulu, baru ikat dengan Tali",
                new Color(0.96f, 0.24f, 0.34f, 1f),
                2.5f
            );
            return false;
        }

        _sudahDiselamatkan = true;
        _sedangTerbius = false;
        _sedangEvakuasi = true;
        _timerEvakuasi = 0f;

        Collider rootCol = GetComponent<Collider>();
        if (rootCol != null) rootCol.enabled = false;
        if (penandaPivot != null) penandaPivot.gameObject.SetActive(false);

        JumlahHewanBuasDitangkap++;
        GameAudioManager.Instance?.MainkanAmbilItem();

        int totalBuas = JumlahHewanBuasDitangkap + HitungSisaHewanBuas();
        PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
            $"HEWAN BUAS DITANGKAP: {namaTampil.ToUpperInvariant()}!",
            $"Total ditangkap: {JumlahHewanBuasDitangkap} / {totalBuas}",
            new Color(0.18f, 0.90f, 0.48f, 1f),
            2.6f
        );
        return true;
    }

    private void PerbaruiWarnaPenanda()
    {
        if (permataPenanda == null) return;
        MeshRenderer mr = permataPenanda.GetComponent<MeshRenderer>();
        if (mr == null) return;

        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        Color warna = !adalahHewanBuas
            ? new Color(0.14f, 0.90f, 0.46f, 1f)
            : (_sedangTerbius ? new Color(0.98f, 0.78f, 0.22f, 1f) : new Color(0.96f, 0.24f, 0.36f, 1f));

        mr.GetPropertyBlock(_mpb);
        _mpb.SetColor("_BaseColor", warna);
        _mpb.SetColor("_Color", warna);
        mr.SetPropertyBlock(_mpb);
    }

    private void OnEnable()
    {
        if (!_semuaBinatang.Contains(this))
        {
            _semuaBinatang.Add(this);
        }
    }

    private void OnDisable()
    {
        _semuaBinatang.Remove(this);
    }

    private void Start()
    {
        _faseAcak = Random.Range(0f, Mathf.PI * 2f);
        _sudutOrbitBurung = Random.Range(0f, Mathf.PI * 2f);
        _arahOrbitBurung = Random.value > 0.5f ? 1f : -1f;
        _radiusOrbitBurung = Mathf.Clamp(radiusJelajah, 14f, 38f);

        if (badanPivot != null) _posisiBadanDasar = badanPivot.localPosition;
        if (penandaPivot != null) _posLokalPenandaDasar = penandaPivot.localPosition;
        _skalaDasar = transform.localScale;
        if (_skalaDasar.sqrMagnitude < 0.001f) _skalaDasar = Vector3.one;
        if (kepalaPivot != null) _rotKepalaDasar = kepalaPivot.localRotation;
        if (ekorPivot != null) _rotEkorDasar = ekorPivot.localRotation;
        _timerSuaraAmbient = Random.Range(2.5f, 12.0f);
        SiapkanAudioHewan();

        _terrains = Terrain.activeTerrains;
        _targetGerak = transform.position;
        _sedangDiam = Random.value > 0.45f;
        _timerState = Random.Range(1.2f, 4.2f);
        PerbaruiWarnaPenanda();
    }

    private void Update()
    {
        if (!GameMenuController.IsGameplayActive)
            return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (_sedangEvakuasi)
        {
            _timerEvakuasi += dt;
            float t = Mathf.Clamp01(_timerEvakuasi / 0.35f);
            transform.position += Vector3.up * (1.8f * dt);
            transform.localScale = _skalaDasar * Mathf.Lerp(1f, 0.02f, t);
            if (t >= 1f)
            {
                gameObject.SetActive(false);
            }
            return;
        }

        if (_timerDiusir > 0f)
        {
            _timerDiusir = Mathf.Max(0f, _timerDiusir - dt);
        }

        if (_sedangTerbius)
        {
            _timerBius -= dt;
            if (badanPivot != null)
            {
                badanPivot.localRotation = Quaternion.Slerp(
                    badanPivot.localRotation,
                    Quaternion.Euler(0f, 0f, 78f),
                    1f - Mathf.Exp(-5f * dt)
                );
            }
            if (CobaSampleTinggiTerrain(transform.position.x, transform.position.z, out float tinggiTanahBius))
            {
                Vector3 p = transform.position;
                p.y = Mathf.Lerp(p.y, tinggiTanahBius, 1f - Mathf.Exp(-10f * dt));
                transform.position = p;
            }
            if (_timerBius <= 0f)
            {
                _sedangTerbius = false;
                PerbaruiWarnaPenanda();
                PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                    $"{namaTampil.ToUpperInvariant()} SADAR KEMBALI!",
                    "Bius habis — tembak lagi lalu segera ikat dengan Tali",
                    new Color(0.96f, 0.24f, 0.34f, 1f),
                    2.6f
                );
            }
            return;
        }

        if (jenis == JenisBinatang.Burung)
        {
            PerbaruiPerilakuBurung(dt);
        }
        else
        {
            PerbaruiPerilakuDarat(dt);
        }

        PerbaruiSuaraAmbientHewan(dt);
    }

    private void LateUpdate()
    {
        if (penandaPivot == null) return;

        if (!GameMenuController.IsGameplayActive || _sudahDiselamatkan)
        {
            if (penandaCanvasGroup != null) penandaCanvasGroup.alpha = 0f;
            if (permataPenanda != null && permataPenanda.gameObject.activeSelf)
            {
                permataPenanda.gameObject.SetActive(false);
            }
            return;
        }

        if (_kameraUtama == null) _kameraUtama = Camera.main;
        if (_kameraUtama == null) return;

        Transform camTr = _kameraUtama.transform;

        // Highlight di atas hewan HANYA muncul jika pemain sudah mendekati hewan tersebut
        // agar pemain tidak langsung tahu dari jauh apakah hewan itu jinak atau berbahaya!
        float jarak;
        if (jenis == JenisBinatang.Burung)
        {
            Vector2 dXZ = new Vector2(penandaPivot.position.x - camTr.position.x, penandaPivot.position.z - camTr.position.z);
            jarak = dXZ.magnitude;
        }
        else
        {
            jarak = Vector3.Distance(penandaPivot.position, camTr.position);
        }

        const float jarakPenuh = 9.5f;
        const float jarakBatasMuncul = 13.5f;
        float alpha = jarak <= jarakPenuh
            ? 1f
            : Mathf.Clamp01(1f - (jarak - jarakPenuh) / (jarakBatasMuncul - jarakPenuh));

        if (penandaCanvasGroup != null)
        {
            penandaCanvasGroup.alpha = alpha;
        }

        bool tampil = alpha > 0.01f;
        if (permataPenanda != null && permataPenanda.gameObject.activeSelf != tampil)
        {
            permataPenanda.gameObject.SetActive(tampil);
        }

        if (tampil)
        {
            bool buasAktif = adalahHewanBuas && !_sedangTerbius;
            penandaPivot.rotation = Quaternion.LookRotation(penandaPivot.position - camTr.position, Vector3.up);
            float bob = Mathf.Sin(Time.time * (buasAktif ? 4.4f : 2.6f) + _faseAcak) * 0.06f;
            penandaPivot.localPosition = _posLokalPenandaDasar + new Vector3(0f, bob, 0f);

            if (permataPenanda != null)
            {
                float kecPutar = buasAktif ? 140f : 75f;
                permataPenanda.Rotate(Vector3.up, kecPutar * Time.deltaTime, Space.Self);
                float skalaDenyut = buasAktif
                    ? 1f + Mathf.Sin(Time.time * 6.5f + _faseAcak) * 0.16f
                    : 1f + Mathf.Sin(Time.time * 3.2f + _faseAcak) * 0.08f;
                permataPenanda.localScale = Vector3.one * (0.26f * skalaDenyut);
            }
        }
    }

    // =========================================================================
    // PERILAKU BINATANG DARAT (RUSA, KELINCI, RUBAH)
    // =========================================================================

    public void TandaiSebagaiAnggotaKawanan(float sudutKepungDerajat)
    {
        _sudahPanggilKawanan = true;
        _sudutKepungSerigala = sudutKepungDerajat;
        _timerKawananAktif = 14f;
        _sedangDiam = false;
        _sedangLari = true;
    }

    public void TerimaPanggilanKawanan(Vector3 posisiPemain, float sudutKepungDerajat)
    {
        if (jenis != JenisBinatang.Serigala || _sudahDiselamatkan || _sedangTerbius) return;
        _sudahPanggilKawanan = true;
        _sudutKepungSerigala = sudutKepungDerajat;
        _timerKawananAktif = 14f;
        _sedangDiam = false;
        _sedangLari = true;
        _targetGerak = posisiPemain;
    }

    private void SiapkanAudioHewan()
    {
        if (_audioHewan != null) return;
        _audioHewan = gameObject.GetComponent<AudioSource>();
        if (_audioHewan == null)
        {
            _audioHewan = gameObject.AddComponent<AudioSource>();
        }
        _audioHewan.playOnAwake = false;
        _audioHewan.loop = false;
        _audioHewan.spatialBlend = 1.0f; // Audio 3D spasial dari posisi hewan di hutan
        _audioHewan.rolloffMode = AudioRolloffMode.Logarithmic;
        _audioHewan.minDistance = adalahHewanBuas ? 6.5f : 4.0f;
        _audioHewan.maxDistance = adalahHewanBuas ? 68f : 46f;
        _audioHewan.dopplerLevel = 0.25f;
    }

    public void MainkanSuaraHewan(bool agresif = false, float skalaVolume = 1.0f, bool abaikanCooldown = false)
    {
        if (_sudahDiselamatkan && !abaikanCooldown) return;
        if (!abaikanCooldown && (Time.time - _waktuSuaraTerakhir) < 1.35f) return;

        SiapkanAudioHewan();
        AudioClip klip = ProceduralSfxLibrary.AmbilSuaraHewan(jenis, agresif);
        if (klip == null || _audioHewan == null) return;

        float vol = Mathf.Clamp01(GameSettings.SfxVolume * (adalahHewanBuas ? 0.95f : 0.72f) * skalaVolume);
        if (vol <= 0.005f) return;

        _waktuSuaraTerakhir = Time.time;
        _audioHewan.pitch = Random.Range(0.92f, 1.09f);
        _audioHewan.PlayOneShot(klip, vol);
    }

    private void PerbaruiSuaraAmbientHewan(float dt)
    {
        if (_sudahDiselamatkan || _sedangTerbius) return;

        _timerSuaraAmbient -= dt;
        if (_timerSuaraAmbient > 0f) return;

        // Interval acak agar hutan terdengar hidup namun tidak berisik berlebihan
        _timerSuaraAmbient = adalahHewanBuas
            ? Random.Range(9.0f, 16.5f)
            : (jenis == JenisBinatang.Burung ? Random.Range(5.5f, 11.5f) : Random.Range(8.0f, 15.0f));

        if (_kameraUtama == null) _kameraUtama = Camera.main;
        if (_kameraUtama == null) return;

        float maksDengar = adalahHewanBuas ? 58f : 42f;
        float distSq = (transform.position - _kameraUtama.transform.position).sqrMagnitude;
        if (distSq <= maksDengar * maksDengar)
        {
            MainkanSuaraHewan(false, 0.75f, false);
        }
    }

    private void PerbaruiPerilakuDarat(float dt)
    {
        Vector3 pos = transform.position;
        Vector3 arahBahaya = HitungArahMenjauhDariBahaya(pos, out bool adaAncamanApi, out bool adaAncamanPemain);

        if (adaAncamanApi)
        {
            _sedangDiam = false;
            _sedangLari = true;
            _timerState = 1.6f;
            Vector3 kandidat = pos + arahBahaya * 16f;
            if (CobaValidasiTitikDaratan(ref kandidat))
            {
                _targetGerak = kandidat;
            }
            else
            {
                Vector3 alternatif = Quaternion.Euler(0f, 60f, 0f) * arahBahaya;
                Vector3 k2 = pos + alternatif * 16f;
                if (CobaValidasiTitikDaratan(ref k2)) _targetGerak = k2;
            }
        }
        else if (_timerDiusir > 0f)
        {
            Vector3 arahUsir = pos - _sumberUsir;
            arahUsir.y = 0f;
            arahUsir = arahUsir.sqrMagnitude > 0.01f ? arahUsir.normalized : transform.forward;
            _sedangDiam = false;
            _sedangLari = true;
            _timerState = 1.6f;
            Vector3 kandidat = pos + arahUsir * 14f;
            if (CobaValidasiTitikDaratan(ref kandidat))
            {
                _targetGerak = kandidat;
            }
            else
            {
                Vector3 alternatif = Quaternion.Euler(0f, 60f, 0f) * arahUsir;
                Vector3 k2 = pos + alternatif * 14f;
                if (CobaValidasiTitikDaratan(ref k2)) _targetGerak = k2;
            }
        }
        else if (adalahHewanBuas && CobaKejarPemainJikaDekat(pos, dt))
        {
            // Hewan buas mengejar & menyerang pemain sesuai karakteristik masing-masing
        }
        else if (adaAncamanPemain)
        {
            _sedangDiam = false;
            _sedangLari = true;
            _timerState = 1.6f;
            Vector3 kandidat = pos + arahBahaya * 11f;
            if (CobaValidasiTitikDaratan(ref kandidat))
            {
                _targetGerak = kandidat;
            }
            else
            {
                Vector3 alternatif = Quaternion.Euler(0f, 60f, 0f) * arahBahaya;
                Vector3 k2 = pos + alternatif * 11f;
                if (CobaValidasiTitikDaratan(ref k2)) _targetGerak = k2;
            }
        }
        else
        {
            _sedangLari = false;
            _timerState -= dt;
            if (_timerState <= 0f)
            {
                bool malam = DayNightCycleSystem.Instance != null && DayNightCycleSystem.Instance.AdalahMalamAtauSubuhGelap;
                _sedangDiam = !_sedangDiam;
                if (_sedangDiam)
                {
                    _timerState = malam ? Random.Range(4.0f, 7.5f) : Random.Range(2.4f, 5.5f);
                }
                else
                {
                    _timerState = Random.Range(3.2f, 6.8f);
                    PilihTargetBerkeliaranBaru();
                }
            }
        }

        float lajuAktual = 0f;
        if (!_sedangDiam)
        {
            Vector3 delta = _targetGerak - pos;
            delta.y = 0f;
            float jarak = delta.magnitude;
            if (jarak < 0.75f)
            {
                if (_sedangLari)
                {
                    _sedangLari = false;
                }
                _sedangDiam = true;
                _timerState = Random.Range(2.2f, 5.2f);
            }
            else
            {
                Vector3 arah = delta / jarak;

                // Hindari tabrakan langsung dengan batang pohon / bangunan di depan
                if (Physics.SphereCast(pos + Vector3.up * 0.55f, 0.35f, arah, out RaycastHit hitDepan, 1.85f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hitDepan.collider != null && !hitDepan.collider.transform.IsChildOf(transform) && !(hitDepan.collider is TerrainCollider))
                    {
                        arah = Quaternion.Euler(0f, 75f, 0f) * arah;
                        _targetGerak = pos + arah * 5.5f;
                    }
                }

                float kecepatan = _sedangLari ? kecepatanLari : kecepatanJalan;
                Vector3 posBerikut = pos + arah * (kecepatan * dt);
                posBerikut.x = Mathf.Clamp(posBerikut.x, batasMinX, batasMaxX);
                posBerikut.z = Mathf.Clamp(posBerikut.z, batasMinZ, batasMaxZ);

                if (CobaSampleTinggiTerrain(posBerikut.x, posBerikut.z, out float tinggiTanahBaru))
                {
                    if (tinggiTanahBaru <= permukaanAirY + 0.32f && !adaAncamanApi)
                    {
                        PilihTargetBerkeliaranBaru();
                    }
                    else
                    {
                        pos.x = posBerikut.x;
                        pos.z = posBerikut.z;
                        pos.y = Mathf.Lerp(pos.y, tinggiTanahBaru, 1f - Mathf.Exp(-14f * dt));
                        lajuAktual = kecepatan;
                    }
                }

                Quaternion rotTarget = Quaternion.LookRotation(arah, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, rotTarget, 1f - Mathf.Exp(-(_sedangLari ? 11f : 6.5f) * dt));
            }
        }
        else if (CobaSampleTinggiTerrain(pos.x, pos.z, out float tinggiDiam))
        {
            pos.y = Mathf.Lerp(pos.y, tinggiDiam, 1f - Mathf.Exp(-10f * dt));
        }

        transform.position = pos;
        AnimasikanBinatangDarat(dt, lajuAktual);
    }

    private void AnimasikanBinatangDarat(float dt, float lajuAktual)
    {
        bool bergerak = lajuAktual > 0.15f;

        if (jenis == JenisBinatang.Kelinci)
        {
            if (bergerak)
            {
                _faseAnimasi += dt * (_sedangLari ? 15f : 10f);
                float loncat = Mathf.Abs(Mathf.Sin(_faseAnimasi));
                if (badanPivot != null)
                {
                    badanPivot.localPosition = _posisiBadanDasar + new Vector3(0f, loncat * (_sedangLari ? 0.38f : 0.26f), 0f);
                    badanPivot.localRotation = Quaternion.Euler(-Mathf.Cos(_faseAnimasi) * 14f, 0f, 0f);
                }

                float ayun = Mathf.Sin(_faseAnimasi) * 34f;
                if (kakiDepanKiri != null) kakiDepanKiri.localRotation = Quaternion.Euler(ayun, 0f, 0f);
                if (kakiDepanKanan != null) kakiDepanKanan.localRotation = Quaternion.Euler(ayun, 0f, 0f);
                if (kakiBelakangKiri != null) kakiBelakangKiri.localRotation = Quaternion.Euler(-ayun * 1.15f, 0f, 0f);
                if (kakiBelakangKanan != null) kakiBelakangKanan.localRotation = Quaternion.Euler(-ayun * 1.15f, 0f, 0f);
            }
            else
            {
                PulihkanPoseDarat(dt, 10f);
            }
        }
        else
        {
            if (bergerak)
            {
                float frekuensi = _sedangLari ? 12.5f : 6.8f;
                _faseAnimasi += dt * frekuensi;
                float s = Mathf.Sin(_faseAnimasi);
                float sudutKaki = s * (_sedangLari ? 38f : 24f);

                if (kakiDepanKiri != null) kakiDepanKiri.localRotation = Quaternion.Euler(sudutKaki, 0f, 0f);
                if (kakiBelakangKanan != null) kakiBelakangKanan.localRotation = Quaternion.Euler(sudutKaki, 0f, 0f);
                if (kakiDepanKanan != null) kakiDepanKanan.localRotation = Quaternion.Euler(-sudutKaki, 0f, 0f);
                if (kakiBelakangKiri != null) kakiBelakangKiri.localRotation = Quaternion.Euler(-sudutKaki, 0f, 0f);

                if (badanPivot != null)
                {
                    float bob = Mathf.Abs(s) * (_sedangLari ? 0.08f : 0.035f);
                    badanPivot.localPosition = _posisiBadanDasar + new Vector3(0f, bob, 0f);
                    badanPivot.localRotation = Quaternion.Slerp(badanPivot.localRotation, Quaternion.identity, 1f - Mathf.Exp(-10f * dt));
                }

                if (kepalaPivot != null)
                {
                    Quaternion targetKep = _rotKepalaDasar * Quaternion.Euler(Mathf.Sin(_faseAnimasi * 2f) * 3.5f, 0f, 0f);
                    kepalaPivot.localRotation = Quaternion.Slerp(kepalaPivot.localRotation, targetKep, 1f - Mathf.Exp(-10f * dt));
                }
            }
            else
            {
                PulihkanPoseDarat(dt, 7f);
            }
        }

        if (ekorPivot != null)
        {
            float wag = Mathf.Sin(Time.time * (bergerak ? 8f : 3.2f) + _faseAcak) * 14f;
            ekorPivot.localRotation = _rotEkorDasar * Quaternion.Euler(0f, wag, 0f);
        }
    }

    private void PulihkanPoseDarat(float dt, float laju)
    {
        float k = 1f - Mathf.Exp(-laju * dt);
        if (badanPivot != null)
        {
            badanPivot.localPosition = Vector3.Lerp(badanPivot.localPosition, _posisiBadanDasar, k);
            badanPivot.localRotation = Quaternion.Slerp(badanPivot.localRotation, Quaternion.identity, k);
        }

        if (kakiDepanKiri != null) kakiDepanKiri.localRotation = Quaternion.Slerp(kakiDepanKiri.localRotation, Quaternion.identity, k);
        if (kakiDepanKanan != null) kakiDepanKanan.localRotation = Quaternion.Slerp(kakiDepanKanan.localRotation, Quaternion.identity, k);
        if (kakiBelakangKiri != null) kakiBelakangKiri.localRotation = Quaternion.Slerp(kakiBelakangKiri.localRotation, Quaternion.identity, k);
        if (kakiBelakangKanan != null) kakiBelakangKanan.localRotation = Quaternion.Slerp(kakiBelakangKanan.localRotation, Quaternion.identity, k);

        if (kepalaPivot != null)
        {
            // Sesekali menunduk merumput / menoleh waspada saat diam
            float angguk = Mathf.Max(0f, Mathf.Sin(Time.time * 0.85f + _faseAcak)) * (jenis == JenisBinatang.Rusa ? 22f : 12f);
            float toleh = Mathf.Sin(Time.time * 0.55f + _faseAcak) * 15f;
            Quaternion targetKep = _rotKepalaDasar * Quaternion.Euler(angguk, toleh, 0f);
            kepalaPivot.localRotation = Quaternion.Slerp(kepalaPivot.localRotation, targetKep, 1f - Mathf.Exp(-4f * dt));
        }
    }

    // =========================================================================
    // PERILAKU BURUNG TERBANG
    // =========================================================================

    private void PerbaruiPerilakuBurung(float dt)
    {
        float kecSudut = (kecepatanJalan / Mathf.Max(8f, _radiusOrbitBurung)) * _arahOrbitBurung;
        _sudutOrbitBurung += kecSudut * dt;

        Vector3 targetPos = posisiAsal + new Vector3(
            Mathf.Cos(_sudutOrbitBurung) * _radiusOrbitBurung,
            0f,
            Mathf.Sin(_sudutOrbitBurung) * _radiusOrbitBurung
        );
        targetPos.x = Mathf.Clamp(targetPos.x, batasMinX, batasMaxX);
        targetPos.z = Mathf.Clamp(targetPos.z, batasMinZ, batasMaxZ);

        float tinggiTanah = 8f;
        if (CobaSampleTinggiTerrain(targetPos.x, targetPos.z, out float h))
        {
            tinggiTanah = h;
        }
        float ombakY = Mathf.Sin(Time.time * 0.9f + _faseAcak) * 1.8f;
        targetPos.y = Mathf.Max(permukaanAirY + 8f, tinggiTanah + tinggiTerbangTarget + ombakY);

        Vector3 arah = (targetPos - transform.position);
        if (arah.sqrMagnitude > 0.001f)
        {
            Vector3 arahNorm = arah.normalized;
            transform.position += arahNorm * (kecepatanJalan * dt);

            Quaternion rotArah = Quaternion.LookRotation(arahNorm, Vector3.up);
            Quaternion bank = Quaternion.Euler(0f, 0f, -14f * _arahOrbitBurung);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotArah * bank, 1f - Mathf.Exp(-5f * dt));
        }

        // Kepakan sayap berselang-seling dengan fase meluncur singkat
        float siklusMeluncur = Mathf.Sin(Time.time * 0.65f + _faseAcak);
        float sudutKepak = siklusMeluncur > -0.45f
            ? Mathf.Sin(Time.time * 13.5f + _faseAcak) * 42f
            : 8f;

        if (sayapKiriPivot != null) sayapKiriPivot.localRotation = Quaternion.Euler(0f, 0f, sudutKepak);
        if (sayapKananPivot != null) sayapKananPivot.localRotation = Quaternion.Euler(0f, 0f, -sudutKepak);
    }

    // =========================================================================
    // DETEKSI BAHAYA API / PEMAIN & SAMPLING TERRAIN
    // =========================================================================

    private Vector3 HitungArahMenjauhDariBahaya(Vector3 pos, out bool adaApi, out bool adaPemain)
    {
        adaApi = false;
        adaPemain = false;
        Vector3 dorongan = Vector3.zero;

        IReadOnlyList<FlammableTree> pohonApi = FlammableTree.SemuaPohon;
        if (pohonApi != null)
        {
            for (int i = 0; i < pohonApi.Count; i++)
            {
                FlammableTree p = pohonApi[i];
                if (p == null || p.IntensitasApi <= 0.05f) continue;
                if (p.gameObject.name.IndexOf("Campfire", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                Vector3 diff = pos - p.transform.position;
                diff.y = 0f;
                float dSq = diff.sqrMagnitude;
                if (dSq < 18f * 18f && dSq > 0.01f)
                {
                    adaApi = true;
                    dorongan += diff.normalized * (1f - Mathf.Sqrt(dSq) / 18f);
                }
            }
        }

        IReadOnlyList<PeatFire> gambutApi = PeatFire.SemuaApiGambut;
        if (gambutApi != null)
        {
            for (int i = 0; i < gambutApi.Count; i++)
            {
                PeatFire g = gambutApi[i];
                if (g == null || g.IsPadam || g.IntensitasApi <= 0.05f) continue;

                Vector3 diff = pos - g.transform.position;
                diff.y = 0f;
                float dSq = diff.sqrMagnitude;
                if (dSq < 13f * 13f && dSq > 0.01f)
                {
                    adaApi = true;
                    dorongan += diff.normalized * (1f - Mathf.Sqrt(dSq) / 13f);
                }
            }
        }

        if (_playerMovement == null)
        {
            _playerMovement = FindAnyObjectByType<PlayerMovement>();
        }
        if (!adalahHewanBuas && _playerMovement != null)
        {
            float jarakWaspada = _playerMovement.IsSprinting ? 10.5f : 5.2f;
            Vector3 diffP = pos - _playerMovement.transform.position;
            diffP.y = 0f;
            float dSq = diffP.sqrMagnitude;
            if (dSq < jarakWaspada * jarakWaspada && dSq > 0.01f)
            {
                adaPemain = true;
                dorongan += diffP.normalized * 0.85f;
            }
        }

        dorongan.y = 0f;
        return dorongan.sqrMagnitude > 0.001f ? dorongan.normalized : transform.forward;
    }

    private bool CobaKejarPemainJikaDekat(Vector3 pos, float dt)
    {
        if (_timerDiusir > 0f || _sedangTerbius)
        {
            _beruangSedangMengamuk = false;
            _timerKejarBeruang = 0f;
            _timerKawananAktif = 0f;
            return false;
        }
        if (_playerMovement == null) _playerMovement = FindAnyObjectByType<PlayerMovement>();
        if (_playerMovement == null || (PlayerStats.Instance != null && PlayerStats.Instance.IsMati))
            return false;

        // Hewan buas tidak akan mengejar masuk ke dalam Zona Aman Desa
        if (DayCycleEconomyManager.Instance != null && DayCycleEconomyManager.Instance.IsPlayerDiDesa)
        {
            _beruangSedangMengamuk = false;
            _timerKejarBeruang = 0f;
            _timerKawananAktif = 0f;
            return false;
        }

        Vector3 posP = _playerMovement.transform.position;
        Vector3 diff = posP - pos;
        diff.y = 0f;
        float jarak = diff.magnitude;

        if (jenis == JenisBinatang.Serigala)
        {
            // =================================================================
            // KARAKTERISTIK SERIGALA: PANGGIL KAWANAN & MENGEPUNG PEMAIN!
            // =================================================================
            if (_timerKawananAktif > 0f) _timerKawananAktif -= dt;

            float jarakDeteksiSerigala = _timerKawananAktif > 0f ? 32f : 16.5f;
            if (jarak > jarakDeteksiSerigala) return false;

            // Begitu serigala pengintai melihat pemain -> melolong & langsung munculkan 2-3 serigala kawanan!
            if (!_sudahPanggilKawanan)
            {
                _sudahPanggilKawanan = true;
                _timerKawananAktif = 15f;
                int jumlahTambahan = Random.Range(2, 4); // 2 hingga 3 serigala tambahan langsung keluar!

                MainkanSuaraHewan(false, 1.0f, true); // Lolongan serigala (Howl!)
                ForestWildlifeSpawner.SpawnKawananSerigalaTambahan(
                    pos,
                    posP,
                    jumlahTambahan,
                    batasMinX,
                    batasMaxX,
                    batasMinZ,
                    batasMaxZ,
                    permukaanAirY
                );

                // Panggil juga serigala lain yang sudah ada di sekitar (radius 40m) untuk ikut mengepung
                int urutan = 1;
                for (int i = 0; i < _semuaBinatang.Count; i++)
                {
                    ForestAnimalAI lain = _semuaBinatang[i];
                    if (lain == null || lain == this || lain.jenis != JenisBinatang.Serigala) continue;
                    if ((lain.transform.position - pos).sqrMagnitude <= 40f * 40f)
                    {
                        float sudut = (urutan % 2 == 0 ? 1f : -1f) * (35f + urutan * 25f);
                        lain.TerimaPanggilanKawanan(posP, sudut);
                        urutan++;
                    }
                }

                PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                    "KAWANAN SERIGALA!",
                    "Serigala melolong memanggil kawanannya! Waspada kepungan!",
                    new Color(1.0f, 0.34f, 0.24f, 1f),
                    3.4f
                );
            }

            _sedangDiam = false;
            _sedangLari = true;
            _timerState = 1.0f;

            // Taktik mengepung: saat masih agak jauh (>5m), serigala bergerak sedikit menyamping sesuai sudut kepung
            if (jarak > 5.0f && Mathf.Abs(_sudutKepungSerigala) > 1f)
            {
                Vector3 arahDariPemain = (-diff).normalized;
                Vector3 titikKepung = posP + (Quaternion.Euler(0f, _sudutKepungSerigala, 0f) * arahDariPemain) * 3.2f;
                _targetGerak = titikKepung;
            }
            else
            {
                _targetGerak = posP;
            }

            const float jarakGigitSerigala = 2.6f;
            if (jarak <= jarakGigitSerigala && Time.time - _waktuSerangTerakhir >= 1.65f)
            {
                _waktuSerangTerakhir = Time.time;
                PlayerStats.Instance?.KurangiHealth(12f);
                MainkanSuaraHewan(true, 1.0f, true); // Geraman gigitan serigala
                PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                    "DIGIGIT SERIGALA!",
                    $"{namaTampil} menerkam! (-12% HP) — Semprot APAR/Air atau tembak bius!",
                    new Color(0.96f, 0.24f, 0.30f, 1f),
                    2.2f
                );
            }
            return true;
        }
        else if (jenis == JenisBinatang.Beruang)
        {
            // =================================================================
            // KARAKTERISTIK BERUANG: MENGAMUK & TERUS MENGEJAR PEMAIN!
            // =================================================================
            if (_timerKejarBeruang > 0f) _timerKejarBeruang -= dt;

            float jarakMulaiKejar = 19.0f;
            float jarakLepasKejar = 38.0f;
            Vector3 diffAsal = pos - posisiAsal;
            diffAsal.y = 0f;
            float batasWilayahKejar = Mathf.Max(58f, radiusJelajah * 2.4f);

            if (!_beruangSedangMengamuk)
            {
                if (jarak > jarakMulaiKejar || diffAsal.sqrMagnitude > batasWilayahKejar * batasWilayahKejar)
                    return false;

                _beruangSedangMengamuk = true;
                _timerKejarBeruang = 13.0f;
                MainkanSuaraHewan(false, 1.0f, true); // Auman berat Beruang!
                PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                    "BERUANG MENGAMUK!",
                    "Beruang Hutan mengejarmu! Lari jauh, usir dengan APAR/Air, atau tembak bius!",
                    new Color(0.96f, 0.26f, 0.18f, 1f),
                    3.4f
                );
            }
            else
            {
                // Terus memperpanjang kejaran selama pemain masih terlihat dalam jarak 28m
                if (jarak <= 28f)
                {
                    _timerKejarBeruang = Mathf.Max(_timerKejarBeruang, 7.5f);
                }

                if (jarak > jarakLepasKejar || _timerKejarBeruang <= 0f || diffAsal.sqrMagnitude > (batasWilayahKejar + 18f) * (batasWilayahKejar + 18f))
                {
                    _beruangSedangMengamuk = false;
                    _timerKejarBeruang = 0f;
                    return false;
                }
            }

            _sedangDiam = false;
            _sedangLari = true;
            _timerState = 1.2f;
            _targetGerak = posP;

            const float jarakCakarBeruang = 3.25f;
            if (jarak <= jarakCakarBeruang && Time.time - _waktuSerangTerakhir >= 2.0f)
            {
                _waktuSerangTerakhir = Time.time;
                PlayerStats.Instance?.KurangiHealth(22f);
                MainkanSuaraHewan(true, 1.0f, true); // Auman cakaran beruang!
                PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                    "DICAKAR BERUANG!",
                    $"{namaTampil} menghantam! (-22% HP) — Segera lari atau semprot APAR!",
                    new Color(0.96f, 0.18f, 0.22f, 1f),
                    2.4f
                );
            }
            return true;
        }

        return false;
    }

    private void PilihTargetBerkeliaranBaru()
    {
        for (int coba = 0; coba < 8; coba++)
        {
            Vector2 acak = Random.insideUnitCircle * radiusJelajah;
            Vector3 kandidat = new Vector3(posisiAsal.x + acak.x, transform.position.y, posisiAsal.z + acak.y);
            if (CobaValidasiTitikDaratan(ref kandidat))
            {
                _targetGerak = kandidat;
                return;
            }
        }
        _targetGerak = posisiAsal;
    }

    private bool CobaValidasiTitikDaratan(ref Vector3 titik)
    {
        titik.x = Mathf.Clamp(titik.x, batasMinX, batasMaxX);
        titik.z = Mathf.Clamp(titik.z, batasMinZ, batasMaxZ);
        if (CobaSampleTinggiTerrain(titik.x, titik.z, out float h))
        {
            if (h > permukaanAirY + 0.45f)
            {
                titik.y = h;
                return true;
            }
        }
        return false;
    }

    private bool CobaSampleTinggiTerrain(float wx, float wz, out float wy)
    {
        if (_terrains == null || _terrains.Length == 0)
        {
            _terrains = Terrain.activeTerrains;
        }
        if (_terrains != null)
        {
            for (int i = 0; i < _terrains.Length; i++)
            {
                Terrain t = _terrains[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 p = t.transform.position;
                Vector3 s = t.terrainData.size;
                if (wx >= p.x && wx <= p.x + s.x && wz >= p.z && wz <= p.z + s.z)
                {
                    wy = t.SampleHeight(new Vector3(wx, 0f, wz)) + p.y;
                    return true;
                }
            }
        }
        wy = 0f;
        return false;
    }
}
