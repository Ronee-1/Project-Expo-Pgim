using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor tool untuk men-spawn hutan pembatas (pohon dan batu) secara acak dan rapat
/// di zona selebar 20 meter sepanjang keempat tepi luar Terrain aktif,
/// serta mengelompokkan seluruh objek di dalam parent GameObject "Border_Forest".
/// Menu: Tools/Generate Border Forest
/// </summary>
public static class GenerateBorderForest
{
    private const string NamaParentBorder = "Border_Forest";
    private const float LebarZonaBorder = 20f;
    private const float MarginTepiLuar = 0.65f;
    private const float LebarSabukLuarRapat = 5.0f;

    // Pengaturan kerapatan (acak & rapat tanpa tumpang-tindih batang)
    private const float UkuranSelPohonSabukLuar = 2.75f;
    private const float UkuranSelPohonSabukDalam = 3.65f;
    private const float JarakMinAntarPohonLuar = 1.95f;
    private const float JarakMinAntarPohonDalam = 2.65f;

    private const float UkuranSelBatu = 4.6f;
    private const float JarakMinBatuKePohon = 1.40f;
    private const float JarakMinAntarBatu = 1.75f;

    private const float MaksKemiringanPohonDerajat = 46f;
    private const float MaksKemiringanBatuDerajat = 68f;
    private const int BatasMaksObjek = 7500;

    // Daftar jalur prefab pohon URP hijau yang tersedia di proyek
    private static readonly string[] JalurUtamaPrefabPohon =
    {
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Trees/Spruce/Spruce_008.prefab",
        "Assets/Happy Little Trees - Free nature pack by Nebula/Oak/Oak.prefab",
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Trees/Ash/Ash.prefab",
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Trees/Birch/Birch.prefab",
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Trees/Poplar/Poplar.prefab",
        "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Pine_Tree_03_green.prefab",
        "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Trees/PT_Fruit_Tree_01_green.prefab"
    };

    // Daftar jalur prefab batu URP yang tersedia di proyek
    private static readonly string[] JalurUtamaPrefabBatu =
    {
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Rocks/Rock.prefab",
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Rocks/Rock_002.prefab",
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Rocks/Rock_004.prefab",
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Rocks/Rock_005.prefab",
        "Assets/Happy Little Trees - Free nature pack by Nebula/Prefabs/Rocks/Rock_013.prefab",
        "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Generic_Rock_01.prefab",
        "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_Menhir_Rock_02.prefab",
        "Assets/Polytope Studio/Lowpoly_Environments/Prefabs/Rocks/PT_River_Rock_Pile_02.prefab"
    };

    private struct InfoPrefab
    {
        public GameObject Prefab;
        public Vector3 DefaultLocalScale;
        public Bounds ScaledBounds;
        public Bounds LocalBounds;
        public bool SudahPunyaCollider;
    }

    private struct ZonaStripTepi
    {
        public string NamaSisi;
        public float MinX;
        public float MaxX;
        public float MinZ;
        public float MaxZ;
    }

    private struct TitikSpawn
    {
        public float X;
        public float Z;
        public float Radius;
        public bool AdalahPohon;
    }

    private sealed class SpatialHash2D
    {
        private readonly float _ukuranSel;
        private readonly Dictionary<long, List<TitikSpawn>> _grid = new Dictionary<long, List<TitikSpawn>>();

        public SpatialHash2D(float ukuranSel)
        {
            _ukuranSel = Mathf.Max(1f, ukuranSel);
        }

