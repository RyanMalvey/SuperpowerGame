# Superpower Physics MVP

A Godot **4.5 .NET / C#** ability simulation using built-in **Jolt Physics**. The project lives at the repository root. F5 starts the main menu. **Try basic powers** opens the third-person Earth practice mode; **Create abilities** opens the existing element/slot/forge flow. The clay-like Mana Forge is retained under **Other editors**. The original precision workshop remains available through its **Precision builder** button. Create geometry and a single-element, four-slot loadout, then test/equip it in the third-person arena. Developer diagnostic scenes remain available; workshop data saves locally; multiplayer transport remains deferred.

## Open and run

On this computer, double-click **Open Project.cmd**, then press **F5**. The launcher uses the retained local editor and SDK in ignored `.tools/`. Keep that directory if you use the launcher. Do not create another Godot project inside the repository.

For a fresh clone, install Godot **4.5 .NET** and the **.NET 8 SDK**, import root `project.godot`, build `SuperpowerGame.csproj`, and press F5. Jolt is built into this Godot version; no addon installation is required. The project explicitly selects Jolt and uses 120 physics ticks per second. The standard non-.NET editor cannot run the C# code.

`Open Project.cmd --check` builds without opening the editor. Generated Godot imports, UIDs, C# outputs, editor caches, and local tools are ignored by git.

## Try the basic powers (play feel pass)

From the main menu, choose **Try basic powers**. The four single-body Earth examples are **1 Rock shot** (cube), **2 Rock spike** (cone, hold to charge speed), **3 Ground wall** (anchored, grows upward), and **4 Hovering wall** (follows aim using mana/focus). **0** deselects. These are practice equipment, not progression unlocks; multi-object spell creation and all existing editors are retained. The advanced nine-spell diagnostic arena is still available as `scenes/player/PlayerPracticeArena.tscn`.

**WASD** moves, **Shift** sprints, **Space** jumps, mouse aims, left click casts (hold/release for charge), **Q** releases active control, **R** resets/refills, **F2** toggles sparring, **Esc** frees the cursor, and **Tab** returns to the menu. Audio and effects start on successful casts; rejected casts do not produce a success burst. Self-damage remains enabled. Walls and projectiles retain the existing gravity, collision, mana, focus and lifetime rules.

The shared player scene now uses an over-the-shoulder camera with a sphere-swept spring arm that retracts near obstacles. A low-poly mannequin provides a visible player and simple cosmetic gait/casting pose. The camera ray finds a visible aim point; the character-origin cast converges on it. Own spells are excluded from reticle targeting so shields/projectiles do not pull steering sideways; actual spawn sweeps still collide with them and prevent casting through cover. The camera never becomes the projectile spawn origin. Workshop play and the isolated ability test room share these improvements.

Movement now accelerates and stops faster: walk **6.5 m/s**, sprint **10 m/s**, jump impulse **8 m/s**, with **0.10 s** ledge grace and **0.12 s** jump buffering. Charging retains its configured movement penalty and permits looking around; sprint does not bypass that penalty. These values live in `scripts/player/data/PlayerTuning.cs`.

A separate cosmetic observer supplies short casting bursts, flight motes, modest lights, impact feedback and spatial sound. The original synthesized whoosh/thump sounds and procedural surface shader are placeholders for the art/audio direction, not finished production assets. Native particles, active bursts and observed bodies are bounded. Impact feedback infers velocity changes or destruction and cannot apply damage/impulse, change mana, or decide collision outcomes. Specialized breach shaders remain responsible for visible holes and retain the power's tint. No purchased assets or addons are needed.

Implementation: `StarterPracticeSpells.cs` supplies normal spell definitions; `BasicPowerPractice.tscn` selects those definitions through `PlayerPracticeArena`. `PlayerCharacter` and `PlayerInputBindings` handle movement intent; `PlayerCameraRig` owns camera/reticle queries; `PlayerAvatar` owns the placeholder silhouette; `PlayerSpellPresentation`, `SpellBurst` and `SpellAudioPalette` own cosmetic effects. Cosmetic budgets/mix levels are centralized in `SpellPresentationTuning.cs`; `shaders/ability_surface.gdshader` supplies the surface treatment. Spell creation geometry, loadout authoring and editor controls were left intact.

## Starter damage and health baseline

Player and practice enemy both have **100 HP** and baseline resistance **1**. Character impact damage is **0.35 per impact-energy unit**, directional sharpness adds up to **2x extra damage**, and a single physical contact is capped at **80 damage**. This cap applies to all physical abilities, not just starter spells; explosion damage has its own rules. Actual hits still depend on closing speed, alignment, range, wear and resistance.

Measured native Jolt hits against a stationary character target at 8 m:

| Starter attack | Damage | Clean hits to defeat 100 HP (approximately) |
| --- | ---: | ---: |
| Cube | 22.5 | 5 |
| Aligned rock spike | 47.5 | 3 |
| Fully speed-charged rock spike | 80.0 | 2 |

The cube is 0.55 m wide and launches at 22 m/s; the cone is 1.8 m long / 0.35 m wide and launches at 32 m/s (48 at full charge). Both use drag coefficient 0.025, preserving gravity and gradual slowdown without stripping most impact energy at short practice distances. These equipment/target values live in `scripts/player/data/StarterCombatTuning.cs`.

The basic practice wall is now **0.65 m thick**, still above the shared localized-breach size gates. Native tests at 6 m require **five normal spikes** or **two fully charged spikes** to open the same spot. The first strike creates a recessed dent, and the completing projectile survives with reduced speed and positive wear while the wall remains standing. The legacy diagnostic wall remains 1.8 m thick. Rock durability is **200 HP per volume unit** (up from 100), and localized penetration HP attrition costs **0.03 per energy / resistance** (down from 0.1). The unchanged energy and geometry rules still determine whether a strike enters, embeds or clears a channel. Blunt cubes damage the wall without gaining sharp punch-through.

This is an initial playtest baseline, not a completed PvP balance pass. No spell-name damage overrides or new damage mechanics were added. Meaningful sharp contacts below the entry threshold can now accumulate partial local fracture and dents. Blunt surface chipping remains future work; it must not grant sharp penetration credit. Rebuild/restart the scene to refresh recipes and targets after tuning. Shared actor health/damage coefficients are in `CombatRules.cs`, rock HP in `MaterialPreset`, and penetration attrition in `BreachSettings.cs`; authoring previews and runtime use these same values.

## Create, finish and test abilities (main F5 flow)

**Create abilities -> choose element -> four slots -> Create/Edit ability.** Each loadout uses one element. The slot page offers creation or the compatible spell library. **Finish ability** equips the current slot, updates its library entry and returns to that page. **Back to abilities** keeps the unfinished draft without publishing it. Each slot retains its own document, history and setup choices during this session. The library copies immutable recipes; editing a copy does not mutate other slots. Workshop data now saves locally; unlock progression remains deferred.

The forge displays only the current ability. It defaults to drawing a footprint **on the ground**, pulling upward, and showing a ground arrow labeled **Forward** (+X in recipe space, mapped to player aim when cast). Framing includes the marker. Completed hulls preserve flat outward normals, avoiding the earlier hollow/concave-looking lighting. Air drawing and face attachment remain available through More and direct surface gestures.

**How it works** asks explicit baseline questions:

- **Launch:** enter speed and choose Arc (gravity) or Straight (paid gravity support). Existing custom paths from the advanced editor can be reviewed without replacing them.
- **Place:** choose anchored or free-standing.
- **Hold:** caster-follow support and no launch are defined by that explicit selection.
- **Release a force pulse:** choose a forward cone or radial field, reach and impulse. No shape or flight settings are required; the live bar shows the instant field cost.
- **Hold to emit projectiles:** use one connected solid form, enter launch speed, then choose rate, duration, shot cap and projectile lifetime. Hold cast to emit; release stops. Start and ongoing costs are shown separately.

Numerical recipe defaults do not count as answered questions. The checklist explains missing choices; **Test spell** and **Finish ability** stay disabled while requirements or the current shape are incomplete. Compilation, mana and focus budgets are also checked. Shape-only cost is shown until launch settings are known. Changing a choice or clearing speed immediately updates readiness.

**Test spell** opens a separate small **playable test room**, with only the current ability selected and an idle damageable dummy. Move with WASD, aim/cast/charge using the normal player controls, R clears casts/refills/resets the dummy, Esc frees the mouse and Tab / Back to creation returns to the same draft. Test admission validates the same readiness model and captures an immutable snapshot. Testing does not equip or edit the draft. Draft choices, pending thread workspace and the last formed section are retained across navigation; the playable room only admits fully formed recipes. The old embedded collision bay remains an internal diagnostic API for regression checks, not a second test button.

Key modules: `data/SpellSetupChoices.cs`, `simulation/SpellReadinessModel.cs`, cached slot documents and spell library in `WorkshopCatalog`, `sandbox/AbilityWorkshopMenu.cs`, `AbilityTestRoom.cs`, and `ThreadForge.Setup.cs` / `.Ground.cs`. Existing player casting, mana, combat, physics, recipes and the legacy editors are reused.

## Thread Forge controls (opened from an ability slot)

Fresh slots begin with an empty ground drawing surface. Existing edited or equipped recipes are preserved. The clay and precision editors remain under More / Other editors. Full-loadout play from the slot page returns there with Tab; the dedicated spell test room returns to creation.

The main interaction is now **draw, pull, release**:

1. Choose **Rectangle**, **Regular**, or **Circle**, then **left-drag** to draw its outline. For **Regular**, drag from the center toward a corner; the **Sides** slider selects 3-12 sides before drawing or changes the pending outline afterward, preserving its center, radius and direction. Start in empty space for a new shape; start on an existing face to attach automatically. Hold **Alt** to bypass face snapping and use the selected empty-space plane. Physical contact still determines whether objects join.
2. **Left-drag anywhere on the outline/surface upward** to add depth. Dragging down reduces depth. **Release to form it** as one undo entry. The gesture uses consistent screen-up movement even when the camera faces directly along the extrusion axis; no tiny handle or confirmation is required.
3. Choose **Full**, **Pointed**, or **Bladed** while the outline is pending. Full makes a prism/volume, Pointed tapers to an apex, and Bladed makes a real double bevel with a central spine and sharp perimeter. Pull for height/thickness; Adjust gives exact thickness. Blades retain the selected thickness and derive directional cutting sharpness from their geometry. **Extend** appears after a flat-ended form and reuses its end outline for the next section (for example, a spear tip after a shaft).
4. **Adjust** reveals exact depth/taper sliders only when needed. Finish/Enter remains available for precise edits. A simple click does not create matter; Esc cancels a pending outline/pull. Releasing a pull outside the workspace does not commit it.
5. **Right-drag orbits, middle/Shift+right-drag pans, wheel always zooms**, and F frames the form. The camera gestures do not change meaning while editing a shape.
6. **Draw outline** allows 3-12 click-to-place convex corners; click the first point or Enter to close. Two-click rectangle/circle construction is also retained as an alternative.
7. **More / Draw on ground or Draw in the air** selects the fallback plane. Face snapping happens automatically and locks to that face for the draw gesture. **More** contains the face-snap toggle, optional manual attachment, Remove last, Empty air and the other editors. Undo/Redo remain directly available.
8. **How it works** contains the required casting choices and optional charge/speed-maintenance/appearance settings. **Test spell** opens the playable room; **Finish ability** returns to the four-slot loadout. Workshop data saves locally.

**Wall plus spike:** drag a rectangle on the default ground plane, then drag its surface upward and release. Choose Circle, drag a small loop directly on the wall's face, enable Pointed, then pull and release. No attachment mode or final confirmation is needed.

**Spear:** draw a long shaft footprint along Forward, pull upward for thickness, and add its pointed head on a face. The alternate circular-shaft approach is also retained: More / Draw in the air, draw a Circle, pull for length, then Extend / Pointed / pull again. Draw another outline beside it for a separate object.

**Formation presentation is independent of construction.** `FormationPatternModel` generates a bounded deterministic reverse-fracture web; `ThreadFormationView` can show Web fill, Axial reveal or Instant. Strands propagate ahead of the solid fill. These are replaceable visual choices, not geometry algorithms or mana rules. `AbilityFormationPresentation` reuses the effect for a short cosmetic cast reveal with a faint complete silhouette. Colliders, damage, launch timing and lifetime exist normally throughout the reveal; this is not physical growth or invulnerability. Existing ground-up growth remains a separate gameplay system. Recipes without the optional appearance field retain their previous rendering.

The prototype supports rectangles, regular polygons with 3-12 sides, custom convex outlines with up to 12 corners, and circular cross-sections. All offer Full, Pointed and Bladed solids; Full also retains the optional end-width taper. The corner tool is point-by-point drawing, not a continuous freehand stroke. It does not yet provide arbitrary concave outlines, editable corners after closing, curved sweeps, revolved spheres or a motion-thread editor. Geometry uses the existing bounded hull/native primitive pipeline; disconnected pieces, mass, sharpness, density, cost and active focus all use shared rules.

New modules: `data/ThreadForm.cs`, `simulation/ThreadFormModel.cs`, `FormationPatternModel.cs`, `runtime/ThreadFormationView.cs`, `AbilityFormationPresentation.cs`, `sandbox/ThreadForge.cs` / `.Interface.cs` / `.Shapes.cs`, and thread forge/test scenes. Optional appearance metadata is carried by `SpellDefinition` / `AbilityRecipe`; the catalog and editor return routes support the new entry point.

## Mana Forge (retained clay prototype)

This is a separate experimental authoring interface. It keeps the original builder, recipes, geometry library and loadout pipeline intact. Use **Precision builder** to open the old interface; **Clay forge** returns here. Tab from battle returns to whichever editor launched it.

- **Pull:** left-drag directly on the floating form. This moves a soft patch rather than an entire primitive.
- **Build up / Press / Smooth:** hold left-click on the surface; move the brush to work another area. The brush turns amber while sculpting. **Soft brush** changes its affected radius; Ctrl+wheel also changes radius.
- **Right-drag:** orbit with the existing inverted horizontal direction. Middle-drag or Shift+right-drag pans. Wheel zooms; **F / Frame** recenters the form.
- **Undo / Redo**, Ctrl+Z / Ctrl+Y: one complete stroke is one history entry. Esc or losing window focus cancels an unfinished stroke.
- **Fresh clay:** starts a rounded form without changing the chosen material/motion; Undo restores the previous geometry. Existing equipped or edited precision recipes are preserved on entry. They can be tested as-is; starting fresh clay is an explicit, reversible replacement.
- **Spell intent:** a collapsed panel for material, throwing / holding / placing, launch speed, ground anchoring, paid levitation/speed maintenance and one pre-cast charge property. The full precision builder still exposes advanced settings.
- **Try it:** tests the actual recipe and colliders against a wall in the same scene, with gravity, mana, damage and focus. **Keep shaping / Esc** returns to the same draft. Test casts have a separate mana wallet and never equip or modify the draft. Press **Try it** again to reset/recast.
- **Equip slot / Play loadout:** use the existing single-element/four-slot pipeline. Recipes remain in-memory for this session.

The mana bar updates during sculpting. Adding/stretching matter changes actual geometry, volume, mass and cost; material density stays fixed. Elongated tapered sculpted forms bake a conservative tip estimate from their geometry; collision-time direction and wear still govern sharpness. Ordinary ballistic sculptures occupy no ongoing focus.

This first prototype uses a **27-point soft cage / eight connected convex cells**, rather than a voxel or arbitrary mesh editor. The same vertices drive visible geometry, mass estimates, picking and Jolt colliders. It supports coarse bulges, tapering, pressing and smoothing, with bounded silhouettes and some concavity between cells; it does not support carving tunnels, cutting topology, infinitely fine surface detail, or full soft-body simulation. Unsupported/folded/thin strokes are rejected without corrupting the recipe. Imported precision forms remain available rather than being silently approximated.

Modules: `data/ClayForm.cs`, `simulation/ClaySculptModel.cs`, `ConvexHullModel.cs`, `GeometrySharpnessModel.cs`, `runtime/ForgeTestRange.cs`, `sandbox/ManaClayForge.cs` / `.Interface.cs`, and the new forge/test scenes. Existing convex geometry, compiler, catalog, render adapter and arena return routing were extended to share these contracts.

## Using the precision workshop (retained builder)


1. Choose a **loadout**, or enter a new loadout name, choose its element, and click **New**. Each loadout has four slots and one element. Prototype slots are all available; progression unlocks are deferred.
2. Choose a slot and name the ability in the top bar. **Form** shows only the geometry library on the left, the 3D view in the center, and a selected-piece inspector on the right. Drag a library shape into the view, or double-click it to start a cyan preview that follows the cursor until clicked. Dropping outside the view cancels. If the scene is empty, the first added shape goes at the origin. Select existing pieces directly in the view; there is no scene-piece list. **Size / Position / Rotation** pages provide precise controls; side count/taper appear only for relevant shapes. Duplicate also starts a placement preview. Optional surface snapping puts the new convex support point against the hovered face; optional grid snapping uses 0.1 units. Fields otherwise allow 0.01-unit precision; commit typed values with Enter.
3. Open **Library tools** to save a named assembly or replace the whole form. Loadout creation/slot clearing lives under the top-bar **Loadouts** button. Library geometry has no material, so it can be reused across elemental loadouts. This is a session library, not disk saving.
4. In **Appearance**, choose near-caster launch, held, ground or fixed-surface placement and a material within the loadout's element. The optional growth checkbox supports one unrotated solid box; complex assemblies form instantly.
5. In **Behavior**, choose speed, spin, anchoring, gravity support, speed maintenance, repair, drag, control range and lifetime. The advanced section exposes launch direction and up to four timed yaw/pitch segments. Spread applies to separate projectile objects. Liquid shape holding uses the existing cohesive-water controls. Costs for repair are per object and are charged only while actually repairing damage.
6. In **Charge**, choose none, launch speed or volume. Volume expansion has per-axis weights. Charge happens before casting, uses the shared 1.5x limit and continuous charge fees, and never charges a follow-up click.
7. The pinned mana bar updates from the shared compiler. Readouts separate cast cost, control/shape-holding per second, maximum repair per second, mass/volume/material density and required focus. Unaffordable recipes can be kept, but runtime still rejects unaffordable casts atomically.
8. **Equip slot** keeps a valid snapshot in the current loadout. **Test draft** temporarily substitutes the draft without equipping it; **Play selected loadout** uses equipped slots. In the arena: 1-4 select, 0 clears selection/projection, left hold/release casts/charges, Q releases control, R resets/refills and Tab returns to the same workshop draft. Empty slots cannot cast placeholders. Diagnostic laboratory return controls preserve the workshop arena profile.

### Workshop view and placement controls

- **Right-drag:** orbit around the power, with inverted horizontal direction. Left-drag never orbits.
- **Middle-drag or Shift-right-drag:** pan the camera. Wheel zooms. **F / Frame selection** focuses the selected piece or placement preview; **Frame all** fits the whole ability.
- **Left-drag a piece:** select and move it along its supporting face's plane. Dragging an unattached piece onto another piece snaps it to that face. That plane stays fixed throughout the gesture, including when the cursor leaves the supporting piece. Unattached shapes move in the view plane. Grid snapping preserves inclined planes. Position fields allow exact depth changes. One drag is one Undo entry; Esc or losing window focus cancels safely.
- **Adding:** drag from the library and release in the viewport, or double-click a library entry, position the ghost and click to commit. The first shape in an empty scene is placed at the origin. You can also size the cyan preview, enter precise coordinates (which turns off Follow mouse), then press **Place shape**. Esc/Cancel discards it. Pending shapes affect the *after-placement* mana/focus estimate without changing the actual draft until confirmed. Test/Equip are disabled during placement. Deleting the last piece clears the draft; empty drafts cannot be equipped or cast.
- A toggleable axes/Y=0 grid provides orientation. Camera navigation never changes the recipe or resets when a numeric property changes. Stage switching leaves the camera in place; changing loadouts/slots and explicit framing controls can reframe it.

