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

    private void OnLoad()
    {
        _gl = _window.CreateOpenGL();
        _input = _window.CreateInput();
        _imgui = new ImGuiController(_gl, _window, _input);
        _movementController = new MovementController(_camera, _input);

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
        ImGui.Text($"Pos (X, Y, Z): {_camera.Position.X:F1}, {_camera.Position.Y:F1}, {_camera.Position.Z:F1}");
        ImGui.Text($"Yaw: {_camera.Yaw:F1}° | Pitch: {_camera.Pitch:F1}°");
        ImGui.Separator();

        if (ImGui.Button("Reset Position"))
        {
            _camera.Position = new Vector3(0f, 90f, -25f);
            _camera.Yaw = 90f;
            _camera.Pitch = -12f;
            _camera.Rotate(0f, 0f);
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