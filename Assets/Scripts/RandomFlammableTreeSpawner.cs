using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawner otomatis untuk memunculkan Objek Pohon yang Dapat Terbakar secara RANDOM
/// setiap kali game dimuat (Play Mode maupun Load Scene):
/// - Jumlah pohon terbakar telah dikurangi agar lebih seimbang dan ringan (default 5-8 pohon total, 3-5 menyala).
/// - Menggunakan PRNG berentropi baru tiap pemuatan sehingga posisi, jumlah, rotasi, skala,
///   dan pohon mana yang terbakar selalu berbeda-beda setiap kali load game.
/// </summary>
[DisallowMultipleComponent]
public class RandomFlammableTreeSpawner : MonoBehaviour
{
    public static RandomFlammableTreeSpawner Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    [Header("Konfigurasi Jumlah Pohon Random (Lebih Sedikit & Seimbang)")]
    [Tooltip("Opsional: Isi jika ingin memakai prefab kustom. Kosongkan untuk memakai Objek Pohon Kering Bercabang khusus.")]
    [SerializeField] private GameObject prefabKustomPohonTerbakar;

    [Tooltip("Batas minimum total pohon mudah terbakar yang muncul acak tiap load game.")]
    [Range(2, 30)]
    [SerializeField] private int jumlahTotalPohonMin = 5;

    [Tooltip("Batas maksimum total pohon mudah terbakar yang muncul acak tiap load game.")]
    [Range(2, 40)]
    [SerializeField] private int jumlahTotalPohonMaks = 8;

    [Tooltip("Batas minimum pohon yang langsung dalam kondisi TERBAKAR saat awal load.")]
    [Range(1, 20)]
    [SerializeField] private int jumlahAwalTerbakarMin = 3;

    [Tooltip("Batas maksimum pohon yang langsung dalam kondisi TERBAKAR saat awal load.")]
    [Range(1, 25)]
    [SerializeField] private int jumlahAwalTerbakarMaks = 5;

    [Tooltip("Maksimal 1 pohon dipastikan berada di jarak pandang menengah pemain (sisanya tersebar acak penuh di seluruh Terrain).")]
    [Range(0, 5)]
    [SerializeField] private int kuotaJangkauanPandang = 1;

    [SerializeField] private Vector2 rentangSkalaPohon = new Vector2(0.92f, 1.26f);

    [Header("Aturan Validasi Medan & Penyebaran")]
    [SerializeField] private float batasMinimumTinggiTanah = 8.75f;
    [SerializeField] private float maksKemiringanTanahDerajat = 30f;
    [SerializeField] private float jarakMinimumDariPlayer = 26f;
    [SerializeField] private float jarakMaksJangkauanPandang = 135f;
    [SerializeField] private float jarakAntarPohonMinimum = 52f;
    [SerializeField] private float radiusCekRintanganBangunan = 4.2f;

    [Header("Konfigurasi Titik Api Gambut Random (PeatFire)")]
    [SerializeField] private bool spawnApiGambutRandom = true;
    [Range(1, 20)]
    [SerializeField] private int jumlahApiGambutMin = 6;
    [Range(1, 25)]
    [SerializeField] private int jumlahApiGambutMaks = 9;

    [Header("Dinamika Penyalaan Api Acak Berkala")]
    [SerializeField] private bool nyalakanPohonAcakBerkala = true;
    [SerializeField] private float intervalPenyalaanAcakDetik = 40f;
    [SerializeField] private int batasMaksTerbakarBersamaan = 5;

    [Header("Seed Acak (Biarkan Mati Agar Selalu Acak Tiap Load Game)")]
    [SerializeField] private bool gunakanSeedTetap = false;
    [SerializeField] private int nilaiSeedTetap = 12345;

    private readonly List<FlammableTree> _pohonHasilSpawn = new List<FlammableTree>();
    private readonly List<PeatFire> _gambutHasilSpawn = new List<PeatFire>();
    private readonly List<Vector3> _posisiTerpakai = new List<Vector3>();
    private float _timerPenyalaanAcak;
    private int _frameTerakhirSpawn = -100;

