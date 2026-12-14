using System.Numerics;
using Atlas.Core;
using Silk.NET.Input;

namespace Atlas.Engine.Input;

public class MovementController
{
    private readonly Camera _camera;
    private readonly IInputContext _input;
    
    private bool _firstMouse = true;
    private Vector2 _lastMousePos;

    public bool IsCaptured { get; private set; }

    public MovementController(Camera camera, IInputContext input)
    {
        _camera = camera;
        _input = input;

        foreach (var mouse in _input.Mice)
        {
            mouse.MouseDown += (_, btn) =>
            {
                if (btn != MouseButton.Right) return;
                IsCaptured = true;
                _firstMouse = true;
                mouse.Cursor.CursorMode = CursorMode.Raw;
            };

            mouse.MouseUp += (_, btn) =>
            {
                if (btn != MouseButton.Right) return;
                IsCaptured = false;
                mouse.Cursor.CursorMode = CursorMode.Normal;
            };

            mouse.MouseMove += (_, pos) =>
            {
                if (!IsCaptured) return;
                if (_firstMouse)
                {
                    _lastMousePos = pos;
                    _firstMouse = false;
                    return;
                }

                _camera.Rotate(pos.X - _lastMousePos.X, pos.Y - _lastMousePos.Y);
                _lastMousePos = pos;
            };
        }
    }

    public void Update(float deltaTime, Action onEscape)
    {
        if (_input.Keyboards.Count == 0) return;
        var kb = _input.Keyboards[0];

        if (kb.IsKeyPressed(Key.Escape))
        {
            onEscape();
            return;
        }

        if (!IsCaptured) return;

        var move = Vector3.Zero;
        if (kb.IsKeyPressed(Key.W)) move.Z += 1f;
        if (kb.IsKeyPressed(Key.S)) move.Z -= 1f;
        if (kb.IsKeyPressed(Key.D)) move.X += 1f;
        if (kb.IsKeyPressed(Key.A)) move.X -= 1f;
        if (kb.IsKeyPressed(Key.E) || kb.IsKeyPressed(Key.Space)) move.Y += 1f;
        if (kb.IsKeyPressed(Key.Q) || kb.IsKeyPressed(Key.ControlLeft)) move.Y -= 1f;

        _camera.Move(move, deltaTime, kb.IsKeyPressed(Key.ShiftLeft));
    }
}