using System.Drawing.Drawing2D;

namespace BailongPet;

// A left-facing whale in 576 × 624 design units. The two seated drawings are
// already directional, so only the whale's geometry changes handedness.
internal static class WhaleMount
{
    internal static void Draw(Graphics g, Size size, Bitmap rider, bool left, int phase, float? contact)
    {
        var state = g.Save();
        float scale = Math.Min(size.Width / 576f, size.Height / 624f);
        g.TranslateTransform((size.Width - 576 * scale) / 2, (size.Height - 624 * scale) / 2);
        g.ScaleTransform(scale, scale);
        g.CompositingMode = CompositingMode.SourceOver;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.InterpolationMode = InterpolationMode.Bilinear;

        float t = phase * (MathF.Tau / 12);
        using var whale = new Whale(g);
        var direction = g.Save();
        if (!left)
        {
            g.TranslateTransform(576, 0);
            g.ScaleTransform(-1, 1);
        }
        whale.Wake(t);
        whale.Body(t);
        whale.Face(phase);
        whale.Fin(t);
        whale.Spray(t);
        g.Restore(direction);

        float ratio = Math.Min(342f / rider.Width, 378f / rider.Height);
        float w = rider.Width * ratio, h = rider.Height * ratio;
        // In the full-height illustration the palm reaches much farther
        // behind the waist. Set it on the slope of the whale's back.
        float center = contact.HasValue ? 210 : 241;
        g.TranslateTransform(left ? center : 576 - center, contact.HasValue ? 370 : 364);
        if (contact.HasValue) g.RotateTransform(left ? 4.8f : -2.4f);
        var target = new RectangleF(-w / 2, -(contact ?? .94f) * h, w, h);
        g.DrawImage(rider, target, new RectangleF(0, 0, rider.Width, rider.Height), GraphicsUnit.Pixel);
        g.Restore(state);
    }

    private sealed class Whale(Graphics g) : IDisposable
    {
        private const int Ink = 0x1c214c, Deep = 0x2547af, Blue = 0x3b7eff;
        private const int Ice = 0xc9f7ff, Pearl = 0xfffdff;
        private readonly Pen nib = new(Color.Black)
        {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
        };
        private readonly SolidBrush paint = new(Color.White);
        private readonly GraphicsPath path = new();
        private PointF at;

        public void Dispose()
        {
            path.Dispose();
            paint.Dispose();
            nib.Dispose();
        }

        private static Color Rgb(int rgb) => Color.FromArgb(rgb | unchecked((int)0xff000000));

        private void Move(float x, float y) => at = new PointF(x, y);

        private void Arc(float x1, float y1, float x2, float y2, float x, float y)
        {
            path.AddBezier(at.X, at.Y, x1, y1, x2, y2, x, y);
            at = new PointF(x, y);
        }

        private void Stroke(float width, int rgb = Ink)
        {
            nib.Color = Rgb(rgb);
            nib.Width = width;
            g.DrawPath(nib, path);
            path.Reset();
        }

        private void Fill(int rgb, float width = 0, int line = Ink)
        {
            paint.Color = Rgb(rgb);
            path.CloseFigure();
            g.FillPath(paint, path);
            if (width > 0) Stroke(width, line);
            else path.Reset();
        }

        private void Glaze(int top, int bottom, float y1, float y2, float width)
        {
            using var gradient = new LinearGradientBrush(new PointF(0, y1), new PointF(0, y2), Rgb(top), Rgb(bottom));
            g.FillPath(gradient, path);
            Stroke(width);
        }

        private void Oval(float x, float y, float rx, float ry, int color, float width = 0)
        {
            path.AddEllipse(x - rx, y - ry, rx * 2, ry * 2);
            Fill(color, width);
        }

