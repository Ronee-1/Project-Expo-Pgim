using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// ProceduralFPPViewmodel
/// Sistem Viewmodel FPP berbasis Procedural Low-Poly Mesh Generator dengan Flat Shading
/// (split vertices per triangle sehingga setiap sisi poligon tampak tegas & menyudut
/// bergaya modern low-poly seperti Superhot, Rust, dan BattleBit):
/// - Lengan & Tangan Kanan/Kiri (child dari Main Camera): Lengan baju melebar di pergelangan (flared cuff),
///   pergelangan & telapak tangan menyudut, ibu jari terpisah, dan 4 jari menekuk alami (idle grip).
/// - Kaki & Sepatu Kanan/Kiri (child dari Player root agar tidak ikut menunduk saat melihat ke bawah):
///   Celana meruncing (tapered pants) dari paha ke mata kaki, serta sepatu boots/sneakers low-poly
///   dengan bagian sol dan ujung kaki (toe cap) yang tegas.
/// - Dilengkapi Procedural Weapon/Hand Sway (mouse + strafe) dan Head/Hand Bobbing + langkah kaki.
/// </summary>
[DisallowMultipleComponent]
public class ProceduralFPPViewmodel : MonoBehaviour
{
    [Header("Referensi Utama (Otomatis Terisi Jika Kosong)")]
    [Tooltip("Root dari karakter Player (Capsule / CharacterController). Otomatis dicari jika dikosongkan.")]
    [SerializeField] private Transform playerRoot;

    [Tooltip("Main Camera FPP. Otomatis dicari pada child Player atau Camera.main jika dikosongkan.")]
    [SerializeField] private Camera mainCamera;

    [Tooltip("Opsional: Objek senjata/alat yang ingin ditempelkan ke genggaman tangan kanan.")]
    [SerializeField] private Transform equippedItem;

    [Header("Pengaturan Visual Low-Poly")]
    [SerializeField] private bool autoScaleLegsToCapsule = true;
    [SerializeField] private bool hidePlayerBodyMeshInFPP = true;
    [SerializeField] private bool adjustCameraNearClip = true;
    [SerializeField] private float minCameraNearClip = 0.05f;
    [SerializeField] private bool armsCastShadows = false;
    [SerializeField] private bool legsCastShadows = true;

    [Header("Palet Warna Solid Low-Poly & Material Override")]
    [SerializeField] private Color sleeveColor = new Color(0.20f, 0.28f, 0.38f, 1f);
    [SerializeField] private Color cuffInnerColor = new Color(0.11f, 0.14f, 0.19f, 1f);
    [SerializeField] private Color skinOrGloveColor = new Color(0.89f, 0.71f, 0.57f, 1f);
    [SerializeField] private Color pantsColor = new Color(0.17f, 0.20f, 0.25f, 1f);
    [SerializeField] private Color shoeColor = new Color(0.14f, 0.15f, 0.18f, 1f);
    [SerializeField] private Color shoeSoleColor = new Color(0.83f, 0.82f, 0.78f, 1f);
    [Range(0f, 0.4f)]
    [Tooltip("Tingkat kilap permukaan low-poly (rendah = matte tegas khas flat shading).")]
    [SerializeField] private float surfaceSmoothness = 0.10f;
    [SerializeField] private Material customArmMaterial;
    [SerializeField] private Material customHandMaterial;
    [SerializeField] private Material customLegMaterial;
    [SerializeField] private Material customShoeMaterial;
    [SerializeField] private Material customShoeSoleMaterial;

    [Header("Proporsi & Posisi Lengan (Child dari Main Camera)")]
    [Tooltip("Centang jika ingin menampilkan lengan kiri juga. Default mati (hanya tangan kanan).")]
    [SerializeField] private bool showLeftArm = false;
    [SerializeField] private Vector3 armsRigOffset = Vector3.zero;
    [SerializeField] private float armHorizontalSpread = 0.25f;
    [SerializeField] private float armVerticalOffset = -0.27f;
    [SerializeField] private float armForwardOffset = 0.16f;
    [SerializeField] private float armLength = 0.36f;
    [SerializeField] private float armThickness = 0.092f;
    [SerializeField] private float armPitchAngle = 70f;
    [SerializeField] private float armInwardYaw = 15f;
    [SerializeField] private float armTwistAngle = 32f;
    [Range(0.7f, 1.4f)]
    [SerializeField] private float handScaleMultiplier = 1.0f;
    [Range(0.3f, 1.5f)]
    [Tooltip("Intensitas lekukan 4 jari pada pose idle grip.")]
    [SerializeField] private float idleGripCurlMultiplier = 1.0f;

    [Header("Proporsi & Posisi Kaki (Child dari Player Root)")]
    [SerializeField] private float legHorizontalSpacing = 0.16f;
    [SerializeField] private float legForwardOffset = -0.05f;
    [SerializeField] private float legLength = 0.86f;
    [SerializeField] private float legThickness = 0.16f;
    [SerializeField] private Vector3 shoeSize = new Vector3(0.15f, 0.10f, 0.28f);

    [Header("Procedural Weapon / Hand Sway (Mouse)")]
    [SerializeField] private bool enableHandSway = true;
    [SerializeField] private float swayPositionAmount = 0.025f;
    [SerializeField] private float maxSwayPosition = 0.07f;
    [SerializeField] private float swayRotationAmount = 2.8f;
    [SerializeField] private float swayRollAmount = 3.5f;
    [SerializeField] private float maxSwayRotation = 9f;
    [SerializeField] private float strafeTiltAngle = 2.5f;
    [SerializeField] private float swaySmoothSpeed = 10f;

    [Header("Procedural Head & Hand Bobbing (Movement)")]
    [SerializeField] private bool enableHeadBobbing = true;
    [SerializeField] private bool enableHandBobbing = true;
    [SerializeField] private float referenceWalkSpeed = 6f;
    [SerializeField] private float baseBobFrequency = 9.5f;
    [SerializeField] private float headBobHorizontalAmount = 0.035f;
    [SerializeField] private float headBobVerticalAmount = 0.045f;
    [SerializeField] private float handBobHorizontalAmount = 0.028f;
    [SerializeField] private float handBobVerticalAmount = 0.025f;
    [SerializeField] private float handBobPitchRollAmount = 2.0f;
    [SerializeField] private float idleBreathingAmount = 0.006f;
    [SerializeField] private float idleBreathingFrequency = 1.8f;
    [SerializeField] private float jumpAirborneInertia = 0.012f;
    [SerializeField] private float maxJumpInertiaOffset = 0.06f;
    [SerializeField] private float bobSmoothSpeed = 12f;

    [Header("Procedural Animasi Langkah Kaki")]
    [SerializeField] private bool enableLegWalkAnimation = true;
    [SerializeField] private float maxLegStrideAngle = 28f;
    [SerializeField] private float legStepLiftHeight = 0.06f;

    // Runtime Hierarchy References
    private Transform _armsRig;
    private Transform _leftArmPivot;
    private Transform _rightArmPivot;
    private Transform _weaponMount;
    private GameObject _leftArmMeshObj;
    private GameObject _rightArmMeshObj;
    private bool _handsVisible = true;

    private Transform _legsRig;
    private Transform _leftLegPivot;
    private Transform _rightLegPivot;

    // Cached Components & Runtime Assets
    private CharacterController _characterController;
    private Rigidbody _rigidbody;
    private readonly List<Material> _runtimeMaterials = new List<Material>();
    private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();

    private Vector3 _cameraBaseLocalPos;
    private Vector3 _lastAppliedHeadBobOffset;
    private Vector3 _currentHeadBobOffset;
    private bool _hasExplicitCrouchCameraY;
    private float _explicitCameraLocalY;
    private float _crouchBlend;

    private Vector3 _currentSwayPos;
    private Quaternion _currentSwayRot = Quaternion.identity;
    private Vector3 _currentHandBobPos;
    private Quaternion _currentHandBobRot = Quaternion.identity;

    private Vector3 _hipLocalOffset;
    private float _capsuleScaleRatio = 1f;

    private Vector3 _prevPlayerWorldPos;
    private float _smoothedPlanarSpeed;
    private float _smoothedVerticalSpeed;
    private float _groundedGraceTimer;
    private float _moveBlend;
    private float _bobTimer;
    private float _idleTimer;

    /// <summary>Transform slot di genggaman tangan kanan untuk menaruh senjata/item secara runtime.</summary>
    public Transform WeaponMount => _weaponMount;
    public Transform LeftArmPivot => _leftArmPivot;
    public Transform RightArmPivot => _rightArmPivot;
    public Transform LeftLegPivot => _leftLegPivot;
    public Transform RightLegPivot => _rightLegPivot;
    public bool HandsVisible => _handsVisible;

    /// <summary>
    /// Menyinkronkan tinggi dasar kamera FPP dan rasio jongkok (0 = berdiri, 1 = jongkok penuh)
    /// dari PlayerMovement agar transisi kamera jongkok mulus tanpa berbenturan dengan Head Bobbing.
    /// </summary>
    public void SetCrouchCameraState(float targetCameraLocalY, float crouchBlend)
    {
        _hasExplicitCrouchCameraY = true;
        _explicitCameraLocalY = targetCameraLocalY;
        _crouchBlend = Mathf.Clamp01(crouchBlend);
        _cameraBaseLocalPos.y = targetCameraLocalY;
    }

