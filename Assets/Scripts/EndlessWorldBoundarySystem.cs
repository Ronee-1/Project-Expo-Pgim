using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Sistem Dunia Tak Terbatas (Endless Horizon) + Dinding Pembatas Tak Terlihat (Invisible Walls):
/// 1. Memasang 4 dinding collider invisible tebal & tinggi di sebelah dalam sabuk hutan tepi Terrain
///    sehingga pemain tidak pernah bisa mendekati tepi map ataupun terjatuh dari dunia.
/// 2. Menambahkan failsafe anti-jatuh & anti-keluar batas jika terjadi glitch fisika.
/// 3. Membangun hamparan perbukitan & pegunungan hutan 360 derajat (skirt terrain + hutan pinus
///    batched low-poly + kelanjutan bidang air) menyambung mulus dari tepi Terrain hingga ~580m ke cakrawala
///    sehingga dunia tampak luas tanpa ujung dan tepi map tidak terlihat.
/// </summary>
[DisallowMultipleComponent]
public class EndlessWorldBoundarySystem : MonoBehaviour
{
    public static EndlessWorldBoundarySystem Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    [Header("Konfigurasi Invisible Wall")]
    [Tooltip("Jarak masuk dinding invisible dari tepi paling luar Terrain (meter). Mencegah pemain melihat ujung map.")]
    [SerializeField] private float marginWallDariTepiTerrain = 22f;
    [SerializeField] private float ketebalanWall = 24f;
    [SerializeField] private float tinggiWall = 260f;

    [Header("Konfigurasi Cakrawala Tak Terbatas (Visual)")]
    [Tooltip("Jarak bentangan daratan & pegunungan luar dari tepi Terrain ke arah cakrawala (meter).")]
    [SerializeField] private float jarakBentanganLuar = 580f;
    [Tooltip("Jumlah pohon Spruce_008 yang disebar rapat di perbukitan cakrawala luar.")]
    [SerializeField] private int jumlahPohonCakrawala = 1650;

    private float _terrainMinX = -250f;
    private float _terrainMaxX = 250f;
    private float _terrainMinZ = -250f;
    private float _terrainMaxZ = 250f;

    private float _wallMinX = -228f;
    private float _wallMaxX = 228f;
    private float _wallMinZ = -228f;
    private float _wallMaxZ = 228f;

    private float _permukaanAirY = 8.1f;
    private bool _sudahDibangun;
    private float _waktuPeringatanBatasTerakhir = -999f;

    private Transform _playerTransform;
    private CharacterController _playerController;
    private Terrain[] _daftarTerrain;

    private readonly List<Mesh> _meshRuntime = new List<Mesh>(4);
    private readonly List<Material> _matRuntime = new List<Material>(6);

    public static EndlessWorldBoundarySystem PastikanTersedia()
    {
        if (Instance != null) return Instance;

        EndlessWorldBoundarySystem existing = FindAnyObjectByType<EndlessWorldBoundarySystem>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        GameObject go = new GameObject("EndlessWorld_BoundarySystem");
        Instance = go.AddComponent<EndlessWorldBoundarySystem>();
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
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        for (int i = 0; i < _meshRuntime.Count; i++)
            if (_meshRuntime[i] != null) Destroy(_meshRuntime[i]);
        for (int i = 0; i < _matRuntime.Count; i++)
            if (_matRuntime[i] != null) Destroy(_matRuntime[i]);

        _meshRuntime.Clear();
        _matRuntime.Clear();
    }

    public void BangunSistemBatasDanCakrawala()
    {
        if (_sudahDibangun) return;

        _daftarTerrain = Terrain.activeTerrains;
        if (_daftarTerrain == null || _daftarTerrain.Length == 0)
        {
            _daftarTerrain = FindObjectsByType<Terrain>();
        }
        if (_daftarTerrain == null || _daftarTerrain.Length == 0) return;

        HitungBatasTerrain();
        DeteksiTinggiAir();
        PastikanFarClipKameraMemadai();

        // 1. Pasang 4 Invisible Walls solid agar pemain tidak bisa mendekati tepi atau jatuh
        BangunEmpatInvisibleWall();

        // 2. Bangun skirt perbukitan & pegunungan 360 derajat menyambung mulus dari tepi Terrain
        BangunSkirtPegununganLuar();

        // 3. Bangun bidang kelanjutan air sungai di bawah lembah luar agar aliran air tidak terpotong
        BangunBidangAirLuar();

        // 4. Bangun ratusan pohon siluet hutan pinus di hamparan luar dalam 1 mesh gabungan ringan
        BangunHutanCakrawalaBatched();

        _sudahDibangun = true;
    }

    private void LateUpdate()
    {
        if (!_sudahDibangun || !GameMenuController.IsGameplayActive) return;

        if (_playerTransform == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null)
            {
                _playerTransform = pm.transform;
                _playerController = pm.GetComponent<CharacterController>();
            }
        }
        if (_playerTransform == null) return;

        Vector3 pos = _playerTransform.position;