The less-used motion controls and library tools are collapsed by default. The cost bar and equipment/testing buttons stay in a full-width footer; they no longer compete with shape controls for a small scrolling area. Geometry-library assemblies support affine placement so rotation/nonuniform resizing preserves the actual pieces, connectivity, mass and tip direction. Ordinary scale is baked into local dimensions for a readable inspector; sheared geometry retains its affine frame.

Changed files for this UX pass: new `simulation/GeometryEditingModel.cs`, `runtime/WorkshopCameraController.cs`, `scripts/sandbox/AbilityWorkshop.Interaction.cs`, `AbilityWorkshop.Interface.cs`, and `AbilityWorkshopInteractionSmokeTests.cs/.tscn`; updated `AbilityWorkshop.cs`, `data/ConstructGeometry.cs`, `simulation/ConstructGeometryModel.cs`, `SpellDefinitionRules.cs`, and this README. The underlying casting/loadout/focus contracts remain the same.

### Geometry, objects and focus

The initial library contains box, triangular prism, square/triangular pyramid, sphere, cylinder and cone. Prism/pyramid side count is configurable (3-12); top scale produces tapered/truncated forms. Up to eight transformed pieces form an assembly. Convex face/edge separating-axis checks determine connected components, with a 0.003-unit contact tolerance. Each connected component gets one rigid body with a convex collider for each piece; separated components get independent bodies. Component position/orientation, shape meshes, collision hulls and derived mass/costs use the same geometry model. Assemblies are recentered around their bounds for casting.

Primitive mesh volumes are exact for their low-poly collision geometry. Overlapping-piece union volume is estimated with a bounded 20-cubed sampling grid, clamped between the largest piece and the summed piece volumes. Touching pieces use their summed volume. Rendered internal surfaces are not Boolean-unioned; there is no cutting/sculpting tool. Sphere/cone/cylinder rendering and physics are deliberately low-poly. A connected body's directional sharpness currently uses its strongest tapered tip axis; multiple differently oriented tips do not yet have individual contact-local edge metadata. Compound bodies also retain the existing isotropic-inertia and conservative drag/spawn-envelope approximations.

The player profile has **3 focus**, defined once in `ConstructRules`. Focus counts **active manipulation**, independently of cast ownership. Ordinary ballistic projectiles, resting constructs and passive anchored walls cost zero ongoing focus. Holding/following, levitation, speed maintenance, active flight-path steering, generation, sustained existence and controlled liquid groups reserve focus per separate object/group. Finite steering/generation returns focus when finished; regeneration uses focus only while damage needs repairing. The editor shows **Active focus** using the same rules as cast preflight. A passive projectile can launch even with all focus occupied, while another sustained object is rejected before spending mana or spawning anything.

Zero focus does not mark a projectile released or delete its cast link: eligible future actions still work. Explicit Q release stops active effects and activation control; solids retain gravity, collisions, remaining lifetime and anchors. Range/disconnection/support-payment loss releases active focus-managed objects. Phase/propel/split transitions preflight their net change in active focus before payment. All matter, including passive projectiles, still counts toward body limits and TTL.

If an existing liquid cluster separates beyond available focus, the prototype conservatively releases that cast to uncontrolled dispersion; selectively retaining only some sub-groups remains future work. Liquid water still uses the existing small cohesive point representation and loose form holding, rather than reproducing every custom primitive surface. Ice uses solid custom geometry. Thread Forge now offers a separate Activation editor; authored actions also execute in the test room, equipped arena and custom-loadout trial. Original activation diagnostics remain available.

### Modules changed for this workshop pass

- **Data:** new `ConstructGeometry.cs`, `WorkshopLoadout.cs`; extended `SpellDefinition.cs`, `AbilityRecipe.cs`, `SpellPlacement.cs`.
- **Simulation:** new `ConstructGeometryModel.cs`, `WorkshopCatalog.cs`; updated `SpellDefinitionRules.cs`, `SpellChargeModel.cs`. Geometry caches contain only immutable value data, never scene nodes.
- **Runtime:** new `ConstructGeometryAdapter.cs`, `AbilitySimulationWorld.Geometry.cs`, `WorkshopApplication.cs`; updated `AbilityBodyFactory.cs`, `AbilityGeometryAdapter.cs`, `AbilitySimulationWorld.cs`, `AbilityBody.cs`, `BreachSurfaceVisual.cs`.
- **Player:** updated `PlayerSpellLoadout.cs`, `PlayerSpellCaster.cs`, `PlayerPracticeArena.cs`, `SpellSpawnResolver.cs`, `SpellFlightPreview.cs` for four-slot equipment, empty slots, focus, custom guides, safe placement and the workshop arena profile.
- **UI/scenes:** new `scripts/sandbox/AbilityWorkshop.cs`, `scenes/workshop/AbilityWorkshop.tscn`, `WorkshopPlayArena.tscn`; updated `SurfaceConstructionLab.cs`, `StackLiftLab.cs`, `AbilitySandbox.cs` return routes, and root `project.godot` main scene.
- **Verification/docs:** new `AbilityWorkshopSmokeTests.cs/.tscn`; updated `README.md`.

Current prototype limits: libraries/loadouts are bounded (8 loadouts, 32 total geometry entries) and saved locally; progression and multiplayer transport remain deferred. Compound/non-box progressive growth, moving-object anchors, selective water-group control, general sculpting and shape-safe split/growth activation authoring remain later work. The code rejects unsupported combinations rather than silently pricing them as implemented.

## Architecture and workshop integration

Ability code now uses distinct `SuperpowerGame.Abilities.Data`, `.Simulation`, and `.Runtime` namespaces. The project remains one Godot assembly; dependency direction is guarded by automated compiled-signature/IL checks in `AbilityArchitectureSmokeTests`, not just folder conventions.

```mermaid
flowchart LR
    UI[Player input / staged workshop] --> Rules[Validation / compilation / previews]
    Rules --> Data[Immutable definitions and value contracts]
    Runtime[Godot runtime and authority] --> Rules
    Runtime --> Data
    UI --> Session[Registered casting session]
    Session --> Runtime
```

The data layer contains definitions, typed action options, material/rule values and value-only contracts. It has no references to simulation implementations, runtime classes, scene objects or engine singletons. `SpellDefinitionRules`, `AbilityRecipeCompiler` and `AbilityConfigurationRules` own validation/compilation/conversion as extension methods, retaining the familiar `.Validate()`, `.Compile()` and `.Bake()` call syntax. Godot math/value types are deliberately retained.

`SpellDraft` holds editable immutable snapshots, including temporarily invalid values. `ValidateDetailed()` returns field/code/message issues; `TryCompile()` produces no compiled result for invalid inputs. Changing a draft leaves previous compiled definitions and live casts unchanged. Placement is part of `SpellDefinition`; `Automatic` preserves the default projectile/anchored-ground behavior. Equipment adds a display hint rather than owning separate gameplay placement data. The workshop now assembles bounded convex primitives through the same draft/compiler contracts.

`SolidCollisionModel` evaluates detached body/contact/fracture snapshots and returns ordered effect records. It never reads nodes, spends mana, mutates source bodies or performs physics queries. `UnifiedCollisionProcedure` is now a runtime adapter: it deduplicates native contacts, supplies cached incoming velocities, handles existing-opening exemptions, evaluates the model and applies the effects safely. The node-backed `IAbilitySimEntity` contract and explosion application live in runtime. Existing collision outcome formulas and breach behavior are preserved.

`AbilitySpawnService` creates split pieces, frozen groups, pillars and spikes; the world supplies the shared service and tracks announced children. Body-controlled state-transfer helpers preserve HP, wear, control, ownership and deadlines. `AbilityGeometryAdapter` owns the solid mesh/collider/label layout and rebuilding. `AbilityBody` remains the Godot bridge and lifecycle coordinator, with motion, upkeep, water, growth and attachment components; it no longer contains per-feature child-construction methods. Runtime-specific controllers can still coordinate through that bridge.

`FollowUpRuleCatalog` contains node-free authoring constraints and cost estimates. `FollowUpHandlers` explicitly registers spatial planning/execution handlers through `IFollowUpHandler`. Each produces a `FollowUpPlan` with its complete cost and paid commit; `SpellActivationSystem` only handles newest-first selection, payment/use state and deferred blast execution. There are no split/pillar/spike out-parameters in the batch coordinator. Adding an operation requires an authoring descriptor and a runtime handler registration, without modifying the batch loop.

New authoring code should use typed payloads such as `new SpellFollowUp { Action = new DetonateAction(3,100,12) }`. Existing flat follow-up fields remain a compatibility adapter for diagnostic definitions/tests. Normalization, validation, previews, charging and runtime planning agree on the typed payload. The nine practice recipes now exercise typed actions. No ability scripting language or general action graph has been introduced.

`SpellCastingSession`, created by trusted `world.RegisterCaster(...)` setup, owns the selected equipment snapshots, caster identity, wallet, permissions, charge preparation, configured cast interval and placement resolver. A `SpellCastRequest` contains only an equipped key, caster-relative aim and whether to use existing preparation. It cannot supply a wallet, material stats or charge multiplier. The authority validates origin/orientation, shared authoring rules, authoritative spatial placement and payment before creating the cast. Charge progress/fees are obtained from its own preparation, which cannot be replayed. Tick it from trusted physics execution; elapsed time is not accepted from client payloads. Presentation receives read-only `ISpellChargeState`; advancement/payment/completion stay inside the authority. Player input routes through this session. Internal `TryCastTrusted` / `ActivateTrusted` remain explicit fixture/diagnostic paths.

Engine project settings are read by `ProjectAbilitySettings` during runtime setup. It installs an environment value snapshot used by the shared models, keeping Jolt, water, costs and previews on the same gravity. Pure rule tests can run with the default values without scene setup. Environment values are application-level configuration, not player recipe settings.

Changed files for this refactor:

| Area | Files / changes |
| --- | --- |
| Data | Updated `SpellDefinition.cs`, `AbilityRecipe.cs`, `AbilityConfiguration.cs`, `AbilityTypes.cs`, `AbilityRules.cs`, `BreachSettings.cs`; added `SpellAction.cs`, `SpellPlacement.cs`, `SpellChargeState.cs`, `AbilityEnvironmentValues.cs`. |
| Pure rules | Added `SpellDefinitionRules.cs`, `AbilityRecipeCompiler.cs`, `AbilityConfigurationRules.cs`, `SpellDraft.cs`, `SpellActionRules.cs`, `FollowUpRuleCatalog.cs`, `SolidCollisionModel.cs`; updated breach snapshots, preview pricing and typed charge handling. |
| Runtime | Added `AbilitySpawnService.cs`, `AbilityGeometryAdapter.cs`, `FollowUpHandlers.cs`, `SpellCastingSession.cs`, `ProjectAbilitySettings.cs`; moved `UnifiedCollisionProcedure.cs`, `ExplosionSystem.cs`, `IAbilitySimEntity.cs` into runtime; updated world, body, factories and child-producing controllers. |
| Player / sandbox | Updated namespace imports, shared placement/pose contracts, equipment and typed practice actions, caster authority routing and diagnostic entry-point names. Controls remain unchanged. |
| Verification | Added `AbilityArchitectureSmokeTests.cs/.tscn`; migrated existing tests to explicit namespaces/trusted fixture APIs; retained all previous behavior assertions. |

This is an in-process authority boundary and a workshop foundation. Network transport, serialization/version migration, arbitrary form editing and persistence are not added by the refactor. Runtime plans contain trusted local commit callbacks and must never be serialized or accepted from clients.

## Current feature status

Backlog items 1-8, the bounded solid-splitting, hardening, support-pillar and surface-spike portions of item 9, and the initial trajectory/formation portion of item 10 now have a working foundation, including the playable character and supported multi-cast follow-ups. The main playable profile uses workshop loadouts. The nine original practice recipes remain in diagnostic scenes.

| Feature | Implemented behavior |
| --- | --- |
| Shared rules and materials | Owned tuning definitions for physics, costs, materials, water, lifetimes, limits, and breach. Player definitions derive density/toughness/HP from material presets. |
| Spell definitions | Immutable versioned definition with form, material, launch, control, follow-up, generation/charge declarations, existence, repair, and lifetime. Validation checks values, bounds, supported features, and authority-provided permissions. |
| Effect-specific upkeep | Existence, motion, water shape holding, and repair have separate payment/failure behavior. Ordinary matter has no blanket upkeep. |
| World coordinator | Shared command queue, collision solver, cast identities, ownership, entity registration, split-piece tracking, and reset/cleanup. The configurable sandbox uses it. |
| Character combat | Player/enemy health, property-based solid impacts, sharp-tip hazards, blast cover/knockback, self-damage policy and opt-in ranged sparring. |
| Playable character | Third-person WASD/Shift sprint/higher jump/mouse aim, four workshop slots with empty selection (nine recipes in legacy diagnostics), player-owned mana, physics-queued cast/activate/release, placement previews and safe spawning, reset/respawn and input feedback. |
| Authored flight and formations | Up to five line/ring members, bounded fan spread, paid timed yaw/pitch steering and atomic group casting. |
| Flight guides and empty selection | Shared-force free-flight prediction, swept first-obstruction checks, translucent shape samples, charged previews and 0 / None to hide guides. |
| Pre-cast charging | One charge target, tap grace, continuous fees, 1.5x cap, weighted volume growth, free aim, configurable walking slowdown/lock, and release-time spawning. |
| Physical generation | Upright solid boxes grow from a fixed ground base, update collider/mass/HP, lift movable bodies with paid force, and stop safely at obstructions. |
| Multi-cast activation | Newest-first affordable follow-ups, scoped by spell key or across an owner's spells. One paid follow-up per cast. Supported actions: detonate, propel, freeze, thaw, bounded solid splitting, hardening, support pillars and box-face spike growth. |

Unsupported operations are rejected explicitly. Initial formations support up to five projectiles in a line or ring, bounded fan spread and timed solid-projectile steering. Box generation supports upright floor-up growth and surface-outward growth from fixed walls, ceilings and slopes; non-box generation forms remain deferred. These fields reserve clean authoring boundaries without pretending those gameplay features work. Convex primitive assemblies are implemented; free vertex sculpting, CSG cutting, fire, steam, progression gameplay, disk persistence and networking remain deferred.

## Legacy playable practice arena (diagnostic scene)

The main scene is `scenes/player/PlayerPracticeArena.tscn`. It contains basic lighting, cover, destructible ability targets and a reusable `PlayerCharacter.tscn` rig. The player and a stationary practice enemy have health, physical spell damage and defeat/reset behavior. Sparring is opt-in; PvP transport and advanced enemy navigation are deferred. Ability targets receive the existing property-based collision/explosion damage. Target labels show remaining HP and wall openings without filling the view with diagnostic text.

| Input | Action |
| --- | --- |
| WASD / mouse | Move and aim. Movement accelerates/decelerates and normalizes diagonals. |
| Space | Jump from the ground. |
| 1-9 | Select equipped practice spell. Slot buttons also work with the cursor released. |
| 0 / None | Clear selection, cancel pending preparation and hide both placement and flight guides. Existing abilities continue independently. |
| Left click / hold / release | Tap for a normal cast. Hold to charge the selected property; release to cast. |
| Right click / E | Activate eligible casts of the selected spell, newest first, subject to mana. |
| Q | Release control of the selected spell's active casts. Anchored created walls remain anchored. |
| R / Reset button | Clear casts, restore player/enemy health and collision, stop sparring, restore player position and refill mana. |
| Esc | Cancel preparation and release the cursor. Gameplay keeps running. Clicking the arena recaptures it without firing a spell. |
| F3 / Construction button | Open the surface construction lab; F1 there returns to practice. |
| F4 | Open the construction/stack lift lab (floor, wall, ceiling and slope); F1 returns to practice and F3 opens surface construction. |
| F2 / Sparring button | Toggle the practice enemy’s paid ranged attacks. The idle enemy remains shootable. |
| F1 / Physics lab button | Open the diagnostic sandbox. Its Play button/F1 returns to the player arena. |

Practice slots are **metal spear** (ballistic, detonate follow-up), **earth wall** (ground-up physical generation, propel follow-up), **held shield** (paid caster-relative support, harden follow-up), **water orb** (paid levitation, freeze follow-up), **split spear** (in-flight three-way solid partition), **pillar block** (release held support and create a ground column), **spike wall** (ground-up wall with paid top-face additions), **spear fan** (three initial projectiles), and **curve shot** (paid timed steering). These are ordinary `SpellDefinition` records, not special collision implementations or a committed progression/loadout design. Player-created spells will use the same equipment/casting boundary later.

The HUD displays the selected spell, cached static cost estimates, live mana, active casts, placement errors and command feedback. Ground/held constructs get a translucent position preview; projectile spells get a flight guide. None clears both. A short configurable cast interval rejects repeat requests before spending mana. The practice wallet starts at **250 mana**, has a hard capacity, and defaults to **no regeneration**; R refills it. Movement, placement, interval and wallet defaults are owned by `PlayerTuning`.

The character continuously supplies its current position and full camera aim to `AbilityControlSource`; changing direction updates follow-up aiming and held support. Commands capture the selected equipment and aim at click time, then validate and execute through `AbilitySimulationWorld`. Authoritative mana is spent only after placement succeeds. Each player's component owns its wallet; another caster's spells cannot be activated or billed through it.

Projectile spawn uses a conservative full-bounds overlap/sweep from the eye to the muzzle, preventing creation past intervening cover. The final query includes the character, preventing enclosing the owner and avoiding permanent collision immunity. Ground placement checks horizontal support, line of sight and occupied space; horizontal cover tops can act as support. Ground walls remain upright even while the camera pitches. Ground-up growth reveals collider and mesh incrementally and can lift bounded rider stacks. Surface-outward definitions use the first visible fixed arena surface and grow along its outward normal; their seed query also includes the caster. Its safe seed must be clear; later obstructions stop growth rather than forcing bodies through geometry. Queries occur in physics preview/command processing, not input/contact callbacks.

The character collides with terrain and solid abilities. Water samples can deflect off characters; character liquid drag remains deferred. Solid spell hits, sharp-tip contact damage, health and explosion knockback are active. Falling below the arena floor threshold respawns the avatar without restoring mana or clearing existing spells. The explicit practice reset restores health and mana, clears spells and restores the enemy.

### Player modules and changed files

