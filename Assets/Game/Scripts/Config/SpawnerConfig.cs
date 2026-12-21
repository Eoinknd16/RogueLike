using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    [Serializable]
    public struct SpawnEntry
    {
        public EnemyFamilyConfig family;
        [Tooltip("Relative spawn weight at the start of the run.")]
        [Min(0)] public float weightStart;
        [Tooltip("Relative spawn weight once the ramp is complete.")]
        [Min(0)] public float weightEnd;
    }

    [CreateAssetMenu(menuName = "Roguelike/Spawner Config", fileName = "SpawnerConfig")]
    public class SpawnerConfig : ScriptableObject
    {
        [Tooltip("Seconds before the first spawn.")]
        [Min(0)] public float startDelay;
        [Tooltip("Enemies per second at the start.")]
        [Min(0)] public float spawnRateStart;
        [Tooltip("Enemies per second once the ramp is complete.")]
        [Min(0)] public float spawnRateEnd;
        [Tooltip("Seconds to ramp from start to end values.")]
        [Min(0.01f)] public float rampSeconds;
        [Tooltip("The spawner pauses while this many enemies are alive.")]
        [Min(0)] public int maxAlive;

        [Header("Placement")]
        [Min(0)] public float spawnDistanceMin;
        [Min(0)] public float spawnDistanceMax;
        [Tooltip("Tries to find a spot the camera can't see before giving up and using the last one.")]
        [Min(1)] public int outOfViewAttempts;

        public List<SpawnEntry> entries = new();
    }
}
