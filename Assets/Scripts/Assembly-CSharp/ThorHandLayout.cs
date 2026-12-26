using UnityEngine;

// Coordinates are lower-display pixels. Keep the seven hand positions stable as cards
// are drawn and played. Selection expands the reader and leaves a 3 by 2 reserve.
public static class ThorHandLayout
{
    public const int Limit = GameState.MAX_HAND;
    public const float Width = 1240f, Height = 1080f;

    public static Rect Centered(float cx, float cy, float height)
    {
        float width = height * .704f;
        return new Rect(cx - width * .5f, cy - height * .5f, width, height);
    }

    public static Rect Slot(int index, int reader)
    {
        if (index < 0 || index >= Limit) return Rect.zero;
        if (reader >= 0)
        {
            if (index == reader) return Centered(284, 370, 626);
            int reserve = index < reader ? index : index - 1;
            return Centered(632 + 220 * (reserve % 3), 209 + 321 * (reserve / 3), 282);
        }
        if (index < 4) return Centered(211 + 273 * index, 197, 310);
        return Centered(347 + 273 * (index - 4), 541, 310);
    }

    public static Rect Lane(int index, bool raised)
    {
        return new Rect(320 + 169 * index, raised ? 764 : 790, 148, 210);
    }
}

#if UNITY_ANDROID && !UNITY_EDITOR
public sealed partial class ThorHand
{
    Texture2D vacant, shade, halo;
    int reader = -1, handCount;

    // A single reusable rounded stamp, sampled in card space. The recess, dash rhythm
    // and contour adapt to both hand sizes without stretching the original card art.
    static Texture2D CardStamp(int style)
    {
        const int w = 224, h = 318;
        const float radius = 13;
        var pixels = new Color32[w*h];
        for (int y=0; y<h; ++y)
        for (int x=0; x<w; ++x)
        {
            float a = Mathf.Abs(x+.5f-w/2f), b = Mathf.Abs(y+.5f-h/2f);
            float dx = a-(w/2f-radius-4), dy = b-(h/2f-radius-4);
            float outer = Mathf.Sqrt(Mathf.Max(0,dx)*Mathf.Max(0,dx) + Mathf.Max(0,dy)*Mathf.Max(0,dy));
            float dist = outer + Mathf.Min(0,Mathf.Max(dx,dy)) - radius;
            if (style == 1)
                pixels[y*w+x] = new Color(.10f,.04f,.015f,.38f*Mathf.Clamp01(1f-dist*.24f));
            else if (style == 2)
                pixels[y*w+x] = new Color(1f,.85f,.36f,Mathf.Clamp01(1f-dist*.26f));
            else if (dist < 2.5f)
            {
                float along = dx > dy ? b : a;
                float period = dx > dy ? 17.75f : 17.25f;
                float dash = Mathf.Clamp01(5.9f-Mathf.Abs(Mathf.Repeat(along+period/2,period)-period/2));
                if (dx > 0 && dy > 0) dash = 1;
                float stroke = Mathf.Clamp01(2.3f-Mathf.Abs(dist))*dash;
                pixels[y*w+x] = Color.Lerp(new Color(.16f,.085f,.04f,.19f*Mathf.Clamp01(1-dist*.5f)),
                                           new Color(1f,.87f,.63f,.66f),stroke);
            }
        }
        var stamp = new Texture2D(w,h,TextureFormat.RGBA32,false);
        stamp.wrapMode = TextureWrapMode.Clamp;
        stamp.filterMode = FilterMode.Bilinear;
        stamp.SetPixels32(pixels);
        stamp.Apply(false,true);
        return stamp;
    }

    void DrawHandSlots()
    {
        if (!hand || topOrder != 1 || playingWheel) return;
        bool tray = false;
        foreach (var item in draws)
            if (item.group == Group.Tray && item.widget.name == "CardTray_BG") { tray = true; break; }
        if (!tray) return;
        if (!vacant) { vacant=CardStamp(0); shade=CardStamp(1); halo=CardStamp(2); }
        var uv = new Rect(0,0,1,1);
        for (int i = handCount; i < ThorHandLayout.Limit; i++)
            Image(ThorHandLayout.Slot(i,reader),vacant,uv);
        for (int i=0; i<roots.Length; i++)
        {
            if (!roots[i]) continue;
            var slot = handBoxes[i];
            var shadow = Rect.MinMaxRect(slot.xMin-4,slot.yMin+3,slot.xMax+7,slot.yMax+13);
            Image(shadow,shade,uv);
            if (HandFocus(i))
                Image(Rect.MinMaxRect(slot.xMin-10,slot.yMin-10,slot.xMax+10,slot.yMax+10),halo,uv);
        }
    }

    bool HandFocus(int i)
    {
        return !selected && showFocus > Time.unscaledTime && focus >= 0 && focus < keys.Count &&
            keys[focus].col && keys[focus].col.transform == roots[i];
    }
}
#endif
