using Godot;

namespace LongerMapSpire;

public partial class MapPaper : Control
{
    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }

    public override void _Draw()
    {
        var texture = GetParent<TextureRect>().Texture;
        if (texture == null)
            return;
        var width = Math.Min(Size.X, texture.GetWidth() * 1080f / texture.GetHeight());
        var count = Math.Max(1, 2 * Mathf.RoundToInt((Size.Y / 1080 - 1) / 2) + 1);
        var height = Size.Y / count;
        for (int index = 0; index < count; index++)
        {
            var flipped = index % 2 != 0;
            DrawSetTransform(new Vector2((Size.X - width) / 2, (index + (flipped ? 1 : 0)) * height),
                0, new Vector2(1, flipped ? -1 : 1));
            DrawTextureRect(texture, new Rect2(Vector2.Zero, new Vector2(width, height)), false);
        }
    }
}
