# Steambirds Alliance Revive 0.15.0

**Status: not released.** Changes for 0.15.0 go here until the release.

Base: 0.14.0 (08/12/2026). Client **201219.1413**. Steambirds Quieter **1.34.0**.

## Fixes

### Launcher

- **Enemy AI and Formation tabs open on high DPI screens.** On a screen scaled above 100% (175% for example) both tabs
  showed "SplitterDistance must be between Panel1MinSize and Width - Panel2MinSize" instead of opening: the state list split
  (Enemy AI) and the list splits of the Formation pages set their minimum heights while the new split was still its default
  150x100 size. They now start large enough for those minimums (`AiBrainEditor.States.cs`, `FormationTab.Pages.cs`).
