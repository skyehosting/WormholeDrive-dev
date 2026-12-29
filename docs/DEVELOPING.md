# Working on WormholeDrive

For whoever builds or changes the mod. Players and servers don't need any of this.

## Build from source

```
dotnet build -c Release
dotnet test tests\RulesTests -c Release
bash tools\content\build_content.sh       (the block, with Keen's builder from the Mod SDK)
bash tools\contentcheck\run.sh            (loads it through the game's own code)
dotnet run -c Release --project tools\patchcheck -- "<Game2 folder>" "<full path>\bin\Release\WormholeDrive.dll"
dotnet run -c Release --project tools\loadcheck -- "<Game2 folder>" "<full path>\bin\Release\WormholeDrive.dll" "<scratch folder>"
bash tools\package.sh                     (all of the above, into release\)
```

## After a game update

The package check (`tools\patchcheck`) also says whether Keen changed what is *inside* the game's methods we hook or count on,
since the version we last looked at. Such a method still fits by its name, and our hook may do something else without a word.
It is a warning and stops nothing. The `tools\patchcheck` line above takes one of these at its end:

```
--show "<Game2 folder of the version before>"     (what changed, side by side; add a part of a name to see only those)
--write                                           (this version was looked at: known\<version>.txt, to be committed)
```

1. `--show`, and look at each method it lists (`~` changed, `-` gone, `+` new) and at the hook of ours named with it. A newer
   compiler at Keen's can write the same thing differently: side by side shows that too.
2. `--write`, also when nothing changed, and after adding a hook. Only fingerprints go into the file, no game code.
3. Keep a copy of this version's own program files (`VRage*.dll`, `Game2*.dll`, `SpaceEngineers2.dll`) for the next time,
   outside the repo: they are Keen's and never go into git.

A method it no longer finds (`NO LONGER FOUND`) was renamed or taken out by Keen, or we stopped using it: find out which before `--write`.

It doesn't see names that are looked up inside a method of ours, nor what the game's methods call in turn, nor values they read that are
set elsewhere: what a field starts with, or what a constructor puts into it (the least distance of a search, say).
`dotnet test tools\patchcheck.tests -c Release` tries it on small programs of its own.

## What stands in players' worlds

A world names our blocks, their saved fields and the actions on a hotbar by what they are called here. `tools\contentcheck\saved` is the record of it, a
line for each, with the version it goes back to. No release goes out while something in it is gone or is something else: a block that
is no longer there vanishes from every ship, and a world with a field that is no longer there doesn't load at all.

- **Something new** has to go on record before it is released: `WORMHOLE_SAVED=new bash tools\contentcheck\run.sh`. It only adds lines.
- **A new look for a block that keeps its size, mount faces, conveyor ports and pieces**: leave the IDs as they are, and every world shows it. If it
  has to be a new block, name the old one and the new one in `Rules\BlockSuccessors.cs`; the new one needs the same parts with the same keys.
- **Another size or shape**: the old block stays, out of the menu, and says whose older look it is (`OlderOf` in `tools\contentcheck\OurDrives.cs`).
  One older set at most.
- **To take something out on purpose**, take its line out of the record by hand and say why in the commit.

`tools\package.sh` then loads a world of each public version in the new build, and everything in it has to stand as it stood. Those worlds are not in the
public source: `OLDWORLDS=none bash tools\package.sh` goes without them.

## Preview

`tools\preview\preview.html` (built by `tools\preview\b.sh`) shows the wormhole's shader live in a browser, on the
game's own cloud noise. Open it with `?loop` for the full cycle. **Sound** plays it with its sounds, in step;
**Export video** plays the loop once from the start and saves it as a video with sound (MP4 where the browser can record
it, WebM otherwise, about 9 MB) to send to someone. Keep the tab in view while it records.
**Follow** (F) plays a whole trip instead: a ship opens an entrance, flies in, crosses it (5 s watching the hole fall
away behind), rides the tunnel, sees the exit grow ahead and bursts out of it, with no cut ([JOURNEY.md](JOURNEY.md)).
The camera list (V) picks Cinematic, Chase, or one of the ship's five bridge seats; drag to look around in any of them,
and the wheel moves the chase camera in and out. Export video records the trip when Follow is on. The ship is your own
subscribed workshop ship, converted on this machine by `tools\ship`, and the sky is the game's own Starfield skybox, copied
from your game by `b.sh`. Neither is part of the release.
