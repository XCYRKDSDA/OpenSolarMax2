# 屏障声明聚合与转换

`BarrierDeclaration` 表示屏障的路径点序列与闭合标志。`Aggregate` 在声明继承或覆盖时组合字段；`BarrierDeclarationTranslator` 和 `BarrierPreviewDeclarationTranslator` 在转换阶段分别生成实际屏障描述与预览描述，并校验路径点的数量。

## 适用前提

- 调用 `Aggregate` 的 `BarrierDeclaration` 实例与 `newCfg` 参数均非空。
- 调用 `ToDescription` 时，`declaration` 参数为非空 `BarrierDeclaration`。
- `ToDescription` 在聚合完成后的最终转换阶段调用。

## 行为规格

- `BarrierDeclaration` 的 `Points` 为 `Vector2[]?`，`Closed` 为 `bool?`。
- `Aggregate` 返回新的 `BarrierDeclaration`，当前声明与 `newCfg` 均保留原值。
- `newCfg.Points` 非 `null` 时覆盖当前声明的 `Points`，为 `null` 时沿用当前声明值；空数组也会覆盖当前声明值。
- `newCfg.Closed` 非 `null` 时覆盖当前声明的 `Closed`，为 `null` 时沿用当前声明值；`false` 也会覆盖当前声明值。
- 聚合结果中的 `Points` 与选中的来源数组具有相同的元素内容与顺序。
- 聚合阶段接受 `Points` 为 `null`、空数组、单点或任意几何形状，并返回聚合结果。
- `BarrierDeclarationTranslator.ToDescription` 返回 `InfiniteZBarrierDescription`。
- `BarrierPreviewDeclarationTranslator.ToDescription` 返回 `BarrierPreviewDescription`。
- 两个转换器都在 `Points` 为 `null` 或少于两个点时抛出 `ArgumentException`，`ParamName` 为 `declaration`。
- 两个转换器读取 `declaration.Points` 与 `declaration.Closed`，将 `Points` 的内容与顺序写入描述的 `Points`。
- `declaration.Closed` 为 `null` 时，描述的 `Closed` 为 `false`；为 `true` 或 `false` 时按原值传递。

## 测试方法

测试调用 `BarrierDeclaration.Aggregate`、`BarrierDeclarationTranslator.ToDescription` 与 `BarrierPreviewDeclarationTranslator.ToDescription`。聚合用例使用固定坐标构造当前声明与新配置；转换用例使用空字典作为 `otherEntities`，分别实例化两个转换器。

聚合用例使用一个数据驱动测试，覆盖字段覆盖、字段回退、闭合标志覆盖与回退、路径形态接受和输入原值。每条聚合用例都核对返回新对象、当前声明与新配置保留原值。转换成功用例由实际屏障与预览两个数据驱动测试共用同一组行为用例数据，由测试方法名区分具体转换器。路径点数异常使用一个数据驱动测试，同时核对两个转换器。聚合用例核对结果字段；转换用例核对描述类型、`Points` 序列与 `Closed`；异常用例核对 `ArgumentException` 与 `ParamName`。`Points` 的期望值使用独立构造的固定坐标序列。

## 测试用例

