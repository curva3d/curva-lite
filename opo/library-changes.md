# Library changes not taken yet

The library at opo-format/library `main` (8cd5c66, built with opo-rs 3b07de4) changes the shape of existing objects that we ship. Objects in people's files must not change shape just because Curva Lite is updated, so these changes are not taken into `opo/library` yet. Each one below is for its own thread to take on purpose.

Figures are from `opo changes` (base objects against the new build, all variants). The reasons are OPO commits after `b0312fa`.

| Object | Variants changed | What changes | OPO commit (why) | Status |
|---|---|---|---|---|
| stair-curved | 5 of 5 | 3D volume +29.5 % (0.189 to 0.244 m3); a timber riser board under each tread | 5b14ea0 closed riser boards hold the treads up, new default (#588) | Kept at present version. A default change, not a fault repair |
| stair-walkline | 29 of 29 | 3D volume +5.9 % (1.259 to 1.334 m3); corner underside follows the step; plan lines 6.16 to 6.72 m | f2a71af winder corner part of the step's own loft (#710); 69ffb52, 8f551f3 (slab boards and separate materials) | Kept |
| roof-pitched | 18 of 18 | Layers renamed or removed; reinforced concrete part added | 06679bf layered elements are one solid in 3D; layers are layer solids (decision 0031) (#508) | Kept |
| railing-guard | 24 of 24 | Volume -2.5 %; box moved up to 35 mm; steel part names | 638aa2f rails and posts only, with_infill switch (#685); bd25905 gap from the post face for the balusters (#607); 2d8174e corner posts (#606) | Kept |
| door-double-swing | 2 of 21 (hollow_metal frame only) | Frame, casing and stop become pressed steel; volume -5.9 % for that variant | 55e2b18 hollow_metal frame is a pressed steel channel (#582) | Kept |
| window-casement | 45 of 46 | Volume +2.4 %; box up to 10 mm larger | Sill boards, surround and lintel fixes: 1eb4130 (#692), 9fef1ce (#663), d95a216 (#580), 42da76f (#560) | Kept for all windows. Sash angle and round or drawn outline go only into new windows, with a save number |
| curtain-wall-stick-openings | 42 of 42 | An error appears or goes | Builds from the nested curtain-wall-stick, curtain-wall-mullion and curtain-wall-panel, which changed upstream (#637, #639, #681, #684). Not the engine | Kept. Built parts of ours; see README |

Not changed by the newer library: window-hung and window-sliding (no change in `opo changes`).

Objects added (new to us): door-entrance-assembly (OPO #151).

Still to look at: the new library's window-casement sash angle (#133) and round and arched outlines (#153), for new windows only.
