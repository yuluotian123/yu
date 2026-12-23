# 大剑整帧来源与复核

`index.json` 的 `exposures` 按动作记录每次显示的图集格号。用格号查 `imagegen`、`comfyui` 或 `paired` 的 `selections[].cell`，可找到来源和选帧参数。序号从 0 开始。文件位置相对 `sources/`，MOV 位置相对 ComfyUI 的 `output/`。

### 首尾帧动作

`paired/` 归档七条 MP4、实际工作流和首尾输入图。取剑、三路背回与背剑走路取自本机 MiniMax H3。飞身重劈复用已生成的 Seedance 2.6 原片，回手接入本机 H3 生成的过渡。重放 Seedance 工作流会产生费用，以下核验全部在本地运行。

- 六段共 160 次曝光，包含 10 个沿用的项目端点和 150 个新图集格。源帧号从 0 计，`raw_sha256` 对应解码后连续的 RGB24 字节。每个格子的 `sample_rgb24` 依次为采样步长、横向原点、纵向原点。将画布坐标乘以步长、加上原点再向下取整，即得到该可见像素的原片坐标。
- 保留原文件名后，`paired/finisher.mp4` 的 F31 对应游戏第三击第 22 帧。F79 有重影，未选用。新版本保持原角色的首尾姿势、技能事件与引擎前移。
- 回手用 `press80.png` 和 `drag.png` 作首尾图。从 `paired/relax.mp4` 的 F1 至 F38 选出 18 张完整画面，作为第三击第 32 至 49 帧。第 50 帧直接复用拖剑 B 待机首帧。
- 使用 `node assets/textures/sprites/amber_fox_style_v2/greatsword_draw/sources/generation/verify.cjs --paired-ffmpeg ffmpeg` 解码 MP4，核对每个可见像素与原片帧。下方的 MOV 校验参数只适用于早期绿幕视频。

### 早期原图和绿幕视频

- `../imagegen/` 保存原图和原始请求 JSON。提示词中的工程绝对路径按原样保留，核验只读归档内的相对路径。参考图按请求中的顺序记录，包括早期姿态和只作参考的原片。仅 `selections` 中的图格作为成品。
- `workflows/` 和 `phases/` 分别是工作流和镜头记录。索引含任务 UUID、原片名、SHA-256、请求与实际帧数。大体积 MOV 及其解码缓存单独保留。视频帧的 `raw_sha256` 取自 RGB48 PNG 文件，`rgb48be_sha256` 取自解码后的大端像素，可以跨 PNG 压缩设置复核。
- `references/` 与 `controls/` 只用于参考与引导，可能包含人工调整。每张成品取自一张 ImageGen 图格或一帧 H3 视频。图格按 `source_rect` 取样，少数格子按 `sheet_exclude_from_xy` 中的行、列排除右下相邻格。视频按 `crop` 取样、去绿幕、排除少于 15 像素的孤点并作整帧位移。最终哈希覆盖恢复至 640 × 640 的完整 RGBA8。
- 拖剑和下段跑步沿用 `yu-draw16` 的两段原片，请求 33 帧，MOV 样本表与实际解码均为 39 帧。旧工作流的 `is_changed` 沿用同一模板缓存值。索引将它记为 `template_hash`，控制图真实哈希用项目留存的输入 PNG 和历史记录核对。其他跑跳来自 `yu-fullb`。

## 核验

在工程根目录运行以下命令。需要 Node.js 20 或更高版本，无需安装 npm 包。

```sh
node assets/textures/sprites/amber_fox_style_v2/greatsword_draw/sources/generation/verify.cjs
```

默认核对归档文件哈希、ImageGen 重采样、清单来源、动作选帧及全部图集格的像素。要逐帧复核视频，可在同一命令后追加以下参数。

- `--movies <output目录>` 核对 MOV 哈希、内嵌工作流、输入及样本表。
- `--movies <output目录> --ffmpeg ffmpeg` 额外逐条解码 MOV，比对选中帧的 RGB48 像素，并重新取样核对 RGBA。可用 `--temp <目录>` 指定已有的临时目录。
- `--raw <result目录>` 核对原始解码缓存 `<镜头>/raw/NNN.png`，重新取样核对 RGBA。

复制进工程前可用 `--project <工程根目录>` 核对指定图集，或用 `--sources-only` 跳过图集检查。未提供原片或缓存时，视频部分只能核对来源记录、归档文件和图集，无法独立复算视频帧。
