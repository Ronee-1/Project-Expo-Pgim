using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Pembangun efek visual kebakaran pohon (Api, Asap Tebal Menjalar ke Atas, & Cahaya Api)
/// yang kompatibel penuh dengan Unity 6 URP baik saat Runtime maupun di dalam Editor.
/// Menghasilkan tekstur gumpalan awan asap volumetrik prosedural agar asap tampak
/// sangat tebal, pekat, dan meliuk/menjalar tinggi ke angkasa.
/// </summary>
public static class BurningTreeVFXBuilder
{
    public const string NamaApiChild = "Api_Pohon";
    public const string NamaAsapChild = "Asap_Pohon";
    public const string NamaCahayaChild = "Cahaya_Pohon";

    private static Texture2D _teksturAsapTebalCache;
    private static Texture2D _teksturApiHalusCache;
    private static Material _materialAsapRuntimeCache;
    private static Material _materialApiRuntimeCache;

    public struct HasilVFXPohon
    {
        public ParticleSystem efekApi;
        public ParticleSystem efekAsap;
        public Light cahayaApi;
    }

    /// <summary>
    /// Membangun child Api_Pohon, Asap_Pohon (tebal menjalar ke atas), dan Cahaya_Pohon
    /// yang otomatis menyesuaikan tinggi & lebar tajuk pohon.
    /// </summary>
    public static HasilVFXPohon PasangEfekKebakaranPadaPohon(
        Transform pohonRoot,
        Material overrideMaterialApi = null,
        Material overrideMaterialAsap = null)
    {
        HapusChildJikaAda(pohonRoot, NamaApiChild);
        HapusChildJikaAda(pohonRoot, NamaAsapChild);
        HapusChildJikaAda(pohonRoot, NamaCahayaChild);

        HitungDimensiLokalPohon(pohonRoot, out float tinggiDunia, out float radiusTajukDunia, out float skalaRataRata);

        Material matApi = overrideMaterialApi != null ? overrideMaterialApi : AmbilMaterialApiRuntime();
        Material matAsap = overrideMaterialAsap != null ? overrideMaterialAsap : AmbilMaterialAsapTebalRuntime();

        ParticleSystem apiPs = BuatApiPohon(pohonRoot, tinggiDunia, radiusTajukDunia, skalaRataRata, matApi);
        ParticleSystem asapPs = BuatAsapTebalMenjalarKeAtas(pohonRoot, tinggiDunia, radiusTajukDunia, skalaRataRata, matAsap);
        Light cahaya = BuatCahayaPohon(pohonRoot, tinggiDunia, skalaRataRata);

        return new HasilVFXPohon
        {
            efekApi = apiPs,
            efekAsap = asapPs,
            cahayaApi = cahaya
        };
    }

    public static void HitungDimensiLokalPohon(
        Transform pohonRoot,
        out float tinggiDunia,
        out float radiusTajukDunia,
        out float skalaRataRata)
    {
        Vector3 lossy = pohonRoot.lossyScale;
        skalaRataRata = Mathf.Max(0.1f, (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.y) + Mathf.Abs(lossy.z)) / 3f);

        MeshRenderer[] renderers = pohonRoot.GetComponentsInChildren<MeshRenderer>(true);
        if (renderers != null && renderers.Length > 0)
        {
            Bounds gabungan = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                gabungan.Encapsulate(renderers[i].bounds);
            }

