# Verve

> **保持活力，保持姿态** — Verve 是一款智能姿势监测应用，帮助你养成良好的坐姿习惯。

Verve 是基于 macOS 版 Dorso 项目移植的 Windows 版本，使用 WPF + .NET 8.0 开发，通过摄像头实时监测你的坐姿，当检测到弯腰驼背时，会在屏幕上显示温和的红色警告提示。

## ✨ 功能特性

### 🎯 核心功能

- **实时姿势监测**：通过电脑摄像头实时分析你的头部位置，判断坐姿是否正确
- **智能校准**：三步校准流程，让 Verve 学习你的个人姿势特征
- **渐进式警告**：检测到弯腰时显示温和的红色渐变光晕，不会遮挡屏幕内容
- **点击穿透**：警告覆盖层支持鼠标穿透，不影响正常使用电脑
- **最强置顶**：警告覆盖层始终显示在所有窗口之上

### 🖥️ 系统集成

- **系统托盘图标**：应用在后台运行，通过托盘图标访问所有功能
- **全局快捷键**：`Ctrl + Shift + D` 快速切换启用/禁用状态
- **多显示器支持**：自动适配主显示器
- **屏幕锁定检测**：屏幕锁定时自动暂停监测，解锁后恢复

### 📊 数据管理

- **设置持久化**：所有配置自动保存到本地
- **个性化配置**：可调整检测灵敏度、警告强度等参数
- **数据隐私**：所有处理在本地完成，摄像头数据不会上传或存储

## 📋 系统要求

| 项目       | 最低要求                           | 推荐配置                   |
| -------- | ------------------------------ | ---------------------- |
| **操作系统** | Windows 10 19041+ / Windows 11 | Windows 11             |
| **.NET** | .NET 8.0 SDK / Runtime         | .NET 8.0 SDK           |
| **摄像头**  | 720p 及以上                       | 1080p 及以上              |
| **显示器**  | 1280x720 及以上                   | 1920x1080 及以上          |
| **CPU**  | Intel i3 / AMD Ryzen 3         | Intel i5 / AMD Ryzen 5 |

## 🚀 快速开始

### 安装方式

#### 方式一：从源码构建

```bash
# 克隆仓库
git clone https://github.com/redjoker2025/Verve.git
cd Verve

# 安装依赖
dotnet restore

# 构建项目
dotnet build --configuration Release

# 运行项目
dotnet run --project Verve.csproj
```

#### 方式二：直接运行

```bash
# 使用提供的批处理文件
.\run.bat
```

### 首次使用

1. **启动应用**：运行后会在系统托盘显示图标
2. **欢迎界面**：首次启动会显示欢迎窗口
3. **开始校准**：点击 "Get Started →" 进入校准流程
4. **三步校准**：
   - 第1步：坐直，保持良好姿势（约1.5秒）
   - 第2步：故意向前弯腰（约1.5秒）
   - 第3步：回到自然坐姿（约1.5秒）
5. **完成校准**：点击 "完成校准"，监测自动开始

## 📁 项目结构

```
Verve/
├── Verve.csproj                # .NET 8.0 WPF 项目配置
├── App.xaml / App.xaml.cs      # 应用入口点
├── MainWindow.xaml / .cs       # 主窗口协调器
│
├── Core/
│   └── Models.cs               # 数据模型和枚举定义
│
├── Services/                   # 业务逻辑层
│   ├── CameraPostureDetector.cs    # OpenCV 摄像头捕获与姿势检测
│   ├── PostureEngine.cs            # 姿势分析引擎（灵敏度、延迟控制）
│   ├── SettingsManager.cs          # JSON 配置持久化（Newtonsoft.Json）
│   ├── HotkeyManager.cs            # Win32 全局热键注册
│   ├── ScreenLockObserver.cs       # 屏幕锁定状态监测
│   └── DisplayMonitor.cs           # 多显示器支持
│
├── UI/                         # 用户界面层
│   ├── MenuBarManager.cs           # 系统托盘图标和右键菜单
│   ├── BlurOverlayManager.cs       # DWM 模糊覆盖层（离开座位时）
│   ├── WarningOverlayManager.cs    # 红色渐变警告覆盖层（弯腰时）
│   ├── SettingsWindow.xaml/.cs     # 设置窗口
│   ├── CalibrationWindow.xaml/.cs  # 校准向导窗口
│   ├── OnboardingWindow.xaml/.cs   # 欢迎引导窗口
│   └── AnalyticsWindow.xaml/.cs    # 数据分析窗口
│
├── Assets/                     # 资源文件
│   └── haarcascade_frontalface_alt2.xml  # OpenCV 人脸检测模型
│
├── LICENSE                     # MIT 许可证
├── .gitignore                  # Git 忽略规则
├── run.bat                     # 快速运行批处理
├── run-debug.bat               # 调试模式运行
└── README.md                   # 项目说明文档
```

## ⚙️ 配置说明

### 设置文件位置

```
%APPDATA%\Verve\settings.json
```

### 默认配置

```json
{
  "IsEnabled": true,
  "IsCalibrated": false,
  "PreferredSource": "Camera",
  "ActiveProfile": {
    "Name": "Default",
    "Intensity": 0.8,
    "DeadZone": 0.15,
    "WarningOnsetDelay": 3.0
  }
}
```

### 参数说明

| 参数                    | 说明        | 范围         | 默认值  |
| --------------------- | --------- | ---------- | ---- |
| **Intensity**         | 警告红屏强度    | 0.1 - 1.0  | 0.8  |
| **DeadZone**          | 检测死区（宽容度） | 0.05 - 0.5 | 0.15 |
| **WarningOnsetDelay** | 警告延迟（秒）   | 0 - 10     | 3.0  |

### 快捷键

| 快捷键                | 功能        |
| ------------------ | --------- |
| `Ctrl + Shift + D` | 切换启用/禁用状态 |

## 🔒 隐私说明

Verve 非常重视用户隐私：

- ✅ **本地处理**：所有姿势分析在本地完成，无需联网
- ✅ **实时处理**：摄像头帧实时分析后立即丢弃，不会保存
- ✅ **无数据上传**：不会向任何服务器发送摄像头数据或个人信息
- ✅ **无广告追踪**：不包含任何广告或追踪代码

## 🤝 贡献指南

欢迎贡献代码！请遵循以下步骤：

1. Fork 本仓库
2. 创建功能分支：`git checkout -b feature/your-feature`
3. 提交更改：`git commit -m "feat: add your feature"`
4. 推送到远程：`git push origin feature/your-feature`
5. 创建 Pull Request

### 代码规范

- 使用 C# 12 特性
- 遵循 .NET 编码规范
- 使用 `var` 而非显式类型（除必要情况）
- 使用 `null!` 而非 `null` 注释
- 保持代码简洁，避免冗余注释

## 📄 许可证

本项目采用 MIT 许可证 - 查看 [LICENSE](LICENSE) 文件了解详情。

本项目是基于 macOS 版 Dorso 项目的衍生作品。

## 📞 支持

如有问题或建议，请通过以下方式联系：

- **GitHub Issues**：<https://github.com/redjoker2025/Verve/issues>
- **项目地址**：<https://github.com/redjoker2025/Verve>

***

**保持活力，保持姿态** 💪