    /// <summary>
    /// Menyembunyikan atau menampilkan mesh lengan & tangan FPP tanpa mematikan WeaponMount,
    /// sehingga saat memegang alat hanya model 3D alatnya saja yang tampil.
    /// </summary>
    public void SetHandsVisible(bool visible)
    {
        _handsVisible = visible;

        if (_rightArmMeshObj == null && _rightArmPivot != null)
        {
            Transform t = _rightArmPivot.Find("RightArmHandMesh");
            if (t != null) _rightArmMeshObj = t.gameObject;
        }

        if (_leftArmMeshObj == null && _leftArmPivot != null)
        {
            Transform t = _leftArmPivot.Find("LeftArmHandMesh");
            if (t != null) _leftArmMeshObj = t.gameObject;
        }

        if (_rightArmMeshObj != null && _rightArmMeshObj.activeSelf != visible)
        {
            _rightArmMeshObj.SetActive(visible);
        }

        if (_leftArmMeshObj != null && _leftArmMeshObj.activeSelf != visible)
        {
            _leftArmMeshObj.SetActive(visible);
        }
    }

    /// <summary>
    /// Menyembunyikan seluruh viewmodel FPP (lengan di kamera &amp; kaki FPP) saat cutscene atau kamera eksternal
    /// sedang menampilkan model 3D tubuh utuh Pemain agar tidak ada lengan melayang atau kaki ganda.
    /// </summary>
    public void SetViewmodelAktifUntukCutscene(bool sembunyikanUntukCutscene)
    {
        bool aktif = !sembunyikanUntukCutscene;
        if (_armsRig != null && _armsRig.gameObject.activeSelf != aktif)
        {
            _armsRig.gameObject.SetActive(aktif);
        }
        if (_legsRig != null && _legsRig.gameObject.activeSelf != aktif)
        {
            _legsRig.gameObject.SetActive(aktif);
        }
    }

    private void Awake()
    {
        ResolveReferences();
        ConfigureCameraAndBodyVisibility();
        GenerateViewmodel();
    }

    private void Start()
    {
        if (mainCamera != null)
        {
            _cameraBaseLocalPos = mainCamera.transform.localPosition;
        }

        if (playerRoot != null)
        {
            _prevPlayerWorldPos = playerRoot.position;
        }
    }

    private void LateUpdate()
    {
        if (playerRoot == null || mainCamera == null)
            return;

        if (!GameMenuController.IsGameplayActive)
        {
            _prevPlayerWorldPos = playerRoot.position;
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0.000001f)
            return;

        // 1. Hitung kecepatan aktual karakter & input
        UpdateMovementMetrics(dt, out Vector2 moveInput, out Vector2 mouseDelta, out bool isGrounded);

        // 2. Update Head Bobbing pada Main Camera
        UpdateHeadBobbing(dt, isGrounded);

        // 3. Update Procedural Sway & Hand Bobbing pada Lengan (child dari Main Camera)
        UpdateArmsSwayAndBobbing(dt, moveInput, mouseDelta);

        // 4. Stabilkan Kaki (child dari Player root) agar TIDAK menunduk saat melihat ke bawah + animasikan langkah
        UpdateLegsOrientationAndStride(dt, isGrounded);
    }

    private void OnDestroy()
    {
        CleanupRuntimeAssets();
    }

    private void ResolveReferences()
    {
        if (playerRoot == null)
        {
            CharacterController cc = GetComponentInParent<CharacterController>();
            if (cc != null)
            {
                playerRoot = cc.transform;
            }
            else
            {
                Rigidbody rb = GetComponentInParent<Rigidbody>();
                if (rb != null)
                {
                    playerRoot = rb.transform;
                }
                else if (GetComponent<Camera>() != null && transform.parent != null)
                {
                    playerRoot = transform.parent;
                }
                else
                {
                    playerRoot = transform;
                }
            }
        }

        _characterController = playerRoot.GetComponent<CharacterController>();
        _rigidbody = playerRoot.GetComponent<Rigidbody>();

        if (mainCamera == null)
        {
            mainCamera = playerRoot.GetComponentInChildren<Camera>();
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
        }

        if (mainCamera == null)
        {
            Debug.LogError("[ProceduralFPPViewmodel] Main Camera tidak ditemukan! Pastikan ada Main Camera sebagai child dari Player.", this);
        }
    }

