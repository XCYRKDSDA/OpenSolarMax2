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
    /// 世界单位到屏幕像素的缩放比例
    /// </summary>
    public float Scale;
}
