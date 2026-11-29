using Arch.Buffer;
using Arch.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Nine.Assets;
using OneOf;
using OpenSolarMax.Game.Modding.Concept;
using OpenSolarMax.Game.Modding.Configuration;
using OpenSolarMax.Game.Modding.UI;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.Common.Concepts;
using OpenSolarMax.Mods.S2.Components;

namespace OpenSolarMax.Mods.S2.Concepts;

public static partial class ConceptNames
{
    public const string View = "View";
}

[Define(ConceptNames.View)]
public abstract class ViewDefinition : IDefinition
{
    public static Signature Signature { get; } =
        DependencyCapableDefinition.Signature
        + TeamInheritableDefinition.Signature
        + new Signature(
            // 位姿变换
            typeof(AbsoluteTransform),
            // 交互
            typeof(Camera),
            typeof(Projection),
            typeof(FleetManipulationStatus), // 操作状态机
            typeof(FleetManipulationSources), // 用户选择的飞行出发点来源
            typeof(MouseDeviceState), // 鼠标设备状态
            typeof(KeyboardDeviceState), // 键盘设备状态
            typeof(InputGesture), // 输入手势
            typeof(PointingStatus), // 点选状态
            typeof(ViewSelectionBox.AsView),
            typeof(PlanetSelectionRing.AsView),
            typeof(PlanetCandidateRing.AsView),
            typeof(PlanetManeuveringLineSource.AsView),
            typeof(ManeuveringLineTarget.AsView),
            typeof(ViewCursor.AsView),
            typeof(PointedEntityHoverGlow.AsView),
            typeof(PointedEntityAttackRangeRing.AsView),
            typeof(WorldToScreenProjection.AsView),
            typeof(FMOD.Studio.System),
            typeof(Viewport),
            typeof(InputFocusState),
            typeof(RenderSettings),
            // UI 插件
            typeof(TotalPopulationWidget),
            typeof(FleetSliderWidget),
            // 视图标识
            typeof(ViewTag),
            // 游戏状态
            typeof(LevelExitState),
            typeof(LevelClearState)
        );
}

[Describe(ConceptNames.View)]
public class ViewDescription : IDescription
{
    public OneOf<
        AbsoluteTransformOptions,
        RelativeTransformOptions,
        RevolutionOptions
    > Transform { get; set; } = new AbsoluteTransformOptions();

    public Point Size { get; set; } = new(1920, 1080);

    public (float Near, float Far) Depth { get; set; } = (-1001, 1001);

    public required Entity Team { get; set; }
}

[Apply(ConceptNames.View)]
public class ViewApplier(
    IAssetsManager assets,
    IConceptFactory factory,
    [Section("applier:view:total_population_label")] IConfiguration populationLabelConfigs,
    [Section("applier:view:fleet_slider")] IConfiguration fleetSliderConfigs
) : IApplier<ViewDescription>
{
    private readonly TransformableApplier _transformableApplier = new(factory);
    private readonly TeamInheritableApplier _teamApplier = new(factory);

    public void Apply(CommandBuffer commandBuffer, Entity entity, ViewDescription desc)
    {
        // 设置位姿
        _transformableApplier.Apply(
            commandBuffer,
            entity,
            new TransformableDescription() { Transform = desc.Transform }
        );

        // 设置相机尺寸
        commandBuffer.Set(
            in entity,
            new Camera
            {
                Width = desc.Size.X,
                Height = desc.Size.Y,
                ZNear = desc.Depth.Near,
                ZFar = desc.Depth.Far,
            }
        );

        // 设置阵营
        _teamApplier.Apply(
            commandBuffer,
            entity,
            new TeamInheritableDescription { Team = desc.Team }
        );

        // 初始化 UI
        commandBuffer.Set(in entity, new TotalPopulationWidget(assets, populationLabelConfigs));
        commandBuffer.Set(in entity, new FleetSliderWidget(assets, fleetSliderConfigs));

        // 初始化游戏状态
        commandBuffer.Set(in entity, new LevelExitState { ShouldExit = false });
        commandBuffer.Set(in entity, new LevelClearState { Status = ClearStatus.NotCleared });
    }
}
