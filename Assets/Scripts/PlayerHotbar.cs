using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Sistem inventori 5 Slot Tangan pemain:
/// - Otomatis membekali pemain dengan 4 perlengkapan bawaan di awal permainan:
///   Slot 1: APAR (semprot busa pemadam api),
///   Slot 2: Cangkul (mencangkul tanah sekat bakar & menggali api gambut),
///   Slot 3: Jaring (menyapu/menangkap objek & memadamkan percikan bara),
///   Slot 4: Peta (melihat bentuk fisik map, sungai, hutan tepi, posko/desa, & posisi pemain),
///   Slot 5: Kosong (untuk mengambil item tambahan di dunia seperti Ember Air dengan [E]).
/// - Navigasi tombol angka 1, 2, 3, 4, 5 atau Scroll Wheel mouse.
/// - Terhubung otomatis ke ProceduralFPPViewmodel.WeaponMount dan PlayerHUD.
/// </summary>
[DisallowMultipleComponent]
public class PlayerHotbar : MonoBehaviour
{
    public const int JumlahSlotTangan = 5;

    [Serializable]
    public class SlotTanganData
    {
        public string namaItem = "";
        public JenisItemTangan jenisItem = JenisItemTangan.Kosong;
        public Sprite ikonKustom;
        public Color warnaIkon = Color.white;
        public bool gunakanMuatan;
        public float muatan = 100f;
        public float muatanMaks = 100f;
        public bool toolBawaanPermanen;
        public GameObject objekVisual;
        [HideInInspector] public Vector3 posLokalDasar;
        [HideInInspector] public Quaternion rotLokalDasar = Quaternion.identity;
        [HideInInspector] public PickupableItem sumberPickup;

        public bool IsKosong => jenisItem == JenisItemTangan.Kosong && string.IsNullOrEmpty(namaItem) && objekVisual == null;
        public float RasioMuatan => (gunakanMuatan && muatanMaks > 0.001f) ? Mathf.Clamp01(muatan / muatanMaks) : 1f;

        public void Kosongkan()
        {
            namaItem = "";
            jenisItem = JenisItemTangan.Kosong;
            ikonKustom = null;
            warnaIkon = Color.white;
            gunakanMuatan = false;
            muatan = 0f;
            muatanMaks = 100f;
            toolBawaanPermanen = false;
            objekVisual = null;
            sumberPickup = null;
        }
    }

    public static PlayerHotbar Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    [Header("Status Alat Aktif")]
    [Tooltip("Jenis alat yang saat ini sedang dipegang pemain pada slot aktif.")]
    public JenisAlat alatAktif = JenisAlat.TanganKosong;

    private const int VersiModeCollectibleTerbaru = 1;

    [Header("5 Slot Tangan (Slot 1 - 5)")]
    [Tooltip("Jika nonaktif (default mode Collectible), seluruh slot mulai kosong dan peralatan dikumpulkan dari interest point di map.")]
    [SerializeField] private bool bekaliToolsUtamaSaatMulai = false;
    [SerializeField, HideInInspector] private int _versiModeCollectible = 0;
    [SerializeField] private SlotTanganData[] slotTangan = new SlotTanganData[JumlahSlotTangan];
    [SerializeField] private int indexSlotAktif = 0;

    [Header("Interaksi Ambil / Jatuhkan Item")]
    [SerializeField] private float jarakInteraksiAmbil = 6.5f;
    [SerializeField] private LayerMask layerRaycastAmbil = ~0;

    [Header("Pengaturan APAR, Cangkul, & Jaring")]
    [SerializeField] private float jarakSemprotApar = 11.5f;
    [SerializeField] private float radiusSemprotApar = 2.0f;
    [SerializeField] private float kekuatanPadamAparPerDetik = 45f;
    [SerializeField] private float konsumsiBusaPerDetik = 7f;
    [SerializeField] private float isiUlangOtomatisBusaPerDetik = 5f;
    [SerializeField] private float jangkauanCangkul = 7.2f;
    [SerializeField] private float kekuatanGaliCangkul = 15f;
    [SerializeField] private float jangkauanJaring = 4.8f;
    [SerializeField] private float jangkauanEmberAir = 6.5f;
    [SerializeField] private float kekuatanSiramEmberAir = 55f;
    [SerializeField] private float jarakTembakBius = 40f;
    [SerializeField] private float konsumsiPeluruBius = 12.5f;
    [SerializeField] private float jangkauanTali = 4.8f;

    public event Action OnHotbarChanged;
    public event Action<int> OnSlotSelected;

    private Camera _mainCamera;
    private ProceduralFPPViewmodel _viewmodel;
    private PlayerStats _playerStats;
    private TerrainFirebreakSystem _firebreakSystem;

    private PickupableItem _targetPickupTerdeteksi;
    private PeatFire _targetGambutTerdeteksi;
    private ForestAnimalAI _targetBinatangTerdeteksi;
    private bool _sedangMenatapSumberAirEmber;
    private float _progresAnimasiCidukAir;
    private bool _sedangMencidukAir;
    private GameObject _cachedRiverObj;
    private PlayerMovement _playerMovement;
    private ParticleSystem _partikelBusaApar;
    private ParticleSystem _partikelSiramEmber;
    private ParticleSystem _partikelAnginJaring;
    private Material _materialPartikelUmum;

    private readonly HashSet<FlammableTree> _bufferPohonTerkena = new HashSet<FlammableTree>();
    private readonly HashSet<PeatFire> _bufferGambutTerkena = new HashSet<PeatFire>();
    private readonly HashSet<ForestAnimalAI> _bufferHewanTerkena = new HashSet<ForestAnimalAI>();
    private float _waktuPeringatanGambutSemprotTerakhir = -999f;

    private bool _sedangMenyemprot;
    private bool _sedangBidikTranquilizer;
    private float _progresBidik;
    private bool _sedangMengayunTool;
    private bool _efekAyunanSudahDipicu;
    private float _progresAyunan;
    private float _durasiAyunanAktif = 0.42f;
    private JenisItemTangan _jenisAyunanAktif = JenisItemTangan.Kosong;
    private int _frameTerakhirSiapkanTools = -100;

    public int IndexSlotAktif => indexSlotAktif;
    public PickupableItem TargetPickupSaatIni => _targetPickupTerdeteksi;
    public PeatFire TargetGambutSaatIni => _targetGambutTerdeteksi;
    public ForestAnimalAI TargetBinatangSaatIni => _targetBinatangTerdeteksi;
    public bool SedangMenyemprotApar => _sedangMenyemprot;
    public bool SedangBidikTranquilizer => _sedangBidikTranquilizer;
    public float ProgresBidikTranquilizer => _progresBidik;
    public bool SedangMenatapAirUntukEmber => _sedangMenatapSumberAirEmber;
    public bool PunyaUpgradeNozzleApar { get; set; }
    public bool BisaIsiAirEmberSaatIni
    {
        get
        {
            if (!_sedangMenatapSumberAirEmber) return false;
            SlotTanganData slot = SlotAktif;
            return slot != null && !slot.IsKosong && slot.jenisItem == JenisItemTangan.EmberAir && slot.muatan < slot.muatanMaks - 0.5f;
        }
    }

    /// <summary>
    /// Menyinkronkan field <see cref="alatAktif"/> sesuai item yang sedang dipegang pada slot aktif.
    /// </summary>
    public void PerbaruiAlatAktif()
    {
        SlotTanganData slot = SlotAktif;
        if (slot == null || slot.IsKosong)
        {
            alatAktif = JenisAlat.TanganKosong;
            return;
        }

        alatAktif = PickupableItem.KonversiKeJenisAlat(slot.jenisItem, slot.namaItem);
    }

    private void OnValidate()
    {
        TerapkanMigrasiModeCollectibleJikaPerlu();
    }

    private void TerapkanMigrasiModeCollectibleJikaPerlu()
    {
        if (_versiModeCollectible >= VersiModeCollectibleTerbaru)
            return;

        bekaliToolsUtamaSaatMulai = false;
        if (jarakInteraksiAmbil < 6.5f)
        {
            jarakInteraksiAmbil = 6.5f;
        }
        _versiModeCollectible = VersiModeCollectibleTerbaru;
    }

    private void Awake()
    {
        TerapkanMigrasiModeCollectibleJikaPerlu();
        if (Instance == null || Instance == this)
        {
            Instance = this;
        }

        PastikanUkuranArraySlot();
        PerbaruiAlatAktif();
    }

    private void OnEnable()
    {
        // Pastikan sistem sekat bakar aktif & menyimpan originalHeights Terrain sejak awal aktif
        _firebreakSystem = TerrainFirebreakSystem.PastikanTersedia(gameObject);
    }

