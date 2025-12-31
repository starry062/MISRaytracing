namespace 光线追踪;
using Assimp;
using Point3 = Vec3;

/// <summary>
/// 模型加载器
/// 使用Assimp.NET加载3D模型文件（OBJ, FBX, GLTF等）
/// </summary>
public static class ModelLoader
{
    /// <summary>
    /// 从文件加载3D模型并转换为Hittable对象
    /// </summary>
    /// <param name="filePath">模型文件路径</param>
    /// <param name="material">应用到模型的材质</param>
    /// <param name="scale">缩放比例</param>
    /// <param name="position">模型位置偏移</param>
    /// <param name="useBVH">是否使用BVH加速（推荐对复杂模型使用）</param>
    /// <returns>包含模型所有三角形的Hittable对象</returns>
    public static Hittable LoadModel(
        string filePath, 
        Material material, 
        double scale = 1.0, 
        Point3? position = null,
        bool useBVH = true)
    {
        position ??= new Point3(0, 0, 0);

        var importer = new AssimpContext();
        
        // 设置导入标志：三角化、生成法线、优化网格等
        var postProcessSteps = PostProcessSteps.Triangulate | 
                              PostProcessSteps.GenerateNormals |
                              PostProcessSteps.JoinIdenticalVertices |
                              PostProcessSteps.OptimizeMeshes;

        Scene scene;
        try
        {
            scene = importer.ImportFile(filePath, postProcessSteps);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"加载模型失败: {filePath}");
            Console.WriteLine($"错误: {ex.Message}");
            throw;
        }

        if (scene == null || scene.MeshCount == 0)
        {
            throw new Exception($"模型文件不包含网格数据: {filePath}");
        }

        Console.WriteLine($"成功加载模型: {filePath}");
        Console.WriteLine($"网格数量: {scene.MeshCount}");

        var triangles = new HittableList();
        int totalTriangles = 0;

        // 遍历场景中的所有网格
        foreach (var mesh in scene.Meshes)
        {
            if (!mesh.HasFaces || !mesh.HasVertices)
                continue;

            // 遍历网格中的所有面（三角形）
            for (int i = 0; i < mesh.FaceCount; i++)
            {
                var face = mesh.Faces[i];
                
                // 确保是三角形
                if (face.IndexCount != 3)
                    continue;

                // 获取三角形的三个顶点
                var v0Assimp = mesh.Vertices[face.Indices[0]];
                var v1Assimp = mesh.Vertices[face.Indices[1]];
                var v2Assimp = mesh.Vertices[face.Indices[2]];

                // 转换为我们的Vec3格式，应用缩放和位置偏移
                var v0 = new Point3(v0Assimp.X * scale, v0Assimp.Y * scale, v0Assimp.Z * scale) + position;
                var v1 = new Point3(v1Assimp.X * scale, v1Assimp.Y * scale, v1Assimp.Z * scale) + position;
                var v2 = new Point3(v2Assimp.X * scale, v2Assimp.Y * scale, v2Assimp.Z * scale) + position;

                // 创建三角形并添加到列表
                var triangle = new Triangle(v0, v1, v2, material);
                triangles.add(triangle);
                totalTriangles++;
            }
        }

        Console.WriteLine($"总三角形数量: {totalTriangles}");

        // 如果使用BVH加速，构建BVH树
        if (useBVH && totalTriangles > 0)
        {
            Console.WriteLine("正在构建BVH加速结构...");
            var bvh = new BVHNode(triangles);
            Console.WriteLine("BVH构建完成");
            return bvh;
        }

        return triangles;
    }

    /// <summary>
    /// 加载模型的简化版本，使用默认参数
    /// </summary>
    public static Hittable LoadModel(string filePath, Material material)
    {
        return LoadModel(filePath, material, 1.0, new Point3(0, 0, 0), true);
    }

    /// <summary>
    /// 获取支持的文件格式列表
    /// </summary>
    public static string[] GetSupportedFormats()
    {
        return new string[]
        {
            ".obj", ".fbx", ".dae", ".gltf", ".glb", ".blend", 
            ".3ds", ".ase", ".ifc", ".xgl", ".zgl", ".ply", 
            ".dxf", ".lwo", ".lws", ".lxo", ".stl", ".x", 
            ".ac", ".ms3d", ".cob", ".scn", ".bvh", ".csm"
        };
    }
}
