namespace 光线追踪;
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
    public Vec3 Normal { get; set; }
    public Material? Mat { get; set; }
    
    private AABB? bbox;

    public Triangle(Point3 v0, Point3 v1, Point3 v2, Material mat)
    {
        V0 = v0;
        V1 = v1;
        V2 = v2;
        Mat = mat;
        
        // 计算三角形法线
        var edge1 = V1 - V0;
        var edge2 = V2 - V0;
        Normal = Vec3.UnitVector(Vec3.Cross(edge1, edge2));
        
        // 计算包围盒
        ComputeBoundingBox();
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
        var u = f * Vec3.Dot(s, h);
        
        if (u < 0.0 || u > 1.0)
            return null;
        
        var q = Vec3.Cross(s, edge1);
        var v = f * Vec3.Dot(r.dir, q);
        
        if (v < 0.0 || u + v > 1.0)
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
        
        return rec;
    }
}
