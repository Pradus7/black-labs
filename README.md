# Black Labs

Adds the dark version of The Lab to the map screen as its own map, "The Lab (Dark)", at any level.

The game already contains a dark Lab, but only offers it in place of the normal one to level 100 characters. In SPT its enemies also stand still, and its sound can crash the game. This mod makes it a map you can pick and play.

## What it does

- Shows The Lab (Dark) next to The Lab on the map screen. Both can be picked at any level, so level 100 characters keep the normal Lab too.
- Entry takes the same access keycard as The Lab. The dark Lab has no quest lock, so it is open even while The Lab still is locked.
- Lets the enemies walk. The dark Lab has no walking data for its enemies, so the mod copies the normal Lab's from your own game files.
- Points the dark Lab's sound at the sound data the game made for it. The game loads the infected Lab's by mistake.

No game files are included or changed. When the game starts, the mod writes one file, `laboratory_navmesh.bundle`, into its own plugin folder. The map changes happen in the server's memory. The mod does not edit your profile and does not use the network.

## Compatibility

SPT 5.0.x with game version 1.3.5.1. It needs both its server part and its client part, and no other mods. Don't combine it with another mod that adds the dark Lab to the map screen.

## Settings

`SPT_Runtime/user/mods/BlackLabs/config.json`. Restart the server and the game after changing it.

- `showOnMap` (default `true`): show The Lab (Dark) on the map screen as its own map.
- `darkChancePercent` (default `5`): only used when `showOnMap` is `false`. The Lab (Dark) is then hidden, and each raid you start on The Lab has this chance, in percent, of being the dark Lab. It applies at every level. `0` means never, `100` means always.

The game part reads the chance from this file, so it expects the server in the game's own folder. With the server elsewhere the chance is 5.

## Installation

1. Close the game and the SPT server.
2. If you have an earlier Black Labs, delete `SPT_Runtime/user/mods/BlackLabs` and `BepInEx/plugins/BlackLabs`.
3. Extract the archive into your SPT folder, the one that contains `EscapeFromTarkov.exe`.
4. Start the SPT server, then the game.

The server console shows `[BlackLabs] The Lab (Dark) added to the map screen` when it has worked.

## Uninstalling

Close the game and server, then delete `SPT_Runtime/user/mods/BlackLabs` and `BepInEx/plugins/BlackLabs`.

## Building from source

You need the .NET 10 SDK and an SPT 5.0.x install whose game has been started once with BepInEx. Keep the slash at the end of `SptDir`:

```
dotnet build Server -c Release -o out/server -p:SptDir=C:/SPT/SPT_Runtime/
dotnet build Client -c Release -o out/client -p:SptDir=C:/SPT/
```

## Credits

By pradus, made with AI help: the code was written by an AI at the direction of the author. MIT license, see `LICENSE`.
