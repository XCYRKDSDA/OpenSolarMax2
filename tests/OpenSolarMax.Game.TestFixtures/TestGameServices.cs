using System.ComponentModel;
using Apos.Shapes;
using Microsoft.Xna.Framework.Graphics;
using OpenSolarMax.Game;
using OpenSolarMax.Game.Audio;
using OpenSolarMax.Game.UserData;
using OpenSolarMax.Game.UserData.Progress;
using FmodStudioSystem = FMOD.Studio.System;

namespace OpenSolarMax.Game.TestFixtures;

/// <summary>
/// <see cref="IGameServices"/> 的测试实现，设备来自测试夹具，
/// FMOD 使用 nosound 输出，目录由测试注入。
/// </summary>
public sealed class TestGameServices : IGameServices, IDisposable
{
    private readonly GraphicsDeviceFixture _fixture;

    public GraphicsDevice GraphicsDevice { get; }

    public FmodStudioSystem FmodSystem { get; }

    public IFolders Folders { get; }

    public MusicManager Music { get; }

    public ShapeBatch ShapeBatch { get; }

    public IUserDataService UserData { get; }

    private static void Check(FMOD.RESULT result, string step)
    {
        if (result != FMOD.RESULT.OK)
            throw new InvalidOperationException($"FMOD 调用失败（{step}）：{result}");
    }

    public TestGameServices(GraphicsDeviceFixture fixture, IFolders folders)
    {
        _fixture = fixture;
        GraphicsDevice = fixture.GraphicsDevice;
        Folders = folders;
        UserData = new MemoryUserDataService();

        Check(FmodStudioSystem.create(out var fmodSystem), "create");
        try
        {
            Check(
                fmodSystem.initialize(
                    512,
                    FMOD.Studio.INITFLAGS.NORMAL,
                    FMOD.INITFLAGS.NORMAL,
                    IntPtr.Zero
                ),
                "initialize"
            );
            // 实测表明，对 Studio 的核心系统在 initialize 之前调用 setOutput 返回 ERR_INVALID_HANDLE，
            // 故先初始化（默认输出），再切换为 nosound
            Check(fmodSystem.getCoreSystem(out var coreSystem), "getCoreSystem");
            Check(coreSystem.setOutput(FMOD.OUTPUTTYPE.NOSOUND), "setOutput(NOSOUND)");
        }
        catch
        {
            fmodSystem.release();
            throw;
        }

        FmodSystem = fmodSystem;

        // MusicManager 构造只记录 Game 引用，可在任意线程创建
        Music = new MusicManager(fixture.Game);
        // ShapeBatch 构造会创建图形资源，必须在夹具的设备线程上执行
        ShapeBatch = fixture.Run(() => new ShapeBatch(fixture.GraphicsDevice));
    }

    private sealed class MemoryUserDataService : IUserDataService
    {
        public ILevelProgressService LevelProgress { get; } = new MemoryLevelProgressService();

        public IUserSettingsService Settings { get; } = new MemoryUserSettingsService();
    }

    private sealed class MemoryUserSettingsService : IUserSettingsService
    {
        private int _sfxVolume = 100;
        private int _musicVolume = 100;
        private UiScaleSize _uiScale = UiScaleSize.Medium;

        public event PropertyChangedEventHandler? PropertyChanged;

        public int WindowWidth { get; set; } = 1920;

        public int WindowHeight { get; set; } = 1080;

        public bool IsFullScreen { get; set; }

        public int? DisplayIndex { get; set; }

        public int SfxVolume
        {
            get => _sfxVolume;
            set
            {
                _sfxVolume = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SfxVolume)));
            }
        }

        public int MusicVolume
        {
            get => _musicVolume;
            set
            {
                _musicVolume = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MusicVolume)));
            }
        }

        public UiScaleSize UiScale
        {
            get => _uiScale;
            set
            {
                _uiScale = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UiScale)));
            }
        }
    }

    private sealed class MemoryLevelProgressService : ILevelProgressService
    {
        public IModProgressCollection Mods { get; } = new MemoryModProgressCollection();
    }

    private sealed class MemoryModProgressCollection : IModProgressCollection
    {
        private readonly Dictionary<string, IModLevelProgress> _mods = new(StringComparer.Ordinal);

        public IModLevelProgress this[string modId]
        {
            get
            {
                if (_mods.TryGetValue(modId, out var progress))
                    return progress;

                progress = new MemoryModLevelProgress();
                _mods.Add(modId, progress);
                return progress;
            }
        }
    }

    private sealed class MemoryModLevelProgress : IModLevelProgress
    {
        public string? LastPlayedLevel { get; set; }

        public ISet<string> ClearedLevels { get; } = new HashSet<string>(StringComparer.Ordinal);
    }

    public void Dispose()
    {
        _fixture.Run(() => ShapeBatch.Dispose());
        Music.Dispose();
        FmodSystem.release();
    }
}
