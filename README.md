# Verve

用摄像头看着你坐姿的小工具。坐姿不对了会在屏幕上给点颜色看看。

---

## 这东西是干嘛的

Verve 会通过你的电脑摄像头捕捉你的头部位置，判断你是不是在弯腰驼背。如果检测到你坐姿不对，屏幕上会出现一层红色光晕提醒你坐直。所有的处理都在你本地电脑上完成，不会有任何视频数据传到网上。

## 怎么用

### 直接运行

项目里带了一个 `run.bat`，双击它就行：

```
.\run.bat
```

它会自动检查项目有没有编译过，没有的话先编译再启动。启动后你会在系统托盘里看到一个小图标。

### 首次使用

第一次打开会弹出一个欢迎窗口，点 "Get Started" 进入校准流程。校准分三步：

1. **坐直** — 保持你觉得舒服的端正坐姿，系统会自动采集几个样本
2. **弯腰** — 像平时累了那样往前趴一下，让系统知道你驼背是什么样子
3. **自然坐姿** — 回到你平时工作的自然姿势

每步大概几秒钟，会自动采集完进入下一步。全部完成后监测就自动开始了。

### 日常工作

检测到弯腰时屏幕边缘会出现红色光晕，坐直了就自动消失。如果你离开座位，屏幕会变模糊（这个功能默认是关的，可以在设置里打开）。

系统托盘右键菜单里有几个选项：

- **Enable / Disable** — 开关监测
- **Recalibrate** — 重新校准
- **Settings** — 调灵敏度、警告颜色那些
- **Analytics** — 看看你今天驼背了多少次（目前是展示数据，还没接入真实统计）

### 快捷键

| 快捷键 | 作用 |
|--------|------|
| Ctrl + Shift + D | 开启/关闭监测 |

快捷键可以在设置里自己改。

## 项目结构

代码大概分三层：

```
Verve/
├── App.xaml / App.xaml.cs          # 程序入口，启动时初始化日志和主窗口
├── MainWindow.xaml / .cs           # 主窗口，但它是隐藏的，主要负责协调各个模块
│
├── Core/
│   └── Models.cs                   # 各种数据结构和枚举定义
│
├── Services/                       # 干活的部分
│   ├── CameraPostureDetector.cs    # 开摄像头、抓帧、人脸检测、算头部位置
│   ├── PostureEngine.cs            # 判断当前姿势好不好、算警告强度、防闪烁
│   ├── SettingsManager.cs          # 读写配置（存在 %APPDATA%\Dorso\settings.json）
│   ├── HotkeyManager.cs            # 注册全局快捷键用的（Win32 API）
│   ├── ScreenLockObserver.cs       # 检测屏幕锁没锁，锁了就不提醒了
│   └── DisplayMonitor.cs           # 监测显示器有没有变化（比如插拔外接屏）
│
├── UI/                             # 界面相关
│   ├── MenuBarManager.cs           # 系统托盘图标和右键菜单
│   ├── BlurOverlayManager.cs       # 离开座位时把屏幕变模糊
│   ├── WarningOverlayManager.cs    # 弯腰时显示红色警告光晕
│   ├── OnboardingWindow.xaml/.cs   # 首次使用的欢迎引导
│   ├── CalibrationWindow.xaml/.cs  # 三步校准向导
│   ├── SettingsWindow.xaml/.cs     # 设置窗口
│   └── AnalyticsWindow.xaml/.cs    # 数据分析（目前是展示数据）
│
├── Assets/
│   └── haarcascade_frontalface_alt2.xml  # OpenCV 用来识别人脸的模型
│
├── run.bat                         # 双击就能跑的启动脚本
├── .gitignore
└── README.md
```

### 各模块具体干什么

**CameraPostureDetector** — 开摄像头、逐帧抓图，用 OpenCV 的 Haar Cascade 检测人脸位置，算出头部在画面里的相对高度。这个高度值就是判断姿势的基础。

**PostureEngine** — 收到 CameraPostureDetector 传过来的头部位置数据，拿它跟校准数据对比，判断是不是在弯腰。弯腰的程度决定了红色光晕的深浅。另外有个防闪烁机制，不会因为姿势在边界上晃来晃去就一闪一闪的。

**WarningOverlayManager** — 创建一个全屏半透明窗口，用红色渐变光晕提醒你。这个窗口是"点击穿透"的，不会影响你正常操作电脑。

**BlurOverlayManager** — 跟 WarningOverlayManager 类似，但用的是系统毛玻璃效果，在你离开座位时把屏幕变模糊。

**SettingsManager** — 配置存在 `%APPDATA%\Dorso\settings.json`，JSON 格式，改了重启才生效。

**CalibrationWindow** — 校准分三步，每步自动采集 3 个样本取平均值，算出你"好姿势"和"坏姿势"的头部位置差异，后面就靠这个来检测。

## 系统要求

- Windows 10 (build 19041+) 或 Windows 11
- 一个能用的摄像头（笔记本自带的或者外接的都行）
- .NET 8.0 运行时（如果没装，`run.bat` 会自动尝试编译，但需要 SDK）

## 配置

设置文件在 `%APPDATA%\Dorso\settings.json`，也可以直接在软件的设置界面里改。

几个关键参数：

- **Intensity** — 红色警告的强弱，范围 0.1~1.0，默认 0.8
- **DeadZone** — 检测宽容度，值越大越不容易误报，范围 0.05~0.5，默认 0.15
- **Warning Color** — 警告光晕的颜色，默认红色，可以改成橙色或蓝色

## 隐私

- 摄像头画面只在本地处理，不会保存、不会上传
- 每一帧分析完就丢了
- 不需要联网
- 配置文件和日志都存在本地

## 许可证

MIT 许可证，爱怎么用怎么用。

这个项目是从 macOS 的 [Dorso](https://github.com/tjohnell/dorso) 移植过来的，感谢原作者的思路。