    private void Start()
    {
        ResolveReferences();
        if (bekaliToolsUtamaSaatMulai && Time.frameCount != _frameTerakhirSiapkanTools)
        {
            SiapkanToolsUtamaPemain();
        }
        else
        {
            SinkronisasiObjekDiTangan();
            OnHotbarChanged?.Invoke();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (_materialPartikelUmum != null) Destroy(_materialPartikelUmum);
    }

    private void Update()
    {
        ResolveReferences();
        PerbaruiAlatAktif();
        PerbaruiVisibilitasTangan();

        if (!GameMenuController.IsGameplayActive || PlayerInventorySystem.IsInventoryOpen)
        {
            if (_sedangMenyemprot) HentikanSemprotanApar();
            _sedangBidikTranquilizer = false;
            _progresBidik = 0f;
            return;
        }

        BacaInputPilihSlot();
        DeteksiItemPickupDiDepan();
        BacaInputAmbilAtauJatuhkan();
        ProsesPenggunaanItemAktif(Time.deltaTime);
        PerbaruiAnimasiAyunanTool(Time.deltaTime);
        IsiUlangBusaCadangan(Time.deltaTime);
    }

    public void HentikanAksiSaatMenuTerbuka()
    {
        HentikanSemprotanApar();
        _sedangBidikTranquilizer = false;
        _progresBidik = 0f;
        _sedangMengayunTool = false;
        WorldMapSystem.Instance?.TutupPetaJikaTerbuka(false);
        ResetPoseToolAktif();
    }

    /// <summary>
    /// Mengosongkan seluruh 5 slot tangan di awal sesi permainan agar pemain memulai dengan Tangan Kosong
    /// dan mencari peralatan (APAR, Cangkul, Jaring, Peta, Ember Air) sebagai collectibles di tiap interest point map.
    /// </summary>
    public void ResetHotbarKosongAwal()
    {
        TerapkanMigrasiModeCollectibleJikaPerlu();
        ResolveReferences();
        PastikanUkuranArraySlot();

        if (_viewmodel != null && _viewmodel.WeaponMount == null && Application.isPlaying)
        {
            _viewmodel.GenerateViewmodel();
        }

        HentikanSemprotanApar();
        _sedangBidikTranquilizer = false;
        _progresBidik = 0f;
        _sedangMengayunTool = false;
        WorldMapSystem.Instance?.TutupPetaJikaTerbuka(false);

        for (int i = 0; i < JumlahSlotTangan; i++)
        {
            SlotTanganData s = slotTangan[i];
            if (s == null) continue;

            if (s.objekVisual != null)
            {
                if (Application.isPlaying) Destroy(s.objekVisual);
                else DestroyImmediate(s.objekVisual);
            }
            s.Kosongkan();
        }

        indexSlotAktif = 0;
        _targetPickupTerdeteksi = null;
        PunyaUpgradeNozzleApar = false;
        SinkronisasiObjekDiTangan();

        OnSlotSelected?.Invoke(indexSlotAktif);
        OnHotbarChanged?.Invoke();
    }

    /// <summary>
    /// Menghapus seluruh peralatan di Hotbar, Tas Inventory, serta upgrade alat (dipakai saat tersesat di hutan jam 19:00).
    /// </summary>
    public void KosongkanSemuaGearDanInventory()
    {
        ResetHotbarKosongAwal();
        PlayerInventorySystem.Instance?.ResetInventorySesiBaru();
        if (PlayerStats.Instance != null)
        {
            PlayerStats.Instance.ResetGearPasif();
        }
    }

    /// <summary>
    /// Menambahkan item hasil pembelian dari Toko Desa langsung ke Hotbar / Tas Inventory pemain.
    /// </summary>
    public bool TambahItemDariShop(JenisItemTangan jenis, string nama, Color warna, bool gunakanMuatan, float muatanMaksItem = 100f)
    {
        GameObject root = new GameObject($"ShopItem_{jenis}");
        GameObject model3D = ProceduralHandToolsBuilder.BuatModel3DTool(jenis, root.transform);
        Vector3 fppPos = new Vector3(0.02f, -0.08f, 0.12f);
        Vector3 fppRot = new Vector3(0f, 180f, 0f);
        if (model3D != null)
        {
            fppPos = model3D.transform.localPosition;
            fppRot = model3D.transform.localRotation.eulerAngles;
        }

        PickupableItem pickup = root.AddComponent<PickupableItem>();
        pickup.namaItem = nama;
        pickup.jenisItem = jenis;
        pickup.warnaIkon = warna;
        pickup.adalahCollectible = false;
        pickup.gunakanMuatan = gunakanMuatan;
        pickup.muatanMaks = Mathf.Max(1f, muatanMaksItem);
        pickup.muatanAwal = pickup.muatanMaks;
        pickup.posisiGenggamLokal = fppPos;
        pickup.rotasiGenggamEuler = fppRot;
        pickup.gunakanSkalaGenggamEksak = true;
        pickup.skalaGenggamLokal = Vector3.one;
        pickup.visualModelAlat = model3D != null ? model3D.transform : null;

        bool berhasil = TambahItemKeSlotKosong(pickup);
        if (!berhasil)
        {
            Destroy(root);
        }
        return berhasil;
    }

    public int CariIndexSlotBerdasarkanJenis(JenisItemTangan jenis)
    {
        if (jenis == JenisItemTangan.Kosong) return -1;
        PastikanUkuranArraySlot();
        for (int i = 0; i < JumlahSlotTangan; i++)
        {
            SlotTanganData s = slotTangan[i];
            if (s != null && !s.IsKosong && s.jenisItem == jenis)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Memastikan Slot 1 = APAR, Slot 2 = Cangkul, Slot 3 = Jaring, dan Slot 4 = Peta lengkap dengan model 3D-nya
    /// terpasang rapi di genggaman tangan pemain (WeaponMount), sedangkan Slot 5 kosong untuk pickup item.
    /// </summary>
    [ContextMenu("Debug: Pasang Semua Tools Utama Langsung")]
    public void SiapkanToolsUtamaPemain()
    {
        _frameTerakhirSiapkanTools = Time.frameCount;
        ResolveReferences();
        PastikanUkuranArraySlot();

        if (_viewmodel != null && _viewmodel.WeaponMount == null && Application.isPlaying)
        {
            _viewmodel.GenerateViewmodel();
        }

        Transform mount = AmbilMountTangan();

        // Bersihkan visual tool bawaan lama bila dipanggil ulang saat reload game
        for (int i = 0; i < JumlahSlotTangan; i++)
        {
            SlotTanganData s = slotTangan[i];
            if (s != null && s.toolBawaanPermanen && s.objekVisual != null)
            {
                if (Application.isPlaying) Destroy(s.objekVisual);
                else DestroyImmediate(s.objekVisual);
                s.objekVisual = null;
            }
        }

        // Slot 1: APAR Pemadam
        PasangToolBawaanPadaSlot(
            0,
            "APAR",
            JenisItemTangan.AparPemadam,
            new Color(0.95f, 0.26f, 0.22f, 1f),
            true,
            mount
        );

        // Slot 2: Cangkul
        PasangToolBawaanPadaSlot(
            1,
            "Cangkul",
            JenisItemTangan.Cangkul,
            new Color(0.92f, 0.66f, 0.28f, 1f),
            false,
            mount
        );

        // Slot 3: Jaring
        PasangToolBawaanPadaSlot(
            2,
            "Jaring",
            JenisItemTangan.Jaring,
            new Color(0.32f, 0.88f, 0.78f, 1f),
            false,
            mount
        );

        // Slot 4: Peta Wilayah
        WorldMapSystem.PastikanTersedia();
        PasangToolBawaanPadaSlot(
            3,
            "Peta",
            JenisItemTangan.Peta,
            new Color(0.95f, 0.82f, 0.46f, 1f),
            false,
            mount
        );

        // Slot 5: Biarkan kosong jika sebelumnya bukan pickup aktif (untuk Ember Air, dll.)
        if (slotTangan[4].sumberPickup == null)
        {
            slotTangan[4].Kosongkan();
        }

        indexSlotAktif = 0;
        _sedangMengayunTool = false;
        HentikanSemprotanApar();
        SinkronisasiObjekDiTangan();

        OnSlotSelected?.Invoke(indexSlotAktif);
        OnHotbarChanged?.Invoke();
    }

    private void PasangToolBawaanPadaSlot(
        int index,
        string nama,
        JenisItemTangan jenis,
        Color warnaIkon,
        bool pakaiMuatan,
        Transform mount)
    {
        SlotTanganData slot = slotTangan[index];
        slot.Kosongkan();
        slot.namaItem = nama;
        slot.jenisItem = jenis;
        slot.warnaIkon = warnaIkon;
        slot.gunakanMuatan = pakaiMuatan;
        slot.muatan = 100f;
        slot.muatanMaks = 100f;
        slot.toolBawaanPermanen = true;

        GameObject model3D = ProceduralHandToolsBuilder.BuatModel3DTool(jenis, mount);
        if (model3D != null)
        {
            slot.objekVisual = model3D;
            slot.posLokalDasar = model3D.transform.localPosition;
            slot.rotLokalDasar = model3D.transform.localRotation;
        }
    }

    public SlotTanganData AmbilSlot(int index)
    {
        PastikanUkuranArraySlot();
        if (index < 0 || index >= JumlahSlotTangan) return null;
        return slotTangan[index];
    }

    public SlotTanganData SlotAktif => AmbilSlot(indexSlotAktif);

    public void PilihSlot(int indexBaru)
    {
        PastikanUkuranArraySlot();
        int clamped = ((indexBaru % JumlahSlotTangan) + JumlahSlotTangan) % JumlahSlotTangan;
        if (clamped == indexSlotAktif)
            return;

        HentikanSemprotanApar();
        _sedangBidikTranquilizer = false;
        _progresBidik = 0f;
        ResetPoseToolAktif();
        _sedangMengayunTool = false;

        indexSlotAktif = clamped;
        SinkronisasiObjekDiTangan();

        if (Application.isPlaying)
        {
            GameAudioManager.Instance?.MainkanGantiSlot();
        }

        OnSlotSelected?.Invoke(indexSlotAktif);
        OnHotbarChanged?.Invoke();
    }

    public bool TambahItemKeSlotKosong(PickupableItem pickup)
    {
        if (pickup == null) return false;
        PastikanUkuranArraySlot();

        JenisItemTangan jenisMasuk = pickup.jenisItem == JenisItemTangan.Kosong
            ? JenisItemTangan.AlatUmum
            : pickup.jenisItem;

        // Jika pemain sudah memiliki alat utama dengan jenis yang sama (di Hotbar atau Tas), jadikan isi ulang penuh agar tidak duplikat
        if (jenisMasuk != JenisItemTangan.AlatUmum &&
            jenisMasuk != JenisItemTangan.Medkit &&
            jenisMasuk != JenisItemTangan.TabungOksigen)
        {
            int slotSama = CariIndexSlotBerdasarkanJenis(jenisMasuk);
            if (slotSama >= 0)
            {
                SlotTanganData existing = slotTangan[slotSama];
                if (existing.gunakanMuatan)
                {
                    existing.muatan = existing.muatanMaks;
                }

                pickup.KonsumsiSebagaiIsiUlang();
                PilihSlot(slotSama);
                OnHotbarChanged?.Invoke();
                GameAudioManager.Instance?.MainkanAmbilItem();
                PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                    $"{existing.namaItem.ToUpperInvariant()} DIISI ULANG!",
                    "Muatan penuh (100%) — siap digunakan kembali",
                    existing.warnaIkon
                );
                return true;
            }

            if (PlayerInventorySystem.Instance != null)
            {
                int tasSama = PlayerInventorySystem.Instance.CariIndexTasBerdasarkanJenis(jenisMasuk);
                if (tasSama >= 0)
                {
                    SlotTanganData existingTas = PlayerInventorySystem.Instance.AmbilSlotTas(tasSama);
                    if (existingTas != null)
                    {
                        if (existingTas.gunakanMuatan)
                        {
                            existingTas.muatan = existingTas.muatanMaks;
                        }
                        pickup.KonsumsiSebagaiIsiUlang();
                        GameAudioManager.Instance?.MainkanAmbilItem();
                        PlayerInventorySystem.Instance.SegarkanUISetelahPerubahan();
                        PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                            $"{existingTas.namaItem.ToUpperInvariant()} DIISI ULANG!",
                            "Tersimpan di Tas Inventory — muatan penuh (100%)",
                            existingTas.warnaIkon
                        );
                        return true;
                    }
                }
            }
        }

        int targetIndex = -1;
        if (slotTangan[indexSlotAktif].IsKosong)
        {
            targetIndex = indexSlotAktif;
        }
        else
        {
            for (int i = 0; i < JumlahSlotTangan; i++)
            {
                if (slotTangan[i].IsKosong)
                {
                    targetIndex = i;
                    break;
                }
            }
        }

        if (targetIndex < 0)
        {
            if (PlayerInventorySystem.Instance != null && PlayerInventorySystem.Instance.TambahItemKeTas(pickup))
            {
                GameAudioManager.Instance?.MainkanAmbilItem();
                PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                    $"MASUK KE INVENTORY: {pickup.namaItem.ToUpperInvariant()}!",
                    "Hotbar penuh — tekan [I] atau [Tab] untuk membuka Tas",
                    pickup.warnaIkon
                );
                return true;
            }

            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "INVENTORY & HOTBAR PENUH!",
                "Jatuhkan item [G] atau atur slot di Inventory [I]",
                new Color(1.0f, 0.45f, 0.25f, 1f),
                2.5f
            );
            return false;
        }

