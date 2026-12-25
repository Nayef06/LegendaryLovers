# Building Legendary Lovers

Use a .NET SDK with netstandard2.1 support, a local Lethal Company installation and BepInEx 5. From the repository root in PowerShell, run

```powershell
.\Package.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\Lethal Company' -BepInExCore 'D:\MyProfile\BepInEx\core'
```

Both arguments are optional for a default Steam install with BepInEx in the game folder. The script produces a local folder and ZIP under `build` without publishing. Use `.\Play-Aurel.ps1 -InstallOnly` to prepare a separate preview profile without launching the game.

The project includes the baked mesh and walk cycle. Only maintainers rebuilding the model need Blender 4.5 and the source `Walk.fbx` one directory above this repository. Run `blender -b -P ExportModel.py` from the repository root.

## Before submitting a version

- Keep the versions in `Plugin.cs`, `Template.csproj`, `manifest.json` and `thunderstore.toml` in sync. Update the changelog.
- Test the packaged DLL in a clean profile and with a second player. Check that manual placement defaults to disabled, then bind a key and test placement and removal. Check repeated laps, doors, the proximity timer, the targeted announcement and wind, pursuit across the entrance, and audio restoration.
- Review the [global moderation rules](https://wiki.thunderstore.io/moderation/global-rules) and [package format](https://wiki.thunderstore.io/mods/creating-a-package). Check distribution rights before adding any assets. Keep game files, extracted audio, raw animation files, profiles and development files out of the ZIP.
- For manual upload use the versioned ZIP under `build`, select the correct author team and Lethal Company community, and select **AI Generated**, **Mods**, **Monsters** and **BepInEx**. The ZIP manifest does not select categories. Check the team namespace in `thunderstore.toml` before using any separate CLI publishing workflow.
