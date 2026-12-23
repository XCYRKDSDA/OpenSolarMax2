using System.Diagnostics;
using Microsoft.Xna.Framework;
using Nine.Screens;

namespace OpenSolarMax.Game.Screens.Transitions;

/// <summary>
/// 在选关界面和游玩界面之间过渡时, 源界面 (选关界面) 的视觉状态
/// </summary>
/// <param name="WorldPreviewRegion">关卡世界预览区域</param>
/// <param name="BackgroundTextureAnchor">滚动背景的纹理锚点</param>
/// <param name="BackgroundAnchorInViewport">滚动背景的视口目标点</param>
internal record GamePlayTransitionSourceState(
    Rectangle WorldPreviewRegion,
    float BackgroundTextureAnchor,
    float BackgroundAnchorInViewport
);

/// <summary>
/// 在选关界面和游玩界面之间过渡时, 目标界面 (游玩界面) 的视觉状态
/// </summary>
/// <param name="WorldRenderRegion">世界渲染区域</param>
/// <param name="WorldSpeed">世界的运行速度</param>
/// <param name="BackgroundTextureAnchor">滚动背景的纹理锚点</param>
/// <param name="BackgroundAnchorInViewport">滚动背景的视口目标点</param>
internal record GamePlayTransitionTargetState(
    Rectangle WorldRenderRegion,
    float WorldSpeed,
    float BackgroundTextureAnchor,
    float BackgroundAnchorInViewport
);

/// <summary>
/// 保证世界渲染区域无缝连续过渡的定时过渡界面
/// </summary>
internal class GamePlayTransitionScreen(
    IVisualConfigurableScreen<GamePlayTransitionSourceState> prevScreen,
    IVisualConfigurableScreen<GamePlayTransitionTargetState> nextScreen,
    IUiServices uiServices
)
    : StatefulTimedFadeInTransitionScreen<
        GamePlayTransitionSourceState,
        GamePlayTransitionTargetState
    >(uiServices.GraphicsDevice, prevScreen, nextScreen, TimeSpan.FromSeconds(_durationS))
{
    private const float _durationS = 1f;

    private float EaseInOut(float x)
    {
        if (x < 0.5)
            return MathF.Pow(x * 2, 3) / 2;
        else
            return MathF.Pow(x * 2 - 2, 3) / 2 + 1;
    }

    protected override (float, float) CalculateAlpha()
    {
        var ratio = EaseInOut(Progress);
        return (1 - ratio, ratio);
    }

    protected override (
        GamePlayTransitionSourceState,
        GamePlayTransitionTargetState
    ) UpdateVisualState(
        GamePlayTransitionSourceState? sourceDefaultState,
        GamePlayTransitionTargetState? targetDefaultState
    )
    {
        Debug.Assert(sourceDefaultState is not null);
        Debug.Assert(targetDefaultState is not null);

        var ratio = EaseInOut(Progress);
        var sourceRegion = sourceDefaultState.WorldPreviewRegion;
        var targetRegion = targetDefaultState.WorldRenderRegion;
        var left = MathF.Round(MathHelper.Lerp(sourceRegion.Left, targetRegion.Left, ratio));
        var top = MathF.Round(MathHelper.Lerp(sourceRegion.Top, targetRegion.Top, ratio));
        var right = MathF.Round(MathHelper.Lerp(sourceRegion.Right, targetRegion.Right, ratio));
        var bottom = MathF.Round(MathHelper.Lerp(sourceRegion.Bottom, targetRegion.Bottom, ratio));
        var region = new Rectangle((int)left, (int)top, (int)(right - left), (int)(bottom - top));

        var simulateSpeed = MathHelper.Lerp(0, targetDefaultState.WorldSpeed, ratio);

        return (
            new GamePlayTransitionSourceState(
                region,
                sourceDefaultState.BackgroundTextureAnchor,
                sourceDefaultState.BackgroundAnchorInViewport
            ),
            new GamePlayTransitionTargetState(
                region,
                simulateSpeed,
                sourceDefaultState.BackgroundTextureAnchor,
                sourceDefaultState.BackgroundAnchorInViewport
            )
        );
    }
}
