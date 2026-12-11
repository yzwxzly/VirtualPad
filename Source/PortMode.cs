using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace VirtualPad
{
    // Tells the port to use its PC mouse handling while our mouse mode is on.
    // This removes the touch-mode confirm buttons and other touch-only UI.
    public static class PortMode
    {
        static MethodInfo applyMethod;
        static string saved;
        static bool haveSaved;
        static bool failed;

        static void Apply(Type t)
        {
            try
            {
                if (applyMethod == null)
                    applyMethod = t.GetMethod("Apply", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null);
                if (applyMethod != null) applyMethod.Invoke(null, new object[] { true });
            }
            catch { }
        }

        public static void SetMouse(bool on)
        {
            if (failed) return;
            try
            {
                Type t = AccessTools.TypeByName("PortMobile.InputMode");
                if (t == null) { failed = true; return; }
                FieldInfo f = t.GetField("setting", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (f == null) { failed = true; Log.Warning("[VirtualPad] InputMode.setting not found"); return; }

                if (on)
                {
                    if (!haveSaved)
                    {
                        saved = (string)f.GetValue(null);
                        haveSaved = true;
                    }
                    f.SetValue(null, "mouse");
                    Apply(t);
                    Log.Message("[VirtualPad] port input mode -> mouse");
                }
                else if (haveSaved)
                {
                    f.SetValue(null, saved);
                    Apply(t);
                    Log.Message("[VirtualPad] port input mode -> " + saved);
                }
            }
            catch (Exception e)
            {
                failed = true;
                Log.Warning("[VirtualPad] input mode failed: " + e.Message);
            }
        }
    }
}
