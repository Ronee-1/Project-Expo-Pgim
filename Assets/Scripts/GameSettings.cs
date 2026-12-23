using System;
using UnityEngine;

/// <summary>
/// Penyimpanan dan pengelola pengaturan permainan secara terpusat (tersimpan otomatis di PlayerPrefs):
/// - Sensitivitas Mouse (Mouse Sensitivity) untuk kamera First-Person (MouseMovement).
/// - Volume Utama (Master Volume), Volume Musik Latar (Music Volume), Volume Efek Suara (SFX Volume), dan Volume Lingkungan (Ambience Volume).
/// </summary>
public static class GameSettings
{
    private const string KeyMouseSensitivity = "Extinguishere_MouseSensitivity";
    private const string KeyMasterVolume = "Extinguishere_MasterVolume";
    private const string KeyMusicVolume = "Extinguishere_MusicVolume";
    private const string KeySfxVolume = "Extinguishere_SfxVolume";
    private const string KeyAmbienceVolume = "Extinguishere_AmbienceVolume";

    public const float DefaultMouseSensitivity = 500f;
    public const float MinMouseSensitivity = 50f;
    public const float MaxMouseSensitivity = 1200f;

    public const float DefaultMasterVolume = 0.85f;
    public const float DefaultMusicVolume = 0.75f;
    public const float DefaultSfxVolume = 1.00f;
    public const float DefaultAmbienceVolume = 0.80f;

    private static bool _sudahDimuat;
    private static float _mouseSensitivity = DefaultMouseSensitivity;
    private static float _masterVolume = DefaultMasterVolume;
    private static float _musicVolume = DefaultMusicVolume;
    private static float _sfxVolume = DefaultSfxVolume;
    private static float _ambienceVolume = DefaultAmbienceVolume;

