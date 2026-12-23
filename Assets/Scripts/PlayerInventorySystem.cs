using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Sistem Inventory Pemain (Tas 12 Slot + Integrasi penuh dengan 5 Slot Hotbar):
/// - Buka/tutup kapan saja saat gameplay dengan tombol [I] atau [Tab], tutup dengan [I] / [Tab] / [ESC].
/// - Mendukung penyimpanan item berlebih saat Hotbar penuh, pemindahan Tas <-> Hotbar,
///   tukar posisi antar slot (Swap Mode), pakai item konsumabel (Medkit & Tabung Oksigen),
///   buka Peta, maupun menjatuhkan item kembali ke dunia 3D.
/// </summary>
[DisallowMultipleComponent]
public class PlayerInventorySystem : MonoBehaviour
{
    public static PlayerInventorySystem Instance { get; private set; }

    public const int JumlahSlotTas = 12;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    public static bool IsInventoryOpen => Instance != null && Instance._inventoryTerbuka;

    private readonly PlayerHotbar.SlotTanganData[] _slotTas = new PlayerHotbar.SlotTanganData[JumlahSlotTas];

    private bool _inventoryTerbuka;
    private bool _seleksiDiHotbar;
    private int _indexSeleksi = 0;

    private bool _sedangModeTukar;
    private bool _sumberTukarDiHotbar;
    private int _indexSumberTukar = -1;

    // State Drag & Drop Item antar slot / area Tas & Hotbar
    private bool _sedangDrag;
    private bool _dragDariHotbar;
    private int _dragIndexAsal = -1;
    private bool _hoverDragAktif;
    private bool _hoverDragHotbar;
    private int _hoverDragIndex = -1;
    public bool SedangDrag => _sedangDrag;

    private Canvas _canvas;
    private CanvasGroup _rootGroup;
    private GameObject _panelRoot;
    private RectTransform _panelRootRect;
    private Font _fontUtama;

    private GameObject _dragGhostRoot;
    private RectTransform _dragGhostRect;
    private Image _dragGhostIkon;
    private Text _dragGhostNama;

    private readonly List<Texture2D> _teksturRuntime = new List<Texture2D>(8);
    private readonly List<Sprite> _spriteRuntime = new List<Sprite>(8);
    private Sprite _spriteKotakBulat;
    private Sprite _spriteBorderBulat;

    private class SlotInventoryUI
    {
        public bool diHotbar;
        public int index;
        public Image bgImage;
        public Image borderImage;
        public Image ikonItem;
        public Text teksNomor;
        public Text teksNama;
        public GameObject containerMuatan;
        public RectTransform fillMuatanRect;
        public Image fillMuatanImage;
    }

    private sealed class SlotKlikHandler : MonoBehaviour,
        IPointerClickHandler,
        IPointerEnterHandler,
        IPointerExitHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler,
        IDropHandler
    {
        public PlayerInventorySystem sistem;
        public bool diHotbar;
        public int index;
        private float _waktuKlikTerakhir = -99f;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (sistem == null || sistem.SedangDrag) return;
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                sistem.PindahCepatSlot(diHotbar, index);
                return;
            }

            float sekarang = Time.unscaledTime;
            bool klikGanda = (sekarang - _waktuKlikTerakhir) <= 0.30f;
            _waktuKlikTerakhir = sekarang;

