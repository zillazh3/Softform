# Softform

Soft-body physics for VRChat avatars (breasts and glutes), built at avatar build time with NDMF and Modular Avatar.

- **Use it:** add the VPM listing to VCC: `https://zillazh3.github.io/Softform/index.json` ([add to VCC](vcc://vpm/addRepo?url=https://zillazh3.github.io/Softform/index.json)). Documentation: [package README](Packages/com.softform.core/README.md) ([español](Packages/com.softform.core/README.es.md)).
- **Changelog:** [CHANGELOG.md](Packages/com.softform.core/CHANGELOG.md). **License:** [MIT](Packages/com.softform.core/LICENSE.md) (the logo is by Lord_Aspen, with permission, and is not covered).

## Repository layout

| Path | What |
|---|---|
| `Packages/com.softform.core` | The package (the only thing that ships). `Tests` is development-only and is left out of the zip and the unitypackage. |
| `Website`, `source.json` | The small web page and the source of the VPM listing, built by `.github/workflows/build-listing.yml`. |
| `Booth` | The files bundled with the Booth download (readmes and preview placeholders). |
| `assets` | Source artwork (logo by Lord_Aspen). |

## Releasing (maintainer)

One-time setup on GitHub: make the repository public, and set **Settings > Pages > Source** to **GitHub Actions**.

For each release:

1. Update the `version` in `Packages/com.softform.core/package.json` and add a `## [x.y.z] - date` section to the changelog.
2. Commit, push, then push a tag equal to the version: `git tag 0.3.0 && git push origin 0.3.0`.
3. **Build Release** builds the VPM zip and the unitypackage, creates the GitHub release, and uploads the Booth bundle as a workflow artifact. When it finishes, **Build Repo Listing** rebuilds the VCC listing on GitHub Pages.

The workflow stops with an error if the tag and the `package.json` version differ.
