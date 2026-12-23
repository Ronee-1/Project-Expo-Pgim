using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Pustaka sintesis efek suara (SFX) prosedural berkualitas jernih untuk seluruh aksi di dalam game:
/// - Langkah kaki multi-permukaan (Rumput/Tanah Hutan, Papan Kayu, Air Sungai, Batu)
/// - Lompat & Mendarat
/// - Semprotan APAR (ledakan katup awal + loop semprotan bertekanan mulus + desis uap api)
/// - Ayunan & hantaman Cangkul ke tanah, serta sapuan Jaring
/// - Kobaran api & letupan kayu terbakar (3D loop), konfirmasi api padam
/// - Ambil/jatuhkan item, ganti slot tangan, pemakaian medkit/oksigen
/// - Batuk asap, napas lelah, detak jantung kritis, angin hutan (ambience loop), serta UI klik/hover.
/// Mendukung ekspor ke format berkas .wav PCM 16-bit standar.
/// </summary>
public static class ProceduralSfxLibrary
{
    public const int SampleRate = 32000;

    private static AudioClip[] _footstepRumput;
    private static AudioClip[] _footstepKayu;
    private static AudioClip[] _footstepAir;
    private static AudioClip[] _footstepBatu;

    private static AudioClip _lompat;
    private static AudioClip _mendarat;
    private static AudioClip _aparMulai;
    private static AudioClip _aparLoop;
    private static AudioClip _ayunRingan;
    private static AudioClip _ayunBerat;
    private static AudioClip _cangkulTanah;
    private static AudioClip _sapuanJaring;
    private static AudioClip _apiBerkobarLoop;
    private static AudioClip _desisApi;
    private static AudioClip _suksesPadam;
    private static AudioClip _semuaApiPadam;
    private static AudioClip _ambilItem;
    private static AudioClip _jatuhkanItem;
    private static AudioClip _gantiSlot;
    private static AudioClip _pakaiMedkit;
    private static AudioClip _pakaiOksigen;
    private static AudioClip _batukAsap;
    private static AudioClip _napasLelah;
    private static AudioClip _detakJantung;
    private static AudioClip _ambienceHutanLoop;
    private static AudioClip _uiHover;
    private static AudioClip _uiKlik;
    private static AudioClip _uiKembali;
    private static AudioClip _pauseBuka;
    private static AudioClip _pauseTutup;

    // Suara masing-masing satwa hutan
    private static AudioClip _suaraRusa;
    private static AudioClip _suaraKelinci;
    private static AudioClip _suaraRubah;
    private static AudioClip _suaraBurung;
    private static AudioClip _suaraSerigalaLolong;
    private static AudioClip _suaraSerigalaGeram;
    private static AudioClip _suaraBeruangAum;
    private static AudioClip _suaraBeruangSerang;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticCache()
    {
        // Referensi di-reset saat domain reload; clip yang masih valid akan dibuat ulang cepat (<5 ms) bila dibutuhkan
        _footstepRumput = null;
        _footstepKayu = null;
        _footstepAir = null;
        _footstepBatu = null;
        _lompat = null;
        _mendarat = null;
        _aparMulai = null;
        _aparLoop = null;
        _ayunRingan = null;
        _ayunBerat = null;
        _cangkulTanah = null;
        _sapuanJaring = null;
        _apiBerkobarLoop = null;
        _desisApi = null;
        _suksesPadam = null;
        _semuaApiPadam = null;
        _ambilItem = null;
        _jatuhkanItem = null;
        _gantiSlot = null;
        _pakaiMedkit = null;
        _pakaiOksigen = null;
        _batukAsap = null;
        _napasLelah = null;
        _detakJantung = null;
        _ambienceHutanLoop = null;
        _uiHover = null;
        _uiKlik = null;
        _uiKembali = null;
        _pauseBuka = null;
        _pauseTutup = null;
        _suaraRusa = null;
        _suaraKelinci = null;
        _suaraRubah = null;
        _suaraBurung = null;
        _suaraSerigalaLolong = null;
        _suaraSerigalaGeram = null;
        _suaraBeruangAum = null;
        _suaraBeruangSerang = null;
    }

    // =========================================================================
    // AKSESOR CLIP TER-CACHE
    // =========================================================================

    public static AudioClip[] AmbilFootstepRumput()
    {
        if (_footstepRumput == null || _footstepRumput.Length == 0 || _footstepRumput[0] == null)
        {
            _footstepRumput = new AudioClip[4];
            for (int i = 0; i < 4; i++)
                _footstepRumput[i] = BuatClip($"SFX_Footstep_Grass_{i + 1:00}", SintesisFootstepRumput(i));
        }
        return _footstepRumput;
    }

    public static AudioClip[] AmbilFootstepKayu()
    {
        if (_footstepKayu == null || _footstepKayu.Length == 0 || _footstepKayu[0] == null)
        {
            _footstepKayu = new AudioClip[3];
            for (int i = 0; i < 3; i++)
                _footstepKayu[i] = BuatClip($"SFX_Footstep_Wood_{i + 1:00}", SintesisFootstepKayu(i));
        }
        return _footstepKayu;
    }

    public static AudioClip[] AmbilFootstepAir()
    {
        if (_footstepAir == null || _footstepAir.Length == 0 || _footstepAir[0] == null)
        {
            _footstepAir = new AudioClip[3];
            for (int i = 0; i < 3; i++)
                _footstepAir[i] = BuatClip($"SFX_Footstep_Water_{i + 1:00}", SintesisFootstepAir(i));
        }
        return _footstepAir;
    }

    public static AudioClip[] AmbilFootstepBatu()
    {
        if (_footstepBatu == null || _footstepBatu.Length == 0 || _footstepBatu[0] == null)
        {
            _footstepBatu = new AudioClip[3];
            for (int i = 0; i < 3; i++)
                _footstepBatu[i] = BuatClip($"SFX_Footstep_Stone_{i + 1:00}", SintesisFootstepBatu(i));
        }
        return _footstepBatu;
    }

