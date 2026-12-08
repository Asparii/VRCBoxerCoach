using System.Numerics;

namespace VRCBoxerCoach.Core.Recording;

public static class PoseMath
{
    /// <summary>
    /// Splits SteamVR's 3×4 pose matrix into a position and a rotation.
    /// The matrix's three rows go in the first three rows of <paramref name="m"/>,
    /// so M14, M24 and M34 hold the position.
    /// </summary>
    public static (Vector3 Position, Quaternion Rotation) FromOpenVR(in Matrix4x4 m)
    {
        var position = new Vector3(m.M14, m.M24, m.M34);

        // The usual rotation-matrix-to-quaternion formula. It has four forms; using the one
        // with the largest square root keeps it accurate for every rotation.
        float trace = m.M11 + m.M22 + m.M33;
        Quaternion rotation;
        if (trace > 0)
        {
            float s = MathF.Sqrt(trace + 1) * 2;
            rotation = new Quaternion((m.M32 - m.M23) / s, (m.M13 - m.M31) / s, (m.M21 - m.M12) / s, s / 4);
        }
        else if (m.M11 > m.M22 && m.M11 > m.M33)
        {
            float s = MathF.Sqrt(1 + m.M11 - m.M22 - m.M33) * 2;
            rotation = new Quaternion(s / 4, (m.M12 + m.M21) / s, (m.M13 + m.M31) / s, (m.M32 - m.M23) / s);
        }
        else if (m.M22 > m.M33)
        {
            float s = MathF.Sqrt(1 + m.M22 - m.M11 - m.M33) * 2;
            rotation = new Quaternion((m.M12 + m.M21) / s, s / 4, (m.M23 + m.M32) / s, (m.M13 - m.M31) / s);
        }
        else
        {
            float s = MathF.Sqrt(1 + m.M33 - m.M11 - m.M22) * 2;
            rotation = new Quaternion((m.M13 + m.M31) / s, (m.M23 + m.M32) / s, s / 4, (m.M21 - m.M12) / s);
        }

        return (position, Quaternion.Normalize(rotation));
    }

    /// <summary>
    /// Converts a SteamVR pose to Unity's coordinates, which VRChat uses (DESIGN.md §7.1).
    /// SteamVR is right-handed with −Z forward; Unity is left-handed with +Z forward.
    /// </summary>
    public static (Vector3 Position, Quaternion Rotation) ToUnity(Vector3 position, Quaternion rotation) =>
        (new Vector3(position.X, position.Y, -position.Z), new Quaternion(-rotation.X, -rotation.Y, rotation.Z, rotation.W));

    /// <summary>The angle between two rotations, in degrees (0–180).</summary>
    public static double AngleDegrees(Quaternion a, Quaternion b) =>
        2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(Quaternion.Normalize(a), Quaternion.Normalize(b))))) * 180 / Math.PI;
}
