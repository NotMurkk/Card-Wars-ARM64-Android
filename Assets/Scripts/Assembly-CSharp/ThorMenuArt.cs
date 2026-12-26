#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

// Use the scene's own typeface and sprites. Resolve once per load, never create
// a second UI camera, duplicate player state or instantiate a second menu.
public sealed partial class ThorHand
{
    UIFont menuFont;
    UIAtlas gameAtlas, extraAtlas;
    float retryArt;
    void MenuAssets(float now)
    {
        if ((menuFont && gameAtlas && extraAtlas) || now < retryArt)
            return;
        var oldFont = menuFont;
        var oldGame = gameAtlas;
        var oldExtra = extraAtlas;
        retryArt = now + 8;
        foreach (var f in Resources.FindObjectsOfTypeAll<UIFont>())
            if (f && f.name == "KBPlanetEarth")
            {
                menuFont = f;
                break;
            }

        foreach (var sheet in Resources.FindObjectsOfTypeAll<UIAtlas>())
        {
            if (!sheet || !sheet.texture)
                continue;
            if (sheet.name == "GUIAtlas")
                gameAtlas = sheet;
            else if (sheet.name == "GUIAtlas_2")
                extraAtlas = sheet;
        }

        if (!menuFont || !gameAtlas || !extraAtlas)
        {
            var ui = UIWidget.list;
            for (int i = 0; i < ui.size; i++)
            {
                var w = ui[i];
                if (!w)
                    continue;
                if (w is UILabel label && label.font && (!menuFont || label.font.name.Contains("KBPlanet")))
                    menuFont = label.font;
                if (w is UISprite sprite && sprite.atlas)
                {
                    if (!gameAtlas && sprite.atlas.GetSprite("Tray_BattleButton") != null)
                        gameAtlas = sprite.atlas;
                    if (!extraAtlas && sprite.atlas.GetSprite("uiButtonFrame") != null)
                        extraAtlas = sprite.atlas;
                }

                if (gameAtlas && extraAtlas && menuFont)
                    break;
            }
        }

        if (menuFont != oldFont || gameAtlas != oldGame || extraAtlas != oldExtra)
            repaint = true;
    }

    static Rect Around(Vector2 center, float width, float height)
    {
        return new Rect(center.x - width * .5f, center.y - height * .5f, width, height);
    }

    static Rect Pad(Rect r, float grow)
    {
        return Rect.MinMaxRect(r.xMin - grow, r.yMin - grow, r.xMax + grow, r.yMax + grow);
    }

    static bool Source(UIAtlas sheet, string spriteName, out Rect uv, out Rect inside)
    {
        uv = inside = Rect.zero;
        if (!sheet || !sheet.texture || string.IsNullOrEmpty(spriteName))
            return false;
        var sprite = sheet.GetSprite(spriteName);
        if (sprite == null || sprite.rotated)
            return false;
        uv = sprite.outer;
        inside = sprite.inner;
        if (sheet.coordinates == UIAtlas.Coordinates.Pixels)
        {
            int w = sheet.texture.width, h = sheet.texture.height;
            uv = NGUIMath.ConvertToTexCoords(uv, w, h);
            inside = NGUIMath.ConvertToTexCoords(inside, w, h);
        }

        return true;
    }

    // The ratio follows NGUI's nine-slice borders while accommodating both
    // sprite densities. Corners keep their aspect even on small focus rings.
    void Art(string name, Rect target, bool sliced = false, float insetScale = .92f)
    {
        Rect outer, inner;
        var sheet = gameAtlas;
        if (!Source(sheet, name, out outer, out inner))
        {
            sheet = extraAtlas;
            if (!Source(sheet, name, out outer, out inner))
                return;
        }

        var t = sheet.texture;
        if (!sliced)
        {
            float aspect = outer.width * t.width / (outer.height * t.height);
            float h = Mathf.Min(target.height, target.width / aspect);
            Graphics.DrawTexture(Around(target.center, h * aspect, h), t, outer, 0, 0, 0, 0);
            return;
        }

        float l = (inner.xMin - outer.xMin) * t.width, r = (outer.xMax - inner.xMax) * t.width;
        float b = (inner.yMin - outer.yMin) * t.height, a = (outer.yMax - inner.yMax) * t.height;
        float f = Mathf.Min(insetScale, Mathf.Min((target.width - 1) / Mathf.Max(1, l + r), (target.height - 1) / Mathf.Max(1, a + b)));
        float x0 = target.xMin, x1 = x0 + l * f, x3 = target.xMax, x2 = x3 - r * f;
        float y0 = target.yMin, y1 = y0 + a * f, y3 = target.yMax, y2 = y3 - b * f;
        for (int y = 0; y < 3; y++)
            for (int x = 0; x < 3; x++)
            {
                float left = x == 0 ? x0 : x == 1 ? x1 : x2, right = x == 0 ? x1 : x == 1 ? x2 : x3;
                float u = x == 0 ? outer.xMin : x == 1 ? inner.xMin : inner.xMax;
                float u2 = x == 0 ? inner.xMin : x == 1 ? inner.xMax : outer.xMax;
                float top = y == 0 ? y0 : y == 1 ? y1 : y2, bottom = y == 0 ? y1 : y == 1 ? y2 : y3;
                float v = y == 0 ? outer.yMax : y == 1 ? inner.yMax : inner.yMin;
                float v2 = y == 0 ? inner.yMax : y == 1 ? inner.yMin : outer.yMin;
                if (right > left && bottom > top && u2 > u && v > v2)
                    Graphics.DrawTexture(Rect.MinMaxRect(left, top, right, bottom), t, Rect.MinMaxRect(u, v2, u2, v), 0, 0, 0, 0);
            }
    }

    static readonly Color ink = new Color(.094f, .045f, .031f, 1);
    static readonly Color parchment = new Color(1f, .91f, .63f, 1);
    void Letter(string label, Rect bounds, bool gold = false, bool plainInk = false)
    {
        if (!menuFont || !menuFont.material || string.IsNullOrEmpty(label))
            return;
        verts.Clear();
        uvs.Clear();
        colors.Clear();
        menuFont.Print(label, Color.white, verts, uvs, colors, false, UIFont.SymbolStyle.None, UIFont.Alignment.Left, 0, false);
        if (verts.size == 0 || !menuFont.material.SetPass(0))
            return;
        Bounds box = new Bounds(verts.buffer[0], Vector3.zero);
        for (int k = 1; k < verts.size; k++)
            box.Encapsulate(verts.buffer[k]);
        float scale = Mathf.Min(bounds.width / Mathf.Max(.01f, box.size.x), bounds.height / Mathf.Max(.01f, box.size.y));
        float stroke = Mathf.Clamp(bounds.height * .083f, 2.5f, 4.5f);
        GL.Begin(GL.QUADS);
        for (int pass = plainInk ? 9 : 0; pass < 10; pass++)
        {
            bool face = pass == 9;
            var offset = pass == 0 ? new Vector2(1, stroke * 1.55f) : face ? Vector2.zero : new Vector2(Mathf.Cos(pass * .7853982f), Mathf.Sin(pass * .7853982f)) * stroke;
            GL.Color(face && !plainInk ? (gold ? parchment : Color.white) : ink);
            for (int k = 0; k < verts.size; k++)
            {
                Vector3 v = (verts.buffer[k] - box.center) * scale;
                GL.TexCoord(uvs.buffer[k]);
                GL.Vertex3(bounds.center.x + offset.x + v.x, bounds.center.y + offset.y - v.y, 0);
            }
        }

        GL.End();
    }
}
#endif
