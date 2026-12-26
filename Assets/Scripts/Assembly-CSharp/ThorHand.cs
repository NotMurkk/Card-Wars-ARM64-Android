#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// The original NGUI hierarchy, materials and animation clocks remain authoritative.
// Project a subset of their existing quads into the lower display's coordinate space.
[DefaultExecutionOrder(-300)]
public sealed class ThorHand : MonoBehaviour
{
    const int W=1240,H=1080;
    enum Group { Top, Options, Extra, Deck, Store, Chest, Battle, Tray, Quest, Bar, Detail, Modal, Ring, Pointer, Ability, Creature, ObsoleteHint }
    struct Item {public UIWidget widget; public Group group; public Camera camera; public int order; public float distance; public int slot,layer;}
    struct Key {public Collider col; public Vector2 top,bottom; public Group group; public int order;}
    readonly List<Key> keys=new List<Key>();
    readonly List<Item> draws=new List<Item>();
    readonly Dictionary<Transform,Group> hierarchy=new Dictionary<Transform,Group>();
    readonly Dictionary<int,Camera> cameras=new Dictionary<int,Camera>();
    readonly Dictionary<UIWidget,Group> routed=new Dictionary<UIWidget,Group>();
    readonly List<UIWidget> stale=new List<UIWidget>();
    readonly BetterList<Vector3> verts=new BetterList<Vector3>();
    readonly BetterList<Vector2> uvs=new BetterList<Vector2>();
    readonly BetterList<Color32> colors=new BetterList<Color32>();
    readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
    AndroidJavaClass bridge;
    AndroidJavaObject activity;
    IntPtr frameMethod;
    readonly jvalue[] args=new jvalue[3];
    Texture2D pixels;
    RenderTexture canvas;
    bool live,paused,playingWheel,diagnosed;
    int focus,dir,target=-1;
    float connectAt,scanAt,repeatAt,showFocus,lockUntil,lastPaint;
    string scene="";
    CWTBDragToMove selected;
    CWPlayerHandsController hand;
    int topOrder;
    bool tileVisible,abilityVisible;
    UIButtonColor hover;
    UILabel placeHint;
    string originalHint;
    Vector2 pressed;
    int touchKey=-1;
    float buttonDown;
    int queuedLane=-1;
    int fingerId=-1;
    Vector2 began;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install(){
        if(!ThorProfile.LocalPlay||FindObjectOfType<ThorHand>()!=null)return;
        var obj=new GameObject("Thor display");DontDestroyOnLoad(obj);obj.AddComponent<ThorHand>();
    }
    void Start(){
        try{Open();}catch(Exception e){UnityEngine.Debug.LogWarning(e.Message);enabled=false;}
    }
    void Open(){
        using(var p=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            activity=p.GetStatic<AndroidJavaObject>("currentActivity");
        bridge=new AndroidJavaClass("io.notmurkk.dual.HandPanel");
        frameMethod=AndroidJNI.GetStaticMethodID(bridge.GetRawClass(),"frame","(Ljava/nio/ByteBuffer;II)V");
        args[1].i=W;args[2].i=H;
        canvas=new RenderTexture(W,H,0,RenderTextureFormat.ARGB32);
        pixels=new Texture2D(W,H,TextureFormat.RGBA32,false);
        foreach(var t in Resources.FindObjectsOfTypeAll<Texture2D>())
            if(t.name.StartsWith("TreeFort_")||t.name=="LandscapeAtlas")textures[t.name]=t;
        textures["felt"]=Resources.Load<Texture2D>("textures/board/GameBoardGrid_Loot");
        StartCoroutine(Present());
    }
    void Mark(UIWidget w){if(w && w.isActiveAndEnabled && w.panel && w.material)w.panel.MarkMaterialAsChanged(w.material,false);}
    void Restore(){
        if(hover){hover.OnHover(false);hover=null;}
        if(placeHint)placeHint.text=originalHint;
        placeHint=null;
        UIPanel.OnSecondaryDisplay=null;
        UICamera.MovedToSecondary=null;
        foreach(var kv in routed)Mark(kv.Key);
        routed.Clear();draws.Clear();keys.Clear();live=false;connectAt=0;
        Cancel();touchKey=-1;playingWheel=false;topOrder=0;tileVisible=false;
    }
    void OnApplicationPause(bool value){
        paused=value;
        if(value){Restore();if(bridge!=null)bridge.CallStatic("close",activity);}
    }
    void OnDisable(){
        Restore();
        if(bridge!=null){try{bridge.CallStatic("close",activity);}catch(Exception){} bridge.Dispose();bridge=null;}
        activity?.Dispose();
        if(canvas){canvas.Release();Destroy(canvas);}
        if(pixels)Destroy(pixels);
    }
    void Fault(Exception e){
        if(!diagnosed)UnityEngine.Debug.LogWarning("Thor routing: "+e);
        diagnosed=true;Restore();connectAt=Time.unscaledTime+1;
    }
    static Group Named(Transform t){
        if(t.name=="PlaceLabel_Sprite" && t.parent && t.parent.name=="B_5_PlayersFirstTurn_Placelabel")return Group.ObsoleteHint;
        switch(t.name){
            case "Q_5_BattleRing_ProtoType":case "Q_5a_BattleRing_AttackTutorial":
            case "Q_5a_BattleRing_DefendTutorial":return Group.Ring;
            case "Q_0_CardTray":return Group.Tray;
            case "F_QuestInfo":return Group.Quest;
            case "F_1_QuestsMap_BottomInfo":case "F_0_QuestsMenu_BottomInfo":case "C_1_DeckMenu_BottomInfo":
            case "E_0_GatchaMenuBottomInfo":case "BottomButtons":return Group.Bar;
            case "Q_9_AbilityDescription":return Group.Ability;
            case "Q_1_CreatureInfoPanel":return Group.Creature;
            case "P_1_ZoomCard":case "Q_6_BuildingDescription":
            case "Q_3_FloopDescription":case "Q_7_SpellDescription":return Group.Detail;
            case "P_8_YesNoReshuffle":case "P_5_ReturnToMainMenu":case "P_3_WarningPopUp":case "P_4_ReplaceWindow":case "Q_2_YesNo":case "Q_10_YesNoAbility":case "Q_12_SurrenderPopUp":
            case "E_1_YesNoWindow":case "I_2_AreYouSure":case "I_9_ConfirmPopup":case "B_2_ErrorPopup":
            case "B_3_Confirm":case "E_1_SellConfirm":case "E_2_ErrorPopup":case "B_7_BattleDeckError":
            case "M_Locked":case "J_TooManyCards":case "P_FCLeaderPopup":return Group.Modal;
        }
        if(t.parent && t.parent.name=="y_CardTutorial" && (t.name=="Attack" || t.name=="Defense" || t.name=="Magic Cost" || t.name=="Landscape Type"))return Group.Pointer;
        if(t.parent && t.parent.name=="9_MainMenuButtons"){
            switch(t.name){
                case "A_OptionsButton":return Group.Options;
                case "B_DeckManagerButton":case "G_ExtrasButton":return Group.Extra;
                case "C_DeckButton":return Group.Deck;
                case "D_MarketButton":return Group.Store;
                case "E_GachaButton":return Group.Chest;
                case "F_BattleButton":return Group.Battle;
            }
        }
        return Group.Top;
    }
    Group Where(Transform t){
        if(!t)return Group.Top;
        Group g;
        if(hierarchy.TryGetValue(t,out g))return g;
        g=Named(t);
        if(g==Group.Top && t.name.StartsWith("Tutorial_Arrow")){
            var a=t.GetComponent<CWTutorialArrow>();
            if(a&&a.Target)g=Where(a.Target.transform);
            if(g==Group.Top && abilityVisible)g=Group.Pointer;
        }
        if(g==Group.Top)g=Where(t.parent);
        hierarchy[t]=g;return g;
    }
    Camera CameraFor(int layer){
        Camera c;
        if(!cameras.TryGetValue(layer,out c)){c=NGUITools.FindCameraForLayer(layer);cameras[layer]=c;}
        return c;
    }
    static Vector2 Project(Camera cam,Vector3 world){
        var v=cam.WorldToViewportPoint(world);
        return new Vector2(v.x*1920,1080-v.y*1080);
    }
    static Vector2 Map(Group g,Vector2 p,Transform t){
        int i=(int)g-1;
        if(i>=0 && i<=5){
            float x=i<4?224+264*i:i==4?364:752;
            var a=new Vector2(i==5?1472:346+205*i,959);
            return new Vector2(x,i<4?306:774)+(p-a)*1.21f;
        }
        switch(g){
            case Group.Ring:return new Vector2(620,503)+(p-new Vector2(960,767))*1.59f;
            case Group.Tray:return new Vector2(620,1040)+(p-new Vector2(960,1080))*.78f;
            case Group.Quest:return ThorQuestLayout.Map(t,p);
            case Group.Pointer:return new Vector2(620,538)+Vector2.Scale(p-new Vector2(960,540),new Vector2(.79f,.81f));
            case Group.Ability:return new Vector2(620,530)+(p-new Vector2(960,130))*1.44f;
            case Group.Creature:return new Vector2(620,530)+(p-new Vector2(960,912))*1.15f;
            case Group.Bar:return new Vector2(620,866)+(p-new Vector2(960,960))*.575f;
            case Group.Detail:case Group.Modal:return new Vector2(620,540)+(p-new Vector2(960,540))*.84f;
        }
        return p;
    }
    static int Priority(Group g){
        if(g==Group.Ring)return 5;
        if(g==Group.Modal)return 4;
        if(g==Group.Detail || g==Group.Pointer || g==Group.Ability || g==Group.Creature)return 3;
        if(g==Group.Quest)return 2;
        return 1;
    }
    static bool InScreen(Vector2 p){return p.x>=0 && p.x<1920 && p.y>=0 && p.y<1080;}
    bool Moved(UIWidget w){return routed.ContainsKey(w);}
    void Resolve(){
        hierarchy.Clear();cameras.Clear();
        stale.Clear();
        foreach(var x in routed)
            if(!x.Key || !x.Key.isActiveAndEnabled || Where(x.Key.transform)!=x.Value)stale.Add(x.Key);
        foreach(var w in stale){routed.Remove(w);Mark(w);}
        var list=UIWidget.list;
        for(int i=0;i<list.size;i++){
            var w=list[i];if(!w || !w.isActiveAndEnabled||routed.ContainsKey(w))continue;
            if(hand && !placeHint && w is UILabel label && label.name=="PlaceLabel_Label1" &&
               label.transform.parent && label.transform.parent.name=="B_5_PlayersFirstTurn_Placelabel" &&
               KFFLocalization.ReturnLang()==LanguageCode.EN){
                placeHint=label;originalHint=label.text;
                label.text="Pick a card below, then choose a lane on either screen.";
            }
            var g=Where(w.transform);if(g==Group.Top)continue;
            routed[w]=g;Mark(w);
        }
    }
    static int CompareItems(Item a,Item b){
        int d=a.order.CompareTo(b.order);
        if(d==0)d=a.layer.CompareTo(b.layer);
        if(d==0)d=a.camera.depth.CompareTo(b.camera.depth);
        if(d==0)d=(a.slot>=0?1:0).CompareTo(b.slot>=0?1:0);
        if(d==0)d=(a.widget is UILabel?1:0).CompareTo(b.widget is UILabel?1:0);
        if(d==0)d=b.distance.CompareTo(a.distance);
        if(d==0)d=a.widget.depth.CompareTo(b.widget.depth);
        return d;
    }
    readonly Transform[] roots=new Transform[7];
    readonly Vector2[] centers=new Vector2[7];
    readonly float[] scales=new float[7];
    readonly Rect[] handBoxes=new Rect[7];
    int HandSlot(Transform t){
        if(!hand)return -1;
        for(int i=0;i<7;i++)if(roots[i] && (t==roots[i]||t.IsChildOf(roots[i])))return i;
        return -1;
    }
    void LayoutHand(){
        int count=0;
        for(int i=0;i<7;i++){
            roots[i]=null;handBoxes[i]=Rect.zero;
            if(!hand || hand.playerHands==null || i>=hand.playerHands.Length)continue;
            var o=hand.playerHands[i];if(!o || !o.activeInHierarchy)continue;
            var f=o.transform.Find("card/Card_Frame");
            if(!f)continue;
            var cam=CameraFor(f.gameObject.layer);if(!cam)continue;
            var center=Project(cam,f.position);if(!InScreen(center))continue;
            roots[i]=o.transform;centers[i]=center;
            scales[i]=Mathf.Max(1,Mathf.Abs(Project(cam,f.TransformPoint(Vector3.up)).y-center.y));
            count++;
        }
        if(count==0)return;
        int spare=0;
        int index=0,cols=count>6?4:count>3?3:count;
        if(count==4)cols=2;
        for(int i=0;i<7;i++){
            if(!roots[i])continue;
            int row=index/cols;
            int inRow=Math.Min(cols,count-row*cols);
            float h=count<=3?519:313,w=h*.704f;
            float cx=620+(index%cols-(inRow-1)*.5f)*(w+(cols==3?54:34));
            float cy=count<=3?379:207+row*341;
            if(selected){
                bool main=selected.transform==roots[i];
                // Keep the reader clear of both rows of reserve cards.
                int others=count-1;
                int rowCount=Mathf.Min(3,others-(spare/3)*3);
                h=main?625:others<=2?348:270;w=h*.704f;
                cx=main?302:856+(spare%3-(rowCount-1)*.5f)*(w+21);
                cy=main?378:others<=3?377:225+(spare/3)*304;
                if(!main)spare++;
            }
            if(!selected && showFocus>Time.unscaledTime && focus<keys.Count && keys[focus].col &&
               keys[focus].col.transform==roots[i]){cy-=10;h*=1.07f;w*=1.07f;}
            handBoxes[i]=new Rect(cx-w/2,cy-h/2,w,h);
            index++;
        }
    }
    void BuildFrame(){
        LayoutHand();
        int prior=topOrder;
        draws.Clear();topOrder=0;abilityVisible=false;
        foreach(var kv in routed){
            UIWidget w=kv.Key;
            if(kv.Value==Group.ObsoleteHint)continue;
            if(!w || !w.isActiveAndEnabled || !w.isVisible || !w.panel || !w.material)continue;
            var cam=CameraFor(w.panel.gameObject.layer);
            if(!cam || !cam.enabled)continue;
            Vector2 pos=Project(cam,w.transform.position);
            if(pos.x< -80||pos.x>2000||pos.y< -80||pos.y>1150)continue;
            if((int)kv.Value<=(int)Group.Battle && pos.y>=1080)continue;
            int order=Priority(kv.Value);
            int slot=kv.Value==Group.Tray?HandSlot(w.transform):-1;
            draws.Add(new Item{widget=w,group=kv.Value,camera=cam,order=order,slot=slot,
                layer=kv.Value==Group.Quest?ThorQuestLayout.DrawLayer(w.transform):kv.Value==Group.Pointer?1:0,
                distance=cam.transform.InverseTransformPoint(w.transform.position).z});
            if(kv.Value==Group.Ability && InScreen(pos))abilityVisible=true;
            if(InScreen(pos))topOrder=Math.Max(order,topOrder);
        }
        draws.Sort(CompareItems);
        playingWheel=topOrder==5;
        if(prior!=topOrder){scanAt=0;touchKey=-1;focus=0;keys.Clear();}
    }
    void Draw(Item item){
        var w=item.widget;verts.Clear();uvs.Clear();colors.Clear();
        w.WriteToBuffers(verts,uvs,colors,null,null);
        if(verts.size==0 || !w.material.SetPass(0))return;
        bool abilityHint=item.group==Group.Pointer && abilityVisible;
        var parent=w.panel.transform;
        var m=Matrix4x4.TRS(parent.position,parent.rotation,parent.lossyScale);
        GL.Begin(GL.QUADS);
        for(int i=0;i<verts.size;i++){
            Vector2 src=Project(item.camera,m.MultiplyPoint3x4(verts.buffer[i]));
            Vector2 xy=Map(item.group,src,w.transform);
            if(abilityHint)xy=src-new Vector2(960,540)+new Vector2(1088,540);
            if(item.slot>=0){
                var r=handBoxes[item.slot];
                xy=r.center+(src-centers[item.slot])*(r.height/scales[item.slot]);
            }
            GL.Color(colors.buffer[i]);GL.TexCoord(uvs.buffer[i]);GL.Vertex3(xy.x,xy.y,0);
        }
        GL.End();
    }
    Texture2D Tex(string n){
        Texture2D t;return textures.TryGetValue(n,out t)?t:null;
    }
    static void Image(Rect rect,Texture2D t,Rect uv){
        if(t)Graphics.DrawTexture(rect,t,uv,0,0,0,0);
    }
    Rect Tile(int i){
        bool raised=selected && target==i;
        return new Rect(325+169*i,raised?766:794,148,210);
    }
    void Table(){
        var month=DateTime.Now.Month;
        var felt=Tex(month==10?"TreeFort_Halloween_Table":month==12?"TreeFort_Christmas_Table":"TreeFort_Table");
        var wood=Tex("TreeFort_Floor");
        Image(new Rect(0,0,1240,1080),wood,new Rect(.01f,.51f,.98f,.48f));
        var inner=new Rect(33,34,1174,1012);
        if(felt && hand && (topOrder==1 || playingWheel))Image(inner,felt,new Rect(.006f,.27f,.86f,.72f));
        else Image(inner,Tex("felt"),new Rect(.006f,.04f,.988f,.96f));
    }
    static readonly string[] factionKeys={"!!FACTION_CORN","!!FACTION_PLAINS","!!FACTION_SWAMP","!!FACTION_COTTON","!!FACTION_SAND"};
    void Caption(UIFont font,string label,Rect r){
        if(!font || !font.material || string.IsNullOrEmpty(label))return;
        verts.Clear();uvs.Clear();colors.Clear();
        font.Print(label,Color.black,verts,uvs,colors,false,UIFont.SymbolStyle.None,UIFont.Alignment.Left,0,false);
        if(verts.size==0||!font.material.SetPass(0))return;
        Bounds bounds=new Bounds(verts.buffer[0],Vector3.zero);
        for(int k=1;k<verts.size;k++)bounds.Encapsulate(verts.buffer[k]);
        float scale=Mathf.Min((r.width-10)/Mathf.Max(.01f,bounds.size.x),16/Mathf.Max(.01f,bounds.size.y));
        GL.Begin(GL.QUADS);
        for(int k=0;k<verts.size;k++){
            Vector3 offset=(verts.buffer[k]-bounds.center)*scale;
            GL.Color(Color.black);GL.TexCoord(uvs.buffer[k]);
            GL.Vertex3(r.center.x+offset.x,r.y+r.height*.88f-offset.y,0);
        }
        GL.End();
    }
    void DrawLanes(){
        tileVisible=false;
        if(!hand || topOrder!=1 || !GameState.Instance.IsSetUp)return;
        UIFont font=null;
        bool tray=false;
        foreach(var item in draws){
            if(item.group!=Group.Tray)continue;
            if(item.widget.name=="CardTray_BG")tray=true;
            if(!font && item.widget is UILabel text)font=text.font;
        }
        var sheet=Tex("LandscapeAtlas");if(!tray||!sheet)return;
        tileVisible=hand.CanPlay();
        for(int i=0;i<4;i++){
            var terrain=GameState.Instance.GetLandscapeType(PlayerType.User,i);
            int type=(int)terrain;
            if(type<0||type>=5)continue;
            int cell=type==0?2:type==1?0:type==2?4:type==3?3:1;
            var r=Tile(i);
            var color=FactionManager.Instance.GetFactionData(terrain).FactionColor;
            Image(r,sheet,new Rect(.331055f*(cell%3),cell<3?.60254f:.203125f,.3291f,.39746f));
            Graphics.DrawTexture(r,sheet,new Rect(.6621094f,.209961f,.2744141f,.390625f),0,0,0,0,color*.5f);
            Caption(font,KFFLocalization.Get(factionKeys[type]),r);
        }
    }
    IEnumerator Present(){
        var wait=new WaitForEndOfFrame();
        while(true){
            yield return wait;
            if(!live || paused)continue;
            if(routed.Count==0 && draws.Count==0 && Time.unscaledTime-lastPaint<.23f)continue;
            if(!playingWheel && Time.unscaledTime-lastPaint<.026f)continue;
            lastPaint=Time.unscaledTime;
            try{BuildFrame();Paint();}catch(Exception e){Fault(e);}
        }
    }
    void Paint(){
        var prev=RenderTexture.active;
        RenderTexture.active=canvas;
        GL.PushMatrix();
        try{
            GL.Clear(true,true,new Color(.08f,.08f,.05f));
            GL.LoadPixelMatrix(0,1240,1080,0);
            Table();
            foreach(var it in draws){
                if(it.group==Group.Quest && ThorQuestLayout.Hidden(it.widget.transform))continue;
                if(topOrder>=4 && it.order<topOrder)continue;
                if(it.order==1 && topOrder>=2)continue;
                Draw(it);
            }
            DrawLanes();
            pixels.ReadPixels(new Rect(0,0,W,H),0,0,false);
        }finally{GL.PopMatrix();RenderTexture.active=prev;}
        var data=AndroidJNI.NewDirectByteBuffer(pixels.GetRawTextureData<byte>());
        try{
            args[0].l=data;
            AndroidJNI.CallStaticVoidMethod(bridge.GetRawClass(),frameMethod,args);
        }finally{AndroidJNI.DeleteLocalRef(data);}
    }
    bool MovedTarget(GameObject obj){return live && obj && Where(obj.transform)!=Group.Top;}
    bool Enabled(Collider c){
        if(!c||!c.enabled||!c.gameObject.activeInHierarchy)return false;
        if(!UICamera.useInputEnabler)return true;
        var en=c.GetComponent<UIInputEnabler>();return en && en.inputEnabled;
    }
    void Scan(){
        Collider old=focus>=0 && focus<keys.Count?keys[focus].col:null;
        keys.Clear();
        var previous=UICamera.currentCamera;
        try{
            foreach(var col in FindObjectsOfType<Collider>()){
                if(!Enabled(col))continue;
                var t=col.transform;
                var g=Where(t);
                string n=col.name;
                if(n.Contains("Blocker")||n.Contains("Collider_Back")||n.Contains("Dim")||n.Contains("Background"))continue;
                if(g==Group.Top && !col.GetComponent<UIButton>() && !col.GetComponent<UIButtonMessage>() &&
                   !n.Contains("Button") && !n.Contains("Quest") && !n.Contains("Tap"))continue;
                var cam=CameraFor(col.gameObject.layer);
                if(!cam||!cam.enabled)continue;
                Vector2 p=Project(cam,col.bounds.center);if(!InScreen(p))continue;
                if(g==Group.Quest && ThorQuestLayout.Hidden(t))continue;
                Vector2 q=g==Group.Top?p:Map(g,p,t);
                int slot=g==Group.Tray?HandSlot(t):-1;
                if(slot>=0)q=handBoxes[slot].center;
                if(g!=Group.Top && (q.x<0||q.x>1240||q.y<0||q.y>1080))continue;
                RaycastHit hit;
                if(!UICamera.Raycast(new Vector3(p.x*Screen.width/1920,(1080-p.y)*Screen.height/1080,0),out hit)||hit.collider!=col){
                    if(g!=Group.Tray || !col.GetComponent<CWTBDragToMove>())continue;
                }
                keys.Add(new Key{col=col,top=p,bottom=q,group=g,order=g==Group.Top?0:Priority(g)});
            }
        }finally{UICamera.currentCamera=previous;}
        int order=0;
        foreach(var key in keys)order=Math.Max(order,key.order);
        if(topOrder>=2)order=Math.Max(order,topOrder);
        if(order>0)keys.RemoveAll(k=>k.order<order);
        keys.Sort((a,b)=>{
            int ay=Mathf.RoundToInt(a.bottom.y/110),by=Mathf.RoundToInt(b.bottom.y/110);
            return ay!=by?ay.CompareTo(by):a.bottom.x.CompareTo(b.bottom.x);
        });
        focus=Mathf.Clamp(focus,0,Mathf.Max(0,keys.Count-1));
        if(hover && !keys.Exists(k=>k.col && k.col.gameObject==hover.gameObject)){hover.OnHover(false);hover=null;}
        if(old)for(int i=0;i<keys.Count;i++)if(keys[i].col==old)focus=i;
    }
    void Cancel(){
        if(selected)selected.ThorHighlight(-1);
        selected=null;target=-1;queuedLane=-1;fingerId=-1;
    }
    void Drop(int l){
        if(!selected||l<0||l>3)return;
        if(selected.ThorDrop(l)){
            selected=null;target=-1;scanAt=0;lockUntil=Time.unscaledTime+.32f;
        }
    }
    void Choose(int index){
        if(index<0||index>=keys.Count||Time.unscaledTime<lockUntil)return;
        Key key=keys[index];if(!Enabled(key.col) || key.order<topOrder && topOrder>=2)return;
        focus=index;
        var drag=key.col.GetComponent<CWTBDragToMove>();
        if(drag && key.group==Group.Tray){
            if(selected==drag){
                var tap=drag.GetComponent<CWTBTapToBringForward>();
                if(tap && !tap.zoomed){Cancel();tap.PlayZoomTween(true);}
                return;
            }
            Cancel();
            if(drag.ThorSelect()){
                selected=drag;target=0;scanAt=0;
                var tap=drag.GetComponent<CWTBTapToBringForward>();
                for(int i=0;tap && i<4;i++)if(tap.card.Form.CanPlay(PlayerType.User,i)){target=i;break;}
                drag.ThorHighlight(target);
            }
            return;
        }
        Cancel();lockUntil=Time.unscaledTime+.23f;
        if(key.group==Group.Top)bridge.CallStatic("tap",activity,key.top.x/1920,key.top.y/1080);
        else UICamera.PressSecondary(key.col,new Vector2(key.top.x*Screen.width/1920,(1080-key.top.y)*Screen.height/1080));
        scanAt=Time.unscaledTime+.26f;
    }
    int At(Vector2 p){
        int index=-1;float best=float.MaxValue;
        for(int i=0;i<keys.Count;i++){
            Key k=keys[i];if(k.group==Group.Top||!Enabled(k.col)||k.order<topOrder)continue;
            Camera cam=CameraFor(k.col.gameObject.layer);if(!cam)continue;
            var b=k.col.bounds;
            var a=Map(k.group,Project(cam,b.min),k.col.transform);
            var z=Map(k.group,Project(cam,b.max),k.col.transform);
            float w=Mathf.Max(82,Mathf.Abs(z.x-a.x));
            float h=Mathf.Max(88,Mathf.Abs(z.y-a.y));
            int slot=k.group==Group.Tray?HandSlot(k.col.transform):-1;
            if(slot>=0){if(handBoxes[slot].Contains(p))return i;continue;}
            var d=p-k.bottom;
            if(Mathf.Abs(d.x)>w/2+9 || Mathf.Abs(d.y)>h/2+9)continue;
            if(d.sqrMagnitude<best){index=i;best=d.sqrMagnitude;}
        }
        return index;
    }
    void Touch(int action,Vector2 p){
        if(action==3){touchKey=-1;return;}
        if(action==0){
            pressed=p;buttonDown=Time.unscaledTime;touchKey=At(p);
            if(selected && tileVisible)for(int i=0;i<4;i++)if(Tile(i).Contains(p))touchKey=50+i;
        }else if(action==1){
            int k=touchKey;touchKey=-1;
            if(k<0)return;
            if(k<keys.Count && k<50 && keys[k].col && keys[k].col.GetComponent<CWTBDragToMove>() && (p-pressed).magnitude>70){
                for(int i=0;i<4;i++)if(Tile(i).Contains(p)){
                    if(selected!=keys[k].col.GetComponent<CWTBDragToMove>())Choose(k);
                    Drop(i);return;
                }
            }
            if((p-pressed).magnitude>76||Time.unscaledTime-buttonDown>2f)return;
            if(k>=50){Drop(k-50);return;}
            if(k==At(p))Choose(k);
        }
    }
    void Move(int d,bool shoulder){
        if(selected && !shoulder){
            target=(target+(d>0?1:3))%4;selected.ThorHighlight(target);return;
        }
        if(keys.Count==0)return;
        bool changeCard=shoulder && selected;
        Cancel();showFocus=Time.unscaledTime+3f;
        if(shoulder){
            for(int j=1;j<=keys.Count;j++){
                int candidate=(focus+keys.Count+(d>0?j:-j))%keys.Count;
                if(!Enabled(keys[candidate].col)||!keys[candidate].col.GetComponent<CWTBDragToMove>())continue;
                focus=candidate;
                if(changeCard)Choose(focus);
                else keys[focus].col.GetComponent<CWTBDragToMove>().ThorSelect();
                return;
            }
            return;
        }
        var from=keys[focus].bottom;
        float best=float.MaxValue;int next=-1;
        for(int i=0;i<keys.Count;i++){
            if(!Enabled(keys[i].col))continue;
            Vector2 v=keys[i].bottom-from;
            float axis=Mathf.Abs(d)==1?v.x:v.y;
            float across=Mathf.Abs(d)==1?v.y:v.x;
            if(axis*Mathf.Sign(d)<12)continue;
            float score=Mathf.Abs(axis)+Mathf.Abs(across)*2;
            if(score<best){best=score;next=i;}
        }
        focus=next<0?(focus+keys.Count+(d>0?1:-1))%keys.Count:next;
        if(!Enabled(keys[focus].col))return;
        if(hover)hover.OnHover(false);
        hover=keys[focus].col.GetComponent<UIButtonColor>();
        if(hover)hover.OnHover(true);
        var drag=keys[focus].col.GetComponent<CWTBDragToMove>();
        if(drag)drag.ThorSelect();
    }
    void Controller(float now,bool confirm){
        if(hand && topOrder==1 && !selected && now>lockUntil){
            // Use the same active upper-screen controls and tutorial gates as touch.
            bool pause=Input.GetKeyDown(KeyCode.JoystickButton7);
            bool leader=Input.GetKeyDown(KeyCode.JoystickButton3);
            if(pause || leader){
                var origin=GameObject.Find(leader?"Q_8_PlayersInfo/Q_Player/Portrait":"Battle UI Panel");
                if(!origin)return;
                Transform button=origin.transform;
                if(pause){
                    var pauseButton=origin.GetComponentInChildren<PauseButton>();
                    if(!pauseButton)return;
                    button=pauseButton.transform;
                }
                var col=button.GetComponentInParent<Collider>();
                if(!col)col=button.GetComponentInChildren<Collider>();
                if(!Enabled(col))return;
                var cam=CameraFor(col.gameObject.layer);if(!cam)return;
                var pos=Project(cam,col.bounds.center);
                if(!InScreen(pos))return;
                bridge.CallStatic("tap",activity,pos.x/1920,pos.y/1080);
                lockUntil=now+.25f;
                return;
            }
        }
        if(Input.GetKeyDown(KeyCode.JoystickButton1)){
            if(selected){Cancel();return;}
            for(int i=0;i<keys.Count;i++){
                if(!Enabled(keys[i].col))continue;
                string n=keys[i].col.name.ToLowerInvariant();
                if(n.Contains("back")||n.Contains("cancel")||n.Contains("close")){Choose(i);break;}
            }
            return;
        }
        float h=Input.GetAxisRaw("Horizontal"),v=Input.GetAxisRaw("Vertical");
        if(Input.GetKey(KeyCode.LeftArrow))h=-1;if(Input.GetKey(KeyCode.RightArrow))h=1;
        if(Input.GetKey(KeyCode.DownArrow))v=-1;if(Input.GetKey(KeyCode.UpArrow))v=1;
        int d=Mathf.Abs(h)>.55f?(h>0?1:-1):Mathf.Abs(v)>.55f?(v>0?-2:2):0;
        bool l=Input.GetKeyDown(KeyCode.JoystickButton4),r=Input.GetKeyDown(KeyCode.JoystickButton5);
        if(l||r)d=l?-1:1;
        if(d!=0 && (dir!=d || now>repeatAt || l||r)){
            Move(d,l||r);repeatAt=now+(dir==d?.16f:.34f);
        }
        dir=d;
        if(confirm){if(selected)Drop(target);else Choose(focus);}
        if(selected && topOrder==1 && Input.touchCount>0){
            UnityEngine.Touch finger=Input.GetTouch(0);
            if(finger.phase==TouchPhase.Began){
                queuedLane=-1;fingerId=finger.fingerId;began=finger.position;
                if(Input.touchCount==1 && tileVisible)queuedLane=selected.ThorLaneAt(finger.position);
            }
            if(Input.touchCount!=1||finger.phase==TouchPhase.Canceled||finger.fingerId!=fingerId||(began-finger.position).magnitude>Screen.height*.055f)queuedLane=-1;
            if(finger.phase==TouchPhase.Ended){if(queuedLane>=0 && selected.ThorLaneAt(finger.position)==queuedLane && selected.ThorSelect())Drop(queuedLane);queuedLane=-1;fingerId=-1;}
        }
    }
    void Update(){
        if(paused||bridge==null)return;
        try{
            float now=Time.unscaledTime;
            if(now>connectAt){bridge.CallStatic("render",activity);connectAt=now+1;}
            int ev=bridge.CallStatic<int>("poll");
            if(ev<0){if(live)Restore();return;}
            if(!live){live=true;UIPanel.OnSecondaryDisplay=Moved;UICamera.MovedToSecondary=MovedTarget;scanAt=0;}
            string current=SceneManager.GetActiveScene().name;
            if(current!=scene){if(hover){hover.OnHover(false);hover=null;}Cancel();keys.Clear();scene=current;focus=0;scanAt=0;touchKey=-1;}
            hand=CWPlayerHandsController.GetInstance();
            Resolve();
            var ring=CWBattleSequenceController.GetInstance();
            bool a=Input.GetKeyDown(KeyCode.JoystickButton0);
            bool timing=ring && ring.animateFlag;
            if(timing||playingWheel){
                if(selected)Cancel();
                if(timing && (a || (ev>>24)==1))ring.ThorTimingInput=true;
                touchKey=-1;
                return;
            }
            if(selected && (!hand || !hand.CanPlay() || !selected.isActiveAndEnabled || topOrder>=3))Cancel();
            if(now>=scanAt && touchKey<0){Scan();scanAt=now+.21f;}
            if(ev>0)Touch((ev>>24)-1,new Vector2((ev>>12)&4095,ev&4095));
            Controller(now,a);
        }catch(Exception e){Fault(e);}
    }
}
#endif
internal static class ThorProfile
{
    internal static bool LocalPlay => UnityEngine.Application.identifier=="io.notmurkk.cardwars.thor";
}
