namespace 光线追踪.util;

using Raylib_cs;
using System.Runtime.InteropServices;
using static Raylib_cs.Raylib;

/// <summary>
/// UI管理器
/// 负责所有用户界面的绘制和交互逻辑
/// </summary>
public class UIManager
{
    private const int uiPanelWidth = 250;
    private readonly int imgWidth;
    private readonly int imgHeight;
    
    // 状态管理
    private readonly StatusManager status;
    
    // 当前标签页
    private int currentTab = 0; // 0=模型加载, 1=球体创建, 2=灯光/天空
    
    // 模型加载输入
    public string ModelPathInput { get; set; } = "";
    public string ModelScaleInput { get; set; } = "1.0";
    public bool ModelAutoPlace { get; set; } = true;
    public string ModelPosXInput { get; set; } = "0";
    public string ModelPosYInput { get; set; } = "0";
    public string ModelPosZInput { get; set; } = "0";
    private bool isInputActive = false;
    private const int maxInputLength = 200;
    
    // 球体创建参数
    public string SphereXInput { get; set; } = "0";
    public string SphereYInput { get; set; } = "0";
    public string SphereZInput { get; set; } = "0";
    public string SphereRadiusInput { get; set; } = "0.5";
    public int SelectedMaterialType { get; set; } = 0; // 0=Lambertian, 1=Metal, 2=Dialectric
    public string ColorRInput { get; set; } = "0.7";
    public string ColorGInput { get; set; } = "0.3";
    public string ColorBInput { get; set; } = "0.3";
    public string FuzzInput { get; set; } = "0.0";
    public string RefIdxInput { get; set; } = "1.5";
    private int activeInputField = -1; // -1=无, 0-8=各个输入框

    // 灯光创建参数（点光源 + 可视化球）
    public string LightXInput { get; set; } = "0";
    public string LightYInput { get; set; } = "2";
    public string LightZInput { get; set; } = "-2";
    public string LightRadiusInput { get; set; } = "0.2";
    public string LightIntensityInput { get; set; } = "10";
    public string LightColorRInput { get; set; } = "1.0";
    public string LightColorGInput { get; set; } = "1.0";
    public string LightColorBInput { get; set; } = "1.0";

    // 天空背景
    public int SelectedBackgroundType { get; set; } = 0; // 0=自然天空, 1=纯色
    public string BackgroundRInput { get; set; } = "0.1";
    public string BackgroundGInput { get; set; } = "0.1";
    public string BackgroundBInput { get; set; } = "0.1";

    // 场景管理（模型/灯光列表）
    private readonly object listLock = new object();
    private readonly List<string> modelItems = new List<string>();
    private readonly List<string> lightItems = new List<string>();
    public int SelectedModelIndex = -1;
    public int SelectedLightIndex = -1;
    private int modelListOffset = 0;
    private int lightListOffset = 0;
    private const int maxListVisible = 6;
    
    // 事件回调
    public event Action? OnLoadModel;
    public event Action? OnClearModelPath;
    public event Action? OnResetScene;
    public event Action? OnCreateSphere;
    public event Action? OnResetSphereInputs;
    public event Action? OnCreateLight;
    public event Action? OnResetLightInputs;
    public event Action? OnBackgroundChanged;
    public event Action<bool>? OnTogglePause;
    public event Action<int>? OnRemoveModel;
    public event Action? OnClearModels;
    public event Action<int>? OnRemoveLight;
    public event Action? OnClearLights;
    
    public UIManager(int imgWidth, int imgHeight, StatusManager status)
    {
        this.imgWidth = imgWidth;
        this.imgHeight = imgHeight;
        this.status = status;
    }

    public void SetModelItems(IEnumerable<string> items)
    {
        lock (listLock)
        {
            modelItems.Clear();
            modelItems.AddRange(items);
            if (SelectedModelIndex >= modelItems.Count)
                SelectedModelIndex = modelItems.Count - 1;
            modelListOffset = Math.Clamp(modelListOffset, 0, Math.Max(0, modelItems.Count - maxListVisible));
        }
    }

    public void SetLightItems(IEnumerable<string> items)
    {
        lock (listLock)
        {
            lightItems.Clear();
            lightItems.AddRange(items);
            if (SelectedLightIndex >= lightItems.Count)
                SelectedLightIndex = lightItems.Count - 1;
            lightListOffset = Math.Clamp(lightListOffset, 0, Math.Max(0, lightItems.Count - maxListVisible));
        }
    }

    private static string? ReadClipboardText()
    {
        unsafe
        {
            sbyte* ptr = GetClipboardText();
            if (ptr == null)
                return null;

            return Marshal.PtrToStringUTF8((nint)ptr);
        }
    }
    
