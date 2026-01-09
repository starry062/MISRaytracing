namespace 光线追踪.util;

using Raylib_cs;
using static Raylib_cs.Raylib;

/// <summary>
/// 只负责相机的输入与移动（鼠标/键盘），不负责渲染。
/// </summary>
public sealed class CameraController
{
    private readonly object sceneLock;
    private readonly Camera camera;

    private bool isMouseDragging = false;
    private System.Numerics.Vector2 lastMousePos;

    private readonly double rotationSpeed;
    private readonly double zoomSpeed;
    private readonly double moveSpeed;
    private readonly double arrowRotateSpeed;

    public CameraController(
        Camera camera,
        object sceneLock,
        double rotationSpeed = 0.005,
        double zoomSpeed = 0.5,
        double moveSpeed = 0.1,
        double arrowRotateSpeed = 0.02
    )
    {
        this.camera = camera;
        this.sceneLock = sceneLock;
        this.rotationSpeed = rotationSpeed;
        this.zoomSpeed = zoomSpeed;
        this.moveSpeed = moveSpeed;
        this.arrowRotateSpeed = arrowRotateSpeed;
    }

    /// <summary>
    /// 处理一帧的相机输入。
    /// </summary>
    /// <returns>本帧相机是否发生移动/旋转/缩放。</returns>
    public bool Update()
    {
        bool moved = false;
        var mousePos = GetMousePosition();

        // 鼠标右键拖拽旋转
        if (IsMouseButtonPressed(MouseButton.Right))
        {
            isMouseDragging = true;
            lastMousePos = mousePos;
        }

        if (IsMouseButtonReleased(MouseButton.Right))
        {
            isMouseDragging = false;
        }

        if (isMouseDragging)
        {
            var delta = new System.Numerics.Vector2(
                mousePos.X - lastMousePos.X,
                mousePos.Y - lastMousePos.Y
            );

            if (Math.Abs(delta.X) > 0.1 || Math.Abs(delta.Y) > 0.1)
            {
                lock (sceneLock)
                {
                    // 轨道相机：让“鼠标向左拖 = 视角向左转”更符合直觉
                    camera.Rotate(-delta.X * rotationSpeed, -delta.Y * rotationSpeed);
                }
                moved = true;
            }

            lastMousePos = mousePos;
        }

        // 鼠标滚轮缩放
        var wheelMove = GetMouseWheelMove();
        if (Math.Abs(wheelMove) > 0.01)
        {
            lock (sceneLock)
            {
                camera.Zoom(-wheelMove * zoomSpeed);
            }
            moved = true;
        }

        // 键盘控制（WASD移动，QE上下）
        if (IsKeyDown(KeyboardKey.W))
        {
            lock (sceneLock)
            {
                camera.Pan(new Vec3(0, 0, moveSpeed));
            }
            moved = true;
        }
        if (IsKeyDown(KeyboardKey.S))
        {
            lock (sceneLock)
            {
                camera.Pan(new Vec3(0, 0, -moveSpeed));
            }
            moved = true;
        }
        if (IsKeyDown(KeyboardKey.A))
        {
            lock (sceneLock)
            {
                camera.Pan(new Vec3(moveSpeed, 0, 0));
            }
            moved = true;
        }
        if (IsKeyDown(KeyboardKey.D))
        {
            lock (sceneLock)
            {
                camera.Pan(new Vec3(-moveSpeed, 0, 0));
            }
            moved = true;
        }
        if (IsKeyDown(KeyboardKey.Q))
        {
            lock (sceneLock)
            {
                camera.Pan(new Vec3(0, -moveSpeed, 0));
            }
            moved = true;
        }
        if (IsKeyDown(KeyboardKey.E))
        {
            lock (sceneLock)
            {
                camera.Pan(new Vec3(0, moveSpeed, 0));
            }
            moved = true;
        }

        // 方向键旋转
        if (IsKeyDown(KeyboardKey.Left))
        {
            lock (sceneLock)
            {
                camera.Rotate(arrowRotateSpeed, 0);
            }
            moved = true;
        }
        if (IsKeyDown(KeyboardKey.Right))
        {
            lock (sceneLock)
            {
                camera.Rotate(-arrowRotateSpeed, 0);
            }
            moved = true;
        }
        if (IsKeyDown(KeyboardKey.Up))
        {
            lock (sceneLock)
            {
                camera.Rotate(0, arrowRotateSpeed);
            }
            moved = true;
        }
        if (IsKeyDown(KeyboardKey.Down))
        {
            lock (sceneLock)
            {
                camera.Rotate(0, -arrowRotateSpeed);
            }
            moved = true;
        }

        return moved;
    }
}
