# Card Wars on AYN Thor

Open **Card Wars Thor**. The Android package `io.notmurkk.cardwars.thor` has its own local save and leaves the standard app separate. There is no sign-in, cloud save, online multiplayer or real-money checkout. Update in place with the same signing key. Uninstalling the game can remove your local save.

## Using both displays

| Situation | Upper display | Lower display and controls |
| --- | --- | --- |
| Start and main table | The world and characters | Tap or press A to start. The original menu buttons open Cards, Chests, Store, Extras, Options and Battle. |
| Map | Map, encounters and player marker | Preview an encounter, choose deck and leader, inspect known reward cards and confirm Play. L/R step through unlocked encounters. Touch a marker directly or use the D-pad. |
| Deck and collection | Card grid or deck | Inspect the selected card, sort by different attributes, edit and confirm. Shoulders change pages. |
| Store | The table, or a preview with price and resulting balance | Pick an offer and confirm. Trade coins for gems locally. A price preview does not spend currency. |
| Starting a battle | The four lanes | Choose each landscape and its slot with A or touch. Swipe the first-player spinner or press A, then continue. |
| During a turn | Both players, board, lane highlights and combat | The seven hand slots hold cards or dotted placeholders. The tray has magic, lane targets, available FLOOP actions and Battle. |
| Attack and defense | The action | When the original timing wheel appears, press A or tap below to stop it. The Battle Wheel setting must be on. |

The left stick or D-pad moves focus. A selects a card and A again confirms its lane. B backs out. L/R cycle the hand. X inspects a selected card or focuses an available FLOOP. Y opens hero information, and Start pauses. The right stick is mapped for map panning. These are the intended Android gamepad bindings. Hardware profiles may change how the sticks and face labels map.

Touch a card and then either a lane below or its place on the board above. You can also drag a card to a lower target. Tap the selected card again to inspect it. The game keeps its original lane, faction, leader and tutorial restrictions. When there is nothing to press, the lower display returns to the wood table. If the second display disconnects the original upper-screen interface can take over.

## Rewards and collection

- Battles cost zero hearts. The counter stays **5/5 Full**, including after upgrades. Hero and creature health still determine combat. A former heart is worth 1,000 coins on the calendar, daily wheel and first-win quest rewards. Replays do not repay the first-win bonus.
- The purple number is magic to play the card. The gold stars indicate rarity. FLOOP has its own cost. For example, Fruit Cake costs one magic and has five stars.
- The ordinary coin chest awards a card you currently lack while any are missing. Relative weights are recalculated over the missing cards. If you sell or craft away the last copy, it becomes eligible again. Once all 416 are in the box, regular weighted repeats resume. Variants have separate IDs. Leaders unlock separately. A full box must have room before checkout.
- The set in this checkout contains 341 creatures, 48 spells, 27 buildings and 72 leaders. It uses the fork's artwork and scripts. No separate Kingdom card set is included.
- All 27 premium events from the final full calendar recur annually on the device clock. The newer event wins a January overlap and the previous one resumes if it is still active. Christmas is active through December 25. Each holiday chest includes all 17 matching seasonal cards. The three unlisted Halloween cards have weight 100, the eight additional Christmas cards have weight 50. These are relative draw weights. Other event, key and wheel columns keep their existing amounts.

Use the exporter from the checkout root. Dates use the computer’s local time zone. For a specific box, supply `--owned my-cards.txt` with one internal card ID per line and repeat it for additional copies. An omitted list represents an empty collection.

```powershell
python -B Tools/Thor/card-index.py cards.csv --at 2026-12-25 --calendar events.csv
pwsh -NoProfile -File Tools/Thor/tests/Test-Thor.ps1
```

## Building and checking the app

Use Unity 2022.3.62f3 with Android Build Support, SDK, NDK and OpenJDK. Select Android and **Tools → Thor → Build Android ARM64**. The default destination is `Build/CardWars-Thor.apk`. Set `THOR_APK` to choose another destination or `THOR_REBUILD_PLAYER_DATA=1` for a clean player-data build after changes to the scene processor. Use the same signing key when updating an installation.

**Tools → Thor → Validate card bindings** instantiates the card and leader scripts, evaluates costs and checks legal placement in an empty test match. The host suite exercises weighted draws, first wins, repeat settlement, seasonal card effects, layouts, controller navigation and calendar boundaries. These tests cover specific cases. They do not prove every card interaction in every deck.

**Tools → Thor → Build isolated device test** uses a separate QA app. The optional Editor methods `BuildWalletTest` and `BuildCollectionTest` seed only the disposable QA save. `BuildTutorialTest` uses another package for first-run checks. The player build excludes the test code.

The included Android panel library can be rebuilt using the JDK and SDK supplied by Unity.

```powershell
$android = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Data\PlaybackEngines\AndroidPlayer'
python Tools/Thor/rebuild-panel.py --javac "$android\OpenJDK\bin\javac.exe" --android-jar "$android\SDK\platforms\android-34\android.jar"
```
