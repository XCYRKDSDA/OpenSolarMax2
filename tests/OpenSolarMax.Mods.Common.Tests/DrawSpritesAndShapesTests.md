# 精灵与形状绘制

DrawSpritesAndShapesSystem 把世界中的精灵与形状实体绘制到相机。它按深度排序实体，对每个相机先把精灵与形状变换到屏幕空间，再以屏幕到 NDC 的投影开启批处理，逐个绘制精灵纹理四边形与形状几何，并应用掩膜颜色、混合模式、billboard 投影与裁剪测试。

## 行为规格

- 精灵纹理的锚点位于实体的世界位置，四边形跟随锚点、位置偏移与旋转摆放。
- 精灵四边形尺寸由 Size 与 VirtualFrame 的比值、Scale 与 SpriteScaling 决定。
- 精灵像素颜色等于纹理颜色乘以 Color、Alpha 与 Opacity 的掩膜。
- 精灵只绘制 Bounds 选取的纹理子区域。
- 世界空间形状的几何位置、半径、尺寸、描边粗细、字号、虚线长度和阴影偏移采用世界单位。
- 世界空间形状的几何位置与尺寸由实体位姿和 `Projection.WorldToScreen` 决定，非均匀投影分别缩放各轴。
- 描边粗细、字号和虚线长度按 `Projection.WorldToScreenHorizontalScale` 换算；阴影偏移作为二维向量，由 `Projection.WorldToScreen` 变换。
- 形状局部坐标统一参与实体位姿变换，旋转按精灵的 Billboard 投影方式变换到二维平面。
- 形状颜色跟随 `Fill`、`Border`、`Alpha` 与 `Opacity`。
- 文本方向与实体一起旋转，文字绕自身的对齐点转动。
- 文本阴影使用与正文相同的字号、旋转和对齐原点；阴影位置为变换后的文本 `Position` 加上同样经 `Projection.WorldToScreen` 变换的 `ShadowOffset`。
- 形状描边支持虚线样式，虚线段数沿周长固定，实线占比可调。
- Alpha 与 Additive 两种混合模式产生不同的叠加结果。
- 精灵按 `Billboard` 字段决定是否把三维旋转投影到二维平面。
- Shape 始终按精灵的 Billboard 投影方式绘制，并保持平行于屏幕；`Billboard` 字段为兼容保留，值被忽略。
- 实体按 Translation.Z 升序绘制，后绘制者覆盖先绘制者。
- 纹理为空的精灵被跳过。
- 同一实体的精灵与形状都被绘制。
- 启用裁剪测试时绘制被限制在设备裁剪矩形内。

## 测试方法

渲染一帧 64×64 离屏画面并获取像素。默认测试相机使用世界到 NDC 与屏幕到 NDC 的同尺寸正交投影（世界 Y 向上），世界坐标与像素一比一；清屏背景为中性灰 `(32, 32, 32)`；除文本与 Billboard 字段测试外，实体均位于世界 `(32, 32)`，即画面中心。

断言分两类：形状与文本等画面结果使用黄金参考图，将实际画面与用例名对应的参考图逐像素比对（逐通道容差为 2，允许偏差像素数为 0）；颜色值使用单点探针，直接断言指定世界坐标的像素颜色。

参考图由首次渲染产出（设置 `OSM_UPDATE_GOLDEN=1`），经人工审核后作为真值，存放于 [TestData/DrawSpritesAndShapesTests/](TestData/DrawSpritesAndShapesTests/)。渲染由测试内部强制采用 Mesa llvmpipe 软件光栅化器，与 CI 一致，结果逐字节确定。

精灵像素匹配用例的纹理为不对称 F 图案（白色字形叠加在底色 `(64, 72, 80)` 上），使得翻转与旋转方向错误也能被像素匹配检出；形状与探针用例仍采用纯色。

## 测试用例

### 像素匹配（精灵）