            tinggiDunia = Mathf.Clamp(gabungan.size.y, 3.5f, 24f);
            float lebar = Mathf.Max(gabungan.size.x, gabungan.size.z);
            radiusTajukDunia = Mathf.Clamp(lebar * 0.32f, 0.55f, 5.5f);
        }
        else
        {
            tinggiDunia = 8.5f;
            radiusTajukDunia = 1.6f;
        }
    }

    private static ParticleSystem BuatApiPohon(
        Transform parent,
        float tinggiDunia,
        float radiusTajukDunia,
        float skalaParent,
        Material matApi)
    {
        GameObject apiObj = new GameObject(NamaApiChild);
        apiObj.transform.SetParent(parent, false);
        apiObj.transform.localPosition = new Vector3(0f, (0.35f / skalaParent), 0f);
        apiObj.transform.localRotation = Quaternion.identity;
        // Kompensasi skala parent agar ukuran silinder dalam meter dunia tetap akurat
        apiObj.transform.localScale = Vector3.one / skalaParent;

        ParticleSystem ps = apiObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psRenderer = apiObj.GetComponent<ParticleSystemRenderer>();

        float tinggiApi = Mathf.Clamp(tinggiDunia * 0.58f, 2.8f, 9.5f);
        float radiusApi = Mathf.Clamp(radiusTajukDunia * 0.48f, 0.45f, 2.2f);
        float ukuranPartikelMin = Mathf.Clamp(tinggiDunia * 0.10f, 0.7f, 1.5f);
        float ukuranPartikelMax = Mathf.Clamp(tinggiDunia * 0.18f, 1.2f, 2.6f);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(ukuranPartikelMin, ukuranPartikelMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.28f;
        main.maxParticles = 500;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.93f, 0.35f, 0.95f),
            new Color(1.0f, 0.52f, 0.08f, 0.95f)
        );

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 85f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.ConeVolume;
        shape.angle = 3f;
        shape.radius = radiusApi;
        shape.length = tinggiApi;
        shape.radiusThickness = 0.55f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient fireGrad = new Gradient();
        fireGrad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1.0f, 0.97f, 0.70f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.50f, 0.08f), 0.45f),
                new GradientColorKey(new Color(0.85f, 0.16f, 0.03f), 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.98f, 0.15f),
                new GradientAlphaKey(0.82f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        col.color = new ParticleSystem.MinMaxGradient(fireGrad);

        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        AnimationCurve shrinkCurve = new AnimationCurve(
            new Keyframe(0.0f, 0.95f, 0f, -0.25f),
            new Keyframe(0.55f, 0.68f, -0.80f, -0.80f),
            new Keyframe(1.0f, 0.08f, -1.2f, 0f)
        );
        sol.size = new ParticleSystem.MinMaxCurve(1.0f, shrinkCurve);

        if (matApi != null) psRenderer.sharedMaterial = matApi;
        psRenderer.shadowCastingMode = ShadowCastingMode.Off;
        psRenderer.receiveShadows = false;
        psRenderer.sortingOrder = 2;

        return ps;
    }

    /// <summary>
    /// Membangun sistem partikel Asap_Pohon yang SANGAT TEBAL, PEKAT, dan MENJALAR TINGGI KE ATAS:
    /// - Emisi rapat dengan tekstur gumpalan awan FBM berlapis sehingga kepulan tampak padat tanpa celah.
    /// - Daya angkat termal (Velocity over Lifetime) membawa kolom asap membubung 35-55 meter ke langit.
    /// - Kurva Noise horizontal meningkat seiring ketinggian sehingga asap meliuk/menjalar organik ke atas.
    /// </summary>
    private static ParticleSystem BuatAsapTebalMenjalarKeAtas(
        Transform parent,
        float tinggiDunia,
        float radiusTajukDunia,
        float skalaParent,
        Material matAsap)
    {
        GameObject asapObj = new GameObject(NamaAsapChild);
        asapObj.transform.SetParent(parent, false);

        float tinggiMunculAsap = Mathf.Clamp(tinggiDunia * 0.44f, 2.2f, 8.0f);
        asapObj.transform.localPosition = new Vector3(0f, tinggiMunculAsap / skalaParent, 0f);
        asapObj.transform.localRotation = Quaternion.identity;
        asapObj.transform.localScale = Vector3.one / skalaParent;

        ParticleSystem ps = asapObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psRenderer = asapObj.GetComponent<ParticleSystemRenderer>();

        float ukuranAsapAwalMin = Mathf.Clamp(tinggiDunia * 0.22f, 1.8f, 3.2f);
        float ukuranAsapAwalMax = Mathf.Clamp(tinggiDunia * 0.34f, 2.8f, 4.6f);
        float radiusPangkalAsap = Mathf.Clamp(radiusTajukDunia * 0.55f, 0.55f, 2.2f);

        // 1. Main Module: durasi panjang & warna jelaga pekat agar kolom asap tebal menjulang tinggi
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(9.5f, 13.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(ukuranAsapAwalMin, ukuranAsapAwalMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = -0.10f;
        main.maxParticles = 1100;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.06f, 0.06f, 0.07f, 0.94f),
            new Color(0.16f, 0.16f, 0.18f, 0.88f)
        );

        // 2. Emission Module: kepulan padat berkesinambungan agar tidak pernah tampak tipis/putus
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 62f;

        // 3. Shape Module: kolom vertikal rapat dari tajuk pohon mengarah tegak ke atas (+Y)
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.ConeVolume;
        shape.radius = radiusPangkalAsap;
        shape.angle = 6.5f;
        shape.length = Mathf.Clamp(tinggiDunia * 0.30f, 1.5f, 4.0f);
        shape.radiusThickness = 0.85f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        // 4. Velocity over Lifetime: tarikan udara panas ke atas + hembusan angin halus di ketinggian
        ParticleSystem.VelocityOverLifetimeModule vol = ps.velocityOverLifetime;
        vol.enabled = true;
        vol.space = ParticleSystemSimulationSpace.World;

        AnimationCurve driftX = new AnimationCurve(
            new Keyframe(0.0f, 0.0f),
            new Keyframe(0.35f, 0.35f),
            new Keyframe(1.0f, 1.35f)
        );
        AnimationCurve liftY = new AnimationCurve(
            new Keyframe(0.0f, 1.4f),
            new Keyframe(0.45f, 3.4f),
            new Keyframe(1.0f, 4.2f)
        );
        AnimationCurve driftZ = new AnimationCurve(
            new Keyframe(0.0f, 0.0f),
            new Keyframe(0.40f, 0.20f),
            new Keyframe(1.0f, 0.85f)
        );
        vol.x = new ParticleSystem.MinMaxCurve(1.0f, driftX);
        vol.y = new ParticleSystem.MinMaxCurve(1.0f, liftY);
        vol.z = new ParticleSystem.MinMaxCurve(1.0f, driftZ);

        // 5. Color over Lifetime: tebal & pekat sepanjang batang kepulan, memudar lembut di puncak langit
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient smokeGrad = new Gradient();
        smokeGrad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(0.85f, 0.78f, 0.72f), 0.0f), // Sedikit pantulan hangat bara di pangkal
                new GradientColorKey(new Color(0.92f, 0.92f, 0.94f), 0.22f),
                new GradientColorKey(new Color(1.0f, 1.0f, 1.0f), 1.0f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.96f, 0.08f),
                new GradientAlphaKey(0.92f, 0.50f),
                new GradientAlphaKey(0.78f, 0.76f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        col.color = new ParticleSystem.MinMaxGradient(smokeGrad);

        // 6. Size over Lifetime: gumpalan asap mengembang lebar & saling bertumpuk saat menjalar ke atas
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        AnimationCurve expandCurve = new AnimationCurve(
            new Keyframe(0.0f, 0.52f, 0f, 1.15f),
            new Keyframe(0.35f, 1.15f, 1.35f, 1.35f),
            new Keyframe(0.75f, 2.05f, 1.65f, 1.65f),
            new Keyframe(1.0f, 2.75f, 1.10f, 0f)
        );
        sol.size = new ParticleSystem.MinMaxCurve(1.0f, expandCurve);

        // 7. Noise Module: efek meliuk / menjalar ke atas (kecil di pangkal pohon, meliuk lebar di udara atas)
        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.separateAxes = true;
        noise.quality = ParticleSystemNoiseQuality.High;
        noise.frequency = 0.16f;
        noise.scrollSpeed = 0.26f;
        noise.damping = true;
        noise.octaveCount = 2;

        AnimationCurve liukHorizontal = new AnimationCurve(
            new Keyframe(0.0f, 0.12f),
            new Keyframe(0.30f, 0.85f),
            new Keyframe(0.70f, 2.10f),
            new Keyframe(1.0f, 3.25f)
        );
        noise.strengthX = new ParticleSystem.MinMaxCurve(1.0f, liukHorizontal);
        noise.strengthY = new ParticleSystem.MinMaxCurve(0.45f);
        noise.strengthZ = new ParticleSystem.MinMaxCurve(1.0f, liukHorizontal);

        // 8. Rotation over Lifetime: pusaran lambat organik pada tiap gumpalan asap
        ParticleSystem.RotationOverLifetimeModule rol = ps.rotationOverLifetime;
        rol.enabled = true;
        rol.z = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);

        if (matAsap != null) psRenderer.sharedMaterial = matAsap;
        psRenderer.shadowCastingMode = ShadowCastingMode.Off;
        psRenderer.receiveShadows = false;
        psRenderer.sortingOrder = 1;
        psRenderer.sortMode = ParticleSystemSortMode.Distance;

        return ps;
    }

    private static Light BuatCahayaPohon(Transform parent, float tinggiDunia, float skalaParent)
    {
        GameObject lightObj = new GameObject(NamaCahayaChild);
        lightObj.transform.SetParent(parent, false);
        lightObj.transform.localPosition = new Vector3(0f, Mathf.Clamp(tinggiDunia * 0.28f, 1.8f, 4.5f) / skalaParent, 0f);
        lightObj.transform.localRotation = Quaternion.identity;
        lightObj.transform.localScale = Vector3.one;

        Light pointLight = lightObj.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = new Color(1.0f, 0.50f, 0.12f, 1.0f);
        pointLight.intensity = 6.0f;
        pointLight.range = 15f;
        pointLight.shadows = LightShadows.None;

        UniversalAdditionalLightData urpLightData = pointLight.GetUniversalAdditionalLightData();
        if (urpLightData != null)
        {
            urpLightData.usePipelineSettings = true;
        }

        return pointLight;
    }

    private static void HapusChildJikaAda(Transform parent, string namaChild)
    {
        Transform existing = parent.Find(namaChild);
        if (existing != null)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(existing.gameObject);
            }
            else
            {
                Object.DestroyImmediate(existing.gameObject);
            }
        }
    }

    // =========================================================================
    // MATERIAL & TEKSTUR AWAN ASAP VOLUMETRIK PROSEDURAL (AMAN UNTUK URP)
    // =========================================================================

    public static Material AmbilMaterialAsapTebalRuntime()
    {
        if (_materialAsapRuntimeCache != null)
            return _materialAsapRuntimeCache;

        if (_teksturAsapTebalCache == null)
        {
            _teksturAsapTebalCache = BuatTeksturGumpalanAsapTebal(128);
        }

        _materialAsapRuntimeCache = BuatMaterialPartikelURPTransparan("Mat_URP_ThickBillowSmoke", _teksturAsapTebalCache);
        return _materialAsapRuntimeCache;
    }

    public static Material AmbilMaterialApiRuntime()
    {
        if (_materialApiRuntimeCache != null)
            return _materialApiRuntimeCache;

        if (_teksturApiHalusCache == null)
        {
            _teksturApiHalusCache = BuatTeksturCahayaApiHalus(96);
        }

        _materialApiRuntimeCache = BuatMaterialPartikelURPTransparan("Mat_URP_FireFlameSoft", _teksturApiHalusCache);
        return _materialApiRuntimeCache;
    }

    private static Material BuatMaterialPartikelURPTransparan(string namaMat, Texture2D tekstur)
    {
        Material mat = null;

        RenderPipelineAsset activePipe = GraphicsSettings.currentRenderPipeline;
        if (activePipe != null && activePipe.defaultParticleMaterial != null)
        {
            mat = new Material(activePipe.defaultParticleMaterial);
        }
        else
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh != null) mat = new Material(sh);
        }

        if (mat == null) return null;

        mat.name = namaMat;
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;

        if (tekstur != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tekstur);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tekstur);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

        return mat;
    }

    /// <summary>
    /// Menghasilkan tekstur gumpalan asap awan berlapis (multi-lobe FBM cloud puff)
    /// sehingga setiap partikel tampak bertekstur gumpalan asap pekat alami (bukan titik bundar polos).
    /// </summary>
    public static Texture2D BuatTeksturGumpalanAsapTebal(int resolusi)
    {
        Texture2D tex = new Texture2D(resolusi, resolusi, TextureFormat.RGBA32, false);
        tex.name = "Tex_ProceduralThickSmokePuff";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Vector2[] pusatGumpal = new Vector2[]
        {
            new Vector2(0.50f, 0.50f),
            new Vector2(0.37f, 0.46f),
            new Vector2(0.63f, 0.48f),
            new Vector2(0.46f, 0.63f),
            new Vector2(0.55f, 0.37f)
        };
        float[] radiusGumpal = new float[] { 0.42f, 0.31f, 0.30f, 0.30f, 0.29f };

        for (int y = 0; y < resolusi; y++)
        {
            float v = (y + 0.5f) / resolusi;
            for (int x = 0; x < resolusi; x++)
            {
                float u = (x + 0.5f) / resolusi;
                Vector2 uv = new Vector2(u, v);

                // Gabungan beberapa bulatan gumpalan awan
                float kepadatanDasar = 0f;
                for (int i = 0; i < pusatGumpal.Length; i++)
                {
                    float d = Vector2.Distance(uv, pusatGumpal[i]) / radiusGumpal[i];
                    float puff = 1f - Mathf.SmoothStep(0.15f, 1.0f, d);
                    kepadatanDasar = 1f - (1f - kepadatanDasar) * (1f - puff * 0.78f);
                }

                // Mask batas tepi luar agar tidak pernah membentuk garis kotak
                float jarakTengah = Vector2.Distance(uv, new Vector2(0.5f, 0.5f)) * 2f;
                float maskTepi = 1f - Mathf.SmoothStep(0.62f, 0.98f, jarakTengah);

                // Noise FBM 3 oktaf untuk tekstur serat asap pekat
                float fbm =
                    0.55f * Mathf.PerlinNoise(u * 3.8f + 11.3f, v * 3.8f + 7.1f) +
                    0.30f * Mathf.PerlinNoise(u * 7.9f + 23.7f, v * 7.9f + 19.4f) +
                    0.15f * Mathf.PerlinNoise(u * 15.5f + 41.2f, v * 15.5f + 31.8f);

                float alpha = Mathf.Clamp01(kepadatanDasar * maskTepi * Mathf.Lerp(0.68f, 1.28f, fbm));
                // Sedikit gradasi terang-gelap internal agar gumpalan asap terasa 3D/bervolume
                float shade = Mathf.Lerp(0.72f, 1.0f, fbm * 0.65f + v * 0.35f);

                tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
            }
        }

        tex.Apply(false, false);
        return tex;
    }

    public static Texture2D BuatTeksturCahayaApiHalus(int resolusi)
    {
        Texture2D tex = new Texture2D(resolusi, resolusi, TextureFormat.RGBA32, false);
        tex.name = "Tex_ProceduralSoftFlame";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < resolusi; y++)
        {
            float v = (y + 0.5f) / resolusi;
            for (int x = 0; x < resolusi; x++)
            {
                float u = (x + 0.5f) / resolusi;
                float dx = (u - 0.5f) * 2.15f;
                float dy = (v - 0.46f) * 1.85f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Mathf.PerlinNoise(u * 5.2f + 4.1f, v * 6.8f + 9.3f);
                float a = (1f - Mathf.SmoothStep(0.05f, 0.96f, r)) * Mathf.Lerp(0.78f, 1.15f, n);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
        }

        tex.Apply(false, false);
        return tex;
    }
}
