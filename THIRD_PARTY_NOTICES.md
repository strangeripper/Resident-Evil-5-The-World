# Third-party notices and licence register

## Shipped dependencies
| Component | Version | Licence | Use |
|---|---|---|---|
| OpenTK | 4.9.4 | MIT | OpenGL bindings, math |
| OpenTK.GLControl | 4.0.2 | MIT | WinForms GL host |
| .NET runtime / BCL (incl. `System.IO.Compression` zlib) | 10 | MIT | runtime, zlib |
| xUnit (tests only, not shipped) | — | Apache-2.0 | tests |

## Format references consulted (no code copied unless stated)
| Project | Licence | How used |
|---|---|---|
| Albam (Brachi/albam), `mod-156.ksy`, `arc.ksy`, commit 6242aaff | MIT | Field layout for MOD156 header/mesh; re-implemented in C#. Copyright (c) the Albam authors. |
| Albam (Brachi/albam), `sbc-156.ksy`, `nav-156.ksy` (main, fetched 2026-12-09) | MIT | Collision and navigation mesh layouts; re-implemented in C#. Copyright (c) 2025 Sebastian C. Aguirre Brachi. |
| Albam (Brachi/albam), `lmt.ksy`, `keyframes.py`, `mesh.py` (main, fetched 2026-12-09) | MIT | LMT motion layout, rotation codecs, bone palette mapping; re-implemented in C#. Copyright (c) 2025 Sebastian C. Aguirre Brachi. |
| Re4QuadNewAge | MIT | UX reference only |
| Re4QuadX | MIT | UX reference only |
| Re4QuadExtremeEditor | licence file present, name not yet verified | UX reference only |
| FluffyQuack RE5 notes (forum/wiki) | n/a (documentation) | Landmark cross-checks of s400 enemy positions |
| RE5 randomizer | **no licence** | Behavioural reference only (which fields it edits); no code used |
| ArcToolRevisited | **no licence** | Not used |
| ARCTool (FluffyQuack) | redistribution not permitted | **Not used, bundled, invoked or downloaded** |

MIT licence text (applies to OpenTK, GLControl, Albam-derived layouts):

> Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions: The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software. THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