    public static AudioClip AmbilLompat() => _lompat != null ? _lompat : (_lompat = BuatClip("SFX_Jump", SintesisLompat()));
    public static AudioClip AmbilMendarat() => _mendarat != null ? _mendarat : (_mendarat = BuatClip("SFX_Land", SintesisMendarat()));
    public static AudioClip AmbilAparMulai() => _aparMulai != null ? _aparMulai : (_aparMulai = BuatClip("SFX_Apar_ValveBurst", SintesisAparMulai()));
    public static AudioClip AmbilAparLoop() => _aparLoop != null ? _aparLoop : (_aparLoop = BuatClip("SFX_Apar_SprayLoop", SintesisAparLoop()));
    public static AudioClip AmbilAyunRingan() => _ayunRingan != null ? _ayunRingan : (_ayunRingan = BuatClip("SFX_Tool_SwingLight", SintesisAyunan(false)));
    public static AudioClip AmbilAyunBerat() => _ayunBerat != null ? _ayunBerat : (_ayunBerat = BuatClip("SFX_Tool_SwingHeavy", SintesisAyunan(true)));
    public static AudioClip AmbilCangkulTanah() => _cangkulTanah != null ? _cangkulTanah : (_cangkulTanah = BuatClip("SFX_Hoe_DigImpact", SintesisCangkulTanah()));
    public static AudioClip AmbilSapuanJaring() => _sapuanJaring != null ? _sapuanJaring : (_sapuanJaring = BuatClip("SFX_Net_Sweep", SintesisSapuanJaring()));
    public static AudioClip AmbilApiBerkobarLoop() => _apiBerkobarLoop != null ? _apiBerkobarLoop : (_apiBerkobarLoop = BuatClip("SFX_Fire_CrackleLoop", SintesisApiBerkobarLoop()));
    public static AudioClip AmbilDesisApi() => _desisApi != null ? _desisApi : (_desisApi = BuatClip("SFX_Fire_SteamSizzle", SintesisDesisApi()));
    public static AudioClip AmbilSuksesPadam() => _suksesPadam != null ? _suksesPadam : (_suksesPadam = BuatClip("SFX_Fire_Extinguished", SintesisSuksesPadam(false)));
    public static AudioClip AmbilSemuaApiPadam() => _semuaApiPadam != null ? _semuaApiPadam : (_semuaApiPadam = BuatClip("SFX_AllFires_Cleared", SintesisSuksesPadam(true)));
    public static AudioClip AmbilPickupItem() => _ambilItem != null ? _ambilItem : (_ambilItem = BuatClip("SFX_Item_Pickup", SintesisAmbilItem()));
    public static AudioClip AmbilDropItem() => _jatuhkanItem != null ? _jatuhkanItem : (_jatuhkanItem = BuatClip("SFX_Item_Drop", SintesisJatuhkanItem()));
    public static AudioClip AmbilGantiSlot() => _gantiSlot != null ? _gantiSlot : (_gantiSlot = BuatClip("SFX_Hotbar_Switch", SintesisGantiSlot()));
    public static AudioClip AmbilPakaiMedkit() => _pakaiMedkit != null ? _pakaiMedkit : (_pakaiMedkit = BuatClip("SFX_Use_Medkit", SintesisPakaiKonsumabel(false)));
    public static AudioClip AmbilPakaiOksigen() => _pakaiOksigen != null ? _pakaiOksigen : (_pakaiOksigen = BuatClip("SFX_Use_Oxygen", SintesisPakaiKonsumabel(true)));
    public static AudioClip AmbilBatukAsap() => _batukAsap != null ? _batukAsap : (_batukAsap = BuatClip("SFX_Hazard_SmokeCough", SintesisBatukAsap()));
    public static AudioClip AmbilNapasLelah() => _napasLelah != null ? _napasLelah : (_napasLelah = BuatClip("SFX_Stamina_Exhausted", SintesisNapasLelah()));
    public static AudioClip AmbilDetakJantung() => _detakJantung != null ? _detakJantung : (_detakJantung = BuatClip("SFX_Health_Heartbeat", SintesisDetakJantung()));
    public static AudioClip AmbilAmbienceHutanLoop() => _ambienceHutanLoop != null ? _ambienceHutanLoop : (_ambienceHutanLoop = BuatClip("SFX_Forest_AmbienceLoop", SintesisAmbienceHutanLoop()));
    public static AudioClip AmbilUiHover() => _uiHover != null ? _uiHover : (_uiHover = BuatClip("SFX_UI_Hover", SintesisUiHover()));
    public static AudioClip AmbilUiKlik() => _uiKlik != null ? _uiKlik : (_uiKlik = BuatClip("SFX_UI_Click", SintesisUiKlik(false)));
    public static AudioClip AmbilUiKembali() => _uiKembali != null ? _uiKembali : (_uiKembali = BuatClip("SFX_UI_Back", SintesisUiKlik(true)));

    public static AudioClip AmbilSuaraHewan(JenisBinatang jenis, bool agresif = false)
    {
        switch (jenis)
        {
            case JenisBinatang.Rusa:
                return _suaraRusa != null ? _suaraRusa : (_suaraRusa = BuatClip("SFX_Animal_Deer", SintesisSuaraRusa()));
            case JenisBinatang.Kelinci:
                return _suaraKelinci != null ? _suaraKelinci : (_suaraKelinci = BuatClip("SFX_Animal_Rabbit", SintesisSuaraKelinci()));
            case JenisBinatang.Rubah:
                return _suaraRubah != null ? _suaraRubah : (_suaraRubah = BuatClip("SFX_Animal_Fox", SintesisSuaraRubah()));
            case JenisBinatang.Burung:
                return _suaraBurung != null ? _suaraBurung : (_suaraBurung = BuatClip("SFX_Animal_Bird", SintesisSuaraBurung()));
            case JenisBinatang.Serigala:
                if (agresif)
                    return _suaraSerigalaGeram != null ? _suaraSerigalaGeram : (_suaraSerigalaGeram = BuatClip("SFX_Animal_WolfGrowl", SintesisGeramanSerigala()));
                return _suaraSerigalaLolong != null ? _suaraSerigalaLolong : (_suaraSerigalaLolong = BuatClip("SFX_Animal_WolfHowl", SintesisLolonganSerigala()));
            case JenisBinatang.Beruang:
                if (agresif)
                    return _suaraBeruangSerang != null ? _suaraBeruangSerang : (_suaraBeruangSerang = BuatClip("SFX_Animal_BearAttack", SintesisAumanBeruang(true)));
                return _suaraBeruangAum != null ? _suaraBeruangAum : (_suaraBeruangAum = BuatClip("SFX_Animal_BearRoar", SintesisAumanBeruang(false)));
            default:
                return null;
        }
    }
    public static AudioClip AmbilPauseBuka() => _pauseBuka != null ? _pauseBuka : (_pauseBuka = BuatClip("SFX_Menu_Open", SintesisPauseToggle(true)));
    public static AudioClip AmbilPauseTutup() => _pauseTutup != null ? _pauseTutup : (_pauseTutup = BuatClip("SFX_Menu_Close", SintesisPauseToggle(false)));

    // =========================================================================
    // RESEP DSP PROSEDURAL
    // =========================================================================

    public static float[] SintesisFootstepRumput(int varian)
    {
        System.Random rng = new System.Random(1101 + varian * 7919);
        int len = Mathf.RoundToInt(SampleRate * 0.24f);
        float[] data = new float[len];

        float lpHeel = 0f;
        float bpLow = 0f;
        float bpBand = 0f;
        float baseFreq = 92f + varian * 8f;
        float crunchFreq = 1350f + (varian % 3) * 210f;
        float fCrunch = 2f * Mathf.Sin(Mathf.PI * crunchFreq / SampleRate);

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);

