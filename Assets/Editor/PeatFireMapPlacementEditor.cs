using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Menempatkan titik-titik Api Gambut (PeatFire) secara otomatis dan permanen di atas map Terrain
/// (di dalam parent GameObject "Area_ApiGambut_Map") lengkap dengan aset Mesh &amp; Material URP tersimpan,
/// sehingga Api Gambut langsung muncul baik di Scene View (Edit Mode) maupun saat Play Mode.
/// Menu manual: Tools/Generate Api Gambut di Map
/// </summary>
[InitializeOnLoad]
public static class PeatFireMapPlacementEditor
{
    private const string NamaContainerMap = "Area_ApiGambut_Map";
    private const string FolderMaterialUtama = "Assets/Materials";
    private const string FolderAsetGambut = "Assets/Materials/ApiGambut";
    private const float TinggiMinimumDaratan = 8.85f;
    private const float MaksKemiringanDerajat = 24f;

    private struct PaketAsetGambut
    {
        public Mesh meshPermukaanRetak;
        public Mesh meshLubangGalian;
        public Material matPermukaanTanah;
        public Material matCelahBara;
        public Material matTepiGalian;
        public Material matIntiBara;
        public Material matPartikelAsap;
        public Material matPartikelApi;
    }

    static PeatFireMapPlacementEditor()
    {
        EditorApplication.delayCall -= CekDanPasangOtomatisJikaBelumAda;
        EditorApplication.delayCall += CekDanPasangOtomatisJikaBelumAda;

        EditorApplication.playModeStateChanged -= SaatStatusPlayModeBerubah;
        EditorApplication.playModeStateChanged += SaatStatusPlayModeBerubah;
    }

