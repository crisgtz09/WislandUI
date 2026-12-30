# Desktop shell preview

The desktop shell is a supplementary Windows interface, not an Explorer replacement.

- A bar and a centered application dock are created for each connected display using its work area and DPI.
- The dock obtains application icons from the Windows shell. Installed shortcuts are launched through Windows.
- The clock and independent system status card remain hosted below Explorer's icon layer. Both have persisted placements; the system card can be hidden, restored or moved to another monitor from the tray.
- The Desktop menu groups visible entries from the current user's desktop and the public desktop. It does not rename, move, delete, copy, or hide them. Closing the view restores the normal desktop immediately.
- Optional clean mode hides only the existing Explorer icon view for the current session. A separate watchdog restores the original visible view if WislandUI terminates unexpectedly. It does not change file locations, icon positions or registry settings. The grouped desktop view remains available.
- The native taskbar remains available. No shell replacement, registry modification, or administrator privileges are required.

## Design reference

Visual direction: [IslaUI](https://github.com/Yulian7G/IslaUI), GPL-2.0. WislandUI uses its own C# implementation, Windows-provided icons and the actual desktop wallpaper. No upstream source code, imagery, or assets were incorporated.

## Release gate

The Windows preview workflow publishes PNG renders of the bar, dock, system status and control center for visual inspection. Those renders verify the drawing path only; they do not replace a live Windows session.

Before promoting a preview, verify on Windows 11 with:
- One and two monitors, different DPI values, portrait and negative-coordinate displays.
- Taskbar visible and auto-hidden, including secondary taskbars.
- Open applications and Show Desktop; chrome should not cover normal application windows.
- Explorer restart, monitor disconnect and reconnection.
- Existing widget placement and the read-only desktop grouping view.
- Light and dark themes with actual wallpapers.

Native icon position rearrangement and a replacement taskbar are not part of this preview. Clean mode is opt-in, and does not override an already hidden icon view. The Windows smoke suite checks restoration after termination when an interactive Explorer icon view is available.
