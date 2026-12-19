using Arch.Core;
using Microsoft.Xna.Framework;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Declaration;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.S2.Concepts;

namespace OpenSolarMax.Mods.S2.Declarations;

[SchemaName("barrier")]
public class BarrierDeclaration : IDeclaration<BarrierDeclaration>
{
    public Vector2[]? Points { get; set; }

    public bool? Closed { get; set; }

    public BarrierDeclaration Aggregate(BarrierDeclaration newCfg)
    {
        return new BarrierDeclaration()
        {
            Points = newCfg.Points ?? Points,
            Closed = newCfg.Closed ?? Closed,
        };
    }
}

[Translate("barrier", ConceptNames.InfiniteZBarrier)]
public class BarrierDeclarationTranslator
    : ITranslator<BarrierDeclaration, InfiniteZBarrierDescription>
{
    public InfiniteZBarrierDescription ToDescription(
        BarrierDeclaration declaration,
        IReadOnlyDictionary<string, Entity> otherEntities
    )
    {
        if (declaration.Points is null || declaration.Points.Length < 2)
            throw new ArgumentException("屏障路径至少需要两个点。", nameof(declaration));

        return new InfiniteZBarrierDescription()
        {
            Points = declaration.Points,
            Closed = declaration.Closed ?? false,
        };
    }
}

[Translate("barrier", ConceptNames.BarrierPreview), OnlyForPreview]
public class BarrierPreviewDeclarationTranslator
    : ITranslator<BarrierDeclaration, BarrierPreviewDescription>
{
    public BarrierPreviewDescription ToDescription(
        BarrierDeclaration declaration,
        IReadOnlyDictionary<string, Entity> otherEntities
    )
    {
        if (declaration.Points is null || declaration.Points.Length < 2)
            throw new ArgumentException("屏障路径至少需要两个点。", nameof(declaration));

        return new BarrierPreviewDescription()
        {
            Points = declaration.Points,
            Closed = declaration.Closed ?? false,
        };
    }
}
