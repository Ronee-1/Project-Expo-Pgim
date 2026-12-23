using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tema UI Papan Kayu Prosedural (Rustic Wooden Board &amp; Plank Style) untuk seluruh antarmuka game:
/// - Menghasilkan Sprite 9-slice berkualitas tinggi lengkap dengan serat kayu, sambungan papan,
///   bingkai ukir gelap, highlight bevel hangat, serta paku/paku keling besi di tiap sudut.
/// - Dipakai bersama oleh GameMenuController, PlayerHUD, PlayerInventorySystem,
///   VillageShopSystem, DayCycleEconomyManager, dan StoryCutsceneAndTutorialManager.
/// </summary>
public static class WoodUiTheme
{
    public static readonly Color WarnaTeksKrem = new Color(0.99f, 0.96f, 0.89f, 1f);
    public static readonly Color WarnaTeksSubjudul = new Color(0.89f, 0.81f, 0.68f, 0.96f);
    public static readonly Color WarnaJudulEmas = new Color(1.00f, 0.83f, 0.38f, 1f);
    public static readonly Color WarnaAksenBingkai = new Color(0.86f, 0.66f, 0.36f, 0.92f);
    public static readonly Color WarnaTintPapanUtama = new Color(1.00f, 0.98f, 0.95f, 0.97f);
    public static readonly Color WarnaTintPapanHud = new Color(0.96f, 0.92f, 0.86f, 0.92f);
    public static readonly Color WarnaTintSlotNormal = new Color(0.84f, 0.78f, 0.70f, 0.92f);
    public static readonly Color WarnaTintSlotAktif = new Color(1.00f, 0.94f, 0.82f, 0.98f);
    public static readonly Color WarnaTombolNormal = new Color(0.95f, 0.90f, 0.82f, 0.97f);
    public static readonly Color WarnaTombolUtama = new Color(0.96f, 0.76f, 0.42f, 0.98f);
    public static readonly Color WarnaTombolHijau = new Color(0.56f, 0.86f, 0.56f, 0.98f);
    public static readonly Color WarnaTombolBahaya = new Color(0.94f, 0.50f, 0.44f, 0.98f);

