using System.Collections.Generic;
using InklineSiege.Units;
using UnityEngine;

namespace InklineSiege.Battle
{
    /// Plays a stage's scripted waves, then keeps sending random enemies from the stage's pool,
    /// a little faster each time.
    public class WaveSpawner : MonoBehaviour
    {
        struct Pending { public float time; public UnitDefinition unit; }

        readonly List<Pending> script = new List<Pending>();
        StageDefinition stage;
        float time, nextPool, poolEvery;
        int next;

        public void Init(StageDefinition s)
        {
            stage = s;
            if (s == null) return;
            foreach (var w in s.waves)
                if (w.unit != null)
                    for (int i = 0; i < Mathf.Max(1, w.count); i++)
                        script.Add(new Pending { time = w.time + i * w.spacing, unit = w.unit });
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
                bm.SpawnEnemy(script[next++].unit);

            if (stage.randomPool.Count > 0 && time >= nextPool)
            {
                bm.SpawnEnemy(stage.randomPool[Random.Range(0, stage.randomPool.Count)]);
                poolEvery = Mathf.Max(stage.poolEveryMin, poolEvery - stage.poolRamp);
                nextPool = time + poolEvery;
            }
        }
    }
}
