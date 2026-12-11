# 与 port17 的关系

本目录是 `rimworld-android-port` 的子项目，依赖移植层的以下接口：

- `PortMobile.Touch.Apply(int type, int id, Vector2 pos)` —— 触摸入口（Harmony 前缀接管）
- `PortMobile.KeyWheel.GlfwKey(KeyCode)` —— KeyCode → GLFW 键码
- `glfw` 注入函数：`glfwAndroidInjectCursor / Button / Key / Scroll`
- `PortMobile.InputMode.setting` —— 鼠标模式切换
- `PortMobile.LatchedKey.Shift` —— 相机加速
- `Verse.Window.InnerWindowOnGUI` —— 窗口内绘制（实验）
- `Find.CameraDriver` / `Find.WorldCameraDriver` —— 相机平移与缩放

移植层更新时若改动以上接口，本模组需要同步。