            if (klikGanda)
            {
                sistem.PindahCepatSlot(diHotbar, index);
            }
            else
            {
                sistem.PilihSlotInventory(diHotbar, index);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            GameAudioManager.Instance?.MainkanUiHover();
            if (sistem != null && sistem.SedangDrag)
            {
                sistem.SetHoverTargetDrag(diHotbar, index, true);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (sistem != null && sistem.SedangDrag)
            {
                sistem.SetHoverTargetDrag(diHotbar, index, false);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (sistem == null || eventData.button != PointerEventData.InputButton.Left) return;
            sistem.MulaiDragSlot(diHotbar, index, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (sistem == null || !sistem.SedangDrag) return;
            sistem.PerbaruiPosisiDrag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (sistem == null) return;
            sistem.AkhiriDragSlot();
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (sistem == null || !sistem.SedangDrag) return;
            sistem.TerimaDropPadaSlot(diHotbar, index);
        }
    }

    private sealed class AreaDropHandler : MonoBehaviour, IDropHandler
    {
        public PlayerInventorySystem sistem;
        public bool targetAreaHotbar;

        public void OnDrop(PointerEventData eventData)
        {
            if (sistem == null || !sistem.SedangDrag) return;
            sistem.TerimaDropPadaArea(targetAreaHotbar);
        }
    }

    private readonly SlotInventoryUI[] _uiTas = new SlotInventoryUI[JumlahSlotTas];
    private readonly SlotInventoryUI[] _uiHotbar = new SlotInventoryUI[PlayerHotbar.JumlahSlotTangan];

    // Header & Stats ringkas
    private Text _teksKapasitasTas;
    private Text _teksStatHealth;
    private Text _teksStatOksigen;
    private Text _teksStatSprint;

    // Panel Detail Kanan
    private Image _detailIkon;
    private Text _detailNama;
    private Text _detailKategori;
    private Text _detailDeskripsi;
    private GameObject _detailBarMuatanRoot;
    private RectTransform _detailFillMuatan;
    private Text _detailTeksMuatan;
    private Text _detailTeksStatusTukar;

    private Button _btnPakai;
    private Text _lblBtnPakai;
    private Button _btnPindah;
    private Text _lblBtnPindah;
    private Button _btnTukar;
    private Text _lblBtnTukar;
    private Button _btnJatuhkan;

    public static PlayerInventorySystem PastikanTersedia()
    {
        if (Instance != null) return Instance;

        PlayerInventorySystem ada = FindAnyObjectByType<PlayerInventorySystem>();
        if (ada != null)
        {
            Instance = ada;
            return ada;
        }

        GameObject go = new GameObject("PlayerInventory_Canvas");
        Instance = go.AddComponent<PlayerInventorySystem>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        PastikanArrayTas();
        SiapkanAsetUI();
        BangunAntarmukaInventory();
        SetTampilanInventory(false);
    }

    private void OnEnable()
    {
        if (PlayerHotbar.Instance != null)
        {
            PlayerHotbar.Instance.OnHotbarChanged -= SegarkanUISetelahPerubahan;
            PlayerHotbar.Instance.OnHotbarChanged += SegarkanUISetelahPerubahan;
        }
    }

    private void OnDisable()
    {
        if (PlayerHotbar.Instance != null)
        {
            PlayerHotbar.Instance.OnHotbarChanged -= SegarkanUISetelahPerubahan;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        for (int i = 0; i < _spriteRuntime.Count; i++)
        {
            if (_spriteRuntime[i] != null) Destroy(_spriteRuntime[i]);
        }
        for (int i = 0; i < _teksturRuntime.Count; i++)
        {
            if (_teksturRuntime[i] != null) Destroy(_teksturRuntime[i]);
        }
        _spriteRuntime.Clear();
        _teksturRuntime.Clear();
    }

    private void Update()
    {
        if (!GameMenuController.IsGameplayActive)
        {
            if (_inventoryTerbuka)
            {
                TutupInventory(false);
            }
            return;
        }

        if (BacaInputToggleInventory())
        {
            ToggleInventory();
        }

        if (_inventoryTerbuka)
        {
            PerbaruiHeaderStats();
        }
    }

    public void ResetInventorySesiBaru()
    {
        PastikanArrayTas();
        for (int i = 0; i < JumlahSlotTas; i++)
        {
            PlayerHotbar.SlotTanganData s = _slotTas[i];
            if (s == null) continue;
            if (s.objekVisual != null)
            {
                if (Application.isPlaying) Destroy(s.objekVisual);
                else DestroyImmediate(s.objekVisual);
            }
            s.Kosongkan();
        }

        BatalkanDragAktif();
        _sedangModeTukar = false;
        _indexSumberTukar = -1;
        _seleksiDiHotbar = false;
        _indexSeleksi = 0;

        if (PlayerHotbar.Instance != null)
        {
            PlayerHotbar.Instance.OnHotbarChanged -= SegarkanUISetelahPerubahan;
            PlayerHotbar.Instance.OnHotbarChanged += SegarkanUISetelahPerubahan;
        }

        TutupInventory(false);
        SegarkanSeluruhUI();
    }

    public PlayerHotbar.SlotTanganData AmbilSlotTas(int index)
    {
        PastikanArrayTas();
        if (index < 0 || index >= JumlahSlotTas) return null;
        return _slotTas[index];
    }

    public int CariIndexTasBerdasarkanJenis(JenisItemTangan jenis)
    {
        if (jenis == JenisItemTangan.Kosong) return -1;
        PastikanArrayTas();
        for (int i = 0; i < JumlahSlotTas; i++)
        {
            PlayerHotbar.SlotTanganData s = _slotTas[i];
            if (s != null && !s.IsKosong && s.jenisItem == jenis)
            {
                return i;
            }
        }
        return -1;
    }

    public int HitungItemDiTas()
    {
        PastikanArrayTas();
        int count = 0;
        for (int i = 0; i < JumlahSlotTas; i++)
        {
            if (_slotTas[i] != null && !_slotTas[i].IsKosong) count++;
        }
        return count;
    }

    public bool TambahItemKeTas(PickupableItem pickup)
    {
        if (pickup == null) return false;
        PastikanArrayTas();

        int targetIdx = -1;
        for (int i = 0; i < JumlahSlotTas; i++)
        {
            if (_slotTas[i].IsKosong)
            {
                targetIdx = i;
                break;
            }
        }
        if (targetIdx < 0) return false;

        Transform mount = PlayerHotbar.Instance != null ? PlayerHotbar.Instance.AmbilMountTanganPublik() : null;
        pickup.SetStatusDipegang(true, mount);
        pickup.gameObject.SetActive(false);

        JenisItemTangan jenisMasuk = pickup.jenisItem == JenisItemTangan.Kosong
            ? JenisItemTangan.AlatUmum
            : pickup.jenisItem;

        PlayerHotbar.SlotTanganData slot = _slotTas[targetIdx];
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

        SegarkanSeluruhUI();
        return true;
    }

    public void SegarkanUISetelahPerubahan()
    {
        if (_inventoryTerbuka)
        {
            SegarkanSeluruhUI();
        }
    }

    public void ToggleInventory()
    {
        if (_inventoryTerbuka)
        {
            TutupInventory(true);
        }
        else
        {
            BukaInventory(true);
        }
    }

    public void BukaInventory(bool mainkanSuara = true)
    {
        if (!GameMenuController.IsGameplayActive) return;

        WorldMapSystem.Instance?.TutupPetaJikaTerbuka(false);
        PlayerHotbar.Instance?.HentikanAksiSaatMenuTerbuka();

        _inventoryTerbuka = true;
        _sedangModeTukar = false;
        _indexSumberTukar = -1;

        SetTampilanInventory(true);
        SegarkanSeluruhUI();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (mainkanSuara)
        {
            GameAudioManager.Instance?.MainkanTogglePause(true);
        }
    }

    public void TutupInventory(bool mainkanSuara = true)
    {
        bool sebelumnyaTerbuka = _inventoryTerbuka;
        BatalkanDragAktif();
        _inventoryTerbuka = false;
        _sedangModeTukar = false;
        _indexSumberTukar = -1;

        SetTampilanInventory(false);

        if (GameMenuController.IsGameplayActive)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            GameMenuController.Instance?.BlokirKlikAlatSementara(0.20f);
        }

        if (sebelumnyaTerbuka && mainkanSuara)
        {
            GameAudioManager.Instance?.MainkanTogglePause(false);
        }
    }

    // =========================================================================
    // AKSI SLOT: PILIH, TUKAR, PINDAH CEPAT, PAKAI, JATUHKAN
    // =========================================================================

    private void PilihSlotInventory(bool diHotbar, int index)
    {
        if (_sedangModeTukar)
        {
            if (!(_sumberTukarDiHotbar == diHotbar && _indexSumberTukar == index))
            {
                TukarDuaSlot(_sumberTukarDiHotbar, _indexSumberTukar, diHotbar, index);
            }
            _sedangModeTukar = false;
            _indexSumberTukar = -1;
            _seleksiDiHotbar = diHotbar;
            _indexSeleksi = index;
            SegarkanSeluruhUI();
            return;
        }

        _seleksiDiHotbar = diHotbar;
        _indexSeleksi = index;
        GameAudioManager.Instance?.MainkanUiKlik(false);
        SegarkanSeluruhUI();
    }

    public void TukarDuaSlot(bool sumberHotbar, int idxSumber, bool tujuanHotbar, int idxTujuan)
    {
        PlayerHotbar.SlotTanganData sA = AmbilDataSlotUmum(sumberHotbar, idxSumber);
        PlayerHotbar.SlotTanganData sB = AmbilDataSlotUmum(tujuanHotbar, idxTujuan);
        if (sA == null || sB == null || sA == sB) return;

        SalinDataSlot(sA, out PlayerHotbar.SlotTanganData temp);
        SalinIsiSlot(sB, sA);
        SalinIsiSlot(temp, sB);

        // Pastikan visual item yang berada di dalam Tas tetap tersembunyi
        if (!sumberHotbar && sA.objekVisual != null) sA.objekVisual.SetActive(false);
        if (!tujuanHotbar && sB.objekVisual != null) sB.objekVisual.SetActive(false);

        PlayerHotbar.Instance?.SinkronisasiSetelahPerubahanInventory();
        GameAudioManager.Instance?.MainkanGantiSlot();
        SegarkanSeluruhUI();
    }

    public void PindahCepatSlot(bool dariHotbar, int index)
    {
        PlayerHotbar hotbar = PlayerHotbar.Instance;
        if (hotbar == null) return;

        PlayerHotbar.SlotTanganData asal = AmbilDataSlotUmum(dariHotbar, index);
        if (asal == null || asal.IsKosong) return;

        _sedangModeTukar = false;
        _indexSumberTukar = -1;

        if (dariHotbar)
        {
            for (int i = 0; i < JumlahSlotTas; i++)
            {
                if (_slotTas[i].IsKosong)
                {
                    TukarDuaSlot(true, index, false, i);
                    _seleksiDiHotbar = false;
                    _indexSeleksi = i;
                    SegarkanSeluruhUI();
                    return;
                }
            }
            PlayerHUD.Instance?.TampilkanNotifikasiCollectible(
                "TAS INVENTORY PENUH!",
                "Kosongkan salah satu slot tas terlebih dahulu",
                new Color(1.0f, 0.55f, 0.25f, 1f),
                2.0f
            );
        }
        else
        {
            for (int i = 0; i < PlayerHotbar.JumlahSlotTangan; i++)
            {
                PlayerHotbar.SlotTanganData sh = hotbar.AmbilSlot(i);
                if (sh != null && sh.IsKosong)
                {
                    TukarDuaSlot(false, index, true, i);
                    _seleksiDiHotbar = true;
                    _indexSeleksi = i;
                    SegarkanSeluruhUI();
                    return;
                }
            }

            int aktif = hotbar.IndexSlotAktif;
            TukarDuaSlot(false, index, true, aktif);
            _seleksiDiHotbar = true;
            _indexSeleksi = aktif;
            SegarkanSeluruhUI();
        }
    }

    private void PakaiItemTerpilih()
    {
        PlayerHotbar.SlotTanganData slot = AmbilDataSlotUmum(_seleksiDiHotbar, _indexSeleksi);
        if (slot == null || slot.IsKosong) return;

        PlayerHotbar hotbar = PlayerHotbar.Instance;
        if (slot.jenisItem == JenisItemTangan.Medkit || slot.jenisItem == JenisItemTangan.TabungOksigen)
        {
            if (hotbar != null && hotbar.GunakanItemKonsumabelPadaSlot(slot))
            {
                SegarkanSeluruhUI();
            }
            return;
        }

        if (slot.jenisItem == JenisItemTangan.Peta)
        {
            TutupInventory(false);
            WorldMapSystem.PastikanTersedia().TogglePetaDariItemTangan();
            return;
        }

        // Untuk peralatan (APAR, Ember Air, Cangkul, Jaring), pindahkan ke Hotbar jika masih di Tas lalu pegang
        if (!_seleksiDiHotbar && hotbar != null)
        {
            int targetHotbar = -1;
            for (int i = 0; i < PlayerHotbar.JumlahSlotTangan; i++)
            {
                PlayerHotbar.SlotTanganData sh = hotbar.AmbilSlot(i);
                if (sh != null && sh.IsKosong)
                {
                    targetHotbar = i;
                    break;
                }
            }
            if (targetHotbar < 0) targetHotbar = hotbar.IndexSlotAktif;

            TukarDuaSlot(false, _indexSeleksi, true, targetHotbar);
            hotbar.PilihSlot(targetHotbar);
        }
        else if (_seleksiDiHotbar && hotbar != null)
        {
            hotbar.PilihSlot(_indexSeleksi);
        }

        TutupInventory(true);
    }

    private void ToggleModeTukarDariTombol()
    {
        PlayerHotbar.SlotTanganData slot = AmbilDataSlotUmum(_seleksiDiHotbar, _indexSeleksi);
        if (slot == null || slot.IsKosong) return;

        if (_sedangModeTukar && _sumberTukarDiHotbar == _seleksiDiHotbar && _indexSumberTukar == _indexSeleksi)
        {
            _sedangModeTukar = false;
            _indexSumberTukar = -1;
        }
        else
        {
            _sedangModeTukar = true;
            _sumberTukarDiHotbar = _seleksiDiHotbar;
            _indexSumberTukar = _indexSeleksi;
        }

        GameAudioManager.Instance?.MainkanUiKlik(false);
        SegarkanSeluruhUI();
    }

    private void JatuhkanItemTerpilih()
    {
        PlayerHotbar.SlotTanganData slot = AmbilDataSlotUmum(_seleksiDiHotbar, _indexSeleksi);
        if (slot == null || slot.IsKosong || slot.toolBawaanPermanen) return;

        if (PlayerHotbar.Instance != null && PlayerHotbar.Instance.JatuhkanDataSlotKeDunia(slot))
        {
            _sedangModeTukar = false;
            _indexSumberTukar = -1;
            SegarkanSeluruhUI();
        }
    }

    // =========================================================================
    // DRAG & DROP ITEM ANTAR SLOT DAN AREA TAS / HOTBAR
    // =========================================================================

    private void MulaiDragSlot(bool dariHotbar, int index, PointerEventData eventData)
    {
        PlayerHotbar.SlotTanganData data = AmbilDataSlotUmum(dariHotbar, index);
        if (data == null || data.IsKosong) return;

        _sedangModeTukar = false;
        _indexSumberTukar = -1;
        _sedangDrag = true;
        _dragDariHotbar = dariHotbar;
        _dragIndexAsal = index;
        _hoverDragAktif = false;
        _hoverDragIndex = -1;
        _seleksiDiHotbar = dariHotbar;
        _indexSeleksi = index;

        if (_dragGhostRoot != null)
        {
            _dragGhostRoot.SetActive(true);
            _dragGhostRoot.transform.SetAsLastSibling();
            if (_dragGhostIkon != null)
            {
                _dragGhostIkon.sprite = data.ikonKustom != null
                    ? data.ikonKustom
                    : (PlayerHUD.Instance != null ? PlayerHUD.Instance.AmbilSpriteIkonItem(data.jenisItem) : null);
                _dragGhostIkon.color = data.warnaIkon.a > 0.05f ? data.warnaIkon : Color.white;
            }
            if (_dragGhostNama != null)
            {
                _dragGhostNama.text = PotongTeks(data.namaItem, 10);
            }
        }

        PerbaruiPosisiDrag(eventData);
        GameAudioManager.Instance?.MainkanUiKlik(false);
        SegarkanSeluruhUI();
    }

    private void PerbaruiPosisiDrag(PointerEventData eventData)
    {
        if (!_sedangDrag || _dragGhostRect == null || _panelRootRect == null || eventData == null)
            return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _panelRootRect,
            eventData.position,
            eventData.pressEventCamera,
            out Vector2 localPos))
        {
            _dragGhostRect.anchoredPosition = localPos;
        }
    }