    /// <summary>
    /// 绘制主UI面板
    /// </summary>
    public void DrawUI(int currentSample, int maxSamples, bool isPaused)
    {
        // 绘制半透明背景面板
        DrawRectangle(imgWidth - uiPanelWidth, 0, uiPanelWidth, imgHeight, 
            new Color(30, 30, 30, 220));
        
        int yPos = 20;
        int xPos = imgWidth - uiPanelWidth + 20;
        var mousePos = GetMousePosition();
        
        // 标题
        DrawText("Control Panel", xPos, yPos, 18, Color.White);
        yPos += 35;
        
        // 标签页按钮
        DrawTabs(xPos, yPos, mousePos);
        yPos += 35;
        
        // 显示当前采样数
        DrawText($"Samples: {currentSample}/{maxSamples}", xPos, yPos, 14, Color.LightGray);
        yPos += 25;

        // 暂停/继续按钮
        var pauseBtnRect = new Rectangle(xPos, yPos, 200, 30);
        bool isPauseBtnHovered = CheckCollisionPointRec(mousePos, pauseBtnRect);

        DrawRectangleRec(pauseBtnRect, isPauseBtnHovered ?
            (isPaused ? new Color(70, 180, 70, 255) : new Color(180, 70, 70, 255)) :
            (isPaused ? new Color(50, 150, 50, 255) : new Color(150, 50, 50, 255)));
        DrawRectangleLinesEx(pauseBtnRect, 2, Color.White);

        string btnText = isPaused ? "Resume Rendering" : "Pause Rendering";
        int textWidth = MeasureText(btnText, 14);
        DrawText(btnText, (int)(pauseBtnRect.X + (pauseBtnRect.Width - textWidth) / 2),
            (int)(pauseBtnRect.Y + 8), 14, Color.White);

        if (isPauseBtnHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            OnTogglePause?.Invoke(!isPaused);
        }

        yPos += 40;
        
        // 显示状态
        DrawText($"Status:", xPos, yPos, 12, Color.Gray);
        yPos += 15;
        DrawText(status.CurrentMessage, xPos, yPos, 11, Color.Yellow);
        yPos += 30;
        
        // 根据当前标签页显示不同内容
        if (currentTab == 0)
        {
            DrawModelLoadTab(xPos, yPos, mousePos);
        }
        else if (currentTab == 1)
        {
            DrawSphereCreationTab(xPos, yPos, mousePos);
        }
        else if (currentTab == 2)
        {
            DrawLightingSkyTab(xPos, yPos, mousePos);
        }
    }
    
    /// <summary>
    /// 绘制相机控制提示
    /// </summary>
    public void DrawCameraControlHints()
    {
        int yPos = imgHeight - 120;
        int xPos = 10;
        
        // 绘制半透明背景
        DrawRectangle(xPos - 5, yPos - 5, 280, 115, new Color(0, 0, 0, 150));
        
        DrawText("Camera Controls:", xPos, yPos, 14, Color.White);
        yPos += 20;
        DrawText("Right Mouse: Rotate", xPos, yPos, 12, Color.LightGray);
        yPos += 18;
        DrawText("Mouse Wheel: Zoom", xPos, yPos, 12, Color.LightGray);
        yPos += 18;
        DrawText("WASD: Move horizontally", xPos, yPos, 12, Color.LightGray);
        yPos += 18;
        DrawText("Q/E: Move up/down", xPos, yPos, 12, Color.LightGray);
        yPos += 18;
        DrawText("Arrow Keys: Rotate", xPos, yPos, 12, Color.LightGray);
    }
    
    /// <summary>
    /// 绘制预览模式指示器
    /// </summary>
    public void DrawPreviewModeIndicator()
    {
        DrawText("PREVIEW MODE", 10, 10, 20, Color.Orange);
    }
    
    private void DrawTabs(int xPos, int yPos, System.Numerics.Vector2 mousePos)
    {
        var tab1Rect = new Rectangle(xPos, yPos, 70, 25);
        var tab2Rect = new Rectangle(xPos + 75, yPos, 70, 25);
        var tab3Rect = new Rectangle(xPos + 150, yPos, 70, 25);
        
        bool isTab1Hovered = CheckCollisionPointRec(mousePos, tab1Rect);
        bool isTab2Hovered = CheckCollisionPointRec(mousePos, tab2Rect);
        bool isTab3Hovered = CheckCollisionPointRec(mousePos, tab3Rect);
        
        // 标签1：模型加载
        DrawRectangleRec(tab1Rect, currentTab == 0 ? 
            new Color(70, 130, 180, 255) : 
            new Color(50, 80, 120, 255));
        DrawRectangleLinesEx(tab1Rect, 1, Color.White);
        DrawText("Model", (int)(tab1Rect.X + 14), (int)(tab1Rect.Y + 6), 12, Color.White);
        
        if (isTab1Hovered && IsMouseButtonPressed(MouseButton.Left))
            currentTab = 0;
        
        // 标签2：球体创建
        DrawRectangleRec(tab2Rect, currentTab == 1 ? 
            new Color(70, 130, 180, 255) : 
            new Color(50, 80, 120, 255));
        DrawRectangleLinesEx(tab2Rect, 1, Color.White);
        DrawText("Sphere", (int)(tab2Rect.X + 12), (int)(tab2Rect.Y + 6), 12, Color.White);
        
        if (isTab2Hovered && IsMouseButtonPressed(MouseButton.Left))
            currentTab = 1;

        // 标签3：灯光/天空
        DrawRectangleRec(tab3Rect, currentTab == 2 ?
            new Color(70, 130, 180, 255) :
            new Color(50, 80, 120, 255));
        DrawRectangleLinesEx(tab3Rect, 1, Color.White);
        DrawText("Light", (int)(tab3Rect.X + 14), (int)(tab3Rect.Y + 6), 12, Color.White);

        if (isTab3Hovered && IsMouseButtonPressed(MouseButton.Left))
            currentTab = 2;
    }

