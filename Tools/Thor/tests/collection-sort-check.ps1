param([Parameter(Mandatory)][string]$Scripts)
$ErrorActionPreference='Stop'
function SourceText([string]$name) { return Get-Content (Join-Path $Scripts ($name+'.cs')) -Raw }
$types=SourceText 'SortType'
$sort=SourceText 'CWDeckSortButton'
$deck=SourceText 'CWDeckDeckSort'
$manager=SourceText 'PlayerDeckManager'
$panel=SourceText 'PanelManagerDeck'
$comparer=$manager.Substring($manager.IndexOf('public static SortType GetPrimarySort()'),$manager.IndexOf('public List<CardItem> GetSortedInventory()')-$manager.IndexOf('public static SortType GetPrimarySort()'))
if(!$panel.Contains('SortType primarySort = keepDescription ? SortType.NONE : PlayerDeckManager.GetPrimarySort();')){ throw 'Sort overlay gate missing' }
if(!$panel.Contains('NGUITools.SetActive(go, true);') -or !$panel.Contains('NGUITools.SetActive(gameObject, false);')){ throw 'Pooled label reset missing' }
$src=@"
using System;
using UnityEngine;
$types
$($sort.Substring($sort.IndexOf('public class')))
$($deck.Substring($deck.IndexOf('public class')))
namespace UnityEngine {
 public class MonoBehaviour {public string name;public Transform transform=new Transform(); public bool GetComponentInParent<T>(){return true;}}
 public class GameObject {public void BroadcastMessage(string n,object msg,SendMessageOptions flags){}}
 public class Transform {public Transform Find(string key){return this;} public T GetComponent<T>() where T:new(){return new T();} public static implicit operator bool(Transform t){return t!=null;}}
 public class UILabel {public string text; public static implicit operator bool(UILabel o){return o!=null;}}
 public enum SendMessageOptions {DontRequireReceiver}
}
public class DeckManagerNavigation {}
public enum CardType {Creature,Building,Spell,Dweeb,None}
public class CWDeckDeckCards { public void Sort(CardType type){} }
public static class ThorProfile {public static bool LocalPlay;}
public enum LanguageCode {EN}
public static class KFFLocalization {public static LanguageCode ReturnLang(){return LanguageCode.EN;}public static string Get(string key){return key;}}
public class CardItem {
 public int ATK,DEF,Type,Faction,Rarity,Cost;
 public string Name;
 public CardItem Form {get{return this;}}
}
public class PlayerDeckManager {
 private static SortType primarySort,secondarySort;
 $comparer
 public static string Check(){
    int n=0;
    var x=new CardItem{ATK=10,DEF=8,Type=2,Faction=1,Rarity=4,Cost=1,Name="Abc"};
    var y=new CardItem{ATK=8,DEF=12,Type=0,Faction=2,Rarity=1,Cost=4,Name="Zyx"};
    int[] expected={0,-1,1,1,-1,-1,-1,1};
    foreach(bool offline in new[]{false,true}){
        ThorProfile.LocalPlay=offline;
        foreach(SortType mode in Enum.GetValues(typeof(SortType))){
            var button=new CWDeckSortButton{StaticSort=true,name="SortButton_"+mode,currentSort=mode};
            button.OnEnable();button.OnClick();
            SortType target=(mode==SortType.NONE && offline)?SortType.MP:mode;
            if(primarySort!=target || Math.Sign(PDMCompare(x,y))!=expected[(int)target])throw new Exception("Sort "+mode);
            if(target!=SortType.NONE && String.IsNullOrEmpty(CWDeckSortButton.SortTitle(target)))throw new Exception("Missing title");
            n++;
            if(mode==SortType.NONE)continue;
            new CWDeckDeckSort{currentSort=(CWDeckDeckSort.ButtonEnum)mode}.OnClick();
            if(primarySort!=mode || Math.Sign(PDMCompare(x,y))!=expected[(int)mode])throw new Exception("Deck sort "+mode);
            n++;
        }
    }
    return n+" sort cases passed, including inverse rarity and magic costs in legacy and offline modes.";
 }
}
"@
Add-Type -TypeDefinition $src
[PlayerDeckManager]::Check()
