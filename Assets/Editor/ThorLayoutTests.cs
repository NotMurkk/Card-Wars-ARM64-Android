using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Uses the actual hand geometry and the battle scene's serialized NGUI tray.
// Editor builds exclude ThorHand, so mirror only its projection and decoration math.
public static class ThorLayoutTests
{
    const string Battle = "Assets/Scene/_hirez/Scenes/BattleScene.unity";

    public static void Validate()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Run the hand layout checks outside play mode.");
        Require(ThorHandLayout.Limit == 7 && GameState.LANE_COUNT == 4, "Unexpected hand or lane count.");
        Require(ThorHandLayout.Width == 1240 && ThorHandLayout.Height == 1080, "Unexpected lower display.");
        Require(ThorHandLayout.Slot(-1, -1) == Rect.zero && ThorHandLayout.Slot(7, -1) == Rect.zero,
            "An out-of-range hand slot is visible.");

        var scene = SceneManager.GetSceneByPath(Battle);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(Battle, OpenSceneMode.Additive);
        try
        {
            var tray = new Tray(scene);
            int cases = 0;
            for (int count = 0; count <= ThorHandLayout.Limit; ++count)
            {
                // Empty positions are still visible as stamped outlines.
                for (int focus = -1; focus < count; ++focus)
                {
                    Check(tray, count, focus, -1, -1);
                    ++cases;
                }
                for (int reader = 0; reader < count; ++reader)
                for (int target = -1; target < GameState.LANE_COUNT; ++target)
                {
                    Check(tray, count, -1, reader, target);
                    ++cases;
                }
            }
            UnityEngine.Debug.Log("THOR_LAYOUT_CHECK: " + cases +
                " lower-screen layouts, 0-7 cards, focus, reader, all lanes, action points and Battle control");
        }
        finally
        {
            if (opened && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }
    }

    sealed class Tray
    {
        readonly Transform root;
        readonly Vector3 offset;
        readonly float pixels;
        public readonly Rect area, points, battle, hit;
        public readonly List<Rect> counters = new List<Rect>();

        public Tray(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var camera = Root(roots, "Battle UI Camera").GetComponent<Camera>();
            Require(camera && camera.orthographic && camera.orthographicSize > 0, "Missing orthographic battle UI camera.");
            pixels = 1080f / (2 * camera.orthographicSize) * .78f;
            root = Child(Root(roots, "Battle UI Panel").transform, "Q/Q_0_CardTray");
            var moves = root.GetComponents<TweenPosition>();
            Require(moves.Length > 0, "The native hand tray lost its position tween.");
            foreach (var move in moves) Require(move.to == moves[0].to, "Tray entrances settle in different positions.");
            // Evaluate the settled pose without playing tweens or changing any scene object.
            offset = root.parent.TransformPoint(moves[0].to) - root.position - camera.transform.position;
            area = Widget("CardTray_BG");
            points = Widget("Magic/MagicPoints_BG");
            battle = Widget("Q_2_BattleButton/BattleButton_BG");
            var box = Child(root, "Q_2_BattleButton").GetComponent<BoxCollider>();
            Require(box != null, "Battle button collider missing.");
            hit = Grow(Project(box.transform, box.center, box.size), 9);
            Require(points.width >= 90 && points.height >= 90 && battle.width >= 120 && battle.height >= 120,
                "The point indicator or Battle button is too small.");
            Require((Widget("Magic/MagicPoints_Front").center - points.center).magnitude < 2,
                "The point bottle and fill are misaligned.");
            foreach (string suffix in new[] { "Remaining", "Scale", "UpDown" })
                Require((Widget("Labels/MagicPoints_" + suffix).center - points.center).magnitude < 12,
                    "The point label is detached from its bottle.");
            Require(points.yMax + 8 <= battle.yMin && hit.Contains(battle.center) && !hit.Contains(points.center),
                "The Battle control obscures the point indicator.");
            Inside(area, 16, "tray");
            Inside(points, 20, "points");
            Inside(hit, 16, "Battle hit area");
            foreach (string path in new[] { "Deck_Icon", "Discard_Icon", "ChestScaleRoot/Chest_Icon", "Coin_Icon",
                "Labels/Deck_Count", "Labels/Discard_Count", "Labels/CoinsLabel", "Labels/Loot_Count" })
            {
                var counter = Widget(path);
                Inside(counter, 16, path);
                counters.Add(counter);
            }
            var hands = Root(roots, "z_CardManager").GetComponent<CWPlayerHandsController>();
            Require(hands && hands.playerHands != null && hands.playerHands.Length == ThorHandLayout.Limit,
                "Hand controller and visible slot count disagree.");
            for (int i = 0; i < ThorHandLayout.Limit; ++i)
            {
                var card = Child(root, "C_1_Hands/Card_" + (i + 1));
                Require(hands.playerHands[i] == card.gameObject && card.GetComponent<CWTBDragToMove>() != null,
                    "Wrong card binding at slot " + i);
                var frame = Child(card, "card/Card_Frame").localScale;
                Require(Mathf.Abs(frame.x / frame.y - .704f) < .01f, "Unexpected native card aspect ratio.");
            }
        }

