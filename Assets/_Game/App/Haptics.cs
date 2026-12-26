#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace PrismPulse.App
{
    /// <summary>iPhone taps. Does nothing on other platforms.</summary>
    public sealed class Haptics
    {
        public bool Enabled = true;

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void _HapticImpactLight();
        [DllImport("__Internal")] private static extern void _HapticImpactMedium();
        [DllImport("__Internal")] private static extern void _HapticNotificationSuccess();
        public void Light() { if (Enabled) _HapticImpactLight(); }
        public void Medium() { if (Enabled) _HapticImpactMedium(); }
        public void Success() { if (Enabled) _HapticNotificationSuccess(); }
#else
        public void Light() { }
        public void Medium() { }
        public void Success() { }
#endif
    }
}
