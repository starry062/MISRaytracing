namespace 光线追踪;
using static Raylib_cs.Raymath;
using Raylib_cs;
using static Raylib_cs.Raylib;
using Point3 = Vec3;
using Color = Vec3;
using System.Diagnostics;
using System.Runtime.ExceptionServices;

public class RayTracer
{

    private HittableList world;
    private Camera camera;
    private Image img;
    private const int imgWidth = 600;
    private const double aspectRatio = 16.0 / 9.0;
    private const int imgHeight = (int)(imgWidth / aspectRatio);
    private const int samplesPerPixel = 25;
    private bool isRendered;
    private long renderTime = 0;
    //颜色缓冲区
    private Color[] pixelColor = new Color[imgWidth * imgHeight];
    //累积缓冲区
    private Vec3[] accumulateColor = new Vec3[imgWidth * imgHeight];

    private Color RayColor(Ray r, Hittable world, int depth)
    {
        if (depth <= 0)
        {
            return new Color(0, 0, 0);
        }

        var rec = world.Hit(r, new Interval(0.001, double.PositiveInfinity));
        if (rec != null)
        {
            var scatterResult = rec.material.Scatter(r, rec);
            if (scatterResult.HasValue)
            {
                var result = scatterResult.Value;
                return result.Attenuation * RayColor(result.Scattered, world, depth - 1);
            }

            return new Color(0, 0, 0);
        }

        var unitDirection = Vec3.UnitVector(r.dir);
        var t = 0.5 * (unitDirection.y + 1.0);
        return new Color(1.0, 1.0, 1.0) * (1.0 - t) + new Color(0.5, 0.7, 1.0) * t;
    }

    private async Task<int> DrawPictureAsync()
    {
        if (isRendered == false)
        {

            await Task.Run(() =>
            {
                Random random = new Random();
                Parallel.For(0, imgHeight, (j) =>
                {
                    for (int i = 0; i < imgWidth; i++)
                    {
                        Color color1 = new Color(0, 0, 0);
                        for (int k = 0; k <= samplesPerPixel; k++)
                        {
                            var u = (i + random.NextDouble()) / (imgWidth - 1);
                            var v = -((j + random.NextDouble()) / (imgHeight - 1)) + 1;
                            Ray r = camera.GetRay(u, v);
                            color1 = RayColor(r, world, 8) + color1;
                            DrawPicture(ref img, i, j, color1, samplesPerPixel);
                        }
                    }
                });
            });
        }
        return 0;

    }
    public void Run()
    {

        isRendered = false;//判断是否渲染完成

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
        world.add(new Sphere(new Point3(2.0,0.0,-1.0),0.5,materialLeft));

        InitWindow(imgWidth, imgHeight, $"RayTrace in a weekend");

        SetTraceLogLevel(Raylib_cs.TraceLogLevel.Warning);
        SetTargetFPS(60);
        img = GenImageColor(imgWidth, imgHeight, Raylib_cs.Color.Blank);
        //Drawing in CPU
        while (!WindowShouldClose())
        {
            /*if (isRendered == false)
                ImageClearBackground(ref img, Raylib_cs.Color.Blank);*/
            Task<int> tInt = DrawPictureAsync();
            isRendered = true;


            //Drawing in GPU
            Texture2D texture2D = LoadTextureFromImage(img);
            BeginDrawing();
            ClearBackground(Raylib_cs.Color.RayWhite);
            DrawTexture(texture2D, 0, 0, Raylib_cs.Color.White);
            EndDrawing();
            UnloadTexture(texture2D);
        }
        UnloadImage(img);
        CloseWindow();
    }
}
