namespace 光线追踪;
using Point3 = Vec3;

public class Camera
{
    public Vec3 horizontal;
    public Vec3 vertical;
    public Point3 origin;
    public Point3 lowerLeftCorner;

    public Camera(Point3 lookFrom, Point3 lookAt, Vec3 vUp, double vFov, double aspectRatio)
    {
        var theta = Double.DegreesToRadians(vFov);
        var h = Math.Tan(theta / 2);
        var viewportHeight = h * 2;
        var viewportWidth = viewportHeight * aspectRatio;
        double focalLength = 1.0;

        var w = Vec3.UnitVector(lookFrom - lookAt);
        var u = Vec3.UnitVector(Vec3.Cross(vUp, w));
        var v = Vec3.Cross(w, u);

        horizontal = viewportWidth * u;
        vertical = viewportHeight * v;
        origin = lookFrom;
        lowerLeftCorner = origin - horizontal / 2 - vertical / 2 - w;

    }

    public Ray GetRay(double u,double v)
    {
        return new Ray(origin,lowerLeftCorner + u * horizontal + v * vertical - origin);
    }
}
