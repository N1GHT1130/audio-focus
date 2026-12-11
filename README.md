# AudioFocus

AudioFocus 是一个面向 Windows 的自动音频压低（audio ducking）项目。线上会议有人说话时，它会降低背景音乐音量。等会议声音和麦克风都安静一段时间，音乐就会恢复到你设定的音量。

**当前进度** · 命令行原型支持应用和麦克风触发、音量渐变与安静后恢复。见 [Issue #3](https://github.com/N1GHT1130/audio-focus/issues/3)。

## 实测降音量和恢复

在 Windows 安装 .NET 10 SDK。从项目根目录运行 `dotnet run`。让两个浏览器使用 Windows 默认播放设备。

1. 暂停 Edge 的声音，让 Chrome 播放 YouTube Music。记下 Windows 音量混合器里的 Chrome 音量，并用 `dotnet run -- msedge chrome 5` 启动。此时 Chrome 保持原音量；如果原音量已低于或等于 5%，请指定更低的上限。
2. 让 Edge 播放测试声音。终端显示 `Trigger: msedge`，Chrome 约 200 毫秒内降到指定的上限，Edge 音量保持原值。
3. 暂停 Edge。连续安静约 2 秒后，终端显示 `Quiet for 2 seconds. Restoring chrome.`，Chrome 在接下来的约 1 秒内恢复到降音量前的设置，终端显示 `chrome restored to …`。程序会继续监听。
4. 再次播放并暂停 Edge。看到恢复提示时立即恢复 Edge 播放，预期 Chrome 在恢复途中重新压低。
5. 在 Chrome 音量压低时按 Enter 或 Ctrl+C，预期 Chrome 恢复原音量，随后程序退出。

可选参数依次为触发进程名、音乐进程名和音量百分比。`--mic` 允许读取默认麦克风电平，但只有指定触发应用的录音会话处于活动状态时才读取。AudioFocus 不会自己开启录音流。见 [Issue #5](https://github.com/N1GHT1130/audio-focus/issues/5)。

## 实测桌面版 Teams 麦克风

1. 让 Teams 使用 Windows 默认麦克风，让 Chrome 播放音乐。运行 `dotnet run -- ms-teams chrome 20 --mic --mic-threshold 5`，并让 Chrome 原音量高于 20%。
2. 进入单人会议，保持 Teams 麦克风静音，继续从音响播放 Chrome。终端应显示 `Microphone: Teams is muted`，Chrome 应保持原音量。若 Teams 已释放录音会话，终端显示 `Microphone: waiting`。
3. 取消 Teams 静音并说话。终端应显示 `Microphone: monitoring`，声音超过阈值时出现 `Trigger: microphone`，Chrome 降至 20%。重新静音后，如果 Teams 播放端也安静，约 2 秒后 Chrome 开始恢复原音量。

AudioFocus 通过 Windows UI Automation 读取桌面版 Teams 英文会议工具栏的静音按钮。按钮状态无法确认时，暂停麦克风这一路。`--mic-threshold` 可单独将麦克风峰值阈值设为 1% 到 99%，默认 1%。使用音响时可从 5% 试起。如果漏音和说话的电平相近，耳机更可靠。见 [Issue #7](https://github.com/N1GHT1130/audio-focus/issues/7)。

复测单人静音会议时，可运行 `dotnet run -- ms-teams chrome 20` 只检查 Teams 播放声。在会议里保持麦克风静音，让 Chrome 播放音乐。预期终端继续等待，Chrome 保持原音量。AudioFocus 会跳过已确认跟随设备混音的 Teams 会话，其他 Teams 播放会话仍参与触发。见 [Issue #6](https://github.com/N1GHT1130/audio-focus/issues/6)。

## 首版使用场景

Chrome 播放 YouTube Music，Teams 或 Zoom 用于开会。同时启用会议应用和本机麦克风作为触发来源。任一来源的声音超过阈值，就压低 Chrome 的音量。会议中短暂停顿时，保持低音量一段时间，避免音乐在每句话之间反复变大。

首版按 Windows 应用音频会话识别和调节音量。同一浏览器里的会议和音乐标签页可能共用会话。使用 Google Meet 网页版时，可让 Edge 负责开会，Chrome 负责播放 YouTube Music。

## 开发路线

1. **首版** · 用 C#、.NET、WPF 和 NAudio 实现来源和目标选择、实时电平、音量渐变、安静后恢复，以及关闭时恢复。
2. **日常使用** · 保存设置、支持系统托盘，处理应用重启和音频设备切换，并打包为独立运行的 Windows 程序。
3. **按需改进** · 在实际使用中评估背景噪音误触发，再决定是否加入人声检测或多套规则。

音频电平检测和音量调节在本机进行。项目计划只读取电平，不保存或上传录音。
