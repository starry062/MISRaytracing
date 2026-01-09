namespace 光线追踪.raytracer;

using static Raylib_cs.Raymath;
using Raylib_cs;
using static Raylib_cs.Raylib;
using Material = 光线追踪.scene.Material;
using Point3 = Vec3;
using Color = Vec3;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Globalization;
using System.Threading;

public class RayTracer
{
    //DrawImage的锁对象
    private readonly object imageLock = new object();
    private readonly object sceneLock = new object();
    private HittableList world;
    private Camera camera;
    private Image img;
    private Texture2D texture;
    private const int imgWidth = 1280;
    private const double aspectRatio = 16.0 / 9.0;
    private const int imgHeight = (int)(imgWidth / aspectRatio);
    private const int samplesPerPixel = 1000;
    
    // 预览模式设置
    private const int movingSamplesPerPixel = 1;   // 交互移动时：1spp，尽快出图
    private const int movingMaxDepth = 2;          // 交互移动时：更低深度，加速响应
    private const int previewSamplesPerPixel = 4;  // 停止移动后的预览采样（低质量但快速）
    private const int previewMaxDepth = 3;         // 预览时的最大深度
    private const int normalMaxDepth = 8;          // 正常渲染的最大深度
    private bool isPreviewMode = false;            // 是否处于预览模式
    private int framesSinceLastMove = 0;           // 自上次移动以来的帧数
    private const int framesBeforeFullRender = 30; // 停止移动后多少帧开始完整渲染

    private bool isDirty = true;
    private bool isRendering = false;
    private bool needsReset = false;
    private bool isPaused = false;  // 渲染暂停标志
    
    // 管理器
    private StatusManager status = new StatusManager();
    private UIManager uiManager;
    private BackgroundRenderer? renderer;
    private CameraController? cameraController;
    
    //颜色缓冲区
    private Color[] pixelColor = new Color[imgWidth * imgHeight];
    //累积缓冲区
    private Vec3[] accumulateColor = new Vec3[imgWidth * imgHeight];

    // 光源列表（用于MIS直接光照采样）
    private List<Light> lights = new List<Light>();

    private sealed record class ModelEntry(string Name, Hittable Object);
    private sealed record class LightEntry(string Name, Light Light, Hittable Proxy);

    private readonly List<ModelEntry> loadedModels = new List<ModelEntry>();
    private readonly List<LightEntry> addedLights = new List<LightEntry>();

    private enum BackgroundMode
    {
        NaturalSky = 0,
        SolidColor = 1,
    }

    private BackgroundMode backgroundMode = BackgroundMode.NaturalSky;
    private Color solidBackgroundColor = new Color(0.1, 0.1, 0.1);

    /// <summary>
    /// 初始化光线追踪器的状态与 UI（不创建窗口，也不开始渲染）。
    /// </summary>
    public RayTracer()
    {
        Array.Fill<Vec3>(accumulateColor, new Vec3(0, 0, 0));
        Array.Fill(pixelColor, new Point3(0, 0, 0));
        
        // 初始化UI管理器
        uiManager = new UIManager(imgWidth, imgHeight, status);
        
        // 订阅UI事件
        uiManager.OnLoadModel += LoadModelFromInput;
        uiManager.OnClearModelPath += () => uiManager.ClearModelPath();
        uiManager.OnResetScene += ResetSceneFromUi;
        uiManager.OnCreateSphere += CreateSphereFromInput;
        uiManager.OnResetSphereInputs += () => 
        {
            uiManager.ResetSphereInputs();
            status.SetMessage("Values reset");
        };
        uiManager.OnCreateLight += CreateLightFromInput;
        uiManager.OnResetLightInputs += () =>
        {
            uiManager.ResetLightInputs();
            status.SetMessage("Light values reset");
        };
        uiManager.OnBackgroundChanged += ApplyBackgroundFromUi;
        uiManager.OnRemoveModel += RemoveModelAt;
        uiManager.OnClearModels += ClearModels;
        uiManager.OnRemoveLight += RemoveLightAt;
        uiManager.OnClearLights += ClearLights;
        uiManager.OnTogglePause += paused =>
        {
            isPaused = paused;
            renderer?.SetPaused(isPaused);
            status.SetMessage(isPaused ? "Rendering paused" : "Rendering resumed");
        };

        uiManager.SetModelItems(Array.Empty<string>());
        uiManager.SetLightItems(Array.Empty<string>());
    }

