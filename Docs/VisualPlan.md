# Canyon Rex Dash — Phase 1: Project Inspection & Visual Plan

## 1. Inspection results

| Item | Finding |
|---|---|
| Engine | Unity **6000.7.0f1** |
| Render pipeline | URP 17.7 — `Mobile_RPAsset` + `PC_RPAsset`, Universal (3D) forward renderer |
| Input | Input System 6.7, *new input only* (`activeInputHandler: 1`) |
| UI | uGUI 2.7 (includes TextMeshPro) |
| Scenes | `Assets/Scenes/SampleScene.unity` — Main Camera, Directional Light, Global Volume only |
| Scripts | None (only the template's `TutorialInfo/Readme` editor code) |
| Art / audio | None |
| Monetization / settings | None |
| Application ID | `com.UnityTechnologies.URPBlank` (template default — **not changed**; replace before Play Store release) |
| Android | Min SDK 26, IL2CPP |
| Version control | None |

**Conclusion:** this is an empty URP template, so there is no existing gameplay to preserve. The game is built new in a self-contained folder (`Assets/_CanyonRexDash/`) and leaves the template files alone.

## 2. Rendering approach: real 3D, side-on 2.5D presentation

**Recommendation:** use stylized low-poly **3D models** in URP with a side-on perspective camera. Don't use 2D sprite sheets.

Why:
- Soft real-time shadows, rim light, depth fog and true parallax come from the engine; with sprites they'd have to be painted into every frame.
- One rigged model provides all 8 animations through an Animator state machine, keeping proportions consistent across them (a common problem with sprite sheets).
- Time-of-day variants (morning, sunset, night) only need relighting and a palette swap. Sprites would need every asset redrawn three times.

**Performance strategy (mobile):**
- **Palette-texture workflow:** every model UV-maps onto one shared 256×16 gradient atlas, so all world props use 1–3 materials. This keeps the SRP Batcher and GPU instancing effective and allows very few draw calls.
- **A custom URP toon-lit shader** (`CanyonRexDash/ToonLit`, hand-written HLSL rather than Shader Graph so it can be authored and verified outside the Editor): 2-band ramp, soft shadow tint (warm purple, never black), and a fresnel rim highlight.
- **One directional light** with soft shadows (1024 px, ~35 m distance, 1 cascade) on Mobile.
- **A blob shadow under the rex:** a decal quad that shrinks and fades with jump height, as the brief requires. Real shadows are used for scenery only.
- **Post-processing:** Bloom (low), tonemapping (Neutral), vignette (subtle). Mobile gets a cheaper volume profile.

## 3. Art bible

1. **Style:** "Sun-baked toon canyon: chunky rounded low-poly shapes, 2-band soft shading, warm rim light, everything slightly squishy."
2. **Palette:** a single source, `Palette` ScriptableObject (one asset per time of day).

| Role | Morning | Sunset | Night |
|---|---|---|---|
| Sky top | `#4FA8E0` | `#5B4BA8` | `#1B2050` |
| Sky horizon | `#FFE1A8` | `#FF9E6B` | `#3F4A8A` |
| Far mountains | `#C98B7A` | `#9C5A78` | `#2E3466` |
| Sandstone | `#E08A4F` | `#D0663F` | `#5A4A78` |
| Sandstone shadow | `#B4583A` | `#8E3E3A` | `#3A2F58` |
| Ground sand | `#F2C27B` | `#E8A066` | `#6A6090` |
| Shadow tint | `#7A4E6B` | `#5E3460` | `#141838` |

Fixed across all times of day:

| Role | Color |
|---|---|
| Rex primary | `#2EC4B6` (teal) |
| Rex belly | `#F7E8B5` (cream) |
| Rex spots and claws | `#1E7F78` |
| Scarf | `#FF5D5D` |
| Cactus | `#5E9C2F` |
| Cactus flower | `#FF6F91` |
| Wood (hurdles) | `#A86B3C` |
| Coin / accent | `#FFC93C` |
| Gem | `#FF5DA2` |
| UI panel | `#FFF4E0` |
| UI button | `#FF8C42` with outline `#C2552B` |

The rex is teal, the opposite hue to the orange canyon, so the player always stands out. Obstacles are olive, brown or grey-violet so they never blend with the player or the sand.

3. **Mood:** "Low morning sun from behind the camera-left, warm key and cool sky bounce, dust motes in the light shafts."

## 4. Character: "Dash" the baby canyon rex (original design)

- **Silhouette:** oversized round head (≈40% of height), huge eyes, tiny arms, a thick tapered tail, a stubby leaf-shaped head crest, and a red explorer scarf.
- **Secondary motion:** the tail (3-bone spring chain), scarf tails (2 spring chains) and crest jiggle.

### Animation state machine

`RexStateMachine` (C#) owns the logic and pushes parameters to the Animator. Gameplay never reads animation state.

```
Idle ──play──▶ Run ◀────────────── Land
                │tap                 ▲ grounded
                ▼                    │
            Anticipation (≤50 ms, visual only — jump force applied same frame)
                ▼
              Jump ──vy<0──▶ Fall ──┘
 any ──hit──▶ Hit ──▶ GameOver        Run ──milestone──▶ Victory(additive upper body) ──▶ Run
```

- Input is never delayed. The jump impulse fires on the tap frame, and the anticipation crouch is a 2–3 frame squash blended onto the takeoff pose.
- Squash and stretch is a code-driven scale on a `Visual` child, stretching on takeoff and squashing on landing. Feet are kept planted on a run-cycle pivot.
- Assist features: coyote time (0.08 s), jump buffer (0.12 s), and variable jump height (releasing early cuts upward velocity ×0.5).

| Clip | Length | Loop | Notes |
|---|---|---|---|
| Idle | 2.0 s | yes | breathing, blink (separate eyelid blendshape), tail sway |
| Run | 0.45 s | yes | contact/passing poses; head bob counter to body |
| Jump (takeoff + rise) | 0.3 s | no | arms up, tail down |
| Fall | 0.4 s | yes | legs reaching, tail up |
| Land | 0.2 s | no | squash + dust |
| Hit | 0.35 s | no | head snaps back, eyes X/swirl texture swap |
| Victory | 1.2 s | no | hop + arm wiggle + spin |
| Game over | 1.0 s | no | dizzy topple, stars orbiting head |

**Fallback until the real model exists:** `ProceduralRexAnimator` drives a segmented placeholder rex built from tapered primitives in the palette colours, using the same state machine. It's labelled as a placeholder and is **not** finished art. Both animators implement `IRexAnimator`, so the rigged model drops in without code changes.

## 5. Environment and parallax

The player stays at x = 0 and the world scrolls. Each layer is a `ParallaxLayer` that runs a ring of recycled segments and moves at `speedFactor × gameSpeed`.

| Layer | Factor | Content | Z depth |
|---|---:|---|---:|
| Sky | 0% | gradient skybox material (palette-driven) + sun disc | ∞ |
| Distant mountains | 10% | silhouette mesas, fog-tinted | 120 |
| Clouds | 15% | puffy low-poly clouds, plus their own slow drift | 90 |
| Middle hills | 30% | layered sandstone formations, arches | 60 |
| Trees and scenery | 50% | Joshua-style trees, big rocks, bones | 30 |
| Ground | 100% | sand strip with stone inlays, track edge | 0 |
| Foreground | 110% | blurred pebbles, grass tufts, close cacti (camera side) | −4 |

- **Seamless looping:** each layer holds N tile segments of equal authored width. When a segment passes the left bound it moves to the right end, offset by exactly N × width, so there's no gap.
- **Atmosphere:** linear depth fog tinted with the horizon colour, a dust-mote particle system in world space, and soft god-ray quads on the morning and sunset themes.
- **Time of day:** `EnvironmentDirector` blends between `Palette` assets every 1500 m (morning → sunset → night → morning) by lerping light colour and intensity, the sky gradient, fog, and the material palette row.

## 6. Obstacles and collectibles

| Object | Hitbox vs visual | Behaviour |
|---|---|---|
| Small cactus | 80% width, 90% height | static |
| Tall cactus | 70% / 92% | static |
| Double cactus | 85% / 90% | static, counts as wide |
| Rock formation | 85% / 85% (capsule) | static |
| Wooden hurdle | rail-only box | static |
| Rolling boulder | sphere 85% | rolls toward the player at +20% relative speed, with a rotation matching its travel |
| Flying pterosaur (original "glider lizard") | body box 75% | wing flap loop; flies high (run under) or low (jump over), never mid |
| Coin / gem | trigger sphere 130% (generous) | bob + spin, magnet-free |

- Hitboxes are separate child colliders (`isTrigger`), sized independently of the mesh. The player uses a kinematic `Rigidbody` with a capsule 15% smaller than its body.
- All objects live in per-type pools (`UnityEngine.Pool.ObjectPool`), with zero instantiation during a run.

### Fair spawning (`ObstacleSpawner`)

- Airtime is `T = 2·v₀ / g`, so the jump covers `D = speed · T`.
- **Min gap** between obstacle groups: `D + speed · 0.35 s` (time to land and react).
- **Max group width:** `≤ 0.55 · D`, so any group can always be cleared in one jump.
- **Max group height:** `≤ 0.8 · jumpApexHeight`.
- **Flyer rules:** a low flyer is never placed within `D` of a ground obstacle, and a high flyer's underside is always ≥ 1.3 × rex height.
- **Difficulty tiers by distance:** the obstacle pool widens (boulders after 400 m, flyers after 800 m, doubles after 300 m), gap randomness narrows, and speed ramps from 9 to 22 m/s on an ease-out curve.
- Coins are laid in arcs that follow the real jump trajectory, so collecting them teaches the jump.

## 7. Effects (pooled `ParticleSystem`s, one shared soft-dot atlas texture)

| Event | Effect |
|---|---|
| Takeoff | 6–8 dust puffs, a short trail ribbon on the tail tip |
| Landing | 10 dust puffs radial-flat, squash |
| Coin | sparkle burst (12), glow ring, floating "+10" (pooled world-space TMP), scale-pop then vanish |
| Hit | 0.18 s camera shake (decaying), 12 impact chips, white flash on the rex material (`_FlashAmount`, 80 ms), hit-stop 60 ms |
| Milestone / new record | confetti (palette colours), star burst, rex victory clip |

There are no full-screen strobes; the flash only affects the character.

## 8. Gameplay systems

- `GameManager`: states Home → Playing → Paused → GameOver. It's a single scene, so restart is instant with no scene reload.
- Scoring: distance in metres × 1, plus coins × 10 and gems × 50.
- High score and settings are saved with `PlayerPrefs`. `OnApplicationPause` auto-pauses during a run.
- Movement is driven by delta time throughout. Game logic runs in `Update` with a fixed jump integrator; there's no rigidbody physics on the player.
- Input: one `Jump` action (touchscreen tap, Space key, or a gamepad south button) in the existing Input Actions asset. A UI raycast guard stops the pause button from also triggering a jump.

## 9. UI (uGUI + TextMeshPro; HUD text only updates when its value changes)

- **Home:** animated title logo (drop and bounce, idle wobble), the live 3D rex idling in the scene behind the UI, a big Play button (pulse), best score, Settings and How to Play buttons, and separate Music and SFX toggles.
- **HUD:** score, best score, distance, coin counter, a speed tier pip bar, and a pause button.
- **Pause:** resume, restart, home, and audio toggles.
- **Game over:** title drop-in, score count-up, best score, a "NEW RECORD!" banner with confetti, and Play Again and Home buttons.
- **Style:** rounded 9-slice panels, soft drop shadows, a vertical gradient on buttons, a press-scale tween (0.92) and a release overshoot. Font: one rounded display typeface (OFL licence, e.g. *Fredoka* or *Baloo 2*, bundled locally).
- **Audio:** an `AudioMixer` with `MusicVol` and `SFXVol` exposed parameters, driven by the toggles.

## 10. Proposed project structure

```
Assets/_CanyonRexDash/
  Scenes/Game.unity                (added to Build Settings as scene 0)
  Scripts/Core/      GameManager, GameSpeed, SaveData, Palette, EnvironmentDirector
  Scripts/Player/    RexController, RexStateMachine, IRexAnimator, AnimatorRexAnimator,
                     ProceduralRexAnimator, BlobShadow, SpringChain
  Scripts/World/     ParallaxLayer, GroundScroller
  Scripts/Spawning/  ObstacleSpawner, SpawnRules (ScriptableObject), Obstacle, Collectible, Pools
  Scripts/FX/        FxPool, CameraShake, FloatingText, HitFlash
  Scripts/UI/        HomeScreen, Hud, PauseMenu, GameOverScreen, UiButtonTween
  Scripts/Audio/     AudioManager
  Art/Models, Art/Materials, Art/Shaders (ToonLit.shadergraph), Art/Textures, Art/Animations
  Prefabs/, Audio/, Settings/ (Palettes, SpawnRules, URP volume profiles)
```

Files modified outside this folder later:
- `ProjectSettings/EditorBuildSettings.asset` (scene list)
- `Assets/InputSystem_Actions.inputactions` (adds a `Jump` action)
- URP Mobile asset shadow settings (Phase 3)
- Quality settings (Phase 6)

**Packages:** no new dependencies. Shader Graph is part of URP, and TMP is in uGUI.

## 11. Asset production plan

The placeholder ladder (primitives in the palette colours) keeps the game playable at every phase. Each asset below replaces its placeholder when it arrives, using the same prefab and the same hitbox.

| # | Asset | Spec | Placeholder until delivered |
|---|---|---|---|
| A1 | Dash the rex: model + rig + 8 clips | ≤ 6k tris, 1 material on the palette atlas, generic rig (spine 4, neck 2, tail 4, legs 2×3, arms 2×2, scarf 2×2), eyelid blendshape, FBX | segmented primitive rex + procedural animation |
| A2 | Mountain / mesa silhouettes ×3 | ≤ 800 tris each, tileable width 60 m | ProBuilder-free primitive stacks |
| A3 | Sandstone formations ×4, arch ×1 | ≤ 1.5k tris | stacked rounded cubes |
| A4 | Trees ×2, big rocks ×3, bones ×1 | ≤ 1k tris | primitives |
| A5 | Ground tile (20 m) + stone inlays ×4 | ≤ 1k tris, vertex-colour variation | flat strip + spheres |
| A6 | Foreground pebbles, grass tufts ×4 | ≤ 300 tris | primitives |
| A7 | Clouds ×3 | ≤ 400 tris | sphere clusters |
| A8 | Obstacles: small cactus, tall cactus, double cactus, rock, hurdle, boulder | ≤ 1k tris each | primitives |
| A9 | Glider lizard + 0.5 s flap loop | ≤ 2k tris, rig with 2 wings | primitive body + flapping quads |
| A10 | Coin, gem | ≤ 300 tris | cylinder / octahedron |
| A11 | Particle atlas (soft dot, star, chip, confetti) | 256×256 PNG, 2×2 grid | generated in code |
| A12 | UI kit: button, panel, icons (pause, play, home, gear, music, sfx, coin, help) | 9-slice PNG + 128 px icons | code-drawn rounded rects |
| A13 | Game logo "Canyon Rex Dash" | 1024×512 PNG, transparent | styled TMP text |
| A14 | Font | OFL rounded display font | TMP default, heavily styled |
| A15 | SFX: jump, land, coin, gem, hit, milestone, new record, button, whoosh | OGG/WAV, mono, 44.1 kHz | generated with jsfxr (CC0) |
| A16 | Music: home loop, gameplay loop | OGG, 90–120 s loops | — (music off by default) |

**Sourcing options (your choice):**
- (a) Model them yourself in Blender (free) from the concept sheets below.
- (b) Generate concept images, then produce 3D models with an image-to-3D tool. Use one whose licence grants commercial ownership, and clean up and retopologize the output in Blender.
- (c) Commission an artist.

Either way, any online tool is used only during production. The game itself never calls an AI or online service.

**Rigging note:** Mixamo's auto-rigger only handles humanoids, so it **cannot** rig a tailed dinosaur. Rig Dash in Blender (Rigify, or a simple manual armature), or use a generator that supports custom/animal rigs.

### Image-generation prompts (concept art for modelling)

Every prompt should end with this shared suffix:
> *stylized low-poly 3D game asset, soft toon shading, rounded chunky shapes, clean solid colors, gentle rim light, plain light-grey background, orthographic, no text, no watermark, original design*

1. **A1 Dash turnaround:** "Character turnaround sheet (front, side, back, 3/4) of a cute baby tyrannosaurus explorer named Dash: oversized round head, huge glossy eyes, tiny arms, thick tapered tail, small leaf-shaped crest on head, bright teal skin #2EC4B6 with darker teal spots, cream belly, red explorer scarf with two fluttering tails, chibi proportions (head 40% of height), friendly confident expression, T-pose arms"
2. **A1 Dash expressions:** "Expression sheet of the same baby teal tyrannosaurus: happy, determined running, surprised, dizzy with swirl eyes, cheering with arms up, sleepy blink"
3. **A1 key poses:** "Animation key-pose sheet of the same character: run contact pose, run passing pose, crouch before jump, mid-air rising with arms up, falling with legs reaching, landing squash, hit recoil, victory jump with spin, dizzy fall over"
4. **A2/A3 environment:** "Side-view layered desert canyon environment concept for an endless runner, 5 depth layers: pale distant mesas, puffy clouds, orange sandstone hoodoos and a natural arch, stylized joshua trees and round rocks, sandy track with embedded stones, warm morning sun, atmospheric haze between layers"
5. **Environment variants:** the same prompt with "at golden sunset, purple-pink sky, long shadows", and again with "at moonlit night, deep blue palette, glowing fireflies, stars".
6. **A8 obstacles:** "Prop sheet: small round saguaro cactus with pink flower, tall cactus with two arms, pair of cacti side by side, chunky rounded rock pile, rustic wooden hurdle fence, round rolling boulder with cracks — all same scale reference beside a 1-metre tall teal baby dinosaur silhouette"
7. **A9 flyer:** "Original cute gliding lizard creature with membrane wings, sandy-yellow and violet colors, goofy expression, side view and top view, wings up and wings down poses"
8. **A10 collectibles:** "Gold coin embossed with a dinosaur footprint, faceted pink gem, both chunky and glossy, front and 3/4 views"
9. **A12 UI kit:** "Mobile game UI kit, cartoon desert theme: big rounded orange play button with darker outline and soft shadow, cream rounded panel, round icon buttons for pause, home, settings gear, music note, speaker, question mark, coin counter pill — flat vector with subtle gradients, transparent background"
10. **A13 logo:** "Game logo text 'CANYON REX DASH', chunky rounded bubbly letters, orange-to-yellow gradient fill, thick dark-brown outline, small teal dinosaur peeking over the letters, dust swoosh, transparent background"
11. **A11 particles:** "Sprite sheet 2×2 on black: soft white round puff, 4-point sparkle star, small angular rock chip, rectangular confetti piece — white only, for tinting"

**Copyright guardrails:**
- No assets, names, characters, logos, music or layouts are taken from the reference game.
- Dash, the glider lizard and the logo are original designs.
- Fonts must be OFL. Sounds must be CC0 or self-made.

## 12. Phase roadmap and verification

| Phase | Delivers | Verified by |
|---|---|---|
| 2 | Rex controller, state machine, placeholder rex, blob shadow, landing dust, input | Play-mode eval of state transitions and jump airtime; console clean |
| 3 | Parallax layers, ground, sky, fog, time-of-day palettes, toon Shader Graph | screenshot of each time of day; gap check over 5 min of scroll |
| 4 ✅ | Obstacles, pools, fair spawner, collectibles, hit feedback | automated spawn-rule test (10k generated groups, all clearable) + play-mode bot run |
| 5 ✅ | Splash, logo, app icon, home, HUD, pause, game over, ranks, settings, audio + toggles; plus 3 stages and hilly roads (added by request); then portrait + chase camera + winding road + kid-friendly redesign (5b) | PlayMode UI-flow + stage tests, per-stage bot runs, screenshot review; **manual play-through on the phone still to do** |
| 6 | Profiling, quality tiers, APK + AAB build | **real-device testing has to be done by you on a physical phone.** I can build and run the editor profiler, but I can't measure device FPS. |

## 13. Implementation notes (kept up to date per phase)

- **Rebuilding content:** Tools ▸ Canyon Rex Dash ▸ Rebuild All Content regenerates the rex prefab, materials, scenery meshes and the Game scene. Palette and post-processing assets are created once and then left alone, so tune them freely in the Inspector.
- **Vertex colours** of generated meshes are authored in sRGB and converted to linear at build time (the project renders in linear space).
- **Parallax:** each `ParallaxLayer` sets `screenSpeed` to match the table in §5 and converts it to a world speed from its depth. `depthExtent` must cover the layer's deepest content, or segments recycle while still visible.

### Phase 4 (as built), where it differs from §6 and §8

- **No physics colliders.** Hitboxes are 2D shapes in `TrackCatalog` (obstacles: box or circle; rex: a vertical capsule in `RexController.hitbox`), and `TrackCollision` tests them exactly. This is cheaper than PhysX triggers and lets the EditMode tests use the same maths as the game.
- **Spawning lives in `TrackPlanner` + `TrackSpawner`** rather than an `ObstacleSpawner` class. The planner places every group around a real full-jump arc and enforces the following:
  - at least 0.05 s of take-off timing error on each side;
  - at least 0.35 s between landing and the next required take-off;
  - high gliders must always be run under;
  - low gliders get extra space around them.

  It replaces the approximate `0.55·D` / `0.8·apex` rules with exact checks. `TrackPlannerTests` re-simulates 10,000 groups with the real `RexMotor`.
- **Positions are a function of run distance.** Each item stores the run distance at which it reaches the rex, and its x is `rexX + approach × (arrival − distance)`. Rolling boulders (×1.2) and gliders (×1.1) therefore arrive exactly as planned, whatever the speed does.
- **Speed** ramps from 9 to 20 m/s (not 22). At 22 m/s the look-ahead on a 19.5:9 screen dropped below a fair reaction time.
- **Camera:** `CameraRig` widens the FOV from 42° to 52° with speed and keeps the rex at 20% of the screen width (30% at home, FOV 36°). The camera never changes depth, so parallax ratios stay exact.
- **Hit feedback:** 60 ms hit-stop, 0.18 s shake, impact chips, white flash on the rex, and a small knockback (`WorldScroller.Knockback`).
- **Scoring:** metres + 10 per coin + 50 per gem. Milestones every 500 m (rex victory pose and confetti), plus a one-off confetti burst when the player beats their best.
- **Saving:** `SaveData` stores the best score and lifetime coins in PlayerPrefs, so the game works fully offline.
- **`TempHud`** was a temporary IMGUI read-out; removed in Phase 5.

### Phase 5 (as built), including the stage and terrain request

- **Original branding only.** The game keeps its own name (*Canyon Rex Dash*), its own logo, its own stage names and its own art. The reference game's name, logo, characters and art are not used.
- **Stages.** There are three `StageDefinition` assets in `Settings/`, built from `StagePresets`:

  | Stage | Unlocks at best score | Speed (m/s) | Max hill height | Max hill slope |
  |---|---|---|---|---|
  | Fern Valley | 0 | 8 → 17 | 1.6 m | 0.18 |
  | Red Canyon | 1500 | 9 → 20 | 2.6 m | 0.27 |
  | Ember Peaks | 4000 | 10.5 → 21 | 3.6 m | 0.36 |

  Ember Peaks also unlocks obstacles earlier and leaves smaller gaps. Each stage has its own scenery root, palettes, obstacle skins and music loop. Stages can be switched only from the home screen or after game over.
- **Hilly roads.** `TerrainProfile` holds height knots and joins them with smoothstep. `TrackPlanner` raises or lowers the road only in the open ground between obstacle groups, and keeps each group on a flat plateau, so the fairness maths stays exact.
  - Items, the rex (`TerrainFollower`, which also leans the rex with the slope), the blob shadow and the camera all follow the road height.
  - `GroundDeformer` bends each ground tile into a raised causeway with embankments when the tile recycles.
  - `TrackPlannerTests` checks each preset for clearable groups, flat plateaus and height/slope limits, and checks that the road really varies.
- **UI.** `UiController` builds every screen in code from `UiSkin`, using uGUI and TextMeshPro. The canvas has a 1920×1080 reference size with Expand scaling, and everything sits inside the safe area.
  - Screens: splash, home, HUD, pause, game over, ranks and settings.
  - Animations use unscaled time, so they keep running while the game is paused.
  - While a text field or a dialog is open, `GameManager.KeysBlocked` stops keys from starting a run.
  - Taps on the pause button do not trigger a jump (`RexController.PointerGuard`).
- **Generated UI art.** `UiBuilder` creates:
  - the Lilita One SDF font asset (SIL OFL), with outline and logo materials;
  - rounded 9-slice sprites;
  - 20 icons drawn from signed-distance shapes;
  - a rex emblem rendered from the real model (two renders, on black and on white, to recover a transparent background);
  - stage thumbnails rendered from the real scenery;
  - the app icon, including Android adaptive layers.

  The emblem, thumbnails and icon need a GPU, so run the content build **without** `-nographics`.
- **Audio.** `AudioBuilder` synthesises every sound effect and the three music loops (so there are no licensing questions). `AudioManager` crossfades the music, ducks it while paused, and respects the Music and SFX toggles.
- **Local ranks.** `RankBoard` keeps a top 10 (name, score, stage) in PlayerPrefs, on the device only.
- **Player settings.** The product name is now "Canyon Rex Dash" and the Unity splash is turned off (the game shows its own). **The application ID is unchanged.**
- **Gotchas found while building this phase:**
  - Every MeshKit mesh now carries UV1. The toon shader reads it for emission, and an attribute the mesh doesn't provide is undefined on Vulkan; that turned ground tiles black or white.
  - `Mathf.SmoothStep(a, b, t)` interpolates between a and b. It is not GLSL's `smoothstep(edge0, edge1, x)`.
  - In batch mode, `AssetDatabase.ImportPackage` finishes only after the calling method returns. The TMP Essential Resources were therefore unpacked once into `Assets/TextMesh Pro`.

### Phase 5b: portrait, chase camera and kid-friendly redesign (by request)

The landscape side view was replaced after feedback ("more children attractive, curved road, portrait").
This supersedes §2 (side-on view), §5 (parallax table) and parts of §6, §7 and §9.

- **Orientation:** portrait only (`AndroidBuilder.ConfigureOrientation`, also applied by the content build). The UI reference resolution is 1080×1920.
- **Camera (`CameraRig`):** a chase camera sits behind and above the rex, looking down the road (+X), and its FOV widens from 58° to 64° with speed. On the home screen it swings round in front of the rex to show its face.
- **Winding road (`CurvedWorld` + `Art/Shaders/CurvedWorld.hlsl`):** a global `_CRD_Bend` pushes world vertices ahead of the rex sideways and down by the square of the distance. The sideways amount sways over the run, so the road curves left and right and dips over the horizon.
  - The bend is visual only: gameplay, hitboxes and the area around the rex are never bent.
  - It is applied in every `ToonLit` pass and in the new `ShadowBlob` shader, which is used for the blob shadows.
- **Scenery (`EnvironmentBuilder`):** four chase layers, all scrolling at world speed except the clouds (0.25×), with segments recycled from behind the camera:
  - clouds;
  - hills, |z| 30–75 m;
  - trees, |z| 9–28 m;
  - a ground strip of ±90 m. It has a bright road, candy-striped curb stones and roadside flowers, mushrooms and crystals. The `GroundDeformer` raises the road and these props to the planned terrain.
  - A tessellated static floor fills everything outside the strip, and a mountain backdrop sits behind the home view.
  - The light shafts were removed.
  - Brighter palettes; Ember Peaks is now a pink and purple "candy volcano".
- **Obstacles:** these are now cute characters with googly eyes facing the camera, spanning the road (1.2–2.2 m across). The hitboxes in `TrackCatalog` are unchanged. The rolling obstacle has a non-rolling face.
  - Fern: mushrooms, a sunflower, berry bushes, a beach ball.
  - Canyon: cacti and a saguaro, a face rock, a rolling ball.
  - Ember: slimes and crystals, a magma rock, a lava ball.
  - Every stage has a candy-striped hurdle and a glider bird.
- **Spawning (`TrackSpawner.chaseView`):**
  - Items appear about 95 m ahead, and the terrain is planned 210 m ahead so far ground tiles are shaped correctly.
  - Passed items shrink away just behind the rex.
  - Pools were raised to 8 per kind and 72 coins.
- **Speeds (gentler):** Fern 6.5→12 m/s, Canyon 7.5→14 m/s, Ember 8.5→16 m/s. Hills are lower: 1.2 m, 1.8 m and 2.4 m maximum.
- **Effects:**
  - Pickups and hits burst into rainbow star particles. A hit also shows a ring burst and an "OOPS!", "BONK!", "OUCH!" or "WHOOPS!" banner.
  - The airborne trail cycles through the rainbow.
  - Confetti is bigger and in more colours.
  - Bursts spread in the screen plane.
- **UI:**
  - Home: logo at the top, the rex in the middle, and one bottom card with name, stats, stage cards, START RUN, and RANKS / SETTINGS / EXIT.
  - HUD: score, best and coins on the top row, speed below, pause at the top right.
  - Splash, banner and hint were resized for portrait.
- **Tests:** `EnvironmentPlayModeTests` now checks the chase layout. Each layer must scroll at its world-speed factor, have contiguous segments, extend at least 140 m ahead and still exist behind the camera, and always cover the hole in the floor.
