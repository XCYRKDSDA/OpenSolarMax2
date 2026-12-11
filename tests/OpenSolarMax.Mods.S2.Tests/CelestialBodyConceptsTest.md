# 天体概念创建

CelestialBody、Planet、Tower、Starbase、Dilator 与 TemporaryDilator 创建时，应用器根据天体的参考半径设置 `Pickable.HitRadius`。CelestialBody 和 Planet 使用创建描述中的 `ReferenceRadius`，Tower、Starbase、Dilator 与 TemporaryDilator 使用配置中的 `reference_radius`。当前测试仅覆盖点选命中半径这一项创建行为。

## 行为规格

- 天体参考半径小于 32 时，命中半径为 `150 * (参考半径 / 64) + (1 - 2 * (参考半径 / 64)) * 50`。
- 天体参考半径大于等于 32 时，命中半径为 `150 * (参考半径 / 64)`。
- CelestialBody 和 Planet 使用创建描述中的 `ReferenceRadius`。
- Tower、Starbase、Dilator 与 TemporaryDilator 使用配置中的 `reference_radius`。

## 测试方法

调用公开的天体概念应用器创建实体，回放命令缓冲后读取实体上的 `Pickable.HitRadius`。资产管理器替身返回空纹理，使测试无需读取游戏资源；概念工厂替身隔离光晕与依赖关系实体的创建。

## 测试用例

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| 创建小尺寸天体 | CelestialBody `ReferenceRadius` 为 19.2 | `Pickable.HitRadius` 为 65 |
| 创建中小尺寸天体 | CelestialBody `ReferenceRadius` 为 25.6 | `Pickable.HitRadius` 为 70 |
| 创建临界尺寸天体 | CelestialBody `ReferenceRadius` 为 32 | `Pickable.HitRadius` 为 75 |
| 创建大尺寸天体 | CelestialBody `ReferenceRadius` 为 38.4 | `Pickable.HitRadius` 为 90 |
| 创建小尺寸星球 | Planet `ReferenceRadius` 为 19.2 | `Pickable.HitRadius` 为 65 |
| 创建中小尺寸星球 | Planet `ReferenceRadius` 为 25.6 | `Pickable.HitRadius` 为 70 |
| 创建临界尺寸星球 | Planet `ReferenceRadius` 为 32 | `Pickable.HitRadius` 为 75 |
| 创建大尺寸星球 | Planet `ReferenceRadius` 为 38.4 | `Pickable.HitRadius` 为 90 |
| 创建小尺寸炮塔 | Tower 配置 `reference_radius` 为 19.2 | `Pickable.HitRadius` 为 65 |
| 创建大尺寸炮塔 | Tower 配置 `reference_radius` 为 32 | `Pickable.HitRadius` 为 75 |
| 创建小尺寸基地 | Starbase 配置 `reference_radius` 为 19.2 | `Pickable.HitRadius` 为 65 |
| 创建大尺寸基地 | Starbase 配置 `reference_radius` 为 32 | `Pickable.HitRadius` 为 75 |
| 创建小尺寸 dilator | Dilator 配置 `reference_radius` 为 19.2 | `Pickable.HitRadius` 为 65 |
| 创建大尺寸 dilator | Dilator 配置 `reference_radius` 为 32 | `Pickable.HitRadius` 为 75 |
| 创建小尺寸临时 dilator | TemporaryDilator 配置 `reference_radius` 为 19.2 | `Pickable.HitRadius` 为 65 |
| 创建大尺寸临时 dilator | TemporaryDilator 配置 `reference_radius` 为 32 | `Pickable.HitRadius` 为 75 |
