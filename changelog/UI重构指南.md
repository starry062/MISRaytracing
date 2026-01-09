# UI重构指南 - 分离UI和渲染逻辑

## 概述

已创建独立的`UIManager`类来处理所有UI相关逻辑，现在需要重构`RayTracer.cs`来使用它。

## 已完成的工作

### ✅ 1. 创建了三个独立的类

#### StatusManager.cs
- 管理所有状态消息
- 线程安全
- 提供语义化的方法（SetSuccess, SetError等）

#### UIManager.cs  
- 管理所有UI绘制和交互
- 使用事件回调与主程序通信
- 完全独立于渲染逻辑

## 需要在RayTracer.cs中进行的更改

### 第1步：删除UI相关字段

删除这些字段（已移到UIManager）：
```csharp
// 删除这些
private string modelPathInput = "";
private bool isInputActive = false;
private int currentTab = 0;
private string sphereXInput = "0";
private string sphereYInput = "0";
// ... 等等所有UI输入字段
```

### 第2步：添加UIManager实例

```csharp
public class RayTracer
{
    // ... 其他字段
    
    private StatusManager status = new StatusManager();
    private UIManager uiManager;
    
    public RayTracer()
    {
        Array.Fill<Vec3>(accumulateColor, new Vec3(0, 0, 0));
        Array.Fill(pixelColor, new Point3(0, 0, 0));
        
        // 初始化UI管理器
        uiManager = new UIManager(imgWidth, imgHeight, status);
        
        // 订阅UI事件
        uiManager.OnLoadModel += LoadModelFromInput;
        uiManager.OnClearModelPath += () => uiManager.ClearModelPath();
        uiManager.OnResetScene += () => needsReset = true;
        uiManager.OnCreateSphere += CreateSphereFromInput;
        uiManager.OnResetSphereInputs += () => 
        {
            uiManager.ResetSphereInputs();
            status.SetMessage("Values reset");
        };
    }
}
```

### 第3步：删除所有UI绘制方法

删除这些方法（已移到UIManager）：
```csharp
// 删除这些方法
private void DrawUI(int currentSample) { }
private void DrawModelLoadTab(...) { }
private void DrawSphereCreationTab(...) { }
private void DrawSmallInput(...) { }
private void DrawCameraControlHints() { }
private void DrawTabs(...) { }
private void DrawMaterialRadioButtons(...) { }
```

### 第4步：简化LoadModelFromInput

```csharp
private void LoadModelFromInput()
{
    if (string.IsNullOrWhiteSpace(uiManager.ModelPathInput))
    {
        status.SetWarning("Please enter file path");
        return;
    }
    
    Task.Run(() =>
    {
        try
        {
            var filePath = uiManager.ModelPathInput.Trim('"', '\'');
            
            if (!File.Exists(filePath))
            {
                status.SetError("File not found");
                return;
            }
            
            status.SetLoading("Loading model");
            
            var modelMaterial = new Lambertian(new Color(0.7, 0.3, 0.3));
            var model = ModelLoader.LoadModel(
                filePath,
                modelMaterial,
                scale: 1.0,
                position: new Point3(0, -0.5, -1.5),
                useBVH: true
            );
            
            lock (imageLock)
            {
                world.add(model);
                needsReset = true;
            }
            
            status.SetSuccess($"Model loaded: {Path.GetFileName(filePath)}");
        }
        catch (Exception ex)
        {
            status.SetError($"Load failed: {ex.Message}");
        }
    });
}
```

### 第5步：简化CreateSphereFromInput

