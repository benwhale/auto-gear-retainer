<img align="left" src="images/icon.png" width="80" height="80" alt="Auto Gear Retainer icon"/>

# Auto Gear Retainer

A **Recommended Gear** button for your retainers.
<br clear="left"/>

A Dalamud plugin that adds a **Recommended Gear** button to your retainer's gear window. It works like the game's own button on your Character window, but for retainers.

It looks through your bags and Armoury Chest, picks the highest item level gear your retainer's class can wear at its current level, and **skips anything saved in your gearsets**. It shows you what will change and only equips the gear when you click **Equip**.

## Install

This plugin isn't on the official Dalamud plugin list. It's available from [benwhale's plugin repository](https://github.com/benwhale/dalamud-plugins): add that to Dalamud once, and after that this plugin installs and updates like any other.

You need [XIVLauncher](https://goatcorp.github.io/) with Dalamud (in-game plugins) enabled.

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Scroll past **Dev Plugin Locations** to **Custom Plugin Repositories**. If there's a warning, read it and accept it.
3. Paste this URL into the empty box, click **+**, and make sure **Enabled** is ticked:
   ```
   https://raw.githubusercontent.com/benwhale/dalamud-plugins/main/repo.json
   ```
4. Click **Save and Close**.
5. Type `/xlplugins`, search for **Auto Gear Retainer** and click **Install**.

Adding the repository doesn't install anything by itself; it just makes the plugins available.

## Using it

1. Summon a retainer and choose **View retainer attributes and gear**.
2. Click the **Recommended Gear** button (the little figure icon to the left of "VENTURE", where the same button sits on your Character window), or type `/autogear`.
3. Check the preview, which shows each slot, current item → recommended item, and the item level change.
4. Click **Equip**.

`/autogear config` opens the settings.

## How it picks gear

- **Eligible:** gear whose class/job category includes the retainer's class (or job, if it has a soul crystal) and whose equip level is at or below the retainer's level.
- **Best:** highest item level. If Gathering + Perception tie-breaking is turned on, ties for Miner, Botanist and Fisher go to the piece with the higher combined stats. Materia and HQ are included, using the game's own stat function. Remaining ties go to HQ.
- **Gearset protection:** for every item saved in a gearset, the plugin holds back as many copies as a single gearset uses (so 2 for a doubled ring). If you own extra copies, the spares can still go to a retainer. When there are several copies, the one with the most materia is the one held back.
- **Never touched:** anything you're wearing, anything on your exclude list, and (if you turn it on) anything with materia.
- **Rings:** the best two overall, counting the rings the retainer already wears. It never picks two of the same unique ring.
- **Weapons:** it won't pick a two-handed main hand if the retainer has an off hand equipped. (Retainer classes don't switch between one- and two-handers, so this almost never matters.)
- **Skipped on purpose:** gear locked to a race or gender (the plugin can't read the retainer's race), Grand Company gear, PvP gear, and pieces that cover more than one slot (robes that hide your legs, for example).

### Retainers on a venture

The game won't let you change a retainer's gear while it has a venture assigned. That includes a finished venture whose report you haven't viewed yet. For a retainer on a venture, the preview still shows what would change, but **Equip** is disabled until the venture is over. If a venture starts while equipping is running, equipping stops.

### The game's unique-item rules

The game also blocks some unique-item moves for retainers, and the plugin follows the same rules:

- A unique item can't go to a retainer that already has a copy of it in the retainer's own inventory.
- A unique item the retainer is wearing can't be swapped out if you carry another copy of it, because you'd end up with two. In that case the preview shows a yellow note for that slot.

## How it equips

Equipping follows the same approach as [Artisan](https://github.com/PunishXIV/Artisan)'s gear swap. It calls `InventoryManager.MoveItemSlot` once for each item, from your bag or Armoury slot into the retainer's equipped-items container. That's the same move as dragging the item onto the retainer's gear window yourself. The item the retainer was wearing goes back into the slot the new one came from.

- **One item at a time:** it waits until the item actually shows up on the retainer before starting the next one, with a pause between moves (around 300 ms by default, adjustable in settings). Pauses vary each time, with the occasional longer break, so it never runs at a machine-perfect rhythm.
- **Retries:** up to 3 tries per item, with a 3 second timeout for each.
- **Stops** if you close the gear window, switch retainer, or the item is no longer where it was. You can also click **Stop** at any time.
- **Only on request:** nothing runs on its own. Every equip comes from you clicking **Equip**, and it only makes moves you could make by hand.

## Known limitations

- It only uses gear in your bags and Armoury Chest, not gear stored in the retainer's own inventory. Pull that into your bags first; that's also how the game itself expects you to equip a retainer.

## Status

In regular use. The Recommended Gear button and equipping have been tested in game. The venture check (it won't try to change gear while a retainer is away) is newer and has had less use.

## Support

This is a personal project shared with friends, as is. It isn't actively maintained, so issues and requests may go unanswered, and after a big game patch it may stop working until it's updated. If you do report a problem, include what you were doing and the plugin's lines from `/xllog` (type `AutoGearRetainer` in its filter box).

## Disclaimer

Using any third-party plugin, including this one, is against the FINAL FANTASY XIV Terms of Service, and Square Enix has said that accounts using them can be suspended or banned. **You use this plugin at your own risk.**

This plugin doesn't only change what you see. When you ask it to, it acts for you: it moves gear from your bags and Armoury Chest onto your retainer, one item at a time. Those are the same moves you could make by hand, made at a person's pace, and it never acts on its own. But they are real actions sent to the game's servers.

To keep your risk low, don't show the plugin on stream or in screenshots, and don't talk about it in game or in public channels.

This plugin is provided "as is", without warranty of any kind. The author isn't responsible for anything that happens to your account, items or game as a result of using it.

## Legal

FINAL FANTASY is a registered trademark of Square Enix Holdings Co., Ltd. FINAL FANTASY XIV © SQUARE ENIX CO., LTD. All Rights Reserved. This project is not affiliated with or endorsed by Square Enix.

## For developers

### Building it yourself

Requires the .NET 10 SDK and Dalamud API 15 (the Dalamud.NET.Sdk downloads everything else).

```
dotnet build -c Release
```

Then in game, open `/xlsettings` → Experimental → Dev Plugin Locations, add `AutoGearRetainer/bin/Release/AutoGearRetainer.dll` (or the folder it's in), and enable it in `/xlplugins` → Dev Tools.

### Releasing a new version

Any of these builds the plugin, publishes a release with `latest.zip`, and the plugin repository picks it up within about 30 minutes:

- **Bump the version:** merge a change to `main` that raises `<Version>` in the `.csproj`. If that version hasn't been released yet, the **Release** Action releases it.
- **Run it by hand:** Actions → **Release** → **Run workflow**. Leave the version blank to release the `.csproj`'s version, or type one like `1.2.3`.
- **The classic way:** Releases → **Draft a new release**, type a new tag like `v1.2.3`, **Generate release notes**, then **Publish release**.

### Automatic rebuilds

The **Auto-rebuild** Action checks hourly (on a cheap Linux machine, starting the Windows build only when needed) whether stable Dalamud has moved to a new API version (that happens with big game patches). If it has, it switches the plugin to the matching SDK, builds it and, if it builds cleanly, publishes a new release on its own. If the build fails, nothing is published and it opens an issue with the errors (GitHub emails you about new issues). To test it without a real update, run it from the Actions tab with **pretend_built_for_api** set to an older version and **dry_run** ticked.
