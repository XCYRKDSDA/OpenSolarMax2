using Microsoft.Extensions.Configuration;
using Microsoft.Xna.Framework;
using Nine.Assets;
using OpenSolarMax.Ecs.Configuration;
using OpenSolarMax.Game.Modding.UI;

namespace OpenSolarMax.Mods.S2.Components;

[LevelWidget(LevelWidgetPosition.Bottom, 0)]
public sealed class FleetSliderWidget : TrackSlider
{
    // 左边空格抵消右侧百分号，使数字居中
    private const string _percentageFormat = " {0:F0}%";

    public FleetSliderWidget(IAssetsManager assets, IConfiguration configs)
        : base(
            assets,
            new TrackSliderStyle(
                BaseColor: configs.RequireValue<Color>("color"),
                TrackLength: configs.RequireValue<int>("track:length"),
                TrackThickness: configs.RequireValue<int>("track:thickness"),
                LeftTrackAlpha: configs.RequireValue<float>("track:alpha:left"),
                RightTrackAlpha: configs.RequireValue<float>("track:alpha:right"),
                KnotWidth: configs.RequireValue<int>("knot:width"),
                KnotHeight: configs.RequireValue<int>("knot:height"),
                KnotAlpha: configs.RequireValue<float>("knot:alpha"),
                KnotThickness: configs.RequireValue<int>("knot:thickness"),
                TextSize: configs.RequireValue<int>("text:size"),
                TextAlpha: configs.RequireValue<float>("text:alpha"),
                Padding: configs.RequireValue<int>("padding"),
                PercentageFormat: _percentageFormat
            ),
            maximum: 1,
            value: 1
        ) { }

    public float Percentage
    {
        get => Value;
        set => Value = value;
    }
}
