# VRCBoxerCoach — Design Document

> Repository: `Asparii/VRCBoxerCoach` (public).

| | |
|---|---|
| Status | Draft 1 — agreed with the owner on 2026-12-05 |
| Audience | The owner, testers and contributors |
| Source of truth | Yes. Code, issues and PRs follow this document. |

## Status

- **Current milestone:** M4 (body model, calibration, sessions and rounds), in progress. The owner approved the plan on 2026-12-09 (§17), with D39–D45.
- **M3 — done** (2026-12-09). The boxing world logs each ring's match state by itself, without any launch option. Two round tests showed that a player who doesn't own the ring gets every round event of their match to the second, while the ring's owner gets only the end of the match. The app uses these lines when the log has them (D37). The world also logs the user's punch counts by category at the end of each match, and the app will show them (D38).
- **M2 — done** (2026-12-08). The parity world is uploaded privately (D34), and the app checks parity after each recording made there (D31, D32). The owner's parity session (D35) answered U1–U4 and U7 for their setup, and the owner accepted `docs/parity-report.md`.
- **Releases:** Main is on `v1.1.0`, Beta on `v1.2.0-beta.2` (3 betas since Main; promote by the 9th, RELEASING.md).
- **Since M1:** a **Check now** button for updates (D28); CI builds Main's delta update from the previous Main release; Velopack's 64-bit `Update.exe` and launcher are packaged. The owner tested the update to `v1.1.1-beta.1`, and then updated to `v1.2.0-beta.1`, the first update installed by the 64-bit `Update.exe`.
- **Still to check:** the next Main release should include a `…-stable-delta.nupkg`, with no "No previous stable release" warning in the publish job.
- **M1 — done** (2026-12-05). The app records SteamVR poses with VRChat's world and OSC values and a performance summary. U6, U8, U9 and U13 are verified, U10 is measured, and the CPU budget is set (D27, §14). Released to Main as `v1.1.0`.
- **M0 — done** (2026-12-05). The app installs, updates itself on Main and Beta, switches channel both ways, and has a **Restart now** button. Main is on `v1.0.0`, Beta on `v1.1.0-beta.1`. U12 is verified (§18).
- **Last updated:** 2026-12-16.

Update this section in the PR that finishes each milestone.

---

## 0. How to use this document (read first)

The tags below say how much freedom you have:

| Tag | Meaning | What you do |
|---|---|---|
| **[DECIDED]** | The owner made this decision. | Follow it. Don't change it, reopen it, or work around it. If it seems wrong, explain why and ask. |
| **[OPEN]** | Not decided yet. | Don't pick for the owner. Present 2–3 options with a recommendation and wait for an answer. |
| **[VERIFY]** | A technical claim that hasn't been confirmed yet. | Test it before building on it. Record the result in §18 in the same PR. |
| **[LATER]** | Out of scope for v1. | Don't build it, and don't add "hooks" for it. |

Also:
- If this document and the code disagree, stop and ask which one is right.
- If something isn't covered here, ask. Don't invent requirements, features or settings.
- The owner is not a full-time developer. Explain choices in plain English, keep changes small, and prefer the simplest design that meets the requirement.

---

## 1. Goal

VRCBoxerCoach is a Windows 11 desktop app for VRChat players who box using full body tracking. It records their tracked movement while they box. After the session, it shows feedback on their form based on real boxing technique.

The app uses **the same pose data VRChat receives**, so its feedback never contradicts what the player saw on their avatar.

### v1 success criteria

- **S1:** A tester installs once and then gets updates automatically, on the channel they chose (Main or Beta).
- **S2:** In the boxing world, sessions record automatically with no clicks needed. Manual start/stop is also available.
- **S3:** After a session, the app shows per-session, per-round and per-punch feedback that is consistent with what VRChat displayed (see R1).
- **S4:** The app does not measurably reduce VRChat's performance. The budget is set from measurements in M1.
- **S5:** The owner can understand, build and release the app without being a full-time developer.

---

## 2. Users and context

- **Users [DECIDED]:** the owner plus a few testers. Testers use the Beta channel.
- **Platform [DECIDED]:**
  - Windows 11 x64.
  - PC VR through SteamVR.
  - VRChat running on SteamVR.
  - Standalone Quest (no PC) is not possible.
- **Boxing world:** `wrld_056ab5d5-e054-4ea7-ad85-dedc734ed7b5` (display name: O2).
  - It has match rounds that can be customised in-world.
  - The owner knows the world's creator, but **the design must not require changes to the world [DECIDED].** World changes may only add optional extras.
- **Performance context:** VRChat is CPU-heavy and mostly loads about 2 cores. VRCBoxerCoach runs alongside it during VR sessions.

---

## 3. Scope

### In v1

1. Self-updating install with a Main/Beta channel choice (§12).
2. Capture of SteamVR poses (headset, controllers, trackers) plus VRChat state (§7).
3. Automatic session recording in the boxing world, with manual override (§9).
4. Rounds from activity detection, plus the boxing world's round events when the log has them (§9.3, D37).
5. After-session analysis of these metric groups: punches, guard and head, movements, lower body, elbows (§10).
6. Coaching rules with defaults based on real boxing technique. Users can change the thresholds (§10.3).
7. Desktop review UI: stats and a timeline of flagged moments (§11).
8. Local storage with a size cap, pinning, and oldest-first clean-up (§9.5).
9. Opt-in debug data sent to the owner's GlitchTip server (§13).
10. Parity test world and parity report, built **before** metrics (M2).
11. The boxing world's own punch counts for each match, shown next to the app's feedback (§7.3, D38). How they're shown is O12.

### Later [LATER] — don't build in v1

- **VR overlay** (recording status plus start/stop in the headset). First candidate after v1. The owner said: "if it complicates v1, do it later".
- **Form feedback in the VR overlay (D46).** While the user boxes, the overlay shows their form as either:
  - a 3D view of their form; or
  - short text tips on what to fix, such as "Stop lowering your guard" or "Rotate on your punches".
