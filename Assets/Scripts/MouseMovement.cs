using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Sistem rotasi kamera First-Person (FPP) yang memisahkan sumbu putar secara bersih:
/// - Rotasi Kiri/Kanan (Yaw / Sumbu Y)  -> diterapkan HANYA pada badan utama Player agar kapsul/tabung
///   karakter selalu berdiri tegak lurus (tidak pernah ikut miring saat menunduk atau mendongak).
/// - Rotasi Atas/Bawah (Pitch / Sumbu X) -> diterapkan HANYA pada Main Camera.
/// </summary>
public class MouseMovement : MonoBehaviour
{
    [Header("Sensitivitas & Batas Sudut Pandang")]
    public float mouseSensitivity = 500f;
    public float topClamp = -89f;
    public float bottomClamp = 89f;

    [Header("Referensi Otomatis (Opsional)")]
    [SerializeField] private Transform playerBody;
    [SerializeField] private Transform cameraTransform;

    private float xRotation = 0f;
    private float yRotation = 0f;
    private float _offsetPitchEfek = 0f;
    private float _offsetRollEfek = 0f;

    public void SetOffsetEfekKamera(float pitchDerajat, float rollDerajat)
    {
        _offsetPitchEfek = Mathf.Clamp(pitchDerajat, -12f, 12f);
        _offsetRollEfek = Mathf.Clamp(rollDerajat, -8f, 8f);
    }

    private void Awake()
    {
        ResolveTransforms();
        NormalisasiRotasiAwal();
        mouseSensitivity = GameSettings.MouseSensitivity;
    }

    private void OnEnable()
    {
        GameSettings.OnSettingsChanged -= SinkronkanSensitivitas;
        GameSettings.OnSettingsChanged += SinkronkanSensitivitas;
        SinkronkanSensitivitas();
    }

    private void OnDisable()
    {
        GameSettings.OnSettingsChanged -= SinkronkanSensitivitas;
    }

    private void Start()
    {
        mouseSensitivity = GameSettings.MouseSensitivity;
        if (GameMenuController.IsGameplayActive)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        ResolveTransforms();
    }

    private void SinkronkanSensitivitas()
    {
        mouseSensitivity = GameSettings.MouseSensitivity;
    }

    private void Update()
    {
        if (!GameMenuController.IsGameplayActive || PlayerInventorySystem.IsInventoryOpen)
            return;

        if (playerBody == null || cameraTransform == null)
        {
            ResolveTransforms();
            if (playerBody == null || cameraTransform == null) return;
        }

        Vector2 mouseInput = BacaInputMouse();
        float faktorAds = PlayerHotbar.Instance != null
            ? Mathf.Lerp(1f, 0.45f, PlayerHotbar.Instance.ProgresBidikTranquilizer)
            : 1f;
        float mouseX = mouseInput.x * mouseSensitivity * faktorAds * Time.deltaTime;
        float mouseY = mouseInput.y * mouseSensitivity * faktorAds * Time.deltaTime;

        float minPitch = Mathf.Min(topClamp, bottomClamp);
        float maxPitch = Mathf.Max(topClamp, bottomClamp);
        minPitch = Mathf.Max(-89.5f, minPitch);
        maxPitch = Mathf.Min(89.5f, maxPitch);

        xRotation = Mathf.Clamp(xRotation - mouseY, minPitch, maxPitch);
        yRotation += mouseX;

        // Badan karakter HANYA berputar horizontal (tetap 100% tegak lurus terhadap tanah)
        playerBody.rotation = Quaternion.Euler(0f, yRotation, 0f);

        // Kamera HANYA menunduk / mendongak secara lokal (+ offset efek batuk / pening dekat api)
        cameraTransform.localRotation = Quaternion.Euler(
            Mathf.Clamp(xRotation + _offsetPitchEfek, -89.5f, 89.5f),
            0f,
            _offsetRollEfek
        );
    }

    public void ResolveTransforms()
    {
        if (playerBody == null)
        {
            CharacterController cc = GetComponent<CharacterController>();
            if (cc == null) cc = GetComponentInParent<CharacterController>();
            playerBody = cc != null ? cc.transform : transform;
        }

        if (cameraTransform == null)
        {
            Camera cam = playerBody.GetComponentInChildren<Camera>();
            if (cam == null) cam = Camera.main;
            if (cam != null) cameraTransform = cam.transform;
        }
    }

    public void SinkronkanRotasiDariTransform()
    {
        ResolveTransforms();
        NormalisasiRotasiAwal();
    }

    private void NormalisasiRotasiAwal()
    {
        if (playerBody != null)
        {
            yRotation = playerBody.eulerAngles.y;
            // Pastikan badan Player tegak lurus sejak frame pertama
            playerBody.rotation = Quaternion.Euler(0f, yRotation, 0f);
        }

        if (cameraTransform != null)
        {
            float camPitch = cameraTransform.localEulerAngles.x;
            if (camPitch > 180f) camPitch -= 360f;
            xRotation = Mathf.Clamp(camPitch, -89f, 89f);
            cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        }
    }

    private static Vector2 BacaInputMouse()
    {
        float mx = Input.GetAxis("Mouse X");
        float my = Input.GetAxis("Mouse Y");

#if ENABLE_INPUT_SYSTEM
        if (Mathf.Abs(mx) < 0.0001f && Mathf.Abs(my) < 0.0001f && Mouse.current != null)
        {
            Vector2 delta = Mouse.current.delta.ReadValue() * 0.05f;
            mx = delta.x;
            my = delta.y;
        }
#endif

        return new Vector2(mx, my);
    }
}
