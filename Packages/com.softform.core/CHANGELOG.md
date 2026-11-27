# Changelog

All notable changes to this package are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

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
