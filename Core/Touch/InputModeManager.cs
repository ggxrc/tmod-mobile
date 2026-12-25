using tModMobile.Domain.Input;

namespace tModMobile.Core.Touch;

public sealed class InputModeManager
{
    private readonly InputModePolicy _policy = new();

    public InputMode CurrentMode => _policy.CurrentMode;
    public InputPreference Preference => _policy.Preference;
    public bool IsTouchMode => _policy.CurrentMode == InputMode.Touch;

    public bool ApplyPreference(InputPreference preference) => _policy.ApplyPreference(preference);

    public void OnTouchEvent(RawTouchEvent evt) => _policy.OnTouchEvent(evt);

    public void OnPointerEvent(RawPointerEvent evt, float responsiveScale) =>
        _policy.OnPointerEvent(evt, responsiveScale);

    public void SyncSuppression(SdlTouchBridge bridge, bool modEnabled) =>
        bridge.SetTouchMouseSuppression(modEnabled && IsTouchMode);

    public void Reset() => _policy.Reset();
}
