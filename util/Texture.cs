namespace 光线追踪.util;

using Raylib_cs;
using static Raylib_cs.Raylib;
using System.Text;

public interface ITexture
{
    Vec3 Value(double u, double v, Vec3 p);
}

public sealed class SolidColor : ITexture
{
    private readonly Vec3 color;

    public SolidColor(Vec3 color)
    {
        this.color = color;
    }

    public Vec3 Value(double u, double v, Vec3 p) => color;
}

public sealed class ImageTexture : ITexture
{
    private readonly Vec3[] pixels;
    private readonly int width;
    private readonly int height;

    public ImageTexture(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Texture not found: {filePath}", filePath);

        var image = LoadImage(filePath);
        if (image.Width <= 0 || image.Height <= 0)
        {
            UnloadImage(image);

            var bytes = File.ReadAllBytes(filePath);
            var ext = Path.GetExtension(filePath);
            if (string.IsNullOrWhiteSpace(ext))
                ext = ".png";

            if (!ext.StartsWith(".", StringComparison.Ordinal))
                ext = "." + ext;

            var typeBytes = Encoding.ASCII.GetBytes(ext + "\0");
            unsafe
            {
                fixed (byte* typePtr = typeBytes)
                fixed (byte* dataPtr = bytes)
                {
                    image = LoadImageFromMemory((sbyte*)typePtr, dataPtr, bytes.Length);
                }
            }
        }

        if (image.Width <= 0 || image.Height <= 0)
        {
            UnloadImage(image);
            throw new InvalidOperationException($"Failed to decode texture image: {filePath}");
        }

        width = image.Width;
        height = image.Height;
        pixels = new Vec3[width * height];

        // 使用 Raylib 解码图片（支持 png/jpg 等），并逐像素读取到 CPU 贴图缓存。
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Raylib_cs.Color c = GetImageColor(image, x, y);
                pixels[y * width + x] = new Vec3(c.R / 255.0, c.G / 255.0, c.B / 255.0);
            }
        }

        UnloadImage(image);
    }

    public Vec3 Value(double u, double v, Vec3 p)
    {
        if (width <= 0 || height <= 0)
            return new Vec3(1, 0, 1);

        u = Math.Clamp(u, 0.0, 1.0);
        v = Math.Clamp(v, 0.0, 1.0);

        // 纹理坐标通常 V 向上，这里把图像坐标系 (0,0=左上) 翻转
        v = 1.0 - v;

        int i = (int)(u * (width - 1));
        int j = (int)(v * (height - 1));

        return pixels[j * width + i];
    }
}
