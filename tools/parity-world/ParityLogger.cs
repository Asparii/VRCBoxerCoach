// Unity code for the parity world (DESIGN.md §7.4). It's built by the world's Unity project, not by
// VRCBoxerCoach.slnx. The line format is described in README.md next to this file.

using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// Writes VRChat's view of the local player to VRChat's log, one line per frame,
/// for the app's parity check.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class ParityLogger : UdonSharpBehaviour
{
    private VRCPlayerApi _player;

    private void Start()
    {
        _player = Networking.LocalPlayer;
    }

    // PostLateUpdate runs after VRChat has posed the avatar, so the bones aren't a frame behind.
    public override void PostLateUpdate()
    {
        if (!Utilities.IsValid(_player)) return;

        string line = "[BFPARITY] v2 " + Time.frameCount.ToString()
            + " " + Mathf.RoundToInt(Time.realtimeSinceStartup * 1000f).ToString()
            + Tracking(VRCPlayerApi.TrackingDataType.Origin)
            + Tracking(VRCPlayerApi.TrackingDataType.Head)
            + Tracking(VRCPlayerApi.TrackingDataType.LeftHand)
            + Tracking(VRCPlayerApi.TrackingDataType.RightHand)
            + Bone(HumanBodyBones.Hips)
            + Bone(HumanBodyBones.Spine)
            + Bone(HumanBodyBones.Chest)
            + Bone(HumanBodyBones.UpperChest)
            + Bone(HumanBodyBones.Neck)
            + Bone(HumanBodyBones.Head)
            + Bone(HumanBodyBones.LeftShoulder)
            + Bone(HumanBodyBones.RightShoulder)
            + Bone(HumanBodyBones.LeftUpperArm)
            + Bone(HumanBodyBones.RightUpperArm)
            + Bone(HumanBodyBones.LeftLowerArm)
            + Bone(HumanBodyBones.RightLowerArm)
            + Bone(HumanBodyBones.LeftHand)
            + Bone(HumanBodyBones.RightHand)
            + Bone(HumanBodyBones.LeftUpperLeg)
            + Bone(HumanBodyBones.RightUpperLeg)
            + Bone(HumanBodyBones.LeftLowerLeg)
            + Bone(HumanBodyBones.RightLowerLeg)
            + Bone(HumanBodyBones.LeftFoot)
            + Bone(HumanBodyBones.RightFoot);

        Debug.Log(line);
    }

    private string Tracking(VRCPlayerApi.TrackingDataType type)
    {
        VRCPlayerApi.TrackingData data = _player.GetTrackingData(type);
        return Pose(data.position, data.rotation);
    }

    private string Bone(HumanBodyBones bone)
    {
        return Pose(_player.GetBonePosition(bone), _player.GetBoneRotation(bone));
    }

    // Whole numbers (millimetres, and rotation × 10000) keep the line short
    // and look the same whatever language Windows uses.
    private string Pose(Vector3 position, Quaternion rotation)
    {
        return " " + Mathf.RoundToInt(position.x * 1000f).ToString()
            + " " + Mathf.RoundToInt(position.y * 1000f).ToString()
            + " " + Mathf.RoundToInt(position.z * 1000f).ToString()
            + " " + Mathf.RoundToInt(rotation.x * 10000f).ToString()
            + " " + Mathf.RoundToInt(rotation.y * 10000f).ToString()
            + " " + Mathf.RoundToInt(rotation.z * 10000f).ToString()
            + " " + Mathf.RoundToInt(rotation.w * 10000f).ToString();
    }
}
