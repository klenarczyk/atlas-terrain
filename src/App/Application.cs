using System.Numerics;
using Atlas.Core;
using Atlas.Core.Configuration;
using Atlas.Engine.Graphics;
using Atlas.Engine.Input;
using Atlas.Engine.Platform;
using ImGuiNET;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.OpenGL.Extensions.ImGui;
using Silk.NET.Windowing;

namespace Atlas.App;

public class Application : IDisposable
{
    private readonly AppPaths _paths;
    private readonly AtlasConfig _config;
    
    private readonly IWindow _window;
    private readonly Camera _camera;
    
    private GL _gl = null!;
    private ShaderProgram _worldShader = null!;
    private FullScreenQuad _quad = null!;
    
    private IInputContext _input = null!;
    private ImGuiController _imgui = null!;
    private MovementController _movementController = null!;

    public Application(AppPaths paths, AtlasConfig config)
    {
        _paths = paths;
        _config = config;
        _camera = new Camera(_config.Camera);

        var options = WindowOptions.Default with
        {
            Size = new Vector2D<int>(1600, 900),
            Title = "Atlas",
            VSync = true,
            API = new GraphicsAPI(
                ContextAPI.OpenGL,
                ContextProfile.Core,
                ContextFlags.ForwardCompatible,
                new APIVersion(3, 3)
            )
        };

        _window = Window.Create(options);
        _window.Load += OnLoad;
        _window.Update += OnUpdate;
        _window.Render += OnRender;
        _window.Closing += OnClosing;
    }

    public void Run() => _window.Run();

    private unsafe void OnLoad()
    {
        _gl = _window.CreateOpenGL();
        _input = _window.CreateInput();
        _imgui = new ImGuiController(_gl, _window, _input);
        _movementController = new MovementController(_camera, _input);

        ImGui.GetIO().NativePtr->IniFilename = null;
        
        _worldShader = new ShaderProgram(
            _gl,
            _paths.Shader("fullscreen.vert"),
            _paths.Shader("mountains.frag")
        );

        _quad = new FullScreenQuad(_gl);
    }

    private void OnUpdate(double delta)
    {
        var dt = (float)delta;
        _imgui.Update(dt);
        _movementController.Update(dt, _window.Close);
    }

    private void OnRender(double delta)
    {
        _gl.Viewport(_window.Size);
        _gl.Clear(ClearBufferMask.ColorBufferBit);

        _worldShader.Use();
        _worldShader.SetUniform("uResolution", new Vector2(_window.Size.X, _window.Size.Y));
        _worldShader.SetUniform("uRenderDist", _config.Camera.MaxRenderDistance);
        _worldShader.SetUniform("uFov", _camera.Fov);
        
        _worldShader.SetUniform("uCamPos", _camera.Position);
        _worldShader.SetUniform("uCamForward", _camera.Forward);
        _worldShader.SetUniform("uCamRight", _camera.Right);
        _worldShader.SetUniform("uCamUp", _camera.Up);
        
        _worldShader.SetUniform("uSeed", _config.Terrain.Seed);
        _worldShader.SetUniform("uOctaves", _config.Terrain.FbmOctaves);
        _worldShader.SetUniform("uTerrainScale", _config.Terrain.Scale);
        _worldShader.SetUniform("uMaxHeight", _config.Terrain.MaxHeight);

        _worldShader.SetUniform("uSunDir", _config.Atmosphere.SunDirection);
        _worldShader.SetUniform("uFogDensity", _config.Atmosphere.FogDensity);
        
        _quad.Draw();
        RenderDebugUi(delta);
        _imgui.Render();
    }

    private void RenderDebugUi(double delta)
{
    ImGui.Begin("Debug");
    ImGui.Text($"FPS: {1.0 / delta:F0}");
    ImGui.Text($"Pos: {_camera.Position.X:F1}, {_camera.Position.Y:F1}, {_camera.Position.Z:F1}");
    ImGui.Text($"Yaw: {_camera.Yaw:F1}° | Pitch: {_camera.Pitch:F1}°");

    if (ImGui.Button("Reset"))
    {
        _config.Terrain = new TerrainSettings();
        _config.Atmosphere = new AtmosphereSettings();
    }

    ImGui.Separator();

    // Camera
    if (ImGui.CollapsingHeader("Camera", ImGuiTreeNodeFlags.DefaultOpen))
    {
        var renderDist = _config.Camera.MaxRenderDistance;
        if (ImGui.SliderFloat("Render Distance", ref renderDist, 1000.0f, 50000.0f, "%.0f"))
            _config.Camera.MaxRenderDistance = renderDist;

        var moveSpeed = _config.Camera.MoveSpeed;
        if (ImGui.SliderFloat("Speed", ref moveSpeed, 5.0f, 200.0f, "%.1f"))
            _config.Camera.MoveSpeed = moveSpeed;

        var boost = _config.Camera.BoostMultiplier;
        if (ImGui.SliderFloat("Boost Multiplier", ref boost, 1.0f, 10.0f, "%.1f"))
            _config.Camera.BoostMultiplier = boost;

        var sensitivity = _config.Camera.LookSensitivity;
        if (ImGui.SliderFloat("Sensitivity", ref sensitivity, 0.01f, 0.5f, "%.2f"))
            _config.Camera.LookSensitivity = sensitivity;
    }

    // Terrain
    if (ImGui.CollapsingHeader("Terrain", ImGuiTreeNodeFlags.DefaultOpen))
    {
        var seed = _config.Terrain.Seed;
        if (ImGui.InputInt("Seed", ref seed))
            _config.Terrain.Seed = seed;

        var octaves = _config.Terrain.FbmOctaves;
        if (ImGui.SliderInt("FBM Octaves", ref octaves, 1, 20))
            _config.Terrain.FbmOctaves = octaves;

        var scale = _config.Terrain.Scale;
        if (ImGui.SliderFloat("Scale", ref scale, 0.0001f, 0.01f, "%.5f", ImGuiSliderFlags.Logarithmic))
            _config.Terrain.Scale = scale;

        var maxHeight = _config.Terrain.MaxHeight;
        if (ImGui.SliderFloat("Max Height", ref maxHeight, 50.0f, 1500.0f, "%.1f"))
            _config.Terrain.MaxHeight = maxHeight;
    }

    // Atmosphere
    if (ImGui.CollapsingHeader("Atmosphere", ImGuiTreeNodeFlags.DefaultOpen))
    {
        var azimuth = _config.Atmosphere.SunAzimuth;
        if (ImGui.SliderFloat("Sun Azimuth", ref azimuth, 0.0f, 360.0f, "%.1f°"))
            _config.Atmosphere.SunAzimuth = azimuth;

        var elevation = _config.Atmosphere.SunElevation;
        if (ImGui.SliderFloat("Sun Elevation", ref elevation, -10.0f, 90.0f, "%.1f°"))
            _config.Atmosphere.SunElevation = elevation;

        var fogDensity = _config.Atmosphere.FogDensity;
        if (ImGui.SliderFloat("Fog Density", ref fogDensity, 0.0f, 0.005f, "%.6f", ImGuiSliderFlags.Logarithmic))
            _config.Atmosphere.FogDensity = fogDensity;
    }

    ImGui.End();
}

    private void OnClosing()
    {
        _quad.Dispose();
        _worldShader.Dispose();
        _imgui.Dispose();
        _input.Dispose();
        _gl.Dispose();
    }

    public void Dispose() => _window.Dispose();
}