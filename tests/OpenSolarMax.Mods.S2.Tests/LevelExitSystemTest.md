# 关卡退出

LevelExitSystem 根据关卡退出计时器决定是否退出关卡。计时器到期的情况下，Finished 阶段进入 Exiting，并销毁到期计时器。

## 适用前提

- 世界恰好存在一个 `LevelLifecycleState`。
- 计时器实体包含 `LevelExitTimer`。

## 行为规格

- `LevelExitTimer.TimeLeft` 小于或等于 `TimeSpan.Zero` 的计时器属于到期计时器。
- 没有到期计时器的情况下，关卡生命周期阶段保持当前阶段，已存在的计时器保留。
- 存在到期计时器的情况下，Finished 阶段进入 Exiting，其他阶段保持当前阶段，系统销毁到期计时器。

## 测试方法

测试调用公开的 `IDelayedCalcSystem.Update(CommandBuffer)`，随后回放命令缓冲。世界内部创建指定初始阶段的 `LevelLifecycleState`，并按用例设置是否存在 `LevelExitTimer` 及其剩余时间。测试读取处理之后的 `LevelLifecycleState.Phase` 与 `LevelExitTimer` 数量。

## 测试用例

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| 加载阶段没有计时器的情况下保持当前阶段 | Loading；没有 `LevelExitTimer` | `LevelLifecycleState.Phase` 等于 Loading；`LevelExitTimer` 数量等于 0 |
| 游玩阶段没有计时器的情况下保持当前阶段 | Playing；没有 `LevelExitTimer` | `LevelLifecycleState.Phase` 等于 Playing；`LevelExitTimer` 数量等于 0 |
| 结束阶段没有计时器的情况下保持当前阶段 | Finished；没有 `LevelExitTimer` | `LevelLifecycleState.Phase` 等于 Finished；`LevelExitTimer` 数量等于 0 |
| 退出阶段没有计时器的情况下保持当前阶段 | Exiting；没有 `LevelExitTimer` | `LevelLifecycleState.Phase` 等于 Exiting；`LevelExitTimer` 数量等于 0 |
| 加载阶段存在到期计时器的情况下保持当前阶段 | Loading；`LevelExitTimer.TimeLeft` 等于 0 | `LevelLifecycleState.Phase` 等于 Loading；`LevelExitTimer` 数量等于 0 |
| 游玩阶段存在到期计时器的情况下保持当前阶段 | Playing；`LevelExitTimer.TimeLeft` 等于 0 | `LevelLifecycleState.Phase` 等于 Playing；`LevelExitTimer` 数量等于 0 |
| 结束阶段存在到期计时器的情况下进入 Exiting | Finished；`LevelExitTimer.TimeLeft` 等于 0 | `LevelLifecycleState.Phase` 等于 Exiting；`LevelExitTimer` 数量等于 0 |
| 退出阶段存在到期计时器的情况下保持当前阶段 | Exiting；`LevelExitTimer.TimeLeft` 等于 0 | `LevelLifecycleState.Phase` 等于 Exiting；`LevelExitTimer` 数量等于 0 |
| 加载阶段在计时尚未归零的情况下保持当前阶段 | Loading；`LevelExitTimer.TimeLeft` 等于 1 秒钟 | `LevelLifecycleState.Phase` 等于 Loading；`LevelExitTimer` 数量等于 1 |
| 游玩阶段在计时尚未归零的情况下保持当前阶段 | Playing；`LevelExitTimer.TimeLeft` 等于 1 秒钟 | `LevelLifecycleState.Phase` 等于 Playing；`LevelExitTimer` 数量等于 1 |
| 结束阶段在计时尚未归零的情况下保持当前阶段 | Finished；`LevelExitTimer.TimeLeft` 等于 1 秒钟 | `LevelLifecycleState.Phase` 等于 Finished；`LevelExitTimer` 数量等于 1 |
| 退出阶段在计时尚未归零的情况下保持当前阶段 | Exiting；`LevelExitTimer.TimeLeft` 等于 1 秒钟 | `LevelLifecycleState.Phase` 等于 Exiting；`LevelExitTimer` 数量等于 1 |


