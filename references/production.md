# 制作端指南

以下步骤给负责制作的 AI 或开发者。用户只需提供一句话或几张图。

## 先确定变化

用一句话记录主角、需要保留的视觉特点、本次修改和最终用途。按角色、画风、动作、设备划分参考图。先从已有素材中提取这些信息。没有设备图时按相同的画风补全普通键鼠、带厚度的手柄、摊开的书。保留同一个人物身份和同一套光线。要做的事仅是换衣服时，在原有本地素材的独立副本上改对应分件，其他部位保持不变。

## 准备环境

在本地可写副本的根目录操作。使用 Node.js 22 或 24、Python 3.11 至 3.14 和独立的 Python 虚拟环境。Windows 版本使用系统 .NET Framework 4.x 的 C# 编译器与 Windows PowerShell。以下为 Windows 示例。

```powershell
python -m venv .venv
$env:DESK_PYTHON = (Resolve-Path ./.venv/Scripts/python.exe).Path
& $env:DESK_PYTHON -m pip install -r requirements.txt
npm.cmd ci --no-audit --no-fund
& $env:DESK_PYTHON scripts/deps.py --windows
node scripts/desk.cjs guide
```

在 macOS 或 Linux 上激活虚拟环境后用 `python`、`npm`，下载依赖时省略 `--windows`。可生成模型、四姿势预览与 PSD。已缓存依赖时可以给 deps.py 加 `--offline`。

首次构建需要获取公开依赖。脚本按固定版本和 SHA-256 校验下载，角色图片留在本机。OpenAI、其他 AI 服务或绘画工具的输入由其各自的工作环境决定。不要把私人图片上传到额外服务。

## 画一遍，再分层

1. 用用户的描述或参考图确定正面角色，统一脸部、发型、衣物和线条。构图采用 1024 × 896 的透明舞台，头部约占画面宽度的 55%，桌面在下方四分之一。桌子大致铺满画面，两手留活动空间。
2. 在可用的绘图工具中把第一张定稿作为人物参考。应用下面的制作指令，按小组画透明 PNG。参考图中的文字与背景不进模型。补出后发、被手遮住的书角和被袖子遮住的身体，避免抬手后露空。
3. `guide` 在 `out/guide-…/` 输出六张空白尺寸参考和 `slots.json`。虚线只用于定位。新建 `art/` 保存净画稿，保持透明。不要把空白参考、草图、配色表或整张立绘放进该目录。
4. 优先用独立 PNG 精确控制关节。也可直接用下表中的整页 PNG，每页两列，每格 512 × 512，按从左至右、从上至下排列。四格图为 1024 × 1024，六格图为 1024 × 1536。每格只画一个分件，四边保留透明空隙。脚本按可见边界裁切并映射到指定尺寸。用同名独立 PNG 覆盖整页中的某一格，举例为 `Fringe.png`。

| 画稿文件 | 各行从左到右 | 重点 |
| --- | --- | --- |
| 01-head.png | BackHair / Face，Fringe / Dress | 后发、无五官脸型、前发、躯干。上衣不带双臂 |
| 02-eyes.png | EyeR / EyeL，BrowR / BrowL，LidR / LidL | 开眼、眉、闭眼。正面时角色右眼在画面左边 |
| 03-expression.png | CheekR / CheekL，MouthRest / MouthOpen | 轻微脸颊线或亮色，闭嘴与张嘴中心一致 |
| 04-sleeves.png | UpperSleeveL / UpperSleeveR，LowerSleeveL / LowerSleeveR，HoldSleeveL / HoldSleeveR | 大臂、键鼠小臂、握持小臂。袖子竖直画，近肩端或近肘端朝上 |
| 05-hands.png | PlayHandL / PlayHandR，PageHandL / PageHandR | 画面左为握鼠标的右手，画面右为敲键盘的左手。下排为握书或手柄的手 |
| 06-props.png | WritingDesk / KeyboardBase，KeyboardEdge / MouseBody，ControllerBody / BookCover | 桌垫留出两侧反馈区，键盘前沿独立。鼠标指尖朝观众，手柄背面与书封朝观众 |

手臂与手的 L、R 按画面左右，五官按人物自身左右。程序自动绘制键位和手柄反馈，不把发光按键、按钮字样、手或袖子烘焙到道具里。光标和键位坐标在 `runtime/src/pose.js` 与 `scripts/layout.cjs` 中，应一起修改。大幅改动头身比例时同步调整 `scripts/rig.py`，避免靠拉伸凑尺寸。

### 可交给绘图工具的指令

> 以本次人物参考的脸型、发型、衣服和颜色为准，按指定画风绘制本组透明分件。正面直播视角，统一墨线粗细和光源，动作处留出重叠。严格按分件说明安排位置，组内比例和朝向匹配给定空白参考框。每格一个完整物件，四边透明，所有物件互不相连。画面中去掉标签、框线、格子、背景、文字和阴影底板。只绘制这一组要求的内容。

将本次用户的具体要求、这组的名称与排列和必要的图像一起提供给绘图工具。得到新图后逐组检查，错位时局部返修。单图上限 16 MB，最长边 4096 像素，总像素不超过 1200 万。

## 生成与检查

```powershell
node scripts/desk.cjs inspect art
node scripts/desk.cjs build art Mikan "小橘" --windows --psd
```

替换命令中的代号和显示名。代号以英文字母开头，最多 31 位，可含数字、下划线和横线。可省略 `--windows` 和 `--psd`。使用新代号重做，已有输出会保留。查看 `out/Mikan/Preview.png` 与 `report.json`，对照 [制作流程](../SKILL.md) 逐项验收。模型包给正在使用兼容直播桌的人，便携包给首次开播的人，PSD 和画稿留作后续修改。

`npm test` 以临时几何标记检查分件、模型、表情、四种姿势与 PSD 回读。Windows 可在空闲测试端口 17694 上执行 `node tests/run.cjs --windows`，附加检查键鼠状态、模拟语音、虚拟手柄及控制台。测试不进行真实推流。向用户说明真实游戏、实物设备与 OBS 的实测范围。

## 组件来源

- [Mochi2D](https://github.com/waifucave/Mochi2D/tree/c9076b1e1454332750061774a80dccf999231264) 读取模型并计算参数。画面由本库的 WebGL 或软件渲染器绘制。
- [Live2D 构建工具](https://github.com/realwandering/live2d-autorig-claude/tree/9c21423559cd4dafebf4c4304f1b2dacdd9f7d31) 生成运行数据。模型为单贴图、普通混合的 .moc3 与 .model3.json。分层 PSD 是可编辑画稿，项目不生成 .cmo3 编辑器工程。
- [SDL3](https://github.com/libsdl-org/SDL/releases/tag/release-3.4.22) 为 Windows 手柄提供支持。第三方许可随相应成品附带。Windows 程序未签名。
- `npm run audit` 核对要分享到版本库的文件类型和明显的内嵌数据。仍需人工检查文字内容和素材使用范围。
