using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu Editor praktis untuk:
/// 1. Memasang permanen komponen PlayerStats, PlayerHotbar (4 Slot Tangan), PlayerHUD,
///    dan RandomFlammableTreeSpawner ke dalam Hierarchy scene agar mudah diatur lewat Inspector.
/// 2. Menyimpan aset Prefab PohonMudahTerbakar ke folder Assets/Prefabs/ bila ingin ditaruh manual juga.
/// </summary>
public static class GameSystemsSetupEditor
{
    private const string FolderPrefab = "Assets/Prefabs";
    private const string FolderAsetPohon = "Assets/Prefabs/AsetPohonTerbakar";
    private const string PathPrefabPohon = "Assets/Prefabs/PohonMudahTerbakar.prefab";
    private const string FolderAudioSfx = "Assets/Audio/SFX";
    public const string FolderAudioBgMusic = "Assets/Audio/BG Music";
    private const string FolderResources = "Assets/Resources";
    private const string PathBgMusicRegistry = "Assets/Resources/BgMusicRegistry.asset";

    [InitializeOnLoadMethod]
    private static void JadwalkanSinkronisasiBgMusicSaatLoadEditor()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            SinkronkanBgMusicRegistry(false);
        };
    }

    public static void SinkronkanBgMusicRegistry(bool paksaSimpanAset)
    {
        if (!AssetDatabase.IsValidFolder(FolderAudioBgMusic))
            return;

        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { FolderAudioBgMusic });
        List<AudioClip> daftarKlip = new List<AudioClip>(guids.Length);
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null && !daftarKlip.Contains(clip))
            {
                daftarKlip.Add(clip);
            }
        }

        if (daftarKlip.Count == 0)
            return;

        PastikanFolderAda(FolderResources);

        BgMusicRegistry registry = AssetDatabase.LoadAssetAtPath<BgMusicRegistry>(PathBgMusicRegistry);
        bool berubah = false;

        if (registry == null)
        {
            registry = ScriptableObject.CreateInstance<BgMusicRegistry>();
            registry.daftarKlipMusik = daftarKlip.ToArray();
            AssetDatabase.CreateAsset(registry, PathBgMusicRegistry);
            berubah = true;
        }
        else
        {
            bool sama = registry.daftarKlipMusik != null && registry.daftarKlipMusik.Length == daftarKlip.Count;
            if (sama)
            {
                for (int i = 0; i < daftarKlip.Count; i++)
                {
                    if (registry.daftarKlipMusik[i] != daftarKlip[i])
                    {
                        sama = false;
                        break;
                    }
                }
            }

            if (!sama)
            {
                registry.daftarKlipMusik = daftarKlip.ToArray();
                EditorUtility.SetDirty(registry);
                berubah = true;
            }
        }

        if (berubah || paksaSimpanAset)
        {
            AssetDatabase.SaveAssets();
        }
    }

    [MenuItem("Tools/Setup HUD, Stats & Spawner Pohon Terbakar")]
    public static void SetupSemuaSistemDiScene()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup HUD, Stats & Spawner Pohon Terbakar");
        int undoGroup = Undo.GetCurrentGroup();

        PlayerMovement movement = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        GameObject playerObj = movement != null ? movement.gameObject : GameObject.Find("Player");

        if (playerObj != null)
        {
            RapikanObjekPlayerDiEditor(playerObj);

            if (playerObj.GetComponent<PlayerStats>() == null)
            {
                Undo.AddComponent<PlayerStats>(playerObj);
            }

            if (playerObj.GetComponent<PlayerHotbar>() == null)
            {
                Undo.AddComponent<PlayerHotbar>(playerObj);
            }

            if (playerObj.GetComponent<TerrainFirebreakSystem>() == null)
            {
                Undo.AddComponent<TerrainFirebreakSystem>(playerObj);
            }

            if (playerObj.GetComponent<FireSmokeHazardEffects>() == null)
            {
                Undo.AddComponent<FireSmokeHazardEffects>(playerObj);
            }
        }
        else
        {
            Debug.LogWarning("[GameSystemsSetupEditor] Objek Player tidak ditemukan di scene aktif.");
        }

        // Peralatan Hotbar kini di-spawn otomatis sebagai Collectibles di tiap Interest Point map oleh WorldCollectibleSpawner

        // Pastikan objek RiverWater memiliki trigger collider & komponen WaterHazard
        GameObject riverObj = GameObject.Find("RiverWater");
        if (riverObj != null)
        {
            if (riverObj.GetComponent<WaterHazard>() == null)
            {
                Undo.AddComponent<WaterHazard>(riverObj);
            }
        }

        // Buat objek GameHUD_Canvas di Hierarchy jika belum ada
        PlayerHUD hud = UnityEngine.Object.FindAnyObjectByType<PlayerHUD>();
        if (hud == null)
        {
            GameObject hudObj = new GameObject("GameHUD_Canvas");
            Undo.RegisterCreatedObjectUndo(hudObj, "Buat GameHUD_Canvas");
            hud = Undo.AddComponent<PlayerHUD>(hudObj);
        }

        // Buat objek Spawner_PohonTerbakar_Random di Hierarchy jika belum ada
        RandomFlammableTreeSpawner spawner = UnityEngine.Object.FindAnyObjectByType<RandomFlammableTreeSpawner>();
        if (spawner == null)
        {
            GameObject spawnerObj = new GameObject("Spawner_PohonTerbakar_Random");
            Undo.RegisterCreatedObjectUndo(spawnerObj, "Buat Spawner_PohonTerbakar_Random");
            spawner = Undo.AddComponent<RandomFlammableTreeSpawner>(spawnerObj);
        }

        // Buat objek GameAudioManager di Hierarchy jika belum ada
        GameAudioManager audioMgr = UnityEngine.Object.FindAnyObjectByType<GameAudioManager>();
        if (audioMgr == null)
        {
            GameObject audioObj = new GameObject("GameAudioManager");
            Undo.RegisterCreatedObjectUndo(audioObj, "Buat GameAudioManager");
            audioMgr = Undo.AddComponent<GameAudioManager>(audioObj);
        }
        HubungkanAsetWavKeAudioManager(audioMgr);

        // Buat objek GameMenu_Canvas (Start Menu, Pause Menu, & Settings) di Hierarchy jika belum ada
        GameMenuController menuCtrl = UnityEngine.Object.FindAnyObjectByType<GameMenuController>();
        if (menuCtrl == null)
        {
            GameObject menuObj = new GameObject("GameMenu_Canvas");
            Undo.RegisterCreatedObjectUndo(menuObj, "Buat GameMenu_Canvas");
            menuCtrl = Undo.AddComponent<GameMenuController>(menuObj);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = menuCtrl != null ? menuCtrl.gameObject : hud.gameObject;

        EditorUtility.DisplayDialog(
            "Setup Berhasil",
            "Karakter Player, Start Menu, Pause Menu, Settings (Mouse Sensitivity & Volume), Audio SFX/Footsteps, HUD, Stats, dan Spawner Pohon Terbakar telah siap di scene!",
            "OK"
        );
    }

    [MenuItem("Tools/Generate File WAV Audio SFX (Assets/Audio/SFX)")]
    public static void GenerateBerkasWavSfx()
    {
        PastikanFolderAda("Assets/Audio");
        PastikanFolderAda(FolderAudioSfx);

        for (int i = 0; i < 4; i++)
        {
            ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Footstep_Grass_{i + 1:00}.wav", ProceduralSfxLibrary.SintesisFootstepRumput(i));
        }
        for (int i = 0; i < 3; i++)
        {
            ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Footstep_Wood_{i + 1:00}.wav", ProceduralSfxLibrary.SintesisFootstepKayu(i));
            ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Footstep_Water_{i + 1:00}.wav", ProceduralSfxLibrary.SintesisFootstepAir(i));
            ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Footstep_Stone_{i + 1:00}.wav", ProceduralSfxLibrary.SintesisFootstepBatu(i));
        }

        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Jump.wav", ProceduralSfxLibrary.SintesisLompat());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Land.wav", ProceduralSfxLibrary.SintesisMendarat());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Apar_ValveBurst.wav", ProceduralSfxLibrary.SintesisAparMulai());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Apar_SprayLoop.wav", ProceduralSfxLibrary.SintesisAparLoop());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Tool_SwingLight.wav", ProceduralSfxLibrary.SintesisAyunan(false));
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Tool_SwingHeavy.wav", ProceduralSfxLibrary.SintesisAyunan(true));
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Hoe_DigImpact.wav", ProceduralSfxLibrary.SintesisCangkulTanah());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Net_Sweep.wav", ProceduralSfxLibrary.SintesisSapuanJaring());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Fire_CrackleLoop.wav", ProceduralSfxLibrary.SintesisApiBerkobarLoop());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Fire_SteamSizzle.wav", ProceduralSfxLibrary.SintesisDesisApi());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Fire_Extinguished.wav", ProceduralSfxLibrary.SintesisSuksesPadam(false));
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/AllFires_Cleared.wav", ProceduralSfxLibrary.SintesisSuksesPadam(true));
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Item_Pickup.wav", ProceduralSfxLibrary.SintesisAmbilItem());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Item_Drop.wav", ProceduralSfxLibrary.SintesisJatuhkanItem());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Hotbar_Switch.wav", ProceduralSfxLibrary.SintesisGantiSlot());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Use_Medkit.wav", ProceduralSfxLibrary.SintesisPakaiKonsumabel(false));
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Use_Oxygen.wav", ProceduralSfxLibrary.SintesisPakaiKonsumabel(true));
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Hazard_SmokeCough.wav", ProceduralSfxLibrary.SintesisBatukAsap());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Stamina_Exhausted.wav", ProceduralSfxLibrary.SintesisNapasLelah());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Health_Heartbeat.wav", ProceduralSfxLibrary.SintesisDetakJantung());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Forest_AmbienceLoop.wav", ProceduralSfxLibrary.SintesisAmbienceHutanLoop());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/UI_Hover.wav", ProceduralSfxLibrary.SintesisUiHover());
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/UI_Click.wav", ProceduralSfxLibrary.SintesisUiKlik(false));
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/UI_Back.wav", ProceduralSfxLibrary.SintesisUiKlik(true));
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Menu_Open.wav", ProceduralSfxLibrary.SintesisPauseToggle(true));
        ProceduralSfxLibrary.SimpanSampelKeWav($"{FolderAudioSfx}/Menu_Close.wav", ProceduralSfxLibrary.SintesisPauseToggle(false));

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        GameAudioManager audioMgr = UnityEngine.Object.FindAnyObjectByType<GameAudioManager>();
        if (audioMgr != null)
        {
            HubungkanAsetWavKeAudioManager(audioMgr);
        }

        EditorUtility.DisplayDialog("Generate WAV Berhasil", "Seluruh berkas efek suara .wav telah disimpan ke Assets/Audio/SFX!", "OK");
    }

    private static void HubungkanAsetWavKeAudioManager(GameAudioManager audioMgr)
    {
        if (audioMgr == null) return;

        SerializedObject so = new SerializedObject(audioMgr);
        IsiArrayKlipSerialized(so, "klipFootstepRumput", new string[]
        {
            $"{FolderAudioSfx}/Footstep_Grass_01.wav",
            $"{FolderAudioSfx}/Footstep_Grass_02.wav",
            $"{FolderAudioSfx}/Footstep_Grass_03.wav",
            $"{FolderAudioSfx}/Footstep_Grass_04.wav"
        });
        IsiArrayKlipSerialized(so, "klipFootstepKayu", new string[]
        {
            $"{FolderAudioSfx}/Footstep_Wood_01.wav",
            $"{FolderAudioSfx}/Footstep_Wood_02.wav",
            $"{FolderAudioSfx}/Footstep_Wood_03.wav"
        });
        IsiArrayKlipSerialized(so, "klipFootstepAir", new string[]
        {
            $"{FolderAudioSfx}/Footstep_Water_01.wav",
            $"{FolderAudioSfx}/Footstep_Water_02.wav",
            $"{FolderAudioSfx}/Footstep_Water_03.wav"
        });
        IsiArrayKlipSerialized(so, "klipFootstepBatu", new string[]
        {
            $"{FolderAudioSfx}/Footstep_Stone_01.wav",
            $"{FolderAudioSfx}/Footstep_Stone_02.wav",
            $"{FolderAudioSfx}/Footstep_Stone_03.wav"
        });

        IsiSatuKlipSerialized(so, "klipLompat", $"{FolderAudioSfx}/Jump.wav");
        IsiSatuKlipSerialized(so, "klipMendarat", $"{FolderAudioSfx}/Land.wav");
        IsiSatuKlipSerialized(so, "klipAparMulai", $"{FolderAudioSfx}/Apar_ValveBurst.wav");
        IsiSatuKlipSerialized(so, "klipAparSemprotLoop", $"{FolderAudioSfx}/Apar_SprayLoop.wav");
        IsiSatuKlipSerialized(so, "klipAyunRingan", $"{FolderAudioSfx}/Tool_SwingLight.wav");
        IsiSatuKlipSerialized(so, "klipAyunBerat", $"{FolderAudioSfx}/Tool_SwingHeavy.wav");
        IsiSatuKlipSerialized(so, "klipCangkulTanah", $"{FolderAudioSfx}/Hoe_DigImpact.wav");
        IsiSatuKlipSerialized(so, "klipSapuanJaring", $"{FolderAudioSfx}/Net_Sweep.wav");
        IsiSatuKlipSerialized(so, "klipApiBerkobarLoop", $"{FolderAudioSfx}/Fire_CrackleLoop.wav");
        IsiSatuKlipSerialized(so, "klipDesisApi", $"{FolderAudioSfx}/Fire_SteamSizzle.wav");
        IsiSatuKlipSerialized(so, "klipSuksesPadam", $"{FolderAudioSfx}/Fire_Extinguished.wav");
        IsiSatuKlipSerialized(so, "klipSemuaApiPadam", $"{FolderAudioSfx}/AllFires_Cleared.wav");
        IsiSatuKlipSerialized(so, "klipAmbilItem", $"{FolderAudioSfx}/Item_Pickup.wav");
        IsiSatuKlipSerialized(so, "klipJatuhkanItem", $"{FolderAudioSfx}/Item_Drop.wav");
        IsiSatuKlipSerialized(so, "klipGantiSlot", $"{FolderAudioSfx}/Hotbar_Switch.wav");
        IsiSatuKlipSerialized(so, "klipPakaiMedkit", $"{FolderAudioSfx}/Use_Medkit.wav");
        IsiSatuKlipSerialized(so, "klipPakaiOksigen", $"{FolderAudioSfx}/Use_Oxygen.wav");
        IsiSatuKlipSerialized(so, "klipBatukAsap", $"{FolderAudioSfx}/Hazard_SmokeCough.wav");
        IsiSatuKlipSerialized(so, "klipNapasLelah", $"{FolderAudioSfx}/Stamina_Exhausted.wav");
        IsiSatuKlipSerialized(so, "klipDetakJantung", $"{FolderAudioSfx}/Health_Heartbeat.wav");
        IsiSatuKlipSerialized(so, "klipAmbienceHutanLoop", $"{FolderAudioSfx}/Forest_AmbienceLoop.wav");
        IsiSatuKlipSerialized(so, "klipUiHover", $"{FolderAudioSfx}/UI_Hover.wav");
        IsiSatuKlipSerialized(so, "klipUiKlik", $"{FolderAudioSfx}/UI_Click.wav");
        IsiSatuKlipSerialized(so, "klipUiKembali", $"{FolderAudioSfx}/UI_Back.wav");
        IsiSatuKlipSerialized(so, "klipPauseBuka", $"{FolderAudioSfx}/Menu_Open.wav");
        IsiSatuKlipSerialized(so, "klipPauseTutup", $"{FolderAudioSfx}/Menu_Close.wav");

        // Hubungkan berkas musik latar dari Assets/Audio/BG Music
        SinkronkanBgMusicRegistry(false);
        if (AssetDatabase.IsValidFolder(FolderAudioBgMusic))
        {
            string[] bgGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { FolderAudioBgMusic });
            string[] bgPaths = new string[bgGuids.Length];
            for (int i = 0; i < bgGuids.Length; i++)
            {
                bgPaths[i] = AssetDatabase.GUIDToAssetPath(bgGuids[i]);
            }

            if (bgPaths.Length > 0)
            {
                IsiSatuKlipSerialized(so, "klipMusikLatar", bgPaths[0]);
                IsiArrayKlipSerialized(so, "daftarMusikLatar", bgPaths);
            }
        }

        so.ApplyModifiedProperties();
    }

    private static void IsiSatuKlipSerialized(SerializedObject so, string propName, string assetPath)
    {
        SerializedProperty prop = so.FindProperty(propName);
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        if (prop != null && clip != null)
        {
            prop.objectReferenceValue = clip;
        }
    }

    private static void IsiArrayKlipSerialized(SerializedObject so, string propName, string[] paths)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null || !prop.isArray) return;

        List<AudioClip> clips = new List<AudioClip>(paths.Length);
        for (int i = 0; i < paths.Length; i++)
        {
            AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[i]);
            if (c != null) clips.Add(c);
        }
        if (clips.Count == 0) return;

        prop.arraySize = clips.Count;
        for (int i = 0; i < clips.Count; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        }
    }

    [MenuItem("Tools/Perbaiki Struktur Karakter Player")]
    public static void MenuPerbaikiKarakterPlayer()
    {
        PlayerMovement movement = UnityEngine.Object.FindAnyObjectByType<PlayerMovement>();
        GameObject playerObj = movement != null ? movement.gameObject : GameObject.Find("Player");
        if (playerObj == null)
        {
            EditorUtility.DisplayDialog("Player Tidak Ditemukan", "Objek Player tidak ditemukan di scene aktif.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Perbaiki Struktur Karakter Player");
        int group = Undo.GetCurrentGroup();

        RapikanObjekPlayerDiEditor(playerObj);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = playerObj;
    }

    private static void RapikanObjekPlayerDiEditor(GameObject playerObj)
    {
        CharacterController cc = playerObj.GetComponent<CharacterController>();
        Undo.RecordObject(playerObj, "Set Tag Player");
        playerObj.tag = "Player";

        Undo.RecordObject(playerObj.transform, "Tegakkan Rotasi Player");
        Vector3 e = playerObj.transform.eulerAngles;
        playerObj.transform.rotation = Quaternion.Euler(0f, e.y, 0f);

        float tinggi = cc != null ? Mathf.Max(1f, cc.height) : 3.7f;
        float radius = cc != null ? Mathf.Max(0.2f, cc.radius) : 0.6f;
        Vector3 pusat = cc != null ? cc.center : Vector3.zero;

        Transform body = playerObj.transform.Find("Body");
        if (body != null)
        {
            Undo.RecordObject(body, "Rapikan Tabung Body Player");
            body.localPosition = pusat;
            body.localRotation = Quaternion.identity;
            body.localScale = new Vector3(radius * 2f, tinggi * 0.5f, radius * 2f);

            Collider[] cols = body.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                Undo.RecordObject(cols[i], "Matikan Collider Ganda Body");
                cols[i].enabled = false;
            }
        }

        Transform gc = playerObj.transform.Find("GroundCheck");
        if (gc != null)
        {
            Undo.RecordObject(gc, "Rapikan Posisi GroundCheck");
            gc.localPosition = new Vector3(pusat.x, pusat.y - (tinggi * 0.5f) + 0.05f, pusat.z);
            gc.localRotation = Quaternion.identity;
        }
    }

    [MenuItem("Tools/Buat Prefab Pohon Mudah Terbakar")]
    public static void BuatPrefabPohonMudahTerbakar()
    {
        PastikanFolderAda(FolderPrefab);
        PastikanFolderAda(FolderAsetPohon);

        FlammableTree tempPohon = BurnableTreeFactory.BuatObjekPohonTerbakar(
            "PohonMudahTerbakar",
            Vector3.zero,
            Quaternion.identity,
            1.0f,
            true,
            null,
            null,
            0
        );

        GameObject go = tempPohon.gameObject;

        // Simpan Mesh & Material ke AssetDatabase agar Prefab memiliki referensi aset permanen
        MeshFilter mf = go.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null && !AssetDatabase.Contains(mf.sharedMesh))
        {
            Mesh salinanMesh = UnityEngine.Object.Instantiate(mf.sharedMesh);
            salinanMesh.name = "Mesh_PohonMudahTerbakar";
            string meshPath = FolderAsetPohon + "/Mesh_PohonMudahTerbakar.asset";
            HapusAsetJikaAda(meshPath);
            AssetDatabase.CreateAsset(salinanMesh, meshPath);
            mf.sharedMesh = salinanMesh;
        }

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            Material[] mats = mr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && !AssetDatabase.Contains(mats[i]))
                {
                    Material salinanMat = new Material(mats[i]);
                    string matPath = $"{FolderAsetPohon}/{mats[i].name}.mat";
                    HapusAsetJikaAda(matPath);
                    AssetDatabase.CreateAsset(salinanMat, matPath);
                    mats[i] = salinanMat;
                }
            }
            mr.sharedMaterials = mats;
        }

        // Simpan tekstur & material partikel asap tebal dan api untuk prefab
        SimpanMaterialPartikelUntukPrefab(tempPohon.efekApi, "Api");
        SimpanMaterialPartikelUntukPrefab(tempPohon.efekAsap, "AsapTebal");

        GameObject prefabTersimpan = PrefabUtility.SaveAsPrefabAsset(go, PathPrefabPohon);
        UnityEngine.Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (prefabTersimpan != null)
        {
            Selection.activeObject = prefabTersimpan;
            EditorGUIUtility.PingObject(prefabTersimpan);
        }
    }

    [MenuItem("Tools/Buat Titik Api Gambut (PeatFire)")]
    public static void MenuBuatTitikApiGambut()
    {
        Vector3 posisiSpawn = Vector3.zero;
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null && view.camera != null)
        {
            Ray ray = new Ray(view.camera.transform.position, view.camera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, 250f))
            {
                posisiSpawn = hit.point;
            }
            else
            {
                posisiSpawn = view.pivot;
            }
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Buat Titik Api Gambut");
        int group = Undo.GetCurrentGroup();

        PeatFire gambut = PeatFire.BuatTitikApiGambut("TitikApiGambut", posisiSpawn, Quaternion.identity, null);
        Undo.RegisterCreatedObjectUndo(gambut.gameObject, "Buat TitikApiGambut");

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = gambut.gameObject;
        EditorGUIUtility.PingObject(gambut.gameObject);
    }

    private static void SimpanMaterialPartikelUntukPrefab(ParticleSystem ps, string label)
    {
        if (ps == null) return;
        ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
        if (psr == null || psr.sharedMaterial == null || AssetDatabase.Contains(psr.sharedMaterial))
            return;

        Material matBaru = new Material(psr.sharedMaterial);
        Texture mainTex = matBaru.HasProperty("_BaseMap") ? matBaru.GetTexture("_BaseMap") : matBaru.mainTexture;
        if (mainTex is Texture2D tex2D && !AssetDatabase.Contains(tex2D))
        {
            Texture2D salinanTex = new Texture2D(tex2D.width, tex2D.height, tex2D.format, false);
            salinanTex.SetPixels(tex2D.GetPixels());
            salinanTex.Apply();
            string texPath = $"{FolderAsetPohon}/Tex_{label}_PohonTerbakar.asset";
            HapusAsetJikaAda(texPath);
            AssetDatabase.CreateAsset(salinanTex, texPath);
            if (matBaru.HasProperty("_BaseMap")) matBaru.SetTexture("_BaseMap", salinanTex);
            if (matBaru.HasProperty("_MainTex")) matBaru.SetTexture("_MainTex", salinanTex);
        }

        string matPath = $"{FolderAsetPohon}/Mat_Partikel_{label}_PohonTerbakar.mat";
        HapusAsetJikaAda(matPath);
        AssetDatabase.CreateAsset(matBaru, matPath);
        psr.sharedMaterial = matBaru;
    }

    private static void PastikanFolderAda(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }

    private static void HapusAsetJikaAda(string assetPath)
    {
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath) != null)
        {
            AssetDatabase.DeleteAsset(assetPath);
        }
    }
}

