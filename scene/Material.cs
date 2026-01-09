namespace 光线追踪.scene;

using Color = Vec3;

public readonly struct ScatterResult
{
    public readonly Color Attenuation;
    public readonly Ray Scattered;
    public readonly double Pdf;  // 散射的概率密度函数值

    public ScatterResult(Color attenuation, Ray scattered, double pdf = 1.0)
    {
        Attenuation = attenuation;
        Scattered = scattered;
        Pdf = pdf;
    }
}

/// <summary>
/// 材质基类（抽象）。
/// 定义了一个 Scatter 方法：给定入射光线和命中记录，计算散射光线和光衰减（即颜色反射/吸收）。
/// 返回值表示是否发生散射（例如某些情况可以直接被吸收）。
/// </summary>
public abstract class Material
{
    /// <summary>
    /// 计算入射光线与表面相交后的散射行为。
    /// 输出参数：attenuation 表示衰减（颜色），scattered 为散射出的光线。
    /// </summary>
    public abstract ScatterResult? Scatter(Ray rayIn, HitRecord rec);

    public virtual Color Emitted(Ray rayIn, HitRecord rec)
    {
        return new Color(0, 0, 0);
    }

    /// <summary>
    /// 计算给定方向的散射PDF（用于MIS）
    /// </summary>
    /// <param name="rayIn">入射光线</param>
    /// <param name="rec">命中记录</param>
    /// <param name="scattered">散射方向</param>
    /// <returns>该方向的PDF值</returns>
    public virtual double ScatteringPdf(Ray rayIn, HitRecord rec, Ray scattered)
    {
        return 0.0;
    }
}

/// <summary>
/// 发光材质（简单自发光，不参与散射）。
/// </summary>
public sealed class DiffuseLight : Material
{
    private readonly Color emission;

    public DiffuseLight(Color emission)
    {
        this.emission = emission;
    }

    public override ScatterResult? Scatter(Ray rayIn, HitRecord rec) => null;

    public override Color Emitted(Ray rayIn, HitRecord rec) => emission;
}

/// <summary>
/// 漫反射材质（Lambertian）。
/// albedo 表示表面反射颜色（漫反射系数）。
/// 使用余弦加权的重要性采样，符合Lambert余弦定律
/// </summary>
public class Lambertian : Material
{
    public ITexture albedo;

    public Lambertian(Color albedo) : this(new SolidColor(albedo))
    {
    }

    public Lambertian(ITexture albedo)
    {
        this.albedo = albedo;
    }

    /// <summary>
    /// 对于漫反射，使用余弦加权采样。
    /// 散射方向遵循Lambert余弦定律：PDF = cos(theta) / PI
    /// </summary>
    public override ScatterResult? Scatter(Ray rayIn, HitRecord rec)
    {
        // 余弦加权半球采样（Cosine-Weighted Hemisphere Sampling）。
        // 这样生成的方向分布与 PDF=cos(theta)/pi 严格一致，便于做 MIS。
        //
        // 步骤：先在“局部坐标系”里采样一个以 +Z 为法线的余弦加权方向，再用正交基把它变换到世界坐标。
        // 参考：PBRT / Shirley - cosine sampling。
        var r1 = Random.Shared.NextDouble();
        var r2 = Random.Shared.NextDouble();
        var phi = 2.0 * Math.PI * r1;

        var x = Math.Cos(phi) * Math.Sqrt(r2);
        var y = Math.Sin(phi) * Math.Sqrt(r2);
        var z = Math.Sqrt(Math.Max(0.0, 1.0 - r2)); // 局部坐标的 cos(theta)

        // 构建以 rec.Normal 为 w 的正交基 (u, v, w)
        var w = Vec3.UnitVector(rec.Normal);
        var a = Math.Abs(w.x) > 0.9 ? new Vec3(0, 1, 0) : new Vec3(1, 0, 0);
        var v = Vec3.UnitVector(Vec3.Cross(w, a));
        var u = Vec3.Cross(v, w);

        var scatterDirection = x * u + y * v + z * w;
        scatterDirection = Vec3.UnitVector(scatterDirection);

        var scattered = new Ray(rec.p, scatterDirection);

        // 计算PDF：cos(theta) / PI（cosTheta 就是与法线的夹角余弦）
        var cosTheta = Vec3.Dot(scatterDirection, rec.Normal);
        var pdf = Math.Max(0.0, cosTheta / Math.PI);
        
        // 光衰减由材质颜色/贴图决定
        var attenuation = albedo.Value(rec.u, rec.v, rec.p);
        
        return new ScatterResult(attenuation, scattered, pdf);
    }

