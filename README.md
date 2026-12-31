# More Modular Console Devices

A Stationeers mod that adds extra devices for the consoles of [ModularConsolesReloaded](https://steamcommunity.com/sharedfiles/filedetails/?id=3755414853).

![Preview](About/Preview.png)

- **Utility Button (Color)**: the big round Utility Button, but its colour can be set with logic and it lights up.
- **Flip Cover Button 2x2**: a large version of the Flip Cover Button that shows its label.
- **Segmented Gauge 2x2** and **3x3**: gauges whose colour band can be split into segments with their own colours.

To just play with the mod, subscribe to it on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3866496934). The logic values are described there too.

## Building

You need:

- Windows and the [.NET SDK](https://dotnet.microsoft.com/download) (tested with version 11)
- Stationeers, installed through Steam
- [StationeersLaunchPad](https://github.com/StationeersLaunchPad/StationeersLaunchPad) with BepInEx, in the game's `BepInEx\plugins\StationeersLaunchPad` folder
- [ModularConsolesReloaded](https://steamcommunity.com/sharedfiles/filedetails/?id=3755414853) and [LibConstructReloaded](https://steamcommunity.com/sharedfiles/filedetails/?id=3751750326), subscribed on the Workshop and downloaded

The project uses the DLLs of the game and of these mods, which are not in this repo. It looks for them in the `steamapps` folder of the Steam library that Stationeers is in, so pass yours when building:

```powershell
dotnet build -c Release -p:SteamApps="C:\Program Files (x86)\Steam\steamapps"
```

Or change `SteamApps` in `MoreModularConsoleDevices.csproj` and run `dotnet build -c Release`.

The build creates a `dist` folder next to `MoreModularConsoleDevices.csproj`. The folder `MoreModularConsoleDevices` inside it is the finished mod:

```
dist\MoreModularConsoleDevices\
  MoreModularConsoleDevices.dll
  About\About.xml, Preview.png, thumb.png
  GameData\Language\english.xml
```

The `bin` and `obj` folders are only used by the build. A warning about different versions of `System.Net.Http` is normal.

## Installing your build

1. Close the game.
2. Open the `dist` folder and copy the `MoreModularConsoleDevices` folder inside it to `Documents\My Games\Stationeers\mods`.
3. If you are also subscribed to the mod on the Workshop, turn one of the two copies off in the game's Workshop menu and restart, so it doesn't load twice.

In multiplayer the server and every player need the same version of the mod.
