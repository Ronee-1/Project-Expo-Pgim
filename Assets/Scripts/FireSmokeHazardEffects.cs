using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Mengelola efek visual & kamera saat pemain berada di dekat api / kepulan asap:
/// 1. Pandangan buram (URP Gaussian DepthOfField, ChromaticAberration, LensDistortion, Vignette, & ColorAdjustments).
/// 2. Getaran & hentakan kamera saat pemain terbatuk (pitch recoil + roll wobble + FOV pulse).
/// </summary>
[DisallowMultipleComponent]
public class FireSmokeHazardEffects : MonoBehaviour
{
    public static FireSmokeHazardEffects Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    private PlayerStats _playerStats;
    private MouseMovement _mouseMovement;
    private Camera _kameraUtama;
    private float _fovDasar = 60f;
    private bool _fovDasarTersimpan;

    private GameObject _volumeObj;
    private Volume _volume;
    private VolumeProfile _profileRuntime;
    private DepthOfField _dof;
    private ChromaticAberration _chromatic;
    private LensDistortion _lensDistortion;
    private Vignette _vignette;
    private ColorAdjustments _colorAdjustments;

    private float _pitchSaatIni;
    private float _rollSaatIni;

    public static FireSmokeHazardEffects PastikanTersedia(GameObject playerObj)
    {
        if (playerObj == null) return null;
        FireSmokeHazardEffects fx = playerObj.GetComponent<FireSmokeHazardEffects>();
        if (fx == null)
        {
            fx = playerObj.AddComponent<FireSmokeHazardEffects>();
        }
        return fx;
    }

    private void Awake()
    {
        if (Instance == null || Instance == this)
        {
            Instance = this;
        }
        ResolveReferences();
        BangunVolumePostProcessingRuntime();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (_mouseMovement != null)
        {
            _mouseMovement.SetOffsetEfekKamera(0f, 0f);
        }
        if (_kameraUtama != null && _fovDasarTersimpan)
        {
            _kameraUtama.fieldOfView = _fovDasar;
        }
        if (_profileRuntime != null)
        {
            Destroy(_profileRuntime);
            _profileRuntime = null;
        }
        if (_volumeObj != null)
        {
            Destroy(_volumeObj);
            _volumeObj = null;
        }
    }

    public void ResetEfek()
    {
        _pitchSaatIni = 0f;
        _rollSaatIni = 0f;
        if (_mouseMovement != null)
        {
            _mouseMovement.SetOffsetEfekKamera(0f, 0f);
        }
        if (_kameraUtama != null && _fovDasarTersimpan)
        {
            _kameraUtama.fieldOfView = _fovDasar;
        }
        NonaktifkanPostProcessing();
    }