    /// <summary>
    /// 计算漫反射的散射PDF
    /// Lambert余弦定律：PDF = cos(theta) / PI
    /// </summary>
    public override double ScatteringPdf(Ray rayIn, HitRecord rec, Ray scattered)
    {
        var cosTheta = Vec3.Dot(Vec3.UnitVector(scattered.dir), rec.Normal);
        return Math.Max(0, cosTheta / Math.PI);
    }
}

/// <summary>
/// 金属材质（反射）。
/// albedo 表示反射颜色，fuzz 表示粗糙度（0=完美镜面，越大越模糊，限制在 0..1）。
/// </summary>
public class Metal : Material
{
    public Color albedo;
    public double fuzz;
    public Metal(Color albedo, double fuzz)
    {
        this.albedo = albedo;
        // 将 fuzz 限制到 [0,1]
        this.fuzz = fuzz < 1 ? fuzz : 1;
    }

    /// <summary>
    /// 金属材质依据入射方向计算镜面反射向量，并加上 fuzz * 随机单位向量来模拟微表面粗糙导致的模糊反射。
    /// 仅当散射方向与表面法线有正的点积（朝外）时才认为有效，否则返回 false（吸收）。
    /// attenuation 为 albedo。
    /// </summary>
    public override ScatterResult? Scatter(Ray rayIn, HitRecord rec)
    {
        var reflected = Vec3.Reflect(Vec3.UnitVector(rayIn.dir), rec.Normal);
        // 在理想反射基础上加入少量随机扰动以模拟粗糙度
        var scattered = new Ray(rec.p, reflected + fuzz * Vec3.RandomUnitVector());
        var attenuation = albedo;
        // 只有当散射方向与法线同向（外向）时，才认为光线被反射
        if (Vec3.Dot(scattered.dir, rec.Normal) > 0)
        {
            return new ScatterResult(attenuation, scattered);
        }

        return null;
    }
}

/// <summary>
/// 介质材质（Dialectric，用于模拟透明介质如玻璃或水）。
/// refIdx 为折射率。该材质会在反射与折射之间按概率选择（使用 Schlick 近似计算反射概率）。
/// </summary>
public class Dialectric : Material
{
    public double refIdx;

    /// <summary>
    /// Schlick 近似：根据入射角余弦和折射率估算反射概率。
    /// 返回值为在该角度下发生反射的概率（0..1）。
    /// </summary>
    private double Schlick(double cosine, double refIdx)
    {
        var r0 = (1 + refIdx) / (1 - refIdx);
        r0 *= r0;
        return r0 + (1 - r0) * Math.Pow((1 - cosine), 5);
    }

    public Dialectric(double refIdx){
        this.refIdx = refIdx;
    }

    /// <summary>
    /// 对于介质材质：
    /// - attenuation 始终为 (1,1,1)（不吸收颜色，只改变路径）。
    /// - 先检测全反射情况：若满足全反射条件则必然反射。
    /// - 否则使用 Schlick 近似按概率决定反射还是折射。
    /// </summary>
    public override ScatterResult? Scatter(Ray rayIn, HitRecord rec)
    {
        // 透明介质不改变颜色，只改变路径
        var attenuation = new Color(1.0, 1.0, 1.0);
        // 根据射入/射出介质判断折射率比值
        var etaiOverEtat = rec.frontFace ? (1.0 / refIdx) : refIdx;
        var unitDirection = Vec3.UnitVector(rayIn.dir);
        var cosTheta = Math.Min(Vec3.Dot(-unitDirection, rec.Normal), 1.0);
        var sinTheta = Math.Sqrt(1 - cosTheta * cosTheta);
        Vec3 direction;
        // 若满足全反射条件（折射角不存在），则直接反射
        if ((sinTheta * etaiOverEtat) > 1 || Schlick(cosTheta, etaiOverEtat) > Random.Shared.NextDouble())
        {
            direction = Vec3.Reflect(unitDirection, rec.Normal);
        }
        else
        {
            direction = Vec3.Refract(unitDirection, rec.Normal, etaiOverEtat);
        }

        // 折射
        var scattered = new Ray(rec.p, direction);
        return new ScatterResult(attenuation, scattered);
    }
}
