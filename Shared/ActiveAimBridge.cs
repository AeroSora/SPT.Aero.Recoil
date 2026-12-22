using System;
using System.Reflection;

namespace Aero.Recoil.Shared
{
    /// Soft dependency on Aero.FPTweak's active-aim state (ViewmodelMod.Patches.SpringGetPatch.IsBraced),
    /// resolved by reflection so FPTweak is not a hard reference. When FPTweak is absent, IsBraced stays
    /// false and the active-aim recoil bonus simply never engages.
    public static class ActiveAimBridge
    {
        static bool _resolved;
        static PropertyInfo _isBracedProp;

        public static bool IsBraced
        {
            get
            {
                if (!_resolved) Resolve();
                if (_isBracedProp == null) return false;
                try { return (bool)_isBracedProp.GetValue(null); }
                catch { _isBracedProp = null; return false; }
            }
        }

        static void Resolve()
        {
            _resolved = true;
            try
            {
                Type t = Type.GetType("ViewmodelMod.Patches.SpringGetPatch, Aero.FPTweak");
                if (t == null)
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        t = asm.GetType("ViewmodelMod.Patches.SpringGetPatch");
                        if (t != null) break;
                    }
                }
                _isBracedProp = t?.GetProperty("IsBraced", BindingFlags.Public | BindingFlags.Static);
            }
            catch { _isBracedProp = null; }
        }
    }
}