    private void DrawLightingSkyTab(int xPos, int yPos, System.Numerics.Vector2 mousePos)
    {
        DrawText("Add Point Light:", xPos, yPos, 14, Color.White);
        yPos += 22;

        DrawText("Pos (X Y Z)", xPos, yPos, 11, Color.Gray);
        yPos += 15;
        LightXInput = DrawSmallInputValue(new Rectangle(xPos, yPos, 60, 20), LightXInput, 20, mousePos);
        LightYInput = DrawSmallInputValue(new Rectangle(xPos + 70, yPos, 60, 20), LightYInput, 21, mousePos);
        LightZInput = DrawSmallInputValue(new Rectangle(xPos + 140, yPos, 60, 20), LightZInput, 22, mousePos);
        yPos += 28;

        DrawText("Color (R G B)", xPos, yPos, 11, Color.Gray);
        yPos += 15;
        LightColorRInput = DrawSmallInputValue(new Rectangle(xPos, yPos, 60, 20), LightColorRInput, 23, mousePos);
        LightColorGInput = DrawSmallInputValue(new Rectangle(xPos + 70, yPos, 60, 20), LightColorGInput, 24, mousePos);
        LightColorBInput = DrawSmallInputValue(new Rectangle(xPos + 140, yPos, 60, 20), LightColorBInput, 25, mousePos);
        yPos += 28;

        DrawText("Intensity / Radius", xPos, yPos, 11, Color.Gray);
        yPos += 15;
        LightIntensityInput = DrawSmallInputValue(new Rectangle(xPos, yPos, 95, 20), LightIntensityInput, 26, mousePos);
        LightRadiusInput = DrawSmallInputValue(new Rectangle(xPos + 105, yPos, 95, 20), LightRadiusInput, 27, mousePos);
        yPos += 30;

        var addBtnRect = new Rectangle(xPos, yPos, 200, 30);
        bool isAddHovered = CheckCollisionPointRec(mousePos, addBtnRect);
        DrawRectangleRec(addBtnRect, isAddHovered ? new Color(70, 180, 70, 255) : new Color(50, 150, 50, 255));
        DrawRectangleLinesEx(addBtnRect, 2, Color.White);
        DrawText("Add Light", (int)(addBtnRect.X + 62), (int)(addBtnRect.Y + 8), 14, Color.White);
        if (isAddHovered && IsMouseButtonPressed(MouseButton.Left))
            OnCreateLight?.Invoke();

        yPos += 40;

        var resetBtnRect = new Rectangle(xPos, yPos, 200, 30);
        bool isResetHovered = CheckCollisionPointRec(mousePos, resetBtnRect);
        DrawRectangleRec(resetBtnRect, isResetHovered ? new Color(180, 100, 70, 255) : new Color(150, 80, 50, 255));
        DrawRectangleLinesEx(resetBtnRect, 2, Color.White);
        DrawText("Reset Light", (int)(resetBtnRect.X + 55), (int)(resetBtnRect.Y + 8), 14, Color.White);
        if (isResetHovered && IsMouseButtonPressed(MouseButton.Left))
            OnResetLightInputs?.Invoke();

        yPos += 50;

        DrawText("Sky:", xPos, yPos, 14, Color.White);
        yPos += 22;

        var sky1Rect = new Rectangle(xPos, yPos, 10, 10);
        var sky2Rect = new Rectangle(xPos, yPos + 16, 10, 10);

        DrawCircle((int)(sky1Rect.X + 5), (int)(sky1Rect.Y + 5), 5, Color.Gray);
        if (SelectedBackgroundType == 0)
            DrawCircle((int)(sky1Rect.X + 5), (int)(sky1Rect.Y + 5), 3, Color.SkyBlue);
        DrawText("Natural", xPos + 15, yPos, 11, Color.LightGray);
        if (CheckCollisionPointRec(mousePos, sky1Rect) && IsMouseButtonPressed(MouseButton.Left))
        {
            SelectedBackgroundType = 0;
            OnBackgroundChanged?.Invoke();
        }

        DrawCircle((int)(sky2Rect.X + 5), (int)(sky2Rect.Y + 5), 5, Color.Gray);
        if (SelectedBackgroundType == 1)
            DrawCircle((int)(sky2Rect.X + 5), (int)(sky2Rect.Y + 5), 3, Color.SkyBlue);
        DrawText("Solid", xPos + 15, yPos + 16, 11, Color.LightGray);
        if (CheckCollisionPointRec(mousePos, sky2Rect) && IsMouseButtonPressed(MouseButton.Left))
        {
            SelectedBackgroundType = 1;
            OnBackgroundChanged?.Invoke();
        }

        yPos += 40;

        DrawText("Solid Color (R G B)", xPos, yPos, 11, Color.Gray);
        yPos += 15;
        BackgroundRInput = DrawSmallInputValue(new Rectangle(xPos, yPos, 60, 20), BackgroundRInput, 28, mousePos);
        BackgroundGInput = DrawSmallInputValue(new Rectangle(xPos + 70, yPos, 60, 20), BackgroundGInput, 29, mousePos);
        BackgroundBInput = DrawSmallInputValue(new Rectangle(xPos + 140, yPos, 60, 20), BackgroundBInput, 30, mousePos);
        yPos += 30;

        var applySkyRect = new Rectangle(xPos, yPos, 200, 30);
        bool isApplyHovered = CheckCollisionPointRec(mousePos, applySkyRect);
        DrawRectangleRec(applySkyRect, isApplyHovered ? new Color(70, 130, 180, 255) : new Color(50, 80, 120, 255));
        DrawRectangleLinesEx(applySkyRect, 2, Color.White);
        DrawText("Apply Sky", (int)(applySkyRect.X + 58), (int)(applySkyRect.Y + 8), 14, Color.White);
        if (isApplyHovered && IsMouseButtonPressed(MouseButton.Left))
            OnBackgroundChanged?.Invoke();

        yPos += 45;

        DrawText("Lights:", xPos, yPos, 14, Color.White);
        yPos += 22;
        yPos = DrawItemList(lightItems, ref lightListOffset, ref SelectedLightIndex, xPos, yPos, mousePos);

        var removeRect = new Rectangle(xPos, yPos, 95, 28);
        var clearRect = new Rectangle(xPos + 105, yPos, 95, 28);
        bool removeHovered = CheckCollisionPointRec(mousePos, removeRect);
        bool clearHovered = CheckCollisionPointRec(mousePos, clearRect);

        bool canRemove;
        int selectedIndex;
        lock (listLock)
        {
            selectedIndex = SelectedLightIndex;
            canRemove = selectedIndex >= 0 && selectedIndex < lightItems.Count;
        }

        DrawRectangleRec(removeRect,
            canRemove
                ? (removeHovered ? new Color(180, 120, 70, 255) : new Color(150, 100, 50, 255))
                : new Color(70, 70, 70, 255));
        DrawRectangleLinesEx(removeRect, 2, Color.White);
        DrawText("Remove", (int)(removeRect.X + 18), (int)(removeRect.Y + 6), 14, Color.White);

        DrawRectangleRec(clearRect, clearHovered ? new Color(180, 70, 70, 255) : new Color(150, 50, 50, 255));
        DrawRectangleLinesEx(clearRect, 2, Color.White);
        DrawText("Clear", (int)(clearRect.X + 25), (int)(clearRect.Y + 6), 14, Color.White);

        if (canRemove && removeHovered && IsMouseButtonPressed(MouseButton.Left))
            OnRemoveLight?.Invoke(selectedIndex);
        if (clearHovered && IsMouseButtonPressed(MouseButton.Left))
            OnClearLights?.Invoke();
    }
    
