using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        byte physicalHeld = NaughtInputState.SamplePhysicalHeld();
        byte held = (byte)((physicalHeld & 2) | (Player.mouseInterface ? 0 : physicalHeld & 1));
        byte edges = (byte)(
            (ChrysosKeybinds.SkillKeybind?.JustPressed == true ? 16 : 0)
            | (ChrysosKeybinds.UltKeybind?.JustPressed == true ? 32 : 0)
        );
        if (
            Main.netMode != NetmodeID.SinglePlayer
            && Main.mouseRight
            && Main.mouseRightRelease
            && !Main.playerInventory
            && !Player.mouseInterface
            && CasterProjectile.Find<NaughtHeldSwing>(Player.whoAmI) != null
        )
            edges |= 8;
        Input.AdmitLocalInput(
            NaughtInputState.IsLocalWorldInputBlocked,
            physicalHeld,
            ref held,
            ref edges
        );
        bool domain = (edges & 16) != 0;
        bool ultimate = (edges & 32) != 0;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Input.LocalHeld = held;
            if (domain)
                ToggleDomain();
            if (ultimate && (ChrysosDebug.BypassActiveLocks || !IsInUltimate))
                TryActivateUltimate();
            return;
        }

        if (!IsNaughtActive && !IsInUltimate && Input.LocalHeld == 0)
            return;

        bool changed = Input.LocalHeld != held;
        Input.LocalHeld = held;
        if (changed || edges != 0 || unchecked(WeepNet.Tick - Input.LastSentTick) >= 10)
            SendInput(edges);
    }

    internal void SendWeaponInput(bool dash) => SendInput(dash ? (byte)8 : (byte)4);

    internal uint NextInputSequence() => Input.NextInputSequence();

    internal bool ShouldForceInputResync(uint now) => Input.ShouldForceInputResync(now);

    private void SendInput(byte edges)
    {
        if (
            Main.netMode != NetmodeID.MultiplayerClient
            || Main.dedServ
            || Player.whoAmI != Main.myPlayer
        )
            return;

        byte held = Input.LocalHeld;
        bool rainleafRequest = (edges & 64) != 0;
        Input.AdmitLocalInput(
            NaughtInputState.IsLocalWorldInputBlocked,
            NaughtInputState.SamplePhysicalHeld(),
            ref held,
            ref edges
        );
        if (rainleafRequest)
            edges |= 64;
        Input.LocalHeld = held;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.ActionInput);
        uint seq = Input.NextInputSequence();
        packet.Write(seq);
        packet.Write((byte)(Input.LocalHeld | edges));
        Vector2 aim = Main.MouseWorld;
        packet.WriteVector(aim);
        packet.Send();
        Input.LastSentTick = WeepNet.Tick;
        if (
            (edges & 8) != 0
            && CanCastFlashStep()
            && Dash.Preview == null
            && !Player.noItems
            && !Player.CCed
            && IsNaughtHeld
        )
        {
            var path = NaughtDash.FindPath(Player, aim);
            Dash.BeginPreview(
                seq,
                WeepNet.Tick,
                Player.position,
                path.End,
                path.Direction,
                Player.velocity
            );
        }
    }

    internal void ConfirmDashController() => Dash.ClearPreview();

    internal void RollbackAndClearDashPreview()
    {
        if (Dash.TryRollbackPreview(out Vector2 restoredPos, out Vector2 restoredVel))
        {
            Player.position = restoredPos;
            Player.velocity = restoredVel;
        }
    }

    internal void RebaseInputSequenceFromAck(uint inputAck)
    {
        if (Input.RebaseFromAck(inputAck))
            RollbackAndClearDashPreview();
    }

    private void PredictDash()
    {
        if (
            Main.netMode != NetmodeID.MultiplayerClient
            || Player.whoAmI != Main.myPlayer
            || Dash.Preview is null
        )
            return;

        NaughtDashState.PreviewStepResult step = Dash.StepPreview(
            WeepNet.Tick,
            WeepOctoboltTuning.DashDuration,
            cancelWithoutRollback: Player.dead || IsInUltimate
        );
        if (!step.ApplyTransform)
            return;

        Player.position = step.Position;
        Player.velocity = step.Velocity;
        if (!step.RolledBack)
            Player.direction = step.Direction;
    }

    internal void ReceiveInput(BinaryReader r)
    {
        uint sequence = r.ReadUInt32();
        byte buttons = r.ReadByte();
        Vector2 aim = r.ReadFiniteVector();
        if (!WeepNet.Complete(r))
            return;

        NaughtInputState.RemoteInputDecision decision = Input.AcceptRemoteInput(
            sequence,
            buttons,
            aim,
            Player.MountedCenter,
            WeepNet.Tick,
            Main.netMode == NetmodeID.Server
        );
        if (decision.RequestResync)
        {
            if (Main.netMode == NetmodeID.Server)
                PublishState(Player.whoAmI, force: true);
            return;
        }

        if (!decision.Accepted)
            return;

        if ((decision.Edges & 64) != 0)
            HandleRainleafTriggerRequestServer();
        if (Player.dead || Player.ghost || Player.CCed || !IsNaughtActive)
        {
            if ((decision.Edges & 8) != 0)
                PublishState(Player.whoAmI, force: true);
            return;
        }

        if ((decision.Buttons & 16) != 0)
            ToggleDomain();
        if ((decision.Buttons & 32) != 0 && (ChrysosDebug.BypassActiveLocks || !IsInUltimate))
        {
            Input.ClearRemoteUltimateEdge();
            TryActivateUltimate();
        }

        ProcessRemoteWeaponActions(decision.Sequence, decision.Buttons, decision.Edges);
    }

    private void ProcessRemoteWeaponActions(uint sequence, byte buttons, byte edges)
    {
        if (
            !IsNaughtHeld
            || (
                !ChrysosDebug.BypassActiveLocks
                && (IsInUltimate || CasterProjectile.Find<NaughtDash>(Player.whoAmI) != null)
            )
            || Player.noItems
        )
        {
            if ((edges & 8) != 0)
                PublishState(Player.whoAmI, force: true);
            return;
        }

        NaughtHeldSwing? swing = CasterProjectile.Find<NaughtHeldSwing>(Player.whoAmI);
        Vector2 direction = (AimWorld - Player.MountedCenter).SafeNormalize(
            Vector2.UnitX * Player.direction
        );
        if ((buttons & 8) != 0)
        {
            if (CanCastFlashStep())
            {
                swing?.Projectile.Kill();
                int spawn = CasterProjectile.Spawn(
                    Player.GetSource_ItemUse(Player.HeldItem),
                    Player.MountedCenter,
                    direction,
                    WeepProjectileKinds.NaughtDashType,
                    0,
                    0f,
                    Player.whoAmI
                );
                if (spawn < Main.maxProjectiles)
                {
                    Input.MarkDashAccepted(sequence);
                    Dash.EnforceServerRecastFloor();
                }
                else
                    PublishState(Player.whoAmI, force: true);
            }
            else if ((edges & 8) != 0)
            {
                PublishState(Player.whoAmI, force: true);
            }
        }
        else if ((buttons & 4) != 0 && swing == null)
        {
            CasterProjectile.Spawn(
                Player.GetSource_ItemUse(Player.HeldItem),
                Player.MountedCenter,
                direction,
                WeepProjectileKinds.NaughtHeldSwingType,
                GetNaughtDamage(),
                Player.HeldItem.knockBack,
                Player.whoAmI
            );
        }
    }

    internal bool SwingHeld => Input.IsSwingHeld(Player, WeepNet.Tick);
    internal bool UltimateHeld => Input.IsUltimateHeld(WeepNet.Tick);

    internal bool ConsumeUltimatePress() => Input.ConsumeUltimatePress(WeepNet.Tick);

    internal Vector2 AimWorld => Input.GetAimWorld(Player, WeepNet.Tick);
}