    /// <summary>
    /// 计算一条射线在场景中的颜色（路径追踪：循环散射直到达到深度或逃逸到背景）。
    /// </summary>
    /// <param name="r">要追踪的射线。</param>
    /// <param name="world">可命中物体集合。</param>
    /// <param name="depth">最大反弹深度（越大越慢但更真实）。</param>
    /// <returns>线性空间的 RGB 颜色（0~1 近似范围）。</returns>
    private Color GetBackgroundColor(Ray ray)
    {
        if (backgroundMode == BackgroundMode.SolidColor)
            return solidBackgroundColor;

        var unitDirection = Vec3.UnitVector(ray.dir);
        var t = 0.5 * (unitDirection.y + 1.0);
        return (1.0 - t) * new Color(1.0, 1.0, 1.0) + t * new Color(0.5, 0.7, 1.0);
    }

    /// <summary>
    /// MIS 直接光照估计（Lambertian）：
    /// - 通过“光源采样（NEE）”连接光源
    /// - 使用幂启发式（Power Heuristic）在光源采样 PDF 与 BRDF PDF 之间计算权重
    ///
    /// 说明：BRDF 采样那一支（即散射射线直接命中发光体）并不在此函数里加，
    /// 而是在 <see cref="RayColor"/> 中“命中发光材质时”使用 MIS 权重来加，避免重复计数。
    /// </summary>
    private Color EstimateDirectLightMisLambertian(Ray rayIn, HitRecord rec, Hittable world, Lambertian lambertian)
    {
        Light[] lightSnapshot;
        lock (sceneLock)
        {
            if (lights.Count == 0)
                return new Color(0, 0, 0);

            lightSnapshot = lights.ToArray();
        }

        if (lightSnapshot.Length == 0)
            return new Color(0, 0, 0);

        var albedo = lambertian.albedo.Value(rec.u, rec.v, rec.p);
        Color result = new Color(0, 0, 0);

        foreach (var light in lightSnapshot)
        {
            var Li = light.Sample(rec.p, out var toLightDir, out var distance, out var pdf);
            if (pdf <= 0.0 || distance <= 0.001)
                continue;

            var cosTheta = Vec3.Dot(rec.Normal, toLightDir);
            if (cosTheta <= 0.0)
                continue;

            var shadowRay = new Ray(rec.p + 0.001 * rec.Normal, toLightDir);
            var occluder = world.Hit(shadowRay, new Interval(0.001, distance - 0.001));
            if (occluder != null)
                continue;

            var f = albedo / Math.PI;

            // BRDF 的 PDF（Lambertian: cos/pi），用于 MIS 权重
            var brdfPdf = lambertian.ScatteringPdf(rayIn, rec, shadowRay);

            // 点光源属于 delta 分布：它不能被 BRDF 随机方向“撞上”，所以这里权重固定为 1。
            // 对于面光源（AreaLight），Pdf() 为非零，MIS 才有意义。
            var lightPdfForMis = light.Pdf(rec.p, toLightDir);
            var weight = (lightPdfForMis <= 0.0) ? 1.0 : PowerHeuristic(pdf, brdfPdf);

            result += f * Li * (cosTheta * weight / pdf);
        }

        return result;
    }

    /// <summary>
    /// 幂启发式（Power Heuristic），beta=2 是渲染里最常用的默认选择。
    /// w = (pdfA^2) / (pdfA^2 + pdfB^2)
    /// </summary>
    private static double PowerHeuristic(double pdfA, double pdfB, double beta = 2.0)
    {
        pdfA = Math.Max(0.0, pdfA);
        pdfB = Math.Max(0.0, pdfB);

        var a = Math.Pow(pdfA, beta);
        var b = Math.Pow(pdfB, beta);
        var denom = a + b;
        return denom <= 0.0 ? 0.0 : (a / denom);
    }

