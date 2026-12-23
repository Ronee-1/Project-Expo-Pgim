using System;
using UnityEngine;

public enum PeranNpcDesa
{
    KepalaDesa = 0,
    PedagangToko = 1,
    WargaPetani = 2,
    WargaIbuDesa = 3,
    WargaPenjaga = 4,
    WargaPemuda = 5,
    PemainRanger = 6,
    PelakuPembakar = 7
}

/// <summary>
/// Kumpulan referensi pivot dan aksesori dari model karakter Low-Poly Detail
/// agar dapat dipakai ulang oleh NPC Desa, Model 3D Pemain, maupun Pelaku Pembakar Hutan.
/// </summary>
public struct RigKarakterLowPoly
{
    public GameObject root;
    public Transform badanPivot;
    public Transform kepalaPivot;
    public Transform lenganKiriPivot;
    public Transform lenganKananPivot;
    public Transform kakiKiriPivot;
    public Transform kakiKananPivot;
    public GameObject objekObor;
    public Transform apiOborPivot;
    public Light lampuObor;
}

/// <summary>
/// Pengendali perilaku &amp; animasi prosedural NPC Desa bergaya Low-Poly Detail:
/// - Pak Kades (<see cref="adalahStatis"/> = true): tetap berjaga di posnya di Desa sambil bernapas
///   halus &amp; menoleh ramah ke arah pemain saat didekati.
/// - Pedagang Toko &amp; Warga Desa (<see cref="adalahStatis"/> = false): bebas berjalan berkeliling
///   area Desa, menghindari rintangan rumah/pohon/air, berhenti sejenak melihat sekitar, dan
///   mengayunkan tangan serta kaki dengan mulus saat berjalan.
/// </summary>
[DisallowMultipleComponent]
public class VillageNpcController : MonoBehaviour
{
    public PeranNpcDesa peran = PeranNpcDesa.WargaPetani;
    public bool adalahStatis;
    public Vector3 pusatAreaJelajah;
    public float radiusJelajah = 24f;
    public float kecepatanJalan = 2.6f;

    // Pivot animasi prosedural
    public Transform badanPivot;
    public Transform kepalaPivot;
    public Transform lenganKiriPivot;
    public Transform lenganKananPivot;
    public Transform kakiKiriPivot;
    public Transform kakiKananPivot;

    private Vector3 _targetGerak;
    private bool _sedangDiam = true;
    private float _timerState;
    private float _faseJalan;
    private float _faseAcak;
    private Vector3 _posisiBadanDasar;
    private Transform _playerTransform;

    private void Start()
    {
        _faseAcak = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        if (badanPivot != null) _posisiBadanDasar = badanPivot.localPosition;
        _timerState = UnityEngine.Random.Range(1.2f, 4.0f);
        _targetGerak = transform.position;
    }

    private void Update()
    {
        if (!GameMenuController.IsGameplayActive) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (_playerTransform == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) _playerTransform = pm.transform;
        }

        if (adalahStatis)
        {
            PerbaruiAnimasiIdle(dt, true);
            return;
        }

        // Jika pemain berdiri sangat dekat dengan Pedagang/Warga, NPC berhenti sopan & menoleh ke pemain
        bool berhentiSapaPemain = false;
        if (_playerTransform != null)
        {
            Vector3 kePemain = _playerTransform.position - transform.position;
            kePemain.y = 0f;
            float jarakPemain = kePemain.magnitude;
            float radiusSapa = peran == PeranNpcDesa.PedagangToko ? 6.5f : 4.2f;
            if (jarakPemain <= radiusSapa && kePemain.sqrMagnitude > 0.01f)
            {
                berhentiSapaPemain = true;
                Quaternion rotSapa = Quaternion.LookRotation(kePemain.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, rotSapa, 1f - Mathf.Exp(-5.5f * dt));
            }
        }

        if (berhentiSapaPemain)
        {
            PerbaruiAnimasiIdle(dt, true);
            return;
        }

        // Siklus jalan <-> berhenti berkeliling Desa
        _timerState -= dt;
        if (_sedangDiam)
        {
            PerbaruiAnimasiIdle(dt, false);
            if (_timerState <= 0f)
            {
                if (PilihTargetJalanBaru())
                {
                    _sedangDiam = false;
                    _timerState = UnityEngine.Random.Range(4.5f, 9.5f);
                }
                else
                {
                    _timerState = 2.0f;
                }
            }
            return;
        }

        Vector3 pos = transform.position;
        Vector3 delta = _targetGerak - pos;
        delta.y = 0f;
        float dist = delta.magnitude;

        if (dist < 1.1f || _timerState <= 0f)
        {
            _sedangDiam = true;
            _timerState = UnityEngine.Random.Range(2.2f, 5.4f);
            PerbaruiAnimasiIdle(dt, false);
            return;
        }

        Vector3 arah = delta / dist;

        // Hindari rumah kayu, pagar, kios, atau pohon di depan NPC
        if (Physics.SphereCast(pos + Vector3.up * 1.4f, 0.75f, arah, out RaycastHit hit, 2.8f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider != null && !hit.collider.transform.IsChildOf(transform) && !(hit.collider is TerrainCollider))
            {
                arah = Quaternion.Euler(0f, UnityEngine.Random.value > 0.5f ? 85f : -85f, 0f) * arah;
                _targetGerak = pos + arah * 6.5f;
            }
        }

        Vector3 posBaru = pos + arah * (kecepatanJalan * dt);
        float tinggiTanah = DayCycleEconomyManager.SampleTinggiTerrain(posBaru.x, posBaru.z, pos.y);

        // Jangan masuk ke sungai atau terlalu jauh keluar batas Desa
        if (tinggiTanah <= 8.6f)
        {
            _sedangDiam = true;
            _timerState = 1.4f;
            return;
        }

        posBaru.y = Mathf.Lerp(pos.y, tinggiTanah, 1f - Mathf.Exp(-12f * dt));
        transform.position = posBaru;

        Quaternion rotTarget = Quaternion.LookRotation(arah, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotTarget, 1f - Mathf.Exp(-6.5f * dt));