    private static void SaatStatusPlayModeBerubah(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            EditorApplication.delayCall -= CekDanPasangOtomatisJikaBelumAda;
            EditorApplication.delayCall += CekDanPasangOtomatisJikaBelumAda;
        }
    }

    private static void CekDanPasangOtomatisJikaBelumAda()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
            return;

        // Hanya jalankan otomatis pada scene map utama yang memiliki Terrain & Player
        Terrain[] daftarTerrain = UnityEngine.Object.FindObjectsByType<Terrain>();
        if (daftarTerrain == null || daftarTerrain.Length == 0)
            return;

        GameObject playerObj = CariObjekPlayer();
        if (playerObj == null)
            return;

        PeatFire existingPeat = UnityEngine.Object.FindAnyObjectByType<PeatFire>(FindObjectsInactive.Include);
        GameObject mapContainer = GameObject.Find(NamaContainerMap);
        bool perluUpgradeTerangV2 = mapContainer != null &&
                                    mapContainer.transform.childCount > 0 &&
                                    mapContainer.transform.GetChild(0).Find("Percikan_ApiCelahGambut") == null;

        // Jika sudah ada PeatFire versi terbaru di scene, tidak perlu generate ulang
        if (existingPeat != null && !perluUpgradeTerangV2)
            return;

        string sessionKey = "PeatFireMap_AutoPlaced_v2_" + (string.IsNullOrEmpty(scene.path) ? scene.name : scene.path);
        if (SessionState.GetBool(sessionKey, false))
            return;

        SessionState.SetBool(sessionKey, true);
        BangunTitikApiGambutDiMap(false);
    }

    [MenuItem("Tools/Generate Api Gambut di Map")]
    public static void MenuGenerateApiGambutDiMap()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(
                "Hentikan Play Mode Terlebih Dahulu",
                "Silakan keluar dari Play Mode sebelum menjalankan Tools/Generate Api Gambut di Map agar objek tersimpan permanen di Scene.",
                "OK"
            );
            return;
        }

        BangunTitikApiGambutDiMap(true);
    }

    private static void BangunTitikApiGambutDiMap(bool tampilkanDialog)
    {
        Terrain[] daftarTerrain = Terrain.activeTerrains;
        if (daftarTerrain == null || daftarTerrain.Length == 0)
        {
            daftarTerrain = UnityEngine.Object.FindObjectsByType<Terrain>();
        }

        if (daftarTerrain == null || daftarTerrain.Length == 0)
        {
            if (tampilkanDialog)
            {
                EditorUtility.DisplayDialog("Terrain Tidak Ditemukan", "Tidak ditemukan Terrain aktif di scene saat ini.", "OK");
            }
            return;
        }

        Physics.SyncTransforms();
        PaketAsetGambut aset = SiapkanAsetPermanenURP();

        Scene activeScene = daftarTerrain[0].gameObject.scene;
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Generate Api Gambut di Map");
        int undoGroup = Undo.GetCurrentGroup();

        // Bersihkan container lama bila menu dijalankan ulang
        GameObject lama = GameObject.Find(NamaContainerMap);
        if (lama != null)
        {
            Undo.DestroyObjectImmediate(lama);
        }

        GameObject container = new GameObject(NamaContainerMap);
        if (activeScene.IsValid() && container.scene != activeScene)
        {
            SceneManager.MoveGameObjectToScene(container, activeScene);
        }
        Undo.RegisterCreatedObjectUndo(container, "Buat Area_ApiGambut_Map");

        GameObject playerObj = CariObjekPlayer();
        Vector3 posPlayer = playerObj != null ? playerObj.transform.position : new Vector3(-210.7f, 21.9f, 214.5f);
        Vector3 fwdPlayer = playerObj != null ? playerObj.transform.forward : new Vector3(0.70f, 0f, -0.71f);
        fwdPlayer.y = 0f;
        if (fwdPlayer.sqrMagnitude < 0.01f) fwdPlayer = new Vector3(0.70f, 0f, -0.71f);
        fwdPlayer.Normalize();
        Vector3 rightPlayer = new Vector3(-fwdPlayer.z, 0f, fwdPlayer.x);

        // 8 titik jangkar strategis di seluruh map:
        // - 2 titik langsung di area pandang depan posisi awal Player agar langsung terlihat saat mulai
        // - 2 titik di sekitar jalur Desa & tepi hutan barat
        // - 2 titik di jalur tengah map
        // - 2 titik di sekitar area Posko & hutan timur
        Vector2[] titikTargetXZ = new Vector2[]
        {
            new Vector2(posPlayer.x + fwdPlayer.x * 24f + rightPlayer.x * 4f,  posPlayer.z + fwdPlayer.z * 24f + rightPlayer.z * 4f),
            new Vector2(posPlayer.x + fwdPlayer.x * 44f - rightPlayer.x * 14f, posPlayer.z + fwdPlayer.z * 44f - rightPlayer.z * 14f),
            new Vector2(-188f, 140f),
            new Vector2(-126f, 95f),
            new Vector2(-46f, 78f),
            new Vector2(16f, -36f),
            new Vector2(54f, 26f),
            new Vector2(126f, -68f)
        };

        List<Vector3> titikTerpasang = new List<Vector3>(titikTargetXZ.Length);

        for (int i = 0; i < titikTargetXZ.Length; i++)
        {
            if (CariTitikDaratanTerdekatYangAman(
                daftarTerrain,
                titikTargetXZ[i],
                posPlayer,
                titikTerpasang,
                container.transform,
                out Vector3 titikValid))
            {
                titikTerpasang.Add(titikValid);
                Quaternion rot = Quaternion.Euler(0f, (i * 47f) % 360f, 0f);
                BuatSatuObjekApiGambutScene(
                    $"ApiGambut_Map_{i + 1:00}",
                    titikValid,
                    rot,
                    container.transform,
                    aset
                );
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (activeScene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(activeScene);
        }

        Selection.activeGameObject = container;
        EditorGUIUtility.PingObject(container);

        Debug.Log($"[PeatFireMapPlacementEditor] Berhasil menempatkan {titikTerpasang.Count} titik Api Gambut di map dalam '{NamaContainerMap}'.");

        if (tampilkanDialog)
        {
            EditorUtility.DisplayDialog(
                "Api Gambut Berhasil Ditambahkan ke Map",
                $"Berhasil menempatkan {titikTerpasang.Count} titik Api Gambut di map (lihat objek '{NamaContainerMap}' di Hierarchy).\n\n" +
                "2 titik berada tepat di arah depan area mulai Player, dan sisanya tersebar di jalur Desa, hutan tengah, hingga Posko.",
                "OK"
            );
        }
    }

    private static bool CariTitikDaratanTerdekatYangAman(
        Terrain[] daftarTerrain,
        Vector2 targetXZ,
        Vector3 posPlayer,
        List<Vector3> sudahTerpasang,
        Transform abaikanParent,
        out Vector3 hasil)
    {
        // Pencarian spiral dari titik target hingga radius 55m agar selalu mendarat di tanah datar kering bebas bangunan
        const int langkahRadius = 14;
        const int langkahSudut = 16;

        for (int rIdx = 0; rIdx <= langkahRadius; rIdx++)
        {
            float radius = rIdx * 4.0f;
            int jumlahSudut = (rIdx == 0) ? 1 : langkahSudut;

            for (int sIdx = 0; sIdx < jumlahSudut; sIdx++)
            {
                float rad = (sIdx * Mathf.PI * 2f / jumlahSudut) + (rIdx * 0.35f);
                float wx = targetXZ.x + Mathf.Cos(rad) * radius;
                float wz = targetXZ.y + Mathf.Sin(rad) * radius;

                Terrain t = CariTerrainPadaXZ(daftarTerrain, wx, wz);
                if (t == null) continue;

                Vector3 tPos = t.transform.position;
                Vector3 tSize = t.terrainData.size;

                // Jaga jarak dari batas luar peta (zona Border_Forest 20m)
                if (wx < -228f || wx > 228f || wz < -228f || wz > 228f)
                    continue;

                float normX = Mathf.Clamp01((wx - tPos.x) / tSize.x);
                float normZ = Mathf.Clamp01((wz - tPos.z) / tSize.z);
                float wy = t.SampleHeight(new Vector3(wx, 0f, wz)) + tPos.y;
                if (wy < TinggiMinimumDaratan)
                    continue;

                float steepness = t.terrainData.GetSteepness(normX, normZ);
                if (steepness > MaksKemiringanDerajat)
                    continue;

                // Jaga jarak aman minimal 14m dari titik spawn Player
                float dxP = wx - posPlayer.x;
                float dzP = wz - posPlayer.z;
                if ((dxP * dxP + dzP * dzP) < (14f * 14f))
                    continue;

                // Jaga jarak antar titik Api Gambut minimal 18m
                bool terlaluDekat = false;
                for (int i = 0; i < sudahTerpasang.Count; i++)
                {
                    float dx = wx - sudahTerpasang[i].x;
                    float dz = wz - sudahTerpasang[i].z;
                    if ((dx * dx + dz * dz) < (18f * 18f))
                    {
                        terlaluDekat = true;
                        break;
                    }
                }
                if (terlaluDekat) continue;

                Vector3 kandidat = new Vector3(wx, wy, wz);
                if (AdaRintanganBangunanAtauPohon(kandidat, 2.3f, abaikanParent))
                    continue;

                hasil = kandidat;
                return true;
            }
        }

        hasil = Vector3.zero;
        return false;
    }

    private static bool AdaRintanganBangunanAtauPohon(Vector3 titik, float radius, Transform abaikanParent)
    {
        Collider[] hits = Physics.OverlapSphere(titik + Vector3.up * 1.4f, radius, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            if (c == null || c is TerrainCollider) continue;
            if (abaikanParent != null && c.transform.IsChildOf(abaikanParent)) continue;

            string n = c.gameObject.name;
            if (n == "Ground" ||
                n.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Flower", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Plant", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                continue;
            }

            return true;
        }
        return false;
    }

    private static Terrain CariTerrainPadaXZ(Terrain[] daftar, float wx, float wz)
    {
        for (int i = 0; i < daftar.Length; i++)
        {
            Terrain t = daftar[i];
            if (t == null || t.terrainData == null) continue;
            Vector3 p = t.transform.position;
            Vector3 s = t.terrainData.size;
            if (wx >= p.x && wx <= p.x + s.x && wz >= p.z && wz <= p.z + s.z)
                return t;
        }
        return null;
    }

    private static GameObject CariObjekPlayer()
    {
        PlayerMovement pm = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        if (pm != null) return pm.gameObject;
        return GameObject.Find("Player");
    }

    // =========================================================================
    // PEMBANGUN HIERARKI PEATFIRE DENGAN ASET URP PERMANEN
    // =========================================================================

    private static PeatFire BuatSatuObjekApiGambutScene(
        string nama,
        Vector3 posisi,
        Quaternion rotasi,
        Transform parent,
        PaketAsetGambut aset)
    {
        GameObject root = new GameObject(nama);
        root.transform.SetParent(parent, false);
        root.transform.position = posisi;
        root.transform.rotation = rotasi;

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.22f, 0f);
        box.size = new Vector3(5.2f, 0.52f, 5.2f);

        // 1. Visual gundukan permukaan gambut kering retak membara (aktif sebelum digali)
        GameObject permukaanObj = new GameObject("Visual_PermukaanGambut");
        permukaanObj.transform.SetParent(root.transform, false);
        MeshFilter mfPermukaan = permukaanObj.AddComponent<MeshFilter>();
        MeshRenderer mrPermukaan = permukaanObj.AddComponent<MeshRenderer>();
        mfPermukaan.sharedMesh = aset.meshPermukaanRetak;
        mrPermukaan.sharedMaterials = new Material[] { aset.matPermukaanTanah, aset.matCelahBara };
        mrPermukaan.shadowCastingMode = ShadowCastingMode.Off;
        mrPermukaan.receiveShadows = true;

        // 2. Visual lubang galian bara terbuka (nonaktif di awal hingga dicangkul)
        GameObject lubangObj = new GameObject("Visual_LubangGalian");
        lubangObj.transform.SetParent(root.transform, false);
        lubangObj.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        MeshFilter mfLubang = lubangObj.AddComponent<MeshFilter>();
        MeshRenderer mrLubang = lubangObj.AddComponent<MeshRenderer>();
        mfLubang.sharedMesh = aset.meshLubangGalian;
        mrLubang.sharedMaterials = new Material[] { aset.matTepiGalian, aset.matIntiBara };
        mrLubang.shadowCastingMode = ShadowCastingMode.Off;
        mrLubang.receiveShadows = true;
        lubangObj.SetActive(false);

        // 3. Partikel kepulan asap gambut tebal menjulang tinggi dengan pantulan bara hangat di pangkal
        ParticleSystem psAsap = BuatChildPartikelAsap(root.transform, aset.matPartikelAsap);

        // 4. Partikel lidah api celah & percikan bara menyala di permukaan agar efek terbakar terang dari jauh
        BuatChildPartikelPercikanCelah(root.transform, aset.matPartikelApi);

        // 5. Partikel bara & lidah api bawah tanah terbuka penuh (aktif setelah digali dengan Cangkul)
        ParticleSystem psBara = BuatChildPartikelBara(root.transform, aset.matPartikelApi);
        psBara.gameObject.SetActive(false);

        // 6. Cahaya pendar api gambut terang (radius luas agar tanah & pohon sekitar ikut berpendar oranye hangat)
        GameObject lightObj = new GameObject("Cahaya_BaraGambut");
        lightObj.transform.SetParent(root.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        Light pointLight = lightObj.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(1.0f, 0.52f, 0.14f, 1f);
        pointLight.intensity = 7.2f;
        pointLight.range = 18.5f;
        pointLight.shadows = LightShadows.None;
        UniversalAdditionalLightData urpLight = pointLight.GetUniversalAdditionalLightData();
        if (urpLight != null) urpLight.usePipelineSettings = true;

        // 6. Pasang komponen PeatFire & hubungkan seluruh referensi Inspector
        PeatFire peatFire = root.AddComponent<PeatFire>();
        peatFire.sudahDigali = false;
        peatFire.ketahananTanah = 30f;
        peatFire.healthApi = 100f;
        peatFire.efekAsapGambut = psAsap;
        peatFire.efekBaraTerbuka = psBara;
        peatFire.visualLubangGalian = lubangObj;

        EditorUtility.SetDirty(peatFire);
        return peatFire;
    }

    private static ParticleSystem BuatChildPartikelAsap(Transform parent, Material matAsap)
    {
        GameObject asapObj = new GameObject("Asap_Gambut");
        asapObj.transform.SetParent(parent, false);
        asapObj.transform.localPosition = new Vector3(0f, 0.25f, 0f);

        ParticleSystem ps = asapObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psr = asapObj.GetComponent<ParticleSystemRenderer>();

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(9.0f, 12.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.09f;
        main.maxParticles = 900;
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

        if (matAsap != null) psr.sharedMaterial = matAsap;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        psr.sortingOrder = 1;
        return ps;
    }

    private static ParticleSystem BuatChildPartikelBara(Transform parent, Material matApi)
    {
        GameObject baraObj = new GameObject("Bara_Terbuka");
        baraObj.transform.SetParent(parent, false);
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

        if (matApi != null) psr.sharedMaterial = matApi;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        psr.sortingOrder = 3;
        return ps;
    }

    private static ParticleSystem BuatChildPartikelPercikanCelah(Transform parent, Material matApi)
    {
        GameObject percikObj = new GameObject("Percikan_ApiCelahGambut");
        percikObj.transform.SetParent(parent, false);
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

        if (matApi != null) psr.sharedMaterial = matApi;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        psr.sortingOrder = 2;
        return ps;
    }

    private static PaketAsetGambut SiapkanAsetPermanenURP()
    {
        PastikanFolder(FolderMaterialUtama);
        PastikanFolder(FolderAsetGambut);

        bool adaAsetBaru = false;

        string pathMeshRetak = FolderAsetGambut + "/Mesh_PermukaanGambutRetak.asset";
        Mesh meshRetak = AssetDatabase.LoadAssetAtPath<Mesh>(pathMeshRetak);
        Mesh meshRetakTerbaru = PeatFire.BuatMeshGundukanGambut(false);
        if (meshRetak == null)
        {
            meshRetak = meshRetakTerbaru;
            AssetDatabase.CreateAsset(meshRetak, pathMeshRetak);
            adaAsetBaru = true;
        }
        else
        {
            EditorUtility.CopySerialized(meshRetakTerbaru, meshRetak);
            UnityEngine.Object.DestroyImmediate(meshRetakTerbaru);
            EditorUtility.SetDirty(meshRetak);
            adaAsetBaru = true;
        }

        string pathMeshLubang = FolderAsetGambut + "/Mesh_LubangGalianGambut.asset";
        Mesh meshLubang = AssetDatabase.LoadAssetAtPath<Mesh>(pathMeshLubang);
        if (meshLubang == null)
        {
            meshLubang = PeatFire.BuatMeshGundukanGambut(true);
            AssetDatabase.CreateAsset(meshLubang, pathMeshLubang);
            adaAsetBaru = true;
        }

        Material matTanah = MuatAtauBuatMaterialLit(
            FolderAsetGambut + "/Mat_PermukaanTanahGambut.mat",
            new Color(0.15f, 0.09f, 0.06f, 1f),
            0.06f,
            new Color(0.28f, 0.06f, 0.01f, 1f),
            ref adaAsetBaru
        );

        Material matCelah = MuatAtauBuatMaterialLit(
            FolderAsetGambut + "/Mat_CelahGambutHangus.mat",
            new Color(1.0f, 0.42f, 0.08f, 1f),
            0.14f,
            new Color(4.6f, 1.32f, 0.18f, 1f),
            ref adaAsetBaru
        );

        Material matTepi = MuatAtauBuatMaterialLit(
            FolderAsetGambut + "/Mat_TepiLubangGambut.mat",
            new Color(0.13f, 0.08f, 0.05f, 1f),
            0.07f,
            Color.black,
            ref adaAsetBaru
        );

        Material matInti = MuatAtauBuatMaterialLit(
            FolderAsetGambut + "/Mat_IntiBaraGambut.mat",
            new Color(1.0f, 0.46f, 0.10f, 1f),
            0.16f,
            new Color(5.4f, 1.62f, 0.24f, 1f),
            ref adaAsetBaru
        );

        Material matAsap = MuatAtauBuatMaterialPartikel(
            FolderAsetGambut + "/Mat_PartikelAsapGambut.mat",
            FolderAsetGambut + "/Tex_AsapGambutTebal.asset",
            true,
            ref adaAsetBaru
        );

        Material matApi = MuatAtauBuatMaterialPartikel(
            FolderAsetGambut + "/Mat_PartikelBaraGambut.mat",
            FolderAsetGambut + "/Tex_BaraGambutHalus.asset",
            false,
            ref adaAsetBaru
        );

        if (adaAsetBaru)
        {
            AssetDatabase.SaveAssets();
        }

        return new PaketAsetGambut
        {
            meshPermukaanRetak = meshRetak,
            meshLubangGalian = meshLubang,
            matPermukaanTanah = matTanah,
            matCelahBara = matCelah,
            matTepiGalian = matTepi,
            matIntiBara = matInti,
            matPartikelAsap = matAsap,
            matPartikelApi = matApi
        };
    }

    private static Material MuatAtauBuatMaterialLit(
        string assetPath,
        Color baseColor,
        float smoothness,
        Color emissionColor,
        ref bool adaBaru)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        bool buatBaru = (mat == null);
        if (buatBaru)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (sh == null) sh = Shader.Find("Standard");
            mat = new Material(sh);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emissionColor.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
        }

        if (buatBaru)
        {
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            EditorUtility.SetDirty(mat);
        }

        adaBaru = true;
        return mat;
    }

    private static Material MuatAtauBuatMaterialPartikel(
        string matPath,
        string texPath,
        bool teksturAsap,
        ref bool adaBaru)
    {
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            tex = teksturAsap
                ? BurningTreeVFXBuilder.BuatTeksturGumpalanAsapTebal(128)
                : BurningTreeVFXBuilder.BuatTeksturCahayaApiHalus(96);
            AssetDatabase.CreateAsset(tex, texPath);
            adaBaru = true;
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        bool buatBaru = (mat == null);
        if (buatBaru)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            mat = new Material(sh);
        }

        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (teksturAsap)
        {
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        else
        {
            // Additive blend untuk partikel bara & lidah api agar bercahaya terang dari jauh
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.renderQueue = (int)RenderQueue.Transparent + 5;
        }
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

        if (buatBaru)
        {
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            EditorUtility.SetDirty(mat);
        }

        adaBaru = true;
        return mat;
    }

    private static void PastikanFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
