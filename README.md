<div align="center">

<img src="assets/icon/softform_logo_oscuro.png" alt="Softform logo" width="170">

# Softform

**Soft-body physics for VRChat avatars.**<br>
Breasts and glutes with PhysBone presets, gravity, touch and slap. Built when you upload; your original avatar is never modified.

### [**Install with VCC &rarr; zillazh3.github.io/Softform**](https://zillazh3.github.io/Softform/)

[![Release](https://img.shields.io/github/v/release/zillazh3/Softform?label=release&color=f2a900&labelColor=1a1415)](https://github.com/zillazh3/Softform/releases/latest)
[![License: MIT](https://img.shields.io/github/license/zillazh3/Softform?color=c4161c&labelColor=1a1415)](Packages/com.softform.core/LICENSE.md)
![Unity 2022.3](https://img.shields.io/badge/Unity-2022.3-f2a900?labelColor=1a1415&logo=unity&logoColor=white)
![VRChat SDK 3.10.6+](https://img.shields.io/badge/VRChat%20SDK-3.10.6%2B-c4161c?labelColor=1a1415)

[English docs](Packages/com.softform.core/README.md) &nbsp;&middot;&nbsp; [Documentación en español](Packages/com.softform.core/README.es.md) &nbsp;&middot;&nbsp; [Changelog](Packages/com.softform.core/CHANGELOG.md) &nbsp;&middot;&nbsp; [Releases](https://github.com/zillazh3/Softform/releases)

</div>

---

## ✨ What it does

| | |
|---|---|
| **Presets that feel right** | 15 breast presets and 3 glute presets. Edit them, save your own, or share them as JSON. |
| **Gravity and posture** | Stretch, squash and splay follow how the body leans. |
| **Touch and slap** | Hands (yours and other players') flatten the body. A slap adds a sound, a particle burst and a wobble. |
| **Follows your sizes** | Colliders and contacts follow the avatar's own size blendshapes. |
| **Intensity** | Seated, AFK, idle and bra parameters scale the physics, with no synced bits. |
| **Radial menu** | On, Gravity, Touch and Allow Grab, plus one master toggle when both modules are on. |
| **One-click setup** | `Tools > Softform > Setup` finds the bones, mesh and size shapes by name and adds the components. |
| **Non-destructive** | Editor-only, built with NDMF and Modular Avatar, removed from the built avatar. Works with Avatar Optimizer. |

## 📦 Install

1. Open the **[install page](https://zillazh3.github.io/Softform/)** and press **Add to VCC** (or copy the listing URL into **VCC > Settings > Packages > Add Repository**).
2. In your project, add **Softform**. VCC installs NDMF and Modular Avatar for you if they are missing.

No VCC? Download the `.unitypackage` from the [releases](https://github.com/zillazh3/Softform/releases), after installing the packages below.

| Requirement | Version |
|---|---|
| Unity | 2022.3 |
| VRChat Avatars SDK | 3.10.6 or newer |
| NDMF | 1.15.0 or newer |
| Modular Avatar | 1.19.0 or newer |

## 🚀 Quick start

1. Open **Tools > Softform > Setup** and pick your avatar.
2. Check the bones, body mesh and size blendshapes it found, then press **Add Softform Breast** and / or **Add Softform Glutes**.
3. Pick a preset in the component, then upload or Build & Test.

PhysBones and contacts also simulate in Play mode, so you can tune the feel there.

## 📊 Performance

The default breast module builds 3 PhysBones, 6 affected transforms, 8 contacts and 4 synced bits, and every Softform module together stays within 8 synced bits. The inspector shows the live count and the rank.

| VRChat PC "Excellent" limit | |
|---|---|
| PhysBone components | 4 |
| Affected transforms | 16 |
| Colliders | 4 |
| Collision checks | 32 |
| Contacts | 8 |

> **PC only for now.** There is no Quest variant yet: any AudioSource (the slap sound) ranks a Quest avatar Very Poor.

## 📚 Documentation

- [Full documentation (English)](Packages/com.softform.core/README.md): setup, presets, glutes, radial menu, cost, troubleshooting and FAQ
- [Documentación completa (español)](Packages/com.softform.core/README.es.md)
- [Changelog](Packages/com.softform.core/CHANGELOG.md)
- Bugs and questions: [open an issue](https://github.com/zillazh3/Softform/issues)

## 💛 Credits and license

Logo by **Lord_Aspen**, used with permission. The slap sounds were recorded by the author.
Code, presets, sounds and documentation are [MIT licensed](Packages/com.softform.core/LICENSE.md); the logo is not covered by that license.

---

<details>
<summary><b>Repository layout</b></summary>

<br>

| Path | What |
|---|---|
| `Packages/com.softform.core` | The package (the only thing that ships). `Tests` is development-only and is left out of the zip and the unitypackage. |
| `Website`, `source.json` | The listing web page and the source of the VPM listing, built by `.github/workflows/build-listing.yml`. |
| `Booth` | The files bundled with the Booth download (readmes and preview placeholders). |
| `assets` | Source artwork (logo by Lord_Aspen). |

</details>

<details>
<summary><b>Releasing (maintainer)</b></summary>

<br>

One-time setup on GitHub: make the repository public, and set **Settings > Pages > Source** to **GitHub Actions**.

For each release:

1. Update the `version` in `Packages/com.softform.core/package.json` and add a `## [x.y.z] - date` section to the changelog.
2. Commit, push, then push a tag equal to the version: `git tag 0.3.0 && git push origin 0.3.0`.
3. **Build Release** builds the VPM zip and the unitypackage, creates the GitHub release, and uploads the Booth bundle as a workflow artifact. When it finishes, **Build Repo Listing** rebuilds the VCC listing on GitHub Pages.

The workflow stops with an error if the tag and the `package.json` version differ.

</details>
