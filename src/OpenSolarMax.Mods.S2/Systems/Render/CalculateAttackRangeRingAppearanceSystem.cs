using Apos.Shapes;
using Arch.Core;
using Arch.Core.Extensions;
using Arch.System;
using Arch.System.SourceGenerator;
using Microsoft.Extensions.Configuration;
using Microsoft.Xna.Framework;
using OpenSolarMax.Ecs.Configuration;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Systems;
using OpenSolarMax.Mods.S2.Components;

namespace OpenSolarMax.Mods.S2.Systems;

/// <summary>
/// 在渲染阶段计算攻击范围圆环的屏幕几何、虚线样式与透明度
/// </summary>
[LateUpdate]
[RenderSystem]
[ReadCurr(typeof(PointedEntityAttackRangeRing.AsRing))]
[ReadCurr(typeof(AttackRange))]
[ReadCurr(typeof(Projection))]
[Calc(typeof(Shape))]
[
    FineWith(
        typeof(CalculateHoverGlowAppearanceSystem),
        "攻击范围圆环与悬停发光属于不同实体，互不影响",
        typeof(Shape)
    ),
    FineWith(
        typeof(CalculateSelectionBoxAppearanceSystem),
        "攻击范围圆环与选框属于不同实体，互不影响",
        typeof(Shape)
    ),
    FineWith(
        typeof(CalculateSelectionRingsAndManeuveringLinesAppearanceSystem),
        "攻击范围圆环与选择圈和目标线属于不同实体，互不影响",
        typeof(Shape)
    ),
    FineWith(
        typeof(CalculateColonizationRingsAppearanceSystem),
        "攻击范围圆环与殖民进度环属于不同实体，互不影响",
        typeof(Shape)
    ),
    FineWith(
        typeof(CalculateAnchoredShipsArcsAndLabelsAppearanceSystem),
        "攻击范围圆环与构成弧和数目标签属于不同实体，互不影响",
        typeof(Shape)
    ),
    ExecuteAfter(typeof(ApplyUiAnimationSystem), "默认动画系统优先执行", typeof(Shape))
]
public sealed partial class CalculateAttackRangeRingAppearanceSystem(
    World world,
    [Section("systems:visualization:attack_range_ring")] IConfiguration configs
) : ICalcSystem
{
    private readonly float _thickness = configs.RequireValue<float>("thickness");
    private readonly float _alpha = configs.RequireValue<float>("alpha");
    private readonly Color _color = configs.RequireValue<Color>("color");
    private readonly int _dashCount = configs.RequireValue<int>("dash:count");
    private readonly float _dashFill = configs.RequireValue<float>("dash:fill");

    [Query]
    [All<PointedEntityAttackRangeRing.AsRing, Shape>]
    private void UpdateAttackRangeRing(
        in PointedEntityAttackRangeRing.AsRing asRing,
        ref Shape shape
    )
    {
        if (asRing.Relationship is not { } relationship)
            return;

        var relation = relationship.Copy;
        ref readonly var attackRange = ref relation.PointedEntity.Get<AttackRange>();
        ref readonly var projection = ref relation.View.Get<Projection>();

        var radius = attackRange.Range * projection.WorldToScreenHorizontalScale;

        shape.Geometry = new Shape.Circle(Vector2.Zero, radius);
        shape.Fill = Color.Transparent;
        shape.Border = _color;
        shape.BorderThickness = _thickness;
        shape.Alpha = _alpha;
        shape.Dash = DashStyle.FromCount(_dashCount, _dashFill);
    }

    public void Update() => UpdateAttackRangeRingQuery(world);
}