| Files | Responsibility |
| --- | --- |
| `scripts/player/data/PlayerTuning.cs` | Movement, capsule/camera, placement, cast interval, wallet defaults and shared collision mask aliases. |
| `PlayerManaPool.cs`, `PlayerSpellLoadout.cs`, `PlayerPracticeSpells.cs` in the same data folder | Bounded player wallet, validated immutable equipment/selection with cached authoring summaries, temporary demo definitions. |
| `scripts/player/runtime/PlayerCharacter.cs`, `PlayerInputBindings.cs` | Character movement/look and local intent bindings. The movement intent API also supports tests/future non-local controllers. Existing project bindings are preserved. |
| `PlayerSpellCaster.cs`, `SpellSpawnResolver.cs` in the runtime folder | Live caster pose, queued commands, feedback/events, player mana, safe spatial placement. |
| `PlayerPracticeArena.cs`, `scenes/player/PlayerPracticeArena.tscn`, `PlayerCharacter.tscn` | Practice scene, equipment/fixtures, target labels, HUD, placement ghost and navigation. |
| `scripts/abilities/data/AbilityRules.cs`, `runtime/AbilityBody.cs`, `WaterPointEnvironment.cs` | Shared character collision layer, solid character contacts, liquid deflection against moving characters. |
| `runtime/AbilityDebugView.cs` | Skip hidden diagnostic label formatting while preserving visual/material updates. |
| `scripts/sandbox/AbilitySandbox.cs`, `project.godot` | Play/lab navigation and new main scene/character layer. |
| `scripts/tests/PlayerCastingSmokeTests.cs`, `scenes/tests/PlayerCastingSmokeTests.tscn` | Actual movement/casting/placement/ownership regressions and optional rendered local-input checks. |

## Pre-cast charging

Charging is **before casting only**. Activating an existing spell is still one click, for normal and charged casts alike. Each base definition has exactly one `SpellCharge.Target`: none, launch speed, volume, or the later detonation's radius. Blast-radius charge requires a detonation follow-up. The authority must grant `SpellFeature.Charge` and validate the largest charged result against size/speed/radius limits.

Current tuning in `SpellChargeRules`: **0.15s tap grace**, **1s of active charging to maximum**, **1.5x maximum multiplier**, **4 mana/s** after grace (including holding at maximum), and **35% walking speed** while charging. Jumping is blocked during charging; aiming stays free and gravity continues. Set the player rig's `ChargingMovementMultiplier` to **0** for complete walking lock. These are prototype choices, not committed balance.

The practice spear charges speed. The earth wall charges volume split between height/width, the held shield widens, and the water orb grows uniformly. A 1.5x volume charge does not make every dimension 1.5x: dimension scales are `multiplier^(axisWeight/sumWeights)`, preserving density and yielding the intended total volume multiplier.

`SpellChargeSession` contains only pending data and cost estimates. There is no live spell collider/mass to mutate while holding; the translucent preview is cosmetic. Release uses the latest aim, validates the finalized placement, pays the final cast quote and spawns once. Charged speed/volume increase the final physical cast price in addition to charge-time fees. A charged blast changes the cast instance's later follow-up radius, not the equipped recipe. `ChargeFraction` and `ChargeManaSpent` are retained on that instance.

Switching spells, Esc, focus loss, respawn and reset cancel preparation. Insufficient charge mana cancels rather than firing automatically or granting a free stored charge. Paid charge effort is not refunded, including a blocked release; failed placement does not spend the final cast price. Charge ticks check that their fee leaves enough for the quoted cast, but other live upkeep can still spend mana, so release checks again. Normal tapping stays inside the grace window and pays no charge fee.

The direct `RequestCast()` API remains an explicit uncharged request. Local controls use `RequestBeginCast()` / `RequestFinishCast()`; `RequestCancelCast()` stops pending preparation. Input/physics state remains authoritative in the player's casting component.

## Flight guides and None selection

Select a projectile (1, 4, 5, 8 or 9) to see its predicted flight as a line and translucent shape samples. Gravity makes ballistic shots drop; levitation/maintained speed use their paid force settings. Charging updates launch speed or size before casting. Select **0** or click **None** to hide every spell projection. This cancels pending preparation and invalidates older queued cast input, without despawning, releasing or pausing abilities already in the world. Select 1–9 to resume casting. APIs check `HasSelection`; `SelectedIndex == -1` denotes None. An explicit all-spells activation/release API remains available independently of selection.

`AbilityFlightPrediction` calls the same `AbilityMotionModel` as the runtime. It integrates gravity, drag, orientation/spin and a local copy of the available upkeep budget; no real mana is spent. `SpellFlightPreview` performs swept-hull space queries, respects known fitting breach openings and stops at the first current obstruction. It draws at most six shape ghosts per branch (30 total), runs at most 360 prediction steps per member over three seconds (1,800 total), refreshes at 12 Hz, and caches compiled data until the definition changes. These cosmetic budgets live in `FlightPreviewRules`.

This is a free-flight aim guide, not a future collision simulation: it does not predict penetration, ricochets, split branches after activation, moving targets or damage. Liquid water uses a mean-flow estimate rather than replaying all cohesion/dispersion points. Timed path steering now uses `SpellFlightPathModel` in both runtime and prediction. The general path/form editor is still deferred; this pass supplies immutable authoring data and working practice examples.

## Six-face surface construction lab

Press **F3** from the practice arena, or open `scenes/tests/AbilitySurfaceConstructionLab.tscn`, to configure anchored-box spike construction. The lab is self-contained with lighting, environment, camera, ground, live cost/layout previews and controls. Slot 7 in the player arena keeps its original top-row behavior.

Choose **Top / Bottom / Front / Back / Right / Left**, a **Row** or **Grid**, total count (1–8), grid columns, spike length/width/material, host dimensions and host yaw/tilt. Front means ability-local +X; right means +Z. Face direction rotates with the host. Incomplete grid rows are centered horizontally. The selected plane must fit every root footprint, clearance and minimum spacing; changing an unrelated thickness axis cannot grant extra face area.

**Space / Simulate** creates the paid rock host and activates its paid spike follow-up. The diagnostic host starts as an instant fixed box; this does not change ground-up wall generation in battle. Draft controls lock while it runs, and the camera angle remains editable. **R** resets/refills the lab, **B** breaks the host and **P** fires a normal physical spear probe from the camera. **F1** returns to practice. Actions and status stay visible while the configuration list scrolls. There is no disk persistence or full workshop in this lab.

Ghosts are cosmetic full-length goals; runtime obstruction checks may leave shorter pieces. The host and spike creation prices use the shared compiler/preview/cost models. Spikes retain the existing orientation-independent prepaid material/growth-work quote. Blocked spike seeds reject the whole follow-up without its mana payment; if the host has already been created, that paid host remains. Invalid draft geometry and insufficient package mana reject before host creation. The probe has its own ordinary cast/upkeep cost. Lab mana is a single owned 1,000-unit constant and resets explicitly.

`SpellSpikeOptions.Face`, `.Pattern` and `.Columns` extend the existing immutable options; default Top/Row definitions preserve their original layout. `SpellSpikeModel` owns right-handed face frames, plane fit, row/grid placement and existing pricing. `AbilityBoundsOverlap` performs an oriented separating-axis check for planned additions, avoiding false world-AABB overlap on tightly spaced tilted grids. The runtime accepts anchored box colliders at arbitrary orientation, including the normal solid ice box preset. Irregular frozen convex hulls are conservatively rejected rather than assuming their bounding-box faces contain supporting matter.

Support checks subtract the root gap along the chosen face normal. Dents/openings still block unsupported roots, and later damage beneath a root detaches that piece. Growth uses cached conservative box bounds around the complete visible spear, with the shared construction slop. This prevents native convex-tip rounding from letting the rendered tip extend into a floor/wall. It can stop earlier than exact tapered-geometry clearance; it does not grow through analytic holes in unrelated wall colliders. Growth stops at obstacles, without crushing or moving riders in this mode.

Each addition keeps independent mass, HP, wear, collider and damage behavior. The host's HP/material/geometry/dents/holes are preserved. Ownership, one-use follow-up state, caster-relative control, body budgets, bounded deadlines, partial-growth release and host-destruction/unanchor/thaw detachment continue through the existing systems. Moving-host attachments, arbitrary mesh faces, general live sculpting and additional main-body growth directions remain future work.

Changed files: `data/SpellSpikeRules.cs` (face/pattern/options), `simulation/SpellSpikeModel.cs` (layout), new `simulation/AbilityBoundsOverlap.cs`; `runtime/SpellSpikeSystem.cs`, `SurfaceSpikeController.cs`, `AbilityGeometryAdapter.cs` (real box support and conservative clearance), `simulation/FollowUpRuleCatalog.cs` (shared validation); new `scripts/sandbox/SurfaceConstructionLab.cs` and `scenes/tests/AbilitySurfaceConstructionLab.tscn`; `PlayerPracticeArena.cs` (F3/button); new `AbilitySurfaceConstructionSmokeTests.cs/.tscn`.

## Ability workshop timing and authoring foundation

**The staged create/test/equip prototype is now implemented.** The current material/shape/launch/control/action/charge definitions, shared compiler, cost models and casting boundary are sufficient for a first vertical slice. Advanced mesh construction and additional elements can be added through those contracts as the workshop develops.

Suggested development order:

1. **Design now:** agree on the first form-editing interaction, screen layout, input controls and limits. Primitive assembly, voxel editing and surface sculpting are still design alternatives, not selected implementations. Existing brick/wall/spear forms provide immediate testable starting templates.
2. **First prototype:** template/material selection, existing form dimensions and formation settings, launch/control/follow-up/one pre-cast charge property, live cast/upkeep/activation cost bars, field-specific validation, undo/redo, a test arena and equip-for-this-session. Density remains a read-only material-derived property. Use an in-memory working library first.
3. **Early multiplayer slice:** validate two-player cast/activate authority, life cycles and compact state replication before expanding the editor substantially.
4. **Expand after playtesting:** the chosen custom-form interaction, authored paths/patterns, additional supported actions/elements, progression-aware limits, and then disk-backed saved spells/loadouts with rule-version revalidation.

`SpellAuthoringSession` now supplies the UI-independent editing foundation in the simulation layer. It wraps `SpellDraft`, caches shared validation/compiled output/stat summaries, and stores at most 64 undo states. Recipe edits may be temporarily invalid: those states remain undoable, but clear compiled output/cost summaries and cannot publish a stale valid result. Grouped edits (`BeginEdit`, `CommitEdit`, `CancelEdit`) support slider drags or multi-field operations as one history entry; an unfinished gesture cannot publish a test/equipment snapshot. Canceling or undoing a recipe never restores previous permissions. Permission updates always revalidate against current unlocks. Equivalent immutable path values and other no-op edits preserve the cache and redo history.

`TryCreateSnapshot` returns immutable compiled authoring output for a completed valid edit. Existing casts retain their own snapshots, mass and geometry as drafts change. Compiled editor output is not authority: runtime equipment registration/casting still validates permissions and owns mana/state. The document has no nodes, wallets, live bodies or disk I/O. Limits live in `SpellAuthoringRules`.

**Try it in F3:** the surface lab has Undo/Redo buttons, **Ctrl+Z**, **Ctrl+Y**, and **Ctrl+Shift+Z**. History restores recipe dimensions and spike settings, including invalid footprint drafts; camera and fixture yaw/tilt are separate test settings. Changes collected during one lab refresh form one history entry; gesture grouping is available to future workshop widgets. Simulation locks recipe history. Reset clears/refills physics while preserving the recipe and its history. Cost evaluation is reused for pose-only changes. This lab remains a diagnostic tool; the staged workshop supplies the current player UI and equip workflow.

Changed files in this pass: new `scripts/abilities/data/SpellAuthoringRules.cs`, `scripts/abilities/simulation/SpellAuthoringSession.cs`, `scripts/tests/AbilityAuthoringSmokeTests.cs` and `scenes/tests/AbilityAuthoringSmokeTests.tscn`; updated `scripts/sandbox/SurfaceConstructionLab.cs` and `README.md`.

## Surface-outward box generation

**F4** now includes a direction dropdown: **Floor up / Wall outward / Ceiling downward / Sloped surface**. A translucent ghost shows the full intended box. Space starts the paid construction; R clears/refills and preserves your selected direction. The blocking-obstacle checkbox works in every direction. Weight/mass/anchored-top controls apply to floor-up mode; other directions stop at bodies. Inputs lock during a run. No additional lab or battle-slot binding is required.

Author a surface-growing box with `Generation = SpellGeneration.SurfaceOutward`, zero launch speed/spin, passive control and construct placement. Anchored definitions get construct placement automatically; an unanchored definition must explicitly use `SpellPlacementMode.GroundConstruct`. `Size.Y` is its outward growth length, and X/Z span the supporting plane. Player placement aligns local +Y with the first visible static arena surface normal and uses camera-right as the preferred in-plane tangent. A spell/body in front blocks that selection. The preview and authoritative player cast use the same resolver; range, seed clearance and caster overlap checks apply before payment. Existing practice equipment keeps its authored generation modes.

The shared growth controller now caches its local-Y world axis and fixed base, and the existing stat/collider/HP scaling follows that axis. Scars, holes and lodged pieces remain on the formed material as its center shifts. Upward growth retains recursive paid stack lifting. Sideways/downward/sloped growth stops at every obstructing body without applying a new push/crush mechanic. Partial matter, release/gravity, range loss, lifetime cleanup, follow-up gating and partial-ice conservation use the existing lifecycle. There is no attachment to the supporting node: anchored matter remains anchored in world space. Supports are fixed arena geometry; moving or destructible ability-host attachments remain separate future work.

`SpellGeneration.GroundUp` retains its upright support requirement. `SurfaceOutward` accepts any supported static-surface frame. Both use the same conservative, direction-independent prepaid formation quote, with no refund for unformed remainder. Additional actual upward rider motion is billed separately as before. Generation permissions, formation/path exclusions and solid box validation cover both modes. `SpellGenerationRules.BaseGap` now owns the shared placement gap, and its upright-alignment threshold is centralized there too.

Changed files in this pass: `data/SpellDefinition.cs`, `data/SpellGenerationRules.cs`; `simulation/SpellDefinitionRules.cs`, `SpellGrowthModel.cs`, `SpellManaCostModel.cs`; `runtime/SpellGrowthController.cs`, `AbilityBody.cs`, `AbilitySimulationWorld.cs`; player `SpellSpawnResolver.cs`, `PlayerTuning.cs`; sandbox `StackLiftLab.cs`; new `scripts/tests/AbilityDirectionalGrowthSmokeTests.cs` and `scenes/tests/AbilityDirectionalGrowthSmokeTests.tscn`; `PlayerCastingSmokeTests.cs` (explicit scene/resource cleanup before engine shutdown); `README.md`.

## Recursive construction lifting

Press **F4** from practice or surface construction, or open `scenes/tests/AbilityStackLiftLab.tscn`. Choose 1–6 diagnostic weights, mass per weight, an optional ceiling, an anchored top weight, or a creation-only mana budget. **Space / Simulate** starts ordinary paid ground-up wall growth; **R / Reset** removes the construct, recreates the held weights and refills the selected budget. Draft controls lock during a run. **F1** returns to practice and **F3** opens surface construction. The lab includes its own ground, camera, lighting, controls and generation/mana readouts. These weights are ordinary Jolt bodies; they do not introduce another spell or damage system.

`ConstructionLiftPlanner` discovers a complete upward-moving group from the growth face's direct contacts. It checks every direct enabled collider at its real global transform, recursively collects movable bodies blocking those upward sweeps, and repeats clearance checks with the whole discovered group excluded. Characters use registered combat mass, with the existing default mass for generic character fixtures. An anchored/frozen/static obstruction, unidentified native sweep hit or exceeded budget rejects the entire slice before any scripted movement or mana payment. Overlapping/duplicate reports cannot double-charge a weight. A completely safe group gets one canonical quote, paid before movement, preserving horizontal and angular momentum. Work pricing includes the actual upward clearance displacement as well as required vertical acceleration.

The planner/plan types are internal runtime details; authoring and player casting continue through the existing world/session boundary. Discovery is bounded by `SpellGenerationRules.MaximumRiders` (32), `MaximumRiderShapes` (8 direct colliders per body) and `MaximumLiftQueries` (256 per growth step, including the growth-face query). Insufficient mana leaves the last formed slice intact with `NoMana`; an obstacle leaves it `Obstructed`. Natural gravity, settling, launch and toppling still run in Jolt after the scripted lift. This stack-lifting behavior remains world-up; surface-outward boxes support other directions with conservative obstruction instead. General stack stability remains native Jolt behavior. Surface spikes still stop at obstructions rather than lifting them.

Changed files in this pass:

- `scripts/abilities/runtime/ConstructionLiftPlanner.cs` (new): bounded group discovery, immutable plan/quote and paid-commit adapter.
- `scripts/abilities/runtime/SpellGrowthController.cs`: delegates group clearance/pricing/movement to the planner.
- `scripts/abilities/data/SpellGenerationRules.cs`: centralized collider/query budgets.
- `scripts/sandbox/StackLiftLab.cs` and `scenes/tests/AbilityStackLiftLab.tscn` (new): configurable physical stack harness.
- `scripts/player/runtime/PlayerPracticeArena.cs` and `scripts/sandbox/SurfaceConstructionLab.cs`: F4 navigation/help.
- `scripts/tests/AbilityStackLiftSmokeTests.cs` and `scenes/tests/AbilityStackLiftSmokeTests.tscn` (new): planner and live construction regression checks.
- `README.md`: controls, implementation scope, verification and backlog.

## Character combat and opt-in sparring

The arena starts with **100 player HP** and an idle **150 HP practice enemy** to the left of the thick wall. Shoot it to test ordinary spell damage. **F2** or the Sparring button enables its stationary ranged attacks; its bolts are ordinary paid rock projectiles cast through `SpellCastingSession`, with levitation and air drag. Stop sparring to release its existing bolts to gravity; R clears them and restores both actors. This is a basic ranged opponent, with navigation and more advanced tactics left for later.

**Self-damage is enabled**, including the caster’s own projectiles and explosions. `CombatWorld.Policy` separates self-damage from friendly fire; the prototype disables same-team damage, assigns player/enemy teams 1/2 and treats unassigned teams as neutral. These are authority-owned settings, not recipe options. Physical collisions still happen when damage is filtered. Future PvP setup must assign teams or explicitly enable friendly fire.

`CombatStats` supplies maximum health, mass and resistance. `CombatHealth` owns damage/clamping/reset math. `CombatImpactModel` uses cached incoming point velocity, character incoming movement, closing speed, reduced mass and the existing `SharpnessEvaluator`. Damage is proportional to normal impact energy, directional sharpness and target resistance. Moving solid strikes also damage/wear the projectile. Stationary blunt constructs block movement without hurting walkers; an aligned sharp tip can hurt a character moving into it. Separating/micro contacts are ignored. This introduces no spear-vs-player or material-name matchup branches.

The runtime receives both native rigid-body contacts and `CharacterBody3D.MoveAndSlide` contacts, so frozen anchored spikes are detected even without a rigid-body integration callback. It canonicalizes contact normals, selects the strongest manifold contact, deduplicates each pair/contact episode and enforces a short re-hit cooldown. Callbacks enqueue snapshots; HP, collision layers, wear and defeat changes execute in the safe world physics stage.

Explosions apply linear distance falloff, resistance-scaled damage and outward knockback to registered actors. A center-to-center visibility ray tests solid cover, including analytic passage through a fitting recorded breach opening. Cover is snapshotted before that blast damages/removes ability walls: a wall can protect against the blast that destroys it, while a later blast reaches the newly exposed actor. The current cover approximation is a single visibility ray; partial blast exposure and propagation around corners are not simulated.

