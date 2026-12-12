using Zio;
using Zio.FileSystems;

namespace OpenSolarMax.Game;

internal class Paths : IPaths
{
    private const string _gameName = "OpenSolarMax";

    private static readonly PhysicalFileSystem _physicalFileSystem = new();

    public UPath Binary { get; } =
        _physicalFileSystem.ConvertPathFromInternal(AppContext.BaseDirectory);

    public UPath Current { get; } =
        _physicalFileSystem.ConvertPathFromInternal(Environment.CurrentDirectory);

    public UPath UserData { get; } =
        _physicalFileSystem.ConvertPathFromInternal(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        ) / _gameName;

    public UPath UserConfig { get; } =
        _physicalFileSystem.ConvertPathFromInternal(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
        ) / _gameName;

    public UPath SystemData { get; } =
        _physicalFileSystem.ConvertPathFromInternal(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
        ) / _gameName;

    public UPath SystemConfig { get; } =
        _physicalFileSystem.ConvertPathFromInternal(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
        ) / _gameName;

    public UPath Content => "Content";

    public UPath Mods => "Mods";

    public UPath Behaviors => "Behaviors";

    public UPath Levels => "Levels";

    public UPath ContentMods => "Content";
}
