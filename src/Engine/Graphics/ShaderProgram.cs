using System.Numerics;
using Silk.NET.OpenGL;

namespace Atlas.Engine.Graphics;

public class ShaderProgram : IDisposable
{
    private readonly GL _gl;
    private readonly uint _programId;
    
    private readonly Dictionary<string, int> _uniformLocations = [];

    public ShaderProgram(GL gl, string vertPath, string fragPath)
    {
        _gl = gl;

        var vertexShader = CompileShader(ShaderType.VertexShader, File.ReadAllText(vertPath));
        var fragmentShader = CompileShader(ShaderType.FragmentShader, File.ReadAllText(fragPath));

        _programId = _gl.CreateProgram();
        _gl.AttachShader(_programId, vertexShader);
        _gl.AttachShader(_programId, fragmentShader);
        _gl.LinkProgram(_programId);

        _gl.GetProgram(_programId, GLEnum.LinkStatus, out var status);
        if (status == 0)
        {
            var log = _gl.GetProgramInfoLog(_programId);
            throw new InvalidOperationException($"Shader link failed:\n{log}");
        }

        _gl.DetachShader(_programId, vertexShader);
        _gl.DetachShader(_programId, fragmentShader);
        _gl.DeleteShader(vertexShader);
        _gl.DeleteShader(fragmentShader);
    }

    public void Use() => _gl.UseProgram(_programId);

    // -
    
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

    private int GetLocation(string name)
    {
        if (_uniformLocations.TryGetValue(name, out var location)) 
            return location;
        
        location = _gl.GetUniformLocation(_programId, name);
        _uniformLocations[name] = location;
        
        return location;
    }

    public void SetUniform(string name, float value) => _gl.Uniform1(GetLocation(name), value);
    public void SetUniform(string name, Vector2 value) => _gl.Uniform2(GetLocation(name), value.X, value.Y);
    public void SetUniform(string name, Vector3 value) => _gl.Uniform3(GetLocation(name), value.X, value.Y, value.Z);

    public void Dispose() => _gl.DeleteProgram(_programId);
}