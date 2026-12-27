using Godot;

namespace Workshop;

// Layout coordinates stay centred on the original drawing and camera pivot.
// Godot scales uniformly and expands one axis to fill the window.
internal readonly record struct WorkspaceLayout(Vector2 Size, float DockWidth=460)
{
    public static readonly Vector2 Reference = new(1440,900);
    public Vector2 Offset => (Size-Reference)*.5f;
    public Vector2 TopLeft => -Offset;
    public Vector2 TopRight => new(Offset.X,-Offset.Y);
    public Vector2 BottomLeft => -TopRight;
    public Vector2 BottomRight => Offset;
    public Rect2 Bounds => new(TopLeft,Size);
    public const int MinDock=456;
    public static float ClampDock(Vector2 size,float width) =>
        Mathf.Clamp(width,MinDock,Mathf.Min(760,size.X-890));
    public float WorkWidth => Size.X-DockWidth;
    public Rect2 Dock => new(TopLeft+new Vector2(WorkWidth,48),new Vector2(DockWidth,Size.Y-48));
    public Rect2 Canvas => new(TopLeft+new Vector2(14,54),new Vector2(WorkWidth-28,Size.Y-66));
    public Rect2 BoardArea => Canvas.GrowIndividual(0,-45,0,-48);
    public Rect2 Paper(bool inspector) => Canvas.GrowIndividual(0,-49,0,inspector?-220:0);
}
