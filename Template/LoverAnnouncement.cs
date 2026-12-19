using System.Collections;
using GameNetcodeStuff;
using UnityEngine;

namespace LegendaryLovers;

internal static class LoverAnnouncement
{
    private static readonly string[] Small =
    {
        "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
        "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen",
        "eighteen", "nineteen"
    };

    private static readonly string[] Tens =
    {
        "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"
    };

    internal static IEnumerator ShowAfterDelay(PlayerControllerB player, EnemyAI enemy)
    {
        yield return new WaitForSeconds(3f);
        var hud = HUDManager.Instance;
        if (hud == null || player == null || player.isPlayerDead || !player.isPlayerControlled ||
            enemy == null || !enemy.IsSpawned || enemy.isEnemyDead)
            yield break;

        // Either side may have changed during the delay. Exclude the teleport gap.
        Vector3 position = player.transform.position;
        Vector3 pursuer = enemy.transform.position;
        bool playerOutside = !player.isInsideFactory;
        float distance = enemy.isOutside == playerOutside
            ? Vector3.Distance(pursuer, position)
            : Vector3.Distance(pursuer, RoundManager.FindMainEntrancePosition(true, enemy.isOutside))
                + Vector3.Distance(position, RoundManager.FindMainEntrancePosition(true, playerOutside));
        int meters = Mathf.RoundToInt(distance);
        string unit = meters == 1 ? "meter" : "meters";
        hud.ReadDialogue(new[]
        {
            new DialogueSegment
            {
                speakerText = "PILOT COMPUTER",
                bodyText = $"Your LOVER is {InWords(meters).ToUpperInvariant()} {unit} away!"
            }
        });
    }

    private static string InWords(int number)
    {
        if (number < 20)
            return Small[number];
        if (number < 100)
            return Tens[number / 10] + (number % 10 == 0 ? "" : "-" + Small[number % 10]);

        int scale = number < 1000 ? 100 : 1000;
        string prefix = InWords(number / scale) + (scale == 100 ? " hundred" : " thousand");
        return number % scale == 0 ? prefix : prefix + " " + InWords(number % scale);
    }
}
