using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Membangun objek Pohon Mudah Terbakar (PohonKeringTerbakar) yang BERBEDA OBJEK
/// dengan pohon cemara/pinus hutan yang sudah ada di Terrain:
/// - Berbentuk pohon kayu kering bercabang lebar bergaya Low-Poly Flat-Shaded
///   dengan tajuk dedaunan kering kuning-amber & zaitun kecokelatan yang khas.
/// - Menggunakan material URP Lit (_BaseColor) sehingga saat terbakar warnanya
///   dapat menghitam menjadi arang secara bertahap oleh FlammableTree.
/// - Mendukung juga penggunaan prefab kustom bila diisi pada spawner.
/// </summary>
public static class BurnableTreeFactory
{
    private static Mesh[] _variasiMeshPohonCache;

    /// <summary>
    /// Membuat satu instance GameObject pohon yang dapat terbakar lengkap dengan
    /// Collider batang, efek Api_Pohon, Asap_Pohon (tebal menjalar ke atas), Cahaya_Pohon,
    /// dan komponen FlammableTree.
    /// </summary>
    public static FlammableTree BuatObjekPohonTerbakar(
        string namaObjek,
        Vector3 posisi,
        Quaternion rotasi,
        float skala,
        bool mulaiTerbakar,
        Transform parent,
        GameObject prefabKustomOpsional = null,
        int indeksVariasi = 0)
    {
        GameObject pohonObj;

        if (prefabKustomOpsional != null)
        {
            pohonObj = Object.Instantiate(prefabKustomOpsional, posisi, rotasi, parent);
            pohonObj.name = namaObjek;
            pohonObj.transform.localScale = prefabKustomOpsional.transform.localScale * skala;
        }
        else
        {
            pohonObj = BuatGameObjectPohonKeringProsedural(namaObjek, posisi, rotasi, skala, parent, indeksVariasi);
        }

        // Pastikan ada Collider batang yang solid untuk tabrakan pemain & deteksi semprotan APAR
        if (pohonObj.GetComponentInChildren<Collider>() == null)
        {
            CapsuleCollider col = pohonObj.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 3.2f, 0f);
            col.radius = 0.52f;
            col.height = 6.4f;
        }

        // Pasang efek Api + Asap Tebal Menjalar ke Atas + Cahaya SEBELUM menginisialisasi FlammableTree
        BurningTreeVFXBuilder.HasilVFXPohon vfx = BurningTreeVFXBuilder.PasangEfekKebakaranPadaPohon(pohonObj.transform);

        FlammableTree flammable = pohonObj.GetComponent<FlammableTree>();
        if (flammable == null)
        {
            flammable = pohonObj.AddComponent<FlammableTree>();
        }