    private void Update()
    {
        ResolveReferences();
        if (_volume == null)
        {
            BangunVolumePostProcessingRuntime();
        }

        if (!GameMenuController.IsGameplayActive || _playerStats == null || _playerStats.IsMati)
        {
            NonaktifkanPostProcessing();
            PulihkanKameraHalus(Time.unscaledDeltaTime);
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float buram = _playerStats.IntensitasPandanganBuram;
        float batuk = _playerStats.IntensitasBatukSaatIni;
        bool kenaPanas = _playerStats.SedangTerkenaPanasApi;

        // 1. Efek Pandangan Buram via URP Post-Processing Volume
        if (_volume != null && _dof != null)
        {
            if (buram > 0.008f)
            {
                _volume.weight = 1f;

                _dof.active = true;
                _dof.mode.value = DepthOfFieldMode.Gaussian;
                float kurva = Mathf.Pow(buram, 0.70f);
                _dof.gaussianStart.value = Mathf.Lerp(14f, 0.15f, kurva);
                _dof.gaussianEnd.value = Mathf.Lerp(26f, 1.75f, kurva);
                _dof.gaussianMaxRadius.value = Mathf.Lerp(0.55f, 1.50f, buram);

                if (_chromatic != null)
                {
                    _chromatic.active = true;
                    _chromatic.intensity.value = Mathf.Clamp01(Mathf.Lerp(0f, 0.42f, buram) + batuk * 0.14f);
                }

                if (_lensDistortion != null)
                {
                    _lensDistortion.active = true;
                    _lensDistortion.intensity.value = Mathf.Clamp(
                        (-0.11f * buram) + Mathf.Sin(Time.time * 4.2f) * 0.045f * buram - batuk * 0.07f,
                        -0.45f,
                        0.45f
                    );
                }

                if (_vignette != null)
                {
                    _vignette.active = true;
                    _vignette.color.value = Color.Lerp(
                        new Color(0.10f, 0.09f, 0.08f),
                        new Color(0.55f, 0.16f, 0.04f),
                        kenaPanas ? 0.85f : _playerStats.IntensitasDekatApi * 0.55f
                    );
                    _vignette.intensity.value = Mathf.Clamp01(Mathf.Lerp(0f, 0.42f, buram) + batuk * 0.08f);
                    _vignette.smoothness.value = 0.50f;
                }

                if (_colorAdjustments != null)
                {
                    _colorAdjustments.active = true;
                    _colorAdjustments.saturation.value = Mathf.Lerp(0f, -24f, buram);
                    _colorAdjustments.colorFilter.value = Color.Lerp(Color.white, new Color(1f, 0.91f, 0.82f), buram * 0.45f);
                }
            }
            else
            {
                NonaktifkanPostProcessing();
            }
        }

        // 2. Efek Hentakan Batuk & Goyangan Pening pada Kamera
        if (PlayerInventorySystem.IsInventoryOpen)
        {
            PulihkanKameraHalus(dt);
            return;
        }

        float targetPitch = (batuk * 4.2f) + (Mathf.Sin(Time.time * 2.1f) * 0.7f * buram);
        float targetRoll = (Mathf.Sin(Time.time * 13f) * 1.4f * batuk) + (Mathf.Sin(Time.time * 1.65f) * 1.15f * buram);

        float faktor = 1f - Mathf.Exp(-14f * dt);
        _pitchSaatIni = Mathf.Lerp(_pitchSaatIni, targetPitch, faktor);
        _rollSaatIni = Mathf.Lerp(_rollSaatIni, targetRoll, faktor);

        if (_mouseMovement != null)
        {
            _mouseMovement.SetOffsetEfekKamera(_pitchSaatIni, _rollSaatIni);
        }

        if (_kameraUtama != null && _fovDasarTersimpan)
        {
            float progresAds = PlayerHotbar.Instance != null ? PlayerHotbar.Instance.ProgresBidikTranquilizer : 0f;
            float fovBase = Mathf.Max(28f, _fovDasar - (progresAds * 22f));
            float targetFov = fovBase - (batuk * 1.6f) + (Mathf.Sin(Time.time * 2.4f) * 0.6f * buram);
            _kameraUtama.fieldOfView = Mathf.Lerp(_kameraUtama.fieldOfView, targetFov, 1f - Mathf.Exp(-14f * dt));
        }
    }

    private void PulihkanKameraHalus(float dt)
    {
        if (dt <= 0f) dt = 0.016f;
        float faktor = 1f - Mathf.Exp(-12f * dt);
        _pitchSaatIni = Mathf.Lerp(_pitchSaatIni, 0f, faktor);
        _rollSaatIni = Mathf.Lerp(_rollSaatIni, 0f, faktor);
        if (_mouseMovement != null)
        {
            _mouseMovement.SetOffsetEfekKamera(_pitchSaatIni, _rollSaatIni);
        }
        if (_kameraUtama != null && _fovDasarTersimpan)
        {
            _kameraUtama.fieldOfView = Mathf.Lerp(_kameraUtama.fieldOfView, _fovDasar, faktor);
        }
    }

    private void NonaktifkanPostProcessing()
    {
        if (_volume != null) _volume.weight = 0f;
        if (_dof != null) _dof.active = false;
        if (_chromatic != null) _chromatic.active = false;
        if (_lensDistortion != null) _lensDistortion.active = false;
        if (_vignette != null) _vignette.active = false;
        if (_colorAdjustments != null) _colorAdjustments.active = false;
    }

    private void ResolveReferences()
    {
        if (_playerStats == null) _playerStats = GetComponent<PlayerStats>();
        if (_mouseMovement == null) _mouseMovement = GetComponentInChildren<MouseMovement>();
        if (_kameraUtama == null)
        {
            _kameraUtama = GetComponentInChildren<Camera>();
            if (_kameraUtama == null) _kameraUtama = Camera.main;
        }

        if (_kameraUtama != null)
        {
            if (!_fovDasarTersimpan)
            {
                _fovDasar = _kameraUtama.fieldOfView;
                _fovDasarTersimpan = true;
            }
            UniversalAdditionalCameraData urpCam = _kameraUtama.GetUniversalAdditionalCameraData();
            if (urpCam != null && !urpCam.renderPostProcessing)
            {
                urpCam.renderPostProcessing = true;
            }
        }
    }

    private void BangunVolumePostProcessingRuntime()
    {
        if (_volumeObj != null) return;

        _volumeObj = new GameObject("Volume_EfekApiAsap");
        _volumeObj.transform.SetParent(transform, false);

        _volume = _volumeObj.AddComponent<Volume>();
        _volume.isGlobal = true;
        _volume.priority = 50f;
        _volume.weight = 0f;

        _profileRuntime = ScriptableObject.CreateInstance<VolumeProfile>();
        _volume.sharedProfile = _profileRuntime;

        _dof = _profileRuntime.Add<DepthOfField>(true);
        _dof.mode.overrideState = true;
        _dof.mode.value = DepthOfFieldMode.Gaussian;
        _dof.gaussianStart.overrideState = true;
        _dof.gaussianEnd.overrideState = true;
        _dof.gaussianMaxRadius.overrideState = true;
        _dof.highQualitySampling.overrideState = true;
        _dof.highQualitySampling.value = true;
        _dof.active = false;

        _chromatic = _profileRuntime.Add<ChromaticAberration>(true);
        _chromatic.intensity.overrideState = true;
        _chromatic.intensity.value = 0f;
        _chromatic.active = false;

        _lensDistortion = _profileRuntime.Add<LensDistortion>(true);
        _lensDistortion.intensity.overrideState = true;
        _lensDistortion.intensity.value = 0f;
        _lensDistortion.active = false;

        _vignette = _profileRuntime.Add<Vignette>(true);
        _vignette.color.overrideState = true;
        _vignette.intensity.overrideState = true;
        _vignette.smoothness.overrideState = true;
        _vignette.active = false;

        _colorAdjustments = _profileRuntime.Add<ColorAdjustments>(true);
        _colorAdjustments.saturation.overrideState = true;
        _colorAdjustments.colorFilter.overrideState = true;
        _colorAdjustments.active = false;
    }
}