| 用例名 | 输入 | 期待效果 | 参考图 |
| --- | --- | --- | --- |
| 居中锚点把四边形摆在实体周围 | F 图案 8×8 纹理，锚点 `(4, 4)` 居中 | 8×8 的 F 图案方块以画面中心为中心摆放，字形正立 | ![](TestData/DrawSpritesAndShapesTests/居中锚点把四边形摆在实体周围.png) |
| 左上锚点把四边形摆在实体右下方 | 锚点 `(0, 0)` 在纹理左上角 | F 图案方块整体位于中心的右下方，字形正立 | ![](TestData/DrawSpritesAndShapesTests/左上锚点把四边形摆在实体右下方.png) |
| 右下锚点把四边形摆在实体左上方 | 锚点 `(8, 8)` 在纹理右下角 | F 图案方块整体位于中心的左上方，字形正立 | ![](TestData/DrawSpritesAndShapesTests/右下锚点把四边形摆在实体左上方.png) |
| 水平居中垂直顶部锚点把四边形摆在实体下方 | 锚点 `(4, 0)` 水平居中、垂直在顶边 | F 图案方块水平居中、整体位于中心下方，字形正立 | ![](TestData/DrawSpritesAndShapesTests/水平居中垂直顶部锚点把四边形摆在实体下方.png) |
| 按位置偏移摆放精灵 | 居中锚点，位置偏移 `(5, 0)` | F 图案方块相对中心向右平移 5 个单位，字形正立 | ![](TestData/DrawSpritesAndShapesTests/按位置偏移摆放精灵.png) |
| 按旋转摆放精灵 | F 图案 16×8 纹理，居中锚点，旋转 90° | 横放矩形绕中心旋转成竖放的 8×16 矩形，F 字形随之旋转 | ![](TestData/DrawSpritesAndShapesTests/按旋转摆放精灵.png) |
| 按尺寸与缩放摆放精灵 | 8×8 纹理，精灵尺寸设为 16×16 | F 图案方块放大到 16×16，仍以中心为中心，字形正立 | ![](TestData/DrawSpritesAndShapesTests/按尺寸与缩放摆放精灵.png) |
| 按精灵缩放系数摆放精灵 | 精灵缩放系数 `(2, 2)` | 8×8 的 F 图案方块按精灵自身缩放放大两倍成 16×16 | ![](TestData/DrawSpritesAndShapesTests/按精灵缩放系数摆放精灵.png) |
| 按相机缩放系数摆放精灵 | 相机渲染设置的缩放系数为 2 | 相机缩放使得 F 图案方块放大两倍成 16×16 | ![](TestData/DrawSpritesAndShapesTests/按相机缩放系数摆放精灵.png) |
| 按裁剪矩形限制绘制 | 启用裁剪，裁剪矩形屏幕 `(0, 0, 16, 16)`，精灵在中心、完全在裁剪区外 | 整幅只有背景，精灵被完全裁剪 | ![](TestData/DrawSpritesAndShapesTests/按裁剪矩形限制绘制.png) |

### 像素匹配（形状）

