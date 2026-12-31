namespace BailongPet;

// The pelvis, planted shoe and supporting hand share a fixed plane. A turn
// or gesture uses that same lower body until the character gets up.
internal readonly record struct SeatFrame(Character Id, string Sheet, int Index, int Columns,
    int Width, int Height, int Contact)
{
    internal static SeatFrame For(Character character, Cel frame)
    {
        int col = frame.Column;
        var (sheet, index, columns) = frame switch
        {
            { Reacting: true, Column: >= 16 } => ("Land", col - 16, 2),
            { Side: not Wall.None } => ("Perch", (frame.Side == Wall.Left ? 2 : 0) + (!frame.Reacting && col == 2 ? 1 : 0), 2),
            { Reacting: true } => (col < 8 ? "SitA" : "SitB", col % 8, 4),
            { Column: 3 or 4 } => ("Seat", col - 1, 2),
            { Column: >= 5 } => ("LookSeat", (col - 4) / 2 % 8, 4),
            _ => ("Seat", col == 2 ? 1 : 0, 2)
        };

        // Cell size and the seat scanline in the original atlas. The two corner
        // angles are separate drawings with different hand and hip heights.
        var (w, h, contact) = (character, sheet) switch
        {
            (Character.Lanxi, "Perch") => (516, 678, index < 2 ? 588 : 574),
            (Character.Lanxi, "Seat") => (470, 594, 511),
            (Character.Lanxi, "SitA") => (358, 438, 377),
            (Character.Lanxi, "SitB") => (346, 434, 373),
            (Character.Lanxi, "LookSeat") => (350, 436, 375),
            (Character.Lanxi, "Land") => (512, 596, 531),
            (Character.Liuguang, "Perch") => (560, 596, index < 2 ? 533 : 511),
            (Character.Liuguang, "Seat") => (492, 590, 485),
            (Character.Liuguang, "SitA") => (382, 430, 353),
            (Character.Liuguang, "SitB") => (362, 434, 357),
            (Character.Liuguang, "LookSeat") => (358, 436, 358),
            (Character.Liuguang, "Land") => (516, 594, 532),
            (Character.Douya, "Perch") => (514, 554, index < 2 ? 506 : 519),
            (Character.Douya, "Seat") => (404, 610, 458),
            (Character.Douya, "SitA") => (344, 434, 326),
            (Character.Douya, "SitB") => (300, 444, 337),
            (Character.Douya, "LookSeat") => (298, 434, 342),
            (Character.Douya, "Land") => (460, 608, 515),
            _ => throw new ArgumentOutOfRangeException(nameof(character))
        };
        return new(character, sheet, index, columns, w, h, contact);
    }

    // Choose the same leg posture through a blink, glance or hand gesture.
    internal bool FeetForward(int line, int depth) =>
        Sheet is not ("Perch" or "Land") && Id switch
        {
            Character.Liuguang => depth < line * .14f,
            Character.Douya => depth < line * .19f,
            _ => false
        };

    internal RectangleF Bounds(Size size, Wall side, int depth)
    {
        float natural = size.Height * (Sheet == "Perch" ? .80f : .81f);
        // With a shallow taskbar allow a modest uniform reduction to keep the
        // toes visible. Beyond that, the screen clips only the hanging part.
        // The five source pixels below the soles include two antialiased rows.
        float fit = depth * (float)Height / (Height - Contact - 3);
        float height = FeetForward(size.Height, depth) ? natural : Math.Clamp(fit, size.Height * .75f, natural);
        float scale = Math.Min(height / Height, (float)size.Width / Width);
        float width = Width * scale;
        float x = side switch { Wall.Left => 0, Wall.Right => size.Width - width, _ => (size.Width - width) / 2 };
        return new RectangleF(x, size.Height - Contact * scale, width, Height * scale);
    }
}
