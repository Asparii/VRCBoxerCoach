# Test fixtures

Short clips of the owner's real recordings, so CI tests the app on real movement (DESIGN.md §15, D45). Each folder is a
recording in the app's own format (`session.json` and `poses.bin`, §9.4), under 5 MB.

| Folder | From | What's in it | Size |
|---|---|---|---|
| `part3-boxing` | Parity session, Part 3 (2026-12-08), 0:20–2:25 | Standing, then two rounds of shadowboxing with a walking rest between them | 4.8 MB |
| `part3-not-boxing` | The same recording, 3:46 to its end | Walking, waving, using the menus, sitting down and standing up, standing still, nodding | 2.9 MB |

- Devices: headset, two controllers, and three trackers on the left foot (1), right foot (2) and hips (7).
- **Changed from the original:**
  - times start at 0 at the clip's start;
  - OSC values from before the clip are kept at time 0;
  - avatar IDs are replaced with `avtr_00000000-0000-0000-0000-000000000001`, and the world ID with `wrld_00000000-0000-0000-0000-000000000000`;
  - `capture` counts only the clip's frames, and `performance` is left out.
- Nothing else is changed: the poses are as recorded.
- New clips must follow the same rules: under 5 MB, IDs replaced, no VRChat log lines (they hold other players' names).
