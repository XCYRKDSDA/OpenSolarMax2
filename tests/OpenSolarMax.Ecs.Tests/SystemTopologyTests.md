# 系统拓扑排序

模组用特性声明系统的阶段（Update / LateUpdate / Reactive）、组件读写、显式先后与优先级。 SystemsTopology 把这些声明烘焙成有序的系统集合，交由执行框架按序运行。

## 行为规格

- 显式 ExecuteBefore / ExecuteAfter 决定系统先后。
- 同一组件的写者先于读者（ReadPrev 先于 Tick/Calc，ReadCurr 后于 Tick/Calc）。
- Priority 数值较小的系统排在前面。
- LateUpdate 中声明 DelayedCalc 的系统及其上游归入 LateUpdate1，其余归入 LateUpdate2。
- Reactive 系统单独归类，不参与 Update 与 LateUpdate 排序。
- 系统顺序约束成环时拒绝排序。
- 系统声明非法时拒绝排序。

## 测试方法

用例数据提供一组桩系统声明（名字、接口、特性片段）与期望排序结果。测试用 Scriban 模板把声明渲染成完整 C# 源码，运行时编译进可回收的程序集得到系统类型集合，再调用 SystemsTopology.BakeSortedSystemTypes 做拓扑排序。排序用例断言 Update、LateUpdate1、LateUpdate2、Reactive 四个有序数组与期望一致；异常用例断言排序过程抛出异常。期望顺序为字面数据，独立于被测实现。

## 测试用例

### 正确排序合法声明

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| 按显式ExecuteBefore排序 | A 声明先于 B（共同写入 C1），B 没有顺序声明 | Update 顺序为 A、B |
| 按显式ExecuteAfter排序 | A 声明后于 B（共同写入 C1） | Update 顺序为 B、A |
| 按组件读写关系排序 | A 读取上一帧 C1（ReadPrev），B 写入 C1（Tick） | Update 顺序为 A、B |
| 按ReadCurr后于写者排序 | A 写入 C1（Calc），B 读取当前帧 C1（ReadCurr） | LateUpdate2 顺序为 A、B |
| 按Priority数值排序 | A 优先级 0，B 优先级 1，共同写入 C1 | Update 顺序为 A、B |
| 按DelayedCalc拆分LateUpdate | D 声明 DelayedCalc，U 是 D 的上游（共同写入 C1），V 写入 C2 且没有延迟 | LateUpdate1 为 U、D，LateUpdate2 为 V |
| 单独归类响应式系统 | A 为积分系统，R 为响应式系统 | Update 为 A，Reactive 为 R |

### 拒绝非法声明

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| 拒绝成环的顺序约束 | A 声明先于 B，B 又声明先于 A | 排序抛出异常 |
| 拒绝接口与阶段不符的声明 | ICalcSystem 接口却声明 Update 阶段与 Tick | 排序抛出异常 |