        Transform mount = AmbilMountTangan();
        pickup.SetStatusDipegang(true, mount);

        SlotTanganData slot = slotTangan[targetIndex];
        slot.namaItem = string.IsNullOrWhiteSpace(pickup.namaItem) ? pickup.gameObject.name : pickup.namaItem;
        slot.jenisItem = jenisMasuk;
        slot.ikonKustom = pickup.ikonKustom;
        slot.warnaIkon = pickup.warnaIkon;
        slot.gunakanMuatan = pickup.gunakanMuatan;
        slot.muatanMaks = Mathf.Max(1f, pickup.muatanMaks);
        slot.muatan = Mathf.Clamp(pickup.muatanAwal, 0f, slot.muatanMaks);
        slot.toolBawaanPermanen = false;
        slot.objekVisual = pickup.gameObject;
        slot.posLokalDasar = pickup.transform.localPosition;
        slot.rotLokalDasar = pickup.transform.localRotation;
        slot.sumberPickup = pickup;

        HentikanSemprotanApar();
        ResetPoseToolAktif();
        indexSlotAktif = targetIndex;
        SinkronisasiObjekDiTangan();

        OnSlotSelected?.Invoke(indexSlotAktif);
        OnHotbarChanged?.Invoke();
        GameAudioManager.Instance?.MainkanAmbilItem();

        PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
            $"COLLECTIBLE: {slot.namaItem.ToUpperInvariant()}!",
            AmbilSubjudulNotifikasiAlat(slot.jenisItem, targetIndex + 1, slot.muatan),
            slot.warnaIkon
        );
        return true;
    }

    private static string AmbilSubjudulNotifikasiAlat(JenisItemTangan jenis, int nomorSlot, float muatanSaatIni = 100f)
    {
        switch (jenis)
        {
            case JenisItemTangan.AparPemadam:
                return $"Masuk ke Slot [{nomorSlot}]  •  Tahan Klik Kiri untuk semprot busa pemadam api";
            case JenisItemTangan.Cangkul:
                return $"Masuk ke Slot [{nomorSlot}]  •  Klik Kiri untuk gali sekat bakar & api gambut";
            case JenisItemTangan.Jaring:
                return $"Masuk ke Slot [{nomorSlot}]  •  Klik Kiri untuk mengayunkan sapuan jaring";
            case JenisItemTangan.Peta:
                return $"Masuk ke Slot [{nomorSlot}]  •  Klik Kiri atau tekan [M] untuk membuka Peta Wilayah";
            case JenisItemTangan.EmberAir:
                return muatanSaatIni <= 0.5f
                    ? $"Masuk ke Slot [{nomorSlot}]  •  Dekati air sungai & tekan [E] untuk Isi Air"
                    : $"Masuk ke Slot [{nomorSlot}]  •  Klik Kiri untuk menyiramkan air pemadam";
            case JenisItemTangan.Medkit:
                return $"Masuk ke Slot [{nomorSlot}]  •  Klik Kiri untuk memulihkan +45 Health";
            case JenisItemTangan.TabungOksigen:
                return $"Masuk ke Slot [{nomorSlot}]  •  Klik Kiri untuk isi +65 Oksigen & jernihkan pandangan";
            case JenisItemTangan.Tranquilizer:
                return $"Masuk ke Slot [{nomorSlot}]  •  Tahan Klik Kanan bidik (ADS), Klik Kiri tembak bius";
            case JenisItemTangan.Tali:
                return $"Masuk ke Slot [{nomorSlot}]  •  Klik Kiri / [E] mengikat hewan buas yang terbius";
            default:
                return $"Tersimpan di Slot Tangan [{nomorSlot}]";
        }
    }

    public Transform AmbilMountTanganPublik()
    {
        return AmbilMountTangan();
    }

    public void SinkronisasiSetelahPerubahanInventory()
    {
        HentikanSemprotanApar();
        _sedangMengayunTool = false;
        ResetPoseToolAktif();
        SinkronisasiObjekDiTangan();
        OnHotbarChanged?.Invoke();
    }

    public bool JatuhkanItemSlotAktif()
    {
        return JatuhkanDataSlotKeDunia(SlotAktif);
    }

    public bool JatuhkanDataSlotKeDunia(SlotTanganData slot)
    {
        if (slot == null || slot.IsKosong || slot.toolBawaanPermanen)
            return false;

        HentikanSemprotanApar();

        if (slot.objekVisual != null)
        {
            slot.objekVisual.SetActive(true);
            Vector3 posisiJatuh = transform.position + transform.forward * 1.6f + Vector3.up * 0.4f;
            if (Physics.Raycast(posisiJatuh + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            {
                posisiJatuh = hit.point + Vector3.up * 0.35f;
            }

            if (slot.sumberPickup != null)
            {
                slot.sumberPickup.muatanAwal = slot.muatan;
                slot.sumberPickup.SetStatusDipegang(false, null);
                slot.objekVisual.transform.position = posisiJatuh;
                slot.objekVisual.transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            }
            else
            {
                slot.objekVisual.transform.SetParent(null, true);
                slot.objekVisual.transform.position = posisiJatuh;
            }
        }

        slot.Kosongkan();
        SinkronisasiObjekDiTangan();
        OnHotbarChanged?.Invoke();
        GameAudioManager.Instance?.MainkanJatuhkanItem();
        return true;
    }

    private void PastikanUkuranArraySlot()
    {
        if (slotTangan == null || slotTangan.Length != JumlahSlotTangan)
        {
            SlotTanganData[] baru = new SlotTanganData[JumlahSlotTangan];
            for (int i = 0; i < JumlahSlotTangan; i++)
            {
                baru[i] = (slotTangan != null && i < slotTangan.Length && slotTangan[i] != null)
                    ? slotTangan[i]
                    : new SlotTanganData();
            }
            slotTangan = baru;
        }
        else
        {
            for (int i = 0; i < JumlahSlotTangan; i++)
            {
                if (slotTangan[i] == null) slotTangan[i] = new SlotTanganData();
            }
        }

        indexSlotAktif = Mathf.Clamp(indexSlotAktif, 0, JumlahSlotTangan - 1);
    }

    private void ResolveReferences()
    {
        if (_mainCamera == null)
        {
            _mainCamera = GetComponentInChildren<Camera>();
            if (_mainCamera == null) _mainCamera = Camera.main;
        }

        if (_viewmodel == null)
        {
            _viewmodel = GetComponent<ProceduralFPPViewmodel>();
            if (_viewmodel == null) _viewmodel = GetComponentInChildren<ProceduralFPPViewmodel>();
        }

        if (_playerStats == null)
        {
            _playerStats = GetComponent<PlayerStats>();
        }

        if (_playerMovement == null)
        {
            _playerMovement = GetComponent<PlayerMovement>();
        }

        if (_firebreakSystem == null && Application.isPlaying)
        {
            _firebreakSystem = TerrainFirebreakSystem.PastikanTersedia(gameObject);
        }
    }

    private Transform AmbilMountTangan()
    {
        if (_viewmodel != null && _viewmodel.WeaponMount != null)
        {
            return _viewmodel.WeaponMount;
        }
        return _mainCamera != null ? _mainCamera.transform : transform;
    }

    private void SinkronisasiObjekDiTangan()
    {
        Transform mount = AmbilMountTangan();
        for (int i = 0; i < JumlahSlotTangan; i++)
        {
            SlotTanganData slot = slotTangan[i];
            if (slot == null || slot.objekVisual == null) continue;

            if (mount != null && slot.objekVisual.transform.parent != mount)
            {
                if (slot.sumberPickup != null)
                {
                    slot.sumberPickup.SetStatusDipegang(true, mount);
                    slot.posLokalDasar = slot.objekVisual.transform.localPosition;
                    slot.rotLokalDasar = slot.objekVisual.transform.localRotation;
                }
                else
                {
                    slot.objekVisual.transform.SetParent(mount, false);
                    slot.objekVisual.transform.localPosition = slot.posLokalDasar;
                    slot.objekVisual.transform.localRotation = slot.rotLokalDasar;
                }
            }

            if (slot.jenisItem == JenisItemTangan.EmberAir)
            {
                ProceduralHandToolsBuilder.PerbaruiVisualIsiAirEmber(slot.objekVisual, slot.RasioMuatan);
            }

            slot.objekVisual.SetActive(i == indexSlotAktif);
        }

        PerbaruiAlatAktif();
        PerbaruiVisibilitasTangan();
    }

    private void PerbaruiVisibilitasTangan()
    {
        if (_viewmodel == null) return;
        SlotTanganData aktif = SlotAktif;
        bool sedangPegangAlat = aktif != null && !aktif.IsKosong;
        // Saat memegang alat, sembunyikan tangan agar hanya alatnya saja yang terlihat
        _viewmodel.SetHandsVisible(!sedangPegangAlat);
    }

    private void ResetPoseToolAktif()
    {
        SlotTanganData slot = SlotAktif;
        if (slot != null && slot.objekVisual != null)
        {
            slot.objekVisual.transform.localPosition = slot.posLokalDasar;
            slot.objekVisual.transform.localRotation = slot.rotLokalDasar;
        }
    }

    private void BacaInputPilihSlot()
    {
        if (TekanAngkaSlot(1)) { PilihSlot(0); return; }
        if (TekanAngkaSlot(2)) { PilihSlot(1); return; }
        if (TekanAngkaSlot(3)) { PilihSlot(2); return; }
        if (TekanAngkaSlot(4)) { PilihSlot(3); return; }
        if (TekanAngkaSlot(5)) { PilihSlot(4); return; }

        float scroll = Input.GetAxis("Mouse ScrollWheel");
#if ENABLE_INPUT_SYSTEM
        if (Mathf.Abs(scroll) < 0.001f && Mouse.current != null)
        {
            scroll = Mouse.current.scroll.ReadValue().y * 0.01f;
        }
#endif
        if (scroll > 0.02f)
        {
            PilihSlot(indexSlotAktif - 1);
        }
        else if (scroll < -0.02f)
        {
            PilihSlot(indexSlotAktif + 1);
        }
    }

    private static bool TekanAngkaSlot(int nomor1Sampai5)
    {
        KeyCode alpha = KeyCode.Alpha0 + nomor1Sampai5;
        KeyCode keypad = KeyCode.Keypad0 + nomor1Sampai5;
        if (Input.GetKeyDown(alpha) || Input.GetKeyDown(keypad))
            return true;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            switch (nomor1Sampai5)
            {
                case 1: return Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame;
                case 2: return Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame;
                case 3: return Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame;
                case 4: return Keyboard.current.digit4Key.wasPressedThisFrame || Keyboard.current.numpad4Key.wasPressedThisFrame;
                case 5: return Keyboard.current.digit5Key.wasPressedThisFrame || Keyboard.current.numpad5Key.wasPressedThisFrame;
            }
        }
#endif
        return false;
    }

    private void DeteksiItemPickupDiDepan()
    {
        _targetPickupTerdeteksi = null;
        _targetGambutTerdeteksi = null;
        _targetBinatangTerdeteksi = null;
        _sedangMenatapSumberAirEmber = false;
        if (_mainCamera == null) return;

        Ray ray = new Ray(_mainCamera.transform.position, _mainCamera.transform.forward);
        float jarakCek = Mathf.Max(jarakInteraksiAmbil, jangkauanCangkul + 1.2f);
        RaycastHit[] semuaHit = Physics.SphereCastAll(ray, 0.35f, jarakCek, layerRaycastAmbil, QueryTriggerInteraction.Collide);
        float jarakTerdekatPickup = float.MaxValue;
        float jarakTerdekatGambut = float.MaxValue;
        float jarakTerdekatBinatang = float.MaxValue;

        for (int i = 0; i < semuaHit.Length; i++)
        {
            Collider col = semuaHit[i].collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;

            float d = semuaHit[i].distance;

            if (d <= jarakInteraksiAmbil)
            {
                PickupableItem item = col.GetComponentInParent<PickupableItem>();
                if (item != null && !item.SedangDipegang && d < jarakTerdekatPickup)
                {
                    jarakTerdekatPickup = d;
                    _targetPickupTerdeteksi = item;
                }

                ForestAnimalAI hewan = col.GetComponentInParent<ForestAnimalAI>();
                if (hewan != null && !hewan.SudahDiselamatkan && d < jarakTerdekatBinatang)
                {
                    jarakTerdekatBinatang = d;
                    _targetBinatangTerdeteksi = hewan;
                }
            }

            PeatFire gambut = col.GetComponentInParent<PeatFire>();
            if (gambut != null && !gambut.IsPadam && d < jarakTerdekatGambut)
            {
                jarakTerdekatGambut = d;
                _targetGambutTerdeteksi = gambut;
            }
        }

        // Cek apakah pemain sedang memegang Ember Air dan menghadap/berada di dekat permukaan air sungai terbuka
        SlotTanganData slot = SlotAktif;
        if (slot != null && !slot.IsKosong && slot.jenisItem == JenisItemTangan.EmberAir)
        {
            _sedangMenatapSumberAirEmber = CekSedangMenghadapAirTerbuka(ray);
        }
    }

    private bool CekSedangMenghadapAirTerbuka(Ray cameraRay)
    {
        if (_playerMovement != null && _playerMovement.IsInWater)
        {
            return true;
        }

        if (_cachedRiverObj == null)
        {
            _cachedRiverObj = GameObject.Find("RiverWater");
        }
        if (_cachedRiverObj == null || !_cachedRiverObj.activeInHierarchy)
        {
            return false;
        }

        Collider riverCol = _cachedRiverObj.GetComponent<Collider>();
        float permukaanAirY = riverCol != null ? riverCol.bounds.max.y : _cachedRiverObj.transform.position.y;
        const float jarakJangkauIsiAir = 8.5f;

        // 1. Cek perpotongan garis pandang kamera dengan bidang permukaan air (y = permukaanAirY)
        //    yang TIDAK terhalang oleh permukaan tanah daratan (TerrainCollider) di atasnya
        if (cameraRay.direction.y < -0.02f && cameraRay.origin.y > permukaanAirY - 0.15f)
        {
            float jarakKeBidangAir = (permukaanAirY - cameraRay.origin.y) / cameraRay.direction.y;
            if (jarakKeBidangAir > 0.1f && jarakKeBidangAir <= jarakJangkauIsiAir)
            {
                Vector3 titikAir = cameraRay.GetPoint(jarakKeBidangAir);
                bool dalamCakupanSungai = riverCol == null ||
                    (titikAir.x >= riverCol.bounds.min.x && titikAir.x <= riverCol.bounds.max.x &&
                     titikAir.z >= riverCol.bounds.min.z && titikAir.z <= riverCol.bounds.max.z);

                if (dalamCakupanSungai)
                {
                    float jarakPadatTerdekat = float.MaxValue;
                    RaycastHit[] hitPadat = Physics.RaycastAll(cameraRay, jarakKeBidangAir + 0.5f, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < hitPadat.Length; i++)
                    {
                        Collider c = hitPadat[i].collider;
                        if (c == null || c.transform.IsChildOf(transform)) continue;
                        if (c.gameObject == _cachedRiverObj) continue;
                        if (hitPadat[i].distance < jarakPadatTerdekat)
                        {
                            jarakPadatTerdekat = hitPadat[i].distance;
                        }
                    }

                    // Jika sinar kamera menyentuh permukaan air sebelum menyentuh dasar sungai/daratan, air benar-benar terbuka!
                    if (jarakKeBidangAir < jarakPadatTerdekat - 0.04f)
                    {
                        return true;
                    }
                }
            }
        }

        // 2. Cek bila pemain berdiri tepat di bibir sungai menghadap ke arah aliran sungai (tanpa harus menunduk tajam)
        if (cameraRay.direction.y < 0.35f)
        {
            Vector3 arahDatar = new Vector3(cameraRay.direction.x, 0f, cameraRay.direction.z);
            if (arahDatar.sqrMagnitude > 0.01f)
            {
                arahDatar.Normalize();
                Terrain[] terrains = Terrain.activeTerrains;
                for (int step = 1; step <= 3; step++)
                {
                    Vector3 ujiXZ = transform.position + arahDatar * (step * 1.6f);
                    if (CobaSampleTinggiTerrain(terrains, ujiXZ.x, ujiXZ.z, out float tinggiTanahDepan))
                    {
                        if (tinggiTanahDepan <= permukaanAirY - 0.10f && transform.position.y <= permukaanAirY + 5.0f)
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    private static bool CobaSampleTinggiTerrain(Terrain[] daftarTerrain, float wx, float wz, out float wy)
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
                    wy = t.SampleHeight(new Vector3(wx, 0f, wz)) + p.y;
                    return true;
                }
            }
        }
        wy = 999f;
        return false;
    }

    private void BacaInputAmbilAtauJatuhkan()
    {
        bool tekanAmbil = Input.GetKeyDown(KeyCode.E);
        bool tekanJatuh = Input.GetKeyDown(KeyCode.G);

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (!tekanAmbil) tekanAmbil = Keyboard.current.eKey.wasPressedThisFrame;
            if (!tekanJatuh) tekanJatuh = Keyboard.current.gKey.wasPressedThisFrame;
        }
#endif

        if (tekanAmbil)
        {
            if (_targetPickupTerdeteksi != null)
            {
                TambahItemKeSlotKosong(_targetPickupTerdeteksi);
                _targetPickupTerdeteksi = null;
            }
            else if (BisaIsiAirEmberSaatIni)
            {
                IsiAirKeEmberAktif();
            }
            else if (_targetBinatangTerdeteksi != null)
            {
                SlotTanganData slotSaatIni = SlotAktif;
                if (_targetBinatangTerdeteksi.adalahHewanBuas)
                {
                    if (slotSaatIni != null &&
                        !slotSaatIni.IsKosong &&
                        slotSaatIni.jenisItem == JenisItemTangan.Tali)
                    {
                        if (_targetBinatangTerdeteksi.TangkapDenganTali())
                        {
                            _targetBinatangTerdeteksi = null;
                        }
                    }
                    else
                    {
                        _targetBinatangTerdeteksi.Selamatkan(false);
                    }
                }
                else
                {
                    bool sedangPegangJaring = slotSaatIni != null &&
                                              !slotSaatIni.IsKosong &&
                                              slotSaatIni.jenisItem == JenisItemTangan.Jaring;
                    if (_targetBinatangTerdeteksi.Selamatkan(sedangPegangJaring))
                    {
                        MainkanPartikelSapuanJaring();
                        GameAudioManager.Instance?.MainkanSapuanJaring();
                        _targetBinatangTerdeteksi = null;
                    }
                }
            }
        }
        else if (tekanJatuh)
        {
            JatuhkanItemSlotAktif();
        }
    }

    private void IsiAirKeEmberAktif()
    {
        SlotTanganData slot = SlotAktif;
        if (slot == null || slot.IsKosong || slot.jenisItem != JenisItemTangan.EmberAir)
            return;

        slot.gunakanMuatan = true;
        slot.muatanMaks = Mathf.Max(1f, slot.muatanMaks);
        slot.muatan = slot.muatanMaks;
        if (slot.sumberPickup != null)
        {
            slot.sumberPickup.muatanAwal = slot.muatan;
        }

        ProceduralHandToolsBuilder.PerbaruiVisualIsiAirEmber(slot.objekVisual, slot.RasioMuatan);
        _sedangMencidukAir = true;
        _progresAnimasiCidukAir = 0f;

        GameAudioManager.Instance?.MainkanFootstep(JenisPermukaanPijakan.Air, true);
        GameAudioManager.Instance?.MainkanAmbilItem();
        OnHotbarChanged?.Invoke();

        PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
            "EMBER TERISI AIR PENUH!",
            "Muatan air 100% — Klik Kiri untuk menyiramkan ke api",
            new Color(0.28f, 0.78f, 0.98f, 1f),
            2.4f
        );
    }

    // =========================================================================
    // AKSI PENGGUNAAN TOOLS: APAR, CANGKUL, & JARING
    // =========================================================================

    private void ProsesPenggunaanItemAktif(float dt)
    {
        PerbaruiAlatAktif();

        if (!GameMenuController.BolehGunakanAlatTangan)
        {
            HentikanSemprotanApar();
            _sedangBidikTranquilizer = false;
            _progresBidik = 0f;
            return;
        }

        bool tahanKlikKiri = Input.GetMouseButton(0);
        bool klikKiriSekali = Input.GetMouseButtonDown(0);
        bool tahanKlikKanan = Input.GetMouseButton(1);

#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            if (!tahanKlikKiri) tahanKlikKiri = Mouse.current.leftButton.isPressed;
            if (!klikKiriSekali) klikKiriSekali = Mouse.current.leftButton.wasPressedThisFrame;
            if (!tahanKlikKanan) tahanKlikKanan = Mouse.current.rightButton.isPressed;
        }
