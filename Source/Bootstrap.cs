using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace VirtualPad
{
    [StaticConstructorOnStartup]
    public static class Bootstrap
    {
        public const string Version = "1.0.0";
        public static readonly Harmony Harmony = new Harmony("local.virtualpad");

        public static bool Ready;
        public static bool BindFailed;
        public static string LastError = "";
        public static int TickHooks;
        public static string DrawHookName = "none";

        static Bootstrap()
        {
            try
            {
                Log.Message("[VirtualPad] " + Version + " loading");
                PatchDraw();
                PatchTick();
                TryBind();
                Log.Message("[VirtualPad] " + Version + " up; bound=" + Ready + "; tickHooks=" + TickHooks
                    + "; draw=" + DrawHookName);
            }
            catch (Exception e)
            {
                LastError = e.ToString();
                Log.Error("[VirtualPad] init failed: " + e);
            }
        }

        public static bool TryBind()
        {
            if (Ready) return true;
            if (BindFailed) return false;

            Type touch = FindType("PortMobile.Touch", "PortMobile");
            if (touch == null) return false;

            MethodInfo apply = AccessTools.Method(touch, "Apply",
                new[] { typeof(int), typeof(int), typeof(UnityEngine.Vector2) });
            if (apply == null)
            {
                BindFailed = true;
                LastError = "PortMobile.Touch.Apply not found";
                Log.Error("[VirtualPad] " + LastError);
                return false;
            }

            try
            {
                Harmony.Patch(apply,
                    prefix: new HarmonyMethod(AccessTools.Method(typeof(InputRouter), "ApplyPrefix")));
                Ready = true;
                Log.Message("[VirtualPad] bound to PortMobile.Touch.Apply");
                return true;
            }
            catch (Exception e)
            {
                BindFailed = true;
                LastError = e.Message;
                Log.Error("[VirtualPad] bind failed: " + e);
                return false;
            }
        }

        public static Type FindType(string fullName, string asmName)
        {
            try
            {
                Type t = Type.GetType(fullName + ", " + asmName);
                if (t != null) return t;
            }
            catch { }

            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length; i++)
                {
                    Assembly a = all[i];
                    string n = null;
                    try { n = a.GetName().Name; } catch { }
                    if (n == asmName)
                    {
                        Type t = a.GetType(fullName);
                        if (t != null) return t;
                    }
                }
            }
            catch { }

            try
            {
                Assembly a = Assembly.Load(asmName);
                if (a != null) return a.GetType(fullName);
            }
            catch { }

            return null;
        }

        static void PatchTick()
        {
            MethodInfo postfix = AccessTools.Method(typeof(Pad), "Tick");
            MethodInfo[] targets = new MethodInfo[]
            {
                AccessTools.Method(typeof(UIRoot_Play), "UIRootUpdate"),
                AccessTools.Method(typeof(UIRoot), "UIRootUpdate"),
                AccessTools.Method(typeof(Root), "Update")
            };
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] == null) continue;
                try
                {
                    Harmony.Patch(targets[i], postfix: new HarmonyMethod(postfix));
                    TickHooks++;
                }
                catch (Exception e)
                {
                    Log.Warning("[VirtualPad] tick hook " + targets[i].Name + " failed: " + e.Message);
                }
            }
        }

        static void PatchDraw()
        {
            DrawHookName = "";
            int hooks = 0;
            hooks += PatchOne(AccessTools.Method(typeof(UIRoot_Play), "UIRootOnGUI"), "play");
            hooks += PatchOne(AccessTools.Method(typeof(Root), "OnGUI"), "root");

            Type entry = FindType("PortMobile.Entry", "PortMobile");
            MethodInfo em = entry == null ? null : AccessTools.Method(entry, "AfterUIRootOnGUI");
            Log.Message("[VirtualPad] entry hook: type=" + (entry != null) + " method=" + (em != null));
            if (em != null) hooks += PatchOne(em, "port");

            MethodInfo wm = AccessTools.Method(typeof(Window), "InnerWindowOnGUI");
            if (wm != null)
            {
                try
                {
                    Harmony.Patch(wm, postfix: new HarmonyMethod(AccessTools.Method(typeof(Overlay), "DrawWindow")));
                }
                catch (Exception e) { Log.Warning("[VirtualPad] window draw hook failed: " + e.Message); }
            }

            Log.Message("[VirtualPad] draw hooks: " + hooks + " " + DrawHookName);
        }

        static int PatchOne(MethodInfo target, string tag)
        {
            if (target == null) return 0;
            MethodInfo postfix = AccessTools.Method(typeof(Overlay), tag == "play" ? "DrawPlay" : (tag == "root" ? "DrawRoot" : "DrawPort"));
            try
            {
                Harmony.Patch(target, postfix: new HarmonyMethod(postfix));
                DrawHookName += (DrawHookName.Length > 0 ? "," : "") + target.DeclaringType.Name;
                return 1;
            }
            catch (Exception e)
            {
                Log.Warning("[VirtualPad] draw hook " + tag + " failed: " + e.Message);
                return 0;
            }
        }
    }
}