    private void ConfigureCameraAndBodyVisibility()
    {
        if (mainCamera != null && adjustCameraNearClip)
        {
            if (mainCamera.nearClipPlane > minCameraNearClip)
            {
                mainCamera.nearClipPlane = Mathf.Max(0.01f, minCameraNearClip);
            }
        }

        if (hidePlayerBodyMeshInFPP && playerRoot != null)
        {
            MeshRenderer rootRenderer = playerRoot.GetComponent<MeshRenderer>();
            if (rootRenderer != null)
            {
                rootRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }
    }

    /// <summary>
    /// Men-generate ulang seluruh mesh low-poly flat-shaded untuk lengan & tangan (child dari Main Camera)
    /// serta celana & sepatu (child dari Player root).
    /// </summary>
    [ContextMenu("Regenerate Viewmodel")]
    public void GenerateViewmodel()
    {
        ResolveReferences();
        if (playerRoot == null || mainCamera == null)
            return;

        ClearExistingViewmodel();

        // Fallback nilai default bila skrip di-hot-reload pada komponen yang sudah terpasang di Inspector
        if (handScaleMultiplier <= 0.01f) handScaleMultiplier = 1.0f;
        if (idleGripCurlMultiplier <= 0.01f) idleGripCurlMultiplier = 1.0f;

        Color validCuffColor = cuffInnerColor.a > 0.01f ? cuffInnerColor : new Color(0.11f, 0.14f, 0.19f, 1f);
        Color validSoleColor = shoeSoleColor.a > 0.01f ? shoeSoleColor : new Color(0.83f, 0.82f, 0.78f, 1f);

        Material baseTemplate = GetDefaultPipelineMaterial();
        Material sleeveMat = customArmMaterial != null ? customArmMaterial : CreateSolidMaterial("FPP_LowPoly_Sleeve", sleeveColor, surfaceSmoothness, baseTemplate);
        Material cuffMat = CreateSolidMaterial("FPP_LowPoly_CuffInner", validCuffColor, surfaceSmoothness * 0.6f, baseTemplate);
        Material skinMat = customHandMaterial != null ? customHandMaterial : CreateSolidMaterial("FPP_LowPoly_Skin", skinOrGloveColor, surfaceSmoothness, baseTemplate);
        Material pantsMat = customLegMaterial != null ? customLegMaterial : CreateSolidMaterial("FPP_LowPoly_Pants", pantsColor, surfaceSmoothness, baseTemplate);
        Material bootUpperMat = customShoeMaterial != null ? customShoeMaterial : CreateSolidMaterial("FPP_LowPoly_BootUpper", shoeColor, surfaceSmoothness * 1.2f, baseTemplate);
        Material bootSoleMat = customShoeSoleMaterial != null ? customShoeSoleMaterial : CreateSolidMaterial("FPP_LowPoly_BootSole", validSoleColor, surfaceSmoothness * 0.7f, baseTemplate);

        Material[] armMaterials = new Material[] { sleeveMat, cuffMat, skinMat };
        Material[] legMaterials = new Material[] { pantsMat, bootUpperMat, bootSoleMat };

        // =====================================================================
        // 1. GENERATE LOW-POLY LENGAN & TANGAN (CHILD DARI MAIN CAMERA)
        // =====================================================================
        GameObject armsRigObj = new GameObject("FPP_ArmsRig");
        _armsRig = armsRigObj.transform;
        _armsRig.SetParent(mainCamera.transform, false);
        _armsRig.localPosition = armsRigOffset;
        _armsRig.localRotation = Quaternion.identity;

        ShadowCastingMode armShadows = armsCastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

        _leftArmPivot = showLeftArm
            ? BuildLowPolyArm("Left", -1f, armMaterials, validCuffColor, armShadows)
            : null;
        _rightArmPivot = BuildLowPolyArm("Right", 1f, armMaterials, validCuffColor, armShadows);

        // Titik genggaman senjata/item tepat di lekukan telapak tangan kanan
        GameObject mountObj = new GameObject("WeaponMount");
        _weaponMount = mountObj.transform;
        _weaponMount.SetParent(_rightArmPivot, false);
        _weaponMount.localPosition = new Vector3(-0.024f * handScaleMultiplier, armLength + (0.055f * handScaleMultiplier), -0.008f * handScaleMultiplier);
        _weaponMount.localRotation = Quaternion.Inverse(_rightArmPivot.localRotation);

        if (equippedItem != null)
        {
            equippedItem.SetParent(_weaponMount, false);
            equippedItem.localPosition = Vector3.zero;
            equippedItem.localRotation = Quaternion.identity;
        }

        // =====================================================================
        // 2. GENERATE LOW-POLY CELANA & SEPATU (CHILD DARI PLAYER ROOT)
        // =====================================================================
        CalculateCapsuleMetrics(out float capsuleHeight, out Vector3 capsuleCenter);
        _capsuleScaleRatio = autoScaleLegsToCapsule ? Mathf.Clamp(capsuleHeight / 2.0f, 0.5f, 3.5f) : 1.0f;

        float scaledLegLength = legLength * _capsuleScaleRatio;
        float scaledLegThickness = legThickness * _capsuleScaleRatio;
        float scaledLegSpacing = legHorizontalSpacing * _capsuleScaleRatio;
        Vector3 scaledShoeSize = shoeSize * _capsuleScaleRatio;

        float capsuleBottomY = capsuleCenter.y - (capsuleHeight * 0.5f);
        float hipY = capsuleBottomY + scaledLegLength + (scaledShoeSize.y * 0.85f);
        _hipLocalOffset = new Vector3(capsuleCenter.x, hipY, capsuleCenter.z + (legForwardOffset * _capsuleScaleRatio));

        GameObject legsRigObj = new GameObject("FPP_LegsRig");
        _legsRig = legsRigObj.transform;
        _legsRig.SetParent(playerRoot, false);
        _legsRig.localPosition = _hipLocalOffset;
        _legsRig.localRotation = Quaternion.identity;

        ShadowCastingMode legShadows = legsCastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

        _leftLegPivot = BuildLowPolyLeg(
            "Left",
            -1f,
            scaledLegSpacing,
            scaledLegLength,
            scaledLegThickness,
            scaledShoeSize,
            legMaterials,
            validSoleColor,
            legShadows);

        _rightLegPivot = BuildLowPolyLeg(
            "Right",
            1f,
            scaledLegSpacing,
            scaledLegLength,
            scaledLegThickness,
            scaledShoeSize,
            legMaterials,
            validSoleColor,
            legShadows);
    }

    private Transform BuildLowPolyArm(
        string sideLabel,
        float sideSign,
        Material[] materials,
        Color validCuffColor,
        ShadowCastingMode shadowMode)
    {
        GameObject pivotObj = new GameObject(sideLabel + "ArmPivot");
        Transform pivot = pivotObj.transform;
        pivot.SetParent(_armsRig, false);
        ApplyArmPivotBaseTransform(pivot, sideSign);

        Mesh armMesh = GenerateArmAndHandMesh(
            sideSign < 0f,
            armLength,
            armThickness,
            Mathf.Max(0.5f, handScaleMultiplier),
            Mathf.Clamp(idleGripCurlMultiplier, 0.2f, 1.6f),
            sleeveColor,
            validCuffColor,
            skinOrGloveColor);
        armMesh.name = "Mesh_LowPoly_" + sideLabel + "ArmHand";
        RegisterRuntimeMesh(armMesh);

        GameObject meshObj = CreateCustomMeshObject(
            sideLabel + "ArmHandMesh",
            pivot,
            armMesh,
            materials,
            shadowMode);

        if (sideSign < 0f) _leftArmMeshObj = meshObj;
        else _rightArmMeshObj = meshObj;

        if (meshObj != null)
        {
            meshObj.SetActive(_handsVisible);
        }

        return pivot;
    }

    private void ApplyArmPivotBaseTransform(Transform pivot, float sideSign)
    {
        if (pivot == null) return;
        pivot.localPosition = new Vector3(sideSign * armHorizontalSpread, armVerticalOffset, armForwardOffset);
        // Rotasi dasar lengan ke arah depan kamera + twist pronasi alami agar ibu jari & lekukan 4 jari terlihat proporsional
        Quaternion aimRot = Quaternion.Euler(armPitchAngle, -sideSign * armInwardYaw, 0f);
        Quaternion twistRot = Quaternion.Euler(0f, sideSign * armTwistAngle, 0f);
        pivot.localRotation = aimRot * twistRot;
    }

    private Transform BuildLowPolyLeg(
        string sideLabel,
        float sideSign,
        float spacing,
        float scaledLength,
        float scaledThickness,
        Vector3 scaledShoe,
        Material[] materials,
        Color validSoleColor,
        ShadowCastingMode shadowMode)
    {
        GameObject pivotObj = new GameObject(sideLabel + "LegPivot");
        Transform pivot = pivotObj.transform;
        pivot.SetParent(_legsRig, false);
        pivot.localPosition = new Vector3(sideSign * spacing, 0f, 0f);
        pivot.localRotation = Quaternion.identity;

        Mesh legMesh = GenerateLegAndBootMesh(
            sideSign < 0f,
            scaledLength,
            scaledThickness,
            scaledShoe,
            pantsColor,
            shoeColor,
            validSoleColor);
        legMesh.name = "Mesh_LowPoly_" + sideLabel + "LegBoot";
        RegisterRuntimeMesh(legMesh);

        CreateCustomMeshObject(
            sideLabel + "LegBootMesh",
            pivot,
            legMesh,
            materials,
            shadowMode);

        return pivot;
    }

    // =========================================================================
    // PROCEDURAL LOW-POLY MESH GENERATORS (FLAT SHADED / SPLIT VERTICES)
    // =========================================================================

    /// <summary>
    /// Membangun mesh low-poly flat-shaded untuk Lengan Baju (flared sleeve), Pergelangan,
    /// Telapak Tangan menyudut, Ibu Jari terpisah, dan 4 Jari menekuk alami (idle grip).
    /// Konvensi ruang lokal (sebelum mirror):
    ///   +Y = arah memanjang dari siku ke ujung tangan
    ///   -X = sisi telapak (Palmar, arah jari menekuk) | +X = punggung tangan (Dorsal)
    ///   -Z = sisi ibu jari (Radial / atas-dalam)     | +Z = sisi kelingking (Ulnar / bawah-luar)
    /// </summary>
    private static Mesh GenerateArmAndHandMesh(
        bool mirrorX,
        float sleeveAndWristLength,
        float thickness,
        float handScale,
        float gripCurl,
        Color colSleeve,
        Color colCuff,
        Color colSkin)
    {
        FlatPolyMeshBuilder builder = new FlatPolyMeshBuilder(3, mirrorX);

        const int SUB_SLEEVE = 0;
        const int SUB_CUFF = 1;
        const int SUB_SKIN = 2;

        float rBase = Mathf.Max(0.025f, thickness * 0.5f);
        float cuffY = sleeveAndWristLength * 0.92f;
        float wristRecessY = cuffY - (0.024f * handScale);

        // 1. LENGAN BAJU (8-sided faceted sleeve, sedikit mengecil lalu MELEBAR di ujung pergelangan / flared cuff)
        Vector3[] sRing0 = BuildOctagonSection(new Vector3(0f, 0f, 0f), rBase * 0.96f, rBase * 1.08f, 0.15f);
        Vector3[] sRing1 = BuildOctagonSection(new Vector3(0.002f, cuffY * 0.44f, 0.001f), rBase * 0.92f, rBase * 1.04f, 0.18f);
        Vector3[] sRing2 = BuildOctagonSection(new Vector3(0.001f, cuffY * 0.79f, 0f), rBase * 0.82f, rBase * 0.94f, 0.22f);
        // Flared Cuff Rim (melebar tegas di pergelangan)
        Vector3[] sRingCuffOuter = BuildOctagonSection(new Vector3(-0.001f, cuffY, -0.001f), rBase * 1.02f, rBase * 1.18f, 0.24f);

        builder.AddCap(sRing0, Vector3.down, SUB_SLEEVE, colSleeve);
        builder.AddLoftBand(sRing0, sRing1, SUB_SLEEVE, colSleeve, false);
        builder.AddLoftBand(sRing1, sRing2, SUB_SLEEVE, colSleeve, false);
        builder.AddLoftBand(sRing2, sRingCuffOuter, SUB_SLEEVE, colSleeve, false);

        // Bibir manset & lipatan dalam lengan baju (memberi ketebalan nyata pada ujung lengan baju)
        Vector3[] sRingCuffLip = BuildOctagonSection(new Vector3(-0.001f, cuffY + (0.003f * handScale), -0.001f), rBase * 0.80f, rBase * 0.94f, 0.22f);
        Vector3[] sRingCuffDeep = BuildOctagonSection(new Vector3(0f, wristRecessY, 0f), rBase * 0.64f, rBase * 0.76f, 0.20f);

        builder.AddFlatAnnulus(sRingCuffOuter, sRingCuffLip, Vector3.up, SUB_CUFF, colCuff);
        builder.AddLoftBand(sRingCuffLip, sRingCuffDeep, SUB_CUFF, colCuff, true);

        // 2. PERGELANGAN & TELAPAK TANGAN MENYUDUT (Angular Low-Poly Wrist & Palm)
        float hs = handScale;
        float wristOutY = sleeveAndWristLength;
        float palmBaseY = wristOutY + (0.016f * hs);
        float palmMidY = palmBaseY + (0.036f * hs);
        float knuckleY = palmMidY + (0.034f * hs);

        Vector3[] wRing0 = BuildPalmOctagon(wristRecessY, -0.019f * hs, 0.019f * hs, -0.027f * hs, 0.027f * hs, 0f, 0f);
        Vector3[] wRing1 = BuildPalmOctagon(wristOutY, -0.018f * hs, 0.018f * hs, -0.030f * hs, 0.029f * hs, 0f, 0f);
        // Pangkal telapak melebar ke arah bonggol ibu jari (thenar eminence di -X, -Z)
        Vector3[] pRingBase = BuildPalmOctagon(palmBaseY, -0.022f * hs, 0.019f * hs, -0.041f * hs, 0.036f * hs, -0.006f * hs, 0f);
        Vector3[] pRingMid = BuildPalmOctagon(palmMidY, -0.021f * hs, 0.018f * hs, -0.045f * hs, 0.040f * hs, -0.008f * hs, 0.002f * hs);
        // Garis buku jari (knuckle ridge) sedikit miring anatomis: sisi telunjuk (-Z) lebih maju dibanding kelingking (+Z)
        Vector3[] pRingKnuckle = BuildPalmOctagon(knuckleY, -0.016f * hs, 0.017f * hs, -0.041f * hs, 0.040f * hs, -0.002f * hs, -0.012f * hs);

        builder.AddLoftBand(wRing0, wRing1, SUB_SKIN, colSkin, false);
        builder.AddLoftBand(wRing1, pRingBase, SUB_SKIN, colSkin, false);
        builder.AddLoftBand(pRingBase, pRingMid, SUB_SKIN, colSkin, false);
        builder.AddLoftBand(pRingMid, pRingKnuckle, SUB_SKIN, colSkin, false);
        builder.AddCap(pRingKnuckle, Vector3.up, SUB_SKIN, colSkin);

        // 3. IBU JARI TERPISAH (Separated Articulated Low-Poly Thumb)
        Vector3[] thumbJoints = new Vector3[]
        {
            new Vector3(-0.011f * hs, palmBaseY + (0.010f * hs), -0.035f * hs),
            new Vector3(-0.024f * hs, palmMidY + (0.004f * hs), -0.060f * hs),
            new Vector3(-0.034f * hs, palmMidY + (0.034f * hs), -0.065f * hs),
            new Vector3(-0.030f * hs, palmMidY + (0.058f * hs), -0.055f * hs)
        };
        float[] thumbWidths = new float[] { 0.027f * hs, 0.023f * hs, 0.020f * hs, 0.014f * hs };
        float[] thumbHeights = new float[] { 0.025f * hs, 0.021f * hs, 0.018f * hs, 0.012f * hs };
        AddArticulatedChain(builder, thumbJoints, thumbWidths, thumbHeights, new Vector3(0.75f, 0.25f, -0.60f).normalized, SUB_SKIN, colSkin);

        // 4. EMPAT JARI MENEKUK ALAMI (4 Separated Fingers in Natural Idle Grip Cascade)
        // Urutan dari atas-dalam (-Z) ke bawah-luar (+Z): Telunjuk, Tengah, Manis, Kelingking
        BuildCurledFinger(
            builder,
            new Vector3(0.001f * hs, knuckleY + (0.002f * hs), -0.031f * hs),
            0.075f * hs,
            0.0175f * hs,
            18f * gripCurl, 44f * gripCurl, 64f * gripCurl,
            -1.5f,
            SUB_SKIN, colSkin);

        BuildCurledFinger(
            builder,
            new Vector3(0.002f * hs, knuckleY + (0.001f * hs), -0.010f * hs),
            0.083f * hs,
            0.0182f * hs,
            24f * gripCurl, 54f * gripCurl, 76f * gripCurl,
            -0.3f,
            SUB_SKIN, colSkin);

        BuildCurledFinger(
            builder,
            new Vector3(0.001f * hs, knuckleY - (0.005f * hs), 0.011f * hs),
            0.077f * hs,
            0.0172f * hs,
            30f * gripCurl, 62f * gripCurl, 86f * gripCurl,
            1.2f,
            SUB_SKIN, colSkin);

        BuildCurledFinger(
            builder,
            new Vector3(0.000f * hs, knuckleY - (0.012f * hs), 0.031f * hs),
            0.062f * hs,
            0.0150f * hs,
            36f * gripCurl, 70f * gripCurl, 94f * gripCurl,
            2.8f,
            SUB_SKIN, colSkin);

        return builder.BuildMesh();
    }

    private static void BuildCurledFinger(
        FlatPolyMeshBuilder builder,
        Vector3 knuckleOrigin,
        float totalLength,
        float baseThickness,
        float degProximal,
        float degMiddle,
        float degDistal,
        float splayDegZ,
        int submesh,
        Color color)
    {
        float len0 = totalLength * 0.44f;
        float len1 = totalLength * 0.32f;
        float len2 = totalLength * 0.24f;

        Quaternion splayRot = Quaternion.Euler(splayDegZ, 0f, 0f);

        Vector3 dir0 = splayRot * BendPalmarDirection(degProximal);
        Vector3 dir1 = splayRot * BendPalmarDirection(degMiddle);
        Vector3 dir2 = splayRot * BendPalmarDirection(degDistal);

        Vector3 p0 = knuckleOrigin;
        Vector3 p1 = p0 + (dir0 * len0);
        Vector3 p2 = p1 + (dir1 * len1);
        Vector3 p3 = p2 + (dir2 * len2);

        Vector3[] points = new Vector3[] { p0, p1, p2, p3 };
        float[] widths = new float[]
        {
            baseThickness,
            baseThickness * 0.90f,
            baseThickness * 0.79f,
            baseThickness * 0.56f
        };
        float[] heights = new float[]
        {
            baseThickness * 0.94f,
            baseThickness * 0.84f,
            baseThickness * 0.74f,
            baseThickness * 0.52f
        };

        AddArticulatedChain(builder, points, widths, heights, Vector3.right, submesh, color);
    }

    private static Vector3 BendPalmarDirection(float angleDeg)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        // 0 derajat = lurus +Y; semakin besar sudut = menekuk ke arah telapak (-X)
        return new Vector3(-Mathf.Sin(rad), Mathf.Cos(rad), 0f).normalized;
    }

