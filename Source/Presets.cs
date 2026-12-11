using System;
using System.Collections.Generic;
using Verse;

namespace VirtualPad
{
    public class Preset
    {
        public string nameKey;
        public List<PadControl> controls;

        public Preset(string nameKey, List<PadControl> controls)
        {
            this.nameKey = nameKey;
            this.controls = controls;
        }

        public string Name { get { return nameKey.Translate(); } }
    }

    // Ready-made key layouts, modelled after a mobile cloud-gaming overlay.
    public static class Presets
    {
        static int seq;
        static Preset[] all;

        public static Preset[] All
        {
            get
            {
                if (all == null) all = Build();
                return all;
            }
        }

        static PadControl Make(CtrlKind k, string label, string key, float nx, float ny, float sc, bool tap)
        {
            seq++;
            PadControl c = PadControl.Make(k, "p" + seq, key, nx, ny, sc);
            c.label = label;
            c.tap = tap;
            c.CaptureDefaults();
            return c;
        }

        static PadControl Key(string key, string label, float nx, float ny, float sc)
        {
            return Make(CtrlKind.Key, label, key, nx, ny, sc, true);
        }

        static PadControl Hold(string key, string label, float nx, float ny, float sc)
        {
            return Make(CtrlKind.Key, label, key, nx, ny, sc, false);
        }

        static PadControl Mouse(CtrlKind k, string label, float nx, float ny, float sc)
        {
            return Make(k, label, "", nx, ny, sc, true);
        }

        static PadControl Zoom(CtrlKind k, string label, float nx, float ny, float sc)
        {
            return Make(k, label, "", nx, ny, sc, true);
        }

        static PadControl Stick(float nx, float ny, float sc)
        {
            return Make(CtrlKind.Stick, "", "", nx, ny, sc, true);
        }

        static Preset[] Build()
        {
            // Layout A: the cloud app's stock layout (stick bottom-left).
            List<PadControl> a = new List<PadControl>();
            a.Add(Stick(0.158f, 0.735f, 1.50f));
            a.Add(Key("Escape", "Esc\n取消", 0.078f, 0.128f, 1.0f));
            a.Add(Hold("LeftAlt", "alt\n查看矿物", 0.202f, 0.146f, 1.0f));
            a.Add(Key("Q", "Q\n左旋转", 0.078f, 0.393f, 1.0f));
            a.Add(Key("E", "E\n右旋转", 0.202f, 0.393f, 1.0f));
            a.Add(Hold("LeftShift", "排序\nShift", 0.328f, 0.393f, 1.0f));
            a.Add(Zoom(CtrlKind.ZoomIn, "拉近\n镜头", 0.328f, 0.632f, 1.0f));
            a.Add(Zoom(CtrlKind.ZoomOut, "拉远\n镜头", 0.328f, 0.797f, 1.0f));
            a.Add(Mouse(CtrlKind.MouseLeft, "左键", 0.761f, 0.444f, 1.0f));
            a.Add(Mouse(CtrlKind.MouseRight, "右键", 0.836f, 0.444f, 1.0f));
            a.Add(Key("X", "X\n拆除", 0.761f, 0.251f, 1.0f));
            a.Add(Key("F", "F\n物品", 0.836f, 0.251f, 1.0f));
            a.Add(Key("R", "R", 0.914f, 0.251f, 1.0f));
            a.Add(Key("Return", "Enter\n接受", 0.914f, 0.444f, 1.0f));
            a.Add(Key("C", "C\n取消", 0.914f, 0.604f, 1.0f));
            a.Add(Key("Space", "Space\n暂停", 0.497f, 0.883f, 1.70f));

            // Layout B: the custom layout with the stick bottom-right and a
            // left-hand key column (1/2/3/R cluster at the top right).
            List<PadControl> b = new List<PadControl>();
            b.Add(Stick(0.838f, 0.729f, 1.60f));
            b.Add(Key("Escape", "Esc\n取消", 0.078f, 0.128f, 1.0f));
            b.Add(Zoom(CtrlKind.ZoomOut, "拉远\n镜头", 0.078f, 0.305f, 1.0f));
            b.Add(Zoom(CtrlKind.ZoomIn, "拉近\n镜头", 0.078f, 0.481f, 1.0f));
            b.Add(Mouse(CtrlKind.MouseLeft, "左键", 0.078f, 0.649f, 1.0f));
            b.Add(Mouse(CtrlKind.MouseRight, "右键", 0.078f, 0.797f, 1.0f));
            b.Add(Hold("LeftAlt", "alt\n查看矿物", 0.168f, 0.492f, 1.0f));
            b.Add(Key("Q", "Q\n左旋转", 0.168f, 0.649f, 1.0f));
            b.Add(Hold("LeftShift", "排序\nShift", 0.234f, 0.649f, 1.0f));
            b.Add(Key("E", "E\n右旋转", 0.168f, 0.797f, 1.0f));
            b.Add(Key("F", "F\n物品", 0.234f, 0.797f, 1.0f));
            b.Add(Key("Alpha1", "1", 0.875f, 0.160f, 1.0f));
            b.Add(Key("Alpha2", "2", 0.948f, 0.160f, 1.0f));
            b.Add(Key("R", "R", 0.875f, 0.291f, 1.0f));
            b.Add(Key("Alpha3", "3", 0.948f, 0.291f, 1.0f));
            b.Add(Key("Return", "Enter\n接受", 0.778f, 0.478f, 1.0f));
            b.Add(Key("Space", "Space\n暂停", 0.917f, 0.478f, 1.25f));

            return new Preset[]
            {
                new Preset("VPPostCustom", a),
                new Preset("VPPostClassic", b)
            };
        }

        public static List<PadControl> Clone(List<PadControl> src)
        {
            List<PadControl> outList = new List<PadControl>();
            for (int i = 0; i < src.Count; i++)
                if (src[i] != null) outList.Add(src[i].Copy());
            return outList;
        }

        public static void Apply(Preset p, VirtualPadSettings s)
        {
            if (p == null || s == null) return;
            s.controls = Clone(p.controls);
            s.listMigrated = true;
        }
    }
}
