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

## v1.4 boss adaptation

The three boss prefabs reuse the above CC0 skeletons, weapons and animation controllers with adjusted scale and colliders. The arena reuses the CC0 dungeon walls, pillars, floors and torches. Camera choreography, danger circles, pooled projectiles and impact flashes are created by game code; no additional external art pack or movie was acquired.

## Dungeonbound audio

- Original synthesized sound effects and three ambient loops live in `Assets/Resources/DungeonAudio`. The project source contains `SourceAssets/generate_dungeon_audio.py` to regenerate the WAV files with Python and NumPy.
- Enemy arrival, the boss gate, boss defeat and the return portal opening also use sounds synthesized in game code.
- The four weapon shots use the recordings carried over from FirstPersonShooter_v1.1. No external audio pack was added for this update.