#endif

        SlotTanganData slot = SlotAktif;
        bool bolehBidik = slot != null && !slot.IsKosong && slot.jenisItem == JenisItemTangan.Tranquilizer;
        _sedangBidikTranquilizer = bolehBidik && tahanKlikKanan;
        float targetBidik = _sedangBidikTranquilizer ? 1f : 0f;
        _progresBidik = Mathf.Lerp(_progresBidik, targetBidik, 1f - Mathf.Exp(-14f * dt));
        if (Mathf.Abs(_progresBidik - targetBidik) < 0.002f) _progresBidik = targetBidik;

        if (slot == null || slot.IsKosong)
        {
            HentikanSemprotanApar();
            if (klikKiriSekali)
            {
                EksekusiInteraksiTanganKosong();
            }
            return;
        }

        switch (slot.jenisItem)
        {
            case JenisItemTangan.AparPemadam:
            {
                bool adaBusa = !slot.gunakanMuatan || slot.muatan > 0.2f;
                if (tahanKlikKiri && adaBusa)
                {
                    MulaiAtauLanjutkanSemprotApar(slot, dt, klikKiriSekali);
                }
                else
                {
                    HentikanSemprotanApar();
                }
                break;
            }

            case JenisItemTangan.EmberAir:
            {
                HentikanSemprotanApar();
                bool adaAir = !slot.gunakanMuatan || slot.muatan > 0.5f;
                if (klikKiriSekali && !_sedangMengayunTool && !_sedangMencidukAir)
                {
                    if (adaAir)
                    {
                        MulaiAyunanTool(JenisItemTangan.EmberAir, 0.44f);
                    }
                    else
                    {
                        PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                            "EMBER MASIH KOSONG!",
                            "Dekati air sungai lalu tekan [E] untuk Isi Air terlebih dahulu",
                            new Color(0.35f, 0.78f, 0.98f, 1f),
                            2.4f
                        );
                    }
                }
                break;
            }

            case JenisItemTangan.Cangkul:
            {
                HentikanSemprotanApar();
                if ((klikKiriSekali || tahanKlikKiri) && !_sedangMengayunTool)
                {
                    MulaiAyunanTool(JenisItemTangan.Cangkul, 0.44f);
                }
                break;
            }

            case JenisItemTangan.Jaring:
            {
                HentikanSemprotanApar();
                if (klikKiriSekali && !_sedangMengayunTool)
                {
                    MulaiAyunanTool(JenisItemTangan.Jaring, 0.48f);
                }
                break;
            }

            case JenisItemTangan.Peta:
            {
                HentikanSemprotanApar();
                if (klikKiriSekali)
                {
                    WorldMapSystem.PastikanTersedia().TogglePetaDariItemTangan();
                }
                break;
            }

            case JenisItemTangan.Tranquilizer:
            {
                HentikanSemprotanApar();
                bool adaPeluru = !slot.gunakanMuatan || slot.muatan >= konsumsiPeluruBius - 0.01f;
                if (klikKiriSekali && !_sedangMengayunTool)
                {
                    if (adaPeluru)
                    {
                        MulaiAyunanTool(JenisItemTangan.Tranquilizer, 0.32f);
                    }
                    else
                    {
                        PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                            "PELURU BIUS HABIS!",
                            "Tranquilizer kosong — tidak ada isi ulang",
                            new Color(0.96f, 0.24f, 0.34f, 1f),
                            2.4f
                        );
                    }
                }
                break;
            }

            case JenisItemTangan.Tali:
            {
                HentikanSemprotanApar();
                if (klikKiriSekali && !_sedangMengayunTool)
                {
                    MulaiAyunanTool(JenisItemTangan.Tali, 0.46f);
                }
                break;
            }

            default:
            {
                HentikanSemprotanApar();
                if (klikKiriSekali)
                {
                    if (alatAktif == JenisAlat.EmberAir && !_sedangMengayunTool)
                    {
                        MulaiAyunanTool(JenisItemTangan.EmberAir, 0.44f);
                    }
                    else if (_playerStats != null)
                    {
                        GunakanItemKonsumabelPadaSlot(slot);
                    }
                }
                break;
            }
        }
    }

    private void MulaiAyunanTool(JenisItemTangan jenis, float durasi)
    {
        _sedangMengayunTool = true;
        _efekAyunanSudahDipicu = false;
        _progresAyunan = 0f;
        _durasiAyunanAktif = Mathf.Max(0.15f, durasi);
        _jenisAyunanAktif = jenis;
        GameAudioManager.Instance?.MainkanAyunanAlat(jenis);
    }

    private void PerbaruiAnimasiAyunanTool(float dt)
    {
        SlotTanganData slot = SlotAktif;
        if (slot == null || slot.objekVisual == null)
        {
            _sedangMengayunTool = false;
            return;
        }

        Transform tr = slot.objekVisual.transform;

        // Pose sedikit terangkat & bergetar halus saat menyemprot APAR
        if (slot.jenisItem == JenisItemTangan.AparPemadam && _sedangMenyemprot)
        {
            float getar = Mathf.Sin(Time.time * 42f) * 0.003f;
            tr.localPosition = Vector3.Lerp(tr.localPosition, slot.posLokalDasar + new Vector3(getar, 0.02f, 0.03f), 1f - Mathf.Exp(-18f * dt));
            tr.localRotation = Quaternion.Slerp(tr.localRotation, slot.rotLokalDasar * Quaternion.Euler(-7f, 0f, 0f), 1f - Mathf.Exp(-18f * dt));
            return;
        }

        // Pose mengangkat papan Peta lebih dekat ke arah pandang saat tampilan peta diperbesar
        if (slot.jenisItem == JenisItemTangan.Peta && WorldMapSystem.IsMapOverlayOpen)
        {
            tr.localPosition = Vector3.Lerp(tr.localPosition, slot.posLokalDasar + new Vector3(-0.04f, 0.04f, -0.02f), 1f - Mathf.Exp(-14f * dt));
            tr.localRotation = Quaternion.Slerp(tr.localRotation, slot.rotLokalDasar * Quaternion.Euler(-8f, 6f, 0f), 1f - Mathf.Exp(-14f * dt));
            return;
        }

        if (_sedangMencidukAir && slot.jenisItem == JenisItemTangan.EmberAir)
        {
            _progresAnimasiCidukAir += dt / 0.36f;
            float s = Mathf.Sin(Mathf.Clamp01(_progresAnimasiCidukAir) * Mathf.PI);
            tr.localPosition = slot.posLokalDasar + new Vector3(0f, -0.14f * s, 0.08f * s);
            tr.localRotation = slot.rotLokalDasar * Quaternion.Euler(34f * s, 0f, -8f * s);
            if (_progresAnimasiCidukAir >= 1f)
            {
                _sedangMencidukAir = false;
                ResetPoseToolAktif();
            }
            return;
        }

        // Hitung pose dasar aktif (blending hip-fire -> Aim Down Sight untuk Tranquilizer)
        Vector3 posDasarAktif = slot.posLokalDasar;
        Quaternion rotDasarAktif = slot.rotLokalDasar;
        float skalaRecoilAds = 1f;
        if (slot.jenisItem == JenisItemTangan.Tranquilizer && _progresBidik > 0.001f && _mainCamera != null && tr.parent != null)
        {
            float sAds = Mathf.SmoothStep(0f, 1f, _progresBidik);
            Vector3 adsWorldPos = _mainCamera.transform.TransformPoint(new Vector3(0f, -0.048f, 0.25f));
            Vector3 adsLocalPos = tr.parent.InverseTransformPoint(adsWorldPos);
            Quaternion adsLocalRot = Quaternion.Inverse(tr.parent.rotation) * _mainCamera.transform.rotation;
            posDasarAktif = Vector3.Lerp(slot.posLokalDasar, adsLocalPos, sAds);
            rotDasarAktif = Quaternion.Slerp(slot.rotLokalDasar, adsLocalRot, sAds);
            skalaRecoilAds = Mathf.Lerp(1f, 0.55f, sAds);
        }

        if (!_sedangMengayunTool)
        {
            if (slot.jenisItem == JenisItemTangan.Tranquilizer && _progresBidik > 0.001f)
            {
                tr.localPosition = posDasarAktif;
                tr.localRotation = rotDasarAktif;
            }
            else
            {
                tr.localPosition = Vector3.Lerp(tr.localPosition, posDasarAktif, 1f - Mathf.Exp(-16f * dt));
                tr.localRotation = Quaternion.Slerp(tr.localRotation, rotDasarAktif, 1f - Mathf.Exp(-16f * dt));
            }
            return;
        }

        _progresAyunan += dt / _durasiAyunanAktif;
        float t = Mathf.Clamp01(_progresAyunan);

        if (_jenisAyunanAktif == JenisItemTangan.Cangkul)
        {
            // Ayunan mencangkul: angkat ke atas-belakang -> hantam cepat ke depan-bawah -> kembali
            Vector3 offsetPos;
            Quaternion offsetRot;

            if (t < 0.28f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.28f);
                offsetPos = Vector3.Lerp(Vector3.zero, new Vector3(0.02f, 0.09f, -0.04f), k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(0f, -34f, k), 0f, Mathf.Lerp(0f, -6f, k));
            }
            else if (t < 0.58f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.28f) / 0.30f);
                offsetPos = Vector3.Lerp(new Vector3(0.02f, 0.09f, -0.04f), new Vector3(-0.02f, -0.10f, 0.14f), k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(-34f, 48f, k), Mathf.Lerp(0f, -8f, k), Mathf.Lerp(-6f, 8f, k));
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.58f) / 0.42f);
                offsetPos = Vector3.Lerp(new Vector3(-0.02f, -0.10f, 0.14f), Vector3.zero, k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(48f, 0f, k), Mathf.Lerp(-8f, 0f, k), Mathf.Lerp(8f, 0f, k));
            }

            tr.localPosition = slot.posLokalDasar + offsetPos;
            tr.localRotation = slot.rotLokalDasar * offsetRot;

            if (!_efekAyunanSudahDipicu && t >= 0.48f)
            {
                _efekAyunanSudahDipicu = true;
                EksekusiEfekCangkul();
            }
        }
        else if (_jenisAyunanAktif == JenisItemTangan.Jaring)
        {
            // Ayunan menyapu jaring: tarik kanan-atas -> sapu melengkung ke kiri-depan -> kembali
            Vector3 offsetPos;
            Quaternion offsetRot;

            if (t < 0.25f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.25f);
                offsetPos = Vector3.Lerp(Vector3.zero, new Vector3(0.08f, 0.05f, -0.03f), k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(0f, -18f, k), Mathf.Lerp(0f, 24f, k), Mathf.Lerp(0f, -18f, k));
            }
            else if (t < 0.65f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.40f);
                offsetPos = Vector3.Lerp(new Vector3(0.08f, 0.05f, -0.03f), new Vector3(-0.14f, -0.05f, 0.16f), k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(-18f, 32f, k), Mathf.Lerp(24f, -44f, k), Mathf.Lerp(-18f, 26f, k));
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.65f) / 0.35f);
                offsetPos = Vector3.Lerp(new Vector3(-0.14f, -0.05f, 0.16f), Vector3.zero, k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(32f, 0f, k), Mathf.Lerp(-44f, 0f, k), Mathf.Lerp(26f, 0f, k));
            }

            tr.localPosition = slot.posLokalDasar + offsetPos;
            tr.localRotation = slot.rotLokalDasar * offsetRot;

            if (!_efekAyunanSudahDipicu && t >= 0.45f)
            {
                _efekAyunanSudahDipicu = true;
                EksekusiEfekJaring();
            }
        }
        else if (_jenisAyunanAktif == JenisItemTangan.EmberAir)
        {
            // Ayunan menyiram ember air: tarik sedikit ke belakang -> tuang miring ke depan -> kembali
            Vector3 offsetPos;
            Quaternion offsetRot;

            if (t < 0.28f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.28f);
                offsetPos = Vector3.Lerp(Vector3.zero, new Vector3(0.03f, 0.06f, -0.05f), k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(0f, -22f, k), 0f, Mathf.Lerp(0f, -8f, k));
            }
            else if (t < 0.62f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.28f) / 0.34f);
                offsetPos = Vector3.Lerp(new Vector3(0.03f, 0.06f, -0.05f), new Vector3(-0.02f, -0.03f, 0.16f), k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(-22f, 64f, k), Mathf.Lerp(0f, -10f, k), Mathf.Lerp(-8f, 12f, k));
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.62f) / 0.38f);
                offsetPos = Vector3.Lerp(new Vector3(-0.02f, -0.03f, 0.16f), Vector3.zero, k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(64f, 0f, k), Mathf.Lerp(-10f, 0f, k), Mathf.Lerp(12f, 0f, k));
            }

            tr.localPosition = slot.posLokalDasar + offsetPos;
            tr.localRotation = slot.rotLokalDasar * offsetRot;

            if (!_efekAyunanSudahDipicu && t >= 0.42f)
            {
                _efekAyunanSudahDipicu = true;
                EksekusiEfekEmberAir(slot);
            }
        }
        else if (_jenisAyunanAktif == JenisItemTangan.Tranquilizer)
        {
            Vector3 offsetPos;
            Quaternion offsetRot;

            if (t < 0.2f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.2f);
                offsetPos = Vector3.Lerp(Vector3.zero, new Vector3(0f, 0.015f, -0.05f) * skalaRecoilAds, k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(0f, -12f * skalaRecoilAds, k), 0f, 0f);
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.8f);
                offsetPos = Vector3.Lerp(new Vector3(0f, 0.015f, -0.05f) * skalaRecoilAds, Vector3.zero, k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(-12f * skalaRecoilAds, 0f, k), 0f, 0f);
            }

            tr.localPosition = posDasarAktif + offsetPos;
            tr.localRotation = rotDasarAktif * offsetRot;

            if (!_efekAyunanSudahDipicu)
            {
                _efekAyunanSudahDipicu = true;
                EksekusiTembakBius(slot);
            }
        }
        else if (_jenisAyunanAktif == JenisItemTangan.Tali)
        {
            Vector3 offsetPos;
            Quaternion offsetRot;

            if (t < 0.3f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.3f);
                offsetPos = Vector3.Lerp(Vector3.zero, new Vector3(0.04f, 0.08f, -0.04f), k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(0f, -30f, k), Mathf.Lerp(0f, 10f, k), 0f);
            }
            else if (t < 0.6f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.3f);
                offsetPos = Vector3.Lerp(new Vector3(0.04f, 0.08f, -0.04f), new Vector3(-0.02f, -0.02f, 0.18f), k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(-30f, 35f, k), Mathf.Lerp(10f, -10f, k), 0f);
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f);
                offsetPos = Vector3.Lerp(new Vector3(-0.02f, -0.02f, 0.18f), Vector3.zero, k);
                offsetRot = Quaternion.Euler(Mathf.Lerp(35f, 0f, k), Mathf.Lerp(-10f, 0f, k), 0f);
            }

            tr.localPosition = slot.posLokalDasar + offsetPos;
            tr.localRotation = slot.rotLokalDasar * offsetRot;

            if (!_efekAyunanSudahDipicu && t >= 0.45f)
            {
                _efekAyunanSudahDipicu = true;
                EksekusiEfekTali();
            }
        }

        if (_progresAyunan >= 1f)
        {
            _sedangMengayunTool = false;
            ResetPoseToolAktif();
        }
    }

    private void EksekusiEfekCangkul()
    {
        if (_mainCamera == null) return;

        if (_firebreakSystem == null)
        {
            _firebreakSystem = TerrainFirebreakSystem.PastikanTersedia(gameObject);
        }

        Vector3 asal = _mainCamera.transform.position;
        Vector3 arah = _mainCamera.transform.forward;
        float jarakRaycast = Mathf.Max(jangkauanCangkul, 7.2f);

        bool kenaSasaran = false;
        Vector3 titikPusatSekat = transform.position + transform.forward * 2.2f;
        _bufferGambutTerkena.Clear();
        _bufferPohonTerkena.Clear();

        // Cek langsung jika bidikan cangkul mengarah ke objek PeatFire (termasuk bila collider berupa trigger)
        RaycastHit[] hitBidikanSemua = Physics.SphereCastAll(asal, 0.42f, arah, jarakRaycast, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hitBidikanSemua.Length; i++)
        {
            Collider col = hitBidikanSemua[i].collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;

            PeatFire gambutLangsung = col.GetComponentInParent<PeatFire>();
            if (gambutLangsung != null)
            {
                _bufferGambutTerkena.Add(gambutLangsung);
            }
        }

        // 1. Raycast dari arah bidikan cangkul pemain untuk mengambil koordinat dunia (hit.point) pada Terrain
        if (CobaRaycastCangkul(asal, arah, jarakRaycast, out RaycastHit hit))
        {
            kenaSasaran = true;
            titikPusatSekat = hit.point;

            PeatFire gambutHit = hit.collider != null ? hit.collider.GetComponentInParent<PeatFire>() : null;
            if (gambutHit != null)
            {
                _bufferGambutTerkena.Add(gambutHit);
            }

            Terrain terrainHit = AmbilTerrainDariCollider(hit.collider);
            if (terrainHit != null)
            {
                // Gali cekungan parit sekat bakar secara real-time di TerrainData & mainkan partikel percikan tanah
                _firebreakSystem.GaliCekunganSekatBakar(hit.point, hit.normal, terrainHit);
            }
            else
            {
                // Jika cangkul mengenai batang pohon/batu/gambut di atas Terrain, proyeksikan ke permukaan Terrain tepat di bawahnya
                if (CobaCariTerrainDiBawahTitik(hit.point + Vector3.up * 1.0f, 4.5f, out RaycastHit terrainBawah, out Terrain terrainProyeksi))
                {
                    titikPusatSekat = terrainBawah.point;
                    _firebreakSystem.GaliCekunganSekatBakar(terrainBawah.point, terrainBawah.normal, terrainProyeksi);
                }
                else
                {
                    _firebreakSystem.MainkanPartikelPercikanTanah(hit.point, hit.normal);
                }
            }
        }
        else
        {
            // Fallback bila kamera mengarah agak mendatar: cangkul permukaan Terrain tepat di depan langkah pemain
            Vector3 titikDepan = transform.position + transform.forward * 2.2f + Vector3.up * 2.0f;
            if (CobaCariTerrainDiBawahTitik(titikDepan, 6.5f, out RaycastHit groundHit, out Terrain terrainDepan))
            {
                kenaSasaran = true;
                titikPusatSekat = groundHit.point;
                _firebreakSystem.GaliCekunganSekatBakar(groundHit.point, groundHit.normal, terrainDepan);
            }
        }

        // 2. Gali titik Api Gambut (PeatFire) yang berada di titik sasaran cangkul dengan mengirim alatAktif
        Collider[] sekitarGambut = Physics.OverlapSphere(titikPusatSekat, 2.45f, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < sekitarGambut.Length; i++)
        {
            PeatFire gambut = sekitarGambut[i].GetComponentInParent<PeatFire>();
            if (gambut != null)
            {
                _bufferGambutTerkena.Add(gambut);
            }
        }

        foreach (PeatFire gambut in _bufferGambutTerkena)
        {
            if (gambut != null && !gambut.IsPadam)
            {
                kenaSasaran = true;
                gambut.GaliGambut(kekuatanGaliCangkul, alatAktif);
            }
        }

        // 3. Aktifkan blokir penyebaran/penyalaan ulang sekat bakar pada pohon sekitar.
        // Pengiriman alatAktif (Cangkul) ke Padamkan akan ditolak otomatis oleh filter FlammableTree.
        float radiusEfekPohon = _firebreakSystem != null ? Mathf.Max(3.4f, _firebreakSystem.RadiusPerlindunganPohon) : 4.25f;
        Collider[] sekitar = Physics.OverlapSphere(titikPusatSekat, radiusEfekPohon, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < sekitar.Length; i++)
        {
            FlammableTree pohon = sekitar[i].GetComponentInParent<FlammableTree>();
            if (pohon != null && _bufferPohonTerkena.Add(pohon))
            {
                kenaSasaran = true;
                pohon.AktifkanPerlindunganSekatBakar();
                if (pohon.IsTerbakar)
                {
                    pohon.Padamkan(28f, alatAktif);
                }
            }
        }

        if (kenaSasaran)
        {
            GameAudioManager.Instance?.MainkanHantamanCangkul();
        }
    }

    private bool CobaRaycastCangkul(Vector3 asal, Vector3 arah, float jarakMaks, out RaycastHit hasilTerdekat)
    {
        hasilTerdekat = default;
        RaycastHit[] semuaHit = Physics.RaycastAll(asal, arah, jarakMaks, ~0, QueryTriggerInteraction.Ignore);
        if (semuaHit == null || semuaHit.Length == 0)
        {
            return false;
        }

        float jarakMin = float.MaxValue;
        bool ditemukan = false;

        for (int i = 0; i < semuaHit.Length; i++)
        {
            Collider col = semuaHit[i].collider;
            if (col == null || col.transform.IsChildOf(transform))
            {
                continue;
            }

            if (semuaHit[i].distance < jarakMin)
            {
                jarakMin = semuaHit[i].distance;
                hasilTerdekat = semuaHit[i];
                ditemukan = true;
            }
        }

        return ditemukan;
    }

    private static bool CobaCariTerrainDiBawahTitik(Vector3 asalAtas, float jarakTurun, out RaycastHit terrainHit, out Terrain terrain)
    {
        terrainHit = default;
        terrain = null;

        RaycastHit[] hits = Physics.RaycastAll(asalAtas, Vector3.down, jarakTurun, ~0, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0)
        {
            return false;
        }

        float jarakMin = float.MaxValue;
        for (int i = 0; i < hits.Length; i++)
        {
            Terrain t = AmbilTerrainDariCollider(hits[i].collider);
            if (t != null && hits[i].distance < jarakMin)
            {
                jarakMin = hits[i].distance;
                terrainHit = hits[i];
                terrain = t;
            }
        }

        return terrain != null;
    }

    private static Terrain AmbilTerrainDariCollider(Collider col)
    {
        if (col == null)
        {
            return null;
        }

        if (col is TerrainCollider)
        {
            Terrain t = col.GetComponent<Terrain>();
            if (t != null)
            {
                return t;
            }
        }

        return col.GetComponent<Terrain>();
    }

    private void EksekusiEfekJaring()
    {
        if (_mainCamera == null) return;

        MainkanPartikelSapuanJaring();
        GameAudioManager.Instance?.MainkanSapuanJaring();

        Vector3 pusatSapuan = _mainCamera.transform.position + _mainCamera.transform.forward * 2.4f;
        Collider[] kena = Physics.OverlapSphere(pusatSapuan, jangkauanJaring * 0.55f, ~0, QueryTriggerInteraction.Collide);
        _bufferPohonTerkena.Clear();
        _bufferGambutTerkena.Clear();

        for (int i = 0; i < kena.Length; i++)
        {
            // Jaring dapat langsung menangkap objek item atau menyelamatkan hewan jinak di jangkauan
            PickupableItem item = kena[i].GetComponentInParent<PickupableItem>();
            if (item != null && !item.SedangDipegang)
            {
                if (TambahItemKeSlotKosong(item))
                {
                    break;
                }
            }

            ForestAnimalAI hewan = kena[i].GetComponentInParent<ForestAnimalAI>();
            if (hewan != null && !hewan.SudahDiselamatkan)
            {
                if (hewan.Selamatkan(true))
                {
                    break;
                }
            }

            // Kirim alatAktif (Jaring) — akan difilter/diabaikan oleh FlammableTree & PeatFire
            FlammableTree pohon = kena[i].GetComponentInParent<FlammableTree>();
            if (pohon != null && pohon.IsTerbakar && _bufferPohonTerkena.Add(pohon))
            {
                pohon.Padamkan(12f, alatAktif);
            }

            PeatFire gambut = kena[i].GetComponentInParent<PeatFire>();
            if (gambut != null && !gambut.IsPadam && _bufferGambutTerkena.Add(gambut))
            {
                gambut.GaliGambut(10f, alatAktif);
            }
        }
    }

    private void EksekusiInteraksiTanganKosong()
    {
        if (_mainCamera == null) return;

        Ray ray = new Ray(_mainCamera.transform.position, _mainCamera.transform.forward);
        if (Physics.SphereCast(ray, 0.35f, out RaycastHit hit, 4.5f, ~0, QueryTriggerInteraction.Collide))
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) return;

            FlammableTree pohon = hit.collider.GetComponentInParent<FlammableTree>();
            if (pohon != null && pohon.IsTerbakar)
            {
                pohon.Padamkan(5f, alatAktif);
            }

            PeatFire gambut = hit.collider.GetComponentInParent<PeatFire>();
            if (gambut != null && !gambut.IsPadam)
            {
                gambut.GaliGambut(5f, alatAktif);
            }
        }
    }

    private void EksekusiEfekEmberAir(SlotTanganData slot)
    {
        if (_mainCamera == null) return;

        MainkanPartikelSiramEmber();
        GameAudioManager.Instance?.MainkanSiramEmberAir();

        if (slot != null && slot.gunakanMuatan)
        {
            slot.muatan = Mathf.Max(0f, slot.muatan - 25f);
            if (slot.sumberPickup != null)
            {
                slot.sumberPickup.muatanAwal = slot.muatan;
            }
            ProceduralHandToolsBuilder.PerbaruiVisualIsiAirEmber(slot.objekVisual, slot.RasioMuatan);
            OnHotbarChanged?.Invoke();
        }

        Vector3 asal = _mainCamera.transform.position;
        Vector3 arah = _mainCamera.transform.forward;
        _bufferPohonTerkena.Clear();
        _bufferGambutTerkena.Clear();
        _bufferHewanTerkena.Clear();

        RaycastHit[] hits = Physics.SphereCastAll(asal, 1.45f, arah, jangkauanEmberAir, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;

            FlammableTree pohon = col.GetComponentInParent<FlammableTree>();
            if (pohon != null && pohon.IsTerbakar && _bufferPohonTerkena.Add(pohon))
            {
                pohon.Padamkan(kekuatanSiramEmberAir, alatAktif);
            }

            PeatFire gambut = col.GetComponentInParent<PeatFire>();
            if (gambut != null && !gambut.IsPadam && _bufferGambutTerkena.Add(gambut))
            {
                gambut.PadamkanGambut(kekuatanSiramEmberAir, alatAktif);
            }

            ForestAnimalAI hewan = col.GetComponentInParent<ForestAnimalAI>();
            if (hewan != null && hewan.adalahHewanBuas && _bufferHewanTerkena.Add(hewan))
            {
                hewan.UsirDenganAir(transform.position, 6f);
            }
        }
    }

    private void EksekusiTembakBius(SlotTanganData slot)
    {
        if (_mainCamera == null) return;

        if (slot != null && slot.gunakanMuatan)
        {
            slot.muatan = Mathf.Max(0f, slot.muatan - konsumsiPeluruBius);
            if (slot.sumberPickup != null)
            {
                slot.sumberPickup.muatanAwal = slot.muatan;
            }
            OnHotbarChanged?.Invoke();
        }

        Ray ray = new Ray(_mainCamera.transform.position, _mainCamera.transform.forward);
        RaycastHit[] hits = Physics.SphereCastAll(ray, 0.3f, jarakTembakBius, ~0, QueryTriggerInteraction.Collide);

        ForestAnimalAI hewanTerdekat = null;
        float jarakHewanTerdekat = float.MaxValue;
        float jarakPenghalangTerdekat = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;

            float d = hits[i].distance;
            ForestAnimalAI hewan = col.GetComponentInParent<ForestAnimalAI>();
            if (hewan != null)
            {
                if (!hewan.SudahDiselamatkan && d < jarakHewanTerdekat)
                {
                    jarakHewanTerdekat = d;
                    hewanTerdekat = hewan;
                }
                continue;
            }

            if (!col.isTrigger && col.GetComponentInParent<PickupableItem>() == null)
            {
                if (d < jarakPenghalangTerdekat)
                {
                    jarakPenghalangTerdekat = d;
                }
            }
        }

        if (hewanTerdekat != null && jarakHewanTerdekat < jarakPenghalangTerdekat)
        {
            hewanTerdekat.Bius();
        }
    }

    private void EksekusiEfekTali()
    {
        if (_mainCamera == null) return;

        MainkanPartikelSapuanJaring();
        GameAudioManager.Instance?.MainkanSapuanJaring();

        Vector3 pusat = _mainCamera.transform.position + _mainCamera.transform.forward * 2.4f;
        Collider[] kena = Physics.OverlapSphere(pusat, jangkauanTali * 0.55f, ~0, QueryTriggerInteraction.Collide);

        for (int i = 0; i < kena.Length; i++)
        {
            ForestAnimalAI hewan = kena[i].GetComponentInParent<ForestAnimalAI>();
            if (hewan != null && !hewan.SudahDiselamatkan)
            {
                hewan.TangkapDenganTali();
                break;
            }
        }
    }

    private void MainkanPartikelSiramEmber()
    {
        if (_mainCamera == null) return;
        if (_partikelSiramEmber == null)
        {
            GameObject go = new GameObject("VFX_SiramEmberAir");
            Transform anchor = AmbilMountTangan();
            go.transform.SetParent(anchor, false);
            go.transform.localPosition = new Vector3(0.04f, -0.02f, 0.35f);
            _partikelSiramEmber = go.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();

            ParticleSystem.MainModule main = _partikelSiramEmber.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.40f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(8.5f, 13.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
            main.gravityModifier = 1.15f;
            main.maxParticles = 180;
            main.startColor = new Color(0.35f, 0.80f, 0.98f, 0.86f);

            ParticleSystem.EmissionModule em = _partikelSiramEmber.emission;
            em.enabled = false;

            ParticleSystem.ShapeModule sh = _partikelSiramEmber.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 18f;
            sh.radius = 0.10f;

            psr.sharedMaterial = AmbilMaterialPartikelPutih();
            psr.shadowCastingMode = ShadowCastingMode.Off;
        }

        _partikelSiramEmber.transform.rotation = _mainCamera.transform.rotation;
        _partikelSiramEmber.Emit(36);
    }

    private void MainkanPartikelSapuanJaring()
    {
        if (_mainCamera == null) return;
        if (_partikelAnginJaring == null)
        {
            GameObject go = new GameObject("VFX_SapuanJaring");
            go.transform.SetParent(_mainCamera.transform, false);
            go.transform.localPosition = new Vector3(0f, -0.05f, 0.85f);
            _partikelAnginJaring = go.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();

            ParticleSystem.MainModule main = _partikelAnginJaring.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            main.startColor = new Color(0.85f, 0.98f, 0.95f, 0.45f);

            ParticleSystem.EmissionModule em = _partikelAnginJaring.emission;
            em.enabled = false;

            ParticleSystem.ShapeModule sh = _partikelAnginJaring.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 25f;
            sh.radius = 0.25f;

            psr.sharedMaterial = AmbilMaterialPartikelPutih();
            psr.shadowCastingMode = ShadowCastingMode.Off;
        }

        _partikelAnginJaring.Emit(12);
    }

    public bool GunakanItemKonsumabelPadaSlot(SlotTanganData slot)
    {
        if (slot == null || slot.IsKosong) return false;
        ResolveReferences();
        if (_playerStats == null) return false;

        if (slot.jenisItem == JenisItemTangan.Medkit)
        {
            _playerStats.PulihkanHealth(45f);
            GameAudioManager.Instance?.MainkanPakaiItem(JenisItemTangan.Medkit);
            KurangiAtauHabiskanItemKonsumabel(slot, 50f);
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "MEDKIT DIGUNAKAN!",
                "Health pulih +45%",
                new Color(0.95f, 0.34f, 0.36f, 1f),
                2.2f
            );
            return true;
        }
        else if (slot.jenisItem == JenisItemTangan.TabungOksigen)
        {
            _playerStats.PulihkanOksigen(65f);
            _playerStats.PulihkanSprint(35f);
            _playerStats.RedakanEfekAsapSementara(8f);
            GameAudioManager.Instance?.MainkanPakaiItem(JenisItemTangan.TabungOksigen);
            KurangiAtauHabiskanItemKonsumabel(slot, 50f);
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "OKSIGEN DIPAKAI!",
                "+65 Oksigen & meredakan batuk / pandangan buram sementara",
                new Color(0.28f, 0.86f, 0.98f, 1f),
                2.4f
            );
            return true;
        }

        return false;
    }

    private void KurangiAtauHabiskanItemKonsumabel(SlotTanganData slot, float jumlahPakai)
    {
        if (slot.gunakanMuatan)
        {
            slot.muatan = Mathf.Max(0f, slot.muatan - jumlahPakai);
            if (slot.sumberPickup != null)
            {
                slot.sumberPickup.muatanAwal = slot.muatan;
            }
            if (slot.muatan <= 0.01f)
            {
                if (slot.objekVisual != null)
                {
                    if (Application.isPlaying) Destroy(slot.objekVisual);
                    else DestroyImmediate(slot.objekVisual);
                }
                slot.Kosongkan();
            }
        }
        SinkronisasiObjekDiTangan();
        OnHotbarChanged?.Invoke();
    }

    private void IsiUlangBusaCadangan(float dt)
    {
        if (_sedangMenyemprot || isiUlangOtomatisBusaPerDetik <= 0f) return;

        for (int i = 0; i < JumlahSlotTangan; i++)
        {
            SlotTanganData s = slotTangan[i];
            if (s == null || !s.gunakanMuatan || s.muatan >= s.muatanMaks) continue;

            // Hanya APAR yang memiliki pemulihan tekanan busa bertahap; Ember Air TIDAK mengisi otomatis (harus [E] Isi Air di sungai)
            if (s.jenisItem == JenisItemTangan.AparPemadam)
            {
                s.muatan = Mathf.Min(s.muatanMaks, s.muatan + isiUlangOtomatisBusaPerDetik * dt);
            }
        }
    }

    private void MulaiAtauLanjutkanSemprotApar(SlotTanganData slot, float dt, bool klikAwalFrameIni)
    {
        if (_mainCamera == null) return;

        PastikanPartikelSemprotApar();
        if (!_sedangMenyemprot)
        {
            _sedangMenyemprot = true;
            if (_partikelBusaApar != null && !_partikelBusaApar.isPlaying)
            {
                _partikelBusaApar.Play(true);
            }
        }

        float faktorKonsumsi = PunyaUpgradeNozzleApar ? 0.75f : 1.0f;
        float kekuatanEfektif = kekuatanPadamAparPerDetik * (PunyaUpgradeNozzleApar ? 1.45f : 1.0f);

        if (slot.gunakanMuatan && konsumsiBusaPerDetik > 0f)
        {
            slot.muatan = Mathf.Max(0f, slot.muatan - konsumsiBusaPerDetik * faktorKonsumsi * dt);
        }

        Vector3 asal = _mainCamera.transform.position;
        Vector3 arah = _mainCamera.transform.forward;
        bool mengenaiApiAktif = false;
        _bufferPohonTerkena.Clear();
        _bufferGambutTerkena.Clear();
        _bufferHewanTerkena.Clear();

        RaycastHit[] hits = Physics.SphereCastAll(asal, radiusSemprotApar, arah, jarakSemprotApar, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;

            FlammableTree pohon = col.GetComponentInParent<FlammableTree>();
            if (pohon != null && pohon.IsTerbakar && _bufferPohonTerkena.Add(pohon))
            {
                mengenaiApiAktif = true;
                pohon.Padamkan(kekuatanEfektif * dt, alatAktif);
            }

            PeatFire gambut = col.GetComponentInParent<PeatFire>();
            if (gambut != null && !gambut.IsPadam && _bufferGambutTerkena.Add(gambut))
            {
                if (gambut.sudahDigali)
                {
                    mengenaiApiAktif = true;
                    gambut.PadamkanGambut(kekuatanEfektif * dt, alatAktif);
                }
                else if (klikAwalFrameIni || (Time.time - _waktuPeringatanGambutSemprotTerakhir >= 0.9f))
                {
                    _waktuPeringatanGambutSemprotTerakhir = Time.time;
                    gambut.PadamkanGambut(kekuatanEfektif * dt, alatAktif);
                }
            }

            ForestAnimalAI hewan = col.GetComponentInParent<ForestAnimalAI>();
            if (hewan != null && hewan.adalahHewanBuas && _bufferHewanTerkena.Add(hewan))
            {
                hewan.UsirDenganAir(transform.position, 4.5f);
            }
        }

        GameAudioManager.Instance?.SetSemprotanAparAktif(true, mengenaiApiAktif);
    }

    private void HentikanSemprotanApar()
    {
        if (!_sedangMenyemprot) return;
        _sedangMenyemprot = false;
        GameAudioManager.Instance?.SetSemprotanAparAktif(false, false);

        if (_partikelBusaApar != null && _partikelBusaApar.isPlaying)
        {
            _partikelBusaApar.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void PastikanPartikelSemprotApar()
    {
        if (_partikelBusaApar != null || _mainCamera == null) return;

        GameObject vfxObj = new GameObject("VFX_Semprotan_APAR");
        Transform anchor = AmbilMountTangan();
        vfxObj.transform.SetParent(anchor, false);
        vfxObj.transform.localPosition = new Vector3(0.03f, 0.04f, 0.40f);
        vfxObj.transform.localRotation = Quaternion.identity;

        _partikelBusaApar = vfxObj.AddComponent<ParticleSystem>();
        ParticleSystemRenderer psr = vfxObj.GetComponent<ParticleSystemRenderer>();

        ParticleSystem.MainModule main = _partikelBusaApar.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(13f, 18f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
        main.gravityModifier = 0.15f;
        main.maxParticles = 350;
        main.startColor = new Color(0.95f, 0.98f, 1.0f, 0.84f);

        ParticleSystem.EmissionModule emission = _partikelBusaApar.emission;
        emission.enabled = true;
        emission.rateOverTime = 115f;

        ParticleSystem.ShapeModule shape = _partikelBusaApar.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 9f;
        shape.radius = 0.04f;
        vfxObj.transform.rotation = _mainCamera.transform.rotation;

        ParticleSystem.SizeOverLifetimeModule sol = _partikelBusaApar.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 2.2f));

        ParticleSystem.ColorOverLifetimeModule col = _partikelBusaApar.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.95f, 1f), 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.55f, 0.6f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = new ParticleSystem.MinMaxGradient(grad);

        psr.sharedMaterial = AmbilMaterialPartikelPutih();
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
    }

    private void LateUpdate()
    {
        if (_partikelBusaApar != null && _mainCamera != null && _sedangMenyemprot)
        {
            _partikelBusaApar.transform.rotation = _mainCamera.transform.rotation;
        }
    }

    private Material AmbilMaterialPartikelPutih()
    {
        if (_materialPartikelUmum != null) return _materialPartikelUmum;

        RenderPipelineAsset pipe = GraphicsSettings.currentRenderPipeline;
        if (pipe != null && pipe.defaultParticleMaterial != null)
        {
            _materialPartikelUmum = new Material(pipe.defaultParticleMaterial);
            return _materialPartikelUmum;
        }

        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh != null) _materialPartikelUmum = new Material(sh);
        return _materialPartikelUmum;
    }
}