| 用例名 | 输入 | 期待效果 | 参考图 |
| --- | --- | --- | --- |
| 绘制圆形 | 白色实心圆，半径 8 | 以中心为圆心、半径 8 的白色实心圆 | ![](TestData/DrawSpritesAndShapesTests/绘制圆形.png) |
| 按缩放绘制圆形 | 半径 8 的圆，形状缩放系数 2 | 半径放大两倍成 16 的白色实心圆 | ![](TestData/DrawSpritesAndShapesTests/按缩放绘制圆形.png) |
| 绘制圆环 | 圆环半径 10、厚度 2 | 半径 10 的白色圆环描边 | ![](TestData/DrawSpritesAndShapesTests/绘制圆环.png) |
| 绘制圆弧 | 圆弧半径 10、厚度 2，起始角 0、扫掠 90° | 第一象限的四分之一白色圆弧 | ![](TestData/DrawSpritesAndShapesTests/绘制圆弧.png) |
| 按旋转摆放圆弧 | 圆弧半径 10、厚度 2，起始角约 17°、扫过约 109°，实体绕 Z 轴旋转约 40° | 圆弧随实体绕中心旋转，扫过角仍约 109° | ![](TestData/DrawSpritesAndShapesTests/按旋转摆放圆弧.png) |
| 绘制线段 | 线段从 -10 到 10、厚度 2 | 长 20、水平居中的白色线段 | ![](TestData/DrawSpritesAndShapesTests/绘制线段.png) |
| 绘制椭圆 | 椭圆横向半径 12、纵向半径 6、厚度 2 | 横向的白色椭圆描边 | ![](TestData/DrawSpritesAndShapesTests/绘制椭圆.png) |
| 绘制矩形 | 矩形尺寸 16×16、厚度 2 | 居中的 16×16 白色矩形描边 | ![](TestData/DrawSpritesAndShapesTests/绘制矩形.png) |
| 绘制虚线圆环 | 圆环半径 10、厚度 2，虚线段数 8、实线占比 0.5 | 半径 10 的白色圆环描边呈虚线，8 段实线与间隔交替 | ![](TestData/DrawSpritesAndShapesTests/绘制虚线圆环.png) |
| 绘制虚线圆弧 | 圆弧半径 10、厚度 2，起始角 0、扫掠 90°，虚线段数 3、实线占比 0.5 | 四分之一圆弧描边呈虚线，3 段实线与间隔交替 | ![](TestData/DrawSpritesAndShapesTests/绘制虚线圆弧.png) |
| 绘制虚线线段 | 线段从 -10 到 10、厚度 2，虚线段数 4、实线占比 0.5 | 水平线段描边呈虚线，4 段实线与间隔交替 | ![](TestData/DrawSpritesAndShapesTests/绘制虚线线段.png) |
| 绘制虚线椭圆 | 椭圆横向半径 12、纵向半径 6、厚度 2，虚线段数 8、实线占比 0.5 | 椭圆描边呈虚线，8 段实线与间隔交替 | ![](TestData/DrawSpritesAndShapesTests/绘制虚线椭圆.png) |
| 绘制虚线矩形 | 矩形尺寸 16×16、厚度 2，虚线段数 8、实线占比 0.5 | 矩形描边呈虚线，8 段实线与间隔交替 | ![](TestData/DrawSpritesAndShapesTests/绘制虚线矩形.png) |
| 绘制段数加倍的虚线圆环 | 圆环半径 10、厚度 2，虚线段数 16、实线占比 0.5 | 圆环虚线段数增为 16，较段数 8 更细密 | ![](TestData/DrawSpritesAndShapesTests/绘制段数加倍的虚线圆环.png) |
| 绘制实线占四分之一的虚线圆环 | 圆环半径 10、厚度 2，虚线段数 8、实线占比 0.25 | 圆环虚线每周期实线占 1/4，实线短、间隔长 | ![](TestData/DrawSpritesAndShapesTests/绘制实线占四分之一的虚线圆环.png) |
| 绘制实线占四分之三的虚线圆环 | 圆环半径 10、厚度 2，虚线段数 8、实线占比 0.75 | 圆环虚线每周期实线占 3/4，实线长、间隔短 | ![](TestData/DrawSpritesAndShapesTests/绘制实线占四分之三的虚线圆环.png) |
| 忽略Billboard字段并始终面向屏幕 | 白色圆弧半径 10、厚度 2，起始角约 17°、扫过约 109°，实体绕 X 轴旋转半圈，Billboard 分别取 true 与 false | 圆弧以半径 10、厚度 2 显示在画面中心，并保持平行于屏幕 | ![](TestData/DrawSpritesAndShapesTests/忽略Billboard字段并始终面向屏幕.png) |
| 按WorldToScreenHorizontalScale缩放世界空间形状 | 世界 X/Y 轴均映射为两倍屏幕像素的均匀投影，实体位于世界 `(16, 16)`，白色圆环半径 10、描边厚度 2、偏移 1、虚线长度与间隔均为 2 | 圆心在屏幕 `(32, 32)`，圆环中线半径 22、厚度 4，虚线长度与间隔均为 4 | ![](TestData/DrawSpritesAndShapesTests/按WorldToScreenHorizontalScale缩放世界空间形状.png) |
| 按非均匀投影缩放世界空间形状 | X 轴一比一、Y 轴半倍投影，实体位于世界 `(16, 16)`，白色矩形在 Shape 局部坐标中的偏移为 `(2, 0)`、尺寸 8×4 | 矩形中心在屏幕 `(22, 55)`，屏幕尺寸为 8×2 | ![](TestData/DrawSpritesAndShapesTests/按非均匀投影缩放世界空间形状.png) |
| 按非均匀投影缩放世界空间椭圆 | X 轴一比一、Y 轴半倍投影，实体位于世界 `(16, 16)`，白色椭圆中心在 Shape 局部坐标原点，横半径 8、纵半径 4 | 椭圆中心在屏幕 `(16, 56)`，横半径保持为 8，纵半径变为 2 | ![](TestData/DrawSpritesAndShapesTests/按非均匀投影缩放世界空间椭圆.png) |
| 按WorldToScreenHorizontalScale缩放世界空间文本 | 世界 X/Y 轴均映射为两倍屏幕像素的均匀投影，实体位于世界 `(16, 16)`，白色文本「S」字号 10、居中对齐、红色阴影偏移 `(1, 2)` | 文本对齐点位于屏幕 `(32, 32)`，字号为 20 像素，阴影偏移为屏幕 `(2, -4)` | ![](TestData/DrawSpritesAndShapesTests/按WorldToScreenHorizontalScale缩放世界空间文本.png) |
| 按实体旋转变换世界空间形状的局部坐标位置 | 实体位于世界 `(32, 32)` 并绕 Z 轴旋转 π/2，白色矩形在 Shape 局部坐标中的位置为 `(2, 0)`、尺寸 8×4 | 矩形中心在屏幕 `(30, 26)`，8×4 矩形旋转为竖直的 4×8 | ![](TestData/DrawSpritesAndShapesTests/按实体旋转变换世界空间形状的局部坐标位置.png) |

