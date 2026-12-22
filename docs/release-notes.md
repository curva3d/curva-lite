# Release notes

## After 0.1.3

- The frame of a door or window style can be deleted, after a question, and added again. The stop and the leaf stay.
- The frame of a window can follow the depth of its wall ("Frame depth follows the wall", off at the start).
- The stop of a door has attributes of its own. While it has none, it looks like the frame.
- The leaf of a door or window can stand at the interior side, in the middle or at the exterior side of its frame.
- A window can do without its glass or without the frame of its glass, and keeps an aperture and a maximum aperture.
- A door can be cut part of the way into its wall. **A door that was saved with a cut depth is now cut part way after its next
  change**, as the setting says. Until now it was cut all the way through.
- Tables and tags can show `leaf_place`, `frame`, `aperture` and `maximum_aperture` of doors and windows.
- 0.1.3 and older open files that use one of these, but cannot edit such a door, window or style: they say that it was made by
  a newer version. Other files are saved as before.