    private void SetHoverTargetDrag(bool diHotbar, int index, bool masuk)
    {
        if (!_sedangDrag) return;
        if (masuk)
        {
            _hoverDragAktif = true;
            _hoverDragHotbar = diHotbar;
            _hoverDragIndex = index;
        }
        else if (_hoverDragAktif && _hoverDragHotbar == diHotbar && _hoverDragIndex == index)
        {
            _hoverDragAktif = false;
            _hoverDragIndex = -1;
        }
        SegarkanSeluruhUI();
    }

    private void TerimaDropPadaSlot(bool tujuanHotbar, int idxTujuan)
    {
        if (!_sedangDrag) return;
        bool sumberHotbar = _dragDariHotbar;
        int idxSumber = _dragIndexAsal;

        BatalkanDragAktif();

        if (!(sumberHotbar == tujuanHotbar && idxSumber == idxTujuan))
        {
            TukarDuaSlot(sumberHotbar, idxSumber, tujuanHotbar, idxTujuan);
            _seleksiDiHotbar = tujuanHotbar;
            _indexSeleksi = idxTujuan;
        }
        SegarkanSeluruhUI();
    }

    private void TerimaDropPadaArea(bool targetAreaHotbar)
    {
        if (!_sedangDrag) return;
        bool sumberHotbar = _dragDariHotbar;
        int idxSumber = _dragIndexAsal;

        BatalkanDragAktif();

        if (sumberHotbar != targetAreaHotbar)
        {
            PindahCepatSlot(sumberHotbar, idxSumber);
        }
        SegarkanSeluruhUI();
    }

    private void AkhiriDragSlot()
    {
        if (!_sedangDrag) return;
        BatalkanDragAktif();
        SegarkanSeluruhUI();
    }

    private void BatalkanDragAktif()
    {
        _sedangDrag = false;
        _dragIndexAsal = -1;
        _hoverDragAktif = false;
        _hoverDragIndex = -1;
        if (_dragGhostRoot != null)
        {
            _dragGhostRoot.SetActive(false);
        }
    }

    // =========================================================================
    // PEMBANGUNAN UI INVENTORY (PROSEDURAL uGUI)
    // =========================================================================

