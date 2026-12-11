# NinjaSlayer Asset Manifest

This manifest records the asset conventions used by the mod. Confirmed temporary art reuse is tracked separately in the machine-readable `Docs/placeholder-assets.json` inventory.

## FMOD Bank

Runtime FMOD exports live at:

- `NinjaSlayer/audio/fmod/NinjaSlayer.bank`
- `NinjaSlayer/audio/fmod/GUIDs.txt`

Source WAV files and FMOD Studio project files are development inputs and are not loaded directly by the game.

## Character Images

### Character Selection Poster

`NinjaSlayer/art/character_select/` contains the approved original-composition
official front portrait, shared vermilion Spine background, and preserved manga
portrait/hand animation. The official portrait is the default; the persistent
`MangaSelectPortraitEnabled` appearance option defaults to false.
Scarf rotation amplitude is increased (2.5x); progressive extension is shortened
from 420 to 140 source pixels, preserving the original canvas-space width envelope
and fixed collar contact. Texture, UVs, topology, weights and body animation are
preserved. The front portrait is uniformly enlarged 10% about
the 1920x1080 screen's right-center anchor, moved 50 screen pixels left, then
reduced 5% about bottom-center (960,1080) and moved right 42 screen pixels.
Final scene scale is 0.956175, position (1052.18409092,36.76727273).
The final reduction retains the same scarf mesh/length and animation.
Vanilla Ironclad `ash2` and
`ash3` particles render in front of the portrait, with their original parameters.
`SOURCE.json` records source/output hashes; `tools/character-select/` contains the
deterministic importer and verification workflow. This is source integration,
not a local installation or publication.

### Architect Death Track

`NinjaSlayer/animations/architect/architect.spskel` preserves the native Spine
4.2.43 skeleton, skins, weighted meshes and eight original animations, and appends
the 0.9-second `ninjaslayer_soft_death` track. Runtime uses the original atlas
resource. `tools/architect-spine/author.mjs` authors the additional bone curves and weighted cloth deforms
using the matching pinned Spine runtime at build time; no runtime bone solver is
used for the collapse.

The source imported resource is
`.godot/imported/architect.skel-445839f36d2cd881c23a23af001a18d8.spskel`
(105,842 bytes, SHA-256
`ceeb9dd6ec98ef1f60016d5cc7bf6f3941416c33504f4c2d42bb9723ea4570ea`).
The source bytes are unchanged apart from the animation count at offset 48,506.
Output SHA-256:
`ad1dc090912f5fb09272346123da95a2a080bc48254b71cbe9ed931da306d19d`.
`NinjaSlayer/animations/architect/SOURCE.json` records the source and export metadata.

### Ninja Slayer

The character scene uses these namespaced resources:

- `NinjaSlayer/images/characters/ninja_slayer/idle/NinjaSlayer_idle_0001.png` through `NinjaSlayer_idle_0022.png` at 24 fps
- `NinjaSlayer/images/characters/ninja_slayer/kill_idle/NinjaSlayer_kill_idle_0001.png` through `NinjaSlayer_kill_idle_0022.png` at 24 fps
- `NinjaSlayer/images/characters/ninja_slayer/naraku_idle/NinjaSlayer_naraku_idle_0001.png` through `NinjaSlayer_naraku_idle_0022.png` at 24 fps
- `NinjaSlayer/images/characters/ninja_slayer/attack/attack_0001.png`
- `NinjaSlayer/images/characters/ninja_slayer/cast/cast_0001.png`
- `NinjaSlayer/images/characters/ninja_slayer/dead/dead_0001.png`
- `NinjaSlayer/images/characters/ninja_slayer/relaxed/relaxed_0001.png`
- `NinjaSlayer/images/characters/ninja_slayer/naraku.png`
- `NinjaSlayer/scenes/creature_visuals/ninja_slayer.tscn`

Normal, Naraku, fully released Naraku, and One Body One Soul body resources and presentation policies are centralized in `Content/NinjaSlayerFormPresentation.cs`.

The normal `idle` sequence is the accepted `nin-static/runtime-24fps` output from the
`ninja-slayer-idle-mask-states-v5-hd-scarf` batch. The left-facing `kill_idle` sequence keeps those
exact HD body and scarf pixels and replaces only the shared `98x98` mask region with the accepted
static Kill mask from `ninja-slayer-idle-mask-states-v3`. The replacement contains `7,861` RGB
pixels, changes no Alpha, and leaves every pixel outside `x=1474..1571, y=310..407` untouched.
Both sequences remain `1800x1080`; the combat scene continues to render them at Scale `0.33`.

