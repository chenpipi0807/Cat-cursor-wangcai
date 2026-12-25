是的 我家猫叫旺财哈哈哈哈

<img src="docs/wangcai.jpg" alt="旺财本人，趴在键盘上监督开发" width="420">

我基于 [@bitan_builds](https://x.com/bitan_builds) 的 [Cat cursor](https://cat-cursor-xi.vercel.app/#play) 复刻了一个桌面版，主角换成了我家旺财。我优化了追逐和转身，增加了蓄力扑球、蹭球打盹、长按拎起、落地回弹等动作。现在它不光占着我的键盘，还能占着你的桌面。

# 旺财 · Cat Cursor for Desktop

一只住在桌面上的橘白猫。鼠标慢慢挪，它假装没看见；你拨一下毛线球，它就顾不上你了。

> **非官方复刻，致敬原作。** 这是对原网页交互体验的重新实现，不是官方移植或原站源码镜像。也推荐看看[原作的动作页](https://cat-cursor-xi.vercel.app/#sheet)。

![旺财抬爪、拍球和冲刺](play.png)

### 下载桌面版

[Windows 10 / 11 x64](https://github.com/chenpipi0807/Cat-cursor-wangcai/releases/latest/download/WangCai-Windows-x64.zip) · [Mac M 系列](https://github.com/chenpipi0807/Cat-cursor-wangcai/releases/latest/download/WangCai-osx-arm64.zip) · [Mac Intel](https://github.com/chenpipi0807/Cat-cursor-wangcai/releases/latest/download/WangCai-osx-x64.zip) · [全部版本与校验值](https://github.com/chenpipi0807/Cat-cursor-wangcai/releases)

下载后先解压，退出旧版再运行。Mac 版仅使用本地开发签名，没有 Apple 公证，Windows 版未做商业签名。公开下载包不含第三方音效。

桌面版用 C# 重新实现骨架、动作、绘制与系统窗口，不替换系统指针。仓库不含原站脚本、录音或提取的动作数据。除了开头这张旺财本尊的照片，所有动作展示图都来自本项目的渲染器，程序运行不需要这些图片。

## 逗逗它

让指针**划过毛线球，不用按键**。球按划动方向滚出去，撞边会反弹。此时把鼠标移开，旺财会优先追球；再拨一次可以改变方向。球独立留在桌面，位于猫后面，不会盖住脸。

想看完整动作，打开菜单选 **去玩球**，然后停一会儿。旺财压低身子，扭两下屁股，扑出去，推着球跑。有时它把球拢到鼻尖，闭眼蹭一蹭，趴在旁边睡觉。它会慢慢睁眼、伸懒腰，再看指针离得多远，决定追上去还是留在原地。

自主玩球有 **144 种组合**，并非 144 个独立动画。4 种起手（盯住、歪头、试探抬爪、眨眼）× 3 条接近路线（直进、左绕、右绕）× 4 种击球（左、右、双爪、连续推）× 3 种收尾（蹭球入睡、坐下洗脸、伸懒腰）。一轮不重复抽取。空间太小会缩短路线，手动拨球则跳过准备直接追。

![玩球到睡醒的五组连续采样，每行从左到右](docs/play-sequence.png)

把鼠标挪到旺财身边画一小段弧线，看眼神先动、脑袋跟上。想逗它冲刺，快速左右来回晃几次。左键、右键、左右键几乎同时按下，分别对应左爪、右爪和双爪。

**办公模式（默认）**：正常使用鼠标时猫和毛线球都不拦截点击、拖选和滚轮。旺财在指针旁边活动，靠得太近会走开，不再对画面做局部透明处理。停手时它只主动玩附近的球；手动拨球或选择「去玩球」仍可让它跑远。

**居家模式**：旺财贴近跟随，不主动躲开，能自己跑去玩远处的球。按住猫身 0.35 秒即可拎起来。Windows 托盘或 Mac 菜单栏可切换两种模式。

**两种模式都支持 Ctrl + 左键拖动**：先按住 Ctrl（Mac 为 Control），旺财在近处时就不会躲开。把指针放到猫身，按左键立即拎起，松开左键放下。不用切换模式，单独按 Ctrl 不会拎猫。

![偷看、突然冲刺、出爪和拎起的四个动作组](docs/pointer-sequence.png)

### 认认旺财

大耳朵、黑豆眼、两块不对称的橘色头斑，中间是白色的鼻梁。正面看左小右大，耳内是粉色皮肤，耳背是橘白相间的毛。后脑和左后腿是白的，只有右后腿带橘斑。

![头顶、正脸、斜侧和后脑](docs/crown.png)
![同一花色转身一圈，每格相差 22.5 度](docs/turn.png)
![深浅桌面上的左右花色](docs/coat.png)

## 桌面控制

Windows 右键通知区域的猫咪图标；Mac 点击菜单栏的「旺财」。如果旧版正在运行，请先从菜单退出，再运行新版。

- **找回旺财**：解除隐藏与暂停，回到鼠标附近。**召回毛线球**：把球放回当前屏幕。
- **显示骨骼**：查看实时求解的四肢、脊柱与尾巴。也可以关闭玩具或点击出爪，调整大小、暂停、隐藏或退出。
- **声音**：控制点击和呼噜反馈。仓库不分发录音。请自备有权使用的 PCM 16 位单声道 WAV：`pat.wav`、`pats.wav`、`purr.wav`，放到程序旁的 `Sounds` 目录。Mac 打包时可将音频目录作为 `bundle.py` 的第三个参数，在签名前复制到应用资源目录。
- 仅在本机计算。不上传或保存鼠标轨迹。快捷拎起只查询 Ctrl 修饰键状态，不记录按键，不设置开机自启。

<details><summary>更多角度、基础动作和骨架</summary>

![旺财多角度造型与真实骨架](preview.png)

</details>

## 从源码运行

**Windows 10 / 11 x64**（.NET Framework 4.8）：在仓库根目录运行：

```powershell
powershell -File .\build.ps1
```

脚本会生成动作图，执行行为回归，短暂创建真实的猫窗、球窗和托盘自检。测试通过后双击 `旺财-2.3.2.exe`。用 `-Headless` 可跳过窗口和演示图，仅运行模拟测试与编译。

**macOS 12+ 实验版**（构建需要 .NET 8 SDK）：

```sh
dotnet run --project Mac/WangCai.Mac.csproj -c Release
```

如需打包，以下以 Apple Silicon 为例。Intel 改为 `osx-x64`。第二步使用 Python 3 与 [rcodesign](https://github.com/indygreg/apple-platform-rs) 生成本地开发签名。

```sh
dotnet publish Mac/WangCai.Mac.csproj -r osx-arm64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -c Release -o publish/osx-arm64
python3 Mac/bundle.py publish/osx-arm64 rcodesign
```

在 Mac 上可把 `rcodesign` 替换为系统的 `codesign`。打包校验不能代替真机交互测试。请不要关闭系统安全保护。

## 自动发布

在 [GitHub Actions](https://github.com/chenpipi0807/Cat-cursor-wangcai/actions/workflows/release.yml) 选择 **Run workflow** 可试编译三个平台，不会发布。维护者在准备好的提交上推送 `v主版本.次版本.修订号` 格式的新标签即可正式发布，例如 `git tag v2.3.1`、`git push origin v2.3.1`。三个构建都通过后，工作流把压缩包和 SHA-256 校验清单一起放入 GitHub Releases。

## 实现与测试

`Behavior.cs` 判断什么时候追、扑、睡或醒；`Motion.cs` 计算转向、步态和三维关节；`Play.cs` 负责拨球、摩擦、反弹和击球；`PetArt.cs` 把体积投影为带花纹的贴纸轮廓。两个平台共享这一套逻辑，分别由 `Desktop.cs` 与 `Mac/MacApp.cs` 呈现。

`Program.cs` 与 `Gallery.cs` 用模拟指针轨迹测试行为，不向系统发送鼠标事件。上面的两张动作表使用固定时间步长驱动实际控制器，每行从左到右取六个时刻，以猫为中心重新构图。它们不是运行时播放的序列帧。
