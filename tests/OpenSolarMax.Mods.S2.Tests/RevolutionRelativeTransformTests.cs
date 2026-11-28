// 公转相对位姿计算
//
// RevolutionUtils.CalculateTransform 根据实体所在轨道与当前公转相位，计算实体相对轨道中心的位姿。
// 轨道是一个椭圆，由横纵尺寸 Shape 与朝向 Rotation 描述；相位 Phase 决定实体在椭圆上的位置。
//
// - 位姿的位置是椭圆上相位对应的点：半轴为 Shape.X/2 与 Shape.Y/2，相位自 +X 轴逆时针计量，整体按轨道朝向旋转。
// - 相位为零时，旋转前的位置在 +X 方向半轴端点。
// - 圆形轨道的朝向等于相位旋转与轨道朝向的复合。

using Microsoft.Xna.Framework;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Utils;

namespace OpenSolarMax.Mods.S2.Tests;

public class RevolutionRelativeTransformTests
{
    /// <summary>
    /// 位置用例：圆轨道 / 椭圆轨道 / 带朝向轨道，分别覆盖若干相位。期望位置是按规格手工推导的字面数值。
    /// </summary>
    public static TheoryData<string, RevolutionOrbit, RevolutionState, Vector3> PositionCases =>
        new()
        {
            {
                "计算圆轨道零相位的位置",
                new RevolutionOrbit { Shape = new Vector2(10, 10) },
                new RevolutionState { Phase = 0 },
                new Vector3(5, 0, 0)
            },
            {
                "计算圆轨道四分之一相位的位置",
                new RevolutionOrbit { Shape = new Vector2(10, 10) },
                new RevolutionState { Phase = MathF.PI / 2 },
                new Vector3(0, 5, 0)
            },
            {
                "计算圆轨道半相位的位置",
                new RevolutionOrbit { Shape = new Vector2(10, 10) },
                new RevolutionState { Phase = MathF.PI },
                new Vector3(-5, 0, 0)
            },
            {
                "计算椭圆轨道零相位的位置",
                new RevolutionOrbit { Shape = new Vector2(10, 6) },
                new RevolutionState { Phase = 0 },
                new Vector3(5, 0, 0)
            },
            {
                "计算椭圆轨道四分之一相位的位置",
                new RevolutionOrbit { Shape = new Vector2(10, 6) },
                new RevolutionState { Phase = MathF.PI / 2 },
                new Vector3(0, 3, 0)
            },
            {
                "计算椭圆轨道任意相位的位置",
                new RevolutionOrbit { Shape = new Vector2(10, 6) },
                new RevolutionState { Phase = 1.0f },
                new Vector3(2.70151153f, 2.52441295f, 0)
            },
            {
                "计算绕Z朝向圆轨道零相位的位置",
                new RevolutionOrbit
                {
                    Shape = new Vector2(10, 10),
                    Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2),
                },
                new RevolutionState { Phase = 0 },
                new Vector3(0, 5, 0)
            },
            {
                "计算绕X朝向椭圆轨道四分之一相位的位置",
                new RevolutionOrbit
                {
                    Shape = new Vector2(10, 6),
                    Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2),
                },
                new RevolutionState { Phase = MathF.PI / 2 },
                new Vector3(0, 0, 3)
            },
        };

    /// <summary>
    /// 朝向用例：圆形轨道，包含单位朝向与带朝向两种，分别覆盖若干相位。期望朝向是按规格手工推导的字面数值。
    /// </summary>
    public static TheoryData<
        string,
        RevolutionOrbit,
        RevolutionState,
        Quaternion
    > OrientationCases =>
        new()
        {
            {
                "计算单位朝向圆轨道四分之一相位的朝向",
                new RevolutionOrbit { Shape = new Vector2(10, 10) },
                new RevolutionState { Phase = MathF.PI / 2 },
                new Quaternion(0, 0, 0.707106781f, 0.707106781f)
            },
            {
                "计算单位朝向圆轨道任意相位的朝向",
                new RevolutionOrbit { Shape = new Vector2(10, 10) },
                new RevolutionState { Phase = 1.0f },
                new Quaternion(0, 0, 0.479425539f, 0.877582562f)
            },
            {
                "计算带朝向圆轨道四分之一相位的朝向",
                new RevolutionOrbit
                {
                    Shape = new Vector2(10, 10),
                    Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 3),
                },
                new RevolutionState { Phase = MathF.PI / 2 },
                new Quaternion(0, 0, 0.965925826f, 0.258819045f)
            },
        };

    // 期望值是按规格手工推导的十进制数值，转换为 float 字面量时存在舍入；被测函数以单精度浮点运算，同样存在舍入。
    // 用例数值量级不超过 5，单精度舍入偏差大致处于 1e-6 量级，容差设为 1e-4 以留出充分裕量。
    private const float Tolerance = 1e-4f;

    /// <summary>
    /// 在容差内断言两个三维向量相等，逐个分量比较。
    /// </summary>
    private static void AssertEqual(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, Tolerance);
        Assert.Equal(expected.Y, actual.Y, Tolerance);
        Assert.Equal(expected.Z, actual.Z, Tolerance);
    }

    /// <summary>
    /// 在容差内断言两个四元数表示同一旋转。四元数与其相反数表示同一旋转，首先统一符号再逐个分量比较。
    /// </summary>
    private static void AssertEqual(Quaternion expected, Quaternion actual)
    {
        if (Quaternion.Dot(expected, actual) < 0)
            actual = Quaternion.Negate(actual);
        Assert.Equal(expected.X, actual.X, Tolerance);
        Assert.Equal(expected.Y, actual.Y, Tolerance);
        Assert.Equal(expected.Z, actual.Z, Tolerance);
        Assert.Equal(expected.W, actual.W, Tolerance);
    }

    [Theory]
    [MemberData(nameof(PositionCases))]
    public void 计算轨道上的位置(
        string caseName,
        RevolutionOrbit orbit,
        RevolutionState state,
        Vector3 expected
    )
    {
        // 数据准备：轨道、公转相位与按规格预先推导的期望位置均由用例数据提供。
        // 执行被测功能：调用 CalculateTransform 计算实体相对轨道中心的位姿。
        var result = RevolutionUtils.CalculateTransform(orbit, state);

        // 断言：计算得到的位置与期望位置在容差内一致。
        AssertEqual(expected, result.Translation);
    }

    [Theory]
    [MemberData(nameof(OrientationCases))]
    public void 计算圆轨道的朝向(
        string caseName,
        RevolutionOrbit orbit,
        RevolutionState state,
        Quaternion expected
    )
    {
        // 数据准备：圆形轨道、公转相位与按规格预先推导的期望朝向均由用例数据提供。
        // 执行被测功能：调用 CalculateTransform 计算实体相对轨道中心的位姿。
        var result = RevolutionUtils.CalculateTransform(orbit, state);

        // 断言：计算得到的朝向与期望朝向在容差内表示同一旋转。
        AssertEqual(expected, result.Rotation);
    }
}
