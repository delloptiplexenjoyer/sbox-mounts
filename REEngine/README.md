# RE Engine mount for s&box

This experimental mount reads static models and textures directly from your installed Steam games. RE7 is the test game. Each player needs their own installation.

## Installation

Close s&box and the editor first. In Steam, right-click **s&box → Manage → Browse local files** to locate the folder containing `bin` and `mounts`. Substitute that location below if you use another Steam library.

**Already have the compiled DLL?** On either platform create `mounts/REEngine` inside that folder, copy `package.local.reengine.dll` into it and skip to [Verify in Sandbox](#verify-in-sandbox). Replace the old DLL when updating. Keep only one copy under `mounts`.

**Building from source?** Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), download this fork with **Code → Download ZIP**, extract it, and open a terminal in the repository root containing `REEngine`. The SDK is only needed to build. Both commands compile against your installed s&box assemblies.

### Linux

Run in Bash. The default path below assumes native Steam. Flatpak users can try `$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/common/sbox`.

```bash
export SBOX_DIR="$HOME/.local/share/Steam/steamapps/common/sbox"
dotnet build REEngine/Build/REEngine.csproj -c Release &&
  install -Dm644 REEngine/Build/bin/Release/net11.0/package.local.reengine.dll \
  "$SBOX_DIR/mounts/REEngine/package.local.reengine.dll"
```

### Windows

Run in PowerShell. For a secondary Steam library, replace the first line with your path, for example `$env:SBOX_DIR = 'D:\SteamLibrary\steamapps\common\sbox'`.

```powershell
$env:SBOX_DIR = "${env:ProgramFiles(x86)}\Steam\steamapps\common\sbox"
dotnet build .\REEngine\Build\REEngine.csproj -c Release
if ($LASTEXITCODE -eq 0) {
    $dest = Join-Path $env:SBOX_DIR 'mounts\REEngine'
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    Copy-Item '.\REEngine\Build\bin\Release\net11.0\package.local.reengine.dll' -Destination $dest -Force
}
```

## Verify in Sandbox

1. Launch s&box normally and open Sandbox.
2. In the spawn menu, enable **Resident Evil 7 biohazard** under game mounts. Allow time for the archive scan.
3. Select models and search for **officechair**. Try spawning the chair on a flat floor. Check for an upholstered chair with a visible color texture and box collision. If the thumbnail looks gray, check a newly spawned instance.
4. If only textures appear, close the game, check the DLL location and restart. If the mount is missing, check the game installation and look for mount errors in `logs/sbox.log`. To uninstall, close the game and remove just the RE Engine DLL.

On the tested build, the chair path is `mount://re7/models/sm1310_officechair01a_mat_826e05a6a5964740.vmdl`. Names come from the first material label when available, followed by the archive hash. DLC uses separate folders. The spawn menu shows one model per archive path hash, preferring the base game. Repeated copies can supply missing textures and remain available through their original URLs and the editor Asset Browser. A texture example is `mount://re7/textures/7d/7d3c227d5468bb19.vtex`.

## RE7 map sections

Open **Sandbox → Spawn menu → Entities → Resident Evil 7 biohazard**. Search for **RE7 Trailer** for a small test or **RE7 Guest House** for the nine-piece interior. Place one section at a time on a large flat area. The thumbnail shows one piece, so allow extra space around the preview. Undo removes the entire section. Large sections such as the Wrecked Ship can take time to load.

These are static prefabs, not standalone entries in the map selector. For example, the Guest House uses `mount://re7/maps/guest_house.prefab`. The importer reads environment references from the local game files, groups known room names and restores their shared coordinates. Each section has its own placement origin. Render triangles supply collision, so small details can snag players. Bring a light for dark interiors.

The first pass covers 18 sections including the Guest House, Main House, Old House, yard, greenhouse, barn, ship and mines. It does not reconstruct placed furniture, doors, lighting, navigation, scripts or spawn points. Alternate timeline meshes and distant proxies are filtered by name. Some variants may be missing or overlap. Other RE Engine games need their own layout rules.

## Interactive entities

Enable the mount, open **Sandbox → Spawn menu → Entities**, then select the mounted game. The Models tab still spawns ordinary props. Try **Office Chair**, **Lamp**, and **Herb** in Entities.

- Seats use Sandbox's chair component. Press Use to sit. The importer estimates facing from the upper edge of the backrest and rotates the seat, camera and exits together. Unusual shapes may need adjustment.
- Lights use movable point lights, including flashlight models.
- Health pickups work on contact in Sandbox while injured. In solo play or as the host, look at a pickup and press Use to heal. The tooltip reports full health when no healing is needed. Food gives 10 HP, medicine and herbs 25, and first aid kits 50. Other game modes need compatible player health properties for Use and a HealthPickup component for contact pickups.

All profiles share the same discovery rules. The mount reads mesh references from compatible SCN and PFB resource tables, then falls back to material labels. It builds new Sandbox prefabs for recognized objects. Original scripts, scene layouts and NPC behavior are outside this implementation.

The RE7 test registered 36 seats, 25 lights and 25 pickups, including installed DLC. All 86 reference mounted models. Synthetic archives passed registration across the ten profiles. Only RE7 was checked with real game data. Other archive or mesh versions may prevent discovery. In-game interactions and network play still need verification.

If new entities disappear or show checkerboards, check `logs/sbox.log` for `RE Engine entity`, `RE Engine prefab` and `RE Engine could not`. Live instances resolve models by mounted URL on startup. Loaded color maps and their materials stay cached until mount shutdown.

## NPCs

On a map with a navigation mesh (try Flatgrass), open **Spawn menu → NPCs → Resident Evil 7 biohazard**. Search for **Stalker**. Place one on clear ground, step back, and watch for pursuit. NPCs are hostile by default. The host controls wandering, line-of-sight checks, pursuit, contact damage and health.

