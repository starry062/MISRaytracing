namespace 光线追踪.util;

/// <summary>
/// 状态消息管理器
/// 集中管理应用程序的状态消息，提供线程安全的访问
/// </summary>
public class StatusManager
{
    private string currentMessage = "Ready";
    private readonly object lockObject = new object();
    
    /// <summary>
    /// 获取当前状态消息
    /// </summary>
    public string CurrentMessage
    {
        get
        {
            lock (lockObject)
            {
                return currentMessage;
            }
        }
    }
    
    /// <summary>
    /// 设置状态消息
    /// </summary>
    /// <param name="message">要显示的消息</param>
    /// <param name="logToConsole">是否同时输出到控制台</param>
    public void SetMessage(string message, bool logToConsole = false)
    {
        lock (lockObject)
        {
            currentMessage = message;
        }
        
        if (logToConsole)
        {
            Console.WriteLine($"[状态] {message}");
        }
    }
    
    /// <summary>
    /// 设置成功消息
    /// </summary>
    public void SetSuccess(string message)
    {
        SetMessage($"✓ {message}", logToConsole: true);
    }
    
    /// <summary>
    /// 设置错误消息
    /// </summary>
    public void SetError(string message)
    {
        SetMessage($"✗ {message}", logToConsole: true);
    }
    
    /// <summary>
    /// 设置警告消息
    /// </summary>
    public void SetWarning(string message)
    {
        SetMessage($"⚠ {message}", logToConsole: true);
    }
    
    /// <summary>
    /// 设置加载中消息
    /// </summary>
    public void SetLoading(string message)
    {
        SetMessage($"⏳ {message}...", logToConsole: true);
    }
    
    /// <summary>
    /// 重置为默认状态
    /// </summary>
    public void Reset()
    {
        SetMessage("Ready");
    }
    
    /// <summary>
    /// 清空消息
    /// </summary>
    public void Clear()
    {
        SetMessage("");
    }
}
