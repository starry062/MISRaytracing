namespace 光线追踪;

using static Raylib_cs.Raymath;
using Raylib_cs;
using static Raylib_cs.Raylib;
using Point3 = Vec3;
using Color = Vec3;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Globalization;

public class RayTracer
{
    //DrawImage的锁对象
    private readonly object imageLock = new object();
    private HittableList world;
    private Camera camera;
    private Image img;
    private Texture2D texture;
    private const int imgWidth = 1280;
    private const double aspectRatio = 16.0 / 9.0;
    private const int imgHeight = (int)(imgWidth / aspectRatio);
    private const int samplesPerPixel = 1000;
    private const int uiPanelWidth = 250; // UI面板宽度

    private bool isDirty = true;
    private bool isRendering = false;
    private bool needsReset = false;
    private string statusMessage = "就绪";
    
    //颜色缓冲区
    private Color[] pixelColor = new Color[imgWidth * imgHeight];
    //累积缓冲区
    private Vec3[] accumulateColor = new Vec3[imgWidth * imgHeight];

    public RayTracer()
    {
        Array.Fill<Vec3>(accumulateColor, new Vec3(0, 0, 0));
        Array.Fill(pixelColor, new Point3(0, 0, 0));
    }

    private Color RayColor(Ray r, Hittable world, int depth)
    {
        Ray current_ray = r;
        Color attenuation = new Color(1.0, 1.0, 1.0);
        for (int i = 1; i < depth; i++)
        {
            var rec = world.Hit(current_ray, new Interval(0.001, double.PositiveInfinity));
            if (rec != null)
            {
                var scatterResult = rec.material.Scatter(current_ray, rec);
                if (scatterResult.HasValue)
                {
                    var result = scatterResult.Value;
                    current_ray = result.Scattered;
                    attenuation = attenuation * result.Attenuation;
                }
                else
                {
                    return new Color(0, 0, 0);
                }
            }
            else
            {
                var unitDirection = Vec3.UnitVector(current_ray.dir);
                var t = 0.5 * (unitDirection.y + 1.0);
                var background = (1.0 - t) * new Color(1.0, 1.0, 1.0) + t * new Color(0.5, 0.7, 1.0);
                return attenuation * background;
            }
        }
        return new Color(0,0,0);
    }

    private void ResetRender()
    {
        Array.Fill<Vec3>(accumulateColor, new Vec3(0, 0, 0));
        img = GenImageColor(imgWidth, imgHeight, Raylib_cs.Color.Blank);
        UnloadTexture(texture);
        texture = LoadTextureFromImage(img);
        needsReset = false;
    }

    private void DrawUI(int currentSample)
    {
        // 绘制半透明背景面板
        DrawRectangle(imgWidth - uiPanelWidth, 0, uiPanelWidth, imgHeight, 
            new Raylib_cs.Color(30, 30, 30, 220));
        
        int yPos = 20;
        int xPos = imgWidth - uiPanelWidth + 20;
        
        // 标题
        DrawText("光线追踪控制面板", xPos, yPos, 20, Raylib_cs.Color.White);
        yPos += 40;
        
        // 显示当前采样数
        DrawText($"采样: {currentSample}/{samplesPerPixel}", xPos, yPos, 16, Raylib_cs.Color.LightGray);
        yPos += 30;
        
        // 显示状态
        DrawText($"状态: {statusMessage}", xPos, yPos, 14, Raylib_cs.Color.Yellow);
        yPos += 40;
        
        // 导入模型按钮
        var btnRect = new Rectangle(xPos, yPos, 200, 40);
        var mousePos = GetMousePosition();
        bool isHovered = CheckCollisionPointRec(mousePos, btnRect);
        
        DrawRectangleRec(btnRect, isHovered ? 
            new Raylib_cs.Color(70, 130, 180, 255) : 
            new Raylib_cs.Color(50, 100, 150, 255));
        DrawRectangleLinesEx(btnRect, 2, Raylib_cs.Color.White);
        DrawText("导入模型", (int)(btnRect.X + 50), (int)(btnRect.Y + 10), 18, Raylib_cs.Color.White);
        
        // 检测按钮点击
        if (isHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            LoadModelFromFile();
        }
        
        yPos += 60;
        
        // 重置场景按钮
        var resetBtnRect = new Rectangle(xPos, yPos, 200, 40);
        bool isResetHovered = CheckCollisionPointRec(mousePos, resetBtnRect);
        
        DrawRectangleRec(resetBtnRect, isResetHovered ? 
            new Raylib_cs.Color(180, 70, 70, 255) : 
            new Raylib_cs.Color(150, 50, 50, 255));
        DrawRectangleLinesEx(resetBtnRect, 2, Raylib_cs.Color.White);
        DrawText("重置场景", (int)(resetBtnRect.X + 50), (int)(resetBtnRect.Y + 10), 18, Raylib_cs.Color.White);
        
        if (isResetHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            needsReset = true;
        }
        
        yPos += 60;
        
        // 使用说明
        DrawText("使用说明:", xPos, yPos, 16, Raylib_cs.Color.White);
        yPos += 25;
        DrawText("- 点击导入模型按钮", xPos, yPos, 12, Raylib_cs.Color.LightGray);
        yPos += 20;
        DrawText("- 选择OBJ/FBX等文件", xPos, yPos, 12, Raylib_cs.Color.LightGray);
        yPos += 20;
        DrawText("- 模型将自动添加", xPos, yPos, 12, Raylib_cs.Color.LightGray);
        yPos += 20;
        DrawText("  到场景中", xPos, yPos, 12, Raylib_cs.Color.LightGray);
        
        yPos += 40;
        DrawText("支持格式:", xPos, yPos, 14, Raylib_cs.Color.White);
        yPos += 20;
        DrawText("OBJ, FBX, GLTF,", xPos, yPos, 11, Raylib_cs.Color.Gray);
        yPos += 15;
        DrawText("STL, DAE等", xPos, yPos, 11, Raylib_cs.Color.Gray);
    }