        flammable.KonfigurasiEfek(vfx.efekApi, vfx.efekAsap, vfx.cahayaApi, mulaiTerbakar);
        return flammable;
    }

    public static GameObject BuatGameObjectPohonKeringProsedural(
        string namaObjek,
        Vector3 posisi,
        Quaternion rotasi,
        float skala,
        Transform parent,
        int indeksVariasi)
    {
        PastikanVariasiMeshTersedia();

        GameObject root = new GameObject(namaObjek);
        if (parent != null) root.transform.SetParent(parent, false);
        root.transform.position = posisi;
        root.transform.rotation = rotasi;
        root.transform.localScale = Vector3.one * Mathf.Max(0.25f, skala);

        MeshFilter mf = root.AddComponent<MeshFilter>();
        MeshRenderer mr = root.AddComponent<MeshRenderer>();

        int idx = Mathf.Abs(indeksVariasi) % _variasiMeshPohonCache.Length;
        mf.sharedMesh = _variasiMeshPohonCache[idx];

        Material matBatang = BuatMaterialURPLit("Mat_BatangPohonKering", new Color(0.34f, 0.22f, 0.14f, 1f), 0.08f);
        Material matDaunUtama = BuatMaterialURPLit("Mat_DaunKeringAmber", new Color(0.76f, 0.49f, 0.16f, 1f), 0.10f);
        Material matDaunAksen = BuatMaterialURPLit("Mat_DaunKeringZaitun", new Color(0.58f, 0.53f, 0.19f, 1f), 0.10f);

        mr.sharedMaterials = new Material[] { matBatang, matDaunUtama, matDaunAksen };
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;

        CapsuleCollider trunkCollider = root.AddComponent<CapsuleCollider>();
        trunkCollider.center = new Vector3(0f, 3.1f, 0f);
        trunkCollider.radius = 0.50f;
        trunkCollider.height = 6.2f;

        return root;
    }

    private static void PastikanVariasiMeshTersedia()
    {
        if (_variasiMeshPohonCache != null && _variasiMeshPohonCache.Length == 3 && _variasiMeshPohonCache[0] != null)
            return;

        _variasiMeshPohonCache = new Mesh[3];
        _variasiMeshPohonCache[0] = BangunMeshPohonBercabangLowPoly(101);
        _variasiMeshPohonCache[1] = BangunMeshPohonBercabangLowPoly(207);
        _variasiMeshPohonCache[2] = BangunMeshPohonBercabangLowPoly(319);
    }

    private static Material BuatMaterialURPLit(string nama, Color warna, float smoothness)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (sh == null) sh = Shader.Find("Standard");

        Material mat = new Material(sh) { name = nama };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", warna);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", warna);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        return mat;
    }

    // =========================================================================
    // GENERATOR MESH POHON BERCABANG LOW-POLY FLAT-SHADED (BERBEDA DARI PINUS)
    // =========================================================================

    private static Mesh BangunMeshPohonBercabangLowPoly(int seed)
    {
        System.Random rng = new System.Random(seed);
        FlatTreeMeshBuilder builder = new FlatTreeMeshBuilder(3);

        const int SUB_TRUNK = 0;
        const int SUB_LEAF_A = 1;
        const int SUB_LEAF_B = 2;

        // 1. Batang utama berakar lebar di bawah & sedikit berliku alami ke atas
        float tinggiPangkalCabang = 4.3f + NextRange(rng, -0.25f, 0.35f);
        Vector3 p0 = new Vector3(0f, -0.35f, 0f); // Masuk sedikit ke tanah agar tidak melayang di lereng
        Vector3 p1 = new Vector3(NextRange(rng, -0.08f, 0.08f), 1.1f, NextRange(rng, -0.08f, 0.08f));
        Vector3 p2 = new Vector3(NextRange(rng, -0.18f, 0.18f), 2.7f, NextRange(rng, -0.18f, 0.18f));
        Vector3 p3 = new Vector3(NextRange(rng, -0.15f, 0.15f), tinggiPangkalCabang, NextRange(rng, -0.15f, 0.15f));

        Vector3[] r0 = BuatCincinSegiTujuh(p0, 0.72f, 0.0f);
        Vector3[] r1 = BuatCincinSegiTujuh(p1, 0.48f, 0.3f);
        Vector3[] r2 = BuatCincinSegiTujuh(p2, 0.39f, 0.7f);
        Vector3[] r3 = BuatCincinSegiTujuh(p3, 0.31f, 1.1f);

        builder.TambahSabukTabung(r0, r1, SUB_TRUNK);
        builder.TambahSabukTabung(r1, r2, SUB_TRUNK);
        builder.TambahSabukTabung(r2, r3, SUB_TRUNK);
        builder.TambahTutupPoligon(r3, Vector3.up, SUB_TRUNK);

        // 2. Empat dahan utama menyebar melebar + dahan puncak tengah + gugus tajuk daun kering berlapis
        int jumlahDahan = 4;
        float sudutAwal = NextRange(rng, 0f, Mathf.PI * 2f);

        for (int i = 0; i < jumlahDahan; i++)
        {
            float sudut = sudutAwal + (i * Mathf.PI * 2f / jumlahDahan) + NextRange(rng, -0.28f, 0.28f);
            Vector3 arahDatar = new Vector3(Mathf.Cos(sudut), 0f, Mathf.Sin(sudut));

            float tinggiMulai = tinggiPangkalCabang - NextRange(rng, 0.15f, 0.65f);
            Vector3 pangkalDahan = Vector3.Lerp(p2, p3, 0.78f) + new Vector3(0f, tinggiMulai - p3.y, 0f);
            Vector3 tengahDahan = pangkalDahan + arahDatar * NextRange(rng, 1.15f, 1.55f) + Vector3.up * NextRange(rng, 1.25f, 1.65f);
            Vector3 ujungDahan = tengahDahan + arahDatar * NextRange(rng, 0.95f, 1.35f) + Vector3.up * NextRange(rng, 1.10f, 1.55f);

            TambahSegmenDahan(builder, pangkalDahan, tengahDahan, 0.23f, 0.15f, SUB_TRUNK);
            TambahSegmenDahan(builder, tengahDahan, ujungDahan, 0.15f, 0.08f, SUB_TRUNK);

            int subDaunUtama = (i % 2 == 0) ? SUB_LEAF_A : SUB_LEAF_B;
            int subDaunSekunder = (i % 2 == 0) ? SUB_LEAF_B : SUB_LEAF_A;

            // Gugus dedaunan lebar berbentuk kubah/awan berfaset di tiap ujung dahan
            TambahGumpalanTajukLowPoly(
                builder,
                ujungDahan + Vector3.up * 0.35f,
                new Vector3(NextRange(rng, 1.75f, 2.25f), NextRange(rng, 1.15f, 1.45f), NextRange(rng, 1.75f, 2.25f)),
                rng,
                subDaunUtama
            );

            // Anak ranting samping
            Vector3 arahSamping = Quaternion.Euler(0f, (i % 2 == 0) ? 46f : -46f, 0f) * arahDatar;
            Vector3 ujungAnak = tengahDahan + arahSamping * 1.15f + Vector3.up * 0.95f;
            TambahSegmenDahan(builder, tengahDahan, ujungAnak, 0.12f, 0.06f, SUB_TRUNK);

            TambahGumpalanTajukLowPoly(
                builder,
                ujungAnak + Vector3.up * 0.25f,
                new Vector3(NextRange(rng, 1.35f, 1.70f), NextRange(rng, 0.95f, 1.20f), NextRange(rng, 1.35f, 1.70f)),
                rng,
                subDaunSekunder
            );
        }

        // 3. Mahkota Puncak Tengah agar siluet pohon bulat rindang (kontras tegas dengan kerucut cemara/pinus)
        Vector3 puncakTengah = p3 + new Vector3(NextRange(rng, -0.2f, 0.2f), 3.35f, NextRange(rng, -0.2f, 0.2f));
        TambahSegmenDahan(builder, p3 - Vector3.up * 0.2f, puncakTengah, 0.24f, 0.09f, SUB_TRUNK);
        TambahGumpalanTajukLowPoly(
            builder,
            puncakTengah + Vector3.up * 0.45f,
            new Vector3(2.45f, 1.55f, 2.45f),
            rng,
            SUB_LEAF_A
        );

        Mesh mesh = builder.BangunMesh("Mesh_PohonMudahTerbakar_" + seed);
        return mesh;
    }

    private static Vector3[] BuatCincinSegiTujuh(Vector3 pusat, float radius, float putaranRad)
    {
        const int sisi = 7;
        Vector3[] ring = new Vector3[sisi];
        for (int i = 0; i < sisi; i++)
        {
            float a = putaranRad + (i * Mathf.PI * 2f / sisi);
            float rMod = (i % 2 == 0) ? radius * 1.05f : radius * 0.94f;
            ring[i] = pusat + new Vector3(Mathf.Cos(a) * rMod, 0f, Mathf.Sin(a) * rMod);
        }
        return ring;
    }

    private static void TambahSegmenDahan(
        FlatTreeMeshBuilder builder,
        Vector3 awal,
        Vector3 akhir,
        float radiusAwal,
        float radiusAkhir,
        int submesh)
    {
        Vector3 sumbu = (akhir - awal).normalized;
        if (sumbu.sqrMagnitude < 0.0001f) sumbu = Vector3.up;

        Vector3 kanan = Vector3.Cross(sumbu, Vector3.up);
        if (kanan.sqrMagnitude < 0.001f) kanan = Vector3.Cross(sumbu, Vector3.right);
        kanan.Normalize();
        Vector3 maju = Vector3.Cross(kanan, sumbu).normalized;

        const int sisi = 5;
        Vector3[] ringA = new Vector3[sisi];
        Vector3[] ringB = new Vector3[sisi];
        for (int i = 0; i < sisi; i++)
        {
            float rad = i * Mathf.PI * 2f / sisi;
            Vector3 arah = kanan * Mathf.Cos(rad) + maju * Mathf.Sin(rad);
            ringA[i] = awal + arah * radiusAwal;
            ringB[i] = akhir + arah * radiusAkhir;
        }

        builder.TambahSabukTabung(ringA, ringB, submesh);
        builder.TambahTutupPoligon(ringB, sumbu, submesh);
    }

    private static void TambahGumpalanTajukLowPoly(
        FlatTreeMeshBuilder builder,
        Vector3 pusat,
        Vector3 jariJariXYZ,
        System.Random rng,
        int submesh)
    {
        // Bangun bola berfaset 4-cincin (faceted low-poly foliage cloud)
        const int segmen = 8;
        float[] sudutElevasi = new float[] { -0.62f, -0.15f, 0.32f, 0.72f };
        Vector3[][] cincin = new Vector3[sudutElevasi.Length][];

        for (int r = 0; r < sudutElevasi.Length; r++)
        {
            cincin[r] = new Vector3[segmen];
            float ySin = Mathf.Sin(sudutElevasi[r] * Mathf.PI * 0.5f);
            float rCos = Mathf.Cos(sudutElevasi[r] * Mathf.PI * 0.5f);
            float geserSudut = (r % 2) * (Mathf.PI / segmen);

            for (int s = 0; s < segmen; s++)
            {
                float a = geserSudut + (s * Mathf.PI * 2f / segmen);
                float acak = NextRange(rng, 0.86f, 1.14f);
                Vector3 lokal = new Vector3(
                    Mathf.Cos(a) * rCos * jariJariXYZ.x * acak,
                    ySin * jariJariXYZ.y * NextRange(rng, 0.90f, 1.10f),
                    Mathf.Sin(a) * rCos * jariJariXYZ.z * acak
                );
                cincin[r][s] = pusat + lokal;
            }
        }

        Vector3 kutubBawah = pusat + new Vector3(0f, -jariJariXYZ.y * 0.92f, 0f);
        Vector3 kutubAtas = pusat + new Vector3(0f, jariJariXYZ.y * 1.02f, 0f);

        // Tutup kerucut bawah -> sabuk tengah -> tutup kerucut atas
        for (int s = 0; s < segmen; s++)
        {
            int next = (s + 1) % segmen;
            builder.TambahSegitiga(kutubBawah, cincin[0][s], cincin[0][next], submesh);
        }

        for (int r = 0; r < cincin.Length - 1; r++)
        {
            builder.TambahSabukTabung(cincin[r], cincin[r + 1], submesh);
        }

        for (int s = 0; s < segmen; s++)
        {
            int next = (s + 1) % segmen;
            builder.TambahSegitiga(cincin[cincin.Length - 1][s], kutubAtas, cincin[cincin.Length - 1][next], submesh);
        }
    }

    private static float NextRange(System.Random rng, float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    private sealed class FlatTreeMeshBuilder
    {
        private readonly List<Vector3> _verts = new List<Vector3>(1024);
        private readonly List<Vector3> _normals = new List<Vector3>(1024);
        private readonly List<Vector2> _uvs = new List<Vector2>(1024);
        private readonly List<int>[] _subTris;

        public FlatTreeMeshBuilder(int submeshCount)
        {
            _subTris = new List<int>[submeshCount];
            for (int i = 0; i < submeshCount; i++)
            {
                _subTris[i] = new List<int>(512);
            }
        }

        public void TambahSegitiga(Vector3 a, Vector3 b, Vector3 c, int submesh)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 0.0000001f) return;
            normal.Normalize();

            int baseIdx = _verts.Count;
            _verts.Add(a);
            _verts.Add(b);
            _verts.Add(c);

            _normals.Add(normal);
            _normals.Add(normal);
            _normals.Add(normal);

            _uvs.Add(new Vector2(0f, 0f));
            _uvs.Add(new Vector2(1f, 0f));
            _uvs.Add(new Vector2(0.5f, 1f));

            _subTris[submesh].Add(baseIdx);
            _subTris[submesh].Add(baseIdx + 1);
            _subTris[submesh].Add(baseIdx + 2);
        }

        public void TambahSabukTabung(Vector3[] bawah, Vector3[] atas, int submesh)
        {
            int n = bawah.Length;
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                // Winding searah normal menghadap keluar untuk cincin XZ berlawanan arah jarum jam
                TambahSegitiga(bawah[i], atas[i], atas[next], submesh);
                TambahSegitiga(bawah[i], atas[next], bawah[next], submesh);
            }
        }

        public void TambahTutupPoligon(Vector3[] cincin, Vector3 arahNormalTarget, int submesh)
        {
            Vector3 pusat = Vector3.zero;
            for (int i = 0; i < cincin.Length; i++) pusat += cincin[i];
            pusat /= cincin.Length;

            for (int i = 0; i < cincin.Length; i++)
            {
                int next = (i + 1) % cincin.Length;
                Vector3 uji = Vector3.Cross(cincin[i] - pusat, cincin[next] - pusat);
                if (Vector3.Dot(uji, arahNormalTarget) >= 0f)
                {
                    TambahSegitiga(pusat, cincin[i], cincin[next], submesh);
                }
                else
                {
                    TambahSegitiga(pusat, cincin[next], cincin[i], submesh);
                }
            }
        }

        public Mesh BangunMesh(string nama)
        {
            Mesh m = new Mesh { name = nama };
            if (_verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;

            m.SetVertices(_verts);
            m.SetNormals(_normals);
            m.SetUVs(0, _uvs);
            m.subMeshCount = _subTris.Length;

            for (int i = 0; i < _subTris.Length; i++)
            {
                m.SetTriangles(_subTris[i], i);
            }

            m.RecalculateBounds();
            return m;
        }
    }
}
