using Apos.Shapes;
using Microsoft.Xna.Framework;
using OpenSolarMax.Mods.Common.Components;

namespace OpenSolarMax.Mods.Common.Graphics;

internal static class ShapeBatchRenderer
{
    private static bool TryGetActualBorder(
        float border,
        float thickness,
        Shape.ThicknessAlignment thicknessAlignment,
        out float actualBorder
    )
    {
        actualBorder = thicknessAlignment switch
        {
            Shape.ThicknessAlignment.Inside => border - thickness / 2,
            Shape.ThicknessAlignment.Outside => border + thickness / 2,
            _ => border,
        };

        return actualBorder > 0;
    }

    private static float AdjustBorderRadius(
        float radius,
        float thickness,
        Shape.ThicknessAlignment borderAlignment
    ) =>
        borderAlignment switch
        {
            Shape.ThicknessAlignment.Inside => radius,
            Shape.ThicknessAlignment.Outside => radius + thickness,
            _ => radius + thickness / 2,
        };

    private static DashStyle ScaleDash(DashStyle dash, float scale) =>
        dash.Size > 0 || dash.Spacing > 0
            ? new DashStyle(
                dash.Size * scale,
                dash.Spacing * scale,
                dash.Offset,
                dash.Cap,
                dash.Snap
            )
            : dash;

    private static Color Unpremultiply(Color color)
    {
        // Shape 的颜色使用预乘 Alpha；Apos 要求非预乘颜色，按颜色自身的 Alpha 还原 RGB。
        var colorAlpha = color.A / 255f;

        return color.A > 0
            ? new Color(
                (byte)Math.Min(255f, color.R / colorAlpha),
                (byte)Math.Min(255f, color.G / colorAlpha),
                (byte)Math.Min(255f, color.B / colorAlpha),
                color.A
            )
            : color;
    }

    private static Color MultiplyAlpha(Color color, float multiplier) =>
        new(color.R, color.G, color.B, (byte)Math.Clamp(color.A * multiplier, 0, 255));

    private static Gradient TransformGradient(Gradient gradient, in Matrix localToScreen)
    {
        if (gradient.S == Gradient.Shape.None)
            return gradient;

        var result = gradient;
        result.AXY = Vector2.Transform(gradient.AXY, localToScreen);
        result.BXY = Vector2.Transform(gradient.BXY, localToScreen);
        result.IsLocal = false;

        return result;
    }

    private static Gradient PrepareGradient(Gradient gradient, in Matrix localToScreen, float alpha)
    {
        var result = TransformGradient(gradient, localToScreen);
        result.AC = MultiplyAlpha(Unpremultiply(result.AC), alpha);
        result.BC = MultiplyAlpha(Unpremultiply(result.BC), alpha);

        return result;
    }

    private static void DrawCircle(
        ShapeBatch batch,
        in Shape.Circle circle,
        in Matrix localToScreen,
        Vector2 scale,
        float shapeScale,
        Gradient fill,
        Gradient border,
        float borderThickness,
        float borderOffset,
        Shape.ThicknessAlignment borderAlignment,
        DashStyle dash
    )
    {
        var thickness = borderThickness * shapeScale;
        var radiusScale = MathF.Sqrt(scale.X * scale.Y);
        var radius = AdjustBorderRadius(
            circle.Radius * radiusScale + borderOffset,
            thickness,
            borderAlignment
        );

        if (radius <= 0)
            return;

        var axis = Vector2.TransformNormal(Vector2.UnitX, localToScreen);
        var rotation = MathF.Atan2(axis.Y, axis.X);

        batch.DrawCircle(
            Vector2.Transform(circle.Position, localToScreen),
            radius,
            fill,
            border,
            thickness,
            rotation,
            dash: dash
        );
    }

