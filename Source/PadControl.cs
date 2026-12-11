using System;
using UnityEngine;
using Verse;

namespace VirtualPad
{
    public enum CtrlKind
    {
        Stick = 0,
        MouseLeft = 1,
        MouseRight = 2,
        Key = 3,
        ZoomIn = 4,
        ZoomOut = 5
    }

    // One on-screen control. Position is normalized (0..1) so the layout follows
    // screen size and UI scale; scale multiplies the kind's base radius.
    public class PadControl : IExposable
    {
        public string id = "";
        public int kind = (int)CtrlKind.Key;
        public string label = "";
        public float nx = 0.5f;
        public float ny = 0.5f;
        public float scale = 1f;
        public float wScale = 1f;   // width multiplier (buttons only)
        public float hScale = 1f;   // height multiplier

        // Key controls: UnityEngine KeyCode name (it also accepts int32 value).
        public string keyName = "Escape";
        public bool tap = true;

        // Look: 0 square, 1 round, 2 rounded corners; tint index into Overlay.Palette.
        public int style;
        public int tint;
        public float sides = 4f;   // polygon corners when style == 3

        // Custom colour (0..255 each), used when customColor is on.
        public bool customColor;
        public float cr = 38f, cg = 87f, cb = 153f, ca = 140f;

        // Joystick knob colour (separate from the base).
        public int knobTint;
        public bool knobCustom;
        public float kcr = 255f, kcg = 255f, kcb = 255f, kca = 61f;

        // Outline (border) colour and width.
        public bool borderOn;
        public float borderW = 2f;
        public float borderR = 255f, borderG = 255f, borderB = 255f, borderA = 200f;
        public float rot; // polygon rotation in degrees

        // Snapshot taken when the control is created; "restore default" uses it.
        public string defLabel = "";
        public bool defTap = true;
        public int defStyle;
        public int defTint;
        public float defSides = 4f;
        public float defW = 1f;
        public float defH = 1f;
        public bool defCustomColor;
        public float defCr = 38f, defCg = 87f, defCb = 153f, defCa = 140f;
        public int defKnobTint;
        public bool defKnobCustom;
        public float defKcr = 255f, defKcg = 255f, defKcb = 255f, defKca = 61f;
        public bool defBorderOn;
        public float defBorderW = 2f;
        public float defBorderR = 255f, defBorderG = 255f, defBorderB = 255f, defBorderA = 200f;
        public float defRot;

        public float defNX = 0.5f;
        public float defNY = 0.5f;
        public float defScale = 1f;
        public string defKeyName = "Escape";

        // Runtime state only, never saved.
        public bool down;
        public bool injected;
        public float nextRepeat;

        public CtrlKind Kind { get { return (CtrlKind)kind; } }
        public bool IsStick { get { return kind == (int)CtrlKind.Stick; } }
        public bool IsKey { get { return kind == (int)CtrlKind.Key; } }
        public bool IsMouseLeft { get { return kind == (int)CtrlKind.MouseLeft; } }
        public bool IsMouseRight { get { return kind == (int)CtrlKind.MouseRight; } }
        public bool IsMouse { get { return IsMouseLeft || IsMouseRight; } }
        public bool IsZoom { get { return kind == (int)CtrlKind.ZoomIn || kind == (int)CtrlKind.ZoomOut; } }

        public float BaseRadius { get { return IsStick ? 78f : 40f; } }
        public float Radius { get { return BaseRadius * Mathf.Max(0.2f, scale); } }
        public float RadiusX { get { return Radius * Mathf.Max(0.2f, wScale); } }
        public float RadiusY { get { return Radius * Mathf.Max(0.2f, hScale); } }

        public string Text
        {
            get
            {
                if (!string.IsNullOrEmpty(label)) return label;
                if (IsStick) return "VIEW";
                if (IsMouseLeft) return "LMB";
                if (IsMouseRight) return "RMB";
                if (kind == (int)CtrlKind.ZoomIn) return "ZOOM+";
                if (kind == (int)CtrlKind.ZoomOut) return "ZOOM-";
                return Keymap.ShortName(keyName);
            }
        }

        public string KindName
        {
            get
            {
                if (IsStick) return "VPKindStick".Translate();
                if (IsMouseLeft) return "VPKindMouseL".Translate();
                if (IsMouseRight) return "VPKindMouseR".Translate();
                if (kind == (int)CtrlKind.ZoomIn) return "VPKindZoomIn".Translate();
                if (kind == (int)CtrlKind.ZoomOut) return "VPKindZoomOut".Translate();
                return "VPKindKey".Translate();
            }
        }

        // Key label shown in the settings list; sticks/buttons show their own text.
        public string ListText
        {
            get { return Text + "  (" + KindName + ")"; }
        }

