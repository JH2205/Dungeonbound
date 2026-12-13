# Asset credits

## KayKit Dungeon Remastered 1.0

- Creator: Kay Lousberg
- Official pack: https://kaylousberg.itch.io/kaykit-dungeon-pack
- Source repository: https://github.com/KayKit-Game-Assets/KayKit-Dungeon-Remastered-1.0
- License: CC0 1.0 Universal
- Included source files: `Assets/Art/KayKitDungeon`
- Original license: `Assets/Art/KayKitDungeon/LICENSE.txt`
- Adaptation: selected FBX models, URP atlas material, scene placement and collider setup. Source FBX files are unchanged.

## KayKit Character Pack: Skeletons 1.0

- Creator: Kay Lousberg
- Official pack: https://kaylousberg.itch.io/kaykit-skeletons
- Source repository: https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Skeletons-1.0
- License: CC0 1.0 Universal
- Included source files: `Assets/Art/KayKitSkeletons`
- Original license: `Assets/Art/KayKitSkeletons/LICENSE.txt`
- Adaptation: four character models, URP atlas material, animation controllers, enemy and merchant placement. Source FBX files are unchanged.
- No paid Extra or Source tier assets are included.

## Noto Sans CJK KR

- Creator: Noto project / font authors named in the license
- Source: https://github.com/notofonts/noto-cjk
- License: SIL Open Font License 1.1
- Included font: `Assets/Fonts/NotoSansCJKkr-Regular.otf`
- Original license: `Assets/Fonts/OFL.txt`
- Adaptation: TextMesh Pro dynamic font asset for Korean HUD, menus and signs. Source font is unchanged.

## Quaternius Toon Shooter Game Kit

- Creator: Quaternius
- Official pack: https://quaternius.com/packs/toonshootergamekit.html
- Creator's distribution: https://poly.pizza/bundle/Toon-Shooter-Game-Kit-qraiSXoAru
- License: CC0 1.0 Universal — https://creativecommons.org/publicdomain/zero/1.0/
- Included models: Pistol, Shotgun, Smg, Sniper, Ak47, in `Assets/Art/ToonShooter`
- These are the unchanged GLB source files already used in the user's FirstPersonShooter_AssetEdition. Original acquisition metadata is retained in `SourceAssets/*-source.json`.
- Adaptation: URP materials, first-person placement, barrel alignment, muzzle markers, enemy weapon visuals.
- Importer: Unity glTFast package 6.20.0.

The original project's gameplay code, audio and settings were carried over from the user's FirstPersonShooter_v1.1. These are not reclassified as CC0 by this document.

## Interface graphics

