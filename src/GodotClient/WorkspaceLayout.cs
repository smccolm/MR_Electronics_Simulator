using Godot;

namespace Workshop;

// Layout coordinates stay centred on the original drawing and camera pivot.
// Godot scales uniformly and expands one axis to fill the window.
internal readonly record struct WorkspaceLayout(Vector2 Size)
{
    public static readonly Vector2 Reference = new(1440,900);
    public Vector2 Offset => (Size-Reference)*.5f;
    public Vector2 TopLeft => -Offset;
    public Vector2 TopRight => new(Offset.X,-Offset.Y);
    public Vector2 BottomLeft => -TopRight;
    public Vector2 BottomRight => Offset;
    public Rect2 Bounds => new(TopLeft,Size);
    public Rect2 Canvas => new(new Vector2(24,149)+TopLeft,new Vector2(948,505)+Offset*2);
    public Rect2 BoardArea => new(new Vector2(24,175)+TopLeft,new Vector2(948,450)+Offset*2);
}
