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

        // Pastikan objek Player memiliki tag "Player" agar terdeteksi oleh trigger seperti WaterHazard
        if (!playerObj.CompareTag("Player"))
        {
            playerObj.tag = "Player";
        }

        // Pastikan objek RiverWater memiliki komponen WaterHazard yang ter-reset bersih tiap awal sesi
        GameObject riverObj = GameObject.Find("RiverWater");
        if (riverObj != null)
        {
            WaterHazard waterHazard = riverObj.GetComponent<WaterHazard>();
            if (waterHazard == null)
            {
                waterHazard = riverObj.AddComponent<WaterHazard>();
            }
            else
            {
                waterHazard.ResetStatusHazard();
            }
        }

        // 0. Pastikan struktur karakter (tabung Body, GroundCheck, Model 3D Ranger, & rotasi tegak) selalu rapi
        if (movement != null)
        {
            movement.RombakDanRapikanStrukturKarakter();
        }
        PlayerCharacterVisual3D.PastikanTersedia(playerObj);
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

        // 1b. Pastikan efek batuk & pandangan buram dekat api aktif & ter-reset bersih
        FireSmokeHazardEffects hazardFx = FireSmokeHazardEffects.PastikanTersedia(playerObj);
        if (hazardFx != null)
        {
            hazardFx.ResetEfek();
        }

        // 2. Pastikan TerrainFirebreakSystem, PlayerHotbar, & PlayerInventorySystem aktif
        TerrainFirebreakSystem firebreakSys = TerrainFirebreakSystem.PastikanTersedia(playerObj);
        if (firebreakSys != null)
        {
            firebreakSys.ResetSesiBaru();
        }

        PlayerHotbar hotbar = playerObj.GetComponent<PlayerHotbar>();
        if (hotbar == null)
        {
            hotbar = playerObj.AddComponent<PlayerHotbar>();
        }
        hotbar.ResetHotbarKosongAwal();

        PlayerInventorySystem inventorySys = PlayerInventorySystem.PastikanTersedia();
        if (inventorySys != null)
        {
            inventorySys.ResetInventorySesiBaru();
        }

        // 3. Pastikan bangunan, menara air, & pepohonan memiliki collider fisik sebelum spawn api maupun collectibles
        WorldCollectibleSpawner.PastikanColliderFisikObjekMap();
        EndlessWorldBoundarySystem.PastikanTersedia().BangunSistemBatasDanCakrawala();
        Physics.SyncTransforms();

        // 4. Pastikan Spawner Pohon Terbakar mengacak ulang pohon baru terlebih dahulu agar posisi Collectible bebas dari titik api
        FlammableTree.ResetCounterApiDipadamkan();
        PeatFire.ResetSemuaApiGambutDiScene();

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
            // Pada Hari 1, api tidak langsung muncul saat awal permainan;
            // api baru muncul ketika pemain masuk ke hutan setelah cutscene intro Kepala Desa.
            spawner.tundaSpawnAwalUntukStory = true;
            spawner.SembunyikanSemuaApiSementara();
        }

        // 4. Sebar seluruh peralatan Hotbar (APAR, Cangkul, Jaring, Peta, Ember Air) sebagai Collectibles di tiap Interest Point map
        WorldCollectibleSpawner.SpawnSemuaCollectibleDiMap();

        // Pastikan siklus waktu aktif & sistem hari (06:00 - 19:00), Ekonomi Koin, Toko Desa, & Story Cutscene siap
        DayNightCycleSystem siklusWaktu = DayNightCycleSystem.PastikanTersedia();
        if (siklusWaktu != null)
        {
            siklusWaktu.SetWaktuDanHari(6.0f, 1);
        }

        DayCycleEconomyManager economyMgr = DayCycleEconomyManager.PastikanTersedia();
        if (economyMgr != null)
        {
            economyMgr.ResetSesiBaru();
            economyMgr.TeleportPemainKeDesa();
        }

        VillageShopSystem shopSys = VillageShopSystem.PastikanTersedia();
        if (shopSys != null)
        {
            shopSys.BangunUlangNpcDanTokoDiDesa();
        }

        StoryCutsceneAndTutorialManager storyMgr = StoryCutsceneAndTutorialManager.PastikanTersedia();
        if (storyMgr != null)
        {
            storyMgr.ResetStorySesiBaru();
        }

        // Pastikan sistem Peta Wilayah siap & merender bentuk map terkini
        WorldMapSystem mapSys = WorldMapSystem.PastikanTersedia();
        if (mapSys != null)
        {
            mapSys.ResetSesiPeta();
        }

        // Spawn satwa hutan (Rusa, Kelinci, Rubah, & Burung) pada posisi aman di daratan & langit
        ForestWildlifeSpawner.SpawnSemuaBinatangDiMap();

        // 5. Pastikan HUD aktif & tersinkronisasi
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

        // 6. Pastikan Start Game Menu, Pause Menu, & Settings UI siap dan tersinkronisasi
        GameMenuController menu = GameMenuController.PastikanTersedia();
        if (menu != null)
        {
            menu.SegarkanModeAwalSesi();
        }
    }
}
