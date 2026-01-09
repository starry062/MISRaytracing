namespace 光线追踪.raytracer;

using Raylib_cs;
using System.Runtime.InteropServices;
using System.Threading;

public sealed class BackgroundRenderer : IDisposable
{
    /// <summary>
    /// 为后台渲染线程准备的相机快照。
    /// <para>
    /// 这里刻意只保存生成射线所需的最小数据（原点 + 视口四条边向量），用于跨线程传递时避免引用可变对象，
    /// 并降低每次取样时的开销。
    /// </para>
    /// </summary>
    public readonly record struct CameraSnapshot(
        Vec3 Origin,
        Vec3 LowerLeftCorner,
        Vec3 Horizontal,
        Vec3 Vertical
    )
    {
        /// <summary>
        /// 根据归一化屏幕坐标 <paramref name="u"/>/<paramref name="v"/> 生成一条从相机原点出发的射线。
        /// </summary>
        public Ray GetRay(double u, double v) =>
            new Ray(Origin, LowerLeftCorner + u * Horizontal + v * Vertical - Origin);
    }

    /// <summary>
    /// 一次渲染请求的不可变快照。
    /// <para>
    /// 后台线程只读该对象，若主线程需要切换场景/相机，则通过替换整个请求来中断旧请求。
    /// </para>
    /// </summary>
    private sealed record class RenderRequest(
        int Id,
        Hittable World,
        CameraSnapshot Camera,
        int TargetSamples,
        int MaxDepth
    );

    // 画面尺寸（像素）。渲染缓冲区与累积缓冲区都基于该尺寸分配。
    private readonly int width;
    private readonly int height;

    // 射线着色函数（路径追踪/Whitted 等均可）。由外部注入，便于替换渲染策略。
    private readonly Func<Ray, Hittable, int, Vec3> rayColor;

    // “唤醒”后台线程：当有新请求/取消/暂停状态变化时 Set()，后台线程 Wait() 后 Reset()。
    private readonly ManualResetEventSlim wake = new ManualResetEventSlim(false);

    // 像素双缓冲交换锁：主线程上传纹理与后台线程交换缓冲必须互斥。
    private readonly object pixelSwapLock = new object();

    // 后台任务生命周期控制。
    private CancellationTokenSource? cts;
    private Task? task;

    // 当前渲染请求；主线程用 Volatile.Write 替换，后台线程用 Volatile.Read 获取。
    private RenderRequest? request;

    // 请求版本号：每次 RequestRender 自增。后台线程通过比对该值实现“中断旧请求”的快速退出。
    private int requestId = 0;

    // 已完成的采样数（对外可见的进度），用 Volatile/Interlocked 保证跨线程可见性。
    private int completedSamples = 0;

    // 目标采样数（对外可见），与请求一致；RequestRender 会更新，后台线程切换请求时也会同步一次。
    private int targetSamples = 1;

    // 暂停标记：主线程设置后唤醒后台线程，后台线程在内层循环检测该标记并停止继续采样。
    private bool paused = false;

    // 是否有新帧可供上传：后台线程在交换双缓冲后置 true，主线程上传后置 false。
    private bool hasNewFrame = false;

    // 每像素累积颜色（线性空间）。用于 progressive rendering：每次采样都叠加，再除以 sample 得到当前平均色。
    private Vec3[] accumulateColor;

    // 双缓冲像素数据（RGBA8888）：displayPixels 供主线程上传纹理，renderPixels 供后台线程写入。
    private byte[] displayPixels;
    private byte[] renderPixels;

    // 固定托管数组避免 GC 移动，Raylib.UpdateTexture 需要稳定指针。
    private GCHandle displayHandle;
    private GCHandle renderHandle;
    private nint displayPtr;
    private nint renderPtr;

    /// <summary>
    /// 创建一个后台渲染器实例（仅分配缓冲区，不会自动启动线程）。
    /// </summary>
    /// <param name="width">渲染宽度（像素）。</param>
    /// <param name="height">渲染高度（像素）。</param>
    /// <param name="rayColor">单条射线的着色函数：<c>(ray, world, maxDepth) =&gt; color</c>。</param>
    public BackgroundRenderer(int width, int height, Func<Ray, Hittable, int, Vec3> rayColor)
    {
        this.width = width;
        this.height = height;
        this.rayColor = rayColor;

        accumulateColor = new Vec3[width * height];
        displayPixels = new byte[width * height * 4];
        renderPixels = new byte[width * height * 4];

        displayHandle = GCHandle.Alloc(displayPixels, GCHandleType.Pinned);
        renderHandle = GCHandle.Alloc(renderPixels, GCHandleType.Pinned);
        displayPtr = displayHandle.AddrOfPinnedObject();
        renderPtr = renderHandle.AddrOfPinnedObject();

        Array.Fill(accumulateColor, new Vec3(0, 0, 0));
        ClearPixelBuffer(displayPixels);
        ClearPixelBuffer(renderPixels);
    }

