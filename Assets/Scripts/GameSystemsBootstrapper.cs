using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Penginisialisasi otomatis setiap kali game dimuat (baik saat tekan Play dengan Fast Enter Play Mode
/// tanpa Domain/Scene Reload maupun saat SceneManager.LoadScene dipanggil):
/// - Memastikan Player memiliki PlayerStats (reset penuh) & PlayerHotbar berisi APAR, Cangkul, dan Jaring.
/// - Memastikan PlayerHUD aktif dengan peringatan besar di tengah layar.
/// - Memastikan RandomFlammableTreeSpawner selalu mengacak ulang posisi & jumlah pohon terbakar tiap load game.
/// </summary>
public static class GameSystemsBootstrapper
{
    private static int _frameTerakhirJalan = -100;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDanPasangListenerScene()
    {
        _frameTerakhirJalan = -100;
        SceneManager.sceneLoaded -= SaatSceneDimuat;
        SceneManager.sceneLoaded += SaatSceneDimuat;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InisialisasiAwalPermainan()
    {
        JalankanInisialisasiSesi();
    }

    private static void SaatSceneDimuat(Scene scene, LoadSceneMode mode)
    {
        JalankanInisialisasiSesi();
    }

    private static void JalankanInisialisasiSesi()
    {
        // Hindari eksekusi ganda pada frame yang sama bila AfterSceneLoad & sceneLoaded terpanggil bersamaan
        if (Time.frameCount == _frameTerakhirJalan)
            return;
        _frameTerakhirJalan = Time.frameCount;

        // Muat & terapkan pengaturan sensitivitas mouse serta volume suara tersimpan
        GameSettings.TerapkanSemuaKeScene();

        // Pastikan sistem audio SFX & Footsteps aktif lebih dulu
        GameAudioManager audioMgr = GameAudioManager.PastikanTersedia();
        if (audioMgr != null)
        {
            audioMgr.SegarkanIkatanEventGlobal();
        }

        PlayerMovement movement = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        GameObject playerObj = movement != null ? movement.gameObject : GameObject.Find("Player");

        if (playerObj == null)
            return;

        // 0. Pastikan struktur karakter (tabung Body, GroundCheck, & rotasi tegak) selalu rapi
        if (movement != null)
        {
            movement.RombakDanRapikanStrukturKarakter();
        }
        MouseMovement mouseLook = playerObj.GetComponentInChildren<MouseMovement>();
        if (mouseLook != null)
        {
            mouseLook.ResolveTransforms();
        }

        // 1. Pastikan PlayerStats aktif & ter-reset bersih tiap load game
        PlayerStats stats = playerObj.GetComponent<PlayerStats>();
        if (stats == null)
        {
            stats = playerObj.AddComponent<PlayerStats>();
        }
        else
        {
            stats.ResetSemuaStats();
        }

        // 2. Pastikan PlayerHotbar aktif & langsung membekali APAR, Cangkul, dan Jaring di slot tangan 1-3
        PlayerHotbar hotbar = playerObj.GetComponent<PlayerHotbar>();
        if (hotbar == null)
        {
            hotbar = playerObj.AddComponent<PlayerHotbar>();
        }
        hotbar.SiapkanToolsUtamaPemain();

        // 3. Jadikan objek Extinguisher tambahan di dunia tetap bisa diambil ke Slot 4
        PasangPickupPadaExtinguisherDiScene();

        // Reset counter jumlah api yang dipadamkan di awal sesi / load game
        FlammableTree.ResetCounterApiDipadamkan();

        // 4. Pastikan HUD aktif & tersinkronisasi
        PlayerHUD hud = UnityEngine.Object.FindAnyObjectByType<PlayerHUD>();
        if (hud == null)
        {
            GameObject hudObj = new GameObject("GameHUD_Canvas");
            hud = hudObj.AddComponent<PlayerHUD>();
        }
        else
        {
            hud.SegarkanReferensiPemain();
        }

        // 5. Pastikan Spawner Pohon Terbakar selalu mengacak ulang pohon baru setiap kali load game
        RandomFlammableTreeSpawner spawner = UnityEngine.Object.FindAnyObjectByType<RandomFlammableTreeSpawner>();
        if (spawner == null)
        {
            Terrain terrain = UnityEngine.Object.FindAnyObjectByType<Terrain>();
            if (terrain != null)
            {
                GameObject spawnerObj = new GameObject("Spawner_PohonTerbakar_Random");
                spawner = spawnerObj.AddComponent<RandomFlammableTreeSpawner>();
            }
        }

        if (spawner != null)
        {
            spawner.SpawnPohonTerbakarRandom();
        }

        // 6. Pastikan Start Game Menu, Pause Menu, & Settings UI siap dan tersinkronisasi
        GameMenuController menu = GameMenuController.PastikanTersedia();
        if (menu != null)
        {
            menu.SegarkanModeAwalSesi();
        }
    }

    private static void PasangPickupPadaExtinguisherDiScene()
    {
        MeshRenderer[] semuaRenderer = UnityEngine.Object.FindObjectsByType<MeshRenderer>();
        for (int i = 0; i < semuaRenderer.Length; i++)
        {
            GameObject go = semuaRenderer[i].gameObject;
            if (go.name.IndexOf("Extinguisher", StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            GameObject rootItem = go.transform.parent != null &&
                                  go.transform.parent.name.IndexOf("Extinguisher", StringComparison.OrdinalIgnoreCase) >= 0
                ? go.transform.parent.gameObject
                : go;

            if (rootItem.GetComponent<PickupableItem>() == null)
            {
                PickupableItem pickup = rootItem.AddComponent<PickupableItem>();
                pickup.namaItem = "APAR Cadangan";
                pickup.jenisItem = JenisItemTangan.AparPemadam;
                pickup.warnaIkon = new Color(0.94f, 0.25f, 0.22f, 1f);
                pickup.gunakanMuatan = true;
                pickup.muatanAwal = 100f;
                pickup.muatanMaks = 100f;
                pickup.PastikanAdaCollider();
            }
        }
    }
}
