# Run with pwsh from Assets/Scripts/Assembly-CSharp. Uses only source snippets,
# temporary in-memory types and the shipped gift data. No Unity or player save.
$ErrorActionPreference="Stop"
$daily=Get-Content DailyGiftController.cs -Raw
$calendar=Get-Content CalendarGiftController.cs -Raw
$data1=Get-Content DailyGiftDataManager.cs -Raw
$data2=Get-Content CalendarGiftDataManager.cs -Raw
function Get-RewardSnippet([string]$Text,[string]$Begin,[string]$End){
 $i=$Text.IndexOf($Begin)
 return $Text.Substring($i,$Text.IndexOf($End,$i)-$i)
}
$code=@'
using System;
using System.Collections.Generic;
public class ThorProfile { public static bool LocalPlay=true; }
public class TFUtils { public static DateTime ServerTime=new DateTime(2026,12,23); }
public class KFFLocalization { public static string Get(string key)=>key; }
public class Deck {
 public int size;
 public int CardCount()=>size;
 public void AddCard(CardItem c){size++;}
}
public class Inventory {
 public List<KeyRingItem> _GachaKeys=new List<KeyRingItem>();
 public void AddKey(string id){_GachaKeys.Add(new KeyRingItem{ Type=id, Count=1 });}
}
public class KeyRingItem { public string Type; public int Count; }
public class KeyRingDataManager {
 public static KeyRingDataManager Instance=new KeyRingDataManager();
 public KeyRingItem GetKeyRingItem(string id)=> id=="Key_Christmas" ? new KeyRingItem{Type=id}:null;
}
public class CardForm{}
public class CardItem {public CardItem(CardForm card){}}
public class CardDataManager {
 public static CardDataManager Instance=new CardDataManager();
 public CardForm GetCard(string id,bool fallback)=>id=="card"||fallback ? new CardForm():null;
}
public class GachaManager {
 public static GachaManager Instance=new GachaManager();
 public string PickColumn(string c)=>"card";
}
public class ScheduleData {public List<CalendarGift> gifts=new List<CalendarGift>();}
public class PlayerInfoScript {
 public static PlayerInfoScript instance;
 public static PlayerInfoScript GetInstance()=>instance;
 public int Gems=10,Coins,GemsAccumulated,CoinsAccumulated,TotalTrophies,MaxInventory=10;
 public int NumUsedFreeGifts,saves;
 public bool ready=true,previous,claimed;
 public DateTime LastGiftTimestamp,DailyGiftTimestamp;
 public Deck DeckManager=new Deck();
 public Inventory GachaKeys=new Inventory();
 public bool IsReady()=>ready;
 public bool[] GetCalendarGiftClaimHistory(ScheduleData c)=>new[]{claimed};
 public bool NeedsCalendarReset()=>previous;
 public bool HasUnclaimedCalendarGift()=>!claimed;
 public int GetCurrentCalendarGiftIndex()=>0;
 public int GetNumCalendarGiftsClaimed(ScheduleData c)=>claimed?1:0;
 public void ResetCalendar(){previous=false;claimed=false;}
 public void ClaimCalendarGiftDay(int i){claimed=true;}
 public void Save(){saves++;}
}
public class DailyGiftDataManager {
 public static DailyGiftDataManager Instance=new DailyGiftDataManager();
 public int RetyGemCost=1;
 public DailyGift gift;
 public DailyGift GetGift(int index)=>gift;
}
public class CalendarGiftDataManager {
 public static CalendarGiftDataManager Instance=new CalendarGiftDataManager();
 public ScheduleData prev=new ScheduleData(),current=new ScheduleData();
 public ScheduleData GetActiveCalendar()=>current;
 public ScheduleData GetPreviousCalendar()=>prev;
 public int GetCatchupDayIndex(ScheduleData c)=>0;
 public List<CalendarGift> GetCalendarGifts(ScheduleData c)=>c.gifts;
}
public class Dummy {
 public bool enabled;
 public string text;
 public void SetActive(bool flag){}
 public void Play(bool f){}
}
public class Random {
 public static int roll;
 public static int Range(int start,int end){if(roll<start||roll>=end)throw new Exception("bad range");return roll;}
}
MODEL
LOCALAWARD
public class Wheel {
 public bool isActiveAndEnabled=true;
 public Dummy CardObj,GiftIcon,GiftLabel,ShowGiftTween,NotEnoughGemsTween,AreYouSureTween=new Dummy();
 public int numFreeGifts=1; public static int refreshDurationSec=86400;public int numCells=12,dailyGiftID=0;
 public DailyGift dailyGift;
 public string StandardCardID="card",GoldCardID="card",ObsidianCardID="card";
 public WheelState State=WheelState.Ready;
 public void Reset(){State=WheelState.Ready;dailyGift=DailyGiftDataManager.Instance.gift;}
 public void CancelInvoke(string name){}
 public void OnActivate(){throw new Exception("legacy path");}
WHEELCODE
 public static void Run() {
   foreach(string test in new[]{"free","paid","freeInvalid","paidFull","overflow","stale","switched","unready","gems","cancel","insufficient","card","closed"}){
    var o=new Wheel();
    var p=PlayerInfoScript.instance=new PlayerInfoScript();
    var manager=DailyGiftDataManager.Instance;
    manager.RetyGemCost=1;
    manager.gift=new DailyGift{Type="Coins",Quantity=5000};
    bool free=test.StartsWith("free");
    if(!free)p.LastGiftTimestamp=TFUtils.ServerTime;
    if(test=="freeInvalid"){manager.gift.Type="Card normal";manager.gift.Quantity=1;o.StandardCardID="invalid";}
    if(test=="paidFull"||test=="card"){manager.gift.Type="Card gold";manager.gift.Quantity=1;if(test=="paidFull")p.MaxInventory=0;}
    if(test=="overflow")p.Coins=int.MaxValue;
    if(test=="insufficient")p.Gems=0;
    if(test=="gems"){manager.gift.Type="Gems";manager.gift.Quantity=5;}
    int original=p.Coins;
    o.OnConfirm();
    if(test=="stale")manager.RetyGemCost=2;
    if(test=="switched")PlayerInfoScript.instance=new PlayerInfoScript();
    if(test=="unready")p.ready=false;
    if(test=="cancel")o.OnDisable();
    o.CheckGems();o.CheckGems();
    if(o.State==WheelState.Active)o.OnConfirm();
    o.OnDisable();o.CheckGems();
    bool success=test=="free"||test=="paid"||test=="card"||test=="gems"||test=="closed";
    if(p.saves!=(success?1:0)||p.Coins!=original+((test=="paid"||test=="free"||test=="closed")?5000:0)||
       p.Gems!=(test=="gems"?14:test=="insufficient"?0:success&&!free?9:10)||p.DeckManager.size!=(test=="card"?1:0)||
       (free&&p.LastGiftTimestamp==DateTime.MinValue==success))throw new Exception(test);
   }
 }
}
public class Calendar {
 public bool isActiveAndEnabled=true;
 public Dummy Card,CalendarButtonClose,IconReward,GiftRewardText,CalendarRewardShow,CalendarCatchupHide,NotEnoughGemsShow;
 private bool mWasKeyAwarded;
 public bool keyAwarded=>mWasKeyAwarded;
 private class UpsellInfo{ public int TotalCost,CatchupDayIndex; }
 private UpsellInfo upsellInfo;
 public void StopAllCoroutines(){}
 public void StartCoroutine(object a){}
 public object PresentLocalGift(CalendarGift g,CardItem c,KeyRingItem k,int d)=>null;
CALENDAR
 public static void Run(){
  foreach(string test in new[]{"ordinary","key","unknown","card","full","paid","cancel","lost","insufficient","claimed","stale","interrupt","bad","unready","expired","replay"}){
    var p=PlayerInfoScript.instance=new PlayerInfoScript();
    var o=new Calendar();
    var manager=CalendarGiftDataManager.Instance=new CalendarGiftDataManager();
    bool paid=p.previous=!(test=="ordinary"||test=="key"||test=="unknown"||test=="card"||test=="claimed"||test=="replay");
    var gift=new CalendarGift{GiftType="Coins",Quantity=3000,CatchupCost=2};
    var plan=paid?manager.prev:manager.current;
    plan.gifts.Add(gift);
    if(test=="unready")p.ready=false;
    if(test=="key"||test=="unknown"){gift.GiftType=test=="key"?"Key Key_Christmas":"Key bad";gift.Quantity=1;}
    if(test=="card"||test=="full"||test=="bad"){gift.GiftType=test=="bad"?"Card invalid":"Card normal";gift.Quantity=1;if(test=="full")p.MaxInventory=0;}
    if(test=="claimed")p.claimed=true;
    if(test=="insufficient")p.Gems=1;
    if(paid){
     o.offeredPlayer=p;o.offeredCalendar=plan;o.upsellInfo=new UpsellInfo{TotalCost=2,CatchupDayIndex=0};o.stage=GiftStage.Catchup;
     if(test=="cancel")o.OnDisable();
     if(test=="stale")gift.CatchupCost=3;
     if(test=="expired")manager.prev=new ScheduleData();
     if(test=="lost")PlayerInfoScript.instance=new PlayerInfoScript();
     o.ConfirmLocalCatchup();o.ConfirmLocalCatchup();
    }else{
     o.StartLocalGift(plan,0,0);o.StartLocalGift(plan,0,0);
    }
    o.OnDisable();o.ConfirmLocalCatchup();
    if(test=="replay"||test=="interrupt")o.StartLocalGift(plan,0,paid?2:0);
    bool valid=test=="ordinary"||test=="card"||test=="key"||test=="replay"||test=="paid"||test=="interrupt";
    if(p.saves!=(valid?1:0)||p.Coins!=(valid&&gift.GiftType=="Coins"?3000:0)||p.Gems!=(test=="insufficient"?1:paid&&valid?8:10)||
       p.GachaKeys._GachaKeys.Count!=(test=="key"?1:0)||p.DeckManager.size!=(test=="card"?1:0)||
       p.claimed!=((valid&&!paid)||test=="claimed")||p.previous!=(paid&&!valid))throw new Exception(test);
  }
 }
}
public class QuestData { public int StaminaAwarded, CoinsRewarded; }
public class QuestEarnings {
 public int earnedCoin=48;
 WINCODE
 public static int Verify(int hearts) {
  var q=new QuestData{CoinsRewarded=120,StaminaAwarded=hearts};
  foreach(bool offline in new[]{false,true}) {
   ThorProfile.LocalPlay=offline;
   foreach(bool first in new[]{true,false}) {
    var result = new QuestEarnings();
    int extra=offline && first && hearts>0 && hearts<=2147483 ? hearts*1000 : 0;
    int value=result.WinCoins(q,first);
    if(value!=168+extra || result.FirstClearCoins!=extra || q.CoinsRewarded!=120 ||
       result.earnedCoin!=48 || result.WinCoins(q,false)!=168 || result.FirstClearCoins!=0)
     throw new Exception("First-win bonus mismatch for "+hearts);
   }
  }
  return hearts>0 && hearts<=2147483 ? hearts*1000 : 0;
 }
}
public class Fixtures {
 public static void TestGift(bool wheel,string type,int amount,string icon,string label){
  foreach(bool enabled in new[]{false,true}){
   ThorProfile.LocalPlay=enabled;
   bool convert=enabled&&type=="Hearts";
   var CurrentGift2=new DailyGift{Type=type,Quantity=amount,Icon=icon,Name=label};
   var gift=new CalendarGift{GiftType=type,Quantity=amount,Icon=icon,Name=label};
   if(wheel){
DAILYCONVERT
   }else{
CALENDARCONVERT
   }
   int q=wheel?CurrentGift2.Quantity:gift.Quantity;
   string t=wheel?CurrentGift2.Type:gift.GiftType;
   if(t!=(convert?"Coins":type)||q!=(convert?amount*1000:amount)||
     (wheel?CurrentGift2.Icon:gift.Icon)!=(convert?"UI_Coin_Icon":icon)||
     (wheel?CurrentGift2.Name:gift.Name)!=(convert?"!!DAILY_GIFT_COINS":label))throw new Exception("conversion");
   if(convert){
    var p=PlayerInfoScript.instance=new PlayerInfoScript(); CardItem c; KeyRingItem k;
    if(!LocalGiftAward.TryGrant(p,t,q,0,null,out c,out k)||p.Coins!=amount*1000)throw new Exception("grant");
   }
  }
 }
 public static string Run(int[] weights){
  ThorProfile.LocalPlay=true;
  Wheel.Run(); Calendar.Run();
  var table=new DailyGiftWeightTable();int[] hits=new int[weights.Length];
  for(int i=0;i<weights.Length;i++)table.Add(i,weights[i]);
  for(Random.roll=0;Random.roll<table.totalWeight;Random.roll++)hits[table.Pick()]++;
  for(int i=0;i<weights.Length;i++)if(weights[i]!=hits[i])throw new Exception("distribution");
  return "13 wheel and 16 calendar cases passed. Exact roll distribution: "+table.totalWeight;
 }
}
'@
$model=(Get-Content DailyGift.cs,CalendarGift.cs,WheelState.cs,DailyGiftWeightPair.cs | Out-String) + (Get-Content DailyGiftWeightTable.cs -Raw).Substring((Get-Content DailyGiftWeightTable.cs -Raw).IndexOf('internal class'))
$spin=(Get-RewardSnippet $daily 'private CardItem localCard;' 'private void OnEnable()') + (Get-RewardSnippet $daily 'private void OnDisable()' 'private void Start()') + (Get-RewardSnippet $daily 'private void OnConfirm()' 'private void OnActivate()')
$monthly=(Get-RewardSnippet $calendar 'private enum GiftStage' 'private static void SetCoinPreview') + (Get-RewardSnippet $calendar 'private bool CommitLocalGift' 'private IEnumerator PresentLocalGift') + (Get-RewardSnippet $calendar 'private void ConfirmLocalCatchup' 'private void OnEnable()')
$code=$code.Replace('MODEL',$model).Replace('LOCALAWARD',$daily.Substring($daily.IndexOf('internal static class LocalGiftAward'))).Replace('DAILYCONVERT',(Get-RewardSnippet $data1 'int coins = LocalGiftAward' 'DailyGifts[numDailyGifts] =')).Replace('CALENDARCONVERT',(Get-RewardSnippet $data2 'int coins = LocalGiftAward' 'if (!GiftData.ContainsKey')).Replace('WHEELCODE',$spin).Replace('CALENDAR',$monthly)
$earnings=Get-Content QuestEarningManager.cs -Raw
$code=$code.Replace('WINCODE',(Get-RewardSnippet $earnings 'public int FirstClearCoins' 'public int earnedGem;'))
Add-Type -TypeDefinition $code
$dir='..\..\StreamingAssets\Blueprints'
$quests=Get-Content "$dir\db_Quest.json" -Raw | ConvertFrom-Json
$bonus=0
$rewarded=0
foreach($quest in $quests){
 $delta=[QuestEarnings]::Verify([int]$quest.StaminaAwarded)
 if($delta -gt 0){$rewarded++;$bonus+=$delta}
}
if([QuestEarnings]::Verify(-1) -ne 0 -or [QuestEarnings]::Verify([int]::MaxValue) -ne 0){throw 'Invalid bonus'}
if($bonus -ne 87000 -or $rewarded -ne 70){throw "Unexpected quest bonuses: $rewarded ($bonus coins)"}
foreach($site in 'MapControllerBase','DungeonScreenController','CWBattleEndRewardWinner','DungeonBattleResolver'){
 if((Get-Content "$site.cs" -Raw) -notmatch '!ThorProfile.LocalPlay && \w+\.StaminaAwarded'){throw "$site still grants or advertises stamina"}
}
"Checked $($quests.Count) quests, including $rewarded first-win bonuses worth $bonus coins. Replays and legacy awards preserved."
$wheel=Get-Content "$dir\db_DailyGift.json" -Raw|ConvertFrom-Json
$monthly=Get-Content "$dir\db_CalendarGift.json" -Raw|ConvertFrom-Json
$hearts=0
foreach($g in $wheel){[Fixtures]::TestGift($true,$g.Type,$g.Quantity,$g.Icon,$g.Name);if($g.Type -eq 'Hearts'){$hearts++}}
foreach($g in $monthly){[Fixtures]::TestGift($false,$g.Type,$g.Quantity,$g.Icon,$g.Name);if($g.Type -eq 'Hearts'){$hearts++}}
if($hearts -ne 120){throw "Expected 120 replacements"}
"Checked $($wheel.Count+$monthly.Count) gift definitions in both profiles, including $hearts heart replacements"
[Fixtures]::Run([int[]]$wheel.Rarity)
