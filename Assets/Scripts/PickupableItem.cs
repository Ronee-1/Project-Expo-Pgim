using UnityEngine;

public enum JenisItemTangan
{
    Kosong = 0,
    AparPemadam = 1,
    Cangkul = 2,
    Jaring = 3,
    Medkit = 4,
    TabungOksigen = 5,
    Kapak = 6,
    AlatUmum = 7,
    EmberAir = 8
}

/// <summary>
/// Komponen untuk objek item di dunia 3D agar dapat diambil ke dalam 4 slot tangan (PlayerHotbar).
/// </summary>
[DisallowMultipleComponent]
public class PickupableItem : MonoBehaviour
{
    [Header("Informasi Item")]
    public string namaItem = "APAR Pemadam";
    public JenisItemTangan jenisItem = JenisItemTangan.AparPemadam;
    public Sprite ikonKustom;
    public Color warnaIkon = new Color(0.92f, 0.24f, 0.22f, 1f);

    [Header("Kapasitas / Muatan Opsional")]
    public bool gunakanMuatan = true;
    public float muatanAwal = 100f;
    public float muatanMaks = 100f;

    [Header("Transformasi Saat Digenggam di Tangan Kanan")]
    public Vector3 posisiGenggamLokal = new Vector3(0.02f, -0.08f, 0.12f);
    public Vector3 rotasiGenggamEuler = new Vector3(0f, 180f, 0f);
    [Tooltip("Target ukuran terpanjang objek (meter) saat dipegang di tangan FPP agar proporsional.")]
    public float ukuranMaksDiTangan = 0.48f;

    [HideInInspector] public Vector3 skalaDuniaAsli = Vector3.one;
    private bool _skalaTersimpan;

    public bool SedangDipegang { get; private set; }

    /// <summary>
    /// Mengonversi tipe item inventori (<see cref="JenisItemTangan"/>) ke enum filter alat (<see cref="JenisAlat"/>).
    /// </summary>
    public static JenisAlat KonversiKeJenisAlat(JenisItemTangan jenis, string namaOpsional = null)
    {
        switch (jenis)
        {
            case JenisItemTangan.AparPemadam:
                return JenisAlat.APAR;
            case JenisItemTangan.EmberAir:
                return JenisAlat.EmberAir;
            case JenisItemTangan.Cangkul:
                return JenisAlat.Cangkul;
            case JenisItemTangan.Jaring:
                return JenisAlat.Jaring;
            case JenisItemTangan.AlatUmum:
                if (!string.IsNullOrEmpty(namaOpsional) &&
                    (namaOpsional.IndexOf("Ember", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     namaOpsional.IndexOf("Bucket", System.StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return JenisAlat.EmberAir;
                }
                return JenisAlat.TanganKosong;
            default:
                return JenisAlat.TanganKosong;
        }
    }

    private void Awake()
    {
        SimpanSkalaAsliJikaBelum();
        PastikanAdaCollider();
    }

    public void SimpanSkalaAsliJikaBelum()
    {
        if (!_skalaTersimpan)
        {
            skalaDuniaAsli = transform.lossyScale;
            if (skalaDuniaAsli.sqrMagnitude < 0.0001f)
            {
                skalaDuniaAsli = Vector3.one;
            }
            _skalaTersimpan = true;
        }
    }

    public void PastikanAdaCollider()
    {
        if (GetComponentInChildren<Collider>() != null)
            return;

        MeshRenderer mr = GetComponentInChildren<MeshRenderer>();
        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        if (mr != null)
        {
            Bounds worldBounds = mr.bounds;
            Vector3 localCenter = transform.InverseTransformPoint(worldBounds.center);
            Vector3 lossy = transform.lossyScale;
            Vector3 localSize = new Vector3(
                Mathf.Abs(lossy.x) > 0.0001f ? worldBounds.size.x / Mathf.Abs(lossy.x) : 0.5f,
                Mathf.Abs(lossy.y) > 0.0001f ? worldBounds.size.y / Mathf.Abs(lossy.y) : 0.8f,
                Mathf.Abs(lossy.z) > 0.0001f ? worldBounds.size.z / Mathf.Abs(lossy.z) : 0.5f
            );
            box.center = localCenter;
            box.size = Vector3.Max(localSize, new Vector3(0.25f, 0.25f, 0.25f));
        }
    }

    public void SetStatusDipegang(bool dipegang, Transform parentMount)
    {
        SimpanSkalaAsliJikaBelum();
        SedangDipegang = dipegang;

        Collider[] semuaCollider = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < semuaCollider.Length; i++)
        {
            semuaCollider[i].enabled = !dipegang;
        }

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = dipegang;
            if (!dipegang)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        if (dipegang && parentMount != null)
        {
            transform.SetParent(parentMount, false);
            transform.localScale = Vector3.one;

            // Sesuaikan skala otomatis agar muat rapi di tangan FPP tanpa raksasa/kekecilan
            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length > 0 && ukuranMaksDiTangan > 0.05f)
            {
                Bounds gabungan = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    gabungan.Encapsulate(renderers[i].bounds);
                }

                float dimensiTerbesar = Mathf.Max(gabungan.size.x, Mathf.Max(gabungan.size.y, gabungan.size.z));
                if (dimensiTerbesar > 0.001f)
                {
                    float faktor = ukuranMaksDiTangan / dimensiTerbesar;
                    transform.localScale = Vector3.one * faktor;
                }
            }

            transform.localPosition = posisiGenggamLokal;
            transform.localRotation = Quaternion.Euler(rotasiGenggamEuler);
        }
        else if (!dipegang)
        {
            transform.SetParent(null, true);
            transform.localScale = skalaDuniaAsli;
        }
    }
}