    private void BangunAntarmukaInventory()
    {
        if (FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
        {
            GameObject esObj = new GameObject("Global_EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }

        _canvas = GetComponent<Canvas>();
        if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 150;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        _rootGroup = GetComponent<CanvasGroup>();
        if (_rootGroup == null) _rootGroup = gameObject.AddComponent<CanvasGroup>();

        _panelRoot = BuatUIObject("Panel_RootInventory", transform);
        _panelRootRect = _panelRoot.GetComponent<RectTransform>();
        SetStretchPenuh(_panelRootRect);

        // Latar gelap transparan
        Image backdrop = _panelRoot.AddComponent<Image>();
        backdrop.color = new Color(0.02f, 0.04f, 0.07f, 0.72f);
        backdrop.raycastTarget = true;

        // Kartu utama Inventory
        GameObject card = BuatUIObject("Card_InventoryUtama", _panelRoot.transform);
        RectTransform rtCard = card.GetComponent<RectTransform>();
        rtCard.anchorMin = new Vector2(0.5f, 0.5f);
        rtCard.anchorMax = new Vector2(0.5f, 0.5f);
        rtCard.sizeDelta = new Vector2(1060f, 650f);

        Image cardBg = card.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanUtama(cardBg, 0.98f);

        GameObject borderObj = BuatUIObject("CardBorder", card.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        Image borderImg = borderObj.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(borderImg, new Color(0.96f, 0.76f, 0.36f, 0.80f));
        borderImg.raycastTarget = false;

        // Header
        Text judul = BuatTeks(card.transform, "JudulInventory", "INVENTORY PEMAIN", 26, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
        RectTransform rtJudul = judul.GetComponent<RectTransform>();
        rtJudul.anchorMin = new Vector2(0f, 1f);
        rtJudul.anchorMax = new Vector2(0f, 1f);
        rtJudul.pivot = new Vector2(0f, 1f);
        rtJudul.anchoredPosition = new Vector2(30f, -20f);
        rtJudul.sizeDelta = new Vector2(320f, 36f);

        _teksKapasitasTas = BuatTeks(card.transform, "KapasitasTas", "Tas: 0 / 12", 14, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.98f, 0.80f, 0.30f, 0.96f));
        RectTransform rtKap = _teksKapasitasTas.GetComponent<RectTransform>();
        rtKap.anchorMin = new Vector2(0f, 1f);
        rtKap.anchorMax = new Vector2(0f, 1f);
        rtKap.pivot = new Vector2(0f, 1f);
        rtKap.anchoredPosition = new Vector2(30f, -56f);
        rtKap.sizeDelta = new Vector2(260f, 22f);

        // Ringkasan Stats di Header Tengah-Kanan
        _teksStatHealth = BuatBadgeStatHeader(card.transform, "StatHealth", new Vector2(360f, -26f), new Color(0.94f, 0.30f, 0.30f, 1f), "HP 100%");
        _teksStatOksigen = BuatBadgeStatHeader(card.transform, "StatOksigen", new Vector2(510f, -26f), new Color(0.24f, 0.76f, 0.98f, 1f), "O2 100%");
        _teksStatSprint = BuatBadgeStatHeader(card.transform, "StatSprint", new Vector2(660f, -26f), new Color(0.96f, 0.68f, 0.20f, 1f), "SP 100%");

        // Tombol Tutup [ESC]
        BuatTombolAksi(
            card.transform,
            "Btn_TutupInventory",
            "TUTUP [ESC]",
            new Vector2(936f, -44f),
            new Vector2(180f, 40f),
            WoodUiTheme.WarnaTombolBahaya,
            () => TutupInventory(true)
        );

        // Garis pemisah header
        GameObject garisHeader = BuatUIObject("GarisHeader", card.transform);
        RectTransform rtGaris = garisHeader.GetComponent<RectTransform>();
        rtGaris.anchorMin = new Vector2(0f, 1f);
        rtGaris.anchorMax = new Vector2(1f, 1f);
        rtGaris.offsetMin = new Vector2(28f, -88f);
        rtGaris.offsetMax = new Vector2(-28f, -86f);
        Image imgGaris = garisHeader.AddComponent<Image>();
        imgGaris.color = new Color(1f, 1f, 1f, 0.10f);
        imgGaris.raycastTarget = false;

        // Kolom Kiri: Tas (12 Slot 4x3) + Hotbar (5 Slot)
        Text lblTas = BuatTeks(card.transform, "LabelTas", "TAS PENYIMPANAN (12 SLOT)  •  Drag & Drop item ke Tas / Hotbar", 13, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.80f, 0.87f, 0.95f, 0.92f));
        RectTransform rtLblTas = lblTas.GetComponent<RectTransform>();
        rtLblTas.anchorMin = new Vector2(0f, 1f);
        rtLblTas.anchorMax = new Vector2(0f, 1f);
        rtLblTas.pivot = new Vector2(0f, 1f);
        rtLblTas.anchoredPosition = new Vector2(30f, -100f);
        rtLblTas.sizeDelta = new Vector2(620f, 24f);

        // Area Drop Zone Tas (ditempatkan di belakang slot agar drop di sela-sela grid tetap masuk ke Tas)
        BuatAreaDropZone(card.transform, "DropZone_TasInventory", new Vector2(22f, -124f), new Vector2(510f, 380f), false);

        const float ukSlot = 112f;
        const float jarakSlot = 14f;
        for (int i = 0; i < JumlahSlotTas; i++)
        {
            int col = i % 4;
            int row = i / 4;
            float x = 30f + col * (ukSlot + jarakSlot);
            float y = -132f - row * (ukSlot + jarakSlot);
            _uiTas[i] = BuatSatuKotakSlot(card.transform, false, i, new Vector2(x, y), ukSlot);
        }

        Text lblHotbar = BuatTeks(card.transform, "LabelHotbar", "HOTBAR AKTIF (5 SLOT TANGAN [1 - 5])", 13, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.98f, 0.82f, 0.34f, 0.95f));
        RectTransform rtLblHb = lblHotbar.GetComponent<RectTransform>();
        rtLblHb.anchorMin = new Vector2(0f, 1f);
        rtLblHb.anchorMax = new Vector2(0f, 1f);
        rtLblHb.pivot = new Vector2(0f, 1f);
        rtLblHb.anchoredPosition = new Vector2(30f, -504f);
        rtLblHb.sizeDelta = new Vector2(560f, 24f);

        // Area Drop Zone Hotbar
        BuatAreaDropZone(card.transform, "DropZone_Hotbar", new Vector2(22f, -526f), new Vector2(520f, 110f), true);

        const float ukSlotHb = 92f;
        const float jarakHb = 11f;
        for (int i = 0; i < PlayerHotbar.JumlahSlotTangan; i++)
        {
            float x = 30f + i * (ukSlotHb + jarakHb);
            _uiHotbar[i] = BuatSatuKotakSlot(card.transform, true, i, new Vector2(x, -534f), ukSlotHb);
        }

        // Kolom Kanan: Panel Detail & Aksi Item
        GameObject detailCard = BuatUIObject("Panel_DetailItem", card.transform);
        RectTransform rtDet = detailCard.GetComponent<RectTransform>();
        rtDet.anchorMin = new Vector2(1f, 1f);
        rtDet.anchorMax = new Vector2(1f, 1f);
        rtDet.pivot = new Vector2(1f, 1f);
        rtDet.anchoredPosition = new Vector2(-30f, -104f);
        rtDet.sizeDelta = new Vector2(468f, 520f);

        Image detBg = detailCard.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanGelap(detBg, 0.95f);

        GameObject detBorder = BuatUIObject("DetailBorder", detailCard.transform);
        SetStretchPenuh(detBorder.GetComponent<RectTransform>());
        Image detBorderImg = detBorder.AddComponent<Image>();
        WoodUiTheme.TerapkanBingkaiKayu(detBorderImg, new Color(0.84f, 0.64f, 0.34f, 0.62f));
        detBorderImg.raycastTarget = false;

        // Kotak Ikon Besar
        GameObject boxIkon = BuatUIObject("BoxIkonDetail", detailCard.transform);
        RectTransform rtBox = boxIkon.GetComponent<RectTransform>();
        rtBox.anchorMin = new Vector2(0f, 1f);
        rtBox.anchorMax = new Vector2(0f, 1f);
        rtBox.pivot = new Vector2(0f, 1f);
        rtBox.anchoredPosition = new Vector2(22f, -22f);
        rtBox.sizeDelta = new Vector2(88f, 88f);
        Image boxBg = boxIkon.AddComponent<Image>();
        WoodUiTheme.TerapkanPapanUtama(boxBg, 0.96f);

        GameObject ikonDetObj = BuatUIObject("IkonDetail", boxIkon.transform);
        RectTransform rtIkonDet = ikonDetObj.GetComponent<RectTransform>();
        rtIkonDet.anchorMin = new Vector2(0.5f, 0.5f);
        rtIkonDet.anchorMax = new Vector2(0.5f, 0.5f);
        rtIkonDet.sizeDelta = new Vector2(60f, 60f);
        _detailIkon = ikonDetObj.AddComponent<Image>();
        _detailIkon.preserveAspect = true;
        _detailIkon.raycastTarget = false;

        _detailNama = BuatTeks(detailCard.transform, "DetailNama", "Slot Kosong", 21, FontStyle.Bold, TextAnchor.UpperLeft, Color.white);
        RectTransform rtDNama = _detailNama.GetComponent<RectTransform>();
        rtDNama.anchorMin = new Vector2(0f, 1f);
        rtDNama.anchorMax = new Vector2(1f, 1f);
        rtDNama.pivot = new Vector2(0f, 1f);
        rtDNama.offsetMin = new Vector2(124f, -62f);
        rtDNama.offsetMax = new Vector2(-18f, -24f);

        _detailKategori = BuatTeks(detailCard.transform, "DetailKategori", "PILIH SLOT", 12, FontStyle.Bold, TextAnchor.UpperLeft, new Color(0.98f, 0.78f, 0.28f, 0.95f));
        RectTransform rtDKat = _detailKategori.GetComponent<RectTransform>();
        rtDKat.anchorMin = new Vector2(0f, 1f);
        rtDKat.anchorMax = new Vector2(1f, 1f);
        rtDKat.pivot = new Vector2(0f, 1f);
        rtDKat.offsetMin = new Vector2(124f, -92f);
        rtDKat.offsetMax = new Vector2(-18f, -64f);

        _detailDeskripsi = BuatTeks(detailCard.transform, "DetailDeskripsi", "", 14, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.84f, 0.89f, 0.96f, 0.92f));
        _detailDeskripsi.horizontalOverflow = HorizontalWrapMode.Wrap;
        _detailDeskripsi.verticalOverflow = VerticalWrapMode.Overflow;
        _detailDeskripsi.lineSpacing = 1.32f;
        RectTransform rtDDesc = _detailDeskripsi.GetComponent<RectTransform>();
        rtDDesc.anchorMin = new Vector2(0f, 1f);
        rtDDesc.anchorMax = new Vector2(1f, 1f);
        rtDDesc.pivot = new Vector2(0.5f, 1f);
        rtDDesc.offsetMin = new Vector2(22f, -220f);
        rtDDesc.offsetMax = new Vector2(-22f, -126f);

        // Bar Muatan Detail
        _detailBarMuatanRoot = BuatUIObject("DetailBarMuatan", detailCard.transform);
        RectTransform rtDBar = _detailBarMuatanRoot.GetComponent<RectTransform>();
        rtDBar.anchorMin = new Vector2(0f, 1f);
        rtDBar.anchorMax = new Vector2(1f, 1f);
        rtDBar.offsetMin = new Vector2(22f, -264f);
        rtDBar.offsetMax = new Vector2(-22f, -234f);

        _detailTeksMuatan = BuatTeks(_detailBarMuatanRoot.transform, "TeksMuatan", "Muatan: 100%", 12, FontStyle.Bold, TextAnchor.UpperLeft, new Color(0.45f, 0.90f, 1f, 1f));
        RectTransform rtTM = _detailTeksMuatan.GetComponent<RectTransform>();
        rtTM.anchorMin = new Vector2(0f, 0.5f);
        rtTM.anchorMax = new Vector2(1f, 1f);
        rtTM.offsetMin = Vector2.zero;
        rtTM.offsetMax = Vector2.zero;

        GameObject trackDet = BuatUIObject("TrackMuatan", _detailBarMuatanRoot.transform);
        RectTransform rtTrack = trackDet.GetComponent<RectTransform>();
        rtTrack.anchorMin = new Vector2(0f, 0f);
        rtTrack.anchorMax = new Vector2(1f, 0f);
        rtTrack.offsetMin = new Vector2(0f, 2f);
        rtTrack.offsetMax = new Vector2(0f, 11f);
        Image trackImg = trackDet.AddComponent<Image>();
        trackImg.color = new Color(0f, 0f, 0f, 0.65f);

        GameObject fillDet = BuatUIObject("FillMuatan", trackDet.transform);
        _detailFillMuatan = fillDet.GetComponent<RectTransform>();
        SetStretchPenuh(_detailFillMuatan);
        Image fillImg = fillDet.AddComponent<Image>();
        fillImg.color = new Color(0.32f, 0.86f, 0.98f, 1f);

        _detailTeksStatusTukar = BuatTeks(detailCard.transform, "StatusTukar", "", 12, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.35f, 0.92f, 1f, 1f));
        RectTransform rtST = _detailTeksStatusTukar.GetComponent<RectTransform>();
        rtST.anchorMin = new Vector2(0f, 1f);
        rtST.anchorMax = new Vector2(1f, 1f);
        rtST.offsetMin = new Vector2(22f, -296f);
        rtST.offsetMax = new Vector2(-22f, -270f);

        // Tombol-tombol Aksi
        _btnPakai = BuatTombolAksi(detailCard.transform, "Btn_Pakai", "PAKAI / PEGANG", new Vector2(234f, -328f), new Vector2(424f, 44f), WoodUiTheme.WarnaTombolHijau, PakaiItemTerpilih, out _lblBtnPakai);
        _btnPindah = BuatTombolAksi(detailCard.transform, "Btn_Pindah", "PINDAH KE HOTBAR", new Vector2(234f, -380f), new Vector2(424f, 42f), WoodUiTheme.WarnaTombolUtama, () => PindahCepatSlot(_seleksiDiHotbar, _indexSeleksi), out _lblBtnPindah);
        _btnTukar = BuatTombolAksi(detailCard.transform, "Btn_Tukar", "TUKAR POSISI SLOT", new Vector2(234f, -430f), new Vector2(424f, 42f), WoodUiTheme.WarnaTombolNormal, ToggleModeTukarDariTombol, out _lblBtnTukar);
        _btnJatuhkan = BuatTombolAksi(detailCard.transform, "Btn_Jatuhkan", "JATUHKAN ITEM KE TANAH", new Vector2(234f, -480f), new Vector2(424f, 40f), WoodUiTheme.WarnaTombolBahaya, JatuhkanItemTerpilih);

        BangunDragGhostUI();
    }

