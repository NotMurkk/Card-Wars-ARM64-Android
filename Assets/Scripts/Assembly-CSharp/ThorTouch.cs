#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

// Coordinate presses, drags and placement through the game's existing handlers.
public sealed partial class ThorHand
{
    void Cancel()
    {
        if (selected)
        {
            selected.ThorHighlight(-1);
            var current = selected.GetComponent<CWTBTapToBringForward>();
            if (current && current.isActiveAndEnabled && current.card == selectedCard && current.selected && !current.zoomed)
                current.PlaySelectTween(false);
        }

        selected = null;
        selectedCard = null;
        target = -1;
        queuedLane = -1;
        fingerId = -1;
    }

    static CardItem HandCard(Collider source)
    {
        if (!source)
            return null;
        var graphic = source.GetComponent<CWTBTapToBringForward>();
        return graphic ? graphic.card : null;
    }

    bool SameSelection()
    {
        if (!selected || selectedCard == null || !hand || topOrder != 1 || !hand.CanPlay() || !selected.isActiveAndEnabled)
            return false;
        var tap = selected.GetComponent<CWTBTapToBringForward>();
        return tap && tap.card == selectedCard;
    }

    void Drop(int lane)
    {
        if (!SameSelection() || !tileVisible || lane < 0 || lane > 3 || !selected.ThorCanTarget(lane))
            return;
        if (selected.ThorDrop(lane))
        {
            selected = null;
            selectedCard = null;
            target = -1;
            scanAt = 0;
            lockUntil = Time.unscaledTime + .32f;
            requestHandFocus = true;
            navigation.AfterAction();
        }
    }

    bool SelectCard(Collider col)
    {
        if (!hand || !hand.CanPlay() || !Enabled(col) || topOrder != 1)
            return false;
        var drag = col.GetComponent<CWTBDragToMove>();
        var tap = col.GetComponent<CWTBTapToBringForward>();
        if (!drag || !tap || tap.card == null || tap.card.Form == null)
            return false;
        // The native selection tween also puts the previous card back. Retain
        // its targeting state until the alternative has passed its input gates.
        if (!drag.ThorSelect())
        {
#if THOR_DEVICE_QA
            UnityEngine.Debug.Log("ThorHand selection blocked at slot " + HandSlot(col.transform));
#endif
            return false;
        }

        if (selected && selected != drag)
            selected.ThorHighlight(-1);
        queuedLane = -1;
        fingerId = -1;
        requestHandFocus = false;
        navigation.AfterAction();
        selected = drag;
        selectedCard = tap.card;
        target = 0;
        scanAt = 0;
        RefreshLanes();
        for (int i = 0; i < 4; i++)
            if ((legalLanes & (1 << i)) != 0)
            {
                target = i;
                break;
            }

        drag.ThorHighlight(target);
        return true;
    }