    private static void AddArticulatedChain(
        FlatPolyMeshBuilder builder,
        Vector3[] joints,
        float[] widths,
        float[] heights,
        Vector3 referenceDorsalHint,
        int submesh,
        Color color)
    {
        int count = joints.Length;
        Vector3[][] rings = new Vector3[count][];

        Vector3 prevDorsal = referenceDorsalHint.normalized;

        for (int i = 0; i < count; i++)
        {
            Vector3 tangent;
            if (i == 0)
                tangent = (joints[1] - joints[0]).normalized;
            else if (i == count - 1)
                tangent = (joints[count - 1] - joints[count - 2]).normalized;
            else
                tangent = ((joints[i] - joints[i - 1]).normalized + (joints[i + 1] - joints[i]).normalized).normalized;

            if (tangent.sqrMagnitude < 0.0001f)
                tangent = Vector3.up;

            // Jaga sumbu dorsal tetap ortogonal terhadap garis singgung ruas jari (bebas puntiran)
            Vector3 lateral = Vector3.Cross(tangent, prevDorsal);
            if (lateral.sqrMagnitude < 0.0001f)
                lateral = Vector3.Cross(tangent, Vector3.forward);
            lateral.Normalize();

            Vector3 dorsal = Vector3.Cross(lateral, tangent).normalized;
            prevDorsal = dorsal;

            rings[i] = BuildFacetedDigitSection(joints[i], lateral, dorsal, widths[i], heights[i]);
        }

        // Tutup pangkal ruas agar tidak berlubang saat dilihat dari sela jari
        Vector3 startAxis = (joints[1] - joints[0]).normalized;
        builder.AddCap(rings[0], -startAxis, submesh, color);

        for (int i = 0; i < count - 1; i++)
        {
            builder.AddLoftBand(rings[i], rings[i + 1], submesh, color, false);
        }

        Vector3 endAxis = (joints[count - 1] - joints[count - 2]).normalized;
        builder.AddCap(rings[count - 1], endAxis, submesh, color);
    }

    private static Vector3[] BuildFacetedDigitSection(
        Vector3 center,
        Vector3 lateral,
        Vector3 dorsal,
        float width,
        float height)
    {
        float hw = width * 0.5f;
        float hh = height * 0.5f;

        // 6 titik prisma jari bergaya low-poly tegas: punggung jari rata, bevel samping tajam, bantalan bawah jari
        return new Vector3[]
        {
            center + (dorsal * hh) - (lateral * (hw * 0.72f)),
            center + (dorsal * hh) + (lateral * (hw * 0.72f)),
            center + (dorsal * (hh * 0.08f)) + (lateral * hw),
            center - (dorsal * (hh * 0.94f)) + (lateral * (hw * 0.68f)),
            center - (dorsal * (hh * 0.94f)) - (lateral * (hw * 0.68f)),
            center + (dorsal * (hh * 0.08f)) - (lateral * hw)
        };
    }

    private static Vector3[] BuildOctagonSection(Vector3 center, float radiusX, float radiusZ, float cornerBevelBias)
    {
        // 8 titik segi-delapan simetris (chamfered box) agar setiap sisi lengan baju & celana membentuk bidang datar tegas
        float b = Mathf.Lerp(0.4142f, 0.52f, cornerBevelBias);
        return new Vector3[]
        {
            center + new Vector3(radiusX, 0f, -radiusZ * b),
            center + new Vector3(radiusX, 0f, radiusZ * b),
            center + new Vector3(radiusX * b, 0f, radiusZ),
            center + new Vector3(-radiusX * b, 0f, radiusZ),
            center + new Vector3(-radiusX, 0f, radiusZ * b),
            center + new Vector3(-radiusX, 0f, -radiusZ * b),
            center + new Vector3(-radiusX * b, 0f, -radiusZ),
            center + new Vector3(radiusX * b, 0f, -radiusZ)
        };
    }

