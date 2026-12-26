using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

/// <summary>
/// Intercepts NPCLoader PreDraw/PostDraw so modded bosses (including custom PreDraw)
/// yield cleanly to severed shard rendering while dismembered.
/// </summary>
public sealed class NihilityDismemberDrawHook : ModSystem
{
    private delegate bool PreDrawFn(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    );
    private delegate bool PreDrawHookFn(
        PreDrawFn orig,
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    );
    private delegate void PostDrawFn(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    );
    private delegate void PostDrawHookFn(
        PostDrawFn orig,
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    );

    internal static bool IsHookActive { get; private set; }

    public override void Load()
    {
        if (Main.dedServ)
            return;

        if (FindLoaderMethod(nameof(NPCLoader.PreDraw)) is { } pre)
        {
            MonoModHooks.Add(pre, (PreDrawHookFn)OnPreDraw);
            IsHookActive = true;
        }
        if (FindLoaderMethod(nameof(NPCLoader.PostDraw)) is { } post)
            MonoModHooks.Add(post, (PostDrawHookFn)OnPostDraw);
    }

    public override void Unload() => IsHookActive = false;

    private static MethodInfo? FindLoaderMethod(string name) =>
        typeof(NPCLoader).GetMethod(
            name,
            BindingFlags.Public | BindingFlags.Static,
            null,
            [typeof(NPC), typeof(SpriteBatch), typeof(Vector2), typeof(Color)],
            null
        );

    private static bool OnPreDraw(
        PreDrawFn orig,
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    )
    {
        if (NihilityDismemberRender.IsCapturingSnapshot || NihilityDismember.Actors.Count == 0)
            return orig(npc, spriteBatch, screenPos, drawColor);
        return !NihilityDismemberNpc.TryDrawDismembered(npc, spriteBatch, drawColor)
            && orig(npc, spriteBatch, screenPos, drawColor);
    }

    private static void OnPostDraw(
        PostDrawFn orig,
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    )
    {
        if (
            !NihilityDismemberRender.IsCapturingSnapshot
            && NihilityDismember.Actors.Count > 0
            && NihilityDismemberNpc.CanTakeOverDraw(npc)
        )
            return;
        orig(npc, spriteBatch, screenPos, drawColor);
    }
}
