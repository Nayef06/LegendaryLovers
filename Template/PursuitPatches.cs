using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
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
        if (!__instance.TryGetComponent<Pursuit>(out var pursuit))
            return true;
        if (pursuit.IsChasing && !__instance.inSpecialAnimation && !pursuit.InKillAnimation)
        {
            pursuit.Navigate(__instance);
            // The spider's chase interval paths the legs and body independently.
            // With watchFromDistance off it never picks another live target.
            if (__instance is SandSpiderAI && __instance.currentBehaviourStateIndex == 2)
                return true;
            if (__instance is CaveDwellerAI maneater && maneater.IsServer)
                UpdateManeaterAttack(maneater, pursuit.Target);
            __instance.SyncPositionToClients();
        }
        return false;
    }

    private static void UpdateManeaterAttack(CaveDwellerAI enemy, PlayerControllerB target)
    {
        // State 3 owns the scream, leap, cooldown and follow-up. Never restart it.
        if (enemy.currentBehaviourStateIndex == 3 || enemy.currentBehaviourStateIndex == 0)
            return;

        // Use the game's attack range and line of sight, but walk towards the
        // player instead of going back to a cave or waiting at an ambush node.
        Vector3 from = enemy.transform.position;
        Vector3 to = target.transform.position;
        float distance = Vector3.Distance(from, to);
        float range = enemy.attackDistance + (enemy.isOutside ? 16f : 0f);
        Vector3 offset = Vector3.up * 0.25f;
        if (enemy.isOutside != target.isInsideFactory && enemy.stunNormalizedTimer <= 0f &&
            (distance < 4.5f || (distance < range && !Physics.Linecast(from + offset, to + offset,
                StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))))
            enemy.SwitchToBehaviourState(3);
        else if (enemy.currentBehaviourStateIndex == 2)
            enemy.SwitchToBehaviourState(1);
    }
}