        internal void Body(float t)
        {
            // The wave reaches the tail stock first and then the tips of the
            // flukes. The back stays level beneath the rider's two sit bones.
            float baseY = 21 * MathF.Sin(t);
            float bend = 37 * MathF.Sin(t - .52f);
            float tip = 49 * MathF.Sin(t - .79f);
            float reach = 10 * MathF.Cos(t - .94f);
            Move(18, 471);
            Arc(18, 382, 109, 344, 198, 346);
            Arc(260, 344, 302, 344, 342, 379);
            Arc(384, 417, 429, 452 + baseY, 456, 378 + bend);
            Arc(422, 365 + bend, 408, 336 + tip, 416 + reach, 288 + tip);
            Arc(418 + reach, 279 + tip, 421 + reach, 279 + tip, 430 + reach, 287 + tip);
            Arc(450 + reach, 303 + tip, 473, 290 + tip, 485, 336 + bend);
            Arc(497, 300 + tip, 528, 311 + tip, 545 + reach, 282 + tip);
            Arc(551 + reach, 272 + tip, 554 + reach, 278 + tip, 555 + reach, 290 + tip);
            Arc(559 + reach, 341 + tip, 539, 372 + bend, 495, 380 + bend);
            Arc(482, 479 + baseY, 387, 556, 270, 574);
            Arc(138, 595, 18, 563, 18, 471);
            Glaze(0x64c9ff, 0x3256ec, 222, 539, 5);

            // Iridescent folds on the flukes and the underside of the tail.
            Move(422 + reach, 289 + tip);
            Arc(432 + reach, 303 + tip, 463, 302 + tip, 473, 332 + bend);
            Arc(452, 315 + tip, 441 + reach, 325 + tip, 422 + reach, 289 + tip);
            Fill(Ice);
            Move(491, 345 + bend);
            Arc(503, 310 + tip, 530, 320 + tip, 549 + reach, 289 + tip);
            Arc(533, 327 + tip, 508, 317 + tip, 491, 345 + bend);
            Fill(Ice);
            Move(427, 336 + tip);
            Arc(440, 359 + bend, 454, 353 + bend, 468, 368 + bend);
            Arc(444, 364 + bend, 436, 354 + bend, 427, 336 + tip);
            Fill(Blue);
            Move(340, 532);
            Arc(424, 487, 475, 429 + baseY, 487, 373 + bend);
            Arc(522, 364 + bend, 542, 339 + tip, 549 + reach, 311 + tip);
            Arc(545 + reach, 349 + tip, 529, 371 + bend, 492, 377 + bend);
            Arc(480, 457 + baseY, 415, 502, 340, 532);
            Fill(Deep);
            Move(350, 405);
            Arc(395, 439, 426, 450 + baseY, 450, 409 + baseY);
            Arc(430, 463 + baseY, 385, 444, 350, 405);
            Fill(0x8ae2ff);
            Oval(401, 454 + baseY * .5f, 6, 4, Ice);
            Oval(420, 464 + baseY * .5f, 3, 3, Ice);

            // Match the lower contour exactly. The white flash joins the
            // tail at the midpoint of its cubic so it bends with the stock.
            Move(18, 471);
            Arc(68, 534, 173, 488, 203, 518);
            Arc(255, 568, 369, 519, 421.5f, 507.375f + bend * .125f + baseY * .375f);
            Arc(381.5f, 541.25f + baseY * .25f, 328.5f, 565, 270, 574);
            Arc(138, 595, 18, 563, 18, 471);
            Fill(0xf4fbff);
            Move(28, 510);
            Arc(103, 596, 246, 564, 340, 550);
            Arc(250, 593, 64, 601, 28, 510);
            Fill(0xc3d8ff);
            Move(495, 380 + bend);
            Arc(482, 479 + baseY, 387, 556, 270, 574);
            Arc(138, 595, 18, 563, 18, 471);
            Stroke(5);

            // Highlights along the forehead, cast shadow directly below the seat.
            Move(37, 434);
            Arc(49, 390, 103, 360, 154, 361);
            Arc(119, 367, 89, 390, 79, 400);
            Arc(54, 399, 55, 424, 37, 434);
            Fill(0x9deaff);
            Oval(74, 396, 11, 6, Pearl);
            Oval(54, 415, 5, 5, Pearl);
            Move(103, 383);
            Arc(106, 350, 268, 342, 340, 387);
            Arc(287, 376, 222, 407, 181, 392);
            Arc(151, 381, 124, 403, 103, 383);
            Fill(0x3864dc);
        }

