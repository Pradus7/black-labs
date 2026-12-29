# How each part was made

Everything here comes from studying the game's and the server's own files. The code of other mods that touch the dark Lab was not opened for this work, and neither was the earlier Black Labs, which contains parts of two of them.

- **Map entry** (`Server/BlackLabs.cs`): the game's map screen skips every map that another map names in `HighLevelLocationId`. The Lab and the infected Lab name the dark one. The mod clears those links and the level limits that belong to them. Only values the server already sends are changed.
- **`showOnMap` off** (`DarkChancePatch`): the server part keeps the links, so the map screen hides the dark Lab. When a raid starts, the game's `LocationLevelVariants.ApplyLevelVariantResolution` replaces The Lab with the dark Lab for a PMC above The Lab's `RequiredPlayerLevelMax` (99); the server has no part in that choice and the game has no chance setting for it. The mod's patch runs after it and picks by `darkChancePercent` instead, once per visit to the map screen. The other client fixes go by scene name, so they apply in such a raid too.
- **Name**: " (Dark)" is added to the game's own name in each language.
- **Sound** (`SoundPatch` in `Client/BlackLabsClient.cs`): the scene `Laboratory_dark_Sound` refers to the infected Lab's `laboratory_event_sound.audiobakedata`. Compared with the scene, that file names 2 portals that don't exist there, used by 1596 routes; `laboratory_dark_sound.audiobakedata`, which the game ships and nothing refers to, has none missing. The game looks a missing portal up as -1 and uses that as an array index without a check. The mod swaps the file name just before loading.
- **Walking enemies** (`DarkNavMesh`, `NavMeshBundle`): the scene `Laboratory_dark_AI` has a NavMeshSurface without data. The normal Lab's data is copied from the player's files at startup.
- **No time choice, counts as a Lab** (`NoTimeChoicePatch`, `IsLabPatch`): the game decides both through the link that the mod clears, so the mod answers for the dark Lab.

## Checked

- 1.0.1, server part, on a copy of the server with no other mods: with `showOnMap` off the links, names and marker stay as the server has them and only the dark Lab's entry rule and minimum level change; with it on the maps are as in 1.0.0. The author then started one Lab raid with the chance at 100 on 2026-12-29, with their other mods installed: it loaded into the dark Lab, and the log showed the pick, the walking data and the sound data in use. A chance between 0 and 100 was not played.

- Server part, on a copy of the server with no other mods: both maps, their level limits, the keycard, the marker and the name in all 20 languages, as sent to the game.
- Client part, in the game (1.3.5.1) with no other mods: the author played one dark Lab raid on 2026-12-29 and found everything working as intended. About four minutes in, the log showed the walking data and the dark Lab's own sound data in use, with no errors or crash. Longer raids have not been checked. The crash itself was never reproduced on purpose, so its link to the wrong file is a strong inference.
