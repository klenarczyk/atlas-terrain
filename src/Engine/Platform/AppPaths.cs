using System.Reflection;

namespace Atlas.Engine.Platform;

public sealed class AppPaths
{
    public string RootDir { get; }
    public string ShaderDir { get; }
    public string AssetDir { get; }
    public string ConfigDir { get; }
    public string ScreenshotDir { get; }

    public AppPaths()
    {
        var entryAssembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        
        RootDir = AppContext.BaseDirectory;
        AssetDir = Path.Combine(RootDir, "Assets");
        
        var sourceShaderDir = entryAssembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "SourceShaderDir")?.Value;
        
        ShaderDir = !string.IsNullOrEmpty(sourceShaderDir) && Directory.Exists(sourceShaderDir)
            ? Path.GetFullPath(sourceShaderDir)
            : Path.Combine(RootDir, "Shaders");
        
        var userBase = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AtlasRenderer"
        );

        ConfigDir = Path.Combine(userBase, "Config");
        ScreenshotDir = Path.Combine(userBase, "Screenshots");

        Directory.CreateDirectory(ConfigDir);
        Directory.CreateDirectory(ScreenshotDir);
    }

    public string Shader(string relativePath) => Path.Combine(ShaderDir, relativePath);
    public string Asset(string relativePath) => Path.Combine(AssetDir, relativePath);
    public string Config(string fileName) => Path.Combine(ConfigDir, fileName);
    public string Screenshot(string fileName) => Path.Combine(ScreenshotDir, fileName);
}