        public void CaptureDefaults()
        {
            defLabel = label;
            defTap = tap;
            defStyle = style;
            defTint = tint;
            defSides = sides;
            defW = wScale;
            defH = hScale;
            defCustomColor = customColor;
            defCr = cr; defCg = cg; defCb = cb; defCa = ca;
            defKnobTint = knobTint;
            defKnobCustom = knobCustom;
            defKcr = kcr; defKcg = kcg; defKcb = kcb; defKca = kca;
            defBorderOn = borderOn;
            defBorderW = borderW;
            defBorderR = borderR; defBorderG = borderG; defBorderB = borderB; defBorderA = borderA;
            defRot = rot;
            defNX = nx;
            defNY = ny;
            defScale = scale;
            defKeyName = keyName;
        }

        public void RestoreDefaults()
        {
            label = defLabel;
            tap = defTap;
            style = defStyle;
            tint = defTint;
            sides = defSides;
            wScale = defW;
            hScale = defH;
            customColor = defCustomColor;
            cr = defCr; cg = defCg; cb = defCb; ca = defCa;
            knobTint = defKnobTint;
            knobCustom = defKnobCustom;
            kcr = defKcr; kcg = defKcg; kcb = defKcb; kca = defKca;
            borderOn = defBorderOn;
            borderW = defBorderW;
            borderR = defBorderR; borderG = defBorderG; borderB = defBorderB; borderA = defBorderA;
            rot = defRot;
            nx = defNX;
            ny = defNY;
            scale = defScale;
            keyName = defKeyName;
        }

        public PadControl Copy()
        {
            PadControl c = new PadControl();
            c.id = id;
            c.kind = kind;
            c.label = label;
            c.nx = nx;
            c.ny = ny;
            c.scale = scale;
            c.wScale = wScale;
            c.hScale = hScale;
            c.keyName = keyName;
            c.tap = tap;
            c.style = style;
            c.tint = tint;
            c.sides = sides;
            c.defLabel = defLabel;
            c.defTap = defTap;
            c.defStyle = defStyle;
            c.defTint = defTint;
            c.defSides = defSides;
            c.defW = defW;
            c.defH = defH;
            c.defCustomColor = defCustomColor;
            c.defCr = defCr; c.defCg = defCg; c.defCb = defCb; c.defCa = defCa;
            c.customColor = customColor;
            c.cr = cr; c.cg = cg; c.cb = cb; c.ca = ca;
            c.knobTint = knobTint;
            c.knobCustom = knobCustom;
            c.kcr = kcr; c.kcg = kcg; c.kcb = kcb; c.kca = kca;
            c.borderOn = borderOn; c.borderW = borderW;
            c.borderR = borderR; c.borderG = borderG; c.borderB = borderB; c.borderA = borderA;
            c.rot = rot;
            c.defBorderOn = defBorderOn; c.defBorderW = defBorderW;
            c.defBorderR = defBorderR; c.defBorderG = defBorderG; c.defBorderB = defBorderB; c.defBorderA = defBorderA;
            c.defRot = defRot;
            c.defKnobTint = defKnobTint;
            c.defKnobCustom = defKnobCustom;
            c.defKcr = defKcr; c.defKcg = defKcg; c.defKcb = defKcb; c.defKca = defKca;
            c.defNX = defNX;
            c.defNY = defNY;
            c.defScale = defScale;
            c.defKeyName = defKeyName;
            return c;
        }