        Rect Widget(string path) => Project(Child(root, path), Vector3.zero, Vector3.one);

        Rect Project(Transform t, Vector3 center, Vector3 size)
        {
            Vector3 p = t.TransformPoint(center) + offset;
            Vector3 s = t.TransformVector(size);
            var extent = new Vector2(Mathf.Abs(s.x), Mathf.Abs(s.y)) * pixels;
            var xy = new Vector2(620f + pixels * p.x, 1040f - 540f * .78f - pixels * p.y);
            return new Rect(xy - extent * .5f, extent);
        }
    }

    static void Check(Tray tray, int count, int focus, int reader, int target)
    {
        string id = "count " + count + ", focus " + focus + ", reader " + reader + ", target " + target;
        var occupied = new List<Rect>();
        for (int i = 0; i < ThorHandLayout.Limit; ++i)
        {
            var box = ThorHandLayout.Slot(i, reader);
            if (i == focus) box = ThorHandLayout.Centered(box.center.x, box.center.y - 6, box.height * 1.024f);
            Require(box.height >= 270 && Mathf.Abs(box.width / box.height - .704f) < .005f,
                id + " invalid card " + i);
            Require(i == reader ? box.height >= 600 && box.center.x < 400 : box.height < 350,
                id + " invalid reader scale");
            // The right/bottom shadow and focus halo extend beyond the actual touch box.
            var outer = box;
            if (i < count) outer = Rect.MinMaxRect(box.xMin - 4, box.yMin, box.xMax + 7, box.yMax + 13);
            if (i == focus) outer = Rect.MinMaxRect(box.xMin - 10, box.yMin - 10, box.xMax + 10, box.yMax + 13);
            Inside(outer, 16, id + " card " + i);
            Require(outer.yMax + 10 <= tray.area.yMin, id + " card reaches the command tray");
            foreach (var other in occupied) Require(!outer.Overlaps(other), id + " card decorations overlap");
            occupied.Add(outer);
        }

        float right = float.NegativeInfinity;
        for (int i = 0; i < GameState.LANE_COUNT; ++i)
        {
            var lane = ThorHandLayout.Lane(i, i == target);
            var idle = ThorHandLayout.Lane(i, false);
            Require(lane.width >= 120 && lane.height >= 180 && lane.xMin >= right + 12,
                id + " invalid lane order or spacing");
            Require(lane.x == idle.x && lane.size == idle.size && (i != target || lane.y < idle.y),
                id + " lane selection shifted the wrong way");
            Require(lane.yMin >= tray.area.yMin + 16 && lane.yMax <= tray.area.yMax - 16,
                id + " lane extends outside tray");
            Require(lane.xMax + 12 <= Mathf.Min(tray.points.xMin, tray.hit.xMin), id + " lane hits right commands");
            foreach (var countBox in tray.counters)
                Require(countBox.xMax + 12 <= lane.xMin, id + " lane hits left counters");
            right = lane.xMax;
        }
    }

    static GameObject Root(GameObject[] roots, string name)
    {
        var obj = Array.Find(roots, o => o.name == name);
        Require(obj != null, "Missing scene root " + name);
        return obj;
    }

    static Transform Child(Transform root, string path)
    {
        var child = root.Find(path);
        Require(child != null, "Missing " + path);
        return child;
    }

    static Rect Grow(Rect r, float d) => Rect.MinMaxRect(r.xMin - d, r.yMin - d, r.xMax + d, r.yMax + d);

    static void Inside(Rect box, float edge, string name)
    {
        Require(box.width > 0 && box.height > 0 && box.xMin >= edge && box.yMin >= edge &&
            box.xMax <= ThorHandLayout.Width - edge && box.yMax <= ThorHandLayout.Height - edge,
            name + " violates display margin " + box);
    }

    static void Require(bool pass, string reason)
    {
        if (!pass) throw new BuildFailedException("Thor layout check failed. " + reason);
    }
}
