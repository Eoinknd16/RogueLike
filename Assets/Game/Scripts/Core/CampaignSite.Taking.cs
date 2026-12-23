using System.Collections;
using UnityEngine;

namespace Roguelike
{
    /// <summary>Picking things up: whatever it is comes off its shelf and goes in the bag, instead of just not being there.</summary>
    public partial class CampaignSite
    {
        /// <param name="keep">The thing itself is wanted again, so a copy goes.</param>
        void Pocket(Transform thing, Color spark, bool keep = false)
        {
            var go = thing;
            if (keep)
            {
                go = Instantiate(thing.gameObject, thing.position, thing.rotation).transform;
                go.localScale = thing.lossyScale;
                go.gameObject.SetActive(true);
            }
            go.SetParent(transform, true);
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            StartCoroutine(Bag(go, spark));
        }

        IEnumerator Bag(Transform thing, Color spark)
        {
            Vector3 from = thing.position, size = thing.localScale;
            Vector3 To() => run.Player.transform.position + Vector3.up * 1.05f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / cfg.takeSeconds)
            {
                float k = t * t;   // it's snatched
                thing.position = Vector3.Lerp(from, To(), k) + Vector3.up * (0.55f * Mathf.Sin(t * Mathf.PI));
                thing.localScale = size * Mathf.Lerp(1f, 0.12f, k);
                thing.Rotate(0f, 620f * Time.deltaTime, 0f, Space.World);
                yield return null;
            }
            Destroy(thing.gameObject);
            if (run.Config.sound != null) PlaySound?.Invoke(run.Config.sound.gear, To(), 1.1f);
            int color = run.FxColor(spark);
            for (int i = 0; i < 12; i++)
            {
                Vector3 way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.3f;
                run.Fx.SpawnShard(To(), way * (1.5f + 2f * Random.value), 9f, 0.07f, 0.55f, color);
            }
        }
    }
}
