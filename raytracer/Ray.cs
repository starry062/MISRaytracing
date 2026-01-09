namespace 光线追踪.raytracer;

using Point3 = Vec3;
public class Ray
{
    public Point3 orig = new Point3();
    public Vec3 dir = new Vec3();
    public Ray(in Point3 origin,in Vec3 direction){
        this.orig = origin;
        this.dir = direction;
    }
    public Ray()
    {

    }

    public Point3 At(double t){
        return orig + t * dir;
    }
}
