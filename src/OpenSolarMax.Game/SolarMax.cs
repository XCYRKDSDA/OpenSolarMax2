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
using OpenSolarMax.Game.Platform;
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
    // 是否已调用 Initialize
    private bool _initialized;

    private readonly GraphicsDeviceManager _graphics;

    private float _uiScale = 1f;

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
        var initialWindowSize = new Point(1920, 1080);
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = initialWindowSize.X,
            PreferredBackBufferHeight = initialWindowSize.Y,
            PreferMultiSampling = true,
        };
        _graphics.PreparingDeviceSettings += PreparingDeviceSettings;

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

    private Point ReadWindowSize()
    {
        var pp = GraphicsDevice.PresentationParameters;
        return new Point(pp.BackBufferWidth, pp.BackBufferHeight);
    }

    private void UpdateWindowSize()
    {
        var currentSize = _globalScreenManager.WindowSize;
        var pp = GraphicsDevice.PresentationParameters;
        if (currentSize.X == pp.BackBufferWidth && currentSize.Y == pp.BackBufferHeight)
            return;

        // 窗口尺寸更新后通知屏幕体系，确保页面拿到最新尺寸。
        _globalScreenManager.WindowSize = ReadWindowSize();
    }

    private void UpdateWindowMinimumSize()
    {
        var minimumSize = DisplayMetrics.GetMinimumWindowSize(_uiScale);
        SdlWindow.SetMinimumSize(Window.Handle, minimumSize.X, minimumSize.Y);

        var windowSize = ReadWindowSize();
        if (windowSize.X >= minimumSize.X && windowSize.Y >= minimumSize.Y)
            return;

        _graphics.PreferredBackBufferWidth = Math.Max(windowSize.X, minimumSize.X);
        _graphics.PreferredBackBufferHeight = Math.Max(windowSize.Y, minimumSize.Y);
        _graphics.ApplyChanges();
        UpdateWindowSize();
    }

    /// <summary>
    /// 运行时 UI 缩放选项，默认 1.0。
    /// </summary>
    public float UiScale
    {
        get => _uiScale;
        set
        {
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_uiScale == value)
                return;

            // 在初始化之前只记录，不设置窗口，不触发回调
            _uiScale = value;
            if (!_initialized)
                return;

            UpdateWindowMinimumSize();

            UiScaleChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? UiScaleChanged;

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

        // 初始化目录
        _envs = new Envs();
        _paths = new Paths();
        _folders = new Folders(_envs, _paths);

        // 初始化用户数据服务
        _userDataService = new UserDataService(new LevelProgressService(_folders));

        // 初始化模组管理器
        _gameSession = new GameSession(this);

        // 初始化窗口尺寸与渲染资源
        var windowSize = ReadWindowSize();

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

        // 初始化全局音乐管理器
        _musicManager = new MusicManager(this);
        Components.Add(_musicManager);

        // 初始化全局界面管理器
        _globalScreenManager = new ScreenManager(new ScreenFactory(this), this);
        _globalScreenManager.WindowSize = windowSize;
        Components.Add(_globalScreenManager);

        base.Initialize();
        _initialized = true;

        // SDL 最小客户区直接限制窗口拖动，缩放过程由 SDL 管理窗口尺寸。
        UpdateWindowMinimumSize();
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
        UpdateWindowSize();
        _globalFmodSystem.update();
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        base.Draw(gameTime);
    }
}
