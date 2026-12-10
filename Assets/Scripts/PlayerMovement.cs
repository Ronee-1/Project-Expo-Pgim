using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Penggerak utama karakter First-Person (FPP):
/// - Otomatis menormalkan struktur tabung Body & titik GroundCheck agar sejajar dengan CharacterController
///   (menonaktifkan collider ganda pada child Body dan menjadikannya ShadowsOnly agar tidak menghalangi pandangan bawah).
/// - Pergerakan horizontal selalu sejajar bidang datar (tidak melambat/terangkat saat melihat ke bawah atau ke atas).
/// - Deteksi pijakan tanah memakai kombinasi CharacterController + SphereCast kapsul bawah dilengkapi Coyote Time & Jump Buffer.
/// - Mendukung fisika air & berenang saat masuk ke dalam trigger RiverWater: gravitasi berkurang, kecepatan gerak melambat,
///   serta berenang naik (tombol Lompat / Space) dan turun/menyelam (tombol Jongkok / Ctrl atau C).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    private CharacterController controller;
    private PlayerStats playerStats;
    private Camera _kameraUtama;

    [Header("Kecepatan & Lompatan (Darat)")]
    public float speed = 12f;
    public float sprintMultiplier = 1.55f;
    public float gravity = -9.81f * 2f;
    public float jumpHeight = 3f;

    [Header("Fisika Air & Berenang (RiverWater Trigger)")]
    [Tooltip("Pengali kecepatan gerak mendatar saat berada di dalam air (0.5 = setengah kecepatan darat).")]
    [Range(0.15f, 0.95f)]
    public float waterSpeedMultiplier = 0.50f;
    [Tooltip("Pengali kecepatan tambahan saat menahan Sprint (Shift) ketika berenang di air.")]
    public float waterSprintMultiplier = 1.35f;
    [Tooltip("Gravitasi di dalam air (jauh lebih ringan dibanding gravitasi darat).")]
    public float waterGravity = -3.2f;
    [Tooltip("Batas kecepatan tenggelam pasif maksimum saat diam di dalam air.")]
    public float maxWaterSinkSpeed = 2.2f;
    [Tooltip("Kecepatan berenang naik saat menahan tombol Lompat (Space).")]
    public float swimUpSpeed = 5.2f;
    [Tooltip("Kecepatan berenang turun/menyelam saat menahan tombol Jongkok (Left Ctrl / Right Ctrl / C).")]
    public float swimDownSpeed = 4.6f;
    [Tooltip("Percepatan transisi gerak vertikal saat mulai/berhenti berenang naik atau turun.")]
    public float swimVerticalAcceleration = 18f;
    [Tooltip("Percepatan transisi gerak mendatar di dalam fluida air.")]
    public float waterHorizontalAcceleration = 26f;
    [Tooltip("Tinggi lompatan keluar permukaan air saat berada di tepian atau melompat dari permukaan sungai.")]
    public float waterExitJumpHeight = 1.6f;

    [Header("Efek Visual Bawah Air")]
    [SerializeField] private bool enableUnderwaterFog = true;
    [SerializeField] private Color underwaterFogColor = new Color(0.09f, 0.24f, 0.26f, 1f);
    [SerializeField] private float underwaterFogDensity = 0.045f;

    [Header("Deteksi Tanah (Otomatis Disesuaikan ke Kaki Kapsul)")]
    public Transform groundCheck;
    public float groundDistance = 0.4f;
    public LayerMask groundMask = ~0;

    [Header("Responsivitas Lompat")]
    [SerializeField] private float coyoteTimeDetik = 0.15f;
    [SerializeField] private float jumpBufferDetik = 0.15f;

    private Vector3 velocity;
    private bool isGrounded;
    private bool isMoving;
    private bool isSprinting;

    // Status berada di dalam trigger RiverWater / air
    private readonly HashSet<Collider> _colliderAirTersentuh = new HashSet<Collider>();
    private readonly Collider[] _bufferOverlapAir = new Collider[8];
    private bool _isInWater;
    private bool _sebelumnyaDiAir;
    private bool _mataDiBawahAir;
    private bool _menabrakTebingSamping;
    private float _permukaanAirY = float.NegativeInfinity;
    private float _jedaKeluarAir;
    private Vector3 _kecepatanDatarAir;

    // Cadangan pengaturan fog asli scene sebelum kamera menyelam ke bawah permukaan air
    private bool _fogAsliTersimpan;
    private bool _fogAktifAsli;
    private Color _fogWarnaAsli;
    private FogMode _fogModeAsli;
    private float _fogDensityAsli;
    private bool _fogSedangDiubahBawahAir;

    private float _waktuTerakhirMenapak = -999f;
    private float _waktuTerakhirTekanLompat = -999f;
    private float _jedaSetelahLompat;
    private Vector3 lastPosition;

    // Pelacak langkah kaki (Footsteps), kayuhan renang, & pendaratan
    private bool _sebelumnyaMenapak = true;
    private float _durasiDiUdara;
    private float _puncakKecepatanJatuh;
    private float _progresLangkah = 0.65f;
    private float _waktuDiam;

    private readonly RaycastHit[] _bufferHitTanah = new RaycastHit[8];

    public bool IsGrounded => isGrounded;
    public bool IsMoving => isMoving;
    public bool IsSprinting => isSprinting;
    public bool IsInWater => _isInWater;
    public bool IsSwimming => _isInWater && !isGrounded;
    public bool IsHeadUnderwater => _mataDiBawahAir;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        _kameraUtama = GetComponentInChildren<Camera>();
        RombakDanRapikanStrukturKarakter();
    }

    private void Start()
    {
        if (controller == null) controller = GetComponent<CharacterController>();
        if (_kameraUtama == null) _kameraUtama = GetComponentInChildren<Camera>();

        playerStats = GetComponent<PlayerStats>();
        if (playerStats == null)
        {
            playerStats = gameObject.AddComponent<PlayerStats>();
        }

        PastikanKonfigurasiTriggerRiverWater();
        RombakDanRapikanStrukturKarakter();
        TurunkanKePermukaanTanahAwal();
        lastPosition = transform.position;
    }

    private void OnDisable()
    {
        PulihkanFogAsliJikaPerlu();
        _colliderAirTersentuh.Clear();
        _isInWater = false;
        _sebelumnyaDiAir = false;
        _mataDiBawahAir = false;
    }

    private void OnDestroy()
    {
        PulihkanFogAsliJikaPerlu();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (AdalahColliderTriggerAir(other))
        {
            _colliderAirTersentuh.Add(other);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (AdalahColliderTriggerAir(other))
        {
            _colliderAirTersentuh.Add(other);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other != null)
        {
            _colliderAirTersentuh.Remove(other);
        }
    }

    /// <summary>
    /// Memastikan objek RiverWater di scene benar-benar bersifat cair (Is Trigger = true dengan volume kedalaman air)
    /// serta material air tampak dari dua sisi ketika menyelam.
    /// </summary>
    private static void PastikanKonfigurasiTriggerRiverWater()
    {
        GameObject riverObj = GameObject.Find("RiverWater");
        if (riverObj == null) return;

        int waterLayer = LayerMask.NameToLayer("Water");
        if (waterLayer >= 0)
        {
            riverObj.layer = waterLayer;
        }

        MeshCollider meshCol = riverObj.GetComponent<MeshCollider>();
        if (meshCol != null && !meshCol.convex)
        {
            // MeshCollider cekung (non-convex) tidak mendukung IsTrigger di Unity PhysX;
            // ganti dengan BoxCollider ber-volume dari permukaan air ke dasar sungai.
            Destroy(meshCol);
            BoxCollider box = riverObj.GetComponent<BoxCollider>();
            if (box == null) box = riverObj.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(10f, 20f, 10f);
            box.center = new Vector3(0f, -10f, 0f);
        }
        else
        {
            Collider[] semuaCol = riverObj.GetComponents<Collider>();
            for (int i = 0; i < semuaCol.Length; i++)
            {
                if (semuaCol[i] != null)
                {
                    semuaCol[i].isTrigger = true;
                }
            }
        }

        MeshRenderer mr = riverObj.GetComponent<MeshRenderer>();
        if (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.HasProperty("_Cull"))
        {
            mr.sharedMaterial.SetFloat("_Cull", 0f);
        }
    }

    /// <summary>
    /// Merapikan hierarki karakter warisan (tabung Body yang tergeser di bawah & collider ganda,
    /// rotasi badan yang miring, serta posisi GroundCheck yang terlalu jauh di bawah kapsul).
    /// </summary>
    [ContextMenu("Rapikan Struktur Karakter Player")]
    public void RombakDanRapikanStrukturKarakter()
    {
        if (controller == null) controller = GetComponent<CharacterController>();
        if (controller == null) return;

        // 1. Pastikan root Player selalu berdiri tegak (0 pitch, 0 roll)
        Vector3 euler = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(0f, euler.y, 0f);

        float tinggiKapsul = Mathf.Max(1.0f, controller.height);
        float radiusKapsul = Mathf.Max(0.2f, controller.radius);
        Vector3 pusatKapsul = controller.center;
        float titikKakiLokalY = pusatKapsul.y - (tinggiKapsul * 0.5f);

        // 2. Rapikan objek tabung "Body" agar menyatu tepat dengan CharacterController & tidak punya collider ganda
        Transform bodyTransform = transform.Find("Body");
        if (bodyTransform != null)
        {
            bodyTransform.localPosition = pusatKapsul;
            bodyTransform.localRotation = Quaternion.identity;
            bodyTransform.localScale = new Vector3(radiusKapsul * 2f, tinggiKapsul * 0.5f, radiusKapsul * 2f);

            // Matikan collider pada child Body agar tidak berbenturan dengan CharacterController saat bergerak/menunduk
            Collider[] bodyColliders = bodyTransform.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < bodyColliders.Length; i++)
            {
                bodyColliders[i].enabled = false;
            }

            // Jadikan ShadowsOnly di saat bermain agar tabung tidak menghalangi kamera saat menunduk penuh, namun tetap punya bayangan
            if (Application.isPlaying)
            {
                MeshRenderer[] bodyRenderers = bodyTransform.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < bodyRenderers.Length; i++)
                {
                    bodyRenderers[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }
        }

        // 3. Posisikan GroundCheck tepat di telapak kaki bawah CharacterController
        if (groundCheck == null)
        {
            Transform gc = transform.Find("GroundCheck");
            if (gc == null)
            {
                GameObject gcObj = new GameObject("GroundCheck");
                gcObj.transform.SetParent(transform, false);
                gc = gcObj.transform;
            }
            groundCheck = gc;
        }

        groundCheck.localPosition = new Vector3(pusatKapsul.x, titikKakiLokalY + 0.05f, pusatKapsul.z);
        groundCheck.localRotation = Quaternion.identity;
    }

    private void TurunkanKePermukaanTanahAwal()
    {
        if (controller == null) return;

        float skalaY = Mathf.Abs(transform.lossyScale.y);
        float setengahTinggi = controller.height * 0.5f * skalaY;
        Vector3 pusatDunia = transform.TransformPoint(controller.center);

        // Abaikan trigger (termasuk RiverWater) agar karakter turun menapak permukaan padat sebenarnya
        int hitCount = Physics.RaycastNonAlloc(pusatDunia, Vector3.down, _bufferHitTanah, setengahTinggi + 15f, ~0, QueryTriggerInteraction.Ignore);
        float jarakTerdekat = float.MaxValue;
        Vector3 titikTanah = Vector3.zero;
        bool ketemuTanah = false;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _bufferHitTanah[i].collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;

            if (_bufferHitTanah[i].distance < jarakTerdekat)
            {
                jarakTerdekat = _bufferHitTanah[i].distance;
                titikTanah = _bufferHitTanah[i].point;
                ketemuTanah = true;
            }
        }

        if (ketemuTanah && jarakTerdekat > (setengahTinggi + 0.25f))
        {
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            Vector3 posBaru = transform.position;
            posBaru.y = titikTanah.y + setengahTinggi - (controller.center.y * skalaY) + controller.skinWidth;
            transform.position = posBaru;
            controller.enabled = wasEnabled;
        }
    }

    private void Update()
    {
        if (controller == null || !controller.enabled) return;

        if (!GameMenuController.IsGameplayActive)
        {
            isMoving = false;
            isSprinting = false;
            lastPosition = transform.position;
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Pastikan badan utama tetap tegak lurus walau ada pengaruh luar
        Vector3 currentEuler = transform.eulerAngles;
        if (Mathf.Abs(Mathf.DeltaAngle(currentEuler.x, 0f)) > 0.01f || Mathf.Abs(Mathf.DeltaAngle(currentEuler.z, 0f)) > 0.01f)
        {
            transform.rotation = Quaternion.Euler(0f, currentEuler.y, 0f);
        }

        if (_jedaSetelahLompat > 0f) _jedaSetelahLompat -= dt;
        if (_jedaKeluarAir > 0f) _jedaKeluarAir -= dt;

        // 1. Evaluasi apakah karakter berada di dalam trigger RiverWater beserta tinggi permukaan airnya
        HitungMetrikKapsulDunia(out _, out float kakiDuniaY, out _);
        EvaluasiStatusDiDalamAir(kakiDuniaY);

        // 2. Hitung vektor gerak mendatar (selalu rata dengan bidang horizontal)
        Vector2 inputGerak = BacaInputGerak();
        Vector3 kananDatar = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        Vector3 majuDatar = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

        Vector3 arahGerak = kananDatar * inputGerak.x + majuDatar * inputGerak.y;
        if (arahGerak.sqrMagnitude > 1f)
        {
            arahGerak.Normalize();
        }

        // Tangani transisi saat baru masuk atau baru keluar dari trigger RiverWater
        if (_isInWater && !_sebelumnyaDiAir)
        {
            if (GameAudioManager.Instance != null)
            {
                float impakAir = Mathf.Max(4.5f, Mathf.Abs(velocity.y));
                GameAudioManager.Instance.MainkanMendarat(JenisPermukaanPijakan.Air, impakAir);
            }

            // Redam kecepatan jatuh saat menghantam permukaan air agar melambat alami seperti fluida
            if (velocity.y < -2.2f)
            {
                velocity.y *= 0.32f;
            }

            _kecepatanDatarAir = arahGerak * (speed * Mathf.Clamp(waterSpeedMultiplier, 0.15f, 0.95f));
            _durasiDiUdara = 0f;
            _puncakKecepatanJatuh = 0f;
            _waktuTerakhirTekanLompat = -999f;
        }
        else if (!_isInWater && _sebelumnyaDiAir)
        {
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.MainkanFootstep(JenisPermukaanPijakan.Air, false);
            }
            _durasiDiUdara = 0f;
            _puncakKecepatanJatuh = 0f;
        }
        _sebelumnyaDiAir = _isInWater;

        // 3. Cek apakah kaki menapak permukaan padat (dasar sungai atau tanah daratan)
        isGrounded = (_jedaSetelahLompat <= 0f) && CekMenapakTanah();

        if (_isInWater)
        {
            JalankanFisikaDiDalamAir(dt, arahGerak, kakiDuniaY);
        }
        else
        {
            JalankanFisikaDiDarat(dt, arahGerak);
        }

        PerbaruiEfekBawahAir(dt);
        lastPosition = transform.position;
    }

    private void JalankanFisikaDiDalamAir(float dt, Vector3 arahGerak, float kakiDuniaY)
    {
        bool baruTekanLompat = BacaInputLompat();
        bool tahanBerenangNaik = BacaInputTahanLompat();
        bool tahanBerenangTurun = BacaInputJongkok();

        // 1. Kecepatan gerak mendatar melambat di dalam air (mendukung renang cepat dengan Shift)
        bool inginSprintAir = BacaInputSprint() && arahGerak.sqrMagnitude > 0.01f;
        isSprinting = false;
        float pengaliAir = Mathf.Clamp(waterSpeedMultiplier, 0.15f, 0.95f);
        float kecepatanTargetAir = speed * pengaliAir;

        if (inginSprintAir)
        {
            if (playerStats == null) playerStats = GetComponent<PlayerStats>();
            if (playerStats == null || playerStats.GunakanSprint(dt))
            {
                kecepatanTargetAir *= Mathf.Max(1.05f, waterSprintMultiplier);
                isSprinting = true;
            }
        }

        _kecepatanDatarAir = Vector3.MoveTowards(
            _kecepatanDatarAir,
            arahGerak * kecepatanTargetAir,
            Mathf.Max(4f, waterHorizontalAcceleration) * dt
        );

        // 2. Pergerakan vertikal berenang (Naik = Lompat, Turun = Jongkok, Lepas = Gravitasi Air Berkurang)
        float kedalamanKaki = _permukaanAirY - kakiDuniaY;
        float akselVertikal = Mathf.Max(4f, swimVerticalAcceleration);

        if (tahanBerenangNaik && !tahanBerenangTurun)
        {
            bool dekatPermukaan = kedalamanKaki <= 1.35f;
            bool bisaLoncatKeTepi = dekatPermukaan &&
                                    _jedaKeluarAir <= 0f &&
                                    (isGrounded || _menabrakTebingSamping || baruTekanLompat);

            if (bisaLoncatKeTepi)
            {
                // Dorongan keluar air agar pemain mudah melompat naik ke tebing sungai / dermaga
                float gravDarat = gravity < -0.01f ? gravity : -19.62f;
                velocity.y = Mathf.Sqrt(Mathf.Max(0.4f, waterExitJumpHeight) * -2f * gravDarat);
                isGrounded = false;
                _sebelumnyaMenapak = false;
                _jedaSetelahLompat = 0.14f;
                _jedaKeluarAir = 0.35f;

                if (GameAudioManager.Instance != null)
                {
                    GameAudioManager.Instance.MainkanLompat(JenisPermukaanPijakan.Air);
                }
            }
            else if (kedalamanKaki > 1.15f)
            {
                // Berenang naik dari kedalaman sungai menuju permukaan
                if (isGrounded || velocity.y < 0.8f)
                {
                    velocity.y = Mathf.Max(velocity.y, swimUpSpeed * 0.45f);
                    isGrounded = false;
                    _jedaSetelahLompat = 0.08f;
                }
                velocity.y = Mathf.MoveTowards(velocity.y, Mathf.Max(1f, swimUpSpeed), akselVertikal * dt);
            }
            else
            {
                // Mengapung stabil setinggi dada di permukaan sungai dalam tanpa memantul ke udara
                float targetApung = Mathf.Clamp((kedalamanKaki - 1.10f) * 4.5f, -1.5f, swimUpSpeed * 0.5f);
                velocity.y = Mathf.MoveTowards(velocity.y, targetApung, akselVertikal * dt);
            }
        }
        else if (tahanBerenangTurun && !tahanBerenangNaik)
        {
            // Menyelam / berenang turun menuju dasar sungai
            velocity.y = Mathf.MoveTowards(velocity.y, -Mathf.Max(1f, swimDownSpeed), akselVertikal * dt);
            if (isGrounded && velocity.y < -1.2f)
            {
                velocity.y = -1.2f;
            }
        }
        else if (tahanBerenangNaik && tahanBerenangTurun)
        {
            // Menahan posisi kedalaman (hover di dalam air) bila kedua tombol ditekan bersamaan
            velocity.y = Mathf.MoveTowards(velocity.y, 0f, akselVertikal * dt);
        }
        else
        {
            // Gravitasi air berkurang dengan batas kecepatan tenggelam halus seperti berada di fluida cair
            float gravAir = -Mathf.Abs(waterGravity);
            if (velocity.y > 0f)
            {
                velocity.y = Mathf.MoveTowards(velocity.y, 0f, (Mathf.Abs(gravAir) + akselVertikal * 0.45f) * dt);
            }
            else
            {
                velocity.y = Mathf.MoveTowards(velocity.y, -Mathf.Max(0.2f, maxWaterSinkSpeed), Mathf.Abs(gravAir) * dt);
            }

            if (isGrounded && velocity.y < -0.8f)
            {
                velocity.y = -0.8f;
            }
        }

        // 3. Gerakkan CharacterController
        Vector3 gerakTotalAir = _kecepatanDatarAir + new Vector3(0f, velocity.y, 0f);
        CollisionFlags flags = controller.Move(gerakTotalAir * dt);

        _menabrakTebingSamping = (flags & CollisionFlags.Sides) != 0 && arahGerak.sqrMagnitude > 0.05f;

        if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f)
        {
            velocity.y = -0.5f;
        }

        if ((flags & CollisionFlags.Below) != 0 && _jedaSetelahLompat <= 0f)
        {
            isGrounded = true;
            _waktuTerakhirMenapak = Time.time;
        }
        _sebelumnyaMenapak = isGrounded;

        // 4. Status gerak & efek suara kecipak air saat berjalan di sungai atau berenang
        Vector3 deltaPenuh = transform.position - lastPosition;
        Vector3 deltaDatar = new Vector3(deltaPenuh.x, 0f, deltaPenuh.z);
        float lajuDatar = deltaDatar.magnitude / dt;
        float lajuTotalAir = deltaPenuh.magnitude / dt;

        isMoving = lajuTotalAir > 0.55f;

        if (isMoving)
        {
            _waktuDiam = 0f;
            float acuanAir = Mathf.Max(1f, speed * pengaliAir);
            float rasioKayuh = Mathf.Clamp(lajuTotalAir / acuanAir, 0.50f, 1.85f);
            float intervalKayuh = isSprinting ? 0.52f : 0.62f;
            _progresLangkah += (rasioKayuh / intervalKayuh) * dt;

            if (_progresLangkah >= 1f)
            {
                _progresLangkah -= 1f;
                if (_progresLangkah > 0.5f) _progresLangkah = 0f;

                if (GameAudioManager.Instance != null)
                {
                    GameAudioManager.Instance.MainkanFootstep(JenisPermukaanPijakan.Air, isSprinting || lajuDatar > acuanAir * 1.1f);
                }
            }
        }
        else
        {
            _waktuDiam += dt;
            if (_waktuDiam > 0.30f)
            {
                _progresLangkah = 0.68f;
            }
        }
    }

    private void JalankanFisikaDiDarat(float dt, Vector3 arahGerak)
    {
        _menabrakTebingSamping = false;

        if (isGrounded)
        {
            if (!_sebelumnyaMenapak && _durasiDiUdara > 0.16f && _puncakKecepatanJatuh > 3.2f)
            {
                if (GameAudioManager.Instance != null)
                {
                    JenisPermukaanPijakan pijakanDarat = GameAudioManager.Instance.DeteksiPermukaanDiBawah(transform);
                    GameAudioManager.Instance.MainkanMendarat(pijakanDarat, _puncakKecepatanJatuh);
                }
                _progresLangkah = 0.25f;
            }

            _durasiDiUdara = 0f;
            _puncakKecepatanJatuh = 0f;
            _waktuTerakhirMenapak = Time.time;
            if (velocity.y < 0f)
            {
                velocity.y = -2.5f;
            }
        }
        else
        {
            _durasiDiUdara += dt;
            if (velocity.y < 0f)
            {
                _puncakKecepatanJatuh = Mathf.Max(_puncakKecepatanJatuh, -velocity.y);
            }
        }
        _sebelumnyaMenapak = isGrounded;

        // Rekam input lompat (Jump Buffer)
        if (BacaInputLompat())
        {
            _waktuTerakhirTekanLompat = Time.time;
        }

        // Cek Sprint & konsumsi stamina pada PlayerStats
        bool inginSprint = BacaInputSprint() && arahGerak.sqrMagnitude > 0.01f;
        isSprinting = false;
        float kecepatanSaatIni = speed;

        if (inginSprint)
        {
            if (playerStats == null) playerStats = GetComponent<PlayerStats>();
            if (playerStats == null || playerStats.GunakanSprint(dt))
            {
                kecepatanSaatIni = speed * Mathf.Max(1.05f, sprintMultiplier);
                isSprinting = true;
            }
        }

        _kecepatanDatarAir = arahGerak * kecepatanSaatIni;

        // Eksekusi Lompat bila berada di tanah (atau dalam Coyote Time) & tombol Jump baru ditekan
        bool masihBisaCoyote = (Time.time - _waktuTerakhirMenapak) <= coyoteTimeDetik;
        bool adaPermintaanLompat = (Time.time - _waktuTerakhirTekanLompat) <= jumpBufferDetik;

        if (adaPermintaanLompat && masihBisaCoyote)
        {
            if (GameAudioManager.Instance != null)
            {
                JenisPermukaanPijakan pijakanLompat = GameAudioManager.Instance.DeteksiPermukaanDiBawah(transform);
                GameAudioManager.Instance.MainkanLompat(pijakanLompat);
            }

            float gravNegatif = gravity < -0.01f ? gravity : -19.62f;
            velocity.y = Mathf.Sqrt(Mathf.Max(0.2f, jumpHeight) * -2f * gravNegatif);

            isGrounded = false;
            _sebelumnyaMenapak = false;
            _waktuTerakhirMenapak = -999f;
            _waktuTerakhirTekanLompat = -999f;
            _jedaSetelahLompat = 0.10f;
            _progresLangkah = 0f;
        }

        // Terapkan gravitasi darat & gerakkan CharacterController dalam satu panggilan terpadu per frame
        velocity.y += gravity * dt;

        Vector3 gerakTotal = (arahGerak * kecepatanSaatIni) + new Vector3(0f, velocity.y, 0f);
        CollisionFlags flags = controller.Move(gerakTotal * dt);

        // Jika kepala membentur langit-langit rumah, hentikan dorongan naik
        if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f)
        {
            velocity.y = -1f;
        }

        if ((flags & CollisionFlags.Below) != 0 && _jedaSetelahLompat <= 0f)
        {
            isGrounded = true;
            _waktuTerakhirMenapak = Time.time;
        }

        Vector3 deltaPosisi = transform.position - lastPosition;
        deltaPosisi.y = 0f;
        float jarakDatar = deltaPosisi.magnitude;
        isMoving = isGrounded && (jarakDatar / dt) > 0.65f;

        // Pemicu suara langkah kaki (Footsteps) selaras kecepatan jalan & sprint serta jenis permukaan
        if (isMoving)
        {
            _waktuDiam = 0f;
            float kecepatanAktual = jarakDatar / dt;
            float rasioGerak = Mathf.Clamp(kecepatanAktual / Mathf.Max(1f, speed), 0.45f, 2.0f);
            float intervalDasar = isSprinting ? 0.44f : 0.46f;
            _progresLangkah += (rasioGerak / intervalDasar) * dt;

            if (_progresLangkah >= 1f)
            {
                _progresLangkah -= 1f;
                if (_progresLangkah > 0.5f) _progresLangkah = 0f;

                if (GameAudioManager.Instance != null)
                {
                    JenisPermukaanPijakan permukaan = GameAudioManager.Instance.DeteksiPermukaanDiBawah(transform);
                    GameAudioManager.Instance.MainkanFootstep(permukaan, isSprinting);
                }
            }
        }
        else
        {
            _waktuDiam += dt;
            if (_waktuDiam > 0.28f)
            {
                // Siapkan langkah pertama agar responsif begitu pemain mulai melangkah kembali
                _progresLangkah = 0.68f;
            }
        }
    }

    private void EvaluasiStatusDiDalamAir(float kakiDuniaY)
    {
        float skalaY = Mathf.Abs(transform.lossyScale.y);
        float skalaXZ = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
        float radiusDunia = Mathf.Max(0.15f, controller.radius * skalaXZ * 0.92f);
        float setengahTinggi = Mathf.Max(radiusDunia, controller.height * 0.5f * skalaY);
        Vector3 pusatDunia = transform.TransformPoint(controller.center);

        Vector3 titikBawah = pusatDunia + Vector3.down * Mathf.Max(0f, setengahTinggi - radiusDunia);
        Vector3 titikAtas = pusatDunia + Vector3.up * Mathf.Max(0f, setengahTinggi - radiusDunia);

        float permukaanTertinggi = float.NegativeInfinity;
        bool ditemukanTriggerAir = false;

        // 1. Cek overlap kapsul langsung dengan semua trigger air (akurat walau karakter berdiri diam)
        int jumlahOverlap = Physics.OverlapCapsuleNonAlloc(
            titikBawah,
            titikAtas,
            radiusDunia,
            _bufferOverlapAir,
            ~0,
            QueryTriggerInteraction.Collide
        );

        for (int i = 0; i < jumlahOverlap; i++)
        {
            Collider col = _bufferOverlapAir[i];
            if (!AdalahColliderTriggerAir(col)) continue;

            ditemukanTriggerAir = true;
            float atasAir = col.bounds.max.y;
            if (atasAir > permukaanTertinggi)
            {
                permukaanTertinggi = atasAir;
            }
        }

        // 2. Sinkronkan juga dengan daftar OnTriggerEnter/Stay bila kapsul masih berada di dalam bounds trigger
        if (_colliderAirTersentuh.Count > 0)
        {
            Bounds boundsKapsul = controller.bounds;
            List<Collider> kadaluarsa = null;

            foreach (Collider col in _colliderAirTersentuh)
            {
                if (!AdalahColliderTriggerAir(col) || !col.bounds.Intersects(boundsKapsul))
                {
                    if (kadaluarsa == null) kadaluarsa = new List<Collider>();
                    kadaluarsa.Add(col);
                    continue;
                }

                ditemukanTriggerAir = true;
                float atasAir = col.bounds.max.y;
                if (atasAir > permukaanTertinggi)
                {
                    permukaanTertinggi = atasAir;
                }
            }

            if (kadaluarsa != null)
            {
                for (int i = 0; i < kadaluarsa.Count; i++)
                {
                    _colliderAirTersentuh.Remove(kadaluarsa[i]);
                }
            }
        }

        if (!ditemukanTriggerAir)
        {
            _isInWater = false;
            _permukaanAirY = float.NegativeInfinity;
            return;
        }

        _permukaanAirY = permukaanTertinggi;
        float kedalamanKaki = _permukaanAirY - kakiDuniaY;
        float ambangKaki = _isInWater ? 0.02f : 0.08f;
        _isInWater = kedalamanKaki >= ambangKaki;
    }

    private void PerbaruiEfekBawahAir(float dt)
    {
        if (_kameraUtama == null)
        {
            _kameraUtama = GetComponentInChildren<Camera>();
            if (_kameraUtama == null) _kameraUtama = Camera.main;
        }

        bool kameraDiBawahPermukaan = _isInWater &&
                                      _kameraUtama != null &&
                                      _kameraUtama.transform.position.y < (_permukaanAirY - 0.06f);
        _mataDiBawahAir = kameraDiBawahPermukaan;

        if (!enableUnderwaterFog)
        {
            PulihkanFogAsliJikaPerlu();
            return;
        }

        if (kameraDiBawahPermukaan)
        {
            if (!_fogAsliTersimpan)
            {
                _fogAktifAsli = RenderSettings.fog;
                _fogWarnaAsli = RenderSettings.fogColor;
                _fogModeAsli = RenderSettings.fogMode;
                _fogDensityAsli = RenderSettings.fogDensity;
                _fogAsliTersimpan = true;
            }

            _fogSedangDiubahBawahAir = true;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            float lajuLerp = 1f - Mathf.Exp(-10f * dt);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, underwaterFogColor, lajuLerp);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, underwaterFogDensity, lajuLerp);
        }
        else
        {
            PulihkanFogAsliJikaPerlu();
        }
    }

    private void PulihkanFogAsliJikaPerlu()
    {
        if (!_fogSedangDiubahBawahAir || !_fogAsliTersimpan) return;

        RenderSettings.fog = _fogAktifAsli;
        RenderSettings.fogColor = _fogWarnaAsli;
        RenderSettings.fogMode = _fogModeAsli;
        RenderSettings.fogDensity = _fogDensityAsli;
        _fogSedangDiubahBawahAir = false;
    }

    private void HitungMetrikKapsulDunia(out Vector3 pusatDunia, out float kakiDuniaY, out float kepalaDuniaY)
    {
        float skalaY = Mathf.Abs(transform.lossyScale.y);
        float setengahTinggi = Mathf.Max(0.5f, controller.height * 0.5f * skalaY);
        pusatDunia = transform.TransformPoint(controller.center);
        kakiDuniaY = pusatDunia.y - setengahTinggi;
        kepalaDuniaY = pusatDunia.y + setengahTinggi;
    }

    private static bool AdalahColliderTriggerAir(Collider col)
    {
        if (col == null || !col.enabled || !col.isTrigger) return false;
        if (!col.gameObject.activeInHierarchy) return false;

        if (col.gameObject.layer == 4) return true; // Layer "Water"

        string nama = col.gameObject.name;
        return nama.IndexOf("RiverWater", StringComparison.OrdinalIgnoreCase) >= 0 ||
               nama.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private bool CekMenapakTanah()
    {
        if (controller.isGrounded)
            return true;

        float skalaY = Mathf.Abs(transform.lossyScale.y);
        float skalaXZ = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));

        float radiusUji = Mathf.Max(0.15f, controller.radius * skalaXZ * 0.88f);
        float setengahTinggi = Mathf.Max(radiusUji, controller.height * 0.5f * skalaY);
        Vector3 pusatDunia = transform.TransformPoint(controller.center);

        // Mulai SphereCast sedikit di atas ujung bawah kapsul mengarah lurus ke bawah (Vector3.down)
        Vector3 asalSphere = pusatDunia + Vector3.down * (setengahTinggi - radiusUji - 0.12f);
        float jarakCast = 0.12f + Mathf.Max(0.18f, groundDistance * 0.65f) + controller.skinWidth;

        int jumlahHit = Physics.SphereCastNonAlloc(
            asalSphere,
            radiusUji,
            Vector3.down,
            _bufferHitTanah,
            jarakCast,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < jumlahHit; i++)
        {
            Collider col = _bufferHitTanah[i].collider;
            if (col == null) continue;
            // Abaikan collider milik karakter sendiri atau alat yang dipegang
            if (col.transform.IsChildOf(transform)) continue;

            // Pastikan permukaan cukup landai untuk dipijak
            if (_bufferHitTanah[i].normal.y >= 0.45f)
            {
                return true;
            }
        }

        return false;
    }

    private static Vector2 BacaInputGerak()
    {
        float x = Input.GetAxisRaw("Horizontal");
        float z = Input.GetAxisRaw("Vertical");

#if ENABLE_INPUT_SYSTEM
        if (Mathf.Abs(x) < 0.001f && Mathf.Abs(z) < 0.001f && Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) z -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) z += 1f;
        }