    /// <summary>
    /// 计算“从某点沿某方向”的光源 PDF（用于 MIS 的另一侧权重计算）。
    /// 这里使用“均匀选择一个光源”的混合分布：pdf = average(light.Pdf)。
    /// </summary>
    private double PdfLights(Point3 point, Vec3 direction, Light[] lightSnapshot)
    {
        if (lightSnapshot.Length == 0)
            return 0.0;

        double pdf = 0.0;
        foreach (var light in lightSnapshot)
            pdf += light.Pdf(point, direction);

        return pdf / lightSnapshot.Length;
    }

    private Color RayColor(Ray r, Hittable world, int depth)
    {
        Ray currentRay = r;
        Color throughput = new Color(1.0, 1.0, 1.0);
        Color radiance = new Color(0.0, 0.0, 0.0);

        // 用于“BRDF 采样命中发光体”时的 MIS 权重：
        // 如果上一跳是可评估 PDF 的漫反射（Lambertian），则在命中光源时用 MIS 权重加 emission，避免与 NEE 重复计数。
        bool lastBounceWasLambertian = false;
        double lastScatterPdf = 0.0;
        Point3 lastBouncePoint = new Point3(0, 0, 0);

        for (int bounce = 0; bounce < depth; bounce++)
        {
            var rec = world.Hit(currentRay, new Interval(0.001, double.PositiveInfinity));
            if (rec == null)
            {
                radiance += throughput * GetBackgroundColor(currentRay);
                break;
            }

            if (rec.material == null)
                break;

            // 对发光材质的处理：
            // - 摄像机直接看到光源（bounce==0）：直接加 emission
            // - 或上一跳不是 Lambertian（例如镜面/折射）：也直接加 emission（无法做有效的 MIS）
            // - 否则：这是“BRDF 采样直接命中光源”的那一支，使用 MIS 权重，避免与 NEE 重复计数
            var emitted = rec.material.Emitted(currentRay, rec);
            if (emitted.x != 0.0 || emitted.y != 0.0 || emitted.z != 0.0)
            {
                if (bounce == 0 || !lastBounceWasLambertian)
                {
                    radiance += throughput * emitted;
                }
                else
                {
                    Light[] lightSnapshot;
                    lock (sceneLock)
                        lightSnapshot = lights.ToArray();

                    var lightPdf = PdfLights(lastBouncePoint, currentRay.dir, lightSnapshot);
                    var weight = PowerHeuristic(lastScatterPdf, lightPdf);
                    radiance += throughput * emitted * weight;
                }
            }

            // 直接光照（NEE + MIS 权重）：仅对 Lambertian 启用（当前只有它提供可用的 ScatteringPdf）。
            if (rec.material is Lambertian lambertian)
                radiance += throughput * EstimateDirectLightMisLambertian(currentRay, rec, world, lambertian);

            var scatterResult = rec.material.Scatter(currentRay, rec);
            if (!scatterResult.HasValue)
                break;

            var result = scatterResult.Value;

            // 记录上一跳信息：只有 Lambertian 的 PDF 与 ScatteringPdf 是一致且可用于 MIS 的。
            lastBounceWasLambertian = rec.material is Lambertian && result.Pdf > 0.0;
            lastScatterPdf = lastBounceWasLambertian ? result.Pdf : 0.0;
            lastBouncePoint = rec.p;

            throughput = throughput * result.Attenuation;
            currentRay = result.Scattered;
        }

        return radiance;
    }

    /// <summary>
    /// 标记渲染需要重置（主线程侧），实际的累积清空由后台渲染器在收到新请求后完成。
    /// </summary>
    private void ResetRender()
    {
        needsReset = false;
    }

