using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Membangun dan mengelola Model 3D Karakter Pemain (Ranger Penjaga Hutan) bergaya Low-Poly Detail
/// yang seragam dengan Pak Kades, Pedagang, Warga Desa, dan Pelaku Pembakar Hutan:
/// - Saat Gameplay FPP (Kamera Pemain aktif): model dirender sebagai ShadowsOnly agar tidak menghalangi
///   pandangan kamera FPP namun tetap memunculkan bayangan siluet Ranger di tanah.
/// - Saat Cutscene / Kamera Eksternal (Cutscene Cerita, Start Menu, Laporan Hari): model otomatis tampil
///   penuh (ShadowCastingMode.On) sekaligus menyembunyikan viewmodel lengan/kaki FPP sementara agar tidak tumpang tindih.
/// - Menyediakan titik wajah dunia dan animasi bicara/menoleh halus untuk sorotan kamera cutscene.
/// </summary>
[DisallowMultipleComponent]
public class PlayerCharacterVisual3D : MonoBehaviour
{
    public static PlayerCharacterVisual3D Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    private CharacterController _controller;
    private PlayerMovement _playerMovement;
    private ProceduralFPPViewmodel _viewmodel;
    private Camera _kameraPemain;

    private RigKarakterLowPoly _rig;
    private Renderer[] _semuaRendererModel;
    private Renderer[] _bodyLegacyRenderers;
    private Vector3 _posisiBadanDasar;
    private float _faseJalan;
    private bool _modeTampilPenuhTerakhir;
    private bool _statusTampilSudahDiinisialisasi;
    private bool _paksaTampilPenuh;
    private float _skalaModel = 1.92f;
    private float _titikKakiLokalY = -1.85f;

    public Transform ModelRoot => _rig.root != null ? _rig.root.transform : null;
    public Transform KepalaPivot => _rig.kepalaPivot;

    public static PlayerCharacterVisual3D PastikanTersedia(GameObject playerObj)
    {
        if (playerObj == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) playerObj = pm.gameObject;
        }
        if (playerObj == null) return null;

