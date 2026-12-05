using System.Numerics;
using VRCBoxerCoach.Core.Recording;

namespace VRCBoxerCoach.Core.Tests;

public class PoseMathTests
{
    [Fact]
    public void Identity_matrix_gives_no_rotation_and_keeps_the_position()
    {
        var (position, rotation) = PoseMath.FromOpenVR(Rows(1, 0, 0, 0, 1, 0, 0, 0, 1, new Vector3(1, 2, 3)));

        Assert.Equal(new Vector3(1, 2, 3), position);
        AssertSameRotation(Quaternion.Identity, rotation);
    }

    [Theory]
    [InlineData(0, 0, 1, 0, 1, 0, -1, 0, 0, 0, 0.70710677f, 0, 0.70710677f)] // 90° about Y
    [InlineData(1, 0, 0, 0, -1, 0, 0, 0, -1, 1, 0, 0, 0)]                      // 180° about X
    [InlineData(-1, 0, 0, 0, 1, 0, 0, 0, -1, 0, 1, 0, 0)]                      // 180° about Y
    [InlineData(-1, 0, 0, 0, -1, 0, 0, 0, 1, 0, 0, 1, 0)]                      // 180° about Z
    public void Known_rotations_give_the_right_quaternion(
        float r11, float r12, float r13, float r21, float r22, float r23, float r31, float r32, float r33,
        float x, float y, float z, float w)
    {
        var (_, rotation) = PoseMath.FromOpenVR(Rows(r11, r12, r13, r21, r22, r23, r31, r32, r33, Vector3.Zero));

        AssertSameRotation(new Quaternion(x, y, z, w), rotation);
    }

    [Fact]
    public void Any_rotation_turns_vectors_the_same_way_as_the_matrix()
    {
        Quaternion expected = Quaternion.CreateFromYawPitchRoll(0.3f, 0.7f, -2.6f);

        // System.Numerics matrices are the transpose of SteamVR's, so its columns are SteamVR's rows.
        Matrix4x4 n = Matrix4x4.CreateFromQuaternion(expected);
        var (_, rotation) = PoseMath.FromOpenVR(Rows(
            n.M11, n.M21, n.M31,
            n.M12, n.M22, n.M32,
            n.M13, n.M23, n.M33, Vector3.Zero));

        AssertSameRotation(expected, rotation);
    }

    private static Matrix4x4 Rows(
        float r11, float r12, float r13, float r21, float r22, float r23, float r31, float r32, float r33, Vector3 position) =>
        new(r11, r12, r13, position.X,
            r21, r22, r23, position.Y,
            r31, r32, r33, position.Z,
            0, 0, 0, 1);

    // q and −q are the same rotation.
    private static void AssertSameRotation(Quaternion expected, Quaternion actual)
    {
        float dot = MathF.Abs(Quaternion.Dot(expected, actual));
        Assert.True(dot > 0.99999f, $"Expected {expected}, got {actual}");
    }
}
