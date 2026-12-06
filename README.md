# Station Auto Deposit

An Enshrouded mod for [Kiln](https://www.nexusmods.com/enshrouded/mods/301): your crafting stations put their finished items into your Magic chests by themselves.

**Download:** [Nexus Mods](https://www.nexusmods.com/enshrouded/mods/493)
How to install, the settings, co-op and troubleshooting are explained on the Nexus page.

## What it does

- **Auto deposit:** once a minute, production stations move their finished items (and leftovers of an earlier recipe) into the Magic chests of their base.
- **Like Quick Stack:** an item only goes into a chest that already holds it. A setting allows any chest with a free slot.
- **Current output:** what a station makes with its current recipe can be used for crafting while it is still inside.
- **Ingredients stay:** whatever waits in a station's queue is never touched.
- Only the host or the dedicated server needs it.

## How it works

The mod uses Kiln's station and item services only. It does not patch game code or memory itself.

- **Auto deposit:** every `intervalSeconds` (default 60) the mod reads every station of the enabled types. For each item in its outputs and leftovers it looks for a Magic chest of the same base that takes deposits, already holds the item and has room, and moves the item there with `Stations.Collect`. With `newItemsToAnyChest` on it uses `Stations.CollectToBase`, which also picks a chest with a free slot.
- **Current output:** each station of an enabled type is marked as an output source (`Stations.SetOutputSource`). Kiln then lets crafting use the outputs of the station's current recipe. Kiln keeps the mark in the save; the mod sets it again at every start and whenever the settings change.
- If Kiln cannot read or empty stations on a game build, the mod does nothing and says so in `kiln\logs\kiln.log`.

## Repository

| Path | Content |
|---|---|
| `src/StationAutoDepositMod.cs` | the mod |
| `src/SadConfig.cs` | the settings and the list of station types |
| `StationAutoDeposit.csproj` | the project; the Kiln manifest is generated from it |
| `mod-icon.png` | the icon in the Kiln Launcher |

## Building

Needs the .NET 10 SDK and Kiln's NuGet packages (`Kiln.Api`, `Kiln.Sdk`), which are not on nuget.org: take the `.nupkg` files from the Kiln release the project names (`Kiln.Sdk/...` in the first line of the `.csproj`) and put them into a folder `kiln-nuget\` next to the project.

```
dotnet build -c Release -t:KilnPack
```

The mod zip ends up in `bin\Release\`. Drop it onto the Kiln Launcher to install it.

## About AI use

This mod was made in collaboration with Claude (Anthropic). Claude wrote the code and ran the automated tests. I came up with the ideas and the design, decided how each feature should work, and tested everything in game, reporting problems until it worked the way I wanted.

## License

[MIT](LICENSE)
