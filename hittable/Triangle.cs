namespace 光线追踪.hittable;
using Point3 = Vec3;

/// <summary>
/// 三角形图元
/// 用于表示从模型文件导入的三角形网格
/// </summary>
public class Triangle : Hittable
{
    public Point3 V0 { get; set; }
    public Point3 V1 { get; set; }
    public Point3 V2 { get; set; }
    public System.Numerics.Vector2 UV0 { get; set; }
    public System.Numerics.Vector2 UV1 { get; set; }
    public System.Numerics.Vector2 UV2 { get; set; }
    private readonly bool hasUv;
    public Vec3 Normal { get; set; }
    public Material? Mat { get; set; }
    
    private AABB? bbox;

    public Triangle(Point3 v0, Point3 v1, Point3 v2, Material mat)
    {
        V0 = v0;
        V1 = v1;
        V2 = v2;
        Mat = mat;
        hasUv = false;
        
        // 计算三角形法线
        var edge1 = V1 - V0;
        var edge2 = V2 - V0;
        Normal = Vec3.UnitVector(Vec3.Cross(edge1, edge2));
        
        // 计算包围盒
        ComputeBoundingBox();
    }

    public Triangle(
        Point3 v0,
        Point3 v1,
        Point3 v2,
        System.Numerics.Vector2 uv0,
        System.Numerics.Vector2 uv1,
        System.Numerics.Vector2 uv2,
        Material mat)
        : this(v0, v1, v2, mat)
    {
        UV0 = uv0;
        UV1 = uv1;
        UV2 = uv2;
        hasUv = true;
    }

    private void ComputeBoundingBox()
    {
        var minX = Math.Min(Math.Min(V0.x, V1.x), V2.x);
        var minY = Math.Min(Math.Min(V0.y, V1.y), V2.y);
        var minZ = Math.Min(Math.Min(V0.z, V1.z), V2.z);
        
        var maxX = Math.Max(Math.Max(V0.x, V1.x), V2.x);
        var maxY = Math.Max(Math.Max(V0.y, V1.y), V2.y);
        var maxZ = Math.Max(Math.Max(V0.z, V1.z), V2.z);
        
        bbox = AABB.Pad(new AABB(new Vec3(minX, minY, minZ), new Vec3(maxX, maxY, maxZ)));
    }

    public override AABB BoundingBox()
    {
        return bbox ?? new AABB();
    }

    /// <summary>
    /// Möller–Trumbore 射线-三角形相交算法
    /// </summary>
    public override HitRecord? Hit(Ray r, Interval ray_t)
    {
        const double EPSILON = 0.0000001;
        
        var edge1 = V1 - V0;
        var edge2 = V2 - V0;
        var h = Vec3.Cross(r.dir, edge2);
        var a = Vec3.Dot(edge1, h);
        
        if (a > -EPSILON && a < EPSILON)
            return null; // 射线与三角形平行
        
        var f = 1.0 / a;
        var s = r.orig - V0;
        var baryU = f * Vec3.Dot(s, h);
        
        if (baryU < 0.0 || baryU > 1.0)
            return null;
        
        var q = Vec3.Cross(s, edge1);
        var baryV = f * Vec3.Dot(r.dir, q);
        
        if (baryV < 0.0 || baryU + baryV > 1.0)
            return null;
        
        var t = f * Vec3.Dot(edge2, q);
        
        if (!ray_t.Surrounds(t))
            return null;
        
        var rec = new HitRecord
        {
            t = t,
            p = r.At(t),
            material = Mat
        };
        
        rec.setFaceNormal(r, Normal);

        if (hasUv)
        {
            // 重心坐标插值：w = 1 - u - v
            var w = 1.0 - baryU - baryV;
            var uv = UV0 * (float)w + UV1 * (float)baryU + UV2 * (float)baryV;
            rec.u = uv.X;
            rec.v = uv.Y;
        }
        
        return rec;
    }
}
