using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace PadHalo
{
    /// <summary>
    /// Draws the hollow HUD into a premultiplied-alpha bitmap. Each element is
    /// read from a HudLayout, so presets and the custom editor use the same art.
    /// </summary>
    internal static class HudRenderer
    {
        public const int DesignWidth = 350;
        public const int DesignHeight = 140;

        // The UI thread updates these three idle/accent colours at the start of
        // each Render call, using the user's 颜色 1 / 颜色 2 choices.
        private static Color NeutralLine = Color.FromArgb(112, 226, 236, 239);
        private static Color NeutralText = Color.FromArgb(190, 226, 236, 239);
        private static Color NeutralBright = Color.FromArgb(215, 226, 236, 239);
        private static Color Accent = Color.FromArgb(255, 143, 245, 211);
        private static Color AccentFill = Color.FromArgb(28, 143, 245, 211);
        private static readonly Color ShadowLine = Color.FromArgb(132, 3, 8, 11);
        private static readonly Color ShadowText = Color.FromArgb(155, 3, 8, 11);

        private static readonly Font FontTrigger = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontValue = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontShoulder = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontFace = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontStick = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Pixel);
        private static readonly Font FontWaiting = new Font("Microsoft YaHei UI", 14f, FontStyle.Regular, GraphicsUnit.Pixel);

        public static PadState CreateDemoState()
        {
            PadState state = new PadState();
            state.Connected = true;
            state.Buttons = (ushort)(PadButtons.A | PadButtons.LeftShoulder | PadButtons.DPadRight);
            state.LeftTrigger = 156;   // 61 %
            state.RightTrigger = 43;   // 17 %
            state.LeftX = -14800;
            state.LeftY = 17100;
            state.RightX = 19700;
            state.RightY = -9300;
            return state;
        }

        /// <summary>
        /// pixelScale is device pixels per design unit, including the user's
        /// chosen layout size and monitor DPI.
        /// </summary>
        public static Bitmap Render(PadState state, ControllerStyle style, HudLayout layout, float pixelScale,
            Color? baseColorOverride = null, Color? pressedColorOverride = null,
            TriggerDisplayMode triggerDisplay = TriggerDisplayMode.Percent,
            DpadShape dpadShape = DpadShape.Chevron, StickTrailFrame trailFrame = null)
        {
            if (pixelScale <= 0f)
            {
                pixelScale = 1f;
            }
            if (layout == null)
            {
                layout = HudLayout.CreateDefault();
            }
            ApplyPalette(baseColorOverride ?? HudPalette.DefaultBaseColor,
                pressedColorOverride ?? HudPalette.DefaultPressedColor);
            _triggerDisplay = triggerDisplay;
            _dpadShape = dpadShape;
            _trailFrame = trailFrame;

            int width = Math.Max(1, (int)Math.Round(HudGeometry.DesignWidth * pixelScale));
            int height = Math.Max(1, (int)Math.Round(HudGeometry.DesignHeight * pixelScale));

            Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.ScaleTransform(pixelScale, pixelScale);

                if (state.Connected)
                {
                    GraphicsState saved = g.Save();
                    g.TranslateTransform(0.6f, 0.9f);
                    DrawHud(g, state, style, layout, true);
                    g.Restore(saved);
                    DrawHud(g, state, style, layout, false);
                }
                else
                {
                    GraphicsState saved = g.Save();
                    g.TranslateTransform(0.6f, 0.9f);
                    DrawWaiting(g, true);
                    g.Restore(saved);
                    DrawWaiting(g, false);
                }
            }
            return bitmap;
        }

        private static TriggerDisplayMode _triggerDisplay = TriggerDisplayMode.Percent;
        private static DpadShape _dpadShape = DpadShape.Chevron;
        private static StickTrailFrame _trailFrame;

        private static void ApplyPalette(Color baseColor, Color pressedColor)
        {
            NeutralLine = Color.FromArgb(112, baseColor.R, baseColor.G, baseColor.B);
            NeutralText = Color.FromArgb(190, baseColor.R, baseColor.G, baseColor.B);
            NeutralBright = Color.FromArgb(215, baseColor.R, baseColor.G, baseColor.B);
            Accent = Color.FromArgb(255, pressedColor.R, pressedColor.G, pressedColor.B);
            AccentFill = Color.FromArgb(28, pressedColor.R, pressedColor.G, pressedColor.B);
        }

        private static void DrawHud(Graphics g, PadState s, ControllerStyle style, HudLayout layout, bool shadow)
        {
            float extra = shadow ? 2.0f : 0f;
            Color idleLine = shadow ? ShadowLine : NeutralLine;
            Color idleText = shadow ? ShadowText : NeutralText;
            Color accent = shadow ? ShadowLine : Accent;
            Color accentFill = shadow ? Color.FromArgb(0, 0, 0, 0) : AccentFill;

            for (int i = 0; i < HudLayout.Count; i++)
            {
                HudElement element = (HudElement)i;
                ElementLayout item = layout.Get(element);
                if (!item.Visible)
                {
                    continue;
                }

                switch (element)
                {
                    case HudElement.LeftTrigger:
                        DrawTrigger(g, style, item, true, s.LeftTrigger, shadow, idleLine, idleText, accent);
                        break;
                    case HudElement.RightTrigger:
                        DrawTrigger(g, style, item, false, s.RightTrigger, shadow, idleLine, idleText, accent);
                        break;
                    case HudElement.LeftShoulder:
                    case HudElement.RightShoulder:
                    {
                        bool left = element == HudElement.LeftShoulder;
                        bool down = left ? s.Down(PadButtons.LeftShoulder) : s.Down(PadButtons.RightShoulder);
                        DrawPillButton(g, new RectangleF(item.X, item.Y, HudGeometry.ShoulderWidth, HudGeometry.ShoulderHeight),
                            11.5f, down, shadow, extra, idleLine, accent, accentFill);
                        DrawCenteredText(g, HudText.ShoulderLabel(style, left), FontShoulder,
                            new RectangleF(item.X, item.Y, HudGeometry.ShoulderWidth, HudGeometry.ShoulderHeight),
                            down ? accent : idleText);
                        break;
                    }
                    case HudElement.Back:
                    case HudElement.Start:
                    {
                        bool isBack = element == HudElement.Back;
                        bool down = isBack ? s.Down(PadButtons.Back) : s.Down(PadButtons.Start);
                        DrawSmallButton(g, style, item, isBack, down, shadow, extra, idleLine, idleText, accent, accentFill);
                        break;
                    }
                    case HudElement.LeftStick:
                    case HudElement.RightStick:
                    {
                        bool left = element == HudElement.LeftStick;
                        bool pressed = left ? s.Down(PadButtons.LeftThumb) : s.Down(PadButtons.RightThumb);
                        DrawStick(g, item, left ? s.LeftX : s.RightX, left ? s.LeftY : s.RightY,
                            pressed, shadow, extra, idleLine, idleText, accent,
                            _trailFrame == null ? null : (left ? _trailFrame.Left : _trailFrame.Right));
                        DrawCenteredText(g, left ? "L3" : "R3", FontStick,
                            new RectangleF(item.X - 20f, item.Y + 27f, 40f, 14f),
                            pressed ? accent : idleText);
                        break;
                    }
                    case HudElement.DPadUp:
                    case HudElement.DPadDown:
                    case HudElement.DPadLeft:
                    case HudElement.DPadRight:
                    {
                        bool down;
                        if (element == HudElement.DPadUp) down = s.Down(PadButtons.DPadUp);
                        else if (element == HudElement.DPadDown) down = s.Down(PadButtons.DPadDown);
                        else if (element == HudElement.DPadLeft) down = s.Down(PadButtons.DPadLeft);
                        else down = s.Down(PadButtons.DPadRight);
                        DrawDPadDirection(g, item, element, down, shadow, extra, idleLine, idleText, accent);
                        break;
                    }
                    case HudElement.FaceTop:
                    case HudElement.FaceLeft:
                    case HudElement.FaceRight:
                    case HudElement.FaceBottom:
                    {
                        ushort bit;
                        if (element == HudElement.FaceTop) bit = PadButtons.Y;
                        else if (element == HudElement.FaceLeft) bit = PadButtons.X;
                        else if (element == HudElement.FaceRight) bit = PadButtons.B;
                        else bit = PadButtons.A;
                        DrawFaceButton(g, style, element, item, s.Down(bit), shadow, extra,
                            idleLine, idleText, accent, accentFill);
                        break;
                    }
                }
            }
        }

        private static void DrawTrigger(Graphics g, ControllerStyle style, ElementLayout item,
            bool left, byte value, bool shadow, Color idleLine, Color idleText, Color accent)
        {
            float x = item.X;
            float y = item.Y;
            // Trigger panel width is 85: 24 px gauge + 4 px gap + 57 px readout.
            float gaugeX = left ? x : x + HudGeometry.TriggerWidth - 24f;
            float textX = left ? x + 28f : x;
            const float textWidth = 57f;
            const float w = 24f;
            const float h = 42f;
            float t = value / 255f;
            float extra = shadow ? 2.0f : 0f;

            StringAlignment align = left ? StringAlignment.Near : StringAlignment.Far;
            DrawText(g, HudText.TriggerLabel(style, left), FontTrigger, idleText,
                new RectangleF(textX, y - 1f, textWidth, 17f), align, StringAlignment.Center);
            int percent = (int)Math.Round(value * 100.0 / 255.0);
            Color valueColor = shadow ? ShadowText : Blend(NeutralText, Accent, Math.Min(1f, t * 3.2f));
            string readout = _triggerDisplay == TriggerDisplayMode.Raw
                ? ((int)value).ToString() : percent.ToString() + "%";
            DrawText(g, readout, FontValue, valueColor,
                new RectangleF(textX, y + 14f, textWidth, 29f), align, StringAlignment.Center);

            using (GraphicsPath track = RoundRect(gaugeX, y, w, h, 10.5f))
            {
                if (!shadow && value > 0)
                {
                    const float inset = 2.4f;
                    using (GraphicsPath interior = RoundRect(gaugeX + inset, y + inset,
                               w - inset * 2f, h - inset * 2f, 8.3f))
                    {
                        GraphicsState saved = g.Save();
                        g.SetClip(interior, CombineMode.Intersect);
                        float innerHeight = h - inset * 2f;
                        float fillHeight = innerHeight * t;
                        RectangleF gradientRect = new RectangleF(gaugeX + inset, y + inset, w - inset * 2f, innerHeight);
                        using (LinearGradientBrush brush = new LinearGradientBrush(
                                   gradientRect,
                                   Color.FromArgb(28, Accent.R, Accent.G, Accent.B),
                                   Color.FromArgb(168, Accent.R, Accent.G, Accent.B),
                                   LinearGradientMode.Vertical))
                        {
                            g.FillRectangle(brush, gradientRect.X, gradientRect.Bottom - fillHeight,
                                gradientRect.Width, fillHeight);
                        }
                        g.Restore(saved);
                    }
                }
                Color outline = shadow ? ShadowLine : Blend(NeutralLine, Accent, Math.Min(1f, t * 2.4f));
                float width = 1.45f + 0.85f * t + extra;
                using (Pen pen = MakePen(outline, width))
                {
                    g.DrawPath(pen, track);
                }
            }
        }

        private static void DrawStick(Graphics g, ElementLayout item, short rawX, short rawY,
            bool pressed, bool shadow, float extra, Color idleLine, Color idleText, Color accent,
            StickTrailPoint[] trail)
        {
            float cx = item.X;
            float cy = item.Y;
            float nx = rawX / 32767f;
            float ny = rawY / 32767f;
            float magnitude = (float)Math.Sqrt(nx * nx + ny * ny);
            if (magnitude > 1f)
            {
                nx /= magnitude;
                ny /= magnitude;
                magnitude = 1f;
            }

            bool deflected = magnitude > 0.12f;
            bool active = pressed || deflected;
            Color ringColor = active ? accent : idleLine;
            Color knobColor = shadow ? ShadowLine : (deflected ? Accent : NeutralBright);
            float ringWidth = (active ? 1.9f : 1.45f) + extra;
            float knobWidth = (deflected ? 1.9f : 1.5f) + extra;
            const float radius = HudGeometry.StickRadius;
            float knobX = cx + nx * HudGeometry.StickTravel;
            float knobY = cy - ny * HudGeometry.StickTravel;
            const float knobRadius = 4.8f;

            if (!shadow && trail != null && trail.Length > 1)
            {
                // Keep the hollow knob clean: clip the trail behind its outline
                // instead of letting the brightest end fill the centre.
                GraphicsState trailState = g.Save();
                using (GraphicsPath knobHole = new GraphicsPath())
                {
                    float hole = knobRadius + 0.9f;
                    knobHole.AddEllipse(knobX - hole, knobY - hole, hole * 2f, hole * 2f);
                    g.SetClip(knobHole, CombineMode.Exclude);
                    DrawStickTrail(g, cx, cy, trail);
                }
                g.Restore(trailState);
            }
            if (pressed && !shadow)
            {
                using (Pen clickRing = MakePen(Blend(Accent, NeutralLine, 0.25f), 1.1f))
                {
                    g.DrawEllipse(clickRing, cx - radius + 3.5f, cy - radius + 3.5f,
                        (radius - 3.5f) * 2f, (radius - 3.5f) * 2f);
                }
            }
            using (Pen ring = MakePen(ringColor, ringWidth))
            {
                g.DrawEllipse(ring, cx - radius, cy - radius, radius * 2f, radius * 2f);
            }

            using (Pen knobPen = MakePen(knobColor, knobWidth))
            {
                g.DrawEllipse(knobPen, knobX - knobRadius, knobY - knobRadius, knobRadius * 2f, knobRadius * 2f);
            }
            if (!deflected && !shadow)
            {
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(150, NeutralText.R, NeutralText.G, NeutralText.B)))
                {
                    g.FillEllipse(dot, knobX - 1.15f, knobY - 1.15f, 2.3f, 2.3f);
                }
            }
        }

        private static void DrawStickTrail(Graphics g, float cx, float cy, StickTrailPoint[] trail)
        {
            // Raw samples are recorded at the UI polling rate. Corner-cutting
            // subdivision turns the polyline into a smooth curve instead of
            // exposing each sample as a visible vertex. Short trails get two
            // passes; long 2-second trails use one pass to bound draw calls.
            List<StickTrailPoint> points = SmoothTrail(trail, trail.Length <= 64 ? 2 : 1);
            if (points.Count < 2) return;
            // Do not stroke every sample as an independent round-capped line:
            // those caps overlap at joints and alpha-composite into bright dots.
            // Quantize the fade into bands and draw each band as one continuous
            // path. Every segment is stroked exactly once, with round joins only
            // inside the path, so the result is smooth and free of alpha knots.
            const int fadeBands = 24;
            using (Pen pen = new Pen(Color.FromArgb(0, Accent.R, Accent.G, Accent.B), 1.5f))
            {
                pen.StartCap = LineCap.Flat;
                pen.EndCap = LineCap.Flat;
                pen.LineJoin = LineJoin.Round;
                int newest = points.Count - 1;
                while (newest > 0)
                {
                    float remaining = Math.Max(0f, Math.Min(1f, points[newest].Alpha));
                    int band = Math.Min(fadeBands - 1, (int)(remaining * fadeBands));
                    int firstNewer = newest;
                    while (firstNewer > 1 && TrailBand(points[firstNewer - 1].Alpha, fadeBands) == band)
                        firstNewer--;
                    float alphaSum = 0f;
                    for (int k = firstNewer; k <= newest; k++) alphaSum += Math.Max(0f, Math.Min(1f, points[k].Alpha));
                    float bandRemaining = alphaSum / (newest - firstNewer + 1);
                    int alpha = (int)Math.Round(225f * bandRemaining);
                    if (alpha > 0)
                    {
                        PointF[] screenPoints = new PointF[newest - (firstNewer - 1) + 1];
                        for (int k = firstNewer - 1; k <= newest; k++)
                        {
                            screenPoints[k - (firstNewer - 1)] = new PointF(
                                cx + points[k].X * HudGeometry.StickTravel,
                                cy - points[k].Y * HudGeometry.StickTravel);
                        }
                        using (GraphicsPath bandPath = new GraphicsPath())
                        {
                            bandPath.AddLines(screenPoints);
                            pen.Color = Color.FromArgb(alpha, Accent.R, Accent.G, Accent.B);
                            pen.Width = 1.45f + bandRemaining * 0.45f;
                            g.DrawPath(pen, bandPath);
                        }
                    }
                    newest = firstNewer - 1;
                }
            }
        }

        private static int TrailBand(float remaining, int bands)
        {
            float value = Math.Max(0f, Math.Min(1f, remaining));
            return Math.Min(bands - 1, (int)(value * bands));
        }

        private static List<StickTrailPoint> SmoothTrail(StickTrailPoint[] source, int passes)
        {
            List<StickTrailPoint> current = new List<StickTrailPoint>(source);
            for (int pass = 0; pass < passes && current.Count > 2; pass++)
            {
                List<StickTrailPoint> next = new List<StickTrailPoint>(current.Count * 2);
                next.Add(current[0]);
                for (int i = 0; i < current.Count - 1; i++)
                {
                    StickTrailPoint a = current[i];
                    StickTrailPoint b = current[i + 1];
                    // Chaikin quarter-point corner cutting preserves a smooth
                    // fade without the overshoot of an unconstrained spline.
                    next.Add(BlendTrailPoint(a, b, 0.25f));
                    next.Add(BlendTrailPoint(a, b, 0.75f));
                }
                next.Add(current[current.Count - 1]);
                current = next;
            }
            return current;
        }

        private static StickTrailPoint BlendTrailPoint(StickTrailPoint a, StickTrailPoint b, float t)
        {
            StickTrailPoint result = new StickTrailPoint();
            result.X = a.X + (b.X - a.X) * t;
            result.Y = a.Y + (b.Y - a.Y) * t;
            result.Alpha = a.Alpha + (b.Alpha - a.Alpha) * t;
            return result;
        }

        private static void DrawDPadDirection(Graphics g, ElementLayout item, HudElement element,
            bool down, bool shadow, float extra, Color idleLine, Color idleText, Color active)
        {
            float cx = item.X;
            float cy = item.Y;
            if (_dpadShape == DpadShape.Pentagon)
            {
                DrawPentagonDirection(g, element, cx, cy, down, shadow, extra, idleLine, active);
                return;
            }
            if (_dpadShape == DpadShape.Keycap)
            {
                DrawKeycapDirection(g, element, cx, cy, down, shadow, extra, idleLine, idleText, active);
                return;
            }

            const float a = 5.4f;
            const float h = 3.0f;
            PointF[] points;
            if (element == HudElement.DPadUp)
            {
                points = new PointF[] {
                    new PointF(cx - a, cy + h), new PointF(cx, cy - h), new PointF(cx + a, cy + h) };
            }
            else if (element == HudElement.DPadDown)
            {
                points = new PointF[] {
                    new PointF(cx - a, cy - h), new PointF(cx, cy + h), new PointF(cx + a, cy - h) };
            }
            else if (element == HudElement.DPadLeft)
            {
                points = new PointF[] {
                    new PointF(cx + h, cy - a), new PointF(cx - h, cy), new PointF(cx + h, cy + a) };
            }
            else
            {
                points = new PointF[] {
                    new PointF(cx - h, cy - a), new PointF(cx + h, cy), new PointF(cx - h, cy + a) };
            }
            Color color = down ? active : idleLine;
            float width = (down ? 2.35f : 1.9f) + extra;
            using (Pen pen = MakePen(color, width))
            {
                g.DrawLines(pen, points);
            }
        }

        // The new direction shapes are intentionally close to the 23 px face
        // buttons: a 17×18 px pentagon arrow and 20.4 px rounded keycaps share
        // their visual weight without touching their neighbours.
        private static void DrawPentagonDirection(Graphics g, HudElement element, float cx, float cy,
            bool down, bool shadow, float extra, Color idleLine, Color active)
        {
            PointF[] points = new PointF[] {
                DpadPoint(element, cx, cy, 0f, 9.2f),
                DpadPoint(element, cx, cy, 8.6f, 1.3f),
                DpadPoint(element, cx, cy, 8.6f, -8.8f),
                DpadPoint(element, cx, cy, -8.6f, -8.8f),
                DpadPoint(element, cx, cy, -8.6f, 1.3f)
            };

            PointF[] shown = down ? ScalePoints(points, cx, cy, 1.05f) : points;
            if (down && !shadow)
            {
                // Match the hollow HUD family: the pressed body is a tinted
                // translucent interior, not an opaque solid block.
                using (SolidBrush fill = new SolidBrush(AccentFill))
                {
                    g.FillPolygon(fill, shown);
                }
            }
            using (Pen pen = MakePen(down ? active : idleLine, (down ? 2.05f : 1.45f) + extra))
            {
                g.DrawPolygon(pen, shown);
            }
        }

        private static void DrawKeycapDirection(Graphics g, HudElement element, float cx, float cy,
            bool down, bool shadow, float extra, Color idleLine, Color idleText, Color active)
        {
            const float half = 10.2f;
            const float radius = 4.2f;
            using (GraphicsPath path = RoundRect(cx - half, cy - half, half * 2f, half * 2f, radius))
            {
                // Keycaps stay part of the same hollow HUD family as the face
                // and shoulder buttons: press with a tinted interior fill and
                // a brighter, heavier outline rather than turning solid.
                if (down && !shadow)
                {
                    using (SolidBrush fill = new SolidBrush(AccentFill))
                    {
                        g.FillPath(fill, path);
                    }
                }
                using (Pen pen = MakePen(down ? active : idleLine, (down ? 2.1f : 1.45f) + extra))
                {
                    g.DrawPath(pen, path);
                }
            }
            // The inner chevron identifies the direction even while idle. In
            // the shadow pass it is dark and slightly thicker, the same way
            // labels and face letters get an offset shadow.
            DrawDpadGlyph(g, element, cx, cy, down ? active : idleText,
                (down ? 1.9f : 1.7f) + extra * 0.35f);
        }

        private static PointF DpadPoint(HudElement element, float cx, float cy, float lateral, float forward)
        {
            if (element == HudElement.DPadUp) return new PointF(cx + lateral, cy - forward);
            if (element == HudElement.DPadDown) return new PointF(cx + lateral, cy + forward);
            if (element == HudElement.DPadLeft) return new PointF(cx - forward, cy + lateral);
            return new PointF(cx + forward, cy + lateral);
        }

        private static PointF[] ScalePoints(PointF[] points, float cx, float cy, float scale)
        {
            PointF[] result = new PointF[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                result[i] = new PointF(cx + (points[i].X - cx) * scale, cy + (points[i].Y - cy) * scale);
            }
            return result;
        }

        private static void DrawDpadGlyph(Graphics g, HudElement element, float cx, float cy,
            Color color, float width)
        {
            PointF[] points = new PointF[] {
                DpadPoint(element, cx, cy, -3.8f, -1.6f),
                DpadPoint(element, cx, cy, 0f, 2.4f),
                DpadPoint(element, cx, cy, 3.8f, -1.6f)
            };
            using (Pen pen = MakePen(color, width))
            {
                g.DrawLines(pen, points);
            }
        }

        private static void DrawFaceButton(Graphics g, ControllerStyle style, HudElement position,
            ElementLayout item, bool down, bool shadow, float extra, Color idleLine, Color idleText,
            Color accent, Color accentFill)
        {
            float cx = item.X;
            float cy = item.Y;
            float radius = HudGeometry.FaceRadius;
            if (down && !shadow)
            {
                using (SolidBrush fill = new SolidBrush(accentFill))
                {
                    g.FillEllipse(fill, cx - radius, cy - radius, radius * 2f, radius * 2f);
                }
            }
            Color outline = down ? accent : idleLine;
            float width = (down ? 2.15f : 1.45f) + extra;
            using (Pen pen = MakePen(outline, width))
            {
                g.DrawEllipse(pen, cx - radius, cy - radius, radius * 2f, radius * 2f);
            }

            Color ink = down ? accent : idleText;
            if (style == ControllerStyle.PlayStation)
            {
                DrawPlayStationSymbol(g, position, cx, cy, ink, extra);
            }
            else
            {
                DrawCenteredText(g, HudText.FaceLetter(style, position), FontFace,
                    new RectangleF(cx - radius, cy - radius - 0.3f, radius * 2f, radius * 2f), ink);
            }
        }

        private static void DrawPlayStationSymbol(Graphics g, HudElement position, float cx, float cy,
            Color ink, float extra)
        {
            float width = 1.6f + extra * 0.75f;
            using (Pen pen = MakePen(ink, width))
            {
                if (position == HudElement.FaceTop)
                {
                    PointF[] triangle = {
                        new PointF(cx, cy - 4.2f), new PointF(cx - 4.3f, cy + 3.4f),
                        new PointF(cx + 4.3f, cy + 3.4f) };
                    g.DrawPolygon(pen, triangle);
                }
                else if (position == HudElement.FaceLeft)
                {
                    g.DrawRectangle(pen, cx - 3.7f, cy - 3.7f, 7.4f, 7.4f);
                }
                else if (position == HudElement.FaceRight)
                {
                    g.DrawEllipse(pen, cx - 4.1f, cy - 4.1f, 8.2f, 8.2f);
                }
                else
                {
                    g.DrawLine(pen, cx - 3.6f, cy - 3.6f, cx + 3.6f, cy + 3.6f);
                    g.DrawLine(pen, cx + 3.6f, cy - 3.6f, cx - 3.6f, cy + 3.6f);
                }
            }
        }

        private static void DrawSmallButton(Graphics g, ControllerStyle style, ElementLayout item,
            bool isBack, bool down, bool shadow, float extra, Color idleLine, Color idleText,
            Color accent, Color accentFill)
        {
            RectangleF rect = new RectangleF(item.X, item.Y, HudGeometry.SmallButtonWidth, HudGeometry.SmallButtonHeight);
            DrawPillButton(g, rect, 5.0f, down, shadow, extra, idleLine, accent, accentFill);
            Color ink = down ? accent : idleText;
            float cx = rect.X + rect.Width / 2f;
            float cy = rect.Y + rect.Height / 2f;
            float inkExtra = extra * 0.5f;

            if (style == ControllerStyle.Switch)
            {
                using (Pen pen = MakePen(ink, 1.6f + inkExtra))
                {
                    g.DrawLine(pen, cx - 4.5f, cy, cx + 4.5f, cy);
                    if (!isBack)
                    {
                        g.DrawLine(pen, cx, cy - 4.5f, cx, cy + 4.5f);
                    }
                }
                return;
            }

            if (style == ControllerStyle.PlayStation && isBack)
            {
                using (SolidBrush dots = new SolidBrush(ink))
                {
                    g.FillEllipse(dots, cx - 5.5f, cy - 1.25f, 2.5f, 2.5f);
                    g.FillEllipse(dots, cx - 1.25f, cy - 1.25f, 2.5f, 2.5f);
                    g.FillEllipse(dots, cx + 3.0f, cy - 1.25f, 2.5f, 2.5f);
                }
                return;
            }

            if (isBack)
            {
                // Xbox View: two overlapping rounded rectangles.
                using (Pen pen = MakePen(ink, 1.2f + inkExtra))
                using (GraphicsPath back = RoundRect(cx - 6.2f, cy - 4.1f, 8f, 6f, 1.25f))
                using (GraphicsPath front = RoundRect(cx - 1.8f, cy - 1.4f, 8f, 6f, 1.25f))
                {
                    g.DrawPath(pen, back);
                    g.DrawPath(pen, front);
                }
            }
            else
            {
                using (Pen pen = MakePen(ink, 1.4f + inkExtra))
                {
                    g.DrawLine(pen, cx - 4.8f, cy - 3.6f, cx + 4.8f, cy - 3.6f);
                    g.DrawLine(pen, cx - 4.8f, cy, cx + 4.8f, cy);
                    g.DrawLine(pen, cx - 4.8f, cy + 3.6f, cx + 4.8f, cy + 3.6f);
                }
            }
        }

        private static void DrawPillButton(Graphics g, RectangleF rect, float radius,
            bool down, bool shadow, float extra, Color idleLine, Color active, Color activeFill)
        {
            if (down && !shadow)
            {
                using (SolidBrush fill = new SolidBrush(activeFill))
                using (GraphicsPath fillPath = RoundRect(rect.X, rect.Y, rect.Width, rect.Height, radius))
                {
                    g.FillPath(fill, fillPath);
                }
            }
            Color color = down ? active : idleLine;
            float width = (down ? 2.1f : 1.45f) + extra;
            using (GraphicsPath path = RoundRect(rect.X, rect.Y, rect.Width, rect.Height, radius))
            using (Pen pen = MakePen(color, width))
            {
                g.DrawPath(pen, path);
            }
        }

        private static void DrawWaiting(Graphics g, bool shadow)
        {
            float extra = shadow ? 2.0f : 0f;
            Color line = shadow ? ShadowLine : NeutralLine;
            Color text = shadow ? ShadowText : NeutralText;
            string label = Loc.T("hud.waiting");
            float textWidth = g.MeasureString(label, FontWaiting).Width;
            float chipWidth = Math.Max(146f, (float)Math.Ceiling(textWidth) + 30f);
            if (chipWidth > DesignWidth - 24f) chipWidth = DesignWidth - 24f;
            RectangleF chip = new RectangleF((DesignWidth - chipWidth) / 2f, 52f, chipWidth, 36f);
            using (GraphicsPath path = RoundRect(chip.X, chip.Y, chip.Width, chip.Height, 18f))
            using (Pen pen = MakePen(line, 1.4f + extra))
            {
                g.DrawPath(pen, path);
            }
            DrawCenteredText(g, label, FontWaiting, chip, text);
        }

        private static void DrawText(Graphics g, string text, Font font, Color color,
            RectangleF rect, StringAlignment horizontal, StringAlignment vertical)
        {
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.Alignment = horizontal;
                format.LineAlignment = vertical;
                format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                g.DrawString(text, font, brush, rect, format);
            }
        }

        private static void DrawCenteredText(Graphics g, string text, Font font, RectangleF rect, Color color)
        {
            DrawText(g, text, font, color, rect, StringAlignment.Center, StringAlignment.Center);
        }

        private static Pen MakePen(Color color, float width)
        {
            Pen pen = new Pen(color, width);
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            return pen;
        }

        internal static GraphicsPath RoundRect(float x, float y, float width, float height, float radius)
        {
            float d = radius * 2f;
            if (d > width) d = width;
            if (d > height) d = height;
            GraphicsPath path = new GraphicsPath();
            if (d <= 0f)
            {
                path.AddRectangle(new RectangleF(x, y, width, height));
                return path;
            }
            path.AddArc(x, y, d, d, 180f, 90f);
            path.AddArc(x + width - d, y, d, d, 270f, 90f);
            path.AddArc(x + width - d, y + height - d, d, d, 0f, 90f);
            path.AddArc(x, y + height - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private static Color Blend(Color a, Color b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }
    }
}