The semi-Naraku `naraku_idle` sequence is the accepted `runtime-22-frame-sequence` output from the
`ninja-slayer-semi-naraku-unified-upper-body-v3-true-smoke-alpha-fix-v3` batch. Its `2100x1080`
frames retain the existing centered overlay canvas and synchronized 22-frame timing; the wider
canvas contains the extended scarf and smoke while the body remains aligned to the normal form's
size, center, and foot baseline through the unchanged source Sprite transform.

Use `NinjaSlayer/images/characters/ninja_slayer/` for future character UI replacements.

Ninja Slayer's Shuriken Orb and thrown projectile use
`NinjaSlayer/images/projectiles/ninja_slayer_shuriken.png`, copied without pixel changes from
`06_shuriken_transparent_crop.png`. The source is a `355x355` RGBA image with visible Alpha bounds
`x=6..348, y=6..348`; SHA-256 `64E3C2B46E765EFE5E2FD4A957DFD2C44BB538B4EE2EFAD933C666BC45A4AAA0`.
The orb scene renders the unchanged gray body at about 60px with a procedural additive `#FFB300`
edge glow, activation ring, and sparks; it does not add another bitmap or a character-body anchor.

## Merchant Character Image

`NinjaSlayer/images/characters/ninja_slayer/merchant/ninja_slayer_merchant_source_cutout.png`
is a `620x770 RGBA` composite of the rightmost character from the user-provided
`pic_chara_01__wayback_20150315051433_ALRAEUTINJ.png` (source SHA-256
`9735681BA87301EE464E315C69C5E826CB355D43CFA6670037BD28E46173A6F5`).
The connected subject occupies source bounds `x=331..829, y=25..724`; its original
pixels are mirrored to the existing shop-facing direction and placed at `(30,12)`.
No original figure pixels are rescaled during compositing.

The shadow uses the STS2 `0.111.0` merchant Ironclad atlas region
`animations/merchant/ironclad/ironclad_shop.png`, `x=402, y=230, w=460, h=87`.
Its black Alpha brush is resized to `390x56` under both feet; a `245x42` copy at
42% Alpha extends beneath the low scarf. Layers combine by maximum Alpha, capped
by the native peak `101`, replacing the previous opaque Photoshop ellipse.
The runtime Scale is `0.8`, Position `(0,-240.8)`: lowest foot Y is `20px`,
hood top approximately `-472.8px`, about `17px` above the native Ironclad mask top
in its `relaxed_loop` setup sample at scene Scale `0.47`. The scarf is excluded
from the height comparison. Final PNG SHA-256:
`2B5C386C3B6F1565871F0A20FFC11ED433A9D3E1108660E12B1178EB46CDF6A0`.

## Combat Shadow Images

All custom ground shadows are project-local `510x96 RGBA` textures under
`NinjaSlayer/images/shadows/`. Their visible RGB is pure black, and runtime code does not load the
original atlas or use a Shader. Alpha bounds are recorded per texture because Koki's upper contour
and Sawatari's asymmetric cloak projection intentionally use different authored margins.

The hand-painted Alpha references were cropped from the recovered STS2 `0.110.0` atlases:

- Ironclad: `animations/characters/ironclad/ironclad.png`, `x=200, y=119, w=226, h=42`, Alpha max `101`
- Silent: `animations/characters/silent/silent.png`, `x=392, y=459, w=220, h=62`, Alpha max `100`
- Defect: `animations/characters/defect/defect.png`, `x=2, y=440, w=344, h=81`, Alpha max `89`
- Regent: `animations/characters/regent/regent.png`, `x=414, y=134, w=262, h=62`, Alpha max `68`

The final textures use only crops, affine resizing,
mirroring, contour trimming, and layered Alpha adjustment of those original brush masks. All
grounded shadows except Yukano match Ironclad's authored Alpha distribution. Yukano keeps a light
projection beneath the raised left leg while its grounded right-foot core uses the Ironclad
distribution:

