using OpenSolarMax.Ecs.Systems;

namespace OpenSolarMax.Game.Modding;

public record StageSystemTypesCollection(
    ImmutableSortedSystemTypesCollection Simulate,
    ImmutableSortedSystemTypesCollection Render
);
