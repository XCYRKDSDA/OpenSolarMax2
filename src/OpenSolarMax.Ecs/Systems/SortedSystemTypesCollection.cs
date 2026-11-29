using System.Collections.Immutable;

namespace OpenSolarMax.Ecs.Systems;

public record ImmutableSortedSystemTypesCollection(
    ImmutableArray<Type> UpdateSystems,
    ImmutableArray<Type> LateUpdate1Systems,
    ImmutableArray<Type> LateUpdate2Systems,
    ImmutableArray<Type> ReactiveSystems
);
