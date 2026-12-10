using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Sistem inventori 4 Slot Tangan pemain:
/// - Otomatis membekali pemain dengan 3 Tools utama di awal permainan:
///   Slot 1: APAR (semprot busa pemadam api),
///   Slot 2: Cangkul (mencangkul tanah sekat bakar & meredam bara akar pohon),
///   Slot 3: Jaring (menyapu/menangkap objek & memadamkan percikan bara),
///   Slot 4: Kosong (untuk mengambil item tambahan di dunia dengan [E]).
/// - Navigasi tombol angka 1, 2, 3, 4 atau Scroll Wheel mouse.
/// - Terhubung otomatis ke ProceduralFPPViewmodel.WeaponMount dan PlayerHUD.
/// </summary>
[DisallowMultipleComponent]
public class PlayerHotbar : MonoBehaviour
{
    public const int JumlahSlotTangan = 4;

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

    [Header("4 Slot Tangan (Slot 1 - 4)")]
    [Tooltip("Jika aktif, otomatis mengisi Slot 1 = APAR, Slot 2 = Cangkul, Slot 3 = Jaring saat mulai.")]
    [SerializeField] private bool bekaliToolsUtamaSaatMulai = true;
    [SerializeField] private SlotTanganData[] slotTangan = new SlotTanganData[JumlahSlotTangan];
    [SerializeField] private int indexSlotAktif = 0;

    [Header("Interaksi Ambil / Jatuhkan Item")]
    [SerializeField] private float jarakInteraksiAmbil = 5.5f;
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

    public event Action OnHotbarChanged;
    public event Action<int> OnSlotSelected;

    private Camera _mainCamera;
    private ProceduralFPPViewmodel _viewmodel;
    private PlayerStats _playerStats;
    private TerrainFirebreakSystem _firebreakSystem;

    private PickupableItem _targetPickupTerdeteksi;
    private PeatFire _targetGambutTerdeteksi;
    private ParticleSystem _partikelBusaApar;
    private ParticleSystem _partikelSiramEmber;
    private ParticleSystem _partikelAnginJaring;
    private Material _materialPartikelUmum;

    private readonly HashSet<FlammableTree> _bufferPohonTerkena = new HashSet<FlammableTree>();
    private readonly HashSet<PeatFire> _bufferGambutTerkena = new HashSet<PeatFire>();
    private float _waktuPeringatanGambutSemprotTerakhir = -999f;

    private bool _sedangMenyemprot;
    private bool _sedangMengayunTool;
    private bool _efekAyunanSudahDipicu;
    private float _progresAyunan;
    private float _durasiAyunanAktif = 0.42f;
    private JenisItemTangan _jenisAyunanAktif = JenisItemTangan.Kosong;
    private int _frameTerakhirSiapkanTools = -100;

    public int IndexSlotAktif => indexSlotAktif;
    public PickupableItem TargetPickupSaatIni => _targetPickupTerdeteksi;
    public PeatFire TargetGambutSaatIni => _targetGambutTerdeteksi;
    public bool SedangMenyemprotApar => _sedangMenyemprot;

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

