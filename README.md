# 光线追踪

基于 C# 的实时交互式路径追踪练习项目。使用 Raylib-cs 渲染窗口与 UI，AssimpNet 导入模型，支持基础材质、点光源与 BVH 加速结构，并提供简单的场景编辑面板。

## 功能概览
- 路径追踪渲染（含直接光照 MIS）
- BVH 加速结构
- 模型导入与自动摆放（AssimpNet）
- 内置 UI：模型/球体/灯光创建与管理
- 相机交互控制（旋转、移动、缩放）

## 运行方式
```bash
dotnet run
```

## 交互说明
- 右键拖动：旋转相机
- 鼠标滚轮：缩放
- WASD：水平移动
- Q/E：上下移动
- 方向键：旋转

## 依赖
- .NET 9.0
- Raylib-cs 7.0.2
- AssimpNet 5.0.0-beta1

## 目录结构
- `raytracer/` 渲染核心
- `util/` UI 与工具类
- `scene/` 材质/相机/光照
- `hittable/` 可命中物体与 BVH
- `resources/` 模型资源示例
