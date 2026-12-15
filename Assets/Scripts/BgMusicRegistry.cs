using UnityEngine;

/// <summary>
/// Registri referensi AudioClip musik latar dari folder Assets/Audio/BG Music
/// agar dapat dimuat otomatis oleh GameAudioManager baik di Unity Editor maupun hasil Build.
/// </summary>
public class BgMusicRegistry : ScriptableObject
{
    public AudioClip[] daftarKlipMusik;
}
