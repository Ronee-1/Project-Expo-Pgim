using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Editor generator untuk membuat GameObject api unggun posko (Campfire_Outpost)
/// lengkap dengan partikel api, asap, dan pencahayaan Point Light untuk Unity 6 URP.
/// </summary>
public static class CampfireGenerator
{
    private const string UrpParticlesUnlitAssetPath =
        "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";
    private const string FallbackMaterialFolder = "Assets/Materials";
    private const string FallbackMaterialPath = "Assets/Materials/Mat_URP_ParticlesUnlit_Campfire.mat";

    [MenuItem("Tools/Buat Api dan Asap Posko")]
    public static void CreateCampfireOutpost()
    {
        // Tentukan posisi spawn: ikuti objek scene yang sedang diseleksi, atau (0, 0, 0) jika tidak ada
        Vector3 spawnPosition = Vector3.zero;
        if (Selection.activeTransform != null && Selection.activeTransform.gameObject.scene.IsValid())
        {
            spawnPosition = Selection.activeTransform.position;
        }

        // Buat root GameObject Campfire_Outpost
        GameObject campfireRoot = new GameObject("Campfire_Outpost");
        campfireRoot.transform.position = spawnPosition;
        campfireRoot.transform.rotation = Quaternion.identity;

        // Ambil material standar URP Particles/Unlit agar partikel tidak berwarna pink (missing shader)
        Material urpParticleMaterial = GetStandardUrpParticleMaterial();

        // Buat ketiga child komponen efek
        CreateFireVfx(campfireRoot.transform, urpParticleMaterial);
        CreateSmokeVfx(campfireRoot.transform, urpParticleMaterial);
        CreateFireLight(campfireRoot.transform);

        // Daftarkan ke sistem Undo Unity & otomatis seleksi Campfire_Outpost
        Undo.RegisterCreatedObjectUndo(campfireRoot, "Buat Api dan Asap Posko");
        Selection.activeGameObject = campfireRoot;
        EditorGUIUtility.PingObject(campfireRoot);
    }

