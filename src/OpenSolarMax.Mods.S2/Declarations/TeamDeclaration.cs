using Arch.Core;
using Microsoft.Xna.Framework;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Declaration;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.S2.Concepts;

namespace OpenSolarMax.Mods.S2.Declarations;

[SchemaName("team")]
public class TeamDeclaration : IDeclaration<TeamDeclaration>
{
    public Color? Color { get; set; }

    /// <summary>
    /// 发光外观（如舰船、光晕、尾迹与特效）的混合模式
    /// </summary>
    public SpriteBlend? Blend { get; set; }

    /// <summary>
    /// 该阵营天体在预览中的不透明度
    /// </summary>
    public float? PreviewAlpha { get; set; }

    public float? Workload { get; set; }

    public float? Attack { get; set; }

    public float? Health { get; set; }

    /// <summary>
    /// 舰船的移动速度
    /// </summary>
    public float? Speed { get; set; }

    /// <summary>
    /// AI 预设档名（simple/smart/dark），null 表示该阵营不受 AI 控制
    /// </summary>
    public string? Ai { get; set; }

    /// <summary>
    /// 是否隐藏天体上该阵营的舰船数目文字
    /// </summary>
    public bool? HideShipCount { get; set; }

    public TeamDeclaration Aggregate(TeamDeclaration newCfg)
    {
        return new TeamDeclaration()
        {
            Color = newCfg.Color ?? Color,
            Blend = newCfg.Blend ?? Blend,
            PreviewAlpha = newCfg.PreviewAlpha ?? PreviewAlpha,
            Workload = newCfg.Workload ?? Workload,
            Attack = newCfg.Attack ?? Attack,
            Health = newCfg.Health ?? Health,
            Speed = newCfg.Speed ?? Speed,
            Ai = newCfg.Ai ?? Ai,
            HideShipCount = newCfg.HideShipCount ?? HideShipCount,
        };
    }
}

[Translate("team", ConceptNames.Team)]
public class TeamDeclarationTranslator : ITranslator<TeamDeclaration, TeamDescription>
{
    public TeamDescription ToDescription(
        TeamDeclaration declaration,
        IReadOnlyDictionary<string, Entity> otherEntities
    )
    {
        if (
            declaration.Color is null
            || declaration.Workload is null
            || declaration.Attack is null
            || declaration.Health is null
            || declaration.Speed is null
        )
            throw new NullReferenceException();

        var desc = new TeamDescription()
        {
            Color = declaration.Color.Value,
            Workload = declaration.Workload.Value,
            Attack = declaration.Attack.Value,
            Health = declaration.Health.Value,
            Speed = declaration.Speed.Value,
            AiProfile = declaration.Ai,
        };

        if (declaration.Blend is { } blend)
            desc.Blend = blend;

        if (declaration.HideShipCount is { } hide)
            desc.HideShipCount = hide;

        return desc;
    }
}

[Translate("team", ConceptNames.TeamPreview), OnlyForPreview]
public class TeamPreviewDeclarationTranslator : ITranslator<TeamDeclaration, TeamPreviewDescription>
{
    public TeamPreviewDescription ToDescription(
        TeamDeclaration declaration,
        IReadOnlyDictionary<string, Entity> otherEntities
    )
    {
        if (declaration.Color is null)
            throw new NullReferenceException();

        var desc = new TeamPreviewDescription() { Color = declaration.Color.Value };

        if (declaration.Blend is { } blend)
            desc.Blend = blend;

        if (declaration.PreviewAlpha is { } previewAlpha)
            desc.PreviewAlpha = previewAlpha;

        return desc;
    }
}
