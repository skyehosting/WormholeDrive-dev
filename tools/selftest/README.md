# The self-test (never in a release)

Builds ships and stations in a loaded world, block by block with the game's own rules, flies them through wormholes, fires a warhead, and
holds what happens against what should. What a player sees is held against what the server has, and photographed.

- **Build:** `dotnet build -c Release -p:SelfTest=true -p:SE2Boundary=Warning`. Without `SelfTest` nothing of this folder is compiled.
- **In the game:** an empty file `selftest.run` beside `config.json`, then load a world (a copy). Names or numbers of tests in it, separated by commas,
  run only those. Results: `selftest.txt` there, pictures in `selftest/`.
- **Without the game:** `world/run.sh`: the server's side of all tests, in an empty world or the Survival start. No pictures. `WORMHOLE_TESTWORLD_CREATIVE=1`
  makes it a creative world.
  `WORMHOLE_TESTWORLD_PLAYER=3` adds the player's half of the game. The game shuffles whatever order of its jobs it leaves open, by a fixed number and by
  which jobs there are, so the order here is not the one of a real game: `WORMHOLE_TESTWORLD_SEED=11` is like it for docked ships (the player's half is
  the late one), `2` has the server late. Whatever touches the game's physics has to pass in several orders. `WORMHOLE_TESTWORLD_HOSTING=1` shows it as to
  somebody who hosts with SE2 Online (`Hosting.cs`).
  `WORMHOLE_TESTWORLD_BEFORE=<dll>;<dll>` loads other plugins before ours, as a player's list can have it. `WORMHOLE_TESTWORLD_OVER=1`: a world that was
  loaded is saved over itself under its own name, as in the game; without it each save is a new one.
- **A creative world** is in survival while the tests run (nothing is used up in creative, and they would fail), and in creative again
  afterwards. A save made meanwhile says creative.
- **The world's own settings** count: what depends on one (StationCooling) is asked of `Backstage`, never taken for granted. Try a change with a copy of a
  player's `config.json` in the test world's `WormholeDrive` folder too, not only with the defaults.
- **Before anything is published:** `bash tools/strip_selftest.sh` in a clean checkout. `tools/package.sh` refuses a DLL with the self-test in it.

A test is a list of steps (`Bench`): `Stage` says what comes now, `Until` must come true before the test goes on, `Hope` and `Check` are only noted,
`Look` shows it to the player and takes a picture.

- **A second player** is made up (`Stranger`, `MadeUp`): a body, an identity and a client of their own on the server, who presses buttons through the same
  checks as over the network and is told what a real one would be. What their screen shows can't be tried this way.
- **What a player feels or sees** is read from the plugin's own drawing code (`Gauges`): shaking, darkening, lights, rings, plates. Only in a real game:
  nobody looks on in the test world, and those steps are notes there.
- **Whether a ship is solid where it is seen** (`PortTests`, names begin with "Ports:"): blocks are hit, built and opened at 60 m/s and in the tunnel, on
  one ship, docked ships and what stands on a rotor or piston, and a ship is weighed anew in the very step of its jump. `PortWatch` looks at both halves
  of the game in every step and fails by itself: if a part is more than 2 cm beside its place for longer than two steps, or if a port works on the server
  and not for the player for longer than a second. Only with the player's half (`WORMHOLE_TESTWORLD_PLAYER=3`) do they say anything about the player.
- **Something else that looks on:** `WORMHOLE_TESTWORLD_PROBE=<dll>` loads a program of your own into the test world, and calls it once a step
  (`world/TestWorld.cs`): to measure, or to switch a repair off and see that its test fails without it.
- **Saving and loading in the tunnel:** `world/save_and_load.sh <dll>`, two runs one after the other. Never in a player's game.
- **Blocks that were replaced:** `world/successors.sh <dll>`, six runs, about 90 seconds. It saves a world, makes a copy of the plugin in which two generators stand under other
  IDs, and loads the world with that: without the list of `Rules/BlockSuccessors.cs` they must be lost, with it everything must be as it was. To be run whenever the list gets an entry, and after
  a game update. `world/replaced.py` makes such a copy; `WORMHOLE_SELFTEST_SUCCESSORS="old=new;old=new"` lends a test build the entries.
- **Worlds of older versions:** `oldworlds/run.sh <dll>`, about 35 s, and part of `tools/package.sh`: each world in there was saved by that version with one
  of each of its generators, and in the new build they have to stand as they stood (`world/OldWorld.cs`): cell, turn, colour, share built, settings,
  name, and what hangs on them. Each that has a storage for ice by its definition must have that one, with as much in it as it was saved with (none before
  0.14.0), and it must take ice and nothing else (`world/IceStorages.cs`). Two stations have a gate open between them, which has to open again (`world/OldGate.cs`), and
  beside the world lie blueprints and what a server sends its players, which have to be read (`world/OldCopies.cs`). Once a version is public:
  `oldworlds/run.sh make <version> <its dll>` (its content beside it).
  `0.13.13-projection` also has two generators in it that are only projected, with a part more than that version knew: a player with a newer one left them. They must be
  whole and come out of a welder (`world/PartTooMany.cs`). `OtherVersionTests` sends generators with a part too few or too many through the game's own serializer.
- **Going back:** `oldworlds/run.sh back <dll> <the published 0.8.32's dll>`, about 30 s, and part of `tools/package.sh` too (`GOBACK`): the same the other way round. The
  new build saves such a world with all its generators, ice in them, and that version opens it. The three it has must stand as they stood; the others it can't know, and has to
  leave out and load the rest.
- **In a copy of a real world too:** what stands there already (NPC stations with gates, wormholes of the tests before) is in every list as well.
  A test asks for what it built itself (`Panel.Offers`, `PlaceSheet`), never for "the first" or "one".
- **Ice** is in two places: in the container and in the generator's own storage, which pulls it in while it cools. What was used is only known from
  both (`Craft.Ice`, `Station.Ice`). `Melting` watches one generator from tick to tick, `IceStorageTests`, `IceJoinedTests` and `IceSharedTests` heat a core by hand for that.
- **Chance:** a closing edge blasts where it likes. A test that hangs on it is run a couple of dozen times with other seeds before it counts.
