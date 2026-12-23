using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Spawner & pembuat model 3D Low-Poly binatang hutan (Rusa, Kelinci, Rubah, & Burung)
/// lengkap dengan material URP Lit, pivot animasi kaki/kepala/ekor/sayap, serta AI jelajah.
/// </summary>
public static class ForestWildlifeSpawner
{
    public const string NamaContainerBinatang = "Container_Binatang_Hutan";

    private static readonly Dictionary<Color32, Material> _cacheMaterial = new Dictionary<Color32, Material>();
    private static readonly Dictionary<Color32, Material> _cacheMaterialUnlit = new Dictionary<Color32, Material>();

    private static Font _fontPenanda;
    private static Sprite _spriteKotakPenanda;
    private static Sprite _spriteBorderPenanda;
    private static Sprite _spriteIkonSelamatkan;
    private static Sprite _spriteIkonBuas;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _cacheMaterial.Clear();
        _cacheMaterialUnlit.Clear();
        _fontPenanda = null;
        _spriteKotakPenanda = null;
        _spriteBorderPenanda = null;
        _spriteIkonSelamatkan = null;
        _spriteIkonBuas = null;
    }

    public static void SpawnSemuaBinatangDiMap()
    {
        BersihkanBinatangLama();
        ForestAnimalAI.ResetCounterHewanDiselamatkan();

        Terrain[] daftarTerrain = Terrain.activeTerrains;
        if (daftarTerrain == null || daftarTerrain.Length == 0)
        {
            daftarTerrain = UnityEngine.Object.FindObjectsByType<Terrain>();
        }
        if (daftarTerrain == null || daftarTerrain.Length == 0)
            return;

        HitungBatasMap(daftarTerrain, out float minX, out float maxX, out float minZ, out float maxZ);
        float permukaanAirY = AmbilPermukaanAirSungai();
        Vector3 posPlayer = AmbilPosisiPlayer();

        GameObject container = new GameObject(NamaContainerBinatang);
        container.transform.position = Vector3.zero;
        container.transform.rotation = Quaternion.identity;

        System.Random rng = new System.Random(
            Guid.NewGuid().GetHashCode() ^ Environment.TickCount ^ (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF)
        );

        // Titik acuan sekitar Posko / Desa agar pemain langsung menjumpai satwa hutan sejak awal
        Vector2 pusatPosko = new Vector2(posPlayer.x, posPlayer.z);
        Vector2 pusatDesa = CariPusatObjek("Desa", "desa", pusatPosko + new Vector2(36f, -24f));
        Vector2 pusatTower = CariPusatObjek("WaterTower", "Water Tower", pusatPosko + new Vector2(-34f, 32f));

        // 1. Spawn 6 Rusa Hutan (Bisa Diselamatkan - Penanda Hijau)
        for (int i = 0; i < 6; i++)
        {
            Vector2 target = i < 2
                ? pusatPosko + AcakArah(rng, 22f, 44f)
                : (i < 4 ? pusatDesa + AcakArah(rng, 20f, 48f) : AcakDalamBatas(rng, minX, maxX, minZ, maxZ));

            Vector3 posSpawn = CariTitikDaratanAman(rng, daftarTerrain, target, minX, maxX, minZ, maxZ, permukaanAirY, posPlayer, 10f);
            bool bertanduk = (i % 2 == 0);
            GameObject rusa = BuatModelRusa(i + 1, bertanduk, posSpawn, (float)(rng.NextDouble() * 360.0), container.transform);
            ForestAnimalAI ai = rusa.GetComponent<ForestAnimalAI>();
            ai.Konfigurasi(JenisBinatang.Rusa, posSpawn, 28f, minX, maxX, minZ, maxZ, permukaanAirY, 2.3f, 7.8f, 0f, "Rusa Hutan", false);
            PasangPenandaStatusHewan(rusa, ai, 2.05f);
        }

        // 2. Spawn 7 Kelinci Hutan (Bisa Diselamatkan - Penanda Hijau)
        for (int i = 0; i < 7; i++)
        {
            Vector2 target = i < 3
                ? pusatPosko + AcakArah(rng, 11f, 28f)
                : (i < 5 ? pusatDesa + AcakArah(rng, 14f, 36f) : AcakDalamBatas(rng, minX, maxX, minZ, maxZ));

            Vector3 posSpawn = CariTitikDaratanAman(rng, daftarTerrain, target, minX, maxX, minZ, maxZ, permukaanAirY, posPlayer, 7f);
            GameObject kelinci = BuatModelKelinci(i + 1, posSpawn, (float)(rng.NextDouble() * 360.0), container.transform);
            ForestAnimalAI ai = kelinci.GetComponent<ForestAnimalAI>();
            ai.Konfigurasi(JenisBinatang.Kelinci, posSpawn, 18f, minX, maxX, minZ, maxZ, permukaanAirY, 2.6f, 6.6f, 0f, "Kelinci Hutan", false);
            PasangPenandaStatusHewan(kelinci, ai, 0.95f);
        }

        // 3. Spawn 3 Rubah Hutan (Bisa Diselamatkan - Penanda Hijau)
        for (int i = 0; i < 3; i++)
        {
            Vector2 target = i == 0
                ? pusatTower + AcakArah(rng, 16f, 34f)
                : AcakDalamBatas(rng, minX, maxX, minZ, maxZ);

            Vector3 posSpawn = CariTitikDaratanAman(rng, daftarTerrain, target, minX, maxX, minZ, maxZ, permukaanAirY, posPlayer, 12f);
            GameObject rubah = BuatModelRubah(i + 1, posSpawn, (float)(rng.NextDouble() * 360.0), container.transform);
            ForestAnimalAI ai = rubah.GetComponent<ForestAnimalAI>();
            ai.Konfigurasi(JenisBinatang.Rubah, posSpawn, 26f, minX, maxX, minZ, maxZ, permukaanAirY, 3.0f, 8.2f, 0f, "Rubah Hutan", false);
            PasangPenandaStatusHewan(rubah, ai, 1.25f);
        }

        // 4. Spawn 6 Burung Hutan (Bisa Diselamatkan - Penanda Hijau)
        for (int i = 0; i < 6; i++)
        {
            Vector2 pusatOrbit = i < 2
                ? pusatPosko + AcakArah(rng, 6f, 24f)
                : (i < 4 ? pusatDesa + AcakArah(rng, 6f, 24f) : AcakDalamBatas(rng, minX, maxX, minZ, maxZ));

            float tinggiTanah = CobaSampleTinggi(daftarTerrain, pusatOrbit.x, pusatOrbit.y, out float h) ? h : 10f;
            float tinggiTerbang = 11f + (float)rng.NextDouble() * 13f;
            Vector3 posAwal = new Vector3(pusatOrbit.x, Mathf.Max(permukaanAirY + 9f, tinggiTanah + tinggiTerbang), pusatOrbit.y);

            GameObject burung = BuatModelBurung(i + 1, i % 3, posAwal, (float)(rng.NextDouble() * 360.0), container.transform);
            ForestAnimalAI ai = burung.GetComponent<ForestAnimalAI>();
            ai.Konfigurasi(JenisBinatang.Burung, posAwal, 18f + (float)rng.NextDouble() * 18f, minX, maxX, minZ, maxZ, permukaanAirY, 6.2f + (float)rng.NextDouble() * 2.4f, 9f, tinggiTerbang, "Burung Hutan", false);
            PasangPenandaStatusHewan(burung, ai, 0.85f);
        }

        // 5. Spawn 3 Serigala Liar (HEWAN BUAS - Jauh dari Desa - Penanda Merah - Bisa memanggil kawanan!)
        for (int i = 0; i < 3; i++)
        {
            Vector2 target = AcakDalamBatasJauhDariDesa(rng, minX, maxX, minZ, maxZ, pusatDesa, 95f);

            Vector3 posSpawn = CariTitikDaratanAman(rng, daftarTerrain, target, minX, maxX, minZ, maxZ, permukaanAirY, posPlayer, 28f);
            GameObject serigala = BuatModelSerigala(i + 1, posSpawn, (float)(rng.NextDouble() * 360.0), container.transform);
            ForestAnimalAI ai = serigala.GetComponent<ForestAnimalAI>();
            ai.Konfigurasi(JenisBinatang.Serigala, posSpawn, 28f, minX, maxX, minZ, maxZ, permukaanAirY, 3.0f, 9.2f, 0f, "Serigala Liar", true);
            PasangPenandaStatusHewan(serigala, ai, 1.45f);
        }

        // 6. Spawn 2 Beruang Hutan (HEWAN BUAS - Jauh dari Desa - Penanda Merah - Pengejar Ganas!)
        for (int i = 0; i < 2; i++)
        {
            Vector2 target = AcakDalamBatasJauhDariDesa(rng, minX, maxX, minZ, maxZ, pusatDesa, 105f);

            Vector3 posSpawn = CariTitikDaratanAman(rng, daftarTerrain, target, minX, maxX, minZ, maxZ, permukaanAirY, posPlayer, 32f);
            GameObject beruang = BuatModelBeruang(i + 1, posSpawn, (float)(rng.NextDouble() * 360.0), container.transform);
            ForestAnimalAI ai = beruang.GetComponent<ForestAnimalAI>();
            ai.Konfigurasi(JenisBinatang.Beruang, posSpawn, 26f, minX, maxX, minZ, maxZ, permukaanAirY, 2.3f, 8.2f, 0f, "Beruang Hutan", true);
            PasangPenandaStatusHewan(beruang, ai, 2.15f);
        }
    }

    /// <summary>
    /// Memunculkan kawanan serigala tambahan keluar dari hutan sekitar ketika serigala pengintai melolong!
    /// </summary>
    public static void SpawnKawananSerigalaTambahan(
        Vector3 pusatSerigala,
        Vector3 posisiPemain,
        int jumlahTambahan,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        float permukaanAirY)
    {
        if (jumlahTambahan <= 0) return;

        Terrain[] daftarTerrain = Terrain.activeTerrains;
        if (daftarTerrain == null || daftarTerrain.Length == 0)
        {
            daftarTerrain = UnityEngine.Object.FindObjectsByType<Terrain>();
        }
        if (daftarTerrain == null || daftarTerrain.Length == 0) return;

        GameObject container = GameObject.Find(NamaContainerBinatang);
        Transform parent = container != null ? container.transform : null;

        Vector2 pusatDesa = DayCycleEconomyManager.Instance != null
            ? new Vector2(DayCycleEconomyManager.Instance.PusatDesa.x, DayCycleEconomyManager.Instance.PusatDesa.z)
            : new Vector2(-198f, 182f);

        System.Random rng = new System.Random(
            Guid.NewGuid().GetHashCode() ^ Environment.TickCount ^ (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF)
        );

        Vector3 arahDasar = pusatSerigala - posisiPemain;
        arahDasar.y = 0f;
        float sudutDasar = arahDasar.sqrMagnitude > 0.01f
            ? Mathf.Atan2(arahDasar.z, arahDasar.x)
            : 0f;

        for (int i = 0; i < jumlahTambahan; i++)
        {
            // Sebar serigala tambahan di sisi kiri, kanan, dan belakang arah pengintai agar langsung mengepung!
            float offsetSudut = ((i % 2 == 0) ? 1f : -1f) * (0.65f + (i * 0.45f));
            float sudut = sudutDasar + offsetSudut;
            float jarak = 13f + (float)rng.NextDouble() * 7f;
            Vector2 kandidat = new Vector2(
                Mathf.Clamp(posisiPemain.x + Mathf.Cos(sudut) * jarak, minX, maxX),
                Mathf.Clamp(posisiPemain.z + Mathf.Sin(sudut) * jarak, minZ, maxZ)
            );

            // Pastikan tidak spawn di dalam Desa
            if ((kandidat - pusatDesa).sqrMagnitude < 55f * 55f)
            {
                Vector2 jauh = (kandidat - pusatDesa).normalized;
                kandidat = pusatDesa + jauh * 60f;
            }

            Vector3 posSpawn = CariTitikDaratanAman(rng, daftarTerrain, kandidat, minX, maxX, minZ, maxZ, permukaanAirY, posisiPemain, 9.5f);
            float yawMenghadapPemain = Mathf.Atan2(posisiPemain.x - posSpawn.x, posisiPemain.z - posSpawn.z) * Mathf.Rad2Deg;

            GameObject serigalaBaru = BuatModelSerigala(100 + i + UnityEngine.Random.Range(1, 900), posSpawn, yawMenghadapPemain, parent);
            ForestAnimalAI ai = serigalaBaru.GetComponent<ForestAnimalAI>();
            ai.Konfigurasi(JenisBinatang.Serigala, posSpawn, 34f, minX, maxX, minZ, maxZ, permukaanAirY, 3.0f, 9.4f, 0f, "Serigala Kawanan", true);
            ai.TandaiSebagaiAnggotaKawanan(offsetSudut * Mathf.Rad2Deg);
            PasangPenandaStatusHewan(serigalaBaru, ai, 1.45f);
        }
    }

    public static void BersihkanBinatangLama()
    {
        GameObject lama = GameObject.Find(NamaContainerBinatang);
        if (lama != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(lama);
            else UnityEngine.Object.DestroyImmediate(lama);
        }
    }

    // =========================================================================
    // PEMBUAT MODEL 3D LOW-POLY (RUSA, KELINCI, RUBAH, BURUNG)
    // =========================================================================

    private static GameObject BuatModelRusa(int nomor, bool bertanduk, Vector3 posisi, float yaw, Transform parent)
    {
        GameObject root = new GameObject($"Binatang_Rusa_{nomor}");
        root.transform.SetParent(parent, false);
        root.transform.position = posisi;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        // Proporsional terhadap skala dunia & karakter pemain (tinggi Player 3.7m)
        root.transform.localScale = Vector3.one * 1.85f;

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.85f, 0.05f);
        col.size = new Vector3(0.55f, 1.45f, 1.35f);

        ForestAnimalAI ai = root.AddComponent<ForestAnimalAI>();
        Transform badan = BuatPivot("BadanPivot", root.transform, Vector3.zero);
        ai.badanPivot = badan;

        Material matCoklat = AmbilMaterial(new Color(0.56f, 0.35f, 0.19f, 1f));
        Material matPerut = AmbilMaterial(new Color(0.86f, 0.77f, 0.63f, 1f));
        Material matKuku = AmbilMaterial(new Color(0.16f, 0.14f, 0.12f, 1f));
        Material matMata = AmbilMaterial(new Color(0.08f, 0.08f, 0.09f, 1f));
        Material matTanduk = AmbilMaterial(new Color(0.72f, 0.62f, 0.46f, 1f));
        Material matEkor = AmbilMaterial(new Color(0.95f, 0.94f, 0.90f, 1f));

        // Tubuh & perut
        BuatBagian(PrimitiveType.Cube, "Tubuh", badan, new Vector3(0f, 0.88f, 0f), Vector3.zero, new Vector3(0.46f, 0.46f, 1.05f), matCoklat);
        BuatBagian(PrimitiveType.Cube, "Perut", badan, new Vector3(0f, 0.68f, 0f), Vector3.zero, new Vector3(0.36f, 0.12f, 0.86f), matPerut);

        // Leher & Kepala
        Transform kepala = BuatPivot("KepalaPivot", badan, new Vector3(0f, 1.04f, 0.44f));
        ai.kepalaPivot = kepala;
        BuatBagian(PrimitiveType.Cube, "Leher", kepala, new Vector3(0f, 0.22f, 0.08f), new Vector3(22f, 0f, 0f), new Vector3(0.22f, 0.48f, 0.24f), matCoklat);
        BuatBagian(PrimitiveType.Cube, "Kepala", kepala, new Vector3(0f, 0.46f, 0.22f), Vector3.zero, new Vector3(0.26f, 0.24f, 0.34f), matCoklat);
        BuatBagian(PrimitiveType.Cube, "Moncong", kepala, new Vector3(0f, 0.41f, 0.42f), Vector3.zero, new Vector3(0.16f, 0.14f, 0.16f), matPerut);
        BuatBagian(PrimitiveType.Cube, "Hidung", kepala, new Vector3(0f, 0.44f, 0.50f), Vector3.zero, new Vector3(0.08f, 0.06f, 0.05f), matKuku);
        BuatBagian(PrimitiveType.Cube, "MataKiri", kepala, new Vector3(-0.135f, 0.50f, 0.28f), Vector3.zero, new Vector3(0.03f, 0.05f, 0.05f), matMata);
        BuatBagian(PrimitiveType.Cube, "MataKanan", kepala, new Vector3(0.135f, 0.50f, 0.28f), Vector3.zero, new Vector3(0.03f, 0.05f, 0.05f), matMata);
        BuatBagian(PrimitiveType.Cube, "TelingaKiri", kepala, new Vector3(-0.16f, 0.60f, 0.12f), new Vector3(-12f, 0f, 28f), new Vector3(0.06f, 0.18f, 0.10f), matCoklat);
        BuatBagian(PrimitiveType.Cube, "TelingaKanan", kepala, new Vector3(0.16f, 0.60f, 0.12f), new Vector3(-12f, 0f, -28f), new Vector3(0.06f, 0.18f, 0.10f), matCoklat);

        if (bertanduk)
        {
            BuatBagian(PrimitiveType.Cube, "TandukKiri", kepala, new Vector3(-0.10f, 0.72f, 0.18f), new Vector3(-10f, 0f, 18f), new Vector3(0.04f, 0.34f, 0.04f), matTanduk);
            BuatBagian(PrimitiveType.Cube, "CabangKiri", kepala, new Vector3(-0.16f, 0.80f, 0.24f), new Vector3(32f, 0f, 35f), new Vector3(0.03f, 0.18f, 0.03f), matTanduk);
            BuatBagian(PrimitiveType.Cube, "TandukKanan", kepala, new Vector3(0.10f, 0.72f, 0.18f), new Vector3(-10f, 0f, -18f), new Vector3(0.04f, 0.34f, 0.04f), matTanduk);
            BuatBagian(PrimitiveType.Cube, "CabangKanan", kepala, new Vector3(0.16f, 0.80f, 0.24f), new Vector3(32f, 0f, -35f), new Vector3(0.03f, 0.18f, 0.03f), matTanduk);
        }

        // Ekor
        Transform ekor = BuatPivot("EkorPivot", badan, new Vector3(0f, 0.96f, -0.52f));
        ai.ekorPivot = ekor;
        BuatBagian(PrimitiveType.Cube, "Ekor", ekor, new Vector3(0f, 0.02f, -0.08f), new Vector3(-28f, 0f, 0f), new Vector3(0.11f, 0.16f, 0.12f), matEkor);

        // 4 Kaki
        ai.kakiDepanKiri = BuatKaki("KakiDK", badan, new Vector3(-0.15f, 0.68f, 0.36f), 0.68f, 0.10f, matCoklat, matKuku);
        ai.kakiDepanKanan = BuatKaki("KakiDKa", badan, new Vector3(0.15f, 0.68f, 0.36f), 0.68f, 0.10f, matCoklat, matKuku);
        ai.kakiBelakangKiri = BuatKaki("KakiBK", badan, new Vector3(-0.15f, 0.68f, -0.36f), 0.68f, 0.11f, matCoklat, matKuku);
        ai.kakiBelakangKanan = BuatKaki("KakiBKa", badan, new Vector3(0.15f, 0.68f, -0.36f), 0.68f, 0.11f, matCoklat, matKuku);

        return root;
    }

    private static GameObject BuatModelKelinci(int nomor, Vector3 posisi, float yaw, Transform parent)
    {
        GameObject root = new GameObject($"Binatang_Kelinci_{nomor}");
        root.transform.SetParent(parent, false);
        root.transform.position = posisi;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        // Proporsional terhadap skala dunia (tinggi Player 3.7m) agar kelinci tetap mungil namun jelas terlihat
        root.transform.localScale = Vector3.one * 1.55f;

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.26f, 0f);
        col.size = new Vector3(0.32f, 0.45f, 0.52f);

        ForestAnimalAI ai = root.AddComponent<ForestAnimalAI>();
        Transform badan = BuatPivot("BadanPivot", root.transform, Vector3.zero);
        ai.badanPivot = badan;

        Material matBulu = AmbilMaterial(nomor % 2 == 0 ? new Color(0.84f, 0.76f, 0.64f, 1f) : new Color(0.68f, 0.56f, 0.44f, 1f));
        Material matPutih = AmbilMaterial(new Color(0.96f, 0.95f, 0.93f, 1f));
        Material matHidung = AmbilMaterial(new Color(0.95f, 0.62f, 0.65f, 1f));
        Material matMata = AmbilMaterial(new Color(0.08f, 0.08f, 0.09f, 1f));

        BuatBagian(PrimitiveType.Cube, "Tubuh", badan, new Vector3(0f, 0.22f, 0f), new Vector3(-8f, 0f, 0f), new Vector3(0.26f, 0.24f, 0.40f), matBulu);

        Transform kepala = BuatPivot("KepalaPivot", badan, new Vector3(0f, 0.30f, 0.18f));
        ai.kepalaPivot = kepala;
        BuatBagian(PrimitiveType.Cube, "Kepala", kepala, new Vector3(0f, 0.05f, 0.08f), Vector3.zero, new Vector3(0.20f, 0.18f, 0.22f), matBulu);
        BuatBagian(PrimitiveType.Cube, "Hidung", kepala, new Vector3(0f, 0.03f, 0.20f), Vector3.zero, new Vector3(0.06f, 0.05f, 0.04f), matHidung);
        BuatBagian(PrimitiveType.Cube, "MataKiri", kepala, new Vector3(-0.105f, 0.07f, 0.11f), Vector3.zero, new Vector3(0.025f, 0.04f, 0.04f), matMata);
        BuatBagian(PrimitiveType.Cube, "MataKanan", kepala, new Vector3(0.105f, 0.07f, 0.11f), Vector3.zero, new Vector3(0.025f, 0.04f, 0.04f), matMata);
        BuatBagian(PrimitiveType.Cube, "TelingaKiri", kepala, new Vector3(-0.06f, 0.22f, 0.03f), new Vector3(-10f, 0f, 8f), new Vector3(0.05f, 0.22f, 0.06f), matBulu);
        BuatBagian(PrimitiveType.Cube, "TelingaKanan", kepala, new Vector3(0.06f, 0.22f, 0.03f), new Vector3(-10f, 0f, -8f), new Vector3(0.05f, 0.22f, 0.06f), matBulu);

        Transform ekor = BuatPivot("EkorPivot", badan, new Vector3(0f, 0.20f, -0.21f));
        ai.ekorPivot = ekor;
        BuatBagian(PrimitiveType.Cube, "EkorKapas", ekor, Vector3.zero, Vector3.zero, new Vector3(0.11f, 0.11f, 0.11f), matPutih);

        ai.kakiDepanKiri = BuatKaki("KakiDK", badan, new Vector3(-0.09f, 0.13f, 0.13f), 0.13f, 0.06f, matBulu, matPutih);
        ai.kakiDepanKanan = BuatKaki("KakiDKa", badan, new Vector3(0.09f, 0.13f, 0.13f), 0.13f, 0.06f, matBulu, matPutih);
        ai.kakiBelakangKiri = BuatKaki("KakiBK", badan, new Vector3(-0.10f, 0.14f, -0.12f), 0.14f, 0.08f, matBulu, matPutih);
        ai.kakiBelakangKanan = BuatKaki("KakiBKa", badan, new Vector3(0.10f, 0.14f, -0.12f), 0.14f, 0.08f, matBulu, matPutih);

        return root;
    }

    private static GameObject BuatModelRubah(int nomor, Vector3 posisi, float yaw, Transform parent)
    {
        GameObject root = new GameObject($"Binatang_Rubah_{nomor}");
        root.transform.SetParent(parent, false);
        root.transform.position = posisi;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        // Proporsional terhadap skala dunia (tinggi Player 3.7m)
        root.transform.localScale = Vector3.one * 1.75f;

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.42f, 0f);
        col.size = new Vector3(0.42f, 0.72f, 0.95f);

        ForestAnimalAI ai = root.AddComponent<ForestAnimalAI>();
        Transform badan = BuatPivot("BadanPivot", root.transform, Vector3.zero);
        ai.badanPivot = badan;

        Material matOranye = AmbilMaterial(new Color(0.86f, 0.36f, 0.12f, 1f));
        Material matPutih = AmbilMaterial(new Color(0.95f, 0.93f, 0.88f, 1f));
        Material matGelap = AmbilMaterial(new Color(0.14f, 0.13f, 0.13f, 1f));

        BuatBagian(PrimitiveType.Cube, "Tubuh", badan, new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.32f, 0.28f, 0.72f), matOranye);
        BuatBagian(PrimitiveType.Cube, "DadaPutih", badan, new Vector3(0f, 0.40f, 0.32f), Vector3.zero, new Vector3(0.24f, 0.22f, 0.14f), matPutih);

        Transform kepala = BuatPivot("KepalaPivot", badan, new Vector3(0f, 0.50f, 0.34f));
        ai.kepalaPivot = kepala;
        BuatBagian(PrimitiveType.Cube, "Kepala", kepala, new Vector3(0f, 0.05f, 0.12f), Vector3.zero, new Vector3(0.24f, 0.20f, 0.24f), matOranye);
        BuatBagian(PrimitiveType.Cube, "Moncong", kepala, new Vector3(0f, 0.01f, 0.27f), Vector3.zero, new Vector3(0.12f, 0.10f, 0.14f), matPutih);
        BuatBagian(PrimitiveType.Cube, "Hidung", kepala, new Vector3(0f, 0.03f, 0.35f), Vector3.zero, new Vector3(0.05f, 0.04f, 0.04f), matGelap);
        BuatBagian(PrimitiveType.Cube, "MataKiri", kepala, new Vector3(-0.125f, 0.08f, 0.16f), Vector3.zero, new Vector3(0.025f, 0.04f, 0.04f), matGelap);
        BuatBagian(PrimitiveType.Cube, "MataKanan", kepala, new Vector3(0.125f, 0.08f, 0.16f), Vector3.zero, new Vector3(0.025f, 0.04f, 0.04f), matGelap);
        BuatBagian(PrimitiveType.Cube, "TelingaKiri", kepala, new Vector3(-0.08f, 0.19f, 0.08f), new Vector3(0f, 0f, 10f), new Vector3(0.07f, 0.13f, 0.06f), matGelap);
        BuatBagian(PrimitiveType.Cube, "TelingaKanan", kepala, new Vector3(0.08f, 0.19f, 0.08f), new Vector3(0f, 0f, -10f), new Vector3(0.07f, 0.13f, 0.06f), matGelap);

        Transform ekor = BuatPivot("EkorPivot", badan, new Vector3(0f, 0.45f, -0.36f));
        ai.ekorPivot = ekor;
        BuatBagian(PrimitiveType.Cube, "PangkalEkor", ekor, new Vector3(0f, 0.02f, -0.18f), new Vector3(12f, 0f, 0f), new Vector3(0.16f, 0.16f, 0.34f), matOranye);
        BuatBagian(PrimitiveType.Cube, "UjungEkor", ekor, new Vector3(0f, 0.05f, -0.37f), new Vector3(12f, 0f, 0f), new Vector3(0.13f, 0.13f, 0.14f), matPutih);

        ai.kakiDepanKiri = BuatKaki("KakiDK", badan, new Vector3(-0.11f, 0.32f, 0.24f), 0.32f, 0.075f, matOranye, matGelap);
        ai.kakiDepanKanan = BuatKaki("KakiDKa", badan, new Vector3(0.11f, 0.32f, 0.24f), 0.32f, 0.075f, matOranye, matGelap);
        ai.kakiBelakangKiri = BuatKaki("KakiBK", badan, new Vector3(-0.11f, 0.32f, -0.24f), 0.32f, 0.08f, matOranye, matGelap);
        ai.kakiBelakangKanan = BuatKaki("KakiBKa", badan, new Vector3(0.11f, 0.32f, -0.24f), 0.32f, 0.08f, matOranye, matGelap);

        return root;
    }

    private static GameObject BuatModelBurung(int nomor, int variasiWarna, Vector3 posisi, float yaw, Transform parent)
    {
        GameObject root = new GameObject($"Binatang_Burung_{nomor}");
        root.transform.SetParent(parent, false);
        root.transform.position = posisi;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        // Proporsional terhadap skala dunia agar jelas terlihat terbang di atas kanopi hutan
        root.transform.localScale = Vector3.one * 1.70f;

        ForestAnimalAI ai = root.AddComponent<ForestAnimalAI>();
        Transform badan = BuatPivot("BadanPivot", root.transform, Vector3.zero);
        ai.badanPivot = badan;

        Color warnaUtama = variasiWarna == 0
            ? new Color(0.24f, 0.62f, 0.88f, 1f)
            : (variasiWarna == 1 ? new Color(0.92f, 0.68f, 0.20f, 1f) : new Color(0.24f, 0.74f, 0.48f, 1f));
        Material matBulu = AmbilMaterial(warnaUtama);
        Material matDada = AmbilMaterial(new Color(0.96f, 0.94f, 0.86f, 1f));
        Material matParuh = AmbilMaterial(new Color(0.96f, 0.56f, 0.12f, 1f));

        BuatBagian(PrimitiveType.Cube, "Tubuh", badan, Vector3.zero, Vector3.zero, new Vector3(0.20f, 0.18f, 0.38f), matBulu);
        BuatBagian(PrimitiveType.Cube, "Dada", badan, new Vector3(0f, -0.04f, 0.04f), Vector3.zero, new Vector3(0.16f, 0.11f, 0.28f), matDada);
        BuatBagian(PrimitiveType.Cube, "Kepala", badan, new Vector3(0f, 0.07f, 0.22f), Vector3.zero, new Vector3(0.14f, 0.14f, 0.16f), matBulu);
        BuatBagian(PrimitiveType.Cube, "Paruh", badan, new Vector3(0f, 0.05f, 0.34f), Vector3.zero, new Vector3(0.05f, 0.04f, 0.11f), matParuh);
        BuatBagian(PrimitiveType.Cube, "Ekor", badan, new Vector3(0f, 0.02f, -0.28f), new Vector3(10f, 0f, 0f), new Vector3(0.16f, 0.03f, 0.22f), matBulu);

        Transform sayapKiri = BuatPivot("SayapKiriPivot", badan, new Vector3(-0.10f, 0.04f, 0.02f));
        Transform sayapKanan = BuatPivot("SayapKananPivot", badan, new Vector3(0.10f, 0.04f, 0.02f));
        ai.sayapKiriPivot = sayapKiri;
        ai.sayapKananPivot = sayapKanan;

        BuatBagian(PrimitiveType.Cube, "SayapKiri", sayapKiri, new Vector3(-0.24f, 0f, -0.02f), Vector3.zero, new Vector3(0.48f, 0.03f, 0.22f), matBulu);
        BuatBagian(PrimitiveType.Cube, "SayapKanan", sayapKanan, new Vector3(0.24f, 0f, -0.02f), Vector3.zero, new Vector3(0.48f, 0.03f, 0.22f), matBulu);

        return root;
    }

    private static GameObject BuatModelSerigala(int nomor, Vector3 posisi, float yaw, Transform parent)
    {
        GameObject root = new GameObject($"Binatang_SerigalaBuas_{nomor}");
        root.transform.SetParent(parent, false);
        root.transform.position = posisi;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        root.transform.localScale = Vector3.one * 1.95f;

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.56f, 0f);
        col.size = new Vector3(0.50f, 0.98f, 1.25f);

        ForestAnimalAI ai = root.AddComponent<ForestAnimalAI>();
        Transform badan = BuatPivot("BadanPivot", root.transform, Vector3.zero);
        ai.badanPivot = badan;

        Material matAbuGelap = AmbilMaterial(new Color(0.24f, 0.25f, 0.29f, 1f));
        Material matAbuTerang = AmbilMaterial(new Color(0.62f, 0.64f, 0.68f, 1f));
        Material matCakar = AmbilMaterial(new Color(0.10f, 0.10f, 0.11f, 1f));
        Material matMataBuas = AmbilMaterialUnlit(new Color(1.0f, 0.25f, 0.14f, 1f));

        BuatBagian(PrimitiveType.Cube, "Tubuh", badan, new Vector3(0f, 0.56f, 0f), Vector3.zero, new Vector3(0.42f, 0.36f, 0.96f), matAbuGelap);
        BuatBagian(PrimitiveType.Cube, "BuluDada", badan, new Vector3(0f, 0.52f, 0.38f), Vector3.zero, new Vector3(0.36f, 0.34f, 0.24f), matAbuTerang);

        Transform kepala = BuatPivot("KepalaPivot", badan, new Vector3(0f, 0.64f, 0.44f));
        ai.kepalaPivot = kepala;
        BuatBagian(PrimitiveType.Cube, "Kepala", kepala, new Vector3(0f, 0.06f, 0.14f), Vector3.zero, new Vector3(0.30f, 0.26f, 0.30f), matAbuGelap);
        BuatBagian(PrimitiveType.Cube, "Moncong", kepala, new Vector3(0f, 0.01f, 0.34f), Vector3.zero, new Vector3(0.16f, 0.13f, 0.20f), matAbuTerang);
        BuatBagian(PrimitiveType.Cube, "Hidung", kepala, new Vector3(0f, 0.04f, 0.45f), Vector3.zero, new Vector3(0.07f, 0.05f, 0.05f), matCakar);
        BuatBagian(PrimitiveType.Cube, "MataKiri", kepala, new Vector3(-0.155f, 0.10f, 0.20f), Vector3.zero, new Vector3(0.03f, 0.045f, 0.05f), matMataBuas);
        BuatBagian(PrimitiveType.Cube, "MataKanan", kepala, new Vector3(0.155f, 0.10f, 0.20f), Vector3.zero, new Vector3(0.03f, 0.045f, 0.05f), matMataBuas);
        BuatBagian(PrimitiveType.Cube, "TelingaKiri", kepala, new Vector3(-0.10f, 0.24f, 0.10f), new Vector3(0f, 0f, 10f), new Vector3(0.08f, 0.16f, 0.07f), matAbuGelap);
        BuatBagian(PrimitiveType.Cube, "TelingaKanan", kepala, new Vector3(0.10f, 0.24f, 0.10f), new Vector3(0f, 0f, -10f), new Vector3(0.08f, 0.16f, 0.07f), matAbuGelap);

        Transform ekor = BuatPivot("EkorPivot", badan, new Vector3(0f, 0.58f, -0.48f));
        ai.ekorPivot = ekor;
        BuatBagian(PrimitiveType.Cube, "Ekor", ekor, new Vector3(0f, -0.02f, -0.22f), new Vector3(-18f, 0f, 0f), new Vector3(0.14f, 0.14f, 0.42f), matAbuGelap);

        ai.kakiDepanKiri = BuatKaki("KakiDK", badan, new Vector3(-0.14f, 0.42f, 0.34f), 0.42f, 0.095f, matAbuGelap, matCakar);
        ai.kakiDepanKanan = BuatKaki("KakiDKa", badan, new Vector3(0.14f, 0.42f, 0.34f), 0.42f, 0.095f, matAbuGelap, matCakar);
        ai.kakiBelakangKiri = BuatKaki("KakiBK", badan, new Vector3(-0.14f, 0.42f, -0.34f), 0.42f, 0.10f, matAbuGelap, matCakar);
        ai.kakiBelakangKanan = BuatKaki("KakiBKa", badan, new Vector3(0.14f, 0.42f, -0.34f), 0.42f, 0.10f, matAbuGelap, matCakar);

        return root;
    }

    private static GameObject BuatModelBeruang(int nomor, Vector3 posisi, float yaw, Transform parent)
    {
        GameObject root = new GameObject($"Binatang_BeruangBuas_{nomor}");
        root.transform.SetParent(parent, false);
        root.transform.position = posisi;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        root.transform.localScale = Vector3.one * 2.05f;

        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.85f, 0f);
        col.size = new Vector3(0.92f, 1.55f, 1.75f);

        ForestAnimalAI ai = root.AddComponent<ForestAnimalAI>();
        Transform badan = BuatPivot("BadanPivot", root.transform, Vector3.zero);
        ai.badanPivot = badan;

        Material matCoklatTua = AmbilMaterial(new Color(0.28f, 0.17f, 0.11f, 1f));
        Material matMoncong = AmbilMaterial(new Color(0.56f, 0.42f, 0.30f, 1f));
        Material matCakar = AmbilMaterial(new Color(0.09f, 0.08f, 0.08f, 1f));
        Material matMataBuas = AmbilMaterialUnlit(new Color(1.0f, 0.22f, 0.14f, 1f));

        BuatBagian(PrimitiveType.Cube, "Tubuh", badan, new Vector3(0f, 0.88f, 0f), Vector3.zero, new Vector3(0.84f, 0.78f, 1.46f), matCoklatTua);
        BuatBagian(PrimitiveType.Cube, "PunukBahu", badan, new Vector3(0f, 1.24f, 0.34f), Vector3.zero, new Vector3(0.76f, 0.24f, 0.56f), matCoklatTua);

        Transform kepala = BuatPivot("KepalaPivot", badan, new Vector3(0f, 1.02f, 0.70f));
        ai.kepalaPivot = kepala;
        BuatBagian(PrimitiveType.Cube, "Kepala", kepala, new Vector3(0f, 0.06f, 0.18f), Vector3.zero, new Vector3(0.54f, 0.48f, 0.48f), matCoklatTua);
        BuatBagian(PrimitiveType.Cube, "Moncong", kepala, new Vector3(0f, -0.02f, 0.46f), Vector3.zero, new Vector3(0.28f, 0.22f, 0.22f), matMoncong);
        BuatBagian(PrimitiveType.Cube, "Hidung", kepala, new Vector3(0f, 0.04f, 0.58f), Vector3.zero, new Vector3(0.11f, 0.08f, 0.06f), matCakar);
        BuatBagian(PrimitiveType.Cube, "MataKiri", kepala, new Vector3(-0.275f, 0.13f, 0.30f), Vector3.zero, new Vector3(0.03f, 0.06f, 0.06f), matMataBuas);
        BuatBagian(PrimitiveType.Cube, "MataKanan", kepala, new Vector3(0.275f, 0.13f, 0.30f), Vector3.zero, new Vector3(0.03f, 0.06f, 0.06f), matMataBuas);
        BuatBagian(PrimitiveType.Cube, "TelingaKiri", kepala, new Vector3(-0.22f, 0.34f, 0.14f), Vector3.zero, new Vector3(0.12f, 0.12f, 0.08f), matCoklatTua);
        BuatBagian(PrimitiveType.Cube, "TelingaKanan", kepala, new Vector3(0.22f, 0.34f, 0.14f), Vector3.zero, new Vector3(0.12f, 0.12f, 0.08f), matCoklatTua);

        Transform ekor = BuatPivot("EkorPivot", badan, new Vector3(0f, 0.92f, -0.74f));
        ai.ekorPivot = ekor;
        BuatBagian(PrimitiveType.Cube, "EkorPendek", ekor, new Vector3(0f, 0f, -0.06f), Vector3.zero, new Vector3(0.16f, 0.16f, 0.16f), matCoklatTua);

        ai.kakiDepanKiri = BuatKaki("KakiDK", badan, new Vector3(-0.28f, 0.56f, 0.48f), 0.56f, 0.20f, matCoklatTua, matCakar);
        ai.kakiDepanKanan = BuatKaki("KakiDKa", badan, new Vector3(0.28f, 0.56f, 0.48f), 0.56f, 0.20f, matCoklatTua, matCakar);
        ai.kakiBelakangKiri = BuatKaki("KakiBK", badan, new Vector3(-0.28f, 0.56f, -0.48f), 0.56f, 0.22f, matCoklatTua, matCakar);
        ai.kakiBelakangKanan = BuatKaki("KakiBKa", badan, new Vector3(0.28f, 0.56f, -0.48f), 0.56f, 0.22f, matCoklatTua, matCakar);

        return root;
    }

    // =========================================================================
    // PENANDA STATUS VISUAL (BISA DISELAMATKAN VS HEWAN BUAS)
    // =========================================================================

    private static void PasangPenandaStatusHewan(GameObject root, ForestAnimalAI ai, float tinggiPenanda)
    {
        if (root == null || ai == null) return;

        GameObject pivotObj = new GameObject("PenandaStatusPivot");
        pivotObj.transform.SetParent(root.transform, false);
        pivotObj.transform.localPosition = new Vector3(0f, tinggiPenanda, 0f);
        ai.penandaPivot = pivotObj.transform;

        bool buas = ai.adalahHewanBuas;
        Color warnaAksen = buas
            ? new Color(0.96f, 0.24f, 0.36f, 1f)
            : new Color(0.14f, 0.90f, 0.46f, 1f);

        // Permata 3D bercahaya di atas kepala hewan (hijau = bisa diselamatkan, merah = buas, kuning = terbius)
        GameObject permata = GameObject.CreatePrimitive(PrimitiveType.Cube);
        permata.name = "PermataPenanda";
        permata.transform.SetParent(pivotObj.transform, false);
        permata.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        permata.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        permata.transform.localScale = Vector3.one * 0.26f;

        Collider pCol = permata.GetComponent<Collider>();
        if (pCol != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(pCol);
            else UnityEngine.Object.DestroyImmediate(pCol);
        }
        MeshRenderer pMr = permata.GetComponent<MeshRenderer>();
        if (pMr != null)
        {
            pMr.sharedMaterial = AmbilMaterialUnlit(warnaAksen);
            pMr.shadowCastingMode = ShadowCastingMode.Off;
            pMr.receiveShadows = false;
        }
        ai.permataPenanda = permata.transform;
    }

    private static void BuatTeksPenanda(Transform parent, string nama, string isi, int ukuran, FontStyle gaya, Color warna, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject obj = new GameObject(nama, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;

        Text txt = obj.AddComponent<Text>();
        txt.font = _fontPenanda;
        txt.text = isi;
        txt.fontSize = ukuran;
        txt.fontStyle = gaya;
        txt.alignment = TextAnchor.MiddleLeft;
        txt.color = warna;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        Shadow sh = obj.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
        sh.effectDistance = new Vector2(1f, -1f);
    }

    private static void PastikanAsetPenandaSiap()
    {
        if (_fontPenanda == null)
        {
            _fontPenanda = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_fontPenanda == null)
            {
                _fontPenanda = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 16);
            }
        }
        if (_spriteKotakPenanda == null) _spriteKotakPenanda = BuatSpriteKotakPenanda(48, 10f, false, 0f);
        if (_spriteBorderPenanda == null) _spriteBorderPenanda = BuatSpriteKotakPenanda(48, 10f, true, 3f);
        if (_spriteIkonSelamatkan == null) _spriteIkonSelamatkan = BuatSpritePalangSelamat(48);
        if (_spriteIkonBuas == null) _spriteIkonBuas = BuatSpriteBahayaBuas(48);
    }

    private static Sprite BuatSpriteKotakPenanda(int size, float radius, bool hanyaBorder, float tebal)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = size * 0.5f;
        Vector2 innerHalf = new Vector2(half - radius - 1f, half - radius - 1f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(Mathf.Abs(x + 0.5f - half), Mathf.Abs(y + 0.5f - half));
                Vector2 q = p - innerHalf;
                float dist = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
                float aLuar = Mathf.Clamp01(0.5f - dist);
                float a = hanyaBorder ? Mathf.Clamp01(aLuar - Mathf.Clamp01(0.5f - (dist + tebal))) : aLuar;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply(false, false);
        float b = Mathf.Ceil(radius + 2f);
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    private static Sprite BuatSpritePalangSelamat(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float c = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - c);
                float dy = Mathf.Abs(y + 0.5f - c);
                bool palangV = dx <= size * 0.13f && dy <= size * 0.34f;
                bool palangH = dy <= size * 0.13f && dx <= size * 0.34f;
                tex.SetPixel(x, y, (palangV || palangH) ? Color.white : Color.clear);
            }
        }
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite BuatSpriteBahayaBuas(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 pTop = new Vector2(size * 0.5f, size * 0.88f);
        Vector2 pLeft = new Vector2(size * 0.12f, size * 0.14f);
        Vector2 pRight = new Vector2(size * 0.88f, size * 0.14f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                bool dalam = TitikDalamSegitiga(p, pTop, pLeft, pRight);
                bool tandaSeru = Mathf.Abs(p.x - size * 0.5f) <= size * 0.07f &&
                                 ((p.y >= size * 0.36f && p.y <= size * 0.64f) || (p.y >= size * 0.21f && p.y <= size * 0.29f));
                tex.SetPixel(x, y, (dalam && !tandaSeru) ? Color.white : Color.clear);
            }
        }
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static bool TitikDalamSegitiga(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (p.x - c.x) * (a.y - c.y) - (a.x - c.x) * (p.y - c.y);
        float d2 = (p.x - a.x) * (b.y - a.y) - (b.x - a.x) * (p.y - a.y);
        float d3 = (p.x - b.x) * (c.y - b.y) - (c.x - b.x) * (p.y - b.y);
        bool neg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
        bool pos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
        return !(neg && pos);
    }

    private static Material AmbilMaterialUnlit(Color warna)
    {
        Color32 key = warna;
        if (_cacheMaterialUnlit.TryGetValue(key, out Material cached) && cached != null)
            return cached;

        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");

        Material mat = new Material(sh) { name = $"Mat_UnlitBinatang_{key.r}_{key.g}_{key.b}" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", warna);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", warna);
        _cacheMaterialUnlit[key] = mat;
        return mat;
    }

    // =========================================================================
    // HELPER GEOMETRI, MATERIAL, & PENCARIAN TITIK AMAN
    // =========================================================================

    private static Transform BuatKaki(string nama, Transform parent, Vector3 posisiSendi, float panjang, float tebal, Material matUtama, Material matUjung)
    {
        Transform pivot = BuatPivot(nama, parent, posisiSendi);
        float tinggiAtas = panjang * 0.78f;
        float tinggiBawah = panjang * 0.22f;

        BuatBagian(PrimitiveType.Cube, "KakiAtas", pivot, new Vector3(0f, -tinggiAtas * 0.5f, 0f), Vector3.zero, new Vector3(tebal, tinggiAtas, tebal), matUtama);
        BuatBagian(PrimitiveType.Cube, "UjungKaki", pivot, new Vector3(0f, -tinggiAtas - tinggiBawah * 0.5f, 0f), Vector3.zero, new Vector3(tebal * 1.05f, tinggiBawah, tebal * 1.12f), matUjung);
        return pivot;
    }

    private static Transform BuatPivot(string nama, Transform parent, Vector3 localPos)
    {
        GameObject go = new GameObject(nama);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        return go.transform;
    }

    private static GameObject BuatBagian(
        PrimitiveType tipe,
        string nama,
        Transform parent,
        Vector3 localPos,
        Vector3 localEuler,
        Vector3 localScale,
        Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(tipe);
        go.name = nama;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(localEuler);
        go.transform.localScale = localScale;

        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(col);
            else UnityEngine.Object.DestroyImmediate(col);
        }

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }
        return go;
    }

    private static Material AmbilMaterial(Color warna)
    {
        Color32 key = warna;
        if (_cacheMaterial.TryGetValue(key, out Material cached) && cached != null)
            return cached;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (sh == null) sh = Shader.Find("Standard");

        Material mat = new Material(sh) { name = $"Mat_Binatang_{key.r}_{key.g}_{key.b}" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", warna);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", warna);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.18f);
        _cacheMaterial[key] = mat;
        return mat;
    }

    private static void HitungBatasMap(Terrain[] terrains, out float minX, out float maxX, out float minZ, out float maxZ)
    {
        minX = float.MaxValue;
        maxX = float.MinValue;
        minZ = float.MaxValue;
        maxZ = float.MinValue;

        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain t = terrains[i];
            if (t == null || t.terrainData == null) continue;
            Vector3 p = t.transform.position;
            Vector3 s = t.terrainData.size;
            if (p.x < minX) minX = p.x;
            if (p.x + s.x > maxX) maxX = p.x + s.x;
            if (p.z < minZ) minZ = p.z;
            if (p.z + s.z > maxZ) maxZ = p.z + s.z;
        }

        if (minX >= maxX)
        {
            minX = -200f; maxX = 200f; minZ = -200f; maxZ = 200f;
            return;
        }

        // Beri jarak aman dari sabuk hutan pembatas di tepi map
        float margin = 26f;
        if (maxX - minX > margin * 2.5f) { minX += margin; maxX -= margin; }
        if (maxZ - minZ > margin * 2.5f) { minZ += margin; maxZ -= margin; }
    }

    private static float AmbilPermukaanAirSungai()
    {
        GameObject river = GameObject.Find("RiverWater");
        if (river != null)
        {
            Collider col = river.GetComponent<Collider>();
            return col != null ? col.bounds.max.y : river.transform.position.y;
        }
        return -999f;
    }

    private static Vector3 AmbilPosisiPlayer()
    {
        PlayerMovement pm = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        return pm != null ? pm.transform.position : Vector3.zero;
    }

    private static Vector2 CariPusatObjek(string namaA, string namaB, Vector2 fallback)
    {
        GameObject go = GameObject.Find(namaA);
        if (go == null) go = GameObject.Find(namaB);
        if (go != null)
        {
            return new Vector2(go.transform.position.x, go.transform.position.z);
        }
        return fallback;
    }

    private static Vector2 AcakArah(System.Random rng, float jarakMin, float jarakMax)
    {
        float rad = (float)(rng.NextDouble() * Math.PI * 2.0);
        float d = jarakMin + (float)rng.NextDouble() * Mathf.Max(0.5f, jarakMax - jarakMin);
        return new Vector2(Mathf.Cos(rad) * d, Mathf.Sin(rad) * d);
    }

    private static Vector2 AcakDalamBatas(System.Random rng, float minX, float maxX, float minZ, float maxZ)
    {
        float x = minX + (float)rng.NextDouble() * (maxX - minX);
        float z = minZ + (float)rng.NextDouble() * (maxZ - minZ);
        return new Vector2(x, z);
    }

    private static Vector3 CariTitikDaratanAman(
        System.Random rng,
        Terrain[] terrains,
        Vector2 targetXZ,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        float permukaanAirY,
        Vector3 posPlayer,
        float jarakMinPlayer)
    {
        for (int coba = 0; coba < 28; coba++)
        {
            Vector2 offset = coba == 0 ? Vector2.zero : AcakArah(rng, 2f, 22f);
            float x = Mathf.Clamp(targetXZ.x + offset.x, minX, maxX);
            float z = Mathf.Clamp(targetXZ.y + offset.y, minZ, maxZ);

            if (!CobaSampleTinggi(terrains, x, z, out float y))
                continue;

            if (y <= permukaanAirY + 0.55f)
                continue;

            float dxP = x - posPlayer.x;
            float dzP = z - posPlayer.z;
            if ((dxP * dxP + dzP * dzP) < jarakMinPlayer * jarakMinPlayer)
                continue;

            if (DekatApiAktif(x, z, 14f))
                continue;

            return new Vector3(x, y, z);
        }

        float fx = Mathf.Clamp(targetXZ.x, minX, maxX);
        float fz = Mathf.Clamp(targetXZ.y, minZ, maxZ);
        float fy = CobaSampleTinggi(terrains, fx, fz, out float h) ? h : 10f;
        return new Vector3(fx, fy, fz);
    }

    private static bool DekatApiAktif(float x, float z, float radius)
    {
        float rSq = radius * radius;
        IReadOnlyList<FlammableTree> pohon = FlammableTree.SemuaPohon;
        if (pohon != null)
        {
            for (int i = 0; i < pohon.Count; i++)
            {
                FlammableTree p = pohon[i];
                if (p == null || !p.IsTerbakar) continue;
                Vector3 pos = p.transform.position;
                float dx = x - pos.x;
                float dz = z - pos.z;
                if (dx * dx + dz * dz < rSq) return true;
            }
        }
        return false;
    }

    private static Vector2 AcakDalamBatasJauhDariDesa(
        System.Random rng,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        Vector2 pusatDesa,
        float radiusAmanDesa)
    {
        float rSq = radiusAmanDesa * radiusAmanDesa;
        for (int coba = 0; coba < 40; coba++)
        {
            Vector2 kandidat = AcakDalamBatas(rng, minX, maxX, minZ, maxZ);
            if ((kandidat - pusatDesa).sqrMagnitude >= rSq)
            {
                return kandidat;
            }
        }
        return new Vector2(0f, 0f);
    }

    private static bool CobaSampleTinggi(Terrain[] terrains, float wx, float wz, out float wy)
    {
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain t = terrains[i];
            if (t == null || t.terrainData == null) continue;
            Vector3 p = t.transform.position;
            Vector3 s = t.terrainData.size;
            if (wx >= p.x && wx <= p.x + s.x && wz >= p.z && wz <= p.z + s.z)
            {
                wy = t.SampleHeight(new Vector3(wx, 0f, wz)) + p.y;
                return true;
            }
        }
        wy = 0f;
        return false;
    }
}