    private static void DrawArc(
        ShapeBatch batch,
        in Shape.Arc arc,
        in Matrix localToScreen,
        Vector2 scale,
        float shapeScale,
        Gradient border,
        float borderThickness,
        float borderOffset,
        Shape.ThicknessAlignment borderAlignment,
        DashStyle dash
    )
    {
        var thickness = borderThickness * shapeScale;
        var radiusScale = MathF.Sqrt(scale.X * scale.Y);

        if (
            !TryGetActualBorder(
                arc.Radius * radiusScale + borderOffset,
                thickness,
                borderAlignment,
                out var actualBorder
            )
        )
            return;

        // 圆弧的角度定义在局部空间，需要随相似变换一起旋转；若变换含镜像，角度方向也会反转。
        var axisX = Vector2.TransformNormal(Vector2.UnitX, localToScreen);
        var axisY = Vector2.TransformNormal(Vector2.UnitY, localToScreen);
        var rotation = MathF.Atan2(axisX.Y, axisX.X);
        var direction = axisX.X * axisY.Y - axisX.Y * axisY.X < 0 ? -1f : 1f;
        var startAngle = rotation + direction * arc.StartAngle;
        var endAngle = rotation + direction * (arc.StartAngle + arc.SweepAngle);

        batch.FillRing(
            Vector2.Transform(arc.Position, localToScreen),
            startAngle,
            endAngle,
            actualBorder,
            thickness / 2,
            border,
            dash: dash
        );
    }

    private static void DrawLine(
        ShapeBatch batch,
        in Shape.Line line,
        in Matrix localToScreen,
        float shapeScale,
        Gradient border,
        float borderThickness,
        DashStyle dash
    )
    {
        var head = Vector2.Transform(new Vector2(line.StartX, 0), localToScreen);
        var tail = Vector2.Transform(new Vector2(line.EndX, 0), localToScreen);

        batch.FillPath(
            [head, tail],
            borderThickness * shapeScale / 2,
            border,
            cap: PathCap.Butt,
            dash: dash
        );
    }

    private static void DrawEllipse(
        ShapeBatch batch,
        in Shape.Ellipse ellipse,
        in Matrix localToScreen,
        Vector2 scale,
        float shapeScale,
        Gradient fill,
        Gradient border,
        float borderThickness,
        float borderOffset,
        Shape.ThicknessAlignment borderAlignment,
        DashStyle dash
    )
    {
        var thickness = borderThickness * shapeScale;
        var radiusX = AdjustBorderRadius(
            ellipse.RadiusX * scale.X + borderOffset,
            thickness,
            borderAlignment
        );
        var radiusY = AdjustBorderRadius(
            ellipse.RadiusY * scale.Y + borderOffset,
            thickness,
            borderAlignment
        );

        if (radiusX <= 0 || radiusY <= 0)
            return;

        var axis = Vector2.TransformNormal(Vector2.UnitX, localToScreen);
        var rotation = MathF.Atan2(axis.Y, axis.X);

        batch.DrawEllipse(
            Vector2.Transform(ellipse.Position, localToScreen),
            radiusX,
            radiusY,
            fill,
            border,
            thickness,
            rotation,
            dash: dash
        );
    }

    private static void DrawRectangle(
        ShapeBatch batch,
        in Shape.Rectangle rectangle,
        in Matrix localToScreen,
        Vector2 scale,
        float shapeScale,
        Gradient fill,
        Gradient border,
        float borderThickness,
        float borderOffset,
        Shape.ThicknessAlignment borderAlignment,
        DashStyle dash
    )
    {
        var thickness = borderThickness * shapeScale;
        var sizeInScreen = rectangle.Size * scale;

        sizeInScreen += borderAlignment switch
        {
            Shape.ThicknessAlignment.Inside => Vector2.Zero,
            Shape.ThicknessAlignment.Outside => new Vector2(thickness * 2),
            _ => new Vector2(thickness),
        };

        sizeInScreen += new Vector2(borderOffset * 2);

        if (sizeInScreen.X <= 0 || sizeInScreen.Y <= 0)
            return;

        var center = Vector2.Transform(rectangle.Position + rectangle.Size / 2, localToScreen);
        var axis = Vector2.TransformNormal(Vector2.UnitX, localToScreen);
        var rotation = MathF.Atan2(axis.Y, axis.X);

        batch.DrawRectangle(
            center - sizeInScreen / 2,
            sizeInScreen,
            fill,
            border,
            thickness,
            default(CornerRadii),
            rotation,
            dash: dash
        );
    }

