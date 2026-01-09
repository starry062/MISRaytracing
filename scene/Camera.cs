namespace 光线追踪.scene;
using Point3 = Vec3;

public class Camera
{
    public Vec3 horizontal;
    public Vec3 vertical;
    public Point3 origin;
    public Point3 lowerLeftCorner;
    
    // 相机参数
    private Point3 lookFrom;
    private Point3 lookAt;
    private Vec3 vUp;
    private double vFov;
    private double aspectRatio;
    
    // 用于旋转的角度
    private double yaw = 0;    // 水平旋转角度（绕Y轴）
    private double pitch = 0;  // 垂直旋转角度（绕X轴）
    private double distance;   // 相机到目标点的距离

    public Camera(Point3 lookFrom, Point3 lookAt, Vec3 vUp, double vFov, double aspectRatio)
    {
        this.lookFrom = lookFrom;
        this.lookAt = lookAt;
        this.vUp = vUp;
        this.vFov = vFov;
        this.aspectRatio = aspectRatio;
        
        // 计算初始距离和角度
        var direction = lookFrom - lookAt;
        distance = Vec3.Length(direction);
        
        // 计算初始yaw和pitch
        var dirNorm = Vec3.UnitVector(direction);
        yaw = Math.Atan2(dirNorm.x, dirNorm.z);
        pitch = Math.Asin(dirNorm.y);
        
        UpdateCamera();
    }

    private void UpdateCamera()
    {
        var theta = Double.DegreesToRadians(vFov);
        var h = Math.Tan(theta / 2);
        var viewportHeight = h * 2;
        var viewportWidth = viewportHeight * aspectRatio;

        var w = Vec3.UnitVector(lookFrom - lookAt);
        var u = Vec3.UnitVector(Vec3.Cross(vUp, w));
        var v = Vec3.Cross(w, u);

        horizontal = viewportWidth * u;
        vertical = viewportHeight * v;
        origin = lookFrom;
        lowerLeftCorner = origin - horizontal / 2 - vertical / 2 - w;
    }
    
    /// <summary>
    /// 旋转相机（基于鼠标或键盘输入）
    /// </summary>
    /// <param name="deltaYaw">水平旋转增量（弧度）</param>
    /// <param name="deltaPitch">垂直旋转增量（弧度）</param>
    public void Rotate(double deltaYaw, double deltaPitch)
    {
        yaw += deltaYaw;
        pitch += deltaPitch;
        
        // 限制pitch角度，避免翻转
        pitch = Math.Clamp(pitch, -Math.PI / 2 + 0.1, Math.PI / 2 - 0.1);
        
        // 根据角度计算新的lookFrom位置
        var x = distance * Math.Cos(pitch) * Math.Sin(yaw);
        var y = distance * Math.Sin(pitch);
        var z = distance * Math.Cos(pitch) * Math.Cos(yaw);
        
        lookFrom = lookAt + new Vec3(x, y, z);
        
        UpdateCamera();
    }
    
    /// <summary>
    /// 缩放（改变相机距离）
    /// </summary>
    /// <param name="deltaDistance">距离变化量</param>
    public void Zoom(double deltaDistance)
    {
        distance += deltaDistance;
        distance = Math.Max(0.5, distance); // 最小距离限制
        
        // 根据新距离更新lookFrom
        var direction = Vec3.UnitVector(lookFrom - lookAt);
        lookFrom = lookAt + direction * distance;
        
        UpdateCamera();
    }
    
    /// <summary>
    /// 平移相机和目标点
    /// </summary>
    public void Pan(Vec3 offset)
    {
        lookFrom = lookFrom + offset;
        lookAt = lookAt + offset;
        
        UpdateCamera();
    }

    public Ray GetRay(double u,double v)
    {
        return new Ray(origin,lowerLeftCorner + u * horizontal + v * vertical - origin);
    }
}
