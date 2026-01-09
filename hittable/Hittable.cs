namespace 光线追踪.hittable;
using Point3 = Vec3;
public class HitRecord
{
    public Point3 p { get; set; } = new Point3(0, 0, 0);//交点
    public Vec3 Normal { get; set; } = new Vec3(0, 0, 0);//法向量
    public double t = 0.01;//距离
    public double u; // 纹理坐标 U
    public double v; // 纹理坐标 V
    public Material? material { get; set; }//材质
    public bool frontFace;
    public HitRecord()
    {

    }
    public void setFaceNormal(Ray r, Vec3 outwardNormal)
    {
        frontFace = Vec3.Dot(r.dir, outwardNormal) < 0;
        Normal = frontFace ? outwardNormal : -outwardNormal;//判断是否为正面
    }
}

public abstract class Hittable
{
    public abstract HitRecord? Hit(Ray r, Interval ray_t);
    public abstract AABB BoundingBox();
}
