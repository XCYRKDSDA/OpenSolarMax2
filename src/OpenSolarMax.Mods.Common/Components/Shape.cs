using Apos.Shapes;
using Microsoft.Xna.Framework;
using OneOf;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;

namespace OpenSolarMax.Mods.Common.Components;

[Component]
public struct Shape()
{
    public enum ThicknessAlignment
    {
        Inside,
        Centered,
        Outside,
    }

    public enum TextAlignment
    {
        LeftTop,
        CenterTop,
        RightTop,
        LeftCenter,
        Center,
        RightCenter,
        LeftBottom,
        CenterBottom,
        RightBottom,
    }

    public record Circle(Vector2 Position, float Radius);

    public record Ring(
        Vector2 Position,
        float Radius,
        float Thickness,
        float Offset = 0,
        ThicknessAlignment ThicknessAlignment = ThicknessAlignment.Centered
    );

    public record Arc(
        Vector2 Position,
        float Radius,
        float Thickness,
        float StartAngle,
        float SweepAngle,
        float Offset = 0,
        ThicknessAlignment ThicknessAlignment = ThicknessAlignment.Centered
    );

    public record Line(float StartX, float EndX, float Thickness, float Offset = 0);

    public record Ellipse(
        Vector2 Position,
        float RadiusX,
        float RadiusY,
        float Thickness,
        float Offset = 0,
        ThicknessAlignment ThicknessAlignment = ThicknessAlignment.Centered
    );

    public record Rectangle(
        Vector2 Position,
        Vector2 Size,
        float Thickness,
        float Offset = 0,
        ThicknessAlignment ThicknessAlignment = ThicknessAlignment.Centered
    );

    public record Text(
        Vector2 Position,
        string Content,
        float FontSize,
        ShapeFont Font,
        TextAlignment Alignment = TextAlignment.LeftTop,
        Gradient? Shadow = null,
        Vector2 ShadowOffset = default
    );

    public OneOf<Circle, Ring, Arc, Line, Ellipse, Rectangle, Text> Geometry;

    public Gradient Fill = Color.White;

    public float Alpha = 1.0f;

    public float Scale = 1.0f;

    /// <summary>
    /// 形状的混合模式
    /// </summary>
    public SpriteBlend Blend = SpriteBlend.Alpha;

    /// <summary>
    /// 是否永远直接面向相机
    /// </summary>
    public bool Billboard = true;
}
