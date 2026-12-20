using UnityEngine;

namespace GamesSoup.Core
{
    /// Screen-space pointer the ported games read instead of Input.mousePosition,
    /// so an attract bot can "touch" the screen without real input.
    public static class Pointer
    {
        public static Vector3? Override;
        public static Vector3 Position => Override ?? Input.mousePosition;
    }
}
