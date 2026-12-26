#requires -Version 7.0
param([Parameter(Mandatory)][string]$Scripts)
$ErrorActionPreference = 'Stop'

# PowerShell ships Roslyn. Compile the production declarations by name so formatting,
# comments and unrelated methods never become part of this host-only fixture.
function Get-FocusMembers([string]$file, [string[]]$names) {
    $source = Get-Content -LiteralPath (Join-Path $Scripts $file) -Raw
    $options = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithPreprocessorSymbols([string[]]@('UNITY_ANDROID'))
    $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source, $options)
    $owner = $tree.GetRoot().Members | Where-Object { $_.Identifier.ValueText -eq 'ThorHand' }
    foreach ($member in $owner.Members) {
        $name = if ($member.Kind() -eq 'FieldDeclaration') {
            $member.Declaration.Variables[0].Identifier.ValueText
        } else { $member.Identifier.ValueText }
        if ($name -cin $names) { $member.ToString() }
    }
}
$members = @(
    Get-FocusMembers 'ThorHand.cs' @('Group')
    Get-FocusMembers 'ThorPad.cs' @('padMode','focusQuestPlay','resumeButton','resumeCard','resumeGroup','resumeScene',
        'resumeDeadline','ForgetFocus','RememberHandCard','RememberFocus','ResumeFocus','PadMode')
    Get-FocusMembers 'ThorPaging.cs' @('pagingVersion','PagingBusy','CancelPaging','readerGrid','readerItem','readerExpiry',
        'ForgetGridItem','RememberGridItem','ResumeGridItem','PagingGrid','VisiblePageItem')
) -join "`n"

$fixture = @'
using System;
using System.Collections.Generic;
public class ThorHand {
    // Only simulate the inputs to the focus code. No input dispatch, renderer or game state.
    class Obj { public static implicit operator bool(Obj x) => x != null; }
    // Two value-equal copies must stay distinguishable by object identity.
    class CardItem {
        public string ID = "same";
        public override bool Equals(object obj) => obj is CardItem item && item.ID == ID;
        public override int GetHashCode() => ID.GetHashCode();
    }
    class CWDeckCard : Obj { public CardItem card; }
    class CWDeckZoom : CWDeckCard {}
    class CWDeckHero : Obj { public object leader; }
    class CWLeaderZoom : CWDeckHero {}
    class Transform : Obj {
        public Transform parent, grid;
        public string name;
        public object component;
        public Transform gameObject => this;
        public int layer => 0;
        public bool activeInHierarchy = true;
        public Transform Find(string path) => path == "Table/Table/UIGrid" ? grid : null;
        public bool IsChildOf(Transform node) => this == node || (parent && parent.IsChildOf(node));
        public T GetComponent<T>() where T:class => component as T;
    }
    class Collider : Transform {
        public Transform transform => this;
        public Collider bounds => this;
        public int center = 1;
        public bool enabled = true, hit = true;
    }
    class UIDraggablePanel : Obj {
        public bool isActiveAndEnabled = true, Pressed, visible = true;
        public UIDraggablePanel panel => this;
        public bool IsVisible(int point) => visible;
    }
    class PanelManagerDeck : Obj {
        public Collider activeCard;
        public static PanelManagerDeck Instance = new PanelManagerDeck();
        public static PanelManagerDeck GetInstance() => Instance;
    }
    class Camera : Obj { public bool isActiveAndEnabled = true; }
    static class UICamera { public static Camera currentCamera = new Camera(); }
    static class Time { public static float unscaledTime; }
    class Hand : Obj { public bool playable = true; public bool CanPlay() => playable; }
    class Feedback : Obj { public void OnHover(bool value){} public void AfterAction(){} }
    struct Key { public Collider col; public Group group; }
    readonly List<Key> keys = new List<Key>();
    int focus = 0, activeSceneHandle = 1, topOrder = 1;
    bool requestHandFocus = true, live = true, repaint;
    float showFocus;
    Camera camera = new Camera();
    Hand hand = new Hand();
    Feedback hover = null, navigation = new Feedback();
    bool Enabled(Collider c) => c && c.enabled && c.activeInHierarchy;
    CardItem HandCard(Collider c) => c.component as CardItem;
    bool DeckPage(Transform t) => t.name == "D_0_Inventory";
    Camera CameraFor(int layer) => camera;
    int Project(Camera cam, int point) => point;
    bool InScreen(int p) => p > 0;
    int ScreenPixel(int p) => p;
    bool HitUpper(Collider c, int point) { UICamera.currentCamera = camera; return c.hit; }

    /* production */

