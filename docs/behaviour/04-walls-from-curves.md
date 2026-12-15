# Walls from curves

Cleared to build. Seen in VisualARQ 3.2 in empty models on 14 December 2026, and with arcs and circles on
15 December. Points marked **(to confirm)** are not tested there yet.

The `Wall` command has an option, **FromCurves**. The user picks curves that are already in the model and
presses Enter. The walls get the settings in the command's panel.

| Curve | Result |
|---|---|
| Polyline | One wall for each straight piece, joined at the corners, all in the direction of the curve. |
| Closed polyline | The same, and the last wall joins the first. |
| One single straight line | Refused, as tried in VisualARQ 3.2. Curva Lite says why. Draw that wall with two clicks. |
| Several lines at once | One wall for each **(to confirm)** |
| Level curve above the ground | The walls start at the height of the curve, plus the elevation setting. |
| Curve that is not level | No wall. |
| Arc, circle, polyline with arcs | Curved walls in VisualARQ ([26-curved-walls.md](26-curved-walls.md)). Curva Lite has straight walls only, so for now: no wall for the curved pieces. |

- The curves stay in the model as they were, and the walls do not follow them afterwards.
- One undo takes back all walls of the command.
- Curves that are selected before the command starts are not used: the command asks for them.
- When curves are skipped, one message says how many and why. The others still become walls.
- Pieces shorter than the shortest wall that can be drawn are skipped in the same way.
