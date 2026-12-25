using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public sealed partial class NihilityTimeStopNpc : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private TimeStopSnapshot snapshot;

    internal bool IsSuspended => snapshot.Active;

    public override void SetDefaults(NPC entity) => snapshot = default;

    public override void OnKill(NPC npc) => snapshot = default;

    internal void Hold(NPC npc, bool compensateUpdateTick = true)
    {
        if (!snapshot.Active)
        {
            snapshot = new TimeStopSnapshot
            {
                Active = true,
                Position = npc.position,
                SavedVelocity = npc.velocity,
                FrameRect = npc.frame,
                Direction = npc.direction,
                SpriteDirection = npc.spriteDirection,
                Rotation = npc.rotation,
            };
        }

        LockTransform(npc);

        if (!compensateUpdateTick)
            return;

        if (npc.timeLeft < int.MaxValue)
            npc.timeLeft++;

        for (int i = 0; i < NPC.maxBuffs; i++)
        {
            if (npc.buffType[i] > 0 && npc.buffTime[i] > 0 && npc.buffTime[i] < int.MaxValue)
                npc.buffTime[i]++;
        }
    }

    internal void Restore(NPC npc)
    {
        if (!snapshot.Active)
            return;

        snapshot.Active = false;
        npc.velocity = snapshot.SavedVelocity;
    }

    private void LockTransform(NPC npc)
    {
        npc.position = snapshot.Position;
        npc.velocity = Vector2.Zero;
        npc.frame = snapshot.FrameRect;
        npc.direction = snapshot.Direction;
        npc.spriteDirection = snapshot.SpriteDirection;
        npc.rotation = snapshot.Rotation;
    }

    public override bool PreAI(NPC npc)
    {
        ArgumentNullException.ThrowIfNull(npc);
        if (Main.netMode != NetmodeID.SinglePlayer)
            return true;

        if (NihilityTimeStopSystem.IsFrozen)
        {
            Hold(npc);
            return false;
        }

        if (snapshot.Active)
            Restore(npc);

        return true;
    }

    public override void PostAI(NPC npc)
    {
        ArgumentNullException.ThrowIfNull(npc);
        if (
            Main.netMode == NetmodeID.SinglePlayer
            && NihilityTimeStopSystem.IsFrozen
            && snapshot.Active
        )
            LockTransform(npc);
    }

    public override bool CanHitPlayer(NPC npc, Player target, ref int cooldownSlot) =>
        (Main.netMode != NetmodeID.SinglePlayer || !NihilityTimeStopSystem.IsFrozen)
        && base.CanHitPlayer(npc, target, ref cooldownSlot);

    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        ArgumentNullException.ThrowIfNull(npc);
        if (Main.netMode != NetmodeID.SinglePlayer || !NihilityTimeStopSystem.IsFrozen)
            return;

        npc.lifeRegen = 0;
        damage = 0;
    }
}