        public void CopyFrom(PadControl o)
        {
            if (o == null) return;
            id = o.id;
            kind = o.kind;
            label = o.label;
            nx = o.nx;
            ny = o.ny;
            scale = o.scale;
            wScale = o.wScale;
            hScale = o.hScale;
            keyName = o.keyName;
            tap = o.tap;
            style = o.style;
            tint = o.tint;
            sides = o.sides;
            defLabel = o.defLabel;
            defTap = o.defTap;
            defStyle = o.defStyle;
            defTint = o.defTint;
            defSides = o.defSides;
            defW = o.defW;
            defH = o.defH;
            defCustomColor = o.defCustomColor;
            defCr = o.defCr; defCg = o.defCg; defCb = o.defCb; defCa = o.defCa;
            customColor = o.customColor;
            cr = o.cr; cg = o.cg; cb = o.cb; ca = o.ca;
            knobTint = o.knobTint;
            knobCustom = o.knobCustom;
            kcr = o.kcr; kcg = o.kcg; kcb = o.kcb; kca = o.kca;
            borderOn = o.borderOn; borderW = o.borderW;
            borderR = o.borderR; borderG = o.borderG; borderB = o.borderB; borderA = o.borderA;
            rot = o.rot;
            defBorderOn = o.defBorderOn; defBorderW = o.defBorderW;
            defBorderR = o.defBorderR; defBorderG = o.defBorderG; defBorderB = o.defBorderB; defBorderA = o.defBorderA;
            defRot = o.defRot;
            defKnobTint = o.defKnobTint;
            defKnobCustom = o.defKnobCustom;
            defKcr = o.defKcr; defKcg = o.defKcg; defKcb = o.defKcb; defKca = o.defKca;
            defNX = o.defNX;
            defNY = o.defNY;
            defScale = o.defScale;
            defKeyName = o.defKeyName;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", "");
            Scribe_Values.Look(ref kind, "kind", 3);
            Scribe_Values.Look(ref label, "label", "");
            Scribe_Values.Look(ref nx, "nx", 0.5f);
            Scribe_Values.Look(ref ny, "ny", 0.5f);
            Scribe_Values.Look(ref scale, "scale", 1f);
            Scribe_Values.Look(ref wScale, "wScale", 1f);
            Scribe_Values.Look(ref hScale, "hScale", 1f);
            Scribe_Values.Look(ref keyName, "key", "Escape");
            Scribe_Values.Look(ref tap, "tap", true);
            Scribe_Values.Look(ref style, "style", 0);
            Scribe_Values.Look(ref tint, "tint", 0);
            Scribe_Values.Look(ref sides, "sides", 4f);
            Scribe_Values.Look(ref defLabel, "defLabel", "");
            Scribe_Values.Look(ref defTap, "defTap", true);
            Scribe_Values.Look(ref defStyle, "defStyle", 0);
            Scribe_Values.Look(ref defTint, "defTint", 0);
            Scribe_Values.Look(ref defSides, "defSides", 4f);
            Scribe_Values.Look(ref defW, "defW", 1f);
            Scribe_Values.Look(ref defH, "defH", 1f);
            Scribe_Values.Look(ref defCustomColor, "defCustomColor", false);
            Scribe_Values.Look(ref defCr, "defCr", 38f);
            Scribe_Values.Look(ref defCg, "defCg", 87f);
            Scribe_Values.Look(ref defCb, "defCb", 153f);
            Scribe_Values.Look(ref defCa, "defCa", 140f);
            Scribe_Values.Look(ref customColor, "customColor", false);
            Scribe_Values.Look(ref cr, "cr", 38f);
            Scribe_Values.Look(ref cg, "cg", 87f);
            Scribe_Values.Look(ref cb, "cb", 153f);
            Scribe_Values.Look(ref ca, "ca", 140f);
            Scribe_Values.Look(ref knobTint, "knobTint", 0);
            Scribe_Values.Look(ref knobCustom, "knobCustom", false);
            Scribe_Values.Look(ref kcr, "kcr", 255f);
            Scribe_Values.Look(ref kcg, "kcg", 255f);
            Scribe_Values.Look(ref kcb, "kcb", 255f);
            Scribe_Values.Look(ref kca, "kca", 61f);
            Scribe_Values.Look(ref defKnobTint, "defKnobTint", 0);
            Scribe_Values.Look(ref defKnobCustom, "defKnobCustom", false);
            Scribe_Values.Look(ref defKcr, "defKcr", 255f);
            Scribe_Values.Look(ref defKcg, "defKcg", 255f);
            Scribe_Values.Look(ref defKcb, "defKcb", 255f);
            Scribe_Values.Look(ref defKca, "defKca", 61f);
            Scribe_Values.Look(ref borderOn, "borderOn", false);
            Scribe_Values.Look(ref borderW, "borderW", 2f);
            Scribe_Values.Look(ref borderR, "borderR", 255f);
            Scribe_Values.Look(ref borderG, "borderG", 255f);
            Scribe_Values.Look(ref borderB, "borderB", 255f);
            Scribe_Values.Look(ref borderA, "borderA", 200f);
            Scribe_Values.Look(ref rot, "rot", 0f);
            Scribe_Values.Look(ref defBorderOn, "defBorderOn", false);
            Scribe_Values.Look(ref defBorderW, "defBorderW", 2f);
            Scribe_Values.Look(ref defBorderR, "defBorderR", 255f);
            Scribe_Values.Look(ref defBorderG, "defBorderG", 255f);
            Scribe_Values.Look(ref defBorderB, "defBorderB", 255f);
            Scribe_Values.Look(ref defBorderA, "defBorderA", 200f);
            Scribe_Values.Look(ref defRot, "defRot", 0f);
            Scribe_Values.Look(ref defNX, "defNX", 0.5f);
            Scribe_Values.Look(ref defNY, "defNY", 0.5f);
            Scribe_Values.Look(ref defScale, "defScale", 1f);
            Scribe_Values.Look(ref defKeyName, "defKey", "Escape");
        }

        public static PadControl Make(CtrlKind k, string cid, string key, float nx, float ny, float scale)
        {
            PadControl c = new PadControl();
            c.id = cid;
            c.kind = (int)k;
            c.keyName = string.IsNullOrEmpty(key) ? "Escape" : key;
            c.nx = nx;
            c.ny = ny;
            c.scale = scale;
            c.CaptureDefaults();
            return c;
        }
    }
}
