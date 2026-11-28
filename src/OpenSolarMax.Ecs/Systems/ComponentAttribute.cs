namespace OpenSolarMax.Ecs.Systems;

/// <summary>
///
/// </summary>
[AttributeUsage(
    AttributeTargets.Struct | AttributeTargets.Class,
    Inherited = false,
    AllowMultiple = false
)]
public class ComponentAttribute : Attribute { }