    /// <summary>
    /// 从 UI 输入框读取路径并异步加载模型到场景中。
    /// </summary>
    private void LoadModelFromInput()
    {
        string input = uiManager.ModelPathInput;
        if (string.IsNullOrWhiteSpace(input))
        {
            status.SetWarning("Please enter file path");
            return;
        }

        double scale = 1.0;
        if (!TryParseDouble(uiManager.ModelScaleInput, out scale))
        {
            status.SetWarning("Invalid scale value");
            return;
        }
        scale = Math.Clamp(scale, 0.01, 100.0);

        double posX = 0, posY = 0, posZ = 0;
        if (!TryParseDouble(uiManager.ModelPosXInput, out posX) ||
            !TryParseDouble(uiManager.ModelPosYInput, out posY) ||
            !TryParseDouble(uiManager.ModelPosZInput, out posZ))
        {
            status.SetWarning("Invalid position value");
            return;
        }
        var basePosition = new Point3(posX, posY, posZ);
        
        Task.Run(() =>
        {
            try
            {
                var filePath = input.Trim('"', '\'');
                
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
                    scale: scale,
                    position: basePosition,
                    useBVH: true,
                    autoPlace: uiManager.ModelAutoPlace,
                    groundY: -0.5,
                    desiredZ: -1.5
                );
                
                lock (sceneLock)
                {
                    world.add(model);
                    loadedModels.Add(new ModelEntry(Path.GetFileName(filePath), model));
                    RefreshUiLists_NoLock();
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

    private static bool TryParseDouble(string text, out double value)
    {
        text = (text ?? string.Empty).Trim();
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
               double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    private void ApplyBackgroundFromUi()
    {
        backgroundMode = uiManager.SelectedBackgroundType == 1 ? BackgroundMode.SolidColor : BackgroundMode.NaturalSky;

        if (TryParseDouble(uiManager.BackgroundRInput, out var r) &&
            TryParseDouble(uiManager.BackgroundGInput, out var g) &&
            TryParseDouble(uiManager.BackgroundBInput, out var b))
        {
            solidBackgroundColor = new Color(
                Math.Clamp(r, 0.0, 1.0),
                Math.Clamp(g, 0.0, 1.0),
                Math.Clamp(b, 0.0, 1.0)
            );
        }

        needsReset = true;
        status.SetMessage(backgroundMode == BackgroundMode.NaturalSky ? "Sky: Natural" : "Sky: Solid");
    }

    private void CreateLightFromInput()
    {
        if (!TryParseDouble(uiManager.LightXInput, out var x) ||
            !TryParseDouble(uiManager.LightYInput, out var y) ||
            !TryParseDouble(uiManager.LightZInput, out var z))
        {
            status.SetWarning("Invalid light position");
            return;
        }

        if (!TryParseDouble(uiManager.LightColorRInput, out var r) ||
            !TryParseDouble(uiManager.LightColorGInput, out var g) ||
            !TryParseDouble(uiManager.LightColorBInput, out var b))
        {
            status.SetWarning("Invalid light color");
            return;
        }

        if (!TryParseDouble(uiManager.LightIntensityInput, out var intensity))
        {
            status.SetWarning("Invalid intensity");
            return;
        }

        if (!TryParseDouble(uiManager.LightRadiusInput, out var radius))
        {
            status.SetWarning("Invalid radius");
            return;
        }

        var pos = new Point3(x, y, z);
        var color = new Color(Math.Clamp(r, 0.0, 1.0), Math.Clamp(g, 0.0, 1.0), Math.Clamp(b, 0.0, 1.0));
        intensity = Math.Clamp(intensity, 0.0, 1_000_000.0);
        radius = Math.Clamp(radius, 0.01, 10.0);

        lock (sceneLock)
        {
            var pointLight = new PointLight(pos, color, intensity);
            var proxy = new Sphere(pos, radius, new DiffuseLight(color * intensity));

            lights.Add(pointLight);

            // 放一个可见的发光球，方便观察光源位置（也能作为小面光源参与路径追踪）
            world.add(proxy);
            addedLights.Add(new LightEntry($"Point ({x:F2},{y:F2},{z:F2})", pointLight, proxy));
            RefreshUiLists_NoLock();
            needsReset = true;
        }

        status.SetSuccess($"Light added at ({x:F2},{y:F2},{z:F2})");
    }

    private void RefreshUiLists_NoLock()
    {
        uiManager.SetModelItems(loadedModels.Select(m => m.Name));
        uiManager.SetLightItems(addedLights.Select(l => l.Name));
    }

    private void RemoveModelAt(int index)
    {
        lock (sceneLock)
        {
            if (index < 0 || index >= loadedModels.Count)
                return;

            var entry = loadedModels[index];
            loadedModels.RemoveAt(index);
            world.Objects.Remove(entry.Object);
            RefreshUiLists_NoLock();
            needsReset = true;
        }

        status.SetMessage("Model removed");
    }

    private void ClearModels()
    {
        lock (sceneLock)
        {
            foreach (var entry in loadedModels)
                world.Objects.Remove(entry.Object);

            loadedModels.Clear();
            RefreshUiLists_NoLock();
            needsReset = true;
        }

        status.SetMessage("Models cleared");
    }

    private void RemoveLightAt(int index)
    {
        lock (sceneLock)
        {
            if (index < 0 || index >= addedLights.Count)
                return;

            var entry = addedLights[index];
            addedLights.RemoveAt(index);
            lights.Remove(entry.Light);
            world.Objects.Remove(entry.Proxy);
            RefreshUiLists_NoLock();
            needsReset = true;
        }

        status.SetMessage("Light removed");
    }

    private void ClearLights()
    {
        lock (sceneLock)
        {
            foreach (var entry in addedLights)
                world.Objects.Remove(entry.Proxy);

            addedLights.Clear();
            lights.Clear();
            RefreshUiLists_NoLock();
            needsReset = true;
        }

        status.SetMessage("Lights cleared");
    }

    private void ResetSceneFromUi()
    {
        ClearModels();
        ClearLights();
        status.SetMessage("Scene reset");
    }

    /// <summary>
    /// 从控制台读取模型路径并异步加载（保留的旧入口，当前主要用 UI 输入框）。
    /// </summary>
    private void LoadModelFromFile()
    {
        try
        {
            status.SetMessage("Enter file path in console");
            Console.WriteLine("\n=== Model Import ===");
            Console.WriteLine("Enter full path (OBJ, FBX, GLTF, STL, etc.):");
            Console.WriteLine("Example: C:\\Models\\bunny.obj");
            Console.Write("File path: ");
            
            // 在后台线程等待用户输入
            Task.Run(() =>
            {
                try
                {
                    string? filePath = Console.ReadLine();
                    
                    if (string.IsNullOrWhiteSpace(filePath))
                    {
                        status.SetMessage("Cancelled");
                        Console.WriteLine("Import cancelled");
                        return;
                    }
                    
                    // 移除引号（如果用户复制粘贴路径时带了引号）
                    filePath = filePath.Trim('"', '\'');
                    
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
                    
                    lock (sceneLock)
                    {
                        world.add(model);
                        loadedModels.Add(new ModelEntry(Path.GetFileName(filePath), model));
                        RefreshUiLists_NoLock();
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
        catch (Exception ex)
        {
            status.SetError($"Error: {ex.Message}");
        }
    }

    /// <summary>
    /// 处理一帧的相机输入；内部委托给 <see cref="CameraController"/>。
    /// </summary>
    private void HandleCameraControls()
    {
        // 相机输入逻辑已提取到 CameraController
        if (cameraController == null)
            return;

        if (cameraController.Update())
            needsReset = true;
    }
    
    /// <summary>
    /// 从 UI 输入参数创建一个球体并加入场景。
    /// </summary>
    private void CreateSphereFromInput()
    {
        try
        {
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
            
            lock (sceneLock)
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
    
    /// <summary>
    /// 旧的同步渲染接口（原本在主线程逐 sample 渲染）；
    /// 现在渲染迁移到后台线程，这里只保留占位以减少重构影响。
    /// </summary>
    /// <param name="currentSample">当前 sample 序号。</param>
    /// <param name="maxDepth">最大追踪深度。</param>
    private void DrawPictureWithDepth(int currentSample, int maxDepth)
    {
        // 旧的同步渲染路径已改为后台线程渲染。
        // 保留空实现以避免大量重构时的调用链断裂。
    }

    /// <summary>
    /// 旧的同步渲染接口（调用默认深度）。当前不再使用。
    /// </summary>
    private void DrawPicture(int currentSample)
    {
        DrawPictureWithDepth(currentSample, normalMaxDepth);
    }

    /// <summary>
    /// 更早的同步渲染实现（逐像素调用 Raylib.ImageDrawPixel）。当前不再使用。
    /// </summary>
    private void DrawPictureOld(int currentSample)
    {
        Random random = new Random();
        Parallel.For(0, imgHeight, j =>
        {
            for (int i = 0; i < imgWidth; i++)
            {
                int index = j * imgWidth + i;
                Color color = new Color(0, 0, 0);
                var u = (i + random.NextDouble()) / (imgWidth - 1);
                var v = -((j + random.NextDouble()) / (imgHeight - 1)) + 1;
                Ray ray = camera.GetRay(u, v);
                color = RayColor(ray, world, 8);
                accumulateColor[index] = accumulateColor[index] + color; // Explicitly use '+' operator
                Vec3 avg = accumulateColor[index] / currentSample;
                float r = (float)Math.Clamp(avg.x, 0.0, 0.999);
                float g = (float)Math.Clamp(avg.y, 0.0, 0.999);
                float b = (float)Math.Clamp(avg.z, 0.0, 0.999);
                //给ImageDrawPixel加锁
                lock (imageLock)
                {
                    Raylib.ImageDrawPixel(ref img, i, j,
                    new Raylib_cs.Color((int)(r * 255), (int)(g * 255), (int)(b * 255), 255));
                }
            }
        });

    }
    /// <summary>
    /// 启动窗口、进入主循环：处理输入/UI，并把渲染工作交给后台渲染器。
    /// </summary>
    public unsafe void Run()
    {
        // 改进的相机设置：从斜上方看向原点，更大的视野
        lock (sceneLock)
        {
            camera = new Camera(
                new Point3(3, 3, -6),      // 位置：斜上方，更远
                new Point3(0, 0, 0),       // 看向：原点
                new Vec3(0, 1, 0),         // 上方向
                60,                        // 视野：更大的角度
                aspectRatio
            );
        }

        world = new HittableList();
        
        // 地面（灰色）
        var materialGround = new Lambertian(new Color(0.5, 0.5, 0.5));
        var groundSphere = new Sphere(new Point3(0.0, -100.5, 0), 100.0, materialGround);
        world.add(groundSphere);
        lock (sceneLock)
        {
            loadedModels.Add(new ModelEntry("Builtin: Ground", groundSphere));
            RefreshUiLists_NoLock();
        }
         
        // 原点标记（红色球体，用于参考）
        var originSphere = new Sphere(
            new Point3(0, 0, 0), 
            0.5, 
            new Lambertian(new Color(1, 0, 0))
        );
        world.add(originSphere);
        lock (sceneLock)
        {
            loadedModels.Add(new ModelEntry("Builtin: Origin", originSphere));
            RefreshUiLists_NoLock();
        }

        // 可选：加载3D模型示例（需要模型文件）
        // 取消注释以下代码来加载模型：
        /*
        try
        {
            var modelMaterial = new Lambertian(new Color(0.7, 0.3, 0.3));
            var model = ModelLoader.LoadModel(
                "models/bunny.obj",  // 替换为你的模型文件路径
                modelMaterial,
                scale: 1.0,
                position: new Point3(0, -0.5, -1.5),
                useBVH: true
            );
            world.add(model);
            Console.WriteLine("模型加载成功！");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"模型加载失败: {ex.Message}");
        }
        */

        // 可选：对整个场景构建BVH加速结构
        // 对于包含大量物体的场景，这会显著提高性能
        // 取消注释以下代码来启用BVH：
        // Console.WriteLine("正在构建场景BVH...");
        // world = new HittableList(new BVHNode(world));
        // Console.WriteLine("BVH构建完成");

        InitWindow(imgWidth, imgHeight, $"RayTrace in a weekend");

        SetTraceLogLevel(Raylib_cs.TraceLogLevel.Warning);
        SetTargetFPS(60);
        img = GenImageColor(imgWidth, imgHeight, Raylib_cs.Color.Blank);
        texture = LoadTextureFromImage(img);

        renderer = new BackgroundRenderer(imgWidth, imgHeight, (ray, w, depth) => RayColor(ray, w, depth));
        renderer.Start();
        cameraController = new CameraController(camera, sceneLock);
        RequestRenderFromCurrentScene(samplesPerPixel, normalMaxDepth);
        
        Console.WriteLine("\n=== 光线追踪渲染器 ===");
        Console.WriteLine("窗口已打开，右侧有控制面板");
        Console.WriteLine("点击'导入模型'按钮可以加载3D模型\n");
        
        //Drawing in CPU
        while (!WindowShouldClose())
        {
            // 处理相机控制
            HandleCameraControls();
            
            // 检测是否正在移动
            if (needsReset)
            {
                // 相机正在移动，进入预览模式
                isPreviewMode = true;
                framesSinceLastMove = 0;
                ResetRender();
                // 交互移动阶段：1spp，尽快刷新画面
                RequestRenderFromCurrentScene(movingSamplesPerPixel, movingMaxDepth);
            }
            else if (isPreviewMode)
            {
                // 相机停止移动，计数帧数
                framesSinceLastMove++;

                // 刚停止移动的第一帧：切到稍高的预览采样，让画面快速变干净一些
                if (framesSinceLastMove == 1)
                {
                    ResetRender();
                    RequestRenderFromCurrentScene(previewSamplesPerPixel, previewMaxDepth);
                }
                
                // 如果停止移动超过阈值，退出预览模式
                if (framesSinceLastMove >= framesBeforeFullRender)
                {
                    isPreviewMode = false;
                    ResetRender();
                    RequestRenderFromCurrentScene(samplesPerPixel, normalMaxDepth);
                }
            }
            
            // 根据模式选择采样数和深度（用于UI显示；实际渲染由后台线程按 RequestRender 参数执行）
            int targetSamples = isPreviewMode ? previewSamplesPerPixel : samplesPerPixel;

            renderer?.TryUploadToTexture(texture);

            int sampleForUi = renderer?.CompletedSamples ?? 0;
            int maxSamplesForUi = renderer?.TargetSamples ?? targetSamples;
            
            //Drawing in GPU
            BeginDrawing();
            ClearBackground(Raylib_cs.Color.RayWhite);
            DrawTexture(texture, 0, 0, Raylib_cs.Color.White);
            
            // 绘制UI面板
            uiManager.DrawUI(sampleForUi, maxSamplesForUi, isPaused);
            
            // 绘制控制提示
            uiManager.DrawCameraControlHints();
            
            // 显示预览模式指示器
            if (isPreviewMode)
            {
                uiManager.DrawPreviewModeIndicator();
            }
            
            // 显示暂停指示器
            if (isPaused)
            {
                DrawText("PAUSED", 10, 40, 20, Raylib_cs.Color.Red);
            }
            
            EndDrawing();
        }

        renderer?.Dispose();
        UnloadTexture(texture);
        UnloadImage(img);
        CloseWindow();
    }

    /// <summary>
    /// 从当前场景与相机创建快照并提交给后台渲染器（避免渲染线程与主线程争用可变对象）。
    /// </summary>
    /// <param name="targetSamples">目标采样数。</param>
    /// <param name="maxDepth">最大追踪深度。</param>
    private void RequestRenderFromCurrentScene(int targetSamples, int maxDepth)
    {
        if (targetSamples <= 0)
            targetSamples = 1;

        Hittable worldSnapshot;
        BackgroundRenderer.CameraSnapshot cameraSnapshot;

        lock (sceneLock)
        {
            var listSnapshot = new HittableList();
            listSnapshot.Objects = new List<Hittable>(world.Objects);
            worldSnapshot = listSnapshot;

            cameraSnapshot = new BackgroundRenderer.CameraSnapshot(
                camera.origin,
                camera.lowerLeftCorner,
                camera.horizontal,
                camera.vertical
            );
        }

        renderer?.RequestRender(worldSnapshot, cameraSnapshot, targetSamples, maxDepth);
    }
}
