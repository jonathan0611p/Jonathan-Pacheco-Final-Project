using UnityEngine;

namespace LeosDreamHome
{
    public static class ProceduralSpriteFactory
    {
        private static Sprite _roundedSquare;
        private static Sprite _voxelBlock;
        private static Sprite _studTile;
        private static Sprite _circle;
        private static Sprite _windowPane;
        private static Sprite _flatQuad;

        public static Sprite GetFlatQuad()
        {
            if (_flatQuad != null) return _flatQuad;
            Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    tex.SetPixel(x, y, Color.white);
            tex.Apply();
            _flatQuad = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
            return _flatQuad;
        }

        public static Sprite GetRoundedSquare()
        {
            if (_roundedSquare != null) return _roundedSquare;

            int size = 256;
            int radius = 36;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float alpha = ComputeRoundedAlpha(x, y, size, size, radius);
                    if (alpha <= 0.01f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float shade = 1.0f;
                    if (y > size - 10) shade = 1.12f;
                    else if (y < 12) shade = 0.82f;
                    else if (x < 6 || x > size - 7) shade = 0.94f;

                    tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                }
            }

            tex.Apply();
            _roundedSquare = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 256f, 0, SpriteMeshType.FullRect, new Vector4(44, 44, 44, 44));
            return _roundedSquare;
        }

        public static Sprite GetVoxelBlock()
        {
            if (_voxelBlock != null) return _voxelBlock;

            int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x < 3 || x >= size - 3 || y < 3 || y >= size - 3)
                    {
                        tex.SetPixel(x, y, new Color(0.62f, 0.62f, 0.66f, 1f));
                        continue;
                    }

                    if (y >= size - 11 || x < 11)
                    {
                        tex.SetPixel(x, y, new Color(1.16f, 1.16f, 1.16f, 1f));
                        continue;
                    }

                    if (y < 12 || x >= size - 12)
                    {
                        tex.SetPixel(x, y, new Color(0.76f, 0.76f, 0.80f, 1f));
                        continue;
                    }

                    float grain = (((x / 16) + (y / 16)) % 2 == 0) ? 1.02f : 0.98f;
                    tex.SetPixel(x, y, new Color(grain, grain, grain, 1f));
                }
            }

            tex.Apply();
            _voxelBlock = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 128f, 0, SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));
            return _voxelBlock;
        }

        public static Sprite GetStudTile()
        {
            if (_studTile != null) return _studTile;

            int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Repeat;

            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                    float shade = 1.0f;

                    if (dist < 13f)
                        shade = (y > size * 0.5f) ? 1.14f : 1.06f;
                    else if (dist < 16f)
                        shade = 0.86f;
                    else if (x < 2 || y < 2)
                        shade = 0.92f;

                    tex.SetPixel(x, y, new Color(shade, shade, shade, 1f));
                }
            }

            tex.Apply();
            _studTile = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
            return _studTile;
        }

        public static Sprite GetCircle()
        {
            if (_circle != null) return _circle;

            int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float r = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float a = Mathf.Clamp01(r - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 128f);
            return _circle;
        }

        public static Sprite GetWindowPane()
        {
            if (_windowPane != null) return _windowPane;

            int size = 96;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x < 7 || x >= size - 7 || y < 7 || y >= size - 7 ||
                        (x >= size / 2 - 2 && x <= size / 2 + 2) ||
                        (y >= size / 2 - 2 && y <= size / 2 + 2))
                    {
                        tex.SetPixel(x, y, new Color(0.32f, 0.22f, 0.15f, 1f));
                        continue;
                    }

                    int diag = x + y;
                    if ((diag >= 74 && diag <= 82) || (diag >= 92 && diag <= 96))
                        tex.SetPixel(x, y, new Color(0.94f, 0.99f, 1.0f, 0.95f));
                    else
                        tex.SetPixel(x, y, new Color(0.62f, 0.88f, 0.99f, 0.90f));
                }
            }

            tex.Apply();
            _windowPane = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 96f);
            return _windowPane;
        }

        private static float ComputeRoundedAlpha(int x, int y, int w, int h, int r)
        {
            int cx = Mathf.Clamp(x, r, w - 1 - r);
            int cy = Mathf.Clamp(y, r, h - 1 - r);
            float dist = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
            return Mathf.Clamp01(r + 0.5f - dist);
        }
    }
}