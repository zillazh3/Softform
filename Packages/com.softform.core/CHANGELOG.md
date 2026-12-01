# Changelog

All notable changes to this package are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.3.4] - 2026-11-30

### Added
- **Custom colliders in the Scene View** (Breasts and Glutes): your custom PhysBone colliders (sphere, capsule, plane) are drawn with the other volumes, can be picked, and edited with the Move / Rotate / Size tools (Size also stretches a capsule). Edits change the real collider component, with Undo, so anything else using it moves too. A collider listed in both modules is shown in both, and the panel says which other module uses it.
- **Mirror L/R for custom colliders**: two custom colliders named alike apart from the side ("Arm L" / "Arm R", "UpperArm.L" / "UpperArm.R", "LeftHand" / "RightHand") are edited together: moving, rotating or resizing one does the same, reflected, to the other. The *Mirror L/R* switch in the Scene View panel turns it off.

### Changed
- **Dropping colliders on the Custom colliders list** fills the empty slots first, then adds rows. Dropping on a row replaces what it held (a highlight shows which row). A collider already in the list is still skipped.

## [0.3.3] - 2026-11-30

### Added
- **Custom colliders** (*Physics > Advanced: Hand and custom colliders*, Breasts and Glutes): a list of your own PhysBone colliders (a head, a prop, a partner collider) that is added to every PhysBone Softform builds, on top of your hands, the floor and the other side. Reorderable list with drag and drop of colliders or GameObjects, a right-click menu per row (remove, ping) and a "+" button. Empty slots and colliders outside the avatar are ignored at build, with a warning, and the collision checks in the performance table count them.

### Changed
- **Inspector reorganised, the same for Breasts and Glutes** (no saved value, field name or default changes; avatars build as before): the Effects tab is now **Interaction**. *Physics* has the preset and left/right link on top, **Fine-tune** (Motion / Weight / Limits) and the collision details in Advanced foldouts. The touch contact and the slap volume moved from Collision to **Interaction > Contact volumes**, and Allow Grab has its own group. *Size and fit* is open in Setup, with the scene preview toggles in a foldout.
- **Preset menu** is grouped (supported and firm, natural to soft, bouncy, saved) instead of A-Z, shows "Custom, based on *X*" after an edit, and *Reset to X* stays available then.
- **Foldouts remember how you left them** across Unity sessions.
- **Status line**: one line when all is well; Info notes without a fix are folded away; the rank is labelled "this module only". The Info tab lists the radial menu entries and synced parameters the build adds.
- **Cost chips** next to the costly toggles (Slap, Grab, colliders, side receivers...) show what turning them on adds, from the same counting as the performance table. The Hand colliders group shows how many were found and the collision checks they cost.
- **Slap naming** is consistent (*Slap*, *Slap volume*), *Touch amount* is *Touch strength*, and the Mirror buttons say *Copy ... (and unlink)*, which is what they do. *Left/right variation* is shown in percent.
- **Glutes get the same fix buttons as Breasts** (suggest bones, body mesh, size blendshapes, manual size, Allow Grab over the bit budget). A new warning appears when the avatar's FX controller uses the opposite Write Defaults to the component (only when every state agrees).

### Fixed
- **Contact size was hidden on Breasts** unless the gravity mode was Plumb, though it also sizes the touch receivers. It shows whenever touch is on.
- **Copy**: the right thigh values said they depended on *Mirror L/R*; they depend on *Mirror collision*. Breast wording no longer shows on Glutes (bone tooltips, import/export titles). The Quest AudioSource note of the slap sound is in the English tooltip too.
- **The inspector no longer re-walks the avatar and the body mesh on every GUI event**: the checks and the cost are computed once and reused until something changes (a hierarchy edit, an undo, an edit in the inspector, or two seconds).

## [0.3.2] - 2026-11-30

### Added
- **Breast slap bounce** (*Effects > Touch > more*, `Slap bounce`, default 0.5, needs Impact): after a slap the breast rocks up and down (up to 30 degrees at 1, through an extra pivot above the chain, like the splay one), squashes and rebounds for about a second, fading out, on top of the physics. A new slap restarts it. 0 turns it off. It is built into the animator: no synced bits, no new contacts.