`CombatantComponent` is a reusable health/event/knockback adapter on a physics body. It exposes read-only `ICombatHealth` to presentation so callers cannot accidentally bypass defeat/collision handling by mutating its health model. Player movement consumes pending knockback once, then native collision and the existing acceleration/gravity rules resolve movement. Knockback is clamped and scaled by character mass. `CombatDamageEvent` records cast identity, damage kind, applied HP damage and impulse; the HUD shows HP, flashes on hits and displays defeat instructions. Enemy labels show health/state. Registered character mass is also used by paid construct lifting, with the existing fallback for generic test characters.

Defeat cancels preparation, disconnects that actor’s caster, disables defeated collision and stops new attacks. The enemy mesh disappears; its label remains. Surviving created spells retain normal gravity/TTL behavior when caster control is lost; sustained-existence rules continue to apply. **R** explicitly restores health, collision, mana, caster connectivity, enemy state and fixtures. Ordinary out-of-bounds respawn preserves health/mana. There is no automatic combat respawn or ragdoll yet.

The new module has `SuperpowerGame.Combat.Data`, `.Simulation` and `.Runtime` namespaces. Data/rules are covered by the same compiled-signature/IL dependency guards as the ability modules. Combat rules consume value snapshots; the character controller only supplies movement/contact intent and consumes health/knockback outputs. Ability runtime owns the bridge to the authoritative combat registry.

Changed files:

| Files | Responsibility |
| --- | --- |
| `scripts/combat/data/CombatRules.cs` | Central combat tuning, stats, policies, snapshot/result/event data. |
| `scripts/combat/simulation/CombatModels.cs` | Pure health, property-based impact and radial blast calculations. |
| `scripts/combat/runtime/CombatWorld.cs`, `CombatantComponent.cs` | Registry, filtering, deduplication/cooldown, cover preflight, deferred damage and actor lifecycle/events. |
| `scripts/combat/runtime/PracticeCombatEnemy.cs` | Idle target/opt-in ranged controller using validated ordinary spell casting and safe muzzle queries. |
| `scripts/abilities/runtime/AbilitySimulationWorld.cs`, `AbilityBody.cs`, `ExplosionSystem.cs`, `SpellGrowthController.cs` | Combat composition/flush, native contact snapshots, pre-destruction blast cover and registered rider mass. |
| `scripts/player/runtime/PlayerCharacter.cs`, `PlayerSpellCaster.cs`, `PlayerPracticeArena.cs` | Combat component binding, movement knockback, defeat/casting/reset behavior, HP feedback and F2 controls. |
| `scripts/tests/AbilityCombatSmokeTests.cs`, its scene, `AbilityArchitectureSmokeTests.cs` | Combat/native physics/player/enemy/control checks and new dependency guards. |

Balance coefficients belong to `CombatRules`; profiles are trusted character data. Armor equipment, character penetration/embedding, water-body drag/damage, healing, advanced AI, stun mechanics, PvP matchmaking and shared audio/VFX remain extensions. Solid character hits currently keep Jolt’s bounce response rather than embedding in a character.

## Authored flight paths and initial formations

Slot **8 — Spear fan** launches three smaller metal spears with symmetric fan spread. The preview shows all three branches. E/right click detonates the surviving members as one paid cast-group action. Slot **9 — Curve shot** launches a rock projectile with timed right/left turns and paid levitation; aim into open space to see the curve. Q ends steering/support and the existing projectile falls under gravity. Slots 1–7 retain their existing actions. The equipment buttons use two rows to fit all nine slots; 0 / None hides all projections.

`SpellDefinition.ProjectileCount` is bounded to 1–5 and additionally limited by authority permissions. `Formation` selects `Line` or `Ring`; `Launch.SpreadRadians` is the full outer-to-outer horizontal fan angle, bounded to 60 degrees and requiring multiple members. Dimensions/HP/mass are per projectile. The compiled cast price and HUD volume/mass/support/follow-up summaries cover the whole formation. Every member pays for its material and launch; charged volume or speed is applied to every member and priced accordingly. Maximum charged formation span is validated too.

`SpellFormationModel` computes deterministic separated launch poses. Every member's actual position is checked for range, collision occupancy and available body capacity before one atomic cast payment. Player placement additionally sweeps each member's corridor from the eye and includes the caster at the final location. One blocked or unaffordable member rejects the entire cast. All members share one cast ID, ownership and one-use follow-up, with independent durability, physics and cleanup. These are initial formations; the existing split follow-up remains a separate paid action.

```csharp
var definition = new SpellDefinition
{
    Key="custom-flight", ProjectileCount=3, Formation=SpellFormation.Line,
    Size=new Vector3(0.4f,0.4f,0.4f),
    Launch=new SpellLaunch { Speed=12, SpreadRadians=0.4f },
    Control=new SpellControl
    {
        Support=AbilitySupportMode.Levitate,
        FlightPath=new SpellFlightPath(
            new FlightPathSegment(0.6f, 0.9f),
            new FlightPathSegment(1.2f,-0.9f),
            new FlightPathSegment(0.6f, 0.9f))
    }
};
```

Paths contain up to four immutable, defensively copied `FlightPathSegment` values. A segment specifies seconds plus yaw/pitch rates in radians per second, with a 0.05-second minimum, eight-second total duration and 90-degree/second rate bounds. Positive yaw turns toward launch-local right (+Z); positive pitch turns upward (+Y). Directions are relative to the member's captured launch frame, not the caster's later aim. Segments are timed steering forces rather than target coordinates or guaranteed trajectories. Obstacles can deflect/stop the projectile, and native collision remains enabled.

`SpellFlightPathModel` adds perpendicular steering force, capped at 30m/s², to the shared motion calculation. The combined magical force is billed through the same force/work model as other controls before application. Gravity and air drag remain active. Levitation and speed maintenance are separate paid options; the path alone does not hold height or restore launch speed. No-mana, range loss or Q removes the unpaid magical forces while leaving physical momentum/gravity intact. The program clock advances without free paused time; its steering ends after the last segment. Thawing ends the solid-only program. A paid propel action or solid split supersedes the old path, preventing accidental restarts on new launches/children.

The initial path mode supports free solid projectiles; held constructs, anchors, ground-up generation and liquid path steering are rejected. Steering changes velocity, not the object's tip orientation: spin and directional sharpness still use actual body orientation. Automatic tip tracking, homing, waypoint splines, arbitrary per-projectile paths and editor curve handles remain extensions.

The guide steps branches in creation order against one shared shadow mana balance. It spends no real mana and stops each branch at its first current obstruction. This remains a bounded free-flight estimate: other active spells' upkeep, subsequent collisions and moving obstacles can alter the live result. Wallets and preview budgets now accumulate tiny fees with double precision internally while retaining float-valued public wallet readouts, so very small per-tick steering fees do not round away at large balances.

Changed files: new `data/SpellFlightRules.cs`, `simulation/SpellFormationModel.cs`, `simulation/SpellFlightPathModel.cs`, `tests/AbilityAuthoredFlightSmokeTests.cs/.tscn`; updated definition/permission/recipe data, shared validation/compiler/summary, motion controller/prediction, world group creation, player spawn resolver/flight guide, both wallet implementations, paid-propel/split path supersession, practice recipes/input/HUD and loadout/foundation test expectations. All new rules remain behind the existing data/simulation/runtime dependency guards.

## Paid physical spike growth

Slot **7** casts an anchored rock wall. Wait for formation to finish, then press **E/right click** to grow three physical top spikes. Q stops unfinished spike growth while keeping formed matter; R clears the wall and its additions. Selecting None hides projections without removing them. Spike placement has no secondary preview yet.

This mode supports anchored solid box hosts at arbitrary orientation, with a bounded row or grid on any of the six local faces. `SpellSpikeOptions` selects a solid material preset, count (1–8), length, width and edge fineness; `SpellSpikeRules` owns limits and costs, including a maximum of 16 new pieces per activation. The definition requires both `Spikes` and `Generation` permissions. The complete row is checked for capacity, caster-relative range, clear seeds, spacing and viable substrate before one payment. Existing openings and damaged root footprints cannot be bridged by a new spike.

Each spike has its own mass, HP, wear, collider and material resistance. Its +X tip is oriented upward, so ordinary directional sharpness handles impacts without named matchup rules. The host retains its HP, wear, hardening, dimensions, dents and openings. The price covers activation, full new material and its own growth work; source hardening is not copied. Growth updates physical size/stats incrementally, preserves damage already taken and stops at obstructions rather than appearing through bodies. Stopped partial pieces remain solid.

Attachments use a local pose, without joints or reparenting. They are anchored while supported. Destroying/unanchoring the host, changing its material/geometry/phase, or opening a hole beneath a root detaches surviving additions to gravity with inherited motion. Thawing an ice spike detaches that piece. Range/control loss stops unfinished growth; completed matter remains. Pieces share the original owner, wallet and cast identity, with one-use follow-up protection and a positive lifetime capped by the source's remaining deadline. Reset and ordinary damage/TTL cleanup include every piece.

Character collision and aligned spike contact damage are physical; each spike uses the ordinary character impact rules. Moving-host attachments, arbitrary mesh faces and general authored reshaping are not implemented. Six box faces and row/grid patterns are available in the construction lab.

Changed files: added `data/SpellSpikeRules.cs`, `simulation/SpellSpikeModel.cs`, `runtime/SpellSpikeSystem.cs`, `runtime/SurfaceSpikeController.cs`, `tests/AbilitySpikeSmokeTests.cs` and its test scene. Updated `SpellDefinition.cs`, `SpellGenerationRules.cs`, `SpellGrowthModel.cs`, `SpellPillarModel.cs`, `SpellActivationSystem.cs`, `SpellStatPreview.cs`, `AbilitySimulationWorld.cs`, `AbilityBody.cs`, `PlayerPracticeSpells.cs`, `PlayerTuning.cs`, `PlayerInputBindings.cs`, `PlayerPracticeArena.cs` and `PlayerCastingSmokeTests.cs`. The existing foundation test also drains queued frees/finalizers before engine shutdown after a teardown race observed during capacity stress.

## Paid support pillars

Slot **6** casts a small held block. Press E/right click to release its held controller and grow an anchored column from suitable ground beneath the block's **current** position. The source stays alive with its current momentum, HP, wear, material and enhancements; it can ride the pillar through ordinary contact. A moving projectile may leave the snapshot position before the column reaches it. Columns are independent bodies, not joints or homing attachments. There is no secondary-branch placement projection yet.

`SpellFollowUpKind.Pillar` requires both `Pillar` and `Generation` permissions. `SpellPillarOptions` selects a solid material preset and bounded box size (default 0.8 × 4 × 0.8m). `SpellPillarRules` owns footprint/height/count/lifetime limits and activation price. `SpellPillarModel` owns the child definition, deadline, overlap and estimate math; `SpellPillarSystem` adapts that to ground/range/base-clearance queries and plans the entire cast before payment.

The initial price covers the full new material, its own physical generation force/work and activation. It is additional matter with its own preset density/HP/toughness; it does not duplicate the source's hardening or repair its damage. Lifting encountered bodies still charges the existing growth controller's actual rider force cost. An unaffordable lift, ceiling, anchored obstacle or blocked rider stops at the last safe height. Bounded recursive upward stack lifting remains in force; crushing damage is not implemented. Partial created columns remain anchored until ordinary damage, TTL or reset removes them.

The source must be a movable solid, in caster-relative control range, with reachable suitable ground and a clear seed footprint. Embedded/transiting sources, invalid ground, excessive reach, overlapping planned columns and exhausted body budgets reject without spending, releasing or partially spawning. A multi-member cast is all-or-nothing. At most eight columns can be planned per activation, and the original one-use follow-up plus owner/world capacity limits prevent recursive material creation.

New columns share the original caster, wallet and cast identity. They have no continuous existence upkeep and use a positive lifetime capped by the source's remaining TTL and the column lifetime limit. One physics tick is reserved at the deadline so node scheduling cannot renew finite source life. An unlimited sustained source still produces a bounded-lifetime created column; releasing that sustained source may remove it while the paid column remains registered. Clearing selection only hides guides; Q releases the cast's column growth, and R clears source and column together.

Changed files: new `data/SpellPillarRules.cs` (options/rules), `simulation/SpellPillarModel.cs`, `runtime/SpellPillarSystem.cs` and `tests/AbilityPillarSmokeTests.cs/.tscn`; updated definitions/permissions, activation/previews, world capacity, child construction/registration, sixth practice slot/input/HUD and the existing loadout regression expectations. The shared growth/collision systems are reused.

## Paid hardening

Slot **3** keeps its held-shield behavior and now uses E/right click to **harden** instead of propel. Slot 2 still demonstrates wall propulsion. Hardening defaults to 2x resistance, visibly tints the solid and appears in the HUD. Q stops held support; the strengthened material remains. Hardening itself has no continuous upkeep, but held support, repair or sustained existence retain their separate bills.

The authority grants `SpellFeature.Harden`; a `Harden` follow-up declares an absolute `HardeningMultiplier` above 1 and at most 3. A single activation strengthens whole-body collision resistance and local breach resistance. It preserves intrinsic density/material/recipe, volume, mass, HP/max HP, wear, motion, anchor/embedded state, collider, elapsed lifetime, dents and existing holes. Existing openings remain usable. The boost affects the unified solid-impact/breach calculations; explosions retain their existing direct HP falloff.

`SpellHardeningRules` owns defaults, bounds and price coefficients. `SpellHardeningModel` computes effective stats and prices only the added resistance. Every eligible member of a cast is quoted before payment, then updated together; an ineligible liquid member or insufficient total mana rejects the complete action. The one-use follow-up policy remains unchanged. Already-strengthened solids cannot multiply an absolute target repeatedly.

Hardening is a separate instance modifier; immutable authoring data and the intrinsic recipe remain unchanged. A same-material paid reshape retains one modifier. If it adds matter, the transform quote also prices strengthening the added volume before any mutation. A material replacement or melting removes the modifier, and refreezing does not restore it. Partitioning already-hardened solid matter transfers the same multiplier to each child without stacking. TTL and destruction still clean it up normally. Formation must finish before hardening can activate.

Fracture work and its current resistance denominator remain separate from the dent's original depth reference. Increasing resistance raises the work still needed to clear the material, while preserving spent work and the recessed surface. Further impacts can deepen it; stronger material cannot make an old dent look repaired.

Changed files: new `data/SpellHardeningRules.cs`, `simulation/SpellHardeningModel.cs`, `tests/AbilityHardeningSmokeTests.cs/.tscn`; updated follow-up definitions/permissions/previews/activation, `AbilityBody.cs`, `AbilityActionSystem.cs`, `LocalBreachDamage.cs`, solid debug tint/readouts and practice shield/HUD. The existing foundation stress test now finishes queued frees and drains managed resource finalizers before engine shutdown after an observed teardown-time failure. No new loadout slot, editor or persistence system is introduced.

## Paid solid splitting

Slot **5** is a separate split-spear example; slot 1 retains detonation. Launch it toward clear space, then press E/right click **before it embeds or contacts a wall**. The follow-up consumes the original body and replaces it with three thinner projectiles that fan apart. The initial mode partitions the local lateral dimension; it is not arbitrary fragment sculpting or a radial pattern editor.

`SpellFollowUpKind.Split` requires the authority's `Split` permission. Definitions allow 2–8 viable pieces with bounded spread. `SpellSplitModel` owns layout and cost math; `SpellSplitSystem` preflights every child, owner/world body budgets and the complete mana quote before any payment or spawning. Insufficient mana, blocked placement, anchors, embedding/transit, liquid sources and existing local cavities reject without consuming the source or follow-up. Water can still split naturally through cohesion; freezing/thawing uses the existing water rules.

Total volume, mass, remaining/max HP, wear, elapsed lifetime, owner, support/repair/existence rates and original cast identity are preserved or divided proportionally. Symmetric spread preserves mean forward velocity and its added impulse/energy is priced. Children share the already-used follow-up, preventing recursive multiplication. A split cannot renew TTL, heal damage or erase dents/holes. Independent children still collide, take drag/gravity/damage, freeze/thaw where applicable and clean up normally.

Changed files: new `FlightPreviewRules.cs`, `AbilityFlightPrediction.cs`, `SpellFlightPreview.cs`, `SpellSplitRules.cs`, `SpellSplitModel.cs`, `SpellSplitSystem.cs` and two new smoke scenes/scripts. Updated shared motion/preview math, follow-up definitions/permissions/pricing, activation/world capacity, body replacement/lifecycle, player selection/input/HUD/loadout/examples and their integration tests. Recipes remain in memory.

## Ground-up physical generation

Slot **2** now forms a wall from the ground upward rather than placing the full solid instantly. Tap to cast a normal wall or charge its final height/width first. The preview remains cosmetic during charging; after release, both the render mesh and physical box grow. The HUD shows formation progress. Aim down at suitable ground just ahead, then jump onto the forming wall to be lifted. Activate with E/right click after it finishes; Q stops further generation.

`SpellGeneration.GroundUp` requires the `Generation` permission, a solid brick/wall, zero launch/spin, passive control and an upright orientation with a clear supported seed. Instant generation remains available for projectiles and held constructs. The final authored definition is immutable. `SpellGenerationRules` owns seed height, rise speed (2.5m/s), rider budget, lift mass and contact/probe settings; `SpellGrowthModel` owns node-free growth/stat/cost math; `SpellGrowthController` adapts it to physics queries.

The base stays fixed. Current collider, mesh, volume, mass, resistance and HP reflect only the formed part. New matter increases the HP budget without repairing existing damage. Scars, holes and embedded pieces remain fixed to already formed material while the body's center shifts. The full creation and the construct's own generation force/work are paid once at cast time, in the same quote shown by the authoring preview. Stopping early does not refund that prepaid quote or create the remaining matter. Partial ice thawing is limited to the water actually formed.

Each world-up physics-stage growth step finds direct riders, recursively discovers the supported group, sweeps their colliders upward, then pays for their actual lift before moving anything. Characters and movable rigid bodies gain upward velocity. A blocked rider, static/anchored obstruction, ceiling or rider-budget overflow stops at the previous safe height; no crushing damage is implemented. Stacks that cannot be safely swept together stop conservatively. The completed construct retains its requested anchor state. Unanchored partial constructs resume gravity if stopped; anchored partial constructs remain anchored.

Release, disconnection or loss of caster-relative range ends generation while preserving created matter. Insufficient rider-lift mana stops growth; unloaded construction can finish from its prepaid cost. External blast impulses interrupt unanchored growth and move the surviving formed body; anchored bodies still ignore knockback. Sustained-existence failure can still remove the whole construct. TTL, damage and reset apply during formation. Follow-up actions and intentional transformations are rejected while actively forming, without spending mana or consuming the follow-up use. This mode does not implement arbitrary sculpting or general movable-platform networking; the support-pillar follow-up reuses this generation mode.

Changed files: new `data/SpellGenerationRules.cs`, `simulation/SpellGrowthModel.cs`, `runtime/SpellGrowthController.cs` and `tests/AbilityGenerationSmokeTests.cs/.tscn`; updated `SpellDefinition.cs`, `SpellManaTypes.cs`, `SpellManaCostModel.cs`, `AbilityBodyFactory.cs`, `AbilitySimulationWorld.cs`, `AbilityBody.cs`, `LocalBreachDamage.cs`, player practice definitions/HUD/placement, the external impulse interface/explosion adapter, and integration tests. The point-blank correction updates the shared breach-work tuning and recalibrates the explicit diagnostic launch/embedding examples; it adds no distance-based damage exception.

## Repeated-hit local damage and visible openings

