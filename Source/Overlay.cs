using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace VirtualPad
{
    public static class Overlay
    {
        static bool logPlay;

        public static Color TextColor()
        {
            VirtualPadSettings st = Pad.St;
            if (st == null) return new Color(1f, 1f, 1f, 0.95f);
            if (st.textCustom)
                return new Color(Mathf.Clamp01(st.tcr / 255f), Mathf.Clamp01(st.tcg / 255f),
                    Mathf.Clamp01(st.tcb / 255f), Mathf.Clamp01(st.tca / 255f));
            Color c = Palette[Mathf.Clamp(st.textTint, 0, Palette.Length - 1)];
            return new Color(c.r, c.g, c.b, 0.95f);
        }

        static Color ChipColor(Color baseColor)
        {
            VirtualPadSettings st = Pad.St;
            float a = st == null ? 1f : Mathf.Clamp01(st.chipAlpha);
            return new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * a);
        }
        static bool logRoot;
        static bool logPort;
        static bool drawFailed;
        static bool drawChip = true;

        // Window-local offset; zero when drawing in the base layer.
        static Vector2 off;
        static int topFrame = -1000;

        static void Box(Rect r, Color c)
        {
            if (off.x != 0f || off.y != 0f) { r.x += off.x; r.y += off.y; }
            Widgets.DrawBoxSolid(r, c);
        }

        static void Label(Rect r, string s, Color c)
        {
            if (off.x != 0f || off.y != 0f) { r.x += off.x; r.y += off.y; }
            TextAnchor oldAnchor = Text.Anchor;
            Color oldColor = GUI.color;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = c;
            Widgets.Label(r, s);
            GUI.color = oldColor;
            Text.Anchor = oldAnchor;
        }

        public static void DrawPlay()
        {
            if (!logPlay) { logPlay = true; Log.Message("[VirtualPad] draw via play"); }
            Draw();
        }

        public static void DrawRoot()
        {
            if (!logRoot) { logRoot = true; Log.Message("[VirtualPad] draw via root"); }
            Draw();
        }

        public static void DrawPort()
        {
            if (!logPort) { logPort = true; Log.Message("[VirtualPad] draw via port"); }
            Draw();
        }

        static void Draw()
        {
            DrawBody(true, true);
        }

        // Drawn by PadOverlayWindow (WindowLayer.Super): whole-screen, above all
        // game windows, no clipping and no origin guessing.
        public static void DrawInOverlay(Window w, Rect inRect)
        {
            try
            {
                topFrame = Time.frameCount;
                if (drawFailed) return;
                if (!Bootstrap.Ready) return;
                if (Pad.SW < 1f || Pad.SH < 1f) return;

                if (w != null) w.windowRect = new Rect(0f, 0f, Pad.SW, Pad.SH);

                // Local (0,0) of this window should be the screen corner; measure it.
                Vector2 local = inRect.position;
                try
                {
                    Vector2 o0 = GUIUtility.GUIToScreenPoint(Vector2.zero);
                    Vector2 o1 = GUIUtility.GUIToScreenPoint(new Vector2(1f, 1f));
                    float kx = o1.x - o0.x;
                    float ky = o1.y - o0.y;
                    if (Mathf.Abs(kx) > 0.01f && Mathf.Abs(ky) > 0.01f)
                    {
                        Vector2 a = new Vector2(-o0.x / kx, -(Screen.height - o0.y) / ky);
                        Vector2 b = new Vector2(-o0.x / kx, -o0.y / ky);
                        local = a.sqrMagnitude <= b.sqrMagnitude ? a : b;
                    }
                }
                catch { }

                Vector2 saved = off;
                off = local;
                try
                {
                    DrawBody(false, true);
                }
                finally
                {
                    off = saved;
                    drawChip = true;
                }
            }
            catch { }
        }

        // Postfix on Verse.Window.InnerWindowOnGUI: drawing here is part of the
        // window's own content, so the pad shows above that window. Coordinates are
        // window-local; the calibration lets the player line it up by hand.
        public static void DrawWindow(Window __instance)
        {
            try
            {
                if (drawFailed) return;
                if (__instance == null) return;
                if (!Bootstrap.Ready) return;

                VirtualPadSettings st = Pad.St;
                if (st == null || !st.winDraw) return;

                Rect r = __instance.windowRect;
                Pad.LastWindowRect = r;

                Vector2 saved = off;
                off = new Vector2(-r.x + st.winCalX, -r.y + st.winCalY);
                try
                {
                    if (Pad.Editing)
                    {
                        Rect d = Pad.WindowDoneRect();
                        Box(d, new Color(0.15f, 0.40f, 0.75f, 0.92f));
                        Label(d, "DONE", new Color(1f, 1f, 1f, 0.95f));
                    }
                    drawChip = !Pad.Editing && r.Contains(Pad.ChipCenter);
                    DrawBody(false, false);
                }
                finally
                {
                    off = saved;
                    drawChip = true;
                }

                if (!Pad.Editing) DrawLocalCursor();
            }
            catch { }
        }

        static bool MayDrawInWindow(Window w)
        {
            if (WindowHidesPad(w)) return false;
            try
            {
                IList<Window> ws = Find.WindowStack.Windows;
                return ws.Count > 0 && ws[ws.Count - 1] == w;
            }
            catch { return true; }
        }

        // Small side panels (architect menu, etc.) and the settings dialogs are
        // drawn after us in their own GUI groups, so painting the pad into them
        // clips or duplicates it. For those the base layer copy is enough.
        public static bool WindowHidesPad(Window w)
        {
            if (w == null) return false;
            string n = w.GetType().Name;
            if (n.IndexOf("ModSettings", StringComparison.Ordinal) >= 0) return true;
            if (n == "Dialog_Options") return true;

            Rect r = w.windowRect;
            float screen = Mathf.Max(1f, Pad.SW * Pad.SH);
            if (r.width * r.height < screen * 0.12f) return true;
            return false;
        }

        // True where the pad is drawn behind a window that hides it.
        // Controls are painted inside the topmost window, so they stay usable over
        // windows; only the settings dialogs are deliberately left uncovered.
        public static bool PadHiddenAt(Vector2 p)
        {
            VirtualPadSettings st = Pad.St;
            if (st != null && st.winDraw) return InSettingsDialog(p);

            try
            {
                if (Find.WindowStack == null) return false;
                IList<Window> ws = Find.WindowStack.Windows;
                for (int i = 0; i < ws.Count; i++)
                {
                    Window w = ws[i];
                    if (w == null || !WindowHidesPad(w)) continue;
                    if (w.windowRect.Contains(p)) return true;
                }
            }
            catch { }
            return false;
        }

        // True inside an open settings/options dialog. Controls there are skipped
        // so the pad never paints over the dialog, whichever layer we end up in.
        public static bool InSettingsDialog(Vector2 p)
        {
            try
            {
                if (Find.WindowStack == null) return false;
                IList<Window> ws = Find.WindowStack.Windows;
                for (int i = 0; i < ws.Count; i++)
                {
                    Window w = ws[i];
                    if (w == null) continue;
                    string n = w.GetType().Name;
                    bool dlg = n.IndexOf("ModSettings", StringComparison.Ordinal) >= 0 || n == "Dialog_Options";
                    if (dlg && w.windowRect.Contains(p)) return true;
                }
            }
            catch { }
            return false;
        }

        public static bool SettingsDialogOpen()
        {
            try
            {
                if (Find.WindowStack == null) return false;
                IList<Window> ws = Find.WindowStack.Windows;
                for (int i = 0; i < ws.Count; i++)
                {
                    Window w = ws[i];
                    if (w == null) continue;
                    string n = w.GetType().Name;
                    if (n.IndexOf("ModSettings", StringComparison.Ordinal) >= 0) return true;
                    if (n == "Dialog_Options") return true;
                }
            }
            catch { }
            return false;
        }

        static bool HasWindow()
        {
            try
            {
                return Find.WindowStack != null && Find.WindowStack.Windows.Count > 0;
            }
            catch { return false; }
        }

        static void DrawBody(bool applyScale, bool withCursor)
        {
            if (drawFailed) return;
            try
            {
                if (applyScale) { try { UI.ApplyUIScale(); } catch { } }
                if (Find.UIRoot == null) return;
                if (Pad.SW < 1f || Pad.SH < 1f) return;

                Rect chip = Pad.ChipRect;
                Color color;
                string text;

                if (!Bootstrap.Ready)
                {
                    if (Bootstrap.BindFailed)
                    {
                        color = new Color(0.65f, 0.12f, 0.12f, 0.85f);
                        text = "ERR";
                    }
                    else
                    {
                        color = new Color(0.55f, 0.42f, 0.10f, 0.85f);
                        text = "WAIT";
                    }
                }
                else if (Pad.Editing)
                {
                    color = new Color(0.15f, 0.40f, 0.75f, 0.85f);
                    text = "DONE";
                }
                else if (Pad.On)
                {
                    color = new Color(0.15f, 0.62f, 0.30f, 0.80f);
                    text = "MOUSE";
                }
                else
                {
                    color = new Color(0.16f, 0.16f, 0.16f, 0.55f);
                    text = "TOUCH";
                }

                if (drawChip && !InSettingsDialog(chip.center))
                {
                    Box(chip, ChipColor(color));
                    Label(chip, text, TextColor());
                }

                if (!Bootstrap.Ready) return;

                if (Pad.Editing)
                {
                    DrawEdit();
                    return;
                }
                if (!Pad.On) return;

                List<PadControl> list = Pad.Controls;
                for (int i = 0; i < list.Count; i++)
                {
                    PadControl c = list[i];
                    if (c == null) continue;
                    Vector2 ctr = Pad.CenterOf(c);
                    if (InSettingsDialog(ctr)) continue;
                    if (c.IsStick) DrawStick(c);
                    else DrawButton(c);
                }

                if (withCursor) DrawCursor();
            }
            catch (Exception e)
            {
                drawFailed = true;
                Log.Error("[VirtualPad] draw failed: " + e);
            }
        }

        static void DrawGrid()
        {
            Color c = new Color(1f, 1f, 1f, 0.05f);
            for (float x = 0f; x < Pad.SW; x += 48f) Box(new Rect(x, 0f, 1f, Pad.SH), c);
            for (float y = 0f; y < Pad.SH; y += 48f) Box(new Rect(0f, y, Pad.SW, 1f), c);
        }

        static void RimSquare(Vector2 c, float r, Color col)
        {
            Box(new Rect(c.x - r, c.y - r, r * 2f, 2f), col);
            Box(new Rect(c.x - r, c.y + r - 2f, r * 2f, 2f), col);
            Box(new Rect(c.x - r, c.y - r, 2f, r * 2f), col);
            Box(new Rect(c.x + r - 2f, c.y - r, 2f, r * 2f), col);
        }

        static void RimCircle(Vector2 c, float r, Color col, int dots)
        {
            for (int i = 0; i < dots; i++)
            {
                float a = (Mathf.PI * 2f) * i / dots;
                float x = c.x + Mathf.Cos(a) * r;
                float y = c.y + Mathf.Sin(a) * r;
                Box(new Rect(x - 2f, y - 2f, 4f, 4f), col);
            }
        }

        static void DrawEdit()
        {
            DrawGrid();
            Color rim = new Color(0.30f, 0.75f, 1f, 0.9f);

            List<PadControl> list = Pad.Controls;
            bool round = Pad.St != null && Pad.St.joyRound;
            for (int i = 0; i < list.Count; i++)
            {
                PadControl c = list[i];
                if (c == null) continue;
                Vector2 p = Pad.CenterOf(c);
                if (c.IsStick && round) RimCircle(p, c.Radius, rim, 48);
                else RimSquare(p, c.Radius, rim);
                Label(new Rect(p.x - 44f, p.y - 9f, 88f, 18f), c.Text, rim);
            }

            Rect cr = Pad.ChipRect;
            RimSquare(new Vector2(cr.center.x, cr.center.y), Mathf.Max(cr.width, cr.height) * 0.5f, rim);

            if (Pad.SnapX)
                Box(new Rect(Pad.SnapXVal - 1f, 0f, 2f, Pad.SH), new Color(0.30f, 1f, 0.60f, 0.45f));
            if (Pad.SnapY)
                Box(new Rect(0f, Pad.SnapYVal - 1f, Pad.SW, 2f), new Color(0.30f, 0.80f, 1f, 0.45f));

            float w = Mathf.Min(Pad.SW - 20f, 560f);
            Label(new Rect(Pad.SW * 0.5f - w * 0.5f, 32f, w, 20f),
                "VPEditHint".Translate(), new Color(1f, 1f, 1f, 0.85f));
        }

        static void Disc(Vector2 c, float r, Color col, int slices)
        {
            float step = (r * 2f) / slices;
            for (int i = 0; i < slices; i++)
            {
                float y = c.y - r + i * step + step * 0.5f;
                float dy = y - c.y;
                float w = Mathf.Sqrt(Mathf.Max(0f, r * r - dy * dy));
                Box(new Rect(c.x - w, y - step * 0.5f, w * 2f, step + 1f), col);
            }
        }

        static Texture2D circleTex;

        // A real circle texture: the slice approximation showed seams (banding)
        // on flat dark backgrounds.
        static Texture2D CircleTex()
        {
            if (circleTex != null) return circleTex;
            try
            {
                int n = 128;
                Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                Color32[] px = new Color32[n * n];
                float cc = (n - 1) * 0.5f;
                float rad = n * 0.5f - 1f;
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float dx = x - cc, dy = y - cc;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(rad - d + 0.5f);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                }
                t.SetPixels32(px);
                t.Apply();
                circleTex = t;
            }
            catch { circleTex = null; }
            return circleTex;
        }

        static void DiscSprite(Vector2 c, float r, Color col)
        {
            EllipseSprite(c, r, r, col);
        }

        static void EllipseSprite(Vector2 c, float rx, float ry, Color col)
        {
            Texture2D t = CircleTex();
            if (t == null) { Disc(c, Mathf.Max(rx, ry), col, 40); return; }
            Color old = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(new Rect(c.x - rx + off.x, c.y - ry + off.y, rx * 2f, ry * 2f), t, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        static Color BaseColorOf(PadControl c)
        {
            return c.customColor
                ? new Color(Mathf.Clamp01(c.cr / 255f), Mathf.Clamp01(c.cg / 255f), Mathf.Clamp01(c.cb / 255f), Mathf.Clamp01(c.ca / 255f))
                : TintOf(c.tint, false);
        }

        static Color KnobColorOf(PadControl c)
        {
            return c.knobCustom
                ? new Color(Mathf.Clamp01(c.kcr / 255f), Mathf.Clamp01(c.kcg / 255f), Mathf.Clamp01(c.kcb / 255f), Mathf.Clamp01(c.kca / 255f))
                : TintOf(c.knobTint, false);
        }

        static void ShapeSprite(int style, int sides, float rot, Vector2 center, float rx, float ry, Color col, float ringW = 0f)
        {
            if (ringW > 0f)
            {
                float scale = 128f / (2f * Mathf.Max(1f, Mathf.Max(rx, ry)));
                Texture2D rt = RingTex(style == 2 ? 2 : style, sides, rot, ringW * scale);
                if (rt != null)
                {
                    DrawTinted(rt, center, rx, ry, col);
                    return;
                }
            }
            if (style == 1)
            {
                EllipseSprite(center, rx, ry, col);
                return;
            }
            if (style == 2 && RoundRectTex() != null)
            {
                DrawTinted(RoundRectTex(), center, rx, ry, col);
                return;
            }
            if (style == 3 && PolyTex(sides, rot) != null)
            {
                DrawTinted(PolyTex(sides, rot), center, rx, ry, col);
                return;
            }
            Box(new Rect(center.x - rx, center.y - ry, rx * 2f, ry * 2f), col);
        }

        static void DrawTinted(Texture2D tex, Vector2 c, float rx, float ry, Color col)
        {
            Color old = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(new Rect(c.x - rx + off.x, c.y - ry + off.y, rx * 2f, ry * 2f), tex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        static void DrawStick(PadControl c)
        {
            Vector2 center = Pad.CenterOf(c);
            float rx = c.RadiusX;
            float ry = c.RadiusY;
            Vector2 k = Pad.KnobPos(c);

            int ss = (int)Mathf.Round(c.sides);
            if (c.borderOn)
                ShapeSprite(c.style, ss, c.rot, center, rx + c.borderW * 0.5f, ry + c.borderW * 0.5f, BorderColorOf(c), c.borderW);
            ShapeSprite(c.style, ss, c.rot, center, rx, ry, BaseColorOf(c));

            float kr = 22f * Mathf.Max(0.4f, c.scale);
            EllipseSprite(k, kr, kr, KnobColorOf(c));

            Color vc = TextColor();
            Label(new Rect(center.x - 40f, center.y + Mathf.Max(rx, ry) + 4f, 80f, 16f),
                "VIEW", new Color(vc.r, vc.g, vc.b, 0.5f));
        }

        public static readonly Color[] Palette =
        {
            new Color(0.15f, 0.34f, 0.60f, 0.42f),
            new Color(0.18f, 0.55f, 0.30f, 0.42f),
            new Color(0.32f, 0.32f, 0.32f, 0.42f),
            new Color(0.72f, 0.44f, 0.14f, 0.42f),
            new Color(0.62f, 0.20f, 0.20f, 0.42f),
            new Color(0.40f, 0.25f, 0.60f, 0.42f),
            new Color(0.92f, 0.92f, 0.92f, 0.32f),
            new Color(0.10f, 0.10f, 0.10f, 0.55f)
        };

        static Texture2D roundRectTex;
        static readonly System.Collections.Generic.Dictionary<int, Texture2D> polyTex =
            new System.Collections.Generic.Dictionary<int, Texture2D>();
        static readonly System.Collections.Generic.Dictionary<int, Texture2D> ringTex =
            new System.Collections.Generic.Dictionary<int, Texture2D>();

        // White ring (outline) for a shape; the fill stays translucent so a solid
        // expanded copy would show through it.
        static Texture2D RingTex(int style, int sides, float rotDeg, float wPx)
        {
            if (sides < 3) sides = 3;
            if (sides > 8) sides = 8;
            int rotStep = Mathf.RoundToInt(Mathf.Repeat(rotDeg, 360f) / 5f) % 72;
            int ring = Mathf.Clamp(Mathf.RoundToInt(wPx), 2, 24);
            int key = style * 1000000 + sides * 10000 + rotStep * 100 + ring;
            Texture2D cached;
            if (ringTex.TryGetValue(key, out cached)) return cached;
            try
            {
                int n = 128;
                float c = (n - 1) * 0.5f;
                float R = c - 2f;
                float step = Mathf.PI * 2f / sides;
                float apothem = R * Mathf.Cos(Mathf.PI / sides);
                float rotRad = rotStep * 5f * Mathf.Deg2Rad;
                Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                Color32[] px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float dx = x - c, dy = y - c;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float sd;
                        if (style == 1)
                        {
                            sd = R - d;
                        }
                        else if (style == 3)
                        {
                            float a = Mathf.Atan2(dy, dx) + rotRad;
                            float m = a - Mathf.Floor(a / step) * step;
                            if (m > step * 0.5f) m = step - m;
                            sd = apothem / Mathf.Cos(m) - d;
                        }
                        else
                        {
                            float rad = 16f, half = c - rad;
                            float sx = Mathf.Max(Mathf.Abs(dx) - half, 0f);
                            float sy = Mathf.Max(Mathf.Abs(dy) - half, 0f);
                            sd = rad - Mathf.Sqrt(sx * sx + sy * sy);
                        }
                        float outer = Mathf.Clamp01(sd + 0.5f);
                        float inner = Mathf.Clamp01(sd - ring + 0.5f);
                        float a2 = Mathf.Clamp01(outer - inner);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a2 * 255f));
                    }
                }
                t.SetPixels32(px);
                t.Apply();
                ringTex[key] = t;
                return t;
            }
            catch { return null; }
        }

        static Texture2D PolyTex(int sides, float rotDeg)
        {
            if (sides < 3) sides = 3;
            if (sides > 8) sides = 8;
            int rotStep = Mathf.RoundToInt(Mathf.Repeat(rotDeg, 360f) / 5f) % 72;
            int key = sides * 1000 + rotStep;
            Texture2D cached;
            if (polyTex.TryGetValue(key, out cached)) return cached;
            try
            {
                int n = 128;
                float R = n * 0.5f - 2f;
                float c = (n - 1) * 0.5f;
                float rotRad = rotStep * 5f * Mathf.Deg2Rad;
                float step = Mathf.PI * 2f / sides;
                float apothem = R * Mathf.Cos(Mathf.PI / sides);
                Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                Color32[] px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float dx = x - c, dy = y - c;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Atan2(dy, dx) + rotRad;
                        float m = a - Mathf.Floor(a / step) * step;
                        if (m > step * 0.5f) m = step - m;
                        float edge = apothem / Mathf.Cos(m);
                        float alpha = Mathf.Clamp01(edge - d + 0.5f);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                    }
                }
                t.SetPixels32(px);
                t.Apply();
                polyTex[key] = t;
                return t;
            }
            catch { return null; }
        }

        static Texture2D RoundRectTex()
        {
            if (roundRectTex != null) return roundRectTex;
            try
            {
                int n = 64;
                float rad = 16f;
                Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                Color32[] px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float fx = Mathf.Clamp(x, rad, n - 1 - rad);
                        float fy = Mathf.Clamp(y, rad, n - 1 - rad);
                        float d = Mathf.Sqrt((x - fx) * (x - fx) + (y - fy) * (y - fy));
                        float a = Mathf.Clamp01(rad - d + 0.5f);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                }
                t.SetPixels32(px);
                t.Apply();
                roundRectTex = t;
            }
            catch { roundRectTex = null; }
            return roundRectTex;
        }

        static Color TintOf(int idx, bool down)
        {
            int i = idx;
            if (i < 0 || i >= Palette.Length) i = 0;
            Color c = Palette[i];
            if (down) c = new Color(Mathf.Min(1f, c.r + 0.2f), Mathf.Min(1f, c.g + 0.2f), Mathf.Min(1f, c.b + 0.2f), 0.72f);
            return c;
        }

        static Color BorderColorOf(PadControl c)
        {
            return new Color(Mathf.Clamp01(c.borderR / 255f), Mathf.Clamp01(c.borderG / 255f),
                Mathf.Clamp01(c.borderB / 255f), Mathf.Clamp01(c.borderA / 255f));
        }

        static void DrawButton(PadControl c)
        {
            Vector2 center = Pad.CenterOf(c);
            float rx = c.RadiusX;
            float ry = c.RadiusY;
            int sides = (int)Mathf.Round(c.sides);

            Color col = c.customColor
                ? new Color(Mathf.Clamp01(c.cr / 255f), Mathf.Clamp01(c.cg / 255f), Mathf.Clamp01(c.cb / 255f), Mathf.Clamp01(c.ca / 255f))
                : TintOf(c.tint, c.down);

            if (c.borderOn)
                ShapeSprite(c.style, sides, c.rot, center, rx + c.borderW * 0.5f, ry + c.borderW * 0.5f, BorderColorOf(c), c.borderW);
            ShapeSprite(c.style, sides, c.rot, center, rx, ry, col);

            Label(new Rect(center.x - rx, center.y - ry, rx * 2f, ry * 2f), c.Text, TextColor());
        }

        static void Cross(Vector2 g)
        {
            Color white = new Color(1f, 1f, 1f, 0.85f);
            Box(new Rect(g.x - 9f, g.y - 1f, 18f, 2f), white);
            Box(new Rect(g.x - 1f, g.y - 9f, 2f, 18f), white);
            Box(new Rect(g.x - 1f, g.y - 1f, 2f, 2f), new Color(1f, 0.3f, 0.2f, 1f));
        }

        static void DrawCursor()
        {
            try
            {
                Event e = Event.current;
                if (e != null) { Cross(e.mousePosition); return; }
            }
            catch { }
            Cross(Pad.Cursor);
        }

        static void DrawLocalCursor()
        {
            if (!Bootstrap.Ready || !Pad.On || Pad.Editing) return;
            try
            {
                Event e = Event.current;
                if (e == null) return;
                Cross(e.mousePosition);
            }
            catch { }
        }
    }
}
