# PowerShell 7, run from Assets/Scripts/Assembly-CSharp. This in-memory test uses the
# shipped definitions and source methods with disposable substitutes for Unity and saves.
$ErrorActionPreference='Stop'
$src=Get-Content CWGachaOpenChest.cs -Raw
$keys=Get-Content KeyListController.cs -Raw
$h=@'
using System;
using System.Collections.Generic;
using System.Globalization;
namespace UnityEngine{public class Random{static System.Random generator=new System.Random(551); public static int Range(int min,int max)=>generator.Next(min,max);}}
public class TFUtils{public static DateTime ServerTime;}
ANNUALCODE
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
public class Deck{public List<CardItem> Inventory=new List<CardItem>(); public int CardCount()=>Inventory.Count; public void AddCard(CardItem c)=>Inventory.Add(c);}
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
public class CardForm{public int Rarity;public string ID;}
public class CardItem{public CardForm Form;public CardItem(CardForm f){Form=f;}}
public class LeaderItem{}
public class PartyInfo{public string gachaId;}
public class GachaManager{
GACHATYPES

private Dictionary<string, Dictionary<string,int>> weightDict=new Dictionary<string, Dictionary<string,int>>();
private List<GachaScheme> schemes=new List<GachaScheme>();
private GachaWeightTable currNormalWeights,currPremiumWeights;
public static GachaManager Instance=new GachaManager();
public void Add(string id,int rank,int normal,int premium,int halloween,int holiday){
 weightDict[id]=new Dictionary<string,int>{{"NormalChestWeight",normal},{"PremiumChestWeight",premium},{"HalloweenCarnival",halloween},{"HolidayCarnival",holiday}};
 if(rank>0)CardDataManager.Instance.cards[id]=new CardForm{ID=id,Rarity=rank};
}
public void Plan(string column,string party,DateTime start,DateTime end){
 var premium=column!="NormalChestWeight";
 schemes.Add(new GachaScheme{start=start,end=LocalFestivalEnd(party,end),columns=new List<string>{column},coins=premium?0:10000,gems=premium?3:0,isPremium=premium,party=party});
}
public void GetChestCost(bool premium,ref int coins,ref int gems){var s=GetCurrentScheme(premium);coins=s.coins;gems=s.gems;}
public PartyInfo GetCurrentPartyInfo()=>null;
public string PickPremium(string party)=>throw new Exception("Unexpected premium roll");
public static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
public void PlanEvent(string column,string party,string first,string last) {
 Plan(column,party,AnnualEvents.ChestTime(first),AnnualEvents.ChestTime(last));
}
public string VerifyCalendar(){
 Plan("NormalChestWeight","",DateTime.MinValue,DateTime.MaxValue);
 Plan("PremiumChestWeight","",DateTime.MinValue,DateTime.MaxValue);
 int count=0;
 foreach (var row in schemes) {
   if (row.start.Year!=2024) continue;
   count++;
   foreach (var year in new[]{2026,2027,2028}) {
     var start=row.start.AddYears(year-2024);
     var end=row.end.AddYears(year-2024);
     TFUtils.ServerTime=start.AddTicks(-1);
     Check(GetCurrentScheme(true).party!=row.party,"early "+row.party+" "+start);
     TFUtils.ServerTime=start;
     var first=GetCurrentScheme(true);
     Check(first.party==row.party && first.start==start && first.end==end,"wrong event at "+start);
     Check(GetCurrentScheme(false).coins==10000 && GetCurrentScheme(false).party=="","changed normal chest");
     TFUtils.ServerTime=end.AddTicks(-1);
     if(row.end.Year==2024)Check(GetCurrentScheme(true).party==row.party,"ended early "+row.party);
     TFUtils.ServerTime=end;
     Check(GetCurrentScheme(true).party!=row.party,"did not end "+row.party);
   }
 }
 Check(count==27,"wrong number of annual events");
 foreach(int day in new[]{1,12,19,24,27}){
   TFUtils.ServerTime=new DateTime(2027,1,day,12,0,0);
   Check(GetCurrentScheme(true).party=="party_obsidian","January continuation "+day);
 }
 TFUtils.ServerTime=new DateTime(2025,1,15,12,0,0);
 Check(GetCurrentScheme(true).party=="party_obsidian","authored Obsidian must beat projection");
 TFUtils.ServerTime=new DateTime(2027,1,15,12,0,0);
 Check(GetCurrentScheme(true).party=="party_swamp","overlapping Swamp");
 ThorProfile.LocalPlay=false;
 Check(GetCurrentScheme(true).party=="","offline-only recurrence");
 ThorProfile.LocalPlay=true;
 return "27 scheduled premium events passed for three years, including interruptions and normal-chest isolation.";
}
public void CheckTables(){
 Plan("NormalChestWeight","",DateTime.MinValue,DateTime.MaxValue);
 Plan("PremiumChestWeight","",DateTime.MinValue,DateTime.MaxValue);
 Plan("HalloweenCarnival","party_halloween",new DateTime(2024,10,28,16,0,0),new DateTime(2024,11,6));
 Plan("HolidayCarnival","party_holiday",new DateTime(2024,12,9,16,0,0),new DateTime(2024,12,25));
 foreach(int y in new[]{2024,2026,2028}){
   TFUtils.ServerTime=new DateTime(y,10,31,23,59,59);Check(GetCurrentScheme(true).party=="party_halloween","Halloween");
   TFUtils.ServerTime=new DateTime(y,11,5,12,0,0);Check(GetCurrentScheme(true).party=="party_halloween","Halloween duration");
   TFUtils.ServerTime=new DateTime(y,11,6);Check(GetCurrentScheme(true).party=="","Halloween end");
   TFUtils.ServerTime=new DateTime(y,12,25).AddDays(1).AddTicks(-1);Check(GetCurrentScheme(true).party=="party_holiday","Dec 25");
   TFUtils.ServerTime=new DateTime(y,12,26);Check(GetCurrentScheme(true).party=="","Christmas end");
 }
 Check(LocalFestivalEnd("party_halloween",new DateTime(2026,10,31))==new DateTime(2026,11,1),"Halloween inclusive");
 Check(PremiumGuaranteesThreeStars(null)&&currPremiumWeights.totalWeight==647,"default premium");
 Check(!PremiumGuaranteesThreeStars(new PartyInfo{gachaId="HalloweenCarnival"})&&currPremiumWeights.totalWeight==2095,"Halloween premium");
 Check(!PremiumGuaranteesThreeStars(new PartyInfo{gachaId="HolidayCarnival"})&&currPremiumWeights.totalWeight==1497,"Christmas premium");
 var d=new Deck();
 bool complete;
 var pool=CoinChestPool(d,out complete);
 Check(!complete&&pool.weights.Count==416&&pool.totalWeight==3940,"normal pool");
 int prev=0;
 foreach(var pair in pool.weights){
   int own=weightDict.ContainsKey(pair.name)?weightDict[pair.name]["NormalChestWeight"]:0;
   Check(pair.weight-prev==Math.Max(1,own),"individual weight "+pair.name);
   prev=pair.weight;
 }
}
public void CheckComplete(Deck d,int count){
 bool done;
 var pool=CoinChestPool(d,out done);
 Check(done&&pool.weights.Count==count&&pool.totalWeight==3940+count-416,"complete pool");
}
NORMALCODE

}
public class LeaderManager{
 public bool owned;
 public bool AlreadyOwned(string id)=>false;
 public Dictionary<string,bool> leaderForms=new Dictionary<string,bool>{{"Leader_JakeSweater",true}};
 public static LeaderManager Instance=new LeaderManager();
 public LeaderItem AddNewLeaderIfUnique(string id){if(owned)return null; owned=true;return new LeaderItem();}
}
public class SQUtils{public static bool StartsWith(string s,string sub)=>s.StartsWith(sub,StringComparison.OrdinalIgnoreCase);}
public class CardDataManager{
 public static CardDataManager Instance=new CardDataManager();
 public Dictionary<string,CardForm> cards=new Dictionary<string,CardForm>();public bool Loaded=true;
 public CardForm GetCard(string id,bool fallback)=>cards.ContainsKey(id)?cards[id]:null;
 public List<CardForm> GetCards()=>new List<CardForm>(cards.Values);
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
 public static string Run(){
  var g=GachaManager.Instance;
  g.CheckTables();
  var p=PlayerInfoScript.active=new PlayerInfoScript{MaxInventory=500,Coins=6000000};
  var m=CWGachaController.active=new CWGachaController{activeChest=CWGachaController.ChestType.Normal,costGems=0,costCoins=10000};
  var o=new Opening();
  var d=p.DeckManager;
  bool complete;
  var seen=new HashSet<string>(StringComparer.Ordinal);
  string first=null;
  for(int n=0;n<416;n++){
    m.cardID=g.PickCoinChest(d,out complete);
    GachaManager.Check(!complete&&m.cardID!=null&&!m.cardID.StartsWith("Leader_")&&seen.Add(m.cardID),"duplicate "+n);
    if(first==null)first=m.cardID;
    o.Offer(m,p,null,null,complete);
    if(n==0){m.canChooseChest=true;o.OnClick();GachaManager.Check(p.saves==0&&p.Coins==6000000,"cancel charged");m.canChooseChest=false;o.Offer(m,p,null,null,complete);}
    if(n==415){
      for(int rep=0;rep<30;rep++)GachaManager.Check(g.PickCoinChest(d,out complete)==m.cardID&&!complete,"last remaining");
    }
    o.OnClick();o.OnClick();
    CardItem c;LeaderItem l;
    GachaManager.Check(o.TakePrize(out c,out l)&&c.Form.ID==m.cardID&&l==null&&!o.TakePrize(out c,out l),"receipt");
    GachaManager.Check(p.saves==n+1&&d.CardCount()==n+1&&p.Coins==6000000-(n+1)*10000,"settled");
  }
  g.CheckComplete(d,416);
  for(int n=0;n<2;n++){
    m.cardID=g.PickCoinChest(d,out complete);
    GachaManager.Check(complete&&seen.Contains(m.cardID),"fallback ID");o.Offer(m,p,null,null,complete);o.OnClick();
    CardItem c;LeaderItem l;GachaManager.Check(o.TakePrize(out c,out l)&&p.saves==417+n,"fallback commit");
  }
  d.Inventory.Add(d.Inventory[1]);d.Inventory.Add(d.Inventory[1]);
  m.cardID=g.PickCoinChest(d,out complete);o.Offer(m,p,null,null,complete);
  d.Inventory.RemoveAll(c=>c.Form.ID==first);
  int old=p.Coins;
  o.OnClick();GachaManager.Check(p.saves==418&&p.Coins==old,"stale completed selection");m.canChooseChest=false;
  m.cardID=g.PickCoinChest(d,out complete);GachaManager.Check(!complete&&m.cardID==first,"sold ID returns");
  o.Offer(m,p,null,null,complete);p.MaxInventory=d.CardCount();o.OnClick();GachaManager.Check(p.saves==418&&p.Coins==old,"full");
  p.MaxInventory=500;m.canChooseChest=false;
  o.Offer(m,p,null,null,complete);d.AddCard(new CardItem(CardDataManager.Instance.GetCard(first,false)));
  o.OnClick();GachaManager.Check(p.saves==418&&p.Coins==old,"stale final ID");m.canChooseChest=false;
  g.Add("Creature_ExtraFixture",4,0,0,0,0);
  g.Add("Leader_UnknownFixture",0,777,0,0,0);
  m.cardID=g.PickCoinChest(d,out complete);GachaManager.Check(!complete&&m.cardID=="Creature_ExtraFixture","dynamic size and leader exclusion");
  o.Offer(m,p,null,null,complete);o.OnClick();g.CheckComplete(d,417);
  return "416 unique settlements, two weighted repeat draws, cancellation, stale and full offers, sale, duplicate inventory, synthetic 417th ID, leader exclusion, seasonal windows and all premium tables passed.";
 }
}
'@
function Get-TestSlice([string]$Text,[string]$Begin,[string]$End) { $n=$Text.IndexOf($Begin); return $Text.Substring($n,$Text.IndexOf($End,$n)-$n) }
$h=$h.Replace('SELECTED',(Get-TestSlice $keys 'private static bool Usable' 'public bool IsEmpty')).Replace('METHODS',((Get-TestSlice $src 'private PlayerInfoScript buyer;' 'private void Awake()')+(Get-TestSlice $src 'internal void Offer' 'private void Present()')+(Get-TestSlice $src 'private void OnClick()' 'private void ShowEffects')))
$gacha=Get-Content GachaManager.cs -Raw
$normal=(Get-TestSlice $gacha 'private static DateTime LocalFestivalEnd' 'private void RecalculateWeightsForDailyGift')+(Get-TestSlice $gacha 'private GachaWeightTable CoinChestPool' 'public string PickNormal()')
$h=$h.Replace('GACHATYPES',(Get-TestSlice $gacha 'private class GachaWeightPair' 'public const string CardStandardGachaColumn')).Replace('NORMALCODE',$normal.Replace('PlayerDeckManager','Deck'))
$annual=Get-Content AnnualEvents.cs -Raw
$h=$h.Replace('ANNUALCODE',$annual.Substring($annual.IndexOf('internal static class AnnualEvents')))
Add-Type -TypeDefinition $h
$bp='..\..\StreamingAssets\Blueprints'
$weights=@{}
foreach($r in (Get-Content "$bp\db_GachaWeights.json" -Raw | ConvertFrom-Json)){ $weights[$r.CardID]=$r }
foreach($name in @('Creatures','Buildings','Spells')){
 foreach($card in (Get-Content "$bp\db_$name.json" -Raw | ConvertFrom-Json)){
  $row=$weights[$card.ID]
  [GachaManager]::Instance.Add($card.ID,$card.Rarity,[int]$row.NormalChestWeight,[int]$row.PremiumChestWeight,[int]$row.HalloweenCarnival,[int]$row.HolidayCarnival)
 }
}
[Opening]::Run()
$calendar=[GachaManager]::new()
foreach($row in (Get-Content "$bp\db_GachaSchedule.json" -Raw | ConvertFrom-Json)){
 if($row.ChestType -eq 'Premium' -and $row.StartDate -like '2024-*') {
   $calendar.PlanEvent($row.Weight1,$row.Party,$row.StartDate,$row.EndDate)
 }
}
$calendar.VerifyCalendar()