    private void BuatAreaDropZone(Transform parent, string nama, Vector2 posTopLeft, Vector2 ukuran, bool targetAreaHotbar)
    {
        GameObject go = BuatUIObject(nama, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = posTopLeft;
        rt.sizeDelta = ukuran;

        Image areaImg = go.AddComponent<Image>();
        areaImg.color = new Color(1f, 1f, 1f, 0.015f);
        areaImg.raycastTarget = true;

        AreaDropHandler drop = go.AddComponent<AreaDropHandler>();
        drop.sistem = this;
        drop.targetAreaHotbar = targetAreaHotbar;
    }

    private void BangunDragGhostUI()
    {
        _dragGhostRoot = BuatUIObject("DragGhost_Item", _panelRoot.transform);
        _dragGhostRect = _dragGhostRoot.GetComponent<RectTransform>();
        _dragGhostRect.anchorMin = new Vector2(0.5f, 0.5f);
        _dragGhostRect.anchorMax = new Vector2(0.5f, 0.5f);
        _dragGhostRect.pivot = new Vector2(0.5f, 0.5f);
        _dragGhostRect.sizeDelta = new Vector2(86f, 86f);

        CanvasGroup cg = _dragGhostRoot.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;
        cg.alpha = 0.92f;

        Image bg = _dragGhostRoot.AddComponent<Image>();
        bg.sprite = _spriteKotakBulat;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.10f, 0.15f, 0.24f, 0.95f);
        bg.raycastTarget = false;

        GameObject borderObj = BuatUIObject("GhostBorder", _dragGhostRoot.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.sprite = _spriteBorderBulat;
        borderImg.type = Image.Type.Sliced;
        borderImg.color = new Color(0.98f, 0.80f, 0.24f, 1f);
        borderImg.raycastTarget = false;

        GameObject ikonObj = BuatUIObject("GhostIkon", _dragGhostRoot.transform);
        RectTransform rtIkon = ikonObj.GetComponent<RectTransform>();
        rtIkon.anchorMin = new Vector2(0.5f, 0.5f);
        rtIkon.anchorMax = new Vector2(0.5f, 0.5f);
        rtIkon.anchoredPosition = new Vector2(0f, 6f);
        rtIkon.sizeDelta = new Vector2(54f, 54f);
        _dragGhostIkon = ikonObj.AddComponent<Image>();
        _dragGhostIkon.preserveAspect = true;
        _dragGhostIkon.raycastTarget = false;

        _dragGhostNama = BuatTeks(_dragGhostRoot.transform, "GhostNama", "", 11, FontStyle.Bold, TextAnchor.LowerCenter, Color.white);
        RectTransform rtNama = _dragGhostNama.GetComponent<RectTransform>();
        rtNama.anchorMin = new Vector2(0f, 0f);
        rtNama.anchorMax = new Vector2(1f, 0f);
        rtNama.offsetMin = new Vector2(4f, 6f);
        rtNama.offsetMax = new Vector2(-4f, 22f);

        _dragGhostRoot.SetActive(false);
    }

    private SlotInventoryUI BuatSatuKotakSlot(Transform parent, bool diHotbar, int index, Vector2 posTopLeft, float ukuran)
    {
        SlotInventoryUI ui = new SlotInventoryUI
        {
            diHotbar = diHotbar,
            index = index
        };

        GameObject go = BuatUIObject(diHotbar ? $"InvHotbar_{index + 1}" : $"InvTas_{index + 1}", parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = posTopLeft;
        rt.sizeDelta = new Vector2(ukuran, ukuran);

        ui.bgImage = go.AddComponent<Image>();
        ui.bgImage.sprite = WoodUiTheme.SpritePapanGelap;
        ui.bgImage.type = Image.Type.Sliced;
        ui.bgImage.color = WoodUiTheme.WarnaTintSlotNormal;

        GameObject borderObj = BuatUIObject("Border", go.transform);
        SetStretchPenuh(borderObj.GetComponent<RectTransform>());
        ui.borderImage = borderObj.AddComponent<Image>();
        ui.borderImage.sprite = WoodUiTheme.SpriteBingkaiKayu;
        ui.borderImage.type = Image.Type.Sliced;
        ui.borderImage.color = new Color(0.84f, 0.64f, 0.34f, 0.55f);
        ui.borderImage.raycastTarget = false;

        GameObject ikonObj = BuatUIObject("Ikon", go.transform);
        RectTransform rtIkon = ikonObj.GetComponent<RectTransform>();
        rtIkon.anchorMin = new Vector2(0.5f, 0.5f);
        rtIkon.anchorMax = new Vector2(0.5f, 0.5f);
        rtIkon.anchoredPosition = new Vector2(0f, 6f);
        float ukIkon = ukuran * 0.48f;
        rtIkon.sizeDelta = new Vector2(ukIkon, ukIkon);
        ui.ikonItem = ikonObj.AddComponent<Image>();
        ui.ikonItem.preserveAspect = true;
        ui.ikonItem.raycastTarget = false;

        ui.teksNomor = BuatTeks(
            go.transform,
            "Nomor",
            diHotbar ? $"[{index + 1}]" : $"T{index + 1}",
            11,
            FontStyle.Bold,
            TextAnchor.UpperLeft,
            new Color(1f, 1f, 1f, 0.60f)
        );
        RectTransform rtNom = ui.teksNomor.GetComponent<RectTransform>();
        rtNom.anchorMin = Vector2.zero;
        rtNom.anchorMax = Vector2.one;
        rtNom.offsetMin = new Vector2(7f, 0f);
        rtNom.offsetMax = new Vector2(0f, -5f);

        ui.teksNama = BuatTeks(go.transform, "Nama", "Kosong", 11, FontStyle.Bold, TextAnchor.LowerCenter, new Color(0.82f, 0.87f, 0.94f, 0.72f));
        RectTransform rtNama = ui.teksNama.GetComponent<RectTransform>();
        rtNama.anchorMin = new Vector2(0f, 0f);
        rtNama.anchorMax = new Vector2(1f, 0f);
        rtNama.pivot = new Vector2(0.5f, 0f);
        rtNama.offsetMin = new Vector2(4f, 9f);
        rtNama.offsetMax = new Vector2(-4f, 25f);

        ui.containerMuatan = BuatUIObject("Muatan", go.transform);
        RectTransform rtM = ui.containerMuatan.GetComponent<RectTransform>();
        rtM.anchorMin = new Vector2(0f, 0f);
        rtM.anchorMax = new Vector2(1f, 0f);
        rtM.offsetMin = new Vector2(7f, 4f);
        rtM.offsetMax = new Vector2(-7f, 8f);
        Image mTrack = ui.containerMuatan.AddComponent<Image>();
        mTrack.color = new Color(0f, 0f, 0f, 0.65f);
        mTrack.raycastTarget = false;

        GameObject fillObj = BuatUIObject("Fill", ui.containerMuatan.transform);
        ui.fillMuatanRect = fillObj.GetComponent<RectTransform>();
        SetStretchPenuh(ui.fillMuatanRect);
        ui.fillMuatanImage = fillObj.AddComponent<Image>();
        ui.fillMuatanImage.color = new Color(0.32f, 0.88f, 0.98f, 0.95f);
        ui.fillMuatanImage.raycastTarget = false;

        SlotKlikHandler handler = go.AddComponent<SlotKlikHandler>();
        handler.sistem = this;
        handler.diHotbar = diHotbar;
        handler.index = index;

        return ui;
    }

    // =========================================================================
    // PEMBARUAN TAMPILAN UI
    // =========================================================================

    private void SegarkanSeluruhUI()
    {
        if (_panelRoot == null) return;

        PastikanArrayTas();
        PlayerHotbar hotbar = PlayerHotbar.Instance;

        for (int i = 0; i < JumlahSlotTas; i++)
        {
            PerbaruiSatuKotakSlot(_uiTas[i], _slotTas[i]);
        }

        for (int i = 0; i < PlayerHotbar.JumlahSlotTangan; i++)
        {
            PlayerHotbar.SlotTanganData dataHb = hotbar != null ? hotbar.AmbilSlot(i) : null;
            PerbaruiSatuKotakSlot(_uiHotbar[i], dataHb);
        }

        if (_teksKapasitasTas != null)
        {
            _teksKapasitasTas.text = $"Tas: {HitungItemDiTas()} / {JumlahSlotTas} Slot Terisi";
        }

        PerbaruiHeaderStats();
        PerbaruiPanelDetail();
    }

    private void PerbaruiSatuKotakSlot(SlotInventoryUI ui, PlayerHotbar.SlotTanganData data)
    {
        if (ui == null) return;

        bool terpilih = (_seleksiDiHotbar == ui.diHotbar && _indexSeleksi == ui.index);
        bool sumberTukar = _sedangModeTukar && (_sumberTukarDiHotbar == ui.diHotbar && _indexSumberTukar == ui.index);
        bool sumberDrag = _sedangDrag && (_dragDariHotbar == ui.diHotbar && _dragIndexAsal == ui.index);
        bool targetHoverDrag = _sedangDrag && _hoverDragAktif && (_hoverDragHotbar == ui.diHotbar && _hoverDragIndex == ui.index) && !sumberDrag;
        bool slotAktifHotbar = ui.diHotbar && PlayerHotbar.Instance != null && PlayerHotbar.Instance.IndexSlotAktif == ui.index;
        bool kosong = (data == null || data.IsKosong);

        if (targetHoverDrag)
        {
            ui.bgImage.color = new Color(0.72f, 1.00f, 0.84f, 0.98f);
            ui.borderImage.color = new Color(0.32f, 0.96f, 0.68f, 1f);
        }
        else if (sumberDrag)
        {
            ui.bgImage.color = new Color(0.60f, 0.54f, 0.48f, 0.72f);
            ui.borderImage.color = new Color(0.95f, 0.85f, 0.65f, 0.35f);
        }
        else if (sumberTukar)
        {
            ui.bgImage.color = new Color(0.70f, 0.94f, 1.00f, 0.98f);
            ui.borderImage.color = new Color(0.32f, 0.92f, 1f, 1f);
        }
        else if (terpilih)
        {
            ui.bgImage.color = WoodUiTheme.WarnaTintSlotAktif;
            ui.borderImage.color = new Color(1.00f, 0.82f, 0.26f, 1f);
        }
        else if (_sedangDrag)
        {
            ui.bgImage.color = new Color(0.92f, 0.86f, 0.76f, 0.94f);
            ui.borderImage.color = new Color(0.98f, 0.80f, 0.28f, 0.55f);
        }
        else if (slotAktifHotbar)
        {
            ui.bgImage.color = new Color(0.96f, 0.90f, 0.78f, 0.96f);
            ui.borderImage.color = new Color(0.98f, 0.78f, 0.26f, 0.70f);
        }
        else
        {
            ui.bgImage.color = WoodUiTheme.WarnaTintSlotNormal;
            ui.borderImage.color = new Color(0.78f, 0.58f, 0.32f, 0.48f);
        }

        if (kosong)
        {
            ui.ikonItem.sprite = PlayerHUD.Instance != null ? PlayerHUD.Instance.AmbilSpriteIkonItem(JenisItemTangan.Kosong) : null;
            ui.ikonItem.color = new Color(1f, 1f, 1f, 0.14f);
            ui.teksNama.text = "Kosong";
            ui.teksNama.color = new Color(0.75f, 0.80f, 0.88f, 0.42f);
            ui.containerMuatan.SetActive(false);
        }
        else
        {
            ui.ikonItem.sprite = data.ikonKustom != null
                ? data.ikonKustom
                : (PlayerHUD.Instance != null ? PlayerHUD.Instance.AmbilSpriteIkonItem(data.jenisItem) : null);
            Color warnaIkon = data.warnaIkon.a > 0.05f ? data.warnaIkon : Color.white;
            if (sumberDrag) warnaIkon.a *= 0.25f;
            ui.ikonItem.color = warnaIkon;
            ui.teksNama.text = PotongTeks(data.namaItem, 11);
            ui.teksNama.color = new Color(0.96f, 0.97f, 0.99f, sumberDrag ? 0.35f : 0.96f);

            ui.containerMuatan.SetActive(data.gunakanMuatan);
            if (data.gunakanMuatan && ui.fillMuatanRect != null)
            {
                ui.fillMuatanRect.anchorMax = new Vector2(data.RasioMuatan, 1f);
            }
        }
    }

    private void PerbaruiHeaderStats()
    {
        PlayerStats stats = PlayerStats.Instance;
        if (stats == null) return;

        if (_teksStatHealth != null) _teksStatHealth.text = $"HP {Mathf.CeilToInt(stats.RasioHealth * 100f)}%";
        if (_teksStatOksigen != null) _teksStatOksigen.text = $"O2 {Mathf.CeilToInt(stats.RasioOksigen * 100f)}%";
        if (_teksStatSprint != null) _teksStatSprint.text = $"SP {Mathf.CeilToInt(stats.RasioSprint * 100f)}%";
    }

    private void PerbaruiPanelDetail()
    {
        PlayerHotbar.SlotTanganData slot = AmbilDataSlotUmum(_seleksiDiHotbar, _indexSeleksi);
        bool kosong = (slot == null || slot.IsKosong);

        if (_detailTeksStatusTukar != null)
        {
            _detailTeksStatusTukar.text = _sedangModeTukar
                ? "MODE TUKAR AKTIF: Klik slot tujuan untuk menukar posisi"
                : "";
        }

        if (kosong)
        {
            _detailIkon.sprite = PlayerHUD.Instance != null ? PlayerHUD.Instance.AmbilSpriteIkonItem(JenisItemTangan.Kosong) : null;
            _detailIkon.color = new Color(1f, 1f, 1f, 0.22f);
            _detailNama.text = "Slot Kosong";
            _detailKategori.text = _seleksiDiHotbar ? $"HOTBAR [{_indexSeleksi + 1}]" : $"TAS SLOT {_indexSeleksi + 1}";
            _detailDeskripsi.text = "Tidak ada item pada slot ini.\n\nAmbil peralatan & suplai di dunia dengan tombol [E], atau klik slot lain yang terisi untuk memindahkannya.";
            _detailBarMuatanRoot.SetActive(false);

            _btnPakai.interactable = false;
            _btnPindah.interactable = false;
            _btnTukar.interactable = false;
            _btnJatuhkan.interactable = false;
            _lblBtnPakai.text = "PAKAI / PEGANG";
            _lblBtnPindah.text = _seleksiDiHotbar ? "SIMPAN KE TAS" : "PINDAH KE HOTBAR";
            _lblBtnTukar.text = "TUKAR POSISI SLOT";
            return;
        }

        _detailIkon.sprite = slot.ikonKustom != null
            ? slot.ikonKustom
            : (PlayerHUD.Instance != null ? PlayerHUD.Instance.AmbilSpriteIkonItem(slot.jenisItem) : null);
        _detailIkon.color = slot.warnaIkon.a > 0.05f ? slot.warnaIkon : Color.white;
        _detailNama.text = slot.namaItem;
        _detailKategori.text = (_seleksiDiHotbar ? $"HOTBAR [{_indexSeleksi + 1}]" : $"TAS SLOT {_indexSeleksi + 1}") + "  •  " + AmbilKategoriItem(slot.jenisItem);
        _detailDeskripsi.text = AmbilDeskripsiItem(slot);

        _detailBarMuatanRoot.SetActive(slot.gunakanMuatan);
        if (slot.gunakanMuatan)
        {
            _detailFillMuatan.anchorMax = new Vector2(slot.RasioMuatan, 1f);
            _detailTeksMuatan.text = $"Muatan / Sisa Pakai: {Mathf.RoundToInt(slot.RasioMuatan * 100f)}%";
        }

        bool konsumabel = (slot.jenisItem == JenisItemTangan.Medkit || slot.jenisItem == JenisItemTangan.TabungOksigen);
        _lblBtnPakai.text = konsumabel
            ? "PAKAI SEKARANG"
            : (slot.jenisItem == JenisItemTangan.Peta ? "BUKA PETA WILAYAH" : "PEGANG ALAT DI TANGAN");

        _lblBtnPindah.text = _seleksiDiHotbar ? "SIMPAN KE TAS" : "PINDAH KE HOTBAR";
        _lblBtnTukar.text = (_sedangModeTukar && _sumberTukarDiHotbar == _seleksiDiHotbar && _indexSumberTukar == _indexSeleksi)
            ? "BATALKAN MODE TUKAR"
            : "TUKAR POSISI SLOT";

        _btnPakai.interactable = true;
        _btnPindah.interactable = true;
        _btnTukar.interactable = true;
        _btnJatuhkan.interactable = !slot.toolBawaanPermanen;
    }

    // =========================================================================
    // UTILITAS DATA & UI
    // =========================================================================

    private void SetTampilanInventory(bool tampil)
    {
        if (_panelRoot != null) _panelRoot.SetActive(tampil);
        if (_rootGroup != null)
        {
            _rootGroup.alpha = tampil ? 1f : 0f;
            _rootGroup.interactable = tampil;
            _rootGroup.blocksRaycasts = tampil;
        }
        if (_canvas != null) _canvas.enabled = tampil;
    }

    private void PastikanArrayTas()
    {
        for (int i = 0; i < JumlahSlotTas; i++)
        {
            if (_slotTas[i] == null) _slotTas[i] = new PlayerHotbar.SlotTanganData();
        }
    }

    private PlayerHotbar.SlotTanganData AmbilDataSlotUmum(bool diHotbar, int index)
    {
        if (diHotbar)
        {
            return PlayerHotbar.Instance != null ? PlayerHotbar.Instance.AmbilSlot(index) : null;
        }
        return AmbilSlotTas(index);
    }

    private static void SalinDataSlot(PlayerHotbar.SlotTanganData sumber, out PlayerHotbar.SlotTanganData hasil)
    {
        hasil = new PlayerHotbar.SlotTanganData();
        SalinIsiSlot(sumber, hasil);
    }

    private static void SalinIsiSlot(PlayerHotbar.SlotTanganData sumber, PlayerHotbar.SlotTanganData tujuan)
    {
        if (sumber == null || tujuan == null) return;
        tujuan.namaItem = sumber.namaItem;
        tujuan.jenisItem = sumber.jenisItem;
        tujuan.ikonKustom = sumber.ikonKustom;
        tujuan.warnaIkon = sumber.warnaIkon;
        tujuan.gunakanMuatan = sumber.gunakanMuatan;
        tujuan.muatan = sumber.muatan;
        tujuan.muatanMaks = sumber.muatanMaks;
        tujuan.toolBawaanPermanen = sumber.toolBawaanPermanen;
        tujuan.objekVisual = sumber.objekVisual;
        tujuan.posLokalDasar = sumber.posLokalDasar;
        tujuan.rotLokalDasar = sumber.rotLokalDasar;
        tujuan.sumberPickup = sumber.sumberPickup;
    }

    private static string AmbilKategoriItem(JenisItemTangan jenis)
    {
        switch (jenis)
        {
            case JenisItemTangan.Medkit:
            case JenisItemTangan.TabungOksigen:
                return "SUPLAI MEDIS";
            case JenisItemTangan.Peta:
                return "NAVIGASI";
            case JenisItemTangan.Tranquilizer:
            case JenisItemTangan.Tali:
                return "PENANGANAN SATWA";
            default:
                return "PERALATAN LAPANGAN";
        }
    }

    private static string AmbilDeskripsiItem(PlayerHotbar.SlotTanganData slot)
    {
        switch (slot.jenisItem)
        {
            case JenisItemTangan.AparPemadam:
                return "Alat Pemadam Api Ringan berisi busa bertekanan tinggi. Efektif memadamkan api pohon & bara gambut yang sudah digali.";
            case JenisItemTangan.EmberAir:
                return "Ember air lapangan. Dekati aliran sungai dan tekan [E] untuk mengisi air, lalu siramkan ke kobaran api atau bara gambut.";
            case JenisItemTangan.Cangkul:
                return "Cangkul besi untuk menggali parit sekat bakar di tanah dan membuka lapisan api gambut bawah tanah sebelum dipadamkan.";
            case JenisItemTangan.Jaring:
                return "Jaring sapuan ringan untuk menangkap item dari jarak sedang serta menyapu percikan bara api kecil.";
            case JenisItemTangan.Peta:
                return "Peta topografi wilayah hutan, aliran sungai, desa, dan posko. Tekan [M] atau klik Pakai untuk membukanya.";
            case JenisItemTangan.Medkit:
                return "Kotak P3K darurat (2x pakai). Memulihkan +45% Health akibat luka bakar api maupun sesak napas.";
            case JenisItemTangan.TabungOksigen:
                return "Tabung oksigen portabel (2x pakai). Memulihkan +65% Oksigen, +35% Sprint, serta meredakan batuk & pandangan buram selama 8 detik.";
            case JenisItemTangan.Tranquilizer:
                return "Senapan bius (8 peluru). Tembak hewan buas berikon merah agar tertidur ±25 detik (ikon berubah kuning).";
            case JenisItemTangan.Tali:
                return "Tali pengikat satwa. Gunakan pada hewan buas yang sudah terbius (ikon kuning) untuk menangkapnya. Berbeda dengan Jaring.";
            default:
                return "Perlengkapan lapangan yang dapat disimpan di Tas atau dipasang pada Hotbar untuk digunakan.";
        }
    }

    private static bool BacaInputToggleInventory()
    {
        bool tekan = Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab);
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (!tekan)
            {
                tekan = Keyboard.current.iKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame;
            }
        }
#endif
        return tekan;
    }

