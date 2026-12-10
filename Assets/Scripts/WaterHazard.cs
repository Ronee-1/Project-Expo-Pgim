using System;
using UnityEngine;

/// <summary>
/// Sistem bahaya air pada objek RiverWater:
/// Ketika objek dengan tag "Player" berada di dalam trigger air (OnTriggerStay),
/// health karakter pada PlayerStats dikurangi secara bertahap (default 10 damage setiap 1 detik).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public class WaterHazard : MonoBehaviour
{
    public static bool SedangTerkenaBahayaAir { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        SedangTerkenaBahayaAir = false;
    }

    [Header("Konfigurasi Damage Air")]
    [Tooltip("Tag objek karakter yang akan terkena damage saat berada di dalam trigger RiverWater.")]
    public string targetTag = "Player";

    [Tooltip("Besar pengurangan Health setiap kali interval tercapai.")]
    [Min(0f)]
    public float damageAmount = 10f;

    [Tooltip("Selang waktu (detik) antar pengurangan Health selama karakter berada di dalam air.")]
    [Min(0.05f)]
    public float damageInterval = 1.0f;

    private Collider _triggerCollider;
    private GameObject _playerDiDalamAir;
    private CharacterController _controllerPemain;
    private PlayerStats _statsDiDalamAir;

    private float _timerDamage;
    private float _fixedTimeTerakhir = -1f;
    private float _waktuStayTerakhir = -999f;
    private float _timerCekDiam;

    private void Awake()
    {
        _triggerCollider = GetComponent<Collider>();
        if (_triggerCollider != null && !_triggerCollider.isTrigger)
        {
            MeshCollider meshCol = _triggerCollider as MeshCollider;
            if (meshCol == null || meshCol.convex)
            {
                _triggerCollider.isTrigger = true;
            }
        }
    }

    private void OnDisable()
    {
        BersihkanStatusPemain();
    }

    private void OnDestroy()
    {
        BersihkanStatusPemain();
    }

    public void ResetStatusHazard()
    {
        BersihkanStatusPemain();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!CobaAmbilPlayerTarget(other, out GameObject playerObj, out PlayerStats stats))
            return;

        if (!ApakahKarakterBenarDiDalamAir(playerObj))
            return;

        DaftarkanPemainAktif(playerObj, stats);
    }

    private void OnTriggerStay(Collider other)
    {
        if (!CobaAmbilPlayerTarget(other, out GameObject playerObj, out PlayerStats stats))
            return;

        if (!ApakahKarakterBenarDiDalamAir(playerObj))
        {
            if (_playerDiDalamAir == playerObj)
            {
                BersihkanStatusPemain();
            }
            return;
        }

        DaftarkanPemainAktif(playerObj, stats);
        _waktuStayTerakhir = Time.time;

        // Cegah penghitungan ganda bila beberapa collider child menyentuh pada langkah fisika yang sama
        if (Mathf.Approximately(_fixedTimeTerakhir, Time.fixedTime))
            return;
        _fixedTimeTerakhir = Time.fixedTime;

        ProsesDamageBertahap(stats, Time.deltaTime);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!AdalahObjekBertagTarget(other))
            return;

        BersihkanStatusPemain();
    }

    private void Update()
    {
        if (!GameMenuController.IsGameplayActive)
        {
            SedangTerkenaBahayaAir = false;
            return;
        }

        if (_triggerCollider == null)
        {
            _triggerCollider = GetComponent<Collider>();
            if (_triggerCollider == null) return;
        }

        // Bila karakter berdiri diam sepenuhnya di dasar sungai, PhysX CharacterController dapat menghentikan
        // pemanggilan OnTriggerStay sementara; lanjutkan perhitungan interval dengan mulus selama masih di dalam trigger.
        if (_playerDiDalamAir != null)
        {
            if (!_playerDiDalamAir.activeInHierarchy ||
                !AdalahGameObjectBertagTarget(_playerDiDalamAir) ||
                !ApakahKarakterBenarDiDalamAir(_playerDiDalamAir))
            {
                BersihkanStatusPemain();
                return;
            }

            if ((Time.time - _waktuStayTerakhir) > Mathf.Max(0.06f, Time.fixedDeltaTime * 2.2f))
            {
                ProsesDamageBertahap(_statsDiDalamAir, Time.deltaTime);
            }
        }
        else
        {
            // Cek berkala ringan bila pemain spawn langsung di dalam air tanpa bergerak
            _timerCekDiam -= Time.deltaTime;
            if (_timerCekDiam <= 0f)
            {
                _timerCekDiam = 0.25f;
                PlayerStats stats = PlayerStats.Instance;
                if (stats != null &&
                    AdalahGameObjectBertagTarget(stats.gameObject) &&
                    ApakahKarakterBenarDiDalamAir(stats.gameObject))
                {
                    DaftarkanPemainAktif(stats.gameObject, stats);
                }
            }
        }
    }

    private void DaftarkanPemainAktif(GameObject playerObj, PlayerStats stats)
    {
        if (_playerDiDalamAir != playerObj)
        {
            _playerDiDalamAir = playerObj;
            _controllerPemain = playerObj != null ? playerObj.GetComponent<CharacterController>() : null;
        }
        _statsDiDalamAir = stats;
        SedangTerkenaBahayaAir = (stats != null && !stats.IsMati && GameMenuController.IsGameplayActive);
    }

    private void ProsesDamageBertahap(PlayerStats stats, float dt)
    {
        if (!GameMenuController.IsGameplayActive || dt <= 0f)
        {
            SedangTerkenaBahayaAir = false;
            return;
        }

        if (stats == null || stats.IsMati)
        {
            SedangTerkenaBahayaAir = false;
            _timerDamage = 0f;
            return;
        }

        if (damageAmount <= 0f)
        {
            SedangTerkenaBahayaAir = false;
            return;
        }

        SedangTerkenaBahayaAir = true;

        float interval = Mathf.Max(0.05f, damageInterval);
        _timerDamage += dt;

        while (_timerDamage >= interval && !stats.IsMati)
        {
            _timerDamage -= interval;
            stats.KurangiHealth(damageAmount);

            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.MainkanFootstep(JenisPermukaanPijakan.Air, true);
            }
        }
    }

    private void BersihkanStatusPemain()
    {
        _playerDiDalamAir = null;
        _controllerPemain = null;
        _statsDiDalamAir = null;
        _timerDamage = 0f;
        SedangTerkenaBahayaAir = false;
    }

    private bool ApakahKarakterBenarDiDalamAir(GameObject playerObj)
    {
        if (playerObj == null || _triggerCollider == null || !_triggerCollider.enabled)
            return false;

        CharacterController cc = (_playerDiDalamAir == playerObj && _controllerPemain != null)
            ? _controllerPemain
            : playerObj.GetComponent<CharacterController>();

        Bounds triggerBounds = _triggerCollider.bounds;

        if (cc != null && cc.enabled)
        {
            if (!triggerBounds.Intersects(cc.bounds))
                return false;

            float skalaY = Mathf.Abs(playerObj.transform.lossyScale.y);
            float setengahTinggi = Mathf.Max(0.5f, cc.height * 0.5f * skalaY);
            Vector3 pusatDunia = playerObj.transform.TransformPoint(cc.center);
            float kakiY = pusatDunia.y - setengahTinggi;

            return (triggerBounds.max.y - kakiY) >= 0.04f;
        }

        Collider colPemain = playerObj.GetComponent<Collider>();
        if (colPemain != null && colPemain.enabled)
        {
            return triggerBounds.Intersects(colPemain.bounds);
        }

        return triggerBounds.Contains(playerObj.transform.position);
    }

    private bool CobaAmbilPlayerTarget(Collider other, out GameObject playerRoot, out PlayerStats stats)
    {
        playerRoot = null;
        stats = null;

        if (!AdalahObjekBertagTarget(other))
            return false;

        stats = other.GetComponent<PlayerStats>();
        if (stats == null)
        {
            stats = other.GetComponentInParent<PlayerStats>();
        }

        if (stats != null)
        {
            playerRoot = stats.gameObject;
            return true;
        }

        CharacterController cc = other.GetComponentInParent<CharacterController>();
        playerRoot = cc != null ? cc.gameObject : other.gameObject;

        stats = playerRoot.GetComponent<PlayerStats>();
        if (stats == null)
        {
            stats = playerRoot.AddComponent<PlayerStats>();
        }

        return stats != null;
    }

    private bool AdalahObjekBertagTarget(Collider other)
    {
        if (other == null) return false;
        if (string.IsNullOrEmpty(targetTag)) return false;

        if (AdalahGameObjectBertagTarget(other.gameObject))
            return true;

        Transform root = other.transform.root;
        return root != null && AdalahGameObjectBertagTarget(root.gameObject);
    }

    private bool AdalahGameObjectBertagTarget(GameObject obj)
    {
        if (obj == null || string.IsNullOrEmpty(targetTag))
            return false;

        return obj.CompareTag(targetTag);
    }
}
