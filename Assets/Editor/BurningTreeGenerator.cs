using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Editor tool untuk mengubah objek pohon yang diseleksi di Hierarchy menjadi pohon terbakar
/// lengkap dengan komponen FlammableTree, Api_Pohon (silinder pembungkus batang),
/// Asap_Pohon (asap hitam tebal membubung tinggi), dan Point Light oranye untuk Unity 6 URP.
/// </summary>
public static class BurningTreeGenerator
{
    private const string UrpParticlesUnlitAssetPath =
        "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";
    private const string FallbackMaterialFolder = "Assets/Materials";
    private const string FallbackMaterialPath = "Assets/Materials/Mat_URP_ParticlesUnlit_BurningTree.mat";

    private const string NamaApiChild = "Api_Pohon";
    private const string NamaAsapChild = "Asap_Pohon";
    private const string NamaCahayaChild = "Cahaya_Pohon";

    [MenuItem("Tools/Jadikan Pohon Terbakar")]
    public static void MakeSelectedTreesBurn()
    {
        List<GameObject> pohonTerpilih = AmbilObjekSceneTerpilih();
        if (pohonTerpilih.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "Tidak Ada Pohon Diseleksi",
                "Silakan pilih minimal satu objek pohon (misalnya Spruce_008) di Hierarchy terlebih dahulu.",
                "OK"
            );
            return;
        }

        Material urpParticleMaterial = GetStandardUrpParticleMaterial();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Jadikan Pohon Terbakar");
        int undoGroup = Undo.GetCurrentGroup();

        for (int i = 0; i < pohonTerpilih.Count; i++)
        {
            KonfigurasiPohonTerbakar(pohonTerpilih[i], urpParticleMaterial);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorGUIUtility.PingObject(pohonTerpilih[0]);
    }

    private static List<GameObject> AmbilObjekSceneTerpilih()
    {
        List<GameObject> hasil = new List<GameObject>();
        GameObject[] seleksi = Selection.gameObjects;
        if (seleksi == null)
        {
            return hasil;
        }

        for (int i = 0; i < seleksi.Length; i++)
        {
            if (seleksi[i] != null && seleksi[i].scene.IsValid())
            {
                hasil.Add(seleksi[i]);
            }
        }

        return hasil;
    }

    private static void KonfigurasiPohonTerbakar(GameObject pohonObj, Material particleMaterial)
    {
        // Bersihkan efek lama jika menu dijalankan ulang pada pohon yang sama agar tidak terduplikasi
        HapusChildJikaAda(pohonObj.transform, NamaApiChild);
        HapusChildJikaAda(pohonObj.transform, NamaAsapChild);
        HapusChildJikaAda(pohonObj.transform, NamaCahayaChild);

        // Tambahkan Collider batang otomatis jika prefab pohon (seperti Spruce_008) belum memiliki Collider,
        // sehingga raycast / partikel semprotan APAR dapat langsung mendeteksi pohon ini.
        if (pohonObj.GetComponentInChildren<Collider>() == null)
        {
            CapsuleCollider trunkCollider = Undo.AddComponent<CapsuleCollider>(pohonObj);
            trunkCollider.center = new Vector3(0f, 1.5f, 0f);
            trunkCollider.radius = 0.45f;
            trunkCollider.height = 3.0f;
        }

        // Pasang atau perbarui komponen FlammableTree pada root pohon
        FlammableTree flammableTree = pohonObj.GetComponent<FlammableTree>();
        if (flammableTree == null)
        {
            flammableTree = Undo.AddComponent<FlammableTree>(pohonObj);
        }
        else
        {
            Undo.RecordObject(flammableTree, "Konfigurasi FlammableTree");
        }

        // Buat ketiga child efek kebakaran pohon
        ParticleSystem apiPs = BuatApiPohon(pohonObj.transform, particleMaterial);
        ParticleSystem asapPs = BuatAsapPohon(pohonObj.transform, particleMaterial);
        Light cahayaLight = BuatCahayaPohon(pohonObj.transform);

        // Hubungkan referensi ke komponen FlammableTree
        flammableTree.healthApi = 100f;
        flammableTree.sedangTerbakar = true;
        flammableTree.efekApi = apiPs;
        flammableTree.efekAsap = asapPs;
        flammableTree.cahayaApi = cahayaLight;

        EditorUtility.SetDirty(flammableTree);
        PrefabUtility.RecordPrefabInstancePropertyModifications(flammableTree);
    }

