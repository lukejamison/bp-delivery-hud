using System.Runtime.InteropServices;

namespace BPDeliveryHUD;

[ComVisible(true)]
public sealed class BridgeObject
{
    private readonly Func<IntPtr> _getPioneerHandle;

    public BridgeObject(Func<IntPtr> getPioneerHandle)
    {
        _getPioneerHandle = getPioneerHandle;
    }

    public void FocusPioneerRx()
    {
        var hwnd = _getPioneerHandle();
        if (hwnd != IntPtr.Zero)
        {
            NativeMethods.SetForegroundWindow(hwnd);
        }
    }
}