```csharp
private void CreateSphereFromInput()
{
    try
    {
        // 从UIManager获取输入值
        double x = string.IsNullOrEmpty(uiManager.SphereXInput) ? 0 : double.Parse(uiManager.SphereXInput);
        double y = string.IsNullOrEmpty(uiManager.SphereYInput) ? 0 : double.Parse(uiManager.SphereYInput);
        double z = string.IsNullOrEmpty(uiManager.SphereZInput) ? 0 : double.Parse(uiManager.SphereZInput);
        double radius = string.IsNullOrEmpty(uiManager.SphereRadiusInput) ? 0.5 : double.Parse(uiManager.SphereRadiusInput);
        
        double r = string.IsNullOrEmpty(uiManager.ColorRInput) ? 0.7 : double.Parse(uiManager.ColorRInput);
        double g = string.IsNullOrEmpty(uiManager.ColorGInput) ? 0.3 : double.Parse(uiManager.ColorGInput);
        double b = string.IsNullOrEmpty(uiManager.ColorBInput) ? 0.3 : double.Parse(uiManager.ColorBInput);
        
        radius = Math.Clamp(radius, 0.1, 5.0);
        r = Math.Clamp(r, 0.0, 1.0);
        g = Math.Clamp(g, 0.0, 1.0);
        b = Math.Clamp(b, 0.0, 1.0);
        
        Material material;
        switch (uiManager.SelectedMaterialType)
        {
            case 0:
                material = new Lambertian(new Color(r, g, b));
                break;
            case 1:
                double fuzz = string.IsNullOrEmpty(uiManager.FuzzInput) ? 0.0 : double.Parse(uiManager.FuzzInput);
                fuzz = Math.Clamp(fuzz, 0.0, 1.0);
                material = new Metal(new Color(r, g, b), fuzz);
                break;
            case 2:
                double refIdx = string.IsNullOrEmpty(uiManager.RefIdxInput) ? 1.5 : double.Parse(uiManager.RefIdxInput);
                refIdx = Math.Clamp(refIdx, 1.0, 3.0);
                material = new Dialectric(refIdx);
                break;
            default:
                material = new Lambertian(new Color(r, g, b));
                break;
        }
        
        var sphere = new Sphere(new Point3(x, y, z), radius, material);
        
        lock (imageLock)
        {
            world.add(sphere);
            needsReset = true;
        }
        
        status.SetSuccess($"Sphere created at ({x:F2},{y:F2},{z:F2})");
    }
    catch (Exception ex)
    {
        status.SetError($"Create failed: {ex.Message}");
    }
}
```

### 第6步：删除ResetSphereInputs方法

这个方法已经在UIManager中了，不需要在RayTracer中保留。

### 第7步：简化Run方法中的UI绘制

在`Run()`方法的渲染循环中，替换：

```csharp
// 之前
DrawUI(sample);
DrawCameraControlHints();
if (isPreviewMode)
{
    DrawText("PREVIEW MODE", 10, 10, 20, Raylib_cs.Color.Orange);
}

// 之后
uiManager.DrawUI(sample, samplesPerPixel);
uiManager.DrawCameraControlHints();
if (isPreviewMode)
{
    uiManager.DrawPreviewModeIndicator();
}
```

## 重构后的架构

```
┌─────────────────────────────────────┐
│         RayTracer.cs                │
│  (核心渲染逻辑)                      │
│                                     │
│  - 场景管理                          │
│  - 光线追踪计算                      │
│  - 相机控制                          │
│  - 渲染循环                          │
│                                     │
│  使用 ↓                             │
└─────────────────────────────────────┘
         │              │
         ↓              ↓
┌──────────────┐  ┌──────────────┐
│ UIManager    │  │StatusManager │
│              │  │              │
│ - UI绘制     │  │ - 状态消息   │
│ - 用户交互   │  │ - 线程安全   │
│ - 事件触发   │  │ - 日志输出   │
└──────────────┘  └──────────────┘
```

## 优势

### 1. 关注点分离
- **RayTracer**: 专注于渲染
- **UIManager**: 专注于UI
- **StatusManager**: 专注于状态

### 2. 可维护性
- 每个类职责单一
- 代码更容易理解
- 修改UI不影响渲染

### 3. 可测试性
- 可以独立测试UI逻辑
- 可以独立测试渲染逻辑
- 可以模拟事件

### 4. 可扩展性
- 添加新UI元素只需修改UIManager
- 添加新状态类型只需修改StatusManager
- 不影响核心渲染代码

## 事件驱动模型

UIManager使用事件来通知RayTracer用户操作：

```csharp
// UIManager中
public event Action? OnLoadModel;
public event Action? OnCreateSphere;

// 用户点击按钮时
if (isLoadHovered && IsMouseButtonPressed(MouseButton.Left))
{
    OnLoadModel?.Invoke();  // 触发事件
}

// RayTracer中订阅
uiManager.OnLoadModel += LoadModelFromInput;  // 响应事件
```

## 总结

通过这次重构：
- ✅ UI逻辑完全独立
- ✅ 渲染逻辑更清晰
- ✅ 代码更易维护
- ✅ 架构更专业
- ✅ 符合SOLID原则

RayTracer.cs从约800行减少到约500行，代码更加清晰和专注！
