using System.Numerics;

namespace Game.Engine;

/// <summary>Rotations written here, with plain numbers, so that every platform computes the same drawing.</summary>
public static class Rotation
{
    /// <summary>
    /// The same rotation as <see cref="Matrix4x4.CreateFromYawPitchRoll"/>: yaw around Y, pitch around X, roll around Z.
    /// The library one goes through Vector3.SinCos, which in the Switch's runtime allocates a few KB and takes tens of microseconds per call.
    /// </summary>
    public static Matrix4x4 YawPitchRoll(float yaw, float pitch, float roll)
    {
        (float sr, float cr) = MathF.SinCos(roll * 0.5f);
        (float sp, float cp) = MathF.SinCos(pitch * 0.5f);
        (float sy, float cy) = MathF.SinCos(yaw * 0.5f);

        float x = cy * sp * cr + sy * cp * sr;
        float y = sy * cp * cr - cy * sp * sr;
        float z = cy * cp * sr - sy * sp * cr;
        float w = cy * cp * cr + sy * sp * sr;

        float xx = x * x, yy = y * y, zz = z * z;
        float xy = x * y, wz = z * w, wx = w * x, yz = y * z, wy = y * w, xz = x * z;

        Matrix4x4 result;
        result.M11 = 1.0f - 2.0f * (yy + zz);
        result.M12 = 2.0f * (xy + wz);
        result.M13 = 2.0f * (xz - wy);
        result.M14 = 0.0f;
        result.M21 = 2.0f * (xy - wz);
        result.M22 = 1.0f - 2.0f * (xx + zz);
        result.M23 = 2.0f * (yz + wx);
        result.M24 = 0.0f;
        result.M31 = 2.0f * (xz + wy);
        result.M32 = 2.0f * (yz - wx);
        result.M33 = 1.0f - 2.0f * (xx + yy);
        result.M34 = 0.0f;
        result.M41 = 0.0f;
        result.M42 = 0.0f;
        result.M43 = 0.0f;
        result.M44 = 1.0f;
        return result;
    }
}
