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

    private bool isDirty = true;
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
        Color final_result = new Color(0.0, 0.0, 0.0);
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
                    var unitDirection = Vec3.UnitVector(r.dir);
                    var t = 0.5 * (unitDirection.y + 1.0);
                    var background = (1.0 - t) * new Color(1.0, 1.0, 1.0) + t * new Color(0.5, 0.7, 1.0);
                    final_result = final_result + attenuation * background;
                }
            }
        }
        return final_result;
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

        InitWindow(imgWidth, imgHeight, $"RayTrace in a weekend");

        SetTraceLogLevel(Raylib_cs.TraceLogLevel.Warning);
        SetTargetFPS(60);
        img = GenImageColor(imgWidth, imgHeight, Raylib_cs.Color.Blank);
        texture = LoadTextureFromImage(img);
        int sample = 0;
        //Drawing in CPU
        while (!WindowShouldClose())
        {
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
            EndDrawing();
        }
        UnloadTexture(texture);
        UnloadImage(img);
        CloseWindow();
    }
}
