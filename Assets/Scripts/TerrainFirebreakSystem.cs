using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Penanda titik galian parit sekat bakar di dunia (tanpa MeshRenderer/lempengan visual)
/// agar tetap dapat dideteksi baik lewat query spasial maupun Physics.OverlapSphere trigger.
/// </summary>
[DisallowMultipleComponent]
public sealed class FirebreakZone : MonoBehaviour
{
    public float radiusParit = 1.3f;
    public float radiusBlokirApi = 2.6f;
}

/// <summary>
/// Sistem deformasi Terrain real-time untuk mekanik Cangkul (Parit Sekat Bakar):
/// 1. Menyimpan salinan heightmap asli (originalHeights) seluruh Terrain aktif di OnEnable() / Start().
/// 2. Menggali cekungan parit (radius ~1.0 - 1.5m) secara real-time memakai TerrainData.GetHeights & SetHeights.
/// 3. Memunculkan efek ParticleSystem percikan bongkahan tanah & kepulan debu alami di titik galian.
/// 4. Mengembalikan seluruh TerrainData ke originalHeights di OnDisable() dan OnApplicationQuit()
///    agar aset Terrain asli tidak berubah permanen setelah keluar dari Play Mode.
/// 5. Mencatat seluruh titik & jalur parit sekat bakar untuk memblokir penyebaran/penyalaan api.
/// </summary>
[DisallowMultipleComponent]
public class TerrainFirebreakSystem : MonoBehaviour
{
    public static TerrainFirebreakSystem Instance { get; private set; }

    private sealed class BackupTerrainData
    {
        public TerrainData terrainData;
        public int resolusi;
        public float[,] originalHeights;
        public bool sudahDimodifikasi;
    }

    public struct TitikSekatBakar
    {
        public Vector3 posisi;
        public float radiusParit;
        public float radiusBlokirJalur;
        public float radiusLindungPohon;
    }

    // Dictionary statis agar originalHeights yang direkam pertama kali tidak pernah tertimpa
    // oleh heightmap yang sudah tergali apabila komponen sempat disable/enable di tengah sesi.
    private static readonly Dictionary<TerrainData, BackupTerrainData> _backupHeightmapAsli =
        new Dictionary<TerrainData, BackupTerrainData>();

    private static readonly List<TitikSekatBakar> _daftarTitikSekat = new List<TitikSekatBakar>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        PulihkanSeluruhTerrainDataStatis();
        _backupHeightmapAsli.Clear();
        _daftarTitikSekat.Clear();
        Instance = null;
    }

#if UNITY_EDITOR
    static TerrainFirebreakSystem()
    {
        EditorApplication.playModeStateChanged -= PadaPerubahanStatusPlayMode;
        EditorApplication.playModeStateChanged += PadaPerubahanStatusPlayMode;
    }

    private static void PadaPerubahanStatusPlayMode(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            PulihkanSeluruhTerrainDataStatis();
            _backupHeightmapAsli.Clear();
            _daftarTitikSekat.Clear();
        }
    }
