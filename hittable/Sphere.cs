using System.Reflection.Metadata.Ecma335;

namespace 光线追踪.hittable;
using Point3 = Vec3;
using Color = Vec3;

public class Sphere : Hittable
{
    public Point3 Center { get; set; } = new Point3(0, 0, 0);
    public double Radius { get; set; } = 0.0;
    public Material? Mat { get; set; }

    private AABB? bbox;

    public Sphere() { }
    public Sphere(Point3 Center, double Radius, Material Mat)
    {
        this.Center = Center;
        this.Radius = Radius;
        this.Mat = Mat;
        
        var rvec = new Vec3(Radius, Radius, Radius);
        bbox = new AABB(Center - rvec, Center + rvec);
    }

    public override AABB BoundingBox()
    {
        if (bbox == null)
        {
            var rvec = new Vec3(Radius, Radius, Radius);
            bbox = new AABB(Center - rvec, Center + rvec);
        }
        return bbox;
    }

    public override HitRecord? Hit(Ray r, Interval ray_t)
    {
        // 首先进行AABB快速剔除测试
        // 如果射线不与包围盒相交，则肯定不与球体相交
        if (!BoundingBox().Hit(r, ray_t))
        {
            return null;
        }

        // AABB测试通过，进行精确的球体求交计算
        Vec3 oc = Center - r.orig;
        var a = Vec3.LengthSquared(r.dir);
        var half_b = Vec3.Dot(oc, r.dir);
        var c = Vec3.LengthSquared(oc) - Radius * Radius;

        var discriminant = half_b * half_b - a * c;
        if (discriminant < 0)
        {
            return null;
        }

        var sqrtd = Math.Sqrt(discriminant);

        // Find the nearest root that lies in the acceptable range.
        var root = (half_b - sqrtd) / a;
        if (!ray_t.Surrounds(root))
        {
            root = (half_b + sqrtd) / a;
            if (!ray_t.Surrounds(root))
            {
                return null;
            }
        }

        var rec = new HitRecord
        {
            t = root,
            p = r.At(root),
            material = Mat
        };
        var outwardNormal = (rec.p - Center) / Radius;
        rec.setFaceNormal(r, outwardNormal);
        GetSphereUv(outwardNormal, out rec.u, out rec.v);

        return rec;
    }

    private static void GetSphereUv(Vec3 p, out double u, out double v)
    {
        // p: unit sphere point
        var theta = Math.Acos(-p.y);
        var phi = Math.Atan2(-p.z, p.x) + Math.PI;
        u = phi / (2 * Math.PI);
        v = theta / Math.PI;
    }
}
