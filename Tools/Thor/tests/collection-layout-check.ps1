param([Parameter(Mandatory)][string]$Scripts)
$ErrorActionPreference='Stop'
$raw=Get-Content (Join-Path $Scripts 'ThorCollection.cs') -Raw
$raw=$raw.Replace('#if UNITY_ANDROID && !UNITY_EDITOR','#if true')
$stubs=@'
using System;
using System.Collections.Generic;
namespace UnityEngine {
    public class Object { public static implicit operator bool(Object o) { return o != null; } public static void Destroy(Object o){} }
    public class MonoBehaviour : Object {}
    public class GameObject : Object { public int layer=20; public bool activeInHierarchy=true,activeSelf=true; public Transform transform; public string name; public void SetActive(bool on){activeInHierarchy=activeSelf=on;} }
    public class Transform : Object {
        public GameObject gameObject = new GameObject();
        public string name;
        public Transform parent;
        public Vector3 position,localPosition,localScale=new Vector3(1,1,1);
        public SLOTUIAnchor anchor;
        public Dictionary<string,Transform> children = new Dictionary<string,Transform>();
        public Transform(string n,Transform p=null) { name=n;parent=p;gameObject.transform=this;if(p) p.children[n]=this; }
        public int childCount{get{return children.Count;}}
        public System.Collections.Generic.Dictionary<System.Type,object> parts=new System.Collections.Generic.Dictionary<System.Type,object>();
        public T GetComponent<T>() where T:class { return parts.ContainsKey(typeof(T)) ? parts[typeof(T)] as T : anchor as T; }
        public T Attach<T>(T value) { parts[typeof(T)]=value; return value; }
        public Transform Find(string path) { Transform t=this; foreach(string p in path.Split('/')) if(!t.children.TryGetValue(p,out t))return null;return t; }
        public Transform Child(string path) {Transform t=this;foreach(string p in path.Split('/'))t=t.Find(p)??new Transform(p,t);return t;}
    }
    public struct Vector2 {
        public float x,y;
        public Vector2(float a,float b) { x=a;y=b; }
        public static Vector2 operator+(Vector2 a,Vector2 b){return new Vector2(a.x+b.x,a.y+b.y);}
        public static Vector2 operator-(Vector2 a,Vector2 b){return new Vector2(a.x-b.x,a.y-b.y);}
        public static Vector2 operator*(Vector2 a,float s){return new Vector2(a.x*s,a.y*s);}
        public static Vector2 Scale(Vector2 a,Vector2 b){return new Vector2(a.x*b.x,a.y*b.y);}
        public static bool operator==(Vector2 a,Vector2 b){return a.x==b.x&&a.y==b.y;}
        public static bool operator!=(Vector2 a,Vector2 b){return !(a==b);}
        public override int GetHashCode(){return x.GetHashCode();}
        public override bool Equals(object obj){return obj is Vector2 && (Vector2)obj==this;}
    }
    public struct Vector3 {
        public float x,y,z;
        public Vector3(float a,float b,float c) {x=a;y=b;z=c;}
        public static Vector3 Scale(Vector3 a,Vector3 b){return new Vector3(a.x*b.x,a.y*b.y,a.z*b.z);}
        public static Vector3 zero {get{return new Vector3();}}
        public static Vector3 operator-(Vector3 a,Vector3 b){return new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);}
        public static bool operator==(Vector3 a,Vector3 b){return a.x==b.x&&a.y==b.y&&a.z==b.z;}
        public static bool operator!=(Vector3 a,Vector3 b){return !(a==b);}
        public override int GetHashCode(){return x.GetHashCode();}
        public override bool Equals(object obj){return obj is Vector3 && (Vector3)obj==this;}
    }
    public class Camera : Object { public bool isActiveAndEnabled=true; }
    public static class Time { public static int frameCount=1; }
    public struct Bounds {
        public Vector3 min,max;
        public Vector3 size{get{return max-min;}}
        public Vector3 center{get{return new Vector3((min.x+max.x)/2,(min.y+max.y)/2,0);}}
        public Bounds(Vector3 a,Vector3 b){min=max=a;}
        public void Encapsulate(Vector3 v){
            min.x=Mathf.Min(min.x,v.x);max.x=Mathf.Max(max.x,v.x);
            min.y=Mathf.Min(min.y,v.y);max.y=Mathf.Max(max.y,v.y);
        }
    }
    public static class Mathf {
        public static float Min(float a,float b){return a<b?a:b;}
        public static float Max(float a,float b){return a>b?a:b;}
    }
    public static class GL {
        public const int QUADS=7;
        public static void Begin(int i){} public static void End(){}
        public static void Color(Color c){} public static void TexCoord(Vector2 v){}
        public static void Vertex3(float x,float y,float z){}
    }
    public class Batch<T> {public int size; public T[] buffer=new T[256]; public void Clear(){size=0;}}
    public class Material:Object {public bool SetPass(int pass){return true;}}
    public class UIFont:Object {
        public Material material=new Material();
        public enum SymbolStyle {None}
        public enum Alignment {Left}
        // A wide glyph box exercises both left and right column constraints.
        public void Print(string text,Color c,Batch<Vector3> verts,Batch<Vector2> uv,Batch<Color> colors,bool code,SymbolStyle style,Alignment align,int width,bool pre){
            if(string.IsNullOrEmpty(text))return;
            for(int n=0;n<4;n++)verts.buffer[verts.size++]=new Vector3((n%2==0?-.05f:text.Length*.85f),n<2?-.92f:.1f,0);
        }
    }
    public struct Color { public static Color white,black; }
}
public enum CardType { Creature, Building, Spell, None }
public enum SortType { NONE, ATK, DEF, TYPE, NAME, FACT, RARE, MP }
public enum LanguageCode { EN }
public static class KFFLocalization {public static LanguageCode ReturnLang(){return LanguageCode.EN;}public static string Get(string s){return s;}}
public static class CWDeckSortButton {public static string SortTitle(SortType sort){return sort.ToString();}}
public class CardForm {public string ID; public CardType Type;}
public class CardItem {public CardForm Form;}
public class CardDataManager {
    public static CardDataManager Instance=new CardDataManager();
    public bool Loaded=true;
    public int reads;
    public System.Collections.Generic.Dictionary<string,CardForm> cards=new System.Collections.Generic.Dictionary<string,CardForm>();
    public System.Collections.Generic.List<CardForm> GetCards(){++reads;return new System.Collections.Generic.List<CardForm>(cards.Values);}
    public CardForm GetCard(string id,bool fallback){CardForm form;return cards.TryGetValue(id,out form)?form:null;}
}
public class PlayerInfoScript:Object {
    static PlayerInfoScript instance=new PlayerInfoScript();
    public static PlayerInfoScript GetInstance(){return instance;}
    public PlayerDeckManager DeckManager=new PlayerDeckManager();
}
public class PlayerDeckManager {
    public System.Collections.Generic.List<CardItem> Inventory=new System.Collections.Generic.List<CardItem>();
    public static SortType GetPrimarySort(){return SortType.RARE;}
}
public class UIGrid:Object { public int maxPerLine=2; public float cellHeight=270,cellWidth=200; public bool isActiveAndEnabled=true; public void Reposition(){} }
public class UIFastGrid:Object { public int maxPerLine=2,BoundCount,reflows; public float cellHeight=330; public void ReflowBoundItems(){reflows++;} }
public class UIDraggablePanel:Object { public Vector2 relativePositionOnReset; public Vector3 currentMomentum; public bool disableDragIfFits; public void ResetPosition(){} }
public class CWDeckInventory:Object {public CardType panelType; public bool hero; public bool GetShowHeroes(){return hero;}}
public class CWDeckSellCards:Object {public CardType panelType;}
public class CWDeckCardList:Object {public System.Collections.Generic.List<int> chosenList=new System.Collections.Generic.List<int>();}
public class CWDeckConfirmSell:Object {public CWDeckCardList cardList=new CWDeckCardList();}
public class LeaderManager {public static LeaderManager Instance=new LeaderManager();public System.Collections.Generic.List<int> leaders=new System.Collections.Generic.List<int>();}
public class UIWidget:Object {public enum Pivot {Center} public Pivot pivot; public Transform transform=new Transform("Element"); public Color color; public int depth; public bool enabled;public string name;}
public class UILabel:UIWidget {public enum Effect { Outline }public Effect effectStyle; public Color effectColor; public string text; public GameObject font=new GameObject();}
public class UISprite:UIWidget {public GameObject atlas=new GameObject();public string spriteName;}
public static class NGUITools {
    public static GameObject AddChild(GameObject p){return new Transform("Empty",p.transform).gameObject;}
    public static T AddWidget<T>(GameObject p) where T:UIWidget,new(){var item=new T();item.transform=new Transform(typeof(T).Name,p.transform); return item.transform.Attach(item);}
}
public class SLOTUIAnchor : Object {
    public Vector2 screenOffset;
    public Transform transform;
    public float syncWidthScale;
    public SLOTUIAnchor(Transform f,float x,float y){screenOffset=new Vector2(x,y);transform=f;f.anchor=this;}
}
public class UICamera : Object {
    public Camera cachedCamera=new Camera();
    public static UICamera FindCameraForLayer(int layer){return layer==0?null:new UICamera();}
}
public class CWTutorialArrow : Object { public GameObject Target; }
public class PanelManagerDeck : Object {
    public Camera uiCamera=new Camera();
    static PanelManagerDeck deck = new PanelManagerDeck();
    public static PanelManagerDeck GetInstance(){return deck;}
}
public class DeckManagerNavigation : Object {
    static DeckManagerNavigation deck=new DeckManagerNavigation();
    public Transform transform=new Transform("DeckManager UI Panel");
    public static DeckManagerNavigation GetInstance(){return deck;}
}
public sealed partial class ThorHand {
    enum Group { Top, ObsoleteHint, Collection, CollectionEdit, CollectionSort, CollectionModal }
    static Vector2 Project(Camera camera,Vector3 position){return new Vector2(position.x,position.y);}
    static int count;
    int topOrder=1;
    class Item {public int order=1;public Group group=Group.Collection;public UIWidget widget=new UILabel();}
    readonly System.Collections.Generic.List<Item> draws=new System.Collections.Generic.List<Item>();
    static Vector2 Around(Vector2 c,float w,float h){return c;}
    static void Letter(string s,Vector2 p){}
    UIFont menuFont=new UIFont();
    static readonly Color ink=Color.black;
    readonly Batch<Vector3> verts=new Batch<Vector3>();
    readonly Batch<Vector2> uvs=new Batch<Vector2>();
    readonly Batch<Color> colors=new Batch<Color>();
    bool repaint;
    int panelDraws;
    void Art(string name,Vector2 p,bool sliced=false,float scale=.92f){if(name=="PopUpSprite_1")++panelDraws;}
    static Transform Root { get {return DeckManagerNavigation.GetInstance().transform;} }
    static Group GroupAt(Transform t) {
        for(; t; t=t.parent){ Group g=CollectionGroup(t);if(g!=Group.Top)return g;}
        return Group.Top;
    }
    static void Check(bool ok,string why) {if(!ok)throw new Exception(why);++count;}
    static void Close(float a,float b,string why){Check(Math.Abs(a-b)<.1f,why+" got "+a+" expected "+b);}
    static Vector2 Action(string path,int priority, float w=0,float h=0) {
        var t=Root.Child(path);
        var g=GroupAt(t);
        Check(CollectionOrder(g)==priority,path+" wrong group "+g);
        if(priority==0)return new Vector2();
        var child=t.Child("TestSprite");
        Check(GroupAt(child)==g,path+" child not routed");
        var c=CollectionMap(g,new Vector2(),t);
        var a=CollectionMap(g,new Vector2(),child);
        var b=CollectionMap(g,new Vector2(w/2,h/2),t);
        Close(c.x,a.x,path+" visual X");Close(c.y,a.y,path+" visual Y");
        Check(b.x<1240 && b.y<1080 && 2*c.x>b.x && 2*c.y>b.y,path+" out of bounds");
        return c;
    }
    static void Viewport(bool sell) {
        var page=Root.Child(sell ? "E_0_SellCards":"D_0_Inventory");
        var frame=new SLOTUIAnchor(page.Child("CardGrid_Root"),281,sell?-40:-54);
        var table=new SLOTUIAnchor(page.Child(sell?"CardTable":"Table"),354,sell?-70:-95);
        var pane=new SLOTUIAnchor(page.Child("LeftPane"),140,0);
        var scroll=new SLOTUIAnchor(page.Child("LeftPane/ScrollBarHorizontal"),0,0);
        scroll.syncWidthScale=.00075f;
        scroll.transform.localPosition=new Vector3(280,sell?-402:-415.64f,0);
        var hand=new ThorHand();
        hand.RefreshCollectionViewport(); hand.RefreshCollectionViewport();
        Close(frame.screenOffset.x,52,"frame x");
        Close(table.screenOffset.x-frame.screenOffset.x,73*1.26f,"table x");
        Close(table.transform.localScale.y,1.26f,"scale");
        Close(scroll.transform.localPosition.x*.9310345f+140*1.6875f,116.4f,"bar x");
        float expected=540+(sell?24:34)*1.6875f+((sell?402:415.64f)*.9310345f-(sell?40:54)*1.6875f)*1.26f;
        Close(540-scroll.transform.localPosition.y*.9310345f,expected,"bar y");
        pane.transform.gameObject.activeInHierarchy=false;
        page.gameObject.activeInHierarchy=false;
        hand.RefreshCollectionViewport();
        Close(frame.screenOffset.x,281,"frame restored");
        Close(table.screenOffset.x,354,"table restored");
        Close(table.transform.localScale.x,1,"scale restored");
        Close(scroll.transform.localPosition.x,280,"bar restored");
        Check(scroll.syncWidthScale==.00075f,"bar width restored");
    }
    static void CountTests(){
        var db=CardDataManager.Instance=new CardDataManager();
        var deck=PlayerInfoScript.GetInstance().DeckManager;
        var owned=deck.Inventory;
        var pages=new[]{Root.Find("D_0_Inventory"),Root.Find("E_0_SellCards")};
        var hand=new ThorHand();
        LeaderManager.Instance.leaders.Clear();
        LeaderManager.Instance.leaders.AddRange(new[]{1,2,3,4});
        for(int i=0;i<416;i++){
            var f=new CardForm{ID="c"+i,Type=i<341?CardType.Creature:i<389?CardType.Spell:CardType.Building};
            db.cards.Add(f.ID,f);
        }
        for(int i=0;i<13;i++)owned.Add(new CardItem{Form=db.cards["c"+(i%7)]});
        db.Loaded=false;
        hand.RefreshCollectionCounts(pages[0]);
        Check(!hand.countPage && db.reads==0,"wait for the full catalog");
        db.Loaded=true;
        foreach(var page in pages){
            page.gameObject.SetActive(true);
            hand.RefreshCollectionCounts(page);
            Check(hand.repaint && hand.countPage==page,"show panel on inventory and sell");
            var stats=hand.collectionCounts.values;
            Check(stats[0]=="7 / 416" && stats[1]=="13" && stats[2]=="13" && stats[3]=="0" && stats[4]=="0" && stats[5]=="4","separate copies, unique forms and heroes");
            var previous=(string[])stats.Clone();
            hand.repaint=false;
            hand.RefreshCollectionCounts(page);
            Check(!hand.repaint && db.reads==1,"stable frame does not requery catalog");
            for(int i=0;i<stats.Length;++i)Check(object.ReferenceEquals(stats[i],previous[i]),"reuse number strings");
            hand.panelDraws=0;
            for(int order=0;order<5;order++){
                hand.topOrder=order;hand.DrawCollectionDetails();
            }
            Check(hand.panelDraws==1 && hand.verts.size==48,"one panel behind no modals");
            for(int i=0;i<6;i++){
                int start=i*8;
                float xLeft=hand.verts.buffer[start].x, xRight=hand.verts.buffer[start+5].x;
                Close(xLeft,105,"left column aligned");Close(xRight,551,"right column aligned");
                Check(hand.verts.buffer[start+1].x+17<hand.verts.buffer[start+4].x,"gutter even for long translations");
                Check(hand.verts.buffer[start+2].y>=290 && hand.verts.buffer[start].y<=700,"inside frame");
            }
            page.gameObject.SetActive(false);
            hand.topOrder=1;hand.DrawCollectionDetails();
            Check(hand.panelDraws==1,"hide on exit");
        }
        owned[0]=new CardItem{Form=db.cards["c341"]};
        owned[1]=new CardItem{Form=db.cards["c389"]};
        hand.RefreshCollectionCounts(pages[0]);
        var next=hand.collectionCounts.values;
        Check(hand.repaint && next[0]=="9 / 416" && next[1]=="13" && next[2]=="11" && next[3]=="1" && next[4]=="1","replace forms without changing inventory length");
        hand.repaint=false;
        LeaderManager.Instance.leaders.Add(5);
        hand.RefreshCollectionCounts(pages[0]);
        Check(hand.repaint && next[1]=="13" && next[5]=="5","hero-only change repaints without changing copies");
        owned.Clear();
        owned.Add(null);owned.Add(new CardItem());owned.Add(new CardItem{Form=new CardForm{ID="foreign"}});
        hand.RefreshCollectionCounts(pages[0]);
        Check(next[0]=="0 / 416" && next[1]=="0","empty and invalid inventory");
        owned.Clear();
        foreach(var form in db.cards.Values)owned.Add(new CardItem{Form=form});
        for(int i=0;i<1000;i++)owned.Add(owned[0]);
        hand.RefreshCollectionCounts(pages[0]);
        Check(next[0]=="416 / 416" && next[1]=="1416" && next[2]=="1341" && next[3]=="48" && next[4]=="27","full catalog plus repeats "+string.Join(",",next));
        var replacement=CardDataManager.Instance=new CardDataManager();
        replacement.cards=db.cards;
        replacement.cards.Add("future",new CardForm{ID="future"});
        hand.RefreshCollectionCounts(pages[0]);
        Check(next[0]=="416 / 417" && replacement.reads==1,"new catalog updates denominator");
        hand.RestoreCollectionDetails();
        Check(!hand.countPage,"no count panel after leaving collection");
    }
    public static int Verify(){
        foreach(string page in new []{"D_0_Inventory","E_0_SellCards"}){
            foreach(string tab in new[]{"1_Creature","2_Spell","3_Building"})Action(page+"/TopTabs/Tabs/UIGrid/"+tab,1,218,148);
            Action(page+"/LeftPane/SortButton",1,233,167);
            Check(GroupAt(Root.Child(page+"/LeftPane/CardCounts/CardCount_BG"))==Group.ObsoleteHint,"original totals hidden on Thor");
            Action(page+"/LeftPane/ScrollBarHorizontal/Foreground",0);
        }
        Action("D_0_Inventory/TopTabs/Tabs/UIGrid/5_Hero",1,218,148);
        Action("D_0_Inventory/Table/Table/UIGrid/DeckCard",0);
        Action("E_0_SellCards/CardTable/CardTable/UIGrid/DeckCard",0);
        Action("E_0_SellCards/LeftPane/SellButton",1,416,168);
        foreach(string name in new[]{"EditDeckButton","SortButton","LandscapeButton"})Action("B_0_BuildDeck/BottomButtons/"+name,1,332,143);
        Action("B_0_BuildDeck/LeftPane/HeroPanel/BattleDeckButton",1,208,152);
        Action("B_0_BuildDeck/LeftPane/HeroPanel/ChangeButton",0);
        Action("B_0_BuildDeck/LeftPane/Nameplate_Root/Button_NextDeck",1);
        foreach(string name in new[]{"CreaturesButton","SpellsButton","BuildingsButton","SortButton","CancelButton","ConfirmButton"})Action("B_1_AddPanel/Buttons/"+name,2,294,151);
        Action("B_1_AddPanel/Table_Root/Table/UITable",0);
        Action("B_4_SelectHero/Buttons/CloseButton",2,281,159);
        Action("B_4_SelectHero/Buttons/SelectButton",2,281,159);
        foreach(string panel in new[]{"B_5_SortPanel","B_6_SortPanelB1","D_5_SortPanel","E_3_SortPanel"}){
            string p=panel+"/Buttons/";
            Action(p+"CloseButton",3,98,98);
            foreach(string name in new[]{"ATK","DEF","FACTION","TYPE","NAME","RARITY","NONE"})Action(p+"SortButton_"+name,3,419,233);
            Action(p+"BackgroundDim",0);
            Action(panel+"/Collider",0);
        }
        foreach(string name in new[]{"CREATURES","SPELLS","BUILDINGS"})Action("B_5_SortPanel/Buttons/FilterButton_"+name,3,419,233);
        foreach(string panel in new[]{"B_5_SortPanel","B_6_SortPanelB1","D_5_SortPanel","E_3_SortPanel"}){
            var node=Root.Find(panel);
            var button=node.Find("Buttons/SortButton_ATK");
            var label=button.Find("TestSprite");
            float rest=1920-(panel=="D_5_SortPanel" ? 300:290)*1.6875f;
            node.position=new Vector3(rest,0,0);
            Time.frameCount++;
            var start=CollectionMap(Group.CollectionSort,new Vector2(),button);
            node.position=new Vector3(rest+100,0,0);
            Time.frameCount++;
            var middle=CollectionMap(Group.CollectionSort,new Vector2(),button);
            var painted=CollectionMap(Group.CollectionSort,new Vector2(),label);
            Close(middle.x-start.x,109,"native slide "+panel);
            Close(middle.x,painted.x,"slide consistency "+panel);
        }
        Action("B_3_Confirm/Buttons/OKButton",3,466,186);
        Action("B_3_Confirm/Buttons/CloseButton",3,466,186);
        Action("B_3_Confirm/Cards/DeckCard3",3,245,348);
        Action("B_3_Confirm/Buttons/BackgroundDim",0);
        Action("B_2_ZoomCard",4,552,782);
        Action("B_2_ZoomLeader",4,552,782);
        Action("E_1_SellConfirm/Buttons/SellButton",3,419,187);
        Action("E_1_SellConfirm/Buttons/CloseButton",3,419,187);
        Action("E_1_SellConfirm/Table/UITable/DeckCard",0);
        Action("E_2_ErrorPopup/Button",4);
        Action("E_2_ErrorPopup/Title/UILabel",4);
        Action("E_2_ErrorPopup/Background/BG_Title",4);
        Action("B_7_BattleDeckError/Background/Frame",4);
        Action("C_0_Fuse/LeftSide/SortRoot/SortButton",1,393,280);
        Action("C_0_Fuse/RightSide/Needed/CraftButton",1,373,140);
        Action("C_0_Fuse/RightSide/Needed/Cost",1);
        Action("C_0_Fuse/RightSide/Needed/Ingredient2/DeckCard",0);
        Action("C_0_Fuse/Table/Table/UIGrid",0);
        foreach(string panel in new[]{"D_0_Inventory/LeftPane/InventoryTitle","E_0_SellCards/LeftPane/SellCardsTitle",
            "C_0_Fuse/LeftSide/HeaderRoot","C_0_Fuse/RightSide/Needed/Cost"}){
            var node=Root.Child(panel);
            node.gameObject.layer=0;
            var widget=node.Child("Layer20");
            widget.gameObject.layer=20;
            node.position=new Vector3(259,391,0);
            var mapped=CollectionMap(Group.Collection,new Vector2(259,391),widget);
            bool header=panel.EndsWith("HeaderRoot");
            bool cost=panel.EndsWith("Cost");
            Close(mapped.x,cost?645:620,"unlayered root X "+panel);
            Close(mapped.y,header?160:cost?372:146,"unlayered root Y "+panel);
        }
        var back=new Transform("Menu UI Panel").Child("B_1_BackToMenu/0. Back");
        Check(GroupAt(back)==Group.Collection,"back");
        PanelManagerDeck.GetInstance().uiCamera.isActiveAndEnabled=false;
        Check(GroupAt(back)==Group.Top,"back off");
        PanelManagerDeck.GetInstance().uiCamera.isActiveAndEnabled=true;
        Root.Find("D_0_Inventory").gameObject.activeInHierarchy=true;
        Root.Find("E_0_SellCards").gameObject.activeInHierarchy=false;
        Viewport(false);
        Root.Find("E_0_SellCards").gameObject.activeInHierarchy=true;
        Viewport(true);
        foreach(int n in new int[]{1,2,3,4,5}){
            var cells=new Transform("UITable");
            cells.localPosition=new Vector3(-401.9f,102.2f,0);
            var drag=new UIDraggablePanel();
            var table=new UIGrid{maxPerLine=5};
            var preview=new SalePreview(cells,drag,table,n);
            float left=cells.localPosition.x;
            float right=left+(n-1)*table.cellWidth*cells.localScale.x;
            Close(left+right,0,"sale review centered");
            Check(right+297*.275f*cells.localScale.x<508.25f,"sale right edge");
            Check(420*.55f*cells.localScale.y<459.34f,"sale height");
            preview.Restore();
            Close(cells.localPosition.x,-401.9f,"sale restored");
            Close(cells.localScale.x,1,"sale magnification restored");
        }
        var pageRoot=new Transform("D_0_Inventory");
        var frame=pageRoot.Child("CardGrid_Root/CardGrid_BG");
        frame.localScale=new Vector3(1489,705,1);
        frame.localPosition=new Vector3(0,365,0);
        pageRoot.Child("LeftPane/SortButton/Label").Attach(new UILabel());
        var sort=pageRoot.Find("LeftPane/SortButton").gameObject;
        var sell=pageRoot.Child("LeftPane/SellButton").gameObject;
        var list=pageRoot.Child("Table/Table/UIGrid");
        var fast=list.Attach(new UIFastGrid());
        var inventory=list.Attach(new CWDeckInventory{panelType=CardType.Spell});
        list.localPosition=new Vector3(0,150,0);
        var browser=new UIDraggablePanel();
        var compact=new CollectionRows(pageRoot,list,browser);
        foreach (int n in new int[]{0,1,2,3,4,5,8,10,11,12,50,1000,2,0,1}) {
            fast.BoundCount=n;
            compact.Refresh();
            int before=fast.reflows;
            compact.Refresh();
            Check(fast.reflows==before,"no repeated reflow");
            Check(fast.maxPerLine==(n>0&&n<=4?1:2),"row count");
            Check(sort.activeSelf==(n>1),"sort availability");
            Check(sell.activeSelf==(n>0),"sale availability");
            Check(list.localScale.x==(n<1||n>4?1f:n==4?1.36f:1.72f),"short row scale");
            if(n==0){
                var empty=pageRoot.Find("CardGrid_Root/Empty");
                Check(empty.Find("UILabel").GetComponent<UILabel>().text=="No spells collected yet","empty category");
                Close(empty.localPosition.x,744.5f,"empty state x");
                Close(empty.localPosition.y,12.5f,"empty state y");
            }
        }
        foreach(var type in new[]{CardType.Creature,CardType.Spell,CardType.Building,CardType.None}){
            inventory.panelType=type;
            inventory.hero=type==CardType.None;
            fast.BoundCount=0;
            compact.Refresh();
            var emptyText=frame.parent.Find("Empty/UILabel").GetComponent<UILabel>().text;
            string tab=inventory.hero?"heroes":type==CardType.Creature?"creatures":type==CardType.Spell?"spells":"buildings";
            Check(emptyText=="No "+tab+" collected yet",tab+" zero-copy message");
            Check(!sort.activeSelf && !sell.activeSelf,tab+" no empty buttons");
            fast.BoundCount=42;
            compact.Refresh();
            Check(sort.activeSelf!=inventory.hero && sell.activeSelf,tab+" available actions");
            Check(fast.maxPerLine==2 && list.localScale.x==1,tab+" long list");
        }
        inventory.hero=true;
        fast.BoundCount=2;
        compact.Refresh();
        Check(!sort.activeSelf,"no card sorting on heroes");
        compact.Restore();
        Check(sort.activeSelf && sell.activeSelf,"availability restored");
        Check(fast.maxPerLine==2 && list.localPosition.y==150 && list.localScale.x==1,"full grid restored");
        var leaders=pageRoot.Child("Hero/UITable");
        var fixedGrid=leaders.Attach(new UIGrid());
        LeaderManager.Instance.leaders.AddRange(new []{1,2});
        var heroRows=new CollectionRows(pageRoot,leaders,browser);
        heroRows.Refresh();
        Check(fixedGrid.maxPerLine==1 && browser.relativePositionOnReset.x==.5f,"two heroes centered");
        heroRows.Restore();
        Check(fixedGrid.maxPerLine==2 && browser.relativePositionOnReset.x==0,"hero grid restored");
        CountTests();
        return count;
    }
}
'@
Add-Type -TypeDefinition ($raw+"`n"+$stubs.Replace('using System;','').Replace('using System.Collections.Generic;','').Replace(': Object',': UnityEngine.Object').Replace('Dictionary<string,Transform>','System.Collections.Generic.Dictionary<string,Transform>').Replace('Math.Abs','System.Math.Abs').Replace('new Exception(','new System.Exception('))
[ThorHand]::Verify()