    private static Vector3[] BuildPalmOctagon(
        float baseY,
        float minXPalmar,
        float maxXDorsal,
        float minZRadial,
        float maxZUlnar,
        float thenarBulgeX,
        float ulnarSlopeY)
    {
        // Selaras sudut 1-ke-1 dengan BuildOctagonSection (indeks 0..7) agar tidak terjadi puntiran poligon di pergelangan
        float midX = (minXPalmar + maxXDorsal) * 0.5f;
        return new Vector3[]
        {
            new Vector3(maxXDorsal, baseY, minZRadial * 0.48f),
            new Vector3(maxXDorsal, baseY + (ulnarSlopeY * 0.5f), maxZUlnar * 0.48f),
            new Vector3(Mathf.Lerp(midX, maxXDorsal, 0.48f), baseY + ulnarSlopeY, maxZUlnar),
            new Vector3(Mathf.Lerp(midX, minXPalmar, 0.48f), baseY + ulnarSlopeY, maxZUlnar),
            new Vector3(minXPalmar, baseY + (ulnarSlopeY * 0.5f), maxZUlnar * 0.48f),
            new Vector3(minXPalmar + thenarBulgeX, baseY, minZRadial * 0.48f),
            new Vector3(Mathf.Lerp(midX, minXPalmar, 0.48f) + (thenarBulgeX * 0.5f), baseY, minZRadial),
            new Vector3(Mathf.Lerp(midX, maxXDorsal, 0.48f), baseY, minZRadial)
        };
    }

    /// <summary>
    /// Membangun mesh low-poly flat-shaded untuk Celana Meruncing (Tapered Pants)
    /// dan Sepatu Boots/Sneakers dengan Sol & Ujung Kaki (Toe Cap) yang tegas.
    /// Konvensi ruang lokal (sebelum mirror):
    ///   (0, 0, 0) = Sendi pangkal paha (Hip)
    ///   -Y = turun ke mata kaki & tanah
    ///   +Z = arah ujung jari kaki (depan) | -Z = tumit (belakang)
    ///   -X = sisi dalam (medial arch)    | +X = sisi luar (lateral)
    /// </summary>
    private static Mesh GenerateLegAndBootMesh(
        bool mirrorX,
        float legLen,
        float legWidth,
        Vector3 bootDimensions,
        Color colPants,
        Color colBootUpper,
        Color colBootSole)
    {
        FlatPolyMeshBuilder builder = new FlatPolyMeshBuilder(3, mirrorX);

        const int SUB_PANTS = 0;
        const int SUB_BOOT_UPPER = 1;
        const int SUB_BOOT_SOLE = 2;

        float rThigh = Mathf.Max(0.04f, legWidth * 0.56f);
        float cuffHemY = -legLen * 0.91f;

        // 1. CELANA MERUNCING (TAPERED PANTS: Lebar di paha -> tekukan lutut -> meruncing di pergelangan kaki)
        Vector3[] pHip = BuildOctagonSection(new Vector3(0f, 0f, -0.005f * legLen), rThigh * 1.00f, rThigh * 1.08f, 0.2f);
        Vector3[] pThigh = BuildOctagonSection(new Vector3(0f, -legLen * 0.24f, 0.004f * legLen), rThigh * 0.94f, rThigh * 1.02f, 0.2f);
        Vector3[] pKneeTop = BuildOctagonSection(new Vector3(0f, -legLen * 0.46f, 0.016f * legLen), rThigh * 0.81f, rThigh * 0.86f, 0.25f);
        Vector3[] pKneeBot = BuildOctagonSection(new Vector3(0f, -legLen * 0.55f, 0.012f * legLen), rThigh * 0.76f, rThigh * 0.82f, 0.25f);
        Vector3[] pCalf = BuildOctagonSection(new Vector3(0f, -legLen * 0.74f, -0.006f * legLen), rThigh * 0.67f, rThigh * 0.74f, 0.22f);
        Vector3[] pAnkleHem = BuildOctagonSection(new Vector3(0f, cuffHemY, 0.004f * legLen), rThigh * 0.54f, rThigh * 0.58f, 0.25f);
        Vector3[] pAnkleTuck = BuildOctagonSection(new Vector3(0f, cuffHemY + (0.014f * legLen), 0.004f * legLen), rThigh * 0.42f, rThigh * 0.45f, 0.2f);

        builder.AddCap(pHip, Vector3.up, SUB_PANTS, colPants);
        builder.AddLoftBand(pHip, pThigh, SUB_PANTS, colPants, false);
        builder.AddLoftBand(pThigh, pKneeTop, SUB_PANTS, colPants, false);
        builder.AddLoftBand(pKneeTop, pKneeBot, SUB_PANTS, colPants, false);
        builder.AddLoftBand(pKneeBot, pCalf, SUB_PANTS, colPants, false);
        builder.AddLoftBand(pCalf, pAnkleHem, SUB_PANTS, colPants, false);
        builder.AddFlatAnnulus(pAnkleHem, pAnkleTuck, Vector3.down, SUB_PANTS, colPants);

        // 2. SEPATU BOOTS / SNEAKERS LOW-POLY (Horizontal Contour Lofting: Bebas Puntiran + Sol & Toe Cap Tegas)
        float soleBottomY = -legLen - (bootDimensions.y * 0.85f);
        float bootH = bootDimensions.y;
        float bootW = bootDimensions.x * 0.5f;
        float bootL = bootDimensions.z;

        float yShaftInside = cuffHemY + (0.025f * legLen);
        float yCollar = Mathf.Min(cuffHemY - (0.01f * legLen), soleBottomY + (bootH * 1.28f));
        float yInstep = soleBottomY + (bootH * 0.82f);
        float yVamp = soleBottomY + (bootH * 0.54f);
        float yWelt = soleBottomY + (bootH * 0.28f);
        float ySoleRim = soleBottomY + (bootH * 0.25f);

        Vector3[] bShaft = BuildShoeContour(yShaftInside, bootW * 0.62f, bootW * 0.62f, -bootL * 0.19f, bootL * 0.21f, 0.72f);
        Vector3[] bCollar = BuildShoeContour(yCollar, bootW * 0.72f, bootW * 0.74f, -bootL * 0.24f, bootL * 0.27f, 0.74f);
        Vector3[] bInstep = BuildShoeContour(yInstep, bootW * 0.80f, bootW * 0.86f, -bootL * 0.28f, bootL * 0.42f, 0.72f);
        Vector3[] bVamp = BuildShoeContour(yVamp, bootW * 0.86f, bootW * 0.94f, -bootL * 0.30f, bootL * 0.59f, 0.66f);
        Vector3[] bWelt = BuildShoeContour(yWelt, bootW * 0.92f, bootW * 1.00f, -bootL * 0.31f, bootL * 0.74f, 0.64f);

        // Sol karet melebar sedikit keluar (foxing/outsole rim) agar garis sol terlihat tegas dari atas maupun samping
        Vector3[] bSoleTop = BuildShoeContour(ySoleRim, bootW * 1.00f, bootW * 1.08f, -bootL * 0.33f, bootL * 0.77f, 0.66f);
        Vector3[] bSoleBot = BuildShoeContour(soleBottomY, bootW * 0.97f, bootW * 1.05f, -bootL * 0.32f, bootL * 0.75f, 0.66f);

        builder.AddLoftBand(bShaft, bCollar, SUB_BOOT_UPPER, colBootUpper, false);
        builder.AddLoftBand(bCollar, bInstep, SUB_BOOT_UPPER, colBootUpper, false);
        builder.AddLoftBand(bInstep, bVamp, SUB_BOOT_UPPER, colBootUpper, false);

        // Pada pita Vamp -> Welt, 4 segmen moncong depan simetris (indeks 2, 3, 4, 5 = area Toe Cap)
        // menggunakan material Sol/ToeCap sehingga ujung sepatu tampak kontras & jelas saat pemain melihat ke bawah!
        int ringLen = bVamp.Length;
        Vector3 vampMid = ComputeCentroid(bVamp);
        Vector3 weltMid = ComputeCentroid(bWelt);
        Vector3 bandCenter = (vampMid + weltMid) * 0.5f;

        for (int i = 0; i < ringLen; i++)
        {
            int next = (i + 1) % ringLen;
            bool isToeCapSector = (i >= 2 && i <= 5);
            int sectorSubmesh = isToeCapSector ? SUB_BOOT_SOLE : SUB_BOOT_UPPER;
            Color sectorColor = isToeCapSector ? colBootSole : colBootUpper;

            builder.AddQuadOutward(bVamp[i], bVamp[next], bWelt[next], bWelt[i], bandCenter, sectorSubmesh, sectorColor);
        }

        // Bibir atas sol (foxing ledge) + dinding samping sol + telapak bawah sepatu
        builder.AddFlatAnnulus(bWelt, bSoleTop, Vector3.up, SUB_BOOT_SOLE, colBootSole);
        builder.AddLoftBand(bSoleTop, bSoleBot, SUB_BOOT_SOLE, colBootSole, false);
        builder.AddCap(bSoleBot, Vector3.down, SUB_BOOT_SOLE, colBootSole);

        return builder.BuildMesh();
    }

