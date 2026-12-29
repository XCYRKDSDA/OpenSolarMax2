# 关卡模组关卡清单读取

关卡模组被选择时，LevelMod 从 Levels 目录中读取可游玩的关卡并排序。

## 行为规格

- 只接受编号为 01 至 99 的 JSON 关卡文件，并保留两位编号作为关卡名称。
- 忽略点开头文件。
- 按关卡编号升序返回关卡，编号可以不连续。
- 其他编号不合规的 JSON 文件使扫描抛出异常，异常消息包含问题文件名。

## 测试方法

测试在内存文件系统中构造关卡目录，通过公开的 `LevelMod.LoadFrom` 入口读取列表。排序用例将文件系统的枚举顺序固定为降序。

## 测试用例

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| ReturnsValidLevelNumbersInNumericOrderAndIgnoresDotFiles | 文件名 10.json、99.json、03.json、01.json 和 .shared.json | 关卡名称依序为 01、03、10、99，隐藏 JSON 文件被忽略 |
| RejectsJsonFilesWithInvalidLevelNumbers | 文件名 00.json、1.json、100.json、a1.json、０1.json 或 01.extra.json | 扫描报错并指出问题文件名 |
