# 关卡模组发现与清单读取

GameSession 构造时扫描行为、资产、关卡三个模组目录，逐个读取模组的 manifest.json 清单，把合法的关卡模组经 Mods 属性交由下游读取。

## 行为规格

- 合法关卡模组的清单字段原样读入。
- 跳过清单声明类型与所在目录类别不符的模组。
- 跳过没有清单文件的子目录。
- preview、background、content、levels 等可缺省字段缺席时按约定默认名解析。

## 测试方法

每个用例文件夹 TestData/LevelModScanningTests/<用例名>/ 提供 behaviors、content、levels 三个模组根目录的实际布局，以及根目录的 expected.json 期望结果。测试把三个根组装成文件夹夹具并创建游戏服务（依赖图形设备夹具），构造 GameSession 触发模组目录扫描与清单读取，再断言 Mods 列表的数量与期望一致，并逐字段比较（仅期望中非空的字段参与断言）。

## 测试用例

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| 正确扫描到合法关卡模组并正确解析清单字段 | levels/DemoMod 包含 type=levels 与完整清单字段 | 读取到一个模组，全名、短名、作者、版本、描述、链接、音乐与清单一致 |
| 按约定默认值解析缺省的可缺省字段 | levels/DefaultsMod 清单缺省 preview、background、content、levels | 读取到模组，四个可缺省字段按约定默认名 preview.png、background.png、Content、Levels 解析 |
| 跳过声明类型与目录类别不符的模组 | levels/BehaviorMod 清单 type=behavior，与关卡目录类别不符 | 模组列表为空 |
| 跳过没有清单文件的子目录 | levels/NoManifest 子目录没有 manifest.json | 模组列表为空 |
