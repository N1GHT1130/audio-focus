# AudioFocus

AudioFocus 是一个轻量的 Windows 桌面工具。会议应用或启用的麦克风发声时，自动压低背景音乐。所有启用的来源安静一段时间后，音乐恢复到设定音量。

## 开发原则

- 开始规划或改代码前，先查看 [GitHub Issues](https://github.com/N1GHT1130/audio-focus/issues) 中与当前任务相关的 Issue，确认具体范围、约束和验收条件。
- 每项新任务或新功能都要先在 GitHub 上建立对应的 Issue，写清范围、约束和验收条件，再开始开发。开发计划围绕上面的项目简介展开。
- 完成一个 Issue 后，先提交并推送相关改动到 GitHub。确认远端已收到提交后，再更新该 Issue 的进度、验收结果和提交链接。验收完成后关闭 Issue。
- 用最简单、能实测的方案满足首版要求。先找现成的解决方案和可复用的代码，优先使用 Windows 和 NAudio 已有的能力。
- Code must be organized into logical, small, and reusable functions/modules. Business logic should be strictly separated from input/output handling.
- 先跑通应用间音量控制，再做麦克风触发和音量恢复，最后加基础 WPF 界面。保持实现直接，避免为了将来的功能提前加架构或抽象。
- 每次完成一项任务或一个开发阶段后，在交付说明中写清验收所需的准备、可复现的操作步骤，以及每一步应看到的输出或可观察到的行为，方便用户自行判断是否通过。
