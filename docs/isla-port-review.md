# IslaUI reference audit

Reference: [Yulian7G/IslaUI](https://github.com/Yulian7G/IslaUI), tree
`478459b1039a84a073dd7f8625145c6cc90696dd` (GPL-2.0).

The Windows implementation uses independent code. IslaUI's algorithms, assets and
QML are not bundled. A direct source port must retain the upstream notices and
satisfy its GPL terms; do not import code without resolving the project's license.

| Upstream component | Behavior observed | Windows adapter / remaining difference |
| --- | --- | --- |
| [Bar.qml](https://github.com/Yulian7G/IslaUI/blob/478459b1039a84a073dd7f8625145c6cc90696dd/src/plasmoide/contents/ui/Bar.qml) | Full-width top edge, 44 logical pixels; lower layer normally, edge reveal with maximized windows | DesktopChrome; physical monitor bounds, nonactivating edge reveal. No animated shade layer yet. |
| [Dock.qml](https://github.com/Yulian7G/IslaUI/blob/478459b1039a84a073dd7f8625145c6cc90696dd/src/plasmoide/contents/ui/Dock.qml) | High-resolution imagery, smoothing/mipmaps, pointer-centered magnification, launchers and task model, search and trash | Windows shell image lists and filtered application discovery; animated magnification, search, trash and task grouping remain open. |
| [ControlCenter.qml](https://github.com/Yulian7G/IslaUI/blob/478459b1039a84a073dd7f8625145c6cc90696dd/src/plasmoide/contents/ui/ControlCenter.qml) | Four-column mixed spans; same cards when editing; drag to reorder, removal badge, compact add panel | ControlCenterPanel keeps cards and implements drop reordering; current two-column half-width/full-width grid is not full upstream mixed spans. |
| [Frost.qml](https://github.com/Yulian7G/IslaUI/blob/478459b1039a84a073dd7f8625145c6cc90696dd/src/plasmoide/contents/ui/Frost.qml) | Compositor blur assigned to marked glass regions, not a wallpaper screenshot | WallpaperFrost remains an approximation. Native composition material is separate work. |
| main.qml | Independent shell bar and dock in desktop mode; own tray host | Windows taskbar auto-hide session, restoring the prior setting on exit/crash. Windows taskbar still available at its edge and via Windows key; no Explorer replacement. |

Visual acceptance requires the editor and normal panel at matching scale, sharp
icons at 100/125/150%, edge reveal with maximized windows and no interference
with fullscreen, and primary/secondary monitors with different DPI. CI must
capture both panel modes and verify taskbar recovery. Physical mixed-DPI and
Explorer restart are separate manual release gates.
