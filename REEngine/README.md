# RE Engine texture mount

Open `.sbproj` in the s&box editor, enable **Resident Evil 7 biohazard** in the Asset Browser, and browse **textures**. Enable the game only after Steam has finished installing it. The first scan reads entry headers across the archives. Pixel data loads when you open a texture.

On the tested RE7 build, try `mount://re7/textures/7d/7d3c227d5468bb19.vtex` (256 × 128). Names use the 64-bit archive key because the directory contains hashes. DLC has separate folders such as `re_dlc_stm_529930/textures`.

## Coverage

- The RE7 test used the installed s&box mounting assemblies, a simulated Steam service and real archives. It registered 12,648 base textures and 22,869 DLC textures. The reader loaded every registered top mip. Live Steam discovery, editor compilation and GPU rendering still need testing.
- The other profiles in `Code/Games.cs` are experimental. Each supplies a Steam app ID, title and unique mount identifier to the shared reader. Add a subclass for each additional Steam title. Check the archive and TEX versions before claiming support.
- The reader handles plain KPKA 4.0 directories with stored or raw Deflate entries. Numbered patches take precedence over base chunks. Empty patches are ignored. Protected directories, Zstandard and other codecs are unsupported.
- Only single-image 2D TEX entries with a tightly packed first mip are registered. Supported pixel layouts include RGBA8, BC1–5 UNORM and BC7. Linear and sRGB variants currently share a format. No streaming mip reconstruction, cubemaps, material binding, meshes, maps, animation or audio yet.

## Reader checks

With the .NET 11 SDK, set `SBOX_DIR` to the s&box installation and run from this directory.

```sh
dotnet run --project Tests/Probe.csproj
dotnet run --project Tests/Probe.csproj -- "/path/to/game/re_chunk_000.pak"
```

The first command checks synthetic stored and compressed textures and malformed ranges. The second also reads the full top mip of each recognized texture without exporting game files.
