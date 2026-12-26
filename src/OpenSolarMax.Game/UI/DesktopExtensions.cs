using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;
using OpenSolarMax.Game.Utils;

namespace OpenSolarMax.Game.UI;

internal static class DesktopExtensions
{
    private static Rectangle RoundBounds(Vector2 origin, Vector2 end)
    {
        var left = (int)MathF.Round(origin.X);
        var top = (int)MathF.Round(origin.Y);
        var right = (int)MathF.Round(end.X);
        var bottom = (int)MathF.Round(end.Y);
        return new Rectangle(left, top, right - left, bottom - top);
    }

    /// <summary>
    /// 获取控件在 Desktop 设计坐标系中的外接矩形，并对产生的浮点部分四舍五入。
    /// </summary>
    public static Rectangle GetRoundedActualBoundsInDesktop(this Widget widget)
    {
        var desktop = widget.Desktop;
        var bounds = widget.ActualBounds;
        var origin = desktop.ToLocal(widget.ToGlobal(bounds.Location.ToVector2()));
        var end = desktop.ToLocal(widget.ToGlobal(new Vector2(bounds.Right, bounds.Bottom)));
        return RoundBounds(origin, end);
    }

    /// <summary>
    /// 获取控件在设备像素坐标系中的外接矩形，并对产生的浮点部分四舍五入。
    /// </summary>
    public static Rectangle GetRoundedActualBoundsInDevice(this Widget widget)
    {
        var bounds = widget.ActualBounds;
        var origin = widget.ToGlobal(bounds.Location.ToVector2());
        var end = widget.ToGlobal(new Vector2(bounds.Right, bounds.Bottom));
        return RoundBounds(origin, end);
    }

    /// <summary>
    /// 变换矩形，并对产生的浮点部分四舍五入。
    /// </summary>
    public static Rectangle ApplyRounded(this Transform transform, Rectangle bounds)
    {
        var origin = transform.Apply(bounds.Location.ToVector2());
        var end = transform.Apply(new Vector2(bounds.Right, bounds.Bottom));
        return RoundBounds(origin, end);
    }

    /// <summary>
    /// 把 Desktop 的布局空间设为 UI 设计尺寸，并按 UI 绘制倍率绘制和换算输入坐标。
    /// </summary>
    public static void ApplyUiScale(this Desktop desktop, Point windowSize, float uiScale)
    {
        var designSize = DisplayMetrics.GetUiDesignSize(windowSize, uiScale);
        var drawScale = DisplayMetrics.GetDrawScale(windowSize, uiScale);
        desktop.BoundsFetcher = () => new Rectangle(0, 0, designSize.X, designSize.Y);
        desktop.TransformOrigin = Vector2.Zero;
        desktop.Scale = new Vector2(drawScale);
        desktop.InvalidateLayout();
    }

    /// <summary>
    /// 把 Desktop 的输入快照对齐到当前状态，不向任何控件派发事件。
    /// 界面被压入界面栈闲置期间，其 Desktop 不处理输入，空窗期积攒的滚轮累计量与按键边沿
    /// 会在恢复处理的首帧被算成本次输入；在界面恢复参与合成之前调用本方法，可以把快照
    /// 推进到当前状态、丢弃积压。调用期间键盘焦点会被临时摘除，避免按键边沿落到焦点控件上
    /// </summary>
    public static void RefreshInputSnapshot(this Desktop desktop)
    {
        var focus = desktop.FocusedKeyboardWidget;
        desktop.FocusedKeyboardWidget = null;
        desktop.UpdateInput();
        desktop.FocusedKeyboardWidget = focus;
    }
}
