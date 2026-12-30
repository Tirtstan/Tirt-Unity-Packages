# Tirt Hierarchy Tools (`com.tirt.hierarchy-tools`)

Four focused Unity 6.7+ Editor quality-of-life tools that keep large scenes tidy and catch broken prefab references early.

## What's Included

- **Filtered Hierarchy Icons:** Shows clear component icons in the Hierarchy while letting you hide noisy defaults like `CanvasRenderer` or `MeshFilter` via **Project Settings › Tirt › Hierarchy Icons**.
- **Scene Switcher Toolbar Popup:** Jump between scenes in your project directly from the Hierarchy toolbar without digging through the Project window.
- **Move Component to Top:** Right-click any component in the Inspector (`Move To Top`) to push it right beneath `Transform` in one click.
- **Missing-Script Validator:** Scan every prefab or open scene for missing `MonoBehaviour` references — and optionally strip them cleanly — from **Tools › Tirt › Validation**.

**Skip it if:** You already use another full-featured Hierarchy extension or prefer stock Unity.

## Install

Add to `Packages/manifest.json`:

```json
"com.tirt.hierarchy-tools": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.hierarchy-tools#hierarchy-tools-v1.0.1"
```

## Usage

Everything activates automatically upon install:
- Configure icon exclusions in **Project Settings › Tirt › Hierarchy Icons**.
- Audit prefabs or scenes via **Tools › Tirt › Validation › Validate Prefabs** or **Validate Scene Scripts**.

## License

[MIT](LICENSE.md) © Tirt