    private static void DrawText(
        ShapeBatch batch,
        in Shape.Text text,
        in Matrix localToScreen,
        float shapeScale,
        Gradient fill,
        Gradient? shadow
    )
    {
        var position = Vector2.Transform(text.Position, localToScreen);
        var fontSize = text.FontSize * shapeScale;
        var size = text.Font.MeasureString(text.Content, fontSize);
        var axisX = Vector2.TransformNormal(Vector2.UnitX, localToScreen);
        var axisY = Vector2.TransformNormal(Vector2.UnitY, localToScreen);
        var rotation = MathF.Atan2(axisX.Y, axisX.X);
        var anchor = text.Alignment switch
        {
            Shape.TextAlignment.LeftTop => new Vector2(0, 0),
            Shape.TextAlignment.CenterTop => new Vector2(0.5f, 0),
            Shape.TextAlignment.RightTop => new Vector2(1, 0),
            Shape.TextAlignment.LeftCenter => new Vector2(0, 0.5f),
            Shape.TextAlignment.Center => new Vector2(0.5f, 0.5f),
            Shape.TextAlignment.RightCenter => new Vector2(1, 0.5f),
            Shape.TextAlignment.LeftBottom => new Vector2(0, 1),
            Shape.TextAlignment.CenterBottom => new Vector2(0.5f, 1),
            Shape.TextAlignment.RightBottom => new Vector2(1, 1),
            _ => Vector2.Zero,
        };

        var origin = size * anchor;
        var shadowOffset =
            (
                text.ShadowOffset.X * Vector2.Normalize(axisX)
                + text.ShadowOffset.Y * Vector2.Normalize(axisY)
            ) * shapeScale;

        if (shadow is { } shadowFill)
            batch.DrawString(
                text.Font,
                text.Content,
                position + shadowOffset,
                fontSize,
                shadowFill,
                rotation,
                origin
            );

        batch.DrawString(text.Font, text.Content, position, fontSize, fill, rotation, origin);
    }

    public static void DrawEntity(
        ShapeBatch batch,
        in Shape shape,
        in Matrix localToScreen,
        Vector2 geometryScale,
        float shapeScale,
        float opacity = 1
    )
    {
        var alpha = shape.Alpha * opacity;
        var fill = PrepareGradient(shape.Fill, localToScreen, alpha);
        var border = PrepareGradient(shape.Border, localToScreen, alpha);
        var matrix = localToScreen;
        var borderThickness = shape.BorderThickness;
        var borderOffset = shape.BorderOffset * shapeScale;
        var borderAlignment = shape.BorderAlignment;
        var dash = ScaleDash(shape.Dash, shapeScale);

        shape.Geometry.Switch(
            circle =>
                DrawCircle(
                    batch,
                    in circle,
                    in matrix,
                    geometryScale,
                    shapeScale,
                    fill,
                    border,
                    borderThickness,
                    borderOffset,
                    borderAlignment,
                    dash
                ),
            arc =>
                DrawArc(
                    batch,
                    in arc,
                    in matrix,
                    geometryScale,
                    shapeScale,
                    border,
                    borderThickness,
                    borderOffset,
                    borderAlignment,
                    dash
                ),
            line => DrawLine(batch, in line, in matrix, shapeScale, border, borderThickness, dash),
            ellipse =>
                DrawEllipse(
                    batch,
                    in ellipse,
                    in matrix,
                    geometryScale,
                    shapeScale,
                    fill,
                    border,
                    borderThickness,
                    borderOffset,
                    borderAlignment,
                    dash
                ),
            rect =>
                DrawRectangle(
                    batch,
                    in rect,
                    in matrix,
                    geometryScale,
                    shapeScale,
                    fill,
                    border,
                    borderThickness,
                    borderOffset,
                    borderAlignment,
                    dash
                ),
            text =>
                DrawText(
                    batch,
                    in text,
                    in matrix,
                    shapeScale,
                    fill,
                    text.Shadow is { } shadow ? PrepareGradient(shadow, matrix, alpha) : null
                )
        );
    }
}
