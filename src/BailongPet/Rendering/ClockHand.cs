namespace BailongPet;

internal static class ClockHand
{
    // GDI+ can reject round-capped arcs whose endpoints quantize to the same
    // device pixel. Make the first fraction of a rotation an explicit dot.
    internal static void Draw(Graphics g, Pen pen, RectangleF circle, float start, float degrees)
    {
        if (degrees<=0) return;
        float r=circle.Width/2;
        float x=circle.X+r,y=circle.Y+r;
        if (degrees*r*MathF.PI/180<1.5f)
        {
            float angle=start*MathF.PI/180;
            using var brush=new SolidBrush(pen.Color);
            g.FillEllipse(brush,x+r*MathF.Cos(angle)-pen.Width/2,y+r*MathF.Sin(angle)-pen.Width/2,pen.Width,pen.Width);
            return;
        }
        if ((360-degrees)*r*MathF.PI/180<.25f)
        {
            g.DrawEllipse(pen,circle);
            return;
        }
        g.DrawArc(pen,circle,start,degrees);
    }
}