### 声明聚合

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| 覆盖非空字段并保持输入不变 | 当前声明点序列为 `(0,0)`、`(10,0)`，`Closed = true`；新配置点序列为 `(3,-2)`、`(-1,5)`、`(7,4)`，`Closed = false` | 返回新对象；结果点序列为 `(3,-2)`、`(-1,5)`、`(7,4)`，`Closed = false`；当前声明与新配置均保持原值 |
| 用非空字段覆盖未提供的当前字段 | 当前声明 `Points = null`、`Closed = null`；新配置点序列为 `(3,-2)`、`(-1,5)`、`(7,4)`，`Closed = true` | 返回新对象；结果点序列为 `(3,-2)`、`(-1,5)`、`(7,4)`，`Closed = true`；当前声明与新配置均保持原值 |
| 沿用缺省字段的当前声明值 | 当前声明点序列为 `(0,0)`、`(10,0)`，`Closed = true`；新配置 `Points = null`、`Closed = null` | 返回新对象；结果点序列为 `(0,0)`、`(10,0)`，`Closed = true`；当前声明与新配置均保持原值 |
| 用显式闭合标志覆盖当前声明 | 当前声明点序列为 `(0,0)`、`(10,0)`，`Closed = false`；新配置 `Points = null`、`Closed = true` | 返回新对象；结果点序列为 `(0,0)`、`(10,0)`，`Closed = true`；当前声明与新配置均保持原值 |
| 用空点序列覆盖当前声明 | 当前声明点序列为 `(0,0)`、`(10,0)`，`Closed = true`；新配置 `Points = []`、`Closed = null` | 结果 `Points = []`，`Closed = true`；当前声明保持原值 |
| 沿用空点序列的当前声明值 | 当前声明 `Points = []`、`Closed = false`；新配置 `Points = null`、`Closed = null` | 返回新对象；结果 `Points = []`、`Closed = false`；当前声明与新配置均保持原值 |
| 接受未提供的点序列 | 当前声明 `Points = null`、`Closed = false`；新配置 `Points = null`、`Closed = null` | 返回聚合结果；结果 `Points = null`、`Closed = false` |
| 接受单点路径 | 当前声明点序列为 `(2,3)`，`Closed = null`；新配置 `Points = null`、`Closed = null` | 返回聚合结果；结果点序列为 `(2,3)`，`Closed = null` |
| 接受重复点路径 | 当前声明点序列为 `(0,0)`、`(0,0)`，`Closed = true`；新配置 `Points = null`、`Closed = null` | 返回聚合结果；结果点序列为 `(0,0)`、`(0,0)`，`Closed = true` |
| 接受自交路径 | 当前声明点序列为 `(0,0)`、`(10,10)`、`(0,10)`、`(10,0)`，`Closed = false`；新配置 `Points = null`、`Closed = null` | 返回聚合结果；结果点序列为 `(0,0)`、`(10,10)`、`(0,10)`、`(10,0)`，`Closed = false` |

### 声明转换

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| 默认开口 | 两个转换器，点序列为 `(3,-2)`、`(-1,5)`、`(7,4)`，`Closed = null` | 实际屏障返回 `InfiniteZBarrierDescription`，预览返回 `BarrierPreviewDescription`；描述点序列为 `(3,-2)`、`(-1,5)`、`(7,4)`，`Closed = false` |
| 保留开口标志 | 两个转换器，点序列为 `(3,-2)`、`(-1,5)`、`(7,4)`，`Closed = false` | 实际屏障返回 `InfiniteZBarrierDescription`，预览返回 `BarrierPreviewDescription`；描述点序列为 `(3,-2)`、`(-1,5)`、`(7,4)`，`Closed = false` |
| 保留闭合标志 | 两个转换器，点序列为 `(3,-2)`、`(-1,5)`、`(7,4)`，`Closed = true` | 实际屏障返回 `InfiniteZBarrierDescription`，预览返回 `BarrierPreviewDescription`；描述点序列为 `(3,-2)`、`(-1,5)`、`(7,4)`，`Closed = true` |
| 保留重复点 | 两个转换器，点序列为 `(2,3)`、`(2,3)`，`Closed = true` | 实际屏障返回 `InfiniteZBarrierDescription`，预览返回 `BarrierPreviewDescription`；描述点序列为 `(2,3)`、`(2,3)`，`Closed = true` |
| 保留两点顺序并默认开口 | 两个转换器，点序列为 `(2,3)`、`(-4,5)`，`Closed = null` | 实际屏障返回 `InfiniteZBarrierDescription`，预览返回 `BarrierPreviewDescription`；描述点序列为 `(2,3)`、`(-4,5)`，`Closed = false` |
| 拒绝未提供的点序列 | 两个转换器，`Points = null` | 抛出 `ArgumentException`，`ParamName` 为 `declaration` |
| 拒绝空点序列 | 两个转换器，`Points = []` | 抛出 `ArgumentException`，`ParamName` 为 `declaration` |
| 拒绝单点路径 | 两个转换器，点序列为 `(2,3)` | 抛出 `ArgumentException`，`ParamName` 为 `declaration` |
