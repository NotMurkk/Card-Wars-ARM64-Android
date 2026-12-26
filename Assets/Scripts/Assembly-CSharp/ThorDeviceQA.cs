#if THOR_DEVICE_QA && UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
using System.Collections.Generic;
using System.Text;

// Test package only. Uses the stock non-interactive tutorial flag, never the player's save.
// Restrict diagnostics to component names, positions and synthetic QA counters.
public sealed partial class ThorHand
{
    float nextDump;
    string lastDump;
    static string ShortPath(Transform t){
        string path=t.name;
        for(int i=0;i<3 && t.parent;i++){
            t=t.parent;path=t.name+"/"+path;
        }
        return path;
    }

    // Record only gamepad button numbers during a hand test in the disposable build.
    void QAController()
    {
        if (!hand || !Application.isFocused || !Input.anyKeyDown || Application.identifier!=ThorRuntime.TestId) return;
        for (int i=0; i<20; i++)
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.JoystickButton0 + i)))
                UnityEngine.Debug.Log("ThorPad button " + i);
        if (Input.GetKeyDown(KeyCode.Menu)) UnityEngine.Debug.Log("ThorPad menu");
    }

    void QAUpdate(float now){
        if(Application.identifier!=ThorRuntime.TestId)return;
#if !THOR_QA_TUTORIAL
        var flags=DebugFlagsScript.GetInstance();
        if(flags)flags.stopTutorial=true;
#endif
        if(now<nextDump)return;
        nextDump=now+.67f;
        var menu=MenuController.GetInstance();
        if(hand && hand.gameObject.scene.IsValid()) scene=hand.gameObject.scene.name;
        var sb=new StringBuilder(scene).Append(" mode=").Append(menu?menu.MenuState.ToString():"-").Append(" order=").Append(topOrder);
        var testPlayer=PlayerInfoScript.GetInstance();
        if(testPlayer && testPlayer.IsReady() && testPlayer.DeckManager!=null){
#if THOR_QA_COLLECTION && !THOR_QA_TUTORIAL
            ThorCollectionProbe.Seed(testPlayer);
#endif
#if THOR_QA_TEST_WALLET && !THOR_QA_TUTORIAL
            if(menu && Application.identifier==ThorRuntime.TestId &&
                testPlayer.DeckManager.CardCount()>0 && PlayerPrefs.GetInt("ThorQA.Coins.V1",0)==0){
                testPlayer.Coins=360000;
                PlayerPrefs.SetInt("ThorQA.Coins.V1",1);
                PlayerPrefs.Save();
                UnityEngine.Debug.Log("ThorQA Disposable local coin test active");
            }
#endif
            sb.Append(" coins=").Append(testPlayer.Coins).Append(" gems=").Append(testPlayer.Gems)
              .Append(" cards=").Append(testPlayer.DeckManager.CardCount()).Append(" capacity=").Append(testPlayer.MaxInventory);
        }
        sb.Append(" focus=").Append(focus).Append(" pad=").Append(showFocus>now);
        var groups=new HashSet<string>();
        foreach(var it in draws)groups.Add(it.group.ToString());
        foreach(var name in groups)sb.Append(" ").Append(name);
        if (hand && topOrder > 0 && topOrder <= 3 && candidates != null)
        {
            var saved = UICamera.currentCamera;
            foreach (var c in candidates)
            {
                if (!c || !c.gameObject.activeInHierarchy || !c.enabled) continue;
                bool floop = c.name == "FLOOPButton";
                if (!floop && !c.GetComponent<CWLootingSequenceTrigger>() && !c.GetComponent<CWResultChestTrigger>()) continue;
                var cam = CameraFor(c.gameObject.layer);
                var p = cam ? Project(cam,c.bounds.center) : Vector2.zero;
                sb.Append("\nWorld ").Append(c.name).Append(" camera=").Append(cam ? cam.name : "none")
                  .Append(" live=").Append(floop ? FloopLane(c) : LiveLoot(c) ? 8 : 9)
                  .Append(" hit=").Append(InScreen(p) && HitUpper(c, ScreenPixel(p)))
                  .Append(" at=").Append(Mathf.RoundToInt(p.x)).Append(',').Append(Mathf.RoundToInt(p.y));
            }
            UICamera.currentCamera=saved;
        }
        foreach(var k in keys){
            if(!k.col)continue;
            sb.Append("\n").Append(k.group).Append(" ").Append(ShortPath(k.col.transform)).Append(" @")
                .Append(Mathf.RoundToInt(k.bottom.x/4)*4).Append(",").Append(Mathf.RoundToInt(k.bottom.y/4)*4);
        }
        string dump=sb.ToString();
        if(dump==lastDump)return;
        lastDump=dump;
        foreach(string line in dump.Split('\n'))UnityEngine.Debug.Log("ThorQA "+line);
    }
}
#endif
