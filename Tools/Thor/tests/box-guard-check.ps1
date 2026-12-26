param([Parameter(Mandatory)][string]$Scripts)
$ErrorActionPreference='Stop'
$code="using System;`nusing System.Collections;`nusing System.Collections.Generic;`nusing UnityEngine;`n"
foreach($file in 'CardBoxIncreaseDialog.cs','CardBoxTier.cs','CardBoxManager.cs','GameCurrency.cs'){
 $code+=(Get-Content -Raw (Join-Path $Scripts $file)) -replace '(?m)^using [^;]+;',''
 $code+="`n"
}
$rows=Get-Content -Raw (Join-Path $Scripts '../../StreamingAssets/Blueprints/db_CardBox.json')|ConvertFrom-Json
$code+=@'
namespace UnityEngine {
 public class Object {public static implicit operator bool(Object o){return o!=null;}}
 public class GameObject:Object { public bool activeInHierarchy;public void SetActive(bool b){activeInHierarchy=b;} }
 public class MonoBehaviour:Object { public bool isActiveAndEnabled=true; }
 public static class Time { public static int frameCount; }
}
public interface ILoadable {}
public static class SQUtils{
 public static Dictionary<string,object>[] ReadJSONData(string p,bool silent){return data.ToArray();}
 public static List<Dictionary<string,object>> data=new List<Dictionary<string,object>>();
}
public static class LoadingManager{public static bool ShouldYield(){return false;}}
public static class TFUtils{public static int LoadInt(Dictionary<string,object> d,string key,int fallback){return (int)d[key];}}
public class UILabel:UnityEngine.Object{public string text;}
public class UIButtonTween:UnityEngine.Object {
 public GameObject tweenTarget=new GameObject();
 public int calls;
 public void SendMessage(string key){++calls;tweenTarget.SetActive(true);}
}
public static class KFFLocalization {public static string Get(string key){return key;}}
public class PlayerInfoScript:MonoBehaviour {
 public int Coins,Gems,MaxInventory,saves;
 public static PlayerInfoScript current;
 public static PlayerInfoScript GetInstance(){return current;}
 public void Save(){++saves;if(saves==1) TestBox.Send("OnClickGems");}
}
public class CWUpdatePlayerStats:MonoBehaviour {
 public bool holdUpdateFlag;
 public static CWUpdatePlayerStats GetInstance(){return null;}
}
public static class Singleton<T> where T:new() {public static T Instance=new T();}
public class AnalyticsManager {public int count; public void LogBoxSpacePurchase(){++count;}}
public static class TestBox {
 static CardBoxIncreaseDialog dialog;
 static int assertions;
 static PlayerInfoScript user;
 static GameObject popup;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);++assertions;}
 public static void Send(string action){
    typeof(CardBoxIncreaseDialog).GetMethod(action,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(dialog,null);
 }
 static void Open(int size,int coins=1000000,int gems=20){
    Time.frameCount++;
    user=PlayerInfoScript.current=new PlayerInfoScript{MaxInventory=size,Coins=coins,Gems=gems};
    Singleton<AnalyticsManager>.Instance.count=0;
    dialog=new CardBoxIncreaseDialog{PurchasePanel=new GameObject(),MaxReachedPanel=new GameObject(),PopupMessageLabel=new UILabel(),PoupShowButtonTween=new UIButtonTween(),CoinPriceLabel=new UILabel(),GemPriceLabel=new UILabel(),CurrentBoxSizeLabel=new UILabel()};
    popup=dialog.PoupShowButtonTween.tweenTarget;
    Send("OnEnable");
 }
 static void Dismiss(){
    ++Time.frameCount;
    Send("UpdateDialogInfo");
    Send("OnClickCoins");
    popup.SetActive(false);
    ++Time.frameCount;
 }
 static void AssertState(int cap,int coins,int gems,int saves,string why){
    Check(user.Coins==coins && user.Gems==gems && user.MaxInventory==cap && user.saves==saves && Singleton<AnalyticsManager>.Instance.count==saves,why);
 }
 public static int Run(int[] rows){
    for(int i=0;i<rows.Length;i+=4)SQUtils.data.Add(new Dictionary<string,object>{{"TierMax",rows[i]},{"CoinPrice",rows[i+1]},{"GemPrice",rows[i+2]},{"Gain",rows[i+3]}});
    var task=CardBoxManager.Instance.Load();while(task.MoveNext()){}
    Open(60);
    Send("OnClickCoins");Send("OnClickCoins");Send("OnClickGems");
    AssertState(65,999500,20,1,"one charge after mixed input and reentrant save");
    for(int i=0;i<80;i++){
        ++Time.frameCount;
        if(i==40)Send("UpdateDialogInfo");
        Send("OnClickCoins");Send("OnClickGems");
        AssertState(65,999500,20,1,"visible receipt");
    }
    Check(dialog.PoupShowButtonTween.calls==1,"one receipt");
    Dismiss();Send("OnClickGems");Dismiss();
    AssertState(70,999500,19,2,"explicit gem purchase after dismissal");
    Send("OnClickCoins");Dismiss();
    Check(dialog.CoinPriceLabel.text=="750","new price after tier transition");
    AssertState(75,999000,19,3,"correct old tier price");
    Send("OnClickCoins");Dismiss();
    AssertState(80,998250,19,4,"new tier price");
    foreach(int changed in new[]{65,75,500}){
        Open(60);user.MaxInventory=changed;
        Send("OnClickCoins");Send("OnClickGems");
        AssertState(changed,1000000,20,0,"changed quote not charged");
    }
    foreach(int cap in new[]{0,496,499,500,501,int.MaxValue}){
        Open(cap);Send("OnClickCoins");++Time.frameCount;Send("OnClickGems");
        Check(!dialog.PurchasePanel.activeInHierarchy && dialog.MaxReachedPanel.activeInHierarchy,"ceiling");
        AssertState(cap,1000000,20,0,"no invalid charge");
    }
    Open(495);Send("OnClickGems");Dismiss();Send("OnClickCoins");AssertState(500,1000000,19,1,"last expansion");
    Open(60,0,0);Send("OnClickGems");Send("OnClickCoins");
    Check(popup.activeInHierarchy && dialog.PopupMessageLabel.text==dialog.NotEnoughGemsStringID,"insufficient gems");
    Dismiss();Send("OnClickCoins");Check(dialog.PopupMessageLabel.text==dialog.NotEnoughCoinsStringID,"insufficient coins");AssertState(60,0,0,0,"no charge");
    Open(60);dialog.isActiveAndEnabled=false;Send("OnClickCoins");dialog.isActiveAndEnabled=true;dialog.PurchasePanel.SetActive(false);++Time.frameCount;Send("OnClickGems");
    AssertState(60,1000000,20,0,"disabled controls");
    Open(60);dialog.PoupShowButtonTween=null;
    Send("OnClickCoins");Send("OnClickGems");AssertState(65,999500,20,1,"same frame without tween");
    ++Time.frameCount;Send("OnClickGems");AssertState(70,999500,19,2,"no lock without tween");
    for(int i=0;i<rows.Length-4;i+=4){
        Open(rows[i]);Send("OnClickCoins");Dismiss();
        AssertState(rows[i]+rows[i+3],1000000-rows[i+1],20,1,"database coin tier");
        Open(rows[i]);Send("OnClickGems");Dismiss();
        AssertState(rows[i]+rows[i+3],1000000,20-rows[i+2],1,"database gem tier");
    }
    return assertions;
 }
}
'@
Add-Type -TypeDefinition $code
$values=[int[]]($rows|ForEach-Object {$_.TierMax;$_.CoinPrice;$_.GemPrice;$_.Gain})
[TestBox]::Run($values)
