<div align="center">

<img src="https://raw.githubusercontent.com/zillazh3/Softform/main/assets/icon/softform_logo_oscuro.png" alt="Softform logo" width="140">

# Softform

**Soft-body physics for VRChat avatars (breasts and glutes).**

### [**Install page &rarr; zillazh3.github.io/Softform**](https://zillazh3.github.io/Softform/)

[Install](#install) &nbsp;&middot;&nbsp; [Quick start](#quick-start) &nbsp;&middot;&nbsp; [Presets](#presets) &nbsp;&middot;&nbsp; [Glutes](#glutes-core) &nbsp;&middot;&nbsp; [Radial menu](#radial-menu) &nbsp;&middot;&nbsp; [Cost](#cost) &nbsp;&middot;&nbsp; [FAQ](#troubleshooting-and-faq) &nbsp;&middot;&nbsp; [Español](README.es.md)

</div>

---

Softform builds PhysBone chains, constraints, an FX layer and a radial submenu for you at avatar build time (NDMF + Modular Avatar). The source avatar is never modified.

Requirements: Unity 2022.3, VRChat Avatars SDK >= 3.10.6, NDMF >= 1.15.0, Modular Avatar >= 1.19.0.

## Install

**With the VRChat Creator Companion (recommended)**

1. Open the **[install page](https://zillazh3.github.io/Softform/)** and press **Add to VCC**. Or open **VCC > Settings > Packages > Add Repository** and paste `https://zillazh3.github.io/Softform/index.json`.
2. In your project, add **Softform** from the package list. VCC also installs NDMF and Modular Avatar if they are missing.

**With the .unitypackage** (from the [GitHub releases](https://github.com/zillazh3/Softform/releases) or Booth): install the VRChat Avatars SDK, NDMF and Modular Avatar first (through VCC), then import the `.unitypackage`.

## Quick start

1. Open **Tools > Softform > Setup** and pick your avatar (it uses the one you have selected, or the only one in the scene).
2. Softform shows the breast and glute bones, the body mesh and the size blendshapes it found by name. Fix anything that is wrong, then press **Add Softform Breast** and / or **Add Softform Glutes**. One undo step removes it again. It creates one **Softform** object under the avatar and selects it.
3. Pick a preset in the component (see [Setup](#setup)), then upload or Build & Test. Everything is generated at build time and the component is removed from the built avatar.

You can also add the components by hand: **Softform > Softform Breast** / **Softform > Softform Glutes** on any object under the avatar, and **Suggest bones by name** in the inspector. PhysBones and contacts simulate in Play mode; install Gesture Manager to try the radial menu.

## Setup

1. Add **Softform > Softform Breast** to any object under your avatar (it must be inside the avatar with a `VRCAvatarDescriptor`).
2. Assign the left and right breast base bones, or press **Suggest bones by name**. The two bones must share a parent and be roughly mirrored in X.
3. (Recommended) assign the body mesh as **Target mesh**. A warning with a one-click fix appears when Softform can guess it.
4. Pick a preset in **Physics (preset)**. Natural is the default.
5. Upload or Build & Test. Everything is generated at build time and the component is removed from the built avatar.

The inspector has four tabs: **Setup** (bones, mesh, size and fit), **Physics** (preset, left/right link, fine-tune values, collision), **Interaction** (gravity, touch, slap, grab; volume for the glutes) and **Info** (what will be built, cost and rank, language). Each tab shows the essentials first and keeps the rest in closed "Advanced" foldouts that remember how you left them. Status and problems stay on top of every tab; many problems have a fix button, and a small line under each costly toggle says what it adds. The language (Auto / English / Español México) is in the Info tab.

## Presets

16 ready-made presets (Natural, Sport, Firm, Perky, Soft, Heavy, Jelly, and a bouncy family). Each preset can use the native **Simplified** (Pull, Spring) or **Advanced** (Pull, Momentum, Stiffness; the default) PhysBone integration: each mode keeps its own values and picking a preset keeps your mode. Pick one, edit the values, **Save current as new preset** (a reusable asset) or **Import / Export JSON** to share. Only the chosen preset is built, so there is no preset switching in the radial and the PhysBone count stays low. With **Mirror L/R** the right side gets a small fixed variation (**Left/right variation**, in percent) so the sides do not move as perfect mirror images. The preset menu is grouped from supported to bouncy, and after an edit it reads "Custom, based on ..." with a button to go back to that preset. The values live in *Physics > Fine-tune* (Motion, Weight, Limits).

## Glutes (core)

**Softform > Softform Glutes** builds the same kind of physics for the glutes: one PhysBone per side on proxy chains, constraints on your glute bones, an FX layer and a **Glutes** submenu with an On toggle. The glute bones must already exist and carry vertex weights in your avatar (create them in Blender): Softform does not create or weight them. The root of each glute may have no weights as long as a bone below it does. If neither the root nor its child bones have weights, Softform only shows a warning (a mesh merged later with Merge Armature is not seen at that point) and still builds.

- **Realistic bounce.** Three presets: *Glute Natural* (default), *Glute Firm* and *Glute Bouncy* (basketball). A harder or more sudden movement bounces more, and the bounce fades over a few swings. The limits are wide on purpose so a big landing is not clipped. All three rest with a little sag (Gravity with Gravity Falloff below 1) so the glutes do not float at their authored pose, and Immobile is high enough that walking does not shake them. There is no community standard for butt PhysBones (the shared settings are guesses that people tune by eye), so the values are starting points: tune them in Play mode (PhysBones simulate there).
- **Sitting.** *Thigh colliders* (on by default) put a capsule on each thigh: when the leg rises to sit it pushes the glutes outward and back. *Floor plane* (off by default) flattens them against the floor when you sit or lie on the ground. The breasts have the same *Floor plane* (*Physics > Floor*): lying face down on the ground or a bed flattens them, and *Floor height* matches the surface of a bed. PhysBones cannot collide with a chair, so a chair relies on the thigh collider. Both are built only from these toggles: there is no radial entry and no synced bit. A PhysBone pushes anything inside a collider out of it even at rest, so a capsule that overlaps the glute holds it displaced ("stays raised"). Softform therefore shrinks the thigh capsule automatically until it clears the glute by a few millimetres (and does not build it, with a warning, when there is no room). The scene gizmo shows the capsule you asked for in red and the one that is built in green. If you want a bigger capsule, move it with Thigh offset or lower the glute PhysBone *Radius* (default 0.05).
- **Volume.** The further a glute is displaced (a hit, a landing, a thigh pushing it), the more it squashes and spreads, and it eases back with the bounce. Bones always do it; the blendshapes `Glute_Squash` and `Glute_Spread` are optional and off by default.

- **Touch and slap.** Other players' hands (and your own) flatten a glute when they come close, with a soft ease in and out. **Touch Others** and **Touch Self** are *Always on* by default: no radial entry and no synced bit; set them to *In the menu* for a toggle (`GP/TouchOthers`, `GP/TouchSelf`, 1 bit each) or *Off* to build nothing. *Slap* (*Interaction > Slap*, off by default) adds a receiver that reacts to a fast hand: a short extra flatten plus a push away from the hand (2 contacts). Others' hands never collide with a PhysBone, so touch and slap are animations driven by contact receivers.
- **Slap sound and particle.** With *Slap (fast hits)* on, each slap also plays a sound and a short flash with impact lines at that glute. *Slap sound* picks one of five shipped clips (Slap 1-5), none, or your own clip; *Slap particles* (sparks and a shock ring, additive, facing away from the glute) and *Slap volume* tune the rest. *Slap bounce* adds an exaggerated wobble: the glute squashes, rebounds past rest and jiggles for about a second, fading out (animator only, 0 = off). Built at upload only: no radial toggle, no synced bits. It adds one AudioSource and two particle systems per glute (any AudioSource ranks a Quest avatar Very Poor).
- **Your own hands push.** The VRCPhysBoneColliders of your hands are added to the glute PhysBones, auto-detected on a humanoid rig or set in *Hand colliders*. A note appears when none is found (touch and slap still work).
- **Allow Others Grab** (*Interaction > Grab*, off by default) adds an "Allow Grab" toggle (`GP/GrabOthers`, 1 bit) and a second set of PhysBones that others can grab. It doubles the PhysBones, transforms and collision checks.
- **Size from blendshapes.** If the avatar's own size slider (a 1D blend tree that animates blendshapes) makes the glutes bigger, list those blendshapes in *Setup > Size and fit* (the *Suggest* button looks for names with glute / butt / booty / bum). Softform follows the slider: the touch receivers and the thigh capsules scale with it. If the slider is built by VRCFury toggles or anything that is not one blend tree, turn on *Manual size source* and give the parameter and the weights at its lowest, neutral and highest value. The PhysBone radius is fixed when the avatar loads and does not follow the size, and the thigh capsule is sized so that it clears the glute at its **largest** size.

- **Collider shape (same settings as the breasts).** *Physics > Collision > Advanced* has **Collider mode**: **Manual** (the default: you set **Manual radius**, **Manual stretch**, **Collider offset** and **Collider size scale**, and watch the green capsule in the scene) or **AutoDetect** (experimental: the shape is measured from the body mesh, it can fail on some meshes and then falls back to a sphere from the bone chain). The shape sizes the touch receivers (**Contact size** in *Interaction > Touch*) and the glute colliders. **Limit radius to neighbour** keeps the receiver and the PhysBone radius from reaching the other glute. With Manual the size slider only changes the shape through the adjustments you save at each size (see *Edit at the previewed size*); with AutoDetect the mesh is measured at each size too.
- **Glute colliders** (*Physics > Collision*, off by default): one capsule per glute, and each side's PhysBone lists the other side's, so the glutes push each other when they touch.
- **Thigh capsule** (*Physics > Thigh details*): radius, offset and **length** (a multiple of the hip-to-knee length), and with **Mirror collision** off the right side has its own values. In AutoDetect the radius is measured from the thigh mesh. By default the capsule shrinks itself until it clears the glute; turn on **Respect my size** to build it exactly as set (a warning appears when it then overlaps the glute and will hold it displaced).
- **Edit at the previewed size** (*Setup > Size and fit*): the size bar of the preview is the state you edit. With every size blendshape at 0 the Collision fields and the Scene View handles change the base values. With a blendshape showing (100 %, or any point in between) the same fields and handles change that blendshape's adjustment, solved so that at the current weight you see exactly what you set; the Collision group shows which state you are editing. There is no separate per-blendshape panel: the list under the size bar only summarises the adjustments (offset, rotation, collider size, Hit offset and size, PhysBone radius) and resets each one. The scene gizmo draws the glute shape (green), the thigh capsules (cyan; red where the size you asked for differs or overlaps), the touch receivers (magenta) and the PhysBone radius (yellow), follows the size bar, and can show one dim shape per measured size.

- **Collision tools (Breasts and Glutes, identical).** *Physics > Collision > Advanced* and *Interaction > Contact volumes* show, per side: the **PhysBone radius** (in world meters, whatever the rig's scale; *Follow collider* or *Manual*, with an optional radius curve along the chain), the **assigned collider** (capsule or sphere, radius, stretch, offset, rotation, size) and the **touch contact** (Touch offset and its own **Touch radius**, 0 = automatic) and the **slap detection volume** (Hit offset and its own **Hit radius** in meters, 0 = automatic; the Hit is kept apart from the collider, Contact size and the neighbour limit, and it varies with each size blendshape too; the slap is a VRChat Contact Receiver, and your hand PhysBoneColliders do the physical push). Units are meters (1 mm steps) and degrees (0.1 steps). **Mirror collision** keeps both sides equal; the *Copy left → right* / *right → left* buttons copy one side onto the other (by the avatar's axes, so bones with different rolls still mirror correctly) and leave both free to tune. The PhysBone radius follows the size on Glutes only (VRChat cannot animate a PhysBone radius, so on Breasts it always stays at the base value).
- **Scene View.** Every volume of the selected component is drawn with a dark outer stroke so it reads on white and dark avatars: PhysBone radius dashed (yellow), colliders solid (green), touch and slap receivers dotted (orange / magenta), tagged PB / COL / TOUCH / HIT. The part inside the mesh is drawn thin and dim, **X-ray** shows everything at full strength, and **Selected volume only** hides the rest. Click a dot (or a row in the *Volumes* list) to select a volume, then use **Move / Rotate / Size** in the panel at the top left of the Scene View; edits show in the inspector at once, and Undo works. **Test probe** (*Collision > Test probe*) is a ball you place to see which volumes it overlaps, with *Centered hit*, *Near miss* and *Opposite side* checks. It is a geometric preview only: check the real slap in VRChat.
- **Radius on scaled rigs.** The PhysBone radius is now written so the built volume measures exactly what the preview shows, even when the avatar or its hips are scaled (VRChat multiplies a PhysBone radius by the scale of its transforms). On a rig with scale 1 nothing changes; on a scaled rig the volume now matches the value you set.

Posture deformation (bending, lying) for the glutes is not built yet. When the avatar has both modules, the radial gets an **All** toggle (`SF/On`, 1 extra synced bit) that turns every module off at once. One Breast and one Glutes component per avatar. All Softform modules of an avatar share one synced-bit budget of 8 (the warning counts every module together, `SF/On` included).

## Radial menu

| Entry | Meaning | Synced bit |
|---|---|---|
| On | Master switch for the whole module | yes |
| Gravity | Posture-based stretch / squash / splay | yes |
| Touch Others | Other players' hands flatten the breast (Touch Others = In the menu) | yes |
| Touch Self | Your own hands flatten the breast (Touch Self = In the menu) | yes |
| Allow Grab | Others can grab (only if Allow Others Grab is on) | yes |

The glutes module has the same toggles with the `GP/` prefix, but its menu only shows *On* by default: Touch Others / Touch Self are *Always on* (nothing in the radial), and *Allow Grab* appears only when *Allow Others Grab* is on.

Touch Others / Touch Self can be **Off** (not built), **In the menu** (a toggle) or **Always on** (no menu entry, no bit).

## Cost

Default build of the breast module: 3 PhysBone components, 6 affected transforms, 7 contacts, 4 synced bits (all Softform modules together may use 8). The Performance foldout shows the live count and the PC / Quest rank.

**Gravity modes.** *Angle* (the default) reads the posture from two plumb PhysBones through their angle parameters and builds **no gravity contacts**: it adds 1-2 PhysBones (2-4 transforms) and keeps the breast build at 2 contacts. *Plumb* uses a plumb PhysBone and 5 contacts (a sender and Front, Back, Side_L, Side_R). *Upright only* uses the built-in Upright parameter and needs nothing. *Off* removes gravity.

| VRChat PC "Excellent" limit | Value |
|---|---|
| PhysBone components | 4 |
| Affected transforms | 16 |
| Colliders | 4 |
| Collision checks | 32 |
| Contacts | 7 |

Synced parameters: Softform keeps all its modules together within 8 bits, and the breast module alone within 5. The default breast + glutes pair uses 6.

- **Allow Others Grab**: doubles PhysBones, transforms and collision checks and adds 1 synced bit.
- **Touch Top / Touch Impact**: +2 contacts each. **Mutual squash**: +3 contacts.
- **Breast colliders**: 1 collider per breast and extra collision checks.
- **Intensity** (seated / AFK / idle-and-speed / bra): 0 synced bits, 0 PhysBones. All at 1 with no bra parameter builds nothing.

## Avatar Optimizer (AAO)

Softform removes its own component during the Generating phase, before Trace and Optimize runs, and generates only standard VRChat and Modular Avatar components, which AAO already understands. No extra setup is needed. If you have AAO 1.7 or newer installed, `Tests/Aao` (in the git repository only, not in the VPM package) runs a build with Trace and Optimize and checks that the generated parts survive.

## Troubleshooting and FAQ

- **Does it work on Quest?** Not yet: there is no Quest variant. Any AudioSource (the slap sound) ranks a Quest avatar Very Poor.
- **Can I move my own presets between avatars or share them?** Yes: **Import / Export JSON** in the Physics tab. Sample files are in the package's `Presets` folder.

- **"No hand PhysBoneColliders found"**: add VRCPhysBoneColliders to your hands (auto-detected on humanoid rigs) or assign them in *Hand colliders*.
- **"Base bones are not X-symmetric"**: the left and right bases are more than 5 mm from mirror images; fix the rig or ignore the warning.
- **"Existing PhysBone ... will be disabled"**: PhysBones that already move the breast bones are disabled at build so they do not fight Softform.
- **Colliders do not follow the avatar's size when the size is changed by VRCFury toggles**: turn on *Manual size source* and set the parameter and the weights per size blendshape.
- **Synced parameters over budget**: turn off *Allow Others Grab* (the fix button does it), set a touch toggle to *Always on*, or free parameter memory elsewhere.
- **Seated / AFK**: Softform uses VRChat's built-in `Seated` and `AFK` Bool parameters; they are not synced by Softform.

Spanish text in the inspector was written by hand; corrections are welcome.

## Credits and license

- Logo by **Lord_Aspen**, used with permission. The logo is not covered by the license below.
- Slap sounds (`Audio/SF_Slap_1..5.wav`) were recorded by the author for Softform and are covered by the license below.
- Code, presets, sounds and documentation: MIT, see [LICENSE.md](LICENSE.md).
