# Parity report

The owner's parity session on 2026-12-08 (D35, `tools/parity-world/README.md`). Each recording was checked with the app's parity check (DESIGN.md §7.4); the step maps and the arm-span fit were done by hand from the same files. This report answers U1–U4 and U7 for the owner's setup (DESIGN.md §18), and its numbers drive §8.

Only pose numbers, OSC values and times were looked at. No player names, and no avatar or world IDs.

## Setup

- **Headset:** Deckard MP (wireless). **Controllers:** Roy_Left and Roy_Right. **Trackers:** 3 VIVE Tracker 3.0 MV, on the left foot, right foot and hips.
- **VRChat:** 125 fps (111 fps in the first Part 1). Player Height mode, with the owner's usual setting (about 190 cm, see U4).

## Recordings

| Recording | App | Length | What |
|---|---|---|---|
| 2026-12-08 13:31:29 | 1.1.1-beta.1 | 12:00 | The first Part 1, without hands-up markers. Kept for its arm-span and avatar data. |
| 2026-12-08 21:19:39 | 1.1.1-beta.1 | 6:53 | Part 1, steps 1–7, without markers. The steps were found from OSC events and movement. |
| 2026-12-08 21:27:27 | 1.1.1-beta.1 | 8:04 | Part 1, steps 8–13. One marker per step. |
| 2026-12-08 21:39:21 | 1.1.1-beta.1 | 8:52 | Part 2: all the good examples, then all the mistakes. 7 markers. |
| 2026-12-08 21:54:09 | 1.2.0-beta.1 | 5:03 | Part 3: shorter rounds than the script, with a marker at each round and rest. |

- With `1.1.1-beta.1` the parity lines were copied from VRChat's log afterwards, and `startedAt` wasn't exact (§9.4), so those recordings' latency isn't used.
- Part 4 (the round test, M3) isn't covered here.
- Each session folder also has a `notes.md` with its step map, on the owner's PC.

## Results

### U1 — TrackingType at calibration: verified

- Every calibration sent `TrackingType` 2 and then 6 (full body) within 0.1 s. Every avatar load did the same, together with `/avatar/change`.
- With the hip tracker off it was 5, and with one foot tracker off it was 4. When the tracker came back it returned to 6 by itself, without a recalibration.
- Around each calibration, the avatar's hands were up to 1 m off the controllers from about 2 s before the event to 2 s after it. The parity check leaves out those seconds.

### U2 — tracker assignment: verified for the owner's trackers

- In every setup of every recording, each tracker turned with exactly one bone: left foot, right foot or hips. Their angle typically (median) varied by 0.1–1.9°, and by at least twice as much with any other bone.
- The offset from tracker to bone stays the same within a setup, but changes at each calibration: by up to 7 cm at the same scale, and by up to 28 cm when the scale or avatar changes. So the app must take the offsets at calibration (§8), not use fixed ones.
- Not tested: whether VRChat assigns by position (swapping trackers between body parts).

### U3 — controller offsets: measured

- **Hand tracking point** (`GetTrackingData`): 0, −15, −100 mm in the controller's axes (x right, y up, z forward), turned 90° about −z. It's the same for both controllers, in every Player Height setup of every recording, to 1 mm.
- **Hand bone:** about ±33, 37–66, −165 to −181 mm, turned 168°. VRChat's IK places it, so it moves by a few centimetres. With Player Height at 160 cm, well below the owner's real height, it varied by up to 14 cm (95th percentile), most likely because the scaled-up reach is longer than the avatar's arms.

### U4 — scale: verified for Player Height mode

- Relative to the play area, VRChat's head is the headset's position times *s*, to about 1 mm, with no other offset or turn.
- *s* = the avatar's eye height (OSC `/avatar/eyeheight`) ÷ the player's eye height. The player's eye height depends only on the Player Height setting, not on the avatar:

| Player Height | Player's eye height (avatar eye height ÷ *s*) |
|---|---|
| 160 cm | 1.503 m |
| 180 cm | 1.694 m |
| 200 cm | 1.884 m |
| the owner's usual | 1.789 m, with 5 avatar eye heights from 0.712 to 1.700 m |

