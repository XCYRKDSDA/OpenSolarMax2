using System.Runtime.InteropServices;
using System.Windows.Input;
using Arch.Core;
using Arch.Core.Extensions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Nine.Screens;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Level;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Game.Modding.UI;
using OpenSolarMax.Game.Screens.Pages;
using OpenSolarMax.Game.Screens.Transitions;
using OpenSolarMax.Game.Sessions;
using OpenSolarMax.Game.UserData.Progress;

namespace OpenSolarMax.Game.Screens.ViewModels;

internal partial class LevelPlayViewModel : ViewModelBase
{
    private readonly ModSession _modSession;
    private readonly LevelInfo _levelInfo;
    private readonly LevelSession _session;
    private readonly Entity _viewEntity;
    private readonly int _levelIndex;
    private readonly IModLevelProgress _progress;

    /// <summary>
    /// 自动退出是否已触发，保证只退出一次
    /// </summary>
    private bool _autoExitHandled;

    /// <summary>
    /// 通关进度是否已保存，保证只保存一次
    /// </summary>
    private bool _clearProgressSaved;

    [ObservableProperty]
    private bool _paused = false;

    [ObservableProperty]
    private float _simulateSpeed = 1;

    [ObservableProperty]
    private Texture2D _background;

    [ObservableProperty]
    private ICommand _exitCommand;

    [ObservableProperty]
    private ICommand _restartCommand;

    public World World => _session.World;

    public AggregateSystem RenderSystem => _session.RenderSystems;

    public Entity ViewEntity => _viewEntity;

    public LevelPlayViewModel(
        LevelSession session,
        ModSession modSession,
        LevelInfo levelInfo,
        Texture2D background,
        int levelIndex,
        IUiServices uiServices
    )
        : base(uiServices)
    {
        // 记录会话与关卡来源
        _modSession = modSession;
        _levelInfo = levelInfo;
        _session = session;
        _background = background;
        _levelIndex = levelIndex;
        _progress = UiServices.UserData.LevelProgress.Mods[_modSession.ModInfo.FullName];

        _exitCommand = new RelayCommand(OnExit);
        _restartCommand = new RelayCommand(OnRestart);

        // 查找相机
        var viewDesc = new QueryDescription().WithAll<ViewTag>();
        var viewCount = _session.World.CountEntities(in viewDesc);
        if (viewCount > 1)
            throw new Exception("there're more than one view entities in the world!");
        if (viewCount <= 0)
            throw new Exception("there's no view entity in the world!");
        _session.World.GetEntities(in viewDesc, MemoryMarshal.CreateSpan(ref _viewEntity, 1));
    }

    partial void OnPausedChanged(bool value)
    {
        _session.Paused = value;

        // 控制音乐与关卡音效总线
        UiServices.AudioBuses.Music.Paused = value;
        UiServices.AudioBuses.LevelSFX.Paused = value;
    }

    partial void OnSimulateSpeedChanged(float value) => _session.SimulateSpeed = value;

    private void OnExit()
    {
        // 避免在正在过渡时触发过渡
        if (UiServices.ScreenManager.Transitioning)
            return;

        UiServices.ScreenManager.Backward();
    }

    private void OnRestart()
    {
        // 避免在正在过渡或已经开始自动退出时触发过渡
        if (_autoExitHandled || UiServices.ScreenManager.Transitioning)
            return;

        var background = Background;
        var contextTask = Task<object?>.Factory.StartNew(
            () =>
                new LevelPlayPageContext(
                    _modSession.LoadLevel(_levelInfo),
                    _modSession,
                    _levelInfo,
                    background,
                    _levelIndex
                ),
            CancellationToken.None,
            TaskCreationOptions.None,
            UiServices.BackgroundScheduler
        );
        UiServices.ScreenManager.Replace2(
            typeof(LevelPlayPage),
            contextTask,
            typeof(LevelRestartTransitionScreen),
            ExistingTransitionPolicy.Preserve
        );
    }

    public override void OnActivated()
    {
        // 声明了关卡音乐就切换过去，未声明则维持当前曲目
        if (_session.Music is { } music)
            UiServices.Music.Play(music, TimeSpan.FromSeconds(1));

        // 标记最近游玩的关卡
        _progress.LastPlayedLevel = _levelInfo.Name;
    }

    public override void Update(GameTime gameTime)
    {
        _session.Update(gameTime);

        var cleared = _viewEntity.Get<LevelClearState>().Status == ClearStatus.Cleared;
        if (cleared && !_clearProgressSaved)
        {
            // 记录关卡已通关
            _clearProgressSaved = true;
            _progress.ClearedLevels.Add(_levelInfo.Name);
        }

        if (_autoExitHandled || UiServices.ScreenManager.Transitioning)
            return;

        var exiting = false;
        World.Query(
            new QueryDescription().WithAll<LevelLifecycleState>(),
            (ref LevelLifecycleState state) => exiting = state.Phase == LevelPhase.Exiting
        );
        if (!exiting)
            return;

        _autoExitHandled = true;
        var query = cleared
            ? new Dictionary<string, object> { ["reveal"] = _levelIndex + 1 }
            : null;
        UiServices.ScreenManager.Backward(query: query);
    }

    public override void Dispose()
    {
        base.Dispose();
        _session.Dispose();
    }
}