    /// <summary>
    /// Kontur horizontal sepatu 10-titik dengan lekukan medial arch (-X) dan ujung depan menyudut (indeks 2..5).
    /// Indeks 0..9 berputar mengelilingi sepatu sehingga segmen 2, 3, 4 tepat berada di moncong ujung sepatu (+Z).
    /// </summary>
    private static Vector3[] BuildShoeContour(
        float y,
        float medialHalfW,
        float lateralHalfW,
        float heelZ,
        float toeZ,
        float toeBoxTaper)
    {
        float midZ = Mathf.Lerp(heelZ, toeZ, 0.42f);
        float ballZ = Mathf.Lerp(heelZ, toeZ, 0.72f);
        float tipSideZ = Mathf.Lerp(heelZ, toeZ, 0.91f);

        return new Vector3[]
        {
            new Vector3(lateralHalfW * 0.78f, y, heelZ * 0.65f),           // 0: Tumit kanan-luar
            new Vector3(lateralHalfW * 0.94f, y, midZ),                    // 1: Pinggang luar
            new Vector3(lateralHalfW, y, ballZ),                           // 2: Pangkal jari luar (awal Toe Cap)
            new Vector3(lateralHalfW * toeBoxTaper, y, tipSideZ),          // 3: Sudut moncong luar
            new Vector3(0.004f * lateralHalfW, y, toeZ),                   // 4: Puncak ujung sepatu (+Z)
            new Vector3(-medialHalfW * toeBoxTaper, y, tipSideZ),          // 5: Sudut moncong dalam (akhir Toe Cap)
            new Vector3(-medialHalfW * 0.96f, y, ballZ),                   // 6: Pangkal jari dalam
            new Vector3(-medialHalfW * 0.76f, y, midZ),                    // 7: Lekukan telapak dalam (Medial Arch)
            new Vector3(-medialHalfW * 0.76f, y, heelZ * 0.65f),           // 8: Tumit dalam
            new Vector3(0f, y, heelZ)                                      // 9: Puncak belakang tumit (-Z)
        };
    }

