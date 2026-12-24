using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using tModMobile.Common.Config;
using tModMobile.Core.Touch;

namespace tModMobile.Core.HUD;

/// <summary>
/// Renders the Terraria Mobile-style dual joystick and action button overlay.
/// </summary>
public class MobileHudState : UIState
{
    public Vector2 MoveVector { get; private set; }
    public Vector2 AimVector { get; private set; }
    public bool JumpPressed { get; private set; }

    private const float BaseJoystickRadius = 64f;
    private const float BaseButtonRadius = 32f;

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        var config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || Main.gameMenu || Main.playerInventory)
        {
            MoveVector = Vector2.Zero;
            AimVector = Vector2.Zero;
            JumpPressed = false;
            return;
        }

        float joyRadius = BaseJoystickRadius * config.JoystickScale;
        float btnRadius = BaseButtonRadius * config.JoystickScale;

        Vector2 leftCenter = new(110f, Main.screenHeight - 110f);
        Vector2 rightCenter = new(Main.screenWidth - 110f, Main.screenHeight - 110f);
        Vector2 jumpCenter = new(Main.screenWidth - 110f, Main.screenHeight - 230f);

        Vector2 pointer = TouchInputSystem.PointerPosition;
        bool down = Main.mouseLeft;

        MoveVector = ReadJoystick(leftCenter, joyRadius, pointer, down);
        AimVector = ReadJoystick(rightCenter, joyRadius, pointer, down);
        JumpPressed = down && Vector2.Distance(pointer, jumpCenter) <= btnRadius;

        if (JumpPressed || MoveVector != Vector2.Zero || AimVector != Vector2.Zero)
        {
            TouchInputSystem.ClaimPointer();
            ApplyToLocalPlayer();
        }
    }

    private static Vector2 ReadJoystick(Vector2 center, float radius, Vector2 pointer, bool down)
    {
        if (!down)
            return Vector2.Zero;

        Vector2 delta = pointer - center;
        float dist = delta.Length();
        if (dist > radius * 1.35f || dist < 6f)
            return Vector2.Zero;

        return Vector2.Normalize(delta) * MathHelper.Clamp(dist / radius, 0f, 1f);
    }

    private void ApplyToLocalPlayer()
    {
        Player player = Main.LocalPlayer;
        if (MoveVector.X < -0.25f) player.controlLeft = true;
        if (MoveVector.X > 0.25f) player.controlRight = true;
        if (MoveVector.Y < -0.45f || JumpPressed) player.controlJump = true;
        if (MoveVector.Y > 0.5f) player.controlDown = true;

        if (AimVector != Vector2.Zero)
        {
            player.controlUseItem = true;
            player.direction = AimVector.X >= 0f ? 1 : -1;
        }
    }

    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        var config = ModContent.GetInstance<MobileConfig>();
        if (!config.Enabled || Main.gameMenu || Main.playerInventory)
            return;

        float alpha = config.ControlsOpacity;
        float joyRadius = BaseJoystickRadius * config.JoystickScale;
        float btnRadius = BaseButtonRadius * config.JoystickScale;

        Vector2 leftCenter = new(110f, Main.screenHeight - 110f);
        Vector2 rightCenter = new(Main.screenWidth - 110f, Main.screenHeight - 110f);
        Vector2 jumpCenter = new(Main.screenWidth - 110f, Main.screenHeight - 230f);

        DrawBox(spriteBatch, leftCenter, joyRadius, MoveVector, new Color(40, 40, 40) * alpha, Color.White * alpha);
        DrawBox(spriteBatch, rightCenter, joyRadius, AimVector, new Color(40, 40, 40) * alpha, Color.Orange * alpha);
        DrawBox(spriteBatch, jumpCenter, btnRadius, Vector2.Zero, (JumpPressed ? Color.Gold : new Color(40, 40, 40)) * alpha, Color.White * alpha);
    }

    private static void DrawBox(SpriteBatch sb, Vector2 center, float radius, Vector2 knobOffset, Color bg, Color fg)
    {
        var pixel = TextureAssets.MagicPixel.Value;
        Rectangle outer = new((int)(center.X - radius), (int)(center.Y - radius), (int)(radius * 2), (int)(radius * 2));
        sb.Draw(pixel, outer, bg);

        float knobSize = radius * 0.45f;
        Vector2 knobCenter = center + knobOffset * (radius * 0.55f);
        Rectangle knob = new((int)(knobCenter.X - knobSize), (int)(knobCenter.Y - knobSize), (int)(knobSize * 2), (int)(knobSize * 2));
        sb.Draw(pixel, knob, fg);
    }
}
