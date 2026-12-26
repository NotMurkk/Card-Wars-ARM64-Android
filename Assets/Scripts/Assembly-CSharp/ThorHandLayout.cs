using UnityEngine;

// All coordinates are in the lower panel's 1240 x 1080 space. Empty slots
// carry no input. Only the focused card animates, so neighbouring taps stay put.
public static class ThorHandLayout
{
    public const int Limit = GameState.MAX_HAND;
    public const float Width = 1240f, Height = 1080f;
    public const float HintY = 702f;
    public const float FocusTime = .105f;

    public static Rect Centered(float cx, float cy, float height)
    {
        float width = height * .704f;
        return new Rect(cx - width * .5f, cy - height * .5f, width, height);
    }

    public static Rect Focus(Rect slot, float progress)
    {
        float t = Mathf.SmoothStep(0f, 1f, progress);
        return Centered(slot.center.x, slot.center.y - 6f*t, slot.height * (1f + .025f*t));
    }

    public static Rect Slot(int index, int reader, int count)
    {
        if (index < 0 || index >= Limit || count < 0 || count > Limit ||
            reader < -1 || reader >= count) return Rect.zero;
        if (reader >= 0)
        {
            if (index == reader) return Centered(272, 345, 634);
            int reserve = index < reader ? index : index - 1;
            return Centered(636 + 224 * (reserve % 3), 186 + 319 * (reserve / 3), 284);
        }

        // One to three cards can use the entire reading area. A miniature
        // second row would look like actionable cards but be too small to use.
        if (count > 0 && count <= 3)
        {
            if (index >= count) return Rect.zero;
            float step = count == 3 ? 394 : 482;
            return Centered(620 + (index - (count-1)*.5f)*step, 346, count == 3 ? 510 : 604);
        }
        if (count == 4)
        {
            if (index < 4) return Centered(620 + (index-1.5f)*295, 241, 383);
            return Centered(620 + (index-5)*229, 557, 196);
        }
        if (index < 4) return Centered(191 + 286 * index, 189, 294);
        return Centered(334 + 286 * (index - 4), 518, 294);
    }

    public static Rect Lane(int index, bool raised)
    {
        return new Rect(320 + 169 * index, raised ? 764 : 790, 148, 210);
    }
}

#if UNITY_ANDROID && !UNITY_EDITOR
public sealed partial class ThorHand
{
    Texture2D vacant, shade, halo, buttonRing;
    int reader = -1, handCount;
    Transform lifted;
    float liftStart;

    Rect Lift(Rect slot, int index)
    {
        if (!HandFocus(index)) return slot;
        if (lifted != roots[index])
        {
            lifted = roots[index];
            liftStart = Time.unscaledTime;
        }
        return ThorHandLayout.Focus(slot, (Time.unscaledTime-liftStart)/ThorHandLayout.FocusTime);
    }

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
            else if (style == 3)
                pixels[y*w+x] = new Color(1f,.85f,.36f,Mathf.Clamp01(5.8f-Mathf.Abs(dist+2f)));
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
        {
            var placeholder = ThorHandLayout.Slot(i,reader,handCount);
            if (placeholder.width > 0) Image(placeholder,vacant,uv);
        }
        for (int i=0; i<roots.Length; i++)
        {
            if (!roots[i]) continue;
            var slot = handBoxes[i];
            var shadow = Rect.MinMaxRect(slot.xMin-4,slot.yMin+3,slot.xMax+7,slot.yMax+13);
            Image(shadow,shade,uv);
            if (HandFocus(i) || (reader >= 0 && selected && selected.transform == roots[i]))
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
