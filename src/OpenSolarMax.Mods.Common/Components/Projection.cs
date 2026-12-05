using Microsoft.Xna.Framework;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.Common.Components;

[Component]
public struct Projection
{
    /// <summary>
    /// 世界坐标到 NDC 的变换矩阵
    /// </summary>
    public Matrix WorldToNdc;

    /// <summary>
    /// 世界坐标到屏幕坐标的变换矩阵
    /// </summary>
    public Matrix WorldToScreen;

    /// <summary>
    /// 屏幕坐标到 NDC 的变换矩阵
    /// </summary>
    public Matrix ScreenToNdc;

    /// <summary>
    /// 世界坐标的 X 轴单位向量经 WorldToScreen 变换后的屏幕像素长度。
    /// 均匀投影时等于各方向的统一缩放比例；非均匀投影时仅代表 X 方向的比例。
    /// 该标量由 WorldToScreen 计算得到；WorldToScreen 变化时必须同步重新计算。
    /// WorldToScreen 用于位置、方向和几何尺寸；该标量仅用于描边粗细、字号等标量尺寸。
    /// 同一尺寸不得同时按 WorldToScreen 和该标量缩放。
    /// </summary>
    public float WorldToScreenHorizontalScale;
}