    /// <summary>
    /// 已完成采样数（progressive rendering 的进度）。
    /// </summary>
    public int CompletedSamples => Volatile.Read(ref completedSamples);

    /// <summary>
    /// 目标采样数（当前请求的上限）。
    /// </summary>
    public int TargetSamples => Volatile.Read(ref targetSamples);

    /// <summary>
    /// 启动后台渲染任务。重复调用是安全的（已启动则直接返回）。
    /// </summary>
    public void Start()
    {
        if (cts != null)
            return;

        cts = new CancellationTokenSource();
        task = Task.Run(() => WorkerLoop(cts.Token));
    }

    /// <summary>
    /// 停止后台渲染任务（带取消信号并尝试等待短时间）。
    /// </summary>
    public void Stop()
    {
        if (cts == null)
            return;

        try
        {
            cts.Cancel();
            wake.Set();
            task?.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
        }
        finally
        {
            cts.Dispose();
            cts = null;
            task = null;
        }
    }

    /// <summary>
    /// 设置暂停状态；暂停后后台线程会停止继续采样，但不会释放资源。
    /// </summary>
    public void SetPaused(bool paused)
    {
        this.paused = paused;
        wake.Set();
    }

    /// <summary>
    /// 提交一次新的渲染请求（世界与相机应当是“快照”语义：提交后不再被修改）。
    /// <para>
    /// 提交新请求会立刻中断旧请求：后台线程在渲染过程中会反复检查 <c>requestId</c>，
    /// 发现变化后尽快退出当前采样，转而处理最新请求。
    /// </para>
    /// </summary>
    /// <param name="worldSnapshot">场景快照。</param>
    /// <param name="cameraSnapshot">相机快照。</param>
    /// <param name="targetSamples">目标采样数（&lt;=0 会被钳制到 1）。</param>
    /// <param name="maxDepth">最大递归深度/弹射次数。</param>
    public void RequestRender(Hittable worldSnapshot, CameraSnapshot cameraSnapshot, int targetSamples, int maxDepth)
    {
        if (targetSamples <= 0)
            targetSamples = 1;

        int newId = Interlocked.Increment(ref requestId);
        Volatile.Write(ref request, new RenderRequest(newId, worldSnapshot, cameraSnapshot, targetSamples, maxDepth));
        Volatile.Write(ref this.targetSamples, targetSamples);
        wake.Set();
    }

    /// <summary>
    /// 若有新帧则将当前 display 缓冲上传到纹理。
    /// <para>
    /// 该方法通常在主线程（绘制线程）调用，因为图形 API/窗口库往往要求纹理更新在主线程完成。
    /// </para>
    /// </summary>
    public unsafe void TryUploadToTexture(Texture2D texture)
    {
        lock (pixelSwapLock)
        {
            if (!hasNewFrame)
                return;

            Raylib_cs.Raylib.UpdateTexture(texture, (void*)displayPtr);
            hasNewFrame = false;
        }
    }

