# Isolated logic fixtures. Run with pwsh from Assets/Scripts/Assembly-CSharp.
$ErrorActionPreference='Stop'
$src=Get-Content CWGachaOpenChest.cs -Raw
$keys=Get-Content KeyListController.cs -Raw
$h=@'
using System;
using System.Collections.Generic;
public class PlayerInfoScript{
 public int Gems=6,Coins=20000,MaxInventory=3,saves;
 public bool ready=true,keyUnlocked=true;
 public static PlayerInfoScript active;
 public static PlayerInfoScript GetInstance()=>active;
 public bool IsReady()=>ready;
 public bool IsKeyGatchaUnlocked()=>keyUnlocked;
 public Deck DeckManager=new Deck();
 public Ring GachaKeys=new Ring();
 public void Save(){saves++;}
}
public class Ring{public List<GachaKey> _GachaKeys=new List<GachaKey>();}
public class Deck{ public int Count; public int CardCount()=>Count; public void AddCard(CardItem card){Count++;}}
public class GachaKey{public int Count=1;public string Type="Key_Christmas";}
public class KeyRingDataManager{
 public static KeyRingDataManager Instance=new KeyRingDataManager();
 public object GetKeyRingItem(string id)=>id=="Key_Christmas"?new object():null;
}
public class KeyListController{
 public bool isActiveAndEnabled=true, KeyRingActive=true;
 public GachaKey keyRingItem=new GachaKey();
 public KeyListController currentController;
 public KeyListController(){currentController=this;}
SELECTED
}
public class ThorProfile{public static bool LocalPlay=true;}
public class CardForm{public int Rarity=3;}
public class CardItem{public CardItem(CardForm f){}}
public class LeaderItem{}
public class PartyInfo{public string gachaId;}
public class GachaManager{
 public static GachaManager Instance;
 public int fee=3;
 public PartyInfo party;
 public void GetChestCost(bool p,ref int c,ref int g){c=p?0:10000;g=p?fee:0;}
 public PartyInfo GetCurrentPartyInfo()=>party;
 public bool CanAwardCoinChest(Deck deck,string id,bool completeAtOffer)=>id=="card"&&!completeAtOffer;
 public string PickPremium(string p)=>"card";
}
public class LeaderManager{
 public bool owned;
 public Dictionary<string,bool> leaderForms=new Dictionary<string,bool>{{"Leader_JakeSweater",true}};
 public static LeaderManager Instance;
 public LeaderItem AddNewLeaderIfUnique(string id){if(owned)return null; owned=true;return new LeaderItem();}
}
public class SQUtils{public static bool StartsWith(string s,string sub)=>s.StartsWith(sub,StringComparison.OrdinalIgnoreCase);}
public class CardDataManager{
 public static CardDataManager Instance=new CardDataManager();
 public CardForm GetCard(string id,bool fallback)=>fallback||id=="card"||id=="Building_ComfyCave"?new CardForm():null;
}
public enum TutorialTrigger {GatchaTutorialSave}
public class TutorialManager {
 public bool IsLastInFlow=true;
 public string Flow="GATCHA";
 public static TutorialManager Instance=new TutorialManager();
 public TutorialManager Find(TutorialTrigger t)=>this;
}
public class TutorialMonitor{
 public static TutorialMonitor Instance=new TutorialMonitor();
 public bool first;
 public bool TriggerTutorial(TutorialManager step){if(first)PlayerInfoScript.active.Save(); return first;}
}
public enum SendMessageOptions{DontRequireReceiver}
public class CWGachaController{
 public enum ChestType{Normal,Premium}
 public ChestType activeChest=ChestType.Premium;
 public bool OpenPremiumChestWithKey,OpenPremiumChestForFree,canChooseChest;
 public string cardID="card";
 public int costGems=3,costCoins;
 public static CWGachaController active;
 public static CWGachaController GetInstance()=>active;
 public CWGachaController noButton=>this;
 public bool collider=true;
 public void SetWorldChestCollider(bool s){collider=s;}
 public void SendMessage(string m, SendMessageOptions opt){canChooseChest=true;}
}
public class Opening{
 bool presenting,isActiveAndEnabled=true;
 int presented;
 void Present(){presenting=true;presented++;OnClick();presenting=false;}
 void ShowEffects(CWGachaController menu){}
METHODS
 public static string Test(){
   int passed=0;
   foreach(var test in new[]{"premium","normal","season","expired","invalidOffer","stalePrice","noFunds","lowCoins","full","unready","badId","badLeader","key","keyStack","keyConsumed","keySwitched","keyLocked","keyNoChoice","keyDuplicate","free","wrongFree","wrongPlayer","disabled","stalePrize"}){
    var p=PlayerInfoScript.active=new PlayerInfoScript();
    var m=CWGachaController.active=new CWGachaController();
    var g=GachaManager.Instance=new GachaManager();
    var l=LeaderManager.Instance=new LeaderManager();
    var o=new Opening();
    KeyListController k=null;
    var token=new GachaKey();
    bool keyed=test.StartsWith("key");
    bool normal=test=="normal"||test=="lowCoins";
    if(normal){m.activeChest=CWGachaController.ChestType.Normal;m.costCoins=10000;m.costGems=0;}
    if(keyed){k=new KeyListController();m.OpenPremiumChestWithKey=true;m.cardID="Leader_JakeSweater";p.GachaKeys._GachaKeys.Add(token);}
    if(test=="season"||test=="expired")g.party=new PartyInfo();
    if(test=="invalidOffer"){g.fee=m.costGems=0;}
    if(test=="badId")m.cardID="bad";
    if(test=="badLeader")m.cardID="Leader_NotReal";
    if(test=="free"||test=="wrongFree"){m.OpenPremiumChestForFree=true;p.Gems=0;if(test=="free")m.cardID="Building_ComfyCave";}
    TutorialMonitor.Instance.first=m.OpenPremiumChestForFree;
    if(test=="keyNoChoice")k.currentController=null;
    o.Offer(m,p,g.party,k);
    switch(test){
    case "expired":g.party=null;break;
    case "stalePrice":g.fee=1;break;
    case "noFunds":p.Gems=2;break;
    case "lowCoins":p.Coins=9999;break;
    case "full":p.MaxInventory=0;break;
    case "unready":p.ready=false;break;
    case "keyStack":token.Count=2;break;
    case "keyConsumed":token.Count=0;break;
    case "keySwitched":p.GachaKeys._GachaKeys[0]=new GachaKey();break;
    case "keyLocked":p.keyUnlocked=false;break;
    case "keyDuplicate":l.owned=true;break;
    case "wrongPlayer":PlayerInfoScript.active=new PlayerInfoScript();break;
    case "disabled":o.isActiveAndEnabled=false;break;
    case "stalePrize":m.cardID="other";break;
    }
    int oldCoins=p.Coins,oldGems=p.Gems,oldKeys=token.Count;
    bool valid=test=="premium"||test=="normal"||test=="season"||test=="key"||test=="keyStack"||test=="free";
    o.OnClick();o.OnClick();
    CardItem c;LeaderItem h;
    if(o.TakePrize(out c,out h)!=valid || o.TakePrize(out c,out h) || p.saves!=(valid?1:0) ||
       p.Coins!=oldCoins-(valid&&normal?10000:0) || p.Gems!=oldGems-(valid&&!normal&&!keyed&&test!="free"?3:0) ||
       token.Count!=oldKeys-(valid&&keyed?1:0) || p.DeckManager.Count!=(valid&&!keyed?1:0) ||
       o.presented!=(valid?1:0) || m.collider==valid || (valid&&keyed&&!l.owned) ||
       (valid&&keyed&&p.GachaKeys._GachaKeys.Contains(token)!=(token.Count>0)))throw new Exception(test);
    passed++;
   }
   return passed+" isolated chest cases passed";
 }
}
'@
function Get-TestSlice([string]$Text,[string]$Begin,[string]$End) { $n=$Text.IndexOf($Begin); return $Text.Substring($n,$Text.IndexOf($End,$n)-$n) }
$h=$h.Replace('SELECTED',(Get-TestSlice $keys 'private static bool Usable' 'public bool IsEmpty')).Replace('METHODS',((Get-TestSlice $src 'private PlayerInfoScript buyer;' 'private void Awake()')+(Get-TestSlice $src 'internal void Offer' 'private void Present()')+(Get-TestSlice $src 'private void OnClick()' 'private void ShowEffects')))
Add-Type -TypeDefinition $h
[Opening]::Test()
