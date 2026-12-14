using System.Numerics;
using Silk.NET.OpenGL;

namespace Atlas.Engine.Graphics;

public class ShaderProgram : IDisposable
{
    private readonly GL _gl;
    private readonly FileSystemWatcher _watcher;
    
    private uint _programId;
    private volatile bool _reloadRequested;

    private readonly string _vertexPath;
    private readonly string _fragmentPath;
    private readonly Dictionary<string, int> _uniformLocations = [];
    
    public string? LastError { get; private set; }

    public ShaderProgram(GL gl, string vertexPath, string fragmentPath)
    {
        _gl = gl;
        _vertexPath = vertexPath;
        _fragmentPath = fragmentPath;

        if (!TryCompileAndLink(out var error))
            throw new InvalidOperationException(error);
        
        var dir = Path.GetDirectoryName(_fragmentPath)!;
        _watcher = new FileSystemWatcher(dir)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            EnableRaisingEvents = true
        };

        _watcher.Changed += OnFileEvent;
        _watcher.Created += OnFileEvent;
        _watcher.Renamed += OnFileEvent;
    }

    public void Use()
    {
        if (_reloadRequested)
        {
            _reloadRequested = false;
            TryCompileAndLink(out _);
        }
        
        _gl.UseProgram(_programId);
    }

    public void SetUniform(string name, int value) => _gl.Uniform1(GetLocation(name), value);
    public void SetUniform(string name, float value) => _gl.Uniform1(GetLocation(name), value);
    public void SetUniform(string name, Vector2 value) => _gl.Uniform2(GetLocation(name), value.X, value.Y);
    public void SetUniform(string name, Vector3 value) => _gl.Uniform3(GetLocation(name), value.X, value.Y, value.Z);
    
    // -

    private int GetLocation(string name)
    {
        if (_uniformLocations.TryGetValue(name, out var location)) 
            return location;
        
        location = _gl.GetUniformLocation(_programId, name);
        _uniformLocations[name] = location;
        
        return location;
    }
    
    private bool TryCompileAndLink(out string? error)
    {
        error = null;

        try
        {
            var vertexSource = File.ReadAllText(_vertexPath);
            var fragmentSource = File.ReadAllText(_fragmentPath);
            
            var vertexShader = CompileShader(ShaderType.VertexShader, vertexSource);
            var fragmentShader = CompileShader(ShaderType.FragmentShader, fragmentSource);
            
            var newProgram = _gl.CreateProgram();
            _gl.AttachShader(newProgram, vertexShader);
            _gl.AttachShader(newProgram, fragmentShader);
            _gl.LinkProgram(newProgram);

            _gl.GetProgram(newProgram, GLEnum.LinkStatus, out var status);
            if (status == 0)
            {
                var log = _gl.GetProgramInfoLog(newProgram);
                _gl.DeleteProgram(newProgram);
                _gl.DeleteShader(vertexShader);
                _gl.DeleteShader(fragmentShader);
                throw new Exception($"Link error:\n{log}");
            }

            _gl.DetachShader(newProgram, vertexShader);
            _gl.DetachShader(newProgram, fragmentShader);
            _gl.DeleteShader(vertexShader);
            _gl.DeleteShader(fragmentShader);

            if (_programId != 0) _gl.DeleteProgram(_programId);
            _programId = newProgram;
            _uniformLocations.Clear();
            LastError = null;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            LastError = ex.Message;
            return false;
        }
    }
    
    private uint CompileShader(ShaderType type, string source)
    {
        var shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);

        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out var status);
        if (status == 0)
        {
            var log = _gl.GetShaderInfoLog(shader);
            _gl.DeleteShader(shader);
            throw new InvalidOperationException($"{type} compile failed:\n{log}");
        }

        return shader;
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e)
    {
        if (e.FullPath.Equals(_vertexPath, StringComparison.OrdinalIgnoreCase) ||
            e.FullPath.Equals(_fragmentPath, StringComparison.OrdinalIgnoreCase))
        {
            _reloadRequested = true;
        }
    }
    
    public void Dispose()
    {
        _watcher.Dispose();
        if (_programId != 0) _gl.DeleteProgram(_programId);
    }
}