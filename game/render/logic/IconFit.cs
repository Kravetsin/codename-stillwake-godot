namespace Stillwake.Game.Render;

/// <summary>A picture fitted into a box whole, its proportions kept and centred: a blueprint's wide thumbnail, a tool's long held picture.</summary>
public static class IconFit
{
    /// <summary>Where a <paramref name="wide"/> by <paramref name="tall"/> picture goes in the box at <paramref name="x"/>, <paramref name="y"/> sized <paramref name="boxWide"/> by <paramref name="boxTall"/>.</summary>
    public static (float X, float Y, float Wide, float Tall) Into(float wide, float tall, float x, float y, float boxWide, float boxTall)
    {
        if (wide <= 0 || tall <= 0) return (x, y, boxWide, boxTall);
        float scale = System.Math.Min(boxWide / wide, boxTall / tall);
        float w = wide * scale, h = tall * scale;
        return (x + (boxWide - w) / 2, y + (boxTall - h) / 2, w, h);
    }
}
