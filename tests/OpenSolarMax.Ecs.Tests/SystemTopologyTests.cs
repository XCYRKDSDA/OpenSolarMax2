// 系统拓扑排序
//
// 模组用特性声明系统的阶段（Update / LateUpdate / Reactive）、组件读写、显式先后与优先级。
// SystemsTopology 把这些声明烘焙成有序的系统集合，以便执行框架按序运行。
//
// - 显式 ExecuteBefore / ExecuteAfter 决定系统先后。
// - 同一组件的写者先于读者（ReadPrev 先于 Tick/Calc，ReadCurr 后于 Tick/Calc）。
// - Priority 数值小的系统排在前面。
// - LateUpdate 中声明 DelayedCalc 的系统及其上游归入 LateUpdate1，其余归入 LateUpdate2。
// - Reactive 系统单独归类，不参与 Update 与 LateUpdate 排序。
// - 系统顺序约束成环时拒绝排序。
// - 系统声明非法时拒绝排序。

using OpenSolarMax.Ecs.Systems;

namespace OpenSolarMax.Ecs.Tests;

public class SystemTopologyTests
{
    /// <summary>
    /// 一个桩系统的声明数据包含名字、接口名与特性片段列表。
    /// 接口与特性各自独立给出；特性片段是不带方括号的源码文本，例如 Update、Tick(typeof(C1))。
    /// </summary>
    public sealed record SystemSpec(string Name, string Interface, string[] Attributes);

    /// <summary>
    /// 期望的排序结果由四个有序数组分别对应 Update、LateUpdate1、LateUpdate2、Reactive，缺省为空。
    /// </summary>
    public sealed record ExpectedOrder(
        string[]? Update = null,
        string[]? LateUpdate1 = null,
        string[]? LateUpdate2 = null,
        string[]? Reactive = null
    );

    /// <summary>
    /// 排序用例携带一组系统声明与期望的排序结果。
    /// </summary>
    public static TheoryData<string, SystemSpec[], ExpectedOrder> Cases =>
        new()
        {
            {
                "按显式ExecuteBefore排序",
                new SystemSpec[]
                {
                    new(
                        "A",
                        "ITickSystem",
                        [
                            "Update",
                            "Tick(typeof(C1))",
                            "ExecuteBefore(typeof(B), \"A先于B\", typeof(C1))",
                        ]
                    ),
                    new("B", "ITickSystem", ["Update", "Tick(typeof(C1))"]),
                },
                new ExpectedOrder(Update: ["A", "B"])
            },
            {
                "按显式ExecuteAfter排序",
                new SystemSpec[]
                {
                    new(
                        "A",
                        "ITickSystem",
                        [
                            "Update",
                            "Tick(typeof(C1))",
                            "ExecuteAfter(typeof(B), \"A后于B\", typeof(C1))",
                        ]
                    ),
                    new("B", "ITickSystem", ["Update", "Tick(typeof(C1))"]),
                },
                new ExpectedOrder(Update: ["B", "A"])
            },
            {
                "按组件读写关系排序",
                new SystemSpec[]
                {
                    new("A", "ITickSystem", ["Update", "ReadPrev(typeof(C1))"]),
                    new("B", "ITickSystem", ["Update", "Tick(typeof(C1))"]),
                },
                new ExpectedOrder(Update: ["A", "B"])
            },
            {
                "按ReadCurr后于写者排序",
                new SystemSpec[]
                {
                    new("A", "ICalcSystem", ["LateUpdate", "Calc(typeof(C1))"]),
                    new("B", "ICalcSystem", ["LateUpdate", "ReadCurr(typeof(C1))"]),
                },
                new ExpectedOrder(LateUpdate2: ["A", "B"])
            },
            {
                "按Priority数值排序",
                new SystemSpec[]
                {
                    new("A", "ITickSystem", ["Update", "Tick(typeof(C1))", "Priority(0)"]),
                    new("B", "ITickSystem", ["Update", "Tick(typeof(C1))", "Priority(1)"]),
                },
                new ExpectedOrder(Update: ["A", "B"])
            },
            {
                "按DelayedCalc拆分LateUpdate",
                new SystemSpec[]
                {
                    new(
                        "U",
                        "ICalcSystem",
                        [
                            "LateUpdate",
                            "Calc(typeof(C1))",
                            "ExecuteBefore(typeof(D), \"U是D上游\", typeof(C1))",
                        ]
                    ),
                    new(
                        "D",
                        "IDelayedCalcSystem",
                        ["LateUpdate", "DelayedCalc", "Calc(typeof(C1))"]
                    ),
                    new("V", "ICalcSystem", ["LateUpdate", "Calc(typeof(C2))"]),
                },
                new ExpectedOrder(LateUpdate1: ["U", "D"], LateUpdate2: ["V"])
            },
            {
                "单独归类响应式系统",
                new SystemSpec[]
                {
                    new("A", "ITickSystem", ["Update", "Tick(typeof(C1))"]),
                    new("R", "IReactiveSystem", ["Reactive"]),
                },
                new ExpectedOrder(Update: ["A"], Reactive: ["R"])
            },
        };

