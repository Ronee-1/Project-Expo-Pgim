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
    [SerializeField] private float jangkauanCangkul = 4.6f;
    [SerializeField] private float jangkauanJaring = 4.8f;

    public event Action OnHotbarChanged;
    public event Action<int> OnSlotSelected;

    private Camera _mainCamera;
    private ProceduralFPPViewmodel _viewmodel;
    private PlayerStats _playerStats;

    private PickupableItem _targetPickupTerdeteksi;
    private ParticleSystem _partikelBusaApar;
    private ParticleSystem _partikelTanahCangkul;
    private ParticleSystem _partikelAnginJaring;
    private Material _materialPartikelUmum;
    private Material _materialTanahGalian;
    private readonly List<GameObject> _bekasGalianList = new List<GameObject>();

    private bool _sedangMenyemprot;
    private bool _sedangMengayunTool;
    private bool _efekAyunanSudahDipicu;
    private float _progresAyunan;
    private float _durasiAyunanAktif = 0.42f;
    private JenisItemTangan _jenisAyunanAktif = JenisItemTangan.Kosong;
    private int _frameTerakhirSiapkanTools = -100;

    public int IndexSlotAktif => indexSlotAktif;
    public PickupableItem TargetPickupSaatIni => _targetPickupTerdeteksi;
    public bool SedangMenyemprotApar => _sedangMenyemprot;

    private void Awake()
    {
        if (Instance == null || Instance == this)
        {
            Instance = this;
        }

        PastikanUkuranArraySlot();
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
        if (_materialTanahGalian != null) Destroy(_materialTanahGalian);

        BersihkanBekasGalian();
    }

    private void Update()
    {
        ResolveReferences();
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

        BersihkanBekasGalian();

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
            if (Physics.Raycast(posisiJatuh + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 10f))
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
        if (_mainCamera == null) return;

        Ray ray = new Ray(_mainCamera.transform.position, _mainCamera.transform.forward);
        if (Physics.SphereCast(ray, 0.35f, out RaycastHit hit, jarakInteraksiAmbil, layerRaycastAmbil, QueryTriggerInteraction.Collide))
        {
            PickupableItem item = hit.collider.GetComponentInParent<PickupableItem>();
            if (item != null && !item.SedangDipegang)
            {
                _targetPickupTerdeteksi = item;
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
        if (!GameMenuController.BolehGunakanAlatTangan)
        {
            HentikanSemprotanApar();
            return;
        }

        SlotTanganData slot = SlotAktif;
        if (slot == null || slot.IsKosong)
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

        switch (slot.jenisItem)
        {
            case JenisItemTangan.AparPemadam:
            {
                bool adaBusa = !slot.gunakanMuatan || slot.muatan > 0.2f;
                if (tahanKlikKiri && adaBusa)
                {
                    MulaiAtauLanjutkanSemprotApar(slot, dt);
                }
                else
                {
                    HentikanSemprotanApar();
                }
                break;
            }

            case JenisItemTangan.Cangkul:
            {
                HentikanSemprotanApar();
                if (klikKiriSekali && !_sedangMengayunTool)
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
                if (klikKiriSekali && _playerStats != null)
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

        if (_progresAyunan >= 1f)
        {
            _sedangMengayunTool = false;
            ResetPoseToolAktif();
        }
    }

    private void EksekusiEfekCangkul()
    {
        if (_mainCamera == null) return;

        Vector3 asal = _mainCamera.transform.position;
        Vector3 arah = _mainCamera.transform.forward;
        bool kenaTanahAtauPohon = false;

        // 1. Jika mencangkul ke tanah/terrain di depan pemain, munculkan partikel tanah & gundukan sekat bakar
        if (Physics.Raycast(asal, arah, out RaycastHit hit, jangkauanCangkul, ~0, QueryTriggerInteraction.Ignore))
        {
            kenaTanahAtauPohon = true;
            MainkanPartikelTanah(hit.point, hit.normal);

            if (hit.collider is TerrainCollider || hit.collider.gameObject.name == "Ground")
            {
                BuatGalianSekatBakar(hit.point, hit.normal);
            }
        }
        else
        {
            // Cangkul tanah tepat di depan kaki pemain bila kamera agak mendatar
            Vector3 titikDepan = transform.position + transform.forward * 2.1f + Vector3.up * 1.5f;
            if (Physics.Raycast(titikDepan, Vector3.down, out RaycastHit groundHit, 5f, ~0, QueryTriggerInteraction.Ignore))
            {
                kenaTanahAtauPohon = true;
                MainkanPartikelTanah(groundHit.point, groundHit.normal);
                if (groundHit.collider is TerrainCollider || groundHit.collider.gameObject.name == "Ground")
                {
                    BuatGalianSekatBakar(groundHit.point, groundHit.normal);
                }
            }
        }

        // 2. Mencangkul sekat bakar di sekitar pohon: meredam bara api & mencegah pohon menyala kembali
        Collider[] sekitar = Physics.OverlapSphere(transform.position + transform.forward * 2.2f, 3.2f);
        for (int i = 0; i < sekitar.Length; i++)
        {
            FlammableTree pohon = sekitar[i].GetComponentInParent<FlammableTree>();
            if (pohon != null)
            {
                kenaTanahAtauPohon = true;
                pohon.bisaDinyalakanUlang = false;
                if (pohon.IsTerbakar)
                {
                    pohon.Padamkan(28f);
                }
            }
        }

        if (kenaTanahAtauPohon)
        {
            GameAudioManager.Instance?.MainkanHantamanCangkul();
        }
    }

    private void EksekusiEfekJaring()
    {
        if (_mainCamera == null) return;

        MainkanPartikelSapuanJaring();
        GameAudioManager.Instance?.MainkanSapuanJaring();

        Vector3 pusatSapuan = _mainCamera.transform.position + _mainCamera.transform.forward * 2.4f;
        Collider[] kena = Physics.OverlapSphere(pusatSapuan, jangkauanJaring * 0.55f, ~0, QueryTriggerInteraction.Collide);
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

            // Sapuan jaring juga membantu memadamkan sedikit bara api kecil
            FlammableTree pohon = kena[i].GetComponentInParent<FlammableTree>();
            if (pohon != null && pohon.IsTerbakar)
            {
                pohon.Padamkan(12f);
            }
        }
    }

    private void BuatGalianSekatBakar(Vector3 posisi, Vector3 normalTanah)
    {
        // Batasi jumlah objek galian agar performa tetap ringan
        if (_bekasGalianList.Count >= 24)
        {
            GameObject terlama = _bekasGalianList[0];
            _bekasGalianList.RemoveAt(0);
            if (terlama != null) Destroy(terlama);
        }

        if (_materialTanahGalian == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            _materialTanahGalian = new Material(sh) { name = "Mat_TanahSekatBakar" };
            Color cTanah = new Color(0.28f, 0.19f, 0.11f, 1f);
            if (_materialTanahGalian.HasProperty("_BaseColor")) _materialTanahGalian.SetColor("_BaseColor", cTanah);
            if (_materialTanahGalian.HasProperty("_Color")) _materialTanahGalian.SetColor("_Color", cTanah);
            if (_materialTanahGalian.HasProperty("_Smoothness")) _materialTanahGalian.SetFloat("_Smoothness", 0.05f);
        }

        GameObject gundukan = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        gundukan.name = "Galian_SekatBakar";
        Destroy(gundukan.GetComponent<Collider>());
        gundukan.transform.position = posisi + normalTanah * 0.02f;
        gundukan.transform.rotation = Quaternion.FromToRotation(Vector3.up, normalTanah) * Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        gundukan.transform.localScale = new Vector3(1.15f, 0.06f, 0.85f);

        MeshRenderer mr = gundukan.GetComponent<MeshRenderer>();
        mr.sharedMaterial = _materialTanahGalian;
        mr.shadowCastingMode = ShadowCastingMode.Off;

        _bekasGalianList.Add(gundukan);
    }

    private void BersihkanBekasGalian()
    {
        for (int i = 0; i < _bekasGalianList.Count; i++)
        {
            if (_bekasGalianList[i] != null)
            {
                if (Application.isPlaying) Destroy(_bekasGalianList[i]);
                else DestroyImmediate(_bekasGalianList[i]);
            }
        }
        _bekasGalianList.Clear();
    }

    private void MainkanPartikelTanah(Vector3 posisi, Vector3 normal)
    {
        if (_partikelTanahCangkul == null)
        {
            GameObject go = new GameObject("VFX_CangkulTanah");
            go.transform.SetParent(transform, false);
            _partikelTanahCangkul = go.AddComponent<ParticleSystem>();
            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();

            ParticleSystem.MainModule main = _partikelTanahCangkul.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            main.gravityModifier = 1.15f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.36f, 0.24f, 0.14f, 0.95f),
                new Color(0.24f, 0.16f, 0.09f, 0.95f)
            );

            ParticleSystem.EmissionModule em = _partikelTanahCangkul.emission;
            em.enabled = false;

            ParticleSystem.ShapeModule sh = _partikelTanahCangkul.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 32f;
            sh.radius = 0.2f;

            psr.sharedMaterial = AmbilMaterialPartikelPutih();
            psr.shadowCastingMode = ShadowCastingMode.Off;
        }

        _partikelTanahCangkul.transform.position = posisi + normal * 0.08f;
        _partikelTanahCangkul.transform.rotation = Quaternion.LookRotation(normal);
        _partikelTanahCangkul.Emit(18);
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
            if (s != null && s.jenisItem == JenisItemTangan.AparPemadam && s.gunakanMuatan && s.muatan < s.muatanMaks)
            {
                s.muatan = Mathf.Min(s.muatanMaks, s.muatan + isiUlangOtomatisBusaPerDetik * dt);
            }
        }
    }

    private void MulaiAtauLanjutkanSemprotApar(SlotTanganData slot, float dt)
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

        RaycastHit[] hits = Physics.SphereCastAll(asal, radiusSemprotApar, arah, jarakSemprotApar, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            FlammableTree pohon = hits[i].collider.GetComponentInParent<FlammableTree>();
            if (pohon != null && pohon.IsTerbakar)
            {
                mengenaiApiAktif = true;
                pohon.Padamkan(kekuatanPadamAparPerDetik * dt);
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
