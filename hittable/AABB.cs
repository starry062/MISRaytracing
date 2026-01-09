namespace 光线追踪.hittable;

/// <summary>
/// 轴对齐包围盒（Axis-Aligned Bounding Box）
/// 用于BVH加速结构中的空间划分
/// </summary>
public class AABB
{
    public Interval X { get; set; }
    public Interval Y { get; set; }
    public Interval Z { get; set; }

    public AABB()
    {
        X = new Interval();
        Y = new Interval();
        Z = new Interval();
    }

    public AABB(Interval x, Interval y, Interval z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public AABB(Vec3 a, Vec3 b)
    {
        X = new Interval(Math.Min(a.x, b.x), Math.Max(a.x, b.x));
        Y = new Interval(Math.Min(a.y, b.y), Math.Max(a.y, b.y));
        Z = new Interval(Math.Min(a.z, b.z), Math.Max(a.z, b.z));
    }

    /// <summary>
    /// 构造包含两个AABB的最小包围盒
    /// </summary>
    public AABB(AABB box0, AABB box1)
    {
        X = new Interval(Math.Min(box0.X.Min, box1.X.Min), Math.Max(box0.X.Max, box1.X.Max));
        Y = new Interval(Math.Min(box0.Y.Min, box1.Y.Min), Math.Max(box0.Y.Max, box1.Y.Max));
        Z = new Interval(Math.Min(box0.Z.Min, box1.Z.Min), Math.Max(box0.Z.Max, box1.Z.Max));
    }

    public Interval GetAxis(int n)
    {
        if (n == 1) return Y;
        if (n == 2) return Z;
        return X;
    }

    /// <summary>
    /// 检测射线是否与AABB相交
    /// 使用优化的slab方法
    /// </summary>
    public bool Hit(Ray r, Interval rayT)
    {
        var rayOrig = r.orig;
        var rayDir = r.dir;

        // 注意：不要修改传入的 rayT（Interval 是引用类型），否则在 BVH 递归时会产生副作用，导致漏判。
        double tMin = rayT.Min;
        double tMax = rayT.Max;

        for (int axis = 0; axis < 3; axis++)
        {
            var ax = GetAxis(axis);
            var adinv = 1.0 / (axis == 0 ? rayDir.x : axis == 1 ? rayDir.y : rayDir.z);
            var orig = axis == 0 ? rayOrig.x : axis == 1 ? rayOrig.y : rayOrig.z;

            var t0 = (ax.Min - orig) * adinv;
            var t1 = (ax.Max - orig) * adinv;

            if (t0 > t1)
            {
                var temp = t0;
                t0 = t1;
                t1 = temp;
            }

            if (t0 > tMin) tMin = t0;
            if (t1 < tMax) tMax = t1;

            if (tMax <= tMin)
                return false;
        }
        return true;
    }

    /// <summary>
    /// 扩展包围盒以包含一个点
    /// </summary>
    public void Expand(Vec3 point)
    {
        X.Min = Math.Min(X.Min, point.x);
        X.Max = Math.Max(X.Max, point.x);
        Y.Min = Math.Min(Y.Min, point.y);
        Y.Max = Math.Max(Y.Max, point.y);
        Z.Min = Math.Min(Z.Min, point.z);
        Z.Max = Math.Max(Z.Max, point.z);
    }

    /// <summary>
    /// 添加padding以避免零厚度的包围盒
    /// </summary>
    public static AABB Pad(AABB box)
    {
        double delta = 0.0001;
        var newX = box.X.Size() >= delta ? box.X : new Interval(box.X.Min - delta, box.X.Max + delta);
        var newY = box.Y.Size() >= delta ? box.Y : new Interval(box.Y.Min - delta, box.Y.Max + delta);
        var newZ = box.Z.Size() >= delta ? box.Z : new Interval(box.Z.Min - delta, box.Z.Max + delta);
        return new AABB(newX, newY, newZ);
    }
}
