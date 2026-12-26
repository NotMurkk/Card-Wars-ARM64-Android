# Compile the production Candy Igloo and PlayerType against a small scene-free board.
$ErrorActionPreference = 'Stop'
$scripts = Join-Path $PSScriptRoot '../../../Assets/Scripts/Assembly-CSharp'
$player = Get-Content -LiteralPath (Join-Path $scripts 'PlayerType.cs') -Raw
$building = Get-Content -LiteralPath (Join-Path $scripts 'SwapATKDEFBuilding.cs') -Raw
$fixture = @'
public class CardForm {
    public int BaseATK, BaseDEF;
    public int DetermineCost(PlayerType owner) { return 2; }
}
public class CardItem {
    public CardForm Form = new CardForm();
    public int Level = 1;
    public int ATK { get { return Form.BaseATK * Level; } }
    public int DEF { get { return Form.BaseDEF * Level; } }
}
public class Lane {
    public int Index;
    public CreatureScript Creature;
    public CreatureScript GetCreature() { return Creature; }
}
public class CardScript {
    public PlayerType Owner;
    public Lane CurrentLane;
    public CardItem Data = new CardItem();
    public struct Mod { public int ATK, DEF; }
    public static Mod[,] LaneMods = new Mod[2,4];
    public static int[] APMods = new int[2];
    public static void ResetMods() {
        Array.Clear(LaneMods, 0, LaneMods.Length);
        Array.Clear(APMods, 0, APMods.Length);
    }
    public static int ScoreBoard(PlayerType player) {
        int score = APMods[player];
        for (int i = 0; i < 4; i++) score += 2 * LaneMods[player,i].ATK + LaneMods[player,i].DEF;
        return score;
    }
    public static int EvaluateLanePlacement(PlayerType player, Lane lane, CardItem item) { return 0; }
    public virtual void OnCardEnterPlay(CardScript script) {}
    public virtual void OnCardLeftPlay(CardScript script) {}
}
public class BuildingScript : CardScript {
    protected bool trigger = true;
    public int Triggers;
    public void StopTriggerEffects() { trigger = false; }
    public void ResumeTriggerEffects() { trigger = true; }
    protected void TriggerEffects() { if (trigger) Triggers++; }
}
public class CreatureScript : CardScript {
    public int Damage, ATKMod, DEFMod;
    public float ATKFactor = 1f, DEFFactor = 1f;
    public int ATK { get {
        int value = (int)((Data.ATK + ATKMod) * ATKFactor);
        if (value < 0) { ATKMod = -Data.ATK; return 0; }
        return value;
    } }
    public int DEF { get { return (int)((Data.DEF + DEFMod) * DEFFactor); } }
}
public static class Tests {
    static void Require(bool ok, string reason) {
        if (!ok) throw new Exception("Candy Igloo: " + reason);
    }
    static CreatureScript Put(PlayerType owner, Lane lane, int attack, int defense, int level) {
        var c = new CreatureScript { Owner = owner, CurrentLane = lane, Damage = 1 };
        c.Data.Form.BaseATK = attack; c.Data.Form.BaseDEF = defense;
        c.Data.Level = level;
        lane.Creature = c;
        return c;
    }
    static void Check(PlayerType owner, bool buildingFirst, int attack, int defense, int level, bool status) {
        var lane = new Lane { Index = 2 };
        var next = new Lane { Index = 3 };
        var other = Put(owner, next, 2, 32, 1);
        var building = new SwapATKDEFBuilding { Owner = owner, CurrentLane = lane };
        if (buildingFirst) building.OnCardEnterPlay(building);
        var c = Put(owner, lane, attack, defense, level);
        if (status) { c.ATKMod = 2; c.DEFMod = -1; c.ATKFactor = 1.5f; c.DEFFactor = .5f; }
        int a = c.ATK, d = c.DEF, am = c.ATKMod, dm = c.DEFMod;
        float af = c.ATKFactor, df = c.DEFFactor;
        CardScript.LaneMods[!owner,0].ATK = 99;
        int score = SwapATKDEFBuilding.EvaluateLanePlacement(owner, lane, building.Data);
        Require(score == d - a - 2 && CardScript.LaneMods[owner,2].ATK == d - a &&
            CardScript.LaneMods[owner,2].DEF == a - d && CardScript.LaneMods[!owner,0].ATK == 0 &&
            CardScript.LaneMods[owner,3].ATK == 0, "AI must score only the candidate lane and cost");
        Require(SwapATKDEFBuilding.EvaluateLanePlacement(owner, new Lane(), building.Data) == -2, "empty lane score");
        Require(c.ATKMod == am && c.DEFMod == dm && c.ATK == a && c.DEF == d, "AI altered creature");
        for (int i = 0; i < 10; i++) {
            building.OnCardEnterPlay(buildingFirst ? (CardScript)c : building);
            building.OnCardEnterPlay(c);
            building.OnCardEnterPlay(other);
            building.OnCardLeftPlay(other);
            Require(c.ATK == d && c.DEF == a && c.Damage == 1 && building.Triggers == i + 1, "swap or duplicate trigger");
            building.OnCardLeftPlay(building);
            building.OnCardLeftPlay(building);
            Require(c.ATKMod == am && c.DEFMod == dm && c.ATKFactor == af && c.DEFFactor == df &&
                c.ATK == a && c.DEF == d && c.Damage == 1, "removal drift");
        }
        building.OnCardEnterPlay(building);
        c.ATKMod += 3; c.DEFMod += 5; c.DEFFactor *= .5f;
        int activeAttack = c.ATKMod, activeDefense = c.DEFMod;
        float activeAF = c.ATKFactor, activeDF = c.DEFFactor;
        for (int i = 0; i < 20; i++) {
            // Some spell evaluations suppress both callbacks, others only the re-entry.
            if (i % 2 == 0) building.StopTriggerEffects();
            building.OnCardLeftPlay(building);
            Require(c.ATKMod == am + 3 && c.DEFMod == dm + 5 && c.ATKFactor == af &&
                c.DEFFactor == df * .5f, "other buffs removed or moved to wrong stat");
            building.StopTriggerEffects();
            building.OnCardEnterPlay(building);
            building.ResumeTriggerEffects();
            Require(c.ATKMod == activeAttack && c.DEFMod == activeDefense && c.ATKFactor == activeAF &&
                c.DEFFactor == activeDF && building.Triggers == 11, "AI removal/re-entry changed live stats");
        }
        c.ATKMod -= 3; c.DEFMod -= 5; c.DEFFactor *= 2f;
        building.OnCardLeftPlay(c);
        Require(c.ATKMod == am && c.DEFMod == dm && c.ATKFactor == af && c.DEFFactor == df, "temporary buff expiry");
        var replacement = Put(owner, lane, 3, 10, 1);
        building.OnCardEnterPlay(replacement);
        building.OnCardLeftPlay(c);
        Require(replacement.ATK == 10 && replacement.DEF == 3, "replacement creature");
        building.OnCardLeftPlay(building);
        building.CurrentLane = next;
        building.OnCardEnterPlay(building);
        Require(replacement.ATK == 3 && replacement.DEF == 10 && other.ATK == 32 && other.DEF == 2, "move to adjacent lane");
        building.OnCardLeftPlay(building);
        Require(other.ATK == 2 && other.DEF == 32 && other.Damage == 1, "neighbor drift");
        building.StopTriggerEffects();
        other.ATKMod += 4;
        other.DEFFactor *= .5f;
        building.OnCardEnterPlay(building);
        Require(other.ATK == 16 && other.DEF == 6, "new status while detached was overwritten");
        building.OnCardLeftPlay(building);
        Require(other.ATK == 6 && other.DEF == 16, "new status while detached did not survive removal");
        other.ATKMod = -5;
        SwapATKDEFBuilding.EvaluateLanePlacement(owner, next, building.Data);
        Require(other.ATKMod == -5, "AI clamped live attack");
    }
    public static void Run() {
        foreach (var side in new[] { PlayerType.User, PlayerType.Opponent })
            foreach (var first in new[] { true, false }) {
                Check(side, first, 3, 10, 1, false);
                Check(side, first, 9, 4, 2, true);
                Check(side, first, 7, 7, 1, false);
                Check(side, first, 3, 11, 3, true);
            }
    }
}
'@
Add-Type -TypeDefinition "using System;`nnamespace ThorSwapChecks {`n$player`n$building`n$fixture`n}"
[ThorSwapChecks.Tests]::Run()
Write-Output 'Candy Igloo passed 16 cases, 160 placement cycles and 320 AI removal probes.'
