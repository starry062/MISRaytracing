namespace 光线追踪;

public class Vec3
{
    public double x;
    public double y;
    public double z;

    public Vec3(double x, double y, double z)
    {
        this.x = x;
        this.y = y;
        this.z = z;
    }

    public Vec3()
    {
        this.x = 0;
        this.y = 0;
        this.z = 0;
    }
    public static Vec3 operator +(in Vec3 a,in Vec3 b)
    {
        return new Vec3(a.x + b.x, a.y + b.y, a.z + b.z);
    }

    public static Vec3 operator -(in Vec3 a,in Vec3 b)
    {
        return new Vec3(a.x - b.x, a.y - b.y, a.z - b.z);
    }

    public static Vec3 operator *(in Vec3 a,in Vec3 b)
    {
        return new Vec3(a.x * b.x, a.y * b.y, a.z * b.z);
    }

    public static Vec3 operator *(in double num,in Vec3 b)
    {
        return new Vec3(num * b.x, num * b.y, num * b.z);
    }

    public static Vec3 operator *(in Vec3 a,in double num)
    {
        return new Vec3(a.x * num, a.y * num, a.z * num);
    }

    public static Vec3 operator /(in Vec3 a,in double num)
    {
        return new Vec3(a.x / num, a.y / num, a.z / num);
    }

    public static Vec3 operator -(Vec3 a)
    {
        return new Vec3(-a.x, -a.y, -a.z);
    }


    public static double Dot(Vec3 a, Vec3 b)
    {
        return (a.x * b.x + a.y * b.y + a.z * b.z);
    }

    public static double Length(Vec3 a)
    {
        return Math.Sqrt(a.x * a.x + a.y * a.y + a.z * a.z);
    }

    public static double LengthSquared(Vec3 a)
    {
        return (a.x * a.x + a.y * a.y + a.z * a.z);
    }

    public static Vec3 Cross(Vec3 a, Vec3 b)
    {
        return new Vec3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
    }

    public static Vec3 UnitVector(Vec3 a)
    {
        return new Vec3(a.x / Length(a), a.y / Length(a), a.z / Length(a));
    }

    public static Vec3 RandomVector()
    {
        Random random = new Random();
        return new Vec3(random.NextDouble(), random.NextDouble(), random.NextDouble());
    }

    public static Vec3 RandomUnitVector()
    {
        Random random = new Random();
        var a = random.NextDouble() * 2 * float.Pi;
        var z = random.NextDouble();
        var r = Math.Sqrt(1 - z * z);
        return new Vec3(r * Math.Cos(a), r * Math.Sin(a), z);
    }

    public static Vec3 Reflect(Vec3 v, Vec3 n)
    {
        return v - 2 * Dot(n, v) * n;
    }

    public static Vec3 Refract(Vec3 uv,Vec3 n,double etaiOnEtat){
        var cosTheta = Dot(-uv,n);
        Vec3 rOutPrep = etaiOnEtat * (uv + cosTheta * n);
        Vec3 rOutParallel = -Math.Sqrt(Math.Abs(1.0 - Dot(rOutPrep,rOutPrep))) * n;
        return rOutPrep + rOutParallel;
    }

    public bool NearZero()
    {
        var s = 1e-8;
        return (Math.Abs(x) < s) && (Math.Abs(y) < s) && (Math.Abs(z) < s);
    }
}