- `ninja_slayer_shadow.png`: Ironclad-derived; Alpha bounds `x=4..505, y=1..94`; SHA-256 `067BA2089D131AD13C87C69E9156E6246CA8ADAB30FC187B1B4452C30CB59C96`
- `yamoto_koki_shadow.png`: Silent-derived with the upper-right rise trimmed; Alpha bounds `x=4..505, y=8..94`; SHA-256 `8724E9FED9759656F9C1C9145523FBEF79DDF3C222F1BBE1B72CC24D89966358`
- `dark_ninja_standing_shadow.png`: Ironclad-derived; Alpha bounds `x=4..505, y=1..94`; SHA-256 `1F3E6D12A38C2EE1EC3639A7387498876FBE636C5144E459CBE64C8137780BCB`
- `dark_ninja_combat_shadow.png`: Defect and Ironclad-derived; Alpha bounds `x=4..505, y=1..94`; SHA-256 `0B8FC40D35064CBC945A0166015C822FB91ED9CE1995B68CB1363EB93EC4211A`
- `sawatari_shadow.png`: Ironclad-calibrated Silent foot core plus a low-Alpha Regent cloak projection; Alpha bounds `x=94..505, y=1..94`; SHA-256 `D83C9F959B9B414A37486B8FC4AD21B30A95B7B2C9346D3B386106C4EAF09A8C`
- `yukano_shadow.png`: lighter Silent and Regent-derived projection with an Ironclad-calibrated grounded right-foot core; Alpha bounds `x=4..505, y=1..94`; SHA-256 `467657682D76BC8224FC405704C6A4D894CF2046148E69631408B5041CEE37CE`

Idle footprint calibration uses the current character textures and scene scales, not weapon bounds.
Ninja Slayer uses horizontal shadow scale `0.39`; Koki retains `0.29` and its `13.5px` pivot.
Dark Ninja standing uses center X `3px`, scale `0.39x0.245`; combat uses X `5px`,
scale `0.57x0.275`. Sawatari uses X `-2px`, scale `0.46x0.27` to include the low cloak
in the existing lighter brush layer. Yukano uses X `38px`, scale `0.299x0.262`, retaining
the darker grounded-foot side. All retain the `-20.625px` shadow center line and unchanged PNGs.
Separate `GroundContact` markers retain the previous rotation references; animated shadow
geometry never feeds back into body pivots or the fire-wall's initial layout measurement.

Dynamic action proportions are sampled from the STS2 `0.111.0` Ironclad Spine `4.2.43`
shadow bone: Attack `1.2475132x0.7855182`, heavy `1.0878955x1.0878956`,
cast `0.9755064x1`, hurt `0.92226x1`; the final death key uses
`1.6093761x1.7040393` and `34.2089deg` shear. These proportions are adapted to the
existing Mod action phases, not used to change their timings. Ground support under free
rotation uses authored solid-body contours; pillar spin and altitude use restrained procedural
interpolation, not copied native timelines or literal human-shaped projection. The referenced
Spine files used for these shadow references remain external research inputs and are not included in the Mod.

## Card Images

Card metadata is centralized in `NinjaSlayerCardSpec`. A card without an asset alias resolves to `NinjaSlayer/images/cards/{ClassName}.png`; an explicit `AssetName` resolves to the named shared portrait.

The foundational shared portraits include:

- `BlockCard.png`
- `BrewTea.png`
- `BurningCard.png`
- `ChadoCard.png`
- `Chop.png`
- `ComboFist.png`
- `IrcTerminal.png`
- `KarateFinish.png`
- `KarateStraight.png`
- `ShurikenBarrage.png`
- `ShurikenSpread.png`
- `ShurikenThrow.png`

New cards should use a `{ClassName}.png`. Temporary aliases must also be recorded in `Docs/placeholder-assets.json`; replacing an alias with dedicated art requires removing both its `AssetName` and inventory entry.

The active Redesign reward pool keeps a one-to-one portrait mapping. Approved reuse from retired models is explicit: `BS1260Kick` uses `RedBlackFlame.png`, `Stillness` uses `Meditation.png`, `BladePrep` uses `ShurikenCard.png`, `Kindle` uses `ImpureFlame.png`, `EmptyShurikenRedesignV1` uses `SmokeRead.png`, `Meditation` uses `ColdBrew.png`, `BlackFlameInferno` uses `BloodTears.png`, `DevourFlame` uses `AssassinationFist.png`, and `Relentless` uses `IHit.png`. `FinisherRedesignV1` reuses the retired `PunchRedesignV1` portrait `ComboFist.png`; `HellTornado` restores the archived `HellTornado.png` portrait. `BlackFlame` uses the old status portrait `BurningCard.png`; the erroneous `BlackFlame.png` One Body One Soul form portrait and its import metadata are intentionally deleted. These are final mappings, not outstanding placeholder aliases.