    /// <summary>
    /// 后台线程主循环：
    /// <list type="bullet">
    /// <item><description>等待唤醒（新请求/取消/暂停）。</description></item>
    /// <item><description>按请求逐 sample 渐进式渲染。</description></item>
    /// <item><description>每完成一个 sample 将 render 缓冲交换到 display，并标记有新帧。</description></item>
    /// </list>
    /// </summary>
    private void WorkerLoop(CancellationToken token)
    {
        int activeRequestId = -1;
        int currentSample = 0;

        // Parallel.For 会在多个线程上并行执行；为每个线程准备独立 RNG，避免锁竞争与相关性。
        var threadRandom = new ThreadLocal<Random>(() =>
            new Random(unchecked(Environment.TickCount * 31 + Thread.CurrentThread.ManagedThreadId)));

        try
        {
            while (!token.IsCancellationRequested)
            {
                wake.Wait(token);
                wake.Reset();

                while (!token.IsCancellationRequested)
                {
                    if (paused)
                        break;

                    var req = Volatile.Read(ref request);
                    if (req == null)
                        break;

                    if (req.Id != activeRequestId)
                    {
                        // 收到新请求：清空累积缓冲与像素缓冲，重置采样计数，从 0 开始渐进式渲染。
                        activeRequestId = req.Id;
                        currentSample = 0;
                        Array.Fill(accumulateColor, new Vec3(0, 0, 0));
                        ClearPixelBuffer(renderPixels);
                        Volatile.Write(ref completedSamples, 0);
                        Volatile.Write(ref targetSamples, req.TargetSamples);
                    }

                    if (currentSample >= req.TargetSamples)
                        break;

                    currentSample++;

                    // 渲染一个 sample（全屏一次）。若期间被取消或请求切换，返回 false 表示该 sample 作废。
                    bool completed = RenderSingleSample(req, currentSample, activeRequestId, threadRandom, token);
                    if (!completed)
                        continue;

                    Volatile.Write(ref completedSamples, currentSample);

                    lock (pixelSwapLock)
                    {
                        // 交换双缓冲：后台写入的 render -> 主线程可见的 display。
                        SwapBuffers_NoRealloc();
                        hasNewFrame = true;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            threadRandom.Dispose();
        }
    }

    /// <summary>
    /// 渲染单个采样（progressive rendering 的一次迭代）。
    /// <para>
    /// 会对整张图进行一次随机抖动采样并累加到 <c>accumulateColor</c>，同时把“当前平均色”写入 renderPixels。
    /// </para>
    /// </summary>
    /// <returns>
    /// 若返回 <see langword="true"/>，表示该 sample 属于预期请求且可用于展示；
    /// 若返回 <see langword="false"/>，表示取消或请求切换导致该 sample 作废。
    /// </returns>
    private bool RenderSingleSample(
        RenderRequest req,
        int currentSample,
        int expectedRequestId,
        ThreadLocal<Random> random,
        CancellationToken token
    )
    {
        // 这里选择按行并行（j 为行号），避免为每个像素创建任务的额外开销。
        var parallelOptions = new ParallelOptions { CancellationToken = token };

        try
        {
            Parallel.For(0, height, parallelOptions, j =>
            {
                // 快速检查：若主线程已提交新请求，则尽快停止当前渲染。
                if (Volatile.Read(ref requestId) != expectedRequestId)
                    return;

                var rng = random.Value!;

                for (int i = 0; i < width; i++)
                {
                    if (Volatile.Read(ref requestId) != expectedRequestId)
                        return;

                    int index = j * width + i;

                    // 随机抖动采样：对像素中心加入 [0,1) 噪声以实现抗锯齿与渐进式收敛。
                    var u = (i + rng.NextDouble()) / (width - 1);
                    var v = -((j + rng.NextDouble()) / (height - 1)) + 1;
                    Ray ray = req.Camera.GetRay(u, v);

                    var color = rayColor(ray, req.World, req.MaxDepth);
                    accumulateColor[index] = accumulateColor[index] + color;

                    // 写入“当前平均色”（而不是累计值），这样 displayPixels 随采样次数增加逐渐变得更稳定。
                    Vec3 avg = accumulateColor[index] / currentSample;
                    float r = (float)Math.Clamp(avg.x, 0.0, 0.999);
                    float g = (float)Math.Clamp(avg.y, 0.0, 0.999);
                    float b = (float)Math.Clamp(avg.z, 0.0, 0.999);

                    int offset = index * 4;
                    renderPixels[offset + 0] = (byte)(r * 255.0f);
                    renderPixels[offset + 1] = (byte)(g * 255.0f);
                    renderPixels[offset + 2] = (byte)(b * 255.0f);
                    renderPixels[offset + 3] = 255;
                }
            });
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        // 再检查一次：即使 Parallel.For 正常结束，也可能是在最后一刻切换了请求。
        return Volatile.Read(ref requestId) == expectedRequestId;
    }

    /// <summary>
    /// 将 RGBA8888 像素缓冲清为不透明黑色。
    /// </summary>
    private static void ClearPixelBuffer(byte[] buffer)
    {
        // RGBA8888：清成不透明黑色（A=255），避免纹理透明导致“白屏”。
        for (int i = 0; i < buffer.Length; i += 4)
        {
            buffer[i + 0] = 0;
            buffer[i + 1] = 0;
            buffer[i + 2] = 0;
            buffer[i + 3] = 255;
        }
    }

    /// <summary>
    /// 交换显示/渲染双缓冲（不重新分配数组），并同步更新对应的 pinned handle 与指针。
    /// <para>
    /// 注意：该方法必须在 <c>pixelSwapLock</c> 保护下调用。
    /// </para>
    /// </summary>
    private void SwapBuffers_NoRealloc()
    {
        (displayPixels, renderPixels) = (renderPixels, displayPixels);
        (displayHandle, renderHandle) = (renderHandle, displayHandle);
        (displayPtr, renderPtr) = (renderPtr, displayPtr);
    }

    /// <summary>
    /// 停止后台线程并释放 pinned 句柄与同步原语。
    /// </summary>
    public void Dispose()
    {
        Stop();

        if (displayHandle.IsAllocated)
            displayHandle.Free();
        if (renderHandle.IsAllocated)
            renderHandle.Free();

        wake.Dispose();
    }
}