    private void DrawModelLoadTab(int xPos, int yPos, System.Numerics.Vector2 mousePos)
    {
        // 模型路径标签
        DrawText("Model Path:", xPos, yPos, 14, Color.White);
        yPos += 25;
        
        // 文本输入框
        var inputRect = new Rectangle(xPos, yPos, 150, 30);
        var pasteRect = new Rectangle(xPos + 155, yPos, 45, 30);
        bool isInputHovered = CheckCollisionPointRec(mousePos, inputRect);
        bool isPasteHovered = CheckCollisionPointRec(mousePos, pasteRect);
        
        // 绘制输入框背景
        DrawRectangleRec(inputRect, isInputActive ? 
            new Color(60, 60, 60, 255) : 
            new Color(40, 40, 40, 255));
        DrawRectangleLinesEx(inputRect, 2, isInputActive ? 
            Color.SkyBlue : Color.Gray);

        // 粘贴按钮
        DrawRectangleRec(pasteRect, isPasteHovered ?
            new Color(70, 130, 180, 255) :
            new Color(50, 80, 120, 255));
        DrawRectangleLinesEx(pasteRect, 2, Color.White);
        DrawText("Paste", (int)(pasteRect.X + 6), (int)(pasteRect.Y + 8), 12, Color.White);
        
        // 点击激活输入框
        if (isInputHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            isInputActive = true;
            activeInputField = -1;
        }
        else if (isPasteHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            isInputActive = true;
            activeInputField = -1;
            var text = ReadClipboardText();
            if (!string.IsNullOrEmpty(text))
            {
                text = text.Trim('\0', '"', '\'');
                if (text.Length > maxInputLength)
                    text = text.Substring(0, maxInputLength);
                ModelPathInput = text;
            }
        }
        else if (!isInputHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            isInputActive = false;
        }
        
        // 处理键盘输入
        if (isInputActive)
        {
            // Ctrl+V 粘贴
            if ((IsKeyDown(KeyboardKey.LeftControl) || IsKeyDown(KeyboardKey.RightControl)) && IsKeyPressed(KeyboardKey.V))
            {
                var text = ReadClipboardText();
                if (!string.IsNullOrEmpty(text))
                {
                    text = text.Trim('\0', '"', '\'');
                    if (text.Length > maxInputLength)
                        text = text.Substring(0, maxInputLength);
                    ModelPathInput = text;
                }
            }

            int key = GetCharPressed();
            while (key > 0)
            {
                if ((key >= 32) && (key <= 125) && (ModelPathInput.Length < maxInputLength))
                {
                    ModelPathInput += (char)key;
                }
                key = GetCharPressed();
            }
            
            if (IsKeyPressed(KeyboardKey.Backspace) && ModelPathInput.Length > 0)
            {
                ModelPathInput = ModelPathInput.Substring(0, ModelPathInput.Length - 1);
            }
        }
        
        // 显示输入文本（带滚动）
        string displayText = ModelPathInput;
        if (displayText.Length > 25)
        {
            displayText = "..." + displayText.Substring(displayText.Length - 22);
        }
        
        DrawText(displayText.Length > 0 ? displayText : "Enter path...", 
            (int)(inputRect.X + 5), (int)(inputRect.Y + 7), 12, 
            displayText.Length > 0 ? Color.White : Color.DarkGray);
        
        // 光标闪烁
        if (isInputActive && ((GetTime() % 1.0) < 0.5))
        {
            int cursorX = (int)(inputRect.X + 5 + MeasureText(displayText, 12));
            DrawText("|", cursorX, (int)(inputRect.Y + 7), 12, Color.White);
        }
        
        yPos += 40;

        // 模型缩放
        DrawText("Scale:", xPos, yPos, 12, Color.White);
        ModelScaleInput = DrawSmallInputValue(new Rectangle(xPos + 50, yPos - 2, 60, 18), ModelScaleInput, 100, mousePos);
        yPos += 30;

        // 自动摆放开关
        DrawText("Auto Place:", xPos, yPos, 12, Color.White);
        var toggleRect = new Rectangle(xPos + 90, yPos - 1, 16, 16);
        bool toggleHovered = CheckCollisionPointRec(mousePos, toggleRect);
        DrawRectangleRec(toggleRect, ModelAutoPlace ? new Color(70, 180, 70, 255) : new Color(80, 80, 80, 255));
        DrawRectangleLinesEx(toggleRect, 1, toggleHovered ? Color.SkyBlue : Color.Gray);
        if (toggleHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            ModelAutoPlace = !ModelAutoPlace;
            activeInputField = -1;
            isInputActive = false;
        }
        yPos += 26;

        // 位置偏移（作为额外偏移；Auto Place 打开时依然生效）
        DrawText("Pos:", xPos, yPos, 12, Color.White);
        ModelPosXInput = DrawSmallInputValue(new Rectangle(xPos + 35, yPos - 2, 45, 18), ModelPosXInput, 101, mousePos);
        ModelPosYInput = DrawSmallInputValue(new Rectangle(xPos + 85, yPos - 2, 45, 18), ModelPosYInput, 102, mousePos);
        ModelPosZInput = DrawSmallInputValue(new Rectangle(xPos + 135, yPos - 2, 45, 18), ModelPosZInput, 103, mousePos);
        yPos += 30;
        
        // 加载按钮
        var loadBtnRect = new Rectangle(xPos, yPos, 95, 35);
        bool isLoadHovered = CheckCollisionPointRec(mousePos, loadBtnRect);
        
        DrawRectangleRec(loadBtnRect, isLoadHovered ? 
            new Color(70, 180, 70, 255) : 
            new Color(50, 150, 50, 255));
        DrawRectangleLinesEx(loadBtnRect, 2, Color.White);
        DrawText("Load", (int)(loadBtnRect.X + 25), (int)(loadBtnRect.Y + 8), 16, Color.White);
        
        if (isLoadHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            OnLoadModel?.Invoke();
        }
        
        // 清空按钮
        var clearBtnRect = new Rectangle(xPos + 105, yPos, 95, 35);
        bool isClearHovered = CheckCollisionPointRec(mousePos, clearBtnRect);
        
        DrawRectangleRec(clearBtnRect, isClearHovered ? 
            new Color(180, 100, 70, 255) : 
            new Color(150, 80, 50, 255));
        DrawRectangleLinesEx(clearBtnRect, 2, Color.White);
        DrawText("Clear", (int)(clearBtnRect.X + 20), (int)(clearBtnRect.Y + 8), 16, Color.White);
        
        if (isClearHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            OnClearModelPath?.Invoke();
        }
        
        yPos += 50;
        
        // 重置场景按钮
        var resetBtnRect = new Rectangle(xPos, yPos, 200, 35);
        bool isResetHovered = CheckCollisionPointRec(mousePos, resetBtnRect);
        
        DrawRectangleRec(resetBtnRect, isResetHovered ? 
            new Color(180, 70, 70, 255) : 
            new Color(150, 50, 50, 255));
        DrawRectangleLinesEx(resetBtnRect, 2, Color.White);
        DrawText("Reset Scene", (int)(resetBtnRect.X + 50), (int)(resetBtnRect.Y + 8), 16, Color.White);
        
        if (isResetHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            OnResetScene?.Invoke();
        }
        
        yPos += 45;

        DrawText("Scene Models:", xPos, yPos, 14, Color.White);
        yPos += 22;
        yPos = DrawItemList(modelItems, ref modelListOffset, ref SelectedModelIndex, xPos, yPos, mousePos);

        var removeRect = new Rectangle(xPos, yPos, 95, 28);
        var clearRect = new Rectangle(xPos + 105, yPos, 95, 28);
        bool removeHovered = CheckCollisionPointRec(mousePos, removeRect);
        bool clearHovered = CheckCollisionPointRec(mousePos, clearRect);

        bool canRemove;
        int selectedIndex;
        lock (listLock)
        {
            selectedIndex = SelectedModelIndex;
            canRemove = selectedIndex >= 0 && selectedIndex < modelItems.Count;
        }

        DrawRectangleRec(removeRect,
            canRemove
                ? (removeHovered ? new Color(180, 120, 70, 255) : new Color(150, 100, 50, 255))
                : new Color(70, 70, 70, 255));
        DrawRectangleLinesEx(removeRect, 2, Color.White);
        DrawText("Remove", (int)(removeRect.X + 18), (int)(removeRect.Y + 6), 14, Color.White);

        DrawRectangleRec(clearRect, clearHovered ? new Color(180, 70, 70, 255) : new Color(150, 50, 50, 255));
        DrawRectangleLinesEx(clearRect, 2, Color.White);
        DrawText("Clear", (int)(clearRect.X + 25), (int)(clearRect.Y + 6), 14, Color.White);

        if (canRemove && removeHovered && IsMouseButtonPressed(MouseButton.Left))
            OnRemoveModel?.Invoke(selectedIndex);
        if (clearHovered && IsMouseButtonPressed(MouseButton.Left))
            OnClearModels?.Invoke();

        yPos += 40;
        
        // 使用说明
        DrawText("Usage:", xPos, yPos, 14, Color.White);
        yPos += 22;
        DrawText("1. Click input box", xPos, yPos, 11, Color.LightGray);
        yPos += 18;
        DrawText("2. Type model path", xPos, yPos, 11, Color.LightGray);
        yPos += 18;
        DrawText("3. Click Load button", xPos, yPos, 11, Color.LightGray);
        yPos += 18;
        DrawText("4. Wait for loading", xPos, yPos, 11, Color.LightGray);
        
        yPos += 30;
        DrawText("Example:", xPos, yPos, 12, Color.White);
        yPos += 18;
        DrawText("C:\\Models\\bunny.obj", xPos, yPos, 10, Color.Gray);
        
        yPos += 30;
        DrawText("Supported:", xPos, yPos, 12, Color.White);
        yPos += 18;
        DrawText("OBJ, FBX, GLTF, STL", xPos, yPos, 10, Color.Gray);
        yPos += 15;
        DrawText("DAE, 3DS, BLEND", xPos, yPos, 10, Color.Gray);
    }
    