A missing practice-arena breach was traced to a Godot 4.5/Jolt contact-normal conversion: the reported world-space normal was being rotated a second time. On a rotated wall this classified a tip-first spear as blunt. The bridge now uses the reported normal directly; a regression test fires the actual practice spear at that rotated wall.

Large/thick targets retain local fracture work from eligible sharp, aligned strikes. An underpowered entry spends energy, adds wear/local HP damage and may embed; its work reduces a later strike's remaining cost at the same host-local channel. The default gate is now a 0.5m path and 4m3 target volume, so the ordinary 0.65m-thick player wall qualifies while tiny pieces/thin slabs still use the simpler rules. Different spots, substantially different axes and larger footprints do not inherit that discount. Stored work is bounded; targets do not require draining their global HP to make a hole. Melt/reshape/reset clear the state. HP-only self-repair currently does not rebuild holes or erase local fracture.

Try this in the physics lab: **Punch-through preset**, change **A speed to 15 m/s**, then **Simulate**. Wait for the impact, press **Fire again**, wait, then fire once more. The tested sequence is two embedded/local-damage hits followed by a third shot clearing the standing wall. The lab preset defaults to a deliberately strong 36 m/s shot for a single-shot demonstration. In the player arena, a normal slot-1 spear embeds and weakens fresh thick rock; three normal hits at the same spot open the channel at the standard starting distance. An offset hit must weaken its own spot. A fully speed-charged spear does more local work; it can still penetrate in one hit when energy exceeds resistance, including close-range hits. A normal point-blank shot cannot open the fresh thick practice wall in one hit. A normal spear also cannot breach a fresh 4m-thick metal wall. The wood stack is three independent bodies: removing its middle block is whole-body destruction, a separate outcome from punching a localized hole in the large rock wall.

Breach work is tuned in one place: `BreachSettings.EnergyPerResistanceVolume` defaults to 1100 (previously 480). The old default made the normal spear overpowered against fresh walls; sharp alignment still requires paying the full remaining local energy cost. Thin/weak objects can still be destroyed outright.

Partial spots now recess the box surface into a bounded bowl, deepening with local work instead of painting a dark mark. Only the struck face dents; strikes from both ends retain independent face recesses while sharing channel work. Meshes/normals rebuild on damage changes, not every physics tick. These are real rendered mesh vertices, but the partial-dent Jolt collider remains the original box: dent depth is presentation, not a claim of physically removed volume or a smaller recalculated collision chord. Spear-shaped hosts retain their original mesh. Melting/reshaping/reset restores the original surface. Local damage progress remains displayed.

Openings use a bounded spatial-shader cutout plus debug tunnel rims, so they can be seen through on the front/back surfaces. Passage remains the analytic full-projectile-fit system; this is not voxel destruction, a rebuilt collision mesh, a fully meshed tunnel interior or character-sized hole traversal.

Once a shot pays for a channel (or fits an existing opening), the accepted pair keeps its collision exception until the entire projectile clears the host. Previously a small amount of sag/spin could fail a cross-section check mid-transit and reactivate the intact wall box around the spear, producing a backward bounce despite recording a hole. Acceptance now commits that passage; fresh/offset/oversized shots still undergo the normal fit/cost checks. This is an analytic passage approximation, not tunnel-side collision geometry.

Existing embeds retain their host-local, non-independent physics state until normal detach/host destruction/TTL rules apply. Opening a channel does not reactivate several overlapping lodged rigid bodies into the completing shot.

### Exact current penetration rules

- No random roll is used. Effective sharpness is `clamp(edgeFineness * abs(tipAxis dot impactDirection) * abs(tipAxis dot contactNormal) - wear, 0, 1)`. The current local-breach gate requires at least 0.65 sharpness, 0.5m of material path and 4m3 target volume; an oversized channel also falls back to ordinary damage.
- Fresh local work is `materialToughness * pathThickness * projectedProjectileArea * 1100 / sharpness`. Available energy is the smaller of contact-point relative kinetic energy (using reduced mass) and the penetrator's linear kinetic energy. Angular motion can influence contact alignment/energy, but cannot invent linear exit energy.
- Under 15% of the remaining work, the strike cannot enter locally and uses ordinary damage/bounce rules. At or above entry but below full cost plus 0.5 exit energy, it spends local work and embeds if both bodies survive. Above that exit threshold, it pays the remaining work, takes wear/damage, opens the channel and continues forward with speed scaled by `sqrt(1 - cost / incomingLinearEnergy)`.
- The damage ledger is a bounded set of channels, not a voxel health grid. Matching requires nearby centers (within half the smaller channel radius), axis alignment at least 0.98 and radii within 20%. Different spots or sufficiently different angles/sizes cannot pool work. Existing hole passage additionally requires the whole new projectile and its path to fit.
- Small aim/position changes, gravity, air drag, spin, distance, partial charge, material/thickness, old damage and worn projectiles can therefore change the outcome. Full speed charge is 1.5x speed, approximately 2.25x launch kinetic energy. Total wall HP remains independent: a nearly healthy wall can have a local opening. Static arena cover/ground are environment colliders, not destructible ability targets.

### Files changed for charging and accumulated breaches

| Files | Change |
| --- | --- |
| `data/SpellChargeRules.cs`, `simulation/SpellChargeModel.cs` (new) | Charge tuning, immutable result math and paid pre-cast session. |
| `data/SpellDefinition.cs`, `runtime/AbilitySimulationWorld.cs` | Charge permission/target validation, growth allocation and cast metadata. |
| `simulation/LocalBreachDamage.cs` (new), `data/BreachSettings.cs`, `AbilityTypes.cs` | Capped host-local work ledger and matching/cap tuning. |
| `runtime/UnifiedCollisionProcedure.cs`, `runtime/AbilityBody.cs` | Correct Jolt normal, local entry/deposit/remaining work, opening lifecycle and optional impact diagnostics. |
| `runtime/BreachSurfaceVisual.cs`, `BreachDentMesh.cs` (new), `BreachOpeningView.cs`, `AbilityDebugView.cs` | Recessed box surfaces/cutouts and preserved material/tint/clear behavior. |
| `player/runtime/PlayerSpellCaster.cs`, `PlayerCharacter.cs`, `PlayerPracticeArena.cs`, `player/data/PlayerPracticeSpells.cs` | Hold/release/cancel, movement policy, fee/charge HUD, growing preview and demo charge targets. |
| `tests/AbilityChargeSmokeTests.cs/.tscn`, `AbilityBreachAccumulationSmokeTests.cs/.tscn` (new), `SpellFoundationSmokeTests.cs` | Charge/actual-input/activation cases, repeated-hit and rotated-wall regression, updated permission expectation; `AbilityPhysicsTestArena.cs` retunes strong-host toughness/fragile HP so the original embed/break-through demonstrations retain their intended boundaries under the new gate. |

Breach resistance correction: `BreachSettings.cs` raises the shared local-work coefficient; `AbilitySandbox.cs` uses an explicitly stronger one-shot demonstration. `AbilityBreachAccumulationSmokeTests.cs` tests the real normal/charged player impacts and independent damage spots. `AbilityBreachSmokeTests.cs`, `AbilityPhysicsTestArena.cs`, `AbilitySandboxSmokeTests.cs` and `AbilityLifecycleSmokeTests.cs` adjust diagnostic inputs to keep their embed/bounce/passage cases on the intended side of the new energy thresholds.

## Diagnostic sandbox

Each side independently configures Brick/Wall/Spear geometry, material, dimensions, launch speed, yaw, spin, support, and air drag. Material presets include Rock, Metal, Water, Ice, and Wood. The camera/floor fit the configured pair.

This is deliberately a **physics diagnostic UI**, not the future player workshop. It retains labeled density, HP, and toughness overrides for regression experiments. Those overrides are not available on `SpellDefinition`; `ToPlayerDefinition()` discards them and derives properties from the selected preset. Player HP budget scales with material volume, so thicker geometry adds matter and protection.

- **Simulate** atomically checks the two initial cast prices and launches both sides.
- **Reset / R** clears tracked casts, repeated shots, split pieces, openings, and pending commands; it restores stationary previews and refills mana without erasing draft inputs.
- **Anchored** fixes a body at floor height, ignoring initial speed/spin and blast recoil. Damage and embedding still apply.
- **Ballistic** uses free gravity/air drag. **Levitate** pays to cancel gravity. **FollowCaster** pays bounded forces/torques to follow the captured caster-relative pose. The optional speed motor pays to maintain launch speed; it is not used while following a held pose.
- **Actions, mana & liquid** expands follow-up selection, propel speed, blast radius, existence upkeep, repair rate, control range, TTL, liquid drag and shape holding.
- **Activate** applies the selected action to this side's eligible casts, newest first, until the budget is exhausted. **Fire again** adds another cast without clearing walls or openings. Repeat Z offset changes the next shot's lane.
- **Freeze / thaw** is a separate diagnostic bulk transformation of owned water/ice, paid atomically. It is useful for tests independent of the authored follow-up.
- **Release** stops voluntary support, shape holding, and repair. Created matter falls naturally; explicitly sustained matter loses existence on its next tick.
- Caster X/Y/Z, connection state, and repeat-shot offset remain editable while running. Right-side propulsion aims left by default.

Previews do not move, collide, age, or spend upkeep. The summary shows mass, volume, resistance, creation/launch cost, force/shape rates, existence rate, maximum repair rate, and an activation estimate. Rates and activation prices are estimates from launch state: live movement, damage, remaining water volume and split-piece count affect actual payment. The two sides share a mana pool for experiments; the gameplay API accepts a separate wallet for each caster.

## Definitions, instances, and activation

`SpellDefinition` is the reusable authoring record. Material density, toughness, phase and per-volume HP budget come from `MaterialPreset`. Form volume and edge complexity come from `AbilityShapeMetrics`. `Compile()` validates and calculates static properties; `CompiledSpell.Describe()` and `AbilityConfiguration.Describe()` share `SpellStatPreview` and the execution cost models. `SpellStatSummary.BarFractions()` exposes normalized values for future UI bars; bars do not impose simulation limits.

`SpellPermissions` is supplied by the trusted caller. Its feature flags can eventually come from progression. Current basic feature permissions and authoring limits are validated before spending mana or allocating nodes. This is an in-process authority boundary, not an implemented network/security layer.

Every `SpellCastInstance` has a monotonic ID, a definition snapshot (or an explicitly diagnostic profile), owner, wallet, follow-up, use state, and body members. A new cast never inherits another instance's damage. Split ice pieces retain the original ID; independently simulated pieces do not become extra casts or extra follow-up uses. Changing a reusable definition does not change an existing instance. IDs are not recycled by reset.

`AbilitySimulationWorld` owns registration and deferred gameplay commands. Initialize it with the arena's `Node3D` body root. Gameplay requests must run from its command stage, never a contact callback:

```csharp
// Trusted setup registers the wallet, permissions, equipment and server spatial adapter.
var session = world.RegisterCaster(caster, wallet, permissions,
    new[] { definition }, placementResolver, castInterval: 0.2f);
// Submit from the safe physics command stage. No recipe/wallet is taken from the request.
world.Enqueue(() =>
{
    if (!session.TryCast(new SpellCastRequest(definition.Key, currentPose),
        out SpellCastInstance? cast, out string error))
        GD.Print(error);
});
world.Enqueue(() => session.Activate(definition.Key));
// The trusted physics controller also calls session.Tick(delta).
```

Pass a null spell key to activate across the owner's spells. The default budget policy stops at the first unaffordable eligible cast; `SkipUnaffordable` is an explicit alternative. Invalid, used, out-of-control or empty casts are skipped. Insufficient mana does not consume the rejected cast's follow-up.

A split cast activates atomically as a group. Each independent piece's detonation has a blast and price; the group must afford the total. Affordable detonations are committed before their damage is applied, so nearby paid walls all explode even if one blast destroys another source. Propulsion exits held-position control, can release an anchored wall, and captures a fresh flight/motor target. Its direction uses the caster's current orientation. Freeze/thaw discard only physically unviable points after successful payment.

One follow-up use per cast is the current bounded implementation. Repeatable follow-ups and their limits are a future design decision. Activation selection and unaffordable-cast policy are deliberately API options rather than permanent input-design decisions.

## Mana effects and lifetimes

| Paid behavior | When mana/control fails |
| --- | --- |
| Levitation / guided support | Magical force stops; matter retains momentum and gravity/drag continue. |
| Water shape holding | Shape spring stops; natural cohesion/rounding continues. |
| Self-repair | HP recovery stops; remaining wall/ice stays intact. |
| Sustained existence | Entire affected construct/piece disappears on that physics tick. |

Existence is paid first, then motion/shape, then repair. Repair only charges for HP actually restored and does not repair wear. Healthy objects have no repair bill. In-range connected casters may regain support/repair when payment becomes possible; explicit release remains latched. Existence failure is terminal.

Created player spells require a positive lifetime; the current default is **45 seconds**, bounded by authoring limits. Repair or levitation does not bypass this timer. Sustained-existence spells may use lifetime zero while continuing to pay. Their initial material-creation charge is zero, but a launch still pays for its impulse/energy. Existence price is derived from the normal material-creation quote. Rates and HP budgets are distributed proportionally when water freezes into pieces, preventing duplicated bills or HP.

The diagnostic sandbox also defaults to 45 seconds but allows an explicit zero TTL override for tests. Raw low-level recipes may disable TTL for fixture setup; player definitions cannot do so for ordinary created matter.

Cleanup reasons distinguish destroyed HP, physical liquid dispersion, expiration, out-of-bounds, lost existence and reset. Bodies expose a removal event for future crumble/dry/fizzle effects. Those expiration VFX are not yet implemented; removal currently hides/frees the body and logs its reason. Water points independently disappear below the configured floor threshold (default -20m). Surviving embedded objects detach when their host dies and retain their own age/HP. No arbitrary horizontal-distance cleanup is used.

Recipes remain in memory. Disk saving and battle loadouts are still deferred.

## Existing collision and water simulation

Solid interactions use shared properties, collider geometry, cached pre-impact linear/angular motion, contact position/normal, orientation, HP and wear. They do not branch on named shape/material matchups. Contact reports are deduplicated and small impulses ignored. Contact callbacks enqueue data; structural mutations run outside those callbacks.

Ordinary solid outcomes include mutual shatter, surviving break-through, local-space embedding, or Jolt bounce. An embedded body follows its host without an independent physics joint. Charging tint in the old diagnostics is cosmetic; the separate player pre-cast charge system changes the finalized cast properties.

Sharp aligned impacts can breach sufficiently thick/large targets using local thickness/resistance cost instead of draining total wall HP. Successful passage spends energy, damages locally, adds wear and restores forward travel. Insufficient exit energy may embed; thin/tiny/blunt/slow hits use ordinary outcomes. Persistent wall-local cylindrical openings admit later fitting bodies and water points. Oversize and offset hits still collide. Surface shader cutouts and debug rims mark openings; physical breach-cavity collider subtraction and fragment generation are not implemented.

Water uses a capped 8/16/24-point cluster with mass/volume shares, neighboring cohesion, repulsion, velocity alignment and per-group rounding. Independent coherent groups can separate. Isolated/stretched/scattered samples dissipate; running out of control mana alone does not delete naturally cohesive created water. Water has no solid HP/shatter response. Walls scatter samples, solids experience drag and stir the water, and blasts impart radial point momentum/scatter even when only the cluster fringe is in range.

Freezing retains viable groups and makes each an independent ice body. Thaw preserves surviving volume, age and motion. Paid freezing preflights owner/world body limits before payment or particle pruning. Initial gameplay casts enforce those limits too. These bounded limits are a foundation, not a measured multiplayer capacity guarantee.

The original five scenarios remain in `scenes/tests/AbilityPhysicsTestArena.tscn` (F6): rock impacts, directional sharpness, embedding, water/ice, and explosions. Keys 1–5 select scenarios; F changes phase, X detonates, M drains mana, C provides cosmetic charge feedback, and R resets. They use paid levitation/no air drag to isolate collision responses.

## Tuning ownership

| Definition | Owns |
| --- | --- |
| `data/AbilityRules.cs` | Motion/collision coefficients, air defaults, explosion parameters/pricing, repair/existence coefficients, authoring/body limits and lifetime defaults. |
| `project.godot` — physics gravity | Single environment gravity setting used by Jolt and read by `ProjectAbilitySettings` and installed as `AbilityEnvironment` values for water/support/estimates. |
| `data/AbilityConfiguration.cs` — `MaterialPreset` | Material density, toughness, HP budget, phase, complexity and preset appearance. |
| `data/SpellManaTypes.cs` — `SpellManaTuning` | Creation, launch, force-time/work, transformation and shape-hold prices. |
| `data/SpellPillarRules.cs` | New column dimensions/material bounds, count/deadline/clearance and activation pricing. |
| `data/SpellHardeningRules.cs` | Absolute resistance multiplier bounds/default and strengthening price coefficients. |
| `data/FlightPreviewRules.cs`, `data/SpellSplitRules.cs` | Cosmetic prediction budgets and bounded partition/pricing settings. |
| `data/SpellGenerationRules.cs` | Seed/rise speed, lift mass/budget, support/contact settings; generation pricing references existing mana tuning. |
| `data/BreachSettings.cs` | Local breach thresholds, costs, damage and wear. Optional Godot project settings explicitly override selected defaults. |
| `data/WaterPoint.cs` — `WaterClusterSettings` / `WaterTuning` | Point cap, sample selection, cohesion, dispersion, surface response and drag tuning. |

Numerical tolerances, mathematical factors, geometry topology, diagnostic scenario inputs and UI layout values are not balance settings. The simulation is a tunable gameplay approximation, not a calibrated real-world material/fracture model.

## Changes in this foundation pass

| Area | Files | Change |
| --- | --- | --- |
| New data | `AbilityRules.cs`, `SpellDefinition.cs` | Shared rules; validated immutable player definitions, compiled stats and authority permissions. |
| Existing data | `AbilityRecipe.cs`, `AbilityConfiguration.cs`, `SpellManaTypes.cs`, `BreachSettings.cs`, `WaterPoint.cs` | Existence/repair, preset conversion, lifetime defaults, expanded previews, owned tuning and no copied breach fallbacks. |
| New simulation | `SpellStatPreview.cs` | Shared authoring estimates for cast, sustain and activation. |
| Existing simulation | `SpellManaCostModel.cs`, `AbilityMotionModel.cs`, `UnifiedCollisionProcedure.cs`, `WaterClusterSimulation.cs`, `ExplosionSystem.cs` | Read owned tuning, price sustained existence correctly, honor actual tick rate, separate paid blast execution. |
| New runtime | `AbilityEffectController.cs`, `AbilitySimulationWorld.cs`, `SpellActivationSystem.cs` | Independent upkeep failures; reusable world and cast groups; ordered affordable activation. |
| Existing runtime | `AbilityBody.cs`, `AbilityMotionController.cs`, `AbilityActionSystem.cs`, `WaterClusterRuntime.cs`, `WaterPointEnvironment.cs` | Removal reasons, actual repair, split identity/rate conservation, flight transition, capacity preflight and tuning references. |
| Sandbox | `AbilitySandbox.cs`, `AbilityConfigurationPanel.cs` | Use shared world; expose activation, repair/existence controls and previews; label diagnostic density; default TTL. |
| Tests/setup | `SpellFoundationSmokeTests.cs/.tscn`, `project.godot`, `README.md` | Foundation regression scene, remove copied default overrides, document contracts/status. |

## Verification

