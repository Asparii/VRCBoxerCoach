# Parity world

A tiny VRChat world for milestone M2 (DESIGN.md §7.4). While you're in it, `ParityLogger.cs` writes VRChat's view of your body to VRChat's log every frame: where your play area is, your head and hands, and 20 avatar bones. After each recording, the app's parity check compares those lines with its own SteamVR recording of the same moments, and saves `parity-report.md` in the recording's folder (DESIGN.md §7.4).

The world is uploaded privately and joined from Steam like any other world (DESIGN.md D34). The Unity project stays on your PC and is never committed. Only the script and these notes live in the repo.

## One-time setup (about 15 minutes)

You need Unity 2022.3.22f1 and the VRChat Creator Companion (VCC).

1. **Make the project.** In VCC, choose **Create New Project** and pick the **World** template. The world SDK includes UdonSharp (C# for VRChat worlds), so there's nothing else to add.
2. **Open it** in Unity from VCC.
3. **Make the scene.** Open `Assets/Scenes/VRCDefaultWorldScene`. It already has the world settings (`VRCWorld`, where you spawn) and a floor. Choose **File → Save As** and save it as `Assets/Scenes/Parity.unity`.
4. **Add a mirror** for calibrating.
   1. In the Project window, set the search to **In Packages** and search for `VRCMirror`.
   2. Drag the `VRCMirror` prefab into the scene.
   3. Set its position to 0, 1.1, 0.5 and its scale to 2.4, 2.2, 1. That's about 3 m in front of where you spawn.
5. **Add the script.**
   1. In the Project window, right-click the `Assets` folder and choose **Create → U# Script**. Name it exactly `ParityLogger`. Unity makes `ParityLogger.cs` and `ParityLogger.asset`.
   2. In File Explorer, copy this repo's `tools/parity-world/ParityLogger.cs` over the new `Assets/ParityLogger.cs`, and replace it when asked.
   3. Back in Unity, choose **GameObject → Create Empty**, name it `ParityLogger`, then **Add Component** and search for `ParityLogger`.
6. **Check for errors.** Open **Window → General → Console**. There should be no red errors.
7. **Save the scene** with **Ctrl+S**.
8. **Upload it.**
   1. Open **VRChat SDK → Show Control Panel**, sign in, and open the **Builder** tab.
   2. Click **Build and Upload**.
   3. Keep the world private: don't publish it to Community Labs.

When the script in the repo changes, repeat step 5.2, then upload again (step 8).

## Run it in VR

1. Start SteamVR, then start VRChat from Steam.
2. In VRChat, open **Worlds → Mine**, pick the parity world, and create a new **Invite** instance. That way you're alone in it.

No launch options are needed: VRChat writes the lines without `--enable-udon-debug-logging` (DESIGN.md §18, U5).

The lines go into the newest `output_log_*.txt` in `%USERPROFILE%\AppData\LocalLow\VRChat\VRChat`.

**Logs contain other players' names.** Never commit or share a whole log. Only the `[BFPARITY]` lines are needed. They hold numbers only.

### Build & Test (alternative)

The SDK's **Build and Test** runs the world on your PC without uploading it.

1. Close VRChat.
2. In the **Builder** tab, make sure **Force Non-VR** is **off**.
3. Click **Build and Test**.

It starts VRChat with `--enable-udon-debug-logging`. That makes no difference to the lines.

## The parity session

One scripted VR session collects everything M2 needs. It also records labelled technique examples for later milestones, and the M3 round test (DESIGN.md D35). It takes about an hour in VR. The parts are in priority order, so if you stop early, the most important data is already recorded.

**✋ The marker:** both controllers above your head, touching, held still for 3 seconds. Do it every time the list shows ✋. The analysis finds each step, and each half of a technique drill, by its marker. If you skip or repeat something, say so afterwards.

**One recording per part:** click **Start recording** at the start of each part and **Stop recording** at its end. Take breaks between parts. After each **Stop recording** in the parity world, the recording line on the Status tab says **Checking parity…**, then **Parity check saved parity-report.md** a few seconds later.

Don't recentre your view or play area during the session.

### Before you start

1. Start SteamVR, VRCBoxerCoach, then VRChat from Steam. Join the parity world in an **Invite** instance.
   - The app needs the beta with the parity check. If the Status tab says an update is ready, click **Restart now** first.
2. Note your VRChat settings:
   - Player Height, and whether it measures by height or arm span;
   - everything on the Tracking & IK settings page, including **Freeze Tracking on Disconnect**.

   A phone photo of the desktop window while the menu is open is fine.

### Part 1: parity checks (must-have, about 15 minutes)

Click **Start recording**.

1. ✋ **Calibrate** at the mirror. Then:
   - stand straight and relaxed, arms by your sides, for 10 seconds;
   - T-pose for 5 seconds;
   - hold your guard still for 10 seconds.
2. ✋ **Timing:** 5 quick nods, 5 quick head shakes, 5 claps and 10 fast jabs.
3. ✋ **Wrists:** turn each hand slowly through every angle for 20 seconds.
4. ✋ **Upper body:**
   - 3 shrugs;
   - roll your shoulders forward and back;
   - reach across your body with each hand;
   - reach up with one arm at a time;
   - twist your upper body both ways.
5. ✋ **Lower body:**
   - 3 squats;
   - lean forward, back and to each side;
   - lift each knee;
   - one lunge to each side.
6. ✋ **Moving around:** walk around your play area for 20 seconds. Then use the thumbstick to move forward, back and sideways, and try both smooth turn and snap turn.
7. ✋ **Tracker test:** switch the hip tracker off for 5 seconds, then back on. Do the same with one foot tracker. Recalibrate if VRChat needs it.

**Steps 8 to 12: scale.** Each step changes one setting. Do ✋, change the setting, recalibrate, then do **the check**:

- stand straight and relaxed, arms by your sides, for 5 seconds;
- T-pose for 5 seconds;
- 5 slow, full jabs with each hand;
- 3 steps forward and back.

8. Player Height **160 cm**.
9. Player Height **180 cm**.
10. Player Height **200 cm**.
11. Your usual Player Height, **measured by arm span**.
12. Your usual settings, with your avatar made **clearly bigger** with VRChat's avatar scaling. If your menu doesn't offer avatar scaling, switch to another avatar of a clearly different height instead.

If the slider can't land on 160, 180 or 200 exactly, remember what it showed.

13. ✋ **Put everything back:** your usual Player Height, height mode and avatar size. Recalibrate, stand straight and relaxed for 5 seconds, then 5 quick nods.

Click **Stop recording**.

### Part 2: technique examples (about 20 minutes)

Click **Start recording**.

For steps 14 to 24: ✋ then 5 good ones, then ✋ then 5 with the mistake.

14. **Jab.** The mistake: slow to bring it back.
15. **Cross.** The mistake: your back foot doesn't turn.
16. **Lead hook.** The mistake: pulling back before the punch.
17. **Rear hook.** The mistake: pulling back before the punch.
18. **Lead uppercut.** The mistake: dropping the hand first.
19. **Rear uppercut.** The mistake: dropping the hand first.
20. **Jab and cross to the body.** The mistake: bending at the waist instead of the knees.
21. **Slips,** 5 to each side. The mistake: dropping your hands as you slip.
22. **Rolls,** 5 each way. The mistake: bending at the waist instead of the knees.
23. **Footwork:** steps forward, back, left and right, then 5 quick steps back. The mistake: crossing your feet.
24. **Pivots,** 5 each way. The mistake: turning on your heel instead of the ball of your foot.
25. **Guard:**
    - ✋ a good guard, still, for 20 seconds;
    - ✋ a dropped guard for 20 seconds;
    - ✋ 10 punches, letting the other hand drop.
26. **Chin and head:**
    - ✋ 10 punches with your chin tucked;
    - ✋ 10 with your chin up;
    - ✋ 10 with your head leaning off centre.
27. ✋ **Other stance:** 30 seconds of shadowboxing in your other stance, if you're comfortable with it.

Click **Stop recording**.

### Part 3: boxing and everyday movement (about 10 minutes)

Click **Start recording**.

28. ✋ **Shadowboxing:** 3 rounds of 2 minutes, with 1 minute of rest after each. Walk around during the rests.
29. ✋ **Not boxing,** for 1 minute:
    - use the menus;
    - wave;
    - talk with your hands;
    - have a drink;
    - sit down and stand up.
30. ✋ **Finish:** stand still for 10 seconds, then 5 quick nods.

Click **Stop recording**.

### Part 4: round test as a non-owner (M3, about 15 minutes)

This is DESIGN.md Appendix A. Done on 2026-12-08 on desktop, with a helper as the ring's owner (Appendix A, "Non-owner round test"). The desktop round test before it showed that a ring's owner gets no round lines in the log. VRChat gives the rings to the first player in an instance, so this test needs another player who is in the instance before you.

31. Join the boxing world in an instance that another player opened and is still in, such as a friend's. Ask them to set up the match and press the ring's buttons, because pressing them yourself may make the ring yours. The match: 2 rounds of 1 minute, with 30 seconds of rest. Note the mode (casual or USA).
32. **In VR:** click **Start recording**, and do ✋ just before the match starts, so no clock times are needed. **On desktop:** write down the clock time of the start, each round's end and the end of the match.
33. Box the rounds, and rest during the rests.
34. Quit VRChat. If you recorded, click **Stop recording**.

### Afterwards

Do this the same day, because VRChat deletes old logs after a while.

- The parity lines are already saved: each part's recording folder has `parity-log.txt` and `parity-report.md`.
- Copy the boxing-world logs into the repo's git-ignored `local/` folder for M3 (Appendix A).
- Keep the recordings. Don't delete them from the recordings folder.

## Line format (v2)

One line per frame:

```text
[BFPARITY] v2 <frame> <ms> <24 poses>
```

- `<frame>` is Unity's frame number (`Time.frameCount`).
- `<ms>` is the time since VRChat started in milliseconds (`Time.realtimeSinceStartup`).
- Each pose is seven whole numbers: `px py pz qx qy qz qw`.
  - The position is in **millimetres** and the rotation is a quaternion **× 10000**.
  - Everything is in the world's Unity coordinates: left-handed, +Y up, +Z forward.
- The 24 poses, in this order:
  1. **Tracking data** (`GetTrackingData`): `Origin` (the centre of your play area in the world), `Head`, `LeftHand`, `RightHand`.
  2. **Bones** (`GetBonePosition` and `GetBoneRotation`): `Hips`, `Spine`, `Chest`, `UpperChest`, `Neck`, `Head`, `LeftShoulder`, `RightShoulder`, `LeftUpperArm`, `RightUpperArm`, `LeftLowerArm`, `RightLowerArm`, `LeftHand`, `RightHand`, `LeftUpperLeg`, `RightUpperLeg`, `LeftLowerLeg`, `RightLowerLeg`, `LeftFoot`, `RightFoot`.
- A bone the avatar doesn't have comes out as `0 0 0 0 0 0 10000`: VRChat returns zero for its position. Many avatars have no `UpperChest`.

A line is about 900 characters, so at 90 frames a second the log grows by about 5 MB a minute while you're in the world.

`v1` had 20 poses, without the shoulders, neck and upper chest. It was only used to answer U5, so nothing reads it. If the format changes again, the version goes up.
