using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Verse;

namespace VirtualPad
{
    // Bridges KeyCode names to the port's GLFW key injection.
    public static class Keymap
    {
        static bool inited;
        static MethodInfo glfwKey;
        static bool loggedFail;
        static readonly List<string> logged = new List<string>();
        static readonly List<string> pendingName = new List<string>();
        static readonly List<int> pendingFrame = new List<int>();

        // Keys offered in the settings picker.
        public static readonly string[] Common =
        {
            "Escape", "Tab", "Return", "Space", "LeftShift", "LeftControl",
            "F1", "F2", "F3", "F4", "F5", "F6",
            "Alpha1", "Alpha2", "Alpha3", "Alpha4", "Alpha5", "Alpha6",
            "Q", "E", "R", "T", "W", "S"
        };

        static void Init()
        {
            if (inited) return;
            inited = true;
            try
            {
                Type t = Bootstrap.FindType("PortMobile.KeyWheel", "PortMobile");
                if (t == null)
                {
                    Log.Message("[VirtualPad] keymap: PortMobile.KeyWheel not found, using fallback");
                    return;
                }
                const BindingFlags F = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                MethodInfo[] ms = t.GetMethods(F);
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i].Name != "GlfwKey") continue;
                    ParameterInfo[] ps = ms[i].GetParameters();
                    if (ps.Length == 1)
                    {
                        glfwKey = ms[i];
                        break;
                    }
                }
                Log.Message("[VirtualPad] keymap: GlfwKey=" + (glfwKey != null));
            }
            catch (Exception e)
            {
                Log.Warning("[VirtualPad] keymap init failed: " + e.Message);
            }
        }

        public static bool TryParse(string name, out KeyCode kc)
        {
            kc = KeyCode.None;
            if (string.IsNullOrEmpty(name)) return false;
            try
            {
                object v = Enum.Parse(typeof(KeyCode), name.Trim(), true);
                if (v is KeyCode)
                {
                    kc = (KeyCode)v;
                    return kc != KeyCode.None;
                }
            }
            catch { }
            return false;
        }

        public static bool Valid(string name)
        {
            KeyCode kc;
            return TryParse(name, out kc);
        }

        public static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "KEY";
            if (name == "Escape") return "ESC";
            if (name == "Return" || name == "KeypadEnter") return "ENT";
            if (name == "LeftShift" || name == "RightShift") return "SHF";
            if (name == "LeftControl" || name == "RightControl") return "CTL";
            if (name == "LeftAlt" || name == "RightAlt") return "ALT";
            if (name == "Tab") return "TAB";
            if (name == "Space") return "SPC";
            if (name == "Backspace") return "BSP";
            if (name.StartsWith("Alpha", StringComparison.Ordinal)) return name.Substring(5);
            if (name.StartsWith("Keypad", StringComparison.Ordinal)) return "KP";
            string s = name.ToUpperInvariant();
            return s.Length <= 4 ? s : s.Substring(0, 4);
        }

        public static int Glfw(KeyCode kc)
        {
            Init();
            if (glfwKey != null)
            {
                try
                {
                    ParameterInfo p = glfwKey.GetParameters()[0];
                    object arg;
                    if (p.ParameterType == typeof(KeyCode)) arg = kc;
                    else if (p.ParameterType.IsEnum) arg = Enum.ToObject(p.ParameterType, (int)kc);
                    else arg = (int)kc;

                    object r = glfwKey.Invoke(null, new object[] { arg });
                    if (r is int) return (int)r;
                }
                catch (Exception e)
                {
                    if (!loggedFail)
                    {
                        loggedFail = true;
                        Log.Warning("[VirtualPad] GlfwKey call failed, using fallback: " + e.Message);
                    }
                }
            }
            return Fallback(kc);
        }

        // Same ranges the port uses; only a safety net.
        static int Fallback(KeyCode kc)
        {
            int v = (int)kc;
            if (v >= 97 && v <= 122) return 65 + (v - 97);
            if (v >= 48 && v <= 57) return v;
            if (v >= 282 && v <= 296) return 290 + (v - 282);

            switch (kc)
            {
                case KeyCode.Space: return 32;
                case KeyCode.Quote: return 39;
                case KeyCode.Comma: return 44;
                case KeyCode.Minus: return 45;
                case KeyCode.Period: return 46;
                case KeyCode.Slash: return 47;
                case KeyCode.Semicolon: return 59;
                case KeyCode.Equals: return 61;
                case KeyCode.LeftBracket: return 91;
                case KeyCode.Backslash: return 92;
                case KeyCode.RightBracket: return 93;
                case KeyCode.BackQuote: return 96;
                case KeyCode.Escape: return 256;
                case KeyCode.Return: return 257;
                case KeyCode.Tab: return 258;
                case KeyCode.Backspace: return 259;
                case KeyCode.Insert: return 260;
                case KeyCode.Delete: return 261;
                case KeyCode.RightArrow: return 262;
                case KeyCode.LeftArrow: return 263;
                case KeyCode.DownArrow: return 264;
                case KeyCode.UpArrow: return 265;
                case KeyCode.PageUp: return 266;
                case KeyCode.PageDown: return 267;
                case KeyCode.Home: return 268;
                case KeyCode.End: return 269;
                case KeyCode.LeftShift: return 340;
                case KeyCode.LeftControl: return 341;
                case KeyCode.LeftAlt: return 342;
                case KeyCode.LeftCommand: return 343;
                case KeyCode.RightShift: return 344;
                case KeyCode.RightControl: return 345;
                case KeyCode.RightAlt: return 346;
                case KeyCode.RightCommand: return 347;
            }
            return -1;
        }

        // Press + release in the same frame, like the port's own key wheel tap.
        public static void Tap(string name)
        {
            int g = Code(name);
            if (g < 0)
            {
                if (logged.Count < 12) { logged.Add(name); Log.Warning("[VirtualPad] key " + name + " has no glfw code"); }
                return;
            }
            if (logged.Count < 12 && !logged.Contains(name))
            {
                logged.Add(name);
                Log.Message("[VirtualPad] key " + name + " -> glfw " + g);
            }
            // Press now, release a couple of frames later: the game polls some keys
            // (pause on Space) once per frame, so a same-frame press+release is lost.
            Inject.Key(g, true);
            pendingName.Add(name);
            pendingFrame.Add(UnityEngine.Time.frameCount + 2);
        }

        public static void Tick()
        {
            if (pendingName.Count == 0) return;
            int now = UnityEngine.Time.frameCount;
            for (int i = pendingName.Count - 1; i >= 0; i--)
            {
                if (pendingFrame[i] > now) continue;
                Release(pendingName[i]);
                pendingName.RemoveAt(i);
                pendingFrame.RemoveAt(i);
            }
        }

        public static bool Press(string name)
        {
            int g = Code(name);
            if (g < 0) return false;
            Inject.Key(g, true);
            return true;
        }

        public static void Release(string name)
        {
            int g = Code(name);
            if (g < 0) return;
            Inject.Key(g, false);
        }

        static int Code(string name)
        {
            KeyCode kc;
            if (!TryParse(name, out kc)) return -1;
            return Glfw(kc);
        }
    }
}