    void Choose(int index, bool inspect = false)
    {
        float now = Time.unscaledTime;
        if (index < 0 || index >= keys.Count || now < lockUntil)
            return;
        Key key = keys[index];
        if (PagingBusy && key.group == Group.Top) return;
        if (!Enabled(key.col) || !ResultCandidate(key.col, key.group) || (key.order < topOrder && key.group != Group.Top))
            return;
        ForgetGridItem();
        ForgetFocus();
        focusQuestPlay = false;
        focus = index;
        if (key.group == Group.Node)
        {
            ChooseMap(key.col);
            return;
        }

        // Tapping Battle during placement backs out to the hand. It takes
        // a fresh tap to end a turn, including after an interrupted drag.
        if (selected && key.group == Group.Tray && key.col.name == "Q_2_BattleButton")
        {
            Cancel();
            scanAt = 0;
            lockUntil = now + .18f;
            return;
        }
        if (key.group == Group.Floop && (selected || FloopLane(key.col) != key.lane))
            return;
        if (key.group == Group.LootAction && !LiveLoot(key.col))
            return;
        if (key.group == Group.InventorySpace && spaceNotice && !BackKey(key.col))
            return;
        var drag = key.col.GetComponent<CWTBDragToMove>();
        if (drag && key.group == Group.Tray)
        {
            if (inspect && selected != drag && !SelectCard(key.col)) return;
            if (selected == drag && SameSelection())
            {
                var tap = drag.GetComponent<CWTBTapToBringForward>();
                if (tap && !tap.zoomed)
                {
                    tap.PlayZoomTween(true);
                    Cancel();
                    lockUntil = now + .20f;
                    scanAt = 0;
                }

                return;
            }

            SelectCard(key.col);
            return;
        }

        Cancel();
        var cam = CameraFor(key.col.gameObject.layer);
        if (!cam)
            return;
        var site = key.group == Group.ResultChests ? BattleLootPoint(cam, key.col) : Project(cam, key.col.bounds.center);
        if (!InScreen(site))
            return;
        if (!RoutedKey(key.group))
        {
            var saved = UICamera.currentCamera;
            bool visible = HitUpper(key.col, ScreenPixel(site));
            UICamera.currentCamera = saved;
            if (!visible)
                return;
            var card = key.col.GetComponent<CWDeckCard>();
            bool zoom = (card && (inspect || !card.Responsive)) || (key.col.GetComponent<CWDeckHero>() && (inspect || Ancestor(key.col.transform, "D_0_Inventory")));
            SendUpper(site, zoom);
            lockUntil = now + (zoom ? .75f : .23f);
        }
        else
        {
            if (padMode && key.group >= Group.Options && key.group <= Group.Battle)
            {
                menuEntry = key.col;
                menuLeft = false;
            }
            // The opening tween may leave the tray interactive for a frame.
            // Only remember a card when closing its actual reader.
            if (padMode && key.group == Group.Detail && hand)
            {
                var zoom = key.col.GetComponent<CWHandCardZoom>();
                if (zoom && zoom.tapToBringForward && zoom.tapToBringForward.card == zoom.card)
                    RememberHandCard(zoom.card);
            }
            if (padMode && key.group == Group.CollectionModal)
                RememberGridItem(key.col);
            UICamera.PressSecondary(key.col, ScreenPixel(site));
            lockUntil = now + .23f;
        }

        scanAt = now + .26f;
    }

    Rect KeyRect(Key k)
    {
        if (!k.col)
            return Rect.zero;
        if (k.group == Group.Title)
            return new Rect(0, 0, W, H);
        if (k.group == Group.ChestWindow && ChestAction(k.col.name))
            return Around(k.bottom + new Vector2(0, 38), 347, 335);
        if (k.group == Group.ResultChests)
            return BattleLootBox(k.col);
        if (k.group == Group.LootAction)
            return LootButton();
        if (k.group == Group.Floop)
            return FloopLane(k.col) == k.lane ? Tile(k.lane) : Rect.zero;
        if (k.group == Group.Room)
            return RoomButton(RoomFor(k.col.transform), k.col.name).box;
        if (k.group == Group.Node)
            return QuestBox();
        if (k.group == Group.KeyChoice)
            return KeyChoiceBox();
        if (k.group == Group.Reward)
            return ClaimBox();
        if (k.group == Group.Top)
            return Rect.zero;
        int slot = k.group == Group.Tray ? HandSlot(k.col.transform) : -1;
        if (slot >= 0)
            return handBoxes[slot];
        var cam = CameraFor(k.col.gameObject.layer);
        if (!cam)
            return Rect.zero;
        var b = k.col.bounds;
        Vector2 a = Map(k.group, Project(cam, b.min), k.col.transform);
        Vector2 z = Map(k.group, Project(cam, b.max), k.col.transform);
        return Around((a + z) * .5f, Mathf.Max(82, Mathf.Abs(z.x - a.x)), Mathf.Max(88, Mathf.Abs(z.y - a.y)));
    }