    private void DrawSphereCreationTab(int xPos, int yPos, System.Numerics.Vector2 mousePos)
    {
        DrawText("Create Sphere", xPos, yPos, 14, Color.White);
        yPos += 20;
        
        // 位置输入
        DrawText("Pos:", xPos, yPos, 11, Color.LightGray);
        SphereXInput = DrawSmallInputValue(new Rectangle(xPos + 30, yPos - 2, 45, 16), SphereXInput, 0, mousePos);
        SphereYInput = DrawSmallInputValue(new Rectangle(xPos + 80, yPos - 2, 45, 16), SphereYInput, 1, mousePos);
        SphereZInput = DrawSmallInputValue(new Rectangle(xPos + 130, yPos - 2, 45, 16), SphereZInput, 2, mousePos);
        yPos += 22;
        
        // 半径
        DrawText("Radius:", xPos, yPos, 11, Color.LightGray);
        SphereRadiusInput = DrawSmallInputValue(new Rectangle(xPos + 50, yPos - 2, 60, 16), SphereRadiusInput, 3, mousePos);
        yPos += 25;
        
        // 材质选择
        DrawText("Material:", xPos, yPos, 11, Color.LightGray);
        yPos += 18;
        
        DrawMaterialRadioButtons(xPos, yPos, mousePos);
        yPos += 50;
        
        // 颜色
        DrawText("Color:", xPos, yPos, 11, Color.LightGray);
        ColorRInput = DrawSmallInputValue(new Rectangle(xPos + 40, yPos - 2, 40, 16), ColorRInput, 4, mousePos);
        ColorGInput = DrawSmallInputValue(new Rectangle(xPos + 85, yPos - 2, 40, 16), ColorGInput, 5, mousePos);
        ColorBInput = DrawSmallInputValue(new Rectangle(xPos + 130, yPos - 2, 40, 16), ColorBInput, 6, mousePos);
        yPos += 22;
        
        // 材质参数
        if (SelectedMaterialType == 1)
        {
            DrawText("Fuzz:", xPos, yPos, 11, Color.LightGray);
            FuzzInput = DrawSmallInputValue(new Rectangle(xPos + 40, yPos - 2, 60, 16), FuzzInput, 7, mousePos);
            yPos += 22;
        }
        else if (SelectedMaterialType == 2)
        {
            DrawText("RefIdx:", xPos, yPos, 11, Color.LightGray);
            RefIdxInput = DrawSmallInputValue(new Rectangle(xPos + 50, yPos - 2, 60, 16), RefIdxInput, 8, mousePos);
            yPos += 22;
        }
        
        // 创建按钮
        var createBtnRect = new Rectangle(xPos, yPos, 200, 30);
        bool isCreateHovered = CheckCollisionPointRec(mousePos, createBtnRect);
        
        DrawRectangleRec(createBtnRect, isCreateHovered ? 
            new Color(70, 180, 70, 255) : 
            new Color(50, 150, 50, 255));
        DrawRectangleLinesEx(createBtnRect, 2, Color.White);
        DrawText("Create Sphere", (int)(createBtnRect.X + 50), (int)(createBtnRect.Y + 8), 14, Color.White);
        
        if (isCreateHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            OnCreateSphere?.Invoke();
        }
        
        yPos += 40;
        
        // 重置按钮
        var resetBtnRect = new Rectangle(xPos, yPos, 200, 30);
        bool isResetHovered = CheckCollisionPointRec(mousePos, resetBtnRect);
        
        DrawRectangleRec(resetBtnRect, isResetHovered ? 
            new Color(180, 100, 70, 255) : 
            new Color(150, 80, 50, 255));
        DrawRectangleLinesEx(resetBtnRect, 2, Color.White);
        DrawText("Reset Values", (int)(resetBtnRect.X + 55), (int)(resetBtnRect.Y + 8), 14, Color.White);
        
        if (isResetHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            OnResetSphereInputs?.Invoke();
        }
    }
    