Validated with Godot **4.5 stable .NET**, built-in Jolt, .NET SDK **8.0.404**, and OpenGL Compatibility on Windows. Build: **0 warnings, 0 errors**. Twenty-five headless scenes cover the existing physics and new authoring/runtime boundaries. Intermittent native Jolt job-budget warnings have appeared during accelerated automated runs; all assertions completed successfully. These engine-runtime warnings remain a performance investigation item. Compiler diagnostics remained at zero.

Checks by scene:

| Scene | Checks |
| --- | ---: |
| `AbilityPhysicsSmokeTests` | 33 |
| `AbilityBreachSmokeTests` | 51 |
| `AbilityWaterSmokeTests` | 34 |
| `AbilitySandboxSmokeTests` | 20 |
| `AbilityLifecycleSmokeTests` | 45 |
| `AbilityManaMotionSmokeTests` | 42 |
| `SpellFoundationSmokeTests` | 58 |
| `PlayerCastingSmokeTests` | 56 |
| `AbilityBreachAccumulationSmokeTests` | 50 |
| `AbilityChargeSmokeTests` | 48 |
| `AbilityGenerationSmokeTests` | 35 |
| `AbilitySplitSmokeTests` | 21 |
| `AbilityFlightPreviewSmokeTests` | 24 |
| `AbilityHardeningSmokeTests` | 41 |
| `AbilityPillarSmokeTests` | 38 |
| `AbilitySpikeSmokeTests` | 41 |
| `AbilityArchitectureSmokeTests` | 33 |
| `AbilityAuthoredFlightSmokeTests` | 46 |
| `AbilityCombatSmokeTests` | 46 |
| `AbilitySurfaceConstructionSmokeTests` | 53 |
| `AbilityStackLiftSmokeTests` | 29 |
| `AbilityDirectionalGrowthSmokeTests` | 79 |
| `AbilityAuthoringSmokeTests` | 45 |
| `AbilityWorkshopSmokeTests` | 56 |
| `AbilityWorkshopInteractionSmokeTests` | 22 |
| **Total** | **1046** |

The menu/readiness/test-room update builds with **zero compiler warnings/errors**. All **29 headless suites / 1,199 checks** pass. Rendered suites pass **42 creation-flow**, **57 thread-forge**, **44 clay**, **45 precision interaction**, and **65 player-casting** checks (253 total). New coverage includes explicit required choices, invalid/missing inputs, anchoring, slot document retention, immutable test snapshots and library copies, element filtering, outward render normals, ground mouse gestures, playable casting/reset/return, direct-entry rejection and unfinished workspace restoration. Recipes and the spell library remain session-only.

The direct-gesture UX pass builds with zero compiler warnings/errors and passes 56 rendered thread-forge checks, 41 headless thread checks and 33 architecture checks. It verifies drag-drawing, whole-surface pulling, release-to-form, atomic undo, automatic face attachment, Alt bypass, contextual Pointed, cancellation, click safety, consistent wheel zoom and on-demand exact controls. Gesture handling is isolated in `sandbox/ThreadForge.Interaction.cs`; geometry, formation appearance and physics rules are unchanged.

The thread-forge update builds with **zero compiler warnings/errors**. All **28 headless suites / 1,158 checks** pass. Rendered verification passes **48 thread**, **44 clay**, **45 precision interaction**, and **65 player-casting** checks. Coverage includes empty-air startup, convex outline validation, real volume/taper, wall/spike attachment, spear continuation, separate objects, deterministic bounded web traces, cosmetic/stat separation, mouse drawing and pulling, face picking, undo/cancel, live casting, equip and player return routing. Both previous editors remain tested and available.

The clay-forge update builds with **zero compiler warnings/errors**. All **27 headless suites / 1,117 checks** pass. Rendered suites pass **44 clay-forge**, **45 retained workshop interaction**, and **65 player-casting** checks. Verification includes local brush geometry/costs, sharpness, stroke undo/cancel, preserving precision recipes, actual test-wall impacts, equipping and casting a sculpture through the playable character. A native Jolt job-budget warning appeared once during the accelerated directional-growth suite; its normal-cadence rerun passed cleanly.

The active-focus update passes all 26 headless suites (1,076 checks, including 25 new focus checks), with a zero-warning/error build. Rendered interaction and player-casting suites also pass (45 and 65 checks). It adds `simulation/SpellFocusModel.cs`, shared by the workshop estimate, placement preview, cast reservations and runtime/action accounting. `AbilityFocusSmokeTests.tscn` verifies passive launches at full focus, independent geometry, active cast rejection, retained ownership, guided-flight completion, repair and freeze/thaw focus transitions.

The library interaction update builds with zero warnings/errors and passes 45 rendered camera/placement checks, plus 27 headless interaction, 56 workshop, 33 architecture and 56 player-casting checks. Coverage includes inverted orbit, left-drag isolation, support planes and inclined grid snapping, library drag/drop/cancel, double-click placement and empty-scene origin behavior.

The workshop UX pass ran all 25 headless scenes (1,046 checks) and four rendered suites (202 checks: interaction, workshop, player casting and authored flight). It adds 22 model/scene checks and 9 rendered input checks (31 total in its rendered scene), covering camera isolation, convex picking, exact preview/confirm/cancel, transformed library placement/charge volume, surface snapping, drag grouping/undo, physical orbit/pan/zoom, Esc and viewport click placement.

The workshop pass ran all 24 headless suites (1,024 checks). Its 56 new checks cover primitive geometry/volume/topology, exact component connectivity, overlap mass estimates, immutable libraries/loadouts, material affinity, focus atomicity/release/range, fan velocities, weighted geometry charging, growth validation, damage-triggered repair billing and actual player equipment/casting. Rendered verification includes the workshop plus player, authored-flight, preview, directional-growth and surface suites (335 checks), and a separate physical-input editor/library/equip/cast/release/return flow.

The authoring pass ran three targeted headless suites (131 checks: authoring, architecture and surface construction) and two rendered suites (104 checks: authoring and surface construction). The new authoring suite covers history/branching/budgets, grouped edits, invalid drafts, permission changes, cache reuse, immutable snapshots, real authoritative registration/casting, live-body isolation and lab integration. Its rendered run adds Ctrl+Z/Ctrl+Y/Ctrl+Shift+Z checks (48 total in that scene).

The directional-growth pass ran six rendered regression suites (310 checks): directional growth, stack lifting, generation, pillars, player casting and surface construction. Preview/completed lab layouts were also inspected with the actual rendered engine. A managed-binding shutdown failure after passing player assertions was addressed by explicitly freeing the player practice tree and finalizing wrappers before quitting that test harness; its rerun exits cleanly.

The directional-growth suite checks stable right-handed frames, authoring permissions/validation/quotes, native growth in six axis directions and an arbitrary slope, fixed bases, full mass, preserved HP damage and scars/openings, atomic seed/support rejection, conservative obstruction against a movable body, prepaid zero-balance completion, release/gravity, caster range, TTL, actual registered player casting, preview atomicity/range/cover/self-overlap, ceiling selection and all lab directions/obstacles/reset/locking. Its rendered run adds Space/R checks (81 total in that scene).

The stack-lift suite verifies recursive discovery, exact full-group/registered-character pricing, no-mutation planning and rejection, duplicate seed handling, unrelated-body exclusion, momentum preservation, rotated/offset compound colliders, rider/shape/query caps, invalid movement, live stacked growth, ceiling/fixed-top obstruction, creation-only mana, draft locking and cleanup. Its rendered run also checks Space/R input (31 total in that scene).

The surface-construction suite verifies six right-handed face frames, partial-grid centering/separation, exact plane fit, default compatibility, oriented bounds, real six-face growth on tilted hosts, pricing/HP/edge axes, tight spacing, blocked seeds, hole/root checks, irregular-hull rejection, unanchor detachment, lab preview-to-physical agreement, draft locking, probe/host destruction/reset and invalid/blocked downward growth. Its rendered run adds Space/B/R controls (56 total in that scene).

The combat suite covers health validation/death/reset, shared sharpness/wear/resistance, normal orientation and noise gates, stationary blunt/tip behavior, native projectile/manifold contacts, physical grown spikes, self/friendly policies, blast falloff/knockback/cover and breach openings, player/target damage, defeat/charge cancellation, surviving matter after caster death, blocked casting while defeated, physical knockback, enemy casting/hits/death/recovery and cleanup. Its rendered run adds three F2/F2/R input checks (49 total in that scene).

The authored-flight suite checks authoring/permission/cap bounds, immutable paths, bounded yaw/pitch forces, line/ring layout, whole-group cost/mass/charge summaries, tiny-fee accumulation, shared cast identities, independent HP, group activation, atomic mana/space/range/capacity rejection, live curved Jolt motion versus prediction, captured launch frame, release/range/no-mana behavior, native cover contacts, path supersession, multi-branch guides, preview cost and slots 8/9/reset. Its rendered run adds four actual 8/9/mouse/E/0 checks (50 total in that scene).

The architecture suite checks compiled data/rule dependency boundaries, invalid/valid drafts and field issues, immutable compiled snapshots, typed/legacy action pricing, charged typed payloads, authoring/runtime handler coverage, repeatable pure collision outcomes, equipped-key/origin/placement rejection, session-owned wallets, cooldown, paid charge/replay protection and environment bootstrap.

The player suite covers real floor movement, speed/diagonal limits, jumping/landing, camera aim, live caster pose, input mappings, queued selection snapshots, exact player spending, cooldown rejection, wall placement/blocking/propulsion, separate-owner isolation, held support/release/no-mana behavior, water freezing, blocked/self-enclosing placement, reset and out-of-bounds recovery. A rendered run of the same scene adds **9 local input checks** (65 total in that scene), covering cursor capture without firing, actual mouse/key dispatch, equipment HUD changes, wall activation, reset and Esc.

The spike suite covers bounds/permissions, exact pricing, independent HP and material, host/cavity preservation, safe obstruction, payment/capacity rejection, release/range, detach on host damage/transform/thaw, TTL, real Jolt tip-versus-side impacts, formation gating and slot-seven/reset. A rendered run adds four physical 7/mouse/E/0 input checks (45 total in that scene).

The pillar suite covers authoring/permissions/bounds, exact creation pricing, source preservation/release, independent material and cast identity, physical lifting, bounded deadlines, one-use rules, mana/ground/footprint/range/capacity rejection, blocked/no-mana growth, multi-member all-or-nothing creation, sustained-source cleanup and the sixth practice slot/reset. Its rendered run adds four physical 6/mouse/E/0 checks (42 total in that scene).

The hardening suite verifies permissions/bounds, exact pricing, preserved damage/wear/geometry/holes/embeds, dent depth under changed resistance, atomic mana/range/multi-member rejection, extra hardened-matter pricing, phase/material/reshape/split interactions, generation gating, real Jolt impact and breach comparisons, player support/release/reset and TTL. A rendered run adds three mouse/E/Q checks (44 total in that scene).

The split suite verifies paid replacement, mass/volume/HP/momentum conservation, wear/TTL/identity, one-use limits, atomic mana/space/capacity rejection, cavity protection, ice/thaw and cleanup. The flight/selection suite verifies pure force predictions, a real gravity/drag comparison against Jolt, obstruction/charge guides, zero preview cost, None/cancel/queued-input safety, continuing held upkeep and the fifth-slot split. Its rendered run adds three keyboard/button checks (27 total in that scene).

The generation suite covers permission/input validation, exact pricing and atomic rejection, incremental colliders/stats, fixed-base geometry, non-healing growth, lodged-piece/scar/opening positions, rigid/player lifting, obstruction, lift mana, release/gravity, partial-ice conservation, caster range, blast interruption, TTL and reset.

The accumulated-breach suite also verifies actual recessed vertices, deeper repeat dents, one-/two-sided damage, bounded mesh size and lighting normals. The breach suite now reproduces transverse drift/spin after acceptance and verifies forward exit, restored pair collision and no duplicate damage.

The accumulated-breach suite covers local cost credit/matching/caps, repeated impacts, offset/axis/size isolation, intact global HP, host transforms, material restoration and the actual rotated practice wall: normal-stop/repeated-hit, offset isolation, point-blank stopping, charged local work and reinforced-metal resistance. The charge suite covers permission/limit validation, time/fees/taps, released aim, speed/volume/radius, actual charged-vs-normal blast reach, cancellation, insufficient mana, placement failure, movement slowdown/lock and reset. Its rendered run adds **4 held-input/HUD/cancel checks** (52 total in that scene).

The foundation suite covers material-derived stats, invalid/unimplemented features, permissions, immutable cast snapshots, rejected-cast atomicity, deferred commands, lifetime cleanup, actual repair billing, existence failure, newest-first activation budgets/policies/scopes, neighboring blasts, held-wall launch, split-cast atomicity, conserved upkeep, capacity preflight and sandbox integration.

Repeat with your Godot .NET executable on PATH:

```powershell
dotnet build SuperpowerGame.csproj
$scenes = 'AbilityPhysicsSmokeTests','AbilityBreachSmokeTests','AbilityWaterSmokeTests',
    'AbilitySandboxSmokeTests','AbilityLifecycleSmokeTests','AbilityManaMotionSmokeTests','SpellFoundationSmokeTests','PlayerCastingSmokeTests','AbilityBreachAccumulationSmokeTests','AbilityChargeSmokeTests','AbilityGenerationSmokeTests','AbilitySplitSmokeTests','AbilityFlightPreviewSmokeTests','AbilityHardeningSmokeTests','AbilityPillarSmokeTests','AbilitySpikeSmokeTests','AbilityArchitectureSmokeTests','AbilityAuthoredFlightSmokeTests','AbilityCombatSmokeTests','AbilitySurfaceConstructionSmokeTests','AbilityStackLiftSmokeTests','AbilityDirectionalGrowthSmokeTests','AbilityAuthoringSmokeTests','AbilityWorkshopSmokeTests','AbilityWorkshopInteractionSmokeTests'
foreach ($scene in $scenes) {
    godot --headless --path . --fixed-fps 120 "res://scenes/tests/$scene.tscn"
    if ($LASTEXITCODE -ne 0) { throw "$scene failed" }
}
```

Each scene exits with code 0 and a PASS summary, or code 1 on failure. Run them serially to avoid unrelated Jolt worker-pool contention. The rendered player arena, placement preview, actual input flow and diagnostic sandbox are also checked at 1280 × 800. To repeat the rendered input pass (it briefly captures the cursor and exits automatically):

```powershell
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/PlayerCastingSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityChargeSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityFlightPreviewSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityHardeningSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityPillarSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilitySpikeSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityAuthoredFlightSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityCombatSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilitySurfaceConstructionSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityStackLiftSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityDirectionalGrowthSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityAuthoringSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityWorkshopSmokeTests.tscn
godot --path . --fixed-fps 120 --rendering-method gl_compatibility res://scenes/tests/AbilityWorkshopInteractionSmokeTests.tscn
```

## Remaining backlog (original item numbers)

8. **Generation extensions:** non-box forms, authored growth patterns and advanced construction/stability behavior. Ground-up and arbitrary static-surface-normal box generation, bounded upward stack lifting, safe obstruction, atomic lift payment and cancellation are implemented.
9. **Remaining follow-up operations:** general authored reshaping, arbitrary mesh-surface attachments and moving-host attachments. Bounded solid splitting, paid hardening, support pillars and six-face row/grid spikes on anchored boxes are implemented. Propulsion, redirection to current aim, detonation, freeze/thaw and sustained repair already have runtime foundations; repeatable follow-up limits remain undecided.
10. **Trajectory extensions:** editor curve/pattern authoring, additional layouts, homing/waypoints and optional paid orientation tracking. Bounded line/ring formations, fan spread, timed yaw/pitch steering and multi-branch shared-force guides are implemented.
11. **Combat extensions/feedback:** armor equipment, additional AI/navigation/tactics, healing/control effects, character penetration/attachments and richer cover exposure; shared readable audio/VFX and expiration effects. Health, solid/tip hits, blast cover/knockback, policy filtering, defeat/reset and an opt-in ranged enemy are implemented.
12. **Workshop extensions:** axis-constrained transform/resize gizmos, richer geometry-library management, progressive compound growth and additional shape tools. Camera orbit/pan/zoom, click selection, view-plane dragging and preview/confirm placement are implemented. Staged primitive assembly, session geometry library, live costs, one-element/four-slot loadouts, focus and create/test/equip are implemented. Activation has its own editor in Thread Forge; custom splitting and growth extensions remain future work.
13. **Saved spells/loadouts:** persistence, names/duplication/editing, equipped loadouts and rule-version revalidation.
14. **Progression:** starting limits and unlocks; progression-sensitive validation. PvP scaling remains undecided.
15. **Multiplayer:** an early two-player authority/replication test before expanding the workshop substantially, then validated cast/activate requests, state synchronization and client smoothing. Current APIs are an in-process boundary, not a network implementation.
16. **Performance:** measured body/point/geometry budgets, settled-construct optimization, cosmetic separation and multiplayer stress testing at the intended player count.
17. **More elements:** resolve fire/projectile/solid interactions, passable damaging fire regions, steam/gas and later elemental reactions.
18. **Physical destruction geometry:** carved dent/tunnel collision meshes and further fragment/chunk geometry; current dents are recessed render meshes and holes use analytic passage.

Still open: final charge movement/balance settings (both slowdown and lock are supported), advanced editor interactions, PvP progression scaling, fire/steam rules, target match size and repeatable follow-ups. Activation scope and unaffordable-cast policy remain API options; the practice controls use selected-spell scope, one follow-up per cast, stopping at the first unaffordable eligible cast.


## Regular polygons and solid form controls

Choose **Regular**, set **Sides** (3-12), then drag from the center toward a corner. Change Sides again while the outline is pending without losing its radius, orientation, position or depth. Choose **Full** for a prism, **Pointed** for a pyramid/cone, or **Bladed** for a double-beveled solid. Pull upward for height/thickness, or use Adjust for an exact value. Rectangle and Circle still work; Draw outline supports up to 12 convex corners. Attach separate forms on faces to build more complex spells. Concave outlines and continuous freehand strokes remain deferred.

`ThreadFormModel` constructs the solids without scene dependencies. `ThreadSolidForm` and the bounded side-count rules live in data; `ThreadForge.Shapes.cs` owns only editor interactions. The shared hull limit is 32 vertices (the clay brush keeps its existing smaller limit). Each outline caches only its latest built section, avoiding repeated hull work for an unchanged preview. Blade cutting direction is derived when formed, transforms with the piece and feeds the existing orientation/wear rules at collision time. Render meshes and Jolt colliders use the same vertices; volumes, mass and mana quotes reuse the normal bake/compile path. No alternative named-shape collision rules were introduced.

Verification: the build has **zero compiler errors and warnings**. The 30 headless suites passed **1,358 assertions**, including 159 new shape checks. Six rendered suites passed **413 checks**, covering real polygon drag input, thread forging, menu/test-room flow, clay, precision interaction and player casting. An initial breach-suite Jolt job-capacity warning did not recur on recheck. The lifecycle suite's exit crash was fixed by freeing its test sandbox and draining native resources before runtime shutdown; its 45 assertions and clean exit were verified afterward. The new scene is `scenes/tests/ThreadShapeSmokeTests.tscn`.


## Third-person play-feel verification