### 像素匹配（文本与 billboard）

| 用例名 | 输入 | 期待效果 | 参考图 |
| --- | --- | --- | --- |
| 匹配文本渲染图像 | 白色文本「SolarMax」，字号 10，左上对齐，实体位于世界 `(4, 40)` | 整串「SolarMax」字形位于画面内，字形正立 | ![](TestData/DrawSpritesAndShapesTests/匹配文本渲染图像.png) |
| 匹配旋转文本渲染图像 | 白色文本「SolarMax」，字号 10，居中对齐，实体位于世界 `(32, 32)` 并绕 Z 轴旋转 0.7 弧度 | 整串字形绕自身中心顺时针旋转约 40°，字形保持正向 | ![](TestData/DrawSpritesAndShapesTests/匹配旋转文本渲染图像.png) |
| 匹配billboard渲染图像 | F 图案 16×8 纹理，居中锚点，实体绕 X 轴翻转半圈，开启 billboard | 三维旋转投影到二维后呈现的横放 F 图案矩形，字形朝向反映翻转结果 | ![](TestData/DrawSpritesAndShapesTests/匹配billboard渲染图像.png) |

### 单点探针

| 用例名 | 输入 | 期待效果 |
| --- | --- | --- |
| 按掩膜颜色着色精灵 | 白纹理，掩膜颜色设为红 | 中心像素为红色 |
| 按透明度淡化精灵 | 精灵透明度为 0 | 中心像素为背景色 |
| 按相机不透明度淡化精灵 | 相机不透明度为 0 | 中心像素为背景色 |
| 跳过空纹理精灵 | 精灵纹理为空 | 中心像素为背景色 |
| 验证形状填充颜色 | 红色填充、半径 8 的圆 | 圆心像素为红色 |
| 选取纹理子区域 | 左半红右半蓝的纹理，子区域选取左半 | 四边形中心像素为红色 |
| 按分数透明度混合精灵 | 白纹理，透明度 0.5 | 中心像素约为 `(143, 143, 143)`（源与背景各半） |
| 按加法混合叠加精灵 | 两张中灰 `(128)` 纹理同位加法叠加 | 中心像素为饱和白色 |
| 按深度排序覆盖精灵 | 红方块深度 0、蓝方块深度 1，同位 | 中心像素为蓝色（后绘制者覆盖） |
| 同时绘制同一实体的精灵与形状 | 白 8×8 精灵位置偏移 `(10, 0)` 与红半径 8 圆同实体，部分重叠 | 圆独占区为红色、精灵独占区为白色、两者之外为背景色 |
