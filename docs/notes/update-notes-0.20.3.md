# Steambirds Alliance Revive 0.20.3

**Status: not released.** English notes for GitHub: `release-notes-0.20.3.md`.

Base: 0.20.2 (30/12/2026). Client **201219.1413**. Steambirds Quieter **1.46.0**.

## Launcher

- **Fix:** the first page no longer shows a sideways scroll bar under *What's new*. The page is built before it has a size, and the bar turned on at that moment stayed on screen although the text fit. The notes now start scrolling once their panel has a size (`Launcher\UI\WelcomePage.cs`).