The play-feel pass builds with **zero compiler errors or warnings**. All **31 headless suites / 1,379 assertions** passed, with the breach suite rechecked after updating its charged-shot assertion to accept a completed opening as well as increased remaining local damage. A completed breach clears local fracture bookkeeping, so checking that bookkeeping alone incorrectly rejected a successful charged penetration. Four rendered suites passed **188 checks**: player feel 24, player casting 65, workshop menu/test-room flow 42 and thread forge 57. Rendered coverage includes physical Shift/Space input, actual cone casting, visible avatar/camera framing and editor return flow; an ignored screenshot was inspected at `.tools/player-feel.png`. Camera obstruction, all four basic cast modes, gravity, movement response, cached sound streams, bounded effects and existing authority/phase/combat systems are covered. The original jump landing test now waits for the taller jump's complete flight.


## Starter balance verification

Build: **zero compiler errors/warnings**. All **32 headless suites / 1,411 assertions** passed; the sandbox preview test now compares against its starting HP instead of the obsolete literal 100. One initial lifecycle run produced the known Jolt job-capacity warning while passing all assertions; its clean recheck passed without warnings. Three rendered suites passed **105 checks** (balance 32, player feel 24, combat 49), including the same measured damage and breach shot counts.

Changed files: `scripts/player/data/StarterCombatTuning.cs` (central equipment/target numbers), `StarterPracticeSpells.cs` (normal recipes consume those numbers), `scripts/player/runtime/PlayerPracticeArena.cs` (starter wall size/label), `scripts/combat/data/CombatRules.cs` (shared actor health/damage), `scripts/abilities/data/AbilityConfiguration.cs` (rock durability preset), `BreachSettings.cs` (penetrator attrition), the new balance test/script scene, existing combat/sandbox checks for the updated budgets, and this setup guide. Density, mana pricing, movement, editor controls, collision priority, breach size/energy gates and persistent-hole behavior were preserved.


## Earth Trial: first staged combat level

Choose **Play Earth trial** from the main menu (or run `scenes/encounter/EarthTrial.tscn`). Press **Enter / Begin trial** to start. Use the four starter Earth spells with normal movement/casting controls; **R** resets the entire trial, **Tab** returns to the main menu, and **Esc** frees the cursor. The arena includes cover, a raised platform and a step. Its fixed arena geometry is currently indestructible; summoned guardian/player walls use ordinary damage and breach rules.

The three stages are seven **10-HP Skirmishers** (attack only, vulnerable to one clean starter hit), three **140-HP Guardians** (bolts plus timed anchored cover), and one **650-HP Boss**. The boss cycles a spreading three-projectile volley, a single heavy sharp lance, and a falling boulder aimed at a locked marked position. Preparation text and the boulder's ground marker give time to react; attacks do not continuously retarget during windup. Enemy spells spend mana and use the shared casting, collision, damage, body-budget and lifetime systems. Guardians' walls are large enough for localized breach. Boss volley lifetime is bounded so lingering ricochets do not routinely block its next lance.

Health and mana restore between stages after a short break. Player mana recovers at 8/s after 1.5 s without casting/charging in this level only. Defeat stops enemies; victory clears remaining spell bodies. Retry clears enemies and spells, restores the player and returns to the ready screen. Enemy focus registrations and cached sound ownership clean up on scene exit/retry.

Modules: `scripts/encounter/data/EncounterRules.cs` owns profiles/spell recipes; `runtime/EncounterEnemy.cs` owns intent, local steering, telegraphs and spatial placement checks; `runtime/CombatEncounter.cs` owns stage progression, arena fixtures, recovery and HUD. The simulation layers retain all damage and spell rules. A small world API removes departed casters' focus-limit entries.

This is the first offline combat slice. Enemy movement uses local obstacle probes and circling, not a full navigation/pathfinding system; complicated mazes or large player-built enclosures can still trap them. Placeholder silhouettes, audio and particles remain. The broader roadmap still includes richer collision-result feedback and sub-entry chipping, disk persistence, activation/flight authoring, progression, networking, new elements and finished art.

Verification: zero compiler errors/warnings. The new encounter suite passes 13 checks headlessly and with rendering, covering wave profiles, movement, recovery, guardian defenses, all three boss telegraphs and actual spell commits, victory, defeat and retry. Existing combat (46), balance (32) and workshop-flow (40) headless checks also pass. The rendered arena screenshot was inspected. One accelerated headless encounter run reported the existing Jolt job-capacity warning while passing assertions; the rendered run completed cleanly.


## Fight with your created loadout

Finish/equip one or more abilities, return to the four-slot page, and choose **Fight with loadout**. This opens `scenes/encounter/WorkshopTrial.tscn`, using the same three-stage encounter as the starter Earth trial. Any supported single-element workshop loadout can enter. The main-menu **Play Earth trial** still uses the four starter Earth examples.

Admission requires at least one equipped spell and validates recipe compilation, matching element, per-cast mana capacity and initial focus requirements. The slot page explains why entry is unavailable. Directly opening the custom trial without valid equipment displays a safe return screen. Only equipped recipes enter; unfinished editor drafts are not silently equipped. Initial selection is None; 1-4 and the HUD buttons keep the original slot numbers, with empty slots disabled. Charge, placement, water, gravity, custom geometry, mana and focus run through the existing player/world systems. Custom geometry's compiled dimensions are captured for correct spawn clearance.

The trial snapshots equipment on entry. Retry and stage transitions preserve that snapshot; they cannot change the saved session recipes or editor history. **Tab / Back to abilities** returns to the same loadout page. Drafts, setup choices, spell library and geometry remain in memory as before; workshop persistence now restores these across launches. Activation authoring is available through the separate Thread Forge Activation window.

Modules changed: `scripts/encounter/data/EncounterEquipment.cs` is the scene-independent admission/snapshot adapter; `CombatEncounter.cs` selects starter or authored equipment and supplies safe return/slot UI; `scripts/sandbox/AbilityWorkshopMenu.cs` exposes admission status and the launch button; `WorkshopTrial.tscn` configures the shared encounter scene. `EncounterLoadoutSmokeTests.cs` and its scene exercise real custom casting, sparse slots, immutable snapshots, retry, stage transitions, budget rejection and document preservation.

Verification: zero compiler errors/warnings; **89 targeted headless checks** passed (custom trial 11, staged encounter 13, workshop flow 40, focus 25), plus **11 rendered custom-trial checks**. The rendered loadout HUD was visually inspected. Saving/loading, richer impact events, activation editing, progression and networking remain subsequent roadmap work.


## Local workshop saves

Loadouts, equipped spells, spell-library entries, geometry-library entries, unfinished draft definitions, explicit setup choices and the selected loadout/slot now save automatically. The active Thread Forge also captures its pending outline, side count, depth, Full/Pointed/Bladed choice and last section so unfinished forming work can resume. Autosave checks every three seconds, writes only changed content, and saves on focus loss and orderly application exit. The main menu provides **Save now** and displays load/recovery/save errors. Draft undo/redo stacks, camera positions, combat entities, mana, encounter progress and temporary test casts are not persisted.

The versioned JSON file is `user://workshop-v1.json` in Godot's application user-data directory. The preceding valid file is retained as `.bak`. Writes stage a temporary file before atomic replacement. On loading, unsupported versions, oversized files, invalid equipped recipes and invalid geometry are rejected. A damaged primary falls back to the valid backup; the damaged primary is retained as `.damaged` when recovery is saved. If neither file can load, a fresh workshop remains usable in memory and autosave is blocked so unreadable files are not overwritten. Keep/back up the user-data directory when moving installations or removing local tool/profile folders.

Saved recipes retain their authored values and recompile with current material/balance rules on load. Invalid intermediate drafts remain drafts; restoring does not auto-equip them or seed over them. Geometry, vectors, bases, paths and typed follow-up payloads have explicit converters; action deserialization uses a fixed allowlist rather than arbitrary type names. The save size limit is 4 MiB and the schema is version 1. Future schema versions need an explicit migration before they can load.

Implementation: `WorkshopArchive.cs` is the pure data snapshot; `WorkshopCatalog.Archive.cs` captures/restores validated catalogs; `WorkshopJson.cs` handles explicit JSON representations; `WorkshopSaveStore.cs` owns bounded file I/O and backup recovery; the `WorkshopPersistenceHost` autoload owns application lifecycle and autosave. Thread Forge supplies workspace snapshots through a save callback and unsubscribes on exit. The authoring session can mark a restored draft without constructing artificial history. Automated test scenes disable the autoload's player-save access and exercise storage only in uniquely named ignored test folders.

Verification: build has zero compiler errors/warnings. The new persistence suite passes 22 checks covering custom blade edges/mass, clay, all nine legacy recipes/actions, steering paths, libraries, unfinished drafts, atomic replacement, backup recovery, damaged-file preservation and future-version rejection. Existing authored-trial (11), workshop flow (40), thread forge (42), clay forge (41), authoring (45) and workshop (56) headless suites also pass: 257 headless assertions total. Rendered thread forge (57) and workshop flow (42) checks pass as well. This pass focused on cross-session persistence; structured collision-result presentation, activation editing, progression and networking remain upcoming work.


## Consolidated implementation roadmap (November 22, 2026)

This incorporates the latest design handoff. It is a plan, not a claim that the new execution modes are implemented. Existing breach/opening, cohesive water/phase, release/gravity/lifetime, encounter, and persistence systems should be extended and verified rather than rebuilt. The handoff's in-memory-only persistence guidance predates the implemented versioned local workshop saves; keep those saves and temporary art/audio.

1. **Authoritative impact feedback and surface chipping (first pass implemented).** Solid and character contacts now publish typed results; meaningful weak sharp strikes chip eligible surfaces. Remaining work includes blunt visual-only chipping, authoritative terrain/blast presentation, and further tuning. Maintain structured resolved outcomes for bounce, chip/dent, embed, shatter, breach and character hits; presentation consumes those outcomes instead of inferring all impacts from velocity changes. Add bounded local surface damage from meaningful below-entry impacts while preserving micro-contact filtering, large/thick-target breach gates, local resistance/thickness cost, persistent openings and energy/wear accounting. Test angled/repeated hits and ensure blunt hits do not acquire free sharp penetration.
2. **Activation editor and shared action execution — first version implemented.** Thread Forge exposes explode, launch toward aim, harden, freeze and thaw through a separate editor with cost/eligibility previews and newest-first affordable activation. Pre-cast charging remains separate. Remaining extensions: shape-safe custom splitting/pillar/spike actions and sharing the action boundary with direct/sustained execution modes, without an unrestricted programming language or hardcoded object matchups.
3. **Generalize how an ability executes — direct impulse, solid emitters and cohesive water emission implemented.** Construct/Projectile remain intact; direct radial/forward force pulses cast without a dummy projectile, and held emitters launch bounded ordinary solid shots. Remaining: physical Extrude/Trail and supported thermal effects once thermal rules exist. Liquid emission now feeds one bounded point carrier with a separate continuous skin; solid shots use the normal casting and collision path. Trails/bridges/ramps create paid, bounded physical segments as they form; cosmetic formation reveals remain distinct from physical growth. Charge initial creation and ongoing work through shared pricing; enforce control range, mana, focus, emission rate, length/volume, lifetime and global body/point budgets. Specify release/cancel/failure behavior and conservation before adding combined multi-step recipes. Magical self-propulsion costs mana and follows the chosen self-damage policy; ordinary movement retains its normal controls.
4. **Simplify creation around player intent.** Keep choose element/power set -> four interchangeable slots -> create/edit -> test/equip. Offer Attack/Strike, Construct/Defense, Movement/Mobility and Channel/Stream as creation guides, not slot restrictions or permanent combat classes. Existing geometry tools remain available. Starter forms/templates are optional aids, not mandatory named spells. Show only relevant controls and live cast/upkeep costs. Material presets retain fixed density/toughness; explain weight and protection through material, volume and thickness, not free density or HP sliders. Unlock separate objects and complex execution later through permissions/focus limits.
5. **Expand combat and enemy navigation.** Extend the current seven-skirmisher/three-guardian/boss trial: robust paths around dynamically created walls, clearer range/attack telegraphs, cover decisions, objectives and pacing. Test mana recovery/upkeep, defensive uptime, knockback, self-damage and custom loadouts across encounters. Preserve full retry/victory/defeat cleanup and add profiling as enemy/projectile counts grow.
6. **Cohesive water skin (first implementation complete); audit phases/lifecycle under combat load.** Each connected liquid group appears as one deforming mass. The existing points are hidden physics/collision samples; a separate fabric-like surface follows them without adding cloth physics or a full fluid solver. Split skins only when groups truly separate. Verify bounded per-cluster AND world-wide point budgets, local cohesion/repulsion, natural rounding with gravity/surface spreading, viable subgroup splitting, point-wise dispersion, caster-relative range and paid shape holding. Exercise solid-water drag/scattering, explosion spray, and separate viable ice bodies with conserved volume/mass shares. Released solids fall unless anchored; cleanup remains deterministic for HP, point exhaustion, TTL, bounds and detached/expired embeds. Character-water drag and retaining only affordable water groups remain explicit follow-up work.
7. **Define and add the remaining elements incrementally.** Choose the final 4-5 power sets before treating the examples as settled. Earth and Water/Ice are foundations; Fire/heat and Wind/Air or Lightning are candidates. Distinguish a pass-through damaging flame from a material projectile. Add shared heat/phase/force properties before interactions such as ice melting, water boiling, cooling/quenching and wind dispersion. Avoid named spell-versus-spell matchup branches. Each element needs its own readable combat purpose and tests before expanding combinations.
8. **Progression and balance.** Enforce a beginner's one unlocked slot and single-body forms, then unlock up to four slots plus focus, shapes, charge, activation and execution options. Decide earning/unlock pacing separately. Tune damage, durability, mana, upkeep, breach work, knockback and enemy health using encounter telemetry and automated range/alignment scenarios; current starter values are an initial baseline. Keep balance values in their owning tuning definitions.
9. **Network proof and performance.** Build a small two-player authoritative test before scaling content. Server/host owns mana, collision outcomes, transitions and lifecycles; clients receive compact events/deltas and cosmetic feedback. Test movement prediction/interpolation, latency, disconnects, dynamic openings/attachments, water/ice and entity budgets. Do not assume Jolt simulations stay deterministic across machines or stream full per-tick geometry.
10. **Art/audio/UI production and save evolution.** Iterate on consistent material, shape, charge, cast and activation cues during each stage. Replace placeholder visuals/audio and add character animation after the combat and creation loop is proven. Maintain existing local persistence, add schema migrations when recipes gain execution modes, and preserve old saves during upgrades. Cross-session combat/progression saves, sharing/import/export and cloud storage are separate future scope.

Open design decisions: final element roster; heat/fire propagation and damage rules; channel input behavior; how trails attach/connect and release; whether multi-step casts are editor-visible at first; detailed progression pacing; and self-propulsion blast damage rules. Resolve each when its implementation becomes concrete. New intent categories must not silently change existing four-slot, single-element or fixed-material-property rules.


### Water presentation clarification

A water ability is one cohesive liquid mass per connected group. Its bounded simulation points are hidden physics/collision samples, not the intended visible object. A separate continuous, deforming surface (a fabric-like skin) should wrap the active group and visually follow the samples. This is a lightweight liquid approximation, not cloth mechanics or a full fluid solver. Genuine splits produce separate liquid skins; detached dispersed points disappear rather than being connected by long visual sheets. The skin must not add rigid collision, HP, or mana state. Point-driven gravity, drag, scattering, cohesion, volume loss and freeze viability remain authoritative underneath. Freezing each viable group creates its own ice body. The point-sphere renderer has now been replaced by the continuous visual skin described below. Add bounded mesh resolution/update frequency and verify that the surface does not bridge separate groups or materially misrepresent active water volume.


## Resolved impact feedback and weak sharp chipping

The pure solid-collision result now carries a typed outcome. The runtime applies its effects and publishes a value-only `ImpactFeedback` with cast IDs, world contact position, outcome and applied HP damage. Character contacts publish applied damage after the authoritative health update. Pair deduplication and noise gates happen before these notifications. The world forwards the events to local presentation; effects cannot change collision decisions, HP or mana.

Player-owned ability/character impacts now drive colored surface bursts and short HUD results (Chipped surface, Embedded, Punched through, Deflected, Object broken, or actual character damage). Existing-hole passage produces no impact burst. Resolving a contact suppresses the velocity-based cosmetic fallback for that contact episode. Ordinary terrain contacts still use the bounded velocity fallback; blast-specific result presentation remains future work.

Below-entry sharp strikes against eligible thick/large targets now store 25% of their available impact energy as localized work when at least 2 energy units are available. They do not immediately embed or gain collision exceptions. A surviving bounced projectile loses additional energy while retaining Jolt's outgoing bounce direction. Repeated aligned chips deepen their original host-local zone, eventually allowing the ordinary entry/breach rules to take over. A projectile that breaks can leave a chip; both-lethal/target-destruction outcomes retain their existing priorities. Thin/tiny targets, blunt hits and micro contacts earn no sharp-fracture credit. Blunt visible-only surface chipping is still deferred.

New/changed modules: `data/ImpactFeedback.cs`, `BreachSettings.cs` and `AbilityTypes.cs`; pure `SolidCollisionModel` outcomes and energy-loss effects; runtime `UnifiedCollisionProcedure` and `CombatWorld` event emission; `AbilitySimulationWorld` forwarding; `PlayerSpellPresentation` event consumption and local HUDs in the practice arena/trial. No save schema change is needed because these are transient collision/presentation results.

Historical impact-pass note: water still used diagnostic point spheres at that stage. The subsequent cohesive-water surface pass below replaces them.


Impact-pass verification: zero compiler errors/warnings; all **36 headless suites / 1,469 assertions** passed. Four rendered suites passed **151 checks** (combat 51, movement/feel 24, authored trial 11, player casting 65). New tests cover single deduplicated chip events, real recessed geometry, repeated local work, preserved bounced direction with energy loss, blunt/noise/minimum-energy exclusions, broken-projectile chips, and authoritative character damage notifications. Existing starter damage/breach counts, saves, water, encounters and editor checks remained passing.


## Cohesive water surface

Liquid water now appears as a continuous, smooth-shaded surface around each cohesive point group. The points remain hidden simulation/collision samples; the skin adds no rigid collider, HP, mana drain or fluid/cloth simulation. Compact density kernels and bounded marching tetrahedra turn the existing samples into connected liquid geometry. Kernel reach covers local cohesion bonds, so a stretched connected group remains joined. Separate groups are meshed independently, and changes in group membership clear stale surfaces before rebuilding, preventing an old skin from stretching across a newly split gap.

`WaterSurfaceModel` is pure mesh math. `WaterSurfaceView` handles mesh resources and a shared weak-reference FIFO: at most two water-body surface builds per rendered frame, targeting ten updates per second per body when budget permits. Each group uses a 12-by-12-by-12 sampling grid; point/group counts retain the existing 24-point cap. A bounded cosmetic volume correction reduces visual inflation. Physics samples and volume/mass accounting are never changed by meshing. This is an approximate low-resolution skin: exact liquid boundaries, refraction, fine ripples and production water shading remain future polish.

`WaterClusterRuntime` now owns that separate skin instead of a MultiMesh of point spheres. Existing casts, preview scenes, wall scattering, drag, blasts and dissipation automatically use it. Frozen groups receive a filled faceted support-hull visual (at most 26 representative vertices); their existing full physics hull is preserved. Thaw clears the frozen visual and resumes the liquid skin. The visual hull can approximate the full collider rather than matching every collision vertex.

