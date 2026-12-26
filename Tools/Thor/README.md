# Android on AYN Thor

Use Unity 2022.3.62f3 with Android Build Support, SDK, NDK and OpenJDK. Open **Tools → Thor → Validate card bindings** to verify that each card resolves to a concrete effect class with a compatible play and cost method. This catches missing classes and broken bindings. It does not play through all effect combinations.

Switch to Android and choose **Tools → Thor → Build Android ARM64**. The build command writes `Build/CardWars-Thor.apk` unless the environment variable `THOR_APK` specifies a different output path. It uses a separate package, `io.notmurkk.cardwars.thor`, and leaves the standard game’s local data alone. Keep the same signing key when updating this package.

## Playing

The top screen runs the original game. The lower screen shows a live touch surface for the same game, including menus, card placement and timing actions. It forwards a single contact at a time. On Android firmware that does not advertise a 1080 × 1240 presentation display, only the regular upper screen is used.

- Tap or drag directly on the lower board. The lower image refreshes at up to 25 fps, so the top screen is the better reference for close timing.
- In battle, tap a hand entry for details. Drag from an entry onto the lower board to start the same gesture from the matching card on the upper screen.
- Move the cursor with the stick. Use the first face button to press or hold, the second to cancel a drag, and the shoulder buttons to move between cards. Physical labels can differ with the Thor’s controller profile.
- The original upper touch controls remain available. Avoid using both screens simultaneously for one drag.

## Maintenance

The primary Unity instance owns the game state. The Android library samples only this activity’s surface and keeps frames in memory. It does not request screen-recording, accessibility or overlay permissions. The plugin closes when paused and rediscovers the lower panel after resume. The game’s own server configuration is independent of this panel.

The library source is in `HandPanel.java`. To regenerate the AAR before opening Unity, use Python 3.9 or later and run the following from the checkout root.

```powershell
$android = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f3\Editor\Data\PlaybackEngines\AndroidPlayer'
python Tools/Thor/rebuild-panel.py --javac "$android\OpenJDK\bin\javac.exe" --android-jar "$android\SDK\platforms\android-34\android.jar"
```

Keep the card and effect tests separate from availability. A valid effect script does not guarantee a drop, unlock or event reward. No separate Kingdom database is included in these changes.