    private void Awake()
    {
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

        if (!GameMenuController.IsGameplayActive)
        {
            if (_sedangMenyemprot) HentikanSemprotanApar();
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
        _sedangMengayunTool = false;
        ResetPoseToolAktif();
    }

    /// <summary>
    /// Memastikan Slot 1 = APAR, Slot 2 = Cangkul, dan Slot 3 = Jaring lengkap dengan model 3D-nya
    /// terpasang rapi di genggaman tangan pemain (WeaponMount).
    /// </summary>
    [ContextMenu("Pasang Tools Utama (APAR, Cangkul, Jaring)")]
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

        // Slot 4: Biarkan kosong jika sebelumnya bukan pickup aktif
        if (slotTangan[3].sumberPickup == null)
        {
            slotTangan[3].Kosongkan();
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
            return false;

        Transform mount = AmbilMountTangan();
        pickup.SetStatusDipegang(true, mount);

        SlotTanganData slot = slotTangan[targetIndex];
        slot.namaItem = string.IsNullOrWhiteSpace(pickup.namaItem) ? pickup.gameObject.name : pickup.namaItem;
        slot.jenisItem = pickup.jenisItem == JenisItemTangan.Kosong ? JenisItemTangan.AlatUmum : pickup.jenisItem;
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
        return true;
    }

    public bool JatuhkanItemSlotAktif()
    {
        SlotTanganData slot = SlotAktif;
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

    private static bool TekanAngkaSlot(int nomor1Sampai4)
    {
        KeyCode alpha = KeyCode.Alpha0 + nomor1Sampai4;
        KeyCode keypad = KeyCode.Keypad0 + nomor1Sampai4;
        if (Input.GetKeyDown(alpha) || Input.GetKeyDown(keypad))
            return true;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            switch (nomor1Sampai4)
            {
                case 1: return Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame;
                case 2: return Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame;
                case 3: return Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame;
                case 4: return Keyboard.current.digit4Key.wasPressedThisFrame || Keyboard.current.numpad4Key.wasPressedThisFrame;
            }
        }
#endif
        return false;
    }

    private void DeteksiItemPickupDiDepan()
    {
        _targetPickupTerdeteksi = null;
        _targetGambutTerdeteksi = null;
        if (_mainCamera == null) return;

        Ray ray = new Ray(_mainCamera.transform.position, _mainCamera.transform.forward);
        float jarakCek = Mathf.Max(jarakInteraksiAmbil, jangkauanCangkul + 1.2f);
        RaycastHit[] semuaHit = Physics.SphereCastAll(ray, 0.35f, jarakCek, layerRaycastAmbil, QueryTriggerInteraction.Collide);
        float jarakTerdekatPickup = float.MaxValue;
        float jarakTerdekatGambut = float.MaxValue;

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
            }

            PeatFire gambut = col.GetComponentInParent<PeatFire>();
            if (gambut != null && !gambut.IsPadam && d < jarakTerdekatGambut)
            {
                jarakTerdekatGambut = d;
                _targetGambutTerdeteksi = gambut;
            }
        }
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

        if (tekanAmbil && _targetPickupTerdeteksi != null)
        {
            TambahItemKeSlotKosong(_targetPickupTerdeteksi);
            _targetPickupTerdeteksi = null;
        }
        else if (tekanJatuh)
        {
            JatuhkanItemSlotAktif();
        }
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
            return;
        }

        bool tahanKlikKiri = Input.GetMouseButton(0);
        bool klikKiriSekali = Input.GetMouseButtonDown(0);

#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            if (!tahanKlikKiri) tahanKlikKiri = Mouse.current.leftButton.isPressed;
            if (!klikKiriSekali) klikKiriSekali = Mouse.current.leftButton.wasPressedThisFrame;
        }