    /// <summary>
    /// 异常用例提供一组非法的系统声明，烘焙排序时拒绝。
    /// </summary>
    public static TheoryData<string, SystemSpec[]> ExceptionCases =>
        new()
        {
            {
                "拒绝成环的顺序约束",
                new SystemSpec[]
                {
                    new(
                        "A",
                        "ITickSystem",
                        [
                            "Update",
                            "Tick(typeof(C1))",
                            "ExecuteBefore(typeof(B), \"A先于B\", typeof(C1))",
                        ]
                    ),
                    new(
                        "B",
                        "ITickSystem",
                        [
                            "Update",
                            "Tick(typeof(C1))",
                            "ExecuteBefore(typeof(A), \"B先于A\", typeof(C1))",
                        ]
                    ),
                }
            },
            {
                "拒绝接口与阶段不符的声明",
                new SystemSpec[] { new("A", "ICalcSystem", ["Update", "Tick(typeof(C1))"]) }
            },
        };

    [Theory]
    [MemberData(nameof(Cases))]
    public void 按声明排序系统(string caseName, SystemSpec[] systems, ExpectedOrder expected)
    {
        // 数据准备阶段，用例数据提供一组桩系统声明与期望排序结果；先把桩系统渲染并编译成类型集合。
        var types = StubSystemCompiler.CompileSystemTypes(systems);
        // 执行被测功能，调用 SystemsTopology.BakeSortedSystemTypes 对系统类型集合做拓扑排序。
        var sorted = SystemsTopology.BakeSortedSystemTypes(types);

        // 断言积分阶段的系统顺序与期望一致。
        Assert.Equal(expected.Update ?? [], sorted.UpdateSystems.Select(t => t.Name));
        // 断言随动第一阶段的系统顺序与期望一致。
        Assert.Equal(expected.LateUpdate1 ?? [], sorted.LateUpdate1Systems.Select(t => t.Name));
        // 断言随动第二阶段的系统顺序与期望一致。
        Assert.Equal(expected.LateUpdate2 ?? [], sorted.LateUpdate2Systems.Select(t => t.Name));
        // 断言响应式系统的归类与期望一致。
        Assert.Equal(expected.Reactive ?? [], sorted.ReactiveSystems.Select(t => t.Name));
    }

    [Theory]
    [MemberData(nameof(ExceptionCases))]
    public void 拒绝非法的系统声明(string caseName, SystemSpec[] systems)
    {
        // 数据准备阶段，用例数据提供一组非法的桩系统声明；先把桩系统渲染并编译成类型集合。
        var types = StubSystemCompiler.CompileSystemTypes(systems);
        // 执行被测功能，对非法声明的类型集合调用拓扑排序。
        // 断言排序过程抛出异常，拒绝非法的系统声明。
        Assert.ThrowsAny<Exception>(() => SystemsTopology.BakeSortedSystemTypes(types));
    }
}
