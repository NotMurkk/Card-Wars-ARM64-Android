#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
using System.Collections.Generic;

public sealed partial class ThorHand
{
    // The secondary Surface retains its last image. Do not read an unchanged frame
    // back from the GPU. A new surface or changed NGUI geometry forces a repaint.
    int surfaceVersion = -1, lastSignature;
    bool repaint = true;
    float nextResolve, nextCandidates;
    uint widgetRevision;
    Collider[] candidates;
    readonly Dictionary<UIPanel, Matrix4x4> projections = new Dictionary<UIPanel, Matrix4x4>();
    void RouteIfChanged(float now)
    {
        if (widgetRevision == UIWidget.hierarchyRevision && now < nextResolve)
            return;
        bool changed = widgetRevision != UIWidget.hierarchyRevision;
        widgetRevision = UIWidget.hierarchyRevision;
        nextResolve = now + .3f;
        Resolve();
        if (changed)
        {
            nextCandidates = Mathf.Min(nextCandidates, now + .08f);
            scanAt = 0f;
        }
    }

    void ResetFrame()
    {
        surfaceVersion = -1;
        repaint = true;
        scanAt = nextResolve = nextCandidates = 0f;
        candidates = null;
        projections.Clear();
        hierarchy.Clear();
        cameras.Clear();
        touchKey = -1;
    }

    Matrix4x4 Projection(UIPanel p, Camera camera)
    {
        Matrix4x4 m;
        if (!projections.TryGetValue(p, out m))
        {
            m = camera.projectionMatrix * camera.worldToCameraMatrix * p.transform.localToWorldMatrix;
            projections.Add(p, m);
        }

        return m;
    }

    static Vector2 ScreenPoint(Matrix4x4 m, Vector3 p)
    {
        Vector3 v = m.MultiplyPoint(p);
        return new Vector2((v.x + 1f) * 960f, (1f - v.y) * 540f);
    }

    int VisualSignature()
    {
        // Check the state *after* all tweens and layout passes. Unlike a timer,
        // this also notices the last active widget disappearing from the screen.
        unchecked
        {
            int sig = (surfaceVersion * 31 + topOrder) * 31 + (selected ? target + 1 : 0);
            sig = sig * 31 + reader;
            sig = sig * 31 + (padMode ? (padHints ? 2 : 1) : 0);
            sig = sig * 31 + ThorRewardPrompt.State;
            // Ignore the animated hammer and disabled recipe buttons behind
            // this notice. The lower screen is static until input changes.
            if (ForgeNotice && !ThorRewardPrompt.Active) return sig * 31 + 73;
            sig = sig * 31 + legalLanes;
            if (!hand)
            {
                sig = sig * 31 + (int)PlayerDeckManager.GetPrimarySort();
                sig = sig * 31 + GachaMenu.DisplayVersion;
                sig = sig * 31 + keyChoices.Count;
                sig = sig * 31 + keyPosition;
                var chest = CWGachaController.GetInstance();
                if (chest)
                {
                    sig = sig * 31 + (chest.OpenPremiumChestForFree ? 1 : 0);
                    sig = sig * 31 + (chest.cardID == null ? 0 : chest.cardID.GetHashCode());
                }
            }

            sig = sig * 31 + (showFocus > Time.unscaledTime ? focus + 1 : 0);
            foreach (var k in keys)
            {
                if (!k.col || (k.group == Group.Top && showFocus <= Time.unscaledTime))
                    continue;
                sig = sig * 31 + k.col.GetInstanceID();
                if (k.group == Group.Floop)
                {
                    int lane = Enabled(k.col) ? FloopLane(k.col) : -1;
                    var creature = lane >= 0 ? GameState.Instance.GetCreature(PlayerType.User, lane) : null;
                    sig = sig * 31 + (creature != null ? creature.DetermineFloopCost() : -1);
                }

                if (k.group != Group.Top)
                {
                    sig = sig * 31 + Mathf.RoundToInt(k.bottom.x * 4f);
                    sig = sig * 31 + Mathf.RoundToInt(k.bottom.y * 4f);
                }
            }

            foreach (var item in draws)
            {
                if (!ShouldDraw(item))
                    continue;
                var w = item.widget;
                sig = sig * 31 + w.GetInstanceID();
                sig = sig * 31 + w.SecondaryFingerprint;
                sig = sig * 31 + w.material.GetInstanceID();
                sig = sig * 31 + (int)item.group;
                sig = sig * 31 + Mathf.RoundToInt(item.origin.x * 4f);
                sig = sig * 31 + Mathf.RoundToInt(item.origin.y * 4f);
            }

            foreach (var box in handBoxes)
                sig = sig * 31 + box.GetHashCode();
            if (hand && topOrder == 1 && GameState.Instance.IsSetUp)
            {
                sig = sig * 31 + (hand.CanPlay() ? 1 : 0);
                for (int i = 0; i < 4; i++)
                    sig = sig * 31 + (int)GameState.Instance.GetLandscapeType(PlayerType.User, i);
            }

            return sig;
        }
    }

    bool ShouldDraw(Item it)
    {
        if (it.order < topOrder)
            return topOrder == 4 && activationVisible && (it.group == Group.Effect || it.group == Group.Ability);
        if (it.group == Group.Quest && it.layer < 1 && ThorQuestLayout.ZoomVisible)
            return false;
        if (it.group == Group.InventorySpace && spaceNotice && (it.widget.name == "PuchasePromptLabel" || it.widget.name == "CurrentMax_Label" || it.widget.name == "CurrentMax_Val"))
            return false;
        if (it.group == Group.Reward)
            return false;
        if (padHints)
        {
            if (it.group == Group.Ring && it.widget.name == "TapToAttack")
            {
                var ring = CWBattleSequenceController.GetInstance();
                if (ring && ring.tapToAttack == it.widget) return false;
            }
            if (it.group == Group.Landscape && landManager && landFocus >= 0 &&
                (it.widget.name == "PlaceLabel_Sprite" || it.widget.name == "PlaceLabel_Label1" || it.widget.name == "Label_BG1"))
                return false;
            if (it.group == Group.TurnOrder && (it.widget.name == "BottleSpin_Label" ||
                it.widget.name == "BottleSpin_Sprite" || it.widget.name == "TapTheScreen")) return false;
        }
        return true;
    }

#if THOR_DEVICE_QA
    float nextSample;
    int sampled, painted;
    double resolveMs, frameMs, renderMs, pixelsMs, javaMs;
    static double Stamp => Time.realtimeSinceStartupAsDouble * 1000;

    void Sample(bool sent)
    {
        if (sent)
            painted++;
        sampled++;
        if (Time.unscaledTime < nextSample)
            return;
        UnityEngine.Debug.Log($"ThorPerf {scene} level={topOrder} sampled={sampled} sent={painted} route={resolveMs / sampled:F2} layout={frameMs / sampled:F2} draw={renderMs / Mathf.Max(1, painted):F2} read={pixelsMs / Mathf.Max(1, painted):F2} bridge={javaMs / Mathf.Max(1, painted):F2}ms");
        resolveMs = frameMs = renderMs = pixelsMs = javaMs = 0;
        sampled = painted = 0;
        nextSample = Time.unscaledTime + 5f;
    }
#endif
}
#endif
