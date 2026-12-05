using Arch.Core;
using Arch.Core.Extensions;
using Microsoft.Xna.Framework;
using OpenSolarMax.Game.Modding.UI;
using OpenSolarMax.Mods.Common.Components;

namespace OpenSolarMax.Mods.Common.Tests;

/// <summary>
/// 渲染测试的实体夹具。创建相机实体与可绘制实体，交由绘制系统测试共用。
/// </summary>
internal static class RenderEntities
{
    /// <summary>
    /// 创建一个相机实体，携带指定的世界到 NDC、屏幕到 NDC 投影与渲染设置。
    /// </summary>
    internal static Entity AddCamera(
        World world,
        RenderSettings settings,
        Matrix worldToNdc,
        Matrix screenToNdc
    )
    {
        var worldToScreen = worldToNdc * Matrix.Invert(screenToNdc);
        var camera = world.Create();
        camera.Add(
            new Projection
            {
                WorldToNdc = worldToNdc,
                WorldToScreen = worldToScreen,
                ScreenToNdc = screenToNdc,
                WorldToScreenHorizontalScale = Vector2
                    .TransformNormal(Vector2.UnitX, worldToScreen)
                    .Length(),
            },
            settings
        );
        return camera;
    }

    /// <summary>
    /// 创建一个位于指定世界位置的实体，携带绝对变换，以便后续添加精灵或形状组件。
    /// </summary>
    internal static Entity AddDrawable(World world, Vector3 position) =>
        AddDrawable(world, position, Quaternion.Identity);

    /// <summary>
    /// 创建一个位于指定世界位置、带指定旋转的实体，携带绝对变换，以便后续添加精灵或形状组件。
    /// </summary>
    internal static Entity AddDrawable(World world, Vector3 position, Quaternion rotation)
    {
        var entity = world.Create();
        entity.Add(new AbsoluteTransform(position, rotation));
        return entity;
    }
}