        PerbaruiAnimasiJalan(dt);
    }

    private bool PilihTargetJalanBaru()
    {
        for (int coba = 0; coba < 14; coba++)
        {
            Vector2 acak = UnityEngine.Random.insideUnitCircle * Mathf.Max(5f, radiusJelajah);
            float tx = pusatAreaJelajah.x + acak.x;
            float tz = pusatAreaJelajah.z + acak.y;
            float ty = DayCycleEconomyManager.SampleTinggiTerrain(tx, tz, transform.position.y);
            if (ty <= 8.9f) continue;

            Vector3 kandidat = new Vector3(tx, ty, tz);
            if ((kandidat - transform.position).sqrMagnitude < 14f) continue;

            // Pastikan titik tujuan bebas dari dalam dinding rumah
            if (Physics.CheckSphere(kandidat + Vector3.up * 1.6f, 1.0f, ~0, QueryTriggerInteraction.Ignore))
                continue;

            _targetGerak = kandidat;
            return true;
        }
        return false;
    }

    private void PerbaruiAnimasiJalan(float dt)
    {
        _faseJalan += dt * (kecepatanJalan * 2.45f);
        float ayun = Mathf.Sin(_faseJalan) * 28f;
        float bob = Mathf.Abs(Mathf.Sin(_faseJalan)) * 0.045f;

        if (badanPivot != null)
        {
            badanPivot.localPosition = _posisiBadanDasar + new Vector3(0f, bob, 0f);
            badanPivot.localRotation = Quaternion.Euler(4f, 0f, Mathf.Sin(_faseJalan) * 2.2f);
        }

        if (kakiKiriPivot != null) kakiKiriPivot.localRotation = Quaternion.Euler(ayun, 0f, 0f);
        if (kakiKananPivot != null) kakiKananPivot.localRotation = Quaternion.Euler(-ayun, 0f, 0f);
        if (lenganKiriPivot != null) lenganKiriPivot.localRotation = Quaternion.Euler(-ayun * 0.85f, 0f, 4f);
        if (lenganKananPivot != null) lenganKananPivot.localRotation = Quaternion.Euler(ayun * 0.85f, 0f, -4f);

        if (kepalaPivot != null)
        {
            kepalaPivot.localRotation = Quaternion.Slerp(kepalaPivot.localRotation, Quaternion.identity, 1f - Mathf.Exp(-8f * dt));
        }
    }

    private void PerbaruiAnimasiIdle(float dt, bool lihatPemainJikaDekat)
    {
        float k = 1f - Mathf.Exp(-7f * dt);
        float napas = Mathf.Sin(Time.time * 2.1f + _faseAcak) * 0.014f;

        if (badanPivot != null)
        {
            badanPivot.localPosition = Vector3.Lerp(badanPivot.localPosition, _posisiBadanDasar + new Vector3(0f, napas, 0f), k);
            badanPivot.localRotation = Quaternion.Slerp(badanPivot.localRotation, Quaternion.identity, k);
        }

        if (kakiKiriPivot != null) kakiKiriPivot.localRotation = Quaternion.Slerp(kakiKiriPivot.localRotation, Quaternion.identity, k);
        if (kakiKananPivot != null) kakiKananPivot.localRotation = Quaternion.Slerp(kakiKananPivot.localRotation, Quaternion.identity, k);
        if (lenganKiriPivot != null) lenganKiriPivot.localRotation = Quaternion.Slerp(lenganKiriPivot.localRotation, Quaternion.Euler(0f, 0f, 3f), k);
        if (lenganKananPivot != null)
        {
            Quaternion rotKanan = peran == PeranNpcDesa.KepalaDesa
                ? Quaternion.Euler(-16f, 0f, -5f) // Pak Kades memegang tongkat kayu
                : Quaternion.Euler(0f, 0f, -3f);
            lenganKananPivot.localRotation = Quaternion.Slerp(lenganKananPivot.localRotation, rotKanan, k);
        }

        if (kepalaPivot != null)
        {
            Quaternion targetKep = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.75f + _faseAcak) * 14f, 0f);
            if (lihatPemainJikaDekat && _playerTransform != null)
            {
                Vector3 lokalKePemain = transform.InverseTransformPoint(_playerTransform.position);
                if (lokalKePemain.z > 0.2f && lokalKePemain.sqrMagnitude <= 144f)
                {
                    float yaw = Mathf.Clamp(Mathf.Atan2(lokalKePemain.x, lokalKePemain.z) * Mathf.Rad2Deg, -42f, 42f);
                    targetKep = Quaternion.Euler(0f, yaw, 0f);
                }
            }
            kepalaPivot.localRotation = Quaternion.Slerp(kepalaPivot.localRotation, targetKep, 1f - Mathf.Exp(-5f * dt));
        }
    }

    /// <summary>
    /// Mengembalikan titik pusat wajah NPC dalam koordinat dunia untuk sorotan kamera cutscene.
    /// </summary>
    public Vector3 DapatkanPosisiWajahDunia()
    {
        if (kepalaPivot != null)
        {
            return kepalaPivot.TransformPoint(new Vector3(0f, 0.17f, 0.06f));
        }
        return transform.position + Vector3.up * (1.71f * transform.lossyScale.y);
    }

    /// <summary>
    /// Mengembalikan arah hadap depan wajah NPC (mendatar di bidang XZ) untuk sudut kamera cutscene.
    /// </summary>
    public Vector3 DapatkanArahHadapWajahDunia()
    {
        Vector3 arah = kepalaPivot != null ? kepalaPivot.forward : transform.forward;
        arah.y = 0f;
        if (arah.sqrMagnitude < 0.001f)
        {
            arah = transform.forward;
            arah.y = 0f;
        }
        return arah.sqrMagnitude > 0.001f ? arah.normalized : Vector3.forward;
    }

    /// <summary>
    /// Menjalankan animasi bernapas, menoleh, dan gestur berbicara halus saat cutscene berlangsung
    /// (karena Update() biasa berhenti ketika IsGameplayActive == false).
    /// </summary>
    public void PerbaruiAnimasiCutscene(float dt, bool sedangBicara, Vector3? titikTatapDunia)
    {
        if (dt <= 0f) return;

        float t = Time.unscaledTime;
        float k = 1f - Mathf.Exp(-8f * dt);
        float napas = Mathf.Sin(t * 2.2f + _faseAcak) * 0.014f;

        if (badanPivot != null)
        {
            float ayunBadan = sedangBicara ? Mathf.Sin(t * 3.6f) * 2.4f : 0f;
            float condongBicara = sedangBicara ? 2.5f + Mathf.Sin(t * 5.2f) * 1.4f : 0f;
            badanPivot.localPosition = Vector3.Lerp(badanPivot.localPosition, _posisiBadanDasar + new Vector3(0f, napas, 0f), k);
            badanPivot.localRotation = Quaternion.Slerp(badanPivot.localRotation, Quaternion.Euler(condongBicara, ayunBadan, 0f), k);
        }

        if (kakiKiriPivot != null) kakiKiriPivot.localRotation = Quaternion.Slerp(kakiKiriPivot.localRotation, Quaternion.identity, k);
        if (kakiKananPivot != null) kakiKananPivot.localRotation = Quaternion.Slerp(kakiKananPivot.localRotation, Quaternion.identity, k);

        if (lenganKiriPivot != null)
        {
            Quaternion rotKiri = sedangBicara
                ? Quaternion.Euler(-18f + Mathf.Sin(t * 4.8f) * 9f, 0f, 6f + Mathf.Cos(t * 3.2f) * 4f)
                : Quaternion.Euler(0f, 0f, 3f);
            lenganKiriPivot.localRotation = Quaternion.Slerp(lenganKiriPivot.localRotation, rotKiri, k);
        }

        if (lenganKananPivot != null)
        {
            Quaternion rotKanan;
            if (peran == PeranNpcDesa.KepalaDesa)
            {
                float gesturTongkat = sedangBicara ? Mathf.Sin(t * 4.2f) * 5f : 0f;
                rotKanan = Quaternion.Euler(-16f + gesturTongkat, 0f, -5f);
            }
            else
            {
                rotKanan = sedangBicara
                    ? Quaternion.Euler(-14f + Mathf.Cos(t * 4.5f) * 8f, 0f, -6f)
                    : Quaternion.Euler(0f, 0f, -3f);
            }
            lenganKananPivot.localRotation = Quaternion.Slerp(lenganKananPivot.localRotation, rotKanan, k);
        }

        if (kepalaPivot != null)
        {
            float yaw = 0f;
            if (titikTatapDunia.HasValue)
            {
                Vector3 lokalKeTarget = transform.InverseTransformPoint(titikTatapDunia.Value);
                if (lokalKeTarget.z > 0.1f)
                {
                    yaw = Mathf.Clamp(Mathf.Atan2(lokalKeTarget.x, lokalKeTarget.z) * Mathf.Rad2Deg, -36f, 36f);
                }
            }

            float anggukBicara = sedangBicara ? Mathf.Sin(t * 6.8f) * 4.5f : Mathf.Sin(t * 1.5f + _faseAcak) * 1.2f;
            float miringBicara = sedangBicara ? Mathf.Sin(t * 3.4f) * 3.0f : 0f;
            Quaternion targetKep = Quaternion.Euler(anggukBicara, yaw, miringBicara);
            kepalaPivot.localRotation = Quaternion.Slerp(kepalaPivot.localRotation, targetKep, k);
        }
    }

    // =========================================================================
    // PEMBANGUN MODEL 3D KARAKTER LOW-POLY DETAIL (KADES, PEMAIN, ARSONIST, WARGA)
    // =========================================================================

    public static VillageNpcController BangunNpcDetailLowPoly(
        string namaObjek,
        PeranNpcDesa peran,
        Vector3 posTanah,
        float skalaDunia,
        Vector3 pusatDesa,
        bool statis,
        float radiusJelajah,
        Transform parent)
    {
        RigKarakterLowPoly rig = BangunModelKarakterLowPoly(
            namaObjek,
            peran,
            posTanah,
            skalaDunia,
            parent,
            tambahColliderTubuh: true
        );

        GameObject root = rig.root;
        Vector3 arahAwal = pusatDesa - posTanah;
        arahAwal.y = 0f;
        if (arahAwal.sqrMagnitude > 0.01f)
        {
            root.transform.rotation = Quaternion.LookRotation(arahAwal.normalized, Vector3.up);
        }

        VillageNpcController ctrl = root.AddComponent<VillageNpcController>();
        ctrl.peran = peran;
        ctrl.adalahStatis = statis;
        ctrl.pusatAreaJelajah = pusatDesa;
        ctrl.radiusJelajah = radiusJelajah;
        ctrl.kecepatanJalan = peran == PeranNpcDesa.PedagangToko ? 2.15f : UnityEngine.Random.Range(2.3f, 3.1f);
        ctrl.badanPivot = rig.badanPivot;
        ctrl.kepalaPivot = rig.kepalaPivot;
        ctrl.lenganKiriPivot = rig.lenganKiriPivot;
        ctrl.lenganKananPivot = rig.lenganKananPivot;
        ctrl.kakiKiriPivot = rig.kakiKiriPivot;
        ctrl.kakiKananPivot = rig.kakiKananPivot;

        return ctrl;
    }

    /// <summary>
    /// Membangun hierarki model 3D karakter bergaya Low-Poly Detail yang seragam untuk
    /// Kepala Desa, Warga, Pemain (Ranger), dan Pelaku Pembakar Hutan (Arsonist).
    /// Kaki menapak di y = 0 lokal, pusat wajah di y ~ 1.71 lokal (tinggi penuh ~1.92 lokal).
    /// </summary>
    public static RigKarakterLowPoly BangunModelKarakterLowPoly(
        string namaObjek,
        PeranNpcDesa peran,
        Vector3 posisiLokalAtauDunia,
        float skala,
        Transform parent,
        bool tambahColliderTubuh,
        bool posisiSebagaiLokal = false)
    {
        GameObject root = new GameObject(namaObjek);
        if (parent != null)
        {
            root.transform.SetParent(parent, false);
        }
        if (posisiSebagaiLokal)
        {
            root.transform.localPosition = posisiLokalAtauDunia;
            root.transform.localRotation = Quaternion.identity;
        }
        else
        {
            root.transform.position = posisiLokalAtauDunia;
        }
        root.transform.localScale = Vector3.one * skala;

        if (tambahColliderTubuh)
        {
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.96f, 0f);
            col.radius = 0.28f;
            col.height = 1.92f;
        }

        RigKarakterLowPoly rig = new RigKarakterLowPoly { root = root };

        // Palet warna pakaian khas per peran
        TentukanPaletPeran(
            peran,
            out Color warnaBaju,
            out Color warnaRompi,
            out Color warnaCelana,
            out Color warnaKulit,
            out Color warnaRambut,
            out Color warnaTopi,
            out Color warnaAksen
        );

        Material matBaju = BuatMat($"Mat_{peran}_Baju", warnaBaju, 0.14f);
        Material matRompi = BuatMat($"Mat_{peran}_Rompi", warnaRompi, 0.16f);
        Material matCelana = BuatMat($"Mat_{peran}_Celana", warnaCelana, 0.12f);
        Color warnaSepatu = peran == PeranNpcDesa.PemainRanger || peran == PeranNpcDesa.PelakuPembakar
            ? new Color(0.12f, 0.13f, 0.15f, 1f)
            : new Color(0.16f, 0.11f, 0.07f, 1f);
        Material matSepatu = BuatMat($"Mat_{peran}_Sepatu", warnaSepatu, 0.24f);
        Material matKulit = BuatMat($"Mat_{peran}_Kulit", warnaKulit, 0.16f);
        Material matRambut = BuatMat($"Mat_{peran}_Rambut", warnaRambut, 0.18f);
        Material matTopi = BuatMat($"Mat_{peran}_Topi", warnaTopi, 0.14f);
        Material matAksen = BuatMat($"Mat_{peran}_Aksen", warnaAksen, 0.42f);
        Material matPutih = BuatMat($"Mat_{peran}_Putih", new Color(0.95f, 0.93f, 0.88f, 1f), 0.12f);
        Material matMata = BuatMat($"Mat_{peran}_Mata", new Color(0.08f, 0.08f, 0.09f, 1f), 0.55f);
        Material matKayu = BuatMat($"Mat_{peran}_Kayu", new Color(0.38f, 0.23f, 0.11f, 1f), 0.15f);
        Material matMulut = BuatMat($"Mat_{peran}_Mulut", new Color(0.46f, 0.26f, 0.20f, 1f), 0.12f);

        // --- KAKI KIRI & KANAN (berpivot di pinggul y = 0.82) ---
        rig.kakiKiriPivot = BuatKakiDetail(root.transform, "KakiKiriPivot", new Vector3(-0.125f, 0.82f, 0f), matCelana, matSepatu, peran == PeranNpcDesa.PemainRanger ? matPutih : null);
        rig.kakiKananPivot = BuatKakiDetail(root.transform, "KakiKananPivot", new Vector3(0.125f, 0.82f, 0f), matCelana, matSepatu, peran == PeranNpcDesa.PemainRanger ? matPutih : null);

        // --- BADAN PIVOT ---
        Transform badan = BuatPivot("BadanPivot", root.transform, new Vector3(0f, 0.82f, 0f));
        rig.badanPivot = badan;

        // Pinggul + ikat pinggang kulit + gesper kuningan/baja
        BuatPart(PrimitiveType.Cube, "Pinggul", badan, new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(0.42f, 0.16f, 0.24f), matCelana);
        BuatPart(PrimitiveType.Cube, "Sabuk", badan, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.45f, 0.075f, 0.265f), matSepatu);
        BuatPart(PrimitiveType.Cube, "Gesper", badan, new Vector3(0f, 0.12f, 0.135f), Vector3.zero, new Vector3(0.09f, 0.065f, 0.03f), matAksen);

        // Dada & kemeja + kerah + rompi / celemek
        BuatPart(PrimitiveType.Cube, "Dada", badan, new Vector3(0f, 0.39f, 0f), Vector3.zero, new Vector3(0.44f, 0.48f, 0.24f), matBaju);

        if (peran == PeranNpcDesa.PelakuPembakar)
        {
            // Kerah jaket gelap tinggi + rompi taktis gelap-merah tua + selempang peralatan pembakar
            Material matGelap = BuatMat("Mat_Pembakar_Gelap", new Color(0.08f, 0.08f, 0.10f, 1f), 0.18f);
            BuatPart(PrimitiveType.Cube, "KerahJaket", badan, new Vector3(0f, 0.63f, -0.02f), Vector3.zero, new Vector3(0.32f, 0.11f, 0.25f), matGelap);
            BuatPart(PrimitiveType.Cube, "TudungLipatBelakang", badan, new Vector3(0f, 0.62f, -0.14f), new Vector3(14f, 0f, 0f), new Vector3(0.34f, 0.14f, 0.12f), matBaju);
            BuatPart(PrimitiveType.Cube, "RompiKiri", badan, new Vector3(-0.135f, 0.38f, 0.01f), Vector3.zero, new Vector3(0.20f, 0.45f, 0.27f), matRompi);
            BuatPart(PrimitiveType.Cube, "RompiKanan", badan, new Vector3(0.135f, 0.38f, 0.01f), Vector3.zero, new Vector3(0.20f, 0.45f, 0.27f), matRompi);
            BuatPart(PrimitiveType.Cube, "RompiBelakang", badan, new Vector3(0f, 0.38f, -0.07f), Vector3.zero, new Vector3(0.45f, 0.45f, 0.13f), matRompi);
            BuatPart(PrimitiveType.Cube, "TaliSelempang", badan, new Vector3(0f, 0.40f, 0.145f), new Vector3(0f, 0f, -38f), new Vector3(0.065f, 0.56f, 0.028f), matGelap);
            BuatPart(PrimitiveType.Cube, "KantongKorek", badan, new Vector3(-0.14f, 0.27f, 0.15f), Vector3.zero, new Vector3(0.11f, 0.12f, 0.045f), matGelap);
            BuatPart(PrimitiveType.Cube, "AksenStripMerah", badan, new Vector3(0.14f, 0.46f, 0.15f), Vector3.zero, new Vector3(0.12f, 0.04f, 0.025f), matTopi);
        }
        else if (peran == PeranNpcDesa.PemainRanger)
        {
            // Kerah seragam Ranger + rompi pemadam/ranger taktis + strip reflektor keselamatan + radio HT + ransel ranger
            Material matStripOranye = BuatMat("Mat_Ranger_Strip", new Color(0.96f, 0.52f, 0.14f, 1f), 0.30f);
            Material matRansel = BuatMat("Mat_Ranger_Ransel", new Color(0.26f, 0.34f, 0.24f, 1f), 0.14f);
            Material matRadio = BuatMat("Mat_Ranger_Radio", new Color(0.10f, 0.11f, 0.13f, 1f), 0.35f);

            BuatPart(PrimitiveType.Cube, "KerahKiri", badan, new Vector3(-0.08f, 0.63f, 0.09f), new Vector3(0f, 0f, -18f), new Vector3(0.13f, 0.06f, 0.10f), matBaju);
            BuatPart(PrimitiveType.Cube, "KerahKanan", badan, new Vector3(0.08f, 0.63f, 0.09f), new Vector3(0f, 0f, 18f), new Vector3(0.13f, 0.06f, 0.10f), matBaju);

            BuatPart(PrimitiveType.Cube, "RompiKiri", badan, new Vector3(-0.135f, 0.38f, 0.01f), Vector3.zero, new Vector3(0.20f, 0.45f, 0.268f), matRompi);
            BuatPart(PrimitiveType.Cube, "RompiKanan", badan, new Vector3(0.135f, 0.38f, 0.01f), Vector3.zero, new Vector3(0.20f, 0.45f, 0.268f), matRompi);
            BuatPart(PrimitiveType.Cube, "RompiBelakang", badan, new Vector3(0f, 0.38f, -0.07f), Vector3.zero, new Vector3(0.45f, 0.45f, 0.125f), matRompi);

            // Strip keselamatan oranye & lencana emas Ranger
            BuatPart(PrimitiveType.Cube, "StripReflektorKiri", badan, new Vector3(-0.135f, 0.26f, 0.146f), Vector3.zero, new Vector3(0.18f, 0.045f, 0.018f), matStripOranye);
            BuatPart(PrimitiveType.Cube, "StripReflektorKanan", badan, new Vector3(0.135f, 0.26f, 0.146f), Vector3.zero, new Vector3(0.18f, 0.045f, 0.018f), matStripOranye);
            BuatPart(PrimitiveType.Cube, "LencanaRanger", badan, new Vector3(0.135f, 0.49f, 0.148f), Vector3.zero, new Vector3(0.072f, 0.078f, 0.022f), matAksen);

            // Walkie-talkie / Radio HT di bahu kiri
            BuatPart(PrimitiveType.Cube, "RadioHT", badan, new Vector3(-0.15f, 0.47f, 0.155f), Vector3.zero, new Vector3(0.068f, 0.115f, 0.042f), matRadio);
            BuatPart(PrimitiveType.Cylinder, "AntenaRadio", badan, new Vector3(-0.17f, 0.58f, 0.155f), Vector3.zero, new Vector3(0.014f, 0.075f, 0.014f), matRadio);

            // Ransel Penjaga Hutan + gulungan matras di punggung
            BuatPart(PrimitiveType.Cube, "RanselUtama", badan, new Vector3(0f, 0.36f, -0.22f), Vector3.zero, new Vector3(0.34f, 0.42f, 0.17f), matRansel);
            BuatPart(PrimitiveType.Cube, "KantongRansel", badan, new Vector3(0f, 0.28f, -0.31f), Vector3.zero, new Vector3(0.24f, 0.18f, 0.055f), matRompi);
            BuatPart(PrimitiveType.Cylinder, "GulunganMatras", badan, new Vector3(0f, 0.58f, -0.22f), new Vector3(0f, 0f, 90f), new Vector3(0.11f, 0.19f, 0.11f), matStripOranye);
            BuatPart(PrimitiveType.Cube, "TaliRanselKiri", badan, new Vector3(-0.155f, 0.40f, 0.01f), Vector3.zero, new Vector3(0.042f, 0.47f, 0.28f), matSepatu);
            BuatPart(PrimitiveType.Cube, "TaliRanselKanan", badan, new Vector3(0.155f, 0.40f, 0.01f), Vector3.zero, new Vector3(0.042f, 0.47f, 0.28f), matSepatu);
        }
        else
        {
            BuatPart(PrimitiveType.Cube, "KerahKiri", badan, new Vector3(-0.08f, 0.63f, 0.09f), new Vector3(0f, 0f, -18f), new Vector3(0.13f, 0.06f, 0.10f), matPutih);
            BuatPart(PrimitiveType.Cube, "KerahKanan", badan, new Vector3(0.08f, 0.63f, 0.09f), new Vector3(0f, 0f, 18f), new Vector3(0.13f, 0.06f, 0.10f), matPutih);

            if (peran == PeranNpcDesa.PedagangToko)
            {
                // Celemek pedagang depan + kantong uang
                BuatPart(PrimitiveType.Cube, "CelemekAtas", badan, new Vector3(0f, 0.32f, 0.125f), Vector3.zero, new Vector3(0.32f, 0.36f, 0.035f), matRompi);
                BuatPart(PrimitiveType.Cube, "CelemekBawah", badan, new Vector3(0f, -0.04f, 0.125f), Vector3.zero, new Vector3(0.36f, 0.36f, 0.035f), matRompi);
                BuatPart(PrimitiveType.Cube, "KantongCelemek", badan, new Vector3(0f, 0.02f, 0.145f), Vector3.zero, new Vector3(0.18f, 0.12f, 0.03f), matAksen);
            }
            else
            {
                // Rompi belah depan khas rimba/desa + kancing / lencana
                BuatPart(PrimitiveType.Cube, "RompiKiri", badan, new Vector3(-0.135f, 0.38f, 0.01f), Vector3.zero, new Vector3(0.20f, 0.44f, 0.265f), matRompi);
                BuatPart(PrimitiveType.Cube, "RompiKanan", badan, new Vector3(0.135f, 0.38f, 0.01f), Vector3.zero, new Vector3(0.20f, 0.44f, 0.265f), matRompi);
                BuatPart(PrimitiveType.Cube, "RompiBelakang", badan, new Vector3(0f, 0.38f, -0.07f), Vector3.zero, new Vector3(0.45f, 0.44f, 0.12f), matRompi);
                if (peran == PeranNpcDesa.KepalaDesa)
                {
                    // Lencana emas Kepala Desa & saku
                    BuatPart(PrimitiveType.Cube, "LencanaKades", badan, new Vector3(0.14f, 0.48f, 0.148f), Vector3.zero, new Vector3(0.07f, 0.07f, 0.02f), matAksen);
                    BuatPart(PrimitiveType.Cube, "SakuKiri", badan, new Vector3(-0.14f, 0.26f, 0.145f), Vector3.zero, new Vector3(0.11f, 0.10f, 0.025f), matSepatu);
                }
                else if (peran == PeranNpcDesa.WargaPetani || peran == PeranNpcDesa.WargaPenjaga)
                {
                    // Tas ransel/keranjang punggung kayu untuk warga
                    BuatPart(PrimitiveType.Cube, "KeranjangPunggung", badan, new Vector3(0f, 0.36f, -0.21f), Vector3.zero, new Vector3(0.32f, 0.38f, 0.18f), matKayu);
                    BuatPart(PrimitiveType.Cube, "TaliTasKiri", badan, new Vector3(-0.14f, 0.40f, 0.01f), Vector3.zero, new Vector3(0.04f, 0.46f, 0.28f), matSepatu);
                    BuatPart(PrimitiveType.Cube, "TaliTasKanan", badan, new Vector3(0.14f, 0.40f, 0.01f), Vector3.zero, new Vector3(0.04f, 0.46f, 0.28f), matSepatu);
                }
            }
        }

        // --- LENGAN KIRI & KANAN (berpivot di bahu y = 0.56 relatif ke badan) ---
        bool lenganPanjangPenuh = peran == PeranNpcDesa.PemainRanger || peran == PeranNpcDesa.PelakuPembakar;
        Material matTangan = peran == PeranNpcDesa.PelakuPembakar ? matSepatu : matKulit;
        rig.lenganKiriPivot = BuatLenganDetail(badan, "LenganKiriPivot", new Vector3(-0.29f, 0.56f, 0f), matBaju, lenganPanjangPenuh ? matBaju : matKulit, matTangan);
        rig.lenganKananPivot = BuatLenganDetail(badan, "LenganKananPivot", new Vector3(0.29f, 0.56f, 0f), matBaju, lenganPanjangPenuh ? matBaju : matKulit, matTangan);

        // Tongkat kayu berukir di tangan kanan Pak Kades
        if (peran == PeranNpcDesa.KepalaDesa)
        {
            BuatPart(PrimitiveType.Cylinder, "TongkatKades", rig.lenganKananPivot, new Vector3(0.02f, -0.28f, 0.16f), new Vector3(16f, 0f, 0f), new Vector3(0.045f, 0.72f, 0.045f), matKayu);
            BuatPart(PrimitiveType.Sphere, "UjungTongkat", rig.lenganKananPivot, new Vector3(0.02f, 0.40f, 0.35f), Vector3.zero, new Vector3(0.09f, 0.09f, 0.09f), matAksen);
        }
        else if (peran == PeranNpcDesa.PelakuPembakar)
        {
            // Jerigen bensin merah detail di tangan kiri Pelaku Pembakar
            Material matJerigen = BuatMat("Mat_Pembakar_Jerigen", new Color(0.86f, 0.15f, 0.11f, 1f), 0.30f);
            Material matTutupJerigen = BuatMat("Mat_Pembakar_TutupJerigen", new Color(0.95f, 0.78f, 0.18f, 1f), 0.35f);
            Transform jerigen = BuatPivot("JerigenBensin", rig.lenganKiriPivot, new Vector3(-0.02f, -0.58f, 0.07f));
            BuatPart(PrimitiveType.Cube, "BadanJerigen", jerigen, new Vector3(0f, -0.10f, 0f), Vector3.zero, new Vector3(0.18f, 0.30f, 0.26f), matJerigen);
            BuatPart(PrimitiveType.Cube, "PeganganJerigen", jerigen, new Vector3(0f, 0.08f, -0.02f), Vector3.zero, new Vector3(0.07f, 0.055f, 0.15f), matJerigen);
            BuatPart(PrimitiveType.Cylinder, "CorongJerigen", jerigen, new Vector3(0f, 0.08f, 0.09f), new Vector3(24f, 0f, 0f), new Vector3(0.055f, 0.045f, 0.055f), matTutupJerigen);
            BuatPart(PrimitiveType.Cube, "RusukJerigen", jerigen, new Vector3(0.095f, -0.10f, 0f), new Vector3(45f, 0f, 0f), new Vector3(0.015f, 0.18f, 0.04f), matSepatu);

            // Obor api detail di tangan kanan Pelaku Pembakar
            Material matKainObor = BuatMat("Mat_Pembakar_KainObor", new Color(0.24f, 0.17f, 0.12f, 1f), 0.10f);
            Material matApiLuar = BuatMatEmissive("Mat_Pembakar_ApiLuar", new Color(1.0f, 0.44f, 0.08f, 1f), new Color(1.0f, 0.40f, 0.06f) * 3.0f);
            Material matApiInti = BuatMatEmissive("Mat_Pembakar_ApiInti", new Color(1.0f, 0.88f, 0.28f, 1f), new Color(1.0f, 0.84f, 0.22f) * 4.2f);

            GameObject obor = new GameObject("OborApiPembakar");
            obor.transform.SetParent(rig.lenganKananPivot, false);
            obor.transform.localPosition = new Vector3(0f, -0.50f, 0.14f);
            obor.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            BuatPart(PrimitiveType.Cylinder, "GagangObor", obor.transform, new Vector3(0f, 0.20f, 0f), Vector3.zero, new Vector3(0.052f, 0.34f, 0.052f), matKayu);
            BuatPart(PrimitiveType.Cylinder, "KepalaKainObor", obor.transform, new Vector3(0f, 0.50f, 0f), Vector3.zero, new Vector3(0.11f, 0.09f, 0.11f), matKainObor);

            Transform apiPivot = BuatPivot("ApiOborPivot", obor.transform, new Vector3(0f, 0.58f, 0f));
            BuatPart(PrimitiveType.Sphere, "NyalaApiLuar", apiPivot, new Vector3(0f, 0.10f, 0f), Vector3.zero, new Vector3(0.21f, 0.32f, 0.21f), matApiLuar);
            BuatPart(PrimitiveType.Sphere, "NyalaApiInti", apiPivot, new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(0.12f, 0.20f, 0.12f), matApiInti);
            Light lampuObor = apiPivot.gameObject.AddComponent<Light>();
            lampuObor.type = LightType.Point;
            lampuObor.color = new Color(1.0f, 0.52f, 0.14f, 1f);
            lampuObor.intensity = 6.5f;
            lampuObor.range = 12f;

            rig.objekObor = obor;
            rig.apiOborPivot = apiPivot;
            rig.lampuObor = lampuObor;
        }

        // --- LEHER & KEPALA DETAIL (berpivot di leher y = 0.66 relatif ke badan) ---
        BuatPart(PrimitiveType.Cylinder, "Leher", badan, new Vector3(0f, 0.67f, 0f), Vector3.zero, new Vector3(0.14f, 0.07f, 0.14f), matKulit);

        Transform kepala = BuatPivot("KepalaPivot", badan, new Vector3(0f, 0.72f, 0f));
        rig.kepalaPivot = kepala;

        // Bentuk wajah low-poly proporsional + telinga + hidung + alis + mata
        BuatPart(PrimitiveType.Cube, "Wajah", kepala, new Vector3(0f, 0.17f, 0f), Vector3.zero, new Vector3(0.28f, 0.30f, 0.27f), matKulit);
        BuatPart(PrimitiveType.Cube, "TelingaKiri", kepala, new Vector3(-0.155f, 0.16f, -0.01f), Vector3.zero, new Vector3(0.045f, 0.09f, 0.06f), matKulit);
        BuatPart(PrimitiveType.Cube, "TelingaKanan", kepala, new Vector3(0.155f, 0.16f, -0.01f), Vector3.zero, new Vector3(0.045f, 0.09f, 0.06f), matKulit);
        BuatPart(PrimitiveType.Cube, "Hidung", kepala, new Vector3(0f, 0.15f, 0.145f), Vector3.zero, new Vector3(0.048f, 0.068f, 0.045f), matKulit);

        // Mata + bagian putih + alis ekspresif (khusus Pembakar dibuat menukik tajam/marah)
        BuatPart(PrimitiveType.Cube, "MataPutihKiri", kepala, new Vector3(-0.068f, 0.19f, 0.132f), Vector3.zero, new Vector3(0.056f, 0.042f, 0.015f), matPutih);
        BuatPart(PrimitiveType.Cube, "MataPutihKanan", kepala, new Vector3(0.068f, 0.19f, 0.132f), Vector3.zero, new Vector3(0.056f, 0.042f, 0.015f), matPutih);
        BuatPart(PrimitiveType.Cube, "PupilKiri", kepala, new Vector3(-0.065f, 0.19f, 0.140f), Vector3.zero, new Vector3(0.030f, 0.032f, 0.015f), matMata);
        BuatPart(PrimitiveType.Cube, "PupilKanan", kepala, new Vector3(0.065f, 0.19f, 0.140f), Vector3.zero, new Vector3(0.030f, 0.032f, 0.015f), matMata);

        float sudutAlis = peran == PeranNpcDesa.PelakuPembakar ? -15f : 4f;
        float tinggiAlis = peran == PeranNpcDesa.PelakuPembakar ? 0.226f : 0.232f;
        BuatPart(PrimitiveType.Cube, "AlisKiri", kepala, new Vector3(-0.068f, tinggiAlis, 0.138f), new Vector3(0f, 0f, sudutAlis), new Vector3(0.074f, 0.023f, 0.022f), matRambut);
        BuatPart(PrimitiveType.Cube, "AlisKanan", kepala, new Vector3(0.068f, tinggiAlis, 0.138f), new Vector3(0f, 0f, -sudutAlis), new Vector3(0.074f, 0.023f, 0.022f), matRambut);

        // Rambut belakang & atas
        BuatPart(PrimitiveType.Cube, "RambutBelakang", kepala, new Vector3(0f, 0.19f, -0.115f), Vector3.zero, new Vector3(0.295f, 0.24f, 0.09f), matRambut);
        BuatPart(PrimitiveType.Cube, "RambutAtas", kepala, new Vector3(0f, 0.31f, -0.01f), Vector3.zero, new Vector3(0.295f, 0.07f, 0.285f), matRambut);

        // Penutup kepala & detail wajah unik tiap peran
        switch (peran)
        {
            case PeranNpcDesa.KepalaDesa:
                // Kumis & janggut tipis berwibawa + topi rimba berpinggiran lebar & pita emas
                BuatPart(PrimitiveType.Cube, "Kumis", kepala, new Vector3(0f, 0.105f, 0.145f), Vector3.zero, new Vector3(0.15f, 0.036f, 0.035f), matRambut);
                BuatPart(PrimitiveType.Cube, "Janggut", kepala, new Vector3(0f, 0.045f, 0.115f), Vector3.zero, new Vector3(0.12f, 0.055f, 0.06f), matRambut);
                BuatPart(PrimitiveType.Cylinder, "TopiPinggir", kepala, new Vector3(0f, 0.32f, 0f), Vector3.zero, new Vector3(0.58f, 0.024f, 0.58f), matTopi);
                BuatPart(PrimitiveType.Cylinder, "PitaTopi", kepala, new Vector3(0f, 0.355f, 0f), Vector3.zero, new Vector3(0.35f, 0.028f, 0.35f), matAksen);
                BuatPart(PrimitiveType.Cylinder, "MahkotaTopi", kepala, new Vector3(0f, 0.42f, 0f), Vector3.zero, new Vector3(0.33f, 0.085f, 0.33f), matTopi);
                break;

            case PeranNpcDesa.PemainRanger:
                // Mulut ekspresif, rambut samping & poni rapi, serta Topi Lapangan Ranger dengan lencana emas di depan
                BuatPart(PrimitiveType.Cube, "Mulut", kepala, new Vector3(0f, 0.082f, 0.136f), Vector3.zero, new Vector3(0.082f, 0.018f, 0.016f), matMulut);
                BuatPart(PrimitiveType.Cube, "RambutSampingKiri", kepala, new Vector3(-0.142f, 0.24f, 0.01f), Vector3.zero, new Vector3(0.03f, 0.12f, 0.22f), matRambut);
                BuatPart(PrimitiveType.Cube, "RambutSampingKanan", kepala, new Vector3(0.142f, 0.24f, 0.01f), Vector3.zero, new Vector3(0.03f, 0.12f, 0.22f), matRambut);
                BuatPart(PrimitiveType.Cube, "PoniDepan", kepala, new Vector3(-0.04f, 0.278f, 0.132f), new Vector3(0f, 0f, -8f), new Vector3(0.16f, 0.048f, 0.03f), matRambut);
                BuatPart(PrimitiveType.Cube, "TopiRangerRim", kepala, new Vector3(0f, 0.305f, 0.115f), new Vector3(6f, 0f, 0f), new Vector3(0.30f, 0.028f, 0.20f), matTopi);
                BuatPart(PrimitiveType.Cube, "TopiRangerMahkota", kepala, new Vector3(0f, 0.36f, -0.005f), Vector3.zero, new Vector3(0.31f, 0.115f, 0.30f), matTopi);
                BuatPart(PrimitiveType.Cube, "EmblemTopiRanger", kepala, new Vector3(0f, 0.365f, 0.152f), Vector3.zero, new Vector3(0.072f, 0.056f, 0.018f), matAksen);
                break;

            case PeranNpcDesa.PelakuPembakar:
                // Masker bandana gelap menutupi separuh wajah bawah + tali masker + kupluk rajut merah berlipatan
                Material matMasker = BuatMat("Mat_Pembakar_Masker", new Color(0.09f, 0.09f, 0.11f, 1f), 0.14f);
                Material matKuplukLipat = BuatMat("Mat_Pembakar_KuplukLipat", new Color(0.60f, 0.11f, 0.10f, 1f), 0.14f);
                BuatPart(PrimitiveType.Cube, "MaskerWajah", kepala, new Vector3(0f, 0.092f, 0.042f), Vector3.zero, new Vector3(0.30f, 0.145f, 0.245f), matMasker);
                BuatPart(PrimitiveType.Cube, "PuncakMaskerHidung", kepala, new Vector3(0f, 0.145f, 0.152f), new Vector3(14f, 0f, 0f), new Vector3(0.12f, 0.055f, 0.045f), matMasker);
                BuatPart(PrimitiveType.Cube, "LipatanKupluk", kepala, new Vector3(0f, 0.305f, 0f), Vector3.zero, new Vector3(0.325f, 0.072f, 0.315f), matKuplukLipat);
                BuatPart(PrimitiveType.Cube, "MahkotaKupluk", kepala, new Vector3(0f, 0.375f, -0.01f), new Vector3(-6f, 0f, 0f), new Vector3(0.295f, 0.115f, 0.295f), matTopi);
                BuatPart(PrimitiveType.Sphere, "PuncakKupluk", kepala, new Vector3(0f, 0.43f, -0.04f), Vector3.zero, new Vector3(0.20f, 0.09f, 0.20f), matTopi);
                break;

            case PeranNpcDesa.PedagangToko:
                // Ikat kepala / bandana pedagang + kumis ramah
                BuatPart(PrimitiveType.Cube, "KumisPedagang", kepala, new Vector3(0f, 0.105f, 0.145f), Vector3.zero, new Vector3(0.12f, 0.03f, 0.03f), matRambut);
                BuatPart(PrimitiveType.Cube, "Bandana", kepala, new Vector3(0f, 0.295f, 0f), Vector3.zero, new Vector3(0.31f, 0.075f, 0.305f), matTopi);
                BuatPart(PrimitiveType.Cube, "SimpulBandana", kepala, new Vector3(0.12f, 0.28f, -0.17f), new Vector3(18f, 0f, -20f), new Vector3(0.06f, 0.14f, 0.04f), matTopi);
                break;

            case PeranNpcDesa.WargaPetani:
                // Caping / topi jerami kerucut khas petani desa
                BuatPart(PrimitiveType.Cylinder, "CapingBawah", kepala, new Vector3(0f, 0.33f, 0f), Vector3.zero, new Vector3(0.64f, 0.025f, 0.64f), matTopi);
                BuatPart(PrimitiveType.Cylinder, "CapingTengah", kepala, new Vector3(0f, 0.38f, 0f), Vector3.zero, new Vector3(0.42f, 0.04f, 0.42f), matTopi);
                BuatPart(PrimitiveType.Cylinder, "CapingPuncak", kepala, new Vector3(0f, 0.43f, 0f), Vector3.zero, new Vector3(0.18f, 0.04f, 0.18f), matAksen);
                break;

            case PeranNpcDesa.WargaIbuDesa:
                // Kerudung / sanggul tradisional desa
                BuatPart(PrimitiveType.Cube, "KerudungAtas", kepala, new Vector3(0f, 0.24f, -0.02f), Vector3.zero, new Vector3(0.32f, 0.22f, 0.30f), matTopi);
                BuatPart(PrimitiveType.Sphere, "Sanggul", kepala, new Vector3(0f, 0.18f, -0.17f), Vector3.zero, new Vector3(0.16f, 0.16f, 0.14f), matRambut);
                break;

            default:
                // Topi pet / kupluk rimba untuk warga penjaga / pemuda
                BuatPart(PrimitiveType.Cube, "TopiRim", kepala, new Vector3(0f, 0.31f, 0.09f), Vector3.zero, new Vector3(0.28f, 0.03f, 0.18f), matTopi);
                BuatPart(PrimitiveType.Cube, "TopiAtas", kepala, new Vector3(0f, 0.35f, -0.01f), Vector3.zero, new Vector3(0.30f, 0.09f, 0.29f), matTopi);
                break;
        }

        return rig;
    }

    private static Transform BuatKakiDetail(Transform parent, string nama, Vector3 pos, Material matCelana, Material matSepatu, Material matSol = null)
    {
        Transform pivot = BuatPivot(nama, parent, pos);
        BuatPart(PrimitiveType.Cube, "Paha", pivot, new Vector3(0f, -0.22f, 0f), Vector3.zero, new Vector3(0.165f, 0.42f, 0.18f), matCelana);
        BuatPart(PrimitiveType.Cube, "Betis", pivot, new Vector3(0f, -0.54f, 0f), Vector3.zero, new Vector3(0.145f, 0.30f, 0.165f), matCelana);
        BuatPart(PrimitiveType.Cube, "Sepatu", pivot, new Vector3(0f, -0.73f, 0.045f), Vector3.zero, new Vector3(0.165f, 0.14f, 0.27f), matSepatu);
        if (matSol != null)
        {
            BuatPart(PrimitiveType.Cube, "SolSepatu", pivot, new Vector3(0f, -0.805f, 0.045f), Vector3.zero, new Vector3(0.172f, 0.035f, 0.282f), matSol);
        }
        return pivot;
    }

    private static Transform BuatLenganDetail(Transform parent, string nama, Vector3 pos, Material matLenganAtas, Material matLenganBawah, Material matTangan)
    {
        Transform pivot = BuatPivot(nama, parent, pos);
        BuatPart(PrimitiveType.Cube, "Bahu", pivot, new Vector3(0f, -0.08f, 0f), Vector3.zero, new Vector3(0.145f, 0.22f, 0.155f), matLenganAtas);
        BuatPart(PrimitiveType.Cube, "LenganBawah", pivot, new Vector3(0f, -0.32f, 0f), Vector3.zero, new Vector3(0.122f, 0.28f, 0.130f), matLenganBawah);
        BuatPart(PrimitiveType.Cube, "Tangan", pivot, new Vector3(0f, -0.49f, 0.01f), Vector3.zero, new Vector3(0.11f, 0.11f, 0.11f), matTangan);
        return pivot;
    }

    private static void TentukanPaletPeran(
        PeranNpcDesa peran,
        out Color baju,
        out Color rompi,
        out Color celana,
        out Color kulit,
        out Color rambut,
        out Color topi,
        out Color aksen)
    {
        kulit = new Color(0.84f, 0.66f, 0.50f, 1f);
        switch (peran)
        {
            case PeranNpcDesa.KepalaDesa:
                baju = new Color(0.24f, 0.42f, 0.26f, 1f);
                rompi = new Color(0.36f, 0.24f, 0.13f, 1f);
                celana = new Color(0.20f, 0.17f, 0.14f, 1f);
                rambut = new Color(0.36f, 0.34f, 0.33f, 1f); // Beruban berwibawa
                topi = new Color(0.56f, 0.39f, 0.20f, 1f);
                aksen = new Color(0.95f, 0.78f, 0.26f, 1f);
                break;

            case PeranNpcDesa.PedagangToko:
                baju = new Color(0.84f, 0.78f, 0.66f, 1f);
                rompi = new Color(0.68f, 0.28f, 0.16f, 1f); // Celemek terakota
                celana = new Color(0.22f, 0.26f, 0.34f, 1f);
                rambut = new Color(0.18f, 0.14f, 0.11f, 1f);
                topi = new Color(0.76f, 0.30f, 0.18f, 1f);
                aksen = new Color(0.94f, 0.76f, 0.30f, 1f);
                break;

            case PeranNpcDesa.WargaPetani:
                baju = new Color(0.32f, 0.48f, 0.62f, 1f);
                rompi = new Color(0.45f, 0.32f, 0.18f, 1f);
                celana = new Color(0.25f, 0.21f, 0.17f, 1f);
                rambut = new Color(0.16f, 0.12f, 0.09f, 1f);
                topi = new Color(0.80f, 0.68f, 0.40f, 1f); // Caping jerami
                aksen = new Color(0.62f, 0.44f, 0.20f, 1f);
                break;

            case PeranNpcDesa.WargaIbuDesa:
                kulit = new Color(0.87f, 0.70f, 0.56f, 1f);
                baju = new Color(0.74f, 0.36f, 0.42f, 1f);
                rompi = new Color(0.48f, 0.22f, 0.28f, 1f);
                celana = new Color(0.24f, 0.18f, 0.22f, 1f);
                rambut = new Color(0.14f, 0.11f, 0.10f, 1f);
                topi = new Color(0.86f, 0.74f, 0.52f, 1f);
                aksen = new Color(0.94f, 0.80f, 0.38f, 1f);
                break;

            case PeranNpcDesa.WargaPenjaga:
                baju = new Color(0.34f, 0.44f, 0.30f, 1f);
                rompi = new Color(0.24f, 0.28f, 0.22f, 1f);
                celana = new Color(0.18f, 0.20f, 0.16f, 1f);
                rambut = new Color(0.14f, 0.12f, 0.10f, 1f);
                topi = new Color(0.28f, 0.36f, 0.22f, 1f);
                aksen = new Color(0.84f, 0.72f, 0.32f, 1f);
                break;

            case PeranNpcDesa.PemainRanger:
                kulit = new Color(0.88f, 0.70f, 0.56f, 1f); // Selaras dengan tangan FPP
                baju = new Color(0.20f, 0.30f, 0.42f, 1f);  // Seragam jaket Ranger biru-slate (selaras lengan FPP)
                rompi = new Color(0.16f, 0.22f, 0.26f, 1f); // Rompi taktis gelap
                celana = new Color(0.17f, 0.20f, 0.25f, 1f);// Celana kargo gelap (selaras kaki FPP)
                rambut = new Color(0.16f, 0.12f, 0.09f, 1f);
                topi = new Color(0.18f, 0.32f, 0.44f, 1f);  // Topi lapangan Ranger
                aksen = new Color(0.96f, 0.80f, 0.26f, 1f); // Lencana & gesper emas
                break;

            case PeranNpcDesa.PelakuPembakar:
                kulit = new Color(0.78f, 0.60f, 0.46f, 1f);
                baju = new Color(0.13f, 0.13f, 0.15f, 1f);  // Jaket hoodie arang gelap
                rompi = new Color(0.26f, 0.12f, 0.12f, 1f); // Rompi taktis merah-gelap kusam
                celana = new Color(0.10f, 0.11f, 0.13f, 1f);
                rambut = new Color(0.10f, 0.09f, 0.09f, 1f);
                topi = new Color(0.76f, 0.14f, 0.12f, 1f);  // Kupluk rajut merah menyolok
                aksen = new Color(0.64f, 0.66f, 0.70f, 1f); // Gesper baja kusam
                break;

            default:
                baju = new Color(0.78f, 0.56f, 0.24f, 1f);
                rompi = new Color(0.36f, 0.26f, 0.18f, 1f);
                celana = new Color(0.20f, 0.24f, 0.30f, 1f);
                rambut = new Color(0.22f, 0.16f, 0.11f, 1f);
                topi = new Color(0.30f, 0.46f, 0.54f, 1f);
                aksen = new Color(0.90f, 0.76f, 0.34f, 1f);
                break;
        }
    }

    private static Transform BuatPivot(string nama, Transform parent, Vector3 localPos)
    {
        GameObject go = new GameObject(nama);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go.transform;
    }

    private static GameObject BuatPart(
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

        Collider c = go.GetComponent<Collider>();
        if (c != null)
        {
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        Renderer r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        return go;
    }

    private static Material BuatMat(string nama, Color warna, float smoothness)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material m = new Material(sh) { name = nama };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", warna);
        if (m.HasProperty("_Color")) m.SetColor("_Color", warna);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        return m;
    }

    private static Material BuatMatEmissive(string nama, Color warna, Color emissive)
    {
        Material m = BuatMat(nama, warna, 0.15f);
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emissive);
        }
        return m;
    }
}