    private static void HapusChildJikaAda(Transform parent, string namaChild)
    {
        Transform existing = parent.Find(namaChild);
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing.gameObject);
        }
    }

    private static ParticleSystem BuatApiPohon(Transform parent, Material particleMaterial)
    {
        GameObject apiObj = new GameObject(NamaApiChild);
        apiObj.transform.SetParent(parent, false);
        apiObj.transform.localPosition = Vector3.zero;
        apiObj.transform.localRotation = Quaternion.identity;
        apiObj.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(apiObj, "Buat Api_Pohon");

        ParticleSystem ps = apiObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psRenderer = apiObj.GetComponent<ParticleSystemRenderer>();

        // Main Module: kobaran api kuning-oranye terang menjilat ke atas sepanjang batang
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.2f;
        main.maxParticles = 400;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.92f, 0.32f, 1.0f),
            new Color(1.0f, 0.55f, 0.10f, 1.0f)
        );

        // Emission Module: emisi lebat agar proporsi pengecilan saat disemprot APAR terlihat jelas
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 70f;

        // Shape Module: Silinder (Cylinder) vertikal tinggi 3f & radius 0.4f membungkus batang pohon.
        // Catatan Unity API: ParticleSystemShapeType menggunakan ConeVolume dengan angle = 0f untuk bentuk Cylinder murni.
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.ConeVolume;
        shape.angle = 0f;
        shape.radius = 0.4f;
        shape.length = 3.0f;
        shape.radiusThickness = 0.35f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // Arahkan silinder tegak ke atas (+Y)

        // Color over Lifetime: kuning terang -> oranye menyala -> merah bara memudar
        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient fireGradient = new Gradient();
        fireGradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1.0f, 0.96f, 0.68f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.52f, 0.10f), 0.45f),
                new GradientColorKey(new Color(0.88f, 0.20f, 0.04f), 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(1.0f, 0.15f),
                new GradientAlphaKey(0.8f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fireGradient);

        // Size over Lifetime: mengecil di pucuk lidah api
        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve shrinkCurve = new AnimationCurve(
            new Keyframe(0.0f, 1.0f, 0f, -0.35f),
            new Keyframe(0.55f, 0.65f, -0.85f, -0.85f),
            new Keyframe(1.0f, 0.08f, -1.2f, 0f)
        );
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1.0f, shrinkCurve);

        if (particleMaterial != null)
        {
            psRenderer.sharedMaterial = particleMaterial;
        }
        psRenderer.shadowCastingMode = ShadowCastingMode.Off;
        psRenderer.receiveShadows = false;
        psRenderer.sortingOrder = 1;

        return ps;
    }

    private static ParticleSystem BuatAsapPohon(Transform parent, Material particleMaterial)
    {
        GameObject asapObj = new GameObject(NamaAsapChild);
        asapObj.transform.SetParent(parent, false);
        asapObj.transform.localPosition = new Vector3(0f, 2.6f, 0f);
        asapObj.transform.localRotation = Quaternion.identity;
        asapObj.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(asapObj, "Buat Asap_Pohon");

        ParticleSystem ps = asapObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psRenderer = asapObj.GetComponent<ParticleSystemRenderer>();

        // Main Module: asap hitam tebal yang membubung tinggi ke langit
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 6.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.08f;
        main.maxParticles = 300;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.08f, 0.08f, 0.09f, 0.72f),
            new Color(0.16f, 0.16f, 0.18f, 0.60f)
        );

        // Emission Module: kepulan tebal
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 22f;

        // Shape Module: pancaran ke atas (+Y) melebar saat membubung tinggi
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.45f;
        shape.angle = 14f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        // Color over Lifetime: fade-in mulus dari tajuk api, pekat di tengah, memudar di langit
        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient smokeGradient = new Gradient();
        smokeGradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.white, 0.0f),
                new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(1.0f, 0.12f),
                new GradientAlphaKey(0.85f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(smokeGradient);

        // Size over Lifetime: gumpalan asap mengembang makin besar saat membubung ke atas
        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve expandCurve = new AnimationCurve(
            new Keyframe(0.0f, 0.35f, 0f, 0.85f),
            new Keyframe(0.5f, 0.72f, 0.65f, 0.65f),
            new Keyframe(1.0f, 1.0f, 0.4f, 0f)
        );
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(2.8f, expandCurve);

        // Rotation & Noise: gerakan kepulan organik ditiup angin
        ParticleSystem.RotationOverLifetimeModule rotationOverLifetime = ps.rotationOverLifetime;
        rotationOverLifetime.enabled = true;
        rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.25f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.2f;

        if (particleMaterial != null)
        {
            psRenderer.sharedMaterial = particleMaterial;
        }
        psRenderer.shadowCastingMode = ShadowCastingMode.Off;
        psRenderer.receiveShadows = false;
        psRenderer.sortingOrder = 0;

        return ps;
    }

    private static Light BuatCahayaPohon(Transform parent)
    {
        GameObject lightObj = new GameObject(NamaCahayaChild);
        lightObj.transform.SetParent(parent, false);
        lightObj.transform.localPosition = new Vector3(0f, 1.8f, 0f);
        lightObj.transform.localRotation = Quaternion.identity;
        lightObj.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(lightObj, "Buat Cahaya_Pohon");

        Light pointLight = lightObj.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(1.0f, 0.50f, 0.12f, 1.0f); // Oranye api menyala
        pointLight.intensity = 5.0f;
        pointLight.range = 12f;
        pointLight.shadows = LightShadows.Soft;

        UniversalAdditionalLightData urpLightData = pointLight.GetUniversalAdditionalLightData();
        if (urpLightData != null)
        {
            urpLightData.usePipelineSettings = true;
            urpLightData.softShadowQuality = SoftShadowQuality.UsePipelineSettings;
        }

        return pointLight;
    }

    private static Material GetStandardUrpParticleMaterial()
    {
        Material urpMat = AssetDatabase.LoadAssetAtPath<Material>(UrpParticlesUnlitAssetPath);
        if (urpMat != null)
        {
            return urpMat;
        }

        RenderPipelineAsset activePipeline = GraphicsSettings.currentRenderPipeline;
        if (activePipeline != null && activePipeline.defaultParticleMaterial != null)
        {
            return activePipeline.defaultParticleMaterial;
        }

        Material existingFallback = AssetDatabase.LoadAssetAtPath<Material>(FallbackMaterialPath);
        if (existingFallback != null)
        {
            return existingFallback;
        }

        Shader urpParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (urpParticleShader == null)
        {
            Debug.LogWarning("[BurningTreeGenerator] Shader 'Universal Render Pipeline/Particles/Unlit' tidak ditemukan.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder(FallbackMaterialFolder))
        {
            Directory.CreateDirectory(FallbackMaterialFolder);
            AssetDatabase.Refresh();
        }

        Material fallbackMat = new Material(urpParticleShader)
        {
            name = "Mat_URP_ParticlesUnlit_BurningTree"
        };
        fallbackMat.SetFloat("_Surface", 1f);
        fallbackMat.SetFloat("_Blend", 0f);
        fallbackMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        fallbackMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        fallbackMat.SetFloat("_ZWrite", 0f);
        fallbackMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        fallbackMat.renderQueue = (int)RenderQueue.Transparent;

        Texture2D defaultParticleTex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
        if (defaultParticleTex != null)
        {
            fallbackMat.SetTexture("_BaseMap", defaultParticleTex);
        }

        AssetDatabase.CreateAsset(fallbackMat, FallbackMaterialPath);
        AssetDatabase.SaveAssets();
        return fallbackMat;
    }
}