        PlayerCharacterVisual3D comp = playerObj.GetComponent<PlayerCharacterVisual3D>();
        if (comp == null)
        {
            comp = playerObj.AddComponent<PlayerCharacterVisual3D>();
        }
        comp.PastikanModelTerbangun();
        Instance = comp;
        return comp;
    }

    private void Awake()
    {
        Instance = this;
        CariReferensi();
        PastikanModelTerbangun();
    }

    private void Start()
    {
        CariReferensi();
        PastikanModelTerbangun();
        PerbaruiVisibilitasModel(true);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_rig.root != null)
        {
            Destroy(_rig.root);
        }
    }

    private void CariReferensi()
    {
        if (_controller == null) _controller = GetComponent<CharacterController>();
        if (_playerMovement == null) _playerMovement = GetComponent<PlayerMovement>();
        if (_viewmodel == null)
        {
            _viewmodel = GetComponent<ProceduralFPPViewmodel>();
            if (_viewmodel == null) _viewmodel = GetComponentInChildren<ProceduralFPPViewmodel>(true);
        }
        if (_kameraPemain == null)
        {
            _kameraPemain = GetComponentInChildren<Camera>(true);
        }

        Transform bodyLegacy = transform.Find("Body");
        if (bodyLegacy != null)
        {
            _bodyLegacyRenderers = bodyLegacy.GetComponentsInChildren<Renderer>(true);
        }
    }

    public void PastikanModelTerbangun()
    {
        CariReferensi();
        if (_rig.root != null) return;

        // Bersihkan bila ada sisa objek model dari reload cepat
        Transform existing = transform.Find("Model3D_PemainRanger");
        if (existing != null)
        {
            Destroy(existing.gameObject);
        }

        // Hitung posisi telapak kaki & skala berdasarkan CharacterController Player
        float tinggiBerdiri = _controller != null ? Mathf.Max(1.6f, _controller.height) : 3.7f;
        Vector3 pusat = _controller != null ? _controller.center : Vector3.zero;
        _titikKakiLokalY = pusat.y - (tinggiBerdiri * 0.5f);
        _skalaModel = Mathf.Clamp(tinggiBerdiri / 1.92f, 0.85f, 2.4f);

        _rig = VillageNpcController.BangunModelKarakterLowPoly(
            "Model3D_PemainRanger",
            PeranNpcDesa.PemainRanger,
            new Vector3(pusat.x, _titikKakiLokalY, pusat.z),
            _skalaModel,
            transform,
            tambahColliderTubuh: false,
            posisiSebagaiLokal: true
        );

        if (_rig.badanPivot != null)
        {
            _posisiBadanDasar = _rig.badanPivot.localPosition;
        }

        _semuaRendererModel = _rig.root.GetComponentsInChildren<Renderer>(true);
        _statusTampilSudahDiinisialisasi = false;
        PerbaruiVisibilitasModel(true);
    }

    public void SetPaksaTampilUntukCutscene(bool tampil)
    {
        _paksaTampilPenuh = tampil;
        PastikanModelTerbangun();
        PerbaruiVisibilitasModel(true);
    }

    /// <summary>
    /// Mengembalikan titik pusat wajah Pemain dalam koordinat dunia untuk sorotan kamera cutscene.
    /// </summary>
    public Vector3 DapatkanPosisiWajahDunia()
    {
        PastikanModelTerbangun();
        if (_rig.kepalaPivot != null)
        {
            return _rig.kepalaPivot.TransformPoint(new Vector3(0f, 0.17f, 0.06f));
        }
        return transform.position + Vector3.up * (_titikKakiLokalY + 1.71f * _skalaModel);
    }

    /// <summary>
    /// Mengembalikan arah hadap depan wajah Pemain (mendatar di bidang XZ).
    /// </summary>
    public Vector3 DapatkanArahHadapWajahDunia()
    {
        Vector3 arah = _rig.kepalaPivot != null ? _rig.kepalaPivot.forward : transform.forward;
        arah.y = 0f;
        if (arah.sqrMagnitude < 0.001f)
        {
            arah = transform.forward;
            arah.y = 0f;
        }
        return arah.sqrMagnitude > 0.001f ? arah.normalized : Vector3.forward;
    }

    /// <summary>
    /// Memperbarui animasi bernapas, menoleh, dan gestur berbicara halus pada model 3D Pemain selama cutscene.
    /// </summary>
    public void PerbaruiAnimasiCutscene(float dt, bool sedangBicara, Vector3? titikTatapDunia)
    {
        PastikanModelTerbangun();
        if (dt <= 0f) return;

        float t = Time.unscaledTime;
        float k = 1f - Mathf.Exp(-8.5f * dt);
        float napas = Mathf.Sin(t * 2.3f) * 0.014f;

        if (_rig.badanPivot != null)
        {
            float ayunBadan = sedangBicara ? Mathf.Sin(t * 3.8f) * 2.2f : 0f;
            float condong = sedangBicara ? 2.2f + Mathf.Sin(t * 5.0f) * 1.2f : 0f;
            _rig.badanPivot.localPosition = Vector3.Lerp(_rig.badanPivot.localPosition, _posisiBadanDasar + new Vector3(0f, napas, 0f), k);
            _rig.badanPivot.localRotation = Quaternion.Slerp(_rig.badanPivot.localRotation, Quaternion.Euler(condong, ayunBadan, 0f), k);
        }

        if (_rig.kakiKiriPivot != null) _rig.kakiKiriPivot.localRotation = Quaternion.Slerp(_rig.kakiKiriPivot.localRotation, Quaternion.identity, k);
        if (_rig.kakiKananPivot != null) _rig.kakiKananPivot.localRotation = Quaternion.Slerp(_rig.kakiKananPivot.localRotation, Quaternion.identity, k);

        if (_rig.lenganKiriPivot != null)
        {
            Quaternion rotKiri = sedangBicara
                ? Quaternion.Euler(-14f + Mathf.Sin(t * 4.4f) * 8f, 0f, 5f)
                : Quaternion.Euler(0f, 0f, 3f);
            _rig.lenganKiriPivot.localRotation = Quaternion.Slerp(_rig.lenganKiriPivot.localRotation, rotKiri, k);
        }

        if (_rig.lenganKananPivot != null)
        {
            Quaternion rotKanan = sedangBicara
                ? Quaternion.Euler(-18f + Mathf.Cos(t * 4.9f) * 10f, 0f, -6f)
                : Quaternion.Euler(0f, 0f, -3f);
            _rig.lenganKananPivot.localRotation = Quaternion.Slerp(_rig.lenganKananPivot.localRotation, rotKanan, k);
        }

        if (_rig.kepalaPivot != null)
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

            float angguk = sedangBicara ? Mathf.Sin(t * 7.2f) * 4.2f : Mathf.Sin(t * 1.6f) * 1.2f;
            float miring = sedangBicara ? Mathf.Sin(t * 3.6f) * 2.6f : 0f;
            _rig.kepalaPivot.localRotation = Quaternion.Slerp(
                _rig.kepalaPivot.localRotation,
                Quaternion.Euler(angguk, yaw, miring),
                k
            );
        }
    }

    private void LateUpdate()
    {
        if (_rig.root == null) return;

        PerbaruiVisibilitasModel(false);

        // Saat cutscene aktif, animasi dikendalikan langsung oleh StoryCutsceneAndTutorialManager
        if (_paksaTampilPenuh || StoryCutsceneAndTutorialManager.IsCutsceneAktif)
            return;

        PerbaruiAnimasiGameplay(Time.deltaTime);
    }

    private void PerbaruiVisibilitasModel(bool paksaSegarkan)
    {
        if (_semuaRendererModel == null) return;

        bool kameraEksternalAktif = _paksaTampilPenuh ||
                                    StoryCutsceneAndTutorialManager.IsCutsceneAktif ||
                                    DayCycleEconomyManager.IsOverlayAktif ||
                                    (_kameraPemain != null && !_kameraPemain.enabled);

        if (!paksaSegarkan && _statusTampilSudahDiinisialisasi && kameraEksternalAktif == _modeTampilPenuhTerakhir)
            return;

        _statusTampilSudahDiinisialisasi = true;
        _modeTampilPenuhTerakhir = kameraEksternalAktif;

        ShadowCastingMode modeBayangan = kameraEksternalAktif
            ? ShadowCastingMode.On
            : ShadowCastingMode.ShadowsOnly;

        for (int i = 0; i < _semuaRendererModel.Length; i++)
        {
            Renderer r = _semuaRendererModel[i];
            if (r == null) continue;
            r.enabled = true;
            r.shadowCastingMode = modeBayangan;
        }

        // Nonaktifkan tabung Body warisan agar tidak tumpang tindih dengan model 3D Ranger baru
        if (_bodyLegacyRenderers != null)
        {
            for (int i = 0; i < _bodyLegacyRenderers.Length; i++)
            {
                if (_bodyLegacyRenderers[i] != null)
                {
                    _bodyLegacyRenderers[i].enabled = false;
                }
            }
        }

        // Sembunyikan lengan & kaki FPP saat kamera eksternal/cutscene menyorot model 3D utuh Pemain
        if (_viewmodel != null)
        {
            _viewmodel.SetViewmodelAktifUntukCutscene(kameraEksternalAktif);
        }
    }

    private void PerbaruiAnimasiGameplay(float dt)
    {
        if (dt <= 0f) return;

        float speed = _playerMovement != null ? _playerMovement.CurrentPlanarSpeed : 0f;
        bool gerak = _playerMovement != null && _playerMovement.IsMoving && speed > 0.35f;
        float crouch = _playerMovement != null ? _playerMovement.CrouchBlend : 0f;
        float k = 1f - Mathf.Exp(-10f * dt);

        if (gerak)
        {
            _faseJalan += dt * Mathf.Clamp(speed * 1.15f, 4.5f, 13.5f);
            float ayun = Mathf.Sin(_faseJalan) * (_playerMovement.IsSprinting ? 34f : 24f);
            float bob = Mathf.Abs(Mathf.Sin(_faseJalan)) * 0.04f;

            if (_rig.badanPivot != null)
            {
                _rig.badanPivot.localPosition = Vector3.Lerp(_rig.badanPivot.localPosition, _posisiBadanDasar + new Vector3(0f, bob - crouch * 0.28f, 0f), k);
                _rig.badanPivot.localRotation = Quaternion.Slerp(_rig.badanPivot.localRotation, Quaternion.Euler(4f + crouch * 16f, 0f, Mathf.Sin(_faseJalan) * 2f), k);
            }
            if (_rig.kakiKiriPivot != null) _rig.kakiKiriPivot.localRotation = Quaternion.Euler(ayun, 0f, 0f);
            if (_rig.kakiKananPivot != null) _rig.kakiKananPivot.localRotation = Quaternion.Euler(-ayun, 0f, 0f);
            if (_rig.lenganKiriPivot != null) _rig.lenganKiriPivot.localRotation = Quaternion.Euler(-ayun * 0.8f, 0f, 4f);
            if (_rig.lenganKananPivot != null) _rig.lenganKananPivot.localRotation = Quaternion.Euler(ayun * 0.8f, 0f, -4f);
        }
        else
        {
            float napas = Mathf.Sin(Time.time * 2.1f) * 0.012f;
            if (_rig.badanPivot != null)
            {
                _rig.badanPivot.localPosition = Vector3.Lerp(_rig.badanPivot.localPosition, _posisiBadanDasar + new Vector3(0f, napas - crouch * 0.28f, 0f), k);
                _rig.badanPivot.localRotation = Quaternion.Slerp(_rig.badanPivot.localRotation, Quaternion.Euler(crouch * 16f, 0f, 0f), k);
            }
            if (_rig.kakiKiriPivot != null) _rig.kakiKiriPivot.localRotation = Quaternion.Slerp(_rig.kakiKiriPivot.localRotation, Quaternion.identity, k);
            if (_rig.kakiKananPivot != null) _rig.kakiKananPivot.localRotation = Quaternion.Slerp(_rig.kakiKananPivot.localRotation, Quaternion.identity, k);
            if (_rig.lenganKiriPivot != null) _rig.lenganKiriPivot.localRotation = Quaternion.Slerp(_rig.lenganKiriPivot.localRotation, Quaternion.Euler(0f, 0f, 3f), k);
            if (_rig.lenganKananPivot != null) _rig.lenganKananPivot.localRotation = Quaternion.Slerp(_rig.lenganKananPivot.localRotation, Quaternion.Euler(0f, 0f, -3f), k);
        }

        if (_rig.kepalaPivot != null)
        {
            _rig.kepalaPivot.localRotation = Quaternion.Slerp(_rig.kepalaPivot.localRotation, Quaternion.identity, k);
        }
    }
}
