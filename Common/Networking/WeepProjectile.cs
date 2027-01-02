using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Networking;

public abstract class WeepProjectile : ModProjectile, IWeepCasterProjectile
{
    private const int MalformedLogCooldownTicks = 300;
    private static uint lastMalformedLogTick;
    private static bool hasLoggedMalformed;

    internal virtual bool ExemptFromTimeStop => false;

    internal virtual bool IsUltimateBossResetFirst => false;

    internal virtual bool OnBossFightStartClear() => true;

    internal virtual WeepBalance.ProjectileKind ProjectileKind => WeepBalance.ProjectileKind.None;

    internal virtual void OnCasterLost() { }

    internal virtual DebuffRewardSource DebuffRewardSource => DebuffRewardSource.Normal;

    void IWeepCasterProjectile.OnCasterLost() => OnCasterLost();

    DebuffRewardSource IWeepCasterProjectile.DebuffRewardSource => DebuffRewardSource;

    public override void SetStaticDefaults() => RegisterStaticDefaults(Type);

    internal void RegisterStaticDefaults(int projectileType)
    {
        if (ExemptFromTimeStop)
            NihilityTimeStopState.RegisterExemptProjectileType(projectileType);
        WeepProjectileKinds.Register(projectileType, ProjectileKind);
    }

    internal static void ResetMalformedLog()
    {
        lastMalformedLogTick = 0;
        hasLoggedMalformed = false;
    }

    public sealed override void SendExtraAI(BinaryWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        Projectile.GetGlobalProjectile<CasterProjectile>().WriteHeader(Projectile, writer);
        WriteState(writer);
    }

    public sealed override void ReceiveExtraAI(BinaryReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        try
        {
            bool accepted = Projectile
                .GetGlobalProjectile<CasterProjectile>()
                .ReadHeader(Projectile, reader);
            ReadState(reader, accepted);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            if (
                Main.netMode != NetmodeID.SinglePlayer
                && (
                    !hasLoggedMalformed
                    || unchecked(WeepNet.Tick - lastMalformedLogTick) >= MalformedLogCooldownTicks
                )
            )
            {
                hasLoggedMalformed = true;
                lastMalformedLogTick = WeepNet.Tick;
                WeepModRuntime.Warn("Discarded malformed WeepProjectile extra-AI payload.", ex);
            }
        }
    }

    internal virtual void WriteState(BinaryWriter writer) { }

    internal virtual void ReadState(BinaryReader reader, bool accepted) { }
}
