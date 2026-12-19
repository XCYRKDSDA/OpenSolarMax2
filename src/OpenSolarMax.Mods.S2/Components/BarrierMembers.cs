using Arch.Core;

namespace OpenSolarMax.Mods.S2.Components;

public readonly struct BarrierMembers(Entity[] nodes, Entity[] edgeParts)
{
    public readonly Entity[] Nodes = nodes;

    public readonly Entity[] EdgeParts = edgeParts;
}
