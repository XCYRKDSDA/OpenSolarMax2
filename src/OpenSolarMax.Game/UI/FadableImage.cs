using System.ComponentModel;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace OpenSolarMax.Game.UI;

public class FadableImage : Widget
{
    /// <summary>
    /// 本控件只负责绘制，不处理输入，按下交给叠放顺序在后的控件
    /// </summary>
    public override bool InputFallsThrough(Point localPos) => true;

    private IFadableImage? _image;

    [Category("Appearance")]
    public IFadableImage? Renderable
    {
        get => _image;
        set
        {
            if (value == _image)
                return;
            _image = value;
            InvalidateMeasure();
        }
    }

    [Category("Appearance")]
    [DefaultValue("#FFFFFFFF")]
    public Color Color { get; set; } = Color.White;

    [Category("Behavior")]
    [DefaultValue(ImageStretch.Uniform)]
    public ImageStretch Stretch { get; set; } = ImageStretch.Uniform;

    public float FadeIn { get; set; }

    protected override Point InternalMeasure(Point availableSize)
    {
        var size = _image?.Size ?? Point.Zero;
        if (size.X < 0 || size.Y < 0)
            size = availableSize;
        return size;
    }

    public override void InternalRender(RenderContext context)
    {
        if (Renderable is null)
            return;

        var bounds = ActualBounds;

        if (
            (_image!.Size.X > 0 && _image!.Size.Y > 0)
            && Stretch is ImageStretch.Uniform or ImageStretch.UniformToFill
        )
        {
            var aspect = (float)Renderable.Size.X / Renderable.Size.Y;
            var actualAspect = (float)ActualBounds.Width / ActualBounds.Height;
            var fill = Stretch is ImageStretch.UniformToFill;
            var wider = aspect < actualAspect;
            if ((!fill && wider) || (fill && !wider))
            {
                bounds.Width = (int)(aspect * ActualBounds.Height);
                bounds.X += (ActualBounds.Width - bounds.Width) / 2;
            }
            else
            {
                bounds.Height = (int)(1 / aspect * ActualBounds.Width);
                bounds.Y += (ActualBounds.Height - bounds.Height) / 2;
            }
        }

        Renderable.Draw(context, bounds, Color, FadeIn);
    }

    protected override void CopyFrom(Widget w)
    {
        base.CopyFrom(w);

        var image = (FadableImage)w;

        Renderable = image.Renderable;
        Color = image.Color;
        Stretch = image.Stretch;
        FadeIn = image.FadeIn;
    }
}
