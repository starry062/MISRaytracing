namespace 光线追踪.scene;
using Point3 = Vec3;
using Color = Vec3;

/// <summary>
/// 光源基类
/// 用于MIS（多重重要性采样）中的直接光照采样
/// </summary>
public abstract class Light
{
    /// <summary>
    /// 光源的发光颜色和强度
    /// </summary>
    public Color Emission { get; set; }

    protected Light(Color emission)
    {
        Emission = emission;
    }

    /// <summary>
    /// 从给定点采样光源
    /// </summary>
    /// <param name="point">着色点位置</param>
    /// <param name="direction">输出：指向光源的方向</param>
    /// <param name="distance">输出：到光源的距离</param>
    /// <param name="pdf">输出：采样的概率密度函数值</param>
    /// <returns>光源在该方向的辐射度</returns>
    public abstract Color Sample(Point3 point, out Vec3 direction, out double distance, out double pdf);

    /// <summary>
    /// 计算从给定点和方向采样光源的PDF
    /// </summary>
    public abstract double Pdf(Point3 point, Vec3 direction);
}

/// <summary>
/// 点光源
/// 从一个点向所有方向均匀发光
/// </summary>
public class PointLight : Light
{
    public Point3 Position { get; set; }
    public double Intensity { get; set; }

    public PointLight(Point3 position, Color emission, double intensity = 1.0) 
        : base(emission)
    {
        Position = position;
        Intensity = intensity;
    }

    public override Color Sample(Point3 point, out Vec3 direction, out double distance, out double pdf)
    {
        // 计算从着色点到光源的方向
        direction = Position - point;
        distance = Vec3.Length(direction);
        direction = Vec3.UnitVector(direction);

        // 点光源的PDF是delta函数，这里返回1.0
        // 实际上点光源不需要采样，总是确定的方向
        pdf = 1.0;

        // 根据距离衰减计算辐射度（平方反比定律）
        var attenuation = Intensity / (distance * distance);
        return Emission * attenuation;
    }

    public override double Pdf(Point3 point, Vec3 direction)
    {
        // 点光源的PDF是delta函数
        return 0.0;
    }
}

/// <summary>
/// 面光源（矩形）
/// 用于软阴影和更真实的光照效果
/// </summary>
public class AreaLight : Light
{
    public Point3 Position { get; set; }    // 矩形中心
    public Vec3 U { get; set; }             // 矩形的一个边向量
    public Vec3 V { get; set; }             // 矩形的另一个边向量
    public Vec3 Normal { get; set; }        // 矩形的法线
    public double Area { get; set; }        // 矩形面积

    public AreaLight(Point3 position, Vec3 u, Vec3 v, Color emission) 
        : base(emission)
    {
        Position = position;
        U = u;
        V = v;
        Normal = Vec3.UnitVector(Vec3.Cross(u, v));
        Area = Vec3.Length(Vec3.Cross(u, v));
    }

    public override Color Sample(Point3 point, out Vec3 direction, out double distance, out double pdf)
    {
        // 在矩形面上随机采样一个点
        var random = Random.Shared;
        var randomU = random.NextDouble() - 0.5; // [-0.5, 0.5]
        var randomV = random.NextDouble() - 0.5; // [-0.5, 0.5]
        
        var lightPoint = Position + randomU * U + randomV * V;

        // 计算从着色点到光源采样点的方向
        direction = lightPoint - point;
        distance = Vec3.Length(direction);
        direction = Vec3.UnitVector(direction);

        // 计算立体角PDF
        // PDF = (distance^2) / (area * |cos(theta)|)
        // 其中theta是光线与光源法线的夹角
        var cosTheta = Math.Abs(Vec3.Dot(direction, Normal));
        
        if (cosTheta < 1e-6)
        {
            pdf = 0.0;
            return new Color(0, 0, 0);
        }

        pdf = (distance * distance) / (Area * cosTheta);

        // 返回发光强度（考虑法线方向）
        return Emission * cosTheta;
    }

    public override double Pdf(Point3 point, Vec3 direction)
    {
        // 计算射线与光源平面的交点
        var denom = Vec3.Dot(direction, Normal);
        if (Math.Abs(denom) < 1e-6)
            return 0.0;

        var t = Vec3.Dot(Position - point, Normal) / denom;
        if (t < 0)
            return 0.0;

        var hitPoint = point + t * direction;
        var localPoint = hitPoint - Position;

        // 检查交点是否在矩形内
        var projU = Vec3.Dot(localPoint, Vec3.UnitVector(U));
        var projV = Vec3.Dot(localPoint, Vec3.UnitVector(V));
        var halfU = Vec3.Length(U) / 2;
        var halfV = Vec3.Length(V) / 2;

        if (Math.Abs(projU) > halfU || Math.Abs(projV) > halfV)
            return 0.0;

        // 计算立体角PDF
        var distance = t;
        var cosTheta = Math.Abs(Vec3.Dot(direction, Normal));
        
        return (distance * distance) / (Area * cosTheta);
    }
}