    private Text BuatBadgeStatHeader(Transform parent, string nama, Vector2 posTopLeft, Color warnaAksen, string teksAwal)
    {
        GameObject badge = BuatUIObject(nama, parent);
        RectTransform rt = badge.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = posTopLeft;
        rt.sizeDelta = new Vector2(138f, 34f);

        Image bg = badge.AddComponent<Image>();
        bg.sprite = _spriteKotakBulat;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(warnaAksen.r * 0.22f, warnaAksen.g * 0.22f, warnaAksen.b * 0.22f, 0.90f);
        bg.raycastTarget = false;

        Text txt = BuatTeks(badge.transform, "Teks", teksAwal, 13, FontStyle.Bold, TextAnchor.MiddleCenter, Color.Lerp(warnaAksen, Color.white, 0.35f));
        SetStretchPenuh(txt.GetComponent<RectTransform>());
        return txt;
    }

    private Button BuatTombolAksi(Transform parent, string nama, string label, Vector2 posTopLeftCenter, Vector2 ukuran, Color warnaDasar, Action onClick)
    {
        return BuatTombolAksi(parent, nama, label, posTopLeftCenter, ukuran, warnaDasar, onClick, out _);
    }

    private Button BuatTombolAksi(Transform parent, string nama, string label, Vector2 posTopLeftCenter, Vector2 ukuran, Color warnaDasar, Action onClick, out Text labelOut)
    {
        GameObject go = BuatUIObject(nama, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = posTopLeftCenter;
        rt.sizeDelta = ukuran;

        Image bg = go.AddComponent<Image>();
        WoodUiTheme.TerapkanTombolKayu(bg, warnaDasar);

        Button btn = go.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.12f, 1.10f, 1.06f, 1f);
        cb.pressedColor = new Color(0.84f, 0.80f, 0.74f, 1f);
        cb.disabledColor = new Color(0.55f, 0.50f, 0.45f, 0.58f);
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick?.Invoke());

