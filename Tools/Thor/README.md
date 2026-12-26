# Card Wars on AYN Thor

Use the **Card Wars Thor** icon. The separate app ID `io.notmurkk.cardwars.thor` keeps the standard app and its saves separate. This build selects the local guest profile. No username or password is required. The Thor build loads the bundled content, starts with a local guest save and avoids account and cloud-save requests. There is no online multiplayer in this profile.

## Playing on two screens

The same Unity scenes own the game on both displays. The Android presentation displays an additional render pass of the original NGUI widgets. Their materials, animations, and click handlers remain part of the scene. The upper display keeps the world, map, characters and combat. When there is no action on the lower display it shows the table.

- At the main table, tap the original menu buttons below. Use the top screen for scene elements like the map markers and characters.
- On the quest map, choose a marker above. Check the two heroes and their landscapes below. The reward cards, chest and Play button share the bottom row.
- The opening landscape drags and first-player spin still use the upper screen.
- In battle, tap a card and choose a lane below or touch a lane on the upper board. You can also use the stick, directional buttons or shoulder buttons to choose a card. A selects, A confirms the target, and B cancels. The active landscape rises in the center of the tray. Tap an already selected card for its original zoom view. A drag from a card to a lower landscape resolves when you lift your finger.
- When a creature description or hero ability appears, touch the panel below to dismiss it. Some tutorial messages also require tapping the upper display.
- When the original timing wheel appears, tap the lower screen or press A. Timing is scored by the same battle coroutine as a top-screen tap.
- A and B refer to Unity joystick buttons 0 and 1. The physical labels can vary by device profile. Upper-screen touch remains available for pause and hero portraits. Controller shortcuts for those actions use buttons 7 and 3 respectively, subject to the game's input gates. Physical controller behavior still needs testing on the handheld.

## Collection

Battles no longer deduct stamina hearts. The HUD stays at 5/5 Full while the saved stamina maximum and bonuses remain intact. Combat HP is unchanged. Halloween and Christmas themes and chest windows, calendar gifts, and seven dated quests recur on their original schedule. Normal quest prerequisites remain in place.

The normal coin chest preserves positive weights and gives each other playable card a weight of one. This covers the fork's creatures, spells and buildings year-round, including gold and holiday variants. The leader pool and premium chest schedules remain separate. Scripted tutorial reveals still use their original rewards. Chest prices are unchanged. No separate Kingdom database is included.

Run `python Tools/Thor/card-index.py index.csv` from the checkout to enumerate all integer rolls of the default coin chest and export the weights and chances. A roll is independent of previous pulls.

## Build

Use Unity 2022.3.62f3 with Android Build Support, SDK, NDK and OpenJDK. Switch to Android and run **Tools → Thor → Build Android ARM64**. The APK goes to `Build/CardWars-Thor.apk` unless the environment variable `THOR_APK` overrides it. Keep the same signing key for updates.

**Tools → Thor → Validate card bindings** instantiates the actual card and leader scripts, computes costs and calls play checks in a test match with empty lanes. This does not exercise all effects or combat combinations.

The Android library source is in `HandPanel.java`. Rebuild with Unity's own JDK before opening the project.

```powershell
$android = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Data\PlaybackEngines\AndroidPlayer'
python Tools/Thor/rebuild-panel.py --javac "$android\OpenJDK\bin\javac.exe" --android-jar "$android\SDK\platforms\android-34\android.jar"
```
