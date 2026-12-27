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
- **A creative world** is in survival while the tests run (nothing is used up in creative, and they would fail), and in creative again
  afterwards. A save made meanwhile says creative.
- **The world's own settings** count: what depends on one (StationCooling) is asked of `Backstage`, never taken for granted. Try a change with a copy of a
  player's `config.json` in the test world's `WormholeDrive` folder too, not only with the defaults.
- **Before anything is published:** `bash tools/strip_selftest.sh` in a clean checkout. `tools/package.sh` refuses a DLL with the self-test in it.

A test is a list of steps (`Bench`): `Stage` says what comes now, `Until` must come true before the test goes on, `Hope` and `Check` are only noted,
`Look` shows it to the player and takes a picture.