New modules: `data/WaterSurfaceRules.cs`, `simulation/WaterSurfaceModel.cs`, `runtime/WaterSurfaceView.cs`, and `WaterSurfaceSmokeTests.cs` / test scene. Rendering budgets are separate from physics/balance settings. No recipe/save schema or mana/focus rules changed.

Verification: zero compiler errors/warnings; **344 targeted headless checks** passed across the new surface suite (19), water, lifecycle, hardening, split, focus, player casting/feel, thread forge and workshop flow. Rendered water surface (19) and player casting (65) suites passed **84 checks**. The liquid screenshot was visually inspected. New coverage checks finite outward normals and front-face winding, closed single-drop topology, approximate visual volume, continuity near the cohesion limit, split-gap separation, stale-mesh clearing, scheduler fairness, no extra colliders, freeze volume conservation, filled ice faces and thaw restoration.


## Workshop activation editor

After forming a section in Thread Forge, click **Activation...** beside the ability name. Choose **No activation**, **Explode**, **Launch toward my aim**, **Harden**, **Freeze water**, or **Thaw ice**. Ineligible actions are disabled with a reason. Relevant parameters and a live activation-mana bar use the shared validation and pricing rules. The quote is separate from initial casting cost: remaining volume, phase and velocity can change the actual cost at activation time.

**Apply activation** creates one undoable recipe change; Cancel, Escape or closing the window discards the local draft. Geometry and charge choices are preserved. Existing typed save records already persist these actions. Starting with no activation remains valid, and choosing an activation does not bypass the ordinary completed-shape/casting readiness checks.

In the playable test room, equipped arena and **Fight with loadout** trial, **right click / E** activates eligible surviving casts of the selected spell, newest first until the mana budget stops the batch. Each cast has one follow-up use, including multi-body casts; all members are preflighted and paid together. Both normal and charged casts share that single-click action. Launch releases anchors and uses gravity; detonation consumes the source and can cause self-damage. Starter basic-power equipment retains its original restricted controls.

Custom geometry now supports shape-independent actions through the existing runtime handlers. Split, support-pillar and surface-spike handlers remain limited to their legacy shapes because they do not yet preserve arbitrary authored geometry. Separate water groups still freeze into separate ice bodies. Compound activation previews now include every member, and custom casts retain their configured follow-up instead of registering an empty action.

Changed files: added `simulation/ActivationAuthoringModel.cs`, `sandbox/ActivationEditor.cs`, and `tests/ActivationEditorSmokeTests.cs/.tscn`; updated shared geometry validation, compiled multi-object cost summaries, custom-cast registration, Thread Forge header/setup, test-room/practice/trial controls and casting feedback, workshop regression expectations and this README. No new persistence format or object-specific combat rules were added.

Verification for the activation-editor pass: build succeeded with **zero errors and warnings**. All **38 headless smoke scenes passed 1,510 assertions**, with no logged engine errors/warnings. Rendered activation editor (22), workshop flow (42), Thread Forge (57), authored encounter (11) and player casting (65) passed **197 assertions**. The forge and activation window screenshots were visually inspected. Coverage includes Apply/Cancel/undo, real keyboard acceptance, preserved charge/geometry, rejected custom splitting and invalid phase choices, anchored propulsion toward current aim, newest-first affordable hardening, compound detonation cost/payment, freeze/thaw and typed save round trips.


## Direct force-pulse casting

In **Create abilities -> ability slot -> How it works**, choose **Release a force pulse**. Select **Forward cone** or **Radial / all directions**, then adjust **Reach**, **Impulse**, and (for forward fields) **Cone angle**. No drawn shape is required. The mana bar and test/equip readiness update immediately. Use **Test spell** to rehearse, then return with Tab; finished pulses can occupy any normal slot and enter the existing loadout arena or trial. They currently push rather than directly reducing HP, so keep a damaging spell equipped for the combat trial.

Pulses are instantaneous force fields centered on the caster's current authoritative position. Forward fields push along captured aim; radial fields push outward, with an upward fallback for an exactly coincident target. Both use linear distance falloff. Native movable solids receive physical impulse. Anchors resist impulse; embedded pieces receive no independent impulse and continue following their host. Characters receive the existing bounded knockback and self/friendly policy filtering. Water is selected and scattered per active physics sample, with the existing cohesive skin following normally. Subsequent physical collisions retain ordinary damage rules.

Arena surfaces and solid abilities block cover rays. Existing persistent wall openings admit only fitting rays through their local channel. Solid bodies and characters use their center for selection/cover in this first version; water uses individual samples. Characters do not occlude these cover rays. The range/cone wireframe is a cosmetic field guide, not a prediction of which targets will be covered.

One up-front mana payment prices the field's reach, strength and angular coverage, independently of target count. Empty casts still cost mana. Cooldowns, equipped-key permissions, aim validation and connectivity use the same authoritative casting session as constructs. Instant casts return a unique result identity for telemetry/presentation, but allocate no rigid body, active cast entry, material mass/HP, lifetime, upkeep or ongoing focus. There is no surviving object to activate or release, and charging this execution mode is deferred. Casting feedback includes affected body/actor/sample counts, a short expanding wireframe and the existing placeholder burst/audio.

Rejected casts do not spend mana or apply partial impulses. Water planning uses detached samples until payment succeeds; even a wallet refusing payment or an exhausted cover-query budget leaves lazy water initialization untouched. Queries, native body counts, per-cluster point counts, field guides and cast cosmetics are bounded. Fields over the cover-sample budget reject as a whole with a clear message.

Switching to pulse clears launch/control, generation, repair, charge and follow-up settings and cancels an unfinished outline; already formed geometry is retained as inactive authoring data. Switching back to Launch/Hold/Place restores access to geometry tools and their ordinary readiness requirements. This does not implement a multi-step spell program. Recipe fields are additive: old saves default to Construct execution, and the existing local save adapter preserves new pulse settings. Legacy clay/precision editors remain available for construct geometry.

New files: `abilities/data/SpellImpulse.cs` owns execution/options/bounds/tuning; `abilities/simulation/SpellImpulseModel.cs` owns pure validation, field selection/falloff and quotes; `abilities/runtime/SpellImpulseSystem.cs` owns authority-stage planning/payment/application; `AbilityEffectOcclusion.cs` shares cover/opening queries with combat explosions; `ImpulseFieldView.cs` and `ImpulsePulse.cs` are cosmetic only; `sandbox/ThreadForge.Impulse.cs` owns editor bindings; `tests/AbilityImpulseSmokeTests.cs` and its scene exercise the complete path.

Updated files: `SpellDefinition.cs`, `SpellDefinitionRules.cs`, `SpellFocusModel.cs`, `SpellReadinessModel.cs`, `AbilitySimulationWorld.cs`, `SpellCastingSession.cs`, `AbilityBody.cs`, `WaterClusterRuntime.cs`, `WaterClusterSimulation.cs`, `CombatRules.cs`, `CombatWorld.cs`, `SpellSpawnResolver.cs`, `PlayerSpellCaster.cs`, `SpellFlightPreview.cs`, `PlayerSpellPresentation.cs`, `ThreadForge.cs`, `.Interface.cs`, `.Setup.cs`, `.Interaction.cs`, and this README. Existing explosions reuse the extracted point-scattering kernel and cover rays; their damage/falloff semantics remain unchanged.

Remaining execution work: sustained streams/emitters with paid ongoing work and bounded emission, followed by paid physical trails/extrusion. Thermal damage/phase rules, chargeable pulse properties, custom-geometry split/growth follow-ups, creation guides, navigation, progression and networking remain separate roadmap items.

Verification for direct impulse: build succeeded with **zero compiler errors and warnings**. All **39 headless smoke scenes passed 1,565 assertions**, with no logged engine errors/warnings. Rendered impulse (55), Thread Forge (57), workshop flow (42), player casting (65), and water surface (19) passed **238 assertions**. The pulse editor screenshot was visually inspected. New coverage includes field selection/falloff/quotes/bounds, permissions, malformed inputs, native impulse, anchors, no direct HP damage, arena/ability cover and persistent openings, per-point water scatter, atomic lazy-water/payment/query-budget rejection, combat policies, cooldown/identity/forged-origin checks, actual UI parameter bindings, readiness/equip/save/load, playable casting and deselection.


## Held solid projectile emitters

In Thread Forge, open **How it works -> Hold to emit / stream**. Make one connected solid form, then explicitly enter launch speed. The first version uses ordinary gravity and air drag. Adjust shots per second, maximum channel duration, maximum shot count and each projectile's lifetime. **Test spell**, **Finish ability**, local saving and normal loadout play use the existing flow. Connected custom shapes are preserved; separate multi-body forms reject with an explanation. Liquid material uses the cohesive feed described below. The shape, material and spin still define each ordinary projectile. Charge, flight steering, sustained existence, repair and follow-ups are disabled for this execution mode.

**Hold left click** starts with one projectile immediately and emits more at the configured cadence. **Release left click**, Q, deselection/spell switching, Escape/cancel, player defeat/disconnect and reset stop channeling. Mana exhaustion, blocked emission, control/spawn validation failure, body capacity, focus loss, shot cap and duration limit also stop it. No automatic restart occurs while a button remains held after a stop. You can move and look around normally; subsequent shots follow the caster's current position and orientation through the usual spawn-corridor resolver. Already emitted projectiles do not home or turn with the caster.

The start quote is **one normal projectile + startup mana**. While held, pay channel upkeep per elapsed active second and the ordinary material/launch cost of every new shot. The editor separately shows the estimated full firing rate in mana/second. Empty/blocked starts do not charge startup or reserve focus. When a shot is due, its cost and that tick's upkeep are paid together after placement/capacity checks; a blocked or unaffordable shot cannot partially spawn or charge that shot. Earlier paid upkeep is not refunded. Durations clip the final upkeep interval rather than charging past the deadline.

One active channel costs **one focus**. Its ballistic launched projectiles cost **zero ongoing focus**. Release or loss of upkeep stops emission and returns the channel's focus; it does not erase paid matter. The surviving solids keep normal gravity, drag, impact damage, breach behavior, TTL and bounds cleanup. Per-projectile lifetime is separate from the channel duration. Native casts keep separate IDs and HP so they can collide and break independently.

There is at most one active emitter per caster in this version, alongside other controlled constructs within the caster's focus budget. The world owns active channel ticking in its physics command stage, including cleanup on reset/exit. The authority accepts an equipped key and validated pose rather than client-provided rates, costs or projectiles. A delayed tick emits at most one new shot and drops missed cadence slots; it never produces a catch-up volley. Restart recovery also respects the configured inter-shot period, preventing rapid tapping from bypassing a slow emitter's rate. Normal casting recovery remains separate.

`EmitterRules` centralizes cadence/duration/shot/lifetime bounds, focus and initial mana tuning. `SpellEmitterModel` owns validation, physical-shot derivation and cost previews; `EmitterClock` owns pure bounded cadence. `SpellEmitterController`, `SpellCastingSession.Emitter` and the world's emitter registry handle lifecycle, trusted placement/payment and events. Both start work and emission-time work are charged atomically through the existing physical-spawn transaction, using the caster's original wallet. No wrapper wallet or separate projectile damage system is introduced.

New recipe fields are additive. Old workshop saves still default to Construct; new saves round-trip the emitter settings. Runtime channel state is not saved or resumed. Native projectile cosmetic/audio effects are reused per shot, within existing presentation budgets. Solid mode is a visible projectile barrage. Liquid mode now feeds a cohesive water stream as described below; beams, trails and arbitrary multi-step action graphs remain future work.

New files: `abilities/data/SpellEmitter.cs`, `abilities/simulation/SpellEmitterModel.cs`, `abilities/runtime/SpellEmitterController.cs`, `SpellCastingSession.Emitter.cs`, `AbilitySimulationWorld.Emitters.cs`, `sandbox/ThreadForge.Emitter.cs`, and `tests/AbilityEmitterSmokeTests.cs` / its scene.

Updated files: `SpellImpulse.cs` (appended execution enum), `SpellDefinition.cs`, `SpellDefinitionRules.cs`, `SpellManaTypes.cs`, `SpellFocusModel.cs`, `AbilitySimulationWorld.cs`, `.Geometry.cs`, `SpellCastingSession.cs`, `PlayerSpellCaster.cs`, `SpellFlightPreview.cs`, `PlayerPracticeArena.cs`, `ThreadForge.cs`, `.Interface.cs`, `.Setup.cs`, `.Impulse.cs`, and this README. UI logic remains separate from the pure rules and world-owned runtime controller.

Cohesive water emission is now implemented below. Remaining execution work: **paid physical trails/extrusion**. Custom-geometry follow-up splitting/growth, creation guides, better navigation, progression, networking and finished presentation remain on the consolidated roadmap.

Verification for the emitter pass: final build succeeded with **zero compiler errors and warnings**. All **40 headless smoke scenes passed 1,622 checks**, with no logged engine errors/warnings. After the final speed-field synchronization fix, six relevant headless suites passed **262 checks**, including **58 emitter checks**. Rendered emitter (60), Thread Forge (57), workshop flow (42) and player casting (65) passed **224 checks** with no logged errors/warnings; emitter coverage includes actual mouse hold/release. The final editor screenshot was visually inspected. Tests cover cadence and dropped catch-up work, startup/per-shot/upkeep accounting, original wallet identity, no partial starts, mana/focus/placement/disconnect/reset stops, moving-caster aim, released-body gravity and TTL, slow-rate restart protection, degenerate pose rejection, UI bindings, readiness/equip/save/load and deselection.


## Cohesive water stream emission

Choose a **Water loadout**, create a connected form, then open **How it works -> Hold to emit / stream** and select liquid **Water** as its substance. Enter speed and adjust **Flow units per second**, **Maximum flow units**, channel duration and **Water sample lifetime**. One flow unit is the authored form's volume; the quote shows actual volume/second and mana/second. Hold left click to feed, release or Q to stop. Normal test/equip/loadout/save flows are retained.

The stream uses **one liquid ability carrier and one cast identity**. Its samples handle cohesion, repulsion, gravity, swept surface contacts, drag and blast scattering; the carrier has no solid collision volume. A separate bounded tube/fabric skin wraps each currently connected group. This is a cosmetic approximation, with no cloth physics or full fluid solver. Disconnected groups render separately and retain ordinary separate-body freezing. Collision positions are never moved just to make the skin look connected.

Flow is refined at **20 samples/second** without changing authored volume/second. Startup creates the ordinary eight-point seed, splitting one sample-volume between those points. Each later step adds one freshly paid point at the validated moving nozzle, with its own birth age, volume and density-derived mass. Existing points are never recycled or teleported into new matter. Fast changes of aim can naturally separate groups. A delayed tick drops missed emission opportunities instead of accumulating a later burst; the maximum-flow-unit cap rounds down to avoid creating excess volume.

Stream retention is deliberately short: sample lifetime is at most **0.75 seconds**, speed at most **12 m/s**, and every carrier stays below the existing **24-point cap**. Old samples dissipate by their per-unit lifetime or existing isolation/spread rules, leaving space for fresh flow. Hitting a wall deflects/scatters the samples; solid projectiles crossing the stream receive the existing drag/scattering interaction. Blasts use the shared point impulse/dispersion kernel. Tiny forms may need enlargement so each refined slice meets the existing minimum geometry dimensions. These limits live in `WaterStreamRules`.

Global gameplay allocation is now bounded by `WaterPointBudgetRules`: **512 active liquid points per world** and **256 per caster**. Ordinary water spawning, custom geometry water groups, stream additions and paid thawing all preflight the same budget. Lazy/uninitialized liquid seeds are counted conservatively. Freezing, dissipation, TTL and reset return active slots naturally; a rejected addition/thaw does not spend mana or add partial matter. Low-level diagnostic factories remain trusted setup tools; gameplay goes through the authoritative world.

The channel and its primary liquid group share one focus reservation. Extra disconnected groups consume extra focus through the existing group rules. Stops from release, no mana, lost control, blockers, caps, destruction or a phase change end the feed. Remaining water gains dispersion stress and keeps simulating under gravity until its samples disappear; stopping emission does not instantly remove paid water. Ordinary non-stream liquid retains its previous natural-cohesion behavior. Freezing streamed groups uses only viable remaining volume, creates separate ice bodies, and stops feeding the liquid carrier.

Startup pays the shared seed creation/launch quote plus the existing channel start fee. Later samples pay only their incremental material and launch cost, plus elapsed channel upkeep; they do not pay a new cast-base fee per sample. Static slice data and the incremental quote are cached for a channel. The initial seed respects the native carrier's minimum-mass rule, while water sample mass shares use actual paid volume times preset density. Cumulative created volume and durability metadata are tracked so freezing cannot recover previously dispersed water or invent free material.

The skin follows a bounded nearest-neighbor tree within each cohesive group, with closed outward-facing tube segments. It uses the existing fair mesh-build scheduler rather than rebuilding for every point birth. Other liquid abilities retain their existing rounded surface builder. Water-stream projection is a **mean-flow centreline**, avoiding solid ghost boxes over the live liquid. Cast audio/formation is played once for the carrier rather than once per water sample. This still uses placeholder materials/audio; streams do not yet implement direct character damage, character-water drag, heat, steam, charge or follow-up authoring.

New files: `abilities/data/WaterStreamRules.cs` (including shared point budgets), `abilities/simulation/WaterEmissionModel.cs`, `WaterStreamSkinModel.cs`, `abilities/runtime/WaterEmissionRun.cs`, `AbilitySimulationWorld.WaterBudget.cs`, and `tests/WaterEmissionSmokeTests.cs` / its scene.

Updated files: `SpellEmitterModel.cs`, `SpellDefinitionRules.cs`, `WaterClusterSimulation.cs`, `AbilitySimulationWorld.cs`, `.Geometry.cs`, `AbilityActionSystem.cs`, `AbilityBody.cs`, `WaterClusterRuntime.cs`, `WaterSurfaceView.cs`, `SpellCastingSession.Emitter.cs`, `SpellEmitterController.cs`, `PlayerSpellCaster.cs`, `SpellFlightPreview.cs`, `ThreadForge.cs`, `.Interface.cs`, `.Emitter.cs`, and this README. The existing flight-preview smoke test now explicitly frees its arena and drains managed resource finalizers before engine shutdown after a teardown crash observed during verification. Recipe fields remain additive; existing emitter save data is reused rather than introducing a new storage format.

Next execution feature: **paid physical trails/extrusion**, followed by the remaining creation guides, custom-geometry follow-up extensions, navigation, progression, networking and presentation work in the consolidated roadmap.

Verification for water emission: final build succeeded with **zero compiler errors and warnings**. All **41 headless scenes passed 1,663 assertions** with successful process exits; the new water suite passes **40 headless checks**. Rendered water emission (41), ordinary water skin (19), flight preview/input (27), solid emitter/input (60), workshop flow (42), Thread Forge (57) and player casting (65) passed **311 assertions** with no logged errors or warnings. Gameplay and side-view screenshots were visually inspected. The earlier flight-preview shutdown crash was resolved by explicit arena disposal/finalizer cleanup and passed subsequent headless/rendered runs. One transient native Jolt job-capacity warning occurred in the full balance-scene run; its targeted recheck passed cleanly. New tests cover paid append/mass/volume accounting, stable carrier identity/focus, per-unit release cleanup, wall deflection, blast scatter, subgroup freezing, seed/append/thaw budget rejection and reuse, skin normals/winding/volume bounds, save/load and playable input integration.
