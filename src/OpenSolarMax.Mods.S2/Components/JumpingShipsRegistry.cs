using Arch.Core;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.S2.Components;

[Component]
public struct JumpingShipsRegistry
{
    /// <summary>
    /// 阵营 -> 舰船
    /// </summary>
    public ILookup<Entity, Entity> IncomingShips;
}
