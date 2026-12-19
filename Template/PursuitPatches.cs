using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LegendaryLovers;

[HarmonyPatch]
internal static class PursuitNavigation
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var kind in Pursuit.EnemyKinds)
            yield return AccessTools.DeclaredMethod(kind, nameof(EnemyAI.DoAIInterval));
    }

    // Replace roaming, nearest-player selection and ownership transfers, but keep
    // the normal Update, collision, stun and attack code for each species.
    private static bool Prefix(EnemyAI __instance)
    {
        if (!Pursuit.TryGet(__instance, out var pursuit))
            return true;
        if (!__instance.inSpecialAnimation)
        {
            pursuit.Navigate(__instance);
            __instance.SyncPositionToClients();
        }
        return false;
    }
}

[HarmonyPatch]
internal static class PursuitStates
{
    private static bool Chase(EnemyAI enemy, int state)
    {
        if (!Pursuit.TryGet(enemy, out var pursuit) || enemy.inSpecialAnimation)
            return false;

        enemy.targetPlayer = pursuit.Target;
        // Pursuit supplies a destination even when the target is on another map.
        enemy.movingTowardsTargetPlayer = false;
        if (enemy.currentBehaviourStateIndex != state)
            enemy.SwitchToBehaviourStateOnLocalClient(state);
        return true;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(FlowermanAI), nameof(FlowermanAI.Update))]
    private static void Bracken(FlowermanAI __instance)
    {
        if (!Chase(__instance, 2))
            return;
        __instance.angerMeter = 6f;
        // Re-entering anger drops a bystander's body and enables further attacks.
        if (__instance.carryingPlayerBody)
            __instance.isInAngerMode = false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(SpringManAI), nameof(SpringManAI.Update))]
    private static void CoilHead(SpringManAI __instance)
    {
        // Remove the long cooldown, keeping the freeze while watched.
        if (Chase(__instance, 1))
            __instance.timeSpentMoving = 0f;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CrawlerAI), nameof(CrawlerAI.Update))]
    private static void Thumper(CrawlerAI __instance, ref float ___checkLineOfSightInterval)
    {
        // The periodic sight check can hand ownership to another visible player.
        if (Chase(__instance, 1))
            ___checkLineOfSightInterval = 0f;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(JesterAI), nameof(JesterAI.Update))]
    private static void Jester(JesterAI __instance, ref float ___noPlayersToChaseTimer)
    {
        if (Chase(__instance, 2))
            ___noPlayersToChaseTimer = 5f;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(JesterAI), nameof(JesterAI.Update))]
    private static void OpenPursuingJester(JesterAI __instance)
    {
        if (__instance.currentBehaviourStateIndex != 2 || !Pursuit.TryGet(__instance, out _))
            return;

        // The game disables distant animators. Check after Update so this also
        // works when a Jester spawned out of sight becomes visible again.
        var animator = __instance.creatureAnimator;
        if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized)
            return;

        // Only the crank state responds to poppedOut. Skip the closed states
        // without restarting an open Jester's movement, stun or kill animation.
        var state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.IsName("Base Layer.JesterLeaveVent") || state.IsName("Base Layer.IdleDocile") ||
            state.IsName("Base Layer.WalkDocile") || state.IsName("Base Layer.JesterTurnCrank"))
        {
            animator.SetBool("poppedOut", true);
            animator.Play("Base Layer.RunEnraged", 0, 0f);
        }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(NutcrackerEnemyAI), nameof(NutcrackerEnemyAI.Update))]
    private static void Nutcracker(NutcrackerEnemyAI __instance, ref float ___timeSinceSeeingTarget,
        ref Vector3 ___lastSeenPlayerPos)
    {
        if (!Chase(__instance, 2))
            return;
        __instance.lastPlayerSeenMoving = (int)__instance.targetPlayer.playerClientId;
        ___timeSinceSeeingTarget = 0f;
        ___lastSeenPlayerPos = __instance.targetPlayer.transform.position;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(NutcrackerEnemyAI), nameof(NutcrackerEnemyAI.CheckLineOfSightForLocalPlayer))]
    private static bool CheckNutcrackerSight(NutcrackerEnemyAI __instance, ref bool __result)
    {
        // Each client normally volunteers its own moving player as a new target.
        if (!Pursuit.TryGet(__instance, out var pursuit) || pursuit.Target == StartOfRound.Instance.localPlayerController)
            return true;
        __result = false;
        return false;
    }
}
