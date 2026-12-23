using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Generator model 3D Low-Poly Flat-Shaded untuk ketiga peralatan tangan pemain:
/// 1. APAR (Tabung pemadam merah, katup metalik, tuas genggam, selang & corong semprot hitam)
/// 2. Cangkul (Gagang kayu panjang, kolong besi tempa, & mata cangkul baja miring tajam)
/// 3. Jaring (Gagang tongkat kayu, simpang Y & bingkai lingkaran logam, serta kantong jaring 3D berlubang)
/// Seluruh material memakai shader URP Lit sehingga bebas masalah missing/pink shader.
/// </summary>
public static class ProceduralHandToolsBuilder
{
    public static GameObject BuatModel3DTool(JenisItemTangan jenis, Transform parent)
    {
        switch (jenis)
        {
            case JenisItemTangan.AparPemadam:
                return BuatModelApar(parent);
            case JenisItemTangan.Cangkul:
                return BuatModelCangkul(parent);
            case JenisItemTangan.Jaring:
                return BuatModelJaring(parent);
            case JenisItemTangan.EmberAir:
                return BuatModelEmberAir(parent);
            case JenisItemTangan.Peta:
                return BuatModelPeta(parent);
            case JenisItemTangan.Medkit:
                return BuatModelMedkit(parent);
            case JenisItemTangan.TabungOksigen:
                return BuatModelTabungOksigen(parent);
            case JenisItemTangan.Tranquilizer:
                return BuatModelTranquilizer(parent);
            case JenisItemTangan.Tali:
                return BuatModelTali(parent);
            default:
                return null;
        }
    }

    // =========================================================================
    // 1. MODEL 3D APAR PEMADAM
    // =========================================================================

    private static GameObject BuatModelApar(Transform parent)
    {
        GameObject root = new GameObject("Tool3D_APAR");
        if (parent != null) root.transform.SetParent(parent, false);
        // Posisi pas di genggaman tangan kanan FPP menghadap ke depan
        root.transform.localPosition = new Vector3(0.03f, -0.10f, 0.14f);
        root.transform.localRotation = Quaternion.Euler(8f, -8f, 0f);
        root.transform.localScale = Vector3.one;

        FlatMeshBuilder b = new FlatMeshBuilder(3);
        const int SUB_MERAH = 0;
        const int SUB_HITAM = 1;
        const int SUB_PERAK = 2;

        // Tabung utama silinder segi-10 vertikal
        Vector3[] rBot = BuatCincin(new Vector3(0f, -0.18f, 0f), 0.064f, 10);
        Vector3[] rMid = BuatCincin(new Vector3(0f, 0.08f, 0f), 0.064f, 10);
        Vector3[] rBah = BuatCincin(new Vector3(0f, 0.14f, 0f), 0.052f, 10);
        Vector3[] rTop = BuatCincin(new Vector3(0f, 0.17f, 0f), 0.024f, 10);

        b.TambahTutup(rBot, Vector3.down, SUB_HITAM);
        // Sabuk alas hitam tipis
        Vector3[] rAlas = BuatCincin(new Vector3(0f, -0.15f, 0f), 0.066f, 10);
        b.TambahSabuk(rBot, rAlas, SUB_HITAM);
        b.TambahSabuk(rAlas, rMid, SUB_MERAH);
        b.TambahSabuk(rMid, rBah, SUB_MERAH);
        b.TambahSabuk(rBah, rTop, SUB_MERAH);
        b.TambahTutup(rTop, Vector3.up, SUB_MERAH);

        // Leher katup logam perak + manometer kecil
        Vector3[] v0 = BuatCincin(new Vector3(0f, 0.17f, 0f), 0.020f, 8);
        Vector3[] v1 = BuatCincin(new Vector3(0f, 0.225f, 0f), 0.020f, 8);
        b.TambahSabuk(v0, v1, SUB_PERAK);
        b.TambahTutup(v1, Vector3.up, SUB_PERAK);

        // Tuas genggam bawah & tuas tekan atas (mengarah ke belakang -Z agar pas digenggam)
        b.TambahBalokTerarah(new Vector3(0f, 0.205f, 0f), new Vector3(0f, 0.19f, -0.11f), 0.016f, 0.009f, SUB_HITAM);
        b.TambahBalokTerarah(new Vector3(0f, 0.225f, 0.005f), new Vector3(0f, 0.245f, -0.105f), 0.016f, 0.008f, SUB_PERAK);

        // Selang karet melengkung ke depan (+Z) & corong semprot melebar
        Vector3 h0 = new Vector3(0f, 0.205f, 0.018f);
        Vector3 h1 = new Vector3(0.015f, 0.185f, 0.095f);
        Vector3 h2 = new Vector3(0.010f, 0.145f, 0.165f);
        b.TambahPipaSegmen(h0, h1, 0.011f, 0.011f, 6, SUB_HITAM);
        b.TambahPipaSegmen(h1, h2, 0.011f, 0.012f, 6, SUB_HITAM);

        // Corong semprot APAR (Nozzle Horn) menghadap depan (+Z)
        Vector3 corongPangkal = h2;
        Vector3 corongUjung = h2 + new Vector3(-0.005f, -0.01f, 0.115f);
        b.TambahPipaSegmen(corongPangkal, corongUjung, 0.013f, 0.034f, 8, SUB_HITAM);

        PasangKomponenMesh(
            root,
            b.Bangun("Mesh_Tool_APAR"),
            new Material[]
            {
                BuatMat("Mat_AparMerah", new Color(0.86f, 0.14f, 0.12f, 1f), 0.35f),
                BuatMat("Mat_AparHitam", new Color(0.13f, 0.14f, 0.16f, 1f), 0.18f),
                BuatMat("Mat_AparPerak", new Color(0.78f, 0.81f, 0.85f, 1f), 0.55f)
            }
        );

        return root;
    }

