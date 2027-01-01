using System.ComponentModel;
using Apos.Shapes;
using FMOD.Studio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra;
using Nine.Assets;
using Nine.Screens;
using OpenSolarMax.Game.Assets;
using OpenSolarMax.Game.Audio;
using OpenSolarMax.Game.Screens;
using OpenSolarMax.Game.Screens.Pages;
using OpenSolarMax.Game.Screens.ViewModels;
using OpenSolarMax.Game.Screens.Views;
using OpenSolarMax.Game.Sessions;
using OpenSolarMax.Game.UserData;
using OpenSolarMax.Game.UserData.Progress;
using OpenSolarMax.Game.Utils;
using FmodStudioSystem = FMOD.Studio.System;
using XNAGame = Microsoft.Xna.Framework.Game;

namespace OpenSolarMax.Game;

public class SolarMax : XNAGame, IUiServices
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly DisplayController _displayController;

    private Envs _envs;
    private Paths _paths;
    private Folders _folders;

    private AssetsManager _globalAssets;

    private FmodStudioSystem _globalFmodSystem;

    private MusicManager _musicManager;

    private AudioBusControllers _audioBuses;

    private ScreenManager _globalScreenManager;
    private ShapeBatch _shapeBatch;

    private TaskScheduler _loadingTaskScheduler;

    private GameSession _gameSession;

    private IUserDataService _userDataService = null!;

    public SolarMax()
    {
        // 初始化目录
        _envs = new Envs();
        _paths = new Paths();
        _folders = new Folders(_envs, _paths);

        // 初始化用户数据服务
        _userDataService = new UserDataService(
            new LevelProgressService(_folders),
            new UserSettingsService(_folders)
        );

        _graphics = new GraphicsDeviceManager(this) { PreferMultiSampling = true };
        _graphics.PreparingDeviceSettings += PreparingDeviceSettings;

        _displayController = new DisplayController(this, _graphics, _userDataService.Settings);
        Components.Add(_displayController);

        // 允许用户拉伸窗口
        Window.AllowUserResizing = true;

        IsMouseVisible = true;

        MyraEnvironment.Game = this;
        MyraEnvironment.SmoothText = true;
        MyraEnvironment.DrawWidgetsFrames = true;

        // 注册全局类型转换
        TypeDescriptor.AddAttributes(
            typeof(Color),
            new TypeConverterAttribute(typeof(ColorConverter))
        );
    }

    public TaskScheduler BackgroundScheduler => _loadingTaskScheduler;

    public FmodStudioSystem FmodSystem => _globalFmodSystem;

    public MusicManager Music => _musicManager;

    public AudioBusControllers AudioBuses => _audioBuses;

    public ShapeBatch ShapeBatch => _shapeBatch;

    public AssetsManager Assets => _globalAssets;

    public IFolders Folders => _folders;

    public IUserDataService UserData => _userDataService;

    internal GameSession GameSession => _gameSession;

    public ScreenManager ScreenManager => _globalScreenManager;

    /// <summary>
    /// 按音效音量设置音效总线。音量取值为 0 到 100 的整数，对应总线音量 0 到 1；
    /// 同时作用于关卡音效总线与界面音效总线
    /// </summary>
    private void ApplySfxVolume(int volume)
    {
        var busVolume = volume / 100f;
        _audioBuses.LevelSFX.Volume = busVolume;
        _audioBuses.UISFX.Volume = busVolume;
    }

    /// <summary>
    /// 按音乐音量设置音乐总线。音量取值为 0 到 100 的整数，对应总线音量 0 到 1
    /// </summary>
    private void ApplyMusicVolume(int volume) => _audioBuses.Music.Volume = volume / 100f;

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        var settings = _userDataService.Settings;
        if (e.PropertyName == nameof(IUserSettingsService.SfxVolume))
            ApplySfxVolume(settings.SfxVolume);
        else if (e.PropertyName == nameof(IUserSettingsService.MusicVolume))
            ApplyMusicVolume(settings.MusicVolume);
    }

    private void PreparingDeviceSettings(object? sender, PreparingDeviceSettingsEventArgs e)
    {
        var presentationParameters = e.GraphicsDeviceInformation.PresentationParameters;
        presentationParameters.MultiSampleCount = 8;
        presentationParameters.RenderTargetUsage = RenderTargetUsage.PreserveContents;
    }

    protected override void Initialize()
    {
        // 创建串行式后台加载调度器
        var pair = new ConcurrentExclusiveSchedulerPair();
        _loadingTaskScheduler = pair.ExclusiveScheduler;

        // 初始化模组管理器
        _gameSession = new GameSession(this);

        // 初始化窗口尺寸与渲染资源
        _shapeBatch = new ShapeBatch(GraphicsDevice);

        // 初始化全局 fmod 音频系统
        FmodException.Check(FmodStudioSystem.create(out _globalFmodSystem));
        FmodException.Check(
            _globalFmodSystem.initialize(512, INITFLAGS.NORMAL, FMOD.INITFLAGS.NORMAL, 0)
        );

        // 初始化默认资产加载器
        AssetsManager.RegisterDefaultLoader(new Texture2DLoader(GraphicsDevice));
        AssetsManager.RegisterDefaultLoader(new TextureAtlasLoader());
        AssetsManager.RegisterDefaultLoader(new TextureRegionLoader());
        AssetsManager.RegisterDefaultLoader(new NinePatchRegionLoader());
        AssetsManager.RegisterDefaultLoader(new FontSystemLoader());
        AssetsManager.RegisterDefaultLoader(new AposShapeFontLoader());
        AssetsManager.RegisterDefaultLoader(new ByteArrayLoader());
        AssetsManager.RegisterDefaultLoader(new FmodBankLoader(_globalFmodSystem));
        AssetsManager.RegisterDefaultLoader(new FmodEventLoader(_globalFmodSystem));

        // 初始化全局资产
        _globalAssets = new AssetsManager(_folders.Content);

        _audioBuses = new AudioBusControllers(
            new AudioBusController(_globalFmodSystem, "bus:/Music"),
            new AudioBusController(_globalFmodSystem, "bus:/LevelSFX"),
            new AudioBusController(_globalFmodSystem, "bus:/UISFX")
        );

        // 应用已保存的音量，并在音量被修改后重新应用对应的总线
        ApplySfxVolume(_userDataService.Settings.SfxVolume);
        ApplyMusicVolume(_userDataService.Settings.MusicVolume);
        _userDataService.Settings.PropertyChanged += SettingsOnPropertyChanged;

        // 初始化全局音乐管理器
        _musicManager = new MusicManager(this);
        Components.Add(_musicManager);

        // 初始化全局界面管理器
        _globalScreenManager = new ScreenManager(new ScreenFactory(this), this);
        _displayController.AttachScreenManager(_globalScreenManager);
        Components.Add(_globalScreenManager);
        _displayController.MoveWindowToStartupDisplay();

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _globalScreenManager.Forward(typeof(InitializationPage), _gameSession);
    }

    protected override void UnloadContent()
    {
        base.UnloadContent();

        // 先释放音乐实例，再释放 fmod 系统
        _musicManager?.Dispose();
        _globalFmodSystem.release();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _gameSession?.Dispose();
            _shapeBatch?.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void Update(GameTime gameTime)
    {
        _globalFmodSystem.update();
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        base.Draw(gameTime);
    }
}
