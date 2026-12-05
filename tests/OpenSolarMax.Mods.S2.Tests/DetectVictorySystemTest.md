# 获胜判定

DetectVictorySystem 在关卡游玩阶段判断唯一存活阵营是否获胜。系统根据阵营人口确定存活阵营，根据殖民节点归属判断该阵营是否满足获胜条件。

## 适用前提

- 世界恰好存在一个 `LevelLifecycleState`。
- 参与判定的阵营包含 `TeamPopulationRegistry`、`Victory` 和 `InTeam.AsTeam`。
- 殖民节点包含 `Colonizable` 和 `ColonizationState`。
- `require_all_planets` 配置项存在。

## 行为规格

- 殖民状态为 `Finished` 的节点使用 `ColonizationState.Team` 判定归属；殖民状态为 `Destroyed` 的节点视为没有阵营归属；其他殖民状态使用 `InTeam.AsAffiliate` 关联的阵营。
- Playing 阶段存在唯一存活阵营且所有殖民节点均归属该阵营的情况下，系统把该阵营的 `Victory.HasWon` 设置为 true，并把 `LevelLifecycleState.Phase` 改为 Finished。
- Playing 阶段存在唯一存活阵营、`require_all_planets=false`，且存在没有阵营归属的殖民节点的情况下，系统把该阵营的 `Victory.HasWon` 设置为 true，并把 `LevelLifecycleState.Phase` 改为 Finished；`require_all_planets=true` 的情况下，所有阵营的 `Victory.HasWon` 与 `LevelLifecycleState.Phase` 保持不变。
- 其他情况下，所有阵营的 `Victory.HasWon` 与 `LevelLifecycleState.Phase` 保持不变。

## 测试方法

测试调用公开的 `ICalcSystem.Update()`。世界内部创建指定初始阶段的 `LevelLifecycleState`、用例所需存活阵营与殖民节点，并设置 `require_all_planets` 配置项。参数用例覆盖已有获胜标记、存活阵营数量、殖民节点存在与归属、殖民状态以及 `require_all_planets` 的取值。测试读取目标阵营与其他阵营的 `Victory.HasWon`，并读取 `LevelLifecycleState.Phase`。

## 测试用例

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| 加载阶段保持当前状态 | Loading；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 false；`LevelLifecycleState.Phase` 等于 Loading |
| 加载阶段已有获胜状态的情况下保持当前状态 | Loading；目标阵营的 `Victory.HasWon` 初始值等于 true；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 true；`LevelLifecycleState.Phase` 等于 Loading |
| 游玩阶段判定获胜并进入 Finished | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 true；`LevelLifecycleState.Phase` 等于 Finished |
| 结束阶段保持当前状态 | Finished；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 false；`LevelLifecycleState.Phase` 等于 Finished |
| 结束阶段已有获胜状态的情况下保持当前状态 | Finished；目标阵营的 `Victory.HasWon` 初始值等于 true；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 true；`LevelLifecycleState.Phase` 等于 Finished |
| 退出阶段保持当前状态 | Exiting；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 false；`LevelLifecycleState.Phase` 等于 Exiting |
| 退出阶段已有获胜状态的情况下保持当前状态 | Exiting；目标阵营的 `Victory.HasWon` 初始值等于 true；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 true；`LevelLifecycleState.Phase` 等于 Exiting |
| 游玩阶段已有获胜状态的情况下保持当前状态 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 true；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 true；`LevelLifecycleState.Phase` 等于 Playing |
| 游玩阶段没有殖民节点的情况下判定获胜 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；没有殖民节点；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 true；`LevelLifecycleState.Phase` 等于 Finished |
| 游玩阶段要求所有星球且没有殖民节点的情况下判定获胜 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；没有殖民节点；require_all_planets=true | 目标阵营的 `Victory.HasWon` 等于 true；`LevelLifecycleState.Phase` 等于 Finished |
| 游玩阶段存在没有阵营归属的殖民节点且 require_all_planets=false 的情况下判定获胜 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；没有阵营归属的殖民节点；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 true；`LevelLifecycleState.Phase` 等于 Finished |
| 游玩阶段存在没有阵营归属的殖民节点且 require_all_planets=true 的情况下保持当前状态 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；没有阵营归属的殖民节点；require_all_planets=true | 目标阵营的 `Victory.HasWon` 等于 false；`LevelLifecycleState.Phase` 等于 Playing |
| 游玩阶段存在 Destroyed 殖民节点且 require_all_planets=false 的情况下判定获胜 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；殖民状态为 `Destroyed` 的节点；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 true；`LevelLifecycleState.Phase` 等于 Finished |
| 游玩阶段存在 Destroyed 殖民节点且 require_all_planets=true 的情况下保持当前状态 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；殖民状态为 `Destroyed` 的节点；require_all_planets=true | 目标阵营的 `Victory.HasWon` 等于 false；`LevelLifecycleState.Phase` 等于 Playing |
| 游玩阶段存在其他阵营殖民节点的情况下保持当前状态 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；归属目标阵营且殖民状态为 `Finished` 的星球；归属其他阵营且殖民状态为 `Finished` 的星球；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 false；其他阵营的 `Victory.HasWon` 等于 false；`LevelLifecycleState.Phase` 等于 Playing |
| 游玩阶段存在通过阵营归属关联目标阵营的殖民节点的情况下判定获胜 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；通过 `InTeam.AsAffiliate` 关联目标阵营且殖民状态为 `Idle` 的节点；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 true；`LevelLifecycleState.Phase` 等于 Finished |
| 游玩阶段存在通过阵营归属关联的其他殖民节点的情况下保持当前状态 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；唯一存活阵营；通过 `InTeam.AsAffiliate` 关联其他阵营且殖民状态为 `Idle` 的节点；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 false；其他阵营的 `Victory.HasWon` 等于 false；`LevelLifecycleState.Phase` 等于 Playing |
| 游玩阶段没有存活阵营的情况下保持当前状态 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；`TeamPopulationRegistry.CurrentPopulation` 等于 0；require_all_planets=false | 目标阵营的 `Victory.HasWon` 等于 false；`LevelLifecycleState.Phase` 等于 Playing |
| 游玩阶段存在多个存活阵营的情况下保持当前状态 | Playing；目标阵营的 `Victory.HasWon` 初始值等于 false；两个阵营的 `TeamPopulationRegistry.CurrentPopulation` 均大于 0；require_all_planets=false | 两个阵营的 `Victory.HasWon` 均等于 false；`LevelLifecycleState.Phase` 等于 Playing |


