using System;
using System.Reflection;
using UnityEngine;
using Verse;
using RimWorld.Planet;

namespace VirtualPad
{
    // Planet view: the camera is rotated by desiredRotationRaw and zoomed through
    // desiredAltitude (same fields the port's touch pan uses). The driver is looked
    // up on every call, never cached, so map changes cannot leave a stale object.
    public static class WorldCameraPan
    {
        static Type boundType;
        static FieldInfo rotField, altField;
        static bool logged;

        public static bool IsPlanetView()
        {
            try
            {
                if (Find.World == null) return false;
                if (Find.World.renderer == null) return false;
                return Find.World.renderer.wantedMode != WorldRenderMode.None;
            }
            catch { return false; }
        }

        static void Bind(Type t)
        {
            if (t == boundType) return;
            boundType = t;
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            rotField = t.GetField("desiredRotationRaw", F);
            if (rotField == null || rotField.FieldType != typeof(Vector2)) rotField = null;
            altField = t.GetField("desiredAltitude", F);
            if (altField == null || altField.FieldType != typeof(float)) altField = null;

            if (!logged)
            {
                logged = true;
                Log.Message("[VirtualPad] world camera: type=" + t.Name
                    + " rot=" + (rotField != null) + " alt=" + (altField != null));
            }
        }

        static bool Ready()
        {
            WorldCameraDriver d = Find.WorldCameraDriver;
            if (d == null) return false;
            Bind(d.GetType());
            return rotField != null;
        }

        public static void Pan(Vector2 dir, float dt, bool proportional, float boost)
        {
            if (dir.sqrMagnitude < 0.0001f) return;
            try
            {
                if (!Ready()) return;

                VirtualPadSettings st = VirtualPadMod.Settings;
                float factor = st != null ? st.panFactor : 1.8f;
                float speed = 600f * factor;
                if (proportional)
                {
                    float alt = altField != null ? (float)altField.GetValue(Find.WorldCameraDriver) : 300f;
                    speed *= Mathf.Clamp(alt / 300f, 0.35f, 2.5f);
                }
                Vector2 delta = dir * speed * boost * dt;
                WorldCameraDriver d = Find.WorldCameraDriver;
                float tile = Mathf.Max(1f, GenWorldUI.CurUITileSize());
                Vector2 rot = (Vector2)rotField.GetValue(d);
                // The port's formula drags the ground with the finger; a joystick
                // should move the view instead, so the sign is inverted.
                rot += new Vector2(delta.x, delta.y) / tile * 0.273f;
                rotField.SetValue(d, rot);
            }
            catch (Exception e)
            {
                Log.Warning("[VirtualPad] world camera pan failed: " + e.Message);
            }
        }

        // factor > 1 zooms out, like the port's zoom.
        public static void Zoom(float factor)
        {
            if (factor <= 0f || Mathf.Abs(factor - 1f) < 0.00001f) return;
            try
            {
                if (!Ready()) return;
                WorldCameraDriver d = Find.WorldCameraDriver;
                if (altField == null) return;
                float alt = (float)altField.GetValue(d);
                alt = Mathf.Clamp(alt * factor, WorldCameraDriver.MinAltitude, 1100f);
                altField.SetValue(d, alt);
            }
            catch (Exception e)
            {
                Log.Warning("[VirtualPad] world camera zoom failed: " + e.Message);
            }
        }
    }
}
