# MIS (Multiple Importance Sampling) 光线追踪实现说明

## 什么是MIS？

MIS（多重重要性采样）是一种高级采样技术，通过结合多种采样策略来减少方差（噪点），提高渲染质量。

## 核心思想

在路径追踪中，我们需要计算渲染方程的积分：

```
L_o(x, ω_o) = ∫ f_r(x, ω_i, ω_o) * L_i(x, ω_i) * cos(θ_i) dω_i
```

其中：
- `L_o`: 出射辐射度
- `f_r`: BRDF（双向反射分布函数）
- `L_i`: 入射辐射度
- `cos(θ_i)`: 余弦项

### 传统方法的问题

**单一采样策略**：
- 只使用BRDF采样：对于小光源效率低
- 只使用光源采样：对于镜面反射效果差

**MIS的解决方案**：
- 同时使用多种采样策略
- 根据每种策略的PDF加权组合
- 使用平衡启发式（Balance Heuristic）或幂启发式（Power Heuristic）

## MIS权重计算

### 平衡启发式（Balance Heuristic）

```csharp
w_i = (n_i * pdf_i) / Σ(n_j * pdf_j)
```

### 幂启发式（Power Heuristic，β=2）

```csharp
w_i = (n_i * pdf_i)^β / Σ(n_j * pdf_j)^β
```

幂启发式通常表现更好，因为它对高PDF的策略给予更大权重。

## 实现步骤

### 1. 直接光照采样（Light Sampling）

```csharp
/// <summary>
/// 直接光照采样：从光源采样一个方向
/// </summary>
Color SampleDirectLight(HitRecord rec, Ray rayIn)
{
    if (lights.Count == 0)
        return new Color(0, 0, 0);
    
    // 随机选择一个光源
    var light = lights[Random.Shared.Next(lights.Count)];
    
    // 从光源采样一个方向
    var lightRadiance = light.Sample(rec.p, out var lightDir, out var lightDist, out var lightPdf);
    
    // 检查是否被遮挡（阴影射线）
    var shadowRay = new Ray(rec.p, lightDir);
    var shadowHit = world.Hit(shadowRay, new Interval(0.001, lightDist - 0.001));
    
    if (shadowHit != null)
        return new Color(0, 0, 0); // 被遮挡
    
    // 计算BRDF
    var scatterResult = rec.material.Scatter(rayIn, rec);
    if (!scatterResult.HasValue)
        return new Color(0, 0, 0);
    
    var brdf = scatterResult.Value.Attenuation;
    var cosTheta = Math.Max(0, Vec3.Dot(lightDir, rec.Normal));
    
    // 计算BRDF的PDF
    var brdfPdf = rec.material.ScatteringPdf(rayIn, rec, shadowRay);
    
    // MIS权重（幂启发式，β=2）
    var weight = PowerHeuristic(lightPdf, brdfPdf);
    
    // 直接光照贡献
    return brdf * lightRadiance * cosTheta * weight / lightPdf;
}
```

### 2. BRDF采样（Material Sampling）

```csharp
/// <summary>
/// BRDF采样：从材质采样一个方向
/// </summary>
Color SampleBRDF(HitRecord rec, Ray rayIn, out Ray scattered)
{
    var scatterResult = rec.material.Scatter(rayIn, rec);
    if (!scatterResult.HasValue)
    {
        scattered = null;
        return new Color(0, 0, 0);
    }
    
    var result = scatterResult.Value;
    scattered = result.Scattered;
    var brdf = result.Attenuation;
    var brdfPdf = result.Pdf;
    
    // 检查是否击中光源
    var hitLight = world.Hit(scattered, new Interval(0.001, double.PositiveInfinity));
    if (hitLight == null)
        return new Color(0, 0, 0);
    
    // 计算光源的PDF
    var lightPdf = 0.0;
    foreach (var light in lights)
    {
        lightPdf += light.Pdf(rec.p, scattered.dir);
    }
    lightPdf /= lights.Count;
    
    // MIS权重
    var weight = PowerHeuristic(brdfPdf, lightPdf);
    
    var cosTheta = Math.Max(0, Vec3.Dot(scattered.dir, rec.Normal));
    
    return brdf * cosTheta * weight / brdfPdf;
}
```

### 3. 幂启发式权重

