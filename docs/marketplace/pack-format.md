# Mini-app pack format (draft for build)

Version 0.1 · 8 Dec 2026 · Follows the founder decision "engines in the app, mini apps from the cloud" (see `mini-apps-evaluation.md`, section 3). This file is the contract between the pack build tool, the CDN and the app. It changes here before the code does.

## 1. Files on the CDN

```
catalog.json                          signed index of all live packs (one per environment: dev, beta, live)
catalog.json.sig                      Ed25519 signature of catalog.json
packs/<packId>/<version>/manifest.json
packs/<packId>/<version>/manifest.json.sig
packs/<packId>/<version>/<variant>/*.bundle     Addressables bundles for one build variant
packs/<packId>/<version>/<variant>/catalog.json Addressables content catalog for that variant
```
`<variant>` = `<platform>-<unityVersion>-<textureFormat>`, e.g. `android-6000.3-astc`, `ios-6000.3-astc`.

The same files are mirrored to the fallback host. The app trusts signatures, not hosts.

## 2. manifest.json

```json
{
  "schema": 1,
  "id": "calm.monsoon-breath",
  "version": "1.0.0",
  "engine": "calm",
  "engineApi": 1,
  "minApp": "1.2.0",
  "title":       { "en": "Monsoon Breath", "hi": "..." },
  "description": { "en": "Slow breathing by the rain window.", "hi": "..." },
  "ageRating": 3,
  "price": { "sku": null },
  "permissions": ["mic"],
  "network": [],
  "phoneMode": false,
  "variants": {
    "android-6000.3-astc": {
      "firstSceneBytes": 18400000,
      "totalBytes": 41200000,
      "files": [ { "path": "calm_world.bundle", "bytes": 30100000, "sha256": "..." } ]
    }
  },
  "content": [
    { "item": "Rain window panorama", "licence": "Own (Codex)", "credit": null },
    { "item": "ISS model", "licence": "NASA media guidelines (no copyright)", "credit": "NASA" }
  ]
}
```

Rules:
- `engine` must be an engine compiled into this app, with `engineApi` ≤ that engine's API version. Otherwise the tile says "Update Bombay Blues to open this".
- `price.sku` stays null: mini apps are free (founder: "we will not pay for anything", and mini apps are part of the free product). The field is kept so the format doesn't have to change later.
- `content` lists every item with a licence from the allowed list (`mini-apps-evaluation.md` section 2.9). The build tool refuses to sign a pack with a missing or disallowed licence (NC, ND, unknown).
- Permissions vocabulary: `hands`, `mic`, `location`, `gallery.read`, `ar6dof`, `phoneMode`. `network` is a list of allowed domains; empty means offline only.

## 3. Signing and checks
- Ed25519. The private key lives offline (never on the CDN or in CI logs). The app pins two public keys so one can rotate.
- The app checks, in order: catalog signature → manifest signature → variant exists → engine/API/app version → free storage → download → SHA-256 of every file → load.
- Any failure: the pack isn't opened, the download is deleted, and the user sees one plain line ("This download didn't arrive intact. Try again."). No crash, no half-loaded scene.

## 4. Cache
- Packs live under the app's persistent data path, `packs/<id>/<version>/`. Save data lives elsewhere (`saves/<id>/`) and survives eviction and updates.
- Least-recently-used packs are evicted when free space drops below a threshold; packs the user pinned are never evicted.
- Downloads over mobile data ask first and show the size.

## 5. Engine API (what a pack may use)
Packs carry no code. An engine reads only these from a pack: scenes and prefabs that reference the engine's own scripts, ScriptableObject data defined by the engine (timelines, hotspots, breathing patterns, star lists), textures, meshes, audio, video and string tables. Shaders come from the app.

Each engine publishes its `engineApi` number and the list of ScriptableObject types it accepts. Changing or removing a field bumps the number.
