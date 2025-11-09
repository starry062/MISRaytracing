namespace 光线追踪;

using Color = Vec3;

public readonly struct ScatterResult
{
    public readonly Color Attenuation;
    public readonly Ray Scattered;

    public ScatterResult(Color attenuation, Ray scattered)
    {
        Attenuation = attenuation;
        Scattered = scattered;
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
}

/// <summary>
/// 漫反射材质（Lambertian）。
/// albedo 表示表面反射颜色（漫反射系数）。
/// 散射方向在法线基础上加上一个随机单位向量，模拟漫反射方向分布。
/// </summary>
public class Lambertian : Material
{
    public Color albedo;

    public Lambertian(Color albedo)
    {
        this.albedo = albedo;
    }

    /// <summary>
    /// 对于漫反射，总是返回 true（光线会被散射）。
    /// scatterDirection 为法线加随机单位向量；如果结果接近零向量，则退回到法线，避免数值问题。
    /// attenuation 使用材质的 albedo（漫反射颜色）。
    /// </summary>
    public override ScatterResult? Scatter(Ray rayIn, HitRecord rec)
    {
        // 随机漫反射方向：法线 + 随机单位向量
        var scatterDirection = rec.Normal + Vec3.RandomUnitVector();
        // 若向量几乎为零（退化情况），使用法线作为散射方向，避免 NaN
        if (scatterDirection.NearZero())
            scatterDirection = rec.Normal;
        var scattered = new Ray(rec.p, scatterDirection);
        var attenuation = albedo; // 光衰减由材质颜色决定
        return new ScatterResult(attenuation, scattered);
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