    private static void CreateFireVfx(Transform parent, Material particleMaterial)
    {
        GameObject apiObj = new GameObject("Api_VFX");
        apiObj.transform.SetParent(parent, false);
        apiObj.transform.localPosition = Vector3.zero;
        apiObj.transform.localRotation = Quaternion.identity;

        ParticleSystem ps = apiObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psRenderer = apiObj.GetComponent<ParticleSystemRenderer>();

        // Main Module: durasi pendek-menengah, bergerak ke atas (gravityModifier = -0.15f), warna kuning-oranye terang
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.15f;
        main.maxParticles = 200;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.94f, 0.38f, 1.0f), // Kuning terang
            new Color(1.0f, 0.65f, 0.14f, 1.0f)  // Oranye terang
        );

        // Emission Module
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 35f;

        // Shape Module: pancaran Cone mengarah ke atas (+Y) dengan radius 0.15f
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.15f;
        shape.angle = 12f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        // Color over Lifetime: gradien transisi kuning panas -> oranye terang -> bara memudar halus
        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient fireGradient = new Gradient();
        fireGradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1.0f, 0.98f, 0.72f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.58f, 0.12f), 0.5f),
                new GradientColorKey(new Color(0.92f, 0.26f, 0.05f), 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(1.0f, 0.12f),
                new GradientAlphaKey(0.8f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fireGradient);

        // Size over Lifetime: mengecil seiring waktu (kurva menurun)
        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve shrinkCurve = new AnimationCurve(
            new Keyframe(0.0f, 1.0f, 0f, -0.4f),
            new Keyframe(0.5f, 0.65f, -0.9f, -0.9f),
            new Keyframe(1.0f, 0.05f, -1.2f, 0f)
        );
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1.0f, shrinkCurve);

        // Renderer: gunakan material URP Particles Unlit standar
        if (particleMaterial != null)
        {
            psRenderer.sharedMaterial = particleMaterial;
        }
        psRenderer.shadowCastingMode = ShadowCastingMode.Off;
        psRenderer.receiveShadows = false;
        psRenderer.sortingOrder = 1;
    }

    private static void CreateSmokeVfx(Transform parent, Material particleMaterial)
    {
        GameObject asapObj = new GameObject("Asap_VFX");
        asapObj.transform.SetParent(parent, false);
        asapObj.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        asapObj.transform.localRotation = Quaternion.identity;

        ParticleSystem ps = asapObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psRenderer = asapObj.GetComponent<ParticleSystemRenderer>();

        // Main Module: durasi hidup 3.5s, kecepatan lambat, warna abu-abu gelap transparan (alpha ~0.35)
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 3.5f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.65f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.04f; // Daya apung halus ke atas
        main.maxParticles = 150;
        main.startColor = new Color(0.22f, 0.22f, 0.24f, 0.35f);

        // Emission Module
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 10f;

        // Shape Module: Cone mengarah ke atas (+Y) agar asap mengepul naik dengan alami
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.18f;
        shape.angle = 15f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        // Color over Lifetime: jaga warna abu-abu gelap (alpha puncak ~0.35 dari startColor) dengan fade-in & fade-out lembut
        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient smokeGradient = new Gradient();
        smokeGradient.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.white, 0.0f),
                new GradientColorKey(Color.white, 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(1.0f, 0.15f),
                new GradientAlphaKey(0.75f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(smokeGradient);

        // Size over Lifetime: mengembang membesar ke atas (kurva naik)
        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve expandCurve = new AnimationCurve(
            new Keyframe(0.0f, 0.35f, 0f, 0.9f),
            new Keyframe(0.5f, 0.72f, 0.65f, 0.65f),
            new Keyframe(1.0f, 1.0f, 0.4f, 0f)
        );
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(2.4f, expandCurve);

        // Rotation over Lifetime: putaran lambat agar kepulan asap terlihat organik
        ParticleSystem.RotationOverLifetimeModule rotationOverLifetime = ps.rotationOverLifetime;
        rotationOverLifetime.enabled = true;
        rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

        // Renderer: gunakan material URP Particles Unlit standar
        if (particleMaterial != null)
        {
            psRenderer.sharedMaterial = particleMaterial;
        }
        psRenderer.shadowCastingMode = ShadowCastingMode.Off;
        psRenderer.receiveShadows = false;
        psRenderer.sortingOrder = 0;
    }

    private static void CreateFireLight(Transform parent)
    {
        GameObject lightObj = new GameObject("Cahaya_Api");
        lightObj.transform.SetParent(parent, false);
        // Sedikit di atas permukaan tanah agar Point Light menyinari lantai posko secara merata
        lightObj.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        lightObj.transform.localRotation = Quaternion.identity;

        Light pointLight = lightObj.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(1.0f, 0.55f, 0.18f, 1.0f); // Oranye hangat
        pointLight.intensity = 3.5f;
        pointLight.range = 8f;
        pointLight.shadows = LightShadows.Soft;

        // Pastikan komponen tambahan URP Light terpasang dan mengikuti pengaturan pipeline
        UniversalAdditionalLightData urpLightData = pointLight.GetUniversalAdditionalLightData();
        if (urpLightData != null)
        {
            urpLightData.usePipelineSettings = true;
            urpLightData.softShadowQuality = SoftShadowQuality.UsePipelineSettings;
        }
    }

    private static Material GetStandardUrpParticleMaterial()
    {
        // 1. Muat langsung aset material ParticlesUnlit bawaan paket URP (transparan + tekstur partikel bundar halus)
        Material urpMat = AssetDatabase.LoadAssetAtPath<Material>(UrpParticlesUnlitAssetPath);
        if (urpMat != null)
        {
            return urpMat;
        }

        // 2. Fallback ke defaultParticleMaterial dari RenderPipelineAsset aktif
        RenderPipelineAsset activePipeline = GraphicsSettings.currentRenderPipeline;
        if (activePipeline != null && activePipeline.defaultParticleMaterial != null)
        {
            return activePipeline.defaultParticleMaterial;
        }

        // 3. Fallback terakhir: buat & simpan aset material URP Particles/Unlit transparan agar tetap aman untuk Prefab
        Material existingFallback = AssetDatabase.LoadAssetAtPath<Material>(FallbackMaterialPath);
        if (existingFallback != null)
        {
            return existingFallback;
        }

        Shader urpParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (urpParticleShader == null)
        {
            Debug.LogWarning("[CampfireGenerator] Shader 'Universal Render Pipeline/Particles/Unlit' tidak ditemukan.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder(FallbackMaterialFolder))
        {
            Directory.CreateDirectory(FallbackMaterialFolder);
            AssetDatabase.Refresh();
        }

        Material fallbackMat = new Material(urpParticleShader)
        {
            name = "Mat_URP_ParticlesUnlit_Campfire"
        };
        fallbackMat.SetFloat("_Surface", 1f); // Transparent
        fallbackMat.SetFloat("_Blend", 0f);   // Alpha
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
