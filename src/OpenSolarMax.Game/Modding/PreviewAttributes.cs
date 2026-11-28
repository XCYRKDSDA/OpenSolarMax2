namespace OpenSolarMax.Game.Modding;

[Flags]
internal enum GameplayOrPreview
{
    Gameplay = 1 << 0,
    Preview = 1 << 1,
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class OnlyForPreviewAttribute : Attribute;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class BothForGameplayAndPreviewAttribute : Attribute;