- Live coaching cues during rounds. v1 is after-session only. The overlay above is where they'd appear.
- 3D replay of recordings.
- **Sync with recording software (D46).** Line up the app's form visualisation with a video recording of the fight. Start with OBS: the app sends its visualisation to OBS through Spout (a Windows way for apps to share live video), so OBS records it in time with the fight. Other recording software comes later.
- **Mode 2 (analysing another player's form): future idea only.** No design work and no hooks.
- Code signing.

### Non-goals (never)

- Modifying VRChat, injecting into it, reading its memory, or intercepting its network traffic. All of these break VRChat's Terms of Service and its anti-cheat.
- Uploading raw recordings or VRChat log content anywhere.
- Requiring edits to the boxing world.

---

## 4. Hard rules (invariants)

These apply to every change.

- **R1 — Pose parity.**
  - All analysis uses the pose data VRChat receives: SteamVR device poses in the standing room coordinates (`TrackingUniverseStanding`), with VRChat's calibration and scale reproduced (§8).
  - Metrics are based on **tracked** points. Joints that VRChat estimates with its body-fitting (IK), rather than tracking, are labelled "estimated", or not shown.
  - Never "improve" data in a way that makes the app disagree with what VRChat showed.
- **R2 — Performance.**
  - Recording must not measurably affect VRChat (budget: §14).
  - No heavy work during recording. Analysis happens after the session.
- **R3 — Privacy.**
  - Recordings stay on the user's PC.
  - Debug data is opt-in, limited to the allow-list in §13, and never includes identities or recordings.
- **R4 — Simplicity.**
  - Prefer fewer projects, fewer dependencies and fewer settings.
  - Ask before adding a dependency, a project or a setting.
- **R5 — VRChat-safe inputs only.** The only inputs are:
  - the SteamVR (OpenVR) API;
  - VRChat OSC (read-only in v1);
  - VRChat's own log files on disk;
  - files the user picks.
- **R6 — Never interrupt a VR session.**
  - No modal dialogs while recording.
  - Updates install at the next app start, or straight away only when the user clicks **Restart now** (D25). Never while recording.
  - Nothing steals focus.
- **R7 — Honest metrics.**
  - A metric only appears when the trackers it needs are present.
  - When it can't be shown, say why (e.g. "needs elbow trackers").
  - Low-confidence data (for example position from motion-sensor (IMU) trackers) is flagged.

---

## 5. Hardware support

### Supported [DECIDED]

- **Headsets:** any SteamVR headset. No brand-specific code.
- **Controllers:** required.
- **Body trackers:** Vive/Tundra (base stations), SlimeVR and other motion-sensor (IMU) trackers, Vive Ultimate.
- **Quest body tracking** (Virtual Desktop / Steam Link): not targeted in v1. It may work, but isn't tested or promised (O11).
- **Minimum to use the app [DECIDED]:** headset + controllers. Features switch on as more trackers are present.

### What each feature needs

| Feature group | Headset + controllers | + hip | + feet | + elbows |
|---|---|---|---|---|
| Punches | ✔ | better body reference | — | — |
| Guard and head | ✔ | — | — | — |
| Movements: slip, roll | ✔ (from headset) | better | — | — |
| Movements: step back, footwork | approximate (headset/hip travel) | better | ✔ steps | — |
| Movements: pivots | — | hip rotation | ✔ foot rotation | — |
| Lower body (stance, hip rotation, weight shift) | — | needed | needed | — |
| Elbows (flare, telegraphing) | — | — | — | ✔ |

### Motion-sensor (IMU) trackers

These trackers (SlimeVR and similar) give reliable rotation, but their positions come from a body model and drift over time. Metrics that depend on their position carry a confidence flag (R7).

---

## 6. Architecture

```
SteamVR (OpenVR) ──► Pose capture ─────┐
VRChat OSC (OSCQuery) ─► VRChat state ─┼─► Recorder ──► session files (local)
VRChat output log ─► Log watcher ──────┘        │
 (world joins, round events)                    ▼
                                    Analysis (after the session)
                     clean → body model → calibration/scale → rounds →
                     events (punches, movements) → metrics → rules
                                                ▼
                                    Desktop UI (status, review, settings)

Cross-cutting: Updater (Velopack) · Storage manager (cap, pinning) · Debug data (Sentry SDK → GlitchTip, opt-in)
```

### Projects [DECIDED; ask before adding more]

| Path | What it contains |
|---|---|
| `src/VRCBoxerCoach/` | The WPF app: UI, pose capture (OpenVR), OSC, log watcher, recorder, updater, storage manager, debug data. |
| `src/VRCBoxerCoach.Core/` | A class library with **no** Windows, WPF or VR dependencies: pose types, recording format, body model, calibration and scale maths, rounds, event detection, metrics, rules. All logic lives here so it can be tested with recordings. |
| `tests/VRCBoxerCoach.Core.Tests/` | xUnit tests for Core. |
| `tools/parity-world/` | UdonSharp script(s) and setup notes for the parity world. The Unity project itself stays local and isn't committed. |

### Threads

- **Capture thread:** does one small piece of work per display frame. It must not allocate memory in steady state. It runs at normal priority (D27).
- **Writer thread:** receives frames from the capture thread through a queue and writes them to disk in buffered blocks.
- **UI thread:** while recording, status updates are throttled to about 2 per second.
- **Analysis:** a background task, started after the session, at below-normal priority.

---

## 7. Data sources

### 7.1 SteamVR poses

- **Bindings:** Valve's `openvr_api.cs` and `openvr_api.dll` from ValveSoftware/openvr (BSD-3 licence). They're copied into the repo at a pinned version: v2.15.6, in `src/VRCBoxerCoach/OpenVR/`.
- **App type:** `VRApplication_Background`.
  - It doesn't start SteamVR.
  - If SteamVR isn't running, show "Waiting for SteamVR" and retry every few seconds.
  - The overlay type comes with the VR overlay [LATER].
- **Is VRChat running?** Ask SteamVR which app is in the headset. VRChat's app key is `steam.app.438100` (U13). Nothing touches VRChat itself.
- **Coordinates:** `TrackingUniverseStanding` (the same as VRChat).
- **Sampling:**
  - Sample once per display frame, using the frame counter from `GetTimeSinceLastVsync` to detect each new frame.
  - Its "seconds since vsync" can be negative (about −7 ms on the owner's PC), so capture times its sleep from when it sees each new frame, not from that value.
  - The headset's **refresh rate can change while SteamVR runs** (the owner's headset showed 72 Hz and later 120 Hz). Capture times its sleep from the rate, so the recorder re-reads it twice a second.
  - On the owner's wireless headset the frame counter goes up once per **VRChat frame**, not once per display refresh: about 38 times a second while VRChat ran at 38 fps on a 120 Hz display. So a recording holds one sample per VRChat frame, and its size depends on VRChat's frame rate.
  - The frame counter can **jump backwards.** It happened once on the owner's PC: the headset's display or stream reset, and no new frames came for about 2.6 seconds. Capture carries on, but `missedFrames` can't count across a jump. Readers must not assume the counter only goes up; use the frame times.
  - Record **unpredicted** poses (prediction time 0) with timestamps.
  - VRChat uses predicted poses: on the owner's wireless headset its head is about 40 ms ahead of the app's unpredicted poses (U7, `docs/parity-report.md`). The parity check measures this and allows for it.
- **Per device, per frame:**
  - position;
  - rotation (as a quaternion);
  - velocity;
  - angular velocity;
  - tracking result;
  - a pose-valid flag.
- **Velocity:** prefer the driver's velocity. If a driver reports zero, fall back to filtered differences between positions.
- **Device info:**
  - device class (headset / controller / tracker);
  - model;
  - tracking system (e.g. `lighthouse`, `slimevr`);
  - controller role;
  - the SteamVR tracker role, as a hint only. VRChat assigns trackers by position, not by SteamVR role (§8).
- **Lost tracking:**
  - Flag frames with an invalid pose.
  - For parity comparisons, mirror VRChat's "Freeze Tracking on Disconnect" (hold the last pose).
  - Exclude flagged frames from metrics.
- **Converting to Unity/VRChat coordinates** (for parity only): OpenVR is right-handed with −Z forward. Convert positions as (x, y, −z) and rotations as (−x, −y, z, w).

### 7.2 VRChat OSC (read-only in v1)

- **Users must turn OSC on** in VRChat (Action Menu → Options → OSC). If no OSC data arrives, onboarding explains how.
- **Receiving:** use OSCQuery discovery (the `VRChat.OSCQuery` package, MIT licence) so the app works alongside other OSC apps.
  - Whether VRChat sends to several OSCQuery apps at once is [VERIFY] (U6).
  - OSC messages are read with `LucHeart.CoreOSC` (D26).
- **Read:**
  - `/avatar/change`;
  - `/avatar/eyeheight`;
  - `/avatar/parameters/TrackingType`, `Seated`, `InStation`, `AFK`, `VRMode`.
- **OSC only sends values when they change,** so read starting values through OSCQuery.
- **Nothing is sent to VRChat in v1.**
- **How the app does it** (code in `VRCBoxerCoach/VRChat/VRChatOsc.cs` and `VRCBoxerCoach.Core/VRChat/VRChatOscState.cs`):
  - OSC and the OSCQuery web server listen on `127.0.0.1` only, on free ports picked at start.
  - The app lists `/avatar/change` before it advertises itself. VRChat sends every `/avatar` message to apps that list an `/avatar` address. VRChat shows a notice in VR when it starts sending to the app.
  - Starting values come from VRChat's own OSCQuery service: the one whose name starts with `VRChat-Client-`. The app looks when VRChat starts, then every 10 seconds until it has values.
  - Values read through OSCQuery arrive as long and double, but over OSC as int and float. Both are written the same way, so the same value never looks like a change.
  - Advertising uses mDNS on the local network, so **Windows Firewall may ask once**, the first time the app starts. **Either answer works,** because VRChat and the app talk only on the same PC. It was tested with the app blocked. Blocking also keeps other devices on the network from seeing the app.
  - The Status tab shows "Connected", what VRChat is tracking (from `TrackingType` and `VRMode`) and AFK. Values are only used while VRChat is running in VR.

### 7.3 VRChat log file

- **Where:** the newest `%USERPROFILE%\AppData\LocalLow\VRChat\VRChat\output_log_*.txt`.
- **Reading:**
  - Read it while VRChat runs, opened in shared read mode (never lock it).
  - Handle a new file appearing when VRChat restarts.
  - The app checks for new text once a second, on a background thread. A new file means starting over.
- **World detection** (U9, verified):
  - joining: `[Behaviour] Joining wrld_<id>:<instance>`, where `<id>` is a GUID;
  - leaving: `[Behaviour] OnLeftRoom`.
  - Only the first `[Behaviour]` in a line counts, so a player's name can't fake an event.
  - VRChat often closes without writing `OnLeftRoom`, so the log's world is only used while VRChat is running in VR (§7.1).
  - The Status tab shows "Boxing world", "Another world" or "Not in a world". (The boxing world's display name is O2.) In the boxing world it adds the user's ring and corner, and "ring owner" when they own it.
  - The code is in `VRCBoxerCoach.Core/VRChat/` (reader) and `VRCBoxerCoach/VRChat/` (file watcher).
- **Round events:** the boxing world logs each ring's match state by itself (M3, Appendix A). Only players who don't own the ring see its rounds and rests, to the second; its owner sees only the corners getting ready and the end of the match. The app uses them when they're there (D37, §9.3), and saves the user's own ring's lines with the recording (§9.4, D41). Some of what the lines mean is still [VERIFY].
- **Punch counts:** at the end of each match (by result or by reset), the boxing world logs how many of the user's own punches landed in each category (Appendix A). The app reads only `[SpawnPositionSaver] <category>: <n>` lines whose category is one of the 10 known names, and keeps only the number (D38).
  - The world logs a set whenever **any** ring's match ends. So the app keeps only the set logged when the user's own match ends: by result, or by a reset while it was still running. Other rings' sets, and the second set at the reset after a result, are all zeros ([VERIFY] U14).
  - The 10 lines of a set can straddle a second, so they're grouped by order, not by time.
  - Some fields hold names with spaces (`ringRoot=ring 3 (4)`), so the app skips every field it doesn't read. Each field it reads must appear exactly once, as a whole number or `True`/`False`, so text in another field can't fake it. The code is in `VRCBoxerCoach.Core/VRChat/BoxingWorldReader.cs`.
- **Privacy:** the log contains other players' names.
  - Pull out only the specific facts needed (world ID, round events, punch counts).
  - Never store, display or send raw log lines.
  - The one exception is the parity world's own lines, which parity sessions save (D32). Only lines that are exactly VRChat's time and level, the `[BFPARITY]` marker and numbers are copied, so a name can't get in.

### 7.4 Parity world (M2)

- **What:** a VRChat world for the owner only. It's uploaded privately (not published) and joined from Steam like any other world (D34). The SDK's **Build & Test** is an alternative. The script and setup notes are in `tools/parity-world/`.
- **When it reads:** an UdonSharp script runs every frame in `PostLateUpdate`. VRChat runs that after it has posed the avatar, so the bones aren't a frame behind (D29). (`LateUpdate` has a reported bug with bone positions.)
- **What it reads for the local player:**
  - `GetTrackingData` for `Origin` (the centre of the play area in the world), head, left hand and right hand. `Origin` lets the check follow thumbstick movement and turning (D29);
  - `GetBonePosition` / `GetBoneRotation` for hips, spine, chest, upper chest, neck, head, shoulders, upper arms, lower arms, hands, upper legs, lower legs and feet. The shoulders, neck and upper chest were added in v2 (D35), because VRChat estimates them and the report covers every estimated joint.
- **Logging:**
  - It writes one compact `Debug.Log` line per frame: `[BFPARITY] v2 …`. The format is in `tools/parity-world/README.md`.
  - The lines appear without any launch option (U5, verified).
- **The parity session:** one scripted VR session, in `tools/parity-world/README.md` (D35). It covers the parity checks, the scale setups for U4, labelled technique examples (§15), shadowboxing rounds and the M3 round test. A hands-up marker separates the steps, and each part is its own recording.
- **Parity check (in the app):** it runs by itself, in the background at low priority, after a recording that contains parity lines (D31). There's no button, setting or screen for it; the Status tab's recording line says when the report is saved. The code is in `VRCBoxerCoach.Core/Parity/`.
  1. While recording, the log watcher copies the parity lines into the session folder (D32, §7.3).
  2. Line up the clocks. The log's clock has whole seconds only, but every line narrows down when VRChat's frame clock started; on the owner's PC that pins it to about 1 ms.
  3. Find the latency: shift VRChat's frames in time until its head best matches the headset times the scale. Head movement gives a first answer, and positions the final one.
  4. Find the scale. Relative to its play area (`Origin`), VRChat's head is exactly the headset's position times *s*, with no extra offset or turn, to about 1 mm (U4). The recording is split into **setups** at every avatar change and calibration (OSC events) and every change of *s* of 0.5% that lasts 2 seconds, and *s* is measured for each. The seconds around each OSC event, from 2 s before to 3 s after, are left out, because the avatar's hands can be far off the controllers then. VRChat's arm-span mode also lifts the play area, which the check doesn't model (D36); it shows as a large head error.
- **The parity check reports**, for each setup:
  - the scale factor *s*, the avatar's eye height (OSC) and the eye height VRChat uses for the player: avatar eye height ÷ *s* (U4);
  - the offset from each controller to VRChat's hand tracking point and hand bone (U3);
  - which bone VRChat pinned each tracker to: the one that turns with it (U2);
  - the latency (U7), and the times of the hands-up markers;
  - VRChat's estimated joints aren't checked: the app's body model has only tracked points (D44).
- **Output:** `parity-report.md` in the session folder (D32). `docs/parity-report.md` collects the owner's results, and its numbers drive §8.

---

## 8. Reproducing VRChat's processing (parity model)

- **Tracked points:** VRChat pins the avatar's head, hands, hip, feet, chest, elbows and knees (whichever are tracked) to:
  - the tracker pose,
  - plus a fixed calibration offset,
  - times the scale factor.
  
  All three can be reproduced. Rotations are identical, and positions are exact up to the fixed offset.
- **Estimated joints:** VRChat's body-fitting (IK) fills in spine, shoulders, and any untracked elbows and knees. It also adapts the pose to the avatar's proportions. These can't be reproduced exactly, so per R1 they're labelled "estimated" or not used for coaching.
- **Calibration:**
  - VRChat assigns trackers **by position** at calibration and ignores trackers outside its calibration range.
  - **How the app does it (D40):** after the session, from the recording itself. It finds which tracker is the hip, feet, chest, knees or elbows from where they sit while the user stands: their height under the headset, and left or right of it.
  - A calibration inside the recording (OSC `TrackingType` going 2 → 4, 5 or 6 without an avatar change, U1) starts a new setup, worked out again from the poses just after it.
  - Why not only VRChat's calibration moment: with automatic recording, people usually calibrate when they arrive and box later, so most recordings don't contain it. This way also works with OSC off.
  - **The rules (M4):**
    - Standing means the headset and every tracker slower than 0.15 m/s for 1 s, with the headset at least 90% as high as usual (its 95th percentile in the recording). The middle of the first such second gives the body parts. After a calibration inside the recording, the search starts 5 s before it, because the user stands still in VRChat's calibration pose just before.
    - By height as a share of the headset's: under 20% a foot, under 42% a knee, under 70% the hips and under 92% the chest. A tracker between the knees and the chest more than 20 cm left or right of the headset is an elbow. Left and right are as the headset faces.
    - If two trackers land on one body part, the one nearer the middle of its height band keeps it, and the other is "not worked out".
    - A tracker that isn't worked out isn't in the body model. Without a still moment, none are, and the Status tab says so.
    - The Status tab's **Trackers** line shows the result after each recording, for example "Hips, left foot, right foot." It also shows what changed after a calibration inside the recording.
    - **Checked** on the owner's seven recordings with trackers, at every calibration in them (27 in all): each time they came out as left foot, right foot and hips. In the five recordings with a parity report, that's the bone the parity check found for each tracker.
    - The code is in `VRCBoxerCoach.Core/Body/Calibration.cs`.
  - **Offsets:** the body model uses each tracker's own pose (D44). VRChat's offset from tracker to bone depends on the avatar and changes at each calibration (U2), and the app can't know the avatar's bones. Within a setup the offset is fixed, so rotations, speeds and timing are exact; distances between body parts can be a few centimetres off.
- **Scale:**
  - *s* = the avatar's eye height (`/avatar/eyeheight`) ÷ the player's eye height, and VRChat's head is the headset's position times *s* (U4, verified).
  - The player's eye height depends only on VRChat's Player Height setting: about 0.9525 × Player Height − 21 mm, measured at 160, 180 and 200 cm (`docs/parity-report.md`).
  - The user enters their Player Height in Settings, copied from VRChat. Only Player Height mode is supported, not arm span (D36).
  - Without a Player Height, or without OSC's avatar eye height, there's no *s*, and only real-world values are shown.
  - **How the app does it (M4):** after each recording, *s* is worked out for each stretch with one avatar eye height (one per avatar, plus a few seconds while a new avatar loads). The recording summary on the Status tab shows it, for example "Avatar scale 0.95, then 0.50." Stretches under 10 s are left out there. M5 saves it in `analysis.json` (D41) and uses it.
  - **Player Height setting:** in centimetres, from 100 to 250, empty by default (D42). An impossible value in settings.json is treated as empty.
  - VRChat doesn't tell the app the Player Height, so a change of it during a session isn't seen.
  - **The code** is in `VRCBoxerCoach.Core/Sessions/AvatarScale.cs`.
  - **Checked against the parity check** on the owner's four parity recordings, with Player Height 190 cm (their usual, by the line above): every setup at that height comes out within 0.0002 of the measured *s*, for avatar eye heights from 0.712 to 1.700 m.
- **Speeds and distances:**
  - Show the **real-world** value. Optionally also show the in-world value (real × *s*), which is what an in-world speed meter would display.
  - Body-relative metrics (normalised by the user's height and arm span) don't change with scale.

---

## 9. Sessions, recording and rounds

### 9.1 Starting and stopping recording [DECIDED: automatic + manual override]

- **The app is launched manually [DECIDED].** It doesn't auto-start with Windows or SteamVR.
- **Recording starts automatically when all of these are true:**
  - SteamVR is running;
  - VRChat is running;
  - the user is in the boxing world, or in any world if **Record in any world** is on (D42);
  - boxing activity is detected: a controller goes faster than 3 m/s at least 10 times within 20 s (D39). The app checks the controllers' speed 10 times a second, only while the other conditions hold.
    - The speed is SteamVR's unpredicted controller velocity, the faster of the two controllers. A fast move counts when the speed goes over 3 m/s, so one long fast swing counts once.
- The first ~8 s of boxing aren't recorded while the app makes sure. There's no pre-roll buffer (D39).
- **Recording stops automatically when:**
  - the user leaves the world (moving to another instance counts);
  - VRChat closes;
  - or there's been no boxing activity for **3 minutes**, the idle timeout (D39). It counts from the last moment the activity rule held.
- **Automatic recording** can be turned off in Settings (on by default, D42). Then only the buttons record.
- **Manual override (D43):** Start and Stop buttons in the desktop window always win.
  - A recording started with **Start** stops only with **Stop**, or when SteamVR or the app closes: never by the idle timeout or a world change.
  - After **Stop**, no new recording starts by itself until the user has been idle for the timeout or changed worlds. This holds whichever way the recording started, so Stop never leads straight to a new recording. The idle time counts from the later of the Stop and the last boxing.
  - The same wait follows a recording that stops with an error or fails to start, so a problem such as a full disk doesn't start a new recording every second.
- **The Status tab** says what automatic recording is doing: "Recording by itself", waiting for boxing, waiting after Stop, or off.
- **The code** is in `VRCBoxerCoach.Core/Sessions/`: `BoxingActivity` (the activity rule) and `AutoRecording` (when to start and stop).
- **Checked on the owner's recordings:** in the parity session's Part 3, the rule found all three rounds of boxing, 8–10 s after each began, and none of the rests or the waving.

### 9.2 Session

One continuous recording, containing rounds.

### 9.3 Rounds [DECIDED: activity detection + world rounds]

1. **Activity-based:** always available. The session splits into work and rest periods, using the same activity rule as §9.1 (D39).
   - The hand speed is read from the recording 10 times a second, as the live check reads it.
   - A round runs from the first to the last fast move of a stretch where the rule holds (10 fast moves within 20 s). Pauses shorter than about 10 s stay inside the round.
   - A stretch shorter than 10 s isn't listed as a round.
2. **World round events** (D37): when the VRChat log has them, they take priority.
   - A user who doesn't own their ring gets each match's start, each rest's start and end, and the end of the match (Appendix A). The ring is the one whose lines carry the user's `local` ID.
   - A round runs while the ring's state has the running flag (64) without the rest (256) or result (128) flags. It ends at a rest, a result, the match's end, or when the user leaves their corner or takes another.
   - A world match covers from its first round's start to its last round's end. Movement in that time, rests included, doesn't make rounds of its own. Pieces under 10 s left over next to it are dropped.
   - A ring's owner (`ringOwner` equals `local`) gets only the end of the match, so their rounds come from activity detection, and the match's last round ends at the world's end line. Ownership can change during a visit.
     - The round going on at the end line ends there. A round that stopped up to 10 s before the line (the user stopped punching just before the bell) lasts until it. One that stopped earlier, such as a reset during a rest, is left alone.
   - World edits are optional, and only for an extra benefit. The design must work without them.
3. **When:** after each recording, in the background at low priority. The Status tab lists the rounds with clock times and where each came from ("from the world" or "from your movement"), so the owner can compare them with what they remember. They aren't saved until M5 (`analysis.json`, D41).
4. **The code** is in `VRCBoxerCoach.Core/Sessions/RoundDetection.cs`.
5. **Checked on the owner's logs and recordings** (M4):
   - the non-owner round test (Appendix A) gives 23:34:34–23:35:34 and 23:36:05–23:37:05, as the log's state lines say, plus the second match from 23:38:01 to its reset at 23:38:50;
   - the parity evening's VR match gives two rounds from the world: 22:15:30–22:18:39 and 22:19:00–22:22:29;
   - the parity session's Part 3 (no world lines) gives three rounds from movement, at 0:25–1:01, 1:32–2:22 and 3:00–3:44 into the recording: one for each round of shadowboxing, none in the walking rests, and none in the waving and sitting part. Whether the edges match what the user remembers is for the VR test.

### 9.4 Recording format

- **Layout:** one folder per session.
  - `session.json`: format version, app version, start and end times, devices, world ID, events, the world's punch counts, pinned flag, summary.
  - `poses.bin`: versioned binary frames, compressed.
  - `analysis.json`: the results, including calibration, scale and rounds (D41). Can be regenerated when rules change. Written from M5 on.
  - `parity-log.txt` and `parity-report.md`: only for recordings in the parity world (§7.4, D32).
- **Readers must accept older format versions.** Recordings must survive app updates and channel switches, including downgrades.
- **Folder name:** the local start time, e.g. `sessions\2026-12-05_20-15-00\`.

**Format v1** (the code is in `VRCBoxerCoach.Core/Recording/`):

- **`session.json`** (`formatVersion: 1`). It's saved when recording starts, so a crash still leaves a usable folder, and again when it stops. It holds:
  - `appVersion`, `startedAt`, `endedAt` (`null` if the app closed without stopping). Pose times count from `startedAt`. Before the parity check's version, `startedAt` was taken just before session.json was first saved, so it can be early by however long that took;
  - `devices`: every device seen, with `index`, `kind`, `hand`, `model` and `trackingSystem`;
  - `worldId`: the world the session started in, or the first one joined if it started outside a world;
  - `events`: changes during the session, in time order, each with `timeMicroseconds`, `name` and `value`:
    - `world`: the player joined a world (`value` = its ID) or left one (`value` = `""`). The time is when the app noticed, within about 2 seconds;
    - an OSC address from §7.2, such as `/avatar/parameters/TrackingType`. The time is when the message arrived. `value` is text: `true`/`false`, a number written with a `.` decimal point, or the avatar ID for `/avatar/change`. The values known when recording starts are saved at time 0;
    - the boxing world's lines about the user's own ring (§7.3, D41). Their time is the log's own clock (whole seconds), turned into the recording's time. The values known when recording starts are saved at time 0:
      - `ring`: the user's ring and corner, such as `1 blue`, from `[RingState]` lines; `""` when they leave their corner or the world. The world empties both corners for a moment at each reset, so a reset gives `""` and then the corner again;
      - `ringOwner`: `true` if the user owns that ring;
      - `ringState`: the ring's state number, from `STATE RECEIVED` lines. Only users who don't own the ring get them (D37);
      - `matchEnd`: `result` or `reset`, when the user's match ends;
  - `worldPunches`: the world's punch counts for each of the user's matches that ended during the recording (D38, D41). Each has `timeMicroseconds` and `counts`, by the world's 10 category names (Appendix A), for example `{ "HeadHit": 2, "Guard": 36, … }`;
  - `capture`: `frames`, `missedFrames`, `droppedFrames` and `allocatedBytes` (counted from the second frame; should be 0, R2);
  - `performance` (§14), saved when recording stops (`null` before that):
    - `captureMicroseconds`: `median`, `p99` and `max` time the capture loop spent on one frame;
    - `appCpuPercent`: the app's CPU use while recording, where 100 means every core busy (Task Manager's scale);
    - `displayHz`: the headset's refresh rate when recording started;
    - `vrFrames`: `presented`, `dropped` and `reprojected` frames of the VR game, from SteamVR. `null` if the game restarted during the recording. On a wireless headset `dropped` and `reprojected` stay near 0, because the headset smooths late frames itself, so `presented` divided by the recording's length (VRChat's frame rate) is the useful number.

  The pinned flag and the summary are added by the milestones that create them. Calibration, scale and rounds are worked out after the session, and saved in `analysis.json` from M5 (D41). Readers treat a missing field as empty. New fields don't change `formatVersion`: older versions ignore them, so recordings still open after a downgrade.
- **`poses.bin`** is little-endian:
  - **Header:** `VRCBPOSE` (8 bytes), then the format version (int32, `1`).
  - **Blocks:** about 2 seconds of frames each, compressed with Brotli. Each block has:
    - frame count, uncompressed length and compressed length (3 × int32);
    - then the compressed bytes.
  - A crash loses at most the last block. Readers stop at the first incomplete block.
  - **Frame** (inside a block):
    - time since the start in microseconds (int64);
    - SteamVR's display frame counter (uint64; it can jump backwards, §7.1);
    - seconds since that frame's vsync (float32);
    - a device mask, where bit *n* = device *n* (uint64).
  - **Device**, for each set bit, in device order:
    - position (3 × float32, metres);
    - rotation quaternion x, y, z, w (4 × float32);
    - velocity (3 × float32);
    - angular velocity (3 × float32);
    - SteamVR's tracking result (int16);
    - flags (byte: 1 = pose valid, 2 = connected).
  - Everything is in SteamVR's standing space, unpredicted (§7.1).

### 9.5 Storage [DECIDED]

- **Location:** `%LocalAppData%\VRCBoxerCoach.Data\`.
  - This is outside Velopack's install folder (`%LocalAppData%\VRCBoxerCoach\`), so updates never touch it.
  - Whether uninstall leaves it alone is [VERIFY] (U11).
- **Size cap:** **5 GB by default**, changeable in Settings. Settings shows how much space is used.
- **Clean-up:** after each session and at startup, delete the oldest **unpinned** sessions until under the cap.
- **Pinned sessions are never deleted automatically.** If pinned sessions alone exceed the cap, show a warning and delete nothing.
- **Size estimate:** roughly 260 MB per hour before compression (11 devices × ~52 bytes × 120 Hz). **Measured in M1 (U10):** about 100 MB per hour with 6 devices at 90 Hz, after compression.
- **Until M6** there's no clean-up. The Status tab's **Open recordings folder** button is the way to delete old test recordings.

---

## 10. Analysis and coaching

### 10.1 Pipeline (runs after each session, and can be re-run)

1. Load.
2. Clean (lost tracking, glitches).
3. Build the body frame: origin at the pelvis or under the headset, facing forward, up = vertical.
   - **Built in M4** (`VRCBoxerCoach.Core/Body/BodyModel.cs`, D44): the origin is the hips tracker, or the floor under the headset without one, and up is vertical.
   - The facing comes from the hips tracker turned to line up with the headset: the average difference between them while the user stands still (a single moment is off whenever the head looks aside). Without a hips tracker, it's the headset's facing.
   - The points are the headset, the controllers, and each tracker with its body part. Positions are real-world: the avatar's scale isn't applied.
   - **Known limit:** standing still in a boxing stance turns the hips away from the head, so the facing can be 10–30° off. In the owner's recordings the offset came out between 26° and 43° in most setups, but 46° and 66° in two. M5 may refine it, for example from the feet.
4. Apply calibration and scale (§8).
5. Detect stance (orthodox or southpaw; the user can override).
6. Split into rounds and active periods.
7. Detect events (punches, movements).
8. Compute metrics.
9. Evaluate rules.
10. Produce feedback items.

### 10.2 Metric catalogue (v1)

Parity column: **E** = exact; **E×s** = exact, with a scaled in-world value available; **Est** = estimated (labelled).

| ID | Metric | Needs | Parity |
|---|---|---|---|
| P1 | Punch count and type: jab, cross, lead/rear hook, lead/rear uppercut; head or body target | Headset + controllers | E |
| P2 | Peak hand speed | Controllers | E×s |
| P3 | Time to peak and extension (fraction of arm length) | Controllers | E |
| P4 | Retraction time | Controllers | E |
| P5 | Return to guard after a punch | Headset + controllers | E |
| P6 | Non-punching hand stays at guard | Headset + controllers | E |
| G1 | Guard height between punches (hands relative to chin) | Headset + controllers | E |
| G2 | Guard-drop events | Headset + controllers | E |
| H1 | Chin and head position (tilt, forward lean) | Headset | E |
| H2 | Head off the centre line while punching | Headset (+ hip) | E |
| M1 | Slip: side head movement and return, with timing | Headset | E |
| M2 | Roll / bob-and-weave: dip with a side-to-side path | Headset | E |
| M3 | Step back and footwork steps | Headset/hip (approximate); feet (steps) | E (Est without feet) |
| M4 | Pivots: foot and hip rotation | Hip + feet | E |
| M5 | Stance kept after movement | Feet | E |
| L1 | Stance width and angle | Feet | E |
| L2 | Rear-foot pivot on cross and hook | Feet | E |
| L3 | Hip rotation, and hip turning before the hand (kinetic chain timing) | Hip (+ controllers) | E |
| L4 | Weight shift (pelvis over the feet) | Hip + feet | E |
| E1 | Elbow flare on straight punches | Elbow trackers | E |
| E2 | Telegraphing (hand or elbow pulls back first) | Controllers (+ elbows) | E |

Shoulder roll and spine lean are estimated by VRChat's body-fitting unless a chest tracker is present. Don't coach on them in v1 unless the owner agrees.

### 10.3 Coaching rules [DECIDED approach]

- **Defaults come from real boxing form and technique.** Each one is turned into a measurable rule. Users can adjust thresholds in Settings (advanced section, with "reset to defaults").
- **Rules file:** `src/VRCBoxerCoach.Core/Rules/default-rules.json`. Each rule has:
  - `id`;
  - `metric`(s);
  - `technique` — the boxing principle in plain English;
  - `condition` and `thresholds`;
  - `severity`;
  - `feedback` — the text shown to the user;
  - `basis` — why this is correct technique;
  - `confidence` — caveats, e.g. motion-sensor trackers.
- **The owner reviews the whole default rule set** before it ships to testers (O10).
- **Feedback output:**
  - session summary;
  - per-round summary;
  - flagged moments with timestamps;
  - the top 3 things to work on.

---

## 11. Desktop UI (v1)

| Screen | Contents |
|---|---|
| Status (home) | Shows the state of SteamVR, VRChat, OSC and the current world, plus recording state and Start/Stop buttons, and the last recording's rounds (§9.3). A clear message when something's missing (e.g. "Turn on OSC in VRChat"). |
| Sessions | List with date, duration, rounds, size and a pin toggle. |
| Session review | Summary, rounds, charts, a timeline of flagged moments, a per-punch table, the boxing world's punch counts for each match (D38), and the top 3 focus areas. |
| Settings | Update channel; units (metric by default, imperial option); VRChat Player Height; stance; record in any world; automatic recording on/off (D42); storage cap; debug-data opt-in; rule thresholds (advanced). |
| First run | Welcome, how to turn on OSC, debug-data consent (§13), channel choice. |

- **Charts:** use a GPL-compatible charting library (O5).
- **UX:**
  - plain language;
  - every hidden metric says why it's hidden;
  - no dialogs during recording (R6).

---

## 12. Updates and releases [DECIDED]

The full detail is in `docs/RELEASING.md`. This is a summary.

- **Distribution:** Velopack, with updates hosted on GitHub Releases from the public repo. Free, no certificate.
- **Branches:** `main` = stable (`v1.4.0`, channel `stable`); `beta` = pre-releases (`v1.5.0-beta.3`, channel `beta`).
- **Versioning:** semantic-release reads Conventional Commit messages and sets the version.
- **Pipeline:** `.github/workflows/ci.yml` runs the tests, makes the release, builds from the release tag, and attaches the Velopack files to the release. After a stable release, `beta` is moved up to it.
- **In the app:**
  - Main/Beta selector in Settings. On first run it defaults to the channel of the installer the user ran.
  - Beta users also receive newer stable releases.
  - Switching Beta → Main offers two choices: "Switch now" (installs the older stable version) or "Wait until Main catches up".
- **Timing:** updates download in the background and install at the next app start (R6).
  - The app checks when it starts and every 4 hours. A **Check now** button on the Status tab checks straight away (D28).
  - When an update is ready, the Status tab shows a **Restart now** button that installs it straight away (D25).
  - From M1 on, the button is hidden while recording, so a restart can never cut a session short. **Switch now** and **Check now** are disabled too.
  - While recording, update checks are skipped and a download in progress is paused. The check runs again when recording stops.
- **`PACK_ID` never changes** after the first release, because it's the install folder name.
- **Unsigned:** Windows SmartScreen warns on first install ("More info → Run anyway"). Later updates are downloaded by the app itself.

---

## 13. Opt-in debug data [DECIDED]

### Backend

- The owner's self-hosted **GlitchTip** (Sentry-compatible), run with Docker Compose from a **separate repo** on the owner's server, over public HTTPS.
- This repo only needs the endpoint (DSN), stored in app config. A public DSN is acceptable.

### Client

- Use the Sentry .NET SDK (MIT licence).
- `SendDefaultPii = false`.
- Remove usernames from file paths in stack traces.
- Don't attach logs or recordings.

### Consent [DECIDED]

- A first-launch screen, with **"Send debug data" as the highlighted (default) button**.
- The user must actively click a choice. Nothing is sent until they do.
- Changeable any time in Settings.
- The screen lists exactly what's sent.

### Allow-list (only these fields; adding one needs owner approval and a `PRIVACY.md` update)

- App version, channel, and a random install ID (resettable).
- OS version and build; CPU model, cores and threads; total RAM; GPU model and driver version.
- SteamVR version; headset model and refresh rate; controller model.
- Tracker count, tracking system, and the role assigned to each tracker (e.g. hip, left foot, left elbow).
- Crashes: exception and stack trace, with paths cleaned.
- Stutters:
  - capture loop missed frames or ran over budget;
  - UI frozen for more than 250 ms;
  - long garbage-collection pauses.
- Per-session performance summary:
  - app CPU %;
  - capture timing percentiles;
  - VR frame timing (dropped and reprojected frame percentiles; possible, U8 verified).

### Never sent

- VRChat usernames or user, avatar, world or instance IDs.
- Log lines.
- Poses or recordings.
- File paths containing usernames.
- IP addresses must not be stored (configure GlitchTip to scrub them; that's the owner's server setup).

### Privacy notice

`PRIVACY.md` in the repo describes all of the above in plain English. It's written in M6.

---

## 14. Performance [DECIDED budget — D27]

- **Context:** VRChat is CPU-bound. On the owner's PC it used about 3 cores while boxing (M1).
- **M1 measures, on the owner's PC:**
  - VRChat's CPU use;
  - VRCBoxerCoach's CPU use while recording;
  - capture-loop timing (median and 99th percentile);
  - missed frames;
  - SteamVR frame timing with and without VRCBoxerCoach running (an A/B comparison).
- **How:**
  - each recording saves its own numbers in `session.json` (`performance`, §9.4): capture timing, the app's CPU use and the VR game's dropped and reprojected frames;
  - the A/B comparison and VRChat's CPU use are measured once, during a test session, with a separate tool on the owner's PC. The app itself never looks at VRChat's process (R5).
- **Results (M1)** (`v1.1.0-beta.7` on the owner's PC: 16 logical cores, a wireless headset at 120 Hz, VRChat in the boxing world). A/B test on 2026-12-05: about 2.6 minutes boxing with the app closed, then about 2.3 minutes recording. Only the steady boxing stretches are compared; short spells where VRChat ran at up to 120 fps (most likely menus, or the owner opening the app) are left out.
  - **VRChat's frame rate:** 38.5 fps without the app, 38.9 fps while recording. VRChat's CPU time per frame: 24.9 ms and 24.3 ms. No measurable difference.
  - **VRChat's CPU use:** about 3.3 cores without the app and 3.1 while recording. The whole PC: 45.5% and 44.7%.
  - **VRCBoxerCoach while recording:** 0.54% of the PC (about 0.09 of one core). Capture took 36 µs per frame (median), 66 µs at the 99th percentile and 258 µs at most. No missed frames, no dropped frames, 0 bytes allocated.
  - VRChat is the limit, not the app: it needed about 25 ms of CPU per frame, so it ran at about 40 fps on a 120 Hz headset.
  - SteamVR counted 0 reprojected and 1 dropped frame in total, even at 38 fps: the wireless headset smooths late frames itself. Frame rate is the useful measure on this headset.
- **Budget (D27), while recording:**
  - the app uses at most **1% of the whole PC** on average;
  - capture takes at most **0.5 ms per frame** at the 99th percentile;
  - **no missed frames** caused by the app;
  - **no measurable drop** in VRChat's frame rate;
  - the capture thread stays at **normal priority**.
- **Guidelines:**
  - no GPU work beyond the normal WPF window;
  - no memory allocation in the capture loop;
  - disk writes buffered on the writer thread;
  - UI throttled while recording;
  - analysis only after the session, at below-normal priority;
  - near-zero CPU when SteamVR isn't running.

---

## 15. Testing and verification

- **Unit tests (Core):**
  - synthetic poses for each metric and rule;
  - recording-format round trips, including reading older versions.
- **Recorded test files:**
  - Short real sessions recorded by the owner, stored in `tests/fixtures/`, each under 5 MB. Avatar and world IDs in them are replaced with placeholders (D45).
  - The first two (M4) are clips of the parity session's Part 3: shadowboxing, and everyday movement that isn't boxing (`tests/fixtures/README.md`). Tests check the rounds, the live boxing check, the trackers' body parts and the body frame on them.
  - Saved expected outputs ("golden" files) catch regressions.
  - Record clear examples of each technique: good jab, dropped guard, slip, pivot, and so on. The parity session (§7.4) records the first set, each done well and then with a common mistake.
- **Parity:** the M2 report. Re-run it whenever calibration or scale code changes.
- **Manual VR testing:** automated tests can't cover VR. Every PR that changes behaviour includes a step-by-step VR test checklist for the owner.
- **CI:** build and tests on `windows-latest` (`ci.yml`).

---

## 16. Tech stack and dependencies [DECIDED]

- **Stack:** C# / .NET 10, WPF, Windows 11 x64.
- **Licence:** GPL-3.0. Every dependency must have a GPL-3.0-compatible licence (MIT, BSD, Apache-2.0, LGPL, GPL).
- **Approved:**
  - Velopack (MIT);
  - OpenVR bindings (BSD-3);
  - VRChat.OSCQuery (MIT), with the packages it needs: MeaMod.DNS, Newtonsoft.Json and Microsoft.Extensions.Logging.Abstractions (all MIT);
  - LucHeart.CoreOSC (MIT) for OSC messages (D26);
  - Sentry .NET SDK (MIT);
  - xUnit.
- **Need the owner's approval:**
  - charting library (O5);
  - anything else.
- **Secrets:** none in the repo. CI uses only the built-in `GITHUB_TOKEN`.

---

## 17. Milestones

Each milestone is one or more PRs into `beta`. A milestone is done when its "Done when" is met and the owner has tested it.

### M0 — Foundation and update pipeline

- **Goal:** testers install once, early, and get every update after that.
- **Work:**
  - toolchain check;
  - create the repo and settings (RELEASING.md "One-time setup");
  - solution layout (§6), in `VRCBoxerCoach.slnx` (D22);
  - the starter update files compile;
  - a minimal Status window;
  - a minimal Settings screen with only the update channel (D21);
  - `ci.yml` green.
- **Done when:**
  - `v1.0.0-beta.1` installs from its Setup.exe;
  - a following beta installs automatically on the next start;
  - the first stable release, `v1.0.0`, is made from the M0 app (D20);
  - the channel switch works in both directions.
- **Done** on 2026-12-05. The owner tested every point above.

### M1 — Capture and measurement

- **Work:**
  - pose capture (§7.1) with a device list in the UI;
  - recorder and format v1 (§9.4);
  - OSC state (§7.2);
  - log watcher with world detection (§7.3);
  - manual Start/Stop;
  - performance measurement (§14).
- **Resolves:** U6, U8, U9, U10 and U13; proposes O3. (U7 needs the parity world, so it's resolved in M2.)
- **Done when:** the owner records a real session in the boxing world, the app shows the devices and world correctly, and the performance numbers are reported.
- **Done** on 2026-12-05. The owner recorded boxing sessions with `v1.1.0-beta.5` to `beta.7`, and the A/B test gave the performance numbers (§14).

### M2 — Parity world and report

- **Work:**
  - UdonSharp script and setup notes (§7.4);
  - the app's parity-check mode;
  - `docs/parity-report.md`.
- **Resolves:** U1–U5.
- **Done when:** the report gives *s*, hand offsets, tracker assignment and latency for the owner's setup, and the owner accepts it.

### M3 — World round-event investigation (can run alongside M1/M2)

- Follow Appendix A.
- **Resolves:** O8.
- **Done** on 2026-12-09. Two round tests (Appendix A), and the owner chose to use the world's round events when the log has them (D37).

### M4 — Body model, calibration, sessions and rounds

- **Work:**
  - calibration and scale from §8 using the M2 results;
  - automatic recording (§9.1);
  - round detection (§9.3), using the world's round events when the log has them (D37);
  - saving the world's punch counts for each match with the session (D38). This adds to the recording format (§9.4), so the layout goes to the owner first.
- **Plan** (approved 2026-12-09, D39–D45), one PR at a time:
  1. these decisions in this document;
  2. save the world's ring lines and punch counts (§9.4);
  3. automatic recording (§9.1), with the Automatic recording and Record in any world settings;
  4. rounds after each recording (§9.3), listed on the Status tab with clock times;
  5. the Player Height setting and the scale (§8);
  6. calibration and the body model (§8, D40, D44);
  7. the Status update, after the owner's VR test.
- **Done when:** recordings start and stop correctly in the boxing world, and the round boundaries match what the owner remembers.

### M5 — Metrics, rules and review UI

- **Work:**
  - the metrics in §10.2;
  - `default-rules.json` with technique basis;
  - the Sessions and Session review screens, including the world's punch counts (D38, O12).
- **Owner:** reviews the rule set (O10).
- **Done when:** a session review shows correct, understandable feedback for recorded examples of each technique.

### M6 — Storage, debug data and privacy

- **Work:**
  - size cap, pinning and clean-up (§9.5);
  - Sentry/GlitchTip integration and the consent screen (§13);
  - `PRIVACY.md`.
- **Done when:** clean-up behaves correctly at the cap, and a test event reaches GlitchTip containing only allow-listed fields.

### M7 — Tester beta hardening

- **Work:**
  - onboarding polish;
  - error messages;
  - a performance A/B against the budget;
  - a tester install guide.
- **Then:** promote to `main`.

### After v1 [LATER], in suggested order

1. VR overlay.
2. Live cues, with form feedback in the VR overlay: a 3D view or text tips (D46).
3. 3D replay.
4. Sync with recording software, starting with OBS through Spout (D46).
5. Mode 2 (idea only).

---

## 18. Facts to verify [VERIFY]

| ID | Claim to check | How | When |
|---|---|---|---|
| U1 | OSC `TrackingType` changes to its full-body value when the user calibrates (record its values) | Watch OSC while calibrating in VRChat | M2 — **verified**, see below |
| U2 | VRChat assigns trackers to body parts by position at calibration, within its calibration range | Parity world | M2 — **verified** for the owner's trackers, see below |
| U3 | Offset from each controller model to VRChat's hand bone | Parity world | M2 — **measured**, see below |
| U4 | Scale formula in height mode and arm-span mode | Parity world | M2 — **verified** for height mode, see below |
| U5 | Udon `Debug.Log` reaches `output_log` without `--enable-udon-debug-logging` | Join the uploaded parity world from Steam without the flag, and look for its lines in the log (`tools/parity-world/README.md`) | M2 — **verified**, see below |
| U6 | VRChat sends OSC output to several OSCQuery apps at once | Run VRCBoxerCoach alongside another OSC app | M1 — **verified**, see below |
| U7 | Whether VRChat uses predicted or unpredicted poses (timing offset) | Parity world, timing alignment | M2 — **verified**, see below |
| U8 | A background SteamVR app can read compositor frame timing | Prototype | M1 — **verified**, see below |
| U9 | The exact log line format for world joins | Read a real log | M1 — **verified**, see below |
| U10 | Real recording size per hour | Measure | M1 — **measured**, see below |
| U11 | Velopack uninstall leaves `%LocalAppData%\VRCBoxerCoach.Data\` intact | Test uninstall | M6 |
| U12 | Release pipeline first run: `vpk download` with no previous release, `--merge` onto semantic-release's release, Setup.exe file names, Velopack's GitHub source finds the latest stable after many betas | First beta and stable releases | M0 — **verified**, see below |
| U13 | SteamVR names VRChat `steam.app.438100` when it's the app in the headset | Steam's VR app list, then the Status tab with VRChat running | M1 — **verified**, see below |
| U14 | The punch-count set logged at the end of the user's match holds all their punches in it, even if another ring's match ends meanwhile (every ring's end logs a set, §7.3) | Box a match while another ring's match ends | M4 |
| U15 | The activity rule (a controller faster than 3 m/s at least 10 times within 20 s, D39) tells boxing from other movement | The M4 VR test, and the owner's recordings | M4 |

### Results

**U5 — verified in M2** (2026-12-06, the owner's PC; only the parity lines and line counts were looked at):

- VRChat's launch options in Steam were empty. The owner joined the uploaded parity world in desktop mode.
- The log got one `[BFPARITY]` line per frame: about 10,000 lines over 168 seconds at 60 frames a second, with no gaps.
- So Udon's `Debug.Log` reaches `output_log` without `--enable-udon-debug-logging`. Logging doesn't depend on VR mode; the VR session confirms it.

**U9 — verified in M1** (the owner's last 3 VRChat logs, checked on their PC; only line shapes and counts were looked at, never names or IDs):

- Joining a world: `<date> <time> Debug - [Behaviour] Joining wrld_<id>:<instance>`. All 11 joins matched, with `<id>` a GUID.
- Leaving a world: `[Behaviour] OnLeftRoom`, with nothing after it.
- `Destination set: wrld_…` lines come just before each join; they aren't needed.

**U6 — verified in M1** (`v1.1.0-beta.6`, the owner's VR test): the owner ran a second OSC app at the same time. Both worked, and the app's recording got VRChat's values throughout. It wasn't checked whether the other app found VRChat through OSCQuery or VRChat's fixed port 9001. Either way they run side by side, which is what §7.2 needs.

**U10 — measured in M1** (`v1.1.0-beta.5` and `beta.6`, 6 devices, the owner's boxing sessions; only sizes and frame times were read):

- About 317 bytes per frame after compression. Brotli saves only about 12%, because pose numbers change every frame.
- That's about **100 MB per hour at 90 frames a second**, 140 MB at 120 and 165 MB at 144. The real sessions ran at 68–76 frames a second, so they came to 77–87 MB per hour.
- 11 devices at 120 Hz would be about 240 MB per hour. That's close to the 260 MB estimate in §9.5, because compression saves so little.

**M2 parity session** (the owner's PC, 2026-12-08, `v1.1.1-beta.1` and `v1.2.0-beta.1`). The details and numbers are in `docs/parity-report.md`.

- **U1 — verified:** every calibration sent `TrackingType` 2 and then 6 (full body) within 0.1 s, and so did every avatar load, along with `/avatar/change`. With the hip tracker off it was 5, and with a foot tracker off 4; it went back to 6 by itself.
- **U2 — verified for the owner's trackers:** in every setup each tracker turned with exactly one bone (left foot, right foot or hips). The tracker-to-bone offsets change at each calibration, by up to 7 cm at the same scale. Assignment by position wasn't tested.
- **U3 — measured:** VRChat's hand tracking point is 0, −15, −100 mm from the owner's controllers, turned 90°, in every setup. The hand bone is placed by IK and moves by a few centimetres.
- **U4 — verified for Player Height mode:** *s* = avatar eye height ÷ the player's eye height, which is about 0.9525 × Player Height − 21 mm (§8). Arm-span mode scales the play area differently and lifts it; it isn't modelled (D36).
- **U7 — verified:** VRChat uses predicted poses. In the one recording with an exact `startedAt` (`v1.2.0-beta.1`), its head was 41 ms ahead of the app's unpredicted poses. The earlier recordings' `startedAt` was off by up to about 0.1 s (§9.4), so their numbers aren't used.

**U8 — verified in M1** (a prototype on the owner's PC, with SteamVR and VRChat running):

- A background SteamVR app can use the compositor. `GetCumulativeStats` gives running totals for the app in the headset: its process ID and its presented, dropped and reprojected frames. `GetFrameTimings` works too.
- The totals belong to whichever app is in the headset, so a difference between two readings only counts if the process ID is the same. The recorder saves `vrFrames` as `null` otherwise.

**U13 — verified in M1** (`v1.1.0-beta.2`, the owner's VR test): with VRChat in the headset, the Status tab showed "Running in VR"; after quitting VRChat it showed "Not running in VR". Steam's VR app list also names `steam.app.438100` as VRChat.

**U12 — verified in M0** (`v1.0.0-beta.1`, `v1.0.0-beta.2`, `v1.0.0`, `v1.1.0-beta.1`):

- `vpk download` with no previous release works. The first beta was packed without error.
- `--merge` adds Velopack's files to the release semantic-release made. No duplicate releases.
- Installers are named `VRCBoxerCoach-beta-Setup.exe` and `VRCBoxerCoach-stable-Setup.exe`.
- Later releases include a small delta package, so updates don't download the whole app.
- A Main release is marked **Latest**, and CI then fast-forwards `beta` to its tag.
- The owner tested on a real install:
  - a beta installs from its Setup.exe;
  - the next beta installs on the next start;
  - choosing Main while on a newer beta waits for Main;
  - **Switch now** installs Main's older version;
  - choosing Beta again brings the beta back.
- **Known limit:** Velopack reads only the 10 newest GitHub releases. Once 10 betas are published after the last Main release, the app can't see Main from Beta, so **Switch now** isn't offered until Main has a newer release. Nothing breaks; the user just waits. Avoid it by promoting to Main by the 9th beta (RELEASING.md).
- **Stable deltas** (found at `v1.1.0`): `vpk download github` has the same 10-release limit. After 9 betas it couldn't see `v1.0.0`, so `v1.1.0` shipped without a delta package. CI now fetches the previous stable release's package by its tag instead.

---

## 19. Open decisions [OPEN] — ask the owner, don't choose

| ID | Decision | Notes |
|---|---|---|
| O1 | App name and GitHub `OWNER/REPO` | **Resolved:** D19. |
| O2 | Boxing world display name for the UI | The world ID is known. |
| O3 | CPU budget and capture-thread priority | **Resolved:** D27. |
| O4 | OSC library, or a tiny built-in parser | **Resolved:** D26. |
| O5 | Charting library for WPF | Must be GPL-compatible and light. |
| O6 | Idle timeout before automatic recording stops | **Resolved:** D39. |
| O7 | Calibration fallback if the `TrackingType` trigger doesn't work | **Resolved:** D40. |
| O8 | Use of world round events | **Resolved:** D37. |
| O9 | GlitchTip DSN / URL | From the owner's server setup. |
| O10 | Sign-off on the default rule set | Owner reviews before testers get M5. |
| O11 | Support for Quest body tracking | Not selected for v1. |
| O12 | How the world's punch counts are shown (D38) | E.g. per match, a session total, or both; and whether to include the world's lifetime totals, which the log also has. Decide before M5's review screen. |

---

## 20. Decision log

| # | Decision | Why |
|---|---|---|
| D1 | Mode 1 only; Mode 2 is a future idea with no hooks | Keep v1 simple. |
| D2 | Pose parity with VRChat is the core requirement | Feedback must never contradict what VRChat shows. |
| D3 | Read SteamVR directly; VRChat through OSC and its log file only | Same data VRChat uses; VRChat-safe. |
| D4 | C# .NET 10 + WPF | Fast and low-CPU, mature on Windows, well supported by tools, matches the update tooling. |
| D5 | Velopack + GitHub Releases; `main` = stable, `beta` = beta; semantic-release | Free self-updating; simple branch model. |
| D6 | No code signing for now | No spending; revisit later. |
| D7 | GPL-3.0 | Owner's choice. Also keeps free open-source signing (SignPath Foundation) possible. |
| D8 | Feedback after the session only, on the desktop | Simplest first. Live cues and the overlay come later. |
| D9 | Rule defaults from real boxing technique, thresholds configurable | Trustworthy and tunable. |
| D10 | Minimum hardware is headset + controllers; features turn on by tracker | Usable by everyone. |
| D11 | Parity world built before metrics | Prove the data before building on it. |
| D12 | App launched manually; recording automatic with manual override | Owner's choice. |
| D13 | Rounds from activity detection + world events if available; no world edits required | Works in any case. |
| D14 | Recordings local only, 5 GB default cap, pinning, oldest-first clean-up | Owner's choice. |
| D15 | Opt-in debug data to self-hosted GlitchTip, first-launch prompt with "Send" highlighted | Owner's choice; strict allow-list. |
| D16 | Work happens on feature branches with PRs into `beta`; the owner merges (for `beta`, changed by D33) | Nothing ships without the owner. |
| D17 | Units: metric by default, imperial setting | Owner's choice. |
| D18 | Review view: stats + timeline now; 3D replay later | Owner's choice. |
| D19 | Name: VRCBoxerCoach. Repo `Asparii/VRCBoxerCoach`; `PACK_ID` `VRCBoxerCoach` | Owner's choice (O1). `PACK_ID` never changes after the first release. |
| D20 | First stable release (`v1.0.0`) at the end of M0, from the M0 app | Tests the whole update pipeline, including channel switching, before testers rely on it. Version numbers are only labels. |
| D21 | M0 has a minimal Settings screen with only the update channel, saved as `settings.json` in the data folder | Needed to test the channel switch. Other settings arrive with their features. |
| D22 | `.slnx` solution file | Short and readable, the .NET 10 default, and supported by current tools and Dependabot. |
| D23 | Dependabot: one grouped PR a month for NuGet and one for CI actions, into `beta`. Alerts on; automatic security PRs off | Fewer PRs to review. Security PRs target the default branch (`main`), which would skip beta. |
| D24 | Code stays plain and readable; comments are short and simple | Owner's choice: the owner should be able to follow the code. |
| D25 | A **Restart now** button installs a downloaded update straight away. Never automatic, and hidden while recording | Owner's request: no need to wait for the next start. Still never interrupts a session (R6). |
| D26 | OSC messages are read with the `LucHeart.CoreOSC` NuGet package (MIT), not a built-in parser | Owner's choice (O4). MIT, no other dependencies, kept up to date, and already used by VRChat OSC tools. |
| D27 | Budget while recording: at most 1% of the whole PC on average, capture at most 0.5 ms per frame at the 99th percentile, no missed frames, no measurable drop in VRChat's frame rate. The capture thread stays at normal priority | Owner's choice (O3), from the M1 A/B test (§14): the app used 0.54% of the PC and 0.07 ms per frame, missed no frames and didn't slow VRChat. |
| D28 | A **Check now** button checks for updates straight away. Disabled while recording | Owner's request: no need to wait up to 4 hours or restart the app to find a new version. |
| D29 | The parity world reads in `PostLateUpdate`, not `Update`, and also logs the play area's `Origin` | Owner's choice. VRChat's docs say bones are only final after it has posed the avatar. `Origin` lets the check follow thumbstick movement and turning. |
| D30 | The parity world runs with the SDK's **Build & Test**, not uploaded. It's uploaded privately only if Build & Test misbehaves, or to test U5 (changed by D34) | Owner's choice: simpler, and nothing goes on the VRChat account. |
| D31 | The parity check runs by itself after a recording that contains parity lines | Owner's choice: no new button, setting or screen. Normal users never have parity lines. |
| D32 | Parity sessions also save `parity-log.txt` (only the parity lines: numbers, no names) and `parity-report.md` in the session folder | Owner's choice: the check can be re-run later without VRChat's log. |
| D33 | PRs into `beta` are merged, with a merge commit, as soon as CI's `test` check passes and nothing in them waits on a decision. GitHub's auto-merge does the merge, and the `beta` rule requires `test` (RELEASING.md). Merges into `main`, and changes to the release pipeline, still wait for the owner's go-ahead | Owner's choice: betas ship without waiting, and the owner tests them afterwards. Main still needs the owner. |
| D34 | The parity world is uploaded privately (not published) and joined from Steam in an Invite instance. Build & Test stays an alternative | Owner's choice: the same path as a normal VRChat session, and the first visit answers U5. |
| D35 | The parity data is gathered in one scripted VR session (`tools/parity-world/README.md`): parity checks, scale setups (three fixed Player Heights, arm span and a resized avatar), labelled technique examples, shadowboxing rounds and the M3 round test. A hands-up marker comes before each step and each half of a technique drill, and each part is its own recording. The parity world also logs the shoulders, neck and upper chest (format v2) | Owner's choice: gather as much as possible at once instead of repeating VR tests. VRChat estimates the shoulders, so the report needs them. Revised after the first Part 1: fixed Player Heights give known values to fit U4, and a resized avatar matches the boxing world, where the same avatar reported a different eye height. |
| D36 | Only VRChat's Player Height mode is supported. Arm-span mode isn't modelled, and Settings asks only for the Player Height | Owner's choice: the boxing world only allows Player Height mode, and arm-span mode lifts the play area by an amount that isn't understood yet (U4). |
| D37 | World round events are used when the log has them: a user who doesn't own their ring gets rounds and rests from the world's state lines. For the ring's owner, rounds come from activity detection, and the log gives only the end of the match | Owner's choice (O8), after two round tests: the lines are exact to the second, but the world logs them only for players who don't own the ring (Appendix A). |
| D38 | The app shows the boxing world's own punch counts for each match: head and body hits by strength (glancing, normal, hard, critical), blocked punches and punches through the guard. Only those numbers are read from the log | Owner's request: the world already judges each punch, and its counts sit well next to the app's form feedback. The lines have no player names. |
| D39 | Automatic recording counts as boxing when a controller goes faster than 3 m/s at least 10 times within 20 s, and stops after 3 minutes without it (the idle timeout). No pre-roll: the first ~8 s of boxing aren't recorded | Owner's choice (O6). In the parity session's Part 3, boxing gave at least 12 in every 20 s, waving at most 8 and walking rests at most 3; a 10 s window couldn't tell waving from boxing. 3 minutes keeps rests and a quick next match in one recording, and a real break ends it. |
| D40 | Calibration is worked out from the recording itself: each tracker's body part from where it sits while the user stands, and again after each calibration inside the recording | Owner's choice (O7). With automatic recording, people usually calibrate before the recording starts, so most recordings don't contain VRChat's calibration moment. Needs no button, and works with OSC off. |
| D41 | The world's lines about the user's ring are saved as they come: session events `ring`, `ringOwner`, `ringState` and `matchEnd`, and a `worldPunches` list (§9.4). `formatVersion` stays 1. Calibration, scale and rounds are worked out after the session and saved in `analysis.json` from M5, not in session.json | Owner's choice: if more of the world's flags turn out to mean something else, old recordings can be worked out again. Older versions ignore the new fields, so recordings survive a downgrade. |
| D42 | M4 adds three settings: Player Height (cm, empty by default), Automatic recording (on by default) and Record in any world (off by default). A checkbox replaces the boxing worlds list | Owner's choice: simpler than editing a list of world IDs. |
| D43 | Manual override: a recording started with Start stops only with Stop, or when SteamVR or the app closes. After Stop ends an automatic recording, no new one starts until the user has been idle for the timeout or changed worlds | Owner's choice: the buttons always win, and a manual recording (such as a parity session) isn't cut short. |
| D44 | The body model has tracked points only: headset, controllers, and each tracker with its body part, plus the body's position and facing. VRChat's estimated joints aren't modelled, and the parity check doesn't measure them | Owner's choice: no v1 metric needs them (§10.2), and R1 says not to coach on them. |
| D45 | Short clips of the owner's recordings (under 5 MB each) go in `tests/fixtures/`, with avatar and world IDs replaced by placeholders | Owner's choice: CI tests activity and round detection on real movement (§15). |
| D46 | Two more goals after v1 [LATER]: form feedback in the VR overlay (a 3D view of the user's form, or short text tips on what to fix), and syncing the app's form visualisation with a video recording of the fight, starting with OBS through Spout | Owner's request. Both come after v1, so v1 adds no hooks for them (§0). Live feedback means analysing while recording, so both must still meet the performance budget (§14). |

---

## 21. Glossary

| Term | Meaning |
|---|---|
| **FBT** | Full body tracking: trackers on the hip, feet and so on. |
| **SteamVR / OpenVR** | The VR runtime and its API. VRChat gets tracking from it, and so does VRCBoxerCoach. |
| **Pose** | A position plus a rotation (and here, velocities) for one device at one moment. |
| **IK** | Inverse kinematics: VRChat's estimate of joints that aren't tracked (body-fitting). |
| **OSC / OSCQuery** | VRChat's local messaging protocol, and its discovery mechanism. |
| **Udon / UdonSharp** | VRChat's world scripting, and its C# variant. |
| **Parity** | VRCBoxerCoach's pose data matching what VRChat uses. |
| **Channel** | The update stream: `stable` (Main) or `beta`. |
| **Velopack** | The installer and self-update library. |
| **semantic-release** | Tool that picks the version from commit messages and creates the GitHub release. |
| **GlitchTip** | Self-hosted, Sentry-compatible crash and performance collector. |

---

## Appendix A — World round-event investigation (M3)

**Goal:** find out whether VRChat's log records the boxing world's round or match start and stop, without changing the world.

**Owner steps:**

1. In Steam, right-click VRChat → Properties → Launch Options, and add `--enable-udon-debug-logging`.
2. Join the boxing world. A private or friends-only instance keeps the log clean. Note the clock time.
3. Set a short match: 2 rounds of 1 minute, 30 seconds rest. Write down the clock time of:
   - match start;
   - each round start and end;
   - match end;
   - any countdown or bell.
4. Leave the world and close VRChat.
5. Copy the newest `output_log_*.txt` from `%USERPROFILE%\AppData\LocalLow\VRChat\VRChat` into the repo's `local/` folder. It's git-ignored, and must **never** be committed because it contains other players' names.
6. **Repeat steps 2–5 without the launch option** (remove it in Steam). Real users won't add launch options, so this tells us what's visible by default.
7. Have both logs analysed against your noted times (analysis steps below).

**Analysis steps:**

1. Search near the noted times for lines that appear at each event. Look for anything mentioning the world, a timer, round, match, fight or bell.
2. Report candidate lines, in which run (with or without the flag) they appeared, and whether they're reliable enough to use.
3. Never paste other players' names into PRs or issues.

**Outcomes:**

- **Lines found without the flag:** use them (O8). This was the outcome (D37).
- **Only with the flag:** ask the owner whether to tell users to add it.
- **None:** activity detection only. Optionally, the owner can ask the creator for one log line per round event. That's an optional extra (§2).

**First look** (2026-12-08; the owner's five boxing-world visits on 7 and 8 December, the first ones before the launch option was ever used; only tags, field names, numbers and counts were looked at):

- The world's own scripts log tagged `key=value` lines, in every visit. The ones about matches:
  - `[ModeChange] STATE RECEIVED object=ResetBtn ring=<n> owner=<bool> state=<n>`: a ring's state, each time it changes;
  - `[RingState] stage=<name> … ring=<n> … started=<bool> … result=<bool> … redPlayer=<n> bluePlayer=<n> local=<n> …`: the same state at each step, with the players' numeric IDs in that instance. `local` is the user's own, so it shows which ring and corner they're in;
  - `[NpcMatch] … ring=<n> … phase=<n> result=<n>`: matches against the computer;
  - `[RingDown]`: knockdowns and the count;
  - an untagged `t.name: RoundStart,…` line, about 3 s before a match starts. (The round test below shows it comes when a player takes the gloves at a corner, not at the start.)
- `state` looks like a set of flags. This is a guess from timings, not yet checked against known settings:
  - 16 and 32: the corners are ready (which is which: see the round test below); 64: the match is running; 128: it has a result;
  - 256: on for about 20–30 s between stretches of 2–3 minutes, so probably the rest between rounds;
  - the bits above 2048 change between matches, so probably the match settings.
- There are 4 rings, and other players' matches are logged too, so only the ring with the user's `local` ID counts.
- Some of the world's other lines include player names (one about match wins and losses). The app must take only these tags' numeric fields, checked as strictly as the parity lines (D32).
- **Still needed:** one match with known settings. The run with the launch option isn't needed, because the lines appear without it. (Done as the desktop round test below.)

**Desktop round test** (2026-12-08, 23:16–23:21). The owner boxed one match on desktop, in ring 1's blue corner, in USA mode: 2 rounds of 2 minutes with 30 s of rest. They noted the start at 23:16:23, the end of round 1 at 23:18:24 and the end of the match at 23:20:58. They were the first player in the instance, and the log shows them as the ring's owner (`owner=True`).

- **Nothing is logged during the match for the ring's owner.** There's no `STATE RECEIVED` line at all, and no line from the world at the start, at the end of round 1 or at the end of the rest.
  - In the earlier visit, all 250 `STATE RECEIVED` lines were for rings someone else owned (`owner=False`). So only players who don't own a ring get its state changes, as the non-owner test below confirmed.
- **What the owner does see:**
  - each corner getting ready: `[RingState] stage=legacy-ready-applied … side=<red|blue>`, at 23:15:56 and 23:16:12;
  - the end of the match: `[RingState] stage=end-button-visibility … result=True`, at 23:20:55, 3 s before the noted time;
  - the reset, at 23:21:20.
- **Timing:** counting back from 23:20:55 with 2-minute rounds and a 30 s rest puts the start at 23:16:25 and round 1's end at 23:18:25, within 2 s of the notes.
  - The match started 11–13 s after both corners were ready. In the earlier visit a ring started 3 s after, so the start can't be worked out from the ready lines.
- **Other lines, not usable for rounds:**
  - `[RingMovement] stage=match-speed-applied`: the player's movement speed (`run=` 0.7, 0.3 or 0). It changes several times a second, and also after the match.
  - The untagged `OwnerDamage:<n>` lines (one per hit, see the punch counts below) stop at the bell (the last one at 23:18:24) and stay off through the rest. But they're also off for the first and last 30 s of round 2, so they follow the boxing, not the rounds.
  - `t.name: RoundStart,…` comes when a player takes the gloves at a corner (23:15:57 and 23:16:12), so it marks getting ready, not the start.
- **Flags, now that one setting is known:**
  - 1: set when the ring starts up.
  - 8: USA mode. Pressing the mode button (`[ModeChange] SEND SetUSAMode`) changed 2049 to 2057. 2 and 4 are probably the other modes.
  - A `[RingState]` line shows the state from before that line's own change. The end line shows 2169 (running, no result) with `result=True`, and the reset line shows 2297 (with the result). So when the second corner gets ready, its line shows only the first corner's flag: **32 is red ready and 16 is blue ready**. The first look had them the other way round. The non-owner test below confirms it: there each line's `redReady` and `blueReady` match its state.
  - Other players' matches in the earlier visit rested 21 s with mode bit 2 (4 matches), and 31 s with 4 (1 match) and with 8 (2 matches). The owner says USA rests are 30 s and casual ones 15 s. 8 fits USA, but no 15 s rest has been seen yet. [VERIFY]
  - 1024 went with 1-minute rounds (the non-owner test below), and 2048 with 2-minute rounds (this test, and other rings' first rounds of 120 s). 4096, alone or with 8192, went with 3-minute rounds (180–214 s). Some first rounds ran up to 34 s over the set time; why isn't known.
- **What it means:** the world's lines show rounds and rests only to players who don't own the ring. A ring's owner sees when the corners are ready and when the match ends, and nothing in between.
  - By default VRChat gives a world's objects to the first player in an instance, as here. So a user who boxes in their own instance probably gets no round lines, and activity detection (§9.3) has to find those rounds. The app uses the lines when they're there (D37).
- **Next:** one match where the user isn't the ring's owner (the non-owner test below).

**Non-owner round test** (2026-12-08, 23:34–23:37; Part 4 in `tools/parity-world/README.md`). The owner's helper took over ring 1: at 23:34:15 a `[RingState] stage=ownership-transferred` line changed `ringOwner=` from the owner's ID to the helper's. The helper set up a USA-mode match of 2 rounds of 1 minute with 30 s of rest. The owner boxed in the blue corner on desktop, and noted the start at 23:34:35 and the end at 23:37:09.

| Event | `STATE RECEIVED` change | Log time | Noted |
|---|---|---|---|
| Corners ready | +16 (blue), then +32 (red) | 23:34:24, 23:34:25 | |
| Start | +64 | 23:34:34 | 23:34:35 |
| Rest starts | +256 | 23:35:34 (round 1: 60 s) | |
| Rest ends | −256 | 23:36:05 (rest: 31 s) | |
| End of the match | +128 | 23:37:05 (round 2: 60 s) | 23:37:09 |

- **A player who doesn't own the ring gets every round event of their own match, to the second.** Their `[RingState] stage=end-button-visibility` line also comes at the start (`started=True setActive=False`) and at the end (`result=True`).
- **The ring's owner can change during a visit**, as here. Every `[RingState]` line has `ringOwner=<id>` and `local=<id>`, so the app can tell from the log whether round lines will come.
- **Round length bits:** 1024 is 1-minute rounds, 2048 2-minute and 4096 3-minute. 8192 is still unknown.
- A second match started at 23:38:01 with 4096 (3-minute rounds) and was reset at 23:38:50.

**Punch counts** (from the same visit). The world logs the user's own punches, but only as counts at the end of each match (by result or by reset), whether or not the user owns the ring:

- Each category comes as `[SpawnPositionSaver] <category>: <n>` for that match, then the lifetime total as `[INFO] [VBX_TrackerManager.AddTrackerValue] Updated trk_Punches<name> from <old> to <new>`.
- The categories, with the tracker name in brackets:
  - head and body: `HeadKasu` (`HeadFail`, probably a glancing hit), `HeadHit` (`HeadNormal`), `HeadCritical` (`HeadHard`), `HeadCriticalMega` (`HeadCritical`), and the same four for `Body`;
  - `Guard` (`Guarded`): blocked; `GuardCritical` (`GuardPierced`): through the guard.
- Example: in the desktop round test the owner landed 2 normal and 4 hard to the head and 3 normal to the body, and 36 were blocked.
- **Per punch** there's only the untagged `OwnerDamage:<n> ::` line, each followed by a matching `OwnerDamage:switch:<n> ::`, and only in the ring owner's log. The desktop round test had 122, against the owner's 45 counted punches, so they probably cover both boxers. The number (2 to 52) is a code not understood yet.
- `PunchSpeed=10.33333=` is the same in every line, so it's a setting, not a measurement.
- None of these lines has a player name. The app will show the counts for each match (D38); how is O12.
- **Every ring's end logs a set** (found while planning M4, 2026-12-09, in the same visit's log). The world logs a set whenever any ring's match ends, by result or by reset: 12 sets in that visit, 6 of them at the end of the user's own matches (one of those was all zeros too). The others, from other rings' matches and from the reset after a match that already had a result, were all zeros. Once, a set's 10 lines straddled a second. The 7 December afternoon visit had 250 state lines but no count lines at all, so they may not always come. Whether another ring's end during the user's match splits their counts hasn't been seen yet (U14).
