namespace ChatGPTUsage.Windows;

internal static class WidgetPlacement
{
    internal static (double X, double Y) OnTaskbar(double left, double top, double right, double bottom,
        double workLeft, double workTop, double workRight, double workBottom, double width, double height)
    {
        double x, y;
        if (bottom - workBottom >= height)
        { x = right - width - 200; y = workBottom + (bottom - workBottom - height) / 2; }
        else if (workTop - top >= height)
        { x = right - width - 200; y = top + (workTop - top - height) / 2; }
        else if (workLeft - left >= width)
        { x = left + (workLeft - left - width) / 2; y = bottom - height - 150; }
        else if (right - workRight >= width)
        { x = workRight + (right - workRight - width) / 2; y = bottom - height - 150; }
        else { x = right - width - 12; y = bottom - height - 6; }
        return (Math.Clamp(x, left, Math.Max(left, right - width)), Math.Clamp(y, top, Math.Max(top, bottom - height)));
    }
}
