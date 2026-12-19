using UnityEngine;

namespace LegendaryLovers;

// Host only. The daily roll is independent of the number of vents or other enemies.
internal sealed class DailySpawn
{
    private readonly System.Random random = new();
    private bool consumed;
    private float batchStart = -1f;
    private float spawnTime = -1f;

    private static int ChancePercent(string risk) => risk?.Trim().ToUpperInvariant() switch
    {
        "B-" or "B" or "B+" => 2,
        "A-" or "A" or "A+" => 5,
        "S-" or "S" => 10,
        "S+" => 12,
        "S++" or "S+++" => 15,
        _ => 0
    };

    internal void Reset()
    {
        consumed = false;
        batchStart = spawnTime = -1f;
    }

    internal void Consume() => consumed = true;

    internal bool IsDue(RoundManager round)
    {
        if (consumed)
            return false;

        var clock = round.timeScript;
        if (clock == null || clock.totalTime <= 0f || clock.lengthOfHours <= 0f)
            return false;

        float now = clock.currentDayTime;
        float interval = clock.lengthOfHours * Mathf.Max(1, round.hourTimeBetweenEnemySpawnBatches);
        if (batchStart < 0f)
        {
            var level = round.currentLevel;
            if (!level.spawnEnemiesAndScrap || !level.planetHasTime || random.Next(100) >= ChancePercent(level.riskLevel))
            {
                Consume();
                return false;
            }

            int first = Mathf.FloorToInt(now / interval);
            int count = Mathf.CeilToInt(clock.totalTime / interval);
            batchStart = random.Next(first, Mathf.Max(first + 1, count)) * interval;
        }

        if (now < batchStart)
            return false;
        if (spawnTime < 0f)
        {
            // The game plans one batch at a time. Share a live timer without
            // occupying its vent or changing the game's enemy power budget.
            float end = Mathf.Min(batchStart + interval, clock.totalTime);
            int available = 0;
            foreach (int timer in round.enemySpawnTimes)
            {
                if (timer < batchStart || timer >= end)
                    continue;
                available++;
                if (random.Next(available) == 0)
                    spawnTime = timer;
            }

            // Empty batches still have a spawn window, even at the power cap.
            if (available == 0)
                spawnTime = Mathf.Lerp(Mathf.Min(batchStart + 10f, end), end, (float)random.NextDouble());
        }

        if (now < spawnTime)
            return false;
        Consume();
        return true;
    }
}
