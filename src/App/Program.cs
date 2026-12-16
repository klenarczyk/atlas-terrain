using Atlas.App;
using Atlas.Core.Configuration;
using Atlas.Engine.Platform;

try
{
    var paths = new AppPaths();
    // var config = ConfigStore.LoadOrDefault(paths.Config("default.json")); // Load config from file
    var config = new AtlasConfig();
    
    using var app = new Application(paths, config);
    app.Run();
}
catch (Exception ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.Error.WriteLine($"[FATAL] {ex.Message}");
    Console.Error.WriteLine(ex.StackTrace);
    Console.ResetColor();
    
    Environment.ExitCode = 1;
}