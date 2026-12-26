#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    bool resultPhase, resultDeck, resultTip;
    int resultSurface = -1;
    Group resultDown;
    int resultDownId;
    Vector2 resultOrigin;
    float resultTime;

    static bool IsResult(Group group)
    {
        return (int)group >= (int)Group.ResultLoot && (int)group <= (int)Group.ResultTap;
    }

    // Leave earnings, ranks, stars, portraits, 3D loot and full-screen blockers
    // on the board. Only the authored prompts and actions belong on the table.
    static Group ResultGroup(Transform t)
    {
        var parent = t.parent;
        if (!parent) return Group.Top;
        switch (parent.name)
        {
            case "Group_Row_Cards":
                if (t.name == "OKButton" && parent.parent && parent.parent.name == "M_0_WinnerStats")
                    return Group.ResultLoot;
                break;
            case "M_3_BackToGame":
                if (t.name == "Button_BackToMap") return Group.ResultMap;
                if (t.name == "Button_BackToDeck") return Group.ResultDeck;
                break;
            case "M_5_YouLost":
                if (t.name == "QuitButton" || t.name == "OKButton" || t.name == "BG_Continue")
                    return Group.ResultLose;
                break;
            case "LabelGroup":
                if ((t.name == "Label_Gems" || t.name == "Label_Continue") &&
                    parent.parent && parent.parent.name == "M_5_YouLost") return Group.ResultLose;
                break;
            case "M_6_ResurrectionQuit":
                if (t.name != "ResultsShadow") return Group.ResultQuit;
                break;
            case "M_7_OutOfGems":
                if (t.name != "Dim") return Group.ResultGems;
                break;
            case "M_1_LevelUp":
                if (t.name == "OKButton") return Group.ResultLevel;
                break;
            case "M":
                if (t.name == "M_1_WinnerEarningHeader") return Group.ResultChests;
                if (t.name == "M_2_TapAnywhere") return Group.ResultTap;
                if (t.name == "M_9_Tip") return Group.ResultTip;
                break;
        }
        return Group.Top;
    }

    static int ResultPriority(Group g)
    {
        if (g == Group.ResultGems) return 4;
        if (g == Group.ResultQuit || g == Group.ResultLevel || g == Group.ResultTap) return 3;
        return 2;
    }

    CWBattleEndWinnerStats levelOwner;
    int levelSerial, levelSurface = -1;
    string levelCaption;
    static readonly Vector2 levelCenter = new Vector2(620, 692);

    void CheckLevelDismiss()
    {
        var waiting = CWBattleEndWinnerStats.ThorLevelWait;
        if (!waiting || !waiting.isActiveAndEnabled || !ResultSettled(waiting.ThorLevelPanel))
            waiting = null;
        int serial = waiting ? waiting.ThorLevelSerial : 0;
        if (levelOwner != waiting || levelSerial != serial)
        {
            levelOwner = waiting;
            levelSerial = serial;
            levelSurface = -1;
            resultDown = Group.Top;
            repaint = true;
            if (waiting)
            {
                levelCaption = KFFLocalization.Get("!!BS_BUTTON_COOL");
                if (string.IsNullOrEmpty(levelCaption) || levelCaption.StartsWith("MISSING LANG:"))
                    levelCaption = "OK";
            }
        }
        if (waiting) topOrder = ResultPriority(Group.ResultLevel);
    }

    void DrawLevelDismiss()
    {
        if (topOrder != ResultPriority(Group.ResultLevel) || !levelOwner) return;
        // BattleScene disables both OKButton sprites. Use their authored
        // nine-slice and localized caption without enabling anything on top.
        if (!VisibleKeys(Group.ResultLevel))
        {
            if (!gameAtlas || !menuFont) return;
            Art("uiButtonGreen", Around(levelCenter, 536, 188), true);
            Letter(levelCaption, Around(levelCenter, 450, 86));
        }
        levelSurface = surfaceVersion;
    }

    void BeginResults()
    {
        CheckLevelDismiss();
        CheckBattleLoot();
        resultPhase = false;
        var phase = BattlePhaseManager.GetInstance();
        if (!phase) return;
        switch (phase.Phase)
        {
            case BattlePhase.GameOver:
            case BattlePhase.Result_P1Win:
            case BattlePhase.Result_P1Lose:
            case BattlePhase.Result_P1Defeated:
            case BattlePhase.Result_P2Defeated:
            case BattlePhase.Result_P1WinPanel:
            case BattlePhase.Result_P1LosePanel:
            case BattlePhase.Result_P1Dweeb:
            case BattlePhase.PostgameWin:
            case BattlePhase.PostgameLose:
                resultPhase = true;
                break;
        }
        // Deck access is disabled in some tutorial quests. Do not reserve
        // space for an absent button, even when its sibling is animating in.
        resultDeck = resultTip = false;
        if (resultPhase)
            foreach (var entry in routed)
            {
                var group = entry.Value.group;
                if (group != Group.ResultDeck && group != Group.ResultTip) continue;
                if (!entry.Key || !entry.Key.isActiveAndEnabled) continue;
                if (group == Group.ResultDeck) resultDeck = true;
                else resultTip = true;
                if (resultDeck && resultTip) break;
            }
    }

    // Translate from each authored tween's resting position. The same affine
    // projection applies to quad vertices, focus rings and collider corners.
    Vector2 MapResult(Group g, Vector2 p)
    {
        switch (g)
        {
            case Group.ResultLoot:  return new Vector2(620, 692) + (p - new Vector2(960, 959)) * 1.16f;
            case Group.ResultChests:
                var owner = CWBattleEndChestController.GetInstance();
                return new Vector2(620, owner && owner.chestCount >= 4 ? 156 : 261) + (p - new Vector2(960,326));
            case Group.ResultTip:   return new Vector2(620, 167) + (p - new Vector2(960, 261)) * 1.025f;
            case Group.ResultMap:   return new Vector2(resultDeck ? 394 : 620, resultTip ? 819 : 692) + (p - new Vector2(954, 890));
            case Group.ResultDeck:  return new Vector2(958, resultTip ? 819 : 692) + (p - new Vector2(1508, 1006));
            case Group.ResultLose:  return new Vector2(620, 540) + (p - new Vector2(948, 890)) * 1.035f;
            case Group.ResultQuit:  return new Vector2(620, 540) + (p - new Vector2(949, 656)) * .92f;
            case Group.ResultGems:  return new Vector2(620, 540) + (p - new Vector2(949, 540)) * 1.26f;
            case Group.ResultLevel: return levelCenter + (p - new Vector2(932, 461)) * 1.28f;
            case Group.ResultTap:   return new Vector2(620, 620) + (p - new Vector2(960, 423)) * 1.14f;
            default: return p;
        }
    }

    static bool ResultChoice(Group g)
    {
        return g == Group.ResultLose || g == Group.ResultQuit || g == Group.ResultGems;
    }

    static bool ResultSettled(Transform root)
    {
        if (!root || !root.gameObject.activeInHierarchy) return false;
        var tween = root.GetComponent<TweenPosition>();
        return !tween || !tween.enabled;
    }

    bool ResultCandidate(Collider col, Group g)
    {
        if (!col) return false;
        if (g == Group.ResultChests) return BattleLootActive(col);
        if (!IsResult(g))
        {
            if (!resultPhase) return true;
            if (g == Group.Tray || g == Group.Ring || g == Group.Landscape) return false;
            // The upper world remains physically touchable. Controller keys
            // for its chests are published only after the earning prompt arrives.
            if (g == Group.Top && !Ancestor(col.transform, "R_MarketGems")) return false;
            return true;
        }
        if (!Enabled(col) || UICamera.InputLocked || UICamera.inputHasFocus ||
            !VisibleKeys(g) || !ResultSettled(col.transform.parent)) return false;
        switch (g)
        {
            case Group.ResultLoot: return col.name == "OKButton";
            case Group.ResultMap:  return col.name == "Button_BackToMap";
            case Group.ResultDeck: return col.name == "Button_BackToDeck";
            default: return ResultChoice(g) && (col.name == "QuitButton" || col.name == "OKButton");
        }
    }

    int ResultFocus()
    {
        for (int i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            if (ResultChoice(key.group))
            {
                showFocus = 0;
                if (key.col && key.col.name == "QuitButton") return i;
            }
            else if (key.group == Group.ResultMap) return i;
        }
        return -1;
    }

    bool ResultConfirm()
    {
        if (focus < 0 || focus >= keys.Count || !ResultChoice(keys[focus].group)) return true;
        // A blind A cannot spend a gem, redirect to the shop or forfeit loot.
        // First expose the focus ring, then require a separate confirmation.
        if (showFocus > Time.unscaledTime) return true;
        showFocus = float.PositiveInfinity;
        repaint = true;
        return false;
    }

    // Level-up and loot reveal poll GetMouseButtonDown in the original game.
    // Deliver one event to the exact waiting object, during this frame only.
    // A synthetic board tap could also open an unrelated chest underneath.
    static int resultReceiver, resultFrame = -1;
    internal static bool ConsumeResultPress(MonoBehaviour receiver)
    {
        if (resultFrame != Time.frameCount || resultReceiver != receiver.GetInstanceID() ||
            UICamera.MovedToSecondary == null || UICamera.InputLocked || UICamera.inputHasFocus) return false;
        resultFrame = -1;
        return true;
    }

    MonoBehaviour ResultReceiver(Group g)
    {
        if (g == Group.ResultTap)
        {
            var chests = CWBattleEndChestController.GetInstance();
            if (!chests || !chests.tapAnywherePanel || !chests.tapAnywherePanel.activeInHierarchy) return null;
            var tap = chests.battleEndTapDelegate;
            return tap && !tap.disableFlag && tap.buttonObj && tap.buttonObj.activeInHierarchy ? tap : null;
        }
        // Ignore input queued before the panel settled, after disconnection
        // or during a different rank-up on this same stats controller.
        return levelOwner && levelOwner == CWBattleEndWinnerStats.ThorLevelWait &&
               levelSerial == levelOwner.ThorLevelSerial && levelSurface == surfaceVersion &&
               ResultSettled(levelOwner.ThorLevelPanel) ? levelOwner : null;
    }

    bool ResultPress(float now, int ev, bool confirm)
    {
        var g = topOrder <= 3 && CWBattleEndWinnerStats.ThorLevelWait ? Group.ResultLevel :
                topOrder == 3 && VisibleKeys(Group.ResultTap) ? Group.ResultTap : Group.Top;
        if (g == Group.Top)
        {
            resultDown = Group.Top;
            return false;
        }
        ReleaseCapture();
        bool blocked = now < lockUntil || UICamera.InputLocked || UICamera.inputHasFocus ||
            UICamera.useInputEnabler || Time.timeScale <= 0f;
        if (resultSurface != surfaceVersion || blocked)
        {
            resultSurface = surfaceVersion;
            resultDown = Group.Top;
        }
        var receiver = blocked ? null : ResultReceiver(g);
        bool ready = receiver && receiver.isActiveAndEnabled;
        bool fire = confirm && ready;
        for (int i = 0; i < InputBatch && ev > 0; i++)
        {
            int action = (ev >> 24) - 1;
            var p = new Vector2((ev >> 12) & 4095, ev & 4095);
            bool inside = g == Group.ResultTap || Around(levelCenter, 554, 210).Contains(p);
            if (action == 0)
            {
                resultDown = inside && ready ? g : Group.Top;
                resultDownId = ready ? receiver.GetInstanceID() : 0;
                resultOrigin = p;
                resultTime = now;
            }
            else if (!ready || !inside || action == 3 || now - resultTime > 1.25f ||
                     (p - resultOrigin).sqrMagnitude > 76f * 76f) resultDown = Group.Top;
            else if (action == 1)
            {
                fire |= resultDown == g && receiver.GetInstanceID() == resultDownId;
                resultDown = Group.Top;
            }
            if (i + 1 < InputBatch) ev = ReadBridge(pollMethod);
        }
        if (fire)
        {
            resultDown = Group.Top;
            resultReceiver = receiver.GetInstanceID();
            resultFrame = Time.frameCount;
            scanAt = lockUntil = now + .26f;
            repaint = true;
        }
        return true;
    }
}
#endif