    private static Sprite _papanUtama;
    private static Sprite _papanGelap;
    private static Sprite _papanTombol;
    private static Sprite _bingkaiKayu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        _papanUtama = null;
        _papanGelap = null;
        _papanTombol = null;
        _bingkaiKayu = null;
    }

    public static Sprite SpritePapanUtama
    {
        get
        {
            if (_papanUtama == null)
            {
                _papanUtama = BuatSpritePapanKayu(
                    128, 128, 16,
                    new Color(0.32f, 0.20f, 0.11f, 1f),
                    new Color(0.24f, 0.14f, 0.08f, 1f),
                    new Color(0.14f, 0.08f, 0.04f, 1f),
                    new Color(0.52f, 0.36f, 0.21f, 1f),
                    true, 4
                );
            }
            return _papanUtama;
        }
    }

    public static Sprite SpritePapanGelap
    {
        get
        {
            if (_papanGelap == null)
            {
                _papanGelap = BuatSpritePapanKayu(
                    128, 128, 14,
                    new Color(0.21f, 0.13f, 0.08f, 1f),
                    new Color(0.15f, 0.09f, 0.05f, 1f),
                    new Color(0.09f, 0.05f, 0.03f, 1f),
                    new Color(0.42f, 0.28f, 0.16f, 1f),
                    true, 3
                );
            }
            return _papanGelap;
        }
    }

    public static Sprite SpritePapanTombol
    {
        get
        {
            if (_papanTombol == null)
            {
                _papanTombol = BuatSpritePapanKayu(
                    128, 64, 12,
                    new Color(0.45f, 0.29f, 0.15f, 1f),
                    new Color(0.34f, 0.20f, 0.10f, 1f),
                    new Color(0.17f, 0.09f, 0.04f, 1f),
                    new Color(0.68f, 0.49f, 0.28f, 1f),
                    true, 2
                );
            }
            return _papanTombol;
        }
    }

    public static Sprite SpriteBingkaiKayu
    {
        get
        {
            if (_bingkaiKayu == null)
            {
                _bingkaiKayu = BuatSpriteBingkaiKayu(128, 128, 16);
            }
            return _bingkaiKayu;
        }
    }

    /// <summary>
    /// Menerapkan tampilan papan kayu hangat (sprite 9-slice + tint) ke sebuah Image UI.
    /// </summary>
    public static void TerapkanPapanUtama(Image img, float alpha = 0.97f)
    {
        if (img == null) return;
        img.sprite = SpritePapanUtama;
        img.type = Image.Type.Sliced;
        img.color = new Color(1f, 0.98f, 0.95f, alpha);
    }

    public static void TerapkanPapanGelap(Image img, float alpha = 0.93f)
    {
        if (img == null) return;
        img.sprite = SpritePapanGelap;
        img.type = Image.Type.Sliced;
        img.color = new Color(0.98f, 0.95f, 0.90f, alpha);
    }

    public static void TerapkanTombolKayu(Image img, Color tint)
    {
        if (img == null) return;
        img.sprite = SpritePapanTombol;
        img.type = Image.Type.Sliced;
        img.color = tint;
    }

    public static void TerapkanBingkaiKayu(Image img, Color? tint = null)
    {
        if (img == null) return;
        img.sprite = SpriteBingkaiKayu;
        img.type = Image.Type.Sliced;
        img.color = tint ?? WarnaAksenBingkai;
    }

    public static void TambahBayanganTeks(GameObject teksObj)
    {
        if (teksObj == null) return;
        Shadow sh = teksObj.GetComponent<Shadow>();
        if (sh == null) sh = teksObj.AddComponent<Shadow>();
        sh.effectColor = new Color(0.08f, 0.04f, 0.01f, 0.85f);
        sh.effectDistance = new Vector2(1.4f, -1.6f);
    }

    private static Sprite BuatSpritePapanKayu(
        int w,
        int h,
        int radius,
        Color kayuTerang,
        Color kayuGelap,
        Color bingkaiGelap,
        Color bevelAtas,
        bool pasangPakuSudut,
        int jumlahPapan)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[w * h];

        float r = radius;
        float tebalFrame = 4.2f;
        float tebalBevel = 2.2f;

        for (int y = 0; y < h; y++)
        {
            float ny = (float)y / (h - 1);
            // Sambungan antar papan kayu horizontal
            float posisiPapan = ny * jumlahPapan;
            float fraksiPapan = posisiPapan - Mathf.Floor(posisiPapan);
            float garisSambung = (fraksiPapan < 0.045f || fraksiPapan > 0.955f) ? 1f : 0f;
            float variasiPapan = ((int)Mathf.Floor(posisiPapan) % 2 == 0) ? 0.04f : -0.04f;

            for (int x = 0; x < w; x++)
            {
                float nx = (float)x / (w - 1);

                // Signed distance kotak bersudut bulat
                float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (w - 1 - r)));
                float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (h - 1 - r)));
                float distCorner = Mathf.Sqrt(dx * dx + dy * dy);
                float alphaLuar = Mathf.Clamp01(r - distCorner + 0.5f);

                if (alphaLuar <= 0.001f)
                {
                    px[y * w + x] = new Color(0f, 0f, 0f, 0f);
                    continue;
                }

                // Jarak dari tepi terdekat
                float jarakTepi = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                float jarakBulat = r - distCorner;
                float distDalam = Mathf.Min(jarakTepi, jarakBulat);

                // Serat kayu horizontal organik (multi-octave wave + Perlin)
                float warp = Mathf.PerlinNoise(nx * 2.2f + 1.7f, ny * 6.5f + 3.1f) * 0.35f;
                float seratHalus = Mathf.Sin((ny * 26f + warp * 9f + nx * 1.4f) * Mathf.PI) * 0.5f + 0.5f;
                float seratNoise = Mathf.PerlinNoise(nx * 3.8f + 12.4f, ny * 22.0f + 5.2f);
                float faktorSerat = Mathf.Clamp01(seratHalus * 0.55f + seratNoise * 0.45f + variasiPapan);

                Color c = Color.Lerp(kayuGelap, kayuTerang, faktorSerat);

                // Gelapkan sedikit di garis sambungan papan horizontal
                if (garisSambung > 0.5f && distDalam > tebalFrame + 1f)
                {
                    c = Color.Lerp(c, bingkaiGelap, 0.42f);
                }

                // Gradasi pencahayaan halus dari atas ke bawah papan
                c *= Mathf.Lerp(0.86f, 1.10f, ny);

                // Bingkai kayu ukir luar + bevel dalam
                if (distDalam < tebalFrame)
                {
                    float tFrame = distDalam / tebalFrame;
                    c = Color.Lerp(bingkaiGelap, Color.Lerp(kayuGelap, bevelAtas, ny * 0.65f), tFrame * 0.72f);
                }
                else if (distDalam < tebalFrame + tebalBevel)
                {
                    // Bevel terang di sisi atas & kiri, gelap di sisi bawah & kanan
                    bool sisiTerang = (y > h * 0.5f) || (x < w * 0.25f);
                    c = Color.Lerp(c, sisiTerang ? bevelAtas : bingkaiGelap, 0.48f);
                }

                // Paku/baut besi tempa di 4 sudut papan
                if (pasangPakuSudut)
                {
                    float inset = Mathf.Max(10f, radius * 0.72f);
                    float dNail = JarakKePakuSudut(x, y, w, h, inset);
                    if (dNail < 3.4f)
                    {
                        float tNail = dNail / 3.4f;
                        Color warnaPaku = Color.Lerp(new Color(0.76f, 0.66f, 0.48f, 1f), new Color(0.20f, 0.14f, 0.09f, 1f), tNail);
                        c = Color.Lerp(warnaPaku, c, Mathf.Clamp01((dNail - 2.3f) / 1.1f));
                    }
                }

                c.a = alphaLuar;
                px[y * w + x] = c;
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);

        int b = Mathf.Clamp(radius + 6, 12, Mathf.Min(w, h) / 2 - 2);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    private static Sprite BuatSpriteBingkaiKayu(int w, int h, int radius)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[w * h];

        float r = radius;
        float tebal = 4.2f;

        for (int y = 0; y < h; y++)
        {
            float ny = (float)y / (h - 1);
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (w - 1 - r)));
                float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (h - 1 - r)));
                float distCorner = Mathf.Sqrt(dx * dx + dy * dy);
                float alphaLuar = Mathf.Clamp01(r - distCorner + 0.5f);

                float jarakTepi = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                float distDalam = Mathf.Min(jarakTepi, r - distCorner);

                float alphaBorder = (distDalam <= tebal)
                    ? alphaLuar * Mathf.Clamp01(tebal - distDalam + 0.8f)
                    : 0f;

                if (alphaBorder <= 0.001f)
                {
                    px[y * w + x] = new Color(0f, 0f, 0f, 0f);
                    continue;
                }

                float shine = Mathf.Lerp(0.76f, 1.12f, ny);
                px[y * w + x] = new Color(shine, shine * 0.96f, shine * 0.88f, alphaBorder);
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, true);

        int b = radius + 4;
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    private static float JarakKePakuSudut(float x, float y, int w, int h, float inset)
    {
        float d1 = Vector2.Distance(new Vector2(x, y), new Vector2(inset, inset));
        float d2 = Vector2.Distance(new Vector2(x, y), new Vector2(w - 1 - inset, inset));
        float d3 = Vector2.Distance(new Vector2(x, y), new Vector2(inset, h - 1 - inset));
        float d4 = Vector2.Distance(new Vector2(x, y), new Vector2(w - 1 - inset, h - 1 - inset));
        return Mathf.Min(Mathf.Min(d1, d2), Mathf.Min(d3, d4));
    }
}
