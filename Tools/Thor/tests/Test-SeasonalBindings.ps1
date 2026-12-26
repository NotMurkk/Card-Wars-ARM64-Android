# Run with pwsh. The production classes below run in memory against a scene-free
# board and the shipped JSON, without opening a player profile or rolling a chest.
$ErrorActionPreference = 'Stop'
$assets = Join-Path $PSScriptRoot '../../../Assets'
$scripts = Join-Path $assets 'Scripts/Assembly-CSharp'
function Read-SeasonTable([string]$name) {
    Get-Content -LiteralPath (Join-Path $assets "StreamingAssets/Blueprints/db_$name.json") -Raw | ConvertFrom-Json
}
function Read-SeasonSource([string]$name) {
    Get-Content -LiteralPath (Join-Path $scripts "$name.cs") -Raw
}
function Get-SeasonSlice([string]$body, [string]$start, [string]$end) {
    $i = $body.IndexOf($start, [StringComparison]::Ordinal)
    if ($i -lt 0) { throw "Missing production section $start" }
    $j = $body.IndexOf($end, $i, [StringComparison]::Ordinal)
    if ($j -lt 0) { throw "Missing boundary $end" }
    $body.Substring($i, $j - $i)
}
$production = foreach ($name in @('PlayerType','CardType','AbilityType','Quality','Faction','LandscapeType',
    'CardForm','CreatureCard','SpellCard','BuildingCard','CardItem','LeaderForm','LeaderScript','ATKBonusFactionCreaturesLeader')) {
    (Read-SeasonSource $name) -replace '(?m)^using [\w.]+;',''
}
$leader = Read-SeasonSource 'LeaderItem'
$gacha = Read-SeasonSource 'GachaManager'
$fixture = @'
using System;
using System.Collections.Generic;
using System.Reflection;
namespace ThorSeason {
PRODUCTION
public class LeaderItem {
    public LeaderForm Form;
    // Include the actual reflection and invocation path, excluding unrelated rank/XP code.
    LEADER_METHODS
public class Lane {
    public int Index;
    public CreatureScript Creature;
    public bool HasCreature() { return Creature != null; }
    public CreatureScript GetCreature() { return Creature; }
}
public class CardScript {
    public PlayerType Owner;
    public Lane CurrentLane;
    public CardItem Data;
    public GameState GameInstance;
    public struct Mod { public int ATK; }
    public static Mod[,] LaneMods = new Mod[2,4];
    public static void ResetMods() { Array.Clear(LaneMods,0,LaneMods.Length); }
    public static int ScoreBoard(PlayerType p) {
        int total = 0;
        for (int i=0; i<4; ++i) total += LaneMods[p,i].ATK;
        return total;
    }
    public static bool CanPlay(PlayerType p, int lane, CardForm form) { return true; }
    public static int EvaluateLanePlacement(PlayerType p, Lane lane, CardItem item) { return 0; }
    public virtual bool DoResult(CardScript target) { throw new NotSupportedException(); }
}
public class SpellScript : CardScript {
    protected List<CardScript> TargetList = new List<CardScript>();
    public virtual void Cast() { throw new NotSupportedException(); }
    protected void DoEffect() { foreach (var target in TargetList) DoResult(target); }
}
public class CreatureScript : CardScript { public int ATKMod; }
public class GameState {
    public static GameState Instance;
    public Lane[,] Lanes = new Lane[2,4];
    public LeaderItem[] Leaders = new LeaderItem[2];
    public int Cooldown;
    public LeaderItem GetLeader(PlayerType p) { return Leaders[p]; }
    public int GetLeaderCooldown(PlayerType p) { return Cooldown; }
    public int ScoreBoard() { return 0; }
    public List<Lane> GetLanes(PlayerType p) {
        return new List<Lane> { Lanes[p,0], Lanes[p,1], Lanes[p,2], Lanes[p,3] };
    }
    FACTION_COUNT
}
public static class CookieChecks {
    static void Require(bool valid, string reason) {
        if (!valid) throw new Exception("Super Princess Cookie: " + reason);
    }
    public static void Run(string script, string faction, int boost, int cooldown) {
        Require(script=="ATKBonusFactionCreaturesLeader" && faction=="Swamp" && boost==8 && cooldown==3,
            "wrong script, faction, strength or cooldown");
        foreach (var owner in new[] {PlayerType.User,PlayerType.Opponent})
        foreach (int mask in new[] {0, 1, 5, 8}) {
            var state = GameState.Instance = new GameState();
            var form = new LeaderForm { ScriptName = typeof(CookieChecks).Namespace + "." + script,
                forFaction = (Faction)Enum.Parse(typeof(Faction),faction), BaseVal1 = boost, Cooldown = cooldown };
            var leader = state.Leaders[owner] = new LeaderItem(form);
            int count = 0;
            for (int p=0; p<2; ++p)
            for (int i=0; i<4; ++i) {
                var lane = state.Lanes[p,i] = new Lane { Index=i };
                if (i==1 || (p==(int)owner && mask==1 && i!=0)) continue;
                bool swamp = p!=(int)owner || (mask & (1<<i))!=0;
                if (p==(int)owner && swamp) ++count;
                lane.Creature = new CreatureScript { Owner=p, CurrentLane=lane, ATKMod=2,
                    Data=new CardItem(new CreatureCard { Faction=swamp ? Faction.Swamp : Faction.Cotton }) };
            }
            state.Cooldown = cooldown;
            Require(!leader.CanPlay(owner), "cooldown bypass");
            state.Cooldown = 0;
            Require(leader.CanPlay(owner)==(count!=0), "wrong activation or enemy-only Swamp");
            CardScript.LaneMods[!owner,2].ATK = 100;
            Require(leader.EvaluateLeaderAbility(owner)==8*count, "AI bonus");
            var ability = leader.InstanceScript() as ATKBonusFactionCreaturesLeader;
            Require(ability!=null, "fallback leader script");
            ability.Owner = owner;
            ability.Leader = leader;
            if (count>0) ability.Cast();
            for (int p=0; p<2; ++p)
            for (int i=0; i<4; ++i) {
                var c = state.Lanes[p,i].Creature;
                int delta = p==(int)owner && (mask & (1<<i))!=0 ? 8 : 0;
                Require(CardScript.LaneMods[p,i].ATK==delta, "AI targeted wrong slot");
                Require(c==null || c.ATKMod==2+delta, "cast changed wrong creature or overwrote prior buff");
            }
        }
    }
}
public class CardDataManager {
    public static CardDataManager Instance = new CardDataManager();
    public List<CardForm> cards = new List<CardForm>();
    public List<CardForm> GetCards() { return cards; }
}
public static class ThorProfile { public static bool LocalPlay = true; }
public class LeaderManager {
    public static LeaderManager Instance = new LeaderManager();
    public bool AlreadyOwned(string id) { return false; }
}
public static class SQUtils {
    public static bool StartsWith(string value, string prefix) { return value.StartsWith(prefix, StringComparison.Ordinal); }
}
namespace UnityEngine { public static class Random {
    public static int Range(int lo, int hi) { throw new NotSupportedException("Use exact weights instead of sampling"); }
}}
public class Pools {
    WEIGHT_TABLE
    private class GachaScheme { public List<string> columns = new List<string>(); }
    private Dictionary<string,Dictionary<string,int>> weightDict = new Dictionary<string,Dictionary<string,int>>();
    private GachaWeightTable currNormalWeights, currPremiumWeights;
    private GachaScheme scheme = new GachaScheme();
    private GachaScheme GetCurrentScheme(bool premium) { return scheme; }
    RECALCULATE
    public void Add(string id, int normal, int halloween, int holiday) {
        weightDict.Add(id,new Dictionary<string,int> {
            {"NormalChestWeight",normal},{"HalloweenCarnival",halloween},{"HolidayCarnival",holiday}
        });
    }
    public Dictionary<string,int> Weights(string column, bool premium) {
        scheme.columns.Clear();
        scheme.columns.Add(column);
        RecalculateWeights(premium);
        var result = new Dictionary<string,int>();
        int last = 0;
        foreach (var entry in (premium ? currPremiumWeights : currNormalWeights).weights) {
            result.Add(entry.name,entry.weight-last);
            last = entry.weight;
        }
        return result;
    }
}
}
'@
$fixture = $fixture.Replace('PRODUCTION', ($production -join [Environment]::NewLine))
$fixture = $fixture.Replace('LEADER_METHODS', $leader.Substring($leader.IndexOf('public LeaderItem(LeaderForm frm)')))
$fixture = $fixture.Replace('FACTION_COUNT', (Get-SeasonSlice (Read-SeasonSource 'GameState') 'public int CreatureFactionCount(PlayerType player, Faction faction)' 'public int CreatureCount(PlayerType player)'))
$fixture = $fixture.Replace('WEIGHT_TABLE', (Get-SeasonSlice $gacha 'private class GachaWeightPair' 'private class GachaScheme'))
$fixture = $fixture.Replace('RECALCULATE', (Get-SeasonSlice $gacha 'private void RecalculateWeights(bool' 'private void RecalculateWeightsForParty'))
Add-Type -TypeDefinition $fixture

$cookie = @(Read-SeasonTable 'Leaders' | Where-Object ID -CEQ 'Leader_SuperPrincessCookie')
if ($cookie.Count -ne 1) { throw 'Expected one Super Princess Cookie row' }
$row = $cookie[0]
[ThorSeason.CookieChecks]::Run($row.ScriptName, $row.forFaction, [int]$row.Val1, [int]$row.Cooldown)
Write-Output 'Super Princess Cookie passed 8 board cases for both players, including cooldown, targeting, cast and AI.'

# The original event pools are a subset of the local collection. A dash
# identifies cards that have no authored row and depend on the local coin pool.
$bindings = @'
Creature_HW_BlackCat LowerDEFTarget 50
Creature_HW_DjiniGhost ShuffleHand 100
Creature_HW_GhostBull DamageOpponentHealSelf 50
Creature_HW_GhostlyTree DamageOpponentDiscardPile 100
Creature_HW_GhostSludger ATKBonus 100
Creature_HW_GiantMummyHand SelfAndAdjacentDEFBonus 100
Creature_HW_LtMushroom DamageTargetHealSelf 100
Creature_HW_MadameSeota DrawCards 50
Creature_HW_PolterClops DrawCardsTake 100
Creature_HW_TreeOfUgliness AdjacentATKBonus 50
Creature_HW_UniKnight AdjacentDEFBonus 50
Creature_HW_WizardOfPoo DamageAll 50
Creature_WeakVampBaldMan DamageAndDiscard -
Creature_WeakVampCorn DamageAndDiscard -
Creature_WeakVampMarshmallow DamageAndDiscard -
Building_HauntedWindmill ActionOnFloop 100
Building_GhostCastle ATKDEFBonusBuilding 50
Creature_XMAS_PeaSoupBarfer DrainAdjacentDEFAddATKBonus 50
Creature_XMAS_Paladim DamageOpponentAndSelf 50
Creature_XMAS_RainbowGnome DrainOpponentATKLowerSelfDEF 50
Creature_XMAS_BlueSlimey HealAdjacentDEFAndDiscard 50
Creature_XMAS_WallOfChocolate DamageOneHealAll 50
Creature_XMAS_CowPurple DamageAllDamageOne 50
Creature_XMAS_SnowBall ATKBonusFloopCount 50
Creature_XMAS_ChadBear ATKBonus -
Creature_XMAS_SnowMan ATKBonus -
Creature_XMAS_SnowCorn ATKBonusAdjacentEmpty -
Creature_XMAS_SnowCotton HealAdjacent -
Creature_XMAS_SnowPlain ReturnOppnentToHand -
Creature_XMAS_SnowSwamp DamageOpponentCards -
Creature_XMAS_SnowSand SelfAndAdjacentDEFBonus -
Spell_XMAS_MagicHotDogPie DrainOpponentHealth 50
Building_XMAS_CandyIgloo SwapATKDEFBuilding 50
Building_XMAS_FruitCake DEFBonusBuilding -
'@
$cards = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
foreach ($table in @('Creatures','Buildings','Spells')) {
    foreach ($card in (Read-SeasonTable $table)) {
        $cards.Add($card.ID,$card)
        $form = switch ($table) {
            'Creatures' { [ThorSeason.CreatureCard]::new() }
            'Buildings' { [ThorSeason.BuildingCard]::new() }
            'Spells' { [ThorSeason.SpellCard]::new() }
        }
        $form.ID = $card.ID
        $form.Quality = $card.Quality
        [ThorSeason.CardDataManager]::Instance.cards.Add($form)
    }
}
$season = @([ThorSeason.CardDataManager]::Instance.cards | Where-Object { $_.Quality.ToString() -cin 'Halloween','Christmas' })
if ($season.Count -ne 34) { throw "Expected 34 seasonal cards, found $($season.Count)" }
$weights = [Collections.Generic.Dictionary[string,object]]::new([StringComparer]::Ordinal)
$pools = [ThorSeason.Pools]::new()
foreach ($w in (Read-SeasonTable 'GachaWeights')) {
    $weights.Add($w.CardID,$w)
    $pools.Add($w.CardID,[int]$w.NormalChestWeight,[int]$w.HalloweenCarnival,[int]$w.HolidayCarnival)
}
$normal = $pools.Weights('NormalChestWeight',$false)
$halloween = $pools.Weights('HalloweenCarnival',$true)
$holiday = $pools.Weights('HolidayCarnival',$true)
$schedule = Read-SeasonTable 'GachaSchedule'
foreach ($party in @('party_halloween','party_holiday')) {
    $column = if ($party -eq 'party_halloween') { 'HalloweenCarnival' } else { 'HolidayCarnival' }
    $events = @($schedule | Where-Object Party -CEQ $party)
    if (!$events.Count -or @($events | Where-Object { $_.ChestType -cne 'Premium' -or $_.Weight1 -cne $column }).Count) {
        throw "Missing or incorrect seasonal scheme for $party"
    }
}
$atlases = foreach ($atlas in @('GUIAtlas_2','low_GUIAtlas_2')) {
    Get-Content -LiteralPath (Join-Path $assets "PrefabInstance/$atlas.prefab") -Raw
}
$checked = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($line in ($bindings.Trim() -split '\r?\n')) {
    $id,$script,$weight = $line -split ' '
    if (!$checked.Add($id) -or !$cards.ContainsKey($id)) { throw "Duplicate or missing seasonal card $id" }
    $quality = if ($id.Contains('_XMAS_')) { 'Christmas' } else { 'Halloween' }
    $card = $cards[$id]
    $form = $season | Where-Object ID -CEQ $id
    if (!$form -or $card.Quality -cne $quality -or $card.ScriptName -cne $script) { throw "Wrong quality or script for $id" }
    $base = $form.Type.ToString() + 'Script'
    if ((Read-SeasonSource $script) -cnotmatch "\bclass\s+$script\s*:\s*$base\b") { throw "Wrong script base for $id" }
    $frame = $form.GetCardQualityFrameSprite()
    $panel = $form.GetCardQualitySummonPanelSprite()
    if ($frame -cne "Frame_$quality" -or $panel -cne "SummonPanel$quality") { throw "Wrong frame or summon panel for $id" }
    foreach ($atlas in $atlases) {
        foreach ($sprite in @($frame,$panel)) {
            if ($atlas -cnotmatch "(?m)^  - name: $sprite\r?$") { throw "Missing atlas sprite $sprite for $id" }
        }
    }
    if (!$normal.ContainsKey($id) -or $normal[$id] -ne 1) { throw "Missing minimum normal chest weight for $id" }
    if ($weight -eq '-') {
        # New records affect just the matching premium event. Other drops
        # including keys, wheel, ordinary premium and normal remain intact.
        $column = if ($quality -eq 'Halloween') { 'HalloweenCarnival' } else { 'HolidayCarnival' }
        $target = if ($quality -eq 'Halloween') { 100 } else { 50 }
        $row = $weights[$id]
        if (!$row -or [int]$row.$column -ne $target) { throw "Missing $column weight for $id" }
        foreach ($field in $row.PSObject.Properties) {
            if ($field.Name -notin @('CardID','Quality',$column) -and [int]$field.Value -ne 0) { throw "Weight leak $id into $($field.Name)" }
        }
        if ($quality -eq 'Halloween') {
            if ($halloween[$id] -ne 100 -or $holiday.ContainsKey($id)) { throw "Halloween mismatch $id" }
        } elseif ($holiday[$id] -ne 50 -or $halloween.ContainsKey($id)) { throw "Christmas mismatch $id" }
    } elseif ($quality -eq 'Halloween') {
        if ($halloween[$id] -ne [int]$weight -or $holiday.ContainsKey($id) -or [int]$weights[$id].DailyGiftHalloween -ne [int]$weight) {
            throw "Incorrect Halloween carnival or gift weight for $id"
        }
    } elseif ($holiday[$id] -ne [int]$weight -or $halloween.ContainsKey($id) -or [int]$weights[$id].KeyChristmas -ne 30) {
        throw "Incorrect Christmas carnival or key weight for $id"
    }
}
if ($checked.Count -ne $season.Count) { throw 'Missing seasonal assertion' }
Write-Output '34/34 seasonal cards passed frame, summon panel, script and local coin weights. 17 Halloween and 17 Christmas event cards checked. All 11 additions are isolated to the matching carnival.'
