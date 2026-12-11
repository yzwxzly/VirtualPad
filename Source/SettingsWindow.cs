using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace VirtualPad
{
    public static class SettingsWindow
    {
        static int tab;          // 0 speeds, 1 controls, 2 layout
        static int sel;          // selected control index
        static bool pickingKey;
        static string keyBuf = "";
        static Vector2 scroll;

        static string bufSens, bufPan, bufBoost, bufZoom, bufCells, bufChip, bufChipX, bufChipY, bufSnap, bufScale, bufCalX, bufCalY, bufW, bufH, bufR, bufG, bufB, bufA, bufSides, bufKR, bufKG, bufKB, bufKA, bufBW, bufBR, bufBG, bufBB, bufBA, bufRot, bufChipW, bufChipH, bufChipA, bufTR, bufTG, bufTB, bufTA;
        static int bufScaleFor = -99;
        static string profileName = "";
        static string profileMsg;
        static float profileMsgAt = -10f;
        static bool msgBad = true;

        static void Row(Listing_Standard list, string label, ref float value, ref string buffer,
            float min, float max, float step)
        {
            Rect r = list.GetRect(28f);
            Widgets.Label(new Rect(r.x, r.y + 4f, 150f, r.height), label);

            Rect minus = new Rect(r.x + 155f, r.y + 2f, 34f, 24f);
            if (Widgets.ButtonText(minus, "-"))
            {
                value = Mathf.Max(min, value - step);
                buffer = value.ToString("F2");
            }

            Rect slider = new Rect(r.x + 195f, r.y + 8f, Mathf.Max(80f, r.width - 195f - 34f - 86f - 34f - 18f), 16f);
            float beforeDrag = value;
            value = Widgets.HorizontalSlider(slider, value, min, max);
            // Keep the number box in sync while the slider is dragged, without
            // overwriting what the player is typing.
            if (Mathf.Abs(beforeDrag - value) > 0.00001f) buffer = value.ToString("F2");

            Rect field = new Rect(slider.xMax + 6f, r.y + 2f, 84f, 24f);
            Widgets.TextFieldNumeric(field, ref value, ref buffer, min, max);

            Rect plus = new Rect(field.xMax + 6f, r.y + 2f, 34f, 24f);
            if (Widgets.ButtonText(plus, "+"))
            {
                value = Mathf.Min(max, value + step);
                buffer = value.ToString("F2");
            }
        }

        static void TabButton(ref Rect r, int id, string label)
        {
            Rect b = new Rect(r.x, r.y, 110f, 28f);
            Color old = GUI.color;
            if (tab == id) GUI.color = new Color(0.55f, 0.8f, 1f);
            if (Widgets.ButtonText(b, label))
            {
                tab = id;
                pickingKey = false;
                scroll = Vector2.zero;
            }
            GUI.color = old;
            r.x += 116f;
        }

        // CheckboxLabeled puts the box at the far right of the given rect in this
        // build, so a full-width rect leaves the text and box far apart. Size the
        // rect to the text instead.
        static Rect CheckRect(Listing_Standard list, string label, float h)
        {
            Rect r = list.GetRect(h);
            float w = Text.CalcSize(label).x + 40f;
            r.width = Mathf.Min(r.width, w);
            return r;
        }

        static void Msg(string text, bool bad)
        {
            profileMsg = text;
            profileMsgAt = Time.realtimeSinceStartup;
            msgBad = bad;
        }

        public static void Draw(Rect inRect)
        {
            VirtualPadSettings s = VirtualPadMod.Settings;
            if (s == null) return;
            s.EnsureControls();

            if (bufSens == null) bufSens = s.sensitivity.ToString("F2");
            if (bufPan == null) bufPan = s.panFactor.ToString("F2");
            if (bufBoost == null) bufBoost = s.shiftBoost.ToString("F2");
            if (bufZoom == null) bufZoom = s.zoomSpeed.ToString("F2");
            if (bufCells == null) bufCells = s.panCells.ToString("F1");
            if (bufChip == null) bufChip = s.chipScale.ToString("F2");
            if (bufChipX == null) bufChipX = s.chipNX.ToString("F2");
            if (bufChipY == null) bufChipY = s.chipNY.ToString("F2");
            if (bufCalX == null) bufCalX = s.winCalX.ToString("F0");
            if (bufCalY == null) bufCalY = s.winCalY.ToString("F0");
            if (bufSnap == null) bufSnap = s.snapDist.ToString("F1");

            // Header is laid out by hand: Listing_Standard.CurHeight is relative to
            // the listing rect in this build, which made the tabs overlap the body.
            float y = inRect.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 30f), "Virtual Pad " + Bootstrap.Version);
            Text.Font = GameFont.Small;
            y += 34f;

            Rect tabs = new Rect(inRect.x, y, 0f, 28f);
            TabButton(ref tabs, 0, "VPTabSpeed".Translate());
            TabButton(ref tabs, 1, "VPTabCtrl".Translate());
            TabButton(ref tabs, 2, "VPTabLayout".Translate());
            y += 34f;

            // Scrollable body: the control list can grow past the pane.
            float top = y;
            float h = Mathf.Max(120f, inRect.yMax - top - 4f);
            Rect outer = new Rect(inRect.x, top, inRect.width, h);
            float vh = tab == 0 ? 360f : (tab == 1 ? 1500f : 1100f);
            Rect view = new Rect(0f, 0f, Mathf.Max(120f, inRect.width - 20f), vh);

            Widgets.BeginScrollView(outer, ref scroll, view);

            Listing_Standard list = new Listing_Standard();
            list.Begin(view);
            if (tab == 0) DrawSpeeds(list, s);
            else if (tab == 1) DrawControls(list, s);
            else DrawLayout(list, s);
            list.End();

            Widgets.EndScrollView();
        }

        static void DrawSpeeds(Listing_Standard list, VirtualPadSettings s)
        {
            Row(list, "VPSens".Translate(), ref s.sensitivity, ref bufSens, 0.3f, 3f, 0.05f);
            Row(list, "VPShift".Translate(), ref s.shiftBoost, ref bufBoost, 1f, 4f, 0.1f);

            string[] modeNames = { "VPPanMode0".Translate(), "VPPanMode1".Translate(), "VPPanMode2".Translate(), "VPPanMode3".Translate() };
            if (s.panMode < 0 || s.panMode > 3) s.panMode = 3;
            Rect mr = list.GetRect(30f);
            if (Widgets.ButtonText(new Rect(mr.x, mr.y + 2f, 360f, 26f),
                "VPPanMode".Translate() + ": " + modeNames[s.panMode]))
                s.panMode = (s.panMode + 1) % 4;

            Row(list, "VPPan".Translate(), ref s.panFactor, ref bufPan, 0.2f, 4f, 0.1f);
            Row(list, "VPPanCells".Translate(), ref s.panCells, ref bufCells, 1f, 360f, 1f);
            Widgets.CheckboxLabeled(CheckRect(list, "VPWorldProp".Translate(), 24f), "VPWorldProp".Translate(), ref s.worldProportional);
            Row(list, "VPZoom".Translate(), ref s.zoomSpeed, ref bufZoom, 0.2f, 3f, 0.05f);

            list.Gap(10f);
            Rect b = list.GetRect(30f);
            if (Widgets.ButtonText(new Rect(b.x, b.y, 140f, 28f), "VPReset".Translate()))
            {
                s.sensitivity = 1.15f;
                s.panFactor = 1.8f;
                s.shiftBoost = 2f;
                s.zoomSpeed = 1f;
                bufSens = "1.15"; bufPan = "1.80"; bufBoost = "2.00"; bufZoom = "1.00";
            }

            list.Gap(10f);
            list.Label("VPNote".Translate());
        }

        static void DrawControls(Listing_Standard list, VirtualPadSettings s)
        {
            List<PadControl> cs = s.controls;
            if (sel >= cs.Count) sel = cs.Count - 1;
            if (sel < 0) sel = 0;

            // Status chip size stays at the top so it can never be pushed out of view.
            Row(list, "VPChipSize".Translate(), ref s.chipScale, ref bufChip, 0.6f, 2.2f, 0.05f);
            Row(list, "VPFieldX".Translate(), ref s.chipNX, ref bufChipX, 0f, 1f, 0.01f);
            Row(list, "VPFieldY".Translate(), ref s.chipNY, ref bufChipY, 0f, 1f, 0.01f);
            Row(list, "VPChipW".Translate(), ref s.chipW, ref bufChipW, 0.3f, 3f, 0.05f);
            Row(list, "VPChipH".Translate(), ref s.chipH, ref bufChipH, 0.3f, 3f, 0.05f);
            Row(list, "VPChipAlpha".Translate(), ref s.chipAlpha, ref bufChipA, 0f, 1f, 0.05f);

            Rect tcr2 = list.GetRect(28f);
            if (Widgets.ButtonText(new Rect(tcr2.x, tcr2.y + 2f, 230f, 24f),
                "VPTextColor".Translate() + ": " + ("VPTint" + (s.textTint < 0 || s.textTint > 7 ? 6 : s.textTint)).Translate()))
                s.textTint = (s.textTint + 1) % 8;
            {
                bool wasTextCustom = s.textCustom;
                Widgets.CheckboxLabeled(CheckRect(list, "VPTextCustom".Translate(), 24f), "VPTextCustom".Translate(), ref s.textCustom);
                if (!wasTextCustom && s.textCustom)
                {
                    Color tc2 = Overlay.Palette[Mathf.Clamp(s.textTint, 0, Overlay.Palette.Length - 1)];
                    s.tcr = tc2.r * 255f; s.tcg = tc2.g * 255f; s.tcb = tc2.b * 255f; s.tca = 255f;
                    bufTR = s.tcr.ToString("F0"); bufTG = s.tcg.ToString("F0");
                    bufTB = s.tcb.ToString("F0"); bufTA = "255";
                }
            }
            if (s.textCustom)
            {
                Row(list, "VPRed".Translate(), ref s.tcr, ref bufTR, 0f, 255f, 1f);
                Row(list, "VPGreen".Translate(), ref s.tcg, ref bufTG, 0f, 255f, 1f);
                Row(list, "VPBlue".Translate(), ref s.tcb, ref bufTB, 0f, 255f, 1f);
                Row(list, "VPAlpha".Translate(), ref s.tca, ref bufTA, 0f, 255f, 1f);
            }
            Widgets.CheckboxLabeled(CheckRect(list, "VPJoyRound".Translate(), 24f), "VPJoyRound".Translate(), ref s.joyRound);
            Widgets.CheckboxLabeled(CheckRect(list, "VPTapClick".Translate(), 24f), "VPTapClick".Translate(), ref s.tapClicks);
            Widgets.CheckboxLabeled(CheckRect(list, "VPPinch".Translate(), 24f), "VPPinch".Translate(), ref s.pinchZoom);
            if (s.pinchZoom)
                Widgets.CheckboxLabeled(CheckRect(list, "VPPinchPhoto".Translate(), 24f), "VPPinchPhoto".Translate(), ref s.pinchPhoto);

            list.Gap(8f);
            list.Label("VPControls".Translate());

            // Compact grid: 4 per row, selected one highlighted.
            for (int i = 0; i < cs.Count; i += 4)
            {
                Rect r = list.GetRect(28f);
                for (int k = 0; k < 4 && i + k < cs.Count; k++)
                {
                    int idx = i + k;
                    PadControl c = cs[idx];
                    Rect b = new Rect(r.x + k * 170f, r.y, 162f, 26f);
                    if (idx == sel) Widgets.DrawBoxSolid(b, new Color(0.25f, 0.5f, 0.9f, 0.45f));
                    if (Widgets.ButtonText(b, (idx + 1) + ". " + (c == null ? "?" : c.ListText)))
                    {
                        sel = idx;
                        pickingKey = false;
                        bufScaleFor = -99;
                    }
                }
            }

            Rect add = list.GetRect(28f);
            if (Widgets.ButtonText(new Rect(add.x, add.y, 140f, 26f), "VPAddKey".Translate()))
            {
                s.AddKeyControl();
                sel = s.controls.Count - 1;
                pickingKey = true;
                bufScaleFor = -99;
            }

            if (cs.Count == 0) return;
            PadControl cur = cs[sel];
            if (cur == null) return;

            list.Gap(4f);

            Rect nr = list.GetRect(28f);
            Widgets.Label(new Rect(nr.x, nr.y + 4f, 110f, 24f), "VPName".Translate());
            cur.label = Widgets.TextField(new Rect(nr.x + 115f, nr.y + 2f, 200f, 24f), cur.label);
            Widgets.Label(new Rect(nr.x + 325f, nr.y + 4f, 200f, 24f), cur.KindName);

            Rect lr = list.GetRect(28f);
            if (Widgets.ButtonText(new Rect(lr.x, lr.y + 2f, 170f, 24f),
                "VPStyle".Translate() + ": " + ("VPStyle" + (cur.style < 0 || cur.style > 3 ? 0 : cur.style)).Translate()))
                cur.style = (cur.style + 1) % 4;
            if (Widgets.ButtonText(new Rect(lr.x + 176f, lr.y + 2f, 170f, 24f),
                "VPTint".Translate() + ": " + ("VPTint" + (cur.tint < 0 || cur.tint > 7 ? 0 : cur.tint)).Translate()))
                cur.tint = (cur.tint + 1) % 8;

            {
                bool wasCustom = cur.customColor;
                Widgets.CheckboxLabeled(CheckRect(list, "VPCustomColor".Translate(), 24f), "VPCustomColor".Translate(), ref cur.customColor);
                if (!wasCustom && cur.customColor)
                {
                    int i = cur.tint < 0 || cur.tint >= Overlay.Palette.Length ? 0 : cur.tint;
                    Color pc = Overlay.Palette[i];
                    cur.cr = pc.r * 255f; cur.cg = pc.g * 255f; cur.cb = pc.b * 255f; cur.ca = pc.a * 255f;
                    bufR = cur.cr.ToString("F0"); bufG = cur.cg.ToString("F0");
                    bufB = cur.cb.ToString("F0"); bufA = cur.ca.ToString("F0");
                }
            }
            if (cur.IsStick)
            {
                Rect kr2 = list.GetRect(28f);
                if (Widgets.ButtonText(new Rect(kr2.x, kr2.y + 2f, 230f, 24f),
                    "VPKnobColor".Translate() + ": " + ("VPTint" + (cur.knobTint < 0 || cur.knobTint > 7 ? 0 : cur.knobTint)).Translate()))
                    cur.knobTint = (cur.knobTint + 1) % 8;
                {
                    bool wasKnobCustom = cur.knobCustom;
                    Widgets.CheckboxLabeled(CheckRect(list, "VPKnobCustom".Translate(), 24f), "VPKnobCustom".Translate(), ref cur.knobCustom);
                    if (!wasKnobCustom && cur.knobCustom)
                    {
                        int ki = cur.knobTint < 0 || cur.knobTint >= Overlay.Palette.Length ? 0 : cur.knobTint;
                        Color kc = Overlay.Palette[ki];
                        cur.kcr = kc.r * 255f; cur.kcg = kc.g * 255f; cur.kcb = kc.b * 255f; cur.kca = kc.a * 255f;
                        bufKR = cur.kcr.ToString("F0"); bufKG = cur.kcg.ToString("F0");
                        bufKB = cur.kcb.ToString("F0"); bufKA = cur.kca.ToString("F0");
                    }
                }
                if (cur.knobCustom)
                {
                    Row(list, "VPRed".Translate(), ref cur.kcr, ref bufKR, 0f, 255f, 1f);
                    Row(list, "VPGreen".Translate(), ref cur.kcg, ref bufKG, 0f, 255f, 1f);
                    Row(list, "VPBlue".Translate(), ref cur.kcb, ref bufKB, 0f, 255f, 1f);
                    Row(list, "VPAlpha".Translate(), ref cur.kca, ref bufKA, 0f, 255f, 1f);
                }
            }

            if (cur.style == 3)
            {
                Row(list, "VPSides".Translate(), ref cur.sides, ref bufSides, 3f, 8f, 1f);
                Row(list, "VPRotation".Translate(), ref cur.rot, ref bufRot, 0f, 360f, 5f);
            }

            Widgets.CheckboxLabeled(CheckRect(list, "VPBorder".Translate(), 24f), "VPBorder".Translate(), ref cur.borderOn);
            if (cur.borderOn)
            {
                Row(list, "VPBorderW".Translate(), ref cur.borderW, ref bufBW, 1f, 10f, 1f);
                Row(list, "VPRed".Translate(), ref cur.borderR, ref bufBR, 0f, 255f, 1f);
                Row(list, "VPGreen".Translate(), ref cur.borderG, ref bufBG, 0f, 255f, 1f);
                Row(list, "VPBlue".Translate(), ref cur.borderB, ref bufBB, 0f, 255f, 1f);
                Row(list, "VPAlpha".Translate(), ref cur.borderA, ref bufBA, 0f, 255f, 1f);
            }

            if (cur.customColor)
            {
                Row(list, "VPRed".Translate(), ref cur.cr, ref bufR, 0f, 255f, 1f);
                Row(list, "VPGreen".Translate(), ref cur.cg, ref bufG, 0f, 255f, 1f);
                Row(list, "VPBlue".Translate(), ref cur.cb, ref bufB, 0f, 255f, 1f);
                Row(list, "VPAlpha".Translate(), ref cur.ca, ref bufA, 0f, 255f, 1f);
            }

            if (bufScaleFor != sel) { bufScale = cur.scale.ToString("F2"); bufScaleFor = sel; }
            Row(list, "VPControlSize".Translate(), ref cur.scale, ref bufScale, 0.5f, 2.4f, 0.05f);
            if (!cur.IsStick)
            {
                Row(list, "VPWidth".Translate(), ref cur.wScale, ref bufW, 0.4f, 3f, 0.05f);
                Row(list, "VPHeight".Translate(), ref cur.hScale, ref bufH, 0.4f, 3f, 0.05f);
            }

            if (cur.IsKey)
            {
                Rect kr = list.GetRect(28f);
                Widgets.Label(new Rect(kr.x, kr.y + 4f, 60f, 24f), "VPKey".Translate());
                Widgets.Label(new Rect(kr.x + 65f, kr.y + 4f, 140f, 24f), cur.keyName);
                if (Widgets.ButtonText(new Rect(kr.x + 210f, kr.y + 2f, 90f, 24f), "VPChangeKey".Translate()))
                    pickingKey = !pickingKey;

                if (pickingKey)
                {
                    for (int i = 0; i < Keymap.Common.Length; i += 6)
                    {
                        Rect r = list.GetRect(26f);
                        for (int k = 0; k < 6 && i + k < Keymap.Common.Length; k++)
                        {
                            string name = Keymap.Common[i + k];
                            if (Widgets.ButtonText(new Rect(r.x + k * 120f, r.y, 112f, 24f), name))
                            {
                                cur.keyName = name;
                                pickingKey = false;
                            }
                        }
                    }

                    Rect ar = list.GetRect(28f);
                    keyBuf = Widgets.TextField(new Rect(ar.x, ar.y + 2f, 180f, 24f), keyBuf);
                    if (Widgets.ButtonText(new Rect(ar.x + 186f, ar.y + 2f, 80f, 24f), "VPKeyApply".Translate()))
                    {
                        if (Keymap.Valid(keyBuf)) { cur.keyName = keyBuf.Trim(); pickingKey = false; }
                        else Msg("VPKeyInvalid".Translate(), true);
                    }
                }

                Widgets.CheckboxLabeled(CheckRect(list, "VPTapKey".Translate(), 24f), "VPTapKey".Translate(), ref cur.tap);
            }

            list.Gap(4f);
            Rect br = list.GetRect(30f);
            if (Widgets.ButtonText(new Rect(br.x, br.y, 140f, 28f), "VPRestore".Translate()))
            {
                cur.RestoreDefaults();
                bufScaleFor = -99;
            }
            if (!cur.IsStick)
            {
                if (Widgets.ButtonText(new Rect(br.x + 146f, br.y, 140f, 28f), "VPRemove".Translate()))
                {
                    s.RemoveControl(sel);
                    if (sel >= s.controls.Count) sel = s.controls.Count - 1;
                    if (sel < 0) sel = 0;
                    pickingKey = false;
                    bufScaleFor = -99;
                }
            }
            else
            {
                Widgets.Label(new Rect(br.x + 146f, br.y + 6f, 220f, 24f), "VPStickLocked".Translate());
            }

            if (!string.IsNullOrEmpty(profileMsg) && Time.realtimeSinceStartup - profileMsgAt < 4f)
            {
                Rect mr = list.GetRect(20f);
                Color old = GUI.color;
                GUI.color = msgBad ? new Color(1f, 0.45f, 0.35f) : new Color(0.6f, 1f, 0.6f);
                Widgets.Label(mr, profileMsg);
                GUI.color = old;
            }
        }

        static void DrawLayout(Listing_Standard list, VirtualPadSettings s)
        {
            list.Gap(2f);

            Widgets.CheckboxLabeled(CheckRect(list, "VPWinDraw".Translate(), 24f), "VPWinDraw".Translate(), ref s.winDraw);
            Row(list, "VPCalX".Translate(), ref s.winCalX, ref bufCalX, -300f, 300f, 1f);
            Row(list, "VPCalY".Translate(), ref s.winCalY, ref bufCalY, -300f, 300f, 1f);
            list.Gap(6f);

            Widgets.CheckboxLabeled(CheckRect(list, "VPAlign".Translate(), 26f), "VPAlign".Translate(), ref s.snap);
            Widgets.CheckboxLabeled(CheckRect(list, "VPSnapCenter".Translate(), 24f), "VPSnapCenter".Translate(), ref s.snapCenter);
            Widgets.CheckboxLabeled(CheckRect(list, "VPSnapEdges".Translate(), 24f), "VPSnapEdges".Translate(), ref s.snapEdges);
            Row(list, "VPAlignDist".Translate(), ref s.snapDist, ref bufSnap, 0f, 40f, 1f);

            list.Gap(8f);
            Rect buttons = list.GetRect(30f);
            if (Widgets.ButtonText(new Rect(buttons.x, buttons.y, 130f, 28f), "VPResetLayout".Translate()))
            {
                s.ResetLayout();
                sel = 0;
                bufScaleFor = -99;
            }
            if (Widgets.ButtonText(new Rect(buttons.x + 138f, buttons.y, 150f, 28f),
                (Pad.Editing ? "VPEndEdit" : "VPEdit").Translate()))
            {
                if (Pad.Editing) Pad.EndEdit();
                else Pad.BeginEdit();
            }

            // Key presets: one tap swaps the whole control list.
            list.Gap(10f);
            list.Label("VPPresets".Translate());
            Preset[] pre = Presets.All;
            for (int i = 0; i < pre.Length; i++)
            {
                Rect r = list.GetRect(30f);
                if (Widgets.ButtonText(new Rect(r.x, r.y, 260f, 26f), pre[i].Name))
                {
                    Presets.Apply(pre[i], s);
                    sel = 0;
                    bufScaleFor = -99;
                    Msg("VPPresetLoaded".Translate(), false);
                }
            }

            if (!string.IsNullOrEmpty(profileMsg) && Time.realtimeSinceStartup - profileMsgAt < 4f)
            {
                Rect mr = list.GetRect(20f);
                Color old = GUI.color;
                GUI.color = msgBad ? new Color(1f, 0.45f, 0.35f) : new Color(0.6f, 1f, 0.6f);
                Widgets.Label(mr, profileMsg);
                GUI.color = old;
            }

            list.Gap(8f);
            list.Label("VPProfiles".Translate());

            Rect pr = list.GetRect(28f);
            Widgets.Label(new Rect(pr.x, pr.y + 4f, 150f, 24f), "VPProfileName".Translate());
            profileName = Widgets.TextField(new Rect(pr.x + 155f, pr.y + 2f, 180f, 24f), profileName);
            if (Widgets.ButtonText(new Rect(pr.x + 345f, pr.y + 2f, 150f, 24f), "VPSaveLayout".Translate()))
            {
                if (string.IsNullOrEmpty(profileName)) profileName = "Layout";
                bool exists = false;
                for (int i = 0; i < s.profiles.Count; i++)
                {
                    if (s.profiles[i] != null && s.profiles[i].name == profileName) { exists = true; break; }
                }
                if (exists) Msg("VPNameExists".Translate(), true);
                else
                {
                    s.CaptureLayout(profileName);
                    Msg("VPLayoutSaved".Translate(), false);
                }
            }

            LayoutProfile toDelete = null;
            for (int i = 0; i < s.profiles.Count && i < 6; i++)
            {
                LayoutProfile p = s.profiles[i];
                if (p == null) continue;
                Rect r = list.GetRect(26f);
                Widgets.Label(new Rect(r.x, r.y + 4f, 160f, 22f), p.name);
                if (Widgets.ButtonText(new Rect(r.x + 170f, r.y + 1f, 90f, 24f), "VPLoad".Translate()))
                {
                    s.ApplyLayout(p);
                    sel = 0;
                    bufScaleFor = -99;
                    Msg("VPPresetLoaded".Translate(), false);
                }
                if (Widgets.ButtonText(new Rect(r.x + 266f, r.y + 1f, 90f, 24f), "VPDelete".Translate()))
                    toDelete = p;
            }
            if (toDelete != null) s.profiles.Remove(toDelete);
        }
    }
}
