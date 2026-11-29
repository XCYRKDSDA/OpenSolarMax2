// 数学类型的容差断言
//
// 为 MonoGame 的向量与四元数提供带容差的相等断言，供各测试工程比较浮点计算结果。
// 四元数与其相反数表示同一旋转，比较前先统一符号。

using Microsoft.Xna.Framework;
using Xunit;

namespace OpenSolarMax.TestFixtures;

/// <summary>
/// 数学类型的容差断言工具。
/// </summary>
public static class MathAssert
{
    /// <summary>
    /// 在容差内断言两个三维向量相等，逐个分量比较。
    /// </summary>
    public static void Equal(Vector3 expected, Vector3 actual, float tolerance)
    {
        Assert.Equal(expected.X, actual.X, tolerance);
        Assert.Equal(expected.Y, actual.Y, tolerance);
        Assert.Equal(expected.Z, actual.Z, tolerance);
    }

    /// <summary>
    /// 在容差内断言两个四元数表示同一旋转。四元数与其相反数表示同一旋转，首先统一符号再逐个分量比较。
    /// </summary>
    public static void Equal(Quaternion expected, Quaternion actual, float tolerance)
    {
        if (Quaternion.Dot(expected, actual) < 0)
            actual = Quaternion.Negate(actual);
        Assert.Equal(expected.X, actual.X, tolerance);
        Assert.Equal(expected.Y, actual.Y, tolerance);
        Assert.Equal(expected.Z, actual.Z, tolerance);
        Assert.Equal(expected.W, actual.W, tolerance);
    }
}
