using System;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    private const uint InputSequenceJumpLimit = 120;
    private const uint InputResyncIdleTicks = 60;
    private byte blockedHeld;
    private uint lastInputResyncTick;
    private bool hasInputResync;

    private static bool IsLocalWorldInputBlocked =>
        !Main.dedServ && ChrysosUltInputSystem.IsWorldInputBlocked();

    private static byte SamplePhysicalHeld() =>
        (byte)(
            (Main.mouseLeft ? 1 : 0)
            | (ChrysosKeybindSystem.UltKeybind?.Current == true ? 2 : 0)
            | (Main.mouseRight ? 4 : 0)
        );

    private void AdmitLocalInput(bool blocked, byte physicalHeld, ref byte held, ref byte edges)
    {
        blockedHeld &= physicalHeld;
        if (blocked)
        {
            blockedHeld |= physicalHeld;
            held = edges = 0;
            return;
        }

        held &= (byte)~blockedHeld;
        if ((blockedHeld & 1) != 0)
            edges &= unchecked((byte)~4);
        if ((blockedHeld & 2) != 0)
            edges &= unchecked((byte)~32);
        if ((blockedHeld & 4) != 0)
            edges &= unchecked((byte)~8);
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        byte physicalHeld = SamplePhysicalHeld();
        byte held = (byte)((physicalHeld & 2) | (Player.mouseInterface ? 0 : physicalHeld & 1));
        byte edges = (byte)(
            (ChrysosKeybindSystem.SkillKeybind?.JustPressed == true ? 16 : 0)
            | (ChrysosKeybindSystem.UltKeybind?.JustPressed == true ? 32 : 0)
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
        AdmitLocalInput(IsLocalWorldInputBlocked, physicalHeld, ref held, ref edges);
        bool domain = (edges & 16) != 0;
        bool ultimate = (edges & 32) != 0;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            localHeld = held;
            if (domain)
                ToggleDomain();
            if (ultimate && (ChrysosDebug.BypassActiveLocks || !IsInUltimate))
                TryActivateUltimate();
            return;
        }

        if (!IsNaughtActive && !IsInUltimate && localHeld == 0)
            return;

        bool changed = localHeld != held;
        localHeld = held;
        if (changed || edges != 0 || unchecked(WeepNet.Tick - lastSentTick) >= 10)
            SendInput(edges);
    }

    internal void SendWeaponInput(bool dash) => SendInput(dash ? (byte)8 : (byte)4);

    internal uint NextInputSequence()
    {
        inputSequence = inputSequence == uint.MaxValue ? 1u : inputSequence + 1u;
        return inputSequence;
    }

    internal bool ShouldForceInputResync(uint now)
    {
        if (hasInputResync && unchecked(now - lastInputResyncTick) < 30)
            return false;

        hasInputResync = true;
        lastInputResyncTick = now;
        return true;
    }

    private void SendInput(byte edges)
    {
        if (
            Main.netMode != NetmodeID.MultiplayerClient
            || Main.dedServ
            || Player.whoAmI != Main.myPlayer
        )
            return;

        byte held = localHeld;
        bool rainleafRequest = (edges & 64) != 0;
        AdmitLocalInput(IsLocalWorldInputBlocked, SamplePhysicalHeld(), ref held, ref edges);
        if (rainleafRequest)
            edges |= 64;
        localHeld = held;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.ActionInput);
        packet.Write(NextInputSequence());
        packet.Write((byte)(localHeld | edges));
        Vector2 aim = Main.MouseWorld;
        packet.WriteVector(aim);
        packet.Send();
        lastSentTick = WeepNet.Tick;
        if (
            (edges & 8) != 0
            && CanCastFlashStep()
            && dashPreview == null
            && !Player.noItems
            && !Player.CCed
            && IsNaughtHeld
        )
        {
            var path = NaughtDash.FindPath(Player, aim);
            dashPreview = (
                inputSequence,
                WeepNet.Tick,
                Player.position,
                path.End,
                path.Direction,
                Player.velocity
            );
        }
    }

    internal void ConfirmDashController() => dashPreview = null;

    internal void RollbackAndClearDashPreview()
    {
        if (dashPreview is not { } preview)
            return;

        Player.position = preview.Start;
        Player.velocity = preview.PreDashVelocity;
        dashPreview = null;
    }

    internal void RebaseInputSequenceFromAck(uint inputAck)
    {
        if (inputAck == 0)
            return;

        bool tooFarAhead =
            WeepNet.Newer(inputSequence, inputAck)
            && unchecked(inputSequence - inputAck) > InputSequenceJumpLimit;
        bool behindServer = WeepNet.Newer(inputAck, inputSequence);
        if (!tooFarAhead && !behindServer)
            return;

        inputSequence = inputAck;
        RollbackAndClearDashPreview();
    }

    private void PredictDash()
    {
        if (
            Main.netMode != NetmodeID.MultiplayerClient
            || Player.whoAmI != Main.myPlayer
            || dashPreview is not { } preview
        )
            return;

        int age = (int)unchecked(WeepNet.Tick - preview.Tick);
        if (age > 20)
        {
            RollbackAndClearDashPreview();
            return;
        }
        if (Player.dead || IsInUltimate)
        {
            dashPreview = null;
            return;
        }

        if (age <= NaughtDash.DashDuration)
        {
            float progress = Math.Clamp(age / (float)NaughtDash.DashDuration, 0f, 1f);
            Player.position = Vector2.Lerp(
                preview.Start,
                preview.End,
                ChrysosEasing.QuadInOut(progress)
            );
            Player.velocity = preview.Direction * 3f;
            Player.direction = preview.Direction.X < 0f ? -1 : 1;
        }
    }

    internal void ReceiveInput(BinaryReader r)
    {
        uint sequence = r.ReadUInt32();
        byte buttons = r.ReadByte();
        Vector2 aim = r.ReadFiniteVector();
        if (!WeepNet.Complete(r) || buttons > 127 || !WeepNet.Newer(sequence, acceptedInput))
            return;

        if (
            acceptedInput != 0
            && unchecked(sequence - acceptedInput) > InputSequenceJumpLimit
            && unchecked(WeepNet.Tick - lastInputTick) < InputResyncIdleTicks
        )
        {
            if (Main.netMode == NetmodeID.Server && ShouldForceInputResync(WeepNet.Tick))
                PublishState(Player.whoAmI, force: true);
            return;
        }

        if (
            lastInputTick == WeepNet.Tick
            && acceptedInput != 0
            && (buttons & 124) == 0
            && (buttons & 3) == (remoteButtons & 3)
        )
            return;

        if (lastInputTick != WeepNet.Tick)
            edgesThisTick = 0;
        byte edges = (byte)(buttons & 124 & ~edgesThisTick);
        edgesThisTick |= edges;
        buttons = (byte)((buttons & 3) | edges);
        acceptedInput = sequence;
        lastInputTick = WeepNet.Tick;
        remoteButtons = (byte)((remoteButtons & 32) | (buttons & 35));
        var delta = Vector2.Clamp(
            aim - Player.MountedCenter,
            new Vector2(-5600f),
            new Vector2(5600f)
        );
        acceptedAim = Player.MountedCenter + delta;
        if ((edges & 64) != 0)
            HandleRainleafTriggerRequestServer();
        if (Player.dead || Player.ghost || Player.CCed || !IsNaughtActive)
        {
            if ((edges & 8) != 0)
                PublishState(Player.whoAmI, force: true);
            return;
        }

        if ((buttons & 16) != 0)
            ToggleDomain();
        if ((buttons & 32) != 0 && (ChrysosDebug.BypassActiveLocks || !IsInUltimate))
        {
            remoteButtons &= 3;
            TryActivateUltimate();
        }

        ProcessRemoteWeaponActions(sequence, buttons, edges);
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
        Vector2 direction = (acceptedAim - Player.MountedCenter).SafeNormalize(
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
                    ModContent.ProjectileType<NaughtDash>(),
                    0,
                    0f,
                    Player.whoAmI
                );
                if (spawn < Main.maxProjectiles)
                {
                    acceptedDashSequence = sequence;
                    if (!ChrysosDebug.NoRecastDebounce)
                        DashRecastCooldown = Math.Max(DashRecastCooldown, 1);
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
                ModContent.ProjectileType<NaughtHeldSwing>(),
                GetNaughtDamage(),
                Player.HeldItem.knockBack,
                Player.whoAmI
            );
        }
    }

    private bool HasFreshInput =>
        unchecked(WeepNet.Tick - lastInputTick) <= 30 && acceptedInput != 0;
    internal bool SwingHeld =>
        Main.netMode == NetmodeID.SinglePlayer
            ? !IsLocalWorldInputBlocked && (blockedHeld & 1) == 0 && Player.channel
            : HasFreshInput && (remoteButtons & 1) != 0;
    internal bool UltimateHeld =>
        Main.netMode == NetmodeID.SinglePlayer
            ? !IsLocalWorldInputBlocked
                && (blockedHeld & 2) == 0
                && ChrysosKeybindSystem.UltKeybind?.Current == true
            : HasFreshInput && (remoteButtons & 2) != 0;

    internal bool ConsumeUltimatePress()
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return !IsLocalWorldInputBlocked
                && (blockedHeld & 2) == 0
                && ChrysosKeybindSystem.UltKeybind?.JustPressed == true;

        bool pressed = HasFreshInput && (remoteButtons & 32) != 0;
        remoteButtons &= 3;
        return pressed;
    }

    internal Vector2 AimWorld
    {
        get
        {
            if (Main.netMode == NetmodeID.SinglePlayer && !Main.dedServ)
                return Main.MouseWorld;
            return HasFreshInput
                ? acceptedAim
                : Player.MountedCenter + Vector2.UnitX * Player.direction * 160f;
        }
    }
}