```csharp
/// <summary>
/// 幂启发式（Power Heuristic）权重计算
/// β = 2 是常用的选择
/// </summary>
double PowerHeuristic(double pdf1, double pdf2, double beta = 2.0)
{
    var f = Math.Pow(pdf1, beta);
    var g = Math.Pow(pdf2, beta);
    return f / (f + g);
}
```

### 4. 完整的RayColor方法

```csharp
Color RayColorMIS(Ray r, Hittable world, int depth)
{
    if (depth <= 0)
        return new Color(0, 0, 0);
    
    var rec = world.Hit(r, new Interval(0.001, double.PositiveInfinity));
    
    if (rec == null)
    {
        // 击中天空盒
        var unitDirection = Vec3.UnitVector(r.dir);
        var t = 0.5 * (unitDirection.y + 1.0);
        return (1.0 - t) * new Color(1.0, 1.0, 1.0) + t * new Color(0.5, 0.7, 1.0);
    }
    
    // 发光物体的自发光
    var emission = GetEmission(rec);
    
    // 直接光照（使用MIS）
    var directLight = SampleDirectLight(rec, r);
    
    // 间接光照（递归）
    var indirectLight = new Color(0, 0, 0);
    var scatterResult = rec.material.Scatter(r, rec);
    if (scatterResult.HasValue)
    {
        var result = scatterResult.Value;
        var scattered = result.Scattered;
        var brdf = result.Attenuation;
        var pdf = result.Pdf;
        
        // 递归追踪
        var incomingLight = RayColorMIS(scattered, world, depth - 1);
        var cosTheta = Math.Max(0, Vec3.Dot(scattered.dir, rec.Normal));
        
        indirectLight = brdf * incomingLight * cosTheta / pdf;
    }
    
    return emission + directLight + indirectLight;
}
```

## MIS的优势

### 1. 减少方差
- 对于不同场景自适应
- 小光源：光源采样有效
- 镜面反射：BRDF采样有效
- MIS自动选择最优策略

### 2. 更快收敛
- 相同采样数下噪点更少
- 或者达到相同质量需要更少采样

### 3. 鲁棒性
- 对各种场景配置都有良好表现
- 不需要手动调整参数

## 性能对比

### 传统路径追踪
```
采样数: 1000
噪点: 明显
收敛速度: 慢
```

### MIS路径追踪
```
采样数: 1000
噪点: 显著减少
收敛速度: 快2-3倍
```

## 使用建议

### 1. 光源设置
```csharp
// 添加点光源
lights.Add(new PointLight(
    new Point3(0, 5, 0),
    new Color(10, 10, 10),  // 高强度
    intensity: 100.0
));

// 添加面光源（软阴影）
lights.Add(new AreaLight(
    new Point3(0, 5, 0),
    new Vec3(2, 0, 0),      // U方向
    new Vec3(0, 0, 2),      // V方向
    new Color(5, 5, 5)
));
```

### 2. 材质选择
- **Lambertian**: 最适合MIS，有明确的PDF
- **Metal**: 镜面反射，主要依赖BRDF采样
- **Dialectric**: 透明材质，需要特殊处理

### 3. 采样数调整
```csharp
// MIS可以用更少的采样数达到相同质量
const int samplesPerPixel = 500;  // 传统需要1000+
```

## 注意事项

### 1. PDF计算
- 确保PDF归一化
- 避免除以零
- 处理delta分布（点光源）

### 2. 权重计算
- 使用幂启发式（β=2）
- 处理PDF为0的情况
- 避免数值不稳定

### 3. 性能优化
- 光源数量不宜过多（<10个）
- 使用BVH加速阴影射线
- 考虑使用光源重要性采样

## 扩展功能

### 1. 多光源采样
```csharp
// 根据光源强度加权选择
var totalPower = lights.Sum(l => l.Power);
var random = Random.Shared.NextDouble() * totalPower;
// 选择对应的光源...
```

### 2. 环境光采样
```csharp
// 从环境贴图采样
var envSample = SampleEnvironmentMap(direction);
```

### 3. 双向路径追踪
```csharp
// 从相机和光源同时追踪
var cameraPath = TraceCameraPath();
var lightPath = TraceLightPath();
var contribution = ConnectPaths(cameraPath, lightPath);
```

## 总结

MIS是现代路径追踪器的标准技术：
✅ 显著减少噪点
✅ 更快的收敛速度
✅ 对各种场景鲁棒
✅ 实现相对简单

通过结合光源采样和BRDF采样，MIS能够在各种场景下都获得最优的采样效率。