    // =========================================================================
    // 2. MODEL 3D CANGKUL
    // =========================================================================

    private static GameObject BuatModelCangkul(Transform parent)
    {
        GameObject root = new GameObject("Tool3D_Cangkul");
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0.04f, -0.14f, 0.08f);
        root.transform.localRotation = Quaternion.Euler(38f, -12f, 6f);
        root.transform.localScale = Vector3.one;

        FlatMeshBuilder b = new FlatMeshBuilder(3);
        const int SUB_KAYU = 0;
        const int SUB_BESI = 1;
        const int SUB_TAJAM = 2;

        // Gagang kayu panjang dari bawah genggaman ke atas-depan
        Vector3 gBawah = new Vector3(0f, -0.16f, -0.04f);
        Vector3 gTengah = new Vector3(0f, 0.16f, 0.04f);
        Vector3 gUjung = new Vector3(0f, 0.50f, 0.12f);

        b.TambahPipaSegmen(gBawah, gTengah, 0.021f, 0.022f, 7, SUB_KAYU);
        b.TambahPipaSegmen(gTengah, gUjung, 0.022f, 0.024f, 7, SUB_KAYU);

        // Kolong cincin pengikat besi tempa di ujung gagang
        Vector3 kAwal = Vector3.Lerp(gTengah, gUjung, 0.86f);
        Vector3 kAkhir = gUjung + new Vector3(0f, 0.035f, 0.01f);
        b.TambahPipaSegmen(kAwal, kAkhir, 0.030f, 0.031f, 8, SUB_BESI);

        // Leher & Daun Mata Cangkul Baja Lebar (menekuk ~72 derajat ke arah depan-bawah agar khas cangkul)
        Vector3 pangkalMata = Vector3.Lerp(kAwal, kAkhir, 0.65f) + new Vector3(0f, 0f, 0.02f);
        Vector3 tengahMata = pangkalMata + new Vector3(0f, -0.065f, 0.135f);
        Vector3 batasTajam = tengahMata + new Vector3(0f, -0.045f, 0.085f);
        Vector3 ujungTajam = batasTajam + new Vector3(0f, -0.018f, 0.032f);

        b.TambahPelatMataCangkul(pangkalMata, tengahMata, 0.075f, 0.155f, 0.014f, 0.010f, SUB_BESI);
        b.TambahPelatMataCangkul(tengahMata, batasTajam, 0.155f, 0.168f, 0.010f, 0.007f, SUB_BESI);
        // Ujung mata cangkul baja perak tajam
        b.TambahPelatMataCangkul(batasTajam, ujungTajam, 0.168f, 0.172f, 0.007f, 0.002f, SUB_TAJAM);

        PasangKomponenMesh(
            root,
            b.Bangun("Mesh_Tool_Cangkul"),
            new Material[]
            {
                BuatMat("Mat_GagangKayuCangkul", new Color(0.52f, 0.34f, 0.18f, 1f), 0.15f),
                BuatMat("Mat_BesiCangkul", new Color(0.22f, 0.24f, 0.27f, 1f), 0.30f),
                BuatMat("Mat_MataTajamCangkul", new Color(0.76f, 0.79f, 0.83f, 1f), 0.55f)
            }
        );

