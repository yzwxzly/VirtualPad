# VirtualPad-subproject-1.0.0
rimworld-android-port/
  mods/
    VirtualPad/
      About/About.xml
      Assemblies/VirtualPad.dll
      Languages/ChineseSimplified/Keyed/VirtualPad.xml
Languages/English/Keyed/VirtualPad.xml
      Source/
      README. mods/VirtualPad

平滑缩放 + 放宽范围（兼容 Camera+）

- 按住缩放键：每帧按时间比例平滑改变相机尺寸（约 6 格/秒），不再是滚轮一格一格跳
- 单击：一小步（约 6%）
- 缩放范围不再写死 6至90，只保留 1至500 的兜底，实际上下限交给游戏和 Camera+
  （Camera+ 会把范围拉得更大，之前会被我们的限制截断）
- 速度仍由 速度页 →“缩放速度”控制

测试要点
- 按住拉近/拉远：顺滑、松开即停
- 装了 Camera+ 时：能缩放到它允许的更远处/更近处，不被截断
- 
      PORT-INTEGRATION.mdTouch.KeyWheel/Inject/InputMode/LatchedKey/InnerWindowOnGUI/相机
      build.sh
      .gitignore
