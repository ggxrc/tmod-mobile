using tModMobile.Domain.Editor;
using tModMobile.Domain.Hud;
using Xunit;

namespace tModMobile.Domain.Tests;

public class EditorSessionStateTests
{
    [Fact]
    public void Snap_RoundsToGridWhenEnabled()
    {
        Assert.Equal(32f, EditorSessionState.Snap(27f, 16, enabled: true));
        Assert.Equal(27f, EditorSessionState.Snap(27f, 16, enabled: false));
    }

    [Fact]
    public void ApplyAndCancel_AreTransactional()
    {
        var original = new LayoutProfile { Name = "Combate", SnapToGrid = true, GridSizePx = 16 };
        var session = new EditorSessionState();

        session.Open(original);
        session.SelectedControl = HudControlId.Jump;
        session.NudgeSelectedControl(25f, 0f);
        session.SetSelectedScale(1.8f);

        LayoutProfile? cancelled = session.Cancel();
        Assert.NotNull(cancelled);
        Assert.Null(cancelled!.GetOverride(HudControlId.Jump));

        session.Open(original);
        session.SelectedControl = HudControlId.Jump;
        session.NudgeSelectedControl(25f, 0f);
        LayoutProfile? applied = session.Apply();
        Assert.NotNull(applied);
        Assert.Equal(32f, applied!.GetOverride(HudControlId.Jump)!.OffsetX);
    }

    [Fact]
    public void ResetToDefault_ClearsOverridesAndCustomButtonsPreservingName()
    {
        var original = new LayoutProfile { Name = "Exploração" };
        original.GetOrCreateOverride(HudControlId.Jump).OffsetX = 40f;
        original.CustomButtons.Add(new CustomKeybindButtonSpec { ModName = "Mod", KeybindName = "Act" });

        var session = new EditorSessionState();
        session.Open(original);
        session.ResetToDefault();

        Assert.Equal("Exploração", session.WorkingCopy.Name);
        Assert.Empty(session.WorkingCopy.Overrides);
        Assert.Empty(session.WorkingCopy.CustomButtons);
    }
}
