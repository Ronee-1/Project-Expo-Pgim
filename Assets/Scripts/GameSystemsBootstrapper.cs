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

        // 2. Pastikan TerrainFirebreakSystem & PlayerHotbar aktif (menyimpan originalHeights Terrain & membekali APAR, Cangkul, Jaring)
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
        hotbar.SiapkanToolsUtamaPemain();

        // 3. Jadikan objek Extinguisher & Ember Air tambahan di dunia tetap bisa diambil ke Slot 4
        PasangPickupPadaExtinguisherDiScene();
        PastikanAdaPickupEmberAirDiDekatPemain(playerObj.transform);

        // Reset counter jumlah api yang dipadamkan & pulihkan titik PeatFire statis di map tiap awal sesi / load game
        FlammableTree.ResetCounterApiDipadamkan();
        PeatFire.ResetSemuaApiGambutDiScene();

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

    private static void PastikanAdaPickupEmberAirDiDekatPemain(Transform playerTransform)
    {
        if (playerTransform == null) return;

        // Cek apakah sudah ada PickupableItem bertipe EmberAir di dunia (yang tidak sedang dipegang)
        PickupableItem[] semuaPickup = UnityEngine.Object.FindObjectsByType<PickupableItem>();
        for (int i = 0; i < semuaPickup.Length; i++)
        {
            if (semuaPickup[i] != null && semuaPickup[i].jenisItem == JenisItemTangan.EmberAir)
            {
                return;
            }
        }

        Vector3 arahDepanKanan = (playerTransform.forward * 2.6f + playerTransform.right * 1.2f);
        Vector3 titikUji = playerTransform.position + arahDepanKanan + Vector3.up * 3.0f;
        Vector3 posisiTanah = playerTransform.position + arahDepanKanan;

        if (Physics.Raycast(titikUji, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore))
        {
            posisiTanah = hit.point + Vector3.up * 0.22f;
        }

        GameObject emberObj = ProceduralHandToolsBuilder.BuatModelEmberAir(null);
        emberObj.name = "Pickup_EmberAir_Posko";
        emberObj.transform.position = posisiTanah;
        emberObj.transform.rotation = Quaternion.Euler(0f, playerTransform.eulerAngles.y, 0f);
        emberObj.transform.localScale = Vector3.one * 1.45f;

        PickupableItem pickup = emberObj.AddComponent<PickupableItem>();
        pickup.namaItem = "Ember Air";
        pickup.jenisItem = JenisItemTangan.EmberAir;
        pickup.warnaIkon = new Color(0.28f, 0.78f, 0.98f, 1f);
        pickup.gunakanMuatan = true;
        pickup.muatanAwal = 100f;
        pickup.muatanMaks = 100f;
        pickup.posisiGenggamLokal = new Vector3(0.04f, -0.15f, 0.14f);
        pickup.rotasiGenggamEuler = new Vector3(6f, -10f, 0f);
        pickup.ukuranMaksDiTangan = 0.42f;
        pickup.SimpanSkalaAsliJikaBelum();
        pickup.PastikanAdaCollider();
    }
}
