using System.Diagnostics;
using Arch.Core;
using Arch.Core.Extensions;
using Arch.System;
using Arch.System.SourceGenerator;
using Microsoft.Extensions.Configuration;
using Microsoft.Xna.Framework;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Configuration;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Game.Modding.UI;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Systems;
using OpenSolarMax.Mods.S2.Components;

namespace OpenSolarMax.Mods.S2.Systems;

/// <summary>
/// 在渲染阶段更新选择圈、候选圈与拖拽线段的屏幕几何和颜色。
/// </summary>
[LateUpdate]
[RenderSystem]
[ReadCurr(typeof(AbsoluteTransform))]
[ReadCurr(typeof(ReferenceSize))]
[ReadCurr(typeof(Projection))]
[ReadCurr(typeof(RenderSettings))]
[ReadCurr(typeof(ManeuveringLineReachability))]
[ReadCurr(typeof(PlanetSelectionRing.AsRing))]
[ReadCurr(typeof(PlanetSelectionRing.AsPlanet))]
[ReadCurr(typeof(PlanetCandidateRing.AsRing))]
[ReadCurr(typeof(PlanetManeuveringLineSource.AsLine))]
[ReadCurr(typeof(PlanetManeuveringLineSource.AsPlanet))]
[ReadCurr(typeof(ManeuveringLineTarget.AsLine))]
[ReadCurr(typeof(ManeuveringLineTarget.AsTarget))]
[Calc(typeof(Shape))]
[Calc(typeof(ScreenTransform))]
[ExecuteAfter(typeof(ProjectWorldToScreenSystem), "投影先确定线段起点", typeof(ScreenTransform))]
[FineWith(
    typeof(CalculateSelectionBoxAppearanceSystem),
    "选框与选择圈和目标线属于不同实体，互不影响",
    typeof(Shape),
    typeof(ScreenTransform)
)]
[ExecuteAfter(typeof(ApplyUiAnimationSystem), "默认动画系统优先执行", typeof(Shape))]
public sealed partial class CalculateSelectionRingsAndManeuveringLinesAppearanceSystem(
    World world,
    [Section("systems:visualization")] IConfiguration visualizationConfigs,
    [Section("systems:visualization:maneuvering_visual_appearance")] IConfiguration configs,
    [Section("applier:selection_ring")] IConfiguration selectionRingConfigs
) : ICalcSystem
{
    private readonly float _baseRadiusMultiplier = visualizationConfigs.RequireValue<float>(
        "base_radius_multiplier"
    );
    private readonly float _ringOffset = configs.RequireValue<float>("ring:offset");
    private readonly float _ringThickness = configs.RequireValue<float>("ring:thickness");
    private readonly float _ringAlpha = configs.RequireValue<float>("ring:alpha");
    private readonly Color _selectedRingColor = selectionRingConfigs.RequireValue<Color>("color");
    private readonly Color _blockedRingColor = configs.RequireValue<Color>("ring:blocked:color");

    private readonly float _lineOffset = configs.RequireValue<float>("line:offset");
    private readonly float _lineThickness = configs.RequireValue<float>("line:thickness");
    private readonly float _lineAlpha = configs.RequireValue<float>("line:alpha");
    private readonly Color _lineColor = configs.RequireValue<Color>("line:color");
    private readonly Color _blockedLineColor = configs.RequireValue<Color>("line:blocked:color");

    #region 选择圈相关几何与颜色

    private float CalculateRingRadius(Entity planet, float projectionScale) =>
        planet.Get<ReferenceSize>().Radius * _baseRadiusMultiplier * projectionScale;

    private Shape.Circle MakeRingGeometry(Entity planet, float projectionScale) =>
        new(Vector2.Zero, CalculateRingRadius(planet, projectionScale));

    private Color CalculateRingColor(Entity planet, Entity view)
    {
        ref readonly var asSource = ref planet.TryGetRef<PlanetManeuveringLineSource.AsPlanet>(
            out var canBeSource
        );
        if (canBeSource)
        {
            // 获取本视图关系
            var asSourceInThisView = asSource.Relationships.Values.Where(s => s.View == view);

            // 如果自己作为出发点，所有目标均不可达，则显示为 blocked
            if (
                asSourceInThisView.Any()
                && asSourceInThisView.All(s => !s.Line.Get<ManeuveringLineReachability>().Reachable)
            )
                return _blockedRingColor;
        }

        ref readonly var asTarget = ref planet.TryGetRef<ManeuveringLineTarget.AsTarget>(
            out var canBeTarget
        );
        if (canBeTarget)
        {
            // 获取本视图关系
            var asTargetInThisView = asTarget.Relationships.Values.Where(s => s.View == view);

            // 如果自己作为目标点，所有来源均不可达，则显示为 blocked
            if (
                asTargetInThisView.Any()
                && asTargetInThisView.All(s => !s.Line.Get<ManeuveringLineReachability>().Reachable)
            )
                return _blockedRingColor;
        }

        return _selectedRingColor;
    }

    [Query]
    [All<PlanetSelectionRing.AsRing, Shape>]
    private void UpdateSelectionRing(in PlanetSelectionRing.AsRing asRing, ref Shape shape)
    {
        if (asRing.Relationship is not { } relationship)
            return;

        var relation = relationship.Copy;
        ref readonly var projection = ref relation.View.Get<Projection>();

        shape.Geometry = MakeRingGeometry(relation.Planet, projection.WorldToScreenHorizontalScale);
        shape.Fill = Color.Transparent;
        shape.Border = CalculateRingColor(relation.Planet, relation.View);
        shape.BorderThickness = _ringThickness;
        shape.BorderOffset = _ringOffset;
        shape.BorderAlignment = Shape.ThicknessAlignment.Inside;
        shape.Alpha = _ringAlpha;
    }

    [Query]
    [All<PlanetCandidateRing.AsRing, Shape>]
    private void UpdateCandidateRing(in PlanetCandidateRing.AsRing asRing, ref Shape shape)
    {
        if (asRing.Relationship is not { } relationship)
            return;

        var relation = relationship.Copy;
        ref readonly var projection = ref relation.View.Get<Projection>();

        shape.Geometry = MakeRingGeometry(relation.Planet, projection.WorldToScreenHorizontalScale);
        shape.Fill = Color.Transparent;
        shape.Border = CalculateRingColor(relation.Planet, relation.View);
        shape.BorderThickness = _ringThickness;
        shape.BorderOffset = _ringOffset;
        shape.BorderAlignment = Shape.ThicknessAlignment.Inside;
        shape.Alpha = _ringAlpha;
    }

    #endregion

    #region 目标线相关几何和颜色

    [Query]
    [All<
        PlanetManeuveringLineSource.AsLine,
        ManeuveringLineTarget.AsLine,
        ManeuveringLineReachability,
        Shape,
        ScreenTransform
    >]
    private void UpdateManeuveringLine(
        Entity entity,
        in ManeuveringLineReachability reachability,
        ref Shape shape,
        ref ScreenTransform transform
    )
    {
        // 两个组件类型都叫 AsLine，Arch.System.SourceGenerator 生成时会冲突，因此只能专门 Get
        var asSource = entity.Get<PlanetManeuveringLineSource.AsLine>();
        var asTarget = entity.Get<ManeuveringLineTarget.AsLine>();

        var source = asSource.Relationship!.Value.Copy;
        var target = asTarget.Relationship!.Value.Copy;
        Debug.Assert(source.View == target.View);
        var view = source.View;

        ref readonly var projection = ref view.Get<Projection>();

        // 线段端点偏移与选择圈描边偏移按同一 UI 绘制倍率缩放，保证衔接。
        var lineOffset = _lineOffset * view.Get<RenderSettings>().UiDrawScale;
        var startRadius =
            CalculateRingRadius(source.Planet, projection.WorldToScreenHorizontalScale)
            + lineOffset;

        // 计算目标位置和目标选择圈尺寸
        ref readonly var targetPose = ref target.Target.Get<AbsoluteTransform>();
        var projected = Vector3.Transform(targetPose.Translation, projection.WorldToScreen);
        var targetInScreen = new Vector2(projected.X, projected.Y);

        // 目标可能是天体，也可能是视图的光标；通过参考尺寸组件决定线段终点与圈边缘的距离
        var endRadius = target.Target.Has<ReferenceSize>()
            ? CalculateRingRadius(target.Target, projection.WorldToScreenHorizontalScale)
                + lineOffset
            : 0f;

        // 根据可达性设置颜色
        shape.Fill = Color.Transparent;
        shape.Border = reachability.Reachable ? _lineColor : _blockedLineColor;
        shape.BorderThickness = _lineThickness;

        // 线段从出发圈边缘画到目标边缘
        var delta = targetInScreen - transform.Position;
        var distance = delta.Length();
        var end = distance - endRadius;

        transform.Rotation = MathF.Atan2(delta.Y, delta.X);
        shape.Geometry = new Shape.Line(startRadius, end);
        shape.Alpha = _lineAlpha;
        shape.Scale = 1f;
    }

    #endregion

    public void Update()
    {
        // 设置选择圈和候选圈的位置、尺寸与颜色
        UpdateSelectionRingQuery(world);
        UpdateCandidateRingQuery(world);

        // 设置目标线的位置、尺寸和颜色
        UpdateManeuveringLineQuery(world);
    }
}
