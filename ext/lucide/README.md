# Lucide icons

The SVG files in `icons/` come from `lucide-static` 1.96.0:
https://www.npmjs.com/package/lucide-static/v/1.96.0

To regenerate the PNGs, install or extract `resvg` 0.51.0 and run:

```powershell
./build/generate_lucide_icons.ps1 -ResvgPath <path-to-resvg.exe>
```

Add `-Check` to verify that the existing PNGs match the SVGs without changing them.
Generated PNGs are committed and embedded in TracExplorer.Common; normal builds do not require resvg.
See `Lucide-LICENSE.txt` for the Lucide and Feather notices.