    int At(Vector2 p)
    {
        int index = -1;
        float best = float.MaxValue;
        for (int i = 0; i < keys.Count; i++)
        {
            Key k = keys[i];
            if (k.group == Group.Top || !Enabled(k.col) || k.order < topOrder)
                continue;
            Rect rect = KeyRect(k);
            if (rect.width <= 0 || !Pad(rect, 8).Contains(p))
                continue;
            float score = (p - rect.center).sqrMagnitude;
            if (score < best)
            {
                index = i;
                best = score;
            }
        }

        return index;
    }

    void ReleaseCapture()
    {
        heldSlider = null;
        captured = null;
        capturedCard = null;
        pressedLane = -1;
        touchKey = -1;
        touchActive = false;
    }

    void Slide(Vector2 p)
    {
        if (!heldSlider || !heldSlider.isActiveAndEnabled || !Enabled(captured) || topOrder != downOrder)
            return;
        int i = KeyIndex(captured);
        if (i < 0)
            return;
        var r = KeyRect(keys[i]);
        if (r.width > 0)
            heldSlider.sliderValue = Mathf.InverseLerp(r.xMin, r.xMax, p.x);
    }

    void Touch(int action, Vector2 p)
    {
        float now = Time.unscaledTime;
        if (action == 3)
        {
            ReleaseCapture();
            return;
        }

        if (action == 0)
        {
            ReleaseCapture();
            showFocus = 0;
            if (now < lockUntil || UICamera.InputLocked)
                return;
            if (topOrder == 4 && !chestQuestion && keyChoices.Count > 1 && (KeyPrevious().Contains(p) || KeyNext().Contains(p)))
            {
                StepKey(p.x < 620 ? -1 : 1);
                return;
            }

            if (topOrder == 0 && keys.Count == 1 && keys[0].col && keys[0].col.name == "Start" && Ancestor(keys[0].col.transform, "1_StartButton"))
            {
                Choose(0);
                return;
            }

            pressed = p;
            buttonDown = now;
            downOrder = topOrder;
            touchActive = true;
            if (SameSelection() && tileVisible)
                for (int i = 0; i < 4; i++)
                    if (Tile(i).Contains(p))
                    {
                        pressedLane = i;
                        capturedCard = selectedCard;
                        return;
                    }

            touchKey = At(p);
            if (touchKey < 0)
            {
                if (SameSelection() && p.y < ThorHandLayout.HintY) Cancel();
                ReleaseCapture();
                return;
            }

            captured = keys[touchKey].col;
            capturedCard = HandCard(captured);
            heldSlider = captured.GetComponent<UISlider>();
            if (heldSlider)
                Slide(p);
            return;
        }

        if (!touchActive)
            return;
        if (action == 2)
        {
            if (heldSlider)
                Slide(p);
            return;
        }

        if (action != 1)
            return;
        try
        {
            if (topOrder != downOrder || now < lockUntil)
                return;
            if (heldSlider)
            {
                Slide(p);
                return;
            }

            if (now - buttonDown > 3f)
                return;
            if (pressedLane >= 0)
            {
                if (capturedCard == selectedCard && Tile(pressedLane).Contains(p) && (p - pressed).sqrMagnitude < 76 * 76)
                    Drop(pressedLane);
                return;
            }

            int k = KeyIndex(captured);
            if (k < 0 || !Enabled(captured) || (capturedCard != null && capturedCard != HandCard(captured)))
                return;
            if (capturedCard != null && tileVisible && topOrder == 1 && (p - pressed).sqrMagnitude > 70 * 70)
            {
                for (int lane = 0; lane < 4; lane++)
                    if (Tile(lane).Contains(p))
                    {
                        var drag = captured.GetComponent<CWTBDragToMove>();
                        if (!drag || (selected != drag && !SelectCard(captured)))
                            return;
                        if (selected == drag && selectedCard == capturedCard)
                            Drop(lane);
                        return;
                    }
            }

            if ((p - pressed).sqrMagnitude <= 76 * 76 && k == At(p))
                Choose(k);
        }
        finally
        {
            ReleaseCapture();
        }
    }
}
#endif