### Changed
- **Touch also kicks the physics**: a hand pressing a breast now nudges the PhysBone anchor too (scaled by *Touch amount*), so the breast jiggles on press and release instead of only squashing. This is how other players' hands move the physics, since a PhysBone only collides with the colliders of its own avatar. The effect is small (a high Immobile damps it); the slap bounce is the visible one.
- **Larger resize handles in the Scene View**: the Size tool now shows four larger squares on the volume's outline (the same size on screen at any zoom, with a dark outline, visible through the mesh) instead of Unity's tiny dots. The capsule length dot matches.

## [0.3.1] - 2026-11-30

### Added
- **Floor plane for the breasts** (*Physics > Colliders*, off by default): one plane collider at the avatar's floor that every breast PhysBone lists, so lying face down on the ground or on a bed flattens them against the surface. *Floor height* raises it to match a bed. It is built at upload only (no radial toggle, no synced bit) and costs 1 collider. The plane follows the avatar's own up direction, so it does not work with a station that tilts the whole avatar; verify it in VRChat. The Glutes floor plane is the same control, now shared.
- **Angle gravity mode**, now the default for new components: the posture (front, back, sides) is read from two plumb PhysBones through their `_Angle` parameters and turned into the same weights the receivers gave, so splay, stretch and the size gate work as before, with **no gravity contacts** (2 contacts left in the default breast build). Components already saved keep the mode they have (Plumb stays available).
- **Integration type** (Simplified / Advanced) on every preset, the native VRC PhysBone modes. Simplified shows Pull and Spring; Advanced (the default, and what every existing avatar keeps) shows Pull, Momentum and Stiffness. Each mode keeps its own values, so switching never loses them, and Gravity, Immobile, limits and Stretch / Squish are shared. Picking a preset or importing JSON keeps the mode you selected. Built-in presets fold Stiffness into Spring (Spring = Momentum x (1 - Stiffness), since Simplified has no Stiffness and Spring and Momentum are the same VRCPhysBone field). VRChat documents no conversion: it is a model, so tune in Play Mode. Preset JSON files gain `physBone.spring`; files without `integrationType` load as Advanced.
- **Bouncy Jelly** (experimental): soft viscoelastic bounce with smooth secondary oscillations and subtle compression.

- **Collision tools, the same in Breasts and Glutes** (*Physics > Collision*): PhysBone radius (Follow collider or Manual) with a radius curve, collider shape (capsule or sphere), offset, rotation and size, and a slap detection (Hit) volume with its own offset and size, all per side with a **Mirror collision** toggle and *Mirror left → right / right → left* copy buttons. Saved components that had Mirror L/R off keep their sides.
- **Scene View editing for both modules**: every volume drawn with a dark outer stroke, line styles and tags per kind, dimmer inside the mesh, X-ray and selected-only modes, click-to-select dots and a volume list, Move / Rotate / Size handles that write through Undo and prefab overrides, and a **test probe** (centered hit, near miss, opposite side) that previews geometric overlap. The probe is geometric only; verify the real slap in VRChat.

