using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Menyebarkan peralatan Hotbar sebagai objek Collectible di map beserta collider fisik solid:
/// 1. APAR (HANYA 1) -> Lokasi RANDOM &amp; TERSEMBUNYI di dalam Hutan (tanpa pedestal/beacon mencolok,
///                      diletakkan alami di dekat pepohonan/semak hutan dengan collider fisik).
/// 2. Cangkul        -> Area Desa (Halaman tengah permukiman Desa)
/// 3. Jaring         -> Dekat Sungai (Tepian kering Sungai dekat Jembatan Kayu)
/// 4. Peta           -> Dekat Water Tower (Kaki Menara Air)
/// 5. Ember Air      -> Area Gubuk / Posko (Mulai dalam keadaan kosong 0%, harus diisi di sungai dengan [E] Isi Air)
/// Selain itu memastikan bangunan/landmark utama &amp; pepohonan scene memiliki Collider fisik solid.
/// </summary>
public static class WorldCollectibleSpawner
{
    public const string NamaContainerCollectibles = "Container_Collectibles_Map";

    private static Mesh _meshAlasPedestal;
    private static Mesh _meshCincinPendar;
    private static Mesh _meshPenandaBerlian;

    public static void SpawnSemuaCollectibleDiMap()
    {
        // 0. Pastikan seluruh bangunan landmark (WaterTower, Desa, Gubuk, Posko) & pohon/batu scene punya collider fisik solid
        PastikanColliderFisikObjekMap();
        Physics.SyncTransforms();

        // 1. Bersihkan container collectible sesi sebelumnya & prop pickup warisan agar selalu segar tiap sesi baru
        BersihkanCollectibleLama();
        NetralkanPickupPropDekoratifLama();

        GameObject container = new GameObject(NamaContainerCollectibles);
        container.transform.position = Vector3.zero;
        container.transform.rotation = Quaternion.identity;

        Terrain[] daftarTerrain = Terrain.activeTerrains;
        if (daftarTerrain == null || daftarTerrain.Length == 0)
        {
            daftarTerrain = UnityEngine.Object.FindObjectsByType<Terrain>();
        }

        float permukaanAirY = AmbilPermukaanAirSungai(out GameObject riverObj);
        Vector3 posPlayer = AmbilPosisiPlayer();
        List<Vector3> posisiTerpakai = new List<Vector3>(8);

        // ---------------------------------------------------------------------
        // 1. CANGKUL -> Desa (Halaman tengah permukiman rumah kayu Desa)
        // ---------------------------------------------------------------------
        Vector2 targetDesa = TentukanTargetTengahDesa();
        Vector3 posCangkulDesa = CariTitikDaratanAman(
            daftarTerrain,
            targetDesa,
            permukaanAirY,
            posPlayer,
            12f,
            posisiTerpakai,
            container.transform,
            55f
        );
        posisiTerpakai.Add(posCangkulDesa);
        BuatSatuCollectibleAlat(
            "Collectible_Cangkul_Desa",
            "Cangkul",
            "Desa",
            JenisItemTangan.Cangkul,
            new Color(0.94f, 0.68f, 0.24f, 1f),
            false,
            0f,
            posCangkulDesa,
            Vector3.one * 1.95f,
            1.05f,
            new Vector3(-18f, 0f, 14f),
            container.transform
        );

        // ---------------------------------------------------------------------
        // 2. JARING -> Dekat Sungai (Tepian kering dekat Jembatan / Sungai)
        // ---------------------------------------------------------------------
        Vector3 posJaringSungai = CariTitikTepiSungaiAman(
            daftarTerrain,
            riverObj,
            permukaanAirY,
            posPlayer,
            posisiTerpakai,
            container.transform
        );
        posisiTerpakai.Add(posJaringSungai);
        BuatSatuCollectibleAlat(
            "Collectible_Jaring_Sungai",
            "Jaring",
            "Tepi Sungai",
            JenisItemTangan.Jaring,
            new Color(0.28f, 0.90f, 0.78f, 1f),
            false,
            0f,
            posJaringSungai,
            Vector3.one * 1.80f,
            0.98f,
            new Vector3(-16f, 0f, 12f),
            container.transform
        );

        // ---------------------------------------------------------------------
        // 3. PETA WILAYAH -> Dekat Water Tower
        // ---------------------------------------------------------------------
        WorldMapSystem.PastikanTersedia();
        Vector2 targetWaterTower = TentukanTargetDekatWaterTower(out Vector3 pusatTower, out bool adaTower);
        Vector3 posPetaTower = CariTitikDekatLandmark(
            daftarTerrain,
            targetWaterTower,
            adaTower ? pusatTower : new Vector3(targetWaterTower.x, 0f, targetWaterTower.y),
            adaTower ? 5.6f : 0f,
            permukaanAirY,
            posPlayer,
            posisiTerpakai,
            container.transform,
            40f
        );
        posisiTerpakai.Add(posPetaTower);
        BuatSatuCollectibleAlat(
            "Collectible_Peta_MenaraAir",
            "Peta",
            "Water Tower",
            JenisItemTangan.Peta,
            new Color(0.98f, 0.84f, 0.38f, 1f),
            false,
            0f,
            posPetaTower,
            Vector3.one * 2.35f,
            1.16f,
            new Vector3(22f, 0f, 0f),
            container.transform
        );

        // ---------------------------------------------------------------------
        // 4. EMBER AIR (Mulai Kosong 0%) -> Area Gubuk / Posko
        // ---------------------------------------------------------------------
        Vector2 targetEmber = TentukanTargetDepanGubukAtauPosko(posPlayer);
        Vector3 posEmber = CariTitikDaratanAman(
            daftarTerrain,
            targetEmber,
            permukaanAirY,
            posPlayer,
            10f,
            posisiTerpakai,
            container.transform,
            45f
        );
        posisiTerpakai.Add(posEmber);
        PickupableItem emberPickup = BuatSatuCollectibleAlat(
            "Collectible_Ember_Gubuk",
            "Ember Air",
            "Gubuk",
            JenisItemTangan.EmberAir,
            new Color(0.28f, 0.78f, 0.98f, 1f),
            true,
            0f,
            posEmber,
            Vector3.one * 2.15f,
            1.08f,
            new Vector3(8f, 0f, -6f),
            container.transform
        );
        if (emberPickup != null && emberPickup.visualModelAlat != null)
        {
            ProceduralHandToolsBuilder.PerbaruiVisualIsiAirEmber(emberPickup.visualModelAlat.gameObject, 0f);
        }

        // ---------------------------------------------------------------------
        // 5. APAR (JUMLAH TETAP HANYA 1) -> Lokasi RANDOM & TERSEMBUNYI di HUTAN
        // ---------------------------------------------------------------------
        System.Random rng = new System.Random(
            Guid.NewGuid().GetHashCode() ^ Environment.TickCount ^ (int)(DateTime.UtcNow.Ticks & 0x7FFFFFFF)
        );
        Vector3 posAparHutan = CariTitikHutanTersembunyiRandom(
            rng,
            daftarTerrain,
            riverObj,
            permukaanAirY,
            posPlayer,
            posisiTerpakai,
            container.transform
        );
        posisiTerpakai.Add(posAparHutan);
        float yawAcakApar = (float)(rng.NextDouble() * 360.0);
        BuatCollectibleAparTersembunyiDiHutan(
            posAparHutan,
            yawAcakApar,
            container.transform
        );

        // ---------------------------------------------------------------------
        // 6. SUPLAI KONSUMABEL (MEDKIT & TABUNG OKSIGEN) UNTUK INVENTORY
        // ---------------------------------------------------------------------
        Vector3 posMedkitPosko = CariTitikDaratanAman(
            daftarTerrain,
            targetEmber + new Vector2(5.2f, -2.6f),
            permukaanAirY,
            posPlayer,
            8f,
            posisiTerpakai,
            container.transform,
            40f
        );
        posisiTerpakai.Add(posMedkitPosko);
        BuatSatuCollectibleAlat(
            "Collectible_Medkit_Posko",
            "Medkit",
            "Posko",
            JenisItemTangan.Medkit,
            new Color(0.95f, 0.30f, 0.32f, 1f),
            true,
            100f,
            posMedkitPosko,
            Vector3.one * 2.1f,
            1.02f,
            new Vector3(10f, 20f, 0f),
            container.transform
        );

        Vector3 posOksigenPosko = CariTitikDaratanAman(
            daftarTerrain,
            targetEmber + new Vector2(-5.4f, 2.8f),
            permukaanAirY,
            posPlayer,
            8f,
            posisiTerpakai,
            container.transform,
            40f
        );
        posisiTerpakai.Add(posOksigenPosko);
        BuatSatuCollectibleAlat(
            "Collectible_Oksigen_Posko",
            "Tabung Oksigen",
            "Posko",
            JenisItemTangan.TabungOksigen,
            new Color(0.28f, 0.84f, 0.98f, 1f),
            true,
            100f,
            posOksigenPosko,
            Vector3.one * 2.1f,
            1.04f,
            new Vector3(12f, -15f, 0f),
            container.transform
        );

        Vector3 posMedkitDesa = CariTitikDaratanAman(
            daftarTerrain,
            targetDesa + new Vector2(6.5f, 5.0f),
            permukaanAirY,
            posPlayer,
            8f,
            posisiTerpakai,
            container.transform,
            50f
        );
        posisiTerpakai.Add(posMedkitDesa);
        BuatSatuCollectibleAlat(
            "Collectible_Medkit_Desa",
            "Medkit",
            "Desa",
            JenisItemTangan.Medkit,
            new Color(0.95f, 0.30f, 0.32f, 1f),
            true,
            100f,
            posMedkitDesa,
            Vector3.one * 2.1f,
            1.02f,
            new Vector3(10f, -25f, 0f),
            container.transform
        );

        Vector3 posOksigenTower = CariTitikDaratanAman(
            daftarTerrain,
            targetWaterTower + new Vector2(-6.5f, 5.5f),
            permukaanAirY,
            posPlayer,
            8f,
            posisiTerpakai,
            container.transform,
            45f
        );
        posisiTerpakai.Add(posOksigenTower);
        BuatSatuCollectibleAlat(
            "Collectible_Oksigen_Tower",
            "Tabung Oksigen",
            "Water Tower",
            JenisItemTangan.TabungOksigen,
            new Color(0.28f, 0.84f, 0.98f, 1f),
            true,
            100f,
            posOksigenTower,
            Vector3.one * 2.1f,
            1.04f,
            new Vector3(12f, 25f, 0f),
            container.transform
        );
    }

