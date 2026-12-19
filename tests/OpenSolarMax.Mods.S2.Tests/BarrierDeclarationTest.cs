// 屏障声明聚合与转换
//
// BarrierDeclaration 表示屏障的路径点序列与闭合标志。Aggregate 在声明继承或覆盖时组合字段；
// BarrierDeclarationTranslator 和 BarrierPreviewDeclarationTranslator 在转换阶段分别生成实际屏障描述与预览描述，
// 并校验路径点的数量。
//
// 适用前提：
// - 调用 Aggregate 的 BarrierDeclaration 实例与 newCfg 参数均非空。
// - 调用 ToDescription 时，declaration 参数为非空 BarrierDeclaration。
// - ToDescription 在聚合完成后的最终转换阶段调用。
//
// 行为规格：
// - BarrierDeclaration 的 Points 为 Vector2[]?，Closed 为 bool?。
// - Aggregate 返回新的 BarrierDeclaration，当前声明与 newCfg 均保持原值。
// - newCfg.Points 非 null 时覆盖当前声明的 Points，为 null 时沿用当前声明值；空数组也会覆盖当前声明值。
// - newCfg.Closed 非 null 时覆盖当前声明的 Closed，为 null 时沿用当前声明值；false 也会覆盖当前声明值。
// - 聚合结果中的 Points 与选中的来源数组具有相同的元素内容与顺序。
// - 聚合阶段接受 Points 为 null、空数组、单点或任意几何形状，并返回聚合结果。
// - BarrierDeclarationTranslator.ToDescription 返回 InfiniteZBarrierDescription。
// - BarrierPreviewDeclarationTranslator.ToDescription 返回 BarrierPreviewDescription。
// - 两个转换器都在 Points 为 null 或少于两个点时抛出 ArgumentException，ParamName 为 declaration。
// - 两个转换器读取 declaration.Points 与 declaration.Closed，将 Points 的内容与顺序写入描述的 Points。
// - declaration.Closed 为 null 时，描述的 Closed 为 false；为 true 或 false 时按原值传递。

using Arch.Core;
using Microsoft.Xna.Framework;
using OpenSolarMax.Mods.S2.Concepts;
using OpenSolarMax.Mods.S2.Declarations;

namespace OpenSolarMax.Mods.S2.Tests;

public class BarrierDeclarationTest
{
    public sealed record AggregateCase(
        BarrierDeclaration Current,
        BarrierDeclaration NewConfig,
        Vector2[]? ExpectedCurrentPoints,
        bool? ExpectedCurrentClosed,
        Vector2[]? ExpectedNewPoints,
        bool? ExpectedNewClosed,
        Vector2[]? ExpectedPoints,
        bool? ExpectedClosed
    );

    public sealed record TranslationCase(
        Vector2[] Points,
        bool? Closed,
        Vector2[] ExpectedPoints,
        bool ExpectedClosed
    );

    public sealed record InvalidPointsCase(Vector2[]? Points);