    public IReadOnlyList<FlammableTree> DaftarPohonRandom => _pohonHasilSpawn;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (Time.frameCount != _frameTerakhirSpawn)
        {
            SpawnPohonTerbakarRandom();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!GameMenuController.IsGameplayActive)
            return;

        if (!nyalakanPohonAcakBerkala || _pohonHasilSpawn.Count == 0)
            return;

        _timerPenyalaanAcak += Time.deltaTime;
        if (_timerPenyalaanAcak >= Mathf.Max(8f, intervalPenyalaanAcakDetik))
        {
            _timerPenyalaanAcak = 0f;
            CobaNyalakanSatuPohonAcak();
        }
    }

    [ContextMenu("Respawn Ulang Pohon Random Sekarang")]
    public void SpawnPohonTerbakarRandom()
    {
        _frameTerakhirSpawn = Time.frameCount;
        _timerPenyalaanAcak = 0f;

        BersihkanPohonHasilSpawnSebelumnya();

        Terrain[] daftarTerrain = Terrain.activeTerrains;
        if (daftarTerrain == null || daftarTerrain.Length == 0)
        {
            daftarTerrain = FindObjectsByType<Terrain>();
        }

        if (daftarTerrain == null || daftarTerrain.Length == 0)
        {
            Debug.LogWarning("[RandomFlammableTreeSpawner] Tidak ditemukan Terrain aktif untuk spawn pohon random.");
            return;
        }

        // Buat generator angka acak baru dengan entropi unik setiap kali load game
        int seedSesi = gunakanSeedTetap
            ? nilaiSeedTetap
            : (Guid.NewGuid().GetHashCode() ^ Environment.TickCount ^ (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF));
        System.Random rng = new System.Random(seedSesi);

        int minTotal = Mathf.Max(1, Mathf.Min(jumlahTotalPohonMin, jumlahTotalPohonMaks));
        int maxTotal = Mathf.Max(minTotal, Mathf.Max(jumlahTotalPohonMin, jumlahTotalPohonMaks));
        int targetTotalPohon = rng.Next(minTotal, maxTotal + 1);

        int minBakar = Mathf.Clamp(Mathf.Min(jumlahAwalTerbakarMin, jumlahAwalTerbakarMaks), 1, targetTotalPohon);
        int maxBakar = Mathf.Clamp(Mathf.Max(jumlahAwalTerbakarMin, jumlahAwalTerbakarMaks), minBakar, targetTotalPohon);
        int targetAwalTerbakar = rng.Next(minBakar, maxBakar + 1);

        Transform playerTransform = CariTransformPlayer();
        Vector3 pusatPlayer = playerTransform != null ? playerTransform.position : Vector3.zero;
        bool adaPlayer = (playerTransform != null);

        List<Vector3> titikTerpilih = new List<Vector3>(targetTotalPohon);

        // 1. Maksimal 0-1 pohon di jangkauan menengah sekitar area awal agar tidak menumpuk di dekat pemain
        int targetDekat = adaPlayer ? Mathf.Min(kuotaJangkauanPandang, targetTotalPohon) : 0;
        for (int i = 0; i < targetDekat; i++)
        {
            if (CariTitikValidSekitarPusat(rng, daftarTerrain, pusatPlayer, jarakMinimumDariPlayer + 14f, jarakMaksJangkauanPandang, out Vector3 titik))
            {
                titikTerpilih.Add(titik);
                _posisiTerpakai.Add(titik);
            }
        }

        // 2. Sebarkan sisanya secara acak penuh di seluruh petak Terrain hutan
        int sisaTarget = targetTotalPohon - titikTerpilih.Count;
        for (int i = 0; i < sisaTarget; i++)
        {
            if (CariTitikValidSeluruhTerrain(rng, daftarTerrain, adaPlayer, pusatPlayer, out Vector3 titik))
            {
                titikTerpilih.Add(titik);
                _posisiTerpakai.Add(titik);
            }
        }

        // 3. Acak urutan pohon mana saja yang langsung TERBAKAR (Fisher-Yates Shuffle) agar benar-benar random
        bool[] statusMulaiTerbakar = new bool[titikTerpilih.Count];
        int jumlahMenyala = Mathf.Min(targetAwalTerbakar, titikTerpilih.Count);
        for (int i = 0; i < jumlahMenyala; i++)
        {
            statusMulaiTerbakar[i] = true;
        }
        for (int i = statusMulaiTerbakar.Length - 1; i > 0; i--)
        {
            int swapIdx = rng.Next(0, i + 1);
            bool tmp = statusMulaiTerbakar[i];
            statusMulaiTerbakar[i] = statusMulaiTerbakar[swapIdx];
            statusMulaiTerbakar[swapIdx] = tmp;
        }

        // 4. Instansiasi setiap objek pohon mudah terbakar di titik randomnya
        for (int i = 0; i < titikTerpilih.Count; i++)
        {
            BuatSatuPohonDiTitik(rng, titikTerpilih[i], statusMulaiTerbakar[i], i);
        }

        // 5. Instansiasi titik Api Gambut (PeatFire) bawah tanah secara acak di lahan datar hutan
        if (spawnApiGambutRandom)
        {
            Vector3 arahPandangPlayer = playerTransform != null ? playerTransform.forward : new Vector3(0.7f, 0f, -0.7f);
            SpawnTitikApiGambutRandom(rng, daftarTerrain, adaPlayer, pusatPlayer, arahPandangPlayer);
        }
    }

    private void SpawnTitikApiGambutRandom(
        System.Random rng,
        Terrain[] daftarTerrain,
        bool adaPlayer,
        Vector3 pusatPlayer,
        Vector3 arahPandangPlayer)
    {
        // Catat posisi PeatFire statis yang sudah dipasang langsung di Scene agar tidak bertumpuk
        List<Vector3> posisiGambutAktif = new List<Vector3>(16);
        IReadOnlyList<PeatFire> semuaDiScene = PeatFire.SemuaApiGambut;
        int jumlahStatisDiMap = 0;
        if (semuaDiScene != null)
        {
            for (int i = 0; i < semuaDiScene.Count; i++)
            {
                PeatFire existing = semuaDiScene[i];
                if (existing != null && !_gambutHasilSpawn.Contains(existing))
                {
                    posisiGambutAktif.Add(existing.transform.position);
                    jumlahStatisDiMap++;
                }
            }
        }

        int minGambut = Mathf.Max(2, Mathf.Min(jumlahApiGambutMin, jumlahApiGambutMaks));
        int maxGambut = Mathf.Max(minGambut, Mathf.Max(jumlahApiGambutMin, jumlahApiGambutMaks));
        int targetTotal = rng.Next(minGambut, maxGambut + 1);

        // Jika di Scene sudah ada titik Api Gambut tetap, tambahkan secukupnya (minimal 3 titik acak baru)
        int targetSpawnBaru = jumlahStatisDiMap > 0
            ? Mathf.Max(3, targetTotal - jumlahStatisDiMap)
            : targetTotal;

        Vector3 arahDatar = new Vector3(arahPandangPlayer.x, 0f, arahPandangPlayer.z);
        if (arahDatar.sqrMagnitude < 0.01f) arahDatar = new Vector3(0.707f, 0f, -0.707f);
        arahDatar.Normalize();

        for (int i = 0; i < targetSpawnBaru; i++)
        {
            Vector3 titikGambut = Vector3.zero;
            bool dapatTitik = false;

            if (adaPlayer && i < 2 && jumlahStatisDiMap == 0)
            {
                // Pastikan 2 titik pertama berada di sektor arah pandang depan pemain (18m - 58m) agar langsung terlihat!
                dapatTitik = CariTitikGambutDiSektorDepan(rng, daftarTerrain, pusatPlayer, arahDatar, 18f, 58f, posisiGambutAktif, out titikGambut);
            }
            else if (adaPlayer && i < 4)
            {
                // Titik jarak menengah di sekitar jalur penjelajahan pemain (45m - 140m)
                dapatTitik = CariTitikGambutSekitarPusat(rng, daftarTerrain, pusatPlayer, 45f, 145f, posisiGambutAktif, out titikGambut);
            }

            if (!dapatTitik)
            {
                dapatTitik = CariTitikGambutSeluruhTerrain(rng, daftarTerrain, adaPlayer, pusatPlayer, posisiGambutAktif, out titikGambut);
            }

            if (!dapatTitik)
                continue;

            posisiGambutAktif.Add(titikGambut);
            Quaternion rotAcak = Quaternion.Euler(0f, NextFloat(rng, 0f, 360f), 0f);
            PeatFire gambut = PeatFire.BuatTitikApiGambut(
                $"TitikApiGambut_Random_{i + 1:00}",
                titikGambut,
                rotAcak,
                transform
            );
            _gambutHasilSpawn.Add(gambut);
        }
    }

    private bool CariTitikGambutDiSektorDepan(
        System.Random rng,
        Terrain[] daftarTerrain,
        Vector3 pusatPlayer,
        Vector3 arahDepanDatar,
        float radiusMin,
        float radiusMaks,
        List<Vector3> posisiGambutAktif,
        out Vector3 hasilTitik)
    {
        float sudutDasar = Mathf.Atan2(arahDepanDatar.z, arahDepanDatar.x);
        const int maksPercobaan = 95;

        for (int coba = 0; coba < maksPercobaan; coba++)
        {
            // Kerucut depan +-70 derajat pada separuh percobaan awal, lalu melebar +-135 derajat sebagai fallback
            float rentangSudut = (coba < 60) ? (70f * Mathf.Deg2Rad) : (135f * Mathf.Deg2Rad);
            float sudut = sudutDasar + NextFloat(rng, -rentangSudut, rentangSudut);
            float jarak = NextFloat(rng, radiusMin, radiusMaks);
            float wx = pusatPlayer.x + Mathf.Cos(sudut) * jarak;
            float wz = pusatPlayer.z + Mathf.Sin(sudut) * jarak;

            Terrain t = CariTerrainPadaKoordinatXZ(daftarTerrain, wx, wz);
            if (t != null && ValidasiTitikGambutDiTerrain(t, wx, wz, true, pusatPlayer, posisiGambutAktif, out hasilTitik))
            {
                return true;
            }
        }

        hasilTitik = Vector3.zero;
        return false;
    }

    private bool CariTitikGambutSekitarPusat(
        System.Random rng,
        Terrain[] daftarTerrain,
        Vector3 pusat,
        float radiusMin,
        float radiusMaks,
        List<Vector3> posisiGambutAktif,
        out Vector3 hasilTitik)
    {
        const int maksPercobaan = 85;
        for (int coba = 0; coba < maksPercobaan; coba++)
        {
            float sudut = NextFloat(rng, 0f, Mathf.PI * 2f);
            float jarak = Mathf.Sqrt(NextFloat(rng, 0f, 1f)) * (radiusMaks - radiusMin) + radiusMin;
            float wx = pusat.x + Mathf.Cos(sudut) * jarak;
            float wz = pusat.z + Mathf.Sin(sudut) * jarak;

            Terrain t = CariTerrainPadaKoordinatXZ(daftarTerrain, wx, wz);
            if (t != null && ValidasiTitikGambutDiTerrain(t, wx, wz, true, pusat, posisiGambutAktif, out hasilTitik))
            {
                return true;
            }
        }

        hasilTitik = Vector3.zero;
        return false;
    }

    private bool CariTitikGambutSeluruhTerrain(
        System.Random rng,
        Terrain[] daftarTerrain,
        bool adaPlayer,
        Vector3 posisiPlayer,
        List<Vector3> posisiGambutAktif,
        out Vector3 hasilTitik)
    {
        const int maksPercobaan = 110;
        for (int coba = 0; coba < maksPercobaan; coba++)
        {
            Terrain t = daftarTerrain[rng.Next(0, daftarTerrain.Length)];
            if (t == null || t.terrainData == null) continue;

            Vector3 tPos = t.transform.position;
            Vector3 tSize = t.terrainData.size;

            const float marginTepi = 22f;
            float wx = NextFloat(rng, tPos.x + marginTepi, tPos.x + tSize.x - marginTepi);
            float wz = NextFloat(rng, tPos.z + marginTepi, tPos.z + tSize.z - marginTepi);

            if (ValidasiTitikGambutDiTerrain(t, wx, wz, adaPlayer, posisiPlayer, posisiGambutAktif, out hasilTitik))
            {
                return true;
            }
        }

        hasilTitik = Vector3.zero;
        return false;
    }

    private bool ValidasiTitikGambutDiTerrain(
        Terrain terrain,
        float wx,
        float wz,
        bool adaPlayer,
        Vector3 posisiPlayer,
        List<Vector3> posisiGambutAktif,
        out Vector3 titikValid)
    {
        titikValid = Vector3.zero;
        TerrainData td = terrain.terrainData;
        Vector3 tPos = terrain.transform.position;
        Vector3 tSize = td.size;

        float normX = Mathf.Clamp01((wx - tPos.x) / tSize.x);
        float normZ = Mathf.Clamp01((wz - tPos.z) / tSize.z);

        float wy = terrain.SampleHeight(new Vector3(wx, 0f, wz)) + tPos.y;
        if (wy < batasMinimumTinggiTanah)
            return false;

        // Lahan gambut cenderung berada di tanah yang relatif landai
        float kemiringan = td.GetSteepness(normX, normZ);
        if (kemiringan > 24f)
            return false;

        if (adaPlayer)
        {
            float dx = wx - posisiPlayer.x;
            float dz = wz - posisiPlayer.z;
            if ((dx * dx + dz * dz) < (15f * 15f))
                return false;
        }

        // Jaga jarak wajar dengan pohon terbakar (12m, bukan 52m agar tidak saling memblokir area)
        const float minKePohonSq = 12f * 12f;
        for (int i = 0; i < _posisiTerpakai.Count; i++)
        {
            Vector3 p = _posisiTerpakai[i];
            float dx = wx - p.x;
            float dz = wz - p.z;
            if ((dx * dx + dz * dz) < minKePohonSq)
                return false;
        }

        // Jaga jarak antar titik Api Gambut (22m)
        const float minAntarGambutSq = 22f * 22f;
        for (int i = 0; i < posisiGambutAktif.Count; i++)
        {
            Vector3 p = posisiGambutAktif[i];
            float dx = wx - p.x;
            float dz = wz - p.z;
            if ((dx * dx + dz * dz) < minAntarGambutSq)
                return false;
        }

        Vector3 kandidat = new Vector3(wx, wy, wz);
        Collider[] tabrakan = Physics.OverlapSphere(kandidat + Vector3.up * 1.4f, 2.2f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < tabrakan.Length; i++)
        {
            Collider c = tabrakan[i];
            if (c == null || c is TerrainCollider) continue;
            string n = c.gameObject.name;
            if (n == "Ground" || n.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;
            if (c.GetComponent<FirebreakZone>() != null) continue;
            return false;
        }

        titikValid = kandidat;
        return true;
    }

    public void BersihkanPohonHasilSpawnSebelumnya()
    {
        for (int i = _pohonHasilSpawn.Count - 1; i >= 0; i--)
        {
            if (_pohonHasilSpawn[i] != null)
            {
                HancurkanAman(_pohonHasilSpawn[i].gameObject);
            }
        }
        _pohonHasilSpawn.Clear();

        for (int i = _gambutHasilSpawn.Count - 1; i >= 0; i--)
        {
            if (_gambutHasilSpawn[i] != null)
            {
                HancurkanAman(_gambutHasilSpawn[i].gameObject);
            }
        }
        _gambutHasilSpawn.Clear();
        _posisiTerpakai.Clear();

        // Bersihkan juga sisa child bila scene tidak di-reload penuh (DisableSceneReload aktif)
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child != null)
            {
                HancurkanAman(child.gameObject);
            }
        }
    }

    private static void HancurkanAman(GameObject obj)
    {
        if (obj == null) return;
        obj.SetActive(false);
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    private void BuatSatuPohonDiTitik(System.Random rng, Vector3 titikTanah, bool mulaiTerbakar, int nomorUrut)
    {
        float skalaMin = Mathf.Min(rentangSkalaPohon.x, rentangSkalaPohon.y);
        float skalaMax = Mathf.Max(rentangSkalaPohon.x, rentangSkalaPohon.y);
        float skalaAcak = NextFloat(rng, Mathf.Max(0.4f, skalaMin), Mathf.Max(0.5f, skalaMax));
        Quaternion rotasiAcak = Quaternion.Euler(0f, NextFloat(rng, 0f, 360f), 0f);
        int variasiMesh = rng.Next(0, 3);

        FlammableTree pohon = BurnableTreeFactory.BuatObjekPohonTerbakar(
            $"PohonMudahTerbakar_Random_{nomorUrut + 1:00}",
            titikTanah,
            rotasiAcak,
            skalaAcak,
            mulaiTerbakar,
            transform,
            prefabKustomPohonTerbakar,
            variasiMesh
        );

        _pohonHasilSpawn.Add(pohon);
    }

    private bool CariTitikValidSekitarPusat(
        System.Random rng,
        Terrain[] daftarTerrain,
        Vector3 pusat,
        float radiusMin,
        float radiusMaks,
        out Vector3 hasilTitik)
    {
        const int maksPercobaan = 65;
        for (int coba = 0; coba < maksPercobaan; coba++)
        {
            float sudut = NextFloat(rng, 0f, Mathf.PI * 2f);
            float jarak = Mathf.Sqrt(NextFloat(rng, 0f, 1f)) * (radiusMaks - radiusMin) + radiusMin;
            float wx = pusat.x + Mathf.Cos(sudut) * jarak;
            float wz = pusat.z + Mathf.Sin(sudut) * jarak;

            Terrain t = CariTerrainPadaKoordinatXZ(daftarTerrain, wx, wz);
            if (t != null && ValidasiTitikDiTerrain(t, wx, wz, true, pusat, out hasilTitik))
            {
                return true;
            }
        }

        hasilTitik = Vector3.zero;
        return false;
    }

    private bool CariTitikValidSeluruhTerrain(
        System.Random rng,
        Terrain[] daftarTerrain,
        bool adaPlayer,
        Vector3 posisiPlayer,
        out Vector3 hasilTitik)
    {
        const int maksPercobaan = 85;
        for (int coba = 0; coba < maksPercobaan; coba++)
        {
            Terrain t = daftarTerrain[rng.Next(0, daftarTerrain.Length)];
            if (t == null || t.terrainData == null) continue;

            Vector3 tPos = t.transform.position;
            Vector3 tSize = t.terrainData.size;

            const float marginTepi = 14f;
            float wx = NextFloat(rng, tPos.x + marginTepi, tPos.x + tSize.x - marginTepi);
            float wz = NextFloat(rng, tPos.z + marginTepi, tPos.z + tSize.z - marginTepi);

            if (ValidasiTitikDiTerrain(t, wx, wz, adaPlayer, posisiPlayer, out hasilTitik))
            {
                return true;
            }
        }

        hasilTitik = Vector3.zero;
        return false;
    }

    private static Terrain CariTerrainPadaKoordinatXZ(Terrain[] daftarTerrain, float wx, float wz)
    {
        for (int i = 0; i < daftarTerrain.Length; i++)
        {
            Terrain t = daftarTerrain[i];
            if (t == null || t.terrainData == null) continue;

            Vector3 p = t.transform.position;
            Vector3 s = t.terrainData.size;
            if (wx >= p.x && wx <= p.x + s.x && wz >= p.z && wz <= p.z + s.z)
            {
                return t;
            }
        }
        return null;
    }

    private bool ValidasiTitikDiTerrain(
        Terrain terrain,
        float wx,
        float wz,
        bool adaPlayer,
        Vector3 posisiPlayer,
        out Vector3 titikValid)
    {
        titikValid = Vector3.zero;
        TerrainData td = terrain.terrainData;
        Vector3 tPos = terrain.transform.position;
        Vector3 tSize = td.size;

        float normX = Mathf.Clamp01((wx - tPos.x) / tSize.x);
        float normZ = Mathf.Clamp01((wz - tPos.z) / tSize.z);

        float wy = terrain.SampleHeight(new Vector3(wx, 0f, wz)) + tPos.y;
        if (wy < batasMinimumTinggiTanah)
            return false;

        float kemiringan = td.GetSteepness(normX, normZ);
        if (kemiringan > maksKemiringanTanahDerajat)
            return false;

        Vector3 kandidat = new Vector3(wx, wy, wz);

        if (adaPlayer)
        {
            float dx = wx - posisiPlayer.x;
            float dz = wz - posisiPlayer.z;
            if ((dx * dx + dz * dz) < (jarakMinimumDariPlayer * jarakMinimumDariPlayer))
                return false;
        }

        float minSq = jarakAntarPohonMinimum * jarakAntarPohonMinimum;
        for (int i = 0; i < _posisiTerpakai.Count; i++)
        {
            Vector3 p = _posisiTerpakai[i];
            float dx = wx - p.x;
            float dz = wz - p.z;
            if ((dx * dx + dz * dz) < minSq)
                return false;
        }

        Collider[] tabrakan = Physics.OverlapSphere(kandidat + Vector3.up * 2.2f, radiusCekRintanganBangunan, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < tabrakan.Length; i++)
        {
            Collider c = tabrakan[i];
            if (c == null || c is TerrainCollider) continue;
            if (c.gameObject.name == "Ground") continue;
            if (c.GetComponent<FirebreakZone>() != null) continue;
            return false;
        }

        titikValid = kandidat;
        return true;
    }

    private void CobaNyalakanSatuPohonAcak()
    {
        int sedangMenyala = 0;
        List<FlammableTree> kandidatBelumMenyala = new List<FlammableTree>();

        for (int i = 0; i < _pohonHasilSpawn.Count; i++)
        {
            FlammableTree p = _pohonHasilSpawn[i];
            if (p == null) continue;

            if (p.IsTerbakar)
            {
                sedangMenyala++;
            }
            else if (p.bisaDinyalakanUlang &&
                     !p.TerlindungiSekatBakar &&
                     !TerrainFirebreakSystem.ApakahPenyebaranKePohonTerblokir(p.transform.position))
            {
                kandidatBelumMenyala.Add(p);
            }
        }

        if (sedangMenyala >= batasMaksTerbakarBersamaan || kandidatBelumMenyala.Count == 0)
            return;

        FlammableTree terpilih = kandidatBelumMenyala[UnityEngine.Random.Range(0, kandidatBelumMenyala.Count)];
        terpilih.Nyalakan();
    }

    private static float NextFloat(System.Random rng, float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    private static Transform CariTransformPlayer()
    {
        PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
        if (pm != null) return pm.transform;

        CharacterController cc = FindAnyObjectByType<CharacterController>();
        return cc != null ? cc.transform : null;
    }
}