- **Edit at the previewed size**: the size bar of the preview is the state the Collision fields and the Scene View handles edit. At 0 they change the base values; with a size blendshape showing (100 % or any point in between) they change that blendshape's adjustment, solved so the current weight shows exactly what was set. Adjustments now also carry rotation, Hit offset, Hit size and PhysBone radius, with their own right-side values when Mirror collision is off. The per-blendshape field list is replaced by a read-only summary with a reset button each; old saved adjustments (offset and size) keep working.
- **Touch contact**: the touch receiver (the one that flattens the region when a hand presses it) gets its own offset and radius in meters (0 = automatic, as before), independent of the collider, Contact size and the neighbour limit, and it varies with each size blendshape like the Hit. The Scene View panel row is now **Touch | Slap**: one click selects that contact with the Size tool, and the field types its radius; clicking the lit button again returns to the collider and the previous tool.
- **Hit radius**: the Scene View panel has a **Slap** row (selects the Hit with the Size tool and takes the radius in meters, saved as the shown blendshape's adjustment when one is showing). The slap volume has its own radius in meters (0 = automatic, as before), independent of the collider, Contact size and the neighbour limit, and it varies with each size blendshape. On Glutes the PhysBone radius follows the size too; on Breasts it stays at the base value because VRChat cannot animate a PhysBone radius.

### Changed
- **Plumb gravity no longer builds the Down receiver** (no effect ever read it): a Plumb breast build is 7 contacts instead of 8. Nothing changes in what you see.
- **Bouncy, Bouncy Heavy and Bouncy Perky** retuned for smoother, jelly-like motion: wide limits and a moderate Immobile so they move freely, almost no Stiffness (just enough to damp repeated impulses), lower Gravity Falloff, and a smaller, correct Max Stretch.
- **Glute Bouncy** is based on Bouncy Heavy (more Momentum, wide limits, slower return) but a little firmer, so glutes read as muscle under fat rather than as the chest: higher Immobile, a bit more Stiffness, smaller limits and stretch. It keeps the glute-specific Gravity Falloff (0.6, rests with a little sag) and splay.

### Fixed
- **Mirror collision**: the *Mirror right → left* button is hidden while Mirror collision is on (it copied hidden values over the visible left ones), and the Mirror buttons now also copy the per-blendshape adjustments and, on Glutes, the thigh capsule values.
- **Old components with Mirror L/R off** keep the right side's per-blendshape adjustments when they migrate, and a new component no longer runs that migration on its first edit.
- **PhysBone radius handle** no longer climbs to its maximum while the neighbour limit is capping the drawn radius, and the rotation handle no longer stores a 360 degree jump when an angle crosses 180 at a previewed size.
- **PhysBone volumes smaller than the preview on scaled rigs.** The radius was written to the PhysBone as-is, but VRChat multiplies it by the scale of the proxy chain (which inherits the hips' or chest's scale), so a rig or armature scaled below 1 got a smaller volume than the one drawn. The radius is now divided by that scale at build time, so the built volume, the preview and the SDK gizmo all measure the value you set. Nothing changes on scale-1 rigs. The glute preview also no longer multiplies the radius by the glute bone's scale.
- **Max Stretch** was passed to VRChat as a multiple (1.10) but VRChat reads it as extra length, so presets could stretch to about 2.1x the bone. All built-in presets, the JSON importer default and the tooltip now use extra length (0.10 = 10 % longer). Avatars already set up keep their saved values; pick the preset again to get the fix. JSON files exported before this change still hold the old 1.x values.

## [0.3.0] - 2026-11-27

First public release (beta).

### Added
- **Breast module**: PhysBone proxy chains with one preset built per avatar, constraint-driven deform bones, an FX layer built with Modular Avatar, and a radial submenu. 15 ready-made presets, JSON import / export, saved preset assets, and an L/R asymmetry option.
- **Gravity and posture**: stretch, squash and splay by body posture, with optional `Grav_Stretch` / `Grav_Squash` / `Grav_Spread` blendshapes (off by default; bones first).
- **Touch**: hand contacts flatten the breast, plus Touch Top, Touch Impact, Mutual squash and Allow Others Grab. Your own hands push through PhysBone colliders.
- **Size follow**: colliders and contacts follow the avatar's own size blendshapes (auto-detected or a manual size source).
- **Intensity**: seated / AFK / idle-and-speed / bra parameters scale the physics with no synced bits.
- **Glutes module**: the same physics for glute bones with three presets, thigh colliders, optional floor plane and glute colliders, volume (squash / spread), touch and slap with sound, particles and an exaggerated bounce, Allow Others Grab, and size follow.
- **Master toggle** `SF/On` ("All") when an avatar has more than one module, and a combined synced-bit budget of 8.
- **Inspector** with Setup / Physics / Effects / Info tabs, a live cost and rank panel, validation with one-click fixes, and English and Spanish (Mexico) text.
- **Avatar Optimizer** compatibility (tests in the git repository).
- **Setup window** (`Tools > Softform > Setup`): picks an avatar, finds the breast and glute bones, body mesh and size blendshapes by name, and adds or updates the Softform components in one undo step. Sample preset JSON files in `Presets/`.
- VPM listing and GitHub release workflow.

### Known gaps
- No Quest variant (any AudioSource ranks a Quest avatar Very Poor).
- Glutes have no posture deformation (bending, lying) yet.
- No separate seated detector for glutes; sitting relies on the thigh collider.
