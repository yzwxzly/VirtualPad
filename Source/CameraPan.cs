using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace VirtualPad
{
    // Moves the map camera with the joystick. Several reflection fallbacks,
    // because the exact member names can differ between game builds.
    public static class CameraPan
    {
        static object driver;
        static MethodInfo setter;
        static PropertyInfo posProp;
        static FieldInfo posField;
        static PropertyInfo sizeProp;
        static PropertyInfo sizeProp2;
        static FieldInfo sizeField;
        static MethodInfo touchPan;
        static bool inited;
        static bool failed;

        static bool shiftInited;
        static object shiftKey;
        static PropertyInfo shiftOn;

        public static bool ShiftHeldPublic()
        {
            return ShiftHeld();
        }

        static bool ShiftHeld()
        {
            try
            {
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) return true;
            }
            catch { }

            try
            {
                if (!shiftInited)
                {
                    shiftInited = true;
                    Type t = AccessTools.TypeByName("PortMobile.LatchedKey");
                    if (t != null)
                    {
                        FieldInfo f = t.GetField("Shift", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (f != null) shiftKey = f.GetValue(null);
                        if (shiftKey != null) shiftOn = t.GetProperty("On");
                    }
                }
                if (shiftKey != null && shiftOn != null) return (bool)shiftOn.GetValue(shiftKey, null);
            }
            catch { }
            return false;
        }

        static bool Init()
        {
            // The game replaces its CameraDriver when maps are loaded or left, so a
            // cached driver can go stale and panning silently does nothing.
            object current = null;
            try { current = Find.CameraDriver; } catch { }
            if (current == null) return false;
            if (inited && !failed && ReferenceEquals(current, driver)) return true;
            inited = false;
            failed = false;
            setter = null;
            posProp = null;
            posField = null;
            sizeProp = null;
            sizeProp2 = null;
            sizeField = null;
            touchPan = null;
            driver = current;

            inited = true;
            try
            {
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                if (driver == null)
                {
                    inited = false;
                    return false;
                }
                if (driver != null)
                {
                    Type t = driver.GetType();
                    foreach (MethodInfo mi in t.GetMethods(F))
                    {
                        if (mi.Name != "SetRootPosAndSize") continue;
                        ParameterInfo[] ps = mi.GetParameters();
                        if (ps.Length == 2 && ps[0].ParameterType == typeof(Vector3)
                            && (ps[1].ParameterType == typeof(float) || ps[1].ParameterType == typeof(double)))
                        {
                            setter = mi;
                            break;
                        }
                    }
                    posProp = t.GetProperty("RootPos", F);
                    if (posProp == null) posField = t.GetField("rootPos", F);
                    sizeProp = t.GetProperty("Size", F);
                    if (sizeProp == null) sizeProp2 = t.GetProperty("RootSize", F);
                    if (sizeProp == null && sizeProp2 == null) sizeField = t.GetField("rootSize", F);

                    Log.Message("[VirtualPad] camera: driver=" + (driver != null)
                        + " setter=" + (setter != null)
                        + " posProp=" + (posProp != null) + " posField=" + (posField != null)
                        + " sizeProp=" + (sizeProp != null) + " sizeProp2=" + (sizeProp2 != null)
                        + " sizeField=" + (sizeField != null));
                }

                bool posOk = posProp != null || posField != null;
                bool sizeOk = sizeProp != null || sizeProp2 != null || sizeField != null;
                if (setter == null || !posOk || !sizeOk)
                {
                    Type tt = AccessTools.TypeByName("PortMobile.Touch");
                    if (tt != null)
                    {
                        foreach (MethodInfo mi in tt.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                        {
                            if (mi.Name != "Pan") continue;
                            ParameterInfo[] ps = mi.GetParameters();
                            if (ps.Length == 1 && ps[0].ParameterType == typeof(Vector2))
                            {
                                touchPan = mi;
                                break;
                            }
                        }
                    }
                    Log.Message("[VirtualPad] camera: touchPan=" + (touchPan != null));
                    if (touchPan == null)
                    {
                        failed = true;
                        return false;
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                failed = true;
                Log.Warning("[VirtualPad] camera init failed: " + e.Message);
                return false;
            }
        }

        static float GetSize()
        {
            return sizeProp != null ? (float)sizeProp.GetValue(driver, null)
                : (sizeProp2 != null ? (float)sizeProp2.GetValue(driver, null) : (float)sizeField.GetValue(driver));
        }

        static Vector3 GetPos()
        {
            return posProp != null ? (Vector3)posProp.GetValue(driver, null) : (Vector3)posField.GetValue(driver);
        }

        static void Apply(Vector3 p, float size)
        {
            ParameterInfo[] ps = setter.GetParameters();
            object sarg = ps[1].ParameterType == typeof(double) ? (object)(double)size : (object)size;
            setter.Invoke(driver, new object[] { p, sarg });
        }

        // Smooth zoom: the scroll wheel only gives one notch per event, which felt
        // steppy; scaling the camera size directly each frame is continuous.
        public static void Zoom(float multiplier)
        {
            if (multiplier <= 0f || Mathf.Abs(multiplier - 1f) < 0.00001f) return;
            if (!Init() || setter == null) return;
            try
            {
                float size = GetSize();
                // Only a sanity net: Camera+ and the game itself decide the real
                // zoom limits, so a tight range here would cut them off.
                float target = Mathf.Clamp(size * multiplier, 1f, 500f);
                if (float.IsNaN(target) || float.IsInfinity(target)) return;
                if (Mathf.Abs(target - size) < 0.0001f) return;
                Apply(GetPos(), target);
            }
            catch (Exception e)
            {
                failed = true;
                Log.Warning("[VirtualPad] camera zoom failed: " + e.Message);
            }
        }

        // dir.x = screen right, dir.y = screen up, |dir| <= 1
        public static void Pan(Vector2 dir, float dt, bool proportional, float boost)
        {
            if (dir.sqrMagnitude < 0.0001f) return;
            if (!Init()) return;
            try
            {
                if (setter != null)
                {
                    Vector3 p = posProp != null
                        ? (Vector3)posProp.GetValue(driver, null)
                        : (Vector3)posField.GetValue(driver);
                    float size = sizeProp != null
                        ? (float)sizeProp.GetValue(driver, null)
                        : (sizeProp2 != null ? (float)sizeProp2.GetValue(driver, null) : (float)sizeField.GetValue(driver));

                    float factor = VirtualPadMod.Settings != null ? VirtualPadMod.Settings.panFactor : 1.8f;
                    float speed;
                    if (proportional)
                    {
                        speed = Mathf.Max(4f, size * factor);
                    }
                    else
                    {
                        // rootPos is in cells, so this is already cells per second.
                        // Multiplying by UI.CurUICellSize() made it faster when
                        // zoomed in (that value grows with the cell size on screen).
                        float cells = VirtualPadMod.Settings != null ? VirtualPadMod.Settings.panCells : 8f;
                        speed = Mathf.Max(0.5f, cells);
                    }
                    speed *= boost;
                    p.x += dir.x * speed * dt;
                    p.z += dir.y * speed * dt;

                    ParameterInfo[] ps = setter.GetParameters();
                    object sarg = ps[1].ParameterType == typeof(double) ? (object)(double)size : (object)size;
                    setter.Invoke(driver, new object[] { p, sarg });
                }
                else if (touchPan != null)
                {
                    float factor2 = VirtualPadMod.Settings != null ? VirtualPadMod.Settings.panFactor : 1.8f;
                    float boost2 = ShiftHeld() && VirtualPadMod.Settings != null ? VirtualPadMod.Settings.shiftBoost : 1f;
                    touchPan.Invoke(null, new object[] { dir * (900f * dt) * factor2 * boost2 * 0.55f });
                }
            }
            catch (Exception e)
            {
                failed = true;
                Log.Warning("[VirtualPad] camera pan failed: " + e.Message);
            }
        }
    }
}