    public static TheoryData<string, AggregateCase> AggregateCases =>
        new()
        {
            {
                "覆盖非空字段并保持输入不变",
                new(
                    new BarrierDeclaration { Points = [new(0, 0), new(10, 0)], Closed = true },
                    new BarrierDeclaration
                    {
                        Points = [new(3, -2), new(-1, 5), new(7, 4)],
                        Closed = false,
                    },
                    [new(0, 0), new(10, 0)],
                    true,
                    [new(3, -2), new(-1, 5), new(7, 4)],
                    false,
                    [new(3, -2), new(-1, 5), new(7, 4)],
                    false
                )
            },
            {
                "用非空字段覆盖未提供的当前字段",
                new(
                    new BarrierDeclaration(),
                    new BarrierDeclaration
                    {
                        Points = [new(3, -2), new(-1, 5), new(7, 4)],
                        Closed = true,
                    },
                    null,
                    null,
                    [new(3, -2), new(-1, 5), new(7, 4)],
                    true,
                    [new(3, -2), new(-1, 5), new(7, 4)],
                    true
                )
            },
            {
                "沿用缺省字段的当前声明值",
                new(
                    new BarrierDeclaration { Points = [new(0, 0), new(10, 0)], Closed = true },
                    new BarrierDeclaration(),
                    [new(0, 0), new(10, 0)],
                    true,
                    null,
                    null,
                    [new(0, 0), new(10, 0)],
                    true
                )
            },
            {
                "用显式闭合标志覆盖当前声明",
                new(
                    new BarrierDeclaration { Points = [new(0, 0), new(10, 0)], Closed = false },
                    new BarrierDeclaration { Closed = true },
                    [new(0, 0), new(10, 0)],
                    false,
                    null,
                    true,
                    [new(0, 0), new(10, 0)],
                    true
                )
            },
            {
                "用空点序列覆盖当前声明",
                new(
                    new BarrierDeclaration { Points = [new(0, 0), new(10, 0)], Closed = true },
                    new BarrierDeclaration { Points = [] },
                    [new(0, 0), new(10, 0)],
                    true,
                    [],
                    null,
                    [],
                    true
                )
            },
            {
                "沿用空点序列的当前声明值",
                new(
                    new BarrierDeclaration { Points = [], Closed = false },
                    new BarrierDeclaration(),
                    [],
                    false,
                    null,
                    null,
                    [],
                    false
                )
            },
            {
                "接受未提供的点序列",
                new(
                    new BarrierDeclaration { Closed = false },
                    new BarrierDeclaration(),
                    null,
                    false,
                    null,
                    null,
                    null,
                    false
                )
            },
            {
                "接受单点路径",
                new(
                    new BarrierDeclaration { Points = [new(2, 3)] },
                    new BarrierDeclaration(),
                    [new(2, 3)],
                    null,
                    null,
                    null,
                    [new(2, 3)],
                    null
                )
            },
            {
                "接受重复点路径",
                new(
                    new BarrierDeclaration { Points = [new(0, 0), new(0, 0)], Closed = true },
                    new BarrierDeclaration(),
                    [new(0, 0), new(0, 0)],
                    true,
                    null,
                    null,
                    [new(0, 0), new(0, 0)],
                    true
                )
            },
            {
                "接受自交路径",
                new(
                    new BarrierDeclaration
                    {
                        Points = [new(0, 0), new(10, 10), new(0, 10), new(10, 0)],
                        Closed = false,
                    },
                    new BarrierDeclaration(),
                    [new(0, 0), new(10, 10), new(0, 10), new(10, 0)],
                    false,
                    null,
                    null,
                    [new(0, 0), new(10, 10), new(0, 10), new(10, 0)],
                    false
                )
            },
        };

    public static TheoryData<string, TranslationCase> TranslationCases =>
        new()
        {
            {
                "默认开口",
                new(
                    [new(3, -2), new(-1, 5), new(7, 4)],
                    null,
                    [new(3, -2), new(-1, 5), new(7, 4)],
                    false
                )
            },
            {
                "保留开口标志",
                new(
                    [new(3, -2), new(-1, 5), new(7, 4)],
                    false,
                    [new(3, -2), new(-1, 5), new(7, 4)],
                    false
                )
            },
            {
                "保留闭合标志",
                new(
                    [new(3, -2), new(-1, 5), new(7, 4)],
                    true,
                    [new(3, -2), new(-1, 5), new(7, 4)],
                    true
                )
            },
            { "保留重复点", new([new(2, 3), new(2, 3)], true, [new(2, 3), new(2, 3)], true) },
            {
                "保留两点顺序并默认开口",
                new([new(2, 3), new(-4, 5)], null, [new(2, 3), new(-4, 5)], false)
            },
        };

    public static TheoryData<string, InvalidPointsCase> InvalidPointsCases =>
        new()
        {
            { "拒绝未提供的点序列", new(null) },
            { "拒绝空点序列", new([]) },
            { "拒绝单点路径", new([new(2, 3)]) },
        };

    [Theory]
    [MemberData(nameof(AggregateCases))]
    public void 组合屏障声明(string _, AggregateCase data)
    {
        // 数据准备阶段，当前声明、新配置与各自期望原值均由用例数据提供。
        var current = data.Current;
        var newCfg = data.NewConfig;

        // 执行被测功能，调用 Aggregate 组合当前声明与新配置。
        var result = current.Aggregate(newCfg);

        // 断言结果与当前声明不是同一实例。
        Assert.NotSame(current, result);
        // 断言结果与新配置不是同一实例。
        Assert.NotSame(newCfg, result);
        // 断言聚合结果保存期望的点序列。
        Assert.Equal(data.ExpectedPoints, result.Points);
        // 断言聚合结果保存期望的闭合标志。
        Assert.Equal(data.ExpectedClosed, result.Closed);
        // 断言当前声明保持期望的点序列。
        Assert.Equal(data.ExpectedCurrentPoints, current.Points);
        // 断言当前声明保持期望的闭合标志。
        Assert.Equal(data.ExpectedCurrentClosed, current.Closed);
        // 断言新配置保持期望的点序列。
        Assert.Equal(data.ExpectedNewPoints, newCfg.Points);
        // 断言新配置保持期望的闭合标志。
        Assert.Equal(data.ExpectedNewClosed, newCfg.Closed);
    }