[HarmonyPatch]
internal static class PursuitStates
{
    // A summon starts far away. Let its animator finish the spawn and attack
    // transitions off camera, including animation events used to deal damage.
    [HarmonyPrefix, HarmonyPatch(typeof(EnemyAI), "DisableAnimatorWhenNotVisible")]
    private static bool KeepAnimating(EnemyAI __instance)
    {
        if (!__instance.TryGetComponent<Pursuit>(out _))
            return true;
        var animator = __instance.creatureAnimator;
        if (animator != null && animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return false;
    }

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

    private static readonly System.Action<CaveDwellerAI> StartTransformation =
        AccessTools.MethodDelegate<System.Action<CaveDwellerAI>>(
            AccessTools.DeclaredMethod(typeof(CaveDwellerAI), "StartTransformationAnim"));

    [HarmonyPrefix, HarmonyPatch(typeof(CaveDwellerAI), nameof(CaveDwellerAI.Update))]
    private static void Maneater(CaveDwellerAI __instance, ref float ___changeOwnershipInterval)
    {
        if (!Pursuit.TryGet(__instance, out var pursuit))
            return;

        // The vanilla Update otherwise gives control to the closest player,
        // even during transformation. Keep the host in charge on both maps.
        ___changeOwnershipInterval = 1f;
        if (__instance.inSpecialAnimation || pursuit.InKillAnimation)
            return;
        __instance.targetPlayer = pursuit.Target;
        __instance.movingTowardsTargetPlayer = false;
        if (__instance.currentBehaviourStateIndex == 0)
        {
            // Run the game's local transformation once on each peer, after Start
            // has initialized the agent. This retires the carryable baby prop,
            // swaps the models and re-enables navigation when the adult is ready.
            __instance.SwitchToBehaviourStateOnLocalClient(1);
            StartTransformation(__instance);
        }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.TargetClosestPlayer))]
    private static bool KeepManeaterTarget(EnemyAI __instance, ref bool __result)
    {
        // Entering the leap state does an extra target search outside DoAIInterval.
        if (__instance is not CaveDwellerAI || !Pursuit.TryGet(__instance, out var pursuit))
            return true;
        __instance.targetPlayer = pursuit.Target;
        __result = true;
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(ButlerEnemyAI), nameof(ButlerEnemyAI.Update))]
    private static void Butler(ButlerEnemyAI __instance, ref PlayerControllerB ___watchingPlayer,
        int ___previousBehaviourState)
    {
        if (!Chase(__instance, 2))
            return;
        ___watchingPlayer = __instance.targetPlayer;
        // Update draws the knife and resets this timer on entry. Vanilla sets
        // running and speed in its interval, but only for a locally owned victim.
        bool running = __instance.timeSinceChangingItem >= 1.7f && __instance.stunNormalizedTimer <= 0f
            && ___previousBehaviourState == 2;
        __instance.creatureAnimator.SetBool("Running", running);
        __instance.agent.speed = running ? 8f : 0f;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ButlerEnemyAI), nameof(ButlerEnemyAI.KillEnemy))]
    private static void ButlerDeath(ButlerEnemyAI __instance)
    {
        // The marker still exists here, but IsChasing is already false.
        if (__instance.isEnemyDead && __instance.TryGetComponent<Pursuit>(out _))
            PursuitAudio.StopButlerTheme(__instance);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HoarderBugAI), nameof(HoarderBugAI.Update))]
    private static void HoardingBug(HoarderBugAI __instance, ref float ___detectPlayersInterval)
    {
        if (!Chase(__instance, 2))
            return;
        // Leave isAngry and inChase to Update so both entry cues and flight play.
        __instance.angryTimer = 4f;
        __instance.angryAtPlayer = __instance.targetPlayer;
        __instance.watchingPlayer = __instance.targetPlayer;
        ___detectPlayersInterval = 1f;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(MaskedPlayerEnemy), nameof(MaskedPlayerEnemy.Update))]
    private static void Masked(MaskedPlayerEnemy __instance, ref bool ___running, ref bool ___handsOut)
    {
        if (!Chase(__instance, 1))
            return;
        var player = __instance.targetPlayer;
        float distance = Vector3.Distance(player.transform.position, __instance.transform.position);
        __instance.stareAtTransform = distance < 80f ? player.gameplayCamera.transform : null;
        // Mirror the follow state's distance bands on every peer. Update still
        // handles pauses, movement, stuns and the full grab/mimic sequence.
        if (distance > 17f)
            ___running = true;
        else if (distance < 12f)
            ___running = false;
        ___handsOut = distance < 6f;
        __instance.creatureAnimator.SetBool("Running", ___running);
        __instance.creatureAnimator.SetBool("HandsOut", ___handsOut);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    private static void Spider(SandSpiderAI __instance, ref float ___chaseTimer, ref bool ___watchFromDistance)
    {
        if (!Chase(__instance, 2))
            return;
        ___watchFromDistance = false;
        ___chaseTimer = 12.5f;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PumaAI), nameof(PumaAI.Start))]
    private static void StartFeioparInside(PumaAI __instance)
    {
        // EnemyAI.Start assumes all Feiopars spawn outdoors.
        if (__instance.TryGetComponent<Pursuit>(out _))
        {
            __instance.SetEnemyOutside(false);
            __instance.EnableEnemyMesh(true);
        }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(PumaAI), "ChooseTargetTree")]
    private static bool AllowTreeSearch(PumaAI __instance) => !__instance.TryGetComponent<Pursuit>(out _);

    [HarmonyPrefix, HarmonyPatch(typeof(PumaAI), nameof(PumaAI.Update))]
    private static void Feiopar(PumaAI __instance, ref float ___timeSpentAttacking, ref float ___goToShipTimer)
    {
        if (!Pursuit.TryGet(__instance, out var pursuit) || __instance.inSpecialAnimation)
            return;
        // Use the ground run while crossing maps, then let the game switch
        // between its attack run and scratch animation at close range.
        ___goToShipTimer = Time.realtimeSinceStartup - 61f;
        ___timeSpentAttacking = 0f;
        bool attack = __instance.PlayerIsTargetable(pursuit.Target);
        Chase(__instance, attack ? 2 : 0);
        if (attack)
            __instance.creatureAnimator.SetBool("Running", false);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PumaAI), nameof(PumaAI.Update))]
    private static void FeioparMovement(PumaAI __instance)
    {
        if (!Pursuit.TryGet(__instance, out var pursuit) || __instance.inSpecialAnimation)
            return;
        // Entering the ground run clears targetPlayer. The attack's normal
        // stopping distance also leaves it too far away to cross an entrance.
        __instance.targetPlayer = pursuit.Target;
        if (__instance.isOutside == pursuit.Target.isInsideFactory)
            __instance.agent.stoppingDistance = 0.5f;
        if (__instance.stunNormalizedTimer > 0f)
            __instance.agent.speed = 0f;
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

    // Kicks and retaliation can change aim independently of the normal sight check.
    [HarmonyPrefix, HarmonyPatch(typeof(NutcrackerEnemyAI), "SwitchTargetToPlayer")]
    private static bool AllowNutcrackerTarget(NutcrackerEnemyAI __instance, int playerId) =>
        !__instance.TryGetComponent<Pursuit>(out var pursuit) ||
        (pursuit.IsChasing && (int)pursuit.Target.playerClientId == playerId);

    [HarmonyPrefix, HarmonyPatch(typeof(NutcrackerEnemyAI), nameof(NutcrackerEnemyAI.CheckLineOfSightForLocalPlayer))]
    private static bool CheckNutcrackerSight(NutcrackerEnemyAI __instance, ref bool __result)
    {
        // Each client normally volunteers its own moving player as a new target.
        if (!__instance.TryGetComponent<Pursuit>(out var pursuit) ||
            (pursuit.IsChasing && pursuit.Target == StartOfRound.Instance.localPlayerController))
            return true;
        __result = false;
        return false;
    }
}
