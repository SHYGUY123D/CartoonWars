using System.Collections.Generic;
using InklineSiege.Core;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// Plays a stage's wave script (timed enemy spawns), then keeps sending random enemies from the
    /// stage's pool, a little faster each time. The adaptive "counter-pick" AI comes later.
    public class WaveSpawner : MonoBehaviour
    {
        struct Pending { public float time; public string enemy; }

        readonly List<Pending> script = new List<Pending>();
        StageDef stage;
        float time, nextPool, poolEvery;
        int next;

        public void Init(StageDef s)
        {
            stage = s;
            if (s.waves != null)
                foreach (var w in s.waves)
                    for (int i = 0; i < Mathf.Max(1, w.count); i++)
                        script.Add(new Pending { time = w.time + i * w.spacing, enemy = w.enemy });
            script.Sort((a, b) => a.time.CompareTo(b.time));
            nextPool = s.poolStart;
            poolEvery = s.poolEvery;
        }

        void Update()
        {
            var bm = BattleManager.Instance;
            if (bm == null || bm.IsOver || stage == null) return;
            time += Time.deltaTime;

            while (next < script.Count && script[next].time <= time)
                bm.SpawnEnemy(script[next++].enemy);

            if (stage.pool != null && stage.pool.Length > 0 && time >= nextPool)
            {
                bm.SpawnEnemy(stage.pool[Random.Range(0, stage.pool.Length)]);
                poolEvery = Mathf.Max(stage.poolEveryMin, poolEvery - stage.poolRamp);
                nextPool = time + poolEvery;
            }
        }
    }
}
