namespace 光线追踪.util;
using Assimp;
using Material = 光线追踪.scene.Material;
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
        bool useBVH = true,
        bool autoPlace = false,
        double groundY = -0.5,
        double desiredZ = -1.5)
    {
        position ??= new Point3(0, 0, 0);
        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? "";
        var textureCache = new Dictionary<string, ITexture>(StringComparer.OrdinalIgnoreCase);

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

        // 可选：自动摆放（居中 XZ，并让模型底部落在 groundY 上）
        if (autoPlace)
        {
            double minX = double.PositiveInfinity, minY = double.PositiveInfinity, minZ = double.PositiveInfinity;
            double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity, maxZ = double.NegativeInfinity;

            foreach (var mesh in scene.Meshes)
            {
                if (!mesh.HasVertices)
                    continue;

                foreach (var v in mesh.Vertices)
                {
                    double x = v.X * scale;
                    double y = v.Y * scale;
                    double z = v.Z * scale;

                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                    minZ = Math.Min(minZ, z);
                    maxX = Math.Max(maxX, x);
                    maxY = Math.Max(maxY, y);
                    maxZ = Math.Max(maxZ, z);
                }
            }

            if (!double.IsInfinity(minX))
            {
                double centerX = (minX + maxX) * 0.5;
                double centerZ = (minZ + maxZ) * 0.5;

                // 让模型底部（minY）对齐到 groundY，并把模型中心放到 X=0，Z=desiredZ
                var autoOffset = new Point3(-centerX, groundY - minY, desiredZ - centerZ);
                position = position + autoOffset;
            }
        }

        // 遍历场景中的所有网格
        foreach (var mesh in scene.Meshes)
        {
            if (!mesh.HasFaces || !mesh.HasVertices)
                continue;

            // 每个 mesh 可以有自己的材质/贴图
            Material meshMaterial = material;
            if (mesh.MaterialIndex >= 0 && mesh.MaterialIndex < scene.MaterialCount)
            {
                var assimpMat = scene.Materials[mesh.MaterialIndex];
                if (assimpMat.GetMaterialTexture(TextureType.Diffuse, 0, out var slot))
                {
                    var texPath = (slot.FilePath ?? "").Trim();
                    if (texPath.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                        texPath = texPath["file:".Length..];

                    texPath = texPath.Trim().Trim('"');
                    texPath = texPath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                    if (texPath.StartsWith($".{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                        texPath = texPath[2..];

                    if (!string.IsNullOrWhiteSpace(texPath))
                    {
                        var candidates = new List<string>(capacity: 3);

                        if (Path.IsPathRooted(texPath))
                        {
                            candidates.Add(texPath);
                        }
                        else
                        {
                            candidates.Add(Path.GetFullPath(Path.Combine(directory, texPath)));
                            candidates.Add(Path.GetFullPath(Path.Combine(directory, Path.GetFileName(texPath))));
                        }

                        string? fullTexPath = candidates.FirstOrDefault(File.Exists);
                        if (fullTexPath == null)
                        {
                            Console.WriteLine($"Diffuse texture missing: '{texPath}' (searched: {string.Join(", ", candidates)})");
                            fullTexPath = candidates[0];
                        }
                        else
                        {
                            Console.WriteLine($"Diffuse texture: {texPath} -> {fullTexPath}");
                        }

                        try
                        {
                            if (!textureCache.TryGetValue(fullTexPath, out var tex))
                            {
                                tex = new ImageTexture(fullTexPath);
                                textureCache[fullTexPath] = tex;
                            }
                            meshMaterial = new Lambertian(tex);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"贴图加载失败: {fullTexPath} ({ex.Message})");
                        }
                    }
                }
            }

            bool hasUv = mesh.TextureCoordinateChannelCount > 0 && mesh.HasTextureCoords(0);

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
                Triangle triangle;
                if (hasUv)
                {
                    var uv0a = mesh.TextureCoordinateChannels[0][face.Indices[0]];
                    var uv1a = mesh.TextureCoordinateChannels[0][face.Indices[1]];
                    var uv2a = mesh.TextureCoordinateChannels[0][face.Indices[2]];

                    var uv0 = new System.Numerics.Vector2(uv0a.X, uv0a.Y);
                    var uv1 = new System.Numerics.Vector2(uv1a.X, uv1a.Y);
                    var uv2 = new System.Numerics.Vector2(uv2a.X, uv2a.Y);

                    triangle = new Triangle(v0, v1, v2, uv0, uv1, uv2, meshMaterial);
                }
                else
                {
                    triangle = new Triangle(v0, v1, v2, meshMaterial);
                }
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
