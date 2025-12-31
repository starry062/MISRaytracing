# BVH加速和模型导入功能说明

## 新增功能

### 1. BVH (Bounding Volume Hierarchy) 加速结构
BVH是一种空间划分数据结构，可以显著提高光线追踪的性能，特别是对于包含大量物体的场景。

#### 主要类：
- **AABB.cs**: 轴对齐包围盒，用于快速射线-盒子相交测试
- **BVHNode.cs**: BVH树节点，递归地将场景物体分组

#### 使用方法：
```csharp
// 创建物体列表
var world = new HittableList();
world.add(new Sphere(new Point3(0, 0, -1), 0.5, material1));
world.add(new Sphere(new Point3(1, 0, -1), 0.5, material2));
// ... 添加更多物体

// 构建BVH加速结构
var bvhWorld = new BVHNode(world);

// 在光线追踪中使用BVH
var hitRecord = bvhWorld.Hit(ray, interval);
```

### 2. 模型导入功能 (Assimp.NET)
支持导入多种3D模型格式，包括OBJ, FBX, GLTF, STL等。

#### 主要类：
- **Triangle.cs**: 三角形图元，使用Möller–Trumbore算法进行射线-三角形相交测试
- **ModelLoader.cs**: 模型加载器，使用Assimp.NET加载3D模型

#### 支持的文件格式：
.obj, .fbx, .dae, .gltf, .glb, .blend, .3ds, .ase, .ifc, .xgl, .zgl, .ply, .dxf, .lwo, .lws, .lxo, .stl, .x, .ac, .ms3d, .cob, .scn等

#### 使用方法：

##### 基本用法：
```csharp
// 加载模型（自动使用BVH加速）
var material = new Lambertian(new Color(0.8, 0.3, 0.3));
var model = ModelLoader.LoadModel("path/to/model.obj", material);

// 添加到场景
world.add(model);
```

##### 高级用法（带参数）：
```csharp
var material = new Metal(new Color(0.8, 0.8, 0.8), 0.3);
var model = ModelLoader.LoadModel(
    filePath: "path/to/model.obj",
    material: material,
    scale: 0.5,                          // 缩放到50%
    position: new Point3(0, -1, -2),     // 位置偏移
    useBVH: true                         // 使用BVH加速（推荐）
);

world.add(model);
```

## 在RayTracer.cs中的使用示例

```csharp
public void Run()
{
    camera = new Camera(new Point3(0, 1, -4), new Point3(0, 0, 0), new Vec3(0, 1, 0), 45, aspectRatio);

    world = new HittableList();
    
    // 添加地面
    var materialGround = new Lambertian(new Color(0.8, 0.8, 0.0));
    world.add(new Sphere(new Point3(0.0, -100.5, -1.0), 100.0, materialGround));
    
    // 添加一些球体
    var materialCenter = new Dialectric(2.0);
    var materialLeft = new Metal(new Color(0.8, 0.8, 0.8), 0.5);
    world.add(new Sphere(new Point3(0.0, 0.0, -1.0), 0.5, materialCenter));
    world.add(new Sphere(new Point3(-1.0, 0.0, -2.0), 0.5, materialLeft));
    
    // 加载3D模型（例如：兔子模型）
    try
    {
        var modelMaterial = new Lambertian(new Color(0.7, 0.3, 0.3));
        var bunnyModel = ModelLoader.LoadModel(
            "models/bunny.obj",      // 模型文件路径
            modelMaterial,
            scale: 2.0,              // 放大2倍
            position: new Point3(2, -0.5, -1.5),
            useBVH: true             // 使用BVH加速
        );
        world.add(bunnyModel);
        Console.WriteLine("模型加载成功！");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"模型加载失败: {ex.Message}");
    }
    
    // 对整个场景构建BVH（可选，如果场景物体很多）
    // var bvhWorld = new BVHNode(world);
    // 然后在RayColor中使用bvhWorld而不是world
    
    // ... 其余代码保持不变
}
```

## 性能提示

1. **对于复杂模型（>1000三角形）**：始终使用BVH加速（`useBVH: true`）
2. **对于包含多个模型的场景**：可以对整个场景再构建一次BVH
3. **模型缩放**：根据场景需要调整scale参数，避免模型过大或过小
4. **材质选择**：
   - Lambertian: 漫反射材质（哑光表面）
   - Metal: 金属材质（镜面反射）
   - Dialectric: 透明材质（玻璃、水等）

## 注意事项

1. 确保模型文件路径正确
2. 大型模型可能需要较长的加载和BVH构建时间
3. 模型的坐标系可能需要调整（通过scale和position参数）
4. 如果模型显示不正确，尝试调整相机位置和朝向

## 示例场景

创建一个包含球体和导入模型的混合场景：

```csharp
// 地面
world.add(new Sphere(new Point3(0, -1000, 0), 1000, 
    new Lambertian(new Color(0.5, 0.5, 0.5))));

// 玻璃球
world.add(new Sphere(new Point3(0, 1, 0), 1.0, 
    new Dialectric(1.5)));

// 金属球
world.add(new Sphere(new Point3(-4, 1, 0), 1.0, 
    new Metal(new Color(0.7, 0.6, 0.5), 0.0)));

// 导入的模型
var modelMat = new Lambertian(new Color(0.4, 0.2, 0.1));
var model = ModelLoader.LoadModel("teapot.obj", modelMat, 0.5, new Point3(4, 0, 0));
world.add(model);

// 构建整个场景的BVH
var bvhWorld = new BVHNode(world);
