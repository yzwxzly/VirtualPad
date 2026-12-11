using System;
using System.Runtime.InteropServices;
using UnityEngine;
using Verse;

namespace VirtualPad
{
    public static class Inject
    {
        [DllImport("glfw", EntryPoint = "glfwAndroidInjectCursor")]
        static extern void InjectCursorNative(double x, double y);

        [DllImport("glfw", EntryPoint = "glfwAndroidInjectButton")]
        static extern void InjectButtonNative(int button, int action, int mods);

        [DllImport("glfw", EntryPoint = "glfwAndroidInjectKey")]
        static extern void InjectKeyNative(int key, int action, int mods);

        static bool broken;
        static bool keysBroken;
        static bool scrollBroken;

        public static void Move(Vector2 px)
        {
            if (broken) return;
            try
            {
                InjectCursorNative(px.x, px.y);
            }
            catch (Exception e)
            {
                broken = true;
                Log.Error("[VirtualPad] glfwAndroidInjectCursor failed: " + e.Message);
            }
        }

        public static void Mouse(int button, bool down)
        {
            if (broken) return;
            try
            {
                InjectButtonNative(button, down ? 1 : 0, 0);
            }
            catch (Exception e)
            {
                broken = true;
                Log.Error("[VirtualPad] glfwAndroidInjectButton failed: " + e.Message);
            }
        }

        // glfwKey: GLFW key code (Keymap.Glfw converts a KeyCode).
        public static void Key(int glfwKey, bool down)
        {
            if (keysBroken || glfwKey < 0) return;
            try
            {
                InjectKeyNative(glfwKey, down ? 1 : 0, 0);
            }
            catch (Exception e)
            {
                keysBroken = true;
                Log.Error("[VirtualPad] glfwAndroidInjectKey failed: " + e.Message);
            }
        }

        public static void Scroll(double dy)
        {
            if (scrollBroken) return;
            try
            {
                InjectScrollNative(0.0, dy);
            }
            catch (Exception e)
            {
                scrollBroken = true;
                Log.Error("[VirtualPad] glfwAndroidInjectScroll failed: " + e.Message);
            }
        }

        [DllImport("glfw", EntryPoint = "glfwAndroidInjectScroll")]
        static extern void InjectScrollNative(double dx, double dy);
    }
}