Standard card portraits use `1000x760` and Ancient card portraits use `606x852`. `KarateStraight.png` remains at its restored source size of `1438x1093`, and the unchanged Shuriken Token `ShurikenCard.png` remains at `1439x1093`, as explicit source-art exceptions.

## Relic, Potion, Ancient, And Enchantment Images

Relic assets live in `NinjaSlayer/images/relics/` and use `{RelicClassName}.png`, `{RelicClassName}_outline.png`, and `{RelicClassName}_large.png`. Potion assets live in `NinjaSlayer/images/potions/` and use `{PotionClassName}.png` plus `{PotionClassName}_outline.png`.

All current relic classes use dedicated class-name icon sets.

`OrganicMatchaPotion.png`, `ZbrAmpoulePotion.png`, and `NinpouSmokeBombPotion.png` are dedicated `256x256` transparent flat-cartoon potion icons in `NinjaSlayer/images/potions/`, paired with `OrganicMatchaPotion_outline.png`, `ZbrAmpoulePotion_outline.png`, and `NinpouSmokeBombPotion_outline.png` pure-white `256x256` silhouettes.

Nancy Lee uses dedicated Ancient presentation assets:

- `NinjaSlayer/images/ancients/nancy_lee.png` at `1920x1080`
- `NinjaSlayer/images/ancients/NancyLeeMapIcon.png` and `NancyLeeMapIcon_outline.png` at `278x278`
- `NinjaSlayer/images/ancients/NancyLeeRunHistoryIcon.png` and `NancyLeeRunHistoryIcon_outline.png` at `128x128`

Her authoritative identity sheet is archived at `../art-production/output/ancillary-art/references/NancyLee-character-reference.webp`; generated Nancy assets preserve its blonde high bun, long side lock, paired dark hair sticks, cyan eyes, and black/navy armored ninja suit with cyan piping.

`NinjaSlayer/images/enchantments/BlackFlameEnchantment.png` is a dedicated `64x64` transparent icon using the same black and vivid-violet Naraku palette.

## Power Icons

Power icons resolve through `Content/NinjaSlayerPowerAssets.For(...)` from `NinjaSlayer/images/powers/{PowerClassName}.png`. Every concrete mod Power class has a dedicated 256x256 transparent PNG; no shared fallback icon remains. `DarkCounterPower.png` is the dedicated Iai icon.

## Monster And Event Images

Dark Ninja uses two dedicated full-body poses on the same `733x649` transparent combat canvas:

- `NinjaSlayer/images/monsters/dark_ninja_standing.png` is the complete standing pose used by the Glory event and the first player turn.
- `NinjaSlayer/images/monsters/dark_ninja.png` is the combat pose used after Dark Ninja begins its first move.

`NinjaSlayer/images/monsters/dark_ninja_blade_glow.png` is the project-local white additive mask used to reveal the curved blade charge from the blade base to the tip.

Dark Strike uses two project-local, pixel-aligned presentation layers derived from that same image:

- `NinjaSlayer/images/monsters/dark_ninja_character.png`
- `NinjaSlayer/images/monsters/dark_ninja_sword.png` (blade-only cutout, no hilt)

Both layers remain `733x649`, share the full image origin, and recombine without an alignment offset. Runtime combat code must load these project resources rather than the external cutout workspace.

Forest Sawatari currently uses `NinjaSlayer/images/monsters/sawatari.png`, a `461x537` transparent empty-hand standing placeholder with SHA-256 `359d03b2bef5eaeedfe6f7596eb2ed2938fe2c9f81f8bb3e504a7da73d832f20`. Both ally and enemy presentations use this one left-facing source; the ally is flipped at runtime. The event text intentionally retains the planned bamboo spear, firearm, and trap choreography until the final combat visuals replace this placeholder.

Yukano uses the complete character images that already include the yellow bow:

- `NinjaSlayer/images/monsters/yukano_closed.png` is the default `1074x1245` combat portrait, SHA-256 `B43A1D01B7623FD8666BA884DD56D02DDFDF5074C8BAA739F560463C7F3CBF1E`.
- `NinjaSlayer/images/monsters/yukano_open.png` is the same-size speaking portrait, SHA-256 `EA0F26DCFE68767C4005511B97046F69B15A983C2E0A57700DA3245DBA5E5426`.
- `NinjaSlayer/images/events/the_crooked_torii_event.png` is the closed-mouth `1920x1080` event portrait, SHA-256 `E78C69F27FCFC9289DAE44E51D2A749839AC05B2506441A4F5F31B98489DEE91`.
- `NinjaSlayer/images/projectiles/yukano_red_shuriken.png` is the `209x208` shared combat and relic source, SHA-256 `0DBAE503153C90FF949DFC4AC8019596310233A4B061AD28F6D4121D522EEF24`.