    private void DrawMaterialRadioButtons(int xPos, int yPos, System.Numerics.Vector2 mousePos)
    {
        var mat1Rect = new Rectangle(xPos, yPos, 10, 10);
        var mat2Rect = new Rectangle(xPos, yPos + 16, 10, 10);
        var mat3Rect = new Rectangle(xPos, yPos + 32, 10, 10);
        
        // Lambertian
        DrawCircle((int)(mat1Rect.X + 5), (int)(mat1Rect.Y + 5), 5, Color.Gray);
        if (SelectedMaterialType == 0)
            DrawCircle((int)(mat1Rect.X + 5), (int)(mat1Rect.Y + 5), 3, Color.SkyBlue);
        DrawText("Lambertian", xPos + 15, yPos, 10, Color.LightGray);
        if (CheckCollisionPointRec(mousePos, mat1Rect) && IsMouseButtonPressed(MouseButton.Left))
            SelectedMaterialType = 0;
        
        // Metal
        DrawCircle((int)(mat2Rect.X + 5), (int)(mat2Rect.Y + 5), 5, Color.Gray);
        if (SelectedMaterialType == 1)
            DrawCircle((int)(mat2Rect.X + 5), (int)(mat2Rect.Y + 5), 3, Color.SkyBlue);
        DrawText("Metal", xPos + 15, yPos + 16, 10, Color.LightGray);
        if (CheckCollisionPointRec(mousePos, mat2Rect) && IsMouseButtonPressed(MouseButton.Left))
            SelectedMaterialType = 1;
        
        // Dialectric
        DrawCircle((int)(mat3Rect.X + 5), (int)(mat3Rect.Y + 5), 5, Color.Gray);
        if (SelectedMaterialType == 2)
            DrawCircle((int)(mat3Rect.X + 5), (int)(mat3Rect.Y + 5), 3, Color.SkyBlue);
        DrawText("Dialectric", xPos + 15, yPos + 32, 10, Color.LightGray);
        if (CheckCollisionPointRec(mousePos, mat3Rect) && IsMouseButtonPressed(MouseButton.Left))
            SelectedMaterialType = 2;
    }
    