- Kenney, [UI Pack - Adventure](https://kenney.nl/assets/ui-pack-adventure), CC0 1.0 Universal. The creator's [OpenGameArt release](https://opengameart.org/content/ui-pack-adventure) supplied the metal frame, blueprint grid, jewel, star and close mark. The original license is in `SourceAssets/Kenney-Adventure-UI-License.txt`.
- The four weapon portraits are rendered from the Quaternius Toon Shooter models listed above. The imported UI pieces and the rendered PNGs are in `Assets/Resources/Interface`.

## v1.4 boss adaptation

The three boss prefabs reuse the above CC0 skeletons, weapons and animation controllers with adjusted scale and colliders. The arena reuses the CC0 dungeon walls, pillars, floors and torches. Camera choreography, danger circles, pooled projectiles and impact flashes are created by game code; no additional external art pack or movie was acquired.

## Scenery for Fungal Cave and Flooded Crypt

All six imported models are CC0 1.0 Universal. They are installed in `Assets/Resources/DungeonScenery`.

| Project model | Creator and original listing | Distributed source |
|---|---|---|
| CaveBoulder, CavePlant | Kenney, [Nature Kit](https://kenney.nl/assets/nature-kit) | [tactical-slash third-party asset credits](https://github.com/sion-rgb/tactical-slash/blob/8bf8d835cb7afa7cb3f4d893b0966c6b4e9b7727/THIRD_PARTY_ASSETS.md) |
| CaveMushroom | Quaternius, [Mushroom](https://poly.pizza/m/db1tjMhmiA) | [the-lost-storm asset credits](https://github.com/marginsystems/the-lost-storm/blob/107904bc49c51b132d65ac4e759a84fb97b9a3e0/ASSETS.md) |
| CaveShelf | Quaternius, [Mushroom Laetiporus](https://poly.pizza/m/mxDOl0n6zt) | [the-lost-storm asset credits](https://github.com/marginsystems/the-lost-storm/blob/107904bc49c51b132d65ac4e759a84fb97b9a3e0/ASSETS.md) |
| CryptUrn, CryptUrnSquare | Kenney, [Graveyard Kit 5.0](https://kenney.nl/assets/graveyard-kit) | [the-lost-storm asset credits](https://github.com/marginsystems/the-lost-storm/blob/107904bc49c51b132d65ac4e759a84fb97b9a3e0/ASSETS.md) |

The redistributed GLBs include their documented scale and material changes. Four models were repacked as plain GLBs for Unity. Mesh compression was decoded and embedded WebP textures were converted to PNG. Dungeonbound applies scale, placement, tint, and collision where appropriate. The original Graveyard Kit license notice is in `SourceAssets/DungeonScenery/Kenney-Graveyard-Kit.txt`.

## Desert, jungle and ash scenery

The three models are by Kenney and released under [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/). They come from the [Kenney Nature Kit](https://kenney.nl/assets/nature-kit) via the [credited asset mirror](https://github.com/syuhei176/ai-game-assets#environment-kenney-cc0).

| File in `Assets/Resources/DungeonScenery` | Original model |
|---|---|
| `RegionPalm.glb` | `tree_palm.glb` |
| `RegionCanopy.glb` | `tree_oak.glb` |
| `RegionSandstone.glb` | `rock_large.glb` |

Dungeonbound scales and places these models at runtime, recolors the foliage and gives the desert and ash rock different tints.

## Regional enemies

- Creator and license: Kay Lousberg, [KayKit Character Pack: Adventurers 1.0](https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0), CC0 1.0 Universal.
- Source revision: [672074b](https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0/tree/672074b73ba276876a19e8816ecdc5241817ab47/addons/kaykit_character_pack_adventures/Characters/gltf).
- Files: Barbarian.glb, Mage.glb and Knight.glb in `Assets/Resources/RegionalEnemies`. The original notice is in `SourceAssets/KayKit-Adventurers-License.txt`.
- The GLBs keep the character textures, apparel, aiming and four directional movement clips. Unused weapon meshes and animation data were removed. The existing hooded rogue is reused without its prop weapons and is tinted at runtime.

## Ashen Wyvern

- Model and wing animations: Quaternius, [Dragon Evolved](https://poly.pizza/m/LlwD0QNUPj) from the [Ultimate Monsters Bundle](https://poly.pizza/bundle/Ultimate-Monsters-Bundle-5oyGWAmOB6).
- License: CC0 1.0 Universal.
- File: `Assets/Resources/BossVisuals/AshenWyvern.glb`.
- Redistribution source: [space-ship asset credits](https://github.com/crisleyhguimaraes/space-ship/blob/c53b865c698d201fae129640f0a14f98f37e081b/docs/ASSETS.md).
- Meshopt buffers were decoded for Unity import. The original idle and fast flight clips are retained. Dungeonbound implements the flight path, timing, attack effects, and collision.

## Blackiron Colossus and the Fallen Foundry

The colossus and its arena reuse the already included `CaveBoulder` geometry from [Kenney Nature Kit](https://kenney.nl/assets/nature-kit), CC0 1.0 Universal. Dungeonbound assembles and tints that geometry and creates the iron plates, fissures, arm poses, colliders, and architectural inlays.

## Vault Mimic, Drowned Angler, Ash Twins, Crypt Wraith and Fossil Beast

The models, animations and original textures listed here are CC0 1.0 Universal.

| Boss | Source and changes |
|---|---|
| Vault Mimic | Quaternius [Mimic](https://poly.pizza/m/B8HrWzkuNp), imported as `BossVisuals/VaultMimic.glb`. The original geometry and texture atlas are used. The upper jaw has a separate pivot, and the two original leg meshes are weighted to hip, knee and ankle joints for the entrance walk. |
| Drowned Angler | Quaternius [Anglerfish](https://poly.pizza/m/MRjSlwCjHM), imported as `BossVisuals/Anglerfish.glb` with the original swim and attack animations. |
| Ash Twins | Kay Lousberg [Rogue_Hooded](https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0/blob/main/addons/kaykit_character_pack_adventures/Characters/gltf/Rogue_Hooded.glb) from [KayKit Adventurers](https://kaylousberg.itch.io/kaykit-adventurers). The character includes the knife and crossbow. Dungeonbound recolors the cloth atlas in `RogueCrimson.png` and `RogueIvory.png`. |
| Crypt Wraith | Quaternius [Ghost](https://poly.pizza/m/Iip30bDHmu) from the Ultimate Monsters Bundle. The animated `CryptGhost.glb` is mirrored by [WarpTracker, asset credits](https://github.com/ilrein/warptracker/blob/main/ASSETS.md). |
| Fossil Beast | Quaternius [T-Rex](https://poly.pizza/m/UYtneO5FpF) from the Animated Dinosaur Bundle, imported as `BossVisuals/Tyrannosaur.glb` with the original movement, attack and defeat animations. |

The anglerfish and T-Rex source files are mirrored by [Quaternius Showcase, asset licenses](https://github.com/trebeljahr/quaternius-showcase/blob/main/LICENSES.md). The mesh, joint and animation scales were normalized for Unity import. Dungeonbound tints the T-Rex to match the fossil arena.

## Dungeonbound audio

The music and effect sources below are published under [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/). Dungeonbound stores the music as streaming Ogg Vorbis loops and the short effects as WAV clips.

| Use | Original source | Edit |
|---|---|---|
| Ember Hub | congusbongus, [Cathedral in the forest (ambient loop)](https://opengameart.org/content/cathedral-in-the-forest-ambient-loop) | Leveled the original stereo track and blended the loop seam |
| Ruins | TAD, [Treasure Hunter](https://opengameart.org/content/treasure-hunter) | Leveled the orchestral exploration track and blended the loop seam |
| Dry River | yd, [Desert theme](https://opengameart.org/content/desert-theme) | Trimmed the opening and ending silence, matched volume and blended the stereo loop seam |
| Jungle Temple | Bo Jingles and TAD, [Unexplored Expansion](https://opengameart.org/content/unexplored-expansion) | Matched volume and blended the stereo loop seam |
| Basalt Quarry | Kistol, [Glutton](https://opengameart.org/content/glutton) | Trimmed the ending fade, matched volume and blended the stereo loop seam |
| Bosses at depths 1–9 | Juhani Junkala, [Epic Boss Battle (Seamlessly Looping)](https://opengameart.org/content/boss-battle-music) | Leveled the original stereo loop |
| Depth 10 | skrjablin, [The Final Battle](https://opengameart.org/content/the-final-battle) | Started at the combat section and blended the loop seam |
| Footsteps, impacts, movement, items and UI | Kenney, [Impact Sounds](https://kenney.nl/assets/impact-sounds), [RPG Audio](https://kenney.nl/assets/rpg-audio) and [Interface Sounds](https://kenney.nl/assets/interface-sounds) | Trimmed and layered stone, body, metal, cloth and interaction sounds |
| Enemy arrival, boss cues, portal and explosions | Kenney, [Sci-fi Sounds](https://kenney.nl/assets/sci-fi-sounds), Impact Sounds and RPG Audio | Layered low-frequency blasts, mechanical sounds and force fields |
| Reloads | Brian MacIntosh (BMacZero), [Gun Reload Sound Effects](https://opengameart.org/content/gun-reload-sound-effects), and Kenney, RPG Audio | Used `clipload1.wav`, `clipload2.wav` and `metalLatch` for the magazine cues |
| Pistol and machine gun | Ben Jaszczak, Brian Nelson, Kevin Heras and Matthew Nanney, [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library) | Edited takes A_34P and P_16P. The isolated machine gun shot fits the fire interval. |

The Kenney samples were obtained from the archives listed in [Open Game SFX Index](https://github.com/Mcamento8/open-game-sfx-index/blob/main/SOURCES.md). The pistol and machine gun takes were obtained from [FPS Asset Kit](https://github.com/petroulacl/fps-asset-kit). The previous synthesized mix can be rendered for comparison with `SourceAssets/generate_dungeon_audio.py` into `Validation/legacy-audio`.

The shotgun and sniper use the recordings inherited from the original project, `Assets/Audio/Shotgun.mp3` and `Assets/Audio/Sniper.mp3`. The original-project licensing note above applies to both files.
