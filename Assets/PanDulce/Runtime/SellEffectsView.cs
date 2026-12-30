using System;
using System.Collections.Generic;
using PanDulce.Core;
using TMPro;
using UnityEngine;

namespace PanDulce.Runtime
{
    /// <summary>
    /// Makes a sale readable from start to finish: dots fill around the dessert while it is
    /// held, "Sold!" pops at the counter on the handover, and the coins fly to the coin chip.
    /// Lives in stage px.
    /// </summary>
    public sealed class SellEffectsView : MonoBehaviour
    {
        const int Dots = 12;
        const float CoinFlySec = 0.6f, CoinGapSec = 0.07f, SoldSec = 1.3f, SoldY = 224f;

        sealed class Coin { public SpriteRenderer sr; public float at = -1f; public int value; public Vector2 from, to; }

        readonly List<Coin> coins = new List<Coin>();
        readonly SpriteRenderer[] dots = new SpriteRenderer[Dots];
        TextMeshPro sold;
        float soldAt = -1f;

        /// <summary>A drawn coin reached the chip; carries what it is worth.</summary>
        public event Action<int> CoinLanded;

        public void Init(UiSkin skin)
        {
            for (int i = 0; i < Dots; i++)
            {
                dots[i] = ViewFactory.Rect(transform, $"Hold_{i:00}", Shapes.Circle(32), 0f, 0f, 9f, 9f,
                                           Palette.Amber, "PlayArea", 48);
                dots[i].enabled = false;
            }
            for (int i = 0; i < CoinTicker.MaxCoins * 2; i++)
            {
                var sr = ViewFactory.Rect(transform, $"Coin_{i:00}",
                                          skin != null && skin.Coin != null ? skin.Coin : Shapes.Circle(32),
                                          0f, 0f, 26f, 26f, Color.white, "Overlay", 58);
                sr.enabled = false;
                coins.Add(new Coin { sr = sr });
            }
            sold = ViewFactory.Label(transform, "Sold", "", 65f, SoldY, 300f, 34f, Color.white, "Overlay", 57);
            sold.outlineColor = new Color32(0x5c, 0x7a, 0x32, 0xff);
            sold.outlineWidth = 0.25f;
            sold.enabled = false;
        }

        /// <summary>Progress of the press that hands a dessert over. k runs 0 → 1.</summary>
        public void SyncHold(bool on, Vector2 stage, float radius, float k)
        {
            for (int i = 0; i < Dots; i++)
            {
                bool lit = on && k * Dots > i;
                dots[i].enabled = lit;
                if (!lit) continue;
                float a = i * Mathf.PI * 2f / Dots;
                dots[i].transform.localPosition = StageCoords.Stage(stage.x + Mathf.Sin(a) * radius,
                                                                    stage.y - Mathf.Cos(a) * radius);
            }
        }

        public void Sale(int pay, Vector2 from, Vector2 to)
        {
            sold.text = $"Sold! +{pay}";
            soldAt = Time.time;
            int n = CoinTicker.CoinCount(pay);
            for (int i = 0; i < n; i++)
            {
                Coin c = coins.Find(q => q.at < 0f);
                int value = CoinTicker.CoinValue(pay, i);
                if (c == null) { CoinLanded?.Invoke(value); continue; }   // never lose one
                c.at = Time.time + i * CoinGapSec;
                c.value = value;
                c.from = from + new Vector2(84f + (i - (n - 1) * 0.5f) * 10f, 0f);
                c.to = to;
            }
        }

        public void Clear()
        {
            soldAt = -1f;
            sold.enabled = false;
            foreach (var c in coins) { c.at = -1f; c.sr.enabled = false; }
        }

        void Update()
        {
            foreach (var c in coins)
            {
                if (c.at < 0f || Time.time < c.at) continue;
                float k = (Time.time - c.at) / CoinFlySec;
                if (k >= 1f)
                {
                    c.at = -1f;
                    c.sr.enabled = false;
                    CoinLanded?.Invoke(c.value);
                    continue;
                }
                float e = k * k * (3f - 2f * k);
                Vector2 p = Vector2.Lerp(c.from, c.to, e);
                p.x += Mathf.Sin(k * Mathf.PI) * 46f;
                c.sr.enabled = true;
                c.sr.transform.localPosition = StageCoords.Stage(p.x, p.y);
                c.sr.transform.localScale = Vector3.one * Mathf.Lerp(1.25f, 0.9f, e);
            }

            if (soldAt < 0f) return;
            float t = (Time.time - soldAt) / SoldSec;
            sold.enabled = t < 1f;
            if (t >= 1f) { soldAt = -1f; return; }
            sold.alpha = Mathf.Min(1f, 3f * (1f - t));
            sold.transform.localPosition = StageCoords.Stage(215f, SoldY - 16f * t);
            float pop = Mathf.Min(1f, t * 8f);
            sold.transform.localScale = Vector3.one * (pop < 1f ? 0.6f + 0.55f * pop : 1f + 0.15f * Mathf.Max(0f, 1f - (t - 0.125f) * 8f));
        }
    }
}
