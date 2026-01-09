namespace 光线追踪.hittable;

/// <summary>
/// BVH (Bounding Volume Hierarchy) 节点
/// 用于加速光线追踪的空间划分数据结构
/// </summary>
public class BVHNode : Hittable
{
    private Hittable? left;
    private Hittable? right;
    private AABB bbox;

    public BVHNode(List<Hittable> objects, int start, int end)
    {
        // 随机选择一个轴进行排序
        int axis = Random.Shared.Next(0, 3);
        
        Comparison<Hittable> comparator = axis == 0 ? BoxXCompare : 
                                         axis == 1 ? BoxYCompare : 
                                         BoxZCompare;

        int objectSpan = end - start;

        if (objectSpan == 1)
        {
            left = right = objects[start];
        }
        else if (objectSpan == 2)
        {
            left = objects[start];
            right = objects[start + 1];
        }
        else
        {
            // 对物体列表进行排序
            objects.Sort(start, objectSpan, Comparer<Hittable>.Create(comparator));

            var mid = start + objectSpan / 2;
            left = new BVHNode(objects, start, mid);
            right = new BVHNode(objects, mid, end);
        }

        bbox = new AABB(left.BoundingBox(), right.BoundingBox());
    }

    public BVHNode(HittableList list) : this(list.Objects, 0, list.Objects.Count)
    {
    }

    public override HitRecord? Hit(Ray r, Interval ray_t)
    {
        if (!bbox.Hit(r, ray_t))
            return null;

        var hitLeft = left?.Hit(r, ray_t);
        var hitRight = right?.Hit(r, new Interval(ray_t.Min, hitLeft?.t ?? ray_t.Max));

        return hitRight ?? hitLeft;
    }

    public override AABB BoundingBox()
    {
        return bbox;
    }

    private static int BoxCompare(Hittable a, Hittable b, int axisIndex)
    {
        var aAxisInterval = a.BoundingBox().GetAxis(axisIndex);
        var bAxisInterval = b.BoundingBox().GetAxis(axisIndex);
        return aAxisInterval.Min.CompareTo(bAxisInterval.Min);
    }

    private static int BoxXCompare(Hittable a, Hittable b)
    {
        return BoxCompare(a, b, 0);
    }

    private static int BoxYCompare(Hittable a, Hittable b)
    {
        return BoxCompare(a, b, 1);
    }

    private static int BoxZCompare(Hittable a, Hittable b)
    {
        return BoxCompare(a, b, 2);
    }
}
