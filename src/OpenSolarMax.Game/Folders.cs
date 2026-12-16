using System.Reflection;
using Nine.Assets;
using Zio;
using Zio.FileSystems;

namespace OpenSolarMax.Game;

public class Folders : IFolders
{
    private readonly IFileSystem _userDataFs;
    private readonly IFileSystem _userConfigFs;
    private readonly AggregateFileSystem _contentFs;
    private readonly AggregateFileSystem _behaviorModsFs;
    private readonly AggregateFileSystem _contentModsFs;
    private readonly AggregateFileSystem _levelModsFs;

    public Folders(IEnvs envs, IPaths paths)
    {
        var userDataPath = envs.UserDataDir is { Length: > 0 } userDataDir
            ? new PhysicalFileSystem().ConvertPathFromInternal(userDataDir)
            : paths.UserData;
        _userDataFs = new PhysicalFileSystem().GetOrCreateSubFileSystem(userDataPath);

        var userConfigPath = envs.UserConfigDir is { Length: > 0 } userConfigDir
            ? new PhysicalFileSystem().ConvertPathFromInternal(userConfigDir)
            : paths.UserConfig;
        _userConfigFs = new PhysicalFileSystem().GetOrCreateSubFileSystem(userConfigPath);

        _contentFs = new AggregateFileSystem();
        // 程序当前路径
        _contentFs.AddFileSystem(new ResourceFileSystem(Assembly.GetExecutingAssembly()));
        _contentFs.AddFileSystem(
            new PhysicalFileSystem().GetOrCreateSubFileSystem(paths.Binary / paths.Content)
        );
        // 标准路径
        // _contentFs.AddFileSystem(
        //     new PhysicalFileSystem().GetOrCreateSubFileSystem(paths.SystemData / paths.Content));
        _contentFs.AddFileSystem(
            new PhysicalFileSystem().GetOrCreateSubFileSystem(userDataPath / paths.Content)
        );

        _behaviorModsFs = new AggregateFileSystem();
        _behaviorModsFs.AddFileSystem(
            new PhysicalFileSystem().GetOrCreateSubFileSystem(
                paths.Binary / paths.Mods / paths.Behaviors
            )
        );
        // _behaviorModsFs.AddFileSystem(
        //     new PhysicalFileSystem().GetOrCreateSubFileSystem(paths.SystemData / paths.Mods / paths.Behaviors));
        _behaviorModsFs.AddFileSystem(
            new PhysicalFileSystem().GetOrCreateSubFileSystem(
                userDataPath / paths.Mods / paths.Behaviors
            )
        );
        foreach (var path in envs.CustomBehaviorModPaths)
        {
            var fs = new PhysicalFileSystem();
            _behaviorModsFs.AddFileSystem(
                fs.GetOrCreateSubFileSystem(fs.ConvertPathFromInternal(Path.GetFullPath(path)))
            );
        }

        _contentModsFs = new AggregateFileSystem();
        _contentModsFs.AddFileSystem(
            new PhysicalFileSystem().GetOrCreateSubFileSystem(
                paths.Binary / paths.Mods / paths.ContentMods
            )
        );
        _contentModsFs.AddFileSystem(
            new PhysicalFileSystem().GetOrCreateSubFileSystem(
                userDataPath / paths.Mods / paths.ContentMods
            )
        );

        _levelModsFs = new AggregateFileSystem();
        _levelModsFs.AddFileSystem(
            new PhysicalFileSystem().GetOrCreateSubFileSystem(
                paths.Binary / paths.Mods / paths.Levels
            )
        );
        // _levelModsFs.AddFileSystem(
        //     new PhysicalFileSystem().GetOrCreateSubFileSystem(paths.SystemData / paths.Mods / paths.Levels));
        _levelModsFs.AddFileSystem(
            new PhysicalFileSystem().GetOrCreateSubFileSystem(
                userDataPath / paths.Mods / paths.Levels
            )
        );
        foreach (var path in envs.CustomLevelModPaths)
        {
            var fs = new PhysicalFileSystem();
            _levelModsFs.AddFileSystem(
                fs.GetOrCreateSubFileSystem(fs.ConvertPathFromInternal(Path.GetFullPath(path)))
            );
        }
    }

    public IFileSystem UserData => _userDataFs;

    public IFileSystem UserConfig => _userConfigFs;

    public IFileSystem Content => _contentFs;

    public IFileSystem BehaviorMods => _behaviorModsFs;

    public IFileSystem ContentMods => _contentModsFs;

    public IFileSystem LevelMods => _levelModsFs;
}
