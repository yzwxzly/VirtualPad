using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace VirtualPad
{
    public static class Pad
    {
        public static bool On;
        public static bool CursorInit;
        public static Vector2 Cursor;

        public const float TapSlop = 12f;
        public const float TapSeconds = 0.35f;
        public const float StickDeadZone = 0.18f;

        // One touch pointer, and what it is currently driving.
        // ctrl: -2 = trackpad, -1 = status chip, >= 0 = index into Controls.
        struct Grab
        {
            public bool used;
            public int id;
            public int ctrl;
            public Vector2 last;
            public Vector2 start;
            public float time;
            public bool moved;
            public bool drag;
        }

        static readonly Grab[] grabs = new Grab[6];
        static int chipId = -1;
        static int clickReleaseFrame = -1;
        static int lmbHolds;
        static int rmbHolds;

        static Vector2 stickOffset;
        static int stickCtrl = -1;

        static bool overlaySaved;
        static bool keyWheelWas = true;
        static bool mouseButtonsWas = true;

        static readonly List<PadControl> empty = new List<PadControl>();

        public static List<PadControl> Controls
        {
            get
            {
                VirtualPadSettings s = St;
                if (s == null) return empty;
                s.EnsureControls();
                return s.controls;
            }
        }

        public static float Scale
        {
            get
            {
                float s = Prefs.UIScale;
                return s > 0.01f ? s : 1f;
            }
        }

        public static float SW { get { return UI.screenWidth; } }
        public static float SH { get { return UI.screenHeight; } }

        public static VirtualPadSettings St { get { return VirtualPadMod.Settings; } }

        public static Rect ChipRect
        {
            get
            {
                VirtualPadSettings s = St;
                float sc = s == null ? 1f : s.chipScale;
                Vector2 c = ChipCenter;
                float sw = s == null ? 1f : Mathf.Max(0.3f, s.chipW);
                float sh = s == null ? 1f : Mathf.Max(0.3f, s.chipH);
                float w = 72f * sc * sw;
                float h = 24f * sc * sh;
                return new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h);
            }
        }

        public static Vector2 ChipCenter
        {
            get
            {
                VirtualPadSettings s = St;
                return new Vector2((s == null ? 0.5f : s.chipNX) * SW, (s == null ? 0.03f : s.chipNY) * SH);
            }
        }

        public static Vector2 CenterOf(PadControl c)
        {
            return new Vector2(c.nx * SW, c.ny * SH);
        }

        public static Vector2 KnobPos(PadControl c)
        {
            Vector2 p = CenterOf(c);
            int idx = Controls.IndexOf(c);
            return idx >= 0 && idx == stickCtrl ? p + stickOffset : p;
        }

        public static bool StickActive { get { return stickCtrl >= 0; } }

        public static Vector2 ToUI(Vector2 px)
        {
            return px / Scale;
        }

        public static float Sens()
        {
            VirtualPadSettings st = VirtualPadMod.Settings;
            return st != null ? st.sensitivity : 1.15f;
        }

        // ---- editing ---------------------------------------------------------

        public static bool Editing;
        static int editEnterFrame = -1;
        static int editId = -1;
        static int editTarget = -2; // -2 none, -1 chip, >=0 control index
        static Vector2 editLast;
        static Vector2 chipStart;
        static bool chipMoved;
        static int doneId = -1;

        public static Rect LastWindowRect;

        public static bool SnapX, SnapY;
        public static float SnapXVal, SnapYVal;

        public static void BeginEdit()
        {
            Editing = true;
            editEnterFrame = UnityEngine.Time.frameCount + 1;
            editId = -1;
            ReleaseAll();
            closeSettings = true; // give the whole screen to the layout editor
            PauseForEdit();
            Log.Message("[VirtualPad] layout edit on");
        }

        // Closing a dialog from inside its own draw callback is unsafe, so this
        // happens on the next tick.
        // Editing happens on a clean screen: every open window is closed first.
        static void CloseWindowsForEdit()
        {
            try
            {
                if (Find.WindowStack == null) return;
                IList<Window> ws = Find.WindowStack.Windows;
                int closed = 0;
                for (int i = ws.Count - 1; i >= 0; i--)
                {
                    Window w = ws[i];
                    if (w == null) continue;
                    try { w.Close(); closed++; } catch { }
                }
                Log.Message("[VirtualPad] windows closed for layout edit: " + closed);
            }
            catch (Exception e)
            {
                Log.Warning("[VirtualPad] close windows failed: " + e.Message);
            }
        }

        static TimeSpeed prevSpeed = TimeSpeed.Normal;
        static bool pausedByEdit;

        static void PauseForEdit()
        {
            try
            {
                if (Current.ProgramState != ProgramState.Playing) return;
                if (Find.TickManager == null) return;
                prevSpeed = Find.TickManager.CurTimeSpeed;
                Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
                pausedByEdit = true;
            }
            catch { }
        }

        static void ResumeAfterEdit()
        {
            try
            {
                if (!pausedByEdit) return;
                pausedByEdit = false;
                if (Find.TickManager != null) Find.TickManager.CurTimeSpeed = prevSpeed;
            }
            catch { }
        }

        public static void EndEdit()
        {
            Editing = false;
            editId = -1;
            editTarget = -2;
            ResumeAfterEdit();
            VirtualPadMod mod = LoadedModManager.GetMod<VirtualPadMod>();
            if (mod != null) mod.WriteSettings();
            Log.Message("[VirtualPad] layout saved");
        }

        public static Rect WindowDoneRect()
        {
            Rect r = LastWindowRect;
            if (r.width < 1f) return new Rect(-10000f, -10000f, 0f, 0f);
            return new Rect(r.xMax - 92f, r.y + 8f, 84f, 28f);
        }

        public static Rect BoundsOf(PadControl c, Vector2 center)
        {
            float rx = c.IsStick ? c.Radius : c.RadiusX;
            float ry = c.IsStick ? c.Radius : c.RadiusY;
            return new Rect(center.x - rx, center.y - ry, rx * 2f, ry * 2f);
        }

        public static Vector2 SnapCenter(Vector2 c, int self)
        {
            SnapX = false;
            SnapY = false;
            VirtualPadSettings s = St;
            if (s == null || !s.snap) return c;

            float d = Mathf.Max(0f, s.snapDist);
            List<PadControl> list = Controls;

            Rect rb;
            if (self >= 0 && self < list.Count) rb = BoundsOf(list[self], c);
            else rb = new Rect(c.x - 36f, c.y - 12f, 72f, 24f);

            float bestX = float.MaxValue, bestY = float.MaxValue;
            float dx = 0f, dy = 0f, lineX = 0f, lineY = 0f;

            for (int t = -1; t < list.Count; t++)
            {
                if (t == self) continue;
                Vector2 oc;
                Rect ob;
                if (t < 0)
                {
                    oc = ChipCenter;
                    Rect cr = ChipRect;
                    ob = cr;
                }
                else
                {
                    PadControl o = list[t];
                    if (o == null) continue;
                    oc = CenterOf(o);
                    ob = BoundsOf(o, oc);
                }

                if (s.snapCenter)
                {
                    float cx = oc.x - c.x;
                    if (Mathf.Abs(cx) <= d && Mathf.Abs(cx) < bestX) { bestX = Mathf.Abs(cx); dx = cx; lineX = oc.x; }
                    float cy = oc.y - c.y;
                    if (Mathf.Abs(cy) <= d && Mathf.Abs(cy) < bestY) { bestY = Mathf.Abs(cy); dy = cy; lineY = oc.y; }
                }

                if (s.snapEdges)
                {
                    float ex1 = ob.xMin - rb.xMin;
                    if (Mathf.Abs(ex1) <= d && Mathf.Abs(ex1) < bestX) { bestX = Mathf.Abs(ex1); dx = ex1; lineX = ob.xMin; }
                    float ex2 = ob.xMax - rb.xMax;
                    if (Mathf.Abs(ex2) <= d && Mathf.Abs(ex2) < bestX) { bestX = Mathf.Abs(ex2); dx = ex2; lineX = ob.xMax; }
                    float ey1 = ob.yMin - rb.yMin;
                    if (Mathf.Abs(ey1) <= d && Mathf.Abs(ey1) < bestY) { bestY = Mathf.Abs(ey1); dy = ey1; lineY = ob.yMin; }
                    float ey2 = ob.yMax - rb.yMax;
                    if (Mathf.Abs(ey2) <= d && Mathf.Abs(ey2) < bestY) { bestY = Mathf.Abs(ey2); dy = ey2; lineY = ob.yMax; }
                }
            }

            if (bestX < float.MaxValue) { c.x += dx; SnapX = true; SnapXVal = lineX; }
            if (bestY < float.MaxValue) { c.y += dy; SnapY = true; SnapYVal = lineY; }
            return c;
        }

        public static bool OverWindow(Vector2 p)
        {
            try { return Find.WindowStack != null && Find.WindowStack.GetWindowAt(p) != null; }
            catch { return false; }
        }

        static void SetCenter(int idx, Vector2 p)
        {
            VirtualPadSettings s = St;
            if (s == null) return;
            float nx = Mathf.Clamp01(p.x / Mathf.Max(1f, SW));
            float ny = Mathf.Clamp01(p.y / Mathf.Max(1f, SH));

            if (idx < 0)
            {
                s.chipNX = nx;
                s.chipNY = ny;
                return;
            }
            List<PadControl> list = Controls;
            if (idx >= list.Count) return;
            list[idx].nx = nx;
            list[idx].ny = ny;
        }

        static int HitControl(Vector2 p)
        {
            // The pad sits under game windows, so only the finger position matters:
            // touching a spot covered by a window belongs to that window, while the
            // visible part of a half-covered control still works.
            if (Overlay.PadHiddenAt(p)) return -2;

            List<PadControl> list = Controls;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                PadControl c = list[i];
                if (c == null) continue;
                Vector2 ctr = CenterOf(c);
                float rx = (c.IsStick ? c.Radius : c.RadiusX) + 10f;
                float ry = (c.IsStick ? c.Radius : c.RadiusY) + 10f;
                float dx = (p.x - ctr.x) / Mathf.Max(1f, rx);
                float dy = (p.y - ctr.y) / Mathf.Max(1f, ry);
                if (dx * dx + dy * dy <= 1f) return i;
            }
            return -2;
        }

        static bool EditTouch(int type, int id, Vector2 p)
        {
            if (type == 1)
            {
                SnapX = false; SnapY = false;
                if (ChipRect.Contains(p)) { chipId = id; chipStart = p; chipMoved = false; return true; }
                if (WindowDoneRect().Contains(p)) { doneId = id; return true; }

                int hit = HitControl(p);
                if (hit >= 0) { editId = id; editTarget = hit; editLast = p; return true; }
                return true;
            }

            if (id == doneId)
            {
                if (type >= 3) { doneId = -1; if (type == 3) EndEdit(); }
                return true;
            }
            if (id == chipId)
            {
                if (type == 2)
                {
                    SetCenter(-1, SnapCenter(ChipCenter + (p - chipStart), -1));
                    if ((p - chipStart).sqrMagnitude > 36f) chipMoved = true;
                    chipStart = p;
                }
                else if (type >= 3)
                {
                    chipId = -1;
                    SnapX = false; SnapY = false;
                    if (type == 3 && !chipMoved) EndEdit();
                }
                return true;
            }
            if (id == editId)
            {
                if (type == 2)
                {
                    List<PadControl> list = Controls;
                    if (editTarget >= 0 && editTarget < list.Count)
                    {
                        Vector2 c = CenterOf(list[editTarget]);
                        SetCenter(editTarget, SnapCenter(c + (p - editLast), editTarget));
                    }
                    editLast = p;
                }
                else if (type >= 3)
                {
                    editId = -1;
                    editTarget = -2;
                    SnapX = false; SnapY = false;
                }
                return true;
            }
            return true;
        }

        // ---- normal input ----------------------------------------------------

        static bool InCircle(Vector2 p, Vector2 c, float r)
        {
            return (p - c).sqrMagnitude <= r * r;
        }

        static int FreeSlot()
        {
            for (int i = 0; i < grabs.Length; i++)
                if (!grabs[i].used) return i;
            return -1;
        }

        static int SlotOf(int id)
        {
            for (int i = 0; i < grabs.Length; i++)
                if (grabs[i].used && grabs[i].id == id) return i;
            return -1;
        }

        public static bool Handle(int type, int id, Vector2 p)
        {
            if (Editing && UnityEngine.Time.frameCount >= editEnterFrame) return EditTouch(type, id, p);

            if (!On)
            {
                if (!Overlay.PadHiddenAt(p) && type == 1 && ChipRect.Contains(p))
                {
                    chipId = id;
                    return true;
                }
                if (id == chipId)
                {
                    if (type >= 3)
                    {
                        chipId = -1;
                        if (type == 3) Toggle();
                    }
                    return true;
                }
                return false;
            }

            if (type == 1) return OnDown(id, p);
            if (type == 2) return OnMove(id, p);
            return OnUp(id, type);
        }

        static bool OnDown(int id, Vector2 p)
        {
            // While the settings dialog is open the pad is invisible, so every
            // touch must behave as the trackpad; otherwise invisible buttons
            // would swallow taps meant for the dialog.
            if (!Overlay.PadHiddenAt(p) && ChipRect.Contains(p)) { chipId = id; return true; }

            int hit = HitControl(p);
            if (hit >= 0)
            {
                int slot = FreeSlot();
                if (slot < 0) return true;

                grabs[slot].used = true;
                grabs[slot].id = id;
                grabs[slot].ctrl = hit;
                grabs[slot].last = p;
                grabs[slot].start = p;
                grabs[slot].time = UnityEngine.Time.realtimeSinceStartup;
                grabs[slot].moved = false;

                PadControl c = Controls[hit];
                if (c.IsStick)
                {
                    stickCtrl = hit;
                    SetStick(c, p);
                }
                else if (c.IsMouseLeft)
                {
                    c.down = true;
                    if (lmbHolds++ == 0) Inject.Mouse(0, true);
                }
                else if (c.IsMouseRight)
                {
                    c.down = true;
                    if (rmbHolds++ == 0) Inject.Mouse(1, true);
                }
                else if (c.IsKey)
                {
                    c.down = true;
                    if (c.tap) Keymap.Tap(c.keyName);
                    else c.injected = Keymap.Press(c.keyName);
                }
                else if (c.IsZoom)
                {
                    // nextRepeat is used as the press time here: a short press is
                    // one step, a longer one zooms continuously without a jump.
                    c.down = true;
                    c.nextRepeat = UnityEngine.Time.realtimeSinceStartup;
                }
                return true;
            }

            int pad = FreeSlot();
            if (pad >= 0)
            {
                grabs[pad].used = true;
                grabs[pad].id = id;
                grabs[pad].ctrl = -2;
                grabs[pad].last = p;
                grabs[pad].start = p;
                grabs[pad].time = UnityEngine.Time.realtimeSinceStartup;
                grabs[pad].moved = false;
                grabs[pad].drag = false;

                // Double tap and hold: second press becomes a left-button drag,
                // the way cloud-gaming overlays drag scrollbars.
                if ((St == null || St.doubleDrag)
                    && UnityEngine.Time.realtimeSinceStartup - lastTapTime < 0.35f
                    && (p - lastTapPos).sqrMagnitude < 60f * 60f)
                {
                    grabs[pad].drag = true;
                    dragHeld = true;
                    lastTapTime = -10f;
                    Inject.Mouse(0, true);
                }
            }

            // The port may snap the hardware cursor to the touch point on press;
            // put it straight back where our trackpad thinks it is.
            if (CursorInit) Inject.Move(Cursor * Scale);
            return true;
        }

        static bool OnMove(int id, Vector2 p)
        {
            int slot = SlotOf(id);
            if (slot < 0) return true;

            int ctrl = grabs[slot].ctrl;
            Vector2 d = p - grabs[slot].last;
            grabs[slot].last = p;

            if (ctrl == -2)
            {
                grabs[slot].moved = true;

                if (TrackpadCount() >= 2 && (St == null || St.pinchZoom))
                {
                    // Two fingers on the trackpad: pinch to zoom, no cursor motion.
                    float dist = TrackpadDistance();
                    if (pinchDist > 0f && dist > 0f)
                    {
                        float f = dist / pinchDist;
                        ApplyZoom(St != null && St.pinchPhoto ? 1f / f : f);
                    }
                    pinchDist = dist;
                    return true;
                }

                if (d.sqrMagnitude > 0.000001f)
                {
                    Cursor += d * Sens();
                    ClampCursor();
                }
                if ((p - grabs[slot].start).sqrMagnitude > TapSlop * TapSlop) grabs[slot].moved = true;
                return true;
            }

            List<PadControl> list = Controls;
            if (ctrl < 0 || ctrl >= list.Count) return true;
            PadControl c = list[ctrl];

            if (c.IsStick)
            {
                SetStick(c, p);
            }
            else if (c.IsMouse && d.sqrMagnitude > 0.000001f)
            {
                Cursor += d * Sens();
                ClampCursor();
            }
            return true;
        }

        static bool OnUp(int id, int type)
        {
            int slot = SlotOf(id);
            if (slot < 0)
            {
                if (id == chipId)
                {
                    chipId = -1;
                    if (type == 3) Toggle();
                    return true;
                }
                return true;
            }

            int ctrl = grabs[slot].ctrl;
            float downTime = grabs[slot].time;
            bool moved = grabs[slot].moved;
            Vector2 last = grabs[slot].last;

            grabs[slot].used = false;
            grabs[slot].id = -1;
            grabs[slot].ctrl = -3;

            if (ctrl == -2)
            {
                if (TrackpadCount() < 2) ResetTwoFinger();

                bool wasDrag = grabs[slot].drag;
                if (wasDrag)
                {
                    grabs[slot].drag = false;
                    if (dragHeld) { dragHeld = false; Inject.Mouse(0, false); }
                    return true;
                }
                if (type == 3 && !moved && UnityEngine.Time.realtimeSinceStartup - downTime < TapSeconds
                    && (St == null || St.tapClicks))
                {
                    // A tap only clicks where the cursor already is; never move it
                    // to the finger position.
                    Inject.Move(Cursor * Scale);
                    Inject.Mouse(0, true);
                    clickReleaseFrame = UnityEngine.Time.frameCount + 1;
                    lastTapTime = UnityEngine.Time.realtimeSinceStartup;
                    lastTapPos = last;
                }
                return true;
            }

            List<PadControl> list = Controls;
            if (ctrl < 0 || ctrl >= list.Count) return true;
            PadControl c = list[ctrl];

            if (c.IsStick)
            {
                stickOffset = Vector2.zero;
                if (stickCtrl == ctrl) stickCtrl = -1;
            }
            else if (c.IsMouseLeft)
            {
                c.down = false;
                if (--lmbHolds <= 0) { lmbHolds = 0; Inject.Mouse(0, false); }
            }
            else if (c.IsMouseRight)
            {
                c.down = false;
                if (--rmbHolds <= 0) { rmbHolds = 0; Inject.Mouse(1, false); }
            }
            else if (c.IsKey)
            {
                c.down = false;
                if (c.injected)
                {
                    c.injected = false;
                    Keymap.Release(c.keyName);
                }
            }
            else if (c.IsZoom)
            {
                c.down = false;
                if (UnityEngine.Time.realtimeSinceStartup - c.nextRepeat < 0.18f)
                    ApplyZoom(ZoomFactor(c, 0.20f));
            }
            return true;
        }

        static void ApplyZoom(float mult)
        {
            if (WorldCameraPan.IsPlanetView()) WorldCameraPan.Zoom(mult);
            else CameraPan.Zoom(mult);
        }

        // Rate: about 6 notches per second at zoomSpeed 1 (each notch = 5%).
        // A tap uses a bigger slice so one press still feels responsive.
        static float ZoomFactor(PadControl c, float dt)
        {
            float sp = St != null ? Mathf.Clamp(St.zoomSpeed, 0.2f, 3f) : 1f;
            float dir = c.kind == (int)CtrlKind.ZoomIn ? 1f : -1f;
            return Mathf.Pow(1.05f, dir * 6f * sp * Mathf.Max(dt, 0.0001f));
        }

        static float pinchDist = -1f;
        static float lastTapTime = -10f;
        static Vector2 lastTapPos;
        static bool dragHeld;
        static int TrackpadCount()
        {
            int n = 0;
            for (int i = 0; i < grabs.Length; i++)
                if (grabs[i].used && grabs[i].ctrl == -2) n++;
            return n;
        }

        static float TrackpadDistance()
        {
            Vector2 a = Vector2.zero, b = Vector2.zero;
            int found = 0;
            for (int i = 0; i < grabs.Length && found < 2; i++)
            {
                if (!grabs[i].used || grabs[i].ctrl != -2) continue;
                if (found == 0) a = grabs[i].last; else b = grabs[i].last;
                found++;
            }
            return found < 2 ? -1f : (a - b).magnitude;
        }

        static void ResetTwoFinger()
        {
            pinchDist = -1f;
        }

        static void SetStick(PadControl c, Vector2 p)
        {
            Vector2 d = p - CenterOf(c);
            float m = d.magnitude;
            float r = c.Radius;
            stickOffset = m > r ? d * (r / m) : d;
        }

        static void ClampCursor()
        {
            float maxX = SW > 1f ? SW : 1f;
            float maxY = SH > 1f ? SH : 1f;
            Cursor.x = Mathf.Clamp(Cursor.x, 0f, maxX);
            Cursor.y = Mathf.Clamp(Cursor.y, 0f, maxY);
        }

        public static void ReleaseAll()
        {
            List<PadControl> list = Controls;
            for (int i = 0; i < list.Count; i++)
            {
                PadControl c = list[i];
                if (c == null) continue;
                if (c.IsMouseLeft && c.down) { c.down = false; }
                if (c.IsMouseRight && c.down) { c.down = false; }
                if (c.IsKey)
                {
                    if (c.injected) { c.injected = false; Keymap.Release(c.keyName); }
                    c.down = false;
                }
                if (c.IsZoom) c.down = false;
                if (c.IsStick) c.down = false;
            }
            if (dragHeld) { dragHeld = false; Inject.Mouse(0, false); }
            if (lmbHolds > 0) { lmbHolds = 0; Inject.Mouse(0, false); }
            if (rmbHolds > 0) { rmbHolds = 0; Inject.Mouse(1, false); }
            if (clickReleaseFrame >= 0) { Inject.Mouse(0, false); clickReleaseFrame = -1; }
            stickOffset = Vector2.zero;
            stickCtrl = -1;
            for (int i = 0; i < grabs.Length; i++)
            {
                grabs[i].used = false;
                grabs[i].id = -1;
                grabs[i].ctrl = -3;
            }
        }

        // ---- per frame -------------------------------------------------------

        static int lastTickFrame = -1;
        static bool dumped;
        static bool closeSettings;

        public static void Tick()
        {
            try
            {
                if (lastTickFrame == UnityEngine.Time.frameCount) return;
                lastTickFrame = UnityEngine.Time.frameCount;

                Keymap.Tick();

                if (closeSettings)
                {
                    closeSettings = false;
                    CloseWindowsForEdit();
                }

                if (!Bootstrap.Ready)
                {
                    if (!Bootstrap.BindFailed && (UnityEngine.Time.frameCount & 31) == 0)
                        Bootstrap.TryBind();

                    if (!dumped && UnityEngine.Time.realtimeSinceStartup > 10f)
                    {
                        dumped = true;
                        Log.Message("[VirtualPad] still unbound. port assemblies: " + PortAssemblies());
                    }
                    if (!Bootstrap.Ready) return;
                }

                if (Editing)
                {
                    ReleaseAll();
                    return;
                }

                if (!On) return;
                if (SW < 1f || SH < 1f) return;

                if (!CursorInit)
                {
                    Cursor = new Vector2(SW * 0.5f, SH * 0.55f);
                    CursorInit = true;
                }

                if (stickCtrl >= 0)
                {
                    List<PadControl> list = Controls;
                    if (stickCtrl < list.Count)
                    {
                        PadControl c = list[stickCtrl];
                        float r = c.Radius;
                        float m = stickOffset.magnitude;
                        float dead = r * StickDeadZone;
                        if (m > dead && r > dead)
                        {
                            float k = (m - dead) / (r - dead);
                            Vector2 dir = new Vector2(stickOffset.x, -stickOffset.y) / r;
                            bool shift = CameraPan.ShiftHeldPublic();
                            int mode = St != null ? St.panMode : 3;
                            bool prop;
                            if (mode == 0) prop = false;
                            else if (mode == 1) prop = shift;
                            else if (mode == 2) prop = !shift;
                            else prop = true;
                            bool mixed = mode == 1 || mode == 2;
                            float boost = (!mixed && shift && St != null) ? St.shiftBoost : 1f;

                            if (WorldCameraPan.IsPlanetView())
                                WorldCameraPan.Pan(dir * (k * k), UnityEngine.Time.deltaTime,
                                    St == null || St.worldProportional, boost);
                            else
                                CameraPan.Pan(dir * (k * k), UnityEngine.Time.deltaTime, prop, boost);
                        }
                    }
                }

                // Smooth zoom: every frame while held, scaled by frame time.
                List<PadControl> all = Controls;
                for (int i = 0; i < all.Count; i++)
                {
                    PadControl zc = all[i];
                    if (zc == null || !zc.IsZoom || !zc.down) continue;
                    if (UnityEngine.Time.realtimeSinceStartup - zc.nextRepeat < 0.18f) continue;
                    ApplyZoom(ZoomFactor(zc, UnityEngine.Time.deltaTime));
                }

                if (clickReleaseFrame >= 0 && UnityEngine.Time.frameCount >= clickReleaseFrame)
                {
                    Inject.Mouse(0, false);
                    clickReleaseFrame = -1;
                }

                Inject.Move(Cursor * Scale);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[VirtualPad] tick failed: " + e, 712302);
            }
        }

        static string PortAssemblies()
        {
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    string n = null;
                    try { n = all[i].GetName().Name; } catch { }
                    if (n != null && n.IndexOf("Port", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (sb.Length > 0) sb.Append(", ");
                        sb.Append(n);
                    }
                }
                return sb.Length == 0 ? "(none)" : sb.ToString();
            }
            catch { return "(error)"; }
        }

        public static void Toggle()
        {
            On = !On;
            if (On)
            {
                if (!CursorInit)
                {
                    Cursor = new Vector2(SW * 0.5f, SH * 0.55f);
                    CursorInit = true;
                }
                SetPortOverlay(false);
                PortMode.SetMouse(true);
            }
            else
            {
                chipId = -1;
                ReleaseAll();
                SetPortOverlay(true);
                PortMode.SetMouse(false);
            }
            Log.Message("[VirtualPad] mouse mode " + (On ? "ON" : "OFF"));
        }

        static void SetPortOverlay(bool visible)
        {
            try
            {
                Type kw = AccessTools.TypeByName("PortMobile.KeyWheel");
                Type mb = AccessTools.TypeByName("PortMobile.MouseButtons");
                FieldInfo f1 = kw == null ? null : kw.GetField("enabled", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                FieldInfo f2 = mb == null ? null : mb.GetField("enabled", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (!overlaySaved)
                {
                    if (f1 != null) keyWheelWas = (bool)f1.GetValue(null);
                    if (f2 != null) mouseButtonsWas = (bool)f2.GetValue(null);
                    overlaySaved = true;
                }
                if (f1 != null) f1.SetValue(null, visible ? keyWheelWas : false);
                if (f2 != null) f2.SetValue(null, visible ? mouseButtonsWas : false);
            }
            catch (Exception e)
            {
                Log.Warning("[VirtualPad] could not toggle port overlay: " + e.Message);
            }
        }
    }
}