    // =========================================================================
    // PEMASANG COLLIDER FISIK SOLID PADA BANGUNAN, WATER TOWER, & HUTAN
    // =========================================================================

    public static void PastikanColliderFisikObjekMap()
    {
        // 1. Gubuk Gudang & Gubuk Posko (ProBuilder meshes -> MeshCollider presisi untuk tangga, teras, lantai, dinding)
        PasangColliderPadaHierarkiBangunan(GameObject.Find("gudang"), true);
        PasangColliderPadaHierarkiBangunan(GameObject.Find("Gudang"), true);
        PasangColliderPadaHierarkiBangunan(GameObject.Find("posko"), true);
        PasangColliderPadaHierarkiBangunan(GameObject.Find("Posko"), true);

        // 2. Water Tower (Menara Air)
        GameObject tower = GameObject.Find("WaterTower");
        if (tower == null) tower = GameObject.Find("Water Tower");
        if (tower != null)
        {
            PasangColliderPadaHierarkiBangunan(tower, true);
        }

        // 3. Rumah-rumah kayu di Desa (Wooden_House 1..5)
        GameObject desa = GameObject.Find("Desa");
        if (desa == null) desa = GameObject.Find("desa");
        if (desa != null)
        {
            PasangColliderPadaHierarkiBangunan(desa, false);
        }

        // 4. Pohon & Batu alam di scene yang belum memiliki collider (mis. Happy Little Trees di luar Border_Forest)
        MeshFilter[] semuaMesh = UnityEngine.Object.FindObjectsByType<MeshFilter>();
        for (int i = 0; i < semuaMesh.Length; i++)
        {
            MeshFilter mf = semuaMesh[i];
            if (mf == null || mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;

            GameObject go = mf.gameObject;
            // Lewati jika sudah punya collider pada objek atau parent-nya
            if (go.GetComponent<Collider>() != null || go.GetComponentInParent<Collider>() != null) continue;
            // Lewati karakter pemain, partikel, UI, atau collectible
            if (go.GetComponentInParent<PlayerMovement>() != null ||
                go.GetComponentInParent<PickupableItem>() != null ||
                go.GetComponentInParent<PeatFire>() != null ||
                go.GetComponentInParent<FlammableTree>() != null)
            {
                continue;
            }

            string n = go.name;
            if (AdalahNamaPohonHutan(n))
            {
                PasangColliderBatangPohon(go, mf.sharedMesh.bounds);
            }
            else if (n.StartsWith("Rock", StringComparison.OrdinalIgnoreCase) ||
                     n.IndexOf("_Rock_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                PasangColliderKotakPas(go, mf.sharedMesh.bounds, 0.86f);
            }
            else if (n.IndexOf("WaterTower", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                PasangColliderSatuMeshBangunan(mf, true);
            }
        }
    }

    private static bool AdalahNamaPohonHutan(string n)
    {
        if (string.IsNullOrEmpty(n)) return false;
        if (n.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Flower", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Plant", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Mushroom", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Sapling", StringComparison.OrdinalIgnoreCase) >= 0 ||
            n.IndexOf("Clutter", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        return n.StartsWith("Oak", StringComparison.OrdinalIgnoreCase) ||
               n.StartsWith("Spruce", StringComparison.OrdinalIgnoreCase) ||
               n.StartsWith("Birch", StringComparison.OrdinalIgnoreCase) ||
               n.StartsWith("Ash", StringComparison.OrdinalIgnoreCase) ||
               n.StartsWith("Poplar", StringComparison.OrdinalIgnoreCase) ||
               n.StartsWith("Tree", StringComparison.OrdinalIgnoreCase) ||
               n.IndexOf("Pine_Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
               n.IndexOf("Fruit_Tree", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static void PasangColliderPadaHierarkiBangunan(GameObject rootBangunan, bool utamakanMeshCollider)
    {
        if (rootBangunan == null || !rootBangunan.activeInHierarchy) return;

        MeshFilter[] filters = rootBangunan.GetComponentsInChildren<MeshFilter>(false);
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null) continue;
            if (mf.GetComponent<Collider>() != null) continue;

            PasangColliderSatuMeshBangunan(mf, utamakanMeshCollider);
        }
    }

    private static void PasangColliderSatuMeshBangunan(MeshFilter mf, bool utamakanMeshCollider)
    {
        Mesh mesh = mf.sharedMesh;
        if (mesh == null) return;

        if (utamakanMeshCollider && mesh.isReadable)
        {
            MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = false;
        }
        else
        {
            PasangColliderKotakPas(mf.gameObject, mesh.bounds, 0.92f);
        }
    }

    private static void PasangColliderBatangPohon(GameObject pohonObj, Bounds localBounds)
    {
        CapsuleCollider col = pohonObj.AddComponent<CapsuleCollider>();
        float lebarMin = Mathf.Max(0.4f, Mathf.Min(localBounds.size.x, localBounds.size.z));
        float tinggiMesh = Mathf.Max(1.0f, localBounds.size.y);

        float radiusBatang = Mathf.Clamp(lebarMin * 0.14f, 0.15f, 0.55f);
        float tinggiBatang = Mathf.Max(tinggiMesh * 0.58f, radiusBatang * 2.2f);

        col.direction = 1; // Y-Axis
        col.radius = radiusBatang;
        col.height = tinggiBatang;
        col.center = new Vector3(
            localBounds.center.x,
            localBounds.min.y + tinggiBatang * 0.5f,
            localBounds.center.z
        );
    }

    private static void PasangColliderKotakPas(GameObject targetObj, Bounds localBounds, float skalaRapat)
    {
        BoxCollider box = targetObj.AddComponent<BoxCollider>();
        box.isTrigger = false;
        box.center = localBounds.center;
        box.size = new Vector3(
            Mathf.Max(0.12f, localBounds.size.x * skalaRapat),
            Mathf.Max(0.12f, localBounds.size.y * skalaRapat),
            Mathf.Max(0.12f, localBounds.size.z * skalaRapat)
        );
    }

    private static void BersihkanCollectibleLama()
    {
        GameObject lama = GameObject.Find(NamaContainerCollectibles);
        if (lama != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(lama);
            else UnityEngine.Object.DestroyImmediate(lama);
        }

        PickupableItem[] semuaPickup = UnityEngine.Object.FindObjectsByType<PickupableItem>(FindObjectsInactive.Include);
        for (int i = 0; i < semuaPickup.Length; i++)
        {
            PickupableItem p = semuaPickup[i];
            if (p == null) continue;

            if (p.adalahCollectible ||
                p.gameObject.name.StartsWith("Collectible_", StringComparison.OrdinalIgnoreCase) ||
                p.gameObject.name.StartsWith("Pickup_EmberAir", StringComparison.OrdinalIgnoreCase))
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(p.gameObject);
                else UnityEngine.Object.DestroyImmediate(p.gameObject);
            }
        }
    }

    private static void NetralkanPickupPropDekoratifLama()
    {
        PickupableItem[] sisa = UnityEngine.Object.FindObjectsByType<PickupableItem>(FindObjectsInactive.Include);
        for (int i = 0; i < sisa.Length; i++)
        {
            PickupableItem p = sisa[i];
            if (p != null && !p.adalahCollectible &&
                p.gameObject.name.IndexOf("Extinguisher", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(p);
                else UnityEngine.Object.DestroyImmediate(p);
            }
        }
    }

    // =========================================================================
    // PEMBANGUN COLLECTIBLE APAR TERSEMBUNYI DI HUTAN (DENGAN COLLIDER FISIK)
    // =========================================================================

    private static PickupableItem BuatCollectibleAparTersembunyiDiHutan(
        Vector3 posisiTanah,
        float yawDerajat,
        Transform parentContainer)
    {
        GameObject root = new GameObject("Collectible_APAR_Hutan");
        if (parentContainer != null)
        {
            root.transform.SetParent(parentContainer, false);
        }
        root.transform.position = posisiTanah;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        // 1. Model 3D APAR diletakkan rendah & alami di atas tanah/rumput hutan tanpa pedestal atau beacon mencolok
        GameObject modelAlat = ProceduralHandToolsBuilder.BuatModel3DTool(JenisItemTangan.AparPemadam, root.transform);
        Vector3 fppPos = new Vector3(0.03f, -0.10f, 0.14f);
        Vector3 fppRotEuler = new Vector3(8f, -8f, 0f);

        const float tinggiDudukTanah = 0.27f;
        Vector3 skalaDuniaApar = Vector3.one * 1.50f;
        Vector3 poseAlamiHutanEuler = new Vector3(11f, yawDerajat, 7f);

        if (modelAlat != null)
        {
            fppPos = modelAlat.transform.localPosition;
            fppRotEuler = modelAlat.transform.localRotation.eulerAngles;

            modelAlat.transform.localPosition = new Vector3(0f, tinggiDudukTanah, 0f);
            modelAlat.transform.localRotation = Quaternion.Euler(poseAlamiHutanEuler);
            modelAlat.transform.localScale = skalaDuniaApar;

            // Collider fisik solid (non-trigger) langsung mengikuti bentuk tabung APAR
            CapsuleCollider solidAparCol = modelAlat.AddComponent<CapsuleCollider>();
            solidAparCol.isTrigger = false;
            solidAparCol.direction = 1; // Y-axis tabung APAR
            solidAparCol.center = new Vector3(0f, 0.03f, 0.01f);
            solidAparCol.radius = 0.09f;
            solidAparCol.height = 0.46f;
        }

        // Trigger interaksi jarak dekat agar saat pemain menemukannya di balik semak/pohon tetap responsif diambil dengan [E]
        BoxCollider triggerInteraksi = root.AddComponent<BoxCollider>();
        triggerInteraksi.isTrigger = true;
        triggerInteraksi.center = new Vector3(0f, 0.45f, 0f);
        triggerInteraksi.size = new Vector3(0.95f, 1.05f, 0.95f);

        PickupableItem pickup = root.AddComponent<PickupableItem>();
        pickup.namaItem = "APAR";
        pickup.jenisItem = JenisItemTangan.AparPemadam;
        pickup.warnaIkon = new Color(0.95f, 0.26f, 0.22f, 1f);
        pickup.adalahCollectible = true;
        pickup.modeTersembunyiStatis = true;
        pickup.lokasiInterestPoint = "Hutan";
        pickup.gunakanMuatan = true;
        pickup.muatanAwal = 100f;
        pickup.muatanMaks = 100f;

        pickup.posisiGenggamLokal = fppPos;
        pickup.rotasiGenggamEuler = fppRotEuler;
        pickup.gunakanSkalaGenggamEksak = true;
        pickup.skalaGenggamLokal = Vector3.one;

        pickup.visualModelAlat = modelAlat != null ? modelAlat.transform : null;
        pickup.visualEfekDunia = null;
        pickup.cincinDenyutDunia = null;
        pickup.tinggiApungDunia = tinggiDudukTanah;
        pickup.skalaModelDiDunia = skalaDuniaApar;
        pickup.rotasiMiringDuniaEuler = poseAlamiHutanEuler;
        pickup.SimpanSkalaAsliJikaBelum();

        return pickup;
    }

    // =========================================================================
    // PEMBANGUN OBJEK 3D COLLECTIBLE INTEREST POINT + COLLIDER FISIK SOLID
    // =========================================================================

    private static PickupableItem BuatSatuCollectibleAlat(
        string namaObjek,
        string namaTampil,
        string namaLokasi,
        JenisItemTangan jenis,
        Color warnaTema,
        bool pakaiMuatan,
        float muatanAwal,
        Vector3 posisiTanah,
        Vector3 skalaDuniaModel,
        float tinggiApung,
        Vector3 miringDuniaEuler,
        Transform parentContainer)
    {
        GameObject root = new GameObject(namaObjek);
        if (parentContainer != null)
        {
            root.transform.SetParent(parentContainer, false);
        }
        root.transform.position = posisiTanah;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        // Trigger interaksi untuk raycast [E] Ambil
        BoxCollider triggerAmbil = root.AddComponent<BoxCollider>();
        triggerAmbil.isTrigger = true;
        triggerAmbil.center = new Vector3(0f, tinggiApung + 0.05f, 0f);
        triggerAmbil.size = new Vector3(1.40f, 1.85f, 1.40f);

        // 1. Bangun model 3D alat, pasang collider fisik solid pada mesh alat, dan rekam pose eksak FPP-nya
        GameObject modelAlat = ProceduralHandToolsBuilder.BuatModel3DTool(jenis, root.transform);
        Vector3 fppPos = new Vector3(0.03f, -0.10f, 0.14f);
        Vector3 fppRotEuler = Vector3.zero;
        if (modelAlat != null)
        {
            fppPos = modelAlat.transform.localPosition;
            fppRotEuler = modelAlat.transform.localRotation.eulerAngles;

            MeshFilter mfAlat = modelAlat.GetComponent<MeshFilter>();
            if (mfAlat != null && mfAlat.sharedMesh != null)
            {
                PasangColliderKotakPas(modelAlat, mfAlat.sharedMesh.bounds, 0.95f);
            }

            modelAlat.transform.localPosition = new Vector3(0f, tinggiApung, 0f);
            modelAlat.transform.localRotation = Quaternion.Euler(miringDuniaEuler);
            modelAlat.transform.localScale = skalaDuniaModel;
        }

        // 2. Bangun efek visual Collectible di dunia (lengkap dengan collider fisik pada alas pedestal)
        GameObject efekDunia = BangunEfekVisualCollectibleDunia(
            root.transform,
            warnaTema,
            tinggiApung,
            out Transform cincinDenyut
        );

        // 3. Konfigurasi komponen PickupableItem
        PickupableItem pickup = root.AddComponent<PickupableItem>();
        pickup.namaItem = namaTampil;
        pickup.jenisItem = jenis;
        pickup.warnaIkon = warnaTema;
        pickup.adalahCollectible = true;
        pickup.modeTersembunyiStatis = false;
        pickup.lokasiInterestPoint = namaLokasi;
        pickup.gunakanMuatan = pakaiMuatan;
        pickup.muatanAwal = pakaiMuatan ? Mathf.Clamp(muatanAwal, 0f, 100f) : 100f;
        pickup.muatanMaks = 100f;

        pickup.posisiGenggamLokal = fppPos;
        pickup.rotasiGenggamEuler = fppRotEuler;
        pickup.gunakanSkalaGenggamEksak = true;
        pickup.skalaGenggamLokal = Vector3.one;

        pickup.visualModelAlat = modelAlat != null ? modelAlat.transform : null;
        pickup.visualEfekDunia = efekDunia;
        pickup.cincinDenyutDunia = cincinDenyut;
        pickup.tinggiApungDunia = tinggiApung;
        pickup.skalaModelDiDunia = skalaDuniaModel;
        pickup.rotasiMiringDuniaEuler = miringDuniaEuler;
        pickup.SimpanSkalaAsliJikaBelum();

        return pickup;
    }

    private static GameObject BangunEfekVisualCollectibleDunia(
        Transform parent,
        Color warnaTema,
        float tinggiApung,
        out Transform trCincinDenyut)
    {
        PastikanMeshPedestalTersedia();

        GameObject efekRoot = new GameObject("EfekCollectibleDunia");
        efekRoot.transform.SetParent(parent, false);
        efekRoot.transform.localPosition = Vector3.zero;
        efekRoot.transform.localRotation = Quaternion.identity;

        // 1. Alas piringan batu/logam gelap di permukaan tanah + collider fisik solid
        GameObject alasObj = new GameObject("AlasPedestal");
        alasObj.transform.SetParent(efekRoot.transform, false);
        alasObj.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        MeshFilter mfAlas = alasObj.AddComponent<MeshFilter>();
        MeshRenderer mrAlas = alasObj.AddComponent<MeshRenderer>();
        mfAlas.sharedMesh = _meshAlasPedestal;
        mrAlas.sharedMaterial = BuatMatLit("Mat_AlasCollectible", new Color(0.12f, 0.14f, 0.18f, 1f), 0.35f);
        mrAlas.shadowCastingMode = ShadowCastingMode.Off;

        BoxCollider colAlas = alasObj.AddComponent<BoxCollider>();
        colAlas.isTrigger = false;
        colAlas.center = Vector3.zero;
        colAlas.size = new Vector3(1.10f, 0.07f, 1.10f);

        // 2. Cincin pendar bercahaya yang berdenyut halus mengelilingi alas
        GameObject cincinObj = new GameObject("CincinPendar");
        cincinObj.transform.SetParent(efekRoot.transform, false);
        cincinObj.transform.localPosition = new Vector3(0f, 0.065f, 0f);
        MeshFilter mfCincin = cincinObj.AddComponent<MeshFilter>();
        MeshRenderer mrCincin = cincinObj.AddComponent<MeshRenderer>();
        mfCincin.sharedMesh = _meshCincinPendar;
        Color warnaTerang = Color.Lerp(warnaTema, Color.white, 0.25f);
        mrCincin.sharedMaterial = BuatMatUnlit("Mat_CincinCollectible", warnaTerang);
        mrCincin.shadowCastingMode = ShadowCastingMode.Off;
        mrCincin.receiveShadows = false;
        trCincinDenyut = cincinObj.transform;

        // 3. Penanda berlian (beacon) melayang di atas alat
        GameObject beaconObj = new GameObject("PenandaBeaconAtas");
        beaconObj.transform.SetParent(efekRoot.transform, false);
        beaconObj.transform.localPosition = new Vector3(0f, tinggiApung + 1.05f, 0f);
        beaconObj.transform.localScale = new Vector3(0.22f, 0.34f, 0.22f);
        MeshFilter mfBeacon = beaconObj.AddComponent<MeshFilter>();
        MeshRenderer mrBeacon = beaconObj.AddComponent<MeshRenderer>();
        mfBeacon.sharedMesh = _meshPenandaBerlian;
        mrBeacon.sharedMaterial = BuatMatUnlit("Mat_BeaconCollectible", Color.Lerp(warnaTema, Color.white, 0.38f));
        mrBeacon.shadowCastingMode = ShadowCastingMode.Off;
        mrBeacon.receiveShadows = false;

        // 4. Point Light lembut menyinari alat & tanah sekitarnya
        GameObject lightObj = new GameObject("CahayaCollectible");
        lightObj.transform.SetParent(efekRoot.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, tinggiApung + 0.25f, 0f);
        Light pointLight = lightObj.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = warnaTerang;
        pointLight.intensity = 3.8f;
        pointLight.range = 10.5f;
        pointLight.shadows = LightShadows.None;

        UniversalAdditionalLightData urpData = pointLight.GetUniversalAdditionalLightData();
        if (urpData != null)
        {
            urpData.usePipelineSettings = true;
        }

        return efekRoot;
    }

    // =========================================================================
    // PENCARI LOKASI RANDOM & TERSEMBUNYI DI HUTAN UNTUK 1 APAR
    // =========================================================================

    private static Vector3 CariTitikHutanTersembunyiRandom(
        System.Random rng,
        Terrain[] daftarTerrain,
        GameObject riverObj,
        float permukaanAirY,
        Vector3 posPlayer,
        List<Vector3> posisiCollectibleLain,
        Transform abaikanParent)
    {
        // Kumpulkan seluruh landmark bangunan agar APAR benar-benar berada jauh di area hutan liar
        List<Vector3> daftarLandmark = KumpulkanTitikLandmarkBangunan();

        Vector3 kandidatTerbaik = Vector3.zero;
        float skorTerbaik = -999f;
        bool adaKandidatValid = false;

        const int jumlahPercobaan = 220;
        for (int attempt = 0; attempt < jumlahPercobaan; attempt++)
        {
            // Area hutan di dalam batas aman sabuk luar Border_Forest [-218..218]
            float wx = Mathf.Lerp(-218f, 218f, (float)rng.NextDouble());
            float wz = Mathf.Lerp(-218f, 218f, (float)rng.NextDouble());

            if (!SampleTerrain(daftarTerrain, wx, wz, out float wy, out float kemiringan))
                continue;

            // Daratan kering hutan & kemiringan wajar untuk dijelajahi pemain
            if (wy < permukaanAirY + 1.15f || kemiringan > 24f)
                continue;

            // Jauh dari titik mulai pemain (minimal 70m) & jauh dari collectible lain (minimal 45m)
            if (!JarakAmanDariTitikLain(wx, wz, posPlayer, 70f, posisiCollectibleLain, 45f))
                continue;

            // Jauh dari seluruh bangunan/landmark utama (minimal 40m) agar benar-benar tersembunyi di hutan
            bool terlaluDekatBangunan = false;
            for (int i = 0; i < daftarLandmark.Count; i++)
            {
                float dx = wx - daftarLandmark[i].x;
                float dz = wz - daftarLandmark[i].z;
                if ((dx * dx + dz * dz) < (40f * 40f))
                {
                    terlaluDekatBangunan = true;
                    break;
                }
            }
            if (terlaluDekatBangunan) continue;

            // Jaga jarak aman dari api pohon & api gambut aktif agar APAR tidak berada tepat di tengah kobaran api
            if (TerlaluDekatDenganTitikApi(wx, wz, 13f))
                continue;

            Vector3 kandidat = new Vector3(wx, wy, wz);

            // Pastikan titik persis tempat APAR diletakkan tidak menembus batang pohon atau batu (radius 0.85m bersih)
            if (AdaRintanganFisik(kandidat, 0.85f, riverObj, abaikanParent))
                continue;

            // Hitung skor "ketersembunyian alami di hutan": lebih disukai bila dekat pepohonan, semak, atau batu hutan (1.5m - 9m)
            float skorNaunganHutan = HitungSkorNaunganPohonDanSemak(daftarTerrain, kandidat, abaikanParent);
            // Tambahkan sedikit variasi acak agar tidak selalu memilih rumpun pohon yang sama
            float skorAkhir = skorNaunganHutan + (float)rng.NextDouble() * 1.35f;

            if (!adaKandidatValid || skorAkhir > skorTerbaik)
            {
                adaKandidatValid = true;
                skorTerbaik = skorAkhir;
                kandidatTerbaik = kandidat;

                // Bila sudah menemukan titik hutan yang rapat dengan naungan pohon/semak, cukup setelah sejumlah sampel baik
                if (skorNaunganHutan >= 3.5f && attempt >= 45)
                {
                    break;
                }
            }
        }

        if (adaKandidatValid)
        {
            return kandidatTerbaik;
        }

        // Fallback aman di hutan tengah-timur/utara dengan offset acak bila seluruh percobaan ketat gagal
        Vector2 fallbackAcak = new Vector2(
            Mathf.Lerp(-120f, 150f, (float)rng.NextDouble()),
            Mathf.Lerp(-150f, 150f, (float)rng.NextDouble())
        );
        return CariTitikDaratanAman(daftarTerrain, fallbackAcak, permukaanAirY, posPlayer, 45f, posisiCollectibleLain, abaikanParent, 80f);
    }

    private static float HitungSkorNaunganPohonDanSemak(Terrain[] daftarTerrain, Vector3 titik, Transform abaikanParent)
    {
        float skor = 0f;

        // 1. Cek objek pohon, batu, & semak di sekitar radius 8.5m untuk memberi perlindungan visual alami
        Collider[] sekitar = Physics.OverlapSphere(titik + Vector3.up * 1.2f, 8.5f, ~0, QueryTriggerInteraction.Ignore);
        int hitungNaungan = 0;
        for (int i = 0; i < sekitar.Length; i++)
        {
            Collider c = sekitar[i];
            if (c == null || c is TerrainCollider) continue;
            if (abaikanParent != null && c.transform.IsChildOf(abaikanParent)) continue;

            string n = c.gameObject.name;
            float jarak = Vector2.Distance(new Vector2(titik.x, titik.z), new Vector2(c.bounds.center.x, c.bounds.center.z));
            if (jarak < 1.0f) continue;

            if (AdalahNamaPohonHutan(n) ||
                n.StartsWith("Rock", StringComparison.OrdinalIgnoreCase) ||
                n.IndexOf("Rock", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                skor += jarak <= 4.2f ? 1.6f : 0.8f;
                hitungNaungan++;
            }
            else if (n.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                skor += 1.1f;
                hitungNaungan++;
            }

            if (hitungNaungan >= 5) break;
        }

        // 2. Cek juga TreeInstance bawaan Terrain di dekat titik
        if (daftarTerrain != null)
        {
            for (int tIdx = 0; tIdx < daftarTerrain.Length; tIdx++)
            {
                Terrain t = daftarTerrain[tIdx];
                if (t == null || t.terrainData == null) continue;
                Vector3 tPos = t.transform.position;
                Vector3 tSize = t.terrainData.size;
                if (titik.x < tPos.x || titik.x > tPos.x + tSize.x || titik.z < tPos.z || titik.z > tPos.z + tSize.z)
                    continue;

                TreeInstance[] trees = t.terrainData.treeInstances;
                if (trees == null || trees.Length == 0) break;

                // Sampling cepat maks 250 pohon terrain agar ringan tanpa beban waktu muat
                int step = Mathf.Max(1, trees.Length / 250);
                for (int i = 0; i < trees.Length; i += step)
                {
                    Vector3 tp = trees[i].position;
                    float tx = tPos.x + tp.x * tSize.x;
                    float tz = tPos.z + tp.z * tSize.z;
                    float distSq = (tx - titik.x) * (tx - titik.x) + (tz - titik.z) * (tz - titik.z);
                    if (distSq >= (1.3f * 1.3f) && distSq <= (9.0f * 9.0f))
                    {
                        skor += 1.25f;
                        if (skor >= 5.0f) return skor;
                    }
                }
                break;
            }
        }

        return skor;
    }

    private static bool TerlaluDekatDenganTitikApi(float wx, float wz, float jarakAman)
    {
        float rSq = jarakAman * jarakAman;

        IReadOnlyList<FlammableTree> pohonApi = FlammableTree.SemuaPohon;
        if (pohonApi != null)
        {
            for (int i = 0; i < pohonApi.Count; i++)
            {
                if (pohonApi[i] == null) continue;
                Vector3 p = pohonApi[i].transform.position;
                if (((wx - p.x) * (wx - p.x) + (wz - p.z) * (wz - p.z)) < rSq)
                    return true;
            }
        }

        IReadOnlyList<PeatFire> gambutApi = PeatFire.SemuaApiGambut;
        if (gambutApi != null)
        {
            for (int i = 0; i < gambutApi.Count; i++)
            {
                if (gambutApi[i] == null || gambutApi[i].IsPadam) continue;
                Vector3 p = gambutApi[i].transform.position;
                if (((wx - p.x) * (wx - p.x) + (wz - p.z) * (wz - p.z)) < rSq)
                    return true;
            }
        }

        return false;
    }

    private static List<Vector3> KumpulkanTitikLandmarkBangunan()
    {
        List<Vector3> daftar = new List<Vector3>(12);

        TambahJikaAda(daftar, GameObject.Find("gudang"));
        TambahJikaAda(daftar, GameObject.Find("Gudang"));
        TambahJikaAda(daftar, GameObject.Find("posko"));
        TambahJikaAda(daftar, GameObject.Find("Posko"));
        TambahJikaAda(daftar, GameObject.Find("Campfire_Outpost"));
        TambahJikaAda(daftar, GameObject.Find("WaterTower"));
        TambahJikaAda(daftar, GameObject.Find("PT_Wooden_Bridge_02"));

        GameObject desa = GameObject.Find("Desa");
        if (desa != null && desa.activeInHierarchy)
        {
            daftar.Add(AmbilPusatVisual(desa));
            for (int i = 0; i < desa.transform.childCount; i++)
            {
                Transform anak = desa.transform.GetChild(i);
                if (anak != null && anak.gameObject.activeInHierarchy)
                {
                    daftar.Add(AmbilPusatVisual(anak.gameObject));
                }
            }
        }

        return daftar;
    }

    private static void TambahJikaAda(List<Vector3> daftar, GameObject obj)
    {
        if (obj != null && obj.activeInHierarchy)
        {
            daftar.Add(AmbilPusatVisual(obj));
        }
    }

    // =========================================================================
    // PENENTU KOORDINAT INTEREST POINT LAINNYA DI MAP
    // =========================================================================

    private static Vector2 TentukanTargetDepanGubukAtauPosko(Vector3 posPlayer)
    {
        GameObject gubuk = GameObject.Find("gudang");
        if (gubuk == null) gubuk = GameObject.Find("Gudang");
        if (gubuk == null) gubuk = GameObject.Find("gubuk");
        if (gubuk == null) gubuk = GameObject.Find("Gubuk");

        if (gubuk != null && gubuk.activeInHierarchy)
        {
            Vector3 pusat = AmbilPusatVisual(gubuk);
            Vector2 keTengahMap = new Vector2(-pusat.x, -pusat.z);
            if (keTengahMap.sqrMagnitude > 0.01f) keTengahMap.Normalize();
            else keTengahMap = new Vector2(0.7f, -0.7f);

            float tx = Mathf.Clamp(pusat.x + keTengahMap.x * 15f, -225f, 225f);
            float tz = Mathf.Clamp(pusat.z + keTengahMap.y * 15f, -225f, 225f);
            return new Vector2(tx, tz);
        }

        GameObject posko = GameObject.Find("posko");
        if (posko == null) posko = GameObject.Find("Posko");
        if (posko != null && posko.activeInHierarchy)
        {
            Vector3 p = AmbilPusatVisual(posko);
            return new Vector2(p.x + 8f, p.z - 3f);
        }

        return new Vector2(Mathf.Clamp(posPlayer.x - 15f, -224f, 224f), Mathf.Clamp(posPlayer.z + 12f, -224f, 224f));
    }

    private static Vector2 TentukanTargetTengahDesa()
    {
        GameObject desa = GameObject.Find("Desa");
        if (desa == null) desa = GameObject.Find("desa");

        if (desa != null && desa.activeInHierarchy)
        {
            Transform tr = desa.transform;
            if (tr.childCount > 0)
            {
                Vector3 total = Vector3.zero;
                int hitung = 0;
                for (int i = 0; i < tr.childCount; i++)
                {
                    Transform anak = tr.GetChild(i);
                    if (anak == null || !anak.gameObject.activeInHierarchy) continue;
                    total += AmbilPusatVisual(anak.gameObject);
                    hitung++;
                }

                if (hitung > 0)
                {
                    Vector3 rata = total / hitung;
                    return new Vector2(Mathf.Clamp(rata.x, -224f, 224f), Mathf.Clamp(rata.z, -224f, 224f));
                }
            }

            Vector3 p = AmbilPusatVisual(desa);
            return new Vector2(Mathf.Clamp(p.x, -224f, 224f), Mathf.Clamp(p.z, -224f, 224f));
        }

        return new Vector2(-198f, 182f);
    }

    private static Vector2 TentukanTargetDekatWaterTower(out Vector3 pusatTower, out bool ditemukan)
    {
        GameObject tower = GameObject.Find("WaterTower");
        if (tower == null) tower = GameObject.Find("Water Tower");
        if (tower == null)
        {
            Transform[] semua = UnityEngine.Object.FindObjectsByType<Transform>();
            for (int i = 0; i < semua.Length; i++)
            {
                if (semua[i] != null && semua[i].name.IndexOf("WaterTower", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    tower = semua[i].gameObject;
                    break;
                }
            }
        }

        if (tower != null && tower.activeInHierarchy)
        {
            ditemukan = true;
            pusatTower = AmbilPusatVisual(tower);
            pusatTower.y = tower.transform.position.y;

            Vector2 arahKeDalam = new Vector2(-pusatTower.x, -pusatTower.z);
            if (arahKeDalam.sqrMagnitude > 0.01f) arahKeDalam.Normalize();
            else arahKeDalam = new Vector2(1f, 0.3f).normalized;

            float tx = Mathf.Clamp(pusatTower.x + arahKeDalam.x * 9.0f, -224f, 224f);
            float tz = Mathf.Clamp(pusatTower.z + arahKeDalam.y * 9.0f, -224f, 224f);
            return new Vector2(tx, tz);
        }

        ditemukan = false;
        pusatTower = new Vector3(-199.9f, 11.3f, -23.4f);
        return new Vector2(-191.0f, -20.0f);
    }

    // =========================================================================
    // PENCARIAN TITIK TANAH DATAR & TEPIAN SUNGAI BEBAS RINTANGAN
    // =========================================================================

    private static Vector3 CariTitikTepiSungaiAman(
        Terrain[] daftarTerrain,
        GameObject riverObj,
        float permukaanAirY,
        Vector3 posPlayer,
        List<Vector3> posisiTerpakai,
        Transform abaikanParent)
    {
        GameObject jembatan = GameObject.Find("PT_Wooden_Bridge_02");
        if (jembatan == null)
        {
            Transform[] semua = UnityEngine.Object.FindObjectsByType<Transform>();
            for (int i = 0; i < semua.Length; i++)
            {
                if (semua[i] != null && semua[i].name.IndexOf("Bridge", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    jembatan = semua[i].gameObject;
                    break;
                }
            }
        }

        Vector2 jangkarUtama = jembatan != null
            ? new Vector2(jembatan.transform.position.x, jembatan.transform.position.z)
            : new Vector2(-45f, -20f);

        for (int rIdx = 2; rIdx <= 14; rIdx++)
        {
            float radius = rIdx * 3.2f;
            const int sudutSteps = 20;
            for (int s = 0; s < sudutSteps; s++)
            {
                float rad = (s * Mathf.PI * 2f / sudutSteps) + (rIdx * 0.27f);
                float wx = jangkarUtama.x + Mathf.Cos(rad) * radius;
                float wz = jangkarUtama.y + Mathf.Sin(rad) * radius;

                if (wx < -224f || wx > 224f || wz < -224f || wz > 224f) continue;
                if (!SampleTerrain(daftarTerrain, wx, wz, out float wy, out float kemiringan)) continue;

                if (wy < permukaanAirY + 0.65f || wy > permukaanAirY + 3.6f) continue;
                if (kemiringan > 23f) continue;
                if (!DekatDenganAliranAirSungai(daftarTerrain, wx, wz, permukaanAirY, 15f)) continue;
                if (!JarakAmanDariTitikLain(wx, wz, posPlayer, 12f, posisiTerpakai, 14f)) continue;

                Vector3 kandidat = new Vector3(wx, wy, wz);
                if (AdaRintanganFisik(kandidat, 2.2f, riverObj, abaikanParent)) continue;

                return kandidat;
            }
        }

        for (float z = -120f; z <= 120f; z += 16f)
        {
            for (float x = -140f; x <= 100f; x += 8f)
            {
                if (!SampleTerrain(daftarTerrain, x, z, out float wy, out float kemiringan)) continue;
                if (wy < permukaanAirY + 0.65f || wy > permukaanAirY + 3.2f) continue;
                if (kemiringan > 23f) continue;
                if (!DekatDenganAliranAirSungai(daftarTerrain, x, z, permukaanAirY, 14f)) continue;
                if (!JarakAmanDariTitikLain(x, z, posPlayer, 12f, posisiTerpakai, 14f)) continue;

                Vector3 kandidat = new Vector3(x, wy, z);
                if (AdaRintanganFisik(kandidat, 2.2f, riverObj, abaikanParent)) continue;
                return kandidat;
            }
        }

        return CariTitikDaratanAman(daftarTerrain, jangkarUtama, permukaanAirY, posPlayer, 10f, posisiTerpakai, abaikanParent, 50f);
    }

    private static bool DekatDenganAliranAirSungai(Terrain[] daftarTerrain, float wx, float wz, float permukaanAirY, float radiusCek)
    {
        const int arah = 8;
        for (int d = 1; d <= 2; d++)
        {
            float r = (radiusCek * 0.5f) * d;
            for (int i = 0; i < arah; i++)
            {
                float a = i * Mathf.PI * 2f / arah;
                if (SampleTerrain(daftarTerrain, wx + Mathf.Cos(a) * r, wz + Mathf.Sin(a) * r, out float hTetangga, out _))
                {
                    if (hTetangga <= permukaanAirY - 0.12f)
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private static Vector3 CariTitikDekatLandmark(
        Terrain[] daftarTerrain,
        Vector2 targetXZ,
        Vector3 pusatLandmark,
        float jarakMinDariPusatLandmark,
        float permukaanAirY,
        Vector3 posPlayer,
        List<Vector3> posisiTerpakai,
        Transform abaikanParent,
        float radiusMaks)
    {
        int langkahMaks = Mathf.Max(4, Mathf.CeilToInt(radiusMaks / 3.2f));
        for (int rIdx = 0; rIdx <= langkahMaks; rIdx++)
        {
            float radius = rIdx * 3.2f;
            int jumlahSudut = rIdx == 0 ? 1 : 16;
            for (int s = 0; s < jumlahSudut; s++)
            {
                float rad = (s * Mathf.PI * 2f / jumlahSudut) + (rIdx * 0.33f);
                float wx = targetXZ.x + Mathf.Cos(rad) * radius;
                float wz = targetXZ.y + Mathf.Sin(rad) * radius;

                if (wx < -226f || wx > 226f || wz < -226f || wz > 226f) continue;

                if (jarakMinDariPusatLandmark > 0.1f)
                {
                    float dxL = wx - pusatLandmark.x;
                    float dzL = wz - pusatLandmark.z;
                    if ((dxL * dxL + dzL * dzL) < (jarakMinDariPusatLandmark * jarakMinDariPusatLandmark))
                        continue;
                }

                if (!SampleTerrain(daftarTerrain, wx, wz, out float wy, out float kemiringan)) continue;
                if (wy < permukaanAirY + 0.65f || kemiringan > 25f) continue;
                if (!JarakAmanDariTitikLain(wx, wz, posPlayer, 8f, posisiTerpakai, 12f)) continue;

                Vector3 kandidat = new Vector3(wx, wy, wz);
                if (AdaRintanganFisik(kandidat, 2.1f, null, abaikanParent)) continue;

                return kandidat;
            }
        }

        return CariTitikDaratanAman(daftarTerrain, targetXZ, permukaanAirY, posPlayer, 6f, posisiTerpakai, abaikanParent, radiusMaks + 20f);
    }

    private static Vector3 CariTitikDaratanAman(
        Terrain[] daftarTerrain,
        Vector2 targetXZ,
        float permukaanAirY,
        Vector3 posPlayer,
        float jarakMinPlayer,
        List<Vector3> posisiTerpakai,
        Transform abaikanParent,
        float radiusMaks)
    {
        int langkahMaks = Mathf.Max(4, Mathf.CeilToInt(radiusMaks / 3.5f));
        for (int rIdx = 0; rIdx <= langkahMaks; rIdx++)
        {
            float radius = rIdx * 3.5f;
            int jumlahSudut = rIdx == 0 ? 1 : 16;

            for (int s = 0; s < jumlahSudut; s++)
            {
                float rad = (s * Mathf.PI * 2f / jumlahSudut) + (rIdx * 0.38f);
                float wx = targetXZ.x + Mathf.Cos(rad) * radius;
                float wz = targetXZ.y + Mathf.Sin(rad) * radius;

                if (wx < -227f || wx > 227f || wz < -227f || wz > 227f) continue;
                if (!SampleTerrain(daftarTerrain, wx, wz, out float wy, out float kemiringan)) continue;
                if (wy < permukaanAirY + 0.65f || kemiringan > 25f) continue;
                if (!JarakAmanDariTitikLain(wx, wz, posPlayer, jarakMinPlayer, posisiTerpakai, 12f)) continue;

                Vector3 kandidat = new Vector3(wx, wy, wz);
                if (AdaRintanganFisik(kandidat, 2.1f, null, abaikanParent)) continue;

                return kandidat;
            }
        }

        SampleTerrain(daftarTerrain, targetXZ.x, targetXZ.y, out float fallbackY, out _);
        return new Vector3(targetXZ.x, Mathf.Max(permukaanAirY + 0.8f, fallbackY), targetXZ.y);
    }

    private static bool JarakAmanDariTitikLain(
        float wx,
        float wz,
        Vector3 posPlayer,
        float minKePlayer,
        List<Vector3> terpakai,
        float minAntarItem)
    {
        float dxP = wx - posPlayer.x;
        float dzP = wz - posPlayer.z;
        if ((dxP * dxP + dzP * dzP) < (minKePlayer * minKePlayer))
            return false;

        float minSq = minAntarItem * minAntarItem;
        for (int i = 0; i < terpakai.Count; i++)
        {
            float dx = wx - terpakai[i].x;
            float dz = wz - terpakai[i].z;
            if ((dx * dx + dz * dz) < minSq)
                return false;
        }
        return true;
    }

    private static bool AdaRintanganFisik(Vector3 titikTanah, float radius, GameObject abaikanObj, Transform abaikanParent)
    {
        Collider[] hits = Physics.OverlapSphere(titikTanah + Vector3.up * 1.25f, radius, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            if (c == null || c is TerrainCollider) continue;
            if (abaikanObj != null && (c.gameObject == abaikanObj || c.transform.IsChildOf(abaikanObj.transform))) continue;
            if (abaikanParent != null && c.transform.IsChildOf(abaikanParent)) continue;

            if (c.GetComponentInParent<PeatFire>() != null || c.GetComponentInParent<FlammableTree>() != null)
                return true;

            if (c.isTrigger) continue;

            string n = c.gameObject.name;
            if (n == "Ground" ||
                n.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Flower", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Mushroom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Plant", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                continue;
            }

            return true;
        }
        return false;
    }

    private static bool SampleTerrain(Terrain[] daftarTerrain, float wx, float wz, out float wy, out float kemiringan)
    {
        if (daftarTerrain != null)
        {
            for (int i = 0; i < daftarTerrain.Length; i++)
            {
                Terrain t = daftarTerrain[i];
                if (t == null || t.terrainData == null) continue;
                Vector3 p = t.transform.position;
                Vector3 s = t.terrainData.size;
                if (wx >= p.x && wx <= p.x + s.x && wz >= p.z && wz <= p.z + s.z)
                {
                    float nx = Mathf.Clamp01((wx - p.x) / s.x);
                    float nz = Mathf.Clamp01((wz - p.z) / s.z);
                    wy = t.SampleHeight(new Vector3(wx, 0f, wz)) + p.y;
                    kemiringan = t.terrainData.GetSteepness(nx, nz);
                    return true;
                }
            }
        }

        if (Physics.Raycast(new Vector3(wx, 120f, wz), Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
        {
            wy = hit.point.y;
            kemiringan = Vector3.Angle(hit.normal, Vector3.up);
            return true;
        }

        wy = 10f;
        kemiringan = 0f;
        return false;
    }

    private static float AmbilPermukaanAirSungai(out GameObject riverObj)
    {
        riverObj = GameObject.Find("RiverWater");
        if (riverObj != null)
        {
            Collider col = riverObj.GetComponent<Collider>();
            if (col != null) return col.bounds.max.y;
            return riverObj.transform.position.y;
        }
        return 8.1f;
    }

    private static Vector3 AmbilPosisiPlayer()
    {
        PlayerMovement pm = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        if (pm != null) return pm.transform.position;
        GameObject p = GameObject.Find("Player");
        return p != null ? p.transform.position : new Vector3(-210.7f, 21.9f, 214.5f);
    }

    private static Vector3 AmbilPusatVisual(GameObject go)
    {
        if (go == null) return Vector3.zero;
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(false);
        Bounds b = default;
        bool ada = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null || renderers[i] is ParticleSystemRenderer) continue;
            if (!ada)
            {
                b = renderers[i].bounds;
                ada = true;
            }
            else
            {
                b.Encapsulate(renderers[i].bounds);
            }
        }
        return ada ? b.center : go.transform.position;
    }

    // =========================================================================
    // GENERATOR MESH & MATERIAL PROSEDURAL PEDESTAL COLLECTIBLE
    // =========================================================================

    private static void PastikanMeshPedestalTersedia()
    {
        if (_meshAlasPedestal == null)
        {
            _meshAlasPedestal = BuatMeshSilinderPipih("Mesh_AlasPedestalCollectible", 0.56f, 0.64f, 0.055f, 16);
        }
        if (_meshCincinPendar == null)
        {
            _meshCincinPendar = BuatMeshCincinDatar("Mesh_CincinPendarCollectible", 0.67f, 0.80f, 24);
        }
        if (_meshPenandaBerlian == null)
        {
            _meshPenandaBerlian = BuatMeshOktahedron("Mesh_BeaconBerlianCollectible");
        }
    }

    private static Mesh BuatMeshSilinderPipih(string nama, float rAtas, float rBawah, float tinggi, int seg)
    {
        List<Vector3> v = new List<Vector3>(seg * 4 + 2);
        List<int> t = new List<int>(seg * 12);

        float hy = tinggi * 0.5f;
        int pusatAtas = 0;
        v.Add(new Vector3(0f, hy, 0f));

        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            v.Add(new Vector3(Mathf.Cos(a) * rAtas, hy, Mathf.Sin(a) * rAtas));
        }

        for (int i = 0; i < seg; i++)
        {
            int curr = 1 + i;
            int next = 1 + ((i + 1) % seg);
            t.Add(pusatAtas);
            t.Add(next);
            t.Add(curr);
        }

        int awalSisi = v.Count;
        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            float cs = Mathf.Cos(a);
            float sn = Mathf.Sin(a);
            v.Add(new Vector3(cs * rAtas, hy, sn * rAtas));
            v.Add(new Vector3(cs * rBawah, -hy, sn * rBawah));
        }

        for (int i = 0; i < seg; i++)
        {
            int next = (i + 1) % seg;
            int a0 = awalSisi + i * 2;
            int b0 = awalSisi + i * 2 + 1;
            int a1 = awalSisi + next * 2;
            int b1 = awalSisi + next * 2 + 1;

            t.Add(a0); t.Add(a1); t.Add(b1);
            t.Add(a0); t.Add(b1); t.Add(b0);
        }

        Mesh m = new Mesh { name = nama };
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuatMeshCincinDatar(string nama, float rDalam, float rLuar, int seg)
    {
        Vector3[] v = new Vector3[seg * 2];
        int[] t = new int[seg * 6];

        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            float cs = Mathf.Cos(a);
            float sn = Mathf.Sin(a);
            v[i * 2] = new Vector3(cs * rDalam, 0f, sn * rDalam);
            v[i * 2 + 1] = new Vector3(cs * rLuar, 0f, sn * rLuar);
        }

        for (int i = 0; i < seg; i++)
        {
            int next = (i + 1) % seg;
            int d0 = i * 2;
            int l0 = i * 2 + 1;
            int d1 = next * 2;
            int l1 = next * 2 + 1;

            int ti = i * 6;
            t[ti] = d0; t[ti + 1] = d1; t[ti + 2] = l1;
            t[ti + 3] = d0; t[ti + 4] = l1; t[ti + 5] = l0;
        }

        Mesh m = new Mesh { name = nama };
        m.vertices = v;
        m.triangles = t;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuatMeshOktahedron(string nama)
    {
        Vector3 atas = new Vector3(0f, 0.5f, 0f);
        Vector3 bawah = new Vector3(0f, -0.5f, 0f);
        Vector3[] s =
        {
            new Vector3(0.5f, 0f, 0f),
            new Vector3(0f, 0f, 0.5f),
            new Vector3(-0.5f, 0f, 0f),
            new Vector3(0f, 0f, -0.5f)
        };

        List<Vector3> v = new List<Vector3>(24);
        List<int> t = new List<int>(24);

        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            int idx = v.Count;
            v.Add(atas); v.Add(s[next]); v.Add(s[i]);
            t.Add(idx); t.Add(idx + 1); t.Add(idx + 2);

            idx = v.Count;
            v.Add(bawah); v.Add(s[i]); v.Add(s[next]);
            t.Add(idx); t.Add(idx + 1); t.Add(idx + 2);
        }

        Mesh m = new Mesh { name = nama };
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Material BuatMatLit(string nama, Color warna, float smoothness)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (sh == null) sh = Shader.Find("Standard");

        Material mat = new Material(sh) { name = nama };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", warna);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", warna);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        return mat;
    }

    private static Material BuatMatUnlit(string nama, Color warna)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");

        Material mat = new Material(sh) { name = nama };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", warna);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", warna);
        return mat;
    }
}