    private static Vector3 ComputeCentroid(Vector3[] ring)
    {
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < ring.Length; i++)
            sum += ring[i];
        return sum / Mathf.Max(1, ring.Length);
    }

    // =========================================================================
    // RUNTIME PROCEDURAL ANIMATION (SWAY, HEAD/HAND BOBBING, LEG STRIDE)
    // =========================================================================

    private void UpdateMovementMetrics(float dt, out Vector2 moveInput, out Vector2 mouseDelta, out bool isGrounded)
    {
        moveInput = ReadMoveInput();
        mouseDelta = ReadMouseDelta();

        Vector3 currentWorldPos = playerRoot.position;
        Vector3 frameDelta = currentWorldPos - _prevPlayerWorldPos;
        _prevPlayerWorldPos = currentWorldPos;

        Vector3 planarDelta = new Vector3(frameDelta.x, 0f, frameDelta.z);
        float instantPlanarSpeed = planarDelta.magnitude / dt;
        float instantVerticalSpeed = frameDelta.y / dt;

        if (_rigidbody != null && !_rigidbody.isKinematic)
        {
#if UNITY_6000_0_OR_NEWER
            Vector3 rbVel = _rigidbody.linearVelocity;
#else
            Vector3 rbVel = _rigidbody.velocity;
#endif
            instantPlanarSpeed = Mathf.Max(instantPlanarSpeed, new Vector3(rbVel.x, 0f, rbVel.z).magnitude);
            instantVerticalSpeed = rbVel.y;
        }

        float velLerp = 1f - Mathf.Exp(-14f * dt);
        _smoothedPlanarSpeed = Mathf.Lerp(_smoothedPlanarSpeed, instantPlanarSpeed, velLerp);
        _smoothedVerticalSpeed = Mathf.Lerp(_smoothedVerticalSpeed, instantVerticalSpeed, velLerp);

        bool rawGrounded = CheckGrounded();
        if (rawGrounded)
        {
            _groundedGraceTimer = 0.12f;
        }
        else if (_smoothedVerticalSpeed > 1.5f)
        {
            _groundedGraceTimer = 0f;
        }
        else
        {
            _groundedGraceTimer = Mathf.Max(0f, _groundedGraceTimer - dt);
        }

        isGrounded = _groundedGraceTimer > 0f;

        float effectiveWalkRef = Mathf.Max(0.5f, referenceWalkSpeed * (autoScaleLegsToCapsule ? _capsuleScaleRatio : 1f));
        float targetMoveBlend = (isGrounded && _smoothedPlanarSpeed > 0.15f)
            ? Mathf.Clamp(_smoothedPlanarSpeed / effectiveWalkRef, 0f, 1.6f)
            : 0f;

        float blendLerp = 1f - Mathf.Exp(-bobSmoothSpeed * dt);
        _moveBlend = Mathf.Lerp(_moveBlend, targetMoveBlend, blendLerp);

        if (_moveBlend > 0.01f)
        {
            float speedFactor = Mathf.Clamp(_smoothedPlanarSpeed / effectiveWalkRef, 0.55f, 1.65f);
            _bobTimer += dt * baseBobFrequency * speedFactor;
        }

        _idleTimer += dt * idleBreathingFrequency;
    }

    private void UpdateHeadBobbing(float dt, bool isGrounded)
    {
        if (mainCamera == null)
            return;

        Transform camTransform = mainCamera.transform;

        if (_hasExplicitCrouchCameraY)
        {
            _cameraBaseLocalPos = new Vector3(_cameraBaseLocalPos.x, _explicitCameraLocalY, _cameraBaseLocalPos.z);
        }
        else
        {
            Vector3 expectedCamLocalPos = _cameraBaseLocalPos + _lastAppliedHeadBobOffset;
            if ((camTransform.localPosition - expectedCamLocalPos).sqrMagnitude > 0.0001f)
            {
                _cameraBaseLocalPos = camTransform.localPosition - _lastAppliedHeadBobOffset;
            }
        }

        Vector3 targetHeadOffset = Vector3.zero;
        if (enableHeadBobbing)
        {
            float crouchBobScale = Mathf.Lerp(1f, 0.55f, _crouchBlend);
            float bobX = Mathf.Cos(_bobTimer) * headBobHorizontalAmount * _moveBlend * crouchBobScale;
            float bobY = Mathf.Sin(_bobTimer * 2f) * headBobVerticalAmount * _moveBlend * crouchBobScale;

            float airDipY = !isGrounded
                ? Mathf.Clamp(-_smoothedVerticalSpeed * jumpAirborneInertia * 0.5f, -maxJumpInertiaOffset, maxJumpInertiaOffset)
                : 0f;

            targetHeadOffset = new Vector3(bobX, bobY + airDipY, 0f);
        }

        float smooth = 1f - Mathf.Exp(-bobSmoothSpeed * dt);
        _currentHeadBobOffset = Vector3.Lerp(_currentHeadBobOffset, targetHeadOffset, smooth);

        camTransform.localPosition = _cameraBaseLocalPos + _currentHeadBobOffset;
        _lastAppliedHeadBobOffset = _currentHeadBobOffset;
    }

    private void UpdateArmsSwayAndBobbing(float dt, Vector2 moveInput, Vector2 mouseDelta)
    {
        if (_armsRig == null)
            return;

        ApplyArmPivotBaseTransform(_leftArmPivot, -1f);
        ApplyArmPivotBaseTransform(_rightArmPivot, 1f);

        Vector3 targetSwayPos = Vector3.zero;
        Quaternion targetSwayRot = Quaternion.identity;

        if (enableHandSway)
        {
            float swayX = Mathf.Clamp(-mouseDelta.x * swayPositionAmount, -maxSwayPosition, maxSwayPosition);
            float swayY = Mathf.Clamp(-mouseDelta.y * swayPositionAmount, -maxSwayPosition, maxSwayPosition);
            targetSwayPos = new Vector3(swayX, swayY, 0f);

            float rotPitch = Mathf.Clamp(mouseDelta.y * swayRotationAmount, -maxSwayRotation, maxSwayRotation);
            float rotYaw = Mathf.Clamp(-mouseDelta.x * swayRotationAmount, -maxSwayRotation, maxSwayRotation);
            float rotRoll = Mathf.Clamp(mouseDelta.x * swayRollAmount - (moveInput.x * strafeTiltAngle), -maxSwayRotation, maxSwayRotation);
            targetSwayRot = Quaternion.Euler(rotPitch, rotYaw, rotRoll);
        }

        float swayLerp = 1f - Mathf.Exp(-swaySmoothSpeed * dt);
        _currentSwayPos = Vector3.Lerp(_currentSwayPos, targetSwayPos, swayLerp);
        _currentSwayRot = Quaternion.Slerp(_currentSwayRot, targetSwayRot, swayLerp);

        Vector3 targetBobPos = Vector3.zero;
        Quaternion targetBobRot = Quaternion.identity;

        if (enableHandBobbing)
        {
            float idleWeight = Mathf.Clamp01(1f - _moveBlend);
            float breathY = Mathf.Sin(_idleTimer) * idleBreathingAmount * idleWeight;
            float breathX = Mathf.Cos(_idleTimer * 0.5f) * (idleBreathingAmount * 0.5f) * idleWeight;

            float walkX = Mathf.Cos(_bobTimer) * handBobHorizontalAmount * _moveBlend;
            float walkY = -Mathf.Abs(Mathf.Sin(_bobTimer)) * handBobVerticalAmount * _moveBlend;
            float jumpOffsetY = Mathf.Clamp(-_smoothedVerticalSpeed * jumpAirborneInertia, -maxJumpInertiaOffset, maxJumpInertiaOffset);

            targetBobPos = new Vector3(walkX + breathX, walkY + breathY + jumpOffsetY, 0f);

            float bobPitch = Mathf.Sin(_bobTimer * 2f) * handBobPitchRollAmount * _moveBlend;
            float bobRoll = Mathf.Cos(_bobTimer) * handBobPitchRollAmount * _moveBlend;
            targetBobRot = Quaternion.Euler(bobPitch, 0f, bobRoll);
        }

        float bobLerp = 1f - Mathf.Exp(-bobSmoothSpeed * dt);
        _currentHandBobPos = Vector3.Lerp(_currentHandBobPos, targetBobPos, bobLerp);
        _currentHandBobRot = Quaternion.Slerp(_currentHandBobRot, targetBobRot, bobLerp);

        _armsRig.localPosition = armsRigOffset + _currentSwayPos + _currentHandBobPos;
        _armsRig.localRotation = _currentSwayRot * _currentHandBobRot;
    }

    private void UpdateLegsOrientationAndStride(float dt, bool isGrounded)
    {
        if (_legsRig == null || playerRoot == null)
            return;

        Transform yawSource = mainCamera != null ? mainCamera.transform : playerRoot;
        Vector3 flatRight = Vector3.ProjectOnPlane(yawSource.right, Vector3.up);
        Vector3 flatForward = flatRight.sqrMagnitude > 0.0001f
            ? Vector3.Cross(flatRight.normalized, Vector3.up).normalized
            : Vector3.ProjectOnPlane(playerRoot.forward, Vector3.up).normalized;

        if (flatForward.sqrMagnitude < 0.0001f)
            flatForward = Vector3.forward;

        Quaternion uprightYawRotation = Quaternion.LookRotation(flatForward, Vector3.up);

        bool isRootTilted = Vector3.Angle(playerRoot.up, Vector3.up) > 0.1f;
        float crouchLegScaleY = Mathf.Lerp(1f, 0.62f, _crouchBlend);
        float footBaseY = _hipLocalOffset.y - ((legLength + shoeSize.y * 0.85f) * _capsuleScaleRatio);
        float effectiveHipY = Mathf.Lerp(_hipLocalOffset.y, footBaseY + (_hipLocalOffset.y - footBaseY) * crouchLegScaleY, 1f);
        Vector3 effectiveHipOffset = new Vector3(_hipLocalOffset.x, effectiveHipY, _hipLocalOffset.z - (_crouchBlend * 0.08f * _capsuleScaleRatio));

        if (isRootTilted && mainCamera != null)
        {
            Vector3 headAnchorWorld = mainCamera.transform.parent == playerRoot
                ? playerRoot.TransformPoint(_cameraBaseLocalPos)
                : mainCamera.transform.position;

            float worldHipY = playerRoot.position.y + (effectiveHipOffset.y * playerRoot.lossyScale.y);
            Vector3 forwardWorldOffset = uprightYawRotation * new Vector3(0f, 0f, effectiveHipOffset.z * playerRoot.lossyScale.z);
            _legsRig.position = new Vector3(headAnchorWorld.x, worldHipY, headAnchorWorld.z) + forwardWorldOffset;
        }
        else
        {
            _legsRig.localPosition = effectiveHipOffset;
        }
        _legsRig.localScale = new Vector3(1f, crouchLegScaleY, 1f);

        _legsRig.rotation = uprightYawRotation;

        if (_leftLegPivot == null || _rightLegPivot == null)
            return;

        float scaledSpacing = legHorizontalSpacing * _capsuleScaleRatio;
        float scaledLift = legStepLiftHeight * _capsuleScaleRatio;

        float leftAngle = 0f;
        float rightAngle = 0f;
        float leftLift = 0f;
        float rightLift = 0f;

        if (enableLegWalkAnimation)
        {
            if (isGrounded && _moveBlend > 0.01f)
            {
                float strideWeight = Mathf.Clamp01(_moveBlend);
                float sinPhase = Mathf.Sin(_bobTimer);
                float cosPhase = Mathf.Cos(_bobTimer);

                leftAngle = sinPhase * maxLegStrideAngle * strideWeight;
                rightAngle = -sinPhase * maxLegStrideAngle * strideWeight;

                leftLift = Mathf.Max(0f, cosPhase) * scaledLift * strideWeight;
                rightLift = Mathf.Max(0f, -cosPhase) * scaledLift * strideWeight;
            }
            else if (!isGrounded)
            {
                leftAngle = -10f;
                rightAngle = 12f;
                leftLift = scaledLift * 0.6f;
                rightLift = scaledLift * 0.3f;
            }
        }

        float legLerp = 1f - Mathf.Exp(-bobSmoothSpeed * dt);

        _leftLegPivot.localPosition = Vector3.Lerp(
            _leftLegPivot.localPosition,
            new Vector3(-scaledSpacing, leftLift, 0f),
            legLerp);
        _rightLegPivot.localPosition = Vector3.Lerp(
            _rightLegPivot.localPosition,
            new Vector3(scaledSpacing, rightLift, 0f),
            legLerp);

        _leftLegPivot.localRotation = Quaternion.Slerp(
            _leftLegPivot.localRotation,
            Quaternion.Euler(leftAngle, 0f, 0f),
            legLerp);
        _rightLegPivot.localRotation = Quaternion.Slerp(
            _rightLegPivot.localRotation,
            Quaternion.Euler(rightAngle, 0f, 0f),
            legLerp);
    }

    private bool CheckGrounded()
    {
        if (_characterController != null && _characterController.isGrounded)
        {
            return true;
        }

        CalculateCapsuleMetrics(out float height, out Vector3 center);
        Vector3 worldCenter = playerRoot.TransformPoint(center);
        float castDistance = (height * 0.5f * Mathf.Abs(playerRoot.lossyScale.y)) + (0.2f * _capsuleScaleRatio);
        return Physics.Raycast(worldCenter, Vector3.down, castDistance, ~0, QueryTriggerInteraction.Ignore);
    }

    private void CalculateCapsuleMetrics(out float height, out Vector3 center)
    {
        if (_characterController != null)
        {
            height = _characterController.height;
            center = _characterController.center;
            return;
        }

        CapsuleCollider capsule = playerRoot.GetComponent<CapsuleCollider>();
        if (capsule != null)
        {
            height = capsule.height;
            center = capsule.center;
            return;
        }

        height = 2.0f;
        center = Vector3.zero;
    }

    private static Vector2 ReadMouseDelta()
    {
        Vector2 delta = Vector2.zero;

#if ENABLE_LEGACY_INPUT_MANAGER
        delta.x = Input.GetAxisRaw("Mouse X");
        delta.y = Input.GetAxisRaw("Mouse Y");
#endif

#if ENABLE_INPUT_SYSTEM
        if (delta.sqrMagnitude < 0.00001f && Mouse.current != null)
        {
            delta = Mouse.current.delta.ReadValue() * 0.05f;
        }
#endif

        return delta;
    }

    private static Vector2 ReadMoveInput()
    {
        Vector2 input = Vector2.zero;

#if ENABLE_LEGACY_INPUT_MANAGER
        input.x = Input.GetAxisRaw("Horizontal");
        input.y = Input.GetAxisRaw("Vertical");
#endif

#if ENABLE_INPUT_SYSTEM
        if (input.sqrMagnitude < 0.0001f && Keyboard.current != null)
        {
            float x = 0f;
            float y = 0f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) y -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) y += 1f;
            input = new Vector2(x, y);
        }
