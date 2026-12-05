# dilator 转化触发

TriggerDilatorConversionSystem 在 `Playing` 阶段判断是否触发 dilator 转化。系统根据视图通关状态和 dilator 状态决定是否创建 `DilatorConversion`。

## 适用前提

- 世界恰好存在一个 `LevelLifecycleState`。
- 如果存在转化 dilator，该实体包含 `DilatorConversionConfig`、`ConvertingDilatorState` 与 `AbsoluteTransform`。
- 视图包含 `ViewTag` 和 `LevelClearState`。

## 行为规格

- 符合条件的 dilator 的 `ConvertingDilatorState.Triggered` 等于 false，并通过 `InTeam.AsAffiliate` 关联阵营。
- Playing 阶段所有视图的 `LevelClearState.Status` 均为 `NotCleared`，且存在符合条件的 dilator 的情况下，系统创建一个 `DilatorConversion`，把该 dilator 的 `ConvertingDilatorState.Triggered` 设置为 true，把所有视图的 `LevelClearState.Status` 设置为 `Cleared`，并把 `LevelLifecycleState.Phase` 改为 Finished。
- 其他情况下，所有 dilator 的 `ConvertingDilatorState.Triggered`、所有视图的 `LevelClearState.Status` 与 `LevelLifecycleState.Phase` 保持不变。

## 测试方法

测试调用公开的 `IDelayedCalcSystem.Update(CommandBuffer)`，随后回放命令缓冲。世界内部创建指定初始阶段的 `LevelLifecycleState`、用例所需 dilator 与视图。参数用例调整 dilator 的触发状态与阵营归属、移除 dilator，或者把视图通关状态设置为 Cleared 或 Failed。概念工厂使用 `RecordingConceptFactory` 记录 `DilatorConversion` 创建请求。测试读取 dilator 的 `ConvertingDilatorState.Triggered`、视图的 `LevelClearState.Status` 与 `LevelLifecycleState.Phase`。

## 测试用例

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| 加载阶段保持当前状态 | Loading；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 NotCleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 NotCleared；`LevelLifecycleState.Phase` 等于 Loading |
| 加载阶段 dilator 已经触发的情况下保持当前状态 | Loading；`ConvertingDilatorState.Triggered` 等于 true、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 NotCleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 true；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 NotCleared；`LevelLifecycleState.Phase` 等于 Loading |
| 加载阶段视图已经通关的情况下保持当前状态 | Loading；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 Cleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 Cleared；`LevelLifecycleState.Phase` 等于 Loading |
| 加载阶段视图已经失败的情况下保持当前状态 | Loading；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 Failed 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 Failed；`LevelLifecycleState.Phase` 等于 Loading |
| 游玩阶段触发转化并进入 Finished | Playing；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 NotCleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 true；`DilatorConversion` 创建次数等于 1；视图的 `LevelClearState.Status` 等于 Cleared；`LevelLifecycleState.Phase` 等于 Finished |
| 结束阶段保持当前状态 | Finished；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 NotCleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 NotCleared；`LevelLifecycleState.Phase` 等于 Finished |
| 结束阶段 dilator 已经触发的情况下保持当前状态 | Finished；`ConvertingDilatorState.Triggered` 等于 true、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 NotCleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 true；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 NotCleared；`LevelLifecycleState.Phase` 等于 Finished |
| 结束阶段视图已经通关的情况下保持当前状态 | Finished；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 Cleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 Cleared；`LevelLifecycleState.Phase` 等于 Finished |
| 结束阶段视图已经失败的情况下保持当前状态 | Finished；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 Failed 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 Failed；`LevelLifecycleState.Phase` 等于 Finished |
| 退出阶段保持当前状态 | Exiting；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 NotCleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 NotCleared；`LevelLifecycleState.Phase` 等于 Exiting |
| 退出阶段 dilator 已经触发的情况下保持当前状态 | Exiting；`ConvertingDilatorState.Triggered` 等于 true、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 NotCleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 true；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 NotCleared；`LevelLifecycleState.Phase` 等于 Exiting |
| 退出阶段视图已经通关的情况下保持当前状态 | Exiting；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 Cleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 Cleared；`LevelLifecycleState.Phase` 等于 Exiting |
| 退出阶段视图已经失败的情况下保持当前状态 | Exiting；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 Failed 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 Failed；`LevelLifecycleState.Phase` 等于 Exiting |
| 游玩阶段视图已经通关的情况下保持当前状态 | Playing；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 Cleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 Cleared；`LevelLifecycleState.Phase` 等于 Playing |
| 游玩阶段视图已经失败的情况下保持当前状态 | Playing；`ConvertingDilatorState.Triggered` 等于 false、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 Failed 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 Failed；`LevelLifecycleState.Phase` 等于 Playing |
| 游玩阶段 dilator 已经触发的情况下保持当前状态 | Playing；`ConvertingDilatorState.Triggered` 等于 true、通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 NotCleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 true；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 NotCleared；`LevelLifecycleState.Phase` 等于 Playing |
| 游玩阶段 dilator 没有阵营归属的情况下保持当前状态 | Playing；`ConvertingDilatorState.Triggered` 等于 false、没有通过 `InTeam.AsAffiliate` 关联阵营的转化 dilator；`LevelClearState.Status` 等于 NotCleared 的视图 | dilator 的 `ConvertingDilatorState.Triggered` 等于 false；`DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 NotCleared；`LevelLifecycleState.Phase` 等于 Playing |
| 游玩阶段没有符合条件 dilator 的情况下保持当前状态 | Playing；没有转化 dilator 实体；`LevelClearState.Status` 等于 NotCleared 的视图 | `DilatorConversion` 创建次数等于 0；视图的 `LevelClearState.Status` 等于 NotCleared；`LevelLifecycleState.Phase` 等于 Playing |