    private void LoadModelFromFile()
    {
        try
        {
            statusMessage = "请在控制台输入文件路径";
            Console.WriteLine("\n=== 模型导入 ===");
            Console.WriteLine("请输入模型文件的完整路径（支持OBJ, FBX, GLTF, STL等格式）:");
            Console.WriteLine("示例: C:\\Models\\bunny.obj");
            Console.Write("文件路径: ");
            
            // 在后台线程等待用户输入
            Task.Run(() =>
            {
                try
                {
                    string? filePath = Console.ReadLine();
                    
                    if (string.IsNullOrWhiteSpace(filePath))
                    {
                        statusMessage = "已取消";
                        Console.WriteLine("已取消导入");
                        return;
                    }
                    
                    // 移除引号（如果用户复制粘贴路径时带了引号）
                    filePath = filePath.Trim('"', '\'');
                    
                    if (!File.Exists(filePath))
                    {
                        statusMessage = "文件不存在";
                        Console.WriteLine($"错误: 文件不存在 - {filePath}");
                        return;
                    }
                    
                    statusMessage = "正在加载模型...";
                    Console.WriteLine("正在加载模型，请稍候...");
                    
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
                    
                    statusMessage = "模型加载成功！";
                    Console.WriteLine($"✓ 成功加载模型: {Path.GetFileName(filePath)}");
                    Console.WriteLine("场景将自动重新渲染...\n");
                }
                catch (Exception ex)
                {
                    statusMessage = $"加载失败";
                    Console.WriteLine($"✗ 模型加载失败: {ex.Message}\n");
                }
            });
        }
        catch (Exception ex)
        {
            statusMessage = $"错误: {ex.Message}";
            Console.WriteLine($"错误: {ex.Message}");
        }
    }

    private void DrawPicture(int currentSample)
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
    public unsafe void Run()
    {
        camera = new Camera(new Point3(0, 1, -4), new Point3(0, 0, 0), new Vec3(0, 1, 0), 45, aspectRatio);

        world = new HittableList();
        var materialGround = new Lambertian(new Color(0.8, 0.8, 0.0));
        var materialCenter = new Dialectric(2.0);
        var materialLeft = new Metal(new Color(0.8, 0.8, 0.8), 0.5);
        var materialRight = new Metal(new Color(0.8, 0.6, 0.2), 1.0);

        world.add(new Sphere(new Point3(0.0, -100.5, -1.0), 100.0, materialGround));
        world.add(new Sphere(new Point3(0.0, 0.0, -1.0), 0.5, materialCenter));
        world.add(new Sphere(new Point3(-1.0, 0.0, -2.0), 0.5, materialLeft));
        world.add(new Sphere(new Point3(1.0, 0.0, -1.0), 0.5, materialRight));
        world.add(new Sphere(new Point3(2.0, 0.0, -1.0), 0.5, materialLeft));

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
        int sample = 0;
        
        Console.WriteLine("\n=== 光线追踪渲染器 ===");
        Console.WriteLine("窗口已打开，右侧有控制面板");
        Console.WriteLine("点击'导入模型'按钮可以加载3D模型\n");
        
        //Drawing in CPU
        while (!WindowShouldClose())
        {
            // 检查是否需要重置渲染
            if (needsReset)
            {
                sample = 0;
                ResetRender();
            }
            
            if (sample <= samplesPerPixel)
            {
                sample++;
                DrawPicture(sample);
                Raylib.UpdateTexture(texture, img.Data);
            }
            
            //Drawing in GPU
            BeginDrawing();
            ClearBackground(Raylib_cs.Color.RayWhite);
            DrawTexture(texture, 0, 0, Raylib_cs.Color.White);
            
            // 绘制UI面板
            DrawUI(sample);
            
            EndDrawing();
        }
        UnloadTexture(texture);
        UnloadImage(img);
        CloseWindow();
    }
}
