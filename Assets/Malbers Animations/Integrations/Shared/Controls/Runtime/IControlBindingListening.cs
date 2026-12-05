using System;

namespace MalbersAnimations.Controls
{
    /// <summary>
    /// A provider that runs listening for a new control itself (for example to pause its own input map while it
    /// waits). Providers without it are listened for with <see cref="ControlRebindListener"/> directly.
    /// </summary>
    public interface IControlBindingListening
    {
        bool StartListening(ControlBindingRow row, ControlDevice device, Action<string> completed, Action cancelled);
        void CancelListening();
        bool IsListening { get; }
    }
}
