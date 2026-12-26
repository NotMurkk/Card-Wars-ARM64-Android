# Exercise the production spell while keeping leader health, UI and quest events off the live scene.
$ErrorActionPreference = 'Stop'
$scripts = Join-Path $PSScriptRoot '../../../Assets/Scripts/Assembly-CSharp'
$code = @'
public class Lane { }
public class CardForm { public int BaseVal1, BaseVal2; }
public class CardItem {
    public CardForm Form;
    public int Level;
    public int Val1 => Level * Form.BaseVal1;
    public int Val2 => Level * Form.BaseVal2;
}
public class GameState {
    public static GameState Instance;
    public int[] Health = new int[2];
    public int GetHealth(PlayerType player) => Health[player];
    public int GetMaxHealth(PlayerType player) => 30;
    public void DealDamage(PlayerType player, int damage) {
        Health[player] = Math.Max(0, Math.Min(GetMaxHealth(player), Health[player] - damage));
    }
}
public class CWFloopActionManager {
    public static CWFloopActionManager GetInstance() => throw new NotSupportedException();
    public void DoEffect(CardScript spell, PlayerType owner) => throw new NotSupportedException();
}
public class CardScript {
    public PlayerType Owner;
    public CardItem Data;
    public GameState GameInstance;
    public static int[] HealthMods = new int[2];
    public static int PreviousLaneBonus;
    public static void ResetMods() { PreviousLaneBonus = 0; Array.Clear(HealthMods, 0, 2); }
    public static int ScoreBoard(PlayerType player) => PreviousLaneBonus + HealthMods[player] - HealthMods[!player];
    public static bool CanPlay(PlayerType player, int lane, CardForm card) => true;
    public static int EvaluateLanePlacement(PlayerType player, Lane lane, CardItem item) => 0;
    public virtual bool DoResult(CardScript target) => false;
}
public class SpellScript : CardScript { public virtual void Cast() { } }
public static class DrainChecks {
    static void Check(PlayerType owner, int hit, int heal, int level, int current, int enemy) {
        var state = GameState.Instance = new GameState();
        state.Health[owner] = current;
        state.Health[!owner] = enemy;
        var data = new CardItem { Form = new CardForm { BaseVal1 = hit, BaseVal2 = heal }, Level = level };
        var spell = new DrainOpponentHealth { Owner = owner, GameInstance = state, Data = data };
        int gained = Math.Min(30 - current, heal * level);
        int lost = Math.Min(enemy, hit * level);
        CardScript.PreviousLaneBonus = 100;
        int score = DrainOpponentHealth.EvaluateLanePlacement(owner, null, data);
        if (!spell.DoResult(null) || state.Health[owner] != current + gained || state.Health[!owner] != enemy - lost)
            throw new Exception("Incorrect damage or healing with " + hit + "/" + heal + " at level " + level);
        if (score != gained + lost || CardScript.HealthMods[owner] != gained || CardScript.HealthMods[!owner] != -lost)
            throw new Exception("Predicted leader health differs from the effect, or a prior move affected its score");
    }
    public static void Run() {
        foreach (var side in new[] {PlayerType.User, PlayerType.Opponent}) {
            Check(side, 3, 7, 2, 10, 20); // Unequal fields expose an otherwise invisible copy error.
            Check(side, 5, 5, 1, 10, 20);
            Check(side, 10, 10, 1, 10, 20);
            Check(side, 8, 4, 1, 28, 2);
            Check(side, 3, 5, 1, 30, 20);
        }
    }
}
'@
$player = Get-Content (Join-Path $scripts 'PlayerType.cs') -Raw
$spell = Get-Content (Join-Path $scripts 'DrainOpponentHealth.cs') -Raw
Add-Type -TypeDefinition ($spell + [Environment]::NewLine + $player + [Environment]::NewLine + $code)
[DrainChecks]::Run()
Write-Output "Leader drain checks passed for both players, production values, unequal fields, level scaling and caps."