`ToriiPactRelic.png`, `ToriiPactRelic_large.png`, and `ToriiPactRelic_outline.png` are centered standard-size derivatives of that red shuriken. Yukano's arrow is loaded at runtime from the host's `CrossbowRubyRaider` `arrow` atlas region; the original game atlas is not copied into the Mod.

## User-selected Krea 2 card art (2026-11-09)

The user completed the 93-card gallery and explicitly requested installation. The merged selection applies 61 exact selected PNGs and retains 32 existing images, including the user's explicit overrides of candidate QA. Original dimensions are preserved. `FocusedBlows` uses `RightUppercut.png`; `LowUppercut` uses `LeftUppercut.png`, following their existing `CardAssetProfile` mappings.

Selection provenance, per-card source/destination hashes, backups and installation verification are stored in `../art-production/output/krea2-handpainted-revision-20261103/integration-20261109/`. The source manifest is `plan.json`, frozen user choices are `user-choices.snapshot.json`, and the installed-art receipt is `deployment-receipt.json`. The installed resource pack is patched only for these card imports/textures; its other resources and the installed DLLs are preserved.

## Tile-Breaking Punch selected art (2026-11-15)

`NinjaSlayer/images/cards/TileBreakingPunch.png` is the exact 1000×760 RGB PNG selected by the user as green variant B, SHA-256 `b8121f27f7fa3cf5850c0a92295b01cbf1a18f5bb6ee9a6c45a161ab499cad41`. Source: `../art-production/output/krea2-tile-breaking-punch-green-20261115/results/TileBreakingPunch/b/attempt-1.png`; selection and integration evidence remain in that run. The Krea 2 image uses emerald ceramic fragments, an orange-red impact crescent and ivory highlights, with no visible body or fist. The serialized card `TileBreakingPunch` uses this texture. `LetGo` (舍念, formerly `Discern`) uses the unchanged original `LetGo.png`.

The user also requested alignment of the remaining renamed cards. Existing image bytes and Godot import UIDs are preserved: `ReadyShuriken.png` → `OnGuard.png`, `Resilience.png` → `TurningPoint.png`, `Endurance.png` → `Flurry.png`, `RightUppercut.png` → `BreakthroughBlow.png`, `LeftUppercut.png` → `LowUppercut.png`, and the power icon `ResiliencePower.png` → `TurningPointPower.png`. These supersede the earlier gallery mappings above. The explicit portrait overrides are removed; every active card now uses its class name for its portrait. `KillingIntent` and its power and resources retain their original names at the user's request. Hashes and original files are recorded under `integration/id-alignment.json` and `integration/backup/id-alignment/` in the selected art run.

## Stable Aim compatibility (2026-11-15)

`NinjaSlayer/images/powers/BladeSweepPower.png` is the unmodified 256×256 native `res://images/powers/aim_power.png` from the 0.113.0 host pack, SHA-256 `92DF551AD4438A60548363D0C21632B98FBE2FBC8A0B743ED84E8BFA8AF8F38A`. Stable retains Blade Sweep's serialized power ID for its Aim equivalent; preview uses the native Aim model and icon.

## Naraku temporary HP

`NinjaSlayer/images/ui/naraku_temp_hp.png` is the original 64×64 StSLib Temp HP heart (`tempHP.png`), SHA-256 `0555B89F458E8FF74C3877D1E78C97C8A583B61FAC822FFA1A82EEFF1C0F7DBC`. Source: `https://github.com/kiooeht/StSLib/blob/master/src/main/resources/stslibResources/images/tempHP.png`. The Downfall/崩坠 Temp HP presentation uses this StSLib asset with a gold tint; NinjaSlayer uses white modulation and a white native health-bar outline. The independent number does not extend the native HP bar. The MIT notice is stored beside the image in `naraku_temp_hp.LICENSE.txt` and included in the exported pack.

## Architect resources for 0.113.1 (2026-11-15)

The preview skeleton is rebuilt from the installed 0.113.1 pack with `tools/architect-spine/author.mjs`, preserving its six original animation tracks and appending the existing death retarget. Stable retains the prior private skeleton as `architect-stable.spskel`; `SOURCE-stable.json` and `SOURCE.json` record their separate source/output hashes. The owning presentation selects the matching resource at compile time.
