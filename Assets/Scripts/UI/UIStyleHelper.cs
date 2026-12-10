using TMPro;
using UnityEngine;

public static class UIStyleHelper
{
    // Аутентичная палитра старого фосфорно-зелёного CRT-терминала (по референсам VHS / 80s-90s CRT)
    public static readonly Color BgDark = new Color(0.008f, 0.027f, 0.018f, 0.98f);          // #020704 (глубокий CRT-чёрный)
    public static readonly Color PanelDark = new Color(0.012f, 0.043f, 0.027f, 0.98f);       // #030B07 (основа окон терминала)
    public static readonly Color CardDark = new Color(0.016f, 0.055f, 0.035f, 0.98f);        // #040E09 (строка списка)
    public static readonly Color TitleBarBg = new Color(0.031f, 0.118f, 0.075f, 1f);         // #081E13 (полоса заголовка)
    public static readonly Color InputBg = new Color(0.004f, 0.018f, 0.011f, 1f);            // #010503 (поле ввода)
    public static readonly Color BorderColor = new Color(0.290f, 0.780f, 0.490f, 0.92f);     // #4AC77D (тонкая фосфорная рамка)

    public static readonly Color AccentAmber = new Color(0.470f, 0.960f, 0.680f, 1f);        // #78F5AD (яркий инверсный фосфор)
    public static readonly Color AccentGreen = new Color(0.360f, 0.890f, 0.560f, 1f);        // #5CE38F (основной фосфорный зелёный)
    public static readonly Color AccentCyan = new Color(0.550f, 0.970f, 0.780f, 1f);         // #8CF7C7 (светлый бирюзовый фосфор)
    public static readonly Color AccentIndigo = new Color(0.055f, 0.175f, 0.110f, 1f);       // #0E2D1C (тёмная кнопка терминала)
    public static readonly Color AccentPink = AccentAmber;
    public static readonly Color AccentRed = new Color(0.950f, 0.420f, 0.350f, 1f);          // #F26B59 (аварийный сигнал)

    public static readonly Color TextPrimary = new Color(0.450f, 0.930f, 0.630f, 1f);        // #73ED9F (свечение текста терминала)
    public static readonly Color TextSecondary = new Color(0.240f, 0.560f, 0.370f, 1f);      // #3D8F5E (приглушённый зелёный)
    public static readonly Color TextDark = new Color(0.010f, 0.035f, 0.020f, 1f);           // #030905 (чёрный текст на инверсии)
    public static readonly Color VhsWhite = new Color(0.920f, 0.950f, 0.930f, 0.95f);        // #EBF2ED (белый шрифт VHS OSD)

    private static TMP_FontAsset cachedRuntimeFont;
    private static Texture2D cachedScanlineTexture;
    private static Texture2D cachedVignetteTexture;

    public static Texture2D GetScanlineTexture()
    {
        if (cachedScanlineTexture != null)
        {
            return cachedScanlineTexture;
        }

        const int size = 4;
        cachedScanlineTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Point,
            name = "CRT_Scanlines_Tex"
        };

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color darkLine = new Color(0f, 0.015f, 0.008f, 0.82f);

        for (int y = 0; y < size; y++)
        {
            Color rowColor = (y % 2 == 0) ? darkLine : clear;
            for (int x = 0; x < size; x++)
            {
                cachedScanlineTexture.SetPixel(x, y, rowColor);
            }
        }

        cachedScanlineTexture.Apply();
        return cachedScanlineTexture;
    }

    public static Texture2D GetCrtVignetteTexture()
    {
        if (cachedVignetteTexture != null)
        {
            return cachedVignetteTexture;
        }

        const int res = 128;
        cachedVignetteTexture = new Texture2D(res, res, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "CRT_Vignette_Tex"
        };

        for (int y = 0; y < res; y++)
        {
            float ny = (y / (float)(res - 1)) * 2f - 1f;
            for (int x = 0; x < res; x++)
            {
                float nx = (x / (float)(res - 1)) * 2f - 1f;
                float edge = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                float radial = Mathf.Sqrt(nx * nx + ny * ny) * 0.74f;
                float factor = Mathf.Clamp01(Mathf.Lerp(edge, radial, 0.45f));
                float alpha = Mathf.Pow(factor, 2.8f) * 0.88f;
                cachedVignetteTexture.SetPixel(x, y, new Color(0.004f, 0.012f, 0.008f, alpha));
            }
        }

        cachedVignetteTexture.Apply();
        return cachedVignetteTexture;
    }

    public static TMP_FontAsset GetCyrillicFontAsset()
    {
        if (cachedRuntimeFont != null)
        {
            return cachedRuntimeFont;
        }

        TMP_FontAsset loaded = Resources.Load<TMP_FontAsset>("Fonts/UIRuntimeFont SDF");
        if (loaded != null)
        {
            cachedRuntimeFont = loaded;
            return cachedRuntimeFont;
        }

        string[] monoFamilies = { "Consolas", "Lucida Console", "Courier New", "Segoe UI", "Arial" };
        foreach (string family in monoFamilies)
        {
            TMP_FontAsset osDynamic = TMP_FontAsset.CreateFontAsset(family, "Regular", 64);
            if (osDynamic != null)
            {
                cachedRuntimeFont = osDynamic;
                cachedRuntimeFont.name = "UIRuntimeFont SDF (Runtime)";
                return cachedRuntimeFont;
            }
        }

        Font osFont = Font.CreateDynamicFontFromOSFont(monoFamilies, 32)
                      ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (osFont != null)
        {
            cachedRuntimeFont = TMP_FontAsset.CreateFontAsset(osFont);
            if (cachedRuntimeFont != null)
            {
                cachedRuntimeFont.name = "UIRuntimeFont SDF (Runtime)";
            }
        }

        return cachedRuntimeFont;
    }

    public static void ApplyFontRecursive(GameObject root, TMP_FontAsset preferredFont = null)
    {
        if (root == null)
        {
            return;
        }

        TMP_FontAsset font = preferredFont != null ? preferredFont : GetCyrillicFontAsset();
        if (font == null)
        {
            return;
        }

        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text tmp in texts)
        {
            if (tmp != null && tmp.font == null)
            {
                tmp.font = font;
            }
        }
    }
}