#endif

        return Vector2.ClampMagnitude(input, 1f);
    }

    // =========================================================================
    // OBJECT, MATERIAL & CLEANUP HELPERS
    // =========================================================================

    private static GameObject CreateCustomMeshObject(
        string objectName,
        Transform parent,
        Mesh mesh,
        Material[] sharedMaterials,
        ShadowCastingMode shadowMode)
    {
        GameObject go = new GameObject(objectName);
        go.layer = parent.gameObject.layer;

        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = sharedMaterials;
        mr.shadowCastingMode = shadowMode;
        mr.receiveShadows = true;

        return go;
    }

    private static Material GetDefaultPipelineMaterial()
    {
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        MeshRenderer renderer = temp.GetComponent<MeshRenderer>();
        Material sharedMat = renderer != null ? renderer.sharedMaterial : null;

        if (Application.isPlaying)
            Destroy(temp);
        else
            DestroyImmediate(temp);

        return sharedMat;
    }

    private Material CreateSolidMaterial(string matName, Color color, float smoothness, Material templateMat)
    {
        Material mat;
        if (templateMat != null)
        {
            mat = new Material(templateMat);
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("HDRP/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
        }

        mat.name = matName;
        if (!Application.isPlaying)
        {
            mat.hideFlags = HideFlags.HideAndDontSave;
        }

        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness"))
            mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness"))
            mat.SetFloat("_Glossiness", smoothness);
        if (mat.HasProperty("_Metallic"))
            mat.SetFloat("_Metallic", 0f);

        _runtimeMaterials.Add(mat);
        return mat;
    }

    private void RegisterRuntimeMesh(Mesh mesh)
    {
        if (mesh == null) return;
        if (!Application.isPlaying)
        {
            mesh.hideFlags = HideFlags.HideAndDontSave;
        }
        _runtimeMeshes.Add(mesh);
    }

    [ContextMenu("Clear Generated Viewmodel")]
    public void ClearExistingViewmodel()
    {
        if (equippedItem != null && _armsRig != null && equippedItem.IsChildOf(_armsRig))
        {
            equippedItem.SetParent(mainCamera != null ? mainCamera.transform : transform, true);
        }

        if (mainCamera != null)
        {
            DestroyChildByName(mainCamera.transform, "FPP_ArmsRig");
        }

        if (playerRoot != null)
        {
            DestroyChildByName(playerRoot, "FPP_LegsRig");
        }

        _armsRig = null;
        _leftArmPivot = null;
        _rightArmPivot = null;
        _weaponMount = null;
        _leftArmMeshObj = null;
        _rightArmMeshObj = null;
        _legsRig = null;
        _leftLegPivot = null;
        _rightLegPivot = null;

        CleanupRuntimeAssets();
    }

    private static void DestroyChildByName(Transform parent, string childName)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (child.name == childName)
            {
                if (Application.isPlaying)
                {
                    child.name = "_PendingDestroy_" + childName;
                    child.gameObject.SetActive(false);
                    child.SetParent(null);
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }
    }

    private void CleanupRuntimeAssets()
    {
        for (int i = 0; i < _runtimeMeshes.Count; i++)
        {
            if (_runtimeMeshes[i] != null)
            {
                if (Application.isPlaying)
                    Destroy(_runtimeMeshes[i]);
                else
                    DestroyImmediate(_runtimeMeshes[i]);
            }
        }
        _runtimeMeshes.Clear();

        for (int i = 0; i < _runtimeMaterials.Count; i++)
        {
            if (_runtimeMaterials[i] != null)
            {
                if (Application.isPlaying)
                    Destroy(_runtimeMaterials[i]);
                else
                    DestroyImmediate(_runtimeMaterials[i]);
            }
        }
        _runtimeMaterials.Clear();
    }

    // =========================================================================
    // NESTED FLAT-SHADED MESH BUILDER (SPLIT VERTICES PER TRIANGLE)
    // =========================================================================

    /// <summary>
    /// Builder mesh low-poly yang memisahkan (split) setiap segitiga menjadi 3 vertex independen
    /// dengan face normal tegak lurus bidang segitiga, menghasilkan efek Flat Shading tajam
    /// sekaligus mendukung Multi-Submesh Material dan Vertex Color.
    /// </summary>
    private sealed class FlatPolyMeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>(1024);
        private readonly List<Vector3> _normals = new List<Vector3>(1024);
        private readonly List<Color> _colors = new List<Color>(1024);
        private readonly List<Vector2> _uvs = new List<Vector2>(1024);
        private readonly List<int>[] _submeshTriangles;
        private readonly bool _mirrorX;

        public FlatPolyMeshBuilder(int submeshCount, bool mirrorX)
        {
            _mirrorX = mirrorX;
            _submeshTriangles = new List<int>[submeshCount];
            for (int i = 0; i < submeshCount; i++)
            {
                _submeshTriangles[i] = new List<int>(512);
            }
        }

        private Vector3 TransformPoint(Vector3 p)
        {
            return _mirrorX ? new Vector3(-p.x, p.y, p.z) : p;
        }

        private Vector3 TransformDirection(Vector3 d)
        {
            return _mirrorX ? new Vector3(-d.x, d.y, d.z) : d;
        }

        /// <summary>
        /// Menambahkan 1 segitiga flat-shaded dengan 3 vertex terpisah (unshared) dan
        /// memastikan winding order selalu menghadap keluar searah outwardHint.
        /// </summary>
        public void AddTriangleWithHint(Vector3 a, Vector3 b, Vector3 c, Vector3 outwardHintLocal, int submesh, Color vertexColor)
        {
            Vector3 pa = TransformPoint(a);
            Vector3 pb = TransformPoint(b);
            Vector3 pc = TransformPoint(c);
            Vector3 hint = TransformDirection(outwardHintLocal);

            Vector3 faceNormal = Vector3.Cross(pb - pa, pc - pa);
            if (faceNormal.sqrMagnitude < 1e-12f)
                return;

            if (Vector3.Dot(faceNormal, hint) < 0f)
            {
                Vector3 temp = pb;
                pb = pc;
                pc = temp;
                faceNormal = -faceNormal;
            }

            faceNormal.Normalize();

            int baseIdx = _vertices.Count;
            _vertices.Add(pa);
            _vertices.Add(pb);
            _vertices.Add(pc);

            _normals.Add(faceNormal);
            _normals.Add(faceNormal);
            _normals.Add(faceNormal);

            _colors.Add(vertexColor);
            _colors.Add(vertexColor);
            _colors.Add(vertexColor);

            _uvs.Add(new Vector2(0f, 0f));
            _uvs.Add(new Vector2(1f, 0f));
            _uvs.Add(new Vector2(0.5f, 1f));

            List<int> tris = _submeshTriangles[submesh];
            tris.Add(baseIdx);
            tris.Add(baseIdx + 1);
            tris.Add(baseIdx + 2);
        }

        public void AddQuadOutward(Vector3 a0, Vector3 a1, Vector3 b1, Vector3 b0, Vector3 interiorCenterLocal, int submesh, Color color)
        {
            Vector3 quadCenter = (a0 + a1 + b1 + b0) * 0.25f;
            Vector3 outwardHint = quadCenter - interiorCenterLocal;
            if (outwardHint.sqrMagnitude < 1e-10f)
                outwardHint = Vector3.up;

            AddTriangleWithHint(a0, a1, b1, outwardHint, submesh, color);
            AddTriangleWithHint(a0, b1, b0, outwardHint, submesh, color);
        }

        public void AddQuadWithNormalHint(Vector3 a0, Vector3 a1, Vector3 b1, Vector3 b0, Vector3 normalHintLocal, int submesh, Color color)
        {
            AddTriangleWithHint(a0, a1, b1, normalHintLocal, submesh, color);
            AddTriangleWithHint(a0, b1, b0, normalHintLocal, submesh, color);
        }

        /// <summary>
        /// Menghubungkan 2 cincin penampang (ringA dan ringB) dengan poligon segiempat flat-shaded.
        /// Jika invertInward = true (mis. dinding dalam lipatan lengan baju), normal diarahkan ke pusat cincin.
        /// </summary>
        public void AddLoftBand(Vector3[] ringA, Vector3[] ringB, int submesh, Color color, bool invertInward)
        {
            int count = ringA.Length;
            Vector3 centerA = ComputeCentroid(ringA);
            Vector3 centerB = ComputeCentroid(ringB);
            Vector3 midCenter = (centerA + centerB) * 0.5f;

            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                Vector3 a0 = ringA[i];
                Vector3 a1 = ringA[next];
                Vector3 b1 = ringB[next];
                Vector3 b0 = ringB[i];

                Vector3 quadMid = (a0 + a1 + b1 + b0) * 0.25f;
                Vector3 radialDir = invertInward ? (midCenter - quadMid) : (quadMid - midCenter);
                if (radialDir.sqrMagnitude < 1e-10f)
                    radialDir = Vector3.forward;

                AddQuadWithNormalHint(a0, a1, b1, b0, radialDir, submesh, color);
            }
        }

        /// <summary>
        /// Menambahkan bidang cincin datar (annulus/rim) di antara dua cincin konsentris (mis. bibir manset atau bibir atas sol sepatu).
        /// </summary>
        public void AddFlatAnnulus(Vector3[] ringOuter, Vector3[] ringInner, Vector3 facingDirectionLocal, int submesh, Color color)
        {
            int count = ringOuter.Length;
            Vector3 outerCenter = ComputeCentroid(ringOuter);
            Vector3 innerCenter = ComputeCentroid(ringInner);
            Vector3 midCenter = (outerCenter + innerCenter) * 0.5f;

            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                Vector3 quadMid = (ringOuter[i] + ringOuter[next] + ringInner[next] + ringInner[i]) * 0.25f;
                Vector3 radialOut = (quadMid - midCenter).normalized;
                // Kombinasikan arah hadap aksial dengan sedikit arah radial luar agar bibir miring tetap konsisten
                Vector3 hint = (facingDirectionLocal.normalized + (radialOut * 0.35f)).normalized;
                AddQuadWithNormalHint(ringOuter[i], ringOuter[next], ringInner[next], ringInner[i], hint, submesh, color);
            }
        }

        /// <summary>
        /// Menutup ujung cincin poligon menggunakan kipas segitiga ke titik pusatnya.
        /// </summary>
        public void AddCap(Vector3[] ring, Vector3 capOutwardNormalLocal, int submesh, Color color)
        {
            Vector3 center = ComputeCentroid(ring);
            int count = ring.Length;
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                AddTriangleWithHint(center, ring[i], ring[next], capOutwardNormalLocal, submesh, color);
            }
        }

        public Mesh BuildMesh()
        {
            Mesh mesh = new Mesh();
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uvs);

            mesh.subMeshCount = _submeshTriangles.Length;
            for (int s = 0; s < _submeshTriangles.Length; s++)
            {
                mesh.SetTriangles(_submeshTriangles[s], s, false);
            }

            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