        return root;
    }

    // =========================================================================
    // 3. MODEL 3D JARING (TONGKAT + BINGKAI LINGKARAN + KANTONG JARING BERLUBANG)
    // =========================================================================

    private static GameObject BuatModelJaring(Transform parent)
    {
        GameObject root = new GameObject("Tool3D_Jaring");
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0.05f, -0.13f, 0.10f);
        root.transform.localRotation = Quaternion.Euler(44f, -10f, 4f);
        root.transform.localScale = Vector3.one;

        FlatMeshBuilder b = new FlatMeshBuilder(3);
        const int SUB_GAGANG = 0;
        const int SUB_BINGKAI = 1;
        const int SUB_TALI_JARING = 2;

        // 1. Gagang tongkat panjang
        Vector3 pBawah = new Vector3(0f, -0.18f, 0f);
        Vector3 pAtas = new Vector3(0f, 0.36f, 0f);
        b.TambahPipaSegmen(pBawah, pAtas, 0.018f, 0.017f, 7, SUB_GAGANG);

        // 2. Konektor Y & Bingkai Lingkaran (Hoop) di bidang X-Y menghadap depan (+Z)
        Vector3 pusatHoop = new Vector3(0f, 0.62f, 0f);
        float radiusX = 0.20f;
        float radiusY = 0.23f;
        const int segHoop = 14;

        Vector3[] titikHoop = new Vector3[segHoop];
        for (int i = 0; i < segHoop; i++)
        {
            float rad = (i * Mathf.PI * 2f / segHoop) - (Mathf.PI * 0.5f);
            titikHoop[i] = pusatHoop + new Vector3(Mathf.Cos(rad) * radiusX, Mathf.Sin(rad) * radiusY, 0f);
        }

        // Sambungan cabang Y dari ujung gagang ke bawah bingkai lingkaran
        b.TambahPipaSegmen(pAtas, titikHoop[0] + new Vector3(-0.04f, 0.01f, 0f), 0.013f, 0.011f, 5, SUB_BINGKAI);
        b.TambahPipaSegmen(pAtas, titikHoop[0] + new Vector3(0.04f, 0.01f, 0f), 0.013f, 0.011f, 5, SUB_BINGKAI);

        for (int i = 0; i < segHoop; i++)
        {
            int next = (i + 1) % segHoop;
            b.TambahPipaSegmen(titikHoop[i], titikHoop[next], 0.011f, 0.011f, 5, SUB_BINGKAI);
        }

        // 3. Kantong Anyaman Jaring 3D Berlubang (cincin-cincin tali + rusuk memanjang ke belakang -Z)
        int jumlahCincinKantong = 4;
        Vector3[][] cincinJaring = new Vector3[jumlahCincinKantong + 1][];
        cincinJaring[0] = titikHoop;

        for (int L = 1; L <= jumlahCincinKantong; L++)
        {
            float t = L / (float)jumlahCincinKantong;
            float skalaR = Mathf.Lerp(1.0f, 0.28f, t * t);
            float kedalamanZ = -Mathf.Sin(t * Mathf.PI * 0.5f) * 0.34f;
            float turunY = -t * 0.06f; // Sedikit menjuntai alami karena gravitasi

            cincinJaring[L] = new Vector3[segHoop];
            for (int i = 0; i < segHoop; i++)
            {
                float rad = (i * Mathf.PI * 2f / segHoop) - (Mathf.PI * 0.5f) + (L * 0.12f);
                cincinJaring[L][i] = pusatHoop + new Vector3(
                    Mathf.Cos(rad) * radiusX * skalaR,
                    Mathf.Sin(rad) * radiusY * skalaR + turunY,
                    kedalamanZ
                );
            }

            // Cincin tali melingkar
            for (int i = 0; i < segHoop; i++)
            {
                int next = (i + 1) % segHoop;
                b.TambahPipaSegmen(cincinJaring[L][i], cincinJaring[L][next], 0.0042f, 0.0042f, 4, SUB_TALI_JARING);
            }
        }

        // Tali silang diagonal pembentuk mata jaring (diamond mesh)
        Vector3 ujungKantong = pusatHoop + new Vector3(0f, -0.07f, -0.37f);
        for (int L = 0; L < jumlahCincinKantong; L++)
        {
            for (int i = 0; i < segHoop; i++)
            {
                int next = (i + 1) % segHoop;
                b.TambahPipaSegmen(cincinJaring[L][i], cincinJaring[L + 1][i], 0.0040f, 0.0038f, 4, SUB_TALI_JARING);
                if (i % 2 == 0)
                {
                    b.TambahPipaSegmen(cincinJaring[L][i], cincinJaring[L + 1][next], 0.0034f, 0.0034f, 4, SUB_TALI_JARING);
                }
            }
        }

        // Simpul penutup ujung kantong jaring
        for (int i = 0; i < segHoop; i += 2)
        {
            b.TambahPipaSegmen(cincinJaring[jumlahCincinKantong][i], ujungKantong, 0.0038f, 0.0035f, 4, SUB_TALI_JARING);
        }

        PasangKomponenMesh(
            root,
            b.Bangun("Mesh_Tool_Jaring"),
            new Material[]
            {
                BuatMat("Mat_GagangJaring", new Color(0.62f, 0.46f, 0.25f, 1f), 0.16f),
                BuatMat("Mat_BingkaiJaring", new Color(0.18f, 0.36f, 0.42f, 1f), 0.38f),
                BuatMat("Mat_TaliJaring", new Color(0.86f, 0.92f, 0.88f, 1f), 0.12f)
            }
        );

        return root;
    }

    // =========================================================================
    // 4. MODEL 3D EMBER AIR
    // =========================================================================

    public static GameObject BuatModelEmberAir(Transform parent)
    {
        GameObject root = new GameObject("Tool3D_EmberAir");
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0.04f, -0.15f, 0.14f);
        root.transform.localRotation = Quaternion.Euler(6f, -10f, 0f);
        root.transform.localScale = Vector3.one;

        FlatMeshBuilder b = new FlatMeshBuilder(2);
        const int SUB_EMBER = 0;
        const int SUB_GAGANG_LOGAM = 1;

        const int seg = 12;
        Vector3[] rAlasLuar = BuatCincin(new Vector3(0f, -0.14f, 0f), 0.085f, seg);
        Vector3[] rAtasLuar = BuatCincin(new Vector3(0f, 0.08f, 0f), 0.118f, seg);
        Vector3[] rBibirLuar = BuatCincin(new Vector3(0f, 0.098f, 0f), 0.124f, seg);
        Vector3[] rBibirDalam = BuatCincin(new Vector3(0f, 0.098f, 0f), 0.110f, seg);
        Vector3[] rDasarDalam = BuatCincin(new Vector3(0f, -0.132f, 0f), 0.078f, seg);

        b.TambahTutup(rAlasLuar, Vector3.down, SUB_EMBER);
        b.TambahSabuk(rAlasLuar, rAtasLuar, SUB_EMBER);
        b.TambahSabuk(rAtasLuar, rBibirLuar, SUB_EMBER);
        b.TambahSabuk(rBibirLuar, rBibirDalam, SUB_EMBER);
        // Dinding & dasar bagian dalam penuh agar saat air kosong (0%) bagian dalam ember tetap utuh terlihat kosong
        b.TambahSabuk(rBibirDalam, rDasarDalam, SUB_EMBER);
        b.TambahTutup(rDasarDalam, Vector3.up, SUB_EMBER);

        // Gagang kawat besi melengkung di atas bibir ember
        const int segGagang = 8;
        Vector3 prevTitik = new Vector3(-0.118f, 0.092f, 0f);
        for (int i = 1; i <= segGagang; i++)
        {
            float rad = Mathf.PI * (1f - (i / (float)segGagang));
            Vector3 nextTitik = new Vector3(Mathf.Cos(rad) * 0.118f, 0.092f + Mathf.Sin(rad) * 0.125f, 0f);
            b.TambahPipaSegmen(prevTitik, nextTitik, 0.007f, 0.007f, 5, SUB_GAGANG_LOGAM);
            prevTitik = nextTitik;
        }

        PasangKomponenMesh(
            root,
            b.Bangun("Mesh_Tool_EmberAir"),
            new Material[]
            {
                BuatMat("Mat_BadanEmber", new Color(0.18f, 0.46f, 0.78f, 1f), 0.32f),
                BuatMat("Mat_GagangEmber", new Color(0.76f, 0.79f, 0.84f, 1f), 0.55f)
            }
        );

        // Permukaan air terpisah di dalam ember agar bisa kosong (nonaktif) dan naik/turun sesuai isi air aktual
        GameObject airObj = new GameObject("VisualAirDalamEmber");
        airObj.transform.SetParent(root.transform, false);
        airObj.transform.localPosition = new Vector3(0f, 0.055f, 0f);

        FlatMeshBuilder bAir = new FlatMeshBuilder(1);
        Vector3[] rPermukaanAir = BuatCincin(Vector3.zero, 0.104f, seg);
        bAir.TambahTutup(rPermukaanAir, Vector3.up, 0);

        PasangKomponenMesh(
            airObj,
            bAir.Bangun("Mesh_IsiAirEmber"),
            new Material[]
            {
                BuatMat("Mat_IsiAirEmber", new Color(0.24f, 0.74f, 0.96f, 1f), 0.78f)
            }
        );
        airObj.SetActive(false);

        return root;
    }

    public static void PerbaruiVisualIsiAirEmber(GameObject objekEmber, float rasioIsiAir)
    {
        if (objekEmber == null) return;

        Transform trAir = CariChildRekursif(objekEmber.transform, "VisualAirDalamEmber");
        if (trAir == null) return;

        bool adaAir = rasioIsiAir > 0.01f;
        if (trAir.gameObject.activeSelf != adaAir)
        {
            trAir.gameObject.SetActive(adaAir);
        }

        if (adaAir)
        {
            float t = Mathf.Clamp01(rasioIsiAir);
            float posY = Mathf.Lerp(-0.115f, 0.055f, t);
            float skalaXZ = Mathf.Lerp(0.76f, 1.0f, t);
            trAir.localPosition = new Vector3(0f, posY, 0f);
            trAir.localScale = new Vector3(skalaXZ, 1f, skalaXZ);
        }
    }

    private static Transform CariChildRekursif(Transform induk, string nama)
    {
        if (induk == null) return null;
        for (int i = 0; i < induk.childCount; i++)
        {
            Transform anak = induk.GetChild(i);
            if (anak.name == nama) return anak;
            Transform hasil = CariChildRekursif(anak, nama);
            if (hasil != null) return hasil;
        }
        return null;
    }

    // =========================================================================
    // 5. MODEL 3D PETA LAPANGAN (PAPAN KLIP + KERTAS TOPOGRAFI + PIN LIVE PEMAIN)
    // =========================================================================

    public static GameObject BuatModelPeta(Transform parent)
    {
        GameObject root = new GameObject("Tool3D_Peta");
        if (parent != null) root.transform.SetParent(parent, false);
        // Posisi miring nyaman menghadap mata pemain di sisi kanan-tengah FPP
        root.transform.localPosition = new Vector3(-0.04f, 0.02f, 0.11f);
        root.transform.localRotation = Quaternion.Euler(20f, -14f, 2f);
        root.transform.localScale = Vector3.one;

        FlatMeshBuilder b = new FlatMeshBuilder(3);
        const int SUB_PAPAN_KAYU = 0;
        const int SUB_KERTAS = 1;
        const int SUB_KLIP_LOGAM = 2;

        // 1. Papan alas kayu lapangan (0.276m x 0.292m x 0.010m)
        TambahKotak3D(b, new Vector3(0f, 0f, 0.002f), new Vector3(0.276f, 0.292f, 0.010f), SUB_PAPAN_KAYU);

        // 2. Lembaran kertas perkamen peta di bagian depan (-Z menghadap kamera) + gulungan lipatan tipis di tepi kiri/kanan
        TambahKotak3D(b, new Vector3(0f, -0.005f, -0.0042f), new Vector3(0.252f, 0.256f, 0.003f), SUB_KERTAS);
        b.TambahPipaSegmen(
            new Vector3(-0.128f, -0.133f, -0.0045f),
            new Vector3(-0.128f, 0.123f, -0.0045f),
            0.0055f, 0.0055f, 7, SUB_KERTAS
        );
        b.TambahPipaSegmen(
            new Vector3(0.128f, -0.133f, -0.0045f),
            new Vector3(0.128f, 0.123f, -0.0045f),
            0.0055f, 0.0055f, 7, SUB_KERTAS
        );

        // 3. Penjepit kuningan / logam di bagian atas papan klip
        TambahKotak3D(b, new Vector3(0f, 0.132f, -0.0055f), new Vector3(0.096f, 0.022f, 0.010f), SUB_KLIP_LOGAM);
        TambahKotak3D(b, new Vector3(0f, 0.146f, -0.0045f), new Vector3(0.044f, 0.012f, 0.008f), SUB_KLIP_LOGAM);

        PasangKomponenMesh(
            root,
            b.Bangun("Mesh_Tool_PetaPapan"),
            new Material[]
            {
                BuatMat("Mat_PapanPetaKayu", new Color(0.36f, 0.23f, 0.13f, 1f), 0.22f),
                BuatMat("Mat_KertasPerkamenPeta", new Color(0.90f, 0.85f, 0.72f, 1f), 0.08f),
                BuatMat("Mat_KlipPetaLogam", new Color(0.78f, 0.66f, 0.28f, 1f), 0.58f)
            }
        );

        // 4. Bidang quad ber-UV penuh untuk merender tekstur bentuk map sebenarnya di permukaan kertas
        const float ukuranQuad = 0.236f;
        GameObject quadObj = new GameObject("BidangGambarPeta3D");
        quadObj.transform.SetParent(root.transform, false);
        quadObj.transform.localPosition = new Vector3(0f, -0.005f, -0.0064f);
        quadObj.transform.localRotation = Quaternion.identity;

        Mesh quadMesh = BuatMeshQuadPetaBerUV(ukuranQuad, ukuranQuad);
        MeshFilter qMf = quadObj.AddComponent<MeshFilter>();
        MeshRenderer qMr = quadObj.AddComponent<MeshRenderer>();
        qMf.sharedMesh = quadMesh;
        qMr.sharedMaterial = BuatMatTeksturPeta("Mat_GambarPetaTopografi3D");
        qMr.shadowCastingMode = ShadowCastingMode.Off;
        qMr.receiveShadows = false;

        // 5. Pin Panah 3D Posisi Pemain yang bergerak & berputar real-time di atas kertas peta
        GameObject pinObj = new GameObject("PinPosisiPemain3D");
        pinObj.transform.SetParent(quadObj.transform, false);
        pinObj.transform.localPosition = new Vector3(0f, 0f, -0.0018f);
        pinObj.transform.localRotation = Quaternion.identity;

        FlatMeshBuilder pinBuilder = new FlatMeshBuilder(2);
        Vector3 puncak = new Vector3(0f, 0.011f, -0.0006f);
        Vector3 kiriBawah = new Vector3(-0.0075f, -0.008f, -0.0006f);
        Vector3 kananBawah = new Vector3(0.0075f, -0.008f, -0.0006f);
        Vector3 lekukEkor = new Vector3(0f, -0.0035f, -0.0006f);
        // Sisi depan menghadap -Z (ke arah mata pemain)
        pinBuilder.TambahSegitiga(puncak, lekukEkor, kiriBawah, 0);
        pinBuilder.TambahSegitiga(puncak, kananBawah, lekukEkor, 0);
        // Titik inti emas kecil di tengah panah
        Vector3[] cincinInti = BuatCincinXY(new Vector3(0f, -0.0005f, -0.0011f), 0.0026f, 6);
        pinBuilder.TambahTutup(cincinInti, Vector3.back, 1);

        PasangKomponenMesh(
            pinObj,
            pinBuilder.Bangun("Mesh_PinPemainPeta3D"),
            new Material[]
            {
                BuatMatUnlitWarna("Mat_PinPanahMerah", new Color(0.98f, 0.20f, 0.15f, 1f)),
                BuatMatUnlitWarna("Mat_PinIntiKuning", new Color(1.0f, 0.94f, 0.72f, 1f))
            }
        );

        HandheldMap3DUpdater updater = root.AddComponent<HandheldMap3DUpdater>();
        updater.rendererBidangPeta = qMr;
        updater.pinPemain3D = pinObj.transform;
        updater.ukuranBidangKertas = new Vector2(ukuranQuad, ukuranQuad);
        updater.tinggiPinDariKertas = -0.0018f;

        return root;
    }

    private static void TambahKotak3D(FlatMeshBuilder b, Vector3 pusat, Vector3 ukuran, int sub)
    {
        Vector3 awal = pusat - new Vector3(0f, 0f, ukuran.z * 0.5f);
        Vector3 akhir = pusat + new Vector3(0f, 0f, ukuran.z * 0.5f);
        b.TambahBalokTerarah(awal, akhir, ukuran.x, ukuran.y, sub);
    }

    private static Vector3[] BuatCincinXY(Vector3 pusat, float radius, int segmen)
    {
        Vector3[] r = new Vector3[segmen];
        for (int i = 0; i < segmen; i++)
        {
            float a = i * Mathf.PI * 2f / segmen;
            r[i] = pusat + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
        }
        return r;
    }

    private static Mesh BuatMeshQuadPetaBerUV(float lebar, float tinggi)
    {
        float hx = lebar * 0.5f;
        float hy = tinggi * 0.5f;

        Mesh m = new Mesh { name = "Mesh_QuadGambarPeta3D" };
        m.vertices = new Vector3[]
        {
            new Vector3(-hx, -hy, 0f),
            new Vector3(-hx,  hy, 0f),
            new Vector3( hx,  hy, 0f),
            new Vector3( hx, -hy, 0f)
        };
        m.normals = new Vector3[]
        {
            Vector3.back,
            Vector3.back,
            Vector3.back,
            Vector3.back
        };
        m.uv = new Vector2[]
        {
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 0f)
        };
        m.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateBounds();
        return m;
    }

    private static Material BuatMatTeksturPeta(string nama)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Unlit/Texture");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");

        Material mat = new Material(sh) { name = nama };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
        return mat;
    }

    // =========================================================================
    // 6. MODEL 3D MEDKIT & TABUNG OKSIGEN (ITEM SUPPLAI)
    // =========================================================================

    private static GameObject BuatModelMedkit(Transform parent)
    {
        GameObject root = new GameObject("Tool3D_Medkit");
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0.03f, -0.09f, 0.14f);
        root.transform.localRotation = Quaternion.Euler(8f, -18f, 4f);
        root.transform.localScale = Vector3.one;

        FlatMeshBuilder b = new FlatMeshBuilder(3);
        const int SUB_PUTIH = 0;
        const int SUB_MERAH = 1;
        const int SUB_HITAM = 2;

        // Kotak utama medkit
        b.TambahBalokTerarah(new Vector3(0f, -0.09f, 0f), new Vector3(0f, 0.09f, 0f), 0.24f, 0.12f, SUB_PUTIH);
        // Pegangan atas
        b.TambahBalokTerarah(new Vector3(-0.055f, 0.09f, 0f), new Vector3(-0.055f, 0.128f, 0f), 0.022f, 0.024f, SUB_HITAM);
        b.TambahBalokTerarah(new Vector3(0.055f, 0.09f, 0f), new Vector3(0.055f, 0.128f, 0f), 0.022f, 0.024f, SUB_HITAM);
        b.TambahBalokTerarah(new Vector3(-0.065f, 0.122f, 0f), new Vector3(0.065f, 0.122f, 0f), 0.026f, 0.022f, SUB_HITAM);

        // Palang merah di sisi depan & belakang
        b.TambahBalokTerarah(new Vector3(0f, -0.052f, 0.063f), new Vector3(0f, 0.052f, 0.063f), 0.034f, 0.012f, SUB_MERAH);
        b.TambahBalokTerarah(new Vector3(-0.052f, 0f, 0.063f), new Vector3(0.052f, 0f, 0.063f), 0.034f, 0.012f, SUB_MERAH);
        b.TambahBalokTerarah(new Vector3(0f, -0.052f, -0.063f), new Vector3(0f, 0.052f, -0.063f), 0.034f, 0.012f, SUB_MERAH);
        b.TambahBalokTerarah(new Vector3(-0.052f, 0f, -0.063f), new Vector3(0.052f, 0f, -0.063f), 0.034f, 0.012f, SUB_MERAH);

        PasangKomponenMesh(
            root,
            b.Bangun("Mesh_Tool_Medkit"),
            new Material[]
            {
                BuatMat("Mat_MedkitPutih", new Color(0.95f, 0.96f, 0.98f, 1f), 0.28f),
                BuatMat("Mat_MedkitMerah", new Color(0.90f, 0.16f, 0.18f, 1f), 0.30f),
                BuatMat("Mat_MedkitHitam", new Color(0.16f, 0.18f, 0.22f, 1f), 0.22f)
            }
        );
        return root;
    }

    private static GameObject BuatModelTabungOksigen(Transform parent)
    {
        GameObject root = new GameObject("Tool3D_TabungOksigen");
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0.03f, -0.10f, 0.14f);
        root.transform.localRotation = Quaternion.Euler(10f, -10f, 0f);
        root.transform.localScale = Vector3.one;

        FlatMeshBuilder b = new FlatMeshBuilder(3);
        const int SUB_BIRU = 0;
        const int SUB_PERAK = 1;
        const int SUB_HITAM = 2;

        Vector3[] rBot = BuatCincin(new Vector3(0f, -0.16f, 0f), 0.055f, 10);
        Vector3[] rMid = BuatCincin(new Vector3(0f, 0.09f, 0f), 0.055f, 10);
        Vector3[] rBah = BuatCincin(new Vector3(0f, 0.14f, 0f), 0.040f, 10);
        Vector3[] rTop = BuatCincin(new Vector3(0f, 0.165f, 0f), 0.018f, 10);

        b.TambahTutup(rBot, Vector3.down, SUB_BIRU);
        b.TambahSabuk(rBot, rMid, SUB_BIRU);
        b.TambahSabuk(rMid, rBah, SUB_BIRU);
        b.TambahSabuk(rBah, rTop, SUB_BIRU);
        b.TambahTutup(rTop, Vector3.up, SUB_BIRU);

        // Katup & regulator perak di puncak tabung
        b.TambahPipaSegmen(new Vector3(0f, 0.165f, 0f), new Vector3(0f, 0.22f, 0f), 0.017f, 0.017f, 8, SUB_PERAK);
        b.TambahPipaSegmen(new Vector3(0f, 0.20f, 0f), new Vector3(0.032f, 0.20f, 0.015f), 0.012f, 0.014f, 6, SUB_HITAM);

        PasangKomponenMesh(
            root,
            b.Bangun("Mesh_Tool_TabungOksigen"),
            new Material[]
            {
                BuatMat("Mat_OksigenBiru", new Color(0.16f, 0.68f, 0.94f, 1f), 0.45f),
                BuatMat("Mat_OksigenPerak", new Color(0.80f, 0.84f, 0.88f, 1f), 0.62f),
                BuatMat("Mat_OksigenHitam", new Color(0.14f, 0.16f, 0.19f, 1f), 0.25f)
            }
        );
        return root;
    }

    // =========================================================================
    // 7. MODEL 3D TRANQUILIZER & TALI (PENANGANAN HEWAN BUAS)
    // =========================================================================

    private static GameObject BuatModelTranquilizer(Transform parent)
    {
        GameObject root = new GameObject("Tool3D_Tranquilizer");
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0.05f, -0.10f, 0.16f);
        root.transform.localRotation = Quaternion.Euler(2f, -4f, 0f);
        root.transform.localScale = Vector3.one;

        FlatMeshBuilder b = new FlatMeshBuilder(3);
        const int SUB_BADAN = 0;
        const int SUB_LARAS = 1;
        const int SUB_AKSEN = 2;

        // Laras senapan bius
        b.TambahPipaSegmen(new Vector3(0f, 0.02f, -0.02f), new Vector3(0f, 0.02f, 0.30f), 0.014f, 0.014f, 8, SUB_LARAS);
        // Badan utama, pegangan, & popor
        b.TambahBalokTerarah(new Vector3(0f, 0f, -0.10f), new Vector3(0f, 0f, 0.06f), 0.045f, 0.05f, SUB_BADAN);
        b.TambahBalokTerarah(new Vector3(0f, -0.01f, -0.06f), new Vector3(0f, -0.11f, -0.09f), 0.035f, 0.03f, SUB_BADAN);
        b.TambahBalokTerarah(new Vector3(0f, 0f, -0.10f), new Vector3(0f, -0.03f, -0.24f), 0.04f, 0.05f, SUB_BADAN);
        // Tabung CO2 & ujung jarum bius
        b.TambahPipaSegmen(new Vector3(0f, -0.02f, 0.02f), new Vector3(0f, -0.02f, 0.18f), 0.012f, 0.012f, 8, SUB_AKSEN);
        b.TambahPipaSegmen(new Vector3(0f, 0.02f, 0.30f), new Vector3(0f, 0.02f, 0.335f), 0.006f, 0.001f, 6, SUB_AKSEN);
        // Rel bidik & iron sights (belakang + depan) untuk Aim Down Sight (ADS)
        b.TambahBalokTerarah(new Vector3(0f, 0.032f, -0.04f), new Vector3(0f, 0.032f, 0.06f), 0.024f, 0.012f, SUB_LARAS);
        b.TambahBalokTerarah(new Vector3(-0.011f, 0.034f, -0.02f), new Vector3(-0.011f, 0.052f, -0.02f), 0.005f, 0.010f, SUB_LARAS);
        b.TambahBalokTerarah(new Vector3(0.011f, 0.034f, -0.02f), new Vector3(0.011f, 0.052f, -0.02f), 0.005f, 0.010f, SUB_LARAS);
        b.TambahBalokTerarah(new Vector3(0f, 0.030f, 0.275f), new Vector3(0f, 0.050f, 0.275f), 0.005f, 0.008f, SUB_AKSEN);

        PasangKomponenMesh(
            root,
            b.Bangun("Mesh_Tool_Tranquilizer"),
            new Material[]
            {
                BuatMat("Mat_TranquilizerBadan", new Color(0.22f, 0.27f, 0.22f, 1f), 0.25f),
                BuatMat("Mat_TranquilizerLaras", new Color(0.12f, 0.12f, 0.14f, 1f), 0.45f),
                BuatMat("Mat_TranquilizerAksen", new Color(0.96f, 0.76f, 0.18f, 1f), 0.40f)
            }
        );
        return root;
    }

    private static GameObject BuatModelTali(Transform parent)
    {
        GameObject root = new GameObject("Tool3D_Tali");
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(0.03f, -0.12f, 0.18f);
        root.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
        root.transform.localScale = Vector3.one;

        FlatMeshBuilder b = new FlatMeshBuilder(1);
        const int jumlahPutaran = 4;
        const int segPerPutaran = 14;
        const int totalSeg = jumlahPutaran * segPerPutaran;
        const float radius = 0.085f;
        const float langkahY = 0.0045f;
        float yAwal = -totalSeg * 0.5f * langkahY;

        Vector3 titikSebelumnya = Vector3.zero;
        for (int i = 0; i <= totalSeg; i++)
        {
            float sudut = (i / (float)segPerPutaran) * Mathf.PI * 2f;
            Vector3 titik = new Vector3(
                Mathf.Cos(sudut) * radius,
                yAwal + i * langkahY,
                Mathf.Sin(sudut) * radius
            );
            if (i > 0)
            {
                b.TambahPipaSegmen(titikSebelumnya, titik, 0.012f, 0.012f, 6, 0);
            }
            titikSebelumnya = titik;
        }

        // Ujung tali lepas keluar dari gulungan
        Vector3 ujungLepas = titikSebelumnya + new Vector3(0.06f, -0.05f, 0f);
        b.TambahPipaSegmen(titikSebelumnya, ujungLepas, 0.012f, 0.012f, 6, 0);

        PasangKomponenMesh(
            root,
            b.Bangun("Mesh_Tool_Tali"),
            new Material[]
            {
                BuatMat("Mat_Tali", new Color(0.78f, 0.64f, 0.40f, 1f), 0.10f)
            }
        );
        return root;
    }

    private static Material BuatMatUnlitWarna(string nama, Color warna)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");

        Material mat = new Material(sh) { name = nama };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", warna);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", warna);
        return mat;
    }

    private static void PasangKomponenMesh(GameObject go, Mesh mesh, Material[] mats)
    {
        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh;
        mr.sharedMaterials = mats;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
    }

    private static Material BuatMat(string nama, Color warna, float smoothness)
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

    private static Vector3[] BuatCincin(Vector3 pusat, float radius, int segmen)
    {
        Vector3[] r = new Vector3[segmen];
        for (int i = 0; i < segmen; i++)
        {
            float a = i * Mathf.PI * 2f / segmen;
            r[i] = pusat + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
        }
        return r;
    }

    // =========================================================================
    // HELPER FLAT-SHADED MESH BUILDER
    // =========================================================================

    private sealed class FlatMeshBuilder
    {
        private readonly List<Vector3> _verts = new List<Vector3>(512);
        private readonly List<Vector3> _norms = new List<Vector3>(512);
        private readonly List<Vector2> _uvs = new List<Vector2>(512);
        private readonly List<int>[] _tris;

        public FlatMeshBuilder(int submeshes)
        {
            _tris = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++) _tris[i] = new List<int>(256);
        }

        public void TambahSegitiga(Vector3 a, Vector3 b, Vector3 c, int sub)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-9f) return;
            n.Normalize();

            int idx = _verts.Count;
            _verts.Add(a); _verts.Add(b); _verts.Add(c);
            _norms.Add(n); _norms.Add(n); _norms.Add(n);
            _uvs.Add(Vector2.zero); _uvs.Add(Vector2.right); _uvs.Add(Vector2.up);
            _tris[sub].Add(idx); _tris[sub].Add(idx + 1); _tris[sub].Add(idx + 2);
        }

        public void TambahQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int sub)
        {
            TambahSegitiga(a, b, c, sub);
            TambahSegitiga(a, c, d, sub);
        }

        public void TambahSabuk(Vector3[] bawah, Vector3[] atas, int sub)
        {
            int n = bawah.Length;
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                TambahSegitiga(bawah[i], atas[i], atas[next], sub);
                TambahSegitiga(bawah[i], atas[next], bawah[next], sub);
            }
        }

        public void TambahTutup(Vector3[] ring, Vector3 targetNormal, int sub)
        {
            Vector3 c = Vector3.zero;
            for (int i = 0; i < ring.Length; i++) c += ring[i];
            c /= ring.Length;

            for (int i = 0; i < ring.Length; i++)
            {
                int next = (i + 1) % ring.Length;
                Vector3 cross = Vector3.Cross(ring[i] - c, ring[next] - c);
                if (Vector3.Dot(cross, targetNormal) >= 0f)
                    TambahSegitiga(c, ring[i], ring[next], sub);
                else
                    TambahSegitiga(c, ring[next], ring[i], sub);
            }
        }

        public void TambahPipaSegmen(Vector3 awal, Vector3 akhir, float rAwal, float rAkhir, int sisi, int sub)
        {
            Vector3 dir = akhir - awal;
            if (dir.sqrMagnitude < 1e-7f) return;
            dir.Normalize();

            Vector3 kanan = Vector3.Cross(dir, Vector3.up);
            if (kanan.sqrMagnitude < 0.001f) kanan = Vector3.Cross(dir, Vector3.right);
            kanan.Normalize();
            Vector3 atas = Vector3.Cross(kanan, dir).normalized;

            Vector3[] rA = new Vector3[sisi];
            Vector3[] rB = new Vector3[sisi];
            for (int i = 0; i < sisi; i++)
            {
                float rad = i * Mathf.PI * 2f / sisi;
                Vector3 u = kanan * Mathf.Cos(rad) + atas * Mathf.Sin(rad);
                rA[i] = awal + u * rAwal;
                rB[i] = akhir + u * rAkhir;
            }

            TambahSabuk(rB, rA, sub);
            TambahTutup(rA, -dir, sub);
            TambahTutup(rB, dir, sub);
        }

        public void TambahBalokTerarah(Vector3 awal, Vector3 akhir, float lebarX, float tebalY, int sub)
        {
            Vector3 dir = (akhir - awal).normalized;
            Vector3 kanan = Vector3.Cross(Vector3.up, dir);
            if (kanan.sqrMagnitude < 0.001f) kanan = Vector3.right;
            kanan.Normalize();
            Vector3 atas = Vector3.Cross(dir, kanan).normalized;

            Vector3 hx = kanan * (lebarX * 0.5f);
            Vector3 hy = atas * (tebalY * 0.5f);

            Vector3[] a = { awal - hx - hy, awal + hx - hy, awal + hx + hy, awal - hx + hy };
            Vector3[] b = { akhir - hx - hy, akhir + hx - hy, akhir + hx + hy, akhir - hx + hy };

            TambahSabuk(b, a, sub);
            TambahTutup(a, -dir, sub);
            TambahTutup(b, dir, sub);
        }

        public void TambahPelatMataCangkul(
            Vector3 awal,
            Vector3 akhir,
            float lebarAwal,
            float lebarAkhir,
            float tebalAwal,
            float tebalAkhir,
            int sub)
        {
            Vector3 dir = (akhir - awal).normalized;
            Vector3 kanan = Vector3.right;
            Vector3 normalPelat = Vector3.Cross(dir, kanan).normalized;

            Vector3 x0 = kanan * (lebarAwal * 0.5f);
            Vector3 x1 = kanan * (lebarAkhir * 0.5f);
            Vector3 y0 = normalPelat * (tebalAwal * 0.5f);
            Vector3 y1 = normalPelat * (tebalAkhir * 0.5f);

            Vector3[] rA = { awal - x0 - y0, awal + x0 - y0, awal + x0 + y0, awal - x0 + y0 };
            Vector3[] rB = { akhir - x1 - y1, akhir + x1 - y1, akhir + x1 + y1, akhir - x1 + y1 };

            TambahSabuk(rB, rA, sub);
            TambahTutup(rA, -dir, sub);
            TambahTutup(rB, dir, sub);
        }

        public Mesh Bangun(string nama)
        {
            Mesh m = new Mesh { name = nama };
            if (_verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(_verts);
            m.SetNormals(_norms);
            m.SetUVs(0, _uvs);
            m.subMeshCount = _tris.Length;
            for (int i = 0; i < _tris.Length; i++) m.SetTriangles(_tris[i], i);
            m.RecalculateBounds();
            return m;
        }
    }
}
