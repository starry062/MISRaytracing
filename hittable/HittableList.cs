namespace 光线追踪.hittable;

/// <summary>
/// 可被命中的物体列表。
/// 该类实现了 Hittable 接口（或抽象基类），通过维护一个 Hittable 对象列表来判断光线是否与任一子物体相交。
/// </summary>
public class HittableList : Hittable
{
    /// <summary>
    /// 存放所有可被命中的物体（例如 Sphere、其他复合物体等）。
    /// </summary>
    public List<Hittable> Objects = new List<Hittable>();

    /// <summary>
    /// 空的构造函数，创建一个空的物体列表。
    /// </summary>
    public HittableList(){}

    /// <summary>
    /// 带单个物体的构造函数，方便初始化时直接添加一个物体。
    /// </summary>
    /// <param name="Object">要添加到列表的 Hittable 对象。</param>
    public HittableList(Hittable Object){add(Object);}

    /// <summary>
    /// 向列表中添加一个可被命中的物体。
    /// </summary>
    /// <param name="Object">要添加的物体。</param>
    public void add(Hittable Object){
        Objects.Add(Object);
    }

    /// <summary>
    /// 清空列表中所有物体。
    /// </summary>
    public void Clear(){
        Objects.Clear();
    }

    /// <summary>
    /// 计算包含所有物体的包围盒
    /// </summary>
    public override AABB BoundingBox()
    {
        if (Objects.Count == 0)
            return new AABB();

        AABB outputBox = Objects[0].BoundingBox();
        
        for (int i = 1; i < Objects.Count; i++)
        {
            outputBox = new AABB(outputBox, Objects[i].BoundingBox());
        }

        return outputBox;
    }

    /// <summary>
    /// 遍历列表，寻找距离射线原点最近的有效交点（在给定的时间区间 ray_t 内）。
    /// 如果找到任何命中，返回 true 并将 rec 设置为最近的命中记录。
    /// </summary>
    /// <param name="r">入射光线。</param>
    /// <param name="ray_t">可接受的 t 区间（ray 参数的最小/最大值）。</param>
    /// <param name="rec">输出：命中的记录（位置、法线、t 值等）。</param>
    /// <returns>是否命中任一列表中的物体。</returns>
    public override HitRecord? Hit(Ray r, Interval ray_t)
    {
        HitRecord? finalRec = null;
        var closestSoFar = ray_t.Max;

        foreach (var obj in Objects)
        {
            var tempRec = obj.Hit(r, new Interval(ray_t.Min, closestSoFar));
            if (tempRec != null)
            {
                closestSoFar = tempRec.t;
                finalRec = tempRec;
            }
        }

        return finalRec;
    }
}