- These fit a straight line to 1 mm: **eye height = 0.9525 × Player Height − 21 mm**, if the slider landed exactly on 160, 180 and 200. By that line the owner's usual setting is about 190 cm. The first Part 1's "−20 cm" and "+20 cm" steps landed on about 180 and 202 cm.
- **Arm-span mode** works differently. VRChat scales the whole play area by *k* and lifts it:
  - *k* = 0.9084, a lift of 75 mm. The first Part 1 had *k* = 0.851 and a lift of 54–59 mm. This fits to 1.0–1.5 mm;
  - avatar eye height ÷ *k* was 1.871 m and 1.876 m, so the arm-span measurement gave nearly the same eye height both times;
  - what sets the lift isn't known.

  The boxing world only allows Player Height mode (the owner, 2026-12-08), so the app doesn't model arm-span mode. The parity check shows its lift as a large head error.
- Not tested: VRChat's own avatar scaling. Both Part 1 sessions switched avatars instead.

### U7 — predicted poses: verified on the owner's headset

- In the one recording with an exact `startedAt` (Part 3, `1.2.0-beta.1`), VRChat's head matched the headset pose the app recorded **41 ms later**. The clocks line up to within 3 ms. Head movement alone gives 33 ms.
- So VRChat uses predicted poses: it shows where the headset will be, about 40 ms ahead of the app's unpredicted poses, on this wireless headset at 125 fps.
- The `1.1.1-beta.1` recordings gave 76, 33, −54 and −40 ms. Their `startedAt` was off by up to about 0.1 s, so they're not used.
- Every new parity recording measures it again, which will show whether it changes with the frame rate or the headset.

## Technique examples (Part 2)

Recording 2026-12-08 21:39:21. Times are from the start of the recording. All fighting was in the owner's usual stance (left foot forward).

| Time | What |
|---|---|
| 0:02 | ✋ start |
| 0:08 | Good: jab (5) |
| 0:14 | Good: cross (5) |
| 0:20–0:30 | Good: lead hook, then rear hook |
| 0:30–0:45 | Good: lead uppercut, then rear uppercut |
| 0:45–1:05 | Good: jab and cross to the body |
| 1:05–1:25 | Good: slips |
| 1:25–1:40 | Good: rolls |
| 1:40–2:10 | Good: footwork |
| 2:10–2:40 | Good: pivots |
| 2:44 | ✋ step 25: good guard, still |
| 3:20 | ✋ step 25: dropped guard, still |
| 3:54 | ✋ step 25: 10 punches letting the other hand drop |
| 4:30 | ✋ step 26, one marker for all three: head level to 4:42, leaning left at 4:44 and right at 4:50 |
| 4:59 | ✋ step 27: 35 s of shadowboxing, in the usual stance |
| 5:37 | ✋ the mistakes, in the same order: jab 5:40, cross 5:50, hooks 6:00–6:15, uppercuts 6:15–6:35, body 6:35–6:55, slips and rolls 6:55–7:40, footwork 7:45–8:25, pivots 8:30–8:45 |

## Boxing and everyday movement (Part 3)

Recording 2026-12-08 21:54:09.

| Time | What |
|---|---|
| 0:02 | ✋ round 1; boxing 0:25–0:58 |
| 1:02 | ✋ rest, walking |
| 1:32 | ✋ round 2; boxing 1:35–2:15 |
| 2:19 | ✋ rest, walking, with a crouch at 2:35 |
| 3:00 | ✋ round 3; boxing 3:05–3:40 |
| 3:40 | ✋ not boxing (step 29): waving around 4:05, sitting down and standing up 4:25–4:32 |
| 4:40 | ✋ step 30: still to 4:55, then nods |

## Parity check changes from this session

- The seconds around a calibration or avatar change (2 s before the OSC event to 3 s after) are left out of the setups. Before, the hands' offsets in those seconds made one setup's hand-bone spread over 300 mm.
- One second's scale can be 0.3% off each way during fast moves such as rolls. A new setup now needs the scale to change by 0.5% for 2 measured seconds in a row, compared with the setup's median. Before, Part 2 split at 7:13 for no reason.