    private string DrawSmallInputValue(Rectangle rect, string value, int fieldId, System.Numerics.Vector2 mousePos)
    {
        bool isHovered = CheckCollisionPointRec(mousePos, rect);
        bool isActive = (activeInputField == fieldId);
        
        DrawRectangleRec(rect, isActive ? 
            new Color(60, 60, 60, 255) : 
            new Color(40, 40, 40, 255));
        DrawRectangleLinesEx(rect, 1, isActive ? 
            Color.SkyBlue : Color.Gray);
        
        if (isHovered && IsMouseButtonPressed(MouseButton.Left))
        {
            activeInputField = fieldId;
            isInputActive = false;
        }
        
        if (isActive)
        {
            int key = GetCharPressed();
            while (key > 0)
            {
                if (((key >= '0' && key <= '9') || key == '.' || key == '-') && value.Length < 6)
                    value += (char)key;
                key = GetCharPressed();
            }
            
            if (IsKeyPressed(KeyboardKey.Backspace) && value.Length > 0)
                value = value.Substring(0, value.Length - 1);
        }
        
        DrawText(value.Length > 0 ? value : "0", (int)(rect.X + 3), (int)(rect.Y + 3), 10, 
            value.Length > 0 ? Color.White : Color.DarkGray);
        
        if (isActive && ((GetTime() % 1.0) < 0.5))
        {
            int cursorX = (int)(rect.X + 3 + MeasureText(value, 10));
            DrawText("|", cursorX, (int)(rect.Y + 3), 10, Color.White);
        }
        
        return value;
    }

