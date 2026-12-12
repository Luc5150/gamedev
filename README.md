# gamedev — codebase map

A co-op (1 to 6 players) physics game made in Unity 6 with Netcode for GameObjects 3.
Players are small eyeball pilots in greybox mechs. A run is several levels inside a moon
cavern: the team rides a train from Station 1 to Station 2 through a horseshoe-shaped
level, leaves the track on foot to find loot deep in side caves, loads it on the train
(train mass pays the toll booths), picks up a VIP passenger at the top of the horseshoe,
and reaches Station 2 to sell the cargo and drop to the next level.

Read this file first. All gameplay code is in `Assets/Scripts`. Almost everything is built
from code at runtime (primitives, materials, sounds), so there are very few prefabs or
scene objects to look for.

## How to find things

| Folder | What lives there | Key scripts |
|---|---|---|
| `Network/` | Starting/joining games, run flow | `NetworkMenu` (NetworkManager setup, host/join, pause box), `MainMenuRoom` (walkable 3D main menu with Single Player / Host Room / Join Room doors), `RelayConnector` (Unity Relay join codes), `RunDirector` (run start/end, levels per run, plunge to the next level, award broadcast, level HUD), `PlayerNetwork` (per-player network object, local player), `SpawnSpots`, `Net` (helpers like `FindSpawned`) |
| `Level/` | Map generation | `FacilityGenerator` (builds the whole level on every peer from a seed: meshes, seals, rubble, group obstacles, enemy spawns, `Blast`), `CavernLayout` (2.5D heightfield cave: chambers, tunnels, rail legs), `RoomKit` (partial of CavernLayout: 8x5 grid of 39 m room cells, lopsided horseshoe route, every free cell filled with a side cave and linked as a maze with loops (`PlaceSideRooms`, `LinkMaze`), hop distance from the track, route floors dropping 80-100 m; `MergeSideCaves` joins 2-3 neighbouring side caves into one big open cavern (same floor, `BuildMergeHalls` adds the joining chamber, no corridor) and gives some side-cave pairs at different heights a wide sloped opening instead of a narrow tunnel (`KitRoom.Merged` / `KitRoom.Wide`)), `MiningScaffold` (walkways, ladders), `SurfaceKit` (CC0 textures) |
| `Train/` | The team train | `TeamTrain` (kinematic cars on a `TrainTrack`, riders, cargo bay), `TeamTrainStops` (toll booths, VIP gates, stations, buffer stop, auto route switch into the chute, respawn pads), `TeamTrainUpgrades` (horn, floodlights, hiding crate, decorations), `TrainNet` (networked train state and RPCs), `TrainTrack`, `TrainTrackBuilder` (rails/bed meshes), `TrainSettings`, `TeamTrainEvents` + `TrainNetEvents` (the one random train event per run: boulder, lost drive gear, rickety ravine bridge; cargo spilling forces; FAST/normal throttle lever; company radio lines) |
| `Items/` | Loot and held items | `ItemNet` (server-authoritative item physics, cargo physics in the train, selling, dynamite, knockback gun, lift beam RPCs), `LootItem` (one item's visuals/state), `ItemCatalog` (item kinds, weights, values), `ItemSpawner` (where loot spawns, side caves only, at least 7 m apart and clear of mines/lasers), `PlayerCarry` (pick up/hold/throw items and teammates, tethers, flop/grip/haul; two-mech lifts for loot heavier than your arms: `ItemNet.TeamLifter`, lift partners picked in `ItemNet.ServerCheckTeamLifts`), `CarryFeel` (weight feel: held items sit in the mech's hands, one-handed or two-handed by weight, lag and sway with inertia, pickup heave and camera dip, first-person hand blocks, throw speed by mass, two-mech carriers tug each other; top speed is never lowered), `GravityPearl`, `Dynamite`, `LiftBeam`, `ItemNetExtras` (cargo spilling on hard stops/crashes, Big Hammer swing RPCs), `BigHammer` (hammer head freeze-and-shatter and pancake effects) |
| `Player/` | The mech | `PlayerMotor` (movement, crouch, slide, climbing, knockdowns, flop/grip), `MechBody` (physics body parts, shoves, broken limbs, pancake squash, bridge plank, whole-body slide/crouch/knock poses), `MechAnimator` (procedural limb animation: walk swing, crouch, slide, climb, jump), `PlayerGear` (upgrades, look pitch, third-person camera), `PlayerLook` (first-person look, face-down knocked view, free orbit third person), `PlayerMelee`, `PlayerGrapple`, `PlayerInputReader`/`PlayerInputState` (keys), `NoClimb` (marks unclimbable surfaces) |
| `Pilot/` | The eyeball pilot | `EyePilot` (eyeball with arms/legs that looks at points of interest), `PhantomEye` (dead player's ghost eyeball on a teammate's shoulder, spectate camera), `EyeWalk` (press O in the hub or at the station shop to hop out of the mech and walk as the eyeball; O near the parked mech climbs back in) |
| `Combat/` | Health | `PlayerHealth` (hits, down state, spectating, adds pilot/awards components), `PlayerRevive`, `EnemyHealth`, `EnemyContactDamage` (red chaser and slime hits: short wind-up that slows the monster, then the hit), `EnemyRespawner` (dead monsters come back after 20 s once no player is within 40 m, so the count never grows), `DeathPop` |
| `Enemies/` | Monsters | `MonsterBudget` (per-level power budget: picks a few monsters by cost and wakes them one at a time far from players; noise makes the next one wake sooner), `EnemyChaser` (NavMesh base, roams the whole map between `EnemyRoam` points; chases at about the target's sprint speed (`SetHuntFraction`), slowed by `AttackSlow` during wind-ups; `CueRpc` wake/wind-up sounds), `EnemyRoam` (roam points filled by `FacilityGenerator.CollectRoamPoints`), `EnemyWalkAnim` (procedural walk/run swing for blocky monsters and spider legs), `StalkerEnemy` (vanishes when unseen), `SlimeEnemy` (pulls in and absorbs), `BruteEnemy` (3 fast lunge steps, club, pancakes), `SpiderEnemy` (kidnapper, den + roaming, crawls on ceilings), `MeatballEnemy`, `CeilingGrabber` (also the wall "train snatcher" variant) |
| `Hazards/` | Traps and events | `HazardNet` (mines, lasers, webs, cave-in, random rockfalls, dynamite blast), `FallingRock`, `Mine`, `Turret` (rivet gun: 3-shot bursts with bloom, ignores a hit player 15 s), `TurretProjectile` (flying rivet), `LaserTrap`, `BoulderChase`, `RivetFlight`, `HazardFx` (shake, popups) |
| `Stealth/` | Who monsters can see/hear | `Stealth` (`Visible`, `CanSee`, `MakeNoise`) |
| `Awards/` | End-of-level awards | `PlayerStats` (per-player counters, award picking), `LevelAwards` (award panel) |
| `Shop/` | Ship shop | `ShopNet` (credits, items, mech upgrades, train upgrades), `ShipShop` (terminal + menu), `StationShop` + `ShopNetStation` (end-of-level kiosk on the Station 2 platform, paid with the level's cargo money, green DEPART button) |
| `Ship/` | Ship hub between runs | `ShipHub` |
| `Mission/` | Old mission bits still used | `MissionState`, `ShipPartPickup`, `ReturnFlag`, `RunCounter` |
| `Guide/` | Guide console in the locomotive | `GuideConsole` (radar), `BlastDoor` |
| `Voice/` | Proximity voice, whisper, walkie | `PlayerVoice` |
| `Tools/` | Elemental tools (switched off for now, code kept) | `ElementalPuzzles`, `PlayerTools`, ... |
| `Gravity/` | Low-gravity zones | `LowGravityZone`, `GravityStone` |
| `Audio/` | Sounds made from code | `SynthSounds` (all synthesized sound effects by name; `PlayMonsterAt` for monster sounds), `SoundSettings` (master/monster/effects/voice volume sliders in the Esc box), `GameSounds`, `AmbientMood`, `MechFootsteps` |
| `Core/` | Shared helpers | `Prims` (primitive shapes, labels, lights), `RuntimeMaterials` (lit/glow/ghost materials), `ScreenPrompt` (on-screen interaction line), `GameFeatures` |
| `UI/` | HUD | `PlayerHud` (health, down message) |
| `Dev/` | Dev options | `DevSettings`, `DevScreen` (Esc panel sliders, train event mode button), `CollisionAudit` (dev button: sweeps the train's path with physics boxes and lists anything it would drive through plus loot stuck in solid things; writes collision_audit.txt) |
| `Editor/` | Unity Tools menu | see below |

## Main systems in one line each

- **Run flow:** `NetworkMenu` starts a host or client, `RunDirector` starts a run from the ship, each level is generated from a seed by `FacilityGenerator`, reaching Station 2 sells cargo and `RunDirector.ServerPlunge` starts the next level.
- **Map:** `RoomKit.BuildRoomKit` picks the horseshoe route and side rooms, `CavernLayout` turns them into a heightfield, `FacilityGenerator` builds meshes and spawns everything.
- **Train:** two tracks (main route and the known-arm chute). The train switches into the chute by itself when reversing past the junction; a buffer stop closes behind it once it leaves Station 1.
- **Train events:** at most one per run (`RunDirector.PickRunEvent`, stored in seed bits 11-12, read with `TrainEvents.FromSeed`). The ravine event makes `RoomKit` force a rift crossing and dig a walking bypass tunnel (`RoomKit.RavineBypass`).
- **Networking:** server-authoritative. NGO 3 RPCs use `[Rpc(SendTo.X)]`. The level is rebuilt locally on every peer from the same seed; items have deterministic ids per peer.
- **Items:** `ItemNet` owns all item physics on the server and sends poses; items inside the cargo car move with the car and can be bumped out.
- **Menus:** the Esc box (`NetworkMenu.DrawPauseBox`) has Return To Hub (`RunDirector.RequestReturnToHubRpc`, keeps the run's level), sound sliders and dev settings. The ship hub has a yellow Reset Run button (`ShipHub.UpdateResetButton`, press E twice, `RunDirector.RequestResetRunRpc`). Dev respawn: a downed player presses Space (`PlayerHealth.DevRespawnRpc`, toggle in dev settings).
- **Carry weight:** `CarryFeel` makes weight felt without slowing top speed: heavier items lag behind your view and swing, take a slower heave to lift, lower start-up acceleration a little (`PlayerMotor.LoadAcceleration`), dip the camera (`PlayerMotor.CarryPitch/CarryRoll`) and fly shorter when thrown (`CarryFeel.ThrowSpeed`, also enforced by the server in `ItemNet.DropRpc`). `MechAnimator` reads `PlayerCarry.HoldStyle` to pose the arms. Sounds `heave` and `setdown` are in `SynthSounds`.
- **Hands:** `PlayerCarry` slots 1-4 hold items, pressing the same number again (or scrolling) gives the weapon, `0` or backtick gives empty hands (`PlayerCarry.EmptyHands`, no item and no weapon).
- **Enemies:** `FacilityGenerator.SpawnEnemies` starts a `MonsterBudget` after the navmesh bake; the budget spawns network prefabs (made by `Editor/ProceduralFacilityBuilder`, which also builds the blocky stalker and brute bodies) through `FacilityGenerator.SpawnBudgetMonster`, at spots at least 45 m from every player. Budget power = 4 + 2.5 per level after the first (x the dev budget %), costs: chaser/slime/meatball 1, stalker/spider 2, brute 3, at most 3 + level awake (cap 8). Turrets, mines and the track grabbers are separate. Speeds: player walk 5.2, sprint x1.5 (`DevSettings.WalkSpeed`, saved under a new key); monsters are tuned relative to that. All ground monsters roam the whole map; turrets stay put; spiders return to their den between trips.
- **Darkness:** `FacilityGenerator.ApplyBrightness` sets the dark cave ambient and fog (scaled by the Esc cave brightness slider); the mech lamp (L, `PlayerGear`) is the main light.

## Unity Tools menu (Editor folder)

- `Tools > Get Latest Update` / `Save Progress` (`GitTools`): pull/commit without git commands.
- `Tools > Try Test Build` / `Back To Main` (`GitTools`, `TestBuildTools`): old test-branch switch (no longer used; all work goes on main).
- `Tools > Build Two Floor Facility` (`ProceduralFacilityBuilder`): rebuilds the game scene, prefabs and network setup.
- `Tools > Publish To Itch` (`ItchPublisher`), `Tools > Multiplayer Test > ...` (second player builds), `Tools > Fix Pink Materials In Builds` (`ShaderSafety`), run counter tools (`RunCounterMenu`).

## Branches

`main` is what Luc plays and publishes. Since 2026-12-12 all work goes straight to main (the `test` branch is retired).
Keep this file up to date when adding or moving code.
