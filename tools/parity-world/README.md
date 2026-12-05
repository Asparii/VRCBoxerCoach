# Parity world

A tiny VRChat world for milestone M2 (DESIGN.md §7.4). While you're in it, `ParityLogger.cs` writes VRChat's view of your body to VRChat's log every frame: where your play area is, your head and hands, and 16 avatar bones. The app's parity check compares those lines with its own SteamVR recording of the same moments.

The Unity project stays on your PC and is never committed. Only the script and these notes live in the repo.

## One-time setup (about 20 minutes)

You need Unity 2022.3.22f1 and the VRChat Creator Companion (VCC). Both are already installed.

1. **Make the project.** In VCC, choose **Create New Project**, pick the **World** template, and name it `VRCBoxerCoach Parity`. Your usual projects folder is fine. The world SDK includes UdonSharp (C# for VRChat worlds), so there's nothing else to add.
2. **Open it** in Unity from VCC.
3. **Make a new scene.** Choose **File → New Scene → Basic (Built-in) → Create**, then **File → Save As** and name it `Parity`.
4. **Add the world settings.** Choose **GameObject → Create Empty** and name it `World`. Set its position to 0, 0, 0. Then **Add Component → VRC Scene Descriptor**. You spawn where this object is.
5. **Add a floor.** Choose **GameObject → 3D Object → Plane**, at position 0, 0, 0 with scale 3, 1, 3.
6. **Add a mirror** for calibrating.
   1. Choose **GameObject → 3D Object → Quad**.
   2. Set its position to 0, 1, 2 and its scale to 2, 2, 1.
   3. Choose **Add Component → VRC Mirror Reflection**.
   4. If you see the back of the mirror in VR, set its Y rotation to 180.
7. **Add the script.**
   1. In the Project window, right-click the `Assets` folder and choose **Create → U# Script**. Name it exactly `ParityLogger`. Unity makes `ParityLogger.cs` and `ParityLogger.asset`.
   2. In File Explorer, copy this repo's `tools/parity-world/ParityLogger.cs` over the new `Assets/ParityLogger.cs`, and replace it when asked.
   3. Back in Unity, choose **GameObject → Create Empty**, name it `ParityLogger`, then **Add Component** and search for `ParityLogger`.
8. **Check for errors.** Open **Window → General → Console**. There should be no red errors. If there are, copy their text into the chat.
9. **Save the scene** with **Ctrl+S**.

When the script in the repo changes, repeat step 7.2: copy it over `Assets/ParityLogger.cs` again.

## Run it in VR (Build & Test)

Build & Test runs the world on your PC without uploading it.

1. Close VRChat. Start SteamVR and put the headset on, or keep it handy.
2. In Unity, open **VRChat SDK → Show Control Panel**, sign in, and open the **Builder** tab.
3. Under the offline testing settings, make sure **Force Non-VR** is **off** and the number of clients is 1.
4. Click **Build and Test**. VRChat starts in VR, in the parity world. If the SDK asks where VRChat is, point it at `VRChat.exe` in your Steam library (`steamapps\common\VRChat`).

The lines go into the newest `output_log_*.txt` in `%USERPROFILE%\AppData\LocalLow\VRChat\VRChat`.

**Logs contain other players' names.** Copy them only into this repo's `local/` folder, which is git-ignored, and never commit or share them.

## U5: does VRChat log the lines without the launch option?

Build & Test always starts VRChat with `--enable-udon-debug-logging`, so it can't answer U5 (DESIGN.md §18). The parity check doesn't need the answer, because Build & Test always has the flag on. To check it anyway:

1. In the **Builder** tab, upload the world. Keep it private: don't publish it.
2. Remove any launch options from VRChat in Steam, start VRChat from Steam, and join the world (**Worlds → Mine**).
3. Stay for a minute, then quit VRChat and look for `[BFPARITY]` lines in the newest log.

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
