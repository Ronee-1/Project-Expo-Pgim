using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Penggerak utama karakter First-Person (FPP) yang telah dirombak bersih:
/// - Otomatis menormalkan struktur tabung Body & titik GroundCheck agar sejajar dengan CharacterController
///   (menonaktifkan collider ganda pada child Body dan menjadikannya ShadowsOnly agar tidak menghalangi pandangan bawah).
/// - Pergerakan horizontal selalu sejajar bidang datar (tidak melambat/terangkat saat melihat ke bawah atau ke atas).
/// - Deteksi pijakan tanah memakai kombinasi CharacterController + SphereCast kapsul bawah (mendukung semua layer Terrain,
///   jembatan, dan rumah) dilengkapi Coyote Time & Jump Buffer sehingga lompat selalu responsif di segala arah pandang.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    private CharacterController controller;
    private PlayerStats playerStats;

    [Header("Kecepatan & Lompatan")]
    public float speed = 12f;
    public float sprintMultiplier = 1.55f;
    public float gravity = -9.81f * 2f;
    public float jumpHeight = 3f;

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

    private float _waktuTerakhirMenapak = -999f;
    private float _waktuTerakhirTekanLompat = -999f;
    private float _jedaSetelahLompat;
    private Vector3 lastPosition;

    // Pelacak langkah kaki (Footsteps) & pendaratan
    private bool _sebelumnyaMenapak = true;
    private float _durasiDiUdara;
    private float _puncakKecepatanJatuh;
    private float _progresLangkah = 0.65f;
    private float _waktuDiam;

    private readonly RaycastHit[] _bufferHitTanah = new RaycastHit[8];

    public bool IsGrounded => isGrounded;
    public bool IsMoving => isMoving;
    public bool IsSprinting => isSprinting;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        RombakDanRapikanStrukturKarakter();
    }

    private void Start()
    {
        if (controller == null) controller = GetComponent<CharacterController>();

        playerStats = GetComponent<PlayerStats>();
        if (playerStats == null)
        {
            playerStats = gameObject.AddComponent<PlayerStats>();
        }

        RombakDanRapikanStrukturKarakter();
        TurunkanKePermukaanTanahAwal();
        lastPosition = transform.position;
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

        // Jika di scene posisi awal Player melayang beberapa meter di atas tanah (akibat offset tabung lama),
        // turunkan kaki tepat menyentuh permukaan tanah secara halus di awal mulai.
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

        if (_jedaSetelahLompat > 0f)
        {
            _jedaSetelahLompat -= dt;
        }

        // 1. Cek apakah kaki menapak tanah (tidak terpengaruh arah menunduk kamera sama sekali)
        isGrounded = (_jedaSetelahLompat <= 0f) && CekMenapakTanah();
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

        // 2. Rekam input lompat (Jump Buffer)
        if (BacaInputLompat())
        {
            _waktuTerakhirTekanLompat = Time.time;
        }

        // 3. Hitung vektor gerak mendatar (selalu rata dengan tanah)
        Vector2 inputGerak = BacaInputGerak();
        Vector3 kananDatar = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        Vector3 majuDatar = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

        Vector3 arahGerak = kananDatar * inputGerak.x + majuDatar * inputGerak.y;
        if (arahGerak.sqrMagnitude > 1f)
        {
            arahGerak.Normalize();
        }

        // 4. Cek Sprint & konsumsi stamina pada PlayerStats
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

        // 5. Eksekusi Lompat bila berada di tanah (atau dalam Coyote Time) & tombol Jump baru ditekan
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

        // 6. Terapkan gravitasi & gerakkan CharacterController dalam SATU panggilan terpadu per frame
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
        lastPosition = transform.position;

        // 7. Pemicu suara langkah kaki (Footsteps) selaras kecepatan jalan & sprint serta jenis permukaan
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
}