    public static event Action OnSettingsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _sudahDimuat = false;
        OnSettingsChanged = null;
    }

    public static float MouseSensitivity
    {
        get
        {
            PastikanDimuat();
            return _mouseSensitivity;
        }
    }

    public static float MasterVolume
    {
        get
        {
            PastikanDimuat();
            return _masterVolume;
        }
    }

    public static float MusicVolume
    {
        get
        {
            PastikanDimuat();
            return _musicVolume;
        }
    }

    public static float SfxVolume
    {
        get
        {
            PastikanDimuat();
            return _sfxVolume;
        }
    }

    public static float AmbienceVolume
    {
        get
        {
            PastikanDimuat();
            return _ambienceVolume;
        }
    }

    public static void PastikanDimuat()
    {
        if (_sudahDimuat) return;
        _sudahDimuat = true;

        _mouseSensitivity = Mathf.Clamp(
            PlayerPrefs.GetFloat(KeyMouseSensitivity, DefaultMouseSensitivity),
            MinMouseSensitivity,
            MaxMouseSensitivity
        );
        _masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVolume, DefaultMasterVolume));
        _musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVolume, DefaultMusicVolume));
        _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVolume, DefaultSfxVolume));
        _ambienceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyAmbienceVolume, DefaultAmbienceVolume));

        TerapkanKeAudioListener();
    }

    public static void SetMouseSensitivity(float nilaiBaru, bool simpanSegera = false)
    {
        PastikanDimuat();
        float clamped = Mathf.Clamp(nilaiBaru, MinMouseSensitivity, MaxMouseSensitivity);
        if (Mathf.Approximately(_mouseSensitivity, clamped)) return;

        _mouseSensitivity = clamped;
        PlayerPrefs.SetFloat(KeyMouseSensitivity, _mouseSensitivity);
        if (simpanSegera) PlayerPrefs.Save();

        TerapkanKeMouseMovementAktif();
        OnSettingsChanged?.Invoke();
    }

    public static void SetMasterVolume(float nilaiBaru, bool simpanSegera = false)
    {
        PastikanDimuat();
        float clamped = Mathf.Clamp01(nilaiBaru);
        if (Mathf.Approximately(_masterVolume, clamped)) return;

        _masterVolume = clamped;
        PlayerPrefs.SetFloat(KeyMasterVolume, _masterVolume);
        if (simpanSegera) PlayerPrefs.Save();

        TerapkanKeAudioListener();
        OnSettingsChanged?.Invoke();
    }

    public static void SetMusicVolume(float nilaiBaru, bool simpanSegera = false)
    {
        PastikanDimuat();
        float clamped = Mathf.Clamp01(nilaiBaru);
        if (Mathf.Approximately(_musicVolume, clamped)) return;

        _musicVolume = clamped;
        PlayerPrefs.SetFloat(KeyMusicVolume, _musicVolume);
        if (simpanSegera) PlayerPrefs.Save();

        OnSettingsChanged?.Invoke();
    }

    public static void SetSfxVolume(float nilaiBaru, bool simpanSegera = false)
    {
        PastikanDimuat();
        float clamped = Mathf.Clamp01(nilaiBaru);
        if (Mathf.Approximately(_sfxVolume, clamped)) return;

        _sfxVolume = clamped;
        PlayerPrefs.SetFloat(KeySfxVolume, _sfxVolume);
        if (simpanSegera) PlayerPrefs.Save();

        OnSettingsChanged?.Invoke();
    }

    public static void SetAmbienceVolume(float nilaiBaru, bool simpanSegera = false)
    {
        PastikanDimuat();
        float clamped = Mathf.Clamp01(nilaiBaru);
        if (Mathf.Approximately(_ambienceVolume, clamped)) return;

        _ambienceVolume = clamped;
        PlayerPrefs.SetFloat(KeyAmbienceVolume, _ambienceVolume);
        if (simpanSegera) PlayerPrefs.Save();

        OnSettingsChanged?.Invoke();
    }

    public static void ResetKeDefault()
    {
        _sudahDimuat = true;
        _mouseSensitivity = DefaultMouseSensitivity;
        _masterVolume = DefaultMasterVolume;
        _musicVolume = DefaultMusicVolume;
        _sfxVolume = DefaultSfxVolume;
        _ambienceVolume = DefaultAmbienceVolume;

        PlayerPrefs.SetFloat(KeyMouseSensitivity, _mouseSensitivity);
        PlayerPrefs.SetFloat(KeyMasterVolume, _masterVolume);
        PlayerPrefs.SetFloat(KeyMusicVolume, _musicVolume);
        PlayerPrefs.SetFloat(KeySfxVolume, _sfxVolume);
        PlayerPrefs.SetFloat(KeyAmbienceVolume, _ambienceVolume);
        PlayerPrefs.Save();

        TerapkanKeAudioListener();
        TerapkanKeMouseMovementAktif();
        OnSettingsChanged?.Invoke();
    }

    public static void SimpanKeDisk()
    {
        PastikanDimuat();
        PlayerPrefs.SetFloat(KeyMouseSensitivity, _mouseSensitivity);
        PlayerPrefs.SetFloat(KeyMasterVolume, _masterVolume);
        PlayerPrefs.SetFloat(KeyMusicVolume, _musicVolume);
        PlayerPrefs.SetFloat(KeySfxVolume, _sfxVolume);
        PlayerPrefs.SetFloat(KeyAmbienceVolume, _ambienceVolume);
        PlayerPrefs.Save();
    }

    public static void TerapkanSemuaKeScene()
    {
        PastikanDimuat();
        TerapkanKeAudioListener();
        TerapkanKeMouseMovementAktif();
    }

    public static void TerapkanKeAudioListener()
    {
        AudioListener.volume = _masterVolume;
        AudioListener.pause = false;
    }

    private static void TerapkanKeMouseMovementAktif()
    {
        MouseMovement[] daftarMouse = UnityEngine.Object.FindObjectsByType<MouseMovement>();
        for (int i = 0; i < daftarMouse.Length; i++)
        {
            if (daftarMouse[i] != null)
            {
                daftarMouse[i].mouseSensitivity = _mouseSensitivity;
            }
        }
    }
}