    private int DrawItemList(
        List<string> items,
        ref int offset,
        ref int selectedIndex,
        int xPos,
        int yPos,
        System.Numerics.Vector2 mousePos
    )
    {
        List<string> snapshot;
        lock (listLock)
        {
            snapshot = new List<string>(items);
            offset = Math.Clamp(offset, 0, Math.Max(0, snapshot.Count - maxListVisible));
            if (selectedIndex >= snapshot.Count)
                selectedIndex = snapshot.Count - 1;
        }

        var upRect = new Rectangle(xPos + 170, yPos - 2, 15, 15);
        var downRect = new Rectangle(xPos + 185, yPos - 2, 15, 15);
        bool upHovered = CheckCollisionPointRec(mousePos, upRect);
        bool downHovered = CheckCollisionPointRec(mousePos, downRect);

        DrawRectangleRec(upRect, upHovered ? new Color(70, 130, 180, 255) : new Color(50, 80, 120, 255));
        DrawRectangleRec(downRect, downHovered ? new Color(70, 130, 180, 255) : new Color(50, 80, 120, 255));
        DrawText("^", (int)upRect.X + 5, (int)upRect.Y - 1, 16, Color.White);
        DrawText("v", (int)downRect.X + 5, (int)downRect.Y - 2, 16, Color.White);

        if (upHovered && IsMouseButtonPressed(MouseButton.Left))
            offset = Math.Max(0, offset - maxListVisible);
        if (downHovered && IsMouseButtonPressed(MouseButton.Left))
            offset = Math.Min(Math.Max(0, snapshot.Count - maxListVisible), offset + maxListVisible);

        DrawText($"Total: {snapshot.Count}", xPos, yPos - 2, 11, Color.Gray);
        yPos += 18;

        for (int i = 0; i < maxListVisible; i++)
        {
            int idx = offset + i;
            if (idx >= snapshot.Count)
                break;

            var rect = new Rectangle(xPos, yPos, 200, 18);
            bool hovered = CheckCollisionPointRec(mousePos, rect);
            bool selected = idx == selectedIndex;

            var bg = selected
                ? new Color(70, 130, 180, 255)
                : (hovered ? new Color(60, 60, 60, 255) : new Color(40, 40, 40, 255));

            DrawRectangleRec(rect, bg);
            DrawRectangleLinesEx(rect, 1, Color.Gray);

            string name = snapshot[idx];
            if (name.Length > 26)
                name = name.Substring(0, 23) + "...";

            DrawText(name, xPos + 6, yPos + 3, 10, Color.White);

            if (hovered && IsMouseButtonPressed(MouseButton.Left))
                selectedIndex = idx;

            yPos += 20;
        }

        lock (listLock)
        {
            if (ReferenceEquals(items, modelItems))
            {
                modelListOffset = offset;
                SelectedModelIndex = selectedIndex;
            }
            else if (ReferenceEquals(items, lightItems))
            {
                lightListOffset = offset;
                SelectedLightIndex = selectedIndex;
            }
        }

        return yPos;
    }
    
    /// <summary>
    /// 重置球体输入值
    /// </summary>
    public void ResetSphereInputs()
    {
        SphereXInput = "0";
        SphereYInput = "0";
        SphereZInput = "0";
        SphereRadiusInput = "0.5";
        SelectedMaterialType = 0;
        ColorRInput = "0.7";
        ColorGInput = "0.3";
        ColorBInput = "0.3";
        FuzzInput = "0.0";
        RefIdxInput = "1.5";
        activeInputField = -1;
    }

    public void ResetLightInputs()
    {
        LightXInput = "0";
        LightYInput = "2";
        LightZInput = "-2";
        LightRadiusInput = "0.2";
        LightIntensityInput = "10";
        LightColorRInput = "1.0";
        LightColorGInput = "1.0";
        LightColorBInput = "1.0";
        activeInputField = -1;
    }
    
    /// <summary>
    /// 清空模型路径
    /// </summary>
    public void ClearModelPath()
    {
        ModelPathInput = "";
    }
}