            // 1. Hentakan tumit sepatu bot ke tanah lunak (0 - 65 ms)
            float envHeel = Mathf.Exp(-t * 42f);
            lpHeel += 0.08f * (n - lpHeel);
            float thudPitch = baseFreq * Mathf.Exp(-t * 24f);
            float heel = (Mathf.Sin(2f * Mathf.PI * thudPitch * t) * 0.55f + lpHeel * 1.35f) * envHeel;

            // 2. Gesekan rumput kering & serasah daun (20 - 200 ms) dengan tekstur berbutir alami
            float tShift = Mathf.Max(0f, t - 0.014f);
            float envCrunch = Mathf.Clamp01(tShift / 0.018f) * Mathf.Exp(-tShift * 18.5f);
            float grain = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * (175f + varian * 29f) + Mathf.Sin(t * 43f) * 2.2f));

            float hp = n - bpLow - 0.45f * bpBand;
            bpBand += fCrunch * hp;
            bpLow += fCrunch * bpBand;

            float crunch = bpBand * envCrunch * grain * 0.85f;
            data[i] = heel + crunch;
        }

        RapikanDanNormalisasi(data, 0.78f, 0.004f, 0.03f);
        return data;
    }

    public static float[] SintesisFootstepKayu(int varian)
    {
        System.Random rng = new System.Random(2203 + varian * 6151);
        int len = Mathf.RoundToInt(SampleRate * 0.20f);
        float[] data = new float[len];

        float f1 = 138f + varian * 14f;
        float f2 = 274f + varian * 19f;
        float f3 = 465f + varian * 27f;
        float lpNoise = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);
            lpNoise += 0.22f * (n - lpNoise);

            // Resonansi papan kayu berongga + ketukan sol sepatu tegas
            float mode1 = Mathf.Sin(2f * Mathf.PI * f1 * t) * Mathf.Exp(-t * 34f) * 0.62f;
            float mode2 = Mathf.Sin(2f * Mathf.PI * f2 * t) * Mathf.Exp(-t * 52f) * 0.36f;
            float mode3 = Mathf.Sin(2f * Mathf.PI * f3 * t) * Mathf.Exp(-t * 78f) * 0.20f;
            float click = lpNoise * Mathf.Exp(-t * 68f) * 0.72f;

            data[i] = mode1 + mode2 + mode3 + click;
        }

        RapikanDanNormalisasi(data, 0.82f, 0.002f, 0.025f);
        return data;
    }

    public static float[] SintesisFootstepAir(int varian)
    {
        System.Random rng = new System.Random(3307 + varian * 4999);
        int len = Mathf.RoundToInt(SampleRate * 0.32f);
        float[] data = new float[len];

        float bpLow = 0f;
        float bpBand = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);

            float cutoff = Mathf.Lerp(520f, 2100f, Mathf.Clamp01(t / 0.09f)) * Mathf.Exp(-Mathf.Max(0f, t - 0.09f) * 3.5f);
            cutoff = Mathf.Clamp(cutoff, 300f, 3600f);
            float f = 2f * Mathf.Sin(Mathf.PI * cutoff / SampleRate);

            float hp = n - bpLow - 0.35f * bpBand;
            bpBand += f * hp;
            bpLow += f * bpBand;

            float envSplash = Mathf.Clamp01(t / 0.012f) * Mathf.Exp(-t * 11.5f);
            float bubble = Mathf.Sin(2f * Mathf.PI * (680f + 260f * Mathf.Sin(t * 58f + varian)) * t) * Mathf.Exp(-t * 19f) * 0.22f;

            data[i] = bpBand * envSplash * 0.90f + bubble;
        }

        RapikanDanNormalisasi(data, 0.80f, 0.004f, 0.04f);
        return data;
    }

    public static float[] SintesisFootstepBatu(int varian)
    {
        System.Random rng = new System.Random(4409 + varian * 5381);
        int len = Mathf.RoundToInt(SampleRate * 0.17f);
        float[] data = new float[len];

        float lp = 0f;
        float hpPrev = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);
            lp += 0.35f * (n - lp);
            float grit = n - hpPrev;
            hpPrev = n * 0.7f;

            float thud = Mathf.Sin(2f * Mathf.PI * (115f + varian * 10f) * Mathf.Exp(-t * 18f) * t) * Mathf.Exp(-t * 48f) * 0.55f;
            float tap = (lp * 0.65f + grit * 0.28f) * Mathf.Exp(-t * 58f);

            data[i] = thud + tap;
        }

        RapikanDanNormalisasi(data, 0.78f, 0.002f, 0.02f);
        return data;
    }

    public static float[] SintesisLompat()
    {
        System.Random rng = new System.Random(5501);
        int len = Mathf.RoundToInt(SampleRate * 0.24f);
        float[] data = new float[len];
        float bpLow = 0f;
        float bpBand = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);

            float sweepFreq = Mathf.Lerp(220f, 680f, Mathf.Clamp01(t / 0.18f));
            float f = 2f * Mathf.Sin(Mathf.PI * sweepFreq / SampleRate);
            float hp = n - bpLow - 0.55f * bpBand;
            bpBand += f * hp;
            bpLow += f * bpBand;

            float pushOff = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 165f, t * 3.5f) * t) * Mathf.Exp(-t * 22f) * 0.48f;
            float whoosh = bpBand * Mathf.Clamp01(t / 0.025f) * Mathf.Exp(-t * 13f) * 0.85f;
            data[i] = pushOff + whoosh;
        }

        RapikanDanNormalisasi(data, 0.75f, 0.004f, 0.03f);
        return data;
    }

    public static float[] SintesisMendarat()
    {
        System.Random rng = new System.Random(5509);
        int len = Mathf.RoundToInt(SampleRate * 0.28f);
        float[] data = new float[len];
        float lp1 = 0f;
        float lp2 = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);
            lp1 += 0.12f * (n - lp1);
            lp2 += 0.28f * (n - lp2);

            // Dua sepatu mendarat berurutan sangat rapat (0 ms dan 28 ms) agar terasa berbobot
            float boot1 = (Mathf.Sin(2f * Mathf.PI * 82f * Mathf.Exp(-t * 20f) * t) * 0.65f + lp1 * 0.9f) * Mathf.Exp(-t * 32f);
            float t2 = Mathf.Max(0f, t - 0.028f);
            float env2 = t >= 0.028f ? Mathf.Exp(-t2 * 28f) : 0f;
            float boot2 = (Mathf.Sin(2f * Mathf.PI * 74f * Mathf.Exp(-t2 * 18f) * t2) * 0.55f + lp2 * 0.75f) * env2;

            data[i] = boot1 + boot2;
        }

        RapikanDanNormalisasi(data, 0.86f, 0.003f, 0.04f);
        return data;
    }

    public static float[] SintesisAparMulai()
    {
        System.Random rng = new System.Random(6607);
        int len = Mathf.RoundToInt(SampleRate * 0.22f);
        float[] data = new float[len];
        float bpLow = 0f;
        float bpBand = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);

            // Klik tuas logam + semburan awal tekanan tinggi
            float metalClick = Mathf.Sin(2f * Mathf.PI * 1650f * t) * Mathf.Exp(-t * 140f) * 0.45f;
            float cutoff = Mathf.Lerp(3200f, 1650f, Mathf.Clamp01(t / 0.18f));
            float f = 2f * Mathf.Sin(Mathf.PI * cutoff / SampleRate);
            float hp = n - bpLow - 0.5f * bpBand;
            bpBand += f * hp;
            bpLow += f * bpBand;

            float burst = bpBand * Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-t * 8.5f) * 0.95f;
            data[i] = metalClick + burst;
        }

        RapikanDanNormalisasi(data, 0.80f, 0.002f, 0.03f);
        return data;
    }

    public static float[] SintesisAparLoop()
    {
        System.Random rng = new System.Random(6619);
        int durSamples = Mathf.RoundToInt(SampleRate * 2.2f);
        int fadeSamples = Mathf.RoundToInt(SampleRate * 0.25f);
        int totalRaw = durSamples + fadeSamples;
        float[] raw = new float[totalRaw];

        float b1Low = 0f, b1Band = 0f;
        float b2Low = 0f, b2Band = 0f;
        float lpRumble = 0f;

        for (int i = 0; i < totalRaw; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);

            float mod = 1f + 0.08f * Mathf.Sin(2f * Mathf.PI * 6.5f * t) + 0.05f * Mathf.Sin(2f * Mathf.PI * 17f * t);
            float f1 = 2f * Mathf.Sin(Mathf.PI * (1250f * mod) / SampleRate);
            float f2 = 2f * Mathf.Sin(Mathf.PI * (3100f * mod) / SampleRate);

            float hp1 = n - b1Low - 0.55f * b1Band;
            b1Band += f1 * hp1;
            b1Low += f1 * b1Band;

            float hp2 = n - b2Low - 0.65f * b2Band;
            b2Band += f2 * hp2;
            b2Low += f2 * b2Band;

            lpRumble += 0.04f * (n - lpRumble);

            raw[i] = b1Band * 0.52f + b2Band * 0.36f + lpRumble * 0.40f;
        }

        return BuatLoopCrossfadeMulus(raw, durSamples, fadeSamples, 0.72f);
    }

    public static float[] SintesisAyunan(bool berat)
    {
        System.Random rng = new System.Random(berat ? 7103 : 7109);
        float dur = berat ? 0.28f : 0.22f;
        int len = Mathf.RoundToInt(SampleRate * dur);
        float[] data = new float[len];
        float bpLow = 0f, bpBand = 0f;

        for (int i = 0; i < len; i++)
        {
            float u = (float)i / len;
            float n = NextWhite(rng);

            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.78f));
            float baseHz = berat ? 190f : 310f;
            float peakHz = berat ? 580f : 980f;
            float cutoff = Mathf.Lerp(baseHz, peakHz, env);
            float f = 2f * Mathf.Sin(Mathf.PI * cutoff / SampleRate);

            float hp = n - bpLow - 0.45f * bpBand;
            bpBand += f * hp;
            bpLow += f * bpBand;

            data[i] = bpBand * env * env;
        }

        RapikanDanNormalisasi(data, 0.74f, 0.005f, 0.025f);
        return data;
    }

    public static float[] SintesisCangkulTanah()
    {
        System.Random rng = new System.Random(7211);
        int len = Mathf.RoundToInt(SampleRate * 0.30f);
        float[] data = new float[len];
        float lpSoil = 0f;
        float bpLow = 0f, bpBand = 0f;
        float fGravel = 2f * Mathf.Sin(Mathf.PI * 1450f / SampleRate);

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);
            lpSoil += 0.14f * (n - lpSoil);

            float hp = n - bpLow - 0.42f * bpBand;
            bpBand += fGravel * hp;
            bpLow += fGravel * bpBand;

            // Denting bilah besi cangkul menancap tanah + gemburan kerikil/tanah
            float blade = (Mathf.Sin(2f * Mathf.PI * 540f * t) * 0.36f + Mathf.Sin(2f * Mathf.PI * 865f * t) * 0.22f) * Mathf.Exp(-t * 58f);
            float earthThud = (Mathf.Sin(2f * Mathf.PI * 95f * Mathf.Exp(-t * 16f) * t) * 0.65f + lpSoil * 0.95f) * Mathf.Exp(-t * 24f);
            float gravel = bpBand * Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * 14f) * 0.75f;

            data[i] = blade + earthThud + gravel;
        }

        RapikanDanNormalisasi(data, 0.86f, 0.002f, 0.035f);
        return data;
    }

    public static float[] SintesisSapuanJaring()
    {
        System.Random rng = new System.Random(7307);
        int len = Mathf.RoundToInt(SampleRate * 0.30f);
        float[] data = new float[len];
        float bpLow = 0f, bpBand = 0f;

        for (int i = 0; i < len; i++)
        {
            float u = (float)i / len;
            float n = NextWhite(rng);

            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.72f));
            float cutoff = Mathf.Lerp(320f, 1450f, env);
            float f = 2f * Mathf.Sin(Mathf.PI * cutoff / SampleRate);

            float hp = n - bpLow - 0.38f * bpBand;
            bpBand += f * hp;
            bpLow += f * bpBand;

            float fabricRustle = bpBand * (0.75f + 0.25f * Mathf.Sin(u * 95f)) * env;
            data[i] = fabricRustle;
        }

        RapikanDanNormalisasi(data, 0.78f, 0.005f, 0.03f);
        return data;
    }

    public static float[] SintesisApiBerkobarLoop()
    {
        System.Random rng = new System.Random(8101);
        int durSamples = Mathf.RoundToInt(SampleRate * 3.6f);
        int fadeSamples = Mathf.RoundToInt(SampleRate * 0.4f);
        int totalRaw = durSamples + fadeSamples;
        float[] raw = new float[totalRaw];

        float roarLp1 = 0f;
        float roarLp2 = 0f;
        float crackleEnv = 0f;
        float crackleFreq = 2200f;
        float bpLow = 0f, bpBand = 0f;

        for (int i = 0; i < totalRaw; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);

            // 1. Gemuruh hangat lidah api frekuensi rendah-menengah
            roarLp1 += 0.028f * (n - roarLp1);
            roarLp2 += 0.085f * (roarLp1 - roarLp2);
            float flameFlutter = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 3.2f * t + Mathf.Sin(t * 7.5f));
            float roar = (roarLp2 * 1.9f + roarLp1 * 0.55f) * flameFlutter;

            // 2. Letupan & gemeretak ranting kayu terbakar secara acak alami
            if (rng.NextDouble() < 0.0016)
            {
                crackleEnv = 0.45f + (float)rng.NextDouble() * 0.55f;
                crackleFreq = 1400f + (float)rng.NextDouble() * 2600f;
            }
            crackleEnv *= 0.986f;

            float f = 2f * Mathf.Sin(Mathf.PI * crackleFreq / SampleRate);
            float hp = n - bpLow - 0.35f * bpBand;
            bpBand += f * hp;
            bpLow += f * bpBand;

            raw[i] = roar + (bpBand * crackleEnv * 0.65f);
        }

        return BuatLoopCrossfadeMulus(raw, durSamples, fadeSamples, 0.80f);
    }

    public static float[] SintesisDesisApi()
    {
        System.Random rng = new System.Random(8209);
        int len = Mathf.RoundToInt(SampleRate * 0.52f);
        float[] data = new float[len];
        float bpLow = 0f, bpBand = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);

            float cutoff = Mathf.Lerp(3800f, 1600f, t / 0.52f);
            float f = 2f * Mathf.Sin(Mathf.PI * cutoff / SampleRate);
            float hp = n - bpLow - 0.55f * bpBand;
            bpBand += f * hp;
            bpLow += f * bpBand;

            float env = Mathf.Clamp01(t / 0.025f) * Mathf.Exp(-t * 5.2f);
            data[i] = bpBand * env;
        }

        RapikanDanNormalisasi(data, 0.72f, 0.005f, 0.06f);
        return data;
    }

    public static float[] SintesisSuksesPadam(bool semuaPadam)
    {
        float dur = semuaPadam ? 0.78f : 0.42f;
        int len = Mathf.RoundToInt(SampleRate * dur);
        float[] data = new float[len];

        // Akor konfirmasi hangat & jernih (C5 -> G5, atau C5 -> E5 -> G5 -> C6 bila semua api padam)
        float[] notes = semuaPadam
            ? new float[] { 523.25f, 659.25f, 783.99f, 1046.50f }
            : new float[] { 587.33f, 880.00f };
        float[] starts = semuaPadam
            ? new float[] { 0.00f, 0.09f, 0.18f, 0.28f }
            : new float[] { 0.00f, 0.09f };

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float sum = 0f;

            for (int k = 0; k < notes.Length; k++)
            {
                float dt = t - starts[k];
                if (dt < 0f) continue;
                float env = Mathf.Clamp01(dt / 0.006f) * Mathf.Exp(-dt * (semuaPadam ? 5.8f : 8.5f));
                float tone = Mathf.Sin(2f * Mathf.PI * notes[k] * dt) + 0.25f * Mathf.Sin(2f * Mathf.PI * notes[k] * 2f * dt);
                sum += tone * env * 0.42f;
            }

            data[i] = sum;
        }

        RapikanDanNormalisasi(data, 0.76f, 0.003f, 0.04f);
        return data;
    }

    public static float[] SintesisAmbilItem()
    {
        System.Random rng = new System.Random(9001);
        int len = Mathf.RoundToInt(SampleRate * 0.22f);
        float[] data = new float[len];
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);
            lp += 0.22f * (n - lp);

            float grabRustle = lp * Mathf.Exp(-t * 28f) * 0.55f;
            float t2 = Mathf.Max(0f, t - 0.035f);
            float chime = t >= 0.035f
                ? Mathf.Sin(2f * Mathf.PI * 740f * t2) * Mathf.Exp(-t2 * 18f) * 0.45f
                : 0f;
            float chime1 = Mathf.Sin(2f * Mathf.PI * 554.37f * t) * Mathf.Exp(-t * 22f) * 0.35f;

            data[i] = grabRustle + chime1 + chime;
        }

        RapikanDanNormalisasi(data, 0.76f, 0.003f, 0.03f);
        return data;
    }

    public static float[] SintesisJatuhkanItem()
    {
        System.Random rng = new System.Random(9013);
        int len = Mathf.RoundToInt(SampleRate * 0.20f);
        float[] data = new float[len];
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);
            lp += 0.16f * (n - lp);

            float dropTone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 125f, t * 5f) * t) * Mathf.Exp(-t * 24f) * 0.55f;
            data[i] = dropTone + lp * Mathf.Exp(-t * 30f) * 0.45f;
        }

        RapikanDanNormalisasi(data, 0.72f, 0.003f, 0.03f);
        return data;
    }

    public static float[] SintesisGantiSlot()
    {
        System.Random rng = new System.Random(9029);
        int len = Mathf.RoundToInt(SampleRate * 0.09f);
        float[] data = new float[len];
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);
            lp += 0.28f * (n - lp);

            float click = Mathf.Sin(2f * Mathf.PI * 460f * t) * Mathf.Exp(-t * 65f) * 0.45f;
            data[i] = click + lp * Mathf.Exp(-t * 48f) * 0.40f;
        }

        RapikanDanNormalisasi(data, 0.58f, 0.002f, 0.015f);
        return data;
    }

    public static float[] SintesisPakaiKonsumabel(bool oksigen)
    {
        System.Random rng = new System.Random(oksigen ? 9103 : 9109);
        int len = Mathf.RoundToInt(SampleRate * 0.38f);
        float[] data = new float[len];
        float lp = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);
            lp += (oksigen ? 0.35f : 0.12f) * (n - lp);

            if (oksigen)
            {
                float hiss = lp * Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 8.5f) * 0.65f;
                float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(520f, 780f, t * 2.5f) * t) * Mathf.Exp(-t * 10f) * 0.35f;
                data[i] = hiss + tone;
            }
            else
            {
                float c1 = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * Mathf.Exp(-t * 11f) * 0.45f;
                float t2 = Mathf.Max(0f, t - 0.08f);
                float c2 = t >= 0.08f ? Mathf.Sin(2f * Mathf.PI * 659.25f * t2) * Mathf.Exp(-t2 * 9f) * 0.45f : 0f;
                data[i] = c1 + c2;
            }
        }

        RapikanDanNormalisasi(data, 0.74f, 0.003f, 0.04f);
        return data;
    }

    public static float[] SintesisBatukAsap()
    {
        System.Random rng = new System.Random(9203);
        int len = Mathf.RoundToInt(SampleRate * 0.36f);
        float[] data = new float[len];
        float bpLow = 0f, bpBand = 0f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);

            // Dua embusan batuk teredam (0.00s dan 0.17s)
            float burst1 = Mathf.Exp(-t * 22f) * Mathf.Clamp01(t / 0.008f);
            float t2 = Mathf.Max(0f, t - 0.17f);
            float burst2 = t >= 0.17f ? Mathf.Exp(-t2 * 19f) * Mathf.Clamp01(t2 / 0.008f) * 0.78f : 0f;
            float env = burst1 + burst2;

            float f = 2f * Mathf.Sin(Mathf.PI * 480f / SampleRate);
            float hp = n - bpLow - 0.32f * bpBand;
            bpBand += f * hp;
            bpLow += f * bpBand;

            float chest = Mathf.Sin(2f * Mathf.PI * 145f * t + Mathf.Sin(t * 90f) * 1.5f) * 0.32f;
            data[i] = (bpBand * 0.85f + chest) * env;
        }

        RapikanDanNormalisasi(data, 0.68f, 0.004f, 0.04f);
        return data;
    }

    public static float[] SintesisNapasLelah()
    {
        System.Random rng = new System.Random(9221);
        int len = Mathf.RoundToInt(SampleRate * 0.45f);
        float[] data = new float[len];
        float bpLow = 0f, bpBand = 0f;

        for (int i = 0; i < len; i++)
        {
            float u = (float)i / len;
            float n = NextWhite(rng);
            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.65f));

            float cutoff = Mathf.Lerp(780f, 420f, u);
            float f = 2f * Mathf.Sin(Mathf.PI * cutoff / SampleRate);
            float hp = n - bpLow - 0.45f * bpBand;
            bpBand += f * hp;
            bpLow += f * bpBand;

            data[i] = bpBand * env;
        }

        RapikanDanNormalisasi(data, 0.60f, 0.01f, 0.05f);
        return data;
    }

    public static float[] SintesisDetakJantung()
    {
        int len = Mathf.RoundToInt(SampleRate * 0.48f);
        float[] data = new float[len];

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;

            // "Lub-Dub" frekuensi rendah realistis
            float lub = Mathf.Sin(2f * Mathf.PI * 58f * Mathf.Exp(-t * 8f) * t) * Mathf.Exp(-t * 24f) * Mathf.Clamp01(t / 0.008f);
            float t2 = Mathf.Max(0f, t - 0.19f);
            float dub = t >= 0.19f
                ? Mathf.Sin(2f * Mathf.PI * 68f * Mathf.Exp(-t2 * 9f) * t2) * Mathf.Exp(-t2 * 28f) * Mathf.Clamp01(t2 / 0.008f) * 0.78f
                : 0f;

            data[i] = lub + dub;
        }

        RapikanDanNormalisasi(data, 0.80f, 0.005f, 0.04f);
        return data;
    }

    public static float[] SintesisAmbienceHutanLoop()
    {
        System.Random rng = new System.Random(9501);
        int durSamples = Mathf.RoundToInt(SampleRate * 5.2f);
        int fadeSamples = Mathf.RoundToInt(SampleRate * 0.6f);
        int totalRaw = durSamples + fadeSamples;
        float[] raw = new float[totalRaw];

        float windLp = 0f;
        float leafBpLow = 0f, leafBpBand = 0f;

        for (int i = 0; i < totalRaw; i++)
        {
            float t = (float)i / SampleRate;
            float n = NextWhite(rng);

            // Desir angin lembut menyapu pepohonan hutan
            float swell = 0.58f + 0.42f * Mathf.Sin(2f * Mathf.PI * 0.19f * t);
            windLp += 0.018f * (n - windLp);

            float leafCutoff = 920f + 320f * Mathf.Sin(2f * Mathf.PI * 0.27f * t + 1.1f);
            float fLeaf = 2f * Mathf.Sin(Mathf.PI * leafCutoff / SampleRate);
            float hp = n - leafBpLow - 0.65f * leafBpBand;
            leafBpBand += fLeaf * hp;
            leafBpLow += fLeaf * leafBpBand;

            // Kicau burung hutan samar di kejauhan sekitar detik ke-1.6 & ke-3.8
            float bird = 0f;
            float tb1 = t - 1.55f;
            if (tb1 >= 0f && tb1 < 0.22f)
            {
                float envB = Mathf.Sin(Mathf.PI * (tb1 / 0.22f));
                float freqB = 2350f + 420f * Mathf.Sin(2f * Mathf.PI * 14f * tb1);
                bird += Mathf.Sin(2f * Mathf.PI * freqB * tb1) * envB * 0.045f;
            }
            float tb2 = t - 1.84f;
            if (tb2 >= 0f && tb2 < 0.18f)
            {
                float envB = Mathf.Sin(Mathf.PI * (tb2 / 0.18f));
                float freqB = 2680f - 340f * (tb2 / 0.18f);
                bird += Mathf.Sin(2f * Mathf.PI * freqB * tb2) * envB * 0.038f;
            }

            raw[i] = (windLp * 1.45f + leafBpBand * 0.16f) * swell + bird;
        }

        return BuatLoopCrossfadeMulus(raw, durSamples, fadeSamples, 0.48f);
    }

    public static float[] SintesisUiHover()
    {
        int len = Mathf.RoundToInt(SampleRate * 0.045f);
        float[] data = new float[len];

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 95f);
            data[i] = Mathf.Sin(2f * Mathf.PI * 920f * t) * env;
        }

        RapikanDanNormalisasi(data, 0.36f, 0.002f, 0.01f);
        return data;
    }

    public static float[] SintesisUiKlik(bool kembali)
    {
        int len = Mathf.RoundToInt(SampleRate * 0.11f);
        float[] data = new float[len];

        float fAwal = kembali ? 660f : 540f;
        float fAkhir = kembali ? 440f : 780f;

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float freq = t < 0.038f ? fAwal : fAkhir;
            float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 36f);
            data[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) + 0.2f * Mathf.Sin(2f * Mathf.PI * freq * 2f * t)) * env;
        }

        RapikanDanNormalisasi(data, 0.62f, 0.002f, 0.02f);
        return data;
    }

    public static float[] SintesisPauseToggle(bool buka)
    {
        int len = Mathf.RoundToInt(SampleRate * 0.16f);
        float[] data = new float[len];

        for (int i = 0; i < len; i++)
        {
            float t = (float)i / SampleRate;
            float u = (float)i / len;
            float freq = buka ? Mathf.Lerp(420f, 290f, u) : Mathf.Lerp(310f, 490f, u);
            float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 22f);
            data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env;
        }

        RapikanDanNormalisasi(data, 0.52f, 0.003f, 0.025f);
        return data;
    }

    // =========================================================================
    // UTILITAS PEMBUATAN AUDIOCLIP, LOOP CROSSFADE, & ENCODER WAV 16-BIT
    // =========================================================================

    private static AudioClip BuatClip(string nama, float[] samples)
    {
        AudioClip clip = AudioClip.Create(nama, samples.Length, 1, SampleRate, false);
        clip.hideFlags = HideFlags.DontSave;
        clip.SetData(samples, 0);
        return clip;
    }

    private static float NextWhite(System.Random rng)
    {
        return (float)(rng.NextDouble() * 2.0 - 1.0);
    }

    private static float[] BuatLoopCrossfadeMulus(float[] raw, int durSamples, int fadeSamples, float puncakTarget)
    {
        float[] hasil = new float[durSamples];
        Array.Copy(raw, 0, hasil, 0, durSamples);

        // Crossfade ekor ke awal agar sambungan loop 100% mulus tanpa bunyi klik
        for (int i = 0; i < fadeSamples; i++)
        {
            float alpha = (float)i / fadeSamples;
            float wMasuk = Mathf.Sin(alpha * Mathf.PI * 0.5f);
            float wKeluar = Mathf.Cos(alpha * Mathf.PI * 0.5f);
            hasil[i] = hasil[i] * wMasuk + raw[durSamples + i] * wKeluar;
        }

        // Hilangkan DC offset & normalisasi
        double jumlah = 0.0;
        for (int i = 0; i < durSamples; i++) jumlah += hasil[i];
        float rata = (float)(jumlah / durSamples);

        float maks = 0.0001f;
        for (int i = 0; i < durSamples; i++)
        {
            hasil[i] -= rata;
            float a = Mathf.Abs(hasil[i]);
            if (a > maks) maks = a;
        }

        float skala = puncakTarget / maks;
        for (int i = 0; i < durSamples; i++)
        {
            hasil[i] = Mathf.Clamp(hasil[i] * skala, -0.96f, 0.96f);
        }

        return hasil;
    }

    // =========================================================================
    // SINTESIS SUARA SATWA HUTAN (RUSA, KELINCI, RUBAH, BURUNG, SERIGALA, BERUANG)
    // =========================================================================

    private static float[] SintesisSuaraRusa()
    {
        // Lenguhan lembut & nasal khas rusa hutan (grunt / bleat hangat)
        int n = Mathf.RoundToInt(0.68f * SampleRate);
        float[] d = new float[n];
        System.Random rng = new System.Random(7101);
        float ph1 = 0f, ph2 = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SampleRate;
            float u = (float)i / n;
            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.72f)) * Mathf.Exp(-1.6f * u);
            float f0 = Mathf.Lerp(265f, 185f, u) + Mathf.Sin(t * 26f) * 9f;
            ph1 += (2f * Mathf.PI * f0) / SampleRate;
            ph2 += (2f * Mathf.PI * f0 * 2.02f) / SampleRate;

            float suara = Mathf.Sin(ph1) * 0.62f + Mathf.Sin(ph2) * 0.28f + Mathf.Sin(ph1 * 3f) * 0.12f;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, noise, 0.14f);
            d[i] = (suara * 0.85f + lp * 0.25f) * env;
        }

        RapikanDanNormalisasi(d, 0.80f, 0.025f, 0.10f);
        return d;
    }

    private static float[] SintesisSuaraKelinci()
    {
        // Cicit halus ganda + ketukan kaki mungil khas kelinci
        int n = Mathf.RoundToInt(0.42f * SampleRate);
        float[] d = new float[n];
        float ph = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SampleRate;
            float env1 = t < 0.13f ? Mathf.Sin(Mathf.PI * (t / 0.13f)) : 0f;
            float env2 = (t >= 0.19f && t < 0.34f) ? Mathf.Sin(Mathf.PI * ((t - 0.19f) / 0.15f)) * 0.82f : 0f;
            float env = Mathf.Max(env1, env2);

            float freq = env1 > 0f
                ? Mathf.Lerp(1180f, 1680f, t / 0.13f)
                : Mathf.Lerp(1420f, 1120f, Mathf.Clamp01((t - 0.19f) / 0.15f));

            ph += (2f * Mathf.PI * freq) / SampleRate;
            float chirp = (Mathf.Sin(ph) * 0.78f + Mathf.Sin(ph * 2f) * 0.22f) * env;
            d[i] = chirp;
        }

        RapikanDanNormalisasi(d, 0.72f, 0.01f, 0.04f);
        return d;
    }

    private static float[] SintesisSuaraRubah()
    {
        // Gonggongan tajam pendek ganda khas rubah ("yip-yap!")
        int n = Mathf.RoundToInt(0.56f * SampleRate);
        float[] d = new float[n];
        System.Random rng = new System.Random(7103);
        float ph = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SampleRate;
            float env1 = t < 0.19f ? Mathf.Sin(Mathf.PI * Mathf.Pow(t / 0.19f, 0.65f)) : 0f;
            float env2 = (t >= 0.26f && t < 0.49f) ? Mathf.Sin(Mathf.PI * Mathf.Pow((t - 0.26f) / 0.23f, 0.65f)) * 0.88f : 0f;
            float env = Mathf.Max(env1, env2);

            float f = 620f;
            if (env1 > 0f)
            {
                float k = t / 0.19f;
                f = k < 0.35f ? Mathf.Lerp(540f, 1180f, k / 0.35f) : Mathf.Lerp(1180f, 510f, (k - 0.35f) / 0.65f);
            }
            else if (env2 > 0f)
            {
                float k = (t - 0.26f) / 0.23f;
                f = k < 0.30f ? Mathf.Lerp(480f, 1020f, k / 0.30f) : Mathf.Lerp(1020f, 430f, (k - 0.30f) / 0.70f);
            }

            ph += (2f * Mathf.PI * f) / SampleRate;
            float raw = Mathf.Sin(ph) * 0.65f + Mathf.Sin(ph * 2f) * 0.25f + Mathf.Sin(ph * 3f) * 0.12f;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, noise, 0.22f);
            d[i] = (raw + lp * 0.20f) * env;
        }

        RapikanDanNormalisasi(d, 0.82f, 0.01f, 0.05f);
        return d;
    }

    private static float[] SintesisSuaraBurung()
    {
        // Kicauan merdu multi-nada khas burung hutan
        int n = Mathf.RoundToInt(0.76f * SampleRate);
        float[] d = new float[n];
        float ph = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SampleRate;
            float env = 0f;
            float freq = 2600f;

            if (t < 0.16f)
            {
                float k = t / 0.16f;
                env = Mathf.Sin(Mathf.PI * k);
                freq = Mathf.Lerp(2350f, 3450f, k);
            }
            else if (t >= 0.21f && t < 0.36f)
            {
                float k = (t - 0.21f) / 0.15f;
                env = Mathf.Sin(Mathf.PI * k) * 0.9f;
                freq = Mathf.Lerp(3300f, 2550f, k) + Mathf.Sin(t * 95f) * 140f;
            }
            else if (t >= 0.44f && t < 0.72f)
            {
                float k = (t - 0.44f) / 0.28f;
                env = Mathf.Sin(Mathf.PI * k) * 0.85f;
                freq = Mathf.Lerp(2700f, 3650f, Mathf.Sin(k * Mathf.PI)) + Mathf.Sin(t * 115f) * 180f;
            }

            ph += (2f * Mathf.PI * freq) / SampleRate;
            d[i] = (Mathf.Sin(ph) * 0.82f + Mathf.Sin(ph * 2f) * 0.18f) * env;
        }

        RapikanDanNormalisasi(d, 0.78f, 0.01f, 0.04f);
        return d;
    }

    private static float[] SintesisLolonganSerigala()
    {
        // Lolongan serigala memanggil kawanan ("Awoooooo!") naik lalu turun dengan vibrato mistis
        int n = Mathf.RoundToInt(1.65f * SampleRate);
        float[] d = new float[n];
        System.Random rng = new System.Random(7105);
        float ph = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SampleRate;
            float u = (float)i / n;

            float env = u < 0.18f
                ? Mathf.SmoothStep(0f, 1f, u / 0.18f)
                : (u > 0.72f ? Mathf.SmoothStep(1f, 0f, (u - 0.72f) / 0.28f) : 1f);

            float pitch;
            if (u < 0.28f) pitch = Mathf.Lerp(260f, 540f, Mathf.SmoothStep(0f, 1f, u / 0.28f));
            else if (u < 0.65f) pitch = Mathf.Lerp(540f, 495f, (u - 0.28f) / 0.37f);
            else pitch = Mathf.Lerp(495f, 310f, (u - 0.65f) / 0.35f);

            float vibrato = Mathf.Sin(t * 29f) * 11f * Mathf.Clamp01(u * 3f);
            ph += (2f * Mathf.PI * (pitch + vibrato)) / SampleRate;

            float tone = Mathf.Sin(ph) * 0.64f + Mathf.Sin(ph * 2f) * 0.24f + Mathf.Sin(ph * 3f) * 0.10f;
            float breath = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, breath, 0.12f);
            d[i] = (tone + lp * 0.18f) * env;
        }

        RapikanDanNormalisasi(d, 0.90f, 0.04f, 0.18f);
        return d;
    }

    private static float[] SintesisGeramanSerigala()
    {
        // Geraman & gonggongan agresif serigala saat menyerang
        int n = Mathf.RoundToInt(0.62f * SampleRate);
        float[] d = new float[n];
        System.Random rng = new System.Random(7106);
        float ph = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SampleRate;
            float u = (float)i / n;
            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.55f));
            float f = Mathf.Lerp(210f, 125f, u) + Mathf.Sin(t * 68f) * 18f;
            ph += (2f * Mathf.PI * f) / SampleRate;

            float growl = (float)Math.Tanh((Mathf.Sin(ph) * 1.4f + Mathf.Sin(ph * 2.5f) * 0.6f) * 1.6f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, noise, 0.28f);
            d[i] = (growl * 0.68f + lp * 0.42f) * env;
        }

        RapikanDanNormalisasi(d, 0.90f, 0.015f, 0.08f);
        return d;
    }

    private static float[] SintesisAumanBeruang(bool serang)
    {
        // Auman berat & menggelegar khas beruang hutan (bass dada + geraman tenggorokan)
        float durasi = serang ? 0.72f : 1.35f;
        int n = Mathf.RoundToInt(durasi * SampleRate);
        float[] d = new float[n];
        System.Random rng = new System.Random(serang ? 7108 : 7107);
        float ph1 = 0f, ph2 = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SampleRate;
            float u = (float)i / n;
            float env = u < 0.14f
                ? Mathf.SmoothStep(0f, 1f, u / 0.14f)
                : Mathf.Pow(Mathf.Clamp01(1f - (u - 0.14f) / 0.86f), 0.75f);

            float f0 = serang
                ? Mathf.Lerp(135f, 78f, u) + Mathf.Sin(t * 48f) * 14f
                : Mathf.Lerp(118f, 68f, u) + Mathf.Sin(t * 36f) * 12f;

            ph1 += (2f * Mathf.PI * f0) / SampleRate;
            ph2 += (2f * Mathf.PI * f0 * 1.52f) / SampleRate;

            float bass = (float)Math.Tanh((Mathf.Sin(ph1) * 1.5f + Mathf.Sin(ph2) * 0.85f + Mathf.Sin(ph1 * 3f) * 0.45f) * 1.85f);
            float grit = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, grit, 0.20f);

            float modulasiGeram = 0.75f + 0.25f * Mathf.Sin(t * 42f);
            d[i] = (bass * 0.72f + lp * 0.44f) * env * modulasiGeram;
        }

        RapikanDanNormalisasi(d, 0.94f, 0.02f, 0.14f);
        return d;
    }

    private static void RapikanDanNormalisasi(float[] data, float puncakTarget, float fadeInDetik, float fadeOutDetik)
    {
        int n = data.Length;
        if (n == 0) return;

        double total = 0.0;
        for (int i = 0; i < n; i++) total += data[i];
        float dc = (float)(total / n);

        int fadeIn = Mathf.Clamp(Mathf.RoundToInt(fadeInDetik * SampleRate), 1, n / 3);
        int fadeOut = Mathf.Clamp(Mathf.RoundToInt(fadeOutDetik * SampleRate), 1, n / 2);

        float maks = 0.0001f;
        for (int i = 0; i < n; i++)
        {
            float v = data[i] - dc;
            if (i < fadeIn) v *= (float)i / fadeIn;
            if (i >= n - fadeOut) v *= (float)(n - 1 - i) / fadeOut;
            data[i] = v;

            float abs = Mathf.Abs(v);
            if (abs > maks) maks = abs;
        }

        float gain = puncakTarget / maks;
        for (int i = 0; i < n; i++)
        {
            data[i] = Mathf.Clamp(data[i] * gain, -0.96f, 0.96f);
        }
    }

    /// <summary>
    /// Menyimpan array sampel float (-1..1) ke berkas .wav PCM 16-bit standar.
    /// </summary>
    public static void SimpanSampelKeWav(string pathLengkap, float[] samples, int sampleRate = SampleRate)
    {
        string dir = Path.GetDirectoryName(pathLengkap);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        int subchunk2Size = samples.Length * 2;
        using (FileStream fs = new FileStream(pathLengkap, FileMode.Create, FileAccess.Write))
        using (BinaryWriter bw = new BinaryWriter(fs, Encoding.ASCII))
        {
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + subchunk2Size);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));

            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);

            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(subchunk2Size);

            for (int i = 0; i < samples.Length; i++)
            {
                float clamped = Mathf.Clamp(samples[i], -1f, 1f);
                short pcm = (short)Mathf.RoundToInt(clamped * 32767f);
                bw.Write(pcm);
            }
        }
    }
}
