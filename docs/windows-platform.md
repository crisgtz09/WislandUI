# Windows platform adapter

The desktop information use case aggregates clock, battery and display topology ports. Platform-specific implementation resides in the Windows adapter.

Battery information comes from the Windows power status API. Unknown values remain unknown; devices without batteries do not display a synthetic charge percentage.

Display topology uses native monitor enumeration and monitor work areas. Coordinates describe native desktop pixels when the caller uses a per-monitor DPI-aware context. The initial display identifier is the Windows display device name, not a hardware serial number. Identifiers can change when display topology changes.

The UI will translate device-independent widget placement into the display's pixel coordinates. The Windows adapter does not alter Explorer, display settings or power settings.

The platform tests exercise deterministic mapping and service behavior without requiring hardware or a graphical desktop.
