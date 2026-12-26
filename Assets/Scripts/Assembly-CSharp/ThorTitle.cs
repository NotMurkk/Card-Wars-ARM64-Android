#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    // The title scene has an existing full-surface Start collider. Keep both
    // tap surfaces available. The cards here use the same sprite as the deal.
    void DrawTitleCards()
    {
        if (topOrder != 1 || !VisibleKeys(Group.Title)) return;
        DrawTitleBack(425, 403, -24);
        DrawTitleBack(815, 403, 24);
        DrawTitleBack(620, 338, 0);
    }

    void DrawTitleBack(int x, int y, int degrees)
    {
        GL.PushMatrix();
        try
        {
            GL.MultMatrix(Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.Euler(0, 0, degrees), Vector3.one));
            Art("FlyingCardBack", new Rect(-145, -215, 290, 430));
        }
        finally { GL.PopMatrix(); }
    }
}
#endif
