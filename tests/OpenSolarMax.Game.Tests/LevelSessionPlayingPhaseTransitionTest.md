# 关卡进入游玩阶段

LevelSession 通过 `ModSession.LoadLevel` 创建。加载过程保持 `Loading`，加载完成之后进入 `Playing`。

## 行为规格

- 加载过程中以及加载完成之后，`LevelSession.World` 中恰好存在一个 `LevelLifecycleState`。
- 加载过程中每次执行模拟更新的情况下，该组件的 `Phase` 字段保持 `Loading`。
- 加载完成之后，该组件的 `Phase` 字段等于 `Playing`。

## 测试方法

用例使用测试专用行为模组。测试初始化期间通过 Roslyn 编译测试源码，得到行为模组程序集。模组提供 `probe` 与 `dependent` 两个声明，`dependent` 依赖 `probe`，从而触发加载过程中的模拟更新。探针系统记录加载过程中每次执行模拟更新的情况下观察到的关卡生命周期组件数量与阶段名称。测试通过 `GameSession.LoadMod` 与 `ModSession.LoadLevel` 加载最小关卡，随后读取 `LevelSession.World` 内部的 `LevelLifecycleState`。

## 测试用例

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| LoadLevelEntersPlayingPhase | 包含 `probe` 与依赖它的 `dependent` 的最小关卡 | 探针至少记录到一次组件数量；所有数量记录均为 1；探针至少记录到一次生命周期阶段；所有阶段记录均为 `Loading`；加载完成之后组件数量为 1；这个组件的 `Phase` 字段等于 `Playing` |