#endif

        SlotTanganData slot = SlotAktif;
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
                if (klikKiriSekali && adaAir && !_sedangMengayunTool)
                {
                    MulaiAyunanTool(JenisItemTangan.EmberAir, 0.44f);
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
                        if (slot.jenisItem == JenisItemTangan.Medkit)
                        {
                            _playerStats.PulihkanHealth(40f);
                            GameAudioManager.Instance?.MainkanPakaiItem(JenisItemTangan.Medkit);
                            KurangiAtauHabiskanItemKonsumabel(slot, 50f);
                        }
                        else if (slot.jenisItem == JenisItemTangan.TabungOksigen)
                        {
                            _playerStats.PulihkanOksigen(60f);
                            _playerStats.PulihkanSprint(35f);
                            GameAudioManager.Instance?.MainkanPakaiItem(JenisItemTangan.TabungOksigen);
                            KurangiAtauHabiskanItemKonsumabel(slot, 50f);
                        }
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

        if (!_sedangMengayunTool)
        {
            tr.localPosition = Vector3.Lerp(tr.localPosition, slot.posLokalDasar, 1f - Mathf.Exp(-16f * dt));
            tr.localRotation = Quaternion.Slerp(tr.localRotation, slot.rotLokalDasar, 1f - Mathf.Exp(-16f * dt));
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
            // Jaring dapat langsung menangkap objek item yang terjangkau ke slot kosong
            PickupableItem item = kena[i].GetComponentInParent<PickupableItem>();
            if (item != null && !item.SedangDipegang)
            {
                if (TambahItemKeSlotKosong(item))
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
            OnHotbarChanged?.Invoke();
        }

        Vector3 asal = _mainCamera.transform.position;
        Vector3 arah = _mainCamera.transform.forward;
        _bufferPohonTerkena.Clear();
        _bufferGambutTerkena.Clear();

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

    private void KurangiAtauHabiskanItemKonsumabel(SlotTanganData slot, float jumlahPakai)
    {
        if (slot.gunakanMuatan)
        {
            slot.muatan = Mathf.Max(0f, slot.muatan - jumlahPakai);
            if (slot.muatan <= 0.01f && slot.objekVisual == null)
            {
                slot.Kosongkan();
            }
        }
        OnHotbarChanged?.Invoke();
    }

    private void IsiUlangBusaCadangan(float dt)
    {
        if (_sedangMenyemprot || isiUlangOtomatisBusaPerDetik <= 0f) return;

        for (int i = 0; i < JumlahSlotTangan; i++)
        {
            SlotTanganData s = slotTangan[i];
            if (s == null || !s.gunakanMuatan || s.muatan >= s.muatanMaks) continue;

            if (s.jenisItem == JenisItemTangan.AparPemadam)
            {
                s.muatan = Mathf.Min(s.muatanMaks, s.muatan + isiUlangOtomatisBusaPerDetik * dt);
            }
            else if (s.jenisItem == JenisItemTangan.EmberAir)
            {
                // Isi ulang air cepat saat di dekat sungai, atau perlahan dari cadangan posko
                float lajuIsiAir = WaterHazard.SedangTerkenaBahayaAir ? 45f : (isiUlangOtomatisBusaPerDetik * 1.4f);
                s.muatan = Mathf.Min(s.muatanMaks, s.muatan + lajuIsiAir * dt);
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

        if (slot.gunakanMuatan && konsumsiBusaPerDetik > 0f)
        {
            slot.muatan = Mathf.Max(0f, slot.muatan - konsumsiBusaPerDetik * dt);
        }

        Vector3 asal = _mainCamera.transform.position;
        Vector3 arah = _mainCamera.transform.forward;
        bool mengenaiApiAktif = false;
        _bufferPohonTerkena.Clear();
        _bufferGambutTerkena.Clear();

        RaycastHit[] hits = Physics.SphereCastAll(asal, radiusSemprotApar, arah, jarakSemprotApar, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;

            FlammableTree pohon = col.GetComponentInParent<FlammableTree>();
            if (pohon != null && pohon.IsTerbakar && _bufferPohonTerkena.Add(pohon))
            {
                mengenaiApiAktif = true;
                pohon.Padamkan(kekuatanPadamAparPerDetik * dt, alatAktif);
            }

            PeatFire gambut = col.GetComponentInParent<PeatFire>();
            if (gambut != null && !gambut.IsPadam && _bufferGambutTerkena.Add(gambut))
            {
                if (gambut.sudahDigali)
                {
                    mengenaiApiAktif = true;
                    gambut.PadamkanGambut(kekuatanPadamAparPerDetik * dt, alatAktif);
                }
                else if (klikAwalFrameIni || (Time.time - _waktuPeringatanGambutSemprotTerakhir >= 0.9f))
                {
                    _waktuPeringatanGambutSemprotTerakhir = Time.time;
                    gambut.PadamkanGambut(kekuatanPadamAparPerDetik * dt, alatAktif);
                }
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
