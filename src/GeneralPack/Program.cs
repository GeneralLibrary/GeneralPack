using Avalonia;

namespace GeneralPack;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // 诊断兜底：WinExe 未处理异常默认静默死进程（无控制台输出），落盘到 exe 旁的 crash.log
        System.AppDomain.CurrentDomain.UnhandledException += (_, e) => WriteCrashLog(e.ExceptionObject.ToString());
        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            WriteCrashLog(ex.ToString());
            throw;
        }
    }

    private static void WriteCrashLog(string content)
    {
        try
        {
            System.IO.File.WriteAllText("crash.log", content);
        }
        catch
        {
            // 目录只读等场景放弃落盘，不掩盖原始异常
        }
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .LogToTrace();
}
