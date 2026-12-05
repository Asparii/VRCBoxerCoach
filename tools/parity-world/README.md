# Parity world

A tiny VRChat world for milestone M2 (DESIGN.md §7.4). While you're in it, `ParityLogger.cs` writes VRChat's view of your body to VRChat's log every frame: where your play area is, your head and hands, and 16 avatar bones. The app's parity check compares those lines with its own SteamVR recording of the same moments.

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

The lines go into the newest `output_log_*.txt` in `%USERPROFILE%\AppData\LocalLow\VRChat\VRChat`.

**Logs contain other players' names.** Never commit or share a whole log. Only the `[BFPARITY]` lines are needed. They hold numbers only.

### The launch option (U5)

VRChat may only write the lines when it's started with `--enable-udon-debug-logging` (DESIGN.md §18, U5).

1. Try first **without** it. In Steam, right-click VRChat → **Properties**, and make sure **Launch Options** doesn't contain it.
2. If the newest log has no `[BFPARITY]` lines after a visit, add `--enable-udon-debug-logging` to the launch options and visit again.

Either way, write down which you used: it answers U5. Remove the option again after the parity tests, because debug logging costs a little performance.

### Build & Test (alternative)

The SDK's **Build and Test** runs the world on your PC without uploading it.

1. Close VRChat.
2. In the **Builder** tab, make sure **Force Non-VR** is **off**.
3. Click **Build and Test**.

It always starts VRChat with `--enable-udon-debug-logging`, so it can't answer U5.

## Line format (v1)

One line per frame:

```text
[BFPARITY] v1 <frame> <ms> <20 poses>
```

- `<frame>` is Unity's frame number (`Time.frameCount`).
- `<ms>` is the time since VRChat started in milliseconds (`Time.realtimeSinceStartup`).
- Each pose is seven whole numbers: `px py pz qx qy qz qw`.
  - The position is in **millimetres** and the rotation is a quaternion **× 10000**.
  - Everything is in the world's Unity coordinates: left-handed, +Y up, +Z forward.
- The 20 poses, in this order:
  1. **Tracking data** (`GetTrackingData`): `Origin` (the centre of your play area in the world), `Head`, `LeftHand`, `RightHand`.
  2. **Bones** (`GetBonePosition` and `GetBoneRotation`): `Hips`, `Spine`, `Chest`, `Head`, `LeftUpperArm`, `RightUpperArm`, `LeftLowerArm`, `RightLowerArm`, `LeftHand`, `RightHand`, `LeftUpperLeg`, `RightUpperLeg`, `LeftLowerLeg`, `RightLowerLeg`, `LeftFoot`, `RightFoot`.
- A bone the avatar doesn't have comes out as `0 0 0 0 0 0 10000`: VRChat returns zero for its position.

A line is about 800 characters, so at 90 frames a second the log grows by about 4 MB a minute while you're in the world.

If the format ever changes, the version goes up (`v2`), and the app keeps reading `v1`.
