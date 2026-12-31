# Steambirds Alliance Revive — branding

Last reviewed: 30/12/2026.

The project's logo and emblem, drawn from scratch with the original game logo as the style reference (black plate, golden yellow,
slanted blocky lettering, extruded "ALLIANCE", head / wings / tail emblem). Nothing is copied from the original image. The
**REVIVE** banner and the ember-orange accent (head visor, rocket-pod cells, "REVIVE" lettering) mark it as the community revival.

| File | What it is | Used by |
|---|---|---|
| `logo.svg` / `logo.png` | Full logo, 2000 x 1480, transparent background | GitHub social preview |
| `icon.svg` / `icon.png` | Square emblem with a big "R", 1024 x 1024, transparent background | avatar, launcher header (`icon.png`), Release Tools and Video Analyser pages (`icon.svg`) |
| `icon.ico` | Windows icon: 16, 24, 32, 48, 64, 128 and 256 px | launcher, Release Tools and Video Analyser programs |
| `discord-logo.png` | Discord's logo (their brand, not ours) | the launcher buttons that open the community Discord |
| `kofi-cup.png` | Ko-fi's cup, cropped from their wordmark (their brand, not ours) | the launcher buttons that open the Ko-fi page |

## Colors

| Name | Hex | Where |
|---|---|---|
| Plate black | `#151019` | plates, wings, outlines (sampled from the original logo) |
| Steam yellow | `#F8BA24` | lettering, head and tail plates (sampled from the original logo) |
| Ember | `#F2622A` | "REVIVE", head visor, pod cells, triangle mark |

The black plate is part of the design: on dark backgrounds it fades into them, as the original logo does. Put the logo on a light
or mid-tone background when you can.

## Editing

The lettering was drawn glyph by glyph (no font) and the SVG files hold plain paths: edit the SVG, then export the PNG and ICO from
it. The script that generated the first versions, `tools\make_logo.py`, is no longer in the repository (git history:
`git show 90308e2^:tools/make_logo.py`).

## Credits

Steambirds Alliance is a game by Spry Fox. This is a fan-made, non-commercial community project, not affiliated with or endorsed by
Spry Fox; the original logo and artwork belong to them.
