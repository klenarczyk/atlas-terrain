using Silk.NET.OpenGL;

namespace Atlas.Engine.Graphics;

public class FullScreenQuad(GL gl) : IDisposable
{
    private readonly uint _vao = gl.GenVertexArray();

    public void Draw()
    {
        gl.BindVertexArray(_vao);
        gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
    }

    public void Dispose() => gl.DeleteVertexArray(_vao);
}