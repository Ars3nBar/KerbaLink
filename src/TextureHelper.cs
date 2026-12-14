using System.Collections.Generic;
using UnityEngine;

namespace KerbaLink
{
    public static class TextureHelper
    {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static Texture2D GetRoundedRect(int width, int height, int radius, Color fillColor, Color borderColor, int borderThickness = 0)
        {
            string key = $"rr_{width}_{height}_{radius}_{fillColor}_{borderColor}_{borderThickness}";
            if (Cache.TryGetValue(key, out var tex) && tex != null) return tex;

            tex = new Texture2D(width, height, TextureFormat.ARGB32, false);
            Color[] pixels = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dist = DistanceToRoundedBox(x + 0.5f, y + 0.5f, width, height, radius);
                    if (dist > 0.5f)
                    {
                        pixels[y * width + x] = Color.clear;
                    }
                    else if (borderThickness > 0 && dist > -borderThickness)
                    {
                        float alpha = Mathf.Clamp01(0.5f - dist);
                        Color c = borderColor;
                        c.a *= alpha;
                        pixels[y * width + x] = c;
                    }
                    else
                    {
                        float alpha = Mathf.Clamp01(0.5f - dist);
                        Color c = fillColor;
                        c.a *= alpha;
                        pixels[y * width + x] = c;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            Cache[key] = tex;
            return tex;
        }

        public static Texture2D GetGradientPhoneWallpaper(int width, int height, int radius)
        {
            string key = $"wp_{width}_{height}_{radius}";
            if (Cache.TryGetValue(key, out var tex) && tex != null) return tex;

            tex = new Texture2D(width, height, TextureFormat.ARGB32, false);
            Color[] pixels = new Color[width * height];

            Color top = new Color(0.04f, 0.06f, 0.14f, 0.98f);
            Color mid = new Color(0.09f, 0.14f, 0.30f, 0.98f);
            Color bot = new Color(0.04f, 0.22f, 0.30f, 0.98f);

            for (int y = 0; y < height; y++)
            {
                float t = (float)y / height;
                Color rowColor = t < 0.5f
                    ? Color.Lerp(bot, mid, t * 2f)
                    : Color.Lerp(mid, top, (t - 0.5f) * 2f);

                for (int x = 0; x < width; x++)
                {
                    float dist = DistanceToRoundedBox(x + 0.5f, y + 0.5f, width, height, radius);
                    if (dist > 0.5f)
                    {
                        pixels[y * width + x] = Color.clear;
                    }
                    else
                    {
                        float alpha = Mathf.Clamp01(0.5f - dist);
                        Color c = rowColor;
                        c.a *= alpha;
                        pixels[y * width + x] = c;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            Cache[key] = tex;
            return tex;
        }

        public static Texture2D GetAppIcon(Color bg1, Color bg2, string symbolType)
        {
            string key = $"icon_{bg1}_{bg2}_{symbolType}";
            if (Cache.TryGetValue(key, out var tex) && tex != null) return tex;

            int size = 64;
            int radius = 16;
            tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float t = (float)y / size;
                Color baseCol = Color.Lerp(bg2, bg1, t);

                for (int x = 0; x < size; x++)
                {
                    float dist = DistanceToRoundedBox(x + 0.5f, y + 0.5f, size, size, radius);
                    if (dist > 0.5f)
                    {
                        pixels[y * size + x] = Color.clear;
                        continue;
                    }

                    Color finalCol = baseCol;
                    finalCol.a *= Mathf.Clamp01(0.5f - dist);

                    float dx = x - size / 2f;
                    float dy = y - size / 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    if (symbolType == "camera")
                    {
                        if (Mathf.Abs(dx) < 18 && Mathf.Abs(dy) < 13) finalCol = Color.white;
                        if (r < 8 && r > 5) finalCol = bg1;
                    }
                    else if (symbolType == "social")
                    {
                        if (r < 17 && r > 12) finalCol = Color.white;
                        if (r < 6) finalCol = Color.white;
                    }
                    else if (symbolType == "gallery")
                    {
                        if (Mathf.Abs(dx) < 17 && Mathf.Abs(dy) < 14) finalCol = new Color(0.95f, 0.97f, 1f, 1f);
                        if (dy < -2 && Mathf.Abs(dx) < 14) finalCol = new Color(0.2f, 0.65f, 0.85f, 1f);
                    }
                    else if (symbolType == "chat")
                    {
                        if (r < 16) finalCol = Color.white;
                        if (dx < -6 && dy < -8 && Mathf.Abs(dx + 12) + Mathf.Abs(dy + 12) < 8) finalCol = Color.white;
                    }
                    else if (symbolType == "net")
                    {
                        if ((r < 18 && r > 14 && dy > 0) || (r < 11 && r > 7 && dy > 0) || r < 4)
                            finalCol = Color.white;
                    }
                    else if (symbolType == "ai")
                    {
                        if (Mathf.Abs(dx) + Mathf.Abs(dy) < 18 && Mathf.Abs(dx) + Mathf.Abs(dy) > 10)
                            finalCol = Color.white;
                        if (r < 5) finalCol = new Color(0.4f, 0.95f, 1f, 1f);
                    }
                    else if (symbolType == "news")
                    {
                        if (Mathf.Abs(dx) < 16 && Mathf.Abs(dy) < 16) finalCol = Color.white;
                        if (Mathf.Abs(dx) < 11 && (Mathf.Abs(dy - 7) < 2 || Mathf.Abs(dy) < 2 || Mathf.Abs(dy + 7) < 2))
                            finalCol = bg1;
                    }
                    else if (symbolType == "tiktok")
                    {
                        if (Mathf.Abs(dx + 3) < 3 && Mathf.Abs(dy) < 14) finalCol = Color.white;
                        if (Mathf.Sqrt((dx + 6) * (dx + 6) + (dy + 11) * (dy + 11)) < 7) finalCol = Color.white;
                        if (dy > 8 && dx > -3 && dx < 12 && dy < 14) finalCol = new Color(0.2f, 0.95f, 0.9f, 1f);
                    }

                    pixels[y * size + x] = finalCol;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            Cache[key] = tex;
            return tex;
        }

        private static float DistanceToRoundedBox(float px, float py, float w, float h, float r)
        {
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float qx = Mathf.Abs(px - cx) - (cx - r);
            float qy = Mathf.Abs(py - cy) - (cy - r);
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - r;
        }
    }
}