    [Theory]
    [MemberData(nameof(TranslationCases))]
    public void 生成实际屏障描述(string _, TranslationCase data)
    {
        // 数据准备阶段，按用例给定点序列与闭合标志构造新配置，并通过 Aggregate 生成最终转换阶段的声明。
        // 同时准备实际屏障转换器和空实体字典。
        var declaration = new BarrierDeclaration().Aggregate(
            new BarrierDeclaration { Points = data.Points, Closed = data.Closed }
        );
        var translator = new BarrierDeclarationTranslator();
        var otherEntities = new Dictionary<string, Entity>();

        // 执行被测功能，调用 ToDescription 生成实际屏障描述。
        var description = translator.ToDescription(declaration, otherEntities);

        // 断言返回 InfiniteZBarrierDescription。
        var barrierDescription = Assert.IsType<InfiniteZBarrierDescription>(description);
        // 断言描述保存期望的点序列。
        Assert.Equal(data.ExpectedPoints, barrierDescription.Points);
        // 断言描述保存期望的闭合标志。
        Assert.Equal(data.ExpectedClosed, barrierDescription.Closed);
    }

    [Theory]
    [MemberData(nameof(TranslationCases))]
    public void 生成预览描述(string _, TranslationCase data)
    {
        // 数据准备阶段，按用例给定点序列与闭合标志构造新配置，并通过 Aggregate 生成最终转换阶段的声明。
        // 同时准备预览转换器和空实体字典。
        var declaration = new BarrierDeclaration().Aggregate(
            new BarrierDeclaration { Points = data.Points, Closed = data.Closed }
        );
        var translator = new BarrierPreviewDeclarationTranslator();
        var otherEntities = new Dictionary<string, Entity>();

        // 执行被测功能，调用 ToDescription 生成预览描述。
        var description = translator.ToDescription(declaration, otherEntities);

        // 断言返回 BarrierPreviewDescription。
        var previewDescription = Assert.IsType<BarrierPreviewDescription>(description);
        // 断言描述保存期望的点序列。
        Assert.Equal(data.ExpectedPoints, previewDescription.Points);
        // 断言描述保存期望的闭合标志。
        Assert.Equal(data.ExpectedClosed, previewDescription.Closed);
    }

    [Theory]
    [MemberData(nameof(InvalidPointsCases))]
    public void 拒绝无效路径点数量(string _, InvalidPointsCase data)
    {
        // 数据准备阶段，按用例给定点序列构造新配置，并通过 Aggregate 生成最终转换阶段的声明。
        // 同时准备两个转换器和空实体字典。
        var declaration = new BarrierDeclaration().Aggregate(
            new BarrierDeclaration { Points = data.Points }
        );
        var barrierTranslator = new BarrierDeclarationTranslator();
        var previewTranslator = new BarrierPreviewDeclarationTranslator();
        var otherEntities = new Dictionary<string, Entity>();

        // 执行被测功能，分别调用两个转换器并捕获异常。
        var barrierException = Record.Exception(() =>
            barrierTranslator.ToDescription(declaration, otherEntities)
        );
        var previewException = Record.Exception(() =>
            previewTranslator.ToDescription(declaration, otherEntities)
        );

        // 断言实际屏障转换器抛出 ArgumentException。
        var barrierArgumentException = Assert.IsType<ArgumentException>(barrierException);
        // 断言实际屏障转换器的异常参数名为 declaration。
        Assert.Equal("declaration", barrierArgumentException.ParamName);
        // 断言预览转换器抛出 ArgumentException。
        var previewArgumentException = Assert.IsType<ArgumentException>(previewException);
        // 断言预览转换器的异常参数名为 declaration。
        Assert.Equal("declaration", previewArgumentException.ParamName);
    }
}
