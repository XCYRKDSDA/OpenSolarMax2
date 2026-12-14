using Apos.Shapes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace OpenSolarMax.Game.UI;

/// <summary>
/// 暂停覆盖层。独立于 Desktop 绘制全屏半透明遮罩与提示文字，并自行读取鼠标以判断点击恢复。
/// </summary>
internal sealed class PauseOverlay(ShapeFont font)
{
    private MouseState? _lastMouseState;
    private bool _wasClicked;

    public bool WasClicked => _wasClicked;

    /// <summary>
    /// 读取一帧鼠标状态。首次调用只记录状态，此后在左键由按下变为抬起时记录一次点击，与原版 S2 的 click 一致。
    /// </summary>
    public void UpdateInput()
    {
        var state = Mouse.GetState();
        _wasClicked =
            _lastMouseState is { LeftButton: ButtonState.Pressed }
            && state.LeftButton == ButtonState.Released;
        _lastMouseState = state;
    }

    /// <summary>
    /// 重置点击判断状态。下一次 <see cref="UpdateInput"/> 只记录状态，不产生点击。
    /// </summary>
    public void ResetInput()
    {
        _lastMouseState = null;
        _wasClicked = false;
    }

    public void Draw(GraphicsDevice graphicsDevice, ShapeBatch batch)
    {
        var viewport = graphicsDevice.Viewport;
        batch.Begin();
        batch.FillRectangle(
            Vector2.Zero,
            new Vector2(viewport.Width, viewport.Height),
            new Color(0, 0, 0, 128)
        );
        const string text = "GAME PAUSED";
        // S2 的暂停文字是 331×25 位图，按 fullScreenWidth/1024*0.5 缩放，
        // 显示宽度 = 331 * 屏宽 / 2048。按视口宽取目标宽度，再标定字号使文字宽度与之相等。
        var targetWidth = 331f / 2048f * viewport.Width;
        const float probeSize = 100f;
        var fontSize = probeSize * targetWidth / font.MeasureString(text, probeSize).X;
        var textSize = font.MeasureString(text, fontSize);
        batch.DrawString(
            font,
            text,
            new Vector2(viewport.Width / 2f, viewport.Height / 2f),
            fontSize,
            Color.White,
            rotation: 0f,
            origin: textSize / 2f
        );
        batch.End();
    }
}