        labelOut = BuatTeks(go.transform, "Label", label, 13, FontStyle.Bold, TextAnchor.MiddleCenter, WoodUiTheme.WarnaTeksKrem);
        SetStretchPenuh(labelOut.GetComponent<RectTransform>());
        WoodUiTheme.TambahBayanganTeks(labelOut.gameObject);
        return btn;
    }

    private void SiapkanAsetUI()
    {
        _fontUtama = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_fontUtama == null)
        {
            _fontUtama = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Tahoma" }, 16);
        }

        _spriteKotakBulat = BuatSpriteKotakSudutBulat(64, 12f, false, 0f);
        _spriteBorderBulat = BuatSpriteKotakSudutBulat(64, 12f, true, 3.0f);
    }

    private Sprite BuatSpriteKotakSudutBulat(int size, float radius, bool hanyaBorder, float tebalBorder)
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

                float alphaLuar = Mathf.Clamp01(0.5f - dist);
                float alpha = alphaLuar;
                if (hanyaBorder)
                {
                    float alphaDalam = Mathf.Clamp01(0.5f - (dist + tebalBorder));
                    alpha = Mathf.Clamp01(alphaLuar - alphaDalam);
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        _teksturRuntime.Add(tex);

        float b = Mathf.Ceil(radius + 2f);
        Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        _spriteRuntime.Add(sp);
        return sp;
    }

    private static GameObject BuatUIObject(string nama, Transform parent)
    {
        GameObject obj = new GameObject(nama, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static void SetStretchPenuh(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private Text BuatTeks(Transform parent, string nama, string isi, int ukuranFont, FontStyle gaya, TextAnchor perataan, Color warna)
    {
        GameObject obj = BuatUIObject(nama, parent);
        Text txt = obj.AddComponent<Text>();
        txt.font = _fontUtama;
        txt.text = isi;
        txt.fontSize = ukuranFont;
        txt.fontStyle = gaya;
        txt.alignment = perataan;
        txt.color = warna;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        Shadow shadow = obj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
        shadow.effectDistance = new Vector2(1f, -1f);
        return txt;
    }

    private static string PotongTeks(string teks, int maksKarakter)
    {
        if (string.IsNullOrEmpty(teks)) return "Item";
        if (teks.Length <= maksKarakter) return teks;
        return teks.Substring(0, maksKarakter - 1) + "…";
    }
}