The shared reader checks numbered enemy mesh names from scene and prefab references and looks for recognizable combinations of skeleton nodes or wing materials. This is a heuristic. Unrecognized naming conventions and unsupported archive versions can leave the list empty. The RE7 archive test found 13 candidates including DLC and verified their geometry. In-game behavior is unverified.

This first pass uses static poses and ground navigation, including for winged insects. It has no native animation playback, flight, ragdolls or original game AI. NPC names and gameplay values are assigned by the mount.

## Coverage

- A Linux harness with the installed s&box assemblies, simulated Steam responses and real RE7 archives registered 2,481 base models, 4,243 DLC models and 35,517 textures. The spawn-menu flag check kept 3,616 unique model keys and hid 3,108 repeated listings. The geometry reader passed on every registered model. In-game spawning, rendering, physics and the Windows build still need verification.
- MESH version 21041600 uses the first main LOD, vertex normals, tangents and UVs. Props are centered and converted from meters to inches. Each has a box collider. The renderer draws separate index ranges for the mesh material slots. Skinned models appear in their stored pose.
- The other profiles in `Mounts/<game>/Mount.cs` are experimental. Each supplies a Steam app ID, title and unique mount identifier to the shared reader. Add a subclass for each additional Steam title. Check the archive and TEX versions before claiming support.
- The reader handles plain KPKA 4.0 directories with stored or raw Deflate entries. Numbered patches take precedence over base chunks. Empty patches are ignored. Protected directories, Zstandard and other codecs are unsupported.
- Only single-image 2D TEX entries with a tightly packed first mip are registered. Supported pixel layouts include RGBA8, BC1–5 UNORM and BC7. Linear and sRGB variants currently share a format. Full mip chains, cubemaps, complete playable levels and audio are still unsupported.

## RE7 base colors

The mount reads RE7 RT material definitions (MDF), remaps each mesh slot to its material name and matches BaseMetalMap or BaseMap references against TEX 35 archive keys. It prefers a complete high-resolution streaming texture when available. DLC can also reference base-game textures. The office chair resolves to `mount://re7/textures/ae/aeae018955e8cda1.vtex` at 1024 × 1024.

In an offline check of the installed archives, all parts matched a texture for 6,072 model entries, some parts matched for 66, and none matched for 586. These are name and archive matches, including duplicate DLC assets. Visual accuracy still needs in-game verification. Missing and ambiguous slots use gray. This pass uses color only. Normal, roughness, metallic, opacity and custom shader effects are not reproduced.

## Reader checks

With the .NET 11 SDK, set `SBOX_DIR` to the s&box installation and run from this directory.

```sh
dotnet run --project Tests/Probe.csproj
dotnet run --project Tests/Probe.csproj -- "/path/to/game/re_chunk_000.pak"
```

The first command checks material remapping, streaming texture preference, synthetic meshes, stored and compressed textures, and malformed ranges. The second also checks model indices and reads the full top mip of each recognized texture without exporting game files.

## Weapons

Open **Spawn menu → Weapons → Resident Evil 7 biohazard** and select **Handgun 1010** to try automatic pickup. Use primary attack in Sandbox. Right-click and choose **Spawn in World** to place a model instead.

All profiles share the same weapon rules. Only recognized names like `wp1010_Handgun` qualify. Opaque IDs, broken variants and loose accessories are skipped. The mount prefers the base game when DLC repeats a name. The RE7 archive check found 25 entries with DLC enabled. Your selection depends on installed content.

The reader supports one rigid translation track from compatible MOTLIST 524 / MOT 492 equip and firing clips. RE7 archive tests matched both clips for IDs 1010, 1140, 1160, 1230 and 1340. Try PumpShotgun 1230 and watch the moving piece during equip. The log prints `RE motion applied` when the joint first moves. These moving pieces are independent of the first-person hand rig.

### First-person hands

Sandbox supplies the first-person arms and animation graph. The mount uses an invisible animation driver and estimates the palm center from the thumb and two middle-finger joints each frame. The mount combines local bone transforms before camera placement so a turn cannot mix two camera poses. The model and effect follow the palm in view space, falling back to `hold_R` or the wrist. Only the change in wrist pitch during recoil affects orientation. The model returns to its forward orientation at rest. This uses the same dedicated arm asset as Sandbox’s built-in items. Avatar clothing and custom hands may differ. In third person the model stays attached to the player skeleton. The mount leaves camera position, clipping, body visibility and hand IK to Sandbox.

Look for `RE first person rig ready` when equipping. `RE first person grip` records which anchor was selected. If a Sandbox rig is unavailable, the log reports `RE first person fallback` and the camera shows the mounted model alone. RE7 clip data still supplies the estimated palm offset. Native moving pieces continue to use their own tracks.

The gameplay profiles approximate the game in Sandbox with unlimited ammo. Standard and rapid attacks use Sandbox traces, shotguns use a spread, and close attacks use short traces. The burner, staple gun and blasters have moving effects. Portable Cannon 1110 uses fire on primary attack and acid on secondary attack, with mounted projectile meshes when available. These are direct-hit effects without persistent status or splash damage. Test in single-player or as host. Custom projectiles use Sandbox hit detection and damage handling. Their visual effects lack remote-client replication. The first attack logs the spread and attachment. Look for `RE motion` during clip playback and `RE flight` at projectile impact or expiry. In-game placement and combat still need testing.

## Project layout

Each game has a profile in `Mounts/<game>/Mount.cs`, such as `Mounts/re7/Mount.cs` and `Mounts/re8/Mount.cs`. Keep shared readers and gameplay in `Code/`. Both projects compile every profile into one assembly. The folders are for development and require no extra installation steps.