        internal void Face(int phase)
        {
            Move(18, 471);
            Arc(38, 515, 112, 510, 148, 485);
            Stroke(5);
            Move(141, 482);
            Arc(145, 481, 150, 482, 154, 489);
            Stroke(4);
            if (phase == 9)
            {
                Move(100, 454);
                Arc(105, 441, 122, 437, 132, 449);
                Stroke(6);
            }
            else
            {
                Oval(115, 447, 16, 21, 0x141637, 2);
                Oval(116, 457, 10, 7, 0x4150a2);
                Oval(111, 440, 6.5f, 7.5f, Pearl);
                Oval(121, 450, 3, 3, Ice);
            }
            Oval(153, 468, 20, 8, 0xea9cd2);
            Oval(144, 467, 3, 3, 0xffdbf4);
            Oval(156, 467, 3, 3, 0xffdbf4);
        }

        internal void Fin(float t)
        {
            var state = g.Save();
            g.TranslateTransform(229, 477);
            g.RotateTransform(-8 + 16 * MathF.Sin(t + 1.4f));
            Move(1, 24);
            Arc(31, 65, 72, 77, 119, 57);
            Arc(98, 32, 33, 20, 1, 24);
            Fill(0x7086dc);
            Move(-7, 15);
            Arc(7, 63, 83, 76, 126, 52);
            Arc(132, 49, 128, 44, 120, 40);
            Arc(78, 19, 52, -14, 14, -3);
            Glaze(0x60c8ff, 0x2a4bcd, -6, 68, 4);
            Move(8, 22);
            Arc(39, 25, 71, 54, 112, 51);
            Arc(56, 65, 26, 39, 8, 22);
            Fill(0x70c6ff);
            Move(21, 6);
            Arc(35, 1, 51, 8, 67, 20);
            Arc(50, 12, 35, 17, 21, 6);
            Fill(Ice);
            g.Restore(state);
        }

        internal void Spray(float t)
        {
            for (int i = 0; i < 3; i++)
            {
                float p = (t / MathF.Tau + i / 3f) % 1;
                float arc = 4 * p * (1 - p);
                float x = 91 - 63 * p, y = 371 - arc * (79 - 14 * i) + 19 * p;
                float radius = 4 + arc * (8 - 2 * i);
                var state = g.Save();
                g.TranslateTransform(x, y);
                g.RotateTransform(22 - 51 * p);
                Move(0, -radius);
                Arc(-1.25f * radius, -radius, -1.35f * radius, .45f * radius, .5f * radius, 1.65f * radius);
                Arc(.96f * radius, .26f * radius, 1.15f * radius, -radius, 0, -radius);
                Fill(0x74daff, 2.5f, Deep);
                Oval(-.25f * radius, -.45f * radius, .34f * radius, .3f * radius, Pearl);
                g.Restore(state);
            }
        }

        internal void Wake(float t)
        {
            float wave = 9 * MathF.Sin(t);
            Move(149, 574);
            Arc(360, 625, 401, 496 + wave, 529, 521 + wave);
            Arc(450, 518 + wave, 341, 663, 149, 574);
            Fill(0x77ddff);
            Move(309, 589);
            Arc(408, 574, 430, 511 + wave, 563, 552 + wave);
            Arc(439, 526 + wave, 421, 586, 309, 589);
            Fill(0xc2f5ff);
            Oval(540, 524 + wave, 7, 7, Ice);
            Oval(485, 507 + wave, 4, 4, 0x89e6ff);
        }
    }
}