#endif

    [Header("Pengaturan Galian Parit Cangkul (Sekat Bakar)")]
    [Tooltip("Radius cekungan galian cangkul di permukaan Terrain (meter).")]
    [Range(0.8f, 2.5f)]
    [SerializeField] private float radiusGalianMeter = 1.30f;

    [Tooltip("Kedalaman penurunan tanah tiap satu ayunan cangkul (meter).")]
    [Range(0.10f, 1.20f)]
    [SerializeField] private float kedalamanPerCangkulMeter = 0.44f;

    [Tooltip("Batas kedalaman maksimum cekungan parit dari permukaan asli Terrain (meter).")]
    [Range(0.25f, 2.00f)]
    [SerializeField] private float kedalamanMaksParitMeter = 0.88f;

    [Header("Pengaturan Pemblokiran Api (Sekat Bakar)")]
    [Tooltip("Radius pemblokiran jalur rambatan api yang melintasi titik parit cangkul (meter).")]
    [SerializeField] private float radiusBlokirJalurApi = 2.65f;

    [Tooltip("Radius perlindungan pohon di sekitar parit yang sudah dicangkul agar api tidak menyala/merambat (meter).")]
    [SerializeField] private float radiusPerlindunganPohon = 4.25f;

    [Tooltip("Jarak penggabungan titik sekat bakar berdekatan agar daftar tetap hemat memori (meter).")]
    [SerializeField] private float jarakGabungTitikSekat = 0.55f;

    private ParticleSystem _psBongkahanTanah;
    private ParticleSystem _psDebuTanah;
    private Material _matBongkahanTanah;
    private Material _matDebuHalus;
    private Texture2D _texPartikelBulatHalus;
    private Texture2D _texBongkahanTanah;
    private Transform _wadahZonaSekat;

    public float RadiusGalianMeter => radiusGalianMeter;
    public float RadiusPerlindunganPohon => radiusPerlindunganPohon;
    public static IReadOnlyList<TitikSekatBakar> DaftarTitikSekat => _daftarTitikSekat;

    /// <summary>
    /// Memastikan komponen TerrainFirebreakSystem aktif di scene (dipasang pada objek Player atau pengelola tersendiri).
    /// </summary>
    public static TerrainFirebreakSystem PastikanTersedia(GameObject hostOpsional = null)
    {
        if (Instance != null)
        {
            return Instance;
        }

        TerrainFirebreakSystem existing = FindAnyObjectByType<TerrainFirebreakSystem>();
        if (existing != null)
        {
            Instance = existing;
            existing.SimpanOriginalHeightsSemuaTerrain();
            return existing;
        }

        GameObject targetHost = hostOpsional;
        if (targetHost == null)
        {
            PlayerHotbar hotbar = FindAnyObjectByType<PlayerHotbar>();
            if (hotbar != null)
            {
                targetHost = hotbar.gameObject;
            }
        }

        if (targetHost == null)
        {
            targetHost = new GameObject("TerrainFirebreakSystem");
        }

        TerrainFirebreakSystem baru = targetHost.GetComponent<TerrainFirebreakSystem>();
        if (baru == null)
        {
            baru = targetHost.AddComponent<TerrainFirebreakSystem>();
        }

        Instance = baru;
        baru.SimpanOriginalHeightsSemuaTerrain();
        return baru;
    }

    private void Awake()
    {
        if (Instance == null || Instance == this)
        {
            Instance = this;
        }
    }

    private void OnEnable()
    {
        if (Instance == null)
        {
            Instance = this;
        }

        // Sangat Penting: Simpan salinan originalHeights seluruh Terrain segera saat OnEnable()
        SimpanOriginalHeightsSemuaTerrain();
    }

    private void Start()
    {
        // Pastikan Terrain yang baru aktif saat Start() juga sudah tersimpan originalHeights-nya
        SimpanOriginalHeightsSemuaTerrain();
    }

    private void OnDisable()
    {
        // Kembalikan seluruh ketinggian TerrainData ke originalHeights saat keluar Play Mode / nonaktif
        KembalikanSemuaTerrainKeKondisiSemula();
        BersihkanWadahZonaSekat();
        _daftarTitikSekat.Clear();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnApplicationQuit()
    {
        // Jaminan pengembalian penuh TerrainData ke kondisi semula sebelum aplikasi / Play Mode berhenti
        KembalikanSemuaTerrainKeKondisiSemula();
        _backupHeightmapAsli.Clear();
        _daftarTitikSekat.Clear();
    }

    private void OnDestroy()
    {
        KembalikanSemuaTerrainKeKondisiSemula();

        if (_matBongkahanTanah != null) Destroy(_matBongkahanTanah);
        if (_matDebuHalus != null) Destroy(_matDebuHalus);
        if (_texPartikelBulatHalus != null) Destroy(_texPartikelBulatHalus);
        if (_texBongkahanTanah != null) Destroy(_texBongkahanTanah);
    }

    /// <summary>
    /// Mereset ulang cekungan parit ke kondisi mulus awal dan menghapus catatan sekat bakar (misal saat Restart Sesi).
    /// </summary>
    public void ResetSesiBaru()
    {
        KembalikanSemuaTerrainKeKondisiSemula();
        BersihkanWadahZonaSekat();
        _daftarTitikSekat.Clear();
        SimpanOriginalHeightsSemuaTerrain();
    }

    // =========================================================================
    // 1. BACKUP & RESTORE HEIGHTMAP TERRAINDATA (MENCEGAH KERUSAKAN PERMANEN)
    // =========================================================================

    /// <summary>
    /// Menyimpan salinan penuh array ketinggian awal (originalHeights) dari semua Terrain di scene.
    /// </summary>
    public void SimpanOriginalHeightsSemuaTerrain()
    {
        Terrain[] aktif = Terrain.activeTerrains;
        if (aktif != null)
        {
            for (int i = 0; i < aktif.Length; i++)
            {
                PastikanBackupSatuTerrain(aktif[i]);
            }
        }

        Terrain[] semua = FindObjectsByType<Terrain>();
        if (semua != null)
        {
            for (int i = 0; i < semua.Length; i++)
            {
                PastikanBackupSatuTerrain(semua[i]);
            }
        }
    }

    private static BackupTerrainData PastikanBackupSatuTerrain(Terrain terrain)
    {
        if (terrain == null || terrain.terrainData == null)
        {
            return null;
        }

        TerrainData td = terrain.terrainData;
        if (_backupHeightmapAsli.TryGetValue(td, out BackupTerrainData existing) && existing.originalHeights != null)
        {
            return existing;
        }

        int res = td.heightmapResolution;
        float[,] salinanAwal = td.GetHeights(0, 0, res, res);

        BackupTerrainData backup = new BackupTerrainData
        {
            terrainData = td,
            resolusi = res,
            originalHeights = salinanAwal,
            sudahDimodifikasi = false
        };

        _backupHeightmapAsli[td] = backup;
        return backup;
    }

    /// <summary>
    /// Mengembalikan seluruh TerrainData yang telah dimodifikasi ke array originalHeights semula.
    /// </summary>
    public void KembalikanSemuaTerrainKeKondisiSemula()
    {
        PulihkanSeluruhTerrainDataStatis();
    }

    private static void PulihkanSeluruhTerrainDataStatis()
    {
        if (_backupHeightmapAsli.Count == 0)
        {
            return;
        }

        foreach (KeyValuePair<TerrainData, BackupTerrainData> kvp in _backupHeightmapAsli)
        {
            BackupTerrainData backup = kvp.Value;
            if (backup == null || !backup.sudahDimodifikasi)
            {
                continue;
            }

            if (backup.terrainData != null && backup.originalHeights != null)
            {
                backup.terrainData.SetHeights(0, 0, backup.originalHeights);
                backup.sudahDimodifikasi = false;
            }
        }
    }

    // =========================================================================
    // 2. DEFORMASI CEKUNGAN PARIT REAL-TIME (GETHEIGHTS & SETHEIGHTS)
    // =========================================================================

    /// <summary>
    /// Menggali cekungan parit sekat bakar di titik dunia (hit.point) pada permukaan Terrain,
    /// memunculkan percikan partikel tanah, dan mendaftarkan titik pemblokir api.
    /// </summary>
    public bool GaliCekunganSekatBakar(Vector3 hitPoint, Vector3 hitNormal, Terrain terrainUtama = null)
    {
        SimpanOriginalHeightsSemuaTerrain();

        List<Terrain> daftarKandidat = KumpulkanTerrainSekitarTitik(hitPoint, radiusGalianMeter, terrainUtama);
        bool berhasilMenggali = false;

        for (int i = 0; i < daftarKandidat.Count; i++)
        {
            if (GaliPadaSatuTileTerrain(daftarKandidat[i], hitPoint))
            {
                berhasilMenggali = true;
            }
        }

        // Tetap catat titik sekat bakar & mainkan partikel percikan tanah alami di lokasi hit.point
        DaftarkanTitikSekatBakar(hitPoint);
        MainkanPartikelPercikanTanah(hitPoint, hitNormal);

        return berhasilMenggali;
    }

    private bool GaliPadaSatuTileTerrain(Terrain terrain, Vector3 worldPoint)
    {
        BackupTerrainData backup = PastikanBackupSatuTerrain(terrain);
        if (backup == null || backup.originalHeights == null)
        {
            return false;
        }

        TerrainData td = terrain.terrainData;
        Vector3 tPos = terrain.transform.position;
        Vector3 tSize = td.size;
        int res = backup.resolusi;

        if (res < 2 || tSize.x <= 0.01f || tSize.y <= 0.01f || tSize.z <= 0.01f)
        {
            return false;
        }

        // Konversi koordinat dunia (hit.point) ke indeks grid heightmap [0 .. res - 1]
        float normX = (worldPoint.x - tPos.x) / tSize.x;
        float normZ = (worldPoint.z - tPos.z) / tSize.z;

        float centerHmX = normX * (res - 1);
        float centerHmZ = normZ * (res - 1);

        float meterPerSampelX = tSize.x / (res - 1);
        float meterPerSampelZ = tSize.z / (res - 1);

        // Pastikan radius efektif minimal menjangkau vertex terdekat meskipun resolusi heightmap renggang
        float radiusEfektifX = Mathf.Max(radiusGalianMeter, meterPerSampelX * 1.35f);
        float radiusEfektifZ = Mathf.Max(radiusGalianMeter, meterPerSampelZ * 1.35f);

        int radiusSampelX = Mathf.CeilToInt(radiusEfektifX / meterPerSampelX) + 1;
        int radiusSampelZ = Mathf.CeilToInt(radiusEfektifZ / meterPerSampelZ) + 1;

        int pusatIdxX = Mathf.RoundToInt(centerHmX);
        int pusatIdxZ = Mathf.RoundToInt(centerHmZ);

        int xBase = Mathf.Clamp(pusatIdxX - radiusSampelX, 0, res - 1);
        int zBase = Mathf.Clamp(pusatIdxZ - radiusSampelZ, 0, res - 1);
        int xEnd = Mathf.Clamp(pusatIdxX + radiusSampelX, 0, res - 1);
        int zEnd = Mathf.Clamp(pusatIdxZ + radiusSampelZ, 0, res - 1);

        int patchWidth = xEnd - xBase + 1;
        int patchHeight = zEnd - zBase + 1;
        if (patchWidth <= 0 || patchHeight <= 0)
        {
            return false;
        }

        // Ambil potongan heightmap lokal dengan GetHeights (indeks Unity: [z, x])
        float[,] heightsPatch = td.GetHeights(xBase, zBase, patchWidth, patchHeight);
        float[,] original = backup.originalHeights;

        float turunPerAyunanNorm = kedalamanPerCangkulMeter / tSize.y;
        float turunMaksNorm = Mathf.Max(kedalamanPerCangkulMeter, kedalamanMaksParitMeter) / tSize.y;

        bool adaPerubahan = false;

        for (int dz = 0; dz < patchHeight; dz++)
        {
            int hmZ = zBase + dz;
            float vertexWorldZ = tPos.z + ((float)hmZ / (res - 1)) * tSize.z;
            float dzNorm = (vertexWorldZ - worldPoint.z) / radiusEfektifZ;

            for (int dx = 0; dx < patchWidth; dx++)
            {
                int hmX = xBase + dx;
                float vertexWorldX = tPos.x + ((float)hmX / (res - 1)) * tSize.x;
                float dxNorm = (vertexWorldX - worldPoint.x) / radiusEfektifX;

                float jarakNormSq = dxNorm * dxNorm + dzNorm * dzNorm;
                if (jarakNormSq >= 1f)
                {
                    continue;
                }

                float jarakNorm = Mathf.Sqrt(jarakNormSq);

                // Kurva cekungan parit: dasar parit lebar & tegas, bibir pinggiran melengkung halus
                float bobotCekungan = Mathf.SmoothStep(0f, 1f, 1f - jarakNorm);
                bobotCekungan = Mathf.Pow(bobotCekungan, 0.72f);

                float tinggiAwalVertex = original[hmZ, hmX];
                float batasBawahVertex = Mathf.Max(0f, tinggiAwalVertex - (turunMaksNorm * bobotCekungan));

                float tinggiSekarang = heightsPatch[dz, dx];
                float tinggiTarget = Mathf.Max(batasBawahVertex, tinggiSekarang - (turunPerAyunanNorm * bobotCekungan));

                if (tinggiTarget < tinggiSekarang - 0.0000005f)
                {
                    heightsPatch[dz, dx] = tinggiTarget;
                    adaPerubahan = true;
                }
            }
        }

        if (!adaPerubahan)
        {
            return false;
        }

        // Terapkan kembali potongan heightmap secara real-time (memperbarui visual mesh & TerrainCollider)
        td.SetHeights(xBase, zBase, heightsPatch);
        backup.sudahDimodifikasi = true;
        return true;
    }

    private static List<Terrain> KumpulkanTerrainSekitarTitik(Vector3 point, float radius, Terrain terrainUtama)
    {
        List<Terrain> hasil = new List<Terrain>(4);
        if (terrainUtama != null && terrainUtama.terrainData != null)
        {
            hasil.Add(terrainUtama);
        }

        Terrain[] semua = Terrain.activeTerrains;
        if (semua == null || semua.Length == 0)
        {
            return hasil;
        }

        float margin = radius + 1.5f;
        for (int i = 0; i < semua.Length; i++)
        {
            Terrain t = semua[i];
            if (t == null || t == terrainUtama || t.terrainData == null)
            {
                continue;
            }

            Vector3 p = t.transform.position;
            Vector3 s = t.terrainData.size;
            if (point.x >= p.x - margin && point.x <= p.x + s.x + margin &&
                point.z >= p.z - margin && point.z <= p.z + s.z + margin)
            {
                hasil.Add(t);
            }
        }

        return hasil;
    }

    // =========================================================================
    // 3. EFEK PARTIKEL PERCIKAN TANAH & DEBU GALIAN NATURAL (PARTICLESYSTEM)
    // =========================================================================

    /// <summary>
    /// Memainkan efek percikan bongkahan tanah dan kepulan debu halus saat cangkul menghantam tanah.
    /// </summary>
    public void MainkanPartikelPercikanTanah(Vector3 posisi, Vector3 normalPermukaan)
    {
        PastikanSistemPartikelTanahSiap();

        Vector3 arahSemburan = Vector3.Slerp(Vector3.up, normalPermukaan.sqrMagnitude > 0.001f ? normalPermukaan.normalized : Vector3.up, 0.55f).normalized;
        Quaternion rotasiSemburan = Quaternion.LookRotation(arahSemburan);

        if (_psBongkahanTanah != null)
        {
            _psBongkahanTanah.transform.position = posisi + arahSemburan * 0.06f;
            _psBongkahanTanah.transform.rotation = rotasiSemburan;
            _psBongkahanTanah.Emit(32);
        }

        if (_psDebuTanah != null)
        {
            _psDebuTanah.transform.position = posisi + Vector3.up * 0.10f;
            _psDebuTanah.transform.rotation = Quaternion.LookRotation(Vector3.up);
            _psDebuTanah.Emit(14);
        }
    }

    private void PastikanSistemPartikelTanahSiap()
    {
        if (_psBongkahanTanah != null && _psDebuTanah != null)
        {
            return;
        }

        SiapkanMaterialPartikelTanah();

        // A. Partikel bongkahan & butiran tanah terlempar lalu memantul di permukaan Terrain
        if (_psBongkahanTanah == null)
        {
            GameObject clodObj = new GameObject("VFX_PercikanBongkahanTanah");
            clodObj.transform.SetParent(transform, false);
            _psBongkahanTanah = clodObj.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = clodObj.GetComponent<ParticleSystemRenderer>();

            ParticleSystem.MainModule main = _psBongkahanTanah.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.19f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1.65f;
            main.maxParticles = 256;

            Gradient warnaTanah = new Gradient();
            warnaTanah.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.23f, 0.15f, 0.09f), 0.0f),
                    new GradientColorKey(new Color(0.36f, 0.24f, 0.14f), 0.5f),
                    new GradientColorKey(new Color(0.46f, 0.33f, 0.20f), 1.0f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f)
                }
            );
            ParticleSystem.MinMaxGradient gradAcak = new ParticleSystem.MinMaxGradient(warnaTanah)
            {
                mode = ParticleSystemGradientMode.RandomColor
            };
            main.startColor = gradAcak;

            ParticleSystem.EmissionModule em = _psBongkahanTanah.emission;
            em.enabled = false;

            ParticleSystem.ShapeModule shape = _psBongkahanTanah.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 36f;
            shape.radius = 0.26f;

            ParticleSystem.RotationOverLifetimeModule rot = _psBongkahanTanah.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-5.5f, 5.5f);

            ParticleSystem.SizeOverLifetimeModule sol = _psBongkahanTanah.sizeOverLifetime;
            sol.enabled = true;
            AnimationCurve kurvaKecil = new AnimationCurve(
                new Keyframe(0f, 0.9f),
                new Keyframe(0.7f, 1.0f),
                new Keyframe(1f, 0.15f)
            );
            sol.size = new ParticleSystem.MinMaxCurve(1f, kurvaKecil);

            // Aktifkan pantulan ringan di atas permukaan Terrain agar tanah jatuh natural ke parit
            ParticleSystem.CollisionModule col = _psBongkahanTanah.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.quality = ParticleSystemCollisionQuality.Medium;
            col.dampen = 0.55f;
            col.bounce = 0.22f;
            col.lifetimeLoss = 0.15f;

            psr.sharedMaterial = _matBongkahanTanah;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        // B. Partikel kepulan debu tanah lembut di bibir parit
        if (_psDebuTanah == null)
        {
            GameObject dustObj = new GameObject("VFX_KepulanDebuCangkul");
            dustObj.transform.SetParent(transform, false);
            _psDebuTanah = dustObj.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = dustObj.GetComponent<ParticleSystemRenderer>();

            ParticleSystem.MainModule main = _psDebuTanah.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.38f, 0.72f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.05f;
            main.maxParticles = 128;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.45f, 0.34f, 0.23f, 0.42f),
                new Color(0.35f, 0.26f, 0.17f, 0.34f)
            );

            ParticleSystem.EmissionModule em = _psDebuTanah.emission;
            em.enabled = false;

            ParticleSystem.ShapeModule shape = _psDebuTanah.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 62f;
            shape.radius = 0.42f;

            ParticleSystem.SizeOverLifetimeModule sol = _psDebuTanah.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.75f));

            ParticleSystem.ColorOverLifetimeModule col = _psDebuTanah.colorOverLifetime;
            col.enabled = true;
            Gradient fadeDebu = new Gradient();
            fadeDebu.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.15f),
                    new GradientAlphaKey(0.65f, 0.55f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            col.color = new ParticleSystem.MinMaxGradient(fadeDebu);

            ParticleSystem.RotationOverLifetimeModule rot = _psDebuTanah.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);

            psr.sharedMaterial = _matDebuHalus;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }
    }

    private void SiapkanMaterialPartikelTanah()
    {
        if (_texBongkahanTanah == null)
        {
            _texBongkahanTanah = BuatTeksturBongkahanOrganik(32);
        }

        if (_texPartikelBulatHalus == null)
        {
            _texPartikelBulatHalus = BuatTeksturDebuRadialHalus(64);
        }

        if (_matBongkahanTanah == null)
        {
            _matBongkahanTanah = BuatMaterialPartikelURP("Mat_PartikelBongkahanTanah", _texBongkahanTanah);
        }

        if (_matDebuHalus == null)
        {
            _matDebuHalus = BuatMaterialPartikelURP("Mat_PartikelDebuCangkul", _texPartikelBulatHalus);
        }
    }

    private static Material BuatMaterialPartikelURP(string nama, Texture2D tekstur)
    {
        Material mat = null;

        RenderPipelineAsset pipe = GraphicsSettings.currentRenderPipeline;
        if (pipe != null && pipe.defaultParticleMaterial != null)
        {
            mat = new Material(pipe.defaultParticleMaterial);
        }
        else
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh != null) mat = new Material(sh);
        }

        if (mat == null)
        {
            return null;
        }

        mat.name = nama;
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;

        if (tekstur != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tekstur);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tekstur);
        }

        return mat;
    }

    private static Texture2D BuatTeksturBongkahanOrganik(int ukuran)
    {
        Texture2D tex = new Texture2D(ukuran, ukuran, TextureFormat.RGBA32, false)
        {
            name = "Tex_BongkahanTanah",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float pusat = (ukuran - 1) * 0.5f;
        for (int y = 0; y < ukuran; y++)
        {
            for (int x = 0; x < ukuran; x++)
            {
                float dx = (x - pusat) / pusat;
                float dy = (y - pusat) / pusat;
                float sudut = Mathf.Atan2(dy, dx);
                // Siluet gumpalan tanah tak beraturan (bukan kotak kaku)
                float gelombang = 0.80f + 0.14f * Mathf.Sin(sudut * 3f + 0.7f) + 0.08f * Mathf.Cos(sudut * 5f - 1.2f);
                float dist = Mathf.Sqrt(dx * dx + dy * dy) / gelombang;
                float alpha = Mathf.Clamp01((1.0f - dist) * 4.2f);
                float terang = Mathf.Lerp(1.0f, 0.72f, Mathf.Clamp01(dist));
                tex.SetPixel(x, y, new Color(terang, terang, terang, alpha));
            }
        }

        tex.Apply();
        return tex;
    }

    private static Texture2D BuatTeksturDebuRadialHalus(int ukuran)
    {
        Texture2D tex = new Texture2D(ukuran, ukuran, TextureFormat.RGBA32, false)
        {
            name = "Tex_DebuRadialHalus",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float pusat = (ukuran - 1) * 0.5f;
        for (int y = 0; y < ukuran; y++)
        {
            for (int x = 0; x < ukuran; x++)
            {
                float dx = (x - pusat) / pusat;
                float dy = (y - pusat) / pusat;
                float dist = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float alpha = Mathf.Pow(1f - dist, 2.2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.Apply();
        return tex;
    }

    // =========================================================================
    // 4. SISTEM DETEKSI & PEMBLOKIRAN PENYEBARAN API (SEKAT BAKAR)
    // =========================================================================

    private void DaftarkanTitikSekatBakar(Vector3 posisiDunia)
    {
        float gabungSq = jarakGabungTitikSekat * jarakGabungTitikSekat;
        for (int i = 0; i < _daftarTitikSekat.Count; i++)
        {
            Vector3 p = _daftarTitikSekat[i].posisi;
            float dx = posisiDunia.x - p.x;
            float dz = posisiDunia.z - p.z;
            if ((dx * dx + dz * dz) <= gabungSq)
            {
                // Perbarui titik yang berimpitan
                TitikSekatBakar diperbarui = _daftarTitikSekat[i];
                diperbarui.posisi = posisiDunia;
                diperbarui.radiusParit = Mathf.Max(diperbarui.radiusParit, radiusGalianMeter);
                diperbarui.radiusBlokirJalur = Mathf.Max(diperbarui.radiusBlokirJalur, radiusBlokirJalurApi);
                diperbarui.radiusLindungPohon = Mathf.Max(diperbarui.radiusLindungPohon, radiusPerlindunganPohon);
                _daftarTitikSekat[i] = diperbarui;
                return;
            }
        }

        _daftarTitikSekat.Add(new TitikSekatBakar
        {
            posisi = posisiDunia,
            radiusParit = radiusGalianMeter,
            radiusBlokirJalur = radiusBlokirJalurApi,
            radiusLindungPohon = radiusPerlindunganPohon
        });

        BuatMarkerTriggerSekatBakar(posisiDunia);
    }

    private void BuatMarkerTriggerSekatBakar(Vector3 posisiDunia)
    {
        if (_wadahZonaSekat == null)
        {
            GameObject container = new GameObject("SekatBakar_Zones");
            _wadahZonaSekat = container.transform;
        }

        GameObject marker = new GameObject($"FirebreakZone_{_daftarTitikSekat.Count:000}");
        marker.transform.SetParent(_wadahZonaSekat, false);
        marker.transform.position = posisiDunia;

        int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
        if (ignoreRaycastLayer >= 0)
        {
            marker.layer = ignoreRaycastLayer;
        }

        SphereCollider trigger = marker.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = radiusBlokirJalurApi;

        FirebreakZone zone = marker.AddComponent<FirebreakZone>();
        zone.radiusParit = radiusGalianMeter;
        zone.radiusBlokirApi = radiusBlokirJalurApi;
    }

    private void BersihkanWadahZonaSekat()
    {
        if (_wadahZonaSekat != null)
        {
            if (Application.isPlaying) Destroy(_wadahZonaSekat.gameObject);
            else DestroyImmediate(_wadahZonaSekat.gameObject);
            _wadahZonaSekat = null;
        }
    }

    /// <summary>
    /// Mengecek apakah suatu koordinat dunia berada di dalam area parit sekat bakar yang sudah dicangkul.
    /// </summary>
    public static bool ApakahAdaSekatBakarDiTitik(Vector3 posisi, float ekstraRadius = 0f)
    {
        for (int i = 0; i < _daftarTitikSekat.Count; i++)
        {
            TitikSekatBakar t = _daftarTitikSekat[i];
            float r = t.radiusParit + Mathf.Max(0f, ekstraRadius);
            float dx = posisi.x - t.posisi.x;
            float dz = posisi.z - t.posisi.z;
            if ((dx * dx + dz * dz) <= (r * r))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Mengecek apakah pohon pada posisi tertentu berada dalam lindungan galian sekat bakar di sekitarnya.
    /// </summary>
    public static bool ApakahPohonTerlindungiSekatBakar(Vector3 posisiPohon)
    {
        for (int i = 0; i < _daftarTitikSekat.Count; i++)
        {
            TitikSekatBakar t = _daftarTitikSekat[i];
            float dx = posisiPohon.x - t.posisi.x;
            float dz = posisiPohon.z - t.posisi.z;
            if ((dx * dx + dz * dz) <= (t.radiusLindungPohon * t.radiusLindungPohon))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Mengecek apakah jalur rambatan api dari titik sumber menuju titik target terputus oleh parit sekat bakar.
    /// </summary>
    public static bool ApakahJalurApiTerputusSekatBakar(Vector3 sumberApi, Vector3 targetApi)
    {
        if (_daftarTitikSekat.Count == 0)
        {
            return false;
        }

        Vector2 a = new Vector2(sumberApi.x, sumberApi.z);
        Vector2 b = new Vector2(targetApi.x, targetApi.z);

        for (int i = 0; i < _daftarTitikSekat.Count; i++)
        {
            TitikSekatBakar t = _daftarTitikSekat[i];
            Vector2 p = new Vector2(t.posisi.x, t.posisi.z);

            // Terblokir bila target berada dalam radius lindung pohon, atau garis rambatan melewati parit sekat bakar
            if ((b - p).sqrMagnitude <= (t.radiusLindungPohon * t.radiusLindungPohon))
            {
                return true;
            }

            float jarakKeGarisSq = HitungJarakTitikKeSegmenSq(p, a, b);
            if (jarakKeGarisSq <= (t.radiusBlokirJalur * t.radiusBlokirJalur))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Mengecek apakah suatu kandidat pohon terblokir oleh sekat bakar (baik di dekat pohon itu sendiri
    /// maupun di jalur rambatan dari pohon terdekat yang sedang terbakar).
    /// </summary>
    public static bool ApakahPenyebaranKePohonTerblokir(Vector3 posisiTarget)
    {
        if (_daftarTitikSekat.Count == 0)
        {
            return false;
        }

        if (ApakahPohonTerlindungiSekatBakar(posisiTarget))
        {
            return true;
        }

        // Cari pohon terdekat yang saat ini sedang terbakar sebagai sumber rambatan api
        IReadOnlyList<FlammableTree> semuaPohon = FlammableTree.SemuaPohon;
        FlammableTree sumberTerdekat = null;
        float jarakTerdekatSq = float.MaxValue;

        for (int i = 0; i < semuaPohon.Count; i++)
        {
            FlammableTree p = semuaPohon[i];
            if (p == null || !p.IsTerbakar)
            {
                continue;
            }

            Vector3 pos = p.transform.position;
            float dx = pos.x - posisiTarget.x;
            float dz = pos.z - posisiTarget.z;
            float dSq = dx * dx + dz * dz;
            if (dSq > 0.01f && dSq < jarakTerdekatSq)
            {
                jarakTerdekatSq = dSq;
                sumberTerdekat = p;
            }
        }

        if (sumberTerdekat != null)
        {
            return ApakahJalurApiTerputusSekatBakar(sumberTerdekat.transform.position, posisiTarget);
        }

        return false;
    }

    private static float HitungJarakTitikKeSegmenSq(Vector2 titik, Vector2 segA, Vector2 segB)
    {
        Vector2 ab = segB - segA;
        float panjangSq = ab.sqrMagnitude;
        if (panjangSq < 0.0001f)
        {
            return (titik - segA).sqrMagnitude;
        }

        float t = Mathf.Clamp01(Vector2.Dot(titik - segA, ab) / panjangSq);
        Vector2 proyeksi = segA + ab * t;
        return (titik - proyeksi).sqrMagnitude;
    }
}