#endif
        return new Vector2(x, z);
    }

    private static bool BacaInputSprint()
    {
        bool ditekan = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#if ENABLE_INPUT_SYSTEM
        if (!ditekan && Keyboard.current != null)
        {
            ditekan = Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed;
        }
#endif
        return ditekan;
    }

    private static bool BacaInputLompat()
    {
        bool lompat = Input.GetButtonDown("Jump") || Input.GetKeyDown(KeyCode.Space);
#if ENABLE_INPUT_SYSTEM
        if (!lompat && Keyboard.current != null)
        {
            lompat = Keyboard.current.spaceKey.wasPressedThisFrame;
        }
#endif
        return lompat;
    }

    private static bool BacaInputTahanLompat()
    {
        bool tahan = Input.GetButton("Jump") || Input.GetKey(KeyCode.Space);
#if ENABLE_INPUT_SYSTEM
        if (!tahan && Keyboard.current != null)
        {
            tahan = Keyboard.current.spaceKey.isPressed;
        }
#endif
        return tahan;
    }

    private static bool BacaInputJongkok()
    {
        bool jongkok = Input.GetKey(KeyCode.LeftControl) ||
                       Input.GetKey(KeyCode.RightControl) ||
                       Input.GetKey(KeyCode.C);
#if ENABLE_INPUT_SYSTEM
        if (!jongkok && Keyboard.current != null)
        {
            jongkok = Keyboard.current.leftCtrlKey.isPressed ||
                      Keyboard.current.rightCtrlKey.isPressed ||
                      Keyboard.current.cKey.isPressed;
        }
#endif
        return jongkok;
    }
}
