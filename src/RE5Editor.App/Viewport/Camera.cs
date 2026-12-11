using OpenTK.Mathematics;

namespace RE5Editor.App.Viewport;

/// <summary>
/// Fly/orbit camera. World is Y-up (RE5 data: stage floors near y=0..50, rooftops ~350; verified on s400).
/// Units are game units (consistent with centimetres; not formally verified).
/// </summary>
internal sealed class Camera
{
    public Vector3 Position = new(0, 1500, 3000);
    public float Yaw;            // radians, 0 looks toward -Z
    public float Pitch = -0.4f;  // radians
    public float FieldOfView = MathHelper.DegreesToRadians(60);
    public bool Orthographic;
    public float OrthoHeight = 3000;
    public float Speed = 800;    // units per second
    public float Near = 5, Far = 200000;

    public Vector3 Forward => new(MathF.Sin(Yaw) * MathF.Cos(Pitch), MathF.Sin(Pitch), -MathF.Cos(Yaw) * MathF.Cos(Pitch));
    public Vector3 Right => Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitY));
    public Vector3 Up => Vector3.Cross(Right, Forward);

    public Matrix4 View => Matrix4.LookAt(Position, Position + Forward, Vector3.UnitY);

    public Matrix4 Projection(float aspect)
    {
        if (!Orthographic) return Matrix4.CreatePerspectiveFieldOfView(FieldOfView, Math.Max(aspect, 0.01f), Near, Far);
        float h = OrthoHeight, w = h * aspect;
        return Matrix4.CreateOrthographic(w, h, -Far, Far);
    }

    public void LookAt(Vector3 target, float distance)
    {
        Position = target - Forward * distance;
        OrthoHeight = Math.Max(distance, 100);
    }

    public void Orbit(Vector3 pivot, float dYaw, float dPitch)
    {
        float dist = (Position - pivot).Length;
        Yaw += dYaw;
        Pitch = Math.Clamp(Pitch + dPitch, -1.55f, 1.55f);
        Position = pivot - Forward * dist;
    }

    public void Look(float dYaw, float dPitch)
    {
        Yaw += dYaw;
        Pitch = Math.Clamp(Pitch + dPitch, -1.55f, 1.55f);
    }

    /// <summary>World-space ray through a viewport pixel.</summary>
    public (Vector3 Origin, Vector3 Direction) Ray(float px, float py, int width, int height)
    {
        float x = 2f * px / Math.Max(width, 1) - 1f;
        float y = 1f - 2f * py / Math.Max(height, 1);
        var inv = Matrix4.Invert(View * Projection(width / (float)Math.Max(height, 1)));
        var near = Unproject(new Vector4(x, y, -1, 1), inv);
        var far = Unproject(new Vector4(x, y, 1, 1), inv);
        return (near, Vector3.Normalize(far - near));
    }

    private static Vector3 Unproject(Vector4 ndc, Matrix4 inv)
    {
        var v = ndc * inv;
        return v.Xyz / v.W;
    }

    /// <summary>Projects a world point to viewport pixels; returns false if behind the camera.</summary>
    public bool Project(Vector3 world, int width, int height, out Vector2 pixel)
    {
        var clip = new Vector4(world, 1) * View * Projection(width / (float)Math.Max(height, 1));
        pixel = default;
        if (clip.W <= 0) return false;
        var ndc = clip.Xyz / clip.W;
        pixel = new Vector2((ndc.X + 1) * 0.5f * width, (1 - ndc.Y) * 0.5f * height);
        return true;
    }

    /// <summary>World size that maps to roughly a constant fraction of the screen at <paramref name="at"/>.</summary>
    public float ScreenScale(Vector3 at) =>
        Orthographic ? OrthoHeight * 0.12f : Math.Max((at - Position).Length, 1f) * 0.12f;
}