        // Tampilkan pesan imersif lembut saat pemain menyentuh batas hutan invisible wall
        bool dekatBatas =
            pos.x <= _wallMinX + 1.8f || pos.x >= _wallMaxX - 1.8f ||
            pos.z <= _wallMinZ + 1.8f || pos.z >= _wallMaxZ - 1.8f;

        if (dekatBatas && (Time.time - _waktuPeringatanBatasTerakhir) >= 5.0f)
        {
            _waktuPeringatanBatasTerakhir = Time.time;
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "BATAS WILAYAH HUTAN",
                "Hutan rimba di depan terlalu lebat untuk dilalui — tetaplah di area tugas!",
                new Color(0.74f, 0.90f, 0.62f, 1f),
                2.8f
            );
        }

        // Failsafe keras anti-keluar map & anti-jatuh menembus tanah
        bool butuhKoreksi = false;
        Vector3 targetPos = pos;

        if (pos.x < _wallMinX + 0.5f) { targetPos.x = _wallMinX + 1.2f; butuhKoreksi = true; }
        else if (pos.x > _wallMaxX - 0.5f) { targetPos.x = _wallMaxX - 1.2f; butuhKoreksi = true; }

        if (pos.z < _wallMinZ + 0.5f) { targetPos.z = _wallMinZ + 1.2f; butuhKoreksi = true; }
        else if (pos.z > _wallMaxZ - 0.5f) { targetPos.z = _wallMaxZ - 1.2f; butuhKoreksi = true; }

        float tinggiTanah = SampleTinggiTerrainTerkunci(targetPos.x, targetPos.z);
        if (pos.y < tinggiTanah - 10f)
        {
            targetPos.y = tinggiTanah + 2.2f;
            butuhKoreksi = true;
        }

        if (butuhKoreksi)
        {
            if (_playerController != null) _playerController.enabled = false;
            _playerTransform.position = targetPos;
            if (_playerController != null) _playerController.enabled = true;
            Physics.SyncTransforms();
        }
    }

    // =========================================================================
    // 1. INVISIBLE BOUNDARY WALLS (4 SISI SOLID TANPA RENDERER)
    // =========================================================================

    private void BangunEmpatInvisibleWall()
    {
        float margin = Mathf.Clamp(marginWallDariTepiTerrain, 8f, 45f);
        _wallMinX = _terrainMinX + margin;
        _wallMaxX = _terrainMaxX - margin;
        _wallMinZ = _terrainMinZ + margin;
        _wallMaxZ = _terrainMaxZ - margin;

        float lebarPlayableX = Mathf.Max(20f, _wallMaxX - _wallMinX);
        float panjangPlayableZ = Mathf.Max(20f, _wallMaxZ - _wallMinZ);
        float pusatX = (_wallMinX + _wallMaxX) * 0.5f;
        float pusatZ = (_wallMinZ + _wallMaxZ) * 0.5f;
        float pusatY = 70f; // Menutup dari -60m sampai +200m

        GameObject folderWall = new GameObject("Invisible_Boundary_Walls");
        folderWall.transform.SetParent(transform, false);

        // Utara (+Z)
        BuatSatuWall(
            folderWall.transform,
            "InvisibleWall_Utara",
            new Vector3(pusatX, pusatY, _wallMaxZ + ketebalanWall * 0.5f),
            new Vector3(lebarPlayableX + ketebalanWall * 2f, tinggiWall, ketebalanWall)
        );
        // Selatan (-Z)
        BuatSatuWall(
            folderWall.transform,
            "InvisibleWall_Selatan",
            new Vector3(pusatX, pusatY, _wallMinZ - ketebalanWall * 0.5f),
            new Vector3(lebarPlayableX + ketebalanWall * 2f, tinggiWall, ketebalanWall)
        );
        // Timur (+X)
        BuatSatuWall(
            folderWall.transform,
            "InvisibleWall_Timur",
            new Vector3(_wallMaxX + ketebalanWall * 0.5f, pusatY, pusatZ),
            new Vector3(ketebalanWall, tinggiWall, panjangPlayableZ + ketebalanWall * 2f)
        );
        // Barat (-X)
        BuatSatuWall(
            folderWall.transform,
            "InvisibleWall_Barat",
            new Vector3(_wallMinX - ketebalanWall * 0.5f, pusatY, pusatZ),
            new Vector3(ketebalanWall, tinggiWall, panjangPlayableZ + ketebalanWall * 2f)
        );
    }

    private static void BuatSatuWall(Transform parent, string nama, Vector3 posisi, Vector3 ukuran)
    {
        GameObject wall = new GameObject(nama);
        wall.transform.SetParent(parent, false);
        wall.transform.position = posisi;

        BoxCollider box = wall.AddComponent<BoxCollider>();
        box.isTrigger = false;
        box.size = ukuran;
    }

    // =========================================================================
    // 2. SKIRT PERBUKITAN & PEGUNUNGAN 360 DERAJAT MENYAMBUNG TEPAT KE TERRAIN
    // =========================================================================

    private void BangunSkirtPegununganLuar()
    {
        const int segmenPerSisi = 64; // Total 256 kolom melingkar -> sangat mulus di sepanjang tepi
        const int cincinRadial = 14;  // Cincin menjauh dari tepi map hingga cakrawala

        float[] jarakCincin = new float[cincinRadial];
        // Cincin 0 overlap sedikit (-2.5m ke dalam tepi) agar tidak ada celah tipis sama sekali
        jarakCincin[0] = -2.5f;
        jarakCincin[1] = 2.0f;
        for (int r = 2; r < cincinRadial; r++)
        {
            float t = (float)(r - 1) / (cincinRadial - 2);
            // Eksponensial halus: rapat di dekat tepi, melebar jauh hingga jarakBentanganLuar
            jarakCincin[r] = 2.0f + Mathf.Pow(t, 1.75f) * jarakBentanganLuar;
        }

        int jumlahKeliling = segmenPerSisi * 4;
        int stride = jumlahKeliling + 1;

        List<Vector3> verts = new List<Vector3>(stride * cincinRadial);
        List<Color> colors = new List<Color>(stride * cincinRadial);
        List<Vector2> uvs = new List<Vector2>(stride * cincinRadial);
        List<int> tris = new List<int>(jumlahKeliling * (cincinRadial - 1) * 6);

        Color warnaRumputTepi = new Color(0.24f, 0.36f, 0.17f, 1f);
        Color warnaBukitHutan = new Color(0.18f, 0.29f, 0.15f, 1f);
        Color warnaGunungJauh = new Color(0.15f, 0.22f, 0.17f, 1f);
        Color warnaPuncakBatu = new Color(0.26f, 0.28f, 0.24f, 1f);

        for (int r = 0; r < cincinRadial; r++)
        {
            float distOut = jarakCincin[r];
            float tRadial = Mathf.Clamp01(distOut / Mathf.Max(1f, jarakBentanganLuar));

            for (int c = 0; c <= jumlahKeliling; c++)
            {
                int idxKeliling = c % jumlahKeliling;
                HitungTitikKeliling(idxKeliling, segmenPerSisi, distOut, out float wx, out float wz, out float tepiX, out float tepiZ);

                float tinggiTepi = SampleTinggiTerrainTerkunci(tepiX, tepiZ);
                float wy;

                if (r == 0)
                {
                    // Sedikit di bawah permukaan tepi dalam agar tidak z-fighting dengan Terrain asli
                    wy = SampleTinggiTerrainTerkunci(wx, wz) - 0.35f;
                }
                else
                {
                    wy = EvaluasiTinggiLuar(wx, wz, tinggiTepi, distOut, tRadial);
                }

                verts.Add(new Vector3(wx, wy, wz));
                uvs.Add(new Vector2(wx * 0.02f, wz * 0.02f));

                // Pewarnaan gradien alami: rumput hutan -> bukit pinus -> gunung jauh
                float faktorTinggi = Mathf.Clamp01((wy - tinggiTepi - 18f) / 65f);
                Color col = Color.Lerp(warnaRumputTepi, warnaBukitHutan, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tRadial * 2.4f)));
                col = Color.Lerp(col, warnaGunungJauh, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((tRadial - 0.32f) / 0.65f)));
                col = Color.Lerp(col, warnaPuncakBatu, faktorTinggi * 0.45f);
                colors.Add(col);
            }
        }

        for (int r = 0; r < cincinRadial - 1; r++)
        {
            int rowA = r * stride;
            int rowB = (r + 1) * stride;
            for (int c = 0; c < jumlahKeliling; c++)
            {
                int v00 = rowA + c;
                int v01 = rowA + c + 1;
                int v10 = rowB + c;
                int v11 = rowB + c + 1;

                // Winding searah jarum jam dilihat dari atas (+Y) -> normal menghadap ke atas (+Y)
                tris.Add(v00); tris.Add(v10); tris.Add(v11);
                tris.Add(v00); tris.Add(v11); tris.Add(v01);
            }
        }

        Mesh mesh = new Mesh { name = "Mesh_EndlessTerrainSkirt" };
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        _meshRuntime.Add(mesh);

        GameObject skirtObj = new GameObject("Visual_EndlessTerrainSkirt");
        skirtObj.transform.SetParent(transform, false);
        MeshFilter mf = skirtObj.AddComponent<MeshFilter>();
        MeshRenderer mr = skirtObj.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh;

        Material matSkirt = BuatMaterialVertexColor("Mat_EndlessTerrainSkirt", new Color(0.22f, 0.33f, 0.17f, 1f), 0.08f);
        mr.sharedMaterial = matSkirt;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
    }

    private float EvaluasiTinggiLuar(float wx, float wz, float tinggiTepi, float distOut, float tRadial)
    {
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(distOut / 75f));

        // Multi-octave Perlin noise untuk kontur perbukitan & pegunungan berlapis
        float n1 = Mathf.PerlinNoise(wx * 0.0042f + 31.7f, wz * 0.0042f + 19.3f);
        float n2 = Mathf.PerlinNoise(wx * 0.0115f + 74.1f, wz * 0.0115f + 52.8f);
        float n3 = Mathf.PerlinNoise(wx * 0.0280f + 11.4f, wz * 0.0280f + 88.2f);
        float ridge = 1f - Mathf.Abs(n1 * 2f - 1f);

        float bukitDekat = ((n2 - 0.38f) * 26f + (n3 - 0.5f) * 7f) * blend;
        float gunungJauh = (ridge * ridge * 92f + n1 * 38f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((tRadial - 0.14f) / 0.78f));

        // Pastikan tepian daratan tidak merosot menjadi jurang terbuka di belakang batas
        float tinggiDasar = Mathf.Max(tinggiTepi, _permukaanAirY + 0.8f);
        float hasil = Mathf.Lerp(tinggiTepi, tinggiDasar, blend) + bukitDekat + gunungJauh;
        return Mathf.Max(_permukaanAirY - 2.5f, hasil);
    }

    private void HitungTitikKeliling(int idx, int segPerSisi, float distOut, out float wx, out float wz, out float tepiX, out float tepiZ)
    {
        float minX = _terrainMinX;
        float maxX = _terrainMaxX;
        float minZ = _terrainMinZ;
        float maxZ = _terrainMaxZ;

        int sisi = idx / segPerSisi;
        float t = (float)(idx % segPerSisi) / segPerSisi;

        // Melingkar searah jarum jam (dilihat dari atas): Utara -> Timur -> Selatan -> Barat
        switch (sisi)
        {
            case 0: // Utara (+Z), dari Barat ke Timur
                tepiX = Mathf.Lerp(minX, maxX, t);
                tepiZ = maxZ;
                wx = Mathf.Lerp(minX - distOut, maxX + distOut, t);
                wz = maxZ + distOut;
                break;
            case 1: // Timur (+X), dari Utara ke Selatan
                tepiX = maxX;
                tepiZ = Mathf.Lerp(maxZ, minZ, t);
                wx = maxX + distOut;
                wz = Mathf.Lerp(maxZ + distOut, minZ - distOut, t);
                break;
            case 2: // Selatan (-Z), dari Timur ke Barat
                tepiX = Mathf.Lerp(maxX, minX, t);
                tepiZ = minZ;
                wx = Mathf.Lerp(maxX + distOut, minX - distOut, t);
                wz = minZ - distOut;
                break;
            default: // Barat (-X), dari Selatan ke Utara
                tepiX = minX;
                tepiZ = Mathf.Lerp(minZ, maxZ, t);
                wx = minX - distOut;
                wz = Mathf.Lerp(minZ - distOut, maxZ + distOut, t);
                break;
        }
    }

    // =========================================================================
    // 3. BIDANG AIR LANJUTAN DI LUAR TEPI MAP
    // =========================================================================

    private void BangunBidangAirLuar()
    {
        // Buat bidang air tipis di luar perimeter pada ketinggian permukaan sungai
        // agar jika sungai mencapai tepi map, airnya terlihat mengalir terus ke cakrawala
        float luar = jarakBentanganLuar * 0.92f;
        float minX = _terrainMinX;
        float maxX = _terrainMaxX;
        float minZ = _terrainMinZ;
        float maxZ = _terrainMaxZ;
        float y = _permukaanAirY - 0.08f;

        Vector3[] verts =
        {
            // Dalam (4 sudut tepi Terrain)
            new Vector3(minX, y, maxZ),
            new Vector3(maxX, y, maxZ),
            new Vector3(maxX, y, minZ),
            new Vector3(minX, y, minZ),
            // Luar (4 sudut cakrawala)
            new Vector3(minX - luar, y, maxZ + luar),
            new Vector3(maxX + luar, y, maxZ + luar),
            new Vector3(maxX + luar, y, minZ - luar),
            new Vector3(minX - luar, y, minZ - luar)
        };

        int[] tris =
        {
            0, 4, 5, 0, 5, 1, // Utara (+Y)
            1, 5, 6, 1, 6, 2, // Timur (+Y)
            2, 6, 7, 2, 7, 3, // Selatan (+Y)
            3, 7, 4, 3, 4, 0  // Barat (+Y)
        };

        Mesh m = new Mesh { name = "Mesh_EndlessWaterSkirt" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        _meshRuntime.Add(m);

        GameObject waterObj = new GameObject("Visual_EndlessWaterSkirt");
        waterObj.transform.SetParent(transform, false);
        MeshFilter mf = waterObj.AddComponent<MeshFilter>();
        MeshRenderer mr = waterObj.AddComponent<MeshRenderer>();
        mf.sharedMesh = m;

        Material matAir = BuatMaterialPolos("Mat_EndlessWater", new Color(0.12f, 0.30f, 0.34f, 1f), 0.72f);
        mr.sharedMaterial = matAir;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    // =========================================================================
    // 4. HUTAN CAKRAWALA MEMAKAI POHON ASLI DARI MAP (TERRAIN & BORDER_FOREST)
    // =========================================================================

    private struct TemplatePohonMap
    {
        public GameObject sumber;
        public Vector3 skalaDasar;
        public float offsetBawahY;
    }

    private void BangunHutanCakrawalaBatched()
    {
        List<TemplatePohonMap> templates = KumpulkanTemplatePohonAsliMap();
        if (templates.Count > 0)
        {
            SpawnHutanCakrawalaDariTemplateMap(templates);
            return;
        }

        // Fallback prosedural hanya jika map sama sekali tidak memiliki pohon
        BangunHutanCakrawalaFallbackProsedural();
    }

    private List<TemplatePohonMap> KumpulkanTemplatePohonAsliMap()
    {
        List<TemplatePohonMap> hasil = new List<TemplatePohonMap>(4);
        HashSet<Mesh> meshSudahAda = new HashSet<Mesh>();

        // 1. Cari khusus prefab pohon cemara/pinus ramping "Spruce_008" dari TerrainData.treePrototypes
        //    (menghindari pohon besar berkanopi lebar seperti Oak/Ash/Fruit).
        if (_daftarTerrain != null)
        {
            for (int tIdx = 0; tIdx < _daftarTerrain.Length; tIdx++)
            {
                Terrain t = _daftarTerrain[tIdx];
                if (t == null || t.terrainData == null) continue;

                TreePrototype[] protos = t.terrainData.treePrototypes;
                if (protos == null || protos.Length == 0) continue;

                TreeInstance[] instances = t.terrainData.treeInstances;
                float[] sumW = new float[protos.Length];
                float[] sumH = new float[protos.Length];
                int[] count = new int[protos.Length];

                if (instances != null)
                {
                    int langkah = Mathf.Max(1, instances.Length / 1500);
                    for (int i = 0; i < instances.Length; i += langkah)
                    {
                        int pi = instances[i].prototypeIndex;
                        if (pi >= 0 && pi < protos.Length)
                        {
                            sumW[pi] += instances[i].widthScale;
                            sumH[pi] += instances[i].heightScale;
                            count[pi]++;
                        }
                    }
                }

                for (int p = 0; p < protos.Length; p++)
                {
                    GameObject prefab = protos[p].prefab;
                    if (prefab == null || !ApakahPohonSpruceTarget(prefab.name)) continue;

                    MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    if (!meshSudahAda.Add(mf.sharedMesh)) continue;

                    float wScale = count[p] > 0 ? Mathf.Clamp(sumW[p] / count[p], 0.70f, 1.80f) : 1.0f;
                    float hScale = count[p] > 0 ? Mathf.Clamp(sumH[p] / count[p], 0.70f, 1.80f) : 1.0f;
                    Vector3 baseScale = new Vector3(
                        prefab.transform.localScale.x * wScale,
                        prefab.transform.localScale.y * hScale,
                        prefab.transform.localScale.z * wScale
                    );

                    float minY = HitungMinYLokalMesh(prefab);
                    hasil.Add(new TemplatePohonMap
                    {
                        sumber = prefab,
                        skalaDasar = baseScale,
                        offsetBawahY = minY
                    });
                }
            }
        }

        // 2. Cari objek Spruce_008 langsung di dalam Scene / Border_Forest bila belum ditemukan di Terrain
        if (hasil.Count == 0)
        {
            MeshFilter[] semuaMf = FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude);
            for (int i = 0; i < semuaMf.Length; i++)
            {
                MeshFilter mf = semuaMf[i];
                if (mf == null || mf.sharedMesh == null) continue;
                GameObject go = mf.gameObject;
                if (!ApakahPohonSpruceTarget(go.name)) continue;
                if (go.GetComponentInParent<FlammableTree>() != null) continue;
                if (!meshSudahAda.Add(mf.sharedMesh)) continue;

                float minY = HitungMinYLokalMesh(go);
                hasil.Add(new TemplatePohonMap
                {
                    sumber = go,
                    skalaDasar = go.transform.lossyScale,
                    offsetBawahY = minY
                });
                break;
            }
        }

        return hasil;
    }

    private static bool ApakahPohonSpruceTarget(string namaObjek)
    {
        if (string.IsNullOrEmpty(namaObjek)) return false;

        // Saring varian mati, tunggul, clutter, atau objek non-pohon
        string[] dilarang = { "Dead", "Stump", "Log", "Clutter", "Rock", "Stone", "Bush", "Grass", "Burned", "Flammable" };
        for (int i = 0; i < dilarang.Length; i++)
        {
            if (namaObjek.IndexOf(dilarang[i], StringComparison.OrdinalIgnoreCase) >= 0)
                return false;
        }

        // Cocokkan khusus pohon cemara/spruce hijau ramping seperti pada screenshot (Spruce_008 / PT_Pine_Tree_03_green)
        return namaObjek.IndexOf("Spruce_008", StringComparison.OrdinalIgnoreCase) >= 0 ||
               namaObjek.IndexOf("Spruce", StringComparison.OrdinalIgnoreCase) >= 0 ||
               namaObjek.IndexOf("PT_Pine_Tree_03_green", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static float HitungMinYLokalMesh(GameObject obj)
    {
        MeshFilter[] mfs = obj.GetComponentsInChildren<MeshFilter>(true);
        float minY = 0f;
        bool ada = false;
        for (int i = 0; i < mfs.Length; i++)
        {
            if (mfs[i] == null || mfs[i].sharedMesh == null) continue;
            float bMin = mfs[i].sharedMesh.bounds.min.y * mfs[i].transform.localScale.y + mfs[i].transform.localPosition.y;
            if (!ada || bMin < minY)
            {
                minY = bMin;
                ada = true;
            }
        }
        return ada ? minY : 0f;
    }

    private void SpawnHutanCakrawalaDariTemplateMap(List<TemplatePohonMap> templates)
    {
        GameObject folderHutan = new GameObject("Visual_EndlessForestCanopy");
        folderHutan.transform.SetParent(transform, false);

        // Siapkan versi bersih (tanpa Collider / Script / Shadow) dari tiap template agar kloning sangat cepat & ringan
        List<GameObject> prototipeBersih = new List<GameObject>(templates.Count);
        for (int i = 0; i < templates.Count; i++)
        {
            GameObject bersih = Instantiate(templates[i].sumber, folderHutan.transform);
            bersih.name = $"ProtoCakrawala_{i}";
            bersih.SetActive(false);

            // Hapus semua collider, rigidbody, audio, dan komponen perilaku yang tidak diperlukan di cakrawala
            Collider[] cols = bersih.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++) Destroy(cols[c]);

            Rigidbody[] rbs = bersih.GetComponentsInChildren<Rigidbody>(true);
            for (int r = 0; r < rbs.Length; r++) Destroy(rbs[r]);

            AudioSource[] auds = bersih.GetComponentsInChildren<AudioSource>(true);
            for (int a = 0; a < auds.Length; a++) Destroy(auds[a]);

            MonoBehaviour[] mbs = bersih.GetComponentsInChildren<MonoBehaviour>(true);
            for (int m = 0; m < mbs.Length; m++) Destroy(mbs[m]);

            Renderer[] rends = bersih.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < rends.Length; r++)
            {
                if (rends[r] == null) continue;
                rends[r].shadowCastingMode = ShadowCastingMode.Off;
                rends[r].receiveShadows = false;
            }

            prototipeBersih.Add(bersih);
        }

        System.Random rng = new System.Random(20261223);
        int jumlah = Mathf.Clamp(jumlahPohonCakrawala, 400, 2600);

        for (int i = 0; i < jumlah; i++)
        {
            int sisi = rng.Next(0, 4);
            float tDist = (float)rng.NextDouble();
            // Padat & rapat mulai tepat di belakang batas tepi map (1.5m - 120m) dan terus menyebar hingga 245m
            float distOut = 1.5f + (tDist * tDist) * 245f;

            float wx, wz, tepiX, tepiZ;
            float along = (float)rng.NextDouble();
            switch (sisi)
            {
                case 0: // Utara
                    tepiX = Mathf.Lerp(_terrainMinX, _terrainMaxX, along);
                    tepiZ = _terrainMaxZ;
                    wx = Mathf.Lerp(_terrainMinX - distOut, _terrainMaxX + distOut, along);
                    wz = _terrainMaxZ + distOut;
                    break;
                case 1: // Timur
                    tepiX = _terrainMaxX;
                    tepiZ = Mathf.Lerp(_terrainMaxZ, _terrainMinZ, along);
                    wx = _terrainMaxX + distOut;
                    wz = Mathf.Lerp(_terrainMaxZ + distOut, _terrainMinZ - distOut, along);
                    break;
                case 2: // Selatan
                    tepiX = Mathf.Lerp(_terrainMaxX, _terrainMinX, along);
                    tepiZ = _terrainMinZ;
                    wx = Mathf.Lerp(_terrainMaxX + distOut, _terrainMinX - distOut, along);
                    wz = _terrainMinZ - distOut;
                    break;
                default: // Barat
                    tepiX = _terrainMinX;
                    tepiZ = Mathf.Lerp(_terrainMinZ, _terrainMaxZ, along);
                    wx = _terrainMinX - distOut;
                    wz = Mathf.Lerp(_terrainMinZ - distOut, _terrainMaxZ + distOut, along);
                    break;
            }

            float tinggiTepi = SampleTinggiTerrainTerkunci(tepiX, tepiZ);
            float tRadial = Mathf.Clamp01(distOut / Mathf.Max(1f, jarakBentanganLuar));
            float wy = EvaluasiTinggiLuar(wx, wz, tinggiTepi, distOut, tRadial);
            if (wy <= _permukaanAirY + 0.55f) continue;

            int idxTpl = rng.Next(0, templates.Count);
            TemplatePohonMap tpl = templates[idxTpl];

            // Jaga ukuran ramping alami (tanpa pohon raksasa), dengan sedikit variasi tinggi alami
            float faktorVariasi = Mathf.Lerp(0.86f, 1.18f, (float)rng.NextDouble());
            Vector3 skalaAkhir = tpl.skalaDasar * faktorVariasi;
            float yaw = (float)(rng.NextDouble() * 360.0);
            float miringX = Mathf.Lerp(-3.5f, 3.5f, (float)rng.NextDouble());
            float miringZ = Mathf.Lerp(-3.5f, 3.5f, (float)rng.NextDouble());

            // Tanam pangkal batang sedikit ke tanah (-0.45m) agar tidak mengambang di lereng bukit
            float posY = wy - (tpl.offsetBawahY * skalaAkhir.y) - 0.45f;

            GameObject pohon = Instantiate(prototipeBersih[idxTpl], folderHutan.transform);
            pohon.name = $"PohonCakrawala_{i + 1:000}";
            pohon.transform.position = new Vector3(wx, posY, wz);
            pohon.transform.rotation = Quaternion.Euler(miringX, yaw, miringZ);
            pohon.transform.localScale = skalaAkhir;
            pohon.SetActive(true);
        }

        // Hapus objek prototipe sementara yang nonaktif
        for (int i = 0; i < prototipeBersih.Count; i++)
        {
            if (prototipeBersih[i] != null) Destroy(prototipeBersih[i]);
        }
    }

    private void BangunHutanCakrawalaFallbackProsedural()
    {
        System.Random rng = new System.Random(20261223);
        int jumlah = Mathf.Clamp(jumlahPohonCakrawala, 200, 1200);

        List<Vector3> verts = new List<Vector3>(jumlah * 14);
        List<int> trisBatang = new List<int>(jumlah * 18);
        List<int> trisDaun = new List<int>(jumlah * 24);

        for (int i = 0; i < jumlah; i++)
        {
            // Distribusi acak merata di ke-4 sisi luar (dari 3m sampai 285m di luar tepi Terrain)
            int sisi = rng.Next(0, 4);
            float tDist = (float)rng.NextDouble();
            float distOut = 3.0f + (tDist * tDist) * 285f;

            float wx, wz, tepiX, tepiZ;
            float along = (float)rng.NextDouble();
            switch (sisi)
            {
                case 0: // Utara
                    tepiX = Mathf.Lerp(_terrainMinX, _terrainMaxX, along);
                    tepiZ = _terrainMaxZ;
                    wx = Mathf.Lerp(_terrainMinX - distOut, _terrainMaxX + distOut, along);
                    wz = _terrainMaxZ + distOut;
                    break;
                case 1: // Timur
                    tepiX = _terrainMaxX;
                    tepiZ = Mathf.Lerp(_terrainMaxZ, _terrainMinZ, along);
                    wx = _terrainMaxX + distOut;
                    wz = Mathf.Lerp(_terrainMaxZ + distOut, _terrainMinZ - distOut, along);
                    break;
                case 2: // Selatan
                    tepiX = Mathf.Lerp(_terrainMaxX, _terrainMinX, along);
                    tepiZ = _terrainMinZ;
                    wx = Mathf.Lerp(_terrainMaxX + distOut, _terrainMinX - distOut, along);
                    wz = _terrainMinZ - distOut;
                    break;
                default: // Barat
                    tepiX = _terrainMinX;
                    tepiZ = Mathf.Lerp(_terrainMinZ, _terrainMaxZ, along);
                    wx = _terrainMinX - distOut;
                    wz = Mathf.Lerp(_terrainMinZ - distOut, _terrainMaxZ + distOut, along);
                    break;
            }

            float tinggiTepi = SampleTinggiTerrainTerkunci(tepiX, tepiZ);
            float tRadial = Mathf.Clamp01(distOut / Mathf.Max(1f, jarakBentanganLuar));
            float wy = EvaluasiTinggiLuar(wx, wz, tinggiTepi, distOut, tRadial);
            if (wy <= _permukaanAirY + 0.5f) continue;

            // Skala pohon lebih tinggi sedikit di kejauhan agar siluet hutan tampak rimbun & megah
            float skala = Mathf.Lerp(1.15f, 2.35f, (float)rng.NextDouble()) * Mathf.Lerp(1.0f, 1.55f, tDist);
            float yaw = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            TambahSatuPohonPinus(verts, trisBatang, trisDaun, new Vector3(wx, wy - 0.6f, wz), skala, yaw);
        }

        if (verts.Count == 0) return;

        Mesh mesh = new Mesh { name = "Mesh_EndlessForestCanopy" };
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.subMeshCount = 2;
        mesh.SetVertices(verts);
        mesh.SetTriangles(trisBatang, 0);
        mesh.SetTriangles(trisDaun, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        _meshRuntime.Add(mesh);

        GameObject forestObj = new GameObject("Visual_EndlessForestCanopy");
        forestObj.transform.SetParent(transform, false);
        MeshFilter mf = forestObj.AddComponent<MeshFilter>();
        MeshRenderer mr = forestObj.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh;
        mr.sharedMaterials = new[]
        {
            BuatMaterialPolos("Mat_EndlessTreeTrunk", new Color(0.24f, 0.16f, 0.10f, 1f), 0.05f),
            BuatMaterialPolos("Mat_EndlessTreeFoliage", new Color(0.12f, 0.25f, 0.13f, 1f), 0.10f)
        };
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private static void TambahSatuPohonPinus(
        List<Vector3> verts,
        List<int> trisBatang,
        List<int> trisDaun,
        Vector3 dasar,
        float skala,
        float yawRad)
    {
        float rBatang = 0.42f * skala;
        float hBatang = 3.6f * skala;
        float rDaunBawah = 2.6f * skala;
        float hDaunBawah = 9.5f * skala;
        float rDaunAtas = 1.95f * skala;
        float hDaunAtasMulai = 6.2f * skala;
        float hPuncak = 14.2f * skala;

        // Batang prisma segitiga (6 vertex -> sangat hemat)
        int b0 = verts.Count;
        for (int k = 0; k < 3; k++)
        {
            float a = yawRad + k * (Mathf.PI * 2f / 3f);
            float cx = Mathf.Cos(a) * rBatang;
            float cz = Mathf.Sin(a) * rBatang;
            verts.Add(dasar + new Vector3(cx, 0f, cz));
            verts.Add(dasar + new Vector3(cx * 0.7f, hBatang, cz * 0.7f));
        }
        for (int k = 0; k < 3; k++)
        {
            int n = (k + 1) % 3;
            int i0 = b0 + k * 2;
            int i1 = b0 + k * 2 + 1;
            int j0 = b0 + n * 2;
            int j1 = b0 + n * 2 + 1;
            trisBatang.Add(i0); trisBatang.Add(i1); trisBatang.Add(j1);
            trisBatang.Add(i0); trisBatang.Add(j1); trisBatang.Add(j0);
        }

        // Mahkota daun tingkat 1 (limas segi-4)
        TambahLimasDaun(verts, trisDaun, dasar + Vector3.up * (hBatang * 0.85f), rDaunBawah, hDaunBawah - hBatang * 0.85f, yawRad);
        // Mahkota daun tingkat 2 (limas segi-4 diputar 45 derajat)
        TambahLimasDaun(verts, trisDaun, dasar + Vector3.up * hDaunAtasMulai, rDaunAtas, hPuncak - hDaunAtasMulai, yawRad + 0.785f);
    }

    private static void TambahLimasDaun(List<Vector3> verts, List<int> tris, Vector3 alas, float radius, float tinggi, float yawRad)
    {
        int start = verts.Count;
        for (int k = 0; k < 4; k++)
        {
            float a = yawRad + k * (Mathf.PI * 0.5f);
            verts.Add(alas + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
        int tip = verts.Count;
        verts.Add(alas + Vector3.up * tinggi);

        for (int k = 0; k < 4; k++)
        {
            int n = (k + 1) % 4;
            tris.Add(start + k);
            tris.Add(tip);
            tris.Add(start + n);
        }
    }

    // =========================================================================
    // UTILITAS TERRAIN, AIR, KAMERA, & MATERIAL
    // =========================================================================

    private void HitungBatasTerrain()
    {
        _terrainMinX = float.MaxValue;
        _terrainMaxX = float.MinValue;
        _terrainMinZ = float.MaxValue;
        _terrainMaxZ = float.MinValue;

        for (int i = 0; i < _daftarTerrain.Length; i++)
        {
            Terrain t = _daftarTerrain[i];
            if (t == null || t.terrainData == null) continue;
            Vector3 p = t.transform.position;
            Vector3 s = t.terrainData.size;
            if (p.x < _terrainMinX) _terrainMinX = p.x;
            if (p.x + s.x > _terrainMaxX) _terrainMaxX = p.x + s.x;
            if (p.z < _terrainMinZ) _terrainMinZ = p.z;
            if (p.z + s.z > _terrainMaxZ) _terrainMaxZ = p.z + s.z;
        }
    }

    private void DeteksiTinggiAir()
    {
        GameObject river = GameObject.Find("RiverWater");
        if (river != null)
        {
            Collider col = river.GetComponent<Collider>();
            _permukaanAirY = col != null ? col.bounds.max.y : river.transform.position.y;
        }
    }

    private static void PastikanFarClipKameraMemadai()
    {
        Camera[] cams = FindObjectsByType<Camera>(FindObjectsInactive.Include);
        for (int i = 0; i < cams.Length; i++)
        {
            if (cams[i] != null && cams[i].farClipPlane < 1100f)
            {
                cams[i].farClipPlane = 1200f;
            }
        }
    }

    private float SampleTinggiTerrainTerkunci(float wx, float wz)
    {
        float cx = Mathf.Clamp(wx, _terrainMinX + 0.05f, _terrainMaxX - 0.05f);
        float cz = Mathf.Clamp(wz, _terrainMinZ + 0.05f, _terrainMaxZ - 0.05f);

        if (_daftarTerrain != null)
        {
            for (int i = 0; i < _daftarTerrain.Length; i++)
            {
                Terrain t = _daftarTerrain[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 p = t.transform.position;
                Vector3 s = t.terrainData.size;
                if (cx >= p.x && cx <= p.x + s.x && cz >= p.z && cz <= p.z + s.z)
                {
                    return t.SampleHeight(new Vector3(cx, 0f, cz)) + p.y;
                }
            }
        }

        return _permukaanAirY + 2f;
    }

    private Material BuatMaterialPolos(string nama, Color warna, float smoothness)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material m = new Material(sh) { name = nama };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", warna);
        if (m.HasProperty("_Color")) m.SetColor("_Color", warna);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        _matRuntime.Add(m);
        return m;
    }

    private Material BuatMaterialVertexColor(string nama, Color fallbackWarna, float smoothness)
    {
        // URP/Lit tetap merender mulus dengan cahaya & fog DayNightCycleSystem
        return BuatMaterialPolos(nama, fallbackWarna, smoothness);
    }
}