/// <summary>
/// Memastikan setiap berkas audio baru di Assets/Audio/BG Music otomatis diimpor sebagai audio 2D stereo
/// dan disinkronkan ke BgMusicRegistry (baik saat impor aset maupun sebelum Build).
/// </summary>
public class BgMusicAssetSyncProcessor : AssetPostprocessor, IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    private void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith(GameSystemsSetupEditor.FolderAudioBgMusic + "/", StringComparison.OrdinalIgnoreCase))
            return;

        AudioImporter importer = assetImporter as AudioImporter;
        if (importer == null) return;

        // Musik latar dimuat di latar belakang & tetap terkompresi di memori agar ringan tanpa jeda awal
        importer.loadInBackground = true;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        bool ubahSettings = false;
        if (settings.loadType == AudioClipLoadType.DecompressOnLoad)
        {
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            ubahSettings = true;
        }
        if (!settings.preloadAudioData)
        {
            settings.preloadAudioData = true;
            ubahSettings = true;
        }
        if (ubahSettings)
        {
            importer.defaultSampleSettings = settings;
        }
    }

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        bool adaPerubahanBgMusic =
            MengandungPathBgMusic(importedAssets) ||
            MengandungPathBgMusic(deletedAssets) ||
            MengandungPathBgMusic(movedAssets) ||
            MengandungPathBgMusic(movedFromAssetPaths);

        if (!adaPerubahanBgMusic) return;

        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                GameSystemsSetupEditor.SinkronkanBgMusicRegistry(false);
            }
        };
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        GameSystemsSetupEditor.SinkronkanBgMusicRegistry(true);
    }

    private static bool MengandungPathBgMusic(string[] daftarPath)
    {
        if (daftarPath == null) return false;
        for (int i = 0; i < daftarPath.Length; i++)
        {
            if (!string.IsNullOrEmpty(daftarPath[i]) &&
                daftarPath[i].StartsWith(GameSystemsSetupEditor.FolderAudioBgMusic, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