        public bool CekJarakAman(float x, float z, bool calonPohon, float jarakMinKePohon, float jarakMinKeBatu)
        {
            float jangkauanCek = Mathf.Max(jarakMinKePohon, jarakMinKeBatu);
            int minCx = Mathf.FloorToInt((x - jangkauanCek) / _ukuranSel);
            int maxCx = Mathf.FloorToInt((x + jangkauanCek) / _ukuranSel);
            int minCz = Mathf.FloorToInt((z - jangkauanCek) / _ukuranSel);
            int maxCz = Mathf.FloorToInt((z + jangkauanCek) / _ukuranSel);

            float minKePohonSq = jarakMinKePohon * jarakMinKePohon;
            float minKeBatuSq = jarakMinKeBatu * jarakMinKeBatu;

            for (int cx = minCx; cx <= maxCx; cx++)
            {
                for (int cz = minCz; cz <= maxCz; cz++)
                {
                    if (!_grid.TryGetValue(BuatKunciSel(cx, cz), out List<TitikSpawn> daftar))
                    {
                        continue;
                    }

                    for (int i = 0; i < daftar.Count; i++)
                    {
                        TitikSpawn t = daftar[i];
                        float dx = x - t.X;
                        float dz = z - t.Z;
                        float distSq = dx * dx + dz * dz;

                        float batasSq = t.AdalahPohon ? minKePohonSq : minKeBatuSq;
                        if (!calonPohon && t.AdalahPohon)
                        {
                            float batasGabungan = Mathf.Max(jarakMinKePohon, t.Radius + 0.55f);
                            batasSq = batasGabungan * batasGabungan;
                        }

                        if (distSq < batasSq)
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        public void Tambah(float x, float z, float radius, bool adalahPohon)
        {
            int cx = Mathf.FloorToInt(x / _ukuranSel);
            int cz = Mathf.FloorToInt(z / _ukuranSel);
            long kunci = BuatKunciSel(cx, cz);

            if (!_grid.TryGetValue(kunci, out List<TitikSpawn> daftar))
            {
                daftar = new List<TitikSpawn>(4);
                _grid[kunci] = daftar;
            }

            daftar.Add(new TitikSpawn
            {
                X = x,
                Z = z,
                Radius = radius,
                AdalahPohon = adalahPohon
            });
        }

        private static long BuatKunciSel(int cx, int cz)
        {
            return ((long)cx << 32) ^ (uint)cz;
        }
    }

    [MenuItem("Tools/Generate Border Forest")]
    public static void Generate()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(
                "Tidak Dapat Dijalankan Saat Play Mode",
                "Silakan hentikan Play Mode terlebih dahulu sebelum menjalankan Tools/Generate Border Forest.",
                "OK"
            );
            return;
        }

        // 1. Baca Terrain.activeTerrain beserta ukurannya
        Terrain activeTerrain = Terrain.activeTerrain;
        if (activeTerrain == null)
        {
            activeTerrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();
        }

        if (activeTerrain == null || activeTerrain.terrainData == null)
        {
            EditorUtility.DisplayDialog(
                "Terrain Tidak Ditemukan",
                "Terrain.activeTerrain tidak ditemukan di scene aktif. Pastikan terdapat objek Terrain aktif dengan TerrainData.",
                "OK"
            );
            return;
        }

        Vector3 activeTerrainPos = activeTerrain.transform.position;
        Vector3 activeTerrainSize = activeTerrain.terrainData.size;

        // Hitung batas tepi luar Terrain mulai dari Terrain.activeTerrain,
        // serta cakupan neighbor Terrain aktif di grup/scene yang sama jika menggunakan multi-tile Terrain.
        List<Terrain> daftarTerrain = KumpulkanTerrainTerkait(activeTerrain);
        float terrainMinX = activeTerrainPos.x;
        float terrainMaxX = activeTerrainPos.x + activeTerrainSize.x;
        float terrainMinZ = activeTerrainPos.z;
        float terrainMaxZ = activeTerrainPos.z + activeTerrainSize.z;

        for (int i = 0; i < daftarTerrain.Count; i++)
        {
            Terrain t = daftarTerrain[i];
            Vector3 p = t.transform.position;
            Vector3 s = t.terrainData.size;
            if (p.x < terrainMinX) terrainMinX = p.x;
            if (p.x + s.x > terrainMaxX) terrainMaxX = p.x + s.x;
            if (p.z < terrainMinZ) terrainMinZ = p.z;
            if (p.z + s.z > terrainMaxZ) terrainMaxZ = p.z + s.z;
        }

        float totalLebarX = terrainMaxX - terrainMinX;
        float totalPanjangZ = terrainMaxZ - terrainMinZ;
        if (totalLebarX <= MarginTepiLuar * 2f || totalPanjangZ <= MarginTepiLuar * 2f)
        {
            EditorUtility.DisplayDialog(
                "Ukuran Terrain Terlalu Kecil",
                $"Ukuran Terrain ({totalLebarX:F1}m x {totalPanjangZ:F1}m) terlalu kecil untuk dibuatkan zona border.",
                "OK"
            );
            return;
        }

        // 2. Muat prefab pohon & batu yang kompatibel dengan URP
        List<InfoPrefab> daftarPohon = MuatDaftarPrefabPohon(activeTerrain.terrainData);
        List<InfoPrefab> daftarBatu = MuatDaftarPrefabBatu();

        if (daftarPohon.Count == 0 && daftarBatu.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "Prefab Pohon & Batu Tidak Ditemukan",
                "Tidak ditemukan prefab pohon maupun batu di dalam folder Assets.",
                "OK"
            );
            return;
        }

        // Deteksi permukaan air sungai/danau di scene agar pohon tidak tumbuh mengapung di tengah air dalam
        bool adaPermukaanAir = CobaAmbilTinggiPermukaanAir(activeTerrain.gameObject.scene, out float tinggiAir);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Generate Border Forest");
        int undoGroup = Undo.GetCurrentGroup();

        // Bersihkan Border_Forest lama jika sudah ada agar tidak menumpuk ganda saat menu diklik ulang
        HapusBorderLamaJikaAda(activeTerrain.gameObject.scene);

        // 3. Buat parent GameObject bernama Border_Forest
        GameObject borderParent = new GameObject(NamaParentBorder);
        if (borderParent.scene != activeTerrain.gameObject.scene && activeTerrain.gameObject.scene.IsValid())
        {
            SceneManager.MoveGameObjectToScene(borderParent, activeTerrain.gameObject.scene);
        }
        borderParent.transform.position = Vector3.zero;
        borderParent.transform.rotation = Quaternion.identity;
        borderParent.transform.localScale = Vector3.one;

        // Susun keempat zona tepi luar selebar 20 meter tanpa duplikasi di keempat sudut
        float lebarZonaX = Mathf.Min(LebarZonaBorder, totalLebarX * 0.5f);
        float lebarZonaZ = Mathf.Min(LebarZonaBorder, totalPanjangZ * 0.5f);
        List<ZonaStripTepi> keempatSisi = BuatKeempatZonaTepi(
            terrainMinX,
            terrainMaxX,
            terrainMinZ,
            terrainMaxZ,
            lebarZonaX,
            lebarZonaZ
        );

        System.Random rng = new System.Random(
            Guid.NewGuid().GetHashCode() ^ Environment.TickCount ^ (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF)
        );
        SpatialHash2D spatialHash = new SpatialHash2D(4.0f);

        int jumlahPohonSpawn = 0;
        int jumlahBatuSpawn = 0;

        // Sinkronkan transform fisika di Edit Mode agar deteksi rintangan bangunan/Player akurat
        Physics.SyncTransforms();

        try
        {
            // Pass 1: Spawn pohon secara acak dan rapat di sepanjang keempat tepi luar (zona 20 meter)
            if (daftarPohon.Count > 0)
            {
                for (int s = 0; s < keempatSisi.Count; s++)
                {
                    ZonaStripTepi strip = keempatSisi[s];
                    EditorUtility.DisplayProgressBar(
                        "Generate Border Forest",
                        $"Men-spawn pohon rapat di tepi {strip.NamaSisi}...",
                        (float)s / (keempatSisi.Count * 2f)
                    );

                    SpawnPohonPadaStrip(
                        rng,
                        strip,
                        daftarTerrain,
                        activeTerrain,
                        terrainMinX,
                        terrainMaxX,
                        terrainMinZ,
                        terrainMaxZ,
                        adaPermukaanAir,
                        tinggiAir,
                        daftarPohon,
                        daftarBatu,
                        borderParent.transform,
                        spatialHash,
                        ref jumlahPohonSpawn,
                        ref jumlahBatuSpawn
                    );
                }
            }

            // Pass 2: Spawn batu alam & boulder secara acak dan rapat di sela-sela pepohonan sepanjang zona 20 meter
            if (daftarBatu.Count > 0)
            {
                for (int s = 0; s < keempatSisi.Count; s++)
                {
                    ZonaStripTepi strip = keempatSisi[s];
                    EditorUtility.DisplayProgressBar(
                        "Generate Border Forest",
                        $"Men-spawn batu alam di tepi {strip.NamaSisi}...",
                        0.5f + (float)s / (keempatSisi.Count * 2f)
                    );

                    SpawnBatuPadaStrip(
                        rng,
                        strip,
                        daftarTerrain,
                        activeTerrain,
                        terrainMinX,
                        terrainMaxX,
                        terrainMinZ,
                        terrainMaxZ,
                        adaPermukaanAir,
                        tinggiAir,
                        daftarBatu,
                        borderParent.transform,
                        spatialHash,
                        ref jumlahPohonSpawn,
                        ref jumlahBatuSpawn
                    );
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        Undo.RegisterCreatedObjectUndo(borderParent, "Generate Border Forest");
        Undo.CollapseUndoOperations(undoGroup);

        if (activeTerrain.gameObject.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(activeTerrain.gameObject.scene);
        }

        Selection.activeGameObject = borderParent;
        EditorGUIUtility.PingObject(borderParent);

        Debug.Log(
            $"[GenerateBorderForest] Selesai! Ukuran Terrain.activeTerrain: {activeTerrainSize.x:F0}m x {activeTerrainSize.z:F0}m " +
            $"(Area tepi luar: [{terrainMinX:F0}..{terrainMaxX:F0}] x [{terrainMinZ:F0}..{terrainMaxZ:F0}], lebar zona {LebarZonaBorder:F0}m). " +
            $"Berhasil men-spawn {jumlahPohonSpawn} pohon dan {jumlahBatuSpawn} batu di dalam '{NamaParentBorder}'."
        );
    }

    private static List<ZonaStripTepi> BuatKeempatZonaTepi(
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        float lebarZonaX,
        float lebarZonaZ)
    {
        List<ZonaStripTepi> daftar = new List<ZonaStripTepi>(4);

        float xAwalPenuh = minX + MarginTepiLuar;
        float xAkhirPenuh = maxX - MarginTepiLuar;
        float zAwalPenuh = minZ + MarginTepiLuar;
        float zAkhirPenuh = maxZ - MarginTepiLuar;

        // 1. Tepi Utara (+Z): membentang penuh sepanjang X termasuk dua sudut utara
        float utaraMinZ = Mathf.Max(zAwalPenuh, maxZ - lebarZonaZ);
        if (xAkhirPenuh > xAwalPenuh && zAkhirPenuh > utaraMinZ)
        {
            daftar.Add(new ZonaStripTepi
            {
                NamaSisi = "Utara (+Z)",
                MinX = xAwalPenuh,
                MaxX = xAkhirPenuh,
                MinZ = utaraMinZ,
                MaxZ = zAkhirPenuh
            });
        }

        // 2. Tepi Selatan (-Z): membentang penuh sepanjang X termasuk dua sudut selatan
        float selatanMaxZ = Mathf.Min(zAkhirPenuh, minZ + lebarZonaZ);
        if (xAkhirPenuh > xAwalPenuh && selatanMaxZ > zAwalPenuh)
        {
            daftar.Add(new ZonaStripTepi
            {
                NamaSisi = "Selatan (-Z)",
                MinX = xAwalPenuh,
                MaxX = xAkhirPenuh,
                MinZ = zAwalPenuh,
                MaxZ = selatanMaxZ
            });
        }

        // 3. Tepi Barat (-X) & 4. Tepi Timur (+X): di antara batas dalam Selatan dan Utara agar sudut tidak menumpuk 2x
        float zTengahMin = selatanMaxZ;
        float zTengahMax = utaraMinZ;
        if (zTengahMax > zTengahMin)
        {
            float baratMaxX = Mathf.Min(xAkhirPenuh, minX + lebarZonaX);
            if (baratMaxX > xAwalPenuh)
            {
                daftar.Add(new ZonaStripTepi
                {
                    NamaSisi = "Barat (-X)",
                    MinX = xAwalPenuh,
                    MaxX = baratMaxX,
                    MinZ = zTengahMin,
                    MaxZ = zTengahMax
                });
            }

            float timurMinX = Mathf.Max(xAwalPenuh, maxX - lebarZonaX);
            if (xAkhirPenuh > timurMinX)
            {
                daftar.Add(new ZonaStripTepi
                {
                    NamaSisi = "Timur (+X)",
                    MinX = timurMinX,
                    MaxX = xAkhirPenuh,
                    MinZ = zTengahMin,
                    MaxZ = zTengahMax
                });
            }
        }

        return daftar;
    }

    private static void SpawnPohonPadaStrip(
        System.Random rng,
        ZonaStripTepi strip,
        List<Terrain> daftarTerrain,
        Terrain fallbackTerrain,
        float outerMinX,
        float outerMaxX,
        float outerMinZ,
        float outerMaxZ,
        bool adaAir,
        float tinggiAir,
        List<InfoPrefab> daftarPohon,
        List<InfoPrefab> daftarBatu,
        Transform parent,
        SpatialHash2D spatialHash,
        ref int jumlahPohon,
        ref int jumlahBatu)
    {
        float langkahDasar = UkuranSelPohonSabukLuar;
        for (float gx = strip.MinX; gx < strip.MaxX; gx += langkahDasar)
        {
            float selMaxX = Mathf.Min(gx + langkahDasar, strip.MaxX);
            for (float gz = strip.MinZ; gz < strip.MaxZ; gz += langkahDasar)
            {
                if (jumlahPohon + jumlahBatu >= BatasMaksObjek)
                {
                    return;
                }

                float selMaxZ = Mathf.Min(gz + langkahDasar, strip.MaxZ);
                float wx = NextFloat(rng, gx, selMaxX);
                float wz = NextFloat(rng, gz, selMaxZ);

                float jarakKeTepiLuar = HitungJarakKeTepiTerdekat(wx, wz, outerMinX, outerMaxX, outerMinZ, outerMaxZ);
                bool diSabukLuar = jarakKeTepiLuar <= LebarSabukLuarRapat;

                // Di sabuk dalam (5m - 20m), sesuaikan kepadatan dengan rasio luas sel sabuk dalam agar alami & tetap sangat rapat
                if (!diSabukLuar)
                {
                    float peluangSabukDalam = (UkuranSelPohonSabukLuar * UkuranSelPohonSabukLuar) /
                                              (UkuranSelPohonSabukDalam * UkuranSelPohonSabukDalam);
                    if (NextFloat(rng, 0f, 1f) > peluangSabukDalam)
                    {
                        continue;
                    }
                }

                BacaSampelTerrain(daftarTerrain, fallbackTerrain, wx, wz, out float wy, out float kemiringan, out Vector3 normalTanah);

                // Jika titik berada di sungai/air atau tebing curam, ganti dengan boulder tepian sungai/tebing bila memungkinkan
                bool terendamAir = adaAir && wy < tinggiAir + 0.05f;
                bool terlaluCuramUntukPohon = kemiringan > MaksKemiringanPohonDerajat;

                if (terendamAir || terlaluCuramUntukPohon)
                {
                    if (daftarBatu.Count > 0 &&
                        kemiringan <= MaksKemiringanBatuDerajat &&
                        (!adaAir || wy >= tinggiAir - 1.15f) &&
                        NextFloat(rng, 0f, 1f) < 0.65f)
                    {
                        if (CobaSpawnSatuBatu(
                            rng,
                            wx,
                            wy,
                            wz,
                            kemiringan,
                            normalTanah,
                            daftarBatu,
                            parent,
                            spatialHash,
                            true))
                        {
                            jumlahBatu++;
                        }
                    }
                    continue;
                }

                float jarakMinPohon = diSabukLuar ? JarakMinAntarPohonLuar : JarakMinAntarPohonDalam;
                if (!spatialHash.CekJarakAman(wx, wz, true, jarakMinPohon, JarakMinBatuKePohon))
                {
                    continue;
                }

                Vector3 titikCek = new Vector3(wx, wy, wz);
                if (AdaRintanganObjekScene(titikCek, 1.85f, parent))
                {
                    continue;
                }

                InfoPrefab infoPohon = daftarPohon[rng.Next(0, daftarPohon.Count)];

                // Variasi tinggi pohon alami: lebih menjulang di sisi terluar, sedikit bervariasi di tepi dalam zona 20m
                float tKedalaman = Mathf.Clamp01(jarakKeTepiLuar / LebarZonaBorder);
                float tinggiTargetMin = Mathf.Lerp(11.5f, 9.0f, tKedalaman);
                float tinggiTargetMax = Mathf.Lerp(18.0f, 15.0f, tKedalaman);
                float tinggiTarget = NextFloat(rng, tinggiTargetMin, tinggiTargetMax);

                float tinggiAsli = Mathf.Max(0.5f, infoPohon.ScaledBounds.size.y);
                float faktorSkala = Mathf.Clamp(tinggiTarget / tinggiAsli, 0.55f, 3.4f);
                float variasiLebar = NextFloat(rng, 0.92f, 1.08f);
                Vector3 skalaAkhir = new Vector3(
                    infoPohon.DefaultLocalScale.x * faktorSkala * variasiLebar,
                    infoPohon.DefaultLocalScale.y * faktorSkala,
                    infoPohon.DefaultLocalScale.z * faktorSkala * variasiLebar
                );

                // Rotasi acak 360 derajat + sedikit condong organik mengikuti kontur tanah tanpa miring berlebihan
                Quaternion condongTanah = Quaternion.FromToRotation(
                    Vector3.up,
                    Vector3.Slerp(Vector3.up, normalTanah, 0.14f)
                );
                Quaternion goyangOrganik = Quaternion.Euler(
                    NextFloat(rng, -3.2f, 3.2f),
                    NextFloat(rng, 0f, 360f),
                    NextFloat(rng, -3.2f, 3.2f)
                );
                Quaternion rotasiAkhir = condongTanah * goyangOrganik;

                // Tanam sedikit pangkal akar ke dalam tanah agar tidak melayang di lereng miring
                float radiusBatangPerkiraan = Mathf.Clamp(
                    Mathf.Min(infoPohon.ScaledBounds.size.x, infoPohon.ScaledBounds.size.z) * faktorSkala * 0.14f,
                    0.3f,
                    0.85f
                );
                float tanamLereng = Mathf.Tan(kemiringan * Mathf.Deg2Rad) * radiusBatangPerkiraan * 0.85f;
                float offsetDasarMesh = -infoPohon.ScaledBounds.min.y * faktorSkala;
                float posisiY = wy + offsetDasarMesh - (0.08f + tanamLereng);

                GameObject pohonInstance = InstansiasiPrefabKeParent(infoPohon.Prefab, parent);
                pohonInstance.transform.position = new Vector3(wx, posisiY, wz);
                pohonInstance.transform.rotation = rotasiAkhir;
                pohonInstance.transform.localScale = skalaAkhir;

                if (!infoPohon.SudahPunyaCollider)
                {
                    PasangColliderBatangPohon(pohonInstance, infoPohon.LocalBounds);
                }

                spatialHash.Tambah(wx, wz, radiusBatangPerkiraan, true);
                jumlahPohon++;
            }
        }
    }

    private static void SpawnBatuPadaStrip(
        System.Random rng,
        ZonaStripTepi strip,
        List<Terrain> daftarTerrain,
        Terrain fallbackTerrain,
        float outerMinX,
        float outerMaxX,
        float outerMinZ,
        float outerMaxZ,
        bool adaAir,
        float tinggiAir,
        List<InfoPrefab> daftarBatu,
        Transform parent,
        SpatialHash2D spatialHash,
        ref int jumlahPohon,
        ref int jumlahBatu)
    {
        for (float gx = strip.MinX; gx < strip.MaxX; gx += UkuranSelBatu)
        {
            float selMaxX = Mathf.Min(gx + UkuranSelBatu, strip.MaxX);
            for (float gz = strip.MinZ; gz < strip.MaxZ; gz += UkuranSelBatu)
            {
                if (jumlahPohon + jumlahBatu >= BatasMaksObjek)
                {
                    return;
                }

                float selMaxZ = Mathf.Min(gz + UkuranSelBatu, strip.MaxZ);
                float wx = NextFloat(rng, gx, selMaxX);
                float wz = NextFloat(rng, gz, selMaxZ);

                float jarakKeTepiLuar = HitungJarakKeTepiTerdekat(wx, wz, outerMinX, outerMaxX, outerMinZ, outerMaxZ);
                bool batuBesarTepi = jarakKeTepiLuar <= LebarSabukLuarRapat || NextFloat(rng, 0f, 1f) < 0.35f;

                BacaSampelTerrain(daftarTerrain, fallbackTerrain, wx, wz, out float wy, out float kemiringan, out Vector3 normalTanah);

                if (kemiringan > MaksKemiringanBatuDerajat)
                {
                    continue;
                }

                // Jangan letakkan batu kecil tenggelam jauh di dasar sungai yang terlalu dalam
                if (adaAir && wy < tinggiAir - 1.2f)
                {
                    continue;
                }

                if (CobaSpawnSatuBatu(
                    rng,
                    wx,
                    wy,
                    wz,
                    kemiringan,
                    normalTanah,
                    daftarBatu,
                    parent,
                    spatialHash,
                    batuBesarTepi))
                {
                    jumlahBatu++;
                }
            }
        }
    }

    private static bool CobaSpawnSatuBatu(
        System.Random rng,
        float wx,
        float wy,
        float wz,
        float kemiringan,
        Vector3 normalTanah,
        List<InfoPrefab> daftarBatu,
        Transform parent,
        SpatialHash2D spatialHash,
        bool ukuranBesar)
    {
        if (!spatialHash.CekJarakAman(wx, wz, false, JarakMinBatuKePohon, JarakMinAntarBatu))
        {
            return false;
        }

        Vector3 titikCek = new Vector3(wx, wy, wz);
        if (AdaRintanganObjekScene(titikCek, 1.35f, parent))
        {
            return false;
        }

        InfoPrefab infoBatu = daftarBatu[rng.Next(0, daftarBatu.Count)];

        float diameterAsli = Mathf.Max(
            0.35f,
            Mathf.Max(infoBatu.ScaledBounds.size.x, infoBatu.ScaledBounds.size.z)
        );
        float diameterTarget = ukuranBesar
            ? NextFloat(rng, 2.2f, 4.1f)
            : NextFloat(rng, 1.25f, 2.35f);

        float faktorSkala = Mathf.Clamp(diameterTarget / diameterAsli, 0.35f, 4.5f);
        float skalaX = faktorSkala * NextFloat(rng, 0.86f, 1.16f);
        float skalaY = faktorSkala * NextFloat(rng, 0.78f, 1.12f);
        float skalaZ = faktorSkala * NextFloat(rng, 0.86f, 1.16f);

        Vector3 skalaAkhir = new Vector3(
            infoBatu.DefaultLocalScale.x * skalaX,
            infoBatu.DefaultLocalScale.y * skalaY,
            infoBatu.DefaultLocalScale.z * skalaZ
        );

        // Selaraskan batu mengikuti kemiringan permukaan tanah ditambah rotasi acak organik
        Quaternion ikutiLereng = Quaternion.FromToRotation(
            Vector3.up,
            Vector3.Slerp(Vector3.up, normalTanah, 0.55f)
        );
        Quaternion putarAcak = Quaternion.Euler(
            NextFloat(rng, -9f, 9f),
            NextFloat(rng, 0f, 360f),
            NextFloat(rng, -9f, 9f)
        );
        Quaternion rotasiAkhir = ikutiLereng * putarAcak;

        float tinggiDuniaBatu = Mathf.Max(0.4f, infoBatu.ScaledBounds.size.y * skalaY);
        float radiusDuniaBatu = diameterTarget * 0.5f;
        float tanamBatu = tinggiDuniaBatu * 0.20f + Mathf.Tan(kemiringan * Mathf.Deg2Rad) * radiusDuniaBatu * 0.55f;
        float offsetDasarMesh = -infoBatu.ScaledBounds.min.y * skalaY;
        float posisiY = wy + offsetDasarMesh - tanamBatu;

        GameObject batuInstance = InstansiasiPrefabKeParent(infoBatu.Prefab, parent);
        batuInstance.transform.position = new Vector3(wx, posisiY, wz);
        batuInstance.transform.rotation = rotasiAkhir;
        batuInstance.transform.localScale = skalaAkhir;

        if (!infoBatu.SudahPunyaCollider)
        {
            PasangColliderBatu(batuInstance, infoBatu.LocalBounds);
        }

        spatialHash.Tambah(wx, wz, radiusDuniaBatu * 0.75f, false);
        return true;
    }

    private static GameObject InstansiasiPrefabKeParent(GameObject prefab, Transform parent)
    {
        if (PrefabUtility.IsPartOfPrefabAsset(prefab))
        {
            GameObject hasilPrefab = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (hasilPrefab != null)
            {
                return hasilPrefab;
            }
        }

        GameObject salinan = UnityEngine.Object.Instantiate(prefab, parent);
        salinan.name = prefab.name;
        return salinan;
    }

    private static void PasangColliderBatangPohon(GameObject pohonObj, Bounds localBounds)
    {
        CapsuleCollider col = pohonObj.AddComponent<CapsuleCollider>();
        float lebarMin = Mathf.Max(0.4f, Mathf.Min(localBounds.size.x, localBounds.size.z));
        float tinggiMesh = Mathf.Max(1.0f, localBounds.size.y);

        float radiusBatang = Mathf.Clamp(lebarMin * 0.13f, 0.14f, 0.55f);
        float tinggiBatang = Mathf.Max(tinggiMesh * 0.55f, radiusBatang * 2.2f);

        col.direction = 1; // Y-Axis
        col.radius = radiusBatang;
        col.height = tinggiBatang;
        col.center = new Vector3(
            localBounds.center.x,
            localBounds.min.y + tinggiBatang * 0.5f,
            localBounds.center.z
        );
    }

    private static void PasangColliderBatu(GameObject batuObj, Bounds localBounds)
    {
        BoxCollider box = batuObj.AddComponent<BoxCollider>();
        Vector3 ukuranAman = new Vector3(
            Mathf.Max(0.05f, localBounds.size.x * 0.86f),
            Mathf.Max(0.05f, localBounds.size.y * 0.86f),
            Mathf.Max(0.05f, localBounds.size.z * 0.86f)
        );
        box.center = localBounds.center;
        box.size = ukuranAman;
    }

    private static List<Terrain> KumpulkanTerrainTerkait(Terrain activeTerrain)
    {
        List<Terrain> hasil = new List<Terrain> { activeTerrain };
        Terrain[] semuaAktif = Terrain.activeTerrains;
        if (semuaAktif == null || semuaAktif.Length <= 1)
        {
            return hasil;
        }

        List<Terrain> kandidat = new List<Terrain>();
        for (int i = 0; i < semuaAktif.Length; i++)
        {
            Terrain t = semuaAktif[i];
            if (t == null || t == activeTerrain || t.terrainData == null)
            {
                continue;
            }

            if (t.gameObject.scene == activeTerrain.gameObject.scene &&
                t.groupingID == activeTerrain.groupingID)
            {
                kandidat.Add(t);
            }
        }

        // Gabungkan seluruh tile neighbor Terrain yang saling bersambung (contiguous) dengan Terrain.activeTerrain
        const float toleransiSambungan = 1.0f;
        bool adaTambahan = true;
        while (adaTambahan && kandidat.Count > 0)
        {
            adaTambahan = false;
            for (int i = kandidat.Count - 1; i >= 0; i--)
            {
                Terrain k = kandidat[i];
                Rect rectKandidat = new Rect(
                    k.transform.position.x - toleransiSambungan,
                    k.transform.position.z - toleransiSambungan,
                    k.terrainData.size.x + toleransiSambungan * 2f,
                    k.terrainData.size.z + toleransiSambungan * 2f
                );

                for (int h = 0; h < hasil.Count; h++)
                {
                    Terrain sudah = hasil[h];
                    Rect rectSudah = new Rect(
                        sudah.transform.position.x,
                        sudah.transform.position.z,
                        sudah.terrainData.size.x,
                        sudah.terrainData.size.z
                    );

                    if (rectKandidat.Overlaps(rectSudah))
                    {
                        hasil.Add(k);
                        kandidat.RemoveAt(i);
                        adaTambahan = true;
                        break;
                    }
                }
            }
        }

        return hasil;
    }

    private static void BacaSampelTerrain(
        List<Terrain> daftarTerrain,
        Terrain fallbackTerrain,
        float wx,
        float wz,
        out float worldY,
        out float kemiringanDerajat,
        out Vector3 normalTanah)
    {
        Terrain target = fallbackTerrain;
        for (int i = 0; i < daftarTerrain.Count; i++)
        {
            Terrain t = daftarTerrain[i];
            Vector3 p = t.transform.position;
            Vector3 s = t.terrainData.size;
            if (wx >= p.x && wx <= p.x + s.x && wz >= p.z && wz <= p.z + s.z)
            {
                target = t;
                break;
            }
        }

        TerrainData td = target.terrainData;
        Vector3 tPos = target.transform.position;
        Vector3 tSize = td.size;

        float normX = tSize.x > 0.001f ? Mathf.Clamp01((wx - tPos.x) / tSize.x) : 0.5f;
        float normZ = tSize.z > 0.001f ? Mathf.Clamp01((wz - tPos.z) / tSize.z) : 0.5f;

        worldY = target.SampleHeight(new Vector3(wx, 0f, wz)) + tPos.y;
        kemiringanDerajat = td.GetSteepness(normX, normZ);
        normalTanah = td.GetInterpolatedNormal(normX, normZ);
        if (normalTanah.sqrMagnitude < 0.001f)
        {
            normalTanah = Vector3.up;
        }
    }

    private static float HitungJarakKeTepiTerdekat(
        float wx,
        float wz,
        float minX,
        float maxX,
        float minZ,
        float maxZ)
    {
        float dKiri = wx - minX;
        float dKanan = maxX - wx;
        float dBawah = wz - minZ;
        float dAtas = maxZ - wz;
        return Mathf.Min(Mathf.Min(dKiri, dKanan), Mathf.Min(dBawah, dAtas));
    }

    private static bool CobaAmbilTinggiPermukaanAir(Scene scene, out float tinggiAir)
    {
        tinggiAir = 0f;
        if (!scene.IsValid())
        {
            return false;
        }

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform ditemukan = CariTransformBernama(roots[i].transform, "RiverWater");
            if (ditemukan != null && ditemukan.gameObject.activeInHierarchy)
            {
                tinggiAir = ditemukan.position.y;
                return true;
            }
        }

        return false;
    }

    private static Transform CariTransformBernama(Transform current, string targetName)
    {
        if (string.Equals(current.name, targetName, StringComparison.OrdinalIgnoreCase))
        {
            return current;
        }

        for (int i = 0; i < current.childCount; i++)
        {
            Transform hasil = CariTransformBernama(current.GetChild(i), targetName);
            if (hasil != null)
            {
                return hasil;
            }
        }

        return null;
    }

    private static bool AdaRintanganObjekScene(Vector3 posisiTanah, float radiusCek, Transform borderParent)
    {
        Collider[] hits = Physics.OverlapSphere(
            posisiTanah + Vector3.up * 1.6f,
            radiusCek,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            if (c == null || c is TerrainCollider)
            {
                continue;
            }

            Transform ct = c.transform;
            if (borderParent != null && ct.IsChildOf(borderParent))
            {
                continue;
            }

            string nama = c.gameObject.name;
            if (string.Equals(nama, "Ground", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(nama, "RiverWater", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static void HapusBorderLamaJikaAda(Scene targetScene)
    {
        if (!targetScene.IsValid())
        {
            return;
        }

        GameObject[] roots = targetScene.GetRootGameObjects();
        for (int i = roots.Length - 1; i >= 0; i--)
        {
            if (roots[i] != null && roots[i].name == NamaParentBorder)
            {
                Undo.DestroyObjectImmediate(roots[i]);
            }
        }
    }

    private static List<InfoPrefab> MuatDaftarPrefabPohon(TerrainData terrainData)
    {
        List<InfoPrefab> hasil = new List<InfoPrefab>();
        HashSet<GameObject> sudahMasuk = new HashSet<GameObject>();

        // 1. Prioritaskan prefab pohon hijau URP yang sudah diverifikasi di proyek
        for (int i = 0; i < JalurUtamaPrefabPohon.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(JalurUtamaPrefabPohon[i]);
            CobaTambahkanInfoPrefab(prefab, true, hasil, sudahMasuk);
        }

        if (hasil.Count > 0)
        {
            return hasil;
        }

        // 2. Fallback dari TreePrototypes pada TerrainData aktif
        if (terrainData != null && terrainData.treePrototypes != null)
        {
            TreePrototype[] prototypes = terrainData.treePrototypes;
            for (int i = 0; i < prototypes.Length; i++)
            {
                if (prototypes[i] != null)
                {
                    CobaTambahkanInfoPrefab(prototypes[i].prefab, true, hasil, sudahMasuk);
                }
            }
        }

        if (hasil.Count > 0)
        {
            return hasil;
        }

        // 3. Fallback pencarian otomatis seluruh prefab pohon URP di folder Assets
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!AdalahKandidatJalurPohon(path))
            {
                continue;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            CobaTambahkanInfoPrefab(prefab, true, hasil, sudahMasuk);
        }

        return hasil;
    }

    private static List<InfoPrefab> MuatDaftarPrefabBatu()
    {
        List<InfoPrefab> hasil = new List<InfoPrefab>();
        HashSet<GameObject> sudahMasuk = new HashSet<GameObject>();

        // 1. Prioritaskan prefab batu URP yang sudah diverifikasi di proyek
        for (int i = 0; i < JalurUtamaPrefabBatu.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(JalurUtamaPrefabBatu[i]);
            CobaTambahkanInfoPrefab(prefab, false, hasil, sudahMasuk);
        }

        if (hasil.Count > 0)
        {
            return hasil;
        }

        // 2. Fallback pencarian otomatis seluruh prefab batu URP di folder Assets
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (!AdalahKandidatJalurBatu(path))
            {
                continue;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            CobaTambahkanInfoPrefab(prefab, false, hasil, sudahMasuk);
        }

        return hasil;
    }

    private static bool AdalahKandidatJalurPohon(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        string lower = path.ToLowerInvariant();
        bool namaCocok =
            lower.Contains("tree") ||
            lower.Contains("spruce") ||
            lower.Contains("pine") ||
            lower.Contains("oak") ||
            lower.Contains("birch") ||
            lower.Contains("poplar") ||
            lower.Contains("/ash.prefab");

        if (!namaCocok)
        {
            return false;
        }

        // Hindari tunggul, batang potong, pohon mati/terbakar, semak kecil, atau prefab VFX
        return !lower.Contains("stump") &&
               !lower.Contains("dead") &&
               !lower.Contains("burned") &&
               !lower.Contains("_cut") &&
               !lower.Contains("_logs") &&
               !lower.Contains("clutter") &&
               !lower.Contains("bush") &&
               !lower.Contains("sapling") &&
               !lower.Contains("mudahterbakar") &&
               !lower.Contains("firetruck");
    }

    private static bool AdalahKandidatJalurBatu(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        string lower = path.ToLowerInvariant();
        bool namaCocok =
            lower.Contains("/rock") ||
            lower.Contains("_rock") ||
            lower.Contains("boulder") ||
            lower.Contains("stone");

        if (!namaCocok)
        {
            return false;
        }

        return !lower.Contains("split");
    }

    private static void CobaTambahkanInfoPrefab(
        GameObject prefab,
        bool adalahPohon,
        List<InfoPrefab> targetList,
        HashSet<GameObject> sudahMasuk)
    {
        if (prefab == null || sudahMasuk.Contains(prefab))
        {
            return;
        }

        // Jangan gunakan prefab pohon kebakaran yang memiliki ParticleSystem atau komponen FlammableTree
        if (adalahPohon)
        {
            if (prefab.GetComponentInChildren<ParticleSystem>(true) != null ||
                prefab.GetComponentInChildren<FlammableTree>(true) != null)
            {
                return;
            }
        }

        if (!PrefabMemilikiMaterialValid(prefab))
        {
            return;
        }

        if (!CobaHitungBoundsPrefab(prefab, out Bounds scaledBounds, out Bounds localBounds))
        {
            return;
        }

        sudahMasuk.Add(prefab);
        targetList.Add(new InfoPrefab
        {
            Prefab = prefab,
            DefaultLocalScale = prefab.transform.localScale,
            ScaledBounds = scaledBounds,
            LocalBounds = localBounds,
            SudahPunyaCollider = prefab.GetComponentInChildren<Collider>(false) != null
        });
    }

    private static bool PrefabMemilikiMaterialValid(GameObject prefab)
    {
        Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
        {
            return false;
        }

        bool adaMaterialValid = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = renderers[i].sharedMaterials;
            if (mats == null)
            {
                continue;
            }

            for (int m = 0; m < mats.Length; m++)
            {
                Material mat = mats[m];
                if (mat == null || mat.shader == null)
                {
                    return false;
                }

                string shaderName = mat.shader.name;
                // Tolak shader Built-in Standard / Error yang tampil pink magenta pada proyek URP
                if (shaderName == "Standard" ||
                    shaderName == "Standard (Specular setup)" ||
                    shaderName == "Hidden/InternalErrorShader")
                {
                    return false;
                }

                adaMaterialValid = true;
            }
        }

        return adaMaterialValid;
    }

    private static bool CobaHitungBoundsPrefab(GameObject prefab, out Bounds scaledBounds, out Bounds localBounds)
    {
        scaledBounds = default;
        localBounds = default;

        MeshFilter[] meshFilters = prefab.GetComponentsInChildren<MeshFilter>(false);
        if (meshFilters == null || meshFilters.Length == 0)
        {
            return false;
        }

        Transform root = prefab.transform;
        Matrix4x4 rootNoScaleInverse = Matrix4x4.TRS(root.position, root.rotation, Vector3.one).inverse;
        Matrix4x4 rootWorldToLocal = root.worldToLocalMatrix;

        bool adaTitik = false;
        for (int i = 0; i < meshFilters.Length; i++)
        {
            MeshFilter mf = meshFilters[i];
            if (mf == null || mf.sharedMesh == null)
            {
                continue;
            }

            Bounds mb = mf.sharedMesh.bounds;
            Vector3 min = mb.min;
            Vector3 max = mb.max;

            Matrix4x4 matKeScaledRoot = rootNoScaleInverse * mf.transform.localToWorldMatrix;
            Matrix4x4 matKeLocalRoot = rootWorldToLocal * mf.transform.localToWorldMatrix;

            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 v = new Vector3(
                    (corner & 1) == 0 ? min.x : max.x,
                    (corner & 2) == 0 ? min.y : max.y,
                    (corner & 4) == 0 ? min.z : max.z
                );

                Vector3 pScaled = matKeScaledRoot.MultiplyPoint3x4(v);
                Vector3 pLocal = matKeLocalRoot.MultiplyPoint3x4(v);

                if (!adaTitik)
                {
                    scaledBounds = new Bounds(pScaled, Vector3.zero);
                    localBounds = new Bounds(pLocal, Vector3.zero);
                    adaTitik = true;
                }
                else
                {
                    scaledBounds.Encapsulate(pScaled);
                    localBounds.Encapsulate(pLocal);
                }
            }
        }

        return adaTitik;
    }

    private static float NextFloat(System.Random rng, float min, float max)
    {
        if (max <= min)
        {
            return min;
        }

        return min + (float)rng.NextDouble() * (max - min);
    }
}