    int checks;
    void Check(bool pass,string why) { if (!pass) throw new Exception(why); checks++; }
    void Add(Collider col,Group group=Group.Top) => keys.Add(new Key{col=col,group=group});
    void TestResume() {
        var first = new CardItem();
        var copy = new CardItem();
        var source = new Collider{component=first};
        Add(source,Group.Tray); RememberFocus(); keys.Clear();
        source.component = copy;
        Time.unscaledTime = 300; // The lid was shut longer than the restore window.
        Add(source,Group.Tray);
        Check(first.Equals(copy) && ResumeFocus(-1)==-1,"recycled hand slot with identical card ID");
        var rebound = new Collider{component=first,enabled=false};
        Add(rebound,Group.Tray);
        Check(ResumeFocus(0)==0,"disabled card");
        rebound.enabled=true; hand.playable=false;
        Check(ResumeFocus(0)==0,"opponent turn");
        hand.playable=true; topOrder=2;
        Check(ResumeFocus(0)==0,"modal");
        topOrder=1; Time.unscaledTime+=.4f;
        Check(ResumeFocus(0)==1 && repaint && float.IsPositiveInfinity(showFocus) && !requestHandFocus,"rebound hand card");
        Check(ResumeFocus(0)==0,"restore once only");
        RememberHandCard(first); activeSceneHandle++;
        Check(ResumeFocus(0)==0,"new scene discards prior card");
        RememberHandCard(first); focusQuestPlay=true; PadMode(false); PadMode(true);
        Check(ResumeFocus(0)==0 && !focusQuestPlay && showFocus==0,"touch cancels pending focus");
        keys.Clear(); Add(source,Group.Options); RememberFocus(); keys.Clear();
        Add(new Collider(),Group.Options); Add(source,Group.Store);
        Check(ResumeFocus(-1)==-1,"both button and group must match");
        Add(source,Group.Options); Check(ResumeFocus(-1)==2,"original menu button");
        keys.Clear(); Add(source,Group.InventorySpace); RememberFocus();
        Check(ResumeFocus(-1)==-1,"purchase buttons are never remembered");
        RememberHandCard(first); Check(ResumeFocus(-1)==-1,"partial scan");
        Time.unscaledTime+=2; Add(rebound,Group.Tray);
        Check(ResumeFocus(-1)==-1,"hand recovery expires");
    }
    void TestGrid() {
        keys.Clear();
        var drag = new UIDraggablePanel();
        var page = new Transform{name="D_0_Inventory"};
        var grid = page.grid = new Transform{parent=new Transform{parent=page,component=drag}};
        var first = new CardItem();
        var card = new CWDeckCard{card=first};
        var old = PanelManagerDeck.Instance.activeCard = new Collider{parent=grid,component=card};
        var zoom = new Collider{component=new CWDeckZoom{card=first}};
        Add(old); RememberGridItem(zoom);
        Check(ResumeFocus(-1)==0,"unchanged visible card");
        RememberGridItem(zoom); card.card=new CardItem();
        var cell = new Collider{parent=new Transform(),component=new CWDeckCard{card=first}};
        Add(cell); Check(ResumeFocus(-1)==-1,"recycled cell and same card on another grid");
        cell.parent=grid; topOrder=4; Check(ResumeFocus(-1)==-1,"zoom still open");
        topOrder=1; drag.Pressed=true; Check(ResumeFocus(-1)==-1,"active drag");
        drag.Pressed=false; drag.visible=false; Check(ResumeFocus(-1)==-1,"clipped card");
        drag.visible=true; camera.isActiveAndEnabled=false; Check(ResumeFocus(-1)==-1,"inactive camera");
        camera.isActiveAndEnabled=true; cell.center=-1; Check(ResumeFocus(-1)==-1,"offscreen card");
        cell.center=1; cell.hit=false; var before=UICamera.currentCamera;
        Check(ResumeFocus(-1)==-1 && UICamera.currentCamera==before,"covered card and restored camera");
        cell.hit=true; Check(ResumeFocus(-1)==1,"same instance rebound to a visible cell");
        RememberGridItem(zoom); Time.unscaledTime+=2;
        Check(ResumeFocus(-1)==-1,"grid timeout");
        RememberGridItem(zoom); grid.activeInHierarchy=false; ResumeFocus(-1); grid.activeInHierarchy=true;
        Check(ResumeFocus(-1)==-1,"leaving a grid forgets the cell");
        RememberGridItem(zoom); PadMode(false); PadMode(true);
        Check(ResumeFocus(-1)==-1,"touch cancels grid recovery");
        RememberGridItem(zoom); PagingBusy=true; ResumeFocus(-1); PagingBusy=false;
        Check(ResumeFocus(-1)==-1,"paging invalidates old cell identity");
        RememberGridItem(zoom); CancelPaging();
        Check(ResumeFocus(-1)==-1,"scene paging reset");
        var leader=new object();
        cell.component=new CWDeckHero{leader=leader};
        RememberGridItem(new Collider{component=new CWLeaderZoom{leader=leader}});
        Check(ResumeFocus(-1)==1,"hero identity");
    }
    public static int Verify() {
        var pad=new ThorHand(); pad.PadMode(true); pad.TestResume(); pad.TestGrid(); return pad.checks;
    }
}
'@
Add-Type -TypeDefinition ($fixture.Replace('/* production */',$members))
"Focus recovery checks passed: $([ThorHand]::Verify())"
