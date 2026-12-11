using System;
using UnityEngine;
using Verse;

namespace VirtualPad
{
    public static class InputRouter
    {
        // Harmony prefix on PortMobile.Touch.Apply(int type, int id, Vector2 pos)
        public static bool ApplyPrefix(int type, int id, Vector2 pos)
        {
            try
            {
                bool take = Pad.Handle(type, id, Pad.ToUI(pos));
                return !take;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[VirtualPad] input error: " + e, 712301);
                return true;
            }
        }
    }
}
