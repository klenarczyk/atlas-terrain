namespace Atlas.Engine.Platform;

public sealed class AppPaths
{
    public string RootDir { get; }
    public string ShadersDir { get; }
    public string AssetsDir { get; }
    public string ConfigDir { get; }
    public string ScreenshotDir { get; }

    public AppPaths()
    {
        RootDir = AppContext.BaseDirectory;
        ShadersDir = Path.Combine(RootDir, "Shaders");
        AssetsDir = Path.Combine(RootDir, "Assets");
        
        var userBase = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AtlasRenderer"
        );

        ConfigDir = Path.Combine(userBase, "Config");
        ScreenshotDir = Path.Combine(userBase, "Screenshots");

        Directory.CreateDirectory(ConfigDir);
        Directory.CreateDirectory(ScreenshotDir);
    }

    public string Shader(string relativePath) => Path.Combine(ShadersDir, relativePath);
    public string Asset(string relativePath) => Path.Combine(AssetsDir, relativePath);
    public string Config(string fileName) => Path.Combine(ConfigDir, fileName);
    public string Screenshot(string fileName) => Path.Combine(ScreenshotDir, fileName);
}